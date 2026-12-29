using System.Globalization;
using Diagnostic;

namespace P3Tool.ViewModels;

// Eigenes Kontor in der ausgewählten Stadt: Abrechnung der letzten Woche, Lager, Mieter und Anweisungen an den Verwalter.
public sealed partial class MainViewModel
{
    private IReadOnlyList<InfoRow> _officeRows = Array.Empty<InfoRow>();
    private IReadOnlyList<InfoRow> _officeWeekRows = Array.Empty<InfoRow>();
    private IReadOnlyList<OfficeOrderRow> _officeOrderRows = Array.Empty<OfficeOrderRow>();
    private string _officeOrderText = string.Empty;

    public IReadOnlyList<InfoRow> OfficeRows { get => _officeRows; private set => SetField(ref _officeRows, value); }
    public IReadOnlyList<InfoRow> OfficeWeekRows
    {
        get => _officeWeekRows;
        private set
        {
            if (SetField(ref _officeWeekRows, value))
                OnPropertyChanged(nameof(HasOffice));
        }
    }
    public bool HasOffice => OfficeWeekRows.Count > 0;
    public IReadOnlyList<OfficeOrderRow> OfficeOrderRows
    {
        get => _officeOrderRows;
        private set
        {
            if (SetField(ref _officeOrderRows, value))
                OnPropertyChanged(nameof(HasOfficeOrders));
        }
    }
    public bool HasOfficeOrders => OfficeOrderRows.Count > 0;
    public string OfficeOrderText { get => _officeOrderText; private set => SetField(ref _officeOrderText, value); }

    private IReadOnlyList<TreasuryRow> _treasuryRows = Array.Empty<TreasuryRow>();
    public IReadOnlyList<TreasuryRow> TreasuryRows { get => _treasuryRows; private set => SetField(ref _treasuryRows, value); }

    private void UpdateTreasury(TownDetails? details)
    {
        if (details is not { TreasuryThisMonth: { } current, TreasuryLastMonth: { } previous })
        {
            TreasuryRows = Array.Empty<TreasuryRow>();
            return;
        }

        TreasuryRows = TreasuryMonth.Names
            .Select((name, index) => new TreasuryRow(name, current.Amounts[index], previous.Amounts[index]))
            .Append(new TreasuryRow(L.T("Zusammen"), current.Total, previous.Total))
            .ToList();
    }

    private void UpdateOffice(TownSnapshot? town)
    {
        OfficeCosts? office = town is null ? null : _world?.PlayerOffices?.FirstOrDefault(entry => entry.Ledger.TownIndex == town.ArrayIndex);
        if (office is null)
        {
            OfficeRows = new[] { new InfoRow(L.T("Kontor"), town is null || _world?.PlayerOffices is null ? L.T("nicht lesbar") : L.T("Du hast hier noch kein Kontor.")) };
            OfficeWeekRows = Array.Empty<InfoRow>();
            OfficeOrderRows = Array.Empty<OfficeOrderRow>();
            OfficeOrderText = string.Empty;
            return;
        }

        CultureInfo culture = CultureInfo.CurrentCulture;
        string Money(int value) => value.ToString("N0", culture);
        OfficeLedger ledger = office.Ledger;
        var rows = new List<InfoRow>
        {
            new(L.T("Verwalter"), office.Level is int level ? L.F($"Stufe {level}") : L.T("keiner")),
            new(L.T("Beschäftigte"), L.F($"{Money(ledger.Employees)} von {Money(ledger.Workplaces)} (mit Wachen und Verwalter)")),
            new(L.T("Eigener Lagerraum"), L.F($"{Money(ledger.OwnLoads)} Last")
                + (ledger.LoadsInConstruction > 0 ? L.F($", {ledger.LoadsInConstruction} Last im Bau (noch {ledger.ConstructionDays} Tage)") : string.Empty)
                + (office.RentedLoads > 0 ? L.F($", dazu {Money(office.RentedLoads)} Last gemietet") : string.Empty))
        };
        string[] groups = { L.T("Reiche"), L.T("Wohlhabende"), L.T("Arme") };
        for (int group = 0; group < groups.Length; group++)
        {
            if (ledger.TenantPlaces[group] == 0)
                continue;
            int rent = ledger.RentLevels[group];
            rows.Add(new InfoRow(L.F($"Mieter: {groups[group]}"),
                L.F($"{Money(ledger.Tenants[group])} von {Money(ledger.TenantPlaces[group])}, Miete {(rent < OfficeLedger.RentLevelNames.Length ? OfficeLedger.RentLevelNames[rent] : "?")}")));
        }
        if (ledger.LackedMaterials)
            rows.Add(new InfoRow(L.T("Rohstoffe"), L.T("Letzte Woche fehlten einigen Betrieben Rohstoffe."), true));
        OfficeRows = rows;

        OfficeWeek week = ledger.LastWeek;
        OfficeWeekRows = new InfoRow[]
        {
            new(L.T("Mieteinnahmen"), Money(week.Rent)),
            new(L.T("Kontorhandel"), Money(-week.TradeCosts)),
            new(L.T("Löhne"), Money(-week.Wages)),
            new(L.T("Grundsteuer"), Money(-week.PropertyTax)),
            new(L.T("Sonstiges"), Money(-week.Other)),
            new(L.T("Summe im Spiel"), L.F($"{Money(week.GameTotal)} (ohne Verwalter)"), week.GameTotal < 0),
            new(L.T("Verwalter"), Money(-week.Manager)),
            new(L.T("Ergebnis"), Money(week.Result), week.Result < 0),
            new(L.T("Diese Woche"), L.F($"{Money(ledger.Forecast.GameTotal)} (Prognose wie im Spiel, ohne Verwalter)"), ledger.Forecast.GameTotal < 0)
        };
        OfficeOrderRows = ledger.Orders.Select(order =>
        {
            GoodInfo good = GameDefinitions.Goods[(int)order.Good];
            return new OfficeOrderRow(
                good.NameDe,
                order.Price == 0 ? L.T("nur zurücklegen") : $"{(order.IsSale ? L.T("Verkauf ab") : L.T("Kauf bis"))} {Money(order.Price)}",
                order.Amount.ToString("N0", culture) + (order.IsReserved ? " *" : string.Empty),
                Math.Floor(order.Stock).ToString("N0", culture),
                order.AverageCost > 0 ? order.AverageCost.ToString("N0", culture) : "—",
                order is { IsSale: true, Price: > 0, Stock: >= 1 } && order.Price < order.AverageCost ? "Warn" : string.Empty);
        }).ToList();
        OfficeOrderText = office.Level is null
            ? L.T("Ohne Verwalter gibt es keine Anweisungen.")
            : ledger.Orders.Count == 0
                ? L.T("Der Verwalter hat keine Anweisungen.")
                : L.T("Verkauft wird, bis nur noch die Menge im Lager liegt; gekauft wird, bis sie erreicht ist. Rot: Der Mindestpreis liegt unter deinen Kosten.")
                    + (ledger.Orders.Any(order => order.IsReserved) ? L.T(" * = Konvois bekommen diese Menge nicht.") : string.Empty);
    }
}

/// <summary>Posten der Stadtkasse in diesem und im letzten Monat.</summary>
public sealed record TreasuryRow(string Name, int ThisMonth, int LastMonth);

/// <summary>Zeile der Anweisungen an einen Kontorverwalter.</summary>
public sealed record OfficeOrderRow(string Good, string Order, string Amount, string Stock, string AverageCost, string Mark);
