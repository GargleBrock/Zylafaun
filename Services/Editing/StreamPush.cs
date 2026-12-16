using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Settings;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// THE STREAM — ruling D388, first and second amendments (2026-10-20). On the row
    /// staff a note's length is not confined to its bar: lengthening a note pushes
    /// everything after it later, shortening pulls everything after it earlier, a placed
    /// rest pushes, and the bar lines are derived from the meter — a note that crosses
    /// one is written as tied segments, a rest as rest segments. A change of time moves
    /// the OTHER staves' notes too by default, so the staves keep their alignment (Push
    /// All); Push moves one staff alone. And since D390 first amendment (2026-10-21) the
    /// keypad lane's third choice is here too: under OVERWRITE nothing moves at all — a
    /// note made shorter becomes the new value followed by an artifact holding the
    /// remainder (D390 twenty-first amendment, 2026-11-03; until then a note of the same
    /// pitch held it), a note made longer is written over what follows on its own
    /// channel, and a placed rest is written over what stands where it is placed.
    ///
    /// <para>Two layers. The SELECTION functions — <see cref="EventsAtOrAfter"/>,
    /// <see cref="EventsEndingAtOrBefore"/>, <see cref="RoomBefore"/> — are the piano
    /// roll's push arithmetic lifted out of <c>NoteChannelLane</c> (2026-10-21): which
    /// events move, in which order, and how far an earlier push may go. The lane applies
    /// the moves its own way, keeping its D107 back-fill and its D141 marks. The STREAM
    /// operations — <see cref="PushLater"/>, <see cref="PullEarlier"/>,
    /// <see cref="SetNoteLength"/>, <see cref="PlaceRest"/> — apply the moves to a plain
    /// measure list and re-bar as they go; they are what the engraved row staff runs. A
    /// tied chain is one note to them: it is collected whole, moved whole and written
    /// out again from its head, which keeps its identity (so a selection survives).</para>
    ///
    /// <para>Readings of mine in the stream operations, his to change: (1) the time a
    /// push opens on ANOTHER staff is written, since the engraver draws beats one after
    /// another and a hole would pull that staff out of line — as an ARTIFACT, not a rest,
    /// since 2026-11-03 (A1 amendment: time nobody wrote is an undefined span still to be
    /// filled; a rest is a silence written on purpose); (2) a note on another staff that
    /// is sounding across the point where time is inserted keeps its length, the artifact
    /// coming after it; (3) when time is REMOVED, a note sounding across
    /// the removed span is shortened by it and a note inside the span goes — the rule
    /// the piano roll's replace uses (D219); (4) a pull trims the bars it empties at the
    /// end, the row's bars being derived from its content.</para>
    /// </summary>
    public static class StreamPush
    {
        // ------------------------------------------------------------ selection (piano roll)

        /// <summary>
        /// Every event on the channels that starts at or after <paramref name="fromAbs"/>,
        /// LATEST FIRST, so that moving them later in this order never collides.
        /// </summary>
        public static List<ChannelEvent> EventsAtOrAfter(IEnumerable<Measure> measures, IEnumerable<int> channels, ulong fromAbs)
        {
            var found = new List<ChannelEvent>();
            var list = measures as IList<Measure> ?? measures.ToList();
            foreach (int ch in channels)
            {
                foreach (var m in list)
                {
                    var bar = m.GetChannelBar(ch);
                    if (bar == null) continue;
                    foreach (var evt in bar.Events)
                        if (evt.AbsoluteStartTime >= fromAbs) found.Add(evt);
                }
            }
            found.Sort((a, b) => b.AbsoluteStartTime.CompareTo(a.AbsoluteStartTime));
            return found;
        }

        /// <summary>
        /// Every event on the channels that ENDS at or before <paramref name="beforeAbs"/>,
        /// EARLIEST FIRST, so that moving them earlier in this order never collides.
        /// </summary>
        public static List<ChannelEvent> EventsEndingAtOrBefore(IEnumerable<Measure> measures, IEnumerable<int> channels, ulong beforeAbs)
        {
            var found = new List<ChannelEvent>();
            var list = measures as IList<Measure> ?? measures.ToList();
            foreach (int ch in channels)
            {
                foreach (var m in list)
                {
                    var bar = m.GetChannelBar(ch);
                    if (bar == null) continue;
                    foreach (var evt in bar.Events)
                    {
                        ulong end = evt.AbsoluteStartTime + (evt.MetricChronons ?? 0UL);
                        if (end <= beforeAbs) found.Add(evt);
                    }
                }
            }
            found.Sort((a, b) => a.AbsoluteStartTime.CompareTo(b.AbsoluteStartTime));
            return found;
        }

        /// <summary>
        /// How far the events may move earlier: <paramref name="delta"/>, or the room the
        /// earliest of them has before the start of the piece when that is less (his
        /// ruling of 2026-10-08: when the room runs out the growth is limited to it). With
        /// no events the whole <paramref name="delta"/> is free.
        /// </summary>
        public static ulong RoomBefore(IReadOnlyList<ChannelEvent> events, ulong delta)
        {
            if (events.Count == 0) return delta;
            ulong room = ulong.MaxValue;
            foreach (var evt in events) room = Math.Min(room, evt.AbsoluteStartTime);
            return Math.Min(delta, room);
        }

        // ------------------------------------------------------------ the stream (row staff)

        /// <summary>Every channel index that has a bar in any of the measures, ascending.</summary>
        public static List<int> ChannelsOf(IEnumerable<Measure> measures)
        {
            var set = new SortedSet<int>();
            foreach (var m in measures)
                for (int ch = 0; ch < m.ChannelCount; ch++)
                    if (m.GetChannelBar(ch) != null) set.Add(ch);
            return set.ToList();
        }

        /// <summary>
        /// Inserts <paramref name="delta"/> chronons of time at <paramref name="fromAbs"/> on
        /// each channel: every note or rest starting at or after that point moves later by
        /// <paramref name="delta"/>, re-barred, bars being added at the end as the stream
        /// needs them. A note sounding across the point stays. The time opened is written
        /// as an artifact on every channel but <paramref name="ownChannel"/>, whose opened
        /// time the caller fills (with the note it is lengthening, or the rest it is placing).
        /// </summary>
        public static void PushLater(IList<Measure> measures, IEnumerable<int> channels, ulong fromAbs, ulong delta,
            int? ownChannel = null, Func<Measure>? appendMeasure = null)
        {
            if (delta == 0 || measures.Count == 0) return;
            foreach (int ch in channels.Distinct().ToList())
            {
                var items = CollectItems(measures, ch);
                ulong? opened = null;
                foreach (var it in items)
                {
                    if (it.Start < fromAbs) continue;
                    it.NewStart = it.Start + delta;
                    if (opened == null || it.Start < opened.Value) opened = it.Start;
                }
                Rewrite(measures, ch, items, appendMeasure);
                if (opened is ulong at && ch != ownChannel)
                    WriteItem(measures, ch, Artifact(delta, ch), at, delta, appendMeasure);
            }
        }

        /// <summary>
        /// Removes the <paramref name="delta"/> chronons of time ending at
        /// <paramref name="atAbs"/> on each channel: every note or rest starting at or after
        /// that point moves earlier by <paramref name="delta"/>; a note or rest inside the
        /// removed span goes; one sounding across either edge of it is shortened by the
        /// overlap. Bars emptied at the end are dropped. Nothing moves before the start of
        /// the piece: a span reaching past it is cut to what lies after.
        /// </summary>
        public static void PullEarlier(IList<Measure> measures, IEnumerable<int> channels, ulong atAbs, ulong delta)
        {
            if (delta == 0 || measures.Count == 0) return;
            ulong b = atAbs;
            ulong a = atAbs >= delta ? atAbs - delta : 0UL;
            delta = b - a;
            if (delta == 0) return;

            foreach (int ch in channels.Distinct().ToList())
            {
                var items = CollectItems(measures, ch);
                foreach (var it in items)
                {
                    ulong s = it.Start;
                    ulong e = it.Start + it.Length;
                    if (it.Length == 0)
                    {
                        // A durationless marker: carried with what follows, or set at the seam.
                        if (s >= b) it.NewStart = s - delta;
                        else if (s > a) it.NewStart = a;
                        continue;
                    }
                    if (e <= a) continue;
                    if (s >= b) it.NewStart = s - delta;
                    else if (s >= a && e <= b) it.Removed = true;
                    else if (s < a && e > b) it.NewLength = it.Length - delta;
                    else if (s < a) it.NewLength = a - s;
                    else { it.NewStart = a; it.NewLength = e - b; }
                }
                Rewrite(measures, ch, items, null);
            }
            TrimEmptyTrailingMeasures(measures);
        }

        /// <summary>
        /// Gives the note — its whole tied chain — the length <paramref name="newTotal"/>
        /// in chronons, by the keypad lane's <paramref name="mode"/>. Under PUSH and PUSH
        /// ALL the stream moves: longer, what follows its old end moves later by the growth
        /// (<see cref="PushLater"/>), on every channel (Push All) or on the note's own
        /// alone (Push), and the note is written out again across the bar lines it now
        /// crosses; shorter, the time it gives up is removed (<see cref="PullEarlier"/>),
        /// so what follows moves earlier. Under OVERWRITE nothing moves: shorter, the note
        /// becomes the new value and an artifact takes the remainder (D390 twenty-first
        /// amendment); longer,
        /// the growth is written over what follows on the note's own channel — shortened
        /// from the front, consumed where covered whole (the piano roll's rule, D269).
        /// Returns the chain's head, which keeps its identity, or null when nothing was
        /// done — the note is not in the measures, or the length is already what was asked for.
        /// </summary>
        public static ZyNote? SetNoteLength(IList<Measure> measures, ZyNote note, ulong newTotal, LengthenMode mode,
            Func<Measure>? appendMeasure = null, bool overrideRules = false)
            => FullBars(measures, () => SetLengthCore(measures, note, newTotal, mode, appendMeasure, overrideRules) as ZyNote);

        /// <summary>
        /// Gives a selected REST or ARTIFACT the length <paramref name="newTotal"/> as a rest
        /// (D390 twenty-second amendment, 2026-11-03, his report: "I can select neither rests
        /// nor artifacts"): a rest key fills an artifact on purpose, so an artifact becomes a
        /// rest. By <paramref name="mode"/> as a note's length is set: under Push and Push All
        /// what follows moves later or earlier; under Overwrite nothing moves — shorter, an
        /// artifact takes the remainder; longer, what follows is written over, refused when
        /// that would take a pitch class's only note out of the row unless
        /// <paramref name="overrideRules"/>. With <paramref name="asArtifact"/> it is made an
        /// ARTIFACT of that length instead (D390 twenty-third amendment, an artifact key): time
        /// handed back to the system to fill; one left after the last note or rest is the
        /// filler at the end of the last bar like any other. Returns the rest, which keeps its
        /// identity, or null when nothing was done.
        /// </summary>
        public static ZyRest? SetRestLength(IList<Measure> measures, ZyRest rest, ulong newTotal, LengthenMode mode,
            Func<Measure>? appendMeasure = null, bool overrideRules = false, bool asArtifact = false)
        {
            if (rest == null || newTotal == 0 || measures.Count == 0) return null;
            var item = CollectItems(measures, rest.Channel).FirstOrDefault(i => i.Segments.Contains(rest));
            if (item == null) return null;
            bool wasArtifact = IsArtifact(rest);
            if (item.Length == newTotal && wasArtifact == asArtifact) return null;
            if (mode == LengthenMode.Overwrite && newTotal > item.Length && !overrideRules
                && PitchClassLostByOverwrite(measures, rest.Channel, item.Start + item.Length, item.Start + newTotal) != null)
                return null;
            // Made a rest before the padding is stripped, so the end-of-bar filler can be
            // selected and changed too; made an artifact, when asked, once its length is set.
            rest.SourceKind = EventSourceKind.User;
            return FullBars(measures, () =>
            {
                var head = item.Length == newTotal ? rest
                    : SetLengthCore(measures, rest, newTotal, mode, appendMeasure, overrideRules: true) as ZyRest;
                if (head != null && asArtifact) head.SourceKind = EventSourceKind.Artifact;
                return head;
            });
        }

        /// <summary>
        /// Turns a selected REST or ARTIFACT into a NOTE of the length
        /// <paramref name="newTotal"/> (D390 twenty-fourth amendment, 2026-11-04, his words:
        /// "once a rest or artifact has been placed, and it is selected. It cannot now be
        /// converted back to a note from a keypad, which should be possible. The user should
        /// always have the right to do what they want with the music"). The note repeats the
        /// pitch of the note before it in the stream — of the note after it when none comes
        /// before; middle C on a staff with no notes — so the row loses no pitch class. The
        /// length is set by <paramref name="mode"/> as a rest's is (<see cref="SetRestLength"/>),
        /// and the rule check is the same. Returns the new note, or null when nothing was done.
        /// </summary>
        public static ZyNote? RestToNote(IList<Measure> measures, ZyRest rest, ulong newTotal, LengthenMode mode,
            Func<Measure>? appendMeasure = null, bool overrideRules = false)
        {
            if (rest == null || newTotal == 0 || measures.Count == 0) return null;
            int ch = rest.Channel;
            var items = CollectItems(measures, ch);
            int index = items.FindIndex(i => i.Segments.Contains(rest));
            if (index < 0) return null;
            var item = items[index];
            if (mode == LengthenMode.Overwrite && newTotal > item.Length && !overrideRules
                && PitchClassLostByOverwrite(measures, ch, item.Start + item.Length, item.Start + newTotal) != null)
                return null;
            var model = PitchModelFor(items, index);

            rest.SourceKind = EventSourceKind.User;   // not stripped as filler before it is changed
            return FullBars(measures, () =>
            {
                if (item.Length != newTotal
                    && SetLengthCore(measures, rest, newTotal, mode, appendMeasure, overrideRules: true) == null)
                    return null;
                var standing = CollectItems(measures, ch).FirstOrDefault(i => i.Segments.Contains(rest));
                if (standing == null) return null;
                RemoveSegments(standing);
                var note = new ZyNote(0UL, Math.Max(1UL, standing.Length), model?.MidiNoteNum ?? 60, model?.Velocity ?? 80, ch, EventSourceKind.User)
                {
                    Accidental = model?.Accidental ?? default,
                    IsSpellingManual = model?.IsSpellingManual ?? false,
                    AlteredByUser = true
                };
                WriteItem(measures, ch, note, standing.Start, standing.Length, appendMeasure);
                return note;
            });
        }

        // The note whose pitch a rest turned into a note repeats: the nearest note before it in
        // the stream, else the nearest after it; null on a staff with no notes.
        private static ZyNote? PitchModelFor(List<Item> items, int index)
        {
            for (int i = index - 1; i >= 0; i--)
                if (items[i].Head is ZyNote before) return before;
            for (int i = index + 1; i < items.Count; i++)
                if (items[i].Head is ZyNote after) return after;
            return null;
        }

        /// <summary>
        /// Deletes a selected REST or ARTIFACT (D390 twenty-second amendment) by
        /// <paramref name="mode"/>: under Push and Push All its time is removed and what follows
        /// closes up, on its channel or on every channel; under Overwrite nothing moves — a rest
        /// becomes an artifact, time nobody wrote, and an artifact is left as it is. False when
        /// nothing changed: an artifact under Overwrite, or the end-of-bar filler, which has
        /// nothing after it to close up.
        /// </summary>
        public static bool DeleteRest(IList<Measure> measures, ZyRest rest, LengthenMode mode)
        {
            if (rest == null || measures.Count == 0) return false;
            if (mode == LengthenMode.Overwrite)
            {
                if (IsArtifact(rest)) return false;
                rest.SourceKind = EventSourceKind.Artifact;
                return FullBars(measures, () => true);
            }
            return FullBars(measures, () =>
            {
                var item = CollectItems(measures, rest.Channel).FirstOrDefault(i => i.Segments.Contains(rest));
                if (item == null || item.Length == 0) return false;
                var channels = mode == LengthenMode.PushAll ? ChannelsOf(measures) : new List<int> { rest.Channel };
                if (!channels.Contains(rest.Channel)) channels.Add(rest.Channel);
                RemoveSegments(item);
                PullEarlier(measures, channels, item.Start + item.Length, item.Length);
                return true;
            });
        }

        // A note's (its whole tied chain's) or a rest's length, by the mode; the head returned.
        private static ChannelEvent? SetLengthCore(IList<Measure> measures, ChannelEvent note, ulong newTotal, LengthenMode mode,
            Func<Measure>? appendMeasure, bool overrideRules)
        {
            if (note == null || newTotal == 0 || measures.Count == 0) return null;
            int ch = note.Channel;
            var item = CollectItems(measures, ch).FirstOrDefault(i => i.Segments.Contains(note));
            if (item == null) return null;
            ulong oldTotal = item.Length;
            if (oldTotal == newTotal) return null;
            ulong oldEnd = item.Start + oldTotal;

            if (mode == LengthenMode.Overwrite)
            {
                if (newTotal < oldTotal)
                {
                    // D390 twenty-first amendment (2026-11-03), retiring the first amendment's
                    // remainder note: "If I am in overwrite mode and I select a quarter note
                    // and change it to an eighth note, it decomposes into two eighths rather
                    // than creating a single eighth note and leaving a remainder as an
                    // artifact, which is what it should do." Splitting into notes of the
                    // pitch is Decompose's.
                    RemoveSegments(item);
                    WriteItem(measures, ch, item.Head, item.Start, newTotal, appendMeasure);
                    WriteItem(measures, ch, Artifact(oldTotal - newTotal, ch), item.Start + newTotal, oldTotal - newTotal, appendMeasure);
                }
                else
                {
                    // D390 ninth amendment: refused when the growth would consume a pitch
                    // class's only note.
                    if (!overrideRules && PitchClassLostByOverwrite(measures, ch, oldEnd, item.Start + newTotal) != null) return null;
                    ClearSpan(measures, ch, oldEnd, item.Start + newTotal);
                    RemoveSegments(item);
                    WriteItem(measures, ch, item.Head, item.Start, newTotal, appendMeasure);
                }
                return item.Head;
            }

            var channels = mode == LengthenMode.PushAll ? ChannelsOf(measures) : new List<int> { ch };
            if (!channels.Contains(ch)) channels.Add(ch);

            if (newTotal > oldTotal)
            {
                PushLater(measures, channels, oldEnd, newTotal - oldTotal, ch, appendMeasure);
                RemoveSegments(item);
                WriteItem(measures, ch, item.Head, item.Start, newTotal, appendMeasure);
            }
            else
            {
                // The note itself is the event sounding across the removed span, so the
                // same pass shortens it and pulls what follows.
                PullEarlier(measures, channels, oldEnd, oldTotal - newTotal);
            }
            return item.Head;
        }

        /// <summary>
        /// Inserts a note of <paramref name="length"/> chronons at <paramref name="before"/>'s
        /// pitch, directly before it (D390 fourth and fifth amendments: "it should add a
        /// quarter note in front of the existing quarter note"; "the selected note's pitch,
        /// repeated"). Under PUSH and PUSH ALL the time is opened at the selected note's
        /// start (<see cref="PushLater"/>) on its channel alone or on every channel, so the
        /// selected note and all after it move later by the length; under OVERWRITE the new
        /// note is written over what stands there, nothing moving. Returns the new note, or
        /// null when <paramref name="before"/> is not in the measures.
        /// </summary>
        public static ZyNote? InsertNote(IList<Measure> measures, ZyNote before, ulong length, LengthenMode mode,
            Func<Measure>? appendMeasure = null, bool overrideRules = false)
            => FullBars(measures, () => InsertNoteCore(measures, before, length, mode, appendMeasure, overrideRules));

        private static ZyNote? InsertNoteCore(IList<Measure> measures, ZyNote before, ulong length, LengthenMode mode,
            Func<Measure>? appendMeasure, bool overrideRules)
        {
            if (before == null || length == 0 || measures.Count == 0) return null;
            int ch = before.Channel;
            var item = CollectItems(measures, ch).FirstOrDefault(i => i.Segments.Contains(before));
            if (item == null) return null;
            ulong at = item.Start;

            if (mode == LengthenMode.Overwrite)
            {
                // D390 ninth amendment: the new note repeats the selected pitch class, so the
                // selected note may be consumed, but no other class's only note.
                if (!overrideRules && PitchClassLostByOverwrite(measures, ch, at, at + length, before.MidiNoteNum % 12) != null) return null;
                ClearSpan(measures, ch, at, at + length);
            }
            else
            {
                var channels = mode == LengthenMode.PushAll ? ChannelsOf(measures) : new List<int> { ch };
                if (!channels.Contains(ch)) channels.Add(ch);
                PushLater(measures, channels, at, length, ch, appendMeasure);
            }
            var inserted = SegmentOf((ZyNote)item.Head);
            WriteItem(measures, ch, inserted, at, length, appendMeasure);
            return inserted;
        }

        /// <summary>
        /// Decomposes the note — its whole tied chain — into as many notes of
        /// <paramref name="unit"/> chronons as fit, of its own pitch, and a note of the
        /// remainder when one is left (D390 tenth amendment: "the note is decomposed into as
        /// many notes of the selected length as it can"). The note's total length stands and
        /// nothing moves; the head keeps its identity as the first piece. Null, nothing
        /// changed, when the note is not in the measures or the unit is not shorter than it.
        /// </summary>
        public static ZyNote? Decompose(IList<Measure> measures, ZyNote note, ulong unit, Func<Measure>? appendMeasure = null)
            => FullBars(measures, () => DecomposeCore(measures, note, unit, appendMeasure));

        private static ZyNote? DecomposeCore(IList<Measure> measures, ZyNote note, ulong unit, Func<Measure>? appendMeasure)
        {
            if (note == null || unit == 0 || measures.Count == 0) return null;
            int ch = note.Channel;
            var item = CollectItems(measures, ch).FirstOrDefault(i => i.Segments.Contains(note));
            if (item == null || unit >= item.Length) return null;

            RemoveSegments(item);
            var head = (ZyNote)item.Head;
            ulong at = item.Start, end = item.Start + item.Length;
            bool first = true;
            while (at < end)
            {
                ulong length = Math.Min(unit, end - at);
                WriteItem(measures, ch, first ? head : SegmentOf(head), at, length, appendMeasure);
                first = false;
                at += length;
            }
            return head;
        }

        /// <summary>
        /// Deletes the note — its whole tied chain — by the lane's <paramref name="mode"/>
        /// (D390 fifth amendment: Delete follows the list). Under PUSH and PUSH ALL its time
        /// is removed (<see cref="PullEarlier"/>) and what follows closes up, on its channel
        /// alone or on every channel; under OVERWRITE an artifact of its length stands in
        /// its place (A1 amendment, 2026-11-03: not a rest — nobody wrote that silence) and
        /// nothing moves. False when the note is not in the measures.
        /// </summary>
        public static bool DeleteNote(IList<Measure> measures, ZyNote note, LengthenMode mode,
            Func<Measure>? appendMeasure = null, bool overrideRules = false)
        {
            // D390 eighth amendment: a pitch class's only note is refused; a repercussion
            // goes. The eleventh amendment's rule box may override the refusal.
            if (!overrideRules && !IsRepercussion(measures, note)) return false;
            return FullBars(measures, () => DeleteNoteCore(measures, note, mode, appendMeasure));
        }

        /// <summary>
        /// True when the note is a SEQUENTIAL REPERCUSSION of its pitch class — the note
        /// just before it or just after it in the stream, rests and artifacts passed over, has the same
        /// pitch class in any octave — which is the one kind of row note that may be deleted
        /// (D390 eighth amendment, his words: "Delete should refuse to remove a pitch's only
        /// note. Sequential repercussions (only) of a pitch class can be deleted and added
        /// freely"). A tied chain is one note here. False for a note not in the measures.
        /// </summary>
        public static bool IsRepercussion(IList<Measure> measures, ZyNote note)
        {
            if (note == null || measures.Count == 0) return false;
            var items = CollectItems(measures, note.Channel);
            int index = items.FindIndex(i => i.Segments.Contains(note));
            if (index < 0) return false;
            int pitchClass = note.MidiNoteNum % 12;
            for (int i = index - 1; i >= 0; i--)
                if (items[i].Head is ZyNote before) return before.MidiNoteNum % 12 == pitchClass || After();
            return After();

            bool After()
            {
                for (int i = index + 1; i < items.Count; i++)
                    if (items[i].Head is ZyNote after) return after.MidiNoteNum % 12 == pitchClass;
                return false;
            }
        }

        /// <summary>
        /// Under OVERWRITE, the first note that writing over [<paramref name="a"/>,
        /// <paramref name="b"/>) on the channel would consume whole and that is not a
        /// sequential repercussion surviving the edit — no note of its pitch class, in the
        /// unbroken run of that class around it (rests and artifacts passed over), is left standing — or
        /// null when the edit consumes only repercussions (D390 ninth amendment: "Overwrite
        /// must refuse that"; thirteenth amendment: the test is Delete's, so a pitch class
        /// stated elsewhere in the stream does not license writing over it, however many
        /// repetitions the sequence holds). A note of <paramref name="addedPitchClass"/>
        /// counts as surviving, since an inserted note repeats the selected pitch in its
        /// place. A note the span only shortens is kept and loses nothing. Two repercussions
        /// consumed together lose their run, and are refused.
        /// </summary>
        public static ZyNote? PitchClassLostByOverwrite(IList<Measure> measures, int channel, ulong a, ulong b, int? addedPitchClass = null)
        {
            if (b <= a || measures.Count == 0) return null;
            var notes = CollectItems(measures, channel).Where(i => i.Head is ZyNote).ToList();
            var consumed = notes.Select(i => i.Length > 0 && i.Start >= a && i.Start + i.Length <= b).ToArray();
            int PitchClass(int k) => ((ZyNote)notes[k].Head).MidiNoteNum % 12;
            for (int k = 0; k < notes.Count; k++)
            {
                if (!consumed[k]) continue;
                int pitchClass = PitchClass(k);
                if (addedPitchClass == pitchClass) continue;
                bool survives = false;
                for (int j = k - 1; j >= 0 && PitchClass(j) == pitchClass && !survives; j--) survives = !consumed[j];
                for (int j = k + 1; j < notes.Count && PitchClass(j) == pitchClass && !survives; j++) survives = !consumed[j];
                if (!survives) return (ZyNote)notes[k].Head;
            }
            return null;
        }

        /// <summary>The note an Overwrite lengthening of <paramref name="note"/> — a note, or a rest (D390 twenty-second amendment) — to <paramref name="newTotal"/> chronons would take out of the row, or null.</summary>
        public static ZyNote? OverwriteLengthWouldLose(IList<Measure> measures, ChannelEvent note, ulong newTotal)
        {
            if (note == null || measures.Count == 0) return null;
            var item = CollectItems(measures, note.Channel).FirstOrDefault(i => i.Segments.Contains(note));
            if (item == null || newTotal <= item.Length) return null;
            return PitchClassLostByOverwrite(measures, note.Channel, item.Start + item.Length, item.Start + newTotal);
        }

        /// <summary>The note an Overwrite rest of <paramref name="length"/> chronons at <paramref name="atAbs"/> would take out of the row, or null.</summary>
        public static ZyNote? OverwriteRestWouldLose(IList<Measure> measures, int channel, ulong atAbs, ulong length)
            => PitchClassLostByOverwrite(measures, channel, atAbs, atAbs + length);

        /// <summary>
        /// The note an Overwrite insertion of <paramref name="length"/> chronons before
        /// <paramref name="before"/> would take out of the row, or null. The new note repeats
        /// the selected pitch class, so that class is never the one lost.
        /// </summary>
        public static ZyNote? OverwriteInsertWouldLose(IList<Measure> measures, ZyNote before, ulong length)
        {
            if (before == null || measures.Count == 0) return null;
            var item = CollectItems(measures, before.Channel).FirstOrDefault(i => i.Segments.Contains(before));
            if (item == null) return null;
            return PitchClassLostByOverwrite(measures, before.Channel, item.Start, item.Start + length, before.MidiNoteNum % 12);
        }

        private static bool DeleteNoteCore(IList<Measure> measures, ZyNote note, LengthenMode mode,
            Func<Measure>? appendMeasure)
        {
            if (note == null || measures.Count == 0) return false;
            int ch = note.Channel;
            var item = CollectItems(measures, ch).FirstOrDefault(i => i.Segments.Contains(note));
            if (item == null) return false;

            RemoveSegments(item);
            if (mode == LengthenMode.Overwrite)
            {
                if (item.Length > 0)
                    WriteItem(measures, ch, Artifact(item.Length, ch), item.Start, item.Length, appendMeasure);
                return true;
            }

            var channels = mode == LengthenMode.PushAll ? ChannelsOf(measures) : new List<int> { ch };
            if (!channels.Contains(ch)) channels.Add(ch);
            PullEarlier(measures, channels, item.Start + item.Length, item.Length);
            return true;
        }

        /// <summary>
        /// Places a rest of <paramref name="length"/> chronons at <paramref name="atAbs"/>
        /// on the channel, by the keypad lane's <paramref name="mode"/>. Under PUSH and PUSH
        /// ALL the point is between two of its notes, or before the first, or after the last,
        /// and what follows moves later on this channel alone or on every channel. Under
        /// OVERWRITE the rest is written over what stands there: a note it covers whole
        /// goes, one it overlaps is shortened, nothing moves. Returns the rest's first segment
        /// — or null, nothing changed, when under Overwrite it would consume a pitch class's
        /// only note (D390 ninth amendment).
        /// </summary>
        public static ZyRest? PlaceRest(IList<Measure> measures, int channel, ulong atAbs, ulong length, LengthenMode mode,
            Func<Measure>? appendMeasure = null, bool overrideRules = false, bool artifact = false)
            => FullBars(measures, () => PlaceRestCore(measures, channel, atAbs, length, mode, appendMeasure, overrideRules, artifact));

        // With artifact, what is placed is an ARTIFACT (D390 twenty-third amendment,
        // 2026-11-04: "The user can insert an artifact to indicate to the system that can fill
        // the artifact"), in every other way as a rest is placed.
        private static ZyRest? PlaceRestCore(IList<Measure> measures, int channel, ulong atAbs, ulong length, LengthenMode mode,
            Func<Measure>? appendMeasure, bool overrideRules, bool artifact)
        {
            if (mode == LengthenMode.Overwrite)
            {
                // D390 ninth amendment: refused when the rest would consume a pitch class's
                // only note. Null then, and nothing is changed.
                if (!overrideRules && PitchClassLostByOverwrite(measures, channel, atAbs, atAbs + length) != null) return null;
                ClearSpan(measures, channel, atAbs, atAbs + length);
            }
            else
            {
                var channels = mode == LengthenMode.PushAll ? ChannelsOf(measures) : new List<int> { channel };
                if (!channels.Contains(channel)) channels.Add(channel);
                PushLater(measures, channels, atAbs, length, channel, appendMeasure);
            }
            var rest = artifact ? Artifact(length, channel) : new ZyRest(0UL, length, channel);
            WriteItem(measures, channel, rest, atAbs, length, appendMeasure);
            return rest;
        }

        /// <summary>
        /// Empties [<paramref name="a"/>, <paramref name="b"/>) on one channel for arriving
        /// material, by the piano roll's replace rule (D219, D269 Overwrite): an event the
        /// span covers whole goes; one the span overlaps at its end is shortened to end at
        /// <paramref name="a"/>, the part beyond being lost even when it ran past
        /// <paramref name="b"/>; one the span overlaps at its start keeps the part after
        /// <paramref name="b"/>, moved there. Nothing else moves.
        /// </summary>
        private static void ClearSpan(IList<Measure> measures, int channel, ulong a, ulong b)
        {
            if (b <= a || measures.Count == 0) return;
            var items = CollectItems(measures, channel);
            foreach (var it in items)
            {
                ulong s = it.Start;
                ulong e = it.Start + it.Length;
                if (it.Length == 0)
                {
                    if (s >= a && s < b) it.NewStart = b;
                    continue;
                }
                if (e <= a || s >= b) continue;
                if (s >= a && e <= b) it.Removed = true;
                else if (s < a) it.NewLength = a - s;
                else { it.NewStart = b; it.NewLength = e - b; }
            }
            Rewrite(measures, channel, items, null);
        }

        // ------------------------------------------------------------ full bars

        /// <summary>
        /// Runs one row edit on bars that are kept FULL (his order 2026-10-22: "All
        /// measures must be filled with the number of beats specified by their time
        /// signature"). The padding the last edit wrote is stripped first, so the edit moves
        /// only the material; afterwards the padding is stripped again — an artifact the edit
        /// itself left after the last note or rest is padding like any other — the bars the
        /// edit emptied at the end are dropped, and every channel bar is padded to its meter
        /// again.
        /// </summary>
        private static T FullBars<T>(IList<Measure> measures, Func<T> edit)
        {
            if (measures.Count == 0) return edit();
            StripPadding(measures);
            try { return edit(); }
            finally
            {
                StripPadding(measures);
                TrimEmptyTrailingMeasures(measures);
                FillBars(measures);
            }
        }

        /// <summary>
        /// Fills every channel bar to its meter: the time after the channel's last event in
        /// each bar — the whole bar when it has none — is written as ARTIFACTS (rests of kind
        /// <see cref="EventSourceKind.Artifact"/>): time nobody wrote, which the system is
        /// free to fill (A1 amendment, 2026-11-03). Padding is written at the END of a bar
        /// only; the stream never opens a gap elsewhere.
        /// </summary>
        public static void FillBars(IList<Measure> measures)
        {
            foreach (int ch in ChannelsOf(measures))
            {
                foreach (var m in measures)
                {
                    if (m.Duration == 0) continue;
                    ulong end = m.StartTime;
                    var bar = m.GetChannelBar(ch);
                    if (bar != null)
                        foreach (var evt in bar.Events)
                        {
                            ulong e = evt.AbsoluteStartTime + (evt.MetricChronons ?? 0UL);
                            if (e > end) end = e;
                        }
                    if (end >= m.EndTime) continue;
                    ulong gap = m.EndTime - end;
                    WriteItem(measures, ch, Artifact(gap, ch), end, gap, null);
                }
            }
        }

        /// <summary>
        /// Removes the padding <see cref="FillBars"/> wrote, leaving the material alone. The
        /// padding of a channel is its artifacts that stand after its last note or rest;
        /// an artifact standing BEFORE a note or rest is an edit's own (a note deleted under
        /// Overwrite, time a push opened on another staff) and is kept, moving with the
        /// material as a rest would.
        /// </summary>
        public static void StripPadding(IList<Measure> measures)
        {
            foreach (int ch in ChannelsOf(measures))
            {
                var events = new List<(ChannelEvent Evt, ulong Abs)>();
                foreach (var m in measures)
                    if (m.GetChannelBar(ch) is { } bar)
                        foreach (var evt in bar.Events) events.Add((evt, evt.AbsoluteStartTime));
                ulong materialEnd = 0;
                foreach (var (evt, abs) in events)
                    if (!IsArtifact(evt)) materialEnd = Math.Max(materialEnd, abs + (evt.MetricChronons ?? 0UL));
                foreach (var (evt, abs) in events)
                    if (IsArtifact(evt) && abs >= materialEnd) evt.OwningBar?.RemoveEvent(evt);
            }
        }

        /// <summary>
        /// True for an ARTIFACT: a rest of kind <see cref="EventSourceKind.Artifact"/>, time
        /// nobody wrote — the padding <see cref="FillBars"/> writes, and the time an edit
        /// leaves unwritten. A rest the user placed is not one.
        /// </summary>
        public static bool IsArtifact(ChannelEvent evt) => evt is ZyRest r && r.SourceKind == EventSourceKind.Artifact;

        private static ZyRest Artifact(ulong length, int channel) => new(0UL, length, channel, EventSourceKind.Artifact);

        /// <summary>The segments of the tied chain the note belongs to, in order — just the note when it is not tied.</summary>
        public static List<ZyNote> TiedChain(IList<Measure> measures, ZyNote note)
        {
            var item = CollectItems(measures, note.Channel).FirstOrDefault(i => i.Segments.Contains(note));
            return item == null ? new List<ZyNote> { note } : item.Segments.OfType<ZyNote>().ToList();
        }

        /// <summary>The absolute start and the summed length of the note's tied chain. False when the note is not in the measures.</summary>
        public static bool TryChainSpan(IList<Measure> measures, ZyNote note, out ulong start, out ulong length)
        {
            var item = CollectItems(measures, note.Channel).FirstOrDefault(i => i.Segments.Contains(note));
            if (item == null) { start = 0; length = 0; return false; }
            start = item.Start;
            length = item.Length;
            return true;
        }

        /// <summary>
        /// How a span of <paramref name="length"/> chronons standing <paramref name="positionInBar"/>
        /// into its bar is written: one value when the whole span is a written value that may
        /// start there — a plain value or a tuplet member anywhere, a dotted value where its
        /// smallest dot's unit falls (so a dotted quarter stands whole on the "and" of a beat and
        /// on the second beat of 6/8) — otherwise the largest plain value that fits and starts
        /// on its own grid, and so on down to the 64th. Five eighths from the beat are a half and
        /// an eighth; from the off-beat eighth, an eighth and then a half. A remainder finer than
        /// a 64th, or off every grid, is handed over as it stands for the engraver to approximate.
        /// </summary>
        public static List<ulong> GlyphPieces(ulong positionInBar, ulong length)
        {
            var result = new List<ulong>();
            ulong pos = positionInBar, rem = length;
            while (rem > 0)
            {
                ulong g = GlyphAt(pos, rem);
                result.Add(g);
                pos += g;
                rem -= g;
            }
            return result;
        }

        // ------------------------------------------------------------ the pieces

        private static ulong GlyphAt(ulong pos, ulong rem)
        {
            if (Duration.TryFromChronon((Chronon)rem, out var exact))
            {
                var ml = exact.Metric;
                if (ml.TupletDivisor > 1 || ml.Dots == 0) return rem;
                ulong unit = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)Math.Max(1, ml.BaseNote);
                for (int d = 0; d < ml.Dots; d++) unit /= 2;
                if (unit > 0 && pos % unit == 0) return rem;
            }
            for (ulong v = ChrononTime.CHRONONS_PER_WHOLE_NOTE; v >= ChrononTime.CHRONONS_PER_64TH_NOTE; v /= 2)
                if (v <= rem && pos % v == 0) return v;
            return rem;
        }

        // The bar-and-glyph pieces of a span: never across a bar line, and within a bar as
        // GlyphPieces says. Bars are appended as the span needs them.
        private static List<(ulong Start, ulong Length)> Pieces(IList<Measure> measures, ulong absStart, ulong length, Func<Measure>? appendMeasure)
        {
            var pieces = new List<(ulong, ulong)>();
            ulong pos = absStart, remaining = length;
            if (remaining == 0) { pieces.Add((pos, 0UL)); return pieces; }
            while (remaining > 0)
            {
                var m = MeasureAt(measures, pos, appendMeasure);
                if (m == null || m.EndTime <= pos) { pieces.Add((pos, remaining)); break; }
                ulong slice = Math.Min(remaining, m.EndTime - pos);
                foreach (ulong g in GlyphPieces(pos - m.StartTime, slice))
                {
                    pieces.Add((pos, g));
                    pos += g;
                }
                remaining -= slice;
            }
            return pieces;
        }

        // ------------------------------------------------------------ the items

        // One logical event of the stream: a note with every segment of its tied chain, a
        // rest, or anything else on the channel, with its span before the edit and after.
        private sealed class Item
        {
            public Item(ChannelEvent head, ulong start, ulong length)
            {
                Head = head;
                Start = start;
                Length = length;
                NewStart = start;
                NewLength = length;
                Segments = new List<ChannelEvent> { head };
            }

            public ChannelEvent Head { get; }
            public List<ChannelEvent> Segments { get; }
            public ulong Start { get; }
            public ulong Length { get; set; }
            public ulong NewStart { get; set; }
            public ulong NewLength { get; set; }
            public bool Removed { get; set; }
            public bool Changed => Removed || NewStart != Start || NewLength != Length;
        }

        private static bool HasTie(ZyNote n, TieFlags flag) => (n.Tie & flag) != 0;

        // The channel's events as logical items in time order, spans captured before anything
        // moves (an event's absolute time is read through its bar and goes stale once removed).
        private static List<Item> CollectItems(IList<Measure> measures, int channel)
        {
            var events = new List<(ChannelEvent Evt, ulong Abs)>();
            foreach (var m in measures)
            {
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var evt in bar.Events) events.Add((evt, evt.AbsoluteStartTime));
            }
            // OrderBy is stable: events sharing an onset keep their bar order.
            events = events.OrderBy(e => e.Abs).ToList();

            var items = new List<Item>();
            var consumed = new HashSet<ChannelEvent>();
            for (int i = 0; i < events.Count; i++)
            {
                var (evt, abs) = events[i];
                if (consumed.Contains(evt)) continue;
                var item = new Item(evt, abs, evt.MetricChronons ?? 0UL);
                if (evt is ZyNote note)
                {
                    // Walk the tie chain: a Right tie meets a Left tie on the next note of the
                    // same pitch starting where this one ends — the piano roll's own adjacency.
                    var cur = note;
                    ulong curEnd = abs + (note.MetricChronons ?? 0UL);
                    while (HasTie(cur, TieFlags.Right))
                    {
                        ZyNote? next = null;
                        for (int j = i + 1; j < events.Count; j++)
                        {
                            if (events[j].Abs > curEnd) break;
                            if (events[j].Abs < curEnd) continue;
                            if (events[j].Evt is ZyNote cand && !consumed.Contains(cand)
                                && cand.MidiNoteNum == cur.MidiNoteNum && HasTie(cand, TieFlags.Left))
                            {
                                next = cand;
                                break;
                            }
                        }
                        if (next == null) break;
                        consumed.Add(next);
                        item.Segments.Add(next);
                        ulong len = next.MetricChronons ?? 0UL;
                        item.Length += len;
                        item.NewLength = item.Length;
                        curEnd += len;
                        cur = next;
                    }
                }
                items.Add(item);
            }
            return items;
        }

        // Applies the items' new spans: every changed item is lifted out of its bars whole
        // and written back from its head, so nothing it is written over is one of its own.
        private static void Rewrite(IList<Measure> measures, int channel, List<Item> items, Func<Measure>? appendMeasure)
        {
            var changed = items.Where(i => i.Changed).ToList();
            foreach (var it in changed) RemoveSegments(it);
            foreach (var it in changed)
                if (!it.Removed) WriteItem(measures, channel, it.Head, it.NewStart, it.NewLength, appendMeasure);
        }

        private static void RemoveSegments(Item item)
        {
            foreach (var seg in item.Segments) seg.OwningBar?.RemoveEvent(seg);
        }

        // Writes one logical event at an absolute position: a note as tied segments across
        // bar lines and glyph boundaries, the head keeping its identity; a rest as rest
        // segments; anything else whole.
        private static void WriteItem(IList<Measure> measures, int channel, ChannelEvent head, ulong absStart, ulong length, Func<Measure>? appendMeasure)
        {
            switch (head)
            {
                case ZyNote note:
                {
                    var pieces = Pieces(measures, absStart, length, appendMeasure);
                    for (int i = 0; i < pieces.Count; i++)
                    {
                        var seg = i == 0 ? note : SegmentOf(note);
                        var tie = pieces.Count == 1 ? TieFlags.None
                            : i == 0 ? TieFlags.Right
                            : i == pieces.Count - 1 ? TieFlags.Left
                            : TieFlags.Both;
                        WriteNoteSegment(seg, pieces[i].Length, tie);
                        Place(measures, channel, seg, pieces[i].Start, appendMeasure);
                    }
                    break;
                }
                case ZyRest rest:
                {
                    var pieces = Pieces(measures, absStart, length, appendMeasure);
                    for (int i = 0; i < pieces.Count; i++)
                    {
                        var seg = i == 0 ? rest : new ZyRest(0UL, pieces[i].Length, channel, rest.SourceKind);
                        WriteRestSegment(seg, pieces[i].Length);
                        Place(measures, channel, seg, pieces[i].Start, appendMeasure);
                    }
                    break;
                }
                default:
                    Place(measures, channel, head, absStart, appendMeasure);
                    break;
            }
        }

        // A continuation segment of a tied note: the head's pitch, voice and marks, a fresh identity.
        private static ZyNote SegmentOf(ZyNote head)
        {
            return new ZyNote(0UL, Math.Max(1UL, head.MetricChronons ?? 1UL), head.MidiNoteNum, head.Velocity, head.Channel, head.SourceKind)
            {
                Accidental = head.Accidental,
                IsSpellingManual = head.IsSpellingManual,
                AlteredByUser = head.AlteredByUser,
                Role = head.Role,
                Provenance = head.Provenance,
                Annotation = head.Annotation,
                ProgenitorLink = head.ProgenitorLink
            };
        }

        // The chronons stay authoritative; the written value the engraver reads is set
        // after them, so it stands as current, and the tie is the note's own two marks.
        private static void WriteNoteSegment(ZyNote seg, ulong length, TieFlags tie)
        {
            seg.MetricChronons = length;
            seg.MetricLength = Duration.WrittenValueFor(length);
            seg.Tie = tie;
        }

        private static void WriteRestSegment(ZyRest seg, ulong length)
        {
            seg.MetricChronons = length;
            seg.MetricLength = Duration.WrittenValueFor(length);
        }

        private static void Place(IList<Measure> measures, int channel, ChannelEvent evt, ulong abs, Func<Measure>? appendMeasure)
        {
            var m = MeasureAt(measures, abs, appendMeasure);
            if (m == null) return;
            if (channel >= m.ChannelCount) m.ResizeChannels(channel + 1);
            var bar = m.GetChannelBar(channel);
            if (bar == null)
            {
                bar = new ChannelBar_Voice(channel, m.MeasureNumber);
                m.SetChannelBar(channel, bar);
            }
            evt.StartTime = abs - m.StartTime;
            bar.AddEventDirect(evt);
        }

        // The measure holding an absolute time, appending at the end until one does. Null only
        // for an empty list or a time falling in a gap between measures (not expected).
        private static Measure? MeasureAt(IList<Measure> measures, ulong abs, Func<Measure>? appendMeasure)
        {
            if (measures.Count == 0) return null;
            for (int guard = 0; guard < 4096; guard++)
            {
                foreach (var m in measures)
                    if (abs >= m.StartTime && abs < m.EndTime) return m;
                var last = measures[measures.Count - 1];
                if (abs < last.EndTime) return null;
                int before = measures.Count;
                var appended = appendMeasure != null ? appendMeasure() : AppendLike(measures);
                if (measures.Count == before) measures.Add(appended);
                if (appended.Duration == 0) return null;
            }
            return null;
        }

        // A bar after the last, of the last one's length, meter and channel bars.
        private static Measure AppendLike(IList<Measure> measures)
        {
            var last = measures[measures.Count - 1];
            var m = new Measure(last.MeasureNumber + 1, last.ChannelCount)
            {
                StartTime = last.EndTime,
                Duration = last.Duration,
                MeterId = last.MeterId
            };
            for (int ch = 0; ch < last.ChannelCount; ch++)
            {
                var lastBar = last.GetChannelBar(ch);
                if (lastBar == null) continue;
                ChannelBar bar = lastBar is ChannelBar_AMetricVoice
                    ? new ChannelBar_AMetricVoice(ch, m.MeasureNumber)
                    : new ChannelBar_Voice(ch, m.MeasureNumber);
                m.SetChannelBar(ch, bar);
            }
            measures.Add(m);
            return m;
        }

        private static void TrimEmptyTrailingMeasures(IList<Measure> measures)
        {
            while (measures.Count > 1)
            {
                var last = measures[measures.Count - 1];
                bool empty = true;
                for (int ch = 0; ch < last.ChannelCount && empty; ch++)
                    if ((last.GetChannelBar(ch)?.EventCount ?? 0) > 0) empty = false;
                if (!empty) break;
                measures.RemoveAt(measures.Count - 1);
            }
        }
    }
}
