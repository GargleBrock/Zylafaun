using System.Text.Json.Serialization;

namespace Zylafaun.Services.Serialization.Dtos;

/// <summary>
/// Top-level file envelope for a saved composition.
/// Contains a schema version, the composition data, and embedded snapshots of
/// any global resources the composition references.
/// </summary>
public sealed class CompositionFileDto
{
    /// <summary>
    /// Schema version for forward/backward compatibility.
    /// Increment when the DTO shape changes.
    /// </summary>
    public int SchemaVersion { get; set; } = Zylafaun.Services.Serialization.CompositionMapper.CurrentSchemaVersion; // 3 since D458 stage 1: notated values (2: today's whole note, D458 third amendment)

    /// <summary>
    /// The composition data.
    /// </summary>
    public CompositionDto Composition { get; set; } = new();

    /// <summary>
    /// Snapshots of global resources referenced by this composition.
    /// Embedded at save time so the file is self-contained and portable.
    /// On load, these can be compared against the live global registry by Id + Version.
    /// </summary>
    public List<GlobalResourceSnapshotDto> GlobalResourceSnapshots { get; set; } = [];

    /// <summary>
    /// The main window's layout when the composition was saved with Windows ▸ Save Layout
    /// With Composition ticked (D482 fourth amendment, 2026-11-10): the docking layout as the
    /// docking library writes it, with the Blackboard's place added. Null — and absent from
    /// the file — when it was saved without; File ▸ Open puts a layout the file holds back on
    /// the screen. View state, not music: it is not part of the composition.
    /// </summary>
    public string? WindowLayout { get; set; }

    /// <summary>
    /// Ruling D503 (2026-11-14): the generative tree the piece came to be by, kept so an
    /// opened file can show it in the Navigator, in the same node record the composition's own
    /// structure uses (kinds, levels and branch numbers kept). Null, and absent, when the
    /// piece has none or the save turned it off.
    /// </summary>
    public DeepStructureNodeDto? GenerativeTree { get; set; }
}

/// <summary>
/// Snapshot of a single global resource, embedded in the composition file.
/// </summary>
public sealed class GlobalResourceSnapshotDto
{
    public string Kind { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public int Version { get; set; }
    public string? Label { get; set; }

    /// <summary>
    /// JSON-serialized payload of the resource.
    /// Opaque to the file format; the resource kind determines deserialization.
    /// </summary>
    public string? PayloadJson { get; set; }
}

/// <summary>
/// DTO for the Composition model (identity, timing, structure).
/// </summary>
public sealed class CompositionDto
{
    public string CompositionId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Creator { get; set; } = string.Empty;
    public int Tempo { get; set; }
    public int TicksPerQuarterNote { get; set; }

    /// <summary>
    /// The velocity ceiling a note carrying an aftertouch curve is struck at
    /// (ruling D136 first amendment). 0 or absent — every file written before the
    /// setting existed — reads as the default, so old compositions load unchanged.
    /// </summary>
    public int VelocityCeiling { get; set; }

    /// <summary>
    /// The two per-composition playback output toggles (ruling D281): soundfont
    /// engine and MIDI out, each independently on or off. Nullable so a file
    /// written before 2026-09-04 (both keys absent) reads as the defaults —
    /// soundfont on, MIDI off, the pre-D281 behavior.
    /// </summary>
    public bool? SoundfontOutputEnabled { get; set; }

    public bool? MidiOutputEnabled { get; set; }

    /// <summary>The third output toggle, the plugin instrument (ruling D611). Absent reads as off.</summary>
    public bool? PluginOutputEnabled { get; set; }

    /// <summary>Whether the notes have vibrato through SynfulOrchestra (ruling D612 third amendment). Absent reads as on.</summary>
    public bool? VibratoEnabled { get; set; }
    public string RhythmApproach { get; set; } = Zylafaun.Services.Generators.GregorianChant.Structure.RhythmApproachNames.StoredPseudoMetric;
    /// <summary>Generator-type provenance (e.g. "Gregorian"); null for hand-authored content.</summary>
    public string? GeneratorProvenance { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ModifiedAt { get; set; }

    /// <summary>
    /// The number the composition's next event will be given (D448 first amendment).
    /// Absent from a file saved before 2026-11-05 evening; such a file's events are
    /// numbered afresh from 0 on load.
    /// </summary>
    public ulong? NextEventId { get; set; }

    public CompositionInitDataDto? Definition { get; set; }
    /// <summary>
    /// LEGACY, read-only: attributes as bare names, the form saved before 2026-07-15.
    /// Files written since carry <see cref="AttributeDefinitions"/> instead and leave
    /// this empty. Kept so older saves still load — each name is read back as an
    /// attribute of that name carrying that one bare atom. Never remove it.
    /// </summary>
    public List<string> Attributes { get; set; } = [];

    /// <summary>The composition's attributes, whole: name, atoms and fixed properties.</summary>
    public List<ZyAttributeDto> AttributeDefinitions { get; set; } = [];

    /// <summary>
    /// The composition's LOCAL palettes (ruling D252). Absent from every file
    /// written before palettes existed, which reads back as an empty list and is
    /// correct — such a composition simply has none. System palettes are NOT here:
    /// they live in the system store and are referred to, not copied.
    /// </summary>
    public List<PaletteDefinitionDto>? Palettes { get; set; }

    /// <summary>
    /// The composition's idiom set (rulings D160/D161): one record per ASSIGNED
    /// idiom ID — name, base idiom, style, weight and that ID's attributes. Null
    /// in files written before 2026-08-12; on load such a file's single Foundation
    /// IdiomResource becomes ID α (see CompositionMapper.RestoreIdiomSet).
    /// </summary>
    public List<IdiomIdRecordDto>? IdiomSet { get; set; }

    /// <summary>
    /// The composition's channel resource pool (rulings D165/D168): the defined
    /// surface/event channels, whether or not instantiated anywhere. Written by
    /// EVERY file saved since 2026-08-14, even when empty — its absence is what
    /// marks a file as pre-dating the staves-as-resources model, whose stored
    /// surface channels then fail to load ("Will just make new ones", D168).
    /// Per-member instantiations ride inside <see cref="SketchForm"/>.
    /// </summary>
    public ChannelResourcePoolDto? ChannelResources { get; set; }

    /// <summary>
    /// The composition's sketch — the form under construction (ruling A19: the
    /// sketch is part of the composition and stored with it). The FormDefinition
    /// model carries its own stable JSON shape ("$kind"-discriminated members,
    /// the same contract the retired per-machine sketch file used), so it is
    /// embedded directly rather than re-described as DTOs. Null in files written
    /// before 2026-07-19 — read back as an empty form.
    /// </summary>
    public Zylafaun.Models.Sketch.FormDefinition? SketchForm { get; set; }

    /// <summary>
    /// The sketch's local palette (D469): the attributes behind its palette buttons,
    /// in order, whole. Written only when it holds any; absent from every file
    /// written before 2026-11-08, which reads back as an empty palette.
    /// </summary>
    public List<ZyAttributeDto>? SketchPalette { get; set; }

    // No length field: a composition carries no length (D74 first amendment,
    // 2026-11-22). A file holding "approximateMinutes" reads without it.
    public List<CompositionMarkDto> Marks { get; set; } = [];
    public List<MeterDto> Meters { get; set; } = [];
    public List<ChannelMetadataDto> Channels { get; set; } = [];
    public List<ChannelSetDto> ChannelSets { get; set; } = [];
    public List<MeasureDto> Measures { get; set; } = [];
    public DeepStructureNodeDto? RootSheaf { get; set; }

    /// <summary>
    /// Per-domain allocation counters for <see cref="Zylafaun.Models.ChannelKeyManager"/>.
    /// Index corresponds to <see cref="Zylafaun.Models.ChannelDomain"/> ordinal.
    /// Null when loading older files that pre-date the key manager.
    /// </summary>
    public List<int>? KeyManagerCounters { get; set; }

    /// <summary>
    /// Composition-local resources (MelodyAssets, IdiomResources, ToneRows, etc.).
    /// Null when loading older files that pre-date local resource persistence.
    /// </summary>
    public List<LocalResourceDto>? LocalResources { get; set; }

    /// <summary>
    /// Surface span descriptors referencing resources on specific channels.
    /// Null when loading older files that pre-date span persistence.
    /// </summary>
    public List<SurfaceSpanDescriptorDto>? SurfaceSpans { get; set; }

    /// <summary>
    /// PseudoMetric / Free Metric rhythm tuning parameters active when the
    /// composition was saved.  Null for older files or non-pseudo-metric approaches.
    /// </summary>
    public RhythmTuningDto? RhythmTuning { get; set; }

    /// <summary>
    /// The composition's FROZEN embedded source (ruling D124.2): the
    /// cantus-firmus chant exactly as it stood before the C12 normalization,
    /// one row per source note in absolute-time order. Per-note
    /// <see cref="ChannelEventDto.RoleSourceIndex"/> values point into this
    /// table by position — row order is the contract, never reorder. Null for
    /// compositions without a counterpoint source layer and for every
    /// pre-Stage-C file.
    /// </summary>
    public List<CantusSourceToneDto>? CantusSource { get; set; }

    /// <summary>
    /// The composition's FROZEN theme table (ruling D141): one row per piece
    /// of thematic material, in vocabulary order. A member note's role record
    /// names its theme by row position (the 16-bit figure-index field) — row
    /// order is the contract, never reorder. Null for compositions without a
    /// counterpoint thematic layer and for every pre-D141 file.
    /// </summary>
    public List<ThemeTableEntryDto>? ThemeTable { get; set; }

    /// <summary>
    /// The tuning this composition sounds in, embedded rather than referenced (ruling
    /// D135, 2026-08-10): the text of the Scala scale file and, when there is one, of
    /// the Scala keyboard mapping file. The file therefore carries everything needed to
    /// sound the piece, and nothing done to the tuning library can reach it.
    /// <para>Null in every composition saved before 2026-08-10 and in any saved without
    /// a tuning chosen; such a composition sounds as standard equal temperament, which
    /// is exactly how it sounded before this field existed.</para>
    /// </summary>
    public TuningAssetDto? Tuning { get; set; }
}

/// <summary>
/// One row of <see cref="CompositionDto.CantusSource"/> — one pre-normalization
/// source note (D124.2).
/// </summary>
public sealed class CantusSourceToneDto
{
    public ulong Start { get; set; }
    public ulong Duration { get; set; }
    public int Pitch { get; set; }

    /// <summary>Tie flags ("Left", "Right", "Both"); null = no tie — the
    /// same string form note events use.</summary>
    public string? Tie { get; set; }
}

/// <summary>
/// One row of the composition's FROZEN theme table (ruling D141) — one piece
/// of thematic material. Row order is the theme-ID contract (a member note's
/// 16-bit figure index names its row by position) — never reorder.
/// <see cref="Kind"/> is the counterpoint vocabulary's FigureKind value
/// (Soggetto 0, HeadCell 1, TailCell 2, InteriorSegment 3; append-only).
/// </summary>
public sealed class ThemeTableEntryDto
{
    public string Name { get; set; } = string.Empty;
    public byte Kind { get; set; }
    public int Phrase { get; set; }
    public List<int> Contour { get; set; } = new();
    public List<long> Durations { get; set; } = new();
    public int FirstGiven { get; set; }
}

/// <summary>
/// Pseudo-metric / Free Metric rhythm tuning parameters.
/// Mirrors the dialog-facing properties of RhythmRealizationParameters.
/// </summary>
public sealed class RhythmTuningDto
{
    public double ParameterizationBlend { get; set; } = 1.0;
    public double ShortToNormalRatio { get; set; } = 1.0;
    public double LongToNormalRatio { get; set; } = 2.0;

    /// <summary>Strict (true) or Free; stored under <see cref="StrictMensural"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool PseudoMetric { get => StrictMensural; set => StrictMensural = value; }

    /// <summary>The STORED name of <see cref="PseudoMetric"/> (D441), kept in saved files.</summary>
    public bool StrictMensural { get; set; } = true;
    public int ClusterWindowSize { get; set; } = 0;
    public double ClusterDensityThreshold { get; set; } = 0.75;
    public double ClusterThinningStrength { get; set; } = 0.5;
    public double ClusterRedistributionStrength { get; set; } = 0.5;

    // Metered agogic gradient.
    public bool EnableMeteredGradient { get; set; } = false;
    public double GradientRealization { get; set; } = 0.0;
    /// <summary>Free Metric granularity (D441): 16, 32 or 64; absent in older files, read as 32.</summary>
    public int FreeMetricGranularity { get; set; } = 32;

    // Duration Rates — per-length usage weights (Latin: Primum=16th … Sedecuplum=whole).
    public double UsageWeightPrimum { get; set; } = 0.0;
    public double UsageWeightDuplex { get; set; } = 0.45;
    public double UsageWeightQuadruplex { get; set; } = 0.35;
    public double UsageWeightOctuplum { get; set; } = 0.12;
    public double UsageWeightSedecuplum { get; set; } = 0.0;
    public int MinSixteenthSpacing { get; set; } = 3;
}

/// <summary>
/// DTO for CompositionInitData (dialog snapshot).
/// </summary>
public sealed class CompositionInitDataDto
{
    public string Title { get; set; } = string.Empty;
    public string Creator { get; set; } = string.Empty;
    public int InitialTempo { get; set; }
    public int BeatsPerBar { get; set; }
    public int BeatUnit { get; set; }
    public int MeasureCount { get; set; }
    public int Ppq { get; set; }
    public string KeyNote { get; set; } = "C";
    public string KeyMode { get; set; } = "Major";
    public bool AutoFill { get; set; }
    public int SurfaceChannelCount { get; set; }
    public bool StrictMeasureCount { get; set; }
    public bool MeterSpecified { get; set; }
}

/// <summary>
/// DTO for CompositionMark.
/// </summary>
public sealed class CompositionMarkDto
{
    public long AbsoluteTicks { get; set; }
    public string? Label { get; set; }
}

/// <summary>
/// DTO for ZyMeter (time signature + beat map).
/// </summary>
public sealed class MeterDto
{
    public string Id { get; set; } = string.Empty;
    public string? Label { get; set; }
    public int Numerator { get; set; }
    public int Denominator { get; set; }
    public Dictionary<int, double[]> AccentsBySubdivision { get; set; } = [];
}

/// <summary>
/// DTO for ChannelMetadata.
/// </summary>
public sealed class ChannelMetadataDto
{
    public int ChannelIndex { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ChannelKind { get; set; } = "DeepStructure";
    public int HierarchyLevel { get; set; }
    public int? ScoreOrder { get; set; }
    public bool IsMuted { get; set; }
    public bool IsSolo { get; set; }
    public int Volume { get; set; }
    public int Pan { get; set; }
    public List<int> AffectedSurfaceChannels { get; set; } = [];
    public List<int> SourceDeepChannels { get; set; } = [];
    public Dictionary<string, object?> Parameters { get; set; } = [];

    /// <summary>The voice's instrument (D412), or null — absent from files written before it.</summary>
    public VoiceInstrumentDto? Instrument { get; set; }

    /// <summary>The channel's staff type by name (D414 sixth amendment), "FiveLine"; absent
    /// from files written before it, which open on the five-line staff.</summary>
    public string? StaffType { get; set; }

    /// <summary>The MIDI message chosen for the channel's aftertouch (D281 tenth amendment),
    /// "key-pressure", "mod-wheel" or "expression"; absent when none is chosen in the piece,
    /// and the channel then has the setting of its MIDI number (fifteenth amendment).</summary>
    public string? AftertouchMessage { get; set; }

    /// <summary>The mod wheel value sent for the level 127, 1 to 127.</summary>
    public int? HighestModWheelValue { get; set; }

    /// <summary>The Expression, controller 11, sent to the channel's instrument, 1 to 127
    /// (D281 thirteenth amendment); absent when it is 127, and from files written before it.</summary>
    public int? Expression { get; set; }

    /// <summary>The voice's mod wheel curve, drawn in its mod wheel lane (D281 fourteenth
    /// amendment); absent when the voice has none.</summary>
    public Zylafaun.Models.Curves.CurveDto? ModWheelCurve { get; set; }
}

/// <summary>
/// DTO for VoiceInstrument (D412): the instrument's name and its key as a letter (0 = C … 6 = B)
/// and an alteration (−1 flat, +1 sharp).
/// </summary>
public sealed class VoiceInstrumentDto
{
    public string Name { get; set; } = string.Empty;
    public int KeyLetter { get; set; }
    public int KeyAlteration { get; set; }
}

/// <summary>
/// DTO for ChannelSet.
/// </summary>
public sealed class ChannelSetDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<int> ChannelIndices { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public bool IsSystemDefault { get; set; }
}

/// <summary>
/// DTO for Measure.
/// </summary>
public sealed class MeasureDto
{
    public string MeasureId { get; set; } = string.Empty;
    public int MeasureNumber { get; set; }
    public ulong StartTime { get; set; }
    public ulong Duration { get; set; }
    public string? MeterId { get; set; }
    /// <summary>The sketch leaf the bar belongs to (D544); absent in an undivided composition.</summary>
    public string? SketchLeafId { get; set; }
    public List<ChannelBarDto> ChannelBars { get; set; } = [];
}

/// <summary>
/// DTO for ChannelBar (all subtypes).
/// </summary>
public sealed class ChannelBarDto
{
    public string BarId { get; set; } = string.Empty;
    public int ChannelIndex { get; set; }
    public int MeasureNumber { get; set; }
    public bool IsMuted { get; set; }
    public bool IsSolo { get; set; }
    public List<ChannelEventDto> Events { get; set; } = [];
}

/// <summary>
/// DTO for ChannelEvent (discriminated by Type: "ZyNote", "ZyRest", or "ZyAMNote").
/// </summary>
public sealed class ChannelEventDto
{
    /// <summary>
    /// Discriminator: "ZyNote", "ZyRest", "ZyAMNote", "ZyChord", and the marker kinds.
    /// </summary>
    public string Type { get; set; } = "ZyNote";

    /// <summary>
    /// The event's ID, a 64-bit number. A file saved before 2026-11-05 holds a
    /// 36-character text here, which reads as null (the event takes a new ID).
    /// </summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(Zylafaun.Services.Serialization.EventIdJsonConverter))]
    public ulong? EventId { get; set; }
    public ulong StartTime { get; set; }

    /// <summary>
    /// Notational/composition-mode duration in chronons (metric length).
    /// Source of truth for the metric note. Renamed from legacy "Duration".
    /// The legacy "Duration" JSON property is still accepted on read via
    /// <see cref="LegacyDuration"/> for backward compatibility.
    /// </summary>
    public ulong? MetricChronons { get; set; }

    /// <summary>
    /// Actual performed duration in chronons. Null when no performance value has
    /// been supplied (in that case the performed length falls back to
    /// <see cref="MetricChronons"/>). Used for free-metric and other
    /// expressively-timed events whose played span deviates from the notated metric span.
    /// </summary>
    public ulong? PerformedChronons { get; set; }

    /// <summary>
    /// Legacy back-compat: accepts the old JSON property name "Duration" on read
    /// and routes it into <see cref="MetricChronons"/> when that field was not
    /// otherwise supplied. Not serialized on write.
    /// </summary>
    [JsonPropertyName("Duration")]
    [JsonInclude]
    public ulong? LegacyDuration
    {
        get => null; // never written
        set { if (value.HasValue && !MetricChronons.HasValue) MetricChronons = value; }
    }

    public ulong AbsoluteStartTime { get; set; }
    public int MeasureNumber { get; set; }
    public int Channel { get; set; }
    public string SourceKind { get; set; } = "Generated";

    /// <summary>The user has altered this event since its creation (ruling
    /// D141 second/third amendments) — the other half of basic provenance
    /// beside <see cref="SourceKind"/>. Null/absent for the common unaltered
    /// case and for every pre-D141 file, which read back false.</summary>
    public bool? AlteredByUser { get; set; }

    public int AccentLevel { get; set; }

    // ZyNote-specific
    public int? MidiPitch { get; set; }
    public int? Velocity { get; set; }
    public int? OffVelocity { get; set; }

    /// <summary>
    /// Signed semiological dynamic offset added to the gestural envelope velocity.
    /// Null when the interpreter never ran for this note. Persisted so the
    /// neume-shaped dynamics survive a save/load round-trip.
    /// </summary>
    public int? SemiologicalOffset { get; set; }

    /// <summary>
    /// D520 second amendment: the note's set velocity, kept while its voice's velocity range
    /// scale is away from 0. Null (left out of the file) otherwise.
    /// </summary>
    public int? SetVelocity { get; set; }

    /// <summary>
    /// The note's aftertouch shape markers (ruling D104: aftertouch is note data).
    /// Each entry is (chronon offset from the note's own onset, MIDI value 0..127).
    /// Null/absent for the common no-aftertouch case and for every pre-D104 file.
    /// </summary>
    public List<AftertouchAnchorDto>? AftertouchAnchors { get; set; }

    /// <summary>
    /// Interpolation kind per aftertouch sub-segment ("Linear"/"Curve"), length =
    /// anchors + 1. Null/absent when the note has no aftertouch.
    /// </summary>
    public List<string>? AftertouchSegmentKinds { get; set; }

    public string? Accidental { get; set; }
    public bool? IsSpellingManual { get; set; }

    /// <summary>
    /// D458 stage 1 (schema version 3): the note's, chord's or rest's notated value — note
    /// value, dots, two tuplet numbers, and for a note its letter, accidental and octave — as
    /// the 32-bit number <see cref="Zylafaun.Models.NotatedValue.Raw"/>. Null when nothing is
    /// notated, and in every file before version 3.
    /// </summary>
    public uint? Notated { get; set; }

    /// <summary>
    /// 64-bit note-function flags word (ZyNote.FunctionFlags), persisted as the
    /// raw unsigned integer so every bit round-trips whether or not it has a name
    /// yet. Omitted (null) when zero.
    /// </summary>
    public ulong? FunctionFlags { get; set; }

    /// <summary>
    /// The D124 per-note role record (ZyNote.Role), persisted as the packed
    /// 8-byte value little-endian (NoteRoleRecord.Packed) — numeric per the
    /// user's enums-not-strings direction; the meaning is regenerated at
    /// display time from the vocabulary's accessor view. Omitted (null) when
    /// untagged, which is every pre-D124 note.
    /// </summary>
    public ulong? NoteRole { get; set; }

    /// <summary>
    /// The D124 provenance pair (ZyNote.Provenance): the index into the
    /// composition's frozen embedded source, and the relation kind as its
    /// raw byte value (SourceRelationKind). Both omitted (null) when the note
    /// carries no provenance.
    /// </summary>
    public int? RoleSourceIndex { get; set; }
    public byte? RoleSourceRelation { get; set; }

    /// <summary>
    /// The C50 full annotation record (ZyNote.Annotation): the whole decision
    /// context of a generator-emitted note. Omitted (null) when the note
    /// carries none — every pre-C50 file, every hand-drawn note, and every
    /// note generated with the capture switch off.
    /// </summary>
    public NoteAnnotationDto? NoteAnnotation { get; set; }

    /// <summary>
    /// The C90 generic analysis annotation (ZyNote.AnalysisAnnotation):
    /// provenance plus ordered label-and-value text lines, written by analysis
    /// tools and displayed verbatim. Omitted (null) when the note carries none.
    /// Rewritable derived data — a later run of the writing tool replaces it.
    /// </summary>
    public AnalysisAnnotationDto? AnalysisAnnotation { get; set; }

    /// <summary>
    /// Tie flags for note continuation across bar boundaries.
    /// Serialized as a string ("None", "Left", "Right", "Both").
    /// Null means no tie (backward-compatible with existing JSON).
    /// </summary>
    public string? TieFlags { get; set; }

    /// <summary>
    /// Optional provenance join key linking this surface note back to its source
    /// chant schematic. Null for older files and non-provenance-bearing events.
    /// </summary>
    public Guid? ProvenanceSchematicId { get; set; }

    /// <summary>
    /// Optional DeepStructureNode.Id of the source word that produced this note.
    /// </summary>
    public string? ProvenanceSourceWordId { get; set; }

    /// <summary>
    /// Optional source entry index within the schematic output.
    /// </summary>
    public int? ProvenanceEntryIndex { get; set; }

    /// <summary>
    /// Optional melodic segment kind captured with the provenance.
    /// </summary>
    public string? ProvenanceSegmentKind { get; set; }

    /// <summary>
    /// Optional phrase component captured with the provenance.
    /// </summary>
    public string? ProvenancePhraseComponent { get; set; }

    /// <summary>
    /// D483: the source word's material tag (<see cref="Models.ProgenitorLink.SourceTag"/>):
    /// which cell set, stored word or profile figure the note came from. Absent on notes
    /// written before it and on walked words.
    /// </summary>
    public string? ProvenanceSourceTag { get; set; }

    /// <summary>D483 first amendment: the note's scale degree from the mode's final as
    /// generated (<see cref="Models.ProgenitorLink.Degree"/>). Absent on older notes.</summary>
    public int? ProvenanceDegree { get; set; }

    /// <summary>D483 first amendment: the mode the note's word was made in
    /// (<see cref="Models.ProgenitorLink.Mode"/>). Absent when unknown.</summary>
    public int? ProvenanceMode { get; set; }

    /// <summary>D488: the degree a recitation word recites on
    /// (<see cref="Models.ProgenitorLink.RecitedDegree"/>). Absent on other notes.</summary>
    public int? ProvenanceRecitedDegree { get; set; }

    // ------------------------------------------------------------------ marker fields
    // ChronLine markers live inline in the channel bars, exactly where notes do, so they
    // serialize through this same DTO under their own Type discriminators
    // ("ZyTimeSignature", "ZyKeySignature", "ZyTempoChange", "ZyClef", "ZyStyleChange", "ZyTuplet",
    // "ZySlur", "ZyHairpin", "ZyOttava", "ZyPedal", "ZyResponsorialSection"). Only
    // AUTHORED markers are written — derived ones (barlines, tension tags, derived
    // responsorial spans) are regenerated, never stored, per their own contracts.
    // All fields are null for non-marker events and for other marker kinds.

    /// <summary>Time-signature marker: beats per measure (the "3" of 3/4).</summary>
    public int? TimeSigBeats { get; set; }

    /// <summary>Time-signature marker: the beat unit (the "4" of 3/4).</summary>
    public int? TimeSigBeatUnit { get; set; }

    /// <summary>Key-signature marker: the tonic pitch class (0..11). Written beside the
    /// tonic's name for readers that know only the pitch class; read only when the name is
    /// absent (a file saved before D404).</summary>
    public int? KeyTonicPitchClass { get; set; }

    /// <summary>Key-signature marker: the tonic's letter, 0 = C … 6 = B (D404).</summary>
    public int? KeyTonicLetter { get; set; }

    /// <summary>Key-signature marker: the tonic's alteration, −1 flat, +1 sharp, 0 natural (D404).</summary>
    public int? KeyTonicAlteration { get; set; }

    /// <summary>Key-signature marker: the mode name ("Major", "Dorian", ...).</summary>
    public string? KeyMode { get; set; }

    /// <summary>Key-signature marker: a mode drawn as a letter as "Authentic" or "Plagal" (D408
    /// and its eighth amendment); absent for any other kind of signature, and in every file
    /// saved before D408 (such a mode then opens as authentic, D414 twelfth amendment).</summary>
    public string? KeyAmbitus { get; set; }

    /// <summary>Key-signature marker: "Sharps" when a pitch outside the key is written sharp
    /// (D475 second amendment); absent for flats, as in every file saved before it.</summary>
    public string? KeyChromaticSpelling { get; set; }

    /// <summary>Key-signature marker: the idiom of the signature it holds (D414) — "Tonality",
    /// "Chant", "Atonal" or "None". Absent in every file saved before D414, whose markers are
    /// read by their mode. An atonal marker writes no tonic and no mode.</summary>
    public string? SignatureIdiom { get; set; }

    /// <summary>Tempo-change marker: beats per minute.</summary>
    public double? TempoBpm { get; set; }

    /// <summary>Clef marker: the ClefType name ("TrebleG", "BassF", ...).</summary>
    public string? ClefType { get; set; }

    /// <summary>Style-change marker (D599 first amendment): the composition's ID of the style that
    /// begins there, as <see cref="IdiomIdRecordDto"/> names it: 0 = α, 1 = β, 2 = γ.</summary>
    public int? StyleId { get; set; }

    /// <summary>A-metric artifact: its label text. Null for a metric artifact, which carries none.</summary>
    public string? ArtifactLabel { get; set; }

    /// <summary>Span markers: the id shared by the two endpoints of one span.</summary>
    public string? SpanId { get; set; }

    /// <summary>Span markers: which end this endpoint is ("Open" / "Close").</summary>
    public string? SpanBoundary { get; set; }

    /// <summary>Tuplet span: actual count played (the "3" of 3:2).</summary>
    public int? TupletActualCount { get; set; }

    /// <summary>Tuplet span: normal count occupied (the "2" of 3:2).</summary>
    public int? TupletNormalCount { get; set; }

    /// <summary>Hairpin span: "Crescendo" / "Diminuendo".</summary>
    public string? HairpinDirection { get; set; }

    /// <summary>Ottava span: octave displacement (+1 = 8va, -1 = 8vb, ±2 = 15ma/15mb).</summary>
    public int? OttavaOctaves { get; set; }

    /// <summary>Responsorial-section span: the performing group name.</summary>
    public string? ResponsorialGroup { get; set; }

    /// <summary>Responsorial-section span: the source unit's display label.</summary>
    public string? ResponsorialSourceLabel { get; set; }

    /// <summary>
    /// ChronLine: "Derived" for a tag regenerated from its source, absent for an authored one
    /// (ruling D137). Absent is the correct reading for every file written before 2026-08-10,
    /// because only authored tags were ever written then.
    /// </summary>
    public string? MarkerOrigin { get; set; }

    /// <summary>
    /// ChronLine: the rank in the division hierarchy ("Fine" / "Measure" / "Coarse"). Absent
    /// leaves whatever the marker kind's own constructor set, which is what every pre-D137
    /// file wants.
    /// </summary>
    public string? MarkerLevel { get; set; }

    /// <summary>
    /// ChronLine: the DataTagSet as tag key → registered value identifier (ruling D137). Only
    /// keys in <see cref="Zylafaun.Services.Serialization.DataTagRegistry"/> appear here; an
    /// unregistered key is refused with one Inspector line rather than written. Absent when the
    /// marker carries no storable tag, which is the common case.
    /// </summary>
    public Dictionary<string, string>? Tags { get; set; }

    /// <summary>Root-line marker: the synchronization interval in chronons.</summary>
    public ulong? RootLineSyncChronons { get; set; }

    /// <summary>Harmonic-tension marker — and a ZyChord's carried tension reading, the
    /// same analyzer figure. Shared the way MidiPitch is shared by the two note kinds.</summary>
    public double? HarmonicTension { get; set; }

    // ZyChord-specific (ISS-160). A chord is one channel event whose notes live INSIDE
    // it, so its row carries the tones as nested standard note rows — each written and
    // read exactly the way every ZyNote row is, per his direction 2026-08-15 ("stored
    // the way every Channel Event is") — and never as sibling rows in the bar's event
    // list, which would place them into the bar on load, the very thing ZyChord exists
    // to prevent. Before this branch existed a chord fell through every type test and
    // was written under the DTO's default "ZyNote", returning as one pitchless note.

    /// <summary>ZyChord: the contained tones, one standard note row each, in the order
    /// the chord holds them.</summary>
    public List<ChannelEventDto>? ChordNotes { get; set; }

    /// <summary>ZyChord: the recorded root as a full MIDI note number (its octave is what
    /// tells root position from an inversion). Null when no root was decided.</summary>
    public int? ChordRootMidiNoteNum { get; set; }

    /// <summary>ZyChord: which inversion the chord stands in, 0 root position. Null when
    /// not decided.</summary>
    public int? ChordInversion { get; set; }

    /// <summary>ZyChord: the analyzer's root-strength reading carried on the chord.
    /// Null means not measured.</summary>
    public double? ChordRootStrength { get; set; }
}

/// <summary>
/// One aftertouch shape marker on a note (ruling D104). Offset is chronons from
/// the note's own onset; Value is MIDI 0..127.
/// </summary>
public sealed class AftertouchAnchorDto
{
    public ulong Offset { get; set; }
    public int Value { get; set; }
}

/// <summary>
/// The C50 full note-annotation record's file form. Field-for-field with
/// Models.NoteAnnotationRecord: enums as their raw byte values (append-only,
/// never renumbered), charge rule ids as their closed-set string keys (C50
/// item 5b). Written once at generation; the record never changes on save.
/// </summary>
public sealed class NoteAnnotationDto
{
    public int GeneratedPitch { get; set; }
    public long GeneratedStartChronons { get; set; }
    public long GeneratedLengthChronons { get; set; }
    public byte Binding { get; set; }
    public byte ShapeDrawn { get; set; }
    public int WrittenAgainstGiven { get; set; }
    public double TensionAtAdmission { get; set; }
    public double TensionCeiling { get; set; }
    public List<NoteChargeDto>? Charges { get; set; }

    /// <summary>C50 fifth amendment: the note's place in a cadence; absent = in none.</summary>
    public Zylafaun.Models.NoteCadenceRecord? Cadence { get; set; }
    public int Phrase { get; set; }
    public int AboveFinal { get; set; } = -1;
    public int AboveLowestVoice { get; set; } = -2;
}

/// <summary>One treatment-grammar charge of the C50 record.</summary>
public sealed class NoteChargeDto
{
    public string RuleId { get; set; } = "";
    public double Penalty { get; set; }
    /// <summary>C117: the charge priced this note's strike against another
    /// voice's held tone — that tone's suspension, not this note's device.
    /// Absent in files written before 2026-11-05 (reads false).</summary>
    public bool AgainstHeldTone { get; set; }
}

/// <summary>
/// The C90 generic analysis annotation's file form: the provenance text and the
/// ordered label-and-value lines, stored as the plain strings the display shows.
/// </summary>
public sealed class AnalysisAnnotationDto
{
    public string Provenance { get; set; } = "";
    public List<AnalysisLineDto>? Lines { get; set; }
}

/// <summary>One label-and-value line of the C90 analysis annotation.</summary>
public sealed class AnalysisLineDto
{
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
}

/// <summary>
/// DTO for DeepStructureNode / Sheaf / Projector / SchematicProcessor (recursive tree).
/// Discriminated by <see cref="IsSheaf"/>, <see cref="IsProjector"/>, <see cref="IsSchematicProcessor"/>.
/// At most one discriminator is true; when all are false the node is a plain DeepStructureNode.
/// </summary>
public sealed class DeepStructureNodeDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public ulong Offset { get; set; }
    public ulong Length { get; set; }
    public int DepthFromRoot { get; set; }
    public int DistanceToSurface { get; set; }
    public bool IsSurface { get; set; }
    public string? Role { get; set; }
    public int BranchIndex { get; set; }
    public bool IsUserAuthored { get; set; }

    /// <summary>
    /// True if this node is a Sheaf (carries abstractions).
    /// </summary>
    public bool IsSheaf { get; set; }

    /// <summary>
    /// True if this node is a Projector subclass.
    /// When true, <see cref="ProjectorKind"/> specifies the concrete type.
    /// </summary>
    public bool IsProjector { get; set; }

    /// <summary>
    /// Concrete Projector type discriminator (e.g., "ChantWordProjector").
    /// Only meaningful when <see cref="IsProjector"/> is true.
    /// </summary>
    public string? ProjectorKind { get; set; }

    /// <summary>
    /// True if this node is a <see cref="Zylafaun.Models.SchematicProcessor"/>.
    /// </summary>
    public bool IsSchematicProcessor { get; set; }

    /// <summary>
    /// Target surface channel for a SchematicProcessor node.
    /// Only meaningful when <see cref="IsSchematicProcessor"/> is true.
    /// </summary>
    public int? TargetChannel { get; set; }

    /// <summary>
    /// Rhythm approach for a SchematicProcessor node, by its stored name ("Mensuralist" for the pseudo-metric approach, D441; "Solesmes", "Semiological").
    /// Only meaningful when <see cref="IsSchematicProcessor"/> is true.
    /// </summary>
    public string? ProcessorRhythmApproach { get; set; }

    /// <summary>
    /// Resource name ID linking a SchematicProcessor to its melody asset.
    /// Only meaningful when <see cref="IsSchematicProcessor"/> is true.
    /// </summary>
    public string? ProcessorResourceNameId { get; set; }

    /// <summary>
    /// Abstraction IDs contained in this Sheaf (empty for plain DeepStructureNode).
    /// </summary>
    public List<string> AbstractionIds { get; set; } = [];

    /// <summary>
    /// Serialized <see cref="Zylafaun.Models.ChantSchematic"/> for Projector nodes
    /// that carry a schematic output.  Null when no output has been produced.
    /// </summary>
    public ChantSchematicDto? ChantSchematic { get; set; }

    /// <summary>
    /// Realization hint for ChantWordProjector nodes ("Any", "Centonize", "CorpusWordQuery", "Stochastic").
    /// Only meaningful when <see cref="IsProjector"/> is true.
    /// </summary>
    public string? ProjectorHint { get; set; }

    /// <summary>
    /// Target degree count for ChantWordProjector nodes.
    /// Only meaningful when <see cref="IsProjector"/> is true.
    /// </summary>
    public int? ProjectorTargetDegreeCount { get; set; }

    /// <summary>
    /// Recursive children.
    /// </summary>
    public List<DeepStructureNodeDto> Children { get; set; } = [];

    /// <summary>D508 fourth amendment, D597: the plan recorded on a composed piece's Cantus; null elsewhere.</summary>
    public List<Zylafaun.Models.PlanSectionRecord>? PlanSections { get; set; }

    /// <summary>D508 fourth amendment: what governed a voice's notes in a phrase; null elsewhere.</summary>
    public Zylafaun.Models.VoicePhraseRecord? PhraseRecord { get; set; }

    /// <summary>D508 tenth amendment: the mode, on a composed piece's root; null elsewhere.</summary>
    public Zylafaun.Models.PieceModeRecord? PieceMode { get; set; }

    /// <summary>D583 sixth amendment: the generator the piece was composed by, on its root; null elsewhere.</summary>
    public Zylafaun.Models.GeneratorRecord? Generator { get; set; }

    /// <summary>D508 tenth amendment: the voices' three sets of preferences, on the Cantus; null elsewhere.</summary>
    public List<Zylafaun.Models.VoicePreferencesRecord>? VoicePreferences { get; set; }

    /// <summary>D508 tenth amendment: the order the voices were composed in, on the Cantus, as branch numbers; null elsewhere.</summary>
    public List<List<int>>? VoicesInTheOrderComposed { get; set; }

    /// <summary>D597 first amendment: on the Cantus, one record for each voice made from it; null elsewhere.</summary>
    public List<Zylafaun.Models.VoiceRecord>? Voices { get; set; }

    /// <summary>D508 tenth amendment: a voice's range and its place among the voices, on the voice's own node in a piece saved before D597's first amendment; null elsewhere.</summary>
    public Zylafaun.Models.VoiceRangeAndPlaceRecord? VoiceRangeAndPlace { get; set; }
}

/// <summary>
/// DTO for <see cref="Zylafaun.Models.ChantSchematic"/>.
/// </summary>
public sealed class ChantSchematicDto
{
    public List<int> Degrees { get; set; } = [];
    public List<double>? AccentWeights { get; set; }
    public List<ushort>? NoteFlags { get; set; }
    public List<int>? SemitoneAdjustments { get; set; }
    public List<int>? RepercussionCounts { get; set; }
    public int Mode { get; set; }
    public int FinalisMidi { get; set; }
    public string Texture { get; set; } = "SemiOrnate";
    public string SegmentKind { get; set; } = "Initium";
    public string? CentoReference { get; set; }
    public ulong EstimatedChronons { get; set; }
    public Guid? SchematicId { get; set; }
    public string? SourceWordId { get; set; }
    public string? PhraseComponent { get; set; }

    /// <summary>
    /// Word origin badge (Generated / Repeat / Contrafactum / User). Null in
    /// pre-provenance files; <see cref="CompositionMapper.FromDto"/> defaults
    /// those to <see cref="WordProvenance.Generated"/>.
    /// </summary>
    public string? Provenance { get; set; }
}

// ───────────────────── Local Resource DTOs ─────────────────────

/// <summary>
/// DTO for a composition-local resource entry.
/// Discriminated by <see cref="Kind"/>: "Melody", "Foundation", etc.
/// The appropriate payload DTO is populated based on the kind.
/// </summary>
public sealed class LocalResourceDto
{
    public string Kind { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public int Version { get; set; }

    /// <summary>Populated when Kind == "Melody" and payload is a MelodyAsset.</summary>
    public MelodyAssetDto? MelodyAsset { get; set; }

    /// <summary>Populated when Kind == "Foundation" and payload is an IdiomResource.</summary>
    // On-disk JSON key pinned to the historical "Alpha3Resource" name so composition
    // files saved before the Alef/Alpha3 -> Idiom rename still load unchanged.
    [JsonPropertyName("Alpha3Resource")]
    public IdiomResourceDto? IdiomResource { get; set; }

    /// <summary>Populated when Kind == "Melody" and payload is a ToneRowResource.</summary>
    public ToneRowResourceDto? ToneRow { get; set; }
}

/// <summary>
/// DTO for <see cref="Zylafaun.Models.Resources.Melodies.MelodyAsset"/>.
/// </summary>
public sealed class MelodyAssetDto
{
    public string ResourceNameId { get; set; } = string.Empty;
    public int ChannelKey { get; set; }
    public string BarKind { get; set; } = "Metric";
    public string RhythmApproach { get; set; } = Zylafaun.Services.Generators.GregorianChant.Structure.RhythmApproachNames.StoredPseudoMetric;
    public int? Mode { get; set; }
    public int? FinalisMidi { get; set; }
    public int? DefaultTempoBpm { get; set; }
    // Time signature (bar grid) this melody was generated under; null = legacy/4-4.
    public int? TimeSignatureNumerator { get; set; }
    public int? TimeSignatureDenominator { get; set; }
    // D475: the asset's key signature, by the tonic's name (letter 0 = C … 6 = B,
    // alteration −1 flat … +1 sharp) and its mode; null/absent = no key given.
    public int? KeyTonicLetter { get; set; }
    public int? KeyTonicAlteration { get; set; }
    public string? KeyMode { get; set; }
    // D475 second amendment: "Sharps" when a pitch outside the key is written sharp; absent = flats.
    public string? KeyChromaticSpelling { get; set; }
    public ulong TotalChronons { get; set; }
    // UTC time the melody was generated/saved; null/absent for older asset files.
    public DateTime? GeneratedUtc { get; set; }
    /// <summary>Generator-type provenance (e.g. "Gregorian"); null for hand-authored/imported melodies.</summary>
    public string? GeneratorProvenance { get; set; }
    public List<ChannelBarDto> Bars { get; set; } = [];

    /// <summary>
    /// Optional generation recipe persisted alongside the rendered bars so the
    /// Diatonic Modal Monophony Studio can rehydrate all inputs on reload.
    /// </summary>
    public Zylafaun.Models.Resources.Melodies.ChantGenerationRecipe? Recipe { get; set; }

    /// <summary>The Byzantine chant studio's recipe; absent for every other melody.</summary>
    public Zylafaun.Services.Generators.ByzantineChant.ByzantineChantRecipe? ByzantineRecipe { get; set; }

    /// <summary>The tuning the melody sounds in (D580); absent = equal temperament.</summary>
    public TuningAssetDto? Tuning { get; set; }

    /// <summary>
    /// Per-asset function-lane curves (e.g. the tempo curve). Empty/absent for
    /// older asset files that predate function-lane persistence.
    /// </summary>
    public List<NamedFunctionCurveDto> FunctionCurves { get; set; } = [];

    /// <summary>
    /// Persisted velocity-lane envelope (velocities, aftertouch, segment kinds).
    /// Null/absent for older asset files or assets whose velocity lane was never shaped.
    /// </summary>
    public Zylafaun.Models.Curves.VelocityEnvelopeSnapshot? VelocityEnvelope { get; set; }

    /// <summary>
    /// D520 fifth amendment: the velocity range scale of the asset's voice; absent when it
    /// is 0 (none set), as in every file written before 2026-11-18.
    /// </summary>
    public double? VelocityRangeScale { get; set; }

    /// <summary>
    /// Absolute chronon spans of HOLE regions (deleted metric slots) so the load gap-fill
    /// renders them as artifacts, not rests. Empty/absent for no-hole and a-metric assets.
    /// </summary>
    public List<ChrononSpanDto> HoleSpans { get; set; } = [];

    /// <summary>
    /// Responsorial-section spans (solo choir vs regular choir hand-offs, ruling A22) on the
    /// melody's absolute timeline. Empty/absent for assets saved before responsorial tagging
    /// existed and for unit sequences with no alternation.
    /// </summary>
    public List<ResponsorialSectionSpanDto> ResponsorialSections { get; set; } = [];

    /// <summary>
    /// The row markers of a tone row from the 12-tone Row Studio (ruling D42 —
    /// a marker is part of the row data). Empty/absent for every asset that is
    /// not a tone row, and for rows saved with no markers.
    /// </summary>
    public List<RowMarkerDto> RowMarkers { get; set; } = [];
}

/// <summary>One row marker on a tone row's ORDER POSITIONS (ruling D36/D42).</summary>
public sealed class RowMarkerDto
{
    /// <summary>RowMarkerKind enum name — "Point" or "Span".</summary>
    public string Kind { get; set; } = "Point";

    /// <summary>First order position named, 0-based. For a point marker, the only one.</summary>
    public int FirstPosition { get; set; }

    /// <summary>Last order position named, 0-based. Equals FirstPosition for a point marker.</summary>
    public int LastPosition { get; set; }

    /// <summary>The text ID the user was required to enter at creation.</summary>
    public string TextId { get; set; } = string.Empty;
}

/// <summary>One responsorial section on an asset's absolute chronon timeline.</summary>
public sealed class ResponsorialSectionSpanDto
{
    public ulong Start { get; set; }
    public ulong Duration { get; set; }
    /// <summary>PerformingGroup enum name ("Choir", "SoloistChoir", "FirstChoir", "SecondChoir");
    /// the pre-rename names "RegularChoir"/"SoloChoir" are read as aliases.</summary>
    public string Group { get; set; } = "Choir";
    public string Label { get; set; } = string.Empty;
}

/// <summary>
/// DTO for a <see cref="Zylafaun.Models.ChrononSpan"/> (an absolute chronon span), used by
/// <see cref="MelodyAssetDto.HoleSpans"/>.
/// </summary>
public sealed class ChrononSpanDto
{
    public ulong Start { get; set; }
    public ulong Duration { get; set; }
}

/// <summary>
/// DTO pairing a function-curve name with its serialized curve, for
/// <see cref="MelodyAssetDto.FunctionCurves"/>.
/// </summary>
public sealed class NamedFunctionCurveDto
{
    public string Name { get; set; } = string.Empty;
    public Zylafaun.Models.Curves.CurveDto Curve { get; set; } = new();
}

/// <summary>
/// DTO for <see cref="Zylafaun.Models.Resources.Pitch.IdiomResource"/>.
/// </summary>
public sealed class IdiomResourceDto
{
    // Idiom weight, 0.0–1.0. Legacy files stored this as an integer 1–10; see CompositionMapper.FromDto for normalization.
    public double Weight { get; set; }
    public DateTime CreationTime { get; set; }
    // On-disk JSON key pinned to the historical "Alef" name for backward compatibility.
    [JsonPropertyName("Alef")]
    public IdiomDto Idiom { get; set; } = new();
}

/// <summary>
/// One idiom ID's record in the composition's idiom set (rulings D160/D161,
/// 2026-08-12): the ID it occupies, the user's own NAME (the identifier — required
/// and distinct within the composition), the base idiom, the style, the weight,
/// and the ID's own attributes, whole. Written per assigned ID; a free ID is
/// simply absent from the list.
/// </summary>
public sealed class IdiomIdRecordDto
{
    /// <summary>Which ID this record occupies: 0 = α, 1 = β, 2 = γ.</summary>
    public int Id { get; set; }

    /// <summary>The user's readable name for this idiom — its identifier (D161).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The style picked from the base idiom's registered style list, or from the
    /// list a style category opens beside it (D546 second amendment).</summary>
    public string StyleName { get; set; } = string.Empty;

    /// <summary>The base idiom itself.</summary>
    public IdiomDto Idiom { get; set; } = new();

    /// <summary>User-set weight, 0.0–1.0.</summary>
    public double Weight { get; set; }

    /// <summary>When the ID was first installed (weight-tie breaking).</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>This ID's attributes, whole — the same shape the composition's own attribute list uses.</summary>
    public List<ZyAttributeDto> Attributes { get; set; } = [];

    // Carried write-only fields (see IdiomIdRecord — kept until he rules on
    // dropping them; Order is not stored, being recomputed from weights on load).
    public bool OriginLocked { get; set; }
    public bool SequenceLocked { get; set; }
    public int AttributesCount { get; set; }
    public string SequenceText { get; set; } = string.Empty;
    public string OriginText { get; set; } = string.Empty;
}

/// <summary>
/// DTO for <see cref="Zylafaun.Models.ChannelResourcePool"/> (rulings D165/D168):
/// the composition's defined surface/event channels and the pool's next-id
/// counter, so a freed id is never reissued.
/// </summary>
public sealed class ChannelResourcePoolDto
{
    public int NextId { get; set; } = 1;
    public List<ChannelResourceDto> Resources { get; set; } = [];
}

/// <summary>One defined channel in the pool: a staff as a resource.</summary>
public sealed class ChannelResourceDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ClefType { get; set; } = "TrebleG";
    public int LowestPitch { get; set; }
    public int HighestPitch { get; set; } = 127;
    public int OctaveOffset { get; set; }
    public int SemitoneOffset { get; set; }
    public int MidiChannel { get; set; } = 1;
    public int MidiProgram { get; set; } = 1;
    public string DisplayColor { get; set; } = "#FF1DDDE0";

    /// <summary>D522: the color was chosen in the color window. Absent in older files: not chosen.</summary>
    public bool ColorChosen { get; set; }
}

/// <summary>
/// DTO for <see cref="Zylafaun.Models.Pitch.Idiom"/>.
/// </summary>
public sealed class IdiomDto
{
    public List<int> PitchClassSet { get; set; } = [];
    public string OriginKind { get; set; } = "Unknown";
    public string? OriginDescription { get; set; }
    public string SystemKind { get; set; } = "Tonality";
}

/// <summary>
/// DTO for <see cref="Zylafaun.Models.Resources.Melodies.ToneRowResource"/>.
/// Everything beyond <see cref="Row"/> was added 2026-08-05, when the tone row
/// became the stored object in place of the melody rendering; all of it is
/// optional so pre-existing payloads (a bare pitch-class list) still load.
/// </summary>
public sealed class ToneRowResourceDto
{
    /// <summary>The twelve pitch classes (0..11), one per order position — the row's identity.</summary>
    public List<int> Row { get; set; } = [];

    /// <summary>Octave number per order position (display placement). Null/empty = octave 4 throughout.</summary>
    public List<int>? Octaves { get; set; }

    /// <summary>The row's point and span markers. Null/empty = none.</summary>
    public List<RowMarkerDto>? Markers { get; set; }

    /// <summary>The name the row is stored under; null for older payloads.</summary>
    public string? ResourceNameId { get; set; }

    /// <summary>UTC save time; null for older payloads.</summary>
    public DateTime? GeneratedUtc { get; set; }

    /// <summary>Generator provenance settings; null for hand-built and converted rows.</summary>
    public ToneRowRecipeDto? Recipe { get; set; }
}

/// <summary>
/// DTO for <see cref="Zylafaun.Models.Resources.Melodies.ToneRowRecipe"/> —
/// the Row Studio settings a generated row began from.
/// </summary>
public sealed class ToneRowRecipeDto
{
    public int? Seed { get; set; }
    public List<int> LockedPositions { get; set; } = [];
    public int RangeSteps { get; set; }
    public string? PreferInterval { get; set; }
    public double PreferBinding { get; set; }
}

// ───────────────────── Surface Span DTOs ─────────────────────

/// <summary>
/// DTO for <see cref="Zylafaun.Models.SurfaceSpanDescriptor"/>.
/// </summary>
public sealed class SurfaceSpanDescriptorDto
{
    public string Id { get; set; } = string.Empty;
    public int ChannelIndex { get; set; }
    public ulong TimeStart { get; set; }
    public ulong TimeEnd { get; set; }
    public int Precedence { get; set; }
    public List<ResourceRefDto> ResourceRefs { get; set; } = [];
    public Dictionary<string, object?>? LocalParams { get; set; }
}

/// <summary>
/// DTO for <see cref="Zylafaun.Models.Resources.ResourceRef"/>.
/// </summary>
public sealed class ResourceRefDto
{
    public string Id { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public int? Version { get; set; }
    public bool FollowLatest { get; set; }
    public string? Label { get; set; }
}
