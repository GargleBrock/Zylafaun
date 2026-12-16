using System;
using System.Collections.Generic;

namespace Zylafaun.Models
{
    /// <summary>
    /// D551 (his order 2026-11-26: "The score's semantic markers need to include these section
    /// and subsection divisions as context marking events ... Add that to the channel data and
    /// make this a context marker event"): a section start, the point in the score where a
    /// member of the Sketch begins — a section, a subsection, a division, with the members
    /// enclosing it. A point context marker: from here until the next one, the music stands in
    /// the members its <see cref="Path"/> names.
    ///
    /// <para>It stands in the root (Foundation) channel, at the first bar of each leaf of the
    /// sketch (<see cref="Measure.SketchLeafId"/>), at that bar's start: one marker wherever
    /// a leaf begins, however many members begin there with it (<see cref="Begins"/>). META
    /// information about the composition, read by neither composition nor performance mode as
    /// notation, so its triangle in the piano roll's marker lane is sky blue, and the piano
    /// roll draws its bar line blue.</para>
    ///
    /// <para>DERIVED from the sketch and the bars' leaves by
    /// <c>Services.Editing.SectionStartMarkers.Refresh</c> whenever either changes, and never
    /// written to the file (the sketch and the bars' leaves are; the markers are made again
    /// from them).</para>
    /// </summary>
    public sealed class ZySectionStart : PointMarker
    {
        /// <summary>The id of the sketch leaf whose first bar this marker stands at.</summary>
        public string LeafId { get; set; } = string.Empty;

        /// <summary>The names of the members in force from here, the top level first and the
        /// leaf last ("Exposition", "First theme", "a").</summary>
        public IReadOnlyList<string> Path { get; set; } = Array.Empty<string>();

        /// <summary>The ids of the same members, in the same order.</summary>
        public IReadOnlyList<string> PathIds { get; set; } = Array.Empty<string>();

        /// <summary>The kind of each member of <see cref="Path"/>: "division", "section" or
        /// "subsection".</summary>
        public IReadOnlyList<string> PathKinds { get; set; } = Array.Empty<string>();

        /// <summary>How many members of <see cref="Path"/> begin here, counted from the leaf:
        /// 1 where only the leaf begins, the whole path where the top-level member begins.</summary>
        public int Begins { get; set; }

        /// <summary>The path in one line: "Exposition › First theme › a".</summary>
        public string PathText => string.Join(" › ", Path);

        public override ChannelEventMidi EventType => ChannelEventMidi.SectionStart;

        public ZySectionStart()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.Meta);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.Meta);
            Level = ChronLevel.Coarse;
            Origin = ChronOrigin.Derived;
        }

        public override string ToString()
            => $"SectionStart {PathText} (begins {Begins}) @ {StartTime} (Ch: {Channel})";
    }
}
