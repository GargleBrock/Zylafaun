using System;
using System.Collections.Generic;

namespace Zylafaun.Models.Resources.Rhythms
{
    /// <summary>
    /// Pointer edits of a rhythm strip, as operations over the two arrays that hold
    /// one — the accent levels (one 0-8 value per grid position, a value above 0
    /// being an attack) and the written durations (a length in grid positions,
    /// non-null only at an attack's own position). Both are edited in place.
    /// <para>Ruling D268 (2026-08-29): a dragged event is bounded by the events
    /// surrounding it — it cannot move past them and it cannot move them — and a
    /// deleted event leaves silence, every other event keeping the position it had.
    /// Nothing here shifts a neighbour, rewrites a neighbour's written duration, or
    /// closes a gap. D268 first amendment (2026-08-30): a selected GROUP moves under
    /// the same restrictions, rigidly, every member by the same distance. One event is
    /// a group of one, so both cases run through the same two methods below.
    /// D270 (2026-08-30): every method that moves an event takes a MINIMUM GAP in grid
    /// positions, so a caller whose notation cannot write an event shorter than some
    /// value can refuse to make one.</para>
    /// <para>The window's own view calls these; so could any caller with no window
    /// (ruling D78) — every argument is explicit and nothing is read off the
    /// screen. The display filter is deliberately NOT an argument: bounds are taken
    /// from every attack the strip holds, so an event hidden by the filter still
    /// stops a drag. Which events a pointer may pick is the view's business.</para>
    /// </summary>
    public static class RhythmStripEditing
    {
        /// <summary>Every attack position in the strip, in order.</summary>
        public static List<int> AttackPositions(int[] levels)
        {
            ArgumentNullException.ThrowIfNull(levels);

            var attacks = new List<int>();
            for (int i = 0; i < levels.Length; i++)
            {
                if (levels[i] > 0)
                    attacks.Add(i);
            }
            return attacks;
        }

        /// <summary>
        /// How far a whole group of selected events may be shifted along the strip,
        /// as the least and greatest offset in grid positions (the least is at most 0
        /// and the greatest at least 0, since standing still is always allowed).
        /// <para>The group moves RIGIDLY — every member by the same offset, so the
        /// spacing within the group never changes — under the single event's rule
        /// applied to each member (D268 first amendment): no member may land on or
        /// pass an event outside the group, and no event outside the group moves. An
        /// unselected event standing BETWEEN two selected ones therefore binds the
        /// group just as an unselected event beyond its ends does. Where a member has
        /// no event beyond it on one side, the strip's own end is the bound there.</para>
        /// <para><paramref name="minimumGap"/> is how few grid positions an event may
        /// be left sounding for: a member must land at least that many positions after
        /// the event before it and at least that many before the event after it, the
        /// strip's own ends counting as events for this. At 1 — the default, and the
        /// rule as D268 first stood — a drag may leave an event sounding for a single
        /// grid position. D270 (2026-08-30) raises it in the Rhythm Studio to the
        /// shortest value the Indefinite Percussion Line can write, because a shorter
        /// event has no written form and was drawn nowhere.</para>
        /// <para>Null when the collection is empty or holds a position that is not an
        /// attack.</para>
        /// </summary>
        public static (int Min, int Max)? GroupMoveRange(int[] levels, IEnumerable<int> attacks, int minimumGap = 1)
        {
            ArgumentNullException.ThrowIfNull(levels);
            ArgumentNullException.ThrowIfNull(attacks);

            var group = new HashSet<int>();
            foreach (int p in attacks)
            {
                if (p < 0 || p >= levels.Length || levels[p] <= 0)
                    return null;
                group.Add(p);
            }
            if (group.Count == 0)
                return null;

            int gap = Math.Max(1, minimumGap);
            int min = int.MinValue;
            int max = int.MaxValue;
            foreach (int p in group)
            {
                int leftBound = 0;                    // no event to the left: the strip's start
                for (int i = p - 1; i >= 0; i--)
                {
                    if (levels[i] > 0 && !group.Contains(i)) { leftBound = i + gap; break; }
                }

                int rightBound = levels.Length - gap; // no event to the right: the strip's end
                for (int i = p + 1; i < levels.Length; i++)
                {
                    if (levels[i] > 0 && !group.Contains(i)) { rightBound = i - gap; break; }
                }

                min = Math.Max(min, leftBound - p);
                max = Math.Min(max, rightBound - p);
            }

            // Standing still is always allowed, whatever the strip already holds: a
            // rhythm made before the minimum was raised — or loaded from a saved asset
            // — can hold gaps below it, and those events are left where they are rather
            // than being refused a range they are already outside.
            return (Math.Min(0, min), Math.Max(0, max));
        }

        /// <summary>
        /// The positions a single dragged event's attack may land on: from
        /// <paramref name="minimumGap"/> past the previous attack to that many before
        /// the next attack, both ends included. The event's own current position is
        /// always inside it. Null when <paramref name="attack"/> is not an attack.
        /// <para>One event is a group of one, so this is <see cref="GroupMoveRange"/>
        /// read as absolute positions — the two can never disagree about the rule.</para>
        /// </summary>
        public static (int First, int Last)? MoveRange(int[] levels, int attack, int minimumGap = 1)
        {
            if (GroupMoveRange(levels, new[] { attack }, minimumGap) is not { } range)
                return null;

            return (attack + range.Min, attack + range.Max);
        }

        /// <summary>
        /// Deletes the events at the given attack positions: each one's level goes to
        /// 0 and its written duration is dropped, so its span falls silent and the
        /// notation reads the silence as rests. No other event moves and no other
        /// written duration changes. Returns true when anything changed.
        /// </summary>
        public static bool DeleteEvents(int[] levels, int?[] durations, IEnumerable<int> attacks)
        {
            ArgumentNullException.ThrowIfNull(levels);
            ArgumentNullException.ThrowIfNull(durations);
            ArgumentNullException.ThrowIfNull(attacks);

            bool changed = false;
            foreach (int p in attacks)
            {
                if (p < 0 || p >= levels.Length || levels[p] <= 0)
                    continue;

                levels[p] = 0;
                if (p < durations.Length)
                    durations[p] = null;
                changed = true;
            }
            return changed;
        }

        /// <summary>
        /// Shifts a whole group of events along the strip by <paramref name="shift"/>
        /// grid positions, every member moving the same distance so the spacing within
        /// the group is unchanged. Each one carries its own accent level and its own
        /// written duration. Refused (returns false, nothing written) when the shift is
        /// 0, when any position given is not an attack, or when the shift lies outside
        /// <see cref="GroupMoveRange"/> — that is, when it would put a member on or
        /// past an event outside the group.
        /// <para>The accent levels travel unchanged rather than being recomputed from
        /// the new positions' metric stress, so levels set by hand survive the move;
        /// Shift + wheel on a moved event is how one is changed afterwards.</para>
        /// </summary>
        public static bool MoveEvents(
            int[] levels, int?[] durations, IEnumerable<int> attacks, int shift, int minimumGap = 1)
        {
            ArgumentNullException.ThrowIfNull(levels);
            ArgumentNullException.ThrowIfNull(durations);
            ArgumentNullException.ThrowIfNull(attacks);

            if (shift == 0)
                return false;
            if (GroupMoveRange(levels, attacks, minimumGap) is not { } range)
                return false;
            if (shift < range.Min || shift > range.Max)
                return false;

            var group = new HashSet<int>(attacks);

            // Read every member out before writing any of it: a group shifted by less
            // than its own spacing has members landing on positions other members are
            // still standing on.
            var landing = new List<(int To, int Level, int? Duration)>(group.Count);
            foreach (int p in group)
                landing.Add((p + shift, levels[p], p < durations.Length ? durations[p] : null));

            foreach (int p in group)
            {
                levels[p] = 0;
                if (p < durations.Length)
                    durations[p] = null;
            }

            foreach (var (to, level, duration) in landing)
            {
                levels[to] = level;
                if (to < durations.Length)
                    durations[to] = duration;
            }

            return true;
        }

        /// <summary>
        /// Moves one event from <paramref name="from"/> to <paramref name="to"/>,
        /// carrying its accent level and its written duration with it. Refused
        /// (returns false, nothing written) when <paramref name="from"/> is not an
        /// attack or <paramref name="to"/> lies outside <see cref="MoveRange"/> —
        /// that is, on or past a surrounding event.
        /// <para>One event is a group of one: this is <see cref="MoveEvents"/> with the
        /// distance read off the two positions.</para>
        /// </summary>
        public static bool MoveEvent(int[] levels, int?[] durations, int from, int to, int minimumGap = 1)
            => MoveEvents(levels, durations, new[] { from }, to - from, minimumGap);
    }
}
