using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// New empty bars added to a composition from the measure-number lane's right-click
    /// (D471, his order 2026-11-08): "A right-click should bring up a Dialog that gives 4
    /// options. Add X new bar(s) before this bar. Add X new bar(s) after this bar. Add X new
    /// bar(s) at the beginning. Add X new bar(s) at the end. Where X is a three-digit text
    /// box that accepts positive numbers only. The default value is 0, meaning leave it as
    /// it is." Since the D471 first amendment (his report 2026-11-09, "it's not working in
    /// asset mode") the same window adds bars to the asset workspace in Asset mode.
    ///
    /// <para>Since D544 (2026-11-23, his words: "The measure-bar double-click drop down options
    /// to add measures to the beginning or the end refer to the beginning or end of the current
    /// leaf section in which the measures occur") "at the beginning" and "at the end" are those
    /// of the sketch leaf holding the bar right-clicked, and every new bar belongs to that leaf.
    /// In an undivided composition, and in the asset workspace, that is the whole piece.</para>
    ///
    /// <para>All four counts are applied at once. Each new bar takes the meter in force
    /// where it goes and is empty as every new bar is — in a composition each voice holds
    /// one artifact the bar's length (<see cref="ChannelBarFactory.FillEmptyBarWithArtifact"/>,
    /// as File ▸ New and a piece grown past its end make them); in an asset the bar is
    /// rest-filled as the asset's bars are. The music after a new bar moves later with its
    /// bar: an event's time is its bar's start plus its place in the bar.</para>
    ///
    /// <para>A note or chord tied over the bar line where bars go in is untied there: the
    /// new bars stand between its two parts, so it is struck again after them. Bars added
    /// before the first bar of the leaf (of the piece, when undivided) take over its opening
    /// signatures — the key, clef, time signature and tempo markers standing at the very start
    /// of the old first bar move to the start of the new first bar, so the leaf still opens
    /// with them (an asset's key marker among them).</para>
    ///
    /// <para>Taking its arguments explicitly, it runs with no window (D78); the piano roll
    /// wraps it in one undo step.</para>
    /// </summary>
    public static class BarInsertion
    {
        /// <summary>The most bars one box may ask for: three digits.</summary>
        public const int MaxCount = 999;

        /// <summary>The four counts of the dialog, each 0 (nothing) to <see cref="MaxCount"/>.</summary>
        public sealed record Counts(int Before, int After, int AtBeginning, int AtEnd)
        {
            public int Total => Clamp(Before) + Clamp(After) + Clamp(AtBeginning) + Clamp(AtEnd);
            public bool Any => Total > 0;
        }

        /// <summary>
        /// Adds the bars <paramref name="counts"/> asks for around the bar at
        /// <paramref name="measureIndex"/> (0-based) of <paramref name="composition"/>.
        /// Returns how many bars were added; 0, and nothing changed, when the index is out
        /// of range or every count is 0.
        /// </summary>
        public static int Apply(Composition composition, int measureIndex, Counts counts)
        {
            if (composition == null) return 0;
            return Apply(
                () => composition.Measures.ToList(),
                (index, meterOf) => composition.InsertMeasureLike(index, meterOf),
                composition, measureIndex, counts);
        }

        /// <summary>
        /// The same for the asset workspace (D471 first amendment): the new bars stand in the
        /// workspace's one meter, rest-filled as its bars are.
        /// </summary>
        public static int Apply(InputWorkspace workspace, int measureIndex, Counts counts)
        {
            if (workspace == null) return 0;
            return Apply(
                () => workspace.Measures.ToList(),
                (index, meterOf) => workspace.InsertMeasureLike(index, meterOf),
                null, measureIndex, counts);
        }

        /// <summary>
        /// The insertion over any host of a bar list: <paramref name="measures"/> reads the
        /// list as it now stands, <paramref name="insertLike"/> puts a new bar at an index in
        /// the meter of a given bar. <paramref name="composition"/> is passed to the marker
        /// moves when the host is one; null for the asset workspace.
        /// </summary>
        private static int Apply(
            Func<List<Measure>> measures,
            Func<int, Measure, Measure> insertLike,
            Composition? composition,
            int measureIndex,
            Counts counts)
        {
            if (counts == null || !counts.Any) return 0;
            var list = measures();
            if (measureIndex < 0 || measureIndex >= list.Count) return 0;

            var clicked = list[measureIndex];
            // D544: "at the beginning" and "at the end" are those of the sketch leaf holding the
            // clicked bar — the run of bars naming the same leaf. In an undivided composition
            // and in the asset workspace no bar names one, so the run is the whole piece.
            var (runFirst, runLast) = LeafRun(list, measureIndex);
            var oldFirst = list[runFirst];
            var oldLast = list[runLast];
            // Bars going in before the clicked bar stand in the meter of the bar before it
            // (a meter change on the clicked bar stays where it begins); before the leaf's first
            // bar they are the leaf's, and stand in its meter.
            var beforeMeter = measureIndex > runFirst ? list[measureIndex - 1] : clicked;

            int before = Clamp(counts.Before);
            int after = Clamp(counts.After);
            int atBeginning = Clamp(counts.AtBeginning);
            int atEnd = Clamp(counts.AtEnd);

            var added = new List<Measure>();
            // From the end of the piece towards its start, so each place is still found by
            // the bar it stands next to.
            if (atEnd > 0) InsertAfter(measures, insertLike, oldLast, oldLast, atEnd, added);
            if (after > 0) InsertAfter(measures, insertLike, clicked, clicked, after, added);
            if (before > 0) InsertBefore(measures, insertLike, clicked, beforeMeter, before, added);
            if (atBeginning > 0) InsertBefore(measures, insertLike, oldFirst, oldFirst, atBeginning, added);

            if (added.Count == 0) return 0;

            // Every new bar is the clicked bar's leaf's (D544).
            foreach (var bar in added) bar.SketchLeafId = clicked.SketchLeafId;

            // The leaf opens with its signatures still: the key, clef, time signature and tempo
            // markers at its old first bar move to its new first bar (the piece's, when the
            // leaf is the whole piece).
            var now = measures();
            var (newFirst, _) = LeafRun(now, now.IndexOf(clicked));
            if (!ReferenceEquals(now[newFirst], oldFirst)) MoveOpeningSignatures(composition, oldFirst, now[newFirst]);
            return added.Count;
        }

        /// <summary>
        /// The first and last index of the run of bars around <paramref name="index"/> that name
        /// the same sketch leaf as it (<see cref="Measure.SketchLeafId"/>): the leaf's bars,
        /// which stand together (D544).
        /// </summary>
        internal static (int First, int Last) LeafRun(IReadOnlyList<Measure> list, int index)
        {
            var leaf = list[index].SketchLeafId;
            int first = index, last = index;
            while (first > 0 && list[first - 1].SketchLeafId == leaf) first--;
            while (last + 1 < list.Count && list[last + 1].SketchLeafId == leaf) last++;
            return (first, last);
        }

        /// <summary>A count read from a box: below 0 is 0, above three digits is 999.</summary>
        public static int Clamp(int count) => Math.Clamp(count, 0, MaxCount);

        private static void InsertBefore(Func<List<Measure>> measures, Func<int, Measure, Measure> insertLike,
            Measure next, Measure meterOf, int count, List<Measure> added)
        {
            var list = measures();
            int index = list.IndexOf(next);
            if (index < 0) return;
            if (index > 0) UntieAcross(list[index - 1], next);
            Insert(insertLike, index, meterOf, count, added);
        }

        private static void InsertAfter(Func<List<Measure>> measures, Func<int, Measure, Measure> insertLike,
            Measure previous, Measure meterOf, int count, List<Measure> added)
        {
            var list = measures();
            int index = list.IndexOf(previous);
            if (index < 0) return;
            if (index + 1 < list.Count) UntieAcross(previous, list[index + 1]);
            Insert(insertLike, index + 1, meterOf, count, added);
        }

        private static void Insert(Func<int, Measure, Measure> insertLike, int index, Measure meterOf, int count, List<Measure> added)
        {
            for (int i = 0; i < count; i++)
                added.Add(insertLike(index, meterOf));
        }

        /// <summary>
        /// Unties every note, chord and chord note tied over the bar line between
        /// <paramref name="left"/> and <paramref name="right"/>, on every channel: the
        /// right side of what ends at the line, the left side of what begins there.
        /// </summary>
        internal static void UntieAcross(Measure left, Measure right)
        {
            UntieEnd(left);
            UntieStart(right);
        }

        /// <summary>Unties, on every channel, what is tied over the bar line at the end of <paramref name="measure"/>.</summary>
        internal static void UntieEnd(Measure measure)
        {
            foreach (var bar in measure.ChannelBars)
            {
                if (bar == null) continue;
                foreach (var evt in bar.Events)
                {
                    if (evt.StartTime + (evt.MetricChronons ?? 0UL) != measure.Duration) continue;
                    Untie(evt, TieFlags.Right);
                }
            }
        }

        /// <summary>Unties, on every channel, what is tied over the bar line at the start of <paramref name="measure"/>.</summary>
        internal static void UntieStart(Measure measure)
        {
            foreach (var bar in measure.ChannelBars)
            {
                if (bar == null) continue;
                foreach (var evt in bar.Events)
                {
                    if (evt.StartTime != 0) continue;
                    Untie(evt, TieFlags.Left);
                }
            }
        }

        private static void Untie(ChannelEvent evt, TieFlags side)
        {
            switch (evt)
            {
                case ZyNote note:
                    note.Tie &= ~side;
                    break;
                case ZyChord chord:
                    chord.Tie &= ~side;
                    foreach (var tone in chord.Notes) tone.Tie &= ~side;
                    break;
            }
        }

        /// <summary>
        /// The opening signatures — key, clef, time signature, tempo and style markers at the very
        /// start of the old first bar — move to the start of the new first bar.
        /// </summary>
        private static void MoveOpeningSignatures(Composition? composition, Measure oldFirst, Measure newFirst)
        {
            foreach (var oldBar in oldFirst.ChannelBars)
            {
                if (oldBar == null) continue;
                var opening = oldBar.Events
                    .Where(e => e.StartTime == 0 && e is ZyKeySignature or ZyClef or ZyTimeSignature or ZyTempoChange or ZyStyleChange)
                    .ToList();
                if (opening.Count == 0) continue;
                var newBar = newFirst.GetChannelBar(oldBar.ChannelIndex);
                if (newBar == null) continue;
                foreach (var marker in opening)
                {
                    oldBar.RemoveEvent(marker);
                    marker.MeasureNumber = newFirst.MeasureNumber;
                    marker.StartTime = 0;
                    newBar.AddEvent(marker, composition);
                }
            }
        }
    }
}
