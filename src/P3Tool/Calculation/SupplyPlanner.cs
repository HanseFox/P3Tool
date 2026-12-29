using Diagnostic;

namespace P3Tool.Calculation;

/// <summary>Stadt mit ihren Zusatzdaten, wie die Planung sie braucht.</summary>
public sealed record PlannedTown(TownSnapshot Town, TownDetails? Details);

/// <summary>Versorgungsgebiet eines Lagers. Ohne Lager bildet die ganze Hanse ein Gebiet.</summary>
public sealed record SupplyRegion(string Name, TownId? Hub, IReadOnlyList<PlannedTown> Towns);

/// <summary>Wofür neue Betriebe entstehen sollen.</summary>
public enum ExpansionGoal
{
    /// <summary>Noch nicht gewählt; es wird nichts empfohlen.</summary>
    None,
    /// <summary>Die eigenen Betriebe decken allein, was den Städten fehlt; niemand muss vom Markt kaufen.</summary>
    OwnSupply,
    /// <summary>Alle Städte sind voll ausgebaut, die Anteile der Reichen, Wohlhabenden und Armen bleiben wie heute.</summary>
    FullTowns,
    /// <summary>Alle Städte sind voll ausgebaut und haben nur arme Einwohner.</summary>
    MostCitizens
}

/// <summary>
/// Was eine Route je Umlauf bewegt (Einheit der Ware). <c>Buy</c> ist der Teil von <c>Collect</c>, der nicht aus eigenen
/// Betrieben kommt; ihn muss der Kontorverwalter vorher vom Markt kaufen.
/// </summary>
public sealed record RouteLoad(double Deliver, double Collect, double Buy)
{
    /// <summary>Der Konvoi holt zuerst die Reste der letzten Lieferung an Bord und lädt danach genau <c>Deliver</c> aus.</summary>
    public bool IsRationed { get; init; }

    /// <summary>Rest der letzten Lieferung, der jedes Mal zurückfährt: Das ist die Reserve, solange kein Konvoi zu spät kommt.</summary>
    public double Leftover { get; init; }
}

/// <summary>Empfohlener Neubau in einer Stadt.</summary>
public sealed record BusinessProposal(
    string Region, TownSnapshot Town, BusinessId Business, int Existing, int Count, int Workers, bool IsEfficient,
    IReadOnlyList<(GoodId Good, double Amount)> WeeklyOutput);

/// <summary>Schritt der empfohlenen Ausbaureihenfolge.</summary>
/// <param name="Good">Ware, deren Mangel den Schritt begründet; null, wenn er nur Arbeitsplätze schafft.</param>
/// <param name="CoverageBefore">Deckung dieser Ware in der ganzen Hanse in Prozent.</param>
public sealed record BuildStep(
    string Region, TownSnapshot Town, BusinessId Business, int Count, int TownCount, int TotalCount, int Workers,
    GoodId? Good, double CoverageBefore, double CoverageAfter)
{
    /// <summary>
    /// Betriebe, für die der Schritt einen Rohstoff bereitstellt; sie folgen gleich darauf. Die Deckung zählt ihren Bedarf schon mit.
    /// </summary>
    public BusinessId? Customer { get; init; }
    public int Customers { get; init; }
}

/// <summary>Wöchentliche Lieferung zwischen zwei Gebieten, heute und nach allen Neubauten.</summary>
public sealed record RegionTransfer(GoodId Good, string From, string To, double Now, double After);

/// <summary>Wöchentliche Herstellung einer Ware in einer Stadt, heute und nach allen Neubauten.</summary>
public sealed record TownContribution(TownSnapshot Town, double Production, double ProductionAfter);

/// <summary>Versorgung eines Gebiets mit einer Ware im Jahresmittel je Woche.</summary>
public sealed record RegionSupply(
    string Region, GoodId Good, double Consumption, double Production, double ImportNow, double ExportNow,
    double ConsumptionAfter, double ProductionAfter, double ImportAfter, double ExportAfter, IReadOnlyList<TownContribution> Towns)
{
    /// <summary>Teil des Verbrauchs, der auf laufende Mauerbauten entfällt.</summary>
    public double Walls { get; init; }

    public double Balance => Production - Consumption;
    public double BalanceAfter => ProductionAfter - ConsumptionAfter;
    public int CoverageNow => GetCoverage(Production + ImportNow, Consumption);
    public int CoverageAfter => GetCoverage(ProductionAfter + ImportAfter, ConsumptionAfter);

    private static int GetCoverage(double supply, double demand) =>
        demand < 0.05 ? 100 : (int)Math.Min(100, Math.Floor(100 * supply / demand + 0.5));
}

/// <summary>Arbeitsplätze einer Stadt vor und nach den Neubauten.</summary>
/// <param name="FreePlaces">Arbeitsplätze, die bis zur vollen Stadt noch übrig bleiben; null, wenn das Ziel keine Stadtgröße vorgibt.</param>
public sealed record TownJobs(string Region, TownSnapshot Town, int Jobs, int NewJobs, int FreeJobs, int? FreePlaces)
{
    /// <summary>Angenommene Einwohnerzahl der voll ausgebauten Stadt; null, wenn das Ziel keine vorgibt.</summary>
    public int? LargestSize { get; init; }
    public int JobsAfter => Jobs + NewJobs;

    /// <summary>Ungefähre Einwohnerzahl, wenn alle Stellen besetzt sind: Mit jedem Arbeiter kommen vier Einwohner.</summary>
    public int CitizensAfter => Town.CitizensTotal + (NewJobs + FreeJobs) * SupplyPlanner.CitizensPerWorker;
}

/// <param name="Unmet">Waren, für deren Betriebe in keiner geeigneten Stadt mehr Platz ist, mit der fehlenden Menge je Woche.</param>
public sealed record SupplyPlan(
    IReadOnlyList<RegionSupply> Supplies, IReadOnlyList<BusinessProposal> Proposals, IReadOnlyList<RegionTransfer> Transfers,
    IReadOnlyList<TownJobs> Jobs, IReadOnlyList<(GoodId Good, double Amount)> Imports, IReadOnlyList<(GoodId Good, double Amount)> Unmet)
{
    /// <summary>Alle Neubauten in der Reihenfolge, in der sie am meisten nützen.</summary>
    public IReadOnlyList<BuildStep> Order { get; init; } = Array.Empty<BuildStep>();
}

/// <summary>
/// Plant die Vollversorgung: Was fehlt je Gebiet, was gleichen die Gebiete untereinander aus und welche Betriebe
/// müssen für das gewählte Ziel noch entstehen? Gerechnet wird mit Jahresmitteln (drei Viertel Sommer, ein Viertel Winter).
/// </summary>
public sealed partial class SupplyPlanner
{
    public const int GoodCount = 20;

    /// <summary>Ein Arbeiter bringt drei Angehörige mit (Tippsammlung; passt zu den Städten im Spiel).</summary>
    public const int CitizensPerWorker = 4;

    // So viel höher als im Durchschnitt darf eine Stadt mit Arbeitsplätzen belegt werden, um eine Lieferung aus einem
    // anderen Gebiet oder einen ineffizienten Betrieb zu vermeiden.
    private const double LocalPreference = 0.25, EfficientPreference = 0.5;
    private const int HighestBusinessCount = 30_000;

    // Eine Mauer braucht viel Baustoff in kurzer Zeit. Neue Betriebe sollen den offenen Bedarf innerhalb eines Jahres decken, nicht die Spitze.
    private const int WallPlanWeeks = 52;

    // Mit dem 235. Fachwerkhaus zeigt das Spiel keine armen Einwohner mehr an; wer darüber hinaus kommt, wohnt in Giebelhäusern.
    private const int HighestPoorCitizens = 234 * 280;

    private readonly ConsumptionTables _tables;
    private readonly IReadOnlyList<SupplyRegion> _regions;
    private readonly Func<TownId, TownId, double> _travelDays;
    private readonly ExpansionGoal _goal;
    private readonly List<Candidate> _candidates = new();

    // Heutiger Stand, Grundlage der Planung für das Ziel und die Änderung durch Neubauten, je Gebiet und Ware.
    private readonly double[,] _consumption, _production, _demand, _supply, _addedConsumption, _addedProduction, _walls, _wallPeaks;

    private SupplyPlanner(
        IReadOnlyList<SupplyRegion> regions, int month, ConsumptionTables tables, Func<TownId, TownId, double> travelDays,
        ExpansionGoal goal, Func<PlannedTown, int> largestSize)
    {
        _regions = regions;
        _tables = tables;
        _travelDays = travelDays;
        _goal = goal;
        double[,] CreateTable() => new double[regions.Count, GoodCount];
        (_consumption, _production, _demand, _supply) = (CreateTable(), CreateTable(), CreateTable(), CreateTable());
        (_addedConsumption, _addedProduction, _walls, _wallPeaks) = (CreateTable(), CreateTable(), CreateTable(), CreateTable());
        bool isWinter = BalanceCalculator.IsWinter(month);
        for (int region = 0; region < regions.Count; region++)
        {
            foreach (PlannedTown entry in regions[region].Towns)
            {
                var town = new Candidate(region, entry, IsTownSizeGiven ? largestSize(entry) : null);
                _candidates.Add(town);
                IReadOnlyList<GoodBalance> balances = BalanceCalculator.Calculate(
                    new[] { (entry.Town, entry.Details) }, month, tables.WinterProductionFactors, withFullImports: true);
                for (int good = 0; good < GoodCount; good++)
                    AddTown(town, balances[good], isWinter);
            }
        }
    }

    private bool IsTownSizeGiven => _goal is ExpansionGoal.FullTowns or ExpansionGoal.MostCitizens;

    /// <param name="largestSize">Einwohnerzahl der voll ausgebauten Stadt; nur für die Ziele mit vorgegebener Stadtgröße.</param>
    /// <param name="deliversWalls">Ob Konvois Baustoffe für laufende Mauern bringen; sonst gleichen die Gebiete dafür nichts aus.</param>
    public static SupplyPlan Create(
        IReadOnlyList<SupplyRegion> regions, int month, ConsumptionTables tables, Func<TownId, TownId, double> travelDays,
        ExpansionGoal goal, Func<PlannedTown, int>? largestSize = null, bool deliversWalls = true) =>
        new SupplyPlanner(regions, month, tables, travelDays, goal, largestSize ?? (_ => 0)).Create(deliversWalls);

    /// <summary>
    /// Wochenüberschuss einer Stadt. Baut sie gerade an ihrer Mauer, zählen die Baustoffe dafür immer als ihr eigener Bedarf;
    /// <paramref name="withWalls"/> entscheidet nur, ob ein Fehlbetrag dafür auch geliefert wird.
    /// </summary>
    public static double GetBalance(TownSnapshot town, TownDetails? details, GoodId good, bool withWalls)
    {
        double balance = GoodFlow.Create(town, details, good, withFullImports: true).Balance, afterWalls = balance - BalanceCalculator.GetWallDemand(details, good);
        return afterWalls >= 0 || withWalls ? afterWalls : Math.Min(balance, 0);
    }

    /// <summary>
    /// Mitnahmemenge einer Route für einen Umlauf. Alles, was in der Stadt selbst entsteht, gleich von wem, mindert die Lieferung.
    /// Zurück kommt der gesamte Überschuss, den andere brauchen; was die eigenen Betriebe davon nicht hergeben, muss der Verwalter kaufen.
    /// </summary>
    /// <param name="collectShare">Anteil des Überschusses, der anderswo gebraucht wird (0 bis 1).</param>
    /// <param name="reserveDays">So viele Tage länger als einen Umlauf soll die Lieferung reichen.</param>
    public static RouteLoad GetRouteLoad(
        TownSnapshot town, TownDetails? details, GoodId good, double cycleDays, double collectShare = 1, bool withWalls = false, double reserveDays = 0)
    {
        if ((int)good >= GoodCount)
            return new RouteLoad(0, 0, 0);
        GoodFlow flow = GoodFlow.Create(town, details, good, withFullImports: true);
        double balance = GetBalance(town, details, good, withWalls), cycles = cycleDays / 7;
        double collect = Math.Floor(Math.Max(0, balance) * collectShare * cycles + 0.001);
        double buy = collect - (flow.OwnProduction - flow.OwnConsumption) * cycles;
        return new RouteLoad(
            Math.Max(0, Math.Ceiling(Math.Max(0, -balance) * (cycleDays + reserveDays) / 7 - 0.001)), collect, collect <= 0 ? 0 : Math.Ceiling(Math.Max(0, buy) - 0.001));
    }

    /// <summary>
    /// Anteil der Überschüsse, den ein Gebiet braucht: für seine Städte mit Mangel und für andere Gebiete.
    /// Ohne diese Grenze holten Konvois auch Waren, die niemand abnimmt.
    /// </summary>
    public static double GetCollectShare(SupplyRegion region, GoodId good, double weeklyExport, bool withWalls = false)
    {
        double[] balances = region.Towns.Select(entry => GetBalance(entry.Town, entry.Details, good, withWalls)).ToArray();
        double surplus = balances.Where(balance => balance > 0).Sum();
        double demand = weeklyExport - balances.Where(balance => balance < 0).Sum();
        return surplus <= 0 ? 0 : Math.Min(1, demand / surplus);
    }

    /// <summary>Verbucht eine Stadt mit ihrem heutigen Stand und mit dem Bedarf, den das Ziel vorgibt.</summary>
    private void AddTown(Candidate town, GoodBalance balance, bool isWinter)
    {
        // Der Mauerbau dauert oft Jahre, vor allem ohne Nachschub; seine Baustoffe zählen deshalb wie jeder andere Bedarf.
        int good = (int)balance.Good;
        double citizens = BalanceCalculator.GetYearCitizens(balance.Good, balance.CitizenConsumption, isWinter);
        double consumption = citizens + balance.BusinessConsumption + balance.WallBuilding;
        double production = balance.GetYearBalance(isWinter) + consumption;
        _walls[town.Region, good] += balance.WallBuilding;
        int wallParts = town.Data.Details?.WallRings?.Sum(ring => ring.Open + ring.Building) ?? 0;
        double plannedWalls = balance.WallBuilding * Math.Min(1, (double)Math.Max(wallParts, BalanceCalculator.WallPartsPerWeek) / BalanceCalculator.WallPartsPerWeek / WallPlanWeeks);
        _wallPeaks[town.Region, good] += balance.WallBuilding - plannedWalls;
        _consumption[town.Region, good] += consumption;
        _production[town.Region, good] += production;
        town.Production[good] = production;

        if (_goal == ExpansionGoal.OwnSupply)
        {
            // Fremde Betriebe versorgen nur ihre eigene Stadt; ihr Überschuss müsste gekauft werden.
            GoodFlow flow = GoodFlow.Create(town.Data.Town, town.Data.Details, balance.Good, withFullImports: true);
            double farmed = flow.Production - flow.Import;
            double own = farmed <= 0 ? 0 : (production - flow.Import) * flow.OwnProduction / farmed;
            _demand[town.Region, good] += Math.Max(0, consumption - balance.WallBuilding + plannedWalls - (production - own));
            _supply[town.Region, good] += own;
            return;
        }

        double target = _goal switch
        {
            ExpansionGoal.FullTowns when town.WorkingCitizens > 0 => citizens * town.FullCitizens / town.WorkingCitizens,
            ExpansionGoal.MostCitizens => BalanceCalculator.GetYearCitizens(balance.Good, isWinter: false, citizens:
                (Math.Min(HighestPoorCitizens, town.FullCitizens) * GetCitizenRate(balance.Good, group: 2)
                    + Math.Max(0, town.FullCitizens - HighestPoorCitizens) * GetCitizenRate(balance.Good, group: 1)) / 1000),
            _ => citizens
        };
        _demand[town.Region, good] += target + balance.BusinessConsumption + plannedWalls;
        _supply[town.Region, good] += production;
    }

    /// <summary>Verbrauch von 1000 Bürgern einer Gruppe je Woche in der Einheit der Ware.</summary>
    private double GetCitizenRate(GoodId good, int group) =>
        (_tables.CitizenConsumption.GetValueOrDefault(good)?[group] ?? 0) / (GameDefinitions.Goods[(int)good].Unit == L.T("Last") ? 10 : 1);

    /// <summary>
    /// Gewürze kommen in eine von vier Städten; welche es trifft, lost das Spiel aus. Im Mittel bringt jede ein Viertel dessen in die
    /// Hanse, was diese verbraucht.
    /// </summary>
    private void AddSpices(double[,] consumption, double[,] production, Action<Candidate, double> add)
    {
        const int spices = (int)GoodId.Spices;
        double total = Enumerable.Range(0, _regions.Count).Sum(region => consumption[region, spices]);
        HashSet<TownId> destinations = SpiceDelivery.GetDestinations(_candidates.Select(town => town.Data.Town)).Select(town => town.Id).ToHashSet();
        foreach (Candidate town in _candidates.Where(town => destinations.Contains(town.Data.Town.Id)))
        {
            production[town.Region, spices] += total / destinations.Count;
            add(town, total / destinations.Count);
        }
    }

    private SupplyPlan Create(bool deliversWalls)
    {
        AddSpices(_consumption, _production, (town, amount) => town.Production[(int)GoodId.Spices] += amount);
        Dictionary<(int Good, int From, int To), double> transfersNow =
            GetTransfers(deliversWalls ? _consumption : Reduce(_consumption, _production, _walls), _production);
        // Die Reihenfolge beginnt mit dem heutigen Stand; beim Ziel „nichts vom Markt“ zählen nur eigene Betriebe.
        (double[,] startDemand, double[,] startSupply) = IsTownSizeGiven
            ? (Add(_consumption, _wallPeaks, -1), (double[,])_production.Clone())
            : ((double[,])_demand.Clone(), (double[,])_supply.Clone());
        var blocked = new HashSet<int>();
        for (int count = 0; _goal != ExpansionGoal.None && count < HighestBusinessCount; count++)
        {
            (Candidate Town, BusinessId Business)? next = FindShortage(blocked) ?? (_goal == ExpansionGoal.MostCitizens ? FindLuxury(blocked) : null);
            if (next is not (Candidate town, BusinessId business))
                break;
            Build(town, business);
        }

        // Beim Ziel „nichts vom Markt“ bleibt die fremde Produktion erhalten und zählt deshalb in der Anzeige weiter mit.
        bool isGoalStock = IsTownSizeGiven;
        double[,] consumptionAfter = Add(isGoalStock ? _demand : Add(_consumption, _wallPeaks, _goal == ExpansionGoal.None ? 0 : -1), _addedConsumption, isGoalStock ? 0 : 1);
        double[,] productionAfter = Add(isGoalStock ? _supply : _production, _addedProduction, isGoalStock ? 0 : 1);
        for (int region = 0; region < _regions.Count; region++)
            productionAfter[region, (int)GoodId.Spices] = 0;
        AddSpices(consumptionAfter, productionAfter, (town, amount) => town.Added[(int)GoodId.Spices] = amount - town.Production[(int)GoodId.Spices]);
        Dictionary<(int Good, int From, int To), double> transfersAfter = GetTransfers(consumptionAfter, productionAfter);
        var supplies = new List<RegionSupply>();
        for (int region = 0; region < _regions.Count; region++)
        {
            for (int good = 0; good < GoodCount; good++)
            {
                supplies.Add(new RegionSupply(
                    _regions[region].Name, (GoodId)good,
                    _consumption[region, good], _production[region, good],
                    Sum(transfersNow, good, to: region), Sum(transfersNow, good, from: region),
                    consumptionAfter[region, good], productionAfter[region, good],
                    Sum(transfersAfter, good, to: region), Sum(transfersAfter, good, from: region),
                    _candidates.Where(town => town.Region == region)
                        .Select(town => new TownContribution(town.Data.Town, town.Production[good], town.Production[good] + town.Added[good])).ToList())
                    { Walls = _walls[region, good] });
            }
        }

        double[] missing = Enumerable.Range(0, GoodCount)
            .Select(good => Enumerable.Range(0, _regions.Count).Sum(region => _demand[region, good] - _supply[region, good])).ToArray();
        bool IsProducible(int good) => _candidates.Any(town => town.Producers[good] is not null);
        return new SupplyPlan(
            supplies,
            _candidates.SelectMany(town => town.New.Select(entry => CreateProposal(town, entry.Key, entry.Value)))
                .OrderBy(entry => entry.Town.NameDe, StringComparer.CurrentCulture).ThenBy(entry => entry.Business).ToList(),
            transfersNow.Keys.Union(transfersAfter.Keys).OrderBy(key => key)
                .Select(key => new RegionTransfer((GoodId)key.Good, _regions[key.From].Name, _regions[key.To].Name,
                    transfersNow.GetValueOrDefault(key), transfersAfter.GetValueOrDefault(key)))
                .ToList(),
            _candidates.Select(town => new TownJobs(
                _regions[town.Region].Name, town.Data.Town, town.Jobs, town.NewJobs, town.FreeJobs,
                town.JobLimit is int limit ? Math.Max(0, limit - town.Jobs - town.NewJobs) : null)
                { LargestSize = town.JobLimit is null ? null : town.FullCitizens }).ToList(),
            Enumerable.Range(0, GoodCount).Where(good => missing[good] > 0.05 && !IsProducible(good))
                .Select(good => ((GoodId)good, missing[good])).ToList(),
            _goal == ExpansionGoal.None ? Array.Empty<(GoodId, double)>()
                : Enumerable.Range(0, GoodCount).Where(good => blocked.Contains(good) && missing[good] > 0.05 && IsProducible(good))
                    .Select(good => ((GoodId)good, missing[good])).ToList())
            { Order = CreateOrder(startDemand, startSupply) };

        static double Sum(Dictionary<(int Good, int From, int To), double> transfers, int good, int from = -1, int to = -1) =>
            transfers.Where(entry => entry.Key.Good == good && (from < 0 || entry.Key.From == from) && (to < 0 || entry.Key.To == to))
                .Sum(entry => entry.Value);

        double[,] Add(double[,] first, double[,] second, int factor)
        {
            var result = (double[,])first.Clone();
            for (int region = 0; region < _regions.Count; region++)
            {
                for (int good = 0; good < GoodCount; good++)
                    result[region, good] += factor * second[region, good];
            }
            return result;
        }
    }

    /// <summary>
    /// Bedarf, den Lieferungen decken sollen, wenn keine Baustoffe für Mauern gefahren werden: Die Stadt baut dann nur mit dem,
    /// was sie selbst übrig hat.
    /// </summary>
    private double[,] Reduce(double[,] consumption, double[,] production, double[,] walls)
    {
        var result = (double[,])consumption.Clone();
        for (int region = 0; region < _regions.Count; region++)
        {
            for (int good = 0; good < GoodCount; good++)
            {
                double withoutWalls = consumption[region, good] - walls[region, good];
                result[region, good] = Math.Max(withoutWalls, Math.Min(consumption[region, good], production[region, good]));
            }
        }

        return result;
    }

    /// <summary>Verteilt Überschüsse auf Gebiete mit Mangel, nächstgelegene zuerst.</summary>
    private Dictionary<(int Good, int From, int To), double> GetTransfers(double[,] consumption, double[,] production)
    {
        var pairs = new List<(int From, int To, double Days)>();
        for (int from = 0; from < _regions.Count; from++)
        {
            for (int to = 0; to < _regions.Count; to++)
            {
                if (from != to && _regions[from].Hub is TownId start && _regions[to].Hub is TownId end)
                    pairs.Add((from, to, _travelDays(start, end)));
            }
        }

        pairs.Sort((first, second) => first.Days.CompareTo(second.Days));
        var transfers = new Dictionary<(int, int, int), double>();
        for (int good = 0; good < GoodCount; good++)
        {
            double[] balances = Enumerable.Range(0, _regions.Count).Select(region => production[region, good] - consumption[region, good]).ToArray();
            foreach ((int from, int to, _) in pairs)
            {
                double amount = Math.Min(balances[from], -balances[to]);
                if (amount < 0.05)
                    continue;
                transfers[(good, from, to)] = amount;
                balances[from] -= amount;
                balances[to] += amount;
            }
        }

        return transfers;
    }

    /// <summary>Ware mit dem größten Mangel in der Hanse und der beste Platz für einen weiteren Betrieb.</summary>
    private (Candidate, BusinessId)? FindShortage(HashSet<int> blocked)
    {
        double averageLoad = Math.Max(1, _candidates.Average(town => town.GetLoad(0)));
        while (true)
        {
            int worstGood = -1;
            double worst = 0;
            for (int good = 0; good < GoodCount; good++)
            {
                if (blocked.Contains(good))
                    continue;
                double consumption = 0, missing = 0;
                for (int region = 0; region < _regions.Count; region++)
                {
                    consumption += _demand[region, good];
                    missing += _demand[region, good] - _supply[region, good];
                }

                double share = missing / Math.Max(1, consumption);
                if (missing > 0.05 && share > worst)
                    (worstGood, worst) = (good, share);
            }

            if (worstGood < 0)
                return null;
            Candidate? best = null;
            double lowest = double.MaxValue;
            foreach (Candidate town in _candidates)
            {
                if (town.Producers[worstGood] is not BusinessId business || !HasRoom(town, business))
                    continue;
                double score = town.GetLoad(GetWorkers(business)) / averageLoad
                    + (_supply[town.Region, worstGood] < _demand[town.Region, worstGood] ? 0 : LocalPreference)
                    + (town.IsEfficient[worstGood] ? 0 : EfficientPreference);
                if (score < lowest)
                    (best, lowest) = (town, score);
            }

            if (best is not null)
                return (best, best.Producers[worstGood]!.Value);
            blocked.Add(worstGood);
        }
    }

    /// <summary>
    /// Nächster Betrieb, der nur Arbeitsplätze schafft: Waren, die vor allem Reiche und Wohlhabende kaufen, in deren Verhältnis zueinander.
    /// </summary>
    private (Candidate, BusinessId)? FindLuxury(HashSet<int> blocked)
    {
        foreach (Candidate town in _candidates.OrderBy(town => town.GetLoad(0) - (town.JobLimit ?? 0)))
        {
            (BusinessId Business, double Score)? best = null;
            for (int good = 0; good < GoodCount; good++)
            {
                double weight = GetCitizenRate((GoodId)good, 0) + GetCitizenRate((GoodId)good, 1) - 2 * GetCitizenRate((GoodId)good, 2);
                if (weight <= 0 || town.Producers[good] is not BusinessId business || !HasRoom(town, business)
                    || Enumerable.Range(0, GoodCount).Any(input => blocked.Contains(input) && GetInput(town, business, (GoodId)input) > 0))
                    continue;
                double surplus = Enumerable.Range(0, _regions.Count).Sum(region => _supply[region, good] - _demand[region, good]);
                double score = (surplus + GetOutput(town, business, (GoodId)good)) / weight * (town.IsEfficient[good] ? 1 : 1 / _tables.InefficientFactor);
                if (best is null || score < best.Value.Score)
                    best = (business, score);
            }

            if (best is not null)
                return (town, best.Value.Business);
        }

        return null;
    }

    /// <summary>
    /// Platz für einen weiteren Betrieb. Ab 238 Weingütern oder 212 Hanfhöfen in einer Stadt stellt das Spiel nichts mehr her
    /// (Fehler im Spiel, im Patrizierforum beschrieben).
    /// </summary>
    private static bool HasRoom(Candidate town, BusinessId business)
    {
        if (town.JobLimit is int limit && town.Jobs + town.NewJobs + GetWorkers(business) > limit)
            return false;
        int highest = business switch { BusinessId.Vineyard => 237, BusinessId.HempFarm => 211, _ => int.MaxValue };
        return town.GetTotalCount(business) + town.New.GetValueOrDefault(business) < highest;
    }

    private void Build(Candidate town, BusinessId business)
    {
        double before = GetCapacity(town, business);
        town.New[business] = town.New.GetValueOrDefault(business) + 1;
        town.NewJobs += GetWorkers(business);
        double added = GetCapacity(town, business) - before;
        for (int good = 0; good < GoodCount; good++)
        {
            double output = added * GetOutput(town, business, (GoodId)good), input = added * GetInput(town, business, (GoodId)good);
            _supply[town.Region, good] += output;
            _demand[town.Region, good] += input;
            _addedProduction[town.Region, good] += output;
            _addedConsumption[town.Region, good] += input;
            town.Added[good] += output;
        }
    }

    private BusinessProposal CreateProposal(Candidate town, BusinessId business, int count)
    {
        double existing = GetCapacity(town, business, count: 0);
        double added = GetCapacity(town, business) - existing;
        List<(GoodId Good, double Amount)> output = Enumerable.Range(0, GoodCount)
            .Select(good => ((GoodId)good, Amount: added * GetOutput(town, business, (GoodId)good)))
            .Where(entry => entry.Amount > 0).ToList();
        return new BusinessProposal(
            _regions[town.Region].Name, town.Data.Town, business, (int)Math.Round(town.GetOwnCount(business)), count, count * GetWorkers(business),
            town.IsBusinessEfficient(business) || output.Any(entry => entry.Good == GoodId.WhaleOil), output);
    }

    /// <summary>Betriebe derselben Art in einer Hand arbeiten ab dem dritten ergiebiger; bezogen auf einen einzelnen Betrieb.</summary>
    private double GetCapacity(Candidate town, BusinessId business, int? count = null)
    {
        int total = (int)Math.Round(town.GetOwnCount(business)) + (count ?? town.New.GetValueOrDefault(business));
        return total == 0 ? 0 : total * _tables.BusinessCountFactors.Where(entry => entry.Key <= total).MaxBy(entry => entry.Key).Value;
    }

    /// <summary>Jahresmittel der Wochenmenge eines Betriebs in der Einheit der Ware.</summary>
    private double GetOutput(Candidate town, BusinessId business, GoodId good)
    {
        // Tran entsteht nur in bestimmten Städten und dort immer in voller Menge.
        if (good == GoodId.WhaleOil && !town.CanProduce[(int)good])
            return 0;
        double efficiency = good == GoodId.WhaleOil || town.IsEfficient[(int)good] ? _tables.EfficientFactor : _tables.InefficientFactor;
        return GetYearAmount(_tables.BusinessProductionPerWeek, business, good) * efficiency;
    }

    private double GetInput(Candidate town, BusinessId business, GoodId good) =>
        GetYearAmount(_tables.BusinessConsumptionPerWeek, business, good)
        * (town.IsBusinessEfficient(business) ? _tables.EfficientFactor : _tables.InefficientFactor);

    private double GetYearAmount(
        IReadOnlyDictionary<BusinessId, IReadOnlyDictionary<GoodId, double>> table, BusinessId business, GoodId good)
    {
        double barrels = table.TryGetValue(business, out IReadOnlyDictionary<GoodId, double>? goods) ? goods.GetValueOrDefault(good) : 0;
        double season = 0.75 + 0.25 * _tables.WinterProductionFactors.GetValueOrDefault(business, 1);
        return barrels * season / (GameDefinitions.Goods[(int)good].Unit == L.T("Last") ? 10 : 1);
    }

    public static int GetWorkers(BusinessId business) => business is BusinessId.Brickworks or BusinessId.Pitchmaker ? 15 : 30;

    private sealed class Candidate
    {
        public Candidate(int region, PlannedTown data, int? citizens)
        {
            Region = region;
            Data = data;
            foreach (BusinessWorkforce entry in data.Details?.Workforce?.Values ?? Enumerable.Empty<BusinessWorkforce>())
            {
                Jobs += entry.OwnWorkplaces + entry.RivalWorkplaces + entry.TownEmployees;
                FreeJobs += entry.OwnWorkplaces + entry.RivalWorkplaces - entry.OwnEmployees - entry.RivalEmployees;
            }

            WorkingCitizens = data.Town.CitizensRich + data.Town.CitizensWealthy + data.Town.CitizensPoor;
            // Ein Teil der Einwohner (Wirt, Werft, Stadtwache …) lebt nicht von Betrieben; er bleibt außen vor.
            FullCitizens = Math.Max(citizens ?? 0, WorkingCitizens);
            if (citizens is int size)
                JobLimit = Math.Max(Jobs, Jobs - FreeJobs + (size - WorkingCitizens) / CitizensPerWorker);
            for (int good = 0; good < GoodCount; good++)
            {
                string marker = data.Town.GetWareProductionMarker((GoodId)good);
                CanProduce[good] = marker.Length > 0;
                IsEfficient[good] = marker == "+";
                Producers[good] = marker.Length > 0 ? BusinessGoods.GetProducer((GoodId)good) : null;
            }
        }

        public int Region { get; }
        public PlannedTown Data { get; }
        public int WorkingCitizens { get; }
        /// <summary>Einwohner der voll ausgebauten Stadt.</summary>
        public int FullCitizens { get; }
        public int Jobs { get; }
        public int FreeJobs { get; }
        /// <summary>Arbeitsplätze, bei denen die Stadt voll ist; null ohne vorgegebene Stadtgröße.</summary>
        public int? JobLimit { get; }
        public int NewJobs { get; set; }
        public Dictionary<BusinessId, int> New { get; } = new();
        public double[] Production { get; } = new double[GoodCount];
        public double[] Added { get; } = new double[GoodCount];
        public bool[] CanProduce { get; } = new bool[GoodCount];
        public bool[] IsEfficient { get; } = new bool[GoodCount];
        public BusinessId?[] Producers { get; } = new BusinessId?[GoodCount];

        /// <summary>
        /// Arbeitsplätze der Stadt; daran wird die gleichmäßige Verteilung gemessen. Die heutige Einwohnerzahl zählt nicht,
        /// weil alle Städte etwa gleich groß werden können.
        /// </summary>
        public double GetLoad(int moreJobs) => Jobs + NewJobs + moreJobs;

        public double GetOwnCount(BusinessId business) =>
            Data.Details?.Workforce?.TryGetValue(business, out BusinessWorkforce? entry) == true ? entry.OwnCount : 0;

        public double GetTotalCount(BusinessId business) =>
            Data.Details?.Workforce?.TryGetValue(business, out BusinessWorkforce? entry) == true ? entry.OwnCount + entry.RivalCount : 0;

        public bool IsBusinessEfficient(BusinessId business) => Data.Town.FacilityProductivity[(int)business] >= 1024;
    }
}

/// <summary>Welcher Betrieb welche Ware herstellt.</summary>
public static class BusinessGoods
{
    public static BusinessId? GetProducer(GoodId good) => good switch
    {
        GoodId.Grain => BusinessId.GrainFarm,
        GoodId.Meat or GoodId.Leather => BusinessId.CattleFarm,
        GoodId.Fish or GoodId.WhaleOil => BusinessId.FishermansHouse,
        GoodId.Beer => BusinessId.Brewery,
        GoodId.Salt => BusinessId.Saltery,
        GoodId.Honey => BusinessId.Apiary,
        GoodId.Wine => BusinessId.Vineyard,
        GoodId.Cloth => BusinessId.WeavingMill,
        GoodId.Skins => BusinessId.HuntingLodge,
        GoodId.Timber => BusinessId.Sawmill,
        GoodId.IronGoods => BusinessId.Workshop,
        GoodId.Wool => BusinessId.SheepFarm,
        GoodId.Pitch => BusinessId.Pitchmaker,
        GoodId.PigIron => BusinessId.Ironsmelter,
        GoodId.Hemp => BusinessId.HempFarm,
        GoodId.Pottery => BusinessId.Pottery,
        GoodId.Bricks => BusinessId.Brickworks,
        _ => null
    };
}
