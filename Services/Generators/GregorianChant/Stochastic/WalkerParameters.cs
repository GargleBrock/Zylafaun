using System;
using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic;

/// <summary>
/// One conjunct-dominance regime: within any span of <see cref="Window"/> consecutive
/// intervals at most <see cref="Budget"/> may be disjunct (a third or larger).
/// <c>Budget &lt; 0</c> means "no constraint".
/// </summary>
public sealed record ConjunctRegime(int Window, int Budget);

/// <summary>
/// EVERY tunable number the stochastic walker (<see cref="StochasticWordGenerator"/>)
/// consults, collected in one record (D229, 2026-08-24 — his order: "collect all the
/// inputs to the walker in one place and make those knob candidates real functional
/// knobs"). The defaults reproduce the walker's historical literals exactly, so a
/// default-valued record generates byte-identical output.
///
/// <para>Layering (D229: the record carries the full override chain from the start):
/// the SUITE stores a complete record (<c>ChantSuiteNode.WalkerParameters</c>); a UNIT
/// may carry a sparse <see cref="WalkerParameterOverrides"/>; a PHRASE may carry one on
/// its <see cref="PhraseContourOverrides.Walker"/>. Resolution applies unit onto suite,
/// then phrase onto that, via <see cref="WalkerParameterOverrides.Apply"/>. The resolved
/// record travels as the ambient <see cref="Current"/> under <see cref="BeginScope"/>
/// (the same scoped save/restore bracket the contour dials use; the generation loop is
/// single-threaded), and an explicit record passed to
/// <see cref="StochasticWordGenerator.Generate"/> always wins over the ambient one.</para>
///
/// <para>The two historical dials — conjunct dominance and repercussion — are NOT
/// fields here: they already have their own suite/unit/phrase chain, recipe capture and
/// sliders (<see cref="ConjunctDominanceParameters"/>, <see cref="RepercussionParameters"/>).
/// The Walker tab shows them beside these knobs so everything is visible in one place.</para>
/// </summary>
public sealed record WalkerParameters
{
    public WalkerMotionParameters Motion { get; init; } = new();
    public WalkerIntervalWeights IntervalWeights { get; init; } = new();
    public WalkerRecitationParameters Recitation { get; init; } = new();
    public WalkerRegisterParameters Register { get; init; } = new();
    public WalkerGravityParameters Gravity { get; init; } = new();
    public WalkerOpeningParameters Opening { get; init; } = new();
    public WalkerEngineParameters Engine { get; init; } = new();
    public WalkerOrdinaryWordParameters OrdinaryWords { get; init; } = new();
    public WalkerClosingWordParameters ClosingWords { get; init; } = new();
    public WalkerMedialCadenceWordParameters MedialCadenceWords { get; init; } = new();
    public WalkerWordEndingParameters WordEndings { get; init; } = new();

    /// <summary>The fresh-suite record: every knob at its original literal, with ONE
    /// deliberate divergence from a bare <c>new()</c> — the recitation-ornament cycling
    /// cap takes the corpus ceiling 5 here, while the bare record's 0 (uncapped) is what
    /// every pre-knob recipe rehydrates to, preserving byte-identical regeneration
    /// (D279 second amendment, 2026-09-04).</summary>
    public static WalkerParameters Default { get; } = new()
    {
        Recitation = new WalkerRecitationParameters
        {
            OrnamentAlternationDepthCap =
                WalkerRecitationParameters.CorpusOrnamentAlternationDepthCap
        }
    };

    /// <summary>
    /// The ambient resolved record generation runs under. Set ONLY through
    /// <see cref="BeginScope"/> (or by a windowless caller that brackets its own run);
    /// outside any scope it is <see cref="Default"/>, which reproduces the historical
    /// walker exactly.
    /// </summary>
    public static WalkerParameters Current { get; private set; } = Default;

    /// <summary>
    /// Sets <see cref="Current"/> for the duration of a generation bracket and restores
    /// the prior value on dispose. Same single-threaded save/restore contract as
    /// <see cref="PhraseContourScope"/>.
    /// </summary>
    public static WalkerScope BeginScope(WalkerParameters parameters) => new(parameters);

    public sealed class WalkerScope : IDisposable
    {
        private readonly WalkerParameters _saved;
        private bool _disposed;

        internal WalkerScope(WalkerParameters parameters)
        {
            _saved = Current;
            Current = parameters ?? Default;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Current = _saved;
        }
    }
}

/// <summary>Leap grammar magnitudes. Defaults are the walker's historical constants.</summary>
public sealed record WalkerMotionParameters
{
    /// <summary>Smallest interval counted as a leap, in scale degrees (default 3 = a fourth).</summary>
    public int LeapThreshold { get; init; } = StochasticWordGenerator.LeapThreshold;

    /// <summary>Hard single-interval ceiling in scale degrees (default 4 = a fifth; LEAP-MAX-01).</summary>
    public int MaxLeap { get; init; } = StochasticWordGenerator.MaxLeap;

    /// <summary>Contrary conjunct degrees owed after a fifth (default 3).</summary>
    public int FifthLeapDebt { get; init; } = StochasticWordGenerator.FifthLeapDebt;

    /// <summary>Contrary conjunct degrees owed after a fourth (default 1).</summary>
    public int FourthLeapDebt { get; init; } = StochasticWordGenerator.FourthLeapDebt;

    /// <summary>Tenor soundings that discharge the intonation fifth's debt (default 2).</summary>
    public int IntonationDischargeSoundings { get; init; } = StochasticWordGenerator.IntonationDischargeSoundings;

    /// <summary>
    /// The conjunct-dominance regimes, LOOSEST to STRICTEST; the conjunct dial
    /// interpolates stochastically across them (dial 0 = first, dial 1 = last).
    /// </summary>
    public ImmutableArray<ConjunctRegime> ConjunctRegimes { get; init; } =
        [new(0, -1), new(4, 2), new(3, 1), new(4, 1)];
}

/// <summary>Soft multipliers by interval class and leap aftermath. The interval-class
/// defaults are CORPUS-MEASURED (D248, 2026-08-26, WALKER_CORPUS_DEFAULTS.md): move
/// shares of the 655 known-mode melodies, Step anchored at the hand 3.0; per-mode
/// values clustered tightly, so the global values land (his 3b). The pre-D248 hand
/// values were Third 1.5 / Fourth 0.30 / Fifth 0.12. The leap-aftermath factors below
/// them stay hand values.</summary>
public sealed record WalkerIntervalWeights
{
    /// <summary>Weight multiplier for a step or repetition (the D248 anchor: measured
    /// shares are scaled so Step keeps 3.0).</summary>
    public double Step { get; init; } = 3.0;

    /// <summary>Weight multiplier for a third (corpus-measured 0.715 on the D295-repaired corpus, 0.716 before it; hand was 1.5).</summary>
    public double Third { get; init; } = 0.715;

    /// <summary>Weight multiplier for a fourth (corpus-measured 0.137; hand was 0.30).</summary>
    public double Fourth { get; init; } = 0.137;

    /// <summary>Weight multiplier for a fifth (corpus-measured 0.06; hand was 0.12).</summary>
    public double Fifth { get; init; } = 0.06;

    /// <summary>Bonus multiplier for the contrary step right after a leap (default 2.5).</summary>
    public double LeapCompensationStep { get; init; } = 2.5;

    /// <summary>Damping of an immediate bounce-return to a note left by a THIRD, upward flight (default 0.50).</summary>
    public double BounceThirdOffTop { get; init; } = 0.50;
    /// <summary>Same, downward flight (default 0.85).</summary>
    public double BounceThirdOffBottom { get; init; } = 0.85;
    /// <summary>Bounce-return damping after a FOURTH, upward flight (default 0.35).</summary>
    public double BounceFourthOffTop { get; init; } = 0.35;
    /// <summary>Same, downward flight (default 0.65).</summary>
    public double BounceFourthOffBottom { get; init; } = 0.65;
    /// <summary>Bounce-return damping after a FIFTH or wider, upward flight (default 0.15).</summary>
    public double BounceWideOffTop { get; init; } = 0.15;
    /// <summary>Same, downward flight (default 0.45).</summary>
    public double BounceWideOffBottom { get; init; } = 0.45;

    /// <summary>D574 (2026-12-11). True (the default): in modes 3, 4, 7 and 8 a note that would
    /// complete an F-and-B figure — an F and a B a tritone apart with one note between them, such as
    /// F A B or B G F — is weighed by <see cref="Grammar.FAndBFigures"/>, fitted so the walker sings
    /// these figures about as seldom as the antiphons do; so is the join move into a walked word,
    /// the last note of the word before in view. False: no rule looks two notes back, as before.
    /// The other modes are the same either way.</summary>
    public bool FAndBAsInTheAntiphons { get; init; } = true;
}

/// <summary>Recitation (repercussion) mechanics beyond the dial itself.</summary>
public sealed record WalkerRecitationParameters
{
    /// <summary>Cap on consecutive soundings of the reciting tone at intermediate dials
    /// (default 3, D248 corpus P95; lifted at dial 1). Since 2026-09-04 it binds the
    /// forcing draw as well as the weighted candidate.</summary>
    public int RunMax { get; init; } = StochasticWordGenerator.RepercussionRunMax;

    /// <summary>Repercussion candidate weight = Scale × (Base + DialScale × dial). Default scale 3.0.</summary>
    public double WeightScale { get; init; } = 3.0;
    /// <summary>See <see cref="WeightScale"/>. Default base 0.5.</summary>
    public double WeightBase { get; init; } = 0.5;
    /// <summary>See <see cref="WeightScale"/>. Default dial scale 1.5.</summary>
    public double WeightDialScale { get; init; } = 1.5;

    /// <summary>Damping of the move from the tenor up to its upper neighbor (default 0.5; neighbor economy).
    /// Non-recitation words only since D279 — a recitation word's upward departure takes the
    /// ornament depart weights below instead.</summary>
    public double UpperNeighborAtTenorFactor { get; init; } = StochasticWordGenerator.UpperNeighborAtTenorFactor;

    // ── D279 (2026-09-03): the above-tenor event in a RECITATION word is a returning
    // ornament with a corpus-measured profile, not free contour. Departure weights bias
    // how far above the tenor the line leaves (measured excursion peaks: one step 55%,
    // two steps 34%, three+ 11%); continuation weights bias what a note above the tenor
    // does next (measured: returns TO the tenor ~57%, stays above ~31%, passes below
    // ~12%). First amendment (2026-09-03, his overruling "adjusts to fit the corpus.
    // My ruling overruled."): the MEASURED OUTPUT fits the corpus shares — the
    // conjunct budget and the period-2 wobble bans yield inside the ornament (see
    // WalkStepEvaluator), and every default below is CALIBRATED so the walker's
    // aggregate output reproduces the corpus shares. The knob values are therefore
    // NOT the shares themselves: each multiplies on top of the interval-weight
    // grammar (which already favors steps) and of candidate-class sizes (the return
    // is one candidate, stay-above several).
    //
    // Recalibrated 2026-09-04 (audit 2001): the DEPARTURE RATE — how often a tenor
    // note leaves upward at all — is now fitted too (corpus, recitation-like words:
    // 15.1% of tenor notes; the walker previously sat at ~4%), jointly with both
    // mixes, after the forcing run-cap repair. Fit measured over modes 1–8 × 250
    // seeds: rate 15.1%, departures 55/34/11, continuations 57/31/12 — on the
    // corpus at sampling-noise level; tenor-scope depth-4 neighbor cycles emerge
    // at ~13% of alternations (corpus 9%). Each is his knob. Recitation
    // (Sustained) words only — every other word kind keeps the general register
    // weighting.

    /// <summary>Recitation ornament: weight of departing the tenor upward by ONE step
    /// (calibrated 0.32 → departure rate 15.1% with step share ~55%, the corpus's numbers).</summary>
    public double OrnamentDepartStepWeight { get; init; } = 0.32;

    /// <summary>Recitation ornament: weight of departing the tenor upward by a THIRD
    /// (calibrated 1.4 → measured share ~34%, the corpus's 34%).</summary>
    public double OrnamentDepartThirdWeight { get; init; } = 1.4;

    /// <summary>Recitation ornament: weight of departing the tenor upward by a FOURTH or more
    /// (calibrated 5.4 → measured share ~11%, the corpus's 11%; the large value offsets
    /// the interval grammar's own leap damping).</summary>
    public double OrnamentDepartWideWeight { get; init; } = 5.4;

    /// <summary>Recitation ornament, above the tenor: weight of the candidate returning EXACTLY TO
    /// the tenor (calibrated 1.3 → measured return share ~57%, the corpus's 57%).</summary>
    public double OrnamentReturnToTenorWeight { get; init; } = 1.3;

    /// <summary>Recitation ornament, above the tenor: weight of candidates STAYING above the tenor
    /// (calibrated 0.15 → measured share ~31%, the corpus's 31%).</summary>
    public double OrnamentStayAboveWeight { get; init; } = 0.15;

    /// <summary>Recitation ornament, above the tenor: weight of candidates passing BELOW the tenor
    /// (calibrated 1.55 → measured share ~12%, the corpus's 12%; every below-tenor candidate is
    /// also a leap, so the large value offsets the interval grammar's leap damping).</summary>
    public double OrnamentBelowTenorWeight { get; init; } = 1.55;

    /// <summary>The corpus's tenor-scope two-pitch cycling ceiling: collapsed depth 5
    /// (X-Y-X-Y-X). Measured 2026-09-04 over the 658 mode-known chants: of 413
    /// tenor-scope alternation segments, depth 5 appears in 1.7% and depth 6 never.</summary>
    public const int CorpusOrnamentAlternationDepthCap = 5;

    /// <summary>D279 second amendment (2026-09-04): cap on the collapsed two-pitch
    /// alternation depth licensed INSIDE the recitation ornament scope — the region
    /// where the period-2 wobble bans yield, so only there can cycling run deep. Depth
    /// counts collapsed soundings (5 = X-Y-X-Y-X); a candidate that would extend an
    /// alternation past the cap is hard-refused. 0 = uncapped — the bare-record value
    /// every pre-knob recipe rehydrates to, so stored assets regenerate byte-identically;
    /// a fresh suite takes the corpus ceiling via
    /// <see cref="WalkerParameters.Default"/>.</summary>
    public int OrnamentAlternationDepthCap { get; init; } = 0;
}

/// <summary>Register containment decays and pulls.</summary>
public sealed record WalkerRegisterParameters
{
    /// <summary>Geometric decay per degree above a word's register ceiling (default 0.35).</summary>
    public double TrespassDecay { get; init; } = StochasticWordGenerator.RegisterTrespassDecay;

    /// <summary>Geometric decay per degree below the finalis in authentic-mode recitation (default 0.5).</summary>
    public double SubfinalHomingDecay { get; init; } = StochasticWordGenerator.SubfinalHomingDecay;

    /// <summary>Scarcity damping for candidates on the mode's mutable B step (default 0.6).</summary>
    public double MutableDegreeScarcityFactor { get; init; } = StochasticWordGenerator.MutableDegreeScarcityFactor;

    /// <summary>Above the tenor: bonus for returning to/below it (default 1.5).</summary>
    public double AboveTenorReturnFactor { get; init; } = 1.5;

    /// <summary>Above the tenor: bonus for any downward move (default 1.3).</summary>
    public double AboveTenorDescentFactor { get; init; } = 1.3;
}

/// <summary>Directional bias and target-convergence shaping.</summary>
public sealed record WalkerGravityParameters
{
    /// <summary>Strength of the profile's ascent/descent bias: weight × (1 + bias × this). Default 0.5.</summary>
    public double AscentBiasStrength { get; init; } = 0.5;

    /// <summary>
    /// D443 twenty-first amendment (his "1, build it" 2026-12-12): how far the Registral Bias
    /// moves each phrase's highest note, as a multiple of the antiphons' own reach
    /// (<see cref="Modal.RegistralCrest.SpanFor"/>: at Bias +1 and this at 1 the phrase's apex
    /// word climbs as far above the reciting tone as the highest tenth of the antiphons'
    /// phrases stand, and at Bias −1 the walked words are held to the reciting tone, where the
    /// lowest tenth stand). 0 = the Bias neither lifts nor holds (the lean of the moves alone,
    /// as before the amendment). Default 1.
    /// </summary>
    public double RegistralCrestReach { get; init; } = 1.0;

    /// <summary>
    /// D443 twenty-first amendment: under a settling breath (Registral Bias below 0), the weight
    /// of each scale step a note stands above the height the phrase is held under. Default 0.1.
    /// </summary>
    public double RegistralHoldDecay { get; init; } = 0.1;

    /// <summary>
    /// D443 twenty-first amendment: the most notes a phrase's apex word is given to climb to its
    /// crest by step and come back to its last note. Default 9.
    /// </summary>
    public int RegistralCrestWordMaxNotes { get; init; } = 9;

    /// <summary>Target gravity: weight × max(Floor, 1 − distance × Slope × progress). Default slope 0.15.</summary>
    public double TargetGravitySlope { get; init; } = 0.15;
    /// <summary>See <see cref="TargetGravitySlope"/>. Default floor 0.1.</summary>
    public double TargetGravityFloor { get; init; } = 0.1;

    /// <summary>Last-note gravity: weight × max(Floor, 1 − distance × Slope). Default slope 0.3.</summary>
    public double FinalNoteGravitySlope { get; init; } = 0.3;
    /// <summary>See <see cref="FinalNoteGravitySlope"/>. Default floor 0.05.</summary>
    public double FinalNoteGravityFloor { get; init; } = 0.05;
}

/// <summary>Phrase-initial intonation drawing.</summary>
public sealed record WalkerOpeningParameters
{
    /// <summary>Draw weight for opening ON the finalis (corpus-measured 8, D248 —
    /// unchanged; 51% of corpus melodies start on the final).</summary>
    public int FinalisStartWeight { get; init; } = 8;
    /// <summary>Draw weight for opening on the mediant (corpus-measured 4, D248;
    /// hand was 7 — above-final starts are 27% of the corpus).</summary>
    public int MediantStartWeight { get; init; } = 4;
    /// <summary>Draw weight for opening on the subfinal, where permitted
    /// (corpus-measured 3, D248; hand was 5 — below-final starts are 22%).</summary>
    public int SubfinalStartWeight { get; init; } = 3;

    /// <summary>
    /// Openings draw their note budget as the MAX of two uniform draws (so the 2-note
    /// direct-fifth intonation is the rare draw, not a coin flip). Default true.
    /// Turning this off changes the rng draw count, so it changes output for a seed.
    /// </summary>
    public bool DrawBudgetAsMaxOfTwoUniforms { get; init; } = true;

    /// <summary>
    /// D435 second amendment (2026-11-21). True (the default): the antiphon's opening word (an
    /// Initium with no word before it and no count set by the caller) draws its note count from
    /// the corpus's opening words of its mode, one to ten (<see cref="Grammar.OpeningWordNoteCounts"/>);
    /// and, while "Opening word reaches the reciting tone" is on, an opening word of one or two
    /// notes with no end anchor ends on its drawn last note, a two-note one starting on a first
    /// note drawn from the corpus's two-note openings of the mode that end there (where none
    /// fits, the final, then the reciting tone, as before). False: two to four notes, the
    /// larger of two draws (<see cref="DrawBudgetAsMaxOfTwoUniforms"/>), and a two-note opening
    /// the final, then the reciting tone, as before.
    /// </summary>
    public bool NoteCountFromCorpus { get; init; } = true;

    /// <summary>
    /// D435 EIGHTH AMENDMENT (2026-12-09). True (the default), and only while
    /// <see cref="NoteCountFromCorpus"/> is on: the antiphon's opening word draws its note count from
    /// the corpus's opening words of its mode BEFORE THE SAME KIND OF WORD as the one after it (a
    /// closing word, a medial cadence word, any other), with NO UPPER LIMIT
    /// (<see cref="Grammar.OpeningWordNoteCounts.Draw(int, Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind?, Random)"/>);
    /// the unit strategy no longer holds the opening word to ten notes; and whether an opening word
    /// of four notes or more must sound the reciting tone is drawn apart for four to ten notes and for
    /// eleven or more (<see cref="Grammar.OpeningWordReach.Share"/>). Before, every opening longer
    /// than ten notes (22% of the corpus's; mode 1 40%, mode 4 46%) was drawn and held as ten, so the
    /// walker's opening words were 12% short (mode 1 7.2 notes, corpus 9.2). False: as before.
    /// </summary>
    public bool LengthByNextWord { get; init; } = true;

    /// <summary>
    /// D435 fourth amendment (a) (2026-11-22). True (the default), and only while
    /// <see cref="NoteCountFromCorpus"/> and "Opening word reaches the reciting tone" are on: a
    /// three-note opening word with no end anchor is a three-note opening word of the corpus as
    /// written, by mode and the kind of word after it (<see cref="Grammar.OpeningWordReach.DrawThreeNoteOpening"/>);
    /// where the corpus has fewer than twenty such words, it is walked as before. False: walked.
    /// </summary>
    public bool ThreeNoteOpeningFromCorpus { get; init; } = true;

    /// <summary>
    /// D435 fifth amendment (2026-11-22). True (the default), and only on the D435 first amendment's
    /// path ("Opening word reaches the reciting tone" on): an opening word of four notes or more with
    /// no word before it starts on a first note drawn from the corpus's opening words of its mode
    /// and next kind that sound the reciting tone, or that never do, as its draw says
    /// (<see cref="Grammar.OpeningWordReach.DrawFirstNote"/>; under twenty such words, as before); the
    /// phrase type's entry window and the start roll no longer place it, and a corpus initium figure
    /// that does not begin there is drawn again (or left out). False: as before.
    /// </summary>
    public bool FirstNoteFromCorpus { get; init; } = true;

    /// <summary>
    /// D435 sixth amendment (2026-11-22). True (the default), with "First note from the corpus" and
    /// "Opening last note by whether it reaches" on: an opening word of four notes or more with no
    /// word before it takes its FIRST, HIGHEST AND LAST NOTES TOGETHER from one of the corpus's
    /// opening words of its mode and next kind that sound the reciting tone, or that never do, as its
    /// draw says (<see cref="Grammar.OpeningWordReach.DrawShape"/>; under twenty such words, the
    /// separate draws stand); the walk never goes above that highest note, must reach it, and has
    /// three times the tries. False: as before.
    /// </summary>
    public bool HighestNoteFromCorpus { get; init; } = true;

    /// <summary>
    /// D435 sixth amendment (2026-11-22). True (the default): inside an opening word a note repeating
    /// the one before it in a run of that one pitch is not refused as a repeated cell (four of a
    /// pitch made a repeated two-note cell), so a run stops only at <see cref="RepeatRunMax"/>. The
    /// corpus's opening words of four notes or more sound one pitch four times or more in a row in
    /// 8.9% of them (in the generator's mix of modes), the walker's none. False: as before.
    /// </summary>
    public bool LongRuns { get; init; } = true;

    /// <summary>D435 fifth amendment (2026-11-22): the weight of a note repeating the one before it
    /// inside an opening word of three notes or more, the last note apart (as D524 lets an ordinary
    /// word repeat). Calibrated so the walker's opening words of four notes or more repeat as the
    /// corpus's do (none 12.0%, one 29.6%, two 26.5%, three or more 31.9%). 0 = refused, as before.
    /// D435 seventh amendment (2026-11-22): 2.0 (it was 3.0), fitted again with the second-note and
    /// last-note weights once runs of one pitch were let go on (sixth amendment).</summary>
    public double RepeatWeight { get; init; } = 2.0;

    /// <summary>D435 seventh amendment (2026-11-22): the weight of an opening word's SECOND note
    /// repeating its first (an opening that starts by reciting on one pitch): the corpus's long
    /// opening words do so 43.3% of the time, the walker's at the one weight 22.9%. Set equal to
    /// <see cref="RepeatWeight"/> for the one weight, as before.</summary>
    public double SecondNoteRepeatWeight { get; init; } = 11.0;

    /// <summary>D435 fifth amendment: the weight of an opening word's last note repeating the one
    /// before it. 0 = refused, as before. D435 seventh amendment: 7.5 (it was 3.2; the corpus's long
    /// opening words repeat their last note 38.5% of the time, the walker's 30.6%).</summary>
    public double LastNoteRepeatWeight { get; init; } = 7.5;

    /// <summary>D435 fifth amendment: the most soundings of one pitch in a row inside an opening word.
    /// D435 sixth amendment: 12 (it was 4, which the repeated-cell rule held to 3); the corpus runs to
    /// eleven.</summary>
    public int RepeatRunMax { get; init; } = 12;

    // ── The corpus initium figure table (D248, his 1b(i); renamed from
    // "incipit" under D287 — these are opening-word-scale formulas, initium
    // material, not the mode-establishing incipit span. The JSON names stay
    // the original strings so every stored recipe rehydrates unchanged.) ─────

    /// <summary>
    /// When true (the default), a phrase-initial Opening word with no previous
    /// tail draws its first notes from the mode's corpus initium figure table:
    /// with probability equal to the table's measured coverage the opening IS a
    /// measured figure (weighted by corpus frequency), and with the remaining
    /// probability the walker's own opening mechanism runs (the fallback his
    /// 1b(i) named). False restores the pre-D248 mechanism entirely.
    /// </summary>
    [JsonPropertyName("UseCorpusIncipitFigures")]
    public bool UseCorpusInitiumFigures { get; init; } = true;

    /// <summary>Length of the drawn initium figures, in notes (default 3 — the
    /// measured 3-note tables cover 82.6% of corpus openings globally).</summary>
    [JsonPropertyName("IncipitFigureLength")]
    public int InitiumFigureLength { get; init; } = 3;

    /// <summary>A figure must open at least this many corpus melodies of the
    /// mode to enter its table (default 3; rarer openings are the fallback mass).</summary>
    [JsonPropertyName("IncipitFigureMinCount")]
    public int InitiumFigureMinCount { get; init; } = 3;

    /// <summary>A mode with fewer known-mode corpus melodies than this uses the
    /// GLOBAL figure table instead of its own (default 30 — his 3b thin-mode
    /// fallback; mode 6 has 15).</summary>
    [JsonPropertyName("IncipitFigureMinMelodiesPerMode")]
    public int InitiumFigureMinMelodiesPerMode { get; init; } = 30;
}

/// <summary>Retry envelope.</summary>
public sealed record WalkerEngineParameters
{
    /// <summary>Whole-word retry attempts against the obligation scorer before the single-finalis fallback (default 10).</summary>
    public int MaxRetries { get; init; } = StochasticWordGenerator.MaxRetries;
}

/// <summary>D529 (2026-11-19): the closing word (Termination) — its note count; D529 first
/// amendment (2026-11-21): the closing word drawn by the note before it.</summary>
public sealed record WalkerClosingWordParameters
{
    /// <summary>True (the default): a closing word's whole note count is drawn from the corpus's
    /// closing words of its mode and place (<see cref="Grammar.ClosingWordNoteCounts"/>): the
    /// cadence cell is the longest of its set that fits, the walked approach takes the rest, and
    /// a draw of one note is the final alone. False: a three-note approach in front of the cell
    /// the plan chose, as before D529.</summary>
    public bool NoteCountFromCorpus { get; init; } = true;

    /// <summary>True (the default), and only while <see cref="NoteCountFromCorpus"/> is true: the
    /// closing word is drawn from the corpus's closing words of its mode and place that follow the
    /// note the word before ends on (<see cref="Grammar.ClosingWordsByNoteBefore"/>): a word of one
    /// to three notes is taken as the corpus wrote it, a longer one gives its note count and first
    /// note, the walk starts on that note and the cadence figure follows. Where the corpus holds
    /// fewer than twenty such words the word is made as D529 makes it. False: as D529 was first
    /// built.</summary>
    public bool DrawnByTheNoteBefore { get; init; } = true;
}

/// <summary>D532 (2026-11-19): how a walked word's end is chosen, before a cadence word and at
/// a phrase's end.</summary>
public sealed record WalkerWordEndingParameters
{
    /// <summary>True (the default): an ordinary word's drawn last note comes from the corpus's
    /// ordinary words before the same kind of word as the one that follows it (a closing word, a
    /// medial cadence word, any other; <see cref="Grammar.BodyWordLastNotes.DrawBefore"/>).
    /// False: from every ordinary word alike, as before D532.</summary>
    public bool LastNoteByNextWord { get; init; } = true;

    /// <summary>False (the default): a walked word before a cadence word is NOT steered to the
    /// cadence figure's first note; it ends on its own drawn note and the cadence word's walked
    /// notes (or the seam rule) make the join. True: steered, as before D532. A word the
    /// word-morphology profile makes is steered either way (not measured without it).</summary>
    public bool SteerToCadenceFigure { get; init; } = false;

    /// <summary>False (the default): a phrase's last walked note keeps the note it was drawn or
    /// walked to. True: it is pulled into the phrase type's target window, as before D532.</summary>
    public bool PullPhraseEndIntoWindow { get; init; } = false;

    /// <summary>D435 first amendment (2026-11-20). True (the default): the antiphon's opening word
    /// (the Initium) must REACH the reciting tone — a word of three notes or more sounds it at least
    /// once — and ends on a last note drawn from the corpus's opening words of its mode by the kind
    /// of word after it (<see cref="Grammar.OpeningWordLastNotes.DrawBefore"/>). False: the opening
    /// word of a rising phrase ENDS on the reciting tone, as D435 was first built.</summary>
    public bool OpeningWordReachesRecitingTone { get; init; } = true;

    /// <summary>D435 third amendment (2026-11-22). True (the default), and only while
    /// <see cref="OpeningWordReachesRecitingTone"/> is true: an opening word of three notes or more
    /// must sound the reciting tone only as often as the corpus's opening words do, by its mode,
    /// its length (three notes, or four or more) and the kind of word after it
    /// (<see cref="Grammar.OpeningWordReach"/>: before an ordinary word nearly always, before a
    /// closing word about one time in three, in mode 1 about one in nine); when it need not, it
    /// only ends on its drawn last note. False: every such opening word must sound it, as the D435
    /// first amendment was built.</summary>
    public bool OpeningWordReachesItAsOftenAsTheCorpus { get; init; } = true;

    /// <summary>D435 fourth amendment (b) (2026-11-22). True (the default), and only while
    /// <see cref="OpeningWordReachesItAsOftenAsTheCorpus"/> is true: an opening word of three notes or
    /// more that need not sound the reciting tone must not sound it (a walk that does is drawn again;
    /// if every try does, the one ending nearest its drawn note is kept), and never takes it as its
    /// drawn last note; one of four notes or more takes its last note from the corpus's opening words
    /// of its mode and next kind that sound the reciting tone, or that never do, as its draw says
    /// (<see cref="Grammar.OpeningWordReach.DrawLastNote"/>; under twenty such words, drawn as before).
    /// False: as the D435 third amendment was built.</summary>
    public bool OpeningLastNoteByWhetherItReaches { get; init; } = true;
}

/// <summary>D530 (2026-11-19): the medial cadence word (Mediatio) — its note count.</summary>
public sealed record WalkerMedialCadenceWordParameters
{
    /// <summary>True (the default): a medial cadence word's whole note count is drawn from the
    /// corpus's medial cadence words of its mode (<see cref="Grammar.MedialCadenceWordNoteCounts"/>):
    /// the cadence cell is the longest of its set that fits, the walked approach takes the rest,
    /// and a draw of one note is the reciting tone alone. False: a three-note approach in front of
    /// the cell the plan chose, as before D530.</summary>
    public bool NoteCountFromCorpus { get; init; } = true;
}

/// <summary>
/// D524 (2026-11-18): the ordinary (Body) word — its note count and its repeated notes. Before
/// D524 a Body word took three to six notes drawn evenly and the walk refused any note repeating
/// the one before it (the recitation alone could repeat); the corpus's Body words average 3.31
/// notes, and 12.4% of their notes repeat the note before. The two repeat weights are CALIBRATED so
/// the generated antiphons' Body words fit the corpus's shares (see each); like the recitation
/// ornament weights they multiply on top of the walker's other weights, so the values are not the
/// shares themselves.
/// </summary>
public sealed record WalkerOrdinaryWordParameters
{
    /// <summary>True (the default): a Body word's note count is drawn from the corpus's Body words
    /// of its mode (<see cref="Grammar.BodyWordNoteCounts"/>), shifted by texture as the old range
    /// was (Recitative three quarters, Ornate one more). False: the old even draw, three to six.</summary>
    public bool NoteCountFromCorpus { get; init; } = true;

    /// <summary>D525 (2026-11-18). True (the default): a Body word that opens a phrase starts on a
    /// note drawn from the corpus's phrase-opening Body words of its mode
    /// (<see cref="Grammar.BodyWordOpeningNotes"/>), and the phrase type's entry window does not
    /// move it. False: the old start on the mediant, moved into the window.</summary>
    public bool OpeningNoteFromCorpus { get; init; } = true;

    /// <summary>D526 (2026-11-18). True (the default): a Body word of two notes or more with no
    /// end anchor must END on the last note it drew from the corpus (D518 first amendment) — the
    /// walk is drawn again until it does, up to the engine's retry cap, and if every try misses,
    /// the walk ending nearest the drawn note is kept. False: the drawn note is only aimed at.</summary>
    public bool LandOnDrawnLastNote { get; init; } = true;

    /// <summary>Weight of a note repeating the one before it, inside a Body word (any note but the
    /// last). 0 = refused, as before D524. Calibrated with the last note's weight so the generated
    /// Body words repeat as often as the corpus's (see <see cref="DefaultRepeatWeight"/>).</summary>
    public double RepeatWeight { get; init; } = DefaultRepeatWeight;

    /// <summary>Weight of a Body word's LAST note repeating the one before it. The corpus repeats the
    /// last note more than any other (27% of its Body words of two notes or more). 0 = refused.</summary>
    public double LastNoteRepeatWeight { get; init; } = DefaultLastNoteRepeatWeight;

    /// <summary>Most soundings of one pitch in a row inside a Body word (default 3: in the corpus's
    /// Body words runs of four or more are 0.6% of the runs).</summary>
    public int RepeatRunMax { get; init; } = 3;

    /// <summary>The calibrated default of <see cref="RepeatWeight"/>. CALIBRATED 2026-11-18 with
    /// <see cref="DefaultLastNoteRepeatWeight"/> (probe <c>Tests/Zylafaun.Tests/obj/ZzOrdinaryWordProbe.kept.txt</c>,
    /// the 12 stored recipes x 60 seeds, antiphons laid out afresh with the Walker, notes as sung):
    /// repeats 12.4% of Body notes (corpus 12.4%); words of three notes or more, last note repeated
    /// 26.9% (27.1%), second note 12.9% (14.5%), notes between 14.5% (11.8%); two-note words
    /// repeated 20.2% (26.7%). RE-CALIBRATED 2026-11-18 for D526 (landing on the drawn last note
    /// had lowered repeats to 11.9%): 1.0 → 1.1 and the last note's 3.0 → 3.2 — repeats 12.4%
    /// (12.4%), last note repeated 27.4% (27.1%), second 11.6% (14.5%), between 15.1% (11.8%),
    /// two-note words 18.1% (26.7%).</summary>
    public const double DefaultRepeatWeight = 1.1;

    /// <summary>The calibrated default of <see cref="LastNoteRepeatWeight"/> (see
    /// <see cref="DefaultRepeatWeight"/>).</summary>
    public const double DefaultLastNoteRepeatWeight = 3.2;
}

/// <summary>
/// A sparse per-scope override of <see cref="WalkerParameters"/>: every field nullable,
/// null = inherit. Stored on <c>ChantUnitNode.WalkerOverrides</c> and on
/// <see cref="PhraseContourOverrides.Walker"/>; captured into the recipe with its node.
/// An empty override applies as a no-op (the same safety contract as
/// <see cref="PhraseContourOverrides"/>).
/// </summary>
public sealed record WalkerParameterOverrides
{
    public int? LeapThreshold { get; init; }
    public int? MaxLeap { get; init; }
    public int? FifthLeapDebt { get; init; }
    public int? FourthLeapDebt { get; init; }
    public int? IntonationDischargeSoundings { get; init; }
    public ImmutableArray<ConjunctRegime>? ConjunctRegimes { get; init; }

    public double? StepWeight { get; init; }
    public double? ThirdWeight { get; init; }
    public double? FourthWeight { get; init; }
    public double? FifthWeight { get; init; }
    public double? LeapCompensationStep { get; init; }
    public double? BounceThirdOffTop { get; init; }
    public double? BounceThirdOffBottom { get; init; }
    public double? BounceFourthOffTop { get; init; }
    public double? BounceFourthOffBottom { get; init; }
    public double? BounceWideOffTop { get; init; }
    public double? BounceWideOffBottom { get; init; }
    public bool? FAndBAsInTheAntiphons { get; init; }

    public int? RecitationRunMax { get; init; }
    public double? RecitationWeightScale { get; init; }
    public double? RecitationWeightBase { get; init; }
    public double? RecitationWeightDialScale { get; init; }
    public double? UpperNeighborAtTenorFactor { get; init; }
    public double? OrnamentDepartStepWeight { get; init; }
    public double? OrnamentDepartThirdWeight { get; init; }
    public double? OrnamentDepartWideWeight { get; init; }
    public double? OrnamentReturnToTenorWeight { get; init; }
    public double? OrnamentStayAboveWeight { get; init; }
    public double? OrnamentBelowTenorWeight { get; init; }
    public int? OrnamentAlternationDepthCap { get; init; }

    public double? RegisterTrespassDecay { get; init; }
    public double? SubfinalHomingDecay { get; init; }
    public double? MutableDegreeScarcityFactor { get; init; }
    public double? AboveTenorReturnFactor { get; init; }
    public double? AboveTenorDescentFactor { get; init; }

    public double? AscentBiasStrength { get; init; }
    public double? TargetGravitySlope { get; init; }
    public double? TargetGravityFloor { get; init; }
    public double? FinalNoteGravitySlope { get; init; }
    public double? FinalNoteGravityFloor { get; init; }

    public int? FinalisStartWeight { get; init; }
    public int? MediantStartWeight { get; init; }
    public int? SubfinalStartWeight { get; init; }
    public bool? DrawBudgetAsMaxOfTwoUniforms { get; init; }
    public bool? OpeningNoteCountFromCorpus { get; init; }
    public bool? OpeningLengthByNextWord { get; init; }
    [JsonPropertyName("UseCorpusIncipitFigures")]
    public bool? UseCorpusInitiumFigures { get; init; }
    [JsonPropertyName("IncipitFigureLength")]
    public int? InitiumFigureLength { get; init; }
    [JsonPropertyName("IncipitFigureMinCount")]
    public int? InitiumFigureMinCount { get; init; }
    [JsonPropertyName("IncipitFigureMinMelodiesPerMode")]
    public int? InitiumFigureMinMelodiesPerMode { get; init; }

    public int? MaxRetries { get; init; }

    public bool? OrdinaryNoteCountFromCorpus { get; init; }
    public bool? OrdinaryOpeningNoteFromCorpus { get; init; }
    public bool? OrdinaryLandOnDrawnLastNote { get; init; }
    public double? OrdinaryRepeatWeight { get; init; }
    public double? OrdinaryLastNoteRepeatWeight { get; init; }
    public int? OrdinaryRepeatRunMax { get; init; }
    public bool? ClosingNoteCountFromCorpus { get; init; }
    public bool? ClosingDrawnByTheNoteBefore { get; init; }
    public bool? MedialCadenceNoteCountFromCorpus { get; init; }
    public bool? EndingLastNoteByNextWord { get; init; }
    public bool? EndingSteerToCadenceFigure { get; init; }
    public bool? EndingPullPhraseEndIntoWindow { get; init; }
    public bool? EndingOpeningWordReachesRecitingTone { get; init; }
    public bool? EndingOpeningWordReachesItAsOftenAsTheCorpus { get; init; }
    public bool? EndingOpeningLastNoteByWhetherItReaches { get; init; }
    public bool? ThreeNoteOpeningFromCorpus { get; init; }
    public bool? OpeningFirstNoteFromCorpus { get; init; }
    public bool? OpeningHighestNoteFromCorpus { get; init; }
    public bool? OpeningLongRuns { get; init; }
    public double? OpeningRepeatWeight { get; init; }
    public double? OpeningSecondNoteRepeatWeight { get; init; }
    public double? OpeningLastNoteRepeatWeight { get; init; }
    public int? OpeningRepeatRunMax { get; init; }

    /// <summary>True when no knob is overridden — applying it is a no-op.</summary>
    [JsonIgnore]
    public bool IsEmpty =>
        LeapThreshold is null && MaxLeap is null && FifthLeapDebt is null
        && FourthLeapDebt is null && IntonationDischargeSoundings is null
        && ConjunctRegimes is null
        && StepWeight is null && ThirdWeight is null && FourthWeight is null
        && FifthWeight is null && LeapCompensationStep is null
        && BounceThirdOffTop is null && BounceThirdOffBottom is null
        && BounceFourthOffTop is null && BounceFourthOffBottom is null
        && BounceWideOffTop is null && BounceWideOffBottom is null
        && FAndBAsInTheAntiphons is null
        && RecitationRunMax is null && RecitationWeightScale is null
        && RecitationWeightBase is null && RecitationWeightDialScale is null
        && UpperNeighborAtTenorFactor is null
        && OrnamentDepartStepWeight is null && OrnamentDepartThirdWeight is null
        && OrnamentDepartWideWeight is null && OrnamentReturnToTenorWeight is null
        && OrnamentStayAboveWeight is null && OrnamentBelowTenorWeight is null
        && OrnamentAlternationDepthCap is null
        && RegisterTrespassDecay is null && SubfinalHomingDecay is null
        && MutableDegreeScarcityFactor is null && AboveTenorReturnFactor is null
        && AboveTenorDescentFactor is null
        && AscentBiasStrength is null && TargetGravitySlope is null
        && TargetGravityFloor is null && FinalNoteGravitySlope is null
        && FinalNoteGravityFloor is null
        && FinalisStartWeight is null && MediantStartWeight is null
        && SubfinalStartWeight is null && DrawBudgetAsMaxOfTwoUniforms is null
        && OpeningNoteCountFromCorpus is null && OpeningLengthByNextWord is null
        && UseCorpusInitiumFigures is null && InitiumFigureLength is null
        && InitiumFigureMinCount is null && InitiumFigureMinMelodiesPerMode is null
        && MaxRetries is null
        && OrdinaryNoteCountFromCorpus is null && OrdinaryOpeningNoteFromCorpus is null
        && OrdinaryLandOnDrawnLastNote is null
        && OrdinaryRepeatWeight is null
        && OrdinaryLastNoteRepeatWeight is null && OrdinaryRepeatRunMax is null
        && ClosingNoteCountFromCorpus is null && ClosingDrawnByTheNoteBefore is null
        && MedialCadenceNoteCountFromCorpus is null
        && EndingLastNoteByNextWord is null && EndingSteerToCadenceFigure is null
        && EndingPullPhraseEndIntoWindow is null
        && EndingOpeningWordReachesRecitingTone is null
        && EndingOpeningWordReachesItAsOftenAsTheCorpus is null
        && EndingOpeningLastNoteByWhetherItReaches is null
        && ThreeNoteOpeningFromCorpus is null
        && OpeningFirstNoteFromCorpus is null && OpeningHighestNoteFromCorpus is null && OpeningLongRuns is null && OpeningRepeatWeight is null && OpeningSecondNoteRepeatWeight is null
        && OpeningLastNoteRepeatWeight is null && OpeningRepeatRunMax is null;

    /// <summary>Returns <paramref name="b"/> with every non-null field of this override applied.</summary>
    public WalkerParameters Apply(WalkerParameters b)
    {
        if (IsEmpty) return b;
        return b with
        {
            Motion = b.Motion with
            {
                LeapThreshold = LeapThreshold ?? b.Motion.LeapThreshold,
                MaxLeap = MaxLeap ?? b.Motion.MaxLeap,
                FifthLeapDebt = FifthLeapDebt ?? b.Motion.FifthLeapDebt,
                FourthLeapDebt = FourthLeapDebt ?? b.Motion.FourthLeapDebt,
                IntonationDischargeSoundings = IntonationDischargeSoundings ?? b.Motion.IntonationDischargeSoundings,
                ConjunctRegimes = ConjunctRegimes ?? b.Motion.ConjunctRegimes
            },
            IntervalWeights = b.IntervalWeights with
            {
                Step = StepWeight ?? b.IntervalWeights.Step,
                Third = ThirdWeight ?? b.IntervalWeights.Third,
                Fourth = FourthWeight ?? b.IntervalWeights.Fourth,
                Fifth = FifthWeight ?? b.IntervalWeights.Fifth,
                LeapCompensationStep = LeapCompensationStep ?? b.IntervalWeights.LeapCompensationStep,
                BounceThirdOffTop = BounceThirdOffTop ?? b.IntervalWeights.BounceThirdOffTop,
                BounceThirdOffBottom = BounceThirdOffBottom ?? b.IntervalWeights.BounceThirdOffBottom,
                BounceFourthOffTop = BounceFourthOffTop ?? b.IntervalWeights.BounceFourthOffTop,
                BounceFourthOffBottom = BounceFourthOffBottom ?? b.IntervalWeights.BounceFourthOffBottom,
                BounceWideOffTop = BounceWideOffTop ?? b.IntervalWeights.BounceWideOffTop,
                BounceWideOffBottom = BounceWideOffBottom ?? b.IntervalWeights.BounceWideOffBottom,
                FAndBAsInTheAntiphons = FAndBAsInTheAntiphons ?? b.IntervalWeights.FAndBAsInTheAntiphons
            },
            Recitation = b.Recitation with
            {
                RunMax = RecitationRunMax ?? b.Recitation.RunMax,
                WeightScale = RecitationWeightScale ?? b.Recitation.WeightScale,
                WeightBase = RecitationWeightBase ?? b.Recitation.WeightBase,
                WeightDialScale = RecitationWeightDialScale ?? b.Recitation.WeightDialScale,
                UpperNeighborAtTenorFactor = UpperNeighborAtTenorFactor ?? b.Recitation.UpperNeighborAtTenorFactor,
                OrnamentDepartStepWeight = OrnamentDepartStepWeight ?? b.Recitation.OrnamentDepartStepWeight,
                OrnamentDepartThirdWeight = OrnamentDepartThirdWeight ?? b.Recitation.OrnamentDepartThirdWeight,
                OrnamentDepartWideWeight = OrnamentDepartWideWeight ?? b.Recitation.OrnamentDepartWideWeight,
                OrnamentReturnToTenorWeight = OrnamentReturnToTenorWeight ?? b.Recitation.OrnamentReturnToTenorWeight,
                OrnamentStayAboveWeight = OrnamentStayAboveWeight ?? b.Recitation.OrnamentStayAboveWeight,
                OrnamentBelowTenorWeight = OrnamentBelowTenorWeight ?? b.Recitation.OrnamentBelowTenorWeight,
                OrnamentAlternationDepthCap = OrnamentAlternationDepthCap ?? b.Recitation.OrnamentAlternationDepthCap
            },
            Register = b.Register with
            {
                TrespassDecay = RegisterTrespassDecay ?? b.Register.TrespassDecay,
                SubfinalHomingDecay = SubfinalHomingDecay ?? b.Register.SubfinalHomingDecay,
                MutableDegreeScarcityFactor = MutableDegreeScarcityFactor ?? b.Register.MutableDegreeScarcityFactor,
                AboveTenorReturnFactor = AboveTenorReturnFactor ?? b.Register.AboveTenorReturnFactor,
                AboveTenorDescentFactor = AboveTenorDescentFactor ?? b.Register.AboveTenorDescentFactor
            },
            Gravity = b.Gravity with
            {
                AscentBiasStrength = AscentBiasStrength ?? b.Gravity.AscentBiasStrength,
                TargetGravitySlope = TargetGravitySlope ?? b.Gravity.TargetGravitySlope,
                TargetGravityFloor = TargetGravityFloor ?? b.Gravity.TargetGravityFloor,
                FinalNoteGravitySlope = FinalNoteGravitySlope ?? b.Gravity.FinalNoteGravitySlope,
                FinalNoteGravityFloor = FinalNoteGravityFloor ?? b.Gravity.FinalNoteGravityFloor
            },
            Opening = b.Opening with
            {
                FinalisStartWeight = FinalisStartWeight ?? b.Opening.FinalisStartWeight,
                MediantStartWeight = MediantStartWeight ?? b.Opening.MediantStartWeight,
                SubfinalStartWeight = SubfinalStartWeight ?? b.Opening.SubfinalStartWeight,
                DrawBudgetAsMaxOfTwoUniforms = DrawBudgetAsMaxOfTwoUniforms ?? b.Opening.DrawBudgetAsMaxOfTwoUniforms,
                NoteCountFromCorpus = OpeningNoteCountFromCorpus ?? b.Opening.NoteCountFromCorpus,
                LengthByNextWord = OpeningLengthByNextWord ?? b.Opening.LengthByNextWord,
                ThreeNoteOpeningFromCorpus = ThreeNoteOpeningFromCorpus ?? b.Opening.ThreeNoteOpeningFromCorpus,
                FirstNoteFromCorpus = OpeningFirstNoteFromCorpus ?? b.Opening.FirstNoteFromCorpus,
                HighestNoteFromCorpus = OpeningHighestNoteFromCorpus ?? b.Opening.HighestNoteFromCorpus,
                LongRuns = OpeningLongRuns ?? b.Opening.LongRuns,
                RepeatWeight = OpeningRepeatWeight ?? b.Opening.RepeatWeight,
                SecondNoteRepeatWeight = OpeningSecondNoteRepeatWeight ?? b.Opening.SecondNoteRepeatWeight,
                LastNoteRepeatWeight = OpeningLastNoteRepeatWeight ?? b.Opening.LastNoteRepeatWeight,
                RepeatRunMax = OpeningRepeatRunMax ?? b.Opening.RepeatRunMax,
                UseCorpusInitiumFigures = UseCorpusInitiumFigures ?? b.Opening.UseCorpusInitiumFigures,
                InitiumFigureLength = InitiumFigureLength ?? b.Opening.InitiumFigureLength,
                InitiumFigureMinCount = InitiumFigureMinCount ?? b.Opening.InitiumFigureMinCount,
                InitiumFigureMinMelodiesPerMode = InitiumFigureMinMelodiesPerMode ?? b.Opening.InitiumFigureMinMelodiesPerMode
            },
            Engine = b.Engine with
            {
                MaxRetries = MaxRetries ?? b.Engine.MaxRetries
            },
            OrdinaryWords = b.OrdinaryWords with
            {
                NoteCountFromCorpus = OrdinaryNoteCountFromCorpus ?? b.OrdinaryWords.NoteCountFromCorpus,
                OpeningNoteFromCorpus = OrdinaryOpeningNoteFromCorpus ?? b.OrdinaryWords.OpeningNoteFromCorpus,
                LandOnDrawnLastNote = OrdinaryLandOnDrawnLastNote ?? b.OrdinaryWords.LandOnDrawnLastNote,
                RepeatWeight = OrdinaryRepeatWeight ?? b.OrdinaryWords.RepeatWeight,
                LastNoteRepeatWeight = OrdinaryLastNoteRepeatWeight ?? b.OrdinaryWords.LastNoteRepeatWeight,
                RepeatRunMax = OrdinaryRepeatRunMax ?? b.OrdinaryWords.RepeatRunMax
            },
            ClosingWords = b.ClosingWords with
            {
                NoteCountFromCorpus = ClosingNoteCountFromCorpus ?? b.ClosingWords.NoteCountFromCorpus,
                DrawnByTheNoteBefore = ClosingDrawnByTheNoteBefore ?? b.ClosingWords.DrawnByTheNoteBefore
            },
            MedialCadenceWords = b.MedialCadenceWords with
            {
                NoteCountFromCorpus = MedialCadenceNoteCountFromCorpus ?? b.MedialCadenceWords.NoteCountFromCorpus
            },
            WordEndings = b.WordEndings with
            {
                LastNoteByNextWord = EndingLastNoteByNextWord ?? b.WordEndings.LastNoteByNextWord,
                SteerToCadenceFigure = EndingSteerToCadenceFigure ?? b.WordEndings.SteerToCadenceFigure,
                PullPhraseEndIntoWindow = EndingPullPhraseEndIntoWindow ?? b.WordEndings.PullPhraseEndIntoWindow,
                OpeningWordReachesRecitingTone = EndingOpeningWordReachesRecitingTone ?? b.WordEndings.OpeningWordReachesRecitingTone,
                OpeningWordReachesItAsOftenAsTheCorpus = EndingOpeningWordReachesItAsOftenAsTheCorpus ?? b.WordEndings.OpeningWordReachesItAsOftenAsTheCorpus,
                OpeningLastNoteByWhetherItReaches = EndingOpeningLastNoteByWhetherItReaches ?? b.WordEndings.OpeningLastNoteByWhetherItReaches
            }
        };
    }
}
