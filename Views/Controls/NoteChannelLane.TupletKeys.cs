using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.ViewModels;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D542 (his report 2026-11-22: "Tuplet members cannot be converted to rests or artifacts")
    /// and D439 second amendment (the same day: "Decompose isn't working on rests").
    /// </summary>
    public partial class NoteChannelLane
    {
        /// <summary>
        /// D542: a keypad key's value read inside the tuplet <paramref name="at"/> stands in. A
        /// member is written as its plain value (D454 second amendment: a member of a
        /// quarter-note triplet is a quarter), so the key names the written value and the
        /// length it makes is the plain length in the ratio of the groups around the member —
        /// the quarter key on a quarter-note-triplet member makes two thirds of a quarter. A key
        /// that already carries a tuplet of its own, and any key outside a group, is unchanged.
        /// </summary>
        internal static MetricLength InTupletOf(ChannelEvent at, MetricLength key)
        {
            if (key == null || key.TupletDivisor > 1) return key!;
            if (!TupletGroups.TryRatioAround(at, out int actual, out int normal)) return key;
            return new MetricLength(key.BaseNote, key.Dots, actual, normal);
        }

        /// <summary>D542: where the innermost tuplet <paramref name="member"/> stands in ends (absolute chronons); null outside any.</summary>
        internal static ulong? TupletEndOf(ChannelEvent member)
            => TupletGroups.GroupOf(member)?.Close.AbsoluteStartTime;

        /// <summary>D542: a key whose length would carry past the end of the tuplet is refused, nothing changed.</summary>
        private void RefuseTupletOverrun(string kind, MetricLength length)
        {
            string said = $"A {kind} of {length.GetDescription()} would run past the end of its tuplet; nothing was changed.";
            var vm = GetPianoRollViewModel();
            if (vm != null) vm.StatusText = said;
            try { TraceLogger.LogInspectorEvent("PianoRoll", said); } catch { }
        }

        /// <summary>
        /// D542 second amendment: the tuplet whose members are exactly what this lane has selected —
        /// every member and nothing else — or null. Where groups stand inside groups, the one whose
        /// members match the selection.
        /// </summary>
        internal TupletGroups.Group? SelectedWholeTuplet()
        {
            if (_selectedEvents.Count == 0) return null;
            var first = _selectedEvents.OrderBy(e => e.AbsoluteStartTime).First();
            if (first.OwningBar is not { } bar) return null;
            foreach (var group in TupletGroups.GroupsIn(bar))
            {
                if (group.Members.Count != _selectedEvents.Count) continue;
                if (group.Members.All(m => _selectedEvents.Any(s => ReferenceEquals(s, m))))
                    return group;
            }
            return null;
        }

        /// <summary>
        /// D542 second amendment (his words 2026-11-22: "The replacement should only happen if all the
        /// notes in [the] tuplet are selected and the selected note length, or rest length, or
        /// artifact length, matches the total tuplet length"): with exactly one whole tuplet
        /// selected, a length key, a rest key or an artifact key whose PLAIN length is the tuplet's
        /// whole span replaces the tuplet with one note, rest or artifact of that length. False —
        /// nothing done here — when the selection is not one whole tuplet of this lane or the length
        /// does not match, so the key goes its other ways.
        /// </summary>
        public bool TryReplaceSelectedTuplet(MetricLength key, PianoRollViewModel.RestKeyTarget target)
        {
            if (key == null || key.TupletDivisor > 1) return false;
            if (SelectedWholeTuplet() is not { } group) return false;
            ulong span = group.Close.AbsoluteStartTime - group.Open.AbsoluteStartTime;
            if (key.GetDurationInChronons() != span) return false;
            ReplaceTuplet(group, key, target, $"Replace tuplet with {TargetName(target)}");
            return true;
        }

        /// <summary>
        /// D542 second amendment (his words: "The other way of removing a tuplet should be by
        /// selecting all the notes in the tuplet and then selecting the brace"): the tuplet goes and
        /// one rest of its whole span stands in its place. The caller has asked first.
        /// </summary>
        public void RemoveTuplet(TupletGroups.Group group)
            => ReplaceTuplet(group, null, PianoRollViewModel.RestKeyTarget.Rest, "Remove tuplet");

        private static string TargetName(PianoRollViewModel.RestKeyTarget target) => target switch
        {
            PianoRollViewModel.RestKeyTarget.Note => "note",
            PianoRollViewModel.RestKeyTarget.Rest => "rest",
            _ => "artifact"
        };

        /// <summary>
        /// The core of both: every member of <paramref name="group"/> goes, its two marks go (and
        /// those of any group inside it), ties from outside into it are taken off, and one event of
        /// its whole span stands in its place — a note (at the pitch and velocity of its first note,
        /// else of the row it stood on), a rest or an artifact; <paramref name="key"/>, when given,
        /// is its written value. Nothing moves. One undo step; the new event is selected.
        /// </summary>
        private void ReplaceTuplet(TupletGroups.Group group, MetricLength? key, PianoRollViewModel.RestKeyTarget target, string description)
        {
            var bar = group.Open.OwningBar;
            var measures = GetMeasuresList();
            if (bar == null || measures == null) return;
            int channel = group.Open.Channel;
            ulong start = group.Open.AbsoluteStartTime;
            ulong end = group.Close.AbsoluteStartTime;
            bool aMetric = bar is ChannelBar_AMetricVoice;
            string kind = TargetName(target);

            var firstNote = group.Members.OfType<ZyNote>().FirstOrDefault();
            int pitch = firstNote?.MidiNoteNum ?? AnchorPitchOf(group.Members[0]);
            int velocity = firstNote?.Velocity ?? 80;

            _activeEdit = BeginEdit(description, channel);

            // Ties reaching into the tuplet from outside are taken off: their partners go.
            foreach (var outside in OrderedNotesOnChannel(channel))
            {
                ulong s = outside.AbsoluteStartTime, e = s + (outside.MetricChronons ?? 0UL);
                if (e == start) ClearTieFlag(outside, TieFlags.Right);
                if (s == end) ClearTieFlag(outside, TieFlags.Left);
            }

            ClearSelection();
            foreach (var inside in TupletGroups.GroupsIn(bar)
                         .Where(g => g.Open.AbsoluteStartTime >= start && g.Close.AbsoluteStartTime <= end)
                         .ToList())
            {
                bar.RemoveEvent(inside.Open);
                bar.RemoveEvent(inside.Close);
            }
            ClearChannelSpan(channel, start, end);

            ChannelEvent? made;
            if (target == PianoRollViewModel.RestKeyTarget.Note && key != null)
            {
                var note = NotePlacement.PlaceNote(measures, ActiveChannelCount(), start, pitch, key, velocity: velocity, channel: channel);
                if (note != null)
                {
                    try { SplitNoteAtBarLinesIfMetric(note); } catch { }
                }
                made = note;
            }
            else
            {
                made = WriteRestSpan(channel, start, end - start, key,
                    target == PianoRollViewModel.RestKeyTarget.Artifact, measures, aMetric);
            }

            RenderContent();
            string what = key != null ? $"one {kind} of {key.GetDescription()}" : $"one {kind} of its length";
            string said = $"The tuplet ({group.Ratio}, {group.Members.Count} members) was replaced by {what}.";
            try { TraceLogger.LogInspectorEvent("PianoRoll", said); } catch { }
            var vm = GetPianoRollViewModel();
            if (vm != null)
            {
                vm.StatusText = said;
                vm.NotifyMarkersChanged();   // the brace's marks are gone from the marker lane
            }

            CommitActiveEdit();
            if (made != null) SetSelectionAndRender(made);
        }

        /// <summary>D542: every member of every tuplet in <paramref name="bar"/> written again as its plain value with its group's number.</summary>
        private static void NotateTupletMembers(ChannelBar? bar)
        {
            if (bar == null) return;
            try { TupletGroups.NotateMembers(bar); } catch { }
        }

        /// <summary>
        /// D439 second amendment (his report 2026-11-22, "Decompose isn't working on rests"):
        /// under the keypad list's Decompose, a key OF ITS OWN KIND pressed with a REST or an
        /// ARTIFACT selected alone (a rest key on a rest, an artifact key on an artifact) splits
        /// it into as many of its own kind of the key's length as fit, and one of the remainder
        /// when one is left; its total length stands and nothing moves. A key of another kind
        /// does not come here: it changes the event's kind as under Overwrite
        /// (<see cref="TryRetypeRest"/>; D439 third amendment, 2026-11-23, withdrawing the
        /// second's "whichever key is pressed"). A group's rests and artifacts are still split
        /// with its notes by a length key (<see cref="TryDecomposeSelection"/>). A key as long
        /// as it or longer changes nothing. In a
        /// tuplet the key is read as the members' written value (D542). The pieces stand: this
        /// step does not merge them back (D497 is not applied to it); a later edit in the bar
        /// merges runs again as D497 says. One undo step; the first piece is selected. False
        /// when this lane does not hold the event.
        /// </summary>
        public bool TryDecomposeRest(ChannelEvent rest, MetricLength length)
        {
            if (rest is not (ZyRest or ZyArtifact) || length == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(rest.Channel)) return false;
            if (FindChannelBarForEvent(rest) == null) return false;

            var unitLength = InTupletOf(rest, length);
            ulong total = rest.MetricChronons ?? 0UL;
            ulong unit = unitLength.GetDurationInChronons();
            string kind = rest is ZyArtifact ? "artifact" : "rest";
            if (unit == 0 || unit >= total)
            {
                var vmNone = GetPianoRollViewModel();
                if (vmNone != null) vmNone.StatusText = $"Decompose: the {kind} is not longer than {length.GetDescription()}; nothing changed.";
                return true;   // ours, and nothing to do
            }

            _activeEdit = BeginEdit($"Decompose {kind}", rest.Channel);
            if (_activeEdit != null) _activeEdit.TidyChangedBars = null;   // the pieces stand (see above)
            var made = DecomposeRestEvent(rest, unitLength);
            RenderContent();

            try
            {
                TraceLogger.LogInspectorEvent("PianoRoll",
                    $"Decompose from keypad: {kind} ch{rest.Channel} {DescribeLength(total)} → {made.Count} of " +
                    $"{DescribeLength(unit)} ({unitLength.GetDescription()}) and the remainder.");
            }
            catch { }

            CommitActiveEdit();
            if (made.Count > 0) SetSelectionAndRender(made[0]);
            return true;
        }

        /// <summary>
        /// The core of <see cref="TryDecomposeRest"/>, with no undo step and no selection of its
        /// own: the rest or artifact is taken out and written again as pieces of
        /// <paramref name="unitLength"/> (the last the remainder). Returns the pieces in time order.
        /// </summary>
        private List<ChannelEvent> DecomposeRestEvent(ChannelEvent rest, MetricLength unitLength)
        {
            var made = new List<ChannelEvent>();
            var bar = FindChannelBarForEvent(rest);
            var measures = GetMeasuresList();
            if (bar == null || measures == null) return made;
            ulong total = rest.MetricChronons ?? 0UL;
            ulong unit = unitLength.GetDurationInChronons();
            if (unit == 0 || unit >= total) return made;

            bool artifact = rest is ZyArtifact;
            bool aMetric = bar is ChannelBar_AMetricVoice;
            int channel = rest.Channel;
            ulong start = rest.AbsoluteStartTime;
            ulong end = start + total;

            _selectedEvents.Remove(rest);
            bar.RemoveEvent(rest);
            for (ulong at = start; at < end; )
            {
                ulong piece = Math.Min(unit, end - at);
                var written = WriteRestSpan(channel, at, piece, piece == unit ? unitLength : null, artifact, measures, aMetric);
                if (written != null) made.Add(written);
                at += piece;
            }
            NotateTupletMembers(bar);
            return made;
        }
    }
}
