using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The florid organum caller — the first caller WITH TASTE (ruling 2026-07-08,
    // Design, etc/FLORID_ORGANUM_CALLER_DESIGN.md).
    //
    // The governing conception (user): the evaluator is a pure meter — one note
    // + context in, strain out — and it is the CALLER's responsibility to build
    // an intelligent line. So all line intelligence lives HERE: contour, climax,
    // register, figure choice, where melismas belong, and the rhythmic
    // subdivision itself. The technician is consulted note-by-note and never
    // chooses; "can I use it" is this caller's own acceptance policy.
    //
    // Two passes over ONE PHRASE (the pipeline hands the caller one form-tree
    // leaf at a time, so the phrase is the unit of work):
    //   1. SKELETON — for each tenor note, a structural tone at its onset: a
    //      perfect consonance of the medieval table (unison/octave, fourth,
    //      fifth — the fourth admitted by ruling #4), chosen by arch contour
    //      toward a single seeded climax, register kept, stasis avoided, the
    //      phrase-final drawn from {unison, fifth, octave}. Each candidate is
    //      also costed through the evaluator (strong position), so the meter
    //      has veto weight inside the skeleton too.
    //   2. ELABORATION — each structural tone connects to the next with a florid
    //      figure filling the tenor note's span: authored vocabulary (stepwise
    //      run, chained thirds, neighbor circling, cadential turn, held-tone
    //      fallback), density from the per-phrase-position profile, every note
    //      evaluated with an HONEST metric position (sub-onset 0 strong, the
    //      rest weak) plus an exit probe so a figure is costed as a whole — the
    //      treatment grammar identifies a device at its EXIT, so the last note's
    //      license only shows in the following onset's context.
    //
    // Timing: a tenor note's span divides EVENLY among its figure's notes
    // (remainder chronons on the last), approximating unmeasured melismatic
    // organum. The rhythmic modes (measured Notre Dame discant) are Stage 2.
    //
    // Pure: no UI, no blackboard, no asset I/O. Chronons + MIDI pitches.
    // Deterministic for a fixed seed (one seeded RNG drives every choice).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The florid caller's own parameters — line intelligence, NOT evaluator
    /// rules. These are style valuation (the same layer as the rule sliders):
    /// when per-style default profiles are authored, a style's profile covers
    /// both its weight bag and this record. Draft values, user-correctable.
    /// </summary>
    public sealed record FloridProfile(
        int OpeningDensity = 2,      // notes on the phrase's first tenor note
        int PeakDensity = 4,         // ceiling, reached near the climax
        int CadentialDensity = 2,    // the penultimate tenor note (the turn)
        double TolerancePerNote = 0.5, // max acceptable strain per figure note
        double ClimaxEarliest = 0.55,  // climax position range, fraction of phrase
        double ClimaxLatest = 0.75)
    {
        public static FloridProfile Default { get; } = new();
    }

    /// <summary>
    /// A taste-bearing generator producing the melismatic upper (or lower) voice
    /// of florid organum against a sustained-tenor cantus firmus, one phrase per
    /// call. All musical judgment about LEGALITY is deferred to the technician;
    /// all judgment about the LINE is this caller's own.
    /// </summary>
    public sealed class FloridOrganumCaller
    {
        private readonly CounterpointTechnician _technician;
        private readonly FloridProfile _profile;

        public FloridOrganumCaller(CounterpointTechnician technician, FloridProfile? profile = null)
        {
            _technician = technician ?? throw new ArgumentNullException(nameof(technician));
            _profile = profile ?? FloridProfile.Default;
        }

        // Structural consonance vocabulary (medieval table, ruling #4): interval
        // classes measured against the tenor. Interior tones admit the fourth;
        // the phrase-final does not (unison/fifth/octave — ic 0 and 7).
        private static readonly int[] InteriorStructuralIcs = { 0, 5, 7 };
        private static readonly int[] FinalStructuralIcs = { 0, 7 };

        // Skeleton cost shaping: how hard the contour pulls vs. the meter.
        private const double ContourWeightPerSemitone = 0.5;
        private const double StasisPenalty = 3.0;   // third consecutive repetition
        private const double SkeletonLeapPenalty = 0.5; // per semitone past a fifth
        private const double TieBreak = 1e-6;

        /// <summary>
        /// Generate the florid voice for one phrase of <paramref name="given"/>.
        /// Same seam as the engine walkers: deterministic for a fixed
        /// <paramref name="seed"/>; events in absolute chronons tiling each tenor
        /// note's span exactly.
        /// </summary>
        public GenerationOutcome Generate(
            GivenVoice given,
            TextureTopology topology,
            RuleWeights weights,
            ModeContext mode,
            long seed)
        {
            var cf = given.Notes;
            var violations = new List<RuleViolation>();
            if (cf.Count == 0)
                return new GenerationOutcome(new List<VoiceEvent>(), violations);

            // Voice placement — same resolution the other walkers use.
            var freeNode = topology.Voices.FirstOrDefault(v => v.Kind == VoiceKind.Free);
            Ambitus ambitus = freeNode is not null
                ? freeNode.Range
                : _technician.Idiom.AmbitusFor(VoiceKind.Free, mode);
            int ambitusCentre = (ambitus.Lowest + ambitus.Highest) / 2;
            bool freeIsUpper = ambitusCentre >= cf[0].Pitch;

            var rng = new Random(unchecked((int)seed));

            // ── Pass 1: the skeleton ────────────────────────────────────────
            int climaxIndex = ClimaxIndex(cf.Count, rng);
            var skeleton = BuildSkeleton(cf, ambitus, freeIsUpper, mode, weights, climaxIndex, rng);

            // ── Pass 2: the elaboration ─────────────────────────────────────
            var events = new List<VoiceEvent>();
            int? prevFree = null, prevPrevFree = null;

            for (int i = 0; i < cf.Count; i++)
            {
                bool lastTenor = i == cf.Count - 1;
                var span = cf[i];

                IReadOnlyList<int> figure;
                if (lastTenor)
                {
                    // The clausula lands as ONE held tone, co-terminal with the tenor.
                    figure = new[] { skeleton[i] };
                }
                else
                {
                    int n = Density(i, cf.Count, climaxIndex, span.LengthChronons, rng);
                    figure = ChooseFigure(
                        i, n, skeleton, cf, ambitus, freeIsUpper, mode, weights,
                        prevFree, prevPrevFree, rng);
                }

                // Commit: evaluate each note FOR REAL (recording strains), thread
                // the free-line memory, and emit the subdivided events.
                CommitFigure(
                    figure, i, cf, span, freeIsUpper, mode, weights,
                    ref prevFree, ref prevPrevFree, events, violations);
            }

            return new GenerationOutcome(events, violations);
        }

        // ─────────────────────────── Pass 1: skeleton ───────────────────────

        /// <summary>The seeded climax position: a single peak in roughly the
        /// second half of the phrase (profile range), never the final.</summary>
        private int ClimaxIndex(int count, Random rng)
        {
            if (count <= 2) return 0;
            double t = _profile.ClimaxEarliest
                       + rng.NextDouble() * (_profile.ClimaxLatest - _profile.ClimaxEarliest);
            return Math.Clamp((int)Math.Round(t * (count - 1)), 1, count - 2);
        }

        /// <summary>
        /// One structural tone per tenor note: candidates are the ambitus pitches
        /// forming a structural interval class with the tenor; cost = distance
        /// from the arch-contour target + stasis + skeleton-leap + the meter's
        /// strain at that (strong) onset. Whole-line intelligence lives here.
        /// </summary>
        private int[] BuildSkeleton(
            IReadOnlyList<VoiceEvent> cf, Ambitus ambitus, bool freeIsUpper,
            ModeContext mode, RuleWeights weights, int climaxIndex, Random rng)
        {
            var skeleton = new int[cf.Count];

            for (int i = 0; i < cf.Count; i++)
            {
                bool last = i == cf.Count - 1;
                var allowedIcs = last ? FinalStructuralIcs : InteriorStructuralIcs;
                double target = ContourTarget(i, cf.Count, climaxIndex, ambitus);

                double bestCost = double.PositiveInfinity;
                int bestPitch = ambitus.Lowest;

                for (int p = ambitus.Lowest; p <= ambitus.Highest; p++)
                {
                    int ic = ((Math.Abs(p - cf[i].Pitch) % 12) + 12) % 12;
                    if (Array.IndexOf(allowedIcs, ic) < 0) continue;
                    if (!mode.IsInMode(p)) continue; // structural tones are diatonic

                    double cost = Math.Abs(p - target) * ContourWeightPerSemitone;

                    // Stasis: a third consecutive repetition of the same tone.
                    if (i >= 2 && skeleton[i - 1] == p && skeleton[i - 2] == p)
                        cost += StasisPenalty;

                    // Skeleton smoothness: charge leaps past a fifth between
                    // consecutive structural tones.
                    if (i >= 1)
                    {
                        int leap = Math.Abs(p - skeleton[i - 1]);
                        if (leap > 7) cost += SkeletonLeapPenalty * (leap - 7);
                    }

                    // The meter's veto weight (strong position, honest flags).
                    var ctx = new CandidateContext(
                        CfPitch: cf[i].Pitch,
                        CandidatePitch: p,
                        PrevCfPitch: i > 0 ? cf[i - 1].Pitch : null,
                        PrevFreePitch: i > 0 ? skeleton[i - 1] : null,
                        FreeIsUpper: freeIsUpper,
                        IsFirst: i == 0,
                        IsLast: last,
                        IsPenultimate: i == cf.Count - 2,
                        Mode: mode,
                        IsStrongPosition: true,
                        PrevPrevFreePitch: i > 1 ? skeleton[i - 2] : null,
                        NextCfPitch: i + 1 < cf.Count ? cf[i + 1].Pitch : null);
                    cost += _technician.Assess(in ctx, weights).TotalPenalty;

                    cost += rng.NextDouble() * TieBreak;
                    if (cost < bestCost) { bestCost = cost; bestPitch = p; }
                }

                skeleton[i] = bestPitch;
            }

            return skeleton;
        }

        /// <summary>The arch contour: a triangular rise from the opening to the
        /// climax, then a fall into the cadence, mapped into the ambitus.</summary>
        private static double ContourTarget(int i, int count, int climaxIndex, Ambitus ambitus)
        {
            double level;
            if (count <= 1 || climaxIndex <= 0)
                level = 0.5;
            else if (i <= climaxIndex)
                level = 0.40 + 0.55 * ((double)i / climaxIndex);
            else
                level = 0.95 - 0.75 * ((double)(i - climaxIndex) / (count - 1 - climaxIndex));
            return ambitus.Lowest + level * (ambitus.Highest - ambitus.Lowest);
        }

        // ─────────────────────────── Pass 2: elaboration ────────────────────

        /// <summary>Notes on tenor note <paramref name="i"/>: the profile's density
        /// by phrase position (opening / peak near the climax / cadential), ±1
        /// seed jitter, capped by the peak and the span itself.</summary>
        private int Density(int i, int count, int climaxIndex, long spanChronons, Random rng)
        {
            int baseline;
            if (i == 0) baseline = _profile.OpeningDensity;
            else if (i == count - 2) baseline = _profile.CadentialDensity;
            else
            {
                double activity = 1.0 - Math.Abs(i - climaxIndex) / Math.Max(1.0, count);
                baseline = 2 + (int)Math.Round(activity * (_profile.PeakDensity - 2));
            }

            int jitter = rng.Next(3) - 1; // -1, 0, +1
            int n = Math.Clamp(baseline + jitter, 1, _profile.PeakDensity);
            if (spanChronons < n) n = (int)Math.Max(1, spanChronons); // degenerate tiny spans
            return n;
        }

        /// <summary>
        /// Propose candidate figures in preference order (cadential turn forced
        /// at the penultimate; otherwise a seed-shuffled draw from the authored
        /// vocabulary), cost each whole through the evaluator, and take the first
        /// whose per-note strain the caller can afford. The held structural tone
        /// is the always-available fallback, so generation never wedges.
        /// </summary>
        private IReadOnlyList<int> ChooseFigure(
            int i, int n, int[] skeleton, IReadOnlyList<VoiceEvent> cf,
            Ambitus ambitus, bool freeIsUpper, ModeContext mode, RuleWeights weights,
            int? prevFree, int? prevPrevFree, Random rng)
        {
            int start = skeleton[i];
            int target = skeleton[i + 1];
            bool penultimate = i == cf.Count - 2;

            var candidates = new List<IReadOnlyList<int>?>();
            if (n <= 1)
            {
                candidates.Add(new[] { start });
            }
            else if (penultimate)
            {
                candidates.Add(CadentialTurn(start, target, n, mode, ambitus, rng));
                candidates.Add(RunToward(start, target, n, mode, ambitus));
                candidates.Add(NeighborCircle(start, n, mode, ambitus, rng));
            }
            else
            {
                var builders = new List<Func<IReadOnlyList<int>?>>
                {
                    () => RunToward(start, target, n, mode, ambitus),
                    () => ChainedThirds(start, target, n, mode, ambitus),
                    () => NeighborCircle(start, n, mode, ambitus, rng),
                };
                Shuffle(builders, rng);
                foreach (var build in builders) candidates.Add(build());
            }
            candidates.Add(new[] { start }); // held-tone fallback, always last

            IReadOnlyList<int>? best = null;
            foreach (var figure in candidates)
            {
                if (figure is null) continue;
                double strain = CostFigure(
                    figure, i, cf, target, freeIsUpper, mode, weights, prevFree, prevPrevFree);
                if (strain <= _profile.TolerancePerNote * (figure.Count + 1))
                {
                    best = figure;
                    break;
                }
                best ??= figure; // remember the first buildable one in case nothing passes
            }

            // Nothing affordable: the bare structural tone (never null — added above).
            return best ?? new[] { start };
        }

        /// <summary>
        /// The whole-figure cost: each note evaluated in sequence with honest
        /// metric flags, PLUS an exit probe at the NEXT structural onset — the
        /// treatment grammar charges a weak dissonance's license at its exit, so
        /// the figure's last note is only fully priced by the onset after it.
        /// The probe is costed, never recorded (that onset commits later).
        /// </summary>
        private double CostFigure(
            IReadOnlyList<int> figure, int i, IReadOnlyList<VoiceEvent> cf, int target,
            bool freeIsUpper, ModeContext mode, RuleWeights weights,
            int? prevFree, int? prevPrevFree)
        {
            double total = 0;
            int? pf = prevFree, ppf = prevPrevFree;

            for (int j = 0; j < figure.Count; j++)
            {
                var ctx = NoteContext(figure[j], j, figure.Count, i, cf, freeIsUpper, mode, pf, ppf);
                total += _technician.Assess(in ctx, weights).TotalPenalty;
                ppf = pf; pf = figure[j];
            }

            // Exit probe: the next structural tone in its own (strong) context.
            var probe = new CandidateContext(
                CfPitch: cf[i + 1].Pitch,
                CandidatePitch: target,
                PrevCfPitch: cf[i].Pitch,
                PrevFreePitch: pf,
                FreeIsUpper: freeIsUpper,
                IsFirst: false,
                IsLast: i + 1 == cf.Count - 1,
                IsPenultimate: i + 1 == cf.Count - 2,
                Mode: mode,
                IsStrongPosition: true,
                PrevPrevFreePitch: ppf,
                NextCfPitch: i + 2 < cf.Count ? cf[i + 2].Pitch : null);
            total += _technician.Assess(in probe, weights).TotalPenalty;

            return total;
        }

        /// <summary>Evaluate the chosen figure for real — recording its strains —
        /// and emit its events, subdividing the tenor span evenly (remainder on
        /// the last note so the tiling is exact).</summary>
        private void CommitFigure(
            IReadOnlyList<int> figure, int i, IReadOnlyList<VoiceEvent> cf, VoiceEvent span,
            bool freeIsUpper, ModeContext mode, RuleWeights weights,
            ref int? prevFree, ref int? prevPrevFree,
            List<VoiceEvent> events, List<RuleViolation> violations)
        {
            int n = figure.Count;
            long sub = span.LengthChronons / n;

            for (int j = 0; j < n; j++)
            {
                var ctx = NoteContext(figure[j], j, n, i, cf, freeIsUpper, mode, prevFree, prevPrevFree);
                var verdict = _technician.Assess(in ctx, weights);
                foreach (var v in verdict.Violations)
                    violations.Add(v with { AtIndex = i });

                long start = span.StartChronons + j * sub;
                long length = j == n - 1 ? span.LengthChronons - (n - 1) * sub : sub;
                events.Add(new VoiceEvent(start, length, figure[j]));

                prevPrevFree = prevFree;
                prevFree = figure[j];
            }
        }

        /// <summary>One elaboration note's honest context: sub-onset 0 is the
        /// strong (tenor-onset) position, the rest weak; the previous CF onset is
        /// the previous tenor note only at the figure's first note (within a
        /// figure the tenor holds, so motion against it is oblique); the
        /// penultimate flag sits on the last note before the phrase-final tone.</summary>
        private static CandidateContext NoteContext(
            int pitch, int j, int figureLen, int i, IReadOnlyList<VoiceEvent> cf,
            bool freeIsUpper, ModeContext mode, int? prevFree, int? prevPrevFree)
        {
            bool lastTenor = i == cf.Count - 1;
            return new CandidateContext(
                CfPitch: cf[i].Pitch,
                CandidatePitch: pitch,
                PrevCfPitch: j == 0 ? (i > 0 ? cf[i - 1].Pitch : null) : cf[i].Pitch,
                PrevFreePitch: prevFree,
                FreeIsUpper: freeIsUpper,
                IsFirst: i == 0 && j == 0,
                IsLast: lastTenor && j == figureLen - 1,
                IsPenultimate: i == cf.Count - 2 && j == figureLen - 1,
                Mode: mode,
                IsStrongPosition: j == 0,
                PrevPrevFreePitch: prevPrevFree,
                // Next onset within a figure stays over the same tenor note; the
                // figure's last note moves on to the next structural tenor.
                NextCfPitch: j < figureLen - 1
                    ? cf[i].Pitch
                    : (i + 1 < cf.Count ? cf[i + 1].Pitch : null));
        }

        // ───────────────────── The authored figure vocabulary ────────────────
        // Shape contracts echo the chant cell-elaborator's proven contract:
        // a figure opens ON its structural tone and heads for the next one.
        // A builder returns null when it cannot stay inside the ambitus.

        /// <summary>Stepwise run: in-mode steps from the structural tone toward
        /// the target. The gap-filling workhorse of the melisma.</summary>
        private static IReadOnlyList<int>? RunToward(
            int start, int target, int n, ModeContext mode, Ambitus ambitus)
        {
            int dir = Math.Sign(target - start);
            if (dir == 0) return null; // static structural motion: circling suits better

            var figure = new int[n];
            figure[0] = start;
            for (int j = 1; j < n; j++)
            {
                figure[j] = StepInMode(figure[j - 1], dir, mode);
                if (figure[j] < ambitus.Lowest || figure[j] > ambitus.Highest) return null;
            }
            return figure;
        }

        /// <summary>Chained thirds: alternating third-leap and step toward the
        /// target — at most one third per pair, echoing the cell contract.</summary>
        private static IReadOnlyList<int>? ChainedThirds(
            int start, int target, int n, ModeContext mode, Ambitus ambitus)
        {
            int dir = Math.Sign(target - start);
            if (dir == 0 || n < 3) return null; // needs room for leap + recovery

            var figure = new int[n];
            figure[0] = start;
            for (int j = 1; j < n; j++)
            {
                figure[j] = j % 2 == 1
                    ? ThirdInMode(figure[j - 1], dir, mode)
                    : StepInMode(figure[j - 1], dir, mode);
                if (figure[j] < ambitus.Lowest || figure[j] > ambitus.Highest) return null;
            }
            return figure;
        }

        /// <summary>Neighbor circling: depart a step (upper or lower first, by
        /// seed), return, alternate. Suits static or near-static structural motion.</summary>
        private static IReadOnlyList<int>? NeighborCircle(
            int start, int n, ModeContext mode, Ambitus ambitus, Random rng)
        {
            int firstDir = rng.Next(2) == 0 ? 1 : -1;
            var figure = new int[n];
            figure[0] = start;
            for (int j = 1; j < n; j++)
            {
                // Odd sub-onsets step away (alternating sides), even ones return.
                figure[j] = j % 2 == 1
                    ? StepInMode(start, (j / 2) % 2 == 0 ? firstDir : -firstDir, mode)
                    : start;
                if (figure[j] < ambitus.Lowest || figure[j] > ambitus.Highest) return null;
            }
            return figure;
        }

        /// <summary>The cadential turn: the penultimate figure ends one in-mode
        /// step from the phrase-final tone, so the clausula's stepwise approach
        /// is built into the line (the approach side nearer the start wins).</summary>
        private static IReadOnlyList<int>? CadentialTurn(
            int start, int target, int n, ModeContext mode, Ambitus ambitus, Random rng)
        {
            int above = StepInMode(target, +1, mode);
            int below = StepInMode(target, -1, mode);
            int approach = Math.Abs(above - start) <= Math.Abs(below - start) ? above : below;
            int other = approach == above ? below : above;

            var figure = new int[n];
            figure[0] = start;
            if (n == 2)
            {
                figure[1] = approach;
            }
            else
            {
                // start … (circle the final) … approach: e.g. start, other, approach.
                for (int j = 1; j < n - 1; j++)
                    figure[j] = j % 2 == 1 ? other : target;
                figure[n - 1] = approach;
            }

            foreach (int p in figure)
                if (p < ambitus.Lowest || p > ambitus.Highest) return null;
            return figure;
        }

        // ─────────────────────────── Diatonic helpers ────────────────────────

        /// <summary>The next in-mode pitch a step away in <paramref name="dir"/>:
        /// semitone first, else whole tone (a 7-note mode always answers).</summary>
        private static int StepInMode(int pitch, int dir, ModeContext mode)
        {
            int one = pitch + dir;
            if (mode.IsInMode(one)) return one;
            int two = pitch + 2 * dir;
            return mode.IsInMode(two) ? two : one;
        }

        /// <summary>The next in-mode pitch a third away in <paramref name="dir"/>.</summary>
        private static int ThirdInMode(int pitch, int dir, ModeContext mode)
        {
            int minor = pitch + 3 * dir;
            if (mode.IsInMode(minor)) return minor;
            int major = pitch + 4 * dir;
            return mode.IsInMode(major) ? major : minor;
        }

        private static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
