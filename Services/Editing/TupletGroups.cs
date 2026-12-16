using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// Tuplet groups as braced spans — ruling D454 second amendment ("a tuplet exists only as a
    /// braced group"), built as part one of stage 3 of <c>Design, etc/NOTATED_VALUE_PLAN.md</c>
    /// (D458 sixth amendment, his order 2026-11-11, "yes, proceed with the next stage").
    ///
    /// <para>A group is two <see cref="ZyTuplet"/> marks stored inline in the voice's bar, an
    /// OPEN mark at the group's first instant and a CLOSE mark at its last, linked by one
    /// <see cref="SpanMarker.SpanId"/>, saying "<see cref="ZyTuplet.ActualCount"/> in the time
    /// of <see cref="ZyTuplet.NormalCount"/>". Its members are the notes, chords and rests
    /// between the marks; each is written as its PLAIN value (a member of a quarter-note
    /// triplet is an eighth) and holds its group's number in its notated value
    /// (<see cref="NotatedValue.Tuplet"/>, or <see cref="NotatedValue.InnerTuplet"/> for a
    /// group inside a group). The marks have no length, so the walks that skip lengthless
    /// events pass over them.</para>
    /// </summary>
    public static class TupletGroups
    {
        /// <summary>The note values a member may be written as: a whole note (0) to a 128th (7).</summary>
        private const int ShortestValuePower = 7;

        /// <summary>
        /// How <paramref name="count"/> equal members fill a span whose written length is
        /// <paramref name="spanWritten"/> chronons: the plain value each is written as
        /// (<paramref name="memberBaseNote"/>: 1 whole … 128) and the count they stand in the
        /// time of (<paramref name="normal"/>). Of the plain values the span is a whole number
        /// of, the one it holds exactly <paramref name="count"/> of needs no group at all
        /// (<paramref name="braced"/> false: a dotted quarter split in three is three eighths);
        /// otherwise the one it holds the most of while fewer than the count (a quarter in five:
        /// five sixteenths in the time of four); otherwise, with none fewer, the one it holds
        /// the fewest of above the count (a dotted quarter in two: two eighths in the time of
        /// three). False when the span is no whole number of any value to a 128th.
        /// </summary>
        public static bool TryPlan(ulong spanWritten, int count, out int memberBaseNote, out int normal, out bool braced)
        {
            memberBaseNote = 0;
            normal = 0;
            braced = false;
            if (count < 2 || spanWritten == 0) return false;

            int below = -1, above = -1;
            for (int power = 0; power <= ShortestValuePower; power++)
            {
                ulong value = ChrononTime.CHRONONS_PER_WHOLE_NOTE >> power;
                if (spanWritten % value != 0) continue;
                ulong holds = spanWritten / value;
                if (holds == (ulong)count)
                {
                    memberBaseNote = 1 << power;
                    normal = count;
                    return true;
                }
                if (holds < (ulong)count) below = power;
                else if (above < 0) above = power;
            }

            int chosen = below >= 0 ? below : above;
            if (chosen < 0) return false;
            memberBaseNote = 1 << chosen;
            normal = (int)(spanWritten / (ChrononTime.CHRONONS_PER_WHOLE_NOTE >> chosen));
            braced = true;
            return true;
        }

        /// <summary>
        /// Puts a group's two marks into <paramref name="bar"/> around the time from
        /// <paramref name="start"/> to <paramref name="end"/> (offsets in the bar; the close
        /// mark may stand at the bar's end). Both marks stay in this bar.
        /// </summary>
        public static (ZyTuplet Open, ZyTuplet Close) Place(ChannelBar bar, ulong barStart, int measureNumber,
            ulong start, ulong end, int actual, int normal, Composition? composition)
        {
            var open = new ZyTuplet
            {
                ActualCount = actual, NormalCount = normal, Boundary = SpanBoundary.Open,
                StartTime = start, AbsoluteStartTime = barStart + start,
                Channel = bar.ChannelIndex, MeasureNumber = measureNumber,
            };
            var close = new ZyTuplet
            {
                ActualCount = actual, NormalCount = normal, Boundary = SpanBoundary.Close, SpanId = open.SpanId,
                StartTime = end, AbsoluteStartTime = barStart + end,
                Channel = bar.ChannelIndex, MeasureNumber = measureNumber,
            };
            bar.AddEvent(open, composition);
            bar.AddEvent(close, composition);
            return (open, close);
        }

        /// <summary>
        /// A copy of one mark — its counts, its end and its span id, so the copied pair stays
        /// one group — at the same place in its bar. Used where a bar's events are copied one
        /// by one (an asset saved from the piano roll, an asset opened into it).
        /// </summary>
        public static ZyTuplet CopyMark(ZyTuplet mark) => new()
        {
            ActualCount = mark.ActualCount,
            NormalCount = mark.NormalCount,
            Boundary = mark.Boundary,
            SpanId = mark.SpanId,
            StartTime = mark.StartTime,
            AbsoluteStartTime = mark.AbsoluteStartTime,
            MeasureNumber = mark.MeasureNumber,
            Channel = mark.Channel,
            Origin = mark.Origin,
        };

        /// <summary>
        /// Writes each member of every group in <paramref name="bar"/> as its plain value
        /// holding its groups' numbers, worked out from its length and the counts of the
        /// groups around it (its length times the counts' "actual" over their "normal"). For
        /// members copied without their notated length — a note made afresh where an asset is
        /// opened. A member whose length gives no plain value (a whole to a 128th, up to two
        /// dots) is left as it is. Returns how many were written.
        /// </summary>
        public static int NotateMembers(ChannelBar bar)
        {
            var groups = GroupsIn(bar);
            if (groups.Count == 0) return 0;
            int written = 0;
            var seen = new HashSet<ChannelEvent>();
            foreach (var group in groups)
            {
                foreach (var member in group.Members)
                {
                    if (!seen.Add(member) || member.MetricChronons is not ulong length) continue;
                    // The groups around it, outermost first (the widest span).
                    var around = groups.Where(g => g.Members.Contains(member))
                        .OrderBy(g => g.Open.AbsoluteStartTime)
                        .ThenByDescending(g => g.Close.AbsoluteStartTime)
                        .ToList();
                    if (around.Count > 2) continue;
                    ulong actual = 1, normal = 1;
                    foreach (var g in around) { actual *= (ulong)g.Open.ActualCount; normal *= (ulong)g.Open.NormalCount; }
                    if (length * actual % normal != 0) continue;
                    ulong plain = length * actual / normal;
                    if (!TryPlainValue(plain, out int baseNote, out int dots)) continue;
                    int outer = around[0].Open.ActualCount;
                    int inner = around.Count > 1 ? around[1].Open.ActualCount : 0;
                    member.Notated = member.Notated.WithLength(baseNote, dots, outer, inner);
                    if (member is ZyChord chord)
                        foreach (var tone in chord.Notes) tone.Notated = tone.Notated.WithLengthOf(member.Notated);
                    written++;
                }
            }
            return written;
        }

        /// <summary>The note value and dots (a whole to a 128th, up to two dots) whose length is <paramref name="chronons"/>.</summary>
        private static bool TryPlainValue(ulong chronons, out int baseNote, out int dots)
        {
            for (int power = 0; power <= ShortestValuePower; power++)
            {
                for (int d = 0; d <= 2; d++)
                {
                    var value = NotatedValue.None.WithLength(1 << power, d);
                    if (value.WrittenChronons == chronons)
                    {
                        baseNote = 1 << power;
                        dots = d;
                        return true;
                    }
                }
            }
            baseNote = 0;
            dots = 0;
            return false;
        }

        /// <summary>One braced group: its two marks and its members in time order.</summary>
        public sealed record Group(ZyTuplet Open, ZyTuplet Close, IReadOnlyList<ChannelEvent> Members)
        {
            /// <summary>"3 in the time of 2".</summary>
            public string Ratio => $"{Open.ActualCount} in the time of {Open.NormalCount}";
        }

        /// <summary>A sounding event a group can hold: a note, a chord, a rest or an artifact.</summary>
        public static bool IsMemberKind(ChannelEvent ev) => ev is ZyNote or ZyChord or ZyRest or ZyArtifact;

        /// <summary>
        /// The innermost group <paramref name="member"/> stands in — the group whose marks are
        /// nearest around it (D460 reading (c): in a group inside a group, the inner one) — or
        /// null when it stands in none. Read from the marks in its bar.
        /// </summary>
        public static Group? GroupOf(ChannelEvent member)
        {
            if (!IsMemberKind(member) || member.OwningBar is not { } bar) return null;
            ulong start = member.AbsoluteStartTime;
            ulong end = start + (member.MetricChronons ?? 0);

            var groups = GroupsIn(bar);
            Group? innermost = null;
            foreach (var group in groups)
            {
                if (group.Open.AbsoluteStartTime > start || group.Close.AbsoluteStartTime < end) continue;
                if (!group.Members.Contains(member)) continue;
                if (innermost == null
                    || group.Open.AbsoluteStartTime > innermost.Open.AbsoluteStartTime
                    || group.Close.AbsoluteStartTime < innermost.Close.AbsoluteStartTime)
                    innermost = group;
            }
            return innermost;
        }

        /// <summary>
        /// The count <paramref name="member"/>'s plain value is read with: every group around it
        /// (two levels at most) multiplied — "3 in the time of 2" alone, "15 in the time of 8"
        /// for a 5:4 inside a 3:2. False when it stands in no group.
        /// </summary>
        public static bool TryRatioAround(ChannelEvent member, out int actual, out int normal)
        {
            actual = 1;
            normal = 1;
            if (!IsMemberKind(member) || member.OwningBar is not { } bar) return false;
            bool any = false;
            foreach (var group in GroupsIn(bar))
            {
                if (!group.Members.Contains(member)) continue;
                actual *= group.Open.ActualCount;
                normal *= group.Open.NormalCount;
                any = true;
            }
            return any;
        }

        /// <summary>Every whole group whose marks stand in <paramref name="bar"/>, with its members.</summary>
        public static List<Group> GroupsIn(ChannelBar bar)
        {
            var events = bar.Events;
            var opens = new List<ZyTuplet>();
            var closes = new Dictionary<string, ZyTuplet>(StringComparer.Ordinal);
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is not ZyTuplet mark) continue;
                if (mark.Boundary == SpanBoundary.Open) opens.Add(mark);
                else closes[mark.SpanId] = mark;
            }

            var groups = new List<Group>(opens.Count);
            foreach (var open in opens)
            {
                if (!closes.TryGetValue(open.SpanId, out var close)) continue;
                var members = new List<ChannelEvent>();
                for (int i = 0; i < events.Count; i++)
                {
                    var ev = events[i];
                    if (!IsMemberKind(ev)) continue;
                    ulong s = ev.AbsoluteStartTime, e = s + (ev.MetricChronons ?? 0);
                    if (s >= open.AbsoluteStartTime && e <= close.AbsoluteStartTime && e > s) members.Add(ev);
                }
                members.Sort((a, b) => a.AbsoluteStartTime.CompareTo(b.AbsoluteStartTime));
                groups.Add(new Group(open, close, members));
            }
            return groups;
        }
    }
}
