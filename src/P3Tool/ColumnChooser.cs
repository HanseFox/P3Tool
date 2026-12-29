using System.Collections.Specialized;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace P3Tool;

/// <summary>
/// Lässt den Nutzer Tabellenspalten ein- und ausblenden. Eine Tabelle nimmt teil, sobald sie
/// <c>local:ColumnChooser.Title</c> setzt; unter diesem deutschen Namen wird ihre Auswahl gespeichert.
/// </summary>
public static class ColumnChooser
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.RegisterAttached(
        "Title", typeof(string), typeof(ColumnChooser), new PropertyMetadata(null, OnTitleChanged));

    /// <summary>Höhe der Zeile mit dem Knopf „Spalten…“ in der Vorlage „TableTemplate“ (App.xaml).</summary>
    private const double ButtonRowHeight = 26;
    private static readonly HashSet<DataGrid> LoadedGrids = new();
    private static readonly Dictionary<string, HashSet<string>> HiddenColumns = Load();

    public static string? GetTitle(DependencyObject element) => (string?)element.GetValue(TitleProperty);
    public static void SetTitle(DependencyObject element, string? value) => element.SetValue(TitleProperty, value);

    private static void ShowMenu(DataGrid grid, UIElement target, PlacementMode placement)
    {
        var menu = new ContextMenu { PlacementTarget = target, Placement = placement };
        AddColumnItems(menu, grid);
        menu.IsOpen = true;
    }

    /// <summary>Steht direkt über der Tabelle nur ihre Überschrift, kommt der Knopf in deren Zeile, statt eine eigene zu belegen.</summary>
    private static void AlignWithTitle(DataGrid grid)
    {
        if (VisualTreeHelper.GetParent(grid) is StackPanel { Orientation: Orientation.Vertical } panel && panel.Children.IndexOf(grid) is > 0 and int index
            && panel.Children[index - 1] is TextBlock title && title.Style == (Style)Application.Current.FindResource("SectionTitleStyle"))
        {
            grid.Margin = new Thickness(grid.Margin.Left, grid.Margin.Top - ButtonRowHeight, grid.Margin.Right, grid.Margin.Bottom);
        }
    }

    private static void AddColumnItems(ItemsControl menu, DataGrid grid)
    {
        string title = GetTitle(grid)!;
        var showAll = new MenuItem { Header = L.T("Alle Spalten anzeigen") };
        showAll.Click += (_, _) =>
        {
            HiddenColumns.Remove(title);
            Save();
            ApplyAll(title);
        };
        menu.Items.Add(showAll);
        menu.Items.Add(new Separator());
        foreach (DataGridColumn column in grid.Columns.Where(column => column.Header is string).OrderBy(column => column.DisplayIndex))
        {
            string header = (string)column.Header;
            // Die erste Spalte benennt die Zeile und bleibt immer stehen.
            var item = new MenuItem
            {
                Header = header.Replace('\n', ' '), IsCheckable = true, StaysOpenOnClick = true, IsEnabled = grid.Columns.IndexOf(column) > 0,
                IsChecked = column.Visibility == Visibility.Visible
            };
            item.Click += (_, _) => SetHidden(title, header, !item.IsChecked);
            menu.Items.Add(item);
        }
    }

    private static void SetHidden(string title, string header, bool isHidden)
    {
        if (!HiddenColumns.TryGetValue(title, out HashSet<string>? hidden))
            HiddenColumns[title] = hidden = new HashSet<string>();
        if (isHidden)
            hidden.Add(L.Original(header));
        else
            hidden.RemoveWhere(key => L.T(key) == header);
        Save();
        ApplyAll(title);
    }

    private static void OnTitleChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not DataGrid grid || e.OldValue is not null)
            return;

        // Die Vorlage setzt den Knopf „Spalten…“ rechts über die Tabelle.
        grid.SetResourceReference(Control.TemplateProperty, "TableTemplate");
        grid.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, args) =>
        {
            if (args.OriginalSource is Button { Name: "ColumnsButton" } button)
                ShowMenu(grid, button, PlacementMode.Bottom);
        }));
        bool isAligned = false;
        NotifyCollectionChangedEventHandler columnsChanged = (_, _) => Apply(grid);
        grid.Loaded += (_, _) =>
        {
            TableColumns.FitHeaders(grid);
            if (!isAligned)
                AlignWithTitle(grid);
            isAligned = true;
            if (LoadedGrids.Add(grid))
                grid.Columns.CollectionChanged += columnsChanged;
            Apply(grid);
        };
        grid.Unloaded += (_, _) =>
        {
            if (LoadedGrids.Remove(grid))
                grid.Columns.CollectionChanged -= columnsChanged;
        };
        grid.PreviewMouseRightButtonUp += (_, args) =>
        {
            if (!IsHeader(args.OriginalSource as DependencyObject))
                return;
            ShowMenu(grid, grid, PlacementMode.MousePoint);
            args.Handled = true;
        };
    }

    private static bool IsHeader(DependencyObject? element)
    {
        while (element is Visual and not DataGrid)
        {
            if (element is DataGridColumnHeader)
                return true;
            element = VisualTreeHelper.GetParent(element);
        }

        return false;
    }

    private static void ApplyAll(string title)
    {
        foreach (DataGrid grid in LoadedGrids.Where(grid => GetTitle(grid) == title))
            Apply(grid);
    }

    private static void Apply(DataGrid grid)
    {
        HashSet<string>? hidden = HiddenColumns.GetValueOrDefault(GetTitle(grid) ?? string.Empty);
        for (int index = 1; index < grid.Columns.Count; index++)
        {
            DataGridColumn column = grid.Columns[index];
            if (column.Header is string header)
                column.Visibility = hidden?.Any(key => L.T(key) == header) == true ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "P3Tool", "table-columns.json");

    private static Dictionary<string, HashSet<string>> Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Dictionary<string, HashSet<string>>>(File.ReadAllText(FilePath)) ?? new();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            // Ohne lesbare Datei sind einfach alle Spalten sichtbar.
        }

        return new();
    }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(HiddenColumns, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(L.F($"Die Spaltenauswahl konnte nicht gespeichert werden:\n{exception.Message}"), L.T("Spalten auswählen"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
