namespace Diagnostic;

/// <summary>
/// Spielweite Zusatzdaten: Politik, Termine, Stadtdetails, Ansehen, Kneipen, Konvois und Autorouten.
/// Herkunft und Prüfstand der Felder stehen in PROJECT_NOTES.md.
/// </summary>
public sealed class WorldInfo
{
    /// <summary>Name des Eldermanns; null, wenn nicht lesbar.</summary>
    public string? AldermanName { get; init; }
    public bool AldermanIsPlayer { get; init; }
    public string? AldermanTown { get; init; }
    public uint? AldermanElectionRaw { get; init; }

    /// <summary>Grundlagen der Eldermannwahl; null, wenn nicht lesbar.</summary>
    public AldermanElection? AldermanElection { get; init; }
    public OpenLoanOffer? OpenLoanOffer { get; init; }
    public uint CurrentTimeRaw { get; init; }

    /// <summary>Anstehende Termine; null, wenn die Terminliste nicht lesbar ist.</summary>
    public IReadOnlyList<WorldEvent>? Events { get; init; }
    public IReadOnlyList<HanseaticContract>? Contracts { get; init; }

    /// <summary>Aushänge im Rathaus; sie hängen in allen Städten gleich. Null, wenn nicht lesbar.</summary>
    public IReadOnlyList<TownNotice>? Notices { get; init; }

    /// <summary>Zusatzdaten je Stadt, in der Reihenfolge der Stadtliste.</summary>
    public IReadOnlyList<TownDetails> Towns { get; init; } = Array.Empty<TownDetails>();
    public IReadOnlyDictionary<int, MerchantStanding> Standings { get; init; } = new Dictionary<int, MerchantStanding>();
    public IReadOnlyList<TradeRoute> Routes { get; init; } = Array.Empty<TradeRoute>();

    /// <summary>Gewinn oder Verlust je abgeschlossenem Umlauf der eigenen Routen, ältester zuerst; null, wenn nicht lesbar.</summary>
    public IReadOnlyList<RouteResult>? RouteResults { get; init; }
    public IReadOnlyList<ConvoyInfo> Convoys { get; init; } = Array.Empty<ConvoyInfo>();

    /// <summary>Laufende Kosten der eigenen Kontore; null, wenn nicht lesbar.</summary>
    public IReadOnlyList<OfficeCosts>? PlayerOffices { get; init; }
    public int? PlayerIndex { get; init; }

    /// <summary>Schwierigkeitsgrad 0 (niedrig) bis 2 (hoch); null, wenn nicht lesbar.</summary>
    public int? Difficulty { get; init; }

    /// <summary>Vergebene und aufgenommene Kredite des Spielers; null, wenn nicht lesbar.</summary>
    public IReadOnlyList<LoanInfo>? Loans { get; init; }
    public IReadOnlyList<ShareInfo>? Shares { get; init; }
    public PlayerCredit? PlayerCredit { get; init; }

    /// <summary>Nächste Gewürzlieferung; null, wenn kein Termin lesbar ist.</summary>
    public SpiceDelivery? SpiceDelivery { get; init; }

    /// <summary>Ehe und Heiratsvermittlung des Spielers; null, wenn nicht lesbar.</summary>
    public MarriageInfo? Marriage { get; init; }

    /// <summary>Laufende Anklagen gegen den Spieler, die nächste zuerst.</summary>
    public IReadOnlyList<Charge> Charges { get; init; } = Array.Empty<Charge>();
    public IReadOnlyList<SightedShip> SightedShips { get; init; } = Array.Empty<SightedShip>();

    /// <summary>Wegstrecken der Seewege [von, nach] nach Stadtindex; 0 = kein Weg. Null, wenn nicht lesbar.</summary>
    public int[,]? SeaDistances { get; init; }

    public TownDetails? GetTown(int arrayIndex) =>
        arrayIndex >= 0 && arrayIndex < Towns.Count ? Towns[arrayIndex] : null;

    /// <summary>Route eines Schiffs; im Konvoi hängt sie nur an einem der Schiffe.</summary>
    public TradeRoute? FindRoute(ushort shipIndex)
    {
        TradeRoute? own = Routes.FirstOrDefault(route => route.ShipIndex == shipIndex);
        if (own is not null)
            return own;
        ConvoyInfo? convoy = Convoys.FirstOrDefault(entry => entry.ShipIndices.Contains(shipIndex));
        return convoy is null ? null : Routes.FirstOrDefault(route => convoy.ShipIndices.Contains(route.ShipIndex));
    }

    public MerchantStanding? PlayerStanding =>
        PlayerIndex is int player && Standings.TryGetValue(player, out MerchantStanding? standing) ? standing : null;
}

/// <summary>Ergebnis eines Umlaufs einer Autoroute; Konvois tragen den Namen ihres Führungsschiffs.</summary>
public sealed record RouteResult(uint TimeRaw, string ShipName, bool IsConvoy, int Profit)
{
    public string DisplayName => IsConvoy ? ShipName + L.T(" (Konvoi)") : ShipName;
}

/// <summary>
/// Anklage gegen den Spieler (Termin 05, Spielcode 0x004E5B84). Beim Urteil zählt das Spiel die Ratsherren, die er bestochen hat:
/// ab zwei fällt die Anklage immer weg, bei einem mit 20.001 von 32.768 Fällen, sonst folgt das Urteil.
/// </summary>
public sealed record Charge(uint VerdictTimeRaw, byte Kind, int CourtTown, string Court, int BribedCouncillors, bool IsDelivered)
{
    /// <summary>Stadt der Tat; auch ihre bestochenen Ratsherren zählen.</summary>
    public int? CrimeTown { get; init; }

    public const int NeededBribes = 2, ChanceWithOneBribe = 61;

    /// <summary>Unzucht, Ketzerei und „Die Erde ist rund“: vom Spiel ausgelost, nur eine kleine Geldstrafe.</summary>
    public bool IsArbitrary => Kind is >= 5 and <= 7;

    /// <summary>Strafe der ausgelosten Anklagen in Goldstücken: 0,2 bis 0,8 Prozent des Firmenwerts.</summary>
    public static (int Lowest, int Highest) GetArbitraryFine(int companyValue)
    {
        return (Fine(2), Fine(8));
        int Fine(long share) => (int)(Math.Max(companyValue, 5_000) * share / 500_000 + 1) * 500;
    }

    public string Name => Kind switch
    {
        0 => L.T("Treffen mit Kriminellen"),
        1 => L.T("Bruch eines Boykotts"),
        3 => L.T("Einbruch"),
        4 => L.T("Unterstützung von Piraten"),
        5 => L.T("Unzüchtiges Verhalten"),
        6 => L.T("Ketzerei"),
        7 => L.T("Behauptung von der runden Erde"),
        8 => L.T("Schädigung der Hanse"),
        2 or (>= 9 and <= 15) => L.T("Piraterie"),
        _ => L.T("unbekannt")
    };
}

/// <summary>Stand einer Vermittlung: erster Brief, Auswahl getroffen, zweiter Brief mit Porträt, Hochzeit angesetzt.</summary>
public enum MarriageStage { BrokerLetter, BrideOnTheWay, Proposal, Engaged }

/// <summary>
/// Laufende Vermittlung. <c>TimeRaw</c>: Antwortfrist, Ankunft des zweiten Briefs oder Hochzeitstag.
/// Porträt und Name fehlen, solange der erste Brief nicht angenommen ist.
/// </summary>
public sealed record MarriageProposal(MarriageStage Stage, uint TimeRaw, int Cost = 0, int? Portrait = null, int Bonus = 0, string? Name = null, string? Town = null);

/// <summary>
/// Ehe des Spielers. <c>TotalReputation</c> und <c>DowryPoints</c> (je Schiff ein Punkt für volle 20 Last Laderaum)
/// sind die Werte, mit denen das Spiel Angebote und Mitgift berechnet.
/// </summary>
public sealed record MarriageInfo(
    bool SeeksWoman, int? Portrait, int Bonus, MarriageProposal? Proposal, uint? NextCheckTimeRaw, double TotalReputation, int DowryPoints);

/// <summary>
/// Porträts der möglichen Ehepartner (scripts\Gesichter.ini, Nummern 0 bis 14 Frauen, 15 bis 29 Männer) in der Reihenfolge
/// der Tabelle im Spielcode (0x006726BC): je fünf bringen 0, 1 und 2 Ansehen.
/// </summary>
public static class MarriageCandidates
{
    public const int Levels = 3, PerLevel = 5, Count = Levels * PerLevel;
    private static readonly byte[] Women = { 5, 11, 13, 8, 9, 6, 7, 14, 0, 4, 10, 12, 1, 2, 3 };
    private static readonly byte[] Men = { 26, 28, 17, 22, 22, 25, 27, 16, 23, 23, 15, 18, 20, 21, 21 };

    public static IReadOnlyList<int> GetPortraits(int bonus, bool isWoman) =>
        (isWoman ? Women : Men).Skip(bonus * PerLevel).Take(PerLevel).Select(portrait => (int)portrait).ToList();

    /// <summary>Porträt und Ansehensbonus zum Zufallswert aus dem Termin des Heiratsangebots.</summary>
    public static (int Portrait, int Bonus) Draw(ushort random, bool isWoman)
    {
        int bonus = random % Levels;
        return (GetPortraits(bonus, isWoman)[random / Levels % PerLevel], bonus);
    }
}

/// <summary>
/// Badhaus einer Stadt (Spielcode 0x005A08F8): Erst wenn der Zeitpunkt vorbei ist, würfelt das Spiel beim Betreten
/// neu aus, welche der vier Ratsherren da sind. Jeder Besuch schiebt den Zeitpunkt auf einen Tag nach dem Verlassen.
/// </summary>
public sealed record BathHouseInfo(uint NextDrawTimeRaw, byte Guests)
{
    /// <summary>Wahrscheinlichkeit in Prozent je Ratsherr und dafür, dass mindestens einer von vieren da ist.</summary>
    public const int ChancePerCouncillor = 7, ChanceOfAny = 25;

    private const int TownSlots = 40, GuestsOffset = 0xAC, TimesOffset = 0xD4;
    public const int WindowSize = TimesOffset + TownSlots * 4;

    public bool IsDrawDue(uint currentTime) => NextDrawTimeRaw < currentTime;

    /// <summary>Platznummern (0 bis 3) der Ratsherren, die bis zum Zeitpunkt der neuen Auslosung da sind.</summary>
    public IReadOnlyList<int> Councillors => Enumerable.Range(0, 4).Where(index => (Guests & (2 << index)) != 0).ToList();

    /// <summary>Liest alle Städte aus dem Fensterobjekt; null, wenn es nicht das Badhaus ist (Bit 0 ist dort immer gesetzt).</summary>
    public static BathHouseInfo[]? Read(byte[] window, int towns)
    {
        if (window.Length < WindowSize || towns > TownSlots || window.AsSpan(GuestsOffset, TownSlots).ToArray().Any(guests => (guests & 1) == 0 || guests >= 0x20))
            return null;
        return Enumerable.Range(0, towns)
            .Select(town => new BathHouseInfo(BitConverter.ToUInt32(window, TimesOffset + 4 * town), window[GuestsOffset + town])).ToArray();
    }
}

/// <summary>Ein anstehender Termin; Stadt und Beteiligte können fehlen.</summary>
/// <param name="IsLoss">Der Spieler verliert dabei sicher Geld.</param>
public sealed record WorldEvent(uint TimeRaw, string Kind, string Town, string Detail, bool ConcernsPlayer, bool IsLoss = false);

/// <summary>
/// Aushang im Rathaus. Preisgarantie: Die Stadt nimmt bis zu <c>Amount</c> Einheiten zum festen Preis.
/// Lieferprämie: Der Gesamtbetrag wird erst fällig, wenn die ganze Menge geliefert ist.
/// </summary>
public sealed record TownNotice(string Town, GoodId Good, bool IsBonus, int Amount, int UnitPrice, uint DeadlineRaw)
{
    public int TotalPrice => Amount * UnitPrice;
}

/// <summary>
/// Auftrag der Hanse; Händler null = noch nicht vergeben. Bei freien Aufträgen läuft die Frist oft erst
/// ab der Annahme; <c>DaysAfterAcceptance</c> nennt dann ihre Länge und <c>DeadlineRaw</c> das Ende bei Annahme jetzt.
/// </summary>
public sealed record HanseaticContract(
    string Text, string Region, int? PopulationGoal, string? MerchantName, bool IsPlayer,
    uint DeadlineRaw, int? DaysAfterAcceptance);

/// <summary>Regeln der Hanseaufträge (Spielcode 0x004EBF54, an der Spielanzeige geprüft).</summary>
public static class ContractRules
{
    public const byte FoundTown = 0, TradeRoute = 1, HuntPirate = 2, DestroyHideout = 3, SupplyTown = 4;
    public const int NewTownPopulationGoal = 1000;

    /// <summary>Tage ab der Annahme; null bei der Stadtgründung, deren Frist von Anfang an feststeht.</summary>
    public static int? GetDaysAfterAcceptance(byte kind, byte routeDistance) => kind switch
    {
        TradeRoute => routeDistance + routeDistance / 2 + 20,
        HuntPirate or DestroyHideout => 30,
        SupplyTown => 365,
        _ => null
    };

    /// <summary>Einwohnerziel der Notversorgung bei Annahme jetzt.</summary>
    public static int GetSupplyGoal(int citizens) => (citizens + 2000) / 100 * 100;

    /// <summary>Region, die das Eldermannbüro statt der Stadt nennt.</summary>
    public static string GetRegion(byte townId) => townId switch
    {
        < 6 => L.T("Westen"),
        < 13 => L.T("Nordsee"),
        < 16 => L.T("Ostsee"),
        < 28 => L.T("Norden"),
        < 33 => L.T("Ostsee"),
        _ => L.T("Osten")
    };
}

/// <summary>
/// Laufende Kosten eines Kontors. Der Verwalter erhält neben dem Tageslohn 1 Goldstück je eigenem Betrieb
/// in der Stadt; das Spiel zeigt nur seine Stufe (1 bis 5) und den Betrag der Vorwoche.
/// Ohne Verwalter ist <c>Level</c> null.
/// </summary>
public sealed record OfficeCosts(
    string Town, int? Level, int ManagerDailyCost, int ManagerLastWeek, int Guards, int RentedLoads, OfficeLedger Ledger)
{
    public const int GuardDailyWage = 10;
    private const int RawPerLoad = 2000;
    private const int RawPerBarrel = 200;

    public int GuardsDailyCost => Guards * GuardDailyWage;

    public static int GetLevel(byte tradePoints) => Math.Min(5, tradePoints / 50 + 1);

    /// <summary>
    /// Zusätzlich gemieteter Lagerraum in Last wie in der Spielanzeige (1 Goldstück je Last und Tag):
    /// jede Ware zuerst auf ganze Last bzw. Fass abgerundet, die Summe auf ganze Last aufgerundet.
    /// </summary>
    public static int GetRentedLoads(IReadOnlyList<int> rawStocks, int rawReserved, int ownLoads)
    {
        long sum = rawReserved - rawReserved % RawPerBarrel;
        for (int good = 0; good < rawStocks.Count; good++)
            sum += rawStocks[good] - rawStocks[good] % (GameDefinitions.Goods[good].Unit == L.T("Last") ? RawPerLoad : RawPerBarrel);
        return (int)Math.Max(0, (sum + RawPerLoad - RawPerBarrel) / RawPerLoad - ownLoads);
    }
}

/// <summary>Ansehen und Rang eines Händlers; Listen je Stadtindex.</summary>
public sealed record MerchantStanding(
    int CompanyValue, int CargoCapacity, byte SailorReputation,
    float[] Reputation, byte[] Rank, byte[] AvailableSailors)
{
    public const double HighestExplorerFame = 200;
    public const int HighestReliability = 30_000, AldermanTasksForCandidacy = 4;

    public double ExplorerFame { get; init; }
    public double BattleFame { get; init; }
    public byte Shadiness { get; init; }
    public short Reliability { get; init; }
    public byte AldermanTasks { get; init; }
    /// <summary>Städte, die der Händler nach einem Gerichtsurteil nicht betreten darf (Bit = Stadtindex).</summary>
    public uint BannedTowns { get; init; }

    /// <summary>Matrosen, die der Händler in der Kneipe anheuern kann; ein Bettler bleibt immer übrig.</summary>
    public int GetHireableSailors(int town, int beggars) =>
        Math.Min(AvailableSailors[town], Math.Max(0, beggars - 1));
}

public sealed record TownDetails
{
    public string? MayorName { get; init; }
    public bool MayorIsPlayer { get; init; }
    /// <summary>Ein Händler (auch der Spieler) ist Bürgermeister oder Stadtherr, kein Ratsherr der Stadt.</summary>
    public bool MayorIsMerchant { get; init; }
    public uint? MayorElectionRaw { get; init; }
    /// <summary>Amt ohne Wahl in einer gegründeten Stadt (englisch „Town Manager“).</summary>
    public bool IsTownLord { get; init; }
    public IReadOnlyList<string> Conditions { get; init; } = Array.Empty<string>();
    public uint ConditionBits { get; init; }
    public string? OutriggerName { get; init; }
    public string? OutriggerOwner { get; init; }
    /// <summary>Wöchentliche Zahlung der Stadt an den Auslieger.</summary>
    public int OutriggerPay { get; init; }

    public int HeadTaxPercent { get; init; }
    public int LandTax { get; init; }
    public int LastExtraTax { get; init; }

    public int StreetsBuilt { get; init; }
    public int StreetsTotal { get; init; }

    /// <summary>Wohnplätze für Reiche, Wohlhabende und Arme.</summary>
    public int[] HouseCapacity { get; init; } = new int[3];

    /// <summary>Anzahl fertiger Gebäude je Gebäudeart; null, wenn die Gebäudeliste nicht lesbar ist.</summary>
    public int[]? BuildingCounts { get; init; }
    /// <summary>Fertige eigene Gebäude je Gebäudeart; null, wenn die Gebäudeliste nicht lesbar ist.</summary>
    public int[]? OwnBuildingCounts { get; init; }
    public int BuildingsUnderConstruction { get; init; }

    /// <summary>Vorhandene Mauerringe, innerster zuerst; null, wenn die Gebäudeliste nicht lesbar ist.</summary>
    public IReadOnlyList<WallRing>? WallRings { get; init; }

    /// <summary>Baufläche der Stadt innerhalb der äußersten Mauer; null, wenn die Stadtkarte nicht lesbar ist.</summary>
    public BuildingLand? Land { get; init; }

    /// <summary>Höchste vollständig gebaute Mauerstufe (0 bis 3).</summary>
    public int WallLevel => WallRings?.Where(ring => ring.IsComplete).Select(ring => ring.Level).DefaultIfEmpty(0).Max() ?? 0;
    public bool HasOpenWallParts { get; init; }

    /// <summary>Bauplätze mit und ohne Straßenanschluss; der Rat berücksichtigt sie beim Mauerantrag.</summary>
    public int RoadConnections { get; init; }
    public int RoadConnectionsTotal { get; init; }
    public uint LastExtraTaxTimeRaw { get; init; }

    public int FreePortSites { get; init; }
    /// <summary>False in Kontor- und Faktoreistädten: Dort wird nicht gewählt. Einen Bürgermeister (Ratsherr Nr. 1) nennt das Spiel trotzdem.</summary>
    public bool HasCouncil { get; init; }
    /// <summary>In Flussstädte (Köln, Thorn, Nowgorod) kommen nur Schniggen und Kraier.</summary>
    public bool IsRiverTown { get; init; }
    public ChurchInfo? Church { get; init; }
    public GarrisonInfo? Garrison { get; init; }
    public TreasuryMonth? TreasuryThisMonth { get; init; }
    public TreasuryMonth? TreasuryLastMonth { get; init; }

    /// <summary>Schiffswaffen beim Waffenschmied in der Reihenfolge von <see cref="ShipWeapons.Names"/>.</summary>
    public int[] WeaponsmithStock { get; init; } = new int[ShipWeapons.Names.Length];
    public int CutlassStock { get; init; }

    /// <summary>Warenmengen und Beschäftigte der Händlerbetriebe; null, wenn nicht lesbar.</summary>
    public MerchantGoodFlows? Flows { get; init; }
    public IReadOnlyDictionary<BusinessId, BusinessWorkforce>? Workforce { get; init; }
    public PrinceInfo? Prince { get; init; }
    public IReadOnlyList<ImportInfo> Imports { get; init; } = Array.Empty<ImportInfo>();
    public SiegeInfo? Siege { get; init; }

    /// <summary>Steigt täglich je fehlendem Getreide, Fleisch und Fisch; über <see cref="FamineStart"/> beginnt eine Hungersnot.</summary>
    public int HungerCounter { get; init; }
    public const int FamineStart = 80, FamineEnd = 10;

    /// <summary>Zuzug (+) oder Wegzug (−) der Bettler je Tag, acht gespeicherte Tage.</summary>
    public int[] BeggarChanges { get; init; } = Array.Empty<int>();

    public bool WeaponsmithLacksMaterials { get; init; }
    public bool WeaponsmithLacksWorkers { get; init; }
    /// <summary>Handwaffe, die der Waffenschmied derzeit bevorzugt herstellt; null = keine.</summary>
    public GoodId? WeaponsmithPreference { get; init; }

    public IReadOnlyList<ElectionMerchant> ElectionMerchants { get; init; } = Array.Empty<ElectionMerchant>();
    public string[] CouncillorNames { get; init; } = Array.Empty<string>();
    /// <summary>Händler, der den Ratsherrn bestochen hat; null = niemand.</summary>
    public int?[] CouncillorBribedBy { get; init; } = Array.Empty<int?>();
    /// <summary>Null in Städten ohne Badhaus und wenn nicht lesbar.</summary>
    public BathHouseInfo? BathHouse { get; init; }
    public IReadOnlyList<LoanOffer> BorrowOffers { get; init; } = Array.Empty<LoanOffer>();
    public IReadOnlyList<LoanOffer> LendOffers { get; init; } = Array.Empty<LoanOffer>();

    /// <summary>Vorlauf eines jetzt angekündigten Fests; null, wenn nicht lesbar.</summary>
    public uint? CelebrationLeadTimeRaw { get; init; }

    public int PortGuns => GetBuildingCount(BuildingType.PortBombard) + GetBuildingCount(BuildingType.PortCannon);
    public int PortGunSites => PortGuns + FreePortSites;
    public int GateGuns => GetBuildingCount(BuildingType.GateBombard) + GetBuildingCount(BuildingType.GateCannon);
    /// <summary>Jeder Mauerring hat drei Tore mit je zwei Geschützplätzen und einer Pechnase.</summary>
    public int GateGunSites => (WallRings?.Count ?? 0) * 6;
    public int PitchShoots => GetBuildingCount(BuildingType.PitchShootA) + GetBuildingCount(BuildingType.PitchShootB);
    public int PitchShootSites => (WallRings?.Count ?? 0) * 3;

    public ShipyardInfo? Shipyard { get; init; }
    public SeizedShipQuality? SeizedShipQuality { get; init; }

    /// <summary>Waren laut „Erlass des Landesfürsten“, wichtigste zuerst; null, wenn nicht lesbar.</summary>
    public IReadOnlyList<GoodId>? PrinceGoods { get; init; }
    public IReadOnlyList<TavernGuest> TavernGuests { get; init; } = Array.Empty<TavernGuest>();

    public bool IsBesieged => Conditions.Contains(L.T("Belagerung"));
    public bool HasFamine => Conditions.Contains(L.T("Hungersnot"));

    /// <summary>Häuser für Reiche, Wohlhabende oder Arme (je drei Gebäudearten).</summary>
    public int GetHouseCount(int group) => BuildingCounts is null ? 0
        : Enumerable.Range((int)BuildingType.RichHouseFirst + group * 3, 3).Sum(type => BuildingCounts[type]);

    public int GetBuildingCount(BuildingType type) => BuildingCounts?[(int)type] ?? 0;

    /// <summary>Alle Betriebe der Stadt einer Art, gleich welchem Händler sie gehören.</summary>
    public int? GetBusinessCount(BusinessId business) => BuildingCounts?[(int)business];
    public int? BusinessTotal => BuildingCounts is null ? null
        : Enumerable.Range((int)BusinessId.HuntingLodge, (int)BusinessId.HempFarm - (int)BusinessId.HuntingLodge + 1)
            .Sum(type => BuildingCounts[type]);

    /// <summary>Belegung der Wohnungen in Prozent (abgerundet); null ohne Wohnplätze.</summary>
    public int? GetOccupancy(TownSnapshot town, int group)
    {
        int citizens = group switch { 0 => town.CitizensRich, 1 => town.CitizensWealthy, _ => town.CitizensPoor };
        return HouseCapacity[group] > 0 ? (int)(citizens * 100L / HouseCapacity[group]) : null;
    }
}

/// <summary>Gebäudearten der städtischen Gebäudeliste; 0x03 bis 0x14 entsprechen <see cref="BusinessId"/>.</summary>
public enum BuildingType : byte
{
    RichHouseFirst = 0x15,
    WealthyHouseFirst = 0x18,
    PoorHouseFirst = 0x1B,
    Warehouse = 0x1E,
    Church = 0x1F,
    TownHall = 0x20,
    GuildHall = 0x22,
    PublicBath = 0x26,
    OverlandTradeOffice = 0x27,
    Well = 0x28,
    Hospital = 0x29,
    Mint = 0x2A,
    School = 0x2B,
    Chapel = 0x2C,
    Monument = 0x2D,
    PortBombard = 0x30,
    PortCannon = 0x31,
    GateBombard = 0x32,
    GateCannon = 0x33,
    PitchShootA = 0x34,
    PitchShootB = 0x35,
    Count = 0x39
}

/// <summary>
/// Werft: Qualitätsstufe je Schiffstyp (null = noch nicht baubar), Zusatzpunkte der Bauqualität,
/// Auslastungsaufschlag und Beschäftigte. In Flussstädten gibt es nur Schniggen und Kraier.
/// </summary>
public sealed record ShipyardInfo(
    int?[] Levels, byte[] BonusPoints, double UtilizationMarkup, int Employees, bool IsRiverTown);

/// <summary>Gast oder Auftrag in einer Kneipe.</summary>
public sealed record TavernGuest(string Kind, string? Name, string Detail);

public sealed record RouteGood(GoodId Good, string Action, string Amount, string Price);

public sealed record RouteStop(
    int Number, string Town, bool IsRepair, bool IsSkipped, bool IsNext, IReadOnlyList<RouteGood> Goods)
{
    public string KindText => IsSkipped ? L.T("wird ausgelassen") : IsRepair ? L.T("mit Reparatur") : L.T("normal");
    public string GoodsText => string.Join(", ", Goods.Select(good =>
        $"{GameDefinitions.Goods[(int)good.Good].NameDe}: {good.Action} {good.Amount}"
        + (good.Price.Length == 0 ? string.Empty : $" ({good.Price})")));
}

/// <summary>Autoroute eines Schiffs oder Konvois.</summary>
public sealed record TradeRoute(
    ushort ShipIndex, string ShipName, ushort? MerchantId, bool IsActive, IReadOnlyList<RouteStop> Stops)
{
    /// <summary>Bisher aufgelaufener Handelsgewinn; das Spiel meldet ihn im Brief „Autohandel“.</summary>
    public int Profit { get; init; }

    public string RepairTowns => JoinTowns(Stops.Where(stop => stop.IsRepair && !stop.IsSkipped));
    public string TownsText => JoinTowns(Stops.Where(stop => !stop.IsSkipped));
    public string StatusText => IsActive ? L.T("aktiv") : L.T("angehalten");

    private static string JoinTowns(IEnumerable<RouteStop> stops) =>
        string.Join(", ", stops.Select(stop => stop.Town).Distinct());
}

/// <summary>Konvoi; <c>ExpeditionReturnRaw</c> ist nur auf Expedition gesetzt.</summary>
public sealed record ConvoyInfo(ushort Id, IReadOnlyList<ushort> ShipIndices, uint? ExpeditionReturnRaw = null);

/// <summary>Ränge und Schwellen (P3-Insights-Doku, im Spielcode nachgelesen).</summary>
public static class MerchantRank
{
    public static readonly string[] Names =
    {
        L.T("Krämer"), L.T("Händler"), L.T("Kaufmann"), L.T("Fernkaufmann"), L.T("Ratsherr"), L.T("Patrizier"), L.T("Bürgermeister"), L.T("Eldermann")
    };

    // Schwellen für Händler bis Patrizier; Bürgermeister und Eldermann werden gewählt.
    private static readonly double[] RequiredReputation = { 7, 12, 20, 40, 60 };
    private static readonly int[] RequiredValue = { 100_000, 200_000, 300_000, 500_000, 900_000 };

    public static string GetName(byte rank) => rank < Names.Length ? Names[rank] : L.T("nicht lesbar");

    /// <summary>Was bis zum nächsten Rang fehlt; leer ab Patrizier.</summary>
    public static string DescribeNext(byte rank, double reputation, int companyValue)
    {
        if (rank >= RequiredValue.Length)
            return string.Empty;

        var missing = new List<string>();
        double missingReputation = RequiredReputation[rank] - reputation;
        if (missingReputation > 0)
            missing.Add(L.F($"{Math.Ceiling(missingReputation * 10) / 10:0.0} Ansehen"));
        if (RequiredValue[rank] > companyValue)
            missing.Add(L.F($"{RequiredValue[rank] - companyValue:N0} Firmenwert"));
        return missing.Count == 0
            ? L.F($"{Names[rank + 1]}: Voraussetzungen erfüllt")
            : L.F($"{Names[rank + 1]}: es fehlen {string.Join(L.T(" und "), missing)}");
    }
}
