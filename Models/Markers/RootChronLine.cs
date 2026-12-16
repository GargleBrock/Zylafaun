namespace Zylafaun.Models
{
    /// <summary>
    /// A <b>root ChronLine</b> — the derived, root-scope synchronization line. It marks a chronon that is a
    /// barline in <b>every</b> voice simultaneously: within a meter-region its positions fall every
    /// least-common-multiple of the active bar lengths (see <see cref="RootChronLineDerivation"/>). In
    /// monometric music that interval IS the bar length, so the root ChronLine coincides with the barline —
    /// the degenerate case, not the definition. No meter is ever promoted to "master"; the root line is
    /// computed FROM the voices' meters, never crowned among them.
    ///
    /// <para>Always <see cref="ChronOrigin.Derived"/>: regenerable from the voice meters, never stored,
    /// never hand-edited, and regenerated whenever any meter changes. Classified meta (not engraved in a
    /// score) — sky blue in the MarkerLane.</para>
    /// </summary>
    public sealed class ZyRootLine : PointMarker
    {
        /// <summary>
        /// The synchronization interval (chronons) of the meter-region this line was derived in — the LCM
        /// of the region's bar lengths. Diagnostic/inspection value; the line's position is its identity.
        /// </summary>
        public ulong SyncIntervalChronons { get; set; }

        public override ChannelEventMidi EventType => ChannelEventMidi.Marker;

        public ZyRootLine()
        {
            Level = ChronLevel.Measure;
            Origin = ChronOrigin.Derived;
            Tags.Set(DataTagKeys.Role, ReadingRole.Meta);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.Meta);
        }

        public ZyRootLine(ulong startTime, ulong syncIntervalChronons, int channel = 0) : this()
        {
            StartTime = startTime;
            SyncIntervalChronons = syncIntervalChronons;
            Channel = channel;
        }

        public override string ToString() => $"RootLine @ {StartTime} (sync {SyncIntervalChronons}, Ch: {Channel})";
    }
}
