using System.Globalization;
using System.IO;
using Diagnostic;
using P3Tool.Calculation;

namespace P3Tool.Services;

public static class ConsumptionTableRepository
{
    private static readonly BusinessId[] Businesses =
    {
        BusinessId.Apiary,
        BusinessId.Brewery,
        BusinessId.Brickworks,
        BusinessId.CattleFarm,
        BusinessId.GrainFarm,
        BusinessId.HempFarm,
        BusinessId.SheepFarm,
        BusinessId.FishermansHouse,
        BusinessId.HuntingLodge,
        BusinessId.Ironsmelter,
        BusinessId.Pitchmaker,
        BusinessId.Pottery,
        BusinessId.Saltery,
        BusinessId.Sawmill,
        BusinessId.Vineyard,
        BusinessId.WeavingMill,
        BusinessId.Workshop
    };

    private static readonly GoodId[] ConsumptionGoods = GameDefinitions.Goods
        .Where(good => (byte)good.Id <= (byte)GoodId.Bricks)
        .Select(good => good.Id)
        .ToArray();

    public static ConsumptionTables Load(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        Dictionary<BusinessId, IReadOnlyDictionary<GoodId, double>> consumption = LoadBusinessGoods(
            Path.Combine(directory, "BusinessConsumption.csv"));
        Dictionary<BusinessId, IReadOnlyDictionary<GoodId, double>> production = LoadBusinessGoods(
            Path.Combine(directory, "Production.csv"));
        Dictionary<int, double> countFactors = LoadBusinessCountFactors(
            Path.Combine(directory, "BusinessCountFactor.csv"));
        (double efficient, double inefficient) = LoadInefficiencyFactors(
            Path.Combine(directory, "InefficiencyFactor.csv"));
        Dictionary<BusinessId, double> winterFactors = LoadWinterProductionFactors(
            Path.Combine(directory, "WinterProductionFactor.csv"));

        return new ConsumptionTables(
            consumption,
            production,
            countFactors,
            efficient,
            inefficient,
            winterFactors)
        {
            CitizenConsumption = LoadCitizenConsumption(Path.Combine(directory, "CitizenConsumption.csv"))
        };
    }

    private static Dictionary<GoodId, double[]> LoadCitizenConsumption(string path)
    {
        DelimitedTable table = DelimitedTableReader.ReadSemicolonSeparated(path);
        int goodColumn = GetColumn(table, "GoodId", path);
        int[] groupColumns = { GetColumn(table, "Rich", path), GetColumn(table, "Wealthy", path), GetColumn(table, "Poor", path) };
        var rates = new Dictionary<GoodId, double[]>();
        foreach (string[] fields in table.Rows)
        {
            GoodId good = ParseEnum<GoodId>(fields[goodColumn], L.T("Ware"), path);
            if (!rates.TryAdd(good, groupColumns.Select(column => ParseNumber(fields[column], path)).ToArray()))
                throw new InvalidDataException(L.F($"Ware {good} kommt in {Path.GetFileName(path)} mehrfach vor."));
        }

        ValidateKeys(rates.Keys, ConsumptionGoods, path, L.T("Waren"));
        return rates;
    }

    private static Dictionary<BusinessId, IReadOnlyDictionary<GoodId, double>> LoadBusinessGoods(string path)
    {
        DelimitedTable table = DelimitedTableReader.ReadSemicolonSeparated(path);
        int businessIdColumn = GetColumn(table, "BusinessId", path);
        Dictionary<GoodId, int> goodColumns = GetGoodColumns(table, path);
        var rates = new Dictionary<BusinessId, IReadOnlyDictionary<GoodId, double>>();
        foreach (string[] fields in table.Rows)
        {
            BusinessId business = ParseEnum<BusinessId>(fields[businessIdColumn], L.T("Betriebstyp"), path);
            var businessRates = new Dictionary<GoodId, double>();
            foreach ((GoodId good, int column) in goodColumns)
                businessRates.Add(good, ParseNumber(fields[column], path));

            if (!rates.TryAdd(business, businessRates))
                throw new InvalidDataException(L.F($"Betrieb {business} kommt in {Path.GetFileName(path)} mehrfach vor."));
        }

        ValidateKeys(rates.Keys, Businesses, path, L.T("Betriebstypen"));
        foreach (IReadOnlyDictionary<GoodId, double> goods in rates.Values)
            ValidateKeys(goods.Keys, ConsumptionGoods, path, L.T("Waren"));

        return rates;
    }

    private static Dictionary<int, double> LoadBusinessCountFactors(string path)
    {
        DelimitedTable table = DelimitedTableReader.ReadSemicolonSeparated(path);
        int minimumCountColumn = GetColumn(table, "MinimumCount", path);
        int factorColumn = GetColumn(table, "Factor", path);
        var factors = new Dictionary<int, double>();
        foreach (string[] fields in table.Rows)
        {
            if (!int.TryParse(fields[minimumCountColumn], NumberStyles.None, CultureInfo.InvariantCulture, out int minimumCount)
                || minimumCount < 1)
            {
                throw new InvalidDataException(
                    L.F($"Ungültige Mindestanzahl in {Path.GetFileName(path)}: '{fields[minimumCountColumn]}'."));
            }

            factors.Add(minimumCount, ParseNumber(fields[factorColumn], path));
        }

        if (!new[] { 1, 3, 6, 9 }.All(factors.ContainsKey))
            throw new InvalidDataException(L.F($"In {Path.GetFileName(path)} fehlen Anzahlfaktor-Stufen."));

        return factors;
    }

    private static (double Efficient, double Inefficient) LoadInefficiencyFactors(string path)
    {
        DelimitedTable table = DelimitedTableReader.ReadSemicolonSeparated(path);
        int efficiencyIdColumn = GetColumn(table, "EfficiencyId", path);
        int factorColumn = GetColumn(table, "Factor", path);
        var factors = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (string[] fields in table.Rows)
        {
            factors.Add(fields[efficiencyIdColumn], ParseNumber(fields[factorColumn], path));
        }

        if (!factors.TryGetValue("efficient", out double efficient)
            || !factors.TryGetValue("inefficient", out double inefficient))
        {
            throw new InvalidDataException(L.F($"In {Path.GetFileName(path)} fehlen Effizienzfaktoren."));
        }

        return (efficient, inefficient);
    }

    private static Dictionary<BusinessId, double> LoadWinterProductionFactors(string path)
    {
        DelimitedTable table = DelimitedTableReader.ReadSemicolonSeparated(path);
        int businessIdColumn = GetColumn(table, "BusinessId", path);
        int factorColumn = GetColumn(table, "Factor", path);
        var factors = new Dictionary<BusinessId, double>();
        foreach (string[] fields in table.Rows)
        {
            BusinessId business = ParseEnum<BusinessId>(fields[businessIdColumn], L.T("Betriebstyp"), path);
            factors.Add(business, ParseNumber(fields[factorColumn], path));
        }

        ValidateKeys(factors.Keys, Businesses, path, L.T("Betriebstypen"));

        return factors;
    }

    private static int GetColumn(DelimitedTable table, string name, string path)
    {
        int index = Array.FindIndex(
            table.Headers,
            header => header == name || header.StartsWith(name + " (", StringComparison.Ordinal));
        return index >= 0
            ? index
            : throw new InvalidDataException(L.F($"In {Path.GetFileName(path)} fehlt die Spalte '{name}'."));
    }

    private static Dictionary<GoodId, int> GetGoodColumns(DelimitedTable table, string path)
    {
        var columns = new Dictionary<GoodId, int>();
        for (int i = 0; i < table.Headers.Length; i++)
        {
            string header = table.Headers[i];
            if (!header.StartsWith("Good_", StringComparison.Ordinal))
                continue;

            string goodId = header["Good_".Length..].Split(" (", StringSplitOptions.None)[0];
            GoodId good = ParseEnum<GoodId>(goodId, L.T("Ware"), path);
            if (!columns.TryAdd(good, i))
                throw new InvalidDataException(L.F($"Ware {good} kommt in {Path.GetFileName(path)} mehrfach als Spalte vor."));
        }

        ValidateKeys(columns.Keys, ConsumptionGoods, path, L.T("Waren"));
        return columns;
    }

    private static TEnum ParseEnum<TEnum>(string value, string label, string path)
        where TEnum : struct, Enum =>
        Enum.TryParse(value, ignoreCase: false, out TEnum result)
            ? result
            : throw new InvalidDataException(L.F($"Unbekannte/r {label} '{value}' in {Path.GetFileName(path)}."));

    private static void ValidateKeys<T>(
        IEnumerable<T> loadedKeys,
        IEnumerable<T> expectedKeys,
        string path,
        string label)
        where T : notnull
    {
        if (!expectedKeys.ToHashSet().SetEquals(loadedKeys))
            throw new InvalidDataException(L.F($"{label} in {Path.GetFileName(path)} sind unvollständig oder enthalten Duplikate."));
    }

    private static double ParseNumber(string value, string path)
    {
        if (!double.TryParse(
                value,
                NumberStyles.AllowDecimalPoint,
                CultureInfo.GetCultureInfo("de-DE"),
                out double number)
            || !double.IsFinite(number)
            || number < 0)
        {
            throw new InvalidDataException(L.F($"Ungültiger Zahlenwert '{value}' in {Path.GetFileName(path)}."));
        }

        return number;
    }

}
