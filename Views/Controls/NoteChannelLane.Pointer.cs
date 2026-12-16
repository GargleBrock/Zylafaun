using System;
using System.Collections.Generic;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.ViewModels;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The pointer over a note lane's empty grid (D579, his words 2026-12-13: "when the mouse
    /// cursor enters the Piano Roll, it goes to a crosshair. When the Control button is pressed,
    /// it becomes armed for creating notes. When the Control button is pressed, the cursor should
    /// highlight with the vertical line in our highlight color and the horizontal line red.").
    /// Over a note the pointer is the note's own, as before (there Ctrl copies it); over a rest or
    /// an artifact it is their own until Ctrl is held, for a Ctrl+click writes a note there too.
    /// </summary>
    public partial class NoteChannelLane : IShowsCreatePointer
    {
        // Ctrl is held (a test may say otherwise).
        internal Func<bool> CtrlHeld { get; set; } = () => Keyboard.Modifiers.HasFlag(ModifierKeys.Control);

        /// <summary>A Ctrl+click on this event writes a note in its room (his report 2026-11-03), as on empty grid.</summary>
        internal static bool TakesCtrlClickNote(object? tag) => tag is ZyRest or ZyArtifact or ZyAMRest or ZyAMArtifact;

        private void ShowGridPointer() => ShowGridPointerOver((Mouse.DirectlyOver as System.Windows.FrameworkElement)?.Tag);

        /// <summary>The lane's pointer, laid over a rest's or an artifact's own while it is lit.</summary>
        internal void ShowGridPointerOver(object? tag)
        {
            var pointer = GridPointer();
            Cursor = pointer;
            ForceCursor = TakesCtrlClickNote(tag) && ReferenceEquals(pointer, CrosshairCursors.CreateNote(this));
        }

        /// <summary>The pointer for empty grid: a marker's when one is ready to place here, the lit crosshair when Ctrl+click writes a note, else the plain crosshair.</summary>
        internal Cursor GridPointer()
        {
            var vm = GetPianoRollViewModel();
            if (IsMarkerTargetLane(vm)) return MarkerPlacementCursor;
            return vm != null && CtrlHeld() && vm.CurrentMarkerMode != MarkerMode.Channel && DocumentToWriteIn(vm).Measures != null
                ? CrosshairCursors.CreateNote(this)
                : Cursors.Cross;
        }

        /// <summary>Ctrl went down or came up with the pointer standing over this lane.</summary>
        public void RefreshPointer()
        {
            if (_isDragging || _isBoxSelecting || !NoteCanvas.IsMouseOver) return;
            ShowGridPointer();
        }

        /// <summary>The measures a Ctrl+click writes into — the open asset's or the composition's — and their number of channels; no measures when nothing is open.</summary>
        private (IReadOnlyList<Measure>? Measures, int ChannelCount) DocumentToWriteIn(PianoRollViewModel vm)
        {
            if (vm.IsAssetMode && vm.AssetWorkspace != null) return (vm.AssetWorkspace.Measures, vm.AssetWorkspace.ChannelCount);
            if (vm.IsInputMode && vm.InputWorkspace != null) return (vm.InputWorkspace.Measures, vm.InputWorkspace.ChannelCount);
            return Composition != null ? (Composition.Measures, Composition.ChannelCount) : (null, 16);
        }
    }
}
