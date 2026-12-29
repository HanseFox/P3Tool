using Diagnostic;
using P3Tool.Calculation;
using P3Tool.ViewModels;

namespace P3Tool.Services;

public sealed record WorkbookExportSelection(
    bool Overview,
    bool TownComparison,
    bool Towns,
    bool Businesses,
    bool Merchants,
    bool Ships,
    bool Routes,
    bool Taverns,
    bool ConvoyPlanner,
    bool DataBrowser,
    bool Tasks = true,
    bool Balance = true,
    bool Finance = true,
    bool History = true);

public static class WorkbookExporter
{
    public static void Export(
        string filePath,
        WorkbookExportSelection selection,
        MainViewModel viewModel,
        IReadOnlyList<TownSnapshot> towns)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(towns);

        var sheets = new List<XlsxSheet>();

        if (selection.Overview)
            sheets.Add(BuildOverviewSheet(viewModel));
        if (selection.Tasks)
            sheets.Add(BuildTasksSheet(viewModel));
        if (selection.Balance)
            sheets.Add(BuildBalanceSheet(viewModel));
        if (selection.TownComparison)
            sheets.Add(BuildTownComparisonSheet(viewModel, towns));
        if (selection.Towns)
        {
            sheets.Add(BuildTownsSheet(viewModel, towns));
            sheets.Add(BuildTownDetailsSheet(viewModel, towns));
        }
        if (selection.Businesses)
            sheets.Add(BuildBusinessesSheet(viewModel));
        if (selection.Merchants)
            sheets.Add(BuildMerchantsSheet(viewModel));
        if (selection.Finance)
            sheets.Add(BuildFinanceSheet(viewModel));
        if (selection.History)
            sheets.Add(BuildHistorySheet(viewModel));
        if (selection.Ships)
            sheets.Add(BuildShipsSheet(viewModel));
        if (selection.Routes)
        {
            sheets.Add(BuildRoutesSheet(viewModel));
            sheets.Add(BuildConvoysSheet(viewModel));
        }
        if (selection.Taverns)
            sheets.Add(BuildTavernsSheet(viewModel));
        if (selection.ConvoyPlanner)
            sheets.Add(BuildConvoyPlannerSheet(viewModel, towns));
        if (selection.DataBrowser)
            sheets.Add(BuildDataBrowserSheet(viewModel));

        XlsxWorkbookWriter.Write(filePath, sheets);
    }

    private static XlsxSheet BuildOverviewSheet(MainViewModel vm)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            Row(XlsxCell.Header(L.T("Bereich")), XlsxCell.Header(L.T("Kennzahl")), XlsxCell.Header(L.T("Wert"))),
            Row(XlsxCell.Text(L.T("Welt")), XlsxCell.Text(L.T("Datum")), XlsxCell.Text(vm.OverviewDateText)),
            Row(XlsxCell.Text(L.T("Welt")), XlsxCell.Text(L.T("Jahreszeit")), XlsxCell.Text(vm.OverviewSeasonText)),
            Row(XlsxCell.Text(L.T("Welt")), XlsxCell.Text(L.T("Gesamtbevölkerung")), XlsxCell.Text(vm.OverviewTotalPopulationText)),
            Row(XlsxCell.Text(L.T("Welt")), XlsxCell.Text(L.T("Stadtkassen gesamt")), XlsxCell.Text(vm.OverviewTotalTreasuryText)),
            Row(XlsxCell.Text(L.T("Welt")), XlsxCell.Text(L.T("Städte auf der Karte")), XlsxCell.Text(vm.OverviewTownCountText)),
            Row(XlsxCell.Text(L.T("Welt")), XlsxCell.Text(L.T("Schiffe gesamt")), XlsxCell.Text(vm.OverviewShipCountText)),
            Row(XlsxCell.Text(L.T("Welt")), XlsxCell.Text(L.T("Händler gesamt")), XlsxCell.Text(vm.OverviewMerchantCountText)),
            Row(XlsxCell.Text(L.T("Welt")), XlsxCell.Text(L.T("Kontore gesamt")), XlsxCell.Text(vm.OverviewOfficeCountText)),
            Row(XlsxCell.Text(L.T("Bevölkerung")), XlsxCell.Text(L.T("Reiche")), XlsxCell.Text(vm.OverviewRichText)),
            Row(XlsxCell.Text(L.T("Bevölkerung")), XlsxCell.Text(L.T("Wohlhabende")), XlsxCell.Text(vm.OverviewWealthyText)),
            Row(XlsxCell.Text(L.T("Bevölkerung")), XlsxCell.Text(L.T("Arme")), XlsxCell.Text(vm.OverviewPoorText)),
            Row(XlsxCell.Text(L.T("Bevölkerung")), XlsxCell.Text(L.T("Bettler")), XlsxCell.Text(vm.OverviewBeggarText)),
            Row(XlsxCell.Text(L.T("Bevölkerung")), XlsxCell.Text(L.T("Gesamt")), XlsxCell.Text(vm.OverviewTotalPopulationText)),
            Row(XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(vm.OverviewPlayerNameText)),
            Row(XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(L.T("Kontostand")), XlsxCell.Text(vm.OverviewPlayerMoneyText)),
            Row(XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(L.T("Heimatstadt")), XlsxCell.Text(vm.OverviewPlayerHometownText)),
            Row(XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(L.T("Geboren am")), XlsxCell.Text(vm.OverviewPlayerBirthText)),
            Row(XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(L.T("Ehepartner")), XlsxCell.Text(vm.OverviewPlayerSpouseText)),
            Row(XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(L.T("Hochzeit am")), XlsxCell.Text(vm.OverviewPlayerWeddingText)),
            Row(XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(vm.OverviewPlayerChildrenLabel), XlsxCell.Text(vm.OverviewPlayerChildrenText.Replace("\n", "; "))),
            Row(XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(L.T("Eigene Schiffe")), XlsxCell.Text(vm.OverviewPlayerShipsText)),
            Row(XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(L.T("Eigene Kontore")), XlsxCell.Text(vm.OverviewPlayerOfficesText)),
            Row(XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(L.T("Eigene Betriebe")), XlsxCell.Text(vm.OverviewPlayerBusinessesText)),
            Row(XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(L.T("Kontore in")), XlsxCell.Text(vm.OverviewPlayerOfficeTownsText))
        };

        foreach (InfoRow info in vm.OverviewWorldRows)
            rows.Add(Row(XlsxCell.Text(L.T("Politik")), XlsxCell.Text(info.Label), XlsxCell.Text(info.Value)));
        foreach (AldermanRow entry in vm.AldermanRows)
            rows.Add(Row(XlsxCell.Text(L.T("Eldermannwahl")), XlsxCell.Text($"{entry.Name}, {entry.Town}"), XlsxCell.Number(entry.Votes)));
        foreach (InfoRow info in vm.OverviewPlayerRows)
            rows.Add(Row(XlsxCell.Text(L.T("Spieler")), XlsxCell.Text(info.Label), XlsxCell.Text(info.Value)));

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(
            XlsxCell.Header(L.T("Aushang in")), XlsxCell.Header(L.T("Art")), XlsxCell.Header(L.T("Ware")), XlsxCell.Header(L.T("Menge")),
            XlsxCell.Header(L.T("Preis je Einheit")), XlsxCell.Header(L.T("Gesamt")), XlsxCell.Header(L.T("Frist"))));
        foreach (NoticeRow notice in vm.NoticeRows)
        {
            rows.Add(Row(
                XlsxCell.Text(notice.Town), XlsxCell.Text(notice.Kind), XlsxCell.Text(notice.Good), XlsxCell.Text(notice.Amount),
                XlsxCell.Number(notice.UnitPrice), XlsxCell.Number(notice.TotalPrice), XlsxCell.Text(notice.Deadline)));
        }

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(
            XlsxCell.Header(L.T("Kontor")), XlsxCell.Header(L.T("Verwalter (Stufe)")), XlsxCell.Header(L.T("Verwalter: Lohn Vorwoche")),
            XlsxCell.Header(L.T("Verwalter: Lohn je Tag")), XlsxCell.Header(L.T("Wachen")), XlsxCell.Header(L.T("Wachen: Kosten je Tag")),
            XlsxCell.Header(L.T("Gemieteter Lagerraum (Last = Goldstücke je Tag)"))));
        foreach (OfficeCostRow office in vm.OfficeCostRows)
        {
            rows.Add(Row(
                XlsxCell.Text(office.Town),
                XlsxCell.Text(office.Level),
                XlsxCell.Number(office.ManagerLastWeek),
                XlsxCell.Number(office.ManagerDailyCost),
                XlsxCell.Number(office.Guards),
                XlsxCell.Number(office.GuardsDailyCost),
                XlsxCell.Number(office.RentedLoads)));
        }

        return new XlsxSheet(L.T("Übersicht"), rows);
    }

    // Der Export enthält alle Hinweise, auch die in der Ansicht ausgeblendeten.
    private static XlsxSheet BuildTasksSheet(MainViewModel vm)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            Row(XlsxCell.Header(L.T("Bereich")), XlsxCell.Header(L.T("Ort")), XlsxCell.Header(L.T("Hinweis")), XlsxCell.Header(L.T("Angaben")), XlsxCell.Header(L.T("Dringend")))
        };
        foreach (TaskRow task in vm.AllTaskRows)
            rows.Add(Row(XlsxCell.Text(task.Kind), XlsxCell.Text(task.Place), XlsxCell.Text(task.Text), XlsxCell.Text(task.Detail), XlsxCell.Text(task.IsUrgent ? L.T("ja") : string.Empty)));

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(XlsxCell.Header(L.T("Termin")), XlsxCell.Header(L.T("Art")), XlsxCell.Header(L.T("Stadt")), XlsxCell.Header(L.T("Angaben"))));
        foreach (EventRow entry in vm.AllEventRows)
            rows.Add(Row(XlsxCell.Text(entry.Date), XlsxCell.Text(entry.Kind), XlsxCell.Text(entry.Town), XlsxCell.Text(entry.Detail)));

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(XlsxCell.Header(L.T("Frist")), XlsxCell.Header(L.T("Hanseauftrag")), XlsxCell.Header(L.T("Vergeben an")), XlsxCell.Header(L.T("Ziel"))));
        foreach (ContractRow contract in vm.ContractRows)
            rows.Add(Row(XlsxCell.Text(contract.Deadline), XlsxCell.Text(contract.Text), XlsxCell.Text(contract.Holder), XlsxCell.Text(contract.Goal)));
        return new XlsxSheet(L.T("Handlungsbedarf"), rows);
    }

    private static XlsxSheet BuildBalanceSheet(MainViewModel vm)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>();
        foreach ((string area, IReadOnlyList<BalanceRow> goods) in vm.GetAllBalances())
        {
            rows.Add(Row(XlsxCell.Section(area)));
            rows.Add(new[]
            {
                L.T("Ware"), L.T("Einheit"), L.T("Bewertung"), L.T("Vorrat"), L.T("Produktion je Woche"), L.T("Bürger je Woche"), L.T("Betriebe je Woche"), L.T("Mauerbau je Woche"),
                L.T("Bilanz je Woche"), vm.OtherSeasonHeader, L.T("Bilanz im Jahresmittel"), L.T("Vorrat reicht (Wochen)")
            }.Select(XlsxCell.Header).ToList());
            foreach (BalanceRow row in goods)
            {
                rows.Add(Row(
                    XlsxCell.Text(row.Name), XlsxCell.Text(row.Unit), XlsxCell.Text(row.Rating), XlsxCell.Number(row.Good.Stock),
                    XlsxCell.Number(row.Good.Production), XlsxCell.Number(row.Good.CitizenConsumption), XlsxCell.Number(row.Good.BusinessConsumption),
                    XlsxCell.Number(row.Good.WallBuilding), XlsxCell.Number(row.Good.Balance), XlsxCell.Number(row.Good.OtherSeasonBalance),
                    XlsxCell.Number(row.YearBalance), row.Good.WeeksLeft is double weeks ? XlsxCell.Number(weeks) : XlsxCell.Empty));
            }
            rows.Add(Row(XlsxCell.Empty));
        }
        rows.Add(Row(XlsxCell.Section(L.T("Importe von außerhalb der Hanse"))));
        rows.Add(Row(XlsxCell.Text(vm.SpiceDeliveryText)));
        rows.Add(new[] { L.T("Stadt"), L.T("Nächste Gewürzlieferung"), L.T("Menge (Fass)"), L.T("Auf dem Markt"), L.T("In deinem Kontor"), L.T("Kaufen bis (Fass)"), L.T("Höchstpreis"), L.T("Heute eingestellt") }.Select(XlsxCell.Header).ToList());
        foreach (SpiceRow row in vm.SpiceRows)
        {
            rows.Add(Row(XlsxCell.Text(row.Town), XlsxCell.Text(row.Date), XlsxCell.Text(row.Amount), XlsxCell.Number(row.Market), XlsxCell.Number(row.Office),
                XlsxCell.Text(row.Target), XlsxCell.Text(row.HighestPrice), XlsxCell.Text(row.Today)));
        }
        rows.Add(Row(XlsxCell.Empty));
        rows.Add(new[] { L.T("Ware"), L.T("Stadt"), L.T("Einheit"), L.T("Heute"), L.T("Höchstens je Tag"), L.T("Auf dem Markt"), L.T("Weniger ab"), L.T("Hört fast auf bei"), L.T("Zustand"), L.T("Kontorverwalter") }.Select(XlsxCell.Header).ToList());
        foreach (ImportRow row in vm.ImportRows)
        {
            rows.Add(Row(XlsxCell.Text(row.Good), XlsxCell.Text(row.Town), XlsxCell.Text(row.Unit), XlsxCell.Number(row.Today), XlsxCell.Number(row.Highest),
                XlsxCell.Number(row.Stock), XlsxCell.Number(row.SlowsAt), XlsxCell.Number(row.StopsAt), XlsxCell.Text(row.State), XlsxCell.Text(row.Purchase)));
        }

        return new XlsxSheet(L.T("Warenbilanz"), rows);
    }

    /// <summary>Die Tabelle, die auf der Seite „Verlauf“ gerade gewählt ist.</summary>
    private static XlsxSheet BuildHistorySheet(MainViewModel vm)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            Row(XlsxCell.Section(string.Join(" · ", new[] { vm.SelectedHistoryTopic.Name, vm.SelectedHistoryPlace, vm.UsesHistoryGood ? vm.SelectedHistoryGood : null }.OfType<string>()))),
            Row(XlsxCell.Text(vm.HistoryNote)),
            vm.HistoryColumns.Prepend(L.T("Zeitraum")).Select(XlsxCell.Header).ToList()
        };
        foreach (HistoryTableRow row in vm.HistoryRows)
        {
            IEnumerable<XlsxCell> cells = row.Numbers.Select(value => value is double number ? XlsxCell.Number(Math.Round(number, 2)) : XlsxCell.Empty)
                .Prepend(XlsxCell.Text(row.Period));
            rows.Add((row.Events.Length > 0 ? cells.Append(XlsxCell.Text(row.Events)) : cells).ToList());
        }

        return new XlsxSheet(L.T("Verlauf"), rows);
    }

    private static XlsxSheet BuildFinanceSheet(MainViewModel vm)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>();
        foreach (InfoRow info in vm.CreditRows)
            rows.Add(Row(XlsxCell.Text(info.Label), XlsxCell.Text(info.Value)));

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(new[] { L.T("Kredit"), L.T("Partner"), L.T("Rang"), L.T("Stadt"), L.T("Rückzahlung"), L.T("Vergeben am"), L.T("Fällig"), L.T("Ausfallquote"), L.T("Bei Pfändung") }.Select(XlsxCell.Header).ToList());
        foreach (LoanRow loan in vm.LoanRows)
        {
            rows.Add(Row(XlsxCell.Text(loan.Kind), XlsxCell.Text(loan.Partner), XlsxCell.Text(loan.Rank), XlsxCell.Text(loan.Town),
                XlsxCell.Number(loan.Repayment), XlsxCell.Text(loan.Granted), XlsxCell.Text(loan.Due), XlsxCell.Text(loan.Default), XlsxCell.Text(loan.Seizure)));
        }
        rows.Add(Row(XlsxCell.Empty));
        rows.Add(new[] { L.T("Aufnehmbar bei"), L.T("Stadt"), L.T("Rang"), L.T("Wochen"), L.T("Betrag"), L.T("Zins je Woche (%)"), L.T("Rückzahlung") }.Select(XlsxCell.Header).ToList());
        foreach (LoanOfferRow offer in vm.BorrowRows)
        {
            rows.Add(Row(XlsxCell.Text(offer.Person), XlsxCell.Text(offer.Town), XlsxCell.Text(offer.Rank), XlsxCell.Number(offer.Weeks),
                XlsxCell.Number(offer.Amount), XlsxCell.Number(offer.InterestPercent), XlsxCell.Number(offer.Repayment)));
        }

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(new[] { L.T("Vergebbar an"), L.T("Stadt"), L.T("Rang"), L.T("Wochen"), L.T("Betrag") }
            .Concat(LoanOfferCalculator.InterestLevels.SelectMany(level => new[]
            {
                $"{L.T("Zins je Woche (%)")}, {level.Name}", $"{L.T("Rückzahlung")}, {level.Name}", $"{L.T("Ausfallrisiko (%)")}, {level.Name}"
            })).Append(L.T("Pfändung bei Zinsstufe 5")).Select(XlsxCell.Header).ToList());
        foreach (LendRow offer in vm.AllLendRows)
        {
            rows.Add(new[] { XlsxCell.Text(offer.Person), XlsxCell.Text(offer.Town), XlsxCell.Text(offer.Rank), XlsxCell.Number(offer.Weeks), XlsxCell.Number(offer.Amount) }
                .Concat(offer.Levels.SelectMany(level => new[]
                {
                    XlsxCell.Number(level.InterestPercent), XlsxCell.Number(level.Repayment), level.Risk is double risk ? XlsxCell.Number(risk) : XlsxCell.Empty
                })).Append(XlsxCell.Text(offer.Ship.Replace("\n", ", "))).ToList());
        }

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(new[] { L.T("Firma"), L.T("Firmenwert"), L.T("Anteil (%)"), L.T("Inhaber"), L.T("Jetzt möglich"), L.T("Preis"), L.T("Nächste Dividende") }.Select(XlsxCell.Header).ToList());
        foreach (ShareRow share in vm.ShareRows)
        {
            rows.Add(Row(XlsxCell.Text(share.Company), XlsxCell.Number(share.CompanyValue), XlsxCell.Number(share.Percent), XlsxCell.Text(share.Holder),
                XlsxCell.Text(share.Offer), share.Price is int price ? XlsxCell.Number(price) : XlsxCell.Empty, XlsxCell.Text(share.Dividend)));
        }
        return new XlsxSheet(L.T("Kredite & Anteile"), rows);
    }

    private static XlsxSheet BuildTownComparisonSheet(MainViewModel vm, IReadOnlyList<TownSnapshot> towns)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>();
        var header = new List<XlsxCell> { XlsxCell.Header(L.T("Kennzahl / Ware")) };
        foreach (TownSnapshot town in towns)
            header.Add(XlsxCell.Header(town.NameDe));
        rows.Add(header);

        foreach (ComparisonMetricChoice choice in vm.ComparisonMetricChoices)
        {
            rows.Add(Row(XlsxCell.Section(choice.DisplayText)));
            foreach (HanseRow hanseRow in vm.BuildComparisonRows(towns, choice.Metric))
            {
                var line = new List<XlsxCell>(hanseRow.Values.Length + 1) { XlsxCell.Text(hanseRow.Name) };
                foreach (string value in hanseRow.Values)
                    line.Add(XlsxCell.Text(value));
                rows.Add(line);
            }
        }

        return new XlsxSheet(L.T("Städte-Vergleich"), rows);
    }

    private static XlsxSheet BuildTownsSheet(MainViewModel vm, IReadOnlyList<TownSnapshot> towns)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            Row(
                XlsxCell.Header(L.T("Stadt-ID")),
                XlsxCell.Header(L.T("Stadt")),
                XlsxCell.Header(L.T("Stadtkasse")),
                XlsxCell.Header(L.T("Reiche")),
                XlsxCell.Header(L.T("Wohlhabende")),
                XlsxCell.Header(L.T("Arme")),
                XlsxCell.Header(L.T("Bettler")),
                XlsxCell.Header(L.T("Einwohner gesamt")),
                XlsxCell.Header(L.T("Zufriedenheit Reiche")),
                XlsxCell.Header(L.T("Zufriedenheit Wohlhabende")),
                XlsxCell.Header(L.T("Zufriedenheit Arme")),
                XlsxCell.Header(L.T("Ware")),
                XlsxCell.Header(L.T("Effizienz")),
                XlsxCell.Header(L.T("Bestand")),
                XlsxCell.Header(L.T("Einheit")),
                XlsxCell.Header(L.T("Kaufpreis")),
                XlsxCell.Header(L.T("Verkaufspreis")),
                XlsxCell.Header(L.T("Produktion/Woche")),
                XlsxCell.Header(L.T("davon stadteigen")),
                XlsxCell.Header(L.T("davon eigene Betriebe")),
                XlsxCell.Header(L.T("davon Gegner")),
                XlsxCell.Header(L.T("Verbrauch/Woche")),
                XlsxCell.Header(L.T("davon Bürger")),
                XlsxCell.Header(L.T("davon stadteigene Betriebe")),
                XlsxCell.Header(L.T("davon eigene Betriebe")),
                XlsxCell.Header(L.T("davon Betriebe der Gegner")),
                XlsxCell.Header(L.T("Hinweis")),
                XlsxCell.Header(L.T("Schwund/Tag")))
        };

        foreach (TownSnapshot town in towns)
        {
            bool isBesieged = vm.World?.GetTown(town.ArrayIndex)?.IsBesieged == true;
            for (int i = 0; i < 20; i++)
            {
                GoodInfo good = GameDefinitions.Goods[i];
                GoodFlow flow = GoodFlow.Create(town, vm.World?.GetTown(town.ArrayIndex), good.Id);
                string efficiency = town.GetWareProductionMarker(good.Id) switch
                {
                    "+" => "+ (100%)",
                    "-" => "− (75%)",
                    _ => "—"
                };
                rows.Add(Row(
                    XlsxCell.Number((int)town.Id),
                    XlsxCell.Text(town.NameDe),
                    town.Treasury is int treasury ? XlsxCell.Number(treasury) : XlsxCell.Text(L.T("nicht lesbar")),
                    XlsxCell.Number(town.CitizensRich),
                    XlsxCell.Number(town.CitizensWealthy),
                    XlsxCell.Number(town.CitizensPoor),
                    XlsxCell.Number(town.CitizensBeggar),
                    XlsxCell.Number(town.CitizensTotal),
                    XlsxCell.Text(CitizenSatisfaction.GetLevelName(town.GetSatisfaction(0))),
                    XlsxCell.Text(CitizenSatisfaction.GetLevelName(town.GetSatisfaction(1))),
                    XlsxCell.Text(CitizenSatisfaction.GetLevelName(town.GetSatisfaction(2))),
                    XlsxCell.Text(good.NameDe),
                    XlsxCell.Text(efficiency),
                    XlsxCell.Number(town.GetGoodQuantity(good.Id)),
                    XlsxCell.Text(good.Unit),
                    MarketPrice.GetBuyPrice(town, good.Id) is int buyPrice ? XlsxCell.Number(buyPrice) : XlsxCell.Text("—"),
                    MarketPrice.GetSellPrice(town, good.Id) is int sellPrice ? XlsxCell.Number(sellPrice) : XlsxCell.Text("—"),
                    XlsxCell.Number(flow.Production),
                    XlsxCell.Number(flow.TownProduction),
                    XlsxCell.Number(flow.OwnProduction),
                    XlsxCell.Number(flow.RivalProduction),
                    XlsxCell.Number(flow.Consumption),
                    XlsxCell.Number(flow.Citizens),
                    XlsxCell.Number(flow.TownConsumption),
                    XlsxCell.Number(flow.OwnConsumption),
                    XlsxCell.Number(flow.RivalConsumption),
                    XlsxCell.Text(SupplyRating.Describe(town, good.Id, isBesieged)),
                    XlsxCell.Number(town.GetDailyExcess(good.Id, isBesieged) / (double)good.ScalingFactor)));
            }
        }

        return new XlsxSheet(L.T("Stadt-Übersicht"), rows);
    }

    /// <summary>Eine Zeile je Stadt: Politik, Steuern, Belegung, Ausbau und Werft.</summary>
    private static XlsxSheet BuildTownDetailsSheet(MainViewModel vm, IReadOnlyList<TownSnapshot> towns)
    {
        (TownComparisonMetric Metric, string Prefix)[] sections =
        {
            (TownComparisonMetric.Politics, string.Empty),
            (TownComparisonMetric.Occupancy, string.Empty),
            (TownComparisonMetric.Buildings, string.Empty),
            (TownComparisonMetric.Weapons, L.T("Waffenschmied: ")),
            (TownComparisonMetric.Shipyards, L.T("Werft ")),
            (TownComparisonMetric.AllBusinesses, L.T("Alle Betriebe: "))
        };
        List<(string Name, string[] Values)> columns = sections
            .SelectMany(section => vm.BuildComparisonRows(towns, section.Metric)
                .Select(row => (section.Prefix + row.Name, row.Values)))
            .ToList();

        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            new[] { XlsxCell.Header(L.T("Stadt")) }.Concat(columns.Select(column => XlsxCell.Header(column.Name))).ToList()
        };
        for (int town = 0; town < towns.Count; town++)
        {
            int index = town;
            rows.Add(new[] { XlsxCell.Text(towns[town].NameDe) }
                .Concat(columns.Select(column => XlsxCell.Text(column.Values[index])))
                .ToList());
        }

        return new XlsxSheet(L.T("Stadtdaten"), rows);
    }

    private static XlsxSheet BuildRoutesSheet(MainViewModel vm)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            Row(
                XlsxCell.Header(L.T("Schiff")), XlsxCell.Header(L.T("Händler")), XlsxCell.Header(L.T("Konvoi-ID")), XlsxCell.Header(L.T("Autoroute")),
                XlsxCell.Header(L.T("Halt")), XlsxCell.Header(L.T("Stadt")), XlsxCell.Header(L.T("Art")), XlsxCell.Header(L.T("Nächster Halt")),
                XlsxCell.Header(L.T("Ware")), XlsxCell.Header(L.T("Anweisung")), XlsxCell.Header(L.T("Menge")), XlsxCell.Header(L.T("Preisgrenze")))
        };

        foreach (RouteRow route in vm.RouteRows)
        {
            foreach (RouteStop stop in route.Stops)
            {
                foreach (RouteGood? good in stop.Goods.DefaultIfEmpty<RouteGood?>(null))
                {
                    rows.Add(Row(
                        XlsxCell.Text(route.ShipName),
                        XlsxCell.Text(route.MerchantName),
                        route.ConvoyId is ushort convoy ? XlsxCell.Number(convoy) : XlsxCell.Empty,
                        XlsxCell.Text(route.Status),
                        XlsxCell.Number(stop.Number),
                        XlsxCell.Text(stop.Town),
                        XlsxCell.Text(stop.KindText),
                        XlsxCell.Text(stop.IsNext ? L.T("ja") : string.Empty),
                        XlsxCell.Text(good is null ? string.Empty : GameDefinitions.Goods[(int)good.Good].NameDe),
                        XlsxCell.Text(good?.Action ?? L.T("keine")),
                        XlsxCell.Text(good?.Amount ?? string.Empty),
                        XlsxCell.Text(good?.Price ?? string.Empty)));
                }
            }
        }

        return new XlsxSheet(L.T("Routen"), rows);
    }

    private static XlsxSheet BuildConvoysSheet(MainViewModel vm)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            Row(
                XlsxCell.Header(L.T("Konvoi-ID")), XlsxCell.Header(L.T("Händler")), XlsxCell.Header(L.T("Schiffe (Anzahl)")), XlsxCell.Header(L.T("Schiffe")),
                XlsxCell.Header(L.T("Status")), XlsxCell.Header(L.T("Zielhafen")), XlsxCell.Header(L.T("Ankunft")),
                XlsxCell.Header(L.T("Laderaum (Fass)")), XlsxCell.Header(L.T("Beladen (Fass)")), XlsxCell.Header(L.T("Autoroute")))
        };
        foreach (ConvoyRow convoy in vm.ConvoyRows)
        {
            rows.Add(Row(
                XlsxCell.Number(convoy.Id), XlsxCell.Text(convoy.MerchantName), XlsxCell.Number(convoy.ShipCount), XlsxCell.Text(convoy.Ships),
                XlsxCell.Text(convoy.Status), XlsxCell.Text(convoy.Destination), XlsxCell.Text(convoy.Arrival),
                XlsxCell.Number(convoy.CapacityBarrels), XlsxCell.Number(convoy.LoadedBarrels), XlsxCell.Text(convoy.Route)));
        }

        return new XlsxSheet(L.T("Konvois"), rows);
    }

    private static XlsxSheet BuildTavernsSheet(MainViewModel vm)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            Row(XlsxCell.Header(L.T("Stadt")), XlsxCell.Header(L.T("Art")), XlsxCell.Header(L.T("Name")), XlsxCell.Header(L.T("Angaben")))
        };
        foreach (TavernRow guest in vm.AllTavernRows)
            rows.Add(Row(XlsxCell.Text(guest.Town), XlsxCell.Text(guest.Kind), XlsxCell.Text(guest.Name), XlsxCell.Text(guest.Detail)));

        return new XlsxSheet(L.T("Kneipen"), rows);
    }

    private static XlsxSheet BuildBusinessesSheet(MainViewModel vm)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            Row(
                XlsxCell.Header(L.T("Stadt")),
                XlsxCell.Header(L.T("Betriebstyp")),
                XlsxCell.Header(L.T("Anzahl")),
                XlsxCell.Header(L.T("Beschäftigte")),
                XlsxCell.Header(L.T("Arbeitsplätze")),
                XlsxCell.Header(L.T("Effizienz")))
        };

        foreach (OwnBusinessDetailRow row in vm.AllOwnBusinessRows)
        {
            rows.Add(Row(
                XlsxCell.Text(row.TownName),
                XlsxCell.Text(row.BusinessName),
                XlsxCell.Number(row.Count),
                XlsxCell.Number(row.Employees),
                XlsxCell.Number(row.Workplaces),
                XlsxCell.Text(row.Efficiency)));
        }

        if (!string.IsNullOrEmpty(vm.BusinessesErrorText))
            rows.Add(Row(XlsxCell.Text(L.T("Hinweis")), XlsxCell.Text(vm.BusinessesErrorText)));

        return new XlsxSheet(L.T("Betriebe"), rows);
    }

    private static XlsxSheet BuildMerchantsSheet(MainViewModel vm)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            Row(
                XlsxCell.Header(L.T("Name")),
                XlsxCell.Header(L.T("Rolle")),
                XlsxCell.Header(L.T("Kontostand")),
                XlsxCell.Header(L.T("Heimatstadt")),
                XlsxCell.Header(L.T("Geboren am")),
                XlsxCell.Header(L.T("Ehepartner")),
                XlsxCell.Header(L.T("Hochzeit am")),
                XlsxCell.Header(L.T("Kinder (Anzahl)")),
                XlsxCell.Header(L.T("Kinder")),
                XlsxCell.Header(L.T("Kontore (Anzahl)")),
                XlsxCell.Header(L.T("Kontore in")),
                XlsxCell.Header(L.T("Schiffe (Anzahl)")),
                XlsxCell.Header(L.T("Schiffe")),
                XlsxCell.Header(L.T("Betriebe (Anzahl)")),
                XlsxCell.Header(L.T("Betriebe (Art × Anzahl in Stadt)")),
                XlsxCell.Header(L.T("Betriebsdaten-Fehler")),
                XlsxCell.Header(L.T("Händler-ID")),
                XlsxCell.Header(L.T("Rang, Ansehen und Firmenwert")))
        };

        foreach (MerchantRowViewModel m in vm.Merchants)
        {
            string shipNames = string.Join(", ", m.Ships.Select(s => s.Name));
            string businessText = string.Join(", ", m.Businesses.Select(b => $"{b.BusinessName} {b.Count:0.##} ({b.TownName})"));
            rows.Add(Row(
                XlsxCell.Text(m.Name),
                XlsxCell.Text(m.RoleText),
                XlsxCell.Text(m.MoneyText),
                XlsxCell.Text(m.Hometown),
                XlsxCell.Text(m.BirthText),
                XlsxCell.Text(m.SpouseText),
                XlsxCell.Text(m.WeddingText),
                XlsxCell.Number(m.ChildrenCount),
                XlsxCell.Text(m.ChildrenText.Replace("\n", "; ")),
                XlsxCell.Number(m.OfficeCount),
                XlsxCell.Text(m.OfficeTownsText),
                XlsxCell.Number(m.ShipCount),
                XlsxCell.Text(shipNames),
                XlsxCell.Number(m.BusinessCount),
                XlsxCell.Text(businessText),
                XlsxCell.Text(m.BusinessDataError ?? string.Empty),
                XlsxCell.Number(m.Index),
                XlsxCell.Text(m.StandingText)));
        }

        return new XlsxSheet(L.T("Händler-Übersicht"), rows);
    }

    private static XlsxSheet BuildShipsSheet(MainViewModel vm)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            Row(
                XlsxCell.Header(L.T("Index")),
                XlsxCell.Header(L.T("Name")),
                XlsxCell.Header(L.T("Händler-ID")),
                XlsxCell.Header(L.T("Händler")),
                XlsxCell.Header(L.T("Konvoi-ID")),
                XlsxCell.Header(L.T("Status")),
                XlsxCell.Header(L.T("Karte-X")),
                XlsxCell.Header(L.T("Karte-Y")),
                XlsxCell.Header(L.T("Ladung")),
                XlsxCell.Header(L.T("Zielhafen")),
                XlsxCell.Header(L.T("Letzter Hafen")),
                XlsxCell.Header(L.T("Kapitän")),
                XlsxCell.Header(L.T("Alter")),
                XlsxCell.Header(L.T("Handel")),
                XlsxCell.Header(L.T("Navigation")),
                XlsxCell.Header(L.T("Kampf")),
                XlsxCell.Header(L.T("Matrosen")),
                XlsxCell.Header(L.T("Wochenlohn")),
                XlsxCell.Header(L.T("Typ")),
                XlsxCell.Header(L.T("Stufe")),
                XlsxCell.Header(L.T("Zustand (%)")),
                XlsxCell.Header(L.T("Laderaum (Fass)")),
                XlsxCell.Header(L.T("Beladen (Fass)")),
                XlsxCell.Header(L.T("Warenwert")),
                XlsxCell.Header(L.T("Bewaffnung")),
                XlsxCell.Header(L.T("Entermesser")),
                XlsxCell.Header(L.T("Ankunft")),
                XlsxCell.Header(L.T("Autoroute")),
                XlsxCell.Header(L.T("Reparaturhafen")))
        };

        foreach (ShipInfo ship in vm.Ships)
        {
            rows.Add(Row(
                XlsxCell.Number(ship.Index),
                XlsxCell.Text(ship.Name),
                ship.MerchantId.HasValue ? XlsxCell.Number(ship.MerchantId.Value) : XlsxCell.Empty,
                XlsxCell.Text(ship.MerchantName),
                ship.ConvoyId.HasValue ? XlsxCell.Number(ship.ConvoyId.Value) : XlsxCell.Empty,
                XlsxCell.Text(ship.StatusText),
                XlsxCell.Number(ship.X),
                XlsxCell.Number(ship.Y),
                XlsxCell.Text(ship.Cargo),
                XlsxCell.Text(ship.DestinationTown),
                XlsxCell.Text(ship.LastTown),
                XlsxCell.Text(ship.Captain?.DisplayName),
                ship.Captain?.Age is int age ? XlsxCell.Number(age) : XlsxCell.Empty,
                SkillCell(ship.Captain?.Trade),
                SkillCell(ship.Captain?.Navigation),
                SkillCell(ship.Captain?.Combat),
                ship.Sailors is ushort sailors ? XlsxCell.Number(sailors) : XlsxCell.Empty,
                ship.WeeklyWage is int wage ? XlsxCell.Number(wage) : XlsxCell.Empty,
                XlsxCell.Text(ship.TypeName),
                XlsxCell.Number(ship.UpgradeLevel),
                ship.ConditionPercent is int condition ? XlsxCell.Number(condition) : XlsxCell.Empty,
                XlsxCell.Number(ship.CapacityBarrels),
                XlsxCell.Number(ship.LoadedBarrels),
                ship.CargoValue is int cargoValue ? XlsxCell.Number(cargoValue) : XlsxCell.Empty,
                XlsxCell.Text(ship.WeaponsText),
                ship.Cutlasses is int cutlasses ? XlsxCell.Number(cutlasses) : XlsxCell.Empty,
                XlsxCell.Text(ship.ArrivalText),
                XlsxCell.Text(ship.RouteText),
                XlsxCell.Text(ship.RepairTowns)));
        }

        return new XlsxSheet(L.T("Schiffe"), rows);

        XlsxCell SkillCell(byte? points) => points is byte value
            ? XlsxCell.Number(CaptainInfo.GetLevel(value, vm.ShowSkillDecimals))
            : XlsxCell.Empty;
    }

    private static XlsxSheet BuildConvoyPlannerSheet(MainViewModel vm, IReadOnlyList<TownSnapshot> towns)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            Row(XlsxCell.Section(L.T("Städte & Routen-Einstellungen"))),
            Row(
                XlsxCell.Header(L.T("Stadt")),
                XlsxCell.Header(L.T("Zentral-/Regionallager")),
                XlsxCell.Header(L.T("Versorgt durch")),
                XlsxCell.Header(L.T("Konvoi")),
                XlsxCell.Header(L.T("Laderaum")),
                XlsxCell.Header(L.T("Auslastung")),
                XlsxCell.Header(L.T("Langsamstes Schiff")),
                XlsxCell.Header(L.T("Reserve (Tage)")),
                XlsxCell.Header(L.T("Route exportieren")),
                XlsxCell.Header(L.T("Einfache Fahrt")),
                XlsxCell.Header(L.T("Umlauf")),
                XlsxCell.Header(L.T("Hinweis")))
        };

        var townNameById = towns.ToDictionary(t => (int)t.Id, t => t.NameDe);
        foreach (TownSupplySettings s in vm.TownSupplySettings)
        {
            string assignedHub = s.AssignedHubId is int hubId && townNameById.TryGetValue(hubId, out string? name)
                ? name
                : "—";
            rows.Add(Row(
                XlsxCell.Text(s.TownName),
                XlsxCell.Text(s.IsHub ? L.T("Ja") : L.T("Nein")),
                XlsxCell.Text(assignedHub),
                XlsxCell.Text(s.SelectedConvoy?.Name ?? "—"),
                XlsxCell.Text(s.CapacityText),
                XlsxCell.Text(s.HasConvoy ? s.LoadText : $"{s.LoadPercentage}%"),
                XlsxCell.Text(s.HasConvoy ? s.ShipText : vm.ShipTypeChoices.First(choice => choice.Type == s.SlowestShipType).Name),
                XlsxCell.Number(s.ReserveDays),
                XlsxCell.Text(s.IsRouteExported ? L.T("Ja") : L.T("Nein")),
                XlsxCell.Text(s.TravelText),
                XlsxCell.Text(s.CycleText),
                XlsxCell.Text(s.RouteWarning)));
        }

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(XlsxCell.Section(L.T("Benötigte Lademengen (ohne Waffen, ohne selbst-/unzugeordnete Städte)"))));

        AddTownTable(vm.SupplyRows);
        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(XlsxCell.Section(L.T("Ladung aller Konvois auf dem Rückweg"))));
        AddTownTable(vm.CollectRows);
        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(XlsxCell.Section(L.T("Anweisungen an die Kontorverwalter"))));
        foreach (OfficeRegion region in vm.AllOfficeRegions)
        {
            rows.Add(Row(XlsxCell.Section(region.Title)));
            AddHeader(L.T("Stadt"), L.T("Ware"), L.T("Auftrag"), L.T("Preis"), L.T("Menge im Kontor"), L.T("Konvoi"), L.T("Im Spiel eingestellt"), L.T("Zu beachten"), L.T("So gerechnet"));
            AddTexts(region.Rows.Select(row => new[]
            {
                row.Town, row.Good, row.Action, row.Price, row.Amount, row.Convoy, row.Today, row.Hint, row.Calculation
            }));
        }

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(XlsxCell.Section(L.T("Vollversorgung je Woche im Jahresmittel, heute und nach allen empfohlenen Neubauten"))));
        foreach (CoverageRegion region in vm.CoverageRegions)
        {
            rows.Add(Row(XlsxCell.Section(region.Title)));
            AddHeader(new[] { L.T("Ware"), L.T("Einheit"), L.T("Bedarf"), L.T("davon Mauer"), L.T("Herstellung"), L.T("Zufuhr"), L.T("Abgabe"), L.T("Versorgt %"),
                L.T("Bedarf danach"), L.T("Herstellung danach"), L.T("Zufuhr danach"), L.T("Abgabe danach"), L.T("Versorgt danach %") }.Concat(region.Towns).ToArray());
            foreach (CoverageRow row in region.Rows)
            {
                RegionSupply supply = row.Supply;
                rows.Add(new[] { XlsxCell.Text(row.Name), XlsxCell.Text(row.Unit) }.Concat(new[]
                {
                    supply.Consumption, supply.Walls, supply.Production, supply.ImportNow, supply.ExportNow, supply.CoverageNow,
                    supply.ConsumptionAfter, supply.ProductionAfter, supply.ImportAfter, supply.ExportAfter, supply.CoverageAfter
                }.Select(value => XlsxCell.Number(Math.Round(value, 1)))).Concat(row.Values.Select(value => XlsxCell.Text(value))).ToList());
            }
        }

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(XlsxCell.Section(L.T("Neue Betriebe"))));
        rows.Add(Row(XlsxCell.Text(L.F($"Ziel: {vm.GoalChoices.FirstOrDefault(choice => choice.IsSelected)?.Name ?? L.T("noch nicht gewählt")}"))));
        rows.Add(Row(XlsxCell.Text(vm.ProposalSummary)));
        foreach (ProposalRegion region in vm.ProposalRegions)
        {
            rows.Add(Row(XlsxCell.Section(region.Title)));
            AddHeader(new[] { L.T("Betrieb"), L.T("Gesamt"), L.T("Ertrag je Woche") }.Concat(region.Towns).ToArray());
            AddTexts(region.Rows.Select(row => new[] { row.Name, row.Count, row.Output }.Concat(row.Values)));
        }

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(XlsxCell.Section(L.T("Empfohlene Reihenfolge des Ausbaus"))));
        AddHeader(L.T("Schritt"), L.T("Stadt"), L.T("Region"), L.T("Betrieb"), L.T("Bauen"), L.T("Danach in der Stadt"), L.T("Arbeitsplätze"), L.T("Bedarf gedeckt"), L.T("Rohstoff für"), L.T("Gebaut insgesamt"));
        foreach (OrderRow row in vm.OrderRows)
        {
            rows.Add(Row(XlsxCell.Number(row.Step), XlsxCell.Text(row.Town), XlsxCell.Text(row.Region), XlsxCell.Text(row.Business), XlsxCell.Number(row.Count),
                XlsxCell.Number(row.TownCount), XlsxCell.Number(row.Workers), XlsxCell.Text(row.Reason), XlsxCell.Text(row.Customer), XlsxCell.Number(row.TotalCount)));
        }

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(XlsxCell.Section(L.T("Ausgleich der Regionen: Routen zwischen den Lagern"))));
        AddHeader(L.T("Route"), L.T("Exportieren"), L.T("Auslastung %"), L.T("Langsamstes Schiff"), L.T("Einfache Fahrt"), L.T("Umlauf"), L.T("Laderaum hin"), L.T("Laderaum zurück"), L.T("Routen-Datei"));
        foreach (HubRoute route in vm.HubRoutes)
        {
            rows.Add(Row(XlsxCell.Text(route.Name), XlsxCell.Text(route.IsExported ? L.T("Ja") : L.T("Nein")), XlsxCell.Number(route.LoadPercentage), XlsxCell.Text(route.SlowestShipType.ToString()),
                XlsxCell.Text(route.TravelText), XlsxCell.Text(route.CycleText), XlsxCell.Text(route.OutwardText), XlsxCell.Text(route.ReturnText), XlsxCell.Text(route.FileText)));
        }

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(XlsxCell.Section(L.T("Ausgleich der Regionen: Waren nach Route"))));
        AddHeader(L.T("Route"), L.T("Ware"), L.T("Einheit"), L.T("Heute je Woche"), L.T("Ladung je Umlauf"), L.T("Nach Neubau je Woche"));
        foreach (TransferRow row in vm.TransferRows)
        {
            rows.Add(Row(XlsxCell.Text(row.Route), XlsxCell.Text(row.Name), XlsxCell.Text(row.Unit),
                XlsxCell.Number(row.Now), XlsxCell.Number(row.Load), XlsxCell.Number(row.After)));
        }

        rows.Add(Row(XlsxCell.Empty));
        rows.Add(Row(XlsxCell.Section(L.T("Alle Lieferungen je Umlauf"))));
        AddHeader(L.T("Art"), L.T("Von"), L.T("Nach"), L.T("Ware"), L.T("Menge"), L.T("Einheit"));
        foreach ((string kind, string from, string to, GoodId good, double amount) in vm.GetAllDeliveries())
        {
            GoodInfo info = GameDefinitions.Goods[(int)good];
            rows.Add(Row(XlsxCell.Text(kind), XlsxCell.Text(from), XlsxCell.Text(to), XlsxCell.Text(info.NameDe), XlsxCell.Number(amount), XlsxCell.Text(info.Unit)));
        }

        return new XlsxSheet(L.T("Konvoiplaner & Kontorverwalter"), rows);

        void AddHeader(params string[] headers) => rows.Add(headers.Select(header => XlsxCell.Header(header)).ToList());

        void AddTexts(IEnumerable<IEnumerable<string>> table) =>
            rows.AddRange(table.Select(values => values.Select(value => XlsxCell.Text(value)).ToList()));

        void AddTownTable(IEnumerable<SupplyRow> table)
        {
            AddHeader(towns.Select(town => town.NameDe).Prepend(L.T("Einheit")).Prepend(L.T("Ware")).ToArray());
            foreach (SupplyRow row in table)
                rows.Add(row.Values.Prepend(row.Unit).Prepend(row.Name).Select(value => XlsxCell.Text(value)).ToList());
        }
    }

    private static XlsxSheet BuildDataBrowserSheet(MainViewModel vm)
    {
        var rows = new List<IReadOnlyList<XlsxCell>>
        {
            Row(XlsxCell.Header(L.T("Feld")), XlsxCell.Header(L.T("Wert"))),
            Row(XlsxCell.Text(L.T("Spielprozess")), XlsxCell.Text(vm.DataBrowserProcessText)),
            Row(XlsxCell.Text(L.T("Modul-Basisadresse")), XlsxCell.Text(vm.DataBrowserModuleBaseText)),
            Row(XlsxCell.Text(L.T("GameWorld-Adresse")), XlsxCell.Text(vm.DataBrowserGameWorldText)),
            Row(XlsxCell.Text(L.T("Städte-Basisadresse")), XlsxCell.Text(vm.DataBrowserTownsBaseText)),
            Row(XlsxCell.Text(L.T("Städte auf Karte")), XlsxCell.Text(vm.DataBrowserTownsCountText)),
            Row(XlsxCell.Text(L.T("Kontore gesamt")), XlsxCell.Text(vm.DataBrowserOfficesCountText)),
            Row(XlsxCell.Text(L.T("Spielzeit-Rohwert (+0x14)")), XlsxCell.Text(vm.DataBrowserGameTimeRawText)),
            Row(XlsxCell.Empty),
            Row(
                XlsxCell.Header(L.T("Index")),
                XlsxCell.Header(L.T("ID")),
                XlsxCell.Header(L.T("Stadt")),
                XlsxCell.Header(L.T("Speicheradresse")),
                XlsxCell.Header(L.T("Stadtkasse (+0x700)")),
                XlsxCell.Header(L.T("Einwohner")),
                XlsxCell.Header(L.T("Betriebsdaten")))
        };

        foreach (DataBrowserTownRow row in vm.DataBrowserTownRows)
        {
            rows.Add(Row(
                XlsxCell.Number(row.ArrayIndex),
                XlsxCell.Number(row.TownId),
                XlsxCell.Text(row.Name),
                XlsxCell.Text(row.AddressHex),
                XlsxCell.Text(row.TreasuryText),
                XlsxCell.Number(row.CitizensTotal),
                XlsxCell.Text(row.BusinessStatus)));
        }

        return new XlsxSheet(L.T("Datenbrowser"), rows);
    }

    private static IReadOnlyList<XlsxCell> Row(params XlsxCell[] cells) => cells;
}
