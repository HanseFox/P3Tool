using System.Globalization;
using System.Text;

namespace Diagnostic;

public enum TownId : byte
{
    Edinburgh = 0,
    Newcastle = 1,
    Scarborough = 2,
    Boston = 3,
    London = 4,
    Bruges = 5,
    Haarlem = 6,
    Harlingen = 7,
    Groningen = 8,
    Cologne = 9,
    Bremen = 10,
    Ripen = 11,
    Hamburg = 12,
    Flensburg = 13,
    Luebeck = 14,
    Rostock = 15,
    Bergen = 16,
    Stavanger = 17,
    Toensberg = 18,
    Oslo = 19,
    Aalborg = 20,
    Goeteborg = 21,
    Naestved = 22,
    Malmoe = 23,
    Ahus = 24,
    Stockholm = 25,
    Visby = 26,
    Helsinki = 27,
    Stettin = 28,
    Ruegenwald = 29,
    Gdansk = 30,
    Torun = 31,
    Koenigsberg = 32,
    Memel = 33,
    Windau = 34,
    Riga = 35,
    Pernau = 36,
    Reval = 37,
    Ladoga = 38,
    Novgorod = 39,
    Unknown = 255
}

public enum GoodId : byte
{
    Grain = 0,      // Getreide
    Meat = 1,       // Fleisch
    Fish = 2,       // Fisch
    Beer = 3,       // Bier
    Salt = 4,       // Salz
    Honey = 5,      // Honig
    Spices = 6,     // Gewürze
    Wine = 7,       // Wein
    Cloth = 8,      // Tuch
    Skins = 9,      // Felle
    WhaleOil = 10,  // Tran / Walöl
    Timber = 11,    // Holz
    IronGoods = 12, // Eisenwaren
    Leather = 13,   // Leder
    Wool = 14,      // Wolle
    Pitch = 15,     // Pech
    PigIron = 16,   // Eisenerz
    Hemp = 17,      // Hanf
    Pottery = 18,   // Keramik
    Bricks = 19,    // Ziegel
    Sword = 20,     // Schwerter
    Bow = 21,       // Bogen
    Crossbow = 22,  // Armbrüste
    Carbine = 23    // Musketen
}

public enum BusinessId : byte
{
    Militia = 0x00,
    Shipyard = 0x01,
    Construction = 0x02,
    Weaponsmith = 0x03,
    HuntingLodge = 0x04,
    FishermansHouse = 0x05,
    Brewery = 0x06,
    Workshop = 0x07,
    Apiary = 0x08,
    GrainFarm = 0x09,
    CattleFarm = 0x0A,
    Sawmill = 0x0B,
    WeavingMill = 0x0C,
    Saltery = 0x0D,
    Ironsmelter = 0x0E,
    SheepFarm = 0x0F,
    Vineyard = 0x10,
    Pottery = 0x11,
    Brickworks = 0x12,
    Pitchmaker = 0x13,
    HempFarm = 0x14
}

public record GoodInfo(GoodId Id, string NameDe, string NameEn, string Unit, int ScalingFactor);

public sealed record ShipSnapshot(
    ushort Index,
    string Name,
    ushort? MerchantId,
    string DestinationTown,
    string LastTown,
    int X,
    int Y,
    string Cargo);

public sealed class ShipInfo
{
    public ushort Index { get; set; }
    public string Name { get; set; } = string.Empty;
    public ushort? MerchantId { get; set; }
    public string? MerchantName { get; set; }
    public ushort? ConvoyId { get; set; }

    /// <summary>Tabellenplatz des nächsten Schiffs im selben Konvoi; nur für Konvois von Bedeutung.</summary>
    public ushort NextInConvoy { get; set; }
    public string DestinationTown { get; set; } = string.Empty;
    public string LastTown { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public string Cargo { get; set; } = string.Empty;
    public ushort StatusRaw { get; set; }
    public string StatusText => GameDefinitions.FormatShipStatus(StatusRaw);

    /// <summary>Drehrichtung auf der Seekarte, 0 bis 15; zugleich Nummer des Schiffsbilds.</summary>
    public int Direction { get; set; }

    /// <summary>Fährt mit automatischem Handel.</summary>
    public bool IsAutoTrading { get; set; }

    /// <summary>Zeigt auf der Seekarte ein schwarzes Wappen: Pirat oder fremdes Schiff unter falscher Flagge.</summary>
    public bool IsPirate { get; set; }

    public byte TypeRaw { get; set; }
    public string TypeName => TypeRaw switch
    {
        0 => L.T("Schnigge"),
        1 => L.T("Kraier"),
        2 => L.T("Kogge"),
        3 => L.T("Holk"),
        _ => L.F($"Unbekannt ({TypeRaw})")
    };

    /// <summary>Ausbaustufe 1 (nicht ausgebaut) bis 3.</summary>
    public int UpgradeLevel { get; set; }

    /// <summary>Zustand in Prozent, abgerundet; null, wenn er nicht lesbar ist.</summary>
    public int? ConditionPercent { get; set; }

    /// <summary>Laderaum in Fass (1 Last = 10 Fass).</summary>
    public int CapacityBarrels { get; set; }

    /// <summary>Von Waren belegter Laderaum in Fass, ohne Schiffswaffen und zusätzliche Matrosen.</summary>
    public double LoadedBarrels { get; set; }

    /// <summary>Einkaufswert der Ladung; null, wenn das Spiel keinen führt (Computer-Händler).</summary>
    public int? CargoValue { get; set; }

    /// <summary>Anzahl je Schiffswaffe in der Reihenfolge von <see cref="ShipWeapons.Names"/>.</summary>
    public int[] Weapons { get; set; } = new int[ShipWeapons.Names.Length];
    public string WeaponsText => ShipWeapons.Format(Weapons);
    public int? Cutlasses { get; set; }

    /// <summary>Voraussichtliche Ankunft am Ziel; null, wenn das Schiff nicht unterwegs ist.</summary>
    public uint? ArrivalTimeRaw { get; set; }
    public uint CurrentTimeRaw { get; set; }
    public string ArrivalText => ArrivalTimeRaw is uint arrival
        ? GameTime.FormatArrival(arrival, CurrentTimeRaw)
        : string.Empty;

    /// <summary>Autoroute des Schiffs oder seines Konvois; null ohne Autoroute.</summary>
    public TradeRoute? Route { get; set; }
    public string RouteText => Route?.StatusText ?? string.Empty;
    public string RepairTowns => Route?.RepairTowns ?? string.Empty;

    /// <summary>Kapitän an Bord; null, wenn das Schiff keinen hat.</summary>
    public CaptainInfo? Captain { get; set; }

    /// <summary>Matrosen an Bord; null bei gesunkenen Schiffen.</summary>
    public ushort? Sailors { get; set; }

    /// <summary>Wochenlohn wie im Spiel: Kapitän und Matrosen zusammen; null ohne Besitzer.</summary>
    public int? WeeklyWage => MerchantId is null || Sailors is not ushort sailors
        ? null
        : 7 * (SailorDailyWage * sailors + (Captain?.DailyWage ?? HelmsmanBonus));

    // Ohne Kapitän ist einer der Matrosen Steuermann und verdient das Doppelte.
    private int HelmsmanBonus => Sailors > 0 ? SailorDailyWage : 0;

    private const int SailorDailyWage = 2;
}

/// <summary>Schiffswaffen: Namen wie in der deutschen Spielausgabe, Reihenfolge wie im Speicher.</summary>
public static class ShipWeapons
{
    public static readonly (string Singular, string Plural)[] Names =
    {
        (L.T("kleine Blide"), L.T("kleine Bliden")),
        (L.T("kleines Werk"), L.T("kleine Werke")),
        (L.T("große Blide"), L.T("große Bliden")),
        (L.T("großes Werk"), L.T("große Werke")),
        (L.T("Bombarde"), L.T("Bombarden")),
        (L.T("Kanone"), L.T("Kanonen"))
    };

    /// <summary>Zählt die Waffen; Plätze mit größeren Werten sind leer, gesperrt oder zweiter Platz einer großen Waffe.</summary>
    public static int[] Count(ReadOnlySpan<byte> slots)
    {
        var counts = new int[Names.Length];
        foreach (byte slot in slots)
        {
            if (slot < counts.Length)
                counts[slot]++;
        }

        return counts;
    }

    public static string Format(int[] counts) => string.Join(", ", counts
        .Select((count, weapon) => (count, name: count == 1 ? Names[weapon].Singular : Names[weapon].Plural))
        .Where(entry => entry.count > 0)
        .Select(entry => $"{entry.count} {entry.name}"));
}

/// <summary>Kapitän mit Fähigkeiten in Punkten (0 bis 250; je 50 Punkte eine Stufe).</summary>
public sealed record CaptainInfo(
    string? Name, int? Age, byte Navigation, byte Trade, byte Combat, ushort DailyWage)
{
    // 590 × 32 Tage: Ab hier kann die Prüfung im Spiel (0x4DD029) gelingen, mit jedem Lebensjahr wahrscheinlicher.
    private const uint RetirementDays = 590 * 32;

    public string DisplayName => Name ?? L.T("Name nicht lesbar");

    /// <summary>Hat seinen Abschied angekündigt und verlässt das Schiff im Hafen.</summary>
    public bool IsLeaving { get; init; }
    public uint BirthTimeRaw { get; init; }

    /// <summary>Alt genug, um jederzeit seinen Abschied ankündigen zu können (rund 51 Jahre und 8 Monate).</summary>
    public bool MayRetire(uint currentTime) =>
        BirthTimeRaw != 0 && currentTime > BirthTimeRaw && currentTime - BirthTimeRaw >= RetirementDays * GameTime.UnitsPerDay;

    /// <summary>Stufe wie im Spiel abgerundet, auf Wunsch mit einer (ebenfalls abgerundeten) Nachkommastelle.</summary>
    public static double GetLevel(byte points, bool withDecimal) =>
        withDecimal ? points / 5 / 10.0 : points / 50;

    public static string FormatLevel(byte points, bool withDecimal) =>
        withDecimal ? $"{points / 50}{CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator}{points % 50 / 5}" : $"{points / 50}";
}

public sealed record MerchantBusinessEntry(
    BusinessId BusinessType,
    byte TownIndex,
    string TownName,
    double Count);

/// <summary>
/// Rechnet Spielzeit-Rohwerte um (365 Tage je Jahr ohne Schaltjahre, 256 Einheiten je Tag).
/// </summary>
public static class GameTime
{
    public const uint UnitsPerDay = 256;
    private const uint DaysPerYear = 365;

    // Ausgeschrieben, weil Tag und Monat als Zahlen im Englischen mehrdeutig sind.
    private static readonly string[] EnglishMonths = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

    public static (int Year, int Month, int Day) ToDate(uint rawTime)
    {
        uint days = rawTime / UnitsPerDay;
        // 2001 ist kein Schaltjahr und dient nur zur Umrechnung des Jahrestags.
        DateTime dayOfYear = new DateTime(2001, 1, 1).AddDays(days % DaysPerYear);
        return ((int)(days / DaysPerYear), dayOfYear.Month, dayOfYear.Day);
    }

    public static string FormatBirth(uint birthTime, uint currentTime)
    {
        if (GetAge(birthTime, currentTime) is not int age)
            return L.T("nicht lesbar");

        return L.F($"{FormatDate(birthTime)} · {age} {(age == 1 ? L.T("Jahr") : L.T("Jahre"))} alt");
    }

    /// <summary>Ankunft mit Datum und Restzeit in Tagen; Überfälliges (Einlaufen in den Hafen) als „in Kürze“.</summary>
    public static string FormatArrival(uint arrivalTime, uint currentTime)
    {
        if (arrivalTime <= currentTime)
            return L.T("in Kürze");

        double days = (arrivalTime - currentTime) / (double)UnitsPerDay;
        return L.F($"{FormatDate(arrivalTime)} (in {days.ToString("0.0", CultureInfo.CurrentCulture)} Tagen)");
    }

    public static string FormatDate(uint rawTime)
    {
        (int year, int month, int day) = ToDate(rawTime);
        return L.Current switch
        {
            Language.English => $"{day} {EnglishMonths[month - 1]} {year}",
            Language.French => $"{day:00}/{month:00}/{year}",
            _ => $"{day:00}.{month:00}.{year}"
        };
    }

    /// <summary>Umkehrung von <see cref="ToDate"/>, Beginn des Tages.</summary>
    public static uint FromDate(int year, int month, int day) =>
        ((uint)year * DaysPerYear + (uint)(new DateTime(2001, month, 1).DayOfYear - 1 + day - 1)) * UnitsPerDay;

    /// <summary>Alter in vollendeten Jahren; null, wenn die Werte nicht zusammenpassen.</summary>
    public static int? GetAge(uint birthTime, uint currentTime)
    {
        if (birthTime == 0 || birthTime > currentTime)
            return null;

        uint ageInDays = currentTime / UnitsPerDay - birthTime / UnitsPerDay;
        return (int)(ageInDays / DaysPerYear);
    }
}

public sealed record ChildInfo(string? Name, bool IsDaughter, uint BirthTimeRaw)
{
    public string Format(uint currentTime) =>
        L.F($"{Name ?? L.T("Name nicht lesbar")} · {(IsDaughter ? L.T("Tochter") : L.T("Sohn"))} · geboren am {GameTime.FormatBirth(BirthTimeRaw, currentTime)}");
}

public sealed class MerchantInfo
{
    public ushort Index { get; set; }
    public string Name { get; set; } = string.Empty;
    public byte? HometownIndex { get; set; }
    public string Hometown { get; set; } = string.Empty;
    public int? Money { get; set; }
    public uint BirthTimeRaw { get; set; }

    /// <summary>Geburtsdatum des Ehepartners; null, wenn der Händler nicht verheiratet ist.</summary>
    public uint? SpouseBirthTimeRaw { get; set; }
    public string? SpouseName { get; set; }
    public uint? WeddingTimeRaw { get; set; }
    public string SpouseHometown { get; set; } = string.Empty;
    public byte ChildrenCount { get; set; }

    /// <summary>Kinder, ältestes zuerst; null, wenn sie nicht lesbar sind.</summary>
    public List<ChildInfo>? Children { get; set; }
    public bool IsPlayer { get; set; }

    /// <summary>
    /// False bei Händlern, deren Kontor das Spiel nicht anzeigt (Merchant +0x118 = 0).
    /// </summary>
    public bool HasVisibleOffices { get; set; } = true;
    public List<string> OfficeTowns { get; set; } = new();
    public List<MerchantBusinessEntry> Businesses { get; set; } = new();
    public string? BusinessDataError { get; set; }
}

public static class GameDefinitions
{
    public static readonly Dictionary<TownId, string> TownNamesDe = new()
    {
        { TownId.Edinburgh, L.T("Edinburgh") },
        { TownId.Newcastle, L.T("Newcastle") },
        { TownId.Scarborough, L.T("Scarborough") },
        { TownId.Boston, L.T("Boston") },
        { TownId.London, L.T("London") },
        { TownId.Bruges, L.T("Brügge") },
        { TownId.Haarlem, L.T("Haarlem") },
        { TownId.Harlingen, L.T("Harlingen") },
        { TownId.Groningen, L.T("Groningen") },
        { TownId.Cologne, L.T("Köln") },
        { TownId.Bremen, L.T("Bremen") },
        { TownId.Ripen, L.T("Ripen") },
        { TownId.Hamburg, L.T("Hamburg") },
        { TownId.Flensburg, L.T("Flensburg") },
        { TownId.Luebeck, L.T("Lübeck") },
        { TownId.Rostock, L.T("Rostock") },
        { TownId.Bergen, L.T("Bergen") },
        { TownId.Stavanger, L.T("Stavanger") },
        { TownId.Toensberg, L.T("Tönsberg") },
        { TownId.Oslo, L.T("Oslo") },
        { TownId.Aalborg, L.T("Aalborg") },
        { TownId.Goeteborg, L.T("Göteborg") },
        { TownId.Naestved, L.T("Naestved") },
        { TownId.Malmoe, L.T("Malmö") },
        { TownId.Ahus, L.T("Ahus") },
        { TownId.Stockholm, L.T("Stockholm") },
        { TownId.Visby, L.T("Visby") },
        { TownId.Helsinki, L.T("Helsinki") },
        { TownId.Stettin, L.T("Stettin") },
        { TownId.Ruegenwald, L.T("Rügenwald") },
        { TownId.Gdansk, L.T("Danzig") },
        { TownId.Torun, L.T("Thorn") },
        { TownId.Koenigsberg, L.T("Königsberg") },
        { TownId.Memel, L.T("Memel") },
        { TownId.Windau, L.T("Windau") },
        { TownId.Riga, L.T("Riga") },
        { TownId.Pernau, L.T("Pernau") },
        { TownId.Reval, L.T("Reval") },
        { TownId.Ladoga, L.T("Ladoga") },
        { TownId.Novgorod, L.T("Novgorod") }
    };

    public static readonly GoodInfo[] Goods = new GoodInfo[]
    {
        new(GoodId.Grain, L.T("Getreide"), "Grain", L.T("Last"), 2000),
        new(GoodId.Meat, L.T("Fleisch"), "Meat", L.T("Last"), 2000),
        new(GoodId.Fish, L.T("Fisch"), "Fish", L.T("Last"), 2000),
        new(GoodId.Beer, L.T("Bier"), "Beer", L.T("Fass"), 200),
        new(GoodId.Salt, L.T("Salz"), "Salt", L.T("Fass"), 200),
        new(GoodId.Honey, L.T("Honig"), "Honey", L.T("Fass"), 200),
        new(GoodId.Spices, L.T("Gewürze"), "Spices", L.T("Fass"), 200),
        new(GoodId.Wine, L.T("Wein"), "Wine", L.T("Fass"), 200),
        new(GoodId.Cloth, L.T("Tuch"), "Cloth", L.T("Fass"), 200),
        new(GoodId.Skins, L.T("Felle"), "Skins", L.T("Fass"), 200),
        new(GoodId.WhaleOil, L.T("Tran"), "Whale Oil", L.T("Fass"), 200),
        new(GoodId.Timber, L.T("Holz"), "Timber", L.T("Last"), 2000),
        new(GoodId.IronGoods, L.T("Eisenwaren"), "Iron Goods", L.T("Fass"), 200),
        new(GoodId.Leather, L.T("Leder"), "Leather", L.T("Fass"), 200),
        new(GoodId.Wool, L.T("Wolle"), "Wool", L.T("Last"), 2000),
        new(GoodId.Pitch, L.T("Pech"), "Pitch", L.T("Fass"), 200),
        new(GoodId.PigIron, L.T("Eisenerz"), "Pig Iron", L.T("Last"), 2000),
        new(GoodId.Hemp, L.T("Hanf"), "Hemp", L.T("Last"), 2000),
        new(GoodId.Pottery, L.T("Keramik"), "Pottery", L.T("Fass"), 200),
        new(GoodId.Bricks, L.T("Ziegel"), "Bricks", L.T("Last"), 2000),
        new(GoodId.Sword, L.T("Schwert"), "Sword", L.T("Stück"), 10),
        new(GoodId.Bow, L.T("Bogen"), "Bow", L.T("Stück"), 10),
        new(GoodId.Crossbow, L.T("Armbrust"), "Crossbow", L.T("Stück"), 10),
        new(GoodId.Carbine, L.T("Büchse"), "Carbine", L.T("Stück"), 10)
    };

    public static readonly Dictionary<ushort, string> ShipStatusNames = new()
    {
        { 0x0000, L.T("im Hafen geankert") },
        { 0x0001, L.T("im Hafen Routen-Transaktion") },
        { 0x0002, L.T("im Hafen stadtauswärts unterwegs") },
        { 0x0003, L.T("im Hafen stadteinwärts unterwegs") },
        { 0x0004, L.T("auf dem Weg in die Werft") },
        { 0x0005, L.T("verlässt die Werft") },
        { 0x0006, L.T("in Reparatur") },
        { 0x0007, L.T("wird in der Werft ausgebaut") },
        { 0x0008, L.T("Auslieger") },
        // 9, A, C, D und 15: aus dem Spielcode abgeleitet, im Spiel noch nicht beobachtet.
        { 0x0009, L.T("Hanseflotte für eine Blockade") },
        { 0x000A, L.T("Hanseflotte für eine Blockade") },
        { 0x000C, L.T("wartet auf eine Versteigerung") },
        { 0x000D, L.T("wird versteigert") },
        { 0x000E, L.T("im Bau") },
        { 0x000F, L.T("auf See (unterwegs oder geankert)") },
        { 0x0011, L.T("gesunken") },
        { 0x0012, L.T("Pirat") },
        { 0x0013, L.T("auf Expedition") },
        { 0x0014, L.T("in Seekampf") },
        { 0x0015, L.T("Unwetter (kein Schiff)") },
        { 0x00FF, L.T("neuer Pirat") }
    };

    public static bool TryGetShipStatusName(ushort statusRaw, out string name) =>
        ShipStatusNames.TryGetValue(statusRaw, out name!);

    /// <summary>Status, dessen Bedeutung unbekannt oder nur vermutet ist.</summary>
    public static bool IsShipStatusUncertain(ushort statusRaw) =>
        !ShipStatusNames.ContainsKey(statusRaw);

    public static string FormatShipStatus(ushort statusRaw) =>
        ShipStatusNames.TryGetValue(statusRaw, out string? name)
            ? name
            : $"0x{statusRaw:X4}";
}

/// <summary>
/// Berechnet Marktpreise wie das Spiel aus Bestand und den vier Preisschwellen der Stadt.
/// Formel: P3-Insights-Doku, Kapitel „Ware Prices“ (siehe PROJECT_NOTES.md).
/// </summary>
public static class MarketPrice
{
    // Grundpreise je Rohmengen-Einheit für die Waren 0-19 (Waffen werden nicht berechnet).
    private static readonly double[] BasePrices =
    {
        0.055, 0.47855, 0.22005, 0.174, 0.14225, 0.55, 1.4, 1.1, 1.034, 3.3825,
        0.4125, 0.0275, 1.278, 1.12, 0.44, 0.278, 0.44, 0.22, 0.855, 0.0399
    };

    /// <summary>Grundpreis einer Einheit (Last bzw. Fass), abgerundet wie im Spiel; 0 für Waffen.</summary>
    public static int GetBasePrice(GoodId good) => (int)good < BasePrices.Length
        ? (int)(BasePrices[(int)good] * GameDefinitions.Goods[(int)good].ScalingFactor)
        : 0;

    /// <summary>Preis für den Kauf einer Einheit; null, wenn die Stadt zu wenig hat.</summary>
    public static int? GetBuyPrice(TownSnapshot town, GoodId good) => GetBuyTotal(town, good, 1);

    /// <summary>Preis für den Verkauf einer Einheit an die Stadt.</summary>
    public static int? GetSellPrice(TownSnapshot town, GoodId good) => GetSellTotal(town, good, 1);

    /// <summary>
    /// Gesamtpreis für den Kauf mehrerer Einheiten (Last bzw. Fass) in einem Zug;
    /// null, wenn die Stadt zu wenig hat.
    /// </summary>
    public static int? GetBuyTotal(TownSnapshot town, GoodId good, double amount)
    {
        int index = (int)good;
        if (!town.IsMarketOpen || index >= BasePrices.Length || amount <= 0
            || town.RawGoods[index] < amount * GameDefinitions.Goods[index].ScalingFactor)
            return null;

        int stock = town.RawGoods[index];
        return Calculate(town, index, stock - amount * GameDefinitions.Goods[index].ScalingFactor, stock,
            stackalloc double[] { 4.0, 1.5, 1.0, 0.8 }, stackalloc double[] { 2.5, 0.5, 0.2, 0.2 }, 0.6);
    }

    /// <summary>Gesamtpreis für den Verkauf mehrerer Einheiten an die Stadt in einem Zug.</summary>
    public static int? GetSellTotal(TownSnapshot town, GoodId good, double amount)
    {
        int index = (int)good;
        if (!town.IsMarketOpen || index >= BasePrices.Length || amount <= 0 || town.SellStartFactor is not double startFactor)
            return null;

        int stock = town.RawGoods[index];
        return Calculate(town, index, stock, stock + amount * GameDefinitions.Goods[index].ScalingFactor,
            stackalloc double[] { startFactor, 1.4, 1.0, 0.7 },
            stackalloc double[] { startFactor - 1.4, 0.4, 0.3, 0.2 }, 0.5);
    }

    // Preisfaktoren am Anfang jedes der vier Bestandsabschnitte und ihr Abfall bis zu dessen Ende.
    private static readonly double[] BuyStarts = { 4.0, 1.5, 1.0, 0.8 }, BuyDrops = { 2.5, 0.5, 0.2, 0.2 };

    /// <summary>
    /// Kaufpreis je Einheit, wenn die Stadt noch diesen Bestand hat. So weit kauft ein Kontorverwalter den Markt
    /// leer, bei dem dieser Preis als Höchstpreis eingestellt ist (Spielcode 0x0052EC50).
    /// </summary>
    public static int? GetBuyPriceAt(TownSnapshot town, GoodId good, double stock) =>
        GetPriceAt(town, good, stock, BuyStarts, BuyDrops, 0.6);

    /// <summary>Verkaufspreis je Einheit, wenn die Stadt schon diesen Bestand hat.</summary>
    public static int? GetSellPriceAt(TownSnapshot town, GoodId good, double stock) => town.SellStartFactor is not double start ? null
        : GetPriceAt(town, good, stock, new[] { start, 1.4, 1.0, 0.7 }, new[] { start - 1.4, 0.4, 0.3, 0.2 }, 0.5);

    /// <summary>Bestand, der einer Stadt bleibt, wenn der Verwalter bis zu diesem Höchstpreis kauft; null ohne Markt oder unter jedem Marktpreis.</summary>
    // Das Spiel zeigt abgerundete Preise und rechnet die Einstellung deshalb mit 0,9 Goldstücken mehr zurück.
    public static double? GetStockAtBuyPrice(TownSnapshot town, GoodId good, int price) =>
        GetStockAt(town, good, price + 0.9, BuyStarts, BuyDrops);

    /// <summary>
    /// Bestand der Stadt, bei dem der Verwalter mit diesem Mindestpreis zu verkaufen aufhört (Spielcode 0x0052EA80);
    /// null ohne Markt oder wenn der Preis nie so weit fällt.
    /// </summary>
    public static double? GetStockAtSellPrice(TownSnapshot town, GoodId good, int price) => town.SellStartFactor is not double start ? null
        : GetStockAt(town, good, price - 0.9, new[] { start, 1.4, 1.0, 0.7 }, new[] { start - 1.4, 0.4, 0.3, 0.2 });

    private static int? GetPriceAt(TownSnapshot town, GoodId good, double stock, double[] starts, double[] drops, double lastFactor)
    {
        int index = (int)good;
        if (!town.IsMarketOpen || index >= BasePrices.Length || stock < 0)
            return null;
        int scale = GameDefinitions.Goods[index].ScalingFactor;
        double raw = stock * scale, lower = 0;
        for (int part = 0; part < 4; part++)
        {
            double upper = town.RawPriceThresholds[index * 4 + part];
            if (upper <= lower)
                return null;
            if (raw < upper)
                return (int)(BasePrices[index] * scale * (starts[part] - drops[part] * (raw - lower) / (upper - lower)));
            lower = upper;
        }

        return (int)(BasePrices[index] * scale * lastFactor);
    }

    private static double? GetStockAt(TownSnapshot town, GoodId good, double price, double[] starts, double[] drops)
    {
        int index = (int)good;
        if (!town.IsMarketOpen || index >= BasePrices.Length)
            return null;
        int scale = GameDefinitions.Goods[index].ScalingFactor;
        double factor = price / (BasePrices[index] * scale), lower = 0;
        for (int part = 0; part < 4; part++)
        {
            double upper = town.RawPriceThresholds[index * 4 + part];
            if (upper <= lower)
                return null;
            if (factor >= starts[part] - drops[part])
                return (lower + (upper - lower) * Math.Clamp((starts[part] - factor) / drops[part], 0, 1)) / scale;
            lower = upper;
        }

        return null;
    }

    private static int? Calculate(
        TownSnapshot town, int good, double from, double to,
        ReadOnlySpan<double> starts, ReadOnlySpan<double> drops, double lastFactor)
    {
        double price = 0;
        double lower = 0;
        for (int i = 0; i < 4; i++)
        {
            double upper = town.RawPriceThresholds[good * 4 + i];
            if (upper <= lower)
                return null;

            double start = Math.Max(from, lower);
            double end = Math.Min(to, upper);
            if (end > start)
            {
                double position = (start + end - 2 * lower) / (2 * (upper - lower));
                price += (end - start) * (starts[i] - drops[i] * position);
            }
            lower = upper;
        }

        price += Math.Max(0, to - Math.Max(from, lower)) * lastFactor;
        return (int)(price * BasePrices[good]);
    }
}

/// <summary>
/// Startadressen (RVA) eines Programmstands. Der Speicheraufbau ist in allen Ständen gleich,
/// nur die Startadressen sind verschoben (siehe PROJECT_NOTES.md, Abschnitt 1).
/// </summary>
public sealed record GameBuild(
    string Label, uint Timestamp, uint GameWorldRva, uint OperationsRva, uint SellStartFactorRva, uint ShipsTableRva,
    uint DifficultyRva, uint CelebrationCalendarRva, uint SeaRoutesRva, Language Language)
{
    public uint MaleNamesRva => ShipsTableRva + 0x3A8;
    public uint FemaleNamesRva => ShipsTableRva + 0x3AC;
    public uint FamilyNamesRva => ShipsTableRva + 0x3B0;
    public uint ShipNamesRva => ShipsTableRva + 0x3B4;
    public uint ShipNameOffsetsRva => ShipsTableRva + 0x3C8;
    public uint ShipNameCountRva => ShipsTableRva + 0x3D8;
    public uint TaskListRva => ShipsTableRva - 0x64;
    public uint LetterListRva => ShipsTableRva - 0x70;
    public uint RouteTableRva => ShipsTableRva - 0x78;
    public uint StatisticsRva => OperationsRva + 0x9A0;
    /// <summary>Zeiger auf das Fenster des Badhauses.</summary>
    public uint BathHouseRva => CelebrationCalendarRva - 0x80;
    /// <summary>Zeiger auf das Fenster des Kreditbüros.</summary>
    public uint LoanWindowRva => CelebrationCalendarRva - 0x14;

    public static readonly GameBuild English =
        new(L.T("Patrician 3 englisch"), 0x3F544D3C, 0x002DE4A0, 0x002DF2F0, 0x002DE43C, 0x002DD7A0, 0x002CC3E8, 0x002E5548, 0x002CBDC8, Language.English);

    // Der „Patrizier III - German Patch“ setzt das Programm der CBS-Ausgabe ein.
    public static readonly GameBuild German =
        new(L.T("Patrizier II/III deutsch"), 0x3E1988D0, 0x002DCA40, 0x002DD890, 0x002DC9DC, 0x002DBD40, 0x002CBA30, 0x002E3AE8, 0x002CB408, Language.German);

    public static readonly GameBuild French =
        new(L.T("Patrician 3 französisch"), 0x3F41F560, 0x002FE528, 0x002FF378, 0x002FE4C4, 0x002FD830, 0x002CC408, 0x003055D0, 0x002CBDE8, Language.French);

    public static readonly GameBuild[] All = { English, German, French };

    public static GameBuild? Find(uint timestamp) => All.FirstOrDefault(build => build.Timestamp == timestamp);
}

/// <summary>
/// Bürgerzufriedenheit: Stufen und Warengewichte nach der P3-Insights-Doku,
/// Kapitel „Satisfaction“ (siehe PROJECT_NOTES.md). Gruppen: 0 Reiche, 1 Wohlhabende, 2 Arme.
/// </summary>
public static class CitizenSatisfaction
{
    // Gewicht der Waren 0-19 für Reiche, Wohlhabende und Arme.
    private static readonly int[,] Weights =
    {
        { 2, 4, 8 }, { 5, 4, 4 }, { 2, 6, 6 }, { 2, 6, 6 }, { 2, 2, 4 },
        { 3, 2, 0 }, { 3, 0, 0 }, { 5, 2, 0 }, { 5, 4, 0 }, { 3, 2, 0 },
        { 3, 4, 4 }, { 3, 4, 6 }, { 2, 2, 0 }, { 2, 2, 4 }, { 2, 6, 4 },
        { 0, 0, 0 }, { 0, 0, 0 }, { 0, 0, 0 }, { 3, 2, 4 }, { 0, 0, 0 }
    };

    public static string GetLevelName(short? value) => value switch
    {
        null or < -40 or > 80 => L.T("nicht lesbar"),
        >= 30 => L.T("Sehr glücklich"),
        >= 20 => L.T("Glücklich"),
        >= 10 => L.T("Sehr zufrieden"),
        >= 1 => L.T("Zufrieden"),
        >= -10 => L.T("Unzufrieden"),
        _ => L.T("Verärgert")
    };

    /// <summary>
    /// Waren, deren Aufstocken auf zwei Wochenbedarfe die Zufriedenheit am stärksten hebt.
    /// Geschätzt: Als Wochenbedarf gilt hier nur der Bürgerverbrauch.
    /// </summary>
    public static IReadOnlyList<GoodId> GetMostMissingGoods(TownSnapshot town, int group, int maxCount) =>
        Enumerable.Range(0, Weights.GetLength(0))
            .Select(good => (Good: (GoodId)good, Missing: GetMissingPoints(town, good, group)))
            .Where(entry => entry.Missing > 0)
            .OrderByDescending(entry => entry.Missing)
            .Take(maxCount)
            .Select(entry => entry.Good)
            .ToList();

    private static double GetMissingPoints(TownSnapshot town, int good, int group)
    {
        int weight = Weights[good, group];
        double weekly = town.RawDailyCitizensConsumption[good] * 7.0;
        if (weight == 0 || weekly <= 0)
            return 0;

        double supply = Math.Clamp((town.RawGoods[good] - weekly) / weekly, -1, 1);
        return weight * (1 - supply);
    }
}

public class TownSnapshot
{
    public int ArrayIndex { get; set; }
    public TownId Id { get; set; }
    public string NameDe { get; set; } = string.Empty;
    public IntPtr Address { get; set; }
    public int? Treasury { get; set; }

    // Population
    public int CitizensTotal { get; set; }
    public int CitizensRich { get; set; }
    public int CitizensWealthy { get; set; }
    public int CitizensPoor { get; set; }
    public int CitizensBeggar { get; set; }

    /// <summary>Zufriedenheit der Reichen, Wohlhabenden und Armen (-40 bis 80); null, wenn nicht lesbar.</summary>
    public short[]? Satisfaction { get; set; }
    public short? GetSatisfaction(int group) => Satisfaction?[group];

    // Market Storage
    public int[] RawGoods { get; set; } = new int[24];
    public int[] RawDailyBusinessConsumption { get; set; } = new int[24];
    public int[] RawDailyProduction { get; set; } = new int[24];
    public int[] RawDailyCitizensConsumption { get; set; } = new int[24];
    public int[] RawProductionEfficiency { get; set; } = new int[24];
    /// <summary>Preisschwellen t0..t3 je Ware (24 x 4 Rohmengen).</summary>
    public int[] RawPriceThresholds { get; set; } = new int[96];

    /// <summary>
    /// Startfaktor des Verkaufspreises je nach Schwierigkeitsgrad „Handel“
    /// (2,2 niedrig, 2,0 normal, 1,8 hoch); null, wenn nicht lesbar.
    /// </summary>
    public double? SellStartFactor { get; set; }

    /// <summary>False, wenn das Spiel für diese Stadt keine Preise bildet (Town +0x76D, Bit 0).</summary>
    public bool IsMarketOpen { get; set; }
    public short[] FacilityProductivity { get; set; } = new short[32];
    public int[]? BusinessCountsByType { get; set; }

    /// <summary>
    /// Eigene Betriebe je Art: drei Felder mit den Arbeitsplätzen (+0x0A, +0x0C, +0x0E),
    /// dahinter bei <see cref="CurrentEmployeesIndex"/> die gerade Beschäftigten (+0x04).
    /// </summary>
    public int[][]? BusinessSeasonEmployees { get; set; }
    public const int WorkplacesIndex = 1;
    public const int CurrentEmployeesIndex = 3;
    public string? BusinessDataError { get; set; }

    /// <summary>
    /// Rohmenge, die das Spiel täglich aus zu hohem Vorrat verschwinden lässt (Spielcode 0x00528630):
    /// nur Waren ohne eigene Produktion, deren Bestand über der Preisschwelle t1 liegt.
    /// </summary>
    public int GetDailyExcess(GoodId good, bool isBesieged)
    {
        int index = (int)good;
        long excess = RawGoods[index] - (long)RawPriceThresholds[index * 4 + 1];
        long consumption = RawDailyCitizensConsumption[index] + (long)RawDailyBusinessConsumption[index];
        int threshold = RawPriceThresholds[index * 4 + 3];
        if (index >= 20 || isBesieged || !IsMarketOpen || RawDailyProduction[index] != 0 || excess <= 0 || threshold <= 0)
            return 0;
        return (int)Math.Min(excess, excess * 16 * consumption / 10 / threshold);
    }

    public string GetWareProductionMarker(GoodId goodId)
    {
        // Spices are never produced in the Hanse
        if (goodId == GoodId.Spices) return string.Empty;

        // Check if town can produce this good at all (value at +0x490 > 0)
        int goodIndex = (int)goodId;
        if (goodIndex < 0 || goodIndex >= RawProductionEfficiency.Length || RawProductionEfficiency[goodIndex] <= 0)
            return string.Empty;

        // Tran hat keinen eigenen Facility-Eintrag; der Fischer-Wert gilt nur für Fisch.
        // Tran-Städte stehen dort auf 768, stellen Tran laut Spielanzeige aber effizient her.
        if (goodId == GoodId.WhaleOil) return "+";

        // Map good to responsible facilities
        byte[] facIds = goodId switch
        {
            GoodId.Beer => new[] { (byte)BusinessId.Brewery },
            GoodId.Bricks => new[] { (byte)BusinessId.Brickworks },
            GoodId.Cloth => new[] { (byte)BusinessId.WeavingMill },
            GoodId.Fish => new[] { (byte)BusinessId.FishermansHouse },
            GoodId.Grain => new[] { (byte)BusinessId.GrainFarm },
            GoodId.Hemp => new[] { (byte)BusinessId.HempFarm },
            GoodId.Honey => new[] { (byte)BusinessId.Apiary },
            GoodId.IronGoods => new[] { (byte)BusinessId.Workshop },
            GoodId.Leather => new[] { (byte)BusinessId.CattleFarm },
            GoodId.Meat => new[] { (byte)BusinessId.CattleFarm },
            GoodId.PigIron => new[] { (byte)BusinessId.Ironsmelter },
            GoodId.Pitch => new[] { (byte)BusinessId.Pitchmaker },
            GoodId.Pottery => new[] { (byte)BusinessId.Pottery },
            GoodId.Salt => new[] { (byte)BusinessId.Saltery },
            GoodId.Skins => new[] { (byte)BusinessId.HuntingLodge },
            GoodId.Timber => new[] { (byte)BusinessId.Sawmill },
            GoodId.Wine => new[] { (byte)BusinessId.Vineyard },
            GoodId.Wool => new[] { (byte)BusinessId.SheepFarm },
            _ => Array.Empty<byte>()
        };

        short maxProd = 0;
        foreach (byte facId in facIds)
        {
            if (facId < FacilityProductivity.Length && FacilityProductivity[facId] > maxProd)
                maxProd = FacilityProductivity[facId];
        }

        // 1024 (100%) = efficient (+), 768 (75%) = inefficient (-)
        return maxProd >= 1024 ? "+" : "-";
    }

    public double GetGoodQuantity(GoodId good)
    {
        int index = (int)good;
        if (index < 0 || index >= RawGoods.Length) return 0;
        return (double)RawGoods[index] / GameDefinitions.Goods[index].ScalingFactor;
    }

    public double GetWeeklyCitizenConsumption(GoodId good)
    {
        int index = (int)good;
        if (index < 0 || index >= RawDailyCitizensConsumption.Length) return 0;
        return (double)RawDailyCitizensConsumption[index] * 7.0 / GameDefinitions.Goods[index].ScalingFactor;
    }

    public double GetWeeklyBusinessConsumption(GoodId good)
    {
        int index = (int)good;
        if (index < 0 || index >= RawDailyBusinessConsumption.Length) return 0;
        return (double)RawDailyBusinessConsumption[index] * 7.0 / GameDefinitions.Goods[index].ScalingFactor;
    }

    public double GetWeeklyProduction(GoodId good)
    {
        int index = (int)good;
        if (index < 0 || index >= RawDailyProduction.Length) return 0;
        return (double)RawDailyProduction[index] * 7.0 / GameDefinitions.Goods[index].ScalingFactor;
    }
}
