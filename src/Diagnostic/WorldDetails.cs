namespace Diagnostic;

// Ausführliche Stadt- und Spielerdaten. Herkunft und Prüfstand der Felder stehen in PROJECT_NOTES.md,
// Abschnitt 3.L „Spielwissen vom 27.12.2026“; soweit dort nichts anderes steht, stammen sie aus dem Spielcode
// und sind noch nicht mit der Spielanzeige abgeglichen.

/// <summary>Kirche: Ausbaustufe 0 bis 3 und das für den nächsten Ausbau gesammelte Geld.</summary>
public sealed record ChurchInfo(
    int Level, int CollectedMoney, int ExpansionCost, int DaysSinceExpansion, bool IsUnderConstruction,
    int Timber, int IronGoods, int Bricks)
{
    public const int HighestLevel = 3;
    private static readonly int[] BaseCosts = { 20_000, 40_000, 60_000 };
    private static readonly int[] CostPerStep = { 10_000, 15_000, 20_000 };

    public bool IsComplete => Level >= HighestLevel;
    public int MissingMoney => IsComplete ? 0 : Math.Max(0, ExpansionCost - CollectedMoney);

    /// <summary>In den ersten 100 Tagen nach einem Baubeginn nimmt die Kirche keine Spende für den nächsten Ausbau an (Spielcode 0x004FE4C3).</summary>
    public int DaysUntilDonation => IsComplete ? 0 : Math.Max(0, 101 - DaysSinceExpansion);

    public static int GetCost(int level, int step) =>
        level < HighestLevel ? BaseCosts[level] + CostPerStep[level] * step : 0;

    /// <summary>Baustoffe für den Ausbau von dieser Stufe zur nächsten: Holz, Eisenwaren, Ziegel.</summary>
    public static (int Timber, int IronGoods, int Bricks) GetMaterials(int level) =>
        level >= 2 ? (30, 30, 60) : (20, 20, 50);
}

/// <summary>Garnison: Stadtwachen, Bogenschützen, Armbrustschützen und Musketenschützen.</summary>
public sealed record GarrisonInfo(int[] InService, int[] InTraining, int ApprovedSize)
{
    public static readonly string[] Names = { L.T("Stadtwachen"), L.T("Bogenschützen"), L.T("Armbrustschützen"), L.T("Musketenschützen") };
    private static readonly int[] DailyWages = { 33, 26, 40, 46 };

    public int Total => InService.Sum() + InTraining.Sum();
    public int DailyCost => Enumerable.Range(0, 4).Sum(kind => (InService[kind] + InTraining[kind]) * DailyWages[kind]);
}

/// <summary>Ein Mauerring; Stufe 1 ist der innerste. <c>Building</c> und <c>Open</c> fehlen noch.</summary>
public sealed record WallRing(int Level, int Built, int Building, int Open)
{
    /// <summary>Die Stufe gilt im Spiel, sobald das letzte Teil begonnen ist (Spielcode 0x005230D6).</summary>
    public bool IsComplete => Built > 0 && Open == 0;
    public int Percent => Built * 100 / Math.Max(1, Built + Building + Open);
}

/// <summary>Beschäftigte und Plätze eines Betriebstyps, getrennt nach Besitzern.</summary>
public sealed record BusinessWorkforce(
    double OwnCount, int OwnEmployees, int OwnWorkplaces,
    double RivalCount, int RivalEmployees, int RivalWorkplaces, int TownEmployees);

/// <summary>Tägliche Rohmengen je Ware in den Betrieben des Spielers und der übrigen Händler sowie der eigene Vorrat im Kontor.</summary>
public sealed record MerchantGoodFlows(
    int[] OwnConsumption, int[] OwnProduction, int[] RivalConsumption, int[] RivalProduction, int[] OwnStock)
{
    public static readonly MerchantGoodFlows Empty = new(new int[24], new int[24], new int[24], new int[24], new int[24]);
}

/// <summary>Kreditangebot im Kreditbüro.</summary>
public sealed record LoanOffer(string PersonName, byte Rank, int Weeks, int BaseAmount);

/// <summary>Kreditgesuch, das im Spiel gerade zum Vergeben geöffnet ist; das Spiel hat schon ausgewürfelt, ob es ausfällt.</summary>
/// <param name="Level">Zinsstufe 0 bis 4.</param>
/// <param name="SeizureValue">Betrag, den eine Pfändung einbringt; null, wenn der Schuldner zurückzahlt.</param>
public sealed record OpenLoanOffer(int TownIndex, LoanOffer Offer, int Level, int Repayment, int? SeizureValue);

/// <summary>Qualitätsstufe und Zusatzpunkte der Werft für Schnigge und Kraier, auch wenn die Stadt keine Werft hat.</summary>
public sealed record SeizedShipQuality(int SnaikkaLevel, int SnaikkaBonus, int CrayerLevel, int CrayerBonus);

/// <summary>Landesfürst einer Stadt.</summary>
public sealed record PrinceInfo(
    int Favor, bool IsRelevant, uint LastSiegeRaw, IReadOnlyList<GoodId> Goods, IReadOnlyList<int> DemandMonths,
    IReadOnlyList<PrinceContract>? Contracts)
{
    public const int HighestFavor = 0x4FFF;
}

/// <summary>Ware, die täglich von außerhalb der Hanse auf den Markt einer Stadt kommt (Mengen als Rohwerte je Tag).</summary>
public sealed record ImportInfo(GoodId Good, int RawPerDay, int HighestShare, int CurrentShare)
{
    // Das Spiel speichert statt der Ware den Betrieb, der sie herstellt (Tabelle 0x672C2C der englischen Version).
    private static readonly GoodId[] GoodsByBusiness =
    {
        GoodId.Spices, GoodId.Spices, GoodId.Spices, GoodId.Sword, GoodId.Skins, GoodId.Fish, GoodId.Beer, GoodId.IronGoods, GoodId.Honey,
        GoodId.Grain, GoodId.Meat, GoodId.Timber, GoodId.Cloth, GoodId.Salt, GoodId.PigIron, GoodId.Wool, GoodId.Wine, GoodId.Pottery,
        GoodId.Bricks, GoodId.Pitch, GoodId.Hemp
    };

    public static GoodId? GetGood(int business) => business >= 0 && business < GoodsByBusiness.Length ? GoodsByBusiness[business] : null;

    /// <summary>Tagesverbrauch der ganzen Hanse (Rohwert), nach dem sich die Menge richtet.</summary>
    public int HanseRawPerDay { get; init; }

    /// <summary>Menge je Tag beim höchsten Anteil (Rohwert).</summary>
    public int HighestRawPerDay => (int)((long)HanseRawPerDay * HighestShare / ShareUnit);

    /// <summary>True, wenn der Import gedrosselt ist, weil der Markt gut gefüllt ist.</summary>
    // Bei vollem Markt fällt die Menge sofort, der gespeicherte Anteil aber nur langsam.
    public bool IsThrottled => HanseRawPerDay > 0 ? RawPerDay < HighestRawPerDay : CurrentShare < HighestShare;

    private const int ShareUnit = 1024;

    /// <summary>
    /// Marktbestände (Rohwerte), ab denen der Import abnimmt und fast aufhört (Spielcode 0x50FE40). Der zulässige Anteil fällt von
    /// 1024 bei 60 % des Wegs zwischen erster und zweiter Preisschwelle auf 0 bei der dritten; er bremst erst unterhalb des Höchstanteils.
    /// </summary>
    public (int FullUntil, int StopsAt) GetLimits(int[] priceThresholds)
    {
        int first = priceThresholds[(int)Good * 4], stopsAt = priceThresholds[(int)Good * 4 + 2];
        int start = first + (priceThresholds[(int)Good * 4 + 1] - first) * 3 / 5;
        return ((int)(start + (long)(stopsAt - start) * (ShareUnit - HighestShare) / ShareUnit), stopsAt);
    }
}

/// <summary>
/// Nächste Lieferung von Gewürzen aus dem Mittelmeerraum (Terminart 0, Spielcode 0x4DB330). Ziel und Menge stehen seit der vorigen
/// Lieferung fest. Die Menge füllt den Vorrat aller Märkte auf 40 Tagesverbräuche der Hanse auf.
/// </summary>
public sealed record SpiceDelivery(uint TimeRaw, int TownIndex, int RawAmount)
{
    public const int StockDays = 40, ShortestInterval = 10, LongestInterval = 14;
    private const int EntryY = 1500, Destinations = 4;

    public double Barrels => RawAmount / 200.0;

    /// <summary>Mögliche Zielstädte: die vier, die dem südwestlichen Rand der Seekarte am nächsten liegen.</summary>
    public static IReadOnlyList<TownSnapshot> GetDestinations(IEnumerable<TownSnapshot> towns) => towns
        .Where(town => (int)town.Id < SeaMap.TownPositions.Length)
        .OrderBy(town => Math.Pow(SeaMap.TownPositions[(int)town.Id].X, 2) + Math.Pow(EntryY - SeaMap.TownPositions[(int)town.Id].Y, 2))
        .Take(Destinations).ToList();
}

/// <summary>
/// Laufende Belagerung. Truppen und Zustände sind Festkommazahlen mit 16 Nachkommabits: Vor dem Komma steht,
/// womit das Spiel rechnet, dahinter der Zustand des vordersten Soldaten oder Geschützes.
/// </summary>
public sealed record SiegeInfo
{
    /// <summary>Fußsoldaten, Bogen-, Armbrust-, Musketenschützen, Katapulte.</summary>
    public required IReadOnlyList<int> AttackersRaw { get; init; }

    /// <summary>Stadtwachen, Bogen-, Armbrust-, Musketenschützen.</summary>
    public required IReadOnlyList<int> DefendersRaw { get; init; }

    /// <summary>Soldaten in Ausbildung in derselben Reihenfolge; je Art wird höchstens einer pro Woche fertig.</summary>
    public IReadOnlyList<int> InTraining { get; init; } = new int[4];

    /// <summary>Spielzeit beim Lesen; bestimmt, wann die Ausbildung endet.</summary>
    public uint TimeRaw { get; init; }

    public int GateRaw { get; init; }
    public int RamRaw { get; init; }

    /// <summary>Einsatzbereite Geschütztürme am angegriffenen Tor.</summary>
    public int GunsRaw { get; init; }

    /// <summary>Art dieser Geschütze, das beschossene zuerst: true = Kanone, false = Bombarde.</summary>
    public IReadOnlyList<bool> LargeGuns { get; init; } = Array.Empty<bool>();
    public bool HasPitchChute { get; init; }

    /// <summary>Angebrochener Rohwert Pech (0 bis 255).</summary>
    public int PitchRemainder { get; init; }
    public bool IsGateOpen { get; init; }
    public bool HasFallen { get; init; }
    public int StepsToBattle { get; init; }
    public int PlunderSteps { get; init; }

    /// <summary>Dauer des Anmarschs in Kampfschritten; bestimmt den Betrag für den Freikauf mit.</summary>
    public int MarchSteps { get; init; }

    /// <summary>Angebote, die der Landesfürst noch annimmt: 2 vor dem ersten, 1 nach einer Ablehnung, 0 = Verhandlung beendet.</summary>
    public int RansomOffers { get; init; }

    /// <summary>Die Angreifer ziehen bereits ab.</summary>
    public bool IsRetreating { get; init; }

    public int Attackers => AttackersRaw.Sum(raw => raw >> 16);
    public int Defenders => DefendersRaw.Sum(raw => raw >> 16);
    public int Guns => Math.Max(0, GunsRaw >> 16);
    public int GatePercent => GetPercent(GateRaw);
    public int RamPercent => GetPercent(RamRaw);

    /// <summary>Zustand des gerade beschossenen Geschützturms in Prozent.</summary>
    public int GunPercent => (GunsRaw & 0xFFFF) * 100 / 0xFFFF;

    private static int GetPercent(int raw) => (int)(Math.Max(0, raw) * 100L / 65536);
}

/// <summary>Laufender Liefervertrag mit dem Landesfürsten.</summary>
public sealed record PrinceContract(GoodId Good, int RemainingDeliveries, int Amount, int UnitPrice, string? MerchantName, bool IsPlayer);

/// <summary>Kandidat, der bei einer Bürgermeisterwahl jetzt anträte.</summary>
public sealed record ElectionMerchant(int MerchantIndex, string Name, int Reputation, bool IsPlayer);

/// <summary>Angaben, nach denen das Spiel die Bewerber der Eldermannwahl aussucht und die Stimmen verteilt.</summary>
/// <param name="Alderman">Händlernummer des Amtsinhabers; ab der Händlerzahl ein Ratsherr.</param>
/// <param name="AldermanTown">Stadt des Amtsinhabers.</param>
/// <param name="BribedCouncillors">Bestochene Ratsherren aller Städte, gleich von wem.</param>
/// <param name="OwnBribedCouncillors">Davon vom Spieler bestochen.</param>
/// <param name="HumanVoteRanks">Rang in der Heimatstadt je menschlichem Spieler.</param>
/// <param name="PlayerRank">Rang des Spielers in seiner Heimatstadt; null, wenn unbekannt.</param>
public sealed record AldermanElection(
    int Alderman, int AldermanTown, int BribedCouncillors, int OwnBribedCouncillors, IReadOnlyList<int> HumanVoteRanks, int? PlayerRank,
    IReadOnlyList<AldermanTownCandidate> Towns, IReadOnlyList<AldermanMerchant> Merchants);

/// <summary>Stadt mit dem Ratsherrn, den sie zur Eldermannwahl schickt.</summary>
public sealed record AldermanTownCandidate(int Index, string Town, string Candidate, int Citizens, bool HasCouncil, bool HasMerchantMayor);

/// <summary>Händler mit den Angaben, die für eine Bewerbung zählen.</summary>
/// <param name="Score">Ansehen in der ganzen Hanse, wie es das Spiel für die Wahl zusammenzählt.</param>
public sealed record AldermanMerchant(int Index, string Name, string Town, bool HasCouncilTown, int Tasks, int Score, bool IsPlayer);

/// <summary>Vergebener oder aufgenommener Kredit des Spielers.</summary>
/// <param name="WillDefault">Ob der Schuldner nicht zahlt; das Spiel würfelt das schon beim Vergeben aus. Null bei Händlern.</param>
public sealed record LoanInfo(
    bool IsGranted, string PartnerName, byte? PartnerRank, string Town, int Repayment, uint GrantedRaw, uint DueRaw, bool? WillDefault)
{
    /// <summary>Betrag, den eine Pfändung einbringt; null, wenn der Kredit nicht ausfällt.</summary>
    public int? SeizureValue { get; init; }

    /// <summary>Nicht zurückgezahlt; <see cref="DueRaw"/> ist dann die Frist für die Pfändung.</summary>
    public bool IsOverdue { get; init; }
}

/// <summary>Anteil an einer Handelsfirma; ohne Inhaber wird er am Markt angeboten.</summary>
public sealed record ShareInfo(
    int CompanyIndex, string Company, int CompanyValue, int? HolderIndex, string? Holder,
    int Percent, int TradablePercent, uint LastSaleRaw, uint DividendRaw);

/// <summary>Schiff, das ein eigenes Schiff gerade sieht.</summary>
public sealed record SightedShip(ushort ShipIndex, string Name, bool IsPirate, int X, int Y);

/// <summary>Kreditwürdigkeit des Spielers.</summary>
public sealed record PlayerCredit(int CompanyValue, int Debts, bool HasBadPaymentMoral)
{
    public int FreeLimit => CompanyValue / 2 - Debts;
}

/// <summary>Lage der Städte auf der Seekarte (Ansteuerungspunkte aus den Stadtdaten des Spiels) nach Stadt-ID.</summary>
public static class SeaMap
{
    /// <summary>Umrechnung der Seekarte auf das Land-Wasser-Raster des Spiels (640 × 472 Felder).</summary>
    public const double Offset = 66, CellSize = 3.54;

    public static readonly (int X, int Y)[] TownPositions =
    {
        (115, 715), (192, 860), (238, 1024), (223, 1208), (182, 1421), (399, 1564), (489, 1461), (567, 1374),
        (652, 1354), (644, 1671), (797, 1405), (774, 1060), (883, 1363), (872, 1140), (975, 1312), (1062, 1287),
        (686, 120), (664, 331), (971, 444), (1006, 383), (909, 806), (1079, 701), (1022, 1086), (1165, 1039),
        (1270, 952), (1532, 453), (1495, 687), (1846, 264), (1234, 1356), (1411, 1232), (1534, 1249), (1523, 1435),
        (1646, 1215), (1680, 1038), (1672, 798), (1858, 797), (1845, 610), (1826, 439), (2171, 221), (2284, 432)
    };

    /// <summary>Linke obere Ecke des Stadtsymbols auf der Seekarte (scripts\StadtDaten.ini) nach Stadt-ID.</summary>
    public static readonly (int X, int Y)[] TownSymbols =
    {
        (95, 709), (169, 848), (215, 1012), (203, 1189), (159, 1406), (387, 1562), (484, 1455), (561, 1369),
        (639, 1352), (635, 1668), (791, 1400), (772, 1046), (881, 1352), (849, 1128), (958, 1309), (1051, 1285),
        (684, 108), (662, 321), (952, 426), (993, 360), (886, 794), (1076, 684), (1014, 1064), (1159, 1019),
        (1251, 932), (1512, 434), (1492, 679), (1828, 247), (1223, 1354), (1404, 1228), (1514, 1243), (1521, 1421),
        (1644, 1202), (1677, 1021), (1669, 789), (1853, 791), (1834, 587), (1820, 434), (2164, 217), (2269, 430)
    };

    /// <summary>Die Stadt der laufenden Partie, die einer Kartenposition am nächsten liegt.</summary>
    public static TownSnapshot? FindNearest(IEnumerable<TownSnapshot> towns, int x, int y) =>
        towns.Where(town => (int)town.Id < TownPositions.Length).MinBy(town =>
        {
            (int townX, int townY) = TownPositions[(int)town.Id];
            return Math.Pow(townX - x, 2) + Math.Pow(townY - y, 2);
        });
}

/// <summary>Städtepaare, zwischen denen das Spiel Landwege kennt, mit ihrem Entfernungswert (Tabelle 0x00672BF8).</summary>
public static class OverlandRoutes
{
    public static readonly (TownId First, TownId Second, int Distance)[] All =
    {
        ((TownId)3, (TownId)4, 80), ((TownId)9, (TownId)10, 130), ((TownId)11, (TownId)13, 30), ((TownId)12, (TownId)14, 40),
        ((TownId)28, (TownId)31, 120), ((TownId)36, (TownId)37, 60), ((TownId)38, (TownId)39, 90)
    };

    /// <summary>Partnerstadt eines möglichen Landwegs; null, wenn eine der beiden Städte in der Partie fehlt.</summary>
    public static TownSnapshot? GetPartner(TownId town, IReadOnlyList<TownSnapshot> towns)
    {
        foreach ((TownId first, TownId second, _) in All)
        {
            if (first == town || second == town)
                return towns.FirstOrDefault(entry => entry.Id == (first == town ? second : first));
        }

        return null;
    }
}

/// <summary>Einnahmen und Ausgaben eines Kontors in einer Woche; Ausgaben sind positiv gespeichert.</summary>
public sealed record OfficeWeek(int Rent, int Wages, int PropertyTax, int TradeCosts, int Manager, int Other)
{
    /// <summary>Summe, die das Spiel anzeigt: Den Lohn des Verwalters führt es auf, zieht ihn aber nicht ab.</summary>
    public int GameTotal => Rent - Wages - PropertyTax - TradeCosts - Other;

    public int Result => GameTotal - Manager;

    /// <summary>
    /// Prognose des Spiels für eine ganze Woche (Code 0x5DC2C0): bisheriger Tagesschnitt mal 7. Am ersten Tag ohne
    /// Buchung gilt der Wert der Vorwoche.
    /// </summary>
    public static OfficeWeek GetForecast(OfficeWeek current, OfficeWeek last, uint gameTime, int townIndex, int managerDailyCost)
    {
        int bookedDays = (int)((gameTime - (uint)townIndex * 8 - 7) / GameTime.UnitsPerDay % 7);
        int taxDays = (int)(gameTime / GameTime.UnitsPerDay % 7);
        return new OfficeWeek(
            Project(current.Rent, last.Rent, bookedDays, bookedDays + 1),
            Project(current.Wages, last.Wages, bookedDays, bookedDays + 1),
            Project(current.PropertyTax, last.PropertyTax, taxDays, taxDays),
            Project(current.TradeCosts, last.TradeCosts, bookedDays, bookedDays + 1),
            current.Manager + (6 - bookedDays) * managerDailyCost,
            Project(current.Other, last.Other, bookedDays, bookedDays + 1));

        static int Project(int value, int lastValue, int day, int days) =>
            day != 0 ? value / days * 7 : value != 0 ? value * 7 : lastValue;
    }
}

/// <summary>
/// Handelsanweisung an den Kontorverwalter. Verkauft wird ab dem Mindestpreis, bis nur noch <c>Amount</c> im Lager liegt;
/// gekauft wird bis zum Höchstpreis, bis <c>Amount</c> erreicht ist. Preis und Menge gelten je Last bzw. Fass.
/// </summary>
public sealed record OfficeOrder(GoodId Good, bool IsSale, int Price, double Amount, bool IsReserved, double Stock, double AverageCost);

/// <summary>Einzelheiten eines eigenen Kontors; Mieter und Mietplätze nach Reichen, Wohlhabenden und Armen.</summary>
public sealed record OfficeLedger(
    int TownIndex, OfficeWeek LastWeek, OfficeWeek Forecast, int OwnLoads, int LoadsInConstruction, int ConstructionDays,
    int[] Tenants, int[] TenantPlaces, int[] RentLevels, int Employees, int Workplaces, bool LackedMaterials,
    IReadOnlyList<OfficeOrder> Orders)
{
    public static readonly string[] RentLevelNames = { L.T("keine"), L.T("niedrig"), L.T("normal"), L.T("hoch"), L.T("sehr hoch") };
}

/// <summary>Einnahmen (positiv) und Ausgaben (negativ) der Stadtkasse eines Monats, zusammengefasst wie in der Spielanzeige.</summary>
public sealed record TreasuryMonth(int[] Amounts)
{
    public static readonly string[] Names =
    {
        L.T("Kopf- und Grundsteuer"), L.T("Sondersteuern"), L.T("Spenden und Entnahmen"), L.T("Stadtwache"), L.T("Mauern und Türme"),
        L.T("Auslieger"), L.T("Belagerungen"), L.T("Sonstiges")
    };

    public int Total => Amounts.Sum();

    /// <summary>Elf Posten: 0 Kopfsteuer, 1 Grundsteuer, 2 Sondersteuer, 3 Spenden, 5 Wache, 6 Bau, 7 Auslieger, 8 Belagerung, 9 Entnahmen, 10 Sonstiges.</summary>
    public static TreasuryMonth Read(ReadOnlySpan<byte> data)
    {
        var raw = new int[11];
        for (int index = 0; index < raw.Length; index++)
            raw[index] = BitConverter.ToInt32(data[(index * 4)..]);
        return new TreasuryMonth(new[] { raw[0] + raw[1], raw[2], raw[3] - raw[9], -raw[5], -raw[6], -raw[7], -raw[8], -raw[10] });
    }
}
