using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views
{
    /// <summary>
    /// D562 (his order 2026-12-01): the roll's operations the Notation offers — the Delete key
    /// and its menu, the right-click menus, a carry of the selection onto other voices (a move
    /// or, with Ctrl, a copy), Ctrl+click to make a note, the tuplet's removal by its bracket,
    /// Space to play and stop, and the bar-number lane's two windows. Each is the roll's own
    /// code, run on the roll's one selection, which the Notation shares (D561).
    /// </summary>
    public partial class PianoRollView
    {
        /// <summary>
        /// The Delete key pressed in another window: a selected chord tone goes (D178); else the
        /// delete menu (D259) opens over the whole selection, every lane's part of it, and on a
        /// pick every lane's selection is cleared. False when nothing is selected.
        /// </summary>
        internal bool DeleteKeyFromAnotherSurface()
        {
            var lanes = NoteLanes().ToList();
            if (lanes.FirstOrDefault(l => l.HasSelectedChordTone) is { } toneLane)
                return toneLane.DeleteSelectedChordToneFromAnotherSurface();

            var holding = lanes.Where(l => l.SelectedEvents.Count > 0).ToList();
            if (holding.Count == 0) return false;
            var seen = new HashSet<ChannelEvent>(ReferenceEqualityComparer.Instance);
            var targets = holding.SelectMany(l => l.SelectedEvents)
                .Where(e => e is not ZyArtifact && seen.Add(e))
                .OrderBy(e => e.AbsoluteStartTime).ThenBy(e => e.Channel).ToList();
            if (targets.Count == 0) return false;

            var menu = holding[0].PromptDeleteFromAnotherSurface(targets);
            if (menu != null && holding.Count > 1)
            {
                // The pick runs in the first lane, which clears its own part; the others follow
                // once the menu has closed, after the pick (a dismissal deletes nothing).
                menu.Closed += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (holding[0].SelectedEvents.Count > 0) return;
                    foreach (var lane in holding.Skip(1))
                    {
                        lane.ClearSelectionPublic();
                        lane.RenderContent();
                    }
                }), DispatcherPriority.Background);
            }
            return true;
        }

        /// <summary>The right-click menu the roll shows for <paramref name="evt"/>, at the pointer over <paramref name="target"/>.</summary>
        internal void ShowEventMenuFromAnotherSurface(UIElement target, ChannelEvent evt, int? pressedPitch)
            => LaneDrawing(evt.Channel)?.ShowEventMenuFromAnotherSurface(target, evt, pressedPitch);

        /// <summary>D460 third amendment: the Event Data window on one event, as the roll's double-click opens it.</summary>
        internal void OpenEventDataFromAnotherSurface(ChannelEvent evt)
            => LaneDrawing(evt.Channel)?.OpenEventDataByDoubleClick(evt);

        /// <summary>
        /// Carries the whole selection onto other channels (D219's transfer), each source channel
        /// onto the one <paramref name="sourceToDestination"/> names, at the same time and pitch;
        /// with <paramref name="copy"/> the events also stay where they were. One undo step; every
        /// lane drawn again and its selection cleared, as after the roll's own drag. False when
        /// nothing was selected or nothing written.
        /// </summary>
        internal bool TransferSelectionFromAnotherSurface(IReadOnlyDictionary<int, int> sourceToDestination, bool copy,
            long deltaChronons = 0)
        {
            var lanes = NoteLanes().ToList();
            var holding = lanes.Where(l => l.SelectedEvents.Count > 0).ToList();
            if (holding.Count == 0) return false;
            var seen = new HashSet<ChannelEvent>(ReferenceEqualityComparer.Instance);
            var events = holding.SelectMany(l => l.SelectedEvents)
                .Where(e => seen.Add(e) && sourceToDestination.ContainsKey(e.Channel))
                .OrderBy(e => e.AbsoluteStartTime).ThenBy(e => e.Channel).ToList();
            if (events.Count == 0) return false;

            var map = new Dictionary<int, IReadOnlyList<int>>();
            foreach (int source in events.Select(e => e.Channel).Distinct())
                map[source] = new[] { sourceToDestination[source] };
            bool written = holding[0].TransferFromAnotherSurface(events, new ChannelTransfer.Mapping(map), copy, deltaChronons);
            foreach (var lane in lanes)
            {
                if (!ReferenceEquals(lane, holding[0])) lane.ClearSelectionPublic();
                lane.RenderContent();
            }
            return written;
        }

        /// <summary>
        /// D569: the whole selection turned round in time as one passage (Transform ▸ Retrograde
        /// on the Notation's box-selection menu); see the lane's. Every lane drawn again and its
        /// selection cleared, as after a transfer. Returns the events as placed, else null with
        /// <paramref name="refusal"/> saying why nothing changed.
        /// </summary>
        internal List<ChannelEvent>? RetrogradeSelectionFromAnotherSurface(out string? refusal)
        {
            refusal = null;
            var lanes = NoteLanes().ToList();
            var holding = lanes.Where(l => l.SelectedEvents.Count > 0).ToList();
            if (holding.Count == 0)
            {
                refusal = "Nothing is selected.";
                return null;
            }
            var seen = new HashSet<ChannelEvent>(ReferenceEqualityComparer.Instance);
            var events = holding.SelectMany(l => l.SelectedEvents)
                .Where(e => seen.Add(e))
                .OrderBy(e => e.AbsoluteStartTime).ThenBy(e => e.Channel).ToList();
            var placed = holding[0].RetrogradeFromAnotherSurface(events, out refusal);
            if (placed == null) return null;
            foreach (var lane in lanes)
            {
                if (!ReferenceEquals(lane, holding[0])) lane.ClearSelectionPublic();
                lane.RenderContent();
            }
            return placed;
        }

        /// <summary>A note made as the roll's Ctrl+click makes one (the keypad's armed length); null when none was written.</summary>
        internal ZyNote? CreateNoteFromAnotherSurface(int channel, ulong chronon, int midi)
            => (LaneDrawing(channel) ?? NoteLanes().FirstOrDefault())?.CreateNoteFromAnotherSurface(channel, chronon, midi);

        /// <summary>The one whole tuplet a lane has selected (every member, nothing else), or null.</summary>
        internal (NoteChannelLane Lane, TupletGroups.Group Group)? SelectedWholeTupletFromAnotherSurface()
        {
            foreach (var lane in NoteLanes())
                if (lane.SelectedWholeTuplet() is { } group) return (lane, group);
            return null;
        }

        /// <summary>
        /// D562 first amendment (7b): one tone of a chord selected by itself, as the roll's
        /// double-click selects it; every other lane's selection cleared. False with no lane.
        /// </summary>
        internal bool SelectChordToneFromAnotherSurface(ZyChord chord, ZyNote tone)
        {
            var lane = LaneDrawing(chord.Channel);
            if (lane == null) return false;
            foreach (var other in NoteLanes().ToList())
                if (!ReferenceEquals(other, lane) && other.SelectedEvents.Count > 0) other.ClearSelectionPublic();
            lane.SelectChordToneFromAnotherSurface(chord, tone);
            return true;
        }

        /// <summary>D562 first amendment (7b): the roll's work after a chord tone's pitch has changed; see the lane's.</summary>
        internal void FinishChordToneMoveFromAnotherSurface(ZyChord chord, ZyNote tone, int originalMidi)
            => LaneDrawing(chord.Channel)?.FinishChordToneMoveFromAnotherSurface(chord, tone, originalMidi);

        /// <summary>
        /// D562 first amendment (9b): a plain click on the note of a selected rest-and-note pair
        /// fuses them, as in the roll (D548). False when the selection is not such a pair.
        /// </summary>
        internal bool FuseRestIntoNoteFromAnotherSurface(ZyNote note)
            => LaneDrawing(note.Channel)?.TryFuseRestIntoNote(note) == true;

        /// <summary>Space pressed in another window: the roll plays, or stops (D498's toggle).</summary>
        internal void ToggleRunStopFromAnotherSurface() => ToggleRunStop_Click(this, new RoutedEventArgs());

        /// <summary>The lane drawing <paramref name="channel"/>, else the first lane.</summary>
        private NoteChannelLane? LaneDrawing(int channel)
        {
            var lanes = NoteLanes().ToList();
            return lanes.FirstOrDefault(l => l.ChannelIndices?.Contains(channel) == true)
                ?? lanes.FirstOrDefault(l => l.ChannelIndices == null)
                ?? lanes.FirstOrDefault();
        }
    }
}
