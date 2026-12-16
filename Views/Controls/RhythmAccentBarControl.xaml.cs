using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Multi-measure accent-level bar editor for the Rhythm Studio — the first manual
    /// rhythm input method. The guts come from the Meter dialog's accent-bar editor
    /// (Views/MeterAccentDialog.xaml.cs), with the differences the rhythm role needs:
    /// <list type="bullet">
    ///   <item>N measures of the chosen meter laid out on one strip, with barlines and
    ///   measure numbers; the default zoom fits ONE measure to the window.</item>
    ///   <item>Shift + wheel level editing is a first-class feature here (in the Meter
    ///   dialog it is a flaw slated for removal).</item>
    ///   <item>Proximity activation: when lanes are compressed, the edit target snaps to
    ///   the nearest level&gt;0 bar near the pointer; zero lanes are targeted by being in
    ///   the lane. The active lane is highlighted white.</item>
    ///   <item>The level array is the single source of truth — every edit writes through
    ///   (the donor kept a separate pattern array that edits did not update).</item>
    /// </list>
    /// Wheel gestures (donor conventions): Shift = edit level, W = width zoom,
    /// Q = smooth pan, Ctrl = minimum-level display filter (also legend click).
    /// </summary>
    public partial class RhythmAccentBarControl : UserControl
    {
        private TimeSignature _signature;
        private int _barCount;
        private int _gridResolution;

        // Source of truth: one 0-8 level per lattice position across all measures.
        private int[] _levels = Array.Empty<int>();

        private int _minAccentLevel;
        private readonly ObservableCollection<RhythmBarViewModel> _bars = new();
        private int? _activeVisibleIndex;

        private const double NaturalBarWidth = 9.0;
        private const double MaxBarWidth = 40.0;
        private const double MinCanvasWidth = 800.0;

        // Proximity activation: lanes narrower than SnapEnableWidth snap the edit target
        // to the nearest level>0 bar within SnapRadius px of the pointer. Wider lanes are
        // easy to point at directly, so no snapping there. Both are feel constants —
        // expected to be tuned after first use.
        private const double SnapEnableWidth = 12.0;
        private const double SnapRadius = 8.0;

        // Actual per-lane width in use. At zoom 1.0 the whole strip is squeezed to fit
        // the visible canvas; W + wheel widens beyond that (panned with Q + wheel).
        private double _effectiveBarWidth = NaturalBarWidth;

        // ── Pointer editing of events (D268) ──
        //
        // Off by default: the strip is also the Accent Bars panel's control, where the
        // ruling was not asked for. The Keypad Notation Entry panel turns it on.
        //
        // Selection holds GRID INDICES of attacks, not lane list positions, so it
        // survives a rebuild of the bar list. A press that lands on an attack drags
        // that one event; a press anywhere else draws a selection box.
        private readonly HashSet<int> _selectedAttacks = new();
        private double _boxAnchorX;
        private bool _boxDragging;

        // A drag in progress. _dragMembers holds the grid positions being moved — one
        // for a lone event, the whole selection when the press landed inside it (D268
        // first amendment) — and _dragShift how far along the strip they have been
        // taken, kept inside _dragShiftRange. _dragPressedAt is the position the press
        // landed on, which is what the pointer's distance is measured from; the readout
        // above the strip speaks about the FIRST member instead, wherever the press was.
        private List<int>? _dragMembers;
        private int _dragPressedAt;
        private int _dragShift;
        private (int Min, int Max) _dragShiftRange;
        private readonly List<Border> _dragMarkers = new();

        // A press that moves less than this many pixels is a click, not a box: it
        // clears the selection instead of selecting an empty span.
        private const double BoxDragThreshold = 3.0;

        // LightTeal, the house colour for a lit state — the same one the selection wash
        // and the selection box are drawn in.
        private static readonly Brush DragMarkerBrush = CreateFrozenBrush("#FF5EFCFF");

        private static Brush CreateFrozenBrush(string color)
        {
            var brush = (Brush)new BrushConverter().ConvertFromString(color)!;
            brush.Freeze();
            return brush;
        }

        // Lane-width zoom. 1.0 = whole strip fit-to-window (the floor); Load() starts at
        // BarCount so exactly one measure fills the window.
        private double _barZoom = 1.0;

        /// <summary>Raised after any Shift+wheel level edit (write-through already done).</summary>
        public event EventHandler? LevelsChanged;

        /// <summary>
        /// Raised when a drag has finished on an event and it is to be moved (D268).
        /// The control does NOT move it: the strip's levels and the caller's written
        /// durations are one rhythm, and the caller edits both together through
        /// <see cref="Zylafaun.Models.Resources.Rhythms.RhythmStripEditing"/>.
        /// </summary>
        public event EventHandler<RhythmEventMoveEventArgs>? EventMoveRequested;

        /// <summary>Raised whenever the box selection changes, however it changed.</summary>
        public event EventHandler? SelectionChanged;

        public RhythmAccentBarControl()
        {
            DataContext = this;
            InitializeComponent();
            ApplyAccentLineOpacityFromSettings();

            // Losing the capture (another window taking focus, an Alt+Tab mid-drag)
            // abandons the drag rather than leaving the marker standing.
            AccentMapCanvas.LostMouseCapture += (_, _) => CancelDrag();
        }

        public ObservableCollection<RhythmBarViewModel> Bars => _bars;

        public bool HasContent => _levels.Length > 0;
        public int GridResolution => _gridResolution;
        public int BarCount => _barCount;
        public TimeSignature Signature => _signature;

        /// <summary>
        /// Loads a strip: <paramref name="levels"/> holds one 0-8 level per lattice
        /// position for all <paramref name="barCount"/> measures (short arrays are
        /// zero-padded, long ones truncated). Resets the display filter and sets the
        /// zoom so one measure fills the window.
        /// </summary>
        public void Load(TimeSignature signature, int gridResolution, int barCount, int[] levels)
        {
            if (gridResolution < 1) throw new ArgumentOutOfRangeException(nameof(gridResolution));
            if (barCount < 1) throw new ArgumentOutOfRangeException(nameof(barCount));
            ArgumentNullException.ThrowIfNull(levels);

            _signature = signature;
            _gridResolution = gridResolution;
            _barCount = barCount;

            int total = gridResolution * barCount;
            _levels = new int[total];
            for (int i = 0; i < total && i < levels.Length; i++)
                _levels[i] = Math.Clamp(levels[i], 0, 8);

            _minAccentLevel = 0;
            _barZoom = barCount; // one measure fills the viewport (clamped in RecomputeBarLayout)
            CancelDrag();
            ClearSelection(); // a new strip: the old positions mean nothing on it
            RebuildBars();
            AccentScrollViewer.ScrollToHorizontalOffset(0);
        }

        /// <summary>Returns a copy of the full level strip.</summary>
        public int[] GetLevels() => (int[])_levels.Clone();

        /// <summary>
        /// The minimum-level display filter: positions below it are thinned out — their
        /// lane stays in place but draws empty. Clicking a legend swatch, Ctrl+wheel and
        /// this property are the three ways it is set, and all three raise
        /// <see cref="MinAccentLevelChanged"/>.
        /// <para>Setting this is how the studio applies the level it computes when a meter
        /// is chosen (his order 2026-08-22): the level shown is the LOWEST one leaving
        /// between 6 and 12 events in a bar.</para>
        /// </summary>
        public int MinAccentLevel
        {
            get => _minAccentLevel;
            set
            {
                int clamped = Math.Clamp(value, 0, 8);
                if (clamped == _minAccentLevel) return;
                _minAccentLevel = clamped;
                RebuildBars();
                MinAccentLevelChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Raised whenever the minimum-level display filter changes, however it was set.</summary>
        public event EventHandler? MinAccentLevelChanged;

        /// <summary>
        /// The positions that SURVIVE the display filter: their level where the position is
        /// an attack at or above the filter, 0 where it is silent or thinned out. This is
        /// the rhythm the strip is showing, as against <see cref="GetLevels"/>, which is
        /// everything the strip holds.
        /// </summary>
        public int[] GetVisibleLevels()
        {
            var visible = new int[_levels.Length];
            for (int i = 0; i < _levels.Length; i++)
                visible[i] = _levels[i] >= Math.Max(1, _minAccentLevel) ? _levels[i] : 0;
            return visible;
        }

        // ── Pointer editing of events: public surface (D268) ──

        /// <summary>
        /// Whether a pointer may box-select events on this strip and drag one along it.
        /// Off by default; the Keypad Notation Entry panel switches it on. With it off
        /// the strip behaves exactly as it always did — hover readout and wheel
        /// gestures only, and a press does nothing.
        /// </summary>
        public bool EventEditingEnabled { get; set; }

        /// <summary>
        /// The fewest grid positions a drag may leave an event sounding for — the
        /// distance it must keep from the event before it and the event after it, the
        /// strip's own ends counting as events (D270, 2026-08-30). One position, the
        /// starting value, is the rule as D268 first stood. The Rhythm Studio raises it
        /// to the shortest value the Indefinite Percussion Line can write, so a drag
        /// cannot make an event that lane draws nowhere.
        /// </summary>
        public int MinimumEventPositions { get; set; } = 1;

        /// <summary>The grid positions of the box-selected events, in order.</summary>
        public IReadOnlyList<int> SelectedEventPositions
        {
            get
            {
                var list = new List<int>(_selectedAttacks);
                list.Sort();
                return list;
            }
        }

        /// <summary>Whether any event is box-selected.</summary>
        public bool HasSelection => _selectedAttacks.Count > 0;

        /// <summary>Whether a drag or a selection box is being drawn right now.</summary>
        public bool IsDragInProgress => _dragMembers is not null || _boxDragging;

        /// <summary>
        /// Replaces the box selection with the given grid positions, keeping only those
        /// that hold an event the display filter is showing. Used to carry a selection
        /// along with the events it holds after they have been moved.
        /// </summary>
        public void SetSelection(IEnumerable<int> positions)
        {
            ArgumentNullException.ThrowIfNull(positions);

            _selectedAttacks.Clear();
            foreach (int p in positions)
            {
                if (p >= 0 && p < _levels.Length && _levels[p] > 0 && _levels[p] >= _minAccentLevel)
                    _selectedAttacks.Add(p);
            }

            foreach (var bar in _bars)
                bar.IsSelected = _selectedAttacks.Contains(bar.GridIndex);

            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Empties the box selection. Silent when there was nothing selected.</summary>
        public void ClearSelection()
        {
            if (_selectedAttacks.Count == 0)
                return;

            _selectedAttacks.Clear();
            foreach (var bar in _bars)
                bar.IsSelected = false;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Abandons a drag in progress — the event stays where it was and no move is
        /// raised. Called by the window's Esc key and whenever the mouse capture is lost.
        /// </summary>
        public void CancelDrag()
        {
            _dragMembers = null;
            _dragShift = 0;
            _boxDragging = false;
            ClearDragMarkers();
            SelectionBox.Visibility = Visibility.Collapsed;
            if (AccentMapCanvas.IsMouseCaptured)
                AccentMapCanvas.ReleaseMouseCapture();
        }

        /// <summary>
        /// Replaces the level strip in place (same signature/grid/bar count) and
        /// refreshes the display WITHOUT resetting zoom, display filter, or scroll —
        /// used when the percussion-line input writes into the shared rhythm. Arrays
        /// of a different length are rejected; use <see cref="Load"/> for those.
        /// </summary>
        public void UpdateLevels(int[] levels)
        {
            ArgumentNullException.ThrowIfNull(levels);
            if (levels.Length != _levels.Length)
                throw new ArgumentException("Level strip length changed — use Load instead.", nameof(levels));

            for (int i = 0; i < levels.Length; i++)
                _levels[i] = Math.Clamp(levels[i], 0, 8);

            double offset = AccentScrollViewer.HorizontalOffset;
            RebuildBars();
            AccentScrollViewer.ScrollToHorizontalOffset(offset);
        }

        /// <summary>Empties the control back to its no-content state.</summary>
        public void Clear()
        {
            CancelDrag();
            ClearSelection();
            _levels = Array.Empty<int>();
            _bars.Clear();
            _barCount = 0;
            _gridResolution = 0;
            _minAccentLevel = 0;
            _barZoom = 1.0;
            _activeVisibleIndex = null;
            ActiveBarPositionLabel.Visibility = Visibility.Collapsed;
            NoteSymbolLabel.Visibility = Visibility.Collapsed;
            AccentMapCanvas.Width = double.NaN;
        }

        // ── Bar list construction ──

        /// <summary>
        /// Rebuilds the bar list from the level strip. Every lattice position keeps
        /// its lane; positions below the minimum-level display filter render empty
        /// and inert (no wheel editing) but still answer to hover — highlight and
        /// offset readout work — until the filter is lowered to re-include them.
        /// The strip itself is untouched — the filter is display-only.
        /// </summary>
        private void RebuildBars()
        {
            _bars.Clear();
            _activeVisibleIndex = null;

            // A position that is no longer an attack cannot stay selected — an edit may
            // have zeroed it since the selection was made — and neither can one the
            // display filter has since hidden, filtered lanes being inert (D268).
            _selectedAttacks.RemoveWhere(p =>
                p < 0 || p >= _levels.Length || _levels[p] <= 0 || _levels[p] < _minAccentLevel);

            for (int i = 0; i < _levels.Length; i++)
            {
                _bars.Add(new RhythmBarViewModel(
                    gridIndex: i,
                    level: _levels[i],
                    measureNumber: i / _gridResolution + 1,
                    positionInMeasure: i % _gridResolution + 1,
                    isMeasureStart: i % _gridResolution == 0,
                    isFiltered: _levels[i] < _minAccentLevel)
                {
                    IsSelected = _selectedAttacks.Contains(i)
                });
            }

            RecomputeBarLayout();
        }

        // ── Layout (donor logic, over the visible bar list) ──

        /// <summary>Width of the scroll viewport, with fallbacks for the pre-layout state.</summary>
        private double AvailableWidth()
        {
            double w = AccentScrollViewer.ViewportWidth;
            if (w <= 0) w = AccentScrollViewer.ActualWidth;
            if (w <= 0) w = MinCanvasWidth;
            return w;
        }

        /// <summary>The fit-to-window per-lane width (zoom 1.0): the whole strip squeezed
        /// into the viewport, but never wider than the natural lane width.</summary>
        private double FitBarWidth()
        {
            if (_bars.Count == 0)
                return NaturalBarWidth;
            return Math.Min(NaturalBarWidth, AvailableWidth() / _bars.Count);
        }

        private void RecomputeBarLayout()
        {
            if (_bars.Count == 0)
                return;

            double fit = FitBarWidth();
            double width = Math.Clamp(fit * _barZoom, fit, MaxBarWidth);
            _effectiveBarWidth = width;

            // Give the canvas an explicit extent so the ScrollViewer can pan to the rest.
            AccentMapCanvas.Width = width * _bars.Count;

            for (int i = 0; i < _bars.Count; i++)
            {
                _bars[i].Width = width;
                _bars[i].CanvasLeft = i * width;
            }
        }

        /// <summary>W + wheel: widen the lanes (pan with Q + wheel to reach the rest) or
        /// shrink back toward whole-strip fit-to-window, no smaller.</summary>
        private void AdjustBarZoom(bool widen)
        {
            double fit = FitBarWidth();
            if (fit <= 0)
                return;

            double maxZoom = Math.Max(1.0, MaxBarWidth / fit);
            double factor = widen ? 1.25 : 1.0 / 1.25;
            _barZoom = Math.Clamp(_barZoom * factor, 1.0, maxZoom);
            RecomputeBarLayout();
        }

        private void OnScrollViewerSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (e.WidthChanged)
                RecomputeBarLayout();
        }

        // ── The scroll bar under the accent track (D272) ──
        //
        // His order 2026-08-30: "we need one of our narrow dark scroll bars horizontally
        // underneath the actual rhythm map that is within the rhythm map control, and
        // immediately under the actual rhythm accent-bar display." It is a plain
        // ScrollBar rather than the ScrollViewer's own, which would take its 8px out of
        // the fixed 200px track and shorten every accent bar; the two are kept in step
        // here instead.

        /// <summary>
        /// The view moved, or its extent changed: write the ScrollViewer's own numbers
        /// onto the scroll bar. Setting <c>Value</c> raises the bar's ValueChanged but
        /// never its <c>Scroll</c> event, so this cannot drive
        /// <see cref="OnAccentScrollBarScroll"/> back the other way.
        /// </summary>
        private void OnAccentScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (AccentScrollBar == null) return;

            AccentScrollBar.Maximum = AccentScrollViewer.ScrollableWidth;
            AccentScrollBar.ViewportSize = AccentScrollViewer.ViewportWidth;
            AccentScrollBar.LargeChange = AccentScrollViewer.ViewportWidth;
            AccentScrollBar.SmallChange = Math.Max(AccentScrollViewer.ViewportWidth / 4, 1);
            AccentScrollBar.Value = AccentScrollViewer.HorizontalOffset;
        }

        /// <summary>The thumb was dragged or the track clicked: move the view to match.</summary>
        private void OnAccentScrollBarScroll(object sender, ScrollEventArgs e) =>
            AccentScrollViewer.ScrollToHorizontalOffset(e.NewValue);

        // ── Pointer activation ──

        /// <summary>
        /// Resolves the edit target for a pointer x position. A level&gt;0 bar under the
        /// pointer wins outright; otherwise, when lanes are compressed, the nearest
        /// level&gt;0 bar within the snap radius wins; otherwise the lane under the
        /// pointer (so zero lanes stay reachable — zoom in for precision).
        /// </summary>
        private int? ResolveActiveIndex(double x)
        {
            if (_bars.Count == 0 || _effectiveBarWidth <= 0)
                return null;

            int lane = (int)Math.Floor(x / _effectiveBarWidth);
            if (lane < 0 || lane >= _bars.Count)
                return null;

            if (_bars[lane].Level > 0 && !_bars[lane].IsFiltered)
                return lane;

            if (_effectiveBarWidth < SnapEnableWidth)
            {
                int span = (int)Math.Ceiling(SnapRadius / _effectiveBarWidth) + 1;
                int? best = null;
                double bestDist = SnapRadius;
                for (int i = Math.Max(0, lane - span); i <= Math.Min(_bars.Count - 1, lane + span); i++)
                {
                    if (_bars[i].Level <= 0 || _bars[i].IsFiltered)
                        continue;
                    double center = (i + 0.5) * _effectiveBarWidth;
                    double dist = Math.Abs(center - x);
                    if (dist <= bestDist)
                    {
                        bestDist = dist;
                        best = i;
                    }
                }
                if (best != null)
                    return best;
            }

            return lane;
        }

        private void SetActiveVisibleIndex(int? index)
        {
            if (_activeVisibleIndex == index)
                return;

            if (_activeVisibleIndex is int old && old >= 0 && old < _bars.Count)
                _bars[old].IsActiveLane = false;

            _activeVisibleIndex = index;

            if (index is int idx && idx >= 0 && idx < _bars.Count)
            {
                var bar = _bars[idx];
                bar.IsActiveLane = true;

                ActiveBarPositionLabel.Text = $"m{bar.MeasureNumber} · {bar.PositionInMeasure}";
                ActiveBarPositionLabel.Visibility = Visibility.Visible;

                string noteSymbol = NoteSymbolForPositionInMeasure(bar.PositionInMeasure);
                NoteSymbolLabel.Text = noteSymbol;
                NoteSymbolLabel.Visibility = string.IsNullOrEmpty(noteSymbol)
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
            else
            {
                ActiveBarPositionLabel.Visibility = Visibility.Collapsed;
                NoteSymbolLabel.Visibility = Visibility.Collapsed;
            }
        }

        private void OnCanvasMouseMove(object sender, MouseEventArgs e)
        {
            double x = e.GetPosition(AccentMapCanvas).X;

            if (_dragMembers is not null)
            {
                UpdateDragTarget(x);
                return;
            }

            if (_boxDragging)
            {
                UpdateSelectionBox(x);
                return;
            }

            SetActiveVisibleIndex(ResolveActiveIndex(x));
        }

        private void OnCanvasMouseLeave(object sender, MouseEventArgs e)
        {
            if (_dragMembers is not null || _boxDragging)
                return; // a drag holds the capture; the pointer may leave and come back

            SetActiveVisibleIndex(null);
        }

        // ── Pointer editing of events: the gestures (D268) ──

        /// <summary>
        /// The grid position of an unfiltered ATTACK under the pointer, or the nearest
        /// one within the snap radius. Unlike <see cref="ResolveActiveIndex"/> this
        /// never falls back to the bare lane: it answers only where there is an event
        /// to take hold of, which is what tells a drag from a box.
        /// </summary>
        private int? ResolveEventIndex(double x)
        {
            if (_bars.Count == 0 || _effectiveBarWidth <= 0)
                return null;

            int lane = (int)Math.Floor(x / _effectiveBarWidth);
            if (lane >= 0 && lane < _bars.Count && _bars[lane].Level > 0 && !_bars[lane].IsFiltered)
                return lane;

            // Lanes are often a pixel or two wide, so an event has to be catchable from
            // nearby; a wide lane needs no help, hence the width in the radius.
            double radius = Math.Max(SnapRadius, _effectiveBarWidth);
            int span = (int)Math.Ceiling(radius / _effectiveBarWidth) + 1;
            int? best = null;
            double bestDist = radius;
            for (int i = Math.Max(0, lane - span); i <= Math.Min(_bars.Count - 1, lane + span); i++)
            {
                if (_bars[i].Level <= 0 || _bars[i].IsFiltered)
                    continue;
                double center = (i + 0.5) * _effectiveBarWidth;
                double dist = Math.Abs(center - x);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>The lane a pointer x falls in, clamped to the strip.</summary>
        private int LaneIndexAt(double x)
        {
            if (_effectiveBarWidth <= 0)
                return 0;
            return Math.Clamp((int)Math.Floor(x / _effectiveBarWidth), 0, Math.Max(0, _bars.Count - 1));
        }

        /// <summary>
        /// A press takes hold of the event under the pointer and drags it, or, where
        /// there is no event, draws a selection box. Both keep the mouse until release.
        /// <para>A press on an event that is itself SELECTED drags the whole selection
        /// (D268 first amendment); a press on any other event drags that one alone and
        /// leaves the selection standing.</para>
        /// </summary>
        private void OnCanvasMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!EventEditingEnabled || _bars.Count == 0)
                return;

            double x = e.GetPosition(AccentMapCanvas).X;

            if (ResolveEventIndex(x) is int attack)
            {
                var members = _selectedAttacks.Contains(attack)
                    ? new List<int>(_selectedAttacks)
                    : new List<int> { attack };
                members.Sort();

                if (RhythmStripEditing.GroupMoveRange(_levels, members, MinimumEventPositions) is { } range)
                {
                    _dragMembers = members;
                    _dragShiftRange = range;
                    _dragPressedAt = attack;
                    _dragShift = 0;
                    ShowDragTargetMarkers();
                    AccentMapCanvas.CaptureMouse();
                    e.Handled = true;
                    return;
                }
            }

            _boxDragging = true;
            _boxAnchorX = x;
            UpdateSelectionBox(x);
            AccentMapCanvas.CaptureMouse();
            e.Handled = true;
        }

        private void OnCanvasMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!EventEditingEnabled)
                return;

            double x = e.GetPosition(AccentMapCanvas).X;

            if (_dragMembers is { } members)
            {
                UpdateDragTarget(x);
                int shift = _dragShift;
                CancelDrag();

                if (shift != 0)
                    EventMoveRequested?.Invoke(this, new RhythmEventMoveEventArgs(members, shift));

                e.Handled = true;
                return;
            }

            if (_boxDragging)
            {
                bool moved = Math.Abs(x - _boxAnchorX) >= BoxDragThreshold;
                double left = Math.Min(_boxAnchorX, x);
                double right = Math.Max(_boxAnchorX, x);
                CancelDrag();

                if (moved)
                    SelectEventsInSpan(left, right);
                else
                    ClearSelection(); // a plain click on empty strip drops the selection

                e.Handled = true;
            }
        }

        /// <summary>
        /// Replaces the selection with every unfiltered attack whose lane the box
        /// covers. The box's HEIGHT means nothing — it is always drawn over the whole
        /// track, because a box that selected by accent level as well as by position
        /// was not asked for and would be invisible in the drawing.
        /// </summary>
        private void SelectEventsInSpan(double left, double right)
        {
            _selectedAttacks.Clear();

            int firstLane = LaneIndexAt(left);
            int lastLane = LaneIndexAt(right);
            for (int i = firstLane; i <= lastLane && i < _bars.Count; i++)
            {
                if (_bars[i].Level > 0 && !_bars[i].IsFiltered)
                    _selectedAttacks.Add(i);
            }

            for (int i = 0; i < _bars.Count; i++)
                _bars[i].IsSelected = _selectedAttacks.Contains(i);

            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        private void UpdateSelectionBox(double x)
        {
            double left = Math.Max(0, Math.Min(_boxAnchorX, x));
            double right = Math.Max(_boxAnchorX, x);
            Canvas.SetLeft(SelectionBox, left);
            SelectionBox.Width = Math.Max(0, right - left);
            SelectionBox.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Moves the drag along with the pointer, clamped to the window the rule leaves
        /// it (D268 and its first amendment): no member may reach an event outside the
        /// group and none of those events moves. The distance is measured from the
        /// position the press landed on, so the group does not jump under the pointer.
        /// <para>The readout above the strip is set to the FIRST member's landing
        /// position, wherever inside the group the press was — his order 2026-08-30.</para>
        /// </summary>
        private void UpdateDragTarget(double x)
        {
            if (_dragMembers is not { Count: > 0 } members)
                return;

            _dragShift = Math.Clamp(
                LaneIndexAt(x) - _dragPressedAt, _dragShiftRange.Min, _dragShiftRange.Max);

            ShowDragTargetMarkers();
            SetActiveVisibleIndex(members[0] + _dragShift);
        }

        /// <summary>
        /// Draws one marker on each landing position of the drag — a lone event has one,
        /// a group one per member, so the whole group's landing place is visible before
        /// the button is released.
        /// </summary>
        private void ShowDragTargetMarkers()
        {
            if (_dragMembers is not { } members)
                return;

            while (_dragMarkers.Count < members.Count)
            {
                var marker = new Border
                {
                    Height = 200,
                    IsHitTestVisible = false,
                    Background = DragMarkerBrush
                };
                Canvas.SetTop(marker, 0);
                AccentMapCanvas.Children.Add(marker);
                _dragMarkers.Add(marker);
            }

            double width = Math.Max(2.0, _effectiveBarWidth);
            for (int i = 0; i < _dragMarkers.Count; i++)
            {
                if (i >= members.Count)
                {
                    _dragMarkers[i].Visibility = Visibility.Collapsed;
                    continue;
                }

                _dragMarkers[i].Width = width;
                Canvas.SetLeft(_dragMarkers[i], (members[i] + _dragShift) * _effectiveBarWidth);
                _dragMarkers[i].Visibility = Visibility.Visible;
            }
        }

        /// <summary>Takes every drag marker off the canvas.</summary>
        private void ClearDragMarkers()
        {
            foreach (var marker in _dragMarkers)
                AccentMapCanvas.Children.Remove(marker);
            _dragMarkers.Clear();
        }

        // ── Wheel gestures ──

        private void OnCanvasMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // W + wheel zooms the lane width.
            if (Keyboard.IsKeyDown(Key.W))
            {
                AdjustBarZoom(widen: e.Delta > 0);
                e.Handled = true;
            }
            // Q + wheel pans the strip horizontally (smooth, donor behavior).
            // Wheel up scrolls toward the start, wheel down toward the end.
            //
            // The step is a quarter of what is ON SCREEN, so four clicks cross the view
            // whatever the zoom (his report 2026-08-30: "the rhythm map only shows one
            // measure, and when more than one bar is created, you can't see it"). It
            // used to be three times `_effectiveBarWidth`, which is the width of ONE
            // GRID POSITION — a 256th note — so at the studio's grid a click moved 24px
            // against a measure 822px wide: thirty-four clicks to reach the next bar,
            // which is why the rest of the strip could not be got to.
            else if (Keyboard.IsKeyDown(Key.Q))
            {
                double step = Math.Max(AccentScrollViewer.ViewportWidth / 4, _effectiveBarWidth * 3);
                double target = AccentScrollViewer.HorizontalOffset + (e.Delta > 0 ? -step : step);
                AccentScrollViewer.ScrollToHorizontalOffset(target);
                e.Handled = true;
            }
            // Ctrl + wheel adjusts the minimum-level display filter.
            else if (Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl))
            {
                MinAccentLevel = e.Delta > 0 ? _minAccentLevel + 1 : _minAccentLevel - 1;
                e.Handled = true;
            }
            // Shift + wheel edits the ACTIVE bar's level (proximity-resolved, wrapping 8→0).
            else if (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift))
            {
                double x = e.GetPosition(AccentMapCanvas).X;
                SetActiveVisibleIndex(ResolveActiveIndex(x));

                if (_activeVisibleIndex is int idx && idx >= 0 && idx < _bars.Count)
                {
                    var bar = _bars[idx];
                    if (bar.IsFiltered)
                    {
                        // Below the display filter: inert until the filter is
                        // lowered to re-include it.
                        e.Handled = true;
                        return;
                    }
                    int newLevel = e.Delta > 0 ? (bar.Level + 1) % 9 : (bar.Level + 8) % 9;
                    bar.Level = newLevel;
                    _levels[bar.GridIndex] = newLevel; // write-through: the strip is the truth
                    LevelsChanged?.Invoke(this, EventArgs.Empty);
                }
                e.Handled = true;
            }
            else
            {
                e.Handled = true;
            }
        }

        private void OnLegendLevelClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is not FrameworkElement fe) return;

            if (fe.Tag is string s && int.TryParse(s, out var level))
            {
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                    RaiseVisibleBarsTo(level);
                else
                {
                    MinAccentLevel = level;
                }
                e.Handled = true;
            }
        }

        /// <summary>
        /// Shift+click on a legend swatch: raises every visible bar below that level
        /// up to it — a dynamics floor. Only existing attacks that survive the display
        /// filter move; filtered (thinned) positions and silent level-0 lanes are left
        /// alone, so no new attacks are created. Writes through to the strip.
        /// </summary>
        private void RaiseVisibleBarsTo(int level)
        {
            level = Math.Clamp(level, 0, 8);
            bool changed = false;
            for (int i = 0; i < _levels.Length; i++)
            {
                if (_levels[i] > 0 && _levels[i] >= _minAccentLevel && _levels[i] < level)
                {
                    _levels[i] = level;
                    changed = true;
                }
            }
            if (!changed)
                return;

            double offset = AccentScrollViewer.HorizontalOffset;
            RebuildBars();
            AccentScrollViewer.ScrollToHorizontalOffset(offset);
            LevelsChanged?.Invoke(this, EventArgs.Empty);
        }

        // ── Note-symbol readout ──

        /// <summary>
        /// The note value of a position's offset from its measure's downbeat, in compact
        /// standard notation (donor algorithm). Positions whose offset is not a whole
        /// number of 256th notes, and offsets of a whole note or more that overflow the
        /// bit form, show no symbol.
        /// </summary>
        private string NoteSymbolForPositionInMeasure(int positionInMeasure)
        {
            if (_gridResolution <= 0 || positionInMeasure <= 1)
                return string.Empty;

            ulong measureChronons = (ulong)_signature.BeatsPerMeasure *
                (ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)_signature.BeatUnit);
            ulong offsetChronons = (ulong)(positionInMeasure - 1) * (measureChronons / (ulong)_gridResolution);

            ulong per256th = ChrononTime.CHRONONS_PER_WHOLE_NOTE / 256;
            if (per256th == 0 || offsetChronons % per256th != 0)
                return string.Empty;

            ulong units64 = offsetChronons / per256th;
            if (units64 == 0 || units64 >= 512)
                return string.Empty;
            int units = (int)units64;

            // A run of set bits from 2^high down to 2^low collapses into the note at
            // 2^high with (high - low) augmentation dots; largest values first.
            string result = string.Empty;
            int bit = 8; // 2^8 = whole ... 2^0 = 256th
            while (bit >= 0)
            {
                if ((units & (1 << bit)) == 0) { bit--; continue; }

                int high = bit;
                while (bit - 1 >= 0 && (units & (1 << (bit - 1))) != 0)
                    bit--;
                int low = bit;
                bit--;

                string glyph = NoteGlyph(256 >> high) + new string('.', high - low);
                result += (result.Length > 0 ? " " : string.Empty) + glyph;
            }
            return result;
        }

        /// <summary>Standard-notation glyph for a plain note value (1 = whole … 128 = 128th).</summary>
        private static string NoteGlyph(int denominator) => denominator switch
        {
            1 => "\U0001D15D",     // whole note
            2 => "\U0001D15E",     // half note
            4 => "\U0001D15F",     // quarter note
            8 => "\U0001D160",     // eighth note
            16 => "\U0001D161",    // sixteenth note
            32 => "\U0001D162",    // thirty-second note
            64 => "\U0001D163",    // sixty-fourth note
            _ => "\U0001D164",     // hundred-twenty-eighth note (and finer)
        };

        // ── Settings ──

        /// <summary>
        /// Reads the persisted accent-level line opacity from Settings and applies it to
        /// the reference-line overlay. Non-fatal on any failure — the XAML default stands.
        /// </summary>
        private void ApplyAccentLineOpacityFromSettings()
        {
            try
            {
                var settings = new SharedSettingsStore().Load();
                double fraction = Math.Clamp(settings.AccentLevelLineOpacityPercent, 0.0, 100.0) / 100.0;
                if (LevelLinesOverlay != null)
                    LevelLinesOverlay.Opacity = fraction;
            }
            catch
            {
                // Leave the overlay at its XAML default opacity.
            }
        }
    }

    /// <summary>
    /// A finished drag on the rhythm strip: the grid positions the events stand on now
    /// and how far along the strip they are to be shifted (D268 and its first
    /// amendment). One dragged event is a group of one. The move itself is the
    /// listener's to make, over both the levels and the written durations.
    /// </summary>
    public sealed class RhythmEventMoveEventArgs : EventArgs
    {
        public RhythmEventMoveEventArgs(IReadOnlyList<int> positions, int shift)
        {
            Positions = positions;
            Shift = shift;
        }

        /// <summary>The grid positions the events stand on now, in order.</summary>
        public IReadOnlyList<int> Positions { get; }

        /// <summary>How far each of them moves, in grid positions; negative is earlier.</summary>
        public int Shift { get; }
    }

    /// <summary>
    /// One visible lane of the rhythm strip (copy of the Meter dialog's
    /// AccentBarViewModel, extended with measure identity and the active-lane
    /// highlight; the unused delimiter machinery was dropped).
    /// </summary>
    public sealed class RhythmBarViewModel : INotifyPropertyChanged
    {
        private int _level;
        private double _canvasLeft;
        private double _width = 9.0;
        private bool _isActiveLane;
        private bool _isSelected;

        private const double TrackHeight = 200.0;
        private const double MinVisibleHeight = 2.0;

        private static readonly Brush[] LevelBrushes = CreateLevelBrushes();

        private static Brush[] CreateLevelBrushes()
        {
            string[] colors =
            {
                "#FF000000",  // 0 black
                "#FF7805AD",  // 1 purple
                "#FF007CCF",  // 2 blue
                "#FF02B59A",  // 3 cyan
                "#FF02BA1B",  // 4 green
                "#FFAAFF00",  // 5 yellow-green
                "#FFF8FF1F",  // 6 yellow
                "#FFFF6B21",  // 7 orange
                "#FFFF0A43"   // 8 red-pink
            };
            var converter = new BrushConverter();
            var brushes = new Brush[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                brushes[i] = (Brush)converter.ConvertFromString(colors[i])!;
                brushes[i].Freeze();
            }
            return brushes;
        }

        public RhythmBarViewModel(int gridIndex, int level, int measureNumber, int positionInMeasure, bool isMeasureStart, bool isFiltered = false)
        {
            GridIndex = gridIndex;
            _level = Math.Clamp(level, 0, 8);
            MeasureNumber = measureNumber;
            PositionInMeasure = positionInMeasure;
            IsMeasureStart = isMeasureStart;
            IsFiltered = isFiltered;
        }

        /// <summary>
        /// Below the minimum-level display filter: the lane stays in place but its
        /// bar renders empty and wheel edits are refused until the filter is lowered.
        /// </summary>
        public bool IsFiltered { get; }

        /// <summary>0-based index into the full level strip (survives display filtering).</summary>
        public int GridIndex { get; }

        public int MeasureNumber { get; }
        public int PositionInMeasure { get; }
        public bool IsMeasureStart { get; }

        public Visibility MeasureStartVisibility => IsMeasureStart ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>
        /// The barline is drawn at interior measure starts only: the strip's first
        /// lane has no preceding measure to delimit, and the line would sit on top
        /// of the leading downbeat's accent bar as a white band on its left edge.
        /// </summary>
        public Visibility BarlineVisibility =>
            IsMeasureStart && GridIndex > 0 ? Visibility.Visible : Visibility.Collapsed;

        public bool IsActiveLane
        {
            get => _isActiveLane;
            set
            {
                if (_isActiveLane == value) return;
                _isActiveLane = value;
                OnPropertyChanged(nameof(ActiveLaneVisibility));
            }
        }

        public Visibility ActiveLaneVisibility => _isActiveLane ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>
        /// This lane's attack is in the box selection (D268). Only attacks are ever
        /// selected, so a lane at level 0 never carries the mark.
        /// </summary>
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                OnPropertyChanged(nameof(SelectedVisibility));
            }
        }

        public Visibility SelectedVisibility => _isSelected ? Visibility.Visible : Visibility.Collapsed;

        public double Width
        {
            get => _width;
            set
            {
                if (Math.Abs(_width - value) < 0.01) return;
                _width = value;
                OnPropertyChanged();
            }
        }

        public double CanvasLeft
        {
            get => _canvasLeft;
            set
            {
                if (Math.Abs(_canvasLeft - value) < 0.01) return;
                _canvasLeft = value;
                OnPropertyChanged();
            }
        }

        public int Level
        {
            get => _level;
            set
            {
                var clamped = Math.Clamp(value, 0, 8);
                if (_level == clamped) return;

                _level = clamped;
                OnPropertyChanged();
                OnPropertyChanged(nameof(BarHeight));
                OnPropertyChanged(nameof(Color));
            }
        }

        public double BarHeight
        {
            get
            {
                if (IsFiltered)
                    return 0; // filtered lanes render empty; the lane itself remains
                var h = (_level / 8.0) * TrackHeight;
                if (_level > 0 && h < MinVisibleHeight) h = MinVisibleHeight;
                return h;
            }
        }

        public Brush Color => LevelBrushes[_level];

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
