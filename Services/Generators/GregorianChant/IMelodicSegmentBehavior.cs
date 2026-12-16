using System.Collections.Immutable;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Executable behavior for a <see cref="MelodicSegmentKind"/>. Resolved at
/// realization time by <see cref="MelodicSegmentBehaviorDispatcher"/>; replaces
/// the kind-switching that previously lived inline in <see cref="ChantWordProjector"/>.
///
/// Implementations consume a <see cref="MelodicSegmentRequest"/> describing the
/// modal/textural context and produce a <see cref="MelodicSegmentResult"/> that
/// the projector hands off to its post-processing pipeline (accent weights,
/// note flags, chronon estimation). The executable layer is intentionally
/// scoped to *degree realization*; downstream surface synthesis stays in the
/// projector so behavioral output remains byte-identical to the legacy path.
/// </summary>
public interface IMelodicSegmentBehavior
{
    /// <summary>The kind this behavior services. Used by the dispatcher's invariants.</summary>
    MelodicSegmentKind Kind { get; }

    /// <summary>Realize the segment's degree sequence for the given request.</summary>
    MelodicSegmentResult Generate(MelodicSegmentRequest request);
}

/// <summary>
/// Inputs handed to an <see cref="IMelodicSegmentBehavior"/> for realization.
/// Mirrors the configuration surface that <see cref="ChantWordProjector"/>
/// previously consumed inline.
/// </summary>
public sealed record MelodicSegmentRequest
{
    public required MelodicSegmentKind SegmentKind { get; init; }

    /// <summary>Per-kind metadata pre-resolved from <see cref="MelodicSegmentBehaviorRegistry"/>.</summary>
    public required MelodicSegmentBehavior Behavior { get; init; }

    public required int Mode { get; init; }

    public required int FinalisMidi { get; init; }

    public required TextureState Texture { get; init; }

    public required RealizationHint Hint { get; init; }

    public required int TargetDegreeCount { get; init; }

    public required Random Rng { get; init; }

    public string? CentoReference { get; init; }

    public CentoFragmentPicker? FragmentPicker { get; init; }

    public ObligationState? ObligationState { get; init; }

    /// <summary>
    /// Per-run formula / motive memory. When non-null, recurring segment kinds
    /// (see <see cref="FormulaMemory.RecurringKinds"/>) consult this memory
    /// before realizing so the same role within a single chant generation run
    /// produces the same degree shape. Null disables memory consultation
    /// entirely (current default for kinds outside the recurring set, and for
    /// callers that have no run scope).
    /// </summary>
    public FormulaMemory? FormulaMemory { get; init; }

    /// <summary>
    /// Identity of the role this request fills, used as the
    /// <see cref="FormulaMemoryKey.RoleId"/> when consulting
    /// <see cref="FormulaMemory"/>. Examples: differentia id, antiphon
    /// node id, strophe label, respond id. Null/empty disables memory
    /// participation for this request even when the kind is recurring.
    /// </summary>
    public string? FormulaRoleId { get; init; }

    /// <summary>
    /// Final degree of the immediately previous word in the same phrase, or
    /// <c>null</c> when this is the first word of a phrase (or when no caller
    /// has threaded the value).
    ///
    /// <para>
    /// This is a pure courier from <see cref="ChantWordProjector"/> (the run
    /// authority) into the per-call request; the request itself never decides
    /// what counts as "previous." Authority for tracking and clearing the tail
    /// lives on the projector / orchestrator layer (see
    /// <see cref="ChantPhraseOrchestrator"/>), which is naturally phrase-scoped
    /// and so handles the "don't carry tail across phrase boundaries" policy
    /// for free.
    /// </para>
    ///
    /// <para>
    /// When non-null, the centonization path passes this through to
    /// <see cref="CentoFragmentPicker.Pick(int, Corpus.CantusFunctionalKind, CentoSelectionContext, System.Random)"/>
    /// as the <see cref="CentoSelectionContext.PreviousTailDegree"/> signal —
    /// the only signal on that overload that does not depend on the corpus's
    /// functional bucketing meaning what its name suggests, and therefore the
    /// only one safe to wire today (see the picker's XML doc for the full
    /// rationale).
    /// </para>
    /// </summary>
    public int? PreviousTailDegree { get; init; }

    /// <summary>
    /// Signed leap DEBT outstanding at the previous word's tail — sign = direction
    /// of the unanswered leap, magnitude = degrees of contrary conjunct recovery
    /// still owed (fifth → 3, fourth → 1) — computed by
    /// <see cref="Stochastic.StochasticWordGenerator.PendingLeapDebt"/> and
    /// threaded by the orchestrator alongside <see cref="PreviousTailDegree"/>
    /// (same phrase-scoped lifecycle). The stochastic walker inherits it as its
    /// initial leap-debt obligation, so a word that ends on an under-compensated
    /// leap constrains the next word's opening motion: no same-direction disjunct
    /// continuation and no further leap until the debt is repaid. 0 disables.
    /// </summary>
    public int PreviousTailLeapDebt { get; init; }

    /// <summary>
    /// D512: the move into <see cref="PreviousTailDegree"/> as the phrase sounded it; null where
    /// none (the phrase's first note).
    /// </summary>
    public int? PreviousTailMove { get; init; }

    /// <summary>
    /// D512: true inside the phrase pipeline — the word store and the walker draw the join move
    /// from <see cref="PreviousTailDegree"/> from <see cref="Grammar.WordJoinMoves"/> by
    /// <see cref="PreviousTailMove"/>. False keeps their older joins.
    /// </summary>
    public bool JoinFromCorpus { get; init; }

    /// <summary>
    /// Lowest scale degree (the contour VALLEY) of the immediately previous word
    /// in the same phrase, or <c>null</c> when this is the first word of a phrase
    /// (or when no caller has threaded the value). Companion to
    /// <see cref="PreviousTailDegree"/> / <see cref="PreviousTailLeapDebt"/> with
    /// the same phrase-scoped lifecycle (set by <see cref="ChantPhraseOrchestrator"/>,
    /// cleared at every phrase boundary).
    ///
    /// <para>
    /// Threaded so the stochastic walker can refuse a FRAMED tritone (ISS-057):
    /// an arch's apex forming a tritone with the valley that launched its ascent,
    /// when that valley lies in the PREVIOUS word (the cross-word frame the user
    /// flagged in asset "2-4" mm. 11–12 — a valley E in one word, the next word's
    /// arch peaking on B♭). The walker seeds its running minimum with this so the
    /// first apex after a join is judged against the inherited valley. A pure
    /// courier — the orchestrator is the authority that decides what counts as the
    /// previous word's valley and never carries it across phrase boundaries.
    /// </para>
    /// </summary>
    public int? PreviousContourLowDegree { get; init; }

    /// <summary>
    /// Forward-lookahead hint: a scale degree derived from the <i>next</i>
    /// word's per-kind <see cref="MelodicSegmentBehavior.PreferredOpeningAnchor"/>
    /// resolved against the active <see cref="Modal.ModalContract"/>. Used by
    /// the centonization picker as a soft target for this word's closing
    /// degree when no stronger end anchor is set.
    ///
    /// <para>
    /// This is a <i>typical opening</i> derived from per-kind metadata + modal
    /// contract — not a declared start, not a speculative projection of the
    /// next word, and not inferred from any corpus role label
    /// (<see cref="Corpus.CantusFunctionalKind"/>). It is a courier from
    /// <see cref="ChantPhraseOrchestrator"/>, which is the authority on
    /// phrase-locality (the hint is never carried across phrase boundaries
    /// and is cleared for the last word of a phrase).
    /// </para>
    ///
    /// <para>
    /// Resolution rule for the picker, in priority order:
    ///   (1) word i's own end anchor (end-anchor pass — not yet wired);
    ///   (2) <see cref="NextWordOpeningHint"/>;
    ///   (3) leave <see cref="Centonization.CentoSelectionContext.DesiredClosingDegree"/>
    ///       unset.
    /// </para>
    /// </summary>
    public int? NextWordOpeningHint { get; init; }

    /// <summary>D532: the kind of the word after this one; null where none is known. The
    /// walker draws an ordinary word's last note from the corpus's ordinary words before that
    /// kind of word.</summary>
    public MelodicSegmentKind? NextWordKind { get; init; }

    /// <summary>D529 first amendment: the note the walk starts on (degrees from the final) — a
    /// closing word's first note drawn from the corpus's closing words by the note before. The
    /// walker starts on it when the walk's own rules allow it from the note before (within the
    /// widest leap, no tritone, no leap while a leap is still owed); otherwise the join is drawn
    /// as usual. Null: the join is drawn as usual.</summary>
    public int? StartDegree { get; init; }

    /// <summary>
    /// Explicit per-call end-anchor degree override for word i. When set,
    /// takes priority over the kind's
    /// <see cref="MelodicSegmentBehavior.PreferredClosingAnchor"/> and over
    /// <see cref="NextWordOpeningHint"/> when the centonization picker
    /// computes <see cref="Centonization.CentoSelectionContext.DesiredClosingDegree"/>.
    ///
    /// <para>
    /// Use cases include cross-component conjunction targets that the kind
    /// itself cannot encode (e.g. a psalm-tone termination steered to a
    /// specific differentia landing pitch chosen at chant-section assembly time).
    /// Like the other ranking signals, this is a soft target the picker
    /// biases toward; the realized fragment may still close on a nearby
    /// degree if no candidate lands exactly on the anchor.
    /// </para>
    /// </summary>
    public int? EndAnchorDegree { get; init; }

    /// <summary>
    /// When true, <see cref="EndAnchorDegree"/> is a LANDING contract — the
    /// degree this word's own last note must sound — rather than a join
    /// target the walk lands adjacent to. Set by the orchestrator's
    /// medial-closure fallback (2026-06-10, asset "Analysis 03"). Consumed by
    /// the stochastic path only: a free walk's last note is snapped onto the
    /// anchor when locally legal; authored material (picker fragments, corpus
    /// words, cells) keeps its authored landing.
    /// </summary>
    public bool EndAnchorIsMedialLanding { get; init; }

    /// <summary>
    /// Soft register ceiling for the stochastic walk (a scale degree), derived
    /// from the enclosing phrase's type by <see cref="PhraseTypeRegisterPolicy"/>
    /// (2026-06-11). Null = unconstrained (climactic/melismatic phrases, or no
    /// phrase context). Candidates above the ceiling decay geometrically in the
    /// walker; never a hard wall.
    /// </summary>
    public int? RegisterCeilingDegree { get; init; }

    /// <summary>
    /// The fine phrase type's resolved contour contract for this word (ISS-071 Stage 1):
    /// the entry/target windows + behavior the coarse <see cref="MelodicSegmentKind"/>
    /// discards. <b>Inert at Stage 1</b> — threaded but not consumed, so realization is
    /// byte-identical. Stage 2 reads the entry/target at the phrase's first/last word;
    /// Stage 3 reads the behavior. Null when the phrase carries no type, or for callers
    /// outside the phrase pipeline.
    /// </summary>
    public PhraseRealizationContract? PhraseContract { get; init; }

    /// <summary>
    /// ISS-070 Stage 6 — the phrase's resolved Registral breath (the suite→unit→phrase
    /// cascade's Registral dial, derived to an ascent-lean delta). Consumed by the walker
    /// (always, since D463 removed the contour gate). Null when the breath is inert, or for
    /// callers outside the phrase pipeline.
    /// </summary>
    public RegistralBreathDrive? RegistralBreath { get; init; }

    /// <summary>
    /// D489 first amendment: the participating tones this word may recite on now — the
    /// mode's, unless the chant has not yet recited on its reciting tone enough to keep it
    /// ahead (<see cref="Grammar.RecitationTally"/>), when none. Null: the mode's
    /// (<see cref="Modal.ModeParticipatingTones"/>), for callers outside the phrase pipeline.
    /// </summary>
    public System.Collections.Generic.IReadOnlySet<int>? ParticipatingTones { get; init; }

    /// <summary>
    /// TRIAL: 2025-12-09 syllabic-centonization-routing
    /// When true, the centonize-hint branch in
    /// <see cref="DefaultMelodicSegmentBehavior"/> routes to the new
    /// <see cref="SyllabicCentonizer"/> path instead of the legacy top-K
    /// <see cref="CentoFragmentPicker"/> path. Defaults to false so the
    /// production realization remains byte-identical until callers opt in.
    /// Both <see cref="SyllabicCentonizer"/> and the head-note heuristic must
    /// also be wired (see <see cref="SyllabicCentonizer"/> /
    /// <see cref="InitialNoteHeuristic"/>) for the flag to take effect.
    /// </summary>
    public bool UseSyllabicCentonization { get; init; }

    /// <summary>
    /// Optional syllable-driven centonizer. Consulted only when
    /// <see cref="UseSyllabicCentonization"/> is true. Null disables the
    /// new path even if the flag is set (the dispatcher then degrades to
    /// the legacy chain).
    /// </summary>
    public SyllabicCentonizer? SyllabicCentonizer { get; init; }
}

/// <summary>
/// Output of an <see cref="IMelodicSegmentBehavior"/>. Carries the realized
/// degree sequence plus any echo metadata the projector needs to stamp onto
/// the resulting <see cref="ChantSchematic"/>. Empty <see cref="Degrees"/>
/// signals "no realization produced" — the projector treats this exactly as
/// the legacy <c>TryRealize</c> empty-array return.
/// </summary>
public sealed record MelodicSegmentResult
{
    public ImmutableArray<int> Degrees { get; init; } = ImmutableArray<int>.Empty;

    /// <summary>
    /// Per-note repercussion (strophic) counts paralleling <see cref="Degrees"/>, or empty
    /// when every note sounds once. Set when a stochastic recitation's repeated reciting-tone
    /// soundings were collapsed to a clean skeleton + counts (the recitation-dial unification);
    /// the projection engine stamps them onto the schematic so realization re-expands them.
    /// </summary>
    public ImmutableArray<int> RepercussionCounts { get; init; } = ImmutableArray<int>.Empty;

    /// <summary>
    /// Per-note stored modal color paralleling <see cref="Degrees"/> (D235(1)),
    /// or empty when the realization carries none (walker output, formula-memory
    /// replay, the corpus-word-query path). The projection engine hands it to
    /// the modal-color pass as Strong-tier evidence (D236(4)); it never changes
    /// the degrees themselves.
    /// </summary>
    public ImmutableArray<Corpus.FlatInference.StoredFlatClass> FlatClasses { get; init; }
        = ImmutableArray<Corpus.FlatInference.StoredFlatClass>.Empty;

    /// <summary>
    /// Cento reference to echo onto the resulting schematic. Null when the
    /// realization did not pin to a specific cento formula.
    /// </summary>
    public string? CentoReference { get; init; }

    /// <summary>
    /// Closure policy echo. Defaults to the request behavior's policy; specialized
    /// behaviors may override when a kind needs a context-sensitive policy.
    /// </summary>
    public MelodicClosurePolicy ClosurePolicy { get; init; } = MelodicClosurePolicy.PreserveGeneratedEnding;

    /// <summary>
    /// True when these degrees were replayed from the per-run formula memory
    /// rather than freshly realized — i.e. a recurring (kind, mode, role) motive
    /// hit. The projection engine stamps the resulting schematic's
    /// <see cref="Models.ChantSchematic.Provenance"/> as
    /// <see cref="Models.WordProvenance.Repeat"/> when set.
    /// </summary>
    public bool WasFormulaMemoryHit { get; init; }

    /// <summary>
    /// Which supply route actually produced <see cref="Degrees"/> (the chant
    /// role-record origin, D124 chant half): walker, cento fragment, corpus
    /// word query, formula-memory replay. Set at each realization return so
    /// the projection engine can stamp it onto the schematic; Unknown when a
    /// path predates the registry.
    /// </summary>
    public NoteRoles.ChantNoteOrigin Route { get; init; } = NoteRoles.ChantNoteOrigin.Unknown;

    public static MelodicSegmentResult Empty { get; } = new();
}
