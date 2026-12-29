using Diagnostic;

namespace P3Tool.Calculation;

/// <summary>
/// Kaufanweisung an einen Kontorverwalter. Er kauft, bis im Kontor <c>StockTarget</c> liegt, aber nur so lange, wie die Stadt
/// mehr als <c>TownKeeps</c> hat; dort erreicht der Marktpreis <c>HighestPrice</c>.
/// </summary>
/// <param name="AvailableNow">So viel gibt der Markt heute bis zu diesem Preis her.</param>
public sealed record PurchaseAdvice(double StockTarget, int HighestPrice, double TownKeeps, double AvailableNow);

/// <summary>
/// Verkaufsanweisung an einen Kontorverwalter. Er verkauft, solange die Stadt mindestens <c>LowestPrice</c> zahlt, bis im Kontor nur
/// noch <c>Reserve</c> liegt.
/// </summary>
/// <param name="TownStock">So viel hat die Stadt, wenn er bei diesem Preis aufhört.</param>
/// <param name="Weeks">So viele Wochen reicht das der Stadt; null, wenn sie die Ware nicht verbraucht.</param>
public sealed record SaleAdvice(double Reserve, int LowestPrice, double TownStock, double? Weeks);

/// <summary>Bestimmt Preis und Lagerbestand, damit der Verwalter den Überschuss einer Stadt für die Konvois kauft.</summary>
public static class PurchasePlanner
{
    public const int DefaultPricePercent = 125, DefaultSalePercent = 100;

    /// <summary>Vorrat in Umläufen: Ist einmal nicht genug zu kaufen, fährt der nächste Konvoi trotzdem voll.</summary>
    public const int DefaultReserveCycles = 2;

    /// <summary>Ab zwei Wochenbedarfen auf dem Markt zählt eine Ware bei der Zufriedenheit der Bürger voll.</summary>
    public const double ReservedWeeks = 2;

    /// <summary>
    /// So viele Wochenbedarfe Gewürze bleiben einer möglichen Zielstadt: Im Mittel ist sie erst nach vier Lieferungen wieder an der Reihe.
    /// </summary>
    public const double ReservedSpiceWeeks = 4 * (SpiceDelivery.ShortestInterval + SpiceDelivery.LongestInterval) / 2 / 7.0;

    /// <summary>
    /// So viele Fass Gewürze soll der Verwalter jeder möglichen Zielstadt kaufen: den Bedarf der ganzen Hanse, bis spätestens die nächste
    /// Lieferung kommt (zwei Wochen).
    /// </summary>
    public static double GetSpiceLimit(IEnumerable<TownSnapshot> towns) => Math.Ceiling(
        towns.Sum(town => town.GetWeeklyCitizenConsumption(GoodId.Spices)) * SpiceDelivery.LongestInterval / 7 - 0.001);

    /// <summary>
    /// Der Höchstpreis ist der Grundpreis mal <paramref name="pricePercent"/>, aber nie so hoch, dass der Stadt weniger als zwei
    /// Wochenbedarfe (einschließlich Mauerbau) bleiben.
    /// </summary>
    /// <param name="load">Menge, die im Kontor bereitliegen muss.</param>
    /// <param name="reservedWeeks">So viele Wochenbedarfe bleiben der Stadt mindestens.</param>
    public static PurchaseAdvice? GetAdvice(TownSnapshot town, TownDetails? details, GoodId good, double load, int pricePercent = DefaultPricePercent,
        double reservedWeeks = ReservedWeeks)
    {
        GoodFlow flow = GoodFlow.Create(town, details, good);
        double weekly = flow.Consumption - flow.OwnConsumption + BalanceCalculator.GetWallDemand(details, good);
        if (MarketPrice.GetBuyPriceAt(town, good, reservedWeeks * weekly) is not int protective)
            return null;
        int price = Math.Min(MarketPrice.GetBasePrice(good) * pricePercent / 100, protective);
        if (MarketPrice.GetStockAtBuyPrice(town, good, price) is not double keeps)
            return null;
        // Die eigenen Betriebe leben ebenfalls aus dem Kontor; eine Woche bleibt für sie liegen.
        double target = Math.Ceiling(load + flow.OwnConsumption - 0.001);
        return new PurchaseAdvice(target, price, keeps, Math.Max(0, town.GetGoodQuantity(good) - keeps));
    }

    /// <summary>
    /// Der Mindestpreis ist der Verkaufspreis bei zwei Wochenbedarfen der Stadt (einschließlich Mauerbau): So weit füllt der Verwalter
    /// den Markt auf. Unter Grundpreis mal <paramref name="lowestPercent"/> verkauft er nicht.
    /// </summary>
    /// <param name="reserve">Menge, die für Konvois und eigene Betriebe im Kontor bleiben muss.</param>
    /// <param name="hasExcess">Es bleibt mehr übrig, als irgendwo gebraucht wird; dann zählt nur die Untergrenze.</param>
    public static SaleAdvice? GetSaleAdvice(
        TownSnapshot town, TownDetails? details, GoodId good, double reserve, int lowestPercent = DefaultSalePercent, bool hasExcess = false)
    {
        GoodFlow flow = GoodFlow.Create(town, details, good);
        double weekly = flow.Consumption - flow.OwnConsumption + BalanceCalculator.GetWallDemand(details, good);
        bool isUsed = weekly >= 0.05;
        if (MarketPrice.GetSellPriceAt(town, good, ReservedWeeks * weekly) is not int supplying)
            return null;
        int price = Math.Max((int)Math.Ceiling(MarketPrice.GetBasePrice(good) * lowestPercent / 100.0), isUsed && !hasExcess ? supplying : 0);
        if (MarketPrice.GetStockAtSellPrice(town, good, price) is not double stock)
            return null;
        return new SaleAdvice(Math.Max(0, Math.Ceiling(reserve - 0.001)), price, stock, isUsed ? stock / weekly : null);
    }
}
