using System.Globalization;
using System.Windows.Media;
using Diagnostic;
using P3Tool.Calculation;
using P3Tool.Services;

namespace P3Tool.ViewModels;

/// <summary>Heirat: eigener Ehepartner oder laufende Vermittlung, dazu alle Porträts nach ihrem Ansehensbonus.</summary>
public sealed partial class MainViewModel
{
    private bool _isMarriagePage;
    private string _marriageTitle = L.T("Heirat");
    private string _marriageAdvice = L.T("Noch keine Spieldaten geladen.");
    private ImageSource? _marriagePortrait;
    private IReadOnlyList<InfoRow> _marriageRows = Array.Empty<InfoRow>();
    private IReadOnlyList<MarriageLevelRow> _marriageLevels = Array.Empty<MarriageLevelRow>();

    public bool IsMarriagePage { get => _isMarriagePage; private set => SetField(ref _isMarriagePage, value); }
    public string MarriageTitle { get => _marriageTitle; private set => SetField(ref _marriageTitle, value); }
    public string MarriageAdvice { get => _marriageAdvice; private set => SetField(ref _marriageAdvice, value); }
    public ImageSource? MarriagePortrait
    {
        get => _marriagePortrait;
        private set
        {
            if (SetField(ref _marriagePortrait, value))
                OnPropertyChanged(nameof(HasMarriagePortrait));
        }
    }
    public bool HasMarriagePortrait => MarriagePortrait is not null;
    public IReadOnlyList<InfoRow> MarriageRows { get => _marriageRows; private set => SetField(ref _marriageRows, value); }
    public IReadOnlyList<MarriageLevelRow> MarriageLevels { get => _marriageLevels; private set => SetField(ref _marriageLevels, value); }

    private static string GetPopularity(int bonus) => bonus switch
    {
        <= 0 => L.T("unbekannt"), 1 => L.T("bekannt"), 2 => L.T("beliebt"), _ => L.T("äußerst beliebt")
    };

    private static string GetMarriageAdvice(int bonus) => bonus switch
    {
        >= 2 => L.T("Beste Stufe: Zusagen lohnt sich."),
        1 => L.T("Mittlere Stufe: ein kleiner Gewinn an Ansehen. Absagen lohnt nur, wenn du auf eine bessere Partie warten willst."),
        _ => L.T("Bringt kein Ansehen, nur die Mitgift. Wer Ansehen möchte, sagt ab und wartet auf das nächste Angebot.")
    };

    private void UpdateMarriage(GameSnapshot snapshot)
    {
        LoadGameImages();
        MerchantInfo? player = snapshot.Merchants?.FirstOrDefault(merchant => merchant.IsPlayer);
        if (_world is not WorldInfo world || world.Marriage is not MarriageInfo marriage || player is null)
        {
            MarriageTitle = L.T("Heirat");
            MarriageAdvice = L.T("Die Angaben zur Heirat sind nicht lesbar.");
            MarriagePortrait = null;
            MarriageRows = Array.Empty<InfoRow>();
            MarriageLevels = Array.Empty<MarriageLevelRow>();
            return;
        }

        bool isMarried = player.SpouseBirthTimeRaw is not null;
        MarriageProposal? proposal = isMarried ? null : marriage.Proposal;
        int? portrait = isMarried ? marriage.Portrait : proposal?.Portrait;
        int? bonus = isMarried ? marriage.Bonus : proposal?.Portrait is null ? null : proposal.Bonus;
        string home = player.Hometown;
        CultureInfo culture = CultureInfo.CurrentCulture;

        MarriagePortrait = portrait is int face ? GameImages?.Portraits.ElementAtOrDefault(face) : null;
        MarriageTitle = isMarried ? (marriage.SeeksWoman ? L.T("Deine Frau") : L.T("Dein Mann"))
            : proposal is null ? L.T("Unverheiratet") : proposal.Stage == MarriageStage.Engaged ? L.T("Verlobt") : L.T("Heiratsangebot");

        var rows = new List<InfoRow>();
        if (isMarried)
        {
            rows.Add(new InfoRow(L.T("Name"), player.SpouseName ?? L.T("Name nicht lesbar")));
            rows.Add(new InfoRow(L.T("Geboren am"), GameTime.FormatBirth(player.SpouseBirthTimeRaw!.Value, world.CurrentTimeRaw)));
            rows.Add(new InfoRow(L.T("Aus"), player.SpouseHometown));
            rows.Add(new InfoRow(L.T("Hochzeit am"), player.WeddingTimeRaw is uint wedding ? GameTime.FormatDate(wedding) : L.T("nicht lesbar")));
            rows.Add(new InfoRow(L.T("Kinder"), player.ChildrenCount.ToString(culture)));
        }
        else if (proposal is not null)
        {
            if (proposal.Name is not null)
                rows.Add(new InfoRow(L.T("Name"), proposal.Name));
            if (proposal.Town is not null)
                rows.Add(new InfoRow(L.T("Aus"), proposal.Town));
            if (proposal.Cost > 0)
                rows.Add(new InfoRow(L.T("Vermittlungskosten"), L.F($"{proposal.Cost.ToString("N0", culture)} Goldstücke")));
            rows.Add(new InfoRow(proposal.Stage switch
            {
                MarriageStage.BrideOnTheWay => L.T("Brief mit Porträt kommt am"),
                MarriageStage.Engaged => L.T("Hochzeit am"),
                _ => L.T("Antworten bis")
            }, $"{GameTime.FormatDate(proposal.TimeRaw)} ({FormatDaysUntil(proposal.TimeRaw)})", proposal.Stage != MarriageStage.BrideOnTheWay));
        }
        else
        {
            MerchantStanding? standing = world.PlayerStanding;
            int? score = standing is null ? null : MarriageRules.GetScore(standing.CompanyValue, marriage.TotalReputation, standing.BattleFame);
            rows.Add(new InfoRow(L.T("Vermittler prüft wieder am"), FormatFutureDate(marriage.NextCheckTimeRaw)));
            rows.Add(new InfoRow(L.T("Chance auf ein Angebot"), $"{(MarriageRules.GetLetterChance(score) * 100).ToString("0", culture)}%"));
        }

        if (bonus is int value)
        {
            rows.Add(new InfoRow(L.T("Bei den Bürgern"), GetPopularity(value)));
            rows.Add(new InfoRow(L.F($"Ansehen in {home}"), value > 0 ? $"+{value}" : L.T("kein Gewinn")));
        }
        if (!isMarried)
        {
            rows.Add(new InfoRow(L.T("Mitgift"), string.Join(L.T(" und "), MarriageRules.GetDowryShips(marriage.DowryPoints, bonus ?? 1)
                .Select(type => ShipbuildingCalculator.TypeNames[type])) + L.T(", mit Waren beladen")));
        }

        MarriageRows = rows;
        MarriageAdvice = isMarried
            ? marriage.Bonus > 0
                ? L.F($"Der Bonus zählt nur in {home}. Er bleibt, solange ihr verheiratet seid, und verblasst nicht.")
                : L.T("Diese Ehe bringt kein Ansehen.")
            : proposal?.Stage switch
            {
                null => L.T("Suchen kannst du selbst nicht: Der Heiratsvermittler meldet sich per Brief."),
                MarriageStage.BrokerLetter => L.T("Wer es ist, lost das Spiel erst aus, wenn du annimmst. Jede Stufe ist gleich wahrscheinlich."),
                MarriageStage.Engaged => L.F($"Zur Hochzeit gehört ein Fest in {home}: Lege rechtzeitig die Waren in dein Kontor (siehe Rechner „Fest ausrichten“)."),
                _ => GetMarriageAdvice(bonus ?? 0)
            };
        MarriageLevels = Enumerable.Range(0, MarriageCandidates.Levels).Reverse()
            .Select(level => CreateMarriageLevel(level, marriage.SeeksWoman, portrait)).ToList();
    }

    private MarriageLevelRow CreateMarriageLevel(int bonus, bool isWoman, int? chosen)
    {
        IReadOnlyList<int> faces = MarriageCandidates.GetPortraits(bonus, isWoman);
        (int lowest, int highest) = MarriageRules.GetDowryCondition(bonus);
        return new MarriageLevelRow(
            bonus > 0 ? L.F($"+{bonus} Ansehen") : L.T("kein Ansehen"),
            GetPopularity(bonus),
            bonus switch
            {
                >= 2 => L.T("Hohe Anerkennung bei vielen Ratsherren."),
                1 => L.T("Nur mit wenigen Ratsherren in Kontakt."),
                _ => L.T("Hat mit den Ratsherren nichts zu tun.")
            },
            L.F($"Mitgiftschiffe: Zustand {lowest} bis {highest}%"),
            faces.Distinct().Select(face => new MarriagePortraitView(GameImages?.Portraits.ElementAtOrDefault(face), face == chosen,
                L.F($"Kommt in {faces.Count(entry => entry == face)} von {MarriageCandidates.Count} Fällen"))).ToList());
    }

    private IEnumerable<TaskRow> BuildMarriageTasks(WorldInfo world, string? home)
    {
        if (world.Marriage?.Proposal is not MarriageProposal proposal || proposal.Stage == MarriageStage.Engaged || _latestSnapshot?.Merchants?
                .FirstOrDefault(merchant => merchant.IsPlayer)?.SpouseBirthTimeRaw is not null)
            yield break;

        string time = $"{GameTime.FormatDate(proposal.TimeRaw)} ({FormatDaysUntil(proposal.TimeRaw)})";
        string cost = proposal.Cost.ToString("N0", CultureInfo.CurrentCulture);
        yield return proposal.Stage switch
        {
            MarriageStage.BrokerLetter => new TaskRow(TaskKind.Marriage, home ?? string.Empty, L.F($"Heiratsvermittler: Antworten bis {time}"),
                L.F($"Die Vermittlung kostet {cost} Goldstücke. Wer es ist, erfährst du nach dem Annehmen."), false),
            MarriageStage.BrideOnTheWay => new TaskRow(TaskKind.Marriage, home ?? string.Empty, L.F($"{proposal.Name}: Brief kommt am {time}"), DescribeProposal(proposal), false),
            _ => new TaskRow(TaskKind.Marriage, home ?? string.Empty, L.F($"{proposal.Name}: Antworten bis {time}"), DescribeProposal(proposal), proposal.Bonus >= 2)
        };

        static string DescribeProposal(MarriageProposal proposal) =>
            (proposal.Bonus > 0 ? L.F($"+{proposal.Bonus} Ansehen in deiner Heimatstadt. ") : string.Empty) + GetMarriageAdvice(proposal.Bonus);
    }
}

/// <summary>Eine Stufe der Heiratsgalerie mit allen Porträts, die dazu gehören.</summary>
public sealed record MarriageLevelRow(string Bonus, string Popularity, string Contacts, string Dowry, IReadOnlyList<MarriagePortraitView> Portraits);

public sealed record MarriagePortraitView(ImageSource? Image, bool IsChosen, string ToolTip);
