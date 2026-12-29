using System.IO;
using Diagnostic;

namespace WallBuildingReminder;

public sealed class ReminderSoundMonitor : IDisposable
{
    private readonly MemoryReader _reader;
    private readonly GameReader _gameReader;
    private readonly bool _ownsReader;
    private readonly ManualResetEventSlim _stopRequested = new();
    private uint? _lastTime;
    private Thread? _thread;
    private volatile bool _isEnabled = true;

    /// <summary>Schaltet nur den Ton ab; die Überwachung des Spieldatums läuft weiter.</summary>
    public bool IsEnabled { get => _isEnabled; set => _isEnabled = value; }

    public ReminderSoundMonitor()
    {
        _reader = new MemoryReader();
        _gameReader = new GameReader(_reader);
        _ownsReader = true;
    }

    public ReminderSoundMonitor(MemoryReader reader, GameReader gameReader)
    {
        _reader = reader;
        _gameReader = gameReader;
        _ownsReader = false;
    }

    public void Start()
    {
        if (_thread is not null)
            throw new InvalidOperationException(L.T("Die Mauerbau-Tonüberwachung wurde bereits gestartet."));

        if (_reader.IsAttached && _gameReader.GetGameWorldAddress() != IntPtr.Zero &&
            _gameReader.ReadGameWorld(out _, out _, out uint startTime, out _, out _, out _))
        {
            _lastTime = startTime;
        }

        _thread = new Thread(MonitorGameDate)
        {
            IsBackground = true,
            Name = "P3 wall-building sound monitor"
        };
        _thread.Start();
    }

    private void MonitorGameDate()
    {
        string? lastError = null;
        while (!_stopRequested.Wait(TimeSpan.FromMilliseconds(250)))
        {
            try
            {
                if (!_reader.IsAttached)
                {
                    _lastTime = null;
                    if (!_reader.TryAttach())
                        continue;
                }

                if (_gameReader.GetGameWorldAddress() == IntPtr.Zero)
                {
                    if (!_gameReader.DetectGameWorldAddress())
                        continue;
                }

                if (!_gameReader.ReadGameWorld(out _, out _, out uint time, out _, out _, out _))
                    continue;

                bool isReminderDue = _lastTime is uint lastTime && WallBuildingSchedule.HasReminderDayBegun(lastTime, time);
                _lastTime = time;
                if (IsEnabled && isReminderDue)
                {
                    try
                    {
                        ReminderTone.Play();
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or IOException)
                    {
                        Console.Error.WriteLine(L.F($"Ping konnte nicht abgespielt werden: {ex.Message}"));
                    }
                }

                lastError = null;
            }
            catch (Exception ex)
            {
                if (lastError != ex.Message)
                {
                    Console.Error.WriteLine(L.F($"Fehler bei der Mauerbau-Tonüberwachung; Überwachung läuft weiter: {ex.Message}"));
                    lastError = ex.Message;
                }
            }
        }
    }

    public void Dispose()
    {
        _stopRequested.Set();
        if (_thread is not null && !_thread.Join(TimeSpan.FromSeconds(2)))
            throw new TimeoutException(L.T("Die Mauerbau-Tonüberwachung wurde nicht rechtzeitig beendet."));

        _stopRequested.Dispose();
        if (_ownsReader)
        {
            _reader.Dispose();
        }
    }
}
