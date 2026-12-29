using Diagnostic;

namespace P3Tool.Calculation;

/// <summary>Reihenfolge der Neubauten: immer zuerst die Ware mit dem größten Mangel, Rohstoffe vor den Betrieben, die sie brauchen.</summary>
public sealed partial class SupplyPlanner
{
    // Betriebe einer Art entstehen in Blöcken: mindestens fünf, später höchstens ein Fünfundzwanzigstel des bisher Gebauten.
    private const int BuiltPerStep = 25, BuildingsInRow = 5, LongestSupplyChain = 4;

    /// <param name="demand">Heutiger Bedarf je Gebiet und Ware; wächst mit den Familien der neuen Arbeiter.</param>
    private List<BuildStep> CreateOrder(double[,] demand, double[,] supply)
    {
        var steps = new List<BuildStep>();
        Dictionary<BusinessId, int>[] open = _candidates.Select(town => new Dictionary<BusinessId, int>(town.New)).ToArray();
        int[] jobs = _candidates.Select(town => town.Jobs).ToArray();
        int total = _candidates.Sum(town => town.New.Values.Sum()), built = 0;
        Dictionary<BusinessId, int> planned = _candidates.SelectMany(town => town.New).GroupBy(entry => entry.Key)
            .ToDictionary(group => group.Key, group => group.Sum(entry => entry.Value));
        // Der Block, an dem gerade gebaut wird, und die Ware, deren Mangel ihn begründet.
        (BusinessId Business, int Left, int? Good) block = default;

        while (built < total)
        {
            if (block.Left == 0)
                block = StartBlock();
            (BusinessId business, int wanted, int? reason, BusinessId? customer, int customers) = FindInput(block.Business, block.Left, block.Good);
            // Rohstoffe zählen gegen den Bedarf samt der Betriebe, für die sie gleich gebraucht werden.
            double extra = reason is int raw && customer is BusinessId user ? customers * GetTypicalInput(user, raw) : 0;
            int place = Enumerable.Range(0, _candidates.Count).Where(index => open[index].GetValueOrDefault(business) > 0)
                .OrderBy(index => reason is int good && _candidates[index].Producers[good] is null)
                .ThenBy(index => reason is int good && demand[_candidates[index].Region, good] <= supply[_candidates[index].Region, good])
                .ThenBy(index => !IsRowUnfinished(index, business)).ThenBy(index => jobs[index]).First();
            Candidate town = _candidates[place];
            int left = open[place][business], count = Math.Min(wanted, left);
            double before = reason is int reasonGood ? GetHanseCoverage(reasonGood, extra) : 0;
            int already = town.New[business] - left;
            double capacity = GetCapacity(town, business, already + count) - GetCapacity(town, business, already);
            for (int good = 0; good < GoodCount; good++)
            {
                supply[town.Region, good] += capacity * GetOutput(town, business, (GoodId)good);
                demand[town.Region, good] += capacity * GetInput(town, business, (GoodId)good)
                    + count * GetWorkers(business) * CitizensPerWorker * GetNewCitizenRate(town, (GoodId)good) / 1000;
            }

            open[place][business] = left - count;
            jobs[place] += count * GetWorkers(business);
            built += count;
            if (customer is null)
                block.Left -= count;
            var step = new BuildStep(
                _regions[town.Region].Name, town.Data.Town, business, count, (int)Math.Round(town.GetOwnCount(business)) + already + count, built,
                count * GetWorkers(business), (GoodId?)reason, before, reason is int afterGood ? GetHanseCoverage(afterGood, extra) : 0)
                { Customer = customer, Customers = customers };
            if (steps.Count > 0 && steps[^1] is BuildStep last && last.Town == step.Town && last.Business == business && last.Good == step.Good && last.Customer == customer)
                steps[^1] = step with { Count = last.Count + count, Workers = last.Workers + step.Workers, CoverageBefore = last.CoverageBefore };
            else
                steps.Add(step);
        }

        return steps;

        bool IsRowUnfinished(int index, BusinessId business) => steps.Count > 0 && steps[^1] is BuildStep last
            && last.Business == business && last.Town == _candidates[index].Data.Town && last.Count < BuildingsInRow;
        bool IsOpen(BusinessId business) => open.Any(town => town.GetValueOrDefault(business) > 0);
        int CountOpen(BusinessId business) => open.Sum(town => town.GetValueOrDefault(business));
        double Sum(double[,] table, int good) => Enumerable.Range(0, _regions.Count).Sum(region => table[region, good]);
        double GetHanseCoverage(int good, double extra) =>
            Sum(demand, good) + extra < 0.05 ? 100 : 100 * Sum(supply, good) / (Sum(demand, good) + extra);
        Candidate GetNextTown(BusinessId business) => _candidates[Array.FindIndex(open, entry => entry.GetValueOrDefault(business) > 0)];
        double GetTypicalInput(BusinessId business, int good) => GetInput(GetNextTown(business), business, (GoodId)good);

        (BusinessId, int, int?) StartBlock()
        {
            int size = Math.Max(BuildingsInRow, built / BuiltPerStep);
            if (FindWorst() is not int good)
            {
                BusinessId spare = planned.Keys.Where(IsOpen).MaxBy(entry => (double)CountOpen(entry) / planned[entry]);
                return (spare, Math.Min(size, CountOpen(spare)), null);
            }

            BusinessId business = BusinessGoods.GetProducer((GoodId)good)!.Value;
            return (business, Math.Min(CountMissing(business, good, 0, size), CountOpen(business)), good);
        }

        // So viele Betriebe schließen die Lücke, höchstens aber einen Block.
        int CountMissing(BusinessId business, int good, double extra, int highest)
        {
            double single = _candidates.Where((_, index) => open[index].GetValueOrDefault(business) > 0).Max(town => GetOutput(town, business, (GoodId)good));
            return single <= 0 ? 1 : Math.Clamp((int)Math.Ceiling((Sum(demand, good) + extra - Sum(supply, good)) / single), 1, highest);
        }

        int? FindWorst() => Enumerable.Range(0, GoodCount)
            .Where(good => BusinessGoods.GetProducer((GoodId)good) is BusinessId producer && IsOpen(producer))
            .Select(good => (Good: good, Missing: (Sum(demand, good) - Sum(supply, good)) / Math.Max(1, Sum(demand, good))))
            .Where(entry => entry.Missing > 0.001).OrderByDescending(entry => entry.Missing).Select(entry => (int?)entry.Good).FirstOrDefault();

        // Reicht ein Rohstoff nicht für den ganzen Block, kommt zuerst dessen Betrieb an die Reihe.
        (BusinessId Business, int Count, int? Reason, BusinessId? Customer, int Customers) FindInput(BusinessId business, int count, int? reason)
        {
            (BusinessId Business, int Count, int? Reason, BusinessId? Customer, int Customers) current = (business, count, reason, null, 0);
            for (int depth = 0; depth < LongestSupplyChain; depth++)
            {
                (BusinessId Business, int Count, int? Reason, BusinessId? Customer, int Customers)? next = null;
                for (int good = 0; good < GoodCount && next is null; good++)
                {
                    double extra = current.Count * GetTypicalInput(current.Business, good);
                    if (extra > 0 && Sum(supply, good) < Sum(demand, good) + extra - 0.001 && BusinessGoods.GetProducer((GoodId)good) is BusinessId producer
                        && producer != current.Business && producer != business && IsOpen(producer))
                    {
                        next = (producer, CountMissing(producer, good, extra, CountOpen(producer)), good, current.Business, current.Count);
                    }
                }

                if (next is null)
                    break;
                current = next.Value;
            }

            return current;
        }
    }

    /// <summary>Verbrauch von 1000 zuziehenden Einwohnern je Woche. Ohne vorgegebene Stadtgröße bleibt der Zuzug außen vor.</summary>
    private double GetNewCitizenRate(Candidate town, GoodId good) => _goal switch
    {
        ExpansionGoal.MostCitizens => GetCitizenRate(good, 2),
        ExpansionGoal.FullTowns when town.WorkingCitizens > 0 =>
            (town.Data.Town.CitizensRich * GetCitizenRate(good, 0) + town.Data.Town.CitizensWealthy * GetCitizenRate(good, 1)
                + town.Data.Town.CitizensPoor * GetCitizenRate(good, 2)) / town.WorkingCitizens,
        _ => 0
    };
}
