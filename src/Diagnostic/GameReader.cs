using System.Text;

namespace Diagnostic;

public partial class GameReader
{
    private readonly MemoryReader _reader;

    private const int PERSON_SIZE = 0x10;
    private const ushort SHIP_STATUS_LEAVING_PORT = 0x0002;
    private const ushort SHIP_STATUS_AT_SEA = 0x000F;
    private const ushort SHIP_STATUS_SUNK = 0x0011;
    private const int RAW_PER_BARREL = 200;

    public const uint TOWN_SIZE = 0x9F8; // 2552 bytes per town
    private const uint TOWN_BUSINESSES_OFFSET = 0x840;
    private const uint BUSINESS_SIZE = 0x10;
    private const int TOWN_FACILITY_COUNT = 0x15;
    private const int BUSINESS_POOL_CAPACITY = 512;
    private const int BUSINESS_RECORD_SIZE = 0x14;
    private const int BUSINESS_EMPLOYEES_FIRST_SEASON_OFFSET = 0x0A;
    private const int OFFICE_SIZE = 0x44C;
    private const int TOWN_FIRST_OFFICE_OFFSET = 0x784;
    private const int OFFICE_MERCHANT_INDEX_OFFSET = 0x2C4;
    private const int OFFICE_NEXT_IN_TOWN_OFFSET = 0x2CA;
    private const int OFFICE_FIRST_BUSINESS_OFFSET = 0x2CC;
    private const int PLAYER_MERCHANT_INDEX_OFFSET = 0x924;

    private GameBuild? _build;
    private int? _buildProcessId;

    // Resolved GameWorld address (set via known RVA or manual entry)
    private IntPtr _gameWorldAddress = IntPtr.Zero;

    public GameReader(MemoryReader reader)
    {
        _reader = reader;
    }

    public IntPtr GetGameWorldAddress() => _gameWorldAddress;

    /// <summary>
    /// Sets the GameWorld address directly (manual entry or cached value).
    /// </summary>
    public void SetGameWorldAddress(IntPtr address)
    {
        _gameWorldAddress = address;
    }

    /// <summary>Sprache des verbundenen Spiels; null bei einem unbekannten Programmstand.</summary>
    public Language? GameLanguage => GameBuild.Find(ReadBuildTimestamp())?.Language;

    /// <summary>Programmstand des verbundenen Spiels; bestimmt die Startadressen.</summary>
    public GameBuild Build
    {
        get
        {
            if (_build is null || _buildProcessId != _reader.ProcessId)
            {
                _buildProcessId = _reader.ProcessId;
                _build = GameBuild.Find(ReadBuildTimestamp()) ?? GameBuild.English;
            }

            return _build;
        }
    }

    /// <summary>Zeitstempel aus dem Programmkopf des Spiels, unterscheidet die Programmstände.</summary>
    private uint ReadBuildTimestamp()
    {
        IntPtr moduleBase = _reader.ModuleBaseAddress;
        uint headerOffset = _reader.ReadUInt32(moduleBase + 0x3C);
        return headerOffset is > 0 and < 0x1000
            ? _reader.ReadUInt32(moduleBase + (int)headerOffset + 0x08)
            : 0;
    }

    /// <summary>
    /// Bestimmt Programmstand und GameWorld-Adresse des verbundenen Spiels.
    /// Bei unbekanntem Programmstand werden alle bekannten Adresssätze geprüft.
    /// </summary>
    public bool DetectGameWorldAddress(Action<string>? log = null)
    {
        long baseAddr = _reader.ModuleBaseAddress.ToInt64();
        uint timestamp = ReadBuildTimestamp();
        GameBuild? knownBuild = GameBuild.Find(timestamp);
        if (knownBuild is null)
            log?.Invoke(L.F($"[!] Unbekannter Programmstand (Zeitstempel 0x{timestamp:X8}); prüfe bekannte Adressen."));

        foreach (GameBuild build in knownBuild is null ? GameBuild.All : new[] { knownBuild })
        {
            var addr = (IntPtr)(baseAddr + build.GameWorldRva);
            _build = build;
            _buildProcessId = _reader.ProcessId;
            if (ValidateGameWorldAddress(addr) && (knownBuild is not null || ReadSellStartFactor() is not null))
            {
                _gameWorldAddress = addr;
                log?.Invoke(L.F($"[✓] Spielversion {build.Label}, GameWorld: 0x{addr.ToInt64():X8}"));
                return true;
            }
            log?.Invoke(L.F($"[ ] Spielversion {build.Label}: kein geladener Spielstand bei 0x{addr.ToInt64():X8}"));
        }

        _build = null;
        return false;
    }
    private bool ValidateGameWorldAddress(IntPtr addr)
    {
        byte day      = _reader.ReadByte(addr + 0x00);
        byte rawMonth = _reader.ReadByte(addr + 0x01);
        ushort offices = _reader.ReadUInt16(addr + 0x08);
        ushort towns   = _reader.ReadUInt16(addr + 0x10);
        uint townsBase = _reader.ReadUInt32(addr + 0x68);

        return day >= 1 && day <= 31
            && rawMonth <= 11
            && towns >= 12 && towns <= 40
            && offices <= 500
            && townsBase > 0x00400000;
    }

    public bool ReadGameWorld(out byte dayOfMonth, out byte month, out uint gameTimeRaw,
                              out ushort townsCount, out uint townsBaseAddress, out ushort officesCount)
    {
        dayOfMonth = 0;
        month = 0;
        gameTimeRaw = 0;
        townsCount = 0;
        townsBaseAddress = 0;
        officesCount = 0;
        if (!_reader.IsAttached || _gameWorldAddress == IntPtr.Zero) return false;

        IntPtr gw = _gameWorldAddress;
        dayOfMonth       = _reader.ReadByte(gw + 0x00);
        byte rawMonth    = _reader.ReadByte(gw + 0x01);
        officesCount     = _reader.ReadUInt16(gw + 0x08);
        townsCount       = _reader.ReadUInt16(gw + 0x10);
        gameTimeRaw      = _reader.ReadUInt32(gw + 0x14);
        townsBaseAddress = _reader.ReadUInt32(gw + 0x68);

        if (rawMonth > 11)
            return false;

        month = (byte)(rawMonth + 1);

        return dayOfMonth >= 1 && dayOfMonth <= 31
            && townsCount > 0 && townsCount <= 40
            && townsBaseAddress != 0;
    }

    public List<TownSnapshot> ReadAllTowns()
    {
        var list = new List<TownSnapshot>();
        if (!ReadGameWorld(out _, out _, out _, out ushort townsCount, out uint townsBaseAddress, out _))
            return list;

        IntPtr gw = _gameWorldAddress;
        byte[] townIdsArray = _reader.ReadBytes(gw + 0x18, 40);
        int[][][]? businessSeasonEmployeesByTown =
            ReadPlayerBusinessEmployees(
                townsCount,
                townsBaseAddress,
                out string businessDataError,
                out int[][]? businessCountsByTown);

        double? sellStartFactor = ReadSellStartFactor();
        for (int i = 0; i < townsCount; i++)
        {
            IntPtr townAddr = (IntPtr)(townsBaseAddress + (long)(i * TOWN_SIZE));

            byte rawId = _reader.ReadByte(townAddr + 0x2C1);
            if (rawId >= 40 && i < townIdsArray.Length)
                rawId = townIdsArray[i];

            TownId id = rawId < 40 ? (TownId)rawId : TownId.Unknown;
            string name = GameDefinitions.TownNamesDe.TryGetValue(id, out var n)
                ? n : L.F($"Unbekannt (ID: {rawId})");

            short[] facilityProductivities = ReadFacilityProductivities(townAddr);
            byte[]? satisfactionBytes = new byte[3 * sizeof(short)];
            if (!_reader.ReadMemory(townAddr + 0x300, satisfactionBytes))
                satisfactionBytes = null;
            byte[] treasuryBytes = new byte[sizeof(int)];
            int? treasury = _reader.ReadMemory(townAddr + 0x700, treasuryBytes)
                ? BitConverter.ToInt32(treasuryBytes, 0)
                : null;

            list.Add(new TownSnapshot
            {
                ArrayIndex = i,
                Id = id,
                NameDe = name,
                Address = townAddr,
                Treasury = treasury,
                CitizensTotal    = _reader.ReadInt32(townAddr + 0x2D4),
                CitizensRich     = _reader.ReadInt32(townAddr + 0x2D8),
                CitizensWealthy  = _reader.ReadInt32(townAddr + 0x2DC),
                CitizensPoor     = _reader.ReadInt32(townAddr + 0x2E0),
                CitizensBeggar   = _reader.ReadInt32(townAddr + 0x2E4),
                Satisfaction                 = satisfactionBytes is null
                    ? null
                    : Enumerable.Range(0, 3).Select(g => BitConverter.ToInt16(satisfactionBytes, g * 2)).ToArray(),
                RawGoods                     = _reader.ReadInt32Array(townAddr + 0x04,  24),
                RawDailyBusinessConsumption  = _reader.ReadInt32Array(townAddr + 0x64,  24),
                RawDailyProduction           = _reader.ReadInt32Array(townAddr + 0xC4,  24),
                RawDailyCitizensConsumption  = _reader.ReadInt32Array(townAddr + 0x310, 24),
                RawProductionEfficiency      = _reader.ReadInt32Array(townAddr + 0x490, 24),
                RawPriceThresholds           = _reader.ReadInt32Array(townAddr + 0x4F0, 96),
                SellStartFactor              = sellStartFactor,
                IsMarketOpen                 = (_reader.ReadByte(townAddr + 0x76D) & 1) != 0,
                FacilityProductivity         = facilityProductivities,
                BusinessSeasonEmployees      = businessSeasonEmployeesByTown?[i],
                BusinessCountsByType         = businessCountsByTown?[i],
                BusinessDataError            = businessSeasonEmployeesByTown is null ? businessDataError : null
            });
        }

        return list;
    }

    private double? ReadSellStartFactor()
    {
        var bytes = new byte[sizeof(float)];
        if (!_reader.ReadMemory(
                (IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.SellStartFactorRva), bytes))
            return null;

        // Das Spiel kennt 2,2 / 2,0 / 1,8; anderes deutet auf eine abweichende Spielversion hin.
        double factor = Math.Round(BitConverter.ToSingle(bytes, 0), 3);
        return factor is >= 1.5 and <= 3.0 ? factor : null;
    }

    private int[][][]? ReadPlayerBusinessEmployees(
        ushort townsCount,
        uint townsBaseAddress,
        out string error,
        out int[][]? businessCountsByTown)
    {
        error = string.Empty;
        businessCountsByTown = null;
        IntPtr operationsAddress = (IntPtr)(
            _reader.ModuleBaseAddress.ToInt64() + Build.OperationsRva);
        byte[] playerMerchantBytes = new byte[sizeof(int)];
        if (!_reader.ReadMemory(
                operationsAddress + PLAYER_MERCHANT_INDEX_OFFSET,
                playerMerchantBytes))
        {
            error = L.T("Der Spieler-Händlerindex konnte nicht ausgelesen werden.");
            return null;
        }

        int playerMerchantIndex = BitConverter.ToInt32(playerMerchantBytes, 0);
        if (playerMerchantIndex < 0 || playerMerchantIndex > ushort.MaxValue)
        {
            error = L.F($"Ungültiger Spieler-Händlerindex: {playerMerchantIndex}.");
            return null;
        }

        byte[] worldPointers = new byte[0x08];
        byte[] officeCountBytes = new byte[sizeof(ushort)];
        if (!_reader.ReadMemory(_gameWorldAddress + 0x70, worldPointers)
            || !_reader.ReadMemory(_gameWorldAddress + 0x08, officeCountBytes))
        {
            error = L.T("Die Zeiger auf Betriebs- und Kontorspeicher konnten nicht gelesen werden.");
            return null;
        }

        uint businessPoolAddress = BitConverter.ToUInt32(worldPointers, 0);
        uint officesBaseAddress = BitConverter.ToUInt32(worldPointers, 0x04);
        ushort officesCount = BitConverter.ToUInt16(officeCountBytes, 0);
        // Der Betriebspool-Zeiger ist 0, solange noch niemand einen Betrieb besitzt.
        // Das ist nur dann ein Fehler, wenn ein Kontor trotzdem auf einen Betrieb verweist.
        bool hasBusinessPool = IsValidGameAddress(businessPoolAddress);
        if (officesCount > 500
            || (officesCount > 0 && !IsValidGameAddress(officesBaseAddress)))
        {
            error = L.T("Der Kontorspeicher ist im Spielspeicher nicht verfügbar.");
            return null;
        }

        byte[] offices = new byte[officesCount * OFFICE_SIZE];
        if (officesCount > 0
            && !_reader.ReadMemory((IntPtr)officesBaseAddress, offices))
        {
            error = L.T("Der Kontorspeicher konnte nicht vollständig gelesen werden.");
            return null;
        }

        int[][][] employeesByTown = Enumerable.Range(0, townsCount)
            .Select(_ => Enumerable.Range(0, Enum.GetValues<BusinessId>().Length)
                .Select(_ => new int[4])
                .ToArray())
            .ToArray();
        int[][] countsByTown = Enumerable.Range(0, townsCount)
            .Select(_ => new int[Enum.GetValues<BusinessId>().Length])
            .ToArray();

        for (int townIndex = 0; townIndex < townsCount; townIndex++)
        {
            IntPtr townAddress = (IntPtr)(townsBaseAddress + (long)townIndex * TOWN_SIZE);
            byte[] firstOfficeBytes = new byte[sizeof(ushort)];
            if (!_reader.ReadMemory(townAddress + TOWN_FIRST_OFFICE_OFFSET, firstOfficeBytes))
            {
                error = L.F($"Das erste Kontor von Stadtindex {townIndex} konnte nicht gelesen werden.");
                return null;
            }

            ushort officeIndex = BitConverter.ToUInt16(firstOfficeBytes, 0);
            var visitedOffices = new HashSet<ushort>();

            while (officeIndex != ushort.MaxValue)
            {
                if (officeIndex >= officesCount || !visitedOffices.Add(officeIndex))
                {
                    error = L.F($"Ungültiger Kontorindex oder Zyklus in Stadtindex {townIndex}.");
                    return null;
                }

                int officeOffset = officeIndex * OFFICE_SIZE;
                ushort merchantIndex = BitConverter.ToUInt16(
                    offices,
                    officeOffset + OFFICE_MERCHANT_INDEX_OFFSET);
                if (merchantIndex == playerMerchantIndex)
                {
                    ushort businessIndex = BitConverter.ToUInt16(
                        offices,
                        officeOffset + OFFICE_FIRST_BUSINESS_OFFSET);
                    if (businessIndex != ushort.MaxValue && !hasBusinessPool)
                    {
                        error = L.T("Der Betriebsspeicher ist im Spielspeicher nicht verfügbar.");
                        return null;
                    }

                    var visitedBusinesses = new HashSet<ushort>();

                    while (businessIndex != ushort.MaxValue)
                    {
                        if (businessIndex >= BUSINESS_POOL_CAPACITY
                            || !visitedBusinesses.Add(businessIndex))
                        {
                            error = L.F($"Ungültiger Betriebseintrag oder Zyklus in Stadtindex {townIndex}.");
                            return null;
                        }

                        IntPtr businessAddress = (IntPtr)(
                            (long)businessPoolAddress + businessIndex * BUSINESS_RECORD_SIZE);
                        byte[] businessRecord = new byte[BUSINESS_RECORD_SIZE];
                        if (!_reader.ReadMemory(businessAddress, businessRecord))
                        {
                            error = L.F($"Betriebseintrag {businessIndex} konnte nicht ausgelesen werden.");
                            return null;
                        }

                        byte businessType = businessRecord[0x06];
                        byte businessTownIndex = businessRecord[0x07];
                        if (businessType >= employeesByTown[townIndex].Length
                            || businessTownIndex != townIndex)
                        {
                            error = L.F($"Betriebseintrag {businessIndex} verweist auf einen ungültigen Typ oder eine andere Stadt.");
                            return null;
                        }

                        countsByTown[townIndex][businessType]++;
                        for (int season = 0; season < 3; season++)
                        {
                            ushort employees = BitConverter.ToUInt16(
                                businessRecord,
                                BUSINESS_EMPLOYEES_FIRST_SEASON_OFFSET + season * sizeof(ushort));
                            employeesByTown[townIndex][businessType][season] += employees;
                        }

                        employeesByTown[townIndex][businessType][TownSnapshot.CurrentEmployeesIndex] +=
                            BitConverter.ToUInt16(businessRecord, 0x04);

                        businessIndex = BitConverter.ToUInt16(businessRecord, 0x08);
                    }
                }

                officeIndex = BitConverter.ToUInt16(
                    offices,
                    officeOffset + OFFICE_NEXT_IN_TOWN_OFFSET);
            }
        }

        businessCountsByTown = countsByTown;
        return employeesByTown;
    }

    /// <summary>
    /// Zählt die vergebenen Kontore. GameWorld +0x08 enthält nur die Anzahl der Plätze;
    /// freie Plätze haben die Besitzer-ID 0xFFFF. Null bedeutet: nicht lesbar.
    /// </summary>
    public int? CountUsedOffices()
    {
        if (_gameWorldAddress == IntPtr.Zero || !_reader.IsAttached)
            return null;

        ushort slotCount = _reader.ReadUInt16(_gameWorldAddress + 0x08);
        uint officesBaseAddress = _reader.ReadUInt32(_gameWorldAddress + 0x74);
        if (slotCount == 0 || !IsValidGameAddress(officesBaseAddress))
            return null;

        byte[] offices = new byte[slotCount * OFFICE_SIZE];
        if (!_reader.ReadMemory((IntPtr)officesBaseAddress, offices))
            return null;

        return Enumerable.Range(0, slotCount).Count(slot =>
            BitConverter.ToUInt16(offices, slot * OFFICE_SIZE + OFFICE_MERCHANT_INDEX_OFFSET) != ushort.MaxValue);
    }

    private static bool IsValidGameAddress(uint address) =>
        address is >= 0x00400000 and < 0x80000000;

    /// <summary>
    /// Liest das Array der Stadt-IDs (GameWorld +0x18, 40 Bytes).
    /// </summary>
    public byte[] ReadTownIds()
    {
        if (_gameWorldAddress == IntPtr.Zero || !_reader.IsAttached)
            return Array.Empty<byte>();
        return _reader.ReadBytes(_gameWorldAddress + 0x18, 40);
    }

    private short[] ReadFacilityProductivities(IntPtr townAddress)
    {
        var productivities = new short[32];
        byte[] businessData = _reader.ReadBytes(
            townAddress + (int)TOWN_BUSINESSES_OFFSET,
            TOWN_FACILITY_COUNT * (int)BUSINESS_SIZE);

        for (int i = 0; i < TOWN_FACILITY_COUNT; i++)
        {
            byte type = businessData[i * (int)BUSINESS_SIZE + 0x06];
            short prod = BitConverter.ToInt16(businessData, i * (int)BUSINESS_SIZE + 0x08);
            if (type < productivities.Length)
            {
                productivities[type] = prod;
            }
        }

        return productivities;
    }

    public List<ShipInfo> ReadShips(byte[] townIds)
    {
        var list = new List<ShipInfo>();
        
        const int shipsTableHeaderSize = 0xF8;
        const int shipRecordSize = 0x180;
        const int shipNameOffset = 0x160;
        const int shipNameLength = 32;
        
        IntPtr shipsTableAddress = (IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.ShipsTableRva);
        byte[] shipsTableHeader = new byte[shipsTableHeaderSize];
        if (!_reader.ReadMemory(shipsTableAddress, shipsTableHeader))
        {
            return list;
        }

        uint shipsBaseAddress = BitConverter.ToUInt32(shipsTableHeader, 0x04);
        ushort shipsCount = BitConverter.ToUInt16(shipsTableHeader, 0xF4);
        
        if (shipsCount == 0 || !IsValidGameAddress(shipsBaseAddress))
        {
            return list;
        }

        byte[] shipData = new byte[checked(shipsCount * shipRecordSize)];
        if (!_reader.ReadMemory((IntPtr)shipsBaseAddress, shipData))
        {
            return list;
        }

        // Read merchant data to map ships to owners
        Dictionary<int, int> shipToMerchantMap = BuildShipToMerchantMap(shipsCount, shipData);
        Dictionary<int, string> merchantNames = BuildMerchantNameMap(shipToMerchantMap.Values.Distinct());

        uint personsAddress = BitConverter.ToUInt32(shipsTableHeader, 0x00);
        ushort personsCount = BitConverter.ToUInt16(shipsTableHeader, 0xF2);
        uint gameTime = ReadGameWorld(out _, out _, out uint rawTime, out _, out _, out _) ? rawTime : 0;
        List<string> maleNames = ReadNameList(Build.MaleNamesRva);
        List<string> femaleNames = ReadNameList(Build.FemaleNamesRva);
        List<string> familyNames = ReadNameList(Build.FamilyNamesRva);

        int? playerIndex = ReadPlayerMerchantIndex();

        for (int shipIndex = 0; shipIndex < shipsCount; shipIndex++)
        {
            int recordOffset = shipIndex * shipRecordSize;
            string shipName = Encoding.Latin1
                .GetString(shipData, recordOffset + shipNameOffset, shipNameLength)
                .Split('\0')[0]; // dahinter können Reste eines früheren Namens stehen
            
            if (string.IsNullOrEmpty(shipName))
                continue;

            byte destinationTownIndex = shipData[recordOffset + 0x38];
            byte lastTownIndex = shipData[recordOffset + 0x39];
            
            // Korrigierte Offsets aus Copilot-Skript (Skripte.md - ReadShipExport)
            // X und Y sind als i32 gespeichert, aber der tatsächliche Wert ist in den oberen 16 Bits (>> 16)
            int rawX = BitConverter.ToInt32(shipData, recordOffset + 0x1C);
            int rawY = BitConverter.ToInt32(shipData, recordOffset + 0x20);
            int x = rawX >> 16;
            int y = rawY >> 16;
            
            ushort convoyId = BitConverter.ToUInt16(shipData, recordOffset + 0x08);
            ushort statusRaw = BitConverter.ToUInt16(shipData, recordOffset + 0x134);
            
            string destinationTown = FormatTownName(destinationTownIndex, townIds);
            string lastTown = FormatTownName(lastTownIndex, townIds);
            
            // Händler-ID aus der Zuordnungskette (EXAKT wie Copilot-Skript: $owners[$idx]=$merchant)
            // Schiffe ohne Besitzer (z. B. Piraten) bleiben ohne Zuordnung.
            if (!shipToMerchantMap.TryGetValue(shipIndex, out int merchantId))
                merchantId = 0xFFFF;

            string? merchantName = null;
            if (merchantId != 0xFFFF && merchantNames.TryGetValue(merchantId, out var resolvedName))
                merchantName = resolvedName;
            
            // Ladung: Array von 24 x i32 Rohwerten bei +0x54
            string cargo = ReadShipCargoString(shipData, recordOffset + 0x54);
            int maxHealth = BitConverter.ToInt32(shipData, recordOffset + 0x14);
            int health = BitConverter.ToInt32(shipData, recordOffset + 0x18);
            int cargoValue = BitConverter.ToInt32(shipData, recordOffset + 0x114);
            // Selbst summiert: Das gespeicherte Feld (+0x118) ist bei Computerschiffen teils veraltet.
            long loaded = Enumerable.Range(0, 24).Sum(good => (long)BitConverter.ToInt32(shipData, recordOffset + 0x54 + good * 4));
            
            list.Add(new ShipInfo
            {
                Index = (ushort)shipIndex,
                Name = shipName,
                MerchantId = merchantId == 0xFFFF ? null : (ushort?)merchantId,
                MerchantName = merchantName,
                ConvoyId = convoyId == 0xFFFF ? null : convoyId,
                NextInConvoy = BitConverter.ToUInt16(shipData, recordOffset + 0x06),
                DestinationTown = destinationTown,
                LastTown = lastTown,
                X = x,
                Y = y,
                Cargo = cargo,
                StatusRaw = statusRaw,
                Weapons = ShipWeapons.Count(shipData.AsSpan(recordOffset + 0x13C, statusRaw == SHIP_STATUS_SUNK ? 0 : 24)),
                Cutlasses = statusRaw == SHIP_STATUS_SUNK ? null : BitConverter.ToInt32(shipData, recordOffset + 0x154),
                ArrivalTimeRaw = GetArrival(BitConverter.ToUInt32(shipData, recordOffset + 0x48), statusRaw),
                CurrentTimeRaw = gameTime,
                TypeRaw = shipData[recordOffset + 0x0E],
                Direction = shipData[recordOffset + 0x01] & 0x0F,
                IsAutoTrading = (shipData[recordOffset + 0x136] & 1) != 0,
                // Wie das Zeichnen der Seekarte im Spiel (0x44CD65).
                IsPirate = statusRaw == SHIP_STATUS_PIRATE || merchantId == 0xFFFF
                    || (shipData[recordOffset + 0x15C] != 0 && merchantId != playerIndex),
                UpgradeLevel = shipData[recordOffset + 0x0F] + 1,
                ConditionPercent = maxHealth > 0 ? (int)(health * 100L / maxHealth) : null,
                CapacityBarrels = BitConverter.ToInt32(shipData, recordOffset + 0x10) / RAW_PER_BARREL,
                LoadedBarrels = loaded / (double)RAW_PER_BARREL,
                CargoValue = statusRaw == SHIP_STATUS_SUNK || (cargoValue == 0 && loaded > 0) ? null : cargoValue,
                Sailors = statusRaw == SHIP_STATUS_SUNK
                    ? null
                    : BitConverter.ToUInt16(shipData, recordOffset + 0x40),
                Captain = statusRaw == SHIP_STATUS_SUNK
                    ? null
                    : ReadCaptain(BitConverter.ToUInt16(shipData, recordOffset + 0x42))
            });
        }

        return list;

        // Das Feld behält nach der Ankunft den alten Wert und gilt daher nur unterwegs.
        uint? GetArrival(uint arrival, ushort status) => status switch
        {
            SHIP_STATUS_AT_SEA when arrival + GameTime.UnitsPerDay > gameTime => arrival,
            SHIP_STATUS_LEAVING_PORT when arrival > gameTime => arrival,
            _ => null
        };

        CaptainInfo? ReadCaptain(ushort person)
        {
            var record = new byte[PERSON_SIZE];
            if (person >= personsCount || !IsValidGameAddress(personsAddress)
                || !_reader.ReadMemory((IntPtr)(personsAddress + (long)person * PERSON_SIZE), record))
                return null;

            string? firstName = GetPersonName(record[2], maleNames, femaleNames);
            string? familyName = familyNames.Count == 0
                ? null
                : familyNames[record[3] < familyNames.Count ? record[3] : 0];
            return new CaptainInfo(
                firstName is null || familyName is null ? null : $"{firstName} {familyName}",
                GameTime.GetAge(BitConverter.ToUInt32(record, 4), gameTime),
                record[9], record[10], record[11],
                BitConverter.ToUInt16(record, 12))
            {
                IsLeaving = record[0x0E] != 0,
                BirthTimeRaw = BitConverter.ToUInt32(record, 4)
            };
        }
    }

    private Dictionary<int, int> BuildShipToMerchantMap(int shipsCount, byte[] shipData)
    {
        var map = new Dictionary<int, int>();
        const int shipRecordSize = 0x180;
        const int merchantRecordSize = 0x650;
        const int officeRecordSize = 0x44C;
        
        IntPtr gw = _gameWorldAddress;
        uint merchantBase = _reader.ReadUInt32(gw + 0x78);
        ushort officesCount = _reader.ReadUInt16(gw + 0x08);
        uint officeBase = _reader.ReadUInt32(gw + 0x74);
        
        // Kontor-Daten lesen für die Händler-Besitzvalidierung
        byte[] officeBytes = Array.Empty<byte>();
        if (officesCount > 0 && IsValidGameAddress(officeBase))
        {
            officeBytes = new byte[officesCount * officeRecordSize];
            if (!_reader.ReadMemory((IntPtr)officeBase, officeBytes))
            {
                officeBytes = Array.Empty<byte>();
            }
        }

        // Bis zu 256 Händler-Slots prüfen (wie in Skripte.md / ReadShipExport)
        for (int merchant = 0; merchant < 256; merchant++)
        {
            IntPtr merchantAddr = (IntPtr)(merchantBase + (long)merchant * merchantRecordSize);
            byte[] m = new byte[4];
            if (!_reader.ReadMemory(merchantAddr + 0x0C, m))
                continue;
            
            ushort firstOffice = BitConverter.ToUInt16(m, 0);
            ushort firstShip = BitConverter.ToUInt16(m, 2);
            
            // Händler-Validierung (Verhindert Geister-Händler):
            // Ein Slot ist nur gültig, wenn sein erstes Kontor auch tatsächlich ihm gehört:
            // Office[firstOffice * 0x44C + 0x2C4] == merchant
            if (firstOffice >= officesCount || officeBytes.Length < (firstOffice + 1) * officeRecordSize)
                continue;
            
            ushort officeOwner = BitConverter.ToUInt16(officeBytes, firstOffice * officeRecordSize + 0x2C4);
            if (officeOwner != merchant)
                continue;

            if (firstShip == 0xFFFF || firstShip >= shipsCount)
                continue;
            
            // Schiffskette verfolgen
            int idx = firstShip;
            var seen = new HashSet<int>();
            var chain = new List<int>();
            bool chainValid = true;
            
            while (idx != 0xFFFF)
            {
                if (idx >= shipsCount || seen.Contains(idx))
                {
                    chainValid = false;
                    break;
                }
                
                seen.Add(idx);
                chain.Add(idx);
                
                // Nächstes Schiff in der Kette liegt bei Offset +0x04 (Skripte.md / ReadShipExport)
                idx = BitConverter.ToUInt16(shipData, idx * shipRecordSize + 0x04);
            }
            
            if (!chainValid)
                continue;

            foreach (int shipIdx in chain)
            {
                map[shipIdx] = merchant;
            }
        }

        return map;
    }

    /// <summary>
    /// Löst Händler-IDs in Namen auf. Die P3-Insights-Doku (merchant-Struct, 0x650 Bytes)
    /// nennt die Zeiger +0xE4 (Nachname) und +0xE8 (Vorname).
    /// </summary>
    private Dictionary<int, string> BuildMerchantNameMap(IEnumerable<int> merchantIds)
    {
        var names = new Dictionary<int, string>();
        IntPtr gw = _gameWorldAddress;
        if (gw == IntPtr.Zero || !_reader.IsAttached)
            return names;

        uint merchantBase = _reader.ReadUInt32(gw + 0x78);
        if (!IsValidGameAddress(merchantBase))
            return names;

        const int merchantRecordSize = 0x650;
        foreach (int merchant in merchantIds.Distinct().OrderBy(id => id))
        {
            string? resolved = ResolveMerchantName((IntPtr)(merchantBase + (long)merchant * merchantRecordSize));
            if (resolved is not null)
                names[merchant] = resolved;
        }

        return names;
    }

    private string? ResolveMerchantName(IntPtr merchantAddress)
    {
        byte[] pointers = new byte[8];
        if (!_reader.ReadMemory(merchantAddress + 0xE4, pointers))
            return null;

        uint familyNamePointer = BitConverter.ToUInt32(pointers, 0);
        uint firstNamePointer = BitConverter.ToUInt32(pointers, 4);

        // Die Felder sind char*-Zeiger; erst dereferenzieren, dann den nullterminierten String lesen.
        string? firstName = IsValidGameAddress(firstNamePointer)
            ? ReadGameString((IntPtr)firstNamePointer)
            : null;
        string? familyName = IsValidGameAddress(familyNamePointer)
            ? ReadGameString((IntPtr)familyNamePointer)
            : null;

        return (firstName, familyName) switch
        {
            (not null, not null) => $"{firstName} {familyName}",
            (not null, null) => firstName,
            (null, not null) => familyName,
            _ => null
        };
    }

    /// <summary>Liest eine Vornamenliste des Spiels (nullterminierte Texte bis zum ersten leeren).</summary>
    private List<string> ReadNameList(uint listRva)
    {
        var names = new List<string>();
        uint listAddress = _reader.ReadUInt32((IntPtr)(_reader.ModuleBaseAddress.ToInt64() + listRva));
        // Die Nachnamenliste ist mit rund 0x540 Bytes die längste.
        var list = new byte[0x600];
        if (!IsValidGameAddress(listAddress) || !_reader.ReadMemory((IntPtr)listAddress, list))
            return names;

        int start = 0;
        while (Array.IndexOf(list, (byte)0, start) is int end && end > start)
        {
            names.Add(Encoding.Latin1.GetString(list, start, end - start));
            start = end + 1;
        }

        return names;
    }

    /// <summary>
    /// Vorname einer Person: Bit 7 = weiblich, untere 7 Bit = Nummer in der Vornamenliste.
    /// Nummern hinter dem Listenende zeigt das Spiel als ersten Namen der Liste an.
    /// </summary>
    private static string? GetPersonName(byte rawName, List<string> maleNames, List<string> femaleNames)
    {
        List<string> names = (rawName & 0x80) != 0 ? femaleNames : maleNames;
        int index = rawName & 0x7F;
        return names.Count == 0 ? null : names[index < names.Count ? index : 0];
    }

    /// <summary>
    /// Kinder eines Händlers, ältestes zuerst. Merchant +0x34 zeigt auf das jüngste Kind in der
    /// Personentabelle, von dort sind die Geschwister verkettet. Null, wenn die Kette nicht passt.
    /// </summary>
    private List<ChildInfo>? ReadChildren(
        ushort firstPerson, byte count, List<string> maleNames, List<string> femaleNames)
    {
        var children = new List<ChildInfo>();
        uint persons = _reader.ReadUInt32(
            (IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.ShipsTableRva));
        ushort person = firstPerson;
        for (int i = 0; i < count; i++)
        {
            var record = new byte[PERSON_SIZE];
            if (person == ushort.MaxValue || !IsValidGameAddress(persons)
                || !_reader.ReadMemory((IntPtr)(persons + (long)person * PERSON_SIZE), record))
                return null;

            children.Add(new ChildInfo(
                GetPersonName(record[2], maleNames, femaleNames),
                (record[2] & 0x80) != 0,
                BitConverter.ToUInt32(record, 4)));
            person = BitConverter.ToUInt16(record, 0);
        }

        children.Reverse();
        return children;
    }

    private string? ReadGameString(IntPtr address, int maxLength = 64)
    {
        byte[] bytes = new byte[maxLength];
        if (!_reader.ReadMemory(address, bytes))
            return null;

        int end = Array.IndexOf(bytes, (byte)0);
        int length = end < 0 ? maxLength : end;
        if (length == 0 || bytes.Take(length).Any(b => b < 0x20))
            return null;

        string value = Encoding.Latin1.GetString(bytes, 0, length).Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    /// <summary>
    /// Listet alle validierten Händler mit Name, Heimatstadt und Vermögen (Diagnoseprobe --merchant-list).
    /// </summary>
    public List<MerchantInfo> ReadMerchantList(byte[] townIds)
    {
        var list = new List<MerchantInfo>();
        IntPtr gw = _gameWorldAddress;
        if (gw == IntPtr.Zero || !_reader.IsAttached)
            return list;

        uint merchantBase = _reader.ReadUInt32(gw + 0x78);
        uint officeBase = _reader.ReadUInt32(gw + 0x74);
        ushort officesCount = _reader.ReadUInt16(gw + 0x08);
        if (!IsValidGameAddress(merchantBase))
            return list;

        byte[] officeBytes = Array.Empty<byte>();
        if (officesCount > 0 && IsValidGameAddress(officeBase))
        {
            officeBytes = new byte[checked(officesCount * OFFICE_SIZE)];
            if (!_reader.ReadMemory((IntPtr)officeBase, officeBytes))
                officeBytes = Array.Empty<byte>();
        }

        ReadMerchantOfficesAndBusinesses(
            townIds,
            officesCount,
            officeBytes,
            out Dictionary<int, List<string>> officeTownsByMerchant,
            out Dictionary<int, List<MerchantBusinessEntry>> businessesByMerchant,
            out Dictionary<int, string> businessErrorsByMerchant);

        int? playerMerchantIndex = ReadPlayerMerchantIndex();
        List<string> maleNames = ReadNameList(Build.MaleNamesRva);
        List<string> femaleNames = ReadNameList(Build.FemaleNamesRva);
        const int merchantRecordSize = 0x650;
        for (int merchant = 0; merchant < 256; merchant++)
        {
            IntPtr merchantAddr = (IntPtr)(merchantBase + (long)merchant * merchantRecordSize);
            byte[] header = new byte[0x11C];
            if (!_reader.ReadMemory(merchantAddr, header))
                continue;

            ushort firstOffice = BitConverter.ToUInt16(header, 0x0C);
            if (firstOffice >= officesCount || officeBytes.Length < (firstOffice + 1) * OFFICE_SIZE
                || BitConverter.ToUInt16(officeBytes, firstOffice * OFFICE_SIZE + OFFICE_MERCHANT_INDEX_OFFSET) != merchant)
            {
                continue;
            }

            string? name = ResolveMerchantName(merchantAddr);
            if (string.IsNullOrEmpty(name))
                continue;

            list.Add(new MerchantInfo
            {
                Index = (ushort)merchant,
                Name = name,
                HometownIndex = header[0x19],
                Hometown = FormatTownName(header[0x19], townIds),
                Money = BitConverter.ToInt32(header, 0x00),
                BirthTimeRaw = BitConverter.ToUInt32(header, 0x10),
                SpouseBirthTimeRaw = BitConverter.ToUInt32(header, 0x28) is uint spouseBirth and not uint.MaxValue
                    ? spouseBirth
                    : null,
                SpouseName = BitConverter.ToUInt32(header, 0x28) == uint.MaxValue
                    ? null
                    : GetPersonName(header[0x30], maleNames, femaleNames),
                WeddingTimeRaw = BitConverter.ToUInt32(header, 0x2C) is uint wedding and not uint.MaxValue
                    ? wedding
                    : null,
                SpouseHometown = FormatTownName(header[0x31], townIds),
                ChildrenCount = header[0x36],
                Children = ReadChildren(BitConverter.ToUInt16(header, 0x34), header[0x36], maleNames, femaleNames),
                IsPlayer = merchant == playerMerchantIndex,
                HasVisibleOffices = header[0x118] != 0,
                OfficeTowns = officeTownsByMerchant.TryGetValue(merchant, out List<string>? officeTowns)
                    ? officeTowns
                    : new List<string>(),
                Businesses = businessesByMerchant.TryGetValue(merchant, out List<MerchantBusinessEntry>? businesses)
                    ? businesses
                    : new List<MerchantBusinessEntry>(),
                BusinessDataError = businessErrorsByMerchant.TryGetValue(merchant, out string? error)
                    ? error
                    : null
            });
        }

        return list;
    }

    private void ReadMerchantOfficesAndBusinesses(
        byte[] townIds,
        ushort officesCount,
        byte[] officeBytes,
        out Dictionary<int, List<string>> officeTownsByMerchant,
        out Dictionary<int, List<MerchantBusinessEntry>> businessesByMerchant,
        out Dictionary<int, string> businessErrorsByMerchant)
    {
        officeTownsByMerchant = new Dictionary<int, List<string>>();
        businessesByMerchant = new Dictionary<int, List<MerchantBusinessEntry>>();
        businessErrorsByMerchant = new Dictionary<int, string>();

        if (officesCount == 0 || officeBytes.Length < officesCount * OFFICE_SIZE)
            return;

        if (!ReadGameWorld(out _, out _, out _, out ushort townsCount, out uint townsBaseAddress, out _))
            return;

        byte[] businessPoolPointerBytes = new byte[sizeof(uint)];
        bool hasBusinessPool = _reader.ReadMemory(_gameWorldAddress + 0x70, businessPoolPointerBytes);
        uint businessPoolAddress = hasBusinessPool ? BitConverter.ToUInt32(businessPoolPointerBytes, 0) : 0;
        hasBusinessPool = hasBusinessPool && IsValidGameAddress(businessPoolAddress);

        var officeSets = new Dictionary<int, SortedSet<string>>();
        var businessEmployees = new Dictionary<int, Dictionary<(BusinessId Type, byte TownIndex), int>>();
        int validBusinessTypeCount = Enum.GetValues<BusinessId>().Length;

        for (int townIndex = 0; townIndex < townsCount; townIndex++)
        {
            IntPtr townAddress = (IntPtr)(townsBaseAddress + (long)townIndex * TOWN_SIZE);
            byte[] firstOfficeBytes = new byte[sizeof(ushort)];
            if (!_reader.ReadMemory(townAddress + TOWN_FIRST_OFFICE_OFFSET, firstOfficeBytes))
                continue;

            string townName = FormatTownName((byte)townIndex, townIds);
            ushort officeIndex = BitConverter.ToUInt16(firstOfficeBytes, 0);
            var visitedOffices = new HashSet<ushort>();

            while (officeIndex != ushort.MaxValue)
            {
                if (officeIndex >= officesCount || !visitedOffices.Add(officeIndex))
                    break;

                int officeOffset = officeIndex * OFFICE_SIZE;
                ushort merchantIndex = BitConverter.ToUInt16(
                    officeBytes,
                    officeOffset + OFFICE_MERCHANT_INDEX_OFFSET);

                if (!officeSets.TryGetValue(merchantIndex, out SortedSet<string>? merchantOffices))
                {
                    merchantOffices = new SortedSet<string>(StringComparer.CurrentCulture);
                    officeSets[merchantIndex] = merchantOffices;
                }
                merchantOffices.Add(townName);

                ushort businessIndex = BitConverter.ToUInt16(
                    officeBytes,
                    officeOffset + OFFICE_FIRST_BUSINESS_OFFSET);
                if (!hasBusinessPool && businessIndex != ushort.MaxValue)
                {
                    businessErrorsByMerchant.TryAdd(merchantIndex, L.T("Betriebsspeicher nicht verfügbar."));
                }
                else
                {
                    var visitedBusinesses = new HashSet<ushort>();

                    while (businessIndex != ushort.MaxValue)
                    {
                        if (businessIndex >= BUSINESS_POOL_CAPACITY || !visitedBusinesses.Add(businessIndex))
                        {
                            businessErrorsByMerchant.TryAdd(merchantIndex, L.F($"Ungültiger Betriebseintrag in {townName}."));
                            break;
                        }

                        IntPtr businessAddress = (IntPtr)(
                            (long)businessPoolAddress + businessIndex * BUSINESS_RECORD_SIZE);
                        byte[] businessRecord = new byte[BUSINESS_RECORD_SIZE];
                        if (!_reader.ReadMemory(businessAddress, businessRecord))
                        {
                            businessErrorsByMerchant.TryAdd(merchantIndex, L.F($"Betriebseintrag in {townName} nicht lesbar."));
                            break;
                        }

                        byte businessType = businessRecord[0x06];
                        byte businessTownIndex = businessRecord[0x07];
                        if (businessType >= validBusinessTypeCount || businessTownIndex != townIndex)
                        {
                            businessErrorsByMerchant.TryAdd(merchantIndex, L.F($"Ungültige Betriebsdaten in {townName}."));
                            break;
                        }

                        if (!businessEmployees.TryGetValue(merchantIndex, out var merchantBusinessMap))
                        {
                            merchantBusinessMap = new Dictionary<(BusinessId, byte), int>();
                            businessEmployees[merchantIndex] = merchantBusinessMap;
                        }

                        var key = ((BusinessId)businessType, businessTownIndex);
                        ushort employees = BitConverter.ToUInt16(
                            businessRecord,
                            BUSINESS_EMPLOYEES_FIRST_SEASON_OFFSET + sizeof(ushort));
                        merchantBusinessMap[key] = merchantBusinessMap.GetValueOrDefault(key) + employees;
                        businessIndex = BitConverter.ToUInt16(businessRecord, 0x08);
                    }
                }

                officeIndex = BitConverter.ToUInt16(
                    officeBytes,
                    officeOffset + OFFICE_NEXT_IN_TOWN_OFFSET);
            }
        }

        foreach ((int merchantId, SortedSet<string> towns) in officeSets)
            officeTownsByMerchant[merchantId] = towns.ToList();

        foreach ((int merchantId, var map) in businessEmployees)
        {
            businessesByMerchant[merchantId] = map
                .Where(kvp => kvp.Value > 0)
                .Select(kvp =>
                {
                    double employeesPerBusiness = kvp.Key.Type is BusinessId.Brickworks or BusinessId.Pitchmaker
                        ? 15.0
                        : 30.0;
                    return new MerchantBusinessEntry(
                        kvp.Key.Type,
                        kvp.Key.TownIndex,
                        FormatTownName(kvp.Key.TownIndex, townIds),
                        kvp.Value / employeesPerBusiness);
                })
                .OrderBy(entry => entry.TownName, StringComparer.CurrentCulture)
                .ThenBy(entry => entry.BusinessType)
                .ToList();
        }
    }

    /// <summary>
    /// Spieler-Händlerindex aus dem Operations-Block (+0x924), gemäß PROJECT_NOTES.md.
    /// </summary>
    private int? ReadPlayerMerchantIndex()
    {
        IntPtr operationsBase = (IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.OperationsRva);
        byte[] value = new byte[4];
        return _reader.ReadMemory(operationsBase + 0x924, value)
            ? BitConverter.ToInt32(value, 0)
            : null;
    }

    private string ReadShipCargoString(byte[] shipData, int cargoOffset)
    {
        const int cargoLength = 24; // 24 Waren
        var cargoParts = new List<string>();
        
        for (int w = 0; w < cargoLength; w++)
        {
            int rawValue = BitConverter.ToInt32(shipData, cargoOffset + w * 4);
            if (rawValue != 0)
            {
                GoodId goodId = (GoodId)w;
                var goodInfo = GameDefinitions.Goods[w];
                double quantity = (double)rawValue / goodInfo.ScalingFactor;
                string amount = quantity.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
                cargoParts.Add($"{goodInfo.NameDe}={amount}");
            }
        }
        
        return string.Join(", ", cargoParts);
    }

    private static string FormatTownName(byte townIndex, byte[] townIds)
    {
        if (townIndex == 0xFF)
            return L.T("Keiner");
        
        // Wenn townIds leer ist, interpretieren wir townIndex direkt als TownId
        if (townIds.Length == 0)
        {
            TownId townId = (TownId)townIndex;
            return GameDefinitions.TownNamesDe.TryGetValue(townId, out var townName)
                ? townName
                : L.F($"Unbekannt (ID: {townIndex})");
        }
        
        // townIndex ist ein Index in das Stadt-ID-Array aus GameWorld
        if (townIndex >= townIds.Length)
            return L.F($"Unbekannt ({townIndex})");
        
        TownId townId2 = (TownId)townIds[townIndex];
        return GameDefinitions.TownNamesDe.TryGetValue(townId2, out var townName2) 
            ? townName2 
            : L.F($"Unbekannt (ID: {(int)townId2})");
    }
}
