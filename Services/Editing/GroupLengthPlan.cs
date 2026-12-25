using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// D439 fifth amendment (his order 2026-12-24, "yes, all selected notes"): where everything
    /// goes when a GROUP of selected notes takes its new lengths at once and the music moves
    /// with them — the keypad list's Insert, Insert all, Resize and Resize all.
    ///
    /// <para>One plan serves the channels that move together: one channel under Insert and
    /// Resize, every channel under Insert all and Resize all. It is worked out from the times
    /// before the edit, so notes of several voices that stand at the same time open or close
    /// that time ONCE, and the voices stay in line; doing the notes one after another would
    /// move every voice once for each of them.</para>
    ///
    /// <para>The rules, each the one-note rule (D439 and its fourth amendment) for a group:
    /// (1) a note made longer pushes what starts at its end or later, only as far as the room
    /// the others have not opened already; (2) a note made shorter keeps its front, and the time
    /// it gives up is taken out — but never time that another selected note needs for its own
    /// length, so no selected note is lost or cut short; (3) a note inserted before a selected
    /// one opens its own length there, once for all the voices with a selected note at that
    /// time.</para>
    ///
    /// Times are absolute chronons. It holds no events and changes none (D78): the lane moves
    /// them by <see cref="StartAt"/> and <see cref="TakenFrom"/>.
    /// </summary>
    public sealed class GroupLengthPlan
    {
        /// <summary>
        /// One selected note or chord, a tied chain counted whole: where it stands and how long
        /// it is, how long it is to be, and the length of a note to be put before it (0 for none).
        /// </summary>
        public readonly record struct Item(int Channel, ulong Start, ulong Length, ulong NewLength, ulong InsertedBefore = 0)
        {
            public ulong End => Start + Length;
        }

        private readonly ulong[] _at;       // the times the plan turns on, ascending
        private readonly ulong[] _taken;    // [k]: time taken out of the END of [_at[k], _at[k+1])
        private readonly ulong[] _before;   // [k]: where _at[k] goes, before what is inserted there
        private readonly ulong[] _after;    // [k]: where what starts at _at[k] goes

        /// <summary>The earliest selected start: nothing before it moves.</summary>
        public ulong Begin => _at[0];

        public GroupLengthPlan(IReadOnlyList<Item> items)
        {
            if (items == null || items.Count == 0) throw new ArgumentException("A plan needs at least one note.", nameof(items));

            var times = new SortedSet<ulong>();
            foreach (var it in items)
            {
                times.Add(it.Start);
                times.Add(it.End);
                if (it.NewLength < it.Length) times.Add(it.Start + it.NewLength);
            }
            _at = times.ToArray();
            _taken = new ulong[_at.Length];
            _before = new ulong[_at.Length];
            _after = new ulong[_at.Length];

            TakeTimeOut(items);

            var endingAt = new List<int>[_at.Length];
            var insertedAt = new ulong[_at.Length];
            for (int i = 0; i < items.Count; i++)
            {
                (endingAt[IndexOf(items[i].End)] ??= new List<int>()).Add(i);
                int s = IndexOf(items[i].Start);
                insertedAt[s] = Math.Max(insertedAt[s], items[i].InsertedBefore);
            }

            _before[0] = _at[0];
            _after[0] = _at[0] + insertedAt[0];
            for (int k = 1; k < _at.Length; k++)
            {
                ulong at = _after[k - 1] + (_at[k] - _at[k - 1]) - _taken[k - 1];
                if (endingAt[k] != null)
                    foreach (int i in endingAt[k])
                        at = Math.Max(at, _after[IndexOf(items[i].Start)] + items[i].NewLength);
                _before[k] = at;
                _after[k] = at + insertedAt[k];
            }
        }

        // The time each shortened note gives up, latest first, as far as every selected note
        // sounding there can spare it.
        private void TakeTimeOut(IReadOnlyList<Item> items)
        {
            var spare = new ulong[items.Count];
            var sounding = new List<int>[_at.Length];
            for (int i = 0; i < items.Count; i++)
            {
                spare[i] = items[i].NewLength < items[i].Length ? items[i].Length - items[i].NewLength : 0UL;
                int end = IndexOf(items[i].End);
                for (int k = IndexOf(items[i].Start); k < end; k++)
                    (sounding[k] ??= new List<int>()).Add(i);
            }

            foreach (int i in Enumerable.Range(0, items.Count).Where(i => spare[i] > 0)
                         .OrderBy(i => items[i].Start).ThenBy(i => items[i].Channel))
            {
                int first = IndexOf(items[i].Start + items[i].NewLength);
                for (int k = IndexOf(items[i].End) - 1; k >= first && spare[i] > 0; k--)
                {
                    ulong amount = _at[k + 1] - _at[k] - _taken[k];
                    foreach (int j in sounding[k]) amount = Math.Min(amount, spare[j]);
                    if (amount == 0) continue;
                    _taken[k] += amount;
                    foreach (int j in sounding[k]) spare[j] -= amount;
                }
            }
        }

        private int IndexOf(ulong time) => Array.BinarySearch(_at, time);

        // The last turning time at or before the time given (which is not before the first).
        private int StretchOf(ulong time)
        {
            int k = Array.BinarySearch(_at, time);
            return k >= 0 ? k : ~k - 1;
        }

        /// <summary>
        /// Where a thing starting at <paramref name="time"/> goes. A thing starting inside time
        /// taken out goes to where that time was. With <paramref name="beforeInserted"/> (the end
        /// of something, such as a tuplet's closing mark) it stays before a note inserted there.
        /// </summary>
        public ulong StartAt(ulong time, bool beforeInserted = false)
        {
            if (time < _at[0]) return time;
            int k = StretchOf(time);
            if (_at[k] == time) return beforeInserted ? _before[k] : _after[k];
            ulong into = time - _at[k];
            if (k < _at.Length - 1) into = Math.Min(into, _at[k + 1] - _at[k] - _taken[k]);
            return _after[k] + into;
        }

        /// <summary>How much of the time from <paramref name="start"/> to <paramref name="end"/> is taken out.</summary>
        public ulong TakenFrom(ulong start, ulong end)
        {
            if (end <= start || end <= _at[0]) return 0;
            ulong sum = 0;
            for (int k = start <= _at[0] ? 0 : StretchOf(start); k < _at.Length - 1 && _at[k] < end; k++)
            {
                if (_taken[k] == 0) continue;
                ulong from = Math.Max(start, _at[k + 1] - _taken[k]);
                ulong to = Math.Min(end, _at[k + 1]);
                if (to > from) sum += to - from;
            }
            return sum;
        }
    }

    /// <summary>What counts as several things selected (D439 fifth amendment).</summary>
    public static class SelectedGroup
    {
        /// <summary>
        /// True when <paramref name="events"/> hold more than one thing to the user: more than one
        /// event, the tied parts of one note or of one chord being one.
        /// </summary>
        public static bool IsGroup(IReadOnlyList<ChannelEvent> events)
        {
            if (events == null || events.Count < 2) return false;
            var ordered = events.OrderBy(e => e.AbsoluteStartTime).ToList();
            for (int i = 1; i < ordered.Count; i++)
            {
                var a = ordered[i - 1];
                var b = ordered[i];
                bool tied = a.Channel == b.Channel
                            && a.AbsoluteStartTime + (a.MetricChronons ?? 0UL) == b.AbsoluteStartTime
                            && (a, b) switch
                            {
                                (ZyNote m, ZyNote n) => m.TiedRight && n.TiedLeft && m.MidiNoteNum == n.MidiNoteNum,
                                (ZyChord c, ZyChord d) => (c.Tie & TieFlags.Right) != 0 && (d.Tie & TieFlags.Left) != 0,
                                _ => false
                            };
                if (!tied) return true;
            }
            return false;
        }
    }
}
