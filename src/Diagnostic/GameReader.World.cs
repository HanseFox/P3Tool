using System.Globalization;
using System.Text;

namespace Diagnostic;

/// <summary>Liest Politik, Termine, Stadtdetails, Ansehen, Kneipen, Konvois und Autorouten.</summary>
public partial class GameReader
{
    private const int MERCHANT_SIZE = 0x650;
    private const int SHIP_SIZE = 0x180;
    private const int TASK_SIZE = 0x18;
    private const int ROUTE_STOP_SIZE = 220;
    private const int BUILDING_SIZE = 8;
    private const int ROUTE_MAX_AMOUNT = 1_000_000_000;
    private const ushort NO_INDEX = 0xFFFF;

    private const int NOTICE_SIZE = 12;
    private const int NOTICE_COUNT = 7;
    private const int PRINCE_SIZE = 0x1024;
    private const ushort TASK_SPICES = 0x00;
    private const ushort TASK_LOAN = 0x01;
    private const ushort TASK_MAYOR_ELECTION = 0x02;
    private const ushort TASK_COMPUTER_MERCHANT = 0x04;
    private const ushort TASK_INVESTIGATION = 0x05;
    private const ushort TASK_CELEBRATION = 0x07;
    private const ushort TASK_EXPEDITION = 0x12;
    private const ushort TASK_WEDDING = 0x15;
    private const ushort TASK_MARRIAGE_BROKER = 0x16;
    private const ushort TASK_MARRIAGE_OFFER = 0x17;
    private const ushort TASK_MISSION = 0x1B;
    private const ushort TASK_ALDERMAN_ELECTION = 0x20;
    private const ushort TASK_HANSE_COUNCIL = 0x21;
    private const ushort TASK_COUNCIL = 0x2E;
    private const ushort TASK_CONTRACT = 0x32;
    private const ushort TASK_UNFREEZE = 0x35;

    private sealed record TaskEntry(ushort Index, uint Time, ushort Kind, byte[] Data);

    /// <summary>Gemeinsam benötigte Tabellen einer Lesung.</summary>
    private sealed class WorldTables
    {
        public byte[] TownIds = Array.Empty<byte>();
        public byte[] Towns = Array.Empty<byte>();
        public byte[] Offices = Array.Empty<byte>();
        public byte[] Merchants = Array.Empty<byte>();
        public byte[] Ships = Array.Empty<byte>();
        public byte[] Persons = Array.Empty<byte>();
        public int TownsCount, OfficesCount, MerchantsCount, ShipsCount, PersonsCount;
        public uint Time;
        public int? Player;
        public List<string> MaleNames = new(), FemaleNames = new(), FamilyNames = new();
        public Dictionary<int, string> MerchantNames = new();
        public Dictionary<ushort, TaskEntry>? Tasks;

        public ReadOnlySpan<byte> Town(int index) => Towns.AsSpan(index * (int)TOWN_SIZE, (int)TOWN_SIZE);
        public ReadOnlySpan<byte> Ship(int index) => Ships.AsSpan(index * SHIP_SIZE, SHIP_SIZE);
        public ReadOnlySpan<byte> Office(int index) => Offices.AsSpan(index * OFFICE_SIZE, OFFICE_SIZE);
        public ReadOnlySpan<byte> Person(int index) => Persons.AsSpan(index * PERSON_SIZE, PERSON_SIZE);
    }

    /// <summary>Liest alle Zusatzdaten; null, wenn keine Spielwelt lesbar ist.</summary>
    public WorldInfo? ReadWorld(byte[] townIds)
    {
        if (LoadWorldTables(townIds) is not WorldTables tables)
            return null;

        byte aldermanId = _reader.ReadByte(_gameWorldAddress + 0x8D);
        byte aldermanTown = _reader.ReadByte(_gameWorldAddress + 0x8E);
        bool hasAlderman = aldermanTown < tables.TownsCount;
        byte churchCostStep = _reader.ReadByte(_gameWorldAddress + 0x8C);
        byte[]? businesses = ReadBusinessPool();
        uint[]? celebrationLeadTimes = ReadCelebrationLeadTimes(tables.TownsCount);
        BathHouseInfo[]? bathHouses = ReadBathHouses(tables.TownsCount);

        return new WorldInfo
        {
            CurrentTimeRaw = tables.Time,
            PlayerIndex = tables.Player,
            AldermanName = hasAlderman ? GetOfficeHolderName(tables, aldermanId, aldermanTown) : null,
            AldermanIsPlayer = hasAlderman && aldermanId == tables.Player,
            AldermanTown = hasAlderman ? FormatTownName(aldermanTown, townIds) : null,
            AldermanElectionRaw = tables.Tasks?.Values
                .Where(task => task.Kind == TASK_ALDERMAN_ELECTION)
                .Select(task => (uint?)task.Time)
                .FirstOrDefault(),
            AldermanElection = hasAlderman ? ReadAldermanElection(tables, aldermanId, aldermanTown) : null,
            Events = tables.Tasks is null ? null : ReadEvents(tables),
            Charges = ReadCharges(tables),
            Marriage = ReadMarriage(tables),
            Contracts = tables.Tasks is null ? null : ReadContracts(tables),
            Notices = ReadNotices(tables),
            Towns = Enumerable.Range(0, tables.TownsCount).Select(town => ReadTownDetails(
                tables, town, churchCostStep, businesses, celebrationLeadTimes?[town])).Select((details, town) =>
                details with { BathHouse = details.GetBuildingCount(BuildingType.PublicBath) > 0 ? bathHouses?[town] : null }).ToList(),
            Standings = ReadStandings(tables),
            Routes = ReadRoutes(tables),
            RouteResults = ReadRouteResults(tables),
            Convoys = ReadConvoys(tables),
            PlayerOffices = ReadPlayerOffices(tables),
            Difficulty = ReadDifficulty(),
            Loans = tables.Tasks is null ? null : ReadLoans(tables),
            OpenLoanOffer = ReadOpenLoanOffer(tables),
            Shares = tables.Tasks is null ? null : ReadShares(tables),
            PlayerCredit = ReadPlayerCredit(tables),
            SightedShips = ReadSightedShips(tables),
            SpiceDelivery = tables.Tasks?.Values.Where(task => task.Kind == TASK_SPICES && task.Data[8] < tables.TownsCount)
                .Select(task => new SpiceDelivery(task.Time, task.Data[8], BitConverter.ToInt32(task.Data, 4))).FirstOrDefault(),
            SeaDistances = ReadSeaDistances(tables.TownsCount)
        };
    }

    private WorldTables? LoadWorldTables(byte[] townIds)
    {
        if (!ReadGameWorld(out _, out _, out uint time, out ushort townsCount, out uint townsAddress, out ushort officesCount))
            return null;

        IntPtr shipsTable = (IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.ShipsTableRva);
        var tables = new WorldTables
        {
            TownIds = townIds,
            TownsCount = townsCount,
            OfficesCount = officesCount,
            MerchantsCount = Math.Min(_reader.ReadUInt16(_gameWorldAddress + 0x0A), (ushort)0xFF),
            ShipsCount = _reader.ReadUInt16(shipsTable + 0xF4),
            PersonsCount = _reader.ReadUInt16(shipsTable + 0xF2),
            Time = time,
            Player = ReadPlayerMerchantIndex(),
            MaleNames = ReadNameList(Build.MaleNamesRva),
            FemaleNames = ReadNameList(Build.FemaleNamesRva),
            FamilyNames = ReadNameList(Build.FamilyNamesRva)
        };

        if (ReadTable(townsAddress, townsCount, (int)TOWN_SIZE) is not byte[] towns)
            return null;

        tables.Towns = towns;
        // Fehlt eine der übrigen Tabellen, entfallen nur die Angaben daraus.
        Load(ref tables.OfficesCount, ref tables.Offices, _reader.ReadUInt32(_gameWorldAddress + 0x74), OFFICE_SIZE);
        Load(ref tables.MerchantsCount, ref tables.Merchants, _reader.ReadUInt32(_gameWorldAddress + 0x78), MERCHANT_SIZE);
        Load(ref tables.PersonsCount, ref tables.Persons, _reader.ReadUInt32(shipsTable), PERSON_SIZE);
        Load(ref tables.ShipsCount, ref tables.Ships, _reader.ReadUInt32(shipsTable + 0x04), SHIP_SIZE);
        tables.MerchantNames = BuildMerchantNameMap(Enumerable.Range(0, tables.MerchantsCount));
        tables.Tasks = ReadTasks();
        return tables;

        void Load(ref int count, ref byte[] target, uint address, int size)
        {
            if (ReadTable(address, count, size) is byte[] data)
                target = data;
            else
                count = 0;
        }
    }

    private byte[]? ReadTable(uint address, int count, int size)
    {
        if (count <= 0 || !IsValidGameAddress(address))
            return null;

        var data = new byte[checked(count * size)];
        return _reader.ReadMemory((IntPtr)address, data) ? data : null;
    }

    /// <summary>Verkettete Terminliste des Spiels, nach Fälligkeit sortiert.</summary>
    private Dictionary<ushort, TaskEntry>? ReadTasks()
    {
        IntPtr header = (IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.TaskListRva);
        ushort size = _reader.ReadUInt16(header + 0x0C);
        if (ReadTable(_reader.ReadUInt32(header), size, TASK_SIZE) is not byte[] data)
            return null;

        var tasks = new Dictionary<ushort, TaskEntry>();
        ushort index = _reader.ReadUInt16(header + 0x08);
        while (index < size && !tasks.ContainsKey(index))
        {
            int offset = index * TASK_SIZE;
            tasks.Add(index, new TaskEntry(
                index,
                BitConverter.ToUInt32(data, offset),
                BitConverter.ToUInt16(data, offset + 6),
                data.AsSpan(offset + 8, 16).ToArray()));
            index = BitConverter.ToUInt16(data, offset + 4);
        }

        return tasks;
    }

    private MarriageInfo? ReadMarriage(WorldTables tables)
    {
        if (tables.Tasks is null || tables.Player is not int player || player >= tables.MerchantsCount)
            return null;

        int offset = player * MERCHANT_SIZE;
        byte[] merchants = tables.Merchants;
        bool seeksWoman = merchants[offset + 0x1A] != 0;
        bool isMarried = merchants[offset + 0x31] < tables.TownsCount;
        return new MarriageInfo(
            seeksWoman,
            isMarried && merchants[offset + 0x27] < 2 * MarriageCandidates.Count ? merchants[offset + 0x27] : null,
            isMarried ? merchants[offset + 0x32] : 0,
            isMarried ? null : ReadMarriageProposal(tables, player, seeksWoman),
            tables.Tasks.Values.Where(task => task.Kind == TASK_MARRIAGE_BROKER).Select(task => (uint?)task.Time).FirstOrDefault(),
            GetTotalReputation(tables, offset),
            GetDowryPoints(tables, BitConverter.ToUInt16(merchants, offset + 0x0E)));
    }

    /// <summary>Angesetzte Hochzeit, sonst ausgewählter Partner, sonst der neueste unbeantwortete Brief des Vermittlers.</summary>
    private MarriageProposal? ReadMarriageProposal(WorldTables tables, int player, bool seeksWoman)
    {
        if (tables.Tasks!.Values.FirstOrDefault(task => task.Kind == TASK_WEDDING && task.Data[0x0D] == player) is TaskEntry wedding)
            return new MarriageProposal(MarriageStage.Engaged, wedding.Time, 0, wedding.Data[7], wedding.Data[0x0B],
                GetFullName(tables, wedding.Data[8], wedding.Data[9]), GetTown(wedding.Data[0x0A]));

        if (tables.Tasks.Values.FirstOrDefault(task => task.Kind == TASK_MARRIAGE_OFFER && task.Data[0x0B] == player) is TaskEntry offer)
        {
            (int portrait, int bonus) = MarriageCandidates.Draw(BitConverter.ToUInt16(offer.Data, 4), seeksWoman);
            int firstNames = seeksWoman ? tables.FemaleNames.Count : tables.MaleNames.Count;
            string? name = firstNames == 0 || tables.FamilyNames.Count == 0 ? null : GetFullName(tables,
                (byte)(BitConverter.ToUInt16(offer.Data, 6) % firstNames | (seeksWoman ? 0x80 : 0)),
                (byte)(BitConverter.ToUInt16(offer.Data, 8) % tables.FamilyNames.Count));
            return new MarriageProposal(MarriageStage.BrideOnTheWay, offer.Time, 0, portrait, bonus, name, GetTown(offer.Data[0x0A]));
        }

        IntPtr header = (IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.LetterListRva);
        ushort count = _reader.ReadUInt16(header + 6);
        if (ReadTable(_reader.ReadUInt32(header), count, LETTER_SIZE) is not byte[] letters)
            return null;

        ushort first = BitConverter.ToUInt16(tables.Merchants, player * MERCHANT_SIZE + 0x0A);
        foreach (int index in FollowIndexChain(first, count, index => BitConverter.ToUInt16(letters, index * LETTER_SIZE + 6)))
        {
            ReadOnlySpan<byte> letter = letters.AsSpan(index * LETTER_SIZE, LETTER_SIZE);
            // Nach der Antwort setzt das Spiel die Frist auf 0.
            if (letter[4] == LetterCategories.MarriageBroker)
            {
                ushort day = BitConverter.ToUInt16(letter[0x0E..]);
                uint deadline = GameTime.FromDate(BitConverter.ToUInt16(letter[2..]), 1, 1) + day * GameTime.UnitsPerDay;
                return day == 0 || deadline + GameTime.UnitsPerDay <= tables.Time ? null
                    : new MarriageProposal(MarriageStage.BrokerLetter, deadline, BitConverter.ToUInt16(letter[0x0C..]));
            }

            if (letter[4] == LetterCategories.MarriageOffer)
            {
                uint deadline = LetterCategories.GetTime(letter) + letter[0x0F] * GameTime.UnitsPerDay;
                return letter[0x0F] == 0 || deadline + GameTime.UnitsPerDay <= tables.Time ? null
                    : new MarriageProposal(MarriageStage.Proposal, deadline, 0, letter[0x0E], letter[0x0A],
                        GetFullName(tables, letter[0x0C], letter[0x0D]), GetTown(letter[0x0B]));
            }
        }

        return null;

        string GetTown(byte town) => FormatTownName((byte)(town % tables.TownsCount), tables.TownIds);
    }

    /// <summary>Ansehen in der ganzen Hanse, wie es der Heiratsvermittler zusammenzählt (Spielcode 0x004F73D0).</summary>
    private static double GetTotalReputation(WorldTables tables, int offset)
    {
        float sum = 2 * (Value(0x2FC) - Value(0x11C) - Value(0x120) - Value(0x124));
        for (int town = 0; town < tables.TownsCount; town++)
        {
            sum += Value(0x124 + 12 * town);
            if ((tables.Town(town)[0x2C8] & 0xC0) != 0)
                sum += Value(0x11C + 12 * town) + Value(0x120 + 12 * town);
        }

        return sum;
        float Value(int field) => BitConverter.ToSingle(tables.Merchants, offset + field);
    }

    private static int GetDowryPoints(WorldTables tables, ushort firstShip) =>
        FollowIndexChain(firstShip, tables.ShipsCount, index => BitConverter.ToUInt16(tables.Ship(index)[4..]))
            .Sum(index => BitConverter.ToInt32(tables.Ship(index)[0x10..]) / 40_000);

    private BathHouseInfo[]? ReadBathHouses(int townsCount)
    {
        uint window = _reader.ReadUInt32((IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.BathHouseRva));
        return ReadTable(window, 1, BathHouseInfo.WindowSize) is byte[] data ? BathHouseInfo.Read(data, townsCount) : null;
    }

    private static IReadOnlyList<Charge> ReadCharges(WorldTables tables) => tables.Tasks is null || tables.Player is not int player
        ? Array.Empty<Charge>()
        : tables.Tasks.Values
            .Where(task => task.Kind == TASK_INVESTIGATION && task.Time >= tables.Time && task.Data[0] == player && task.Data[3] < tables.TownsCount)
            .OrderBy(task => task.Time)
            .Select(task => CreateCharge(tables, task))
            .ToList();

    // Das Spiel fragt die vier Ratsherren am Ort des Gerichts und die vier in der Stadt der Tat.
    private static Charge CreateCharge(WorldTables tables, TaskEntry task)
    {
        byte accused = task.Data[0], court = task.Data[3];
        int bribed = CountBribes(court) + (task.Data[1] == court ? 0 : CountBribes(task.Data[1]));
        return new Charge(task.Time, task.Data[8], court, court < tables.TownsCount ? FormatTownName(court, tables.TownIds) : string.Empty, bribed, task.Data[9] != 0)
        {
            CrimeTown = task.Data[1] < tables.TownsCount ? task.Data[1] : null
        };

        int CountBribes(byte town) => town < tables.TownsCount ? tables.Town(town).Slice(0x6DC, 4).ToArray().Count(merchant => merchant == accused) : 0;
    }

    private List<WorldEvent> ReadEvents(WorldTables tables)
    {
        var events = new List<WorldEvent>();
        foreach (TaskEntry task in tables.Tasks!.Values.Where(task => task.Time >= tables.Time))
        {
            byte[] data = task.Data;
            switch (task.Kind)
            {
                case TASK_LOAN when IsOpenLoan(tables, task) && (data[8] == tables.Player || data[9] == tables.Player):
                    bool? willDefault = data[9] < tables.MerchantsCount ? null : WillDefault(data);
                    events.Add(new WorldEvent(
                        task.Time, L.T("Kreditrückzahlung"), FormatTownName(data[12], tables.TownIds),
                        L.F($"{BitConverter.ToInt32(data, 0):N0} Goldstücke an {GetLender(tables, data)}, von {GetBorrower(tables, data)}")
                            + (willDefault switch
                            {
                                true when data[0xA] == 0 => L.T(" · nicht zurückgezahlt, Pfändung nur bis zu diesem Termin"),
                                true => L.T(" · fällt sicher aus (Ausfallquote 100%)"),
                                false => L.T(" · Ausfallquote 0%"),
                                null => string.Empty
                            }),
                        true, willDefault == true));
                    break;
                case TASK_SPICES when BitConverter.ToInt32(data, 4) > 0:
                    Add(L.T("Gewürzlieferung"), data[8], null, L.F($"{BitConverter.ToInt32(data, 4) / 200:N0} Fass Gewürze"));
                    break;
                case TASK_MAYOR_ELECTION:
                    Add(L.T("Bürgermeisterwahl"), data[6], null);
                    break;
                case TASK_INVESTIGATION:
                    Add(L.T("Ermittlung"), data[1], data[0], tables.Player == data[0] ? CreateCharge(tables, task).Name : string.Empty);
                    break;
                case TASK_CELEBRATION:
                    Add(L.T("Fest"), BitConverter.ToInt32(data, 4), BitConverter.ToInt32(data, 0));
                    break;
                case TASK_EXPEDITION when GetExpeditionReturn(tables, BitConverter.ToUInt16(data, 0)) is not null:
                    ushort convoy = BitConverter.ToUInt16(data, 0);
                    List<int> ships = Enumerable.Range(0, tables.ShipsCount)
                        .Where(ship => IsShipInUse(tables.Ship(ship)) && BitConverter.ToUInt16(tables.Ship(ship)[8..]) == convoy)
                        .ToList();
                    if (ships.Count > 0)
                        Add(L.T("Rückkehr von Expedition"), NO_INDEX, tables.Ship(ships[0])[0], string.Join(", ", ships.Select(ship => GetShipName(tables, ship))));
                    break;
                case TASK_WEDDING:
                    Add(L.T("Hochzeit"), NO_INDEX, data[13]);
                    break;
                case TASK_ALDERMAN_ELECTION:
                    Add(L.T("Eldermannwahl"), NO_INDEX, null);
                    break;
                case TASK_HANSE_COUNCIL:
                    Add(L.T("Sitzung des Hanserats"), NO_INDEX, null);
                    break;
                case TASK_COUNCIL:
                    Add(L.T("Sitzung des Stadtrats"), data[4], null, data[5] < CouncilPetitionNames.Length ? L.F($"Antrag: {CouncilPetitionNames[data[5]]}") : string.Empty);
                    break;
                case TASK_UNFREEZE:
                    Add(L.T("Hafen wieder eisfrei"), BitConverter.ToInt32(data, 0), null);
                    break;
            }

            void Add(string kind, int town, int? merchant, string detail = "")
            {
                string who = merchant is int id ? tables.MerchantNames.GetValueOrDefault(id, L.T("Unbekannt")) : string.Empty;
                events.Add(new WorldEvent(
                    task.Time,
                    kind,
                    town >= 0 && town < tables.TownsCount ? FormatTownName((byte)town, tables.TownIds) : string.Empty,
                    string.Join(" · ", new[] { who, detail }.Where(text => text.Length > 0)),
                    merchant is not null && merchant == tables.Player));
            }
        }

        return events.OrderBy(entry => entry.TimeRaw).ToList();
    }

    private List<HanseaticContract> ReadContracts(WorldTables tables) => tables.Tasks!.Values
        // Ab Art 5 ist der Auftrag hinfällig; das Spiel zeigt ihn dann selbst nicht mehr an.
        .Where(task => task.Kind == TASK_CONTRACT && task.Data[4] <= ContractRules.SupplyTown)
        .Select(task =>
        {
            byte[] data = task.Data;
            string Town(byte index) => FormatTownName(index, tables.TownIds);
            byte RegionTown(byte index) => index < tables.TownsCount ? tables.TownIds[index] : (byte)0;
            byte kind = data[4];
            bool isTaken = data[5] < tables.MerchantsCount;
            (string text, string region) = kind switch
            {
                ContractRules.FoundTown => (
                    L.F($"Neue Stadt gründen: {(GameDefinitions.TownNamesDe.TryGetValue((TownId)data[12], out string? name) ? name : L.T("Ort nicht lesbar"))}"),
                    ContractRules.GetRegion(data[12])),
                ContractRules.TradeRoute => (
                    L.F($"Landweg {Town(data[8])} – {Town(data[9])}"), ContractRules.GetRegion(RegionTown(data[8]))),
                ContractRules.HuntPirate => (L.T("Berüchtigten Piraten jagen"), string.Empty),
                ContractRules.DestroyHideout => (L.T("Piratennest ausheben"), string.Empty),
                _ => (L.F($"{Town(data[10])} in der Not versorgen"), ContractRules.GetRegion(RegionTown(data[10])))
            };
            int? populationGoal = kind switch
            {
                ContractRules.FoundTown => ContractRules.NewTownPopulationGoal,
                ContractRules.SupplyTown when isTaken => BitConverter.ToUInt16(data, 8),
                ContractRules.SupplyTown when data[10] < tables.TownsCount =>
                    ContractRules.GetSupplyGoal(BitConverter.ToInt32(tables.Town(data[10])[0x2D4..])),
                _ => null
            };
            int? days = isTaken ? null : ContractRules.GetDaysAfterAcceptance(kind, data[10]);
            return new HanseaticContract(
                text,
                region,
                populationGoal,
                isTaken ? tables.MerchantNames.GetValueOrDefault(data[5], L.T("Unbekannt")) : null,
                isTaken && data[5] == tables.Player,
                days is int length ? tables.Time + (uint)length * GameTime.UnitsPerDay : BitConverter.ToUInt32(data, 0),
                days);
        })
        .ToList();

    /// <summary>
    /// Bürgermeister oder Eldermann: entweder ein Händler oder einer der vier Ratsherren der Stadt.
    /// </summary>
    private static string? GetOfficeHolderName(WorldTables tables, byte id, int town)
    {
        if (id < tables.MerchantsCount)
            return tables.MerchantNames.GetValueOrDefault(id);

        // Auch 0xFF (Stadt ohne Wahl) steht für einen Ratsherrn: den ersten (Spielcode 0x005B7B99 und 0x005E333A).
        int councillor = (0xFF - id) & 3;
        ReadOnlySpan<byte> data = tables.Town(town);
        return JoinName(
            GetPersonName(data[0x6D4 + councillor], tables.MaleNames, tables.FemaleNames),
            GetFamilyName(tables.FamilyNames, data[0x6D8 + councillor]));
    }

    private static string? GetFamilyName(List<string> names, byte index) =>
        names.Count == 0 ? null : names[index < names.Count ? index : 0];

    private static string? JoinName(string? firstName, string? familyName) =>
        firstName is null || familyName is null ? null : $"{firstName} {familyName}";

    private static string? GetPersonFullName(WorldTables tables, int person)
    {
        ReadOnlySpan<byte> record = tables.Person(person);
        return JoinName(
            GetPersonName(record[2], tables.MaleNames, tables.FemaleNames),
            GetFamilyName(tables.FamilyNames, record[3]));
    }

    private static readonly string[] CouncilPetitionNames = { L.T("Sondersteuer"), L.T("Stadtmauer"), L.T("Stadtwache vergrößern"), L.T("Kopfsteuer") };

    private TownDetails ReadTownDetails(
        WorldTables tables, int town, byte churchCostStep, byte[]? businesses, uint? celebrationLeadTime)
    {
        ReadOnlySpan<byte> data = tables.Town(town);
        uint state = BitConverter.ToUInt32(data[0x2C8..]);
        byte mayorId = data[0x6F1];
        ushort outrigger = BitConverter.ToUInt16(data[0x994..]);
        bool hasOutrigger = outrigger < tables.ShipsCount;
        uint? election = tables.Tasks?.Values
            .Where(task => task.Kind == TASK_MAYOR_ELECTION && task.Data[6] == town)
            .Select(task => (uint?)task.Time)
            .FirstOrDefault();
        BuildingSurvey? buildings = ReadBuildings(data, tables.Player);
        var merchantBusinesses = ReadMerchantBusinesses(tables, town, businesses);
        PrinceInfo? prince = ReadPrince(tables, town);

        return new TownDetails
        {
            MayorName = GetOfficeHolderName(tables, mayorId, town),
            MayorIsPlayer = mayorId < tables.MerchantsCount && mayorId == tables.Player,
            MayorIsMerchant = mayorId < tables.MerchantsCount,
            MayorElectionRaw = election,
            IsTownLord = mayorId < tables.MerchantsCount && tables.Tasks is not null && election is null,
            Conditions = TownEvents.GetNames(state),
            ConditionBits = state,
            OutriggerName = hasOutrigger ? GetShipName(tables, outrigger) : null,
            OutriggerOwner = hasOutrigger ? tables.MerchantNames.GetValueOrDefault(tables.Ship(outrigger)[0]) : null,
            OutriggerPay = hasOutrigger ? BitConverter.ToInt32(data[0x990..]) : 0,
            Imports = ReadImports(BitConverter.ToUInt32(data[0x9B4..])),
            Siege = (state & 0x10) != 0 ? ReadSiege(data, town) : null,
            HungerCounter = data[0x2C3],
            BeggarChanges = Enumerable.Range(0, 8).Select(day => (int)BitConverter.ToInt16(tables.Town(town)[(0x9A4 + day * 2)..])).ToArray(),
            WeaponsmithLacksMaterials = (data[0x775] & 0x0F) != 0,
            WeaponsmithLacksWorkers = (data[0x775] & 0x10) != 0,
            WeaponsmithPreference = data[0x6D0] is >= (byte)GoodId.Sword and <= (byte)GoodId.Carbine ? (GoodId)data[0x6D0] : null,
            LandTax = BitConverter.ToUInt16(data[0x2C6..]),
            HeadTaxPercent = data[0x6F8],
            LastExtraTax = BitConverter.ToInt32(data[0x6F4..]),
            StreetsBuilt = BitConverter.ToUInt16(data[0x790..]),
            StreetsTotal = BitConverter.ToUInt16(data[0x792..]),
            HouseCapacity = new int[]
            {
                BitConverter.ToUInt16(data[0x2F8..]),
                BitConverter.ToUInt16(data[0x2FA..]),
                BitConverter.ToUInt16(data[0x2FC..])
            },
            BuildingCounts = buildings?.Counts,
            OwnBuildingCounts = buildings?.OwnCounts,
            BuildingsUnderConstruction = buildings?.InConstruction.Sum() ?? 0,
            WallRings = buildings?.Rings,
            Land = ReadBuildingLand(data, buildings),
            HasOpenWallParts = BitConverter.ToUInt16(data[0x766..]) < BitConverter.ToUInt16(data[0x776..]),
            RoadConnections = BitConverter.ToUInt16(data[0x78C..]),
            RoadConnectionsTotal = BitConverter.ToUInt16(data[0x78E..]),
            LastExtraTaxTimeRaw = BitConverter.ToUInt32(data[0x6F8..]) & 0xFFFFFF00,
            FreePortSites = CountFreePortSites(data),
            HasCouncil = (state & 0x40) != 0,
            IsRiverTown = (state & 1) != 0,
            Church = ReadChurch(data, buildings, churchCostStep),
            TreasuryThisMonth = TreasuryMonth.Read(data[0x704..]),
            TreasuryLastMonth = TreasuryMonth.Read(data[0x730..]),
            Garrison = ReadGarrison(data),
            WeaponsmithStock = ReadWeaponsmithStock(data),
            CutlassStock = Math.Max(0, BitConverter.ToInt32(data[0x2BC..])),
            Flows = merchantBusinesses?.Flows,
            Workforce = merchantBusinesses?.Workforce,
            Prince = prince,
            ElectionMerchants = ReadElectionMerchants(tables, town),
            CouncillorNames = Enumerable.Range(0, 4)
                .Select(index => GetFullName(tables, tables.Town(town)[0x6D4 + index], tables.Town(town)[0x6D8 + index])).ToArray(),
            CouncillorBribedBy = data.Slice(0x6DC, 4).ToArray().Select(id => id < tables.MerchantsCount ? (int?)id : null).ToArray(),
            BorrowOffers = ReadLoanOffers(tables, data[0x9C6..]),
            LendOffers = ReadLoanOffers(tables, data[0x9D8..]),
            CelebrationLeadTimeRaw = celebrationLeadTime,
            Shipyard = (BitConverter.ToUInt32(data[0x76C..]) & 0x20000) == 0 ? null : new ShipyardInfo(
                data.Slice(0x824, 4).ToArray().Select(level => level < 4 ? (int?)level : null).ToArray(),
                data.Slice(0x828, 4).ToArray(),
                BitConverter.ToSingle(data[0x818..]),
                BitConverter.ToUInt16(data[0x854..]),
                (state & 1) != 0),
            SeizedShipQuality = new SeizedShipQuality(Math.Max(0, (int)(sbyte)data[0x824]), data[0x828], Math.Max(0, (int)(sbyte)data[0x825]), data[0x829]),
            PrinceGoods = prince?.Goods,
            TavernGuests = ReadTavernGuests(tables, town)
        };
    }

    /// <summary>Sieben feste Plätze in den Weltdaten; eine ungültige Stadt bedeutet: Platz ist leer.</summary>
    private List<TownNotice>? ReadNotices(WorldTables tables)
    {
        var data = new byte[NOTICE_COUNT * NOTICE_SIZE];
        if (!_reader.ReadMemory(_gameWorldAddress + 0x90, data))
            return null;

        return Enumerable.Range(0, NOTICE_COUNT)
            .Select(index => index * NOTICE_SIZE)
            .Where(offset => data[offset] < tables.TownsCount && data[offset + 1] < GameDefinitions.Goods.Length)
            .Select(offset => new TownNotice(
                FormatTownName(data[offset], tables.TownIds),
                (GoodId)data[offset + 1],
                data[offset + 2] != 0,
                data[offset + 3],
                BitConverter.ToInt32(data, offset + 8),
                BitConverter.ToUInt32(data, offset + 4)))
            .OrderBy(notice => notice.DeadlineRaw)
            .ToList();
    }

    /// <summary>
    /// Kneipengäste nach denselben Bedingungen, mit denen das Spiel seine Gästeliste füllt.
    /// Der Auftrag eines Händlers wird erst beim Ansprechen gewürfelt und ist nicht vorab lesbar.
    /// </summary>
    private List<TavernGuest> ReadTavernGuests(WorldTables tables, int town)
    {
        var guests = new List<TavernGuest>();
        ReadOnlySpan<byte> data = tables.Town(town);
        int player = tables.Player ?? -1;
        uint state = BitConverter.ToUInt32(data[0x2C8..]);
        // Das Spiel prüft „frei oder für mich reserviert“; frei bedeutet: keine gültige Händler-ID.
        bool IsAvailable(byte lockedBy) => lockedBy >= tables.MerchantsCount || lockedBy == player;

        int person = BitConverter.ToUInt16(data[0x82E..]);
        for (int i = 0; person < tables.PersonsCount && i < tables.PersonsCount; i++)
        {
            ReadOnlySpan<byte> record = tables.Person(person);
            if (record[15] == 0xFF || record[15] == player)
            {
                // Bis Wert 32 ist die Person ein Kapitän, darüber ein Pirat.
                bool isCaptain = record[8] <= 0x20;
                int? age = GameTime.GetAge(BitConverter.ToUInt32(record[4..]), tables.Time);
                string detail = isCaptain
                    ? L.F($"{(age is int years ? L.F($"{years} Jahre, ") : string.Empty)}Handel {record[10] / 50}, ")
                        + L.F($"Navigation {record[9] / 50}, Kampf {record[11] / 50}, ")
                        + L.F($"{BitConverter.ToUInt16(record[12..])} Goldstücke je Tag")
                    : L.T("bietet sich für Kaperfahrten an");
                // Den Namen des Piraten nennt das Spiel in der Kneipe nicht.
                guests.Add(new TavernGuest(isCaptain ? L.T("Kapitän") : L.T("Pirat"), isCaptain ? GetPersonFullName(tables, person) : null, detail));
            }

            person = BitConverter.ToUInt16(record);
        }

        for (int slot = 0; slot < 2; slot++)
        {
            ushort taskIndex = BitConverter.ToUInt16(data[(0x830 + slot * 2)..]);
            if (tables.Tasks is not null && tables.Tasks.TryGetValue(taskIndex, out TaskEntry? task) && task.Data[14] == player)
            {
                guests.Add(new TavernGuest(L.T("Auftrag"), null, L.F($"läuft bereits, fällig am {GameTime.FormatDate(task.Time)}")));
                break;
            }
        }

        if (IsAvailable(data[0x83E]) && HasTradableSurplus(data))
            guests.Add(new TavernGuest(L.T("Händler"), null, L.T("bietet einen Auftrag oder Handel an")));

        if (tables.MerchantsCount > player && player >= 0)
        {
            int available = Math.Min(
                tables.Merchants[player * MERCHANT_SIZE + 0xF0 + town],
                Math.Max(0, BitConverter.ToInt32(data[0x2E4..]) - 1));
            if (available > 0)
                guests.Add(new TavernGuest(L.T("Matrosen"), null, L.F($"{available} anheuerbar")
                    + (available > 50 ? L.T(" (das Spiel nennt ab 51 nur eine zufällige Teilmenge)") : string.Empty)));
        }

        if (data[0x82C] < 20)
            guests.Add(new TavernGuest(L.T("Informant"), null, L.T("verkauft Hinweise auf Piraten")));

        if (IsAvailable(data[0x83F]))
        {
            string destination = data[0x834] < tables.TownsCount ? FormatTownName(data[0x834], tables.TownIds) : L.T("unbekannt");
            guests.Add(new TavernGuest(L.T("Reisender"), null,
                L.F($"möchte bis {GameTime.FormatDate(BitConverter.ToUInt32(data[0x838..]))} nach {destination}, ")
                + L.F($"zahlt {BitConverter.ToUInt16(data[0x836..])} Goldstücke")));
        }

        bool isBesieged = (state & 0x10) != 0;
        bool hasWeaponsmith = BitConverter.ToUInt16(data[0x874..]) > 0;
        bool hasWeapons = Enumerable.Range(20, 4).Select(good => 4 + good * 4).Any(HasTen);
        if (data[0x83D] == player || (IsAvailable(data[0x83D]) && (isBesieged || !hasWeaponsmith || hasWeapons)))
            guests.Add(new TavernGuest(L.T("Waffenhändler"), null, string.Empty));

        ushort firstOffice = BitConverter.ToUInt16(data[TOWN_FIRST_OFFICE_OFFSET..]);
        bool hasSecondOffice = firstOffice < tables.OfficesCount
            && BitConverter.ToUInt16(tables.Office(firstOffice)[OFFICE_NEXT_IN_TOWN_OFFSET..]) < tables.OfficesCount;
        if (data[0x83C] == player || (data[0x83C] == 0xFF && hasSecondOffice))
            guests.Add(new TavernGuest(L.T("Einbrecher"), null, string.Empty));

        return guests;

        bool HasTen(int offset) => BitConverter.ToInt32(tables.Town(town)[offset..]) >= 10;
    }

    /// <summary>Der Händler erscheint nur, wenn eine Handelsware deutlich über ihrer Schwelle liegt.</summary>
    private static bool HasTradableSurplus(ReadOnlySpan<byte> town)
    {
        const int tradableGoods = 0x47FAF;
        for (int good = 0; good < 20; good++)
        {
            if ((tradableGoods & (1 << good)) != 0
                && BitConverter.ToInt32(town[(4 + good * 4)..]) > BitConverter.ToInt32(town[(0x4F4 + good * 16)..]) + 40_000)
                return true;
        }

        return false;
    }

    private static Dictionary<int, MerchantStanding> ReadStandings(WorldTables tables)
    {
        var standings = new Dictionary<int, MerchantStanding>();
        for (int merchant = 0; merchant < tables.MerchantsCount; merchant++)
        {
            int offset = merchant * MERCHANT_SIZE;
            byte[] data = tables.Merchants;
            standings.Add(merchant, new MerchantStanding(
                BitConverter.ToInt32(data, offset + 0x46C),
                BitConverter.ToInt32(data, offset + 0x470),
                data[offset + 0x1F],
                Enumerable.Range(0, tables.TownsCount).Select(town => BitConverter.ToSingle(data, offset + 0x2FC + town * 4)).ToArray(),
                data.AsSpan(offset + 0x39C, tables.TownsCount).ToArray(),
                data.AsSpan(offset + 0xF0, tables.TownsCount).ToArray())
            {
                ExplorerFame = BitConverter.ToUInt16(data, offset + 0x14) / 256.0,
                BattleFame = BitConverter.ToInt16(data, offset + 0x16) / 256.0,
                Shadiness = data[offset + 0x1B],
                Reliability = BitConverter.ToInt16(data, offset + 0x22),
                AldermanTasks = data[offset + 0x37],
                BannedTowns = BitConverter.ToUInt32(data, offset + 0x608)
            });
        }

        return standings;
    }

    private List<OfficeCosts>? ReadPlayerOffices(WorldTables tables)
    {
        if (tables.OfficesCount == 0 || tables.PersonsCount == 0 || tables.Player is not int player)
            return null;

        var offices = new List<OfficeCosts>();
        for (int office = 0; office < tables.OfficesCount; office++)
        {
            ReadOnlySpan<byte> data = tables.Office(office);
            if (BitConverter.ToUInt16(data[OFFICE_MERCHANT_INDEX_OFFSET..]) != player)
                continue;

            int? level = null;
            int dailyCost = 0;
            int person = BitConverter.ToUInt16(data[0x2F2..]);
            if (person < tables.PersonsCount)
            {
                ReadOnlySpan<byte> record = tables.Person(person);
                level = OfficeCosts.GetLevel(record[10]);
                dailyCost = BitConverter.ToUInt16(record[12..]) + BitConverter.ToUInt16(data[0x2D2..]);
            }

            var stocks = new int[24];
            for (int good = 0; good < stocks.Length; good++)
                stocks[good] = BitConverter.ToInt32(data[(4 + good * 4)..]);

            offices.Add(new OfficeCosts(
                FormatTownName(data[0x2C6], tables.TownIds),
                level,
                dailyCost,
                BitConverter.ToInt32(data[0x434..]),
                data[0x2C7],
                OfficeCosts.GetRentedLoads(stocks, BitConverter.ToInt32(data[0x2E8..]), BitConverter.ToUInt16(data[0x2EC..])),
                ReadOfficeLedger(data, stocks, level is not null, tables.Time, dailyCost)));
        }

        return offices.OrderBy(entry => entry.Town, StringComparer.CurrentCulture).ToList();
    }

    private static OfficeLedger ReadOfficeLedger(
        ReadOnlySpan<byte> data, int[] stocks, bool hasManager, uint gameTime, int managerDailyCost)
    {
        // Ohne Verwalter führt niemand die Anweisungen aus, auch wenn alte Preise im Speicher stehen.
        var orders = new List<OfficeOrder>();
        uint reserved = BitConverter.ToUInt32(data[0x3B4..]);
        for (int good = 0; hasManager && good < 20; good++)
        {
            int price = BitConverter.ToInt32(data[(0x2F4 + good * 4)..]);
            bool isReserved = (reserved >> good & 1) != 0;
            if (price == 0 && !isReserved)
                continue;
            double scale = GameDefinitions.Goods[good].ScalingFactor;
            orders.Add(new OfficeOrder(
                (GoodId)good, price > 0, Math.Abs(price), BitConverter.ToInt32(data[(0x354 + good * 4)..]) / scale, isReserved,
                stocks[good] / scale, BitConverter.ToSingle(data[(0x3B8 + good * 4)..]) * scale));
        }

        OfficeWeek lastWeek = ReadWeek(data[0x41C..]);
        return new OfficeLedger(
            data[0x2C6],
            lastWeek,
            OfficeWeek.GetForecast(ReadWeek(data[0x418..]), lastWeek, gameTime, data[0x2C6], managerDailyCost),
            BitConverter.ToUInt16(data[0x2EC..]), BitConverter.ToUInt16(data[0x2EE..]), BitConverter.ToUInt16(data[0x2F0..]),
            ReadGroups(data[0x2DE..]), ReadGroups(data[0x2D8..]), new int[] { data[0x2E4], data[0x2E5], data[0x2E6] },
            BitConverter.ToUInt16(data[0x448..]), BitConverter.ToUInt16(data[0x44A..]), BitConverter.ToUInt16(data[0x02..]) != 0, orders);

        // Laufende und letzte Woche stehen abwechselnd hintereinander.
        static OfficeWeek ReadWeek(ReadOnlySpan<byte> values) => new(
            BitConverter.ToInt32(values), BitConverter.ToInt32(values[0x10..]), BitConverter.ToInt32(values[0x20..]),
            BitConverter.ToInt32(values[0x08..]), BitConverter.ToInt32(values[0x18..]), BitConverter.ToInt32(values[0x28..]));

        static int[] ReadGroups(ReadOnlySpan<byte> values) =>
            new int[] { BitConverter.ToUInt16(values), BitConverter.ToUInt16(values[2..]), BitConverter.ToUInt16(values[4..]) };
    }

    private static string GetShipName(WorldTables tables, int ship) =>
        Encoding.Latin1.GetString(tables.Ship(ship)[0x160..]).Split('\0')[0];

    private static bool IsShipInUse(ReadOnlySpan<byte> ship) =>
        ship[0x160] != 0 && BitConverter.ToUInt16(ship[0x134..]) != SHIP_STATUS_SUNK;

    private static List<ConvoyInfo> ReadConvoys(WorldTables tables) => Enumerable.Range(0, tables.ShipsCount)
        .Where(ship => IsShipInUse(tables.Ship(ship)) && tables.Ship(ship)[0] < tables.MerchantsCount)
        .Select(ship => (Ship: (ushort)ship, Convoy: BitConverter.ToUInt16(tables.Ship(ship)[8..])))
        .Where(entry => entry.Convoy != NO_INDEX)
        .GroupBy(entry => entry.Convoy, entry => entry.Ship)
        .OrderBy(group => group.Key)
        .Select(group => new ConvoyInfo(group.Key, group.ToList(), GetExpeditionReturn(tables, group.Key)))
        .ToList();

    /// <summary>
    /// Tag, an dem ein Konvoi von der Expedition zurück auf die Seekarte kommt. Direkt nach dem Auslaufen
    /// steht an derselben Stelle noch ein Zwischentermin; erst danach trägt das Spiel den Wert 4 ein.
    /// </summary>
    private static uint? GetExpeditionReturn(WorldTables tables, ushort convoy) => tables.Tasks?.Values
        .Where(task => task.Kind == TASK_EXPEDITION
            && BitConverter.ToUInt16(task.Data, 0) == convoy && BitConverter.ToUInt16(task.Data, 2) == 4)
        .Select(task => (uint?)task.Time)
        .FirstOrDefault();

    /// <summary>
    /// Ergebnis jedes abgeschlossenen Umlaufs aus den Briefen „Autohandel“ des Spielers, der älteste zuerst.
    /// Das Spiel hebt diese Briefe auf; sie reichen meist mehrere Jahre zurück.
    /// </summary>
    private List<RouteResult>? ReadRouteResults(WorldTables tables)
    {
        IntPtr header = (IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.LetterListRva);
        ushort count = _reader.ReadUInt16(header + 6);
        if (tables.Player is not int player || player >= tables.MerchantsCount || ReadTable(_reader.ReadUInt32(header), count, LETTER_SIZE) is not byte[] data)
            return null;

        Func<int, string?> shipNames = CreateShipNameReader();
        ushort first = BitConverter.ToUInt16(tables.Merchants, player * MERCHANT_SIZE + 0x0A);
        return FollowIndexChain(first, count, index => BitConverter.ToUInt16(data, index * LETTER_SIZE + 6))
            .Where(index => data[index * LETTER_SIZE + 4] == LetterCategories.AutoTrade)
            .Select(index =>
            {
                int start = index * LETTER_SIZE;
                ushort name = BitConverter.ToUInt16(data, start + 8);
                return new RouteResult(
                    LetterCategories.GetTime(data.AsSpan(start)),
                    (shipNames(name & 0x7FFF) ?? L.F($"Schiffsname {name & 0x7FFF}")).Trim(),
                    (name & 0x8000) != 0,
                    BitConverter.ToInt32(data, start + 0x0C));
            })
            .OrderBy(result => result.TimeRaw)
            .ToList();
    }

    /// <summary>Autorouten aller Händlerschiffe; die Halte sind ringförmig verkettet.</summary>
    private List<TradeRoute> ReadRoutes(WorldTables tables)
    {
        var routes = new List<TradeRoute>();
        IntPtr header = (IntPtr)(_reader.ModuleBaseAddress.ToInt64() + Build.RouteTableRva);
        ushort size = _reader.ReadUInt16(header + 0x02);
        if (ReadTable(_reader.ReadUInt32(header + 0x04), size, ROUTE_STOP_SIZE) is not byte[] data)
            return routes;

        for (int shipIndex = 0; shipIndex < tables.ShipsCount; shipIndex++)
        {
            ReadOnlySpan<byte> ship = tables.Ship(shipIndex);
            ushort next = BitConverter.ToUInt16(ship[0x132..]);
            if (!IsShipInUse(ship) || ship[0] >= tables.MerchantsCount || next >= size)
                continue;

            var chain = new List<int>();
            for (int stop = next; stop < size && !chain.Contains(stop); stop = BitConverter.ToUInt16(data, stop * ROUTE_STOP_SIZE))
                chain.Add(stop);

            // Der erste Halt der Route ist markiert; die Kette beginnt beim aktuellen.
            int first = chain.FindIndex(stop => (data[stop * ROUTE_STOP_SIZE + 3] & 0x04) != 0);
            if (first > 0)
                chain = chain.Skip(first).Concat(chain.Take(first)).ToList();

            routes.Add(new TradeRoute(
                (ushort)shipIndex,
                GetShipName(tables, shipIndex),
                ship[0],
                (ship[0x136] & 1) != 0,
                chain.Select((stop, number) => ReadStop(stop, number + 1, stop == next)).ToList())
            {
                Profit = BitConverter.ToInt32(tables.Ship(shipIndex)[0x124..])
            });
        }

        return routes;

        RouteStop ReadStop(int stop, int number, bool isNext)
        {
            int offset = stop * ROUTE_STOP_SIZE;
            byte flags = data[offset + 3];
            var goods = new List<RouteGood>();
            foreach (byte good in data.AsSpan(offset + 4, 24).ToArray().Where(good => good < 24).Distinct())
            {
                int price = BitConverter.ToInt32(data, offset + 0x1C + good * 4);
                int amount = BitConverter.ToInt32(data, offset + 0x7C + good * 4);
                if (amount != 0)
                    goods.Add(DescribeRouteGood((GoodId)good, price, amount));
            }

            return new RouteStop(
                number,
                FormatTownName(data[offset + 2], tables.TownIds),
                (flags & 0x01) != 0,
                (flags & 0x08) != 0,
                isNext,
                goods);
        }
    }

    /// <summary>Bedeutung von Preis und Menge wie in den .rou-Dateien (PROJECT_NOTES.md, Abschnitt 6 A).</summary>
    private static RouteGood DescribeRouteGood(GoodId good, int price, int amount)
    {
        GoodInfo info = GameDefinitions.Goods[(int)good];
        string action = price switch
        {
            > 0 => L.T("verkaufen"),
            < 0 => L.T("kaufen"),
            _ => amount > 0 ? L.T("einladen") : L.T("ausladen")
        };
        string quantity = Math.Abs((long)amount) >= ROUTE_MAX_AMOUNT
            ? L.T("Max")
            : $"{(Math.Abs((double)amount) / info.ScalingFactor).ToString("0.##", CultureInfo.CurrentCulture)} {info.Unit}";
        string limit = price switch
        {
            > 0 => L.F($"ab {price}"),
            < 0 => L.F($"bis {-price}"),
            _ => string.Empty
        };
        return new RouteGood(good, action, quantity, limit);
    }
}
