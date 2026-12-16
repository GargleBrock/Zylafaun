using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.ViewModels
{
    /// <summary>
    /// D561 (his order 2026-12-01: "Group selection has not been implemented in the notation
    /// window yet. Do that"): the selection of the piano roll as a GROUP, readable and settable
    /// by any surface that shows the roll's content. Until then only one selected note
    /// (<see cref="SelectedNote"/>) or rest (<see cref="SelectedRest"/>) was published, and a
    /// group made in the roll, or one the Notation could have made, had no place to stand.
    ///
    /// <para>The roll's lanes hold the selection. The roll answers
    /// <see cref="SelectedEventsSource"/> with what they hold and carries out
    /// <see cref="SelectEventsRequested"/>; with no roll attached (a caller with no window, a
    /// test), this view-model holds the group itself (D78).</para>
    /// </summary>
    public partial class PianoRollViewModel
    {
        /// <summary>Set by the piano roll: every event selected in its lanes.</summary>
        public Func<IReadOnlyList<ChannelEvent>>? SelectedEventsSource { get; set; }

        /// <summary>
        /// Set by the piano roll: selects the events in its lanes, added to what is selected
        /// (true) or in its place (false). True when the roll did it.
        /// </summary>
        public Func<IReadOnlyList<ChannelEvent>, bool, bool>? SelectEventsRequested { get; set; }

        // With no roll attached: the group last selected through SelectEvents, kept only while
        // the single-selection fields still say what they said when it was selected.
        private IReadOnlyList<ChannelEvent>? _groupWithoutRoll;
        private ZyNote? _groupWithoutRollNote;
        private ChannelEvent? _groupWithoutRollRest;

        /// <summary>
        /// Every event selected: the notes, chords, rests and artifacts of the roll's selection,
        /// in no particular order. Announced by a change notice of this name whenever the roll's
        /// selection changes; <see cref="SelectedNote"/> and <see cref="SelectedRest"/> announce
        /// a single selection as before.
        /// </summary>
        public IReadOnlyList<ChannelEvent> SelectedEvents
        {
            get
            {
                if (SelectedEventsSource is { } source) return source();
                if (_groupWithoutRoll != null
                    && ReferenceEquals(_groupWithoutRollNote, SelectedNote)
                    && ReferenceEquals(_groupWithoutRollRest, SelectedRest))
                    return _groupWithoutRoll;
                if (SelectedNote != null) return new ChannelEvent[] { SelectedNote };
                if (SelectedChord != null) return new ChannelEvent[] { SelectedChord };
                if (SelectedRest != null) return new[] { SelectedRest };
                return Array.Empty<ChannelEvent>();
            }
        }

        /// <summary>The roll's selection changed: the notice that <see cref="SelectedEvents"/> is new.</summary>
        public void AnnounceSelectedEvents() => OnPropertyChanged(nameof(SelectedEvents));

        /// <summary>
        /// Selects <paramref name="events"/>, added to the selection or in its place, as a
        /// Shift+click or a box does in the roll; an empty list in place of the selection clears
        /// it. Through the roll when one is attached, else held here.
        /// </summary>
        public void SelectEvents(IReadOnlyList<ChannelEvent> events, bool additive)
        {
            events ??= Array.Empty<ChannelEvent>();
            if (SelectEventsRequested?.Invoke(events, additive) == true)
            {
                AnnounceSelectedEvents();
                return;
            }

            var next = (additive ? SelectedEvents.Concat(events) : events)
                .Where(e => e != null).Distinct().ToList();
            if (next.Count == 1)
            {
                SelectedNote = next[0] as ZyNote;
                SelectedChord = next[0] as ZyChord;
                SelectedRest = next[0];
            }
            else if (next.Count == 0)
            {
                SelectedNote = null;
                SelectedChord = null;
                SelectedRest = null;
            }
            else
            {
                SelectedRest = null;   // D433: the rest keys act on a rest selected alone
            }
            _groupWithoutRoll = next;
            _groupWithoutRollNote = SelectedNote;
            _groupWithoutRollRest = SelectedRest;
            AnnounceSelectedEvents();
        }
    }
}
