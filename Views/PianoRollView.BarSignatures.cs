using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Views.Controls;
using InputKey = System.Windows.Input.Key;

namespace Zylafaun.Views
{
    /// <summary>
    /// The measure-number lane's DOUBLE-click (D471, his order 2026-11-08; a right-click
    /// from D398, 2026-10-24, until then): opens the bar-signatures window for the measure
    /// under the pointer — the key and time signature in effect over that measure on each
    /// channel the roll shows. One window; a double-click on another measure refills it; it
    /// hides and returns with the roll's tab like the other accessory windows, follows
    /// marker changes, and closes when the roll's composition changes. The lane's
    /// right-click opens the Add bars window (D471).
    /// </summary>
    public partial class PianoRollView
    {
        private Views.Dialogs.BarSignaturesWindow? _barSignaturesWindow;
        private bool _barSignaturesShownBeforeHide;

        private void MeasureNumberLane_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2) return;
            // W + click belongs to the zoom (D364).
            if (Keyboard.IsKeyDown(InputKey.W)) return;
            // The asset workspace has no key markers and no channels of its own.
            if (IsWorkspaceTimelineActive || _composition == null || TopLaneCanvas == null) return;

            var measure = MeasureAtRulerX(e.GetPosition(TopLaneCanvas).X);
            if (measure == null) return;
            e.Handled = true;
            ShowBarSignatures(measure, PointToScreen(e.GetPosition(this)));
        }

        /// <summary>
        /// D471 (his order 2026-11-08): "A right-click should bring up a Dialog that gives 4
        /// options" — new bars before this bar, after it, at the beginning, at the end, each
        /// count in a three-digit box, 0 by default. In a composition, and since the D471
        /// first amendment (his report 2026-11-09, "it's not working in asset mode") in the
        /// asset workspace too.
        /// </summary>
        private void MeasureNumberLane_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            // W + right click belongs to the zoom (D364 third amendment).
            if (Keyboard.IsKeyDown(InputKey.W)) return;
            if (TopLaneCanvas == null) return;
            var workspace = IsWorkspaceTimelineActive ? VM?.InputWorkspace : null;
            if (workspace == null && _composition == null) return;

            var measure = MeasureAtRulerX(e.GetPosition(TopLaneCanvas).X);
            if (measure == null) return;
            e.Handled = true;
            OpenAddBars(measure, PointToScreen(e.GetPosition(this)));
        }

        /// <summary>
        /// The Add bars window for <paramref name="measure"/>, opened just below and right of
        /// <paramref name="screen"/> (screen pixels); its answer is written as one undo step.
        /// D562: the Notation's right-click above a bar opens it too.
        /// </summary>
        internal void OpenAddBars(Measure measure, Point screen)
        {
            var workspace = IsWorkspaceTimelineActive ? VM?.InputWorkspace : null;
            if (workspace == null && _composition == null) return;

            // D544: in a divided composition the beginning and the end are those of the sketch
            // leaf holding the bar, and the window names it.
            string? sectionName = null;
            if (workspace == null && _composition!.SketchForm.Members.Count > 0
                && Services.Editing.SketchLeafBars.LeafOf(_composition, measure) is { } leaf)
                sectionName = Models.Sketch.SketchLeaves.NameOf(leaf);
            var dialog = new Views.Dialogs.AddBarsDialog(measure.MeasureNumber, sectionName);
            try { dialog.Owner = Window.GetWindow(this); } catch { }
            PlaceBarSignaturesWindowAt(dialog, screen);
            if (dialog.ShowDialog() != true) return;
            if (workspace != null) AddBars(workspace, measure, dialog.Result);
            else AddBars(_composition!, measure, dialog.Result);
        }

        /// <summary>
        /// Adds the bars the Add bars window asked for around <paramref name="measure"/> of
        /// the asset workspace, one undo step (D471 first amendment).
        /// </summary>
        internal int AddBars(InputWorkspace workspace, Measure measure, Services.Editing.BarInsertion.Counts counts)
        {
            int index = workspace.Measures.IndexOf(measure);
            if (index < 0 || !counts.Any) return 0;

            var edit = Services.Editing.UndoableEdit.Begin(
                "Add bars", workspace, workspace.Measures.ToList(),
                Enumerable.Range(0, workspace.ChannelCount), RedrawAfterBarsChanged,
                () => workspace.Measures.ToList(), list => workspace.RestoreMeasureList(list));

            int added = Services.Editing.BarInsertion.Apply(workspace, index, counts);
            if (added == 0) { edit?.Abandon(); return 0; }
            edit?.Commit();
            RedrawAfterBarsChanged();
            VM?.RefreshSaveLight();   // D478: moved notes are unsaved work
            if (VM != null)
                VM.StatusText = added == 1 ? "1 bar added. Ctrl+Z takes it back." : $"{added} bars added. Ctrl+Z takes them back.";
            return added;
        }

        /// <summary>
        /// Adds the bars the Add bars window asked for around <paramref name="measure"/>,
        /// one undo step (D471). Undone, the bars go and every event stands as it did.
        /// </summary>
        internal int AddBars(Composition composition, Measure measure, Services.Editing.BarInsertion.Counts counts)
        {
            int index = composition.Measures.IndexOf(measure);
            if (index < 0 || !counts.Any) return 0;

            Services.Editing.UndoableEdit? edit = null;
            if (VM != null && !VM.IsInputMode && ReferenceEquals(VM.Composition, composition))
            {
                int channelCount = composition.Measures.Max(m => m.ChannelCount);
                edit = Services.Editing.UndoableEdit.Begin(
                    "Add bars", composition, composition.Measures.ToList(),
                    Enumerable.Range(0, channelCount), RedrawAfterBarsChanged,
                    () => composition.Measures.ToList(), list => composition.RestoreMeasureList(list));
            }

            int added = Services.Editing.BarInsertion.Apply(composition, index, counts);
            if (added == 0) { edit?.Abandon(); return 0; }
            edit?.Commit();
            RedrawAfterBarsChanged();
            if (VM != null)
                VM.StatusText = added == 1 ? "1 bar added. Ctrl+Z takes it back." : $"{added} bars added. Ctrl+Z takes them back.";
            return added;
        }

        /// <summary>The ruler, the grid and every lane drawn again over the new bar list.</summary>
        private void RedrawAfterBarsChanged()
        {
            try { RenderComposition(); } catch { }
            RepaintLanesAfterTake();
        }

        /// <summary>
        /// The measure whose span covers an x on the measure-number canvas. The canvas
        /// draws a measure's bar line at its content x less the lane's origin, so the
        /// click's content x is the canvas x plus that origin.
        /// </summary>
        private Measure? MeasureAtRulerX(double canvasX)
        {
            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0) return null;
            double contentX = canvasX + GetTopLaneOriginPx();
            foreach (var measure in measures)
            {
                double x0 = ConvertPositionToPixels(unchecked((long)measure.StartTime));
                double x1 = ConvertPositionToPixels(unchecked((long)measure.EndTime));
                if (contentX >= x0 && contentX < x1) return measure;
            }
            return null;
        }

        // D562: screen is where the pointer stood, in screen pixels; the Notation passes its own.
        internal void ShowBarSignatures(Measure measure, Point screen)
        {
            if (_composition == null) return;
            var window = _barSignaturesWindow;
            if (window == null)
            {
                window = new Views.Dialogs.BarSignaturesWindow { EditSpan = EditSpan };
                try { window.Owner = Window.GetWindow(this); } catch { }
                window.Closed += BarSignaturesWindow_Closed;
                window.SignaturesEdited += BarSignaturesWindow_SignaturesEdited;
                _barSignaturesWindow = window;
                if (VM != null) VM.MarkersChanged += Vm_MarkersChanged_BarSignatures;
                PlaceBarSignaturesWindowAt(window, screen);
            }

            window.ShowMeasure(_composition, measure, RollChannelIndices());
            if (!window.IsVisible)
            {
                try { window.Show(); } catch { }
            }
        }

        /// <summary>The first time it opens, the window stands just below and right of the pointer.</summary>
        private void PlaceBarSignaturesWindowAtPointer(Window window, MouseEventArgs e)
        {
            try { PlaceBarSignaturesWindowAt(window, PointToScreen(e.GetPosition(this))); }
            catch { }
        }

        // D562: a point in screen pixels, so the Notation can open the windows at its pointer.
        private void PlaceBarSignaturesWindowAt(Window window, Point screen)
        {
            try
            {
                var source = PresentationSource.FromVisual(this);
                var dip = source?.CompositionTarget != null
                    ? source.CompositionTarget.TransformFromDevice.Transform(screen)
                    : screen;
                window.Left = dip.X + 12;
                window.Top = dip.Y + 12;
            }
            catch { }
        }

        /// <summary>The channels the roll's note lane shows, in its order; null when there is no lane.</summary>
        private IEnumerable<int>? RollChannelIndices()
        {
            try
            {
                if (DeepHost == null) return null;
                var lane = FindVisualChildren<NoteChannelLane>(DeepHost).FirstOrDefault();
                var indices = lane?.ChannelIndices;
                return indices == null || indices.Count == 0 ? null : indices.ToList();
            }
            catch { return null; }
        }

        private void Vm_MarkersChanged_BarSignatures(object? sender, EventArgs e) => RefreshBarSignatures();

        /// <summary>Refills the open window for its measure, or closes it when the measure is gone.</summary>
        private void RefreshBarSignatures()
        {
            var window = _barSignaturesWindow;
            if (window == null) return;
            if (_composition == null) { CloseBarSignaturesWindow(); return; }
            var measure = _composition.Measures.FirstOrDefault(m => m.MeasureNumber == window.MeasureNumber);
            if (measure == null) { CloseBarSignaturesWindow(); return; }
            try { window.ShowMeasure(_composition, measure, RollChannelIndices()); } catch { }
        }

        private void BarSignaturesWindow_Closed(object? sender, EventArgs e)
        {
            if (VM != null) VM.MarkersChanged -= Vm_MarkersChanged_BarSignatures;
            if (sender is Views.Dialogs.BarSignaturesWindow closed)
                closed.SignaturesEdited -= BarSignaturesWindow_SignaturesEdited;
            if (ReferenceEquals(_barSignaturesWindow, sender)) _barSignaturesWindow = null;
        }

        /// <summary>
        /// An edit made in the signatures window (D399) changed the composition: a key or
        /// clef marker, or a time signature that moved every later measure. The roll
        /// redraws whole after a meter change; the marker listeners (the marker lane, the
        /// cursor-chord window, the signatures window itself) are told either way.
        /// </summary>
        private void BarSignaturesWindow_SignaturesEdited(object? sender, Views.Dialogs.BarSignaturesEditedEventArgs e)
        {
            if (_composition == null) return;
            if (e.MeterChanged)
            {
                try { LoadComposition(_composition); } catch { }
            }
            try { VM?.NotifyMarkersChanged(); } catch { }
            if (VM != null) VM.StatusText = e.Summary;
        }

        /// <summary>Closes the window if it is open — the roll's composition is changing.</summary>
        internal void CloseBarSignaturesWindow()
        {
            var window = _barSignaturesWindow;
            if (window == null) return;
            try { window.Close(); } catch { }
            _barSignaturesWindow = null;
        }

        private void HideBarSignaturesWithRoll()
        {
            _barSignaturesShownBeforeHide = _barSignaturesWindow != null && _barSignaturesWindow.IsVisible;
            if (_barSignaturesShownBeforeHide) _barSignaturesWindow!.Hide();
        }

        private void ShowBarSignaturesWithRoll()
        {
            if (_barSignaturesShownBeforeHide && _barSignaturesWindow != null) _barSignaturesWindow.Show();
        }
    }
}
