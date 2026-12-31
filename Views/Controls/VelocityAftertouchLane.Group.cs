using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The selected points of the velocity lane (D379 second amendment, his order
    /// 2026-12-31: "We need to be able to box grouped select displayed velocity channel
    /// points"). The gestures are the line lanes': a box dragged from the dark area selects
    /// the points inside it, Shift+drag adds to the selection, Ctrl+Shift+click adds or takes
    /// out one point, and a drag of a selected point moves them all by one amount. Only the
    /// points on screen can be selected: diamonds in S, diamonds and aftertouch circles in A,
    /// of the voices drawn, which while a solo runs are the soloed ones.
    /// </summary>
    public partial class VelocityAftertouchLane
    {
        // A note's copy put back by an undo equals the note it stands for (ChannelEvent.Equals),
        // so a point stays selected through one; RefreshSelection then names the copy.
        private readonly HashSet<AnchorRef> _selection = new();

        // Every point the running drag moves, with its value and place in time at the press.
        private readonly List<(AnchorRef Point, int Value, ulong Offset)> _dragStart = new();
        private double _dragStartY;

        private bool _isBoxSelecting;
        private bool _boxAddsToSelection;
        private Point _boxSelectStart;
        private Rectangle? _selectionBox;

        private bool IsSelected(AnchorKind kind, ChannelEvent note, int index = -1)
            => _selection.Count > 0 && _selection.Contains(new AnchorRef(kind, note, index));

        /// <summary>A point's value, 0 to 127: a note's velocity, or an aftertouch point's level.</summary>
        private static int ValueOf(AnchorRef point) => point.Kind == AnchorKind.Aftertouch
            ? ((ZyNote)point.Note!).AftertouchAnchors[point.Index].Value
            : EffectiveVelocityOf(point.Note!);

        /// <summary>An aftertouch point's place within its note; 0 for a velocity diamond.</summary>
        private static ulong OffsetOf(AnchorRef point) => point.Kind == AnchorKind.Aftertouch
            ? ((ZyNote)point.Note!).AftertouchAnchors[point.Index].OffsetChronons
            : 0UL;

        /// <summary>
        /// The points of the voices now drawn that can be pressed, each with its place on the
        /// plot: the diamonds, and in A the aftertouch circles.
        /// </summary>
        private IEnumerable<(AnchorRef Point, Point At)> PointsOnPlot()
        {
            if (OverviewMode) yield break;
            double pixelsPerQuarter = Math.Max(0.0001, PixelsPerUnit);
            double cpq = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            double h = PlotCanvas.ActualHeight > 0 ? PlotCanvas.ActualHeight : BaseContentHeight;
            foreach (int channel in VoiceChannelIndices().Where(VisibleChannelIndices.Contains))
            {
                foreach (var note in NotesOfChannel(channel))
                {
                    double X(ulong offset) => (note.AbsoluteStartTime + offset) / cpq * pixelsPerQuarter;
                    yield return (new AnchorRef(AnchorKind.Velocity, note, -1), new Point(X(0), VelToY(EffectiveVelocityOf(note), h)));
                    if (!AftertouchMode || note is not ZyNote shaped) continue;
                    for (int j = 0; j < shaped.AftertouchAnchors.Count; j++)
                    {
                        var a = shaped.AftertouchAnchors[j];
                        yield return (new AnchorRef(AnchorKind.Aftertouch, note, j), new Point(X(a.OffsetChronons), VelToY(a.Value, h)));
                    }
                }
            }
        }

        /// <summary>
        /// Keeps of the selection only the points still on the plot, each on the note object
        /// now in the piece. A point whose voice a solo has hidden is no longer selected, so
        /// no drag moves what cannot be seen.
        /// </summary>
        private void RefreshSelection()
        {
            // The map draws no points; a selection made before it waits for the way back.
            if (_selection.Count == 0 || OverviewMode) return;
            var kept = PointsOnPlot().Select(p => p.Point).Where(_selection.Contains).ToList();
            _selection.Clear();
            _selection.UnionWith(kept);
        }

        /// <summary>
        /// Moves the dragged group up or down by one amount, held where its highest point
        /// reaches 127 or its lowest 0, so the points keep their distances. None moves in time.
        /// </summary>
        private void MoveGroup(double y, double h)
        {
            int delta = (int)Math.Round((_dragStartY - y) / Math.Max(1, h - 1) * 127.0);
            delta = Math.Clamp(delta, -_dragStart.Min(d => d.Value), 127 - _dragStart.Max(d => d.Value));
            foreach (var (point, value, offset) in _dragStart)
            {
                if (point.Kind == AnchorKind.Aftertouch)
                    ((ZyNote)point.Note!).SetAftertouchAnchor(point.Index, offset, value + delta);
                else
                    SetEffectiveVelocity(point.Note!, value + delta);
            }
            Redraw();
            UpdateValueDisplay();
        }

        /// <summary>Starts a selection box, the dashed one the line lanes and the notes draw.</summary>
        private void StartBoxSelection(Point start, bool addToSelection)
        {
            _isBoxSelecting = true;
            _boxAddsToSelection = addToSelection;
            _boxSelectStart = start;
            _selectionBox = new Rectangle
            {
                Stroke = new SolidColorBrush(Color.FromRgb(0, 200, 255)),
                StrokeThickness = 2,
                Fill = new SolidColorBrush(Color.FromArgb(30, 0, 200, 255)),
                StrokeDashArray = new DoubleCollection { 4, 2 },
                IsHitTestVisible = false,
                Width = 0,
                Height = 0
            };
            Panel.SetZIndex(_selectionBox, 1);
            UpdateBoxSelection(start);
            PlotCanvas.Children.Add(_selectionBox);
            PlotCanvas.CaptureMouse();
        }

        private void UpdateBoxSelection(Point current)
        {
            if (_selectionBox == null) return;
            var box = new Rect(_boxSelectStart, current);
            Canvas.SetLeft(_selectionBox, box.X);
            Canvas.SetTop(_selectionBox, box.Y);
            _selectionBox.Width = box.Width;
            _selectionBox.Height = box.Height;
        }

        private void CompleteBoxSelection()
        {
            if (_selectionBox == null) { _isBoxSelecting = false; return; }
            var box = new Rect(Canvas.GetLeft(_selectionBox), Canvas.GetTop(_selectionBox), _selectionBox.Width, _selectionBox.Height);
            bool adds = _boxAddsToSelection;
            EndBoxSelection();

            // A Shift+click that drew no box opens the level slider, as before the box came
            // (D520 seventh amendment), and leaves the selection as it was.
            if (adds && box.Width < 3 && box.Height < 3)
            {
                OpenSliderOfVoiceAt(_boxSelectStart, AnchorRef.None, level: true);
                return;
            }

            // A plain box replaces the selection, so a bare click on the dark area clears it.
            if (!adds) _selection.Clear();
            _selection.UnionWith(PointsOnPlot().Where(p => box.Contains(p.At)).Select(p => p.Point));
            Redraw();
        }

        private void EndBoxSelection()
        {
            _isBoxSelecting = false;
            if (_selectionBox != null) PlotCanvas.Children.Remove(_selectionBox);
            _selectionBox = null;
            if (PlotCanvas.IsMouseCaptured) PlotCanvas.ReleaseMouseCapture();
        }
    }
}
