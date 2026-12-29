namespace Diagnostic;

/// <summary>Liest Kirche, Mauer, Garnison, Waffenschmied, Landesfürst, Wahl, Kredite, Firmenanteile und Sichtungen.</summary>
public partial class GameReader
{
    private const ushort TASK_SHARE = 0x18;
    private const int WALL_RINGS = 3;
    private const ushort SHIP_STATUS_PIRATE = 0x12;

    /// <summary>Auswertung der städtischen Gebäudeliste.</summary>
    private sealed record BuildingSurvey(int[] Counts, int[] InConstruction, IReadOnlyList<WallRing> Rings, int[] OwnCounts)
    {
        public int WallBuilt => Counts[0x36] + Counts[0x37] + Counts[0x38];
        public int WallOpen => Rings.Sum(ring => ring.Open);
    }

    /// <summary>
    /// Zählt die Gebäudeliste der Stadt (8 Bytes je Eintrag: Lage, Besitzer, Art, nächster Eintrag).
    /// Freie und im Bau befindliche Einträge sowie offene Mauerabschnitte hängen an eigenen Ketten.
    /// Mauerteile tragen statt des Besitzers die Kennung ihres Rings (0xFF, 0xFE, 0xFD).
    /// </summary>
    private BuildingSurvey? ReadBuildings(ReadOnlySpan<byte> town, int? player)
    {
        ushort size = BitConverter.ToUInt16(town[0x776..]);
        if (ReadTable(BitConverter.ToUInt32(town[0x75C..]), size, BUILDING_SIZE) is not byte[] data)
            return null;

        const int done = 0, free = 1, building = 2, open = 3;
        var states = new int[size];
        Follow(BitConverter.ToUInt16(town[0x760..]), free);
        Follow(BitConverter.ToUInt16(town[0x762..]), building);
        Follow(BitConverter.ToUInt16(town[0x766..]), open);

        var counts = new int[(int)BuildingType.Count];
        var inConstruction = new int[(int)BuildingType.Count];
        var own = new int[(int)BuildingType.Count];
        var walls = new int[WALL_RINGS, 4];
        for (int index = 0; index < size; index++)
        {
            byte type = data[index * BUILDING_SIZE + 3];
            if (type >= counts.Length || states[index] == free)
                continue;

            if (states[index] == done)
                counts[type]++;
            else if (states[index] == building)
                inConstruction[type]++;
            if (states[index] == done && data[index * BUILDING_SIZE + 2] == player)
                own[type]++;
            int ring = 0xFF - data[index * BUILDING_SIZE + 2];
            if (type is >= 0x36 and <= 0x38 && ring < WALL_RINGS)
                walls[ring, states[index]]++;
        }

        return new BuildingSurvey(counts, inConstruction, Enumerable.Range(0, WALL_RINGS)
            .Select(ring => new WallRing(ring + 1, walls[ring, done], walls[ring, building], walls[ring, open]))
            .Where(ring => ring.Built + ring.Building + ring.Open > 0)
            .ToList(), own);

        void Follow(int index, int state)
        {
            while (index < size && states[index] == done)
            {
                states[index] = state;
                index = BitConverter.ToUInt16(data, index * BUILDING_SIZE + 4);
            }
        }
    }

    /// <summary>
    /// Seewege aller Städtepaare. Das Spiel rechnet je Wegstück 16 × längere + 7 × kürzere Achse (Spielcode 0x005169C0).
    /// Die Wege ändern sich nur mit der Städteliste und werden deshalb nur dann neu gelesen.
    /// </summary>
    private int[,]? ReadSeaDistances(int townsCount)
    {
        uint routes = _reader.ReadUInt32((IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.SeaRoutesRva));
        if (!IsValidGameAddress(routes))
            return null;
        uint table = _reader.ReadUInt32((IntPtr)(routes + 0x10));
        if (_seaDistances is not null && _seaDistancesKey == (table, townsCount))
            return _seaDistances;
        if (ReadTable(table, townsCount * townsCount, 4) is not byte[] entries)
            return null;

        var distances = new int[townsCount, townsCount];
        var header = new byte[8];
        for (int from = 0; from < townsCount; from++)
        {
            for (int to = 0; to < townsCount; to++)
            {
                uint entry = BitConverter.ToUInt32(entries, (from * townsCount + to) * 4);
                if (from == to || !IsValidGameAddress(entry) || !_reader.ReadMemory((IntPtr)entry, header))
                    continue;
                int count = BitConverter.ToInt32(header, 4);
                if (count is < 2 or > 4096 || ReadTable(BitConverter.ToUInt32(header, 0), count, 4) is not byte[] points)
                    continue;
                for (int point = 1; point < count; point++)
                {
                    int x = Math.Abs(BitConverter.ToInt16(points, point * 4) - BitConverter.ToInt16(points, point * 4 - 4));
                    int y = Math.Abs(BitConverter.ToInt16(points, point * 4 + 2) - BitConverter.ToInt16(points, point * 4 - 2));
                    distances[from, to] += 16 * Math.Max(x, y) + 7 * Math.Min(x, y);
                }
            }
        }

        _seaDistances = distances;
        _seaDistancesKey = (table, townsCount);
        return distances;
    }

    private int[,]? _seaDistances;
    private (uint Table, int TownsCount) _seaDistancesKey;

    private int? ReadDifficulty()
    {
        uint settings = _reader.ReadUInt32((IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.DifficultyRva));
        if (!IsValidGameAddress(settings))
            return null;
        byte value = _reader.ReadByte((IntPtr)(settings + 0x16));
        return value <= 2 ? value : null;
    }

    private static ChurchInfo ReadChurch(ReadOnlySpan<byte> town, BuildingSurvey? buildings, int costStep)
    {
        ReadOnlySpan<byte> data = town[0x794..];
        int level = data[0x0F];
        return new ChurchInfo(
            level,
            BitConverter.ToInt32(data[4..]),
            ChurchInfo.GetCost(level, costStep),
            BitConverter.ToInt32(data[8..]),
            buildings?.InConstruction[(int)BuildingType.Church] > 0,
            data[0x0C], data[0x0D], data[0x0E]);
    }

    private static GarrisonInfo ReadGarrison(ReadOnlySpan<byte> town) => new(
        town.Slice(0x998, 4).ToArray().Select(value => (int)value).ToArray(),
        town.Slice(0x99C, 4).ToArray().Select(value => (int)value).ToArray(),
        BitConverter.ToUInt16(town[0x9A0..]));

    /// <summary>Freie Plätze für Hafentürme: bis zu sechs Lagen, 0xFF = vergeben oder nicht vorhanden.</summary>
    private static int CountFreePortSites(ReadOnlySpan<byte> town)
    {
        int count = 0;
        for (int site = 0; site < 6; site++)
        {
            if (town[0x7C4 + site * 2] != 0xFF)
                count++;
        }

        return count;
    }

    private static int[] ReadWeaponsmithStock(ReadOnlySpan<byte> town)
    {
        int[] rawPerWeapon = { 1000, 1000, 2000, 2000, 2000, 1000 };
        var stock = new int[rawPerWeapon.Length];
        for (int weapon = 0; weapon < stock.Length; weapon++)
            stock[weapon] = Math.Max(0, BitConverter.ToInt32(town[(0x124 + weapon * 4)..])) / rawPerWeapon[weapon];
        return stock;
    }

    /// <summary>Betriebe, Beschäftigte und Warenmengen aller Kontore einer Stadt, getrennt nach Spieler und Gegnern.</summary>
    private (MerchantGoodFlows Flows, Dictionary<BusinessId, BusinessWorkforce> Workforce)? ReadMerchantBusinesses(
        WorldTables tables, int town, byte[]? businesses)
    {
        if (tables.OfficesCount == 0 || businesses is null || tables.Player is not int player)
            return null;

        var flows = new MerchantGoodFlows(new int[24], new int[24], new int[24], new int[24], new int[24]);
        var workforce = new Dictionary<BusinessId, BusinessWorkforce>();
        ReadOnlySpan<byte> townData = tables.Town(town);
        foreach (BusinessId business in Enum.GetValues<BusinessId>().Where(id => id >= BusinessId.HuntingLodge))
        {
            int townEmployees = BitConverter.ToUInt16(townData[((int)TOWN_BUSINESSES_OFFSET + (int)business * (int)BUSINESS_SIZE + 4)..]);
            workforce[business] = new BusinessWorkforce(0, 0, 0, 0, 0, 0, townEmployees);
        }

        var visited = new HashSet<int>();
        int office = BitConverter.ToUInt16(townData[TOWN_FIRST_OFFICE_OFFSET..]);
        while (office < tables.OfficesCount && visited.Add(office))
        {
            ReadOnlySpan<byte> data = tables.Office(office);
            bool isOwn = BitConverter.ToUInt16(data[OFFICE_MERCHANT_INDEX_OFFSET..]) == player;
            for (int good = 0; good < 24; good++)
            {
                if (isOwn)
                    flows.OwnStock[good] += BitConverter.ToInt32(data[(4 + good * 4)..]);
                (isOwn ? flows.OwnConsumption : flows.RivalConsumption)[good] += BitConverter.ToInt32(data[(0x64 + good * 4)..]);
                (isOwn ? flows.OwnProduction : flows.RivalProduction)[good] += BitConverter.ToInt32(data[(0xC4 + good * 4)..]);
            }

            var chain = new HashSet<int>();
            int index = BitConverter.ToUInt16(data[OFFICE_FIRST_BUSINESS_OFFSET..]);
            while (index < BUSINESS_POOL_CAPACITY && chain.Add(index))
            {
                ReadOnlySpan<byte> record = businesses.AsSpan(index * BUSINESS_RECORD_SIZE, BUSINESS_RECORD_SIZE);
                if (workforce.TryGetValue((BusinessId)record[6], out BusinessWorkforce? entry))
                {
                    int employees = BitConverter.ToUInt16(record[4..]);
                    int workplaces = BitConverter.ToUInt16(record[(BUSINESS_EMPLOYEES_FIRST_SEASON_OFFSET + 2)..]);
                    double count = workplaces / (record[6] is (byte)BusinessId.Brickworks or (byte)BusinessId.Pitchmaker ? 15.0 : 30.0);
                    workforce[(BusinessId)record[6]] = isOwn
                        ? entry with { OwnCount = entry.OwnCount + count, OwnEmployees = entry.OwnEmployees + employees, OwnWorkplaces = entry.OwnWorkplaces + workplaces }
                        : entry with { RivalCount = entry.RivalCount + count, RivalEmployees = entry.RivalEmployees + employees, RivalWorkplaces = entry.RivalWorkplaces + workplaces };
                }

                index = BitConverter.ToUInt16(record[8..]);
            }

            office = BitConverter.ToUInt16(data[OFFICE_NEXT_IN_TOWN_OFFSET..]);
        }

        return (flows, workforce);
    }

    private byte[]? ReadBusinessPool() =>
        ReadTable(_reader.ReadUInt32(_gameWorldAddress + 0x70), BUSINESS_POOL_CAPACITY, BUSINESS_RECORD_SIZE);

    /// <summary>Kette der täglichen Warenimporte einer Stadt (Datensatz „import“ im Feldkatalog).</summary>
    private List<ImportInfo> ReadImports(uint address)
    {
        var imports = new List<ImportInfo>();
        while (imports.Count < GameDefinitions.Goods.Length && ReadTable(address, 1, IMPORT_SIZE) is byte[] data)
        {
            if (ImportInfo.GetGood(data[0x10]) is GoodId good)
                imports.Add(new ImportInfo(good, BitConverter.ToInt32(data, 4), BitConverter.ToUInt16(data, 0x0C), BitConverter.ToUInt16(data, 0x0E))
                {
                    HanseRawPerDay = BitConverter.ToInt32(data, 8)
                });
            address = BitConverter.ToUInt32(data, 0);
        }

        return imports;
    }

    private SiegeInfo? ReadSiege(ReadOnlySpan<byte> townData, int town)
    {
        const int gunEntrySize = 12;
        uint princes = _reader.ReadUInt32(_gameWorldAddress + 0xDD0);
        if (!IsValidGameAddress(princes)
            || ReadTable(_reader.ReadUInt32((IntPtr)(princes + town * PRINCE_SIZE + 8)), 1, SIEGE_SIZE) is not byte[] data)
            return null;

        ushort buildingCount = BitConverter.ToUInt16(townData[0x776..]);
        byte[]? buildings = ReadTable(BitConverter.ToUInt32(townData[0x75C..]), buildingCount, BUILDING_SIZE);
        BuildingType? GetBuilding(uint index) => buildings is null || index >= buildingCount ? null : (BuildingType)buildings[index * BUILDING_SIZE + 3];

        // Je Geschütz am Tor ein Eintrag zu 12 Byte, der Gebäudeplatz steht bei +8.
        int guns = Math.Max(0, (int)BitConverter.ToInt16(data, 0x242)), target = data[0x6C];
        var largeGuns = new List<bool>();
        if (guns is > 0 and <= 8 && ReadTable(BitConverter.ToUInt32(data, 0x250), guns, gunEntrySize) is byte[] entries)
        {
            largeGuns = Enumerable.Range(0, guns).OrderByDescending(gun => gun == target)
                .Select(gun => GetBuilding(BitConverter.ToUInt32(entries, gun * gunEntrySize + 8)) != BuildingType.GateBombard).ToList();
        }

        return new SiegeInfo
        {
            AttackersRaw = Enumerable.Range(0, 5).Select(kind => BitConverter.ToInt32(data, 0x21C + kind * 4)).ToArray(),
            DefendersRaw = Enumerable.Range(0, 4).Select(kind => BitConverter.ToInt32(data, 0x230 + kind * 4)).ToArray(),
            InTraining = townData.Slice(0x99C, 4).ToArray().Select(count => (int)count).ToArray(),
            TimeRaw = _reader.ReadUInt32(_gameWorldAddress + 0x14),
            GateRaw = BitConverter.ToInt32(data, 0),
            RamRaw = BitConverter.ToInt32(data, 4),
            GunsRaw = BitConverter.ToInt32(data, 0x240),
            LargeGuns = largeGuns,
            HasPitchChute = data[0x6D] < 3 && GetBuilding(BitConverter.ToUInt32(data, 0x244 + data[0x6D] * 4))
                is BuildingType.PitchShootA or BuildingType.PitchShootB,
            PitchRemainder = data[0x62C],
            IsGateOpen = data[0x78] != 0,
            HasFallen = data[0x79] != 0,
            IsRetreating = BitConverter.ToUInt16(data, 0x3A) != 0,
            PlunderSteps = BitConverter.ToUInt16(data, 0x3C),
            StepsToBattle = BitConverter.ToUInt16(data, 0x42),
            MarchSteps = BitConverter.ToUInt16(data, 0x66),
            RansomOffers = _reader.ReadByte((IntPtr)(princes + town * PRINCE_SIZE + 0x101A))
        };
    }

    private PrinceInfo? ReadPrince(WorldTables tables, int town)
    {
        uint table = _reader.ReadUInt32(_gameWorldAddress + 0xDD0);
        if (!IsValidGameAddress(table))
            return null;

        var data = new byte[0x14];
        IntPtr prince = (IntPtr)(table + town * PRINCE_SIZE);
        if (!_reader.ReadMemory(prince + 0x1010, data))
            return null;

        List<GoodId> goods = data.Take(4).TakeWhile(good => good < GameDefinitions.Goods.Length).Select(good => (GoodId)good).ToList();
        return new PrinceInfo(
            BitConverter.ToUInt16(data, 8),
            data[0x0B] != 0xFF,
            _reader.ReadUInt32(prince),
            goods,
            data.Skip(4).Take(goods.Count).Select(months => (int)months).ToList(),
            ReadPrinceContracts(tables, BitConverter.ToUInt32(data, 0x0C)));
    }

    private List<PrinceContract>? ReadPrinceContracts(WorldTables tables, uint address)
    {
        var contracts = new List<PrinceContract>();
        var record = new byte[12];
        while (address != 0 && contracts.Count < 32)
        {
            if (!IsValidGameAddress(address) || !_reader.ReadMemory((IntPtr)address, record))
                return null;
            if (record[0] >= GameDefinitions.Goods.Length)
                return null;
            contracts.Add(new PrinceContract(
                (GoodId)record[0], record[1], BitConverter.ToUInt16(record, 4), BitConverter.ToUInt16(record, 6),
                record[3] < tables.MerchantsCount ? tables.MerchantNames.GetValueOrDefault(record[3]) : null,
                record[3] == tables.Player));
            address = BitConverter.ToUInt32(record, 8);
        }

        return contracts;
    }

    /// <summary>Händler, die nach den Regeln des Spiels jetzt zur Bürgermeisterwahl anträten.</summary>
    private static List<ElectionMerchant> ReadElectionMerchants(WorldTables tables, int town)
    {
        var candidates = new List<ElectionMerchant>();
        for (int merchant = tables.MerchantsCount - 1; merchant >= 0; merchant--)
        {
            ReadOnlySpan<byte> data = tables.Merchants.AsSpan(merchant * MERCHANT_SIZE, MERCHANT_SIZE);
            ushort kind = BitConverter.ToUInt16(data[8..]);
            bool isAllowed = kind == 0 || (kind & 4) == 0;
            bool hasOffice = (BitConverter.ToUInt32(data[0x468..]) & (1u << town)) != 0;
            if (isAllowed && hasOffice && data[0x19] == town && data[0x39C + town] >= 5)
            {
                candidates.Add(new ElectionMerchant(
                    merchant,
                    tables.MerchantNames.GetValueOrDefault(merchant, L.T("Unbekannt")),
                    (int)BitConverter.ToSingle(data[(0x2FC + town * 4)..]),
                    merchant == tables.Player));
            }
        }

        return candidates;
    }

    private static AldermanElection? ReadAldermanElection(WorldTables tables, byte alderman, int aldermanTown)
    {
        if (tables.Merchants.Length < tables.MerchantsCount * MERCHANT_SIZE)
            return null;

        var towns = new List<AldermanTownCandidate>();
        int bribed = 0, ownBribed = 0;
        for (int town = 0; town < tables.TownsCount; town++)
        {
            ReadOnlySpan<byte> data = tables.Town(town);
            foreach (byte briber in data.Slice(0x6DC, 4))
            {
                if (briber < tables.MerchantsCount)
                    bribed++;
                if (briber < tables.MerchantsCount && briber == tables.Player)
                    ownBribed++;
            }
            // Führt ein Händler die Stadt, sucht das Spiel den Ratsherrn nach der Nummer des Eldermanns aus (0x0052998B).
            bool hasMerchantMayor = data[0x6F1] < tables.MerchantsCount;
            int councillor = (0xFF - (hasMerchantMayor ? alderman : data[0x6F1])) & 3;
            string name = JoinName(
                GetPersonName(data[0x6D4 + councillor], tables.MaleNames, tables.FemaleNames),
                GetFamilyName(tables.FamilyNames, data[0x6D8 + councillor])) ?? L.T("Unbekannt");
            towns.Add(new AldermanTownCandidate(
                town, FormatTownName((byte)town, tables.TownIds), name, BitConverter.ToInt32(data[0x2D4..]), HasCouncil(town), hasMerchantMayor));
        }

        var merchants = new List<AldermanMerchant>();
        var humanRanks = new List<int>();
        int? playerRank = null;
        for (int merchant = 0; merchant < tables.MerchantsCount; merchant++)
        {
            ReadOnlySpan<byte> data = tables.Merchants.AsSpan(merchant * MERCHANT_SIZE, MERCHANT_SIZE);
            byte home = data[0x19];
            if (home >= tables.TownsCount)
                continue;
            int rank = data[0x39C + home];
            if (BitConverter.ToUInt16(data[8..]) == 0)
                humanRanks.Add(rank);
            if (merchant == tables.Player)
                playerRank = rank;
            merchants.Add(new AldermanMerchant(
                merchant, tables.MerchantNames.GetValueOrDefault(merchant, L.T("Unbekannt")), FormatTownName(home, tables.TownIds),
                HasCouncil(home), data[0x37], GetHanseReputation(tables, data), merchant == tables.Player));
        }

        return new AldermanElection(alderman, aldermanTown, bribed, ownBribed, humanRanks, playerRank, towns, merchants);

        bool HasCouncil(int town) => (BitConverter.ToUInt32(tables.Town(town)[0x2C8..]) & 0x40) != 0;
    }

    /// <summary>
    /// Ansehen für die Eldermannwahl (Spielcode 0x004F73D0): doppelt der Teil, der in jeder Stadt gleich ist, dazu je Stadt das
    /// Ansehen aus Handel und in Städten mit Rat oder Kontor auch das bleibende und das abklingende.
    /// </summary>
    private static int GetHanseReputation(WorldTables tables, ReadOnlySpan<byte> merchant)
    {
        float score = 2 * (BitConverter.ToSingle(merchant[0x2FC..]) - Part(merchant, 0, 0) - Part(merchant, 0, 2) - Part(merchant, 0, 1));
        for (int town = tables.TownsCount - 1; town >= 0; town--)
        {
            score += Part(merchant, town, 2);
            if ((BitConverter.ToUInt32(tables.Town(town)[0x2C8..]) & 0xC0) != 0)
                score += Part(merchant, town, 0) + Part(merchant, town, 1);
        }
        return float.IsFinite(score) ? (int)Math.Clamp(score, short.MinValue, short.MaxValue) : 0;

        static float Part(ReadOnlySpan<byte> merchant, int town, int part) => BitConverter.ToSingle(merchant[(0x11C + 12 * town + 4 * part)..]);
    }

    /// <summary>
    /// Kreditgesuch, dessen Zinsstufe im Kreditbüro gerade gewählt wird (Spielcode 0x005B6000). In der Liste davor würfelt das Spiel
    /// ständig neu; hier nur noch, wenn sich die Zinsstufe ändert. Beim Vergeben übernimmt es den Eintrag unverändert.
    /// </summary>
    private OpenLoanOffer? ReadOpenLoanOffer(WorldTables tables)
    {
        const uint firstField = 0xF5C;
        const int entrySize = 16, choosingInterest = 9;
        uint window = _reader.ReadUInt32((IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.LoanWindowRva));
        if (window == 0 || ReadTable(window + firstField, 1, 0x94) is not byte[] data || BitConverter.ToInt32(data, 0x6C) != choosingInterest)
            return null;
        int town = BitConverter.ToInt32(data, 0x70), selected = BitConverter.ToInt32(data, 0x7C);
        if (town < 0 || town >= tables.TownsCount || selected is < 0 or > 2)
            return null;

        ReadOnlySpan<byte> entry = data.AsSpan(selected * entrySize, entrySize);
        int repayment = BitConverter.ToInt32(entry), weeks = entry[0xA], amount = BitConverter.ToUInt16(entry[8..]), level = entry[0xF] & 0xF;
        byte rank = entry[5];
        LoanOffer? offer = ReadLoanOffers(tables, tables.Town(town)[0x9D8..])
            .FirstOrDefault(offer => offer.Rank == rank && offer.Weeks == weeks && offer.BaseAmount == amount);
        return offer is null || level > 4 || repayment < amount
            ? null
            : new OpenLoanOffer(town, offer, level, repayment, entry[0xB] == 0 ? null : GetSeizureValue(repayment, entry[0xB]));
    }

    private static int GetSeizureValue(int repayment, byte lostShare) => (int)(repayment * (256L - lostShare) / 256);

    private static List<LoanOffer> ReadLoanOffers(WorldTables tables, ReadOnlySpan<byte> offers)
    {
        var result = new List<LoanOffer>();
        for (int slot = 0; slot < 3; slot++)
        {
            ReadOnlySpan<byte> data = offers.Slice(slot * 6, 6);
            int amount = BitConverter.ToUInt16(data[4..]);
            if (data[0] < MerchantRank.Names.Length && data[3] > 0 && amount > 0)
                result.Add(new LoanOffer(GetFullName(tables, data[1], data[2]), data[0], data[3], amount));
        }

        return result;
    }

    private static string GetFullName(WorldTables tables, byte firstName, byte familyName) =>
        JoinName(GetPersonName(firstName, tables.MaleNames, tables.FemaleNames), GetFamilyName(tables.FamilyNames, familyName))
            ?? L.T("Name nicht lesbar");

    private List<LoanInfo> ReadLoans(WorldTables tables) => tables.Tasks!.Values
        .Where(task => IsOpenLoan(tables, task) && tables.Player is int player && (task.Data[8] == player || task.Data[9] == player))
        .Select(task =>
        {
            byte[] data = task.Data;
            bool isGranted = data[8] == tables.Player;
            byte partner = isGranted ? data[9] : data[8];
            bool isMerchant = partner < tables.MerchantsCount;
            return new LoanInfo(
                isGranted,
                isMerchant ? tables.MerchantNames.GetValueOrDefault(partner, L.T("Unbekannt"))
                    : isGranted ? GetFullName(tables, data[14], data[15]) : L.T("Geldverleiher der Stadt"),
                isGranted && !isMerchant ? data[13] : null,
                FormatTownName(data[12], tables.TownIds),
                BitConverter.ToInt32(data, 0),
                BitConverter.ToUInt32(data, 4),
                task.Time,
                isMerchant ? null : WillDefault(data))
            {
                SeizureValue = isGranted && !isMerchant && WillDefault(data) ? GetSeizureValue(BitConverter.ToInt32(data, 0), data[4]) : null,
                IsOverdue = isGranted && !isMerchant && data[0xA] == 0
            };
        })
        .OrderBy(loan => loan.DueRaw)
        .ToList();

    /// <summary>
    /// Kredit, bei dem noch Geld fließt: Gläubiger +8, Schuldner +9 (Spielcode 0x004DB4E0). Nach dem ersten Termin steht
    /// der Zins (+0xA) auf 0; dann schuldet nur noch ein Händler etwas, oder ein ausgefallener Kredit wartet zehn Tage auf die Pfändung.
    /// </summary>
    private static bool IsOpenLoan(WorldTables tables, TaskEntry task) =>
        task.Kind == TASK_LOAN && BitConverter.ToInt32(task.Data, 0) > 0
        && (task.Data[8] < tables.MerchantsCount || task.Data[9] < tables.MerchantsCount)
        && (task.Data[9] < tables.MerchantsCount || task.Data[0xA] != 0 || WillDefault(task.Data));

    /// <summary>Beim Vergeben legt das Spiel im niedrigsten Byte des Datums ab, ob der Kredit ausfällt und wie viel davon verloren ist (0x0051D403, 0x00539E43).</summary>
    private static bool WillDefault(byte[] data) => data[4] != 0;

    private string GetLender(WorldTables tables, byte[] data) => data[8] < tables.MerchantsCount
        ? tables.MerchantNames.GetValueOrDefault(data[8], L.T("Unbekannt")) : L.T("Geldverleiher der Stadt");

    private string GetBorrower(WorldTables tables, byte[] data) => data[9] < tables.MerchantsCount
        ? tables.MerchantNames.GetValueOrDefault(data[9], L.T("Unbekannt")) : GetFullName(tables, data[14], data[15]);

    private static List<ShareInfo> ReadShares(WorldTables tables) => tables.Tasks!.Values
        .Where(task => task.Kind == TASK_SHARE && task.Data[8] < tables.MerchantsCount && task.Data[10] is > 0 and <= 100)
        .Select(task =>
        {
            byte company = task.Data[8], holder = task.Data[9];
            bool hasHolder = holder < tables.MerchantsCount;
            return new ShareInfo(
                company,
                tables.MerchantNames.GetValueOrDefault(company, L.T("Unbekannt")),
                BitConverter.ToInt32(tables.Merchants, company * MERCHANT_SIZE + 0x46C),
                hasHolder ? holder : null,
                hasHolder ? tables.MerchantNames.GetValueOrDefault(holder, L.T("Unbekannt")) : null,
                task.Data[10],
                task.Data[11],
                BitConverter.ToUInt32(task.Data, 0),
                task.Time);
        })
        .ToList();

    private static PlayerCredit? ReadPlayerCredit(WorldTables tables)
    {
        if (tables.Player is not int player || player >= tables.MerchantsCount)
            return null;
        ReadOnlySpan<byte> data = tables.Merchants.AsSpan(player * MERCHANT_SIZE, MERCHANT_SIZE);
        return new PlayerCredit(BitConverter.ToInt32(data[0x46C..]), BitConverter.ToInt32(data[0x498..]), data[0x1E] != 0);
    }

    /// <summary>Jedes eigene Schiff auf See merkt sich bis zu zwei fremde Schiffe in Sichtweite; nur diese zeigt das Spiel.</summary>
    private static List<SightedShip> ReadSightedShips(WorldTables tables)
    {
        var sighted = new HashSet<ushort>();
        for (int index = 0; index < tables.ShipsCount; index++)
        {
            ReadOnlySpan<byte> ship = tables.Ship(index);
            if (ship[0] != tables.Player || !IsShipInUse(ship) || BitConverter.ToUInt16(ship[0x134..]) is not (0x0F or 0x16))
                continue;
            sighted.Add(BitConverter.ToUInt16(ship[0x50..]));
            sighted.Add(BitConverter.ToUInt16(ship[0x52..]));
        }

        return sighted
            .Where(index => index < tables.ShipsCount && IsShipInUse(tables.Ship(index)))
            .Order()
            .Select(index =>
            {
                ReadOnlySpan<byte> ship = tables.Ship(index);
                return new SightedShip(
                    index, GetShipName(tables, index), BitConverter.ToUInt16(ship[0x134..]) == SHIP_STATUS_PIRATE,
                    BitConverter.ToInt16(ship[0x1E..]), BitConverter.ToInt16(ship[0x22..]));
            })
            .ToList();
    }

    /// <summary>
    /// Vorlauf eines Fests je Stadt. Das Spiel würfelt ihn beim Laden des Spielstands aus;
    /// der Festtag ist der Tag der Ankündigung plus dieser Vorlauf.
    /// </summary>
    private uint[]? ReadCelebrationLeadTimes(int townsCount)
    {
        uint calendar = _reader.ReadUInt32((IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.CelebrationCalendarRva));
        if (!IsValidGameAddress(calendar)
            || ReadTable(_reader.ReadUInt32((IntPtr)(calendar + 0x298)), townsCount, sizeof(uint)) is not byte[] data)
            return null;

        uint[] leadTimes = Enumerable.Range(0, townsCount).Select(town => BitConverter.ToUInt32(data, town * 4)).ToArray();
        // Gültig sind 10 bis 30 Tage in Zweierschritten; alles andere wäre ein falscher Zeiger.
        return leadTimes.All(time => time % 0x200 == 0 && time / 0x200 is >= 5 and <= 15) ? leadTimes : null;
    }
}
