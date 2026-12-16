namespace Zylafaun.Models
{
    /// <summary>
    /// Harmonic-tension point tag (user order 2026-07-27): one per distinct onset of an
    /// audited counterpoint piece, carrying the total tension of the complete set of
    /// sounding pitches at that onset — the same quantity the joint-voice-search engine's
    /// whole-sonority arbiter measures (rulings C9-15/23/25, the D25 analyzer paths).
    /// META information about the composition, read by neither composition nor
    /// performance mode as notation.
    ///
    /// <para>Instances are DERIVED at piece assembly (PieceAssembler) and never
    /// persisted — a composition file save drops them, the same rule the derived
    /// responsorial tags follow; reassembling the piece recomputes them.</para>
    /// </summary>
    public sealed class ZyHarmonicTension : PointMarker
    {
        /// <summary>Total tension of the sounding aggregation at this onset, in the
        /// harmonic analyzer's tension dimension (the 8.2 stable-limit dimension).
        /// 0 when fewer than two distinct pitches sound.</summary>
        public double Tension { get; set; }

        public override ChannelEventMidi EventType => ChannelEventMidi.HarmonicTension;

        public ZyHarmonicTension()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.Meta);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.Meta);
            Level = ChronLevel.Coarse;
            Origin = ChronOrigin.Derived;
        }

        public override string ToString()
            => $"HarmonicTension {Tension:F2} @ {StartTime} (Ch: {Channel})";
    }
}
