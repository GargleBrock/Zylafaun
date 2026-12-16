namespace Zylafaun.Models
{
    /// <summary>
    /// The point where a counterpoint search died, marked in the incomplete piece
    /// the Counterpoint Agent Studio shows on a dead end (his ruling of
    /// 2026-08-30, "2b"): one marker, at the onset the failing voice could not
    /// get past, carrying the voice's name and the engine's cause.
    /// META information about the composition, read by neither composition nor
    /// performance mode as notation.
    ///
    /// <para>Instances are DERIVED at the deployment seam and never persisted —
    /// the incomplete piece cannot be saved at all (his ruling in the same turn),
    /// so nothing here ever reaches a composition file.</para>
    /// </summary>
    public sealed class ZySearchDeadEnd : PointMarker
    {
        /// <summary>The voice the engine was composing when it gave up, named as
        /// the studio names it ("Free voice 1 (above)").</summary>
        public string VoiceName { get; set; } = string.Empty;

        /// <summary>The engine's own cause name (VisitCapExhausted,
        /// SearchSpaceExhausted, PhraseWorkBudgetExhausted, …).</summary>
        public string Cause { get; set; } = string.Empty;

        /// <summary>The cantus note number the studio's dialog reports (1-based),
        /// so the mark and the message name the same place.</summary>
        public int OnsetNumber { get; set; }

        /// <summary>The phrase the failure fell in (1-based), as the dialog
        /// reports it.</summary>
        public int PhraseNumber { get; set; }

        public override ChannelEventMidi EventType => ChannelEventMidi.SearchDeadEnd;

        public ZySearchDeadEnd()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.Meta);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.Meta);
            Level = ChronLevel.Coarse;
            Origin = ChronOrigin.Derived;
        }

        public override string ToString()
            => $"SearchDeadEnd {VoiceName} ({Cause}) @ {StartTime} (Ch: {Channel})";
    }
}
