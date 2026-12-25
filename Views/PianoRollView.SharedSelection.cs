using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views
{
    /// <summary>
    /// D561 (his order 2026-12-01: "Group selection has not been implemented in the notation
    /// window yet. Do that"): the roll answers the view-model's group selection — what its
    /// lanes hold, and a group selected from another window (the Notation's Shift+click and
    /// box), selected in the lanes as the roll's own box selects.
    /// </summary>
    public partial class PianoRollView
    {
        /// <summary>Hands the group selection to the lanes (called where the keypad requests are wired).</summary>
        private void WireSharedSelection(ViewModels.PianoRollViewModel vm)
        {
            vm.SelectedEventsSource = () => NoteLanes().SelectMany(l => l.SelectedEvents).Distinct().ToList();
            vm.SelectEventsRequested = SelectEventsFromAnotherSurface;
        }

        /// <summary>
        /// Keeps the event the keypad acts on the one the lanes show selected (his report
        /// 2026-12-24: "Decompose on the keypad has stopped working"). A box drawn round one
        /// note, and an undo or a closed menu that selects one again, put it in the lane's
        /// selection without naming it to the view-model: it was drawn white, and the keypad
        /// held nothing, or the event selected before it. Run on every change of the lanes'
        /// selection: one event selected alone is named; an event no longer shown selected in a
        /// lane that draws its channel is let go of. A group, and one note of a chord selected
        /// by itself, are left as they are.
        /// </summary>
        private void KeepKeypadOnTheSelection()
        {
            var vm = VM;
            if (vm == null || _applyingExternalSelection || DeepHost == null || vm.SelectedChordTone != null) return;
            CommandManager.InvalidateRequerySuggested();   // no key is lit while several are selected (D350, D547)
            var lanes = NoteLanes().ToList();
            var selected = lanes.SelectMany(l => l.SelectedEvents).Distinct().Take(2).ToList();
            ChannelEvent? held = (ChannelEvent?)vm.SelectedNote ?? (ChannelEvent?)vm.SelectedChord ?? vm.SelectedRest;
            ChannelEvent? shown;
            if (selected.Count == 1) shown = selected[0];
            else if (selected.Count == 0 && held != null && lanes.Any(l => l.ChannelIndices?.Contains(held.Channel) == true)) shown = null;
            else return;
            if (ReferenceEquals(held, shown)) return;

            _applyingExternalSelection = true;   // the lanes already show it
            try
            {
                vm.SelectedNote = shown as ZyNote;
                vm.SelectedChord = shown as ZyChord;
                vm.SelectedRest = shown;   // D433: kept only when it is a rest or an artifact
                if (vm.Composition != null) vm.Composition.CurrentSelection = shown;
            }
            finally
            {
                _applyingExternalSelection = false;
            }
        }

        /// <summary>
        /// Selects the events in the lanes drawing their channels, added to the selection or in
        /// its place. One event added alone that stands in a tuplet brings its whole tuplet, as
        /// a Shift+click on it does in the roll (D460). The view-model's single-selection fields
        /// are set as the roll's own click sets them: the event, when one alone is selected;
        /// cleared, when nothing is. False when the roll has no lanes.
        /// </summary>
        private bool SelectEventsFromAnotherSurface(IReadOnlyList<ChannelEvent> events, bool additive)
        {
            var lanes = NoteLanes().ToList();
            if (lanes.Count == 0) return false;
            var list = events.Where(e => e != null).Distinct().ToList();
            if (additive && list.Count == 1
                && Services.Editing.TupletGroups.GroupOf(list[0]) is { } tuplet)
                list = tuplet.Members.ToList();

            _applyingExternalSelection = true;   // the lanes already show what is set below
            try
            {
                if (!additive)
                    foreach (var lane in lanes)
                        if (lane.HasSelection) lane.ClearSelectionPublic();
                foreach (var lane in lanes)
                    lane.SelectFromAnotherSurface(list, additive: true);

                var all = lanes.SelectMany(l => l.SelectedEvents).Distinct().ToList();
                var vm = VM;
                if (vm != null)
                {
                    if (all.Count == 1)
                    {
                        vm.SelectedNote = all[0] as ZyNote;
                        vm.SelectedChord = all[0] as ZyChord;
                        vm.SelectedRest = all[0];   // D433: kept only when it is a rest or an artifact
                        if (vm.Composition != null) vm.Composition.CurrentSelection = all[0];
                    }
                    else if (all.Count == 0)
                    {
                        vm.SelectedNote = null;
                        vm.SelectedChord = null;
                        vm.SelectedRest = null;
                        if (vm.Composition != null) vm.Composition.CurrentSelection = null;
                    }
                    else
                    {
                        vm.SelectedRest = null;    // D433: the rest keys act on a rest selected alone
                    }
                }
                TraceLogger.LogInspectorEvent("PianoRoll",
                    $"Selection from another window: {list.Count} event(s) {(additive ? "added" : "selected")}; {all.Count} selected now.");
            }
            finally
            {
                _applyingExternalSelection = false;
            }
            return true;
        }
    }
}
