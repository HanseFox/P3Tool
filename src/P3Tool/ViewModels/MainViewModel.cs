using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using P3Tool.Calculation;
using DataExport;
using Diagnostic;
using P3Tool.Services;

namespace P3Tool.ViewModels;

public sealed partial class MainViewModel : INotifyPropertyChanged
{
    private static readonly string DefaultExportDirectory = Path.Combine(GetDataRoot(), "Export");
    private static readonly string DefaultRouteExportDirectory = Path.Combine(GetDataRoot(), "Route");

    private string _exportDirectory = DefaultExportDirectory;
    private string _routeExportDirectory = DefaultRouteExportDirectory;
    private string _appSettingsMessage = string.Empty;
    private bool _isLoadingAppSettings;

    private NavigationItem _selectedNavigationItem;
    private string _statusText = L.T("Manuelle Aktualisierung");
    private Brush _statusBrush = Brushes.DarkOrange;
    private string _gameSummary = L.T("Kein Spiel verbunden");
    private string _lastUpdatedText = string.Empty;
    private bool _isOverviewPage = true;
    private bool _isHansePage;
    private bool _isConvoyPlannerPage;
    private bool _isSettingsPage;
    private bool _isAboutPage;
    private bool _isTownsPage;
    private bool _isDataBrowserPage;
    private bool _hasDataBrowserInfo;
    private string _dataBrowserProcessText = "—";
    private string _dataBrowserModuleBaseText = "—";
    private string _dataBrowserGameWorldText = "—";
    private string _dataBrowserTownsBaseText = "—";
    private string _dataBrowserOfficesCountText = "—";
    private string _dataBrowserTownsCountText = "—";
    private string _dataBrowserGameTimeRawText = "—";
    private ObservableCollection<DataBrowserTownRow> _dataBrowserTownRows = new();
    private readonly List<string> _diagnosticLogLines = new();
    private string _diagnosticLogText = string.Empty;
    private string _manualGameWorldAddressInput = string.Empty;
    private string _manualGameWorldError = string.Empty;
    private long? _manualGameWorldAddress;
    private bool _isLiveMode;
    private bool _showSkillDecimals;
    private bool _isRefreshing;
    private ObservableCollection<HanseRow> _hanseRows = new();
    private TownComparisonMetric _selectedComparisonMetric = TownComparisonMetric.Stock;
    private ObservableCollection<SupplyRow> _supplyRows = new();
    private ObservableCollection<TownSupplySettings> _townSupplySettings = new();
    private ObservableCollection<HubChoice> _hubChoices = new();
    private IReadOnlyList<TownSnapshot> _currentTowns = Array.Empty<TownSnapshot>();
    private readonly Dictionary<int, SavedTownSupplySettings> _savedTownSettings = new();
    private string _configurationMessage = string.Empty;
    private string _distanceMatrixStatus = string.Empty;
    private readonly DistanceMatrix? _distanceMatrix;
    private readonly ConsumptionTables? _consumptionTables;
    private readonly string? _consumptionTableError;
    private byte _currentMonth;
    private int _currentYear;
    private byte _currentDay;
    private ObservableCollection<ShipInfo> _ships = new();
    private bool _isShipsPage;
    private bool _isMerchantsPage;
    private bool _isBusinessesPage;
    private List<OwnBusinessDetailRow> _allOwnBusinessRows = new();
    private ObservableCollection<OwnBusinessDetailRow> _filteredOwnBusinessRows = new();
    private ObservableCollection<OwnBusinessSummaryRow> _ownBusinessSummaryRows = new();
    private ObservableCollection<string> _businessTownFilterChoices = new() { L.T("Alle Städte") };
    private ObservableCollection<string> _businessTypeFilterChoices = new() { L.T("Alle Betriebstypen") };
    private string _selectedBusinessTownFilter = L.T("Alle Städte");
    private string _selectedBusinessTypeFilter = L.T("Alle Betriebstypen");
    private string _businessesSummaryText = L.T("Noch keine Betriebsdaten geladen. Klicke auf „Jetzt aktualisieren“.");
    private string? _businessesErrorText;
    private ObservableCollection<MerchantRowViewModel> _merchants = new();
    private string _merchantSummaryText = L.T("Noch keine Händlerdaten geladen. Klicke auf „Jetzt aktualisieren“.");
    private bool _hasOverviewData;
    private string _overviewDateText = "—";
    private string _overviewSeasonText = "—";
    private string _overviewTotalPopulationText = "—";
    private string _overviewTownCountText = "—";
    private string _overviewShipCountText = "—";
    private string _overviewMerchantCountText = "—";
    private string _overviewOfficeCountText = "—";
    private string _overviewTotalTreasuryText = "—";
    private string _overviewRichText = "—";
    private string _overviewWealthyText = "—";
    private string _overviewPoorText = "—";
    private string _overviewBeggarText = "—";
    private bool _hasPlayerOverview;
    private string _overviewPlayerNameText = "—";
    private string _overviewPlayerMoneyText = "—";
    private string _overviewPlayerHometownText = "—";
    private string _overviewPlayerIdText = string.Empty;
    private string _overviewPlayerChildrenLabel = L.T("Kinder");
    private string _overviewPlayerBirthText = "—";
    private string _overviewPlayerSpouseText = "—";
    private string _overviewPlayerWeddingText = "—";
    private string _overviewPlayerChildrenText = "—";
    private string _overviewPlayerShipsText = "—";
    private string _overviewPlayerOfficesText = "—";
    private string _overviewPlayerBusinessesText = "—";
    private string _overviewPlayerOfficeTownsText = "—";

    public bool HasOverviewData { get => _hasOverviewData; private set => SetField(ref _hasOverviewData, value); }
    public string OverviewDateText { get => _overviewDateText; private set => SetField(ref _overviewDateText, value); }
    public string OverviewSeasonText { get => _overviewSeasonText; private set => SetField(ref _overviewSeasonText, value); }
    public string OverviewTotalPopulationText { get => _overviewTotalPopulationText; private set => SetField(ref _overviewTotalPopulationText, value); }
    public string OverviewTownCountText { get => _overviewTownCountText; private set => SetField(ref _overviewTownCountText, value); }
    public string OverviewShipCountText { get => _overviewShipCountText; private set => SetField(ref _overviewShipCountText, value); }
    public string OverviewMerchantCountText { get => _overviewMerchantCountText; private set => SetField(ref _overviewMerchantCountText, value); }
    public string OverviewOfficeCountText { get => _overviewOfficeCountText; private set => SetField(ref _overviewOfficeCountText, value); }
    public string OverviewTotalTreasuryText { get => _overviewTotalTreasuryText; private set => SetField(ref _overviewTotalTreasuryText, value); }
    public string OverviewRichText { get => _overviewRichText; private set => SetField(ref _overviewRichText, value); }
    public string OverviewWealthyText { get => _overviewWealthyText; private set => SetField(ref _overviewWealthyText, value); }
    public string OverviewPoorText { get => _overviewPoorText; private set => SetField(ref _overviewPoorText, value); }
    public string OverviewBeggarText { get => _overviewBeggarText; private set => SetField(ref _overviewBeggarText, value); }
    public bool HasPlayerOverview { get => _hasPlayerOverview; private set => SetField(ref _hasPlayerOverview, value); }
    public string OverviewPlayerNameText { get => _overviewPlayerNameText; private set => SetField(ref _overviewPlayerNameText, value); }
    public string OverviewPlayerMoneyText { get => _overviewPlayerMoneyText; private set => SetField(ref _overviewPlayerMoneyText, value); }
    public string OverviewPlayerHometownText { get => _overviewPlayerHometownText; private set => SetField(ref _overviewPlayerHometownText, value); }
    public string OverviewPlayerIdText { get => _overviewPlayerIdText; private set => SetField(ref _overviewPlayerIdText, value); }
    public string OverviewPlayerChildrenLabel { get => _overviewPlayerChildrenLabel; private set => SetField(ref _overviewPlayerChildrenLabel, value); }
    public string OverviewPlayerBirthText { get => _overviewPlayerBirthText; private set => SetField(ref _overviewPlayerBirthText, value); }
    public string OverviewPlayerWeddingText { get => _overviewPlayerWeddingText; private set => SetField(ref _overviewPlayerWeddingText, value); }
    public string OverviewPlayerSpouseText { get => _overviewPlayerSpouseText; private set => SetField(ref _overviewPlayerSpouseText, value); }
    public string OverviewPlayerChildrenText { get => _overviewPlayerChildrenText; private set => SetField(ref _overviewPlayerChildrenText, value); }
    public string OverviewPlayerShipsText { get => _overviewPlayerShipsText; private set => SetField(ref _overviewPlayerShipsText, value); }
    public string OverviewPlayerOfficesText { get => _overviewPlayerOfficesText; private set => SetField(ref _overviewPlayerOfficesText, value); }
    public string OverviewPlayerBusinessesText { get => _overviewPlayerBusinessesText; private set => SetField(ref _overviewPlayerBusinessesText, value); }
    public string OverviewPlayerOfficeTownsText { get => _overviewPlayerOfficeTownsText; private set => SetField(ref _overviewPlayerOfficeTownsText, value); }

    private bool _hasMerchants;
    private bool _exportOverviewSelected = true;
    private bool _exportTownComparisonSelected = true;
    private bool _exportTownsSelected = true;
    private bool _exportBusinessesSelected = true;
    private bool _exportMerchantsSelected = true;
    private bool _exportShipsSelected = true;
    private bool _exportRoutesSelected = true;
    private bool _exportTavernsSelected = true;
    private bool _exportConvoyPlannerSelected = true;
    private bool _exportDataBrowserSelected = true;
    private bool _exportTasksSelected = true;
    private bool _exportBalanceSelected = true;
    private bool _exportFinanceSelected = true;
    private bool _exportHistorySelected = true;
    private string? _gameProcessFilePath;
    private string? _lastGamePath;
    private ObservableCollection<TownChoice> _townChoices = new();
    private TownChoice? _selectedTownChoice;
    private TownId? _selectedTownId;
    private ObservableCollection<TownGoodDetailRow> _selectedTownGoods = new();
    private ObservableCollection<TownBusinessRow> _selectedTownBusinesses = new();
    private string _selectedTownTitle = string.Empty;
    private string _selectedTownIdText = string.Empty;
    private string _selectedTownTreasuryText = "—";
    private string _selectedTownRichText = "—";
    private string _selectedTownWealthyText = "—";
    private string _selectedTownPoorText = "—";
    private string _selectedTownBeggarText = "—";
    private string _selectedTownRichSatisfaction = "—";
    private string _selectedTownWealthySatisfaction = "—";
    private string _selectedTownPoorSatisfaction = "—";
    private string _selectedTownMissingGoodsText = string.Empty;
    private string _selectedTownTotalText = "—";
    private string _selectedTownSumRwpText = "—";
    private string? _selectedTownBusinessError;
    private bool _hasSelectedTown;
    private bool _hasNoSelectedTownBusinesses;
    private bool _isUpdatingTownChoices;

    public MainViewModel()
    {
        LoadSavedSettings();
        LoadAppSettings();
        try
        {
            string distancePath = Path.Combine(AppContext.BaseDirectory, "TabelValues", "Distances.csv");
            _distanceMatrix = DistanceMatrixRepository.Load(distancePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            DistanceMatrixStatus = L.F($"Distanzmatrix konnte nicht geladen werden: {exception.Message}");
        }

        try
        {
            string tablesDirectory = Path.Combine(AppContext.BaseDirectory, "TabelValues");
            _consumptionTables = ConsumptionTableRepository.Load(tablesDirectory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _consumptionTableError = exception.Message;
        }

        NavigationItems = new ObservableCollection<NavigationItem>
        {
            new("overview", L.T("Übersicht"), L.T("Übergeordnete Welt- und Spielerdaten aus dem laufenden Spiel."), string.Empty),
            new("tasks", L.T("Handlungsbedarf"), L.T("Was gerade Aufmerksamkeit braucht: Mangel, Gefahren, Ausbau, Betriebe, Termine und Hanseaufträge."), string.Empty),
            new("balance", L.T("Warenbilanz"), L.T("Mangel und Überschuss jeder Ware in der ganzen Hanse und je Regionallager, dazu die Importe von außerhalb der Hanse."), string.Empty),
            new("convoys", L.T("Konvoiplaner & Kontorverwalter"), L.T("Lademengen, Fahrzeiten, Regionallager und Anweisungen an die Kontorverwalter, dazu was zur Vollversorgung noch fehlt."), string.Empty),
            new("hanse", L.T("Städte-Vergleich"), L.T("Eine Kennzahl für alle Städte nebeneinander: Waren, Preise, Bevölkerung, Betriebe, Politik, Ausbau und Werften."), string.Empty),
            new("towns", L.T("Stadt-Übersicht"), L.T("Bevölkerung, Waren, Betriebe, Politik, Ausbau, Werft und Kneipe einer Stadt."), string.Empty),
            new("history", L.T("Verlauf"), L.T("Entwicklung von Vermögen, Einwohnern, Waren und Preisen als Grafik und Tabelle."), string.Empty),
            new("businesses", L.T("Betriebe"), L.T("Eigene Produktionsbetriebe und ihre Beschäftigten über alle Städte."), string.Empty),
            new("opponents", L.T("Händler-Übersicht"), L.T("Kontostand, Heimatstadt, Familie, Kontore, Schiffe und Betriebe aller Händler."), string.Empty),
            new("marriage", L.T("Heirat"), L.T("Dein Ehepartner oder der Stand der Vermittlung, dazu alle Porträts und was sie an Ansehen bringen."), string.Empty),
            new("finance", L.T("Kredite & Anteile"), L.T("Vergebene und aufgenommene Kredite, aktuelle Angebote der Kreditbüros und Handel mit Firmenanteilen."), string.Empty),
            new("ships", L.T("Schiffe"), L.T("Schiffe mit Ladung, Kapitän, Bewaffnung, Konvoi und Autoroute; ausgewählte Schiffe zeigt die Karte."), string.Empty),
            new("routes", L.T("Routen & Konvois"), L.T("Autorouten mit allen Halten und Ladeanweisungen sowie die Schiffe jedes Konvois."), string.Empty),
            new("taverns", L.T("Kneipen-Suche"), L.T("Personen und Aufträge in den Kneipen aller Städte."), string.Empty),
            new("calculators", L.T("Rechner"), L.T("Handelsmengen, Kredite, Feste und Bestechungen. Kreditrisiko und Bestechung sind noch nicht mit der Spielanzeige abgeglichen."), string.Empty),
            new("data", L.T("Datenbrowser"), L.T("Sämtliche Datensätze des Spiels, Angabe für Angabe beschrieben, und die Speicheradressen."), string.Empty),
            new("settings", L.T("Einstellungen"), L.T("Aktualisierungsverhalten und Anwendungseinstellungen."), string.Empty),
            new("about", L.T("Über P3Tool"), L.T("Versionsnummer, Credits und Copyright."), string.Empty)
        };

        Towns = new ObservableCollection<TownSnapshot>();
        ComparisonMetricChoices = new ObservableCollection<ComparisonMetricChoice>
        {
            new(TownComparisonMetric.Stock, L.T("Warenbestand (Vorrat)")),
            new(TownComparisonMetric.BuyPrice, L.T("Kaufpreis je Einheit")),
            new(TownComparisonMetric.SellPrice, L.T("Verkaufspreis je Einheit")),
            new(TownComparisonMetric.Supply, L.T("Mangel und Überschuss")),
            new(TownComparisonMetric.Production, L.T("Produktion / Woche: gesamt")),
            new(TownComparisonMetric.TownProduction, L.T("Produktion / Woche: stadteigene Betriebe")),
            new(TownComparisonMetric.OwnProduction, L.T("Produktion / Woche: eigene Betriebe")),
            new(TownComparisonMetric.RivalProduction, L.T("Produktion / Woche: gegnerische Betriebe")),
            new(TownComparisonMetric.Consumption, L.T("Verbrauch / Woche: gesamt")),
            new(TownComparisonMetric.CitizenConsumption, L.T("Verbrauch / Woche: Bürger")),
            new(TownComparisonMetric.TownConsumption, L.T("Verbrauch / Woche: stadteigene Betriebe")),
            new(TownComparisonMetric.OwnConsumption, L.T("Verbrauch / Woche: eigene Betriebe")),
            new(TownComparisonMetric.RivalConsumption, L.T("Verbrauch / Woche: gegnerische Betriebe")),
            new(TownComparisonMetric.GoodBalance, L.T("Bilanz / Woche (Produktion − Verbrauch)")),
            new(TownComparisonMetric.Efficiency, L.T("Effizienz (+ / −)")),
            new(TownComparisonMetric.Weapons, L.T("Waffen beim Waffenschmied")),
            new(TownComparisonMetric.Treasury, L.T("Stadtkassen")),
            new(TownComparisonMetric.Population, L.T("Bevölkerung")),
            new(TownComparisonMetric.Satisfaction, L.T("Bürgerzufriedenheit")),
            new(TownComparisonMetric.OwnBusinesses, L.T("Eigene Betriebe")),
            new(TownComparisonMetric.AllBusinesses, L.T("Alle Betriebe")),
            new(TownComparisonMetric.Occupancy, L.T("Häuser-Auslastung")),
            new(TownComparisonMetric.Politics, L.T("Politik, Steuern und Ansehen")),
            new(TownComparisonMetric.Buildings, L.T("Stadtausbau")),
            new(TownComparisonMetric.Shipyards, L.T("Werften"))
        };
        ShipTypeChoices = new ObservableCollection<ShipTypeChoice>
        {
            new(ConvoyShipType.Kraier, L.T("Kraier")),
            new(ConvoyShipType.Schnigge, L.T("Schnigge")),
            new(ConvoyShipType.Holk, L.T("Holk")),
            new(ConvoyShipType.Kogge, L.T("Kogge"))
        };
        _selectedNavigationItem = NavigationItems[0];
        SelectedNavigationItem = NavigationItems.FirstOrDefault(item => item.Key == AppLanguage.StartPage) ?? NavigationItems[0];
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? TownsChanged;

    public ObservableCollection<NavigationItem> NavigationItems { get; }
    public ObservableCollection<TownSnapshot> Towns { get; }
    public ObservableCollection<ComparisonMetricChoice> ComparisonMetricChoices { get; }
    public ObservableCollection<ShipTypeChoice> ShipTypeChoices { get; }
    public ObservableCollection<TownSupplySettings> TownSupplySettings
    {
        get => _townSupplySettings;
        private set => SetField(ref _townSupplySettings, value);
    }
    public ObservableCollection<HubChoice> HubChoices
    {
        get => _hubChoices;
        private set => SetField(ref _hubChoices, value);
    }

    public NavigationItem SelectedNavigationItem
    {
        get => _selectedNavigationItem;
        set
        {
            if (ReferenceEquals(_selectedNavigationItem, value))
                return;
            _selectedNavigationItem = value;
            UpdatePage(value.Key);
            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentPage));
            IsOverviewPage = value.Key == "overview";
            IsHansePage = value.Key == "hanse";
            IsTasksPage = value.Key == "tasks";
            IsBalancePage = value.Key == "balance";
            IsHistoryPage = value.Key == "history";
            IsFinancePage = value.Key == "finance";
            IsConvoyPlannerPage = value.Key == "convoys";
            IsSettingsPage = value.Key == "settings";
            IsMarriagePage = value.Key == "marriage";
            IsAboutPage = value.Key == "about";
            IsTownsPage = value.Key == "towns";
            IsDataBrowserPage = value.Key == "data";
            IsBusinessesPage = value.Key == "businesses";
            IsMerchantsPage = value.Key == "opponents";
            IsShipsPage = value.Key == "ships";
            IsRoutesPage = value.Key == "routes";
            IsTavernsPage = value.Key == "taverns";
            IsCalculatorsPage = value.Key == "calculators";
        }
    }

    public NavigationItem CurrentPage => SelectedNavigationItem;
    public string StatusText { get => _statusText; private set => SetField(ref _statusText, value); }
    public Brush StatusBrush { get => _statusBrush; private set => SetField(ref _statusBrush, value); }
    public string GameSummary { get => _gameSummary; private set => SetField(ref _gameSummary, value); }
    public string LastUpdatedText { get => _lastUpdatedText; private set => SetField(ref _lastUpdatedText, value); }
    public bool IsOverviewPage { get => _isOverviewPage; private set => SetField(ref _isOverviewPage, value); }
    public bool IsHansePage { get => _isHansePage; private set => SetField(ref _isHansePage, value); }
    public bool IsConvoyPlannerPage { get => _isConvoyPlannerPage; private set => SetField(ref _isConvoyPlannerPage, value); }
    public bool IsAboutPage { get => _isAboutPage; private set => SetField(ref _isAboutPage, value); }

    private string _language = AppLanguage.Automatic;
    private string? _lastGameLanguage;

    public IReadOnlyList<LanguageChoice> LanguageChoices { get; } = AppLanguage.All
        .Select(entry => new LanguageChoice(entry.Code, entry.Name))
        .Prepend(new LanguageChoice(AppLanguage.Automatic, L.T("Automatisch (wie das Spiel)"))).ToList();

    /// <summary>Gewählte Sprache; eine Änderung startet P3Tool neu.</summary>
    public string SelectedLanguage
    {
        get => _language;
        set
        {
            if (value is null || value == _language)
                return;
            _language = value;
            SaveAppSettings();
            OnPropertyChanged();
            if ((AppLanguage.Find(value) ?? AppLanguage.DetectRunningGame() ?? AppLanguage.Find(_lastGameLanguage)) is Language language)
                SwitchTo(language);
        }
    }

    /// <summary>Folgt der Sprache des gerade verbundenen Spiels, wenn keine feste gewählt ist.</summary>
    private void FollowGameLanguage(Language? gameLanguage)
    {
        if (gameLanguage is not Language language)
            return;
        string code = AppLanguage.GetCode(language);
        if (_lastGameLanguage != code)
        {
            _lastGameLanguage = code;
            SaveAppSettings();
        }

        if (_language == AppLanguage.Automatic)
            SwitchTo(language);
    }

    private void SwitchTo(Language language)
    {
        if (language != L.Current)
            AppLanguage.Restart(language, SelectedNavigationItem.Key);
    }

    /// <summary>Versionsnummer aus der Projektdatei.</summary>
    public string VersionText { get; } = L.F($"Version {typeof(MainViewModel).Assembly.GetName().Version?.ToString(2)}");
    public bool IsSettingsPage { get => _isSettingsPage; private set => SetField(ref _isSettingsPage, value); }
    public bool IsTownsPage { get => _isTownsPage; private set => SetField(ref _isTownsPage, value); }
    public bool IsDataBrowserPage { get => _isDataBrowserPage; private set => SetField(ref _isDataBrowserPage, value); }
    public bool IsBusinessesPage { get => _isBusinessesPage; private set => SetField(ref _isBusinessesPage, value); }
    public ObservableCollection<OwnBusinessDetailRow> FilteredOwnBusinessRows { get => _filteredOwnBusinessRows; private set => SetField(ref _filteredOwnBusinessRows, value); }
    public ObservableCollection<OwnBusinessSummaryRow> OwnBusinessSummaryRows { get => _ownBusinessSummaryRows; private set => SetField(ref _ownBusinessSummaryRows, value); }
    public ObservableCollection<string> BusinessTownFilterChoices { get => _businessTownFilterChoices; private set => SetField(ref _businessTownFilterChoices, value); }
    public ObservableCollection<string> BusinessTypeFilterChoices { get => _businessTypeFilterChoices; private set => SetField(ref _businessTypeFilterChoices, value); }
    public string SelectedBusinessTownFilter
    {
        get => _selectedBusinessTownFilter;
        set
        {
            if (SetField(ref _selectedBusinessTownFilter, value))
                ApplyBusinessFilters();
        }
    }
    public string SelectedBusinessTypeFilter
    {
        get => _selectedBusinessTypeFilter;
        set
        {
            if (SetField(ref _selectedBusinessTypeFilter, value))
                ApplyBusinessFilters();
        }
    }
    public string BusinessesSummaryText { get => _businessesSummaryText; private set => SetField(ref _businessesSummaryText, value); }
    public string? BusinessesErrorText
    {
        get => _businessesErrorText;
        private set
        {
            if (SetField(ref _businessesErrorText, value))
                OnPropertyChanged(nameof(HasBusinessesError));
        }
    }
    public bool HasBusinessesError => !string.IsNullOrEmpty(BusinessesErrorText);
    public bool IsMerchantsPage { get => _isMerchantsPage; private set => SetField(ref _isMerchantsPage, value); }
    public ObservableCollection<MerchantRowViewModel> Merchants { get => _merchants; private set => SetField(ref _merchants, value); }
    public string MerchantSummaryText { get => _merchantSummaryText; private set => SetField(ref _merchantSummaryText, value); }
    public bool HasMerchants { get => _hasMerchants; private set => SetField(ref _hasMerchants, value); }
    public bool HasDataBrowserInfo { get => _hasDataBrowserInfo; private set => SetField(ref _hasDataBrowserInfo, value); }
    public string DataBrowserProcessText { get => _dataBrowserProcessText; private set => SetField(ref _dataBrowserProcessText, value); }
    public string DataBrowserModuleBaseText { get => _dataBrowserModuleBaseText; private set => SetField(ref _dataBrowserModuleBaseText, value); }
    public string DataBrowserGameWorldText { get => _dataBrowserGameWorldText; private set => SetField(ref _dataBrowserGameWorldText, value); }
    public string DataBrowserTownsBaseText { get => _dataBrowserTownsBaseText; private set => SetField(ref _dataBrowserTownsBaseText, value); }
    public string DataBrowserOfficesCountText { get => _dataBrowserOfficesCountText; private set => SetField(ref _dataBrowserOfficesCountText, value); }
    public string DataBrowserTownsCountText { get => _dataBrowserTownsCountText; private set => SetField(ref _dataBrowserTownsCountText, value); }
    public string DataBrowserGameTimeRawText { get => _dataBrowserGameTimeRawText; private set => SetField(ref _dataBrowserGameTimeRawText, value); }
    public ObservableCollection<DataBrowserTownRow> DataBrowserTownRows { get => _dataBrowserTownRows; private set => SetField(ref _dataBrowserTownRows, value); }
    public bool IsShipsPage { get => _isShipsPage; private set => SetField(ref _isShipsPage, value); }
    public bool CanExportRoutes => _currentTowns.Count > 0;
    public bool CanExportTownData => _currentTowns.Count > 0 && _currentDay > 0 && _currentMonth > 0;
    public bool CanExportWorkbook =>
        _currentTowns.Count > 0
        && _currentDay > 0
        && _currentMonth > 0
        && (ExportOverviewSelected
            || ExportTownComparisonSelected
            || ExportTownsSelected
            || ExportBusinessesSelected
            || ExportMerchantsSelected
            || ExportShipsSelected
            || ExportRoutesSelected
            || ExportTavernsSelected
            || ExportConvoyPlannerSelected
            || ExportDataBrowserSelected
            || ExportTasksSelected
            || ExportBalanceSelected
            || ExportFinanceSelected
            || ExportHistorySelected);
    public bool ExportHistorySelected { get => _exportHistorySelected; set { if (SetField(ref _exportHistorySelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportTasksSelected { get => _exportTasksSelected; set { if (SetField(ref _exportTasksSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportBalanceSelected { get => _exportBalanceSelected; set { if (SetField(ref _exportBalanceSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportFinanceSelected { get => _exportFinanceSelected; set { if (SetField(ref _exportFinanceSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportOverviewSelected { get => _exportOverviewSelected; set { if (SetField(ref _exportOverviewSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportTownComparisonSelected { get => _exportTownComparisonSelected; set { if (SetField(ref _exportTownComparisonSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportTownsSelected { get => _exportTownsSelected; set { if (SetField(ref _exportTownsSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportBusinessesSelected { get => _exportBusinessesSelected; set { if (SetField(ref _exportBusinessesSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportMerchantsSelected { get => _exportMerchantsSelected; set { if (SetField(ref _exportMerchantsSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportShipsSelected { get => _exportShipsSelected; set { if (SetField(ref _exportShipsSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportRoutesSelected { get => _exportRoutesSelected; set { if (SetField(ref _exportRoutesSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportTavernsSelected { get => _exportTavernsSelected; set { if (SetField(ref _exportTavernsSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportConvoyPlannerSelected { get => _exportConvoyPlannerSelected; set { if (SetField(ref _exportConvoyPlannerSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public bool ExportDataBrowserSelected { get => _exportDataBrowserSelected; set { if (SetField(ref _exportDataBrowserSelected, value)) { OnPropertyChanged(nameof(CanExportWorkbook)); SaveAppSettings(); } } }
    public string ExportDirectory
    {
        get => _exportDirectory;
        set
        {
            if (SetField(ref _exportDirectory, value))
                SaveAppSettings();
        }
    }
    public string RouteExportDirectory
    {
        get => _routeExportDirectory;
        set
        {
            if (!SetField(ref _routeExportDirectory, value))
                return;
            SaveAppSettings();
            OnPropertyChanged(nameof(RouteExportHint));
            UpdateTransfers();
        }
    }
    public string AppSettingsMessage
    {
        get => _appSettingsMessage;
        private set
        {
            if (SetField(ref _appSettingsMessage, value))
                OnPropertyChanged(nameof(HasAppSettingsMessage));
        }
    }
    public bool HasAppSettingsMessage => !string.IsNullOrEmpty(AppSettingsMessage);
    public long? SavedManualGameWorldAddress => _manualGameWorldAddress;
    internal IReadOnlyList<OwnBusinessDetailRow> AllOwnBusinessRows => _allOwnBusinessRows;
    public bool CanExportShips => _latestSnapshot?.Ships?.Count > 0 || Ships.Count > 0;
    public ObservableCollection<TownChoice> TownChoices { get => _townChoices; private set => SetField(ref _townChoices, value); }
    public TownChoice? SelectedTownChoice
    {
        get => _selectedTownChoice;
        set
        {
            if (Equals(_selectedTownChoice, value))
                return;
            _selectedTownChoice = value;
            OnPropertyChanged();
            if (!_isUpdatingTownChoices)
            {
                _selectedTownId = value?.TownId;
                RebuildSelectedTownDetails();
            }
        }
    }
    public ObservableCollection<TownGoodDetailRow> SelectedTownGoods { get => _selectedTownGoods; private set => SetField(ref _selectedTownGoods, value); }
    public ObservableCollection<TownBusinessRow> SelectedTownBusinesses { get => _selectedTownBusinesses; private set => SetField(ref _selectedTownBusinesses, value); }
    public string SelectedTownTitle { get => _selectedTownTitle; private set => SetField(ref _selectedTownTitle, value); }
    public string SelectedTownIdText { get => _selectedTownIdText; private set => SetField(ref _selectedTownIdText, value); }
    public string SelectedTownTreasuryText { get => _selectedTownTreasuryText; private set => SetField(ref _selectedTownTreasuryText, value); }
    public string SelectedTownRichText { get => _selectedTownRichText; private set => SetField(ref _selectedTownRichText, value); }
    public string SelectedTownWealthyText { get => _selectedTownWealthyText; private set => SetField(ref _selectedTownWealthyText, value); }
    public string SelectedTownPoorText { get => _selectedTownPoorText; private set => SetField(ref _selectedTownPoorText, value); }
    public string SelectedTownRichSatisfaction { get => _selectedTownRichSatisfaction; private set => SetField(ref _selectedTownRichSatisfaction, value); }
    public string SelectedTownWealthySatisfaction { get => _selectedTownWealthySatisfaction; private set => SetField(ref _selectedTownWealthySatisfaction, value); }
    public string SelectedTownPoorSatisfaction { get => _selectedTownPoorSatisfaction; private set => SetField(ref _selectedTownPoorSatisfaction, value); }
    public string SelectedTownMissingGoodsText { get => _selectedTownMissingGoodsText; private set => SetField(ref _selectedTownMissingGoodsText, value); }
    public string SelectedTownBeggarText { get => _selectedTownBeggarText; private set => SetField(ref _selectedTownBeggarText, value); }
    public string SelectedTownTotalText { get => _selectedTownTotalText; private set => SetField(ref _selectedTownTotalText, value); }
    public string SelectedTownSumRwpText { get => _selectedTownSumRwpText; private set => SetField(ref _selectedTownSumRwpText, value); }
    public string? SelectedTownBusinessError
    {
        get => _selectedTownBusinessError;
        private set
        {
            if (SetField(ref _selectedTownBusinessError, value))
                OnPropertyChanged(nameof(HasSelectedTownBusinessError));
        }
    }
    public bool HasSelectedTownBusinessError => !string.IsNullOrEmpty(SelectedTownBusinessError);
    public bool HasSelectedTown { get => _hasSelectedTown; private set => SetField(ref _hasSelectedTown, value); }
    public bool HasNoSelectedTownBusinesses { get => _hasNoSelectedTownBusinesses; private set => SetField(ref _hasNoSelectedTownBusinesses, value); }
    public bool CanNavigateTowns => _currentTowns.Count > 1;
    public ObservableCollection<ShipInfo> Ships { get => _ships; private set => SetField(ref _ships, value); }
    public bool IsMultipleHubsSelected => TownSupplySettings.Count(settings => settings.IsHub) > 1;
    public string ConfigurationMessage { get => _configurationMessage; private set => SetField(ref _configurationMessage, value); }
    public string DistanceMatrixStatus { get => _distanceMatrixStatus; private set => SetField(ref _distanceMatrixStatus, value); }
    public bool IsLiveMode
    {
        get => _isLiveMode;
        set
        {
            if (!SetField(ref _isLiveMode, value))
                return;
            OnPropertyChanged(nameof(CanRefresh));
            SaveAppSettings();
        }
    }

    /// <summary>Kapitänswerte mit Nachkommastelle statt wie im Spiel abgerundet anzeigen und exportieren.</summary>
    public bool ShowSkillDecimals
    {
        get => _showSkillDecimals;
        set
        {
            if (SetField(ref _showSkillDecimals, value))
                SaveAppSettings();
        }
    }
    public bool IsRefreshing
    {
        get => _isRefreshing;
        private set
        {
            if (!SetField(ref _isRefreshing, value))
                return;
            OnPropertyChanged(nameof(CanRefresh));
        }
    }
    public bool CanRefresh => !IsLiveMode && !IsRefreshing;
    public bool CanRetryConnection => !IsRefreshing;
    public string DiagnosticLogText { get => _diagnosticLogText; private set => SetField(ref _diagnosticLogText, value); }
    public string ManualGameWorldAddressInput
    {
        get => _manualGameWorldAddressInput;
        set
        {
            if (SetField(ref _manualGameWorldAddressInput, value))
                ManualGameWorldError = string.Empty;
        }
    }
    public string ManualGameWorldError
    {
        get => _manualGameWorldError;
        private set
        {
            if (SetField(ref _manualGameWorldError, value))
                OnPropertyChanged(nameof(HasManualGameWorldError));
        }
    }
    public bool HasManualGameWorldError => !string.IsNullOrEmpty(ManualGameWorldError);
    public bool IsManualGameWorldActive => _manualGameWorldAddress.HasValue;
    public string ManualGameWorldStatusText => _manualGameWorldAddress is long addr
        ? L.F($"Modus: Manuelle Adresse (0x{addr:X8})")
        : L.T("Modus: Automatische Erkennung");
    public ObservableCollection<HanseRow> HanseRows
    {
        get => _hanseRows;
        private set => SetField(ref _hanseRows, value);
    }
    public TownComparisonMetric SelectedComparisonMetric
    {
        get => _selectedComparisonMetric;
        set
        {
            if (!SetField(ref _selectedComparisonMetric, value))
                return;
            OnPropertyChanged(nameof(ComparisonRowHeader));
            OnPropertyChanged(nameof(ComparisonDescriptionText));
            HanseRows = BuildHanseRows(_currentTowns, _selectedComparisonMetric);
        }
    }
    public string ComparisonRowHeader => _selectedComparisonMetric switch
    {
        TownComparisonMetric.Treasury or TownComparisonMetric.Population or TownComparisonMetric.Satisfaction
            or TownComparisonMetric.Occupancy or TownComparisonMetric.Politics or TownComparisonMetric.Buildings => L.T("Kennzahl"),
        TownComparisonMetric.OwnBusinesses or TownComparisonMetric.AllBusinesses => L.T("Betriebstyp"),
        TownComparisonMetric.Shipyards => L.T("Schiffstyp"),
        TownComparisonMetric.Weapons => L.T("Waffe"),
        _ => L.T("Ware")
    };
    public string ComparisonDescriptionText => _selectedComparisonMetric switch
    {
        TownComparisonMetric.Stock => L.T("Aktueller Marktplatz-Lagerbestand je Ware und Stadt."),
        TownComparisonMetric.BuyPrice => L.T("Kaufpreis je Last bzw. Fass; grün = günstig (höchstens 90% des Grundpreises), rot = Mangel (ab 140% oder kein Vorrat)."),
        TownComparisonMetric.SellPrice => L.T("Verkaufspreis je Last bzw. Fass; rot = Mangel in der Stadt (sie zahlt mindestens 140% des Grundpreises), grün = Überschuss (höchstens 90%)."),
        TownComparisonMetric.Treasury => L.T("Geld in der Stadtkasse. Der Warenmarkt hängt nicht davon ab, wohl aber Sold, Mauerbau und Auslieger."),
        TownComparisonMetric.Production => L.T("Wöchentliche Produktion aller Betriebe und tägliche Importe von außerhalb der Hanse; leer = die Ware kann dort nicht hergestellt werden."),
        TownComparisonMetric.TownProduction or TownComparisonMetric.OwnProduction or TownComparisonMetric.RivalProduction =>
            L.T("Wöchentliche Produktion nur dieser Betriebe; leer = die Ware kann dort nicht hergestellt werden."),
        TownComparisonMetric.Consumption => L.T("Wöchentlicher Verbrauch der Bürger und aller Betriebe zusammen."),
        TownComparisonMetric.CitizenConsumption or TownComparisonMetric.TownConsumption or TownComparisonMetric.OwnConsumption
            or TownComparisonMetric.RivalConsumption => L.T("Wöchentlicher Verbrauch nur dieses Verursachers."),
        TownComparisonMetric.GoodBalance => L.T("Produktion minus Verbrauch je Woche; grün = die Stadt hat übrig, rot = sie muss versorgt werden."),
        TownComparisonMetric.Weapons => L.T("Vorrat des Waffenschmieds (noch nicht mit der Spielanzeige abgeglichen)."),
        TownComparisonMetric.Efficiency => L.T("Grün = effizient (100%), gelb = ineffizient (75%), leer = dort nicht herstellbar."),
        TownComparisonMetric.Population => L.T("Bevölkerung (Reiche, Wohlhabende, Arme, Bettler, Gesamt) je Stadt."),
        TownComparisonMetric.Satisfaction => L.T("Zufriedenheit der Reichen, Wohlhabenden und Armen je Stadt (für Bettler führt das Spiel keine)."),
        TownComparisonMetric.OwnBusinesses => L.T("Eigene Produktionsbetriebe je Stadt (berechnet aus Arbeitsplätzen ÷ 30 bzw. 15 für Ziegelei/Pechkocher)."),
        TownComparisonMetric.AllBusinesses => L.T("Fertige Produktionsbetriebe aller Händler je Stadt."),
        TownComparisonMetric.Occupancy => L.F($"Belegte Wohnplätze je Gruppe (rot ab {HighOccupancyPercent}%, einstellbar) sowie Anzahl der Häuser und ihr Anteil an allen Wohnhäusern."),
        TownComparisonMetric.Supply => L.T("Rot: Mangel = weniger als ein Wochenbedarf. Gelb: Preis hoch = die Stadt zahlt mehr als das 1,4-Fache. Grün: Überschuss = ein Teil verschwindet täglich."),
        TownComparisonMetric.Politics => L.T("Lage, Bürgermeister, Wahltermin, Badhaus, Auslieger, Steuern sowie dein Rang und Ansehen je Stadt."),
        TownComparisonMetric.Buildings => L.T("Fertige öffentliche Gebäude, Straßen, Kirche und Stadtmauer mit Ausbaustufe; - = dort nicht möglich."),
        TownComparisonMetric.Shipyards => L.T("Mögliche Qualitätsstufe (0 bis 3) je Schiffstyp; — = nicht baubar."),
        _ => string.Empty
    };
    public ObservableCollection<SupplyRow> SupplyRows
    {
        get => _supplyRows;
        private set => SetField(ref _supplyRows, value);
    }

    public void SetStatus(string status)
    {
        StatusText = status;
        StatusBrush = status.StartsWith(L.T("Verbunden"), StringComparison.Ordinal)
            ? Brushes.SeaGreen
            : status.StartsWith(L.T("Fehler"), StringComparison.Ordinal)
                ? Brushes.Firebrick
                : Brushes.DarkOrange;
    }

    public void SetRefreshing(bool isRefreshing)
    {
        IsRefreshing = isRefreshing;
        if (isRefreshing)
            SetStatus(L.T("Aktualisiere Spieldaten"));
        OnPropertyChanged(nameof(CanRetryConnection));
    }

    public void AppendDiagnosticLog(string entry)
    {
        const int maxLines = 200;
        _diagnosticLogLines.Add(entry);
        if (_diagnosticLogLines.Count > maxLines)
            _diagnosticLogLines.RemoveRange(0, _diagnosticLogLines.Count - maxLines);
        DiagnosticLogText = string.Join(Environment.NewLine, _diagnosticLogLines);
    }

    public void ClearDiagnosticLog()
    {
        _diagnosticLogLines.Clear();
        DiagnosticLogText = string.Empty;
    }

    public bool TryParseManualGameWorldAddress(out long address)
    {
        address = 0;
        string cleaned = ManualGameWorldAddressInput
            .Trim()
            .Replace("0x", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace(" ", string.Empty);

        if (string.IsNullOrEmpty(cleaned)
            || !long.TryParse(cleaned, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long parsed)
            || parsed <= 0
            || parsed > uint.MaxValue)
        {
            ManualGameWorldError = L.T("Bitte gib eine gültige 32-Bit-Hex-Adresse ein (z. B. 006DE4A0 oder 0x006DE4A0).");
            return false;
        }

        ManualGameWorldError = string.Empty;
        address = parsed;
        return true;
    }

    public void SetManualGameWorldAddressState(long? address)
    {
        _manualGameWorldAddress = address;
        if (address is long value)
            ManualGameWorldAddressInput = $"0x{value:X8}";
        OnPropertyChanged(nameof(IsManualGameWorldActive));
        OnPropertyChanged(nameof(ManualGameWorldStatusText));
        SaveAppSettings();
    }

    /// <summary>Ordner neben P3Tool.exe; „Dokumente“, wenn dort nicht geschrieben werden darf (z. B. unter „Programme“).</summary>
    private static string GetDataRoot()
    {
        string directory = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
        try
        {
            using (File.Create(Path.Combine(directory, $"schreibtest-{Environment.ProcessId}.tmp"), 1, FileOptions.DeleteOnClose)) { }
            return directory;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "P3Tool");
        }
    }

    public void ResetExportDirectory() => ExportDirectory = DefaultExportDirectory;
    public void ResetRouteExportDirectory() => RouteExportDirectory = DefaultRouteExportDirectory;

    private string GetEffectiveExportDirectory() =>
        string.IsNullOrWhiteSpace(ExportDirectory) ? DefaultExportDirectory : ExportDirectory.Trim();

    public string GetEffectiveRouteExportDirectory() =>
        string.IsNullOrWhiteSpace(RouteExportDirectory) ? DefaultRouteExportDirectory : RouteExportDirectory.Trim();

    // Seiten, deren Anzeige noch auf einem älteren Stand ist. WPF ordnet auch die Tabellen
    // unsichtbarer Seiten neu an; deshalb wird nur die offene Seite sofort aktualisiert,
    // die übrigen beim Öffnen und vor einem Export.
    private readonly HashSet<string> _outdatedPages = new();
    private GameSnapshot? _latestSnapshot;

    private void UpdatePage(string key)
    {
        if (_latestSnapshot is not GameSnapshot snapshot || !_outdatedPages.Remove(key))
            return;

        switch (key)
        {
            case "overview": UpdateOverview(snapshot); break;
            case "tasks": UpdateTasks(snapshot); break;
            case "balance": UpdateBalance(snapshot.Towns); break;
            case "finance": UpdateFinance(snapshot); break;
            case "history": UpdateHistory(snapshot); break;
            case "convoys": RebuildSupplyRows(); break;
            case "hanse": HanseRows = BuildHanseRows(snapshot.Towns, _selectedComparisonMetric); break;
            case "towns": RebuildSelectedTownDetails(); break;
            case "businesses": UpdateBusinesses(snapshot.Towns); break;
            case "opponents" when snapshot.Merchants is not null:
                UpdateMerchants(BuildMerchantRows(snapshot.Merchants, snapshot.Ships, snapshot.GameTimeRaw, snapshot.World));
                break;
            case "ships" when snapshot.Ships is not null:
                Ships = new ObservableCollection<ShipInfo>(snapshot.Ships);
                UpdateMap(snapshot);
                break;
            case "routes": UpdateRoutes(snapshot); break;
            case "marriage": UpdateMarriage(snapshot); break;
            case "taverns": UpdateTaverns(snapshot.Towns); break;
            case "calculators": UpdateCalculatorTowns(snapshot.Towns); break;
            case "data": UpdateDataBrowser(snapshot); break;
        }
    }

    private void UpdateAllPages()
    {
        foreach (NavigationItem item in NavigationItems)
            UpdatePage(item.Key);
    }

    public void UpdateSnapshot(GameSnapshot snapshot)
    {
        _latestSnapshot = snapshot;
        _world = snapshot.World;
        _outdatedPages.UnionWith(NavigationItems.Select(item => item.Key));
        RecordHistory(snapshot);
        _currentTowns = snapshot.Towns;
        _currentMonth = snapshot.Month;
        _currentYear = snapshot.Year;
        _currentDay = snapshot.Day;
        _gameProcessFilePath = snapshot.ProcessFilePath;
        GameTheme.Apply(_gameProcessFilePath);
        if (_gameProcessFilePath is not null && _lastGamePath != _gameProcessFilePath)
        {
            _lastGamePath = _gameProcessFilePath;
            SaveAppSettings();
        }

        OnPropertyChanged(nameof(CanExportRoutes));
        OnPropertyChanged(nameof(CanExportTownData));
        OnPropertyChanged(nameof(CanExportWorkbook));
        bool townsChanged = Towns.Count != snapshot.Towns.Count
            || Towns.Where((town, index) => town.Id != snapshot.Towns[index].Id).Any();

        if (townsChanged)
        {
            Towns.Clear();
            foreach (TownSnapshot town in snapshot.Towns)
                Towns.Add(town);
            UpdateTownSupplySettings(snapshot.Towns);
            TownsChanged?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            for (int i = 0; i < Towns.Count; i++)
                Towns[i] = snapshot.Towns[i];
            OnPropertyChanged(nameof(Towns));
        }

        OnPropertyChanged(nameof(CanExportShips));
        FollowGameLanguage(snapshot.GameLanguage);
        GameSummary = L.F($"{snapshot.ProcessName} · {snapshot.Towns.Count} Städte · {snapshot.Ships?.Count ?? 0} Schiffe · {snapshot.GameDate}");
        LastUpdatedText = L.F($"Aktualisiert {DateTime.Now.ToString("HH:mm:ss", CultureInfo.CurrentCulture)}");
        UpdateTownChoices(snapshot.Towns);
        UpdatePage(SelectedNavigationItem.Key);
    }

    private void UpdateBusinesses(IReadOnlyList<TownSnapshot> towns)
    {
        var rows = new List<OwnBusinessDetailRow>();
        var errors = new List<string>();

        foreach (TownSnapshot town in towns.OrderBy(t => t.NameDe, StringComparer.CurrentCulture))
        {
            if (town.BusinessSeasonEmployees is null)
            {
                errors.Add($"{town.NameDe}: {town.BusinessDataError ?? L.T("unbekannter Lesefehler")}");
                continue;
            }

            foreach (BusinessId businessId in Enum.GetValues<BusinessId>())
            {
                int type = (int)businessId;
                if (type >= town.BusinessSeasonEmployees.Length)
                    continue;

                int[] employees = town.BusinessSeasonEmployees[type];
                if (employees.Length < 3 || (employees[0] == 0 && employees[1] == 0 && employees[2] == 0))
                    continue;

                double employeesPerBusiness = businessId is BusinessId.Brickworks or BusinessId.Pitchmaker ? 15.0 : 30.0;
                double count = employees[1] / employeesPerBusiness;
                string efficiencyText = type < town.FacilityProductivity.Length && town.FacilityProductivity[type] > 0
                    ? town.FacilityProductivity[type] >= 1024
                        ? "100% (+)"
                        : town.FacilityProductivity[type] >= 768
                            ? "75% (−)"
                            : town.FacilityProductivity[type].ToString(CultureInfo.CurrentCulture)
                    : "—";

                rows.Add(new OwnBusinessDetailRow(
                    town.NameDe,
                    GetBusinessNameDe(businessId),
                    count,
                    employees[TownSnapshot.WorkplacesIndex],
                    employees[TownSnapshot.CurrentEmployeesIndex],
                    efficiencyText));
            }
        }

        _allOwnBusinessRows = rows;
        BusinessesErrorText = errors.Count > 0
            ? L.F($"Lesefehler bei Betriebsdaten in {errors.Count} Stadt/Städten: {string.Join(" · ", errors)}")
            : null;

        var townChoices = new List<string> { L.T("Alle Städte") };
        townChoices.AddRange(rows.Select(r => r.TownName).Distinct(StringComparer.CurrentCulture).OrderBy(n => n, StringComparer.CurrentCulture));
        BusinessTownFilterChoices = new ObservableCollection<string>(townChoices);
        if (!townChoices.Contains(_selectedBusinessTownFilter))
            _selectedBusinessTownFilter = L.T("Alle Städte");
        OnPropertyChanged(nameof(SelectedBusinessTownFilter));

        var typeChoices = new List<string> { L.T("Alle Betriebstypen") };
        typeChoices.AddRange(rows.Select(r => r.BusinessName).Distinct(StringComparer.CurrentCulture).OrderBy(n => n, StringComparer.CurrentCulture));
        BusinessTypeFilterChoices = new ObservableCollection<string>(typeChoices);
        if (!typeChoices.Contains(_selectedBusinessTypeFilter))
            _selectedBusinessTypeFilter = L.T("Alle Betriebstypen");
        OnPropertyChanged(nameof(SelectedBusinessTypeFilter));

        ApplyBusinessFilters();
    }

    private void ApplyBusinessFilters()
    {
        IEnumerable<OwnBusinessDetailRow> filtered = _allOwnBusinessRows;
        if (!string.IsNullOrEmpty(_selectedBusinessTownFilter) && _selectedBusinessTownFilter != L.T("Alle Städte"))
            filtered = filtered.Where(r => r.TownName == _selectedBusinessTownFilter);
        if (!string.IsNullOrEmpty(_selectedBusinessTypeFilter) && _selectedBusinessTypeFilter != L.T("Alle Betriebstypen"))
            filtered = filtered.Where(r => r.BusinessName == _selectedBusinessTypeFilter);

        var filteredList = filtered
            .OrderBy(r => r.TownName, StringComparer.CurrentCulture)
            .ThenBy(r => r.BusinessName, StringComparer.CurrentCulture)
            .ToList();
        FilteredOwnBusinessRows = new ObservableCollection<OwnBusinessDetailRow>(filteredList);

        var summaryList = filteredList
            .GroupBy(r => r.BusinessName)
            .Select(group => new OwnBusinessSummaryRow(
                group.Key,
                group.Sum(r => r.Count),
                group.Select(r => r.TownName).Distinct(StringComparer.CurrentCulture).Count(),
                group.Sum(r => r.Employees),
                group.Sum(r => r.Workplaces)))
            .OrderBy(r => r.BusinessName, StringComparer.CurrentCulture)
            .ToList();
        OwnBusinessSummaryRows = new ObservableCollection<OwnBusinessSummaryRow>(summaryList);

        CultureInfo culture = CultureInfo.CurrentCulture;
        double totalCount = filteredList.Sum(r => r.Count);
        int townCount = filteredList.Select(r => r.TownName).Distinct(StringComparer.CurrentCulture).Count();
        BusinessesSummaryText = filteredList.Count > 0
            ? L.F($"{totalCount.ToString("0.##", culture)} eigene Betriebe in {townCount} Stadt/Städten ({filteredList.Count} Einträge)")
            : _allOwnBusinessRows.Count == 0
                ? L.T("Keine eigenen Betriebe im aktuellen Spielstand gefunden.")
                : L.T("Keine Betriebe für den gewählten Filter.");
    }

    private void UpdateOverview(GameSnapshot snapshot)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        HasOverviewData = true;
        OverviewDateText = snapshot.GameDate;
        OverviewSeasonText = snapshot.Month switch
        {
            12 or 1 or 2 => L.T("Winter"),
            3 or 4 or 5 => L.T("Frühling"),
            6 or 7 or 8 => L.T("Sommer"),
            9 or 10 or 11 => L.T("Herbst"),
            _ => L.T("Unbekannt")
        };

        long totalRich = snapshot.Towns.Sum(t => (long)t.CitizensRich);
        long totalWealthy = snapshot.Towns.Sum(t => (long)t.CitizensWealthy);
        long totalPoor = snapshot.Towns.Sum(t => (long)t.CitizensPoor);
        long totalBeggar = snapshot.Towns.Sum(t => (long)t.CitizensBeggar);
        long totalPopulation = snapshot.Towns.Sum(t => (long)t.CitizensTotal);

        OverviewRichText = totalRich.ToString("N0", culture);
        OverviewWealthyText = totalWealthy.ToString("N0", culture);
        OverviewPoorText = totalPoor.ToString("N0", culture);
        OverviewBeggarText = totalBeggar.ToString("N0", culture);
        OverviewTotalPopulationText = totalPopulation.ToString("N0", culture);

        OverviewTownCountText = snapshot.Towns.Count.ToString("N0", culture);
        OverviewShipCountText = (snapshot.Ships?.Count ?? 0).ToString("N0", culture);
        OverviewMerchantCountText = (snapshot.Merchants?.Count ?? 0).ToString("N0", culture);
        OverviewOfficeCountText = snapshot.OfficesCount?.ToString("N0", culture) ?? L.T("nicht lesbar");

        int unreadableTreasuries = snapshot.Towns.Count(t => !t.Treasury.HasValue);
        long totalTreasury = snapshot.Towns.Where(t => t.Treasury.HasValue).Sum(t => (long)t.Treasury!.Value);
        OverviewTotalTreasuryText = unreadableTreasuries == 0
            ? totalTreasury.ToString("N0", culture)
            : L.F($"{totalTreasury.ToString("N0", culture)} ({unreadableTreasuries} nicht lesbar)");

        MerchantRowViewModel? player = BuildMerchantRows(
            (snapshot.Merchants ?? Array.Empty<MerchantInfo>()).Where(merchant => merchant.IsPlayer).ToList(),
            snapshot.Ships, snapshot.GameTimeRaw, snapshot.World).FirstOrDefault();
        UpdateWorldOverview(snapshot, player);

        if (player is null)
        {
            HasPlayerOverview = false;
            OverviewPlayerNameText = "—";
            OverviewPlayerIdText = string.Empty;
            OverviewPlayerChildrenLabel = L.T("Kinder");
            OverviewPlayerMoneyText = "—";
            OverviewPlayerHometownText = "—";
            OverviewPlayerBirthText = "—";
            OverviewPlayerSpouseText = "—";
            OverviewPlayerWeddingText = "—";
            OverviewPlayerChildrenText = "—";
            OverviewPlayerShipsText = "—";
            OverviewPlayerOfficesText = "—";
            OverviewPlayerBusinessesText = "—";
            OverviewPlayerOfficeTownsText = "—";
            return;
        }

        HasPlayerOverview = true;
        OverviewPlayerNameText = player.Name;
        OverviewPlayerIdText = player.IdText;
        OverviewPlayerMoneyText = player.MoneyText;
        OverviewPlayerHometownText = player.Hometown;
        OverviewPlayerBirthText = player.BirthText;
        OverviewPlayerSpouseText = player.SpouseText;
        OverviewPlayerWeddingText = player.WeddingText;
        OverviewPlayerChildrenLabel = player.ChildrenLabel;
        OverviewPlayerChildrenText = player.ChildrenText;
        OverviewPlayerShipsText = player.ShipCount.ToString("N0", culture);
        OverviewPlayerOfficesText = L.F($"{player.OfficeCount} von {snapshot.Towns.Count}");
        OverviewPlayerBusinessesText = player.BusinessCountText;
        OverviewPlayerOfficeTownsText = player.OfficeTownsText;
    }

    private void UpdateMerchants(ObservableCollection<MerchantRowViewModel> rows)
    {
        Merchants = rows;
        HasMerchants = rows.Count > 0;
        int playerCount = rows.Count(r => r.IsPlayer);
        int hiddenCount = rows.Count(r => r.RoleText == HiddenMerchantRole);
        int aiCount = rows.Count - playerCount - hiddenCount;
        MerchantSummaryText = rows.Count > 0
            ? L.F($"{rows.Count} Händler ({playerCount} Spieler, {aiCount} Computer-Gegner, {hiddenCount} ohne sichtbares Kontor)")
            : L.T("Keine validierten Händler im aktuellen Spielstand gefunden.");
    }

    private static readonly string HiddenMerchantRole = L.T("Ohne sichtbares Kontor");

    private ObservableCollection<MerchantRowViewModel> BuildMerchantRows(
        IReadOnlyList<MerchantInfo> merchants,
        IReadOnlyList<ShipInfo>? ships,
        uint gameTimeRaw,
        WorldInfo? world)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        var shipsByMerchant = (ships ?? Array.Empty<ShipInfo>())
            .Where(ship => ship.MerchantId.HasValue)
            .GroupBy(ship => ship.MerchantId!.Value)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<ShipInfo>)group.OrderBy(s => s.Name, StringComparer.CurrentCulture).ToList());

        var rows = new ObservableCollection<MerchantRowViewModel>();
        foreach (MerchantInfo merchant in merchants
            .OrderByDescending(m => m.IsPlayer)
            .ThenByDescending(m => m.HasVisibleOffices)
            .ThenBy(m => m.Name, StringComparer.CurrentCulture))
        {
            IReadOnlyList<ShipInfo> merchantShips = shipsByMerchant.TryGetValue(merchant.Index, out var list)
                ? list
                : Array.Empty<ShipInfo>();
            var businessRows = merchant.Businesses
                .Select(entry => new MerchantBusinessRow(
                    GetBusinessNameDe(entry.BusinessType),
                    entry.Count,
                    entry.TownName))
                .OrderBy(entry => entry.TownName, StringComparer.CurrentCulture)
                .ThenBy(entry => entry.BusinessName, StringComparer.CurrentCulture)
                .ToList();

            double businessTotal = businessRows.Sum(b => b.Count);
            string businessTotalText = businessTotal.ToString("0.##", culture);
            rows.Add(new MerchantRowViewModel(
                merchant.Index,
                merchant.Name,
                merchant.IsPlayer,
                merchant.IsPlayer ? L.T("Spieler") : merchant.HasVisibleOffices ? L.T("Computer-Gegner") : HiddenMerchantRole,
                merchant.Money is int money ? money.ToString("N0", culture) : L.T("Lesefehler"),
                merchant.Hometown,
                // Händler ohne sichtbares Kontor haben im Spiel alle dasselbe Platzhalter-Datum.
                merchant.HasVisibleOffices ? GameTime.FormatBirth(merchant.BirthTimeRaw, gameTimeRaw) : "—",
                merchant.SpouseBirthTimeRaw is uint spouseBirth
                    ? L.F($"{merchant.SpouseName ?? L.T("Name nicht lesbar")} · geboren am {GameTime.FormatBirth(spouseBirth, gameTimeRaw)} · aus {merchant.SpouseHometown}")
                    : L.T("nicht verheiratet"),
                merchant.SpouseBirthTimeRaw is null
                    ? "—"
                    : merchant.WeddingTimeRaw is uint wedding ? GameTime.FormatDate(wedding) : L.T("nicht lesbar"),
                merchant.ChildrenCount,
                merchant.Children is null
                    ? L.T("Einzelheiten nicht lesbar")
                    : merchant.Children.Count == 0
                        ? L.T("keine")
                        : string.Join("\n", merchant.Children.Select(child => child.Format(gameTimeRaw))),
                merchant.HasVisibleOffices ? merchant.OfficeTowns.Count : 0,
                merchant.HasVisibleOffices && merchant.OfficeTowns.Count > 0 ? string.Join(", ", merchant.OfficeTowns) : "—",
                merchantShips,
                businessTotal,
                merchant.BusinessDataError is not null ? L.F($"{businessTotalText} (unvollständig)") : businessTotalText,
                businessRows,
                merchant.BusinessDataError,
                FormatMerchantStanding(merchant, world)));
        }

        return rows;
    }

    /// <summary>Rang und Ansehen in der Heimatstadt sowie Firmenwert; Händler ohne Kontor haben beides nicht.</summary>
    private string FormatMerchantStanding(MerchantInfo merchant, WorldInfo? world)
    {
        if (!merchant.HasVisibleOffices)
            return "—";
        if (world is null || !world.Standings.TryGetValue(merchant.Index, out MerchantStanding? standing))
            return L.T("nicht lesbar");

        string value = L.F($"Firmenwert {standing.CompanyValue.ToString("N0", CultureInfo.CurrentCulture)}");
        TownSnapshot? home = _currentTowns.FirstOrDefault(town => town.NameDe == merchant.Hometown);
        return home is null ? value : $"{FormatStanding(standing, home.ArrayIndex)} · {value}";
    }

    private void UpdateDataBrowser(GameSnapshot snapshot)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        HasDataBrowserInfo = true;
        UpdateRawData(snapshot.RawData);
        DataBrowserProcessText = snapshot.ProcessId is int pid
            ? L.F($"{snapshot.ProcessName} (PID {pid})")
            : snapshot.ProcessName;
        DataBrowserModuleBaseText = snapshot.ModuleBaseAddress != 0
            ? $"0x{snapshot.ModuleBaseAddress:X8}"
            : "—";
        DataBrowserGameWorldText = snapshot.GameWorldAddress != 0
            ? $"0x{snapshot.GameWorldAddress:X8}"
            : "—";
        DataBrowserTownsBaseText = snapshot.TownsBaseAddress != 0
            ? $"0x{snapshot.TownsBaseAddress:X8}"
            : "—";
        DataBrowserOfficesCountText = snapshot.OfficesCount?.ToString("N0", culture) ?? L.T("nicht lesbar");
        DataBrowserTownsCountText = snapshot.Towns.Count.ToString("N0", culture);
        DataBrowserGameTimeRawText = L.F($"{snapshot.GameTimeRaw.ToString("N0", culture)} (0x{snapshot.GameTimeRaw:X8})");

        DataBrowserTownRows = new ObservableCollection<DataBrowserTownRow>(
            snapshot.Towns.Select(town => new DataBrowserTownRow(
                town.ArrayIndex,
                (int)town.Id,
                town.NameDe,
                town.Address != IntPtr.Zero ? $"0x{town.Address.ToInt64():X8}" : "—",
                town.Treasury is int treasury ? treasury.ToString("N0", culture) : L.T("nicht lesbar"),
                town.CitizensTotal,
                town.BusinessSeasonEmployees is null
                    ? town.BusinessDataError ?? L.T("Lesefehler")
                    : "OK")));
    }

    public void SelectPreviousTown()
    {
        if (_townChoices.Count == 0)
            return;
        int currentIndex = _selectedTownChoice is null ? 0 : _townChoices.IndexOf(_selectedTownChoice);
        if (currentIndex < 0)
            currentIndex = 0;
        int nextIndex = (currentIndex - 1 + _townChoices.Count) % _townChoices.Count;
        SelectedTownChoice = _townChoices[nextIndex];
    }

    public void SelectNextTown()
    {
        if (_townChoices.Count == 0)
            return;
        int currentIndex = _selectedTownChoice is null ? 0 : _townChoices.IndexOf(_selectedTownChoice);
        if (currentIndex < 0)
            currentIndex = 0;
        int nextIndex = (currentIndex + 1) % _townChoices.Count;
        SelectedTownChoice = _townChoices[nextIndex];
    }

    private void UpdateTownChoices(IReadOnlyList<TownSnapshot> towns)
    {
        _isUpdatingTownChoices = true;
        try
        {
            var choices = new ObservableCollection<TownChoice>(
                towns.Select(town => new TownChoice(
                    town.Id,
                    L.F($"{town.NameDe} ({town.CitizensTotal.ToString("N0", CultureInfo.CurrentCulture)} Einwohner)"))));
            TownChoices = choices;
            OnPropertyChanged(nameof(CanNavigateTowns));

            if (choices.Count == 0)
            {
                SelectedTownChoice = null;
                _selectedTownId = null;
                return;
            }

            TownChoice? match = _selectedTownId is TownId id
                ? choices.FirstOrDefault(choice => choice.TownId == id)
                : null;
            if (match is null)
            {
                match = choices.FirstOrDefault(choice => choice.TownId == TownId.Luebeck) ?? choices[0];
                _selectedTownId = match.TownId;
            }

            SelectedTownChoice = match;
        }
        finally
        {
            _isUpdatingTownChoices = false;
        }
    }

    private static string FormatSatisfaction(TownSnapshot town, int group) =>
        CitizenSatisfaction.GetLevelName(town.GetSatisfaction(group)) is string level && level != L.T("nicht lesbar")
            ? $"{level} ({town.GetSatisfaction(group)})"
            : L.T("nicht lesbar");

    private static string FormatMissingGoods(TownSnapshot town, int group, string groupName)
    {
        IReadOnlyList<GoodId> goods = CitizenSatisfaction.GetMostMissingGoods(town, group, 4);
        return goods.Count == 0
            ? L.F($"Den {groupName} fehlt nichts.")
            : L.F($"Den {groupName} fehlt am meisten: {string.Join(", ", goods.Select(good => GameDefinitions.Goods[(int)good].NameDe))}");
    }

    private void RebuildSelectedTownDetails()
    {
        TownSnapshot? town = _selectedTownId is TownId id
            ? _currentTowns.FirstOrDefault(t => t.Id == id)
            : null;

        UpdateTownDetails(town);
        if (town is null)
        {
            HasSelectedTown = false;
            SelectedTownTitle = string.Empty;
            SelectedTownTreasuryText = "—";
            SelectedTownRichText = "—";
            SelectedTownWealthyText = "—";
            SelectedTownPoorText = "—";
            SelectedTownBeggarText = "—";
            SelectedTownRichSatisfaction = "—";
            SelectedTownWealthySatisfaction = "—";
            SelectedTownPoorSatisfaction = "—";
            SelectedTownMissingGoodsText = string.Empty;
            SelectedTownTotalText = "—";
            SelectedTownSumRwpText = "—";
            SelectedTownGoods = new ObservableCollection<TownGoodDetailRow>();
            SelectedTownBusinesses = new ObservableCollection<TownBusinessRow>();
            SelectedTownBusinessError = null;
            HasNoSelectedTownBusinesses = false;
            return;
        }

        CultureInfo culture = CultureInfo.CurrentCulture;
        HasSelectedTown = true;
        SelectedTownTitle = town.NameDe;
        SelectedTownIdText = L.F($"ID {(int)town.Id}");
        SelectedTownTreasuryText = town.Treasury is int treasury
            ? treasury.ToString("N0", culture)
            : L.T("nicht lesbar");
        SelectedTownRichText = town.CitizensRich.ToString("N0", culture);
        SelectedTownWealthyText = town.CitizensWealthy.ToString("N0", culture);
        SelectedTownPoorText = town.CitizensPoor.ToString("N0", culture);
        SelectedTownBeggarText = town.CitizensBeggar.ToString("N0", culture);
        SelectedTownRichSatisfaction = FormatSatisfaction(town, 0);
        SelectedTownWealthySatisfaction = FormatSatisfaction(town, 1);
        SelectedTownPoorSatisfaction = FormatSatisfaction(town, 2);
        SelectedTownMissingGoodsText = string.Join("\n",
            FormatMissingGoods(town, 0, L.T("Reichen")),
            FormatMissingGoods(town, 1, L.T("Wohlhabenden")),
            FormatMissingGoods(town, 2, L.T("Armen")));
        SelectedTownTotalText = town.CitizensTotal.ToString("N0", culture);
        SelectedTownSumRwpText = (town.CitizensRich + town.CitizensWealthy + town.CitizensPoor).ToString("N0", culture);

        TownDetails? details = _world?.GetTown(town.ArrayIndex);
        bool isBesieged = details?.IsBesieged == true;
        var goodRows = new ObservableCollection<TownGoodDetailRow>();
        for (int i = 0; i < 20; i++) // 20 Handelswaren (ohne Waffen)
        {
            GoodInfo info = GameDefinitions.Goods[i];
            string marker = town.GetWareProductionMarker(info.Id);
            string hint = SupplyRating.Describe(town, info.Id, isBesieged);
            goodRows.Add(new TownGoodDetailRow(
                info.NameDe,
                FormatEfficiency(marker),
                RateEfficiency(marker),
                town.GetGoodQuantity(info.Id),
                info.Unit,
                MarketPrice.GetBuyPrice(town, info.Id),
                MarketPrice.GetSellPrice(town, info.Id),
                GoodFlow.Create(town, details, info.Id),
                hint,
                SupplyRating.RateHint(hint),
                town.GetDailyExcess(info.Id, isBesieged) / (double)info.ScalingFactor));
        }

        SelectedTownGoods = goodRows;

        if (town.BusinessSeasonEmployees is null)
        {
            SelectedTownBusinesses = new ObservableCollection<TownBusinessRow>();
            SelectedTownBusinessError = L.F($"Nicht verfügbar: {town.BusinessDataError ?? L.T("unbekannter Lesefehler")}");
            HasNoSelectedTownBusinesses = false;
            return;
        }

        SelectedTownBusinessError = null;
        var businessRows = new ObservableCollection<TownBusinessRow>();
        foreach (BusinessId businessId in Enum.GetValues<BusinessId>())
        {
            int type = (int)businessId;
            if (type >= town.BusinessSeasonEmployees.Length || businessId < BusinessId.HuntingLodge)
                continue;

            int workplaces = town.BusinessSeasonEmployees[type][TownSnapshot.WorkplacesIndex];
            BusinessWorkforce? workforce = details?.Workforce?.GetValueOrDefault(businessId);
            if (workplaces == 0 && workforce is not { RivalWorkplaces: > 0 } and not { TownEmployees: > 0 })
                continue;

            double employeesPerBusiness = businessId is BusinessId.Brickworks or BusinessId.Pitchmaker ? 15.0 : 30.0;
            businessRows.Add(new TownBusinessRow(
                GetBusinessNameDe(businessId),
                workplaces / employeesPerBusiness,
                workforce?.RivalCount,
                town.BusinessSeasonEmployees[type][TownSnapshot.CurrentEmployeesIndex],
                workplaces,
                workforce?.RivalEmployees ?? 0,
                workforce?.RivalWorkplaces ?? 0,
                workforce?.TownEmployees));
        }

        SelectedTownBusinesses = businessRows;
        HasNoSelectedTownBusinesses = businessRows.All(row => row.Count == 0);
    }

    private static string GetBusinessNameDe(BusinessId businessId) => businessId switch
    {
        BusinessId.Militia => L.T("Miliz"),
        BusinessId.Shipyard => L.T("Werft"),
        BusinessId.Construction => L.T("Bauhof"),
        BusinessId.Weaponsmith => L.T("Waffenschmiede"),
        BusinessId.HuntingLodge => L.T("Jagdhütte"),
        BusinessId.FishermansHouse => L.T("Fischer"),
        BusinessId.Brewery => L.T("Brauhaus"),
        BusinessId.Workshop => L.T("Werkstatt"),
        BusinessId.Apiary => L.T("Imker"),
        BusinessId.GrainFarm => L.T("Getreidehof"),
        BusinessId.CattleFarm => L.T("Viehzucht"),
        BusinessId.Sawmill => L.T("Sägewerk"),
        BusinessId.WeavingMill => L.T("Weberei"),
        BusinessId.Saltery => L.T("Salzsiede"),
        BusinessId.Ironsmelter => L.T("Eisenschmelze"),
        BusinessId.SheepFarm => L.T("Schafzucht"),
        BusinessId.Vineyard => L.T("Weingut"),
        BusinessId.Pottery => L.T("Töpferei"),
        BusinessId.Brickworks => L.T("Ziegelei"),
        BusinessId.Pitchmaker => L.T("Pechkocher"),
        BusinessId.HempFarm => L.T("Hanfanbau"),
        _ => businessId.ToString()
    };

    internal IReadOnlyList<HanseRow> BuildComparisonRows(
        IReadOnlyList<TownSnapshot> towns,
        TownComparisonMetric metric) => BuildHanseRows(towns, metric);

    private static string FormatEfficiency(string marker) => marker switch { "+" => "+ (100%)", "-" => "− (75%)", _ => string.Empty };

    private static CellMark RateEfficiency(string marker) =>
        marker switch { "+" => CellMark.Good, "-" => CellMark.Warning, _ => CellMark.None };

    private ObservableCollection<HanseRow> BuildHanseRows(
        IReadOnlyList<TownSnapshot> towns,
        TownComparisonMetric metric)
    {
        var rows = new ObservableCollection<HanseRow>();
        if (towns.Count == 0)
            return rows;

        CultureInfo culture = CultureInfo.CurrentCulture;
        switch (metric)
        {
            case TownComparisonMetric.Stock:
                foreach (GoodInfo good in GameDefinitions.Goods)
                {
                    string[] values = towns
                        .Select(town => town.GetGoodQuantity(good.Id).ToString("N1", culture))
                        .ToArray();
                    rows.Add(new HanseRow(good.NameDe, values));
                }
                break;

            case TownComparisonMetric.BuyPrice:
            case TownComparisonMetric.SellPrice:
                foreach (GoodInfo good in GameDefinitions.Goods.Take(20))
                {
                    int?[] prices = towns.Select(town => metric == TownComparisonMetric.BuyPrice
                        ? MarketPrice.GetBuyPrice(town, good.Id)
                        : MarketPrice.GetSellPrice(town, good.Id)).ToArray();
                    rows.Add(new HanseRow(good.NameDe, prices.Select(price => price?.ToString("N0", culture) ?? "—").ToArray())
                    {
                        Marks = prices.Select((price, index) =>
                            price is null && towns[index].IsMarketOpen ? CellMark.Bad : SupplyRating.RatePrice(good.Id, price)).ToArray()
                    });
                }
                break;

            case TownComparisonMetric.Treasury:
                rows.Add(new HanseRow(
                    L.T("Stadtkasse"),
                    towns.Select(town => town.Treasury is int amount
                        ? amount.ToString("N0", culture)
                        : L.T("nicht lesbar")).ToArray()));
                break;

            case TownComparisonMetric.Efficiency:
                foreach (GoodInfo good in GameDefinitions.Goods.Take(20))
                {
                    string[] markers = towns.Select(town => town.GetWareProductionMarker(good.Id)).ToArray();
                    rows.Add(new HanseRow(good.NameDe, markers.Select(FormatEfficiency).ToArray())
                    {
                        Marks = markers.Select(RateEfficiency).ToArray()
                    });
                }
                break;

            case TownComparisonMetric.Population:
                rows.Add(new HanseRow(L.T("Reiche"), towns.Select(town => town.CitizensRich.ToString("N0", culture)).ToArray()));
                rows.Add(new HanseRow(L.T("Wohlhabende"), towns.Select(town => town.CitizensWealthy.ToString("N0", culture)).ToArray()));
                rows.Add(new HanseRow(L.T("Arme"), towns.Select(town => town.CitizensPoor.ToString("N0", culture)).ToArray()));
                rows.Add(new HanseRow(L.T("Bettler"), towns.Select(town => town.CitizensBeggar.ToString("N0", culture)).ToArray()));
                rows.Add(new HanseRow(L.T("Gesamt"), towns.Select(town => town.CitizensTotal.ToString("N0", culture)).ToArray()));
                break;

            case TownComparisonMetric.Satisfaction:
                string[] groups = { L.T("Reiche"), L.T("Wohlhabende"), L.T("Arme") };
                for (int i = 0; i < groups.Length; i++)
                {
                    int group = i;
                    rows.Add(new HanseRow(
                        groups[i],
                        towns.Select(town => CitizenSatisfaction.GetLevelName(town.GetSatisfaction(group))).ToArray()));
                }
                break;

            case TownComparisonMetric.OwnBusinesses:
                IEnumerable<BusinessId> productionTypes = Enum.GetValues<BusinessId>()
                    .Where(id => id >= BusinessId.HuntingLodge)
                    .OrderBy(GetBusinessNameDe, StringComparer.CurrentCulture);
                foreach (BusinessId businessId in productionTypes)
                {
                    int type = (int)businessId;
                    double employeesPerBusiness = businessId is BusinessId.Brickworks or BusinessId.Pitchmaker ? 15.0 : 30.0;
                    string[] values = towns.Select(town =>
                    {
                        if (town.BusinessSeasonEmployees is null)
                            return L.T("Fehler");
                        if (type >= town.BusinessSeasonEmployees.Length || town.BusinessSeasonEmployees[type].Length < 2)
                            return "—";
                        double count = town.BusinessSeasonEmployees[type][1] / employeesPerBusiness;
                        return count == 0 ? "0" : count.ToString("0.##", culture);
                    }).ToArray();
                    rows.Add(new HanseRow(GetBusinessNameDe(businessId), values));
                }
                break;

            default:
                foreach (HanseRow row in BuildWorldComparisonRows(towns, metric))
                    rows.Add(row);
                break;
        }

        return rows;
    }

    private void UpdateTownSupplySettings(IReadOnlyList<TownSnapshot> towns)
    {
        var existing = TownSupplySettings.ToDictionary(settings => settings.TownId);
        var updated = new ObservableCollection<TownSupplySettings>();
        foreach (TownSnapshot town in towns)
        {
            if (!existing.TryGetValue(town.Id, out TownSupplySettings? settings))
            {
                settings = new TownSupplySettings(town.Id, town.NameDe, OnTownSupplySettingChanged);
                if (_savedTownSettings.TryGetValue((int)town.Id, out SavedTownSupplySettings? saved))
                    settings.ApplySavedValues(saved);
            }

            updated.Add(settings);
        }

        TownSupplySettings = updated;
        NormalizeHubAssignments();
        UpdateHubChoices();
        OnPropertyChanged(nameof(IsMultipleHubsSelected));
    }

    private void OnTownSupplySettingChanged(TownSupplySettings settings, string propertyName)
    {
        if (propertyName == "IsHub")
        {
            if (settings.IsHub && TownSupplySettings.Count(item => item.IsHub) > 1)
                settings.SetAssignedHubId((int)settings.TownId, notifyOwner: false);
            NormalizeHubAssignments();
            UpdateHubChoices();
            OnPropertyChanged(nameof(IsMultipleHubsSelected));
        }
        else if (propertyName == "AssignedHubId")
        {
            NormalizeHubAssignments();
        }

        if (_isUpdatingRouteExport)
            return;
        SaveSettings();
        if (propertyName != nameof(ViewModels.TownSupplySettings.IsRouteExported))
            RebuildSupplyRows();
        // Die Regionen der Warenbilanz richten sich nach den Lagern.
        _outdatedPages.Add("balance");
    }

    private bool _isUpdatingRouteExport;

    /// <summary>Wählt alle Städte für den Export von Routen-Dateien aus oder ab.</summary>
    public void SetAllRouteExports(bool selected)
    {
        _isUpdatingRouteExport = true;
        foreach (TownSupplySettings settings in TownSupplySettings)
            settings.IsRouteExported = selected;
        _isUpdatingRouteExport = false;
        SaveSettings();
    }

    private void NormalizeHubAssignments()
    {
        TownSupplySettings[] hubs = TownSupplySettings.Where(settings => settings.IsHub).ToArray();
        int? defaultHubId = hubs.Length == 0 ? null : (int)hubs[0].TownId;

        foreach (TownSupplySettings settings in TownSupplySettings)
        {
            if (hubs.Length == 1)
            {
                settings.SetAssignedHubId(defaultHubId, notifyOwner: false);
            }
            else if (hubs.Length == 0)
            {
                settings.SetAssignedHubId(null, notifyOwner: false);
            }
            else if (settings.AssignedHubId is not int assignedHubId
                || hubs.All(hub => (int)hub.TownId != assignedHubId))
            {
                settings.SetAssignedHubId(defaultHubId, notifyOwner: false);
            }
        }
    }

    private void UpdateHubChoices()
    {
        TownSupplySettings[] hubs = TownSupplySettings.Where(settings => settings.IsHub).ToArray();
        var choices = new ObservableCollection<HubChoice>();
        foreach (TownSupplySettings hub in hubs)
            choices.Add(new HubChoice((int)hub.TownId, hub.TownName));
        HubChoices = choices;
    }

    private void LoadSavedSettings()
    {
        string path = GetSettingsPath();
        if (!File.Exists(path))
            return;

        try
        {
            string json = File.ReadAllText(path);
            Dictionary<int, SavedTownSupplySettings>? saved =
                JsonSerializer.Deserialize<Dictionary<int, SavedTownSupplySettings>>(json);
            if (saved is not null)
            {
                foreach ((int townId, SavedTownSupplySettings settings) in saved)
                    _savedTownSettings[townId] = settings;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            ConfigurationMessage = L.F($"Gespeicherte Konvoieinstellungen konnten nicht gelesen werden: {exception.Message}");
        }
    }

    private void SaveSettings()
    {
        try
        {
            string path = GetSettingsPath();
            string? directory = Path.GetDirectoryName(path);
            if (directory is null)
                throw new IOException(L.T("Der Speicherpfad für Konvoieinstellungen ist ungültig."));

            Directory.CreateDirectory(directory);
            var saved = new Dictionary<int, SavedTownSupplySettings>(_savedTownSettings);
            foreach (TownSupplySettings settings in TownSupplySettings)
            {
                saved[(int)settings.TownId] = new SavedTownSupplySettings(
                    settings.IsHub,
                    settings.AssignedHubId,
                    settings.LoadPercentage,
                    settings.SlowestShipType,
                    settings.IsRouteExported,
                    settings.ReserveDays,
                    settings.ConvoyKey);
            }

            File.WriteAllText(path, JsonSerializer.Serialize(saved));
            _savedTownSettings.Clear();
            foreach ((int townId, SavedTownSupplySettings townSettings) in saved)
                _savedTownSettings[townId] = townSettings;
            ConfigurationMessage = string.Empty;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            ConfigurationMessage = L.F($"Konvoieinstellungen konnten nicht gespeichert werden: {exception.Message}");
        }
    }

    private static string GetSettingsPath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "P3Tool",
            "convoy-settings.json");

    private static string GetAppSettingsPath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "P3Tool",
            "app-settings.json");

    private void LoadAppSettings()
    {
        string path = GetAppSettingsPath();
        if (!File.Exists(path))
            return;

        _isLoadingAppSettings = true;
        try
        {
            SavedAppSettings? saved = JsonSerializer.Deserialize<SavedAppSettings>(File.ReadAllText(path));
            if (saved is null)
                return;

            _language = saved.Language ?? AppLanguage.Automatic;
            _lastGameLanguage = saved.LastGameLanguage;
            _lastGamePath = saved.LastGamePath;
            _isLiveMode = saved.IsLiveMode;
            _showSkillDecimals = saved.ShowSkillDecimals;
            _highOccupancyPercent = Math.Clamp(saved.HighOccupancyPercent, 1, 200);
            _exportRoutesSelected = saved.ExportRoutesSelected;
            _exportTavernsSelected = saved.ExportTavernsSelected;
            _exportOverviewSelected = saved.ExportOverviewSelected;
            _exportTownComparisonSelected = saved.ExportTownComparisonSelected;
            _exportTownsSelected = saved.ExportTownsSelected;
            _exportBusinessesSelected = saved.ExportBusinessesSelected;
            _exportMerchantsSelected = saved.ExportMerchantsSelected;
            _exportShipsSelected = saved.ExportShipsSelected;
            _exportConvoyPlannerSelected = saved.ExportConvoyPlannerSelected;
            _exportDataBrowserSelected = saved.ExportDataBrowserSelected;
            _exportTasksSelected = saved.ExportTasksSelected;
            _exportBalanceSelected = saved.ExportBalanceSelected;
            _exportFinanceSelected = saved.ExportFinanceSelected;
            _exportHistorySelected = saved.ExportHistorySelected;
            _collectSurplus = saved.CollectSurplus;
            _returnsLeftovers = saved.ReturnsLeftovers;
            _isPlannerGuideOpen = saved.IsPlannerGuideOpen;
            _exportHubRoutes = saved.ExportHubRoutes;
            _supplyWalls = saved.SupplyWalls;
            _expansionGoal = Enum.IsDefined(saved.ExpansionGoal) ? saved.ExpansionGoal : ExpansionGoal.None;
            _citizensPerTown = Math.Clamp(saved.CitizensPerTown, 1_000, 100_000);
            _purchasePricePercent = Math.Clamp(saved.PurchasePricePercent, 60, 400);
            _salePricePercent = Math.Clamp(saved.SalePricePercent, 40, 400);
            _reserveCycles = Math.Clamp(saved.ReserveCycles, 1, 9);
            _buildingStyle = Enum.IsDefined(saved.BuildingStyle) ? saved.BuildingStyle : BuildingStyle.Organic;
            foreach (SavedHubRoute route in saved.HubRoutes ?? Array.Empty<SavedHubRoute>())
                _hubRoutes[(route.Start, route.End)] = new HubRoute(route, OnHubRouteChanged);
            _isWallReminderEnabled = saved.IsWallReminderEnabled;
            _lowWorkloadPercent = Math.Clamp(saved.LowWorkloadPercent, 1, 100);
            _pitchReserve = Math.Clamp(saved.SiegePitchReserve, 0, 10_000);
            _smallestGarrison = Math.Clamp(saved.SmallestGarrison, 0, 1_000);
            _hiddenTaskKinds = (saved.HiddenTaskKinds ?? Array.Empty<string>()).Select(L.T).ToHashSet();
            _showsOnlyShipLoans = saved.ShowsOnlyShipLoans;
            _hiddenEventKinds = (saved.HiddenEventKinds ?? Array.Empty<string>()).Select(L.T).ToHashSet();
            if (saved.ShownGuests is not null)
                _shownGuests = saved.ShownGuests.Select(L.T).ToHashSet();

            if (!string.IsNullOrWhiteSpace(saved.ExportDirectory))
                _exportDirectory = saved.ExportDirectory;
            if (!string.IsNullOrWhiteSpace(saved.RouteExportDirectory))
                _routeExportDirectory = saved.RouteExportDirectory;

            if (saved.ManualGameWorldAddress is long manualAddr and > 0 and <= uint.MaxValue)
            {
                _manualGameWorldAddress = manualAddr;
                _manualGameWorldAddressInput = $"0x{manualAddr:X8}";
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            AppSettingsMessage = L.F($"Anwendungseinstellungen konnten nicht gelesen werden: {exception.Message}");
        }
        finally
        {
            _isLoadingAppSettings = false;
        }
    }

    private void SaveAppSettings()
    {
        if (_isLoadingAppSettings)
            return;

        try
        {
            string path = GetAppSettingsPath();
            string? directory = Path.GetDirectoryName(path);
            if (directory is null)
                throw new IOException(L.T("Der Speicherpfad für Anwendungseinstellungen ist ungültig."));

            Directory.CreateDirectory(directory);
            var saved = new SavedAppSettings(
                _isLiveMode,
                _exportOverviewSelected,
                _exportTownComparisonSelected,
                _exportTownsSelected,
                _exportBusinessesSelected,
                _exportMerchantsSelected,
                _exportShipsSelected,
                _exportConvoyPlannerSelected,
                _exportDataBrowserSelected,
                // Der Standardordner bleibt ungenannt, damit er mitwandert, wenn P3Tool verschoben wird.
                GetEffectiveExportDirectory() == DefaultExportDirectory ? string.Empty : GetEffectiveExportDirectory(),
                GetEffectiveRouteExportDirectory() == DefaultRouteExportDirectory ? string.Empty : GetEffectiveRouteExportDirectory(),
                _manualGameWorldAddress,
                _showSkillDecimals,
                _highOccupancyPercent,
                _exportRoutesSelected,
                _exportTavernsSelected)
            {
                Language = _language,
                LastGameLanguage = _lastGameLanguage,
                LastGamePath = _lastGamePath,
                ExportTasksSelected = _exportTasksSelected,
                ExportBalanceSelected = _exportBalanceSelected,
                ExportFinanceSelected = _exportFinanceSelected,
                ExportHistorySelected = _exportHistorySelected,
                CollectSurplus = _collectSurplus,
                ReturnsLeftovers = _returnsLeftovers,
                IsPlannerGuideOpen = _isPlannerGuideOpen,
                ExportHubRoutes = _exportHubRoutes,
                SupplyWalls = _supplyWalls,
                ExpansionGoal = _expansionGoal,
                CitizensPerTown = _citizensPerTown,
                PurchasePricePercent = _purchasePricePercent,
                SalePricePercent = _salePricePercent,
                ReserveCycles = _reserveCycles,
                BuildingStyle = _buildingStyle,
                HubRoutes = _hubRoutes.Values.Select(route => route.ToSaved()).ToArray(),
                IsWallReminderEnabled = _isWallReminderEnabled,
                LowWorkloadPercent = _lowWorkloadPercent,
                SiegePitchReserve = _pitchReserve,
                SmallestGarrison = _smallestGarrison,
                HiddenTaskKinds = _hiddenTaskKinds.Select(L.Original).Order().ToArray(),
                ShowsOnlyShipLoans = _showsOnlyShipLoans,
                HiddenEventKinds = _hiddenEventKinds.Select(L.Original).Order().ToArray(),
                ShownGuests = _shownGuests.Select(L.Original).Order().ToArray()
            };
            File.WriteAllText(path, JsonSerializer.Serialize(saved, new JsonSerializerOptions { WriteIndented = true }));
            AppSettingsMessage = string.Empty;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            AppSettingsMessage = L.F($"Anwendungseinstellungen konnten nicht gespeichert werden: {exception.Message}");
        }
    }

    public void SetAllWorkbookExports(bool selected)
    {
        _isLoadingAppSettings = true;
        try
        {
            ExportOverviewSelected = selected;
            ExportTownComparisonSelected = selected;
            ExportTownsSelected = selected;
            ExportBusinessesSelected = selected;
            ExportMerchantsSelected = selected;
            ExportShipsSelected = selected;
            ExportRoutesSelected = selected;
            ExportTavernsSelected = selected;
            ExportConvoyPlannerSelected = selected;
            ExportDataBrowserSelected = selected;
            ExportTasksSelected = selected;
            ExportBalanceSelected = selected;
            ExportFinanceSelected = selected;
            ExportHistorySelected = selected;
        }
        finally
        {
            _isLoadingAppSettings = false;
        }

        SaveAppSettings();
    }

    public string ExportWorkbook()
    {
        UpdateAllPages();
        if (_currentTowns.Count == 0)
            throw new InvalidOperationException(L.T("Es sind keine Spieldaten verfügbar. Lies zuerst die Spieldaten ein."));
        if (_currentDay == 0 || _currentMonth == 0)
            throw new InvalidOperationException(L.T("Das Spieldatum ist nicht verfügbar. Lies zuerst die Spieldaten ein."));

        var selection = new WorkbookExportSelection(
            ExportOverviewSelected,
            ExportTownComparisonSelected,
            ExportTownsSelected,
            ExportBusinessesSelected,
            ExportMerchantsSelected,
            ExportShipsSelected,
            ExportRoutesSelected,
            ExportTavernsSelected,
            ExportConvoyPlannerSelected,
            ExportDataBrowserSelected,
            ExportTasksSelected,
            ExportBalanceSelected,
            ExportFinanceSelected,
            ExportHistorySelected);

        string baseName = L.F($"{_currentYear % 100:00}{_currentMonth:00}{_currentDay:00}-Gesamtexport");
        string filePath = GetUniqueFilePath(GetEffectiveExportDirectory(), baseName, ".xlsx");
        WorkbookExporter.Export(filePath, selection, this, _currentTowns);
        return filePath;
    }

    public string ExportTownData()
    {
        if (_currentTowns.Count == 0)
            throw new InvalidOperationException(L.T("Es sind keine Städte zum Exportieren verfügbar. Lies zuerst die Spieldaten ein."));
        if (_currentDay == 0 || _currentMonth == 0)
            throw new InvalidOperationException(L.T("Das Spieldatum ist nicht verfügbar. Lies zuerst die Spieldaten ein."));

        string templatePath = Path.Combine(AppContext.BaseDirectory, "DataExport", "Input_Data_Export_Form.csv");
        if (!File.Exists(templatePath))
            throw new FileNotFoundException(L.T("Die CSV-Vorlage Input_Data_Export_Form.csv wurde nicht gefunden."), templatePath);

        string baseName = $"{_currentYear % 100:00}{_currentMonth:00}{_currentDay:00}-TownData";
        string filePath = GetUniqueFilePath(GetEffectiveExportDirectory(), baseName, ".csv");

        var hubFlags = new Dictionary<TownId, bool>(TownSupplySettings.Count);
        var assignedHubs = new Dictionary<TownId, TownId>(TownSupplySettings.Count);
        foreach (TownSupplySettings settings in TownSupplySettings)
        {
            hubFlags[settings.TownId] = settings.IsHub;
            if (settings.AssignedHubId is int assignedHubId
                && assignedHubId is >= 0 and < 40)
            {
                assignedHubs[settings.TownId] = (TownId)assignedHubId;
            }
        }

        CsvExporter.Export(templatePath, filePath, _currentTowns, _currentMonth, hubFlags, assignedHubs);
        return filePath;
    }

    public string ExportShipList()
    {
        if (_currentDay == 0 || _currentMonth == 0)
            throw new InvalidOperationException(L.T("Das Spieldatum ist nicht verfügbar. Lies zuerst die Spieldaten ein."));

        string label = L.T("Schiffsliste");
        string baseName = $"{label}-{_currentYear % 100:00}{_currentMonth:00}{_currentDay:00}";
        string filePath = GetUniqueFilePath(GetEffectiveExportDirectory(), baseName, ".csv");
        ExportShipListToCsv(filePath);
        return filePath;
    }

    private static string GetUniqueFilePath(string directory, string baseName, string extension)
    {
        Directory.CreateDirectory(directory);

        string candidateName = baseName;
        long suffix = -1;
        while (File.Exists(Path.Combine(directory, candidateName + extension)))
        {
            suffix++;
            candidateName = baseName + suffix;
        }

        return Path.Combine(directory, candidateName + extension);
    }

    public void ExportShipListToCsv(string filePath)
    {
        UpdatePage("ships");
        if (Ships.Count == 0)
            throw new InvalidOperationException(L.T("Es sind keine Schiffe zum Exportieren verfügbar."));

        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        using var writer = new StreamWriter(filePath, false, Encoding.UTF8);
        writer.WriteLine(L.T("Index;Name;Händler-ID;Händler;Konvoi-ID;Status;Karte-X;Karte-Y;Ladung;Zielhafen;Letzter Hafen;Kapitän;Alter;Handel;Navigation;Kampf;Matrosen;Wochenlohn;Typ;Stufe;Zustand (%);Laderaum (Fass);Beladen (Fass);Warenwert;Bewaffnung;Entermesser;Ankunft;Autoroute;Reparaturhafen"));

        foreach (ShipInfo ship in Ships)
        {
            writer.WriteLine($"{ship.Index};{EscapeCsv(ship.Name)};{ship.MerchantId?.ToString() ?? ""};{EscapeCsv(ship.MerchantName ?? "")};{ship.ConvoyId?.ToString() ?? ""};{EscapeCsv(ship.StatusText)};{ship.X};{ship.Y};{EscapeCsv(ship.Cargo)};{EscapeCsv(ship.DestinationTown)};{EscapeCsv(ship.LastTown)};{EscapeCsv(ship.Captain?.DisplayName ?? "")};{ship.Captain?.Age};{FormatSkill(ship.Captain?.Trade)};{FormatSkill(ship.Captain?.Navigation)};{FormatSkill(ship.Captain?.Combat)};{ship.Sailors};{ship.WeeklyWage};{ship.TypeName};{ship.UpgradeLevel};{ship.ConditionPercent};{ship.CapacityBarrels};{ship.LoadedBarrels.ToString("0.##", CultureInfo.GetCultureInfo("de-DE"))};{ship.CargoValue};{EscapeCsv(ship.WeaponsText)};{ship.Cutlasses};{EscapeCsv(ship.ArrivalText)};{ship.RouteText};{EscapeCsv(ship.RepairTowns)}");
        }
    }

    private string FormatSkill(byte? points) =>
        points is byte value ? CaptainInfo.FormatLevel(value, ShowSkillDecimals) : string.Empty;

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        if (value.Contains(";") || value.Contains("\"") || value.Contains("\n") || value.Contains("\r"))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed record NavigationItem(string Key, string Title, string Description, string PlaceholderText);

public enum TownComparisonMetric
{
    Stock,
    BuyPrice,
    SellPrice,
    Treasury,
    Production,
    TownProduction,
    OwnProduction,
    RivalProduction,
    Consumption,
    CitizenConsumption,
    TownConsumption,
    OwnConsumption,
    RivalConsumption,
    GoodBalance,
    Weapons,
    Efficiency,
    Population,
    Satisfaction,
    OwnBusinesses,
    AllBusinesses,
    Occupancy,
    Supply,
    Politics,
    Buildings,
    Shipyards
}

public sealed record ComparisonMetricChoice(TownComparisonMetric Metric, string DisplayText);

public sealed record HanseRow(string Name, string[] Values)
{
    /// <summary>Farbliche Bewertung je Stadt, in derselben Reihenfolge wie <see cref="Values"/>.</summary>
    public CellMark[] Marks { get; init; } = new CellMark[Values.Length];
}

public sealed record TownChoice(TownId TownId, string DisplayText);

public sealed record TownGoodDetailRow(
    string Name,
    string Efficiency,
    CellMark EfficiencyMark,
    double Stock,
    string Unit,
    int? BuyPrice,
    int? SellPrice,
    GoodFlow Flow,
    string Hint,
    CellMark HintMark,
    double ExcessPerDay);

public sealed record TownBusinessRow(
    string BusinessName,
    double Count,
    double? RivalCount,
    int Employees,
    int Workplaces,
    int RivalEmployees,
    int RivalWorkplaces,
    int? TownEmployees)
{
    public string OwnText => Workplaces == 0 ? "—" : $"{Employees} / {Workplaces}";
    public string RivalText => RivalWorkplaces == 0 ? "—" : $"{RivalEmployees} / {RivalWorkplaces}";
    public CellMark OwnMark => Employees < Workplaces ? CellMark.Bad : CellMark.None;
    public CellMark RivalMark => RivalEmployees < RivalWorkplaces ? CellMark.Bad : CellMark.None;
}

public sealed record DataBrowserTownRow(
    int ArrayIndex,
    int TownId,
    string Name,
    string AddressHex,
    string TreasuryText,
    int CitizensTotal,
    string BusinessStatus);

public sealed record MerchantBusinessRow(
    string BusinessName,
    double Count,
    string TownName);

public sealed record OwnBusinessDetailRow(
    string TownName,
    string BusinessName,
    double Count,
    int Workplaces,
    int Employees,
    string Efficiency);

public sealed record OwnBusinessSummaryRow(
    string BusinessName,
    double TotalCount,
    int TownCount,
    int TotalEmployees,
    int TotalWorkplaces);

public sealed record MerchantRowViewModel(
    ushort Index,
    string Name,
    bool IsPlayer,
    string RoleText,
    string MoneyText,
    string Hometown,
    string BirthText,
    string SpouseText,
    string WeddingText,
    int ChildrenCount,
    string ChildrenText,
    int OfficeCount,
    string OfficeTownsText,
    IReadOnlyList<ShipInfo> Ships,
    double BusinessCount,
    string BusinessCountText,
    IReadOnlyList<MerchantBusinessRow> Businesses,
    string? BusinessDataError,
    string StandingText)
{
    public int ShipCount => Ships.Count;
    public string ShipsExpanderHeader => L.F($"Schiffe ({Ships.Count})");
    public string BusinessesExpanderHeader => L.F($"Betriebe insgesamt ({BusinessCountText})");
    public bool HasNoShips => Ships.Count == 0;
    public bool HasNoBusinesses => Businesses.Count == 0 && string.IsNullOrEmpty(BusinessDataError);
    public bool HasBusinessDataError => !string.IsNullOrEmpty(BusinessDataError);
    public string IdText => L.F($"ID {Index}");
    public bool IsMarried => WeddingText != "—";
    public string ChildrenLabel => ChildrenCount > 0 ? L.F($"Kinder ({ChildrenCount})") : L.T("Kinder");
}

public sealed record SavedTownSupplySettings(
    bool IsHub,
    int? AssignedHubId,
    int LoadPercentage,
    ConvoyShipType SlowestShipType,
    bool IsRouteExported = true,
    int ReserveDays = 0,
    string? Convoy = null);

public sealed record LanguageChoice(string Code, string Name);

public sealed record SavedAppSettings(
    bool IsLiveMode,
    bool ExportOverviewSelected,
    bool ExportTownComparisonSelected,
    bool ExportTownsSelected,
    bool ExportBusinessesSelected,
    bool ExportMerchantsSelected,
    bool ExportShipsSelected,
    bool ExportConvoyPlannerSelected,
    bool ExportDataBrowserSelected,
    string ExportDirectory,
    string RouteExportDirectory,
    long? ManualGameWorldAddress,
    bool ShowSkillDecimals = false,
    int HighOccupancyPercent = 95,
    bool ExportRoutesSelected = true,
    bool ExportTavernsSelected = true)
{
    /// <summary>„de“, „en“, „fr“ oder „auto“ (wie das Spiel).</summary>
    public string? Language { get; init; }
    public string? LastGameLanguage { get; init; }

    /// <summary>Programmdatei des zuletzt ausgelesenen Spiels; von dort kommen Holz, Pergament und Schriften.</summary>
    public string? LastGamePath { get; init; }
    public bool ExportTasksSelected { get; init; } = true;
    public bool ExportBalanceSelected { get; init; } = true;
    public bool ExportFinanceSelected { get; init; } = true;
    public bool ExportHistorySelected { get; init; } = true;
    public bool CollectSurplus { get; init; } = true;
    public bool ReturnsLeftovers { get; init; }
    public bool IsPlannerGuideOpen { get; init; } = true;
    public bool ExportHubRoutes { get; init; } = true;
    public bool SupplyWalls { get; init; }
    public ExpansionGoal ExpansionGoal { get; init; }
    public int CitizensPerTown { get; init; } = 45_000;
    public int PurchasePricePercent { get; init; } = PurchasePlanner.DefaultPricePercent;
    public int SalePricePercent { get; init; } = PurchasePlanner.DefaultSalePercent;
    public int ReserveCycles { get; init; } = PurchasePlanner.DefaultReserveCycles;
    public BuildingStyle BuildingStyle { get; init; }
    public SavedHubRoute[]? HubRoutes { get; init; }
    public bool IsWallReminderEnabled { get; init; } = true;
    public int LowWorkloadPercent { get; init; } = 92;
    public int SiegePitchReserve { get; init; } = 40;
    public int SmallestGarrison { get; init; } = 20;
    public string[]? HiddenTaskKinds { get; init; }
    public bool ShowsOnlyShipLoans { get; init; }
    public string[]? HiddenEventKinds { get; init; }
    public string[]? ShownGuests { get; init; }
}
