using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using Diagnostic;
using P3Tool.Calculation;
using P3Tool.Services;

namespace P3Tool.ViewModels;

/// <summary>Konvoiplaner: Lademengen und Fahrzeiten der Routen, Planung der Gebiete und Routen-Dateien.</summary>
public sealed partial class MainViewModel
{
    // Mögliche Zielstädte der Gewürzlieferungen und was der Verwalter dort höchstens kaufen soll.
    private IReadOnlySet<TownId> _spiceTowns = new HashSet<TownId>();
    private double _spiceLimit;
    private bool _collectSurplus = true;
    private bool _exportHubRoutes = true;
    private bool _supplyWalls;
    private bool _returnsLeftovers;
    private bool _isPlannerGuideOpen = true;
    private int _reserveForAll = 3;
    private string _routeExportResult = string.Empty;
    private SupplyPlan? _supplyPlan;
    private IReadOnlyList<SupplyRegion> _supplyRegions = Array.Empty<SupplyRegion>();
    private readonly Dictionary<(TownId Hub, GoodId Good), double> _collectShares = new();
    private IReadOnlyList<SupplyRow> _collectRows = Array.Empty<SupplyRow>();
    private string _proposalSummary = string.Empty;

    /// <summary>Was die Konvois auf dem Rückweg ins Lager mitnehmen können.</summary>
    public IReadOnlyList<SupplyRow> CollectRows { get => _collectRows; private set => SetField(ref _collectRows, value); }
    public string ProposalSummary { get => _proposalSummary; private set => SetField(ref _proposalSummary, value); }

    public bool CollectSurplus { get => _collectSurplus; set { if (SetField(ref _collectSurplus, value)) { SaveAppSettings(); RebuildSupplyRows(); } } }
    /// <summary>Lademengen einschließlich Ziegel, Holz und Eisenwaren für den laufenden Mauerbau.</summary>
    public bool SupplyWalls { get => _supplyWalls; set { if (SetField(ref _supplyWalls, value)) { SaveAppSettings(); RebuildSupplyRows(); } } }
    /// <summary>Vierstopp-Route der Tippsammlung: Der Konvoi holt Reste der letzten Lieferung ab, bevor er die neue Menge ablädt.</summary>
    public bool ReturnsLeftovers { get => _returnsLeftovers; set { if (SetField(ref _returnsLeftovers, value)) { SaveAppSettings(); RebuildSupplyRows(); } } }
    public bool IsPlannerGuideOpen { get => _isPlannerGuideOpen; set { if (SetField(ref _isPlannerGuideOpen, value)) SaveAppSettings(); } }

    /// <summary>Tage Reserve, die „Für alle übernehmen“ in jede Zeile schreibt.</summary>
    public int ReserveForAll { get => _reserveForAll; set => SetField(ref _reserveForAll, Math.Clamp(value, 0, ViewModels.TownSupplySettings.HighestReserve)); }

    /// <summary>Rückmeldung nach dem Export der Routen-Dateien.</summary>
    public string RouteExportResult { get => _routeExportResult; set => SetField(ref _routeExportResult, value); }

    public string RouteExportHint => (IsGameRouteDirectoryChosen ? L.T("Das Spiel findet die Dateien dort direkt. ")
            : L.F($"Damit das Spiel die Dateien findet, kopiere sie nach „{GameRouteDirectory}“ oder wähle diesen Ordner gleich als Export-Ordner. "))
        + L.T("Der Dateiname nennt Spieldatum, Lager und Stadt, zum Beispiel 071227-Lue-Rig.");

    /// <summary>Der Spielordner ist bekannt. „AutoRoute“ selbst fehlt, bis die erste Route darin landet.</summary>
    public bool HasGameRouteDirectory => Path.GetDirectoryName(GameRouteDirectory) is string saves && Path.IsPathRooted(saves) && Directory.Exists(saves);

    private bool IsGameRouteDirectoryChosen => string.Equals(
        GetEffectiveRouteExportDirectory().TrimEnd('\\', '/'), GameRouteDirectory.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    /// <summary>Schreibt die Routen-Dateien künftig gleich in den Ordner, aus dem das Spiel sie lädt.</summary>
    public void UseGameRouteDirectory()
    {
        if (HasGameRouteDirectory)
            RouteExportDirectory = GameRouteDirectory;
    }

    /// <summary>Ordner, aus dem jede Ausgabe des Spiels Autorouten lädt; ohne bekannten Spielordner nur der Name.</summary>
    public string GameRouteDirectory => Path.Combine(Path.GetDirectoryName(_gameProcessFilePath ?? _lastGamePath) ?? string.Empty, "Save", "AutoRoute");

    public void ApplyReserveToAll()
    {
        foreach (TownSupplySettings settings in TownSupplySettings)
            settings.SetReserveDays(ReserveForAll);
        SaveSettings();
        RebuildSupplyRows();
    }

    public bool ExportHubRoutes { get => _exportHubRoutes; set { if (SetField(ref _exportHubRoutes, value)) { SaveAppSettings(); UpdateTransfers(); } } }

    private int GetSeaDistance(TownId from, TownId to)
    {
        TownSnapshot? start = _currentTowns.FirstOrDefault(town => town.Id == from), end = _currentTowns.FirstOrDefault(town => town.Id == to);
        if (_world?.SeaDistances is int[,] distances && start is not null && end is not null
            && Math.Max(start.ArrayIndex, end.ArrayIndex) < distances.GetLength(0) && distances[start.ArrayIndex, end.ArrayIndex] is > 0 and int distance)
        {
            return distance;
        }

        return _distanceMatrix is null
            ? throw new InvalidOperationException(DistanceMatrixStatus)
            : SeaTravel.GetDistance(_distanceMatrix.GetBaseDistance(from, to));
    }

    /// <summary>Alle Schiffe und Konvois des Spielers mit ihrer heutigen Autoroute.</summary>
    private IReadOnlyList<RouteConvoy> GetPlayerConvoys()
    {
        if (_world is not { PlayerIndex: int player } world)
            return Array.Empty<RouteConvoy>();
        return (_latestSnapshot?.Ships ?? Array.Empty<ShipInfo>())
            .Where(ship => ship.MerchantId == player && ship.CapacityBarrels > 0)
            .GroupBy(ship => world.Convoys.FirstOrDefault(convoy => convoy.ShipIndices.Contains(ship.Index))?.ShipIndices[0] ?? ship.Index)
            .Select(ships =>
            {
                TradeRoute? route = world.FindRoute(ships.First().Index);
                string name = route?.ShipName ?? ships.First().Name;
                return new RouteConvoy(name, ships.Count() > 1 ? L.F($"{name} ({ships.Count()} Schiffe)") : name, ships.Sum(ship => ship.CapacityBarrels),
                    ships.Select(ship => ship.TypeRaw switch
                    {
                        0 => ConvoyShipType.Schnigge, 1 => ConvoyShipType.Kraier, 3 => ConvoyShipType.Holk, _ => ConvoyShipType.Kogge
                    }).MinBy(type => SeaTravel.GetSpeed(type, 0)),
                    route?.Stops.Where(stop => !stop.IsSkipped).Select(stop => stop.Town).ToHashSet() ?? new HashSet<string>(), route?.IsActive == true);
            })
            .OrderBy(convoy => convoy.Name, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Gewählter oder von selbst erkannter Konvoi einer Stadt; null, solange keiner feststeht.</summary>
    private static RouteConvoy? GetConvoy(TownSupplySettings settings, string hub, IReadOnlyList<RouteConvoy> convoys) =>
        settings.ConvoyKey is { Length: 0 } ? null
        : settings.ConvoyKey is string key && convoys.FirstOrDefault(convoy => convoy.Key == key) is RouteConvoy chosen ? chosen
        : RoutePlanner.FindConvoy(convoys, hub, settings.TownName);

    private PlannedRoute PlanRoute(TownSnapshot town, TownId hub, TownSupplySettings settings, IReadOnlyList<RouteConvoy> convoys)
    {
        if (!settings.IsValid)
            throw new ArgumentOutOfRangeException(nameof(settings), L.F($"Auslastung oder Reserve von {settings.TownName} sind ungültig."));
        TownDetails? details = _world?.GetTown(town.ArrayIndex);
        RouteConvoy? convoy = GetConvoy(settings, _currentTowns.FirstOrDefault(entry => entry.Id == hub)?.NameDe ?? string.Empty, convoys);
        return RoutePlanner.Plan(
            GetSeaDistance(hub, town.Id), GetSeaDistance(town.Id, hub), RouteFileExporter.StopCount, settings.SlowestShipType, settings.LoadPercentage, convoy,
            cycle => Enumerable.Range(0, SupplyPlanner.GoodCount).Select(good => GetLoad((GoodId)good, cycle)).ToList(),
            GetBarrelsPerUnit, CollectSurplus);

        RouteLoad GetLoad(GoodId good, double cycle)
        {
            // Welche der vier Städte die Gewürze bekommt, steht erst kurz vorher fest; jeder Konvoi nimmt mit, was da ist.
            if (good == GoodId.Spices && _spiceTowns.Contains(town.Id))
                return new RouteLoad(0, _spiceLimit, _spiceLimit);
            RouteLoad load = SupplyPlanner.GetRouteLoad(town, details, good, cycle, GetCollectShare(hub, good), SupplyWalls, settings.ReserveDays);
            // Rohstoffe der eigenen Betriebe bleiben liegen, sonst stünden diese zwischen den beiden Halten still.
            return !ReturnsLeftovers || load.Deliver <= 0 || GoodFlow.Create(town, details, good).OwnConsumption > 0 ? load
                : load with { IsRationed = true, Leftover = load.Deliver * settings.ReserveDays / (cycle + settings.ReserveDays) };
        }
    }

    private static int GetBarrelsPerUnit(int good) => GameDefinitions.Goods[good].Unit == L.T("Last") ? 10 : 1;

    private void UpdateConvoyChoices(IReadOnlyList<RouteConvoy> convoys)
    {
        foreach (TownSupplySettings settings in TownSupplySettings)
        {
            string hub = _currentTowns.FirstOrDefault(town => (int)town.Id == settings.AssignedHubId)?.NameDe ?? string.Empty;
            if (settings.AssignedHubId == (int)settings.TownId)
            {
                settings.SetConvoyChoices(new[] { new ConvoyChoice(settings.ConvoyKey, "—") });
                continue;
            }

            string found = RoutePlanner.FindConvoy(convoys, hub, settings.TownName)?.Name ?? L.T("keiner gefunden");
            settings.SetConvoyChoices(new[] { new ConvoyChoice(null, L.F($"automatisch: {found}")), new ConvoyChoice(string.Empty, L.T("noch keiner")) }
                .Concat(convoys.DistinctBy(convoy => convoy.Key).Select(convoy => new ConvoyChoice(convoy.Key, convoy.Name))).ToList());
        }
    }

    private string _supplyPlanKey = string.Empty;
    private long _supplyPlanTime;

    private void RebuildSupplyRows()
    {
        UpdateSupplyPlan();
        CultureInfo culture = CultureInfo.CurrentCulture;
        int goods = SupplyPlanner.GoodCount;
        IReadOnlyList<RouteConvoy> convoys = GetPlayerConvoys();
        UpdateConvoyChoices(convoys);
        OnPropertyChanged(nameof(RouteExportHint));
        OnPropertyChanged(nameof(HasGameRouteDirectory));
        var loads = new Dictionary<TownId, RouteLoad[]>();
        var cycles = new Dictionary<TownId, double>();
        string status = _world is null
            ? L.T("Lies zuerst die Spieldaten ein.")
            : _world.SeaDistances is null ? L.T("Seewege nicht lesbar; es gelten die Fahrzeiten der Datei „Distances.csv“.") : string.Empty;

        for (int index = 0; index < _currentTowns.Count; index++)
        {
            TownSnapshot town = _currentTowns[index];
            if (TownSupplySettings.FirstOrDefault(entry => entry.TownId == town.Id) is not TownSupplySettings settings)
                continue;
            TownDetails? details = _world?.GetTown(town.ArrayIndex);
            if (settings.AssignedHubId is not int hub || (TownId)hub == town.Id)
            {
                settings.SetRouteInfo("—", "—", string.Empty);
                settings.SetConvoyInfo(false, "—", "—");
                if (settings.AssignedHubId is null)
                    status = L.T("Markiere ein Lager, damit jeder Stadt eine Versorgungsroute zugeordnet wird.");
                continue;
            }

            try
            {
                PlannedRoute route = PlanRoute(town, (TownId)hub, settings, convoys);
                RouteConvoy? convoy = GetConvoy(settings, _currentTowns.FirstOrDefault(entry => entry.Id == (TownId)hub)?.NameDe ?? string.Empty, convoys);
                ConvoyShipType slowest = convoy?.SlowestShip ?? settings.SlowestShipType;
                settings.SetConvoyInfo(convoy is not null, L.F($"{route.OutwardPercent} / {route.ReturnPercent}%"), ShipTypeChoices.First(choice => choice.Type == slowest).Name);
                bool isRiver = details?.IsRiverTown == true
                    || _world?.GetTown(_currentTowns.FirstOrDefault(entry => entry.Id == (TownId)hub)?.ArrayIndex ?? -1)?.IsRiverTown == true;
                settings.SetRouteInfo(L.F($"{route.TravelDays.ToString("0.0", culture)} Tage"), L.F($"{route.CycleDays.ToString("0.0", culture)} Tage"),
                    string.Join(" ", GetRouteWarnings(route, slowest, isRiver, town, details, settings.ReserveDays)),
                    _world is null ? "—" : convoy is null ? L.F($"mindestens {Math.Ceiling(route.RecommendedBarrels).ToString("N0", culture)} Fass")
                        : L.F($"{Math.Ceiling(route.LargestBarrels).ToString("N0", culture)} von {convoy.CapacityBarrels.ToString("N0", culture)} Fass"),
                    route.MissingBarrels >= 1, _world is null ? null : GetCapacityDetails(route, convoy is not null));
                if (_world is null)
                    continue;
                cycles[town.Id] = route.CycleDays / 7;
                loads[town.Id] = route.Loads.ToArray();
            }
            catch (ArgumentOutOfRangeException)
            {
                settings.SetRouteInfo("—", "—", L.T("Auslastung oder Reserve sind ungültig."));
                status = L.T("Für ungültige Werte werden keine Lademengen berechnet.");
            }
            catch (InvalidOperationException exception)
            {
                settings.SetRouteInfo("—", "—", string.Empty);
                status = exception.Message;
            }
        }

        SupplyRows = new ObservableCollection<SupplyRow>(CreateRows(load => load.Deliver.ToString("N0", culture), load => load.Deliver));
        CollectRows = CreateRows(load => load.Collect.ToString("N0", culture), load => load.Collect);
        UpdateTransfers();
        UpdateOffices(loads, cycles);
        UpdateDeliveries(loads);
        DistanceMatrixStatus = status;

        string GetCapacityDetails(PlannedRoute route, bool hasConvoy)
        {
            string Format(double barrels) => Math.Ceiling(barrels).ToString("N0", culture);
            var lines = new List<string> { L.F($"Vom Lager zur Stadt: {Format(route.OutwardBarrels)} Fass") };
            if (route.ExchangeBarrels > 0)
                lines.Add(L.F($"In der Stadt, Lieferung und Reste zusammen: {Format(route.ExchangeBarrels)} Fass"));
            lines.Add(L.F($"Von der Stadt zum Lager: {Format(route.ReturnBarrels)} Fass"));
            lines.Add(hasConvoy ? L.T("Der größte Wert muss in den Konvoi passen.")
                : L.F($"Der größte Wert zählt; dazu kommt Platz, damit der Konvoi nur zu {route.OutwardPercent}% voll ist."));
            return string.Join("\n", lines);
        }

        IEnumerable<string> GetRouteWarnings(PlannedRoute route, ConvoyShipType slowest, bool isRiver, TownSnapshot town, TownDetails? details, int reserveDays)
        {
            if (!SeaTravel.CanEnter(slowest, isRiver))
                yield return L.T("Flussstadt: Nur Schniggen und Kraier kommen in den Hafen.");
            if (route.MissingBarrels >= 1)
                yield return L.F($"Konvoi zu klein: Es fehlen {Math.Ceiling(route.MissingBarrels).ToString("N0", culture)} Fass Laderaum.");
            if (reserveDays > 0 && !ReturnsLeftovers)
                yield return L.T("Ohne „Reste zurückholen“ wächst der Vorrat mit jeder Fahrt.");
            // Liegt mehr als eine ganze Lieferung im Kontor, hat sich dort etwas angesammelt.
            double stored = route.Loads.Select((load, good) => !load.IsRationed ? 0 : GetBarrelsPerUnit(good) * Math.Max(0,
                (details?.Flows?.OwnStock[good] ?? 0) / (double)GameDefinitions.Goods[good].ScalingFactor - load.Deliver)).Sum();
            if (route.Capacity is int capacity && stored >= 1 && stored > capacity - route.ExchangeBarrels)
                yield return L.F($"In {town.NameDe} liegen {Math.Floor(stored).ToString("N0", culture)} Fass mehr als eine Lieferung. Der Konvoi holt sie in mehreren Fahrten zurück und hat solange weniger Platz für Überschüsse.");
            foreach (string condition in details?.Conditions ?? Array.Empty<string>())
                yield return condition + ".";
        }

        List<SupplyRow> CreateRows(Func<RouteLoad, string> format, Func<RouteLoad, double> amount)
        {
            List<RouteLoad[]?> towns = _currentTowns.Select(town => loads.GetValueOrDefault(town.Id)).ToList();
            List<SupplyRow> rows = GameDefinitions.Goods.Take(goods).Select((good, index) => new SupplyRow(
                good.NameDe, good.Unit, towns.Select(town => town is null ? "—" : format(town[index])).ToArray())).ToList();
            rows.Add(new SupplyRow(L.T("Benötigter Laderaum"), L.T("Fass"), towns.Select(town => town is null ? "—" : town
                .Select((load, good) => amount(load) * GetBarrelsPerUnit(good)).Sum()
                .ToString("N0", culture)).ToArray()) { IsTotal = true });
            return rows;
        }
    }

    private double GetCollectShare(TownId hub, GoodId good)
    {
        if (_collectShares.TryGetValue((hub, good), out double share))
            return share;
        SupplyRegion? region = _supplyRegions.FirstOrDefault(entry => entry.Hub == hub);
        double export = _supplyPlan?.Supplies.FirstOrDefault(entry => entry.Good == good && entry.Region == region?.Name)?.ExportNow ?? 0;
        return _collectShares[(hub, good)] = region is null ? 0 : SupplyPlanner.GetCollectShare(region, good, export, SupplyWalls);
    }

    // Vollversorgung -----------------------------------------------------------------------

    private List<SupplyRegion> GetSupplyRegions()
    {
        List<PlannedTown> towns = _currentTowns.Select(town => new PlannedTown(town, _world?.GetTown(town.ArrayIndex))).ToList();
        List<TownSupplySettings> hubs = TownSupplySettings.Where(settings => settings.IsHub).ToList();
        if (hubs.Count == 0)
            return new List<SupplyRegion> { new(WholeHanse, null, towns) };
        Dictionary<TownId, int?> hubByTown = TownSupplySettings.ToDictionary(settings => settings.TownId, settings => settings.AssignedHubId);
        return hubs.Select(hub => new SupplyRegion(
            L.F($"Region {hub.TownName}"), hub.TownId,
            towns.Where(entry => entry.Town.Id == hub.TownId
                || (hubByTown.GetValueOrDefault(entry.Town.Id) == (int)hub.TownId && hubs.All(other => other.TownId != entry.Town.Id))).ToList())).ToList();
    }

    private void UpdateSupplyPlan()
    {
        _collectShares.Clear();
        _spiceTowns = SpiceDelivery.GetDestinations(_currentTowns).Select(town => town.Id).ToHashSet();
        _spiceLimit = PurchasePlanner.GetSpiceLimit(_currentTowns);
        _supplyRegions = GetSupplyRegions();
        if (_consumptionTables is null || _world is null || _currentTowns.Count == 0)
        {
            _supplyPlan = null;
            CoverageRegions = Array.Empty<CoverageRegion>();
            ProposalRegions = Array.Empty<ProposalRegion>();
            OrderRows = Array.Empty<OrderRow>();
            WallSummary = string.Empty;
            ProposalSummary = _consumptionTables is null
                ? L.F($"Betriebstabellen konnten nicht geladen werden: {_consumptionTableError ?? L.T("unbekannter Fehler")}")
                : L.T("Lies zuerst die Spieldaten ein.");
            return;
        }

        // Im Live-Modus kommen jede Sekunde neue Daten; die aufwendige Planung ändert sich dadurch kaum.
        IReadOnlyList<SupplyRegion> regions = _supplyRegions;
        string key = $"{ExpansionGoal} {BuildingStyle} {CitizensPerTown} {SupplyWalls} {_currentMonth} " + string.Join('|', regions.Select(region => region.Name + string.Join(' ', region.Towns.Select(entry => entry.Town.Id))));
        if (IsLiveMode && _supplyPlan is not null && key == _supplyPlanKey && Environment.TickCount64 - _supplyPlanTime < 5000)
            return;
        (_supplyPlanKey, _supplyPlanTime) = (key, Environment.TickCount64);
        SupplyPlan plan = SupplyPlanner.Create(regions, _currentMonth, _consumptionTables,
            (from, to) => SeaTravel.GetDays(GetSeaDistance(from, to), ConvoyShipType.Schnigge, 75), ExpansionGoal,
            entry => TownSize.GetLargest(entry.Town, entry.Details, BuildingStyle, CitizensPerTown), SupplyWalls);
        _supplyPlan = plan;
        UpdateExpansion(plan);
    }

    private static string FormatAmount(double amount, GoodId good) =>
        $"{amount.ToString(amount < 10 ? "0.#" : "N0", CultureInfo.CurrentCulture)} {GameDefinitions.Goods[(int)good].Unit}";

    private static CellMark RateCoverage(int percent) =>
        percent >= 99 ? CellMark.Good : percent >= 90 ? CellMark.Warning : CellMark.Bad;

    // Routen-Dateien -----------------------------------------------------------------------

    public IReadOnlyList<RoutePlan> BuildRoutePlans()
    {
        if (_currentTowns.Count == 0 || _world is null)
            throw new InvalidOperationException(L.T("Lies zuerst die Spieldaten ein, bevor du Routen exportierst."));
        if (_currentDay == 0 || _currentMonth == 0)
            throw new InvalidOperationException(L.T("Das Spieldatum ist nicht verfügbar. Lies zuerst die Spieldaten ein."));

        var routes = new List<RoutePlan>(_currentTowns.Count);
        IReadOnlyList<RouteConvoy> convoys = GetPlayerConvoys();
        foreach (TownSnapshot town in _currentTowns)
        {
            TownSupplySettings settings = TownSupplySettings.FirstOrDefault(entry => entry.TownId == town.Id)
                ?? throw new InvalidOperationException(L.F($"Für {town.NameDe} fehlen die Konvoieinstellungen."));
            if (settings.AssignedHubId is not int hubId || (TownId)hubId == town.Id || !settings.IsRouteExported)
                continue;

            TownSnapshot hub = _currentTowns.FirstOrDefault(entry => entry.Id == (TownId)hubId)
                ?? throw new InvalidOperationException(L.F($"Das zugeordnete Regionallager von {town.NameDe} ist nicht verfügbar."));
            IReadOnlyList<RouteLoad> loads = PlanRoute(town, hub.Id, settings, convoys).Loads;
            RoutePlan plan = CreatePlan(hub, town, good => loads[good].Deliver, good => CollectSurplus ? loads[good].Collect : 0);
            routes.Add(!ReturnsLeftovers ? plan : plan with
            {
                RationedGoods = GameDefinitions.Goods.Select((_, good) => good < SupplyPlanner.GoodCount && loads[good].IsRationed).ToArray()
            });
        }

        if (ExportHubRoutes)
            routes.AddRange(BuildHubRoutes());
        if (routes.Count == 0)
            throw new InvalidOperationException(L.T("Es ist keine Stadt für den Export ausgewählt. Kreuze unter „Städte & Routen“ mindestens eine an, die ein anderes Lager versorgt."));
        return routes;
    }

    private RoutePlan CreatePlan(TownSnapshot hub, TownSnapshot town, Func<int, double> deliver, Func<int, double> collect)
    {
        return new RoutePlan(
            RouteFileExporter.BuildFileName(_currentYear, _currentMonth, _currentDay, hub.Id, town.Id),
            hub.ArrayIndex, town.ArrayIndex, Scale(deliver), Scale(collect));

        int[] Scale(Func<int, double> amounts) => GameDefinitions.Goods.Select((good, index) =>
        {
            double raw = index < SupplyPlanner.GoodCount ? amounts(index) * good.ScalingFactor : 0;
            return raw <= int.MaxValue ? (int)raw
                : throw new InvalidOperationException(L.F($"Die berechnete Menge für {good.NameDe} in {town.NameDe} ist zu groß."));
        }).ToArray();
    }
}

public sealed record SupplyRow(string Name, string Unit, string[] Values)
{
    public bool IsTotal { get; init; }
}
