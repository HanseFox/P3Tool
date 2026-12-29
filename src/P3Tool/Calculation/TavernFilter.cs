namespace P3Tool.Calculation;

/// <summary>Welche Gastarten die Kneipen-Suche anzeigt und wann sie sie farbig unterscheidet.</summary>
public static class TavernFilter
{
    /// <summary>Ohne ein einziges Häkchen werden alle Gastarten angezeigt.</summary>
    public static bool IsShown(IReadOnlySet<string> selected, string kind) => selected.Count == 0 || selected.Contains(kind);

    /// <summary>Farben nur, wenn mehr als eine Gastart angezeigt wird.</summary>
    public static bool UseColors(IReadOnlySet<string> selected) => selected.Count != 1;
}
