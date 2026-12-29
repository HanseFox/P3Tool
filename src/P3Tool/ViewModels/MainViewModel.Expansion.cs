using System.ComponentModel;
using System.Globalization;
using Diagnostic;
using P3Tool.Calculation;

namespace P3Tool.ViewModels;

/// <summary>Konvoiplaner: Vollversorgung und neue Betriebe, je Region in einem eigenen Bereich.</summary>
public sealed partial class MainViewModel
{
    private const int DefaultCitizensPerTown = 45_000;

    private ExpansionGoal _expansionGoal;
    private int _citizensPerTown = DefaultCitizensPerTown;
    private BuildingStyle _buildingStyle;
    private IReadOnlyList<OrderRow> _orderRows = Array.Empty<OrderRow>();
    private string _wallSummary = string.Empty;
    private IReadOnlyList<CoverageRegion> _coverageRegions = Array.Empty<CoverageRegion>();
    private IReadOnlyList<ProposalRegion> _proposalRegions = Array.Empty<ProposalRegion>();
    private IReadOnlyList<GoalChoice>? _goalChoices;

    /// <summary>Frage nach dem Ziel des Spielers; ohne Antwort empfiehlt P3Tool keine Betriebe.</summary>
    public IReadOnlyList<GoalChoice> GoalChoices => _goalChoices ??= new GoalChoice[]
    {
        new(this, ExpansionGoal.OwnSupply, L.T("Nichts mehr vom Markt kaufen"),
            L.T("Deine eigenen Betriebe stellen allein her, was den Städten mit ihren heutigen Einwohnern fehlt. Was fremde Betriebe herstellen, bleibt in ihrer Stadt und wird nicht aufgekauft.")),
        new(this, ExpansionGoal.FullTowns, L.T("Voll ausgebaute Städte versorgen"),
            L.T("Jede Stadt hat so viele Einwohner, wie bei der unten gewählten Bauweise hineinpassen. Der Anteil der Reichen, Wohlhabenden und Armen bleibt in jeder Stadt wie heute.")),
        new(this, ExpansionGoal.MostCitizens, L.T("Möglichst viele Einwohner"),
            L.T("Jede Stadt hat so viele Einwohner, wie bei der unten gewählten Bauweise hineinpassen; fast alle sind arm, denn in Fachwerkhäuser passen die meisten Menschen. Zuerst kommen die Betriebe, die sie versorgen. Die übrigen Arbeitsplätze entstehen mit Waren, die sonst Reiche und Wohlhabende kaufen."))
    };

    public ExpansionGoal ExpansionGoal
    {
        get => _expansionGoal;
        set
        {
            if (!SetField(ref _expansionGoal, value))
                return;
            foreach (GoalChoice choice in GoalChoices)
                choice.Refresh();
            OnPropertyChanged(nameof(IsGoalMissing));
            OnPropertyChanged(nameof(NeedsTownSize));
            SaveAppSettings();
            RebuildSupplyRows();
        }
    }

    public bool IsGoalMissing => _expansionGoal == ExpansionGoal.None;
    public bool NeedsTownSize => _expansionGoal is ExpansionGoal.FullTowns or ExpansionGoal.MostCitizens;

    public IReadOnlyList<StyleChoice> StyleChoices { get; } = new StyleChoice[]
    {
        new(BuildingStyle.Organic, L.T("Organisch (Durchschnittswert für alle Städte)")),
        new(BuildingStyle.Blocks, L.T("In Sechserblöcken")),
        new(BuildingStyle.Seamless, L.T("Lückenlos"))
    };

    public BuildingStyle BuildingStyle
    {
        get => _buildingStyle;
        set
        {
            if (!SetField(ref _buildingStyle, value))
                return;
            OnPropertyChanged(nameof(IsOrganicStyle));
            SaveAppSettings();
            RebuildSupplyRows();
        }
    }

    public bool IsOrganicStyle => _buildingStyle == BuildingStyle.Organic;

    /// <summary>Empfohlene Reihenfolge der Neubauten.</summary>
    public IReadOnlyList<OrderRow> OrderRows { get => _orderRows; private set => SetField(ref _orderRows, value); }

    /// <summary>Laufende Mauerbauten mit Restdauer; leer, wenn nirgends gebaut wird.</summary>
    public string WallSummary { get => _wallSummary; private set => SetField(ref _wallSummary, value); }

    /// <summary>Einwohner einer voll ausgebauten Stadt bei organischer Bauweise.</summary>
    public int CitizensPerTown
    {
        get => _citizensPerTown;
        set
        {
            if (!SetField(ref _citizensPerTown, Math.Clamp(value, 1_000, 100_000)))
                return;
            SaveAppSettings();
            RebuildSupplyRows();
        }
    }

    public IReadOnlyList<CoverageRegion> CoverageRegions { get => _coverageRegions; private set => SetField(ref _coverageRegions, value); }
    public IReadOnlyList<ProposalRegion> ProposalRegions { get => _proposalRegions; private set { if (SetField(ref _proposalRegions, value)) OnPropertyChanged(nameof(HasProposals)); } }
    public bool HasProposals => _proposalRegions.Count > 0;

    private void UpdateExpansion(SupplyPlan plan)
    {
        List<CoverageRegion> coverage = _supplyRegions.Select(region => CreateCoverageRegion(region, plan)).ToList();
        if (!HasSameContent(coverage, _coverageRegions, region => region.GetContent()))
            CoverageRegions = coverage;
        List<ProposalRegion> proposals = IsGoalMissing
            ? new List<ProposalRegion>()
            : _supplyRegions.Select(region => CreateProposalRegion(region, plan)).ToList();
        if (!HasSameContent(proposals, _proposalRegions, region => region.GetContent()))
            ProposalRegions = proposals;
        List<OrderRow> order = plan.Order.Select(CreateOrderRow).ToList();
        if (!order.SequenceEqual(_orderRows))
            OrderRows = order;
        ProposalSummary = DescribePlan(plan);
        WallSummary = DescribeWalls();
    }

    private static OrderRow CreateOrderRow(BuildStep step, int index)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        string reason = step.Good is not GoodId good ? L.T("Arbeitsplätze")
            : L.F($"{GameDefinitions.Goods[(int)good].NameDe}: {Percent(step.CoverageBefore)} → {Percent(step.CoverageAfter)} des Bedarfs");
        return new OrderRow(
            index + 1, step.Town.NameDe, step.Region.Replace(L.T("Region "), string.Empty), GetBusinessNameDe(step.Business), step.Count, step.TownCount,
            step.Workers, reason, step.Customer is BusinessId customer ? $"{step.Customers} × {GetBusinessNameDe(customer)}" : string.Empty, step.TotalCount);

        string Percent(double value) => $"{Math.Min(999, Math.Floor(value)).ToString("N0", culture)}%";
    }

    private string DescribeWalls()
    {
        List<string> towns = _supplyRegions.SelectMany(region => region.Towns)
            .Select(entry => (Name: entry.Town.NameDe, Parts: entry.Details?.WallRings?.Sum(ring => ring.Open + ring.Building) ?? 0))
            .Where(entry => entry.Parts > 0).OrderBy(entry => entry.Name, StringComparer.CurrentCulture)
            .Select(entry => L.F($"{entry.Name} {entry.Parts} Teile (mindestens {Math.Ceiling((double)entry.Parts / BalanceCalculator.WallPartsPerWeek)} Wochen)")).ToList();
        if (towns.Count == 0)
            return string.Empty;
        return L.F($"Offener Mauerbau: {string.Join(", ", towns)}. So schnell geht es nur, wenn ständig genug Ziegel, Holz und Eisenwaren in der Stadt liegen. ")
            + (SupplyWalls ? L.T("Deine Konvois liefern die fehlenden Baustoffe mit.")
                : L.T("Deine Konvois liefern sie zurzeit nicht: Der Haken „Baustoffe für den Mauerbau mitliefern“ unter „Städte & Routen“ fehlt."));
    }

    /// <summary>Unveränderte Bereiche bleiben stehen; sonst baute das Fenster im Live-Modus ständig alle Tabellen neu auf.</summary>
    private static bool HasSameContent<T>(IReadOnlyList<T> first, IReadOnlyList<T> second, Func<T, string> content) =>
        first.Select(content).SequenceEqual(second.Select(content));

    private static string GetRegionTitle(SupplyRegion region) =>
        $"{region.Name} · {region.Towns.Count} {(region.Towns.Count == 1 ? L.T("Stadt") : L.T("Städte"))}";

    private CoverageRegion CreateCoverageRegion(SupplyRegion region, SupplyPlan plan)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        List<CoverageRow> rows = plan.Supplies.Where(entry => entry.Region == region.Name && (entry.Consumption >= 0.05 || entry.Production >= 0.05))
            .Select(entry =>
            {
                GoodInfo good = GameDefinitions.Goods[(int)entry.Good];
                double exchange = entry.ImportNow - entry.ExportNow;
                return new CoverageRow(
                    region.Name, good.NameDe, good.Unit, entry,
                    Math.Abs(exchange) < 0.05 ? "—" : exchange.ToString("+#,0.0;-#,0.0", culture),
                    IsGoalMissing ? "—" : $"{entry.CoverageAfter}%",
                    RateCoverage(entry.CoverageNow), IsGoalMissing ? CellMark.None : RateCoverage(entry.CoverageAfter),
                    entry.Towns.Select(town => town.Production < 0.05 ? "—"
                        : town.Production.ToString(town.Production < 100 ? "0.0" : "#,0", culture)
                            + (entry.Consumption < 0.5 ? string.Empty : $" · {(100 * town.Production / entry.Consumption).ToString("N0", culture)}%")).ToArray(),
                    entry.Towns.Select(town => entry.Consumption >= 0.5 && town.Production >= 0.2 * entry.Consumption ? CellMark.Good : CellMark.None).ToArray());
            }).ToList();
        return new CoverageRegion(GetRegionTitle(region), region.Towns.Select(entry => entry.Town.NameDe).ToArray(), rows);
    }

    private ProposalRegion CreateProposalRegion(SupplyRegion region, SupplyPlan plan)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        List<BusinessProposal> proposals = plan.Proposals.Where(entry => entry.Region == region.Name).ToList();
        List<TownJobs> jobs = region.Towns.Select(entry => plan.Jobs.First(job => job.Town == entry.Town)).ToList();
        List<ProposalRow> rows = proposals.GroupBy(entry => entry.Business).Select(group => new ProposalRow(
                GetBusinessNameDe(group.Key),
                group.Sum(entry => entry.Count).ToString("N0", culture),
                string.Join(", ", group.SelectMany(entry => entry.WeeklyOutput).GroupBy(output => output.Good)
                    .Select(output => $"{GameDefinitions.Goods[(int)output.Key].NameDe} {FormatAmount(output.Sum(entry => entry.Amount), output.Key)}")),
                jobs.Select(job => group.FirstOrDefault(entry => entry.Town == job.Town) is BusinessProposal proposal
                    ? $"+{proposal.Count.ToString("N0", culture)} → {(proposal.Existing + proposal.Count).ToString("N0", culture)}{(proposal.IsEfficient ? string.Empty : " *")}"
                    : "—").ToArray(),
                jobs.Select(job => group.Any(entry => entry.Town == job.Town) ? CellMark.Good : CellMark.None).ToArray()))
            .OrderBy(row => row.Name, StringComparer.CurrentCulture).ToList();

        void AddTotal(string name, Func<TownJobs, int> value) => rows.Add(new ProposalRow(
            name, jobs.Sum(value).ToString("N0", culture), string.Empty, jobs.Select(job => value(job).ToString("N0", culture)).ToArray(),
            new CellMark[jobs.Count]) { IsTotal = true });
        AddTotal(L.T("Neue Betriebe zusammen"), job => proposals.Where(entry => entry.Town == job.Town).Sum(entry => entry.Count));
        AddTotal(L.T("Arbeitsplätze heute"), job => job.Jobs);
        AddTotal(L.T("Arbeitsplätze danach"), job => job.JobsAfter);
        AddTotal(L.T("Einwohner heute"), job => job.Town.CitizensTotal);
        AddTotal(L.T("Einwohner danach, etwa"), job => job.CitizensAfter);
        if (NeedsTownSize)
        {
            AddTotal(L.T("Einwohner voll ausgebaut, geschätzt"), job => job.LargestSize ?? 0);
            AddTotal(L.T("Noch frei wählbare Arbeitsplätze"), job => job.FreePlaces ?? 0);
        }

        int count = proposals.Sum(entry => entry.Count);
        return new ProposalRegion(
            GetRegionTitle(region),
            count == 0 ? L.T("Hier ist kein neuer Betrieb nötig.")
                : L.F($"{count.ToString("N0", culture)} neue Betriebe mit {proposals.Sum(entry => entry.Workers).ToString("N0", culture)} Arbeitsplätzen"),
            region.Towns.Select(entry => entry.Town.NameDe).ToArray(), rows);
    }

    private string DescribePlan(SupplyPlan plan)
    {
        if (IsGoalMissing)
            return L.T("Wähle zuerst dein Ziel. Danach zeigt P3Tool je Region, welche Betriebe in welcher Stadt fehlen.");
        CultureInfo culture = CultureInfo.CurrentCulture;
        string count = plan.Proposals.Sum(entry => entry.Count).ToString("N0", culture);
        int[] sizes = plan.Jobs.Select(entry => entry.LargestSize ?? 0).ToArray();
        string size = sizes.Length == 0 || sizes.Min() == sizes.Max() ? L.F($"je {sizes.FirstOrDefault().ToString("N0", culture)}")
            : L.F($"{sizes.Min().ToString("N0", culture)} bis {sizes.Max().ToString("N0", culture)}");
        var parts = new List<string>
        {
            plan.Proposals.Count == 0 ? L.T("Für dieses Ziel sind keine neuen Betriebe nötig.") : _expansionGoal switch
            {
                ExpansionGoal.OwnSupply => L.F($"Damit du nichts mehr vom Markt kaufen musst, fehlen {count} Betriebe. Neue Arbeiter bringen neue Einwohner mit; dann steigt der Bedarf und die Zahl wächst mit."),
                ExpansionGoal.FullTowns => L.F($"Um alle Städte mit {size} Einwohnern zu versorgen, fehlen {count} Betriebe."),
                _ => L.F($"Für Städte mit {size} fast nur armen Einwohnern, zusammen {sizes.Sum().ToString("N0", culture)}, fehlen {count} Betriebe.")
            }
        };
        int free = plan.Jobs.Sum(entry => entry.FreeJobs);
        if (free > 0)
            parts.Add(L.F($"In den vorhandenen Betrieben sind {free.ToString("N0", culture)} Stellen unbesetzt; besetze zuerst diese."));
        int places = plan.Jobs.Sum(entry => entry.FreePlaces ?? 0);
        if (_expansionGoal == ExpansionGoal.FullTowns && places >= 30)
            parts.Add(L.F($"Damit die Städte wirklich so groß werden, sind darüber hinaus {places.ToString("N0", culture)} Arbeitsplätze nötig; welche Betriebe das sind, kannst du frei wählen."));
        if (plan.Unmet.Count > 0)
            parts.Add(L.F($"Für diese Waren ist in den passenden Städten kein Platz mehr, es fehlen je Woche: {FormatList(plan.Unmet)}."));
        if (plan.Imports.Count > 0)
            parts.Add(L.F($"In keiner Stadt herstellbar und nur durch Importe zu decken: {FormatList(plan.Imports)} je Woche."));
        return string.Join(" ", parts);

        static string FormatList(IEnumerable<(GoodId Good, double Amount)> goods) =>
            string.Join(", ", goods.Select(entry => $"{GameDefinitions.Goods[(int)entry.Good].NameDe} {FormatAmount(entry.Amount, entry.Good)}"));
    }
}

public sealed record StyleChoice(BuildingStyle Style, string Name);

/// <summary>Zeile der Ausbaureihenfolge.</summary>
/// <param name="Customer">Betriebe, die gleich danach folgen und die Ware verbrauchen.</param>
public sealed record OrderRow(
    int Step, string Town, string Region, string Business, int Count, int TownCount, int Workers, string Reason, string Customer, int TotalCount);

/// <summary>Auswahlknopf für ein Ziel. Er steht im Konvoiplaner und in den Einstellungen.</summary>
public sealed class GoalChoice : INotifyPropertyChanged
{
    private readonly MainViewModel _owner;
    private readonly ExpansionGoal _goal;

    public GoalChoice(MainViewModel owner, ExpansionGoal goal, string name, string description) =>
        (_owner, _goal, Name, Description) = (owner, goal, name, description);

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get; }
    public string Description { get; }

    public bool IsSelected
    {
        get => _owner.ExpansionGoal == _goal;
        set
        {
            if (value)
                _owner.ExpansionGoal = _goal;
        }
    }

    internal void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
}

/// <summary>Bereich einer Region unter „Vollversorgung“.</summary>
public sealed record CoverageRegion(string Title, IReadOnlyList<string> Towns, IReadOnlyList<CoverageRow> Rows)
{
    internal string GetContent() => string.Join('\n', Rows.Select(row => string.Join('|',
        row.Values.Prepend($"{row.Name} {row.Supply.Walls:0.0} {row.Supply.Consumption:0.0} {row.Supply.CoverageNow} {row.Exchange} {row.AfterText}")))
        .Prepend(Title + string.Join('|', Towns)));
}

/// <summary>Versorgung einer Region mit einer Ware; <c>Values</c> nennt je Stadt Herstellung und Anteil am Bedarf der Region.</summary>
public sealed record CoverageRow(
    string Region, string Name, string Unit, RegionSupply Supply, string Exchange, string AfterText, CellMark NowMark, CellMark AfterMark, string[] Values, CellMark[] Marks)
{
    public string Caption => $"{Name} ({Unit})";
}

/// <summary>Bereich einer Region unter „Neue Betriebe“.</summary>
public sealed record ProposalRegion(string Title, string Summary, IReadOnlyList<string> Towns, IReadOnlyList<ProposalRow> Rows)
{
    internal string GetContent() => string.Join('\n', Rows.Select(row => string.Join('|', row.Values.Prepend(row.Name + row.Count + row.Output)))
        .Prepend(Title + Summary + string.Join('|', Towns)));
}

/// <summary>Neubauten einer Betriebsart; <c>Values</c> nennt sie je Stadt.</summary>
public sealed record ProposalRow(string Name, string Count, string Output, string[] Values, CellMark[] Marks)
{
    public bool IsTotal { get; init; }
}
