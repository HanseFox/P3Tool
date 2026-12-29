namespace Diagnostic;

/// <summary>
/// Briefkategorien des Spiels. Die Zuordnung je Briefart steht im Programm (englische Fassung 0x6C0198);
/// der Briefkasten des Spiels filtert nach denselben vier Gruppen.
/// </summary>
public static class LetterCategories
{
    public const byte AutoTrade = 0x07, MarriageBroker = 0x21, MarriageOffer = 0x22;

    // Stellen 0x00 bis 0x85: 1 amtlich, 2 persönlich, 3 Handel, 4 öffentlich.
    private const string Categories =
        "2332224324114444432112222122422222242223222211112112241144414123" +
        "4112442111111222222444444432121422231133332111111442221112212112" +
        "121211";

    private static readonly string[] Names = { L.T("Amtliche Schreiben"), L.T("Persönliche Briefe"), L.T("Handelsinfos"), L.T("Öffentliche Nachrichten") };

    /// <summary>Reihenfolge wie im Spiel.</summary>
    public static readonly string[] All = { Names[3], Names[0], Names[1], Names[2] };

    public static string? GetName(int letterKind) => letterKind < Categories.Length ? Names[Categories[letterKind] - '1'] : null;

    /// <summary>Datum im Kopf eines Briefs; Bit 7 des Monats bedeutet „ungelesen“.</summary>
    public static uint GetTime(ReadOnlySpan<byte> letter) =>
        GameTime.FromDate(BitConverter.ToUInt16(letter[2..]), Math.Clamp((letter[1] & 0x7F) + 1, 1, 12), Math.Max((int)letter[0], 1));
}

/// <summary>
/// Aufträge und Geschichtsereignisse nach ihrer Nummer in scripts\missions_*.ini. Beide laufen im Spiel als kleine
/// Drehbücher (Ordner missions_addon) und stehen deshalb unter derselben Terminart.
/// </summary>
public static class MissionNames
{
    private static readonly Dictionary<int, string> Missions = new()
    {
        [0] = L.T("Betrunkene Mannschaft"),
        [1] = L.T("Schiff in schlechtem Zustand"),
        [2] = L.T("Plündernde Horden"),
        [3] = L.T("Waren verstecken"),
        [4] = L.T("Waren für eine Hochzeit"),
        [5] = L.T("Lagerplatz vermieten"),
        [6] = L.T("Warenaufkäufer"),
        [7] = L.T("Bitte um eine Spende"),
        [8] = L.T("Schmuggelfahrt"),
        [9] = L.T("Transportauftrag"),
        [10] = L.T("Schiff eines Konkurrenten versenken"),
        [11] = L.T("Piraten vernichten"),
        [12] = L.T("Schatzkarte"),
        [13] = L.T("Kurierfahrt mit einem Reisenden"),
        [14] = L.T("Klabautermann"),
        [15] = L.T("Flüchtigen mitnehmen"),
        [16] = L.T("Patrouillenfahrt"),
        [17] = L.T("Wettbewerb um Ansehen"),
        [18] = L.T("Wettrennen der Händler"),
        [19] = L.T("Konkurrenten anschwärzen"),
        [20] = L.T("Warentausch"),
        [21] = L.T("Wettbewerb mit Schatzkarten"),
        [22] = L.T("Einbrecher"),
        [23] = L.T("Pirat")
    };

    // Die Jahreszahl ist die Nummer; ein zweites oder drittes Ereignis im selben Jahr zählt 1000 weiter.
    private static readonly Dictionary<int, string> HistoricEvents = new()
    {
        [1305] = L.T("Clemens V. wird Papst"),
        [1309] = L.T("Der Papst zieht nach Avignon"),
        [1314] = L.T("Ludwig IV. wird König"),
        [1316] = L.T("Erste Papstwahl in Avignon"),
        [1323] = L.T("Der Papst erkennt König Ludwig nicht an"),
        [1324] = L.T("Ludwig IV. wird gebannt"),
        [1327] = L.T("Eduard III. wird König von England"),
        [2327] = L.T("Ludwig der Bayer wird der Ketzerei beschuldigt"),
        [1328] = L.T("Kaiserkrönung Ludwigs IV."),
        [1330] = L.T("Eduard III. lässt Mortimer töten"),
        [1334] = L.T("Benedikt XII. wird Papst"),
        [1338] = L.T("Ludwig IV. fordert den Papst heraus"),
        [1339] = L.T("Der Hundertjährige Krieg beginnt"),
        [1342] = L.T("Clemens VI. wird Papst"),
        [1346] = L.T("Karl IV. wird König"),
        [2346] = L.T("Schlacht von Crécy"),
        [1347] = L.T("Tod Ludwigs des Bayern"),
        [1348] = L.T("Gründung der Universität Prag"),
        [1349] = L.T("Judenverfolgungen in deutschen Städten"),
        [1352] = L.T("Innozenz VI. wird Papst"),
        [1355] = L.T("Kaiserkrönung Karls IV."),
        [1356] = L.T("Goldene Bulle verbietet Städtebünde"),
        [1360] = L.T("Frieden zwischen England und Frankreich"),
        [1362] = L.T("Sturmflut an der Nordsee"),
        [2362] = L.T("Innozenz VI. stirbt"),
        [3362] = L.T("Urban V. wird Papst"),
        [1367] = L.T("Der Papst kehrt nach Rom zurück"),
        [1368] = L.T("Zweite Italienreise Karls IV."),
        [1369] = L.T("Der Hundertjährige Krieg bricht wieder aus"),
        [1370] = L.T("Unruhen vertreiben den Papst aus Rom"),
        [2370] = L.T("Gregor XI. wird Papst"),
        [1372] = L.T("Seeschlacht von La Rochelle"),
        [1375] = L.T("Karl IV. besucht Lübeck"),
        [1377] = L.T("Der Papst zieht endgültig nach Rom"),
        [1378] = L.T("Papstwahl in Rom"),
        [2378] = L.T("Das Große Schisma beginnt"),
        [3378] = L.T("Tod Karls IV."),
        [1384] = L.T("Knochenhaueraufstand in Lübeck"),
        [1390] = L.T("Erste Papiermühle in Deutschland"),
        [1417] = L.T("Ende des Großen Schismas"),
        [1429] = L.T("Johanna von Orléans befreit Orléans"),
        [1431] = L.T("Johanna von Orléans wird verbrannt"),
        [1453] = L.T("Der Hundertjährige Krieg endet"),
        [1456] = L.T("Die Gutenberg-Bibel erscheint"),
        [1492] = L.T("Entdeckung Amerikas"),
        [1517] = L.T("95 Thesen gegen den Ablasshandel"),
        [1543] = L.T("Tod des Nikolaus Kopernikus"),
        [1669] = L.T("Letzter Hansetag in Lübeck")
    };

    public static string GetTitle(int number) =>
        Missions.TryGetValue(number, out string? mission) ? L.F($"Auftrag: {mission}")
        : HistoricEvents.TryGetValue(number, out string? historic) ? L.F($"Geschichte: {historic}")
        : number switch
        {
            >= 100 and < 200 => L.F($"Auftrag der Kampagne 1 (Nr. {number})"),
            < 300 and >= 200 => L.F($"Auftrag der Kampagne 2 (Nr. {number})"),
            < 400 and >= 300 => L.F($"Auftrag der Kampagne 3 (Nr. {number})"),
            >= 400 and < 1000 => L.F($"Auftrag eines Szenarios (Nr. {number})"),
            _ => L.F($"Auftrag Nr. {number}")
        };
}
