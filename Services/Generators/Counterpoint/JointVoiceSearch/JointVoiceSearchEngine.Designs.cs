using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.Designs;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // ─────────────────────────────────────────────────────────────────────────
    // Ruling C94 and its first amendment: the engine's side of the voices'
    // mutable designs. The request carries the goals (VoiceDesigns, planned by
    // VoiceDesignPlanner); the engine prices them in the candidate ranking.
    // A goal adds to a candidate's rank and pins nothing.
    //
    // PROBE: with ProbeDesignStrength > 0 and a request carrying no goals, the
    // engine plans them itself from the standard rules — measurement only.
    // Nothing in production sets it; every production run is byte-identical.
    //
    // Reviewed 2026-10-27 (his order, after a model switch): the own-contour
    // price now reads the phrase's ELAPSED TIME (the corpus's measure) and
    // charges the peak window only while the peak is still unreached (the
    // peak is a goal met once); the pair's "together" half is skipped when
    // the partner holds (it was a constant); a paired voice decides AFTER its
    // partner in the column; the single-voice enumeration memo is off when
    // designs exist (the contour price reads the voice's own history).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>What the engine planned for one piece, handed to a probe
    /// (<see cref="JointVoiceSearchEngine.ProbeDesignsPlanned"/>): the goals,
    /// the free slots with their windows, the pinned-tone facts the planner
    /// read, and the request's phrase spans the goals are indexed by.</summary>
    internal sealed record DesignProbeReport(
        IReadOnlyList<VoiceDesignGoal> Goals,
        IReadOnlyList<FreeVoiceSlotSpec> Slots,
        IReadOnlyList<PinnedToneFact> Pins,
        IReadOnlyList<(ulong Start, ulong End)> Phrases);

    public sealed partial class JointVoiceSearchEngine
    {
        /// <summary>Probe: the strength of the probe-planned goals (both kinds);
        /// 0 (production) = none are planned.</summary>
        internal static double ProbeDesignStrength;

        /// <summary>Probe: the share of an inner voice's phrases that carry a
        /// paired-motion goal.</summary>
        internal static double ProbePairShare = 0.5;

        /// <summary>Probe: the interval of the probe-planned paired goals.</summary>
        internal static PairInterval ProbePairInterval = PairInterval.Third;

        /// <summary>Probe: draw the peak's place uniformly around the center
        /// (the first build) instead of from the corpus's decile row.</summary>
        internal static bool ProbeUniformPeakDraw;

        /// <summary>Probe (2026-10-27, the baseline correction): after the peak
        /// window, a candidate above the phrase's running maximum — a later,
        /// higher peak — pays by the distance. Off = the first build's prices.</summary>
        internal static bool ProbeLatePeakPrice;

        /// <summary>Probe, per thread: receives what the engine planned for the
        /// piece it is solving on this thread — the goals, the slots (with
        /// their windows), the pinned-tone facts and the phrase spans — so a
        /// measurement can read the plan beside the result.</summary>
        [ThreadStatic] internal static Action<DesignProbeReport>? ProbeDesignsPlanned;

        /// <summary>Probe only: handed the free slots, with the windows the
        /// search was given, at the start of every solve on this thread, with
        /// or without designs (the last call is the finished piece's).</summary>
        [ThreadStatic] internal static Action<IReadOnlyList<FreeVoiceSlotSpec>>? ProbeSlotsSolved;

        /// <summary>Probe (ruling C121 first amendment, 2026-11-07): the strength
        /// of the soprano's ceiling plan and its one-phrase share, overriding the
        /// style's (MelodicProfile.TopVoiceCeilingStrength / OnceShare); null =
        /// the style's own.</summary>
        internal static double? ProbeTopCeilingStrength;
        internal static double? ProbeTopCeilingOnceShare;

        private List<VoiceDesignGoal>[]? _designBySlot;
        // True when any goal pairs two voices: only then does the column's
        // decision order follow the register precedence (C94's probe choice);
        // the soprano's ceiling plan alone (C121 first amendment) leaves the
        // order as it was.
        private bool _designHasPairs;
        private int[] _phraseFirstCol = Array.Empty<int>();
        private int[] _phraseLastCol = Array.Empty<int>();

        /// <summary>Index the request's goals by slot (or plan the probe's) and
        /// the phrase column bounds the contour terms read.</summary>
        private void PrepareDesigns()
        {
            _designBySlot = null;
            _designHasPairs = false;
            ProbeSlotsSolved?.Invoke(_req.FreeSlots);
            int n = _columns.Length;
            _phraseFirstCol = Enumerable.Repeat(int.MaxValue, _phraseCount).ToArray();
            _phraseLastCol = Enumerable.Repeat(-1, _phraseCount).ToArray();
            for (int c = 0; c < n; c++)
            {
                int p = _columns[c].Phrase;
                if (p < 0 || p >= _phraseCount) continue;
                if (c < _phraseFirstCol[p]) _phraseFirstCol[p] = c;
                if (c > _phraseLastCol[p]) _phraseLastCol[p] = c;
            }
            IReadOnlyList<VoiceDesignGoal>? goals = _req.VoiceDesigns;
            // Ruling C207: the top voice's high points, chosen before the cadences and the
            // statements were laid, are its goals here.
            HeightsAsPlanned();
            if (goals is null || goals.Count == 0) goals = GoalsOfTheHighPoints();
            // C121 first amendment: the soprano ceiling plan made here, after the cadences and
            // the statements; since C207 a test's only.
            double topCeiling = ProbeTopCeilingStrength ?? 0.0;
            double topOnce = ProbeTopCeilingOnceShare ?? _req.MelodicProfile?.TopVoiceCeilingOnceShare ?? 0.5;
            if ((goals is null || goals.Count == 0) && (ProbeDesignStrength > 0 || topCeiling > 0))
            {
                var voices = Enumerable.Range(0, _req.FreeSlots.Count)
                    .Select(s => new VoiceFact(s, _registerRank[s],
                        _req.FreeSlots[s].Window.Lowest, _req.FreeSlots[s].Window.Highest))
                    .ToList();
                var pins = PinnedToneFacts();
                goals = VoiceDesignPlanner.Plan(
                    new DesignFacts(voices, _phraseCount, Array.Empty<RestFact>(), _req.Seed, pins),
                    new DesignPlannerOptions(
                        OwnStrength: ProbeDesignStrength, PairStrength: ProbeDesignStrength,
                        PairShare: ProbePairShare, Interval: ProbePairInterval,
                        UniformPeakDraw: ProbeUniformPeakDraw,
                        PeakPositionShares: _req.MelodicProfile?.PeakPositionShares,
                        HighestPhraseFirstShares: _req.MelodicProfile?.HighestPhraseFirstShares,
                        HighestPhraseLastShares: _req.MelodicProfile?.HighestPhraseLastShares,
                        TopCeilingStrength: topCeiling, TopCeilingOnceShare: topOnce));
                ProbeDesignsPlanned?.Invoke(new DesignProbeReport(goals, _req.FreeSlots, pins, _req.Phrases));
            }
            if (goals is null || goals.Count == 0) return;

            var bySlot = Enumerable.Range(0, _req.FreeSlots.Count)
                .Select(_ => new List<VoiceDesignGoal>()).ToArray();
            foreach (var g in goals)
                if (g.Slot >= 0 && g.Slot < bySlot.Length) bySlot[g.Slot].Add(g);
            _designBySlot = bySlot;
            _designHasPairs = goals.Any(g => g.Kind == DesignGoalKind.PairedMotion);
        }

        /// <summary>Ruling C207: one goal for each phrase of the voice whose high points are planned.
        /// Null where none are.</summary>
        private List<VoiceDesignGoal>? GoalsOfTheHighPoints()
        {
            double strength = _req.MelodicProfile?.TopVoiceCeilingStrength ?? 0.0;
            if (strength <= 0) return null;
            var goals = new List<VoiceDesignGoal>();
            for (int s = 0; s < _req.FreeSlots.Count; s++)
            {
                if (_req.FreeSlots[s].HighestByPhrase is null) continue;
                for (int p = 0; p < _phraseCount; p++)
                    goals.Add(new VoiceDesignGoal(s, p, DesignGoalKind.OwnContour, strength,
                        PeakFraction: VoiceDesignPlanner.DrawFromShares(_req.MelodicProfile!.PeakPositionShares, TopVoiceHighPoints.Roll(_req.Seed, p, 6)),
                        PeakPitch: HeightOf(s, p),
                        PeakTol: ReachesItsHighestNote(s, p) ? 0 : VoiceDesignPlanner.PeakTolerance));
            }
            return goals;
        }

        /// <summary>The plans' pinned tones as planner facts: the static pins
        /// already resolved to a column, and the dynamic pins stored per given
        /// note (resolved to a column only when the given's figure is chosen),
        /// placed at the given's first column. The fraction is the column's
        /// share of its phrase's elapsed time, the measure the contour price
        /// reads.</summary>
        private List<PinnedToneFact> PinnedToneFacts()
        {
            var pins = new List<PinnedToneFact>();
            double FractionOf(int col)
            {
                int p = _columns[col].Phrase;
                int first = _phraseFirstCol[p], last = _phraseLastCol[p];
                long span = _columns[last].Start - _columns[first].Start;
                return span > 0 ? (double)(_columns[col].Start - _columns[first].Start) / span : 0;
            }
            for (int slot = 0; slot < _req.FreeSlots.Count; slot++)
                for (int c = 0; c < _columns.Length; c++)
                {
                    int p = _columns[c].Phrase;
                    if (p < 0 || p >= _phraseCount) continue;
                    if (_pinnedPitch[slot][c] is int cadence)
                        pins.Add(new PinnedToneFact(slot, p, FractionOf(c), cadence, Imitation: false));
                    if (_imitationPinnedPitch[slot][c] is int soggetto)
                        pins.Add(new PinnedToneFact(slot, p, FractionOf(c), soggetto, Imitation: true));
                    int g = _columns[c].GivenIndex;
                    if (g < 0 || (c > 0 && _columns[c - 1].GivenIndex == g)) continue;
                    if (_pinsByGiven[slot][g] is { } dynamicPins)
                        foreach (var (_, pitch) in dynamicPins)
                            pins.Add(new PinnedToneFact(slot, p, FractionOf(c), pitch, Imitation: false));
                    if (_imitPinsByGiven[slot][g] is { } dynamicSoggetto)
                        foreach (var (_, pitch) in dynamicSoggetto)
                            pins.Add(new PinnedToneFact(slot, p, FractionOf(c), pitch, Imitation: true));
                }
            return pins;
        }

        /// <summary>The slot this voice is paired with in the column's phrase,
        /// or −1. One paired goal per phrase is read (the first).</summary>
        private int PairedPartnerAt(int slot, int col)
        {
            if (_designBySlot is null) return -1;
            int phrase = _columns[col].Phrase;
            foreach (var g in _designBySlot[slot])
                if (g.Phrase == phrase && g.Kind == DesignGoalKind.PairedMotion) return g.PartnerSlot;
            return -1;
        }

        /// <summary>The column's decision order when designs exist (C94, a
        /// probe choice pending his Q3): the register precedence, except that a
        /// voice paired with a co-voice attacking at the same column decides
        /// AFTER that partner, so the pair is priced against a standing note.</summary>
        private long DesignDecisionKey(PhaseState st, int local, int col)
        {
            int slot = st.Voices[local];
            long key = _registerRank[slot];
            int partner = PairedPartnerAt(slot, col);
            if (partner >= 0)
            {
                int pl = st.Voices.IndexOf(partner);
                if (pl >= 0 && st.Frontier[pl] == col && st.Assignment[pl][col] is null)
                    key = 1000 + _registerRank[partner] * 10 + _registerRank[slot] % 10;
            }
            return key;
        }

        /// <summary>The highest pitch this voice has placed in the column's
        /// phrase before the column (null = none yet).</summary>
        private int? RunningMaxInPhrase(PhaseState st, int local, int col)
        {
            int phrase = _columns[col].Phrase;
            int? max = null;
            for (int c = _phraseFirstCol[phrase]; c < col; c++)
                if (st.Assignment[local][c] is int p && (max is null || p > max)) max = p;
            return max;
        }

        /// <summary>Probe label, diagnosis only. "#pair=standing|I|A": the
        /// partner has a note standing at the column; I = 1 when the candidate
        /// makes the goal's interval with it, A = 1 when the partner ATTACKS at
        /// this column (0 = it holds). "#pair=later": the partner attacks at
        /// this column but has not decided yet. "#pair=silent": the partner
        /// neither stands nor attacks here. Null when the voice carries no
        /// paired goal in the phrase.</summary>
        private string? PairProbeLabel(int slot, int col, int pitch, List<Other> others)
        {
            if (_designBySlot is null) return null;
            // The pair price is not asked at a phrase's first or last column
            // (see DesignPrice), so those decisions are not labelled.
            if (_columns[col].IsPhraseFirst || _columns[col].IsPhraseLast) return null;
            int phrase = _columns[col].Phrase;
            foreach (var g in _designBySlot[slot])
            {
                if (g.Phrase != phrase || g.Kind != DesignGoalKind.PairedMotion) continue;
                Other? partner = null;
                foreach (var o in others)
                    if (o.IsFree && o.FreeSlotOrFixed == g.PartnerSlot) { partner = o; break; }
                if (partner is not Other u)
                    return _startsHere[g.PartnerSlot][col] ? "#pair=later" : "#pair=silent";
                return $"#pair=standing|{(InInterval(g, pitch, u.Pitch) ? 1 : 0)}|{(u.AttacksHere ? 1 : 0)}";
            }
            return null;
        }

        private static bool InInterval(VoiceDesignGoal g, int pitch, int partnerPitch)
        {
            int ic = ((Math.Abs(pitch - partnerPitch) % 12) + 12) % 12;
            return g.Interval switch
            {
                PairInterval.Third => ic is 3 or 4,
                PairInterval.Sixth => ic is 8 or 9,
                _ => ic is 3 or 4 or 8 or 9,
            };
        }

        /// <summary>The latest place in a phrase planned to reach the voice's highest note at which the
        /// rise to it begins (ruling C207).</summary>
        internal static double LatestStartOfTheRise = 0.5;

        /// <summary>The summed price of the voice's goals for one candidate.
        /// Pure arithmetic over the candidate, the voice's own history in the
        /// phrase and the standing partners.</summary>
        private double DesignPrice(PhaseState st, int local, int col, int pitch, int? ownPrev, List<Other> others)
        {
            if (_designBySlot is null) return 0;
            int slot = st.Voices[local];
            int phrase = _columns[col].Phrase;
            // Ruling C207: the pitch a statement of the soggetto begins on is settled by what it answers.
            if (_heights?[slot] is not null && StatementBeginningAt(slot, col) is not null) return 0;
            double total = 0;
            foreach (var g in _designBySlot[slot])
            {
                if (g.Phrase != phrase) continue;
                if (g.Kind == DesignGoalKind.OwnContour)
                {
                    int first = _phraseFirstCol[phrase], last = _phraseLastCol[phrase];
                    long span = _columns[last].Start - _columns[first].Start;
                    double f = span > 0 ? (double)(_columns[col].Start - _columns[first].Start) / span : 0;
                    bool inWindow = Math.Abs(f - g.PeakFraction) <= VoiceDesignPlanner.PeakWindowHalfWidth;
                    bool afterWindow = f > g.PeakFraction + VoiceDesignPlanner.PeakWindowHalfWidth;
                    // Ruling C207: a phrase planned to reach the voice's highest note goes on
                    // wanting it until it is sung.
                    if (ReachesItsHighestNote(slot, phrase))
                    {
                        bool sung = RunningMaxInPhrase(st, local, col) is int highestSung && highestSung >= g.PeakPitch;
                        inWindow = !sung && f >= Math.Min(g.PeakFraction, LatestStartOfTheRise) - VoiceDesignPlanner.PeakWindowHalfWidth;
                        afterWindow = sung;
                        // The highest note is left by step rather than by leap.
                        if (ownPrev == g.PeakPitch && g.PeakPitch - pitch > 2 && ContiguousWithPrev(slot, col) && LeapFromTheHighestNoteIsPriced(phrase))
                            total += _req.MelodicProfile!.HighestNoteLeftByLeapPrice * (g.PeakPitch - pitch - 2);
                    }
                    // C207 first amendment: a phrase that is to begin on its high point, the voice
                    // coming in after a rest.
                    if (BeginsOnItsHighPoint(phrase) && pitch < g.PeakPitch && !ContiguousWithPrev(slot, col)
                        && !(RunningMaxInPhrase(st, local, col) >= g.PeakPitch))
                        total += g.Strength * (1 + (g.PeakPitch - pitch) / 2.0);
                    // Above the planned ceiling pays, by distance (two
                    // semitones = one strength).
                    if (pitch > g.PeakPitch)
                        total += g.Strength * (pitch - g.PeakPitch) / 2.0;
                    // The peak is a goal met ONCE: inside the window, while the
                    // voice has not yet reached it, a candidate short of it pays
                    // by the distance; once reached, nothing.
                    int target = g.PeakPitch - g.PeakTol;
                    if (inWindow && pitch < target && (_heights?[slot] is null || ReachesItsHighestNote(slot, phrase)))
                    {
                        int? reached = RunningMaxInPhrase(st, local, col);
                        if (reached is null || reached < target)
                            total += g.Strength * 0.5 * (target - pitch) / 2.0;
                    }
                    // After the window, touching the ceiling again is a second
                    // peak and pays.
                    if (afterWindow && pitch >= g.PeakPitch)
                        total += g.Strength;
                    // The phrase's peak belongs in the window: after it, a
                    // candidate above everything the voice has sung in the
                    // phrase makes a later, higher peak and pays by the
                    // distance (two semitones = one strength).
                    if (afterWindow && ProbeLatePeakPrice
                        && RunningMaxInPhrase(st, local, col) is int sungMax && pitch > sungMax)
                        total += g.Strength * (pitch - sungMax) / 2.0;
                }
                else
                {
                    // A phrase opens and closes on a perfect consonance by rule
                    // (begin-perfect, end-perfect); the pair's third is asked
                    // for inside the phrase, never at its first or last column.
                    if (_columns[col].IsPhraseFirst || _columns[col].IsPhraseLast) continue;
                    Other? partner = null;
                    foreach (var o in others)
                        if (o.IsFree && o.FreeSlotOrFixed == g.PartnerSlot) { partner = o; break; }
                    if (partner is not Other u) continue;
                    // The interval half: the candidate makes the goal's
                    // interval with the partner's standing note.
                    total += g.Strength * 0.5 * (InInterval(g, pitch, u.Pitch) ? 0 : 1);
                    // The motion half: both voices step in the same direction.
                    // Judged only where the partner ATTACKS at this column —
                    // against a held partner every candidate would pay alike.
                    if (u.AttacksHere && ownPrev is int op && u.Prev is int pp)
                    {
                        int dm = pitch - op, pm = u.Pitch - pp;
                        bool together = dm != 0 && pm != 0 && Math.Sign(dm) == Math.Sign(pm)
                                        && Math.Abs(dm) <= 2 && Math.Abs(pm) <= 2;
                        total += g.Strength * 0.5 * (together ? 0 : 1);
                    }
                }
            }
            return total;
        }
    }
}
