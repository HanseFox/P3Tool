using System.Globalization;
using System.IO;
using Diagnostic;
using P3Tool.Calculation;

namespace P3Tool.Services;

public static class DistanceMatrixRepository
{
    private static readonly int TownCount = GameDefinitions.TownNamesDe.Count;

    public static DistanceMatrix Load(string path)
    {
        DelimitedTable table = DelimitedTableReader.ReadSemicolonSeparated(path);
        int fromTownIdColumn = GetColumn(table.Headers, "FromTownId", path);
        int[] distanceColumns = Enumerable.Range(0, table.Headers.Length)
            .Where(index => table.Headers[index].StartsWith("ToTown_", StringComparison.Ordinal))
            .ToArray();
        if (table.Rows.Count != TownCount)
            throw new InvalidDataException(
                L.F($"Die Distanzdatei muss {TownCount} Stadtzeilen enthalten; gefunden wurden {table.Rows.Count}."));
        if (distanceColumns.Length != TownCount)
            throw new InvalidDataException(L.F($"Die Distanzdatei muss {TownCount} Zielstadtspalten enthalten."));
        if (distanceColumns.Any(index => !table.Headers[index].EndsWith("_Days_Crayer_0pct", StringComparison.Ordinal)))
            throw new InvalidDataException(L.T("Die Distanzspalten müssen Fahrzeiten für einen Kraier/Crayer bei 0% Beladung enthalten."));

        int[] columnTownIds = distanceColumns
            .Select(index => ParseTownColumnId(table.Headers[index], path))
            .ToArray();
        if (columnTownIds.Distinct().Count() != TownCount)
            throw new InvalidDataException(L.T("Die Stadt-IDs in der Kopfzeile sind nicht eindeutig."));

        var distances = new double[TownCount, TownCount];
        var rowTownIds = new HashSet<int>();
        CultureInfo distanceCulture = CultureInfo.GetCultureInfo("de-DE");

        foreach (string[] fields in table.Rows)
        {
            int rowTownId = ParseTownId(fields[fromTownIdColumn], path);
            if (!rowTownIds.Add(rowTownId))
                throw new InvalidDataException(L.F($"Die Stadt-ID {rowTownId} kommt in der Distanzmatrix mehrfach vor."));

            for (int column = 0; column < TownCount; column++)
            {
                if (!double.TryParse(
                        fields[distanceColumns[column]],
                        NumberStyles.AllowDecimalPoint,
                        distanceCulture,
                        out double distance)
                    || !double.IsFinite(distance)
                    || distance < 0)
                {
                    throw new InvalidDataException(
                        L.F($"Ungültiger Distanzwert in Zeile {rowTownId}, Spalte {columnTownIds[column]}."));
                }

                distances[rowTownId, columnTownIds[column]] = distance;
            }
        }

        if (!rowTownIds.SetEquals(columnTownIds))
            throw new InvalidDataException(L.T("Die Stadt-IDs der Zeilen und Spalten stimmen nicht überein."));

        for (int from = 0; from < TownCount; from++)
        {
            if (Math.Abs(distances[from, from]) > 0.000001)
                throw new InvalidDataException(L.F($"Die Entfernung einer Stadt zu sich selbst muss 0 sein (Stadt-ID {from})."));

            for (int to = from + 1; to < TownCount; to++)
            {
                if (Math.Abs(distances[from, to] - distances[to, from]) > 0.000001)
                    throw new InvalidDataException(L.F($"Die Distanzen zwischen Stadt {from} und {to} sind nicht symmetrisch."));
            }
        }

        return new DistanceMatrix(distances);
    }

    private static int GetColumn(string[] headers, string name, string path)
    {
        int index = Array.IndexOf(headers, name);
        return index >= 0
            ? index
            : throw new InvalidDataException(L.F($"In {Path.GetFileName(path)} fehlt die Spalte '{name}'."));
    }

    private static int ParseTownColumnId(string header, string path)
    {
        const string prefix = "ToTown_";
        if (!header.StartsWith(prefix, StringComparison.Ordinal))
            throw new InvalidDataException(L.F($"Ungültige Zielstadt-Spalte in {Path.GetFileName(path)}: '{header}'."));

        int separator = header.IndexOf('_', prefix.Length);
        if (separator < 0)
            throw new InvalidDataException(L.F($"Ungültige Zielstadt-Spalte in {Path.GetFileName(path)}: '{header}'."));

        return ParseTownId(header[prefix.Length..separator], path);
    }

    private static int ParseTownId(string value, string path)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int townId)
            || townId < 0
            || townId >= TownCount)
        {
            throw new InvalidDataException(L.F($"Ungültige Stadt-ID in {Path.GetFileName(path)}: '{value}'."));
        }

        return townId;
    }
}
