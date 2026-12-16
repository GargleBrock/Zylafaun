namespace Zylafaun.Models
{
    /// <summary>
    /// The performing group a chant section is sung by (vocabulary ruled 2026-07-19, D14).
    /// Responsorial practice hands the chant between the soloist choir (verses) and the choir
    /// (responds/refrains); antiphonal practice alternates a first and a second choir. Playback
    /// may route each group to its own MIDI channel. Numeric positions are load-bearing for
    /// persisted recipes — append only, never reorder.
    /// </summary>
    public enum PerformingGroup
    {
        /// <summary>The (full) choir — sings the respond/refrain material.</summary>
        Choir,

        /// <summary>The soloist choir (small group of cantors) — sings the verse material.</summary>
        SoloistChoir,

        /// <summary>The first of two alternating half-choirs (antiphonal practice).</summary>
        FirstChoir,

        /// <summary>The second of two alternating half-choirs (antiphonal practice).</summary>
        SecondChoir
    }

    /// <summary>Display names for <see cref="PerformingGroup"/> values (the user's exact labels).</summary>
    public static class PerformingGroupExtensions
    {
        public static string DisplayName(this PerformingGroup group) => group switch
        {
            PerformingGroup.Choir => "choir",
            PerformingGroup.SoloistChoir => "soloist choir",
            PerformingGroup.FirstChoir => "first choir",
            PerformingGroup.SecondChoir => "second choir",
            _ => group.ToString()
        };
    }

    /// <summary>
    /// A responsorial section as plain span data: [StartChronon, StartChronon+DurationChronons) on an
    /// absolute chronon timeline, with the performing group and the source unit's display label.
    /// This is the form a melody ASSET carries (derived at save time, persisted with the asset, read
    /// by the piano roll's annotation lane in asset mode). A composition carries the same information
    /// as <see cref="ZyResponsorialSection"/> EVENTS in its annotation channel instead; the span form
    /// exists because asset bars cannot yet persist marker events (marker serialization is an open
    /// item).
    /// </summary>
    public readonly record struct ResponsorialSectionSpan(
        ulong StartChronon,
        ulong DurationChronons,
        PerformingGroup Group,
        string Label);

    /// <summary>
    /// Responsorial-section span: its two endpoints mark where a responsorial section sung by one
    /// <see cref="PerformingGroup"/> begins and ends (ruling A22, 2026-07-19). This is the first
    /// META marker kind — read by neither composition nor performance mode as notation; it is
    /// information ABOUT the composition (score-visibility meta → sky blue in marker displays).
    ///
    /// <para>Instances are normally DERIVED from the deep structure (one span per chant unit whose
    /// kind participates in the traditional solo-choir/regular-choir alternation — see
    /// ResponsorialSectionDerivation) and are regenerated on every projection, never persisted.
    /// A hand-placed instance sets <see cref="ChronLine.Origin"/> to Authored and survives
    /// regeneration. Sections tile the timeline without overlapping, so the policy is exclusive.</para>
    /// </summary>
    public sealed class ZyResponsorialSection : SpanMarker
    {
        /// <summary>Which performing group sings this responsorial section.</summary>
        public PerformingGroup Group { get; set; } = PerformingGroup.Choir;

        /// <summary>Display label of the source chant unit (for lane display), empty when hand-placed.</summary>
        public string SourceUnitLabel { get; set; } = string.Empty;

        public override ChannelEventMidi EventType => ChannelEventMidi.ResponsorialSection;
        public override OverlapPolicy Policy => OverlapPolicy.Exclusive;

        public ZyResponsorialSection()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.Meta);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.Meta);
            Level = ChronLevel.Coarse;
            Origin = ChronOrigin.Derived;
        }

        public override string ToString()
            => $"ResponsorialSection {Group.DisplayName()} [{Boundary}] @ {StartTime} (Ch: {Channel})";
    }
}
