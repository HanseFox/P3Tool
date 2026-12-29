using System.Text;
using System.Text.RegularExpressions;

namespace P3Tool.Tests;

/// <summary>
/// Sammelt alle deutschen Texte aus L.T, L.F, {local:T …}, den Tabellentiteln und dem Feldkatalog
/// und vergleicht sie mit den Übersetzungen in src/P3Tool/Texte.
/// </summary>
internal static class TextKeys
{
    public static string? FindSourceDirectory()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "P3Tool", "Texte")))
                return Path.Combine(directory.FullName, "src");
        }

        return null;
    }

    /// <summary>Text → erste Fundstelle.</summary>
    public static Dictionary<string, string> Collect(string source)
    {
        var keys = new Dictionary<string, string>();
        IEnumerable<string> files = new[] { "Diagnostic", "P3Tool", "WallBuildingReminder" }
            .SelectMany(project => Directory.GetFiles(Path.Combine(source, project), "*", SearchOption.AllDirectories))
            .Where(file => !Regex.IsMatch(file, @"[\\/](obj|bin)[\\/]")).Order();
        foreach (string file in files)
        {
            string name = Path.GetFileName(file);
            void Add(string key) => keys.TryAdd(key, name);
            switch (Path.GetExtension(file))
            {
                case ".cs":
                    string code = File.ReadAllText(file);
                    foreach (Match match in Regex.Matches(code, @"\bL\.T\(""((?:[^""\\]|\\.)*)""\)"))
                        Add(Unescape(match.Groups[1].Value));
                    foreach (Match match in Regex.Matches(code, @"\bL\.F\(\$"""))
                        Add(ReadFormat(code, match.Index + match.Length));
                    break;
                case ".xaml":
                    string xaml = File.ReadAllText(file);
                    foreach (Match match in Regex.Matches(xaml, @"\{local:T '((?:[^'\\]|\\.)*)'\}"))
                        Add(System.Net.WebUtility.HtmlDecode(Regex.Replace(match.Groups[1].Value, @"\\(.)", "$1")));
                    foreach (Match match in Regex.Matches(xaml, @"ColumnChooser\.Title=""([^""]*)"""))
                        Add(System.Net.WebUtility.HtmlDecode(match.Groups[1].Value));
                    break;
            }
        }

        foreach (GameRecordType record in GameFieldCatalog.Records.Values)
        {
            keys.TryAdd(record.Title, "GameFields.txt");
            foreach (GameField field in record.Fields)
            {
                foreach (string text in new[] { field.Name, field.Note }.Concat(field.EnumNames))
                    if (text.Length > 0)
                        keys.TryAdd(text, "GameFields.txt");
            }
        }

        return keys;
    }

    /// <summary>Fehlende oder unpassende Übersetzungen, dazu nicht mehr benutzte Einträge.</summary>
    public static List<string> FindErrors(string source, Dictionary<string, string> keys)
    {
        var errors = new List<string>();
        var known = new HashSet<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(source, "P3Tool", "Texte"), "*.txt"))
        {
            string[] lines = File.ReadAllLines(file).Where(line => line.Length > 0 && line[0] != '#').ToArray();
            for (int index = 0; index < lines.Length; index += 3)
            {
                if (index + 2 >= lines.Length || !lines[index].StartsWith("de: ") || !lines[index + 1].StartsWith("en: ") || !lines[index + 2].StartsWith("fr: "))
                {
                    errors.Add($"{Path.GetFileName(file)}: Reihenfolge de/en/fr gestört bei „{lines[index]}“");
                    break;
                }

                string original = lines[index][4..].Replace(@"\n", "\n").Replace(@"\s", " ");
                if (!known.Add(original))
                    errors.Add($"doppelt: {original}");
                if (!keys.ContainsKey(original))
                    errors.Add($"unbenutzt: {original}");
                foreach (string line in lines[(index + 1)..(index + 3)])
                {
                    if (line.Length <= 4)
                        errors.Add($"leer: {original}");
                    if (GetPlaceholders(original) != GetPlaceholders(line[4..]))
                        errors.Add($"Platzhalter: {original} -> {line}");
                }
            }
        }

        errors.AddRange(keys.Where(entry => !known.Contains(entry.Key)).Select(entry => $"fehlt ({entry.Value}): {Escape(entry.Key)}"));
        return errors;
    }

    public static string Escape(string text)
    {
        text = text.Replace("\n", @"\n");
        if (text.StartsWith(' '))
            text = @"\s" + text[1..];
        return text.EndsWith(' ') ? text[..^1] + @"\s" : text;
    }

    private static string GetPlaceholders(string text) =>
        string.Join(" ", Regex.Matches(text, @"\{(\d+)[^}]*\}").Select(match => match.Groups[1].Value).Distinct().Order());

    private static string Unescape(string text) => Regex.Replace(text, @"\\(u[0-9A-Fa-f]{4}|.)", match => match.Value[1] switch
    {
        'n' => "\n",
        'r' => "\r",
        't' => "\t",
        'u' => ((char)Convert.ToInt32(match.Value[2..], 16)).ToString(),
        char other => other.ToString()
    });

    /// <summary>Bildet aus einem interpolierten Text den Schlüssel mit {0}, {1:N0} … wie der Compiler.</summary>
    private static string ReadFormat(string code, int position)
    {
        var result = new StringBuilder();
        var text = new StringBuilder();
        int count = 0;
        while (code[position] != '"')
        {
            if (code[position] == '\\')
            {
                text.Append(code, position, 2);
                position += 2;
            }
            else if (code[position] is '{' or '}' && code[position + 1] == code[position])
            {
                text.Append(code, position, 2);
                position += 2;
            }
            else if (code[position] == '{')
            {
                result.Append(Unescape(text.ToString()));
                text.Clear();
                int end = FindEnd(code, position + 1, out int suffix);
                result.Append('{').Append(count++).Append(code, suffix, end - suffix).Append('}');
                position = end + 1;
            }
            else
            {
                text.Append(code[position++]);
            }
        }

        return result.Append(Unescape(text.ToString())).ToString();
    }

    // Sucht das Ende eines Platzhalters; suffix zeigt auf den Beginn der Formatangabe oder auf das Ende.
    private static int FindEnd(string code, int position, out int suffix)
    {
        int depth = 0;
        suffix = -1;
        for (; ; position++)
        {
            char current = code[position];
            if (current == '"' && suffix < 0)
            {
                bool interpolated = code[position - 1] == '$';
                for (position++; code[position] != '"'; position++)
                {
                    if (code[position] == '\\')
                        position++;
                    else if (interpolated && code[position] == '{')
                        position = FindEnd(code, position + 1, out _);
                }
            }
            else if (current == '\'' && suffix < 0)
            {
                position += code[position + 1] == '\\' ? 3 : 2;
            }
            else if (current is '(' or '[' or '{')
            {
                depth++;
            }
            else if (current is ')' or ']' || current == '}' && depth > 0)
            {
                depth--;
            }
            else if (current == '}')
            {
                if (suffix < 0)
                    suffix = position;
                return position;
            }
            else if (current is ':' or ',' && depth == 0 && suffix < 0)
            {
                suffix = position;
            }
        }
    }
}
