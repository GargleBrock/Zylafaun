using System;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.ViewModels.ChantStudio;

/// <summary>
/// A timeline node representing the entire chant suite (Level 0).
/// Serves as the root of the composition structure and holds global values.
/// </summary>
public sealed class ChantSuiteNode : ChantTimelineNode
{
    public sealed record CantusSelectionRecord(
        Guid ChantUnitNodeId,
        string ChantLabel,
        ChantLevelKind ChantKind,
        int Mode,
        string? GenreCode,
        string CantusMelodyId,
        int GenreCandidateCount,
        int CandidateCount,
        string SelectionRoute,
        DateTimeOffset SelectedAtUtc,
        int TargetNoteCount = 0,
        int PickedNoteCount = 0)
    {
        /// <summary>
        /// Morphology preset that produced this selection. Optional during the
        /// migration; null for legacy records that only carry <see cref="ChantKind"/>.
        /// </summary>
        public MorphologyPresetKind? MorphologyPreset { get; init; }
    }

    /// <summary>
    /// Default rest between chant units: quarter note.
    /// </summary>
    public static readonly ulong DefaultInterChantRestChronons =
        ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private string _title = PlaceholderTitle;
    private bool _isAutocompleteEnabled = false;
    private AssemblageKind? _assemblageKind;
    private RestLengthControls _restLengths = RestLengthControls.Default;
    private double _conjunctDominanceDial = 1.0;
    private double _repercussionDial = RepercussionParameters.Default;
    // Cell-treatment corpus defaults (his orders 2026-09-04: the corpus value is
    // always the default; knobs exist for expression): the dial IS the target
    // share of cadential cell words carrying a neighbor figure (D280 second
    // amendment), so the corpus's 54.8% is the default verbatim; Extent 4 admits
    // the corpus's rare depth-5 alternation; the lower preference is the corpus's
    // 56% lower-neighbor share; the quick-delivery share is the corpus's 39.4%
    // one-syllable (melisma) figure share.
    private double _cellElaborationDial = CorpusDefaultCellElaborationDial;
    private int _cellElaborationExtent = 4;
    private int _cellElaborationDegree = 1;
    private double _cellElaborationLowerPreference = 0.56;
    private double _cellElaborationQuickDeliveryShare = CorpusDefaultCellElaborationQuickShare;

    /// <summary>Fresh-suite default for <see cref="CellElaborationDial"/> — the
    /// corpus's measured share of cadential words carrying a neighbor figure
    /// (54.8%, 664 words). The dial names that target share directly (D280 second
    /// amendment); the engine solves the per-word firing probability from it
    /// against the authored floor of 48.3% the literal cells already provide.</summary>
    public const double CorpusDefaultCellElaborationDial = 0.548;

    /// <summary>Fresh-suite default for <see cref="CellElaborationQuickDeliveryShare"/> —
    /// the corpus's share of cadential figures lying wholly inside one syllable
    /// (39.4%), the pitch-only corpus's closest proxy for a quick-sung ornament.</summary>
    public const double CorpusDefaultCellElaborationQuickShare = 0.394;
    private ArsisThesisControls _arsisThesisDials = ArsisThesisControls.Neutral;
    private ThesisViolationProfile _thesisViolation = ThesisViolationProfile.Neutral;
    private int _framingMode = 1;
    private int _intensityBase = 64;
    private int _intensityMin = 40;
    private int _intensityMax = 100;
    private double _arsisThesisStrength = 50.0;
    private bool _arsisThesisStrengthVariabilityByPhrase;
    private double _pitchContourPercent = 50.0;
    private double _semiologicalStrength = 100.0;
    private int _maxDeltaBetweenNotes = 12;
    private readonly List<CantusSelectionRecord> _cantusSelections = [];

    // Arsis/Thesis intensity envelope, applied suite-wide. Each chant unit in
    // the suite uses these values to map its own pitch contour and phrase
    // position into per-note MIDI velocity. All three values are integer MIDI
    // 0..127.
    //   Base = velocity at the unit's median pitch / midpoint of phrase position
    //   Min  = lower clamp (reached at the unit's lowest pitch + phrase endpoints)
    //   Max  = upper clamp (reached at the unit's highest pitch + phrase peak)
    public int IntensityBase
    {
        get => _intensityBase;
        set
        {
            int v = Math.Clamp(value, 0, 127);
            if (_intensityBase != v)
            {
                _intensityBase = v;
                OnPropertyChanged(nameof(IntensityBase));
            }
        }
    }

    public int IntensityMin
    {
        get => _intensityMin;
        set
        {
            int v = Math.Clamp(value, 0, 127);
            if (_intensityMin != v)
            {
                _intensityMin = v;
                OnPropertyChanged(nameof(IntensityMin));
            }
        }
    }

    public int IntensityMax
    {
        get => _intensityMax;
        set
        {
            int v = Math.Clamp(value, 0, 127);
            if (_intensityMax != v)
            {
                _intensityMax = v;
                OnPropertyChanged(nameof(IntensityMax));
            }
        }
    }

    /// <summary>
    /// Maximum allowed pitch delta (in semitones) between consecutive notes in
    /// a generated chant unit. 0..127.
    /// </summary>
    public int MaxDeltaBetweenNotes
    {
        get => _maxDeltaBetweenNotes;
        set
        {
            int v = Math.Clamp(value, 0, 127);
            if (_maxDeltaBetweenNotes != v)
            {
                _maxDeltaBetweenNotes = v;
                OnPropertyChanged(nameof(MaxDeltaBetweenNotes));
            }
        }
    }

    /// <summary>
    /// Overall strength of the arsis/thesis dynamic swing applied to each
    /// chant unit, on [0, 100]. Semantics will be wired into the velocity
    /// recompute as the dialog is refined.
    /// </summary>
    public double ArsisThesisStrength
    {
        get => _arsisThesisStrength;
        set
        {
            double v = Math.Clamp(value, 0.0, 100.0);
            if (Math.Abs(_arsisThesisStrength - v) > 1e-6)
            {
                _arsisThesisStrength = v;
                OnPropertyChanged(nameof(ArsisThesisStrength));
            }
        }
    }

    /// <summary>
    /// When true, the arsis/thesis strength varies across phrases (instead of
    /// applying uniformly). UI-bound only for now; consumer wiring TBD.
    /// </summary>
    public bool ArsisThesisStrengthVariabilityByPhrase
    {
        get => _arsisThesisStrengthVariabilityByPhrase;
        set
        {
            if (_arsisThesisStrengthVariabilityByPhrase != value)
            {
                _arsisThesisStrengthVariabilityByPhrase = value;
                OnPropertyChanged(nameof(ArsisThesisStrengthVariabilityByPhrase));
            }
        }
    }

    /// <summary>
    /// Depth of the semiological neume articulation (the signed per-note offset
    /// produced by the semiological interpreter), on [0, 100]. 0 = no neume
    /// offset (so with <see cref="ArsisThesisStrength"/> also 0 the output is
    /// flat at <see cref="IntensityBase"/>); 100 = the interpreter's full offset.
    /// Scales <c>ZyNote.SemiologicalOffset</c> in the velocity recompute.
    /// </summary>
    public double SemiologicalStrength
    {
        get => _semiologicalStrength;
        set
        {
            double v = Math.Clamp(value, 0.0, 100.0);
            if (Math.Abs(_semiologicalStrength - v) > 1e-6)
            {
                _semiologicalStrength = v;
                OnPropertyChanged(nameof(SemiologicalStrength));
            }
        }
    }

    /// <summary>
    /// Blend weight of pitch contour vs. phrase-position arch in the velocity
    /// computation, on [0, 100]. 0 = phrase position only, 100 = pitch contour
    /// only, 50 = even blend (the previous hard-coded behavior).
    /// </summary>
    public double PitchContourPercent
    {
        get => _pitchContourPercent;
        set
        {
            double v = Math.Clamp(value, 0.0, 100.0);
            if (Math.Abs(_pitchContourPercent - v) > 1e-6)
            {
                _pitchContourPercent = v;
                OnPropertyChanged(nameof(PitchContourPercent));
            }
        }
    }

    /// <summary>
    /// Suite-default walker parameter record (D229): every tunable magnitude of the
    /// stochastic walk, at the historical literals unless edited (the Walker tab of
    /// the Mode &amp; Mode Framework pane edits it). Units may carry a sparse
    /// <see cref="ChantUnitNode.WalkerOverrides"/>, phrases one on their contour
    /// overrides; the generator resolves suite → unit → phrase and brackets each
    /// unit's generation in <c>WalkerParameters.BeginScope</c>. Never null.
    /// </summary>
    public Services.Generators.GregorianChant.Stochastic.WalkerParameters WalkerParameters
    {
        get => _walkerParameters;
        set
        {
            var next = value ?? Services.Generators.GregorianChant.Stochastic.WalkerParameters.Default;
            if (!ReferenceEquals(_walkerParameters, next) && !_walkerParameters.Equals(next))
            {
                _walkerParameters = next;
                OnPropertyChanged(nameof(WalkerParameters));
            }
            else if (!ReferenceEquals(_walkerParameters, next))
            {
                _walkerParameters = next;
            }
        }
    }
    private Services.Generators.GregorianChant.Stochastic.WalkerParameters _walkerParameters =
        Services.Generators.GregorianChant.Stochastic.WalkerParameters.Default;

    /// <summary>
    /// The suite's full setting of the word-morphology profile's knobs and hand values
    /// (D294 eighty-seventh amendment): an unset knob is "as counted". Units carry a
    /// sparse <see cref="ChantUnitNode.WordMorphologyOverride"/>, phrases one inside
    /// their contour overrides; nearest wins. Captured in the recipe. Not read by
    /// generation yet (Phase 3); no screen writes it. Never null.
    /// </summary>
    public Services.Generators.GregorianChant.Structure.Morphology.Profile.WordMorphologySettings WordMorphology
    {
        get => _wordMorphology;
        set
        {
            var next = value ?? new Services.Generators.GregorianChant.Structure.Morphology.Profile.WordMorphologySettings();
            if (!Equals(_wordMorphology, next))
            {
                _wordMorphology = next;
                OnPropertyChanged(nameof(WordMorphology));
            }
        }
    }
    private Services.Generators.GregorianChant.Structure.Morphology.Profile.WordMorphologySettings _wordMorphology = new();

    /// <summary>
    /// What makes this suite's words (D294 ninety-fifth amendment): the walker or the
    /// word-morphology profile. Captured in the recipe; a recipe that names none is the
    /// walker, so every piece saved before regenerates as it was. A suite built in code
    /// starts on the walker; the studio's own suite starts on the profile.
    /// </summary>
    public Services.Generators.GregorianChant.Structure.Morphology.Profile.ChantWordMaker WordMaker
    {
        get => _wordMaker;
        set
        {
            if (_wordMaker != value)
            {
                _wordMaker = value;
                OnPropertyChanged(nameof(WordMaker));
            }
        }
    }
    private Services.Generators.GregorianChant.Structure.Morphology.Profile.ChantWordMaker _wordMaker;

    /// <summary>
    /// D572 (his order 2026-12-11, the Experimental tab): when true, each chant unit takes a
    /// mode drawn at random when the suite's units are generated (Generate All), two units in a
    /// row never in the same mode and the last in the first's
    /// (<see cref="Services.Generators.GregorianChant.Structure.UnitModeVariation"/>). Off at
    /// start and after a Reset/Clear; captured in the recipe.
    /// </summary>
    public bool VaryModeBetweenUnits
    {
        get => _varyModeBetweenUnits;
        set
        {
            if (_varyModeBetweenUnits != value)
            {
                _varyModeBetweenUnits = value;
                OnPropertyChanged(nameof(VaryModeBetweenUnits));
            }
        }
    }
    private bool _varyModeBetweenUnits;

    /// <summary>
    /// The length the antiphon was given from the Msrs box, and which of its measures make the
    /// piece (C215); null when none was asked for. Read only while the suite is one antiphon.
    /// Captured in the recipe.
    /// </summary>
    public Services.ChantStudio.WantedMeasures? WantedMeasures { get; set; }

    /// <summary>
    /// D575 (his "1, build it" 2026-12-12, the Experimental tab): when true, a share of the
    /// antiphons of modes 1, 5 and 6 sing no B-flat of their own
    /// (<see cref="Services.Generators.GregorianChant.Modal.ModalColorOptions.SomeAntiphonsWithoutBFlat"/>).
    /// On at start and after a Reset/Clear; captured in the recipe.
    /// </summary>
    public bool SomeAntiphonsWithoutBFlat
    {
        get => _someAntiphonsWithoutBFlat;
        set
        {
            if (_someAntiphonsWithoutBFlat != value)
            {
                _someAntiphonsWithoutBFlat = value;
                OnPropertyChanged(nameof(SomeAntiphonsWithoutBFlat));
            }
        }
    }
    private bool _someAntiphonsWithoutBFlat = true;

    /// <summary>
    /// Suite-default conjunct-dominance dial for the stochastic melodic walk, on
    /// [0,1]. 1 = maximally stepwise (chant-like), 0 = unconstrained. Each chant
    /// unit inherits this unless it carries its own
    /// <see cref="ChantUnitNode.ConjunctDominanceDialOverride"/>. This is the
    /// source of truth that replaces the former process-global
    /// <c>ConjunctDominanceParameters.Dial</c>; the generator applies the resolved
    /// (override ?? suite-default) value per unit via PhraseContourScope.
    /// </summary>
    public double ConjunctDominanceDial
    {
        get => _conjunctDominanceDial;
        set
        {
            double clamped = value < 0 ? 0 : value > 1 ? 1 : value;
            if (_conjunctDominanceDial != clamped)
            {
                _conjunctDominanceDial = clamped;
                OnPropertyChanged(nameof(ConjunctDominanceDial));
            }
        }
    }

    /// <summary>
    /// Suite-default repercussion dial — the tenor fraction of a Sustained word —
    /// on [0,1]. 1 = every reciting-tone note repeats (a drone), 0 = no
    /// repercussion. Each chant unit inherits this unless it carries its own
    /// <see cref="ChantUnitNode.RepercussionDialOverride"/>. Replaces the former
    /// process-global <c>RepercussionParameters.Dial</c> as the source of truth.
    /// </summary>
    public double RepercussionDial
    {
        get => _repercussionDial;
        set
        {
            double clamped = value < 0 ? 0 : value > 1 ? 1 : value;
            if (_repercussionDial != clamped)
            {
                _repercussionDial = clamped;
                OnPropertyChanged(nameof(RepercussionDial));
            }
        }
    }

    /// <summary>
    /// Suite-default cell-elaboration dial, on [0,1]: the TARGET SHARE of cadential
    /// cell words (Mediatio / phrase-final cadences) carrying a neighbor figure
    /// (D280 second amendment). 0 = cells emit verbatim (feature inert); 1 = every
    /// cell word carries a figure. The share cannot fall below the ~0.483 floor the
    /// authored cells' own figures impose. Read ambiently by the projection engine
    /// via <see cref="Services.Generators.GregorianChant.Centonization.Syllabic.CellElaborationParameters"/>.
    /// </summary>
    public double CellElaborationDial
    {
        get => _cellElaborationDial;
        set
        {
            double clamped = value < 0 ? 0 : value > 1 ? 1 : value;
            if (_cellElaborationDial != clamped)
            {
                _cellElaborationDial = clamped;
                OnPropertyChanged(nameof(CellElaborationDial));
            }
        }
    }

    /// <summary>
    /// Extent of a cell elaboration — the maximum number of ornament notes inserted
    /// at the chosen site, [2,5]; the figure length is drawn corpus-shaped within
    /// [2, Extent]. (2 is the smallest figure that can both open on the elaborated
    /// note and end one step away from it.)
    /// </summary>
    public int CellElaborationExtent
    {
        get => _cellElaborationExtent;
        set
        {
            int clamped = Math.Clamp(value,
                Services.Generators.GregorianChant.Centonization.Syllabic.CellElaborationParameters.ExtentMin,
                Services.Generators.GregorianChant.Centonization.Syllabic.CellElaborationParameters.ExtentMax);
            if (_cellElaborationExtent != clamped)
            {
                _cellElaborationExtent = clamped;
                OnPropertyChanged(nameof(CellElaborationExtent));
            }
        }
    }

    /// <summary>
    /// Degree of a cell elaboration — how many scale steps an ornament note may
    /// stray from the authored tone it decorates, [1,3].
    /// </summary>
    public int CellElaborationDegree
    {
        get => _cellElaborationDegree;
        set
        {
            int clamped = Math.Clamp(value,
                Services.Generators.GregorianChant.Centonization.Syllabic.CellElaborationParameters.DegreeMin,
                Services.Generators.GregorianChant.Centonization.Syllabic.CellElaborationParameters.DegreeMax);
            if (_cellElaborationDegree != clamped)
            {
                _cellElaborationDegree = clamped;
                OnPropertyChanged(nameof(CellElaborationDegree));
            }
        }
    }

    /// <summary>
    /// Direction preference of a cell elaboration, [0,1]: the probability that an
    /// ornament figure terminates one step BELOW the note it decorates (the
    /// lower-neighbor character) rather than above. Default 0.56 — the corpus's
    /// lower-neighbor share among cadential-word figures. 0.5 = no preference.
    /// </summary>
    public double CellElaborationLowerPreference
    {
        get => _cellElaborationLowerPreference;
        set
        {
            double clamped = value < 0 ? 0 : value > 1 ? 1 : value;
            if (_cellElaborationLowerPreference != clamped)
            {
                _cellElaborationLowerPreference = clamped;
                OnPropertyChanged(nameof(CellElaborationLowerPreference));
            }
        }
    }

    /// <summary>
    /// Quick-delivery share of a cell elaboration, [0,1]: the probability that a
    /// fired figure's inserted tones are held at the short (eighth) value, their
    /// surplus time given to the tone the figure decorates — rather than flowing
    /// through the rhythm allocator at full syllable-paced values. Default 0.394 —
    /// the corpus's share of cadential figures lying wholly inside one syllable.
    /// 0 = every figure syllable-paced; 1 = every figure quick.
    /// </summary>
    public double CellElaborationQuickDeliveryShare
    {
        get => _cellElaborationQuickDeliveryShare;
        set
        {
            double clamped = value < 0 ? 0 : value > 1 ? 1 : value;
            if (_cellElaborationQuickDeliveryShare != clamped)
            {
                _cellElaborationQuickDeliveryShare = clamped;
                OnPropertyChanged(nameof(CellElaborationQuickDeliveryShare));
            }
        }
    }

    /// <summary>
    /// The suite-default arsis/thesis dimensional dials — the concrete floor of the
    /// root→phrase cascade (ArsisThesis_DimensionalDials.md §9). Never null; units and
    /// phrases override it through their <c>ArsisThesisDialOverrides</c> bag, resolved
    /// per phrase by <see cref="ArsisThesisControls.Cascade"/>. Stage 2: stored,
    /// serialised, and cascaded, but not yet consumed by the generator (inert until
    /// Stage 3 wires the live dimensions). Defaults to
    /// <see cref="ArsisThesisControls.Neutral"/>.
    /// </summary>
    public ArsisThesisControls ArsisThesisDials
    {
        get => _arsisThesisDials;
        set
        {
            var v = value ?? ArsisThesisControls.Neutral;
            if (!_arsisThesisDials.Equals(v))
            {
                _arsisThesisDials = v;
                OnPropertyChanged(nameof(ArsisThesisDials));
            }
        }
    }

    /// <summary>
    /// Suite-default thesis-violation profile — the statistical character of how the
    /// thesis violates the loose arsis/thesis inverse coupling across phrases
    /// (ArsisThesis_DimensionalDials.md §10). An among-phrases distribution, so it is
    /// authored at the suite and overridable at the chant unit only (NOT phrase/word).
    /// Never null; units override via <see cref="ChantUnitNode.ThesisViolationOverride"/>.
    /// Stored and cascaded; inert until the generator wires it. Defaults to
    /// <see cref="ThesisViolationProfile.Neutral"/> (no violation).
    /// </summary>
    public ThesisViolationProfile ThesisViolation
    {
        get => _thesisViolation;
        set
        {
            var v = value ?? ThesisViolationProfile.Neutral;
            if (!_thesisViolation.Equals(v))
            {
                _thesisViolation = v;
                OnPropertyChanged(nameof(ThesisViolation));
            }
        }
    }

    /// <summary>
    /// The Chant Suite Framing Mode (1–9; 9 = Aeolian): the suite's organizing mode. It is the
    /// mode of the FIRST chant unit and the default mode a unit takes when first
    /// created — units carry a null <c>Mode</c> (inherit) and receive the framing via
    /// <see cref="ChantTimelineNode.PropagateMode"/>, while a unit with an explicit
    /// <c>Mode</c> is a deliberate override. Algorithmic assignment of other units'
    /// modes is derived relative to this framing (not yet implemented).
    /// </summary>
    public int FramingMode
    {
        get => _framingMode;
        set
        {
            int v = value is >= 1 and <= 9 ? value : 1;
            if (_framingMode != v)
            {
                _framingMode = v;
                OnPropertyChanged(nameof(FramingMode));
            }
        }
    }

    /// <summary>
    /// The suite-default graded rest lengths (ISS-073) — the concrete floor of the
    /// suite→unit cascade. Four note-value durations forming the breathing hierarchy
    /// (chant-unit/verse-end &gt; phrase-final &gt; phrase-medial &gt; subordinate). Never null;
    /// chant units override it through their <c>RestLengthOverrides</c> bag, resolved per unit
    /// by <see cref="RestLengthControls.Cascade"/>. Authored via the rest-length dialog.
    /// Default is byte-identical to pre-feature behavior (<see cref="RestLengthControls.Default"/>).
    /// </summary>
    public RestLengthControls RestLengths
    {
        get => _restLengths;
        set
        {
            var v = value ?? RestLengthControls.Default;
            if (!_restLengths.Equals(v))
            {
                _restLengths = v;
                OnPropertyChanged(nameof(RestLengths));
                OnPropertyChanged(nameof(InterChantRestChronons));
            }
        }
    }

    /// <summary>
    /// Rest duration (in chronons) inserted between consecutive chant units when the suite is
    /// emitted to the surface. ISS-073: absorbed into <see cref="RestLengths"/> as its
    /// <see cref="RestLevel.ChantUnit"/> level; kept as a named alias so the existing
    /// inter-unit merge call sites and legacy recipes keep working.
    /// </summary>
    public ulong InterChantRestChronons
    {
        get => _restLengths.ChantUnit;
        set => RestLengths = _restLengths.With(RestLevel.ChantUnit, value);
    }

    /// <summary>
    /// Latest corpus-fitting cantus assignments for this chant suite.
    /// Each entry maps one chant unit to the selected source cantus and
    /// includes minimal provenance about how selection occurred.
    /// </summary>
    public IReadOnlyList<CantusSelectionRecord> CantusSelections => _cantusSelections;

    /// <summary>
    /// The title of the chant suite/composition.
    /// </summary>
    public string Title
    {
        get => _title;
        set
        {
            if (_title != value)
            {
                _title = value;
                OnPropertyChanged(nameof(Title));
                OnPropertyChanged(nameof(IsTitlePlaceholder));
                OnPropertyChanged(nameof(Label));
            }
        }
    }

    /// <summary>
    /// Whether automatic completion of phrases/segments is enabled for this suite.
    /// </summary>
    public bool IsAutocompleteEnabled
    {
        get => _isAutocompleteEnabled;
        set
        {
            if (_isAutocompleteEnabled != value)
            {
                _isAutocompleteEnabled = value;
                OnPropertyChanged(nameof(IsAutocompleteEnabled));
            }
        }
    }

    /// <summary>
    /// The liturgical assemblage template that determines the sequence of
    /// chant units (Level 1 children) when autocomplete populates the suite.
    /// When <c>null</c>, <see cref="StructuralTimelineViewModel.FinishTree"/> uses the
    /// seeded RNG to select a template, producing seed-driven variety.
    /// </summary>
    public AssemblageKind? Assemblage
    {
        get => _assemblageKind;
        set
        {
            if (_assemblageKind != value)
            {
                _assemblageKind = value;
                OnPropertyChanged(nameof(Assemblage));
            }
        }
    }

    /// <summary>
    /// The placeholder title used when the user has not yet entered a Name ID.
    /// While the title equals this value (or is empty), the suite root renders
    /// as an empty rectangle blended into the timeline background.
    /// </summary>
    public const string PlaceholderTitle = "New Chant Suite";

    /// <summary>
    /// True when the suite root has not yet been given a user-entered Name ID.
    /// </summary>
    public bool IsTitlePlaceholder =>
        string.IsNullOrWhiteSpace(_title) || _title == PlaceholderTitle;

    /// <inheritdoc />
    public override string Label =>
        IsTitlePlaceholder ? string.Empty : $"Chant Suite: {_title}";

    /// <inheritdoc />
    public override string Letter => "R"; // Root

    public ChantSuiteNode() : base(PhraseComponentKind.StableRecitation)
    {
        // Root node is always 1.0 duration for now
        Duration = 1.0;
    }

    /// <summary>
    /// Resets all user-configurable properties to their initial state.
    /// Called when the user confirms a full studio reset via the Reset/Clear button.
    /// </summary>
    public void ResetToDefaults()
    {
        Title = PlaceholderTitle;
        IsAutocompleteEnabled = false;
        Assemblage = null;
        // Rest lengths reset to the user's last-used values (persisted), falling back
        // to RestLengthControls.Default when none was saved (ISS-073), so a studio clear
        // doesn't forget the breathing hierarchy they prefer.
        ChantRestLengthDefaults.ApplyTo(this);
        ConjunctDominanceDial = 1.0;
        RepercussionDial = RepercussionParameters.Default;
        // Cell-treatment reset lands on the corpus defaults (his order 2026-09-04:
        // the corpus value is always the default).
        CellElaborationDial = CorpusDefaultCellElaborationDial;
        CellElaborationExtent = 4;
        CellElaborationDegree = 1;
        CellElaborationLowerPreference = 0.56;
        CellElaborationQuickDeliveryShare = CorpusDefaultCellElaborationQuickShare;
        // Arsis/thesis dials reset to the user's saved default breath (persisted),
        // falling back to the starting breath when none was saved (ISS-070 Stage 4;
        // D443 ninth amendment: ritardando and arsis at half). The violation
        // profile is a separate concept and stays factory-Neutral on reset.
        ChantArsisThesisDefaults.ApplyTo(this);
        ThesisViolation = ThesisViolationProfile.Neutral;
        FramingMode = 1;
        WantedMeasures = null;
        VaryModeBetweenUnits = false;   // D572: off after a Reset/Clear
        SomeAntiphonsWithoutBFlat = true;   // D575: on after a Reset/Clear
        // Dynamics reset to the user's last-used values (persisted) rather than
        // factory, so a studio clear doesn't forget the dynamics they prefer.
        ChantDynamicsDefaults.ApplyTo(this);
        ClearCantusSelections();
        RealizationAlpha = 0.0;
        RealizationBeta = 0.0;
        RealizationGamma = 0.0;
        Mode = null;
        RealizationHint = RealizationHint.Any;
        Children.Clear();
    }

    public void ClearCantusSelections()
    {
        _cantusSelections.Clear();
        OnPropertyChanged(nameof(CantusSelections));
    }

    public void RecordCantusSelection(CantusSelectionRecord selection)
    {
        _cantusSelections.Add(selection);
        OnPropertyChanged(nameof(CantusSelections));
    }

    /// <summary>
    /// Converts the suite's stored realization (α, β, γ) into a per-word
    /// <see cref="RealizationHint"/> by one random draw between the two ways a word is
    /// made (D375): α → <see cref="RealizationHint.Stochastic"/> (the walker),
    /// β → <see cref="RealizationHint.Centonize"/>.
    ///
    /// <para>Corpus fitting, the old third corner (γ), is retired (D288, D375 item 3).
    /// A stored γ is read as centonization (D375 item 4: β and γ both meant "use
    /// corpus material"); the slider never writes one.</para>
    ///
    /// <para>When the vector is unset (0,0,0), returns <see cref="RealizationHint.Any"/>.</para>
    /// </summary>
    public static RealizationHint RealizationHintFor(
        (double Alpha, double Beta, double Gamma) suite,
        ChantTimelineNode? unit, ChantTimelineNode? phrase, ChantTimelineNode? word, Random rng)
    {
        // D375 (built in every place, 2026-11-09): the most specific slider that is set wins,
        // word → phrase → unit → suite, as the Ductus pipeline already read them. An unset
        // node (0,0,0) defers to the one above it. One draw, as before.
        foreach (var node in new[] { word, phrase, unit })
        {
            if (node is null) continue;
            if (node.RealizationAlpha == 0.0 && node.RealizationBeta == 0.0 && node.RealizationGamma == 0.0)
                continue;
            return RealizationVectorToHint(node.RealizationAlpha, node.RealizationBeta, node.RealizationGamma, rng);
        }
        return RealizationVectorToHint(suite.Alpha, suite.Beta, suite.Gamma, rng);
    }

    /// <summary>One stored (α, β, γ) to a per-word hint; see the remarks above.</summary>
    public static RealizationHint RealizationVectorToHint(
        double alpha, double beta, double gamma, Random rng)
    {
        double a = Math.Max(0.0, alpha);
        double sum = a + Math.Max(0.0, beta) + Math.Max(0.0, gamma);
        if (sum < 1e-9)
            return RealizationHint.Any;

        return rng.NextDouble() * sum < a
            ? RealizationHint.Stochastic
            : RealizationHint.Centonize;
    }
}
