using System.Collections.ObjectModel;
using System.Globalization;
using Diagnostic;
using P3Tool.Calculation;
using P3Tool.Services;
using WallBuildingReminder;

namespace P3Tool.ViewModels;

/// <summary>Handlungsbedarf: Was gerade Aufmerksamkeit braucht, dazu Termine und Hanseaufträge.</summary>
public sealed partial class MainViewModel
{
    private const uint SiegeWarningDays = 60;
    private const int WallDaysShown = 4;

    private static class TaskKind
    {
        public static readonly string Situation = L.T("Lage"), Charges = L.T("Anklage"), Marriage = L.T("Heirat"), Shortage = L.T("Mangel"), Prince = L.T("Landesfürst"), Expansion = L.T("Ausbau"),
            Pirates = L.T("Piraten in Sicht"), CaptainFarewell = L.T("Abschied eines Kapitäns"), Captains = L.T("Freie Kapitäne"), Houses = L.T("Volle Wohnhäuser"), Workforce = L.T("Betriebe nicht ausgelastet"),
            Materials = L.T("Rohstoffe unter Wochenvorrat"), Offices = L.T("Kein eigenes Kontor"), Imports = L.T("Importe"), Pitch = L.T("Pechvorrat"), Garrison = L.T("Stadtwache"),
            Treasury = L.T("Stadtkasse"), Unsupplied = L.T("Ohne Konvoi"), ShipStatus = L.T("Unklarer Schiffsstatus"),
            Loans = L.T("Vergebbare Kredite"), ShipLoans = L.T("Vergebbare Kredite (evtl. Pfändung Schiff möglich)"),
            SellableShares = L.T("Verkaufbare Anteile"), OwnShares = L.T("Rückkaufbare Anteile");

        public static readonly string[] All =
        {
            Charges, Marriage, Situation, Shortage, Prince, Expansion, Pirates, CaptainFarewell, Captains, Houses, Workforce, Materials, Offices, Imports, Pitch, Garrison,
            Treasury, Unsupplied, SellableShares, OwnShares, Loans, ShipLoans, ShipStatus
        };
    }

    // Diese Waren braucht jede Bevölkerungsgruppe; nur ihr völliges Fehlen gilt als dringend.
    private static readonly GoodId[] BasicGoods = { GoodId.Grain, GoodId.Fish, GoodId.Beer, GoodId.Timber };

    private static readonly string WallDay = L.T("Mauerbau-Tag");
    private static readonly string[] EventKinds =
    {
        L.T("Fest"), L.T("Bürgermeisterwahl"), L.T("Eldermannwahl"), L.T("Sitzung des Stadtrats"), L.T("Sitzung des Hanserats"), WallDay,
        L.T("Rückkehr von Expedition"), L.T("Kreditrückzahlung"), L.T("Hochzeit"), L.T("Ermittlung"), L.T("Hafen wieder eisfrei")
    };

    private bool _isTasksPage;
    private int _lowWorkloadPercent = 92;
    private int _pitchReserve = 40;
    private int _smallestGarrison = 20;
    private bool _isWallReminderEnabled = true;
    private IReadOnlyList<TaskRow> _allTaskRows = Array.Empty<TaskRow>();
    private IReadOnlyList<TaskRow> _taskRows = Array.Empty<TaskRow>();
    private IReadOnlyList<EventRow> _allEventRows = Array.Empty<EventRow>();
    private IReadOnlyList<FilterOption>? _taskFilters;
    private IReadOnlyList<FilterOption>? _eventFilters;
    private HashSet<string> _hiddenTaskKinds = new();
    private HashSet<string> _hiddenEventKinds = new();

    public bool IsTasksPage { get => _isTasksPage; private set => SetField(ref _isTasksPage, value); }
    public IReadOnlyList<TaskRow> TaskRows { get => _taskRows; private set => SetField(ref _taskRows, value); }
    internal IReadOnlyList<TaskRow> AllTaskRows => _allTaskRows;
    internal IReadOnlyList<EventRow> AllEventRows => _allEventRows;
    public string TaskSummaryText => _allTaskRows.Count == 0
        ? L.T("Noch keine Spieldaten geladen.")
        : L.F($"{TaskRows.Count} von {_allTaskRows.Count} Hinweisen, {TaskRows.Count(row => row.IsUrgent)} davon dringend (rot)");

    public IReadOnlyList<FilterOption> TaskFilters => _taskFilters ??= CreateFilters(TaskKind.All, _hiddenTaskKinds, ApplyTaskFilter);
    public IReadOnlyList<FilterOption> EventFilters => _eventFilters ??= CreateFilters(EventKinds, _hiddenEventKinds, ApplyEventFilter);

    private IReadOnlyList<FilterOption> CreateFilters(IEnumerable<string> names, HashSet<string> hidden, Action apply, bool isSaved = true)
    {
        FilterOption[] options = Array.Empty<FilterOption>();
        options = names.Select(name => new FilterOption(name, !hidden.Contains(name), () =>
        {
            hidden.Clear();
            hidden.UnionWith(options.Where(option => !option.IsSelected).Select(option => option.Name));
            apply();
            if (isSaved)
                SaveAppSettings();
        })).ToArray();
        return options;
    }

    /// <summary>Eigene Betriebe unter dieser Auslastung (in Prozent) erscheinen im Handlungsbedarf.</summary>
    public int LowWorkloadPercent { get => _lowWorkloadPercent; set => SetTaskThreshold(ref _lowWorkloadPercent, Math.Clamp(value, 1, 100), nameof(LowWorkloadPercent)); }

    /// <summary>Pechvorrat in Fass, den jede Stadt haben sollte; mehr verbraucht eine Belagerung nicht (PROJECT_NOTES.md, Abschnitt 3.N).</summary>
    public int PitchReserve { get => _pitchReserve; set => SetTaskThreshold(ref _pitchReserve, Math.Clamp(value, 0, 10_000), nameof(PitchReserve)); }
    public int SmallestGarrison { get => _smallestGarrison; set => SetTaskThreshold(ref _smallestGarrison, Math.Clamp(value, 0, 1_000), nameof(SmallestGarrison)); }

    /// <summary>Signalton am Abend vor einem Mauerbau-Tag.</summary>
    public bool IsWallReminderEnabled
    {
        get => _isWallReminderEnabled;
        set
        {
            if (SetField(ref _isWallReminderEnabled, value))
                SaveAppSettings();
        }
    }

    private void SetTaskThreshold(ref int field, int value, string name)
    {
        if (!SetField(ref field, value, name))
            return;
        SaveAppSettings();
        if (_latestSnapshot is not null)
            UpdateTasks(_latestSnapshot);
    }

    private void ApplyTaskFilter()
    {
        foreach (FilterOption filter in TaskFilters)
            filter.Count = _allTaskRows.Count(row => row.Kind == filter.Name);
        TaskRows = _allTaskRows.Where(row => !_hiddenTaskKinds.Contains(row.Kind)).ToList();
        OnPropertyChanged(nameof(TaskSummaryText));
    }

    private void ApplyEventFilter()
    {
        foreach (FilterOption filter in EventFilters)
            filter.Count = _allEventRows.Count(row => row.Kind == filter.Name);
        EventRows = _allEventRows.Where(row => !_hiddenEventKinds.Contains(row.Kind)).ToList();
    }

    private void UpdateTasks(GameSnapshot snapshot)
    {
        if (_world is not WorldInfo world)
        {
            _allTaskRows = Array.Empty<TaskRow>();
            _allEventRows = Array.Empty<EventRow>();
            ContractRows = Array.Empty<ContractRow>();
        }
        else
        {
            string? home = snapshot.Merchants?.FirstOrDefault(merchant => merchant.IsPlayer)?.Hometown;
            _allTaskRows = BuildTaskRows(snapshot, world)
                .OrderBy(row => Array.IndexOf(TaskKind.All, row.Kind))
                .ThenByDescending(row => row.IsUrgent)
                .ThenBy(row => row.Place, StringComparer.CurrentCulture)
                .ToList();
            _allEventRows = BuildEventRows(world, home);
            UpdateContracts(world);
        }

        ApplyTaskFilter();
        ApplyEventFilter();
    }

    private void UpdateContracts(WorldInfo world)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        ContractRows = (world.Contracts ?? Array.Empty<HanseaticContract>())
            .Select(contract => new ContractRow(
                contract.Text + (contract.Region.Length == 0 ? string.Empty : $" ({contract.Region})"),
                contract.PopulationGoal is int goal ? L.F($"{goal.ToString("N0", culture)} Einwohner") : string.Empty,
                contract.IsPlayer ? L.T("du") : contract.MerchantName ?? L.T("noch frei"),
                GameTime.FormatDate(contract.DeadlineRaw)
                    + (contract.DaysAfterAcceptance is int days ? L.F($" ({days} Tage ab Annahme)") : string.Empty),
                contract.IsPlayer))
            .ToList();
    }

    private IReadOnlyList<EventRow> BuildEventRows(WorldInfo world, string? home)
    {
        IEnumerable<(uint Time, EventRow Row)> events = (world.Events ?? Array.Empty<WorldEvent>()).Select(entry => (entry.TimeRaw, new EventRow(
            GameTime.FormatDate(entry.TimeRaw), FormatDaysUntil(entry.TimeRaw), entry.Kind, entry.Town, entry.Detail, entry.ConcernsPlayer,
            entry.IsLoss || entry.Kind == L.T("Eldermannwahl") || entry.Kind == L.T("Sitzung des Stadtrats") || entry.Kind == L.T("Sitzung des Hanserats")
                || (entry.Kind == L.T("Bürgermeisterwahl") && entry.Town == home))));

        // Der Ton erklingt am Tag vor dem Mauerbau-Tag; die Liste nennt den Bautag selbst.
        IEnumerable<(uint Time, EventRow Row)> wallDays = Enumerable.Range(0, 40)
            .Select(day => world.CurrentTimeRaw + (uint)day * GameTime.UnitsPerDay)
            .Where(time =>
            {
                (_, int month, int day) = GameTime.ToDate(time);
                return WallBuildingSchedule.IsReminderDay((byte)day, (byte)month);
            })
            .Take(WallDaysShown)
            .Select(time => time + GameTime.UnitsPerDay)
            .Select(time => (time, new EventRow(
                GameTime.FormatDate(time), FormatDaysUntil(time), WallDay, L.T("alle Städte"), L.T("Ziegel, Holz und Eisenwaren für den Mauerbau bereithalten"), false, false)));

        return events.Concat(wallDays).OrderBy(entry => entry.Time).Select(entry => entry.Row).ToList();
    }

    // Hinweise ----------------------------------------------------------------------------

    private List<TaskRow> BuildTaskRows(GameSnapshot snapshot, WorldInfo world)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        var rows = new List<TaskRow>();
        List<(TownSnapshot Town, TownDetails Details)> towns = snapshot.Towns
            .Select(town => (Town: town, Details: world.GetTown(town.ArrayIndex)))
            .Where(entry => entry.Details is not null)
            .Select(entry => (entry.Town, entry.Details!))
            .ToList();
        HashSet<string> supplied = world.Routes
            .Where(route => route.IsActive && route.MerchantId is ushort merchant && merchant == world.PlayerIndex)
            .SelectMany(route => route.Stops).Where(stop => !stop.IsSkipped).Select(stop => stop.Town).ToHashSet();
        // Waren, die nirgends in der Hanse hergestellt werden, können nur eingeführt sein.
        List<GoodInfo> imports = GameDefinitions.Goods.Take(20)
            .Where(good => towns.All(entry => GoodFlow.Create(entry.Town, entry.Details, good.Id).Production == 0)).ToList();

        HashSet<string>? offices = world.PlayerOffices?.Select(office => office.Town).ToHashSet();

        foreach ((TownSnapshot town, TownDetails details) in towns)
        {
            string name = town.NameDe;
            // Mauer und Verteidigung kann nur beeinflussen, wer in der Stadt ein Amt hat; Bürgermeister oder Stadtherr.
            bool isManaged = details.MayorIsPlayer;

            foreach (string condition in details.Conditions)
                Add(TaskKind.Situation, name, condition, condition == L.T("Belagerung") && details.Siege is SiegeInfo attack ? FormatSiege(attack, town, details) : string.Empty, true);
            if (!details.HasFamine && details.HungerCounter >= HungerWarning)
                Add(TaskKind.Situation, name, L.T("Hungersnot droht"), FormatHunger(details) + L.T("; es fehlt Getreide, Fleisch oder Fisch"), true);
            AddShortage(town, details);

            if (!details.IsBesieged && details.Prince is { IsRelevant: true } prince && world.Difficulty is int difficulty)
            {
                uint siege = PrinceCalculator.GetEarliestSiege(prince, town.ArrayIndex, town.CitizensTotal, difficulty, world.CurrentTimeRaw);
                bool isUrgent = siege - world.CurrentTimeRaw < SiegeWarningDays * GameTime.UnitsPerDay;
                Add(TaskKind.Prince, name, L.F($"Wohlwollen {PrinceCalculator.GetLevelName(prince.Favor)}: Belagerung droht ab {FormatFutureDate(siege)}"),
                    L.T("Mit Geldgeschenken oder Warenlieferungen an den Landesfürsten lässt sich das abwenden.")
                    + (isManaged ? L.T(" Verstärke die Stadtwache vorher: Während einer Belagerung ziehen keine Bettler zu, die du dafür brauchst.") : string.Empty), isUrgent);
            }

            string expansions = string.Join(", ", GetMissingExpansions(town, details, isManaged));
            if (expansions.Length > 0)
                Add(TaskKind.Expansion, name, expansions, isManaged ? L.T("deine Stadt") : string.Empty);

            foreach (TavernGuest guest in details.TavernGuests.Where(guest => guest.Kind == L.T("Kapitän")))
                Add(TaskKind.Captains, name, guest.Name ?? L.T("Kapitän"), guest.Detail);

            string houses = string.Join(", ", new[] { L.T("Reiche"), L.T("Wohlhabende"), L.T("Arme") }
                .Select((group, index) => (group, Percent: details.GetOccupancy(town, index)))
                .Where(entry => entry.Percent >= HighOccupancyPercent)
                .Select(entry => $"{entry.group} {entry.Percent}%"));
            if (houses.Length > 0)
                Add(TaskKind.Houses, name, houses, L.T("Neue Wohnhäuser lassen die Stadt weiter wachsen."));

            AddWorkforce(name, details);
            AddMaterials(town, details);

            foreach (GoodInfo good in imports.Where(good =>
                town.RawPriceThresholds[(int)good.Id * 4 + 3] is > 0 and int limit && town.RawGoods[(int)good.Id] > limit))
            {
                Add(TaskKind.Imports, name, L.F($"{good.NameDe}: {town.GetGoodQuantity(good.Id).ToString("N0", culture)} {good.Unit} auf dem Markt"),
                    L.F($"Kaufpreis {MarketPrice.GetBuyPrice(town, good.Id)?.ToString("N0", culture) ?? "—"}; aus dem ungewöhnlich hohen Bestand abgeleitet"));
            }

            double pitch = town.GetGoodQuantity(GoodId.Pitch);
            if (pitch < PitchReserve)
                Add(TaskKind.Pitch, name, L.F($"{Math.Floor(pitch).ToString("N0", culture)} von {PitchReserve} Fass Pech"), details.PitchShoots > 0 ? L.F($"{details.PitchShoots} Pechnasen; eine Belagerung verbraucht bis zu 40 Fass") : L.T("noch keine Pechnasen; aber auch Schützen gießen Pech, bis zu 40 Fass je Belagerung"), isManaged);

            if (details.Garrison is GarrisonInfo garrison)
            {
                if (garrison.Total < SmallestGarrison || (isManaged && garrison.Total < garrison.ApprovedSize))
                    Add(TaskKind.Garrison, name, L.F($"{garrison.Total} von {garrison.ApprovedSize} genehmigten Männern"), isManaged ? L.T("deine Stadt") : string.Empty, isManaged && garrison.Total < SmallestGarrison);
                if (town.Treasury is int treasury && treasury < 7 * garrison.DailyCost)
                    Add(TaskKind.Treasury, name, L.F($"{treasury.ToString("N0", culture)} Goldstücke, weniger als ein Wochensold"),
                        L.T("Der Warenkauf der Stadt hängt nicht davon ab, wohl aber Sold, Mauerbau und Auslieger."), isManaged);
            }

            if (offices is not null && !offices.Contains(name))
                Add(TaskKind.Offices, name, L.T("Du hast hier noch kein Kontor"), DescribeOfficeRight(town, world, details.MayorIsPlayer));

            if (!supplied.Contains(name))
                Add(TaskKind.Unsupplied, name, L.T("in keiner deiner aktiven Autorouten"), string.Empty);
        }

        foreach (Charge charge in world.Charges.Where(charge => charge.IsDelivered))
            AddCharge(charge);
        int cash = snapshot.Merchants?.FirstOrDefault(merchant => merchant.IsPlayer)?.Money ?? 0;
        foreach ((TownSnapshot town, TownDetails details) in towns)
            AddLoans(town.NameDe, details.LendOffers.Where(offer => offer.BaseAmount <= cash).ToList(), details);
        AddShares();
        rows.AddRange(BuildMarriageTasks(world, snapshot.Merchants?.FirstOrDefault(merchant => merchant.IsPlayer)?.Hometown));
        foreach (SightedShip ship in world.SightedShips.Where(ship => ship.IsPirate))
            Add(TaskKind.Pirates, L.F($"bei {SeaMap.FindNearest(snapshot.Towns, ship.X, ship.Y)?.NameDe ?? L.T("unbekannt")}"), ship.Name, L.F($"Karte {ship.X}, {ship.Y}"), true);
        foreach (ShipInfo ship in snapshot.Ships ?? Array.Empty<ShipInfo>())
        {
            if (ship.Captain is CaptainInfo captain && ship.MerchantId is ushort owner && owner == world.PlayerIndex)
                AddFarewell(ship, captain);
            if (GameDefinitions.IsShipStatusUncertain(ship.StatusRaw))
                Add(TaskKind.ShipStatus, ship.Name, L.F($"Status 0x{ship.StatusRaw:X3}: {ship.StatusText}"), ship.MerchantName ?? string.Empty);
        }

        return rows;

        void Add(string kind, string place, string text, string detail, bool isUrgent = false) =>
            rows.Add(new TaskRow(kind, place, text, detail, isUrgent));

        // Die Ausfallquote gilt für die höchste Zinsstufe; dabei ist auch die Chance auf ein Schiff am größten.
        void AddLoans(string town, IReadOnlyList<LoanOffer> offers, TownDetails details)
        {
            foreach (LoanOffer offer in offers)
            {
                string risk = LoanOfferCalculator.GetLendLevels(offer)[^1].Risk?.ToString("0.#", culture) ?? "?";
                string ships = FormatPossibleShips(offer, details);
                Add(ships.Length > 0 ? TaskKind.ShipLoans : TaskKind.Loans, town,
                    L.F($"{offer.BaseAmount.ToString("N0", culture)} an {offer.PersonName} für {offer.Weeks} Wochen, Ausfallquote: {risk}%"), ships);
            }
        }

        void AddShares()
        {
            foreach (ShareOffer offer in GetShareOffers(world))
            {
                string price = L.F($"{offer.Percent}% für {offer.Price.ToString("N0", culture)} Goldstücke");
                if (offer.IsSale)
                    Add(TaskKind.SellableShares, offer.Company, price, string.Empty);
                else
                    Add(TaskKind.OwnShares, offer.Company, price, L.T("am Markt"));
            }
        }

        void AddCharge(Charge charge)
        {
            string text = L.F($"{charge.Name}: Urteil am {GameTime.FormatDate(charge.VerdictTimeRaw)} ({FormatDaysUntil(charge.VerdictTimeRaw)})");
            if (charge.BribedCouncillors >= Charge.NeededBribes)
            {
                Add(TaskKind.Charges, charge.Court, text, L.T("Zwei Ratsherren sind bestochen: Die Anklage wird fallen gelassen."));
                return;
            }

            var details = new List<string>
            {
                charge.BribedCouncillors == 0
                    ? L.F($"Im Badhaus zwei Ratsherren bestechen, dann entfällt die Anklage; mit einem gelingt es in {Charge.ChanceWithOneBribe} von 100 Fällen.")
                    : L.F($"Ein Ratsherr ist bestochen ({Charge.ChanceWithOneBribe} von 100 Fällen gehen gut aus); im Badhaus noch einen zweiten bestechen.")
            };
            string visits = string.Join("; ", new int?[] { charge.CourtTown, charge.CrimeTown }.OfType<int>().Distinct()
                .Where(town => town < world.Towns.Count && world.Towns[town].BathHouse is not null)
                .Select(town => $"{snapshot.Towns.FirstOrDefault(entry => entry.ArrayIndex == town)?.NameDe} {DescribeBathHouse(world.Towns[town], world.CurrentTimeRaw)}"));
            if (visits.Length > 0)
                details.Add(L.F($"Neuer Badhausbesuch: {visits}."));
            if (world.PlayerStanding is MerchantStanding standing
                && snapshot.Merchants?.FirstOrDefault(merchant => merchant.IsPlayer)?.HometownIndex is byte home
                && home < standing.Rank.Length && standing.Rank[home] < 8)
            {
                (int minimum, int maximum, _) = BribeCalculator.GetRange(standing.Rank[home], false);
                details.Add(L.F($"Preis je Ratsherr: {minimum.ToString("N0", culture)} bis {maximum.ToString("N0", culture)} Goldstücke."));
                if (charge.IsArbitrary)
                {
                    (int lowest, int highest) = Charge.GetArbitraryFine(standing.CompanyValue);
                    details.Add(L.F($"Die Strafe wäre {lowest.ToString("N0", culture)} bis {highest.ToString("N0", culture)} Goldstücke, ohne Folgen für dein Ansehen."));
                }
            }

            Add(TaskKind.Charges, charge.Court, text, string.Join(" ", details), !charge.IsArbitrary);
        }

        void AddFarewell(ShipInfo ship, CaptainInfo captain)
        {
            string name = captain.Age is int age ? L.F($"{captain.DisplayName}, {age} Jahre") : captain.DisplayName;
            if (captain.IsLeaving)
                Add(TaskKind.CaptainFarewell, ship.Name, L.F($"{name}: Der Abschied steht an"),
                    L.T("Er hört aus Altersgründen auf und verlässt das Schiff im Hafen. Rechtzeitig für Ersatz sorgen."), true);
            else if (captain.MayRetire(world.CurrentTimeRaw))
                Add(TaskKind.CaptainFarewell, ship.Name, L.F($"{name}: kann jederzeit aufhören"),
                    L.T("Ab etwa 51½ Jahren kann ein Kapitän seinen Abschied nehmen; mit jedem Jahr wird es wahrscheinlicher."));
        }

        void AddShortage(TownSnapshot town, TownDetails details)
        {
            List<GoodInfo> missing = GameDefinitions.Goods.Take(20)
                .Where(good => SupplyRating.HasShortage(town, good.Id)).ToList();
            if (missing.Count == 0)
                return;
            List<string> empty = missing.Where(good => town.GetGoodQuantity(good.Id) < 1).Select(good => good.NameDe).ToList();
            Add(TaskKind.Shortage, town.NameDe, string.Join(", ", missing.Select(good => good.NameDe)),
                empty.Count > 0 ? L.F($"ganz ausverkauft: {string.Join(", ", empty)}") : L.T("weniger als ein Wochenbedarf"),
                missing.Any(good => BasicGoods.Contains(good.Id) && town.GetGoodQuantity(good.Id) < 1));
        }

        void AddWorkforce(string name, TownDetails details)
        {
            string businesses = string.Join(", ", (details.Workforce ?? new Dictionary<BusinessId, BusinessWorkforce>())
                .Where(entry => entry.Value.OwnWorkplaces > 0 && entry.Value.OwnEmployees * 100 < entry.Value.OwnWorkplaces * LowWorkloadPercent)
                .Select(entry => L.F($"{GetBusinessNameDe(entry.Key)} {entry.Value.OwnEmployees * 100 / entry.Value.OwnWorkplaces}% ({entry.Value.OwnEmployees} von {entry.Value.OwnWorkplaces})")));
            if (businesses.Length > 0)
                Add(TaskKind.Workforce, name, businesses, L.T("Es fehlen Arbeiter; mehr Zuzug bringen freie Wohnungen für Arme und zufriedene Bürger."));
        }

        void AddMaterials(TownSnapshot town, TownDetails details)
        {
            if (details.Flows is not MerchantGoodFlows flows)
                return;
            List<string> scarce = GameDefinitions.Goods.Take(20)
                .Select(good => (Good: good, Stock: (long)flows.OwnStock[(int)good.Id],
                    Demand: 7L * (flows.OwnConsumption[(int)good.Id] - (long)flows.OwnProduction[(int)good.Id])))
                .Where(entry => entry.Demand > 0 && entry.Stock < entry.Demand)
                .Select(entry => L.F($"{entry.Good.NameDe} ({(entry.Stock / (double)entry.Good.ScalingFactor).ToString("0.#", culture)} von ")
                    + $"{(entry.Demand / (double)entry.Good.ScalingFactor).ToString("0.#", culture)} {entry.Good.Unit})")
                .ToList();
            if (scarce.Count > 0)
                Add(TaskKind.Materials, town.NameDe, string.Join(", ", scarce), L.T("Vorrat im Kontor und Wochenbedarf deiner Betriebe, abzüglich eigener Produktion"));
        }
    }

    /// <summary>Bauen darf, wer in der Stadt mindestens Händler oder ihr Bürgermeister ist (Spielcode 0x0047AC72).</summary>
    private static string DescribeOfficeRight(TownSnapshot town, WorldInfo world, bool isMayor)
    {
        if (world.PlayerStanding is not MerchantStanding standing || town.ArrayIndex >= standing.Rank.Length)
            return string.Empty;
        byte rank = standing.Rank[town.ArrayIndex];
        return isMayor || rank > 0
            ? L.T("Du darfst hier eins bauen.")
            : L.F($"Dafür musst du hier erst Händler werden: {MerchantRank.DescribeNext(rank, standing.Reputation[town.ArrayIndex], standing.CompanyValue)}");
    }

    private IEnumerable<string> GetMissingExpansions(TownSnapshot town, TownDetails details, bool isManaged)
    {
        if (details.BuildingCounts is null)
            yield break;
        if (isManaged)
        {
            if (details.WallLevel < 3)
                yield return L.F($"Stadtmauer {FormatWall(details)}");
            if (details.PortGuns < details.PortGunSites)
                yield return L.F($"Hafenverteidigung {details.PortGuns} von {details.PortGunSites}");
            if (details.GateGuns < details.GateGunSites)
                yield return L.F($"Torgeschütze {details.GateGuns} von {details.GateGunSites}");
            if (details.PitchShoots < details.PitchShootSites)
                yield return L.F($"Pechnasen {details.PitchShoots} von {details.PitchShootSites}");
        }

        if (details.Church is { IsComplete: false } church)
            yield return L.F($"Kirche Stufe {church.Level}") + (church.IsUnderConstruction
                ? L.T(" (im Bau)") : church.MissingMoney == 0 ? L.T(" (Spende vollständig, wartet auf Baustoffe)") : L.F($" (es fehlen {church.MissingMoney.ToString("N0", CultureInfo.CurrentCulture)})"));
        foreach ((string name, BuildingType type) in new[]
        {
            (L.T("Spital"), BuildingType.Hospital), (L.T("Schule"), BuildingType.School), (L.T("Kapelle"), BuildingType.Chapel), (L.T("Münze"), BuildingType.Mint)
        })
        {
            if (details.GetBuildingCount(type) == 0)
                yield return name;
        }
        if (OverlandRoutes.GetPartner(town.Id, _currentTowns) is TownSnapshot partner && details.GetBuildingCount(BuildingType.OverlandTradeOffice) == 0)
            yield return L.F($"Überlandhandel nach {partner.NameDe}");
    }
}

public sealed record TaskRow(string Kind, string Place, string Text, string Detail, bool IsUrgent);
