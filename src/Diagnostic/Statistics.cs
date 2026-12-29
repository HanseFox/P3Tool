using System.Buffers.Binary;

namespace Diagnostic;

/// <summary>Zeitraster der Verlaufsstatistik, die das Spiel selbst führt.</summary>
public enum StatisticsSpan { Days, Weeks, Months, Years }

/// <summary>Zahlenreihen je Ware; der Wert ist die Lage im Datensatz der Stadt.</summary>
public enum GoodSeries { Consumption = 0x00, Production = 0x60, Stock = 0xC0 }

/// <summary>Zahlenreihen je Händler; der Wert ist die Lage im Datensatz.</summary>
public enum MerchantSeries
{
    CompanyValue = 0x00, Cash = 0x04, Wages = 0x08, SailorWages = 0x0C, Debts = 0x10, SalesElsewhere = 0x14,
    PurchasesElsewhere = 0x18, LandTax = 0x1C, Rent = 0x20, Repairs = 0x24, Construction = 0x28, ShipConstruction = 0x2C,
    Bonuses = 0x30, Withdrawals = 0x34, Donations = 0x38, GoodsSales = 0x3C, GoodsPurchases = 0x40, StorageRent = 0x44,
    ProductionValue = 0x4C, CargoCapacity = 0x50, Ships = 0x54, Businesses = 0x56, Houses = 0x58, Offices = 0x5A,
    Employees = 0x5C, Sailors = 0x60, HomeReputation = 0x64, HanseReputation = 0x68
}

/// <summary>
/// Stand aller Städte an einem Tag oder über einen Zeitraum. Wochen, Monate und Jahre sind Mittelwerte je Tag,
/// nur Schiffsankünfte sind Summen und Ereignisse sind gesammelt.
/// </summary>
/// <param name="TimeRaw">Tag, letzter Tag der Woche oder erster Tag des Monats oder Jahres.</param>
public sealed record TownPeriod(uint TimeRaw, byte[] Data)
{
    public const int RecordSize = 0x204;
    public const int CitizenGroups = 4, SatisfactionGroups = 3;

    public int TownCount => Data.Length / RecordSize;

    /// <summary>Menge in der Einheit der Ware; null, wenn es die Stadt damals nicht gab.</summary>
    public double? GetGood(int town, GoodSeries series, GoodId good) =>
        GetRecord(town) is not { IsEmpty: false } record
            ? null
            : BinaryPrimitives.ReadInt32LittleEndian(record[((int)series + 4 * (int)good)..]) / (double)GameDefinitions.Goods[(int)good].ScalingFactor;

    /// <summary>Einwohner je Gruppe: Reiche, Wohlhabende, Arme, Bettler.</summary>
    public int? GetCitizens(int town, int group) =>
        GetRecord(town) is { IsEmpty: false } record ? BinaryPrimitives.ReadInt32LittleEndian(record[(0x1E0 + 4 * group)..]) : null;

    public int? GetCitizens(int town) =>
        GetCitizens(town, 0) is null ? null : Enumerable.Range(0, CitizenGroups).Sum(group => GetCitizens(town, group));

    public short? GetSatisfaction(int town, int group) =>
        GetRecord(town) is { IsEmpty: false } record ? BinaryPrimitives.ReadInt16LittleEndian(record[(0x1F0 + 2 * group)..]) : null;

    public int? GetShipArrivals(int town) =>
        GetRecord(town) is { IsEmpty: false } record ? BinaryPrimitives.ReadInt32LittleEndian(record[0x1FC..]) : null;

    /// <summary>Ereignisse wie in <c>Town +0x2C8</c>.</summary>
    public uint GetConditions(int town) =>
        GetRecord(town) is { IsEmpty: false } record ? BinaryPrimitives.ReadUInt32LittleEndian(record[0x200..]) : 0;

    private ReadOnlySpan<byte> GetRecord(int town) =>
        town >= 0 && town < TownCount ? Data.AsSpan(town * RecordSize, RecordSize) : default;
}

/// <summary>Stand eines Händlers. Bei Wochen, Monaten und Jahren sind Einnahmen und Ausgaben Summen, alles andere Mittelwerte.</summary>
public sealed record MerchantPeriod(uint TimeRaw, byte[] Data)
{
    public const int RecordSize = 0x70;

    public double Get(MerchantSeries series)
    {
        ReadOnlySpan<byte> value = Data.AsSpan((int)series);
        return series switch
        {
            MerchantSeries.CompanyValue or MerchantSeries.Cash or MerchantSeries.Debts or MerchantSeries.SalesElsewhere
                or MerchantSeries.PurchasesElsewhere or MerchantSeries.ProductionValue or MerchantSeries.HomeReputation
                or MerchantSeries.HanseReputation => BinaryPrimitives.ReadSingleLittleEndian(value),
            MerchantSeries.Ships or MerchantSeries.Businesses or MerchantSeries.Houses or MerchantSeries.Offices =>
                BinaryPrimitives.ReadUInt16LittleEndian(value),
            _ => BinaryPrimitives.ReadInt32LittleEndian(value)
        };
    }
}

/// <summary>Verlaufsstatistik des Spiels, je Zeitraster vom ältesten zum neuesten Eintrag.</summary>
public sealed record GameStatistics(
    IReadOnlyDictionary<StatisticsSpan, IReadOnlyList<TownPeriod>> Towns,
    IReadOnlyDictionary<int, IReadOnlyDictionary<StatisticsSpan, IReadOnlyList<MerchantPeriod>>> Merchants)
{
    /// <summary>Zeitpunkt des Eintrags, der <paramref name="age"/> Schritte zurückliegt (0 = neuester).</summary>
    public static uint GetPeriodTime(StatisticsSpan span, uint currentTime, int age)
    {
        long day = currentTime / GameTime.UnitsPerDay;
        (int year, int month, _) = GameTime.ToDate(currentTime);
        long result;
        switch (span)
        {
            case StatisticsSpan.Days:
                result = day - age;
                break;
            case StatisticsSpan.Weeks:
                // Das Spiel schließt die Woche an jedem Tag mit Rest 6 ab.
                result = day - (day + 1) % 7 - 7L * age;
                break;
            case StatisticsSpan.Months:
                int months = year * 12 + month - 2 - age;
                result = months / 12 * 365L + new DateTime(2001, months % 12 + 1, 1).DayOfYear - 1;
                break;
            default:
                result = (year - 1L - age) * 365;
                break;
        }

        return (uint)Math.Max(0, result * GameTime.UnitsPerDay);
    }
}

/// <summary>Ereignisse einer Stadt als Bits (<c>Town +0x2C8</c>).</summary>
public static class TownEvents
{
    public static readonly string FrozenPort = L.T("Hafen zugefroren");

    private static readonly (uint Bit, string Text)[] All =
    {
        (0x00000008, L.T("Pest")),
        (0x00000010, L.T("Belagerung")),
        (0x00000200, L.T("Hafenblockade")),
        (0x00000400, L.T("Boykott")),
        (0x00000800, L.T("Piratenangriff")),
        (0x00001000, L.T("Hungersnot")),
        (0x00008000, L.T("Feuer")),
        (0x04000000, FrozenPort)
    };

    public static IReadOnlyList<string> GetNames(uint bits) =>
        All.Where(entry => (bits & entry.Bit) != 0).Select(entry => entry.Text).ToList();
}
