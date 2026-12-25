using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Carries a request to move the selected series note to a new pitch.
    /// Raised repeatedly while a note is dragged through rows (IsFinal false)
    /// and once when the drag is released (IsFinal true). The control never
    /// changes the series itself — the owner applies the move (plus whatever
    /// correction keeps the series formally serial) and writes back
    /// <see cref="TwoOctavePianoRollControl.SeriesPitches"/>.
    /// </summary>
    public sealed class NoteMoveRequestedEventArgs : EventArgs
    {
        public NoteMoveRequestedEventArgs(int orderIndex, int requestedMidiPitch, bool isFinal)
        {
            OrderIndex = orderIndex;
            RequestedMidiPitch = requestedMidiPitch;
            IsFinal = isFinal;
        }

        public int OrderIndex { get; }
        public int RequestedMidiPitch { get; }

        /// <summary>True on the release of a drag; false for the live moves during it.</summary>
        public bool IsFinal { get; }
    }

    /// <summary>
    /// Carries a request to move the whole LOCKED block of notes. Raised while
    /// a locked note is dragged (IsFinal false, once per cell crossed) and once
    /// on release (IsFinal true). The deltas are CUMULATIVE from the cell the
    /// drag started in — positive columns = rightward, positive semitones =
    /// upward. The control never changes the series itself; the owner applies
    /// the move and writes back <see cref="TwoOctavePianoRollControl.SeriesPitches"/>
    /// and the lock positions.
    /// </summary>
    public sealed class BlockMoveRequestedEventArgs : EventArgs
    {
        public BlockMoveRequestedEventArgs(int deltaColumns, int deltaSemitones, bool isFinal)
        {
            DeltaColumns = deltaColumns;
            DeltaSemitones = deltaSemitones;
            IsFinal = isFinal;
        }

        public int DeltaColumns { get; }
        public int DeltaSemitones { get; }

        /// <summary>True on the release of the drag; false for the live moves during it.</summary>
        public bool IsFinal { get; }
    }

    /// <summary>
    /// Carries the note a press landed on, so the owner can sound it (his
    /// order 2026-08-02: a click on a note highlights it AND plays it). It is
    /// raised on EVERY press that lands on a note, including a press that
    /// changes no selection — a repeat click on the already-selected note, a
    /// press on a locked note that grabs the block, a Ctrl+click either into
    /// or out of the selection. The selection-changed event cannot serve this
    /// purpose: it fires only when the anchor CHANGES, so it stays silent on
    /// all of those. The control neither sounds nor knows how to sound
    /// anything; the owner decides what a click should do.
    /// </summary>
    public sealed class NoteClickedEventArgs : EventArgs
    {
        public NoteClickedEventArgs(int orderIndex, int midiPitch)
        {
            OrderIndex = orderIndex;
            MidiPitch = midiPitch;
        }

        /// <summary>The order position of the note pressed (0-based).</summary>
        public int OrderIndex { get; }

        /// <summary>The note's MIDI pitch as the series holds it.</summary>
        public int MidiPitch { get; }
    }

    // RowMarker and RowMarkerKind moved to Models/Markers/RowMarker.cs when
    // markers became part of the row data (his ruling 2026-07-28, D42): the
    // melody asset holds them, and the Models layer cannot depend on Views.

    /// <summary>
    /// Raised when a creation gesture in the marker lane finishes: a click on
    /// empty lane space asks for a POINT marker on that one column. The
    /// control adds nothing itself — the owner collects the required text ID
    /// and calls <see cref="TwoOctavePianoRollControl.AddMarker"/> (or
    /// nothing, when the user cancels the ID entry).
    ///
    /// A drag across columns used to ask for a SPAN marker; span marking left
    /// this studio by his order of 2026-08-12 (D148), so a point marker on one
    /// column is the only creation the lane makes.
    /// </summary>
    public sealed class MarkerCreationRequestedEventArgs : EventArgs
    {
        public MarkerCreationRequestedEventArgs(int column)
        {
            Column = column;
        }

        /// <summary>The order position the point marker will stand on.</summary>
        public int Column { get; }
    }

    /// <summary>
    /// Raised when the user DOUBLE-CLICKS a marker: the selected marker loads
    /// into its name entry (his ruling 2026-07-28 — single clicks only select,
    /// cycling through the flags standing on a shared spot; the double click
    /// is what opens the entry). The owner opens it; the control changes
    /// nothing itself.
    /// </summary>
    public sealed class MarkerEditRequestedEventArgs : EventArgs
    {
        public MarkerEditRequestedEventArgs(RowMarker marker, IReadOnlyList<RowMarker> stack)
        {
            Marker = marker;
            Stack = stack;
        }

        /// <summary>The marker to load — the topmost of the stack.</summary>
        public RowMarker Marker { get; }

        /// <summary>
        /// Every marker standing on the spot that was double-clicked, topmost
        /// first, so the name entry's numbered button can walk the stack (his
        /// spec 2026-07-30). A lone marker gives a one-member list.
        /// </summary>
        public IReadOnlyList<RowMarker> Stack { get; }
    }

    /// <summary>
    /// A two-octave piano-roll display for an ordered pitch series: a pitch-name
    /// lane on top (one note name per order position), a marker lane under it
    /// (point markers on order positions, each carrying its text ID — his spec
    /// 2026-07-27, D36; span marking left this studio with D148, 2026-08-12),
    /// 24 semitone rows below that
    /// (C4 = MIDI 60 at the bottom row up to B5 = MIDI 83 at the top row), one
    /// column per order position (1..12), a piano-key gutter on the left and the
    /// order numbers along the bottom. Notes draw as plain gray rectangles; the
    /// selected note carries a magenta outline; a locked note
    /// (<see cref="LockedColumns"/>) fills blue.
    ///
    /// <see cref="LowestActivePitch"/>/<see cref="HighestActivePitch"/> bound
    /// the active range (the Range-slider limit): rows outside it are dimmed and
    /// drags cannot enter them.
    ///
    /// Clicking a note block selects just that note; Ctrl+clicking a note adds
    /// it to or removes it from the selection, so several notes can be held
    /// selected at once (<see cref="SelectedColumns"/>). Clicking an empty cell
    /// clears the whole selection, and dragging from an empty cell pulls out a
    /// group-select box — every note the box touches is selected on release.
    /// Every selected note carries the magenta outline. Holding the button down
    /// on a note (a plain click, not Ctrl) and moving the pointer drags that
    /// one note through the rows of its own column, raising
    /// <see cref="NoteMoveRequested"/> at each row crossed and once on release;
    /// a drag only runs when a single note is selected.
    ///
    /// A plain press on a LOCKED note instead grabs the whole locked block:
    /// dragging moves the pointer through cells and raises
    /// <see cref="BlockMoveRequested"/> with the cumulative column/semitone
    /// deltas from the starting cell (the owner moves the block). Locked
    /// notes are selected with Ctrl+click or the group-select box.
    /// </summary>
    public class TwoOctavePianoRollControl : FrameworkElement
    {
        public const int LowestMidiPitch = 60;   // C4, bottom row
        public const int PitchRowCount = 24;     // two octaves: C4..B5
        public const int OrderColumnCount = 12;  // one column per series position

        // Public so the staff lane above the roll can share the same column
        // geometry (its noteheads stand directly over the roll's columns).
        public const double KeyGutterWidth = 40.0;
        private const double PitchNameLaneHeight = 16.0;
        // The marker lane between the pitch-name lane and the note grid:
        // holds the row's point markers (his spec 2026-07-27, D36).
        // 16 until his order of 2026-07-31 raised it by half (D65); the
        // marker shapes derive their heights from it and grew with it.
        private const double MarkerLaneHeight = 24.0;
        private const double OrderStripHeight = 16.0;

        private static readonly string[] PitchClassNames =
            { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        private static readonly bool[] IsBlackKey =
            { false, true, false, true, false, false, true, false, true, false, true, false };

        public static readonly DependencyProperty SeriesPitchesProperty =
            DependencyProperty.Register(
                nameof(SeriesPitches),
                typeof(IReadOnlyList<int>),
                typeof(TwoOctavePianoRollControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// The displayed series as ordered MIDI pitches (index = order position).
        /// Pitches outside C4..B5 are not drawn. Null or empty shows the bare grid.
        /// </summary>
        public IReadOnlyList<int>? SeriesPitches
        {
            get => (IReadOnlyList<int>?)GetValue(SeriesPitchesProperty);
            set => SetValue(SeriesPitchesProperty, value);
        }

        public static readonly DependencyProperty SelectedOrderIndexProperty =
            DependencyProperty.Register(
                nameof(SelectedOrderIndex),
                typeof(int),
                typeof(TwoOctavePianoRollControl),
                new FrameworkPropertyMetadata(-1,
                    FrameworkPropertyMetadataOptions.AffectsRender,
                    (d, e) => ((TwoOctavePianoRollControl)d).SelectedNoteChanged?.Invoke(d, EventArgs.Empty)));

        /// <summary>
        /// The single-note edit anchor: the order position of the lone selected
        /// note when exactly one is selected, or -1 when none or more than one
        /// is selected. Arrow-key and drag editing act on this anchor, so those
        /// edits run only against a single selection.
        /// </summary>
        public int SelectedOrderIndex
        {
            get => (int)GetValue(SelectedOrderIndexProperty);
            set => SetValue(SelectedOrderIndexProperty, value);
        }

        // The full selection: the order positions of every selected note. A
        // single-note selection holds one entry (mirrored by SelectedOrderIndex);
        // Ctrl+click builds a multi-note selection here.
        private readonly HashSet<int> _selectedColumns = new();

        /// <summary>
        /// The order positions of all currently selected notes.
        /// </summary>
        public IReadOnlyCollection<int> SelectedColumns => _selectedColumns;

        // The locked notes: order positions whose notes are held constant
        // through generation. Locked notes draw with the blue fill.
        private readonly HashSet<int> _lockedColumns = new();

        /// <summary>
        /// The order positions of all locked notes. The owner reads this to
        /// hold those notes constant while regenerating the rest.
        /// </summary>
        public IReadOnlyCollection<int> LockedColumns => _lockedColumns;

        /// <summary>
        /// Locks or unlocks the given order positions. A locked note draws
        /// with the blue fill; lock state is independent of the selection
        /// and survives selection changes and new trials.
        /// </summary>
        public void SetColumnLockState(IEnumerable<int> columns, bool locked)
        {
            bool changed = false;
            foreach (int c in columns)
                changed |= locked ? _lockedColumns.Add(c) : _lockedColumns.Remove(c);
            if (changed) InvalidateVisual();
        }

        // The marker lane's content (his spec, D36): point markers on order
        // positions, each carrying its user-entered text ID.
        //
        // A row loaded for editing may also carry SPAN markers made before his
        // order of 2026-08-12 (D148) took span marking out of this studio, or
        // written elsewhere. They ride in this list untouched so that saving
        // the edited row keeps them, but the lane neither draws nor hit-tests
        // them: nothing in this studio can select, rename or delete a span.
        private readonly List<RowMarker> _markers = new();
        private RowMarker? _selectedMarker;

        /// <summary>The markers now in the lane, in creation order.</summary>
        public IReadOnlyList<RowMarker> Markers => _markers;

        /// <summary>The marker now selected in the lane (magenta outline), or null.</summary>
        public RowMarker? SelectedMarker => _selectedMarker;

        /// <summary>
        /// Raised when a creation gesture in the marker lane finishes; the
        /// owner collects the required text ID and calls <see cref="AddMarker"/>.
        /// </summary>
        public event EventHandler<MarkerCreationRequestedEventArgs>? MarkerCreationRequested;

        /// <summary>Adds a marker to the lane.</summary>
        public void AddMarker(RowMarker marker)
        {
            _markers.Add(marker);
            InvalidateVisual();
        }

        /// <summary>Removes one marker (deselecting it if it was selected).</summary>
        public void RemoveMarker(RowMarker marker)
        {
            if (!_markers.Remove(marker)) return;
            if (ReferenceEquals(_selectedMarker, marker)) _selectedMarker = null;
            _selectedBeforePress = null;
            InvalidateVisual();
        }

        /// <summary>Empties the marker lane (the studio reset path).</summary>
        public void ClearMarkers()
        {
            if (_markers.Count == 0) return;
            _markers.Clear();
            _selectedMarker = null;
            _selectedBeforePress = null;
            InvalidateVisual();
        }

        /// <summary>
        /// The Escape action for the marker lane (his ruling 2026-07-27:
        /// Escape cancels all actions): abandons a creation press still under
        /// the mouse, so releasing it asks for no marker. True when there was
        /// anything to cancel.
        /// </summary>
        public bool CancelMarkerGesture()
        {
            if (_markerPressColumn == null) return false;
            _markerPressColumn = null;
            if (IsMouseCaptured) ReleaseMouseCapture();
            InvalidateVisual();
            return true;
        }

        /// <summary>
        /// Raised when the user double-clicks a marker: the selected marker
        /// loads into its name entry (his ruling 2026-07-28).
        /// </summary>
        public event EventHandler<MarkerEditRequestedEventArgs>? MarkerEditRequested;

        // The marker selected when the latest lane press began. A double
        // click's first press cycles the selection; its second press uses
        // this to step back so the entry opens on the marker the user was
        // LOOKING at, not the next one round.
        private RowMarker? _selectedBeforePress;

        /// <summary>
        /// Selects one marker outright — the name entry's numbered button
        /// stepping through a stack (his spec 2026-07-30). Nothing happens if
        /// the marker is not in the lane.
        /// </summary>
        public void SelectMarker(RowMarker marker)
        {
            if (!_markers.Contains(marker)) return;
            _selectedMarker = marker;
            _selectedBeforePress = null;
            InvalidateVisual();
        }

        // The selection list of names standing on one spot, and the spot it
        // is showing for (so the pointer moving within one flag does not
        // rebuild it on every move). The listed markers ride as the list's
        // ItemsSource, so a clicked name knows which marker it is.
        private Popup? _markerStackHoverPopup;
        private ItemsControl? _markerStackHoverList;
        private Rect _markerStackHoverRect = Rect.Empty;

        /// <summary>
        /// Hovering a marker lists the names of every marker tied to that
        /// spot, but ONLY where more than one stands there (his spec
        /// 2026-07-30): with a stack drawn on one another, the list is what
        /// tells the user what is under the pointer. It is a SELECTION list
        /// (his ruling 2026-07-31): the pointer can move down into it, and
        /// clicking a name loads that marker into the name entry, exactly as
        /// a double-click on the marker on top loads that one.
        /// </summary>
        private void UpdateMarkerStackHoverList(Point pointer)
        {
            var hits = HitTestMarkersAt(pointer);
            if (hits.Count < 2)
            {
                HideMarkerStackHoverList();
                return;
            }

            double colWidth = (ActualWidth - KeyGutterWidth) / OrderColumnCount;
            Rect spot = PointMarkerRect(hits[0], KeyGutterWidth, colWidth);
            if (_markerStackHoverPopup?.IsOpen == true && spot == _markerStackHoverRect) return;

            if (_markerStackHoverPopup == null)
            {
                _markerStackHoverList = new ItemsControl
                {
                    Margin = new Thickness(0, 2, 0, 2),
                    Focusable = false
                };
                _markerStackHoverList.ItemTemplate = BuildHoverNameTemplate();
                var frame = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0, 0, 0)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)),
                    BorderThickness = new Thickness(1),
                    Child = _markerStackHoverList
                };
                frame.MouseLeave += (_, __) => ScheduleMarkerStackHoverHide();
                _markerStackHoverPopup = new Popup
                {
                    PlacementTarget = this,
                    Placement = PlacementMode.Bottom,
                    StaysOpen = true,
                    AllowsTransparency = true,
                    Child = frame
                };
            }

            _markerStackHoverList!.ItemsSource = hits;
            _markerStackHoverPopup!.PlacementRectangle = spot;
            _markerStackHoverRect = spot;
            _markerStackHoverPopup.IsOpen = true;
        }

        // The house drop-list item look on hover (ComboBoxStyles.xaml): the
        // dark fill and the teal name.
        private DataTemplate BuildHoverNameTemplate()
        {
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty,
                new System.Windows.Data.Binding(nameof(RowMarker.TextId)));
            text.SetValue(TextBlock.ForegroundProperty,
                new SolidColorBrush(Color.FromRgb(0xE6, 0xE6, 0xE6)));
            text.SetValue(TextBlock.BackgroundProperty, Brushes.Transparent);
            text.SetValue(TextBlock.FontSizeProperty, 12.0);
            text.SetValue(TextBlock.PaddingProperty, new Thickness(8, 2, 8, 2));
            text.SetValue(FrameworkElement.CursorProperty, Cursors.Hand);
            text.AddHandler(UIElement.MouseLeftButtonUpEvent,
                new MouseButtonEventHandler(MarkerStackHoverName_Click));
            var template = new DataTemplate { VisualTree = text };
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(TextBlock.BackgroundProperty,
                new SolidColorBrush(Color.FromRgb(0x22, 0x22, 0x22))));
            hover.Setters.Add(new Setter(TextBlock.ForegroundProperty,
                new SolidColorBrush(Color.FromRgb(0x1D, 0xDD, 0xE0))));
            template.Triggers.Add(hover);
            return template;
        }

        /// <summary>
        /// A click on a name in the stack list: that marker is selected in
        /// the lane and loaded into the name entry, and the listed stack
        /// rides along so the entry's numbered button can walk the rest
        /// (his ruling 2026-07-31; before it the names were display only).
        /// </summary>
        private void MarkerStackHoverName_Click(object sender, MouseButtonEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not RowMarker marker) return;
            var stack = _markerStackHoverList?.ItemsSource as IReadOnlyList<RowMarker>
                ?? new[] { marker };
            HideMarkerStackHoverList();
            _selectedMarker = marker;
            _selectedBeforePress = null;
            InvalidateVisual();
            e.Handled = true;
            MarkerEditRequested?.Invoke(this, new MarkerEditRequestedEventArgs(marker, stack));
        }

        /// <summary>
        /// Hides the stack list a beat after the pointer leaves this control
        /// or the list itself. Deferred, because crossing from the flag down
        /// INTO the list takes the pointer off this control on the way: when
        /// the check runs, a pointer standing over the list — or back over
        /// this control, whose own move handling then rules — keeps the list;
        /// anywhere else closes it.
        /// </summary>
        private void ScheduleMarkerStackHoverHide()
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,
                new Action(() =>
                {
                    if (_markerStackHoverPopup?.IsOpen != true
                        || _markerStackHoverPopup.Child is not FrameworkElement panel) return;
                    Point overList = Mouse.GetPosition(panel);
                    if (overList.X >= 0 && overList.X < panel.ActualWidth
                        && overList.Y >= 0 && overList.Y < panel.ActualHeight) return;
                    Point overRoll = Mouse.GetPosition(this);
                    if (overRoll.X >= 0 && overRoll.X < ActualWidth
                        && overRoll.Y >= 0 && overRoll.Y < ActualHeight) return;
                    HideMarkerStackHoverList();
                }));
        }

        private void HideMarkerStackHoverList()
        {
            if (_markerStackHoverPopup == null || !_markerStackHoverPopup.IsOpen) return;
            _markerStackHoverPopup.IsOpen = false;
            _markerStackHoverRect = Rect.Empty;
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            // Deferred, not immediate: the pointer may be on its way into
            // the stack list, which lies outside this control.
            ScheduleMarkerStackHoverHide();
        }

        /// <summary>
        /// Replaces one marker with another (the name entry's accept when it
        /// was opened on an existing marker).
        /// </summary>
        public void ReplaceMarker(RowMarker existing, RowMarker replacement)
        {
            int at = _markers.IndexOf(existing);
            if (at < 0) return;
            _markers[at] = replacement;
            if (ReferenceEquals(_selectedMarker, existing)) _selectedMarker = replacement;
            InvalidateVisual();
        }

        /// <summary>Clears every selection (and the edit anchor).</summary>
        public void ClearSelection()
        {
            if (_selectedColumns.Count == 0 && SelectedOrderIndex < 0) return;
            _selectedColumns.Clear();
            ReconcileAnchor();
        }

        /// <summary>
        /// Points <see cref="SelectedOrderIndex"/> at the lone selected note
        /// (or -1 for none/several) and repaints. Setting the anchor fires
        /// <see cref="SelectedNoteChanged"/>; a change among two-or-more
        /// selected notes leaves the anchor at -1 and only repaints.
        /// </summary>
        private void ReconcileAnchor()
        {
            int anchor = _selectedColumns.Count == 1 ? _selectedColumns.First() : -1;
            if (SelectedOrderIndex != anchor)
                SelectedOrderIndex = anchor;
            InvalidateVisual();
        }

        public static readonly DependencyProperty LowestActivePitchProperty =
            DependencyProperty.Register(
                nameof(LowestActivePitch),
                typeof(int),
                typeof(TwoOctavePianoRollControl),
                new FrameworkPropertyMetadata(LowestMidiPitch, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Bottom of the active (Range-limited) range; rows below it are dimmed.</summary>
        public int LowestActivePitch
        {
            get => (int)GetValue(LowestActivePitchProperty);
            set => SetValue(LowestActivePitchProperty, value);
        }

        public static readonly DependencyProperty HighestActivePitchProperty =
            DependencyProperty.Register(
                nameof(HighestActivePitch),
                typeof(int),
                typeof(TwoOctavePianoRollControl),
                new FrameworkPropertyMetadata(LowestMidiPitch + PitchRowCount - 1,
                    FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Top of the active (Range-limited) range; rows above it are dimmed.</summary>
        public int HighestActivePitch
        {
            get => (int)GetValue(HighestActivePitchProperty);
            set => SetValue(HighestActivePitchProperty, value);
        }

        public static readonly DependencyProperty PlayheadOrderIndexProperty =
            DependencyProperty.Register(
                nameof(PlayheadOrderIndex),
                typeof(int),
                typeof(TwoOctavePianoRollControl),
                new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// Order position of the note currently sounding, or -1 for none. That
        /// note's own rectangle fills teal while it sounds — nothing else is
        /// marked (no column frame, no pitch-lane mark). The owner sets this
        /// during playback only and returns it to -1 when the sound stops.
        /// </summary>
        public int PlayheadOrderIndex
        {
            get => (int)GetValue(PlayheadOrderIndexProperty);
            set => SetValue(PlayheadOrderIndexProperty, value);
        }

        /// <summary>Raised whenever <see cref="SelectedOrderIndex"/> changes.</summary>
        public event EventHandler? SelectedNoteChanged;

        /// <summary>Raised when the user drags the selected note to another row.</summary>
        public event EventHandler<NoteMoveRequestedEventArgs>? NoteMoveRequested;

        /// <summary>
        /// Raised on every press that lands on a note, whether or not the
        /// selection changed by it (his order 2026-08-02). See
        /// <see cref="NoteClickedEventArgs"/>.
        /// </summary>
        public event EventHandler<NoteClickedEventArgs>? NoteClicked;

        /// <summary>
        /// Raised while a locked note is dragged: the whole locked block is
        /// being moved. Cumulative column/semitone deltas from the drag's
        /// starting cell; once more with IsFinal on release.
        /// </summary>
        public event EventHandler<BlockMoveRequestedEventArgs>? BlockMoveRequested;

        // Row most recently raised for during the active drag; null when no drag.
        private int? _dragLastRowIndex;

        // Block drag (a plain press on a LOCKED note grabs the whole block):
        // the cell the drag started in and the deltas most recently raised.
        private int? _blockDragStartColumn;
        private int _blockDragStartRow;
        private int _blockDragLastDeltaColumns;
        private int _blockDragLastDeltaSemitones;

        // Anchor corner of the group-select drag box (the point pressed on empty
        // space), and the box as currently dragged out; null when no box runs.
        private Point? _boxSelectAnchor;
        private Rect? _boxSelectRect;

        // Marker-lane creation gesture: the column pressed on empty lane
        // space; null when no lane gesture runs. Releasing the button asks the
        // owner for a POINT marker on that column. A drag across columns asked
        // for a SPAN until his order of 2026-08-12 (D148) took span marking
        // out of this studio; the pressed column is all the gesture carries
        // now, so where the pointer travels before the release changes
        // nothing.
        private int? _markerPressColumn;

        // Grid area shading and lines
        private static readonly Brush WhiteKeyRowBrush = new SolidColorBrush(Color.FromRgb(0x26, 0x26, 0x26));
        private static readonly Brush BlackKeyRowBrush = new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1D));
        private static readonly Pen RowLinePen = new Pen(new SolidColorBrush(Color.FromRgb(0x30, 0x30, 0x30)), 1.0);
        private static readonly Pen ColumnLinePen = new Pen(new SolidColorBrush(Color.FromRgb(0x30, 0x30, 0x30)), 1.0);
        private static readonly Pen OctaveLinePen = new Pen(new SolidColorBrush(Color.FromRgb(0x50, 0x50, 0x50)), 1.0);
        private static readonly Brush InactiveRangeDimBrush = new SolidColorBrush(Color.FromArgb(0x99, 0x10, 0x10, 0x10));

        // Key gutter
        private static readonly Brush WhiteKeyBrush = new SolidColorBrush(Color.FromRgb(0xD8, 0xD8, 0xD8));
        private static readonly Brush BlackKeyBrush = new SolidColorBrush(Color.FromRgb(0x14, 0x14, 0x14));

        // Pitch-name lane
        private static readonly Brush PitchLaneBackgroundBrush = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A));
        private static readonly Brush PitchLaneTextBrush = new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC));

        // Marker lane (the empty container below the pitch-name lane).
        private static readonly Brush MarkerLaneBackgroundBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x22, 0x22));

        // Notes, selection and labels
        private static readonly Brush NoteFillBrush = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0x9A));
        // Locked notes (held constant through generation) fill blue.
        private static readonly Brush LockedNoteBrush = new SolidColorBrush(Color.FromRgb(0x2F, 0x6A, 0xE6));
        private static readonly Pen NoteBorderPen = new Pen(new SolidColorBrush(Color.FromRgb(0x6A, 0x6A, 0x6A)), 1.0);
        private static readonly Pen SelectedNotePen = new Pen(new SolidColorBrush(Color.FromRgb(0xE0, 0x22, 0xB0)), 1.5);
        private static readonly Brush OrderNumberBrush = new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x99));

        // The sounding note during playback: its rectangle fills teal. The phrase a section shows
        // in the Navigator marks its sounding note with it too (D508 thirteenth amendment).
        internal static readonly Brush PlayingNoteBrush = new SolidColorBrush(Color.FromRgb(0x1D, 0xDD, 0xE0));

        // Group-select drag box: magenta, like the selection it builds.
        private static readonly Pen BoxSelectPen = new Pen(new SolidColorBrush(Color.FromArgb(0xC0, 0xE0, 0x22, 0xB0)), 1.0);
        private static readonly Brush BoxSelectFillBrush = new SolidColorBrush(Color.FromArgb(0x20, 0xE0, 0x22, 0xB0));

        // Markers in the marker lane: teal shapes carrying their ID text.
        private static readonly Brush MarkerBrush = new SolidColorBrush(Color.FromRgb(0x1D, 0xDD, 0xE0));
        private static readonly Brush MarkerTextBrush = new SolidColorBrush(Color.FromRgb(0x0A, 0x28, 0x29));
        // The SELECTED marker: its shape itself fills magenta (his ruling
        // 2026-07-28) — no outline is drawn around it.
        private static readonly Brush SelectedMarkerBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0x22, 0xB0));

        // The marker-lane legend (his order 2026-07-31, D65): a WHITE point
        // triangle standing in the lane's gutter part — the space over the
        // keyboard column, which markers never use — with a tooltip on that
        // area telling how a point marker is placed. It carried a white span
        // flag beside the triangle until D148 (2026-08-12) ended span marking
        // here.
        private static readonly Brush LegendBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));

        private static readonly Typeface LabelTypeface = new Typeface("Segoe UI");

        static TwoOctavePianoRollControl()
        {
            foreach (var f in new Freezable[]
            {
                (Freezable)WhiteKeyRowBrush, (Freezable)BlackKeyRowBrush, RowLinePen, ColumnLinePen,
                OctaveLinePen, (Freezable)InactiveRangeDimBrush, (Freezable)WhiteKeyBrush,
                (Freezable)BlackKeyBrush, (Freezable)PitchLaneBackgroundBrush,
                (Freezable)PitchLaneTextBrush, (Freezable)MarkerLaneBackgroundBrush,
                (Freezable)NoteFillBrush,
                (Freezable)LockedNoteBrush, NoteBorderPen,
                SelectedNotePen, (Freezable)OrderNumberBrush, (Freezable)PlayingNoteBrush,
                BoxSelectPen, (Freezable)BoxSelectFillBrush,
                (Freezable)MarkerBrush, (Freezable)MarkerTextBrush,
                (Freezable)SelectedMarkerBrush, (Freezable)LegendBrush
            })
            {
                f.Freeze();
            }
        }

        public TwoOctavePianoRollControl()
        {
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;

            // The tooltip belongs to the marker-lane LEGEND alone —
            // OnToolTipOpening suppresses it everywhere else on the roll.
            ToolTip = "Point markers are placed in this lane: click an empty "
                + "spot on one position and enter the required name. "
                + "Double-click a marker to open its name; hover a spot where "
                + "several markers stand to list them.";
        }

        // The lane's gutter part, where the legend stands and its tooltip lives.
        private static Rect MarkerLegendRect
            => new Rect(0, PitchNameLaneHeight, KeyGutterWidth, MarkerLaneHeight);

        protected override void OnToolTipOpening(ToolTipEventArgs e)
        {
            base.OnToolTipOpening(e);
            if (!MarkerLegendRect.Contains(Mouse.GetPosition(this)))
                e.Handled = true;
        }

        private static int RowIndexOfPitch(int pitch) => PitchRowCount - 1 - (pitch - LowestMidiPitch);
        private static int PitchOfRowIndex(int rowIndex) => LowestMidiPitch + (PitchRowCount - 1 - rowIndex);

        // Top of the marker lane's lower edge: below the pitch-name lane and
        // the marker lane. The note grid starts here when nothing is squeezing
        // it (see NoteGridTop).
        private const double GridTop = PitchNameLaneHeight + MarkerLaneHeight;

        public static readonly DependencyProperty LaneSqueezeHeightProperty =
            DependencyProperty.Register(
                nameof(LaneSqueezeHeight),
                typeof(double),
                typeof(TwoOctavePianoRollControl),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// Vertical space held open under the marker lane, in pixels. The 24
        /// pitch rows are SQUEEZED into whatever height is left, so the roll
        /// keeps its overall size and the order-number strip stays at the
        /// bottom; nothing is covered over (his ruling 2026-07-28). The
        /// marker-name entry control sets this to its own height while it is
        /// open, so it stands in the opened band rather than over the notes.
        /// </summary>
        public double LaneSqueezeHeight
        {
            get => (double)GetValue(LaneSqueezeHeightProperty);
            set => SetValue(LaneSqueezeHeightProperty, value);
        }

        /// <summary>Top of the note grid, pushed down by any lane squeeze.</summary>
        private double NoteGridTop => GridTop + Math.Max(0, LaneSqueezeHeight);

        private double GridHeight => Math.Max(0, ActualHeight - NoteGridTop - OrderStripHeight);

        /// <summary>Cell under a control-space point; false when outside the note grid.</summary>
        private bool TryHitCell(Point p, out int column, out int rowIndex)
        {
            column = -1;
            rowIndex = -1;
            double gridWidth = ActualWidth - KeyGutterWidth;
            double gridHeight = GridHeight;
            if (gridWidth <= 0 || gridHeight <= 0) return false;
            if (p.X < KeyGutterWidth || p.X >= ActualWidth) return false;
            double gridTop = NoteGridTop;
            if (p.Y < gridTop || p.Y >= gridTop + gridHeight) return false;

            column = Math.Min((int)((p.X - KeyGutterWidth) / (gridWidth / OrderColumnCount)), OrderColumnCount - 1);
            rowIndex = Math.Min((int)((p.Y - gridTop) / (gridHeight / PitchRowCount)), PitchRowCount - 1);
            return true;
        }

        /// <summary>Column under an X coordinate, clamped into the roll.</summary>
        private int ColumnFromX(double x)
        {
            double gridWidth = ActualWidth - KeyGutterWidth;
            if (gridWidth <= 0) return 0;
            int column = (int)((x - KeyGutterWidth) / (gridWidth / OrderColumnCount));
            return Math.Max(0, Math.Min(OrderColumnCount - 1, column));
        }

        /// <summary>
        /// The lane rectangle a POINT marker draws (and hit-tests) in. Markers
        /// standing on one position draw ON TOP OF EACH OTHER: he ruled the
        /// sideways spreading out on 2026-07-30 ("very bad idea"). A stack is
        /// read instead by hovering it, which lists the names — a click on a
        /// name loads that marker into the name entry (his ruling 2026-07-31)
        /// — and walked by the numbered button in the name entry.
        /// </summary>
        private static Rect PointMarkerRect(RowMarker marker, double gridLeft, double colWidth)
        {
            double cx = gridLeft + (marker.FirstColumn + 0.5) * colWidth;
            return new Rect(cx - PointMarkerWidth / 2,
                PitchNameLaneHeight + (MarkerLaneHeight - PointMarkerHeight) / 2,
                PointMarkerWidth, PointMarkerHeight);
        }

        // The drawn triangle was 10 wide (a 12-wide rectangle inset 1 each
        // side); halved to 5 on his 2026-07-30 word, and the rectangle now IS
        // the shape, so the drawing takes no inset. The HEIGHT is fixed by
        // his order of 2026-07-31 (D66): the D65 lane raise had let the
        // shape stretch with the lane; it returns to its former size plus two
        // pixels — 12+2 — standing centered in the taller lane.
        private const double PointMarkerWidth = 5.0;
        private const double PointMarkerHeight = 14.0;

        // The hit target extends this far beyond each marker's drawn shape:
        // the triangles draw small (his 2026-07-28 word) but stay clickable.
        private const double MarkerHitPadding = 3.0;

        /// <summary>
        /// Every POINT marker whose padded shape contains the point,
        /// topmost-drawn first. Markers may stand on the same spot, so a
        /// click there can mean any of them.
        ///
        /// Span markers are skipped: since D148 (2026-08-12) this studio does
        /// no span marking, so a span riding on a loaded row cannot be hit,
        /// selected, renamed or deleted here.
        /// </summary>
        private List<RowMarker> HitTestMarkersAt(Point p)
        {
            var hits = new List<RowMarker>();
            double colWidth = (ActualWidth - KeyGutterWidth) / OrderColumnCount;
            if (colWidth <= 0) return hits;
            for (int i = _markers.Count - 1; i >= 0; i--)
            {
                var marker = _markers[i];
                if (marker.Kind != RowMarkerKind.Point) continue;
                var rect = PointMarkerRect(marker, KeyGutterWidth, colWidth);
                rect.Inflate(MarkerHitPadding, MarkerHitPadding);
                if (rect.Contains(p)) hits.Add(marker);
            }
            return hits;
        }

        /// <summary>
        /// A press in the marker lane (his ruling 2026-07-28). On a marker:
        /// a single click SELECTS it — the shape turns magenta. Where several
        /// markers stand on one spot, each further click steps the selection
        /// to the next one there, wrapping round. A DOUBLE click loads the
        /// selected marker into its name entry (its first press already
        /// cycled, so the second steps back before raising the event — the
        /// entry opens on the marker the user was looking at). On empty lane
        /// space: clears the selection and starts a creation gesture, which
        /// asks for a POINT marker on the pressed column when the button is
        /// released (D36; the span drag left with D148).
        /// </summary>
        private void HandleMarkerLanePress(Point pressPoint, int clickCount)
        {
            var hits = HitTestMarkersAt(pressPoint);
            if (hits.Count > 0)
            {
                if (clickCount >= 2)
                {
                    // The marker ON TOP loads, and the whole stack rides with
                    // it so the entry's numbered button can walk the rest (his
                    // spec 2026-07-30 — this supersedes D36's fourth amendment,
                    // where the double click opened whichever marker the first
                    // press had cycled to).
                    _selectedMarker = hits[0];
                    MarkerEditRequested?.Invoke(this,
                        new MarkerEditRequestedEventArgs(_selectedMarker, hits));
                }
                else
                {
                    _selectedBeforePress =
                        _selectedMarker != null && hits.Contains(_selectedMarker)
                            ? _selectedMarker : null;
                    int at = _selectedBeforePress != null ? hits.IndexOf(_selectedBeforePress) : -1;
                    _selectedMarker = hits[(at + 1) % hits.Count];
                }
            }
            else
            {
                _selectedBeforePress = null;
                _selectedMarker = null;
                _markerPressColumn = ColumnFromX(pressPoint.X);
                CaptureMouse();
            }
            InvalidateVisual();
        }

        /// <summary>Row for a pointer Y, clamped into the active (non-dimmed) range.</summary>
        private int RowIndexFromY(double y)
        {
            double gridHeight = GridHeight;
            if (gridHeight <= 0) return RowIndexOfPitch(HighestActivePitch);
            int row = (int)((y - NoteGridTop) / (gridHeight / PitchRowCount));
            int topRow = RowIndexOfPitch(Math.Min(HighestActivePitch, LowestMidiPitch + PitchRowCount - 1));
            int bottomRow = RowIndexOfPitch(Math.Max(LowestActivePitch, LowestMidiPitch));
            return Math.Max(topRow, Math.Min(bottomRow, row));
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);

            // Marker-lane presses (the band between the pitch-name lane and
            // the note grid): a press on a marker selects it; a press on
            // empty lane space starts a creation gesture, and the release
            // asks for a POINT marker on the pressed column (D36).
            var pressPoint = e.GetPosition(this);
            if (pressPoint.Y >= PitchNameLaneHeight && pressPoint.Y < GridTop
                && pressPoint.X >= KeyGutterWidth && pressPoint.X < ActualWidth)
            {
                HandleMarkerLanePress(pressPoint, e.ClickCount);
                e.Handled = true;
                return;
            }

            var series = SeriesPitches;
            if (series == null || !TryHitCell(pressPoint, out int column, out int rowIndex))
                return;

            // A press in the note grid takes the lane focus away from any
            // selected marker, so a later Delete press cannot surprise.
            if (_selectedMarker != null)
            {
                _selectedMarker = null;
                InvalidateVisual();
            }

            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            bool onNote = column < series.Count && series[column] >= LowestMidiPitch
                && series[column] < LowestMidiPitch + PitchRowCount
                && RowIndexOfPitch(series[column]) == rowIndex;

            // Every press that lands on a note names that note to the owner,
            // before any branch below touches the selection (his order
            // 2026-08-02: a click highlights the note AND sounds it). Raised
            // once, here, so all three note branches report alike - the
            // Ctrl+click toggle, the locked-block grab, and the plain select.
            if (onNote)
                NoteClicked?.Invoke(this, new NoteClickedEventArgs(column, series[column]));

            if (onNote && ctrl)
            {
                // Ctrl+click toggles this note in or out of the selection; no
                // drag runs while a multi-note selection is being built.
                if (!_selectedColumns.Remove(column))
                    _selectedColumns.Add(column);
                ReconcileAnchor();
            }
            else if (onNote && _lockedColumns.Contains(column))
            {
                // A plain press on a LOCKED note grabs the whole locked block:
                // dragging moves the block through columns and rows together.
                // The selection is untouched (select a locked note with
                // Ctrl+click or the group-select box).
                _blockDragStartColumn = column;
                _blockDragStartRow = rowIndex;
                _blockDragLastDeltaColumns = 0;
                _blockDragLastDeltaSemitones = 0;
                CaptureMouse();
            }
            else if (onNote)
            {
                // A plain press selects just this note and starts a possible drag.
                _selectedColumns.Clear();
                _selectedColumns.Add(column);
                ReconcileAnchor();
                _dragLastRowIndex = rowIndex;
                CaptureMouse();
            }
            else if (!ctrl)
            {
                // A plain press on empty space clears the whole selection and
                // anchors a group-select drag box; every note the box touches
                // is selected when the button is released.
                ClearSelection();
                _boxSelectAnchor = e.GetPosition(this);
                CaptureMouse();
            }
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!IsMouseCaptured)
            {
                UpdateMarkerStackHoverList(e.GetPosition(this));
                return;
            }
            HideMarkerStackHoverList();

            // A running marker-lane creation gesture ignores the pointer: the
            // marker it will ask for stands on the column that was pressed
            // (D148 — there is no span band to drag out any more).
            if (_markerPressColumn != null) return;

            // A running group-select box follows the pointer.
            if (_boxSelectAnchor is Point anchor)
            {
                _boxSelectRect = new Rect(anchor, e.GetPosition(this));
                InvalidateVisual();
                return;
            }

            // A running block drag: raise the cumulative deltas from the start
            // cell whenever the pointer crosses into another cell. The column
            // follows the pointer clamped to the roll; the row is clamped to
            // the active (non-dimmed) range like a single-note drag.
            if (_blockDragStartColumn is int startColumn)
            {
                var p = e.GetPosition(this);
                double gridWidth = ActualWidth - KeyGutterWidth;
                if (gridWidth <= 0) return;
                int column = (int)((p.X - KeyGutterWidth) / (gridWidth / OrderColumnCount));
                column = Math.Max(0, Math.Min(OrderColumnCount - 1, column));
                int blockRow = RowIndexFromY(p.Y);

                int deltaColumns = column - startColumn;
                int deltaSemitones = _blockDragStartRow - blockRow;
                if (deltaColumns != _blockDragLastDeltaColumns
                    || deltaSemitones != _blockDragLastDeltaSemitones)
                {
                    _blockDragLastDeltaColumns = deltaColumns;
                    _blockDragLastDeltaSemitones = deltaSemitones;
                    BlockMoveRequested?.Invoke(this,
                        new BlockMoveRequestedEventArgs(deltaColumns, deltaSemitones, isFinal: false));
                }
                return;
            }

            if (SelectedOrderIndex < 0 || _dragLastRowIndex == null) return;

            // The drag stays in the selected note's column; only the row follows
            // the pointer, so a horizontally drifting hand still lands cleanly.
            int row = RowIndexFromY(e.GetPosition(this).Y);
            if (row != _dragLastRowIndex.Value)
            {
                _dragLastRowIndex = row;
                NoteMoveRequested?.Invoke(this,
                    new NoteMoveRequestedEventArgs(SelectedOrderIndex, PitchOfRowIndex(row), isFinal: false));
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (!IsMouseCaptured) return;

            ReleaseMouseCapture();

            // Marker creation gesture released: the owner is asked for a POINT
            // marker on the pressed column and collects its required ID right
            // away. Nothing is drawn in the lane until that entry is accepted
            // (his specs 2026-07-27; the span band this branch used to leave
            // on screen went with D148).
            if (_markerPressColumn is int markerColumn)
            {
                _markerPressColumn = null;
                InvalidateVisual();
                MarkerCreationRequested?.Invoke(this,
                    new MarkerCreationRequestedEventArgs(markerColumn));
                e.Handled = true;
                return;
            }

            // Group-select box released: select every note it touches.
            if (_boxSelectAnchor != null)
            {
                if (_boxSelectRect is Rect box)
                    SelectNotesInRect(box);
                _boxSelectAnchor = null;
                _boxSelectRect = null;
                InvalidateVisual();
                e.Handled = true;
                return;
            }

            // Block drag released: raise the final cumulative deltas.
            if (_blockDragStartColumn != null)
            {
                int deltaColumns = _blockDragLastDeltaColumns;
                int deltaSemitones = _blockDragLastDeltaSemitones;
                _blockDragStartColumn = null;
                BlockMoveRequested?.Invoke(this,
                    new BlockMoveRequestedEventArgs(deltaColumns, deltaSemitones, isFinal: true));
                e.Handled = true;
                return;
            }

            int? lastRow = _dragLastRowIndex;
            _dragLastRowIndex = null;

            if (SelectedOrderIndex >= 0 && lastRow.HasValue)
            {
                NoteMoveRequested?.Invoke(this,
                    new NoteMoveRequestedEventArgs(SelectedOrderIndex, PitchOfRowIndex(lastRow.Value), isFinal: true));
            }
            e.Handled = true;
        }

        /// <summary>Selects exactly the notes whose rectangles the drag box touches.</summary>
        private void SelectNotesInRect(Rect box)
        {
            var series = SeriesPitches;
            if (series == null) return;

            double gridLeft = KeyGutterWidth;
            // The note grid's own top — the same one OnRender draws the cells
            // at, so the box picks exactly the notes it visibly touches.
            double gridTop = NoteGridTop;
            double gridWidth = ActualWidth - KeyGutterWidth;
            double gridHeight = GridHeight;
            if (gridWidth <= 0 || gridHeight <= 0) return;
            double rowHeight = gridHeight / PitchRowCount;
            double colWidth = gridWidth / OrderColumnCount;

            _selectedColumns.Clear();
            for (int i = 0; i < series.Count && i < OrderColumnCount; i++)
            {
                int pitch = series[i];
                if (pitch < LowestMidiPitch || pitch >= LowestMidiPitch + PitchRowCount) continue;
                int rowIndex = RowIndexOfPitch(pitch);
                var cell = new Rect(gridLeft + i * colWidth + 2, gridTop + rowIndex * rowHeight + 1,
                    colWidth - 4, Math.Max(2, rowHeight - 2));
                if (box.IntersectsWith(cell))
                    _selectedColumns.Add(i);
            }
            ReconcileAnchor();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double width = ActualWidth;
            double height = ActualHeight;
            if (width < KeyGutterWidth + OrderColumnCount
                || height < NoteGridTop + OrderStripHeight + PitchRowCount)
                return;

            double gridLeft = KeyGutterWidth;
            double gridTop = NoteGridTop;
            double gridWidth = width - KeyGutterWidth;
            double gridHeight = height - gridTop - OrderStripHeight;
            double rowHeight = gridHeight / PitchRowCount;
            double colWidth = gridWidth / OrderColumnCount;
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var series = SeriesPitches;

            // Pitch-name lane: the note name of each order position.
            dc.DrawRectangle(PitchLaneBackgroundBrush, null, new Rect(0, 0, width, PitchNameLaneHeight));
            if (series != null)
            {
                for (int i = 0; i < series.Count && i < OrderColumnCount; i++)
                {
                    int pitch = series[i];
                    if (pitch < LowestMidiPitch || pitch >= LowestMidiPitch + PitchRowCount) continue;
                    string noteName = PitchClassNames[pitch % 12] + (pitch / 12 - 1);
                    var nameText = new FormattedText(noteName, CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight, LabelTypeface, 9, PitchLaneTextBrush, pixelsPerDip);
                    dc.DrawText(nameText, new Point(
                        gridLeft + i * colWidth + (colWidth - nameText.Width) / 2,
                        (PitchNameLaneHeight - nameText.Height) / 2));
                }
            }
            dc.DrawLine(RowLinePen, new Point(0, PitchNameLaneHeight), new Point(width, PitchNameLaneHeight));

            // Marker lane: the row's point markers (D36), teal triangles on
            // their positions; the selected marker fills magenta (his ruling
            // 2026-07-28). Span markers riding on a loaded row are NOT drawn
            // (D148, 2026-08-12: span marking left this studio).
            dc.DrawRectangle(MarkerLaneBackgroundBrush, null,
                new Rect(0, PitchNameLaneHeight, width, MarkerLaneHeight));

            // The legend in the lane's gutter part (his order 2026-07-31,
            // D65): a white point triangle, the same shape and height the
            // real markers draw at; the area's tooltip tells how one is
            // placed. It stood at x=25 beside a white span flag at x=9 until
            // D148 removed the flag; the triangle takes the flag's place, so
            // the legend still begins at the gutter's left.
            DrawPointTriangle(dc,
                new Rect(9, PitchNameLaneHeight + (MarkerLaneHeight - PointMarkerHeight) / 2,
                    PointMarkerWidth, PointMarkerHeight),
                LegendBrush);

            // The band a lane squeeze holds open under the marker lane. The
            // marker-name entry stands in it; painting it keeps the roll
            // opaque while the two grow into place together.
            if (gridTop > GridTop)
            {
                dc.DrawRectangle(MarkerLaneBackgroundBrush, null,
                    new Rect(0, GridTop, width, gridTop - GridTop));
            }
            // The SELECTED marker is drawn last, so that where shapes still
            // overlap its magenta is never painted over by a later teal one
            // (his report 2026-07-30: a stack could not be cycled through —
            // the draw order, not the selection, decided what was visible).
            foreach (var marker in _markers)
                if (!ReferenceEquals(marker, _selectedMarker))
                    DrawMarker(dc, marker, gridLeft, colWidth);
            if (_selectedMarker != null && _markers.Contains(_selectedMarker))
                DrawMarker(dc, _selectedMarker, gridLeft, colWidth);
            dc.DrawLine(RowLinePen, new Point(0, gridTop), new Point(width, gridTop));

            // Row backgrounds and key gutter. Row 0 is the TOP row (highest pitch);
            // pitch rises from the bottom of the grid.
            for (int rowIndex = 0; rowIndex < PitchRowCount; rowIndex++)
            {
                int pitch = PitchOfRowIndex(rowIndex);
                int pc = pitch % 12;
                double y = gridTop + rowIndex * rowHeight;

                dc.DrawRectangle(IsBlackKey[pc] ? BlackKeyRowBrush : WhiteKeyRowBrush, null,
                    new Rect(gridLeft, y, gridWidth, rowHeight));

                dc.DrawRectangle(IsBlackKey[pc] ? BlackKeyBrush : WhiteKeyBrush, null,
                    new Rect(0, y, KeyGutterWidth, rowHeight));
            }

            // Horizontal row lines; the C-row boundaries get the stronger octave pen.
            for (int rowIndex = 0; rowIndex <= PitchRowCount; rowIndex++)
            {
                double y = gridTop + rowIndex * rowHeight;
                int pitchBelowLine = LowestMidiPitch + (PitchRowCount - 1 - rowIndex);
                bool octaveBoundary = rowIndex < PitchRowCount && (pitchBelowLine + 1) % 12 == 0;
                dc.DrawLine(octaveBoundary ? OctaveLinePen : RowLinePen,
                    new Point(gridLeft, y), new Point(width, y));
            }

            // Vertical column lines and the order numbers underneath.
            for (int col = 0; col <= OrderColumnCount; col++)
            {
                double x = gridLeft + col * colWidth;
                dc.DrawLine(ColumnLinePen, new Point(x, gridTop), new Point(x, gridTop + gridHeight));

                if (col < OrderColumnCount)
                {
                    var num = new FormattedText((col + 1).ToString(CultureInfo.InvariantCulture),
                        CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                        LabelTypeface, 9, OrderNumberBrush, pixelsPerDip);
                    dc.DrawText(num, new Point(
                        gridLeft + col * colWidth + (colWidth - num.Width) / 2,
                        gridTop + gridHeight + (OrderStripHeight - num.Height) / 2));
                }
            }

            // The series: one plain gray rectangle per order position at its pitch row.
            if (series != null)
            {
                for (int i = 0; i < series.Count && i < OrderColumnCount; i++)
                {
                    int pitch = series[i];
                    if (pitch < LowestMidiPitch || pitch >= LowestMidiPitch + PitchRowCount) continue;

                    int rowIndex = RowIndexOfPitch(pitch);
                    var cell = new Rect(gridLeft + i * colWidth + 2, gridTop + rowIndex * rowHeight + 1,
                        colWidth - 4, Math.Max(2, rowHeight - 2));
                    dc.DrawRectangle(_lockedColumns.Contains(i) ? LockedNoteBrush : NoteFillBrush,
                        _selectedColumns.Contains(i) ? SelectedNotePen : NoteBorderPen, cell);
                }
            }

            // Dim the rows squeezed out of the active range (above and below it).
            int rowsAboveActive = RowIndexOfPitch(Math.Min(HighestActivePitch, LowestMidiPitch + PitchRowCount - 1));
            int rowsBelowActiveStart = RowIndexOfPitch(Math.Max(LowestActivePitch, LowestMidiPitch)) + 1;
            if (rowsAboveActive > 0)
            {
                dc.DrawRectangle(InactiveRangeDimBrush, null,
                    new Rect(0, gridTop, width, rowsAboveActive * rowHeight));
            }
            if (rowsBelowActiveStart < PitchRowCount)
            {
                dc.DrawRectangle(InactiveRangeDimBrush, null,
                    new Rect(0, gridTop + rowsBelowActiveStart * rowHeight,
                        width, (PitchRowCount - rowsBelowActiveStart) * rowHeight));
            }

            // The sounding note, drawn last so the dimming never swallows it:
            // its own rectangle fills teal while it sounds. Nothing else is
            // marked — no column frame, no pitch-lane mark.
            int playhead = PlayheadOrderIndex;
            if (series != null && playhead >= 0
                && playhead < series.Count && playhead < OrderColumnCount)
            {
                int pitch = series[playhead];
                if (pitch >= LowestMidiPitch && pitch < LowestMidiPitch + PitchRowCount)
                {
                    int rowIndex = RowIndexOfPitch(pitch);
                    var cell = new Rect(gridLeft + playhead * colWidth + 2, gridTop + rowIndex * rowHeight + 1,
                        colWidth - 4, Math.Max(2, rowHeight - 2));
                    dc.DrawRectangle(PlayingNoteBrush,
                        _selectedColumns.Contains(playhead) ? SelectedNotePen : NoteBorderPen, cell);
                }
            }

            // The group-select drag box, while one is being dragged out.
            if (_boxSelectRect is Rect box)
                dc.DrawRectangle(BoxSelectFillBrush, BoxSelectPen, box);
        }

        /// <summary>
        /// Draws one marker in the lane. A point draws as a teal downward
        /// triangle at its column. NO name text is drawn in the lane (his
        /// ruling 2026-07-28 — a marker's name is seen by double-clicking it
        /// into the name entry). The SELECTED marker's shape fills magenta
        /// instead of teal, with nothing drawn around it.
        ///
        /// A SPAN marker draws nothing at all: since D148 (2026-08-12) this
        /// studio does no span marking, so a span riding on a loaded row is
        /// invisible here and travels through untouched.
        /// </summary>
        private void DrawMarker(DrawingContext dc, RowMarker marker,
            double gridLeft, double colWidth)
        {
            if (marker.Kind != RowMarkerKind.Point) return;

            bool selected = ReferenceEquals(marker, _selectedMarker);
            var rect = PointMarkerRect(marker, gridLeft, colWidth);
            DrawPointTriangle(dc, rect, selected ? SelectedMarkerBrush : MarkerBrush);
        }

        /// <summary>A point marker's downward triangle, filling the given rectangle.</summary>
        private static void DrawPointTriangle(DrawingContext dc, Rect rect, Brush fill)
        {
            var triangle = new StreamGeometry();
            using (var ctx = triangle.Open())
            {
                ctx.BeginFigure(new Point(rect.X, rect.Y), true, true);
                ctx.LineTo(new Point(rect.Right, rect.Y), true, false);
                ctx.LineTo(new Point(rect.X + rect.Width / 2, rect.Bottom), true, false);
            }
            triangle.Freeze();
            dc.DrawGeometry(fill, null, triangle);
        }
    }
}
