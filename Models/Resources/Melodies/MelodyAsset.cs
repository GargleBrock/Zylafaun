using System;
using System.Collections.Immutable;
using Zylafaun.Models.Curves;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Models.Resources.Melodies;

/// <summary>
/// A function curve (e.g. the asset's tempo lane) persisted alongside a
/// <see cref="MelodyAsset"/> so per-asset function-lane edits survive reload.
/// Keyed by the composition function-curve name (e.g. <c>Composition.TempoCurveName</c>).
/// </summary>
public sealed record MelodyFunctionCurve(string CurveName, IPiecewiseMeteredCurve Curve);

/// <summary>
/// A melody asset stored in the <see cref="ResourceRegistry"/> under
/// <see cref="ResourceKind.Melody"/>.
///
/// Represents a complete chant melody as a free-floating bar list (channel)
/// allocated in the <see cref="ChannelDomain.LocalResource"/> domain.
/// The bar list IS the channel — each bar holds the events for one logical
/// segment of the melody.
///
/// Lifecycle:
///   1. <see cref="SchematicSurfaceEmitter"/> produces a <see cref="SurfaceEmission"/>.
///   2. Caller wraps the emission into a <see cref="MelodyAsset"/>.
///   3. Asset is registered in <see cref="ResourceRegistry"/> via
///      <c>ResourceKind.Melody</c> + <see cref="ResourceNameId"/>.
///   4. When integrated into a composition, bars are spliced into the
///      composition's measure array at the appropriate channel index.
/// </summary>
public sealed record MelodyAsset : IEditableAsset
{
    /// <summary>
    /// The ordered list of channel bars that constitute this melody.
    /// For metric chant: <see cref="ChannelBar_Voice"/> bars.
    /// For a-metric chant: <see cref="ChannelBar_AMetricVoice"/> bars.
    /// </summary>
    public required ImmutableArray<ChannelBar> Bars { get; init; }

    /// <summary>
    /// Whether the bars are metric or a-metric.
    /// </summary>
    public SurfaceBarKind BarKind { get; init; }

    /// <summary>
    /// The rhythm approach that produced this melody.
    /// </summary>
    public RhythmApproach RhythmApproach { get; init; }

    /// <summary>
    /// Channel key allocated from <see cref="ChannelDomain.LocalResource"/>.
    /// Uniquely identifies this melody's channel in the key space.
    /// </summary>
    public int ChannelKey { get; init; }

    /// <summary>
    /// Local asset name ID identifying the melody in the asset list.
    /// Corresponds to the Configuration Name ID in the ChantResourceStorageControl.
    /// </summary>
    public required string ResourceNameId { get; init; }

    /// <summary>
    /// Optional source mode metadata (chant-specific when present).
    /// Non-chant assets may leave this null.
    /// </summary>
    public int? Mode { get; init; }

    /// <summary>
    /// Optional source finalis metadata (chant-specific when present).
    /// Non-chant assets may leave this null.
    /// </summary>
    public int? FinalisMidi { get; init; }

    /// <summary>
    /// Optional default playback tempo for this asset in BPM.
    /// </summary>
    public int? DefaultTempoBpm { get; init; }

    /// <summary>
    /// The time signature this melody was generated under — the bar grid its bars
    /// were sliced/guided on. Drives the editing workspace's bar width and the 4/4
    /// guide spacing on load so display matches generation. Null = legacy/4-4.
    /// </summary>
    public TimeSignature? TimeSignature { get; init; }

    /// <summary>
    /// The asset's key signature (D475, his order 2026-11-09: a new asset asks for a time
    /// signature and a key signature): the key asked when it was begun in the piano roll,
    /// or the one standing at its start when saved. Placed at the asset's start when it is
    /// opened again. Null = none given (assets made before D475, and generated ones).
    /// </summary>
    public KeySignature? KeySignature { get; init; }

    /// <summary>
    /// How a pitch outside the asset's key is written when its note names no spelling — flats
    /// or sharps (D475 second amendment): asked with the key when the asset is begun, kept by
    /// the key marker at its start, and placed on that marker again when it is opened.
    /// </summary>
    public ChromaticSpelling ChromaticSpelling { get; init; } = ChromaticSpelling.Flats;

    /// <summary>
    /// UTC time this melody's content was generated/saved. Stamped at creation in
    /// the generation pipeline and round-tripped to disk so assets can be dated
    /// (e.g. to bisect a regression). Null for assets created before timestamps
    /// existed — display as "unknown".
    /// </summary>
    public DateTime? GeneratedUtc { get; init; }

    /// <summary>
    /// Total chronon span of the melody across all bars.
    /// </summary>
    public ulong TotalChronons { get; init; }

    /// <summary>
    /// Total number of events across all bars.
    /// </summary>
    public int EventCount => Bars.IsDefaultOrEmpty ? 0 : Bars.Sum(b => b.EventCount);

    /// <summary>
    /// Optional generation recipe — a versioned snapshot of every Diatonic Modal Monophony
    /// Studio input needed to deterministically regenerate this melody.
    /// When present, this asset is treated as parameterized: editing it opens
    /// the Diatonic Modal Monophony Studio (rather than the piano roll) with the recipe
    /// re-applied so the user can tweak inputs and re-save.
    /// </summary>
    public ChantGenerationRecipe? Recipe { get; init; }

    /// <summary>
    /// What the Byzantine chant studio needs to open this chant again as it was saved; null for
    /// every other melody.
    /// </summary>
    public Zylafaun.Services.Generators.ByzantineChant.ByzantineChantRecipe? ByzantineRecipe { get; init; }

    /// <summary>
    /// True when the melody was saved with its generator (D583), whichever generator that is:
    /// opening it opens the generator's studio as well as the piano roll. A further generator
    /// whose settings a melody carries is added here.
    /// </summary>
    public bool HasGenerator => Recipe != null || ByzantineRecipe != null;

    /// <summary>
    /// True for a chant, which is monophonic and holds no chords (D616): a melody made by the
    /// Gregorian or the Byzantine generator, whatever form it was saved in, and every a-metric one.
    /// </summary>
    public bool IsChant => BarKind == SurfaceBarKind.Ametric || HasGenerator
        || GeneratorProvenance is GeneratorGregorian or GeneratorByzantine;

    /// <summary>
    /// The tuning the melody sounds in, embedded as a composition's is (D135, D580): a copy,
    /// not a pointer into the Tunings library. Null is standard equal temperament.
    /// </summary>
    public Zylafaun.Models.Resources.Tunings.TuningAsset? Tuning { get; init; }

    /// <summary>Provenance value identifying a melody produced by the Byzantine generator.</summary>
    public const string GeneratorByzantine = "Byzantine";

    /// <summary>Provenance value identifying a melody produced by the Gregorian generator.</summary>
    public const string GeneratorGregorian = "Gregorian";

    /// <summary>Provenance value identifying a tone row accepted from the 12-tone Row Studio.
    /// (Was "TwelveToneSerial" before the 2026-07-27 rename; the load-path normalizer
    /// in CompositionMapper maps the old value forward.)</summary>
    public const string GeneratorTwelveToneRow = "TwelveToneRow";

    /// <summary>
    /// Generator-type provenance for this asset (e.g. <see cref="GeneratorGregorian"/>),
    /// or null for hand-authored / imported melodies. Unlike <see cref="Recipe"/> (which is
    /// only present for re-editable "Save Asset" output), this is stamped unconditionally at
    /// generation, so a Gregorian is recognizable whether it was saved, exported, or is a
    /// live draft. Round-tripped to disk. Drives the transport's chant-aware "advance to next rest".
    /// </summary>
    public string? GeneratorProvenance { get; init; }

    /// <summary>
    /// Per-asset function-lane curves (e.g. the tempo curve edited in the asset
    /// piano roll). Persisted so edits survive across sessions; empty for assets
    /// that have never had their function lanes touched.
    /// </summary>
    public ImmutableArray<MelodyFunctionCurve> FunctionCurves { get; init; } = ImmutableArray<MelodyFunctionCurve>.Empty;

    /// <summary>
    /// Persisted velocity/aftertouch envelope for the asset's velocity lane, so the
    /// user's velocity edits survive across sessions. Null for assets whose velocity
    /// lane has never been shaped (or older files predating envelope persistence).
    /// </summary>
    public VelocityEnvelopeSnapshot? VelocityEnvelope { get; init; }

    /// <summary>
    /// D520 fifth amendment (2026-11-18): the velocity range scale of the asset's voice, −1
    /// to +1; 0 when none is set. In a composition a voice keeps it on its channel record; an
    /// asset has no channel records, so it keeps it here. Each note's set velocity travels
    /// with the note itself.
    /// </summary>
    public double VelocityRangeScale { get; init; }

    /// <summary>
    /// D124.2 transit: the ORIGINAL pre-normalization cantus-firmus tones,
    /// captured by the C12 normalizer when it rewrites a chant asset for
    /// cantus-firmus use. Rides the derived, counterpoint-internal asset only —
    /// never a registered store asset, never serialized with the asset — on its
    /// way to the assembled composition, which embeds it as the FROZEN source
    /// layer the per-note provenance indices point into. Empty everywhere else.
    /// </summary>
    public ImmutableArray<CantusSourceTone> CantusSourceTones { get; init; }
        = ImmutableArray<CantusSourceTone>.Empty;

    /// <summary>
    /// Absolute chronon spans of HOLE regions (user-emptied phrase/word slots) on the
    /// pseudo-metric (metric) channel. The saved bars carry notes only — filler is
    /// reconstructed on load — so these spans tell the load-time gap-fill which gaps are
    /// holes, to render them as <see cref="ZyArtifact"/> (an undefined region) instead of a
    /// plain <see cref="ZyRest"/>. Empty for the common no-hole case and for a-metric assets.
    /// </summary>
    public ImmutableArray<ChrononSpan> HoleSpans { get; init; } = ImmutableArray<ChrononSpan>.Empty;

    /// <summary>
    /// Responsorial sections (ruling A22) on this melody's absolute chronon timeline: where the
    /// chant is handed between the solo choir and the regular choir. Derived from the suite units
    /// at save/draft time; empty when the unit sequence has no solo/regular alternation, and for
    /// hand-authored/imported melodies. The piano roll's annotation lane displays these in asset mode.
    /// </summary>
    public ImmutableArray<ResponsorialSectionSpan> ResponsorialSections { get; init; } = ImmutableArray<ResponsorialSectionSpan>.Empty;

    /// <summary>
    /// The row markers of a tone row accepted from the 12-tone Row Studio (his
    /// ruling 2026-07-28, D42: a marker is part of the row data). Each marker
    /// names ORDER POSITIONS — 0-based indices into the row — not moments on the
    /// chronon timeline, so the markers are independent of whatever rhythm the
    /// row is given (the saved equal quarters are placeholders, D34). Empty for
    /// every asset that is not a tone row, and for rows saved with no markers.
    /// </summary>
    public ImmutableArray<RowMarker> RowMarkers { get; init; } = ImmutableArray<RowMarker>.Empty;

    /// <inheritdoc />
    public string EditorKey => "Melody";
}
