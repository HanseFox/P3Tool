namespace P3Tool.Calculation;

/// <summary>Schiff oder Konvoi des Spielers, der eine Versorgungsroute fahren kann.</summary>
/// <param name="Key">Name des Schiffs, an dem die Route hängt; daran erkennt P3Tool den Konvoi wieder.</param>
/// <param name="Towns">Städte seiner heutigen Autoroute ohne ausgelassene Halte.</param>
public sealed record RouteConvoy(string Key, string Name, int CapacityBarrels, ConvoyShipType SlowestShip, IReadOnlySet<string> Towns, bool IsActive);

/// <summary>Berechnete Versorgungsroute. Die Auslastung gilt je Richtung.</summary>
/// <param name="Capacity">Laderaum des zugeordneten Konvois in Fass; null, solange keiner feststeht.</param>
public sealed record PlannedRoute(
    double TravelDays, double CycleDays, IReadOnlyList<RouteLoad> Loads, double OutwardBarrels, double ReturnBarrels,
    int OutwardPercent, int ReturnPercent, int? Capacity)
{
    /// <summary>
    /// Ladung am Ziel, wenn die Reste der letzten Lieferung an Bord sind und die neue Menge noch nicht ausgeladen ist
    /// („Reste zurückholen“).
    /// </summary>
    public double ExchangeBarrels { get; init; }

    public double LargestBarrels => Math.Max(ExchangeBarrels, Math.Max(OutwardBarrels, ReturnBarrels));

    /// <summary>Laderaum, den ein neuer Konvoi haben sollte: Bei der angenommenen Auslastung passt dann alles hinein.</summary>
    public double RecommendedBarrels => OutwardPercent <= 0 ? LargestBarrels : LargestBarrels * 100 / OutwardPercent;

    public double MissingBarrels => Capacity is int capacity ? Math.Max(0, LargestBarrels - capacity) : 0;
}

/// <summary>
/// Berechnet Umlaufdauer und Lademengen gemeinsam: Je voller ein Konvoi ist, desto langsamer fährt er, und je länger er
/// unterwegs ist, desto mehr muss er bringen.
/// </summary>
public static class RoutePlanner
{
    /// <param name="convoy">Laderaum und langsamstes Schiff; null rechnet mit der angenommenen Auslastung.</param>
    /// <param name="assumedPercent">Angenommene Auslastung für beide Richtungen, solange kein Konvoi feststeht.</param>
    /// <param name="getLoads">Lademengen für einen Umlauf dieser Dauer in Tagen.</param>
    /// <param name="barrelsPerUnit">Fass je Einheit einer Ware (Last = 10).</param>
    /// <param name="returnsCargo">Ob der Konvoi auf dem Rückweg Überschüsse mitnimmt.</param>
    public static PlannedRoute Plan(
        int outward, int homeward, int stopCount, ConvoyShipType assumedShip, int assumedPercent, RouteConvoy? convoy,
        Func<double, IReadOnlyList<RouteLoad>> getLoads, Func<int, int> barrelsPerUnit, bool returnsCargo = true)
    {
        if (convoy is null || convoy.CapacityBarrels <= 0)
            return Create(assumedShip, assumedPercent, assumedPercent, null);

        // Mit leeren Schiffen beginnen: Jede Runde wird die Ladung gleich groß oder größer, bis sich nichts mehr ändert.
        (int outwardPercent, int returnPercent) = (0, 0);
        while (true)
        {
            PlannedRoute route = Create(convoy.SlowestShip, outwardPercent, returnPercent, convoy.CapacityBarrels);
            int nextOutward = GetPercent(route.OutwardBarrels), nextReturn = GetPercent(route.ReturnBarrels);
            if (nextOutward <= outwardPercent && nextReturn <= returnPercent)
                return route;
            (outwardPercent, returnPercent) = (Math.Max(outwardPercent, nextOutward), Math.Max(returnPercent, nextReturn));
        }

        int GetPercent(double barrels) => (int)Math.Min(100, Math.Ceiling(100 * barrels / convoy.CapacityBarrels));

        PlannedRoute Create(ConvoyShipType ship, int outwardLoad, int returnLoad, int? capacity)
        {
            double cycle = SeaTravel.GetCycleDays(outward, homeward, ship, outwardLoad, returnLoad, stopCount);
            IReadOnlyList<RouteLoad> loads = getLoads(cycle);
            return new PlannedRoute(
                SeaTravel.GetDays(outward, ship, outwardLoad), cycle, loads,
                loads.Select((load, good) => load.Deliver * barrelsPerUnit(good)).Sum(),
                loads.Select((load, good) => ((returnsCargo ? load.Collect : 0) + load.Leftover) * barrelsPerUnit(good)).Sum(), outwardLoad, returnLoad, capacity)
                { ExchangeBarrels = loads.Select((load, good) => load.IsRationed ? (load.Deliver + load.Leftover) * barrelsPerUnit(good) : 0).Sum() };
        }
    }

    /// <summary>Konvoi, dessen laufende Route genau Lager und Stadt anfährt; bei mehreren der mit dem größten Laderaum. Angehaltene Routen zählen nicht.</summary>
    public static RouteConvoy? FindConvoy(IEnumerable<RouteConvoy> convoys, string hub, string town) => convoys
        .Where(convoy => convoy.IsActive && hub != town && convoy.Towns.Count == 2 && convoy.Towns.Contains(hub) && convoy.Towns.Contains(town))
        .MaxBy(convoy => convoy.CapacityBarrels);
}
