namespace P3Tool.Calculation;

public enum ConvoyShipType
{
    Kraier,
    Schnigge,
    Holk,
    Kogge
}

/// <summary>Fahrzeiten auf See nach der Ankunftsrechnung des Spiels (Spielcode 0x005169C0 und 0x00518900 ff.).</summary>
public static class SeaTravel
{
    /// <summary>Einlaufen und Auslaufen dauern je einen Vierteltag, jeder Halt der Route einen weiteren.</summary>
    public const double HarborDaysPerStop = 0.25, HarborDaysPerPort = 0.5;

    private const int UnitsPerDay = 256, FullCondition = 256;

    /// <summary>Tempo eines Schiffs ab 70 % Zustand; volle Ladung kostet 15 %. Der Kapitän zählt nicht.</summary>
    public static int GetSpeed(ConvoyShipType type, int loadPercentage)
    {
        int typeSpeed = type switch
        {
            ConvoyShipType.Kraier => 693,
            ConvoyShipType.Schnigge => 635,
            ConvoyShipType.Holk => 578,
            ConvoyShipType.Kogge => 520,
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
        if (loadPercentage is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(loadPercentage));
        int loaded = (4096 - 614 * loadPercentage / 100) * typeSpeed >> 12;
        return loaded * FullCondition >> 10;
    }

    /// <summary>Fahrzeit in Tagen von Hafen zu Hafen für eine Wegstrecke des Spiels.</summary>
    public static double GetDays(int distance, ConvoyShipType type, int loadPercentage) =>
        distance * 8 / GetSpeed(type, loadPercentage) / (double)UnitsPerDay;

    /// <summary>Wegstrecke zu einer Kraier-Fahrzeit ohne Ladung; so sind die Werte der Datei Distances.csv angegeben.</summary>
    public static int GetDistance(double kraierDays) =>
        (int)Math.Round(kraierDays * UnitsPerDay * GetSpeed(ConvoyShipType.Kraier, 0) / 8);

    /// <summary>Kogge und Holk kommen nicht in Flussstädte (Köln, Thorn, Nowgorod).</summary>
    public static bool CanEnter(ConvoyShipType type, bool isRiverTown) =>
        !isRiverTown || type is ConvoyShipType.Kraier or ConvoyShipType.Schnigge;

    /// <summary>Dauer eines Umlaufs zwischen zwei Häfen: Hin- und Rückfahrt, Ein- und Auslaufen und alle Halte.</summary>
    public static double GetCycleDays(int outward, int homeward, ConvoyShipType slowestShip, int loadPercentage, int stopCount) =>
        GetCycleDays(outward, homeward, slowestShip, loadPercentage, loadPercentage, stopCount);

    /// <summary>Wie oben, mit eigener Auslastung für die Hin- und die Rückfahrt.</summary>
    public static double GetCycleDays(int outward, int homeward, ConvoyShipType slowestShip, int outwardLoad, int homewardLoad, int stopCount)
    {
        if (outward < 0 || homeward < 0)
            throw new ArgumentOutOfRangeException(nameof(outward));
        if (stopCount < 1)
            throw new ArgumentOutOfRangeException(nameof(stopCount));
        return GetDays(outward, slowestShip, outwardLoad) + GetDays(homeward, slowestShip, homewardLoad)
            + 2 * HarborDaysPerPort + HarborDaysPerStop * stopCount;
    }
}
