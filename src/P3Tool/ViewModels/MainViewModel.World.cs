using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Media;
using Diagnostic;
using P3Tool.Calculation;
using P3Tool.Services;

namespace P3Tool.ViewModels;

/// <summary>Politik, Termine, Stadtdetails, Routen, Kneipen und Rechner.</summary>
public sealed partial class MainViewModel
{
    private static readonly string AllTowns = L.T("Alle Städte");

    private WorldInfo? _world;
    private int _highOccupancyPercent = 95;
    private IReadOnlyList<InfoRow> _overviewWorldRows = Array.Empty<InfoRow>();
    private IReadOnlyList<InfoRow> _overviewPlayerRows = Array.Empty<InfoRow>();
    private IReadOnlyList<EventRow> _eventRows = Array.Empty<EventRow>();
    private IReadOnlyList<ContractRow> _contractRows = Array.Empty<ContractRow>();
    private IReadOnlyList<OfficeCostRow> _officeCostRows = Array.Empty<OfficeCostRow>();
    private IReadOnlyList<InfoRow> _townPoliticsRows = Array.Empty<InfoRow>();
    private IReadOnlyList<InfoRow> _townBuildingRows = Array.Empty<InfoRow>();
    private IReadOnlyList<ShipyardRow> _shipyardRows = Array.Empty<ShipyardRow>();
    private IReadOnlyList<TavernRow> _townTavernRows = Array.Empty<TavernRow>();
    private string _shipyardText = string.Empty;
    private OccupancyInfo _richOccupancy = OccupancyInfo.Unknown;
    private OccupancyInfo _wealthyOccupancy = OccupancyInfo.Unknown;
    private OccupancyInfo _poorOccupancy = OccupancyInfo.Unknown;
    private IReadOnlyList<NoticeRow> _noticeRows = Array.Empty<NoticeRow>();
    private bool _isRoutesPage;
    private bool _isTavernsPage;
    private bool _isCalculatorsPage;
    private IReadOnlyList<RouteRow> _routeRows = Array.Empty<RouteRow>();
    private RouteRow? _selectedRoute;
    private IReadOnlyList<ConvoyRow> _convoyRows = Array.Empty<ConvoyRow>();
    private IReadOnlyList<TavernRow> _allTavernRows = Array.Empty<TavernRow>();
    private IReadOnlyList<TavernRow> _tavernRows = Array.Empty<TavernRow>();
    private string _tavernSearchText = string.Empty;
    private string _selectedTavernTown = AllTowns;
    private IReadOnlyList<string> _tavernTownChoices = new[] { AllTowns };

    public bool IsRoutesPage { get => _isRoutesPage; private set => SetField(ref _isRoutesPage, value); }
    public bool IsTavernsPage { get => _isTavernsPage; private set => SetField(ref _isTavernsPage, value); }
    public bool IsCalculatorsPage { get => _isCalculatorsPage; private set => SetField(ref _isCalculatorsPage, value); }

    // Übersicht
    public IReadOnlyList<InfoRow> OverviewWorldRows { get => _overviewWorldRows; private set => SetField(ref _overviewWorldRows, value); }
    public IReadOnlyList<InfoRow> OverviewPlayerRows { get => _overviewPlayerRows; private set => SetField(ref _overviewPlayerRows, value); }
    public IReadOnlyList<EventRow> EventRows { get => _eventRows; private set => SetField(ref _eventRows, value); }
    public IReadOnlyList<ContractRow> ContractRows
    {
        get => _contractRows;
        private set
        {
            if (SetField(ref _contractRows, value))
                OnPropertyChanged(nameof(ContractHint));
        }
    }

    public string ContractHint => ContractRows.Count == 0
        ? L.T("Keine Aufträge gefunden.")
        : L.T("Bei freien Aufträgen gilt die Frist für eine Annahme heute. Das Spiel nennt vor der Annahme nur die Region.");
    public IReadOnlyList<NoticeRow> NoticeRows { get => _noticeRows; private set => SetField(ref _noticeRows, value); }
    public IReadOnlyList<OfficeCostRow> OfficeCostRows { get => _officeCostRows; private set => SetField(ref _officeCostRows, value); }

    // Stadt-Übersicht
    public IReadOnlyList<InfoRow> TownPoliticsRows { get => _townPoliticsRows; private set => SetField(ref _townPoliticsRows, value); }
    public IReadOnlyList<InfoRow> TownBuildingRows { get => _townBuildingRows; private set => SetField(ref _townBuildingRows, value); }
    public IReadOnlyList<ShipyardRow> ShipyardRows { get => _shipyardRows; private set => SetField(ref _shipyardRows, value); }
    public string ShipyardText { get => _shipyardText; private set => SetField(ref _shipyardText, value); }
    public IReadOnlyList<TavernRow> TownTavernRows { get => _townTavernRows; private set => SetField(ref _townTavernRows, value); }
    public OccupancyInfo RichOccupancy { get => _richOccupancy; private set => SetField(ref _richOccupancy, value); }
    public OccupancyInfo WealthyOccupancy { get => _wealthyOccupancy; private set => SetField(ref _wealthyOccupancy, value); }
    public OccupancyInfo PoorOccupancy { get => _poorOccupancy; private set => SetField(ref _poorOccupancy, value); }

    /// <summary>Ab dieser Belegung gelten die Wohnungen einer Stadt als stark ausgelastet.</summary>
    public int HighOccupancyPercent
    {
        get => _highOccupancyPercent;
        set
        {
            if (!SetField(ref _highOccupancyPercent, Math.Clamp(value, 1, 200)))
                return;
            SaveAppSettings();
            RebuildSelectedTownDetails();
            HanseRows = BuildHanseRows(_currentTowns, _selectedComparisonMetric);
            if (_latestSnapshot is not null)
                UpdateTasks(_latestSnapshot);
        }
    }

    // Routen & Konvois
    public IReadOnlyList<RouteRow> RouteRows { get => _routeRows; private set => SetField(ref _routeRows, value); }
    public IReadOnlyList<ConvoyRow> ConvoyRows { get => _convoyRows; private set => SetField(ref _convoyRows, value); }
    public RouteRow? SelectedRoute
    {
        get => _selectedRoute;
        set
        {
            if (!SetField(ref _selectedRoute, value))
                return;
            OnPropertyChanged(nameof(SelectedRouteTitle));
            UpdateRouteCharts();
        }
    }
    public string SelectedRouteTitle => SelectedRoute is RouteRow row
        ? L.F($"Halte von „{row.ShipName}“")
        : L.T("Wähle links eine Autoroute.");

    // Kneipen-Suche
    public IReadOnlyList<TavernRow> TavernRows { get => _tavernRows; private set => SetField(ref _tavernRows, value); }
    public IReadOnlyList<string> TavernTownChoices { get => _tavernTownChoices; private set => SetField(ref _tavernTownChoices, value); }
    public string TavernSearchText
    {
        get => _tavernSearchText;
        set
        {
            if (SetField(ref _tavernSearchText, value ?? string.Empty))
                ApplyTavernFilter();
        }
    }
    public string SelectedTavernTown
    {
        get => _selectedTavernTown;
        set
        {
            if (value is not null && SetField(ref _selectedTavernTown, value))
                ApplyTavernFilter();
        }
    }
    public string TavernSummaryText => _allTavernRows.Count == 0
        ? L.T("Noch keine Spieldaten geladen.")
        : L.F($"{TavernRows.Count} von {_allTavernRows.Count} Einträgen");

    internal IReadOnlyList<TavernRow> AllTavernRows => _allTavernRows;
    internal WorldInfo? World => _world;

    private void UpdateTaverns(IReadOnlyList<TownSnapshot> towns)
    {
        _allTavernRows = _world is null
            ? Array.Empty<TavernRow>()
            : towns
                .OrderBy(town => town.NameDe, StringComparer.CurrentCulture)
                .SelectMany(town => BuildTavernRows(town.NameDe, _world.GetTown(town.ArrayIndex)))
                .ToList();
        TavernTownChoices = new[] { AllTowns }
            .Concat(towns.Select(town => town.NameDe).OrderBy(name => name, StringComparer.CurrentCulture))
            .ToList();
        if (!TavernTownChoices.Contains(_selectedTavernTown))
            _selectedTavernTown = AllTowns;
        OnPropertyChanged(nameof(SelectedTavernTown));
        ApplyTavernFilter();
    }

    /// <summary>Politik, Termine und Spielerangaben der Übersicht.</summary>
    private void UpdateWorldOverview(GameSnapshot snapshot, MerchantRowViewModel? player)
    {
        if (_world is not WorldInfo world)
        {
            OverviewWorldRows = new[] { new InfoRow(L.T("Politik und Termine"), L.T("nicht lesbar")) };
            AldermanRows = Array.Empty<AldermanRow>();
            AldermanText = L.T("nicht lesbar");
            OverviewPlayerRows = Array.Empty<InfoRow>();
            NoticeRows = Array.Empty<NoticeRow>();
            OfficeCostRows = Array.Empty<OfficeCostRow>();
            return;
        }

        CultureInfo culture = CultureInfo.CurrentCulture;
        TownSnapshot? home = player is null ? null : snapshot.Towns.FirstOrDefault(town => town.NameDe == player.Hometown);
        TownDetails? homeDetails = home is null ? null : world.GetTown(home.ArrayIndex);

        OverviewWorldRows = new[]
        {
            new InfoRow(L.T("Eldermann (Hansevorsitzender)"), world.AldermanName is string alderman
                ? L.F($"{alderman} aus {world.AldermanTown}{(world.AldermanIsPlayer ? L.T(" (du)") : string.Empty)}")
                : L.T("nicht lesbar")),
            new InfoRow(L.T("Nächste Eldermannwahl"), FormatFutureDate(world.AldermanElectionRaw)),
            new InfoRow(L.T("Nächste Wahl in der Heimatstadt"), homeDetails is null
                ? "—"
                : L.F($"{FormatFutureDate(homeDetails.MayorElectionRaw)} in {home!.NameDe}"))
        };

        UpdateAldermanElection(world);
        UpdateContracts(world);
        NoticeRows = (world.Notices ?? Array.Empty<TownNotice>())
            .Select(notice => new NoticeRow(
                notice.Town,
                notice.IsBonus ? L.T("Lieferprämie") : L.T("Preisgarantie"),
                GameDefinitions.Goods[(int)notice.Good].NameDe,
                $"{notice.Amount} {GameDefinitions.Goods[(int)notice.Good].Unit}",
                notice.UnitPrice,
                notice.TotalPrice,
                FormatFutureDate(notice.DeadlineRaw)))
            .ToList();
        OfficeCostRows = (world.PlayerOffices ?? Array.Empty<OfficeCosts>())
            .Select(office => new OfficeCostRow(
                office.Town, office.Level?.ToString(culture) ?? L.T("kein Verwalter"), office.ManagerLastWeek, office.ManagerDailyCost,
                office.Guards, office.GuardsDailyCost, office.RentedLoads))
            .ToList();

        if (player is null)
        {
            OverviewPlayerRows = Array.Empty<InfoRow>();
            return;
        }

        string OfficeTowns(bool isTownLord)
        {
            List<string> names = snapshot.Towns
                .Where(town => world.GetTown(town.ArrayIndex) is { MayorIsPlayer: true } details && details.IsTownLord == isTownLord)
                .Select(town => town.NameDe)
                .ToList();
            return names.Count == 0 ? L.T("keiner Stadt") : string.Join(", ", names);
        }

        List<ContractRow> ownContracts = ContractRows.Where(contract => contract.IsPlayer).ToList();
        var rows = new List<InfoRow>
        {
            new(L.T("Bürgermeister von"), OfficeTowns(false)),
            new(L.T("Stadtherr von"), OfficeTowns(true)),
            new(L.T("Eldermann"), world.AldermanName is null ? L.T("nicht lesbar") : world.AldermanIsPlayer ? L.T("ja") : L.T("nein")),
            new(L.T("Angenommener Hanseauftrag"), world.Contracts is null
                ? L.T("nicht lesbar")
                : ownContracts.Count == 0
                    ? L.T("keiner")
                    : string.Join(" · ", ownContracts.Select(contract => L.F($"{contract.Text} (Frist: {contract.Deadline})"))))
        };

        if (world.PlayerStanding is MerchantStanding standing)
        {
            rows.Add(new InfoRow(L.T("Firmenwert"), standing.CompanyValue.ToString("N0", culture)));
            if (home is not null)
                rows.Add(new InfoRow(L.F($"Rang und Ansehen in {home.NameDe}"), FormatStanding(standing, home.ArrayIndex)));
            rows.Add(new InfoRow(L.T("Ruf bei Matrosen"), FormatSailorReputation(standing)));
            rows.AddRange(BuildFameRows(standing, snapshot.Towns));
        }

        List<string>? managedTowns = world.PlayerOffices?.Where(office => office.Level is not null).Select(office => office.Town).ToList();
        rows.Add(new InfoRow(L.T("Kontorverwalter"), managedTowns is null
            ? L.T("nicht lesbar")
            : managedTowns.Count == 0 ? L.T("keine") : $"{managedTowns.Count}: {string.Join(", ", managedTowns)}"));
        if (world.PlayerOffices is not null)
        {
            rows.Add(new InfoRow(L.T("Wachen (Kosten je Tag)"),
                $"{world.PlayerOffices.Sum(office => office.Guards)} ({world.PlayerOffices.Sum(office => office.GuardsDailyCost).ToString("N0", culture)})"));
            rows.Add(new InfoRow(L.T("Gemieteter Lagerraum"),
                L.F($"{world.PlayerOffices.Sum(office => office.RentedLoads).ToString("N0", culture)} Last (1 Goldstück je Last und Tag)")));
        }
        OverviewPlayerRows = rows;
    }

    private string FormatFutureDate(uint? time) => time is uint value
        ? $"{GameTime.FormatDate(value)} ({FormatDaysUntil(value)})"
        : _world?.Events is null ? L.T("nicht lesbar") : L.T("nicht angesetzt");

    private string FormatDaysUntil(uint time)
    {
        long days = (time / (long)GameTime.UnitsPerDay) - ((_world?.CurrentTimeRaw ?? 0) / (long)GameTime.UnitsPerDay);
        return days switch { <= 0 => L.T("heute"), 1 => L.T("morgen"), _ => L.F($"in {days} Tagen") };
    }

    private static string FormatStanding(MerchantStanding standing, int town)
    {
        string next = MerchantRank.DescribeNext(standing.Rank[town], standing.Reputation[town], standing.CompanyValue);
        return L.F($"{MerchantRank.GetName(standing.Rank[town])}, Ansehen {FormatReputation(standing.Reputation[town])}")
            + (next.Length == 0 ? string.Empty : $" · {next}");
    }

    private static string FormatReputation(float value) => value.ToString("0.0", CultureInfo.CurrentCulture);

    private const int HungerWarning = 40;

    /// <summary>Betrag zum Freikaufen am Stadttor; leer, wenn nicht mehr verhandelt werden kann.</summary>
    internal static string FormatRansom(SiegeInfo siege, TownSnapshot town)
    {
        if (siege.HasFallen || siege.IsRetreating)
            return string.Empty;
        if (siege.RansomOffers == 0)
            return L.T("nicht mehr möglich, der Landesfürst verhandelt nicht mehr");

        CultureInfo culture = CultureInfo.CurrentCulture;
        int ransom = PrinceCalculator.GetRansom(town.CitizensTotal, town.ArrayIndex, siege.MarchSteps);
        return L.F($"mindestens {ransom.ToString("N0", culture)} aus der Stadtkasse")
            + (town.Treasury < ransom ? L.T(" (reicht derzeit nicht)") : string.Empty)
            + (siege.RansomOffers == 1
                ? L.T(" · nur noch ein Angebot möglich")
                : L.F($" · unter {((ransom + 1) / 2).ToString("N0", culture)} bricht der Landesfürst die Verhandlung sofort ab"));
    }

    internal static string FormatHunger(TownDetails details) => details.HasFamine
        ? L.F($"Zähler {details.HungerCounter}; die Hungersnot endet unter {TownDetails.FamineEnd}")
        : L.F($"Zähler {details.HungerCounter}; über {TownDetails.FamineStart} beginnt eine Hungersnot");

    private static string FormatBeggars(TownDetails details)
    {
        // Den Zuzug überspringt das Spiel, solange die Stadt belagert wird (Spielcode 0x0051BCD6).
        if (details.IsBesieged)
            return L.T("kein Zuzug während der Belagerung");
        double change = details.BeggarChanges.DefaultIfEmpty(0).Average();
        return change == 0 ? L.T("weder Zu- noch Wegzug") : L.F($"{(change > 0 ? L.T("Zuzug") : L.T("Wegzug"))} im Schnitt {Math.Abs(change).ToString("0.#", CultureInfo.CurrentCulture)} je Tag");
    }

    internal static string FormatImports(TownDetails details) => string.Join(", ", details.Imports.Select(import =>
    {
        GoodInfo good = GameDefinitions.Goods[(int)import.Good];
        return $"{(import.RawPerDay / (double)good.ScalingFactor).ToString("0.#", CultureInfo.CurrentCulture)} {good.Unit} {good.NameDe}"
            + (import.IsThrottled ? L.T(" (gedrosselt, der Markt ist voll)") : string.Empty);
    }));

    private static IEnumerable<InfoRow> BuildFameRows(MerchantStanding standing, IReadOnlyList<TownSnapshot> towns)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        yield return new InfoRow(L.T("Erfüllte Hanseaufträge"), standing.AldermanTasks
            + (standing.AldermanTasks < MerchantStanding.AldermanTasksForCandidacy
                ? L.F($" · ab {MerchantStanding.AldermanTasksForCandidacy} kannst du Eldermann werden")
                : L.T(" · genug für die Eldermannwahl")));
        yield return new InfoRow(L.T("Zuverlässigkeit"), L.F($"{(standing.Reliability * 100.0 / MerchantStanding.HighestReliability).ToString("0", culture)}% (dein Ansehen bei der Hanse)"));
        yield return new InfoRow(L.T("Ruhm"), L.F($"als Entdecker {standing.ExplorerFame.ToString("0.0", culture)} von {MerchantStanding.HighestExplorerFame:0}, ")
            + L.F($"im Kampf {standing.BattleFame.ToString("0.0", culture)}, Zwielichtigkeit {standing.Shadiness} von 250"));
        string banned = string.Join(", ", towns.Where(town => town.ArrayIndex < 32 && (standing.BannedTowns >> town.ArrayIndex & 1) != 0).Select(town => town.NameDe));
        if (banned.Length > 0)
            yield return new InfoRow(L.T("Verbotene Städte"), banned, true);
    }

    private static string FormatSailorReputation(MerchantStanding standing) =>
        L.F($"{standing.SailorReputation} von 20 (zeigt das Spiel nicht an)")
        + (standing.SailorReputation < 4 ? L.T(" · unter 4 melden sich keine neuen Matrosen; fällt auf 0, wenn du einen Kapitän entlässt") : string.Empty);

    /// <summary>Reiter der Stadt-Übersicht; ohne Stadt oder Weltdaten bleiben sie leer.</summary>
    private void UpdateTownDetails(TownSnapshot? town)
    {
        TownDetails? details = town is null ? null : _world?.GetTown(town.ArrayIndex);
        UpdateTownPolitics(town, details);
        if (town is null || details is null)
        {
            TownPoliticsRows = town is null ? Array.Empty<InfoRow>() : new[] { new InfoRow(L.T("Politik"), L.T("nicht lesbar")) };
            TownBuildingRows = Array.Empty<InfoRow>();
            ShipyardRows = Array.Empty<ShipyardRow>();
            ShipyardText = string.Empty;
            TownTavernRows = Array.Empty<TavernRow>();
            RichOccupancy = WealthyOccupancy = PoorOccupancy = OccupancyInfo.Unknown;
            return;
        }

        CultureInfo culture = CultureInfo.CurrentCulture;
        RichOccupancy = GetOccupancyInfo(town, details, 0);
        WealthyOccupancy = GetOccupancyInfo(town, details, 1);
        PoorOccupancy = GetOccupancyInfo(town, details, 2);

        var politics = new List<InfoRow>
        {
            new(L.T("Lage"), details.Conditions.Count == 0 ? L.T("ruhig") : string.Join(", ", details.Conditions), details.Conditions.Count > 0),
            new(details.IsTownLord ? L.T("Stadtherr") : L.T("Bürgermeister"), FormatMayor(details)),
            new(L.T("Nächste Wahl"), FormatElection(details)),
            new(L.T("Auslieger"), FormatOutrigger(details)),
            new(L.T("Fest"), FormatCelebration(town, details)),
            new(L.T("Bettler"), FormatBeggars(details)),
            new(L.T("Steuern"), L.F($"Kopfsteuer {details.HeadTaxPercent}%")
                + (details.LastExtraTax > 0 ? L.F($", letzte Sondersteuer {details.LastExtraTax.ToString("N0", culture)}") : string.Empty))
        };
        if (_world!.PlayerStanding is MerchantStanding standing)
            politics.Add(new InfoRow(L.T("Dein Rang"), FormatStanding(standing, town.ArrayIndex)));
        if (details.HungerCounter > 0)
            politics.Insert(1, new InfoRow(L.T("Hunger"), FormatHunger(details), details.HungerCounter >= HungerWarning));
        if (details.Imports.Count > 0)
            politics.Add(new InfoRow(L.T("Tägliche Importe"), FormatImports(details)));
        if (_world.SpiceDelivery is SpiceDelivery spices && spices.TownIndex == town.ArrayIndex && spices.RawAmount > 0)
            politics.Add(new InfoRow(L.T("Nächste Gewürzlieferung"), L.F($"{spices.Barrels.ToString("N0", culture)} Fass am {FormatFutureDate(spices.TimeRaw)}")));
        TownPoliticsRows = politics;

        int wells = details.GetBuildingCount(BuildingType.Well);
        int streetPercent = details.StreetsTotal > 0 ? details.StreetsBuilt * 100 / details.StreetsTotal : 0;
        string Count(BuildingType type) => details.BuildingCounts is null
            ? L.T("nicht lesbar")
            : details.GetBuildingCount(type).ToString("N0", culture);
        var buildingRows = new List<InfoRow>
        {
            new InfoRow(L.T("Straßen"), details.StreetsTotal > 0
                ? L.F($"{streetPercent}% ({details.StreetsBuilt.ToString("N0", culture)} von {details.StreetsTotal.ToString("N0", culture)})")
                : "—"),
            new InfoRow(L.T("Brunnen"), details.BuildingCounts is null
                ? L.T("nicht lesbar")
                : L.F($"{wells} (reichen für {(wells * 500).ToString("N0", culture)} Einwohner)"),
                details.BuildingCounts is not null && wells * 500 < town.CitizensTotal),
            new InfoRow(L.T("Spitäler"), Count(BuildingType.Hospital)),
            new InfoRow(L.T("Schule"), Count(BuildingType.School)),
            new InfoRow(L.T("Kirche"), FormatChurch(details)),
            new InfoRow(L.T("Kapellen"), Count(BuildingType.Chapel)),
            new InfoRow(L.T("Münze"), Count(BuildingType.Mint)),
            new InfoRow(L.T("Stadtmauer"), FormatWall(details)),
            new InfoRow(L.T("Hafenverteidigung"), FormatSites(details, details.PortGuns, details.PortGunSites, L.T("Geschützen"))),
            new InfoRow(L.T("Torverteidigung"), FormatSites(details, details.GateGuns, details.GateGunSites, L.T("Geschützen"))),
            new InfoRow(L.T("Pechnasen"), FormatSites(details, details.PitchShoots, details.PitchShootSites, L.T("Pechnasen"))),
            new InfoRow(L.T("Gebäude im Bau"), details.BuildingCounts is null ? L.T("nicht lesbar") : details.BuildingsUnderConstruction.ToString(culture))
        };
        if (FormatWallContribution(details) is string contribution)
            buildingRows.Insert(8, new InfoRow(L.T("Dein Beitrag zur nächsten Stadtmauer"), contribution));
        if (FormatOverlandOffice(town, details) is string overland)
            buildingRows.Insert(7, new InfoRow(L.T("Überlandhandel"), overland));
        // Nur in gegründeten Städten muss man diese Gebäude selbst errichten; sonst stehen sie immer schon.
        if (details.IsTownLord && details.BuildingCounts is not null)
        {
            foreach ((string name, BuildingType type) in new[]
            {
                (L.T("Badhaus"), BuildingType.PublicBath), (L.T("Gildenhaus"), BuildingType.GuildHall), (L.T("Denkmal"), BuildingType.Monument)
            })
                buildingRows.Add(new InfoRow(name, details.GetBuildingCount(type) > 0 ? L.T("vorhanden") : L.T("fehlt")));
        }
        TownBuildingRows = buildingRows;

        UpdateShipyard(town, details.Shipyard);
        TownTavernRows = BuildTavernRows(town.NameDe, details).ToList();
    }

    private void UpdateShipyard(TownSnapshot town, ShipyardInfo? shipyard)
    {
        if (shipyard is null)
        {
            ShipyardRows = Array.Empty<ShipyardRow>();
            ShipyardText = L.T("In dieser Stadt steht keine Werft, die Schiffe baut.");
            return;
        }

        CultureInfo culture = CultureInfo.CurrentCulture;
        ShipyardText = L.F($"{shipyard.Employees} Beschäftigte · Aufschlag für Auslastung: {shipyard.UtilizationMarkup.ToString("N0", culture)}")
            + (shipyard.IsRiverTown ? L.T(" · Flussstadt: nur Schniggen und Kraier") : string.Empty);
        ShipyardRows = Enumerable.Range(0, ShipbuildingCalculator.TypeNames.Length)
            .Select(type =>
            {
                string name = ShipbuildingCalculator.TypeNames[type];
                if (!ShipbuildingCalculator.CanBuild(shipyard, type))
                    return new ShipyardRow(name, L.T("nicht baubar"), string.Empty, string.Empty);

                (int withoutMaterial, int total, bool isComplete) = ShipbuildingCalculator.GetPrice(town, shipyard, type);
                string materials = string.Join(", ", ShipbuildingCalculator.GetMaterials(shipyard, type).Select(entry =>
                    $"{entry.Amount} {GameDefinitions.Goods[(int)entry.Good].Unit} {GameDefinitions.Goods[(int)entry.Good].NameDe}"));
                return new ShipyardRow(
                    name,
                    shipyard.Levels[type]!.Value.ToString(culture),
                    isComplete
                        ? L.F($"etwa {total.ToString("N0", culture)}")
                        : L.F($"{withoutMaterial.ToString("N0", culture)} + Material (fehlt in der Stadt)"),
                    materials);
            })
            .ToList();
    }

    private OccupancyInfo GetOccupancyInfo(TownSnapshot town, TownDetails details, int group) =>
        details.GetOccupancy(town, group) is int percent
            ? new OccupancyInfo(L.F($"Wohnungen zu {percent}% belegt"), percent >= HighOccupancyPercent)
            : OccupancyInfo.Unknown;

    internal static string FormatMayor(TownDetails details) => details.MayorName is string mayor
        ? mayor + (details.MayorIsPlayer ? L.T(" (du)") : string.Empty)
        : L.T("nicht lesbar");

    // Kontor- und Faktoreistädte haben einen Bürgermeister, wählen ihn aber nicht.
    internal string FormatElection(TownDetails details) =>
        details.MayorElectionRaw is null && _world?.Events is not null ? L.T("keine") : FormatFutureDate(details.MayorElectionRaw);

    internal static string FormatOutrigger(TownDetails details) => details.OutriggerName is string ship
        ? ship + (details.OutriggerOwner is string owner ? L.F($" (gestellt von {owner})") : string.Empty)
            + (details.OutriggerPay > 0 ? L.F($", {details.OutriggerPay.ToString("N0", CultureInfo.CurrentCulture)} Goldstücke je Woche") : string.Empty)
        : L.T("keiner");

    private static IEnumerable<TavernRow> BuildTavernRows(string townName, TownDetails? details) =>
        (details?.TavernGuests ?? Array.Empty<TavernGuest>())
            .Select(guest => new TavernRow(townName, guest.Kind, guest.Name ?? string.Empty, guest.Detail));

    private static readonly (string Kind, Brush Brush)[] GuestColors =
    {
        (L.T("Kapitän"), CreateBrush(0xBF, 0xD8, 0xFA)), (L.T("Pirat"), CreateBrush(0xF7, 0xBC, 0xB4)), (L.T("Auftrag"), CreateBrush(0xFC, 0xE8, 0x9C)),
        (L.T("Händler"), CreateBrush(0xC6, 0xEB, 0xB0)), (L.T("Matrosen"), CreateBrush(0xAD, 0xE8, 0xE0)), (L.T("Informant"), CreateBrush(0xDD, 0xCB, 0xF6)),
        (L.T("Reisender"), CreateBrush(0xFA, 0xD3, 0xEC)), (L.T("Waffenhändler"), CreateBrush(0xD6, 0xD6, 0xD6)), (L.T("Einbrecher"), CreateBrush(0xE6, 0xC9, 0xA4))
    };

    private static Brush CreateBrush(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    private IReadOnlyList<FilterOption>? _tavernMarks;
    private HashSet<string> _shownGuests = GuestColors.Select(entry => entry.Kind).ToHashSet();

    /// <summary>Gastarten, die in der Kneipen-Suche angezeigt werden, mit ihrer festen Farbe.</summary>
    public IReadOnlyList<FilterOption> TavernMarks => _tavernMarks ??= GuestColors
        .Select(entry => new FilterOption(entry.Kind, _shownGuests.Contains(entry.Kind), OnTavernMarksChanged, entry.Brush)).ToList();

    private void OnTavernMarksChanged()
    {
        _shownGuests = TavernMarks.Where(option => option.IsSelected).Select(option => option.Name).ToHashSet();
        ApplyTavernFilter();
        SaveAppSettings();
    }

    private void ApplyTavernFilter()
    {
        string search = TavernSearchText.Trim();
        bool colored = TavernFilter.UseColors(_shownGuests);
        TavernRows = _allTavernRows
            .Where(row => _selectedTavernTown == AllTowns || row.Town == _selectedTavernTown)
            .Where(row => TavernFilter.IsShown(_shownGuests, row.Kind))
            .Where(row => search.Length == 0
                || new[] { row.Town, row.Kind, row.Name, row.Detail }
                    .Any(text => text.Contains(search, StringComparison.CurrentCultureIgnoreCase)))
            .Select(row => row with { MarkBrush = colored ? GuestColors.FirstOrDefault(entry => entry.Kind == row.Kind).Brush : null })
            .ToList();
        OnPropertyChanged(nameof(TavernSummaryText));
    }

    private void UpdateRoutes(GameSnapshot snapshot)
    {
        ushort? selected = SelectedRoute?.ShipIndex;
        Dictionary<ushort, ShipInfo> ships = (snapshot.Ships ?? Array.Empty<ShipInfo>()).ToDictionary(ship => ship.Index);
        ILookup<string, RouteResult> results = (_world?.RouteResults ?? Array.Empty<RouteResult>()).ToLookup(result => result.ShipName);
        RouteRows = (_world?.Routes ?? Array.Empty<TradeRoute>())
            .Select(route =>
            {
                ships.TryGetValue(route.ShipIndex, out ShipInfo? ship);
                return new RouteRow(
                    route.ShipIndex,
                    route.ShipName.Trim(),
                    ship?.MerchantName ?? string.Empty,
                    ship?.ConvoyId,
                    route.StatusText,
                    route.TownsText,
                    route.RepairTowns.Length == 0 ? L.T("keine") : route.RepairTowns,
                    route.Stops,
                    route.Profit)
                {
                    LastProfit = results[route.ShipName.Trim()].LastOrDefault()?.Profit,
                    YearProfit = SumYear(results[route.ShipName.Trim()])
                };
            })
            .OrderBy(row => row.ShipName, StringComparer.CurrentCulture)
            .ToList();
        SelectedRoute = RouteRows.FirstOrDefault(row => row.ShipIndex == selected) ?? RouteRows.FirstOrDefault();

        long? SumYear(IEnumerable<RouteResult> own)
        {
            uint first = snapshot.GameTimeRaw - Math.Min(snapshot.GameTimeRaw, 365 * GameTime.UnitsPerDay);
            List<RouteResult> recent = own.Where(result => result.TimeRaw >= first).ToList();
            return recent.Count == 0 ? null : recent.Sum(result => (long)result.Profit);
        }

        ConvoyRows = (_world?.Convoys ?? Array.Empty<ConvoyInfo>())
            .Select(convoy => (Convoy: convoy, Ships: convoy.ShipIndices
                .Where(ships.ContainsKey).Select(index => ships[index]).ToList()))
            .Where(entry => entry.Ships.Count > 0)
            .Select(entry =>
            {
                ShipInfo lead = entry.Ships.FirstOrDefault(ship => ship.Captain is not null) ?? entry.Ships[0];
                TradeRoute? route = entry.Ships[0].Route;
                return new ConvoyRow(
                    entry.Convoy.Id,
                    lead.MerchantName ?? string.Empty,
                    entry.Ships.Count,
                    string.Join(", ", entry.Ships.Select(ship => ship.Name)),
                    lead.StatusText,
                    lead.DestinationTown,
                    entry.Convoy.ExpeditionReturnRaw is uint back ? L.F($"zurück {FormatFutureDate(back)}") : lead.ArrivalText,
                    entry.Ships.Sum(ship => ship.CapacityBarrels),
                    entry.Ships.Sum(ship => ship.LoadedBarrels),
                    route is null ? L.T("keine") : $"{route.StatusText}: {route.TownsText}");
            })
            .ToList();
    }

    // Rechner -----------------------------------------------------------------------------

    private IReadOnlyList<string> _calculatorTowns = Array.Empty<string>();
    private string? _tradeTown;
    private string _tradeGood = GameDefinitions.Goods[0].NameDe;
    private int _tradeAmount = 10;
    private int _loanRank;
    private int _loanRepayment = 10_000;
    private int _bribeRank = 4;
    private bool _isBribed;
    private string? _celebrationTown;

    public IReadOnlyList<string> CalculatorTowns { get => _calculatorTowns; private set => SetField(ref _calculatorTowns, value); }
    public IReadOnlyList<string> CalculatorGoods { get; } = GameDefinitions.Goods.Take(20).Select(good => good.NameDe).ToList();
    public IReadOnlyList<string> LoanRanks { get; } = MerchantRank.Names.Take(LoanCalculator.SafeRepayments.Length).ToList();
    public IReadOnlyList<string> BribeRanks { get; } = MerchantRank.Names;

    public string? TradeTown { get => _tradeTown; set { if (value is not null && SetField(ref _tradeTown, value)) OnPropertyChanged(nameof(TradeResultRows)); } }
    public string TradeGood { get => _tradeGood; set { if (value is not null && SetField(ref _tradeGood, value)) OnPropertyChanged(nameof(TradeResultRows)); } }
    public int TradeAmount { get => _tradeAmount; set { if (SetField(ref _tradeAmount, Math.Clamp(value, 1, 100_000))) OnPropertyChanged(nameof(TradeResultRows)); } }
    public int LoanRank { get => _loanRank; set { if (value >= 0 && SetField(ref _loanRank, value)) OnPropertyChanged(nameof(LoanResultRows)); } }
    public int LoanRepayment { get => _loanRepayment; set { if (SetField(ref _loanRepayment, Math.Clamp(value, 0, 1_000_000))) OnPropertyChanged(nameof(LoanResultRows)); } }
    public int BribeRank { get => _bribeRank; set { if (value >= 0 && SetField(ref _bribeRank, value)) OnPropertyChanged(nameof(BribeResultRows)); } }
    public bool IsBribed { get => _isBribed; set { if (SetField(ref _isBribed, value)) OnPropertyChanged(nameof(BribeResultRows)); } }
    public string? CelebrationTown { get => _celebrationTown; set { if (value is not null && SetField(ref _celebrationTown, value)) OnPropertyChanged(nameof(CelebrationResultRows)); } }

    public IReadOnlyList<InfoRow> TradeResultRows
    {
        get
        {
            TownSnapshot? town = _currentTowns.FirstOrDefault(entry => entry.NameDe == TradeTown);
            GoodInfo good = GameDefinitions.Goods.First(entry => entry.NameDe == TradeGood);
            if (town is null)
                return NoDataRows;

            CultureInfo culture = CultureInfo.CurrentCulture;
            string Format(int? total, string missing) => total is int value
                ? L.F($"{value.ToString("N0", culture)} (im Schnitt {((double)value / TradeAmount).ToString("N1", culture)} je {good.Unit})")
                : missing;
            return new[]
            {
                new InfoRow(L.T("Vorrat der Stadt"), $"{town.GetGoodQuantity(good.Id).ToString("N1", culture)} {good.Unit}"),
                new InfoRow(L.T("Kauf kostet"), Format(MarketPrice.GetBuyTotal(town, good.Id, TradeAmount),
                    town.IsMarketOpen ? L.T("Die Stadt hat nicht genug.") : L.T("kein Markt"))),
                new InfoRow(L.T("Verkauf bringt"), Format(MarketPrice.GetSellTotal(town, good.Id, TradeAmount), L.T("kein Markt")))
            };
        }
    }

    public IReadOnlyList<InfoRow> LoanResultRows
    {
        get
        {
            CultureInfo culture = CultureInfo.CurrentCulture;
            double risk = LoanCalculator.GetDefaultRisk(LoanRank, LoanRepayment);
            return new[]
            {
                new InfoRow(L.T("Sichere Rückzahlung"), L.F($"bis {LoanCalculator.SafeRepayments[LoanRank].ToString("N0", culture)}")),
                new InfoRow(L.T("Ausfallrisiko"), risk == 0 ? L.T("keines") : $"{risk.ToString("0.#", culture)}%", risk > 0)
            };
        }
    }

    public IReadOnlyList<InfoRow> BribeResultRows
    {
        get
        {
            CultureInfo culture = CultureInfo.CurrentCulture;
            (int minimum, int maximum, int generous) = BribeCalculator.GetRange(BribeRank, IsBribed);
            return new[]
            {
                new InfoRow(L.T("Unter diesem Betrag aussichtslos"), minimum.ToString("N0", culture)),
                new InfoRow(L.T("Reicht immer"), maximum.ToString("N0", culture)),
                new InfoRow(L.T("Besonders großzügig"), L.F($"ab {generous.ToString("N0", culture)}"))
            };
        }
    }

    public IReadOnlyList<InfoRow> CelebrationResultRows
    {
        get
        {
            TownSnapshot? town = _currentTowns.FirstOrDefault(entry => entry.NameDe == CelebrationTown);
            if (town is null || _world?.PlayerStanding is not MerchantStanding standing)
                return NoDataRows;

            CultureInfo culture = CultureInfo.CurrentCulture;
            bool hasFamine = _world.GetTown(town.ArrayIndex)?.HasFamine == true;
            int guests = CelebrationCalculator.GetGuests(town.CitizensTotal, standing.Reputation[town.ArrayIndex]);
            var rows = new List<InfoRow>
            {
                new(L.T("Einwohner und Ansehen"), $"{town.CitizensTotal.ToString("N0", culture)}, {FormatReputation(standing.Reputation[town.ArrayIndex])}"),
                new(L.T("Preis für die Spielleute"), L.F($"{CelebrationCalculator.GetPrice(town.CitizensTotal).ToString("N0", culture)} Goldstücke")),
                new(L.T("Erwartete Gäste"), guests.ToString("N0", culture) + (hasFamine ? L.T(" (Hungersnot: doppelter Verbrauch)") : string.Empty))
            };
            rows.AddRange(CelebrationCalculator.GetDemand(guests, hasFamine).Select(entry =>
            {
                GoodInfo good = GameDefinitions.Goods[(int)entry.Good];
                return new InfoRow(good.NameDe, $"{entry.Amount.ToString("N0", culture)} {good.Unit}");
            }));
            rows.Add(new InfoRow(L.T("Ansehen"), L.T("alle 6 Waren reichen: +1,5 · 4 bis 5: +1 · 2 bis 3: +0,5 · weniger: −1")));
            rows.Add(CreateReputationRow(_world.GetTown(town.ArrayIndex), guests));
            return rows;
        }
    }

    private static readonly IReadOnlyList<InfoRow> NoDataRows =
        new[] { new InfoRow(L.T("Ergebnis"), L.T("Klicke zuerst auf „Jetzt aktualisieren“.")) };

    private void UpdateCalculatorTowns(IReadOnlyList<TownSnapshot> towns)
    {
        List<string> names = towns.Select(town => town.NameDe).OrderBy(name => name, StringComparer.CurrentCulture).ToList();
        if (!names.SequenceEqual(CalculatorTowns))
            CalculatorTowns = names;
        string? fallback = names.Contains(L.T("Lübeck")) ? L.T("Lübeck") : names.FirstOrDefault();
        if (_tradeTown is null || !names.Contains(_tradeTown))
            _tradeTown = fallback;
        if (_celebrationTown is null || !names.Contains(_celebrationTown))
            _celebrationTown = fallback;
        OnPropertyChanged(nameof(TradeTown));
        OnPropertyChanged(nameof(CelebrationTown));
        OnPropertyChanged(nameof(TradeResultRows));
        OnPropertyChanged(nameof(CelebrationResultRows));
    }

    // Städte-Vergleich --------------------------------------------------------------------

    private static (Func<GoodFlow, double> Selector, bool IsProduction)? GetFlowSelector(TownComparisonMetric metric) => metric switch
    {
        TownComparisonMetric.Production => (flow => flow.Production, true),
        TownComparisonMetric.TownProduction => (flow => flow.TownProduction, true),
        TownComparisonMetric.OwnProduction => (flow => flow.OwnProduction, true),
        TownComparisonMetric.RivalProduction => (flow => flow.RivalProduction, true),
        TownComparisonMetric.Consumption => (flow => flow.Consumption, false),
        TownComparisonMetric.CitizenConsumption => (flow => flow.Citizens, false),
        TownComparisonMetric.TownConsumption => (flow => flow.TownConsumption, false),
        TownComparisonMetric.OwnConsumption => (flow => flow.OwnConsumption, false),
        TownComparisonMetric.RivalConsumption => (flow => flow.RivalConsumption, false),
        TownComparisonMetric.GoodBalance => (flow => flow.Balance, false),
        _ => null
    };

    internal static string FormatChurch(TownDetails details) => details.Church is not ChurchInfo church
        ? L.T("nicht lesbar")
        : church.Level + (church.IsComplete ? L.T(" (vollständig)") : church.IsUnderConstruction ? L.T(" (im Bau)") : string.Empty);

    /// <summary>Fertige Mauerstufe und der Baufortschritt jeder weiteren, z. B. „1 · Stufe 2: 61 % (im Bau)“.</summary>
    internal static string FormatWall(TownDetails details)
    {
        if (details.WallRings is not IReadOnlyList<WallRing> rings)
            return L.T("nicht lesbar");
        List<WallRing> unfinished = rings.Where(ring => !ring.IsComplete).ToList();
        return details.WallLevel
            + (details.WallLevel >= 3 && unfinished.Count == 0 ? L.T(" (vollständig)") : string.Empty)
            + string.Concat(unfinished.Select(ring => L.F($" · Stufe {ring.Level}: {ring.Percent}% (im Bau)")));
    }

    /// <summary>Was der Spieler für die laufende oder nächste Mauerstufe zahlen muss; null, wenn keine mehr kommt.</summary>
    private static string? FormatWallContribution(TownDetails details)
    {
        if (details.OwnBuildingCounts is not int[] own || WallContribution.GetNextLevel(details) is not int level)
            return null;
        string amount = WallContribution.GetAmount(own).ToString("N0", CultureInfo.CurrentCulture);
        int count = own.Sum();
        return count == 0 ? L.T("keiner (keine eigenen Gebäude)")
            : details.MayorIsPlayer ? L.F($"keiner, solange du Bürgermeister bist (sonst {amount})")
            : details.MayorIsMerchant ? L.F($"keiner, solange ein Händler Bürgermeister ist (sonst {amount})")
            : L.F($"{amount} für Stufe {level} ({count} eigene Gebäude; beim Geldverleiher fällig {WallContribution.DaysToPay} Tage, nachdem das letzte Mauerteil begonnen wurde)");
    }

    private static string FormatSites(TownDetails details, int built, int sites, string name) =>
        details.BuildingCounts is null ? L.T("nicht lesbar")
            : L.F($"{built} von {sites} {name}{(built >= sites && sites > 0 ? L.T(" (vollständig)") : string.Empty)}");

    /// <summary>Anzahl der Landhandelskontore mit Partnerstadt; null, wenn von hier kein Landweg möglich ist.</summary>
    private string? FormatOverlandOffice(TownSnapshot town, TownDetails details) =>
        OverlandRoutes.GetPartner(town.Id, _currentTowns) is not TownSnapshot partner ? null
            : details.BuildingCounts is null ? L.T("nicht lesbar")
            : details.GetBuildingCount(BuildingType.OverlandTradeOffice) > 0 ? L.F($"vorhanden (nach {partner.NameDe})") : L.F($"fehlt (nach {partner.NameDe})");

    private static string FormatHouses(TownDetails details, int group)
    {
        if (details.BuildingCounts is null)
            return L.T("nicht lesbar");
        int total = Enumerable.Range(0, 3).Sum(details.GetHouseCount), count = details.GetHouseCount(group);
        return $"{count.ToString("N0", CultureInfo.CurrentCulture)} ({(total == 0 ? 0 : Math.Round(count * 100.0 / total))}%)";
    }

    /// <summary>Zeilen der Vergleichsansichten, die auf den Weltdaten beruhen.</summary>
    private IEnumerable<HanseRow> BuildWorldComparisonRows(IReadOnlyList<TownSnapshot> towns, TownComparisonMetric metric)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        MerchantStanding? standing = _world?.PlayerStanding;

        HanseRow Line(
            string name, Func<TownSnapshot, TownDetails, string> format, Func<TownSnapshot, TownDetails, string, CellMark>? rate = null)
        {
            string[] values = towns
                .Select(town => _world?.GetTown(town.ArrayIndex) is TownDetails details ? format(town, details) : L.T("nicht lesbar")).ToArray();
            return new HanseRow(name, values)
            {
                Marks = values.Select((value, index) => rate is not null && _world?.GetTown(towns[index].ArrayIndex) is TownDetails details
                    ? rate(towns[index], details, value) : CellMark.None).ToArray()
            };
        }
        HanseRow Standing(string name, Func<MerchantStanding, int, string> format) => new(
            name,
            towns.Select(town => standing is not null && town.ArrayIndex < standing.Rank.Length
                ? format(standing, town.ArrayIndex)
                : L.T("nicht lesbar")).ToArray());

        if (GetFlowSelector(metric) is (Func<GoodFlow, double> selector, bool isProduction))
        {
            foreach (GoodInfo good in GameDefinitions.Goods.Take(20))
            {
                yield return Line(good.NameDe, (town, details) =>
                {
                    double value = selector(GoodFlow.Create(town, details, good.Id));
                    return isProduction && value == 0 && town.GetWareProductionMarker(good.Id).Length == 0
                        ? string.Empty : (Math.Round(value, 1) + 0.0).ToString("N1", culture);
                }, metric != TownComparisonMetric.GoodBalance ? null : (town, details, _) =>
                    selector(GoodFlow.Create(town, details, good.Id)) switch { > 0.05 => CellMark.Good, < -0.05 => CellMark.Bad, _ => CellMark.None });
            }
            yield break;
        }

        switch (metric)
        {
            case TownComparisonMetric.AllBusinesses:
                foreach (BusinessId business in Enum.GetValues<BusinessId>()
                    .Where(id => id >= BusinessId.HuntingLodge)
                    .OrderBy(GetBusinessNameDe, StringComparer.CurrentCulture))
                {
                    yield return Line(GetBusinessNameDe(business),
                        (_, details) => details.GetBusinessCount(business)?.ToString(culture) ?? L.T("nicht lesbar"));
                }
                yield return Line(L.T("Gesamt"), (_, details) => details.BusinessTotal?.ToString(culture) ?? L.T("nicht lesbar"));
                break;

            case TownComparisonMetric.Occupancy:
                string[] groups = { L.T("Reiche"), L.T("Wohlhabende"), L.T("Arme") };
                for (int i = 0; i < groups.Length; i++)
                {
                    int group = i;
                    yield return Line(L.F($"{groups[i]}: Belegung"), (town, details) => details.GetOccupancy(town, group) is int percent
                        ? $"{percent}%" : "—", (town, details, _) => details.GetOccupancy(town, group) >= HighOccupancyPercent ? CellMark.Bad : CellMark.None);
                }
                for (int i = 0; i < groups.Length; i++)
                {
                    int group = i;
                    yield return Line(L.F($"{groups[i]}: Häuser (Anteil)"), (_, details) => FormatHouses(details, group));
                }
                yield return Line(L.T("Häuser gesamt"), (_, details) => details.BuildingCounts is null
                    ? L.T("nicht lesbar") : Enumerable.Range(0, 3).Sum(details.GetHouseCount).ToString("N0", culture));
                break;

            case TownComparisonMetric.Supply:
                foreach (GoodInfo good in GameDefinitions.Goods.Take(20))
                {
                    yield return Line(good.NameDe, (town, details) => SupplyRating.Describe(town, good.Id, details.IsBesieged),
                        (_, _, text) => SupplyRating.RateHint(text));
                }
                break;

            case TownComparisonMetric.Weapons:
                for (int i = 0; i < ShipWeapons.Names.Length; i++)
                {
                    int weapon = i;
                    yield return Line(ShipWeapons.Names[i].Plural, (_, details) => details.WeaponsmithStock[weapon].ToString("N0", culture));
                }
                yield return Line(L.T("Entermesser"), (_, details) => details.CutlassStock.ToString("N0", culture));
                foreach (GoodInfo weapon in GameDefinitions.Goods.Skip(20))
                    yield return Line(weapon.NameDe, (town, _) => Math.Floor(town.GetGoodQuantity(weapon.Id)).ToString("N0", culture));
                break;

            case TownComparisonMetric.Politics:
                yield return Line(L.T("Lage"), (_, details) => details.Conditions.Count == 0 ? L.T("ruhig") : string.Join(", ", details.Conditions));
                yield return Line(L.T("Bürgermeister"), (_, details) => FormatMayor(details) + (details.IsTownLord ? L.T(", Stadtherr") : string.Empty));
                yield return Line(L.T("Nächste Wahl"), (_, details) =>
                    details.MayorElectionRaw is uint election ? GameTime.FormatDate(election) : L.T("keine"));
                yield return Line(L.T("Badhaus: neuer Besuch"), (_, details) => _world is WorldInfo world ? DescribeBathHouse(details, world.CurrentTimeRaw) : "—",
                    (_, details, _) => details.BathHouse is BathHouseInfo bath && _world is WorldInfo world && !bath.IsDrawDue(world.CurrentTimeRaw) && bath.Councillors.Count > 0
                        ? CellMark.Good : CellMark.None);
                yield return Line(L.T("Auslieger"), (_, details) => FormatOutrigger(details));
                yield return Line(L.T("Kopfsteuer"), (_, details) => $"{details.HeadTaxPercent}%");
                yield return Line(L.T("Letzte Sondersteuer"), (_, details) =>
                    details.LastExtraTax > 0 ? details.LastExtraTax.ToString("N0", culture) : L.T("keine"));
                yield return Standing(L.T("Eigener Rang"), (own, town) => MerchantRank.GetName(own.Rank[town]));
                yield return Standing(L.T("Eigenes Ansehen"), (own, town) => FormatReputation(own.Reputation[town]));
                yield return new HanseRow(L.T("Matrosen für dich"), towns
                    .Select(town => standing is not null && town.ArrayIndex < standing.AvailableSailors.Length
                        ? standing.GetHireableSailors(town.ArrayIndex, town.CitizensBeggar).ToString(culture)
                        : L.T("nicht lesbar"))
                    .ToArray());
                break;

            case TownComparisonMetric.Buildings:
                yield return Line(L.T("Straßen"), (_, details) =>
                    details.StreetsTotal > 0 ? $"{details.StreetsBuilt * 100 / details.StreetsTotal}%" : "—");
                foreach ((string name, BuildingType type) in new[]
                {
                    (L.T("Brunnen"), BuildingType.Well), (L.T("Spitäler"), BuildingType.Hospital), (L.T("Schule"), BuildingType.School),
                    (L.T("Kapellen"), BuildingType.Chapel), (L.T("Münze"), BuildingType.Mint)
                })
                {
                    yield return Line(name, (_, details) =>
                        details.BuildingCounts is null ? L.T("nicht lesbar") : details.GetBuildingCount(type).ToString(culture));
                }
                yield return Line(L.T("Überlandhandel"), (town, details) => FormatOverlandOffice(town, details) ?? "-");
                yield return Line(L.T("Kirche (Stufe)"), (_, details) => FormatChurch(details));
                yield return Line(L.T("Stadtmauer (Stufe)"), (_, details) => FormatWall(details));
                yield return Line(L.T("Dein Beitrag zur nächsten Stadtmauer"), (_, details) => FormatWallContribution(details) ?? "-");
                break;

            case TownComparisonMetric.Shipyards:
                for (int i = 0; i < ShipbuildingCalculator.TypeNames.Length; i++)
                {
                    int type = i;
                    yield return Line(ShipbuildingCalculator.TypeNames[i], (_, details) =>
                        details.Shipyard is ShipyardInfo shipyard && ShipbuildingCalculator.CanBuild(shipyard, type)
                            ? L.F($"Stufe {shipyard.Levels[type]}")
                            : "—");
                }
                break;
        }
    }
}

/// <summary>Beschriftete Angabe; hervorgehoben, wenn sie Aufmerksamkeit verdient.</summary>
public sealed record InfoRow(string Label, string Value, bool IsHighlighted = false);

public sealed record OccupancyInfo(string Text, bool IsHigh)
{
    public static readonly OccupancyInfo Unknown = new(L.T("Wohnungen: nicht lesbar"), false);
}

public sealed record EventRow(string Date, string DaysUntil, string Kind, string Town, string Detail, bool ConcernsPlayer, bool IsImportant);

public sealed record ContractRow(string Text, string Goal, string Holder, string Deadline, bool IsPlayer);

public sealed record OfficeCostRow(
    string Town, string Level, int ManagerLastWeek, int ManagerDailyCost, int Guards, int GuardsDailyCost, int RentedLoads);

public sealed record NoticeRow(string Town, string Kind, string Good, string Amount, int UnitPrice, int TotalPrice, string Deadline);

public sealed record ShipyardRow(string TypeName, string Level, string Price, string Materials);

public sealed record TavernRow(string Town, string Kind, string Name, string Detail)
{
    public Brush? MarkBrush { get; init; }
    public bool IsMarked => MarkBrush is not null;
}

public sealed record RouteRow(
    ushort ShipIndex, string ShipName, string MerchantName, ushort? ConvoyId, string Status, string Towns, string RepairTowns,
    IReadOnlyList<RouteStop> Stops, int Profit)
{
    /// <summary>Ergebnis des letzten abgeschlossenen Umlaufs.</summary>
    public int? LastProfit { get; init; }
    public long? YearProfit { get; init; }
}

public sealed record ConvoyRow(
    ushort Id, string MerchantName, int ShipCount, string Ships, string Status, string Destination, string Arrival,
    int CapacityBarrels, double LoadedBarrels, string Route);
