using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.Designs
{
    // ─────────────────────────────────────────────────────────────────────────
    // Ruling C94 and its first amendment (2026-10-26): the voices' mutable
    // designs. A design is a LIST OF GOALS per voice. A goal is priced in the
    // joint search's candidate ranking — never pinned — so the voice
    // compromises by rank in context.
    //
    // The planner is written in the FACT-AND-RULE SHAPE (his answer of
    // 2026-10-27: plain code first, NRules later if the rule set outgrows
    // it; ISS-098, ruling A15): FACT records describe the texture, RULES are
    // (name, priority, apply) triples, and a small agenda loop applies them
    // in priority order, each rule reading the goals the earlier rules
    // produced ("goals in the context of pre-existing goals"). A rule holds
    // no state and draws from a hash keyed to its voice and phrase, never to
    // its position in a sequence, so the firing order cannot change a draw.
    // Moving the rules to NRules later changes the loop and each rule's
    // syntax, not the logic.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>The kinds of goal a voice's design can hold. Further kinds
    /// are added here as he names them (C94 first amendment, "etc.").</summary>
    public enum DesignGoalKind { OwnContour, PairedMotion }

    /// <summary>The interval a paired-motion goal asks for (compounds
    /// reduced): a third (3 or 4 semitones), a sixth (8 or 9), or any
    /// imperfect consonance.</summary>
    public enum PairInterval { Third, Sixth, AnyImperfect }

    /// <summary>One goal of one voice's design over one phrase.
    /// <see cref="Strength"/> is the price scale — the goal's mutability.
    /// Own-contour goals use <see cref="PeakFraction"/> (the peak's share of
    /// the phrase's elapsed time) and <see cref="PeakPitch"/> (the ceiling the
    /// line aims at); paired-motion goals use <see cref="PartnerSlot"/> (a
    /// free-voice slot index) and <see cref="Interval"/>.
    /// <para><see cref="PeakTol"/> (ruling C121 first amendment, 2026-11-07): how
    /// far short of <see cref="PeakPitch"/> a note still counts as reaching it —
    /// the planner's standing tolerance, except that a phrase planned to reach the
    /// voice's drawn ceiling takes 0 (the ceiling itself is the goal there).</para></summary>
    public sealed record VoiceDesignGoal(
        int Slot, int Phrase, DesignGoalKind Kind, double Strength,
        double PeakFraction = 0, int PeakPitch = 0,
        int PartnerSlot = -1, PairInterval Interval = PairInterval.Third,
        int PeakTol = VoiceDesignPlanner.PeakTolerance);

    /// <summary>A free voice as the planner sees it.</summary>
    public sealed record VoiceFact(int Slot, int RegisterRank, int WindowLow, int WindowHigh);

    /// <summary>A free voice resting through a phrase (the seam plans'
    /// rests); a rule pairs no voice with a resting partner.</summary>
    public sealed record RestFact(int Slot, int Phrase);

    /// <summary>A tone a plan pins in a free voice (a cadence's closing or
    /// approach tone, an imitation subject's tone), at its share of the
    /// phrase's elapsed time. The measurement of 2026-10-27 (VoiceExtremaProbe)
    /// found the lone soprano's peak on the phrase's LAST note 29% of the time
    /// against the corpus's 9%, and 71% of those last notes were cadence pins:
    /// a peak drawn below a pin that comes after it cannot be the peak.</summary>
    public sealed record PinnedToneFact(int Slot, int Phrase, double Fraction, int Pitch, bool Imitation);

    /// <summary>The planner's input facts.</summary>
    public sealed record DesignFacts(
        IReadOnlyList<VoiceFact> Voices, int PhraseCount,
        IReadOnlyList<RestFact> Rests, long Seed,
        IReadOnlyList<PinnedToneFact>? Pins = null);

    /// <summary>The planner's values (the playground philosophy: values are
    /// data with defaults). <see cref="OwnStrength"/> and
    /// <see cref="PairStrength"/> are on the scale of the engine's pair
    /// charges (similar motion 15, a parallel octave 100); 0 switches a kind
    /// off.</summary>
    public sealed record DesignPlannerOptions(
        double OwnStrength = 30,
        double PairStrength = 30,
        double PairShare = 0.5,
        PairInterval Interval = PairInterval.Third,
        double PeakFractionCenter = 0.286,
        // The peak's place is drawn from the corpus's decile row by default
        // (his order 2026-10-27: the Palestrina style conforms to Palestrina's
        // numbers); the uniform draw around PeakFractionCenter is the first
        // build's, kept for the comparison run.
        bool UniformPeakDraw = false,
        IReadOnlyList<double>? PeakPositionShares = null,
        // Ruling C121 first amendment (2026-11-07): the soprano's shape plan
        // decides which phrases reach its drawn ceiling. The strength of its
        // goals (0 = the rule is off); the share of pieces in which ONE phrase
        // reaches the ceiling (the others: two); how far below the ceiling the
        // other phrases are planned, in semitones.
        double TopCeilingStrength = 0,
        double TopCeilingOnceShare = 0.5,
        int TopBelowCeiling = 2);

    /// <summary>What a rule sees: the facts, the options, and the goals the
    /// rules before it produced.</summary>
    public sealed record DesignContext(
        DesignFacts Facts, DesignPlannerOptions Options,
        IReadOnlyList<VoiceDesignGoal> GoalsSoFar);

    /// <summary>A planning rule. Lower <see cref="Priority"/> fires first.</summary>
    public sealed record DesignRule(
        string Name, int Priority, Func<DesignContext, IEnumerable<VoiceDesignGoal>> Apply);

    public static class VoiceDesignPlanner
    {
        /// <summary>The corpus's row for the top voice's peak position: the
        /// share of phrases whose peak falls in each tenth of the phrase's
        /// elapsed time (PALESTRINA_ANALYSIS.md §4, outer-top, 9,121 phrases of
        /// four notes or more; median 0.29). The default draw.</summary>
        public static readonly IReadOnlyList<double> CorpusTopVoicePeakShares =
            new[] { 27.4, 11.3, 12.8, 9.9, 9.2, 9.0, 7.7, 5.7, 3.4, 3.6 };

        /// <summary>The corpus's place of the top voice's HIGHEST phrase in the
        /// movement's phrase sequence, at its FIRST touch: the share of movements
        /// whose highest phrase falls in each tenth of the sequence (index /
        /// (phrases − 1); PALESTRINA_ANALYSIS.md §25b, 1,244 movements with two
        /// phrases or more; median 0.17, the first phrase 40.5%).</summary>
        public static readonly IReadOnlyList<double> CorpusHighestPhraseFirstShares =
            new[] { 43.7, 7.3, 8.7, 6.4, 3.5, 9.0, 4.7, 2.2, 2.7, 11.8 };

        /// <summary>The same at the highest note's LAST touch (§25b; median 1.00,
        /// the last phrase 51.4%).</summary>
        public static readonly IReadOnlyList<double> CorpusHighestPhraseLastShares =
            new[] { 7.1, 1.4, 3.1, 3.3, 2.1, 6.5, 7.1, 6.4, 8.4, 54.7 };

        /// <summary>How far short of the planned peak a note still counts as
        /// reaching it (semitones); the engine's peak-window price reads it.</summary>
        public const int PeakTolerance = 2;

        /// <summary>Half the peak window's width, as a share of the phrase's
        /// elapsed time; the engine's price reads it.</summary>
        public const double PeakWindowHalfWidth = 0.12;

        /// <summary>A draw from a row of shares per tenth: the tenth by the
        /// cumulative shares, the place uniform inside it.</summary>
        public static double DrawFromShares(IReadOnlyList<double> shares, double r)
        {
            double x = r * shares.Sum(), acc = 0;
            for (int d = 0; d < shares.Count; d++)
            {
                if (x < acc + shares[d] || d == shares.Count - 1)
                {
                    double inside = shares[d] > 0 ? Math.Clamp((x - acc) / shares[d], 0, 1) : 0.5;
                    return (d + inside) / shares.Count;
                }
                acc += shares[d];
            }
            return 0.5;
        }

        /// <summary>The standard rules, in priority order.</summary>
        public static IReadOnlyList<DesignRule> StandardRules { get; } = new[]
        {
            // The pairing rule fires first (reviewed 2026-10-27): a paired
            // voice's contour in the paired phrase is its partner's, so the
            // own-contour rule reads the pairs already made and gives such a
            // voice no own goal there — the diagnosis of the first build found
            // the voice's own peak price fighting its pair price.
            new DesignRule("paired-adjacent-inner", 10, PairedAdjacentInnerRule),
            new DesignRule("top-voice-ceiling", 15, TopVoiceCeilingRule),
            new DesignRule("own-contour", 20, OwnContourRule),
        };

        /// <summary>The agenda loop: each rule, by priority, reads the goals so
        /// far and adds its own. Deterministic for the same facts and options.</summary>
        public static IReadOnlyList<VoiceDesignGoal> Plan(
            DesignFacts facts, DesignPlannerOptions? options = null,
            IReadOnlyList<DesignRule>? rules = null)
        {
            options ??= new DesignPlannerOptions();
            var goals = new List<VoiceDesignGoal>();
            foreach (var rule in (rules ?? StandardRules).OrderBy(r => r.Priority))
                goals.AddRange(rule.Apply(new DesignContext(facts, options, goals.ToArray())));
            return goals;
        }

        // ── Rule: every voice, every phrase it is not paired in, an own-contour goal. Voices are
        //    visited in register-rank order (the soprano's first), so the
        //    precedence of C9-2 is the order of the goals in the list. The
        //    peak falls early (corpus §3.3: median 0.286 of elapsed time) and
        //    its ceiling sits in the upper part of the voice's window.
        private static IEnumerable<VoiceDesignGoal> OwnContourRule(DesignContext c)
        {
            if (c.Options.OwnStrength <= 0) yield break;
            foreach (var v in c.Facts.Voices.OrderBy(v => v.RegisterRank))
                for (int p = 0; p < c.Facts.PhraseCount; p++)
                {
                    // Context: a voice paired in this phrase takes its partner's
                    // contour there, not one of its own.
                    if (c.GoalsSoFar.Any(g => g.Slot == v.Slot && g.Phrase == p
                                              && g.Kind == DesignGoalKind.PairedMotion)) continue;
                    // C121 first amendment: the soprano's ceiling plan already
                    // gave this voice its own-contour goal here.
                    if (c.GoalsSoFar.Any(g => g.Slot == v.Slot && g.Phrase == p
                                              && g.Kind == DesignGoalKind.OwnContour)) continue;
                    double r1 = Hash(c.Facts.Seed, v.Slot, p, 1);
                    double frac = c.Options.UniformPeakDraw
                        ? Math.Clamp(c.Options.PeakFractionCenter + (r1 - 0.5) * 0.3, 0.05, 0.9)
                        : DrawFromShares(c.Options.PeakPositionShares ?? CorpusTopVoicePeakShares, r1);
                    int peak = v.WindowLow + (int)Math.Round(
                        (v.WindowHigh - v.WindowLow) * (0.6 + 0.25 * Hash(c.Facts.Seed, v.Slot, p, 2)));
                    // A pinned tone AFTER the peak window bounds the peak from
                    // below: the peak sits at least a step above it, with the
                    // tolerance the price allows (my construction, 2026-10-27;
                    // the corpus's peak-above-final row is not yet measured).
                    if (c.Facts.Pins is { } pins)
                    {
                        int latePin = int.MinValue;
                        foreach (var pin in pins)
                            if (pin.Slot == v.Slot && pin.Phrase == p
                                && pin.Fraction > frac + PeakWindowHalfWidth && pin.Pitch > latePin)
                                latePin = pin.Pitch;
                        if (latePin != int.MinValue)
                            peak = Math.Max(peak, Math.Min(v.WindowHigh, latePin + 2 + PeakTolerance));
                    }
                    yield return new VoiceDesignGoal(v.Slot, p, DesignGoalKind.OwnContour,
                        c.Options.OwnStrength, PeakFraction: frac, PeakPitch: peak);
                }
        }

        // ── Rule (ruling C121 first amendment, 2026-11-07, his "Yes, soprano. The
        //    times it touches the highest note need to conform with Palestrina's,
        //    as do to pieces touching its highest note only once"): the soprano's
        //    shape plan decides WHICH phrases reach its drawn ceiling. Measured
        //    first: with every voice written together the top voice reached its
        //    ceiling in nearly every piece but touched it a median 4.5 times (the
        //    corpus 3), once only in 14% of pieces (the corpus 27%). So: one phrase
        //    reaches the ceiling — the movement's highest phrase, its place drawn
        //    from the corpus's first-touch row — and in the other pieces a second,
        //    its place drawn from the last-touch row; every other phrase is planned
        //    TopBelowCeiling semitones under it, so that touching the ceiling there
        //    pays. The share of one-phrase pieces and the strength are fitted by
        //    measurement (VoiceExtremaProbe), not taken from the corpus directly:
        //    the corpus counts rest-cut phrases, the plan the engine's longer form
        //    phrases. The soprano is the free voice of register rank 0 (the topmost
        //    of all voices); a texture whose top voice is given gets no plan.
        private static IEnumerable<VoiceDesignGoal> TopVoiceCeilingRule(DesignContext c)
        {
            if (c.Options.TopCeilingStrength <= 0 || c.Facts.PhraseCount <= 0) yield break;
            var top = c.Facts.Voices.FirstOrDefault(v => v.RegisterRank == 0);
            if (top is null) yield break;
            int n = c.Facts.PhraseCount;
            int PhraseAt(double fraction) => Math.Clamp((int)Math.Round(fraction * (n - 1)), 0, n - 1);
            int first = PhraseAt(DrawFromShares(CorpusHighestPhraseFirstShares, Hash(c.Facts.Seed, top.Slot, -1, 5)));
            var reaching = new HashSet<int> { first };
            if (n > 1 && Hash(c.Facts.Seed, top.Slot, -1, 6) >= c.Options.TopCeilingOnceShare)
            {
                int last = PhraseAt(DrawFromShares(CorpusHighestPhraseLastShares, Hash(c.Facts.Seed, top.Slot, -1, 7)));
                if (last == first) last = first + 1 < n ? first + 1 : first - 1;
                reaching.Add(last);
            }
            for (int p = 0; p < n; p++)
            {
                double frac = DrawFromShares(c.Options.PeakPositionShares ?? CorpusTopVoicePeakShares,
                    Hash(c.Facts.Seed, top.Slot, p, 1));
                bool reach = reaching.Contains(p);
                int peak = reach ? top.WindowHigh : top.WindowHigh - c.Options.TopBelowCeiling;
                // A pinned tone after the peak window at or near the planned peak
                // lifts it (never above the ceiling): a peak planned under a later
                // pin cannot be the phrase's peak (C95's finding).
                if (!reach && c.Facts.Pins is { } pins)
                {
                    int latePin = int.MinValue;
                    foreach (var pin in pins)
                        if (pin.Slot == top.Slot && pin.Phrase == p
                            && pin.Fraction > frac + PeakWindowHalfWidth && pin.Pitch > latePin)
                            latePin = pin.Pitch;
                    if (latePin > peak - PeakTolerance)
                        peak = Math.Min(top.WindowHigh, Math.Max(peak, latePin + 2));
                }
                yield return new VoiceDesignGoal(top.Slot, p, DesignGoalKind.OwnContour,
                    c.Options.TopCeilingStrength, PeakFraction: frac, PeakPitch: peak,
                    PeakTol: reach ? 0 : PeakTolerance);
            }
        }

        // ── Rule: an inner voice, in the configured share of phrases, is paired
        //    with the free voice one register rank above or below it — when
        //    that partner does not rest in the phrase and does not itself pair
        //    with this voice (no mutual pairs: the pair is one relationship).
        //    The engine lets the partner decide first in the column.
        private static IEnumerable<VoiceDesignGoal> PairedAdjacentInnerRule(DesignContext c)
        {
            if (c.Options.PairStrength <= 0) yield break;
            var byRank = c.Facts.Voices.ToDictionary(v => v.RegisterRank);
            int maxRank = c.Facts.Voices.Count == 0 ? 0 : c.Facts.Voices.Max(v => v.RegisterRank);
            var made = new List<VoiceDesignGoal>();
            foreach (var v in c.Facts.Voices.OrderBy(v => v.RegisterRank))
            {
                if (v.RegisterRank <= 0 || v.RegisterRank >= maxRank) continue; // inner only
                for (int p = 0; p < c.Facts.PhraseCount; p++)
                {
                    if (Hash(c.Facts.Seed, v.Slot, p, 3) >= c.Options.PairShare) continue;
                    int wantRank = v.RegisterRank + (Hash(c.Facts.Seed, v.Slot, p, 4) < 0.5 ? -1 : 1);
                    if (!byRank.TryGetValue(wantRank, out var partner)) continue;
                    if (c.Facts.Rests.Any(r => r.Slot == partner.Slot && r.Phrase == p)) continue;
                    if (c.Facts.Rests.Any(r => r.Slot == v.Slot && r.Phrase == p)) continue;
                    // Reviewed 2026-10-27: the rule no longer requires the partner
                    // to hold an own-contour goal in the phrase — with the
                    // own-contour kind switched off that silently made no pairs.
                    if (made.Any(g => g.Phrase == p && g.Slot == partner.Slot && g.PartnerSlot == v.Slot)) continue;
                    var goal = new VoiceDesignGoal(v.Slot, p, DesignGoalKind.PairedMotion,
                        c.Options.PairStrength, PartnerSlot: partner.Slot, Interval: c.Options.Interval);
                    made.Add(goal);
                    yield return goal;
                }
            }
        }

        private static double Hash(long seed, int a, int b, int c)
        {
            unchecked
            {
                ulong z = (ulong)seed
                    + 0x9E3779B97F4A7C15UL * (ulong)(a + 1)
                    + 0xBF58476D1CE4E5B9UL * (ulong)(b + 1)
                    + 0x94D049BB133111EBUL * (ulong)(c + 1);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (z >> 11) * (1.0 / (1UL << 53));
            }
        }
    }
}
