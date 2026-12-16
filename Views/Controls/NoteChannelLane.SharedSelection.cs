using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D561 (his order 2026-12-01: "Group selection has not been implemented in the notation
    /// window yet. Do that"): the lane's selection is one selection with the Notation's. Every
    /// change to it is announced through the view-model, one announcement for all the steps of
    /// one gesture, so the Notation draws the whole group; and a group made in the Notation
    /// (Shift+click, a box) is selected here as a box drawn in this lane selects it.
    /// </summary>
    public partial class NoteChannelLane
    {
        private bool _selectionAnnouncementPending;

        // The selection set changed: announce it once the gesture that changed it has finished.
        private void AnnounceSelectionChange()
        {
            if (_selectionAnnouncementPending) return;
            _selectionAnnouncementPending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
            {
                _selectionAnnouncementPending = false;
                GetPianoRollViewModel()?.AnnounceSelectedEvents();
            }));
        }

        /// <summary>
        /// Selects, as data, those of <paramref name="events"/> on the channels this lane draws,
        /// after clearing what it had selected unless <paramref name="additive"/>; then draws the
        /// lane again with them white, as after a box drawn here (the events need not be near
        /// the screen). The view-model's single-selection fields are the caller's: a group may
        /// lie across lanes. Returns how many events were added.
        /// </summary>
        internal int SelectFromAnotherSurface(IReadOnlyList<ChannelEvent> events, bool additive)
        {
            ExitChordEdit();   // D381
            if (!additive) ClearSelection();
            bool hadTone = _selectedChordTone != null;   // D562 first amendment: its white goes too
            SetSelectedChordTone(null);
            var drawn = ChannelIndices != null ? new HashSet<int>(ChannelIndices) : null;
            int added = 0;
            foreach (var e in events)
            {
                if (e == null || (drawn != null && !drawn.Contains(e.Channel))) continue;
                if (_selectedEvents.Add(e)) added++;
            }
            if (added > 0 || !additive || hadTone)
            {
                _selectedRects.Clear();
                RenderNotes();
            }
            // D452 first amendment: an open Event Data window follows, as after a box.
            SyncEventDialogToSelection(_selectedEvents.Count == 1 ? _selectedEvents.First() : null);
            return added;
        }
    }
}
