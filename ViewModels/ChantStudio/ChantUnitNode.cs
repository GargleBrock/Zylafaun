using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.ViewModels.ChantStudio;

/// <summary>
/// A timeline node representing a chant unit (Level 1 in the chant ontology).
/// Chant units are the top-level structural elements in the Chant Suite.
/// </summary>
/// <remarks>
/// The unit's identity is a <see cref="MelodicMorphologyProfile"/> — a description
/// of melodic shape (mode behavior, density, ambitus, contour, cadence goal,
/// recitation dependence, ornament load, formula dependence, boundary scale,
/// repetition behavior). The profile carries an internal corpus-search tag used
/// only by the corpus-fitting subsystem; it is not surfaced in the UI.
/// </remarks>
public sealed class ChantUnitNode : ChantTimelineNode
{
    private MelodicMorphologyProfile _morphologyProfile;
    private bool _isReprise;
    private int _repriseSourceIndex = -1;
    private bool _contrafactumRepeat;
    private string? _differentiaId;
    private Zylafaun.Models.PerformingGroup? _performingGroupOverride;

    // Per-field dynamics overrides. null = inherit the suite's value; non-null
    // = user explicitly set this field at the unit level. See ISS-007/008 for
    // the recompute pipeline that should consume these.
    private int? _intensityBaseOverride;
    private int? _intensityMinOverride;
    private int? _intensityMaxOverride;
    private int? _maxDeltaBetweenNotesOverride;
    private double? _arsisThesisStrengthOverride;
    private double? _semiologicalStrengthOverride;
    private double? _pitchContourPercentOverride;
    private bool? _arsisThesisStrengthVariabilityByPhraseOverride;

    // Per-unit overrides of the suite's stochastic-walk dials. null = inherit the
    // suite default (ChantSuiteNode.ConjunctDominanceDial / RepercussionDial);
    // non-null = this unit overrides that dial for its own generation.
    private double? _conjunctDominanceDialOverride;
    private double? _repercussionDialOverride;
    private ArsisThesisOverrides? _arsisThesisDialOverrides;
    private ThesisViolationProfile? _thesisViolationOverride;
    private RestLengthOverrides? _restLengthOverrides;

    // Per-unit ornamentation sliders. Pure unit-level values (NOT suite-inherited):
    // each affects only this unit's own generation. Defaults are behavior-preserving:
    // tenor decoration off (opt-in), tenor rhythm at full regime differentiation,
    // general ornamentation at the neumatic midpoint (→ SemiOrnate).
    private double _tenorPitchOrnament;          // 0 = plain tenor, 1 = densely decorated
    private double _tenorRhythmOrnament = 1.0;   // 0 = flat/even core, 1 = full regime differentiation
    private double _generalOrnament = 0.5;       // 0 = syllabic, 0.5 = neumatic, 1 = melismatic

    /// <summary>
    /// The melodic-morphology profile this unit was built from. Source of truth
    /// for the unit's identity.
    /// </summary>
    public MelodicMorphologyProfile MorphologyProfile
    {
        get => _morphologyProfile;
        set
        {
            if (!ReferenceEquals(_morphologyProfile, value) && !_morphologyProfile.Equals(value))
            {
                _morphologyProfile = value;
                OnPropertyChanged(nameof(MorphologyProfile));
                OnPropertyChanged(nameof(ChantLevelKind));
                OnPropertyChanged(nameof(Label));
                OnPropertyChanged(nameof(Letter));
                OnPropertyChanged(nameof(IsChantUnit));
            }
        }
    }

    /// <summary>
    /// Legacy chant-level kind accessor. Derived from the morphology profile's
    /// internal corpus-search tag for transitional callers; setting it swaps in
    /// the matching morphology preset.
    /// </summary>
    /// <remarks>
    /// Kept only to keep existing call sites compiling during the phased
    /// migration. Will be removed when the migration completes.
    /// </remarks>
    public ChantLevelKind ChantLevelKind
    {
        get => _morphologyProfile.ToLegacyKind();
        set
        {
            if (ChantLevelKind != value)
            {
                MorphologyProfile = value.ToProfile();
            }
        }
    }

    /// <summary>
    /// True if this unit reprises an earlier unit's melodic material
    /// (e.g., the closing antiphon in an Antiphon–Psalm–Antiphon sequence).
    /// When true, <see cref="RepriseSourceIndex"/> identifies the source slot.
    /// </summary>
    public bool IsReprise
    {
        get => _isReprise;
        set
        {
            if (_isReprise != value)
            {
                _isReprise = value;
                OnPropertyChanged(nameof(IsReprise));
            }
        }
    }

    /// <summary>
    /// Zero-based index of the sibling chant unit whose material this node reprises.
    /// -1 when <see cref="IsReprise"/> is false.
    /// </summary>
    public int RepriseSourceIndex
    {
        get => _repriseSourceIndex;
        set
        {
            if (_repriseSourceIndex != value)
            {
                _repriseSourceIndex = value;
                OnPropertyChanged(nameof(RepriseSourceIndex));
            }
        }
    }

    /// <summary>
    /// When this unit is a repeat (<see cref="IsReprise"/> is true), controls how
    /// the source material is reused: false = a literal repeat (same pitches and
    /// rhythm, copied verbatim); true = a contrafactum (same pitches, but the
    /// rhythm/accent is re-realized). Ignored when this unit is not a reprise.
    /// Replaces the old suite-level contrafactum slider — contrafactum is now a
    /// per-repetition on/off choice.
    /// </summary>
    public bool ContrafactumRepeat
    {
        get => _contrafactumRepeat;
        set
        {
            if (_contrafactumRepeat != value)
            {
                _contrafactumRepeat = value;
                OnPropertyChanged(nameof(ContrafactumRepeat));
            }
        }
    }

    /// <summary>
    /// The performing group this unit is sung by, when tradition assigns one that its
    /// <see cref="ChantLevelKind"/> cannot express — e.g. the Verse of a responsory is
    /// Responsory-kind but sung by the solo choir. Null = derive the group from the kind
    /// (the A22 table). Filled from the assemblage template's slot; read first by the
    /// responsorial-section tag derivation.
    /// </summary>
    public Zylafaun.Models.PerformingGroup? PerformingGroupOverride
    {
        get => _performingGroupOverride;
        set
        {
            if (_performingGroupOverride != value)
            {
                _performingGroupOverride = value;
                OnPropertyChanged(nameof(PerformingGroupOverride));
            }
        }
    }

    /// <summary>
    /// ID of the selected differentia for psalm-tone-to-antiphon conjunction.
    /// Null when no differentia has been selected (e.g., non-antiphonal assemblages).
    /// Set by the generator after selecting the best differentia for smooth conjunction.
    /// </summary>
    public string? DifferentiaId
    {
        get => _differentiaId;
        set
        {
            if (_differentiaId != value)
            {
                _differentiaId = value;
                OnPropertyChanged(nameof(DifferentiaId));
            }
        }
    }

    // ── Dynamics overrides ────────────────────────────────────────────────
    // Each field falls back to the owning ChantSuiteNode's value when null.
    // Set non-null only when the user has explicitly changed the field in
    // this unit's Dynamics dialog.

    public int? IntensityBaseOverride
    {
        get => _intensityBaseOverride;
        set
        {
            if (_intensityBaseOverride != value)
            {
                _intensityBaseOverride = value;
                OnPropertyChanged(nameof(IntensityBaseOverride));
            }
        }
    }

    public int? IntensityMinOverride
    {
        get => _intensityMinOverride;
        set
        {
            if (_intensityMinOverride != value)
            {
                _intensityMinOverride = value;
                OnPropertyChanged(nameof(IntensityMinOverride));
            }
        }
    }

    public int? IntensityMaxOverride
    {
        get => _intensityMaxOverride;
        set
        {
            if (_intensityMaxOverride != value)
            {
                _intensityMaxOverride = value;
                OnPropertyChanged(nameof(IntensityMaxOverride));
            }
        }
    }

    public int? MaxDeltaBetweenNotesOverride
    {
        get => _maxDeltaBetweenNotesOverride;
        set
        {
            if (_maxDeltaBetweenNotesOverride != value)
            {
                _maxDeltaBetweenNotesOverride = value;
                OnPropertyChanged(nameof(MaxDeltaBetweenNotesOverride));
            }
        }
    }

    public double? ArsisThesisStrengthOverride
    {
        get => _arsisThesisStrengthOverride;
        set
        {
            if (_arsisThesisStrengthOverride != value)
            {
                _arsisThesisStrengthOverride = value;
                OnPropertyChanged(nameof(ArsisThesisStrengthOverride));
            }
        }
    }

    public double? SemiologicalStrengthOverride
    {
        get => _semiologicalStrengthOverride;
        set
        {
            if (_semiologicalStrengthOverride != value)
            {
                _semiologicalStrengthOverride = value;
                OnPropertyChanged(nameof(SemiologicalStrengthOverride));
            }
        }
    }

    public double? PitchContourPercentOverride
    {
        get => _pitchContourPercentOverride;
        set
        {
            if (_pitchContourPercentOverride != value)
            {
                _pitchContourPercentOverride = value;
                OnPropertyChanged(nameof(PitchContourPercentOverride));
            }
        }
    }

    public bool? ArsisThesisStrengthVariabilityByPhraseOverride
    {
        get => _arsisThesisStrengthVariabilityByPhraseOverride;
        set
        {
            if (_arsisThesisStrengthVariabilityByPhraseOverride != value)
            {
                _arsisThesisStrengthVariabilityByPhraseOverride = value;
                OnPropertyChanged(nameof(ArsisThesisStrengthVariabilityByPhraseOverride));
            }
        }
    }

    // ── Stochastic-walk dial overrides ────────────────────────────────────
    // null = inherit the suite default; non-null = this unit overrides the dial.
    // The generator resolves (override ?? suite-default) per unit and applies it
    // via PhraseContourScope around the unit's generation.

    /// <summary>
    /// Sparse per-unit override of the suite's walker parameter record (D229):
    /// null or empty = inherit <see cref="ChantSuiteNode.WalkerParameters"/> whole;
    /// non-null fields replace just those knobs for this unit's subtree. No UI
    /// writes this yet — the chain is carried from the start per his ruling.
    /// </summary>
    public Services.Generators.GregorianChant.Stochastic.WalkerParameterOverrides? WalkerOverrides
    {
        get => _walkerOverrides;
        set
        {
            if (!Equals(_walkerOverrides, value))
            {
                _walkerOverrides = value;
                OnPropertyChanged(nameof(WalkerOverrides));
            }
        }
    }
    private Services.Generators.GregorianChant.Stochastic.WalkerParameterOverrides? _walkerOverrides;

    /// <summary>
    /// Sparse per-unit override of the word-morphology profile's knobs (D294
    /// eighty-seventh amendment): null or empty = inherit the suite's setting; a phrase's
    /// own override wins over this one. Not read by generation yet (Phase 3); no screen
    /// writes it.
    /// </summary>
    public Services.Generators.GregorianChant.Structure.Morphology.Profile.WordMorphologySettings? WordMorphologyOverride
    {
        get => _wordMorphologyOverride;
        set
        {
            if (!Equals(_wordMorphologyOverride, value))
            {
                _wordMorphologyOverride = value;
                OnPropertyChanged(nameof(WordMorphologyOverride));
            }
        }
    }
    private Services.Generators.GregorianChant.Structure.Morphology.Profile.WordMorphologySettings? _wordMorphologyOverride;

    /// <summary>
    /// Per-unit override of the conjunct-dominance dial ([0,1]); null inherits
    /// <see cref="ChantSuiteNode.ConjunctDominanceDial"/>.
    /// </summary>
    public double? ConjunctDominanceDialOverride
    {
        get => _conjunctDominanceDialOverride;
        set
        {
            double? clamped = value is double v ? (v < 0 ? 0 : v > 1 ? 1 : v) : null;
            if (_conjunctDominanceDialOverride != clamped)
            {
                _conjunctDominanceDialOverride = clamped;
                OnPropertyChanged(nameof(ConjunctDominanceDialOverride));
            }
        }
    }

    /// <summary>
    /// Per-unit override of the repercussion dial ([0,1]); null inherits
    /// <see cref="ChantSuiteNode.RepercussionDial"/>.
    /// </summary>
    public double? RepercussionDialOverride
    {
        get => _repercussionDialOverride;
        set
        {
            double? clamped = value is double v ? (v < 0 ? 0 : v > 1 ? 1 : v) : null;
            if (_repercussionDialOverride != clamped)
            {
                _repercussionDialOverride = clamped;
                OnPropertyChanged(nameof(RepercussionDialOverride));
            }
        }
    }

    /// <summary>
    /// Per-unit override of the arsis/thesis dimensional dials; null = inherit the
    /// suite default (<see cref="ChantSuiteNode.ArsisThesisDials"/>). A non-null sparse
    /// bag overrides only the dimensions it names (ArsisThesis_DimensionalDials.md §9),
    /// resolved per phrase by <see cref="ArsisThesisControls.Cascade"/>. Stage 2:
    /// stored, serialised, and cascaded; consumed from Stage 3.
    /// </summary>
    public ArsisThesisOverrides? ArsisThesisDialOverrides
    {
        get => _arsisThesisDialOverrides;
        set
        {
            if (!Equals(_arsisThesisDialOverrides, value))
            {
                _arsisThesisDialOverrides = value;
                OnPropertyChanged(nameof(ArsisThesisDialOverrides));
            }
        }
    }

    /// <summary>
    /// Per-unit override of the graded rest lengths (ISS-073); null = inherit the suite
    /// default (<see cref="ChantSuiteNode.RestLengths"/>). A non-null sparse bag overrides
    /// only the levels it names, resolved per unit by <see cref="RestLengthControls.Cascade"/>.
    /// Lets a single verse (chant unit) breathe more or less broadly than its siblings.
    /// </summary>
    public RestLengthOverrides? RestLengthOverrides
    {
        get => _restLengthOverrides;
        set
        {
            if (!Equals(_restLengthOverrides, value))
            {
                _restLengthOverrides = value;
                OnPropertyChanged(nameof(RestLengthOverrides));
            }
        }
    }

    /// <summary>
    /// Per-unit override of the suite's thesis-violation profile; null = inherit
    /// (<see cref="ChantSuiteNode.ThesisViolation"/>). This control floors at the unit —
    /// phrases and words do not override it (it is an among-phrases statistic). Stored
    /// and cascaded; consumed downstream.
    /// </summary>
    public ThesisViolationProfile? ThesisViolationOverride
    {
        get => _thesisViolationOverride;
        set
        {
            if (!Equals(_thesisViolationOverride, value))
            {
                _thesisViolationOverride = value;
                OnPropertyChanged(nameof(ThesisViolationOverride));
            }
        }
    }

    // ── Per-unit ornamentation sliders ────────────────────────────────────
    // Pure unit-level values (no suite inheritance): each affects only this unit's
    // own generation. The two tenor sliders realize the tenor-pitch-ornamentation
    // and tenor-rhythm contracts; the General slider is the continuous front-end for
    // this unit's TextureState (the discrete enum stays the internal carrier).

    /// <summary>
    /// Tenor PITCH ornamentation density [0,1] for this unit: 0 = plain reciting
    /// tone (no neighbour figures), 1 = densely decorated. Drives the tenor
    /// decoration grammar (neighbour figures around the reciting tone). Default 0
    /// (opt-in), so the tenor stays plain until the user dials it up.
    /// </summary>
    public double TenorPitchOrnament
    {
        get => _tenorPitchOrnament;
        set
        {
            double clamped = value < 0 ? 0 : value > 1 ? 1 : value;
            if (_tenorPitchOrnament != clamped)
            {
                _tenorPitchOrnament = clamped;
                OnPropertyChanged(nameof(TenorPitchOrnament));
            }
        }
    }

    /// <summary>
    /// Tenor RHYTHM ornamentation [0,1] for this unit: 0 = flat/even recitation
    /// core, 1 = the active rhythm regime's full differentiation of the core. Scales
    /// only duration, never pitch (the rhythm contract's duration-ownership rule).
    /// Default 1.0 — behavior-preserving (the regime applies its full articulation).
    /// </summary>
    public double TenorRhythmOrnament
    {
        get => _tenorRhythmOrnament;
        set
        {
            double clamped = value < 0 ? 0 : value > 1 ? 1 : value;
            if (_tenorRhythmOrnament != clamped)
            {
                _tenorRhythmOrnament = clamped;
                OnPropertyChanged(nameof(TenorRhythmOrnament));
            }
        }
    }

    /// <summary>
    /// General ornamentation density [0,1] for this unit — the continuous front-end
    /// for the unit's <see cref="ChantTimelineNode.TextureState"/> (syllabic →
    /// neumatic → melismatic). The discrete <see cref="TextureState"/> remains the
    /// internal carrier consumed by the allocators/profiles; this value maps onto it.
    /// Default 0.5 (neumatic / SemiOrnate), preserving the prior texture default.
    /// </summary>
    public double GeneralOrnament
    {
        get => _generalOrnament;
        set
        {
            double clamped = value < 0 ? 0 : value > 1 ? 1 : value;
            if (_generalOrnament != clamped)
            {
                _generalOrnament = clamped;
                OnPropertyChanged(nameof(GeneralOrnament));
            }
        }
    }

    /// <inheritdoc />
    public override bool IsChantUnit => true;

    /// <inheritdoc />
    public override string Label
    {
        get
        {
            // User-facing label = the morphology profile's descriptive name.
            // No liturgical strings reach the UI from this property.
            var baseName = _morphologyProfile.DisplayName;
            if (_isReprise)
                return $"{baseName} Repeat";

            // When multiple non-reprise siblings share the same morphology
            // preset, append a 1-based ordinal so they are distinguishable.
            if (List is { Count: > 1 })
            {
                int sameKindCount = 0;
                int ordinal = 0;
                var current = List.Head;
                while (current != null)
                {
                    if (current is ChantUnitNode sibling
                        && !sibling.IsReprise
                        && sibling._morphologyProfile.Preset == _morphologyProfile.Preset)
                    {
                        sameKindCount++;
                        if (ReferenceEquals(current, this))
                            ordinal = sameKindCount;
                    }
                    current = current.Next;
                }

                if (sameKindCount > 1)
                    return $"{baseName} {ordinal}";
            }

            return baseName;
        }
    }

    /// <inheritdoc />
    // Musical abbreviation of the unit's morphology category — never a
    // liturgical-genre letter. (Was ToLegacyKind().Letter(), which leaked
    // "Gradl"/"Psalm"/"Antph" onto the timeline.)
    public override string Letter => _morphologyProfile.Preset.Abbreviation();

    /// <summary>
    /// Creates a new chant unit node from a morphology profile.
    /// </summary>
    /// <param name="profile">The melodic-morphology profile defining the unit.</param>
    /// <param name="phraseComponent">Legacy phrase component for backward compatibility.</param>
    /// <param name="duration">Relative duration of the node.</param>
    public ChantUnitNode(MelodicMorphologyProfile profile, PhraseComponentKind phraseComponent = PhraseComponentKind.Cadential, double duration = 1.0)
        : base(phraseComponent, duration)
    {
        _morphologyProfile = profile;
    }

    /// <summary>
    /// Creates a new chant unit node from a legacy chant-level kind.
    /// Kept for transitional callers; resolves to the corresponding morphology preset.
    /// </summary>
    public ChantUnitNode(ChantLevelKind chantKind, PhraseComponentKind phraseComponent = PhraseComponentKind.Cadential, double duration = 1.0)
        : this(chantKind.ToProfile(), phraseComponent, duration)
    {
    }
}
