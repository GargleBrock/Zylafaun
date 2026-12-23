namespace Zylafaun.Models
{
    /// <summary>
    /// A change of style in the score (D599 first amendment, his words 2026-12-23: "Styles can be
    /// changed at any point in the score, just as time signatures and key signatures can"). It
    /// stands on a voice's channel and governs that staff from its place to the staff's next one,
    /// as a key signature does; before the first, a staff stands in the composition's starting
    /// style (<see cref="Sketch.SketchStyles.Starting"/>).
    /// <para>
    /// A style is named by its ID in the composition's <see cref="CompositionIdiomSet"/>, where
    /// Composition Initialization ties each ID to one idiom and one style of it. A marker naming an
    /// ID that holds none is passed over. It is not drawn in the notation.
    /// </para>
    /// </summary>
    public sealed class ZyStyleChange : PointMarker
    {
        private int _styleId;

        /// <summary>The composition's ID of the style that begins here: 0 = α, 1 = β, 2 = γ.</summary>
        public int StyleId
        {
            get => _styleId;
            set => SetProperty(ref _styleId, value);
        }

        public override ChannelEventMidi EventType => ChannelEventMidi.StyleChange;

        public ZyStyleChange()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.Meta);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.Meta);
        }

        public ZyStyleChange(int styleId, ulong startTime = 0, int channel = 0) : this()
        {
            _styleId = styleId;
            StartTime = startTime;
            Channel = channel;
        }

        public override string ToString() => $"Style {CompositionIdiomSet.IdLetterFor(StyleId)} @ {StartTime} (Ch: {Channel})";
    }
}
