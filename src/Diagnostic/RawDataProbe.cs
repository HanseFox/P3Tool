namespace Diagnostic;

/// <summary>Prüfbefehl --raw-probe [Datenart [Suchtext]]: Datensätze nach dem Feldkatalog ausgeben.</summary>
internal static class RawDataProbe
{
    public static void Run(MemoryReader reader, GameReader gameReader, string? key, string? search)
    {
        var townIds = new byte[40];
        if (!reader.TryAttach() || !gameReader.DetectGameWorldAddress(_ => { })
            || !reader.ReadMemory(gameReader.GetGameWorldAddress() + 0x18, townIds)
            || gameReader.ReadRawData(townIds) is not RawGameData data)
        {
            Console.WriteLine("Keine Spieldaten lesbar.");
            return;
        }

        foreach (RawTable table in data.Tables.Where(table => key is null || table.RecordKey == key))
        {
            Console.WriteLine($"{table.RecordKey}: {table.Title}, {table.Records.Count} Datensätze, {table.FreeCount} frei");
            if (key is null)
                continue;
            foreach (RawRecord record in table.Records.Where(record => search is null || record.Label.Contains(search, StringComparison.OrdinalIgnoreCase)))
            {
                Console.WriteLine($"--- {record.Index} {record.Label} (0x{record.Address:X8})");
                foreach (RawFieldValue value in GameFieldFormatter.Expand(GameFieldCatalog.Records[key], record.Data, data.Names))
                    Console.WriteLine($"  +0x{value.Offset:X3} [{value.State}] {value.Name}: {value.Value}  ({value.Raw})");
            }
        }
    }
}
