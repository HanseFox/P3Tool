using System.Globalization;
using Diagnostic;
using P3Tool.Calculation;
using P3Tool.Services;

namespace P3Tool.ViewModels;

/// <summary>Kirche, Fest, Landesfürst, Wahl, Stadtrat und Garnison einer Stadt sowie Kredite und Firmenanteile.</summary>
public sealed partial class MainViewModel
{
    private const int ExtraTaxStep = 1_000, HighestExtraTax = 500_000, HighestHeadTax = 20;

    private IReadOnlyList<InfoRow> _princeRows = Array.Empty<InfoRow>();
    private IReadOnlyList<InfoRow> _princeNotes = Array.Empty<InfoRow>();
    private IReadOnlyList<InfoRow> _celebrationRows = Array.Empty<InfoRow>();
    private string _celebrationHeader = string.Empty;
    private IReadOnlyList<InfoRow> _churchRows = Array.Empty<InfoRow>();
    private IReadOnlyList<AlmsRow> _almsRows = Array.Empty<AlmsRow>();
    private IReadOnlyList<ElectionRow> _electionRows = Array.Empty<ElectionRow>();
    private string _electionText = string.Empty, _aldermanText = string.Empty;
    private IReadOnlyList<AldermanRow> _aldermanRows = Array.Empty<AldermanRow>();
    private IReadOnlyList<CouncilRow> _councilRows = Array.Empty<CouncilRow>();
    private string _councilText = string.Empty;
    private IReadOnlyList<InfoRow> _garrisonRows = Array.Empty<InfoRow>();
    private IReadOnlyList<InfoRow> _weaponRows = Array.Empty<InfoRow>();
    private bool _isFinancePage;
    private IReadOnlyList<InfoRow> _creditRows = Array.Empty<InfoRow>();
    private IReadOnlyList<LoanRow> _loanRows = Array.Empty<LoanRow>();
    private IReadOnlyList<LoanOfferRow> _borrowRows = Array.Empty<LoanOfferRow>();
    private IReadOnlyList<LendRow> _lendRows = Array.Empty<LendRow>();
    private IReadOnlyList<InfoRow> _bathHouseRows = Array.Empty<InfoRow>();
    private IReadOnlyList<ShareRow> _shareRows = Array.Empty<ShareRow>();

    /// <summary>Wohlwollen als Überschrift mit Erläuterung über die ganze Breite.</summary>
    public IReadOnlyList<InfoRow> PrinceNotes { get => _princeNotes; private set => SetField(ref _princeNotes, value); }
    public IReadOnlyList<InfoRow> PrinceRows { get => _princeRows; private set => SetField(ref _princeRows, value); }
    public IReadOnlyList<InfoRow> CelebrationRows
    {
        get => _celebrationRows;
        private set
        {
            if (SetField(ref _celebrationRows, value))
                OnPropertyChanged(nameof(HasCelebration));
        }
    }
    public bool HasCelebration => CelebrationRows.Count > 0;
    public string CelebrationHeader { get => _celebrationHeader; private set => SetField(ref _celebrationHeader, value); }
    public IReadOnlyList<InfoRow> ChurchRows { get => _churchRows; private set => SetField(ref _churchRows, value); }
    public IReadOnlyList<AlmsRow> AlmsRows { get => _almsRows; private set => SetField(ref _almsRows, value); }
    public IReadOnlyList<ElectionRow> ElectionRows { get => _electionRows; private set => SetField(ref _electionRows, value); }
    public IReadOnlyList<AldermanRow> AldermanRows { get => _aldermanRows; private set => SetField(ref _aldermanRows, value); }
    public string AldermanText { get => _aldermanText; private set => SetField(ref _aldermanText, value); }
    public string ElectionText { get => _electionText; private set => SetField(ref _electionText, value); }
    public IReadOnlyList<InfoRow> BathHouseRows
    {
        get => _bathHouseRows;
        private set
        {
            if (SetField(ref _bathHouseRows, value))
                OnPropertyChanged(nameof(HasBathHouse));
        }
    }
    public bool HasBathHouse => BathHouseRows.Count > 0;
    public string BathHouseText => L.F($"Wer badet, würfelt das Spiel erst aus, wenn du das Badhaus betrittst: Jeder der vier Ratsherren ist mit {BathHouseInfo.ChancePerCouncillor}% da, mindestens einer mit {BathHouseInfo.ChanceOfAny}%. Beim Verlassen beginnt ein Tag Wartezeit, auch nach einem zu frühen Besuch.");
    public IReadOnlyList<CouncilRow> CouncilRows { get => _councilRows; private set => SetField(ref _councilRows, value); }
    public string CouncilText { get => _councilText; private set => SetField(ref _councilText, value); }
    public IReadOnlyList<InfoRow> GarrisonRows { get => _garrisonRows; private set => SetField(ref _garrisonRows, value); }
    public IReadOnlyList<InfoRow> WeaponRows { get => _weaponRows; private set => SetField(ref _weaponRows, value); }

    public bool IsFinancePage { get => _isFinancePage; private set => SetField(ref _isFinancePage, value); }
    public IReadOnlyList<InfoRow> CreditRows { get => _creditRows; private set => SetField(ref _creditRows, value); }
    public IReadOnlyList<LoanRow> LoanRows { get => _loanRows; private set => SetField(ref _loanRows, value); }
    public IReadOnlyList<LoanOfferRow> BorrowRows { get => _borrowRows; private set => SetField(ref _borrowRows, value); }
    public IReadOnlyList<LendRow> LendRows { get => _lendRows; private set => SetField(ref _lendRows, value); }
    internal IReadOnlyList<LendRow> AllLendRows => _allLendRows;

    /// <summary>„Kredit vergeben“ zeigt nur Gesuche, bei denen eine Pfändung ein Schiff bringen kann.</summary>
    public bool ShowsOnlyShipLoans { get => _showsOnlyShipLoans; set { if (SetField(ref _showsOnlyShipLoans, value)) { ApplyLendFilter(); SaveAppSettings(); } } }
    public string OpenLoanText { get => _openLoanText; private set => SetField(ref _openLoanText, value); }

    private IReadOnlyList<LendRow> _allLendRows = Array.Empty<LendRow>();
    private bool _showsOnlyShipLoans;
    private string _openLoanText = string.Empty;

    private void ApplyLendFilter() => LendRows = _showsOnlyShipLoans ? _allLendRows.Where(row => row.ShipChance > 0).ToList() : _allLendRows;
    public IReadOnlyList<ShareRow> ShareRows { get => _shareRows; private set => SetField(ref _shareRows, value); }

    private void UpdateTownPolitics(TownSnapshot? town, TownDetails? details)
    {
        UpdateOffice(town);
        UpdateTreasury(details);
        if (town is null || details is null)
        {
            PrinceNotes = PrinceRows = CelebrationRows = ChurchRows = BathHouseRows = GarrisonRows = WeaponRows = Array.Empty<InfoRow>();
            AlmsRows = Array.Empty<AlmsRow>();
            ElectionRows = Array.Empty<ElectionRow>();
            CouncilRows = Array.Empty<CouncilRow>();
            CelebrationHeader = ElectionText = CouncilText = string.Empty;
            return;
        }

        PrinceNotes = details.Siege is SiegeInfo siege ? new[] { GetSiegeAdvice(siege, town, details) }
            : details.Prince is PrinceInfo prince && _world is WorldInfo world ? new[] { FormatFavor(town, prince, world) } : Array.Empty<InfoRow>();
        PrinceRows = BuildPrinceRows(town, details);
        UpdateCelebration(town, details);
        ChurchRows = BuildChurchRows(town, details);
        AlmsRows = BuildAlmsRows(town);
        UpdateElection(details);
        BathHouseRows = BuildBathHouseRows(details);
        UpdateCouncil(town, details);
        GarrisonRows = BuildGarrisonRows(town, details);
        WeaponRows = BuildWeaponRows(town, details);
    }

    // Kirche ------------------------------------------------------------------------------

    private IReadOnlyList<InfoRow> BuildChurchRows(TownSnapshot town, TownDetails details)
    {
        if (details.Church is not ChurchInfo church)
            return new[] { new InfoRow(L.T("Kirche"), L.T("nicht lesbar")) };

        CultureInfo culture = CultureInfo.CurrentCulture;
        var rows = new List<InfoRow> { new(L.T("Ausbaustufe"), FormatChurch(details)) };
        if (church.IsComplete)
            return rows;

        (int timber, int ironGoods, int bricks) = ChurchInfo.GetMaterials(church.Level);
        if (church.DaysUntilDonation > 0 && _world is WorldInfo world)
        {
            string date = GameTime.FormatDate(world.CurrentTimeRaw + (uint)church.DaysUntilDonation * GameTime.UnitsPerDay);
            rows.Add(new InfoRow(L.T("Nächster Ausbau"), L.F($"Spenden ab {date} möglich (100 Tage nach dem letzten Baubeginn)")));
            return rows;
        }

        bool isPaid = church.MissingMoney == 0;
        string cost = church.ExpansionCost.ToString("N0", culture);
        rows.Add(new InfoRow(L.T("Es fehlen noch"), L.F($"{church.MissingMoney.ToString("N0", culture)} von {cost} Goldstücken")
            + (isPaid ? L.T(" (Spende vollständig)") : string.Empty)));
        rows.Add(new InfoRow(L.T("Baustoffe für den Ausbau"), L.F($"{bricks} Last Ziegel, {timber} Last Holz, {ironGoods} Fass Eisenwaren")));
        if (!isPaid)
            return rows;

        // Die Kirche holt die Baustoffe selbst, lässt der Stadt aber eine Reserve.
        List<string> missing = new (GoodId Good, int Required, int Stored)[]
            {
                (GoodId.Bricks, bricks, church.Bricks), (GoodId.Timber, timber, church.Timber), (GoodId.IronGoods, ironGoods, church.IronGoods)
            }
            .Select(item => (GoodInfo: GameDefinitions.Goods[(int)item.Good],
                Amount: ChurchSupply.GetMarketShortage(town, item.Good, item.Required, item.Stored)))
            .Where(item => item.Amount > 0)
            .Select(item => $"{item.Amount.ToString("N0", culture)} {item.GoodInfo.Unit} {item.GoodInfo.NameDe}")
            .ToList();
        rows.Add(missing.Count > 0
            ? new InfoRow(L.T("Auf dem Markt fehlen"), L.F($"{string.Join(", ", missing)} (die Kirche holt sich die Baustoffe täglich vom Markt, lässt der Stadt aber eine Reserve)"), true)
            : new InfoRow(L.T("Baubeginn"), L.T("beim nächsten Tageswechsel, alle Baustoffe sind da")));
        return rows;
    }

    private static IReadOnlyList<AlmsRow> BuildAlmsRows(TownSnapshot town) => AlmsCalculator.Foods
        .Select(food =>
        {
            GoodInfo good = GameDefinitions.Goods[(int)food.Good];
            string Format(int points) => AlmsCalculator.GetRequiredAmount(town, food.PricedAs, points) is int amount
                ? $"{amount.ToString("N0", CultureInfo.CurrentCulture)} {good.Unit}"
                : L.T("nicht erreichbar");
            return new AlmsRow(good.NameDe, Format(AlmsCalculator.GenerousPoints), Format(AlmsCalculator.LavishPoints));
        })
        .ToList();

    // Fest --------------------------------------------------------------------------------

    private uint? GetCelebrationDate(TownDetails details) =>
        details.CelebrationLeadTimeRaw is uint lead && _world is WorldInfo world ? world.CurrentTimeRaw + lead : null;

    private string FormatCelebration(TownSnapshot town, TownDetails details)
    {
        WorldEvent? planned = _world?.Events?.FirstOrDefault(entry => entry.Kind == L.T("Fest") && entry.Town == town.NameDe);
        string own = GetCelebrationDate(details) is uint date ? L.F($"bei Ankündigung heute am {FormatFutureDate(date)}") : L.T("Vorlauf nicht lesbar");
        return planned is null ? own : L.F($"angekündigt für den {FormatFutureDate(planned.TimeRaw)} von {planned.Detail}");
    }

    private void UpdateCelebration(TownSnapshot town, TownDetails details)
    {
        WorldEvent? planned = _world?.Events?.FirstOrDefault(entry => entry.Kind == L.T("Fest") && entry.Town == town.NameDe && entry.ConcernsPlayer);
        if (planned is null || _world?.PlayerStanding is not MerchantStanding standing)
        {
            CelebrationRows = Array.Empty<InfoRow>();
            return;
        }

        CultureInfo culture = CultureInfo.CurrentCulture;
        int guests = CelebrationCalculator.GetGuests(town.CitizensTotal, standing.Reputation[town.ArrayIndex]);
        CelebrationHeader = L.F($"Waren für dein Fest am {GameTime.FormatDate(planned.TimeRaw)} (etwa {guests.ToString("N0", culture)} Gäste)");
        CelebrationRows = CelebrationCalculator.GetDemand(guests, details.HasFamine)
            .Select(entry =>
            {
                GoodInfo good = GameDefinitions.Goods[(int)entry.Good];
                double stock = (details.Flows?.OwnStock[(int)entry.Good] ?? 0) / (double)good.ScalingFactor;
                return new InfoRow(good.NameDe,
                    L.F($"{entry.Amount.ToString("N0", culture)} {good.Unit} (im Kontor: {Math.Floor(stock).ToString("N0", culture)})"), stock < entry.Amount);
            })
            .Append(CreateReputationRow(details, guests))
            .ToList();
    }

    private static InfoRow CreateReputationRow(TownDetails? details, int guests)
    {
        if (details?.Flows is not MerchantGoodFlows flows)
            return new InfoRow(L.T("Ansehen"), L.T("bis zu +1,5"));
        int count = CelebrationCalculator.CountSufficientGoods(flows.OwnStock, guests);
        double reputation = CelebrationCalculator.GetReputation(count);
        return new InfoRow(L.T("Ansehen mit dem heutigen Kontorbestand"),
            L.F($"{reputation.ToString("+0.0;-0.0", CultureInfo.CurrentCulture)} ({count} von 6 Waren reichen)"), reputation < 1.5);
    }

    // Landesfürst -------------------------------------------------------------------------

    private IReadOnlyList<InfoRow> BuildPrinceRows(TownSnapshot town, TownDetails details)
    {
        if (details.Prince is not PrinceInfo prince || _world is null)
            return new[] { new InfoRow(L.T("Landesfürst"), L.T("nicht lesbar")) };

        CultureInfo culture = CultureInfo.CurrentCulture;
        string Good(GoodId good) => GameDefinitions.Goods[(int)good].NameDe;
        string Price(GoodId good, int price) => L.F($"{Good(good)}: {price.ToString("N0", culture)} je {GameDefinitions.Goods[(int)good].Unit}");

        // Während einer Belagerung ruht der Handel mit dem Landesfürsten.
        if (details.Siege is SiegeInfo siege)
            return BuildSiegeRows(siege, town);

        var rows = new List<InfoRow>();
        rows.Add(new InfoRow(L.T("Kauft diesen Monat"), prince.Goods.Count == 0
            ? L.T("nichts")
            : string.Join("\n", prince.Goods.Select(good =>
                Price(good, PrinceCalculator.GetSalePrice(good, town.ArrayIndex, _currentMonth, _currentYear))))));

        if (PrinceCalculator.GetContractGood(prince, town.ArrayIndex, _currentMonth) is GoodId offer)
        {
            GoodInfo good = GameDefinitions.Goods[(int)offer];
            (int smallest, int largest) = PrinceCalculator.GetContractAmounts(offer);
            rows.Add(new InfoRow(L.T("Angebotener Liefervertrag"),
                Price(offer, PrinceCalculator.GetContractPrice(offer, town.ArrayIndex, _currentMonth, _currentYear))
                + L.F($", {smallest} bis {largest} {good.Unit} je Lieferung, 6 Lieferungen am 7. und 21.")));
        }
        else
        {
            rows.Add(new InfoRow(L.T("Angebotener Liefervertrag"), L.T("keiner (nur für Waren, die er drei Monate in Folge sucht)")));
        }

        if (prince.Contracts is null)
            rows.Add(new InfoRow(L.T("Laufende Lieferverträge"), L.T("nicht lesbar")));
        foreach (PrinceContract contract in prince.Contracts ?? Array.Empty<PrinceContract>())
        {
            GoodInfo good = GameDefinitions.Goods[(int)contract.Good];
            rows.Add(new InfoRow(L.F($"Vertrag von {(contract.IsPlayer ? L.T("dir") : contract.MerchantName ?? L.T("Unbekannt"))}"),
                L.F($"{contract.Amount.ToString("N0", culture)} {good.Unit} {good.NameDe} zu {contract.UnitPrice.ToString("N0", culture)}, noch {contract.RemainingDeliveries} Lieferungen"),
                contract.IsPlayer));
        }

        return rows;
    }

    private InfoRow FormatFavor(TownSnapshot town, PrinceInfo prince, WorldInfo world)
    {
        if (!prince.IsRelevant)
            return new InfoRow(L.T("Wohlwollen derzeit ohne Bedeutung"), L.T("Er bedrängt die Stadt nicht."));

        string level = $"{PrinceCalculator.GetLevelName(prince.Favor)} ({PrinceCalculator.GetPercent(prince.Favor)}%)";
        if (world.Difficulty is not int difficulty)
            return new InfoRow(L.F($"Wohlwollen {level}"), L.T("Der Schwierigkeitsgrad ist nicht lesbar, deshalb fehlt eine Vorhersage."), prince.Favor < 0x1000);

        int loss = PrinceCalculator.GetDailyLoss(town.CitizensTotal, difficulty);
        uint siege = PrinceCalculator.GetEarliestSiege(prince, town.ArrayIndex, town.CitizensTotal, difficulty, world.CurrentTimeRaw);
        int gift = PrinceCalculator.GetGiftFor(30 * loss);
        return new InfoRow(L.F($"Wohlwollen {level}"),
            L.F($"Es sinkt täglich. Ohne Geschenke droht ab {FormatFutureDate(siege)} eine Belagerung. ")
            + L.F($"Rund {gift.ToString("N0", CultureInfo.CurrentCulture)} Goldstücke Geschenk verschieben sie um etwa 30 Tage; Warenlieferungen helfen ebenso."),
            siege - world.CurrentTimeRaw < SiegeWarningDays * GameTime.UnitsPerDay);
    }

    // Wahl und Stadtrat -------------------------------------------------------------------

    private void UpdateElection(TownDetails details)
    {
        if (!details.HasCouncil || _world is not WorldInfo world || details.CouncillorNames.Length < 4)
        {
            ElectionRows = Array.Empty<ElectionRow>();
            ElectionText = L.T("In Kontor- und Faktoreistädten wird nicht gewählt; der Bürgermeister bleibt im Amt.");
            return;
        }

        ElectionRows = ElectionForecast
            .Predict(details.ElectionMerchants, details.CouncillorNames, details.CouncillorBribedBy, world.CurrentTimeRaw)
            .Select((result, index) => new ElectionRow(
                index + 1, result.Name + (result.IsPlayer ? L.T(" (du)") : string.Empty), result.Votes,
                $"{result.Percent.ToString("0.0", CultureInfo.CurrentCulture)}%", result.IsPlayer))
            .ToList();
        ElectionText = L.F($"Nächste Wahl: {FormatElection(details)}. So ginge sie aus, wenn sie jetzt stattfände. ")
            + L.T("Es zählen Ansehen und bestochene Ratsherren; ohne Händler unter den Bewerbern entscheidet auch der Zufall.");
    }

    private void UpdateAldermanElection(WorldInfo world)
    {
        if (world.AldermanElection is not AldermanElection election)
        {
            AldermanRows = Array.Empty<AldermanRow>();
            AldermanText = L.T("nicht lesbar");
            return;
        }

        AldermanOutcome outcome = AldermanForecast.Predict(election);
        AldermanRows = outcome.Candidates
            .Select((entry, index) => new AldermanRow(
                index + 1, entry.Name + (entry.IsPlayer ? L.T(" (du)") : string.Empty), entry.Town, entry.Votes,
                outcome.OwnVotes > 0 ? (entry.Votes + outcome.OwnVotes).ToString(CultureInfo.CurrentCulture) : "—", entry.IsPlayer))
            .ToList();

        string text = L.F($"Nächste Wahl: {FormatFutureDate(world.AldermanElectionRaw)}. So ginge sie aus, wenn sie jetzt stattfände. ")
            + L.T("Bei Händlern zählt das Ansehen in der ganzen Hanse, bei Ratsherren die Größe ihrer Stadt. ");
        if (outcome.OwnVotes > 0)
            text += L.F($"Deine {outcome.OwnVotes} Stimmen (mit den von dir bestochenen Ratsherren) zählen nur, wenn du selbst abstimmst; die letzte Spalte zeigt das Ergebnis für den, den du wählst. ");
        AldermanText = text + (outcome.Obstacle switch
        {
            AldermanObstacle.NoCouncil => L.T("Du bist kein Bewerber: Deine Heimatstadt hat keinen Rat."),
            AldermanObstacle.TooFewTasks => L.F($"Du bist kein Bewerber: Dir fehlen erfüllte Hanseaufträge ({outcome.PlayerTasks} von {MerchantStanding.AldermanTasksForCandidacy})."),
            AldermanObstacle.LowReputation => L.F($"Du bist kein Bewerber: Dein Ansehen in der Hanse beträgt {outcome.PlayerScore}, nötig sind mindestens {outcome.RequiredScore}. ")
                + L.T("Handel, Spenden und Feste in allen Städten zählen zusammen."),
            _ => world.AldermanElection.Merchants.Any(merchant => merchant.IsPlayer) ? L.F($"Dein Ansehen in der Hanse: {outcome.PlayerScore}.") : string.Empty
        });
    }

    private IReadOnlyList<InfoRow> BuildBathHouseRows(TownDetails details)
    {
        if (details.BathHouse is not BathHouseInfo bath || _world is not WorldInfo world)
            return Array.Empty<InfoRow>();
        if (bath.IsDrawDue(world.CurrentTimeRaw))
            return new[] { new InfoRow(L.T("Neuer Besuch lohnt"), L.T("jetzt")) };

        string present = string.Join(", ", bath.Councillors.Select(index => details.CouncillorNames.ElementAtOrDefault(index)));
        return new[]
        {
            new InfoRow(L.T("Zurzeit da"), present.Length > 0 ? present : L.T("niemand"), present.Length > 0),
            new InfoRow(L.T("Neuer Besuch lohnt"), L.F($"ab {GameTime.FormatArrival(bath.NextDrawTimeRaw, world.CurrentTimeRaw)}"))
        };
    }

    /// <summary>Kurzfassung für Listen: ob gerade Ratsherren baden, sonst wann neu ausgelost wird.</summary>
    private static string DescribeBathHouse(TownDetails details, uint currentTime) => details.BathHouse switch
    {
        null => "—",
        var bath when bath.IsDrawDue(currentTime) => L.T("jetzt"),
        { Councillors.Count: > 0 } bath => bath.Councillors.Count == 1 ? L.T("1 Ratsherr da") : L.F($"{bath.Councillors.Count} Ratsherren da"),
        var bath => L.F($"in {((bath.NextDrawTimeRaw - currentTime) / (double)GameTime.UnitsPerDay).ToString("0.0", CultureInfo.CurrentCulture)} Tagen")
    };

    private void UpdateCouncil(TownSnapshot town, TownDetails details)
    {
        if (!details.HasCouncil || _world is not WorldInfo world || details.Garrison is not GarrisonInfo garrison)
        {
            CouncilRows = Array.Empty<CouncilRow>();
            CouncilText = L.T("In dieser Stadt gibt es keinen Stadtrat.");
            return;
        }

        CultureInfo culture = CultureInfo.CurrentCulture;
        CouncilSituation council = GetCouncilSituation(town, details, world, garrison);
        int available = CouncilForecast.Councillors - council.OwnBribes - council.OtherBribes;
        var rows = new List<CouncilRow>();

        IReadOnlyList<WallRing> rings = details.WallRings ?? Array.Empty<WallRing>();
        if (rings.Any(ring => !ring.IsComplete))
            rows.Add(new CouncilRow(L.T("Stadtmauer ausbauen"), L.T("nicht möglich"), L.T("Es wird schon gebaut.")));
        else if (details.WallLevel >= 3)
            rows.Add(new CouncilRow(L.T("Stadtmauer ausbauen"), L.T("nicht möglich"), L.T("vollständig")));
        else
            AddDecision(L.F($"Stadtmauer auf Stufe {details.WallLevel + 1} ausbauen"), CouncilPetition.Wall, 0);

        if (garrison.Total < garrison.ApprovedSize)
            rows.Add(new CouncilRow(L.T("Stadtwache vergrößern"), L.T("nicht möglich"), L.F($"erst wenn alle {garrison.ApprovedSize} genehmigten Plätze besetzt sind")));
        else
            AddDecision(L.F($"Stadtwache auf {garrison.ApprovedSize + 10} vergrößern"), CouncilPetition.Militia, garrison.ApprovedSize);

        AddLimit(L.T("Kopfsteuer erhöhen"), CouncilPetition.HeadTax, details.HeadTaxPercent + 1, HighestHeadTax, 1, value => L.F($"bis {value}%"));
        if (details.HeadTaxPercent > 0)
            AddDecision(L.T("Kopfsteuer senken"), CouncilPetition.HeadTax, details.HeadTaxPercent - 1);
        AddLimit(L.T("Sondersteuer erheben"), CouncilPetition.ExtraTax, ExtraTaxStep, HighestExtraTax, ExtraTaxStep,
            value => L.F($"bis {value.ToString("N0", culture)}{(value == HighestExtraTax ? L.T(" und mehr") : string.Empty)}"));
        CouncilRows = rows;

        List<WorldEvent> sessions = (world.Events ?? Array.Empty<WorldEvent>())
            .Where(entry => entry.Kind == L.T("Eldermannwahl") || entry.Kind == L.T("Sitzung des Hanserats")
                || (entry.Kind == L.T("Sitzung des Stadtrats") && entry.Town == town.NameDe))
            .ToList();
        uint vote = CouncilForecast.GetVoteTime(world.CurrentTimeRaw, sessions.Select(entry => entry.TimeRaw));
        string pending = string.Join(", ", sessions.Where(entry => entry.Kind == L.T("Sitzung des Stadtrats"))
            .Select(entry => $"{GameTime.FormatDate(entry.TimeRaw)} ({entry.Detail})"));
        CouncilText = L.F($"Über einen heute gestellten Antrag wird am {GameTime.FormatDate(vote)} abgestimmt. ")
            + L.F($"Ratsherren: {string.Join(", ", details.CouncillorNames)}")
            + (council.OwnBribes > 0 ? L.F($"; davon {council.OwnBribes} von dir bestochen") : string.Empty)
            + (council.OtherBribes > 0 ? L.F($"; {council.OtherBribes} von Gegnern bestochen") : string.Empty) + "."
            + (CouncilForecast.GetOwnVotes(council.PlayerRank) switch
            {
                0 => L.T(" Anträge stellen und abstimmen darfst du hier erst ab dem Rang Ratsherr."),
                1 => L.T(" Deine Stimme ist mitgezählt. Sie und die bestochenen Ratsherren zählen nur, wenn du in der Sitzung selbst abstimmst."),
                int votes => L.F($" Deine {votes} Stimmen sind mitgezählt. Sie und die bestochenen Ratsherren zählen nur, wenn du in der Sitzung selbst abstimmst.")
            })
            + (pending.Length > 0 ? L.F($" Bereits angesetzt: {pending}.") : string.Empty);

        void AddDecision(string name, CouncilPetition petition, int value)
        {
            (int yes, int no) = CouncilForecast.CountVotes(council, petition, value, 0);
            int? bribes = CouncilForecast.GetRequiredBribes(council, petition, value);
            rows.Add(new CouncilRow(name,
                L.F($"{(yes > no ? L.T("Annahme") : L.T("Ablehnung"))} ({yes} zu {no})"),
                bribes switch { 0 => L.T("nicht nötig"), null => L.T("reicht auch mit allen nicht"), 1 => L.T("Annahme ab 1 Ratsherrn"), _ => L.F($"Annahme ab {bribes} Ratsherren") },
                yes > no ? CellMark.Good : CellMark.Bad));
        }

        void AddLimit(string name, CouncilPetition petition, int from, int to, int step, Func<int, string> format)
        {
            int? plain = CouncilForecast.GetHighestAccepted(council, petition, 0, from, to, step);
            int? bribed = available > 0 ? CouncilForecast.GetHighestAccepted(council, petition, available, from, to, step) : plain;
            rows.Add(new CouncilRow(name,
                plain is int value ? L.F($"Annahme {format(value)}") : L.T("Ablehnung"),
                available == 0 ? L.T("niemand mehr bestechlich") : bribed is int limit ? L.F($"{format(limit)} mit {available} Ratsherren") : L.T("reicht auch mit allen nicht"),
                plain is null ? CellMark.Bad : CellMark.Good));
        }
    }

    private static CouncilSituation GetCouncilSituation(TownSnapshot town, TownDetails details, WorldInfo world, GarrisonInfo garrison)
    {
        // Eine Sondersteuer der letzten 84 Tage wird auf die neue angerechnet.
        bool isRecentTax = details.LastExtraTax > 0 && details.LastExtraTaxTimeRaw + 84 * GameTime.UnitsPerDay > world.CurrentTimeRaw;
        return new CouncilSituation(
            town.CitizensTotal,
            details.IsBesieged,
            world.PlayerStanding is MerchantStanding standing && town.ArrayIndex < standing.Rank.Length ? standing.Rank[town.ArrayIndex] : 0,
            details.CouncillorBribedBy.Count(id => id is not null && id == world.PlayerIndex),
            details.CouncillorBribedBy.Count(id => id is not null && id != world.PlayerIndex),
            details.HasOpenWallParts,
            details.RoadConnections >= details.RoadConnectionsTotal,
            details.StreetsTotal > 0 ? details.StreetsBuilt * 100 / details.StreetsTotal : 100,
            garrison.ApprovedSize,
            details.HeadTaxPercent,
            isRecentTax ? details.LastExtraTax : 0);
    }

    // Garnison und Waffenschmied ----------------------------------------------------------

    private IReadOnlyList<InfoRow> BuildGarrisonRows(TownSnapshot town, TownDetails details)
    {
        if (details.Garrison is not GarrisonInfo garrison || _world is not WorldInfo world)
            return new[] { new InfoRow(L.T("Garnison"), L.T("nicht lesbar")) };

        CultureInfo culture = CultureInfo.CurrentCulture;
        var rows = new List<InfoRow>
        {
            new(L.T("Garnison"), L.F($"{garrison.Total} von {garrison.ApprovedSize} genehmigten Männern"), garrison.Total < garrison.ApprovedSize)
        };
        for (int kind = 0; kind < GarrisonInfo.Names.Length; kind++)
        {
            rows.Add(new InfoRow(GarrisonInfo.Names[kind],
                garrison.InService[kind] + (garrison.InTraining[kind] > 0 ? L.F($" (+ {garrison.InTraining[kind]} in Ausbildung)") : string.Empty)));
        }
        rows.Add(new InfoRow(L.T("Sold je Woche"), L.F($"{(7 * garrison.DailyCost).ToString("N0", culture)} Goldstücke aus der Stadtkasse")));
        rows.Add(new InfoRow(L.T("Größte erreichbare Garnison"), details.HasCouncil
            ? L.F($"{CouncilForecast.GetReachableMilitia(GetCouncilSituation(town, details, world, garrison))} Mann stimmt der Rat ohne Bestechung zu. ")
                + L.T("Eine feste Obergrenze kennt das Spiel nicht; die Zustimmung hängt von der Einwohnerzahl ab.")
            : L.T("In dieser Stadt gibt es keinen Rat, der eine Vergrößerung beschließen könnte.")));
        return rows;
    }

    private static IReadOnlyList<InfoRow> BuildWeaponRows(TownSnapshot town, TownDetails details)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        return ShipWeapons.Names
            .Select((name, index) => new InfoRow(name.Plural, details.WeaponsmithStock[index].ToString("N0", culture)))
            .Append(new InfoRow(L.T("Entermesser"), details.CutlassStock.ToString("N0", culture)))
            .Concat(GameDefinitions.Goods.Skip(20).Select(weapon =>
                new InfoRow(weapon.NameDe, Math.Floor(town.GetGoodQuantity(weapon.Id)).ToString("N0", culture))))
            .Append(new InfoRow(L.T("Waffenschmied"), (details.WeaponsmithLacksMaterials, details.WeaponsmithLacksWorkers) switch
            {
                (true, true) => L.T("steht still: Rohstoffe und Arbeiter fehlen"),
                (true, false) => L.T("Rohstoffe fehlen"),
                (false, true) => L.T("Arbeiter fehlen"),
                _ => L.T("arbeitet")
            } + (details.WeaponsmithPreference is GoodId preferred ? L.F($", bevorzugt {GameDefinitions.Goods[(int)preferred].NameDe}") : string.Empty)))
            .ToList();
    }

    // Kredite und Firmenanteile -----------------------------------------------------------

    private void UpdateFinance(GameSnapshot snapshot)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        if (_world is not WorldInfo world || world.PlayerCredit is not PlayerCredit credit)
        {
            CreditRows = new[] { new InfoRow(L.T("Kredite"), L.T("nicht lesbar")) };
            LoanRows = Array.Empty<LoanRow>();
            BorrowRows = Array.Empty<LoanOfferRow>();
            _allLendRows = Array.Empty<LendRow>();
            ApplyLendFilter();
            UpdateOpenLoan(null);
            ShareRows = Array.Empty<ShareRow>();
            return;
        }

        IReadOnlyList<LoanInfo> loans = world.Loans ?? Array.Empty<LoanInfo>();
        bool canBorrow = !credit.HasBadPaymentMoral && credit.FreeLimit >= LoanOfferCalculator.SmallestLimit;
        CreditRows = new InfoRow[]
        {
            new(L.T("Firmenwert"), credit.CompanyValue.ToString("N0", culture)),
            new(L.T("Schulden"), credit.Debts.ToString("N0", culture), credit.Debts > 0),
            new(L.T("Freier Kreditrahmen"), canBorrow
                ? L.F($"{credit.FreeLimit.ToString("N0", culture)} (halber Firmenwert abzüglich Schulden)")
                : L.T("Du bekommst derzeit keinen Kredit."), !canBorrow),
            new(L.T("Vergeben und aufgenommen"), world.Loans is null
                ? L.T("nicht lesbar")
                : L.F($"{loans.Count(loan => loan.IsGranted)} vergeben ({loans.Where(loan => loan.IsGranted).Sum(loan => (long)loan.Repayment).ToString("N0", culture)} stehen aus), ")
                    + L.F($"{loans.Count(loan => !loan.IsGranted)} aufgenommen ({loans.Where(loan => !loan.IsGranted).Sum(loan => (long)loan.Repayment).ToString("N0", culture)} zu zahlen)"))
        };
        LoanRows = loans
            .Select(loan => new LoanRow(
                loan.IsGranted ? L.T("vergeben") : L.T("aufgenommen"), loan.PartnerName,
                loan.PartnerRank is byte rank ? MerchantRank.GetName(rank) : string.Empty,
                loan.Town, loan.Repayment, GameTime.FormatDate(loan.GrantedRaw), FormatFutureDate(loan.DueRaw), FormatDefault(loan),
                loan.SeizureValue is int value
                    ? FormatSeizure(value, loan.PartnerRank ?? 0, snapshot.Towns.FirstOrDefault(town => town.NameDe == loan.Town) is TownSnapshot town ? world.GetTown(town.ArrayIndex) : null)
                    : "—",
                loan is { IsGranted: true, WillDefault: true } ? CellMark.Bad : CellMark.None))
            .ToList();

        var borrow = new List<LoanOfferRow>();
        var lend = new List<LendRow>();
        foreach (TownSnapshot town in snapshot.Towns.OrderBy(town => town.NameDe, StringComparer.CurrentCulture))
        {
            if (world.GetTown(town.ArrayIndex) is not TownDetails details)
                continue;
            double reputation = world.PlayerStanding is MerchantStanding standing && town.ArrayIndex < standing.Reputation.Length
                ? standing.Reputation[town.ArrayIndex] : 0;
            foreach (LoanOffer offer in canBorrow ? details.BorrowOffers : Array.Empty<LoanOffer>())
            {
                int amount = LoanOfferCalculator.GetBorrowAmount(offer, credit);
                int interest = LoanOfferCalculator.GetBorrowInterest(offer.Weeks, amount, reputation);
                borrow.Add(new LoanOfferRow(town.NameDe, offer.PersonName, MerchantRank.GetName(offer.Rank), offer.Weeks, amount,
                    interest / 10.0, LoanOfferCalculator.GetRepayment(amount, offer.Weeks, interest)));
            }
            // Verleihen kann man in jeder Stadt; das Spiel verlangt nur den Betrag in bar (Spielcode 0x005B5E90, 0x00539DC0).
            lend.AddRange(details.LendOffers.Select(offer => new LendRow(town.NameDe, offer.PersonName, MerchantRank.GetName(offer.Rank),
                offer.Weeks, offer.BaseAmount, LoanOfferCalculator.GetLendLevels(offer), FormatShipChances(offer, details), GetShipChance(offer))));
        }
        BorrowRows = borrow;
        _allLendRows = lend;
        ApplyLendFilter();
        UpdateOpenLoan(world);
        ShareRows = BuildShareRows(world);
    }

    /// <summary>Wahrscheinlichkeit in Prozent, bei der höchsten Zinsstufe und einem Ausfall ein Schiff zu pfänden.</summary>
    private static double GetShipChance(LoanOffer offer)
    {
        LendLevel level = LoanOfferCalculator.GetLendLevels(offer)[^1];
        (double snaikka, double crayer) = LoanSeizure.GetShipChances(level.Repayment);
        return level.Risk > 0 ? snaikka + crayer : 0;
    }

    /// <summary>Was es bei der höchsten Zinsstufe und einem Ausfall gibt, das Wahrscheinlichste zuerst.</summary>
    private static string FormatShipChances(LoanOffer offer, TownDetails details)
    {
        LendLevel level = LoanOfferCalculator.GetLendLevels(offer)[^1];
        if (level.Risk is not > 0)
            return L.T("fällt nicht aus");
        (double snaikka, double crayer) = LoanSeizure.GetShipChances(level.Repayment);
        return string.Join("\n", new (double Chance, string Name)[]
            {
                (crayer, FormatShip(SeizedShip.Crayer, details)), (snaikka, FormatShip(SeizedShip.Snaikka, details)),
                (100 - snaikka - crayer, L.T("kein Schiff"))
            }
            .Where(entry => entry.Chance > 0.001).OrderByDescending(entry => entry.Chance)
            .Select(entry => $"{entry.Name}: {Math.Clamp(Math.Round(entry.Chance), 1, entry.Chance < 99.999 ? 99 : 100)}%"));
    }

    /// <summary>Schiffe, die bei höchster Zinsstufe und einem Ausfall möglich sind, das wahrscheinlichere zuerst; leer, wenn keins.</summary>
    private static string FormatPossibleShips(LoanOffer offer, TownDetails details)
    {
        if (GetShipChance(offer) <= 0 || details.SeizedShipQuality is not SeizedShipQuality quality)
            return string.Empty;
        (double snaikka, double crayer) = LoanSeizure.GetShipChances(LoanOfferCalculator.GetLendLevels(offer)[^1].Repayment);
        int snaikkaBarrels = 10 * LoanSeizure.GetCapacity(SeizedShip.Snaikka, quality), crayerBarrels = 10 * LoanSeizure.GetCapacity(SeizedShip.Crayer, quality);
        if (crayer <= 0)
            return L.F($"{L.T("Schnigge")}, {snaikkaBarrels} Fass Laderaum möglich.");
        if (snaikka <= 0)
            return L.F($"{L.T("Kraier")}, {crayerBarrels} Fass Laderaum möglich.");
        return crayer > snaikka
            ? L.F($"{L.T("Kraier")}, {crayerBarrels} Fass oder {L.T("Schnigge")}, {snaikkaBarrels} Fass Laderaum möglich.")
            : L.F($"{L.T("Schnigge")}, {snaikkaBarrels} Fass oder {L.T("Kraier")}, {crayerBarrels} Fass Laderaum möglich.");
    }

    private static string FormatShip(SeizedShip ship, TownDetails? details)
    {
        string name = ship == SeizedShip.Crayer ? L.T("Kraier") : L.T("Schnigge");
        return details?.SeizedShipQuality is SeizedShipQuality quality ? L.F($"{name} ({10 * LoanSeizure.GetCapacity(ship, quality)} Fass)") : name;
    }

    private void UpdateOpenLoan(WorldInfo? world)
    {
        OpenLoanOffer? open = world?.OpenLoanOffer;
        if (open is null)
        {
            OpenLoanText = L.T("Öffne im Spiel im Kreditbüro ein Kreditgesuch: Dann steht hier, ob der Kredit ausfällt und was du pfänden kannst. Das Spiel würfelt das vor dem Vergeben aus, und bei jeder Änderung der Zinsstufe neu.");
            return;
        }

        CultureInfo culture = CultureInfo.CurrentCulture;
        string loan = L.F($"Jetzt im Kreditbüro: {open.Offer.PersonName}, Zins {LoanOfferCalculator.InterestLevels[open.Level].Name}, Rückzahlung {open.Repayment.ToString("N0", culture)}.");
        OpenLoanText = loan + " " + (open.SeizureValue is int value
            ? L.F($"Fällt aus. Bei Pfändung: {FormatSeizure(value, open.Offer.Rank, world!.GetTown(open.TownIndex))}.")
            : L.T("Wird zurückgezahlt."));
    }

    private static string FormatSeizure(int value, int rank, TownDetails? details)
    {
        string goods = string.Join(", ", LoanSeizure.GetGoods(rank).Select(good => GameDefinitions.Goods[(int)good].NameDe));
        string rest = LoanSeizure.GetRest(value).ToString("N0", CultureInfo.CurrentCulture);
        SeizedShip ship = LoanSeizure.GetShip(value);
        return ship == SeizedShip.None
            ? L.F($"kein Schiff, Waren für {rest} (zwei von: {goods})")
            : L.F($"{FormatShip(ship, details)}, dazu Waren für {rest} (zwei von: {goods})");
    }

    /// <summary>Welche Rückzahlung für ein gepfändetes Schiff nötig ist.</summary>
    public string SeizureText { get; } = CreateSeizureText();

    private static string CreateSeizureText()
    {
        (int snaikka, int certainSnaikka) = LoanSeizure.GetRepayments(LoanSeizure.SnaikkaValue);
        (int crayer, int certainCrayer) = LoanSeizure.GetRepayments(LoanSeizure.CrayerValue);
        return L.F($"Zahlt der Schuldner nicht, bringt eine Pfändung 50 bis 80% der Rückzahlung. Ein Schiff ist ab {snaikka:N0} Rückzahlung möglich und ab {certainSnaikka:N0} sicher, ein Kraier statt einer Schnigge ab {crayer:N0} möglich und ab {certainCrayer:N0} sicher.");
    }

    private static string FormatDefault(LoanInfo loan)
    {
        if (!loan.IsGranted || loan.WillDefault is not bool willDefault)
            return "—";
        if (loan.IsOverdue)
            return L.T("nicht gezahlt – Pfändung nur bis zu diesem Tag");
        if (willDefault)
            return L.T("100% – fällt sicher aus");
        double risk = loan.PartnerRank is byte rank && rank < LoanCalculator.SafeRepayments.Length ? LoanCalculator.GetDefaultRisk(rank, loan.Repayment) : 0;
        return risk > 0 ? L.F($"0% (beim Vergeben {risk.ToString("0.#", CultureInfo.CurrentCulture)}%)") : "0%";
    }

    private IReadOnlyList<ShareRow> BuildShareRows(WorldInfo world)
    {
        if (world.Shares is null || world.PlayerIndex is not int player || world.PlayerCredit is not PlayerCredit credit)
            return Array.Empty<ShareRow>();

        List<ShareRow> rows = world.Shares
            .Select(share =>
            {
                bool isOwnHolding = share.HolderIndex == player, isOnMarket = share.HolderIndex is null;
                (string offer, int? price) = share.TradablePercent <= 0 ? (L.T("derzeit nichts"), null)
                    : isOnMarket ? (L.F($"{share.TradablePercent}% kaufen"), ShareCalculator.GetBuyPrice(share.TradablePercent, share.CompanyValue))
                    : isOwnHolding ? (L.F($"{share.TradablePercent}% verkaufen"), ShareCalculator.GetSellPrice(share.TradablePercent, share.CompanyValue))
                    : (L.T("derzeit nichts"), (int?)null);
                return new ShareRow(
                    share.Company + (share.CompanyIndex == player ? L.T(" (du)") : string.Empty), share.CompanyValue, share.Percent,
                    isOnMarket ? L.T("am Markt") : isOwnHolding ? L.T("du") : share.Holder!, offer, price, FormatFutureDate(share.DividendRaw));
            })
            .ToList();

        (int ownPercent, int offered) = GetOwnShares(world.Shares, player, world.CurrentTimeRaw);
        rows.Insert(0, new ShareRow(L.T("Eigene Firma"), credit.CompanyValue, ownPercent, L.T("du"),
            offered > 0 ? L.F($"{offered}% verkaufen") : ownPercent <= 55 ? L.T("nichts, 55% musst du behalten") : L.T("derzeit nichts"),
            offered > 0 ? ShareCalculator.GetOwnCompanyPrice(offered, credit.CompanyValue) : null, string.Empty));
        return rows;
    }

    /// <summary>Eigener Anteil an der eigenen Firma und wie viel davon gerade verkäuflich ist, in Prozent.</summary>
    private static (int Percent, int Offered) GetOwnShares(IReadOnlyList<ShareInfo> shares, int player, uint now)
    {
        List<ShareInfo> sold = shares.Where(share => share.CompanyIndex == player).ToList();
        int percent = 100 - sold.Sum(share => share.Percent);
        return (percent, ShareCalculator.GetOwnCompanyOffer(percent, sold.Count == 0 ? 0 : sold.Max(share => share.LastSaleRaw), now));
    }

    private sealed record ShareOffer(string Company, int Percent, int Price, bool IsSale);

    /// <summary>Was sich jetzt verkaufen lässt, und eigene Firmenanteile, die am Markt liegen und zurückgekauft werden können.</summary>
    private static IEnumerable<ShareOffer> GetShareOffers(WorldInfo world)
    {
        if (world.Shares is null || world.PlayerIndex is not int player || world.PlayerCredit is not PlayerCredit credit)
            yield break;
        int offered = GetOwnShares(world.Shares, player, world.CurrentTimeRaw).Offered;
        if (offered > 0)
            yield return new ShareOffer(L.T("Eigene Firma"), offered, ShareCalculator.GetOwnCompanyPrice(offered, credit.CompanyValue), true);
        foreach (ShareInfo share in world.Shares.Where(share => share.TradablePercent > 0))
        {
            if (share.HolderIndex == player)
                yield return new ShareOffer(share.Company, share.TradablePercent, ShareCalculator.GetSellPrice(share.TradablePercent, share.CompanyValue), true);
            else if (share.HolderIndex is null && share.CompanyIndex == player)
                yield return new ShareOffer(L.T("Eigene Firma"), share.TradablePercent, ShareCalculator.GetBuyPrice(share.TradablePercent, share.CompanyValue), false);
        }
    }
}

public sealed record AlmsRow(string Food, string Generous, string Lavish);

/// <param name="WithOwnVotes">Stimmen, wenn der Spieler diesen Bewerber wählt.</param>
public sealed record AldermanRow(int Place, string Name, string Town, int Votes, string WithOwnVotes, bool IsPlayer);

public sealed record ElectionRow(int Place, string Name, int Votes, string Percent, bool IsPlayer);

public sealed record CouncilRow(string Petition, string WithoutBribes, string WithBribes, CellMark Mark = CellMark.None);

public sealed record LoanRow(string Kind, string Partner, string Rank, string Town, int Repayment, string Granted, string Due, string Default, string Seizure, CellMark Mark);

public sealed record LoanOfferRow(
    string Town, string Person, string Rank, int Weeks, int Amount, double InterestPercent, int Repayment)
{
    public int Interest => Repayment - Amount;
}

/// <summary>Kreditgesuch mit allen wählbaren Zinsstufen.</summary>
public sealed record LendRow(string Town, string Person, string Rank, int Weeks, int Amount, IReadOnlyList<LendLevel> Levels, string Ship, double ShipChance);

public sealed record ShareRow(string Company, int CompanyValue, int Percent, string Holder, string Offer, int? Price, string Dividend);
