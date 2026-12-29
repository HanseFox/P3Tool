using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace P3Tool.Services;

/// <summary>
/// Sprache der Oberfläche: fest gewählt oder wie die laufende Spielversion. Ein Wechsel startet P3Tool neu,
/// weil viele Texte nur einmal beim Start entstehen.
/// </summary>
public static class AppLanguage
{
    public const string Automatic = "auto";
    private const string LanguageArgument = "--language", PageArgument = "--page";

    /// <summary>Auswahl in den Einstellungen mit den Namen in der jeweiligen Sprache.</summary>
    public static readonly (string Code, Language Language, string Name)[] All =
    {
        ("de", Language.German, "Deutsch"), ("en", Language.English, "English"), ("fr", Language.French, "Français")
    };

    /// <summary>Seite, die nach einem Neustart wieder zu sehen sein soll.</summary>
    public static string? StartPage { get; private set; }

    /// <summary>Wählt die Sprache vor dem Laden der Oberfläche.</summary>
    public static void Initialize()
    {
        string[] arguments = Environment.GetCommandLineArgs();
        StartPage = GetArgument(arguments, PageArgument);
        (string? setting, string? lastGame) = ReadSettings();
        Language language = Find(GetArgument(arguments, LanguageArgument))
            ?? Find(setting)
            ?? DetectRunningGame()
            ?? Find(lastGame)
            ?? Find(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)
            ?? Language.English;
        L.Use(language, LoadTexts(language));
    }

    public static string GetCode(Language language) => All.First(entry => entry.Language == language).Code;

    public static Language? Find(string? code) =>
        All.Where(entry => entry.Code == code).Select(entry => (Language?)entry.Language).FirstOrDefault();

    /// <summary>Startet P3Tool in einer anderen Sprache neu und zeigt wieder dieselbe Seite.</summary>
    public static void Restart(Language language, string page)
    {
        if (Environment.ProcessPath is not string path)
            return;
        Process.Start(new ProcessStartInfo(path) { ArgumentList = { LanguageArgument, GetCode(language), PageArgument, page } });
        System.Windows.Application.Current.Shutdown();
    }

    /// <summary>Texte aus den eingebetteten Dateien; je Eintrag drei Zeilen mit de:, en: und fr:.</summary>
    public static Dictionary<string, string> LoadTexts(Language language)
    {
        var texts = new Dictionary<string, string>();
        if (language == Language.German)
            return texts;

        Assembly assembly = typeof(AppLanguage).Assembly;
        string prefix = GetCode(language) + ": ", original = string.Empty;
        foreach (string name in assembly.GetManifestResourceNames().Where(name => name.StartsWith("Texte.", StringComparison.Ordinal)))
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            while (reader.ReadLine() is string line)
            {
                if (line.StartsWith("de: ", StringComparison.Ordinal))
                    original = Unescape(line[4..]);
                else if (line.StartsWith(prefix, StringComparison.Ordinal))
                    texts[original] = Unescape(line[4..]);
            }
        }

        return texts;
    }

    // Leerzeichen am Rand stehen als \s, damit kein Editor sie entfernt.
    private static string Unescape(string text) => text.Replace(@"\n", "\n").Replace(@"\s", " ");

    private static string? GetArgument(string[] arguments, string name)
    {
        int index = Array.IndexOf(arguments, name);
        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
    }

    private static (string? Setting, string? LastGame) ReadSettings()
    {
        try
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "P3Tool", "app-settings.json");
            if (!File.Exists(path))
                return default;
            using JsonDocument settings = JsonDocument.Parse(File.ReadAllText(path));
            string? Get(string name) => settings.RootElement.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() : null;
            return (Get("Language"), Get("LastGameLanguage"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return default;
        }
    }

    /// <summary>Sprache des laufenden Spiels nach dem Zeitstempel seiner Programmdatei.</summary>
    public static Language? DetectRunningGame()
    {
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (!Regex.IsMatch(process.ProcessName, "patri", RegexOptions.IgnoreCase) || process.MainModule?.FileName is not string path)
                        continue;
                    using var reader = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
                    reader.BaseStream.Position = 0x3C;
                    reader.BaseStream.Position = reader.ReadUInt32() + 8;
                    if (GameBuild.Find(reader.ReadUInt32()) is GameBuild build)
                        return build.Language;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException
                    or System.ComponentModel.Win32Exception)
                {
                    // Geschützte oder gerade beendete Programme zählen nicht.
                }
            }
        }

        return null;
    }
}
