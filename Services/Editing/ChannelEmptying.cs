using System;
using System.Collections.Generic;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// "Empty the Channel" (ruling D584, his order 2026-12-15: "we need to add 'Empty the
    /// channel' as an option, with another at the submenu option of 'Fill with Rests' or
    /// 'Fill with Artifacts'"). Every note, chord, rest and artifact of one channel is
    /// taken out, with the marks drawn over notes (tuplet brackets, slurs, hairpins, ottava
    /// lines, pedal marks), and each bar of the channel is filled with ONE rest or ONE
    /// artifact the length of the bar. Key signatures, clefs, meters, tempo changes,
    /// section marks and the other marks standing at a point stay. Works on a bar list
    /// with no window (D78); the piano roll's right-click menu calls it inside one undo step.
    /// </summary>
    public static class ChannelEmptying
    {
        /// <summary>What emptying the channel takes out (or would take out).</summary>
        public readonly record struct Contents(int Notes, int Chords, int Rests, int Artifacts, int Marks)
        {
            /// <summary>Every event counted.</summary>
            public int Total => Notes + Chords + Rests + Artifacts + Marks;
        }

        /// <summary>
        /// True for an event that emptying takes out: anything that is not a mark, and the
        /// marks drawn over notes, which mean nothing once the notes are gone.
        /// </summary>
        public static bool IsTakenOut(ChannelEvent evt)
            => evt is not ChronLine
               || evt is ZyTuplet or ZySlur or ZyHairpin or ZyOttava or ZyPedal;

        /// <summary>Counts what <see cref="Empty"/> would take out of the channel; changes nothing.</summary>
        public static Contents Count(IReadOnlyList<Measure> measures, int channel)
        {
            int notes = 0, chords = 0, rests = 0, artifacts = 0, marks = 0;
            foreach (var bar in VoiceBars(measures, channel))
            {
                foreach (var evt in bar.Events)
                {
                    if (!IsTakenOut(evt)) continue;
                    switch (evt)
                    {
                        case ZyNote or ZyAMNote: notes++; break;
                        case ZyChord: chords++; break;
                        case ZyArtifact or ZyAMArtifact: artifacts++; break;
                        case ZyRest or ZyAMRest: rests++; break;
                        case ChronLine: marks++; break;
                        default: notes++; break;
                    }
                }
            }
            return new Contents(notes, chords, rests, artifacts, marks);
        }

        /// <summary>
        /// Empties <paramref name="channel"/> in every bar of <paramref name="measures"/> and
        /// fills each bar with one rest (<paramref name="fillWithRests"/>) or one artifact the
        /// length of the bar. The fills are written with the starting origin: a rest asked for
        /// by the user's own command is the user's (as the delete menu's rests are, D259); an
        /// artifact is time nobody wrote. <paramref name="composition"/> is given to the fills
        /// (null in an asset's workspace). Returns what was taken out.
        /// </summary>
        public static Contents Empty(IReadOnlyList<Measure> measures, int channel, bool fillWithRests,
            Composition? composition)
        {
            if (measures == null) throw new ArgumentNullException(nameof(measures));
            var taken = Count(measures, channel);
            foreach (var measure in measures)
            {
                if (measure.GetChannelBar(channel) is not ChannelBar_Voice bar) continue;
                var going = new List<ChannelEvent>();
                foreach (var evt in bar.Events)
                    if (IsTakenOut(evt)) going.Add(evt);
                foreach (var evt in going) bar.RemoveEvent(evt);
                if (measure.Duration == 0) continue;
                ChannelEvent fill = fillWithRests
                    ? new ZyRest(0UL, measure.Duration, channel, EventSourceKind.Generated) // D141 seventh amendment: filler, not set by the user
                    {
                        AbsoluteStartTime = measure.StartTime,
                        MeasureNumber = measure.MeasureNumber,
                        Composition = composition
                    }
                    : new ZyArtifact(0UL, measure.Duration, channel)
                    {
                        AbsoluteStartTime = measure.StartTime,
                        MeasureNumber = measure.MeasureNumber,
                        Composition = composition
                    };
                bar.AddEventDirect(fill);
            }
            return taken;
        }

        /// <summary>The words for a count: "12 notes, 3 rests and 1 artifact"; "nothing" when empty.</summary>
        public static string Describe(Contents c)
        {
            var parts = new List<string>();
            void Add(int n, string one, string many) { if (n > 0) parts.Add($"{n} {(n == 1 ? one : many)}"); }
            Add(c.Notes, "note", "notes");
            Add(c.Chords, "chord", "chords");
            Add(c.Rests, "rest", "rests");
            Add(c.Artifacts, "artifact", "artifacts");
            Add(c.Marks, "mark drawn over notes", "marks drawn over notes");
            if (parts.Count == 0) return "nothing";
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[^1];
        }

        private static IEnumerable<ChannelBar_Voice> VoiceBars(IReadOnlyList<Measure> measures, int channel)
        {
            foreach (var measure in measures)
                if (measure.GetChannelBar(channel) is ChannelBar_Voice bar)
                    yield return bar;
        }
    }
}
