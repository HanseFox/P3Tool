using System.Globalization;
using Diagnostic;
using P3Tool.Calculation;

namespace P3Tool.ViewModels;

/// <summary>Laufende Belagerung im Bereich „Landesfürst“ der Stadt-Übersicht.</summary>
public sealed partial class MainViewModel
{
    private const int PitchRawPerBarrel = 200;
    private static readonly string[] AttackerNames =
    {
        L.T("Fußsoldaten"), L.T("Bogenschützen"), L.T("Armbrustschützen"), L.T("Musketenschützen"), L.T("Katapulte")
    };

    /// <summary>Kurzer Stand für den Handlungsbedarf.</summary>
    internal static string FormatSiege(SiegeInfo siege, TownSnapshot town, TownDetails details) => siege.HasFallen
        ? L.T("Die Stadt ist gefallen.")
        : L.F($"{siege.Attackers} Angreifer gegen {siege.Defenders} Verteidiger · ") + GetSiegeAdvice(siege, town, details).Label;

    private static InfoRow GetSiegeAdvice(SiegeInfo siege, TownSnapshot town, TownDetails details)
    {
        if (siege.HasFallen)
            return new InfoRow(L.T("Die Stadt ist gefallen."), siege.PlunderSteps > 0
                ? L.F($"Die Angreifer plündern noch etwa {GetDays(siege.PlunderSteps)} Tage und ziehen dann ab.") : string.Empty, true);

        int pitch = town.RawGoods[(int)GoodId.Pitch];
        int ransom = PrinceCalculator.GetRansom(town.CitizensTotal, town.ArrayIndex, siege.MarchSteps);
        SiegeAdvice advice = SiegeForecast.GetAdvice(siege, pitch, siege.RansomOffers > 0 && town.Treasury >= ransom, out SiegeResult result, out int sallyDays);
        int[]? recruits = null;
        if (advice != SiegeAdvice.Wait)
        {
            (int[] available, int total) = GetPossibleRecruits(town, details);
            recruits = SiegeForecast.GetRecruits(siege, pitch, available, total);
            if (recruits is not null)
                advice = SiegeAdvice.Recruit;
        }
        string office = details.MayorIsPlayer || advice == SiegeAdvice.Wait ? string.Empty : L.T(" Das kann nur der Bürgermeister veranlassen.");
        switch (advice)
        {
            case SiegeAdvice.Wait:
                string reason = L.T("Die Stadt wehrt den Angriff voraussichtlich ab.");
                if (siege.IsGateOpen)
                    return new InfoRow(L.T("Empfehlung: Abwarten"), reason);
                SiegeResult sally = SiegeForecast.Run(siege, pitch, 0);
                reason += !sally.IsWon
                    ? L.T(" Kein Ausfall: Er würde jetzt mit einer Niederlage enden.")
                    : sally.GuardsLeft == result.GuardsLeft
                    ? L.F($" Ein Ausfall jetzt würde ebenso gelingen (etwa {sally.Days} Tage), am Ende blieben gleich viele Stadtwachen übrig ({sally.GuardsLeft}).")
                    : L.F($" Ein Ausfall jetzt würde auch gelingen (etwa {sally.Days} Tage), übrig blieben {sally.GuardsLeft} statt {result.GuardsLeft} Stadtwachen.");
                bool needsPitch = result.PitchRaw > 0 && !SiegeForecast.Run(siege, 0).IsWon;
                return new InfoRow(L.T("Empfehlung: Abwarten"),
                    needsPitch ? reason + L.T(" Ohne Pech auf dem Markt würde die Stadt fallen.") : reason);
            case SiegeAdvice.Recruit:
                return new InfoRow(L.T("Empfehlung: Stadtwache nachrüsten"),
                    L.F($"Ohne Verstärkung würde die Stadt voraussichtlich fallen. Jetzt anwerben: {FormatRecruits(recruits!)}. ")
                    + L.T("Je Truppenart wird nur ein Mann pro Woche fertig, deshalb sofort anwerben.") + office, true);
            case SiegeAdvice.SallyNow:
                return new InfoRow(L.T("Empfehlung: Ausfall"),
                    L.T("Durch Abwarten würde die Stadt fallen, ein Ausfall jetzt gelingt voraussichtlich.") + office, true);
            case SiegeAdvice.SallyLater:
                return new InfoRow(L.F($"Empfehlung: Ausfall in etwa {sallyDays} Tagen"),
                    L.T("Ohne Ausfall würde die Stadt fallen. Bis dahin schwächen Schützen und Pech die Angreifer.") + office, true);
            case SiegeAdvice.Ransom:
                return new InfoRow(L.T("Empfehlung: Freikaufen"),
                    L.F($"Die Stadt würde voraussichtlich in etwa {result.Days} Tagen fallen, auch mit einem Ausfall.") + office + GetRecruitObstacle(town, details), true);
            default:
                return new InfoRow(L.T("Niederlage droht"),
                    L.F($"Die Stadt würde voraussichtlich in etwa {result.Days} Tagen fallen, und Freikaufen ist nicht möglich.") + GetRecruitObstacle(town, details), true);
        }
    }

    /// <summary>
    /// Je Mann nötig: 20 Bettler, 5 Waffen (beim Spieler als Bürgermeister aus seinem Kontor, sonst vom Markt) und ein
    /// genehmigter Platz; je Truppenart höchstens 10, 20 oder 40 nach Mauerstufe (Spielcode 0x0051D4C0).
    /// </summary>
    private static (int[] Available, int Total) GetPossibleRecruits(TownSnapshot town, TownDetails details)
    {
        const int rawWeaponsPerMan = 50;
        if (details.Garrison is not GarrisonInfo garrison)
            return (new int[4], 0);
        int[]? weapons = details.MayorIsPlayer ? details.Flows?.OwnStock : town.RawGoods;
        int limit = 10 << Math.Clamp(details.WallLevel - 1, 0, 2);
        int[] available = Enumerable.Range(0, 4).Select(kind => Math.Max(0, Math.Min(
            limit - garrison.InService[kind] - garrison.InTraining[kind],
            (weapons?[(int)GoodId.Sword + kind] ?? 0) / rawWeaponsPerMan))).ToArray();
        int places = details.HasCouncil ? Math.Max(0, garrison.ApprovedSize - garrison.Total) : int.MaxValue;
        return (available, Math.Min(places, town.CitizensBeggar / BeggarsPerRecruit));
    }

    private const int BeggarsPerRecruit = 20;

    private static string GetRecruitObstacle(TownSnapshot town, TownDetails details)
    {
        (int[] available, int total) = GetPossibleRecruits(town, details);
        if (details.Garrison is not GarrisonInfo garrison)
            return string.Empty;
        if (details.HasCouncil && garrison.Total >= garrison.ApprovedSize)
            return L.T(" Nachrüsten geht nicht: Alle genehmigten Plätze der Stadtwache sind besetzt.");
        if (town.CitizensBeggar < BeggarsPerRecruit)
            return L.F($" Nachrüsten geht nicht: Je Mann braucht es {BeggarsPerRecruit} Bettler, in der Stadt sind {town.CitizensBeggar}. Während der Belagerung kommen nur 15 je gefallenem Verteidiger dazu.");
        return available.Sum() == 0 && total > 0
            ? L.T(" Nachrüsten geht nicht: Es fehlen Waffen; als Bürgermeister brauchst du sie im eigenen Kontor.")
            : L.T(" Auch Nachrüsten reicht nicht mehr aus.");
    }

    private static string FormatRecruits(IReadOnlyList<int> recruits) => string.Join(", ", recruits
        .Select((count, kind) => (Count: count, Name: GarrisonInfo.Names[kind]))
        .Where(troop => troop.Count > 0).Select(troop => $"{troop.Count} × {troop.Name}"));

    private static int GetDays(int steps) => (steps + SiegeForecast.StepsPerDay - 1) / SiegeForecast.StepsPerDay;

    private IReadOnlyList<InfoRow> BuildSiegeRows(SiegeInfo siege, TownSnapshot town)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        var rows = new List<InfoRow>();
        if (siege.HasFallen)
            return rows;

        int pitch = town.RawGoods[(int)GoodId.Pitch];
        SiegeResult waiting = SiegeForecast.Run(siege, pitch);
        if (siege.StepsToBattle > 0)
            rows.Add(new InfoRow(L.T("Kampfbeginn"), L.F($"in etwa {GetDays(siege.StepsToBattle)} Tagen")));
        rows.Add(new InfoRow(L.T("Dauer"), L.F($"noch etwa {waiting.Days} Tage bis zum {GameTime.FormatDate(siege.TimeRaw + (uint)waiting.Steps)}, dann ")
            + (waiting.IsWon ? L.T("ziehen die Angreifer ab") : L.T("fällt die Stadt")), !waiting.IsWon));
        rows.Add(new InfoRow(L.T("Angreifer"), FormatTroops(siege.AttackersRaw, AttackerNames)));
        rows.Add(new InfoRow(L.T("Verteidiger"), FormatTroops(siege.DefendersRaw, GarrisonInfo.Names)));
        rows.Add(new InfoRow(L.T("Stadttor"), siege.IsGateOpen ? L.T("offen") : $"{siege.GatePercent}%", siege.IsGateOpen));
        rows.Add(new InfoRow(L.T("Ramme"), siege.RamPercent > 0 ? $"{siege.RamPercent}%" : L.T("zerstört")));
        rows.Add(new InfoRow(L.T("Torgeschütze"), FormatGuns(siege)));
        if (!siege.IsGateOpen)
        {
            rows.Add(new InfoRow(L.T("Pechnase"), siege.HasPitchChute ? L.T("im Einsatz") : L.T("keine am angegriffenen Tor")));
            double stock = pitch / (double)PitchRawPerBarrel, need = waiting.PitchRaw / (double)PitchRawPerBarrel;
            rows.Add(new InfoRow(L.T("Pech auf dem Markt"),
                L.F($"{stock.ToString("N0", culture)} Fass, der Kampf braucht noch etwa {need.ToString("N0", culture)}"), pitch <= waiting.PitchRaw));
        }
        if (FormatRansom(siege, town) is { Length: > 0 } ransom)
            rows.Add(new InfoRow(L.T("Freikauf"), ransom));
        return rows;
    }

    private static string FormatTroops(IReadOnlyList<int> raw, IReadOnlyList<string> names)
    {
        string troops = string.Join(", ", raw.Select((value, kind) => (Count: value >> 16, Name: names[kind]))
            .Where(troop => troop.Count > 0).Select(troop => $"{troop.Count} {troop.Name}"));
        return troops.Length == 0 ? L.T("keine") : troops;
    }

    /// <summary>Geschütze am angegriffenen Tor; beschossen wird immer nur eines.</summary>
    private static string FormatGuns(SiegeInfo siege)
    {
        if (siege.Guns == 0)
            return L.T("keine");
        IEnumerable<string> kinds = siege.LargeGuns.Take(siege.Guns).GroupBy(isLarge => isLarge)
            .Select(group => $"{group.Count()} × {(group.Key ? L.T("Kanone") : L.T("Bombarde"))}");
        string guns = siege.LargeGuns.Count == 0 ? siege.Guns.ToString(CultureInfo.CurrentCulture) : string.Join(", ", kinds);
        return guns + (siege.Guns == 1 ? L.F($", zu {siege.GunPercent}% intakt") : L.F($", das beschossene zu {siege.GunPercent}% intakt"));
    }
}
