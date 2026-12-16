using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Frozen input snapshot for <see cref="ChantWordProjectionEngine.Project"/>.
/// Replaces the mutable property-bag pattern on <see cref="ChantWordProjector"/>
/// so the core projection logic is a pure function over explicit inputs.
/// </summary>
public sealed record ChantWordProjectionRequest(
    MelodicSegmentKind SegmentKind,
    CadentialEventRole CadentialRole,
    InternalCadentialKind InternalCadentialKind,
    TextureState Texture,
    RealizationHint Hint,
    string? CentoReference,
    int Mode,
    int FinalisMidi,
    int TargetDegreeCount,
    int? EndAnchorDegree,
    CentoFragmentPicker? FragmentPicker,
    Random Rng,
    ObligationState? ObligationState,
    FormulaMemory? FormulaMemory,
    string? FormulaRoleId,
    int? PreviousTailDegree,
    int? NextWordOpeningHint,
    AccidentalInflectionPolicy? InflectionPolicy,
    CellPlacement? PlannedCellPlacement,
    // Scalar obligation pressure (close/link) at the start of this word's
    // projection — see continuity_and_obligation_model.md §0. Threaded in by
    // ChantPhraseOrchestrator; null when the projector is invoked outside the
    // phrase pipeline (isolated unit tests, dialog previews). The engine uses
    // a non-null value as a soft bias signal in BuildAccentWeights only; a
    // null or Zero value leaves all weights at their behavior-defined defaults.
    Obligation.ObligationState? ScalarObligationAtStart = null,

    // Intra-unit contrafactum intensity, in [0, 1]. The suite-level slider
    // (see ChantSuiteNode.ContrafactumIntraUnit) plumbed through to each word
    // projection. The engine consults this after pitch realization to decide,
    // per word, whether to replace the rhythm/accent flags with a borrow from
    // the corpus. Default 0 disables the borrow and produces today's behavior
    // bit-for-bit — making it safe to leave existing callers unchanged.
    double ContrafactumIntraUnit = 0.0,

    // Signed leap debt outstanding at the previous word's tail (sign =
    // direction, magnitude = degrees of contrary conjunct recovery still owed;
    // fifth → 3, fourth → 1). Threaded by the orchestrator alongside
    // PreviousTailDegree so the stochastic walker inherits the leap-debt
    // obligation across the word join. Default 0 keeps existing callers
    // unaffected.
    int PreviousTailLeapDebt = 0,

    // When true, EndAnchorDegree is a LANDING contract — the degree this
    // word's own last note must sound — rather than a join target (the
    // opening of whatever follows, the anchor's usual meaning, which the
    // walker deliberately lands ADJACENT to). Set by the orchestrator's
    // medial-closure fallback (2026-06-10, asset "Analysis 03"); the engine
    // snaps the realized last note onto the anchor when locally legal.
    // Default false keeps every join-anchored caller unchanged.
    bool EndAnchorIsMedialLanding = false,

    // Soft register ceiling for the stochastic walk, derived from the
    // enclosing phrase's type (PhraseTypeRegisterPolicy, 2026-06-11):
    // recitation/cadential phrases home to the tenor's neighborhood;
    // climactic/melismatic phrases pass null and own the high register.
    // Default null keeps every caller unconstrained.
    int? RegisterCeilingDegree = null,

    // Lowest degree (the contour valley) of the previous word in the same
    // phrase (ISS-057). Threaded by the orchestrator alongside
    // PreviousTailDegree / PreviousTailLeapDebt so the walker can reject a
    // framed tritone whose valley lies one word back (the cross-word frame in
    // asset "2-4" mm. 11–12). Default null keeps every caller unconstrained.
    int? PreviousContourLowDegree = null,

    // The fine phrase type's resolved contour contract for this word (ISS-071
    // Stage 1): entry/target windows + behavior + word position. Threaded from
    // ProjectorPipelineUnitStrategy through to MelodicSegmentRequest. Inert at
    // Stage 1 (nothing consumes it), so default null keeps callers byte-identical.
    Modal.PhraseRealizationContract? PhraseContract = null,

    // ISS-070 Stage 6: the phrase's resolved Registral breath, couriered from
    // ProjectorPipelineUnitStrategy to MelodicSegmentRequest. Default null keeps callers
    // byte-identical (the walker consumes it only when the contour gate is on).
    Modal.RegistralBreathDrive? RegistralBreath = null,

    // D294 ninety-fifth amendment: the word-morphology profile's request for this word,
    // when the suite's words are the profile's and the word has a row; the engine makes
    // the word from it first and falls back to the walker only when it cannot be made.
    // Default null keeps every caller on the walker, byte-identical.
    Structure.Morphology.Profile.ProfileWordRequest? Profile = null,

    // D462 fourth amendment: the syllable model, when the suite makes its words with their
    // syllables; a word whose notes were fixed before any syllable (a stored word, the walker's,
    // a cell's) is then given its syllable marks and accent by it, laid on its finished notes.
    // Default null leaves every word's marks as before.
    Structure.Morphology.Profile.WordSyllableModel? Syllables = null,

    // The last note sounded before this word's phrase, for the profile's join on the
    // phrase's first word (PreviousTailDegree is cleared at every phrase boundary).
    int? ProfileEntryPreviousNote = null,

    // D374: true for the unit's last word, so a closing word draws from the word store's
    // Cadence position rather than its Mediation position. Default false.
    bool EndsUnit = false,

    // D374, D375: the word store a Centonization word draws from. Null = the shipped store
    // (WordStore.Shipped); tests pass their own.
    Words.WordStore? WordStore = null,

    // D489 first amendment: the participating tones this word may recite on now (the
    // chant's recitation tally keeps the reciting tone ahead). Null = the mode's.
    System.Collections.Generic.IReadOnlySet<int>? ParticipatingTones = null,

    // D512: the move into the previous word's last note (PreviousTailDegree), as the phrase
    // sounded it; null where none (the phrase's first note, or no phrase context). With
    // JoinFromCorpus the join from that note is drawn from Grammar.WordJoinMoves by it.
    int? PreviousTailMove = null,

    // D512: true inside the phrase pipeline, where PreviousTailDegree is known: the profile,
    // the word store and the walker draw the join move from the corpus's join table. False
    // keeps their older joins (callers outside the pipeline, tests).
    bool JoinFromCorpus = false,

    // D532: the kind of the word after this one (in its phrase, or the next phrase's first
    // word for a phrase's last word); null where none is known. The walker draws an ordinary
    // word's last note from the corpus's ordinary words before that kind of word.
    MelodicSegmentKind? NextWordKind = null,

    // D512 second amendment: the kind of the word that sounded ProfileEntryPreviousNote, for
    // the profile's join on the phrase's first word after a cadence word. Default null.
    MelodicSegmentKind? ProfileEntryPreviousKind = null
);
