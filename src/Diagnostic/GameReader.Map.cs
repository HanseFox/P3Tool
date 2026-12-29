namespace Diagnostic;

/// <summary>Liest das Raster der Stadtkarte.</summary>
public partial class GameReader
{
    private const long LAND_CACHE_MS = 60_000;

    private readonly Dictionary<(uint Address, ushort Buildings), (BuildingLand? Land, long Time)> _landCache = new();

    private BuildingLand? ReadBuildingLand(ReadOnlySpan<byte> town, BuildingSurvey? buildings)
    {
        if (buildings is null || BitConverter.ToUInt32(town[0x7A8..]) != BuildingLand.MapWidth || BitConverter.ToUInt32(town[0x7AC..]) != BuildingLand.MapHeight)
            return null;
        var key = (BitConverter.ToUInt32(town[0x80C..]), BitConverter.ToUInt16(town[0x776..]));
        if (_landCache.TryGetValue(key, out var known) && Environment.TickCount64 - known.Time < LAND_CACHE_MS)
            return known.Land;
        BuildingLand? land = ReadTable(key.Item1, BuildingLand.MapWidth * BuildingLand.MapHeight, 1) is not byte[] map ? null
            : BuildingLand.Measure(map, buildings.Counts[(int)BusinessId.FishermansHouse] + buildings.InConstruction[(int)BusinessId.FishermansHouse]);
        _landCache[key] = (land, Environment.TickCount64);
        return land;
    }
}
