using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Two entries of the right-click menu on an event, his order of 2026-12-15:
    /// "Mark as Set by User" (D141 sixth amendment: the mark is given explicitly, never by a
    /// click) and "Empty the Channel", with its submenu "Fill with Rests" / "Fill with
    /// Artifacts" (D584). The work is done by <see cref="UserSetMark"/> and
    /// <see cref="ChannelEmptying"/>; this file adds the menu entries, the question asked
    /// before a channel is emptied, and the undo step. Between the two, "Select All Events in
    /// Channel" (D587, his order 2026-12-16).
    /// </summary>
    public partial class NoteChannelLane
    {
        /// <summary>
        /// The events a menu opened on <paramref name="clicked"/> acts on: the whole selection
        /// when the event is part of a selection of several, else the event alone.
        /// </summary>
        private List<ChannelEvent> MenuTargets(ChannelEvent clicked)
            => _selectedEvents.Contains(clicked) && _selectedEvents.Count > 1
                ? _selectedEvents.ToList()
                : new List<ChannelEvent> { clicked };

        /// <summary>
        /// Adds "Mark as Set by User" and "Empty the Channel" to an event's right-click menu.
        /// The mark is left out when nothing the menu acts on can take it (artifacts only).
        /// </summary>
        private void AddMarkAndEmptyItems(ContextMenu menu, ChannelEvent clicked)
        {
            var targets = MenuTargets(clicked);
            var markable = targets.Where(UserSetMark.CanBeMarked).ToList();
            if (markable.Count > 0)
            {
                bool allSet = markable.All(UserSetMark.IsSetByUser);
                var markItem = new MenuItem
                {
                    Header = targets.Count > 1 ? $"Mark as Set by User ({targets.Count} events)" : "Mark as Set by User",
                    IsEnabled = !allSet,
                    ToolTip = allSet
                        ? "Already set by you."
                        : "Marks this event, or the selected group, as set by you."
                };
                markItem.Click += (_, _) => MarkSetByUser(targets);
                menu.Items.Add(markItem);
            }

            int channel = clicked.Channel;

            // D587 (his order 2026-12-16): below Mark as Set by User, the whole channel selected.
            var selectChannelItem = new MenuItem
            {
                Header = "Select All Events in Channel",
                ToolTip = "Selects every note, chord, rest and artifact of this channel."
            };
            selectChannelItem.Click += (_, _) => SelectAllEventsInChannel(channel);
            menu.Items.Add(selectChannelItem);

            var emptyItem = new MenuItem
            {
                Header = "Empty the Channel",
                ToolTip = "Removes every note and rest of this channel; asks first."
            };
            var restsItem = new MenuItem
            {
                Header = "Fill with Rests",
                ToolTip = "Each bar of the emptied channel becomes one rest."
            };
            restsItem.Click += (_, _) => EmptyChannel(channel, fillWithRests: true);
            var artifactsItem = new MenuItem
            {
                Header = "Fill with Artifacts",
                ToolTip = "Each bar of the emptied channel becomes one artifact."
            };
            artifactsItem.Click += (_, _) => EmptyChannel(channel, fillWithRests: false);
            emptyItem.Items.Add(restsItem);
            emptyItem.Items.Add(artifactsItem);
            menu.Items.Add(emptyItem);
        }

        /// <summary>
        /// D587: selects every note, chord, rest and artifact of <paramref name="channel"/> that
        /// has a length, in place of what was selected, in every lane of the roll and in the
        /// Notation (D561). A-metric events and chron lines are left out, as a box leaves them.
        /// Returns how many events are selected.
        /// </summary>
        internal int SelectAllEventsInChannel(int channel)
        {
            var measures = GetMeasuresList();
            if (measures == null) return 0;
            var events = measures.SelectMany(m => m.GetAllEvents())
                .Where(e => e.Channel == channel && e.MetricChronons.HasValue
                            && e is ZyNote or ZyChord or ZyRest or ZyArtifact)
                .Distinct()
                .OrderBy(e => e.AbsoluteStartTime)
                .ToList<ChannelEvent>();

            var vm = GetPianoRollViewModel();
            if (vm != null) vm.SelectEvents(events, additive: false);
            else SelectFromAnotherSurface(events, additive: false);

            string name = Composition?.GetChannelMetadata(channel)?.Name is { Length: > 0 } n
                ? $"\"{n}\"" : $"channel {channel}";
            if (vm != null)
                vm.StatusText = events.Count == 1
                    ? $"1 event of {name} selected."
                    : $"{events.Count} events of {name} selected.";
            try
            {
                TraceLogger.LogInspectorEvent("PianoRoll",
                    $"Select All Events in Channel: {events.Count} event(s) of {name} selected.");
            }
            catch { }
            return events.Count;
        }

        /// <summary>
        /// D141 sixth amendment: marks the events as set by the user, in one undo step. A note
        /// tied over bar lines is one sound and takes the mark whole, as does a tied chord.
        /// </summary>
        private void MarkSetByUser(List<ChannelEvent> targets)
        {
            var whole = new List<ChannelEvent>();
            foreach (var evt in targets)
            {
                if (evt is ZyNote note && (HasTie(note, TieFlags.Left) || HasTie(note, TieFlags.Right)))
                {
                    var ordered = EnumerateChannelNotes(note.Channel)
                        .Where(n => n.MetricChronons is > 0)
                        .OrderBy(n => n.AbsoluteStartTime)
                        .ThenBy(n => n.EventId)
                        .ToList();
                    whole.AddRange(CollectTiedChain(note, ordered));
                }
                else if (evt is ZyChord chord && chord.Tie != TieFlags.None)
                    whole.AddRange(CollectTiedChordChain(chord));
                else
                    whole.Add(evt);
            }

            var edit = BeginEdit("Mark as set by user", whole.Select(e => e.Channel).Distinct());
            int marked = UserSetMark.Mark(whole);
            if (marked == 0) { edit?.Abandon(); return; }
            edit?.Commit();

            if (_openEventDialog?.CurrentEvent is { } shown && whole.Contains(shown))
                _openEventDialog.UpdateEvent(shown);
            var vm = GetPianoRollViewModel();
            if (vm != null)
                vm.StatusText = marked == 1 ? "Marked as set by you." : $"{marked} events marked as set by you.";
            try
            {
                TraceLogger.LogInspectorEvent("PianoRoll",
                    $"Mark as Set by User: {marked} event{(marked == 1 ? "" : "s")} marked (undo takes the mark away).");
            }
            catch { }
        }

        /// <summary>
        /// D584: empties the channel after asking (his rule, D212 fifth amendment: nothing is
        /// deleted without asking), in one undo step. Each bar becomes one rest or one artifact.
        /// </summary>
        private void EmptyChannel(int channel, bool fillWithRests)
        {
            var measures = GetMeasuresList();
            if (measures == null || measures.Count == 0) return;

            var contents = ChannelEmptying.Count(measures, channel);
            string name = Composition?.GetChannelMetadata(channel)?.Name is { Length: > 0 } n
                ? $"\"{n}\"" : $"channel {channel}";
            string fill = fillWithRests ? "one rest" : "one artifact";
            bool go = MessageBoxLite.ShowConfirmOverride(
                $"Empty {name}? It holds {ChannelEmptying.Describe(contents)}. " +
                $"All of it is removed, and each bar becomes {fill}. Undo brings it back.",
                "Empty the Channel", Window.GetWindow(this),
                "Empty", "Cancel", MessageBoxLiteMode.DeletionWarning);
            if (!go) return;

            var vm = GetPianoRollViewModel();
            bool workspace = vm != null && (vm.IsInputMode || vm.IsAssetMode);
            var edit = BeginEdit(fillWithRests ? "Empty the channel, filling with rests"
                                               : "Empty the channel, filling with artifacts", channel);
            ClearSelection();
            ShowNoEventInDialog();
            var taken = ChannelEmptying.Empty(measures, channel, fillWithRests, workspace ? null : Composition);
            edit?.Commit();
            RenderContent();

            if (vm != null)
                vm.StatusText = $"{(name.StartsWith("channel") ? "Channel " + channel : name)} emptied; " +
                                $"each bar is {fill}.";
            try
            {
                TraceLogger.LogInspectorEvent("PianoRoll",
                    $"Empty the Channel: {name} emptied ({ChannelEmptying.Describe(taken)} removed); " +
                    $"each of {measures.Count} bars filled with {fill}.");
            }
            catch { }
        }
    }
}
