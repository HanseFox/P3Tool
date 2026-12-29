using System.Globalization;
using Diagnostic;
using P3Tool.Calculation;
using P3Tool.Services;

namespace P3Tool.ViewModels;

/// <summary>Konvoiplaner: Ausgleich der Regionen und die Routen zwischen den Lagern.</summary>
public sealed partial class MainViewModel
{
    // Auch Einstellungen gerade nicht genutzter Lagerpaare bleiben erhalten.
    private readonly Dictionary<(TownId Start, TownId End), HubRoute> _hubRoutes = new();
    private IReadOnlyList<HubRoute> _hubRouteRows = Array.Empty<HubRoute>();
    private IReadOnlyList<TransferRow> _transferRows = Array.Empty<TransferRow>();
    private string _transferSummary = string.Empty;

    /// <summary>Lagerpaare, zwischen denen heute oder nach den Neubauten etwas auszugleichen ist.</summary>
    public IReadOnlyList<HubRoute> HubRoutes { get => _hubRouteRows; private set => SetField(ref _hubRouteRows, value); }
    public IReadOnlyList<TransferRow> TransferRows { get => _transferRows; private set => SetField(ref _transferRows, value); }
    public string TransferSummary { get => _transferSummary; private set => SetField(ref _transferSummary, value); }

    private void OnHubRouteChanged()
    {
        SaveAppSettings();
        RebuildSupplyRows();
    }

    private static string GetRegionName(TownSnapshot hub) => L.F($"Region {hub.NameDe}");

    /// <summary>Alle Lagerpaare; Start und Ziel stehen in der Reihenfolge der Städteliste.</summary>
    private IEnumerable<(TownSnapshot Start, TownSnapshot End, HubRoute Route)> GetHubPairs()
    {
        List<(TownSnapshot Town, TownSupplySettings Settings)> hubs = TownSupplySettings.Where(settings => settings.IsHub)
            .Select(settings => (Town: _currentTowns.FirstOrDefault(town => town.Id == settings.TownId), settings))
            .Where(entry => entry.Town is not null).Select(entry => (entry.Town!, entry.settings)).ToList();
        for (int first = 0; first < hubs.Count; first++)
        {
            for (int second = first + 1; second < hubs.Count; second++)
            {
                (TownSnapshot start, TownSnapshot end, TownSupplySettings values) = (hubs[first].Town, hubs[second].Town, hubs[second].Settings);
                if (!_hubRoutes.TryGetValue((start.Id, end.Id), out HubRoute? route))
                {
                    _hubRoutes[(start.Id, end.Id)] = route = new HubRoute(
                        new SavedHubRoute(start.Id, end.Id, values.LoadPercentage, values.SlowestShipType), OnHubRouteChanged);
                }

                yield return (start, end, route);
            }
        }
    }

    /// <summary>Dauer von Hin- und Rückfahrt samt Hafenzeiten in Wochen; null bei ungültigen Werten oder ohne Entfernung.</summary>
    private double? GetHubCycleWeeks(HubRoute route)
    {
        if (!route.IsValid)
            return null;
        try
        {
            return SeaTravel.GetCycleDays(GetSeaDistance(route.Start, route.End), GetSeaDistance(route.End, route.Start),
                route.SlowestShipType, route.LoadPercentage, RouteFileExporter.StopCount) / 7;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Menge, die ein Konvoi je Umlauf von einem Lager zum anderen bringt.</summary>
    private double GetHubLoad(int good, TownSnapshot from, TownSnapshot to, double weeks) => Math.Floor(0.001 + weeks * (_supplyPlan?.Transfers
        .FirstOrDefault(entry => (int)entry.Good == good && entry.From == GetRegionName(from) && entry.To == GetRegionName(to))?.Now ?? 0));

    /// <summary>Was die Konvois zu anderen Lagern je Umlauf aus diesem Lager mitnehmen.</summary>
    private double GetHubExport(TownId hub, int good) => GetHubPairs().Where(pair => pair.Start.Id == hub || pair.End.Id == hub)
        .Sum(pair => GetHubCycleWeeks(pair.Route) is not double weeks ? 0
            : pair.Start.Id == hub ? GetHubLoad(good, pair.Start, pair.End, weeks) : GetHubLoad(good, pair.End, pair.Start, weeks));

    private void UpdateTransfers()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        List<RegionTransfer> transfers = _supplyPlan?.Transfers.ToList() ?? new List<RegionTransfer>();
        var routes = new List<HubRoute>();
        var rows = new List<TransferRow>();
        foreach ((TownSnapshot start, TownSnapshot end, HubRoute route) in GetHubPairs())
        {
            List<RegionTransfer> outward = Find(start, end), back = Find(end, start);
            if (outward.Count + back.Count == 0)
                continue;
            double? weeks = GetHubCycleWeeks(route);
            AddRows(start, end, outward, weeks);
            AddRows(end, start, back, weeks);
            double outwardLoad = GetBarrels(start, end, weeks), returnLoad = GetBarrels(end, start, weeks);
            bool isRiver = _world?.GetTown(start.ArrayIndex)?.IsRiverTown == true || _world?.GetTown(end.ArrayIndex)?.IsRiverTown == true;
            route.SetInfo(
                $"{start.NameDe} – {end.NameDe}",
                weeks is null ? "—" : L.F($"{SeaTravel.GetDays(GetSeaDistance(start.Id, end.Id), route.SlowestShipType, route.LoadPercentage).ToString("0.0", culture)} Tage"),
                weeks is double cycle ? L.F($"{(cycle * 7).ToString("0.0", culture)} Tage") : "—",
                L.F($"{outwardLoad.ToString("N0", culture)} Fass"), L.F($"{returnLoad.ToString("N0", culture)} Fass"),
                !route.IsValid ? L.T("Die Auslastung ist ungültig.")
                    : !SeaTravel.CanEnter(route.SlowestShipType, isRiver) ? L.T("Flussstadt: Nur Schniggen und Kraier kommen in den Hafen.")
                    : DescribeFile(start, end, route, outwardLoad + returnLoad));
            routes.Add(route);
        }

        if (!routes.SequenceEqual(_hubRouteRows))
            HubRoutes = routes;
        rows = rows.OrderBy(row => row.From, StringComparer.CurrentCulture).ThenBy(row => row.To, StringComparer.CurrentCulture).ToList();
        if (!rows.SequenceEqual(_transferRows))
            TransferRows = rows;
        TransferSummary = _supplyPlan is null ? string.Empty : _supplyRegions.Count < 2
            ? L.T("Mit nur einer Region gibt es keinen Ausgleich. Markiere unter „Städte & Routen“ mehrere Lager, um die Hanse in Regionen zu teilen.")
            : routes.Count == 0 ? L.T("Zurzeit hat keine Region etwas übrig, das einer anderen fehlt.")
            : L.T("Hat eine Region mehr von einer Ware, als sie selbst braucht, und fehlt sie einer anderen, plant P3Tool dafür eine Lieferung von Lager zu Lager. ")
                + L.T("Die nächstgelegenen Lager kommen zuerst an die Reihe. Je Lagerpaar fährt ein Konvoi hin und zurück; Auslastung und langsamstes Schiff gelten für beide Richtungen.\n")
                + L.F($"„In Routen-Datei exportieren“ schreibt je Lagerpaar eine Datei in den Ordner „{GetEffectiveRouteExportDirectory()}“. Damit das Spiel sie findet, kopiere sie in dessen Ordner „Save\\AutoRoute“. ")
                + L.T("Die Datei enthält die Menge je Umlauf mit der heutigen Herstellung. Exportiere die Routen erneut, wenn neue Betriebe dazugekommen sind.");

        List<RegionTransfer> Find(TownSnapshot from, TownSnapshot to) => transfers
            .Where(entry => entry.From == GetRegionName(from) && entry.To == GetRegionName(to)).OrderBy(entry => entry.Good).ToList();

        void AddRows(TownSnapshot from, TownSnapshot to, List<RegionTransfer> entries, double? weeks) => rows.AddRange(entries.Select(entry =>
        {
            GoodInfo good = GameDefinitions.Goods[(int)entry.Good];
            return new TransferRow(from.NameDe, to.NameDe, good.NameDe, good.Unit, Math.Round(entry.Now, 1),
                weeks is double cycle ? GetHubLoad((int)entry.Good, from, to, cycle) : 0, Math.Round(entry.After, 1));
        }));

        double GetBarrels(TownSnapshot from, TownSnapshot to, double? weeks) => weeks is not double cycle ? 0 : Enumerable.Range(0, SupplyPlanner.GoodCount)
            .Sum(good => GetHubLoad(good, from, to, cycle) * (GameDefinitions.Goods[good].Unit == L.T("Last") ? 10 : 1));
    }

    private string DescribeFile(TownSnapshot start, TownSnapshot end, HubRoute route, double load)
    {
        if (!ExportHubRoutes)
            return L.T("Wird nicht geschrieben: „Auch Routen zwischen den Lagern exportieren“ ist aus.");
        if (!route.IsExported)
            return L.T("Wird nicht geschrieben: Der Haken „Exportieren“ fehlt.");
        if (load < 1)
            return L.T("Wird nicht geschrieben: Heute gibt es noch nichts auszugleichen.");
        return _currentDay == 0 || _currentMonth == 0 ? string.Empty
            : RouteFileExporter.BuildFileName(_currentYear, _currentMonth, _currentDay, start.Id, end.Id);
    }

    /// <summary>Routen zwischen den Lagern; sie tragen den Ausgleich, der mit der heutigen Herstellung möglich ist.</summary>
    private IEnumerable<RoutePlan> BuildHubRoutes()
    {
        if (_supplyPlan is null)
            UpdateSupplyPlan();
        foreach ((TownSnapshot start, TownSnapshot end, HubRoute route) in GetHubPairs())
        {
            if (!route.IsExported)
                continue;
            double weeks = GetHubCycleWeeks(route)
                ?? throw new InvalidOperationException(L.F($"Die Auslastung der Route {start.NameDe} – {end.NameDe} ist ungültig. Ändere sie unter „Ausgleich der Regionen“."));
            RoutePlan plan = CreatePlan(start, end, good => GetHubLoad(good, start, end, weeks), good => GetHubLoad(good, end, start, weeks));
            if (plan.RequiredAmounts.Concat(plan.ReturnAmounts!).Any(amount => amount > 0))
                yield return plan;
        }
    }
}

/// <summary>Ausgleich einer Ware von einer Region in eine andere.</summary>
/// <param name="Load">Menge, die ein Konvoi je Umlauf lädt; sie steht in der Routen-Datei.</param>
public sealed record TransferRow(string From, string To, string Name, string Unit, double Now, double Load, double After)
{
    public string Route => $"{From} → {To}";
}
