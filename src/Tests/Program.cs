using Diagnostic;
using P3Tool.Calculation;
using P3Tool.Services;
using P3Tool.Tests;
using WallBuildingReminder;

// Prüfungen ohne laufendes Spiel und ohne Zusatzpakete. Rückgabewert 1, sobald eine Prüfung scheitert.
// „Spielanzeige“ = im Spiel abgelesen, „Doku“ = Tabelle der P3-Insights-Doku,
// „Festgehalten“ = Ergebnis vom 10.08.1307; deckt nur unbeabsichtigte Änderungen auf.
int failures = 0;
int checks = 0;

void Check<T>(string name, T expected, T actual)
{
    checks++;
    if (EqualityComparer<T>.Default.Equals(expected, actual))
        return;
    failures++;
    Console.WriteLine($"FEHLER {name}: erwartet {expected}, erhalten {actual}");
}

// --- Datum und Alter (Spielanzeige) ---
uint partyTwo = (1345 * 365 + 192) * GameTime.UnitsPerDay;
Check("Geburtsdatum Partie 2", "28.03.1324", GameTime.FormatDate(123736576));
Check("Datum Partie 2", "12.07.1345", GameTime.FormatDate(partyTwo));
Check<int?>("Alter Partie 2", 21, GameTime.GetAge(123736576, partyTwo));
Check("Datum Partie 1", "10.08.1307", GameTime.FormatDate(122182851));
Check<int?>("Alter ohne Geburtsdatum", null, GameTime.GetAge(0, partyTwo));

// --- Wochenlohn und Fähigkeiten (Spielanzeige) ---
int? Wage(ushort sailors, ushort? captainWage) => new ShipInfo
{
    MerchantId = 36,
    Sailors = sailors,
    Captain = captainWage is ushort wage ? new CaptainInfo("Test", 30, 0, 0, 0, wage) : null
}.WeeklyWage;
Check<int?>("Lohn Schnell-da", 301, Wage(5, 33));
Check<int?>("Lohn Kogge Boje", 826, Wage(45, 28));
Check<int?>("Lohn Kogge Agasha", 763, Wage(45, 19));
Check<int?>("Lohn ohne Kapitän", 644, Wage(45, null));
Check("Stufe abgerundet", "1", CaptainInfo.FormatLevel(99, false));
Check("Stufe mit Kommastelle", "1,9", CaptainInfo.FormatLevel(99, true));

// --- Zufriedenheit (Spielanzeige) ---
Check("Stufe 40", "Sehr glücklich", CitizenSatisfaction.GetLevelName(40));
Check("Stufe 21", "Glücklich", CitizenSatisfaction.GetLevelName(21));
Check("Stufe 11", "Sehr zufrieden", CitizenSatisfaction.GetLevelName(11));
Check("Stufe unlesbar", "nicht lesbar", CitizenSatisfaction.GetLevelName(null));

// --- Marktpreise Lübeck (Formel am 08.08.1307 an der Spielanzeige geprüft; Zahlen festgehalten) ---
TownSnapshot luebeck = new() { IsMarketOpen = true, SellStartFactor = 2.2, NameDe = "Lübeck" };
void SetGood(GoodId good, int stock, int t0, int t1, int t2, int t3)
{
    luebeck.RawGoods[(int)good] = stock;
    new[] { t0, t1, t2, t3 }.CopyTo(luebeck.RawPriceThresholds, (int)good * 4);
}
SetGood(GoodId.Grain, 32015, 67354, 336770, 380950, 448304);
SetGood(GoodId.Meat, 0, 22414, 67242, 77242, 89656);
SetGood(GoodId.Beer, 28735, 39662, 118986, 119986, 158648);
SetGood(GoodId.Timber, 160014, 103383, 268149, 817269, 920652);
SetGood(GoodId.Bricks, 113967, 80000, 160000, 216462, 272924);
Check<int?>("Getreide Kauf", 313, MarketPrice.GetBuyPrice(luebeck, GoodId.Grain));
Check<int?>("Getreide Verkauf", 198, MarketPrice.GetSellPrice(luebeck, GoodId.Grain));
Check<int?>("Fleisch ausverkauft", null, MarketPrice.GetBuyPrice(luebeck, GoodId.Meat));
Check<int?>("Fleisch Verkauf", 2071, MarketPrice.GetSellPrice(luebeck, GoodId.Meat));
Check<int?>("Bier Kauf", 76, MarketPrice.GetBuyPrice(luebeck, GoodId.Beer));
Check<int?>("Bier Verkauf", 56, MarketPrice.GetSellPrice(luebeck, GoodId.Beer));
Check<int?>("Holz Kauf", 73, MarketPrice.GetBuyPrice(luebeck, GoodId.Timber));
Check<int?>("Ziegel Verkauf", 97, MarketPrice.GetSellPrice(luebeck, GoodId.Bricks));
Check<int?>("10 Last Getreide Kauf", 3501, MarketPrice.GetBuyTotal(luebeck, GoodId.Grain, 10));
Check<int?>("10 Last Getreide Verkauf", 1871, MarketPrice.GetSellTotal(luebeck, GoodId.Grain, 10));
Check<int?>("Mehr als vorrätig", null, MarketPrice.GetBuyTotal(luebeck, GoodId.Grain, 17));

// Große Mengen kosten so viel wie dieselbe Menge in Einzelschritten (bis auf Rundung).
double single = Enumerable.Range(0, 10).Sum(step =>
{
    SetGood(GoodId.Grain, 32015 - step * 2000, 67354, 336770, 380950, 448304);
    return MarketPrice.GetBuyPrice(luebeck, GoodId.Grain)!.Value;
});
Check("Einzelkauf gleich Gesamtkauf", true, Math.Abs(single - 3501) <= 10);

// --- Schwund (Spielcode 0x00528630, von Hand gerechnet: 100 × 1,6 × 50 / 400 = 20) ---
TownSnapshot excess = new() { IsMarketOpen = true };
excess.RawGoods[0] = 200;
new[] { 50, 100, 200, 400 }.CopyTo(excess.RawPriceThresholds, 0);
excess.RawDailyCitizensConsumption[0] = 50;
Check("Schwund", 20, excess.GetDailyExcess(GoodId.Grain, false));
Check("Kein Schwund bei Belagerung", 0, excess.GetDailyExcess(GoodId.Grain, true));
excess.RawDailyProduction[0] = 1;
Check("Kein Schwund bei Eigenproduktion", 0, excess.GetDailyExcess(GoodId.Grain, false));

// --- Kredit und Bestechung (Doku) ---
Check("Kredit sicher", 0.0, LoanCalculator.GetDefaultRisk(0, 5000));
Check("Kredit Krämer 10.000", 36.6, Math.Round(LoanCalculator.GetDefaultRisk(0, 10000), 1));
Check("Kredit höchstens 100 %", 100.0, LoanCalculator.GetDefaultRisk(0, 10_000_000));
Check("Bestechung Krämer", (8000, 13000, 19500), BribeCalculator.GetRange(0, false));
Check("Bestechung Eldermann", (38000, 43000, 64500), BribeCalculator.GetRange(7, false));
Check("Zweite Bestechung", (16000, 26000, 39000), BribeCalculator.GetRange(0, true));

// --- Badhaus (Spielcode 0x005A08F8) ---
var bathWindow = new byte[BathHouseInfo.WindowSize];
Array.Fill(bathWindow, (byte)1, 0xAC, 40);
bathWindow[0xAC + 1] = 0b10101;
BitConverter.GetBytes(5000u).CopyTo(bathWindow, 0xD4 + 4);
BathHouseInfo bath = BathHouseInfo.Read(bathWindow, 24)![1];
Check("Badhaus: anwesende Ratsherren", "1,3", string.Join(",", bath.Councillors));
Check("Badhaus: Auslosung erst nach dem Zeitpunkt", (false, false, true), (bath.IsDrawDue(4999), bath.IsDrawDue(5000), bath.IsDrawDue(5001)));
Check("Badhaus: mindestens ein Ratsherr", BathHouseInfo.ChanceOfAny, (int)Math.Round(100 * (1 - Math.Pow(1 - BathHouseInfo.ChancePerCouncillor / 100.0, 4))));
bathWindow[0xAC + 30] = 0;
Check("Badhaus: fremdes Fenster", true, BathHouseInfo.Read(bathWindow, 24) is null);

// --- Heirat (Spielcode 0x004E8234, 0x004E8684, 0x004E7C74; Stufen der Frauen stimmen mit der Heiratsgalerie überein) ---
Check("Heirat: beste Stufe", "10,12,1,2,3", string.Join(",", MarriageCandidates.GetPortraits(2, true)));
Check("Heirat: Zufallswert 4 = zweite Frau der mittleren Stufe", (7, 1), MarriageCandidates.Draw(4, true));
Check("Heirat: jede Stufe gleich oft", "5,5,5", string.Join(",", Enumerable.Range(0, 15).GroupBy(value => MarriageCandidates.Draw((ushort)value, true).Bonus).OrderBy(group => group.Key).Select(group => group.Count())));
Check("Heirat: alle 15 Frauen", 15, Enumerable.Range(0, 3).SelectMany(bonus => MarriageCandidates.GetPortraits(bonus, true)).Distinct().Count());
Check("Heirat: Punkte", 70, MarriageRules.GetScore(1_000_000, 80, 5) ?? -1);
Check("Heirat: Kampfruf zieht ab", 50, MarriageRules.GetScore(1_000_000, 80, 10.8) ?? -1);
Check("Heirat: kein Brief ab Kampfruf 20", true, MarriageRules.GetScore(1_000_000, 80, 20) is null);
Check("Heirat: kein Brief unter 20 Punkten", true, MarriageRules.GetScore(50_000, 2, 0) is null);
Check("Heirat: sicherer Brief", 1.0, MarriageRules.GetLetterChance(60));
Check("Heirat: Chance bei 30 Punkten", 52, (int)Math.Round(MarriageRules.GetLetterChance(30) * 100));
Check("Heirat: Mitgift großer Händler", "2,1", string.Join(",", MarriageRules.GetDowryShips(50, 2)));
Check("Heirat: Zustand der Mitgiftschiffe", (62, 91), MarriageRules.GetDowryCondition(2));

// --- Fest (Doku; Beispiel Lübeck festgehalten) ---
int guests = CelebrationCalculator.GetGuests(7268, 89.4);
Check("Gäste Lübeck", 7195, guests);
Check("Bedarf Lübeck", "22 15 15 144 72 144",
    string.Join(' ', CelebrationCalculator.GetDemand(guests, false).Select(entry => entry.Amount)));
Check("Gäste (Lübeck, 30.01.1308 im Spiel abgelesen)", 7592, CelebrationCalculator.GetGuests(7669, 94.441));
Check("Verbrauch (Lübeck, 30.01.1308 im Kontor gemessen)", "23 16 16 152 76 152",
    string.Join(' ', CelebrationCalculator.GetDemand(7592, false).Select(entry => entry.Amount)));
Check("Preis der Spielleute (Lübeck, 27.12.1307 im Spiel abgelesen)", 4379, CelebrationCalculator.GetPrice(8558));
Check("Mindestens fünf Gäste", 5, CelebrationCalculator.GetGuests(0, 0));

// --- Hanseaufträge und Kontorverwalter (Spielanzeige vom 08.08.1307) ---
uint today = (1307 * 365 + 219) * GameTime.UnitsPerDay;
string Deadline(byte kind, byte distance = 0) =>
    GameTime.FormatDate(today + (uint)ContractRules.GetDaysAfterAcceptance(kind, distance)!.Value * GameTime.UnitsPerDay);
Check("Heute", "08.08.1307", GameTime.FormatDate(today));
Check("Frist Piratenjagd", "07.09.1307", Deadline(ContractRules.HuntPirate));
Check("Frist Piratennest", "07.09.1307", Deadline(ContractRules.DestroyHideout));
Check("Frist Landweg", "10.01.1308", Deadline(ContractRules.TradeRoute, 90));
Check("Frist Notversorgung", "08.08.1308", Deadline(ContractRules.SupplyTown));
Check("Gründung ohne Laufzeit", null, ContractRules.GetDaysAfterAcceptance(ContractRules.FoundTown, 0));
Check("Einwohnerziel Memel", 3700, ContractRules.GetSupplyGoal(1789));
Check("Verwalterstufe Lübeck und Hamburg", 5, OfficeCosts.GetLevel(215));
Check("Verwalterstufe Bergen", 2, OfficeCosts.GetLevel(86));
Check("Wachen Lübeck", 40, new OfficeCosts("Lübeck", 5, 175, 1225, 4, 0, null!).GuardsDailyCost);
// Getreide zählt in ganzen Last, Bier in ganzen Fass: 101 Last + 3 Fass, angefangene Last zählt voll.
Check("Mietlager angefangene Last", 2, OfficeCosts.GetRentedLoads(new[] { 203_999, 0, 0, 799 }, 0, 100));
Check("Kein Mietlager", 0, OfficeCosts.GetRentedLoads(new[] { 2000 }, 0, 50));

// --- Schiffbau (Schnigge am 08.08.1307 im Spiel abgelesen, übrige festgehalten) ---
ShipyardInfo shipyard = new(new int?[] { 3, 3, 3, 3 }, new byte[4], 31.9, 35, false);
Check("Baupreise Lübeck", "9671 20701 18181 25471", string.Join(' ',
    Enumerable.Range(0, 4).Select(type => ShipbuildingCalculator.GetPrice(luebeck, shipyard, type).WithoutMaterial)));
Check("Material fehlt", false, ShipbuildingCalculator.GetPrice(luebeck, shipyard, 0).IsComplete);
Check("Holk in Flussstadt", false, ShipbuildingCalculator.CanBuild(shipyard with { IsRiverTown = true }, 3));

// --- Routen-Export: Kennzeichen und Mengen je Halt (kein Halt darf ausgelassen werden) ---
string routeFolder = Path.Combine(Path.GetTempPath(), "P3Tool-Test-" + Guid.NewGuid().ToString("N"));
try
{
    int[] amounts = new int[GameDefinitions.Goods.Length];
    amounts[0] = 26000;
    byte[] ExportRoute(RoutePlan plan)
    {
        RouteFileExporter.Export(new[] { plan }, routeFolder);
        byte[] packed = File.ReadAllBytes(Path.Combine(routeFolder, plan.FileName));
        byte[] unpacked = new byte[BitConverter.ToInt32(packed)];
        for (int bit = 0; bit < unpacked.Length * 8; bit++)
        {
            int source = 32 + bit / 8 * 9 + 1 + bit % 8;
            if ((packed[source / 8] & (1 << (source % 8))) != 0)
                unpacked[bit / 8] |= (byte)(1 << (bit % 8));
        }
        return unpacked;
    }
    string PerStop(Func<int, int> read) => string.Join(' ', Enumerable.Range(0, 4).Select(stop => read(stop * 220)));
    RoutePlan simple = new("070808-Aal-Ber.rou", 13, 11, amounts);
    byte[] route = ExportRoute(simple);
    Check("Route Länge", 880, route.Length);
    Check("Route Städte", "13 13 11 11", PerStop(offset => route[offset + 2]));
    Check("Route Kennzeichen", "0 5 0 0", PerStop(offset => route[offset + 3]));
    Check("Route Mengen", "-1000000000 26000 -1000000000 0", PerStop(offset => BitConverter.ToInt32(route, offset + 124)));

    // Vierstopp mit Mengenausgleich: Reste an Bord nehmen, dann genau die Liefermenge abladen; andere Waren bleiben unverändert.
    bool[] rationed = new bool[amounts.Length];
    rationed[0] = true;
    byte[] balanced = ExportRoute(simple with { FileName = "070808-Aal-Bre.rou", RationedGoods = rationed });
    Check("Reste zurückholen", "-1000000000 26000 1000000000 -26000", PerStop(offset => BitConverter.ToInt32(balanced, offset + 124)));
    Check("Übrige Waren abladen", "-1000000000 0 -1000000000 0", PerStop(offset => BitConverter.ToInt32(balanced, offset + 128)));
}
finally
{
    if (Directory.Exists(routeFolder))
        Directory.Delete(routeFolder, true);
}

// --- Regeln aus dem Spielcode (von Hand gerechnet, noch nicht mit der Spielanzeige abgeglichen) ---
Check("Kirche Ausbaukosten", "20000 55000 100000 0", string.Join(' ',
    ChurchInfo.GetCost(0, 0), ChurchInfo.GetCost(1, 1), ChurchInfo.GetCost(2, 2), ChurchInfo.GetCost(3, 0)));
Check("Grundpreise", "110 34 220 880", string.Join(' ', new[] { GoodId.Grain, GoodId.Beer, GoodId.Wine, GoodId.PigIron }.Select(MarketPrice.GetBasePrice)));

SetGood(GoodId.Grain, 32015, 67354, 336770, 380950, 448304);
luebeck.CitizensTotal = 8558;
luebeck.Satisfaction = new short[] { 20, 20, 20 };
Check<int?>("Warenwert je Punkt", 105, AlmsCalculator.GetValuePerPoint(luebeck)); // Wurzel(8558 × 20 / 18) = 97,5
int grain = AlmsCalculator.GetRequiredAmount(luebeck, GoodId.Grain, AlmsCalculator.GenerousPoints)!.Value;
Check("Speisung kleinste Menge", true, MarketPrice.GetSellTotal(luebeck, GoodId.Grain, grain) >= 1050
    && MarketPrice.GetSellTotal(luebeck, GoodId.Grain, grain - 1) < 1050);
luebeck.Satisfaction = new short[] { 20, 20, -5 };
Check<int?>("Speisung bei unzufriedenen Armen", 8, AlmsCalculator.GetValuePerPoint(luebeck));
TownSnapshot churchTown = new();
churchTown.RawGoods[(int)GoodId.Bricks] = 5_802;
churchTown.RawPriceThresholds[(int)GoodId.Bricks * 4] = 80_000;
Check("Kirche: fehlende Ziegel auf dem Markt (Bergen)", 68, ChurchSupply.GetMarketShortage(churchTown, GoodId.Bricks, 50, 0));
Check("Kirche: Ziegel schon eingelagert", 0, ChurchSupply.GetMarketShortage(churchTown, GoodId.Bricks, 50, 50));

string[] council = { "Ratsherr 0", "Ratsherr 1", "Ratsherr 2", "Ratsherr 3" };
IReadOnlyList<ElectionResult> election = ElectionForecast.Predict(
    new[] { new ElectionMerchant(36, "Spieler", 100, true) }, council, new int?[] { 36, null, null, null }, 0);
// 100 + 80 + 70 + 65 = 315 Punkte; ein Bestochener bringt 3 Stimmen, 117 werden nach Punkten verteilt.
Check("Wahl Stimmen", "Spieler 40, Ratsherr 3 29, Ratsherr 2 26, Ratsherr 1 24",
    string.Join(", ", election.Select(result => $"{result.Name} {result.Votes}")));
Check("Wahl ohne Händler", "Ratsherr 3", ElectionForecast.Predict(
    Array.Empty<ElectionMerchant>(), council, new int?[4], 0)[0].Name);

Check("Pfändung: Schiff je Wert", "None,Snaikka,Snaikka,Crayer", string.Join(",", new[] { 15_000, 15_001, 20_000, 20_001 }.Select(LoanSeizure.GetShip)));
Check("Pfändung: Rest neben der Schnigge", 4_450, LoanSeizure.GetRest(19_450));
Check("Pfändung: Rückzahlung für ein Schiff", (18_733, 30_002), LoanSeizure.GetRepayments(LoanSeizure.SnaikkaValue));

Check("Pfändung: Chancen bei sicherem Kraier", (0.0, 100.0), LoanSeizure.GetShipChances(40_002));
Check("Pfändung: keine Chance knapp unter der Grenze", (0.0, 0.0), LoanSeizure.GetShipChances(18_732));
Check("Pfändung: Schnigge an der Grenze möglich", true, LoanSeizure.GetShipChances(18_733).Snaikka is > 0 and < 3);
Check("Pfändung: Laderaum mit Zusatzpunkten, höchstens Obergrenze", (19, 35), (LoanSeizure.GetCapacity(SeizedShip.Snaikka, new SeizedShipQuality(1, 0, 2, 9)), LoanSeizure.GetCapacity(SeizedShip.Crayer, new SeizedShipQuality(1, 0, 2, 9))));

// Eldermannwahl: Spieler (Ansehen 300) und drei Städte mit 4.000, 3.000 und 2.000 Einwohnern.
// Abzug 1.000, Gewichte 300/200/133/66 = 699; 38 − 3 (Eldermannrang) − 2 Bestochene = 33 offene Stimmen.
AldermanElection hanse = new(36, 0, 2, 1, new[] { 7 }, 7,
    new AldermanTownCandidate[] { new(0, "A", "a", 9000, true, true), new(1, "B", "b", 2000, true, false), new(2, "C", "c", 4000, true, false),
        new(3, "D", "d", 3000, true, false), new(4, "E", "e", 1000, true, false), new(5, "F", "f", 8000, false, false) },
    new AldermanMerchant[] { new(36, "Spieler", "A", true, 13, 300, true), new(5, "Fremder", "B", true, 3, 999, false) });
AldermanOutcome alderman = AldermanForecast.Predict(hanse);
Check("Eldermannwahl Stimmen", "Spieler 14, c 9, d 6, b 3", string.Join(", ", alderman.Candidates.Select(entry => $"{entry.Name} {entry.Votes}")));
Check("Eldermannwahl: eigene Stimmen je Rang", "0,1,1,2,3", string.Join(",", new[] { 3, 4, 5, 6, 7 }.Select(AldermanForecast.GetOwnVotes)));
Check("Eldermannwahl eigene Stimmen", 4, alderman.OwnVotes);
AldermanTownCandidate[] rivals = { new(1, "B", "b", 5000, true, false), new(2, "C", "c", 4000, true, false), new(3, "D", "d", 3000, true, false), new(4, "E", "e", 2000, true, false) };
AldermanOutcome weakAlderman = AldermanForecast.Predict(hanse with { Towns = rivals.Append(new(0, "A", "a", 9000, true, true)).ToList(),
    Merchants = new AldermanMerchant[] { new(36, "Spieler", "A", true, 13, 159, true) } });
Check("Eldermannwahl: Amtsinhaber mit zu wenig Ansehen", (AldermanObstacle.LowReputation, 200, "b"),
    (weakAlderman.Obstacle, weakAlderman.RequiredScore, weakAlderman.Candidates[0].Name));
// Im Spiel ausgezählt am 25.07.1308 (Spieler Eldermann mit Ansehen 158, hat nicht abgestimmt); Einwohner vom 29.07.1308.
AldermanOutcome realElection = AldermanForecast.Predict(new AldermanElection(36, 9, 0, 0, new[] { 7 }, 7,
    new AldermanTownCandidate[] { new(5, "Köln", "Kinski", 4569, true, false), new(6, "Bremen", "Niebur", 2166, true, false), new(8, "Hamburg", "Schwier", 3114, true, false),
        new(9, "Lübeck", "Albers", 5025, true, true), new(10, "Rostock", "Skram", 3615, true, false), new(17, "Stettin", "Danielson", 3464, true, false) },
    new AldermanMerchant[] { new(36, "Spieler", "Lübeck", true, 13, 158, true) }));
Check("Eldermannwahl 25.07.1308", "Köln 12, Rostock 8, Stettin 7, Hamburg 6", string.Join(", ", realElection.Candidates.Select(entry => $"{entry.Town} {entry.Votes}")));
Check("Eldermannwahl: zu wenige Aufträge", AldermanObstacle.TooFewTasks, AldermanForecast.Predict(hanse with { Alderman = 255, AldermanTown = 1,
    Merchants = new AldermanMerchant[] { new(36, "Spieler", "A", true, 3, 300, true) } }).Obstacle);

CouncilSituation session = new(8558, false, 6, 0, 0, false, true, 100, 40, 5, 0);
Check("Rat Kopfsteuer senken", (19, 2), CouncilForecast.CountVotes(session, CouncilPetition.HeadTax, 4, 0));
Check("Rat: eigene Stimmen je Rang", "0,1,2,2,3", string.Join(",", new[] { 3, 4, 5, 6, 7 }.Select(CouncilForecast.GetOwnVotes)));
int[] malmoe = new int[(int)BuildingType.Count];
foreach ((int type, int count) in new[] { (0x0A, 3), (0x0C, 1), (0x0F, 2), (0x15, 1), (0x1C, 1), (0x1E, 1) })
    malmoe[type] = count;
Check("Beitrag zur Stadtmauer (Malmö, 18.02.1308)", 62_000, WallContribution.GetAmount(malmoe));
Check("Beitrag nach Stufe 3", null, WallContribution.GetNextLevel(new TownDetails { WallRings = new[] { new WallRing(3, 50, 0, 0) } }));
Check("Letztes Mauerteil begonnen: Stufe gilt", 3, WallContribution.GetNextLevel(new TownDetails { WallRings = new[] { new WallRing(2, 98, 2, 0) } }));
Check("Beitrag zur Stufe im Bau", 2, WallContribution.GetNextLevel(new TownDetails { WallRings = new[] { new WallRing(1, 50, 0, 0), new WallRing(2, 10, 1, 20) } }));
Check("Rat Kopfsteuer verdoppeln", false, CouncilForecast.IsAccepted(session, CouncilPetition.HeadTax, 20, 0));
CouncilSituation taxSession = new(7180, false, 7, 0, 0, false, true, 100, 40, 1, 0);
Check("Rat Sondersteuer 71.000 (Lübeck, 20.02.1308)", (12, 10), CouncilForecast.CountVotes(taxSession, CouncilPetition.ExtraTax, 71_000, 0));
Check("Rat Sondersteuer, Höchstwert", 72_000, CouncilForecast.GetHighestAccepted(taxSession, CouncilPetition.ExtraTax, 0, 1_000, 200_000, 1_000));
Check("Rat Miliz bei Belagerung (Rostock, 11.03.1308)", (20, 2),
    CouncilForecast.CountVotes(new(3761, true, 7, 0, 0, false, true, 100, 30, 10, 0), CouncilPetition.Militia, 30, 0));
Check("Rat Miliz", true, CouncilForecast.IsAccepted(session, CouncilPetition.Militia, 40, 0));
Check("Rat Miliz erreichbar", 50, CouncilForecast.GetReachableMilitia(session));
Check("Abstimmung nach Hansesitzung", 16u * 256, CouncilForecast.GetVoteTime(0, new[] { 14u * 256 }));

PrinceInfo prince = new(0x4A3, true, 0, new[] { GoodId.PigIron, GoodId.Grain }, new[] { 3, 1 }, null);
// Einwohner 8558, niedriger Schwierigkeitsgrad: (4121 - 191) / 50 = 78, davon 70 % = 55 je Tag; 1187 / 55 = 22 Tage.
Check("Fürst Abnahme je Tag", 55, PrinceCalculator.GetDailyLoss(8558, 0));
// Lübeck (Listenplatz 9) wird bei Einheit 79 abgerechnet: vorher zählt der heutige Tag mit, danach nicht mehr.
Check("Fürst früheste Belagerung vor der Abrechnung", 100_021u * 256 + 79, PrinceCalculator.GetEarliestSiege(prince, 9, 8558, 0, 100_000 * 256));
Check("Fürst früheste Belagerung nach der Abrechnung", 100_022u * 256 + 79, PrinceCalculator.GetEarliestSiege(prince, 9, 8558, 0, 100_000 * 256 + 79));
Check("Fürst letzte Abrechnung löst aus (Memel)", 100_000u * 256 + 199, PrinceCalculator.GetEarliestSiege(prince with { Favor = 30 }, 24, 8558, 0, 100_000 * 256 + 10));
Check("Fürst 28 Tage Ruhe nach einer Belagerung", 100_018u * 256 + 199, PrinceCalculator.GetEarliestSiege(prince with { Favor = 30, LastSiegeRaw = 99_990 * 256 }, 24, 8558, 0, 100_000 * 256));
Check("Freikauf Lübeck 31.01.1308", 99_680, PrinceCalculator.GetRansom(7664, 9, 2304));
Check("Freikauf zählt höchstens 10.000 Einwohner", 111_520, PrinceCalculator.GetRansom(12_000, 4, 2304));
Check("Fürst Verkaufspreis", 880 + (11 + 9) * 1307 % 264, PrinceCalculator.GetSalePrice(GoodId.PigIron, 9, 12, 1307));
Check<GoodId?>("Fürst Vertragsware", GoodId.PigIron, PrinceCalculator.GetContractGood(prince, 9, 12));

// Belagerung von Lübeck, 31.01. bis 01.02.1308: im laufenden Kampf mitgeschrieben, dazwischen 289 Schritte.
var siege = new SiegeInfo
{
    AttackersRaw = new[] { 1_262_303, 0, 0, 65_535, 323_079 }, DefendersRaw = new[] { 851_967, 485_897, 65_535, 169_265 },
    GateRaw = 60_936, RamRaw = 60_136, GunsRaw = 127_071, LargeGuns = new[] { true }, HasPitchChute = true,
    PitchRemainder = 127, MarchSteps = 2304, RansomOffers = 2
};
SiegeInfo later = SiegeForecast.Advance(siege, 6211, 289);
Check("Belagerung Angreifer nach 289 Schritten", "1051443 0 0 65535 316432", string.Join(" ", later.AttackersRaw));
Check("Belagerung Verteidiger nach 289 Schritten", "851967 368869 65535 130505", string.Join(" ", later.DefendersRaw));
Check("Belagerung Tor, Ramme, Geschütz, Pechrest", "54289 52333 121291 7", $"{later.GateRaw} {later.RamRaw} {later.GunsRaw} {later.PitchRemainder}");
Check("Belagerung zählt nur ganze Truppen", "23 21 1", $"{siege.Attackers} {siege.Defenders} {siege.Guns}");
Check("Belagerung Empfehlung Abwarten", SiegeAdvice.Wait, SiegeForecast.GetAdvice(siege, 6211, true, out _, out _));
SiegeInfo weak = siege with { DefendersRaw = new[] { 3 * 65_536, 0, 0, 0 } };
Check("Belagerung Empfehlung Freikauf", SiegeAdvice.Ransom, SiegeForecast.GetAdvice(weak, 0, true, out _, out _));
Check("Belagerung ohne Geld verloren", SiegeAdvice.Lost, SiegeForecast.GetAdvice(weak, 0, false, out _, out _));

// Dieselbe Belagerung nach dem Torbruch, 705 Schritte (10. bis 13.02.1308); sie endete zwischen Schritt 706 und 727.
SiegeInfo openGate = siege with
{
    AttackersRaw = new[] { 571_471, 0, 0, 65_535, 261_761 }, DefendersRaw = new[] { 843_263, 65_521, 65_535, 65_497 }, InTraining = new int[4],
    TimeRaw = 122_229_898, GateRaw = 0, RamRaw = 1, GunsRaw = 73_831, IsGateOpen = true, PitchRemainder = 127
};
SiegeInfo openGateLater = SiegeForecast.Advance(openGate, 3328, 705);
Check("Offenes Tor: Angreifer", "76771 0 0 65535 249019", string.Join(" ", openGateLater.AttackersRaw));
Check("Offenes Tor: Verteidiger", "611630 65521 65535 65497", string.Join(" ", openGateLater.DefendersRaw));
Check("Offenes Tor: Geschütz", 65_521, openGateLater.GunsRaw);
SiegeResult openGateResult = SiegeForecast.Run(openGate, 3328);
Check("Offenes Tor: Sieg zum beobachteten Zeitpunkt", true, openGateResult is { IsWon: true, Steps: > 705 and <= 727, GuardsLeft: 9 });

// Beginn des Spielstands bis nach dem Torbruch, 1733 Schritte mit Pechnase und Schützenpech.
SiegeInfo beforeBreach = openGate with
{
    AttackersRaw = new[] { 766_051, 0, 0, 65_535, 301_620 }, DefendersRaw = new[] { 851_967, 204_581, 65_535, 86_713 },
    TimeRaw = 122_228_165, GateRaw = 39_477, RamRaw = 34_945, GunsRaw = 108_411, IsGateOpen = false, PitchRemainder = 103
};
SiegeInfo afterBreach = SiegeForecast.Advance(beforeBreach, 6000, 1733);
Check("Torbruch: Angreifer, Verteidiger, Tor, Ramme, Geschütz, Pechrest", "571471 0 0 65535 261761 | 843263 65521 65535 65497 | True 1 73831 127",
    $"{string.Join(" ", afterBreach.AttackersRaw)} | {string.Join(" ", afterBreach.DefendersRaw)} | {afterBreach.IsGateOpen} {afterBreach.RamRaw} {afterBreach.GunsRaw} {afterBreach.PitchRemainder}");
// Freikauf im Spiel: 97.709 abgelehnt, 97.710 angenommen.
Check("Freikauf: im Spiel bestätigter Mindestbetrag", 97_710, PrinceCalculator.GetRansom(7467, 9, 2304));

// Ausfall in derselben Belagerung am 03.02.1308: Sieg nach 989 Schritten (07.02.1308).
SiegeInfo sallied = openGate with
{
    AttackersRaw = new[] { 764_947, 0, 0, 65_535, 301_551 }, DefendersRaw = new[] { 851_967, 203_969, 65_535, 86_509 },
    TimeRaw = 122_228_168, GateRaw = 39_408, RamRaw = 34_864, GunsRaw = 108_351, PitchRemainder = 247
};
SiegeInfo salliedLater = SiegeForecast.Advance(sallied, 4117, 988);
Check("Ausfall: letzter Kampfschritt", "65827 0 0 65535 278827 | 490139 203969 65535 86509 | 88591",
    $"{string.Join(" ", salliedLater.AttackersRaw)} | {string.Join(" ", salliedLater.DefendersRaw)} | {salliedLater.GunsRaw}");
Check("Ausfall: Sieg zum beobachteten Zeitpunkt", true, SiegeForecast.Run(sallied, 4117) is { IsWon: true, Steps: 989, GuardsLeft: 7 });

// Nachrüsten: Je Art wird an jedem siebten Tag einer fertig; hier wenden eine Stadtwache und ein Bogenschütze die Niederlage ab.
SiegeInfo few = siege with { DefendersRaw = new[] { 15 * 65_536, 7 * 65_536, 0, 0 }, TimeRaw = 7 * 256 * 1000 };
Check("Nachrüsten: ohne Hilfe verloren", false, SiegeForecast.Run(few, 3000).IsWon);
Check("Nachrüsten: nichts verfügbar", true, SiegeForecast.GetRecruits(few, 3000, new int[4], 10) is null);
Check("Nachrüsten: nötige Zahl", "1 1 0 0", string.Join(" ", SiegeForecast.GetRecruits(few, 3000, new[] { 9, 9, 9, 9 }, 8) ?? new int[4]));

// Feldkatalog: Jedes Byte aller Datensätze ist genau einmal beschrieben.
Check("Feldkatalog lückenlos", string.Empty, string.Join("; ", GameFieldCatalog.FindErrors()));
IReadOnlyDictionary<char, int> fieldBytes = GameFieldCatalog.CountBytes();
Check("Feldkatalog: höchstens 1,5 % offen", true, fieldBytes.GetValueOrDefault('o') * 1000 <= 15 * fieldBytes.Values.Sum());
Check("Feldkatalog kennt jede Art", true, GameFieldCatalog.Records.Values.All(record =>
    GameFieldFormatter.Expand(record, new byte[record.Size], new RawDataNames()).Count > 0));

// Ein Termin mit eingebettetem Inhalt: Art 0x15 (Hochzeit) am 18.06.1301.
var wedding = new byte[24];
BitConverter.GetBytes(0x073F9900u).CopyTo(wedding, 0);
wedding[6] = 0x15;
var largeNumbers = new byte[GameFieldCatalog.Records["haendler"].Size];
BitConverter.GetBytes(33_927_575).CopyTo(largeNumbers, 0);
Array.Fill(largeNumbers, (byte)0xFF, 0x2C, 4);
List<RawFieldValue> largeFields = GameFieldFormatter.Expand(GameFieldCatalog.Records["haendler"], largeNumbers, new RawDataNames());
Check("Feldkatalog: große Zahlen werden nicht gerundet", "33.927.575", largeFields.First(field => field.Offset == 0).Value);
Check("Feldkatalog: leerer Zeitpunkt", "—", largeFields.First(field => field.Offset == 0x2C).Value);

List<RawFieldValue> weddingFields = GameFieldFormatter.Expand(GameFieldCatalog.Records["termin"], wedding, new RawDataNames());
Check("Termin Zeitpunkt", "18.06.1301", weddingFields[0].Value);
Check("Termin beschreibt alle Bytes", 24, weddingFields.Sum(field => field.Raw.Length / 2));

var townRecord = new byte[0x9F8];
BitConverter.GetBytes(0x8731).CopyTo(townRecord, 4);
townRecord[0x6D0] = 21;
List<RawFieldValue> townFields = GameFieldFormatter.Expand(GameFieldCatalog.Records["stadt"], townRecord, new RawDataNames());
Check("Stadtbestand Getreide", "17,3 Last", townFields.First(field => field.Offset == 4).Value);
Check("Aufzählung im Katalog", "Bogen", townFields.First(field => field.Offset == 0x6D0).Value);
Check<GoodId?>("Import Weingut", GoodId.Wine, ImportInfo.GetGood(0x10));
Check<GoodId?>("Import Jagdhütte", GoodId.Skins, ImportInfo.GetGood(0x04));

Check("Kredit Rückzahlung höchstens", 65_000, LoanOfferCalculator.GetRepayment(60_000, 40, 20));
IReadOnlyList<LendLevel> lendLevels = LoanOfferCalculator.GetLendLevels(new LoanOffer("Test", 0, 6, 5_000));
Check("Kredit: fünf Zinsstufen, Rückzahlung steigt", true, lendLevels.Count == 5 && lendLevels.Zip(lendLevels.Skip(1)).All(pair => pair.First.Repayment < pair.Second.Repayment));
Check("Kreditbetrag begrenzt", 3_000, LoanOfferCalculator.GetBorrowAmount(
    new LoanOffer("Test", 0, 6, 5_000), new PlayerCredit(10_000, 2_000, false)));
Check("Anteil Kaufpreis", 6 * 5 * 401, ShareCalculator.GetBuyPrice(5, 200_000));
Check("Eigene Firma: Preis für 15 % (15.03.1308)", 4_592_370, ShareCalculator.GetOwnCompanyPrice(15, 30_615_890));
Check("Eigene Firma nur über 55 %", 0, ShareCalculator.GetOwnCompanyOffer(55, 0, 1_000_000));

TownSnapshot farm = new();
farm.RawDailyProduction[0] = 2000;
farm.RawDailyCitizensConsumption[0] = 1500;
GoodBalance balance = BalanceCalculator.Calculate(
    new (TownSnapshot, TownDetails?)[] { (farm, new TownDetails { WallRings = new[] { new WallRing(1, 50, 0, 0), new WallRing(2, 10, 1, 20) } }) },
    7, new Dictionary<BusinessId, double> { [BusinessId.GrainFarm] = 0.5 })[0];
Check("Bilanz Sommer", 1.75, balance.Balance);
Check("Bilanz Winter", -1.75, balance.OtherSeasonBalance);
Check("Bilanz Bewertung", "im Winter Mangel", balance.GetRating(false));

// Täglicher Import zählt zur Produktion, schwankt aber nicht mit der Jahreszeit.
TownDetails importing = new() { Imports = new[] { new ImportInfo(GoodId.Wine, 2764, 125, 125) } };
GoodBalance wine = BalanceCalculator.Calculate(new (TownSnapshot, TownDetails?)[] { (new TownSnapshot(), importing) },
    7, new Dictionary<BusinessId, double> { [BusinessId.Vineyard] = 0.5 })[(int)GoodId.Wine];
Check("Bilanz mit Import", 2764 * 7 / 200.0, wine.Production);
Check("Import im Winter gleich", wine.Balance, wine.OtherSeasonBalance);

// Importe: Werte aus Lübeck und Groningen; gebremst wird erst, wenn der zulässige Anteil unter den Höchstanteil fällt.
ImportInfo salt = new(GoodId.Salt, 55, 175, 173) { HanseRawPerDay = 14195 };
Check("Höchster Tagesimport", 2425, salt.HighestRawPerDay);
Check("Import gedrosselt trotz hohem Anteil", true, salt.IsThrottled);
Check("Import mit voller Menge", false, (salt with { RawPerDay = 2425 }).IsThrottled);
int[] steps = new int[96];
(steps[16], steps[17], steps[18]) = (0, 1000, 1624);
Check("Grenzen des Imports", (1449, 1624), salt.GetLimits(steps));
Check("Gewürze in Fass", 76.57, new SpiceDelivery(0, 3, 15314).Barrels);
Check("Ziele der Gewürzlieferung", "3 4 5 6", string.Join(" ", SpiceDelivery.GetDestinations(
    Enumerable.Range(0, 40).Select(id => new TownSnapshot { Id = (TownId)id })).Select(town => (int)town.Id).Order()));
Check("Mauerstufe", 1, new TownDetails { WallRings = new[] { new WallRing(1, 50, 0, 0), new WallRing(2, 10, 1, 20) } }.WallLevel);

Check("Fest mit allen Waren", 1.5, CelebrationCalculator.GetReputation(6));
Check("Fest mit drei Waren", 0.5, CelebrationCalculator.GetReputation(3));
Check("Fest ohne Waren", -1.0, CelebrationCalculator.GetReputation(1));
int[] feast = new int[24];
feast[(int)GoodId.Grain] = 300;
feast[(int)GoodId.Honey] = 99;
Check("Fest: Getreide reicht, Honig nicht", 1, CelebrationCalculator.CountSufficientGoods(feast, 100));

// --- Einkauf durch den Kontorverwalter ---
// Er kauft den Markt so weit leer, bis der Preis seine Grenze erreicht (Spielcode 0x004FF780 und 0x0052EC50).
Check<int?>("Holzpreis beim heutigen Bestand", 73, MarketPrice.GetBuyPriceAt(luebeck, GoodId.Timber, 160014 / 2000.0));
double keeps = MarketPrice.GetStockAtBuyPrice(luebeck, GoodId.Timber, 68)!.Value;
Check<int?>("Preisgrenze und Restbestand passen zusammen", 68, MarketPrice.GetBuyPriceAt(luebeck, GoodId.Timber, keeps));
Check<double?>("Unter jedem Marktpreis", null, MarketPrice.GetStockAtBuyPrice(luebeck, GoodId.Timber, 20));
// Wie Köln: Die Stadt stellt mehr Holz her, als sie braucht, baut aber an ihrer Mauer (12 Last je Woche).
TownSnapshot walled = new() { IsMarketOpen = true, NameDe = "K" };
new[] { 103383, 268149, 817269, 920652 }.CopyTo(walled.RawPriceThresholds, (int)GoodId.Timber * 4);
walled.RawGoods[(int)GoodId.Timber] = 200000;
walled.RawDailyProduction[(int)GoodId.Timber] = 8000;
walled.RawDailyCitizensConsumption[(int)GoodId.Timber] = 3000;
Check("Holz ohne Mauerbau", 17.0, SupplyPlanner.GetRouteLoad(walled, null, GoodId.Timber, 7).Collect);
TownDetails building = new() { WallRings = new[] { new WallRing(1, 9, 1, 16) } };
Check("Holz neben dem Mauerbau", 5.0, SupplyPlanner.GetRouteLoad(walled, building, GoodId.Timber, 7).Collect);
PurchaseAdvice advice = PurchasePlanner.GetAdvice(walled, building, GoodId.Timber, 5)!;
Check("Einkauf: Grundpreis plus ein Viertel", "68 5", $"{advice.HighestPrice} {advice.StockTarget}");
Check("Einkauf: zwei Wochen bleiben der Stadt", true, advice.TownKeeps >= 2 * (10.5 + 12));

// --- Verkauf durch den Kontorverwalter (Spielcode 0x0052EA80) ---
Check<int?>("Verkauf ohne Preisfaktor", null, MarketPrice.GetSellPriceAt(walled, GoodId.Timber, 10));
double soldTo = MarketPrice.GetStockAtSellPrice(luebeck, GoodId.Timber, 60)!.Value;
// Das Spiel rechnet mit 0,9 Goldstücken weniger; angezeigt ist der Preis am Ende deshalb um eins niedriger.
Check<int?>("Mindestpreis und Marktbestand passen zusammen", 59, MarketPrice.GetSellPriceAt(luebeck, GoodId.Timber, soldTo));
SaleAdvice sale = PurchasePlanner.GetSaleAdvice(luebeck, null, GoodId.Timber, 12.4)!;
Check("Verkauf: Rest aufgerundet, nie unter Grundpreis", true, sale.Reserve == 13 && sale.LowestPrice >= MarketPrice.GetBasePrice(GoodId.Timber));
Check("Überschuss darf bis zum Grundpreis verkauft werden", MarketPrice.GetBasePrice(GoodId.Timber),
    PurchasePlanner.GetSaleAdvice(luebeck, null, GoodId.Timber, 0, hasExcess: true)!.LowestPrice);

// --- Baufläche und Stadtgröße ---
// Kleine Musterstadt: Mauer von (10,10) bis (30,30), innen Bauland, ein Hafenfeld und fünf Fischerfelder.
byte[] map = Enumerable.Repeat((byte)0x10, BuildingLand.MapWidth * BuildingLand.MapHeight).ToArray();
for (int x = 10; x <= 30; x++)
{
    for (int y = 10; y <= 30; y++)
        map[x * BuildingLand.MapHeight + y] = x is 10 or 30 || y is 10 or 30 ? (byte)5 : (byte)0xA0;
}
map[20 * BuildingLand.MapHeight + 20] = 0x80;
for (int x = 40; x < 45; x++)
    map[x * BuildingLand.MapHeight + 40] = 0x1E;
Check("Baufläche ohne Mauer und Hafen", new BuildingLand(19 * 19 - 1, 3), BuildingLand.Measure(map, 2));
TownSnapshot inland = new();
TownDetails cologne = new() { Land = new BuildingLand(14474, 68) };
Check("Organisch: Durchschnittswert", 45000, TownSize.GetLargest(inland, cologne, BuildingStyle.Organic, 45000));
Check("Lückenlos ohne Fischer wie Köln", 67500, TownSize.GetLargest(inland, cologne, BuildingStyle.Seamless, 45000));
Check("Sechserblöcke", 52000, TownSize.GetLargest(inland, cologne, BuildingStyle.Blocks, 45000));
inland.RawProductionEfficiency[(int)GoodId.Fish] = 2000;
inland.FacilityProductivity[(int)BusinessId.FishermansHouse] = 1024;
Check("Lückenlos mit Fischern", 75000, TownSize.GetLargest(inland, cologne, BuildingStyle.Seamless, 45000));

// --- Vollversorgung ---
// Zwei Gebiete: Stadt A braucht je Woche 3,5 Last Getreide, Stadt B stellt 7 Last her und braucht nichts.
TownSnapshot hungry = new() { ArrayIndex = 0, Id = (TownId)0, NameDe = "A", CitizensPoor = 1000 };
hungry.RawDailyCitizensConsumption[0] = 1000;
TownSnapshot grower = new() { ArrayIndex = 1, Id = (TownId)1, NameDe = "B", CitizensPoor = 1000 };
grower.RawDailyProduction[0] = 2000;
grower.RawProductionEfficiency[0] = 2000;
grower.FacilityProductivity[(int)BusinessId.GrainFarm] = 1024;
var tables = new ConsumptionTables(
    new Dictionary<BusinessId, IReadOnlyDictionary<GoodId, double>>(),
    new Dictionary<BusinessId, IReadOnlyDictionary<GoodId, double>> { [BusinessId.GrainFarm] = new Dictionary<GoodId, double> { [GoodId.Grain] = 70 } },
    new Dictionary<int, double> { [1] = 1, [3] = 1.03, [6] = 1.06, [9] = 1.1 }, 1, 0.75, new Dictionary<BusinessId, double>())
{
    // Getreide kaufen nur Arme, Wein nur Reiche und Wohlhabende.
    CitizenConsumption = new Dictionary<GoodId, double[]> { [GoodId.Grain] = new double[] { 0, 0, 10 }, [GoodId.Wine] = new double[] { 10, 5, 0 } }
};
SupplyRegion[] areas =
{
    new("A", (TownId)0, new[] { new PlannedTown(hungry, null) }), new("B", (TownId)1, new[] { new PlannedTown(grower, null) })
};
SupplyPlan supply = SupplyPlanner.Create(areas, 7, tables, (_, _) => 1, ExpansionGoal.None);
Check("Ausgleich B nach A", 3.5, supply.Transfers.Single().Now);
Check("Ohne Ziel kein Neubau", 0, supply.Proposals.Count);
// Bs Getreide kommt aus fremden Betrieben. Wer nichts kaufen will, muss As Bedarf selbst herstellen.
Check("Ohne Marktkauf ein eigener Betrieb", 1,
    SupplyPlanner.Create(areas, 7, tables, (_, _) => 1, ExpansionGoal.OwnSupply).Proposals.Single().Count);
Check("Mit Marktkauf reicht der Überschuss", 0,
    SupplyPlanner.Create(areas, 7, tables, (_, _) => 1, ExpansionGoal.FullTowns, _ => 1000).Proposals.Count);
Check("Lademenge für 14 Tage", 7.0, SupplyPlanner.GetRouteLoad(hungry, null, GoodId.Grain, 14).Deliver);
Check("Reserve 7 Tage", 7.0, SupplyPlanner.GetRouteLoad(hungry, null, GoodId.Grain, 7, reserveDays: 7).Deliver);
RouteLoad fromMarket = SupplyPlanner.GetRouteLoad(grower, null, GoodId.Grain, 14);
Check("Rückfracht ganz vom Markt", "14 14", $"{fromMarket.Collect} {fromMarket.Buy}");
Check("Nur die Hälfte wird gebraucht", 0.5, SupplyPlanner.GetCollectShare(areas[1], GoodId.Grain, 3.5));
hungry.RawDailyCitizensConsumption[0] = 6000;
supply = SupplyPlanner.Create(areas, 7, tables, (_, _) => 1, ExpansionGoal.FullTowns, _ => 2000);
Check("Doppelte Einwohner, doppelter Bedarf", 42.0, supply.Supplies.Single(entry => entry.Region == "A" && entry.Good == GoodId.Grain).ConsumptionAfter);
Check("Neubau in B", 5, supply.Proposals.Single().Count);
Check("Reihenfolge enthält alle Neubauten", "5 5", $"{supply.Order.Sum(step => step.Count)} {supply.Order[^1].TotalCount}");
Check("Reihenfolge beginnt mit dem Mangel", GoodId.Grain, supply.Order[0].Good);
Check("Kein Schritt für eine gedeckte Ware", true, supply.Order.All(step => step.Good is null || step.CoverageBefore < 100));
// Eine laufende Mauer braucht Baustoffe; sie zählen zum Bedarf.
SupplyPlan wallPlan = SupplyPlanner.Create(new[] { new SupplyRegion("K", null, new[] { new PlannedTown(walled, building) }) }, 7, tables, (_, _) => 1, ExpansionGoal.None);
Check("Mauerbau zählt zum Bedarf (im Winter mehr Holz für Bürger)", "23,0 12", FormattableString.Invariant($"{wallPlan.Supplies.Single(entry => entry.Good == GoodId.Timber).Consumption:0.0} {wallPlan.Supplies.Single(entry => entry.Good == GoodId.Timber).Walls}").Replace('.', ','));
Check("Städtebeitrag", 7.0, supply.Supplies.Single(entry => entry.Region == "B" && entry.Good == GoodId.Grain).Towns.Single().Production);
Check("Neubau deckt den Bedarf", 100, supply.Supplies.Single(entry => entry.Region == "A" && entry.Good == GoodId.Grain).CoverageAfter);
// Neue Stellen verteilen sich gleich auf die Städte, auch wenn eine heute viel mehr Einwohner hat.
TownSnapshot village = new() { ArrayIndex = 2, Id = (TownId)2, NameDe = "C", CitizensPoor = 200 };
village.RawProductionEfficiency[0] = 2000;
village.FacilityProductivity[(int)BusinessId.GrainFarm] = 1024;
hungry.RawDailyCitizensConsumption[0] = 12000;
supply = SupplyPlanner.Create(new[] { new SupplyRegion("Hanse", null, new[] { hungry, grower, village }.Select(town => new PlannedTown(town, null)).ToList()) },
    7, tables, (_, _) => 1, ExpansionGoal.OwnSupply);
int[] newJobs = supply.Jobs.Where(entry => entry.Town != hungry).Select(entry => entry.JobsAfter).ToArray();
Check("Stellen je Stadt gleich verteilt", true, newJobs.Min() >= 60 && newJobs.Max() - newJobs.Min() <= 30);
// Nur Arme: Getreide reicht schon, also Wein, bis die 2000 neuen Einwohner Arbeit haben (500 Stellen, 16 Betriebe).
grower.RawProductionEfficiency[(int)GoodId.Wine] = 2000;
grower.FacilityProductivity[(int)BusinessId.Vineyard] = 1024;
var wineTables = new ConsumptionTables(
    tables.BusinessConsumptionPerWeek,
    new Dictionary<BusinessId, IReadOnlyDictionary<GoodId, double>>(tables.BusinessProductionPerWeek)
        { [BusinessId.Vineyard] = new Dictionary<GoodId, double> { [GoodId.Wine] = 10 } },
    tables.BusinessCountFactors, 1, 0.75, tables.WinterProductionFactors) { CitizenConsumption = tables.CitizenConsumption };
hungry.RawDailyCitizensConsumption[0] = 0;
supply = SupplyPlanner.Create(areas, 7, wineTables, (_, _) => 1, ExpansionGoal.MostCitizens, _ => 3000);
Check("Nur Arme: Wein schafft die übrigen Stellen", BusinessId.Vineyard, supply.Proposals.Single().Business);
Check("Nur Arme: Stellen für die neuen Einwohner", 480, supply.Jobs[1].JobsAfter);

// --- Importe in der Planung ---
// Volle Importmenge, weil der Verwalter laufend kauft; heute bremst der volle Markt sie auf ein Viertel.
TownDetails throttled = new() { Imports = new[] { new ImportInfo(GoodId.Salt, 2000, 512, 512) { HanseRawPerDay = 16000 } } };
Check("Import heute und mit laufendem Kauf", "1 4", $"{GoodFlow.Create(new TownSnapshot(), throttled, GoodId.Salt).Import * GameDefinitions.Goods[(int)GoodId.Salt].ScalingFactor / 7 / 2000:0} "
    + $"{GoodFlow.Create(new TownSnapshot(), throttled, GoodId.Salt, true).Import * GameDefinitions.Goods[(int)GoodId.Salt].ScalingFactor / 7 / 2000:0}");
// Fünf Städte verbrauchen je 7 Fass Gewürze in der Woche; vier davon können beliefert werden, die fünfte (Region B) hängt von ihnen ab.
TownSnapshot[] spiced = SpiceDelivery.GetDestinations(Enumerable.Range(0, 24).Select(id => new TownSnapshot { Id = (TownId)id }))
    .Append(Enumerable.Range(0, 24).Select(id => new TownSnapshot { Id = (TownId)id }).Last(town => !SpiceDelivery
        .GetDestinations(Enumerable.Range(0, 24).Select(id => new TownSnapshot { Id = (TownId)id })).Any(entry => entry.Id == town.Id))).ToArray();
foreach (TownSnapshot town in spiced)
    town.RawDailyCitizensConsumption[(int)GoodId.Spices] = 200;
Check("Gewürzkauf reicht der Hanse zwei Wochen", 70.0, PurchasePlanner.GetSpiceLimit(spiced));
SupplyPlan spicePlan = SupplyPlanner.Create(new SupplyRegion[]
{
    new("A", spiced[0].Id, spiced.Take(4).Select(town => new PlannedTown(town, null)).ToList()), new("B", spiced[4].Id, new[] { new PlannedTown(spiced[4], null) })
}, 7, tables, (_, _) => 1, ExpansionGoal.None);
Check("Gewürze für die andere Region", 7.0, Math.Round(spicePlan.Transfers.Single(entry => entry.Good == GoodId.Spices).Now, 6));
Check("Gewürzbedarf gedeckt", "100 100", string.Join(' ', spicePlan.Supplies.Where(entry => entry.Good == GoodId.Spices).Select(entry => entry.CoverageNow)));

// --- Neue Betriebe und Mauerbau: 24 Last Holz für 24 Teile in zwei Wochen, für neue Betriebe auf ein Jahr verteilt ---
walled.Id = (TownId)3;
building = new() { WallRings = new[] { new WallRing(1, 9, 0, 24) } };
supply = SupplyPlanner.Create(new[] { new SupplyRegion("K", null, new[] { new PlannedTown(walled, building) }) }, 7, tables, (_, _) => 1, ExpansionGoal.OwnSupply);
RegionSupply wood = supply.Supplies.Single(entry => entry.Good == GoodId.Timber);
Check("Mauerbau für neue Betriebe auf ein Jahr verteilt", Math.Round(12 - 24 / 52.0, 6), Math.Round(wood.Consumption - wood.ConsumptionAfter, 6));

// --- Konvoiplaner und Mauerbau ---
Check("Tempo Kraier leer", 173, SeaTravel.GetSpeed(ConvoyShipType.Kraier, 0));
Check("Tempo Kogge voll", 110, SeaTravel.GetSpeed(ConvoyShipType.Kogge, 100));
Check("Fahrzeit Schnigge", 5536 * 8 / 158 / 256.0, SeaTravel.GetDays(5536, ConvoyShipType.Schnigge, 0));
Check("Umlauf mit Hafenzeit", 4.0, SeaTravel.GetCycleDays(5536, 5536, ConvoyShipType.Kraier, 0, 4) - 2 * (SeaTravel.GetDays(5536, ConvoyShipType.Kraier, 0) - 1));
// Beladung aus dem Konvoi: Bedarf 10 Fass je Tag, Rückweg 2 Fass je Tag.
IReadOnlyList<RouteLoad> LoadFor(double days) => new[] { new RouteLoad(10 * days, 2 * days, 0) };
PlannedRoute PlanFor(int? capacity, bool returns = true) => RoutePlanner.Plan(5536, 5536, 4, ConvoyShipType.Kogge, 75,
    capacity is int barrels ? new RouteConvoy("A", "A", barrels, ConvoyShipType.Holk, new HashSet<string> { "Lübeck", "Riga" }, true) : null, LoadFor, _ => 1, returns);
PlannedRoute assumed = PlanFor(null), fitting = PlanFor(200), tight = PlanFor(20);
Check("Ohne Konvoi gilt die Annahme", "75 75", $"{assumed.OutwardPercent} {assumed.ReturnPercent}");
Check("Empfohlener Laderaum", Math.Round(assumed.OutwardBarrels / 0.75, 6), Math.Round(assumed.RecommendedBarrels, 6));
Check("Beladung passt zur Ladung", fitting.OutwardPercent, (int)Math.Ceiling(fitting.OutwardBarrels / 2));
Check("Rückfahrt leichter", true, fitting.ReturnPercent < fitting.OutwardPercent);
Check("Zu kleiner Konvoi", true, tight.OutwardPercent == 100 && Math.Abs(tight.MissingBarrels - (tight.OutwardBarrels - 20)) < 0.001);
Check("Rückfahrt ohne Fracht", 0, PlanFor(200, false).ReturnPercent);
// „Reste zurückholen“: Lieferung 10 Fass je Tag, dazu 3 Tage Reserve, die jedes Mal zurückfährt.
IReadOnlyList<RouteLoad> RationFor(double days) => new[] { new RouteLoad(10 * (days + 3), 0, 0) { IsRationed = true, Leftover = 30 }, new RouteLoad(0, 2 * days, 0) };
PlannedRoute rationedRoute = RoutePlanner.Plan(5536, 5536, 4, ConvoyShipType.Kogge, 75, null, RationFor, _ => 1);
Check("Reste brauchen Platz neben der Lieferung", 30.0, Math.Round(rationedRoute.LargestBarrels - rationedRoute.OutwardBarrels, 6));
Check("Reste fahren mit zurück", 30.0, Math.Round(rationedRoute.ReturnBarrels - 2 * rationedRoute.CycleDays, 6));
PlannedRoute heavyReturn = RoutePlanner.Plan(5536, 5536, 4, ConvoyShipType.Kogge, 75, null, days => new[] { new RouteLoad(2 * days, 0, 0), new RouteLoad(0, 10 * days, 0) }, _ => 1);
Check("Größere Rückfracht bestimmt den Laderaum", Math.Round(10 * heavyReturn.CycleDays / 0.75, 6), Math.Round(heavyReturn.RecommendedBarrels, 6));
Check("Ohne Reste kein zusätzlicher Platz", assumed.OutwardBarrels, assumed.LargestBarrels);
RouteConvoy[] fleet =
{
    new("A", "A", 900, ConvoyShipType.Kogge, new HashSet<string> { "Lübeck", "Riga" }, false),
    new("B", "B", 400, ConvoyShipType.Kogge, new HashSet<string> { "Lübeck", "Riga" }, true),
    new("C", "C", 990, ConvoyShipType.Kogge, new HashSet<string> { "Lübeck", "Riga", "Reval" }, true)
};
Check("Konvoi der Route", "B", RoutePlanner.FindConvoy(fleet, "Lübeck", "Riga")?.Key);
Check("Strafe einer ausgelosten Anklage", (2500, 8500), Charge.GetArbitraryFine(1_000_000));
Check("Anklagearten", "567", string.Concat(Enumerable.Range(0, 16).Where(kind => new Charge(0, (byte)kind, 0, "", 0, false).IsArbitrary)));
Check("Lager versorgt sich selbst", null, RoutePlanner.FindConvoy(fleet, "Lübeck", "Lübeck")?.Key);
Check("Angehaltene Route", null, RoutePlanner.FindConvoy(fleet.Take(1), "Lübeck", "Riga")?.Key);
Check("Kein Konvoi", null, RoutePlanner.FindConvoy(fleet, "Lübeck", "Reval")?.Key);
Check("Holk nicht nach Köln", false, SeaTravel.CanEnter(ConvoyShipType.Holk, true));
Check("Mauerbau 12.08.", true, WallBuildingSchedule.IsReminderDay(12, 8));
uint wallDay = (1308 * 365 + 223) * GameTime.UnitsPerDay; // 12.08.1308, 0 Uhr
Check("Wechsel auf 12.08.", true, WallBuildingSchedule.HasReminderDayBegun(wallDay - 5, wallDay + 3));
Check("Nur einmal am Tag", false, WallBuildingSchedule.HasReminderDayBegun(wallDay + 3, wallDay + 200));
Check("Tag beim Vorspulen übersprungen", true, WallBuildingSchedule.HasReminderDayBegun(wallDay - 5, wallDay + 300));
Check("Kein Ton beim Laden", false, WallBuildingSchedule.HasReminderDayBegun(wallDay - 190 * 256, wallDay));
Check("Menge im Liefervertrag", ((10, 100), (50, 500)), (PrinceCalculator.GetContractAmounts(GoodId.Grain), PrinceCalculator.GetContractAmounts(GoodId.Beer)));

// --- Abrechnungen: Lübeck am 27.12.1307 und Kontor Lübeck in der Vorwoche ---
var ledger = new byte[44];
foreach ((int index, int amount) in new[] { (0, 67760), (1, 9302), (3, 500), (5, 17420), (6, 34080), (9, 200) })
    BitConverter.GetBytes(amount).CopyTo(ledger, index * 4);
TreasuryMonth treasury = TreasuryMonth.Read(ledger);
Check("Stadtkasse Steuern", 77062, treasury.Amounts[0]);
Check("Stadtkasse Spenden minus Entnahmen", 300, treasury.Amounts[2]);
Check("Stadtkasse zusammen", 25862, treasury.Total);
Check("Stadtkasse Posten", TreasuryMonth.Names.Length, treasury.Amounts.Length);
var officeWeek = new OfficeWeek(22554, 69720, 31080, -160680, 1225, 0);
Check("Kontor Wochenergebnis", 81209, officeWeek.Result);
// Vom Nutzer im Spiel abgelesen: Summe 82434 und Prognose 64099.
Check("Kontor Summe im Spiel", 82434, officeWeek.GameTotal);
Check("Kontor Prognose im Spiel", 64099,
    OfficeWeek.GetForecast(new OfficeWeek(6448, 19920, 4440, -40667, 350, 0), officeWeek, 0x0748E7AF, 9, 175).GameTotal);
Check("Kontor Prognose am ersten Tag", 82434,
    OfficeWeek.GetForecast(new OfficeWeek(0, 0, 0, 0, 0, 0), officeWeek, 477414 * 256 + 250, 0, 175).GameTotal);
var memelLedger = new byte[44];
foreach ((int index, int amount) in new[] { (0, 19040), (1, 7308), (5, 20540) })
    BitConverter.GetBytes(amount).CopyTo(memelLedger, index * 4);
Check("Stadtkasse Memel seit Monatsbeginn", 5808, TreasuryMonth.Read(memelLedger).Total);

// --- Verlauf ---
// 27.12.1307 (Lübeck, Partie 1): die letzte Woche endete am 25.12.
uint now = (1307u * 365 + 360) * GameTime.UnitsPerDay + 100;
Check("Heute", "27.12.1307", GameTime.FormatDate(GameStatistics.GetPeriodTime(StatisticsSpan.Days, now, 0)));
Check("Letzte Woche", "25.12.1307", GameTime.FormatDate(GameStatistics.GetPeriodTime(StatisticsSpan.Weeks, now, 0)));
Check("Letzter Monat", "01.11.1307", GameTime.FormatDate(GameStatistics.GetPeriodTime(StatisticsSpan.Months, now, 0)));
Check("Vor zwölf Monaten", "01.11.1306", GameTime.FormatDate(GameStatistics.GetPeriodTime(StatisticsSpan.Months, now, 12)));
Check("Letztes Jahr", "01.01.1306", GameTime.FormatDate(GameStatistics.GetPeriodTime(StatisticsSpan.Years, now, 0)));

var townData = new byte[2 * TownPeriod.RecordSize];
BitConverter.GetBytes(34609).CopyTo(townData, TownPeriod.RecordSize + 0xC0);
foreach ((int group, int citizens) in new[] { (0, 1573), (1, 1782), (2, 5041), (3, 162) })
    BitConverter.GetBytes(citizens).CopyTo(townData, TownPeriod.RecordSize + 0x1E0 + 4 * group);
BitConverter.GetBytes(0x04000010u).CopyTo(townData, TownPeriod.RecordSize + 0x200);
var townPeriod = new TownPeriod(now, townData);
Check("Verlauf Getreide", 34609 / 2000.0, townPeriod.GetGood(1, GoodSeries.Stock, GoodId.Grain)!.Value);
Check("Verlauf Einwohner", 8558, townPeriod.GetCitizens(1)!.Value);
Check("Verlauf Stadt fehlt", true, townPeriod.GetCitizens(2) is null);
Check("Verlauf Ereignisse", "Belagerung, Hafen zugefroren", string.Join(", ", TownEvents.GetNames(townPeriod.GetConditions(1))));

DailyRecord CreateDay(int daysAgo, int gold) => new(now - (uint)daysAgo * GameTime.UnitsPerDay, new[]
{
    new TownRecord(9) { Treasury = gold, Reputation = 12.5f, Garrison = 40, Occupancy = new[] { 90, 95, 100 }, PrinceFavor = 77, Conditions = 0x10,
        BuyPrices = Enumerable.Range(100, 20).ToArray(), SellPrices = Enumerable.Range(200, 20).ToArray() }
});
string historyDirectory = Path.Combine(Path.GetTempPath(), $"p3tool-test-{Guid.NewGuid():N}");
var store = new HistoryStore(historyDirectory);
foreach ((int daysAgo, int gold) in new[] { (3, 100), (2, 200), (2, 999), (0, 600) })
    store.Add("partie", CreateDay(daysAgo, gold));
Check("Verlauf ohne Fehler", true, store.Error is null);
string historyFile = Directory.GetFiles(historyDirectory).Single();
File.AppendAllText(historyFile, "abgebrochen");
store = new HistoryStore(historyDirectory);
// Ein älterer Spielstand überschreibt den Tag, ohne spätere Tage zu verlieren.
store.Add("partie", CreateDay(2, 300));
store = new HistoryStore(historyDirectory);
store.Add("partie", CreateDay(0, 600));
IReadOnlyList<DailyRecord> recorded = store.GetDays(now);
Check("Verlauf Tage", 3, recorded.Count);
Check("Verlauf neuester Eintrag gilt", 300, recorded[1].GetTown(9)!.Treasury!.Value);
Check("Verlauf Preis", 219, recorded[1].GetTown(9)!.SellPrices[19]);
Check("Verlauf nur bis heute", 2, store.GetDays(now - GameTime.UnitsPerDay).Count);
store.Add("andere", CreateDay(0, 1));
Check("Verlauf je Partie", 1, store.GetDays(now).Count);
// Dateien der ersten Fassung kennen den Kontorbestand nicht; beim nächsten neuen Tag werden sie vollständig umgeschrieben.
string oldFile = historyFile;
var oldBytes = new List<byte>("P3V1"u8.ToArray());
foreach (int daysAgo in new[] { 5, 4 })
    oldBytes.AddRange(CreateDay(daysAgo, 700 + daysAgo).ToBytes()[..^1]);
File.WriteAllBytes(oldFile, oldBytes.ToArray());
store = new HistoryStore(historyDirectory);
var stocked = new DailyRecord(now, new[] { new TownRecord(9) { OfficeStock = Enumerable.Range(0, TownRecord.GoodCount).Select(good => good * 2000).ToArray() } });
store.Add("partie", stocked);
Check("Alte Verlaufsdatei lesbar", true, store.Error is null);
store = new HistoryStore(historyDirectory);
store.Add("partie", stocked);
IReadOnlyList<DailyRecord> converted = store.GetDays(now);
Check("Alte Tage bleiben erhalten", "705,704,", string.Join(",", converted.Select(day => day.GetTown(9)!.Treasury)));
Check("Kontorbestand gespeichert", 38_000, converted[2].GetTown(9)!.OfficeStock![19]);
Check("Kontorbestand alter Tage unbekannt", true, converted[0].GetTown(9)!.OfficeStock is null);
Check("Keine Zwischendatei übrig", 0, Directory.GetFiles(historyDirectory, "*.neu").Length);
Directory.Delete(historyDirectory, recursive: true);

var place = new HistoryPlace(9, "Lübeck", 1);
var history = new HistorySource(null, recorded, now, new[] { place }, Array.Empty<HistoryPlace>());
HistoryTopic treasuryTopic = HistoryTopics.All.Single(topic => topic.Name == "Stadt: Stadtkasse");
HistoryChart dayChart = HistoryTopics.Create(treasuryTopic, history, StatisticsSpan.Days, place, null).Single();
Check("Lücke bleibt Lücke", "100,300,,600", string.Join(",", dayChart.Series[0].Values));
Check("Lücke ist gekennzeichnet", "False,False,True,False", string.Join(",", dayChart.Points.Select(point => point.IsMissing)));
var gameDays = Enumerable.Range(0, 4).Select(index => new TownPeriod(now / 256 * 256 - (uint)(3 - index) * GameTime.UnitsPerDay, townData)).ToList();
var gameHistory = history with { Statistics = new GameStatistics(new Dictionary<StatisticsSpan, IReadOnlyList<TownPeriod>> { [StatisticsSpan.Days] = gameDays }, new Dictionary<int, IReadOnlyDictionary<StatisticsSpan, IReadOnlyList<MerchantPeriod>>>()) };
HistoryChart gapChart = HistoryTopics.Create(treasuryTopic, gameHistory, StatisticsSpan.Days, place, null).Single();
Check("Belagerung auch an nicht aufgezeichneten Tagen", 4, gapChart.Points.Count(point => point.Events.Contains("Belagerung")));
Check("Tage mit Belagerung ohne Zusatz", "Belagerung, Hafen zugefroren", gapChart.Points[0].EventText);
var gameYears = Enumerable.Range(0, 2).Select(index => new TownPeriod(GameStatistics.GetPeriodTime(StatisticsSpan.Years, now, 1 - index), townData)).ToList();
var yearHistory = history with { Statistics = new GameStatistics(new Dictionary<StatisticsSpan, IReadOnlyList<TownPeriod>> { [StatisticsSpan.Years] = gameYears }, new Dictionary<int, IReadOnlyDictionary<StatisticsSpan, IReadOnlyList<MerchantPeriod>>>()) };
HistoryChart yearChart = HistoryTopics.Create(HistoryTopics.All.Single(topic => topic.Name == "Stadt: Schiffsankünfte"), yearHistory, StatisticsSpan.Years, place, null).Single();
Check("Belagerung im Jahr gilt nur zeitweise", "True, zeitweise: Belagerung, Hafen zugefroren", $"{yearChart.Points[0].IsLongPeriod}, {yearChart.Points[0].EventText}");
HistoryChart citizenChart = HistoryTopics.Create(HistoryTopics.All.Single(topic => topic.Name == "Stadt: Einwohner gesamt und nach Gruppen"), gameHistory, StatisticsSpan.Days, place, null).Single();
Check("Einwohner: Gesamt ist die Summe der Gruppen", citizenChart.Series[0].Values[3], citizenChart.Series.Skip(1).Sum(series => series.Values[3]));
HistoryChart weekChart = HistoryTopics.Create(treasuryTopic, history, StatisticsSpan.Weeks, place, null).Single();
Check("Wochenmittel mit laufender Woche", "200,600", string.Join(",", weekChart.Series[0].Values));
uint roundDay = GameTime.FromDate(1307, 11, 20);
var rounds = history with { CurrentTime = GameTime.FromDate(1308, 1, 11), RouteResults = new[]
{
    new RouteResult(roundDay, "Adler", false, 500), new RouteResult(roundDay + GameTime.UnitsPerDay, "Möwe", true, -200), new RouteResult(GameTime.FromDate(1308, 1, 2), "Adler", false, 40)
} };
HistoryChart allRounds = HistoryTopics.Create(HistoryTopics.Routes, rounds, StatisticsSpan.Months, null, null, isWholeHanse: true).Single();
Check("Routen: Gewinne und Verluste je Monat werden verrechnet", "300|0|40", string.Join("|", allRounds.Series[0].Values.OfType<double>()));
Check("Routen: jede Route hat ihre eigene Grafik", "Adler,Möwe (Konvoi)", string.Join(",", HistoryTopics.Create(HistoryTopics.Routes, rounds, StatisticsSpan.Months, null, null).Select(chart => chart.Title)));
HistoryTopic officeTopic = HistoryTopics.All.Single(topic => topic.Name == "Ware: Bestand in deinen Kontoren");
var officeHistory = history with { Records = converted, Towns = new[] { place, new HistoryPlace(10, "Riga", 2) } };
GoodSelection[] chosen = { new(GoodId.Grain, 1), new(GoodId.Beer, 0), new(GoodId.Fish, 3) };
IReadOnlyList<HistoryChart> officeCharts = HistoryTopics.CreateForGoods(officeTopic, officeHistory, StatisticsSpan.Days, null, chosen);
Check("Kontorbestand: Städte ohne Kontor entfallen, Last und Fass getrennt", officeCharts.Select(chart => chart.Unit).Distinct().Count(), officeCharts.Count);
Check("Kontorbestand: jede Ware eine Linie", 3, officeCharts.Sum(chart => chart.Series.Count));
Check("Kontorbestand: feste Farben", "0,1,3", string.Join(",", officeCharts.SelectMany(chart => chart.Series).Select(series => series.Color).Order()));
HistoryChart garrisonChart = new("", "", dayChart.Points, new[] { dayChart.Series[0] with { Name = "a" }, dayChart.Series[0] with { Name = "b" } });
Check("Ausblenden behält die Farbe", "b1", HistoryTopics.Filter(new[] { garrisonChart }, new HashSet<string> { "a" }).Single().Series.Select(series => series.Name + series.Color).Single());
Check("Ansehen immer mit Kommastelle", 12.0.ToString("N1"), (dayChart with { ShowsDecimal = true }).Format(12));
Check("Datum in Spielzeit und zurück", "(1307, 11, 20)", GameTime.ToDate(roundDay).ToString());
Check("Briefkategorie: Autohandel gehört zu den Handelsinfos", "Handelsinfos", LetterCategories.GetName(LetterCategories.AutoTrade)!);
Check("Jedes Thema baut Grafiken", true, HistoryTopics.All.All(topic =>
    HistoryTopics.Create(topic, history, StatisticsSpan.Months, topic.IsMerchantTopic ? null : place, null) is not null));

// --- Kneipen-Suche: Häkchen bestimmen die angezeigten Gastarten ---
var noGuests = new HashSet<string>();
var oneGuest = new HashSet<string> { "Pirat" };
var twoGuests = new HashSet<string> { "Pirat", "Auftrag" };
Check("Ohne Häkchen alle Gäste", true, TavernFilter.IsShown(noGuests, "Matrosen"));
Check("Angehakter Gast", true, TavernFilter.IsShown(oneGuest, "Pirat"));
Check("Nicht angehakter Gast", false, TavernFilter.IsShown(oneGuest, "Matrosen"));
Check("Eine Gastart ohne Farbe", false, TavernFilter.UseColors(oneGuest));
Check("Mehrere Gastarten mit Farbe", true, TavernFilter.UseColors(twoGuests));
Check("Ohne Häkchen mit Farbe", true, TavernFilter.UseColors(noGuests));

// --- Übersetzungen ---
if (TextKeys.FindSourceDirectory() is string sourceDirectory)
{
    foreach (string error in TextKeys.FindErrors(sourceDirectory, TextKeys.Collect(sourceDirectory)))
        Check(error, true, false);
}

Console.WriteLine(failures == 0 ? $"Alle {checks} Prüfungen bestanden." : $"{failures} von {checks} Prüfungen gescheitert.");
return failures == 0 ? 0 : 1;
