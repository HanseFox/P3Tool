using System.Globalization;

namespace Diagnostic;

public enum Language { German, English, French }

/// <summary>
/// Übersetzt die Texte des Programms. Schlüssel ist immer der deutsche Text aus dem Quelltext; ohne Übersetzung
/// bleibt er stehen. Die Sprache wird einmal beim Start gewählt, denn viele Texte stehen in statischen Feldern.
/// </summary>
public static class L
{
    private static Dictionary<string, string> _texts = new();
    private static Dictionary<string, string> _originals = new();

    public static Language Current { get; private set; } = Language.German;

    /// <summary>Wählt Sprache, Texte und Zahlenformat.</summary>
    public static void Use(Language language, Dictionary<string, string> texts)
    {
        Current = language;
        // Französische Anführungszeichen und Doppelpunkte dürfen nicht allein in die nächste Zeile rutschen.
        if (language == Language.French)
            texts = texts.ToDictionary(pair => pair.Key, pair => pair.Value.Replace("« ", "«\u00A0").Replace(" »", "\u00A0»").Replace(" :", "\u00A0:"));
        _texts = texts;
        _originals = new();
        foreach ((string original, string text) in texts)
            _originals.TryAdd(text, original);

        string code = language switch { Language.English => "en", Language.French => "fr", _ => "de" };
        CultureInfo culture = CultureInfo.CurrentCulture.TwoLetterISOLanguageName == code
            ? CultureInfo.CurrentCulture
            : CultureInfo.GetCultureInfo(language switch { Language.English => "en-GB", Language.French => "fr-FR", _ => "de-DE" });
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
    }

    /// <summary>Übersetzt einen festen Text.</summary>
    public static string T(string text) => _texts.GetValueOrDefault(text, text);

    /// <summary>Übersetzt einen Text mit eingesetzten Werten; Schlüssel ist er mit {0}, {1} … an deren Stelle.</summary>
    public static string F(FormattableString text) =>
        string.Format(CultureInfo.CurrentCulture, _texts.GetValueOrDefault(text.Format, text.Format), text.GetArguments());

    /// <summary>Deutscher Schlüssel eines angezeigten Textes, für gespeicherte Einstellungen.</summary>
    public static string Original(string text) => _originals.GetValueOrDefault(text, text);
}
