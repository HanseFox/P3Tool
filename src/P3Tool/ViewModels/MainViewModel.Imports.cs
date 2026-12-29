using System.Globalization;
using Diagnostic;
using P3Tool.Calculation;

namespace P3Tool.ViewModels;

/// <summary>Importe: Waren, die von außerhalb der Hanse auf die Märkte kommen.</summary>
public sealed partial class MainViewModel
{
    private IReadOnlyList<ImportRow> _importRows = Array.Empty<ImportRow>();
    private IReadOnlyList<SpiceRow> _spiceRows = Array.Empty<SpiceRow>();
    private string _spiceDeliveryText = string.Empty, _importSummary = string.Empty;

    public IReadOnlyList<ImportRow> ImportRows { get => _importRows; private set => SetField(ref _importRows, value); }
    /// <summary>Die vier Städte, in die Gewürzlieferungen kommen können.</summary>
    public IReadOnlyList<SpiceRow> SpiceRows { get => _spiceRows; private set => SetField(ref _spiceRows, value); }
    public string SpiceDeliveryText { get => _spiceDeliveryText; private set => SetField(ref _spiceDeliveryText, value); }
    public string ImportSummary { get => _importSummary; private set => SetField(ref _importSummary, value); }

    private void UpdateImports(IReadOnlyList<TownSnapshot> towns)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        List<ImportRow> rows = towns.SelectMany(town => (_world?.GetTown(town.ArrayIndex)?.Imports ?? Array.Empty<ImportInfo>()).Select(import => CreateImportRow(town, import)))
            .OrderBy(row => row.Good, StringComparer.CurrentCulture).ThenBy(row => row.Town, StringComparer.CurrentCulture).ToList();
        if (!rows.SequenceEqual(_importRows))
            ImportRows = rows;
        ImportSummary = rows.Count == 0 ? L.T("In dieser Partie importiert keine Stadt täglich Waren.") : L.T("Zusammen je Tag: ") + string.Join(", ", rows.GroupBy(row => (row.Good, row.Unit))
            .Select(group => L.F($"{group.Sum(row => row.Today).ToString("0.#", culture)} {group.Key.Unit} {group.Key.Good} (höchstens {group.Sum(row => row.Highest).ToString("0.#", culture)})"))) + ".";
        List<SpiceRow> spices = SpiceDelivery.GetDestinations(towns).OrderBy(town => town.NameDe, StringComparer.CurrentCulture).Select(CreateSpiceRow).ToList();
        if (!spices.SequenceEqual(_spiceRows))
            SpiceRows = spices;
        SpiceDeliveryText = DescribeSpiceDelivery();
    }

    private SpiceRow CreateSpiceRow(TownSnapshot town)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        TownDetails? details = _world?.GetTown(town.ArrayIndex);
        SpiceDelivery? delivery = _world?.SpiceDelivery is SpiceDelivery next && next.TownIndex == town.ArrayIndex ? next : null;
        PurchaseAdvice? advice = _spiceLimit > 0 ? GetSpiceAdvice(town, details) : null;
        return new SpiceRow(town.NameDe, delivery is null ? "—" : FormatFutureDate(delivery.TimeRaw), delivery is null ? "—" : Math.Floor(delivery.Barrels).ToString("N0", culture),
            Math.Floor(town.GetGoodQuantity(GoodId.Spices)), Math.Floor((details?.Flows?.OwnStock[(int)GoodId.Spices] ?? 0) / 200.0),
            advice?.StockTarget.ToString("N0", culture) ?? "—", advice?.HighestPrice.ToString("N0", culture) ?? "—",
            DescribeOrder(FindOrder(town, GoodId.Spices)), delivery is not null);
    }

    /// <summary>Ob der Kontorverwalter eine täglich importierte Ware kaufen soll; dieselbe Empfehlung wie im Konvoiplaner.</summary>
    private string DescribeImportPurchase(TownSnapshot town, GoodId good)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        if (_purchases.TryGetValue((town.Id, good), out PurchaseAdvice? purchase))
            return L.F($"kaufen bis {purchase.HighestPrice.ToString("N0", culture)}, Bestand {purchase.StockTarget.ToString("N0", culture)}");
        return !_advisedTowns.Contains(town.Id) ? "—"
            : SupplyPlanner.GetBalance(town, _world?.GetTown(town.ArrayIndex), good, SupplyWalls) < 0.05 ? L.T("nein, die Stadt braucht alles")
            : L.T("nicht nötig");
    }

    private ImportRow CreateImportRow(TownSnapshot town, ImportInfo import)
    {
        GoodInfo good = GameDefinitions.Goods[(int)import.Good];
        double scale = good.ScalingFactor;
        (int fullUntil, int stopsAt) = import.GetLimits(town.RawPriceThresholds);
        int stock = town.RawGoods[(int)import.Good];
        (string state, CellMark mark) = !import.IsThrottled ? (L.T("volle Menge"), CellMark.Good)
            : stock >= stopsAt ? (L.T("fast nichts, der Markt ist voll"), CellMark.Bad)
            : stock > fullUntil ? (L.T("gebremst, der Markt ist gut gefüllt"), CellMark.Warning)
            : (L.T("steigt wieder an"), CellMark.Warning);
        return new ImportRow(town.NameDe, good.NameDe, good.Unit, Math.Round(import.RawPerDay / scale, 1), Math.Round(import.HighestRawPerDay / scale, 1),
            Math.Floor(stock / scale), Math.Floor(fullUntil / scale), Math.Floor(stopsAt / scale), state, DescribeImportPurchase(town, import.Good), mark);
    }

    private string DescribeSpiceDelivery()
    {
        string rule = L.F($"Alle {SpiceDelivery.ShortestInterval} bis {SpiceDelivery.LongestInterval} Tage bekommt eine dieser vier Städte eine Gewürzlieferung; das Spiel lost sie jedes Mal neu aus. Sie füllt alle Märkte der Hanse zusammen auf {SpiceDelivery.StockDays} Tagesverbräuche auf. Was in deinen Kontoren liegt, zählt nicht mit.");
        return _world?.SpiceDelivery is not SpiceDelivery delivery ? L.T("Zurzeit ist keine Gewürzlieferung geplant. ") + rule
            : delivery.RawAmount > 0 ? rule
            : L.F($"Die nächste Lieferung am {FormatFutureDate(delivery.TimeRaw)} fällt aus, weil genug Gewürze auf den Märkten liegen. {rule}");
    }
}

/// <summary>Täglicher Import einer Ware in eine Stadt.</summary>
/// <param name="SlowsAt">Marktbestand, ab dem weniger ankommt.</param>
/// <param name="StopsAt">Marktbestand, ab dem fast nichts mehr ankommt.</param>
/// <param name="Purchase">Was der Kontorverwalter damit tun soll.</param>
public sealed record ImportRow(
    string Town, string Good, string Unit, double Today, double Highest, double Stock, double SlowsAt, double StopsAt, string State, string Purchase, CellMark Mark);

/// <summary>Stadt, in die eine Gewürzlieferung kommen kann, mit der Empfehlung für ihren Kontorverwalter.</summary>
/// <param name="Target">Bis zu diesem Bestand im Kontor soll er kaufen (Fass).</param>
public sealed record SpiceRow(
    string Town, string Date, string Amount, double Market, double Office, string Target, string HighestPrice, string Today, bool IsNext);
