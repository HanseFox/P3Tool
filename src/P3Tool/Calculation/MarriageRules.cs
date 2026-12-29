using Diagnostic;

namespace P3Tool.Calculation;

/// <summary>Heiratsvermittler und Mitgift nach dem Spielcode (0x004E8234 und 0x004E7C74, siehe PROJECT_NOTES.md).</summary>
public static class MarriageRules
{
    private const int CompanyValueStep = 10_000, HighestPart = 30, LowestScore = 20;
    /// <summary>Ab diesem Kampfruf schreibt der Vermittler nicht mehr.</summary>
    public const int HighestBattleFame = 20;

    /// <summary>Punkte des Händlers; null, wenn der Vermittler auf keinen Fall schreibt.</summary>
    public static int? GetScore(int companyValue, double totalReputation, double battleFame)
    {
        int value = companyValue / CompanyValueStep, fame = (int)Math.Floor(battleFame);
        if (value < 1 || fame >= HighestBattleFame)
            return null;
        int score = Math.Min(value, HighestPart) + (int)Math.Min(totalReputation, HighestPart) + (fame >= 10 ? -fame : 10);
        return score < LowestScore ? null : score;
    }

    /// <summary>Wahrscheinlichkeit je Prüfung: Die Punkte müssen vier Zufallswerte von 0 bis 15 zusammen erreichen.</summary>
    public static double GetLetterChance(int? score)
    {
        if (score is not int points)
            return 0;
        int hits = 0;
        for (int value = 0; value < 0x10000; value++)
        {
            if ((value & 15) + (value >> 4 & 15) + (value >> 8 & 15) + (value >> 12) <= points)
                hits++;
        }

        return hits / (double)0x10000;
    }

    /// <summary>Schiffstypen der Mitgift (Reihenfolge von <see cref="ShipbuildingCalculator.TypeNames"/>).</summary>
    /// <param name="capacityPoints">Je Schiff ein Punkt für volle 20 Last Laderaum.</param>
    public static IReadOnlyList<int> GetDowryShips(int capacityPoints, int bonus) => Math.Max(0, capacityPoints - bonus) switch
    {
        <= 5 => new[] { 0 },
        6 => new[] { 1 },
        7 or 9 => new[] { 2 },
        8 => new[] { 1, 0 },
        10 => new[] { 2, 0 },
        _ => new[] { 2, 1 }
    };

    /// <summary>Schlechtester und bester Zustand der Mitgiftschiffe in Prozent; ein Zufallswert von 0 bis 3 zieht etwas ab.</summary>
    public static (int Lowest, int Highest) GetDowryCondition(int bonus) => (Condition(bonus - 3), Condition(bonus));

    private static int Condition(int points) => (int)Math.Round((23 + 3 * points) / 32.0 * 100);
}
