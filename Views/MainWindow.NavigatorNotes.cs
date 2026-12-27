using System;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.ViewModels;

namespace Zylafaun.Views
{
    /// <summary>
    /// D515 first amendment (his words 2026-11-15: "We want some kind of object to terminate
    /// the edges that directly reference a note in the score to use as a click target. The
    /// action of that click target, would be to open the notation window if it was not open,
    /// load the score being worked on, and move the notation window's cursor to the note
    /// represented by the target in the tree."). Replaces D493's click, which brought the
    /// Piano Roll forward.
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>D508 fifteenth amendment: the score being worked on, the one the Piano Roll holds,
        /// where <paramref name="root"/> is the root of its own tree; else null.</summary>
        internal static Composition? ScoreWithTree(object? pianoRollContext, DeepStructureNode root) =>
            (pianoRollContext as PianoRollViewModel)?.Composition is { } score && ReferenceEquals(score.GenerativeTree, root) ? score : null;

        /// <summary>
        /// Finds in the score being worked on — the one the Piano Roll holds — the note the
        /// tree leaf <paramref name="leaf"/> stands for
        /// (<see cref="ComposedNoteLookup.NoteOfTreeLeaf"/>); opens the Notation window if no
        /// Notation stands open (one standing open is brought forward where it stands, D415
        /// sixth amendment) and loads that score into it; selects the note, which the
        /// Notation marks; and moves the cursor to the note's start, which the Notation's
        /// cursor line follows (D419). The Notation scrolls to show the note's whole line, every
        /// staff of it (D515 fourth amendment). The Piano Roll's tab is not brought forward. Returns
        /// false, and says so in the Inspector log, when no score is loaded or the score
        /// holds no such note.
        /// </summary>
        public bool ShowTreeNoteInNotation(DeepStructureNode root, DeepStructureNode leaf)
        {
            if (pianoRollView?.DataContext is not PianoRollViewModel vm || vm.Composition is null)
            {
                TraceLogger.LogInspectorEvent("Navigator", "No score is loaded, so the clicked note cannot be shown in the Notation.");
                return false;
            }

            var note = ComposedNoteLookup.NoteOfTreeLeaf(vm.Composition, root, leaf);
            if (note is null)
            {
                TraceLogger.LogInspectorEvent("Navigator",
                    $"No note {leaf.Name} in the loaded score where the clicked target stands: the note was moved or deleted, or another piece is loaded.");
                return false;
            }

            if (ShowNotationWhereItStands() is not { } notation)
            {
                TraceLogger.LogInspectorEvent("Navigator", "The Notation could not be opened for the clicked note.");
                return false;
            }

            vm.SelectedNote = note;
            notation.BringSelectionIntoView();   // D515 fourth amendment: also when it was selected already
            // After the Notation has loaded and laid out, so its line lands on the note.
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                pianoRollView.SeekToTicks(note.AbsoluteStartTime, centerInViewport: true, manual: false)));
            return true;
        }
    }
}
