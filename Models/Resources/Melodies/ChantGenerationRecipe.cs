using System;
using System.Collections.Generic;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Serialization.Dtos;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Models.Resources.Melodies;

/// <summary>
/// Versioned snapshot of every input the Diatonic Modal Monophony Studio needs to deterministically
/// regenerate the same melody on reload. Attached to <see cref="MelodyAsset.Recipe"/>.
///
/// User Best Judgment: only inputs that demonstrably affect the generated notes are
/// captured. Pure UI state (drill-down level, expander state, selection highlight,
/// preview text) is intentionally omitted.
/// </summary>
public sealed class ChantGenerationRecipe
{
    /// <summary>Schema version for forward-compatible reload.</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>RNG seed threaded through generation and emission.</summary>
    public int Seed { get; set; }

    /// <summary>Rhythm approach selected on the Chant Form control.</summary>
    public RhythmApproach RhythmApproach { get; set; } = RhythmApproach.PseudoMetric;

    /// <summary>
    /// Time signature (bar grid) selected in the form's meter picker, which drives
    /// the bar width for all chant rhythms. Restored before regeneration so
    /// regenerate-from-seed reproduces the same bar grid. Null on older recipes →
    /// falls back to the current picker / 4-4.
    /// </summary>
    public int? TimeSignatureNumerator { get; set; }
    public int? TimeSignatureDenominator { get; set; }

    /// <summary>
    /// Snapshot of the Solesmes rhythm-allocator parameters (the tuning dialog's
    /// state) active when this melody was generated. Restored before regeneration
    /// so "regenerate from seed" reproduces identical rhythm even if the global
    /// Solesmes tuning has since changed — the allocator is deterministic in
    /// (flags, pitches, budget, parameters), so the parameters are a required
    /// input to the seed-reproducibility contract. Null on recipes saved before
    /// this field existed (regeneration then falls back to the current tuning).
    /// </summary>
    public SolesmesParameters? SolesmesRhythm { get; set; }

    /// <summary>
    /// Snapshot of the pseudo-metric rhythm-allocator parameters active at
    /// generation. Same reproducibility role as <see cref="SolesmesRhythm"/>.
    /// Null on older recipes. Stored under <see cref="MensuralistRhythm"/>.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public RhythmRealizationParameters? PseudoMetricRhythm
    {
        get => MensuralistRhythm;
        set => MensuralistRhythm = value;
    }

    /// <summary>
    /// The STORED name of <see cref="PseudoMetricRhythm"/> (D441): saved files keep it, so
    /// every copy of the program — built before the rename or after — reads and writes
    /// the same key. Code uses <see cref="PseudoMetricRhythm"/>.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public RhythmRealizationParameters? MensuralistRhythm { get; set; }

    /// <summary>
    /// Snapshot of the Semiological (Cardine) rhythm-allocator parameters active
    /// at generation. Same reproducibility role as <see cref="SolesmesRhythm"/>.
    /// Null on recipes saved before this field existed.
    /// </summary>
    public SemiologicalParameters? SemiologicalRhythm { get; set; }

    /// <summary>
    /// Snapshot of the repercussion (strophic) articulation parameters active at
    /// generation — the cadential strophicus default and its dynamic lift. Same
    /// reproducibility role as <see cref="PseudoMetricRhythm"/>. Null on recipes saved
    /// before this field existed → fall back to the current default.
    /// </summary>
    public Services.Generators.GregorianChant.Structure.RepercussionArticulationParameters? RepercussionArticulation { get; set; }

    /// <summary>
    /// The suite-default conjunct-dominance dial (ISS-040) — [0,1]: 0 = unconstrained
    /// (densest), 1 = maximally stepwise (chant-like). The dial parameterizes the
    /// stochastic walker's hard filters, so it is part of the seed-reproducibility
    /// contract. Captured from <c>ChantSuiteNode.ConjunctDominanceDial</c>; individual
    /// units may override it (see <see cref="ChantTimelineNodeSnapshot.ConjunctDominanceDialOverride"/>).
    /// Null on older recipes → keep the current value.
    /// </summary>
    public double? ConjunctDominanceDial { get; set; }

    /// <summary>
    /// The suite-default repercussion dial (2026-06-11) — [0,1]: 0 = no repercussion
    /// (every note moves), 1 = every reciting-tone note repeats (a drone). Part of the
    /// seed-reproducibility contract, same role as <see cref="ConjunctDominanceDial"/>.
    /// Captured from <c>ChantSuiteNode.RepercussionDial</c>; units may override it
    /// (see <see cref="ChantTimelineNodeSnapshot.RepercussionDialOverride"/>). Null on
    /// older recipes → keep the current value.
    /// </summary>
    public double? RepercussionDial { get; set; }

    /// <summary>
    /// The crotchet reference (D479): how long a crotchet lasts, in milliseconds (200 to 800).
    /// Sets the tempo written on the melody and the tempo the breath time is reckoned at, so it
    /// is part of the seed-reproducibility contract. Captured from
    /// <c>ChantTempo.CrotchetMilliseconds</c>. Null on older recipes → keep the current value.
    /// </summary>
    public double? CrotchetMilliseconds { get; set; }

    /// <summary>
    /// D489 first amendment (his words: "The generator version always carries all its data,
    /// including the participating tone"): the participating tones of every mode that declares
    /// any, mode number to degrees from the final (<c>ModeParticipatingTones</c>). Restored
    /// whole on reload: a mode not listed has none, and a recipe saved before the field has
    /// none at all. Not carried by Export Melody As Asset, which leaves the generator behind.
    /// </summary>
    public Dictionary<int, int[]>? ParticipatingTones { get; set; }

    /// <summary>
    /// D229 (2026-08-24): the suite's full walker parameter record — every tunable
    /// magnitude of the stochastic walk (leap grammar, interval weights, recitation
    /// mechanics, register decays, gravity, opening roll, retries). Part of the
    /// seed-reproducibility contract: seed + dials + this record = the output. Null
    /// on older recipes → the historical literals (WalkerParameters.Default).
    /// Captured from <c>ChantSuiteNode.WalkerParameters</c>; units may carry sparse
    /// overrides (see <see cref="ChantTimelineNodeSnapshot.WalkerOverrides"/>) and
    /// phrases carry theirs inside <see cref="ChantTimelineNodeSnapshot.ContourOverrides"/>.
    /// </summary>
    public Services.Generators.GregorianChant.Stochastic.WalkerParameters? WalkerParameters { get; set; }

    /// <summary>
    /// D294 eighty-seventh and eighty-eighth amendments: the suite's setting of the
    /// word-morphology profile's knobs and hand values. Captured from
    /// <c>ChantSuiteNode.WordMorphology</c>; units carry sparse overrides (see
    /// <see cref="ChantTimelineNodeSnapshot.WordMorphologyOverride"/>), phrases theirs
    /// inside <see cref="ChantTimelineNodeSnapshot.ContourOverrides"/>. Null on older recipes.
    /// </summary>
    public Services.Generators.GregorianChant.Structure.Morphology.Profile.WordMorphologySettings? WordMorphology { get; set; }

    /// <summary>
    /// D294 ninety-fifth amendment: what made the piece's words — the walker or the
    /// word-morphology profile. Null on recipes saved before it → the walker, which is what
    /// made them, so they regenerate as they were.
    /// </summary>
    public Services.Generators.GregorianChant.Structure.Morphology.Profile.ChantWordMaker? WordMaker { get; set; }

    /// <summary>
    /// D572: the Experimental tab's "Vary mode between chant units". True when on; null when
    /// off, and on every recipe saved before it. The modes the units were given are on the
    /// units' own snapshots.
    /// </summary>
    public bool? VaryModeBetweenUnits { get; set; }

    /// <summary>
    /// C215: the length the antiphon was given from the chant studio's Msrs box, and which of its
    /// measures make the piece. Null when none was asked for, and on every recipe saved before it.
    /// </summary>
    public Services.ChantStudio.WantedMeasures? WantedMeasures { get; set; }

    /// <summary>
    /// D575: the Experimental tab's "Some antiphons without B-flat". False when off; null when
    /// on, and on every recipe saved before it (so a melody in modes 1, 5 or 6 generated again
    /// from such a recipe may take other B's).
    /// </summary>
    public bool? SomeAntiphonsWithoutBFlat { get; set; }

    /// <summary>
    /// The suite-default cell-elaboration dial — [0,1]. Since the D280 second
    /// amendment (2026-09-04) the value names the TARGET SHARE of cadential cell
    /// words carrying a neighbor figure (0 = feature inert, 1 = every word; the
    /// authored cells impose a ~0.483 floor). Recipes stored under the earlier
    /// per-site meaning were all deleted at his order the same day. Part of the
    /// seed-reproducibility contract, same role as <see cref="RepercussionDial"/>.
    /// Captured from <c>ChantSuiteNode.CellElaborationDial</c>. Null → 0 (inert).
    /// </summary>
    public double? CellElaborationDial { get; set; }

    /// <summary>
    /// Extent of a cell elaboration — maximum ornament notes inserted at one site,
    /// [2,5]. Null on older recipes → keep the current value.
    /// </summary>
    public int? CellElaborationExtent { get; set; }

    /// <summary>
    /// Degree of a cell elaboration — maximum scale-step stray of an ornament note
    /// from the authored tone it decorates, [1,3]. Null on older recipes → keep the
    /// current value.
    /// </summary>
    public int? CellElaborationDegree { get; set; }

    /// <summary>
    /// Direction preference of a cell elaboration, [0,1]: probability the ornament
    /// figure terminates one step BELOW the decorated note (corpus cadential share
    /// 0.56; exactly 0.5 = no preference and no rng drawn — the pre-knob path).
    /// Null on older recipes → 0.5, so they reproduce their stored output.
    /// </summary>
    public double? CellElaborationLowerPreference { get; set; }

    /// <summary>
    /// Quick-delivery share of a cell elaboration (D280 second amendment), [0,1]:
    /// probability a fired figure's inserted tones are held at the short value,
    /// surplus time given to the tone they decorate. Null on older recipes → 0
    /// (every figure syllable-paced — the pre-knob durations).
    /// </summary>
    public double? CellElaborationQuickDeliveryShare { get; set; }

    /// <summary>Storage scope chosen at save time (System, Local, Both).</summary>
    public string StorageScope { get; set; } = "System";

    /// <summary>Composition NameID / asset title.</summary>
    public string CompositionNameId { get; set; } = string.Empty;

    /// <summary>Display-name of the selected mode preset (e.g. "I: Dorian - Authentic").</summary>
    public string? ModePresetName { get; set; }

    /// <summary>Structural tree snapshot rooted at the chant suite node.</summary>
    public ChantSuiteNodeSnapshot Suite { get; set; } = new();

    /// <summary>
    /// The full stochastic generator configuration (Mode profile, leap policy, scoring
    /// weights, allowed intervals, contour/cadence/ornament parameters, hard constraints,
    /// probability sliders, ceiling policy, phrase style, incipit constraints).
    /// </summary>
    public StochasticChantConfig? Stochastic { get; set; }
}

/// <summary>
/// Snapshot of a structural timeline node. Captures every generation-affecting field
/// declared on <c>ChantTimelineNode</c> and its concrete subclasses, plus the kind tag
/// needed to recreate the correct concrete type on reload.
/// </summary>
public class ChantTimelineNodeSnapshot
{
    /// <summary>"Suite", "Unit", "Phrase", "Word", or "Generic".</summary>
    public string Kind { get; set; } = "Generic";

    /// <summary>
    /// Stable node identity used by piano-roll provenance to resolve back to
    /// the corresponding source word after the recipe is rehydrated.
    /// </summary>
    public Guid? NodeId { get; set; }

    /// <summary>
    /// Seed stored on this node when it was last regenerated as an explicit target
    /// (ISS-033 seed tree). Null → the node derives its seed from its parent at
    /// generation time. Absent in legacy recipes; on load the suite root falls back
    /// to the recipe's single <see cref="ChantGenerationRecipe.Seed"/>.
    /// </summary>
    public int? NodeSeed { get; set; }

    /// <summary>
    /// Lock against parental reprogramming (ISS-033). When true this node + subtree
    /// are immune to ancestor-initiated regeneration. Absent in legacy recipes → false.
    /// </summary>
    public bool IsLocked { get; set; }

    /// <summary>
    /// Marks a deliberate HOLE (user-emptied sub-unit slot that sounds as a rest until
    /// refilled). Absent in legacy recipes → false. Persisting it lets an incomplete
    /// tree round-trip with its holes intact across a save/reload.
    /// </summary>
    public bool IsHole { get; set; }

    public double Duration { get; set; } = 1.0;
    public PhraseComponentKind PhraseComponent { get; set; }

    /// <summary>
    /// Explicit texture override, or null to inherit from an ancestor (mirrors
    /// <see cref="Mode"/>). Older recipes serialized a concrete value; that still
    /// round-trips as an explicit override.
    /// </summary>
    public TextureState? TextureState { get; set; }
    public RealizationHint RealizationHint { get; set; } = RealizationHint.Any;
    public int? Mode { get; set; }
    public string? CentoReference { get; set; }
    public bool HasMoraVoci { get; set; }
    public double RealizationAlpha { get; set; }
    public double RealizationBeta { get; set; }
    public double RealizationGamma { get; set; }

    // Unit-specific
    public ChantLevelKind? ChantLevelKind { get; set; }
    /// <summary>
    /// Morphology preset for the unit (new source of truth). Persisted alongside
    /// the legacy <see cref="ChantLevelKind"/> for backward-compatible reload; when
    /// both are present, the morphology preset wins.
    /// </summary>
    public MorphologyPresetKind? MorphologyPreset { get; set; }

    /// <summary>
    /// Full morphology profile for the unit — all ten dimension values plus identity —
    /// so a hand-tuned (Custom / Free-preset) unit round-trips exactly. Authoritative
    /// on load when present; otherwise falls back to <see cref="MorphologyPreset"/>
    /// and then the legacy <see cref="ChantLevelKind"/>. Null on recipes saved before
    /// per-dimension editing existed. Capturing the full dimension set (not just the preset kind)
    /// also freezes the unit's morphology against later preset-definition changes,
    /// matching the seed-reproducibility contract of the rhythm-parameter snapshots.
    /// </summary>
    public MorphologyProfileDto? MorphologyProfile { get; set; }
    public bool IsReprise { get; set; }
    public int RepriseSourceIndex { get; set; } = -1;
    /// <summary>The unit's performing-group override (solo vs regular choir) when tradition
    /// assigns one its kind cannot express (A22). Null (the pre-existing default) = derive
    /// from the kind — absent on recipes saved before responsorial tagging existed.</summary>
    public PerformingGroup? PerformingGroupOverride { get; set; }
    /// <summary>When this unit is a repeat: false = literal repeat, true = contrafactum
    /// (same pitches, rhythm/accent re-realized). See ChantUnitNode.ContrafactumRepeat.</summary>
    public bool ContrafactumRepeat { get; set; }
    public string? DifferentiaId { get; set; }

    /// <summary>
    /// Unit-specific: per-unit override of the conjunct-dominance dial ([0,1]); null
    /// means the unit inherits the suite default (the recipe's top-level
    /// <see cref="ChantGenerationRecipe.ConjunctDominanceDial"/>). Captured so a seeded
    /// result reproduces the unit's overridden walk on reload.
    /// </summary>
    public double? ConjunctDominanceDialOverride { get; set; }

    /// <summary>
    /// Unit-specific: per-unit override of the repercussion dial ([0,1]); null means
    /// the unit inherits the suite default. Same reproducibility role as
    /// <see cref="ConjunctDominanceDialOverride"/>.
    /// </summary>
    public double? RepercussionDialOverride { get; set; }

    /// <summary>
    /// Unit-specific (D229): sparse per-unit override of the suite's walker parameter
    /// record; null = the unit inherits the record whole. Same reproducibility role
    /// as the dial overrides above.
    /// </summary>
    public Services.Generators.GregorianChant.Stochastic.WalkerParameterOverrides? WalkerOverrides { get; set; }

    /// <summary>
    /// Unit-specific (D294 eighty-seventh amendment): sparse per-unit override of the
    /// word-morphology profile's knobs; null = the unit inherits the suite's setting.
    /// </summary>
    public Services.Generators.GregorianChant.Structure.Morphology.Profile.WordMorphologySettings? WordMorphologyOverride { get; set; }

    /// <summary>
    /// Unit-specific: tenor PITCH ornamentation density [0,1] (0 = plain reciting
    /// tone, 1 = densely decorated). Defaults to 0 so recipes saved before this
    /// field existed reload with the tenor plain.
    /// </summary>
    public double TenorPitchOrnament { get; set; } = 0.0;

    /// <summary>
    /// Unit-specific: tenor RHYTHM ornamentation [0,1] (0 = flat/even core, 1 = the
    /// regime's full differentiation). Defaults to 1.0 (full) so older recipes
    /// reload with unchanged rhythm.
    /// </summary>
    public double TenorRhythmOrnament { get; set; } = 1.0;

    /// <summary>
    /// Unit-specific: general ornamentation density [0,1], the continuous front-end
    /// for the unit's <see cref="TextureState"/>. Defaults to 0.5 (neumatic /
    /// SemiOrnate) so older recipes reload at the prior texture default.
    /// </summary>
    public double GeneralOrnament { get; set; } = 0.5;

    // Phrase-specific
    public PhraseTypeKind? PhraseTypeKind { get; set; }

    /// <summary>
    /// Phrase-specific: per-phrase pitch-contour/shape override (stepwise dominance,
    /// recitation, obligation bias). Null on non-phrase nodes and on phrases that
    /// inherit the global contour settings. Captured so a seeded result reproduces
    /// the same overridden contour on reload.
    /// </summary>
    public PhraseContourOverrides? ContourOverrides { get; set; }

    /// <summary>
    /// Unit- or phrase-specific: per-node override of the arsis/thesis dimensional
    /// dials (ArsisThesis_DimensionalDials.md §9). Null means the node inherits (the
    /// suite default, or an ancestor unit). A sparse bag overrides only the dimensions
    /// it names. Captured so a seeded result reproduces the resolved dials on reload;
    /// null on non-unit/phrase nodes and on inheriting nodes.
    /// </summary>
    public ArsisThesisOverrides? ArsisThesisDialOverrides { get; set; }

    /// <summary>
    /// Unit-specific: per-unit override of the graded rest lengths (ISS-073); null means the
    /// unit inherits the suite default (<see cref="ChantSuiteNodeSnapshot.RestLengths"/>). A
    /// sparse bag overrides only the levels it names. Captured so a seeded result reproduces
    /// the unit's breathing on reload; null on inheriting nodes.
    /// </summary>
    public RestLengthOverrides? RestLengthOverrides { get; set; }

    /// <summary>
    /// Unit-specific: per-unit override of the suite-default thesis-violation profile
    /// (ArsisThesis_DimensionalDials.md §10); null means the unit inherits the suite
    /// default. An among-phrases statistic — only units carry it (never phrase/word).
    /// Captured so a seeded result reproduces the unit's violation character on reload.
    /// </summary>
    public ThesisViolationProfile? ThesisViolationOverride { get; set; }

    // Word-specific
    public MelodicSegmentKind? MelodicSegment { get; set; }

    /// <summary>
    /// Word-specific: the cached <see cref="Models.ChantSchematic"/> generated by the
    /// stochastic chant projector for this word, persisted so the annotated pitch list
    /// is restored when the recipe is reloaded into the Diatonic Modal Monophony Studio. Null on
    /// non-word nodes and on words whose schematic has not yet been generated.
    /// </summary>
    public ChantSchematicDto? LastSchematic { get; set; }

    public List<ChantTimelineNodeSnapshot> Children { get; set; } = new();
}

/// <summary>
/// Snapshot of the chant suite root, including suite-wide settings and ordered children.
/// </summary>
public sealed class ChantSuiteNodeSnapshot : ChantTimelineNodeSnapshot
{
    public ChantSuiteNodeSnapshot()
    {
        Kind = "Suite";
    }

    public string Title { get; set; } = string.Empty;
    public bool IsAutocompleteEnabled { get; set; }
    public AssemblageKind? Assemblage { get; set; }

    /// <summary>
    /// The Chant Suite Framing Mode (1–9) — the first unit's mode and the default for
    /// newly-created units. Defaults to 1 on legacy recipes saved before it existed.
    /// </summary>
    public int FramingMode { get; set; } = 1;

    /// <summary>
    /// Suite-default arsis/thesis dimensional dials — the concrete floor of the cascade
    /// (ArsisThesis_DimensionalDials.md §9). Captured from
    /// <c>ChantSuiteNode.ArsisThesisDials</c>. Null on recipes saved before the dials
    /// existed → keep the node's current default (Neutral) rather than zeroing it.
    /// Part of the seed-reproducibility contract once Stage 3 wires it to generation.
    /// </summary>
    public ArsisThesisControls? ArsisThesisDials { get; set; }

    /// <summary>
    /// Suite-default graded rest lengths (ISS-073) — the concrete floor of the suite→unit
    /// cascade (the breathing hierarchy). Captured from <c>ChantSuiteNode.RestLengths</c>.
    /// Null on recipes saved before it existed → keep the node's current default
    /// (<c>RestLengthControls.Default</c>, byte-identical to pre-feature behavior).
    /// </summary>
    public RestLengthControls? RestLengths { get; set; }

    /// <summary>
    /// Suite-default thesis-violation profile (ArsisThesis_DimensionalDials.md §10) —
    /// the among-phrases statistical character of thesis-violation. Captured from
    /// <c>ChantSuiteNode.ThesisViolation</c>. Null on recipes saved before it existed →
    /// keep the node's current default (Neutral = no violation).
    /// </summary>
    public ThesisViolationProfile? ThesisViolation { get; set; }
}

/// <summary>
/// Serializable copy of a <see cref="MelodicMorphologyProfile"/> — all ten dimension
/// values plus the identity fields — so a hand-tuned unit profile survives save/load.
/// Uses plain settable properties because the profile record itself uses
/// required/init members and an <c>ImmutableArray</c>, which the snapshot layer
/// avoids serializing directly.
/// </summary>
public sealed class MorphologyProfileDto
{
    public MorphologyPresetKind Preset { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ModeBehavior Mode { get; set; }
    public MelodicDensity Density { get; set; }
    public AmbitusClass Ambitus { get; set; }
    public ContourClass Contour { get; set; }
    public RecitationDependence Recitation { get; set; }
    public CadentialGoal Cadence { get; set; }
    public OrnamentLoad Ornament { get; set; }
    public FormulaDependence Formula { get; set; }
    public BoundaryScale Boundary { get; set; }
    public RepetitionBehavior Repetition { get; set; }
    public List<PhraseTypeKind> DefaultPhraseSequence { get; set; } = new();
    public CorpusGenreTag CorpusGenre { get; set; }
}
