using Diagnostic;

namespace P3Tool.Calculation;

public sealed class ConsumptionTables
{
    public ConsumptionTables(
        IReadOnlyDictionary<BusinessId, IReadOnlyDictionary<GoodId, double>> businessConsumptionPerWeek,
        IReadOnlyDictionary<BusinessId, IReadOnlyDictionary<GoodId, double>> businessProductionPerWeek,
        IReadOnlyDictionary<int, double> businessCountFactors,
        double efficientFactor,
        double inefficientFactor,
        IReadOnlyDictionary<BusinessId, double> winterProductionFactors)
    {
        BusinessConsumptionPerWeek = businessConsumptionPerWeek;
        BusinessProductionPerWeek = businessProductionPerWeek;
        BusinessCountFactors = businessCountFactors;
        EfficientFactor = efficientFactor;
        InefficientFactor = inefficientFactor;
        WinterProductionFactors = winterProductionFactors;
    }

    /// <summary>Rohstoffe und Erzeugnisse eines effizienten Einzelbetriebs in Fass je Woche.</summary>
    public IReadOnlyDictionary<BusinessId, IReadOnlyDictionary<GoodId, double>> BusinessConsumptionPerWeek { get; }
    public IReadOnlyDictionary<BusinessId, IReadOnlyDictionary<GoodId, double>> BusinessProductionPerWeek { get; }
    public IReadOnlyDictionary<int, double> BusinessCountFactors { get; }
    public double EfficientFactor { get; }
    public double InefficientFactor { get; }
    public IReadOnlyDictionary<BusinessId, double> WinterProductionFactors { get; }

    /// <summary>Verbrauch von je 1000 Reichen, Wohlhabenden und Armen in Fass je Woche.</summary>
    public IReadOnlyDictionary<GoodId, double[]> CitizenConsumption { get; init; } = new Dictionary<GoodId, double[]>();
}
