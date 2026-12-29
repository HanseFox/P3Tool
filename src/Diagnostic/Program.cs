using System.Text;
using System.Text.Json;
using System.IO.Compression;
using DataExport;
using WallBuildingReminder;
using System.Globalization;

namespace Diagnostic;

public static class Program
{
    public static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.Title = "Patrizier 2 / Patrician 3 - Live Diagnostic Tool";

        PrintHeader();

        using var reader = new MemoryReader();
        var gameReader = new GameReader(reader);

        if (args.Contains("--town-money", StringComparer.OrdinalIgnoreCase))
        {
            RunTownMoneyRead(reader, gameReader);
            return;
        }

        if (args.Length is 1 or 2 && args[0].Equals("--facility-probe", StringComparison.OrdinalIgnoreCase))
        {
            RunFacilityProbe(args.Length == 2 ? args[1] : null, reader, gameReader);
            return;
        }

        if (args.Length == 2 && args[0].Equals("--market-probe", StringComparison.OrdinalIgnoreCase))
        {
            RunMarketProbe(args[1], reader, gameReader);
            return;
        }

        if (args.Length >= 2 && args[0].Equals("--date-probe", StringComparison.OrdinalIgnoreCase))
        {
            RunDateProbe(args[1..], reader);
            return;
        }

        if (args.Length == 2 && args[0].Equals("--text-probe", StringComparison.OrdinalIgnoreCase))
        {
            RunTextProbe(args[1], reader);
            return;
        }

        if (args.Length == 6 && args[0].Equals("--money-probe", StringComparison.OrdinalIgnoreCase))
        {
            RunMoneyProbe(args, reader, gameReader);
            return;
        }

        if (args.Length is >= 1 and <= 3 && args[0].Equals("--raw-probe", StringComparison.OrdinalIgnoreCase))
        {
            RawDataProbe.Run(reader, gameReader, args.ElementAtOrDefault(1), args.ElementAtOrDefault(2));
            return;
        }

        if (args.Length == 1 && args[0].Equals("--ship-list", StringComparison.OrdinalIgnoreCase))
        {
            RunShipTableRead(null, null, reader, gameReader);
            return;
        }

        if (args.Length == 1 && args[0].Equals("--merchant-list", StringComparison.OrdinalIgnoreCase))
        {
            RunMerchantListRead(reader, gameReader);
            return;
        }

        if (args.Length == 1 && args[0].Equals("--captain-probe", StringComparison.OrdinalIgnoreCase))
        {
            RunCaptainProbe(reader, gameReader);
            return;
        }

        if (args.Length == 1 && args[0].Equals("--world-probe", StringComparison.OrdinalIgnoreCase))
        {
            RunWorldProbe(reader, gameReader);
            return;
        }

        if (args.Length == 1 && args[0].Equals("--statistics-probe", StringComparison.OrdinalIgnoreCase))
        {
            RunStatisticsProbe(reader, gameReader);
            return;
        }

        if (args.Length == 2 && args[0].Equals("--raw-dump", StringComparison.OrdinalIgnoreCase))
        {
            RunRawDump(args[1], reader, gameReader);
            return;
        }

        if (args.Length == 2 && args[0].Equals("--ship-probe", StringComparison.OrdinalIgnoreCase))
        {
            RunShipTableRead(args[1], null, reader, gameReader);
            return;
        }

        if (args.Length == 3 && args[0].Equals("--ship-record-snapshot", StringComparison.OrdinalIgnoreCase))
        {
            RunShipTableRead(args[1], args[2], reader, gameReader);
            return;
        }

        if (args.Length == 3 && args[0].Equals("--ship-record-diff", StringComparison.OrdinalIgnoreCase))
        {
            RunShipRecordDiff(args);
            return;
        }

        if (args.Length == 3 && args[0].Equals("--ship-route-probe", StringComparison.OrdinalIgnoreCase))
        {
            RunShipRouteProbe(args, reader, gameReader);
            return;
        }

        if (args.Length == 3 && args[0].Equals("--ship-route-diff", StringComparison.OrdinalIgnoreCase))
        {
            RunShipRouteDiff(args);
            return;
        }

        if (args.Length == 4 && args[0].Equals("--ship-route-cycle-diff", StringComparison.OrdinalIgnoreCase))
        {
            RunShipRouteCycleDiff(args);
            return;
        }

        if (args.Length == 5 && args[0].Equals("--ship-route-quad-diff", StringComparison.OrdinalIgnoreCase))
        {
            RunShipRouteQuadDiff(args);
            return;
        }

        if (args.Length == 9 && args[0].Equals("--ship-route-quad-control-diff", StringComparison.OrdinalIgnoreCase))
        {
            RunShipRouteQuadControlDiff(args);
            return;
        }

        if (args.Contains("--year-probe", StringComparer.OrdinalIgnoreCase))
        {
            if (!reader.TryAttach())
            {
                Console.Error.WriteLine("Kein unterstützter Spielprozess gefunden.");
                return;
            }

            if (!gameReader.DetectGameWorldAddress(Console.WriteLine))
            {
                Console.Error.WriteLine("GameWorld-Adresse konnte nicht erkannt werden.");
                return;
            }

            if (!gameReader.ReadGameWorld(out byte probeDay, out byte probeMonth, out uint gameTimeRaw,
                    out _, out _, out _))
            {
                Console.Error.WriteLine("GameWorld-Daten konnten nicht gelesen werden.");
                return;
            }

            Console.WriteLine($"Spielprozess: {reader.ProcessName} (PID {reader.ProcessId})");
            Console.WriteLine($"Datum laut GameWorld: {probeDay:00}.{probeMonth:00}");
            Console.WriteLine($"Spielzeit-Rohwert (GameWorld +0x14): {gameTimeRaw} (0x{gameTimeRaw:X8})");
            const uint unitsPerDay = 256;
            const uint daysPerYear = 365;
            uint unitsPerYear = unitsPerDay * daysPerYear;
            uint candidateYear = gameTimeRaw / unitsPerYear;
            uint dayIndex = gameTimeRaw % unitsPerYear / unitsPerDay;
            Console.WriteLine(
                $"Jahr-Hypothese (365 Tage/Jahr, 256 Einheiten/Tag): {candidateYear}, " +
                $"Tag des Jahres {dayIndex + 1}, Tagesrest {gameTimeRaw % unitsPerDay}/256");
            return;
        }

        // 1. Connection loop
        while (!reader.IsAttached)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.Write("\r[ ] Suche nach Spielprozess (newPatrizier, Patrician3, Patrizier 2, etc.)... ");
            Console.ResetColor();

            if (reader.TryAttach())
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"\n[+] Spielprozess gefunden: {reader.ProcessName} (PID: {reader.ProcessId})!");
                Console.WriteLine($"    Modul-Basisadresse: 0x{reader.ModuleBaseAddress.ToInt64():X8}");
                Console.WriteLine($"    GameWorld-Adresse:  0x{gameReader.GetGameWorldAddress().ToInt64():X8}");
                Console.ResetColor();
                break;
            }

            Thread.Sleep(1000);
        }

        // 2. Detect GameWorld address (known address → manual entry)
        Console.WriteLine("\nErmittle GameWorld-Adresse...");
        {
            bool found = false;
            while (!found)
            {
                if (!reader.IsAttached)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("Spiel wurde beendet. Beende Diagnose.");
                    Console.ResetColor();
                    return;
                }

                found = gameReader.DetectGameWorldAddress(msg =>
                {
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine("  " + msg);
                    Console.ResetColor();
                });

                if (!found)
                {
                    Console.ForegroundColor = ConsoleColor.DarkYellow;
                    Console.WriteLine("\nGameWorld-Adresse nicht automatisch erkannt (unbekannte Spielversion?).");
                    Console.WriteLine("  [W] Nochmal versuchen (z.B. nach Spielstand laden)");
                    Console.WriteLine("  [M] Adresse manuell eingeben (hex, z.B. 006DE4A0)");
                    Console.ResetColor();
                    Console.Write("Wahl: ");

                    var key = Console.ReadKey(true);
                    if (key.Key == ConsoleKey.M)
                    {
                        Console.WriteLine("M");
                        Console.ForegroundColor = ConsoleColor.Cyan;
                        Console.WriteLine("\nTipp – Adresse mit Cheat Engine finden:");
                        Console.WriteLine("  1. Cheat Engine → Prozess anhängen");
                        Console.WriteLine("  2. Typ '2 Bytes', Wert = Anzahl Städte (z.B. 40)");
                        Console.WriteLine("  3. Erste Suche, dann im Spiel warten, Nächste Suche");
                        Console.WriteLine("  4. Gefundene Adresse - 0x10 = GameWorld-Adresse");
                        Console.ResetColor();
                        Console.Write("\nGameWorld-Adresse (hex, ohne 0x): ");
                        string? input = Console.ReadLine()?.Trim().Replace("0x", "").Replace(" ", "");
                        if (!string.IsNullOrEmpty(input) &&
                            long.TryParse(input, System.Globalization.NumberStyles.HexNumber, null, out long manualAddr))
                        {
                            gameReader.SetGameWorldAddress((IntPtr)manualAddr);
                            Console.ForegroundColor = ConsoleColor.Green;
                            Console.WriteLine($"Adresse gesetzt: 0x{manualAddr:X8}");
                            Console.ResetColor();
                            found = true;
                        }
                        else
                        {
                            Console.ForegroundColor = ConsoleColor.Red;
                            Console.WriteLine("Ungültige Eingabe.");
                            Console.ResetColor();
                        }
                    }

                    else
                    {
                        Console.WriteLine("\nWarte 3s...");
                        Thread.Sleep(3000);
                    }
                }
            }
        }

        // 3. Validate GameWorld
        Console.WriteLine("\nLese Spieldaten...");
        while (true)
        {
            if (!reader.IsAttached)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("Spiel wurde beendet. Beende Diagnose.");
                Console.ResetColor();
                break;
            }

            if (!gameReader.ReadGameWorld(out byte day, out byte month, out _, out ushort townCount,
                    out uint townsBase, out ushort officesCount))
            {
                Console.ForegroundColor = ConsoleColor.DarkYellow;
                Console.WriteLine("Warte auf geladenen Spielstand (GameWorld noch nicht initialisiert)...");
                Console.ResetColor();
                Thread.Sleep(1500);
                continue;
            }

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"[✓] Spielwelt aktiv!");
            Console.WriteLine($"    GameWorld-Adresse:     0x{gameReader.GetGameWorldAddress().ToInt64():X8}");
            Console.WriteLine($"    Tag des Monats:        {day}");
            Console.WriteLine($"    Monat:                 {month}");
            Console.WriteLine($"    Städte auf der Karte:   {townCount}");
            Console.WriteLine($"    Kontore gesamt:         {officesCount}");
            Console.WriteLine($"    Städte-Basisadresse:    0x{townsBase:X8}");
            Console.ResetColor();
            break;
        }

        using var soundMonitor = new ReminderSoundMonitor(reader, gameReader);
        soundMonitor.Start();

        // 3. Interactive Loop
        var towns = gameReader.ReadAllTowns();
        int selectedIndex = 0;

        // Try to default to Luebeck (ID 14) or first town
        int luebeckIndex = towns.FindIndex(t => t.Id == TownId.Luebeck);
        if (luebeckIndex >= 0) selectedIndex = luebeckIndex;

        bool liveMode = false;

        while (reader.IsAttached)
        {
            towns = gameReader.ReadAllTowns();
            if (towns.Count == 0)
            {
                Console.WriteLine("Keine Städte gefunden. Spielstand noch geladen?");
                Thread.Sleep(2000);
                continue;
            }

            if (selectedIndex >= towns.Count) selectedIndex = 0;
            var currentTown = towns[selectedIndex];

            Console.Clear();
            PrintHeader();
            PrintTownDetails(currentTown, selectedIndex, towns.Count);

            if (liveMode)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("\n>>> LIVE-MODUS AKTIV (alle 1,5s) - [E] CSV-Export, [L] beendet den Live-Modus <<<");
                Console.ResetColor();
                
                // Check if user pressed a key during live mode
                if (Console.KeyAvailable)
                {
                    var key = Console.ReadKey(true).Key;
                    if (key == ConsoleKey.L || key == ConsoleKey.Escape)
                        liveMode = false;
                    else if (key == ConsoleKey.E)
                    {
                        ExportCurrentData(gameReader);
                        Thread.Sleep(2000);
                    }
                }
                else
                {
                    Thread.Sleep(1500);
                    continue;
                }
            }

            Console.WriteLine("\n[AKTIONEN]:");
            Console.WriteLine("  [N] Nächste Stadt       [P] Vorherige Stadt     [S] Stadtliste anzeigen");
            Console.WriteLine("  [K] Stadtkassen anzeigen");
            Console.WriteLine("  [L] Live-Monitor ein    [R] Neu einlesen         [E] CSV exportieren");
            Console.WriteLine("  [Q] Beenden");
            Console.Write("\nDeine Wahl: ");

            var inputKey = Console.ReadKey(true).Key;
            switch (inputKey)
            {
                case ConsoleKey.N:
                case ConsoleKey.RightArrow:
                    selectedIndex = (selectedIndex + 1) % towns.Count;
                    break;
                case ConsoleKey.P:
                case ConsoleKey.LeftArrow:
                    selectedIndex = (selectedIndex - 1 + towns.Count) % towns.Count;
                    break;
                case ConsoleKey.L:
                    liveMode = true;
                    break;
                case ConsoleKey.R:
                    // refresh loop
                    break;
                case ConsoleKey.S:
                    ShowTownSelectionList(towns, ref selectedIndex);
                    break;
                case ConsoleKey.K:
                    ShowTownTreasuries(towns, waitForKey: true);
                    break;
                case ConsoleKey.E:
                    ExportCurrentData(gameReader);
                    Console.WriteLine("\nDrücke eine Taste, um fortzufahren...");
                    Console.ReadKey(true);
                    break;
                case ConsoleKey.Q:
                case ConsoleKey.Escape:
                    Console.WriteLine("\nBeende Tool.");
                    return;
            }
        }
    }

    private static void RunMoneyProbe(string[] args, MemoryReader reader, GameReader gameReader)
    {
        if (!int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int playerGold)
            || !byte.TryParse(args[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte mayorTownId)
            || !int.TryParse(args[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int mayorGold)
            || !byte.TryParse(args[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte foundedTownId)
            || !int.TryParse(args[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out int foundedGold))
        {
            Console.Error.WriteLine("Verwendung: --money-probe <Spielergeld> <Bürgermeisterstadt-ID> <Stadtgeld> <Niederlassungs-ID> <Stadtgeld>");
            return;
        }

        if (!reader.TryAttach())
        {
            Console.Error.WriteLine("Kein unterstützter Spielprozess gefunden.");
            return;
        }

        if (!gameReader.DetectGameWorldAddress(Console.WriteLine)
            || !gameReader.ReadGameWorld(out _, out _, out _, out ushort townsCount, out uint townsBase, out _))
        {
            Console.Error.WriteLine("GameWorld-Adresse oder Stadtdaten konnten nicht gelesen werden.");
            return;
        }

        Console.WriteLine($"Spielprozess: {reader.ProcessName} (PID {reader.ProcessId})");
        byte[] townIds = reader.ReadBytes(gameReader.GetGameWorldAddress() + 0x18, 40);
        ProbeTown(mayorTownId, mayorGold);
        ProbeTown(foundedTownId, foundedGold);

        uint merchantsBase = reader.ReadUInt32(gameReader.GetGameWorldAddress() + 0x78);
        int playerMerchantIndex = reader.ReadInt32(
            reader.ModuleBaseAddress + (int)gameReader.Build.OperationsRva + 0x924);
        Console.WriteLine($"Spieler-Händlerindex: {playerMerchantIndex}");
        if (merchantsBase < 0x00400000 || merchantsBase >= 0x80000000)
        {
            Console.WriteLine($"Ungültiger Händler-Arrayzeiger: 0x{merchantsBase:X8}");
            return;
        }

        Console.WriteLine($"Händler-Array-Basisadresse: 0x{merchantsBase:X8}");
        byte[] merchantData = new byte[0x10000];
        if (!reader.ReadMemory((IntPtr)merchantsBase, merchantData))
        {
            Console.WriteLine("Händlerbereich (erste 64 KiB) konnte nicht vollständig gelesen werden.");
            return;
        }

        PrintMatches("Spielergeld im Händlerbereich", merchantData, (IntPtr)merchantsBase, playerGold);

        void ProbeTown(byte townId, int expectedGold)
        {
            for (int townIndex = 0; townIndex < townsCount; townIndex++)
            {
                IntPtr townAddress = (IntPtr)(townsBase + (long)townIndex * GameReader.TOWN_SIZE);
                byte actualTownId = reader.ReadByte(townAddress + 0x2C1);
                if (actualTownId >= 40 && townIndex < townIds.Length)
                    actualTownId = townIds[townIndex];
                if (actualTownId != townId)
                    continue;

                byte[] townData = new byte[GameReader.TOWN_SIZE];
                if (!reader.ReadMemory(townAddress, townData))
                {
                    Console.WriteLine($"Stadt-ID {townId}: Datensatz konnte nicht gelesen werden.");
                    return;
                }

                string townName = GameDefinitions.TownNamesDe.TryGetValue((TownId)townId, out string? name)
                    ? name : $"Stadt-ID {townId}";
                int sameOffsetValue = BitConverter.ToInt32(townData, 0x700);
                Console.WriteLine($"{townName}: 32-Bit-Wert bei +0x700 = {sameOffsetValue}");
                PrintMatches($"{townName}, angezeigter Geldbetrag {expectedGold}", townData, townAddress, expectedGold);
                return;
            }

            Console.WriteLine($"Stadt-ID {townId} wurde im aktuellen Spiel nicht gefunden.");
        }
    }

    /// <summary>Rohwerte der Schiffsfelder und Personeneinträge der Kapitäne (nur lesend).</summary>
    /// <summary>Gibt Politik, Termine, Stadtdetails, Kneipen, Konvois und Routen als Text aus.</summary>
    private static void RunStatisticsProbe(MemoryReader reader, GameReader gameReader)
    {
        if (!reader.TryAttach() || !gameReader.DetectGameWorldAddress(Console.WriteLine)
            || !gameReader.ReadGameWorld(out _, out _, out uint time, out _, out _, out _)
            || gameReader.ReadStatistics(time) is not GameStatistics statistics)
        {
            Console.Error.WriteLine("Verlaufsstatistik nicht lesbar.");
            return;
        }

        List<TownSnapshot> towns = gameReader.ReadAllTowns();
        foreach ((StatisticsSpan span, IReadOnlyList<TownPeriod> periods) in statistics.Towns)
        {
            Console.WriteLine($"{span}: {periods.Count} Einträge ab {GameTime.FormatDate(periods.FirstOrDefault()?.TimeRaw ?? 0)}");
            foreach (TownPeriod period in periods.TakeLast(3))
            {
                Console.WriteLine($"   {GameTime.FormatDate(period.TimeRaw)} {towns[0].NameDe}: Einwohner {period.GetCitizens(0)}, Getreide {period.GetGood(0, GoodSeries.Stock, GoodId.Grain):0.0}, "
                    + $"Verbrauch {period.GetGood(0, GoodSeries.Consumption, GoodId.Grain):0.00}, Schiffe {period.GetShipArrivals(0)}, Zufriedenheit {period.GetSatisfaction(0, 0)}, Ereignisse {period.GetConditions(0):X}");
            }
        }

        foreach ((int merchant, IReadOnlyDictionary<StatisticsSpan, IReadOnlyList<MerchantPeriod>> spans) in statistics.Merchants)
            Console.WriteLine($"Händler {merchant}: " + string.Join(", ", spans.Select(entry => $"{entry.Key} {entry.Value.Count}: {entry.Value.LastOrDefault()?.Get(MerchantSeries.CompanyValue):N0}")));
    }

    private static void RunWorldProbe(MemoryReader reader, GameReader gameReader)
    {
        if (!reader.TryAttach() || !gameReader.DetectGameWorldAddress(Console.WriteLine)
            || gameReader.ReadWorld(gameReader.ReadTownIds()) is not WorldInfo world)
        {
            Console.Error.WriteLine("Kein laufendes Spiel mit geladenem Spielstand gefunden.");
            return;
        }

        static string Date(uint? time) => time is uint value ? GameTime.FormatDate(value) : "-";
        Console.WriteLine($"Heute {Date(world.CurrentTimeRaw)}, Eldermann {world.AldermanName} ({world.AldermanTown}), Spieler: {world.AldermanIsPlayer}, Wahl {Date(world.AldermanElectionRaw)}");
        Console.WriteLine($"Heirat: {world.Marriage}, Vermittler {Date(world.Marriage?.NextCheckTimeRaw)}");
        foreach (WorldEvent entry in world.Events ?? Array.Empty<WorldEvent>())
            Console.WriteLine($"Termin {Date(entry.TimeRaw)} {entry.Kind} {entry.Town} {entry.Detail}{(entry.ConcernsPlayer ? " *" : "")}");
        foreach (HanseaticContract contract in world.Contracts ?? Array.Empty<HanseaticContract>())
            Console.WriteLine($"Auftrag {contract.Text} ({contract.Region}) | {contract.MerchantName ?? "frei"} | bis {Date(contract.DeadlineRaw)}, Tage {contract.DaysAfterAcceptance}, Ziel {contract.PopulationGoal}");

        List<TownSnapshot> towns = gameReader.ReadAllTowns();
        for (int i = 0; i < world.Towns.Count; i++)
        {
            TownDetails town = world.Towns[i];
            Console.WriteLine($"{towns[i].NameDe}: Bürgermeister {town.MayorName ?? "-"} (Wahl {Date(town.MayorElectionRaw)}), Lage [{string.Join(", ", town.Conditions)}], Auslieger {town.OutriggerName ?? "-"} ({town.OutriggerOwner}), Steuern {town.HeadTaxPercent}/{town.LandTax}/{town.LastExtraTax}");
            Console.WriteLine($"   Straßen {town.StreetsBuilt}/{town.StreetsTotal}, Brunnen {town.GetBuildingCount(BuildingType.Well)}, Spital {town.GetBuildingCount(BuildingType.Hospital)}, Schule {town.GetBuildingCount(BuildingType.School)}, Mauer Stufe {town.WallLevel} [{string.Join("; ", (town.WallRings ?? Array.Empty<WallRing>()).Select(ring => $"{ring.Level}: {ring.Built}+{ring.Building}+{ring.Open}"))}], Hafen {town.PortGuns}/{town.PortGunSites}, Tor {town.GateGuns}/{town.GateGunSites}, Pech {town.PitchShoots}/{town.PitchShootSites}, Betriebe {town.BusinessTotal}, im Bau {town.BuildingsUnderConstruction}, Belegung {string.Join("/", Enumerable.Range(0, 3).Select(g => town.GetOccupancy(towns[i], g)))}");
            Console.WriteLine($"   Werft {(town.Shipyard is null ? "keine" : string.Join("/", town.Shipyard.Levels.Select(l => l?.ToString() ?? "-")) + $" Aufschlag {town.Shipyard.UtilizationMarkup:0.0} MA {town.Shipyard.Employees}")}");
            Console.WriteLine($"   Rat {town.HasCouncil}, Kirche {town.Church}, Garnison {string.Join("/", town.Garrison!.InService)}+{string.Join("/", town.Garrison.InTraining)} von {town.Garrison.ApprovedSize}, Waffen {string.Join("/", town.WeaponsmithStock)} Entermesser {town.CutlassStock}, Fest in {town.CelebrationLeadTimeRaw / 256} Tagen");
            Console.WriteLine($"   Fürst {town.Prince?.Favor} wichtig {town.Prince?.IsRelevant} Waren {string.Join(",", town.Prince?.Goods ?? Array.Empty<GoodId>())} Monate {string.Join(",", town.Prince?.DemandMonths ?? Array.Empty<int>())} Verträge {(town.Prince?.Contracts is null ? "?" : string.Join(" | ", town.Prince.Contracts))}");
            Console.WriteLine($"   Wahl {string.Join(", ", town.ElectionMerchants)} | Ratsherren {string.Join(", ", town.CouncillorNames)} bestochen {string.Join(",", town.CouncillorBribedBy)}, Badhaus {town.GetBuildingCount(BuildingType.PublicBath)}: {(town.BathHouse is null ? "-" : $"{GameTime.FormatArrival(town.BathHouse.NextDrawTimeRaw, world.CurrentTimeRaw)} da: {string.Join(",", town.BathHouse.Councillors)}")} | aufnehmbar {string.Join(", ", town.BorrowOffers)} | vergebbar {string.Join(", ", town.LendOffers)}");
            Console.WriteLine($"   Betriebe {string.Join(" ", (town.Workforce ?? new Dictionary<BusinessId, BusinessWorkforce>()).Where(e => e.Value.OwnCount + e.Value.RivalCount > 0).Select(e => $"{e.Key}: {e.Value.OwnCount}/{e.Value.OwnEmployees}/{e.Value.OwnWorkplaces} {e.Value.RivalCount}/{e.Value.RivalEmployees}/{e.Value.RivalWorkplaces} {e.Value.TownEmployees}"))}");
            foreach (TavernGuest guest in town.TavernGuests)
                Console.WriteLine($"   Kneipe: {guest.Kind} {guest.Name} {guest.Detail}");
        }

        Console.WriteLine($"Schwierigkeit {world.Difficulty}, Kreditrahmen {world.PlayerCredit}");
        foreach (LoanInfo loan in world.Loans ?? Array.Empty<LoanInfo>())
            Console.WriteLine(loan);
        foreach (ShareInfo share in world.Shares ?? Array.Empty<ShareInfo>())
            Console.WriteLine(share);
        foreach (SightedShip ship in world.SightedShips)
            Console.WriteLine(ship);
        foreach (OfficeCosts office in world.PlayerOffices ?? Array.Empty<OfficeCosts>())
            Console.WriteLine($"Kontor {office.Town}: Verwalter Stufe {office.Level}, je Tag {office.ManagerDailyCost}, Vorwoche {office.ManagerLastWeek}, Wachen {office.Guards}, Mietlager {office.RentedLoads}, Vorwoche {office.Ledger.LastWeek} = {office.Ledger.LastWeek.Result}, Mieter {string.Join("/", office.Ledger.Tenants)}, Anweisungen: {string.Join(", ", office.Ledger.Orders.Select(o => $"{o.Good} {(o.Price == 0 ? "-" : o.IsSale ? "V" : "K")}{o.Price} {o.Amount:0.#}{(o.IsReserved ? "!" : "")} von {o.Stock:0} zu {o.AverageCost:0}"))}");
        if (world.PlayerStanding is MerchantStanding standing)
            Console.WriteLine($"Spieler: Firmenwert {standing.CompanyValue}, Laderaum {standing.CargoCapacity}, Matrosenruf {standing.SailorReputation}, Ansehen {string.Join(" ", standing.Reputation.Select(value => value.ToString("0.0")))}, Rang {string.Join(" ", standing.Rank)}");
        foreach (TownNotice notice in world.Notices ?? Array.Empty<TownNotice>())
            Console.WriteLine($"Aushang {notice.Town}: {(notice.IsBonus ? "Lieferprämie" : "Preisgarantie")} {notice.Amount} {notice.Good} zu {notice.UnitPrice}, zusammen {notice.TotalPrice}, bis {GameTime.FormatDate(notice.DeadlineRaw)}");
        Console.WriteLine($"Landesfürst: {string.Join(" | ", world.Towns.Select(town => town.PrinceGoods is null ? "?" : string.Join(",", town.PrinceGoods)))}");
        foreach (ConvoyInfo convoy in world.Convoys)
            Console.WriteLine($"Konvoi {convoy.Id}: Schiffe {string.Join(", ", convoy.ShipIndices)}{(convoy.ExpeditionReturnRaw is uint back ? $", Expedition bis {GameTime.FormatDate(back)}" : "")}");
        foreach (TradeRoute route in world.Routes)
        {
            Console.WriteLine($"Route {route.ShipIndex} {route.ShipName} (Händler {route.MerchantId}) {route.StatusText}, Reparatur: {route.RepairTowns}");
            foreach (RouteStop stop in route.Stops)
                Console.WriteLine($"   {stop.Number}{(stop.IsNext ? ">" : " ")} {stop.Town} [{stop.KindText}] {stop.GoodsText}");
        }
    }

    /// <summary>Legt die bekannten Speicherbereiche als Dateien ab, um sie ohne laufendes Spiel auszuwerten.</summary>
    private static void RunRawDump(string folder, MemoryReader reader, GameReader gameReader)
    {
        if (!reader.TryAttach() || !gameReader.DetectGameWorldAddress(Console.WriteLine))
        {
            Console.Error.WriteLine("Kein laufendes Spiel mit geladenem Spielstand gefunden.");
            return;
        }

        Directory.CreateDirectory(folder);
        long module = reader.ModuleBaseAddress.ToInt64();
        GameBuild build = gameReader.Build;
        long gameWorld = gameReader.GetGameWorldAddress().ToInt64();
        long ships = module + build.ShipsTableRva;
        long tasks = ships - 0x64; // Terminliste, englisch RVA 0x2DD73C
        uint U32(long address) => reader.ReadUInt32((IntPtr)address);
        ushort U16(long address) => reader.ReadUInt16((IntPtr)address);

        var blocks = new (string Name, long Address, int Length)[]
        {
            ("staedte", U32(gameWorld + 0x68), U16(gameWorld + 0x10) * 0x9F8),
            ("kontore", U32(gameWorld + 0x74), U16(gameWorld + 0x08) * 0x44C),
            ("haendler", U32(gameWorld + 0x78), 40 * 0x650),
            ("betriebe", U32(gameWorld + 0x70), 512 * 0x14),
            ("personen", U32(ships), U16(ships + 0xF2) * 0x10),
            ("schiffe", U32(ships + 0x04), U16(ships + 0xF4) * 0x180),
            ("konvois", U32(ships + 0x08), U16(ships + 0xF6) * 0x80),
            ("termine", U32(tasks), U16(tasks + 0x0C) * 0x18)
        };
        var index = new StringBuilder($"modul {module:X}\nwelt {gameWorld:X}\nschiffstabelle {ships:X}\ntermine {tasks:X}\n");
        foreach ((string name, long address, int length) in blocks)
        {
            var bytes = new byte[length];
            bool ok = length > 0 && reader.ReadMemory((IntPtr)address, bytes);
            if (ok)
                File.WriteAllBytes(Path.Combine(folder, name + ".bin"), bytes);
            index.Append($"{name} {address:X} {length:X} {(ok ? "ok" : "fehlt")}\n");
        }

        // Programm samt fester Daten; Lücken bleiben 0.
        var image = new byte[0x800000];
        var page = new byte[0x1000];
        for (int offset = 0; offset < image.Length; offset += page.Length)
        {
            if (reader.ReadMemory((IntPtr)(module + offset), page))
                page.CopyTo(image, offset);
        }
        File.WriteAllBytes(Path.Combine(folder, "programm.bin"), image);

        // Übriger Spielspeicher, damit sich Zeiger (z. B. auf Routen) verfolgen lassen.
        using (var heap = new BinaryWriter(File.Create(Path.Combine(folder, "speicher.bin"))))
        {
            foreach (ProcessMemoryRegion region in reader.ReadPrivateWritableRegions(1024L * 1024 * 1024))
            {
                heap.Write(region.BaseAddress);
                heap.Write((long)region.Data.Length);
                heap.Write(region.Data);
            }
        }

        File.WriteAllText(Path.Combine(folder, "index.txt"), index.ToString());
        Console.Write(index);
    }

    private static void RunCaptainProbe(MemoryReader reader, GameReader gameReader)
    {
        if (!reader.TryAttach() || !gameReader.DetectGameWorldAddress(Console.WriteLine))
        {
            Console.Error.WriteLine("Spielprozess oder GameWorld nicht gefunden.");
            return;
        }

        IntPtr table = (IntPtr)(reader.ModuleBaseAddress.ToInt64() + gameReader.Build.ShipsTableRva);
        byte[] header = reader.ReadBytes(table, 0xF8);
        Console.WriteLine($"Kopf: {Convert.ToHexString(header)}");
        for (int offset = 0x390; offset < 0x3D0; offset += 4)
        {
            uint pointer = reader.ReadUInt32(table + offset);
            var text = new byte[96];
            bool readable = pointer >= 0x00400000 && pointer < 0x80000000 && reader.ReadMemory((IntPtr)pointer, text);
            string shown = readable
                ? new string(Encoding.Latin1.GetString(text).Select(c => c == 0 ? '|' : char.IsControl(c) ? '.' : c).ToArray())
                : "";
            Console.WriteLine($"+0x{offset:X3}: {pointer:X8} {shown}");
        }

        foreach (ShipInfo ship in gameReader.ReadShips(reader.ReadBytes(gameReader.GetGameWorldAddress() + 0x18, 40)))
        {
            if (ship.Captain is CaptainInfo c)
                Console.WriteLine($"{ship.Name} ({ship.MerchantName}): {c.DisplayName}, {c.Age} Jahre, "
                    + $"Handel {CaptainInfo.FormatLevel(c.Trade, true)}, Navigation {CaptainInfo.FormatLevel(c.Navigation, true)}, "
                    + $"Kampf {CaptainInfo.FormatLevel(c.Combat, true)}, Tageslohn {c.DailyWage}, "
                    + $"Matrosen {ship.Sailors}, Wochenlohn {ship.WeeklyWage}");
        }

        foreach (ShipInfo ship in gameReader.ReadShips(Array.Empty<byte>()).Where(s => s.Captain is null && s.WeeklyWage is not null))
            Console.WriteLine($"{ship.Name} ({ship.MerchantName}): ohne Kapitän, Matrosen {ship.Sailors}, Wochenlohn {ship.WeeklyWage}");

        // Gegenrechnung: Warenwert (+0x114) gegen Mengen und Durchschnittspreise (+0xB4).
        uint shipPool = BitConverter.ToUInt32(header, 4);
        foreach (ShipInfo ship in gameReader.ReadShips(Array.Empty<byte>()))
        {
            byte[] s = reader.ReadBytes((IntPtr)(shipPool + ship.Index * 0x180L), 0x180);
            double value = 0;
            for (int good = 0; good < 24; good++)
            {
                int raw = BitConverter.ToInt32(s, 0x54 + good * 4);
                value += raw * (double)BitConverter.ToSingle(s, 0xB4 + good * 4);
            }
            // Die Durchschnittspreise sind gerundet, daher eine kleine Toleranz; ohne Preise führt das Spiel keinen Wert.
            bool matches = ship.CargoValue is null || Math.Abs(value - ship.CargoValue.Value) <= 5 + value * 0.001;
            Console.WriteLine($"Schiffsdaten {ship.Name} [{ship.MerchantId}]: {ship.TypeName} Stufe {ship.UpgradeLevel}, "
                + $"Zustand {ship.ConditionPercent} %, Laderaum {ship.CapacityBarrels}, beladen {ship.LoadedBarrels:0.##}, "
                + $"Warenwert {ship.CargoValue}; gerechnet {value:0} {(matches ? "passt" : "ABWEICHUNG")}");
        }

        gameReader.ReadGameWorld(out _, out _, out uint now, out _, out _, out _);
        Console.WriteLine($"Jetzt {now} {GameTime.FormatDate(now)}");
        byte[] townIds = reader.ReadBytes(gameReader.GetGameWorldAddress() + 0x18, 40);
        foreach (ShipInfo ship in gameReader.ReadShips(townIds))
        {
            // Gegenprobe: Kleine Waffen belegen 5, große 10 Fass, ein Entermesser 0,05; der Rest (+0x11C) sind zusätzliche Matrosen.
            byte[] weights = { 5, 5, 10, 10, 10, 5 };
            double weaponSpace = ship.Weapons.Select((count, weapon) => count * weights[weapon]).Sum() + (ship.Cutlasses ?? 0) * 0.05;
            Console.WriteLine($"Waffen {ship.Name} [{ship.MerchantId}]: {ship.WeaponsText} | Entermesser {ship.Cutlasses} | Mann {ship.Sailors} "
                + $"| Rest {BitConverter.ToInt32(reader.ReadBytes((IntPtr)(shipPool + ship.Index * 0x180L + 0x11C), 4)) / 200.0 - weaponSpace:0.##} "
                + $"| Ankunft {ship.ArrivalText} | {ship.TypeName} {ship.UpgradeLevel}");
            byte[] s = reader.ReadBytes((IntPtr)(shipPool + ship.Index * 0x180L), 0x180);
            string Days(int offset) => $"{(BitConverter.ToInt32(s, offset) - (long)now) / 256.0:0.00}";
            Console.WriteLine($"Zeit {ship.Index}|{ship.Name}|{ship.MerchantId}|{ship.TypeName}{ship.UpgradeLevel}|St {ship.StatusRaw:X2}|44 {Days(0x44)}|48 {Days(0x48)}|4C {Days(0x4C)}"
                + $"|{ship.LastTown}>{ship.DestinationTown}|Route {s[0x36]}|3E {BitConverter.ToInt16(s, 0x3E)}|11C {BitConverter.ToInt32(s, 0x11C) / 200.0}"
                + $"|Mann {ship.Sailors}|Waffen {Convert.ToHexString(s, 0x13C, 24)}|154 {BitConverter.ToInt32(s, 0x154)}");
        }

        // Gegenprobe der Nachnamenliste an den Händlern (Nummer +0x1D, Name über Zeiger +0xE4).
        uint merchants = reader.ReadUInt32(gameReader.GetGameWorldAddress() + 0x78);
        string[] familyNames = Encoding.Latin1
            .GetString(reader.ReadBytes((IntPtr)reader.ReadUInt32(table + 0x3B0), 0x600)).Split('\0');
        for (int i = 0; i < 37; i++)
        {
            byte[] m = reader.ReadBytes((IntPtr)(merchants + i * 0x650L), 0xF0);
            string family = Encoding.Latin1
                .GetString(reader.ReadBytes((IntPtr)BitConverter.ToUInt32(m, 0xE4), 32)).Split('\0')[0];
            Console.WriteLine($"Händler {i}: {family} | Liste[{m[0x1D]}] = {familyNames[m[0x1D]]}");
        }

        uint persons = BitConverter.ToUInt32(header, 0);
        uint shipsBase = BitConverter.ToUInt32(header, 4);
        int shipsCount = BitConverter.ToUInt16(header, 0xF4);
        Console.WriteLine("Nr|Name|+00|Status|Typ0E|10|14|18|3E|40|42|44|46|48|13C|Person");
        for (int i = 0; i < shipsCount; i++)
        {
            byte[] s = reader.ReadBytes((IntPtr)(shipsBase + i * 0x180L), 0x180);
            string name = Encoding.Latin1.GetString(s, 0x160, 32).Split('\0')[0];
            if (name.Length == 0)
                continue;
            ushort U16(int o) => BitConverter.ToUInt16(s, o);
            int I32(int o) => BitConverter.ToInt32(s, o);
            ushort captain = U16(0x42);
            string person = captain == ushort.MaxValue
                ? "-"
                : Convert.ToHexString(reader.ReadBytes((IntPtr)(persons + captain * 16L), 16));
            Console.WriteLine($"{i}|{name}|{s[0]}|{U16(0x134):X2}|{U16(0x0E):X4}|{I32(0x10)}|{I32(0x14)}|{I32(0x18)}"
                + $"|{U16(0x3E):X4}|{U16(0x40):X4}|{captain:X4}|{U16(0x44):X4}|{U16(0x46):X4}|{I32(0x48):X8}|{I32(0x13C)}|{person}");
        }
    }

    private static void RunShipTableRead(
        string? requestedName,
        string? snapshotPath,
        MemoryReader reader,
        GameReader gameReader)
    {
        if (requestedName is not null && string.IsNullOrWhiteSpace(requestedName))
        {
            Console.Error.WriteLine("Bitte gib einen nicht leeren Schiffsnamen an.");
            return;
        }

        if (!reader.TryAttach())
        {
            Console.Error.WriteLine("Kein unterstützter Spielprozess gefunden.");
            return;
        }

        if (!gameReader.DetectGameWorldAddress(Console.WriteLine)
            || !gameReader.ReadGameWorld(
                out _,
                out _,
                out uint gameTimeRaw,
                out ushort townsCount,
                out _,
                out _))
        {
            Console.Error.WriteLine("GameWorld-Adresse oder Spieldaten konnten nicht gelesen werden.");
            return;
        }

        uint shipsTableRva = gameReader.Build.ShipsTableRva;
        const int shipsTableHeaderSize = 0xF8;
        const int shipRecordSize = 0x180;
        const int shipNameOffset = 0x160;
        const int shipNameLength = 32;
        IntPtr shipsTableAddress = (IntPtr)(reader.ModuleBaseAddress.ToInt64() + shipsTableRva);
        byte[] shipsTableHeader = new byte[shipsTableHeaderSize];
        if (!reader.ReadMemory(shipsTableAddress, shipsTableHeader))
        {
            Console.Error.WriteLine($"Schiffstabellenkopf bei 0x{shipsTableAddress.ToInt64():X8} konnte nicht gelesen werden.");
            return;
        }

        uint shipsBaseAddress = BitConverter.ToUInt32(shipsTableHeader, 0x04);
        ushort shipsCount = BitConverter.ToUInt16(shipsTableHeader, 0xF4);
        ushort convoysCount = BitConverter.ToUInt16(shipsTableHeader, 0xF6);
        ulong shipsEndAddress = (ulong)shipsBaseAddress + (ulong)shipsCount * shipRecordSize;
        if (shipsCount > 0
            && (shipsBaseAddress < 0x00400000
                || shipsBaseAddress >= 0x80000000
                || shipsEndAddress > 0x80000000))
        {
            Console.Error.WriteLine($"Ungültiger Schiffspool: Basis 0x{shipsBaseAddress:X8}, Anzahl {shipsCount}.");
            return;
        }

        byte[] townIds = new byte[40];
        if (!reader.ReadMemory(gameReader.GetGameWorldAddress() + 0x18, townIds))
        {
            Console.Error.WriteLine("Stadt-ID-Tabelle konnte nicht gelesen werden.");
            return;
        }

        Console.WriteLine($"Spielprozess: {reader.ProcessName} (PID {reader.ProcessId})");
        Console.WriteLine($"Spielzeit-Rohwert: {gameTimeRaw}");
        Console.WriteLine($"Schiffstabelle: 0x{shipsTableAddress.ToInt64():X8}; Pool: 0x{shipsBaseAddress:X8}");
        Console.WriteLine($"Schiffe: {shipsCount}; Konvois: {convoysCount}");
        Console.WriteLine("Nur lesender Zugriff; zugewiesene .rou-Routen werden in diesem Schritt nicht ausgelesen.");

        if (shipsCount == 0)
        {
            Console.WriteLine("Der Schiffspool ist leer.");
            return;
        }

        byte[] shipData = new byte[checked(shipsCount * shipRecordSize)];
        if (!reader.ReadMemory((IntPtr)shipsBaseAddress, shipData))
        {
            Console.Error.WriteLine($"Schiffspool bei 0x{shipsBaseAddress:X8} konnte nicht vollständig gelesen werden.");
            return;
        }

        int matchCount = 0;
        ShipRecordMemorySnapshot? snapshot = null;
        for (int shipIndex = 0; shipIndex < shipsCount; shipIndex++)
        {
            int recordOffset = shipIndex * shipRecordSize;
            string shipName = Encoding.Latin1
                .GetString(shipData, recordOffset + shipNameOffset, shipNameLength)
                .TrimEnd('\0');
            if (shipName.Length == 0)
                continue;

            if (requestedName is not null
                && !string.Equals(shipName, requestedName.Trim(), StringComparison.OrdinalIgnoreCase))
                continue;

            ushort convoyId = BitConverter.ToUInt16(shipData, recordOffset + 0x08);
            byte destinationTownIndex = shipData[recordOffset + 0x38];
            byte lastTownIndex = shipData[recordOffset + 0x39];
            ushort status = BitConverter.ToUInt16(shipData, recordOffset + 0x134);
            IntPtr shipAddress = (IntPtr)(shipsBaseAddress + (long)recordOffset);
            byte[] shipRecordData = shipData.AsSpan(recordOffset, shipRecordSize).ToArray();

            matchCount++;
            snapshot = new ShipRecordMemorySnapshot(
                reader.ProcessName ?? "Unbekannt",
                reader.ProcessId ?? -1,
                reader.ModuleBaseAddress.ToInt64(),
                shipsTableAddress.ToInt64(),
                shipsBaseAddress,
                (ushort)shipIndex,
                shipAddress.ToInt64(),
                shipName,
                gameTimeRaw,
                DateTimeOffset.UtcNow,
                shipRecordData);
            Console.WriteLine();
            Console.WriteLine($"Schiff: {shipName}");
            Console.WriteLine($"  Index: {shipIndex}; Adresse: 0x{shipAddress.ToInt64():X8}");
            Console.WriteLine($"  Konvoi-ID: {convoyId} (0x{convoyId:X4})");
            Console.WriteLine($"  Zielhafen: {FormatShipTown(destinationTownIndex, townsCount, townIds)}");
            Console.WriteLine($"  Letzter Hafen: {FormatShipTown(lastTownIndex, townsCount, townIds)}");
            string statusText = GameDefinitions.TryGetShipStatusName(status, out string knownStatus)
                ? $"{knownStatus} (0x{status:X4})"
                : $"0x{status:X4}";
            Console.WriteLine($"  Status: {statusText}");
        }

        if (matchCount == 0)
        {
            if (requestedName is null)
                Console.WriteLine("Im Schiffspool wurden keine benannten Schiffe gefunden.");
            else
                Console.Error.WriteLine($"Kein Schiff mit dem exakten Namen „{requestedName.Trim()}“ im Schiffspool gefunden. Mit --ship-list alle Namen anzeigen.");
            return;
        }

        Console.WriteLine();
        Console.WriteLine($"Gefundene Schiffe: {matchCount}.");
        if (snapshotPath is not null)
        {
            if (matchCount != 1 || snapshot is null)
            {
                Console.Error.WriteLine("Ein Schiffdatensatz-Snapshot wird nur bei genau einem exakten Namensfund erstellt.");
                return;
            }

            string outputPath = Path.GetFullPath(snapshotPath);
            string? outputDirectory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDirectory))
                Directory.CreateDirectory(outputDirectory);
            File.WriteAllText(outputPath, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
            Console.WriteLine($"Nur lesender Schiffdatensatz-Snapshot erstellt: {outputPath}");
            Console.WriteLine("Gespeichert wurden nur die 0x180 Bytes des gefundenen Schiffsdatensatzes.");
        }
    }

    private static void RunShipRecordDiff(string[] args)
    {
        ShipRecordMemorySnapshot? before =
            JsonSerializer.Deserialize<ShipRecordMemorySnapshot>(File.ReadAllText(args[1]));
        ShipRecordMemorySnapshot? after =
            JsonSerializer.Deserialize<ShipRecordMemorySnapshot>(File.ReadAllText(args[2]));
        if (before is null || after is null)
        {
            Console.Error.WriteLine("Ein Schiffdatensatz-Snapshot ist leer oder ungültig.");
            return;
        }

        if (before.ProcessId != after.ProcessId
            || before.ModuleBaseAddress != after.ModuleBaseAddress
            || before.ShipTableAddress != after.ShipTableAddress
            || before.ShipPoolBaseAddress != after.ShipPoolBaseAddress
            || before.ShipIndex != after.ShipIndex
            || before.ShipAddress != after.ShipAddress
            || !string.Equals(before.ShipName, after.ShipName, StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine("Die Schiffdatensatz-Snapshots beziehen sich nicht auf dasselbe Schiff in derselben Prozessinstanz.");
            return;
        }

        if (before.RecordData.Length != 0x180 || after.RecordData.Length != 0x180)
        {
            Console.Error.WriteLine("Ein Snapshot enthält keinen vollständigen 0x180-Byte-Schiffdatensatz.");
            return;
        }

        Console.WriteLine(
            $"Schiff „{before.ShipName}“, Index {before.ShipIndex}: " +
            $"GameTimeRaw {before.GameTimeRaw} → {after.GameTimeRaw}");
        Console.WriteLine(
            $"Aufnahmen: {before.CapturedAtUtc:O} → {after.CapturedAtUtc:O}");

        int changedByteCount = 0;
        int rangeCount = 0;
        int offset = 0;
        while (offset < before.RecordData.Length)
        {
            if (before.RecordData[offset] == after.RecordData[offset])
            {
                offset++;
                continue;
            }

            int start = offset;
            while (offset < before.RecordData.Length
                && before.RecordData[offset] != after.RecordData[offset])
            {
                changedByteCount++;
                offset++;
            }

            rangeCount++;
            int length = offset - start;
            Console.WriteLine(
                $"  +0x{start:X3}: " +
                $"{Convert.ToHexString(before.RecordData.AsSpan(start, length))} -> " +
                $"{Convert.ToHexString(after.RecordData.AsSpan(start, length))}");
        }

        Console.WriteLine($"Geänderte Bytes: {changedByteCount} in {rangeCount} Bereichen.");
        Console.WriteLine("Auch Änderungen in diesem Datensatz sind erst nach Wiederholung einem Feld zuzuordnen.");
    }

    private static string FormatShipTown(byte townIndex, ushort townsCount, byte[] townIds)
    {
        if (townIndex == byte.MaxValue)
            return "keiner (0xFF)";
        if (townIndex >= townsCount || townIndex >= townIds.Length)
            return $"ungültiger Index {townIndex}";

        byte townId = townIds[townIndex];
        string townName = townId < 40 && GameDefinitions.TownNamesDe.TryGetValue((TownId)townId, out string? name)
            ? name
            : $"unbekannte Stadt-ID {townId}";
        return $"{townName} (Index {townIndex}, ID {townId})";
    }

    private static void RunShipRouteProbe(string[] args, MemoryReader reader, GameReader gameReader)
    {
        string routeLabel = args[1].Trim();
        if (routeLabel.Length == 0)
        {
            Console.Error.WriteLine("Bitte gib die im Spiel zugewiesene Route als Bezeichnung an.");
            return;
        }

        if (!reader.TryAttach())
        {
            Console.Error.WriteLine("Kein unterstützter Spielprozess gefunden.");
            return;
        }

        if (!gameReader.DetectGameWorldAddress(Console.WriteLine)
            || !gameReader.ReadGameWorld(
                out byte day,
                out byte month,
                out uint gameTimeRaw,
                out _,
                out _,
                out _))
        {
            Console.Error.WriteLine("GameWorld-Adresse oder Spieldaten konnten nicht gelesen werden.");
            return;
        }

        IntPtr gameWorldAddress = gameReader.GetGameWorldAddress();
        uint merchantsBase = reader.ReadUInt32(gameWorldAddress + 0x78);
        if (merchantsBase < 0x00400000 || merchantsBase >= 0x80000000)
        {
            Console.Error.WriteLine($"Ungültiger Händler-Arrayzeiger: 0x{merchantsBase:X8}");
            return;
        }

        int playerMerchantIndex = reader.ReadInt32(
            reader.ModuleBaseAddress + (int)gameReader.Build.OperationsRva + 0x924);
        if (playerMerchantIndex < 0 || playerMerchantIndex > ushort.MaxValue)
        {
            Console.Error.WriteLine($"Ungültiger Spieler-Händlerindex: {playerMerchantIndex}");
            return;
        }

        const int merchantDataLength = 0x10000;
        byte[] merchantData = new byte[merchantDataLength];
        if (!reader.ReadMemory((IntPtr)merchantsBase, merchantData))
        {
            Console.Error.WriteLine("Die ersten 64 KiB des Händlerbereichs konnten nicht gelesen werden.");
            return;
        }

        const long maxWritableMemoryBytes = 128L * 1024 * 1024;
        Console.WriteLine($"Lese private beschreibbare Speicherbereiche (Limit: {maxWritableMemoryBytes / 1048576} MiB)...");
        List<ProcessMemoryRegion> privateWritableRegions;
        try
        {
            privateWritableRegions = reader.ReadPrivateWritableRegions(maxWritableMemoryBytes);
        }
        catch (Exception ex) when (ex is IOException
            or InvalidOperationException
            or PlatformNotSupportedException
            or System.ComponentModel.Win32Exception
            or OverflowException)
        {
            Console.Error.WriteLine($"Beschreibbare private Speicherbereiche konnten nicht vollständig erfasst werden: {ex.Message}");
            return;
        }

        var writableRegionSnapshots = new List<ShipRouteWritableMemoryRegion>(privateWritableRegions.Count);
        long writableMemoryLength = 0;
        long compressedMemoryLength = 0;
        foreach (ProcessMemoryRegion region in privateWritableRegions)
        {
            byte[] compressedData = CompressMemoryRegion(region.Data);
            writableRegionSnapshots.Add(
                new ShipRouteWritableMemoryRegion(region.BaseAddress, region.Data.Length, compressedData));
            writableMemoryLength += region.Data.Length;
            compressedMemoryLength += compressedData.Length;
        }

        privateWritableRegions.Clear();

        string outputPath = Path.GetFullPath(args[2]);
        string? outputDirectory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(outputDirectory))
            Directory.CreateDirectory(outputDirectory);

        var snapshot = new ShipRouteMemorySnapshot(
            routeLabel,
            reader.ProcessName ?? "Unbekannt",
            reader.ProcessId ?? -1,
            reader.ModuleBaseAddress.ToInt64(),
            gameWorldAddress.ToInt64(),
            merchantsBase,
            playerMerchantIndex,
            day,
            month,
            gameTimeRaw,
            DateTimeOffset.UtcNow,
            merchantData,
            writableRegionSnapshots.ToArray());
        File.WriteAllText(outputPath, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions
        {
            WriteIndented = true
        }));

        Console.WriteLine("Nur lesender Speicher-Snapshot erstellt.");
        Console.WriteLine($"Prozess: {snapshot.ProcessName} (PID {snapshot.ProcessId})");
        Console.WriteLine($"Route laut Benutzerangabe: {snapshot.RouteLabel}");
        Console.WriteLine($"Spieltag: {day:00}.{month:00} · Händlerindex Spieler: {playerMerchantIndex}");
        Console.WriteLine($"Händlerarray-Anfang: 0x{merchantsBase:X8}; erster Ausschnitt: +0x{merchantDataLength:X}");
        Console.WriteLine(
            $"Private beschreibbare Bereiche: {writableRegionSnapshots.Count}, " +
            $"{writableMemoryLength:N0} Bytes unkomprimiert / {compressedMemoryLength:N0} Bytes komprimiert.");
        Console.WriteLine($"Datei: {outputPath}");
        Console.WriteLine("Hinweis: Die Speicherbereiche sind Kandidaten und keine bestätigte Schiffsstruktur.");
    }

    private static byte[] CompressMemoryRegion(byte[] data)
    {
        using var output = new MemoryStream();
        using (var compressor = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
            compressor.Write(data);
        return output.ToArray();
    }

    private static void RunShipRouteDiff(string[] args)
    {
        ShipRouteMemorySnapshot? before =
            JsonSerializer.Deserialize<ShipRouteMemorySnapshot>(File.ReadAllText(args[1]));
        ShipRouteMemorySnapshot? after =
            JsonSerializer.Deserialize<ShipRouteMemorySnapshot>(File.ReadAllText(args[2]));
        if (before is null || after is null)
        {
            Console.Error.WriteLine("Ein Snapshot ist leer oder ungültig.");
            return;
        }

        if (before.ProcessId != after.ProcessId
            || before.ModuleBaseAddress != after.ModuleBaseAddress
            || before.GameWorldAddress != after.GameWorldAddress
            || before.MerchantsBaseAddress != after.MerchantsBaseAddress)
        {
            Console.Error.WriteLine("Die Snapshots stammen nicht aus derselben Prozess- und Speicherinstanz.");
            return;
        }

        if (before.MerchantData.Length != after.MerchantData.Length)
        {
            Console.Error.WriteLine("Die Snapshots enthalten unterschiedlich große Speicherbereiche.");
            return;
        }

        Console.WriteLine(
            $"Vergleich: „{before.RouteLabel}“ ({before.CapturedAtUtc:O}) → " +
            $"„{after.RouteLabel}“ ({after.CapturedAtUtc:O})");

        int changedByteCount = 0;
        int printedRanges = 0;
        int offset = 0;
        while (offset < before.MerchantData.Length)
        {
            if (before.MerchantData[offset] == after.MerchantData[offset])
            {
                offset++;
                continue;
            }

            int start = offset;
            while (offset < before.MerchantData.Length
                && before.MerchantData[offset] != after.MerchantData[offset])
            {
                changedByteCount++;
                offset++;
            }

            printedRanges++;
            if (printedRanges <= 100)
            {
                int length = offset - start;
                Console.WriteLine(
                    $"  +0x{start:X4}: " +
                    $"{Convert.ToHexString(before.MerchantData.AsSpan(start, length))} -> " +
                    $"{Convert.ToHexString(after.MerchantData.AsSpan(start, length))}");
            }
        }

        Console.WriteLine($"Geänderte Bytes: {changedByteCount} in {printedRanges} Bereichen.");
        if (printedRanges > 100)
            Console.WriteLine($"Weitere Bereiche ausgelassen: {printedRanges - 100}.");
        Console.WriteLine("Änderungen zeigen noch keine bestätigte Schiff- oder Routenzuordnung.");
    }

    private static void RunShipRouteCycleDiff(string[] args)
    {
        ShipRouteMemorySnapshot? first =
            JsonSerializer.Deserialize<ShipRouteMemorySnapshot>(File.ReadAllText(args[1]));
        ShipRouteMemorySnapshot? middle =
            JsonSerializer.Deserialize<ShipRouteMemorySnapshot>(File.ReadAllText(args[2]));
        ShipRouteMemorySnapshot? last =
            JsonSerializer.Deserialize<ShipRouteMemorySnapshot>(File.ReadAllText(args[3]));
        if (first is null || middle is null || last is null)
        {
            Console.Error.WriteLine("Ein Snapshot ist leer oder ungültig.");
            return;
        }

        if (!AreCompatibleSnapshots(first, middle) || !AreCompatibleSnapshots(first, last))
        {
            Console.Error.WriteLine("Die Snapshots stammen nicht aus derselben Prozess- und Speicherinstanz.");
            return;
        }

        if (first.MerchantData.Length != middle.MerchantData.Length
            || first.MerchantData.Length != last.MerchantData.Length)
        {
            Console.Error.WriteLine("Die Snapshots enthalten unterschiedlich große Speicherbereiche.");
            return;
        }

        Console.WriteLine(
            $"A–B–A: „{first.RouteLabel}“ ({first.GameTimeRaw}) → " +
            $"„{middle.RouteLabel}“ ({middle.GameTimeRaw}) → " +
            $"„{last.RouteLabel}“ ({last.GameTimeRaw})");

        int candidateCount = 0;
        for (int offset = 0; offset < first.MerchantData.Length; offset++)
        {
            byte firstValue = first.MerchantData[offset];
            byte middleValue = middle.MerchantData[offset];
            if (firstValue != last.MerchantData[offset] || firstValue == middleValue)
                continue;

            candidateCount++;
            if (candidateCount <= 200)
                Console.WriteLine($"  Händlerarray +0x{offset:X4}: {firstValue:X2} -> {middleValue:X2} -> {last.MerchantData[offset]:X2}");
        }

        Console.WriteLine($"Stabile A–B–A-Kandidaten: {candidateCount} Byte(s).");
        Console.WriteLine("Kandidaten sind noch keine bestätigten Schiffs- oder Routenzuordnungen.");
        if (candidateCount > 200)
            Console.WriteLine($"Weitere Kandidaten ausgelassen: {candidateCount - 200}.");
    }

    private static void RunShipRouteQuadDiff(string[] args)
    {
        RunShipRouteQuadDiff(args, includeControl: false);
    }

    private static void RunShipRouteQuadControlDiff(string[] args)
    {
        RunShipRouteQuadDiff(args, includeControl: true);
    }

    private static void RunShipRouteQuadDiff(string[] args, bool includeControl)
    {
        ShipRouteMemorySnapshot?[] snapshots = args.Skip(1)
            .Select(path => JsonSerializer.Deserialize<ShipRouteMemorySnapshot>(File.ReadAllText(path)))
            .ToArray();
        if (snapshots.Any(snapshot => snapshot is null))
        {
            Console.Error.WriteLine("Ein Snapshot ist leer oder ungültig.");
            return;
        }

        ShipRouteMemorySnapshot[] completeSnapshots = snapshots
            .Select(snapshot => snapshot!)
            .ToArray();
        if (completeSnapshots.Skip(1).Any(snapshot => !AreCompatibleSnapshots(completeSnapshots[0], snapshot)))
        {
            Console.Error.WriteLine("Die Snapshots stammen nicht aus derselben Prozess- und Speicherinstanz.");
            return;
        }

        ShipRouteMemorySnapshot first = completeSnapshots[0];
        ShipRouteMemorySnapshot second = completeSnapshots[1];
        ShipRouteMemorySnapshot third = completeSnapshots[2];
        ShipRouteMemorySnapshot fourth = completeSnapshots[3];
        bool labelsMatch =
            string.Equals(first.RouteLabel, third.RouteLabel, StringComparison.OrdinalIgnoreCase)
            && string.Equals(second.RouteLabel, fourth.RouteLabel, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(first.RouteLabel, second.RouteLabel, StringComparison.OrdinalIgnoreCase);
        if (!labelsMatch)
        {
            Console.Error.WriteLine("Die Snapshot-Bezeichnungen müssen derselben A–B–A–B-Reihenfolge entsprechen.");
            return;
        }

        if (includeControl)
        {
            string controlRouteLabel = completeSnapshots[4].RouteLabel;
            bool controlLabelsMatch = string.Equals(
                    controlRouteLabel,
                    first.RouteLabel,
                    StringComparison.OrdinalIgnoreCase)
                && completeSnapshots.Skip(5).All(snapshot => string.Equals(
                    snapshot.RouteLabel,
                    controlRouteLabel,
                    StringComparison.OrdinalIgnoreCase));
            if (!controlLabelsMatch)
            {
                Console.Error.WriteLine("Die vier Kontroll-Snapshots müssen alle dieselbe Route wie die A-Aufnahmen angeben.");
                return;
            }
        }

        if (completeSnapshots.Any(snapshot => snapshot.WritableMemoryRegions is not { Length: > 0 }))
        {
            Console.Error.WriteLine("Mindestens ein Snapshot enthält keine beschreibbaren privaten Speicherbereiche.");
            return;
        }

        Dictionary<long, ShipRouteWritableMemoryRegion>[] regionMaps = completeSnapshots
            .Select(CreateWritableRegionMap)
            .ToArray();

        Console.WriteLine(
            $"A–B–A–B: „{first.RouteLabel}“ ({first.GameTimeRaw}) → " +
            $"„{second.RouteLabel}“ ({second.GameTimeRaw}) → " +
            $"„{third.RouteLabel}“ ({third.GameTimeRaw}) → " +
            $"„{fourth.RouteLabel}“ ({fourth.GameTimeRaw})");
        if (includeControl)
        {
            Console.WriteLine(
                $"Kontrolle ohne Routenwechsel: „{completeSnapshots[4].RouteLabel}“ " +
                $"({completeSnapshots[4].GameTimeRaw} … {completeSnapshots[7].GameTimeRaw})");
        }

        int commonRegionCount = 0;
        int skippedRegionCount = 0;
        int candidateCount = 0;
        int controlStableCandidateCount = 0;
        int printedCandidateCount = 0;
        foreach (ShipRouteWritableMemoryRegion firstRegion in completeSnapshots[0].WritableMemoryRegions!)
        {
            var matchingRegions = new ShipRouteWritableMemoryRegion[completeSnapshots.Length];
            matchingRegions[0] = firstRegion;
            bool hasMatchingRegion = true;
            for (int snapshotIndex = 1; snapshotIndex < completeSnapshots.Length; snapshotIndex++)
            {
                if (!regionMaps[snapshotIndex].TryGetValue(
                        firstRegion.BaseAddress,
                        out ShipRouteWritableMemoryRegion? matchingRegion)
                    || firstRegion.DataLength != matchingRegion.DataLength)
                {
                    hasMatchingRegion = false;
                    break;
                }

                matchingRegions[snapshotIndex] = matchingRegion;
            }

            if (!hasMatchingRegion)
            {
                skippedRegionCount++;
                continue;
            }

            commonRegionCount++;
            byte[][] regionData = matchingRegions
                .Select(DecompressMemoryRegion)
                .ToArray();
            for (int offset = 0; offset < regionData[0].Length; offset++)
            {
                byte firstValue = regionData[0][offset];
                byte secondValue = regionData[1][offset];
                if (firstValue != regionData[2][offset]
                    || secondValue != regionData[3][offset]
                    || firstValue == secondValue)
                    continue;

                candidateCount++;
                if (includeControl && Enumerable.Range(5, 3)
                    .Any(index => regionData[index][offset] != regionData[4][offset]))
                    continue;

                controlStableCandidateCount++;
                if (printedCandidateCount >= 500)
                    continue;

                long absoluteAddress = firstRegion.BaseAddress + offset;
                string location = absoluteAddress >= first.MerchantsBaseAddress
                    && absoluteAddress < first.MerchantsBaseAddress + first.MerchantData.Length
                    ? $" (Händler +0x{absoluteAddress - first.MerchantsBaseAddress:X})"
                    : string.Empty;
                Console.WriteLine(
                    $"  0x{absoluteAddress:X8}: {firstValue:X2} → {secondValue:X2} → " +
                    $"{regionData[2][offset]:X2} → {regionData[3][offset]:X2}{location}");
                printedCandidateCount++;
            }
        }

        if (includeControl)
        {
            Console.WriteLine($"A–B–A–B-Kandidaten vor Kontrollfilter: {candidateCount} Byte(s).");
            Console.WriteLine(
                $"Nach Kontrollfilter (Kontrolle über vier Aufnahmen unverändert): " +
                $"{controlStableCandidateCount} Byte(s) in {commonRegionCount} gemeinsamen Bereichen.");
            Console.WriteLine(
                $"Ausgeschlossen, weil das Byte auch ohne Routenwechsel schwankte: " +
                $"{candidateCount - controlStableCandidateCount}.");
        }
        else
        {
            Console.WriteLine(
                $"Stabile A–B–A–B-Kandidaten: {candidateCount} Byte(s) in {commonRegionCount} gemeinsamen Bereichen.");
        }

        if (skippedRegionCount > 0)
            Console.WriteLine($"Nicht in allen Snapshots identische Speicherbereiche übersprungen: {skippedRegionCount}.");
        if (controlStableCandidateCount > printedCandidateCount)
            Console.WriteLine($"Weitere Kandidaten ausgelassen: {controlStableCandidateCount - printedCandidateCount}.");
        Console.WriteLine("Kandidaten sind noch keine bestätigten Schiffs- oder Routenzuordnungen.");
    }

    private static Dictionary<long, ShipRouteWritableMemoryRegion> CreateWritableRegionMap(
        ShipRouteMemorySnapshot snapshot)
    {
        const long maxSnapshotBytes = 128L * 1024 * 1024;
        var regions = new Dictionary<long, ShipRouteWritableMemoryRegion>();
        long totalBytes = 0;
        foreach (ShipRouteWritableMemoryRegion region in snapshot.WritableMemoryRegions!)
        {
            if (region.DataLength <= 0
                || region.DataLength > maxSnapshotBytes
                || region.BaseAddress < 0
                || region.BaseAddress > 0x1_0000_0000L - region.DataLength
                || region.CompressedData.Length == 0)
            {
                throw new InvalidDataException($"Ungültiger oder doppelter Speicherbereich in Snapshot von „{snapshot.RouteLabel}“.");
            }

            totalBytes += region.DataLength;
            if (totalBytes > maxSnapshotBytes || !regions.TryAdd(region.BaseAddress, region))
                throw new InvalidDataException($"Ungültiger oder doppelter Speicherbereich in Snapshot von „{snapshot.RouteLabel}“.");
        }

        return regions;
    }

    private static byte[] DecompressMemoryRegion(ShipRouteWritableMemoryRegion region)
    {
        using var input = new MemoryStream(region.CompressedData);
        using var decompressor = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream(region.DataLength);
        decompressor.CopyTo(output);
        if (output.Length != region.DataLength)
            throw new InvalidDataException($"Dekomprimierte Speicherregion bei 0x{region.BaseAddress:X8} hat eine unerwartete Größe.");
        return output.ToArray();
    }

    private static bool AreCompatibleSnapshots(
        ShipRouteMemorySnapshot first,
        ShipRouteMemorySnapshot second) =>
        first.ProcessId == second.ProcessId
        && first.ModuleBaseAddress == second.ModuleBaseAddress
        && first.GameWorldAddress == second.GameWorldAddress
        && first.MerchantsBaseAddress == second.MerchantsBaseAddress;

    private static void RunMerchantListRead(MemoryReader reader, GameReader gameReader)
    {
        if (!reader.TryAttach())
        {
            Console.Error.WriteLine("Kein unterstützter Spielprozess gefunden.");
            return;
        }

        if (!gameReader.DetectGameWorldAddress(Console.WriteLine)
            || !gameReader.ReadGameWorld(out _, out _, out uint gameTimeRaw, out ushort townsCount, out _, out _))
        {
            Console.Error.WriteLine("GameWorld-Adresse konnte nicht gelesen werden.");
            return;
        }

        if (townsCount == 0)
        {
            Console.Error.WriteLine("Keine Stadtdaten verfügbar (Spielstand geladen?).");
            return;
        }

        byte[] townIds = gameReader.ReadTownIds();
        List<MerchantInfo> merchants = gameReader.ReadMerchantList(townIds);
        if (merchants.Count == 0)
        {
            Console.Error.WriteLine("Keine validierten Händler gefunden.");
            return;
        }

        Console.WriteLine($"Spielprozess: {reader.ProcessName} (PID {reader.ProcessId})");
        Console.WriteLine("HÄNDLER (merchant-Struct, 0x650 Bytes; Namen über +0xE4/+0xE8)");
        Console.WriteLine($"{"ID",4} | {"Name",-32} | {"Heimatstadt",-16} | {"Spieler",-6} | {"Geldbestand",14}");
        Console.WriteLine(new string('-', 84));

        foreach (MerchantInfo merchant in merchants.OrderBy(m => m.Index))
        {
            string money = merchant.Money is int amount
                ? amount.ToString("N0", CultureInfo.CurrentCulture)
                : "Lesefehler";
            Console.WriteLine(
                $"{merchant.Index,4} | {merchant.Name,-32} | {merchant.Hometown,-16} | {(merchant.IsPlayer ? "ja" : "nein"),-6} | {money,14}");
        }

        if (merchants.FirstOrDefault(m => m.IsPlayer) is MerchantInfo player)
        {
            Console.WriteLine($"\nSpieler geboren am {GameTime.FormatBirth(player.BirthTimeRaw, gameTimeRaw)}");
            Console.WriteLine(player.SpouseBirthTimeRaw is uint spouseBirth
                ? $"Ehepartner: {player.SpouseName ?? "Name nicht lesbar"}, geboren am {GameTime.FormatBirth(spouseBirth, gameTimeRaw)} · aus {player.SpouseHometown} · Hochzeit: {(player.WeddingTimeRaw is uint wedding ? GameTime.FormatDate(wedding) : "nicht lesbar")}"
                : "Ehepartner: keiner");
            Console.WriteLine($"Kinder: {player.ChildrenCount}");
            foreach (ChildInfo child in player.Children ?? new List<ChildInfo>())
                Console.WriteLine($"  {child.Format(gameTimeRaw)}");
            if (player.Children is null)
                Console.WriteLine("  Kinderdaten nicht lesbar");
        }

        Console.WriteLine("\nFAMILIEN ALLER HÄNDLER");
        foreach (MerchantInfo merchant in merchants)
        {
            Console.WriteLine(
                $"{merchant.Index,4} {merchant.Name,-24} geboren am {GameTime.FormatBirth(merchant.BirthTimeRaw, gameTimeRaw)} | " +
                (merchant.SpouseBirthTimeRaw is null ? "unverheiratet" : $"{merchant.SpouseName} aus {merchant.SpouseHometown}") +
                $" | Kinder {merchant.ChildrenCount}");
        }

        PrintOfficeCrossCheck(merchants, reader, gameReader);
    }

    /// <summary>
    /// Vergleicht die Kontore je Händler auf zwei Wegen: über die Stadtkette (Town +0x784,
    /// Office +0x2CA) und über die Händlerkette (Merchant +0x0C, Office +0x2C8). Rein lesend.
    /// </summary>
    private static void PrintOfficeCrossCheck(
        IReadOnlyList<MerchantInfo> merchants, MemoryReader reader, GameReader gameReader)
    {
        const int officeSize = 0x44C;
        const int merchantSize = 0x650;

        IntPtr world = gameReader.GetGameWorldAddress();
        ushort officesCount = reader.ReadUInt16(world + 0x08);
        uint officesBase = reader.ReadUInt32(world + 0x74);
        uint merchantsBase = reader.ReadUInt32(world + 0x78);
        List<TownSnapshot> towns = gameReader.ReadAllTowns();
        var offices = new byte[officesCount * officeSize];
        if (towns.Count == 0 || officesCount == 0 || !reader.ReadMemory((IntPtr)officesBase, offices))
        {
            Console.Error.WriteLine("Kontordaten konnten nicht gelesen werden.");
            return;
        }

        ushort OfficeField(int office, int offset) => BitConverter.ToUInt16(offices, office * officeSize + offset);
        bool cycleFound = false;
        List<ushort> FollowChain(ushort first, int nextOffset)
        {
            var chain = new List<ushort>();
            for (ushort office = first; office != ushort.MaxValue; office = OfficeField(office, nextOffset))
            {
                if (office >= officesCount || chain.Contains(office))
                {
                    cycleFound = true;
                    break;
                }
                chain.Add(office);
            }
            return chain;
        }

        var townByOffice = new Dictionary<ushort, string>();
        int officesInSeveralTowns = 0;
        foreach (TownSnapshot town in towns)
        {
            foreach (ushort office in FollowChain(reader.ReadUInt16(town.Address + 0x784), 0x2CA))
            {
                if (!townByOffice.TryAdd(office, town.NameDe))
                    officesInSeveralTowns++;
            }
        }

        Console.WriteLine("\nKONTORE (Händlerkette; Abweichungen zur Stadtkette sind markiert)");
        var reachedByMerchant = new HashSet<ushort>();
        int differences = 0;
        foreach (MerchantInfo merchant in merchants.OrderBy(m => m.Index))
        {
            ushort firstOffice = reader.ReadUInt16((IntPtr)(merchantsBase + (long)merchant.Index * merchantSize + 0x0C));
            List<ushort> chain = FollowChain(firstOffice, 0x2C8);
            reachedByMerchant.UnionWith(chain);
            bool matches = chain.All(office => OfficeField(office, 0x2C4) == merchant.Index)
                && chain.ToHashSet().SetEquals(
                    townByOffice.Keys.Where(office => OfficeField(office, 0x2C4) == merchant.Index));
            if (!matches)
                differences++;

            string townNames = string.Join(", ", chain
                .Select(office => townByOffice.GetValueOrDefault(office, $"? (Kontor {office})"))
                .OrderBy(name => name, StringComparer.CurrentCulture));
            Console.WriteLine($"{merchant.Index,4} | {merchant.Name,-24} | {chain.Count,2} | {townNames}{(merchant.HasVisibleOffices ? "" : "  (im Spiel nicht sichtbar)")}{(matches ? "" : "  ABWEICHUNG")}");
        }

        Console.WriteLine(
            $"\nKontorplätze: {officesCount}, davon vergeben: {gameReader.CountUsedOffices()?.ToString() ?? "nicht lesbar"}, über Städte: {townByOffice.Count}, " +
            $"über gelistete Händler: {reachedByMerchant.Count}, davon im Spiel sichtbar: " +
            merchants.Where(merchant => merchant.HasVisibleOffices).Sum(merchant => merchant.OfficeTowns.Count));
        Console.WriteLine(
            $"Händler mit Abweichung: {differences}, Kontore in mehreren Städten: {officesInSeveralTowns}, " +
            $"fehlerhafte Ketten: {(cycleFound ? "ja" : "nein")}");
        for (ushort office = 0; office < officesCount; office++)
        {
            if (OfficeField(office, 0x2C4) != ushort.MaxValue && !reachedByMerchant.Contains(office))
            {
                Console.WriteLine(
                    $"  Ohne gelisteten Händler: Kontor {office}, Besitzer-ID {OfficeField(office, 0x2C4)}, " +
                    $"Stadt {townByOffice.GetValueOrDefault(office, "?")}");
            }
        }
    }

    /// <summary>
    /// Gibt die Facility-Einträge (Town +0x840) roh aus, markiert mehrfach vorkommende Typen
    /// und stellt die Fisch- und Tranwerte je Stadt gegenüber. Rein lesend.
    /// </summary>
    private static void RunFacilityProbe(string? townFilter, MemoryReader reader, GameReader gameReader)
    {
        const int facilitiesOffset = 0x840;
        const int recordSize = 0x10;
        const int usedRecordCount = 21;  // von GameReader ausgewertet
        const int probeRecordCount = 27; // bis Town +0x9F0, noch innerhalb der Stadtstruktur (0x9F8)

        if (!reader.TryAttach())
        {
            Console.Error.WriteLine("Kein unterstützter Spielprozess gefunden.");
            return;
        }

        if (!gameReader.DetectGameWorldAddress(Console.WriteLine)
            || !gameReader.ReadGameWorld(out byte day, out byte month, out _, out _, out _, out _))
        {
            Console.Error.WriteLine("GameWorld-Adresse oder Stadtdaten konnten nicht gelesen werden.");
            return;
        }

        List<TownSnapshot> towns = gameReader.ReadAllTowns()
            .Where(town => townFilter is null
                || town.NameDe.Equals(townFilter, StringComparison.OrdinalIgnoreCase)
                || town.Id.ToString().Equals(townFilter, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (towns.Count == 0)
        {
            Console.Error.WriteLine(townFilter is null
                ? "Es wurden keine Städte ausgelesen."
                : $"Stadt '{townFilter}' wurde auf der Karte nicht gefunden.");
            return;
        }

        Console.WriteLine($"Spielprozess: {reader.ProcessName} (PID {reader.ProcessId})");
        Console.WriteLine($"Spieltag: {day:00}.{month:00}");

        var summary = new List<string>();
        foreach (TownSnapshot town in towns)
        {
            Console.WriteLine($"\n{town.NameDe} (0x{town.Address.ToInt64():X8})");
            var data = new byte[probeRecordCount * recordSize];
            if (!reader.ReadMemory(town.Address + facilitiesOffset, data))
            {
                Console.WriteLine("  Lesefehler");
                summary.Add($"{town.NameDe,-14} | Lesefehler");
                continue;
            }

            byte TypeAt(int index) => data[index * recordSize + 0x06];
            short ProductivityAt(int index) => BitConverter.ToInt16(data, index * recordSize + 0x08);

            Dictionary<byte, int> typeCounts = Enumerable.Range(0, usedRecordCount)
                .GroupBy(TypeAt)
                .ToDictionary(group => group.Key, group => group.Count());

            for (int i = 0; i < probeRecordCount; i++)
            {
                byte type = TypeAt(i);
                string name = Enum.IsDefined((BusinessId)type) ? GetBusinessName((BusinessId)type) : "?";
                string note = i >= usedRecordCount
                    ? "  (nicht ausgewertet)"
                    : typeCounts[type] > 1 ? "  DUPLIKAT" : string.Empty;
                Console.WriteLine(
                    $"  {i,2} | Typ 0x{type:X2} {name,-15} | +0x08 = {ProductivityAt(i),6} | " +
                    $"{Convert.ToHexString(data, i * recordSize, recordSize)}{note}");
            }

            string fisherValues = string.Join("/", Enumerable.Range(0, usedRecordCount)
                .Where(i => TypeAt(i) == (byte)BusinessId.FishermansHouse)
                .Select(ProductivityAt));
            string duplicates = string.Join(",", typeCounts
                .Where(entry => entry.Value > 1)
                .Select(entry => $"0x{entry.Key:X2}x{entry.Value}"));
            string fishers = town.BusinessCountsByType is int[] counts
                ? counts[(int)BusinessId.FishermansHouse].ToString(CultureInfo.InvariantCulture)
                : "?";
            summary.Add(
                $"{town.NameDe,-14} | {fisherValues,-10} | " +
                $"{town.RawProductionEfficiency[(int)GoodId.Fish],9} | {town.RawProductionEfficiency[(int)GoodId.WhaleOil],9} | " +
                $"{town.RawDailyProduction[(int)GoodId.Fish],9} | {town.RawDailyProduction[(int)GoodId.WhaleOil],9} | " +
                $"{town.RawDailyBusinessConsumption[(int)GoodId.Hemp],9} | {town.RawDailyBusinessConsumption[(int)GoodId.Salt],9} | " +
                $"{town.GetWareProductionMarker(GoodId.Fish),5} | {town.GetWareProductionMarker(GoodId.WhaleOil),5} | " +
                $"{fishers,7} | {(duplicates.Length == 0 ? "-" : duplicates)}");
        }

        Console.WriteLine("\nFISCH/TRAN (Rohwerte; +0x490 = Produktionswert, +0xC4 = Tagesproduktion, +0x64 = Gewerbeverbrauch/Tag)");
        Console.WriteLine(
            $"{"Stadt",-14} | {"Fischer",-10} | {"Fi +0x490",9} | {"Tr +0x490",9} | " +
            $"{"Fi +0xC4",9} | {"Tr +0xC4",9} | {"Hanf+0x64",9} | {"Salz+0x64",9} | {"Fi",5} | {"Tr",5} | {"Eigene",7} | Duplikate");
        Console.WriteLine(new string('-', 140));
        foreach (string line in summary)
            Console.WriteLine(line);
    }

    /// <summary>
    /// Zeigt Bestand, Verbrauch und Produktion je Ware sowie den vollständigen
    /// Stadtdatensatz einer Stadt, um Marktpreise zuzuordnen. Rein lesend.
    /// </summary>
    private static void RunMarketProbe(string townName, MemoryReader reader, GameReader gameReader)
    {
        if (!reader.TryAttach())
        {
            Console.Error.WriteLine("Kein unterstützter Spielprozess gefunden.");
            return;
        }

        if (!gameReader.DetectGameWorldAddress(Console.WriteLine)
            || !gameReader.ReadGameWorld(out byte day, out byte month, out uint gameTimeRaw, out _, out _, out _))
        {
            Console.Error.WriteLine("GameWorld-Adresse oder Stadtdaten konnten nicht gelesen werden.");
            return;
        }

        TownSnapshot? town = gameReader.ReadAllTowns()
            .FirstOrDefault(t => t.NameDe.Equals(townName, StringComparison.OrdinalIgnoreCase));
        var data = new byte[GameReader.TOWN_SIZE];
        if (town is null || !reader.ReadMemory(town.Address, data))
        {
            Console.Error.WriteLine($"Stadt '{townName}' konnte nicht gelesen werden.");
            return;
        }

        Console.WriteLine($"{town.NameDe} (0x{town.Address.ToInt64():X8}), {day:00}.{month:00}., Zeit {gameTimeRaw}, " +
            $"Verkaufs-Startfaktor {town.SellStartFactor}, Markt offen: {town.IsMarketOpen}");
        for (int i = 0; i < 24; i++)
        {
            Console.WriteLine(
                $"{i,2} {(GoodId)i,-12} | Bestand {town.RawGoods[i],9} | Gewerbe {town.RawDailyBusinessConsumption[i],7} | " +
                $"Bürger {town.RawDailyCitizensConsumption[i],7} | Produktion {town.RawDailyProduction[i],7} | " +
                $"Kauf {MarketPrice.GetBuyPrice(town, (GoodId)i),5} | Verkauf {MarketPrice.GetSellPrice(town, (GoodId)i),5} | " +
                $"Schwellen {string.Join(" ", town.RawPriceThresholds.Skip(i * 4).Take(4))}");
        }

        for (int offset = 0; offset < data.Length; offset += 32)
        {
            string words = string.Join(" ", Enumerable.Range(0, Math.Min(8, (data.Length - offset) / 4))
                .Select(i => BitConverter.ToUInt32(data, offset + i * 4).ToString("X8")));
            Console.WriteLine($"+0x{offset:X3}: {words}");
        }
    }

    /// <summary>
    /// Sucht Spielzeit-Rohwerte zu Kalendertagen (TT.MM.JJJJ, beliebige Tageszeit) in den
    /// beschreibbaren Speicherbereichen und zeigt das Umfeld der Treffer. Rein lesend.
    /// </summary>
    private static void RunDateProbe(string[] dates, MemoryReader reader)
    {
        const long maxPrivateBytes = 512L * 1024 * 1024;
        const int maxResults = 12;

        if (!reader.TryAttach())
        {
            Console.Error.WriteLine("Kein unterstützter Spielprozess gefunden.");
            return;
        }

        List<ProcessMemoryRegion> regions = reader.ReadPrivateWritableRegions(maxPrivateBytes);
        foreach (string date in dates)
        {
            int[] parts = date.Split('.').Select(part => int.Parse(part, CultureInfo.InvariantCulture)).ToArray();
            int dayOfYear = new DateTime(2001, parts[1], parts[0]).DayOfYear - 1;
            uint days = (uint)(parts[2] * 365 + dayOfYear);
            Console.WriteLine($"\n{date} = Tag {days} (0x{days:X})");
            int count = 0;
            foreach (ProcessMemoryRegion region in regions)
            {
                byte[] data = region.Data;
                for (int offset = 0; offset + 4 <= data.Length && count < maxResults; offset += 2)
                {
                    uint value = BitConverter.ToUInt32(data, offset);
                    if (value >> 8 != days && value != days)
                        continue;

                    count++;
                    int start = Math.Max(0, offset - 24);
                    int length = Math.Min(64, data.Length - start);
                    Console.WriteLine(
                        $"  0x{region.BaseAddress + offset:X8} = 0x{value:X8}; ab 0x{region.BaseAddress + start:X8}: " +
                        BitConverter.ToString(data, start, length).Replace('-', ' '));
                }
            }
            Console.WriteLine($"  {count} Treffer{(count == maxResults ? " (Grenze erreicht)" : string.Empty)}");
        }
    }

    /// <summary>
    /// Sucht einen nullterminierten Text im Spielspeicher und zeigt, welche Zeiger auf ihn
    /// verweisen (zwei Ebenen). Dient zum Auffinden von Textlisten. Rein lesend.
    /// </summary>
    private static void RunTextProbe(string text, MemoryReader reader)
    {
        const long maxPrivateBytes = 512L * 1024 * 1024;
        const int moduleProbeSize = 0x00400000;
        const int pageSize = 0x1000;
        const int maxResults = 12;

        if (text.Length < 3)
        {
            Console.Error.WriteLine("Der Suchtext muss mindestens drei Zeichen lang sein.");
            return;
        }

        if (!reader.TryAttach())
        {
            Console.Error.WriteLine("Kein unterstützter Spielprozess gefunden.");
            return;
        }

        List<ProcessMemoryRegion> regions = reader.ReadPrivateWritableRegions(maxPrivateBytes);
        long moduleBase = reader.ModuleBaseAddress.ToInt64();
        var module = new byte[moduleProbeSize];
        var page = new byte[pageSize];
        for (int offset = 0; offset < moduleProbeSize; offset += pageSize)
        {
            if (reader.ReadMemory((IntPtr)(moduleBase + offset), page))
                page.CopyTo(module, offset);
        }
        regions.Add(new ProcessMemoryRegion(moduleBase, module));

        List<long> Find(byte[] pattern)
        {
            var matches = new HashSet<long>();
            foreach (ProcessMemoryRegion region in regions)
            {
                int start = 0;
                while (matches.Count < maxResults)
                {
                    int index = region.Data.AsSpan(start).IndexOf(pattern);
                    if (index < 0)
                        break;
                    matches.Add(region.BaseAddress + start + index);
                    start += index + 1;
                }
            }
            return matches.Order().ToList();
        }

        string Describe(long address) => address >= moduleBase && address < moduleBase + moduleProbeSize
            ? $"0x{address:X8} (Modul, RVA 0x{address - moduleBase:X8})"
            : $"0x{address:X8}";

        Console.WriteLine($"Spielprozess: {reader.ProcessName} (PID {reader.ProcessId})");
        // Eine Angabe wie 0x0E49FC10 sucht direkt Zeiger auf diese Adresse.
        List<long> textAddresses = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? new List<long> { Convert.ToInt64(text, 16) }
            : Find(Encoding.Latin1.GetBytes(text + "\0"));
        Console.WriteLine($"'{text}': {textAddresses.Count} Treffer");
        foreach (long textAddress in textAddresses)
        {
            Console.WriteLine($"\nText bei {Describe(textAddress)}");
            foreach (long pointer in Find(BitConverter.GetBytes((uint)textAddress)))
            {
                byte[] context = reader.ReadBytes((IntPtr)(pointer - 16), 48);
                string words = string.Join(" ", Enumerable.Range(0, 12)
                    .Select(i => BitConverter.ToUInt32(context, i * 4).ToString("X8")));
                Console.WriteLine($"  Zeiger bei {Describe(pointer)}; ab -0x10: {words}");
                foreach (long parent in Find(BitConverter.GetBytes((uint)pointer)))
                    Console.WriteLine($"    darauf zeigt {Describe(parent)}");
            }
        }
    }

    private static void RunTownMoneyRead(MemoryReader reader, GameReader gameReader)
    {
        if (!reader.TryAttach())
        {
            Console.Error.WriteLine("Kein unterstützter Spielprozess gefunden.");
            return;
        }

        if (!gameReader.DetectGameWorldAddress(Console.WriteLine)
            || !gameReader.ReadGameWorld(out byte day, out byte month, out _, out _, out _, out _))
        {
            Console.Error.WriteLine("GameWorld-Adresse oder Stadtdaten konnten nicht gelesen werden.");
            return;
        }

        List<TownSnapshot> towns = gameReader.ReadAllTowns();
        if (towns.Count == 0)
        {
            Console.Error.WriteLine("Es wurden keine Städte ausgelesen.");
            return;
        }

        Console.WriteLine($"Spielprozess: {reader.ProcessName} (PID {reader.ProcessId})");
        Console.WriteLine($"Spieltag: {day:00}.{month:00}");
        ShowTownTreasuries(towns, waitForKey: false);
    }

    private static void ShowTownTreasuries(IReadOnlyList<TownSnapshot> towns, bool waitForKey)
    {
        Console.WriteLine("STADTKASSEN (Town +0x700)");
        Console.WriteLine($"{"Index",5} | {"ID",2} | {"Stadt",-16} | {"Geldbestand",14}");
        Console.WriteLine(new string('-', 46));

        foreach (TownSnapshot town in towns.OrderBy(town => town.NameDe, StringComparer.CurrentCulture))
        {
            string treasury = town.Treasury is int amount
                ? amount.ToString("N0", CultureInfo.CurrentCulture)
                : "Lesefehler";
            Console.WriteLine($"{town.ArrayIndex,5} | {(int)town.Id,2} | {town.NameDe,-16} | {treasury,14}");
        }

        if (waitForKey)
        {
            Console.WriteLine("\nBeliebige Taste für die Stadtansicht...");
            Console.ReadKey(true);
        }
    }

    private static void PrintMatches(string label, byte[] data, IntPtr baseAddress, int expectedValue)
    {
        Console.WriteLine($"\n{label}:");
        int matches = 0;
        for (int offset = 0; offset <= data.Length - sizeof(int); offset++)
        {
            if (BitConverter.ToInt32(data, offset) != expectedValue)
                continue;

            Console.WriteLine($"  Exakter 32-Bit-Treffer bei 0x{baseAddress.ToInt64() + offset:X8} (Offset +0x{offset:X})");
            matches++;
        }

        if (matches == 0)
            Console.WriteLine("  Kein exakter 32-Bit-Treffer in diesem Speicherbereich.");
    }

    private static void ExportCurrentData(GameReader gameReader)
    {
        try
        {
            if (!gameReader.ReadGameWorld(out _, out byte month, out _, out _, out _, out _))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\nCSV-Export nicht möglich: Der Spielstand ist nicht verfügbar.");
                Console.ResetColor();
                return;
            }

            List<TownSnapshot> towns = gameReader.ReadAllTowns();
            if (towns.Count == 0)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\nCSV-Export nicht möglich: Es wurden keine Städte ausgelesen.");
                Console.ResetColor();
                return;
            }

            string templatePath = FindInputTemplate();
            string mainDirectory = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", ".."));
            string defaultOutputPath = GetUniqueFilePath(Path.Combine(mainDirectory, "Input_Data_Export.csv"));
            Console.WriteLine($"\nCSV-Vorlage: {templatePath}");
            Console.Write($"Ausgabedatei (Enter für {defaultOutputPath}): ");
            string? requestedPath = Console.ReadLine();
            string outputPath = string.IsNullOrWhiteSpace(requestedPath)
                ? defaultOutputPath
                : Path.IsPathRooted(requestedPath)
                    ? requestedPath
                    : Path.Combine(mainDirectory, requestedPath);
            outputPath = Path.GetFullPath(outputPath);

            if (string.Equals(outputPath, templatePath, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Die Vorlagendatei darf nicht überschrieben werden.");

            CsvExporter.Export(templatePath, outputPath, towns, month);
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"CSV erfolgreich exportiert: {outputPath}");
            Console.ResetColor();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\nCSV-Export fehlgeschlagen: {ex.Message}");
            Console.ResetColor();
        }
    }

    private static string GetUniqueFilePath(string desiredPath)
    {
        if (!File.Exists(desiredPath))
            return desiredPath;

        string directory = Path.GetDirectoryName(desiredPath)!;
        string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(desiredPath);
        string extension = Path.GetExtension(desiredPath);

        int counter = 2;
        string newFileName;
        do
        {
            newFileName = $"{fileNameWithoutExtension} ({counter}){extension}";
            string newPath = Path.Combine(directory, newFileName);
            if (!File.Exists(newPath))
                return newPath;
            counter++;
        } while (true);
    }

    private const string TemplateRelativePath = @"..\DataExport\Input_Data_Export_Form.csv";

    private static string FindInputTemplate()
    {
        string[] startPaths = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
        foreach (string startPath in startPaths)
        {
            string candidate = Path.GetFullPath(Path.Combine(startPath, TemplateRelativePath));
            if (File.Exists(candidate))
                return candidate;
        }

        throw new FileNotFoundException($"Die Datei Input_Data_Export_Form.csv wurde im DataExport-Ordner nicht gefunden.");
    }

    private static void PrintHeader()
    {
        Console.ForegroundColor = ConsoleColor.DarkCyan;
        Console.WriteLine("===============================================================================");
        Console.WriteLine("        PATRIZIER 2 / PATRICIAN 3 - SPEICHER-DIAGNOSE (MEILENSTEIN 1)          ");
        Console.WriteLine("===============================================================================");
        Console.ResetColor();
    }

    private static void PrintTownDetails(TownSnapshot town, int currentIndex, int totalTowns)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"STADT [{currentIndex + 1}/{totalTowns}]: {town.NameDe.ToUpper()} (ID: {(int)town.Id}, Adresse: 0x{town.Address.ToInt64():X8})");
        Console.WriteLine($"  Stadtkasse: {(town.Treasury is int treasury ? treasury.ToString("N0", CultureInfo.CurrentCulture) : "nicht lesbar")}");
        Console.ResetColor();

        // Population
        Console.WriteLine("\n--- BEVÖLKERUNG (Stadtinfo) ---");
        Console.WriteLine($"  Reiche:       {town.CitizensRich,6:N0}");
        Console.WriteLine($"  Wohlhabende:  {town.CitizensWealthy,6:N0}");
        Console.WriteLine($"  Arme:         {town.CitizensPoor,6:N0}");
        Console.WriteLine($"  Bettler:      {town.CitizensBeggar,6:N0}");
        Console.ForegroundColor = ConsoleColor.White;
        Console.WriteLine($"  GESAMT:       {town.CitizensTotal,6:N0} (Summe R+W+A: {town.CitizensRich + town.CitizensWealthy + town.CitizensPoor:N0})");
        Console.ResetColor();

        // Market Storage
        Console.WriteLine("\n--- MARKTPLATZ-LAGERBESTÄNDE (Markthalle) & WOCHENWERTE ---");
        Console.WriteLine($"{"Ware",-12} | {"Effizienz",9} | {"Bestand",10} | {"Einheit",-7} | {"Prod/Woche",10} | {"Bürger/Woche",12} | {"Betriebe/Woche",14}");
        Console.WriteLine(new string('-', 94));

        for (int i = 0; i < 20; i++) // 20 Handelswaren (ohne Waffen)
        {
            var info = GameDefinitions.Goods[i];
            double stock = town.GetGoodQuantity(info.Id);
            double prod = town.GetWeeklyProduction(info.Id);
            double citizenCons = town.GetWeeklyCitizenConsumption(info.Id);
            double businessCons = town.GetWeeklyBusinessConsumption(info.Id);

            string marker = town.GetWareProductionMarker(info.Id);
            string effDisplay = marker == "+" ? "+ (100%)" : marker == "-" ? "- ( 75%)" : "  -";

            // Highlight wares that are in stock
            if (stock > 0)
                Console.ForegroundColor = ConsoleColor.White;
            else
                Console.ForegroundColor = ConsoleColor.DarkGray;

            Console.WriteLine($"{info.NameDe,-12} | {effDisplay,9} | {stock,10:F1} | {info.Unit,-7} | {prod,10:F1} | {citizenCons,12:F1} | {businessCons,14:F1}");
        }
        Console.ResetColor();

        PrintBusinessCount(town);
    }

    private static void PrintBusinessCount(TownSnapshot town)
    {
        Console.WriteLine("\n--- EIGENE BETRIEBE PRO TYP IN DER STADT ---");
        if (town.BusinessSeasonEmployees is null)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"  Nicht verfügbar: {town.BusinessDataError ?? "unbekannter Lesefehler"}");
            Console.ResetColor();
            return;
        }

        Console.WriteLine($"{"Betriebstyp",-20} | {"Anzahl",10}");
        Console.WriteLine(new string('-', 34));

        foreach (BusinessId businessId in Enum.GetValues<BusinessId>())
        {
            int type = (int)businessId;
            if (type >= town.BusinessSeasonEmployees.Length)
                continue;

            int[] employees = town.BusinessSeasonEmployees[type];
            if (employees.Length < 2 || employees[1] == 0)
                continue;

            // Berechne Anzahl der Betriebe basierend auf den Mitarbeiterzahlen
            // Gemäß PROJECT_NOTES: 30 Mitarbeiter pro Betrieb (außer Ziegelei und Pechkocher: 15)
            double employeesPerBusiness = (businessId == BusinessId.Brickworks || businessId == BusinessId.Pitchmaker) ? 15.0 : 30.0;
            double businessCount = employees[1] / employeesPerBusiness;

            Console.WriteLine($"{GetBusinessName(businessId),-20} | {businessCount,10:N0}");
        }
    }

    private static string GetBusinessName(BusinessId businessId) => businessId switch
    {
        BusinessId.Militia => "Miliz",
        BusinessId.Shipyard => "Werft",
        BusinessId.Construction => "Bauhof",
        BusinessId.Weaponsmith => "Waffenschmiede",
        BusinessId.HuntingLodge => "Jagdhütte",
        BusinessId.FishermansHouse => "Fischer",
        BusinessId.Brewery => "Brauhaus",
        BusinessId.Workshop => "Werkstatt",
        BusinessId.Apiary => "Imker",
        BusinessId.GrainFarm => "Getreidehof",
        BusinessId.CattleFarm => "Viehzucht",
        BusinessId.Sawmill => "Sägewerk",
        BusinessId.WeavingMill => "Weberei",
        BusinessId.Saltery => "Salzsiede",
        BusinessId.Ironsmelter => "Eisenschmelze",
        BusinessId.SheepFarm => "Schafzucht",
        BusinessId.Vineyard => "Weingut",
        BusinessId.Pottery => "Töpferei",
        BusinessId.Brickworks => "Ziegelei",
        BusinessId.Pitchmaker => "Pechkocher",
        BusinessId.HempFarm => "Hanfanbau",
        _ => businessId.ToString()
    };

    private static void ShowTownSelectionList(List<TownSnapshot> towns, ref int selectedIndex)
    {
        Console.Clear();
        PrintHeader();
        Console.WriteLine("\nVERFÜGBARE STÄDTE IM SPIEL:");
        Console.WriteLine(new string('-', 60));

        for (int i = 0; i < towns.Count; i++)
        {
            var t = towns[i];
            Console.WriteLine($"  [{i + 1,2}] {t.NameDe,-16} (ID: {(int)t.Id,2}, EW: {t.CitizensTotal,6:N0})");
        }
        Console.WriteLine(new string('-', 60));
        Console.Write("Gib die Nummer der Stadt ein (oder [Enter] für Abbruch): ");
        string? input = Console.ReadLine();
        if (int.TryParse(input, out int num) && num >= 1 && num <= towns.Count)
        {
            selectedIndex = num - 1;
        }
    }
}

public sealed record ShipRouteMemorySnapshot(
    string RouteLabel,
    string ProcessName,
    int ProcessId,
    long ModuleBaseAddress,
    long GameWorldAddress,
    uint MerchantsBaseAddress,
    int PlayerMerchantIndex,
    byte Day,
    byte Month,
    uint GameTimeRaw,
    DateTimeOffset CapturedAtUtc,
    byte[] MerchantData,
    ShipRouteWritableMemoryRegion[]? WritableMemoryRegions = null);

public sealed record ShipRouteWritableMemoryRegion(
    long BaseAddress,
    int DataLength,
    byte[] CompressedData);

public sealed record ShipRecordMemorySnapshot(
    string ProcessName,
    int ProcessId,
    long ModuleBaseAddress,
    long ShipTableAddress,
    uint ShipPoolBaseAddress,
    ushort ShipIndex,
    long ShipAddress,
    string ShipName,
    uint GameTimeRaw,
    DateTimeOffset CapturedAtUtc,
    byte[] RecordData);
