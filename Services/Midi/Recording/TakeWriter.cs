using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Midi.Recording
{
    /// <summary>What a take does to the music already in the channel it is written to (rulings D317, D331).</summary>
    public enum TakeWriteMode
    {
        /// <summary>Each played note cuts only what it lands on. Nothing else is touched.</summary>
        Add = 0,

        /// <summary>The whole stretch played, silences included, is cleared first.</summary>
        Replace = 1,

        /// <summary>
        /// Everything in the channel from the take's first note onward is moved later
        /// by the length of the take, and the take is written into the room that opens.
        /// </summary>
        Push = 2,
    }

    /// <summary>
    /// Writes a quantized take into one voice channel.
    ///
    /// <para>ADD: each recorded note is added through the bar's own
    /// <see cref="ChannelBar.AddEvent"/>, which takes the note's span out of whatever
    /// already stands there — the same rule a note entered by mouse follows. Nothing
    /// outside the spans the recorded notes cover is touched.</para>
    ///
    /// <para>REPLACE: the whole stretch from the first recorded note's start to the last
    /// one's end is first cleared to artifacts, silences between the played notes
    /// included, and the take is then added into it.</para>
    ///
    /// <para>PUSH: the notes, chords and rests standing in the channel from the first
    /// recorded note's start onward are moved later by the take's length — a note that
    /// straddles that point is cut there and its later part moves — and the take is
    /// written into the room. The composition is not lengthened: what is moved past its
    /// end is dropped, and <see cref="Write(IReadOnlyList{Measure}, int, IReadOnlyList{TakeNote}, TakeWriteMode, out int)"/>
    /// reports how many events that was.</para>
    ///
    /// <para>In every mode no hole is left (D107): a bar is born filled, and adding an
    /// event only ever trims or splits what it overlaps. A note that crosses a bar line
    /// is written as tied segments, one per bar; a chord that crosses one is written as
    /// one chord per bar, which re-strikes at the bar line — a chord carries no tie.</para>
    ///
    /// <para>It touches measures and bars only, so it runs with no window (D78). The
    /// caller wraps it in an <c>UndoableEdit</c> to make the take one undo step.</para>
    /// </summary>
    public static class TakeWriter
    {
        /// <summary>
        /// Writes <paramref name="notes"/> to <paramref name="channel"/>. Returns the
        /// number of recorded notes and chords written; 0 when the channel is not a
        /// metric voice channel or nothing was written.
        /// </summary>
        public static int Write(IReadOnlyList<Measure> measures, int channel, IReadOnlyList<TakeNote> notes, TakeWriteMode mode)
            => Write(measures, channel, notes, mode, out _);

        /// <summary>
        /// Writes <paramref name="notes"/> to <paramref name="channel"/> and reports, in
        /// <paramref name="droppedPastEnd"/>, how many existing notes, chords and rests a
        /// PUSH moved wholly past the end of the last measure — those are gone.
        /// </summary>
        public static int Write(IReadOnlyList<Measure> measures, int channel, IReadOnlyList<TakeNote> notes,
            TakeWriteMode mode, out int droppedPastEnd)
        {
            droppedPastEnd = 0;
            if (measures == null || measures.Count == 0 || notes == null || notes.Count == 0) return 0;
            if (!IsRecordable(measures, channel)) return 0;

            ulong takeStart = notes[0].Start;
            ulong takeEnd = notes[notes.Count - 1].End;

            if (mode == TakeWriteMode.Replace)
                ClearToArtifacts(measures, channel, takeStart, takeEnd);
            else if (mode == TakeWriteMode.Push)
                droppedPastEnd = PushLater(measures, channel, takeStart, takeEnd - takeStart);

            int written = 0;
            foreach (var note in notes)
            {
                if (note.Tones.Count == 0 || note.End <= note.Start) continue;
                bool any = false;
                ForEachBarSegment(measures, channel, note.Start, note.End, (bar, relStart, length, isFirst, isLast) =>
                {
                    bar.AddEvent(note.Tones.Count == 1
                        ? NoteSegment(note.Tones[0], relStart, length, channel, isFirst, isLast)
                        : ChordSegment(note.Tones, relStart, length, channel, isFirst, isLast));
                    any = true;
                });
                if (any) written++;
            }
            return written;
        }

        /// <summary>
        /// True when <paramref name="channel"/> is a metric voice channel in these
        /// measures — the only kind a take is written to. An a-metric channel holds its
        /// own event types and is refused.
        /// </summary>
        public static bool IsRecordable(IReadOnlyList<Measure> measures, int channel)
        {
            if (measures == null || measures.Count == 0) return false;
            return measures[0].GetChannelBar(channel) is ChannelBar_Voice;
        }

        private static void ClearToArtifacts(IReadOnlyList<Measure> measures, int channel, ulong start, ulong end)
            => ForEachBarSegment(measures, channel, start, end,
                (bar, relStart, length, _, _) => bar.AddEvent(new ZyArtifact(relStart, length, channel)));

        // ── PUSH ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Moves the channel's notes, chords and rests from <paramref name="from"/>
        /// onward later by <paramref name="delta"/>. Artifacts are not moved — they are
        /// what fills an empty stretch, and the space the moved events leave is refilled
        /// with them. Returns how many events fell wholly past the end and were dropped.
        /// </summary>
        private static int PushLater(IReadOnlyList<Measure> measures, int channel, ulong from, ulong delta)
        {
            if (delta == 0) return 0;
            var last = measures[measures.Count - 1];
            ulong timelineEnd = last.StartTime + last.Duration;
            if (from >= timelineEnd) return 0;

            // 1. Lift out everything sounding or resting from the push point on.
            var lifted = new List<(ulong Start, ulong End, ChannelEvent Source, bool CutAtStart)>();
            foreach (var measure in measures)
            {
                if (measure.StartTime + measure.Duration <= from) continue;
                if (measure.GetChannelBar(channel) is not ChannelBar_Voice bar) continue;
                foreach (var evt in bar.Events)
                {
                    if (evt is not (ZyNote or ZyChord or ZyRest)) continue;
                    ulong length = evt.MetricChronons ?? 0;
                    if (length == 0) continue;
                    ulong start = measure.StartTime + evt.StartTime;
                    ulong end = start + length;
                    if (end <= from) continue;
                    lifted.Add((Math.Max(start, from), end, evt, start < from));
                }
            }
            if (lifted.Count == 0) return 0;

            // 2. Empty the channel from there to the end. An event straddling the push
            //    point keeps its earlier part: the bar trims it where the artifact begins.
            ClearToArtifacts(measures, channel, from, timelineEnd);

            // 3. Put each one back, later.
            int dropped = 0;
            foreach (var (start, end, source, cutAtStart) in lifted.OrderBy(l => l.Start))
            {
                ulong newStart = start + delta;
                ulong newEnd = Math.Min(end + delta, timelineEnd);
                if (newStart >= timelineEnd || newEnd <= newStart) { dropped++; continue; }
                bool cutAtEnd = end + delta > timelineEnd;

                ForEachBarSegment(measures, channel, newStart, newEnd, (bar, relStart, length, isFirst, isLast) =>
                {
                    // A tie the event carried survives only at an end that is still the
                    // event's own end; where it was cut, there is nothing to tie to.
                    var piece = PieceOf(source, relStart, length, channel,
                        tiedLeft: isFirst ? (!cutAtStart && HasTie(source, TieFlags.Left)) : true,
                        tiedRight: isLast ? (!cutAtEnd && HasTie(source, TieFlags.Right)) : true);
                    if (piece != null) bar.AddEvent(piece);
                });
            }
            return dropped;
        }

        private static bool HasTie(ChannelEvent evt, TieFlags flag)
            => (evt is ZyNote note && (note.Tie & flag) != 0)
               || (evt is ZyChord chord && (chord.Tie & flag) != 0);   // D386

        // A copy of an existing event standing at a new place in a bar, with a new length.
        private static ChannelEvent? PieceOf(ChannelEvent source, ulong relStart, ulong length, int channel,
            bool tiedLeft, bool tiedRight)
        {
            switch (source)
            {
                case ZyNote note:
                {
                    if (note.Clone() is not ZyNote copy) return null;
                    copy.Channel = channel;
                    copy.StartTime = relStart;
                    copy.MetricChronons = length;
                    var tie = TieFlags.None;
                    if (tiedLeft) tie |= TieFlags.Left;
                    if (tiedRight) tie |= TieFlags.Right;
                    copy.Tie = tie;
                    return copy;
                }
                case ZyChord chord:
                {
                    if (chord.Clone() is not ZyChord copy) return null;
                    copy.Channel = channel;
                    copy.StartTime = relStart;
                    copy.MetricChronons = length;
                    // D386: the chord keeps a tie only where it was not cut, as a note does.
                    var chordTie = TieFlags.None;
                    if (tiedLeft) chordTie |= TieFlags.Left;
                    if (tiedRight) chordTie |= TieFlags.Right;
                    copy.Tie = chordTie;
                    return copy;
                }
                case ZyRest rest:
                    return new ZyRest(relStart, length, channel, rest.SourceKind) { IsMuted = rest.IsMuted };
                default:
                    return null;
            }
        }

        // ── the take's own notes ─────────────────────────────────────────────

        private static ZyNote NoteSegment(TakeTone tone, ulong relStart, ulong length, int channel, bool isFirst, bool isLast)
        {
            var note = new ZyNote(relStart, length, tone.Pitch, tone.Velocity, channel);
            var tie = TieFlags.None;
            if (!isFirst) tie |= TieFlags.Left;
            if (!isLast) tie |= TieFlags.Right;
            if (tie != TieFlags.None)
                note.Tie = tie;
            return note;
        }

        private static ZyChord ChordSegment(IReadOnlyList<TakeTone> tones, ulong relStart, ulong length, int channel,
            bool isFirst = true, bool isLast = true)
        {
            var chord = new ZyChord { Channel = channel, StartTime = relStart, MetricChronons = length };
            // D386: a chord held across a bar line is tied, as a held note is.
            if (!isFirst) chord.Tie |= TieFlags.Left;
            if (!isLast) chord.Tie |= TieFlags.Right;
            foreach (var tone in tones)
                chord.AddNote(new ZyNote(relStart, length, tone.Pitch, tone.Velocity, channel));
            return chord;
        }

        // Walks [start, end) bar by bar on one channel, handing each bar the part of the
        // span that lies in it, in bar-relative chronons.
        private static void ForEachBarSegment(IReadOnlyList<Measure> measures, int channel, ulong start, ulong end,
            Action<ChannelBar, ulong, ulong, bool, bool> perBar)
        {
            if (end <= start) return;
            foreach (var measure in measures)
            {
                ulong measureStart = measure.StartTime;
                ulong measureEnd = measureStart + measure.Duration;
                if (measureEnd <= start) continue;
                if (measureStart >= end) break;

                var bar = measure.GetChannelBar(channel);
                if (bar is not ChannelBar_Voice) continue;

                ulong segStart = Math.Max(start, measureStart);
                ulong segEnd = Math.Min(end, measureEnd);
                if (segEnd <= segStart) continue;

                perBar(bar, segStart - measureStart, segEnd - segStart, segStart == start, segEnd == end);
            }
        }
    }
}
