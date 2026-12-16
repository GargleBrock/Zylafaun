using System.ComponentModel;

namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// Represents a structural element on the timeline lane.
/// Defines position and duration as percentages of the total timeline (0-100).
/// </summary>
public class TimelineElement : INotifyPropertyChanged
{
    private double _startPercent;
    private double _durationPercent;
    private StructuralTextureKind _textureKind;
    private bool _hasMoraVoci;
    private PhraseComponentKind _phraseComponent;
    private TextureState _textureState = TextureState.SemiOrnate;
    private RealizationHint _realizationHint = RealizationHint.Any;
    private string? _centoReference;

    /// <summary>
    /// Unique identifier for this element instance.
    /// </summary>
    public Guid Id { get; } = Guid.NewGuid();

    /// <summary>
    /// The starting position of this element.
    /// Note: Despite the name, this now stores the pixel X position for free-form layout.
    /// </summary>
    public double StartPercent
    {
        get => _startPercent;
        set
        {
            if (Math.Abs(_startPercent - value) > 0.0001)
            {
                // No clamping - allow any non-negative value for free-form pixel positioning
                _startPercent = Math.Max(0, value);
                OnPropertyChanged(nameof(StartPercent));
                OnPropertyChanged(nameof(EndPercent));
            }
        }
    }

    /// <summary>
    /// The duration of this element as a percentage (0-100) of the timeline.
    /// </summary>
    public double DurationPercent
    {
        get => _durationPercent;
        set
        {
            if (Math.Abs(_durationPercent - value) > 0.0001)
            {
                _durationPercent = Math.Max(value, MinDurationPercent);
                OnPropertyChanged(nameof(DurationPercent));
                OnPropertyChanged(nameof(EndPercent));
            }
        }
    }

    /// <summary>
    /// The ending position of this element as a percentage (0-100) of the timeline.
    /// </summary>
    public double EndPercent => StartPercent + DurationPercent;

    /// <summary>
    /// The chant texture kind this element represents.
    /// </summary>
    public StructuralTextureKind TextureKind
    {
        get => _textureKind;
        set
        {
            if (_textureKind != value)
            {
                _textureKind = value;
                OnPropertyChanged(nameof(TextureKind));
                OnPropertyChanged(nameof(Label));
            }
        }
    }

    /// <summary>
    /// Display label for this element derived from its texture kind.
    /// </summary>
    public string Label => TextureKind switch
    {
        StructuralTextureKind.Melismatic => "Melismatic",
        StructuralTextureKind.Neumatic => "Neumatic",
        StructuralTextureKind.Syllabic => "Syllabic",
        StructuralTextureKind.Recitative => "Recitative",
        StructuralTextureKind.Phrase => "Phrase",
        _ => TextureKind.ToString()
    };

    /// <summary>
    /// Whether this element terminates with a Mora Voci marker.
    /// Visually indicated by a white double-width vertical line at the right edge.
    /// </summary>
    public bool HasMoraVoci
    {
        get => _hasMoraVoci;
        set
        {
            if (_hasMoraVoci != value)
            {
                _hasMoraVoci = value;
                OnPropertyChanged(nameof(HasMoraVoci));
            }
        }
    }

    /// <summary>
    /// The macro-structural phrase component this element represents.
    /// Defines functional position within the phrase arch (Initium → Tuba → Flexa → Mediatio → Differentia).
    /// </summary>
    public PhraseComponentKind PhraseComponent
    {
        get => _phraseComponent;
        set
        {
            if (_phraseComponent != value)
            {
                _phraseComponent = value;
                OnPropertyChanged(nameof(PhraseComponent));
                OnPropertyChanged(nameof(ComponentLabel));
            }
        }
    }

    /// <summary>
    /// The texture state (information density) for this phrase component.
    /// Acts as a filter for available intra-phrase cells.
    /// </summary>
    public TextureState TextureState
    {
        get => _textureState;
        set
        {
            if (_textureState != value)
            {
                _textureState = value;
                OnPropertyChanged(nameof(TextureState));
            }
        }
    }

    /// <summary>
    /// Hint indicating which realization pathway to prefer for this component.
    /// </summary>
    public RealizationHint RealizationHint
    {
        get => _realizationHint;
        set
        {
            if (_realizationHint != value)
            {
                _realizationHint = value;
                OnPropertyChanged(nameof(RealizationHint));
            }
        }
    }

    /// <summary>
    /// Optional reference to a specific cento formula (e.g., "I.1", "T.3", "III.t.1").
    /// Used when RealizationHint is Centonize to specify exact formula from the cento catalog.
    /// </summary>
    public string? CentoReference
    {
        get => _centoReference;
        set
        {
            if (_centoReference != value)
            {
                _centoReference = value;
                OnPropertyChanged(nameof(CentoReference));
            }
        }
    }

    /// <summary>
    /// Display label for this element derived from its phrase component.
    /// </summary>
    public string ComponentLabel => PhraseComponent.ToString();

    /// <summary>
    /// Minimum duration percentage for any element.
    /// </summary>
    public const double MinDurationPercent = 2.0;

    /// <summary>
    /// Default duration percentage for newly created elements.
    /// </summary>
    public const double DefaultDurationPercent = 10.0;

    /// <summary>
    /// Creates a new timeline element using phrase component (new architecture).
    /// </summary>
    /// <param name="phraseComponent">The phrase component kind for this element.</param>
    /// <param name="startPercent">Starting position (pixel X position for free-form layout).</param>
    /// <param name="durationPercent">Duration (0-100).</param>
    /// <param name="textureState">The texture state (defaults to SemiOrnate).</param>
    public TimelineElement(PhraseComponentKind phraseComponent, double startPercent, double durationPercent, TextureState textureState = TextureState.SemiOrnate)
    {
        _phraseComponent = phraseComponent;
        _textureState = textureState;
        _textureKind = MapPhraseComponentToLegacyTexture(phraseComponent);
        // No clamping - allow any non-negative value for free-form pixel positioning
        _startPercent = Math.Max(0, startPercent);
        _durationPercent = Math.Max(durationPercent, MinDurationPercent);
    }

    /// <summary>
    /// Creates a new timeline element (legacy constructor for backward compatibility).
    /// </summary>
    /// <param name="textureKind">The texture kind for this element.</param>
    /// <param name="startPercent">Starting position (pixel X position for free-form layout).</param>
    /// <param name="durationPercent">Duration (0-100).</param>
    [Obsolete("Use the PhraseComponentKind constructor instead. This constructor is for backward compatibility.")]
    public TimelineElement(StructuralTextureKind textureKind, double startPercent, double durationPercent)
    {
        _textureKind = textureKind;
        _phraseComponent = MapLegacyTextureToPhraseComponent(textureKind);
        // No clamping - allow any non-negative value for free-form pixel positioning
        _startPercent = Math.Max(0, startPercent);
        _durationPercent = Math.Max(durationPercent, MinDurationPercent);
    }

    /// <summary>
    /// Maps legacy texture kind to phrase component for backward compatibility.
    /// </summary>
    private static PhraseComponentKind MapLegacyTextureToPhraseComponent(StructuralTextureKind textureKind) => textureKind switch
    {
        StructuralTextureKind.Melismatic => PhraseComponentKind.Elaborative,       // Ornate/melismatic
        StructuralTextureKind.Neumatic => PhraseComponentKind.StableRecitation,    // Recitation area
        StructuralTextureKind.Syllabic => PhraseComponentKind.StableRecitation,    // Recitation area  
        StructuralTextureKind.Recitative => PhraseComponentKind.StableRecitation,  // Tenor recitation
        StructuralTextureKind.Phrase => PhraseComponentKind.Cadential,             // Phrase boundary
        _ => PhraseComponentKind.StableRecitation
    };

    /// <summary>
    /// Maps phrase component to legacy texture kind for backward compatibility.
    /// </summary>
    private static StructuralTextureKind MapPhraseComponentToLegacyTexture(PhraseComponentKind component) => component switch
    {
        // Initial phrases - neumatic texture
        PhraseComponentKind.Intonation => StructuralTextureKind.Neumatic,
        PhraseComponentKind.DirectRecitation => StructuralTextureKind.Recitative,
        PhraseComponentKind.Exclamatory => StructuralTextureKind.Neumatic,

        // Medial phrases - recitative/neumatic texture
        PhraseComponentKind.StableRecitation => StructuralTextureKind.Recitative,
        PhraseComponentKind.Progressive => StructuralTextureKind.Neumatic,
        PhraseComponentKind.Elaborative => StructuralTextureKind.Melismatic,
        PhraseComponentKind.Parenthetical => StructuralTextureKind.Syllabic,

        // Terminal phrases - phrase boundary texture
        PhraseComponentKind.Cadential => StructuralTextureKind.Phrase,
        PhraseComponentKind.Transitional => StructuralTextureKind.Phrase,
        PhraseComponentKind.MelismaticSummary => StructuralTextureKind.Melismatic,

        // Connective phrases
        PhraseComponentKind.Bridge => StructuralTextureKind.Neumatic,
        PhraseComponentKind.Iterative => StructuralTextureKind.Neumatic,

        // Special
        PhraseComponentKind.Cauda => StructuralTextureKind.Phrase,

        _ => StructuralTextureKind.Neumatic
    };

    /// <summary>
    /// Creates a deep copy of this element with a new ID.
    /// </summary>
    public TimelineElement Clone()
    {
        return new TimelineElement(PhraseComponent, StartPercent, DurationPercent, TextureState)
        {
            HasMoraVoci = this.HasMoraVoci,
            RealizationHint = this.RealizationHint,
            CentoReference = this.CentoReference
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
