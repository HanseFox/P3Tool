using System.Globalization;
using Diagnostic;

namespace P3Tool.Calculation;

// Regeln aus dem Spielcode (PROJECT_NOTES.md, Abschnitt 3.L). Reine Rechnungen ohne Zugriff auf Spiel oder Oberfläche.

/// <summary>Speisung der Bettler durch eine Spende in der Kirche (Spielcode 0x005CB020).</summary>
public static class AlmsCalculator
{
    /// <summary>Punkte, ab denen die Spende „großzügig“ bzw. „überaus großzügig“ genannt wird.</summary>
    public const int GenerousPoints = 10, LavishPoints = 50;
    private const int HighestAmount = 5_000;

    /// <summary>Annehmbare Nahrung; den Wein bewertet das Spiel mit dem Preis von Salz.</summary>
    public static readonly (GoodId Good, GoodId PricedAs)[] Foods =
    {
        (GoodId.Grain, GoodId.Grain), (GoodId.Meat, GoodId.Meat), (GoodId.Fish, GoodId.Fish),
        (GoodId.Beer, GoodId.Beer), (GoodId.Wine, GoodId.Salt)
    };

    /// <summary>
    /// Warenwert je Punkt; null, wenn die Zufriedenheit nicht lesbar ist. Bei unzufriedenen Armen misslingt dem Spiel
    /// die Wurzel, sie zählt dann als 0. Schon eine kleine Spende gilt deshalb als großzügig.
    /// </summary>
    public static int? GetValuePerPoint(TownSnapshot town) => town.GetSatisfaction(2) is short satisfaction
        ? (int)Math.Sqrt(Math.Max(0, town.CitizensTotal * satisfaction / 18)) + 8
        : null;

    /// <summary>Kleinste Menge einer einzelnen Ware, die die Punktzahl erreicht; null, wenn sie nicht erreichbar ist.</summary>
    public static int? GetRequiredAmount(TownSnapshot town, GoodId pricedAs, int points)
    {
        if (GetValuePerPoint(town) is not int valuePerPoint)
            return null;

        int required = points * valuePerPoint, low = 1, high = HighestAmount;
        if (MarketPrice.GetSellTotal(town, pricedAs, high) is not int best || best < required)
            return null;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (MarketPrice.GetSellTotal(town, pricedAs, middle) >= required)
                high = middle;
            else
                low = middle + 1;
        }

        return low;
    }
}

/// <summary>Baustoffe für den Kirchenausbau (Spielcode 0x004FE877).</summary>
public static class ChurchSupply
{
    /// <summary>
    /// Fehlmenge auf dem Markt, bis die Kirche alles bekommt. Sie holt sich täglich nur, was über der halben
    /// ersten Preisschwelle liegt, und legt Teilmengen zurück.
    /// </summary>
    public static int GetMarketShortage(TownSnapshot town, GoodId good, int required, int stored)
    {
        int missing = Math.Max(0, required - stored);
        int factor = GameDefinitions.Goods[(int)good].ScalingFactor;
        long target = town.RawPriceThresholds[(int)good * 4] / 2 + (long)missing * factor;
        return missing == 0 ? 0 : (int)Math.Max(0, Math.Ceiling((target - town.RawGoods[(int)good]) / (double)factor));
    }
}

public sealed record ElectionResult(string Name, bool IsPlayer, int Votes)
{
    public double Percent => Votes * 100.0 / ElectionForecast.TotalVotes;
}

/// <summary>Bürgermeisterwahl, wenn sie jetzt stattfände (Spielcode 0x00528CF0 und 0x00528E60).</summary>
public static class ElectionForecast
{
    public const int TotalVotes = 120;
    private const int Places = 4, VotesPerBribe = 3;
    private static readonly int[] CitizenScores = { 80, 70, 65, 59 };

    /// <param name="merchants">Kandidaten in der Reihenfolge des Spiels (höchste Händlernummer zuerst).</param>
    public static IReadOnlyList<ElectionResult> Predict(
        IReadOnlyList<ElectionMerchant> merchants, IReadOnlyList<string> councillors, IReadOnlyList<int?> bribedBy, uint time)
    {
        var scores = CitizenScores.ToList();
        List<ElectionMerchant?> candidates = Enumerable.Repeat<ElectionMerchant?>(null, Places).ToList();
        List<string> names = Enumerable.Range(0, Places).Select(place => councillors[Places - 1 - place]).ToList();
        foreach (ElectionMerchant merchant in merchants)
        {
            int place = Places;
            while (place > 0 && merchant.Reputation > scores[place - 1])
                place--;
            if (place == Places)
                continue;
            scores.Insert(place, merchant.Reputation);
            candidates.Insert(place, merchant);
            names.Insert(place, merchant.Name);
            scores.RemoveAt(Places);
            candidates.RemoveAt(Places);
            names.RemoveAt(Places);
        }

        // Ohne Händler würfelt das Spiel den Bürgern abhängig von der Uhrzeit Zuschläge zu.
        if (candidates.All(candidate => candidate is null))
        {
            for (int place = 0; place < Places; place++)
                scores[place] += scores[place] == 80 ? 31 : (int)((long)(time >> 8) * (place + 7) % 67) & 31;
        }

        int[] bribes = candidates.Select(candidate => bribedBy.Count(id => id is not null && id == candidate?.MerchantIndex)).ToArray();
        int openVotes = TotalVotes - VotesPerBribe * bribes.Sum(), sum = scores.Sum();
        return Enumerable.Range(0, Places)
            .Select(place => new ElectionResult(
                names[place], candidates[place]?.IsPlayer == true, bribes[place] * VotesPerBribe + openVotes * scores[place] / sum))
            .OrderByDescending(result => result.Votes)
            .ToList();
    }
}

/// <summary>
/// Beitrag des Spielers zur Stadtmauer (Spielcode 0x005235A6): Sobald das letzte offene Mauerteil begonnen wird, zahlt jeder Händler
/// mit Kontor für jedes eigene fertige Gebäude der Stadt einen festen Betrag. Ist ein Händler Bürgermeister, zahlt niemand.
/// </summary>
public static class WallContribution
{
    /// <summary>So lange nach dem Beginn des letzten Mauerteils ist der Beitrag beim Geldverleiher fällig.</summary>
    public const int DaysToPay = 20;

    // Hunderter Goldstücke je Gebäudeart 0x00 bis 0x38 (englische Fassung 0x00672B78, in allen Fassungen gleich)
    private static readonly byte[] Rates =
    {
        130, 30, 2, 40, 80, 50, 50, 80, 30, 30, 50, 30, 80, 30, 100, 80, 80, 50, 10,
        10, 30, 80, 80, 80, 80, 80, 80, 50, 50, 50, 100, 80, 80, 40, 80, 40, 40, 80,
        80, 50, 20, 70, 250, 150, 20, 50, 40, 100, 25, 40, 25, 40, 20, 20, 2, 4, 4
    };

    public static int GetAmount(IReadOnlyList<int> ownBuildings) =>
        100 * ownBuildings.Take(Rates.Length).Select((count, type) => count * Rates[type]).Sum();

    /// <summary>Mauerstufe, für die als Nächstes gezahlt wird: die im Bau oder die nächste mögliche; null, wenn keine mehr kommt.</summary>
    public static int? GetNextLevel(TownDetails details)
    {
        IEnumerable<int> unfinished = (details.WallRings ?? Array.Empty<WallRing>()).Where(ring => !ring.IsComplete).Select(ring => ring.Level);
        int level = unfinished.DefaultIfEmpty(details.WallLevel + 1).Max();
        return level <= 3 ? level : null;
    }
}

public enum CouncilPetition { ExtraTax, Wall, Militia, HeadTax }

/// <summary>Lage im Stadtrat vor einem Antrag des Spielers.</summary>
public sealed record CouncilSituation(
    int Citizens, bool IsBesieged, int PlayerRank, int OwnBribes, int OtherBribes,
    bool HasOpenWallParts, bool HasAllRoads, int StreetPercent, int ApprovedMilitia, int HeadTax, int RecentExtraTax);

/// <summary>Abstimmungen im Stadtrat (Spielcode 0x005E8040 und die Auswertung der Termin-Art 0x2E).</summary>
public static class CouncilForecast
{
    public const int DaysUntilVote = 14, Councillors = 4;
    private const int Members = 22;

    public static uint GetVoteTime(uint now, IEnumerable<uint> otherSessions)
    {
        uint vote = now + DaysUntilVote * GameTime.UnitsPerDay;
        foreach (uint session in otherSessions)
        {
            if (Math.Abs((long)session - vote) <= GameTime.UnitsPerDay)
                return session + 2 * GameTime.UnitsPerDay;
        }

        return vote;
    }

    /// <summary>Ja- und Neinstimmen; <paramref name="extraBribes"/> sind zusätzlich bestochene Ratsherren.</summary>
    public static (int Yes, int No) CountVotes(CouncilSituation council, CouncilPetition petition, int value, int extraBribes)
    {
        int seats = council.PlayerRank switch { < 4 => 0, 4 => 1, 5 => 2, _ => 3 };
        int neutral = Math.Max(4, Members - council.OwnBribes - council.OtherBribes - extraBribes - seats);
        int agreeing = petition switch
        {
            CouncilPetition.ExtraTax => neutral * Math.Clamp(
                90 - (value + council.RecentExtraTax - (int)(100 * Math.Sqrt(council.Citizens))) / 1500, 10, 90) / 100,
            CouncilPetition.Wall => council.HasOpenWallParts
                ? neutral / 16
                : !council.HasAllRoads ? neutral * 4 / 5 : neutral * (100 - council.StreetPercent) / 100,
            CouncilPetition.Militia => GetMilitiaVotes(council, value, neutral),
            _ => value < council.HeadTax
                ? 9 * neutral / 10
                : Math.Max(0, neutral * (50 + council.HeadTax - value) * (25 - value) / 1000)
        };
        int ownVotes = GetOwnVotes(council.PlayerRank);
        int yes = Math.Min(neutral, agreeing) + ownVotes + council.OwnBribes + extraBribes;
        return (yes, neutral - Math.Min(neutral, agreeing));
    }

    /// <summary>Stimmen des Spielers nach seinem Rang in der Stadt (Spielcode 0x0053B0D0); erst Ratsherren stimmen mit.</summary>
    public static int GetOwnVotes(int rank) => rank switch { < 4 => 0, 4 => 1, <= 6 => 2, _ => 3 };

    public static bool IsAccepted(CouncilSituation council, CouncilPetition petition, int value, int extraBribes)
    {
        (int yes, int no) = CountVotes(council, petition, value, extraBribes);
        return yes > no;
    }

    /// <summary>Wie viele Ratsherren zusätzlich bestochen werden müssten; null, wenn auch alle nicht reichen.</summary>
    public static int? GetRequiredBribes(CouncilSituation council, CouncilPetition petition, int value)
    {
        int available = Councillors - council.OwnBribes - council.OtherBribes;
        for (int bribes = 0; bribes <= available; bribes++)
        {
            if (IsAccepted(council, petition, value, bribes))
                return bribes;
        }

        return null;
    }

    /// <summary>Größter Wert, der noch angenommen würde (Schritte von <paramref name="step"/>); null, wenn keiner.</summary>
    public static int? GetHighestAccepted(
        CouncilSituation council, CouncilPetition petition, int extraBribes, int from, int to, int step)
    {
        int? highest = null;
        for (int value = from; value <= to; value += step)
        {
            if (IsAccepted(council, petition, value, extraBribes))
                highest = value;
        }

        return highest;
    }

    // Je Antrag wächst die genehmigte Größe um 10 Mann; mit jeder Vergrößerung sinkt die Zustimmung.

    /// <summary>Genehmigte Größe, bis zu der der Rat ohne Bestechung weiteren Vergrößerungen zustimmt.</summary>
    public static int GetReachableMilitia(CouncilSituation council)
    {
        int size = council.ApprovedMilitia;
        while (size < 1_000 && IsAccepted(council, CouncilPetition.Militia, size, 0))
            size += 10;
        return size;
    }

    private static int GetMilitiaVotes(CouncilSituation council, int approvedSize, int neutral)
    {
        // Während einer Belagerung zählen nur die Einwohner doppelt, nicht die ganze Summe (Spielcode 0x004E9D1E).
        int support = 512 - 203 * approvedSize + council.Citizens * (council.IsBesieged ? 2 : 1);
        return support < 100 ? neutral / 10 : support > 920 ? 9 * neutral / 10 : neutral * support / 1024;
    }
}

/// <summary>Handel mit dem Landesfürsten und sein Wohlwollen (Spielcode 0x005F3510, 0x00635660, 0x006349F0).</summary>
public static class PrinceCalculator
{
    private const int PeacefulDays = 28;

    /// <summary>Preis je Einheit beim Direktverkauf im laufenden Monat.</summary>
    public static int GetSalePrice(GoodId good, int townIndex, int month, int year)
    {
        int price = MarketPrice.GetBasePrice(good);
        return price + GetVariation(townIndex, month, year, 3 * price / 10);
    }

    /// <summary>Preis je Einheit, der für einen neuen Liefervertrag angeboten wird.</summary>
    public static int GetContractPrice(GoodId good, int townIndex, int month, int year)
    {
        int price = MarketPrice.GetBasePrice(good), margin = price / 10;
        return price + margin + GetVariation(townIndex, month, year, margin);
    }

    /// <summary>Ware, für die der Fürst jetzt einen Liefervertrag anbietet: nur, was er drei Monate in Folge wünschte.</summary>
    public static GoodId? GetContractGood(PrinceInfo prince, int townIndex, int month)
    {
        GoodId? offer = null;
        int matches = 0;
        for (int index = 0; index < prince.Goods.Count; index++)
        {
            if (prince.DemandMonths[index] == 3 && (townIndex + month - 1) % ++matches == 0)
                offer = prince.Goods[index];
        }

        return offer;
    }

    /// <summary>Kleinste und größte Menge je Lieferung; die Pfeile im Spiel ändern sie um die kleinste (Spielcode 0x005F25A0, 0x005F2868).</summary>
    public static (int Smallest, int Largest) GetContractAmounts(GoodId good) =>
        GameDefinitions.Goods[(int)good].Unit == L.T("Last") ? (10, 100) : (50, 500);

    public static int GetDailyLoss(int citizens, int difficulty)
    {
        int loss = citizens > 800 ? (0x1019 - 0x190000 / citizens) / 50 : 41;
        return difficulty switch { 0 => (7 * loss + 5) / 10, 2 => (3 * loss + 1) / 2, _ => loss };
    }

    /// <summary>
    /// Kleinstes Angebot, mit dem sich eine belagerte Stadt am Stadttor freikaufen lässt (Spielcode 0x005F33A9).
    /// Bezahlt wird aus der Stadtkasse. Ab der Hälfte ist nach einer Ablehnung noch ein zweites Angebot möglich.
    /// </summary>
    public static int GetRansom(int citizens, int townIndex, int marchSteps)
    {
        int counted = Math.Min(citizens, 10_000);
        return counted <= 0 ? 0 : 10 * counted + marchSteps * (townIndex + 1) % (5 * counted);
    }

    public static int GetPercent(int favor) => Math.Min(100, favor * 100 / PrinceInfo.HighestFavor);

    public static string GetLevelName(int favor) => (favor >> 12) switch
    {
        <= 0 => L.T("sehr niedrig"), 1 => L.T("niedrig"), 2 => L.T("mittel"), 3 => L.T("hoch"), _ => L.T("sehr hoch")
    };

    /// <summary>Beginn der Belagerung, wenn nichts unternommen wird.</summary>
    public static uint GetEarliestSiege(PrinceInfo prince, int townIndex, int citizens, int difficulty, uint now)
    {
        int loss = Math.Max(1, GetDailyLoss(citizens, difficulty));
        // Die Abrechnung, die den Rest aufbraucht, löst die Belagerung schon aus; die nächste zählt also mit.
        int settlements = Math.Max(1, (prince.Favor + loss - 1) / loss);
        uint empty = GetNextSettlement(townIndex, now) + (uint)(settlements - 1) * GameTime.UnitsPerDay;
        uint peaceful = prince.LastSiegeRaw + PeacefulDays * GameTime.UnitsPerDay;
        return empty >= peaceful ? empty : GetNextSettlement(townIndex, peaceful - 1);
    }

    /// <summary>Das Spiel rechnet jede Stadt täglich zu ihrer eigenen Zeit ab: Einheit 8 × Listenplatz + 7 von 256 (Spielcode 0x00530FCC).</summary>
    private static uint GetNextSettlement(int townIndex, uint now)
    {
        uint today = now / GameTime.UnitsPerDay * GameTime.UnitsPerDay + (uint)(8 * townIndex + 7);
        return today > now ? today : today + GameTime.UnitsPerDay;
    }

    /// <summary>Geldgeschenk, das das Wohlwollen ungefähr um diese Punkte hebt (gerundet auf 1.000).</summary>
    public static int GetGiftFor(int points) => (int)(Math.Ceiling(Math.Max(0, points) / 0.0819 / 1000) * 1000);

    // Das Spiel zählt den Monat ab 0.
    private static int GetVariation(int townIndex, int month, int year, int range) =>
        range <= 0 ? 0 : (month - 1 + townIndex) * year % range;
}

/// <summary>Angebote des Kreditbüros (Spielcode der Dialoge „Kredit aufnehmen“ und „Kredit vergeben“).</summary>
public static class LoanOfferCalculator
{
    public const int HighestRepayment = 65_000, SmallestLimit = 2_000;

    /// <summary>Zinsstufen von „sehr niedrig“ bis „sehr hoch“ bei vergebenen Krediten.</summary>
    public static readonly (string Name, int Factor)[] InterestLevels =
        { (L.T("sehr niedrig"), 8), (L.T("niedrig"), 9), (L.T("normal"), 10), (L.T("hoch"), 11), (L.T("sehr hoch"), 12) };

    public static int GetBorrowAmount(LoanOffer offer, PlayerCredit credit)
    {
        int amount = offer.BaseAmount + Math.Min(2_000, credit.CompanyValue / 500);
        return Math.Max(0, Math.Min(amount - amount % 50, credit.FreeLimit));
    }

    /// <summary>Wochenzins in Promille für einen aufgenommenen Kredit.</summary>
    public static int GetBorrowInterest(int weeks, int amount, double reputation) =>
        (int)(3000 / Math.Sqrt((double)weeks * Math.Max(1, amount)) + 15 - Math.Clamp(reputation, 0, 30) / 3);

    /// <summary>Wochenzins in Promille für einen vergebenen Kredit.</summary>
    public static int GetLendInterest(int weeks, int amount, int factor) =>
        (int)(factor * (300 * Math.Sqrt(1.0 / ((double)weeks * Math.Max(1, amount))) + 1.2));

    /// <summary>Folgen jeder Zinsstufe für ein Kreditgesuch, von „sehr niedrig“ an.</summary>
    public static IReadOnlyList<LendLevel> GetLendLevels(LoanOffer offer) => InterestLevels.Select(level =>
    {
        int interest = GetLendInterest(offer.Weeks, offer.BaseAmount, level.Factor);
        int repayment = GetRepayment(offer.BaseAmount, offer.Weeks, interest);
        return new LendLevel(level.Name, interest / 10.0, repayment,
            offer.Rank < LoanCalculator.SafeRepayments.Length ? LoanCalculator.GetDefaultRisk(offer.Rank, repayment) : null);
    }).ToList();

    public static int GetRepayment(int amount, int weeks, int interest) =>
        (int)Math.Min(HighestRepayment, amount * Math.Pow(1 + interest / 1000.0, weeks));
}

/// <summary>Eine Zinsstufe eines Kreditgesuchs.</summary>
/// <param name="Risk">Ausfallrisiko in Prozent; null, wenn der Rang unbekannt ist.</param>
public sealed record LendLevel(string Name, double InterestPercent, int Repayment, double? Risk)
{
    public string Text => $"{InterestPercent.ToString("0.0", CultureInfo.CurrentCulture)}% · {Repayment.ToString("N0", CultureInfo.CurrentCulture)}\n"
        + (Risk is double risk ? L.F($"Ausfall {risk.ToString("0.#", CultureInfo.CurrentCulture)}%") : "—");

    /// <summary>Rot, wenn der Kredit sicher ausfällt.</summary>
    public CellMark Mark => Risk >= 100 ? CellMark.Bad : CellMark.None;
}

/// <summary>Handel mit Anteilen an Handelsfirmen (Spielcode 0x004D9586, 0x004D9868, 0x0051B841).</summary>
public static class ShareCalculator
{
    private const uint SalePauseRaw = 0x700;

    public static int GetBuyPrice(int percent, int companyValue) => 6 * percent * (companyValue / 500 + 1);
    public static int GetSellPrice(int percent, int companyValue) => percent * (companyValue / 100 + 1);

    /// <summary>Erlös für Anteile der eigenen Firma; das Spiel rundet den Wert von 1 % ab und rechnet hier nichts hinzu.</summary>
    public static int GetOwnCompanyPrice(int percent, int companyValue) => percent * (companyValue / 100);

    /// <summary>Anteil der eigenen Firma, der jetzt verkauft werden kann; mehr als 55 % müssen beim Inhaber bleiben.</summary>
    public static int GetOwnCompanyOffer(int ownPercent, uint lastSaleRaw, uint now)
    {
        if (ownPercent <= 55 || lastSaleRaw + SalePauseRaw >= now)
            return 0;
        int random = BitConverter.SingleToInt32Bits((now >> 10) / 1987f) & 15;
        return Math.Min(Math.Min(25, 5 * (random / 3)), ownPercent - 55);
    }
}

/// <summary>Wöchentliche Produktion und wöchentlicher Verbrauch einer Ware in einer Stadt, getrennt nach Verursachern.</summary>
public sealed record GoodFlow(
    double TownProduction, double OwnProduction, double RivalProduction,
    double Citizens, double TownConsumption, double OwnConsumption, double RivalConsumption, double Import = 0)
{
    /// <summary>Alles, was in der Stadt neu auf den Markt oder ins Kontor kommt: Betriebe und tägliche Warenimporte.</summary>
    public double Production => TownProduction + OwnProduction + RivalProduction + Import;
    public double BusinessConsumption => TownConsumption + OwnConsumption + RivalConsumption;
    public double Consumption => Citizens + BusinessConsumption;
    public double Balance => Production - Consumption;

    /// <param name="withFullImports">
    /// Importe mit ihrer Höchstmenge statt der heutigen: Kauft der Verwalter laufend, bremst der volle Markt sie nicht mehr.
    /// </param>
    public static GoodFlow Create(TownSnapshot town, TownDetails? details, GoodId good, bool withFullImports = false)
    {
        MerchantGoodFlows flows = details?.Flows ?? MerchantGoodFlows.Empty;
        double Weekly(int[] raw) => raw[(int)good] * 7.0 / GameDefinitions.Goods[(int)good].ScalingFactor;
        return new GoodFlow(
            town.GetWeeklyProduction(good), Weekly(flows.OwnProduction), Weekly(flows.RivalProduction),
            town.GetWeeklyCitizenConsumption(good), town.GetWeeklyBusinessConsumption(good),
            Weekly(flows.OwnConsumption), Weekly(flows.RivalConsumption),
            (details?.Imports.Where(import => import.Good == good)
                .Sum(import => (long)(withFullImports ? Math.Max(import.RawPerDay, import.HighestRawPerDay) : import.RawPerDay)) ?? 0)
                * 7.0 / GameDefinitions.Goods[(int)good].ScalingFactor);
    }
}

/// <summary>Wochenbilanz einer Ware über mehrere Städte.</summary>
public sealed record GoodBalance(
    GoodId Good, double Stock, double Production, double CitizenConsumption, double BusinessConsumption, double WallBuilding,
    double WinterChange)
{
    public double Consumption => CitizenConsumption + BusinessConsumption + WallBuilding;
    public double Balance => Production - Consumption;

    /// <summary>Bilanz in der jeweils anderen Jahreszeit (Winter: Dezember bis Februar).</summary>
    public double OtherSeasonBalance => Balance + WinterChange;
    public double GetYearBalance(bool isWinter) =>
        isWinter ? 0.25 * Balance + 0.75 * OtherSeasonBalance : 0.75 * Balance + 0.25 * OtherSeasonBalance;

    /// <summary>Wochen, die der Vorrat bei negativer Bilanz reicht; null ohne Verlust.</summary>
    public double? WeeksLeft => Balance < -0.05 ? Stock / -Balance : null;

    public string GetRating(bool isWinter)
    {
        double tolerance = Math.Max(0.5, 0.03 * Consumption), year = GetYearBalance(isWinter);
        double winter = isWinter ? Balance : OtherSeasonBalance;
        if (Consumption < 0.05 && Production < 0.05)
            return L.T("kein Bedarf");
        if (year < -tolerance)
            return Production < 0.05 ? L.T("Mangel (nur Importe)") : L.T("Mangel");
        if (winter < -tolerance)
            return L.T("im Winter Mangel");
        return year > tolerance ? L.T("Überschuss") : L.T("ausgeglichen");
    }
}

/// <summary>Zählt Verbrauch und Produktion von Städten zusammen und schätzt die andere Jahreszeit.</summary>
public static class BalanceCalculator
{
    /// <summary>In einer Woche schafft eine Stadt höchstens 12 Mauerteile zu je 10 Last Ziegeln, 1 Last Holz und 1 Fass Eisenwaren.</summary>
    public const int WallPartsPerWeek = 12;
    private const double WinterCitizenFactor = 1.2;

    /// <summary>Verbrauch der Bürger im Jahresmittel; im Winter brauchen sie 20 % mehr Holz und Felle.</summary>
    public static double GetYearCitizens(GoodId good, double citizens, bool isWinter)
    {
        double factor = GetWinterCitizenFactor(good);
        return (isWinter ? citizens / factor : citizens) * (0.75 + 0.25 * factor);
    }

    private static double GetWinterCitizenFactor(GoodId good) => good is GoodId.Timber or GoodId.Skins ? WinterCitizenFactor : 1;

    /// <summary>Wochenbedarf einer Ware für den laufenden Mauerbau einer Stadt.</summary>
    public static double GetWallDemand(TownDetails? details, GoodId good) =>
        Math.Min(WallPartsPerWeek, details?.WallRings?.Sum(ring => ring.Open + ring.Building) ?? 0)
        * good switch { GoodId.Bricks => 10, GoodId.Timber or GoodId.IronGoods => 1, _ => 0 };

    public static bool IsWinter(int month) => month is 12 or 1 or 2;

    public static IReadOnlyList<GoodBalance> Calculate(
        IEnumerable<(TownSnapshot Town, TownDetails? Details)> towns, int month, IReadOnlyDictionary<BusinessId, double> winterFactors,
        bool withFullImports = false)
    {
        List<(TownSnapshot Town, TownDetails? Details)> list = towns.ToList();
        bool isWinter = IsWinter(month);
        return GameDefinitions.Goods.Take(20).Select(good =>
        {
            int index = (int)good.Id;
            double stock = 0, production = 0, imports = 0, citizens = 0, businesses = 0;
            foreach ((TownSnapshot town, TownDetails? details) in list)
            {
                GoodFlow flow = GoodFlow.Create(town, details, good.Id, withFullImports);
                stock += town.GetGoodQuantity(good.Id) + (details?.Flows?.OwnStock[index] ?? 0) / (double)good.ScalingFactor;
                citizens += flow.Citizens;
                production += flow.Production;
                imports += flow.Import;
                businesses += flow.BusinessConsumption;
            }

            double wall = list.Sum(entry => GetWallDemand(entry.Details, good.Id));
            double productionFactor = GetProducer(good.Id) is BusinessId producer && winterFactors.TryGetValue(producer, out double factor) ? factor : 1;
            double consumptionFactor = GetWinterCitizenFactor(good.Id);
            // Importe hängen nicht von der Jahreszeit ab.
            double farmed = production - imports;
            double change = isWinter
                ? farmed / productionFactor - farmed - (citizens / consumptionFactor - citizens)
                : farmed * productionFactor - farmed - (citizens * consumptionFactor - citizens);
            return new GoodBalance(good.Id, stock, production, citizens, businesses, wall, change);
        }).ToList();
    }

    // Nur Betriebe, deren Ertrag im Winter sinkt.
    private static BusinessId? GetProducer(GoodId good) => good switch
    {
        GoodId.Grain => BusinessId.GrainFarm,
        GoodId.Honey => BusinessId.Apiary,
        GoodId.Hemp => BusinessId.HempFarm,
        GoodId.Wine => BusinessId.Vineyard,
        _ => null
    };
}
