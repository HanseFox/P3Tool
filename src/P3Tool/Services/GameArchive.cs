using System.IO;
using System.Text;

namespace P3Tool.Services;

/// <summary>
/// Liest Dateien des installierten Spiels: lose aus dem Spielordner oder aus einem der Archive p2arch*.cpr.
/// Die Dateien werden nur gelesen.
/// </summary>
public static class GameArchive
{
    private const int ArchiveHeaderSize = 32, BlockHeaderSize = 16, EntryHeaderSize = 12, LargestFile = 64 << 20;

    /// <summary>Inhalt der gefundenen Dateien nach Pfad; fehlende Dateien fehlen auch im Ergebnis.</summary>
    /// <param name="paths">Pfade unterhalb des Spielordners, mit \ getrennt.</param>
    public static IReadOnlyDictionary<string, byte[]> Read(string? gameExecutablePath, params string[] paths)
    {
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        string? directory = Path.GetDirectoryName(gameExecutablePath);
        if (string.IsNullOrEmpty(directory))
            return files;

        try
        {
            foreach (string path in paths.Where(path => File.Exists(Path.Combine(directory, path))))
                files[path] = File.ReadAllBytes(Path.Combine(directory, path));
            foreach (string archive in Directory.GetFiles(directory, "p2arch*.cpr").Order(StringComparer.OrdinalIgnoreCase))
            {
                HashSet<string> missing = paths.Where(path => !files.ContainsKey(path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (missing.Count == 0)
                    break;
                ReadArchive(archive, missing, files);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Ohne die Dateien zeigt P3Tool eine einfache Karte.
        }

        return files;
    }

    /// <summary>Archive bestehen aus Blöcken mit Index (Lage, Größe, Pfad) und Daten.</summary>
    private static void ReadArchive(string archive, HashSet<string> missing, Dictionary<string, byte[]> files)
    {
        using FileStream stream = new(archive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using BinaryReader reader = new(stream);
        long position = ArchiveHeaderSize;
        while (position + BlockHeaderSize <= stream.Length && missing.Count > 0)
        {
            stream.Position = position;
            uint indexSize = reader.ReadUInt32();
            reader.ReadUInt32();
            uint fileCount = reader.ReadUInt32(), dataSize = reader.ReadUInt32();
            if (indexSize <= BlockHeaderSize || indexSize > LargestFile)
                return;

            byte[] index = reader.ReadBytes((int)indexSize - BlockHeaderSize);
            int entry = 0;
            for (uint file = 0; file < fileCount && entry + EntryHeaderSize < index.Length; file++)
            {
                int end = Array.IndexOf(index, (byte)0, entry + EntryHeaderSize);
                if (end < 0)
                    break;
                string name = Encoding.Latin1.GetString(index, entry + EntryHeaderSize, end - entry - EntryHeaderSize).Replace('/', '\\');
                if (missing.Contains(name))
                {
                    uint offset = BitConverter.ToUInt32(index, entry), size = BitConverter.ToUInt32(index, entry + 4);
                    if (offset + (long)size <= stream.Length && size <= LargestFile)
                    {
                        stream.Position = offset;
                        files[name] = reader.ReadBytes((int)size);
                        missing.Remove(name);
                    }
                }

                entry = end + 1;
            }

            position += indexSize + (long)dataSize;
        }
    }
}
