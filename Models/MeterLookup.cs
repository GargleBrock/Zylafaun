namespace Zylafaun.Models
{
    /// <summary>
    /// The one place the program asks which time signature governs a bar (D549, his order
    /// 2026-11-25, "build the lookup now"; ISS-257, polymetric composition). Every reader
    /// of a bar's meter asks here instead of reading <see cref="Measure.Meter"/> itself,
    /// in one of two ways, and the choice of way is the point of the lookup:
    /// <list type="bullet">
    /// <item><b>For one channel</b> (<see cref="Meter"/>, <see cref="Time"/>): the
    /// question is about that channel's own music — the accents of its notes, the beaming
    /// and beat lines of its staff, its row in the bar-signatures window.</item>
    /// <item><b>For all channels together</b> (<see cref="SharedMeter"/>,
    /// <see cref="SharedTime"/>): the question is about the bar grid every channel shares —
    /// a bar's length, bar and beat positions, bar numbers, the transport's readout, the
    /// time signature written once for the whole score (the Notation's bars, a MIDI file's
    /// first track), and the editors and writers that set one time signature for every
    /// staff.</item>
    /// </list>
    /// TODAY BOTH WAYS GIVE THE SAME ANSWER: the bar's stored meter, the one meter every
    /// channel has at that bar (D400, his words 2026-10-24: "We presently don't support
    /// polyrhythmic music ... But for now, don't allow that"). When a channel can have a
    /// meter of its own, the body of <see cref="Meter"/> changes (the channel's own meter
    /// where it sets one, else the shared one) and its callers do not. The callers of the
    /// shared way are then the places where his open decisions of ISS-257 land: whether
    /// staves in different meters share bar lines, how bars are numbered and counted, how
    /// the Notation and the Piano Roll show two meters at once.
    /// <para>Only the code that STORES a bar's meter reads <see cref="Measure.MeterId"/> or
    /// <see cref="Measure.Meter"/> directly: the time-signature change itself
    /// (<c>Composition.Meter.cs</c>, <c>Composition.BarRebuild.cs</c>,
    /// <c>Services/Editing/MeterRewrite.cs</c>), a bar's own length
    /// (<see cref="Measure.CalculateDuration"/>), bars copied or added in the meter of
    /// another, undo snapshots, and the file's reading and writing.</para>
    /// </summary>
    public static class MeterLookup
    {
        /// <summary>Common time: what a bar with no meter reads as.</summary>
        public static TimeSignature CommonTime => new(4, 4);

        /// <summary>
        /// The meter that governs channel <paramref name="channelIndex"/> in
        /// <paramref name="measure"/>; null when the bar has none (it then reads as
        /// <see cref="CommonTime"/>). Today the bar's own meter, the same for every channel
        /// (D400).
        /// </summary>
        public static ZyMeter? Meter(Measure? measure, int channelIndex)
            => measure?.Meter;

        /// <summary>
        /// The time signature that governs channel <paramref name="channelIndex"/> in
        /// <paramref name="measure"/>; common time when the bar has no meter.
        /// </summary>
        public static TimeSignature Time(Measure? measure, int channelIndex)
            => Meter(measure, channelIndex)?.Signature ?? CommonTime;

        /// <summary>
        /// The meter every channel shares in <paramref name="measure"/>: the meter of the
        /// bar grid itself. Null when the bar has none (it then reads as
        /// <see cref="CommonTime"/>).
        /// </summary>
        public static ZyMeter? SharedMeter(Measure? measure)
            => measure?.Meter;

        /// <summary>
        /// The time signature every channel shares in <paramref name="measure"/>; common
        /// time when the bar has no meter.
        /// </summary>
        public static TimeSignature SharedTime(Measure? measure)
            => SharedMeter(measure)?.Signature ?? CommonTime;
    }
}
