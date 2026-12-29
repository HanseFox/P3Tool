using Diagnostic;

namespace P3Tool.Calculation;

public enum SeizedShip { None, Snaikka, Crayer }

/// <summary>
/// Pfändung eines ausgefallenen Kredits (Spielcode 0x0053EEC0): Über 15.000 gibt es ein neues Schiff mit Waren, darunter nur Waren
/// ins Kontor. Was sich nicht in Waren umrechnen oder laden lässt, zahlt das Spiel bar aus.
/// </summary>
public static class LoanSeizure
{
    public const int SnaikkaValue = 15_000, CrayerValue = 20_000;

    /// <summary>Anteil an der Rückzahlung in 256steln; das Spiel würfelt ihn beim Vergeben aus.</summary>
    private const int LowestShare = 128, HighestShare = 205;

    /// <summary>Je zwei Ränge des Schuldners drei Waren, von denen es zwei gibt; der Tag entscheidet, welche.</summary>
    private static readonly GoodId[][] Goods =
    {
        new[] { GoodId.Grain, GoodId.Fish, GoodId.Timber },
        new[] { GoodId.Beer, GoodId.Meat, GoodId.Wool },
        new[] { GoodId.Wine, GoodId.Skins, GoodId.Cloth },
        new[] { GoodId.Spices, GoodId.Skins, GoodId.Honey }
    };

    public static SeizedShip GetShip(int value) =>
        value > CrayerValue ? SeizedShip.Crayer : value > SnaikkaValue ? SeizedShip.Snaikka : SeizedShip.None;

    /// <summary>Wert der Waren und des Bargelds neben dem Schiff.</summary>
    public static int GetRest(int value) =>
        value - GetShip(value) switch { SeizedShip.Crayer => CrayerValue, SeizedShip.Snaikka => SnaikkaValue, _ => 0 };

    /// <summary>
    /// Wahrscheinlichkeit in Prozent für Schnigge und Kraier, falls der Kredit ausfällt. Der verlorene Anteil ist
    /// 51 + (Zufallsbyte mod 78) von 256 (Spielcode 0x0051D3EB).
    /// </summary>
    public static (double Snaikka, double Crayer) GetShipChances(int repayment)
    {
        ILookup<SeizedShip, int> results = Enumerable.Range(0, 256)
            .ToLookup(random => GetShip((int)(repayment * (long)(HighestShare - random % 78) / 256)));
        return (results[SeizedShip.Snaikka].Count() / 2.56, results[SeizedShip.Crayer].Count() / 2.56);
    }

    /// <summary>Laderaum des gepfändeten Schiffs in Last; es entscheidet die Werft der Stadt am Tag der Pfändung.</summary>
    public static int GetCapacity(SeizedShip ship, SeizedShipQuality quality) => ship == SeizedShip.Crayer
        ? ShipbuildingCalculator.GetCapacity(1, quality.CrayerLevel, quality.CrayerBonus)
        : ShipbuildingCalculator.GetCapacity(0, quality.SnaikkaLevel, quality.SnaikkaBonus);

    public static IReadOnlyList<GoodId> GetGoods(int rank) => Goods[rank / 2 & 3];

    /// <summary>Kleinste Rückzahlung, bei der die Pfändung mehr als diesen Wert bringt: im besten Fall und in jedem Fall.</summary>
    public static (int Possible, int Certain) GetRepayments(int value) =>
        (DivideUp((value + 1) * 256, HighestShare), DivideUp((value + 1) * 256, LowestShare));

    private static int DivideUp(int value, int divisor) => (value + divisor - 1) / divisor;
}
