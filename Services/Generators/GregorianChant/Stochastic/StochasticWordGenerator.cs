using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic;

/// <summary>
/// Constrained stochastic walker that generates word-level melodic gestures
/// (degree sequences in scale degrees relative to the modal finalis: finalis = 0,
/// each ascending scale step = +1, octave = +7).
///
/// <para>The generator builds a scale degree pool from the modal ambitus via
/// <see cref="DiatonicPitchPool"/>, determines segment-appropriate behavior via
/// <see cref="StochasticProfile"/>, then walks note-by-note using weighted random
/// selection with per-step hard constraint filtering and soft preference weighting.</para>
///
/// <para><b>Hard constraints</b> (per-note, guaranteed):</para>
/// <list type="bullet">
///   <item>Tritone prohibition — semitone-count check (6 semitones) via
///     <see cref="ModalContract.IsTritone"/>: F–B♮ in Deuterus, E–B♭ in the
///     B♭ modes (ISS-045)</item>
///   <item>Consecutive same-direction leaps ≥ 3 scale degrees — forbidden</item>
///   <item>Ambitus containment — all pitches within the modal ambitus (via pool)</item>
/// </list>
///
/// <para><b>Soft preferences</b> (weighted, probabilistic):</para>
/// <list type="bullet">
///   <item>Stepwise motion — strongly favored (3× weight for |interval| ≤ 1)</item>
///   <item>Contour bias — segment-appropriate directional tendency</item>
///   <item>Target gravity — progressive convergence toward target pitch</item>
///   <item>Leap compensation — opposite-direction step after leaps</item>
///   <item>Trespass decay — pull back toward tenor after exceeding it</item>
/// </list>
///
/// <para>The walker produces individual word-level gestures. Phrase assembly from
/// multiple words is handled by higher-level orchestration.</para>
/// </summary>
/// <summary>
/// Runtime knob for the stochastic walker's conjunct-dominance constraint
/// (ISS-040). <see cref="Dial"/> is a single [0,1] control over how strongly the
/// walker resists thirds: <b>0 = no constraint</b> (thirds free — the loosest,
/// densest setting), <b>1 = maximally constrained</b> (most stepwise / chant-like).
/// Intermediate values interpolate *stochastically* between the discrete regimes in
/// <c>StochasticWordGenerator.ConjunctRegimes</c>, so the aggregate third-density
/// tracks the dial smoothly across many words.
///
/// <para>Default is 1 (maximally constrained / chant-like) so generation is conjunct
/// out of the box; dial down toward 0 for denser, more triadic lines.</para>
///
/// <para>Part of generation "settings": same seed + same Dial reproduces identically
/// (the regime draw comes from the seeded word stream). Static so the value can be
/// surfaced to a UI slider without threading it through every call site, mirroring
/// <c>PseudoMetricRhythmAllocator.Parameters</c> / <c>ObligationBiasParameters</c>.</para>
/// </summary>
public static class ConjunctDominanceParameters
{
    private static double _dial = 1.0;

    /// <summary>
    /// Conjunct-dominance dial in [0,1]; clamped on set. 0 = no constraint (loosest),
    /// 1 = maximally constrained (most stepwise). Default 1.
    /// </summary>
    public static double Dial
    {
        get => _dial;
        set => _dial = Math.Clamp(value, 0.0, 1.0);
    }
}

/// <summary>
/// Process-global tuning for the walker's REPERCUSSION licensing (2026-06-11,
/// tessitura/centricity work; user obs on Verse 01: a lovely but directional,
/// through-composed line where chant is centric and iterative). <see cref="Dial"/>
/// is a single [0,1] control over recitation by repeated notes on the reciting
/// tone — the strophic neumes that the walker's blanket unison ban had outlawed.
///
/// <para><b>Reinterpreted 2026-06-18 (tenor-share quick test):</b> the dial is now
/// the TENOR FRACTION of a Sustained word — the per-note probability that the line
/// simply sounds the reciting tone. Because a Sustained word starts ON the tenor
/// (its profile StartDegree), forcing repeats it, so the dial reads as the share of
/// the word spent reciting: <b>0 = no repercussion</b> (the old behavior,
/// byte-identical walks), <b>1 = every note is the tenor</b> (a literal drone on the
/// reciting tone). Values between scale recitation toward that drone. At dial 1.0 the
/// tristropha run cap is lifted (the whole word is one held recitation); at lower
/// dials runs still cap at <c>StochasticWordGenerator.RepercussionRunMax</c> so
/// recitation articulates. Licensed only on the reciting tone of Sustained-category
/// words — openings, cadences, and every other kind keep the unison ban.</para>
///
/// <para>On the STOCHASTIC path the dial is this forcing probability. On the
/// CENTONIZATION path the same dial becomes a SELECTION criterion
/// (<see cref="Centonization.CentoSelectionContext.DesiredTenorShare"/>): a recitation
/// slot is filled by authentic fragments whose reciting-tone share matches the dial —
/// and, when no single fragment covers a long recitation, by a concatenation of
/// fragments that spends the tenor-note budget across the pieces (see
/// <c>DefaultMelodicSegmentBehavior</c>). So the dial holds across both paths while each
/// fragment keeps its own authentic contour; it does not deform centonized material.</para>
///
/// <para>Default is <see cref="Default"/> = 0.65 (clearly reciting but articulated —
/// the corpus-rich band the cento search lands in; raise toward 1.0 for a drone, lower
/// toward the 0.30 grammar floor for sparse recitation). Same seed + same Dial reproduces
/// identically; the dial is captured into <c>ChantGenerationRecipe</c> like the conjunct
/// dial. Static for the same UI-slider reason as
/// <see cref="ConjunctDominanceParameters"/>.</para>
/// </summary>
public static class RepercussionParameters
{
    /// <summary>
    /// Default tenor fraction: CORPUS-MEASURED 0.56 (D248, 2026-08-26 — the median
    /// axis share within corpus recitation spans, 55.6%; per-mode values clustered
    /// 0.50–0.625, so the global value lands per his 3b. The pre-D248 hand value,
    /// set 2026-06-18, was 0.65). Single source of truth for the suite-default dial;
    /// the suite node and the unit/suite dialogs initialize from here so the value
    /// never drifts.
    /// </summary>
    public const double Default = 0.56;

    private static double _dial = Default;

    /// <summary>
    /// Repercussion dial in [0,1]; clamped on set. Tenor fraction of a Sustained
    /// word: 0 = no repercussion (the pre-2026-06-11 unison ban), 1 = every note is
    /// the reciting tone (drone). Default <see cref="Default"/> (0.65).
    /// </summary>
    public static double Dial
    {
        get => _dial;
        set => _dial = Math.Clamp(value, 0.0, 1.0);
    }
}

public static partial class StochasticWordGenerator
{
    /// <summary>Leap threshold: a third (±2 scale degrees) is stepwise; ±3 (a fourth) is a leap.</summary>
    internal const int LeapThreshold = 3;

    /// <summary>Maximum interval considered stepwise motion (±1 scale degree).</summary>
    private const int StepwiseMax = 1;

    /// <summary>
    /// Cap on consecutive soundings of the same pitch under the repercussion
    /// license at INTERMEDIATE dial values, so mid-dial recitation articulates
    /// rather than drones. Since 2026-09-04 (audit 2001) it binds BOTH paths —
    /// the weighted repercussion candidate AND the forcing draw (which formerly
    /// chained past it geometrically, shipping 9-sounding runs). At
    /// <see cref="RepercussionParameters.Dial"/> == 1.0 the cap is lifted entirely
    /// (the dial means "every note is the tenor" — one held recitation); see
    /// <see cref="WalkStepEvaluator.ForcingArmed"/>.
    /// </summary>
    internal const int RepercussionRunMax = 3;  // D248: corpus P95 of at-axis run lengths (hand was 6)

    /// <summary>
    /// Damping applied to the move from the tenor up to its UPPER neighbor
    /// (2026-06-11, neighbor economy): chant's hover prefers the lower neighbor
    /// (A–G–A); the degree above the tenor is an inflection, not an equal
    /// partner. Symmetric neighbor weights were inflating B♭ to near-tenor
    /// frequency (~19% of all notes in the Verse batch).
    /// </summary>
    internal const double UpperNeighborAtTenorFactor = 0.5;

    /// <summary>
    /// Scarcity damping for candidates landing ON the mode's mutable B-step
    /// (<see cref="Modal.ModalContract.MutableStepMod7"/>): structural traffic
    /// through B♭ dilutes the modal profile toward an Aeolian cast. Null for
    /// Deuterus, where B is diatonic and undamped.
    /// </summary>
    internal const double MutableDegreeScarcityFactor = 0.6;

    /// <summary>
    /// Per-degree decay applied above a word's register license
    /// (2026-06-11, phrase-type register licensing): candidates beyond the
    /// licensed ceiling decay geometrically — a soft homing force, never a
    /// hard wall, so anchored/obligated walks cannot dead-end.
    /// </summary>
    internal const double RegisterTrespassDecay = 0.35;

    /// <summary>
    /// Per-degree homing decay applied BELOW the finalis in a recitation
    /// (Sustained) word in the authentic modes (ISS-053, the sub-final overshoot
    /// floor): a recitation hovers at/above the tenor, so candidates under the
    /// final are softly pulled back up toward the recitation register, the
    /// downward mirror of <see cref="RegisterTrespassDecay"/>. A nudge, never a
    /// wall — the hard sub-final-overshoot filter forbids the leap-driven plunge
    /// outright, while this gently discourages stepwise wandering below the final;
    /// the rare licensed dip survives. Plagal recitation (final mid-ambitus) is
    /// untouched.
    /// </summary>
    internal const double SubfinalHomingDecay = 0.5;

    /// <summary>
    /// Leap debt (2026-06-10, user obs melody-3 m44: a fifth "compensated" by a
    /// single step, then another fifth in close proximity). A leap incurs a DEBT of
    /// contrary conjunct recovery proportional to its size: a fifth (or wider —
    /// unreachable, the ceiling is a fifth) demands THREE scale degrees of contrary
    /// recovery, a fourth the single degree the original heal contract required.
    /// Contrary steps repay 1, contrary thirds repay 2; repetition and
    /// same-direction steps defer. While any debt is outstanding no further leap is
    /// permitted in either direction, so two fifths can never sit a lone step apart.
    /// </summary>
    internal const int FifthLeapDebt = 1;  // D248: corpus median contrary-step recovery after a fifth is 1.0 (hand was 3)
    internal const int FourthLeapDebt = 1; // D248: matches the corpus median — unchanged

    /// <summary>
    /// Targeted discharge (2026-06-10, user decision): the ascending structural
    /// fifth FINAL→TENOR — the canonical intonation — is the one leap whose
    /// compensation is dwelling, not descent. While its debt is outstanding, each
    /// subsequent sounding OF the tenor (beyond the leap's own arrival) counts as a
    /// repercussion; after this many, the remaining debt clears. Recitation on the
    /// reciting tone is itself the stabilization. Applies only to the +4 fifth from
    /// a final-class degree (mod-7 == 0) onto the tenor; every other leap repays
    /// the ordinary way.
    /// </summary>
    internal const int IntonationDischargeSoundings = 2;

    /// <summary>Signed debt incurred by a leap: sign = direction, magnitude = degrees to repay.</summary>
    private static int DebtForLeap(int interval, WalkerMotionParameters m)
        => Math.Sign(interval) * (Math.Abs(interval) >= 4 ? m.FifthLeapDebt : m.FourthLeapDebt);

    /// <summary>
    /// Advances the leap-debt automaton by one interval: a new leap (≥ a fourth)
    /// sets/replaces the debt; contrary conjunct motion repays its own size;
    /// repetition and same-direction steps defer (no change).
    /// </summary>
    private static int AdvanceLeapDebt(int debt, int interval, WalkerMotionParameters m)
    {
        int abs = Math.Abs(interval);
        if (abs >= m.LeapThreshold)
            return DebtForLeap(interval, m);
        if (interval != 0 && debt != 0 && Math.Sign(interval) == -Math.Sign(debt))
            return Math.Sign(debt) * Math.Max(0, Math.Abs(debt) - abs);
        return debt;
    }

    /// <summary>
    /// Hard single-interval ceiling: ±4 scale degrees (a fifth) is the largest leap the
    /// walker may take. This enforces the grammar's <c>LEAP-MAX-01</c> hard rule at the
    /// generator (a sixth or wider is rejected, never merely down-weighted) — the source
    /// of the cadence-approach sixths/sevenths/octaves the grammar audit flagged
    /// (ISS-040). The fifth itself remains permitted but is left to the existing soft
    /// discouragement, mirroring the analyzer's treatment of the fifth as a gated
    /// (Review) interval rather than a Hard violation.
    /// </summary>
    internal const int MaxLeap = 4;

    // Conjunct-dominance regime notes (the table itself is WalkerMotionParameters.ConjunctRegimes, D229):
    // Conjunct-dominance regimes (Option B), ordered from LOOSEST to STRICTEST so they
    // align with the <see cref="ConjunctDominanceParameters.Dial"/>: dial 0 → the first
    // (no constraint), dial 1 → the last (most stepwise). Each is <c>(window, budget)</c>:
    // within any span of <c>window</c> consecutive intervals at most <c>budget</c> may be
    // disjunct (a third or larger); <c>budget &lt; 0</c> means "no constraint". The dial
    // interpolates stochastically across none → (4,2) → (3,1) → (4,1) (see
    // <see cref="SelectConjunctRegime"/>). Measured pure-walker conjunct ratios at the
    // endpoints: dial 0 ≈ 63% stepwise / 27% thirds (soft-preference floor only);
    // dial 1 ≈ 79% stepwise / 15% thirds (chant-like).
    // The table itself lives on <see cref="WalkerMotionParameters.ConjunctRegimes"/>
    // (D229); the defaults there are the historical none → (4,2) → (3,1) → (4,1).
    // </summary>
    internal const int MaxRetries = 10;

    /// <summary>D435 sixth amendment: how many times the tries an opening word with a highest note
    /// drawn from the corpus has.</summary>
    internal const int OpeningShapeTriesFactor = 3;

    /// <summary>
    /// Generates a degree sequence for a single word-level melodic gesture.
    /// </summary>
    /// <param name="mode">Chant mode (1–8).</param>
    /// <param name="segmentKind">Melodic segment kind driving behavioral profile.</param>
    /// <param name="texture">Texture state controlling note density.</param>
    /// <param name="obligationState">
    /// Optional obligation state for post-hoc validation via <see cref="ObligationScorer"/>.
    /// When null, the generated sequence is accepted without scorer validation (per-note
    /// hard rules still apply). When provided, invalid sequences are retried.
    /// </param>
    /// <param name="targetDegreeCount">
    /// Desired note count. Zero means "derive from texture and segment profile."
    /// </param>
    /// <param name="rng">Random source. Use a seeded instance for deterministic output.</param>
    /// <returns>
    /// Degree sequence (scale degrees relative to finalis). Falls back to a single
    /// finalis note if all retry attempts fail.
    /// </returns>
    public static ImmutableArray<int> Generate(
        int mode,
        MelodicSegmentKind segmentKind,
        TextureState texture,
        ObligationState? obligationState,
        int targetDegreeCount,
        Random rng,
        int? endAnchorDegree = null,
        int? previousTailDegree = null,
        int previousTailLeapDebt = 0,
        int? registerCeilingDegree = null,
        int? previousContourLowDegree = null,
        PhraseRealizationContract? phraseContract = null,
        RegistralBreathDrive? registralBreath = null,
        WalkerParameters? parameters = null,
        int? previousTailMove = null,
        bool joinFromCorpus = false,
        MelodicSegmentKind? nextWordKind = null,
        int? startDegree = null)
    {
        // D229: every tunable number comes from the resolved parameter record — the
        // explicit argument when given, else the ambient scope (suite → unit → phrase
        // resolved), else Default, which is the historical literals exactly.
        var wp = parameters ?? WalkerParameters.Current;

        var contract = ModalContract.Get(mode);
        var pool = DiatonicPitchPool.Build(mode);
        var profile = StochasticProfile.ForSegment(segmentKind, texture, contract);

        // ISS-071 Stage 3a — let the fine phrase type's BEHAVIOR drive the directional
        // bias (Ascent/Descent/Progressive/…), generalising the historical Opening-only
        // ascent to every trajectory behavior (always, since D463 removed the Fine contour
        // gate; null only for callers outside the phrase pipeline). Non-trajectory manners
        // leave the profile unchanged.
        if (phraseContract is not null)
            profile = profile.WithContourContract(phraseContract);

        // ISS-070 Stage 6 — the registral arsis/thesis breath modulates the walk's
        // directional lean, LAYERED within the phrase type's window (the type owns the
        // endpoints, the breath shapes the path — ArsisThesis_DimensionalDials.md §13). The
        // single TypeBreathResolver seam is the one place the layering lives, so the
        // Layered⇄Merged reversal is a one-argument change. Reached only when the contour
        // gate is on (the caller passes null otherwise) AND a non-neutral breath is authored;
        // an inert breath is an exact no-op, so the walk is byte-identical. (Stage 6 consumes
        // only the ascent lean; the crest/apex coordination is Stage 7.)
        if (phraseContract is not null && registralBreath is { } breath && !breath.IsNeutral)
        {
            var steering = TypeBreathResolver.Resolve(
                TypeBreathResolver.FromType(phraseContract, profile.AscentBias),
                breath, TypeBreathMode.Layered);
            profile = profile with { AscentBias = steering.AscentBias };
        }

        // The profile's own functional target, captured BEFORE the join/anchor
        // overrides below — for a recitation (Sustained) word this is the tenor,
        // and it becomes the walk's mid waypoint when overrides displace the ends.
        int functionalTarget = profile.TargetDegree;

        // ISS-071 Stage 3a-3 — the LAST word of the phrase converges on the fine type's
        // resolved TARGET window. Clamping the category's (already structural) target into
        // the window moves it ONLY when the fine type wants somewhere the category does not
        // reach (e.g. AscendingMedial → upper ambitus, not just the tenor); when the window
        // already contains the category target (the common case) it is a no-op, and an open
        // NonFinalis/ModalAmbitus target leaves it untouched. Placed AFTER functionalTarget
        // so a recitation keeps its tenor mid-waypoint; a concrete end-anchor (a cadence /
        // cell seam, below) still overrides this. Reached only on the gated path.
        if (phraseContract is { BindsTarget: true } targetContract)
        {
            profile = profile with
            {
                TargetDegree = NearestInPool(pool, Math.Clamp(
                    profile.TargetDegree,
                    targetContract.Target.MinPitch,
                    targetContract.Target.MaxPitch))
            };
        }

        // Drawn here (first rng consumption) so the budget is known to the
        // plan-coherence checks below. Openings draw the MAX of two uniforms
        // (2026-06-10 follow-up): in the repertoire the direct-fifth intonation
        // is the marked initium gesture, not the default — the common intonations
        // are 3–4-note climbs (the mode-1 psalm tone F–G–A) — so the 2-note
        // budget that forces the fifth must be the rare draw (~1/9 over a 2–4
        // range), not a coin flip.
        // D524 (2026-11-18): an ordinary (Body) word's note count is drawn from the corpus's
        // Body words of its mode (Grammar.BodyWordNoteCounts), not evenly from three to six;
        // texture shifts the drawn count as it shifted the old range (Recitative three
        // quarters, at least one; Ornate one more).
        bool ordinaryWord = segmentKind == MelodicSegmentKind.Body;
        int noteCount = targetDegreeCount > 0
            ? targetDegreeCount
            : ordinaryWord && wp.OrdinaryWords.NoteCountFromCorpus
                && Grammar.BodyWordNoteCounts.Draw(mode, rng) is int drawnCount
                ? texture switch
                {
                    TextureState.Recitative => Math.Max(1, (int)Math.Round(drawnCount * 0.75)),
                    TextureState.Ornate => drawnCount + 1,
                    _ => drawnCount
                }
            // D435 second amendment (2026-11-21): the antiphon's opening word draws its note count
            // from the corpus's opening words of its mode (one to ten). D435 eighth amendment
            // (2026-12-09): before the same kind of word as the one after it, with no upper limit.
            : segmentKind == MelodicSegmentKind.Initium && previousTailDegree is null
                && wp.Opening.NoteCountFromCorpus
                && (wp.Opening.LengthByNextWord
                    ? Grammar.OpeningWordNoteCounts.Draw(mode, nextWordKind, rng)
                    : Grammar.OpeningWordNoteCounts.Draw(mode, rng)) is int openingCount
                ? openingCount
            : segmentKind == MelodicSegmentKind.Initium && wp.Opening.DrawBudgetAsMaxOfTwoUniforms
                ? Math.Max(
                    rng.Next(profile.MinNotes, profile.MaxNotes + 1),
                    rng.Next(profile.MinNotes, profile.MaxNotes + 1))
                : rng.Next(profile.MinNotes, profile.MaxNotes + 1);

        if (noteCount <= 0 || pool.Length == 0)
            return [];

        // Coherent intonation plan (2026-06-10, melody-1 m1: a 2-note Opening from
        // the SUBFINAL can only emit C→D — the tenor is a sixth away, which
        // LEAP-MAX forbids — so "establish the reciting tone" is unimplementable
        // with that start+budget pair; the start degree and the budget were chosen
        // independently and never checked against each other). Phrase-initial
        // Openings now keep them jointly valid: a 2-note Opening IS the intonation
        // — final→tenor, emitted directly when that fifth is legal; when the tenor
        // sits beyond a fifth of the final (Deuterus authentic), a DRAWN 2-note
        // budget is raised to 3 so a step-plus-leap ascent is possible, and an
        // IMPOSED 2-note budget at least walks from the final, not the subfinal.
        //
        // Openings of 3+ notes draw their start REGISTER (2026-06-10 follow-up,
        // user obs: intonations more often ascend note-wise than by leap): final,
        // mediant — the mode-1 psalm tone F–G–A species, previously ungeneratable
        // because the profile started at/below the final — or subfinal, the old
        // sole default, now the least-weighted. From the mediant the tenor is a
        // conjunct climb away in every mode, so the stepwise intonation exists
        // alongside the rare marked fifth.
        ImmutableArray<int> openingFigure = default;
        if (segmentKind == MelodicSegmentKind.Initium && previousTailDegree is null)
        {
            // D435 second amendment (2026-11-21): a one-note opening is its drawn last note; a
            // two-note opening ends on its drawn last note (D435 first amendment, by the next
            // word's kind) and starts on a first note drawn from the corpus's two-note openings
            // of the mode that end there — within the widest leap, no tritone. Where none fits,
            // the coherent intonation below (the final, then the reciting tone).
            if (noteCount <= 2 && endAnchorDegree is null
                && wp.Opening.NoteCountFromCorpus && wp.WordEndings.OpeningWordReachesRecitingTone
                && Grammar.OpeningWordLastNotes.DrawBefore(mode, nextWordKind, rng) is int drawnOpeningLast)
            {
                int lastInPool = NearestInPool(pool, drawnOpeningLast);
                if (noteCount == 1)
                    return [lastInPool];
                if (Grammar.OpeningWordNoteCounts.DrawFirstOfTwo(mode, lastInPool, rng) is int drawnOpeningFirst
                    && pool.Contains(drawnOpeningFirst)
                    && Math.Abs(drawnOpeningFirst - lastInPool) <= wp.Motion.MaxLeap
                    && !contract.IsTritone(drawnOpeningFirst, lastInPool))
                    return [drawnOpeningFirst, lastInPool];
            }
            // D435 fourth amendment (a) (2026-11-22): a three-note opening is a three-note opening
            // word of the corpus as written, by mode and the next word's kind (where the corpus has
            // fewer than twenty, it is walked below). A walked three-note opening seldom climbed to
            // the reciting tone: before an ordinary word 49.2% (corpus 91.4%).
            if (noteCount == 3 && endAnchorDegree is null && wp.Opening.ThreeNoteOpeningFromCorpus
                && wp.Opening.NoteCountFromCorpus && wp.WordEndings.OpeningWordReachesRecitingTone
                && Grammar.OpeningWordReach.DrawThreeNoteOpening(mode, nextWordKind, rng) is int[] corpusThree
                && corpusThree.All(pool.Contains))
                return [.. corpusThree];
            if (noteCount == 2)
            {
                int tenorInPool = NearestInPool(pool, contract.TenorDegree);
                if (Math.Abs(tenorInPool) <= wp.Motion.MaxLeap)
                    return [NearestInPool(pool, 0), tenorInPool];

                if (targetDegreeCount <= 0)
                    noteCount = 3;
                else
                    profile = profile with { StartDegree = 0 };
            }

            // D248 (his 1b(i)): the corpus initium figure table is consulted FIRST.
            // One rng draw: with probability = the table's measured coverage the
            // opening IS a corpus figure (walked in verbatim as the walk's prefix,
            // the walk continuing from its last note); otherwise the historical
            // opening mechanism below runs — the fallback the ruling names. An
            // authored contour contract (ISS-071, gated) keeps precedence: no
            // figure is drawn when the caller passed one.
            if (noteCount >= 3
                && wp.Opening.UseCorpusInitiumFigures
                && phraseContract is null
                && noteCount >= wp.Opening.InitiumFigureLength
                && CorpusDefaults.InitiumFigureTables.TryDraw(mode, wp.Opening, rng) is { } corpusFigure)
            {
                openingFigure = corpusFigure;
                profile = profile with { StartDegree = NearestInPool(pool, corpusFigure[0]) };
            }
            else if (noteCount >= 3)
            {
                int intonationStart;
                if (phraseContract is { BindsEntry: true } entryContract)
                {
                    // ISS-071 Stage 3a-2: the fine phrase type's resolved ENTRY window
                    // sets where the intonation opens — biased to the LOW edge for an
                    // ascent (so a Deep Intonation genuinely opens sub-final and climbs)
                    // and the HIGH edge for a descent (Exclamatory). Replaces the
                    // historical {final, mediant, subfinal} roll. Reached whenever the
                    // phrase carries its contract (always since D463).
                    intonationStart = PickEntryStart(entryContract, profile.AscentBias, rng);
                }
                else
                {
                    // Weighted register roll (defaults 8/7/5 = the historical
                    // Next(20) thresholds 8 and 15 exactly).
                    int fw = Math.Max(0, wp.Opening.FinalisStartWeight);
                    int mw = Math.Max(0, wp.Opening.MediantStartWeight);
                    int sw = Math.Max(0, wp.Opening.SubfinalStartWeight);
                    int total = Math.Max(1, fw + mw + sw);
                    int startRoll = rng.Next(total);
                    intonationStart =
                        startRoll < fw ? 0
                        : startRoll < fw + mw ? contract.MediantDegree
                        : contract.SubfinalPermitted ? contract.SubfinalDegree : 0;
                }
                profile = profile with
                {
                    StartDegree = NearestInPool(pool, intonationStart)
                };
            }
        }

        // Join smoothing (LEAP-HEAL-03 at word boundaries, ISS-040). When the caller
        // supplies the previous word's last degree — set mid-phrase by the orchestrator,
        // null at every phrase boundary (register reset) — start the walk FROM that tail
        // instead of the profile's generic StartDegree. Each mid-phrase word then
        // continues from where the last ended and moves toward its own functional target,
        // so consecutive words no longer leap across the join. The first word of a phrase
        // keeps its profile register (tail is null). Clamped into the pool. The walk's
        // own per-step heal rules keep the body conformant from there.
        // D512 (2026-11-15): inside the phrase pipeline the walk no longer starts ON the tail —
        // that made every join into a walker word a repeated note — but at a join move drawn
        // from the corpus's join table by the move into the tail (Grammar.WordJoinMoves):
        // within a fifth, onto a note of the pool, never a tritone, and no leap while the
        // previous word's leap debt is outstanding (the walker's own seam rule). A leap at the
        // join adds its own debt, which the walk then repays.
        // D529 first amendment (2026-11-21): a closing word's walk starts on the first note drawn
        // for it from the corpus's closing words by the note before (startDegree), when the join
        // to it obeys the same rules as a drawn join; otherwise the join is drawn as above. With
        // no note before, the walk starts on it when it is in the pool.
        if (previousTailDegree is int tail)
        {
            int start = NearestInPool(pool, tail);
            int carried = previousTailLeapDebt;
            bool JoinAllowed(int m) => pool.Contains(tail + m)
                && Math.Abs(m) <= wp.Motion.MaxLeap
                && !contract.IsTritone(tail, tail + m)
                && !(carried != 0 && Math.Abs(m) >= wp.Motion.LeapThreshold);
            if (startDegree is int wanted && Math.Abs(wanted - tail) <= Grammar.WordJoinMoves.MaxMove
                && JoinAllowed(wanted - tail))
            {
                start = wanted;
                previousTailLeapDebt = PendingLeapDebt([tail, start], contract.TenorDegree, carried, wp);
            }
            else if (joinFromCorpus)
            {
                var moves = Enumerable.Range(-Grammar.WordJoinMoves.MaxMove, 2 * Grammar.WordJoinMoves.MaxMove + 1)
                    .Where(JoinAllowed)
                    .ToList();
                // D574: in modes 3, 4, 7 and 8 the join that would sing an F and a B a tritone apart
                // with the tail between them is weighed as the antiphons sing such figures.
                Func<int, double>? joinWeight = wp.IntervalWeights.FAndBAsInTheAntiphons
                    ? m => Grammar.WordJoinMoves.Share(previousTailMove, m)
                        * Grammar.FAndBFigures.Weight(mode, tail - previousTailMove, tail, tail + m)
                    : null;
                if (Grammar.WordJoinMoves.Draw(moves, previousTailMove, rng, joinWeight) is int move)
                {
                    start = tail + move;
                    previousTailLeapDebt = PendingLeapDebt([tail, start], contract.TenorDegree, carried, wp);
                }
            }
            profile = profile with { StartDegree = start };
        }
        else if (startDegree is int opening && pool.Contains(opening))
            profile = profile with { StartDegree = opening };

        // D525 (2026-11-18) — AN ORDINARY (BODY) WORD THAT OPENS A PHRASE (no previous word: the
        // orchestrator clears the tail at every phrase boundary) starts on a note drawn from the
        // corpus's phrase-opening Body words of its mode (Grammar.BodyWordOpeningNotes), not on
        // the mediant; DefaultMelodicSegmentBehavior then leaves it out of the phrase type's
        // entry window. Before, 61.4% of such words opened on the reciting tone (corpus 17.2%).
        if (ordinaryWord && previousTailDegree is null && wp.OrdinaryWords.OpeningNoteFromCorpus
            && Grammar.BodyWordOpeningNotes.Draw(mode, rng) is int drawnOpening)
            profile = profile with { StartDegree = NearestInPool(pool, drawnOpening) };

        // Join-target convergence (LEAP-HEAL-03, ISS-040). When the caller supplies an
        // end anchor — most importantly the cadence approach, whose anchor is the
        // spliced cell's opening (JoinFinalRelative) — steer the walk's terminal
        // gravity onto it instead of the profile's generic target. Without this the
        // approach converges on the finalis/tenor and lands a fourth/fifth away from
        // the cell it is meant to lead into, leaving an uncompensated seam leap (and a
        // wandering approach). Clamped into the diatonic pool so the target is reachable.
        if (endAnchorDegree is int anchor)
            profile = profile with { TargetDegree = NearestInPool(pool, anchor) };

        // D435 (2026-11-04) — a RISING OPENING ARRIVES: the first word of a phrase whose
        // type declares Ascent ends ON the tenor, as a cadence word ends on the final. The
        // deep entry (3a-2) had left the climb short — from the sub-final, five stepping
        // notes reach the mediant and turn back, and the phrase then never sounded its
        // reciting tone (measured: the opening word sounded the tenor in 68% of rising
        // phrases ungated, 50% gated). Three parts: the walk's gravity is the tenor; the
        // retry loop below refuses a walk that ends elsewhere; and if every try misses,
        // ArriveOn sets the shortest legal tail to climb onto it. Wherever the phrase
        // carries its contract (always since D463 removed the Fine contour box). A two-note Initium
        // already returned the marked fifth above; a one-note word keeps its entry; a Sole
        // word whose target window excludes the tenor keeps the window's target (3a-3).
        //
        // D435 FIRST AMENDMENT (2026-11-20) — THE ANTIPHON'S OPENING WORD (the Initium) REACHES
        // THE RECITING TONE AND NEED NOT END ON IT. With no end anchor, its last note is drawn
        // from the corpus's opening words of its mode by the next word's kind
        // (Grammar.OpeningWordLastNotes) and the walk must end there, as an ordinary word must end
        // on its drawn note (D526: drawn again, then the nearest miss kept); a word of three notes
        // or more must also SOUND the reciting tone at least once, its last note included — the
        // walk is routed through it and a walk that never sounds it is drawn again (if every try
        // misses, the try ending nearest the drawn note is kept). Under D435 as first built the
        // opening word ended on the reciting tone every time (corpus 34.2%), and the word before a
        // medial cadence word on it 41.1% (corpus 21.9%). D435 itself still holds every other
        // first word of a rising phrase, and the opening word when the knob is off.
        //
        // D435 THIRD AMENDMENT (2026-11-22) — IT MUST SOUND THE RECITING TONE ONLY AS OFTEN AS THE
        // CORPUS'S OPENING WORDS DO, by its mode, its length (three notes, or four or more) and the
        // kind of word after it (Grammar.OpeningWordReach, one draw): before an ordinary word nearly
        // always, before a closing word about one time in three (mode 1 one in nine). When it need
        // not, it is not routed through the reciting tone and only must end on its drawn last note.
        // Before, the opening words before a cadence word sounded it about 90% of the time (corpus
        // 22-33% in the generator's mix of modes).
        int? requiredLastDegree = null;
        bool ordinaryLanding = false; // D526: the required last note is a Body word's drawn one
        bool mustSoundTenor = false;  // D435 first amendment: the opening word must reach the tenor
        bool avoidTenor = false;      // D435 fourth amendment (b): the opening word must not sound the tenor
        int? openingCeilingDegree = null; // D435 sixth amendment: the opening word's drawn highest note
        bool openingReaches = wp.WordEndings.OpeningWordReachesRecitingTone
            && segmentKind == MelodicSegmentKind.Initium;
        if (openingReaches && endAnchorDegree is null && noteCount >= 2
            && Grammar.OpeningWordLastNotes.DrawBefore(mode, nextWordKind, rng) is int openingLast)
        {
            profile = profile with { TargetDegree = NearestInPool(pool, openingLast) };
            requiredLastDegree = profile.TargetDegree;
            ordinaryLanding = true;
            mustSoundTenor = noteCount >= 3
                && (!wp.WordEndings.OpeningWordReachesItAsOftenAsTheCorpus
                    || Grammar.OpeningWordReach.DrawMustReach(mode, noteCount, nextWordKind, rng,
                        splitAtTen: wp.Opening.LengthByNextWord && wp.Opening.NoteCountFromCorpus));

            // D435 FOURTH AMENDMENT (b) (2026-11-22) — AN OPENING WORD THAT NEED NOT SOUND THE
            // RECITING TONE MUST NOT SOUND IT (the retry loop below draws a walk that does again),
            // and its drawn last note is never the reciting tone; ONE OF FOUR NOTES OR MORE TAKES
            // ITS LAST NOTE FROM THE CORPUS'S OPENING WORDS OF ITS MODE AND NEXT KIND THAT SOUND THE
            // RECITING TONE, OR THAT NEVER DO, as its draw above says (Grammar.OpeningWordReach.
            // DrawLastNote; under twenty such words, the D435 first amendment's draw stands). Left
            // free, 41% of the long opening words that need not sound it did (start a third or a
            // fourth below it, a corpus figure that holds it, the opening's upward lean); and before
            // a medial cadence word half the corpus's opening words that sound it end on it.
            bool lastByReach = wp.WordEndings.OpeningWordReachesItAsOftenAsTheCorpus
                && wp.WordEndings.OpeningLastNoteByWhetherItReaches;
            avoidTenor = lastByReach && noteCount >= 3 && !mustSoundTenor;

            // D435 SIXTH AMENDMENT (2026-11-22) — A LONG OPENING WORD TAKES ITS FIRST, HIGHEST AND LAST
            // NOTES TOGETHER FROM ONE OF THE CORPUS'S OPENING WORDS OF ITS MODE AND NEXT KIND THAT
            // SOUND THE RECITING TONE, OR THAT NEVER DO, as its draw says (Grammar.OpeningWordReach.
            // DrawShape; under twenty such words, the separate draws below stand); the walk never goes
            // above that highest note, must reach it, and has three times the tries. Before, the
            // first and last notes were drawn apart and the walk climbed as it liked between them:
            // mode 1's low opening words turned on the note above the final (between two finals, or
            // the subfinal and the final), its highest note in 16.8% of the long opening words before
            // a closing word in the generator's mix of modes (corpus 0.4%).
            (int First, int Highest, int Last)? corpusShape = null;
            if (lastByReach && noteCount >= 4 && previousTailDegree is null
                && wp.Opening.FirstNoteFromCorpus && wp.Opening.HighestNoteFromCorpus
                && Grammar.OpeningWordReach.DrawShape(mode, nextWordKind, mustSoundTenor, rng) is { } drawnShape
                && pool.Contains(drawnShape.First) && pool.Contains(drawnShape.Highest) && pool.Contains(drawnShape.Last))
            {
                corpusShape = drawnShape;
                openingCeilingDegree = drawnShape.Highest;
                profile = profile with { TargetDegree = drawnShape.Last };
                requiredLastDegree = drawnShape.Last;
            }
            else if (lastByReach && noteCount >= 4
                && Grammar.OpeningWordReach.DrawLastNote(mode, nextWordKind, mustSoundTenor, rng) is int lastByItsReach)
            {
                profile = profile with { TargetDegree = NearestInPool(pool, lastByItsReach) };
                requiredLastDegree = profile.TargetDegree;
            }
            int tenorNote = NearestInPool(pool, contract.TenorDegree);
            // A corpus initium figure is the walk's fixed prefix, the same in every try: one that
            // holds the reciting tone is drawn again (the table's own draw: a figure, or none, the
            // walker's share) until it keeps below it; with none the walk starts where the figure
            // did, or on the final if that was the reciting tone.
            if (avoidTenor && !openingFigure.IsDefaultOrEmpty
                && openingFigure.Any(f => NearestInPool(pool, f) == tenorNote))
            {
                ImmutableArray<int> belowFigure = default;
                for (int again = 0; again < 20; again++)
                {
                    var redrawnFigure = CorpusDefaults.InitiumFigureTables.TryDraw(mode, wp.Opening, rng);
                    if (redrawnFigure is null) break;
                    if (!redrawnFigure.Value.Any(f => NearestInPool(pool, f) == tenorNote)) { belowFigure = redrawnFigure.Value; break; }
                }
                openingFigure = belowFigure;
                profile = profile with
                {
                    StartDegree = !belowFigure.IsDefaultOrEmpty ? NearestInPool(pool, belowFigure[0])
                        : profile.StartDegree == tenorNote ? NearestInPool(pool, 0) : profile.StartDegree
                };
            }
            if (avoidTenor && requiredLastDegree == tenorNote)
                for (int again = 0; again < 20; again++)
                    if (Grammar.OpeningWordLastNotes.DrawBefore(mode, nextWordKind, rng) is int redrawn
                        && NearestInPool(pool, redrawn) != tenorNote)
                    {
                        profile = profile with { TargetDegree = NearestInPool(pool, redrawn) };
                        requiredLastDegree = profile.TargetDegree;
                        break;
                    }

            // D435 FIFTH AMENDMENT (2026-11-22) — A LONG OPENING WORD STARTS ON A FIRST NOTE DRAWN FROM
            // THE CORPUS'S OPENING WORDS OF ITS MODE AND NEXT KIND THAT SOUND THE RECITING TONE, OR
            // THAT NEVER DO, as its draw says (Grammar.OpeningWordReach.DrawFirstNote; under twenty
            // such words, as before). Before, the start roll and the phrase type's entry window (its
            // low edge for a rising phrase) put mode 1's long openings on the subfinal 69-73% of the
            // time (corpus 24-40%) and never on the third above the final (corpus 15% before an
            // ordinary word). A corpus initium figure that does not begin on the drawn note is drawn
            // again (one that also keeps off the reciting tone when it must), or left out.
            // D435 sixth amendment: the first note of the drawn shape, and a figure that also keeps at
            // or below its highest note.
            if (wp.Opening.FirstNoteFromCorpus && noteCount >= 4 && previousTailDegree is null
                && (corpusShape?.First ?? Grammar.OpeningWordReach.DrawFirstNote(mode, nextWordKind, mustSoundTenor, rng)) is int corpusFirst
                && pool.Contains(corpusFirst) && !(avoidTenor && corpusFirst == tenorNote))
            {
                int? figureTop = openingCeilingDegree;
                if (!openingFigure.IsDefaultOrEmpty
                    && (NearestInPool(pool, openingFigure[0]) != corpusFirst
                        || (figureTop is int top && openingFigure.Any(f => NearestInPool(pool, f) > top))))
                {
                    ImmutableArray<int> fitting = default;
                    for (int again = 0; again < 20; again++)
                    {
                        var redrawnFigure = CorpusDefaults.InitiumFigureTables.TryDraw(mode, wp.Opening, rng);
                        if (redrawnFigure is null) break;
                        if (NearestInPool(pool, redrawnFigure.Value[0]) == corpusFirst
                            && !(avoidTenor && redrawnFigure.Value.Any(f => NearestInPool(pool, f) == tenorNote))
                            && !(figureTop is int topFit && redrawnFigure.Value.Any(f => NearestInPool(pool, f) > topFit)))
                        { fitting = redrawnFigure.Value; break; }
                    }
                    openingFigure = fitting;
                }
                profile = profile with { StartDegree = corpusFirst };
            }
        }
        else if (!openingReaches
            && phraseContract is { BindsEntry: true, Behavior: Obligation.PhraseBehavior.Ascent }
            && noteCount >= 2
            && (!phraseContract.BindsTarget
                || (Math.Min(phraseContract.Target.MinPitch, phraseContract.Target.MaxPitch) <= contract.TenorDegree
                    && contract.TenorDegree <= Math.Max(phraseContract.Target.MinPitch, phraseContract.Target.MaxPitch))))
        {
            requiredLastDegree = NearestInPool(pool, contract.TenorDegree);
            profile = profile with { TargetDegree = requiredLastDegree.Value };
        }

        // D518 first amendment (2026-11-16) — AN ORDINARY (BODY) WORD AIMS AT A LAST NOTE DRAWN
        // FROM THE CORPUS'S BODY WORDS OF ITS MODE (Grammar.BodyWordLastNotes), not at the
        // reciting tone, which the Body profile had as its target: the walker's Body words
        // ended on the reciting tone 28.7% of the time, the corpus's 10.6%. A word with an end
        // anchor (the note after it is known) or a required last note keeps that; a phrase's
        // last word keeps the drawn note inside its type's target window.
        // D532 (2026-11-19): the drawn last note comes from the corpus's Body words before the
        // same kind of word as the one that follows (a closing word, a medial cadence word, any
        // other): before a closing word they end on the reciting tone 5.7% of the time, before a
        // medial one 17.3%, before anything else 11.1%. And a phrase's last ordinary word keeps
        // its drawn note: it is no longer pulled into the phrase type's target window, which put
        // it on the reciting tone 63% of the time once phrases could end on an ordinary word.
        if (segmentKind == MelodicSegmentKind.Body
            && endAnchorDegree is null && requiredLastDegree is null
            && (wp.WordEndings.LastNoteByNextWord
                    ? Grammar.BodyWordLastNotes.DrawBefore(mode, nextWordKind, rng)
                    : Grammar.BodyWordLastNotes.Draw(mode, rng)) is int drawnLast)
        {
            if (wp.WordEndings.PullPhraseEndIntoWindow && phraseContract is { BindsTarget: true } window)
                drawnLast = Math.Clamp(drawnLast,
                    Math.Min(window.Target.MinPitch, window.Target.MaxPitch),
                    Math.Max(window.Target.MinPitch, window.Target.MaxPitch));
            profile = profile with { TargetDegree = NearestInPool(pool, drawnLast) };

            // D526 (2026-11-18) — AND IT MUST END THERE. Aiming alone missed: the walker's Body
            // words ended on the reciting tone 14.9-16.2% though the drawn notes put 11.8% there.
            // The retry loop below refuses a walk that ends elsewhere, as D435 refuses a rising
            // opening that misses the tenor; but if every try misses, the walk ending NEAREST the
            // drawn note is kept — not D435's ArriveOn, whose reset tail is checked only for its
            // moves and broke the walker's other rules (loops, circling, stacked thirds, the
            // conjunct budget) at the end of the word. A one-note word has no walk.
            if (wp.OrdinaryWords.LandOnDrawnLastNote && noteCount >= 2)
            {
                requiredLastDegree = profile.TargetDegree;
                ordinaryLanding = true;
            }
        }

        // Seam awareness (2026-06-10, melody-3 m44): when anchored, the note AFTER
        // this word's last note is known (the cell opening / next word's target), so
        // the walk can refuse to generate shapes whose seam would be illegal — leap
        // debt unrecoverable before the seam, a seam tritone, a seam wider than a
        // fifth, or a debt-laden seam leap. Without this the approach could wander a
        // fifth down right before a cell opening a fifth up (the rough proximity the
        // user flagged), leaving the seam guard with nothing repairable.
        int? seamAnchor = endAnchorDegree is int sa ? NearestInPool(pool, sa) : null;

        // Recitation-function honesty (2026-06-10, user obs: a "Tenor" word recited
        // around the FINAL). When a Sustained word's ends are displaced by the join
        // smoothing (low previous tail) and/or the cell end-anchor, the plain
        // start→target interpolation never pulls the body up to the reciting tone —
        // the word loses its function. Route the walk through the profile's OWN
        // functional target (the tenor) as a mid waypoint: rise/recite first, then
        // converge on the anchor. Engaged only when an override displaced an end, so
        // unconstrained words are untouched.
        int? midWaypoint = null;
        if (segmentKind.GetCategory() == MelodicSegmentCategory.Sustained
            && (previousTailDegree is not null || endAnchorDegree is not null))
        {
            midWaypoint = NearestInPool(pool, functionalTarget);
        }

        // D443 twenty-first amendment (2026-12-12): the registral breath's crest
        // (Modal.RegistralCrest). The lean of the moves alone (Stage 6, above) hardly moved the
        // line, because a word's first and last notes are fixed; the crest sets a height.
        //   A SETTLING breath holds every walked word of the phrase under a height (a soft but
        // steep weight in the walk), and an ordinary word whose drawn last note stands above
        // that height ends on it instead.
        //   A RISING breath's apex word (an ordinary word, named by the phrase) must climb to
        // the crest and not pass it, by the opening word's own means (D435 sixth amendment):
        // routed through it, held under it, drawn again until it sounds it, the nearest try
        // kept. A word of three to five notes with both ends fixed has no room for that (one
        // apex word in nine sounded its crest), so the word takes the notes the climb by step
        // and the return need, up to RegistralCrestWordMaxNotes. A word that already begins or
        // ends at the crest or above it is left as it is.
        int? crestCeilingDegree = null;
        if (phraseContract is not null && registralBreath is { } crestBreath)
        {
            if (crestBreath.CrestCeiling is int holdUnder)
            {
                crestCeilingDegree = NearestInPool(pool, holdUnder);
                if (ordinaryLanding && requiredLastDegree is int drawnEnd && drawnEnd > crestCeilingDegree)
                {
                    profile = profile with { TargetDegree = crestCeilingDegree.Value };
                    requiredLastDegree = profile.TargetDegree;
                }
            }
            if (crestBreath.CrestDegree is int crest && ordinaryWord && openingCeilingDegree is null)
            {
                int top = NearestInPool(pool, crest);
                int first = NearestInPool(pool, profile.StartDegree);
                int last = requiredLastDegree ?? NearestInPool(pool, profile.TargetDegree);
                if (top > Math.Max(first, last))
                {
                    int need = (top - first) + (top - last) + 1;
                    noteCount = Math.Max(noteCount, Math.Min(need, Math.Max(3, wp.Gravity.RegistralCrestWordMaxNotes)));
                    // The word's highest note, as an opening word's drawn one is (the name is
                    // the opening word's; the means are the same).
                    openingCeilingDegree = top;
                }
            }
        }

        // D435 first amendment: an opening word that must sound the reciting tone and end
        // elsewhere is routed through it.
        int tenorInPoolForReach = NearestInPool(pool, contract.TenorDegree);
        if (mustSoundTenor && requiredLastDegree != tenorInPoolForReach)
            midWaypoint = tenorInPoolForReach;
        // D435 sixth amendment: one whose drawn highest note lies above its first and last notes is
        // routed through it (above the reciting tone, through it instead of the reciting tone).
        if (openingCeilingDegree is int drawnTop
            && drawnTop > Math.Max(NearestInPool(pool, profile.StartDegree), requiredLastDegree ?? drawnTop))
            midWaypoint = drawnTop;

        // Pick this word's conjunct-dominance regime once (stochastic interpolation
        // over the dial). Drawn from the seeded stream before the walk so it is
        // reproducible; consumes no rng at the dial's discrete endpoints.
        var (cjWindow, cjBudget) = SelectConjunctRegime(ConjunctDominanceParameters.Dial, rng, wp.Motion.ConjunctRegimes);

        // Repercussion license (2026-06-11): Sustained-category words may RECITE
        // — repeat the reciting tone, the strophic neumes — weighted by the
        // dial. At dial 0 no candidate is licensed and the walk is byte-identical
        // to the pre-repercussion behavior. D524: an ordinary (Body) word may repeat
        // any note by its own weights (WalkerOrdinaryWordParameters); every other
        // kind keeps the unison ban.
        double repercussionDial = RepercussionParameters.Dial;
        bool recitationWord = segmentKind.GetCategory() == MelodicSegmentCategory.Sustained;
        int? repercussionDegree =
            repercussionDial > 0 && recitationWord
                ? NearestInPool(pool, contract.TenorDegree)
                : null;

        ImmutableArray<int> missedArrival = default;
        ImmutableArray<int> nearestMiss = default; // D526: the try ending nearest the drawn note
        ImmutableArray<int> nearestWithoutTenor = default; // D435 1st: nearest try never reaching the tenor
        ImmutableArray<int> nearestWithTenor = default; // D435 4th (b): nearest try sounding the tenor it must not
        ImmutableArray<int> nearestBelowTop = default; // D435 6th: nearest try missing its drawn highest note
        // D435 sixth amendment: an opening word with a drawn highest note has three times the tries
        // (with ten, one in three missed it before a medial cadence word; the misses kept the note
        // above the final as their highest note).
        int tries = openingCeilingDegree is not null ? wp.Engine.MaxRetries * OpeningShapeTriesFactor : wp.Engine.MaxRetries;
        for (int attempt = 0; attempt < tries; attempt++)
        {
            var candidate = Walk(
                contract, pool, profile, noteCount, rng, cjWindow, cjBudget,
                midWaypoint, previousTailLeapDebt, seamAnchor,
                repercussionDegree, repercussionDial, registerCeilingDegree,
                recitationWord, previousContourLowDegree, wp, openingFigure, ordinaryWord,
                openingWord: segmentKind == MelodicSegmentKind.Initium, openingCeiling: openingCeilingDegree,
                previousNote: previousTailDegree, crestCeiling: crestCeilingDegree);

            if (candidate.IsDefaultOrEmpty)
                continue;

            // D435 fourth amendment (b): an opening word that need not sound the reciting tone and
            // does is drawn again; the one ending nearest its drawn note is kept in case every try
            // sounds it.
            if (avoidTenor && candidate.Contains(tenorInPoolForReach))
            {
                if (nearestWithTenor.IsDefaultOrEmpty
                    || (requiredLastDegree is int aimBelow
                        && Math.Abs(candidate[^1] - aimBelow) < Math.Abs(nearestWithTenor[^1] - aimBelow)))
                    nearestWithTenor = candidate;
                continue;
            }

            // If we have obligation state, validate via scorer
            if (obligationState is not null)
            {
                var snapshot = obligationState.Snapshot();
                var score = ObligationScorer.Evaluate(snapshot, candidate);
                if (!score.IsValid)
                    continue;
            }

            // D435 first amendment: an opening word that never sounds the reciting tone is drawn
            // again; the one ending nearest its drawn note is kept in case every try misses.
            if (mustSoundTenor && !candidate.Contains(tenorInPoolForReach))
            {
                if (nearestWithoutTenor.IsDefaultOrEmpty
                    || (requiredLastDegree is int aim
                        && Math.Abs(candidate[^1] - aim) < Math.Abs(nearestWithoutTenor[^1] - aim)))
                    nearestWithoutTenor = candidate;
                continue;
            }

            // D435: a rising opening that ends off the tenor is drawn again; D526: so is a Body
            // word that ends off its drawn last note (and, by D435's first amendment, an opening
            // word that ends off its drawn one).
            if (requiredLastDegree is int required && candidate[^1] != required)
            {
                missedArrival = candidate;
                if (nearestMiss.IsDefaultOrEmpty
                    || Math.Abs(candidate[^1] - required) < Math.Abs(nearestMiss[^1] - required))
                    nearestMiss = candidate;
                continue;
            }

            // D435 sixth amendment: an opening word that never reaches its drawn highest note is drawn
            // again; the one whose highest note comes nearest is kept in case every try misses it.
            if (openingCeilingDegree is int mustReachTop && candidate.Max() != mustReachTop)
            {
                if (nearestBelowTop.IsDefaultOrEmpty
                    || Math.Abs(candidate.Max() - mustReachTop) < Math.Abs(nearestBelowTop.Max() - mustReachTop))
                    nearestBelowTop = candidate;
                continue;
            }

            return candidate;
        }

        // D435 sixth amendment: every try that kept every other rule missed the drawn highest note.
        if (!nearestBelowTop.IsDefaultOrEmpty)
            return nearestBelowTop;

        // D526: every try missed the Body word's drawn last note — keep the walk ending nearest
        // it. MEASURED, not built: more tries (10, 30 and 100 alike — the misses are notes the
        // word cannot reach from where it starts) and ArriveOn's tail accepted only when the
        // walker's own step rules, replayed, found every note legal (it almost never passed).
        if (ordinaryLanding && !nearestMiss.IsDefaultOrEmpty)
            return nearestMiss;

        // D435 first amendment: every try missed the reciting tone — keep the one ending nearest
        // the drawn last note. MEASURED: 43% of opening words come here (the walker's ten tries
        // all miss), a limitation named when it was built.
        if (ordinaryLanding && !nearestWithoutTenor.IsDefaultOrEmpty)
            return nearestWithoutTenor;
        // D435 fourth amendment (b): every try sounded the reciting tone the opening word need not
        // sound — keep the one ending nearest its drawn last note.
        if (avoidTenor && !nearestWithTenor.IsDefaultOrEmpty)
            return nearestWithTenor;

        // D435: every try ended off the tenor — set the tail to climb onto it.
        if (requiredLastDegree is int target && !missedArrival.IsDefaultOrEmpty)
            return ArriveOn(missedArrival, target, pool, contract, wp.Motion.MaxLeap, seamAnchor);

        // Fallback: single finalis note (always valid)
        return [0];
    }

    /// <summary>
    /// D435 — a walk that was required to end on <paramref name="target"/> and did not in
    /// any of its tries: its SHORTEST legal tail is replaced by notes of the mode's pool
    /// ending on the target. The last note alone when that is legal; else the last two;
    /// up to the last <see cref="MaxArrivalTail"/>. Legal means every interval from the
    /// note before the tail onward is within the walker's widest leap, no tritone, no
    /// repeat, and no leap of a third or more following a leap of a third or more in the
    /// same direction. Among the legal tails of a length the smoothest is taken (the
    /// smallest sum of its intervals, then the narrowest widest interval, then the one
    /// closest to the notes it replaces). A seam to the next word
    /// (<paramref name="seamAnchor"/>) wider than the widest leap or a tritone refuses
    /// the change. When no tail is legal the walk is returned as it came and the miss is
    /// logged to the Inspector. Internal for direct unit testing.
    /// </summary>
    internal static ImmutableArray<int> ArriveOn(
        ImmutableArray<int> walked, int target, ImmutableArray<int> pool,
        ModalContract contract, int maxLeap, int? seamAnchor)
    {
        int n = walked.Length;
        if (n == 0 || walked[^1] == target)
            return walked;

        if (seamAnchor is int seam && (Math.Abs(seam - target) > maxLeap || contract.IsTritone(target, seam)))
        {
            Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("WalkArrival",
                $"rising opening [{string.Join(",", walked)}] left off the tenor ({target}): the seam to the next word ({seam}) forbids it.");
            return walked;
        }

        for (int m = 1; m < n && m <= MaxArrivalTail; m++)
        {
            if (BestArrivalTail(walked, m, target, pool, contract, maxLeap) is not { } tail)
                continue;

            var builder = walked.ToBuilder();
            for (int k = 0; k < m; k++)
                builder[n - m + k] = tail[k];
            var arrived = builder.ToImmutable();
            System.Threading.Interlocked.Increment(ref _arrivalTailsSet);
            Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("WalkArrival",
                $"rising opening [{string.Join(",", walked)}] missed the tenor ({target}) in every try; its last {m} note(s) now reach it: [{string.Join(",", arrived)}].");
            return arrived;
        }

        Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("WalkArrival",
            $"rising opening [{string.Join(",", walked)}] left off the tenor ({target}): no legal tail reaches it.");
        return walked;
    }

    /// <summary>The most notes <see cref="ArriveOn"/> may replace at the end of a walk.</summary>
    internal const int MaxArrivalTail = 4;

    private static int _arrivalTailsSet;

    /// <summary>
    /// How many walks, since the program started, had their tail set by <see cref="ArriveOn"/>
    /// because every try ended off the tenor — a measurement counter for the tests and the
    /// probes, so the share of openings the walk itself did not reach can be known.
    /// </summary>
    internal static int ArrivalTailsSet => _arrivalTailsSet;

    /// <summary>
    /// The smoothest legal tail of <paramref name="m"/> pool notes ending on
    /// <paramref name="target"/> for the last <paramref name="m"/> places of
    /// <paramref name="walked"/>, or null when none is legal (see <see cref="ArriveOn"/>).
    /// </summary>
    private static int[]? BestArrivalTail(
        ImmutableArray<int> walked, int m, int target, ImmutableArray<int> pool,
        ModalContract contract, int maxLeap)
    {
        int n = walked.Length;
        int head = n - m;
        // The line checked: the two walked notes before the tail (when there are two),
        // then the tail. The first interval of the line is the walk's own and is not
        // re-judged; it only serves the consecutive-leap rule.
        int lead = Math.Min(2, head);
        var line = new int[lead + m];
        for (int i = 0; i < lead; i++)
            line[i] = walked[head - lead + i];
        line[^1] = target;

        int[]? best = null;
        int bestSum = int.MaxValue, bestWidest = int.MaxValue, bestDistance = int.MaxValue;

        void Fill(int k)
        {
            if (k == m - 1)
            {
                int sum = 0, widest = 0;
                for (int i = Math.Max(1, lead); i < line.Length; i++)
                {
                    int d = line[i] - line[i - 1];
                    if (d == 0 || Math.Abs(d) > maxLeap || contract.IsTritone(line[i - 1], line[i]))
                        return;
                    if (i >= 2)
                    {
                        int before = line[i - 1] - line[i - 2];
                        if (Math.Abs(before) >= 3 && Math.Abs(d) >= 3 && Math.Sign(before) == Math.Sign(d))
                            return;
                    }
                    sum += Math.Abs(d);
                    widest = Math.Max(widest, Math.Abs(d));
                }
                int distance = 0;
                for (int i = 0; i < m; i++)
                    distance += Math.Abs(line[lead + i] - walked[head + i]);
                if (sum < bestSum
                    || (sum == bestSum && (widest < bestWidest
                        || (widest == bestWidest && distance < bestDistance))))
                {
                    best = line[lead..];
                    bestSum = sum; bestWidest = widest; bestDistance = distance;
                }
                return;
            }
            foreach (int note in pool)
            {
                line[lead + k] = note;
                Fill(k + 1);
            }
        }

        Fill(0);
        return best;
    }

    // ════════════════════════════════════════════════════════════════
    // Random walk engine
    // ════════════════════════════════════════════════════════════════

    private static ImmutableArray<int> Walk(
        ModalContract contract,
        ImmutableArray<int> pool,
        StochasticProfile profile,
        int noteCount,
        Random rng,
        int conjunctWindow,
        int conjunctBudget,
        int? midWaypoint = null,
        int initialLeapDebt = 0,
        int? seamAnchor = null,
        int? repercussionDegree = null,
        double repercussionDial = 0.0,
        int? registerCeiling = null,
        bool recitationWord = false,
        int? previousContourLow = null,
        WalkerParameters? parameters = null,
        ImmutableArray<int> openingFigure = default,
        bool ordinaryWord = false,
        bool openingWord = false,
        int? openingCeiling = null,
        int? previousNote = null,
        int? crestCeiling = null)
    {
        var wp = parameters ?? WalkerParameters.Current;
        var degrees = new int[noteCount];

        // Start at the nearest pool pitch to the profile's ideal start
        degrees[0] = NearestInPool(pool, profile.StartDegree);

        // ── Single authority: the per-step legality + weighting lives in the shared
        // WalkStepEvaluator, which the WalkerLikelihoodScorer also drives. The walk here
        // only owns the rng: the forcing draw and the weighted candidate selection.
        var eval = new WalkStepEvaluator(
            contract, pool, profile, noteCount, conjunctWindow, conjunctBudget,
            midWaypoint, initialLeapDebt, seamAnchor, repercussionDegree, repercussionDial,
            registerCeiling, recitationWord, degrees[0], previousContourLow,
            WalkStepEvaluator.EvaluateMode.WalkSampling, wp, ordinaryWord, openingWord, openingCeiling, previousNote,
            crestCeiling);

        // D248 corpus initium figure: the drawn figure is the walk's PREFIX —
        // committed note-for-note (pool-clamped) so the evaluator's state (leap
        // debt, conjunct budget, contour tracking) advances over it, and the
        // sampled walk continues from the figure's last note. Committed as
        // forced: authoritative corpus material, not a sampled step.
        int walkStart = 1;
        if (!openingFigure.IsDefaultOrEmpty)
        {
            int prefixLength = Math.Min(openingFigure.Length, noteCount);
            for (int i = 1; i < prefixLength; i++)
                eval.Commit(degrees, i, NearestInPool(pool, openingFigure[i]),
                    wasForcedOrFallback: true);
            walkStart = prefixLength;
        }

        for (int i = walkStart; i < noteCount; i++)
        {
            // Recitation forcing: the deterministic predicate is ForcingArmed; the rng draw
            // stays here so dial 1.0 short-circuits (draws nothing) and the endpoint is
            // seed-reproducible. A forced note is the reciting tone (== the prior note).
            if (eval.ForcingArmed(degrees, i)
                && (repercussionDial >= 1.0 || rng.NextDouble() < repercussionDial))
            {
                eval.Commit(degrees, i, degrees[i - 1], wasForcedOrFallback: true);
                continue;
            }

            var step = eval.EvaluateStep(degrees, i);

            // Complete fallback: every candidate filtered → repeat the prior note.
            if (step.TotalWeight <= 0)
            {
                int repeatNote = degrees[i - 1];

                // Anchored-seam honesty (2026-08-25, exposed by the D236 mode-7
                // geometry change): the fallback repeat bypasses the evaluator,
                // so on the LAST note of an anchored walk it could ship a seam
                // the walker's own contract forbids (wider than a fifth, a seam
                // tritone, or a debt-laden seam leap — the walk got cornered).
                // Refuse the whole walk instead; the caller's retry loop re-rolls,
                // and its terminal [0] fallback is always seam-legal.
                if (i == noteCount - 1 && seamAnchor is int anchorSeam)
                {
                    int seamAbs = Math.Abs(anchorSeam - repeatNote);
                    int debtAtSeam = PendingLeapDebt(
                        [.. degrees[..i]], contract.TenorDegree, initialLeapDebt, wp);
                    bool seamIllegal =
                        seamAbs > wp.Motion.MaxLeap
                        || contract.IsTritone(repeatNote, anchorSeam)
                        || (seamAbs >= wp.Motion.LeapThreshold && debtAtSeam != 0);
                    if (seamIllegal)
                        return ImmutableArray<int>.Empty;
                }

                eval.Commit(degrees, i, repeatNote, wasForcedOrFallback: true);
                continue;
            }

            int chosen = WeightedSelect(pool, step.Weights, step.TotalWeight, rng);
            eval.Commit(degrees, i, chosen, wasForcedOrFallback: false);
        }

        return [.. degrees];
    }

    /// <summary>
    /// Soft penalty multiplier for a candidate that COMPLETES a framed bounce
    /// (ISS-060): a contrary disjunct leg returning toward the degree the line leapt
    /// away from. Graded by the return-leg size (third &lt; fourth &lt; fifth = least
    /// → most constrained) and by direction — a bounce off the TOP
    /// (<paramref name="awayDir"/> &gt; 0, the line leapt UP) is constrained harder
    /// than a bounce off the BOTTOM (the dip-and-return is more idiomatic than the
    /// spike-and-return). Stacks on the base leap weight so the aggregate makes
    /// bounces rarer than plain leaps; never zero, so "maximum constraint doesn't
    /// mean none". Strawman magnitudes, tunable by ear.
    /// </summary>
    internal static double BounceWeight(int returnSize, int awayDir, WalkerIntervalWeights w)
    {
        bool offTop = awayDir > 0;
        return returnSize switch
        {
            2 => offTop ? w.BounceThirdOffTop : w.BounceThirdOffBottom,   // third — least constrained
            3 => offTop ? w.BounceFourthOffTop : w.BounceFourthOffBottom, // fourth
            _ => offTop ? w.BounceWideOffTop : w.BounceWideOffBottom,     // fifth and wider — most constrained
        };
    }

    /// <summary>
    /// Replays the leap-debt automaton over a realized degree sequence and returns
    /// the signed debt outstanding at its end: sign = direction of the unanswered
    /// leap, magnitude = degrees of contrary conjunct recovery still owed (fifth →
    /// 3, fourth → 1; contrary steps/thirds repay their size; repetition and
    /// same-direction steps defer). Mirrors the walker exactly, including the
    /// intonation discharge: an ascending +4 fifth from a final-class degree onto
    /// <paramref name="tenorDegree"/> clears its remaining debt after
    /// <see cref="IntonationDischargeSoundings"/> further soundings of the tenor.
    /// The orchestrator threads the result across word joins (seeding
    /// <paramref name="initialDebt"/> with the debt carried INTO the word, so
    /// multi-word chains stay coherent), and the cell-splice seam guard consults it
    /// at the approach→cell seam.
    /// </summary>
    public static int PendingLeapDebt(
        ImmutableArray<int> degrees, int tenorDegree, int initialDebt = 0,
        WalkerParameters? parameters = null)
    {
        var m = (parameters ?? WalkerParameters.Current).Motion;
        if (degrees.IsDefaultOrEmpty) return initialDebt;

        int debt = initialDebt;
        bool intonationEligible = initialDebt > 0 && degrees[0] == tenorDegree;
        int tenorSoundings = 0;

        for (int i = 1; i < degrees.Length; i++)
        {
            int interval = degrees[i] - degrees[i - 1];
            debt = AdvanceLeapDebt(debt, interval, m);

            if (Math.Abs(interval) >= m.LeapThreshold)
            {
                intonationEligible = interval == 4
                    && degrees[i] == tenorDegree
                    && Mod7(degrees[i - 1]) == 0;
                tenorSoundings = 0;
            }
            else if (debt > 0 && intonationEligible && degrees[i] == tenorDegree)
            {
                if (++tenorSoundings >= m.IntonationDischargeSoundings)
                    debt = 0;
            }
        }
        return debt;
    }

    // ════════════════════════════════════════════════════════════════
    // Helpers
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Whether placing <paramref name="candidate"/> at position <paramref name="i"/>
    /// would make the last <paramref name="cell"/> notes an exact repeat of the
    /// <paramref name="cell"/> notes immediately before them — i.e. complete a
    /// period-<paramref name="cell"/> loop (A-B-A-B for cell 2, A-B-C-A-B-C for cell 3).
    /// Returns false when there is not enough history for two full cells, so the first
    /// rotation (and a lone neighbour turn) is always permitted.
    /// </summary>
    private static bool WouldRepeatCell(int[] degrees, int i, int candidate, int cell)
    {
        if (i - 2 * cell + 1 < 0) return false;
        for (int j = 0; j < cell; j++)
        {
            int idx = i - cell + 1 + j;
            int value = idx == i ? candidate : degrees[idx];
            if (value != degrees[i - 2 * cell + 1 + j]) return false;
        }
        return true;
    }

    /// <summary>
    /// Whether placing <paramref name="candidate"/> at position <paramref name="i"/>
    /// would complete a strictly-moving 5-note mirror palindrome (X-Y-Z-Y-X with all
    /// four intervals nonzero) that is a complete FIGURE — its X is a contour
    /// extremum (or the walk's first note), not a passing tone. The figure-boundary
    /// test is what keeps the long stepwise arch legal (D-E-F-G-F-E-D contains the
    /// mirror window E-F-G-F-E, but that window opens mid-climb). This is the
    /// turn-at-dead-center shape CONTOUR-SYM-01 forbids when it is not
    /// final-anchored (ISS-048; the anchoring exemption is the caller's). Any
    /// repetition inside the window exempts the figure: a pressus articulates, and
    /// recitation shapes (A-A-G-A-A) must stay legal.
    /// </summary>
    private static bool WouldCompleteMirror(int[] degrees, int i, int candidate)
    {
        if (i < 4) return false;
        if (candidate != degrees[i - 4] || degrees[i - 1] != degrees[i - 3]) return false;
        if (degrees[i - 3] == degrees[i - 4]      // X→Y must move (and so Y→X, by mirror)
            || degrees[i - 2] == degrees[i - 3]   // Y→Z must move (and so Z→Y, by mirror)
            || candidate == degrees[i - 1])       // final Y→X must sound
            return false;

        // Figure boundary: X is the walk's first note, or the line TURNED at X
        // (the motion into X is not in the same direction as X→Y).
        return i - 5 < 0
            || Math.Sign(degrees[i - 4] - degrees[i - 5])
                != Math.Sign(degrees[i - 3] - degrees[i - 4]);
    }

    /// <summary>
    /// Whether placing <paramref name="candidate"/> at position <paramref name="i"/>
    /// would complete a gesture-scale near-mirror RUN — the walker-side twin of
    /// <see cref="Grammar.MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture"/>
    /// (CONTOUR-SYM-02, ISS-048 follow-up). The run is the maximal strictly-moving
    /// span ending at the candidate (bounded below by the last repetition or the
    /// word start — a repetition is an articulation, melody-6's lesson); offending
    /// when ≥ 6 notes, mirror pairs exact except a stepped centre-pair elision on
    /// even lengths, and not final-anchored at the endpoints or centre.
    /// </summary>
    private static bool WouldCompleteMirrorGesture(int[] degrees, int i, int candidate)
    {
        if (candidate == degrees[i - 1]) return false;    // a repetition articulates

        // Lower bound of the strictly-moving run ending at the candidate.
        int start = i - 1;
        while (start > 0 && degrees[start] != degrees[start - 1])
            start--;

        int m = i - start + 1;
        if (m < 6) return false;
        if (candidate != degrees[start]) return false;    // outer pair must mirror

        for (int a = 1; a < m / 2; a++)
        {
            int diff = degrees[start + a] - degrees[start + m - 1 - a];
            bool centrePair = m % 2 == 0 && a == m / 2 - 1;
            if (centrePair ? Math.Abs(diff) > 1 : diff != 0)
                return false;
        }

        return Mod7(candidate) != 0
            && Mod7(degrees[start + (m - 1) / 2]) != 0
            && Mod7(degrees[start + m / 2]) != 0;
    }

    /// <summary>
    /// Whether placing <paramref name="candidate"/> at position <paramref name="i"/>
    /// would complete an immediate period-2/3/4 figure loop on the
    /// REPETITION-COLLAPSED degree stream (adjacent equal degrees collapse to one
    /// sounding). This is the articulated washing-machine evasion (melody-6 v2
    /// mm. 17–18): A-B♭-A-A-B♭ raw contains no exact cell repeat — the pressus
    /// interrupts the cycle — but collapsed it reads A-B♭-A-B♭, the banned wobble.
    /// Only called for MOVING candidates: a repetition extends a sounding and can
    /// never complete a collapsed loop (recitation runs stay governed by the
    /// tristropha cap and the raw 3/4-cell checks).
    /// </summary>
    /// <param name="minCell">Smallest cell period checked (default 2). The D279
    /// first amendment's recitation-ornament exemption passes 3 so the period-2
    /// wobble ban yields there while the 3/4-loop bans keep holding.</param>
    private static bool WouldRepeatCollapsedCell(int[] degrees, int i, int candidate, int minCell = 2)
    {
        // Gather the last (up to) 8 collapsed soundings, ending with the candidate.
        Span<int> tail = stackalloc int[8];
        int w = 8;
        tail[--w] = candidate;
        int last = candidate;
        for (int idx = i - 1; idx >= 0 && w > 0; idx--)
        {
            if (degrees[idx] == last) continue; // collapse the repetition
            last = degrees[idx];
            tail[--w] = last;
        }

        int have = 8 - w;
        for (int cell = minCell; cell <= 4; cell++)
        {
            if (have < 2 * cell) break;
            bool repeat = true;
            for (int j = 0; j < cell && repeat; j++)
                if (tail[8 - 2 * cell + j] != tail[8 - cell + j]) repeat = false;
            if (repeat) return true;
        }
        return false;
    }

    /// <summary>
    /// The collapsed two-pitch alternation depth that would end at
    /// <paramref name="candidate"/> placed at position <paramref name="i"/>: the length
    /// of the maximal trailing collapsed subsequence using exactly two distinct degrees
    /// in strict alternation (X-Y-X-Y-…, candidate last). Depth 3 is the simple
    /// returning neighbor; the corpus's tenor-scope ceiling is 5 (D279 second
    /// amendment). Adjacent equal degrees collapse to one sounding, matching
    /// <see cref="WouldRepeatCollapsedCell"/>'s stream.
    /// </summary>
    private static int CollapsedAlternationDepth(int[] degrees, int i, int candidate)
    {
        int x = candidate;
        int last = candidate;
        int depth = 1;
        int? y = null;
        for (int idx = i - 1; idx >= 0; idx--)
        {
            int d = degrees[idx];
            if (d == last) continue; // collapse the repetition
            if (y is null)
            {
                y = d;
            }
            else
            {
                int expected = last == x ? y.Value : x;
                if (d != expected) break;
            }
            depth++;
            last = d;
        }
        return depth;
    }

    /// <summary>
    /// The deepest collapsed two-pitch alternation anywhere in a finished degree
    /// sequence — the corpus probe's own measure (adjacent equal degrees collapse to
    /// one sounding; a segment is X-Y-X-Y-… on exactly two degrees; its depth is its
    /// collapsed length). Used by the authored-material gate to hold ASSEMBLED corpus
    /// supplies to the same recitation cycling ceiling the walker honors (D279 second
    /// amendment): seed 666's depth-9 oscillation was a concatenated cento whose
    /// slice-join cycled past anything a single corpus word does.
    /// Internal for direct unit testing (InternalsVisibleTo Zylafaun.Tests).
    /// </summary>
    internal static int DeepestCollapsedTwoPitchAlternation(ImmutableArray<int> degrees)
    {
        if (degrees.IsDefaultOrEmpty) return 0;
        var c = new List<int>(degrees.Length);
        foreach (int d in degrees)
            if (c.Count == 0 || c[^1] != d)
                c.Add(d);
        int deepest = 0, i = 0;
        while (i + 2 < c.Count)
        {
            if (c[i + 2] != c[i] || c[i + 1] == c[i]) { i++; continue; }
            int x = c[i], y = c[i + 1];
            int j = i + 2;
            while (j + 1 < c.Count && c[j + 1] == (c[j] == x ? y : x))
                j++;
            deepest = Math.Max(deepest, j - i + 1);
            i = j; // the segment's last note may seed the next
        }
        return deepest;
    }

    /// <summary>
    /// Maps the conjunct-dominance <paramref name="dial"/> in [0,1] to one of the
    /// <see cref="ConjunctRegimes"/> (ordered loosest → strictest), interpolating
    /// stochastically between adjacent regimes. The dial spans the regime list: 0 → the
    /// first (no constraint), 1 → the last (strictest). At a fractional position the
    /// STRICTER of the two bracketing regimes is chosen with probability equal to the
    /// fraction, so expected strictness rises continuously as the dial turns up. No rng
    /// is consumed at the exact regime steps (notably dial 0 and 1), keeping those
    /// endpoints byte-stable.
    /// </summary>
    private static (int window, int budget) SelectConjunctRegime(
        double dial, Random rng, System.Collections.Immutable.ImmutableArray<ConjunctRegime> regimes)
    {
        if (regimes.IsDefaultOrEmpty)
            return (0, -1);
        double t = Math.Clamp(dial, 0.0, 1.0) * (regimes.Length - 1);
        int lo = (int)Math.Floor(t);
        if (lo >= regimes.Length - 1)
            return (regimes[^1].Window, regimes[^1].Budget);
        double frac = t - lo;
        if (frac <= 0.0)
            return (regimes[lo].Window, regimes[lo].Budget);
        var pick = rng.NextDouble() < frac ? regimes[lo + 1] : regimes[lo];
        return (pick.Window, pick.Budget);
    }

    /// <summary>
    /// Counts how many of the last <paramref name="window"/> intervals would be
    /// disjunct (a third or larger) if <paramref name="candidate"/> were placed at
    /// position <paramref name="i"/>. The most recent interval is
    /// <c>candidate - degrees[i-1]</c>; earlier ones read off the already-filled
    /// array. Stops early at the start of the word. Used by the conjunct-dominance
    /// budget.
    /// </summary>
    private static int DisjunctCountInWindow(int[] degrees, int i, int candidate, int window)
    {
        int count = 0;
        for (int k = 0; k < window; k++)
        {
            int hi = i - k;
            if (hi - 1 < 0) break;
            int upper = hi == i ? candidate : degrees[hi];
            if (System.Math.Abs(upper - degrees[hi - 1]) >= 2)
                count++;
        }
        return count;
    }

    /// <summary>
    /// Mod-7 position of a scale degree (octave-folded), matching the analyzer's
    /// structural-tone test: the final is any degree with <c>Mod7 == 0</c>.
    /// </summary>
    private static int Mod7(int degree)
    {
        int r = degree % 7;
        return r < 0 ? r + 7 : r;
    }

    /// <summary>
    /// Returns the pool pitch nearest to the given target degree.
    /// </summary>
    // ISS-071 Stage 3a-2 — the opening's start degree drawn from the phrase type's
    // resolved entry window, biased to the directionally-appropriate edge: the LOW edge
    // for an ascent (a Deep Intonation opens sub-final and climbs), the HIGH edge for a
    // descent. A single seeded draw keeps a little variety within a multi-degree window
    // while keeping the directional edge dominant (~70%). Caller snaps to the pool.
    private static int PickEntryStart(
        PhraseRealizationContract phraseContract, double ascentBias, Random rng)
    {
        int lo = Math.Min(phraseContract.Entry.MinPitch, phraseContract.Entry.MaxPitch);
        int hi = Math.Max(phraseContract.Entry.MinPitch, phraseContract.Entry.MaxPitch);
        int fromEdge = hi <= lo ? 0 : (rng.Next(10) < 7 ? 0 : 1);
        return ascentBias < 0 ? hi - fromEdge : lo + fromEdge;
    }

    private static int NearestInPool(ImmutableArray<int> pool, int target)
    {
        int best = pool[0];
        int bestDist = Math.Abs(best - target);

        for (int i = 1; i < pool.Length; i++)
        {
            int dist = Math.Abs(pool[i] - target);
            if (dist < bestDist)
            {
                best = pool[i];
                bestDist = dist;
            }
        }

        return best;
    }

    /// <summary>
    /// Selects a pitch from the pool according to the pre-computed weight distribution.
    /// </summary>
    private static int WeightedSelect(
        ImmutableArray<int> pool, double[] weights, double totalWeight, Random rng)
    {
        double r = rng.NextDouble() * totalWeight;
        double cumulative = 0;

        for (int p = 0; p < pool.Length; p++)
        {
            cumulative += weights[p];
            if (r <= cumulative)
                return pool[p];
        }

        // Floating-point edge case: return last non-zero-weighted entry
        return pool[^1];
    }
}
