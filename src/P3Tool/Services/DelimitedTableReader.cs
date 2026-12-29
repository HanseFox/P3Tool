using System.IO;

namespace P3Tool.Services;

internal sealed record DelimitedTable(string[] Headers, IReadOnlyList<string[]> Rows);

internal static class DelimitedTableReader
{
    public static DelimitedTable ReadSemicolonSeparated(string path)
    {
        string[] lines = File.ReadAllLines(path);
        if (lines.Length == 0)
            throw new InvalidDataException(L.F($"Die Tabelle {Path.GetFileName(path)} ist leer."));

        string[] headers = ParseLine(lines[0]);
        if (headers.Length == 0 || headers.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException(L.F($"Die Tabelle {Path.GetFileName(path)} enthält leere Spaltenüberschriften."));
        if (headers.Distinct(StringComparer.Ordinal).Count() != headers.Length)
            throw new InvalidDataException(L.F($"Die Tabelle {Path.GetFileName(path)} enthält doppelte Spaltenüberschriften."));

        var rows = new List<string[]>(lines.Length - 1);
        for (int lineIndex = 1; lineIndex < lines.Length; lineIndex++)
        {
            if (string.IsNullOrWhiteSpace(lines[lineIndex]))
                continue;

            string[] fields = ParseLine(lines[lineIndex]);
            if (fields.Length != headers.Length)
            {
                throw new InvalidDataException(
                    L.F($"Zeile {lineIndex + 1} in {Path.GetFileName(path)} enthält {fields.Length} Felder; erwartet wurden {headers.Length}."));
            }

            rows.Add(fields);
        }

        return new DelimitedTable(headers, rows);
    }

    private static string[] ParseLine(string line)
    {
        var fields = new List<string>();
        var field = new System.Text.StringBuilder();
        bool inQuotes = false;
        bool quoteClosed = false;

        for (int i = 0; i < line.Length; i++)
        {
            char current = line[i];
            if (inQuotes)
            {
                if (current != '"')
                {
                    field.Append(current);
                }
                else if (i + 1 < line.Length && line[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = false;
                    quoteClosed = true;
                }

                continue;
            }

            if (current == ';')
            {
                fields.Add(field.ToString());
                field.Clear();
                quoteClosed = false;
            }
            else if (current == '"' && field.Length == 0 && !quoteClosed)
            {
                inQuotes = true;
            }
            else if (quoteClosed && !char.IsWhiteSpace(current))
            {
                throw new InvalidDataException(L.T("Nach einem in Anführungszeichen gesetzten Feld folgt unerwarteter Text."));
            }
            else
            {
                field.Append(current);
            }
        }

        if (inQuotes)
            throw new InvalidDataException(L.T("Ein Tabellenfeld enthält ein nicht geschlossenes Anführungszeichen."));

        fields.Add(field.ToString());
        return fields.ToArray();
    }
}
