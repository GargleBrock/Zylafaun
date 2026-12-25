using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Settings;
using Zylafaun.ViewModels;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D439 fifth amendment (his order 2026-12-24: "yes, all selected notes"): a length key or a
    /// dot key pressed with several notes selected acts on every one of them, under every entry
    /// of the keypad's list, as one undo step. Until then only Decompose did
    /// (<see cref="TryDecomposeSelection"/>); the other entries changed the first note clicked,
    /// or nothing after a box.
    /// </summary>
    public partial class NoteChannelLane
    {
        /// <summary>One selected note or chord, its tied parts counted as one.</summary>
        private sealed class GroupMember
        {
            public required ChannelEvent Head;
            public required List<ChannelEvent> Parts;
            public ulong Start, Length, NewLength, InsertedBefore;
            public required MetricLength Written;
            public bool InTuplet;

            /// <summary>What goes in before it, when something does (<see cref="InsertedBefore"/>).</summary>
            public PianoRollViewModel.RestKeyTarget InsertedKind = PianoRollViewModel.RestKeyTarget.Note;

            /// <summary>What of the new length takes its place; null when it stays itself.</summary>
            public PianoRollViewModel.RestKeyTarget? ReplacedBy;

            /// <summary>The pitch it takes when a note replaces it: the row the rest is drawn on.</summary>
            public int Pitch;

            public int Channel => Head.Channel;
            public bool Changes => NewLength != Length || ReplacedBy != null;
        }

        /// <summary>
        /// The notes and chords selected as a group, in time order, or null when there is no group:
        /// fewer than two things selected with the keypad holding the one (its own route takes the
        /// key), one note of a chord selected by itself, or only rests and artifacts selected.
        /// </summary>
        private List<GroupMember>? SelectedGroupMembers()
        {
            if (_selectedEvents.Count < 2 || ChannelIndices == null) return null;
            var vm = GetPianoRollViewModel();
            if (vm?.SelectedChordTone != null) return null;
            if (!SelectedGroup.IsGroup(_selectedEvents.ToList()) && (vm?.SelectedNote != null || vm?.SelectedChord != null))
                return null;

            var members = new List<GroupMember>();
            var counted = new HashSet<ChannelEvent>(ReferenceEqualityComparer.Instance);
            foreach (var onChannel in _selectedEvents.Where(e => e is ZyNote or ZyChord).ToList()
                         .GroupBy(e => e.Channel))
            {
                List<ZyNote>? ordered = null;
                foreach (var evt in onChannel.OrderBy(e => e.AbsoluteStartTime))
                {
                    if (counted.Contains(evt) || evt.MetricChronons is not > 0) continue;
                    var parts = TiedPartsOf(evt, ref ordered);
                    foreach (var p in parts) counted.Add(p);
                    ulong length = 0;
                    foreach (var p in parts) length += p.MetricChronons ?? 0UL;
                    members.Add(new GroupMember
                    {
                        Head = parts[0], Parts = parts, Start = parts[0].AbsoluteStartTime,
                        Length = length, NewLength = length, Written = MetricLength.Quarter,
                        InTuplet = TupletEndOf(parts[0]) != null
                    });
                }
            }
            return members.Count == 0 ? null : members.OrderBy(m => m.Start).ThenBy(m => m.Channel).ToList();
        }

        /// <summary>The tied parts of a note or a chord, first to last; the event alone when it is not tied.</summary>
        private List<ChannelEvent> TiedPartsOf(ChannelEvent evt, ref List<ZyNote>? orderedOnChannel)
        {
            if (evt is ZyNote note && (note.Tie & TieFlags.Both) != 0)
            {
                orderedOnChannel ??= OrderedNotesOnChannel(note.Channel);
                return CollectTiedChain(note, orderedOnChannel).Cast<ChannelEvent>().ToList();
            }
            if (evt is ZyChord chord && chord.Tie != TieFlags.None)
                return CollectTiedChordChain(chord).Cast<ChannelEvent>().ToList();
            return new List<ChannelEvent> { evt };
        }

        /// <summary>
        /// A length key with a group selected. Under Insert and Insert all a note of that length,
        /// of its own pitch, goes before each selected note, and a selected chord takes the length
        /// (as one chord does there); under Resize, Resize all and Overwrite each takes the length.
        /// A member of a tuplet takes it as its written value (D542). Rests and artifacts selected
        /// with notes or chords are left alone; selected by themselves, each becomes a note
        /// (<see cref="TurnRestsIntoNotes"/>). Returns how many were changed, or −1 when no group
        /// is selected here.
        /// </summary>
        public int TrySetSelectionLength(MetricLength length)
        {
            if (length == null) return -1;
            if (SelectedGroupMembers() is not { } members)
                return SelectedRestMembers() is { } rests ? TurnRestsIntoNotes(rests, length) : -1;
            bool inserts = RowStreamModeSetting.Inserts(CurrentStreamMode());
            foreach (var m in members)
            {
                if (inserts && m.Head is ZyNote)
                {
                    m.Written = length;
                    m.InsertedBefore = Math.Max(MinStretchChronons, length.GetDurationInChronons());
                    continue;
                }
                m.Written = InTupletOf(m.Head, length);
                m.NewLength = Math.Max(MinStretchChronons, m.Written.GetDurationInChronons());
            }
            return ChangeGroup(members, inserts ? "Insert notes" : "Change note lengths", length.GetDescription());
        }

        /// <summary>
        /// A dot key with a group selected, as on the row pad (D388 fourth amendment, D390
        /// fourteenth amendment): each keeps its own value and takes that many dots; when every
        /// one already carries that many, all lose them. One whose length is no single written
        /// value is left alone. Returns as <see cref="TrySetSelectionLength"/> does.
        /// </summary>
        public int TryToggleSelectionDots(int dots)
        {
            if (SelectedGroupMembers() is not { } members) return -1;
            var written = new Dictionary<GroupMember, MetricLength>();
            foreach (var m in members)
            {
                MetricLength? now = m.Parts.Count > 1 ? (Duration.TryExactWrittenValue(m.Length, out var whole) ? whole : null)
                    : m.Head is ZyChord chord ? chord.MetricLength ?? chord.GetMetricLengthSynced()
                    : m.Head.GetMetricLengthSynced();
                if (now != null) written[m] = now;
            }
            int given = written.Count > 0 && written.Values.All(w => w.Dots == dots) ? 0 : dots;
            foreach (var (m, now) in written)
            {
                m.Written = new MetricLength(now.BaseNote, given, now.TupletDivisor, now.TupletNotes);
                m.NewLength = Math.Max(MinStretchChronons, m.Written.GetDurationInChronons());
            }
            return ChangeGroup(members, "Change note dots",
                given switch { 0 => "its value with no dots", 1 => "one dot", _ => $"{given} dots" });
        }

        /// <summary>
        /// The one edit both keys make: the lengths and insertions asked for, carried out by the
        /// list's entry. Under Overwrite nothing moves, so a note made longer stops where the next
        /// selected note on its channel begins, or where its tuplet ends.
        /// </summary>
        private int ChangeGroup(List<GroupMember> members, string description, string given)
        {
            var mode = CurrentLengthenMode();
            int stopped = mode == LengthenMode.Overwrite ? StopAtTheNextSelected(members) : 0;
            var vm = GetPianoRollViewModel();
            string stoppedText = stopped == 0 ? ""
                : $" {stopped} stopped at the next selected note or the tuplet's end (nothing moves under Overwrite).";
            int count = members.Count(m => m.Changes || m.InsertedBefore > 0);
            if (count == 0)
            {
                if (vm != null) vm.StatusText = $"{given}: no selected note was changed." + stoppedText;
                return 0;
            }

            var channels = members.Select(m => m.Channel).Distinct().ToList();
            var moving = mode == LengthenMode.PushAll ? GetCloseGapScopeChannels(channels) : new HashSet<int>(channels);
            _activeEdit = BeginEdit(description, moving);

            if (mode == LengthenMode.Overwrite)
                foreach (var m in members.Where(m => m.Changes)) SetLengthInPlace(m);
            else if (mode == LengthenMode.PushAll)
                MoveWithGroup(members, moving);
            else
                foreach (int ch in channels)
                    MoveWithGroup(members.Where(m => m.Channel == ch).ToList(), new[] { ch });

            foreach (var bar in members.Where(m => m.InTuplet).Select(m => m.Head.OwningBar).Distinct().ToList())
                NotateTupletMembers(bar);

            // The first note clicked may have been a tied part that is written anew.
            if (vm?.SelectedNote is { OwningBar: null } gone)
                vm.SelectedNote = members.FirstOrDefault(m => m.Parts.Any(p => ReferenceEquals(p, gone)))?.Head as ZyNote;

            _selectedRects.Clear();
            RenderContent();

            int inserted = members.Count(m => m.InsertedBefore > 0), changed = members.Count(m => m.Changes);
            string said = string.Join("; ", new[]
            {
                inserted > 0 ? $"{inserted} note{(inserted == 1 ? "" : "s")} inserted ({given}), one before each selected note" : null,
                changed > 0 ? $"{changed} selected note{(changed == 1 ? "" : "s")} or chord{(changed == 1 ? "" : "s")} given {given}" : null
            }.Where(s => s != null)) + "." + stoppedText;
            if (vm != null) vm.StatusText = said;
            TraceLogger.LogInspectorEvent("PianoRoll", $"Keypad on a group, {CurrentStreamMode()}: {said}");

            CommitActiveEdit();
            return count;
        }

        /// <summary>Limits each lengthened member to what stands before the next selected one; returns how many were limited.</summary>
        private static int StopAtTheNextSelected(List<GroupMember> members)
        {
            int stopped = 0;
            foreach (var onChannel in members.GroupBy(m => m.Channel))
            {
                var line = onChannel.OrderBy(m => m.Start).ToList();
                for (int i = 0; i < line.Count; i++)
                {
                    var m = line[i];
                    if (m.NewLength <= m.Length) continue;
                    ulong end = m.Start + m.NewLength;
                    if (i + 1 < line.Count) end = Math.Min(end, line[i + 1].Start);
                    if (m.InTuplet && TupletEndOf(m.Head) is ulong tupletEnd) end = Math.Min(end, tupletEnd);
                    ulong allowed = Math.Max(m.Length, end - m.Start);
                    if (allowed == m.NewLength) continue;
                    m.NewLength = allowed;
                    stopped++;
                }
            }
            return stopped;
        }

        /// <summary>
        /// Overwrite, one member: longer, it is written over what follows it on its channel;
        /// shorter, the time it gives up goes to what follows (D440). Nothing moves.
        /// </summary>
        private void SetLengthInPlace(GroupMember m)
        {
            if (m.Head is ZyNote head)
            {
                var chain = m.Parts.Cast<ZyNote>().ToList();
                if (m.NewLength > m.Length) MakeRoomForLengthenedNote(chain, m.NewLength - m.Length, LengthenMode.Overwrite);
                ApplyLogicalNoteLength(head, chain, m.NewLength);
            }
            else if (m.Head is ZyChord first)
            {
                var chord = CollapseTiedChordChain(first);
                EnsureMaterialLength(m.Start + m.NewLength);
                if (m.NewLength > m.Length) ClearChannelSpan(m.Channel, m.Start + m.Length, m.Start + m.NewLength);
                GiveChordLength(chord, m);
                SplitChordAtBarLines(chord);
            }
            if (m.NewLength < m.Length)
                FillShortenedGap(m.Channel, m.Start + m.NewLength, m.Start + m.Length, gapAfterNote: true);
        }

        private static void GiveChordLength(ZyChord chord, GroupMember m)
        {
            chord.MetricChronons = m.NewLength;
            chord.MetricLength = m.Written.GetDurationInChronons() == m.NewLength ? m.Written : chord.GetMetricLengthSynced();
            foreach (var tone in chord.Notes) tone.MetricChronons = m.NewLength;
            chord.AlteredByUser = true;
        }

        /// <summary>
        /// Insert and Resize (one channel) and their "all" (every channel in
        /// <paramref name="scope"/>): the changed members are taken out of their bars, everything
        /// else on those channels goes once to the place <see cref="GroupLengthPlan"/> gives it,
        /// cut at the bar lines it now crosses, and the members are written back at their new
        /// places and lengths with the inserted notes before them. A note sounding across an
        /// opened time keeps its length and its ties; one in time taken out loses that part (D439
        /// fourth amendment). Time left open becomes artifacts (D107), or, after a shortened
        /// member, what D440 says; bars the piece grew by are filled with rests.
        /// </summary>
        private void MoveWithGroup(List<GroupMember> members, ICollection<int> scope)
        {
            var measures = GetMeasuresList();
            if (measures == null || members.Count == 0) return;
            var plan = new GroupLengthPlan(members
                .Select(m => new GroupLengthPlan.Item(m.Channel, m.Start, m.Length, m.NewLength, m.InsertedBefore)).ToList());
            ulong oldEnd = MaterialEnd();
            static ulong EndOf(ChannelEvent e) => e.AbsoluteStartTime + (e.MetricChronons ?? 0UL);

            var channelEnd = new Dictionary<int, ulong>();
            foreach (int ch in scope)
                foreach (var evt in EventsOnChannel(ch, measures))
                    channelEnd[ch] = Math.Max(channelEnd.GetValueOrDefault(ch), EndOf(evt));

            var changed = members.Where(m => m.Changes).ToList();
            foreach (var m in changed)
            {
                if (m.Head is ZyChord first) m.Head = CollapseTiedChordChain(first);
                foreach (var part in m.Parts)
                {
                    if (!ReferenceEquals(part, m.Head)) _selectedEvents.Remove(part);
                    part.OwningBar?.RemoveEvent(part);
                }
                if (m.Head is ZyNote head) ClearTieFlag(head, TieFlags.Right);
            }

            // Where everything else goes, worked out before anything is moved.
            var moves = new List<(ChannelEvent Event, ulong Start, ulong Length)>();
            var gone = new List<ChannelEvent>();
            foreach (int ch in scope)
            {
                List<ZyNote>? ordered = null;
                var counted = new HashSet<ChannelEvent>(ReferenceEqualityComparer.Instance);
                foreach (var evt in EventsOnChannel(ch, measures)
                             .Where(e => e.AbsoluteStartTime >= plan.Begin || EndOf(e) > plan.Begin)
                             .OrderBy(e => e.AbsoluteStartTime).ToList())
                {
                    if (!counted.Add(evt)) continue;
                    if (evt.MetricChronons is not > 0)
                    {
                        bool closes = evt is SpanMarker { Boundary: SpanBoundary.Close };
                        moves.Add((evt, plan.StartAt(evt.AbsoluteStartTime, beforeInserted: closes), 0));
                        continue;
                    }
                    var parts = TiedPartsOf(evt, ref ordered);
                    ulong at = plan.StartAt(parts[0].AbsoluteStartTime);
                    var kept = new List<ChannelEvent>();
                    foreach (var part in parts)
                    {
                        counted.Add(part);
                        ulong length = part.MetricChronons ?? 0UL;
                        length -= plan.TakenFrom(part.AbsoluteStartTime, part.AbsoluteStartTime + length);
                        if (length == 0) { gone.Add(part); continue; }
                        moves.Add((part, at, length));
                        kept.Add(part);
                        at += length;
                    }
                    if (kept.Count > 0 && !ReferenceEquals(kept[0], parts[0])) UntieSide(kept[0], TieFlags.Left);
                    if (kept.Count > 0 && !ReferenceEquals(kept[^1], parts[^1])) UntieSide(kept[^1], TieFlags.Right);
                    if (kept.Count == 0 && evt is ZyNote alone && parts.Count == 1) BreakTiesToNeighbors(alone);
                    if (kept.Count == 0 && evt is ZyChord emptied) SeverChordToneTiesToNotes(emptied);
                }
            }
            // A tuplet whose whole time was taken out leaves no brace behind.
            foreach (var marks in moves.Where(m => m.Event is ZyTuplet).GroupBy(m => ((ZyTuplet)m.Event).SpanId).ToList())
                if (marks.Count() == 2 && marks.First().Start == marks.Last().Start
                    && marks.First().Event.AbsoluteStartTime != marks.Last().Event.AbsoluteStartTime)
                    gone.AddRange(marks.Select(m => m.Event));

            foreach (var evt in gone)
            {
                _selectedEvents.Remove(evt);
                evt.OwningBar?.RemoveEvent(evt);
            }
            var lost = new HashSet<ChannelEvent>(gone, ReferenceEqualityComparer.Instance);
            moves = moves.Where(m => !lost.Contains(m.Event)
                                     && (m.Start != m.Event.AbsoluteStartTime || m.Length != (m.Event.MetricChronons ?? 0UL)))
                .OrderBy(m => m.Start).ToList();
            foreach (var (evt, _, _) in moves) evt.OwningBar?.RemoveEvent(evt);

            ulong needed = moves.Count == 0 ? 0UL : moves.Max(m => m.Start + m.Length);
            foreach (var m in members) needed = Math.Max(needed, plan.StartAt(m.Start) + m.NewLength);
            EnsureMaterialLength(needed);
            measures = GetMeasuresList()!;

            foreach (var (evt, start, length) in moves)
            {
                if (length > 0 && length != evt.MetricChronons)
                {
                    evt.MetricChronons = length;
                    if (evt is ZyChord chord)
                        foreach (var tone in chord.Notes) tone.MetricChronons = length;
                }
                if (evt is ZyTuplet { Boundary: SpanBoundary.Close } || !PlaceEventAtChronon(evt, start))
                    PlaceMarkAtItsEnd(evt, start, measures);
            }
            foreach (var (evt, _, length) in moves)
                if (length > 0) CutAtBarLines(evt);

            foreach (var m in changed)
            {
                ulong start = plan.StartAt(m.Start);
                // A bar the piece grew by comes filled with artifacts; the parts tied over a bar
                // line are written over nothing, so the time is emptied first.
                ClearChannelSpan(m.Channel, start, start + m.NewLength);
                if (m.ReplacedBy is { } kind)
                {
                    _selectedEvents.Remove(m.Head);
                    var made = kind == PianoRollViewModel.RestKeyTarget.Note ? WriteGroupNote(m, start)
                        : WriteGroupRest(m, start, m.NewLength, kind, measures);
                    if (made != null) _selectedEvents.Add(made);
                }
                else if (m.Head is ZyChord chord)
                {
                    GiveChordLength(chord, m);
                    PlaceEventAtChronon(chord, start);
                    SplitChordAtBarLines(chord);
                }
                else if (m.Head is ZyNote head)
                {
                    head.MetricChronons = m.NewLength;
                    head.AlteredByUser = true;
                    PlaceEventAtChronon(head, start);
                    try { SplitNoteAtBarLinesIfMetric(head); } catch { }
                }
            }
            foreach (var m in members.Where(m => m.InsertedBefore > 0))
            {
                if (m.Head is not ZyNote before) continue;
                ulong at = plan.StartAt(m.Start) - m.InsertedBefore;
                ClearChannelSpan(m.Channel, at, at + m.InsertedBefore);
                if (m.InsertedKind != PianoRollViewModel.RestKeyTarget.Note)
                {
                    WriteGroupRest(m, at, m.InsertedBefore, m.InsertedKind, measures);
                    continue;
                }
                var placed = NotePlacement.PlaceNote(measures, ActiveChannelCount(), at,
                    before.MidiNoteNum, m.Written, velocity: before.Velocity, channel: before.Channel);
                if (placed != null)
                {
                    try { SplitNoteAtBarLinesIfMetric(placed); } catch { }
                }
            }

            // The time a chord or a rest gives up in turning into something else is an artifact (D440 (e)): filled below.
            foreach (var m in changed.Where(m => m.NewLength < m.Length && m.ReplacedBy == null))
                FillShortenedGap(m.Channel, plan.StartAt(m.Start) + m.NewLength,
                    plan.StartAt(m.Start + m.Length, beforeInserted: true), gapAfterNote: true);

            bool ametric = GetPianoRollViewModel()?.IsActiveAssetAmetric == true;
            foreach (int ch in scope)
            {
                if (!channelEnd.TryGetValue(ch, out ulong end)) continue;
                if (measures[0].GetChannelBar(ch) is null or ChannelBar_Annotation or ChannelBar_Tempo) continue;
                foreach (var evt in EventsOnChannel(ch, measures)) end = Math.Max(end, EndOf(evt));
                foreach (var (from, to) in ComputeHolesInSpan(ch, plan.Begin, end))
                {
                    if (ametric) AddSpanningFill(ch, from, to - from, restFill: false);
                    else FillSpanWithArtifacts(ch, from, to);
                }
            }
            FillGrownMeasuresWithRests(oldEnd);
        }

        private ChannelEvent? WriteGroupRest(GroupMember m, ulong at, ulong length, PianoRollViewModel.RestKeyTarget kind, List<Measure> measures)
            => WriteRestSpan(m.Channel, at, length, m.Written, kind == PianoRollViewModel.RestKeyTarget.Artifact, measures,
                measures.FirstOrDefault(b => at >= b.StartTime && at < b.StartTime + b.Duration)?.GetChannelBar(m.Channel) is ChannelBar_AMetricVoice);

        private static void TieTogether(ChannelEvent before, ChannelEvent after)
        {
            if (before is ZyNote m && after is ZyNote n) { m.TiedRight = true; n.TiedLeft = true; }
            else if (before is ZyChord c && after is ZyChord d) { c.Tie |= TieFlags.Right; d.Tie |= TieFlags.Left; }
        }

        private static void UntieSide(ChannelEvent evt, TieFlags side)
        {
            if (evt is ZyNote note) ClearTieFlag(note, side);
            else if (evt is ZyChord chord) chord.Tie &= ~side;
        }

        /// <summary>
        /// Puts a lengthless mark into the bar that ENDS at or after its time: a tuplet's closing
        /// mark stands in the bar of its members, also when that is the bar's last instant.
        /// </summary>
        private void PlaceMarkAtItsEnd(ChannelEvent mark, ulong at, List<Measure> measures)
        {
            var measure = measures.FirstOrDefault(m => at > m.StartTime && at <= m.StartTime + m.Duration);
            if (measure == null) return;
            mark.AbsoluteStartTime = at;
            mark.StartTime = at - measure.StartTime;
            mark.MeasureNumber = measure.MeasureNumber;
            mark.Composition = Composition;
            measure.GetChannelBar(mark.Channel)?.AddEvent(mark);
        }
    }
}
