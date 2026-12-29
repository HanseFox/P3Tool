using System.Globalization;
using Diagnostic;

namespace P3Tool.Calculation;

/// <summary>Ein Zeitpunkt oder Zeitraum auf der waagerechten Achse.</summary>
public sealed record HistoryPoint(uint TimeRaw, string Label, string AxisLabel)
{
    public IReadOnlyList<string> Events { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Monat oder Jahr: Das Spiel merkt sich nur, dass ein Ereignis darin vorkam, nicht wie lange.
    /// Solche Zeiträume werden deshalb nicht hinterlegt; sonst sähe eine Belagerung von drei Wochen wie ein ganzes Jahr aus.
    /// </summary>
    public bool IsLongPeriod { get; init; }

    /// <summary>Ereignisse als Text, bei Monaten und Jahren mit dem Zusatz „zeitweise“.</summary>
    public string EventText => Events.Count == 0 ? string.Empty : IsLongPeriod ? L.F($"zeitweise: {string.Join(", ", Events)}") : string.Join(", ", Events);

    /// <summary>P3Tool hat in diesem Zeitraum nichts aufgezeichnet; die Werte fehlen also nur, statt null zu sein.</summary>
    public bool IsMissing { get; init; }
}

public sealed record HistorySeries(string Name, IReadOnlyList<double?> Values)
{
    /// <summary>Feste Farbnummer, damit eine Linie ihre Farbe behält, wenn andere ausgeblendet werden; null = Platz in der Grafik.</summary>
    public int? Color { get; init; }
}

/// <summary>Eine fertige Grafik: gemeinsame Zeitachse und eine Linie je Reihe.</summary>
public sealed record HistoryChart(string Title, string Unit, IReadOnlyList<HistoryPoint> Points, IReadOnlyList<HistorySeries> Series)
{
    /// <summary>Vorgegebener Wertebereich, wenn mehrere Grafiken denselben Maßstab haben sollen.</summary>
    public (double Lowest, double Highest)? Range { get; init; }

    /// <summary>Auch große Werte mit einer Kommastelle zeigen.</summary>
    public bool ShowsDecimal { get; init; }

    public string Format(double value) =>
        value.ToString(ShowsDecimal || (Math.Abs(value) < 100 && value % 1 != 0) ? "N1" : "N0", CultureInfo.CurrentCulture);

    public (double Lowest, double Highest)? GetOwnRange()
    {
        List<double> values = Series.SelectMany(series => series.Values).OfType<double>().ToList();
        return values.Count == 0 ? null : (values.Min(), values.Max());
    }
}

public sealed record HistoryPlace(int Id, string Name, int ArrayIndex = -1);

/// <summary>Alles, woraus Verlaufsgrafiken entstehen.</summary>
public sealed record HistorySource(
    GameStatistics? Statistics, IReadOnlyList<DailyRecord> Records, uint CurrentTime,
    IReadOnlyList<HistoryPlace> Towns, IReadOnlyList<HistoryPlace> Merchants)
{
    /// <summary>Abgeschlossene Umläufe der eigenen Autorouten, ältester zuerst.</summary>
    public IReadOnlyList<RouteResult> RouteResults { get; init; } = Array.Empty<RouteResult>();

    /// <summary>Händlernummer des Spielers und Kennung seiner Heimatstadt.</summary>
    public int? PlayerIndex { get; init; }
    public int? HomeTownId { get; init; }
}

/// <summary>Reihe eines Stadtthemas, entweder aus der Spielstatistik oder aus der eigenen Aufzeichnung.</summary>
public sealed record TownMetric(
    string Name, Func<TownPeriod, int, GoodId, double?>? FromGame, Func<TownRecord, GoodId, double?>? FromRecord = null)
{
    /// <summary>Reihe der Händlerstatistik, die für die Heimatstadt des Spielers dasselbe sagt.</summary>
    public MerchantSeries? HomeSeries { get; init; }
}

/// <summary>Gewählte Ware mit ihrer festen Farbnummer.</summary>
public sealed record GoodSelection(GoodId Good, int Color);

public sealed record MerchantChart(string Title, string Unit, IReadOnlyList<(string Name, MerchantSeries Series)> Series, bool IsFlow = false, double Factor = 1);

public sealed record HistoryTopic(string Name)
{
    public IReadOnlyList<TownMetric> TownMetrics { get; init; } = Array.Empty<TownMetric>();
    public IReadOnlyList<MerchantChart> MerchantCharts { get; init; } = Array.Empty<MerchantChart>();
    public bool UsesGood { get; init; }

    /// <summary>Mehrere Waren zugleich: je Ware eine Linie in derselben Grafik.</summary>
    public bool AllowsSeveralGoods { get; init; }

    /// <summary>Grafiken ohne einen einzigen Wert weglassen, etwa Städte ohne eigenes Kontor.</summary>
    public bool SkipsEmpty { get; init; }
    public bool ShowsDecimal { get; init; }

    /// <summary>Für die ganze Hanse gilt der Durchschnitt der Städte statt der Summe.</summary>
    public bool IsAverage { get; init; }
    public Func<GoodId, string> Unit { get; init; } = _ => string.Empty;
    public string Note { get; init; } = string.Empty;

    /// <summary>Gewinne und Verluste der Autorouten; „Orte“ sind hier Schiffe und Konvois.</summary>
    public bool IsRouteTopic { get; init; }
    public bool IsMerchantTopic => MerchantCharts.Count > 0;
    public bool IsRecorded => TownMetrics.Any(metric => metric.FromRecord is not null);

    /// <summary>„Alle einzeln“ gibt es nur, wenn je Händler genau eine Grafik entsteht.</summary>
    public bool AllowsAllPlaces => MerchantCharts.Count < 2;

    public override string ToString() => Name;
}

public static class HistoryTopics
{
    /// <summary>So viele Linien lassen sich in einer Grafik noch sicher unterscheiden.</summary>
    public const int HistorySeriesColors = 8;
    private const int RecordedDays = 32, RecordedWeeks = 24, RecordedMonths = 24;
    private static readonly string[] Groups = { L.T("Reiche"), L.T("Wohlhabende"), L.T("Arme"), L.T("Bettler") };
    private static readonly string Gold = L.T("Goldstücke");

    public static readonly HistoryTopic Routes = new(L.T("Autorouten: Gewinn und Verlust"))
    {
        IsRouteTopic = true,
        Note = L.T("Jeder Umlauf zählt an dem Tag, an dem er endet. Verkäufe zählen als Einnahme, Einkäufe als Ausgabe; Löhne und Reparaturen sind nicht enthalten. Ein Verlust entsteht auch, wenn eine Route Waren nur ins eigene Kontor bringt.")
    };

    public static readonly IReadOnlyList<HistoryTopic> All = new HistoryTopic[]
    {
        new(L.T("Händler: Firmenwert und Bargeld"))
        {
            MerchantCharts = new[] { new MerchantChart(L.T("Vermögen"), Gold, new[]
            {
                (L.T("Firmenwert"), MerchantSeries.CompanyValue), (L.T("Bargeld"), MerchantSeries.Cash), (L.T("Kreditschulden"), MerchantSeries.Debts)
            }) }
        },
        new(L.T("Händler: Warenhandel"))
        {
            MerchantCharts = new[] { new MerchantChart(L.T("Warenhandel"), Gold, new[]
            {
                (L.T("Verkauf"), MerchantSeries.GoodsSales), (L.T("Einkauf"), MerchantSeries.GoodsPurchases),
                (L.T("Verkauf außerhalb des Markts"), MerchantSeries.SalesElsewhere), (L.T("Einkauf außerhalb des Markts"), MerchantSeries.PurchasesElsewhere)
            }, IsFlow: true) }
        },
        new(L.T("Händler: Laufende Kosten und Miete"))
        {
            MerchantCharts = new[] { new MerchantChart(L.T("Laufende Kosten und Miete"), Gold, new[]
            {
                (L.T("Löhne der Betriebe"), MerchantSeries.Wages), (L.T("Lohn der Matrosen"), MerchantSeries.SailorWages), (L.T("Mieteinnahmen"), MerchantSeries.Rent),
                (L.T("Lagermiete"), MerchantSeries.StorageRent), (L.T("Grundsteuer"), MerchantSeries.LandTax), (L.T("Reparaturen"), MerchantSeries.Repairs)
            }, IsFlow: true) },
            Note = L.T("Nur die Mieteinnahmen sind Einnahmen. Löhne, Mieten und Steuern rechnet das Spiel je Tag an, bezahlt werden sie gesammelt je Woche.")
        },
        new(L.T("Händler: Bauen, Spenden und Sonstiges"))
        {
            MerchantCharts = new[] { new MerchantChart(L.T("Bauen, Spenden und Sonstiges"), Gold, new[]
            {
                (L.T("Gebäude"), MerchantSeries.Construction), (L.T("Schiffbau"), MerchantSeries.ShipConstruction), (L.T("Spenden"), MerchantSeries.Donations),
                (L.T("Entnahmen aus Stadtkassen"), MerchantSeries.Withdrawals), (L.T("Prämien"), MerchantSeries.Bonuses)
            }, IsFlow: true) },
            Note = L.T("Entnahmen aus Stadtkassen und Prämien sind Einnahmen des Händlers, die übrigen Posten Ausgaben.")
        },
        new(L.T("Händler: Schiffe, Betriebe und Personal"))
        {
            MerchantCharts = new[]
            {
                Count(L.T("Schiffe"), MerchantSeries.Ships), new MerchantChart(L.T("Laderaum"), L.T("Last"), new[] { (L.T("Laderaum"), MerchantSeries.CargoCapacity) }, Factor: 1 / 2000.0),
                Count(L.T("Matrosen"), MerchantSeries.Sailors), Count(L.T("Betriebe"), MerchantSeries.Businesses), Count(L.T("Beschäftigte"), MerchantSeries.Employees),
                new MerchantChart(L.T("Wert der Herstellung je Tag"), Gold, new[] { (L.T("Wert"), MerchantSeries.ProductionValue) }),
                Count(L.T("Wohnhäuser"), MerchantSeries.Houses), Count(L.T("Kontore"), MerchantSeries.Offices)
            }
        },
        new(L.T("Händler: Ansehen"))
        {
            ShowsDecimal = true,
            MerchantCharts = new[] { Count(L.T("Ansehen in der Heimatstadt"), MerchantSeries.HomeReputation), Count(L.T("Ansehen in allen Städten zusammen"), MerchantSeries.HanseReputation) }
        },
        Routes,
        new(L.T("Stadt: Einwohner gesamt und nach Gruppen"))
        {
            TownMetrics = Groups.Select((name, group) => new TownMetric(name, (period, town, _) => period.GetCitizens(town, group)))
                .Prepend(new TownMetric(L.T("Gesamt"), (period, town, _) => period.GetCitizens(town))).ToArray(),
            Unit = _ => L.T("Einwohner")
        },
        new(L.T("Stadt: Zufriedenheit"))
        {
            TownMetrics = Groups.Take(3).Select((name, group) => new TownMetric(name, (period, town, _) => period.GetSatisfaction(town, group))).ToArray(),
            IsAverage = true, Unit = _ => L.T("−40 bis 80")
        },
        new(L.T("Stadt: Schiffsankünfte"))
        {
            TownMetrics = new[] { new TownMetric(L.T("Ankünfte"), (period, town, _) => period.GetShipArrivals(town)) }, Unit = _ => L.T("Schiffe im Zeitraum")
        },
        new(L.T("Ware: Bestand auf dem Markt"))
        {
            TownMetrics = new[] { new TownMetric(L.T("Bestand"), (period, town, good) => period.GetGood(town, GoodSeries.Stock, good)) },
            UsesGood = true, AllowsSeveralGoods = true, Unit = GetUnit
        },
        new(L.T("Ware: Bestand in deinen Kontoren"))
        {
            TownMetrics = new[]
            {
                new TownMetric(L.T("Bestand"), null, (town, good) =>
                    town.OfficeStock is int[] stock ? stock[(int)good] / (double)GameDefinitions.Goods[(int)good].ScalingFactor : null)
            },
            UsesGood = true, AllowsSeveralGoods = true, SkipsEmpty = true, Unit = GetUnit
        },
        new(L.T("Ware: Herstellung und Verbrauch"))
        {
            TownMetrics = new[]
            {
                new TownMetric(L.T("Herstellung"), (period, town, good) => period.GetGood(town, GoodSeries.Production, good) * 7),
                new TownMetric(L.T("Verbrauch"), (period, town, good) => period.GetGood(town, GoodSeries.Consumption, good) * 7)
            },
            UsesGood = true, Unit = good => L.F($"{GetUnit(good)} je Woche")
        },
        new(L.T("Ware: Kaufpreis und Verkaufspreis"))
        {
            TownMetrics = new[]
            {
                new TownMetric(L.T("Kaufpreis"), null, (town, good) => GetPrice(town.BuyPrices, good)),
                new TownMetric(L.T("Verkaufspreis"), null, (town, good) => GetPrice(town.SellPrices, good))
            },
            UsesGood = true, IsAverage = true, Unit = good => L.F($"{Gold} je {GetUnit(good)}")
        },
        new(L.T("Stadt: Stadtkasse"))
        {
            TownMetrics = new[] { new TownMetric(L.T("Stadtkasse"), null, (town, _) => town.Treasury) }, Unit = _ => Gold
        },
        new(L.T("Stadt: Dein Ansehen"))
        {
            TownMetrics = new[] { new TownMetric(L.T("Ansehen"), null, (town, _) => town.Reputation) { HomeSeries = MerchantSeries.HomeReputation } },
            IsAverage = true, ShowsDecimal = true, Unit = _ => L.T("Ansehen"),
            Note = L.T("Für deine Heimatstadt führt das Spiel den Verlauf selbst; dort ist er auch ohne Aufzeichnung vollständig.")
        },
        new(L.T("Stadt: Stadtwache"))
        {
            TownMetrics = new[] { new TownMetric(L.T("Männer"), null, (town, _) => town.Garrison) }, Unit = _ => L.T("Männer")
        },
        new(L.T("Stadt: Auslastung der Wohnhäuser"))
        {
            TownMetrics = Groups.Take(3).Select((name, group) => new TownMetric(name, null,
                (town, _) => town.Occupancy[group] == 0 ? null : town.Occupancy[group])).ToArray(),
            IsAverage = true, Unit = _ => L.T("Prozent")
        },
        new(L.T("Stadt: Wohlwollen des Landesfürsten"))
        {
            TownMetrics = new[] { new TownMetric(L.T("Wohlwollen"), null, (town, _) => PrinceCalculator.GetPercent(town.PrinceFavor)) },
            IsAverage = true, Unit = _ => L.T("Prozent")
        }
    };

    /// <summary>
    /// Baut die Grafiken eines Themas. Ohne <paramref name="place"/> entsteht eine je Stadt oder Händler,
    /// ohne <paramref name="good"/> eine je Ware.
    /// </summary>
    public static IReadOnlyList<HistoryChart> Create(
        HistoryTopic topic, HistorySource source, StatisticsSpan span, HistoryPlace? place, GoodId? good, bool isWholeHanse = false) =>
        CreateCharts(topic, source, span, place, good, isWholeHanse).Select(chart => chart with { ShowsDecimal = topic.ShowsDecimal })
            .Where(chart => !topic.SkipsEmpty || chart.GetOwnRange() is not null).ToList();

    /// <summary>Eine Grafik je Ort und Einheit mit einer Linie je Ware; mehr als acht Linien verteilen sich auf mehrere Grafiken.</summary>
    public static IReadOnlyList<HistoryChart> CreateForGoods(
        HistoryTopic topic, HistorySource source, StatisticsSpan span, HistoryPlace? place, IReadOnlyList<GoodSelection> goods, bool isWholeHanse = false)
    {
        IEnumerable<HistoryPlace?> places = place is null && !isWholeHanse ? source.Towns.Cast<HistoryPlace?>() : new HistoryPlace?[] { place };
        var charts = new List<HistoryChart>();
        foreach (HistoryPlace? town in places)
        {
            string name = town?.Name ?? L.T("Ganze Hanse");
            foreach (IGrouping<(string Unit, int), GoodSelection> group in goods.GroupBy(entry => (GetUnit(entry.Good), entry.Color / HistorySeriesColors)))
            {
                List<(GoodSelection Good, HistoryChart Chart)> single = group
                    .SelectMany(entry => CreateCharts(topic, source, span, town, entry.Good, isWholeHanse).Select(chart => (entry, chart))).ToList();
                if (single.Count == 0)
                    continue;
                var chart = new HistoryChart(single.Count == 1 ? $"{GetName(single[0].Good)} · {name}" : name, single[0].Chart.Unit, single[0].Chart.Points,
                    single.Select(entry => entry.Chart.Series[0] with { Name = GetName(entry.Good), Color = entry.Good.Color % HistorySeriesColors }).ToList())
                    { ShowsDecimal = topic.ShowsDecimal };
                if (!topic.SkipsEmpty || chart.GetOwnRange() is not null)
                    charts.Add(chart);
            }
        }

        return charts;

        static string GetName(GoodSelection entry) => GameDefinitions.Goods[(int)entry.Good].NameDe;
    }

    /// <summary>Zeigt nur die gewünschten Reihen; Grafiken ohne Reihe entfallen. Die übrigen behalten ihre Farbe.</summary>
    public static IReadOnlyList<HistoryChart> Filter(IReadOnlyList<HistoryChart> charts, IReadOnlySet<string> hidden) => hidden.Count == 0 ? charts : charts
        .Select(chart => chart with
        {
            Series = chart.Series.Select((series, index) => series with { Color = series.Color ?? index }).Where(series => !hidden.Contains(series.Name)).ToList()
        })
        .Where(chart => chart.Series.Count > 0).ToList();

    private static IReadOnlyList<HistoryChart> CreateCharts(
        HistoryTopic topic, HistorySource source, StatisticsSpan span, HistoryPlace? place, GoodId? good, bool isWholeHanse)
    {
        if (topic.IsRouteTopic)
            return CreateRouteCharts(source, span, place, isWholeHanse);
        if (topic.IsMerchantTopic)
            return CreateMerchantCharts(topic, source, span, place);

        var charts = new List<HistoryChart>();
        IEnumerable<GoodId> goods = good is GoodId single ? new[] { single }
            : topic.UsesGood ? Enumerable.Range(0, TownRecord.GoodCount).Select(index => (GoodId)index) : new[] { GoodId.Grain };
        List<(HistoryPoint Point, Func<TownMetric, HistoryPlace, GoodId, double?> Get, Func<HistoryPlace, uint> Conditions)> periods =
            topic.IsRecorded
                ? GetRecordedPeriods(source, span, !isWholeHanse && (place is null || place.Id == source.HomeTownId) ? topic.TownMetrics[0].HomeSeries : null) : GetGamePeriods(source, span);
        bool usesAllTowns = place is null && !isWholeHanse;
        foreach (GoodId current in goods)
        {
            string goodName = GameDefinitions.Goods[(int)current].NameDe;
            foreach (IReadOnlyList<HistoryPlace> towns in usesAllTowns
                ? source.Towns.Select(town => (IReadOnlyList<HistoryPlace>)new[] { town })
                : new[] { place is null ? source.Towns : new[] { place } })
            {
                string placeName = isWholeHanse ? L.T("Ganze Hanse") + (topic.IsAverage ? L.T(" (Durchschnitt)") : string.Empty) : towns[0].Name;
                string title = usesAllTowns ? placeName : good is null && topic.UsesGood ? goodName
                    : topic.UsesGood ? $"{goodName} · {placeName}" : placeName;
                charts.Add(new HistoryChart(title, topic.Unit(current),
                    periods.Select(period => period.Point with { Events = isWholeHanse ? Array.Empty<string>() : TownEvents.GetNames(period.Conditions(towns[0])) }).ToList(),
                    topic.TownMetrics.Select(metric => new HistorySeries(metric.Name, periods.Select(period =>
                        Combine(towns.Select(town => period.Get(metric, town, current)), topic.IsAverage)).ToList())).ToList()));
            }
        }

        return charts;
    }

    private static IReadOnlyList<HistoryChart> CreateMerchantCharts(HistoryTopic topic, HistorySource source, StatisticsSpan span, HistoryPlace? place)
    {
        var charts = new List<HistoryChart>();
        foreach (HistoryPlace merchant in place is null ? source.Merchants : new[] { place })
        {
            if (source.Statistics?.Merchants.GetValueOrDefault(merchant.Id)?[span] is not IReadOnlyList<MerchantPeriod> periods)
                continue;
            List<HistoryPoint> points = periods.Select(period => CreatePoint(span, period.TimeRaw)).ToList();
            charts.AddRange(topic.MerchantCharts.Select(chart => new HistoryChart(
                topic.MerchantCharts.Count > 1 ? chart.Title : merchant.Name,
                chart.Unit + (chart.IsFlow ? GetSpanSuffix(span) : string.Empty),
                points, chart.Series.Select(series => new HistorySeries(series.Name,
                    periods.Select(period => (double?)(period.Get(series.Series) * chart.Factor)).ToList())).ToList())));
        }

        return charts;
    }

    /// <summary>Schiffe und Konvois mit mindestens einem Umlauf, die zuletzt gefahrenen zuerst.</summary>
    public static IReadOnlyList<HistoryPlace> GetRoutePlaces(IReadOnlyList<RouteResult> results) => results
        .GroupBy(result => result.DisplayName)
        .OrderByDescending(group => group.Max(result => result.TimeRaw / GameTime.UnitsPerDay))
        .ThenBy(group => group.Key, StringComparer.CurrentCulture)
        .Select((group, index) => new HistoryPlace(index, group.Key)).ToList();

    private static IReadOnlyList<HistoryChart> CreateRouteCharts(HistorySource source, StatisticsSpan span, HistoryPlace? place, bool isTotal)
    {
        IReadOnlyList<RouteResult> results = source.RouteResults;
        if (results.Count == 0)
            return Array.Empty<HistoryChart>();
        string unit = Gold + GetSpanSuffix(span);
        List<(uint Time, uint First, uint End)> periods = GetPeriodRanges(source.CurrentTime, span, results[0].TimeRaw).ToList();
        return isTotal
            ? new[] { Create(L.T("Alle Routen zusammen"), results) }
            : results.GroupBy(result => result.DisplayName)
                .Where(group => place is null || group.Key == place.Name)
                .OrderBy(group => group.Key, StringComparer.CurrentCulture)
                .Select(group => Create(group.Key, group.ToList()))
                .Where(chart => place is not null || chart.Series[0].Values.Any(value => value is not null))
                .ToList();

        HistoryChart Create(string title, IReadOnlyList<RouteResult> own)
        {
            uint begin = own[0].TimeRaw / GameTime.UnitsPerDay;
            Dictionary<uint, long> days = own.GroupBy(result => result.TimeRaw / GameTime.UnitsPerDay)
                .ToDictionary(group => group.Key, group => group.Sum(result => (long)result.Profit));
            return new HistoryChart(title, unit, periods.Select(period => CreatePoint(span, period.Time)).ToList(), new[]
            {
                new HistorySeries(L.T("Gewinn"), periods.Select(period => period.End <= begin
                    ? (double?)null
                    : days.Where(day => day.Key >= period.First && day.Key < period.End).Sum(day => day.Value)).ToList())
            });
        }
    }

    private static string GetSpanSuffix(StatisticsSpan span) => span switch
    {
        StatisticsSpan.Days => L.T(" je Tag"), StatisticsSpan.Weeks => L.T(" je Woche"), StatisticsSpan.Months => L.T(" je Monat"), _ => L.T(" je Jahr")
    };

    /// <summary>Dieselben Zeiträume wie in der Spielstatistik als Spanne von Spieltagen; der laufende Zeitraum zählt mit.</summary>
    private static IEnumerable<(uint Time, uint First, uint End)> GetPeriodRanges(uint currentTime, StatisticsSpan span, uint earliest)
    {
        int count = span switch
        {
            StatisticsSpan.Days => RecordedDays, StatisticsSpan.Weeks => RecordedWeeks, StatisticsSpan.Months => RecordedMonths,
            _ => GameTime.ToDate(currentTime).Year - GameTime.ToDate(earliest).Year
        };
        for (int age = count - 1; age >= (span == StatisticsSpan.Days ? 0 : -1); age--)
        {
            uint time = GameStatistics.GetPeriodTime(span, currentTime, age);
            uint next = GameStatistics.GetPeriodTime(span, currentTime, age - 1);
            yield return span == StatisticsSpan.Weeks
                ? (time, time / GameTime.UnitsPerDay - 6, time / GameTime.UnitsPerDay + 1)
                : (time, time / GameTime.UnitsPerDay, next / GameTime.UnitsPerDay);
        }
    }

    private static List<(HistoryPoint, Func<TownMetric, HistoryPlace, GoodId, double?>, Func<HistoryPlace, uint>)> GetGamePeriods(
        HistorySource source, StatisticsSpan span) =>
        (source.Statistics?.Towns.GetValueOrDefault(span) ?? Array.Empty<TownPeriod>()).Select(period => (
            CreatePoint(span, period.TimeRaw),
            (Func<TownMetric, HistoryPlace, GoodId, double?>)((metric, town, good) => metric.FromGame!(period, town.ArrayIndex, good)),
            (Func<HistoryPlace, uint>)(town => period.GetConditions(town.ArrayIndex)))).ToList();

    /// <summary>Fasst die aufgezeichneten Tage in dieselben Zeiträume wie das Spiel zusammen; der laufende Zeitraum zählt mit.</summary>
    /// <param name="homeSeries">Reihe der Spielstatistik, die in der Heimatstadt statt der Aufzeichnung gilt.</param>
    private static List<(HistoryPoint, Func<TownMetric, HistoryPlace, GoodId, double?>, Func<HistoryPlace, uint>)> GetRecordedPeriods(
        HistorySource source, StatisticsSpan span, MerchantSeries? homeSeries)
    {
        Dictionary<uint, double> home = homeSeries is MerchantSeries series && source.PlayerIndex is int player
            && source.Statistics?.Merchants.GetValueOrDefault(player)?[span] is IReadOnlyList<MerchantPeriod> own
                ? own.ToDictionary(period => period.TimeRaw, period => period.Get(series)) : new();
        var periods = new List<(HistoryPoint, Func<TownMetric, HistoryPlace, GoodId, double?>, Func<HistoryPlace, uint>)>();
        if (source.Records.Count == 0 && home.Count == 0)
            return periods;
        uint earliest = home.Keys.Concat(source.Records.Take(1).Select(day => day.TimeRaw)).Min();
        foreach ((uint time, uint first, uint end) in GetPeriodRanges(source.CurrentTime, span, earliest))
        {
            List<DailyRecord> days = source.Records.Where(day => day.Day >= first && day.Day < end).ToList();
            if (days.Count == 0 && periods.Count == 0 && !home.ContainsKey(time))
                continue;
            // Ereignisse führt das Spiel lückenlos, auch für Tage ohne eigene Aufzeichnung.
            List<TownPeriod> known = GetTownPeriods(StatisticsSpan.Days).Where(period => period.TimeRaw / GameTime.UnitsPerDay >= first && period.TimeRaw / GameTime.UnitsPerDay < end)
                .Concat(GetTownPeriods(span).Where(period => period.TimeRaw == time)).ToList();
            periods.Add((CreatePoint(span, time) with { IsMissing = days.Count == 0 },
                (metric, town, good) => town.Id == source.HomeTownId && home.TryGetValue(time, out double value) ? value : Combine(days.Select(day => day.GetTown(town.Id) is TownRecord record ? metric.FromRecord!(record, good) : null), isAverage: true),
                town => known.Aggregate(days.Aggregate(0u, (bits, day) => bits | (day.GetTown(town.Id)?.Conditions ?? 0)),
                    (bits, period) => bits | period.GetConditions(town.ArrayIndex))));
        }

        return periods;

        IReadOnlyList<TownPeriod> GetTownPeriods(StatisticsSpan wanted) => source.Statistics?.Towns.GetValueOrDefault(wanted) ?? Array.Empty<TownPeriod>();
    }

    private static HistoryPoint CreatePoint(StatisticsSpan span, uint time)
    {
        (int year, int month, int day) = GameTime.ToDate(time);
        string shortMonth = CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(month).TrimEnd('.');
        string shortDay = L.Current == Language.German ? $"{day}.{month}." : $"{day} {shortMonth}";
        return span switch
        {
            StatisticsSpan.Days => new HistoryPoint(time, GameTime.FormatDate(time), shortDay),
            StatisticsSpan.Weeks => new HistoryPoint(time, L.F($"Woche bis {GameTime.FormatDate(time)}"), shortDay),
            StatisticsSpan.Months => new HistoryPoint(time, $"{CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(month)} {year}", $"{shortMonth} {year % 100:00}") { IsLongPeriod = true },
            _ => new HistoryPoint(time, L.F($"Jahr {year}"), year.ToString(CultureInfo.CurrentCulture)) { IsLongPeriod = true }
        };
    }

    private static double? Combine(IEnumerable<double?> values, bool isAverage)
    {
        List<double> known = values.OfType<double>().ToList();
        return known.Count == 0 ? null : isAverage ? known.Average() : known.Sum();
    }

    private static MerchantChart Count(string title, MerchantSeries series) => new(title, string.Empty, new[] { (title, series) });
    private static string GetUnit(GoodId good) => GameDefinitions.Goods[(int)good].Unit;
    private static double? GetPrice(int[] prices, GoodId good) => prices[(int)good] > 0 ? prices[(int)good] : null;
}
