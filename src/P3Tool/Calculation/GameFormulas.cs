using Diagnostic;

namespace P3Tool.Calculation;

/// <summary>Kreditrisiko nach Rang des Schuldners (P3-Insights-Doku, Kapitel „Grant Loan“).</summary>
public static class LoanCalculator
{
    /// <summary>Rückzahlungsbeträge, die Krämer bis Patrizier sicher aufbringen.</summary>
    public static readonly int[] SafeRepayments = { 5_000, 10_000, 15_000, 20_000, 25_000, 30_000 };

    /// <summary>Wahrscheinlichkeit eines Ausfalls in Prozent für den im Spiel angezeigten Rückzahlungsbetrag.</summary>
    public static double GetDefaultRisk(int rank, int repayment)
    {
        int excess = repayment - SafeRepayments[rank];
        return excess <= 0 ? 0 : Math.Min(100, 75L * ((excess + 1250L) / 1250) / 1024.0 * 100);
    }
}

/// <summary>Bestechung eines Ratsherrn im Badhaus (P3-Insights-Doku, Kapitel „Bribes“).</summary>
public static class BribeCalculator
{
    private static readonly int[] RankFactors = { 0, 1, 2, 3, 5, 7, 10, 15 };

    /// <summary>
    /// Kleinster und größter Betrag, den der Ratsherr erwarten kann; das Spiel würfelt dazwischen.
    /// Es zählt der Rang des Bestechenden in seiner Heimatstadt (Spielcode 0x00529E20).
    /// Ab dem Anderthalbfachen seiner Erwartung reagiert er besonders erfreut.
    /// </summary>
    public static (int Minimum, int Maximum, int Generous) GetRange(int rank, bool alreadyBribed)
    {
        int minimum = 500 * (4 * RankFactors[rank] + 16) * (alreadyBribed ? 2 : 1);
        int maximum = 500 * (4 * RankFactors[rank] + 26) * (alreadyBribed ? 2 : 1);
        return (minimum, maximum, maximum * 3 / 2);
    }
}

/// <summary>Gäste und Warenbedarf eines Festes (P3-Insights-Doku, Kapitel „Celebration“).</summary>
public static class CelebrationCalculator
{
    private static readonly (GoodId Good, int RawPerGuest)[] Demand =
    {
        (GoodId.Grain, 3), (GoodId.Meat, 2), (GoodId.Fish, 2), (GoodId.Beer, 2), (GoodId.Honey, 1), (GoodId.Wine, 2)
    };

    /// <summary>Preis für die Spielleute; er wird beim Ausrichten sofort bezahlt (Spielcode 0x005BB295).</summary>
    public static int GetPrice(int citizens) => citizens / 2 + 100;

    /// <summary>Von diesem Ansehen verschwindet jeden Tag ein Hundertstel (Spielcode 0x004F7BB0).</summary>
    public const double DailyReputationLoss = 0.01;

    /// <summary>Ansehen in der Stadt durch ein Fest, je nach Zahl der Waren, von denen genug im Kontor liegt (Spielcode 0x004F8EB0).</summary>
    public static double GetReputation(int sufficientGoods) => sufficientGoods switch
    {
        >= 6 => 1.5,
        >= 4 => 1,
        >= 2 => 0.5,
        _ => -1
    };

    /// <summary>Waren, von denen genug da ist; dafür zählt schon die Hälfte dessen, was die Gäste verbrauchen.</summary>
    public static int CountSufficientGoods(IReadOnlyList<int> rawStock, int guests) =>
        Demand.Count(entry => rawStock[(int)entry.Good] >= (long)guests * entry.RawPerGuest);

    /// <summary>Gäste, wenn von allen sechs Waren genug im Kontor liegt.</summary>
    public static int GetGuests(int citizens, double reputation)
    {
        int attendance = (int)Math.Clamp(39 + reputation, 0, 99);
        return Math.Max(5, (int)((long)citizens * Math.Clamp(attendance, 2, 99) / 100));
    }

    /// <summary>Bedarf je Ware in ganzen Last bzw. Fass; bei Hungersnot essen die Gäste doppelt so viel.</summary>
    public static IReadOnlyList<(GoodId Good, int Amount)> GetDemand(int guests, bool hasFamine) => Demand
        .Select(entry =>
        {
            int unit = GameDefinitions.Goods[(int)entry.Good].ScalingFactor;
            long raw = (long)guests * entry.RawPerGuest * (hasFamine ? 4 : 2);
            return (entry.Good, (int)((raw + unit - 1) / unit));
        })
        .ToList();
}

/// <summary>Material und ungefährer Preis eines Schiffsneubaus (Spielcode 0x0052B2C0).</summary>
public static class ShipbuildingCalculator
{
    public static readonly string[] TypeNames = { L.T("Schnigge"), L.T("Kraier"), L.T("Kogge"), L.T("Holk") };
    private static readonly GoodId[] Materials =
        { GoodId.Timber, GoodId.Cloth, GoodId.IronGoods, GoodId.Hemp, GoodId.Pitch };

    // Je Schiffstyp drei Stufen (Stufe 3 baut wie Stufe 2): Holz, Tuch, Eisenwaren, Hanf, Pech, Grundpreis.
    private static readonly int[,] Costs =
    {
        { 7, 3, 3, 3, 20, 7650 }, { 9, 3, 3, 3, 20, 8200 }, { 11, 3, 3, 3, 20, 8800 },
        { 12, 5, 5, 5, 30, 18270 }, { 14, 5, 5, 5, 30, 18720 }, { 16, 5, 5, 5, 30, 19890 },
        { 18, 3, 4, 4, 40, 16560 }, { 20, 3, 4, 4, 40, 16500 }, { 22, 3, 4, 4, 40, 17490 },
        { 30, 10, 10, 8, 50, 22968 }, { 33, 10, 10, 8, 50, 23040 }, { 36, 10, 10, 8, 50, 24840 }
    };

    // Baupunkte je Schiffstyp für die Stufen 0 bis 3; die letzte Zahl ist die Obergrenze.
    private static readonly int[,] BuildPoints =
    {
        { 15, 19, 23, 25 }, { 28, 31, 34, 35 }, { 45, 48, 52, 55 }, { 55, 59, 65, 70 }
    };

    /// <summary>Laderaum eines neuen Schiffs in Last (Spielcode 0x0052A8D0).</summary>
    public static int GetCapacity(int type, int level, int bonus) =>
        Math.Min(BuildPoints[type, Math.Clamp(level, 0, 3)] + bonus, BuildPoints[type, 3]);

    public static bool CanBuild(ShipyardInfo shipyard, int type) =>
        shipyard.Levels[type] is not null && (!shipyard.IsRiverTown || type < 2);

    public static IReadOnlyList<(GoodId Good, int Amount)> GetMaterials(ShipyardInfo shipyard, int type)
    {
        int row = type * 3 + Math.Min(shipyard.Levels[type] ?? 0, 2);
        return Materials.Select((good, column) => (good, Costs[row, column])).ToList();
    }

    /// <summary>
    /// Baupreis, wenn alles Material zum jetzigen Preis in der Stadt gekauft wird. Fehlende Ware ist
    /// nicht enthalten; dann steht <c>IsComplete</c> auf false. Eigenes Material im Kontor senkt den Preis.
    /// </summary>
    public static (int WithoutMaterial, int Total, bool IsComplete) GetPrice(
        TownSnapshot town, ShipyardInfo shipyard, int type)
    {
        int level = shipyard.Levels[type] ?? 0;
        int points = Math.Min(BuildPoints[type, level] + shipyard.BonusPoints[type], BuildPoints[type, 3]);
        int markup = points switch { > 60 => 600, > 50 => 660, > 40 => 720, > 30 => 780, > 20 => 840, _ => 900 };
        int price = Costs[type * 3 + Math.Min(level, 2), 5] + markup + (int)shipyard.UtilizationMarkup;

        int total = price;
        bool isComplete = true;
        foreach ((GoodId good, int amount) in GetMaterials(shipyard, type))
        {
            if (MarketPrice.GetBuyTotal(town, good, amount) is int cost)
                total += cost;
            else
                isComplete = false;
        }

        return (price, total, isComplete);
    }
}

/// <summary>Bewertung des Warenvorrats einer Stadt.</summary>
/// <summary>Farbliche Bewertung einer Tabellenzelle.</summary>
public enum CellMark { None, Good, Warning, Bad }

public static class SupplyRating
{
    /// <summary>Höchstens 90 % des Grundpreises gelten als Schnäppchen, ab 140 % herrscht Mangel.</summary>
    public static CellMark RatePrice(GoodId good, int? price)
    {
        int basePrice = MarketPrice.GetBasePrice(good);
        if (price is not int value || basePrice <= 0)
            return CellMark.None;
        return value * 10L <= basePrice * 9L ? CellMark.Good : value * 10L >= basePrice * 14L ? CellMark.Bad : CellMark.None;
    }

    public static CellMark RateHint(string hint) =>
        hint.Contains(L.T("Mangel")) ? CellMark.Bad : hint.Contains(L.T("Überschuss")) ? CellMark.Good : hint.Length > 0 ? CellMark.Warning : CellMark.None;

    /// <summary>Der Markt hat weniger als einen Wochenbedarf.</summary>
    public static bool HasShortage(TownSnapshot town, GoodId good)
    {
        double weekly = town.GetWeeklyCitizenConsumption(good) + town.GetWeeklyBusinessConsumption(good);
        return weekly > 0 && town.GetGoodQuantity(good) < weekly;
    }

    /// <summary>Hinweise zu einer Ware: Mangel, hoher Preis oder Überschuss; leer, wenn nichts auffällt.</summary>
    public static string Describe(TownSnapshot town, GoodId good, bool isBesieged)
    {
        int threshold = town.RawPriceThresholds[(int)good * 4];
        var hints = new List<string>();
        if (HasShortage(town, good))
            hints.Add(L.T("Mangel"));
        if (town.IsMarketOpen && threshold > 0 && town.RawGoods[(int)good] < threshold)
            hints.Add(L.T("Preis hoch"));
        if (town.GetDailyExcess(good, isBesieged) > 0)
            hints.Add(L.T("Überschuss"));
        return string.Join(", ", hints);
    }
}
