using Diagnostic;

namespace P3Tool.Calculation;

/// <summary>Wie dicht der Spieler seine Städte bebaut.</summary>
public enum BuildingStyle
{
    /// <summary>Ohne festes Muster; es gilt ein einstellbarer Durchschnittswert für alle Städte.</summary>
    Organic,
    /// <summary>Betriebe und Häuser in Sechserblöcken.</summary>
    Blocks,
    /// <summary>Lückenlos („türkisch“), fast ohne Straßen.</summary>
    Seamless
}

/// <summary>
/// Größte Einwohnerzahl einer Stadt aus ihrer Baufläche. Geeicht an Köln: 67.500 Einwohner bei lückenloser Bebauung ohne Fischer
/// (Patrizierforum). Damit trifft die Rechnung auch die übrigen dort genannten Werte: Stockholm 75.000 ± 5.000, Riga 66.000 bis 67.700
/// und durchschnittlich 63.700 je Stadt in einem voll ausgebauten Spiel mit 24 Städten.
/// </summary>
public static class TownSize
{
    private const double CitizensPerCell = 67_500 / 14_474.0;
    // Ein Fischerhaus ernährt 120 Menschen, die aber selbst Wohnraum brauchen; laut Forum bleiben 6.000 bis 8.000 je Stadt.
    private const int CitizensPerFisher = 110;
    // Verhältnis der Forumswerte beider Bauweisen: 50.000/65.000, 46.000/60.000, 43.000/55.000.
    private const double BlockShare = 0.77;
    // Ersatz, falls die Stadtkarte nicht lesbar ist.
    private const int AverageSeamless = 63_700;

    /// <param name="organic">Einwohnerzahl, die ohne festes Baumuster gelten soll.</param>
    public static int GetLargest(TownSnapshot town, TownDetails? details, BuildingStyle style, int organic)
    {
        if (style == BuildingStyle.Organic)
            return organic;
        double citizens = AverageSeamless;
        if (details?.Land is { Cells: > 0 } land)
        {
            bool hasFishers = town.GetWareProductionMarker(GoodId.Fish).Length > 0 || town.GetWareProductionMarker(GoodId.WhaleOil).Length > 0;
            citizens = land.Cells * CitizensPerCell + (hasFishers ? land.FisherPlaces * CitizensPerFisher : 0);
        }

        return (int)Math.Round(citizens * (style == BuildingStyle.Blocks ? BlockShare : 1) / 100) * 100;
    }
}
