using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views
{
    /// <summary>
    /// D555 (his order 2026-11-28): the keypad's Pitches page reaches the selection in the
    /// lanes; and D539 first amendment (the same order): Shift with the Up or Down arrow moves
    /// the selection down or up one channel.
    /// </summary>
    public partial class PianoRollView
    {
        /// <summary>The event the last Shift+arrow selected, so the next press keeps its starting time.</summary>
        private ChannelEvent? _channelStepPlaced;

        /// <summary>The start of the note selected when the first of a run of Shift+arrow presses was made.</summary>
        private ulong _channelStepAnchor;

        /// <summary>Hands the Pitches page's keys to the lanes (called where the other keypad requests are wired).</summary>
        private void WirePitchKeys(ViewModels.PianoRollViewModel vm)
        {
            vm.SelectionPitchLetterRequested = letter => EachLane(l => l.ApplyPitchLetter(letter));
            vm.SelectionAccidentalRequested = semitones =>
            {
                // D555 fourth amendment: the key lit for a note selected alone turns its accidental off.
                bool alone = NoteLanes().Sum(l => l.SelectedEvents.Count) == 1;
                return EachLane(l => l.ApplyAccidental(semitones, alone));
            };
            vm.SelectionHasPitchLetterTargets = () => NoteLanes().Any(l => l.HasPitchLetterTargets);
            vm.SelectionHasNotes = () => NoteLanes().Any(l => l.HasSelectedNotes);
            vm.WrittenNameOfNote = note => NoteLanes()
                .FirstOrDefault(l => l.SelectedEvents.Contains(note))?.WrittenNameOf(note);
        }

        private IEnumerable<NoteChannelLane> NoteLanes()
            => DeepHost == null ? Enumerable.Empty<NoteChannelLane>() : FindVisualChildren<NoteChannelLane>(DeepHost);

        /// <summary>Asks every lane; true when any acted (each lane's change is its own undo step).</summary>
        private bool EachLane(System.Func<NoteChannelLane, int> act)
        {
            bool any = false;
            foreach (var lane in NoteLanes().ToList())
                if (act(lane) > 0) any = true;
            return any;
        }

        /// <summary>
        /// D539 first amendment (his order 2026-11-28: "If the Shift key is pressed when the up
        /// or down arrow is pressed, the selection moves through the channels: down one channel
        /// with one click, and up one channel with one up-arrow click. The point selected should
        /// be as close to the same start time as the initially selected note (the one that was
        /// selected when the up or down arrow key was first pressed)."). The channels are taken
        /// in the roll's order, lane by lane, top to bottom; a channel holding nothing is passed
        /// over. In the next channel the event starting nearest that first note's start is
        /// selected — of two as near, the earlier — and the run keeps that time while each press
        /// selects what the last one did. At the first or last channel nothing happens.
        /// </summary>
        /// <summary>
        /// D539 second amendment: an arrow key pressed in another window that shows the
        /// roll's selection (the Notation) acts on it as in the roll — Up and Down move the
        /// selected notes a semitone, Shift with them moves the selection one channel, Left and
        /// Right step it to the event before or after. The keyboard stays where it was. False
        /// when the roll holds no selection, so the key goes on to that window.
        /// </summary>
        internal bool ArrowKeyFromAnotherSurface(System.Windows.Input.Key key, bool shift)
        {
            var lane = NoteLanes().FirstOrDefault(l => l.SelectedEvents.Count > 0);
            if (lane == null) return false;
            switch (key)
            {
                case System.Windows.Input.Key.Up:
                case System.Windows.Input.Key.Down:
                    bool down = key == System.Windows.Input.Key.Down;
                    if (shift) StepSelectionToNeighbourChannel(lane, down, takeKeyboard: false);
                    // D562: a group selected in the Notation can lie in several lanes; each
                    // lane's part moves (each lane's change is its own undo step, as EachLane).
                    else foreach (var holding in NoteLanes().Where(l => l.SelectedEvents.Count > 0).ToList())
                        holding.TransposeSelectedNotes(down ? -1 : 1);
                    return true;
                case System.Windows.Input.Key.Left:
                case System.Windows.Input.Key.Right:
                    if (shift) return false;
                    lane.StepSelectionInTime(later: key == System.Windows.Input.Key.Right);
                    return true;
                default:
                    return false;
            }
        }

        internal bool StepSelectionToNeighbourChannel(NoteChannelLane from, bool down, bool takeKeyboard = true)
        {
            var current = from.SelectedEvents.OrderBy(e => e.AbsoluteStartTime).FirstOrDefault();
            if (current == null) return false;
            if (!(from.SelectedEvents.Count == 1 && ReferenceEquals(current, _channelStepPlaced)))
                _channelStepAnchor = current.AbsoluteStartTime;

            var lanes = NoteLanes().ToList();
            var order = new List<int>();
            foreach (var lane in lanes)
                foreach (int ch in lane.ChannelIndices ?? (IReadOnlyList<int>)System.Array.Empty<int>())
                    if (!order.Contains(ch)) order.Add(ch);

            int at = order.IndexOf(current.Channel);
            if (at < 0) return false;
            for (int i = at + (down ? 1 : -1); i >= 0 && i < order.Count; i += down ? 1 : -1)
            {
                int channel = order[i];
                var lane = lanes.FirstOrDefault(l => l.ChannelIndices?.Contains(channel) == true);
                var target = lane?.NearestEventOnChannel(channel, _channelStepAnchor);
                if (lane == null || target == null) continue;
                if (!ReferenceEquals(lane, from)) from.ClearSelectionPublic();
                lane.SelectByChannelStep(target, takeKeyboard);
                _channelStepPlaced = target;
                return true;
            }
            return false;
        }
    }
}
