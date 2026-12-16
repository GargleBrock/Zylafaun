using System;
using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic;

public static partial class StochasticWordGenerator
{
    /// <summary>
    /// Which hard filter rejected a candidate at a walk step (or, for the scorer, why
    /// an actually-emitted note could never have been produced from the prior context).
    /// Mirrors the <see cref="Walk"/> filter chain one-for-one.
    /// </summary>
    internal enum HardRuleFailure
    {
        Tritone,
        LeapTooWide,
        FifthNonStructural,
        ConsecutiveLeap,
        LeapDebt,
        SeamDebtUnrepayable,
        SeamTooWide,
        SeamTritone,
        SeamLeapWithDebt,
        ConjunctDominance,
        LeapHeal,
        TrailingLeap,
        Unison,
        CellRepeat,
        StackedThirds,
        Mirror,
        MirrorGesture,
        Circling,
        FramedTritone,
        SubfinalOvershoot,
        /// <summary>D279 second amendment: the candidate would extend a collapsed
        /// two-pitch alternation past the recitation-ornament cycling cap
        /// (<see cref="WalkerRecitationParameters.OrnamentAlternationDepthCap"/>).
        /// Not in the never-acceptable set — the authored-material gate applies
        /// the same cap through its own whole-word check on recitation words
        /// (cell words carry D280's own depth cap).</summary>
        OrnamentAlternationDepth,
        /// <summary>Synthetic (scorer only): the actual note lies outside the modal ambitus
        /// pool — the walker draws only from in-ambitus degrees, so it could never emit it.</summary>
        Ambitus,
        /// <summary>Synthetic (scorer only): every candidate was filtered (dead-end) and the
        /// actual note was not the fallback repeat — the walker could never have gone here.</summary>
        DeadEnd,
        /// <summary>D435 sixth amendment (sampling only): the candidate lies above the highest note
        /// drawn for an opening word from the corpus. The likelihood scorer does not know the draw
        /// and never reports it.</summary>
        OpeningCeiling,
    }

    /// <summary>
    /// Result of evaluating one walk step. <see cref="Weights"/> and <see cref="Failures"/>
    /// are indexed in lock-step with the pool (index p ↔ pool[p]); a filtered candidate has
    /// <c>Weights[p] == 0</c> and a non-null <c>Failures[p]</c>. The buffers are owned and
    /// reused by the evaluator — consume them before the next <c>EvaluateStep</c> call.
    /// </summary>
    internal readonly record struct StepEvaluation(
        double[] Weights, double TotalWeight, HardRuleFailure?[] Failures);

    /// <summary>
    /// The single per-step authority shared by generation and analysis. It owns the
    /// walker's replayable running state and computes, for a given position, the legal
    /// candidates + their soft weights — the SAME hard filters and weighting the
    /// <see cref="Walk"/> loop applies. The walker samples the returned distribution; the
    /// <see cref="WalkerLikelihoodScorer"/> looks up an actual note's normalized probability
    /// in it. Nested in <see cref="StochasticWordGenerator"/> so it reuses the private
    /// filter helpers and tuning constants without duplicating them.
    ///
    /// <para><b>Modes.</b> <see cref="EvaluateMode.WalkSampling"/> applies every soft term in
    /// the walker's exact multiplication order (byte-identity guarded by the golden-vector
    /// test). <see cref="EvaluateMode.ScorerNeutralized"/> omits the three target-conditioned
    /// terms (contour bias, target gravity, terminal convergence) and the target
    /// interpolation — used by the scorer, where the target the generator was handed is
    /// unknown. Hard filters are identical in both modes.</para>
    /// </summary>
    internal sealed class WalkStepEvaluator
    {
        internal enum EvaluateMode { WalkSampling, ScorerNeutralized }

        // ── Immutable per-word config ──
        private readonly ModalContract _contract;
        private readonly ImmutableArray<int> _pool;
        private readonly StochasticProfile _profile;
        private readonly int _noteCount;
        private readonly int _conjunctWindow;
        private readonly int _conjunctBudget;
        private readonly int? _midWaypoint;
        private readonly int? _seamAnchor;
        private readonly int? _repercussionDegree;
        private readonly double _repercussionDial;
        private readonly int? _registerCeiling;
        private readonly int? _openingCeiling; // D435 sixth amendment: the opening word never goes above it
        private readonly bool _recitationWord;
        // D524: an ordinary (Body) word may repeat a note by the OrdinaryWords weights.
        private readonly bool _ordinaryWord;
        // D435 fifth amendment: an opening word (Initium) may repeat a note by the Opening weights.
        private readonly bool _openingWord;
        // D574: the last note of the word before, the note two back of this word's second note.
        private readonly int? _previousNote;
        // D443 twenty-first amendment: the degree a settling registral breath holds the line under.
        private readonly int? _crestCeiling;
        private readonly int _effectiveRunMax;
        private readonly EvaluateMode _mode;
        // The resolved knob record (D229): every tuning magnitude the filters and
        // soft terms consult. Default = the historical literals.
        private readonly WalkerParameters _wp;

        // ── Replayable running state (mirrors Walk's loop locals) ──
        private int _lastInterval;
        // Sign of the last MOVING interval — a repetition (forced repercussion,
        // fallback hold, sampled unison) defers rather than clears it, exactly as
        // MelodicGrammarAnalyzer.ContainsFramedTritone's lastDir does. 2026-09-04
        // (audit 2001): the framed-tritone descent clause reads THIS, not
        // _lastInterval, which a repercussion sounding zeroes — that zeroing let a
        // peak-with-pressus escape the frame check the analyzer then flagged.
        private int _lastMovingDir;
        private int _runningMin;
        private int? _bounceOrigin;
        private int _bounceAwayDir;
        private int _leapDebt;
        private bool _intonationEligible;
        private int _tenorSoundings;

        // ── Reused per-step buffers ──
        private readonly double[] _weights;
        private readonly HardRuleFailure?[] _failures;

        public WalkStepEvaluator(
            ModalContract contract,
            ImmutableArray<int> pool,
            StochasticProfile profile,
            int noteCount,
            int conjunctWindow,
            int conjunctBudget,
            int? midWaypoint,
            int initialLeapDebt,
            int? seamAnchor,
            int? repercussionDegree,
            double repercussionDial,
            int? registerCeiling,
            bool recitationWord,
            int startDegree,
            int? previousContourLow,
            EvaluateMode mode,
            WalkerParameters? parameters = null,
            bool ordinaryWord = false,
            bool openingWord = false,
            int? openingCeiling = null,
            int? previousNote = null,
            int? crestCeiling = null)
        {
            _crestCeiling = crestCeiling;
            _previousNote = previousNote;
            _wp = parameters ?? WalkerParameters.Current;
            _ordinaryWord = ordinaryWord;
            _openingWord = openingWord;
            _openingCeiling = openingCeiling;
            _contract = contract;
            _pool = pool;
            _profile = profile;
            _noteCount = noteCount;
            _conjunctWindow = conjunctWindow;
            _conjunctBudget = conjunctBudget;
            _midWaypoint = midWaypoint;
            _seamAnchor = seamAnchor;
            _repercussionDegree = repercussionDegree;
            _repercussionDial = repercussionDial;
            _registerCeiling = registerCeiling;
            _recitationWord = recitationWord;
            _mode = mode;
            _effectiveRunMax = repercussionDial >= 1.0 ? int.MaxValue : _wp.Recitation.RunMax;

            _lastInterval = 0;
            _lastMovingDir = 0;
            _runningMin = previousContourLow ?? startDegree;
            _bounceOrigin = null;
            _bounceAwayDir = 0;
            _leapDebt = initialLeapDebt;
            _intonationEligible = initialLeapDebt > 0 && startDegree == contract.TenorDegree;
            _tenorSoundings = 0;

            _weights = new double[pool.Length];
            _failures = new HardRuleFailure?[pool.Length];
        }

        /// <summary>
        /// The deterministic part of the recitation-forcing predicate (the rng draw stays
        /// with the caller so the dial=1.0 short-circuit draws nothing). When true and the
        /// caller's draw passes, the reciting tone is forced; <see cref="Commit"/> with
        /// <c>wasForcedOrFallback: true</c> records it.
        /// </summary>
        public bool ForcingArmed(int[] degrees, int i)
        {
            int current = degrees[i - 1];
            bool isLast = i == _noteCount - 1;
            if (!(_recitationWord
                && _repercussionDegree is int reciteTone
                && current == reciteTone
                && _repercussionDial > 0.0
                && !(isLast && _seamAnchor is not null)))
                return false;

            // 2026-09-04 (audit 2001): the forcing draw honors the SAME run cap the
            // weighted candidate honors. Before this, forcing chained geometrically
            // (each step another dial draw), so runs of 9+ soundings shipped at
            // dial 0.65 while RunMax — D248's corpus P95 of at-axis run lengths —
            // capped only the sampled path, contradicting the documented contract.
            // Dial 1.0 keeps its ruled meaning (one held recitation, cap lifted)
            // via _effectiveRunMax = int.MaxValue.
            int soundingRun = 1;
            for (int k = i - 1; k > 0 && degrees[k - 1] == current; k--)
                soundingRun++;
            return soundingRun < _effectiveRunMax;
        }

        /// <summary>RNG-free. Builds the legal-candidate weights (and per-candidate failure
        /// reasons) for position <paramref name="i"/> from the current replayed state.</summary>
        public StepEvaluation EvaluateStep(int[] degrees, int i)
        {
            int current = degrees[i - 1];
            bool isLast = i == _noteCount - 1;
            double progress = _noteCount > 1 ? (double)i / (_noteCount - 1) : 1.0;

            int soundingRun = 1;
            for (int k = i - 1; k > 0 && degrees[k - 1] == current; k--)
                soundingRun++;

            bool neutralized = _mode == EvaluateMode.ScorerNeutralized;
            int target = neutralized ? 0 : ComputeTarget(degrees, i, isLast, progress);

            Array.Clear(_weights);
            Array.Clear(_failures);
            double totalWeight = 0;

            for (int p = 0; p < _pool.Length; p++)
            {
                int d = _pool[p];
                int interval = d - current;
                int absInterval = Math.Abs(interval);

                if (_openingCeiling is int openingTop && d > openingTop)
                { _failures[p] = HardRuleFailure.OpeningCeiling; continue; }

                if (_contract.IsTritone(current, d))
                { _failures[p] = HardRuleFailure.Tritone; continue; }

                if (absInterval > _wp.Motion.MaxLeap)
                { _failures[p] = HardRuleFailure.LeapTooWide; continue; }

                if (absInterval == 4 && !_contract.IsStructuralLeapTarget(d))
                { _failures[p] = HardRuleFailure.FifthNonStructural; continue; }

                bool lastWasLeap = Math.Abs(_lastInterval) >= _wp.Motion.LeapThreshold;
                if (lastWasLeap && absInterval >= _wp.Motion.LeapThreshold)
                { _failures[p] = HardRuleFailure.ConsecutiveLeap; continue; }

                if (_leapDebt != 0
                    && (absInterval >= _wp.Motion.LeapThreshold
                        || (absInterval >= 2 && Math.Sign(interval) == Math.Sign(_leapDebt))))
                { _failures[p] = HardRuleFailure.LeapDebt; continue; }

                if (_seamAnchor is int anchorDegree)
                {
                    int prospectiveDebt = AdvanceLeapDebt(_leapDebt, interval, _wp.Motion);
                    int remainingIntervals = _noteCount - 1 - i;
                    if (Math.Abs(prospectiveDebt) > 2 * remainingIntervals)
                    { _failures[p] = HardRuleFailure.SeamDebtUnrepayable; continue; }
                    if (isLast)
                    {
                        int seamAbs = Math.Abs(anchorDegree - d);
                        if (seamAbs > _wp.Motion.MaxLeap)
                        { _failures[p] = HardRuleFailure.SeamTooWide; continue; }
                        if (_contract.IsTritone(d, anchorDegree))
                        { _failures[p] = HardRuleFailure.SeamTritone; continue; }
                        if (seamAbs >= _wp.Motion.LeapThreshold
                            && (prospectiveDebt != 0 || absInterval >= _wp.Motion.LeapThreshold))
                        { _failures[p] = HardRuleFailure.SeamLeapWithDebt; continue; }
                    }
                }

                // D279 first amendment (2026-09-03): the ornament profile FITS THE
                // CORPUS. Where the ruled hard grammar capped the measured shares
                // inside a recitation word's tenor ornament — the conjunct budget
                // refusing a third-return after a third-departure, the period-2
                // wobble bans refusing a repeated neighbor figure — the grammar
                // yields. His overruling, verbatim: "adjusts to fit the corpus. My
                // ruling overruled." Scope: recitation words only, and only the
                // step that leaves the tenor upward or continues from above it.
                bool ornamentExempt = _recitationWord
                    && (current > _contract.TenorDegree
                        || (current == _contract.TenorDegree && d > _contract.TenorDegree));

                if (!ornamentExempt && _conjunctBudget >= 0 && absInterval >= 2
                    && DisjunctCountInWindow(degrees, i, d, _conjunctWindow) > _conjunctBudget)
                { _failures[p] = HardRuleFailure.ConjunctDominance; continue; }

                bool fifthLeap = Math.Abs(_lastInterval) >= _wp.Motion.MaxLeap;
                bool structuralLanding = Mod7(current) == 0 || current == _contract.TenorDegree;
                if (lastWasLeap && (fifthLeap || !structuralLanding))
                {
                    bool contraryStep = absInterval == 1 && Math.Sign(interval) == -Math.Sign(_lastInterval);
                    bool repetition = absInterval == 0;
                    if (!contraryStep && !repetition)
                    { _failures[p] = HardRuleFailure.LeapHeal; continue; }
                }

                if (isLast && absInterval >= _wp.Motion.LeapThreshold
                    && Mod7(d) != 0 && d != _contract.TenorDegree)
                { _failures[p] = HardRuleFailure.TrailingLeap; continue; }

                bool isRepercussion = absInterval == 0
                    && _repercussionDegree is int rd && d == rd
                    && soundingRun < _effectiveRunMax;

                // D524 (2026-11-18): in an ordinary (Body) word a note may repeat the one
                // before it, by its own weight (the last note's apart), up to the run cap;
                // a weight of 0 refuses it. This holds for a word of two notes too, which
                // before took a repeat at the step's weight.
                double ordinaryRepeatWeight = 0;
                if (absInterval == 0 && _ordinaryWord && !isRepercussion)
                {
                    var ow = _wp.OrdinaryWords;
                    ordinaryRepeatWeight = soundingRun < ow.RepeatRunMax
                        ? Math.Max(0, isLast ? ow.LastNoteRepeatWeight : ow.RepeatWeight)
                        : 0;
                    if (ordinaryRepeatWeight <= 0)
                    { _failures[p] = HardRuleFailure.Unison; continue; }
                }
                // D435 fifth amendment (2026-11-22): so may a note in an opening word of three notes
                // or more, by the Opening weights (the corpus's long opening words repeat a note 88%
                // of the time; the walker's, refused, 1.6%). Both weights 0 = refused, as before.
                // D435 seventh amendment (2026-11-22): the word's second note repeating its first
                // takes a weight of its own (the corpus's long opening words do so 43.3% of the
                // time, the walker's at the one weight 22.9%), and the weights are fitted again.
                else if (absInterval == 0 && _openingWord && _noteCount > 2 && !isRepercussion)
                {
                    var op = _wp.Opening;
                    ordinaryRepeatWeight = soundingRun < op.RepeatRunMax
                        ? Math.Max(0, isLast ? op.LastNoteRepeatWeight : i == 1 ? op.SecondNoteRepeatWeight : op.RepeatWeight)
                        : 0;
                    if (ordinaryRepeatWeight <= 0)
                    { _failures[p] = HardRuleFailure.Unison; continue; }
                }
                else if (absInterval == 0 && _noteCount > 2 && !isRepercussion)
                { _failures[p] = HardRuleFailure.Unison; continue; }

                // Period-2 (wobble) bans yield under the D279 first amendment's
                // ornament exemption above; period-3/4 loop bans hold everywhere.
                // D435 sixth amendment: in an opening word a note repeating the one before it inside
                // a run of that one pitch is not a repeated cell (the run cap governs it): the
                // corpus's long opening words sound one pitch four times or more in a row in 9.0% of
                // them, the walker's 0.9% (four of a pitch made a repeated two-note cell).
                bool openingRun = _openingWord && ordinaryRepeatWeight > 0 && _wp.Opening.LongRuns;
                if ((!isRepercussion && !ornamentExempt && !(openingRun && soundingRun >= 3) && WouldRepeatCell(degrees, i, d, 2))
                    || (!(openingRun && soundingRun >= 5) && WouldRepeatCell(degrees, i, d, 3))
                    || (!(openingRun && soundingRun >= 7) && WouldRepeatCell(degrees, i, d, 4))
                    || (absInterval != 0
                        && WouldRepeatCollapsedCell(degrees, i, d, ornamentExempt ? 3 : 2)))
                { _failures[p] = HardRuleFailure.CellRepeat; continue; }

                // D279 second amendment (2026-09-04): the yield above is what lets
                // two-pitch cycling run deep, so the corpus's depth ceiling binds
                // exactly there — a candidate extending a collapsed alternation past
                // the cap is refused. 0 = uncapped (pre-knob recipes).
                int altCap = _wp.Recitation.OrnamentAlternationDepthCap;
                if (ornamentExempt && altCap > 0 && absInterval != 0
                    && CollapsedAlternationDepth(degrees, i, d) > altCap)
                { _failures[p] = HardRuleFailure.OrnamentAlternationDepth; continue; }

                if (absInterval == 2 && Math.Abs(_lastInterval) == 2
                    && Math.Sign(interval) == Math.Sign(_lastInterval)
                    && !(_contract.IsTriadDegree(degrees[i - 2])
                         && _contract.IsTriadDegree(current)
                         && _contract.IsTriadDegree(d)))
                { _failures[p] = HardRuleFailure.StackedThirds; continue; }

                if (WouldCompleteMirror(degrees, i, d)
                    && Mod7(d) != 0 && Mod7(degrees[i - 2]) != 0)
                { _failures[p] = HardRuleFailure.Mirror; continue; }

                if (WouldCompleteMirrorGesture(degrees, i, d))
                { _failures[p] = HardRuleFailure.MirrorGesture; continue; }

                if (i >= 4 && d == degrees[i - 2] && d == degrees[i - 4]
                    && d != _contract.TenorDegree
                    && degrees[i - 3] != d && degrees[i - 1] != d
                    && Math.Abs(degrees[i - 3] - d) <= 2 && Math.Abs(degrees[i - 1] - d) <= 2
                    && Math.Sign(degrees[i - 3] - d) != Math.Sign(degrees[i - 1] - d))
                { _failures[p] = HardRuleFailure.Circling; continue; }

                if (_lastMovingDir > 0 && interval < 0
                    && _contract.IsTritone(_runningMin, current))
                { _failures[p] = HardRuleFailure.FramedTritone; continue; }
                if (interval > 0 && _contract.IsTritone(_runningMin, d)
                    && (interval >= _wp.Motion.LeapThreshold || d >= _pool[^1]))
                { _failures[p] = HardRuleFailure.FramedTritone; continue; }

                if (_recitationWord
                    && _contract.IsSubfinalOvershoot(i >= 2 ? degrees[i - 2] : current, current, d))
                { _failures[p] = HardRuleFailure.SubfinalOvershoot; continue; }

                // ── Soft weighting (WalkSampling: exact order of Walk; every
                //    magnitude from the resolved knob record, D229) ──
                double w = 1.0;

                if (isRepercussion)
                    w *= _wp.Recitation.WeightScale
                        * (_wp.Recitation.WeightBase + _wp.Recitation.WeightDialScale * _repercussionDial);
                else if (ordinaryRepeatWeight > 0)
                    w *= ordinaryRepeatWeight;
                else if (absInterval <= StepwiseMax)
                    w *= _wp.IntervalWeights.Step;
                else if (absInterval <= 2)
                    w *= _wp.IntervalWeights.Third;
                else if (absInterval == 3)
                    w *= _wp.IntervalWeights.Fourth;
                else
                    w *= _wp.IntervalWeights.Fifth;

                if (_bounceOrigin is int bOrigin && absInterval >= 2
                    && Math.Sign(interval) == -_bounceAwayDir
                    && Math.Abs(d - bOrigin) <= 1)
                    w *= BounceWeight(absInterval, _bounceAwayDir, _wp.IntervalWeights);

                // Tenor departure weighting. D279: in a RECITATION word the upward
                // departure takes the corpus-measured ornament profile (one step /
                // a third / wider); every other word kind keeps the single
                // upper-neighbor damping.
                if (current == _contract.TenorDegree && interval > 0 && _recitationWord)
                {
                    w *= interval == 1 ? _wp.Recitation.OrnamentDepartStepWeight
                       : interval == 2 ? _wp.Recitation.OrnamentDepartThirdWeight
                       : _wp.Recitation.OrnamentDepartWideWeight;
                }
                else if (current == _contract.TenorDegree && interval == 1)
                    w *= _wp.Recitation.UpperNeighborAtTenorFactor;

                if (_contract.MutableStepMod7 is int mutable && Mod7(d) == mutable)
                    w *= _wp.Register.MutableDegreeScarcityFactor;

                if (_registerCeiling is int ceiling && d > ceiling)
                    w *= Math.Pow(_wp.Register.TrespassDecay, d - ceiling);

                // D443 twenty-first amendment: a settling registral breath holds the line under
                // a height; each step above it weighs RegistralHoldDecay.
                if (_crestCeiling is int crestCeiling && d > crestCeiling)
                    w *= Math.Pow(_wp.Gravity.RegistralHoldDecay, d - crestCeiling);

                if (_recitationWord && _contract.ModeClass == ModeClass.Authentic
                    && d < _contract.FinalisDegree)
                    w *= Math.Pow(_wp.Register.SubfinalHomingDecay, _contract.FinalisDegree - d);

                int distToTarget = 0;
                if (!neutralized)
                {
                    double targetDir = target > current ? 1.0 : target < current ? -1.0 : 0.0;
                    double effectiveBias = _profile.AscentBias * (1.0 - progress) + targetDir * progress;
                    if (effectiveBias > 0 && interval > 0)
                        w *= 1.0 + effectiveBias * _wp.Gravity.AscentBiasStrength;
                    else if (effectiveBias < 0 && interval < 0)
                        w *= 1.0 + Math.Abs(effectiveBias) * _wp.Gravity.AscentBiasStrength;

                    distToTarget = Math.Abs(d - target);
                    w *= Math.Max(_wp.Gravity.TargetGravityFloor,
                        1.0 - distToTarget * _wp.Gravity.TargetGravitySlope * progress);
                }

                if (lastWasLeap && interval != 0
                    && Math.Sign(interval) != Math.Sign(_lastInterval)
                    && absInterval <= StepwiseMax)
                    w *= _wp.IntervalWeights.LeapCompensationStep;

                if (current > _contract.TenorDegree)
                {
                    if (_recitationWord)
                    {
                        // D279: above the tenor in a RECITATION word, every candidate
                        // falls in one of three classes weighted by the corpus shares —
                        // return exactly TO the tenor, stay above it, or pass below.
                        // Categorical weights: scale cancels in the weighted draw, so
                        // only the ratios act; single-note excursions and the
                        // return-to-tenor obligation follow from them.
                        w *= d == _contract.TenorDegree ? _wp.Recitation.OrnamentReturnToTenorWeight
                           : d > _contract.TenorDegree ? _wp.Recitation.OrnamentStayAboveWeight
                           : _wp.Recitation.OrnamentBelowTenorWeight;
                    }
                    else
                    {
                        if (d <= _contract.TenorDegree) w *= _wp.Register.AboveTenorReturnFactor;
                        else if (d < current) w *= _wp.Register.AboveTenorDescentFactor;
                    }
                }

                if (!neutralized && isLast)
                    w *= Math.Max(_wp.Gravity.FinalNoteGravityFloor,
                        1.0 - distToTarget * _wp.Gravity.FinalNoteGravitySlope);

                // D574: in modes 3, 4, 7 and 8 an F and a B a tritone apart with one note between
                // them, as seldom as the antiphons sing them: the one weight that looks two notes back.
                if (_wp.IntervalWeights.FAndBAsInTheAntiphons)
                    w *= Grammar.FAndBFigures.Weight(_contract.Mode, i >= 2 ? degrees[i - 2] : _previousNote, current, d);

                _weights[p] = w;
                totalWeight += w;
            }

            return new StepEvaluation(_weights, totalWeight, _failures);
        }

        /// <summary>Advances the replayed state after a note is chosen. <paramref name="wasForcedOrFallback"/>
        /// selects the lastInterval=0 bookkeeping (forced repercussion or all-filtered hold);
        /// otherwise the normal post-commit block (leap-debt, intonation discharge, contour
        /// valley, bounce origin). Mirrors the three commit sites in <see cref="Walk"/>.</summary>
        public void Commit(int[] degrees, int i, int chosen, bool wasForcedOrFallback)
        {
            int current = degrees[i - 1];
            degrees[i] = chosen;

            if (wasForcedOrFallback && chosen != current)
            {
                // A forced note that MOVES is a note of the corpus initium figure (D248), the
                // walk's committed prefix; every other forced note repeats the one before it. Its
                // move is tracked as a walked note's is — the last interval and direction, the
                // peak that a fall after a rise confirms, the bounce origin — so the walk that
                // continues from the figure keeps the stacked-thirds and framed-tritone rules
                // across the seam; as corpus material it adds no leap debt. (2026-11-22: kept as
                // a repeat, the figure G-a-c in mode 3 let the walk stack a third onto its last
                // third, c-e, and in mode 1 an apex framed a tritone over the figure's valley:
                // 57 framed tritones and 40 off-triad stacked thirds in 16,000 twelve-note
                // opening walks.)
                int movingInto = _lastMovingDir;
                _lastInterval = chosen - current;
                _lastMovingDir = Math.Sign(_lastInterval);
                _runningMin = movingInto > 0 && chosen < current
                    ? chosen
                    : Math.Min(_runningMin, chosen);
                if (Math.Abs(_lastInterval) >= 2)
                {
                    _bounceOrigin = current;
                    _bounceAwayDir = Math.Sign(_lastInterval);
                }
                return;
            }

            if (wasForcedOrFallback)
            {
                _lastInterval = 0;
                if (_leapDebt > 0 && _intonationEligible && current == _contract.TenorDegree
                    && ++_tenorSoundings >= _wp.Motion.IntonationDischargeSoundings)
                    _leapDebt = 0;
                _runningMin = Math.Min(_runningMin, degrees[i]);
                return;
            }

            int directionInto = _lastInterval;
            // D524: the direction of the last MOVING interval into this note — a repeated
            // note defers it, as MelodicGrammarAnalyzer.ContainsFramedTritone's lastDir does.
            int movingDirectionInto = _lastMovingDir;
            _lastInterval = degrees[i] - current;
            if (_lastInterval != 0)
                _lastMovingDir = Math.Sign(_lastInterval);
            _leapDebt = AdvanceLeapDebt(_leapDebt, _lastInterval, _wp.Motion);

            if (Math.Abs(_lastInterval) >= _wp.Motion.LeapThreshold)
            {
                _intonationEligible = _lastInterval == 4
                    && degrees[i] == _contract.TenorDegree
                    && Mod7(current) == 0;
                _tenorSoundings = 0;
            }
            else if (_leapDebt > 0 && _intonationEligible && degrees[i] == _contract.TenorDegree)
            {
                if (++_tenorSoundings >= _wp.Motion.IntonationDischargeSoundings)
                    _leapDebt = 0;
            }

            // A fall after a rise confirms the note before it as a peak, and the valley is
            // looked for afresh from here. D524 (2026-11-18): the rise is read through a
            // repeated note (C-C-B♭ turns at the C), as the analyzer reads it; before, a
            // repeat zeroed the direction and the peak was missed, so a later apex could
            // frame a tritone over the B♭ the walker never took for a valley.
            _runningMin = movingDirectionInto > 0 && degrees[i] < current
                ? degrees[i]
                : Math.Min(_runningMin, degrees[i]);

            if (Math.Abs(_lastInterval) >= 2)
            {
                _bounceOrigin = current;
                _bounceAwayDir = Math.Sign(_lastInterval);
            }
        }

        private int ComputeTarget(int[] degrees, int i, bool isLast, double progress)
        {
            if (isLast)
                return _profile.TargetDegree;

            if (_midWaypoint is int waypoint)
            {
                int riseIntervals = Math.Min(Math.Abs(waypoint - degrees[0]), _noteCount - 1);
                int approachIntervals = Math.Max(1, (_noteCount - 1) / 4);
                int hoverEnd = Math.Max(riseIntervals, _noteCount - 1 - approachIntervals);

                if (i <= riseIntervals && riseIntervals > 0)
                    return (int)Math.Round(
                        degrees[0] + (double)(waypoint - degrees[0]) * i / riseIntervals);
                if (i <= hoverEnd)
                    return waypoint;
                return (int)Math.Round(
                    waypoint + (double)(_profile.TargetDegree - waypoint)
                        * (i - hoverEnd) / (_noteCount - 1 - hoverEnd));
            }

            return (int)Math.Round(
                _profile.StartDegree + (_profile.TargetDegree - _profile.StartDegree) * progress);
        }
    }
}
