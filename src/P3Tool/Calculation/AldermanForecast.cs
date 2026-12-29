using Diagnostic;

namespace P3Tool.Calculation;

public enum AldermanObstacle { None, NoCouncil, TooFewTasks, LowReputation }

/// <param name="Votes">Stimmen ohne die des Spielers.</param>
public sealed record AldermanCandidate(string Name, string Town, bool IsPlayer, int Votes);

/// <param name="OwnVotes">Stimmen, die der Spieler mit seinen bestochenen Ratsherren vergibt; 0, wenn er nicht abstimmen darf.</param>
/// <param name="Obstacle">Warum der Spieler nicht antritt.</param>
/// <param name="RequiredScore">Ansehen, das der Spieler mindestens braucht; als Amtsinhaber genügt Gleichstand.</param>
public sealed record AldermanOutcome(
    IReadOnlyList<AldermanCandidate> Candidates, int OwnVotes, AldermanObstacle Obstacle, int PlayerTasks, int PlayerScore, int RequiredScore);

/// <summary>Eldermannwahl, wenn sie jetzt stattfände (Spielcode 0x00529700, 0x004DBBD0 und 0x0053AA10).</summary>
public static class AldermanForecast
{
    public const int TotalVotes = 38;
    private const int Places = 4, CitizenScore = 200;

    /// <summary>Platz auf der Bewerberliste; ohne Händler tritt der Ratsherr der Stadt an.</summary>
    private sealed record Entry(AldermanTownCandidate? Town, AldermanMerchant? Merchant, int Score, int Citizens);

    public static AldermanOutcome Predict(AldermanElection election)
    {
        List<Entry> entries = GetCandidates(election);
        int[] weights = GetWeights(entries);
        int sum = Math.Max(1, weights.Sum());
        int reserved = election.BribedCouncillors + election.HumanVoteRanks.Sum(GetOwnVotes);
        int open = Math.Max(0, TotalVotes - reserved);

        // Bestochene Ratsherren stimmen mit ihrem Händler; sind mehr Stimmen vergeben als vorhanden, schrumpft ihr Anteil.
        int pool = Math.Max(0, reserved < TotalVotes ? election.BribedCouncillors : election.BribedCouncillors - reserved + TotalVotes);
        int ownVotes = election.PlayerRank is int rank && GetOwnVotes(rank) is > 0 and int votes
            ? votes + pool * election.OwnBribedCouncillors / Math.Max(1, election.BribedCouncillors) : 0;

        // OrderByDescending lässt bei Gleichstand den vorderen Platz stehen, so wie das Spiel.
        List<AldermanCandidate> candidates = entries
            .Select((entry, place) => new AldermanCandidate(
                entry.Merchant?.Name ?? entry.Town!.Candidate, entry.Merchant?.Town ?? entry.Town!.Town,
                entry.Merchant?.IsPlayer == true, open * weights[place] / sum))
            .OrderByDescending(candidate => candidate.Votes)
            .ToList();

        AldermanMerchant? player = election.Merchants.FirstOrDefault(merchant => merchant.IsPlayer);
        AldermanObstacle obstacle = player is null || candidates.Any(candidate => candidate.IsPlayer) ? AldermanObstacle.None
            : !player.HasCouncilTown ? AldermanObstacle.NoCouncil
            : player.Tasks < MerchantStanding.AldermanTasksForCandidacy ? AldermanObstacle.TooFewTasks
            : AldermanObstacle.LowReputation;
        return new AldermanOutcome(
            candidates, ownVotes, obstacle, player?.Tasks ?? 0, player?.Score ?? 0, 
            entries.Count < Places ? 0 : entries[^1].Score + (player?.Index == election.Alderman ? 0 : 1));
    }

    /// <summary>Stimmen je Rang in der Heimatstadt; anders als im Stadtrat hat ein Patrizier hier nur eine.</summary>
    public static int GetOwnVotes(int rank) => rank switch { < 4 => 0, < 6 => 1, 6 => 2, _ => 3 };

    private static List<Entry> GetCandidates(AldermanElection election)
    {
        var entries = new List<Entry>();
        AldermanMerchant? alderman = election.Merchants.FirstOrDefault(merchant => merchant.Index == election.Alderman);
        AldermanTownCandidate? home = election.Towns.FirstOrDefault(town => town.Index == election.AldermanTown);
        if (alderman is not null || home is not null)
            entries.Add(new Entry(home, alderman, alderman?.Score ?? CitizenScore, int.MaxValue));

        foreach (AldermanTownCandidate town in election.Towns)
        {
            if (town.HasCouncil && !town.HasMerchantMayor && town.Index != election.AldermanTown)
                Insert(new Entry(town, null, CitizenScore, town.Citizens));
        }
        foreach (AldermanMerchant merchant in election.Merchants)
        {
            if (merchant.Index != election.Alderman && merchant.HasCouncilTown && merchant.Tasks >= MerchantStanding.AldermanTasksForCandidacy)
                Insert(new Entry(null, merchant, merchant.Score, 0));
        }
        return entries;

        void Insert(Entry entry)
        {
            int place = entries.Count;
            while (place > 0 && (entry.Score > entries[place - 1].Score
                || (entry.Merchant is null && entry.Score == entries[place - 1].Score && entry.Citizens > entries[place - 1].Citizens)))
                place--;
            entries.Insert(place, entry);
            if (entries.Count > Places)
                entries.RemoveAt(Places);
        }
    }

    private static int[] GetWeights(List<Entry> entries)
    {
        List<int> sizes = entries.Where(entry => entry.Merchant is null && !entry.Town!.HasMerchantMayor).Select(entry => entry.Town!.Citizens).ToList();
        int largest = Math.Max(64, sizes.DefaultIfEmpty(0).Max()), smallest = sizes.DefaultIfEmpty(0x0FFFFFFF).Min();
        int offset = smallest + 1 >= largest ? largest / 2 - 1 : smallest < 32 ? 16 : smallest / 2;
        return entries.Select(entry => entry.Merchant is AldermanMerchant merchant ? merchant.Score
            : entry.Town!.HasMerchantMayor ? CitizenScore / 4
            : (int)((long)(entry.Town.Citizens - offset) * CitizenScore / (largest - offset))).ToArray();
    }
}
