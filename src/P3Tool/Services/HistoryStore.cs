using System.IO;
using System.Text;
using Diagnostic;
using P3Tool.Calculation;

namespace P3Tool.Services;

/// <summary>
/// Eigene Aufzeichnung je Partie, ein Eintrag je Spieltag. Neue Tage werden nur angehängt. Lädt der Nutzer einen älteren
/// Spielstand, gilt für jeden Tag der zuletzt geschriebene Eintrag.
/// </summary>
public sealed class HistoryStore
{
    // P3V1 kannte den Bestand der eigenen Kontore noch nicht; solche Dateien werden beim ersten neuen Tag umgeschrieben.
    private static readonly byte[] Signature = Encoding.ASCII.GetBytes("P3V2"), OldSignature = Encoding.ASCII.GetBytes("P3V1");
    private readonly string _directory;
    private readonly SortedDictionary<uint, DailyRecord> _days = new();
    private string? _game;
    private uint? _lastDay;
    private long _length;
    private bool _isOldFile;

    public HistoryStore(string directory) => _directory = directory;

    public string? Error { get; private set; }

    /// <summary>Aufgezeichnete Tage bis zum angegebenen Zeitpunkt, älteste zuerst.</summary>
    public IReadOnlyList<DailyRecord> GetDays(uint currentTime) =>
        _days.Values.Where(day => day.Day <= currentTime / GameTime.UnitsPerDay).ToList();

    /// <summary>Kennung der Partie. Der Name des Spielers steht nicht lesbar im Dateinamen.</summary>
    public static string GetGameKey(MerchantInfo player)
    {
        uint hash = 2166136261;
        foreach (byte value in Encoding.UTF8.GetBytes($"{player.Name}|{player.BirthTimeRaw}"))
            hash = (hash ^ value) * 16777619;
        return $"{hash:x8}";
    }

    /// <summary>Speichert den Tag, falls er in dieser Sitzung noch nicht gespeichert wurde.</summary>
    public void Add(string game, DailyRecord record)
    {
        if (game == _game && record.Day == _lastDay)
            return;
        try
        {
            string path = Path.Combine(_directory, $"verlauf-{game}.bin");
            if (game != _game)
                Load(game, path);
            _lastDay = record.Day;
            byte[] data = record.ToBytes();
            if (_days.TryGetValue(record.Day, out DailyRecord? known) && known.ToBytes().AsSpan().SequenceEqual(data))
                return;
            _days[record.Day] = record;
            Directory.CreateDirectory(_directory);
            if (_isOldFile)
            {
                Convert(path);
                return;
            }

            using var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
            if (stream.Length < Signature.Length)
            {
                stream.SetLength(0);
                stream.Write(Signature);
                _length = Signature.Length;
            }
            else if (_length < stream.Length)
            {
                // Hier hat inzwischen ein zweites P3Tool geschrieben, oder der letzte Eintrag ist unvollständig.
                _length = ReadDays(stream, null, out bool isOld);
                if (isOld)
                    throw new InvalidDataException(L.T("Die Verlaufsdatei ist beschädigt oder stammt von einer anderen Fassung."));
                stream.SetLength(_length);
            }

            stream.Position = _length;
            stream.Write(data);
            _length = stream.Position;
            Error = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Error = L.F($"Der Verlauf konnte nicht gespeichert werden: {exception.Message}");
        }
    }

    private void Load(string game, string path)
    {
        _game = game;
        _days.Clear();
        _length = 0;
        _isOldFile = false;
        if (!File.Exists(path))
            return;
        using FileStream stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        _length = ReadDays(stream, _days, out _isOldFile);
    }

    /// <summary>Schreibt eine Datei der alten Fassung neu; erst wenn die neue vollständig ist, ersetzt sie die alte.</summary>
    private void Convert(string path)
    {
        string temporary = path + ".neu";
        using (FileStream stream = File.Create(temporary))
        {
            stream.Write(Signature);
            foreach (DailyRecord day in _days.Values)
                stream.Write(day.ToBytes());
            _length = stream.Position;
        }

        File.Move(temporary, path, overwrite: true);
        _isOldFile = false;
        Error = null;
    }

    /// <summary>Liest alle vollständigen Tage und liefert die Länge des lesbaren Teils.</summary>
    private static long ReadDays(FileStream stream, SortedDictionary<uint, DailyRecord>? days, out bool isOld)
    {
        stream.Position = 0;
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        byte[] signature = reader.ReadBytes(Signature.Length);
        isOld = signature.AsSpan().SequenceEqual(OldSignature);
        if (!isOld && !signature.AsSpan().SequenceEqual(Signature))
            throw new InvalidDataException(L.T("Die Verlaufsdatei ist beschädigt oder stammt von einer anderen Fassung."));
        long length = stream.Position;
        while (DailyRecord.Read(reader, !isOld) is DailyRecord day)
        {
            length = stream.Position;
            if (days is not null)
                days[day.Day] = day;
        }

        return length;
    }
}
