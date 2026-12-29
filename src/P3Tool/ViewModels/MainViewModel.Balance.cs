using System.Globalization;
using Diagnostic;
using P3Tool.Calculation;

namespace P3Tool.ViewModels;

/// <summary>Warenbilanz der ganzen Hanse und der Regionallager.</summary>
public sealed partial class MainViewModel
{
    private static readonly string WholeHanse = L.T("Ganze Hanse");

    private bool _isBalancePage;
    private IReadOnlyList<string> _balanceAreas = new[] { WholeHanse };
    private string _selectedBalanceArea = WholeHanse;
    private IReadOnlyList<HanseRow> _balanceMatrix = Array.Empty<HanseRow>();
    private IReadOnlyList<BalanceRow> _balanceRows = Array.Empty<BalanceRow>();
    private Dictionary<string, IReadOnlyList<GoodBalance>> _balances = new();

    public bool IsBalancePage { get => _isBalancePage; private set => SetField(ref _isBalancePage, value); }
    public IReadOnlyList<string> BalanceAreas { get => _balanceAreas; private set => SetField(ref _balanceAreas, value); }
    public IReadOnlyList<HanseRow> BalanceMatrix { get => _balanceMatrix; private set => SetField(ref _balanceMatrix, value); }
    public IReadOnlyList<BalanceRow> BalanceRows { get => _balanceRows; private set => SetField(ref _balanceRows, value); }
    public string OtherSeasonHeader => BalanceCalculator.IsWinter(_currentMonth) ? L.T("Bilanz Frühling–Herbst") : L.T("Bilanz im Winter");
    public string SelectedBalanceArea
    {
        get => _selectedBalanceArea;
        set
        {
            if (value is not null && SetField(ref _selectedBalanceArea, value))
                UpdateBalanceRows();
        }
    }

    private void UpdateBalance(IReadOnlyList<TownSnapshot> towns)
    {
        _balances = CalculateBalances(towns);
        BalanceAreas = _balances.Keys.ToList();
        if (!_balances.ContainsKey(_selectedBalanceArea))
            _selectedBalanceArea = WholeHanse;
        OnPropertyChanged(nameof(SelectedBalanceArea));
        OnPropertyChanged(nameof(OtherSeasonHeader));

        bool isWinter = BalanceCalculator.IsWinter(_currentMonth);
        BalanceMatrix = GameDefinitions.Goods.Take(20)
            .Select((good, index) =>
            {
                string[] ratings = _balances.Values.Select(area => area[index].GetRating(isWinter)).ToArray();
                string[] values = _balances.Values.Zip(ratings, (area, rating) => rating == L.T("kein Bedarf") || rating == L.T("ausgeglichen")
                    ? rating
                    : $"{area[index].GetYearBalance(isWinter).ToString("+#,0;-#,0;0", CultureInfo.CurrentCulture)} {good.Unit} · {rating}").ToArray();
                return new HanseRow(good.NameDe, values) { Marks = ratings.Select(RateBalance).ToArray() };
            })
            .ToList();
        UpdateBalanceRows();
        UpdateImports(towns);
    }

    private Dictionary<string, IReadOnlyList<GoodBalance>> CalculateBalances(IReadOnlyList<TownSnapshot> towns)
    {
        IReadOnlyDictionary<BusinessId, double> winterFactors =
            _consumptionTables?.WinterProductionFactors ?? new Dictionary<BusinessId, double>();
        IReadOnlyList<GoodBalance> Calculate(IEnumerable<TownSnapshot> area) => BalanceCalculator.Calculate(
            area.Select(town => (town, _world?.GetTown(town.ArrayIndex))), _currentMonth, winterFactors);

        var balances = new Dictionary<string, IReadOnlyList<GoodBalance>> { [WholeHanse] = Calculate(towns) };
        List<TownSupplySettings> hubs = TownSupplySettings.Where(settings => settings.IsHub).ToList();
        // Mit nur einem Lager gehört ihm die ganze Hanse; eine eigene Spalte wäre doppelt.
        foreach (TownSupplySettings hub in hubs.Count > 1 ? hubs : new List<TownSupplySettings>())
        {
            HashSet<TownId> members = TownSupplySettings
                .Where(settings => settings.TownId == hub.TownId || settings.AssignedHubId == (int)hub.TownId)
                .Select(settings => settings.TownId).ToHashSet();
            balances[L.F($"Region {hub.TownName}")] = Calculate(towns.Where(town => members.Contains(town.Id)));
        }

        return balances;
    }

    private void UpdateBalanceRows() =>
        BalanceRows = _balances.TryGetValue(_selectedBalanceArea, out IReadOnlyList<GoodBalance>? goods) ? CreateBalanceRows(goods) : Array.Empty<BalanceRow>();

    internal IEnumerable<(string Area, IReadOnlyList<BalanceRow> Goods)> GetAllBalances() =>
        _balances.Select(entry => (entry.Key, CreateBalanceRows(entry.Value)));

    private IReadOnlyList<BalanceRow> CreateBalanceRows(IReadOnlyList<GoodBalance> goods)
    {
        bool isWinter = BalanceCalculator.IsWinter(_currentMonth);
        return goods.Select(good => new BalanceRow(
            GameDefinitions.Goods[(int)good.Good].NameDe, GameDefinitions.Goods[(int)good.Good].Unit, good,
            good.GetYearBalance(isWinter), good.GetRating(isWinter), RateBalance(good.GetRating(isWinter)))).ToList();
    }

    private static CellMark RateBalance(string rating) => rating == L.T("Überschuss") ? CellMark.Good
        : rating == L.T("im Winter Mangel") ? CellMark.Warning
        : rating == L.T("Mangel") || rating == L.T("Mangel (nur Importe)") ? CellMark.Bad
        : CellMark.None;
}

public sealed record BalanceRow(string Name, string Unit, GoodBalance Good, double YearBalance, string Rating, CellMark Mark);
