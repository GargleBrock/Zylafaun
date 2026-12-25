using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Settings;
using RestKeyTarget = Zylafaun.ViewModels.PianoRollViewModel.RestKeyTarget;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D439 sixth amendment (his order 2026-12-24: "yes, rest and artifact keys too"): a rest key
    /// or an artifact key pressed with several notes selected does to every one of them what it
    /// does to one, under every entry of the keypad's list, as one undo step.
    /// </summary>
    public partial class NoteChannelLane
    {
        /// <summary>
        /// A rest or artifact key with a group selected, each member treated as it is alone:
        /// <list type="bullet">
        /// <item>a NOTE: under Insert, Resize and their "all" the rest goes before it and what
        /// follows moves; under Overwrite and Decompose the note's front becomes the rest
        /// (his order 2026-10-13);</item>
        /// <item>a CHORD becomes one rest of that length (D352);</item>
        /// <item>a RESTS-AND-ARTIFACTS group, no note or chord among them: each becomes what the
        /// key names, of that length (D433), or under Decompose, being of the key's own kind, is
        /// split (D439 third amendment). With a note or a chord among them they are left alone, as
        /// the length keys leave them;</item>
        /// <item>inside a TUPLET the key is the written value and nothing moves (D542).</item>
        /// </list>
        /// Where nothing moves, a rest stops where the next selected event on its channel begins,
        /// or where its tuplet ends. Returns how many were changed, or −1 when no group is
        /// selected here.
        /// </summary>
        public int TryGiveSelectionRests(MetricLength length, bool artifact)
        {
            if (length == null || (SelectedGroupMembers() ?? SelectedRestMembers()) is not { } members) return -1;
            var kind = artifact ? RestKeyTarget.Artifact : RestKeyTarget.Rest;
            string name = TargetName(kind);
            var mode = CurrentLengthenMode();
            bool splits = RowStreamModeSetting.Decomposes(CurrentStreamMode());

            var inPlace = new List<GroupMember>();
            var split = new List<GroupMember>();
            var movers = new List<GroupMember>();
            foreach (var m in members)
            {
                m.Written = InTupletOf(m.Head, length);
                ulong asked = Math.Max(MinStretchChronons, m.Written.GetDurationInChronons());
                bool ownKind = m.Head is ZyRest or ZyArtifact && m.Head is ZyArtifact == artifact;
                if (m.Head is ZyChord && FindChannelBarForEvent(m.Head) is ChannelBar_AMetricVoice) continue;
                if (ownKind && splits)
                {
                    if (asked < m.Length) split.Add(m);
                    continue;
                }
                if (ownKind && asked == m.Length) continue;

                if (mode == LengthenMode.Overwrite || m.InTuplet) { m.NewLength = asked; inPlace.Add(m); }
                else if (m.Head is ZyNote) { m.InsertedBefore = asked; m.InsertedKind = kind; movers.Add(m); }
                else { m.NewLength = asked; m.ReplacedBy = kind; movers.Add(m); }
            }
            int stopped = StopAtTheNextSelected(members.Where(m => m.InsertedBefore == 0 && m.ReplacedBy == null).ToList());

            var vm = GetPianoRollViewModel();
            int count = inPlace.Count + split.Count + movers.Count;
            if (count == 0)
            {
                if (vm != null) vm.StatusText = $"{length.GetDescription()} {name}: nothing selected was changed.";
                return 0;
            }

            var channels = members.Select(m => m.Channel).Distinct().ToList();
            var scope = mode == LengthenMode.PushAll ? GetCloseGapScopeChannels(channels) : new HashSet<int>(channels);
            int before = movers.Count(m => m.InsertedBefore > 0);
            int fronts = inPlace.Count(m => m.Head is ZyNote);
            int turned = count - before - fronts - split.Count;
            _activeEdit = BeginEdit(before > 0 ? $"Insert {name}s" : $"Change selection to {name}s", scope);
            // The pieces of a split stand (D439 second amendment): this step joins no rests (D497).
            if (_activeEdit != null && split.Count > 0) _activeEdit.TidyChangedBars = null;

            // Inside a tuplet first: it changes no time, so the movers' places still hold.
            ulong oldEnd = MaterialEnd();
            foreach (var m in inPlace) PutRestInPlace(m, artifact);
            foreach (var m in split)
            {
                foreach (var piece in DecomposeRestEvent(m.Head, m.Written)) _selectedEvents.Add(piece);
            }
            FillGrownMeasuresWithRests(oldEnd);

            if (mode == LengthenMode.PushAll)
                MoveWithGroup(movers, scope);
            else if (mode == LengthenMode.Push)
                foreach (int ch in channels)
                    MoveWithGroup(movers.Where(m => m.Channel == ch).ToList(), new[] { ch });

            // What the keypad held may have become a rest; the roll names the one left selected, if one is.
            if (vm?.SelectedNote is { } note && !_selectedEvents.Contains(note)) vm.SelectedNote = null;
            if (vm?.SelectedChord is { } chord && !_selectedEvents.Contains(chord)) vm.SelectedChord = null;
            if (vm?.SelectedRest is { } rest && !_selectedEvents.Contains(rest)) vm.SelectedRest = null;

            _selectedRects.Clear();
            RenderContent();

            string value = length.GetDescription();
            string said = string.Join("; ", new[]
            {
                before > 0 ? $"{before} {name}{(before == 1 ? "" : "s")} put in ({value}), one before each selected note" : null,
                fronts > 0 ? $"{fronts} selected note{(fronts == 1 ? "" : "s")} given a {name} in front ({value})" : null,
                turned > 0 ? $"{turned} selected {(members.Any(m => m.Head is ZyChord) ? "chord" : "rest or artifact")}{(turned == 1 ? "" : "s")} turned into {name}s ({value})" : null,
                split.Count > 0 ? $"{split.Count} {name}{(split.Count == 1 ? "" : "s")} split into pieces ({value})" : null
            }.Where(s => s != null)) + "."
                + (stopped == 0 ? "" : $" {stopped} stopped at the next selected note or the tuplet's end (nothing moves there).");
            if (vm != null) vm.StatusText = said;
            TraceLogger.LogInspectorEvent("PianoRoll", $"Keypad on a group, {CurrentStreamMode()}: {said}");

            CommitActiveEdit();
            return count;
        }

        /// <summary>
        /// D439 seventh amendment (his order 2026-12-25: "yes, every one of them"): a LENGTH key
        /// with rests and artifacts selected, no note or chord among them, turns every one into a
        /// note of that length on the row it is drawn on, as it turns one alone (D433), as one undo
        /// step. Under Insert, Resize and their "all" the whole of each becomes the note and what
        /// follows moves by the difference; under Overwrite and Decompose, and inside a tuplet,
        /// nothing moves: what is left of a longer rest stays, and a note longer than its rest
        /// stops where the next selected one begins, or where its tuplet ends.
        /// </summary>
        private int TurnRestsIntoNotes(List<GroupMember> members, MetricLength length)
        {
            var mode = CurrentLengthenMode();
            var rows = AnchorPitches();   // before anything changes: each note stands where its rest is seen
            foreach (var m in members)
            {
                m.Written = InTupletOf(m.Head, length);
                m.NewLength = Math.Max(MinStretchChronons, m.Written.GetDurationInChronons());
                m.ReplacedBy = RestKeyTarget.Note;
                m.Pitch = rows.GetValueOrDefault(m.Head, 60);
            }
            var inPlace = members.Where(m => mode == LengthenMode.Overwrite || m.InTuplet).ToList();
            var movers = members.Except(inPlace).ToList();
            int stopped = StopAtTheNextSelected(inPlace);

            var channels = members.Select(m => m.Channel).Distinct().ToList();
            var scope = mode == LengthenMode.PushAll ? GetCloseGapScopeChannels(channels) : new HashSet<int>(channels);
            _activeEdit = BeginEdit("Change selection to notes", scope);

            // Inside a tuplet first: it changes no time, so the movers' places still hold.
            ulong oldEnd = MaterialEnd();
            foreach (var m in inPlace)
            {
                ulong end = m.Start + m.NewLength;
                var bar = FindChannelBarForEvent(m.Head);
                EnsureMaterialLength(end);
                _selectedEvents.Remove(m.Head);
                ClearChannelSpan(m.Channel, m.Start, end);
                if (WriteGroupNote(m, m.Start) is { } made) _selectedEvents.Add(made);
                if (m.InTuplet) NotateTupletMembers(bar);
            }
            FillGrownMeasuresWithRests(oldEnd);

            if (mode == LengthenMode.PushAll)
                MoveWithGroup(movers, scope);
            else if (mode == LengthenMode.Push)
                foreach (int ch in channels)
                    MoveWithGroup(movers.Where(m => m.Channel == ch).ToList(), new[] { ch });

            var vm = GetPianoRollViewModel();
            if (vm?.SelectedRest is { } rest && !_selectedEvents.Contains(rest)) vm.SelectedRest = null;
            _selectedRects.Clear();
            RenderContent();

            string said = $"{members.Count} selected rests or artifacts turned into notes ({length.GetDescription()})."
                + (stopped == 0 ? "" : $" {stopped} stopped at the next selected one or the tuplet's end (nothing moves there).");
            if (vm != null) vm.StatusText = said;
            TraceLogger.LogInspectorEvent("PianoRoll", $"Keypad on a group, {CurrentStreamMode()}: {said}");

            CommitActiveEdit();
            return members.Count;
        }

        /// <summary>The note that replaces a selected rest, of the velocity one alone takes (<see cref="TryRetypeRest"/>); in tied parts over a bar line.</summary>
        private ZyNote? WriteGroupNote(GroupMember m, ulong at)
        {
            var made = NotePlacement.PlaceNote(GetMeasuresList()!, ActiveChannelCount(), at, m.Pitch, m.NewLength, velocity: 80, channel: m.Channel);
            if (made != null)
            {
                try { SplitNoteAtBarLinesIfMetric(made); } catch { }
            }
            return made;
        }

        /// <summary>The rests and artifacts selected as a group with no note or chord among them, in time order; null when there is none.</summary>
        private List<GroupMember>? SelectedRestMembers()
        {
            if (_selectedEvents.Count < 2 || ChannelIndices == null || GetPianoRollViewModel()?.SelectedChordTone != null) return null;
            if (_selectedEvents.Any(e => e is ZyNote or ZyChord)) return null;
            var members = _selectedEvents
                .Where(e => e is ZyRest or ZyArtifact && e.MetricChronons is > 0 && e.OwningBar != null)
                .OrderBy(e => e.AbsoluteStartTime).ThenBy(e => e.Channel)
                .Select(e => new GroupMember
                {
                    Head = e, Parts = new List<ChannelEvent> { e }, Start = e.AbsoluteStartTime,
                    Length = e.MetricChronons!.Value, NewLength = e.MetricChronons!.Value,
                    Written = MetricLength.Quarter, InTuplet = TupletEndOf(e) != null
                }).ToList();
            return members.Count == 0 ? null : members;
        }

        /// <summary>
        /// One member where nothing moves: a rest or artifact of its <see cref="GroupMember.NewLength"/>
        /// is written from its start. What is left of a note, or of a rest of the other kind,
        /// stands after it; what is left of a chord, or of a rest of the same kind, becomes an
        /// artifact, as with one alone. The rest takes the member's place in the selection.
        /// </summary>
        private void PutRestInPlace(GroupMember m, bool artifact)
        {
            ulong end = m.Start + m.NewLength, oldEnd = m.Start + m.Length;
            var bar = FindChannelBarForEvent(m.Head);
            bool aMetric = bar is ChannelBar_AMetricVoice;
            bool leavesArtifact = m.Head is ZyChord || (m.Head is not ZyNote && m.Head is ZyArtifact == artifact);
            EnsureMaterialLength(end);

            foreach (var part in m.Parts)
            {
                _selectedEvents.Remove(part);
                ulong partEnd = part.AbsoluteStartTime + (part.MetricChronons ?? 0UL);
                if (part.AbsoluteStartTime < end && partEnd > end) part.AlteredByUser = true;   // D141: the one cut short
            }
            if (m.Head is ZyChord first)
            {
                var chord = CollapseTiedChordChain(first);
                _selectedEvents.Remove(chord);
                FindChannelBarForEvent(chord)?.RemoveEvent(chord);
            }
            ClearChannelSpan(m.Channel, m.Start, leavesArtifact ? Math.Max(end, oldEnd) : end);

            var made = WriteRestSpan(m.Channel, m.Start, m.NewLength,
                m.Written.GetDurationInChronons() == m.NewLength ? m.Written : null,
                artifact, GetMeasuresList()!, aMetric);
            if (made != null) _selectedEvents.Add(made);
            if (leavesArtifact && end < oldEnd) FillSpanWithArtifacts(m.Channel, end, oldEnd);
            if (m.InTuplet) NotateTupletMembers(bar);
        }
    }
}
