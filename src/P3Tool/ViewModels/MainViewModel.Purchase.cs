using System.Globalization;
using Diagnostic;
using P3Tool.Calculation;

namespace P3Tool.ViewModels;

/// <summary>Konvoiplaner: Was die Kontorverwalter kaufen, verkaufen und liegen lassen sollen.</summary>
public sealed partial class MainViewModel
{
    private int _purchasePricePercent = PurchasePlanner.DefaultPricePercent;
    private string _officeNote = string.Empty;
    private int _salePricePercent = PurchasePlanner.DefaultSalePercent;
    private int _reserveCycles = PurchasePlanner.DefaultReserveCycles;
    private bool _showsOnlyOfficeChanges;
    private IReadOnlyList<OfficeRegion> _officeRegions = Array.Empty<OfficeRegion>();

    // Alle Anweisungen; angezeigt wird die gewählte Stadt.
    private IReadOnlyList<OfficeRegion> _allOfficeRegions = Array.Empty<OfficeRegion>();
    private IReadOnlyList<OfficeTownChoice> _officeTowns = Array.Empty<OfficeTownChoice>();
    private string? _officeTown;
    private bool _showsAllOffices;

    /// <summary>Anweisungen aller Städte, für den Export.</summary>
    internal IReadOnlyList<OfficeRegion> AllOfficeRegions => _allOfficeRegions;
    public IReadOnlyList<OfficeRegion> OfficeRegions { get => _officeRegions; private set => SetField(ref _officeRegions, value); }

    /// <summary>„Alle Städte“ und danach jede Stadt mit einer Route oder einem Lager.</summary>
    public IReadOnlyList<OfficeTownChoice> OfficeTowns { get => _officeTowns; private set => SetField(ref _officeTowns, value); }
    public OfficeTownChoice? SelectedOfficeTown
    {
        get => _officeTowns.FirstOrDefault(choice => choice.Town == (_showsAllOffices ? null : _officeTown));
        set
        {
            if (value is null || value == SelectedOfficeTown)
                return;
            (_officeTown, _showsAllOffices) = (value.Town ?? _officeTown, value.Town is null);
            OnPropertyChanged();
            ShowOfficeTown();
        }
    }

    /// <summary>Blättert zur nächsten (1) oder vorigen (−1) Stadt; nach der letzten folgt wieder die erste.</summary>
    public void MoveOfficeTown(int step)
    {
        List<OfficeTownChoice> towns = _officeTowns.Where(choice => choice.Town is not null).ToList();
        if (towns.Count == 0)
            return;
        int current = _showsAllOffices ? (step > 0 ? -1 : 0) : towns.FindIndex(choice => choice.Town == _officeTown);
        SelectedOfficeTown = towns[(current + step + towns.Count) % towns.Count];
    }

    private void UpdateOfficeTowns(IReadOnlyDictionary<string, int> changes)
    {
        List<OfficeTownChoice> towns = changes.OrderBy(entry => entry.Key, StringComparer.CurrentCulture)
            .Select(entry => new OfficeTownChoice(entry.Key, entry.Value == 0 ? L.F($"{entry.Key} (passt)") : L.F($"{entry.Key} ({entry.Value} zu ändern)"))).ToList();
        if (towns.Count > 0)
            towns.Insert(0, new OfficeTownChoice(null, L.T("Alle Städte")));
        if (_officeTown is null || !changes.ContainsKey(_officeTown))
            _officeTown = towns.FirstOrDefault(choice => choice.Town is not null)?.Town;
        if (!towns.SequenceEqual(_officeTowns))
        {
            OfficeTowns = towns;
            OnPropertyChanged(nameof(SelectedOfficeTown));
        }

        ShowOfficeTown();
    }

    private void ShowOfficeTown()
    {
        List<OfficeRegion> regions = _showsAllOffices ? _allOfficeRegions.ToList() : _allOfficeRegions
            .Select(region => region with { Rows = region.Rows.Where(row => row.Town == _officeTown).Select(row => row with { StartsTown = false }).ToList() })
            .Where(region => region.Rows.Count > 0).ToList();
        if (!HasSameContent(regions, _officeRegions, region => region.Title + string.Join('\n', region.Rows)))
            OfficeRegions = regions;
        OfficeNote = regions.Count > 0
            ? CollectSurplus ? string.Empty
                : L.T("„Überschüsse auf dem Rückweg mitnehmen“ ist unter „Städte & Routen“ ausgeschaltet. Die Routen-Dateien enthalten deshalb keine Rückfracht.")
            : _officeTowns.Count > 0 ? L.T("Alle Anweisungen sind im Spiel schon so eingestellt.")
            : L.T("Hier erscheint etwas, sobald unter „Städte & Routen“ ein Lager markiert ist und die Spieldaten eingelesen sind.");
    }

    public string OfficeNote { get => _officeNote; private set => SetField(ref _officeNote, value); }

    /// <summary>Blendet Anweisungen aus, die im Spiel schon so eingestellt sind.</summary>
    public bool ShowsOnlyOfficeChanges { get => _showsOnlyOfficeChanges; set { if (SetField(ref _showsOnlyOfficeChanges, value)) RebuildSupplyRows(); } }

    /// <summary>Empfohlener Höchstpreis in Prozent des Grundpreises.</summary>
    public int PurchasePricePercent
    {
        get => _purchasePricePercent;
        set
        {
            if (!SetField(ref _purchasePricePercent, Math.Clamp(value, 60, 400)))
                return;
            SaveAppSettings();
            RebuildSupplyRows();
        }
    }

    /// <summary>Niedrigster Verkaufspreis in Prozent des Grundpreises.</summary>
    public int SalePricePercent
    {
        get => _salePricePercent;
        set
        {
            if (!SetField(ref _salePricePercent, Math.Clamp(value, 40, 400)))
                return;
            SaveAppSettings();
            RebuildSupplyRows();
        }
    }

    /// <summary>So viele Umläufe weit reicht der Vorrat, den ein Verwalter für die Konvois bereithält.</summary>
    public int ReserveCycles
    {
        get => _reserveCycles;
        set
        {
            if (!SetField(ref _reserveCycles, Math.Clamp(value, 1, 9)))
                return;
            SaveAppSettings();
            RebuildSupplyRows();
        }
    }

    /// <summary>So viele Wochenbedarfe müssen auf dem Markt liegen; darunter weist P3Tool auf den zu hohen Mindestpreis hin.</summary>
    private const double ScarceWeeks = 1.5;

    /// <param name="loads">Lademengen je Stadt; ohne Eintrag hat die Stadt keine Route.</param>
    /// <param name="cycles">Umlaufdauer der Route in Wochen.</param>
    private void UpdateOffices(IReadOnlyDictionary<TownId, RouteLoad[]> loads, IReadOnlyDictionary<TownId, double> cycles)
    {
        _spiceTargets.Clear();
        _purchases.Clear();
        _advisedTowns.Clear();
        var regions = new List<OfficeRegion>();
        var changes = new Dictionary<string, int>();
        foreach (SupplyRegion region in _supplyRegions.Where(region => region.Hub is not null))
        {
            var rows = new List<OfficeRow>();
            foreach (PlannedTown entry in region.Towns.OrderBy(entry => entry.Town.NameDe, StringComparer.CurrentCulture))
            {
                bool isHub = entry.Town.Id == region.Hub;
                RouteLoad[]? route = isHub ? null : loads.GetValueOrDefault(entry.Town.Id);
                if (!isHub && route is null)
                    continue;
                _advisedTowns.Add(entry.Town.Id);
                for (int good = 0; good < SupplyPlanner.GoodCount; good++)
                {
                    RouteLoad load = isHub ? GetHubLoad(region, entry, (GoodId)good, loads) : route![good];
                    if (CreateOfficeRow(entry, (GoodId)good, load, isHub ? null : cycles[entry.Town.Id], GetCollectShare(region.Hub!.Value, (GoodId)good)) is OfficeRow row)
                        rows.Add(row);
                }
            }

            foreach (IGrouping<string, OfficeRow> town in rows.GroupBy(row => row.Town))
                changes[town.Key] = town.Count(row => !row.IsDone);
            if (ShowsOnlyOfficeChanges)
                rows.RemoveAll(row => row.IsDone);
            if (rows.Count > 0)
                regions.Add(new OfficeRegion(GetRegionTitle(region), SortByTown(rows)));
        }

        _allOfficeRegions = regions;
        UpdateOfficeTowns(changes);
        UpdateImports(_currentTowns);
    }

    /// <summary>Städte und darin Waren nach dem Alphabet, wie im Kontor des Spiels.</summary>
    private static List<OfficeRow> SortByTown(IEnumerable<OfficeRow> rows)
    {
        List<OfficeRow> sorted = rows.OrderBy(row => row.Town, StringComparer.CurrentCulture).ThenBy(row => row.Good, StringComparer.CurrentCulture).ToList();
        for (int index = 1; index < sorted.Count; index++)
        {
            if (sorted[index].Town != sorted[index - 1].Town)
                sorted[index] = sorted[index] with { StartsTown = true };
        }

        return sorted;
    }

    /// <summary>
    /// Im Lager selbst holt kein Konvoi etwas ab. Dort muss liegen, was die Routen der Region und die Routen zu anderen Lagern je Umlauf laden.
    /// </summary>
    private RouteLoad GetHubLoad(SupplyRegion region, PlannedTown hub, GoodId good, IReadOnlyDictionary<TownId, RouteLoad[]> loads)
    {
        double share = GetCollectShare(hub.Town.Id, good);
        GoodFlow flow = GoodFlow.Create(hub.Town, hub.Details, good, withFullImports: true);
        double surplus = Math.Max(0, SupplyPlanner.GetBalance(hub.Town, hub.Details, good, SupplyWalls)) * share;
        double buy = surplus < 0.5 ? 0 : Math.Ceiling(Math.Max(0, surplus - (flow.OwnProduction - flow.OwnConsumption)) - 0.05);
        double departures = region.Towns.Sum(entry => loads.GetValueOrDefault(entry.Town.Id)?[(int)good].Deliver ?? 0);
        return new RouteLoad(0, Math.Ceiling(departures + GetHubExport(hub.Town.Id, (int)good)), buy);
    }

    // Gewürzvorrat, den der Verwalter in den möglichen Zielstädten anlegen soll; im Lager selbst kann er größer sein als üblich.
    private readonly Dictionary<TownId, double> _spiceTargets = new();

    // Kaufempfehlungen für die Seite „Importe“ und die Städte, für die der Konvoiplaner Anweisungen berechnet hat.
    private readonly Dictionary<(TownId Town, GoodId Good), PurchaseAdvice> _purchases = new();
    private readonly HashSet<TownId> _advisedTowns = new();

    private PurchaseAdvice? GetSpiceAdvice(TownSnapshot town, TownDetails? details) => PurchasePlanner.GetAdvice(
        town, details, GoodId.Spices, _spiceTargets.GetValueOrDefault(town.Id, _spiceLimit), PurchasePricePercent, PurchasePlanner.ReservedSpiceWeeks);

    private OfficeOrder? FindOrder(TownSnapshot town, GoodId good) => _world?.PlayerOffices?
        .FirstOrDefault(item => item.Ledger.TownIndex == town.ArrayIndex)?.Ledger.Orders.FirstOrDefault(item => item.Good == good);

    /// <summary>Heute im Spiel eingestellte Anweisung für eine Ware.</summary>
    private static string DescribeOrder(OfficeOrder? order)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        return order is null || (order.Price == 0 && !order.IsReserved) ? L.T("keine")
            : order.Price == 0 ? L.T("nur zurücklegen")
            : order.IsSale ? L.F($"verkaufen ab {order.Price.ToString("N0", culture)}, Rest {order.Amount.ToString("N0", culture)}")
            : L.F($"kaufen bis {order.Price.ToString("N0", culture)}, Bestand {order.Amount.ToString("N0", culture)}");
    }

    /// <summary>Anweisung für eine Ware; null, wenn der Verwalter mit ihr nichts zu tun hat.</summary>
    /// <param name="cycle">Umlaufdauer der Route in Wochen; null im Lager selbst.</param>
    private OfficeRow? CreateOfficeRow(PlannedTown entry, GoodId good, RouteLoad load, double? cycle, double share)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        GoodInfo info = GameDefinitions.Goods[(int)good];
        bool isHub = cycle is null, isSpiceTown = good == GoodId.Spices && _spiceLimit > 0 && _spiceTowns.Contains(entry.Town.Id);
        GoodFlow flow = GoodFlow.Create(entry.Town, entry.Details, good, withFullImports: true);
        double walls = BalanceCalculator.GetWallDemand(entry.Details, good), market = flow.Consumption - flow.OwnConsumption + walls;
        double ownSurplus = flow.OwnProduction - flow.OwnConsumption;
        bool isPurchase = isSpiceTown || (load.Collect > 0 && load.Buy > 0);
        bool isSale = !isPurchase && (isHub || load.Deliver > 0 || ownSurplus >= 0.05)
            && (market >= 0.05 || (!isHub && ownSurplus * cycle > load.Collect + 0.5));
        // Lieferungen für die eigenen Betriebe kommen nur einmal je Umlauf; sonst genügt ein Wochenbedarf.
        double ownNeed = flow.OwnConsumption * (load.Deliver > 0 ? cycle!.Value * ReserveCycles : 1), reserve = Math.Max(0, Math.Ceiling(load.Collect * ReserveCycles + ownNeed - 0.001));
        if (!isPurchase && !isSale && reserve < 1)
            return null;

        if (isSpiceTown)
            _spiceTargets[entry.Town.Id] = isHub ? Math.Max(_spiceLimit, load.Collect * ReserveCycles) : _spiceLimit;
        PurchaseAdvice? purchase = isSpiceTown ? GetSpiceAdvice(entry.Town, entry.Details) : isPurchase ? PurchasePlanner.GetAdvice(entry.Town, entry.Details, good, load.Collect * ReserveCycles, PurchasePricePercent) : null;
        if (purchase is not null)
            _purchases[(entry.Town.Id, good)] = purchase;
        // Vom eigenen Überschuss bleibt etwas, das keine andere Stadt braucht: Er darf den Markt über zwei Wochenbedarfe hinaus füllen.
        double excess = Math.Min(ownSurplus, SupplyPlanner.GetBalance(entry.Town, entry.Details, good, SupplyWalls) * (1 - share));
        SaleAdvice? sale = isSale ? PurchasePlanner.GetSaleAdvice(entry.Town, entry.Details, good, reserve, SalePricePercent, excess >= 0.5) : null;
        double amount = purchase?.StockTarget ?? sale?.Reserve ?? reserve;
        int? price = purchase?.HighestPrice ?? sale?.LowestPrice;

        OfficeCosts? office = _world?.PlayerOffices?.FirstOrDefault(item => item.Ledger.TownIndex == entry.Town.ArrayIndex);
        OfficeOrder? order = office?.Ledger.Orders.FirstOrDefault(item => item.Good == good);
        bool hasOrder = order is not null && order.Price != 0;
        // Preise und Verbrauch schwanken täglich; kleine Abweichungen lohnen kein Umstellen.
        bool isAmountClose = order is not null && Math.Abs(order.Amount - amount) <= Math.Max(1, amount * 0.1);
        bool isDone = !(order?.IsReserved == true && !isHub) && (isPurchase || isSale
            ? hasOrder && price is int wanted && order!.IsSale == isSale && Math.Abs(order.Price - wanted) <= Math.Max(1, wanted * 0.05) && isAmountClose
            : !hasOrder || (order!.IsSale && order.Amount >= amount * 0.9));
        string today = DescribeOrder(order);

        var hints = new List<string>();
        if (office is null)
            hints.Add(L.T("Du hast hier kein Kontor."));
        else if (office.Level is null)
            hints.Add(L.T("Stelle zuerst einen Verwalter ein."));
        if (!isHub && order?.IsReserved == true)
            hints.Add(L.T("Die Menge ist für Konvois gesperrt; hebe die Sperre auf."));
        if ((isPurchase || isSale) && price is null)
            hints.Add(L.T("Diese Stadt bildet gerade keine Preise."));
        if (hasOrder && order!.IsSale && isPurchase)
            hints.Add(L.T("Heute verkauft der Verwalter diese Ware."));
        else if (hasOrder && !order!.IsSale && isSale)
            hints.Add(L.T("Heute kauft der Verwalter diese Ware."));
        else if (hasOrder && order!.IsSale && order.Amount < amount * 0.9)
            hints.Add(L.F($"Heute verkauft er zu viel; es bleiben nur {Format(order.Amount)}."));
        if (purchase is { AvailableNow: < 1 })
            hints.Add(L.F($"Der Kauf beginnt erst, wenn die Stadt mehr als {Format(purchase.TownKeeps)} hat (heute {Format(Math.Floor(entry.Town.GetGoodQuantity(good)))})."));
        if (sale?.Weeks is double weeks && weeks < ScarceWeeks)
            hints.Add(L.F($"Zu diesem Preis reicht der Marktbestand nur {weeks.ToString("0.0", culture)} Wochen."));

        return new OfficeRow(
            entry.Town.NameDe, info.NameDe, isPurchase ? L.T("Kaufen") : isSale ? L.T("Verkaufen") : L.T("Liegen lassen"),
            price is not int value ? "—" : $"{(isPurchase ? L.T("höchstens") : L.T("mindestens"))} {value.ToString("N0", culture)}",
            isSale && amount < 1 ? L.T("nichts aufheben (0)") : $"{(isPurchase ? L.T("bis") : isSale ? L.T("bis noch") : L.T("mindestens"))} {Format(amount)}",
            DescribeConvoy(), isDone ? L.T("passt") : today, string.Join(" ", hints), DescribeCalculation(), isPurchase ? 0 : isSale ? 1 : 2, isDone);

        string Format(double quantity) => $"{Math.Ceiling(quantity).ToString("N0", culture)} {info.Unit}";
        string Number(double quantity) => quantity.ToString("#,0.#;−#,0.#", culture);

        string DescribeConvoy() => isSpiceTown
            ? isHub ? L.F($"laden je Umlauf {Format(load.Collect)}") : L.F($"lädt bis zu {Format(load.Collect)}")
            : isHub
            ? (load.Collect > 0 ? L.F($"laden je Umlauf {Format(load.Collect)}") : "—") + (isPurchase ? L.F($"; {Format(load.Buy)} je Woche kaufen") : string.Empty)
            : load.Deliver > 0 ? L.F($"bringt {Format(load.Deliver)}")
            : load.Collect > 0 ? L.F($"lädt {Format(load.Collect)}{(load.Buy > 0 ? L.F($", davon {Format(load.Buy)} gekauft") : string.Empty)}") : "—";

        string DescribeCalculation()
        {
            if (isSpiceTown)
            {
                return L.F($"Alle {SpiceDelivery.ShortestInterval} bis {SpiceDelivery.LongestInterval} Tage bekommt eine von vier Städten eine Gewürzlieferung, vielleicht diese. {Format(_spiceLimit)} reichen der ganzen Hanse bis zur nächsten. Der Stadt selbst bleibt nach dem Kauf ein Vorrat.");
            }

            double balance = SupplyPlanner.GetBalance(entry.Town, entry.Details, good, withWalls: true);
            string text = L.F($"Je Woche {Number(flow.Production - flow.Import)} hergestellt")
                + (flow.Import >= 0.05 ? L.F($" + {Number(flow.Import)} Importe") : string.Empty) + L.F($" − {Number(flow.Citizens)} Bürger")
                + (flow.BusinessConsumption >= 0.05 ? L.F($" − {Number(flow.BusinessConsumption)} Betriebe") : string.Empty)
                + (walls > 0 ? L.F($" − {Number(walls)} Mauerbau") : string.Empty)
                + (balance >= 0 ? L.F($" = {Number(balance)} übrig") : L.F($" = {Number(-balance)} fehlen"));
            if (cycle is not double length)
                return text + ".";
            string undelivered = walls > 0 && !SupplyWalls && balance < 0 ? L.T(" Baustoffe für die Mauer bringt er nicht mit; dafür fehlt der Haken unter „Städte & Routen“.") : string.Empty;
            if (load.Deliver > 0)
                return L.F($"{text}, je Umlauf ({length.ToString("0.0", CultureInfo.CurrentCulture)} Wochen) {Number(-balance * length)}. Der Konvoi bringt {Format(load.Deliver)}.{undelivered}");
            if (balance < 0.05)
                return $"{text}.{undelivered}";
            double rest = Math.Max(0, balance * length - load.Collect);
            return L.F($"{text}, je Umlauf ({length.ToString("0.0", CultureInfo.CurrentCulture)} Wochen) {Number(balance * length)}. ")
                + (load.Collect <= 0 ? L.T("Kein Konvoi braucht etwas davon; es bleibt hier.")
                    : L.F($"Der Konvoi lädt {Format(load.Collect)}") + (rest < 1 ? "." : share < 0.995 ? L.F($"; mehr wird anderswo nicht gebraucht, {Number(rest)} bleiben hier.") : L.F($"; {Number(rest)} bleiben hier.")));
        }
    }
}

/// <param name="Town">null = alle Städte.</param>
public sealed record OfficeTownChoice(string? Town, string Name);

/// <summary>Bereich einer Region unter „Kontorverwalter“.</summary>
public sealed record OfficeRegion(string Title, IReadOnlyList<OfficeRow> Rows);

/// <summary>Was der Verwalter einer Stadt mit einer Ware tun soll.</summary>
/// <param name="Today">Heute im Spiel eingestellte Anweisung.</param>
/// <param name="IsDone">Die heutige Anweisung entspricht schon der Empfehlung.</param>
public sealed record OfficeRow(
    string Town, string Good, string Action, string Price, string Amount, string Convoy, string Today, string Hint, string Calculation,
    int Order, bool IsDone)
{
    /// <summary>Hier beginnt eine andere Stadt als in der Zeile darüber.</summary>
    public bool StartsTown { get; init; }
}
