namespace Diagnostic;

/// <summary>Liest die Verlaufsstatistik, die das Spiel für Städte und Händler führt (PROJECT_NOTES.md, Abschnitt 3.M).</summary>
public partial class GameReader
{
    private const int StatisticsNodeSize = 12, MerchantHistorySize = 0x2310;
    private const int MerchantDays = 32, MerchantWeeks = 24, MerchantMonths = 24;
    private const int MostStatisticsYears = 200, MostStatisticsTowns = 40, MostStatisticsMerchants = 64;

    // Das Spiel ergänzt die Statistik einmal je Tag; solange sich Tag und Listenanfänge nicht ändern, gilt die letzte Lesung.
    private GameStatistics? _statistics;
    private (uint Day, uint Towns, uint Merchants, IntPtr Module) _statisticsKey;

    /// <summary>Verlaufsstatistik; null, wenn sie gerade nicht vollständig lesbar ist.</summary>
    public GameStatistics? ReadStatistics(uint currentTime)
    {
        IntPtr block = (IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.StatisticsRva);
        uint firstDay = _reader.ReadUInt32(block + 0x0C), firstMerchant = _reader.ReadUInt32(block + 0x1C);
        var key = (currentTime / GameTime.UnitsPerDay, firstDay, firstMerchant, _reader.ModuleBaseAddress);
        if (_statistics is not null && key == _statisticsKey)
            return _statistics;

        var towns = new Dictionary<StatisticsSpan, IReadOnlyList<TownPeriod>>();
        foreach (StatisticsSpan span in Enum.GetValues<StatisticsSpan>())
        {
            if (ReadTownPeriods(_reader.ReadUInt32(block + 0x0C + 4 * (int)span), span, currentTime) is not List<TownPeriod> periods)
                return null;
            towns[span] = periods;
        }

        var merchants = new Dictionary<int, IReadOnlyDictionary<StatisticsSpan, IReadOnlyList<MerchantPeriod>>>();
        uint address = firstMerchant;
        for (int count = 0; address != 0 && count < MostStatisticsMerchants; count++)
        {
            var data = new byte[MerchantHistorySize];
            if (!_reader.ReadMemory((IntPtr)address, data))
                return null;
            merchants[BitConverter.ToUInt16(data, 0)] = ReadMerchantPeriods(data, towns, currentTime);
            address = BitConverter.ToUInt32(data, 0x230C);
        }

        // Hat das Spiel währenddessen einen Tag abgeschlossen, passen die Teile nicht zusammen.
        if (_reader.ReadUInt32(block + 0x0C) != firstDay || towns[StatisticsSpan.Days].Count == 0)
            return null;
        _statisticsKey = key;
        return _statistics = new GameStatistics(towns, merchants);
    }

    private List<TownPeriod>? ReadTownPeriods(uint address, StatisticsSpan span, uint currentTime)
    {
        var periods = new List<TownPeriod>();
        var node = new byte[StatisticsNodeSize];
        while (address != 0 && periods.Count < MostStatisticsYears)
        {
            if (!_reader.ReadMemory((IntPtr)address, node))
                return null;
            uint towns = BitConverter.ToUInt32(node, 0);
            if (towns is 0 or > MostStatisticsTowns)
                return null;
            var data = new byte[towns * TownPeriod.RecordSize];
            if (!_reader.ReadMemory((IntPtr)BitConverter.ToUInt32(node, 4), data))
                return null;
            periods.Add(new TownPeriod(GameStatistics.GetPeriodTime(span, currentTime, periods.Count), data));
            address = BitConverter.ToUInt32(node, 8);
        }

        periods.Reverse();
        return periods;
    }

    private Dictionary<StatisticsSpan, IReadOnlyList<MerchantPeriod>> ReadMerchantPeriods(
        byte[] data, IReadOnlyDictionary<StatisticsSpan, IReadOnlyList<TownPeriod>> towns, uint currentTime)
    {
        var years = new List<MerchantPeriod>();
        uint address = BitConverter.ToUInt32(data, 0x2308);
        while (address != 0 && years.Count < towns[StatisticsSpan.Years].Count)
        {
            var record = new byte[MerchantPeriod.RecordSize];
            if (!_reader.ReadMemory((IntPtr)address, record))
                break;
            years.Add(new MerchantPeriod(GameStatistics.GetPeriodTime(StatisticsSpan.Years, currentTime, years.Count), record));
            address = BitConverter.ToUInt32(record, 0x6C);
        }

        years.Reverse();
        return new Dictionary<StatisticsSpan, IReadOnlyList<MerchantPeriod>>
        {
            [StatisticsSpan.Days] = ReadRing(StatisticsSpan.Days, 0x08, data[2], MerchantDays),
            [StatisticsSpan.Weeks] = ReadRing(StatisticsSpan.Weeks, 0xE08, data[4], MerchantWeeks),
            [StatisticsSpan.Months] = ReadRing(StatisticsSpan.Months, 0x1888, data[5], MerchantMonths),
            [StatisticsSpan.Years] = years
        };

        // Die Ringe haben keine eigene Füllzahl; sie sind so weit gefüllt wie die Listen der Städte.
        List<MerchantPeriod> ReadRing(StatisticsSpan span, int start, int newest, int size) =>
            Enumerable.Range(0, Math.Min(size, towns[span].Count)).Reverse().Select(age => new MerchantPeriod(
                GameStatistics.GetPeriodTime(span, currentTime, age),
                data.AsSpan(start + ((newest - age) % size + size) % size * MerchantPeriod.RecordSize, MerchantPeriod.RecordSize).ToArray())).ToList();
    }
}
