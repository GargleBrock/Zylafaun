using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;
using Zylafaun.ViewModels;

namespace Zylafaun.Views.Controls
{
    public class ChannelViewInfo : INotifyPropertyChanged
    {
        private bool _isSelected;
        private bool _isDimmedBySolo;

        public int ChannelIndex { get; set; }
        public string ChannelName { get; set; } = string.Empty;
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }

        /// <summary>
        /// True while a solo is running and this channel is NOT in it
        /// (D183). It gives the circle button its third appearance: a BLACK interior
        /// inside the 1px border in the channel's own color, telling a channel that
        /// is silent under a solo apart from one that is merely undrawn in the A
        /// state, whose interior is gray.
        /// </summary>
        public bool IsDimmedBySolo
        {
            get => _isDimmedBySolo;
            set
            {
                if (_isDimmedBySolo == value) return;
                _isDimmedBySolo = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsDimmedBySolo)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    /// <summary>
    /// A channel index to that channel's note color, whatever the channel's
    /// visibility. Supplies the 1px ring an unlit circle button wears (his ruling
    /// 2026-08-06), which stands in the channel's own color while the disc is gray.
    /// </summary>
    public class ChannelIndexToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int chIdx)
            {
                var brush = new SolidColorBrush(NoteChannelColors.FillColor(chIdx));
                brush.Freeze();
                return brush;
            }
            return Brushes.Transparent;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    /// <summary>
    /// The circle button's interior, in its three states (D183): the channel's own
    /// color when the button is lit, BLACK when a solo is running and this channel
    /// is outside it, and gray otherwise (an unpicked channel in the A state).
    /// Values in order: ChannelIndex, IsSelected, IsDimmedBySolo.
    /// </summary>
    public class SelectedToChannelColorConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length >= 2 && values[0] is int chIdx && values[1] is bool isSelected && isSelected)
            {
                var brush = new SolidColorBrush(NoteChannelColors.FillColor(chIdx));
                brush.Freeze();
                return brush;
            }
            if (values.Length >= 3 && values[2] is bool dimmedBySolo && dimmedBySolo)
                return Brushes.Black;
            var gray = new SolidColorBrush(Color.FromRgb(100, 100, 100));
            gray.Freeze();
            return gray;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    /// <summary>
    /// Velocity / aftertouch lane — a VIEW OF THE NOTES (ruling D104: velocity is
    /// note data; there is no separate envelope). One diamond per note of every
    /// visible voice channel, at the note's <see cref="ZyNote.EffectiveVelocity"/>,
    /// filled with the channel's color; dragging a diamond writes that one note.
    /// A note's aftertouch shape (its <see cref="ZyNote.AftertouchAnchors"/>) draws
    /// inside the note's sounding span: Ctrl+Click inserts an anchor, drag moves it,
    /// right-click sets sub-segment kinds, Delete removes it. The header's S / A
    /// button and per-channel circle buttons choose what sounds and what is drawn.
    /// </summary>
    public partial class VelocityAftertouchLane : UserControl, ITimelineChannel
    {
        private const double DiamondRadius = 4.0;
        private const double CircleRadius = 3.5;
        private const double HitRadius = 7.0;
        private const double BaseContentHeight = 56.0;
        private const double MinContentHeight = 28.0;
        private const double MinDxPx = 2.0; // matches FunctionChannelLane spacing gap

        private enum AnchorKind { None, Velocity, Aftertouch }
        private readonly record struct AnchorRef(AnchorKind Kind, ChannelEvent? Note, int Index)
        {
            public static readonly AnchorRef None = new(AnchorKind.None, null, -1);
            public bool IsNone => Kind == AnchorKind.None || Note == null;
        }

        private bool _isDragging;
        private AnchorRef _dragRef = AnchorRef.None;

        // D378 first amendment (his report 2026-10-18, undo "does not work at all in the
        // velocity lane"): the gesture being recorded for undo — begun at the press that
        // starts a drag, or just before a one-step change, and committed when it ends.
        // The record is the one note's own values, written back into the same object.
        private Services.Editing.NoteValueUndoableEdit? _activeEdit;

        /// <summary>The material the edits belong to: the asset workspace in asset mode, else the composition.</summary>
        private object? EditDocument => (object?)Workspace ?? Composition;

        /// <summary>
        /// Begins recording a gesture on one note, or on a group's, for undo. A gesture still open — a drag
        /// whose release never arrived — is recorded first, so nothing it changed is lost.
        /// </summary>
        private void BeginNoteEdit(string description, ChannelEvent? note)
        {
            _activeEdit?.Commit();
            _activeEdit = Services.Editing.NoteValueUndoableEdit.Begin(description, EditDocument, note, AfterNoteRestore);
        }

        private void BeginNotesEdit(string description, IEnumerable<ChannelEvent> notes)
        {
            _activeEdit?.Commit();
            _activeEdit = Services.Editing.NoteValueUndoableEdit.Begin(description, EditDocument, notes, AfterNoteRestore);
        }

        private void CommitNoteEdit()
        {
            _activeEdit?.Commit();
            _activeEdit = null;
        }

        /// <summary>
        /// After an undo or a redo has written a note's values back. The note is the same
        /// object, so the selection stands; a drag in flight is dropped; the lane redraws.
        /// </summary>
        private void AfterNoteRestore()
        {
            if (_isDragging)
            {
                _isDragging = false;
                _dragRef = AnchorRef.None;
                _dragStart.Clear();
                if (PlotCanvas != null && PlotCanvas.IsMouseCaptured) PlotCanvas.ReleaseMouseCapture();
            }
            Redraw();
            UpdateValueDisplay();
        }

        // Live value display sources, mirroring FunctionChannelLane's pattern.
        // _cursorQuarters = mouse hover position; _externalCursorQuarters = playback playhead
        // forwarded from PianoRollView via SetCursorQuarters(). Negative = inactive.
        private double _cursorQuarters = -1;
        private double _externalCursorQuarters = -1;

        // The readout above the plot is asked for on every frame of playback. These keep
        // what it found, so a frame neither gathers and sorts each channel's notes again
        // nor rebuilds the readout's text when the values have not changed (the trace of
        // 2026-12-08 found those two taking about a quarter of the drawing thread's
        // time). The notes kept are forgotten whenever the lane redraws and whenever a
        // bar or note it watches announces a change; the shown values are forgotten
        // whenever the readout is written by any other path.
        private Dictionary<int, List<ChannelEvent>>? _readoutNotes;
        private List<(int Channel, int Value)>? _readoutShown;

        // Bars and notes we've subscribed to, so the lane redraws when notes are
        // added/removed (bar EventsChanged) or a note's velocity/aftertouch changes
        // from outside this lane (e.g. the Dynamics dialog writing onto the notes).
        private readonly List<ChannelBar> _subscribedBars = new();
        private readonly List<ZyNote> _subscribedNotes = new();

        public VelocityAftertouchLane()
        {
            VelocityChannels = new ObservableCollection<ChannelViewInfo>();
            InitializeComponent();
            // D219: the view model is only reachable once this lane is in the visual
            // tree, so the destination list is published on load and withdrawn on
            // unload — a lane that is gone names no destinations.
            Loaded += (_, __) => { HookInput(); HookViewportWidth(); PublishTransferDestinations(); Redraw(); };
            Unloaded += (_, __) =>
            {
                if (_viewportScroller != null) _viewportScroller.ScrollChanged -= OnViewportScrollChanged;
                _viewportScroller = null;
                EndChannelVolumeAdjust();
                if (_velocityRangeScalePopup != null) _velocityRangeScalePopup.IsOpen = false;
                UnsubscribeNoteCollections();
                var vm = FindPianoRollViewModel();
                if (vm != null) vm.TransferDestinationChannels = Array.Empty<int>();
            };
            SizeChanged += (_, __) => ScheduleRedraw();
            Focusable = true;
        }

        // His report 2026-10-16: the values at the right end of the bar stayed put when
        // the piano roll window was resized. The bar's width is the roll's visible width,
        // and the lane's own size does not change with the window, so the bar follows
        // the scroller's visible width instead.
        private ScrollViewer? _viewportScroller;

        private void HookViewportWidth()
        {
            if (_viewportScroller != null) _viewportScroller.ScrollChanged -= OnViewportScrollChanged;
            _viewportScroller = this.FindParent<ScrollViewer>();
            if (_viewportScroller != null) _viewportScroller.ScrollChanged += OnViewportScrollChanged;
        }

        private void OnViewportScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (e.ViewportWidthChange == 0) return;
            if (HeaderBorder != null) HeaderBorder.Width = GetViewportWidth();
            ScheduleRedraw();
        }

        public string ChannelTypeName => "VelocityAftertouch";

        public static readonly DependencyProperty CompositionProperty = DependencyProperty.Register(
            nameof(Composition), typeof(Composition), typeof(VelocityAftertouchLane),
            new PropertyMetadata(null, OnNoteSourceChanged));
        public Composition? Composition
        {
            get => (Composition?)GetValue(CompositionProperty);
            set => SetValue(CompositionProperty, value);
        }

        public static readonly DependencyProperty WorkspaceProperty = DependencyProperty.Register(
            nameof(Workspace), typeof(InputWorkspace), typeof(VelocityAftertouchLane),
            new PropertyMetadata(null, OnNoteSourceChanged));
        public InputWorkspace? Workspace
        {
            get => (InputWorkspace?)GetValue(WorkspaceProperty);
            set => SetValue(WorkspaceProperty, value);
        }

        private static void OnNoteSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not VelocityAftertouchLane lane) return;
            lane.SubscribeNoteCollections();
            lane.RebuildChannelList();
            lane.Redraw();
        }

        public static readonly DependencyProperty ViewportCenterX01Property = DependencyProperty.Register(
            nameof(ViewportCenterX01), typeof(double), typeof(VelocityAftertouchLane),
            new PropertyMetadata(0.5, OnViewportChanged));
        public double ViewportCenterX01
        {
            get => (double)GetValue(ViewportCenterX01Property);
            set => SetValue(ViewportCenterX01Property, value);
        }

        public static readonly DependencyProperty PixelsPerUnitProperty = DependencyProperty.Register(
            nameof(PixelsPerUnit), typeof(double), typeof(VelocityAftertouchLane),
            new PropertyMetadata(100.0, OnViewportChanged));
        public double PixelsPerUnit
        {
            get => (double)GetValue(PixelsPerUnitProperty);
            set => SetValue(PixelsPerUnitProperty, value);
        }

        /// <summary>
        /// The map (his order 2026-10-14, as on the note lane): past the zoom at which
        /// the shortest note is four pixels wide, this lane draws per channel ONE shape
        /// holding, for every measure in which the channel sounds, a line across the
        /// measure at the channel's average velocity in it — no diamonds, aftertouch
        /// lines, anchors or terminators, and nothing that takes a click. The view sets
        /// this from its zoom.
        /// </summary>
        public static readonly DependencyProperty OverviewModeProperty = DependencyProperty.Register(
            nameof(OverviewMode), typeof(bool), typeof(VelocityAftertouchLane),
            new PropertyMetadata(false, OnViewportChanged));
        public bool OverviewMode
        {
            get => (bool)GetValue(OverviewModeProperty);
            set => SetValue(OverviewModeProperty, value);
        }

        public static readonly DependencyProperty MeasurePositions01Property = DependencyProperty.Register(
            nameof(MeasurePositions01), typeof(IReadOnlyList<double>), typeof(VelocityAftertouchLane),
            new PropertyMetadata(null, OnViewportChanged));
        public IReadOnlyList<double>? MeasurePositions01
        {
            get => (IReadOnlyList<double>?)GetValue(MeasurePositions01Property);
            set => SetValue(MeasurePositions01Property, value);
        }

        public static readonly DependencyProperty ShowMeasureLinesProperty = DependencyProperty.Register(
            nameof(ShowMeasureLines), typeof(bool), typeof(VelocityAftertouchLane),
            new PropertyMetadata(true, OnViewportChanged));
        public bool ShowMeasureLines
        {
            get => (bool)GetValue(ShowMeasureLinesProperty);
            set => SetValue(ShowMeasureLinesProperty, value);
        }

        public static readonly DependencyProperty HeaderTextProperty = DependencyProperty.Register(
            nameof(HeaderText), typeof(string), typeof(VelocityAftertouchLane),
            new PropertyMetadata("Velocity / Aftertouch"));
        public string HeaderText
        {
            get => (string)GetValue(HeaderTextProperty);
            set => SetValue(HeaderTextProperty, value);
        }

        public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
            nameof(IsOpen), typeof(bool), typeof(VelocityAftertouchLane),
            new PropertyMetadata(true, OnIsOpenChanged));
        public bool IsOpen
        {
            get => (bool)GetValue(IsOpenProperty);
            set => SetValue(IsOpenProperty, value);
        }

        /// <summary>The whole header bar toggles open/closed, not only the chevron
        /// button (clicks on the button itself never bubble here).</summary>
        private void HeaderBar_Click(object sender, MouseButtonEventArgs e)
            => IsOpen = !IsOpen;

        private static void OnIsOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not VelocityAftertouchLane lane) return;
            var rd = lane.FindName("ContentRowDef") as RowDefinition;
            if ((bool)e.NewValue)
            {
                // Restore the plot first (Redraw sets the row's final pixel height),
                // then roll the row up from 0 to that height.
                lane.Redraw();
                double target = rd != null && rd.Height.IsAbsolute && rd.Height.Value > 0.5
                    ? rd.Height.Value
                    : Math.Max(MinContentHeight, BaseContentHeight * Math.Max(0.1, lane.VerticalScale));
                if (rd != null) LaneRoll.Open(rd, target);
            }
            else if (rd != null)
            {
                LaneRoll.Close(rd, () =>
                {
                    rd.Height = new GridLength(0);
                    lane.Redraw();
                });
            }
            else
            {
                lane.Redraw();
            }
        }

        public static readonly DependencyProperty HorizontalHeaderOffsetProperty = DependencyProperty.Register(
            nameof(HorizontalHeaderOffset), typeof(double), typeof(VelocityAftertouchLane),
            new PropertyMetadata(0.0));
        public double HorizontalHeaderOffset
        {
            get => (double)GetValue(HorizontalHeaderOffsetProperty);
            set => SetValue(HorizontalHeaderOffsetProperty, value);
        }

        // Band-virtualized (ISS-009 round 5): the lane only MATERIALIZES elements
        // for viewport ± one viewport of overdraw. An offset change redraws ONLY
        // when the viewport leaves the drawn band; the header counter-scrolls via
        // the HorizontalHeaderOffset transform.
        public static readonly DependencyProperty HorizontalContentOffsetProperty = DependencyProperty.Register(
            nameof(HorizontalContentOffset), typeof(double), typeof(VelocityAftertouchLane),
            new PropertyMetadata(0.0, OnContentOffsetChanged));

        private double _drawnBandStartPx = double.NaN;
        private double _drawnBandEndPx = double.NaN;

        private static void OnContentOffsetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not VelocityAftertouchLane lane) return;
            double viewport = lane.GetViewportWidth();
            if (viewport <= 0) return; // nothing is visible; the lane is drawn when the window is made wider
            double newStart = (double)e.NewValue;
            if (!double.IsNaN(lane._drawnBandStartPx)
                && newStart >= lane._drawnBandStartPx
                && newStart + viewport <= lane._drawnBandEndPx)
                return;
            lane.Redraw();
        }
        public double HorizontalContentOffset
        {
            get => (double)GetValue(HorizontalContentOffsetProperty);
            set => SetValue(HorizontalContentOffsetProperty, value);
        }

        public static readonly DependencyProperty IsPlotHoveredProperty = DependencyProperty.Register(
            nameof(IsPlotHovered), typeof(bool), typeof(VelocityAftertouchLane),
            new PropertyMetadata(false));
        public bool IsPlotHovered
        {
            get => (bool)GetValue(IsPlotHoveredProperty);
            set => SetValue(IsPlotHoveredProperty, value);
        }

        public double VerticalScale { get; set; } = 1.0;

        // ─────────────────────────── channel visibility ───────────────────────────

        // The bar's S / A button (D183 first amendment, his order 2026-12-27). False is the
        // S (solo) state: every voice channel is drawn, or while a solo runs the soloed ones
        // (D183 second amendment), and a click on a circle solos. True
        // is the A (aftertouch) state: the channels whose circles are lit are drawn, with
        // their aftertouch, and it can be shaped. The button's IsChecked binds here TWO-WAY
        // and this callback is the ONLY reaction to a change — deliberately no
        // Checked/Unchecked handlers (the first build's handlers fought the binding into a
        // StackOverflowException on load).
        public static readonly DependencyProperty AftertouchModeProperty = DependencyProperty.Register(
            nameof(AftertouchMode), typeof(bool), typeof(VelocityAftertouchLane),
            new PropertyMetadata(false, OnAftertouchModeChanged));
        public bool AftertouchMode
        {
            get => (bool)GetValue(AftertouchModeProperty);
            set => SetValue(AftertouchModeProperty, value);
        }
        private static void OnAftertouchModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not VelocityAftertouchLane lane) return;
            // The soloed voices stay soloed through the change, in both directions (D183
            // first amendment). Until then either direction ended the solo.
            if ((bool)e.NewValue)
            {
                // Entering A: the soloed voices are the ones drawn. With no solo running
                // nothing is picked yet: every circle gray, no diamonds until one is clicked.
                lane.VisibleChannelIndices.Clear();
                foreach (var ch in lane.VelocityChannels) ch.IsSelected = false;
            }
            else
            {
                lane.SelectAllChannels();
            }
            lane.ApplySoloState();
            // D219: the change of state changes what the circles name, so the note
            // area's destination list changes with it.
            lane.PublishTransferDestinations();
            lane.Redraw();
        }

        public static readonly DependencyProperty VelocityChannelsProperty = DependencyProperty.Register(
            nameof(VelocityChannels), typeof(ObservableCollection<ChannelViewInfo>), typeof(VelocityAftertouchLane),
            new PropertyMetadata(null));
        public ObservableCollection<ChannelViewInfo> VelocityChannels
        {
            get => (ObservableCollection<ChannelViewInfo>)GetValue(VelocityChannelsProperty);
            set => SetValue(VelocityChannelsProperty, value);
        }

        // Which channels' notes the lane draws. Mutated in place (same instance for
        // the life of the lane); Redraw is called at each mutation site.
        public HashSet<int> VisibleChannelIndices { get; } = new();

        /// <summary>
        /// The channels drawn in the plot, and so the ones that can be grabbed (his
        /// orders 2026-10-16). In S every channel's diamonds are drawn, or while a solo runs
        /// the soloed channels' (D183 second amendment); while diamonds are being dragged
        /// only the channels of the dragged notes are drawn, so their plot stands alone. In
        /// A the picked channels are drawn.
        /// </summary>
        private HashSet<int> PlottedChannelIndices()
        {
            if (IsolatingDraggedChannel)
                return _dragStart.Select(d => d.Point.Note!.Channel).ToHashSet();
            return VisibleChannelIndices;
        }

        /// <summary>Diamonds are being dragged in S, so only their channels are drawn.</summary>
        private bool IsolatingDraggedChannel => !AftertouchMode && _isDragging && !_dragRef.IsNone;

        /// <summary>
        /// Whether the aftertouch shapes are drawn (his order 2026-10-16): in A, where
        /// aftertouch is edited, and in S only for the channel isolated by a drag, where
        /// it is shown and cannot be adjusted.
        /// </summary>
        private bool ShowsAftertouch => AftertouchMode || IsolatingDraggedChannel;

        // The soloed channels (D183). EMPTY means no solo is running. The set stands
        // through a change between S and A (D183 first amendment). While a solo runs the
        // soloed channels are the ones drawn, in S (D183 second amendment, his order
        // 2026-12-31) as in A. Mutated in place; Redraw is called at each mutation site.
        public HashSet<int> SoloChannelIndices { get; } = new();

        /// <summary>
        /// Brings the circle buttons and the composition into step with the solo set
        /// (D183). While a solo runs, in S and in A alike, the soloed channels' circles
        /// are lit and the rest take the black interior, and the soloed channels are the
        /// ones drawn (D183 second amendment). With no solo running every circle is lit
        /// and every channel drawn in S, and in A a lit circle means only "this channel is drawn", which
        /// this leaves alone. Either way the soloed set is written onto the composition's
        /// channel metadata, which is what playback reads.
        /// </summary>
        private void ApplySoloState()
        {
            bool soloRunning = SoloChannelIndices.Count > 0;
            if (soloRunning)
            {
                VisibleChannelIndices.Clear();
                VisibleChannelIndices.UnionWith(SoloChannelIndices);
            }
            else if (!AftertouchMode)
            {
                VisibleChannelIndices.Clear();
                VisibleChannelIndices.UnionWith(VelocityChannels.Select(c => c.ChannelIndex));
            }
            foreach (var ch in VelocityChannels)
            {
                bool inSolo = SoloChannelIndices.Contains(ch.ChannelIndex);
                ch.IsSelected = soloRunning ? inSolo
                    : !AftertouchMode || VisibleChannelIndices.Contains(ch.ChannelIndex);
                ch.IsDimmedBySolo = soloRunning && !inSolo;
            }

            // What sounds. Solo is held on the composition's channel metadata rather
            // than in this control alone, so playback — which never sees this lane —
            // can read it (D78).
            Composition?.SetSoloedChannels(SoloChannelIndices);
        }

        /// <summary>
        /// Publishes the picked channels to the view model as the note area's transfer
        /// destinations (ruling D219). Only the A state with no solo running names
        /// destinations: the channels picked there are the channels a drag on the note
        /// area writes to. Wherever a click on a circle solos (S, and A while a solo
        /// runs) none are named, so a drag is the ordinary in-place move or copy:
        /// otherwise, with two voices soloed, a note dragged in one of them would be
        /// written to both (D183 first amendment).
        /// </summary>
        private void PublishTransferDestinations()
        {
            var vm = FindPianoRollViewModel();
            if (vm == null) return;
            vm.TransferDestinationChannels = AftertouchMode && SoloChannelIndices.Count == 0
                ? VisibleChannelIndices.OrderBy(c => c).ToList()
                : (IReadOnlyList<int>)Array.Empty<int>();
        }

        /// <summary>
        /// The <see cref="PianoRollViewModel"/> governing this lane, found by walking up
        /// the visual tree — the same lookup the note lane makes. Null when the lane is
        /// hosted outside a piano roll.
        /// </summary>
        private PianoRollViewModel? FindPianoRollViewModel()
        {
            try
            {
                DependencyObject? current = this;
                while (current != null)
                {
                    if (current is FrameworkElement fe && fe.DataContext is PianoRollViewModel vm)
                        return vm;
                    current = VisualTreeHelper.GetParent(current);
                }
            }
            catch { }
            return null;
        }

        /// <summary>
        /// Takes the solo from the composition again (his report 2026-12-07): the voices
        /// soloed there and listed here form the solo, and the circles show it. Called when
        /// the piano roll ends the solo of a piece it has just opened.
        /// </summary>
        public void TakeSoloFromComposition()
        {
            bool wasSoloed = SoloChannelIndices.Count > 0;
            SoloChannelIndices.Clear();
            if (Composition != null)
            {
                var listed = VelocityChannels.Select(c => c.ChannelIndex).ToHashSet();
                foreach (int ch in Composition.SoloedChannelIndices())
                    if (listed.Contains(ch)) SoloChannelIndices.Add(ch);
            }
            // In A the soloed voices were the ones drawn; with the solo gone none is picked.
            if (AftertouchMode && wasSoloed) VisibleChannelIndices.Clear();
            ApplySoloState();
            PublishTransferDestinations();
            Redraw();
        }

        private void SelectAllChannels()
        {
            VisibleChannelIndices.Clear();
            foreach (var ch in VelocityChannels)
            {
                VisibleChannelIndices.Add(ch.ChannelIndex);
                ch.IsSelected = true;
            }
        }

        private void RebuildChannelList()
        {
            // The open sliders' baselines and button anchors name the OLD channel
            // list; a rebuild while they stand would leave them writing stale notes.
            EndChannelVolumeAdjust();

            VelocityChannels.Clear();
            VisibleChannelIndices.Clear();
            SoloChannelIndices.Clear();

            var listed = new List<int>();
            foreach (var chIdx in VoiceChannelIndices())
            {
                listed.Add(chIdx);
                VelocityChannels.Add(new ChannelViewInfo
                {
                    ChannelIndex = chIdx,
                    ChannelName = $"Voice {chIdx + 1}",
                    IsSelected = !AftertouchMode
                });
                if (!AftertouchMode)
                    VisibleChannelIndices.Add(chIdx);
            }

            // His report 2026-12-07 (the faint drawing of a solo "often disappears, even
            // though it continues to sound in muted mode"): until then a rebuild of this
            // lane — which follows many things: a tab shown again, a channel set edited, a
            // curve added — emptied the solo on the composition, while playback went on
            // with the solo it had read at its start. The solo is the composition's (D183):
            // the rebuilt list now takes it from there, keeping the voices still listed.
            // Opening a different piece ends it (PianoRollView.LoadComposition).
            if (Composition != null)
                foreach (int ch in Composition.SoloedChannelIndices())
                    if (listed.Contains(ch)) SoloChannelIndices.Add(ch);

            // Writes the set back: a soloed voice no longer listed leaves the solo.
            ApplySoloState();
            // D219: the channel indices themselves changed, so any destination list
            // standing from the old list would name channels that may not exist.
            PublishTransferDestinations();
        }

        private void ChannelButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not ChannelViewInfo chInfo) return;

            // Shift+Click on a drawn voice's circle: open the per-voice volume slider, which
            // moves every note of the voice together. It was Alt+Click until D520 first
            // amendment (his order 2026-11-16) gave Alt+Click to the range-scale slider.
            // Works in both S and A — the condition is that the voice is drawn.
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            {
                if (VisibleChannelIndices.Contains(chInfo.ChannelIndex))
                    BeginChannelVolumeAdjust(btn, chInfo);
                return;
            }

            // Alt+Click on a drawn voice's circle: the voice's range-scale slider (D520 second
            // amendment).
            if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0)
            {
                if (VisibleChannelIndices.Contains(chInfo.ChannelIndex))
                    OpenVelocityRangeScaleSlider(chInfo);
                return;
            }

            // A plain click SOLOS (D183) in S, and in A while a solo runs (D183 first
            // amendment). The first click solos that channel alone, a click on a second
            // circle adds it to the sounding set, and a click on a soloed one takes it
            // back out; emptying the set ends the solo. The channel leaves the plot or
            // joins it with the solo, in S (D183 second amendment) as in A.
            if (!AftertouchMode || SoloChannelIndices.Count > 0)
            {
                if (!SoloChannelIndices.Remove(chInfo.ChannelIndex))
                    SoloChannelIndices.Add(chInfo.ChannelIndex);
                if (AftertouchMode && SoloChannelIndices.Count == 0) VisibleChannelIndices.Clear();
                ApplySoloState();
                PublishTransferDestinations();
                Redraw();
                return;
            }

            // A with no solo running: the click picks whose aftertouch is drawn, and
            // every voice goes on sounding.
            if (VisibleChannelIndices.Contains(chInfo.ChannelIndex))
            {
                VisibleChannelIndices.Remove(chInfo.ChannelIndex);
                chInfo.IsSelected = false;
            }
            else
            {
                VisibleChannelIndices.Add(chInfo.ChannelIndex);
                chInfo.IsSelected = true;
            }
            // D219: in the A state, with no solo running, the picked channels ARE the note area's transfer
            // destinations, so every pick and unpick republishes them.
            PublishTransferDestinations();
            Redraw();
        }

        // ──────────────── the voice's range-scale slider (Alt+Click, D520 second amendment) ────────────────

        private Popup? _velocityRangeScalePopup;

        /// <summary>
        /// The record a voice's velocity range scale is kept on: in an asset being edited the
        /// workspace's voice record, for the voice on its default channel (D520 fifth
        /// amendment); in a composition the voice's channel record. Null when there is none.
        /// </summary>
        private ChannelMetadata? VoiceRecordOf(int channelIndex)
        {
            if (Workspace != null)
                return channelIndex == Workspace.DefaultChannel ? Workspace.VoiceRecord : null;
            if (Composition != null && Composition.ChannelMetadata.TryGetValue(channelIndex, out var record))
                return record;
            return null;
        }

        private static void LogVelocityLane(string message)
        {
            try { Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Velocity lane", message); }
            catch { }
        }

        /// <summary>
        /// Opens the range-scale slider of one voice at the pointer: −1 at the bottom (every
        /// note of the voice plays at the average of its set velocities), 0 in the middle (each
        /// plays at its set velocity), +1 at the top (the notes spread about the average until
        /// the first reaches 0 or 127; D520 fourth amendment). The arithmetic and the two numbers a note keeps are
        /// <see cref="Services.Editing.VelocityRangeScale"/>'s. D520 fifth amendment (his words
        /// 2026-11-18, "it should work either way"): in a composition the voice's number is kept
        /// on its channel record; in an asset being edited, on the workspace's voice record,
        /// saved with the asset.
        /// </summary>
        private void OpenVelocityRangeScaleSlider(ChannelViewInfo chInfo)
        {
            if (_velocityRangeScalePopup is { IsOpen: true }) return;
            var channel = VoiceRecordOf(chInfo.ChannelIndex);
            if (channel == null)
            {
                LogVelocityLane(Workspace != null
                    ? $"Alt+click: an asset keeps one voice's velocity range scale, the voice on channel {Workspace.DefaultChannel}; voice {chInfo.ChannelIndex} has none."
                    : "Alt+click: that voice has no channel record to keep its velocity range scale on.");
                return;
            }
            var notes = NotesOfChannel(chInfo.ChannelIndex);
            if (notes.Count == 0)
            {
                LogVelocityLane("Alt+click: that voice has no notes whose velocity range could be scaled.");
                return;
            }

            // Velocities changed since the range scale was last set (by a drag here, the
            // Shift slider, a dialog) are taken as the notes' set velocities before anything moves.
            double standing = Services.Editing.VelocityRangeScale.Of(channel);
            // One undo step for the slider's whole stay on screen (third amendment), taken
            // before the set velocities are brought up to date so an undo restores them too.
            var edit = Services.Editing.VoiceVelocityUndoableEdit.Begin(
                "Change a voice's velocity range scale", EditDocument, notes, channel, AfterNoteRestore);
            Services.Editing.VelocityRangeScale.Reconcile(notes, standing);

            var slider = new ZySlider
            {
                Minimum = -1.0,
                Maximum = 1.0,
                Value = standing,
                Width = 180,
                SmallChange = 0.01,
                LargeChange = 0.1,
                IsMoveToPointEnabled = true,
                // The house slider is horizontal; turned a quarter turn its low end is at the bottom.
                LayoutTransform = new RotateTransform(-90),
                // D520 seventh amendment: the mark where it opened, and the pull onto it.
                ReferenceValue = standing,
                ReferenceSnapDistance = SliderPurposeGlyph.ReferenceSnapDistance,
            };
            var border = new Border
            {
                BorderThickness = new Thickness(2),
                BorderBrush = new SolidColorBrush(FunctionChannelLane.RangeScaleBorderColor(standing)),
                Background = (Brush?)TryFindResource("ZyWndBackground") ?? Brushes.Black,
                Padding = new Thickness(6),
                // D520 sixth amendment: Δ at the top names the range-scale slider.
                Child = SliderPurposeGlyph.Over(slider, SliderPurposeGlyph.RangeScale, Brushes.White,
                    SliderPurposeGlyph.VelocityRangeScaleTitle, "VelocityRangeScale", "velocity-lane-range-scale-slider"),
                SnapsToDevicePixels = true,
            };
            slider.ValueChanged += (_, e) =>
            {
                // Within two hundredths of the middle the slider rests on 0, the set velocities.
                double v = Math.Abs(e.NewValue) < 0.02 ? 0.0 : e.NewValue;
                Services.Editing.VelocityRangeScale.Set(channel, notes, v);
                border.BorderBrush = new SolidColorBrush(FunctionChannelLane.RangeScaleBorderColor(v));
                Redraw();
                UpdateValueDisplay();
            };

            // His report 2026-11-17: "Alt-clicking on a shown voice's circle button, nothing
            // happens." Measured: with the button pressed by program in a running copy the
            // slider opened and stayed, so the fault needs the real Alt+click. The likely
            // cause (not seen directly): a popup that closes itself (StaysOpen false) holds
            // the mouse to do so, and after a button's click with Alt down the Alt key's
            // release puts the main window into its keyboard menu mode, which takes the mouse
            // from the popup and so closes it. The Alt+click slider this button had before
            // D520 stayed open by itself and worked. This popup therefore stays open by itself and is closed by this lane: by a
            // press anywhere outside it in the main window, or when the main window stops
            // being the active one. The Alt release that follows the click is kept from the
            // window, so no menu heading lights up either.
            var popup = new Popup
            {
                Child = border,
                Placement = PlacementMode.MousePoint,
                StaysOpen = true,
                AllowsTransparency = false,
                PlacementTarget = this,
            };
            var window = Window.GetWindow(this);
            bool altReleaseOwed = (Keyboard.Modifiers & ModifierKeys.Alt) != 0;
            MouseButtonEventHandler pressOutside = (_, _) => { if (!border.IsMouseOver) popup.IsOpen = false; };
            EventHandler windowLeft = (_, _) => popup.IsOpen = false;
            KeyEventHandler altReleased = (_, e) =>
            {
                if (altReleaseOwed && e.Key == Key.System && e.SystemKey is Key.LeftAlt or Key.RightAlt)
                {
                    altReleaseOwed = false;
                    e.Handled = true;
                }
            };
            if (window != null)
            {
                window.PreviewMouseDown += pressOutside;
                window.Deactivated += windowLeft;
                window.PreviewKeyUp += altReleased;
            }
            popup.Closed += (_, _) =>
            {
                if (window != null)
                {
                    window.PreviewMouseDown -= pressOutside;
                    window.Deactivated -= windowLeft;
                    window.PreviewKeyUp -= altReleased;
                }
                if (ReferenceEquals(_velocityRangeScalePopup, popup)) _velocityRangeScalePopup = null;
                edit?.Commit();
                LogVelocityLane($"Voice {chInfo.ChannelIndex}: velocity range scale {Services.Editing.VelocityRangeScale.Of(channel):0.00}.");
            };
            _velocityRangeScalePopup = popup;
            popup.IsOpen = true;
        }

        // ──────────────── per-voice velocity sliders (Shift+Click; Alt+Click until D520 first amendment; D284) ────────────────

        /// <summary>
        /// One open slider unit per alt-clicked voice. <see cref="Baseline"/> holds
        /// the velocities of the voice's notes as they stood when the unit opened
        /// (or was last reseeded after a proportional pass), and
        /// <see cref="OpenValue"/> the slider position that stood for them (the
        /// voice's mean effective velocity on the slider's 0..1 range). Every note
        /// stands <see cref="Moved"/> from its baseline value, so sliding back to the
        /// opening position restores the exact starting values.
        /// </summary>
        private sealed class OpenChannelVolume
        {
            public required ChannelViewInfo Info;
            public required Border Container;   // width-animated host (entry/exit)
            public required Border Frame;       // the channel-color border round the slider
            public required ZySlider Slider;
            public Dictionary<ChannelEvent, int> Baseline = new();
            public double OpenValue;
            public int Moved;                   // velocities the voice has moved from its baseline
            public bool Applying;               // suppresses ValueChanged on programmatic sets
            public int ChannelIndex => Info.ChannelIndex;
        }

        // D520 eighth amendment: the turned house slider is as long as the range-scale slider's.
        private const double VolumeSliderLength = 180.0;
        // 22 slider (the house slider's height, turned) + 2×6 room + 2×2 border.
        private const double VolumeUnitWidth = 38.0;
        // 180 slider + 4 (the house slider's bottom margin) + the same 16 vertically,
        // + the band holding the ↕ (D520 sixth amendment).
        private const double VolumeUnitHeight = VolumeSliderLength + 4.0 + 16.0 + SliderPurposeGlyph.BandHeight;
        private const double VolumeUnitSeparator = 2.0; // the black line between adjacent units (D290)
        private const double VolumeRowGapAboveButtons = 4.0;
        private const double VolumeRowMoveSeconds = 0.18;
        private const double VolumeUnitFadeSeconds = 0.10;

        private readonly List<OpenChannelVolume> _openVolumes = new();

        // The row's whole stay on screen is one undo step for every voice it moved (D520
        // eleventh amendment; one step for each slider until then, third amendment).
        private Services.Editing.VoiceVelocityUndoableEdit? _volumeRowEdit;

        // The proportional wheel (D284 as amended by D290): while SEVERAL sliders
        // are open, the wheel scales every open voice's notes by ONE common factor
        // applied to the velocities captured at the first wheel move of the
        // sequence — every wheel move recomputes from that capture, so wheeling
        // away and back restores the exact starting values. D520 tenth amendment:
        // all the open voices stop together as soon as any one note reaches 0 or
        // 127 (the arithmetic is Services.Editing.CommonVelocityProportion's). The
        // capture is discarded (and retaken at the next wheel move) whenever a
        // slider is added, removed, or dragged.
        private bool _proportionalBaselineValid;
        private int _proportionalTravel;
        private (double Lowest, double Highest) _proportionalRange = (1.0, 1.0);
        private readonly Dictionary<ChannelEvent, int> _proportionalBaseline = new();

        // The row's horizontal position over the circle buttons, animated for the
        // re-centering moves. Writing the popup's offset from a change callback is
        // the reliable way to animate a Popup's position.
        public static readonly DependencyProperty VolumeRowOffsetProperty =
            DependencyProperty.Register(
                "VolumeRowOffset", typeof(double), typeof(VelocityAftertouchLane),
                new PropertyMetadata(0.0, (d, e) =>
                    ((VelocityAftertouchLane)d).ChannelVolumePopup.HorizontalOffset = (double)e.NewValue));

        private void BeginChannelVolumeAdjust(Button? anchor, ChannelViewInfo chInfo)
        {
            // Shift+Click on a voice whose slider is already up takes that slider
            // back down (MY construction, flagged: the spec names only adding).
            var standing = _openVolumes.FirstOrDefault(v => v.ChannelIndex == chInfo.ChannelIndex);
            if (standing != null)
            {
                RemoveOpenVolume(standing);
                return;
            }

            var baseline = new Dictionary<ChannelEvent, int>();
            foreach (var ev in NotesOfChannel(chInfo.ChannelIndex))
                baseline[ev] = EffectiveVelocityOf(ev);
            if (baseline.Count == 0) return;

            var unit = BuildVolumeUnit(chInfo);
            unit.Baseline = baseline;
            _volumeRowEdit ??= Services.Editing.VoiceVelocityUndoableEdit.Begin(
                "Move voices' velocities together", EditDocument,
                VoiceChannelIndices().SelectMany(NotesOfChannel).ToList(), null, AfterNoteRestore);
            SeedVolumeUnit(unit);
            // D520 seventh amendment: the mark where the bar stood when the slider opened (the
            // voice's mean then), and the pull onto it; back on it, every note has the velocity
            // it had at the opening. It stays where it is through a reseeding by the wheel.
            unit.Slider.ReferenceValue = unit.Slider.Value;
            unit.Slider.ReferenceSnapDistance = SliderPurposeGlyph.ReferenceSnapDistance;

            // Channel order decides the unit's place in the row.
            int insertAt = _openVolumes.TakeWhile(v => v.ChannelIndex < chInfo.ChannelIndex).Count();
            bool interior = insertAt > 0 && insertAt < _openVolumes.Count;
            _openVolumes.Insert(insertAt, unit);
            VolumeSliderRow.Children.Insert(insertAt, unit.Container);
            UpdateVolumeUnitMargins();
            InvalidateProportionalBaseline();

            if (!ChannelVolumePopup.IsOpen)
            {
                // First slider: open already centered above its button — no motion.
                ChannelVolumePopup.VerticalOffset = -(VolumeUnitHeight + VolumeRowGapAboveButtons);
                BeginAnimation(VolumeRowOffsetProperty, null);
                SetValue(VolumeRowOffsetProperty, TargetRowOffset());
                ChannelVolumePopup.IsOpen = true;
            }
            else if (interior)
            {
                // Between two standing sliders: the neighbors ease apart as the
                // new unit's width grows, then its slider pops into the gap.
                AnimateUnitEntry(unit);
                AnimateRowToCenter();
            }
            else
            {
                // At either end of the row: the unit appears at once beside the
                // standing ones, then the row re-centers over the clicked buttons.
                AnimateRowToCenter();
            }

            WatchForPressElsewhere();
        }

        private OpenChannelVolume BuildVolumeUnit(ChannelViewInfo chInfo)
        {
            // D520 eighth amendment (his words 2026-11-19: "The volume slider should look like
            // the range slider"): the house slider turned a quarter turn, as the range-scale
            // slider is, in place of the white VerticalVolumeSlider. Its travel is still 0..1
            // over the MIDI velocities 0..127. It takes no keyboard focus, as before.
            var slider = new ZySlider
            {
                Minimum = 0.0,
                Maximum = 1.0,
                Width = VolumeSliderLength,
                SmallChange = 1.0 / 127.0,
                LargeChange = 10.0 / 127.0,
                Focusable = false,
                LayoutTransform = new RotateTransform(-90),
            };
            // D520 sixth amendment: the help card stands on the whole unit (the ↕ and the
            // slider), set by SliderPurposeGlyph.Over below.
            // D520 eighth amendment: the range-scale slider's frame, one 2-unit line round the
            // house background with 6 units of room inside it; the line is in the voice's
            // channel color (the white plate and the double line of D290 are gone).
            var frame = new Border
            {
                Background = (Brush?)TryFindResource("ZyWndBackground") ?? Brushes.Black,
                BorderBrush = ChannelBrush(chInfo.ChannelIndex),
                BorderThickness = new Thickness(2),
                Padding = new Thickness(6),
                SnapsToDevicePixels = true,
                // D520 sixth amendment: ↕ at the top names the level slider.
                Child = SliderPurposeGlyph.Over(slider, SliderPurposeGlyph.Level, Brushes.White,
                    "Voice level (↕)", "VelocityLevel", "velocity-lane-voice-volume"),
            };
            var container = new Border
            {
                Width = VolumeUnitWidth,
                ClipToBounds = true,
                Child = frame,
            };

            var unit = new OpenChannelVolume { Info = chInfo, Container = container, Frame = frame, Slider = slider };
            slider.ValueChanged += (_, e) => OnVolumeUnitValueChanged(unit, e.NewValue);
            return unit;
        }

        private static Brush ChannelBrush(int channelIndex)
        {
            var brush = new SolidColorBrush(NoteChannelColors.FillColor(channelIndex));
            brush.Freeze();
            return brush;
        }

        // Adjacent units are separated by a 2-pixel black line (D290): the row's
        // black background shows through a left margin on every unit but the first.
        private void UpdateVolumeUnitMargins()
        {
            for (int i = 0; i < _openVolumes.Count; i++)
                _openVolumes[i].Container.Margin =
                    new Thickness(i == 0 ? 0 : VolumeUnitSeparator, 0, 0, 0);
        }

        private void SeedVolumeUnit(OpenChannelVolume unit)
        {
            unit.OpenValue = Math.Clamp(unit.Baseline.Values.Average() / 127.0, 0.0, 1.0);
            unit.Moved = 0;
            PlaceVolumeSlider(unit);
        }

        /// <summary>Puts a unit's pointer where its voice now stands, without moving a note.</summary>
        private static void PlaceVolumeSlider(OpenChannelVolume unit)
        {
            unit.Applying = true;
            unit.Slider.Value = Math.Clamp(unit.OpenValue + unit.Moved / 127.0, 0.0, 1.0);
            unit.Applying = false;
        }

        // Re-anchor a unit on the notes' CURRENT velocities (after a proportional
        // pass moved them under it), so its own drags start from the new state.
        private void ReseedVolumeUnit(OpenChannelVolume unit)
        {
            var fresh = new Dictionary<ChannelEvent, int>();
            foreach (var ev in unit.Baseline.Keys)
                fresh[ev] = EffectiveVelocityOf(ev);
            unit.Baseline = fresh;
            SeedVolumeUnit(unit);
        }

        private void OnVolumeUnitValueChanged(OpenChannelVolume unit, double newValue)
        {
            if (unit.Applying || !_openVolumes.Contains(unit)) return;
            int wanted = (int)Math.Round((newValue - unit.OpenValue) * 127.0) - unit.Moved;
            // D520 fourth amendment (his words 2026-11-17: "the shift-click slider is supposed
            // to displace everything equally ... It cannot change its shape"): every note moves
            // by the same amount, and the movement stops when the loudest note reaches 127 or
            // the softest reaches 0; the pointer is held there. D520 eleventh amendment (his
            // order 2026-12-31): with several sliders open that holds for all their voices
            // together. A drag of one moves every open voice, and its slider, by the same
            // amount, until the first note of any of them reaches 0 or 127.
            int up = _openVolumes.Min(v => 127 - v.Baseline.Values.Max() - v.Moved);
            int down = _openVolumes.Max(v => -v.Baseline.Values.Min() - v.Moved);
            int change = Math.Clamp(wanted, Math.Min(0, down), Math.Max(0, up));
            foreach (var open in _openVolumes)
            {
                open.Moved += change;
                if (open != unit || change != wanted) PlaceVolumeSlider(open);
            }
            if (change == 0) return;
            foreach (var open in _openVolumes)
                foreach (var kv in open.Baseline)
                    SetEffectiveVelocity(kv.Key, kv.Value + open.Moved);
            // A drag moves velocities out from under the proportional
            // capture — the next proportional wheel move starts a fresh sequence.
            InvalidateProportionalBaseline();
            Redraw();
        }

        // ── row geometry and motion ──

        // The row's target left edge: the open units, VolumeUnitWidth each plus the
        // black separator between neighbors, centered on the midpoint of the
        // alt-clicked circles' span. Offsets are relative to ChannelButtonsPanel
        // (the popup's placement target).
        private double TargetRowOffset()
        {
            double left = double.MaxValue, right = double.MinValue;
            foreach (var v in _openVolumes)
            {
                double c = ButtonCenterX(v.Info);
                left = Math.Min(left, c);
                right = Math.Max(right, c);
            }
            if (left > right) return 0;
            double rowWidth = _openVolumes.Count * VolumeUnitWidth
                + Math.Max(0, _openVolumes.Count - 1) * VolumeUnitSeparator;
            return (left + right) / 2.0 - rowWidth / 2.0;
        }

        private double ButtonCenterX(ChannelViewInfo info)
        {
            if (ChannelButtonsPanel.ItemContainerGenerator.ContainerFromItem(info) is FrameworkElement fe
                && fe.IsLoaded)
            {
                return fe.TranslatePoint(new Point(fe.ActualWidth / 2.0, 0), ChannelButtonsPanel).X;
            }
            return 0;
        }

        private void AnimateRowToCenter()
        {
            var move = new System.Windows.Media.Animation.DoubleAnimation(
                TargetRowOffset(), System.TimeSpan.FromSeconds(VolumeRowMoveSeconds))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase
                { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut }
            };
            BeginAnimation(VolumeRowOffsetProperty, move);
        }

        // Interior entry: width grows from 0 (easing the neighbors apart), and only
        // then the slider fades into the opened gap — his "move apart far enough
        // for the new velocity control to pop into place, which it then does".
        private void AnimateUnitEntry(OpenChannelVolume unit)
        {
            unit.Container.Width = 0;
            unit.Frame.Opacity = 0;
            var grow = new System.Windows.Media.Animation.DoubleAnimation(
                0, VolumeUnitWidth, System.TimeSpan.FromSeconds(VolumeRowMoveSeconds))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase
                { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut }
            };
            grow.Completed += (_, __) =>
            {
                var fadeIn = new System.Windows.Media.Animation.DoubleAnimation(
                    1.0, System.TimeSpan.FromSeconds(VolumeUnitFadeSeconds));
                unit.Frame.BeginAnimation(OpacityProperty, fadeIn);
            };
            unit.Container.BeginAnimation(WidthProperty, grow);
        }

        private void RemoveOpenVolume(OpenChannelVolume unit)
        {
            _openVolumes.Remove(unit);
            if (_openVolumes.Count == 0)
            {
                EndChannelVolumeAdjust();
                return;
            }
            UpdateVolumeUnitMargins();
            InvalidateProportionalBaseline();

            // Reverse of entry: the slider fades, its width closes, the row re-centers.
            var fadeOut = new System.Windows.Media.Animation.DoubleAnimation(
                0.0, System.TimeSpan.FromSeconds(VolumeUnitFadeSeconds));
            fadeOut.Completed += (_, __) =>
            {
                var shrink = new System.Windows.Media.Animation.DoubleAnimation(
                    0.0, System.TimeSpan.FromSeconds(VolumeRowMoveSeconds))
                {
                    EasingFunction = new System.Windows.Media.Animation.CubicEase
                    { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut }
                };
                shrink.Completed += (_, ___) => VolumeSliderRow.Children.Remove(unit.Container);
                unit.Container.BeginAnimation(WidthProperty, shrink);
                AnimateRowToCenter();
            };
            unit.Frame.BeginAnimation(OpacityProperty, fadeOut);
        }

        // ── the Shift watch ──

        // D520 ninth amendment (his words 2026-11-19: "it should also behave like the range
        // slider in that it should be present once invoked. It should be present until the
        // user clicks somewhere else"): the row no longer closes when Shift is released. It
        // closes at a press anywhere outside it in the main window, or when the main window
        // stops being the active one, as the velocity range-scale slider does. One press is
        // let through: a Shift+press on this lane, which adds a voice's slider to the row or
        // takes one down.
        private Window? _volumeRowWindow;

        private void WatchForPressElsewhere()
        {
            if (_volumeRowWindow != null) return;
            _volumeRowWindow = Window.GetWindow(this);
            if (_volumeRowWindow == null) return;
            _volumeRowWindow.PreviewMouseDown += OnPressWhileVolumeRowOpen;
            _volumeRowWindow.Deactivated += OnWindowLeftWhileVolumeRowOpen;
        }

        private void OnPressWhileVolumeRowOpen(object sender, MouseButtonEventArgs e)
        {
            if (VolumeSliderRow.IsMouseOver) return;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0 && IsMouseOver) return;
            EndChannelVolumeAdjust();
        }

        private void OnWindowLeftWhileVolumeRowOpen(object? sender, EventArgs e) => EndChannelVolumeAdjust();

        private void EndChannelVolumeAdjust()
        {
            if (_volumeRowWindow != null)
            {
                _volumeRowWindow.PreviewMouseDown -= OnPressWhileVolumeRowOpen;
                _volumeRowWindow.Deactivated -= OnWindowLeftWhileVolumeRowOpen;
                _volumeRowWindow = null;
            }
            InvalidateProportionalBaseline();
            _volumeRowEdit?.Commit();
            _volumeRowEdit = null;
            ChannelVolumePopup.IsOpen = false;
            BeginAnimation(VolumeRowOffsetProperty, null);
            VolumeSliderRow.Children.Clear();
            _openVolumes.Clear();
        }

        // ── the proportional wheel (several sliders open, D290) ──

        private void InvalidateProportionalBaseline()
        {
            _proportionalBaselineValid = false;
            _proportionalBaseline.Clear();
        }

        private void ApplyProportionalWheel(int wheelDelta)
        {
            if (!_proportionalBaselineValid)
            {
                // First wheel move of a sequence: capture every open voice's
                // current velocities as the values the factor multiplies.
                _proportionalBaseline.Clear();
                foreach (var unit in _openVolumes)
                    foreach (var ev in unit.Baseline.Keys)
                        _proportionalBaseline[ev] = EffectiveVelocityOf(ev);
                // D520 tenth amendment: the factors between which no note of the open
                // voices passes 0 or 127.
                _proportionalRange = Services.Editing.CommonVelocityProportion.FactorRange(_proportionalBaseline.Values);
                _proportionalTravel = 0;
                _proportionalBaselineValid = true;
            }

            var (travel, factor) = Services.Editing.CommonVelocityProportion.Turn(
                _proportionalTravel, wheelDelta, _proportionalRange);
            _proportionalTravel = travel;
            foreach (var kv in _proportionalBaseline)
                SetEffectiveVelocity(kv.Key, Services.Editing.CommonVelocityProportion.Scaled(kv.Value, factor));
            // Re-anchor each slider on the moved values so an individual drag
            // starts from the state the wheel left, not from before it. The
            // reseeds do not touch the sequence's own capture above.
            foreach (var unit in _openVolumes)
                ReseedVolumeUnit(unit);
            Redraw();
        }

        // ── wheel routing ──

        private void ChannelVolumePopup_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // Several sliders open: the wheel moves them ALL proportionally (D290).
            if (_openVolumes.Count > 1)
            {
                ApplyProportionalWheel(e.Delta);
                e.Handled = true;
                return;
            }
            var unit = _openVolumes.FirstOrDefault(v => v.Frame.IsMouseOver);
            if (unit != null)
            {
                NudgeVolumeUnit(unit, e.Delta);
                e.Handled = true;
            }
        }

        // One MIDI velocity step (1/127 of the slider's 0..1 travel) per wheel notch.
        private static void NudgeVolumeUnit(OpenChannelVolume unit, int wheelDelta)
        {
            double notches = wheelDelta / 120.0;
            int steps = Math.Sign(notches) * Math.Max(1, Math.Abs((int)notches));
            unit.Slider.Value = Math.Clamp(unit.Slider.Value + steps / 127.0, 0.0, 1.0);
        }

        // ─────────────────────────── note access (D104) ───────────────────────────

        private List<int> VoiceChannelIndices()
        {
            if (Workspace != null)
            {
                // Workspace bars are keyed by channel 0; list the channels actually
                // present among its note events (normally just 0).
                return Workspace.Measures
                    .Select(m => m.GetChannelBar(0))
                    .Where(b => b != null)
                    .SelectMany(b => b!.Events)
                    .Where(ev => ev is ZyNote or ZyAMNote)
                    .Select(ev => ev.Channel)
                    .Distinct()
                    .OrderBy(c => c)
                    .ToList();
            }

            if (Composition != null)
            {
                return Composition.ChannelMetadata.Values
                    .Where(m => m.ChannelKind == ChannelKind.MetricPitchSurface
                             || m.ChannelKind == ChannelKind.MetricIndefPitchSurface)
                    .Select(m => m.ChannelIndex)
                    .OrderBy(c => c)
                    .ToList();
            }

            return new List<int>();
        }

        /// <summary>
        /// The note events (ZyNote / ZyAMNote) of one channel, sorted by onset.
        /// </summary>
        private List<ChannelEvent> NotesOfChannel(int channel)
        {
            IEnumerable<ChannelEvent> events;
            if (Workspace != null)
            {
                events = Workspace.Measures
                    .Select(m => m.GetChannelBar(0))
                    .Where(b => b != null)
                    .SelectMany(b => b!.Events)
                    .Where(ev => (ev is ZyNote or ZyAMNote) && ev.Channel == channel);
            }
            else if (Composition != null)
            {
                events = Composition.Measures
                    .Select(m => m.GetChannelBar(channel))
                    .Where(b => b != null)
                    .SelectMany(b => b!.Events)
                    .Where(ev => ev is ZyNote or ZyAMNote);
            }
            else
            {
                return new List<ChannelEvent>();
            }

            var list = events.Where(ev => (ev.MetricChronons ?? 0) > 0).ToList();
            list.Sort((a, b) => a.AbsoluteStartTime.CompareTo(b.AbsoluteStartTime));
            return list;
        }

        private static int EffectiveVelocityOf(ChannelEvent e) => e switch
        {
            ZyNote n => n.EffectiveVelocity,
            ZyAMNote a => Math.Clamp(a.Velocity, 0, 127),
            _ => 0
        };

        // Write the note so its SOUNDING velocity lands on the target: a ZyNote
        // keeps SemiologicalOffset as its own additive term; a ZyAMNote has the
        // offset baked into Velocity already, so it takes the value directly.
        // The D141 altered-by-user mark is NOT set here: a drag stamps at
        // EndDrag only when it ends away from where it began (his fourth
        // amendment — "drag a note and put it back, doesn't count").
        private static void SetEffectiveVelocity(ChannelEvent e, int target)
        {
            target = Math.Clamp(target, 0, 127);
            if (e is ZyNote n) n.Velocity = target - (n.SemiologicalOffset ?? 0);
            else if (e is ZyAMNote a) a.Velocity = target;
        }

        // ─────────────────────────── change subscriptions ───────────────────────────

        private void SubscribeNoteCollections()
        {
            UnsubscribeNoteCollections();

            IEnumerable<Measure>? measures = Workspace != null ? Workspace.Measures : Composition?.Measures;
            if (measures == null) return;

            var channels = Workspace != null ? new List<int> { 0 } : VoiceChannelIndices();
            foreach (var measure in measures)
            {
                foreach (var ch in channels)
                {
                    var bar = measure.GetChannelBar(ch);
                    if (bar == null) continue;
                    bar.EventsChanged += OnBarEventsChanged;
                    _subscribedBars.Add(bar);
                    foreach (var note in bar.Events.OfType<ZyNote>())
                    {
                        note.PropertyChanged += OnNotePropertyChanged;
                        _subscribedNotes.Add(note);
                    }
                }
            }
        }

        private void UnsubscribeNoteCollections()
        {
            foreach (var bar in _subscribedBars)
                bar.EventsChanged -= OnBarEventsChanged;
            _subscribedBars.Clear();
            foreach (var note in _subscribedNotes)
                note.PropertyChanged -= OnNotePropertyChanged;
            _subscribedNotes.Clear();
        }

        /// <summary>True while a re-subscribe and redraw is already queued.</summary>
        private bool _resyncQueued;

        /// <summary>
        /// A bar's events changed: this lane has to find the notes again (its
        /// per-note subscriptions point at objects that may be gone) and redraw.
        /// Both are passes over EVERY measure and channel, so a burst of
        /// announcements is collapsed onto ONE queued pass rather than run for
        /// each — an operation touching many bars at once (an undo restoring a
        /// channel, a bulk import) otherwise pays the whole cost per bar, which
        /// is what made undo take about a third of a second (his report,
        /// 2026-08-11). Queued at Background priority, so the redraw lands on
        /// the same frame as far as the eye is concerned.
        /// </summary>
        private void OnBarEventsChanged(object? sender, EventArgs e)
        {
            _readoutNotes = null;
            if (_resyncQueued) return;
            _resyncQueued = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _resyncQueued = false;
                SubscribeNoteCollections();
                Redraw();
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        private void OnNotePropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            _readoutNotes = null;   // a start or a length may have moved
            if (e.PropertyName is nameof(ZyNote.Velocity)
                or nameof(ZyNote.SemiologicalOffset)
                or nameof(ZyNote.AftertouchAnchors)
                or nameof(ZyNote.AftertouchSegmentKinds))
            {
                // Edits from this lane already redraw synchronously; this catches
                // writes from elsewhere (the Dynamics dialog, the Event Properties
                // dialog). BeginInvoke coalesces bursts onto one queued redraw.
                if (!_isDragging && _openVolumes.Count == 0)
                    Dispatcher.BeginInvoke(new Action(Redraw));
            }
        }

        private static void OnViewportChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is VelocityAftertouchLane lane) lane.ScheduleRedraw();
        }

        // A zoom sets several of these properties in a row; one draw follows them all
        // (his report 2026-10-13 of the W + wheel zoom lagging on a large piece), as the
        // note lane has done since 2026-10-11.
        private bool _redrawQueued;

        private void ScheduleRedraw()
        {
            if (_redrawQueued) return;
            _redrawQueued = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_redrawQueued) return;
                Redraw();
            }), System.Windows.Threading.DispatcherPriority.Render);
        }

        public void RenderContent() => Redraw();

        // ─────────────────────────── drawing ───────────────────────────

        private void Redraw()
        {
            _redrawQueued = false;
            _readoutNotes = null;
            _readoutShown = null;
            if (!IsLoaded) return;
            PlotCanvas.Children.Clear();
            if (_selectionBox != null) PlotCanvas.Children.Add(_selectionBox); // a box being drawn outlives the draw
            if (!_isDragging) RefreshSelection();
            if (!IsOpen) { PlotCanvas.Visibility = Visibility.Collapsed; return; }
            PlotCanvas.Visibility = Visibility.Visible;

            double contentHeight = Math.Max(MinContentHeight, BaseContentHeight * Math.Max(0.1, VerticalScale));
            if (FrameBorder != null)
            {
                FrameBorder.MinHeight = MinContentHeight;
                FrameBorder.Height = contentHeight;
            }
            if (FindName("ContentRowDef") is RowDefinition rd)
                rd.Height = new GridLength(contentHeight);
            PlotCanvas.Height = contentHeight;

            double h = contentHeight;
            if (h <= 0 || (Composition == null && Workspace == null)) return;

            double pixelsPerQuarter = Math.Max(0.0001, PixelsPerUnit);
            double totalQuarters = TotalQuarters();
            double contentWidth = Math.Max(1.0, totalQuarters * pixelsPerQuarter);

            PlotCanvas.Width = contentWidth;
            // Anchor canvas to the left of its parent (same WPF Width-vs-Stretch trap
            // that hit FunctionChannelLane).
            PlotCanvas.HorizontalAlignment = HorizontalAlignment.Left;

            // Constrain the header bar to the viewport (not the lane's ActualWidth,
            // which is the full scrolled content width).
            double viewportWidth = GetViewportWidth();
            if (HeaderBorder != null) HeaderBorder.Width = viewportWidth;

            // Cull band: viewport ± one viewport of overdraw (ISS-009).
            double maxOffset = Math.Max(0, contentWidth - viewportWidth);
            double scrollPx = Math.Clamp(HorizontalContentOffset, 0, maxOffset);
            double cullStartPx = Math.Max(0, scrollPx - viewportWidth);
            double cullEndPx = Math.Min(contentWidth, scrollPx + viewportWidth * 2);
            // The map (OverviewMode) is drawn whole, so no scroll asks for a draw.
            if (OverviewMode)
            {
                cullStartPx = 0;
                cullEndPx = contentWidth;
            }
            _drawnBandStartPx = cullStartPx;
            _drawnBandEndPx = cullEndPx;

            if (ShowMeasureLines && MeasurePositions01 != null && MeasurePositions01.Count > 0)
            {
                var measureBrush = new SolidColorBrush(Color.FromArgb(180, 200, 200, 200));
                measureBrush.Freeze();
                for (int mi = 0; mi < MeasurePositions01.Count; mi++)
                {
                    // On the map a line stands at every measure once a measure is wider
                    // than 20 pixels, else only at measure 1 and every tenth (his orders
                    // 2026-10-14); the i-th position is measure i + 1's.
                    if (OverviewMode)
                    {
                        double next = mi + 1 < MeasurePositions01.Count ? MeasurePositions01[mi + 1] : 1.0;
                        if (!NoteChannelLane.IsOverviewBarLineDrawn(mi + 1, (next - MeasurePositions01[mi]) * contentWidth)) continue;
                    }
                    double x = MeasurePositions01[mi] * contentWidth;
                    if (x < cullStartPx || x > cullEndPx) continue;
                    var line = new Line
                    {
                        X1 = x, X2 = x, Y1 = 0, Y2 = h,
                        Stroke = measureBrush, StrokeThickness = 1, SnapsToDevicePixels = true
                    };
                    RenderOptions.SetEdgeMode(line, EdgeMode.Aliased);
                    PlotCanvas.Children.Add(line);
                }
            }

            double cpq = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;

            if (OverviewMode)
            {
                DrawVelocityOverview(h, pixelsPerQuarter);
                return;
            }

            // Which channels are drawn, and whether with their aftertouch, is
            // PlottedChannelIndices and ShowsAftertouch. While a solo runs the channels
            // outside it are not drawn (D183 second amendment, his order 2026-12-31; until
            // then a solo left this drawing alone in S).
            var plotted = PlottedChannelIndices();
            bool showAftertouch = ShowsAftertouch;
            foreach (var channel in VoiceChannelIndices())
            {
                if (!plotted.Contains(channel)) continue;

                var notes = NotesOfChannel(channel);
                if (notes.Count == 0) continue;

                var fill = new SolidColorBrush(NoteChannelColors.FillColor(channel));
                fill.Freeze();
                var stroke = new SolidColorBrush(NoteChannelColors.StrokeColor(channel));
                stroke.Freeze();
                var segColor = NoteChannelColors.FillColor(channel);
                var segBrush = new SolidColorBrush(Color.FromArgb(180, segColor.R, segColor.G, segColor.B));
                segBrush.Freeze();

                for (int i = 0; i < notes.Count; i++)
                {
                    var note = notes[i];
                    ulong onset = note.AbsoluteStartTime;
                    ulong dur = note.MetricChronons ?? 0;
                    double x0 = onset / cpq * pixelsPerQuarter;
                    double xEnd = (onset + dur) / cpq * pixelsPerQuarter;
                    if (xEnd < cullStartPx - DiamondRadius * 2 || x0 > cullEndPx + DiamondRadius * 2) continue;

                    int effVel = EffectiveVelocityOf(note);
                    var p0 = new Point(x0, VelToY(effVel, h));

                    if (!showAftertouch)
                    {
                        // S at rest: the velocity diamonds alone.
                        PlotCanvas.Children.Add(MakeDiamond(p0, DiamondRadius, fill, IsSelected(AnchorKind.Velocity, note)));
                        continue;
                    }

                    // The note's aftertouch polyline: onset → anchors → (end, held level).
                    var anchors = (note as ZyNote)?.AftertouchAnchors;
                    var pts = new List<Point> { p0 };
                    int lastVal = effVel;
                    if (anchors is { Count: > 0 })
                    {
                        foreach (var a in anchors)
                        {
                            pts.Add(new Point((onset + a.OffsetChronons) / cpq * pixelsPerQuarter, VelToY(a.Value, h)));
                            lastVal = a.Value;
                        }
                    }
                    var pEnd = new Point(xEnd, VelToY(lastVal, h));
                    pts.Add(pEnd);

                    IReadOnlyList<AftertouchSegmentKind> kinds =
                        (note as ZyNote)?.GetAftertouchSegmentKinds()
                        ?? (IReadOnlyList<AftertouchSegmentKind>)Array.Empty<AftertouchSegmentKind>();
                    for (int s = 0; s + 1 < pts.Count; s++)
                    {
                        var kind = s < kinds.Count ? kinds[s] : AftertouchSegmentKind.Linear;
                        if (kind == AftertouchSegmentKind.Linear)
                        {
                            PlotCanvas.Children.Add(MakeLine(pts[s], pts[s + 1], segBrush));
                        }
                        else
                        {
                            var pa = s > 0 ? pts[s - 1] : pts[s];
                            var pb = s + 2 < pts.Count ? pts[s + 2] : pts[s + 1];
                            DrawCatmullRom(pa, pts[s], pts[s + 1], pb, segBrush);
                        }
                    }

                    // Aftertouch anchor circles.
                    if (anchors is { Count: > 0 })
                    {
                        for (int j = 0; j < anchors.Count; j++)
                        {
                            var p = new Point(
                                (onset + anchors[j].OffsetChronons) / cpq * pixelsPerQuarter,
                                VelToY(anchors[j].Value, h));
                            PlotCanvas.Children.Add(MakeCircle(p, CircleRadius, Brushes.Cyan, IsSelected(AnchorKind.Aftertouch, note, j)));
                        }
                    }

                    // Terminator: where the channel's sound stops (no note starts
                    // exactly at this note's end), a small square in the channel's
                    // stroke color marks the level the shape ends at. Drawing only —
                    // it is derived, stores nothing, and takes no clicks.
                    bool contiguous = i + 1 < notes.Count && notes[i + 1].AbsoluteStartTime == onset + dur;
                    if (!contiguous)
                        PlotCanvas.Children.Add(MakeTerminator(pEnd, DiamondRadius, stroke));

                    // The velocity diamond on top, channel-colored (both modes).
                    PlotCanvas.Children.Add(MakeDiamond(p0, DiamondRadius, fill, IsSelected(AnchorKind.Velocity, note)));
                }

            }
        }

        /// <summary>
        /// The map drawing (<see cref="OverviewMode"/>): per channel ONE shape holding,
        /// for every measure in which the channel sounds, a line across the measure at
        /// the channel's average velocity in it, in the channel's colour. Nothing here
        /// takes a click.
        /// </summary>
        private void DrawVelocityOverview(double h, double pixelsPerQuarter)
        {
            IReadOnlyList<Measure>? measures =
                Workspace != null ? (IReadOnlyList<Measure>)Workspace.Measures :
                Composition != null ? (IReadOnlyList<Measure>)Composition.Measures :
                null;
            if (measures == null) return;

            double cpq = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            var geometries = new Dictionary<int, StreamGeometry>();
            var contexts = new Dictionary<int, StreamGeometryContext>();
            var sums = new Dictionary<int, (long Sum, int Count)>();
            var plotted = PlottedChannelIndices();

            foreach (var measure in measures)
            {
                sums.Clear();
                foreach (var evt in measure.GetAllEvents())
                {
                    if (evt is not (ZyNote or ZyAMNote)) continue;
                    if (!plotted.Contains(evt.Channel)) continue;
                    if ((evt.MetricChronons ?? 0UL) == 0) continue;
                    var (sum, count) = sums.TryGetValue(evt.Channel, out var sofar) ? sofar : (0L, 0);
                    sums[evt.Channel] = (sum + EffectiveVelocityOf(evt), count + 1);
                }
                if (sums.Count == 0) continue;

                double x0 = measure.StartTime / cpq * pixelsPerQuarter;
                double x1 = (measure.StartTime + measure.Duration) / cpq * pixelsPerQuarter;
                foreach (var (channel, (sum, count)) in sums)
                {
                    if (!contexts.TryGetValue(channel, out var g))
                    {
                        var geometry = new StreamGeometry();
                        geometries[channel] = geometry;
                        contexts[channel] = g = geometry.Open();
                    }
                    double y = VelToY((int)Math.Round(sum / (double)count), h);
                    g.BeginFigure(new Point(x0, y), false, false);
                    g.LineTo(new Point(x1, y), true, false);
                }
            }

            foreach (var context in contexts.Values) ((IDisposable)context).Dispose();
            foreach (var (channel, geometry) in geometries)
            {
                geometry.Freeze();
                var stroke = new SolidColorBrush(NoteChannelColors.FillColor(channel));
                stroke.Freeze();
                PlotCanvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = geometry,
                    Stroke = stroke,
                    StrokeThickness = 1,
                    SnapsToDevicePixels = true,
                    IsHitTestVisible = false
                });
            }
        }

        private static double VelToY(int velocity, double h)
            => (1.0 - Math.Clamp(velocity, 0, 127) / 127.0) * Math.Max(1, h - 1);

        private static int YToVel(double y, double h)
            => (int)Math.Round(Math.Clamp(1.0 - y / Math.Max(1, h - 1), 0.0, 1.0) * 127.0);

        private static Polygon MakeTerminator(Point center, double r, Brush fill)
        {
            var poly = new Polygon
            {
                Fill = fill,
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                SnapsToDevicePixels = true,
                IsHitTestVisible = false
            };
            poly.Points.Add(new Point(center.X - r, center.Y - r));
            poly.Points.Add(new Point(center.X + r, center.Y - r));
            poly.Points.Add(new Point(center.X + r, center.Y + r));
            poly.Points.Add(new Point(center.X - r, center.Y + r));
            return poly;
        }

        private static Line MakeLine(Point a, Point b, Brush stroke)
            => new() { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y, Stroke = stroke, StrokeThickness = 1, SnapsToDevicePixels = true };

        // Draw a smooth curve from p1 to p2 as a Hermite cubic in Y with X locked linear.
        // This guarantees a single Y per X (no horizontal "sweep past" overshoot). Tangents
        // come from neighbor anchors (p0, p3) when available; otherwise the local slope.
        // Two safeguards prevent wild shapes when anchors get close:
        //   1. Tangent-toward-local-slope blending based on segment-to-neighbor ratio.
        //   2. Fritsch-Carlson monotonicity clamp: Y stays bounded by p1.Y..p2.Y.
        private void DrawCatmullRom(Point p0, Point p1, Point p2, Point p3, Brush stroke)
        {
            const int samples = 16;
            var poly = new Polyline { Stroke = stroke, StrokeThickness = 1, SnapsToDevicePixels = true };

            double dx = p2.X - p1.X;
            if (dx <= 0)
            {
                poly.Points.Add(p1);
                poly.Points.Add(p2);
                PlotCanvas.Children.Add(poly);
                return;
            }

            bool leftDegen = p0.X == p1.X && p0.Y == p1.Y;
            bool rightDegen = p3.X == p2.X && p3.Y == p2.Y;
            double slopeLocal = (p2.Y - p1.Y) / dx;

            double m1Far = leftDegen ? slopeLocal : (p2.Y - p0.Y) / Math.Max(1e-9, p2.X - p0.X);
            double m2Far = rightDegen ? slopeLocal : (p3.Y - p1.Y) / Math.Max(1e-9, p3.X - p1.X);

            double leftNeighborDx = leftDegen ? dx : Math.Max(1e-9, p1.X - p0.X);
            double rightNeighborDx = rightDegen ? dx : Math.Max(1e-9, p3.X - p2.X);
            double avgNeighborDx = 0.5 * (leftNeighborDx + rightNeighborDx);
            double blend = Math.Min(1.0, dx / Math.Max(1e-9, avgNeighborDx));

            double m1 = blend * m1Far + (1 - blend) * slopeLocal;
            double m2 = blend * m2Far + (1 - blend) * slopeLocal;

            if (slopeLocal == 0)
            {
                m1 = 0; m2 = 0;
            }
            else
            {
                if (Math.Sign(m1) != Math.Sign(slopeLocal)) m1 = 0;
                if (Math.Sign(m2) != Math.Sign(slopeLocal)) m2 = 0;
                double alpha = m1 / slopeLocal;
                double beta = m2 / slopeLocal;
                double mag2 = alpha * alpha + beta * beta;
                if (mag2 > 9)
                {
                    double tau = 3.0 / Math.Sqrt(mag2);
                    m1 = tau * alpha * slopeLocal;
                    m2 = tau * beta * slopeLocal;
                }
            }

            for (int k = 0; k <= samples; k++)
            {
                double t = k / (double)samples;
                double x = p1.X + t * dx;
                double t2 = t * t;
                double t3 = t2 * t;
                double h00 = 2 * t3 - 3 * t2 + 1;
                double h10 = t3 - 2 * t2 + t;
                double h01 = -2 * t3 + 3 * t2;
                double h11 = t3 - t2;
                double y = h00 * p1.Y + h10 * dx * m1 + h01 * p2.Y + h11 * dx * m2;
                poly.Points.Add(new Point(x, y));
            }
            PlotCanvas.Children.Add(poly);
        }

        private static Polygon MakeDiamond(Point center, double r, Brush fill, bool selected)
        {
            var poly = new Polygon
            {
                Fill = fill,
                Stroke = selected ? Brushes.Red : Brushes.Black,
                StrokeThickness = selected ? 2 : 1,
                SnapsToDevicePixels = true
            };
            poly.Points.Add(new Point(center.X, center.Y - r));
            poly.Points.Add(new Point(center.X + r, center.Y));
            poly.Points.Add(new Point(center.X, center.Y + r));
            poly.Points.Add(new Point(center.X - r, center.Y));
            return poly;
        }

        private static Ellipse MakeCircle(Point center, double r, Brush fill, bool selected)
        {
            var e = new Ellipse
            {
                Width = r * 2,
                Height = r * 2,
                Fill = fill,
                Stroke = selected ? Brushes.Red : Brushes.Black,
                StrokeThickness = selected ? 2 : 1,
                SnapsToDevicePixels = true
            };
            Canvas.SetLeft(e, center.X - r);
            Canvas.SetTop(e, center.Y - r);
            return e;
        }

        /// <summary>
        /// Length of the lane's coordinate space in quarter-note units, derived from
        /// the chronon endpoint of the last measure (same basis PianoRollView's
        /// BuildMeasurePositions01 normalizes MeasurePositions01 against).
        /// </summary>
        private double TotalQuarters()
        {
            IReadOnlyList<Measure>? measures =
                Workspace != null ? (IReadOnlyList<Measure>)Workspace.Measures :
                Composition != null ? (IReadOnlyList<Measure>)Composition.Measures :
                null;
            if (measures == null || measures.Count == 0) return 0;

            double cpq = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            double endChronons = (double)measures[^1].EndTime;
            return endChronons / cpq;
        }

        // ─────────────────────────── input ───────────────────────────

        private void HookInput()
        {
            PlotCanvas.MouseLeftButtonDown -= OnLeftDown;
            PlotCanvas.MouseLeftButtonDown += OnLeftDown;
            PlotCanvas.MouseMove -= OnMove;
            PlotCanvas.MouseMove += OnMove;
            PlotCanvas.MouseLeftButtonUp -= OnLeftUp;
            PlotCanvas.MouseLeftButtonUp += OnLeftUp;
            PlotCanvas.LostMouseCapture -= OnLostCapture;
            PlotCanvas.LostMouseCapture += OnLostCapture;
            PlotCanvas.MouseRightButtonDown -= OnRightDown;
            PlotCanvas.MouseRightButtonDown += OnRightDown;
            PlotCanvas.MouseEnter -= OnMouseEnter;
            PlotCanvas.MouseEnter += OnMouseEnter;
            PlotCanvas.MouseLeave -= OnMouseLeave;
            PlotCanvas.MouseLeave += OnMouseLeave;
            this.PreviewMouseWheel -= OnPreviewMouseWheel;
            this.PreviewMouseWheel += OnPreviewMouseWheel;
            this.KeyDown -= OnKeyDown;
            this.KeyDown += OnKeyDown;
        }

        private void OnMouseEnter(object sender, MouseEventArgs e)
        {
            IsPlotHovered = true;
            double pixelsPerQuarter = Math.Max(0.0001, PixelsPerUnit);
            _cursorQuarters = e.GetPosition(PlotCanvas).X / pixelsPerQuarter;
            UpdateValueDisplay();
        }

        // The lane's ActualWidth equals the full scrolled content width, so ask the
        // parent ScrollViewer for the visible viewport instead. Falling back to
        // FrameBorder/ActualWidth and finally 400 keeps tests/design-time usable.
        // Inside a scroller the visible width is the scroller's, also when that is 0; see
        // FunctionChannelLane.GetViewportWidth.
        private double GetViewportWidth()
        {
            var scrollViewer = this.FindParent<ScrollViewer>();
            if (scrollViewer != null && !double.IsInfinity(scrollViewer.ViewportWidth))
                return scrollViewer.ViewportWidth;

            double width = FrameBorder?.ActualWidth ?? ActualWidth;
            if (double.IsNaN(width) || width <= 0) width = PlotCanvas?.ActualWidth ?? 0;
            if (double.IsNaN(width) || width <= 0) width = 400.0;
            return width;
        }

        private void OnMouseLeave(object sender, MouseEventArgs e)
        {
            IsPlotHovered = false;
            _cursorQuarters = -1;
            UpdateValueDisplay();
        }

        /// <summary>
        /// Set the external cursor (playhead) position in quarter notes. Used by
        /// PianoRollView via ChannelSetHost. Pass a negative value to clear.
        /// </summary>
        public void SetCursorQuarters(double quarters)
        {
            _externalCursorQuarters = quarters;
            UpdateValueDisplay();
        }

        // Show, for EACH visible channel, the sounding velocity of the note under the
        // active cursor position (mouse hover over the plot > external playhead),
        // each value written in its channel's color.
        private void UpdateValueDisplay()
        {
            if (ValueDisplay == null) return;

            // His order 2026-10-16: while a node is being moved, the bar shows only the
            // value of the channel being worked on — the moved diamond's velocity, or the
            // moved aftertouch point's value — in that channel's colour.
            if (_isDragging && _dragRef.Note is { } dragged)
            {
                int value = _dragRef.Kind == AnchorKind.Aftertouch
                            && dragged is ZyNote atOwner
                            && _dragRef.Index >= 0 && _dragRef.Index < atOwner.AftertouchAnchors.Count
                    ? atOwner.AftertouchAnchors[_dragRef.Index].Value
                    : EffectiveVelocityOf(dragged);
                var dragBrush = new SolidColorBrush(NoteChannelColors.FillColor(dragged.Channel));
                dragBrush.Freeze();
                _readoutShown = null;
                ValueDisplay.Inlines.Clear();
                ValueDisplay.Inlines.Add(new Run(_dragRef.Kind == AnchorKind.Aftertouch ? "at " : "vel ") { Foreground = Brushes.Gray });
                ValueDisplay.Inlines.Add(new Run(value.ToString()) { Foreground = dragBrush });
                return;
            }

            double cursorQ = IsPlotHovered && _cursorQuarters >= 0
                ? _cursorQuarters
                : (_externalCursorQuarters >= 0 ? _externalCursorQuarters : -1);
            if (cursorQ < 0 || (Composition == null && Workspace == null))
            {
                _readoutShown = null;
                ValueDisplay.Inlines.Clear();
                ValueDisplay.Text = string.Empty;
                return;
            }

            double cpq = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            ulong cursorChronon = cursorQ <= 0 ? 0UL : (ulong)(cursorQ * cpq);

            var values = new List<(int Channel, int Value)>();
            var plotted = PlottedChannelIndices();
            _readoutNotes ??= new Dictionary<int, List<ChannelEvent>>();
            foreach (var channel in VoiceChannelIndices())
            {
                if (!plotted.Contains(channel)) continue;
                if (!_readoutNotes.TryGetValue(channel, out var notes))
                    _readoutNotes[channel] = notes = NotesOfChannel(channel);
                // The last note starting at or before the cursor: the notes are in onset
                // order, so the first one starting after the cursor ends the search.
                int lo = 0, hi = notes.Count;
                while (lo < hi)
                {
                    int mid = lo + ((hi - lo) >> 1);
                    if (notes[mid].AbsoluteStartTime <= cursorChronon) lo = mid + 1;
                    else hi = mid;
                }
                if (lo == 0) continue;
                values.Add((channel, EffectiveVelocityOf(notes[lo - 1])));
            }

            if (_readoutShown != null && _readoutShown.SequenceEqual(values)) return;
            _readoutShown = values;

            ValueDisplay.Inlines.Clear();
            bool any = false;
            foreach (var (channel, value) in values)
            {
                if (!any)
                {
                    ValueDisplay.Inlines.Add(new Run("vel ") { Foreground = Brushes.Gray });
                    any = true;
                }
                else
                {
                    ValueDisplay.Inlines.Add(new Run(" · ") { Foreground = Brushes.Gray });
                }
                var brush = new SolidColorBrush(NoteChannelColors.FillColor(channel));
                brush.Freeze();
                ValueDisplay.Inlines.Add(new Run(value.ToString()) { Foreground = brush });
            }
        }

        // E+Wheel resizes the lane vertically, matching FunctionChannelLane's behavior.
        // PianoRollView's global wheel handler bails when E is held, so the event tunnels down.
        private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // With exactly ONE velocity slider up, the wheel belongs to it wherever
            // in the lane the pointer sits — the single-slider behavior this gesture
            // had before D284. With SEVERAL up, the wheel from anywhere over the
            // lane scales every open voice proportionally (D290).
            if (_openVolumes.Count == 1)
            {
                NudgeVolumeUnit(_openVolumes[0], e.Delta);
                e.Handled = true;
                return;
            }
            if (_openVolumes.Count > 1)
            {
                ApplyProportionalWheel(e.Delta);
                e.Handled = true;
                return;
            }

            if (!Keyboard.IsKeyDown(Key.E)) return;
            const double VerticalZoomFactorPerNotch = 1.10;
            double notches = e.Delta / 120.0;
            double factor = notches > 0 ? VerticalZoomFactorPerNotch : (1.0 / VerticalZoomFactorPerNotch);
            double newScale = VerticalScale;
            for (int i = 0; i < Math.Abs((int)notches); i++) newScale *= factor;
            newScale = Math.Clamp(newScale, 0.25, 5.0);
            if (Math.Abs(newScale - VerticalScale) > 0.0001)
            {
                VerticalScale = newScale;
                Redraw();
            }
            e.Handled = true;
        }

        private void OnLeftDown(object sender, MouseButtonEventArgs e)
        {
            Focus();
            if (Press(e.GetPosition(PlotCanvas), Keyboard.Modifiers)) e.Handled = true;
        }

        /// <summary>A left press on the plot. True when the press was put to use here.</summary>
        internal bool Press(Point pos, ModifierKeys modifiers)
        {
            bool shift = (modifiers & ModifierKeys.Shift) != 0, alt = (modifiers & ModifierKeys.Alt) != 0;
            var hit = HitTestAnchor(pos);

            if ((modifiers & ModifierKeys.Control) != 0)
            {
                // Ctrl+Shift+Click on a point adds it to the group or takes it out, as on the
                // line lanes (D472). No drag starts.
                if (shift && !hit.IsNone)
                {
                    if (!_selection.Remove(hit)) _selection.Add(hit);
                    Redraw();
                    return true;
                }
                // Ctrl+Click: insert an aftertouch anchor into the note whose sounding
                // span contains the click, on the visible channel whose level is nearest.
                if (!TryInsertAftertouchAt(pos)) return false;
                Redraw();
                return true;
            }

            // D520 seventh amendment (his report 2026-11-18: Shift+click and Alt+click "on the
            // dark area among the diamonds" did nothing): as on a line lane, Alt+click anywhere
            // on the plot opens the range-scale slider, and Shift+click off any diamond opens the
            // level slider — of the voice whose diamond is nearest the pointer (the diamond's own
            // voice when the press is on one). Shift wins when both are held, as on the circle
            // buttons. A Shift+press on a diamond still drags it.
            if (alt && !shift)
            {
                OpenSliderOfVoiceAt(pos, hit, level: false);
                return true;
            }

            if (hit.IsNone)
            {
                if (!OverviewMode)
                {
                    // The box (D379 second amendment). A Shift+press that draws none opens the
                    // level slider when it is released.
                    StartBoxSelection(pos, addToSelection: shift);
                    return true;
                }
                // The map draws no points, so there are none for a box to take.
                if (shift) { OpenSliderOfVoiceAt(pos, hit, level: true); return true; }
                _selection.Clear();
                Redraw();
                return false;
            }

            // A press on a point of a group drags the group; on any other point, that one alone.
            if (!(_selection.Count > 1 && _selection.Contains(hit)))
            {
                _selection.Clear();
                _selection.Add(hit);
            }
            // D141 fourth amendment: where the drag begins is kept, so a drag that ends back
            // where it started leaves no altered-by-user mark.
            _dragStart.Clear();
            _dragStart.AddRange(_selection.Select(p => (p, ValueOf(p), OffsetOf(p))));
            _dragStartY = pos.Y;
            _isDragging = true;
            _dragRef = hit;
            BeginNotesEdit(_selection.Count > 1 ? "Move the selected velocity points"
                : hit.Kind == AnchorKind.Aftertouch ? "Move an aftertouch point" : "Change a note's velocity",
                _selection.Select(p => p.Note!));
            PlotCanvas.CaptureMouse();
            Redraw();
            UpdateValueDisplay();
            return true;
        }

        /// <summary>Opens the level slider, or the range-scale slider, of the voice of the point
        /// pressed, or else of the drawn voice whose diamond is nearest the pointer.</summary>
        private void OpenSliderOfVoiceAt(Point pos, AnchorRef hit, bool level)
        {
            int channel = hit.Note is { } onDiamond ? onDiamond.Channel : NearestPlottedVoice(pos);
            var voice = VelocityChannels.FirstOrDefault(c => c.ChannelIndex == channel);
            if (voice == null || !VisibleChannelIndices.Contains(channel))
                LogVelocityLane("Shift+click or Alt+click: no voice is drawn here.");
            else if (level)
                BeginChannelVolumeAdjust(null, voice);
            else
                OpenVelocityRangeScaleSlider(voice);
        }

        private void OnMove(object sender, MouseEventArgs e) => MoveTo(e.GetPosition(PlotCanvas));

        /// <summary>The pointer moved to <paramref name="pos"/> on the plot.</summary>
        internal void MoveTo(Point pos)
        {
            double pixelsPerQuarter = Math.Max(0.0001, PixelsPerUnit);
            if (!_isDragging || _dragRef.IsNone)
            {
                if (_isBoxSelecting) UpdateBoxSelection(pos);
                _cursorQuarters = pos.X / pixelsPerQuarter;
                UpdateValueDisplay();
                return;
            }

            double h = PlotCanvas.ActualHeight > 0 ? PlotCanvas.ActualHeight : (FrameBorder?.ActualHeight ?? BaseContentHeight);
            if (_dragStart.Count > 1)
            {
                MoveGroup(pos.Y, h);
                return;
            }

            int targetVel = YToVel(pos.Y, h);

            if (_dragRef.Kind == AnchorKind.Velocity && _dragRef.Note is { } noteEvent)
            {
                SetEffectiveVelocity(noteEvent, targetVel);
                Redraw();
                UpdateValueDisplay();
                return;
            }

            if (_dragRef.Kind == AnchorKind.Aftertouch && _dragRef.Note is ZyNote owner)
            {
                double cpq = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                double clickChronon = pos.X / pixelsPerQuarter * cpq;
                double offsetD = clickChronon - owner.AbsoluteStartTime;
                double minDxChronons = (MinDxPx / pixelsPerQuarter) * cpq;
                ulong offset = offsetD <= minDxChronons ? 1UL : (ulong)offsetD;
                owner.SetAftertouchAnchor(_dragRef.Index, offset, targetVel);
                Redraw();
                UpdateValueDisplay();
            }
        }

        private void OnLeftUp(object sender, MouseButtonEventArgs e) => Release();

        /// <summary>The left button was let go.</summary>
        internal void Release()
        {
            if (_isBoxSelecting) CompleteBoxSelection();
            else if (_isDragging) EndDrag();
        }

        /// <summary>The mouse was taken away in the middle of a gesture: a drag ends where it
        /// stands, and a box is dropped with the selection as it was.</summary>
        private void OnLostCapture(object sender, MouseEventArgs e)
        {
            if (_isBoxSelecting) EndBoxSelection();
            else if (_isDragging) EndDrag();
        }

        private void EndDrag()
        {
            // D141 fourth amendment: the mark is set only when the drag ends
            // away from where it began — "drag a note and put it back,
            // doesn't count."
            foreach (var (point, value, offset) in _dragStart)
                if (ValueOf(point) != value || OffsetOf(point) != offset)
                    point.Note!.AlteredByUser = true;

            // After the marks, so the recorded state carries them (D378 first amendment).
            CommitNoteEdit();

            bool wasIsolating = IsolatingDraggedChannel;
            _isDragging = false;
            _dragRef = AnchorRef.None;
            _dragStart.Clear();
            PlotCanvas.ReleaseMouseCapture();
            // The drag in S drew its channels alone; bring every drawn channel back.
            if (wasIsolating) Redraw();
            UpdateValueDisplay();
        }

        // Right-click an anchor or diamond → sub-segment kind menu (Linear / Curve)
        // for the adjacent sub-segments of the OWNING NOTE's shape.
        private void OnRightDown(object sender, MouseButtonEventArgs e)
        {
            // The menu shapes the aftertouch, which is edited only in A (his order 2026-10-16).
            if (!AftertouchMode) return;
            var pos = e.GetPosition(PlotCanvas);
            var hit = HitTestAnchor(pos);
            if (hit.IsNone || hit.Note is not ZyNote note) return;

            _selection.Clear();
            _selection.Add(hit);
            Redraw();

            // Sub-segment indices within the note's own shape. For a diamond, only
            // the note's first sub-segment lies to its right; for an aftertouch
            // anchor, its left and right sub-segments.
            int? left = null, right = null;
            if (hit.Kind == AnchorKind.Velocity)
            {
                if ((note.MetricChronons ?? 0) >= 2) right = 0;
            }
            else
            {
                left = hit.Index;
                right = hit.Index + 1;
            }
            if (left is null && right is null) return;

            var menu = new ContextMenu();
            ApplyDarkMenuStyle(menu);
            if (left is { } li)
            {
                AddMenuHeader(menu, "Left Segment");
                AddSegmentKindChoices(menu, note, li);
                if (right is not null) AddMenuSeparator(menu);
            }
            if (right is { } ri)
            {
                AddMenuHeader(menu, "Right Segment");
                AddSegmentKindChoices(menu, note, ri);
            }
            menu.Placement = PlacementMode.MousePoint;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private static void ApplyDarkMenuStyle(ContextMenu menu)
        {
            try
            {
                if (Application.Current?.Resources["DarkContextMenuStyle"] is Style s) menu.Style = s;
            }
            catch { }
        }

        private static void AddMenuHeader(ContextMenu menu, string text)
        {
            var mi = new MenuItem { Header = text, IsEnabled = false };
            try
            {
                if (Application.Current?.Resources["DarkMenuItemStyle"] is Style s) mi.Style = s;
            }
            catch { }
            menu.Items.Add(mi);
        }

        private static void AddMenuSeparator(ContextMenu menu)
        {
            var sep = new Separator();
            try
            {
                if (Application.Current?.Resources["DarkSeparatorStyle"] is Style s) sep.Style = s;
            }
            catch { }
            menu.Items.Add(sep);
        }

        private void AddSegmentKindChoices(ContextMenu menu, ZyNote note, int subIdx)
        {
            var kinds = note.GetAftertouchSegmentKinds();
            AftertouchSegmentKind current = subIdx >= 0 && subIdx < kinds.Count ? kinds[subIdx] : AftertouchSegmentKind.Linear;
            foreach (var (label, kind) in new (string, AftertouchSegmentKind)[]
                     {
                         ("Linear", AftertouchSegmentKind.Linear),
                         ("Curve", AftertouchSegmentKind.Curve),
                     })
            {
                var mi = new MenuItem { Header = label, IsCheckable = true };
                try
                {
                    if (Application.Current?.Resources["DarkMenuItemStyle"] is Style s) mi.Style = s;
                }
                catch { }
                if (current == kind)
                {
                    mi.IsChecked = true;
                    mi.FontWeight = FontWeights.Bold;
                }
                mi.Click += (_, __) =>
                {
                    // D141 fourth amendment: picking the kind the sub-segment
                    // already has changes nothing and marks nothing.
                    if (current != kind)
                    {
                        BeginNoteEdit("Change an aftertouch span's kind", note);
                        note.SetAftertouchSegmentKind(subIdx, kind);
                        note.AlteredByUser = true;
                        CommitNoteEdit();
                    }
                    Redraw();
                };
                menu.Items.Add(mi);
            }
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Delete || !AftertouchMode) return;
            var circles = _selection.Where(p => p.Kind == AnchorKind.Aftertouch).ToList();
            if (circles.Count == 0) return;
            BeginNotesEdit(circles.Count > 1 ? "Delete the selected aftertouch points" : "Delete an aftertouch point",
                circles.Select(p => p.Note!));
            // From the last of a note's points to the first, so the places still to come hold.
            foreach (var p in circles.OrderByDescending(p => p.Index))
            {
                ((ZyNote)p.Note!).RemoveAftertouchAnchorAt(p.Index);
                p.Note!.AlteredByUser = true; // D141
            }
            CommitNoteEdit();
            _selection.ExceptWith(circles);
            Redraw();
            e.Handled = true;
        }

        private bool TryInsertAftertouchAt(Point pos)
        {
            // Aftertouch is edited only in A (his order 2026-10-16), and nothing on the map is.
            if (!AftertouchMode || OverviewMode) return false;
            double pixelsPerQuarter = Math.Max(0.0001, PixelsPerUnit);
            double cpq = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            double h = PlotCanvas.ActualHeight > 0 ? PlotCanvas.ActualHeight : BaseContentHeight;
            double clickChrononD = pos.X / pixelsPerQuarter * cpq;
            if (clickChrononD < 0) return false;
            ulong clickChronon = (ulong)clickChrononD;

            // Candidates: visible channels' ZyNotes whose sounding span contains the
            // click; among them, the one whose current level is vertically nearest.
            ZyNote? best = null;
            double bestDy = double.MaxValue;
            var plotted = PlottedChannelIndices();
            foreach (var channel in VoiceChannelIndices())
            {
                if (!plotted.Contains(channel)) continue;
                foreach (var ev in NotesOfChannel(channel))
                {
                    if (ev is not ZyNote note) continue;
                    ulong onset = note.AbsoluteStartTime;
                    ulong dur = note.MetricChronons ?? 0;
                    if (dur < 2 || clickChronon <= onset || clickChronon >= onset + dur) continue;
                    double dy = Math.Abs(VelToY(note.EffectiveVelocity, h) - pos.Y);
                    if (dy < bestDy)
                    {
                        bestDy = dy;
                        best = note;
                    }
                }
            }
            if (best == null) return false;

            // His order 2026-10-16: a point added to a segment leaves both of the
            // segment's ends where they were. The note's end has no point of its own —
            // it holds the last point's level — so a point added after every other one
            // would carry the end up and down with it. Tie the end down first with a
            // point at the note's end at the level it stands at now.
            ulong length = best.MetricChronons ?? 0;
            ulong offset = clickChronon - best.AbsoluteStartTime;
            bool afterEveryPoint = best.AftertouchAnchors.Count == 0
                                   || offset > best.AftertouchAnchors[^1].OffsetChronons;
            // One undo step for the whole addition, the end's tie-down point included
            // (D378 first amendment).
            BeginNoteEdit("Add an aftertouch point", best);
            if (afterEveryPoint && length >= 3 && offset < length - 1)
            {
                int endLevel = best.AftertouchAnchors.Count > 0
                    ? best.AftertouchAnchors[^1].Value
                    : best.EffectiveVelocity;
                best.InsertAftertouchAnchor(length - 1, endLevel);
            }

            int idx = best.InsertAftertouchAnchor(offset, YToVel(pos.Y, h));
            if (idx < 0) { CommitNoteEdit(); return false; }
            best.AlteredByUser = true; // D141
            CommitNoteEdit();
            _selection.Clear();
            _selection.Add(new AnchorRef(AnchorKind.Aftertouch, best, idx));
            return true;
        }

        private AnchorRef HitTestAnchor(Point pos)
        {
            double pixelsPerQuarter = Math.Max(0.0001, PixelsPerUnit);
            double cpq = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            double h = PlotCanvas.ActualHeight > 0 ? PlotCanvas.ActualHeight : BaseContentHeight;
            AnchorRef best = AnchorRef.None;
            double bestDist = double.MaxValue;
            if (OverviewMode) return best;   // the map draws no point that could be pressed

            var plotted = PlottedChannelIndices();
            foreach (var channel in VoiceChannelIndices())
            {
                if (!plotted.Contains(channel)) continue;
                foreach (var ev in NotesOfChannel(channel))
                {
                    ulong onset = ev.AbsoluteStartTime;

                    // Aftertouch anchors first (smaller, easier to miss). Only in A:
                    // in S aftertouch cannot be adjusted (his order 2026-10-16).
                    if (AftertouchMode && ev is ZyNote note && note.AftertouchAnchors.Count > 0)
                    {
                        for (int j = 0; j < note.AftertouchAnchors.Count; j++)
                        {
                            var a = note.AftertouchAnchors[j];
                            var pt = new Point((onset + a.OffsetChronons) / cpq * pixelsPerQuarter, VelToY(a.Value, h));
                            double dist = Distance(pt, pos);
                            if (dist < HitRadius && dist < bestDist)
                            {
                                bestDist = dist;
                                best = new AnchorRef(AnchorKind.Aftertouch, note, j);
                            }
                        }
                    }

                    var dp = new Point(onset / cpq * pixelsPerQuarter, VelToY(EffectiveVelocityOf(ev), h));
                    double dDist = Distance(dp, pos);
                    if (dDist < HitRadius && dDist < bestDist)
                    {
                        bestDist = dDist;
                        best = new AnchorRef(AnchorKind.Velocity, ev, -1);
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// D520 seventh amendment: the channel of the drawn voice whose diamond is nearest
        /// <paramref name="pos"/> on the plot; −1 when no voice is drawn.
        /// </summary>
        private int NearestPlottedVoice(Point pos)
        {
            double pixelsPerQuarter = Math.Max(0.0001, PixelsPerUnit);
            double cpq = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            double h = PlotCanvas.ActualHeight > 0 ? PlotCanvas.ActualHeight : BaseContentHeight;
            int best = -1;
            double bestDist = double.MaxValue;
            var plotted = PlottedChannelIndices();
            foreach (var channel in VoiceChannelIndices())
            {
                if (!plotted.Contains(channel)) continue;
                foreach (var ev in NotesOfChannel(channel))
                {
                    var dp = new Point(ev.AbsoluteStartTime / cpq * pixelsPerQuarter, VelToY(EffectiveVelocityOf(ev), h));
                    double dist = Distance(dp, pos);
                    if (dist < bestDist) { bestDist = dist; best = channel; }
                }
            }
            return best;
        }

        private static double Distance(Point a, Point b)
        {
            double dx = a.X - b.X, dy = a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
