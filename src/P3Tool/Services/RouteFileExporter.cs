using System.Buffers.Binary;
using System.IO;
using Diagnostic;

namespace P3Tool.Services;

public sealed record RoutePlan(
    string FileName,
    int HubArrayIndex,
    int DestinationArrayIndex,
    IReadOnlyList<int> RequiredAmounts,
    IReadOnlyList<int>? ReturnAmounts = null)
{
    /// <summary>
    /// Waren, deren Reste der Konvoi zuerst an Bord nimmt; danach lädt er genau die geplante Menge ab. Der Überschuss fährt
    /// so ins Lager zurück. Null = alles einfach abladen.
    /// </summary>
    public IReadOnlyList<bool>? RationedGoods { get; init; }
}

public static class RouteFileExporter
{
    private const int StopSize = 220;
    /// <summary>Halte jeder Route: zwei im Lager, zwei am Ziel. Auch das Zurückholen von Resten ändert nur die Mengen.</summary>
    public const int StopCount = 4;
    private const int MaxAmount = 1_000_000_000;
    private const int WareOrderOffset = 4;
    private const int WareAmountsOffset = 124;
    // Bits: 1 Reparatur, 4 Start der Route, 8 Halt auslassen (würde dort nicht entladen).
    private const byte NormalAction = 0x00;
    private const byte StartWithRepairAction = 0x05;

    public static string BuildFileName(int year, byte month, byte day, TownId hubTown, TownId destinationTown)
    {
        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), L.T("Der Spielmonat muss zwischen 1 und 12 liegen."));
        if (day is < 1 or > 31)
            throw new ArgumentOutOfRangeException(nameof(day), L.T("Der Spieltag muss zwischen 1 und 31 liegen."));

        string hubAbbreviation = GetTownAbbreviation(hubTown);
        string destinationAbbreviation = GetTownAbbreviation(destinationTown);
        return $"{year % 100:00}{month:00}{day:00}-{hubAbbreviation}-{destinationAbbreviation}.rou";
    }

    public static void Export(IReadOnlyList<RoutePlan> routes, string directory)
    {
        ArgumentNullException.ThrowIfNull(routes);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (routes.Count == 0)
            throw new InvalidOperationException(L.T("Es gibt keine Routen für den Export."));

        char[] invalidChars = Path.GetInvalidFileNameChars();
        var pendingFiles = new List<(string FileName, byte[] Contents)>(routes.Count);
        foreach (RoutePlan route in routes)
        {
            ArgumentNullException.ThrowIfNull(route);
            ArgumentException.ThrowIfNullOrWhiteSpace(route.FileName);
            ArgumentNullException.ThrowIfNull(route.RequiredAmounts);
            string baseName = Path.GetFileNameWithoutExtension(route.FileName);
            if (string.IsNullOrWhiteSpace(baseName)
                || route.FileName.IndexOfAny(invalidChars) >= 0
                || !string.Equals(Path.GetExtension(route.FileName), ".rou", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(Path.GetFileName(route.FileName), route.FileName, StringComparison.Ordinal))
            {
                throw new InvalidDataException(L.F($"Der Routenname „{route.FileName}“ ist ungültig."));
            }

            if (route.RequiredAmounts.Count != GameDefinitions.Goods.Length
                || (route.ReturnAmounts?.Count ?? GameDefinitions.Goods.Length) != GameDefinitions.Goods.Length)
                throw new InvalidDataException(L.F($"Für {route.FileName} fehlen berechnete Warenmengen."));
            pendingFiles.Add((route.FileName, CreateRouteFile(route)));
        }

        Directory.CreateDirectory(directory);
        var usedFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach ((string desiredFileName, byte[] contents) in pendingFiles)
        {
            string targetPath = GetUniqueRouteFilePath(directory, desiredFileName, usedFileNames);
            File.WriteAllBytes(targetPath, contents);
        }
    }

    private static string GetUniqueRouteFilePath(
        string directory,
        string desiredFileName,
        HashSet<string> usedFileNames)
    {
        string baseName = Path.GetFileNameWithoutExtension(desiredFileName);
        string extension = Path.GetExtension(desiredFileName);
        string candidateFileName = desiredFileName;
        string candidatePath = Path.Combine(directory, candidateFileName);
        long suffix = -1;
        while (File.Exists(candidatePath) || usedFileNames.Contains(candidateFileName))
        {
            suffix++;
            candidateFileName = $"{baseName}{suffix}{extension}";
            candidatePath = Path.Combine(directory, candidateFileName);
        }

        usedFileNames.Add(candidateFileName);
        return candidatePath;
    }

    private static byte[] CreateRouteFile(RoutePlan route)
    {
        if (route.HubArrayIndex is < 0 or > byte.MaxValue
            || route.DestinationArrayIndex is < 0 or > byte.MaxValue)
        {
            throw new InvalidDataException(L.F($"Für {route.FileName} ist ein ungültiger Stadtindex vorhanden."));
        }

        if (route.HubArrayIndex == route.DestinationArrayIndex)
            throw new InvalidDataException(L.F($"Für {route.FileName} dürfen Start- und Zielstadt nicht identisch sein."));

        byte[] uncompressed = new byte[StopSize * StopCount];
        WriteStop(uncompressed, 0, route.HubArrayIndex, NormalAction);
        WriteMaximumAmounts(uncompressed, 0, -MaxAmount);

        WriteStop(uncompressed, StopSize, route.HubArrayIndex, StartWithRepairAction);
        WriteLoadAmounts(uncompressed, StopSize, route.RequiredAmounts);

        WriteStop(uncompressed, StopSize * 2, route.DestinationArrayIndex, NormalAction);
        WriteMaximumAmounts(uncompressed, StopSize * 2, -MaxAmount);
        WriteStop(uncompressed, StopSize * 3, route.DestinationArrayIndex, NormalAction);
        if (route.ReturnAmounts is not null)
            WriteLoadAmounts(uncompressed, StopSize * 3, route.ReturnAmounts);
        for (int good = 0; good < (route.RationedGoods?.Count ?? 0); good++)
        {
            if (!route.RationedGoods![good])
                continue;
            WriteAmount(uncompressed, StopSize * 2, good, MaxAmount);
            WriteAmount(uncompressed, StopSize * 3, good, -route.RequiredAmounts[good]);
        }

        return Compress(uncompressed);
    }

    private static void WriteStop(byte[] route, int offset, int townArrayIndex, byte action)
    {
        route[offset + 2] = (byte)townArrayIndex;
        route[offset + 3] = action;
        for (int goodIndex = 0; goodIndex < GameDefinitions.Goods.Length; goodIndex++)
            route[offset + WareOrderOffset + goodIndex] = (byte)goodIndex;
    }

    private static void WriteMaximumAmounts(byte[] route, int offset, int amount)
    {
        for (int goodIndex = 0; goodIndex < GameDefinitions.Goods.Length; goodIndex++)
            WriteAmount(route, offset, goodIndex, amount);
    }

    private static void WriteLoadAmounts(byte[] route, int offset, IReadOnlyList<int> amounts)
    {
        for (int goodIndex = 0; goodIndex < amounts.Count; goodIndex++)
        {
            if (amounts[goodIndex] < 0)
                throw new InvalidDataException(L.F($"Die berechnete Menge für Ware {goodIndex} ist negativ."));
            WriteAmount(route, offset, goodIndex, amounts[goodIndex]);
        }
    }

    private static void WriteAmount(byte[] route, int offset, int goodIndex, int amount)
    {
        BinaryPrimitives.WriteInt32LittleEndian(
            route.AsSpan(offset + WareAmountsOffset + goodIndex * sizeof(int), sizeof(int)),
            amount);
    }

    private static byte[] Compress(byte[] input)
    {
        int compressedLength = checked((input.Length * 9 + 7) / 8);
        byte[] output = new byte[sizeof(int) + compressedLength];
        BinaryPrimitives.WriteInt32LittleEndian(output, input.Length);

        int bitOffset = sizeof(int) * 8;
        foreach (byte value in input)
        {
            bitOffset++;
            for (int bit = 0; bit < 8; bit++, bitOffset++)
            {
                if ((value & (1 << bit)) != 0)
                    output[bitOffset / 8] |= (byte)(1 << (bitOffset % 8));
            }
        }

        return output;
    }

    private static string GetTownAbbreviation(TownId townId)
    {
        string name = townId.ToString();
        if (townId == TownId.Unknown || name.Length < 3)
            throw new InvalidDataException(L.F($"Für die Stadt „{townId}“ ist keine Routenabkürzung verfügbar."));

        return name[..3];
    }
}
