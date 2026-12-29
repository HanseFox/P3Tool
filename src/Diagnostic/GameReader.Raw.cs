using System.Text;

namespace Diagnostic;

/// <summary>Ein Datensatz des Spiels im Rohzustand; aufbereitet wird er erst bei der Anzeige.</summary>
public sealed record RawRecord(int Index, string Label, uint Address, byte[] Source, int Start, int Length)
{
    public ReadOnlySpan<byte> Data => Source.AsSpan(Start, Length);

    /// <summary>Kategorie eines Briefs wie im Spiel; bei anderen Datenarten null.</summary>
    public string? Category { get; init; }
}

/// <summary>Alle Datensätze einer Art; <paramref name="FreeCount"/> = unbelegte Plätze, die nicht aufgeführt sind.</summary>
public sealed record RawTable(string RecordKey, string Title, IReadOnlyList<RawRecord> Records, int FreeCount = 0);

public sealed record RawGameData(IReadOnlyList<RawTable> Tables, RawDataNames Names);

/// <summary>Sämtliche Datentabellen des Spiels für den Datenbrowser (ausschließlich lesend).</summary>
public sealed partial class GameReader
{
    private const int GAME_WORLD_SIZE = 0xDD4, SHIPS_TABLE_SIZE = 0x100, SETTINGS_SIZE = 0x4C, CONVOY_SIZE = 0x3C;
    private const int LETTER_SIZE = 0x10, SIEGE_SIZE = 0x650, IMPORT_SIZE = 20;
    private const int DELIVERY_SIZE = 12, GOODS_LOAN_SIZE = 20;
    private const int MAX_CHAIN_LENGTH = 1000;

    public RawGameData? ReadRawData(byte[] townIds)
    {
        if (LoadWorldTables(townIds) is not WorldTables tables)
            return null;

        long module = _reader.ModuleBaseAddress.ToInt64();
        uint shipsTable = (uint)(module + Build.ShipsTableRva);
        uint gameWorld = (uint)_gameWorldAddress.ToInt64();
        Func<int, string?> shipNames = CreateShipNameReader();
        string? Town(int index) => index >= 0 && index < tables.TownsCount ? FormatTownName((byte)index, townIds) : null;
        string? Merchant(int index) => tables.MerchantNames.GetValueOrDefault(index);
        string? Ship(int index) => index >= 0 && index < tables.ShipsCount
            ? GetShipName(tables, index) is { Length: > 0 } name ? name : L.F($"Schiff {index}")
            : null;
        string? Person(int index) => index >= 0 && index < tables.PersonsCount
            ? JoinName(GetPersonName(tables.Person(index)[2], tables.MaleNames, tables.FemaleNames), GetFamilyName(tables.FamilyNames, tables.Person(index)[3])) ?? L.F($"Person {index}")
            : null;
        string? Office(int index) => index >= 0 && index < tables.OfficesCount
            ? L.F($"{Merchant(BitConverter.ToUInt16(tables.Office(index)[0x2C4..])) ?? L.T("frei")} in {Town(tables.Office(index)[0x2C6]) ?? "?"}")
            : null;
        string? OfficeTown(int index) => index >= 0 && index < tables.OfficesCount ? Town(tables.Office(index)[0x2C6]) : null;

        var names = new RawDataNames
        {
            Town = Town, Merchant = Merchant, Ship = Ship, Person = Person, Office = Office, OfficeTown = OfficeTown,
            FirstName = index => GetPersonName((byte)index, tables.MaleNames, tables.FemaleNames),
            FamilyName = index => index is >= 0 and <= 0xFF ? GetFamilyName(tables.FamilyNames, (byte)index) : null,
            ShipName = shipNames
        };

        var result = new List<RawTable>();
        AddSingle("spielwelt", L.T("Spielwelt"), gameWorld, GAME_WORLD_SIZE);
        AddSingle("einstellungen", L.T("Spieleinstellungen"), _reader.ReadUInt32((IntPtr)(module + Build.DifficultyRva)), SETTINGS_SIZE);
        AddSingle("schiffstabelle", L.T("Schiffstabelle"), shipsTable, SHIPS_TABLE_SIZE);
        AddRecords("stadt", L.T("Städte"), tables.Towns, _reader.ReadUInt32(_gameWorldAddress + 0x68), (int)TOWN_SIZE, (index, _) => Town(index));
        AddBuildings();
        AddImports();
        AddRecords("kontor", L.T("Kontore"), tables.Offices, _reader.ReadUInt32(_gameWorldAddress + 0x74), OFFICE_SIZE,
            (index, data) => BitConverter.ToUInt16(data.AsSpan(index * OFFICE_SIZE + 0x2C4)) == ushort.MaxValue ? null : Office(index));
        AddRecords("haendler", L.T("Händler"), tables.Merchants, _reader.ReadUInt32(_gameWorldAddress + 0x78), MERCHANT_SIZE, (index, _) => Merchant(index) ?? L.F($"Händler {index}"));
        AddTable("betrieb", L.T("Betriebe"), _reader.ReadUInt32(_gameWorldAddress + 0x70), _reader.ReadUInt16(_gameWorldAddress + 0x06), BUSINESS_RECORD_SIZE,
            (index, data) => GetUsedBusinesses(tables, data).TryGetValue(index, out string? label) ? label : null);
        AddRecords("schiff", L.T("Schiffe"), tables.Ships, _reader.ReadUInt32((IntPtr)(shipsTable + 4)), SHIP_SIZE,
            (index, _) => tables.Ship(index)[0x160] == 0 ? null : $"{Ship(index)} · {Merchant(tables.Ship(index)[0]) ?? L.T("ohne Händler")}");
        AddConvoys();
        AddRecords("person", L.T("Personen"), tables.Persons, _reader.ReadUInt32((IntPtr)shipsTable), PERSON_SIZE,
            (index, _) => BitConverter.ToUInt32(tables.Person(index)[4..]) is 0 or uint.MaxValue ? null : Person(index));
        AddRouteStops();
        AddTasks();
        AddLetters();
        AddPrinces();
        return new RawGameData(result, names);

        void AddSingle(string key, string title, uint address, int size)
        {
            if (ReadTable(address, 1, size) is byte[] data)
                result.Add(new RawTable(key, title, new[] { new RawRecord(0, title, address, data, 0, size) }));
        }

        void AddTable(string key, string title, uint address, int count, int size, Func<int, byte[], string?> getLabel)
        {
            if (ReadTable(address, count, size) is byte[] data)
                AddRecords(key, title, data, address, size, getLabel);
        }

        // getLabel liefert null für unbelegte Plätze.
        void AddRecords(string key, string title, byte[] data, uint address, int size, Func<int, byte[], string?> getLabel)
        {
            var records = new List<RawRecord>();
            int count = data.Length / size;
            for (int index = 0; index < count; index++)
            {
                if (getLabel(index, data) is string label)
                    records.Add(new RawRecord(index, label, (uint)(address + index * size), data, index * size, size));
            }

            if (count > 0)
                result.Add(new RawTable(key, title, records, count - records.Count));
        }

        void AddBuildings()
        {
            var records = new List<RawRecord>();
            int slots = 0;
            for (int town = 0; town < tables.TownsCount; town++)
            {
                uint address = BitConverter.ToUInt32(tables.Town(town)[0x75C..]);
                ushort count = BitConverter.ToUInt16(tables.Town(town)[0x776..]);
                if (ReadTable(address, count, BUILDING_SIZE) is not byte[] data)
                    continue;

                HashSet<int> free = FollowIndexChain(BitConverter.ToUInt16(tables.Town(town)[0x760..]), count, index => BitConverter.ToUInt16(data, index * BUILDING_SIZE + 4));
                slots += count;
                records.AddRange(Enumerable.Range(0, count).Where(index => !free.Contains(index)).Select(index => new RawRecord(
                    index, $"{Town(town)} · {GameFieldFormatter.GetBuildingName(data[index * BUILDING_SIZE + 3])}",
                    (uint)(address + index * BUILDING_SIZE), data, index * BUILDING_SIZE, BUILDING_SIZE)));
            }

            result.Add(new RawTable("gebaeude", L.T("Gebäude"), records, slots - records.Count));
        }

        void AddImports()
        {
            var records = new List<RawRecord>();
            for (int town = 0; town < tables.TownsCount; town++)
            {
                string? name = Town(town);
                AddChain(records, BitConverter.ToUInt32(tables.Town(town)[0x9B4..]), IMPORT_SIZE, 0,
                    data => $"{name} · {(ImportInfo.GetGood(data[0x10]) is GoodId good ? GameDefinitions.Goods[(int)good].NameDe : L.T("unbekannte Ware"))}");
            }

            AddIfAny("import", L.T("Tägliche Warenimporte"), records);
        }

        void AddConvoys()
        {
            ushort count = _reader.ReadUInt16((IntPtr)(shipsTable + 0xF6));
            var used = Enumerable.Range(0, tables.ShipsCount)
                .Where(ship => IsShipInUse(tables.Ship(ship)))
                .Select(ship => (int)BitConverter.ToUInt16(tables.Ship(ship)[8..]))
                .ToHashSet();
            AddTable("konvoi", L.T("Konvois"), _reader.ReadUInt32((IntPtr)(shipsTable + 8)), count, CONVOY_SIZE, (index, data) => used.Contains(index)
                ? L.F($"Konvoi {index} · {Ship(BitConverter.ToUInt16(data, index * CONVOY_SIZE + 0x10)) ?? L.T("ohne Führungsschiff")}")
                : null);
        }

        void AddRouteStops()
        {
            IntPtr header = (IntPtr)(module + Build.RouteTableRva);
            ushort count = _reader.ReadUInt16(header + 2);
            ushort first = _reader.ReadUInt16(header);
            if (ReadTable(_reader.ReadUInt32(header + 4), count, ROUTE_STOP_SIZE) is not byte[] data)
                return;
            HashSet<int> free = FollowIndexChain(first, count, index => BitConverter.ToUInt16(data, index * ROUTE_STOP_SIZE));
            AddRecords("halt", L.T("Routenhalte"), data, _reader.ReadUInt32(header + 4), ROUTE_STOP_SIZE,
                (index, _) => free.Contains(index) ? null : Town(data[index * ROUTE_STOP_SIZE + 2]) ?? L.F($"Halt {index}"));
        }

        void AddTasks()
        {
            if (tables.Tasks is null)
                return;
            IntPtr header = (IntPtr)(module + Build.TaskListRva);
            int tableCount = result.Count;
            AddTable("termin", L.T("Termine"), _reader.ReadUInt32(header), _reader.ReadUInt16(header + 0x0C), TASK_SIZE, (index, data) =>
                tables.Tasks.ContainsKey((ushort)index)
                    ? $"{GameTime.FormatDate(BitConverter.ToUInt32(data, index * TASK_SIZE))} · {DescribeTask(data.AsSpan(index * TASK_SIZE, TASK_SIZE))}"
                    : null);
            if (result.Count > tableCount)
                result[^1] = result[^1] with { Records = result[^1].Records.OrderBy(record => BitConverter.ToUInt32(record.Data)).ToList() };

            string DescribeTask(ReadOnlySpan<byte> task)
            {
                ushort kind = BitConverter.ToUInt16(task[6..]);
                string title = GameFieldFormatter.GetVariantTitle("termin.", kind);
                return kind switch
                {
                    TASK_MISSION => MissionNames.GetTitle(BitConverter.ToUInt16(task[0x10..])),
                    TASK_COMPUTER_MERCHANT when Merchant(BitConverter.ToUInt16(task[8..])) is string merchant => $"{title} · {merchant}",
                    _ => title
                };
            }
        }

        // Briefe hängen je Händler an einer Kette, der neueste zuerst; manche belegen mehrere Einträge.
        void AddLetters()
        {
            IntPtr header = (IntPtr)(module + Build.LetterListRva);
            uint address = _reader.ReadUInt32(header);
            ushort count = _reader.ReadUInt16(header + 6);
            if (ReadTable(address, count, LETTER_SIZE) is not byte[] data)
                return;

            var records = new List<RawRecord>();
            var seen = new HashSet<int>();
            for (int merchant = 0; merchant < tables.MerchantsCount; merchant++)
            {
                // Den eigenen Namen hinter jedem Brief braucht niemand.
                string recipient = merchant == tables.Player ? string.Empty : $" · {Merchant(merchant)}";
                ushort first = BitConverter.ToUInt16(tables.Merchants, merchant * MERCHANT_SIZE + 0x0A);
                foreach (int index in FollowIndexChain(first, count, index => BitConverter.ToUInt16(data, index * LETTER_SIZE + 6)).Where(seen.Add))
                {
                    int start = index * LETTER_SIZE;
                    records.Add(new RawRecord(index,
                        $"{GameTime.FormatDate(LetterCategories.GetTime(data.AsSpan(start)))} · {GameFieldFormatter.GetVariantTitle("brief.", data[start + 4])}{recipient}",
                        (uint)(address + start), data, start, LETTER_SIZE) { Category = LetterCategories.GetName(data[start + 4]) });
                }
            }

            result.Add(new RawTable("brief", L.T("Briefe"), records, count - records.Count));
        }

        void AddPrinces()
        {
            uint address = _reader.ReadUInt32(_gameWorldAddress + 0xDD0);
            if (ReadTable(address, tables.TownsCount, PRINCE_SIZE) is not byte[] data)
                return;

            AddRecords("fuerst", L.T("Landesfürsten"), data, address, PRINCE_SIZE, (index, _) => Town(index));
            var sieges = new List<RawRecord>();
            var deliveries = new List<RawRecord>();
            var loans = new List<RawRecord>();
            for (int town = 0; town < tables.TownsCount; town++)
            {
                string label = Town(town) ?? L.F($"Stadt {town}");
                int start = town * PRINCE_SIZE;
                uint siege = BitConverter.ToUInt32(data, start + 8);
                if (ReadTable(siege, 1, SIEGE_SIZE) is byte[] siegeData)
                    sieges.Add(new RawRecord(town, (tables.Town(town)[0x2C8] & 0x10) != 0 ? L.F($"{label} · läuft") : L.F($"{label} · beendet"), siege, siegeData, 0, SIEGE_SIZE));
                AddChain(deliveries, BitConverter.ToUInt32(data, start + 0x101C), DELIVERY_SIZE, 8, _ => label);
                AddChain(loans, BitConverter.ToUInt32(data, start + 0x1020), GOODS_LOAN_SIZE, 0x10, _ => label);
            }

            AddIfAny("belagerung", L.T("Belagerungen"), sieges);
            AddIfAny("vertrag", L.T("Lieferverträge der Landesfürsten"), deliveries);
            AddIfAny("warenkredit", L.T("Warenkredite der Landesfürsten"), loans);
        }

        void AddIfAny(string key, string title, List<RawRecord> records)
        {
            if (records.Count > 0)
                result.Add(new RawTable(key, title, records));
        }

        void AddChain(List<RawRecord> records, uint address, int size, int nextOffset, Func<byte[], string> getLabel)
        {
            var visited = new HashSet<uint>();
            while (visited.Count < MAX_CHAIN_LENGTH && visited.Add(address) && ReadTable(address, 1, size) is byte[] data)
            {
                records.Add(new RawRecord(records.Count, getLabel(data), address, data, 0, size));
                address = BitConverter.ToUInt32(data, nextOffset);
            }
        }
    }

    private static HashSet<int> FollowIndexChain(ushort first, int count, Func<int, ushort> getNext)
    {
        var visited = new HashSet<int>();
        int index = first;
        while (index < count && visited.Add(index))
            index = getNext(index);
        return visited;
    }

    /// <summary>Betriebe hängen je Kontor an einer Kette; alle übrigen Plätze sind frei.</summary>
    private Dictionary<int, string> GetUsedBusinesses(WorldTables tables, byte[] businesses)
    {
        if (ReferenceEquals(_usedBusinessesSource, businesses))
            return _usedBusinesses;

        _usedBusinessesSource = businesses;
        _usedBusinesses = new Dictionary<int, string>();
        int count = businesses.Length / BUSINESS_RECORD_SIZE;
        for (int office = 0; office < tables.OfficesCount; office++)
        {
            ushort owner = BitConverter.ToUInt16(tables.Office(office)[0x2C4..]);
            if (owner == ushort.MaxValue)
                continue;
            ushort first = BitConverter.ToUInt16(tables.Office(office)[0x2CC..]);
            foreach (int index in FollowIndexChain(first, count, index => BitConverter.ToUInt16(businesses, index * BUSINESS_RECORD_SIZE + 8)))
            {
                int start = index * BUSINESS_RECORD_SIZE;
                _usedBusinesses[index] = $"{FormatTownName(businesses[start + 7], tables.TownIds)} · {GameFieldFormatter.GetBusinessName(businesses[start + 6])} · {tables.MerchantNames.GetValueOrDefault(owner, "?")}";
            }
        }

        return _usedBusinesses;
    }

    private byte[]? _usedBusinessesSource;
    private Dictionary<int, string> _usedBusinesses = new();

    /// <summary>
    /// Alle Schiffsnamen nach Nummer, wie sie in Schiffen, Briefen und Terminen stehen: zuerst die
    /// vorgegebenen, danach die vom Spieler vergebenen.
    /// </summary>
    private Func<int, string?> CreateShipNameReader()
    {
        ushort presetCount = ReadCount(0);
        (uint texts, byte[]? table)[] parts = { ReadPart(0, presetCount), ReadPart(4, ReadCount(2) - presetCount) };
        var names = new Dictionary<int, string?>();
        return index =>
        {
            if (names.TryGetValue(index, out string? known))
                return known;
            (uint texts, byte[]? table) = parts[index < presetCount ? 0 : 1];
            int position = (index < presetCount ? index : index - presetCount) * sizeof(ushort);
            return names[index] = index < 0 || table is null || position >= table.Length
                ? null
                : ReadGameString((IntPtr)(texts + BitConverter.ToUInt16(table, position)), 32) ?? L.F($"Schiffsname {index}");
        };

        ushort ReadCount(uint offset) => _reader.ReadUInt16(GetAddress(Build.ShipNameCountRva + offset));
        IntPtr GetAddress(uint rva) => (IntPtr)(_reader.ModuleBaseAddress.ToInt64() + rva);

        (uint, byte[]?) ReadPart(uint offset, int count) => (
            _reader.ReadUInt32(GetAddress(Build.ShipNamesRva + offset)),
            ReadTable(_reader.ReadUInt32(GetAddress(Build.ShipNameOffsetsRva + offset)), count, sizeof(ushort)));
    }
}
