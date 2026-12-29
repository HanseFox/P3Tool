using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Diagnostic;
using P3Tool.Calculation;
using P3Tool.Services;
using P3Tool.ViewModels;

namespace P3Tool;

public partial class MainWindow : Window
{
    private const double NarrowWindowWidth = 1200;

    /// <summary>„Consumption“ und „Consommation“ brauchen mehr Platz als „Verbrauch“.</summary>
    public static double ConsumptionColumnWidth { get; } = L.Current switch { Diagnostic.Language.English => 88, Diagnostic.Language.French => 98, _ => 80 };


    private readonly MainViewModel _viewModel;
    private readonly GamePollingService _pollingService;

    public MainWindow()
    {
        InitializeComponent();
        // In schmalen Fenstern stehen die Knöpfe untereinander, damit die Überschrift Platz hat.
        SizeChanged += (_, _) =>
        {
            bool isNarrow = ActualWidth < NarrowWindowWidth;
            PageButtons.MaxWidth = isNarrow ? 190 : 390;
            Seal.Visibility = isNarrow ? Visibility.Collapsed : Visibility.Visible;
            GuideSteps.MaxHeight = isNarrow ? 118 : double.PositiveInfinity;
            RouteHint.MaxHeight = isNarrow ? 34 : double.PositiveInfinity;
        };
        AddHandler(PreviewMouseWheelEvent, new MouseWheelEventHandler(OnPreviewMouseWheel));

        _viewModel = new MainViewModel();
        _pollingService = new GamePollingService();
        DataContext = _viewModel;

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _viewModel.TownsChanged += (_, _) => Dispatcher.Invoke(UpdateTownColumns);
        _pollingService.StatusChanged += status => Dispatcher.Invoke(() => _viewModel.SetStatus(status));
        _pollingService.SnapshotReceived += snapshot => Dispatcher.Invoke(() => _viewModel.UpdateSnapshot(snapshot));
        _pollingService.DiagnosticLogReceived += entry => Dispatcher.Invoke(() =>
        {
            _viewModel.AppendDiagnosticLog(entry);
            DiagnosticLogTextBox.ScrollToEnd();
        });
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.IsLiveMode))
                _pollingService.SetLiveMode(_viewModel.IsLiveMode);
            else if (e.PropertyName == nameof(MainViewModel.IsWallReminderEnabled))
                _pollingService.IsWallReminderEnabled = _viewModel.IsWallReminderEnabled;
            else if (e.PropertyName == nameof(MainViewModel.IsDataBrowserPage))
                OnDataBrowserToggled();
        };
        _pollingService.IsWallReminderEnabled = _viewModel.IsWallReminderEnabled;
        Loaded += async (_, _) =>
        {
            _pollingService.Start();
            if (_viewModel.SavedManualGameWorldAddress is long savedAddr)
                await _pollingService.SetManualGameWorldAddressAsync(savedAddr);
            if (_viewModel.IsLiveMode)
                _pollingService.SetLiveMode(true);
        };
        Closed += (_, _) => _pollingService.Dispose();
    }

    private void OnPlayReminderToneClick(object sender, RoutedEventArgs e) => _ = Task.Run(WallBuildingReminder.ReminderTone.Play);

    private async void OnDataBrowserToggled()
    {
        // Alle Datensätze zu lesen kostet spürbar Rechenzeit, deshalb nur bei offenem Datenbrowser.
        _pollingService.ReadsRawData = _viewModel.IsDataBrowserPage;
        if (_viewModel.IsDataBrowserPage && _viewModel.NeedsRawData && _viewModel.CanRefresh)
            await RefreshAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async Task RefreshAsync()
    {
        if (!_viewModel.CanRefresh)
            return;

        _viewModel.SetRefreshing(true);
        try
        {
            await _pollingService.RefreshNowAsync();
        }
        finally
        {
            _viewModel.SetRefreshing(false);
        }
    }

    private async void RetryConnectionButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.CanRetryConnection)
            return;

        _viewModel.SetRefreshing(true);
        try
        {
            await _pollingService.RetryConnectionAsync();
        }
        finally
        {
            _viewModel.SetRefreshing(false);
        }
    }

    private async void ApplyManualGameWorldButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.CanRetryConnection || !_viewModel.TryParseManualGameWorldAddress(out long address))
            return;

        _viewModel.SetManualGameWorldAddressState(address);
        _viewModel.SetRefreshing(true);
        try
        {
            await _pollingService.SetManualGameWorldAddressAsync(address);
        }
        finally
        {
            _viewModel.SetRefreshing(false);
        }
    }

    private async void ClearManualGameWorldButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.CanRetryConnection)
            return;

        _viewModel.SetManualGameWorldAddressState(null);
        _viewModel.SetRefreshing(true);
        try
        {
            await _pollingService.ClearManualGameWorldAddressAsync();
        }
        finally
        {
            _viewModel.SetRefreshing(false);
        }
    }

    private void SelectAllWorkbookExportsButton_Click(object sender, RoutedEventArgs e) =>
        _viewModel.SetAllWorkbookExports(true);

    private void SelectNoWorkbookExportsButton_Click(object sender, RoutedEventArgs e) =>
        _viewModel.SetAllWorkbookExports(false);

    private void ExportWorkbookButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string filePath = _viewModel.ExportWorkbook();
            MessageBox.Show(
                this,
                L.F($"Gesamtexport wurde erstellt:\n{filePath}"),
                L.T("Gesamt-Tabellenexport"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException
                or InvalidDataException
                or ArgumentException
                or IOException
                or UnauthorizedAccessException
                or System.Security.SecurityException)
        {
            MessageBox.Show(
                this,
                L.F($"Der Gesamt-Tabellenexport konnte nicht erstellt werden:\n{exception.Message}"),
                L.T("Export fehlgeschlagen"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ClearDiagnosticLogButton_Click(object sender, RoutedEventArgs e) =>
        _viewModel.ClearDiagnosticLog();

    private void PreviousTownButton_Click(object sender, RoutedEventArgs e) =>
        _viewModel.SelectPreviousTown();

    private void PreviousOfficeButton_Click(object sender, RoutedEventArgs e) => _viewModel.MoveOfficeTown(-1);
    private void NextOfficeButton_Click(object sender, RoutedEventArgs e) => _viewModel.MoveOfficeTown(1);
    private void ApplyReserveButton_Click(object sender, RoutedEventArgs e) => _viewModel.ApplyReserveToAll();
    private void OpenRouteFolderButton_Click(object sender, RoutedEventArgs e) => OpenFolder(_viewModel.GetEffectiveRouteExportDirectory(), create: true);
    private void OpenGameRouteFolderButton_Click(object sender, RoutedEventArgs e) => OpenFolder(_viewModel.GameRouteDirectory, create: true);

    private void OpenFolder(string directory, bool create)
    {
        try
        {
            if (create)
                Directory.CreateDirectory(directory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(directory) { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show(this, L.F($"Der Ordner lässt sich nicht öffnen:\n{exception.Message}"), "P3Tool", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void NextTownButton_Click(object sender, RoutedEventArgs e) =>
        _viewModel.SelectNextTown();

    private void ExportTownDataButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string filePath = _viewModel.ExportTownData();
            MessageBox.Show(
                this,
                L.F($"Städte-Daten wurden exportiert nach:\n{filePath}"),
                L.T("Städte-Daten exportieren"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException
                or InvalidDataException
                or ArgumentException
                or IOException
                or UnauthorizedAccessException
                or System.Security.SecurityException)
        {
            MessageBox.Show(
                this,
                L.F($"Die Städte-Daten konnten nicht exportiert werden:\n{exception.Message}"),
                L.T("Export fehlgeschlagen"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ExportShipListButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string filePath = _viewModel.ExportShipList();
            MessageBox.Show(
                this,
                L.F($"Schiffsliste wurde exportiert nach:\n{filePath}"),
                L.T("Schiffsliste exportieren"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException
                or IOException
                or UnauthorizedAccessException
                or System.Security.SecurityException)
        {
            MessageBox.Show(
                this,
                L.F($"Die Schiffsliste konnte nicht exportiert werden:\n{exception.Message}"),
                L.T("Export fehlgeschlagen"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void BrowseExportDirectoryButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = L.T("Export-Ordner auswählen"),
            InitialDirectory = Directory.Exists(_viewModel.ExportDirectory) ? _viewModel.ExportDirectory : null
        };
        if (dialog.ShowDialog(this) == true)
            _viewModel.ExportDirectory = dialog.FolderName;
    }

    private void ResetExportDirectoryButton_Click(object sender, RoutedEventArgs e) =>
        _viewModel.ResetExportDirectory();

    private void BrowseRouteExportDirectoryButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = L.T("Routen-Ordner auswählen"),
            InitialDirectory = Directory.Exists(_viewModel.RouteExportDirectory) ? _viewModel.RouteExportDirectory : null
        };
        if (dialog.ShowDialog(this) == true)
            _viewModel.RouteExportDirectory = dialog.FolderName;
    }

    private void UseGameRouteDirectoryButton_Click(object sender, RoutedEventArgs e) => _viewModel.UseGameRouteDirectory();

    private void ResetRouteExportDirectoryButton_Click(object sender, RoutedEventArgs e) =>
        _viewModel.ResetRouteExportDirectory();

    private void ExportRoutesButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string directory = _viewModel.GetEffectiveRouteExportDirectory();
            IReadOnlyList<RoutePlan> routes = _viewModel.BuildRoutePlans();
            RouteFileExporter.Export(routes, directory);
            _viewModel.RouteExportResult = L.F($"{routes.Count} Dateien geschrieben ({DateTime.Now:HH:mm}).");
        }
        catch (Exception exception) when (
            exception is InvalidOperationException
                or InvalidDataException
                or ArgumentException
                or OverflowException
                or IOException
                or UnauthorizedAccessException
                or System.Security.SecurityException)
        {
            MessageBox.Show(
                this,
                L.F($"Die Routen konnten nicht exportiert werden:\n{exception.Message}"),
                L.T("Routenexport fehlgeschlagen"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    /// <summary>Tabellen, die nicht weiter rollen können, geben das Mausrad an die Seite weiter.</summary>
    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        DependencyObject? element = e.OriginalSource as DependencyObject;
        ScrollViewer? inner = null;
        while (element is Visual)
        {
            if (element is ScrollViewer viewer)
            {
                bool canScroll = e.Delta > 0 ? viewer.VerticalOffset > 0 : viewer.VerticalOffset < viewer.ScrollableHeight;
                if (canScroll)
                {
                    if (inner is not null)
                    {
                        e.Handled = true;
                        viewer.ScrollToVerticalOffset(viewer.VerticalOffset - e.Delta);
                    }
                    return;
                }
                inner ??= viewer;
            }
            element = VisualTreeHelper.GetParent(element);
        }
    }

    private void SelectAllRouteExportsButton_Click(object sender, RoutedEventArgs e) => _viewModel.SetAllRouteExports(true);

    private void SelectNoRouteExportsButton_Click(object sender, RoutedEventArgs e) => _viewModel.SetAllRouteExports(false);

    private void SelectAllHistoryGoodsButton_Click(object sender, RoutedEventArgs e) => _viewModel.SelectAllHistoryGoods(true);

    private void SelectNoHistoryGoodsButton_Click(object sender, RoutedEventArgs e) => _viewModel.SelectAllHistoryGoods(false);

    private void SelectMapShipsButton_Click(object sender, RoutedEventArgs e) => _viewModel.SelectListedMapShips(true);

    private void DeselectMapShipsButton_Click(object sender, RoutedEventArgs e) => _viewModel.SelectListedMapShips(false);

    private void ShowShipsOnMapButton_Click(object sender, RoutedEventArgs e)
    {
        List<ShipInfo> ships = ShipsGrid.SelectedItems.OfType<ShipInfo>().ToList();
        if (ships.Count == 0)
        {
            MessageBox.Show(this, L.T("Markiere zuerst ein oder mehrere Schiffe in der Liste."), L.T("Schiffe auf der Karte"), MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _viewModel.ShowOnMap(ships);
        ShipTabs.SelectedIndex = 1;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.HanseRows))
            HanseGrid.Items.Refresh();
        else if (e.PropertyName == nameof(MainViewModel.ComparisonRowHeader) && HanseGrid.Columns.Count > 0)
            HanseGrid.Columns[0].Header = _viewModel.ComparisonRowHeader;
        else if (e.PropertyName == nameof(MainViewModel.SupplyRows))
            SupplyGrid.Items.Refresh();
        else if (e.PropertyName == nameof(MainViewModel.Ships))
            ShipsGrid.Items.Refresh();
        else if (e.PropertyName == nameof(MainViewModel.HistoryColumns))
            AddValueColumns(HistoryGrid, 1, _viewModel.HistoryColumns, isMarked: false, width: 130);
        else if (e.PropertyName == nameof(MainViewModel.BalanceAreas))
            AddValueColumns(BalanceGrid, 1, _viewModel.BalanceAreas, width: 190);
        else if (e.PropertyName == nameof(MainViewModel.OtherSeasonHeader))
            OtherSeasonColumn.Header = _viewModel.OtherSeasonHeader;
    }

    private void UpdateTownColumns()
    {
        List<string> names = _viewModel.Towns.Select(town => town.NameDe).ToList();
        AddValueColumns(HanseGrid, 1, names);
        AddValueColumns(SupplyGrid, 2, names, isMarked: false);
        AddValueColumns(CollectGrid, 2, names, isMarked: false, width: 140);
    }

    private static void AddValueColumns(DataGrid grid, int fixedColumns, IReadOnlyList<string> headers, bool isMarked = true, double width = 92) =>
        TableColumns.Set(grid, fixedColumns, headers, isMarked, new DataGridLength(width));
}
