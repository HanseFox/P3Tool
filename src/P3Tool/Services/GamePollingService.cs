using Diagnostic;
using WallBuildingReminder;

namespace P3Tool.Services;

public sealed class GamePollingService : IDisposable
{
    private readonly MemoryReader _memoryReader = new();
    private readonly GameReader _gameReader;
    private readonly ReminderSoundMonitor _reminderSoundMonitor = new();
    private readonly SemaphoreSlim _pollLock = new(1, 1);
    private readonly object _modeLock = new();
    private CancellationTokenSource? _liveCancellation;
    private Task? _liveTask;
    private bool _started;
    private bool _liveMode;
    private bool _disposed;
    private long? _manualGameWorldAddress;
    private volatile bool _readsRawData;
    private int? _lastAttachedPid;
    private string? _lastDiagnosticKey;

    public GamePollingService()
    {
        _gameReader = new GameReader(_memoryReader);
    }

    public event Action<string>? StatusChanged;
    public event Action<GameSnapshot>? SnapshotReceived;
    public event Action<string>? DiagnosticLogReceived;

    public bool IsLiveMode
    {
        get
        {
            lock (_modeLock)
                return _liveMode;
        }
    }

    /// <summary>Signalton am Abend vor einem Mauerbau-Tag.</summary>
    public bool IsWallReminderEnabled { get => _reminderSoundMonitor.IsEnabled; set => _reminderSoundMonitor.IsEnabled = value; }

    /// <summary>Alle Datensätze für den Datenbrowser mitlesen; nur eingeschaltet, solange er offen ist.</summary>
    public bool ReadsRawData { get => _readsRawData; set => _readsRawData = value; }

    public void Start()
    {
        if (_started)
            return;
        _started = true;
        _reminderSoundMonitor.Start();
        StatusChanged?.Invoke(L.T("Manuelle Aktualisierung · Daten werden nur auf Knopfdruck gelesen"));
    }

    public void SetLiveMode(bool enabled)
    {
        CancellationTokenSource? stoppedCancellation = null;
        Task? stoppedTask = null;
        lock (_modeLock)
        {
            if (_disposed || _liveMode == enabled)
                return;

            _liveMode = enabled;
            if (enabled)
            {
                _liveCancellation = new CancellationTokenSource();
                _liveTask = PollLiveAsync(_liveCancellation.Token);
            }
            else
            {
                stoppedCancellation = _liveCancellation;
                stoppedTask = _liveTask;
                _liveCancellation = null;
                _liveTask = null;
                stoppedCancellation?.Cancel();
            }
        }

        if (stoppedCancellation is not null)
            _ = DisposeLiveSessionAsync(stoppedTask, stoppedCancellation);

        StatusChanged?.Invoke(enabled
            ? L.T("Live-Aktualisierung aktiviert")
            : L.T("Live-Aktualisierung pausiert · manuelle Aktualisierung"));
    }

    private static async Task DisposeLiveSessionAsync(Task? liveTask, CancellationTokenSource cancellation)
    {
        if (liveTask is not null)
            await liveTask.ConfigureAwait(false);
        cancellation.Dispose();
    }

    public async Task RefreshNowAsync()
    {
        if (IsLiveMode)
            return;
        await RefreshAsync(CancellationToken.None, verboseLog: false).ConfigureAwait(false);
    }

    public async Task RetryConnectionAsync()
    {
        await RefreshAsync(CancellationToken.None, verboseLog: true).ConfigureAwait(false);
    }

    public async Task SetManualGameWorldAddressAsync(long address)
    {
        lock (_modeLock)
            _manualGameWorldAddress = address;

        _gameReader.SetGameWorldAddress((IntPtr)address);
        EmitDiagnostic(L.F($"[i] Manuelle GameWorld-Adresse gesetzt: 0x{address:X8}"));
        await RefreshAsync(CancellationToken.None, verboseLog: true).ConfigureAwait(false);
    }

    public async Task ClearManualGameWorldAddressAsync()
    {
        lock (_modeLock)
        {
            _manualGameWorldAddress = null;
            _lastDiagnosticKey = null;
        }

        _gameReader.SetGameWorldAddress(IntPtr.Zero);
        EmitDiagnostic(L.T("[i] Manuelle GameWorld-Adresse zurückgesetzt; wechsle zur automatischen Erkennung."));
        await RefreshAsync(CancellationToken.None, verboseLog: true).ConfigureAwait(false);
    }

    private async Task PollLiveAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await RefreshAsync(cancellationToken, verboseLog: false).ConfigureAwait(false);
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task RefreshAsync(CancellationToken cancellationToken, bool verboseLog)
    {
        bool lockTaken = false;
        try
        {
            if (verboseLog)
                await _pollLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            else if (!await _pollLock.WaitAsync(0, cancellationToken).ConfigureAwait(false))
                return;

            lockTaken = true;
            await Task.Run(() => PollOnce(verboseLog), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            StatusChanged?.Invoke(L.F($"Fehler beim Lesen: {exception.Message}"));
            EmitDiagnostic(L.F($"[!] Fehler beim Lesen: {exception.Message}"));
        }
        finally
        {
            if (lockTaken)
                _pollLock.Release();
        }
    }

    private void PollOnce(bool verboseLog)
    {
        if (!_memoryReader.IsAttached)
        {
            if (_lastAttachedPid.HasValue)
            {
                _gameReader.SetGameWorldAddress(IntPtr.Zero);
                _lastAttachedPid = null;
                _lastDiagnosticKey = null;
                EmitDiagnostic(L.T("[i] Spielprozess wurde beendet oder getrennt; suche erneut..."));
            }

            if (!_memoryReader.TryAttach())
            {
                if (_memoryReader.IsAccessDenied)
                {
                    EmitDiagnosticOnce("access-denied", L.T("[!] Das Spiel läuft, aber P3Tool kann es nicht erkennen. Das passiert, wenn das Spiel mit Administratorrechten oder im Kompatibilitätsmodus für Windows XP läuft. Beende das Spiel, öffne die Eigenschaften seiner Programmdatei, wähle unter „Kompatibilität“ Windows 7 und schalte „Programm als Administrator ausführen“ aus."), verboseLog);
                    StatusChanged?.Invoke(L.T("Spiel nicht erkannt: Es läuft mit Administratorrechten oder Windows-XP-Kompatibilität. Starte es stattdessen mit Windows-7-Kompatibilität."));
                    return;
                }

                EmitDiagnosticOnce("no-process", L.T("[ ] Kein unterstützter Spielprozess gefunden."), verboseLog);
                StatusChanged?.Invoke(L.T("Kein unterstützter Spielprozess gefunden (oder Zugriff nicht möglich)"));
                return;
            }
        }

        if (_lastAttachedPid != _memoryReader.ProcessId)
        {
            _lastAttachedPid = _memoryReader.ProcessId;
            _lastDiagnosticKey = null;
            _gameReader.SetGameWorldAddress(IntPtr.Zero);
            EmitDiagnostic(
                L.F($"[+] Spielprozess verbunden: {_memoryReader.ProcessName} (PID {_memoryReader.ProcessId}), ") +
                L.F($"Modul-Basis: 0x{_memoryReader.ModuleBaseAddress.ToInt64():X8}"));
        }
        else if (verboseLog)
        {
            EmitDiagnostic(
                L.F($"[+] Spielprozess verbunden: {_memoryReader.ProcessName} (PID {_memoryReader.ProcessId}), ") +
                L.F($"Modul-Basis: 0x{_memoryReader.ModuleBaseAddress.ToInt64():X8}"));
        }

        long? manualAddress;
        lock (_modeLock)
            manualAddress = _manualGameWorldAddress;

        if (manualAddress is long customAddr)
        {
            _gameReader.SetGameWorldAddress((IntPtr)customAddr);
            EmitDiagnosticOnce($"manual:0x{customAddr:X8}", L.F($"[i] Verwende manuelle GameWorld-Adresse: 0x{customAddr:X8}"), verboseLog);
        }
        else
        {
            var detectMessages = new List<string>();
            bool detected = _gameReader.DetectGameWorldAddress(detectMessages.Add);
            string key = detected
                ? $"detected:0x{_gameReader.GetGameWorldAddress().ToInt64():X8}"
                : $"detect-failed:{string.Join('|', detectMessages)}";
            if (verboseLog || _lastDiagnosticKey != key)
            {
                _lastDiagnosticKey = key;
                foreach (string msg in detectMessages)
                    EmitDiagnostic(msg);
            }

            if (!detected)
            {
                StatusChanged?.Invoke(L.T("Spiel verbunden · warte auf einen unterstützten, geladenen Spielstand"));
                return;
            }
        }

        if (!_gameReader.ReadGameWorld(out byte day, out byte month, out uint rawTime,
                out ushort townsCount, out uint townsBaseAddress, out ushort officesCount))
        {
            if (!_memoryReader.IsAttached)
            {
                _gameReader.SetGameWorldAddress(IntPtr.Zero);
                _lastAttachedPid = null;
                _lastDiagnosticKey = null;
                EmitDiagnostic(L.T("[i] Spielprozess wurde während des Lesens beendet."));
                StatusChanged?.Invoke(L.T("Kein unterstützter Spielprozess gefunden (oder Zugriff nicht möglich)"));
                return;
            }

            EmitDiagnosticOnce(
                $"gw-invalid:0x{_gameReader.GetGameWorldAddress().ToInt64():X8}",
                L.F($"[ ] GameWorld bei 0x{_gameReader.GetGameWorldAddress().ToInt64():X8} noch nicht initialisiert oder ungültig (z. B. Hauptmenü / Laden)."),
                verboseLog);
            StatusChanged?.Invoke(L.T("Spiel verbunden · GameWorld-Daten derzeit nicht verfügbar"));
            return;
        }

        List<TownSnapshot> towns = _gameReader.ReadAllTowns();
        if (towns.Count == 0)
        {
            if (!_memoryReader.IsAttached)
            {
                _gameReader.SetGameWorldAddress(IntPtr.Zero);
                _lastAttachedPid = null;
                _lastDiagnosticKey = null;
                EmitDiagnostic(L.T("[i] Spielprozess wurde während des Lesens beendet."));
                StatusChanged?.Invoke(L.T("Kein unterstützter Spielprozess gefunden (oder Zugriff nicht möglich)"));
                return;
            }

            EmitDiagnosticOnce("no-towns", L.T("[ ] Stadtdaten konnten nicht gelesen werden (Spielstand geladen?)."), verboseLog);
            StatusChanged?.Invoke(L.T("Spiel verbunden · Stadtdaten derzeit nicht verfügbar"));
            return;
        }

        if (verboseLog)
        {
            EmitDiagnostic(
                L.F($"[✓] Spielwelt aktiv: {day:00}.{month:00}, Städte={townsCount}, Kontorplätze={officesCount}, ") +
                L.F($"Städte-Basis=0x{townsBaseAddress:X8}"));
        }

        byte[] townIds = new byte[40];
        if (!_memoryReader.ReadMemory(_gameReader.GetGameWorldAddress() + 0x18, townIds))
        {
            townIds = Array.Empty<byte>();
        }

        List<ShipInfo> ships = _gameReader.ReadShips(townIds);
        List<MerchantInfo> merchants = _gameReader.ReadMerchantList(townIds);
        WorldInfo? world = _gameReader.ReadWorld(townIds);
        GameStatistics? statistics = _gameReader.ReadStatistics(rawTime);
        RawGameData? rawData = _readsRawData ? _gameReader.ReadRawData(townIds) : null;
        if (world is not null)
        {
            foreach (ShipInfo ship in ships)
                ship.Route = world.FindRoute(ship.Index);
        }

        uint year = rawTime / (365u * 256u);
        string gameDate = GameTime.FormatDate(rawTime);
        StatusChanged?.Invoke(L.F($"Verbunden · {_gameReader.Build.Label} · {_memoryReader.ProcessName} (PID {_memoryReader.ProcessId})"));
        SnapshotReceived?.Invoke(new GameSnapshot(
            _memoryReader.ProcessName ?? L.T("Spiel"),
            gameDate,
            month,
            towns,
            ships,
            _memoryReader.ProcessFilePath,
            (int)year,
            day,
            _memoryReader.ProcessId,
            _memoryReader.ModuleBaseAddress.ToInt64(),
            _gameReader.GetGameWorldAddress().ToInt64(),
            townsBaseAddress,
            merchants.Count == 0
                ? null
                : merchants.Where(merchant => merchant.HasVisibleOffices).Sum(merchant => merchant.OfficeTowns.Count),
            rawTime,
            merchants,
            world,
            statistics,
            rawData,
            _gameReader.GameLanguage));
    }

    private void EmitDiagnosticOnce(string key, string message, bool verboseLog)
    {
        if (!verboseLog && _lastDiagnosticKey == key)
            return;
        _lastDiagnosticKey = key;
        EmitDiagnostic(message);
    }

    private void EmitDiagnostic(string message)
    {
        string timestamp = DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.CurrentCulture);
        DiagnosticLogReceived?.Invoke($"[{timestamp}] {message}");
    }

    public void Dispose()
    {
        Task? liveTask;
        lock (_modeLock)
        {
            if (_disposed)
                return;
            _disposed = true;
            _liveMode = false;
            _liveCancellation?.Cancel();
            liveTask = _liveTask;
        }

        _reminderSoundMonitor.Dispose();
        _ = DisposeAfterPollingAsync(liveTask);
    }

    private async Task DisposeAfterPollingAsync(Task? liveTask)
    {
        if (liveTask is not null)
            await liveTask.ConfigureAwait(false);

        await _pollLock.WaitAsync().ConfigureAwait(false);
        _memoryReader.Dispose();
        _liveCancellation?.Dispose();
        _pollLock.Release();
        _pollLock.Dispose();
    }
}

public sealed record GameSnapshot(
    string ProcessName,
    string GameDate,
    byte Month,
    IReadOnlyList<TownSnapshot> Towns,
    IReadOnlyList<ShipInfo>? Ships = null,
    string? ProcessFilePath = null,
    int Year = 0,
    byte Day = 0,
    int? ProcessId = null,
    long ModuleBaseAddress = 0,
    long GameWorldAddress = 0,
    uint TownsBaseAddress = 0,
    int? OfficesCount = null,
    uint GameTimeRaw = 0,
    IReadOnlyList<MerchantInfo>? Merchants = null,
    WorldInfo? World = null,
    GameStatistics? Statistics = null,
    RawGameData? RawData = null,
    Language? GameLanguage = null)
{
    public GameSnapshot(string processName, string gameDate, byte month, IReadOnlyList<TownSnapshot> towns)
        : this(processName, gameDate, month, towns, null) { }
}
