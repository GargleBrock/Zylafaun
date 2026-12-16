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
    /// Minimum duration percentage for any element.
    /// </summary>
    public const double MinDurationPercent = 2.0;

    /// <summary>
    /// Default duration percentage for newly created elements.
    /// </summary>
    public const double DefaultDurationPercent = 10.0;

    /// <summary>
    /// Creates a new timeline element.
    /// </summary>
    /// <param name="textureKind">The texture kind for this element.</param>
    /// <param name="startPercent">Starting position (pixel X position for free-form layout).</param>
    /// <param name="durationPercent">Duration (0-100).</param>
    public TimelineElement(StructuralTextureKind textureKind, double startPercent, double durationPercent)
    {
        _textureKind = textureKind;
        // No clamping - allow any non-negative value for free-form pixel positioning
        _startPercent = Math.Max(0, startPercent);
        _durationPercent = Math.Max(durationPercent, MinDurationPercent);
    }

    /// <summary>
    /// Creates a deep copy of this element with a new ID.
    /// </summary>
    public TimelineElement Clone()
    {
        return new TimelineElement(TextureKind, StartPercent, DurationPercent)
        {
            HasMoraVoci = this.HasMoraVoci
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
