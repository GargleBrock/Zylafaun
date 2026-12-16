using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Models;

/// <summary>
/// Immutable intermediate representation produced by a <see cref="Zylafaun.ViewModels.ChantStudio.WordNode"/>
/// and consumed by a <see cref="SchematicProcessor"/>.
///
/// Contains a sequence of pitch degrees (scale degree positions relative to the modal
/// finalis: finalis = 0, each ascending scale step = +1, octave = +7) with optional
/// per-note accent weights and contextual metadata.  This is the hand-off format between
/// the non-temporal generator domain (percent-space) and the temporal composition domain
/// (chronon-space).
///
/// Design notes:
/// - Pitches are scale degrees (diatonic step positions), not semitones or MIDI note numbers.
///   The SchematicProcessor maps degrees → semitones → MIDI using the modal context
///   via <see cref="Zylafaun.Services.Generators.GregorianChant.Modal.ModalContract.DegreeToSemitone"/>.
/// - AccentWeights, when present, must be the same length as Degrees.
///   A null AccentWeights array means "uniform accent."
/// - The record is intentionally small and serializable so it can be persisted
///   in the deep structure tree and round-tripped through CompositionMapper.
/// </summary>
public sealed record ChantSchematic
{
    /// <summary>
    /// Pitch degrees as scale positions relative to the modal finalis.
    /// Finalis = 0, each ascending scale step = +1, octave = +7.
    /// For example, in Mode 1 (D finalis): D=0, E=1, F=2, G=3, A=4, B♭=5, C=6, D'=7.
    /// </summary>
    public required ImmutableArray<int> Degrees { get; init; }

    /// <summary>
    /// Optional per-note accent weights in [0, 1].
    /// When non-empty, must have the same length as <see cref="Degrees"/>.
    /// A value of 1.0 means maximum accent; 0.0 means no accent.
    /// When empty, all notes are treated as uniformly accented.
    /// </summary>
    public ImmutableArray<double> AccentWeights { get; init; } = [];

    /// <summary>
    /// Optional per-note structural/performance flags from the corpus data model.
    /// When non-empty, must have the same length as <see cref="Degrees"/>.
    /// Carries structural boundaries (neume/syllable/word/phrase starts),
    /// accentuation type, cadence points, neume attributes (liquescent/quilisma/oriscus),
    /// and contour markers (peak/valley).
    /// When empty, no per-note annotations are available.
    /// </summary>
    public ImmutableArray<ChantNoteFlags> NoteFlags { get; init; } = [];

    /// <summary>
    /// The Modal mode number (1–8) that contextualizes the degree sequence.
    /// </summary>
    public int Mode { get; init; }

    /// <summary>
    /// MIDI note number of the modal finalis (e.g., 62 for D).
    /// Used by the SchematicProcessor to convert degrees → absolute MIDI pitches.
    /// </summary>
    public int FinalisMidi { get; init; }

    /// <summary>
    /// The texture state active when this schematic was produced.
    /// Informs the SchematicProcessor's duration allocation strategy.
    /// </summary>
    public TextureState Texture { get; init; }

    /// <summary>
    /// The melodic segment kind that sourced this schematic.
    /// Preserved for provenance and downstream accent/articulation decisions.
    /// </summary>
    public MelodicSegmentKind SegmentKind { get; init; }

    /// <summary>
    /// Explicit policy controlling whether downstream processing may add finalis bridge notes.
    /// </summary>
    public MelodicClosurePolicy ClosurePolicy { get; init; } = MelodicClosurePolicy.PreserveGeneratedEnding;

    /// <summary>
    /// Optional cento fragment reference that was used to produce the degrees.
    /// Null when the degrees were generated stochastically or via corpus fitting.
    /// </summary>
    public string? CentoReference { get; init; }

    /// <summary>
    /// Estimated total duration in chronons for the notes in this schematic.
    /// Computed by the projector from note count, neume structure, texture, and
    /// segment category.  Used by the <see cref="SchematicProcessor"/> as the default
    /// <see cref="DeepStructureNode.Length"/> when the parent tree has not yet allocated
    /// chronon budgets.
    ///
    /// Zero means "no estimate available — let the processor's existing Length govern."
    /// </summary>
    public ulong EstimatedChronons { get; init; }

    /// <summary>
    /// Optional per-note semitone adjustments applied at the Schematic→MIDI boundary.
    /// When non-empty, must have the same length as <see cref="Degrees"/>; each value
    /// is added to the semitone offset produced by
    /// <see cref="Zylafaun.Services.Generators.GregorianChant.Modal.ModalContract.DegreeToSemitone"/>
    /// before the absolute MIDI pitch is formed.
    ///
    /// Used by <see cref="Zylafaun.Services.Generators.GregorianChant.Modal.AccidentalInflectionPass"/>
    /// to encode contextual accidentals (e.g., raising B♭ to B♮ as an upper neighbor or
    /// cadential leading-tone in Protus/Tetrardus modes) without mutating the underlying
    /// scale-degree storage. Empty means "no adjustments — render degrees as-is."
    /// </summary>
    public ImmutableArray<int> SemitoneAdjustments { get; init; } = [];

    /// <summary>
    /// Optional per-note repercussion counts (the strophic articulation: bistropha = 2,
    /// tristropha = 3). When non-empty, must have the same length as <see cref="Degrees"/>;
    /// each value is the number of times that single structural degree is SOUNDED in
    /// succession (≥ 1). A value of 1 (and the empty default) means a single attack.
    ///
    /// This keeps the melodic SKELETON clean: a repercussion is one degree carrying a
    /// count, NOT a run of repeated degrees — so the grammar, shape-memory, and conformance
    /// see <c>A-G-F-E-D</c> ("the A has count 3"), and the repeated soundings materialize
    /// only at realization (<see cref="SchematicProcessor"/> expands one count-N degree into
    /// N soundings, each occupying ~a full note-value — the MULTIPLY time model). Empty means
    /// "every degree sounds once" — byte-identical to the pre-repercussion pipeline.
    /// </summary>
    public ImmutableArray<int> RepercussionCounts { get; init; } = [];

    /// <summary>
    /// Stable identifier for this schematic instance.  Acts as the join key
    /// between the schematic and the surface events emitted from it via
    /// <see cref="ProgenitorLink.SchematicId"/>.  Defaults to a fresh
    /// <see cref="Guid"/> so every constructed schematic is uniquely
    /// addressable without requiring callers to opt in.
    /// </summary>
    public Guid SchematicId { get; init; } = Guid.NewGuid();

    /// <summary>
    /// <see cref="DeepStructureNode.Id"/> of the originating
    /// <see cref="Zylafaun.ViewModels.ChantStudio.WordNode"/>.
    /// Null when the schematic was not produced by a word node (e.g. corpus
    /// playback or ad-hoc generation).  Lets surface events resolve upward
    /// through the tree without holding a hard reference to the word.
    /// </summary>
    public string? SourceWordId { get; init; }

    /// <summary>
    /// The phrase component that contained the source word at schematic
    /// production time.  Carried so that downstream surface-event provenance
    /// can answer "which part of the phrase produced this note?" without a
    /// full upward tree walk.  Defaults to
    /// <see cref="PhraseComponentKind.Intonation"/> when unspecified.
    /// </summary>
    public PhraseComponentKind PhraseComponent { get; init; } = PhraseComponentKind.Intonation;

    /// <summary>
    /// Where this word's notes came from — generation, formula-memory reuse,
    /// contrafactum rhythm borrowing, or a user hand-edit.  Surfaced to the user
    /// as the origin badge in the Word Editor.  Defaults to
    /// <see cref="WordProvenance.Generated"/>; the projection engine promotes it
    /// to <see cref="WordProvenance.Repeat"/> / <see cref="WordProvenance.Contrafactum"/>
    /// at realization time, and the piano-roll back-propagation path promotes it
    /// to <see cref="WordProvenance.User"/> on a hand-edit.
    /// </summary>
    public WordProvenance Provenance { get; init; } = WordProvenance.Generated;

    /// <summary>
    /// Which supply route produced this word's pitch material (the chant
    /// role-record origin, D124 chant half). For a spliced cadence word the
    /// value describes the APPROACH region; notes at or past
    /// <see cref="CellRegionStart"/> are the authored cell's and read as
    /// <see cref="Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.AuthoredCell"/>
    /// regardless. Defaults to Unknown so legacy producers stay honest.
    /// </summary>
    public Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin SupplyRoute { get; init; }
        = Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.Unknown;

    /// <summary>
    /// The word's cadential standing as requested of the projection engine
    /// (internal cadential event / mediatio / terminatio). Meaningful only for
    /// notes that carry a cadence flag in <see cref="NoteFlags"/> — the role
    /// record gates on those flags, so a non-cadential word's value is inert.
    /// </summary>
    public Services.Generators.GregorianChant.Cadence.CadentialEventRole CadentialRole { get; init; }
        = Services.Generators.GregorianChant.Cadence.CadentialEventRole.InternalCadentialEvent;

    /// <summary>
    /// Index into <see cref="Degrees"/> where the authored cadence-formula
    /// region (the spliced cell) begins: the approach occupies [0, start), the
    /// cell [start, end]. −1 (the default) when this word holds no authored
    /// formula region.
    /// </summary>
    public int CellRegionStart { get; init; } = -1;

    /// <summary>
    /// Per-note origin overlay paralleling <see cref="Degrees"/> (D282), for a
    /// word whose notes came from MORE than the two regions
    /// <see cref="SupplyRoute"/> + <see cref="CellRegionStart"/> can describe —
    /// today the elaborated cadence word, where ornament tones inserted between
    /// authored cell tones read
    /// <see cref="Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.ElaborationInserted"/>
    /// while the authored tones keep AuthoredCell. Empty (the default) means the
    /// two-region derivation stands; a note past the overlay's length (an
    /// engine-appended closure bridge) also falls back to it.
    /// </summary>
    public System.Collections.Immutable.ImmutableArray<Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin> NoteOrigins { get; init; }
        = System.Collections.Immutable.ImmutableArray<Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin>.Empty;

    /// <summary>
    /// Per-note quick-delivery mask paralleling <see cref="Degrees"/> (D280 second
    /// amendment, 2026-09-04): true on an elaboration-inserted ornament tone whose
    /// figure drew the QUICK delivery — the rhythm pass
    /// (<see cref="SchematicProcessor"/>) keeps such a tone at the short value and
    /// hands its surplus time to the tone the figure decorates, so the word's
    /// total is unchanged. Empty (the default) means no quick delivery in this
    /// word: every duration flows through the allocator untouched — the
    /// syllable-paced delivery, and the pre-knob behavior.
    /// </summary>
    public System.Collections.Immutable.ImmutableArray<bool> OrnamentQuickDelivery { get; init; }
        = System.Collections.Immutable.ImmutableArray<bool>.Empty;

    /// <summary>
    /// Non-zero on a contrafactum repeat: a deterministic salt instructing the
    /// rhythm pass (<see cref="SchematicProcessor"/>) to re-roll this word's
    /// per-note durations after allocation — same pitches, new timing. Zero (the
    /// default) means "no re-roll", so every ordinary word is byte-identical.
    /// Generation-transient: derived from the repeat's seed at generation time and
    /// not serialized (a saved chant already carries its baked durations).
    /// </summary>
    public int RhythmRerollSalt { get; init; }

    /// <summary>
    /// Validates internal consistency.
    /// </summary>
    public bool IsValid =>
        Degrees.Length > 0
        && (AccentWeights.IsDefaultOrEmpty || AccentWeights.Length == Degrees.Length)
        && (NoteFlags.IsDefaultOrEmpty || NoteFlags.Length == Degrees.Length)
        && (SemitoneAdjustments.IsDefaultOrEmpty || SemitoneAdjustments.Length == Degrees.Length)
        && (RepercussionCounts.IsDefaultOrEmpty
            || (RepercussionCounts.Length == Degrees.Length && AllAtLeastOne(RepercussionCounts)));

    private static bool AllAtLeastOne(ImmutableArray<int> counts)
    {
        foreach (int c in counts)
            if (c < 1) return false;
        return true;
    }
}
