using System.Globalization;
using System.Windows.Media.Imaging;
using Diagnostic;
using P3Tool.Calculation;

namespace P3Tool.ViewModels;

/// <summary>Lieferkarte: was die geplanten Konvois je Umlauf zwischen Städten und Lagern bewegen.</summary>
public sealed partial class MainViewModel
{
    private static readonly string AllRegions = L.T("Alle Regionen"), AllGoods = L.T("Alle Waren");

    private readonly bool[] _shownDeliveries = { true, true, true };
    private List<Delivery> _allDeliveries = new();
    private IReadOnlyList<MapDelivery> _mapDeliveries = Array.Empty<MapDelivery>();
    private IReadOnlyList<DeliveryRow> _deliveryRows = Array.Empty<DeliveryRow>();
    private IReadOnlyList<string> _deliveryRegions = new[] { AllRegions };
    private IReadOnlyList<GoodChoice> _deliveryGoods = new[] { new GoodChoice(null, AllGoods, null) };
    private string _selectedDeliveryRegion = AllRegions;
    private GoodChoice? _selectedDeliveryGood;
    private string? _selectedDeliveryTown;
    private bool _showsDeliveryTable, _showsImports = true;
    private IReadOnlyList<MapImport> _mapImports = Array.Empty<MapImport>();

    public IReadOnlyList<MapDelivery> MapDeliveries { get => _mapDeliveries; private set => SetField(ref _mapDeliveries, value); }
    /// <summary>Tägliche Importe je Stadt, passend zu Region, Ware und angeklickter Stadt.</summary>
    public IReadOnlyList<MapImport> MapImports { get => _mapImports; private set => SetField(ref _mapImports, value); }
    public bool ShowsImports { get => _showsImports; set { if (SetField(ref _showsImports, value)) ApplyDeliveryFilter(); } }
    public IReadOnlyList<DeliveryRow> DeliveryRows { get => _deliveryRows; private set => SetField(ref _deliveryRows, value); }
    public IReadOnlyList<string> DeliveryRegions { get => _deliveryRegions; private set => SetField(ref _deliveryRegions, value); }
    public IReadOnlyList<GoodChoice> DeliveryGoods { get => _deliveryGoods; private set => SetField(ref _deliveryGoods, value); }
    public string SelectedDeliveryRegion { get => _selectedDeliveryRegion; set { if (value is not null && SetField(ref _selectedDeliveryRegion, value)) ApplyDeliveryFilter(); } }
    public GoodChoice? SelectedDeliveryGood { get => _selectedDeliveryGood ?? DeliveryGoods[0]; set { if (value is not null && SetField(ref _selectedDeliveryGood, value)) ApplyDeliveryFilter(); } }

    /// <summary>Auf der Karte angeklickte Stadt; null zeigt alle.</summary>
    public string? SelectedDeliveryTown { get => _selectedDeliveryTown; set { if (SetField(ref _selectedDeliveryTown, value)) ApplyDeliveryFilter(); } }
    public bool ShowsBetweenRegions { get => IsShown(DeliveryKind.BetweenRegions); set => SetShown(DeliveryKind.BetweenRegions, value); }
    public bool ShowsCollections { get => IsShown(DeliveryKind.ToHub); set => SetShown(DeliveryKind.ToHub, value); }
    public bool ShowsSupplies { get => IsShown(DeliveryKind.FromHub); set => SetShown(DeliveryKind.FromHub, value); }

    public bool ShowsDeliveryTable
    {
        get => _showsDeliveryTable;
        set
        {
            if (!SetField(ref _showsDeliveryTable, value))
                return;
            OnPropertyChanged(nameof(ShowsDeliveryMap));
        }
    }

    public bool ShowsDeliveryMap => !ShowsDeliveryTable;

    public string DeliverySummary
    {
        get
        {
            CultureInfo culture = CultureInfo.CurrentCulture;
            if (_allDeliveries.Count == 0)
                return L.T("Hier erscheinen Lieferungen, sobald unter „Städte & Routen“ ein Lager markiert ist und die Spieldaten eingelesen sind.");
            string town = SelectedDeliveryTown is null ? L.T("Klicke eine Stadt an, um nur ihre Lieferungen mit allen Waren zu sehen.")
                : L.F($"Nur Lieferungen von und nach {SelectedDeliveryTown}. Klicke die Stadt noch einmal an, um wieder alle zu sehen.");
            if (MapDeliveries.Count == 0)
                return L.F($"Zu dieser Auswahl gibt es keine Lieferung. {town}");
            return L.F($"{MapDeliveries.Count.ToString("N0", culture)} Lieferungen mit zusammen {MapDeliveries.Sum(entry => entry.Barrels).ToString("N0", culture)} Fass Laderaum je Umlauf. {town}");
        }
    }

    private bool IsShown(DeliveryKind kind) => _shownDeliveries[(int)kind];

    private void SetShown(DeliveryKind kind, bool value)
    {
        if (_shownDeliveries[(int)kind] == value)
            return;
        _shownDeliveries[(int)kind] = value;
        OnPropertyChanged(kind switch
        {
            DeliveryKind.BetweenRegions => nameof(ShowsBetweenRegions), DeliveryKind.ToHub => nameof(ShowsCollections), _ => nameof(ShowsSupplies)
        });
        ApplyDeliveryFilter();
    }

    /// <summary>Sammelt dieselben Mengen, die auch in den Routen-Dateien stehen.</summary>
    /// <param name="loads">Lademengen je Stadt; ohne Eintrag hat die Stadt keine Route.</param>
    private void UpdateDeliveries(IReadOnlyDictionary<TownId, RouteLoad[]> loads)
    {
        UpdateMapBase();
        if (DeliveryGoods.Count == 1 || DeliveryGoods[1].Icon != GameImages?.Goods.ElementAtOrDefault((int)DeliveryGoods[1].Good!))
        {
            GoodId? selected = SelectedDeliveryGood?.Good;
            DeliveryGoods = new[] { new GoodChoice(null, AllGoods, null) }.Concat(GameDefinitions.Goods.Take(SupplyPlanner.GoodCount)
                .Select(good => new GoodChoice(good.Id, good.NameDe, GameImages?.Goods.ElementAtOrDefault((int)good.Id)))
                .OrderBy(good => good.Name, StringComparer.CurrentCulture)).ToList();
            _selectedDeliveryGood = DeliveryGoods.First(good => good.Good == selected);
            OnPropertyChanged(nameof(SelectedDeliveryGood));
        }

        var deliveries = new List<Delivery>();
        foreach (SupplyRegion region in _supplyRegions)
        {
            if (region.Towns.FirstOrDefault(entry => entry.Town.Id == region.Hub)?.Town is not TownSnapshot hub)
                continue;
            foreach (TownSnapshot town in region.Towns.Select(entry => entry.Town).Where(town => loads.ContainsKey(town.Id)))
            {
                RouteLoad[] route = loads[town.Id];
                Add(DeliveryKind.FromHub, hub, town, new[] { region.Name }, good => route[good].Deliver);
                Add(DeliveryKind.ToHub, town, hub, new[] { region.Name }, good => CollectSurplus ? route[good].Collect : 0);
            }
        }

        foreach ((TownSnapshot start, TownSnapshot end, HubRoute route) in GetHubPairs())
        {
            if (GetHubCycleWeeks(route) is not double weeks)
                continue;
            string[] regions = { GetRegionName(start), GetRegionName(end) };
            Add(DeliveryKind.BetweenRegions, start, end, regions, good => GetHubLoad(good, start, end, weeks));
            Add(DeliveryKind.BetweenRegions, end, start, regions, good => GetHubLoad(good, end, start, weeks));
        }

        _allDeliveries = deliveries;
        List<string> names = _supplyRegions.Where(region => region.Hub is not null).Select(region => region.Name).Order(StringComparer.CurrentCulture).Prepend(AllRegions).ToList();
        if (!names.SequenceEqual(_deliveryRegions))
        {
            string selected = names.Contains(_selectedDeliveryRegion) ? _selectedDeliveryRegion : AllRegions;
            DeliveryRegions = names;
            _selectedDeliveryRegion = selected;
            OnPropertyChanged(nameof(SelectedDeliveryRegion));
        }

        ApplyDeliveryFilter();

        void Add(DeliveryKind kind, TownSnapshot from, TownSnapshot to, string[] regions, Func<int, double> amount)
        {
            List<(GoodId, double)> goods = Enumerable.Range(0, SupplyPlanner.GoodCount)
                .Select(good => ((GoodId)good, Amount: Math.Floor(amount(good) + 0.001))).Where(entry => entry.Amount >= 1).ToList();
            if (goods.Count > 0)
                deliveries.Add(new Delivery(kind, from.NameDe, to.NameDe, regions, goods));
        }
    }

    private void ApplyDeliveryFilter()
    {
        Dictionary<string, MapTown> towns = MapTowns.ToDictionary(town => town.Name);
        GoodId? selected = SelectedDeliveryGood?.Good;
        var deliveries = new List<MapDelivery>();
        var rows = new List<DeliveryRow>();
        foreach (Delivery delivery in _allDeliveries.Where(entry => IsShown(entry.Kind)
            && (SelectedDeliveryRegion == AllRegions || entry.Regions.Contains(SelectedDeliveryRegion))
            && (SelectedDeliveryTown is null || entry.From == SelectedDeliveryTown || entry.To == SelectedDeliveryTown)))
        {
            List<MapCargo> goods = delivery.Goods.Where(entry => selected is null || entry.Good == selected)
                .Select(entry => new MapCargo(GameDefinitions.Goods[(int)entry.Good].NameDe, FormatAmount(entry.Amount, entry.Good),
                    entry.Amount * (GameDefinitions.Goods[(int)entry.Good].Unit == L.T("Last") ? 10 : 1), GameImages?.Goods.ElementAtOrDefault((int)entry.Good)))
                .OrderBy(cargo => cargo.Name, StringComparer.CurrentCulture).ToList();
            if (goods.Count == 0)
                continue;
            if (towns.TryGetValue(delivery.From, out MapTown? from) && towns.TryGetValue(delivery.To, out MapTown? to))
                deliveries.Add(new MapDelivery(delivery.Kind, from, to, goods));
            rows.AddRange(goods.Select(cargo => new DeliveryRow(MapDelivery.GetKindText(delivery.Kind), delivery.From, delivery.To, cargo)));
        }

        if (!deliveries.Select(entry => entry.GetContent()).SequenceEqual(_mapDeliveries.Select(entry => entry.GetContent())))
            MapDeliveries = deliveries;
        rows = rows.OrderBy(row => row.From, StringComparer.CurrentCulture).ThenBy(row => row.To, StringComparer.CurrentCulture).ToList();
        if (!rows.SequenceEqual(_deliveryRows))
            DeliveryRows = rows;
        List<MapImport> imports = ShowsImports ? _currentTowns.Select(town => CreateMapImport(town, selected)).OfType<MapImport>().ToList() : new();
        if (!imports.Select(entry => entry.GetContent()).SequenceEqual(_mapImports.Select(entry => entry.GetContent())))
            MapImports = imports;
        OnPropertyChanged(nameof(DeliverySummary));
    }

    private MapImport? CreateMapImport(TownSnapshot town, GoodId? selected)
    {
        if (SelectedDeliveryTown is not null && town.NameDe != SelectedDeliveryTown
            || SelectedDeliveryRegion != AllRegions && !_supplyRegions.Any(region => region.Name == SelectedDeliveryRegion && region.Towns.Any(entry => entry.Town.Id == town.Id)))
            return null;
        List<MapCargo> goods = (_world?.GetTown(town.ArrayIndex)?.Imports ?? Array.Empty<ImportInfo>()).Where(import => selected is null || import.Good == selected).Select(import =>
        {
            GoodInfo good = GameDefinitions.Goods[(int)import.Good];
            double amount = import.RawPerDay / (double)good.ScalingFactor;
            return new MapCargo(good.NameDe, $"{amount.ToString("0.#", CultureInfo.CurrentCulture)} {good.Unit} {good.NameDe}" + (import.IsThrottled ? L.T(" (gedrosselt, der Markt ist voll)") : string.Empty),
                amount * (good.Unit == L.T("Last") ? 10 : 1), GameImages?.Goods.ElementAtOrDefault((int)import.Good));
        }).OrderBy(cargo => cargo.Name, StringComparer.CurrentCulture).ToList();
        return goods.Count == 0 ? null : new MapImport(town.NameDe, goods);
    }

    /// <summary>Alle geplanten Lieferungen ohne Filter, für den Export.</summary>
    internal IEnumerable<(string Kind, string From, string To, GoodId Good, double Amount)> GetAllDeliveries() => _allDeliveries
        .SelectMany(entry => entry.Goods.Select(cargo => (MapDelivery.GetKindText(entry.Kind), entry.From, entry.To, cargo.Good, cargo.Amount)));

    private sealed record Delivery(DeliveryKind Kind, string From, string To, string[] Regions, List<(GoodId Good, double Amount)> Goods);
}

public enum DeliveryKind { BetweenRegions, ToHub, FromHub }

/// <summary>Auswahl einer Ware mit ihrem Symbol aus dem Spiel; ohne Ware stehen alle zur Auswahl.</summary>
public sealed record GoodChoice(GoodId? Good, string Name, BitmapSource? Icon);

public sealed record MapCargo(string Name, string AmountText, double Barrels, BitmapSource? Icon);

public sealed record DeliveryRow(string Kind, string From, string To, MapCargo Cargo);

/// <summary>Waren, die täglich von außerhalb der Hanse in eine Stadt kommen.</summary>
public sealed record MapImport(string Town, IReadOnlyList<MapCargo> Goods)
{
    public string GetContent() => $"{Town} {string.Join('|', Goods.Select(cargo => cargo.AmountText))} {Goods[0].Icon is null}";
}

/// <summary>Lieferung zwischen zwei Städten auf der Seekarte.</summary>
public sealed record MapDelivery(DeliveryKind Kind, MapTown From, MapTown To, IReadOnlyList<MapCargo> Goods)
{
    public double Barrels { get; } = Goods.Sum(cargo => cargo.Barrels);
    public string Title => $"{From.Name} → {To.Name}";
    public string KindText => GetKindText(Kind);

    public static string GetKindText(DeliveryKind kind) => kind switch
    {
        DeliveryKind.BetweenRegions => L.T("Ausgleich der Regionen"), DeliveryKind.ToHub => L.T("Stadt → Lager"), _ => L.T("Lager → Stadt")
    };

    public string GetContent() => $"{Kind} {From} {To} {string.Join('|', Goods.Select(cargo => cargo.Name + cargo.AmountText))} {Goods[0].Icon is null}";
}
