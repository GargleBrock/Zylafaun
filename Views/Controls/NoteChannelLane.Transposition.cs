using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D577: what the strip of numbers over the keyboard needs of a lane. The strip moves the
    /// notes of every lane as one change, made and recorded by the view
    /// (<c>PianoRollView.Transposition.cs</c>); the lane says what it has selected and draws.
    /// </summary>
    public partial class NoteChannelLane
    {
        /// <summary>What is selected here for transposing: one tone of a chord selected alone, else the events selected.</summary>
        internal IReadOnlyCollection<ChannelEvent> SelectedForTransposing
            => _selectedChordTone is { } alone ? new ChannelEvent[] { alone.Tone } : _selectedEvents.ToList();

        /// <summary>
        /// Draws the notes at their present pitches, the selection kept. With
        /// <paramref name="finished"/>, an Event Data window open on one of them is brought up
        /// to date too, as after an arrow key.
        /// </summary>
        internal void ShowTransposedNotes(bool finished)
        {
            RenderNotes();
            if (!finished || _openEventDialog is not { IsVisible: true } || _dialogFollowsSelection) return;
            if (_selectedEvents.OfType<ZyNote>().FirstOrDefault() is { } note) _openEventDialog.UpdateEvent(note);
        }

        /// <summary>After an undo or a redo of a change the view recorded over every lane.</summary>
        internal void ShowRestoredNotes() => AfterUndoRestore();
    }
}
