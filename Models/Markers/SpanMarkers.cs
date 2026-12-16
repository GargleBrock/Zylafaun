namespace Zylafaun.Models
{
    // Concrete span-marker kinds. Each is ONE endpoint of a paired span (see SpanMarker) and declares its
    // OverlapPolicy plus its classification DataTags (role + score-visibility, shared singletons) in its
    // constructor. Grouped here for brevity; split to per-file if preferred. (OverlapPolicy stays a typed
    // per-kind property — the pattern DataTags generalizes — rather than being duplicated into Tags.)

    /// <summary>
    /// Tuplet span (e.g. three in the time of two). Notation role: redefines how the notated durations
    /// inside it are counted. Nestable — nested tuplets are real; partial overlap is ill-formed.
    /// </summary>
    public sealed class ZyTuplet : SpanMarker
    {
        /// <summary>Actual count played (the "3" in 3:2).</summary>
        public int ActualCount { get; set; } = 3;

        /// <summary>Normal count occupied (the "2" in 3:2).</summary>
        public int NormalCount { get; set; } = 2;

        public override ChannelEventMidi EventType => ChannelEventMidi.Tuplet;
        public override OverlapPolicy Policy => OverlapPolicy.Nestable;

        public ZyTuplet()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.Notation);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.ScoreVisible);
        }

        public override string ToString() => $"Tuplet {ActualCount}:{NormalCount} [{Boundary}] @ {StartTime} (Ch: {Channel})";
    }

    /// <summary>Slur span. Structurally-expressive role (legato / phrase grouping). Freely overlapping.</summary>
    public sealed class ZySlur : SpanMarker
    {
        public override ChannelEventMidi EventType => ChannelEventMidi.Slur;
        public override OverlapPolicy Policy => OverlapPolicy.Overlapping;

        public ZySlur()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.StructurallyExpressive);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.ScoreVisible);
        }

        public override string ToString() => $"Slur [{Boundary}] @ {StartTime} (Ch: {Channel})";
    }

    /// <summary>Direction of a hairpin dynamic span.</summary>
    public enum HairpinDirection
    {
        Crescendo,
        Diminuendo
    }

    /// <summary>Hairpin (crescendo / diminuendo) span. Structurally-expressive role (dynamics). Freely overlapping.</summary>
    public sealed class ZyHairpin : SpanMarker
    {
        public HairpinDirection Direction { get; set; } = HairpinDirection.Crescendo;

        public override ChannelEventMidi EventType => ChannelEventMidi.Hairpin;
        public override OverlapPolicy Policy => OverlapPolicy.Overlapping;

        public ZyHairpin()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.StructurallyExpressive);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.ScoreVisible);
        }

        public override string ToString() => $"Hairpin {Direction} [{Boundary}] @ {StartTime} (Ch: {Channel})";
    }

    /// <summary>
    /// Ottava span (8va / 8vb / 15ma / 15mb). Named ZyOttava because a C# type name cannot begin with a
    /// digit. Notation role: shifts the displayed octave; sounding pitch is read relative to it. Exclusive.
    /// </summary>
    public sealed class ZyOttava : SpanMarker
    {
        /// <summary>Octave displacement: +1 = 8va, -1 = 8vb, +2 = 15ma, -2 = 15mb.</summary>
        public int Octaves { get; set; } = 1;

        public override ChannelEventMidi EventType => ChannelEventMidi.Ottava;
        public override OverlapPolicy Policy => OverlapPolicy.Exclusive;

        public ZyOttava()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.Notation);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.ScoreVisible);
        }

        public override string ToString() => $"Ottava {Octaves:+0;-0} [{Boundary}] @ {StartTime} (Ch: {Channel})";
    }

    /// <summary>Sustain-pedal span. Structurally-expressive role (sustain fuses melody into harmony). Exclusive — release and re-engage, never nest.</summary>
    public sealed class ZyPedal : SpanMarker
    {
        public override ChannelEventMidi EventType => ChannelEventMidi.Pedal;
        public override OverlapPolicy Policy => OverlapPolicy.Exclusive;

        public ZyPedal()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.StructurallyExpressive);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.ScoreVisible);
        }

        public override string ToString() => $"Pedal [{Boundary}] @ {StartTime} (Ch: {Channel})";
    }
}
