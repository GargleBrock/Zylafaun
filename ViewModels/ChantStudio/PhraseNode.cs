using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.ViewModels.ChantStudio;

/// <summary>
/// A timeline node representing a phrase (Level 2 in the Russian Doll hierarchy).
/// Phrases are the structural units within a chant unit, each carrying a genre-specific
/// phrase type (e.g., Intonation, Tenor, Cadence for psalm tones).
/// </summary>
public sealed class PhraseNode : ChantTimelineNode
{
    private PhraseTypeKind? _phraseTypeKind;

    /// <summary>
    /// The genre-specific phrase type this node represents.
    /// When set, provides genre-appropriate display names (e.g., "Metric Head" for hymns
    /// instead of generic "Intonation").
    /// When null, the node uses the legacy <see cref="ChantTimelineNode.PhraseComponent"/> for display.
    /// </summary>
    public PhraseTypeKind? PhraseTypeKind
    {
        get => _phraseTypeKind;
        set
        {
            if (_phraseTypeKind != value)
            {
                _phraseTypeKind = value;
                OnPropertyChanged(nameof(PhraseTypeKind));
                OnPropertyChanged(nameof(Label));
                OnPropertyChanged(nameof(Letter));
            }
        }
    }

    /// <summary>
    /// D517: the words this phrase is to be given when its words are first made, drawn from the
    /// corpus with the antiphon's plan (<see cref="Services.Generators.GregorianChant.Navigation.AntiphonPlan"/>);
    /// null: the words of its phrase type. Not saved: once the words exist they are the record.
    /// </summary>
    public System.Collections.Immutable.ImmutableArray<Views.Controls.StructuralTimeline.MelodicSegmentKind>? PlannedWords { get; set; }

    /// <inheritdoc />
    public override string Label => _phraseTypeKind.HasValue
        ? PhraseTypeRegistry.GetDisplayName(_phraseTypeKind.Value)
        : PhraseComponent.GetDisplayName();

    /// <inheritdoc />
    public override string Letter => _phraseTypeKind.HasValue
        ? PhraseTypeRegistry.GetAbbreviation(_phraseTypeKind.Value)
        : PhraseComponent.GetAbbreviation();

    /// <summary>
    /// Creates a new phrase node with the specified phrase component.
    /// </summary>
    /// <param name="phraseComponent">The macro-structural phrase component.</param>
    /// <param name="duration">Relative duration of the node.</param>
    public PhraseNode(PhraseComponentKind phraseComponent, double duration = 1.0)
        : base(phraseComponent, duration)
    {
    }

    /// <summary>
    /// Creates a new phrase node with the specified phrase type.
    /// The phrase component is also set for backward compatibility.
    /// </summary>
    /// <param name="phraseType">The genre-specific phrase type.</param>
    /// <param name="phraseComponent">The legacy phrase component (for compatibility).</param>
    /// <param name="duration">Relative duration of the node.</param>
    public PhraseNode(PhraseTypeKind phraseType, PhraseComponentKind phraseComponent, double duration = 1.0)
        : base(phraseComponent, duration)
    {
        _phraseTypeKind = phraseType;
    }

    private ObligationState? _obligationStateAtEnd;

    /// <summary>
    /// Scalar obligation state (close/link pressure per
    /// continuity_and_obligation_model.md §0) at the end of this phrase's last
    /// successful word projection. Populated by the caller of
    /// <see cref="Services.Generators.GregorianChant.ChantPhraseOrchestrator.ProjectPhrase"/>
    /// (typically <c>StructuralTimelineViewModel</c>) when chant generation
    /// completes. Null before the first generation, or when the phrase has
    /// not been projected through the orchestrator pipeline.
    ///
    /// <para>The properties panel can read this for the UI obligation
    /// indicator (see GENERATOR_OVERHAUL_HANDOFF.md). Downstream phrases can
    /// thread this into <c>initialObligation</c> on the next ProjectPhrase
    /// call to model continuity carryover across phrase boundaries.</para>
    /// </summary>
    public ObligationState? ObligationStateAtEnd
    {
        get => _obligationStateAtEnd;
        set
        {
            if (!Nullable.Equals(_obligationStateAtEnd, value))
            {
                _obligationStateAtEnd = value;
                OnPropertyChanged(nameof(ObligationStateAtEnd));
            }
        }
    }

    private PhraseContourOverrides? _contourOverrides;

    /// <summary>
    /// Per-phrase override of the pitch-contour/shape generation knobs (stepwise
    /// dominance, recitation, obligation bias). Null — the default — means this
    /// phrase inherits the global contour settings and generates byte-identically
    /// to the un-overridden line. Applied during generation via
    /// <see cref="PhraseContourScope"/> and captured into the recipe so a seeded
    /// result reproduces. Edited through the Contour &amp; Shape tuning dialog,
    /// reached from the phrase properties dialog.
    /// </summary>
    public PhraseContourOverrides? ContourOverrides
    {
        get => _contourOverrides;
        set
        {
            if (!Equals(_contourOverrides, value))
            {
                _contourOverrides = value;
                OnPropertyChanged(nameof(ContourOverrides));
            }
        }
    }

    private ArsisThesisOverrides? _arsisThesisDialOverrides;

    /// <summary>
    /// Per-phrase override of the arsis/thesis dimensional dials; null = inherit the
    /// nearest ancestor that set them (unit, else suite). A non-null sparse bag overrides
    /// only the dimensions it names (ArsisThesis_DimensionalDials.md §9) — the phrase is
    /// the authoring floor for these dials. Resolved per phrase by
    /// <see cref="ArsisThesisControls.Cascade"/>. Stage 2: stored, serialised, and
    /// cascaded; consumed from Stage 3.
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
}
