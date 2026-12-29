namespace Diagnostic;

/// <summary>
/// Baufläche einer Stadt: Felder der Stadtkarte innerhalb des dritten Mauerrings (ohne Wasser und Hafen) und Plätze für Fischerhäuser.
/// Beides hängt nur vom Grundriss ab, nicht vom heutigen Ausbau.
/// </summary>
public sealed record BuildingLand(int Cells, int FisherPlaces)
{
    /// <summary>Größe der Stadtkarte; sie ist spaltenweise gespeichert.</summary>
    public const int MapWidth = 128, MapHeight = 226;
    private const int CellsPerFisher = 5;

    /// <summary>
    /// Zählt die Felder im äußersten Mauerring. Innere Ringe zählen mit, weil sie nach dem Ausbau verschwinden.
    /// Feldwerte: 0x10 Umland, 0x11 Rand der Mauer, 3 und 4 Landstraße, 5 und 7 bis 10 Mauer, 6 Kartenrand, 0x0C bis 0x0E Wasser,
    /// 0x1E freier Fischerplatz, ab 0x20 Bauland, 0x80 Hafen.
    /// </summary>
    public static BuildingLand Measure(ReadOnlySpan<byte> map, int fisherHouses)
    {
        var outside = new bool[map.Length];
        var edge = new List<int>();
        for (int cell = 0; cell < map.Length; cell++)
        {
            if (map[cell] == 0x10)
                Add(cell);
        }

        for (int next = 0; next < edge.Count; next++)
        {
            (int x, int y) = (edge[next] / MapHeight, edge[next] % MapHeight);
            foreach ((int nearX, int nearY) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
            {
                if (nearX is < 0 or >= MapWidth || nearY is < 0 or >= MapHeight)
                    continue;
                int cell = nearX * MapHeight + nearY;
                if (map[cell] is 0x10 or 0x11 or 3 or 4 or 6)
                    Add(cell);
            }
        }

        // Die äußerste Mauer selbst ist höchstens vier Felder dick.
        for (int step = 0; step < 4; step++)
        {
            List<int> border = edge;
            edge = new List<int>();
            foreach (int cell in border)
            {
                (int x, int y) = (cell / MapHeight, cell % MapHeight);
                for (int nearX = Math.Max(0, x - 1); nearX <= Math.Min(MapWidth - 1, x + 1); nearX++)
                {
                    for (int nearY = Math.Max(0, y - 1); nearY <= Math.Min(MapHeight - 1, y + 1); nearY++)
                    {
                        if (map[nearX * MapHeight + nearY] is 5 or >= 7 and <= 10)
                            Add(nearX * MapHeight + nearY);
                    }
                }
            }
        }

        int land = 0, fishers = 0;
        for (int cell = 0; cell < map.Length; cell++)
        {
            if (map[cell] == 0x1E)
                fishers++;
            else if (!outside[cell] && map[cell] is not (0 or 2 or 6 or 0x0C or 0x0D or 0x0E or 0x1C or 0x1F or 0x80))
                land++;
        }

        return new BuildingLand(land, (int)Math.Round((double)fishers / CellsPerFisher) + fisherHouses);

        void Add(int cell)
        {
            if (outside[cell])
                return;
            outside[cell] = true;
            edge.Add(cell);
        }
    }
}
