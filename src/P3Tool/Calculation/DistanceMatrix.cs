using Diagnostic;

namespace P3Tool.Calculation;

public sealed class DistanceMatrix
{
    private readonly double[,] _baseDistances;

    internal DistanceMatrix(double[,] baseDistances)
    {
        _baseDistances = baseDistances;
    }

    public double GetBaseDistance(TownId from, TownId to)
    {
        int fromId = (int)from;
        int toId = (int)to;
        if (fromId is < 0 or >= 40)
            throw new ArgumentOutOfRangeException(nameof(from));
        if (toId is < 0 or >= 40)
            throw new ArgumentOutOfRangeException(nameof(to));

        return _baseDistances[fromId, toId];
    }
}
