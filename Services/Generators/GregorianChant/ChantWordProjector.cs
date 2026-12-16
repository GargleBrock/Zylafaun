using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Concrete <see cref="Projector"/> for chant Word-level nodes.
///
/// Sits as the exclusive child of a Word-level <see cref="Sheaf"/> in the deep
/// structure tree.  When <see cref="Project"/> is called it reads the parent
/// Word's modal context, <see cref="MelodicSegmentKind"/>, <see cref="TextureState"/>,
/// and optional <see cref="CentoReference"/> to produce a <see cref="ChantSchematic"/>
/// — an ordered pitch-degree sequence with optional accent weights.
///
/// The <see cref="ChantSchematic"/> is stored on <see cref="Output"/> and is later
/// consumed by a <see cref="SchematicProcessor"/> which converts the non-temporal
/// pitch list into chronon-timed surface events.
///
/// Generation strategy priority (governed by <see cref="RealizationHint"/>):
///   1. Centonize — assemble from cento fragments via <see cref="CentoFragmentPicker"/>
///   2. CorpusWordQuery — match against the melody corpus via <see cref="ChantCorpusHydrator"/>
///   3. Stochastic — constrained random walk via <see cref="StochasticWordGenerator"/>
///   4. Any — let the Projector choose the best available method
/// </summary>
public sealed class ChantWordProjector : Projector
{
    // ──────────── Configuration (set before Project) ────────────

    /// <summary>
    /// The melodic segment kind this word represents (Initium, Tenor, Termination, etc.).
    /// Typically copied from the <see cref="WordNode"/> that was projected into the
    /// parent Sheaf.
    /// </summary>
    public MelodicSegmentKind SegmentKind { get; set; }

    /// <summary>
    /// Structural cadential role of this word within its phrase.
    /// <para>
    /// Defaults to <see cref="CadentialEventRole.InternalCadentialEvent"/>: any
    /// cadence-like word starts as a local articulation. The phrase-scoped
    /// <c>MediatioPromotionService</c> may promote at most ONE word per phrase
    /// to <see cref="CadentialEventRole.Mediatio"/> and at most one to
    /// <see cref="CadentialEventRole.Terminatio"/>. Words whose
    /// <see cref="SegmentKind"/> is not cadence-shaped (e.g. <c>Tenor</c>,
    /// <c>Body</c>) leave this at the default and are simply ignored by the
    /// promotion pass.
    /// </para>
    /// </summary>
    public CadentialEventRole CadentialRole { get; set; } = CadentialEventRole.InternalCadentialEvent;

    /// <summary>
    /// Finer-grained flavor when <see cref="CadentialRole"/> is
    /// <see cref="CadentialEventRole.InternalCadentialEvent"/>. Ignored when
    /// the role has been promoted to Mediatio or Terminatio (the structural
    /// role overrides the local flavor).
    /// </summary>
    public InternalCadentialKind InternalCadentialKind { get; set; } = InternalCadentialKind.Unspecified;

    /// <summary>
    /// The texture state (information density) for this word.
    /// Determines note density: Recitative → syllabic, SemiOrnate → neumatic, Ornate → melismatic.
    /// </summary>
    public TextureState Texture { get; set; } = TextureState.SemiOrnate;

    /// <summary>
    /// Preferred realization strategy. When <see cref="RealizationHint.Any"/>,
    /// the projector picks the best available method.
    /// </summary>
    public RealizationHint Hint { get; set; } = RealizationHint.Any;

    /// <summary>
    /// Optional explicit cento formula reference (e.g., "I.1", "T.3").
    /// When non-null, centonization is attempted first regardless of <see cref="Hint"/>.
    /// </summary>
    public string? CentoReference { get; set; }

    /// <summary>
    /// Modal mode number (1–8).
    /// </summary>
    public int Mode { get; set; } = 1;

    /// <summary>
    /// MIDI note number of the modal finalis (e.g., 62 for D).
    /// </summary>
    public int FinalisMidi { get; set; } = 62;

    /// <summary>
    /// Desired number of pitch degrees in the output.  Zero means "let the source decide."
    /// Used as a target length hint for <see cref="CentoFragmentPicker.Pick"/>.
    /// </summary>
    public int TargetDegreeCount { get; set; }

    /// <summary>
    /// Optional explicit end-anchor scale degree for this word, used as a
    /// per-call override when the kind's
    /// <see cref="MelodicSegmentBehavior.PreferredClosingAnchor"/> cannot
    /// express the desired landing (e.g. a psalm-tone termination steered
    /// to a specific differentia landing pitch chosen at chant-section
    /// assembly time). Couriered into
    /// <see cref="MelodicSegmentRequest.EndAnchorDegree"/>; the centonization
    /// picker treats this as the highest-priority source for
    /// <see cref="Centonization.CentoSelectionContext.DesiredClosingDegree"/>.
    ///
    /// <para>
    /// Soft target, not a hard constraint: the picker biases toward fragments
    /// that close on this degree, but does not guarantee an exact landing.
    /// Stochastic and corpus-word realizations bypass the picker entirely
    /// and so are unaffected by this signal — callers that need a hard
    /// landing on those paths must enforce it themselves.
    /// </para>
    ///
    /// <para>
    /// <b>Exception — <see cref="MelodicSegmentKind.ConjunctiveClosure"/>.</b>
    /// Conjunctive closure has hard-landing semantics (the psalm-tone
    /// tail must meet the antiphon opening exactly), so when this property
    /// is set on a ConjunctiveClosure projector the realized degree sequence's
    /// last note is forced onto the target after realization, regardless of
    /// which realization pathway produced it. This narrow forcing path is
    /// scoped to <see cref="MelodicSegmentKind.ConjunctiveClosure"/> only; no other
    /// kind gets post-mutation.
    /// </para>
    /// </summary>
    public int? EndAnchorDegree { get; set; }

    /// <summary>
    /// When true, <see cref="EndAnchorDegree"/> is a LANDING contract — the
    /// degree this word's own last note must sound — rather than a join target
    /// (the anchor's usual meaning, which the walker deliberately lands
    /// ADJACENT to). Set by the orchestrator's medial-closure fallback
    /// (2026-06-10, asset "Analysis 03"); the engine snaps the realized last
    /// note onto the anchor when locally legal.
    /// </summary>
    public bool EndAnchorIsMedialLanding { get; set; }

    /// <summary>
    /// Soft register ceiling (a scale degree) for this word's stochastic walk,
    /// derived from the enclosing phrase's type by
    /// <see cref="PhraseTypeRegisterPolicy"/> (2026-06-11): recitation/cadential
    /// phrases are homed to the tenor's neighborhood; climactic and melismatic
    /// phrases pass null and own the high register. Soft — candidates above the
    /// ceiling decay geometrically in the walker; authored material is untouched.
    /// </summary>
    public int? RegisterCeilingDegree { get; set; }

    /// <summary>
    /// The fine phrase type's resolved contour contract for this word (ISS-071 Stage 1):
    /// entry/target windows + behavior + word position, set by
    /// <see cref="ProjectorPipelineUnitStrategy"/> from the enclosing phrase. Couriered
    /// into <see cref="MelodicSegmentRequest.PhraseContract"/>. Inert at Stage 1 (nothing
    /// consumes it). Null when the phrase carries no type.
    /// </summary>
    public Modal.PhraseRealizationContract? PhraseContract { get; set; }

    /// <summary>
    /// The phrase's resolved Registral breath (ISS-070 Stage 6), set by
    /// <see cref="ProjectorPipelineUnitStrategy"/> from the suite→unit→phrase cascade.
    /// Couriered into <see cref="MelodicSegmentRequest.RegistralBreath"/>. Null when inert.
    /// </summary>
    public Modal.RegistralBreathDrive? RegistralBreath { get; set; }

    /// <summary>
    /// The word-morphology profile's request for a word of a given kind (D294 ninety-fifth
    /// amendment), set by <see cref="ProjectorPipelineUnitStrategy"/> when the suite's words
    /// are the profile's. Asked with <see cref="SegmentKind"/> when the word is made, so a
    /// kind the phrase's passes changed (a stranded Preparatio made a Mediatio) is read as
    /// it then stands; a null answer, or no factory, leaves the word to the walker.
    /// </summary>
    public Func<MelodicSegmentKind, Structure.Morphology.Profile.ProfileWordRequest?>? ProfileRequestFor { get; set; }

    /// <summary>
    /// D462 fourth amendment: the syllable model, set by <see cref="ProjectorPipelineUnitStrategy"/>
    /// when the suite makes its words with their syllables; null otherwise. A word whose notes
    /// were fixed before any syllable is given its marks by it
    /// (<see cref="ChantWordProjectionEngine.Project"/>).
    /// </summary>
    public Structure.Morphology.Profile.WordSyllableModel? SyllableModel { get; set; }

    /// <summary>
    /// D489 first amendment: the chant's count of its recitation words, shared by every word
    /// of the unit and kept in the order they are made, so the reciting tone stays recited on
    /// more often than a participating tone. Null: the mode's participating tones are offered
    /// without count (callers outside the phrase pipeline).
    /// </summary>
    public Grammar.RecitationTally? RecitationTally { get; set; }

    /// <summary>
    /// The last note sounded before this word's phrase, set on a phrase's first word so the
    /// profile's join reaches across the phrase boundary; the walker does not read it.
    /// </summary>
    public int? ProfileEntryPreviousNote { get; set; }

    /// <summary>
    /// D512 second amendment: the kind of the word that sounded
    /// <see cref="ProfileEntryPreviousNote"/>, so the profile joins a phrase opened after a
    /// cadence word as the antiphons do after that kind of cadence word.
    /// </summary>
    public MelodicSegmentKind? ProfileEntryPreviousKind { get; set; }

    /// <summary>
    /// True for the unit's last word: a closing word there draws from the word store's
    /// Cadence position, elsewhere from its Mediation position (D374, D288 second amendment).
    /// </summary>
    public bool EndsUnit { get; set; }

    // ──────────── Injected services ────────────

    /// <summary>
    /// Fragment picker used when centonization is the realization pathway.
    /// May be null if centonization is unavailable — Project falls back gracefully.
    /// </summary>
    public CentoFragmentPicker? FragmentPicker { get; set; }

    /// <summary>
    /// Random source for stochastic choices inside the picker.
    /// Defaults to a fixed-seed <see cref="Random"/> (seed 0) so an
    /// unconfigured projector never silently reaches <see cref="Random.Shared"/>.
    /// Callers wanting reproducibility from a user-controlled seed must
    /// assign a seeded <see cref="Random"/> explicitly.
    /// </summary>
    public Random Rng { get; set; } = new Random(0);

    /// <summary>
    /// Optional phrase-level obligation state for scorer validation.
    /// When non-null, centonized and corpus results are validated against the
    /// <see cref="ObligationScorer"/> before acceptance, and the stochastic walker
    /// uses it for its internal retry loop. Set by the orchestration layer.
    /// </summary>
    public ObligationState? ObligationState { get; set; }

    /// <summary>
    /// Optional per-run formula / motive memory. When supplied alongside a
    /// <see cref="FormulaRoleId"/>, recurring segment kinds reuse a single
    /// stored degree shape across the chant generation run rather than
    /// re-rolling each time. Null disables memory consultation, preserving
    /// the legacy per-call realization path.
    /// </summary>
    public FormulaMemory? FormulaMemory { get; set; }

    /// <summary>
    /// Identity of the role this projector fills (e.g., differentia id,
    /// strophe label). Used as the <see cref="FormulaMemoryKey.RoleId"/> when
    /// consulting <see cref="FormulaMemory"/>.
    /// </summary>
    public string? FormulaRoleId { get; set; }

    /// <summary>
    /// Final degree of the previous word in the same phrase. Set by the
    /// orchestration layer (<see cref="ChantPhraseOrchestrator"/>) before
    /// each <see cref="Project"/> call and cleared at phrase boundaries.
    /// Couriered into <see cref="MelodicSegmentRequest.PreviousTailDegree"/>
    /// so the centonization path can score join smoothness across consecutive
    /// fragments. Null disables the signal — leaving the picker on its
    /// length-only behavior, which is the production default.
    /// </summary>
    public int? PreviousTailDegree { get; set; }

    /// <summary>
    /// D502: the notes already sounded in this word's phrase, in order, as they sound (a
    /// struck repeat each time it is struck). Set by <see cref="ChantPhraseOrchestrator"/>
    /// before each <see cref="Project"/> call; null or empty for a phrase's first word. Read
    /// by <see cref="Grammar.AlternationLimit"/> so an oscillation is counted across the join.
    /// </summary>
    public System.Collections.Generic.IReadOnlyList<int>? PrecedingSoundedDegrees { get; set; }

    /// <summary>
    /// Signed leap debt outstanding at the previous word's tail (sign = direction,
    /// magnitude = degrees of contrary conjunct recovery still owed). Set by
    /// <see cref="ChantPhraseOrchestrator"/> alongside
    /// <see cref="PreviousTailDegree"/> (same phrase-scoped lifecycle) and
    /// couriered into <see cref="MelodicSegmentRequest.PreviousTailLeapDebt"/> so
    /// the stochastic walker inherits the leap-debt obligation across the word join.
    /// </summary>
    public int PreviousTailLeapDebt { get; set; }

    /// <summary>
    /// Lowest degree (the contour valley) of the previous word in the same
    /// phrase. Set by <see cref="ChantPhraseOrchestrator"/> alongside
    /// <see cref="PreviousTailDegree"/> (same phrase-scoped lifecycle) and
    /// couriered into <see cref="MelodicSegmentRequest.PreviousContourLowDegree"/>
    /// so the stochastic walker can refuse a framed tritone whose launching
    /// valley lies one word back (ISS-057). Null disables the signal.
    /// </summary>
    public int? PreviousContourLowDegree { get; set; }

    /// <summary>
    /// Forward-lookahead hint set by <see cref="ChantPhraseOrchestrator"/>
    /// before each <see cref="Project"/> call: the scale degree derived from
    /// the <i>next</i> word's per-kind
    /// <see cref="MelodicSegmentBehavior.PreferredOpeningAnchor"/> resolved
    /// against the active mode. Couriered into
    /// <see cref="MelodicSegmentRequest.NextWordOpeningHint"/> so the
    /// centonization path can prefer fragments whose closing degree lands near
    /// the next word's typical opening.
    ///
    /// <para>
    /// This is a <i>typical</i> opening derived from per-kind metadata, not
    /// a declared start and not a speculative projection of the next word.
    /// The orchestrator clears this for the last word of a phrase and never
    /// carries it across phrase boundaries.
    /// </para>
    /// </summary>
    public int? NextWordOpeningHint { get; set; }

    /// <summary>D532: the kind of the word after this one — the next word of the phrase, or
    /// for the phrase's last word the next phrase's first word — set by
    /// <see cref="ChantPhraseOrchestrator"/> before each <see cref="Project"/> call; null where
    /// none follows. An ordinary word draws its last note by it.</summary>
    public MelodicSegmentKind? NextWordKind { get; set; }

    /// <summary>
    /// Selects which contextual accidental-inflection rules
    /// <see cref="ModalColorPass"/> applies after degree realization.
    /// When <c>null</c>, the projector calls
    /// <see cref="ModalColorPass.DefaultPolicyForMode(int)"/> for the
    /// active <see cref="Mode"/> (Contextual for modes 1, 2, 7, 8; None elsewhere).
    /// Set explicitly by the orchestration layer to override per-mode defaults
    /// (e.g., to disable inflection for diagnostic comparisons).
    /// </summary>
    public AccidentalInflectionPolicy? InflectionPolicy { get; set; }

    /// <summary>
    /// Scalar obligation state (close/link pressure per
    /// continuity_and_obligation_model.md §0) at the start of this word's
    /// projection. Threaded in by <see cref="ChantPhraseOrchestrator.ProjectPhrase"/>
    /// after each preceding word's <see cref="PhraseComponentDefinition"/> has
    /// been applied. The engine forwards this into
    /// <see cref="ChantWordProjectionRequest.ScalarObligationAtStart"/> for the
    /// Tier-2 bias path (accent / cadence intensity modulated by accumulated
    /// pressure). Distinct from <see cref="ObligationState"/>, which is the
    /// degree-rule scorer state in the <c>Modal</c> namespace.
    /// </summary>
    public Obligation.ObligationState? ScalarObligationAtStart { get; set; }

    /// <summary>
    /// Intra-unit contrafactum intensity for this word's projection, in [0, 1].
    /// Threaded from <see cref="Models.ChantSuiteNode.ContrafactumIntraUnit"/>
    /// by the orchestrator. The engine consults this after pitch realization
    /// to decide whether to replace the word's rhythm/accent flags with a
    /// corpus borrow. Default 0 disables the borrow.
    /// </summary>
    public double ContrafactumIntraUnit { get; set; }

    // ──────────── Output ────────────

    /// <summary>
    /// The <see cref="ChantSchematic"/> produced by the most recent call to
    /// <see cref="Project"/>.  Null before the first call or if projection
    /// failed to produce output.
    /// </summary>
    public ChantSchematic? Output { get; private set; }

    // ──────────── Cell-layer override ────────────

    /// <summary>
    /// Optional pre-planned cell placement for this word, set by
    /// <c>ChantPhraseOrchestrator</c> when the word's <see cref="SegmentKind"/>
    /// maps to a covered cell slot. Per project policy, cells are the source
    /// of truth: when this is non-null and
    /// <see cref="CellPlacementOutcome.Resolved"/>, <see cref="Project"/>
    /// short-circuits the centonize / corpus / stochastic pathway and emits the
    /// cell's authored pitches verbatim. Missing placements are left for the
    /// orchestrator to log; the projector then proceeds with its normal path.
    /// </summary>
    public CellPlacement? PlannedCellPlacement { get; set; }

    // ──────────── Project ────────────

    /// <inheritdoc />
    public override void Project(CancellationToken cancellationToken = default)
    {
        // D489 and its first amendment: a recitation word recites on the reciting tone, or
        // on a participating tone the mode declares while the chant's tally keeps the
        // reciting tone ahead.
        bool recites = SegmentKind is MelodicSegmentKind.Tenor or MelodicSegmentKind.Flexa;
        var declared = Modal.ModeParticipatingTones.For(Mode);
        var participating = RecitationTally is { } tally ? tally.Allowed(declared) : declared;
        var profile = ProfileRequestFor?.Invoke(SegmentKind);
        if (profile is not null && recites)
            profile = profile with { Context = profile.Context with { ParticipatingTones = participating } };

        // D502: a word that carries an oscillation between two pitches past six notes (first
        // amendment; five before) — counting the notes already sounded in its phrase — is made
        // again; after AlternationLimit.Redraws tries the last one is kept. D502 second
        // amendment: a word that starts an oscillation within eight notes of an earlier one is
        // kept only with OscillationSpacing.KeepChance, else made again (the same tries).
        for (int attempt = 0; ; attempt++)
        {
            ProjectOnce(profile, participating);
            if (attempt >= Grammar.AlternationLimit.Redraws
                || Output is not { } made0 || made0.Degrees.IsDefaultOrEmpty)
                break;
            var sounding = Grammar.AlternationLimit.Sounding(made0.Degrees, made0.RepercussionCounts);
            if (Grammar.AlternationLimit.Breaks(PrecedingSoundedDegrees, sounding)) continue;
            if (Grammar.OscillationSpacing.Crowds(PrecedingSoundedDegrees, sounding)
                && Rng.NextDouble() >= Grammar.OscillationSpacing.KeepChance)
                continue;
            break;
        }

        if (recites && RecitationTally is { } made && Output is { } output && !output.Degrees.IsDefaultOrEmpty)
        {
            // Counted as it sounds: a struck repeat counts each time it is struck.
            made.Record(Grammar.AlternationLimit.Sounding(output.Degrees, output.RepercussionCounts),
                Modal.ModalContract.Get(Mode).TenorDegree, declared);
        }
    }

    private void ProjectOnce(
        Structure.Morphology.Profile.ProfileWordRequest? profile,
        System.Collections.Generic.IReadOnlySet<int> participating)
    {
        Output = ChantWordProjectionEngine.Project(new ChantWordProjectionRequest(
            SegmentKind:          SegmentKind,
            CadentialRole:        CadentialRole,
            InternalCadentialKind: InternalCadentialKind,
            Texture:              Texture,
            Hint:                 Hint,
            CentoReference:       CentoReference,
            Mode:                 Mode,
            FinalisMidi:          FinalisMidi,
            TargetDegreeCount:    TargetDegreeCount,
            EndAnchorDegree:      EndAnchorDegree,
            FragmentPicker:       FragmentPicker,
            Rng:                  Rng,
            ObligationState:      ObligationState,
            FormulaMemory:        FormulaMemory,
            FormulaRoleId:        FormulaRoleId,
            PreviousTailDegree:   PreviousTailDegree,
            NextWordOpeningHint:  NextWordOpeningHint,
            PreviousTailLeapDebt: PreviousTailLeapDebt,
            PreviousContourLowDegree: PreviousContourLowDegree,
            InflectionPolicy:     InflectionPolicy,
            PlannedCellPlacement: PlannedCellPlacement,
            ScalarObligationAtStart: ScalarObligationAtStart,
            ContrafactumIntraUnit: ContrafactumIntraUnit,
            EndAnchorIsMedialLanding: EndAnchorIsMedialLanding,
            RegisterCeilingDegree: RegisterCeilingDegree,
            PhraseContract:       PhraseContract,
            RegistralBreath:      RegistralBreath,
            Profile:              profile,
            Syllables:            SyllableModel,
            ProfileEntryPreviousNote: ProfileEntryPreviousNote,
            EndsUnit:             EndsUnit,
            ParticipatingTones:   participating,
            PreviousTailMove:     Grammar.WordJoinMoves.MoveInto(PrecedingSoundedDegrees, PreviousTailDegree),
            JoinFromCorpus:       PreviousTailDegree is not null && PrecedingSoundedDegrees is not null,
            NextWordKind:         NextWordKind,
            ProfileEntryPreviousKind: ProfileEntryPreviousKind
        ));
    }

    public override string ToString() =>
        $"ChantWordProjector '{Name}' Seg={SegmentKind} Mode={Mode} " +
        $"[{Offset}, {Offset + Length}) Output={Output?.Degrees.Length ?? 0} degrees";
}
