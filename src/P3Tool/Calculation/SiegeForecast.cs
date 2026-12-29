using Diagnostic;

namespace P3Tool.Calculation;

/// <summary>Ausgang eines durchgerechneten Kampfs; <c>PitchRaw</c> ist der Pechverbrauch als Rohwert (200 = 1 Fass).</summary>
public sealed record SiegeResult(bool IsWon, int Steps, int PitchRaw, int GuardsLeft)
{
    public int Days => (Steps + SiegeForecast.StepsPerDay - 1) / SiegeForecast.StepsPerDay;
}

public enum SiegeAdvice { Wait, Recruit, SallyNow, SallyLater, Ransom, Lost }

/// <summary>
/// Rechnet eine Belagerung so weiter wie das Spiel (Spielcode 0x00628E9C bis 0x00629C0F, 256 Schritte je Tag, ohne Zufall).
/// Bis zum Bruch des Tors an einer echten Belagerung Schritt für Schritt bestätigt; danach nur aus dem Spielcode.
/// </summary>
public static class SiegeForecast
{
    public const int StepsPerDay = 256;
    private const int LongestFight = 60 * StepsPerDay, PitchChuteUse = 400, ShooterPitchUse = 40;

    // Schaden je Schütze (Bogen, Armbrust, Muskete) an Fußsoldaten, Schützen, Tor, Bombarde, Katapult und Kanone.
    private static readonly int[] OnFoot = { 24, 32, 36 }, OnShooters = { 34, 46, 51 }, OnGate = { 2, 2, 2 },
        OnBombard = { 5, 6, 7 }, OnCatapult = { 7, 9, 10 }, OnCannon = { 2, 3, 3 };

    /// <param name="sallyStep">Schritt, in dem der Bürgermeister den Ausfall befiehlt; null = nie.</param>
    /// <param name="pitchRaw">Pech auf dem Markt der Stadt (Rohwert).</param>
    public static SiegeResult Run(SiegeInfo siege, int pitchRaw, int? sallyStep = null)
    {
        var fight = new Fight(siege, pitchRaw);
        int steps = 0;
        for (int step = 1; step <= siege.StepsToBattle; step++)
            fight.FinishTraining(siege.TimeRaw + (uint)step);
        while (steps < LongestFight)
        {
            fight.FinishTraining(siege.TimeRaw + (uint)(siege.StepsToBattle + steps + 1));
            if (steps == sallyStep)
                fight.IsGateOpen = true;
            steps++;
            if (fight.Step() is bool isWon)
                return new SiegeResult(isWon, siege.StepsToBattle + steps, fight.PitchUsed, Whole(fight.Defenders[0]));
        }
        return new SiegeResult(false, siege.StepsToBattle + steps, fight.PitchUsed, Whole(fight.Defenders[0]));
    }

    /// <summary>Rechnet genau <paramref name="steps"/> Schritte weiter; nur für Prüfungen gegen gemessene Werte.</summary>
    public static SiegeInfo Advance(SiegeInfo siege, int pitchRaw, int steps)
    {
        var fight = new Fight(siege, pitchRaw);
        for (int step = 0; step < steps; step++)
            fight.Step();
        return siege with
        {
            AttackersRaw = fight.Attackers, DefendersRaw = fight.Defenders, GateRaw = fight.Gate, RamRaw = fight.Ram,
            GunsRaw = fight.Guns, IsGateOpen = fight.IsGateOpen, PitchRemainder = fight.Remainder
        };
    }

    /// <summary>
    /// Kleinste Zahl neuer Soldaten, mit der die Stadt den Angriff abwehrt; null, wenn auch alle möglichen nicht reichen.
    /// Verteilt reihum auf die Truppenarten, weil je Art nur einer pro Woche fertig wird.
    /// </summary>
    /// <param name="available">Höchstens anwerbbare Soldaten je Art.</param>
    /// <param name="total">Höchstens anwerbbare Soldaten insgesamt.</param>
    public static int[]? GetRecruits(SiegeInfo siege, int pitchRaw, IReadOnlyList<int> available, int total)
    {
        var recruits = new int[4];
        int weeks = Run(siege, pitchRaw).Steps / (7 * StepsPerDay) + 1;
        for (int round = 0; round < weeks; round++)
        {
            for (int kind = 0; kind < 4; kind++)
            {
                if (recruits.Sum() >= total)
                    return null;
                if (available[kind] <= round)
                    continue;
                recruits[kind]++;
                int[] training = siege.InTraining.Select((count, index) => count + recruits[index]).ToArray();
                if (Run(siege with { InTraining = training }, pitchRaw).IsWon)
                    return recruits;
            }
        }
        return null;
    }

    /// <summary>Abwarten, solange das zum Sieg führt; sonst Ausfall, sonst Freikauf.</summary>
    /// <param name="sallyDays">Tage bis zum besten Ausfall.</param>
    public static SiegeAdvice GetAdvice(SiegeInfo siege, int pitchRaw, bool canPayRansom, out SiegeResult result, out int sallyDays)
    {
        sallyDays = 0;
        result = Run(siege, pitchRaw);
        if (result.IsWon)
            return SiegeAdvice.Wait;

        SiegeResult? best = null;
        if (!siege.IsGateOpen)
        {
            for (int day = 0; day * StepsPerDay < result.Steps - siege.StepsToBattle; day++)
            {
                SiegeResult sally = Run(siege, pitchRaw, day * StepsPerDay);
                if (!sally.IsWon || (best is not null && sally.GuardsLeft <= best.GuardsLeft))
                    continue;
                best = sally;
                sallyDays = day;
            }
        }
        if (best is null)
            return canPayRansom ? SiegeAdvice.Ransom : SiegeAdvice.Lost;
        result = best;
        sallyDays += siege.StepsToBattle / StepsPerDay;
        return sallyDays == 0 ? SiegeAdvice.SallyNow : SiegeAdvice.SallyLater;
    }

    // Das Spiel rechnet nur mit ganzen Soldaten und Geschützen; der Rest ist der Zustand des vordersten.
    private static int Whole(int raw) => raw >> 16;

    private sealed class Fight
    {
        public readonly int[] Attackers, Defenders;
        private readonly int[] _training;
        private readonly List<bool> _largeGuns;
        private readonly bool _hasPitchChute;
        private int _pitch;
        public int Gate, Ram, Guns, Remainder, PitchUsed;
        public bool IsGateOpen;

        public Fight(SiegeInfo siege, int pitchRaw)
        {
            Attackers = siege.AttackersRaw.ToArray();
            Defenders = siege.DefendersRaw.ToArray();
            _training = siege.InTraining.ToArray();
            _largeGuns = siege.LargeGuns.ToList();
            _hasPitchChute = siege.HasPitchChute;
            _pitch = Math.Max(0, pitchRaw);
            (Gate, Ram, Guns, Remainder, IsGateOpen) = (siege.GateRaw, siege.RamRaw, siege.GunsRaw, siege.PitchRemainder, siege.IsGateOpen);
        }

        /// <summary>An jedem siebten Tag wird je Truppenart ein Soldat fertig (Spielcode 0x00510C94).</summary>
        public void FinishTraining(uint time)
        {
            if (time % StepsPerDay != 0 || time / StepsPerDay % 7 != 0)
                return;
            for (int kind = 0; kind < 4; kind++)
            {
                if (_training[kind] == 0)
                    continue;
                _training[kind]--;
                Defenders[kind] += 0x10000;
            }
        }

        /// <summary>Ein Kampfschritt; true = abgewehrt, false = Stadt gefallen, null = der Kampf geht weiter.</summary>
        public bool? Step()
        {
            int[] a = Attackers.Select(Whole).ToArray(), d = Defenders.Select(Whole).ToArray();
            int attackShooters = a[1] + a[2] + a[3], defendShooters = d[1] + d[2] + d[3], guns = Whole(Guns);
            int onFoot = 0, onAttackShooters = 0, onCatapults = 0, onGuards = 0, onDefendShooters = 0;

            if (IsGateOpen)
            {
                if (a[0] > 0) onFoot += d[0] * 68;
                else if (attackShooters > 0) onAttackShooters += d[0] * 97;
                else onCatapults += d[0] * 20;
            }

            int pouring = UsePitch(IsGateOpen ? 0 : Math.Min(defendShooters, a[0]), out bool isChuteActive);
            int rest = defendShooters;
            for (int kind = 0; kind < 3; kind++)
            {
                int count = d[kind + 1], withPitch = 0;
                if (rest > 0)
                    withPitch = (rest / 2 + count * pouring) / rest;
                rest -= count;
                if (attackShooters > 0) { onAttackShooters += (count - withPitch) * OnShooters[kind]; onFoot += withPitch * 68; }
                else if (a[0] > 0) onFoot += (count - withPitch) * OnFoot[kind] + withPitch * 68;
                else onCatapults += count * OnCatapult[kind];
            }
            if (a[4] > 0) onCatapults += guns * 23;
            else if (attackShooters > 0) onAttackShooters += guns * 116;
            else onFoot += guns * 82;
            if (isChuteActive)
                Ram = Ram > 27 ? Ram - 27 : 1;

            if (IsGateOpen)
            {
                if (d[0] > 0) onGuards += a[0] * 68;
            }
            else if (defendShooters > 0)
            {
                onDefendShooters += Math.Min(defendShooters, a[0]) * 68;
            }
            bool isLarge = _largeGuns.Count == 0 || _largeGuns[0];
            for (int kind = 0; kind < 3; kind++)
            {
                int count = a[kind + 1];
                if (defendShooters > 0) onDefendShooters += count * OnShooters[kind];
                else if (IsGateOpen) onGuards += count * OnFoot[kind];
                else if (guns > 0) Guns -= count * (isLarge ? OnCannon : OnBombard)[kind];
                else Gate -= count * OnGate[kind];
            }
            if (guns > 0) Guns -= a[4] * (isLarge ? 5 : 12);
            else if (defendShooters > 0) onDefendShooters += a[4] * 87;
            else if (IsGateOpen) onGuards += a[4] * 61;
            else Gate -= a[4] * 4;
            if (Ram > 0 && !IsGateOpen)
                Gate -= 23;
            if (Gate <= 0)
            {
                Gate = 0;
                IsGateOpen = true;
            }

            Attackers[0] = Math.Max(0, Attackers[0] - onFoot);
            Attackers[4] = Math.Max(0, Attackers[4] - onCatapults);
            Defenders[0] = Math.Max(0, Defenders[0] - onGuards);
            Spread(Attackers, a, attackShooters, onAttackShooters);
            Spread(Defenders, d, defendShooters, onDefendShooters);
            if (Whole(Guns) < guns && _largeGuns.Count > 0)
                _largeGuns.RemoveAt(0);
            return GetOutcome();
        }

        /// <summary>Pech kostet die Pechnase und jeder Schütze, der gegen einen Fußsoldaten steht; liefert die Zahl dieser Schützen.</summary>
        private int UsePitch(int pouring, out bool isChuteActive)
        {
            isChuteActive = _hasPitchChute && Ram > 0 && !IsGateOpen;
            int chute = isChuteActive ? PitchChuteUse : 0, total = Remainder + chute + pouring * ShooterPitchUse, used = total >> 8;
            if (used > _pitch)
            {
                used = _pitch;
                int available = used * 256 - Remainder + 255;
                available -= available % ShooterPitchUse;
                isChuteActive = isChuteActive && available >= chute;
                pouring = isChuteActive || chute == 0 ? Math.Max(0, available - chute) / ShooterPitchUse : 0;
                Remainder = 255;
            }
            else
            {
                Remainder = total & 255;
            }
            _pitch -= used;
            PitchUsed += used;
            return pouring;
        }

        private static void Spread(int[] troops, int[] counts, int shooters, int damage)
        {
            for (int kind = 1; kind < 4 && shooters > 0; kind++)
            {
                int share = damage * counts[kind] / shooters;
                troops[kind] = Math.Max(0, troops[kind] - share);
                damage -= share;
                shooters -= counts[kind];
            }
        }

        private bool? GetOutcome()
        {
            int foot = Whole(Attackers[0]), guards = Whole(Defenders[0]), guns = Math.Max(0, Whole(Guns));
            int attack = 72 * foot + 18 * Whole(Attackers[1]) + 24 * Whole(Attackers[2]) + 27 * Whole(Attackers[3]) + 280 * Whole(Attackers[4]);
            int guardStrength = 72 * guards;
            int defence = guardStrength + 18 * Whole(Defenders[1]) + 24 * Whole(Defenders[2]) + 27 * Whole(Defenders[3])
                + Enumerable.Range(0, guns).Sum(gun => gun < _largeGuns.Count && !_largeGuns[gun] ? 432 : 1080);

            if (IsGateOpen && guards == 0)
                return false;
            if (attack * 3 < defence || foot == 0)
                return true;
            // Stehen nur noch überlegene Stadtwachen, machen sie von selbst einen Ausfall.
            if (!IsGateOpen && guardStrength == defence && defence > attack)
                IsGateOpen = true;
            return IsGateOpen && attack > 2 * defence ? false : null;
        }
    }
}
