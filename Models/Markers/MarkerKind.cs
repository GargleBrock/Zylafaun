namespace Zylafaun.Models
{
    /// <summary>
    /// The kind of marker a keypad key arms / a placement request targets. One value per concrete
    /// marker type (see Models/Markers/). <see cref="MarkerFactory"/> maps it to a real ChronLine.
    /// </summary>
    public enum MarkerKind
    {
        TimeSignature,
        KeySignature,
        TempoChange,
        Clef,
        Tuplet,
        Slur,
        Hairpin,
        Ottava,
        Pedal
    }

    /// <summary>
    /// Which marker-insertion mode the PianoRoll is in. Off = normal editing;
    /// Channel = placing into a specific voice channel via the cyan crosshair. (Master, which
    /// placed into the master channel at the cursor, is withdrawn: D399 sixth amendment.)
    /// </summary>
    public enum MarkerMode
    {
        Off,
        Channel
    }

    /// <summary>
    /// Builds a concrete <see cref="ChronLine"/> for a given <see cref="MarkerKind"/> at a position.
    /// The single place mapping an armed kind to a real marker instance; the insertion increment reuses
    /// it when it commits markers into the model.
    /// </summary>
    public static class MarkerFactory
    {
        public static ChronLine Create(MarkerKind kind, ulong startTime, int channel)
        {
            ChronLine m = kind switch
            {
                MarkerKind.TimeSignature => new ZyTimeSignature(),
                MarkerKind.KeySignature => new ZyKeySignature(),
                MarkerKind.TempoChange => new ZyTempoChange(),
                MarkerKind.Clef => new ZyClef(),
                MarkerKind.Tuplet => new ZyTuplet(),
                MarkerKind.Slur => new ZySlur(),
                MarkerKind.Hairpin => new ZyHairpin(),
                MarkerKind.Ottava => new ZyOttava(),
                MarkerKind.Pedal => new ZyPedal(),
                _ => new ZyTimeSignature()
            };
            m.StartTime = startTime;
            m.Channel = channel;
            return m;
        }
    }
}
