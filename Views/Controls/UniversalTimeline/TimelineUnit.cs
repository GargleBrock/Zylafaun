using System.ComponentModel;
using System.Windows.Media;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Controls.UniversalTimeline;

/// <summary>
/// One unit on the universal timeline: a typed chip with a relative weight.
/// The weight is relative — the timeline normalizes all weights to its width,
/// so the units always tile the whole domain contiguously.
/// </summary>
public sealed class TimelineUnit : INotifyPropertyChanged
{
    public Guid Id { get; } = Guid.NewGuid();

    /// <summary>Short display name shown on the chip.</summary>
    public required string Label { get; init; }

    /// <summary>Optional chip artwork (e.g. a texture frame rendered from SVG).</summary>
    public ImageSource? Image { get; init; }

    /// <summary>Consumer-owned payload identifying what the unit means.</summary>
    public object? Payload { get; init; }

    /// <summary>What makes the parts of the unit's help card, which says what the unit is; null = the name alone, as a tooltip.</summary>
    public Func<IReadOnlyList<HelpCardPart>>? HelpParts { get; init; }

    private double _weight = 1.0;

    /// <summary>Relative share of the timeline's domain.</summary>
    public double Weight
    {
        get => _weight;
        set
        {
            if (Math.Abs(_weight - value) < 1e-12) return;
            _weight = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Weight)));
        }
    }

    /// <summary>A fresh unit with the same identity-free content (new Id).</summary>
    public TimelineUnit Clone() => new()
    {
        Label = Label,
        Image = Image,
        Payload = Payload,
        HelpParts = HelpParts,
        Weight = _weight,
    };

    public event PropertyChangedEventHandler? PropertyChanged;
}
