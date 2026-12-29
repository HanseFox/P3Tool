using System.Globalization;
using System.IO;
using Diagnostic;
using P3Tool.Calculation;
using P3Tool.Services;

namespace P3Tool.ViewModels;

/// <summary>Seite „Verlauf“: Grafiken aus der Spielstatistik und aus der eigenen Aufzeichnung.</summary>
public sealed partial class MainViewModel
{
    private static readonly string SeparateTowns = L.T("Alle Städte einzeln"), SeparateMerchants = L.T("Alle Händler einzeln"), SeparateGoods = L.T("Alle Waren einzeln"),
        SeparateRoutes = L.T("Alle Routen einzeln"), AllRoutes = L.T("Alle Routen zusammen");

    private readonly HistoryStore _historyStore = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "P3Tool", "Verlauf"));
    private bool _isHistoryPage, _hasSharedHistoryScale = true;
    private HistoryTopic _selectedHistoryTopic = HistoryTopics.All[0];
    private IReadOnlyList<string> _historyPlaces = Array.Empty<string>();
    private string? _selectedTownPlace, _selectedMerchantPlace, _selectedRoutePlace;
    private string _selectedHistoryGood = GameDefinitions.Goods[0].NameDe;
    private int _selectedHistorySpan;
    private IReadOnlyList<HistoryChart> _historyCharts = Array.Empty<HistoryChart>();
    private IReadOnlyList<string> _historyColumns = Array.Empty<string>();
    private IReadOnlyList<HistoryTableRow> _historyRows = Array.Empty<HistoryTableRow>();
    private string _historyNote = string.Empty;
    private object? _shownHistory;

    public bool IsHistoryPage { get => _isHistoryPage; private set => SetField(ref _isHistoryPage, value); }
    public IReadOnlyList<HistoryTopic> HistoryTopicChoices => HistoryTopics.All;
    public IReadOnlyList<string> HistoryGoods { get; } = GameDefinitions.Goods.Take(TownRecord.GoodCount).Select(good => good.NameDe).Prepend(SeparateGoods).ToList();
    public IReadOnlyList<string> HistorySpans { get; } = new[] { L.T("Tage"), L.T("Wochen"), L.T("Monate"), L.T("Jahre") };
    public IReadOnlyList<string> HistoryPlaces { get => _historyPlaces; private set => SetField(ref _historyPlaces, value); }
    public IReadOnlyList<HistoryChart> HistoryCharts { get => _historyCharts; private set => SetField(ref _historyCharts, value); }
    public IReadOnlyList<string> HistoryColumns { get => _historyColumns; private set => SetField(ref _historyColumns, value); }
    public IReadOnlyList<HistoryTableRow> HistoryRows { get => _historyRows; private set => SetField(ref _historyRows, value); }
    public string HistoryNote { get => _historyNote; private set => SetField(ref _historyNote, value); }
    public bool UsesHistoryGood => _selectedHistoryTopic.UsesGood && !_selectedHistoryTopic.AllowsSeveralGoods;

    private readonly Dictionary<HistoryTopic, IReadOnlyList<FilterOption>> _historySeries = new();
    private readonly Dictionary<GoodId, int> _historyGoodColors = new() { [GoodId.Grain] = 0 };
    private IReadOnlyList<FilterOption>? _historyGoodOptions;
    private bool _hasSeparateGoodCharts;

    /// <summary>Einzelne Werte des Themas, die sich ausblenden lassen; leer, wenn es nur einen gibt.</summary>
    public IReadOnlyList<FilterOption> HistorySeriesOptions
    {
        get
        {
            if (!_historySeries.TryGetValue(_selectedHistoryTopic, out IReadOnlyList<FilterOption>? options))
            {
                List<string> names = _selectedHistoryTopic.TownMetrics.Select(metric => metric.Name)
                    .Concat(_selectedHistoryTopic.MerchantCharts.SelectMany(chart => chart.Series.Select(series => series.Name))).ToList();
                _historySeries[_selectedHistoryTopic] = options = names.Count < 2
                    ? Array.Empty<FilterOption>() : names.Select(name => new FilterOption(name, true, RefreshHistory)).ToList();
            }

            return options;
        }
    }

    public bool HasHistorySeries => HistorySeriesOptions.Count > 0;

    /// <summary>Waren, die zugleich gezeigt werden, bei Themen mit mehreren Waren.</summary>
    public bool UsesSeveralGoods => _selectedHistoryTopic.AllowsSeveralGoods;
    public IReadOnlyList<FilterOption> HistoryGoodOptions => _historyGoodOptions ??= GameDefinitions.Goods.Take(TownRecord.GoodCount)
        .Select(good => new FilterOption(good.NameDe, _historyGoodColors.ContainsKey(good.Id), OnHistoryGoodsChanged)).ToList();

    /// <summary>Statt gemeinsamer Grafiken eine je Ware; bei „Alle Städte einzeln“ entstünden zu viele.</summary>
    public bool CanSeparateGoods => UsesSeveralGoods && SelectedHistoryPlace != SeparateTowns;
    public bool HasSeparateGoodCharts { get => _hasSeparateGoodCharts; set { if (SetField(ref _hasSeparateGoodCharts, value)) RefreshHistory(); } }

    private bool _isSelectingGoods;

    public void SelectAllHistoryGoods(bool isSelected)
    {
        _isSelectingGoods = true;
        foreach (FilterOption option in HistoryGoodOptions)
            option.IsSelected = isSelected;
        _isSelectingGoods = false;
        OnHistoryGoodsChanged();
    }

    private void OnHistoryGoodsChanged()
    {
        if (_isSelectingGoods)
            return;
        // Jede Ware behält ihre Farbe, solange sie gewählt ist; eine neue bekommt die erste freie.
        for (int good = 0; good < HistoryGoodOptions.Count; good++)
        {
            if (!HistoryGoodOptions[good].IsSelected)
                _historyGoodColors.Remove((GoodId)good);
            else if (!_historyGoodColors.ContainsKey((GoodId)good))
                _historyGoodColors[(GoodId)good] = Enumerable.Range(0, TownRecord.GoodCount).First(color => !_historyGoodColors.ContainsValue(color));
        }
        RefreshHistory();
    }

    public bool HasComparableHistory => SelectedHistoryPlace == SeparateTowns || SelectedHistoryPlace == SeparateMerchants || SelectedHistoryPlace == SeparateRoutes;

    public HistoryTopic SelectedHistoryTopic
    {
        get => _selectedHistoryTopic;
        set
        {
            if (value is null || !SetField(ref _selectedHistoryTopic, value))
                return;
            foreach (string name in new[] { nameof(UsesHistoryGood), nameof(UsesSeveralGoods), nameof(HistorySeriesOptions), nameof(HasHistorySeries) })
                OnPropertyChanged(name);
            RefreshHistory();
        }
    }

    private bool _isExchangingPlaces;

    public string? SelectedHistoryPlace
    {
        get => _isExchangingPlaces ? null : _selectedHistoryTopic.IsRouteTopic ? _selectedRoutePlace : _selectedHistoryTopic.IsMerchantTopic ? _selectedMerchantPlace : _selectedTownPlace;
        set
        {
            if (value is null || value == SelectedHistoryPlace)
                return;
            SetHistoryPlace(value);
            // Alle Städte und alle Waren zugleich wären 500 Grafiken.
            if (value == SeparateTowns && _selectedHistoryGood == SeparateGoods)
                _selectedHistoryGood = GameDefinitions.Goods[0].NameDe;
            RefreshHistory();
        }
    }

    private void SetHistoryPlace(string? place)
    {
        if (_selectedHistoryTopic.IsRouteTopic)
            _selectedRoutePlace = place;
        else if (_selectedHistoryTopic.IsMerchantTopic)
            _selectedMerchantPlace = place;
        else
            _selectedTownPlace = place;
    }

    public string SelectedHistoryGood
    {
        get => _selectedHistoryGood;
        set
        {
            if (value is null || !SetField(ref _selectedHistoryGood, value))
                return;
            if (value == SeparateGoods && _selectedTownPlace == SeparateTowns)
                _selectedTownPlace = WholeHanse;
            RefreshHistory();
        }
    }

    public int SelectedHistorySpan
    {
        get => _selectedHistorySpan;
        set
        {
            if (value >= 0 && SetField(ref _selectedHistorySpan, value))
                RefreshHistory();
        }
    }

    /// <summary>Bei „Alle einzeln“ denselben Maßstab für alle Grafiken benutzen.</summary>
    public bool HasSharedHistoryScale
    {
        get => _hasSharedHistoryScale;
        set
        {
            if (SetField(ref _hasSharedHistoryScale, value))
                RefreshHistory();
        }
    }

    private IReadOnlyList<HistoryChart> _routeCharts = Array.Empty<HistoryChart>();
    private string _routeChartNote = string.Empty;
    private int _routeChartSpan = (int)StatisticsSpan.Months;

    /// <summary>Seite „Routen & Konvois“: alle Routen zusammen und darunter die gewählte.</summary>
    public IReadOnlyList<HistoryChart> RouteCharts { get => _routeCharts; private set => SetField(ref _routeCharts, value); }
    public string RouteChartNote { get => _routeChartNote; private set => SetField(ref _routeChartNote, value); }
    public int RouteChartSpan
    {
        get => _routeChartSpan;
        set
        {
            if (value >= 0 && SetField(ref _routeChartSpan, value))
                UpdateRouteCharts();
        }
    }

    private void UpdateRouteCharts()
    {
        if (_latestSnapshot is not GameSnapshot snapshot)
            return;
        IReadOnlyList<RouteResult> results = snapshot.World?.RouteResults ?? Array.Empty<RouteResult>();
        var source = new HistorySource(null, Array.Empty<DailyRecord>(), snapshot.GameTimeRaw, Array.Empty<HistoryPlace>(), Array.Empty<HistoryPlace>()) { RouteResults = results };
        var charts = new List<HistoryChart>(HistoryTopics.Create(HistoryTopics.Routes, source, (StatisticsSpan)_routeChartSpan, null, null, isWholeHanse: true));
        string? name = SelectedRoute?.ShipName;
        foreach (string place in results.Where(result => result.ShipName == name).Select(result => result.DisplayName).Distinct())
            charts.AddRange(HistoryTopics.Create(HistoryTopics.Routes, source, (StatisticsSpan)_routeChartSpan, new HistoryPlace(0, place), null));
        RouteCharts = charts;
        RouteChartNote = DescribeRouteHistory(HistoryTopics.Routes, results);
        if (name is not null && charts.Count == 1 && results.Count > 0)
            RouteChartNote += " " + L.F($"Für „{name}“ gibt es noch keinen abgeschlossenen Umlauf.");
    }

    private void RecordHistory(GameSnapshot snapshot)
    {
        if (snapshot.World is WorldInfo world && snapshot.Towns.Count > 0
            && snapshot.Merchants?.FirstOrDefault(merchant => merchant.IsPlayer) is MerchantInfo player)
        {
            _historyStore.Add(HistoryStore.GetGameKey(player), DailyRecord.Create(snapshot.GameTimeRaw, snapshot.Towns, world));
        }
    }

    private void RefreshHistory()
    {
        _shownHistory = null;
        if (_latestSnapshot is GameSnapshot snapshot)
            UpdateHistory(snapshot);
        OnPropertyChanged(nameof(SelectedHistoryPlace));
        OnPropertyChanged(nameof(SelectedHistoryGood));
        OnPropertyChanged(nameof(HasComparableHistory));
        OnPropertyChanged(nameof(CanSeparateGoods));
    }

    private void UpdateHistory(GameSnapshot snapshot)
    {
        // Neue Werte gibt es nur einmal je Spieltag.
        var key = (snapshot.Statistics, snapshot.GameTimeRaw / GameTime.UnitsPerDay);
        if (key.Equals(_shownHistory))
            return;
        _shownHistory = key;

        List<HistoryPlace> towns = snapshot.Towns.Select(town => new HistoryPlace((int)town.Id, town.NameDe, town.ArrayIndex))
            .OrderBy(town => town.Name, StringComparer.CurrentCulture).ToList();
        List<HistoryPlace> merchants = (snapshot.Merchants ?? Array.Empty<MerchantInfo>())
            .Where(merchant => snapshot.Statistics?.Merchants.ContainsKey(merchant.Index) == true)
            .OrderByDescending(merchant => merchant.IsPlayer).ThenBy(merchant => merchant.Name, StringComparer.CurrentCulture)
            .Select(merchant => new HistoryPlace(merchant.Index, merchant.IsPlayer ? L.F($"{merchant.Name} (du)") : merchant.Name)).ToList();

        HistoryTopic topic = _selectedHistoryTopic;
        IReadOnlyList<RouteResult> routeResults = snapshot.World?.RouteResults ?? Array.Empty<RouteResult>();
        List<HistoryPlace> routes = HistoryTopics.GetRoutePlaces(routeResults).OrderBy(route => route.Name, StringComparer.CurrentCulture).ToList();
        List<string> places = topic.IsRouteTopic
            ? routes.Select(route => route.Name).Prepend(SeparateRoutes).Prepend(AllRoutes).ToList()
            : topic.IsMerchantTopic
            ? (topic.AllowsAllPlaces ? merchants.Select(merchant => merchant.Name).Append(SeparateMerchants) : merchants.Select(merchant => merchant.Name)).ToList()
            : towns.Select(town => town.Name).Prepend(SeparateTowns).Prepend(WholeHanse).ToList();
        // Beim Austausch der Liste setzt die Auswahlbox die Auswahl sonst zurück. Währenddessen gilt nichts als gewählt,
        // sonst übernimmt die Box den neuen Eintrag, bevor sie ihn kennt, und zeigt nichts an.
        if (!places.SequenceEqual(HistoryPlaces))
        {
            _isExchangingPlaces = true;
            OnPropertyChanged(nameof(SelectedHistoryPlace));
            HistoryPlaces = places;
            _isExchangingPlaces = false;
        }
        if (SelectedHistoryPlace is not string selected || !places.Contains(selected))
        {
            SetHistoryPlace(topic.IsMerchantTopic || topic.IsRouteTopic ? places.FirstOrDefault() : WholeHanse);
        }
        OnPropertyChanged(nameof(SelectedHistoryPlace));
        OnPropertyChanged(nameof(HasComparableHistory));

        IReadOnlyList<DailyRecord> records = _historyStore.GetDays(snapshot.GameTimeRaw);
        byte? homeIndex = snapshot.Merchants?.FirstOrDefault(merchant => merchant.IsPlayer)?.HometownIndex;
        var source = new HistorySource(snapshot.Statistics, records, snapshot.GameTimeRaw, towns, merchants)
        {
            RouteResults = routeResults, PlayerIndex = snapshot.World?.PlayerIndex, HomeTownId = towns.FirstOrDefault(town => town.ArrayIndex == homeIndex)?.Id
        };
        HistoryPlace? place = (topic.IsRouteTopic ? routes : topic.IsMerchantTopic ? merchants : towns).FirstOrDefault(entry => entry.Name == SelectedHistoryPlace);
        int good = GameDefinitions.Goods.Take(TownRecord.GoodCount).ToList().FindIndex(entry => entry.NameDe == _selectedHistoryGood);
        bool isWholeHanse = SelectedHistoryPlace == WholeHanse || SelectedHistoryPlace == AllRoutes;
        List<GoodSelection> goods = _historyGoodColors.OrderBy(entry => entry.Key).Select(entry => new GoodSelection(entry.Key, entry.Value)).ToList();
        IReadOnlyList<HistoryChart> charts = !topic.AllowsSeveralGoods
            ? HistoryTopics.Create(topic, source, (StatisticsSpan)_selectedHistorySpan, place, good < 0 ? null : (GoodId)good, isWholeHanse)
            : CanSeparateGoods && HasSeparateGoodCharts
            ? goods.SelectMany(entry => HistoryTopics.CreateForGoods(topic, source, (StatisticsSpan)_selectedHistorySpan, place, new[] { entry }, isWholeHanse)).ToList()
            : HistoryTopics.CreateForGoods(topic, source, (StatisticsSpan)_selectedHistorySpan, place, goods, isWholeHanse);
        charts = HistoryTopics.Filter(charts, HistorySeriesOptions.Where(option => !option.IsSelected).Select(option => option.Name).ToHashSet());
        if (HasComparableHistory && HasSharedHistoryScale)
        {
            // Last und Fass haben je einen eigenen Maßstab.
            Dictionary<string, List<(double Lowest, double Highest)>> ranges = charts.GroupBy(chart => chart.Unit)
                .ToDictionary(group => group.Key, group => group.Select(chart => chart.GetOwnRange()).OfType<(double, double)>().ToList());
            charts = charts.Select(chart => ranges[chart.Unit] is { Count: > 0 } own
                ? chart with { Range = (own.Min(range => range.Lowest), own.Max(range => range.Highest)) } : chart).ToList();
        }

        HistoryCharts = charts;
        UpdateHistoryTable(charts);
        HistoryNote = topic.IsRouteTopic ? DescribeRouteHistory(topic, routeResults) : DescribeHistory(topic, snapshot, records, charts, place is not null && place.Id == source.HomeTownId);
        if (charts.Count == 0)
            HistoryNote = (topic.AllowsSeveralGoods && goods.Count == 0 ? L.T("Wähle mindestens eine Ware aus.") : L.T("Für diese Auswahl gibt es noch keine Werte.")) + " " + HistoryNote;
    }

    private static string DescribeRouteHistory(HistoryTopic topic, IReadOnlyList<RouteResult> results) => results.Count == 0
        ? L.T("Es gibt noch keinen Brief „Autohandel“. Er entsteht am Ende jedes Umlaufs einer Autoroute.")
        : L.F($"Aus {results.Count.ToString("N0", CultureInfo.CurrentCulture)} Briefen „Autohandel“ seit dem {GameTime.FormatDate(results[0].TimeRaw)}, die das Spiel aufbewahrt. ") + topic.Note;

    private static string DescribeHistory(HistoryTopic topic, GameSnapshot snapshot, IReadOnlyList<DailyRecord> records, IReadOnlyList<HistoryChart> charts, bool isHome)
    {
        var parts = new List<string>();
        if (topic.IsRecorded && !(isHome && topic.TownMetrics[0].HomeSeries is not null))
        {
            parts.Add(records.Count == 0
                ? L.T("Für diese Werte führt das Spiel keinen Verlauf. P3Tool zeichnet sie selbst auf, einen Stand je Spieltag, an dem es Daten liest.")
                : L.F($"Für diese Werte führt das Spiel keinen Verlauf. P3Tool zeichnet sie selbst auf, bisher {records.Count.ToString("N0", CultureInfo.CurrentCulture)} ")
                    + L.F($"{(records.Count == 1 ? L.T("Tag") : L.T("Tage"))} seit dem {GameTime.FormatDate(records[0].TimeRaw)}. Lückenlos wird es mit eingeschalteter Live-Aktualisierung."));
        }
        else
        {
            parts.Add(snapshot.Statistics is null
                ? L.T("Die Statistik des Spiels ist gerade nicht lesbar.")
                : L.T("Aus der Statistik des Spiels. Wochen, Monate und Jahre sind Durchschnitte, Einnahmen, Ausgaben und Schiffsankünfte sind Summen."));
        }
        if (charts.Any(chart => chart.Points.Any(point => point.IsMissing)))
            parts.Add(L.T("Gestrichelt: In dieser Zeit hat P3Tool nichts aufgezeichnet, etwa weil es geschlossen war."));
        if (topic.Note.Length > 0)
            parts.Add(topic.Note);
        if (!topic.IsMerchantTopic)
            parts.Add(charts.Any(chart => chart.Points.Any(point => point.IsLongPeriod))
                ? L.T("Ereignisse wie Belagerung oder Pest siehst du, wenn du auf die Grafik zeigst. Das Spiel merkt sich nur, dass es sie in dem Monat oder Jahr gab, nicht wie lange.")
                : L.T("Rot hinterlegt: Pest, Belagerung, Blockade, Boykott, Piratenangriff, Hungersnot oder Feuer in der Stadt."));
        return string.Join(" ", parts);
    }

    private void UpdateHistoryTable(IReadOnlyList<HistoryChart> charts)
    {
        HistoryChart? first = charts.FirstOrDefault();
        bool hasEvents = charts.Count == 1 && first!.Points.Any(point => point.Events.Count > 0);
        List<(HistoryChart Chart, HistorySeries Series)> columns = charts.SelectMany(chart => chart.Series.Select(series => (chart, series))).ToList();
        IEnumerable<string> headers = columns.Select(column =>
            charts.Count == 1 ? column.Series.Name : column.Chart.Series.Count == 1 ? column.Chart.Title : $"{column.Chart.Title}: {column.Series.Name}");
        HistoryColumns = (hasEvents ? headers.Append(L.T("Ereignisse")) : headers).ToList();
        HistoryRows = first is null ? Array.Empty<HistoryTableRow>() : Enumerable.Range(0, first.Points.Count).Reverse().Select(index =>
        {
            double?[] numbers = columns.Select(column => index < column.Series.Values.Count ? column.Series.Values[index] : null).ToArray();
            IEnumerable<string> texts = numbers.Select(value =>
                value is double number ? first.Format(number) : "—");
            string events = first.Points[index].EventText;
            return new HistoryTableRow(first.Points[index].Label, (hasEvents ? texts.Append(events) : texts).ToArray(), numbers, events);
        }).ToList();
    }
}

/// <summary>Zeile der Verlaufstabelle: angezeigte Texte und dieselben Werte als Zahlen für den Export.</summary>
public sealed record HistoryTableRow(string Period, string[] Values, double?[] Numbers, string Events);
