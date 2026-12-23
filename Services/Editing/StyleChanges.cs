using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// Writes the score's style changes (<see cref="ZyStyleChange"/>, D599 first amendment): a style
    /// over a stretch of one staff, a change taken out or given another style on every staff that
    /// changes with it, and the styles following their bars when the Sketch moves them. What stands
    /// after a stretch written always reads as it did. Runs with no window (D78).
    /// </summary>
    public static class StyleChanges
    {
        // ------------------------------------------------------------------ a stretch of one staff

        /// <summary>
        /// Puts one staff in a style from <paramref name="from"/> up to <paramref name="until"/>, or to
        /// the staff's next change of style when that is null: a change where it begins, when another
        /// style stands before; the staff's own changes inside taken out; and where it ends a change
        /// back to the style that stood there. False when the staff stands in it over that stretch
        /// already, or has no bar there.
        /// </summary>
        /// <param name="keepChangeAtEnd">True leaves a change standing where the stretch ends even when
        /// it now only repeats the style before it.</param>
        public static bool Write(Composition composition, int channel, int styleId, ulong from, ulong? until,
            List<Action>? undo = null, List<Action>? redo = null, bool keepChangeAtEnd = false)
        {
            var styles = composition.Idioms;
            if (composition.Measures.Count == 0 || !SketchStyles.IsDefined(styleId, styles)) return false;
            ulong pieceEnd = composition.Measures[^1].EndTime;
            ulong end = Math.Min(until ?? ScoreStyles.NextChange(composition, channel, from) ?? pieceEnd, pieceEnd);
            if (from >= end || composition.Measures[ScoreStyles.BarIndexAt(composition.Measures, from)].GetChannelBar(channel) is null) return false;

            var stand = ScoreStyles.Of(composition, channel);
            int At(ulong time) => stand.Last(s => s.At <= time).Style.Id;
            if (At(from) == styleId && stand.Where(s => s.At > from && s.At < end).All(s => s.Style.Id == styleId)) return false;

            int before = from == 0 ? SketchStyles.Starting(styles)!.Id : At(from - 1);
            int? after = end < pieceEnd ? At(end) : null;
            bool standsAtEnd = false;
            foreach (var change in ScoreStyles.ChangesOn(composition, channel).Where(c => c.AbsoluteStartTime >= from && c.AbsoluteStartTime <= end).ToList())
            {
                if (change.AbsoluteStartTime == end && after.HasValue && change.StyleId == after && (keepChangeAtEnd || after != styleId))
                {
                    standsAtEnd = true;
                    continue;
                }
                TakeOut(change, undo, redo);
            }
            if (before != styleId) Place(composition, channel, from, styleId, undo, redo);
            if (after is int next && next != styleId && !standsAtEnd) Place(composition, channel, end, next, undo, redo);
            return true;
        }

        private static void TakeOut(ZyStyleChange change, List<Action>? undo, List<Action>? redo)
        {
            if (change.OwningBar is not { } bar || !bar.RemoveEvent(change)) return;
            undo?.Add(() => bar.AddEvent(change));
            redo?.Add(() => bar.RemoveEvent(change));
        }

        private static void Place(Composition composition, int channel, ulong at, int styleId, List<Action>? undo, List<Action>? redo)
        {
            var change = new ZyStyleChange(styleId);
            if (MarkerPlacement.PlaceMarker(composition.Measures, at, change, channel) is null || change.OwningBar is not { } bar) return;
            undo?.Add(() => bar.RemoveEvent(change));
            redo?.Add(() => bar.AddEvent(change));
        }

        // ------------------------------------------------------------------ a change standing in the score

        /// <summary>
        /// The staves that change style together with <paramref name="change"/>: those with a change to
        /// the same style at the same time, its own first. A change made on all staves is one change to
        /// the user, whose marker lane draws them one over the other.
        /// </summary>
        public static IReadOnlyList<ZyStyleChange> Together(Composition composition, ZyStyleChange change) =>
            ScoreStyles.VoiceChannels(composition)
                .SelectMany(c => ScoreStyles.ChangesOn(composition, c))
                .Where(c => ReferenceEquals(c, change) || (c.StyleId == change.StyleId && c.AbsoluteStartTime == change.AbsoluteStartTime))
                .OrderBy(c => ReferenceEquals(c, change) ? 0 : 1).ToList();

        /// <summary>
        /// Takes a change of style out on every staff that changes with it: the style before it goes on
        /// to each staff's next change. One undo step. Returns how many staves lost it.
        /// </summary>
        public static int Delete(Composition composition, ZyStyleChange change, Action? afterUndoRedo) =>
            Record(composition, "Delete style change", afterUndoRedo, (undo, redo) =>
            {
                var going = Together(composition, change);
                foreach (var one in going) TakeOut(one, undo, redo);
                return going.Count;
            });

        /// <summary>
        /// Gives a change of style another style on every staff that changes with it, up to each staff's
        /// next change. One undo step. Returns how many staves changed.
        /// </summary>
        public static int ChangeTo(Composition composition, ZyStyleChange change, int styleId, Action? afterUndoRedo) =>
            Record(composition, "Change the style", afterUndoRedo, (undo, redo) =>
                Together(composition, change).Count(one =>
                    Write(composition, one.Channel, styleId, one.AbsoluteStartTime, NextOwn(composition, one.Channel, one.AbsoluteStartTime), undo, redo)));

        /// <summary>The time of the staff's next change after <paramref name="at"/>, one that only repeats
        /// the style before it included; null when there is none.</summary>
        internal static ulong? NextOwn(Composition composition, int channel, ulong at) =>
            ScoreStyles.ChangesOn(composition, channel).Where(c => c.AbsoluteStartTime > at)
                .Select(c => (ulong?)c.AbsoluteStartTime).FirstOrDefault();

        private static int Record(Composition composition, string description, Action? afterUndoRedo, Func<List<Action>, List<Action>, int> make)
        {
            var undo = new List<Action>();
            var redo = new List<Action>();
            int made = make(undo, redo);
            if (undo.Count == 0) return 0;
            composition.NoteMarkersChanged();
            EditHistory.EnterDocument(composition);
            void Run(IEnumerable<Action> steps)
            {
                if (!EditHistory.IsCurrentDocument(composition)) return;
                foreach (var step in steps) step();
                composition.NoteMarkersChanged();
                afterUndoRedo?.Invoke();
            }
            var backwards = undo.AsEnumerable().Reverse().ToList();
            UndoRedoManager.Instance.Push(description, undo: () => Run(backwards), redo: () => Run(redo));
            return made;
        }

        // ------------------------------------------------------------------ the styles following their bars

        /// <summary>The styles as they stood over the bars, taken before the bars change.</summary>
        public sealed class StoodOver
        {
            /// <summary>Each bar's style on each staff at its bar line.</summary>
            internal Dictionary<Measure, Dictionary<int, int>> At { get; } = new(ReferenceEqualityComparer.Instance);

            /// <summary>The bar each bar stood after; null for the first.</summary>
            internal Dictionary<Measure, Measure?> After { get; } = new(ReferenceEqualityComparer.Instance);
        }

        /// <summary>What <see cref="Follow"/> needs of the styles before the bars change; null while the
        /// composition has fewer than two.</summary>
        public static StoodOver? Take(Composition composition)
        {
            if (composition.Idioms.AssignedCount < 2) return null;
            var stood = new StoodOver();
            var stand = ScoreStyles.VoiceChannels(composition).ToDictionary(c => c, c => ScoreStyles.Of(composition, c));
            Measure? before = null;
            foreach (var bar in composition.Measures)
            {
                stood.At[bar] = stand.ToDictionary(s => s.Key, s => s.Value.Last(x => x.At <= bar.StartTime).Style.Id);
                stood.After[bar] = before;
                before = bar;
            }
            return stood;
        }

        /// <summary>
        /// After the Sketch moved, added or took away bars: every bar that stood before keeps its
        /// style on every staff, wherever it now is; a bar new to the score takes, at the beginning of a
        /// section, the style the Sketch gives that section, and else goes on in the style before it.
        /// Returns the number of staff bars whose change of style was written or taken out.
        /// </summary>
        public static int Follow(Composition composition, StoodOver? stood, FormDefinition form)
        {
            if (stood is null || SketchStyles.Starting(composition.Idioms) is not { } starting) return 0;
            int written = 0;
            foreach (int channel in ScoreStyles.VoiceChannels(composition))
            {
                int? voice = ScoreStyles.VoiceOf(composition, channel);
                int running = starting.Id;
                Measure? before = null;
                foreach (var bar in composition.Measures)
                {
                    if (bar.GetChannelBar(channel) is not { } own) { before = bar; continue; }
                    int stoodIn = 0;
                    bool known = stood.At.TryGetValue(bar, out var at) && at.TryGetValue(channel, out stoodIn);
                    if (!known || !ReferenceEquals(stood.After[bar], before))
                    {
                        int wanted = known ? stoodIn
                            : before != null && before.SketchLeafId == bar.SketchLeafId ? running
                            : SketchStyles.Of(form, SketchLeaves.FindById(form, bar.SketchLeafId), voice, composition.Idioms)!.Id;
                        if (StandAtBarLine(composition, channel, bar, own, wanted, running)) written++;
                        running = wanted;
                    }
                    running = own.Events.OfType<ZyStyleChange>()
                        .Where(c => SketchStyles.IsDefined(c.StyleId, composition.Idioms))
                        .OrderBy(c => c.StartTime).LastOrDefault()?.StyleId ?? running;
                    before = bar;
                }
            }
            return written;
        }

        private static bool StandAtBarLine(Composition composition, int channel, Measure bar, ChannelBar own, int wanted, int running)
        {
            var there = own.Events.OfType<ZyStyleChange>().Where(c => c.StartTime == 0).ToList();
            if (wanted == running ? there.Count == 0 : there.Count == 1 && there[0].StyleId == wanted) return false;
            foreach (var change in there) own.RemoveEvent(change);
            if (wanted != running) Place(composition, channel, bar.StartTime, wanted, null, null);
            return true;
        }
    }
}
