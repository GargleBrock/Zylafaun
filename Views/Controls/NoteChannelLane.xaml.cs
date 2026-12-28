using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.ViewModels;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views.Controls
{
    public partial class NoteChannelLane : UserControl, ITimelineChannel
    {
        private const int TotalMidiNotes = 88;
        private const int LowestMidiNote = 21;
        private const double NoteHeight = 32;
        private const double VerticalZoomFactorPerNotch = 1.10;
        private const double MinVerticalRowHeight = 4.0;

        private readonly Dictionary<int, SolidColorBrush> _channelFillCache = new();
        private readonly Dictionary<int, SolidColorBrush> _channelStrokeCache = new();

        // ── Highlight and asset-mode colors (2026-08-07, his ruling) ──────────────
        // The highlight is WHITE. A selected note goes solid white; a selected rest or
        // artifact keeps its vertical-bar pattern and turns that pattern's BLACK part
        // white, so it still reads as a rest or an artifact while showing selection.
        // Asset-mode notes, which used to be drawn white themselves, moved to a
        // channel color so the two can no longer be confused — see NoteChannelColors.

        /// <summary>White, the selection highlight. Frozen; one instance for every rect.</summary>
        private static readonly SolidColorBrush HighlightBrush = CreateFrozen(NoteChannelColors.HighlightColor);

        /// <summary>The grey border an asset-mode note carries, whatever its fill.</summary>
        private static readonly SolidColorBrush AssetModeStrokeBrush = CreateFrozen(NoteChannelColors.AssetModeNoteStroke);

        /// <summary>
        /// The asset-mode note fill, re-made whenever the user changes it in
        /// Settings ▸ Asset Mode Note Colour rather than cached once, so a color
        /// change reaches the next render without a restart.
        /// </summary>
        private static SolidColorBrush AssetModeFillBrush => CreateFrozen(NoteChannelColors.AssetModeNoteFill);

        private static SolidColorBrush CreateFrozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        // ── The two lane-delineating lines (his order 2026-09-04) ─────────────────
        // The note lanes carry NO horizontal boundary lines except two: the line
        // between B and C and the line between E and F — the two places where white
        // lanes are adjacent, which the lane fills alone cannot separate. Each line's
        // brightness is a Settings slider, and a third slider governs how much the
        // lines dim as the lanes get shorter. Statics, loaded from SharedSettings at
        // startup and written by the Settings dialog on OK, so every lane draws with
        // the same values without per-lane plumbing (the AssetModeNoteFill pattern).

        /// <summary>Brightness of the B/C boundary line, percent of white (0-100).</summary>
        public static double BCBoundaryLineBrightnessPercent { get; set; } = 78.0;

        /// <summary>Brightness of the E/F boundary line, percent of white (0-100).</summary>
        public static double EFBoundaryLineBrightnessPercent { get; set; } = 78.0;

        /// <summary>
        /// How much the two boundary lines dim as the lanes get shorter, percent
        /// (0-100). 0: the lines keep their set brightness at every lane height.
        /// 100: the lines fade to invisible at the minimum lane height. The value is
        /// the fraction of the set brightness lost at minimum height; between the
        /// minimum and full height the loss eases off on the same curve the lines
        /// have always used. 55 reproduces the dimming the lines had before the
        /// sliders existed.
        /// </summary>
        public static double BoundaryLineShortLaneDimmingPercent { get; set; } = 55.0;

        /// <summary>
        /// How faint a channel's notes draw here while a solo is running and that
        /// channel is outside it (D183). 1.0 is fully opaque, 0.0 invisible: the
        /// point is that the soloed channel reads as the prominent one while the
        /// others stay legible and stay editable. Tuning knob — one number, one
        /// place; raise it to make the unsoloed channels plainer, lower it to make
        /// the soloed channel stand out harder.
        /// </summary>
        private const double UnsoloedChannelOpacity = 0.25;

        // The channel metadata objects this lane is listening to for IsSolo changes,
        // so soloing in the Velocity Lane's bar repaints these notes. Held so they
        // can be unsubscribed when the composition changes or the lane goes away.
        private readonly List<ChannelMetadata> _soloWatchedMetadata = new();

        // Drag state
        private bool _isDragging;
        private Rectangle? _dragRect;
        // ISS-159: the dragged event is a ZyNote OR a ZyChord — a chord is a sibling
        // ChannelEvent, not a kind of note, and it is dragged as one whole thing.
        private ChannelEvent? _dragEvent;
        private Point _dragStart;
        private double _origTop;
        private double _origLeft;
        private ulong _origStartChronons;
        private int _origMidi;
        private Brush? _origStroke;
        private double _origStrokeThickness;

        // Group drag (multi-selection): captured at MouseDown when the dragged note
        // is part of a multi-selection. Maps each selected event to its starting
        // (chronon position, pixel left, pixel top, live rect). The dragged note is
        // always included. Empty when only a single note is being dragged.
        private readonly Dictionary<ChannelEvent, (ulong origAbsStart, double origLeftPx, double origTopPx, Rectangle? rect)>
            _groupDragOrigins = new();

        // ISS-159: a chord is drawn as one rectangle per contained note, every one of
        // them tagged with the CHORD. Dragging one has to move the whole stack, so the
        // stack's rectangles and their starting positions are captured at mouse-down.
        // Each entry carries the pitch that rectangle stands at, so a vertical drag can
        // put every notehead at its own target. Empty while dragging anything else.
        private readonly List<(Rectangle rect, double origLeftPx, double origTopPx, int midi)>
            _chordDragRects = new();

        // D178: a double-click (D460 first amendment; Shift-click until 2026-11-07) on a
        // chord notehead selects that ONE tone inside the chord;
        // the chord's other tones are frozen. The selected tone drags VERTICALLY only —
        // one tone moving in time would break the chord's simultaneity — and may not land
        // on a pitch the chord already holds; Delete removes it from the chord. Null when
        // no single tone is selected, which is the normal state.
        private (ZyChord Chord, ZyNote Tone)? _selectedChordTone;

        // The tone drag in flight (D178): the one rectangle being moved, its starting
        // top, and the pitch it stood at. Pending until the pointer moves far enough to
        // be a drag rather than a click, like the note drag above.
        private Rectangle? _toneDragRect;
        private bool _toneDragPending;
        private bool _toneDragging;
        private Point _toneDragStart;
        private double _toneOrigTop;
        private int _toneOrigPitch;

        // Hardcoded snap-to-sixteenths for time drags, regardless of vm.SnapToGridDivision.
        private const ulong DragSnapChronons = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;

        // MIDI preview via SoundfontPlayer (wired from parent)
        public SoundfontPlayer? PreviewPlayer { get; set; }

        /// <summary>
        /// The sounding channel a preview note of <paramref name="channel"/> is sent on
        /// (D281 fourth amendment): in a composition, the staff's MIDI number less one, so
        /// a previewed note sounds where playback sounds it; in an asset or the input
        /// workspace, whose channels are 0 to 15, the channel itself. A staff that has no
        /// MIDI number previews on channel 0.
        /// </summary>
        private int PreviewSoundingChannel(int channel)
        {
            var vm = GetPianoRollViewModel();
            bool workspaceSurface = vm?.IsAssetMode == true || vm?.IsInputMode == true;
            int sounding = Zylafaun.Services.Midi.StaffMidiNumbers.SoundingChannelOf(
                workspaceSurface ? null : Composition, channel);
            return Math.Max(0, sounding);
        }

        // The pitch of the note a press or a drag has sounding, and what sounds it, on the
        // outputs playback uses (D585 second amendment); made at the press, discarded at the end.
        private int? _previewPitch;
        private Services.Playback.AuditionSound? _previewSound;

        private Services.Playback.AuditionSound NewPreviewSound()
        {
            var vm = GetPianoRollViewModel();
            bool workspaceSurface = vm?.IsAssetMode == true || vm?.IsInputMode == true;
            return Services.Playback.AuditionSound.OnOutputsInEffect(
                vm?.Composition ?? Composition, workspaceSurface ? null : Composition, PreviewPlayer,
                unnumberedStaffSoundsOn: 0);
        }

        /// <summary>Sounds the pressed or dragged event at <paramref name="pitch"/>, in place of what the press had sounding.</summary>
        private void SoundPreviewPitch(ChannelEvent pressed, int pitch, int velocity)
        {
            _previewPitch = pitch;
            try
            {
                _previewSound ??= NewPreviewSound();
                _previewSound.Silence();
                _previewSound.Strike(pressed.Channel, pitch, velocity, unchecked((long)pressed.AbsoluteStartTime));
            }
            catch { }
        }

        /// <summary>Ends the note a press or a drag has sounding; does nothing when there is none.</summary>
        private void EndPreviewPitch()
        {
            _previewPitch = null;
            try { _previewSound?.Silence(); } catch { }
            _previewSound = null;
        }

        /// <summary>
        /// The velocity a note actually sounds at (D104: velocity is note data) —
        /// <see cref="ZyNote.EffectiveVelocity"/>, i.e. Velocity plus the
        /// interpreter's SemiologicalOffset. Click/scrub previews and the Event
        /// Properties dialog use this so they match the velocity lane and playback.
        /// </summary>
        private static int EffectiveVelocity(ZyNote note) => note.EffectiveVelocity;

        // Selection state (persistent by model)
        private readonly List<Rectangle> _selectedRects = new(); // current cycle visual rects
        // Persistent selected event models (notes, rests, artifacts, etc.). D561: a set that
        // says when it changes, so the Notation shows the roll's whole selection.
        private readonly SelectedEventSet _selectedEvents = new();
        private Point _clickStart;
        private bool _pendingDrag; // differentiate click vs drag
        private int _dragInitialPitch;

        // D142: the pitch context governing the drag in progress, resolved once at
        // mouse-down — from the earliest selected note for a group (the
        // earliest-note rule), from the pressed note otherwise. Null with a
        // reason when the governing declaration is broken explicit data; the
        // release then refuses the whole gesture with a message box.
        private PitchContext? _dragPitchContext;
        private string? _dragContextBrokenReason;
        // The group members' current pitches at drag start, for range clamping.
        private readonly List<int> _groupDragPitches = new();

        // D219: a selection may span several channels, and two channels can be
        // governed by two different pitch declarations — a key-signature marker on
        // one, a modal melody resource on the other. One context resolved from the
        // earliest note would then transpose the second channel by the wrong rule, so
        // each channel the drag touches carries its own resolved context here, keyed
        // by channel index. _dragPitchContext above remains the PRESSED note's
        // channel's context: it is what the live drag DRAWS with, because the drag has
        // one vertical distance and the pressed rectangle is the one following the
        // pointer. Each channel converts that same vertical distance into its own
        // delta at commit — semitones under a chromatic context, scale degrees under
        // a modal one, counted in that channel's own scale.
        private readonly Dictionary<int, PitchContext> _dragChannelContexts = new();
        // Each touched channel's dragged pitches at drag start, for per-channel range
        // clamping. A channel whose delta clamps to zero does not move; the others do.
        private readonly Dictionary<int, List<int>> _dragChannelPitches = new();

        // D219: true when Ctrl was held at mouse-down, which makes the drag a COPY —
        // the dragged events stay where they are and fresh copies of them are written
        // at the drop. False is the ordinary move.
        private bool _dragIsCopy;

        // Box selection (marquee)
        private bool _isBoxSelecting;
        private Point _boxSelectStart;
        private Rectangle? _selectionBox;

        /// <summary>True if this lane currently has one or more selected events.</summary>
        public bool HasSelection => _selectedEvents.Count > 0;

        /// <summary>Clears the current selection, if any. Public so parent views can route Esc here.</summary>
        public void ClearSelectionPublic() => ClearSelection();

        // Walk the visual tree to find an ancestor of the requested type. Used to
        // reach the owning PianoRollView from inside a lane without coupling the
        // lane to a specific parent layout.
        private static T? FindAncestor<T>(DependencyObject? start) where T : DependencyObject
        {
            var cur = start;
            while (cur != null)
            {
                if (cur is T typed) return typed;
                cur = VisualTreeHelper.GetParent(cur);
            }
            return null;
        }

        // Hover preview debounce
        private ZyNote? _lastHoverNote;
        private DateTime _lastHoverTime;

        /// <summary>
        /// How far above or below a note the pointer may sit and still raise that note's
        /// hover info label, counted in note lanes from the note's row CENTRE (ruling
        /// D266, 2026-08-29). 1.5 lanes is his rule — "one note lane width of detection
        /// on either side of the note being approached by the pointer" — namely the half
        /// of the note's own lane the pointer must cross to leave it, plus the ONE lane
        /// immediately beyond. It was 2.0, which reached one and a half lanes past the
        /// note on each side and raised a label for a note the pointer was plainly not
        /// approaching. A named knob per his standing order on hard-coded numbers.
        /// </summary>
        private const double HoverDetectionLanesFromRowCenter = 1.5;

        // Shift-pinned hover label stack: while Shift is held over a stack of
        // co-occupying events (notes, and since his order of 2026-10-17 rests
        // too), the label freezes in place and its entries become clickable, so
        // the pointer can travel onto them (the label sits above the event with
        // a gap; without the pin, crossing that gap recomputes the hover target
        // and the label vanishes). Clicking an entry SELECTS that event, so the
        // open Event Data dialog follows it (D372, 2026-10-17), and makes it the
        // stack's new top. _pinnedStackEntries holds the entries as displayed,
        // topmost first.
        private bool _hoverStackPinned;
        private List<(ChannelEvent Event, Rectangle Rect)>? _pinnedStackEntries;

        // Modeless event properties dialog
        private EventPropertiesDialog? _openEventDialog;

        // D354: the undo scope of the edit the Event Data dialog is making, and the
        // identity of the event the dialog shows, so an undo can point it back at the
        // restored object.
        private UndoableEdit? _dialogEdit;
        private ChannelEvent? _dialogEvent;   // the event the open dialog shows; found again after a restore by sameness
        private List<ChannelEvent>? _dialogGroup;   // D452: the events the open dialog shows together, or null
        private List<(ChannelEvent Old, ChannelEvent New)>? _dialogKindChanges;   // D452: the last kind change made from the dialog
        private bool _dialogFollowsSelection;   // D452 second amendment: the dialog shows a group, or nothing after one
        private string? _dialogGroupSignature;   // D452 second amendment: what the group view last showed
        private int _dialogEventChannel = -1;

        // Timed quarter-note preview: the notes sounding now, each turned off when the timer
        // runs out or the next preview begins (several when a selection is transposed).
        private DispatcherTimer? _previewOffTimer;
        private readonly List<(int Channel, int Pitch)> _timedPreviewNotes = new();
        private Services.Playback.AuditionSound? _timedPreviewSound;

        /// <summary>The notes the timed preview holds sounding now; read by tests.</summary>
        internal IReadOnlyList<(int Channel, int Pitch)> TimedPreviewNotes => _timedPreviewNotes;

        /// <summary>The outer canvas's width as the markup sets it; the empty roll (D420) narrows it to the window and a lane with content keeps this.</summary>
        private readonly double _noteCanvasStandingWidth;

        public NoteChannelLane()
        {
            InitializeComponent();
            _selectedEvents.Changed += AnnounceSelectionChange;   // D561
            _noteCanvasStandingWidth = NoteCanvas.Width;
            Loaded += (_, __) =>
            {
                // Asked for, not drawn at once: the host that put this lane on the roll
                // draws it itself a moment later, and that draw cancels this one; alone,
                // this draw stands (2026-10-14).
                ScheduleRender();
                // Attach click handlers after XAML is loaded
                AttachClickHandlers();
            };
            // No draw on SizeChanged (2026-10-14): nothing drawn reads the lane's own
            // size, and the lane's size changes at every draw (the canvases are sized in
            // it), at every zoom and at every frame of the open/close roll — each of
            // which drew the whole lane a second time.
            Loaded += (_, __) => AttachRecordIndicator();
            Unloaded += (_, __) => DetachRecordIndicator();
            Unloaded += (_, __) =>
            {
                foreach (var meta in _soloWatchedMetadata)
                    meta.PropertyChanged -= OnChannelMetadataPropertyChanged;
                _soloWatchedMetadata.Clear();
            };
            PreviewKeyDown += NoteChannelLane_PreviewKeyDown;
            PreviewMouseWheel += NoteChannelLane_PreviewMouseWheel; // E+Wheel: per-lane vertical scaling
            Focusable = true;
        }

        // ── The recording indicator on the bottom bar (ruling D332) ──────────
        //
        // The channels chosen for MIDI recording live on the view model
        // (PianoRollViewModel.RecordArmedChannels), where the keypad's channel list
        // writes them. This bar only shows them, and follows every change.

        private PianoRollViewModel? _recordIndicatorViewModel;
        private ScrollViewer? _recordIndicatorScroller;

        private static readonly Brush RecordIndicatorIdleBrush = FrozenBrush(Color.FromRgb(0xD0, 0xD0, 0xD0));
        private static readonly Brush RecordIndicatorLiveBrush = FrozenBrush(Color.FromRgb(0xFF, 0x30, 0x30));

        private static Brush FrozenBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private void AttachRecordIndicator()
        {
            DetachRecordIndicator();

            _recordIndicatorViewModel = GetPianoRollViewModel();
            if (_recordIndicatorViewModel != null)
                _recordIndicatorViewModel.PropertyChanged += OnRecordIndicatorViewModelChanged;

            // The bar is as wide as the whole timeline and slides to stay in view, so
            // "centered" means centered on what the scroller shows of it.
            DependencyObject? current = this;
            while (current != null && current is not ScrollViewer)
                current = VisualTreeHelper.GetParent(current);
            _recordIndicatorScroller = current as ScrollViewer;
            if (_recordIndicatorScroller != null)
                _recordIndicatorScroller.SizeChanged += OnRecordIndicatorScrollerSizeChanged;

            UpdateRecordIndicator();
        }

        private void DetachRecordIndicator()
        {
            if (_recordIndicatorViewModel != null)
                _recordIndicatorViewModel.PropertyChanged -= OnRecordIndicatorViewModelChanged;
            _recordIndicatorViewModel = null;
            if (_recordIndicatorScroller != null)
                _recordIndicatorScroller.SizeChanged -= OnRecordIndicatorScrollerSizeChanged;
            _recordIndicatorScroller = null;
        }

        private void OnRecordIndicatorViewModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PianoRollViewModel.RecordArmedChannels)
                || e.PropertyName == nameof(PianoRollViewModel.IsRecordingTake)
                || e.PropertyName == nameof(PianoRollViewModel.IsInputMode))
                UpdateRecordIndicator();
        }

        private void OnRecordIndicatorScrollerSizeChanged(object sender, SizeChangedEventArgs e) => PlaceRecordIndicator();

        /// <summary>
        /// Redraws the bottom bar's recording indicator from the view model: the word
        /// "recording" — red while a take is waiting or running — and one dot per
        /// chosen channel in that channel's color. Nothing chosen shows nothing, and
        /// an asset, which has one channel, shows its one dot only during a take.
        /// </summary>
        private void UpdateRecordIndicator()
        {
            if (RecordIndicator == null) return;

            var vm = _recordIndicatorViewModel;

            // An asset has one channel and nothing to choose, so its bar shows the
            // indicator only while a take is waiting or running, with one dot in the
            // asset-mode color. A composition's bar shows its chosen channels always.
            bool asset = vm != null && vm.IsInputMode;
            var dotBrushes = new List<Brush>();
            if (asset)
            {
                if (vm!.IsRecordingTake) dotBrushes.Add(AssetModeFillBrush);
            }
            else if (vm != null)
            {
                foreach (int channel in vm.RecordArmedChannels)
                    dotBrushes.Add(FrozenBrush(NoteChannelColors.FillColor(channel)));
            }

            RecordIndicatorDots.Children.Clear();
            if (dotBrushes.Count == 0)
            {
                RecordIndicator.Visibility = Visibility.Collapsed;
                return;
            }

            foreach (var brush in dotBrushes)
            {
                RecordIndicatorDots.Children.Add(new Ellipse
                {
                    Width = 8,
                    Height = 8,
                    Margin = new Thickness(3, 0, 3, 0),
                    Fill = brush,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }

            RecordIndicatorLabel.Foreground = vm!.IsRecordingTake ? RecordIndicatorLiveBrush : RecordIndicatorIdleBrush;
            RecordIndicator.Visibility = Visibility.Visible;
            PlaceRecordIndicator();
        }

        // Centers the indicator on the visible width of the bar.
        private void PlaceRecordIndicator()
        {
            if (RecordIndicator == null || RecordIndicator.Visibility != Visibility.Visible) return;

            RecordIndicator.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double visibleWidth = _recordIndicatorScroller?.ViewportWidth ?? 0;
            if (visibleWidth <= 0) visibleWidth = ActualWidth;
            double left = Math.Max(0, (visibleWidth - RecordIndicator.DesiredSize.Width) / 2);
            RecordIndicator.Margin = new Thickness(left, 0, 0, 0);
        }

        // ── A take being played (ruling D333) ────────────────────────────────

        /// <summary>
        /// Shows the notes of a MIDI take while it is being played: one rectangle per
        /// note, where and as long as it was played, not yet quantized. Each call
        /// replaces what was shown; an empty list clears it. The notes are drawn in the
        /// color of the first of <paramref name="channels"/> this lane draws — in the
        /// asset workspace, in the asset-mode color — and a lane that draws none of
        /// those channels shows nothing. Nothing here touches the model.
        /// </summary>
        public void ShowLiveTake(IReadOnlyList<(double Start, double End, int Pitch)> notes, IReadOnlyList<int> channels)
        {
            if (LiveTakeCanvas == null) return;
            LiveTakeCanvas.Children.Clear();
            if (notes == null || notes.Count == 0) return;

            var vm = GetPianoRollViewModel();
            bool workspace = vm != null && vm.IsInputMode && vm.InputWorkspace != null;
            Brush fill;
            if (workspace)
            {
                fill = AssetModeFillBrush;
            }
            else
            {
                int drawn = -1;
                if (ChannelIndices != null && channels != null)
                    foreach (int channel in channels)
                        if (ChannelIndices.Contains(channel)) { drawn = channel; break; }
                if (drawn < 0) return;
                fill = FrozenBrush(NoteChannelColors.FillColor(drawn));
            }

            double pxPerChronon = PixelsPerUnit / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            double rowH = NoteHeight * VerticalScale;
            double height = Math.Max(2.0, rowH - 2);
            foreach (var (start, end, pitch) in notes)
            {
                if (pitch < VisiblePitchMin || pitch > VisiblePitchMax || end <= start) continue;
                var rect = new Rectangle
                {
                    Width = Math.Max(1.0, (end - start) * pxPerChronon),
                    Height = height,
                    Fill = fill,
                    Stroke = HighlightBrush,
                    StrokeThickness = 1,
                    Opacity = 0.85
                };
                Canvas.SetLeft(rect, start * pxPerChronon);
                Canvas.SetTop(rect, (VisiblePitchMax - pitch) * rowH + 1);
                LiveTakeCanvas.Children.Add(rect);
            }
        }

        private void AttachClickHandlers()
        {
            // Attach to all canvas layers so clicks work anywhere on the piano roll
            if (NoteCanvas != null)
            {
                NoteCanvas.MouseLeftButtonDown += NoteCanvas_MouseLeftButtonDown;
                NoteCanvas.MouseRightButtonDown += NoteCanvas_MouseRightButtonDown;
                NoteCanvas.MouseMove += NoteCanvas_MouseMove;
                NoteCanvas.MouseLeftButtonUp += NoteCanvas_MouseLeftButtonUp;
                NoteCanvas.MouseEnter += NoteCanvas_MouseEnter;
                NoteCanvas.MouseLeave += NoteCanvas_MouseLeave;
            }
            if (RowBackgroundCanvas != null)
            {
                RowBackgroundCanvas.MouseLeftButtonDown += NoteCanvas_MouseLeftButtonDown;
                RowBackgroundCanvas.MouseRightButtonDown += NoteCanvas_MouseRightButtonDown;
                RowBackgroundCanvas.MouseMove += NoteCanvas_MouseMove;
                RowBackgroundCanvas.MouseLeftButtonUp += NoteCanvas_MouseLeftButtonUp;
            }
            if (GridLinesCanvas != null)
            {
                GridLinesCanvas.MouseLeftButtonDown += NoteCanvas_MouseLeftButtonDown;
                GridLinesCanvas.MouseRightButtonDown += NoteCanvas_MouseRightButtonDown;
                GridLinesCanvas.MouseMove += NoteCanvas_MouseMove;
                GridLinesCanvas.MouseLeftButtonUp += NoteCanvas_MouseLeftButtonUp;
            }
            if (NotesCanvas != null)
            {
                NotesCanvas.MouseLeftButtonDown += NoteCanvas_MouseLeftButtonDown;
                NotesCanvas.MouseRightButtonDown += NoteCanvas_MouseRightButtonDown;
                NotesCanvas.MouseMove += NoteCanvas_MouseMove;
                NotesCanvas.MouseLeftButtonUp += NoteCanvas_MouseLeftButtonUp;
            }
        }

        private void NoteChannelLane_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!Keyboard.IsKeyDown(Key.E)) return;
            double notches = e.Delta / 120.0;
            double factor = notches > 0 ? VerticalZoomFactorPerNotch : (1.0 / VerticalZoomFactorPerNotch);
            double newV = _pendingVerticalScale ?? VerticalScale;
            for (int i = 0; i < Math.Abs((int)notches); i++) newV *= factor;
            double minV = MinVerticalRowHeight / NoteHeight;
            newV = Math.Max(minV, Math.Min(5.0, newV));
            e.Handled = true;
            if (Math.Abs(newV - (_pendingVerticalScale ?? VerticalScale)) <= 0.0001) return;

            // His report 2026-10-13: on a large piece each notch redrew the whole lane
            // (twice — once here, once from the property change) before the next notch
            // was read, so a spin of the wheel played back notch by notch long after the
            // hand had stopped. The notches now only move the scale wanted; ONE draw runs
            // once the wheel's waiting input has been read, at the scale it ended on.
            bool queued = _pendingVerticalScale.HasValue;
            _pendingVerticalScale = newV;
            if (queued) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_pendingVerticalScale is not double wanted) return;
                _pendingVerticalScale = null;
                VerticalScale = wanted;
                RenderContent();
            }), DispatcherPriority.Background);
        }

        private double? _pendingVerticalScale;

        #region ITimelineChannel
        public string ChannelTypeName => "Notes";

        public static readonly DependencyProperty CompositionProperty = DependencyProperty.Register(
            nameof(Composition), typeof(Composition), typeof(NoteChannelLane), new PropertyMetadata(null, OnCompositionChanged));
        public Composition? Composition { get => (Composition?)GetValue(CompositionProperty); set => SetValue(CompositionProperty, value); }
        private static void OnCompositionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not NoteChannelLane lane) return;
            lane.SubscribeSoloWatch();
            lane.ScheduleRender();
        }

        /// <summary>
        /// Listens to every channel's <see cref="ChannelMetadata.IsSolo"/> so that a
        /// solo raised anywhere — the Velocity Lane's circle buttons today, a caller
        /// with no window tomorrow — repaints these notes at their new strength
        /// (D183). Listening to the MODEL rather than to the other lane is what keeps
        /// the two lanes from having to know about each other.
        /// </summary>
        private void SubscribeSoloWatch()
        {
            foreach (var meta in _soloWatchedMetadata)
                meta.PropertyChanged -= OnChannelMetadataPropertyChanged;
            _soloWatchedMetadata.Clear();

            if (Composition == null) return;
            foreach (var meta in Composition.ChannelMetadata.Values)
            {
                meta.PropertyChanged += OnChannelMetadataPropertyChanged;
                _soloWatchedMetadata.Add(meta);
            }
        }

        private void OnChannelMetadataPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ChannelMetadata.IsSolo))
                RenderNotes();
        }

        public static readonly DependencyProperty ViewportCenterX01Property = DependencyProperty.Register(
            nameof(ViewportCenterX01), typeof(double), typeof(NoteChannelLane), new PropertyMetadata(0.5, OnViewportChanged));
        public double ViewportCenterX01 { get => (double)GetValue(ViewportCenterX01Property); set => SetValue(ViewportCenterX01Property, value); }

        public static readonly DependencyProperty PixelsPerUnitProperty = DependencyProperty.Register(
            nameof(PixelsPerUnit), typeof(double), typeof(NoteChannelLane), new PropertyMetadata(100.0, OnViewportChanged));
        public double PixelsPerUnit { get => (double)GetValue(PixelsPerUnitProperty); set => SetValue(PixelsPerUnitProperty, value); }
        private static void OnViewportChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { if (d is NoteChannelLane lane) lane.ScheduleRender(); }

        public static readonly DependencyProperty MeasurePositions01Property = DependencyProperty.Register(
            nameof(MeasurePositions01), typeof(IReadOnlyList<double>), typeof(NoteChannelLane), new PropertyMetadata(null, OnMeasuresChanged));
        public IReadOnlyList<double>? MeasurePositions01 { get => (IReadOnlyList<double>?)GetValue(MeasurePositions01Property); set => SetValue(MeasurePositions01Property, value); }
        private static void OnMeasuresChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { if (d is NoteChannelLane lane) lane.ScheduleRender(); }

        public static readonly DependencyProperty ShowMeasureLinesProperty = DependencyProperty.Register(
            nameof(ShowMeasureLines), typeof(bool), typeof(NoteChannelLane), new PropertyMetadata(true, OnShowMeasureLinesChanged));
        public bool ShowMeasureLines { get => (bool)GetValue(ShowMeasureLinesProperty); set => SetValue(ShowMeasureLinesProperty, value); }
        private static void OnShowMeasureLinesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { if (d is NoteChannelLane lane) lane.ScheduleRender(); }

        public static readonly DependencyProperty ShowBeatLinesProperty = DependencyProperty.Register(
            nameof(ShowBeatLines), typeof(bool), typeof(NoteChannelLane), new PropertyMetadata(false, OnShowBeatLinesChanged));
        public bool ShowBeatLines { get => (bool)GetValue(ShowBeatLinesProperty); set => SetValue(ShowBeatLinesProperty, value); }
        private static void OnShowBeatLinesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { if (d is NoteChannelLane lane) lane.ScheduleRender(); }

        public static readonly DependencyProperty BeatLineDurationChrononsProperty = DependencyProperty.Register(
            nameof(BeatLineDurationChronons), typeof(ulong), typeof(NoteChannelLane), new PropertyMetadata(ChrononTime.CHRONONS_PER_QUARTER_NOTE, OnBeatLineDurationChanged));
        public ulong BeatLineDurationChronons { get => (ulong)GetValue(BeatLineDurationChrononsProperty); set => SetValue(BeatLineDurationChrononsProperty, value); }
        private static void OnBeatLineDurationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { if (d is NoteChannelLane lane) lane.ScheduleRender(); }

        public static readonly DependencyProperty BeatLineOpacityProperty = DependencyProperty.Register(
            nameof(BeatLineOpacity), typeof(double), typeof(NoteChannelLane), new PropertyMetadata(0.35, OnBeatLineOpacityChanged));
        public double BeatLineOpacity { get => (double)GetValue(BeatLineOpacityProperty); set => SetValue(BeatLineOpacityProperty, value); }
        private static void OnBeatLineOpacityChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { if (d is NoteChannelLane lane) lane.ScheduleRender(); }

        public static readonly DependencyProperty ChannelIndicesProperty = DependencyProperty.Register(
            nameof(ChannelIndices), typeof(IReadOnlyList<int>), typeof(NoteChannelLane), new PropertyMetadata(null, OnChannelIndicesChanged));
        public IReadOnlyList<int>? ChannelIndices { get => (IReadOnlyList<int>?)GetValue(ChannelIndicesProperty); set => SetValue(ChannelIndicesProperty, value); }
        private static void OnChannelIndicesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { if (d is NoteChannelLane lane) lane.ScheduleRender(); }

        public static readonly DependencyProperty VerticalScaleProperty = DependencyProperty.Register(
            nameof(VerticalScale), typeof(double), typeof(NoteChannelLane), new PropertyMetadata(1.0, OnVerticalScaleChanged));
        public double VerticalScale { get => (double)GetValue(VerticalScaleProperty); set => SetValue(VerticalScaleProperty, value); }

        // Counter-scroll offset for the footer/header band so it appears
        // stationary while the lane content scrolls horizontally. The XAML
        // binds a TranslateTransform.X to this via RelativeSource, so it
        // must exist as a DP even when the host hasn't wired it (default 0
        // leaves the band undisplaced). Mirrors the same DP on
        // FunctionChannelLane.
        public static readonly DependencyProperty HorizontalHeaderOffsetProperty = DependencyProperty.Register(
            nameof(HorizontalHeaderOffset), typeof(double), typeof(NoteChannelLane), new PropertyMetadata(0.0));
        public double HorizontalHeaderOffset { get => (double)GetValue(HorizontalHeaderOffsetProperty); set => SetValue(HorizontalHeaderOffsetProperty, value); }
        private static void OnVerticalScaleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is NoteChannelLane lane)
            {
                lane.ScheduleRender();
            }
        }

        /// <summary>
        /// His order 2026-10-14: past the zoom at which the shortest note is four pixels
        /// wide, the roll is a map — "no longer draw notes in bars. Just draw arbitrary
        /// measure-long notes for each channel that has events in that measure." The
        /// view sets this from its zoom. The lane then draws one block per measure per
        /// channel, from the measure's start to its end and from the channel's lowest
        /// note in it to its highest, as ONE shape per channel that takes no clicks: at
        /// that zoom the roll is for looking and finding one's place (his answer the
        /// same day).
        /// </summary>
        public static readonly DependencyProperty OverviewModeProperty = DependencyProperty.Register(
            nameof(OverviewMode), typeof(bool), typeof(NoteChannelLane), new PropertyMetadata(false, OnViewportChanged));
        public bool OverviewMode { get => (bool)GetValue(OverviewModeProperty); set => SetValue(OverviewModeProperty, value); }

        /// <summary>Lowest visible MIDI note (inclusive). Default = LowestMidiNote (21).</summary>
        public static readonly DependencyProperty VisiblePitchMinProperty = DependencyProperty.Register(
            nameof(VisiblePitchMin), typeof(int), typeof(NoteChannelLane), new PropertyMetadata(LowestMidiNote, OnVisiblePitchRangeChanged));
        public int VisiblePitchMin { get => (int)GetValue(VisiblePitchMinProperty); set => SetValue(VisiblePitchMinProperty, value); }

        /// <summary>Highest visible MIDI note (inclusive). Default = LowestMidiNote + TotalMidiNotes - 1 (108).</summary>
        public static readonly DependencyProperty VisiblePitchMaxProperty = DependencyProperty.Register(
            nameof(VisiblePitchMax), typeof(int), typeof(NoteChannelLane), new PropertyMetadata(LowestMidiNote + TotalMidiNotes - 1, OnVisiblePitchRangeChanged));
        public int VisiblePitchMax { get => (int)GetValue(VisiblePitchMaxProperty); set => SetValue(VisiblePitchMaxProperty, value); }

        private static void OnVisiblePitchRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is NoteChannelLane lane) lane.ScheduleRender();
        }

        /// <summary>Number of visible pitch rows based on current VisiblePitchMin/Max.</summary>
        private int VisiblePitchCount => VisiblePitchMax - VisiblePitchMin + 1;

        public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
            nameof(IsOpen), typeof(bool), typeof(NoteChannelLane), new PropertyMetadata(true, OnIsOpenChanged));
        public bool IsOpen { get => (bool)GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }

        // Inherited attached property gating the on-hover note-info label. Set once
        // on a piano-roll ancestor (bound to the αⁿₓ toggle) and every NoteChannelLane
        // descendant — current or created later — inherits the value. Default false:
        // the label only appears when the toggle is switched on. When off, hover
        // detection is skipped entirely.
        public static readonly DependencyProperty HoverNoteInfoEnabledProperty =
            DependencyProperty.RegisterAttached(
                "HoverNoteInfoEnabled",
                typeof(bool),
                typeof(NoteChannelLane),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));
        public static void SetHoverNoteInfoEnabled(DependencyObject element, bool value)
            => element.SetValue(HoverNoteInfoEnabledProperty, value);
        public static bool GetHoverNoteInfoEnabled(DependencyObject element)
            => (bool)element.GetValue(HoverNoteInfoEnabledProperty);
        /// <summary>The whole footer bar toggles open/closed, not only the chevron
        /// button (clicks on the button itself never bubble here).</summary>
        private void HeaderBar_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
            => IsOpen = !IsOpen;

        private static void OnIsOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is NoteChannelLane lane)
            {
                var rd = lane.FindName("ContentRowDef") as RowDefinition;
                if ((bool)e.NewValue)
                {
                    lane.NoteCanvas.Visibility = Visibility.Visible;
                    lane.ScheduleRender();
                    if (rd != null)
                    {
                        double target = double.IsNaN(lane.NoteCanvas.Height)
                            ? lane.NoteCanvas.ActualHeight : lane.NoteCanvas.Height;
                        LaneRoll.Open(rd, target);
                    }
                }
                else if (rd != null)
                {
                    // Roll closed; hide the canvas only after the roll completes.
                    LaneRoll.Close(rd, () => lane.NoteCanvas.Visibility = Visibility.Collapsed);
                }
                else
                {
                    lane.NoteCanvas.Visibility = Visibility.Collapsed;
                }
                // let shared style `HeaderOpenCloseToggle` handle glyphs
            }
        }
        #endregion

        #region Rendering
        // ── Coalesced drawing (his report 2026-10-11: a 13,000-note movement dropped on
        // the roll took "forever" to appear). Every lane property used to redraw the whole
        // lane the moment it was set, and a load sets five or six in a row on each lane.
        // A property change now only ASKS for a draw, and one draw runs when the
        // dispatcher next reaches the render pass; an explicit RenderContent() still
        // draws at once and cancels any draw waiting. The two counters are diagnostics
        // the main window reads after a load.
        private bool _renderQueued;
        internal static int RenderCount;
        internal static long RenderMilliseconds;

        private void ScheduleRender()
        {
            if (_renderQueued) return;
            _renderQueued = true;
            // Background, below input (2026-10-14): a load and a zoom both set lane
            // properties and then draw explicitly at a higher priority, and that explicit
            // draw cancels this one instead of being doubled by it.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_renderQueued) return;
                RenderContent();
            }), DispatcherPriority.Background);
        }

        /// <summary>
        /// On the map (OverviewMode) only measure 1 and every tenth measure keep a bar
        /// line and a number (his order 2026-10-14: "show for only every 10th measure").
        /// </summary>
        internal static bool IsOverviewMeasureNumber(int measureNumber)
            => measureNumber == 1 || measureNumber % 10 == 0;

        /// <summary>
        /// On the map a bar line stands at every measure once a measure is wider than
        /// this (his order 2026-10-14: "start drawing bar lines, though not bar numbers,
        /// once each bar gets wider than 20 pixels"); narrower, only at the numbered ones.
        /// </summary>
        internal const double OverviewBarLineMinimumWidthPx = 20.0;

        internal static bool IsOverviewBarLineDrawn(int measureNumber, double barWidthPx)
            => barWidthPx > OverviewBarLineMinimumWidthPx || IsOverviewMeasureNumber(measureNumber);

        // ── Drawing only what is near the screen (his report 2026-10-13: on a 13,000-note
        // movement the W and E wheel zooms answered so slowly as to be unusable). Every
        // draw used to build a rectangle for every event of the piece, and a draw follows
        // every zoom, every edit and every click that selects. A draw now builds only the
        // events lying within one screen-width either side of what the scroller shows, and
        // the lane draws again when scrolling comes near the edge of what it built. The
        // model is untouched: selection, the marquee and every edit work on the events,
        // not on the rectangles.
        private ScrollViewer? _drawWindowScroller;
        private double _drawnLeft = double.NegativeInfinity;
        private double _drawnRight = double.PositiveInfinity;
        private System.Windows.Threading.DispatcherTimer? _drawWindowRetry;

        /// <summary>
        /// The span of the notes canvas the scroller now shows, in canvas pixels, or null
        /// when the lane is not inside a scroller that has been laid out.
        /// </summary>
        private (double Left, double Right)? VisibleCanvasSpan()
        {
            if (NotesCanvas == null || !IsLoaded) return null;

            var scroller = DrawWindowScroller();
            if (scroller == null || scroller.ViewportWidth <= 0) return null;
            try
            {
                double originInViewport = NotesCanvas.TransformToAncestor(scroller).Transform(new Point(0, 0)).X;
                return (-originInViewport, -originInViewport + scroller.ViewportWidth);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>The scroller the lane stands in (found once, and again if the lane has moved), or null before it is in one.</summary>
        private ScrollViewer? DrawWindowScroller()
        {
            if (!IsLoaded) return null;
            if (_drawWindowScroller == null || !_drawWindowScroller.IsAncestorOf(this))
            {
                if (_drawWindowScroller != null)
                    _drawWindowScroller.ScrollChanged -= DrawWindowScroller_ScrollChanged;
                DependencyObject? current = this;
                while (current != null && current is not ScrollViewer)
                    current = VisualTreeHelper.GetParent(current);
                _drawWindowScroller = current as ScrollViewer;
                if (_drawWindowScroller != null)
                    _drawWindowScroller.ScrollChanged += DrawWindowScroller_ScrollChanged;
            }
            return _drawWindowScroller;
        }

        /// <summary>True when the lane has neither a composition nor an asset's workspace behind it: the empty roll of D420.</summary>
        private bool IsEmptyRoll
        {
            get
            {
                if (Composition != null) return false;
                var vm = GetPianoRollViewModel();
                return !(vm != null && vm.IsInputMode && vm.InputWorkspace != null);
            }
        }

        /// <summary>Sets the span the draw now beginning will build.</summary>
        private void SetDrawWindow()
        {
            if (VisibleCanvasSpan() is not { } visible)
            {
                _drawnLeft = double.NegativeInfinity;
                _drawnRight = double.PositiveInfinity;
                return;
            }
            double margin = visible.Right - visible.Left;
            _drawnLeft = visible.Left - margin;
            _drawnRight = visible.Right + margin;
        }

        /// <summary>True when a rectangle at <paramref name="x"/> of width <paramref name="w"/> lies outside the span being built.</summary>
        private bool OutsideDrawWindow(double x, double w) => x + w < _drawnLeft || x > _drawnRight;

        private void DrawWindowScroller_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (!IsLoaded)
            {
                if (_drawWindowScroller != null)
                    _drawWindowScroller.ScrollChanged -= DrawWindowScroller_ScrollChanged;
                _drawWindowScroller = null;
                return;
            }
            if (e.HorizontalChange == 0 && e.ViewportWidthChange == 0 && e.ExtentWidthChange == 0) return;
            // D420: the empty roll follows the window's width.
            if (e.ViewportWidthChange != 0 && IsEmptyRoll) { ScheduleRender(); return; }
            RedrawIfScrolledNearEdge();
        }

        /// <summary>
        /// Draws again when what the scroller shows has come within a quarter of a
        /// screen-width of the edge of what was built. While a pointer gesture is under
        /// way in this lane the draw waits — a draw replaces every rectangle, the one
        /// being dragged among them — and is tried again shortly. Called on the scroller's
        /// ScrollChanged and, while playback slides the content by a transform (which
        /// raises no ScrollChanged), on each playback frame by the channel-set host.
        /// </summary>
        internal void RedrawIfScrolledNearEdge()
        {
            if (!IsOpen || VisibleCanvasSpan() is not { } visible) return;
            double slack = (visible.Right - visible.Left) * 0.25;
            double canvasWidth = NotesCanvas.Width;
            bool nearLeft = visible.Left - slack < _drawnLeft && _drawnLeft > 0;
            bool nearRight = visible.Right + slack > _drawnRight
                             && (double.IsNaN(canvasWidth) || _drawnRight < canvasWidth);
            if (!nearLeft && !nearRight)
            {
                _drawWindowRetry?.Stop();
                return;
            }

            // D384 seventh amendment: a held copy box is drawn again with the lane and takes
            // the mouse back at once, so its drag does not hold the draw off — the roll
            // scrolls under it, and what scrolls into view must be drawn.
            bool gestureInLane = !IsDraggingCopyBox && (
                (Mouse.Captured is DependencyObject captured && captured is Visual && IsAncestorOf(captured))
                || (Mouse.LeftButton == MouseButtonState.Pressed && NotesCanvas.IsMouseOver));
            if (gestureInLane)
            {
                _drawWindowRetry ??= CreateDrawWindowRetry();
                _drawWindowRetry.Start();
                return;
            }

            _drawWindowRetry?.Stop();
            ScheduleRender();
        }

        private System.Windows.Threading.DispatcherTimer CreateDrawWindowRetry()
        {
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = System.TimeSpan.FromMilliseconds(200) };
            timer.Tick += (_, __) =>
            {
                if (!IsLoaded) { timer.Stop(); return; }
                RedrawIfScrolledNearEdge();
            };
            return timer;
        }

        public void RenderContent()
        {
            _renderQueued = false;
            // D452 second amendment: before any early return below, so the Event Data
            // window follows the selection even when nothing is drawn.
            ReconcileEventDialogWithSelection();
            if (!IsOpen) return;
            var drawClock = System.Diagnostics.Stopwatch.StartNew();
            UpdateCanvasWidth();
            UpdateCanvasHeight();
            // Before the lane is in a window there is no screen to draw near, and the
            // Loaded draw follows: sizing the canvases is all that is done (2026-10-14).
            if (!IsLoaded) return;
            // D381: an undo or a redo replaces the chord in edit with a copy; the mode ends.
            if (_editChord is { } editing && !ChordInEditStillStands(editing))
            {
                _editChord = null;
                SetSelectedChordTone(null);
                var editVm = GetPianoRollViewModel();
                if (editVm != null && ReferenceEquals(editVm.ChordInEdit, editing)) editVm.SetChordInEdit(null);
            }
            DrawPitchRowBackgrounds();
            RenderNotes();
            DrawGridLines(); // Draw grid lines LAST so they appear on top
            ApplyMarkerFocusDim();
            DrawCopyBox();   // D384
            RenderCount++;
            RenderMilliseconds += drawClock.ElapsedMilliseconds;

            // His report 2026-12-07: the playback scroll "often jerks at points where
            // numerous voices make new attacks". A full draw during playback holds the frame;
            // a slow one is named in the Inspector beside the playback summary, so a jerk can
            // be laid against what took the time.
            if (drawClock.ElapsedMilliseconds >= 8 && GetPianoRollViewModel()?.IsPlaying == true)
            {
                try
                {
                    Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("PlaybackPerf",
                        $"NoteLaneRedraw {drawClock.ElapsedMilliseconds} ms, {NotesCanvas?.Children.Count ?? 0} shapes, " +
                        $"{ChannelIndices?.Count ?? 0} voice(s)");
                }
                catch { }
            }
        }
        private void UpdateCanvasWidth()
        {
            var vm = GetPianoRollViewModel();

            double contentWidth;

            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
            {
                // Workspace mode: convert total chronon duration to pixels using the chronon-based formula
                ulong endChronons = vm.InputWorkspace.TotalDurationChronons;
                contentWidth = Math.Max(1.0, vm.InputWorkspace.ChrononToPixel(endChronons, Math.Max(0.0001, PixelsPerUnit), vm.InputWorkspace.TicksPerQuarterNote));
            }
            else if (Composition != null)
            {
                // Composition mode: convert chronons to pixels using chronon-based formula
                ulong endChronons = Composition.Measures.LastOrDefault()?.EndTime ?? 0UL;
                double pxPerChronon = Math.Max(0.0001, PixelsPerUnit) / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                contentWidth = Math.Max(1.0, endChronons * pxPerChronon);
            }
            else
            {
                // D420: the empty roll (no piece, no asset) is as wide as the window, the
                // lane itself included, so the roll has no room to scroll sideways: a
                // sideways scroll left over from an asset had the rows stop short of the
                // window's right side (his report 2026-10-31).
                double viewportWidth = DrawWindowScroller()?.ViewportWidth ?? 0;
                if (viewportWidth <= 0) return;
                contentWidth = viewportWidth;
                if (NoteCanvas != null) NoteCanvas.Width = contentWidth;
            }
            if (NoteCanvas != null && !IsEmptyRoll && NoteCanvas.Width != _noteCanvasStandingWidth)
                NoteCanvas.Width = _noteCanvasStandingWidth;
            if (NotesCanvas != null) NotesCanvas.Width = contentWidth;
            if (RowBackgroundCanvas != null) RowBackgroundCanvas.Width = contentWidth;
            if (GridLinesCanvas != null) GridLinesCanvas.Width = contentWidth;
            if (PitchOverlayCanvas != null) PitchOverlayCanvas.Width = contentWidth;
        }
        private void UpdateCanvasHeight()
        {
            double rowH = NoteHeight * VerticalScale;
            double total = VisiblePitchCount * rowH;
            if (NoteCanvas != null) NoteCanvas.Height = total;
            if (RowBackgroundCanvas != null) RowBackgroundCanvas.Height = total;
            if (GridLinesCanvas != null) GridLinesCanvas.Height = total;
            if (NotesCanvas != null) NotesCanvas.Height = total;
            if (PitchOverlayCanvas != null) PitchOverlayCanvas.Height = total;
        }
        private void DrawPitchRowBackgrounds()
        {
            RowBackgroundCanvas.Children.Clear();
            double rowH = NoteHeight * VerticalScale;

            // First, draw all background rectangles
            for (int i = 0; i < VisiblePitchCount; i++)
            {
                int midi = VisiblePitchMax - i;
                bool isBlack = new[] { false, true, false, true, false, false, true, false, true, false, true, false }[midi % 12];
                var rect = new Rectangle
                {
                    Width = NotesCanvas.Width,
                    Height = rowH,
                    Fill = isBlack ? BlackKeyRowBrush : WhiteKeyRowBrush
                };
                Canvas.SetLeft(rect, 0);
                Canvas.SetTop(rect, i * rowH);
                Panel.SetZIndex(rect, 0);
                RowBackgroundCanvas.Children.Add(rect);
            }

            // The two delineating lines: B/C and E/F, the white-white lane boundaries.
            // Brightness comes from the two Settings sliders; the third slider dims
            // both lines as the lanes get shorter (all three on the statics above).
            double minV = MinVerticalRowHeight / NoteHeight;
            double v = Math.Max(minV, VerticalScale);
            double t = Math.Pow(Math.Clamp((v - minV) / Math.Max(0.000001, 1.0 - minV), 0.0, 1.0), 0.6);
            double dim = Math.Clamp(BoundaryLineShortLaneDimmingPercent, 0.0, 100.0) / 100.0;
            double heightFactor = (1.0 - dim) + dim * t;

            for (int i = 1; i < VisiblePitchCount; i++)
            {
                int upperPitch = GetPitchClassForRow(i - 1);
                int lowerPitch = GetPitchClassForRow(i);
                bool isBCBoundary = upperPitch == 0 && lowerPitch == 11;
                bool isEFBoundary = upperPitch == 5 && lowerPitch == 4;
                if (!isBCBoundary && !isEFBoundary) continue;

                double brightnessPercent = isBCBoundary ? BCBoundaryLineBrightnessPercent : EFBoundaryLineBrightnessPercent;
                byte level = (byte)Math.Clamp(
                    (int)Math.Round(255.0 * Math.Clamp(brightnessPercent, 0.0, 100.0) / 100.0 * heightFactor), 0, 255);
                var line = new Line
                {
                    X1 = 0,
                    X2 = NotesCanvas.Width,
                    Y1 = Math.Round(i * rowH) + 0.5, // align to the pixel grid for a crisp 1px line
                    Y2 = Math.Round(i * rowH) + 0.5,
                    Stroke = new SolidColorBrush(Color.FromRgb(level, level, level)),
                    StrokeThickness = 1.0,
                    SnapsToDevicePixels = true
                };
                line.SetValue(RenderOptions.EdgeModeProperty, EdgeMode.Aliased);
                Panel.SetZIndex(line, 1);
                RowBackgroundCanvas.Children.Add(line);
            }
        }

        private int GetPitchClassForRow(int rowIndex)
        {
            int midi = VisiblePitchMax - rowIndex;
            return ((midi % 12) + 12) % 12;
        }

        // Frozen once: a background rectangle per pitch row is drawn on every lane on
        // every draw, and a brush per rectangle was a needless allocation each time.
        private static readonly Brush BlackKeyRowBrush = FrozenBrush(Color.FromRgb(0, 0, 0));
        private static readonly Brush WhiteKeyRowBrush = FrozenBrush(Color.FromRgb(52, 52, 52));
        private static readonly Brush MeasureLineBrush = FrozenBrush(Color.FromRgb(255, 255, 255));

        /// <summary>
        /// D551: the bar line where a section or subsection of the sketch begins (a
        /// <see cref="ZySectionStart"/>) is drawn in this blue, the sky blue of the meta
        /// markers' triangles in the marker lane, at this width, over the white bar line, in
        /// the note lanes and in the ruler above them.
        /// </summary>
        public static readonly Brush SectionStartLineBrush = FrozenBrush(Color.FromRgb(0x56, 0xB6, 0xE8));

        /// <summary>The section start's bar line width (D551), against the plain bar line's 1.</summary>
        public const double SectionStartLineThickness = 2.0;

        /// <summary>
        /// The vertical beat lines and measure lines of the lane. Each family is ONE
        /// shape — a single geometry holding every line — not one element per line: a
        /// movement of 512 bars drew 2,000 beat lines per lane as 2,000 elements, on
        /// every lane, on every draw, which was a large part of why a dropped symphony
        /// movement took so long to appear (his report 2026-10-11). The lanes carry no
        /// horizontal boundary lines.
        /// </summary>
        private void DrawGridLines()
        {
            GridLinesCanvas.Children.Clear();

            // Only the lines near the screen, the span the notes were built for (his
            // report 2026-10-14: zoomed in, the note lane showed no bar lines). One shape
            // holding every line of a long piece is hundreds of thousands of pixels wide
            // at close zoom, and such a shape was not drawn at all.

            // The lines lie under the notes, where a note's own edges can be told from
            // them. On the map (OverviewMode) the measure-long notes cover whole measures
            // edge to edge and hid the lines wherever the texture was full (his report
            // 2026-10-14), so there the lines go over the notes.
            Panel.SetZIndex(GridLinesCanvas, OverviewMode ? 3 : 1);

            double canvasWidth = NotesCanvas?.Width ?? 0;
            double canvasHeight = NotesCanvas?.Height ?? 0;
            if (canvasWidth <= 0 || canvasHeight <= 0)
                return;

            // The map (OverviewMode) carries no beat lines: at that zoom they would stand
            // a pixel or two apart.
            if (ShowBeatLines && BeatLineDurationChronons > 0 && !OverviewMode)
            {
                byte alpha = (byte)Math.Round(255.0 * Math.Clamp(BeatLineOpacity, 0.0, 1.0));
                var beatBrush = FrozenBrush(Color.FromArgb(alpha, 0, 192, 0));
                double pxPerChronon = Math.Max(0.0001, PixelsPerUnit) / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;

                IEnumerable<Measure> measures = Enumerable.Empty<Measure>();
                var vm = GetPianoRollViewModel();
                if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
                    measures = vm.InputWorkspace.Measures;
                else if (Composition != null)
                    measures = Composition.Measures;

                var beatLines = new StreamGeometry();
                int beatCount = 0;
                using (var g = beatLines.Open())
                {
                    foreach (var measure in measures)
                    {
                        ulong beatLength = BeatLineDurationChronons;
                        if (beatLength == 0 || measure.Duration == 0 || beatLength >= measure.Duration)
                            continue;

                        for (ulong offset = beatLength; offset < measure.Duration; offset += beatLength)
                        {
                            double x = (measure.StartTime + offset) * pxPerChronon;
                            if (x < _drawnLeft || x > _drawnRight) continue;
                            g.BeginFigure(new Point(x, 0), false, false);
                            g.LineTo(new Point(x, canvasHeight), true, false);
                            beatCount++;
                        }
                    }
                }
                if (beatCount > 0)
                {
                    beatLines.Freeze();
                    GridLinesCanvas.Children.Add(new System.Windows.Shapes.Path
                    {
                        Data = beatLines,
                        Stroke = beatBrush,
                        StrokeThickness = 1,
                        SnapsToDevicePixels = true,
                        IsHitTestVisible = false
                    });
                }
            }

            if (ShowMeasureLines && MeasurePositions01 != null && MeasurePositions01.Count > 0)
            {
                var measureLines = new StreamGeometry();
                using (var g = measureLines.Open())
                {
                    for (int i = 0; i < MeasurePositions01.Count; i++)
                    {
                        // On the map a line stands at every measure once a measure is
                        // wider than 20 pixels, else only at measure 1 and every tenth
                        // (his orders 2026-10-14); the i-th position is measure i + 1's.
                        if (OverviewMode)
                        {
                            double next = i + 1 < MeasurePositions01.Count ? MeasurePositions01[i + 1] : 1.0;
                            if (!IsOverviewBarLineDrawn(i + 1, (next - MeasurePositions01[i]) * canvasWidth)) continue;
                        }
                        double x = MeasurePositions01[i] * canvasWidth;
                        if (x < _drawnLeft || x > _drawnRight) continue;
                        g.BeginFigure(new Point(x, 0), false, false);
                        g.LineTo(new Point(x, canvasHeight), true, false);
                    }
                }
                measureLines.Freeze();
                GridLinesCanvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = measureLines,
                    Stroke = MeasureLineBrush,
                    StrokeThickness = 1,
                    IsHitTestVisible = false
                });
            }

            DrawSectionStartLines(canvasWidth, canvasHeight);
        }

        /// <summary>
        /// D551 (his order 2026-11-26: "make them visible as blue bar lines"): a blue bar line,
        /// over the white one, where each section or subsection of the sketch begins — at each
        /// <see cref="ZySectionStart"/> in the composition's root channel. Placed as the white
        /// bar lines are (the bar's start over the piece's end, across the canvas), so the two
        /// coincide; on the map too, where some white bar lines are left out. Drawn with the bar
        /// lines (not when they are turned off); none in an asset, which has no sketch.
        /// </summary>
        private void DrawSectionStartLines(double canvasWidth, double canvasHeight)
        {
            if (!ShowMeasureLines || Composition is not { } composition || composition.Measures.Count == 0) return;
            var vm = GetPianoRollViewModel();
            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null) return;

            var times = Services.Editing.SectionStartMarkers.Times(composition);
            if (times.Count == 0) return;
            double total = Math.Max(1.0, (double)composition.Measures[^1].EndTime);

            var lines = new StreamGeometry();
            int drawn = 0;
            using (var g = lines.Open())
            {
                foreach (ulong t in times)
                {
                    double x = Math.Clamp(t / total, 0.0, 1.0) * canvasWidth;
                    if (x < _drawnLeft || x > _drawnRight) continue;
                    g.BeginFigure(new Point(x, 0), false, false);
                    g.LineTo(new Point(x, canvasHeight), true, false);
                    drawn++;
                }
            }
            if (drawn == 0) return;
            lines.Freeze();
            GridLinesCanvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = lines,
                Stroke = SectionStartLineBrush,
                StrokeThickness = SectionStartLineThickness,
                IsHitTestVisible = false
            });
        }
        private void RenderNotes()
        {
            // D452 second amendment: a window showing a group follows the selection the
            // edit before this redraw left.
            ReconcileEventDialogWithSelection();

            NotesCanvas.Children.Clear();
            _selectedRects.Clear();
            SetDrawWindow();

            var vm = GetPianoRollViewModel();

            // All values (composition and workspace) are in chronons.
            // pixelsPerChronon = PixelsPerUnit / CHRONONS_PER_QUARTER_NOTE
            double pxPerChronon = PixelsPerUnit / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            if (pxPerChronon <= 0) pxPerChronon = 1e-12;
            double rowH = NoteHeight * VerticalScale;
            var set = ChannelIndices != null ? new HashSet<int>(ChannelIndices) : new HashSet<int>();

            bool renderWorkspace = vm != null && vm.IsInputMode && vm.InputWorkspace != null;

            RebuildBarLineChrononSet();

            if (OverviewMode)
            {
                DrawOverview(
                    renderWorkspace ? vm!.InputWorkspace!.Measures : Composition?.Measures,
                    set, pxPerChronon, rowH, renderWorkspace);
                return;
            }

            // Render events from composition when not in workspace timeline mode.
            if (!renderWorkspace && Composition != null && set.Count > 0)
            {
                // Only the draw window's measures, plus one each side (2026-11-05): every
                // draw used to gather, sort, table and loop over EVERY event of the piece
                // to make a few hundred shapes — 150 ms a draw at 51,200 notes, on every
                // click, key and undo. The tables below read the same list, so a tie, a
                // cap or a cut at a bar line inside the window still finds its neighbour.
                var (firstMeasure, lastMeasure) = DrawWindowMeasureRange(Composition.Measures, _drawnLeft, _drawnRight, pxPerChronon);
                var compositionEvents = GatherEventsForDraw(Composition, set, firstMeasure, lastMeasure, out var lastNotePitchBefore);

                var displayDurations = BuildMonophonicDisplayDurations(compositionEvents);
                RebuildDrawnNoteEdgeSets(compositionEvents, displayDurations);

                var (artifactLayer, restLayer) = BuildRestArtifactLayers(compositionEvents, lastNotePitchBefore);

                // Solo (D183): the soloed channel is the prominent one, so every
                // channel OUTSIDE the solo draws faint here. An empty set is the
                // ordinary condition and leaves every channel at full strength.
                // Opacity is set on the shapes each event produced, after the fact,
                // so none of the drawing methods below has to know about solo and a
                // note's own colors, caps, patterns and selection are untouched.
                var soloedChannels = Composition.SoloedChannelIndices();
                bool soloRunning = soloedChannels.Count > 0;

                void DrawWithSolo(ChannelEvent evt, Action render)
                {
                    int firstChildOfEvent = NotesCanvas.Children.Count;
                    render();
                    if (soloRunning && !soloedChannels.Contains(evt.Channel))
                    {
                        for (int c = firstChildOfEvent; c < NotesCanvas.Children.Count; c++)
                            NotesCanvas.Children[c].Opacity = UnsoloedChannelOpacity;
                    }
                }

                // Layer 1 — notes and chords, at the bottom.
                foreach (var evt in compositionEvents)
                {
                    if (evt is ZyNote note)
                    {
                        ulong? displayDur = displayDurations.TryGetValue(note, out var d) ? d : null;
                        DrawWithSolo(evt, () => RenderNote(note, pxPerChronon, rowH, set, isWorkspaceNote: false, displayDuration: displayDur));
                    }
                    else if (evt is ZyAMNote amNote)
                    {
                        DrawWithSolo(evt, () => RenderAmetricNote(amNote, pxPerChronon, rowH, isWorkspaceNote: false));
                    }
                    else if (evt is ZyChord chord)
                    {
                        DrawWithSolo(evt, () => RenderChord(chord, pxPerChronon, rowH, isWorkspaceNote: false));
                    }
                }

                // Layer 2 — artifacts, above every note.
                foreach (var (evt, anchorMidi) in artifactLayer)
                    DrawWithSolo(evt, () => RenderArtifact(evt, anchorMidi, pxPerChronon, rowH));

                // Layer 3 — rests, on top of everything (D265, 2026-08-29).
                foreach (var (evt, anchorMidi) in restLayer)
                    DrawWithSolo(evt, () => RenderRest(evt, anchorMidi, pxPerChronon, rowH));
            }

            // Render events from input workspace in workspace timeline mode.
            if (renderWorkspace)
            {
                var workspaceEvents = vm.InputWorkspace.GetAllEvents()
                    .Where(evt => evt.MetricChronons.HasValue)
                    .OrderBy(evt => evt.AbsoluteStartTime)
                    .ThenBy(evt => evt.Channel)
                    .ToList();

                var displayDurations = BuildMonophonicDisplayDurations(workspaceEvents);
                RebuildDrawnNoteEdgeSets(workspaceEvents, displayDurations);

                var (artifactLayer, restLayer) = BuildRestArtifactLayers(workspaceEvents);

                // Layer 1 — notes and chords, at the bottom.
                foreach (var evt in workspaceEvents)
                {
                    if (evt is ZyNote note)
                    {
                        ulong? displayDur = displayDurations.TryGetValue(note, out var d) ? d : null;
                        RenderNote(note, pxPerChronon, rowH, set, isWorkspaceNote: true, displayDuration: displayDur);
                    }
                    else if (evt is ZyAMNote amNote)
                    {
                        RenderAmetricNote(amNote, pxPerChronon, rowH, isWorkspaceNote: true);
                    }
                    else if (evt is ZyChord chord)
                    {
                        RenderChord(chord, pxPerChronon, rowH, isWorkspaceNote: true);
                    }
                }

                // Layer 2 — artifacts, above every note.
                foreach (var (evt, anchorMidi) in artifactLayer)
                    RenderArtifact(evt, anchorMidi, pxPerChronon, rowH, isWorkspaceEvent: true);

                // Layer 3 — rests, on top of everything (D265, 2026-08-29).
                foreach (var (evt, anchorMidi) in restLayer)
                    RenderRest(evt, anchorMidi, pxPerChronon, rowH, isWorkspaceEvent: true);
            }

        }

        /// <summary>
        /// The map drawing (<see cref="OverviewMode"/>): per channel ONE shape holding a
        /// block for every measure in which the channel sounds, from the measure's start
        /// to its end and from the channel's lowest note in it to its highest. Rests and
        /// artifacts are not drawn. Selected events are drawn over it in the highlight
        /// white at their own places, so a selection made before zooming out stays in
        /// view. Nothing here takes a click. The whole piece is drawn, so scrolling never
        /// asks for a draw.
        /// </summary>
        private void DrawOverview(
            IEnumerable<Measure>? measures, HashSet<int> channels,
            double pxPerChronon, double rowH, bool isWorkspace)
        {
            _drawnLeft = double.NegativeInfinity;
            _drawnRight = double.PositiveInfinity;
            if (measures == null || channels.Count == 0) return;

            var blocks = new Dictionary<int, StreamGeometry>();
            var contexts = new Dictionary<int, StreamGeometryContext>();
            var selected = new StreamGeometry();
            var selectedContext = selected.Open();
            bool anySelected = false;

            StreamGeometryContext ContextFor(int channel)
            {
                if (contexts.TryGetValue(channel, out var open)) return open;
                var geometry = new StreamGeometry();
                blocks[channel] = geometry;
                return contexts[channel] = geometry.Open();
            }

            // A block from the row of the higher pitch to the row of the lower, clipped
            // to the visible rows; a single pitch gives the height a note rectangle has.
            void AddBlock(StreamGeometryContext g, double x, double w, int highPitch, int lowPitch)
            {
                if (highPitch < VisiblePitchMin || lowPitch > VisiblePitchMax) return;
                highPitch = Math.Min(highPitch, VisiblePitchMax);
                lowPitch = Math.Max(lowPitch, VisiblePitchMin);
                double top = (VisiblePitchMax - highPitch) * rowH + 1;
                double bottom = (VisiblePitchMax - lowPitch) * rowH + Math.Max(2.0, rowH - 1);
                g.BeginFigure(new Point(x, top), true, true);
                g.LineTo(new Point(x + w, top), false, false);
                g.LineTo(new Point(x + w, bottom), false, false);
                g.LineTo(new Point(x, bottom), false, false);
            }

            var lowest = new Dictionary<int, int>();
            var highest = new Dictionary<int, int>();
            foreach (var measure in measures)
            {
                lowest.Clear();
                highest.Clear();
                foreach (var evt in measure.GetAllEvents())
                {
                    if (!channels.Contains(evt.Channel)) continue;
                    ulong length = evt.MetricChronons ?? 0UL;
                    if (length == 0) continue;
                    int low, high;
                    switch (evt)
                    {
                        case ZyNote note: low = high = note.MidiNoteNum; break;
                        case ZyAMNote amNote: low = high = amNote.MidiNoteNum; break;
                        case ZyChord chord when chord.Notes.Count > 0:
                            low = chord.Notes.Min(t => t.MidiNoteNum);
                            high = chord.Notes.Max(t => t.MidiNoteNum);
                            break;
                        default: continue;
                    }
                    if (!lowest.TryGetValue(evt.Channel, out int l) || low < l) lowest[evt.Channel] = low;
                    if (!highest.TryGetValue(evt.Channel, out int h) || high > h) highest[evt.Channel] = high;

                    if (_selectedEvents.Contains(evt))
                    {
                        AddBlock(selectedContext,
                            evt.AbsoluteStartTime * pxPerChronon, Math.Max(1.0, length * pxPerChronon),
                            high, low);
                        anySelected = true;
                    }
                }

                double x = measure.StartTime * pxPerChronon;
                double w = Math.Max(1.0, measure.Duration * pxPerChronon);
                foreach (var (channel, low) in lowest)
                    AddBlock(ContextFor(channel), x, w, highest[channel], low);
            }

            foreach (var context in contexts.Values) ((IDisposable)context).Dispose();
            ((IDisposable)selectedContext).Dispose();

            // Solo (D183) dims the channels outside it here as it does the rectangles.
            var soloed = isWorkspace || Composition == null ? null : Composition.SoloedChannelIndices();
            bool soloRunning = soloed != null && soloed.Count > 0;
            foreach (var (channel, geometry) in blocks)
            {
                geometry.Freeze();
                var path = new System.Windows.Shapes.Path
                {
                    Data = geometry,
                    Fill = isWorkspace ? AssetModeFillBrush : GetChannelFill(channel),
                    IsHitTestVisible = false,
                    Tag = channel
                };
                if (soloRunning && !soloed!.Contains(channel)) path.Opacity = UnsoloedChannelOpacity;
                NotesCanvas.Children.Add(path);
            }
            if (anySelected)
            {
                selected.Freeze();
                NotesCanvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = selected,
                    Fill = HighlightBrush,
                    IsHitTestVisible = false
                });
            }
        }

        /// <summary>
        /// The measures one draw needs, as a range of indices into <paramref name="measures"/>:
        /// those overlapping the draw window (<paramref name="drawnLeft"/> to
        /// <paramref name="drawnRight"/>, canvas pixels) plus one each side, for what
        /// crosses a bar line — a tie, a cap, a note cut by the next event, a rest's
        /// anchor. With no draw window (the lane not yet on screen, or no scroller), every
        /// measure. The measures stand in time order, so each edge is found by halving.
        /// </summary>
        internal static (int First, int Last) DrawWindowMeasureRange(
            IReadOnlyList<Measure> measures, double drawnLeft, double drawnRight, double pxPerChronon)
        {
            int count = measures.Count;
            if (count == 0) return (0, -1);
            if (double.IsInfinity(drawnLeft) || double.IsInfinity(drawnRight) || pxPerChronon <= 0)
                return (0, count - 1);

            double leftChronon = Math.Max(0, drawnLeft / pxPerChronon);
            double rightChronon = Math.Max(0, drawnRight / pxPerChronon);

            // The first measure ending after the left edge.
            int lo = 0, hi = count - 1;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (measures[mid].EndTime <= leftChronon) lo = mid + 1; else hi = mid;
            }
            int first = lo;

            // The last measure starting before the right edge.
            lo = first; hi = count - 1;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo + 1) >> 1);
                if (measures[mid].StartTime >= rightChronon) hi = mid - 1; else lo = mid;
            }
            int last = lo;

            return (Math.Max(0, first - 1), Math.Min(count - 1, last + 1));
        }

        /// <summary>
        /// The events of measures <paramref name="firstMeasure"/> to <paramref name="lastMeasure"/>
        /// (indices) on <paramref name="channels"/> that take time, in time order (start,
        /// then channel) — what one draw gathers. <paramref name="lastNotePitchBefore"/>
        /// gives, per channel, the pitch of the last note before those measures, found by
        /// walking back from the first of them bar by bar until a bar holds a note, so a
        /// rest or artifact at the start of the range sits in its proper lane.
        /// </summary>
        internal static List<ChannelEvent> GatherEventsForDraw(
            Composition composition, IReadOnlySet<int> channels, int firstMeasure, int lastMeasure,
            out Dictionary<int, int> lastNotePitchBefore)
        {
            var measures = composition.Measures;
            var events = new List<ChannelEvent>();
            for (int i = firstMeasure; i <= lastMeasure && i < measures.Count; i++)
            {
                var measure = measures[i];
                foreach (int channel in channels)
                {
                    var bar = measure.GetChannelBar(channel);
                    if (bar == null) continue;
                    foreach (var evt in bar.Events)
                        if (evt.MetricChronons.HasValue) events.Add(evt);
                }
            }

            lastNotePitchBefore = new Dictionary<int, int>();
            foreach (int channel in channels)
            {
                for (int i = Math.Min(firstMeasure, measures.Count) - 1; i >= 0; i--)
                {
                    var bar = measures[i].GetChannelBar(channel);
                    if (bar == null || bar.EventCount == 0) continue;
                    bool found = false;
                    var inBar = bar.Events;
                    for (int k = inBar.Count - 1; k >= 0 && !found; k--)
                    {
                        switch (inBar[k])
                        {
                            case ZyNote note: lastNotePitchBefore[channel] = note.MidiNoteNum; found = true; break;
                            case ZyAMNote amNote: lastNotePitchBefore[channel] = amNote.MidiNoteNum; found = true; break;
                            case ZyChord { BassNote: { } bass }: lastNotePitchBefore[channel] = bass.MidiNoteNum; found = true; break;
                        }
                    }
                    if (found) break;
                }
            }

            // A stable order by start then channel, as the whole-piece gather sorted.
            return events.OrderBy(evt => evt.AbsoluteStartTime).ThenBy(evt => evt.Channel).ToList();
        }

        /// <summary>
        /// The anchor pitch every rest and artifact is drawn at, in two lists ready to
        /// draw: artifacts, then rests. A rest or an artifact has no pitch of its own —
        /// it sits in the lane of the last note before it on its own channel — so the
        /// anchors are worked out by ONE walk of the events in TIME order here, and the
        /// render passes then draw in LAYER order (notes first, artifacts above them,
        /// rests on top, D265) without disturbing that.
        /// <para>Both lists come out in time order. A rest with no note before it on its
        /// channel sits in the lane of the FIRST note after it (his order 2026-10-13:
        /// the time before a channel's first note is not an undefined region; until
        /// that day such a rest was left out and not drawn). A rest on a channel with
        /// no note at all, and an artifact with no note before it, take the nearest
        /// lane no other channel is occupying.</para>
        /// <para><paramref name="lastNotePitchBefore"/>: per channel, the pitch of the
        /// last note BEFORE <paramref name="orderedEvents"/> begin — given when the events
        /// are only the draw window's (see <see cref="GatherEventsForDraw"/>), so a rest
        /// at the window's start still sits in the lane of the note before it.</para>
        /// </summary>
        internal static (List<(ChannelEvent Event, int AnchorMidi)> Artifacts,
                         List<(ChannelEvent Event, int AnchorMidi)> Rests)
            BuildRestArtifactLayers(IEnumerable<ChannelEvent> orderedEvents, IReadOnlyDictionary<int, int>? lastNotePitchBefore = null)
        {
            var artifacts = new List<(ChannelEvent, int)>();
            var rests = new List<(ChannelEvent, int)>();
            var lastNotePitchByChannel = lastNotePitchBefore != null
                ? new Dictionary<int, int>(lastNotePitchBefore)
                : new Dictionary<int, int>();
            // Rests standing BEFORE their channel's first note, by index into `rests`,
            // waiting for that note to give them their lane (his order 2026-10-13).
            var leadingRestsByChannel = new Dictionary<int, List<int>>();

            void AnchorLeadingRests(int channel, int pitch)
            {
                if (!leadingRestsByChannel.Remove(channel, out var waiting)) return;
                foreach (int index in waiting) rests[index] = (rests[index].Item1, pitch);
            }

            foreach (var evt in orderedEvents)
            {
                if (evt is ZyNote note)
                {
                    lastNotePitchByChannel[note.Channel] = note.MidiNoteNum;
                    AnchorLeadingRests(note.Channel, note.MidiNoteNum);
                }
                else if (evt is ZyAMNote amNote)
                {
                    lastNotePitchByChannel[amNote.Channel] = amNote.MidiNoteNum;
                    AnchorLeadingRests(amNote.Channel, amNote.MidiNoteNum);
                }
                else if (evt is ZyChord chord)
                {
                    // A rest after the chord anchors on its BASS, the chord's lowest
                    // sounding note being the one a following rest reads against.
                    if (chord.BassNote is { } bass)
                    {
                        lastNotePitchByChannel[chord.Channel] = bass.MidiNoteNum;
                        AnchorLeadingRests(chord.Channel, bass.MidiNoteNum);
                    }
                }
                else if (evt is ZyRest or ZyAMRest)
                {
                    if (lastNotePitchByChannel.TryGetValue(evt.Channel, out int restAnchor))
                    {
                        rests.Add((evt, restAnchor));
                    }
                    else
                    {
                        if (!leadingRestsByChannel.TryGetValue(evt.Channel, out var waiting))
                            leadingRestsByChannel[evt.Channel] = waiting = new List<int>();
                        waiting.Add(rests.Count);
                        rests.Add((evt, -1));
                    }
                }
                else if (evt is ZyArtifact or ZyAMArtifact)
                {
                    if (!lastNotePitchByChannel.TryGetValue(evt.Channel, out int artifactAnchor))
                        artifactAnchor = FindFallbackAnchorPitch(evt.Channel, lastNotePitchByChannel);
                    artifacts.Add((evt, artifactAnchor));
                }
            }

            // A channel holding rests and no note at all: its rests take the lane an
            // artifact with no note before it takes.
            foreach (var (channel, waiting) in leadingRestsByChannel)
            {
                int fallback = FindFallbackAnchorPitch(channel, lastNotePitchByChannel);
                foreach (int index in waiting) rests[index] = (rests[index].Item1, fallback);
            }

            return (artifacts, rests);
        }

        private static Dictionary<ChannelEvent, ulong> BuildMonophonicDisplayDurations(IEnumerable<ChannelEvent> events)
        {
            var result = new Dictionary<ChannelEvent, ulong>();

            foreach (var channelGroup in events
                .OfType<ZyNote>()
                .Where(n => n.MetricChronons is > 0)
                .GroupBy(n => n.Channel))
            {
                var ordered = channelGroup
                    .OrderBy(n => n.AbsoluteStartTime)
                    .ThenBy(n => n.EventId)
                    .ToList();

                // D143 (2026-08-11): EVERY segment is drawn at its own length.
                //
                // A tied chain used to be drawn as ONE rectangle — the head given the
                // whole chain's width, every continuation given width ZERO, which
                // DrawNoteRectangle refuses to draw at all. That left the continuation
                // with no rectangle and therefore unreachable: a click anywhere in a
                // two-measure tied note landed on the head, and the Event Data dialog
                // showed the head twice. That is what deceived him on seed 1001, and
                // his ruling is that each segment is a real event, separately
                // selectable, inspectable and deletable.
                //
                // Appearance does not change: the segments abut exactly at the bar
                // line, and D110 carries the tie visually — a note meeting a bar line
                // UNTIED takes a 1px black cap there, and the absence of caps at the
                // line is the tie — so a tied pair still reads as one continuous note.
                for (int i = 0; i < ordered.Count; i++)
                {
                    var note = ordered[i];
                    ulong start = note.AbsoluteStartTime;
                    ulong end = start + note.MetricChronons!.Value;

                    // A note whose stored length runs into the note after it is drawn
                    // clipped to that note's start, so overlapping storage never draws
                    // one note over another.
                    if (i + 1 < ordered.Count)
                    {
                        ulong nextStart = ordered[i + 1].AbsoluteStartTime;
                        if (nextStart < end) end = nextStart;
                    }

                    result[note] = end > start ? (end - start) : 0UL;
                }
            }

            return result;
        }

        private static bool HasTie(ZyNote note, TieFlags tie)
            => (note.Tie & tie) == tie;

        private void RenderNote(ZyNote note, double pxPerChronon, double rowH, HashSet<int> channelFilter, bool isWorkspaceNote = false, ulong? displayDuration = null)
            => DrawNoteRectangle(
                note, note.MidiNoteNum, displayDuration ?? note.MetricChronons!.Value,
                pxPerChronon, rowH, isWorkspaceNote, metricEditing: true);

        /// <summary>
        /// Draws an a-metric note (2026-08-07, his ruling D112) — as any other channel
        /// note, through the very same drawing method, so it takes the channel colour,
        /// the white selection highlight, the stale-word overlay and the bar-line end
        /// caps exactly as a metric note does.
        ///
        /// Two things differ, and both come from what a-metric MEANS rather than from
        /// how it is drawn: the note is drawn at its TRUE duration, never at a display
        /// duration, because a-metric notes are neither tied into chains nor clipped
        /// at bar lines — they simply run over the line; and the pointer does not get
        /// the metric move/stretch handlers, which quantise, so it offers Hand rather
        /// than SizeAll. Selection works, since that is the generic event path.
        ///
        /// Width falls out of the shared chronon-to-pixel mapping, which is linear, so
        /// a note occupying a given proportion of a measure is drawn at that
        /// proportion of the measure's width with no special arithmetic.
        /// </summary>
        private void RenderAmetricNote(ZyAMNote note, double pxPerChronon, double rowH, bool isWorkspaceNote = false)
            => DrawNoteRectangle(
                note, note.MidiNoteNum, note.MetricChronons ?? 0UL,
                pxPerChronon, rowH, isWorkspaceNote, metricEditing: false);

        /// <summary>
        /// Draws a committed chord (his ruling 2026-08-15): "it simply creates a stack of
        /// notes of the same channel color because they are on the same channel."
        ///
        /// <para>One rectangle per contained note, through the SAME drawing method every
        /// other note goes through, so the stack takes the channel colour, the selection
        /// highlight and the bar-line end caps with no special arithmetic — they are on one
        /// channel, so they are one colour, which is what he asked for.</para>
        ///
        /// <para>Every rectangle is tagged with the CHORD, not with the note inside it. That
        /// is deliberate and is what makes the chord behave as one thing: clicking any
        /// notehead of the stack selects the chord, and a drag or a stretch moves the whole
        /// chord rather than pulling one tone out of it. It is also what will let a click
        /// open the chord readout on the chord it landed on.</para>
        /// </summary>
        private void RenderChord(ZyChord chord, double pxPerChronon, double rowH, bool isWorkspaceNote = false)
        {
            ulong duration = chord.MetricChronons ?? 0UL;
            if (duration == 0) return;

            foreach (var note in chord.Notes)
            {
                DrawNoteRectangle(
                    chord, note.MidiNoteNum, duration,
                    pxPerChronon, rowH, isWorkspaceNote, metricEditing: true);
            }
        }

        /// <summary>
        /// THE note rectangle — shared by metric and a-metric notes so the two can
        /// never drift apart in appearance. <paramref name="metricEditing"/> decides
        /// only which pointer handlers are attached, never how the note looks.
        /// </summary>
        private void DrawNoteRectangle(
            ChannelEvent note, int midi, ulong dur,
            double pxPerChronon, double rowH, bool isWorkspaceNote, bool metricEditing)
        {
            if (midi < VisiblePitchMin || midi > VisiblePitchMax) return;
            int idx = VisiblePitchMax - midi;
            double y = idx * rowH + 1;

            // Both workspace and composition values are in chronons
            double x = note.AbsoluteStartTime * pxPerChronon;
            if (dur == 0) return;
            double w = Math.Max(1.0, dur * pxPerChronon);
            if (OutsideDrawWindow(x, w)) return;

            double h = Math.Max(2.0, rowH - 2);

            // Workspace notes: the asset-mode fill with a subtle gray border
            // Composition notes: channel-colored fill with channel-colored border
            // Selected notes: white fill
            Brush fillBrush;
            Brush strokeBrush;
            double strokeThickness;

            // D178: with a single chord tone selected, ONLY its own notehead whitens —
            // the chord is not in _selectedEvents then, and the frozen tones keep their
            // channel colour. The check reads the tone's CURRENT pitch, so the white
            // follows the tone through a committed pitch change on re-render.
            bool isSelectedChordTone = _selectedChordTone is { } toneSel
                && ReferenceEquals(toneSel.Chord, note)
                && midi == toneSel.Tone.MidiNoteNum;

            if (_selectedEvents.Contains(note) || isSelectedChordTone)
            {
                // D111 first amendment: white, a black edge at each end, no outline.
                fillBrush = SelectedNoteFill(w);
                strokeBrush = null!;
                strokeThickness = 0;
            }
            else if (_editChord != null && ReferenceEquals(_editChord, note))
            {
                // D381: a fixed note of the chord in edit — dimmed, with white bars.
                fillBrush = GetChordEditFixedFill(note.Channel);
                strokeBrush = GetChordEditFixedStroke(note.Channel);
                strokeThickness = 1.0;
            }
            else if (isWorkspaceNote)
            {
                // Resource workspace notes: the asset-mode fill, subtle gray border
                fillBrush = AssetModeFillBrush;
                strokeBrush = AssetModeStrokeBrush;
                strokeThickness = 1.0;
            }
            else
            {
                // Composition notes: channel colors
                fillBrush = GetChannelFill(note.Channel);
                strokeBrush = GetChannelStroke(note.Channel);
                strokeThickness = 1.0;
            }

            var rect = new Rectangle
            {
                Width = w,
                Height = h,
                Fill = fillBrush,
                Stroke = strokeBrush,
                StrokeThickness = strokeThickness,
                Cursor = metricEditing ? Cursors.SizeAll : Cursors.Hand,
                Tag = note
            };

            if (metricEditing)
            {
                rect.MouseLeftButtonDown += NoteRect_MouseLeftButtonDown;
                rect.MouseMove += NoteRect_MouseMove;
                rect.MouseLeftButtonUp += NoteRect_MouseLeftButtonUp;
                rect.MouseEnter += NoteRect_MouseEnter;
                rect.MouseRightButtonUp += NoteRect_MouseRightButtonUp;
            }
            else
            {
                // An a-metric note selects like any other event but takes none of the
                // metric move/stretch machinery, all of which quantises to a grid it
                // does not have. Selecting it is what makes the white highlight reach
                // it; moving and stretching a-metric notes is not built.
                rect.MouseLeftButtonDown += NonNoteRect_MouseLeftButtonDown;
                rect.MouseRightButtonUp += NonNoteRect_MouseRightButtonUp;
            }

            if (_selectedEvents.Contains(note) || isSelectedChordTone) PaintSelectedNote(rect);
            if (_selectedEvents.Contains(note)) _selectedRects.Add(rect);
            NotesCanvas.Children.Add(rect);
            Canvas.SetLeft(rect, x); Canvas.SetTop(rect, y);

            DrawUntiedBarLineEndCaps(note.Channel, midi, note.AbsoluteStartTime, x, w, y, h, dur);

            if (IsSourceWordStale(note))
            {
                var overlay = new Rectangle
                {
                    Width = w,
                    Height = h,
                    Fill = new SolidColorBrush(Color.FromArgb(90, 255, 176, 0)),
                    Stroke = new SolidColorBrush(Color.FromRgb(255, 176, 0)),
                    StrokeThickness = 1,
                    IsHitTestVisible = false
                };
                NotesCanvas.Children.Add(overlay);
                Canvas.SetLeft(overlay, x);
                Canvas.SetTop(overlay, y);
            }
        }

        #region Untied bar-line end caps (ruling D110)

        // D110 (2026-08-06, narrowed by him the same day): the caps mark ONLY the case
        // that is genuinely ambiguous to look at — two notes of the SAME PITCH in the
        // SAME VOICE meeting at a bar line WITHOUT being tied over it. Each of the two
        // takes a 1px black cap the height of the note, so one stands each side of the
        // line. A tied pair takes none: it is drawn as one continuous rectangle running
        // over the line, exactly as a note that was never split. The absence is the tie.
        //
        // A note that merely stops at a line with nothing on the other side takes NO
        // cap — his ruling, narrowing the first build, which capped every drawn edge
        // landing on a line. Different pitches meeting at a line take none either: they
        // sit on different rows, could not have been tied, and need no telling apart.
        //
        // Until D143 (2026-08-11) no tie flag needed consulting: a tied chain was DRAWN
        // as one rectangle. Since D143 every segment is drawn at its own length, so the
        // segments of a tied note meet at the line like two notes; from 2026-11-05 (D445
        // first amendment) the edges where a tie JOINS — the note or chord note before
        // carrying Right, the one after carrying Left, at one pitch in one voice — are
        // left out of both sets, so a tied pair takes no cap whether each side is a note
        // or one note of a chord. A mark on one side only joins nothing.

        private HashSet<ulong>? _barLineChronons;
        private HashSet<(int Channel, int Midi, ulong Pos)>? _drawnNoteStarts;
        private HashSet<(int Channel, int Midi, ulong Pos)>? _drawnNoteEnds;

        /// <summary>
        /// Records where every note ABOUT TO BE DRAWN begins and ends, keyed by voice and
        /// pitch, so a note can ask whether one of its own pitch abuts it across a line.
        /// Uses the DRAWN duration. Edges where a tie joins two notes are left out (see
        /// above).
        /// </summary>
        private void RebuildDrawnNoteEdgeSets(
            IEnumerable<ChannelEvent> events, Dictionary<ChannelEvent, ulong> displayDurations)
        {
            var starts = new HashSet<(int, int, ulong)>();
            var ends = new HashSet<(int, int, ulong)>();
            var tiedStarts = new HashSet<(int, int, ulong)>();
            var tiedEnds = new HashSet<(int, int, ulong)>();

            foreach (var evt in events)
            {
                // Both note kinds take part: a metric note at its display duration
                // (which merges a tied chain into one rectangle), an a-metric note at
                // its true duration, since a-metric notes never tie and are never
                // clipped. See DrawUntiedBarLineEndCaps for why one rule serves both.
                int channel, midi;
                ulong dur;
                bool tiedLeft = false, tiedRight = false;

                if (evt is ZyNote n)
                {
                    channel = n.Channel;
                    midi = n.MidiNoteNum;
                    dur = displayDurations != null
                          && displayDurations.TryGetValue(n, out var d)
                        ? d
                        : (n.MetricChronons ?? 0UL);
                    tiedLeft = n.TiedLeft;
                    tiedRight = n.TiedRight;
                }
                else if (evt is ZyAMNote am)
                {
                    channel = am.Channel;
                    midi = am.MidiNoteNum;
                    dur = am.MetricChronons ?? 0UL;
                }
                else if (evt is ZyChord chordEvt && chordEvt.MetricChronons is > 0)
                {
                    // D386: a chord's tones take part too, each by its own marks — the
                    // chord's are their default, and one note of a chord may be tied over
                    // while others are not, into a chord or a note (D445 and its first
                    // amendment). An untied chord struck again at the line takes a cap.
                    ulong cStart = chordEvt.AbsoluteStartTime;
                    ulong cEnd = cStart + chordEvt.MetricChronons.Value;
                    foreach (var tone in chordEvt.Notes)
                    {
                        var atStart = (chordEvt.Channel, tone.MidiNoteNum, cStart);
                        var atEnd = (chordEvt.Channel, tone.MidiNoteNum, cEnd);
                        starts.Add(atStart);
                        ends.Add(atEnd);
                        if (tone.TiedLeft) tiedStarts.Add(atStart);
                        if (tone.TiedRight) tiedEnds.Add(atEnd);
                    }
                    continue;
                }
                else
                {
                    continue;
                }

                if (dur == 0) continue;

                starts.Add((channel, midi, evt.AbsoluteStartTime));
                ends.Add((channel, midi, evt.AbsoluteStartTime + dur));
                if (tiedLeft) tiedStarts.Add((channel, midi, evt.AbsoluteStartTime));
                if (tiedRight) tiedEnds.Add((channel, midi, evt.AbsoluteStartTime + dur));
            }

            // Where a tie joins — Right on the side before, Left on the side after — the
            // two edges are one note's middle: neither takes a cap.
            foreach (var joined in tiedEnds)
            {
                if (!tiedStarts.Contains(joined)) continue;
                starts.Remove(joined);
                ends.Remove(joined);
            }

            _drawnNoteStarts = starts;
            _drawnNoteEnds = ends;
        }

        private void RebuildBarLineChrononSet()
        {
            var measures = GetMeasuresList();
            if (measures == null || measures.Count == 0) { _barLineChronons = null; return; }

            var set = new HashSet<ulong>();
            foreach (var m in measures)
            {
                set.Add(m.StartTime);
                set.Add(m.StartTime + m.Duration);
            }
            _barLineChronons = set;
        }

        /// <summary>
        /// Draws the black cap on whichever of the note's two drawn edges sits on a bar
        /// line. The caps are not hit-test visible — a hittable sliver at the right edge
        /// would swallow the stretch grab (D106).
        /// </summary>
        /// <summary>
        /// Caps the drawn edges of one note. Takes the voice, pitch and onset rather
        /// than a <see cref="ZyNote"/> because an a-metric note (<see cref="ZyAMNote"/>)
        /// is capped by the same rule: the rule is written over DRAWN rectangles and
        /// never reads a tie flag, so it says the same thing on an a-metric channel —
        /// two rectangles of one pitch meeting at a line are two notes, and one
        /// rectangle running over the line is one note. A-metric notes never tie, so
        /// there the caps distinguish two abutting notes from one long one, which is
        /// the same ambiguity in a channel that has no ties to explain it.
        /// </summary>
        private void DrawUntiedBarLineEndCaps(
            int channel, int midi, ulong startAbs, double x, double w, double y, double h, ulong dur)
        {
            if (_barLineChronons == null || _barLineChronons.Count == 0) return;

            var (capLeft, capRight) = UntiedBarLineEdges(
                channel, midi, startAbs, dur,
                _barLineChronons, _drawnNoteStarts, _drawnNoteEnds);

            if (capLeft) AddEndCap(x, y, h);
            if (capRight) AddEndCap(x + w - 1.0, y, h);
        }

        /// <summary>
        /// Which of a drawn note's two edges take the black cap: an edge sitting on a bar
        /// line that another drawn note of the SAME VOICE and SAME PITCH abuts from the
        /// other side. Two such notes are untied: the edge sets leave out the edges a tie
        /// joins (<see cref="RebuildDrawnNoteEdgeSets"/>), so no tie flag is read here.
        /// A note that merely stops at a line takes no cap, nor does one meeting a
        /// different pitch there. Position 0 opens the piece and takes none either.
        /// </summary>
        internal static (bool Left, bool Right) UntiedBarLineEdges(
            int channel, int midi, ulong startAbs, ulong drawnDuration,
            HashSet<ulong>? barLines,
            HashSet<(int Channel, int Midi, ulong Pos)>? drawnStarts,
            HashSet<(int Channel, int Midi, ulong Pos)>? drawnEnds)
        {
            if (barLines == null || barLines.Count == 0 || drawnDuration == 0)
                return (false, false);

            ulong endAbs = startAbs + drawnDuration;

            bool left = startAbs > 0
                        && barLines.Contains(startAbs)
                        && drawnEnds != null
                        && drawnEnds.Contains((channel, midi, startAbs));

            bool right = barLines.Contains(endAbs)
                         && drawnStarts != null
                         && drawnStarts.Contains((channel, midi, endAbs));

            return (left, right);
        }

        private void AddEndCap(double left, double top, double height)
        {
            var cap = new Rectangle
            {
                Width = 1.0,
                Height = height,
                Fill = Brushes.Black,
                IsHitTestVisible = false,
                SnapsToDevicePixels = true
            };
            NotesCanvas.Children.Add(cap);
            Canvas.SetLeft(cap, left);
            Canvas.SetTop(cap, top);
        }

        #endregion

        private static bool IsSourceWordStale(ChannelEvent evt)
        {
            // Any surface event that carries a source-word link participates in its
            // word's stale state — notes AND the breath/cadence rests now stamped
            // with the preceding word's id (ISS-075). A rest sharing its word's
            // amber overlay is the visible signal that it belongs to that node.
            if (evt.ProgenitorLink is not { } link || string.IsNullOrEmpty(link.SourceWordId))
                return false;

            var mainWindow = Application.Current?.Windows
                .OfType<MainWindow>()
                .FirstOrDefault(w => w.IsActive)
                ?? Application.Current?.MainWindow as MainWindow;

            return mainWindow?.IsWordSurfaceStale(link.SourceWordId) == true;
        }

        private void RenderRest(ChannelEvent rest, int anchorMidi, double pxPerChronon, double rowH, bool isWorkspaceEvent = false)
        {
            if (anchorMidi < VisiblePitchMin || anchorMidi > VisiblePitchMax) return;

            double x = rest.AbsoluteStartTime * pxPerChronon;
            double w = Math.Max(1.0, rest.MetricChronons!.Value * pxPerChronon);
            if (OutsideDrawWindow(x, w)) return;

            int idx = VisiblePitchMax - anchorMidi;
            double y = idx * rowH + 1;
            double h = Math.Max(2.0, rowH - 2);

            // Selected or not, a rest keeps its WHITE vertical bars — that pattern is
            // what says "rest". The gaps between them are completely transparent, so a
            // note stacked under the rest shows its own channel colour through them.
            Brush fill = CreateVerticalBarBrush(
                RestBarColor, RestArtifactSpacerColor(rest), w);
            Brush stroke = Brushes.Transparent;
            double strokeThickness = 0;

            var rect = new Rectangle
            {
                Width = w,
                Height = h,
                Fill = fill,
                Stroke = stroke,
                StrokeThickness = strokeThickness,
                Opacity = RestArtifactOpacity,
                IsHitTestVisible = true,
                Cursor = Cursors.Hand,
                Tag = rest
            };
            if (_selectedEvents.Contains(rest)) _selectedRects.Add(rect);
            rect.MouseLeftButtonDown += NonNoteRect_MouseLeftButtonDown;
            rect.MouseRightButtonUp += NonNoteRect_MouseRightButtonUp;
            NotesCanvas.Children.Add(rect);
            Canvas.SetLeft(rect, x);
            Canvas.SetTop(rect, y);

            // A breath/cadence rest now carries the preceding word's provenance, so
            // it wears that word's amber stale overlay exactly as the word's notes
            // do — the rest is a visible part of its node (ISS-075).
            if (IsSourceWordStale(rest))
            {
                var overlay = new Rectangle
                {
                    Width = w,
                    Height = h,
                    Fill = new SolidColorBrush(Color.FromArgb(90, 255, 176, 0)),
                    Stroke = new SolidColorBrush(Color.FromRgb(255, 176, 0)),
                    StrokeThickness = 1,
                    IsHitTestVisible = false
                };
                NotesCanvas.Children.Add(overlay);
                Canvas.SetLeft(overlay, x);
                Canvas.SetTop(overlay, y);
            }
        }

        /// <summary>
        /// Returns middle C (MIDI 60) if that lane is not occupied by another channel,
        /// otherwise searches outward for the nearest unoccupied pitch.
        /// </summary>
        private static int FindFallbackAnchorPitch(int channel, Dictionary<int, int> lastNotePitchByChannel)
        {
            const int middleC = 60;
            var occupiedPitches = new HashSet<int>(
                lastNotePitchByChannel
                    .Where(kv => kv.Key != channel)
                    .Select(kv => kv.Value));

            if (!occupiedPitches.Contains(middleC))
                return middleC;

            // Search outward from middle C for the nearest unoccupied pitch
            for (int offset = 1; offset <= 127; offset++)
            {
                int above = middleC + offset;
                if (above <= 127 && !occupiedPitches.Contains(above))
                    return above;
                int below = middleC - offset;
                if (below >= 0 && !occupiedPitches.Contains(below))
                    return below;
            }

            return middleC;
        }

        /// <summary>
        /// Draws an artifact. Takes <see cref="ChannelEvent"/> rather than
        /// <see cref="ZyArtifact"/> so the a-metric artifact (<see cref="ZyAMArtifact"/>,
        /// a sibling type and not a subclass) is drawn by the same method and cannot
        /// drift from it.
        /// </summary>
        private void RenderArtifact(ChannelEvent artifact, int anchorMidi, double pxPerChronon, double rowH, bool isWorkspaceEvent = false)
        {
            if (anchorMidi < VisiblePitchMin || anchorMidi > VisiblePitchMax) return;

            double x = artifact.AbsoluteStartTime * pxPerChronon;
            double w = Math.Max(1.0, artifact.MetricChronons!.Value * pxPerChronon);
            if (OutsideDrawWindow(x, w)) return;

            int idx = VisiblePitchMax - anchorMidi;
            double y = idx * rowH + 1;
            double h = Math.Max(2.0, rowH - 2);

            // As with a rest: the GRAY bars are what says "artifact" and stay in every
            // condition, and the gaps between them are completely transparent so
            // anything stacked underneath shows through.
            Brush fill = CreateVerticalBarBrush(
                ArtifactBarColor, RestArtifactSpacerColor(artifact), w);
            Brush? stroke = null;
            double strokeThickness = 0;
            double opacity = RestArtifactOpacity;

            var rect = new Rectangle
            {
                Width = w,
                Height = h,
                Fill = fill,
                Opacity = opacity,
                IsHitTestVisible = true,
                Cursor = Cursors.Hand,
                Tag = artifact
            };
            if (stroke != null)
            {
                rect.Stroke = stroke;
                rect.StrokeThickness = strokeThickness;
            }
            if (_selectedEvents.Contains(artifact)) _selectedRects.Add(rect);
            rect.MouseLeftButtonDown += NonNoteRect_MouseLeftButtonDown;
            rect.MouseRightButtonUp += NonNoteRect_MouseRightButtonUp;
            NotesCanvas.Children.Add(rect);
            Canvas.SetLeft(rect, x);
            Canvas.SetTop(rect, y);
        }

        /// <summary>
        /// The bar color of a REST: white (D265, 2026-08-29 — "make them white bars
        /// with alternating completely transparent bars so we can see the note color
        /// below"). Was yellow until that date.
        /// </summary>
        internal static readonly Color RestBarColor = Colors.White;

        /// <summary>
        /// The bar color of an ARTIFACT: gray (D265, 2026-08-29 — "artifacts should be
        /// gray bars alternating with completely transparent bars"). Was cyan until
        /// that date.
        /// </summary>
        internal static readonly Color ArtifactBarColor = Colors.Gray;

        /// <summary>
        /// The bar color for one event: <see cref="RestBarColor"/> for a rest of either
        /// kind, <see cref="ArtifactBarColor"/> for an artifact of either kind. The
        /// a-metric types are siblings, not subclasses, so both names are spelled out.
        /// </summary>
        internal static Color RestArtifactBarColor(ChannelEvent evt)
            => evt is ZyRest or ZyAMRest ? RestBarColor : ArtifactBarColor;

        /// <summary>
        /// Rests and artifacts draw at FULL opacity (D265, 2026-08-29). They used to
        /// draw at 0.90, which tinted the bars themselves with whatever lay under them;
        /// the see-through is now carried entirely by the transparent gaps.
        /// </summary>
        internal const double RestArtifactOpacity = 1.0;

        /// <summary>
        /// The color of the gaps between a rest's or an artifact's vertical bars:
        /// COMPLETELY TRANSPARENT normally (D265, 2026-08-29 — so a note stacked under
        /// the rest or artifact shows its own channel color through the gaps), and the
        /// highlight WHITE when the event is selected (D111, 2026-08-07 — "when a rest
        /// or an artifact is highlighted, their black bars turn white"). The bars
        /// themselves keep their color in both states.
        /// </summary>
        internal static Color RestArtifactSpacerColor(bool isSelected)
            => isSelected ? NoteChannelColors.HighlightColor : Colors.Transparent;

        /// <summary>D111 first amendment: the width, in WPF units, of the black edge at each end of a selected note.</summary>
        internal const double SelectedNoteEdgeWidth = 1.0;

        /// <summary>
        /// D111 first amendment (his order 2026-11-22: "Have selected notes have black left and
        /// right-side borders, no top or bottom borders"): a selected note is white with a black
        /// edge at its left end and at its right end and no outline along its top or bottom, so
        /// selected notes that touch — a note decomposed into eighths — still show where each
        /// ends. A note too narrow to hold both edges and some white between them
        /// (<see cref="SelectedNoteEdgeWidth"/> × 3) stays plain white. Built for the width given;
        /// <see cref="PaintSelectedNote"/> builds it again when the rectangle's width changes.
        /// </summary>
        internal static Brush SelectedNoteFill(double width)
        {
            if (double.IsNaN(width) || width < 3 * SelectedNoteEdgeWidth) return HighlightBrush;
            double edge = SelectedNoteEdgeWidth / width;
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0),
                MappingMode = BrushMappingMode.RelativeToBoundingBox
            };
            Color white = NoteChannelColors.HighlightColor;
            brush.GradientStops.Add(new GradientStop(Colors.Black, 0));
            brush.GradientStops.Add(new GradientStop(Colors.Black, edge));
            brush.GradientStops.Add(new GradientStop(white, edge));
            brush.GradientStops.Add(new GradientStop(white, 1 - edge));
            brush.GradientStops.Add(new GradientStop(Colors.Black, 1 - edge));
            brush.GradientStops.Add(new GradientStop(Colors.Black, 1));
            brush.Freeze();
            SelectedNoteFills.AddOrUpdate(brush, SelectedFillMark);
            return brush;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Brush, object> SelectedNoteFills = new();
        private static readonly object SelectedFillMark = new();

        /// <summary>D111 first amendment: gives a note's rectangle the selected look — white,
        /// black left and right edges, no outline (<see cref="SelectedNoteFill"/>).</summary>
        internal static void PaintSelectedNote(Rectangle rect)
        {
            rect.Fill = SelectedNoteFill(rect.Width);
            rect.Stroke = null;
            rect.StrokeThickness = 0;
            rect.SizeChanged -= SelectedNoteRect_SizeChanged;
            rect.SizeChanged += SelectedNoteRect_SizeChanged;
        }

        /// <summary>A selected note stretched (or a chord's tone carried with it) keeps its
        /// edges one unit wide: the fill is built again for the new width while it is still the
        /// selected fill.</summary>
        private static void SelectedNoteRect_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (sender is not Rectangle r || !e.WidthChanged || r.Fill == null) return;
            bool selectedFill = SelectedNoteFills.TryGetValue(r.Fill, out _)
                || (ReferenceEquals(r.Fill, HighlightBrush) && r.Stroke == null);
            if (selectedFill) r.Fill = SelectedNoteFill(e.NewSize.Width);
        }

        private Color RestArtifactSpacerColor(ChannelEvent evt)
            => RestArtifactSpacerColor(_selectedEvents.Contains(evt));

        // One brush per colour pair, built once and frozen: the bar pattern is an
        // absolute tile, so the rectangle's width never entered into it, yet a new brush
        // was built for every rest and artifact on every draw — some 7,000 of them for a
        // symphony movement (his report 2026-10-11).
        private static readonly Dictionary<(Color Bar, Color Spacer), DrawingBrush> VerticalBarBrushes = new();

        private static DrawingBrush CreateVerticalBarBrush(Color barColor, Color spacerColor, double regionWidth)
        {
            var key = (barColor, spacerColor);
            if (!VerticalBarBrushes.TryGetValue(key, out var brush))
            {
                brush = BuildVerticalBarBrush(barColor, spacerColor);
                VerticalBarBrushes[key] = brush;
            }
            return brush;
        }

        private static DrawingBrush BuildVerticalBarBrush(Color barColor, Color spacerColor)
        {
            const double barWidth = 4.0;
            const double spacerWidth = 4.0;
            double tileWidth = barWidth + spacerWidth;

            var drawing = new DrawingGroup();
            drawing.Children.Add(new GeometryDrawing(
                new SolidColorBrush(spacerColor),
                null,
                new RectangleGeometry(new Rect(0, 0, tileWidth, 1))));
            drawing.Children.Add(new GeometryDrawing(
                new SolidColorBrush(barColor),
                null,
                new RectangleGeometry(new Rect(0, 0, barWidth, 1))));

            var brush = new DrawingBrush(drawing)
            {
                TileMode = TileMode.Tile,
                Stretch = Stretch.None,
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(0, 0, tileWidth, 1)
            };
            brush.Freeze();
            return brush;
        }

        private static DrawingBrush CreateCrossHatchBrush(Color lineColor, Color backgroundColor)
        {
            const double tileSize = 8.0;

            var bgBrush = new SolidColorBrush(backgroundColor);
            var lineBrush = new SolidColorBrush(lineColor);
            bgBrush.Freeze();
            lineBrush.Freeze();

            var pen = new Pen(lineBrush, 1.0);
            pen.Freeze();

            var drawing = new DrawingGroup();
            drawing.Children.Add(new GeometryDrawing(
                bgBrush,
                null,
                new RectangleGeometry(new Rect(0, 0, tileSize, tileSize))));

            drawing.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(0, tileSize), new Point(tileSize, 0))));
            drawing.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(0, 0), new Point(tileSize, tileSize))));

            var brush = new DrawingBrush(drawing)
            {
                TileMode = TileMode.Tile,
                Stretch = Stretch.None,
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(0, 0, tileSize, tileSize)
            };
            brush.Freeze();
            return brush;
        }

        private void NonNoteRect_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Rectangle rect) return;

            var markerVm = GetPianoRollViewModel();
            if (markerVm != null && markerVm.CurrentMarkerMode == MarkerMode.Channel)
            {
                // Marker mode: a click landing on a rest/artifact places the marker instead of
                // selecting the event (the whole lane is a placement surface).
                if (IsMarkerTargetLane(markerVm))
                    PlaceChannelMarkerAtPoint(e.GetPosition(NotesCanvas), markerVm);
                e.Handled = true;
                return;
            }

            // Ctrl+click on a rest or an artifact places a note, exactly as on empty canvas
            // (his report 2026-11-03: in a blank asset the bars are filled with rests drawn
            // along middle C, and "control-clicking selects the rest rather than placing a
            // note"). The note carves its room out of the rest, as everywhere. An a-metric
            // NOTE also arrives here and is left to select as before.
            if (markerVm != null && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)
                && TakesCtrlClickNote(rect.Tag))
            {
                TryCreateNoteAtClick(e.GetPosition(NotesCanvas), markerVm);
                e.Handled = true;
                return;
            }

            // Single click: select the event
            if (rect.Tag is ChannelEvent evt)
            {
                Focus();
                SelectByClick(rect, evt);
                // A stamped breath/cadence rest reveals its owning word node in the
                // Navigator, exactly as a note click does — so the rest reads as a
                // visible part of its node (ISS-075). A rest cannot ride
                // SelectedNote (it is not a ZyNote), so push its link directly.
                GetPianoRollView()?.SyncSelectionFromNonNoteEvent(evt);
                e.Handled = true;
                // D460 third amendment (his order 2026-12-15): a double-click opens the Event
                // Data window, on a rest and an artifact as on a note.
                if (OpensEventData(e)) OpenEventDataByDoubleClick(evt);
            }
        }

        /// <summary>D460 third amendment: the second press of a double-click with no key held.</summary>
        private static bool OpensEventData(MouseButtonEventArgs e)
            => e.ClickCount == 2 && Keyboard.Modifiers == ModifierKeys.None;

        /// <summary>
        /// D460 third amendment (his order 2026-12-15: "have the Event Properties dialog pop up
        /// on a double-click on a note"): the Event Data window on one event, and, for a note,
        /// its source word in the Navigator when "Link to Navigator tree" is on. Called by the
        /// double-click here and in the Notation.
        /// </summary>
        internal void OpenEventDataByDoubleClick(ChannelEvent evt)
        {
            TryOpenEventDialog(evt);
            if (evt is ZyNote note) FindAncestor<PianoRollView>(this)?.RequestNavigatorHighlightForNote(note);
        }

        private double GetPixelsPerChronon() => PixelsPerUnit / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        #endregion

        #region Colors
        // The color math lives in NoteChannelColors (shared since 2026-08-04,
        // ruling D100 — the cursor-chord window marks its root-position tones
        // with these same channel colors); the lane keeps only its frozen
        // brush caches.
        private SolidColorBrush GetChannelFill(int channel)
        {
            if (_channelFillCache.TryGetValue(channel, out var b)) return b;
            var br = new SolidColorBrush(NoteChannelColors.FillColor(channel));
            br.Freeze(); _channelFillCache[channel] = br; return br;
        }
        private SolidColorBrush GetChannelStroke(int channel)
        {
            if (_channelStrokeCache.TryGetValue(channel, out var b)) return b;
            var br = new SolidColorBrush(NoteChannelColors.StrokeColor(channel));
            br.Freeze(); _channelStrokeCache[channel] = br; return br;
        }
        #endregion

        #region Interaction
        private void NoteRect_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // ISS-159: the rectangle carries a ZyNote or a ZyChord. A chord's every
            // notehead is tagged with the chord, so whichever one is pressed, the
            // gesture below acts on the chord as one whole thing.
            if (sender is not Rectangle rect) return;
            var note = rect.Tag as ZyNote;
            var chord = rect.Tag as ZyChord;
            if (note == null && chord == null) return;
            ChannelEvent dragged = (ChannelEvent?)note ?? chord!;

            // D381, Edit Chord mode: on the chord in edit only the selected note moves,
            // up and down; the chord's other notes are fixed and a press on one does
            // nothing. A press on anything else leaves the mode and then acts as usual.
            if (_editChord != null)
            {
                if (chord != null && ReferenceEquals(chord, _editChord))
                {
                    if (_selectedChordTone is { } editing
                        && ReferenceEquals(editing.Chord, chord)
                        && PitchOfRectangle(rect) == editing.Tone.MidiNoteNum)
                        BeginToneDrag(rect, e);
                    e.Handled = true;
                    return;
                }
                ExitChordEdit();
            }

            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
            {
                // Alt-Click on a note = channel selection: enter channel-marker mode for the
                // note's channel (other channels dim), open its Channel Properties dialog,
                // and open the keypad (MARKERS palette) near the click.
                EnterChannelSelectionFromEvent(dragged, e);
                e.Handled = true;
                return;
            }
            var markerVm = GetPianoRollViewModel();
            if (markerVm != null && markerVm.CurrentMarkerMode == MarkerMode.Channel)
            {
                // Marker mode: a click that happens to land ON a note still places the marker
                // (the whole lane is a placement surface, not just the empty background).
                if (IsMarkerTargetLane(markerVm))
                    PlaceChannelMarkerAtPoint(e.GetPosition(NotesCanvas), markerVm);
                e.Handled = true;
                return;
            }

            // D460 first amendment (his order 2026-11-07, amending D178's gesture): a
            // DOUBLE-click on a chord notehead selects that ONE tone inside the chord and
            // arms its vertical drag; the chord's other tones are frozen. Shift no longer
            // picks a tone: on a chord, as on a plain note, a Shift-click adds it to the
            // selection (the release path below). The chord's Event Data window opens
            // from the right-click menu's Properties.
            if (chord != null && e.ClickCount == 2)
            {
                if (ChordToneAtPitch(chord, PitchOfRectangle(rect)) is { } pressedTone)
                {
                    SelectChordTone(rect, chord, pressedTone);
                    BeginToneDrag(rect, e);
                }
                e.Handled = true;
                return;
            }

            // D178: a plain press on the tone already selected grabs THAT tone, not the
            // whole chord — select first (double-click, D460 first amendment), then drag.
            if (chord != null
                && _selectedChordTone is { } current
                && ReferenceEquals(current.Chord, chord)
                && PitchOfRectangle(rect) == current.Tone.MidiNoteNum)
            {
                BeginToneDrag(rect, e);
                e.Handled = true;
                return;
            }

            // D460 third amendment (his order 2026-12-15): a double-click on a note opens the
            // Event Data window. The first click of the two has selected the note.
            if (note != null && OpensEventData(e))
            {
                OpenEventDataByDoubleClick(note);
                e.Handled = true;
                return;
            }

            _clickStart = e.GetPosition(NoteCanvas);
            _pendingDrag = true;
            // The pressed rectangle's own row is the pitch grabbed. For a note that is
            // its pitch; for a chord it is the pitch of the notehead under the pointer,
            // which is the one the drag has to track.
            _dragInitialPitch = note?.MidiNoteNum ?? PitchOfRectangle(rect);
            // D106: the right-edge zone stretches the note's length instead of moving
            // it. Only the visible right END of a logical note offers this — a segment
            // that ties forward keeps the move gesture (see CanStretchFromRightEdge).
            // A chord is not offered the stretch at all (ISS-159): the stretch path
            // walks tie chains and a chord ties to nothing, so its whole rectangle
            // keeps the move gesture.
            if (note != null && CanStretchFromRightEdge(note) && IsInRightEdgeZone(rect, note, e))
            {
                _pendingDrag = false;
                BeginNoteStretch(rect, note, fromLeft: false);
                e.Handled = true;
                return;
            }
            // D106 fourth amendment (2026-10-08): the left-edge zone stretches the
            // note from its START, the end staying put. Only the visible left
            // beginning of a logical note offers it — a segment tied from the left
            // keeps the move gesture (see CanStretchFromLeftEdge).
            if (note != null && CanStretchFromLeftEdge(note) && IsInLeftEdgeZone(rect, note, e))
            {
                _pendingDrag = false;
                BeginNoteStretch(rect, note, fromLeft: true);
                e.Handled = true;
                return;
            }
            // His order 2026-10-20: a chord is stretched by its edges as a note is.
            if (chord != null && TryBeginChordStretch(rect, chord, e))
            {
                _pendingDrag = false;
                e.Handled = true;
                return;
            }

            // D219: Ctrl held at the press makes this drag a COPY — the events stay
            // where they are and fresh copies are written at the drop. Read here and
            // not at the release, so letting Ctrl go mid-drag cannot silently turn a
            // copy into a move. (Ctrl+Click on the empty grid still creates a note;
            // that handler returns early for a click that landed on a rectangle, so
            // the two gestures never meet.)
            _dragIsCopy = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);

            _dragRect = rect;
            _dragEvent = dragged;
            _dragStart = _clickStart;
            _origTop = Canvas.GetTop(rect);
            _origLeft = Canvas.GetLeft(rect);
            _origStartChronons = dragged.AbsoluteStartTime;
            _origMidi = _dragInitialPitch;
            _origStroke = rect.Stroke;
            _origStrokeThickness = rect.StrokeThickness;

            // ISS-159: a chord's other noteheads travel with the one pressed.
            _chordDragRects.Clear();
            if (chord != null) CaptureChordDragRects(chord);

            // If the dragged note is part of a multi-selection, capture each selected
            // event's starting position so the whole group translates together.
            // Look up the live rect for each selected event from NotesCanvas.Children
            // rather than _selectedRects, because the cached list can hold stale
            // references after an intervening RenderNotes() (e.g., size/viewport
            // changes) — those stale rects are no longer in the visual tree and
            // Canvas.SetLeft on them produces no visible movement.
            //
            // ISS-159: a chord is dragged on its own, never as a group member. It is
            // drawn as several rectangles for one event, which this map — one rectangle
            // per event — cannot represent, and it takes rigid transposition where the
            // group takes the D142 degree rule. A chord sitting in a multi-selection
            // therefore stays put while the notes around it move.
            _groupDragOrigins.Clear();
            if (chord == null && _selectedEvents.Contains(dragged) && _selectedEvents.Count > 1)
            {
                var liveRectByEvent = new Dictionary<ChannelEvent, Rectangle>();
                foreach (var child in NotesCanvas.Children)
                {
                    if (child is Rectangle childRect && childRect.Tag is ChannelEvent ce and not ZyChord)
                        liveRectByEvent[ce] = childRect;
                }
                foreach (var sel in _selectedEvents)
                {
                    if (sel is ZyChord) continue;
                    liveRectByEvent.TryGetValue(sel, out var selRect);
                    double leftPx = selRect != null ? Canvas.GetLeft(selRect) : 0.0;
                    double topPx = selRect != null ? Canvas.GetTop(selRect) : 0.0;
                    _groupDragOrigins[sel] = (sel.AbsoluteStartTime, leftPx, topPx, selRect);
                }
            }

            // D142: resolve the governing pitch context once per drag. Asset mode
            // reads the loaded melody asset (mode + finalis when chant-generated);
            // composition mode walks the ruled chain — channel marker, master
            // marker, the channel's melody resource, the idiom.
            _dragPitchContext = null;
            _dragContextBrokenReason = null;
            _groupDragPitches.Clear();
            _dragChannelContexts.Clear();
            _dragChannelPitches.Clear();
            foreach (var kv in _groupDragOrigins)
            {
                if (NoteTransposition.PitchOf(kv.Key) is int gp)
                {
                    _groupDragPitches.Add(gp);
                    if (!_dragChannelPitches.TryGetValue(kv.Key.Channel, out var perChannel))
                        _dragChannelPitches[kv.Key.Channel] = perChannel = new List<int>();
                    perChannel.Add(gp);
                }
            }
            var ctxVm = GetPianoRollViewModel();

            // D219: one context per channel the drag touches. In asset mode there is a
            // single workspace governed by the loaded asset, so every channel takes
            // the same answer; in composition mode each channel walks the D142 chain
            // on its own — its own key-signature marker, the master marker, its melody
            // resource, the idiom. The first channel found to carry broken explicit
            // data refuses the whole gesture at release, as it always has.
            var ctxEvent = _groupDragOrigins.Count > 0
                ? _groupDragOrigins.Keys.OrderBy(k => k.AbsoluteStartTime).First()
                : dragged;
            var touchedChannels = _groupDragOrigins.Count > 0
                ? _groupDragOrigins.Keys.Select(k => k.Channel).Distinct().OrderBy(c => c).ToList()
                : new List<int> { dragged.Channel };
            foreach (int ch in touchedChannels)
            {
                string? brokenForChannel;
                var resolved = ctxVm != null && ctxVm.IsInputMode
                    ? PitchContextResolver.ResolveForAsset(ctxVm.SourceAssetTemplate, out brokenForChannel)
                    : PitchContextResolver.Resolve(ctxVm?.Composition, ch,
                        EarliestDraggedStartOnChannel(ch, ctxEvent), out brokenForChannel);
                if (brokenForChannel != null)
                {
                    _dragContextBrokenReason ??= brokenForChannel;
                    continue;
                }
                _dragChannelContexts[ch] = resolved ?? PitchContextResolver.NeutralChromatic();
            }
            _dragPitchContext = _dragChannelContexts.TryGetValue(dragged.Channel, out var pressedCtx)
                ? pressedCtx
                : (_dragContextBrokenReason == null ? PitchContextResolver.NeutralChromatic() : null);

            try { rect.CaptureMouse(); } catch { }
            rect.Stroke = HighlightBrush; rect.StrokeThickness = 2;
            // Play note immediately on click so the user hears what they grabbed. For a
            // chord that is the notehead pressed, at that tone's own velocity.
            int grabbedVelocity = note != null
                ? EffectiveVelocity(note)
                : ChordToneVelocity(chord!, _dragInitialPitch);
            SoundPreviewPitch(dragged, _dragInitialPitch, grabbedVelocity);
            Focus();
            e.Handled = true;
        }

        /// <summary>
        /// The absolute start time the pitch context is resolved AT for one channel in
        /// a drag (D219). A pitch declaration can change part-way through a piece — a
        /// key-signature marker sits at a time — so each channel resolves at the start
        /// of its own earliest dragged event rather than at the group's earliest, which
        /// may lie on a different channel entirely. Falls back to
        /// <paramref name="fallback"/>'s start when the channel has no captured member.
        /// </summary>
        private ulong EarliestDraggedStartOnChannel(int channel, ChannelEvent fallback)
        {
            ulong earliest = ulong.MaxValue;
            foreach (var key in _groupDragOrigins.Keys)
                if (key.Channel == channel && key.AbsoluteStartTime < earliest)
                    earliest = key.AbsoluteStartTime;
            return earliest == ulong.MaxValue ? fallback.AbsoluteStartTime : earliest;
        }

        /// <summary>
        /// The pitch a drawn rectangle stands at, read back from the row it occupies.
        /// A chord's noteheads are all tagged with the chord rather than with the note
        /// inside them (ISS-159), so the row is what says which tone was pressed.
        /// </summary>
        private int PitchOfRectangle(Rectangle rect)
        {
            double rowH = NoteHeight * VerticalScale;
            if (rowH <= 0) return VisiblePitchMax;
            double top = Canvas.GetTop(rect);
            if (double.IsNaN(top)) return VisiblePitchMax;
            int indexFromTop = (int)Math.Round(Math.Max(0, (top - 1) / rowH));
            indexFromTop = Math.Max(0, Math.Min(VisiblePitchCount - 1, indexFromTop));
            return VisiblePitchMax - indexFromTop;
        }

        /// <summary>
        /// The velocity of the chord tone standing at <paramref name="midi"/>, or the
        /// chord's first tone's velocity when no tone stands there. Used for the drag
        /// preview so a grabbed notehead sounds at its own velocity.
        /// </summary>
        private static int ChordToneVelocity(ZyChord chord, int midi)
        {
            foreach (var tone in chord.Notes)
                if (tone.MidiNoteNum == midi) return tone.EffectiveVelocity;
            return chord.Notes.Count > 0 ? chord.Notes[0].EffectiveVelocity : 80;
        }

        /// <summary>
        /// Captures every rectangle on the canvas tagged with <paramref name="chord"/> —
        /// the whole notehead stack — with its starting position and the pitch it stands
        /// at, so a drag translates the stack as one thing (ISS-159).
        /// </summary>
        private void CaptureChordDragRects(ZyChord chord)
        {
            foreach (var child in NotesCanvas.Children)
            {
                if (child is not Rectangle r || !ReferenceEquals(r.Tag, chord)) continue;
                double left = Canvas.GetLeft(r);
                double top = Canvas.GetTop(r);
                if (double.IsNaN(left) || double.IsNaN(top)) continue;
                _chordDragRects.Add((r, left, top, PitchOfRectangle(r)));
            }
        }

        /// <summary>The chord's tone standing at <paramref name="midi"/>, or null.</summary>
        private static ZyNote? ChordToneAtPitch(ZyChord chord, int midi)
        {
            foreach (var tone in chord.Notes)
                if (tone.MidiNoteNum == midi) return tone;
            return null;
        }

        /// <summary>
        /// The note a rectangle on the notes canvas stands for: a plain note's rectangle
        /// is tagged with the note; a chord's noteheads are all tagged with the CHORD
        /// (ISS-159), so the tone is read from the chord by the pitch the rectangle
        /// stands at. Null for a rest, an artifact, or a chord notehead at a pitch no
        /// tone holds (which happens mid-drag). His report 2026-10-10: hovering a chord's
        /// notehead showed no note data, the hover having looked only for note-tagged
        /// rectangles.
        /// </summary>
        private ZyNote? NoteOfRectangle(Rectangle rect) => rect.Tag switch
        {
            ZyNote note => note,
            ZyChord chord => ChordToneAtPitch(chord, PitchOfRectangle(rect)),
            _ => null
        };

        /// <summary>
        /// The event a rectangle stands for in the HOVER label: the note of a plain
        /// note's rectangle or of a chord's notehead (<see cref="NoteOfRectangle"/>), or
        /// a rest or an artifact of either kind, which the lane draws at its anchor
        /// pitch. His order 2026-10-17: "note info on hover should show both rests and
        /// notes that are being hovered over" (D371), and the same day, of the gray
        /// bars a MIDI import leaves between notes, which are artifacts: "It should
        /// show the rests and the notes that are active at that point" (D371 first
        /// amendment). Null for a chord notehead at a pitch no tone holds.
        /// </summary>
        private ChannelEvent? HoverEventOfRectangle(Rectangle rect) => rect.Tag switch
        {
            ZyRest rest => (ChannelEvent)rest,
            ZyAMRest amRest => (ChannelEvent)amRest,
            ZyArtifact artifact => (ChannelEvent)artifact,
            ZyAMArtifact amArtifact => (ChannelEvent)amArtifact,
            _ => NoteOfRectangle(rect)
        };

        /// <summary>
        /// D178: makes ONE tone of a committed chord the selection. Any whole-event
        /// selection is dropped first; only this tone's rectangle whitens — the chord's
        /// other tones keep their channel colour, which is the visible sign that they are
        /// frozen. The tone is the chord's own data, not an event in a bar, so nothing is
        /// written into the ViewModel's SelectedNote — the keypad's note commands must
        /// never act on it as though it were a note in the lane.
        /// </summary>
        // D562: rect is null when the tone was chosen in the Notation; the redraw that follows paints it.
        private void SelectChordTone(Rectangle? rect, ZyChord chord, ZyNote tone)
        {
            ClearSelection();
            SetSelectedChordTone((chord, tone));
            if (rect == null) return;
            PaintSelectedNote(rect);   // D111 first amendment
            if (!_selectedRects.Contains(rect)) _selectedRects.Add(rect);
        }

        /// <summary>
        /// D381: the chord in Edit Chord mode, or null. While it is set, the note named by
        /// <see cref="_selectedChordTone"/> is the one that moves and the chord's other
        /// notes are drawn fixed (a dimmed channel colour with white bars).
        /// </summary>
        private ZyChord? _editChord;

        /// <summary>
        /// D381, his order 2026-10-19: "Edit Chord" on a chord note's right-click menu.
        /// The note right-clicked stays selected (white) and is the only one that moves,
        /// up and down; the others are fixed. The keypad opens on its Chords palette and
        /// the chord-at-the-cursor window opens beside the chord, both following the chord
        /// as it changes.
        /// </summary>
        private void EnterChordEdit(Rectangle? rect, ZyChord chord, ZyNote tone)
        {
            SelectChordTone(rect, chord, tone);
            _editChord = chord;
            RenderContent();

            var vm = GetPianoRollViewModel();
            vm?.SetChordInEdit(chord);
            FindAncestor<PianoRollView>(this)?.ShowChordEditCompanions(chord, this);
            if (vm != null)
                vm.StatusText = $"Editing the chord: drag {tone.GetNoteName()} up or down. Esc or a click elsewhere ends it.";
            LogChordEdit("Edit Chord", chord);
        }

        /// <summary>D381 second amendment: Enter ends Edit Chord mode as Esc does — the edit and the selection end together.</summary>
        internal void EndChordEdit()
        {
            if (_editChord != null) ClearSelection();
        }

        /// <summary>
        /// Leaves Edit Chord mode. The chord's notes are repainted where they stand, not
        /// re-rendered, because this runs at the start of a press whose rectangle must
        /// stay on the canvas.
        /// </summary>
        private void ExitChordEdit()
        {
            if (_editChord is not { } chord) return;
            _editChord = null;

            foreach (var child in NotesCanvas.Children)
            {
                if (child is not Rectangle r || !ReferenceEquals(r.Tag, chord)) continue;
                if (_selectedRects.Contains(r)) continue;
                r.Fill = GetChannelFill(chord.Channel);
                r.Stroke = GetChannelStroke(chord.Channel);
                r.StrokeThickness = 1;
                r.Cursor = Cursors.SizeAll;
            }

            var vm = GetPianoRollViewModel();
            if (vm != null && ReferenceEquals(vm.ChordInEdit, chord)) vm.SetChordInEdit(null);
            LogChordEdit("Chord edit ended", chord);
        }

        /// <summary>
        /// D381: after a note of the chord in edit has moved, the chord's root and
        /// inversion are read again from its pitches when it is a standard triad or
        /// seventh chord (left as they were otherwise), and the keypad and the
        /// chord-at-the-cursor window are told.
        /// </summary>
        private void ChordInEditChanged(ZyChord chord)
        {
            if (Services.Chords.ChordRecognition.Recognize(
                    chord.Notes.Select(n => n.MidiNoteNum).ToList()) is { } read)
            {
                chord.RootMidiNoteNum = read.RootMidiNoteNum;
                chord.Inversion = read.Inversion;
            }
            GetPianoRollViewModel()?.NotifyChordInEditChanged();
            FindAncestor<PianoRollView>(this)?.ShowChordEditCompanions(chord, this, place: false);
            LogChordEdit("Chord now", chord);
        }

        private void LogChordEdit(string what, ZyChord chord)
        {
            try
            {
                var pitches = chord.Notes.Select(n => n.MidiNoteNum).OrderBy(p => p).ToList();
                var read = Services.Chords.ChordRecognition.Recognize(pitches);
                string name = read == null
                    ? "not a standard triad or seventh chord"
                    : Services.Chords.ChordRecognition.DisplayName(read, null).Replace('\n', ' ');
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll", $"{what}: ch{chord.Channel} [{string.Join(" ", pitches)}], {name}.");
            }
            catch { }
        }

        /// <summary>
        /// D381: the screen area the chord's drawn notes cover, in device-independent
        /// units (the units a window's Left and Top take), or null when none is drawn.
        /// </summary>
        internal Rect? ScreenBoundsOfChord(ZyChord chord)
        {
            try
            {
                var source = PresentationSource.FromVisual(this);
                if (source?.CompositionTarget == null) return null;
                var fromDevice = source.CompositionTarget.TransformFromDevice;
                NotesCanvas.UpdateLayout();   // the rectangles may have just been drawn

                Rect? union = null;
                foreach (var child in NotesCanvas.Children)
                {
                    if (child is not Rectangle r || !ReferenceEquals(r.Tag, chord) || !r.IsVisible) continue;
                    var a = fromDevice.Transform(r.PointToScreen(new Point(0, 0)));
                    var b = fromDevice.Transform(r.PointToScreen(new Point(r.Width, r.Height)));
                    var box = new Rect(a, b);
                    union = union is { } u ? Rect.Union(u, box) : box;
                }
                return union;
            }
            catch { return null; }
        }

        /// <summary>True when the chord in edit is still an event of this lane's piece; an undo replaces it with a copy.</summary>
        private bool ChordInEditStillStands(ZyChord chord)
        {
            try
            {
                var vm = GetPianoRollViewModel();
                if (vm == null) return false;
                if (vm.IsInputMode) return true;
                return vm.Composition?.Measures.SelectMany(m => m.GetAllEvents())
                    .Any(ev => ReferenceEquals(ev, chord)) == true;
            }
            catch { return false; }
        }

        // D381: the fixed notes of a chord in edit — the channel colour dimmed, with
        // white bars. One frozen brush per channel.
        private readonly Dictionary<int, DrawingBrush> _chordEditFixedFillCache = new();
        private readonly Dictionary<int, SolidColorBrush> _chordEditFixedStrokeCache = new();

        private static Color Dimmed(Color c, double factor)
            => Color.FromRgb((byte)(c.R * factor), (byte)(c.G * factor), (byte)(c.B * factor));

        private DrawingBrush GetChordEditFixedFill(int channel)
        {
            if (_chordEditFixedFillCache.TryGetValue(channel, out var cached)) return cached;
            const double barWidth = 2.0;
            const double gapWidth = 4.0;
            double tile = barWidth + gapWidth;
            var drawing = new DrawingGroup();
            drawing.Children.Add(new GeometryDrawing(
                new SolidColorBrush(Dimmed(NoteChannelColors.FillColor(channel), 0.45)), null,
                new RectangleGeometry(new Rect(0, 0, tile, 1))));
            drawing.Children.Add(new GeometryDrawing(
                Brushes.White, null, new RectangleGeometry(new Rect(0, 0, barWidth, 1))));
            var brush = new DrawingBrush(drawing)
            {
                TileMode = TileMode.Tile,
                Stretch = Stretch.None,
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(0, 0, tile, 1)
            };
            brush.Freeze();
            _chordEditFixedFillCache[channel] = brush;
            return brush;
        }

        private SolidColorBrush GetChordEditFixedStroke(int channel)
        {
            if (_chordEditFixedStrokeCache.TryGetValue(channel, out var cached)) return cached;
            var brush = new SolidColorBrush(Dimmed(NoteChannelColors.FillColor(channel), 0.45));
            brush.Freeze();
            _chordEditFixedStrokeCache[channel] = brush;
            return brush;
        }

        /// <summary>Arms the D178 single-tone drag: press, then vertical movement.</summary>
        private void BeginToneDrag(Rectangle rect, MouseButtonEventArgs e)
        {
            if (_selectedChordTone is not { } sel) return;

            // The capture is what guarantees this gesture's RELEASE reaches this lane's
            // mouse-up. Without it the release can land on the canvas, no rectangle's
            // handler runs, and the armed flags strand — the cause behind his 2026-08-16
            // report of hover moving notes. A press whose capture is refused therefore
            // arms nothing: the tone stays selected and the drag simply does not start.
            bool captured;
            try { captured = rect.CaptureMouse(); } catch { captured = false; }
            if (!captured) return;

            _toneDragRect = rect;
            _toneDragPending = true;
            _toneDragging = false;
            _toneDragStart = e.GetPosition(NoteCanvas);
            _toneOrigTop = Canvas.GetTop(rect);
            _toneOrigPitch = sel.Tone.MidiNoteNum;

            // The grabbed tone sounds, at its own velocity, like any grabbed note.
            SoundPreviewPitch(sel.Chord, sel.Tone.MidiNoteNum, sel.Tone.EffectiveVelocity);
            Focus();
        }

        /// <summary>
        /// The D178 tone drag in motion: VERTICAL only — one tone moving in time would
        /// break the chord's simultaneity, so the rectangle's left never changes. The
        /// preview note follows the row under the pointer.
        /// </summary>
        private void UpdateToneDrag(MouseEventArgs e)
        {
            if (_toneDragRect == null) return;
            Point pos = e.GetPosition(NoteCanvas);

            if (_toneDragPending && !_toneDragging)
            {
                if (Math.Abs(pos.Y - _toneDragStart.Y) < 2) return;
                _toneDragPending = false;
                _toneDragging = true;
            }
            if (!_toneDragging) return;

            double rowH = NoteHeight * VerticalScale;
            double newTop = Math.Max(0, _toneOrigTop + (pos.Y - _toneDragStart.Y));
            int indexFromTop = (int)Math.Round(Math.Max(0, (newTop - 1) / rowH));
            indexFromTop = Math.Max(0, Math.Min(VisiblePitchCount - 1, indexFromTop));
            int candidate = VisiblePitchMax - indexFromTop;
            Canvas.SetTop(_toneDragRect, (VisiblePitchMax - candidate) * rowH + 1);

            if (_previewPitch.HasValue && candidate != _previewPitch.Value
                && _selectedChordTone is { } sel)
            {
                SoundPreviewPitch(sel.Chord, candidate, sel.Tone.EffectiveVelocity);
            }
        }

        /// <summary>
        /// The D178 tone drag's release. A press that never moved leaves the tone
        /// selected. A drag commits the tone's new pitch — unless the target pitch is one
        /// the chord already holds: those pitches are frozen along with their notes, so
        /// the tone simply goes back where it stood and the status line says why.
        /// </summary>
        private void CommitToneDrag()
        {
            var rect = _toneDragRect;
            bool moved = _toneDragging;
            _toneDragRect = null;
            _toneDragPending = false;
            _toneDragging = false;

            if (rect != null && rect.IsMouseCaptured)
            {
                try { rect.ReleaseMouseCapture(); } catch { }
            }
            EndPreviewPitch();

            if (rect == null || !moved || _selectedChordTone is not { } sel) return;

            double rowH = NoteHeight * VerticalScale;
            int indexFromTop = (int)Math.Round(Math.Max(0, (Canvas.GetTop(rect) - 1) / rowH));
            indexFromTop = Math.Max(0, Math.Min(VisiblePitchCount - 1, indexFromTop));
            int target = VisiblePitchMax - indexFromTop;

            if (target == _toneOrigPitch)
            {
                Canvas.SetTop(rect, _toneOrigTop);
                return;
            }

            // The frozen pitches: every OTHER tone's pitch. A drop on one is refused
            // whole — the note returns to its original position and nothing changes.
            foreach (var other in sel.Chord.Notes)
            {
                if (ReferenceEquals(other, sel.Tone)) continue;
                if (other.MidiNoteNum == target)
                {
                    Canvas.SetTop(rect, _toneOrigTop);
                    var refuseVm = GetPianoRollViewModel();
                    if (refuseVm != null)
                        refuseVm.StatusText = $"The chord already holds {other.GetNoteName()} — the tone went back.";
                    return;
                }
            }

            var edit = BeginEdit("Change chord tone pitch", sel.Chord.Channel);
            // D445 first amendment: a tone tied on its own to a plain note is untied from
            // it first — the two would no longer be one pitch.
            SeverChordToneTiesToNotes(sel.Chord, TieFlags.Both, sel.Tone);
            sel.Tone.MidiNoteNum = target;
            sel.Tone.AlteredByUser = true;
            var vm = GetPianoRollViewModel();
            var ctx = (vm != null && vm.IsInputMode
                    ? PitchContextResolver.ResolveForAsset(vm.SourceAssetTemplate, out _)
                    : PitchContextResolver.Resolve(vm?.Composition, sel.Chord.Channel,
                        sel.Chord.AbsoluteStartTime, out _))
                ?? PitchContextResolver.NeutralChromatic();
            NoteTransposition.ApplySpelling(sel.Tone, ctx);
            PropagateChordToTiedSegments(sel.Chord);   // D386
            edit?.Commit();

            if (vm != null)
                vm.StatusText = $"Chord tone moved to {sel.Tone.GetNoteName()}.";
            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"Chord tone {_toneOrigPitch} → {target} ch{sel.Chord.Channel} " +
                    $"[{string.Join(" ", sel.Chord.Notes.Select(n => n.MidiNoteNum).OrderBy(p => p))}].");
            }
            catch { }

            // The tone stays selected at its new row: the re-render's selection check
            // reads the tone's CURRENT pitch, so the white follows it.
            RenderContent();

            // D381: the moved note changed the chord in edit.
            if (ReferenceEquals(_editChord, sel.Chord)) ChordInEditChanged(sel.Chord);
        }

        /// <summary>
        /// D178: with a chord selected whole, the keypad's + adds a DOUBLING — another
        /// note whose pitch class the chord already holds, above the top or below the
        /// bottom. WHICH direction is <see cref="Services.Chords.ChordDoubling"/>'s
        /// decision, by his staff-fit rule (2026-08-15): the enlarged chord sits best
        /// centered on the staff its pitches fit, with the fewest ledger lines, balanced
        /// above and below. Velocity and spelling are copied from the tone whose pitch
        /// class the doubling doubles, so it sounds and reads as that pitch class already
        /// does. Returns false when this lane does not hold the chord's channel, which is
        /// how the caller finds the lane that does.
        /// </summary>
        public bool TryAddChordDoubling(ZyChord chord)
        {
            if (chord == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(chord.Channel)) return false;

            var vm = GetPianoRollViewModel();
            if (chord.Notes.Count == 0) return true;
            if (chord.Notes.Count >= ZyChord.MaxNotes)
            {
                if (vm != null) vm.StatusText = $"A chord holds at most {ZyChord.MaxNotes} notes.";
                return true;
            }

            int? chosen = Services.Chords.ChordDoubling.Choose(
                chord.Notes.Select(n => n.MidiNoteNum).ToList());
            if (chosen is not int candidate)
            {
                if (vm != null) vm.StatusText = "No room above or below for a doubling.";
                return true;
            }

            var template = chord.Notes.First(n => ((n.MidiNoteNum % 12) + 12) % 12 == ((candidate % 12) + 12) % 12);
            var edit = BeginEdit("Add chord tone", chord.Channel);
            var doubling = new ZyNote
            {
                MidiNoteNum = candidate,
                Velocity = template.Velocity,
                Channel = chord.Channel,
                Accidental = template.Accidental,
            };
            if (!chord.AddNote(doubling))
            {
                edit?.Abandon();
                return true;
            }
            PropagateChordToTiedSegments(chord);   // D386
            edit?.Commit();

            if (vm != null)
                vm.StatusText = $"Added {doubling.GetNoteName()} to the chord.";
            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"Chord doubling: {doubling.GetNoteName()} added, ch{chord.Channel} " +
                    $"[{string.Join(" ", chord.Notes.Select(n => n.MidiNoteNum).OrderBy(p => p))}].");
            }
            catch { }

            RenderContent();
            return true;
        }
        private void NoteRect_MouseMove(object sender, MouseEventArgs e)
        {
            // ISS-159: a chord's noteheads are tagged with the chord, so both kinds
            // arrive here. `note` is null for a chord and every note-only step below
            // is guarded on it.
            if (sender is not Rectangle rect) return;
            var note = rect.Tag as ZyNote;
            var chord = rect.Tag as ZyChord;
            if (note == null && chord == null) return;

            // THE HOVER INVARIANT (his report 2026-08-16: the pointer "just tracking over
            // the notes with nothing clicked" was changing and moving notes): with no left
            // button down, NO drag can be in progress — so any drag state still armed here
            // is a STRANDED gesture whose release this handler never saw (a failed mouse
            // capture is enough: the release then lands on the canvas, no rectangle's
            // mouse-up runs, and the flags stay armed forever). Before this guard, one
            // strand made every subsequent hover run the drag machinery button-less —
            // moving rectangles, sounding previews, and committing edits on the next
            // click. Now a strand heals itself on the first hover: everything armed is
            // cancelled, rectangles go back where the model says, and the move falls
            // through to plain hover.
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                if (_toneDragRect != null || _toneDragPending || _toneDragging
                    || _pendingDrag || _isDragging || _pendingResize || _isResizing)
                {
                    CancelStrandedPointerGestures();
                }
            }
            else if (_toneDragRect != null && (_toneDragPending || _toneDragging))
            {
                // A D178 single-tone drag in progress runs before, and instead of,
                // everything.
                UpdateToneDrag(e);
                e.Handled = true;
                return;
            }
            else if (_pendingResize || _isResizing)
            {
                // A stretch in progress (D106) runs before, and instead of, the move drag.
                UpdateNoteStretch(e);
                e.Handled = true;
                return;
            }

            // Idle hover: the pointer over the grabbable right edge shows the
            // horizontal-resize cursor, everywhere else on the note the move cursor.
            // A chord offers no stretch, so it is the move cursor everywhere on it.
            if (!_pendingDrag && !_isDragging && chord != null)
            {
                ShowChordStretchHover(rect, chord, e);   // his order 2026-10-20
                return;
            }
            if (!_pendingDrag && !_isDragging)
            {
                bool overRightEdge = note != null && CanStretchFromRightEdge(note) && IsInRightEdgeZone(rect, note, e);
                bool overLeftEdge = !overRightEdge && note != null && CanStretchFromLeftEdge(note) && IsInLeftEdgeZone(rect, note, e);
                bool overStretchEdge = overRightEdge || overLeftEdge;
                rect.Cursor = overStretchEdge ? Cursors.SizeWE : Cursors.SizeAll;
                // His order 2026-10-08: the snap-to line shows as soon as the
                // horizontal-resize cursor does, standing where the grabbed edge would
                // land if it were pressed and released here. NoteCanvas_MouseMove
                // receives this same event next and must leave the line alone.
                _stretchSnapLineHover = overStretchEdge;
                if (overStretchEdge)
                {
                    var (headStartAbs, chainEndAbs) = StretchChainBounds(note!);
                    if (overRightEdge)
                        ShowStretchSnapLineForEnd(note!.AbsoluteStartTime, headStartAbs, rect.Width);
                    else
                        ShowStretchSnapLineForStart(
                            note!.AbsoluteStartTime + (note.MetricChronons ?? 0UL), chainEndAbs, RectLeftPx(rect));
                }
                return;
            }

            Point pos = e.GetPosition(NoteCanvas);
            if (_pendingDrag && !_isDragging)
            {
                double dx = Math.Abs(pos.X - _dragStart.X);
                double dy = Math.Abs(pos.Y - _dragStart.Y);
                // A press becomes a drag only past Windows' own drag distance (4 units; 2 until
                // 2026-12-24, less than half a pitch row at the smallest row height, so a click
                // whose pointer slipped a little turned into a drag that went nowhere).
                if (dx < SystemParameters.MinimumHorizontalDragDistance
                    && dy < SystemParameters.MinimumVerticalDragDistance) return;
                _pendingDrag = false;
                _isDragging = true;
                // Note already playing from mouse-down; no extra NoteOn needed here
            }
            if (!_isDragging) return;
            double dyDrag = pos.Y - _dragStart.Y;
            double rowH = NoteHeight * VerticalScale;
            double newTop = Math.Max(0, _origTop + dyDrag);
            int indexFromTop = (int)Math.Round(Math.Max(0, (newTop - 1) / rowH));
            indexFromTop = Math.Max(0, Math.Min(VisiblePitchCount - 1, indexFromTop));

            // D142: the vertical movement is a pitch delta — semitones under a
            // chromatic context, scale DEGREES under a modal one, where the drag
            // snaps to scale pitches (an out-of-scale note keeps its offset from
            // its degree). For a group the delta is clamped so every member stays
            // in range; what is drawn here is exactly what a release commits.
            int candidateMidi = VisiblePitchMax - indexFromTop;
            var modalCtx = _dragPitchContext?.Regime == PitchRegime.Modal ? _dragPitchContext : null;
            // ISS-159: a chord transposes RIGIDLY, in semitones, whatever context
            // governs. Moving it by scale degrees would change what the chord IS — a
            // major triad would arrive minor — and a drag moves a chord, it does not
            // rewrite it. Whether a modal degree drag should instead be offered for
            // chords is HIS decision and has not been made.
            if (chord != null) modalCtx = null;
            int pitchDelta;
            int draggedTarget;
            if (modalCtx != null)
            {
                pitchDelta = NoteTransposition.DegreeDistance(
                    NoteTransposition.SnapToScale(_dragInitialPitch, modalCtx),
                    NoteTransposition.SnapToScale(candidateMidi, modalCtx), modalCtx);
                if (_groupDragOrigins.Count > 0)
                    pitchDelta = NoteTransposition.ClampDegreeDelta(
                        _groupDragPitches, pitchDelta, modalCtx, VisiblePitchMin, VisiblePitchMax);
                draggedTarget = NoteTransposition.TransposeDiatonic(_dragInitialPitch, pitchDelta, modalCtx);
            }
            else
            {
                pitchDelta = candidateMidi - _dragInitialPitch;
                if (_groupDragOrigins.Count > 0)
                    pitchDelta = NoteTransposition.ClampChromaticDelta(
                        _groupDragPitches, pitchDelta, VisiblePitchMin, VisiblePitchMax);
                else if (chord != null)
                    // Clamped over the whole stack, so the top and bottom tones both
                    // stay in the drawn range and the chord keeps its spacing.
                    pitchDelta = NoteTransposition.ClampChromaticDelta(
                        ChordPitches(chord), pitchDelta, VisiblePitchMin, VisiblePitchMax);
                draggedTarget = _dragInitialPitch + pitchDelta;
            }
            draggedTarget = Math.Clamp(draggedTarget, VisiblePitchMin, VisiblePitchMax);
            indexFromTop = VisiblePitchMax - draggedTarget;
            double snappedTop = indexFromTop * rowH + 1;
            Canvas.SetTop(rect, snappedTop);

            // X-axis: translate the dragged note (and any group members) along the
            // timeline. The delta is snapped to sixteenth-note chronons so relative
            // spacing within the selection is preserved.
            double dxDrag = pos.X - _dragStart.X;
            double pxPerChronon = GetPixelsPerChronon();
            long deltaChronons = 0;
            if (pxPerChronon > 0)
            {
                double rawChronons = dxDrag / pxPerChronon;
                long snapStep = (long)DragSnapChronons;
                deltaChronons = (long)Math.Round(rawChronons / snapStep) * snapStep;
            }

            if (_groupDragOrigins.Count > 0)
            {
                // Clamp delta so the earliest event in the group never goes < 0.
                long minOrig = (long)_groupDragOrigins.Values.Min(v => v.origAbsStart);
                if (deltaChronons < -minOrig) deltaChronons = -minOrig;

                double deltaPx = deltaChronons * pxPerChronon;
                foreach (var kv in _groupDragOrigins)
                {
                    if (kv.Value.rect == null) continue;
                    Canvas.SetLeft(kv.Value.rect, kv.Value.origLeftPx + deltaPx);
                    // Each member is drawn at its own pitch target — under a
                    // modal context members move different semitone amounts for
                    // the same degree delta. Rests and artifacts have no pitch
                    // and hold their row.
                    if (NoteTransposition.PitchOf(kv.Key) is int memberPitch)
                    {
                        int target = modalCtx != null
                            ? NoteTransposition.TransposeDiatonic(memberPitch, pitchDelta, modalCtx)
                            : memberPitch + pitchDelta;
                        target = Math.Clamp(target, VisiblePitchMin, VisiblePitchMax);
                        Canvas.SetTop(kv.Value.rect, (VisiblePitchMax - target) * rowH + 1);
                    }
                }
            }
            else
            {
                if (deltaChronons < -(long)_origStartChronons)
                    deltaChronons = -(long)_origStartChronons;
                double deltaPx = deltaChronons * pxPerChronon;
                Canvas.SetLeft(rect, _origLeft + deltaPx);

                // ISS-159: the rest of the chord's noteheads travel with the pressed
                // one, each to its own row, so what is drawn during the drag is the
                // whole stack at the position a release would commit.
                if (chord != null)
                {
                    foreach (var (chordRect, origLeftPx, _, midi) in _chordDragRects)
                    {
                        Canvas.SetLeft(chordRect, origLeftPx + deltaPx);
                        int target = Math.Clamp(midi + pitchDelta, VisiblePitchMin, VisiblePitchMax);
                        Canvas.SetTop(chordRect, (VisiblePitchMax - target) * rowH + 1);
                    }
                }
            }

            int newMidi = VisiblePitchMax - indexFromTop;
            if (_previewPitch.HasValue && newMidi != _previewPitch.Value)
            {
                int velocity = note != null
                    ? EffectiveVelocity(note)
                    : ChordToneVelocity(chord!, _dragInitialPitch);
                SoundPreviewPitch((ChannelEvent?)note ?? chord!, newMidi, velocity);
            }

            // Keep the hover pitch label live during the move (user report
            // 2026-07-27): it follows the dragged note and shows the pitch the drag
            // currently entails, not the pitch the note had when the drag began.
            // UpdateHoverLabel never runs while dragging (this handler marks the
            // event handled), so the label is fed directly here. Group drags commit
            // no pitch change, so the label is hidden for them instead.
            // The label reads a ZyNote's own data, so a chord drag hides it instead.
            if (note != null && _groupDragOrigins.Count == 0 && GetHoverNoteInfoEnabled(this))
                ShowHoverLabel(note, rect, newMidi);
            else
                HideHoverLabel();

            e.Handled = true;
        }
        private void NoteRect_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            // A D178 single-tone drag commits here, before everything else.
            if (_toneDragRect != null)
            {
                CommitToneDrag();
                e.Handled = true;
                return;
            }

            // A stretch (D106) commits here and never falls through to the move path.
            if (_pendingResize || _isResizing)
            {
                CommitNoteStretch();
                e.Handled = true;
                return;
            }
            if (sender is Rectangle rCapture && rCapture.IsMouseCaptured)
            {
                try { rCapture.ReleaseMouseCapture(); } catch { }
            }
            if (_pendingDrag)
            {
                // Note was playing from mouse-down; stop it
                EndPreviewPitch();
                // ISS-159: a chord's noteheads are tagged with the chord, so a click on
                // any one of them selects the chord and the whole stack highlights.
                if (sender is Rectangle r && r.Tag is ZyNote or ZyChord && r.Tag is ChannelEvent n)
                {
                    ReleaseAsClick(r, n);
                }
                _pendingDrag = false;
                _chordDragRects.Clear();
                e.Handled = true;
                return;
            }
            if (!_isDragging) return;
            _isDragging = false;
            if (_dragRect != null)
            {
                double top = Canvas.GetTop(_dragRect);
                double rowH = NoteHeight * VerticalScale;
                int indexFromTop = (int)Math.Round(Math.Max(0, (top - 1) / rowH));
                indexFromTop = Math.Max(0, Math.Min(VisiblePitchCount - 1, indexFromTop));
                int newMidi = VisiblePitchMax - indexFromTop;

                // Compute committed time delta (chronons) from the dragged rect's
                // current pixel position relative to its starting position. The
                // MouseMove path already snapped to sixteenths, so reading back the
                // pixel delta and rounding to the nearest sixteenth recovers it.
                double pxPerChronon = GetPixelsPerChronon();
                long deltaChronons = 0;
                if (pxPerChronon > 0 && _dragRect != null)
                {
                    double currentLeft = Canvas.GetLeft(_dragRect);
                    double dxPx = currentLeft - _origLeft;
                    long snapStep = (long)DragSnapChronons;
                    deltaChronons = (long)Math.Round((dxPx / pxPerChronon) / snapStep) * snapStep;
                }
                if (_groupDragOrigins.Count > 0)
                {
                    long minOrig = (long)_groupDragOrigins.Values.Min(v => v.origAbsStart);
                    if (deltaChronons < -minOrig) deltaChronons = -minOrig;
                }
                else if (deltaChronons < -(long)_origStartChronons)
                {
                    deltaChronons = -(long)_origStartChronons;
                }

                bool wantsPitch = newMidi != _dragInitialPitch;
                bool wantsTime = deltaChronons != 0;

                // D142: a drag whose governing pitch declaration is broken explicit
                // data is refused whole — nothing is guessed around.
                if ((wantsPitch || wantsTime) && _dragContextBrokenReason != null)
                {
                    RevertDragVisuals();
                    MessageBoxLite.Show(
                        _dragContextBrokenReason +
                        " The drag was not applied. This indicates a defect or a damaged file.",
                        "Drag refused — broken pitch declaration",
                        Window.GetWindow(this));
                    FinishDragRelease(pitchChanged: false, timeChanged: false);
                    e.Handled = true;
                    return;
                }

                // D219: a drag that names destination channels on the Velocity /
                // Aftertouch lane, or that is a Ctrl-held copy, leaves the ordinary
                // move path entirely and runs the transfer commit below. It is decided
                // here, before anything is written, because the transfer does its own
                // pitch, time, channel and span-replacement work in one pass.
                var transferDestinations = ResolveTransferDestinations();
                // A selection lying across several channels takes the same path even
                // with no destination picked and no Ctrl held (D219 retires D142's
                // refusal of it). CommitTimeMove answers the monophonic-collision
                // question for ONE channel, and a multi-channel drag would raise that
                // Write / Shift Right menu once per channel; the transfer commit
                // writes over instead, one pass over the whole selection.
                bool spansChannels = _groupDragOrigins.Keys
                    .Select(k => k.Channel).Distinct().Count() > 1;
                bool isTransfer = (wantsPitch || wantsTime || transferDestinations.Count > 0)
                                  && (_dragIsCopy || transferDestinations.Count > 0 || spansChannels);
                if (isTransfer)
                {
                    bool transferred = CommitChannelTransfer(
                        transferDestinations, deltaChronons, newMidi, out string? transferRefusal);
                    if (transferRefusal != null)
                    {
                        RevertDragVisuals();
                        MessageBoxLite.Show(
                            transferRefusal +
                            " Nothing has been written — every event is where it started.",
                            _dragIsCopy ? "Copy refused" : "Move refused",
                            Window.GetWindow(this));
                        FinishDragRelease(pitchChanged: false, timeChanged: false);
                        e.Handled = true;
                        return;
                    }
                    if (!transferred) RevertDragVisuals();
                    if (!_editAwaitingMenu) CommitActiveEdit();
                    EndPreviewPitch();
                    ClearSelection();
                    RenderContent();
                    _dragRect = null; _dragEvent = null;
                    _groupDragOrigins.Clear();
                    _chordDragRects.Clear();
                    _dragIsCopy = false;
                    e.Handled = true;
                    return;
                }

                // ISS-147: from here the model is about to change, and nothing has
                // changed yet — the drag moved rectangles only. A press that turned
                // out to be a click never reaches this point, so no plain click
                // lands on the undo stack.
                if ((wantsPitch || wantsTime) && _dragEvent != null)
                {
                    bool isChord = _dragEvent is ZyChord;
                    string what = _groupDragOrigins.Count > 1
                        ? $"Move {_groupDragOrigins.Count} events"
                        : isChord
                            ? (wantsPitch && wantsTime ? "Move chord" : wantsPitch ? "Change chord pitch" : "Move chord in time")
                            : (wantsPitch && wantsTime ? "Move note" : wantsPitch ? "Change note pitch" : "Move note in time");
                    _activeEdit = BeginEdit(what, _dragEvent.Channel);
                    _editAwaitingMenu = false;
                }

                // D142: the pitch commit — chromatic rigid transposition under a
                // key-governed context, diatonic degree transposition under a
                // modal one, one note or the whole group by the same rule. A chord
                // (ISS-159) takes rigid transposition of every tone it holds, in any
                // context, so its quality survives the move.
                bool pitchChanged = false;
                if (wantsPitch && _dragEvent != null)
                {
                    pitchChanged = _dragEvent is ZyChord draggedChord
                        ? CommitChordPitchMove(draggedChord, newMidi - _dragInitialPitch)
                        : CommitPitchMove(newMidi);
                    if (!pitchChanged && !wantsTime)
                        RevertDragVisuals();
                }

                bool timeChanged = false;
                ChannelEvent? movedEvent = _dragEvent;   // what stands for the pressed event after the move
                if (wantsTime && _dragEvent != null)
                {
                    if (_groupDragOrigins.Count > 0)
                    {
                        var moves = _groupDragOrigins
                            .Select(kv => (evt: kv.Key,
                                           newAbs: (ulong)((long)kv.Value.origAbsStart + deltaChronons)))
                            .ToList();
                        CommitTimeMove(moves, deltaChronons);
                        timeChanged = true;
                    }
                    else if (_dragEvent is ZyNote draggedNote)
                    {
                        // D143: a tied pair is grabbed and dragged AS ONE NOTE, from
                        // either segment. The chain is collapsed onto its head
                        // carrying the whole length, the head is moved, and the head
                        // is split again at whatever bar lines it now crosses — so
                        // the invariant holds at the destination too: no metric event
                        // longer than the measure holding it.
                        var moved = CollapseTiedChainToHead(draggedNote);
                        movedEvent = moved;
                        ulong newAbs = (ulong)((long)moved.AbsoluteStartTime + deltaChronons);
                        _pendingResplit = moved;
                        CommitTimeMove(new List<(ChannelEvent evt, ulong newAbs)> { (moved, newAbs) }, deltaChronons);
                        if (!_editAwaitingMenu) ResplitPendingChain();
                        timeChanged = true;
                    }
                    else if (_dragEvent is ZyChord draggedChordInTime)
                    {
                        // D386: a tied chord is dragged AS ONE CHORD, as a tied note is:
                        // collapsed onto its first segment, moved, and cut at whatever bar
                        // lines it now crosses, tied again.
                        var moved = CollapseTiedChordChain(draggedChordInTime);
                        movedEvent = moved;
                        ulong newAbs = (ulong)((long)moved.AbsoluteStartTime + deltaChronons);
                        _pendingChordResplit = moved;
                        CommitTimeMove(new List<(ChannelEvent evt, ulong newAbs)> { (moved, newAbs) }, deltaChronons);
                        if (!_editAwaitingMenu) ResplitPendingChain();
                        timeChanged = true;
                    }
                    else
                    {
                        ulong newAbs = (ulong)((long)_dragEvent.AbsoluteStartTime + deltaChronons);
                        CommitTimeMove(new List<(ChannelEvent evt, ulong newAbs)> { (_dragEvent, newAbs) }, deltaChronons);
                        timeChanged = true;
                    }
                }

                // Records the gesture — unless a collision raised the Write /
                // Shift Right menu, in which case the gesture is not finished and
                // the menu's own handlers record it.
                if (!_editAwaitingMenu) CommitActiveEdit();

                EndPreviewPitch();
                if (_dragEvent != null)
                {
                    if (pitchChanged || timeChanged)
                    {
                        // D452 fifth amendment: what was moved stays selected — a group whole, a
                        // note or a chord alone — so the keypad and an open Event Data window
                        // have it. (Until 2026-12-24 the pressed event was let go of unselected,
                        // and the keypad went on holding whatever had been selected before.)
                        bool alone = _groupDragOrigins.Count == 0 && movedEvent != null;
                        if (alone) SetSoleSelection(movedEvent!);
                        // Re-render so tied notes / moved notes reflect the changes
                        RenderContent();
                        if (alone) UpdateModelessEventDialog(movedEvent!);
                    }
                    else
                    {
                        // The drag came back to where it began: a click whose pointer slipped.
                        EndDragWhereItBegan(asClick: true);
                    }
                }
            }
            _dragRect = null; _dragEvent = null;
            _dragIsCopy = false;
            _groupDragOrigins.Clear();
            _chordDragRects.Clear();
            e.Handled = true;
        }

        /// <summary>
        /// Cancels EVERY pointer gesture still armed — the note/chord move drag, the
        /// group drag, the D106 stretch, the D178 tone drag — committing nothing.
        /// Rectangles return to where the gesture found them, the preview note stops,
        /// any capture is released, and an open undo recording is abandoned.
        ///
        /// <para>This is the hover invariant's repair arm (his report 2026-08-16): a
        /// gesture whose release was never seen — a failed capture drops the release on
        /// the canvas, where no rectangle's mouse-up runs — left its flags armed, and
        /// every later hover then ran the drag machinery with no button held, moving and
        /// changing notes under a passive pointer. NoteRect_MouseMove calls this the
        /// moment it sees drag state armed with the left button up, so a strand survives
        /// at most until the next hover.</para>
        /// </summary>
        private void CancelStrandedPointerGestures()
        {
            // The tone drag (D178): put the rectangle back, release, silence.
            if (_toneDragRect != null)
            {
                try { if (_toneDragRect.IsMouseCaptured) _toneDragRect.ReleaseMouseCapture(); } catch { }
                Canvas.SetTop(_toneDragRect, _toneOrigTop);
            }
            _toneDragRect = null;
            _toneDragPending = false;
            _toneDragging = false;

            // The stretch (D106): restore the rectangle's width and look.
            if (_resizeRect != null)
            {
                try { if (_resizeRect.IsMouseCaptured) _resizeRect.ReleaseMouseCapture(); } catch { }
                _resizeRect.Width = _resizeOrigWidthPx;
                Canvas.SetLeft(_resizeRect, _resizeOrigLeftPx);
                _resizeRect.Stroke = _resizeOrigStroke;
                _resizeRect.StrokeThickness = _resizeOrigStrokeThickness;
                SnapCrosshairCanvas.Visibility = Visibility.Collapsed;
            }
            foreach (var (r, left, width) in _resizeChordSiblings)
            {
                Canvas.SetLeft(r, left);
                r.Width = width;
            }
            _resizeChordSiblings.Clear();
            _resizeChord = null;
            _resizeRect = null;
            _resizeNote = null;
            _pendingResize = false;
            _isResizing = false;

            // The move drag, single or group: every rectangle back, the pressed one's
            // look restored.
            RevertDragVisuals();
            if (_dragRect != null)
            {
                try { if (_dragRect.IsMouseCaptured) _dragRect.ReleaseMouseCapture(); } catch { }
                _dragRect.Stroke = _origStroke;
                _dragRect.StrokeThickness = _origStrokeThickness;
            }
            _dragRect = null;
            _dragEvent = null;
            _pendingDrag = false;
            _isDragging = false;
            _dragIsCopy = false;
            _groupDragOrigins.Clear();
            _chordDragRects.Clear();

            // The preview note a mouse-down started.
            EndPreviewPitch();

            // A recording opened for the gesture records nothing.
            AbandonActiveEdit();

            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    "A stranded pointer gesture was cancelled on hover (button up with drag state armed).");
            }
            catch { }
        }

        /// <summary>
        /// Puts every dragged rectangle back where the drag began — the group
        /// members and the pressed note alike. Used by the D142 refusal paths
        /// and by a release that ends with nothing to commit.
        /// </summary>
        private void RevertDragVisuals()
        {
            foreach (var kv in _groupDragOrigins)
            {
                if (kv.Value.rect == null) continue;
                Canvas.SetLeft(kv.Value.rect, kv.Value.origLeftPx);
                Canvas.SetTop(kv.Value.rect, kv.Value.origTopPx);
            }
            // ISS-159: a chord's whole notehead stack goes back, not just the one pressed.
            foreach (var (chordRect, origLeftPx, origTopPx, _) in _chordDragRects)
            {
                Canvas.SetLeft(chordRect, origLeftPx);
                Canvas.SetTop(chordRect, origTopPx);
            }
            if (_dragRect != null)
            {
                Canvas.SetLeft(_dragRect, _origLeft);
                Canvas.SetTop(_dragRect, _origTop);
            }
        }

        /// <summary>
        /// The release of a press on a note or a chord that moved nothing: the click it is.
        /// D548: a plain click on the note of a selected rest-and-note pair fuses the two.
        /// </summary>
        private void ReleaseAsClick(Rectangle rect, ChannelEvent pressed)
        {
            if (pressed is ZyNote clicked && Keyboard.Modifiers == ModifierKeys.None && TryFuseRestIntoNote(clicked))
                return;
            SelectByClick(rect, pressed, skipPreview: true);
        }

        /// <summary>
        /// Ends a drag that changed neither pitch nor time. His report 2026-12-24 ("Decompose on
        /// the keypad has stopped working"): the release used to add the pressed note to the
        /// lane's selection and paint it white without telling the view-model, so the note
        /// looked selected while the keypad held nothing, or the note selected before it, and
        /// changed that one. The release now selects as a click does. A group dragged and
        /// brought back stays selected whole.
        /// </summary>
        private void EndDragWhereItBegan(bool asClick)
        {
            if (_dragEvent == null || _dragRect == null || _groupDragOrigins.Count > 0) return;
            RevertDragVisuals();
            if (asClick) ReleaseAsClick(_dragRect, _dragEvent);
            else SelectEvent(_dragRect, _dragEvent, additive: false, skipPreview: true);
        }

        /// <summary>
        /// Ends a refused drag release: preview note off, the pressed note left
        /// selected and highlighted, drag state cleared. The refusal paths call
        /// this and return, skipping the commit tail.
        /// </summary>
        private void FinishDragRelease(bool pitchChanged, bool timeChanged)
        {
            EndPreviewPitch();
            if (!pitchChanged && !timeChanged) EndDragWhereItBegan(asClick: false);
            _dragRect = null; _dragEvent = null;
            _groupDragOrigins.Clear();
            _chordDragRects.Clear();
        }

        /// <summary>
        /// The D142 pitch commit for a drag release, one note or the whole group
        /// by the same rule. Computes each moved note's target — a rigid semitone
        /// delta under a chromatic context, a degree delta inside the mode under
        /// a modal one — plans the inflections (mutable-step defaults, figure
        /// raises, tritone repair) through <see cref="NoteTransposition"/>, and
        /// applies the assignments: pitch, spelling, tied-segment propagation,
        /// and source-word back-propagation for the moved notes. Returns false
        /// when nothing changed (a delta clamped to zero, or a modal drop on the
        /// same degree).
        /// </summary>
        private bool CommitPitchMove(int newMidi)
        {
            // A chord never reaches here — it takes CommitChordPitchMove (ISS-159).
            if (_dragEvent is not ZyNote draggedNote) return false;
            var movedByChannel = BuildPerChannelPitchTargets(newMidi, draggedNote);
            if (movedByChannel.Count == 0) return false;

            // The D142 inflection plan reads one channel's sounding sequence to decide
            // the mutable step, so it is run once per channel, against that channel's
            // own context and its own neighbours.
            bool anyApplied = false;
            foreach (var channelMoves in movedByChannel)
            {
                int ch = channelMoves.Key;
                var ctx = _dragChannelContexts.TryGetValue(ch, out var resolved)
                    ? resolved
                    : PitchContextResolver.NeutralChromatic();
                var sequence = GetChannelSoundingSequence(ch);
                var assignments = NoteTransposition.PlanPitchAssignments(ctx, sequence, channelMoves.Value);
                if (assignments.Count == 0) continue;
                anyApplied = true;
                ApplyPitchAssignments(assignments, channelMoves.Value, ctx);
            }
            return anyApplied;
        }

        /// <summary>
        /// The pitch each dragged note is headed for, grouped by the channel it sits on
        /// (ruling D219).
        ///
        /// <para>The drag's one input is its VERTICAL DISTANCE, from the pressed note's
        /// starting pitch to <paramref name="newMidi"/>. Each channel the selection
        /// touches converts that same distance into its own delta under its own
        /// resolved context — semitones under a chromatic context, scale degrees
        /// counted in that channel's own scale under a modal one — so a selection lying
        /// across a key-governed channel and a modal one moves each half by the rule
        /// that governs it. A single-channel drag is the same arithmetic with one
        /// entry, which is why there is no second path.</para>
        ///
        /// <para>Nothing is written here: the caller decides whether the targets land on
        /// the dragged notes (a move) or on copies of them (a Ctrl-held copy).</para>
        /// </summary>
        private Dictionary<int, Dictionary<ChannelEvent, int>> BuildPerChannelPitchTargets(
            int newMidi, ZyNote draggedNote)
        {
            var movedByChannel = new Dictionary<int, Dictionary<ChannelEvent, int>>();

            if (_groupDragOrigins.Count > 0)
            {
                foreach (var channelPitches in _dragChannelPitches)
                {
                    int ch = channelPitches.Key;
                    if (!_dragChannelContexts.TryGetValue(ch, out var channelCtx)) continue;
                    var channelModal = channelCtx.Regime == PitchRegime.Modal ? channelCtx : null;

                    int channelDelta;
                    if (channelModal != null)
                    {
                        channelDelta = NoteTransposition.DegreeDistance(
                            NoteTransposition.SnapToScale(_dragInitialPitch, channelModal),
                            NoteTransposition.SnapToScale(newMidi, channelModal), channelModal);
                        channelDelta = NoteTransposition.ClampDegreeDelta(
                            channelPitches.Value, channelDelta, channelModal,
                            VisiblePitchMin, VisiblePitchMax);
                    }
                    else
                    {
                        channelDelta = NoteTransposition.ClampChromaticDelta(
                            channelPitches.Value, newMidi - _dragInitialPitch,
                            VisiblePitchMin, VisiblePitchMax);
                    }
                    // A channel whose delta clamps to zero — its material already sits
                    // against the top or bottom of the drawn range — stands still while
                    // the rest of the selection moves. The clamp is per channel because
                    // under two different modes there is no one semitone count the
                    // whole selection could be held to.
                    if (channelDelta == 0) continue;

                    var perChannel = new Dictionary<ChannelEvent, int>();
                    foreach (var kv in _groupDragOrigins)
                    {
                        if (kv.Key.Channel != ch) continue;
                        if (NoteTransposition.PitchOf(kv.Key) is int p)
                            perChannel[kv.Key] = channelModal != null
                                ? NoteTransposition.TransposeDiatonic(p, channelDelta, channelModal)
                                : p + channelDelta;
                    }
                    if (perChannel.Count > 0) movedByChannel[ch] = perChannel;
                }
            }
            else
            {
                var ctxOne = _dragChannelContexts.TryGetValue(draggedNote.Channel, out var c)
                    ? c
                    : (_dragPitchContext ?? PitchContextResolver.NeutralChromatic());
                var modalOne = ctxOne.Regime == PitchRegime.Modal ? ctxOne : null;
                int target = modalOne != null
                    ? NoteTransposition.TransposeDiatonic(_dragInitialPitch,
                        NoteTransposition.DegreeDistance(
                            NoteTransposition.SnapToScale(_dragInitialPitch, modalOne),
                            NoteTransposition.SnapToScale(newMidi, modalOne), modalOne), modalOne)
                    : newMidi;
                target = Math.Clamp(target, VisiblePitchMin, VisiblePitchMax);
                if (target != _dragInitialPitch)
                    movedByChannel[draggedNote.Channel] =
                        new Dictionary<ChannelEvent, int> { [draggedNote] = target };
            }

            return movedByChannel;
        }

        /// <summary>
        /// Writes one channel's planned pitch assignments onto its events — the tail of
        /// <see cref="CommitPitchMove"/>, lifted out because D219 runs it once per
        /// channel the drag touched.
        /// </summary>
        private void ApplyPitchAssignments(
            Dictionary<ChannelEvent, int> assignments,
            IReadOnlyDictionary<ChannelEvent, int> moved,
            PitchContext ctx)
        {
            foreach (var (evt, midi) in assignments)
            {
                switch (evt)
                {
                    case ZyNote zn:
                        zn.MidiNoteNum = midi;
                        NoteTransposition.ApplySpelling(zn, ctx);
                        PropagatePitchToTiedNotes(zn, midi);
                        if (moved.ContainsKey(zn))
                        {
                            // D141: the user's hand moved THIS note, so it is
                            // user-set. Only the notes actually dragged are
                            // marked — an assignment the plan added on its own
                            // (a neighbor respelled to keep the D142 inflection
                            // rules) is a system change, not the user's. The tie
                            // chain is one sound; PropagatePitchToTiedNotes
                            // marks its own segments. Carried into this D142
                            // path at the twenty-fourth merge: D141 and D142
                            // were built the same day on separate branches, and
                            // the mark lived in the release handler D142
                            // replaced.
                            zn.AlteredByUser = true;
                            TryBackPropagatePitchToSourceWord(zn, midi);
                        }
                        break;
                    case ZyAMNote am:
                        am.MidiNoteNum = midi;
                        break;
                }
            }
        }

        /// <summary>
        /// The pitch commit for a dragged chord (ISS-159): every tone it holds moves by
        /// the SAME number of semitones, so the chord arrives as the chord it was.
        ///
        /// <para>Rigid, and rigid in every context — not the D142 degree transposition a
        /// note takes under a modal context. A degree transposition rewrites the chord: a
        /// major triad dropped one degree in a diatonic mode comes out minor. A drag is a
        /// move, so the chord's quality survives it. Whether a modal degree drag should
        /// ALSO be offered for chords, and on what gesture, is HIS decision and has not
        /// been made.</para>
        ///
        /// <para>The tones are spelled against the governing context after the move, the
        /// same call a dragged note takes. The chord's stored
        /// <see cref="ZyChord.RootMidiNoteNum"/> moves by the same delta so the root it
        /// records still names a tone of the stack; its
        /// <see cref="ZyChord.Inversion"/> is untouched, transposition leaving the
        /// stacking order alone. Returns false when the delta is zero.</para>
        /// </summary>
        private bool CommitChordPitchMove(ZyChord chord, int semitoneDelta)
        {
            if (semitoneDelta == 0 || chord.Notes.Count == 0) return false;

            // Clamped over the whole stack, as the drag drew it.
            int delta = NoteTransposition.ClampChromaticDelta(
                ChordPitches(chord), semitoneDelta, VisiblePitchMin, VisiblePitchMax);
            if (delta == 0) return false;

            var ctx = _dragPitchContext ?? PitchContextResolver.NeutralChromatic();

            foreach (var tone in chord.Notes)
            {
                tone.MidiNoteNum = Math.Clamp(tone.MidiNoteNum + delta, 0, 127);
                NoteTransposition.ApplySpelling(tone, ctx);
                // D141: the user's hand moved this chord, so its tones are user-set.
                tone.AlteredByUser = true;
            }

            if (chord.RootMidiNoteNum is int root)
                chord.RootMidiNoteNum = Math.Clamp(root + delta, 0, 127);

            PropagateChordToTiedSegments(chord);   // D386
            return true;
        }

        /// <summary>The MIDI numbers of a chord's tones — the range a chord drag is clamped over.</summary>
        private static List<int> ChordPitches(ZyChord chord)
        {
            var pitches = new List<int>(chord.Notes.Count);
            foreach (var tone in chord.Notes) pitches.Add(tone.MidiNoteNum);
            return pitches;
        }

        /// <summary>
        /// One channel's notes, rests and artifacts across every measure, in time
        /// order — the adjacency sequence the D142 inflection rules read (a rest
        /// or artifact between two notes breaks their figure and tritone
        /// adjacency; markers are omitted and break nothing).
        /// </summary>
        private List<ChannelEvent> GetChannelSoundingSequence(int channel)
        {
            var result = new List<ChannelEvent>();
            var measures = GetMeasuresList();
            if (measures == null) return result;
            foreach (var measure in measures)
            {
                var bar = measure.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var ev in bar.Events)
                {
                    if (ev is ZyNote or ZyAMNote or ZyRest or ZyArtifact or ZyAMRest or ZyAMArtifact)
                        result.Add(ev);
                }
            }
            result.Sort((a, b) => a.AbsoluteStartTime.CompareTo(b.AbsoluteStartTime));
            return result;
        }

        #region Undo history (ISS-147)

        // Every editing gesture on this lane is recorded by capturing the channels
        // it can touch before and after it (Services/Editing/ChannelEditSnapshot),
        // so structural side effects — artifact filling, tie rebuilding, the
        // write-over and shift-right consequences — are undone with the gesture
        // instead of each needing its own inverse. See the class comment there.

        /// <summary>
        /// Whether an event stands on a-metric material, which decides whether the
        /// Event Data dialog offers the tie controls at all (an a-metric note's
        /// bar-line split is offset bookkeeping, not a tie — D112).
        ///
        /// <para>Read from the EVENT and its own channel, not from the loaded asset.
        /// It used to read <c>IsActiveAssetAmetric</c>, which is set only when an
        /// asset is loaded into the workspace and says nothing about a channel of an
        /// open COMPOSITION — so in composition mode every event, a-metric ones
        /// included, was taken for metric. Found 2026-08-11 while tracking his
        /// tie report on seed 1001.</para>
        /// </summary>
        private bool IsAmetricEventContext(ChannelEvent evt)
        {
            if (evt is ZyAMNote or ZyAMRest or ZyAMArtifact) return true;
            if (Composition?.GetChannelMetadata(evt.Channel)?.ChannelKind
                == ChannelKind.AmetricPitchSurface) return true;

            // The asset flag speaks only for the workspace it was loaded into.
            var vm = GetPianoRollViewModel();
            return vm != null && vm.IsInputMode && vm.IsActiveAssetAmetric;
        }

        /// <summary>
        /// A note collapsed from a tied chain for a drag (D143), waiting to be split
        /// at bar lines again once the move has been applied — or, if the drop raised
        /// the Write / Shift Right menu, once that menu has been answered or dismissed.
        /// Dismissal splits it back exactly as it stood, since it never moved.
        /// </summary>
        private ZyNote? _pendingResplit;

        /// <summary>
        /// Collapses <paramref name="anySegment"/>'s tied chain onto its head, which
        /// takes the whole chain's length; the other segments are removed. Returns the
        /// head — or the note itself when it stands alone. The caller MUST split the
        /// result at bar lines again (<see cref="ResplitPendingChain"/>), because a
        /// collapsed chain is exactly the two-measure metric event D143 disallows.
        /// </summary>
        private ZyNote CollapseTiedChainToHead(ZyNote anySegment)
        {
            var chain = CollectTiedChain(anySegment, OrderedNotesOnChannel(anySegment.Channel));
            if (chain.Count <= 1) return anySegment;

            var head = chain[0];
            ulong total = 0;
            foreach (var segment in chain) total += segment.MetricChronons ?? 0UL;

            foreach (var segment in chain)
            {
                if (ReferenceEquals(segment, head)) continue;
                _selectedEvents.Remove(segment);
                FindChannelBarForEvent(segment)?.RemoveEvent(segment);
            }
            ClearTieFlag(head, TieFlags.Right);
            head.MetricChronons = total;
            return head;
        }

        /// <summary>Splits the collapsed chain at bar lines again, if one is waiting.</summary>
        private void ResplitPendingChain()
        {
            var chordHead = _pendingChordResplit;   // D386
            _pendingChordResplit = null;
            if (chordHead != null) { try { SplitChordAtBarLines(chordHead); } catch { } }

            var head = _pendingResplit;
            _pendingResplit = null;
            if (head == null) return;
            try { SplitNoteAtBarLinesIfMetric(head); } catch { }
        }

        /// <summary>The gesture being recorded, if one is in flight.</summary>
        private UndoableEdit? _activeEdit;

        /// <summary>
        /// True while the Write / Shift Right menu stands open over a drag: the
        /// gesture is not finished until an item is picked, so the release path
        /// leaves the recording to the menu's handlers.
        /// </summary>
        private bool _editAwaitingMenu;

        /// <summary>
        /// The material being edited — the asset workspace in asset mode, the
        /// composition otherwise. Recorded edits belong to it, and opening other
        /// material empties the history.
        /// </summary>
        private object? GetEditDocument()
        {
            var vm = GetPianoRollViewModel();
            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null) return vm.InputWorkspace;
            return (object?)vm?.Composition ?? Composition;
        }

        /// <summary>
        /// Starts recording a gesture over one channel. Null when there is
        /// nothing to record against; every call on the result is then a no-op.
        /// </summary>
        private UndoableEdit? BeginEdit(string description, int channel)
            => BeginEdit(description, new[] { channel });

        /// <summary>
        /// Starts recording a gesture over several channels. Pass every channel
        /// the gesture can touch — a channel captured after it has already been
        /// changed would record the wrong state to return to.
        /// </summary>
        private UndoableEdit? BeginEdit(string description, IEnumerable<int> channels)
        {
            // The bar list is recorded too (2026-11-04), so an edit that grew the piece by
            // pushing past its last bar is undone with its bars.
            var vm = GetPianoRollViewModel();
            Action<IReadOnlyList<Measure>>? writeList = null;
            if (vm != null && vm.IsInputMode && vm.InputWorkspace is { } ws)
                writeList = list => ws.RestoreMeasureList(list);
            else if (Composition is { } composition)
                writeList = list => composition.RestoreMeasureList(list);
            var edit = UndoableEdit.Begin(description, GetEditDocument(), GetMeasuresList(), channels, AfterUndoRestore,
                writeList == null ? null : () => (IReadOnlyList<Measure>?)GetMeasuresList() ?? Array.Empty<Measure>(),
                writeList);
            if (edit != null) edit.TidyChangedBars = MergeRestRunsInChangedBars;   // D497
            return edit;
        }

        /// <summary>The rests and artifacts the last merge took away, each with the piece it went into (D497).</summary>
        private Dictionary<ChannelEvent, ChannelEvent> _restsMergedInto = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// D497 (his order 2026-11-13): after every edit in the roll, within its undo step, the
        /// runs of rests and of artifacts in the bars it changed are rewritten in the longest
        /// values that fit (<see cref="RestRunMerge"/>). A selected rest or artifact that was
        /// merged away hands the selection to the pieces now standing in its run. True when
        /// anything was rewritten; the lane is then drawn again.
        /// </summary>
        private bool MergeRestRunsInChangedBars(IReadOnlyList<(Measure Measure, int Channel)> bars)
        {
            var standing = new List<(ChannelEvent Event, ulong Start)>();
            foreach (var (measure, channel) in bars)
                if (measure.GetChannelBar(channel) is { } bar)
                    standing.AddRange(bar.Events.Where(e => e is ZyRest or ZyArtifact).Select(e => (e, e.AbsoluteStartTime)));

            var made = new List<ChannelEvent>();
            foreach (var (measure, channel) in bars)
                made.AddRange(RestRunMerge.TidyBar(measure, channel));
            if (made.Count == 0) return false;

            // Which piece each merged-away rest or artifact went into, so an undo can find the
            // whole group the Event Data window showed (D452 second amendment).
            _restsMergedInto = new Dictionary<ChannelEvent, ChannelEvent>(ReferenceEqualityComparer.Instance);
            foreach (var (away, start) in standing.Where(s => s.Event.OwningBar == null))
            {
                var into = made.FirstOrDefault(p => p.Channel == away.Channel
                    && p.AbsoluteStartTime <= start && start < p.AbsoluteStartTime + (p.MetricChronons ?? 0));
                if (into != null) _restsMergedInto[away] = into;
            }

            // Selected events no longer standing in a bar were merged away: the pieces of the
            // run they stood in take the selection.
            var gone = _selectedEvents.Where(e => e is ZyRest or ZyArtifact && e.OwningBar == null).ToList();
            if (gone.Count > 0)
            {
                foreach (var e in gone) _selectedEvents.Remove(e);
                foreach (var piece in made)
                {
                    ulong s = piece.AbsoluteStartTime, end = s + (piece.MetricChronons ?? 0);
                    if (gone.Any(g => g.Channel == piece.Channel
                                      && g.AbsoluteStartTime < end
                                      && g.AbsoluteStartTime + (g.MetricChronons ?? 0) > s))
                        _selectedEvents.Add(piece);
                }
                var vm = GetPianoRollViewModel();
                if (vm != null && vm.SelectedRest != null && vm.SelectedRest.OwningBar == null)
                    vm.SelectedRest = _selectedEvents.Count == 1 ? _selectedEvents.First() : null;
            }

            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("PianoRoll",
                    $"D497: rests and artifacts rewritten in the longest values that fit — {made.Count} now stand in {bars.Count} bar(s) changed.");
            }
            catch { }
            RenderContent();
            return true;
        }

        /// <summary>
        /// Puts the lane back in step with the model after an undo or a redo.
        /// The selection is dropped: a restore replaces the events with fresh
        /// objects carrying the same identities, so the references held in
        /// <c>_selectedEvents</c> no longer stand for anything on the surface.
        /// </summary>
        private void AfterUndoRestore()
        {
            // D452 second amendment: an undo or a redo is not the user deselecting, so a
            // group the Event Data window shows is selected again as it now stands — each
            // member found in the restored piece, or across the last kind change made from
            // the window — and the window stays on it.
            List<ChannelEvent>? group = _dialogFollowsSelection ? _dialogGroup?.ToList() : null;
            // D497: a rest the group holds may stand for several merged into it; each is
            // looked for too, so an undo of the change finds every member it came from.
            if (group != null && _restsMergedInto.Count > 0)
                group.AddRange(_restsMergedInto.Where(p => group.Contains(p.Value)).Select(p => p.Key).ToList());
            _restoringAfterUndo = true;
            try { ClearSelection(); }
            finally { _restoringAfterUndo = false; }
            if (group != null)
            {
                foreach (var found in group.Select(RefindForEventDialog))
                    if (found != null) _selectedEvents.Add(found);
            }
            RenderContent();
            RepointEventDialogAfterRestore();
            // His report 2026-11-12 (tuplet marks left standing after Ctrl+Z): a restore puts
            // back the marks standing in the bars too — tuplet braces, keys, clefs — so the
            // marker lane is redrawn with the lane.
            try { GetPianoRollViewModel()?.NotifyMarkersChanged(); } catch { }
        }

        /// <summary>Records the gesture in flight, if any, and clears the slot.</summary>
        private void CommitActiveEdit()
        {
            _activeEdit?.Commit();
            _activeEdit = null;
            _editAwaitingMenu = false;
        }

        /// <summary>Drops the gesture in flight without recording it.</summary>
        private void AbandonActiveEdit()
        {
            _activeEdit?.Abandon();
            _activeEdit = null;
            _editAwaitingMenu = false;
        }

        #endregion

        #region Note length stretch (ruling D106)

        // D106 (2026-08-06): a note's length is changed by stretching it on the surface.
        // The note follows the pointer smoothly for the whole gesture and quantizes only
        // on release, and only when the toolbar's Snap is on — in which case the note's
        // END lands on the snap-to grid, the same grid a Ctrl+Click note lands on. With
        // Snap off the length stays exactly where the pointer left it, including lengths
        // that are not a clean note value.
        //
        // His first form of the rule had a metric note's length move in graded 64th
        // steps, with the free drag reserved for a-metric channels; he struck that the
        // same day ("The graded by 64ths makes no sense at all"). There is ONE gesture,
        // and Snap is the only thing that changes it. Do not reintroduce the grading.

        /// <summary>
        /// Width of the grab zone at a note's right edge, in pixels. Widened from 6 to
        /// 10 on his 2026-08-06 report that the edge was "virtually impossible" to grab;
        /// the cap below went from a third of the note to a half at the same time.
        /// </summary>
        private const double StretchEdgeZonePx = 10.0;

        /// <summary>The shortest length a stretch may leave.</summary>
        private const ulong MinStretchChronons = ChrononTime.CHRONONS_PER_64TH_NOTE;

        private bool _pendingResize;
        private bool _isResizing;
        /// <summary>True when the grabbed edge is the note's START (D106 fourth amendment).</summary>
        private bool _resizeFromLeft;
        private Rectangle? _resizeRect;
        private ZyNote? _resizeNote;
        private Point _resizeStart;
        private double _resizeOrigLeftPx;
        private double _resizeOrigWidthPx;
        private double _resizeMinWidthPx;
        private ulong _resizeSegmentStartAbs;
        private ulong _resizeSegmentEndAbs;
        private ulong _resizeHeadStartAbs;
        private ulong _resizeChainEndAbs;
        private Brush? _resizeOrigStroke;
        private double _resizeOrigStrokeThickness;

        /// <summary>
        /// True when this note is the one DRAWN for its logical note, so its right edge
        /// is the logical note's right end.
        ///
        /// The test is the RIGHT tie: a segment that ties onward ends at a bar line in
        /// the middle of its own logical note, and grabbing there would stretch from a
        /// point that is not an end. Until D143 the test was the LEFT tie, and rightly
        /// so at the time — the chain was drawn as ONE rectangle owned by the head, so
        /// the head's right edge WAS the visible right end and the continuations had no
        /// rectangle to grab at all. D143 gives every segment its own rectangle, which
        /// puts the visible right end back on the last segment, where it belongs.
        /// </summary>
        private static bool CanStretchFromRightEdge(ZyNote note)
            => note.MetricChronons is > 0 && !HasTie(note, TieFlags.Right);

        /// <summary>
        /// True when this note is the one DRAWN for its logical note's START, so its
        /// left edge is the logical note's beginning: the head of a tied chain, or a
        /// note tied to nothing (D106 fourth amendment, 2026-10-08).
        /// </summary>
        private static bool CanStretchFromLeftEdge(ZyNote note)
            => note.MetricChronons is > 0 && !HasTie(note, TieFlags.Left);

        /// <summary>
        /// Width of a grab zone on this rectangle. The zone never swallows a short
        /// note: at most half its width when one edge is grabbable, a third when both
        /// are, so a middle part always remains for the move gesture.
        /// </summary>
        private static double StretchZonePx(Rectangle rect, ZyNote note)
        {
            double share = CanStretchFromRightEdge(note) && CanStretchFromLeftEdge(note) ? 3.0 : 2.0;
            return Math.Min(StretchEdgeZonePx, rect.Width / share);
        }

        private static bool IsInRightEdgeZone(Rectangle rect, ZyNote note, MouseEventArgs e)
        {
            double w = rect.Width;
            if (w <= 0) return false;
            return e.GetPosition(rect).X >= w - StretchZonePx(rect, note);
        }

        private static bool IsInLeftEdgeZone(Rectangle rect, ZyNote note, MouseEventArgs e)
        {
            if (rect.Width <= 0) return false;
            return e.GetPosition(rect).X <= StretchZonePx(rect, note);
        }

        private static double RectLeftPx(Rectangle rect)
        {
            double left = Canvas.GetLeft(rect);
            return double.IsNaN(left) ? 0.0 : left;
        }

        /// <summary>
        /// The start of the logical note's first segment and the end of its last — the
        /// note's own bounds when it is tied to nothing, otherwise found by walking
        /// its tied chain.
        /// </summary>
        private (ulong HeadStartAbs, ulong ChainEndAbs) StretchChainBounds(ZyNote note)
        {
            ulong start = note.AbsoluteStartTime;
            ulong end = start + (note.MetricChronons ?? 0UL);
            if (!HasTie(note, TieFlags.Left) && !HasTie(note, TieFlags.Right)) return (start, end);
            var chain = CollectTiedChain(note, OrderedNotesOnChannel(note.Channel));
            if (chain.Count == 0) return (start, end);
            var head = chain[0];
            var tail = chain[^1];
            return (head.AbsoluteStartTime, tail.AbsoluteStartTime + (tail.MetricChronons ?? 0UL));
        }

        private void BeginNoteStretch(Rectangle rect, ZyNote note, bool fromLeft)
        {
            _pendingResize = true;
            _isResizing = false;
            _resizeRect = rect;
            _resizeNote = note;
            _resizeFromLeft = fromLeft;
            _resizeStart = Mouse.GetPosition(NoteCanvas);
            _resizeOrigLeftPx = RectLeftPx(rect);
            _resizeOrigWidthPx = rect.Width;
            _resizeOrigStroke = rect.Stroke;
            _resizeOrigStrokeThickness = rect.StrokeThickness;

            // The rectangle dragged is the grabbed SEGMENT's own (D143 gave every
            // tied segment its own rectangle). Its fixed edge, and the bounds of the
            // whole logical note, are what the release arithmetic measures against.
            // (Until 2026-10-08 the end was measured as if the rectangle spanned the
            // whole chain from its head, which made a tied note jump wider on the
            // first movement and end short of the pointer on release.)
            _resizeSegmentStartAbs = note.AbsoluteStartTime;
            _resizeSegmentEndAbs = note.AbsoluteStartTime + (note.MetricChronons ?? 0UL);
            (_resizeHeadStartAbs, _resizeChainEndAbs) = StretchChainBounds(note);

            // D106 second amendment: a shortening drag STOPS at the bar line the
            // grabbed segment meets — the last line the note crosses for a drag from
            // its end, the first for a drag from its start (fourth amendment).
            // Landing there removes the segment beyond the line. Crossing it costs a
            // fresh press — release, press again, drag on. The cursor is deliberately
            // left as the resize cursor there (his words: "The double arrows don't
            // have to disappear"). For a note that crosses no bar line, the floor is
            // the shortest length a stretch may leave.
            bool segmentTiedOnward = fromLeft ? HasTie(note, TieFlags.Right) : HasTie(note, TieFlags.Left);
            _resizeMinWidthPx = segmentTiedOnward ? 0.0 : MinStretchChronons * GetPixelsPerChronon();

            // ISS-147: record the stretch, including what it writes over or pushes
            // right and the artifacts a shortening leaves behind (D107). Abandoned
            // in CommitNoteStretch when the press turns out to be a plain click.
            _activeEdit = BeginStreamEdit("Change note length", note.Channel);

            try { rect.CaptureMouse(); } catch { }
            rect.Cursor = Cursors.SizeWE;
            Focus();
        }

        private void UpdateNoteStretch(MouseEventArgs e)
        {
            if (_resizeRect == null) return;
            Point pos = e.GetPosition(NoteCanvas);

            if (_pendingResize && !_isResizing)
            {
                if (Math.Abs(pos.X - _resizeStart.X) < 2) return;
                _pendingResize = false;
                _isResizing = true;
                _resizeRect.Stroke = HighlightBrush;
                _resizeRect.StrokeThickness = 2;
            }
            if (!_isResizing) return;

            // Smooth for the whole gesture — nothing quantizes until release. The floor
            // is the bar line the grabbed segment meets (see BeginNoteStretch), so a
            // drag that reaches it simply stops there however much further it goes.
            double minPx = Math.Max(1.0, _resizeMinWidthPx);
            double dx = pos.X - _resizeStart.X;
            HideHoverLabel();
            if (!_resizeFromLeft)
            {
                _resizeRect.Width = Math.Max(minPx, _resizeOrigWidthPx + dx);
                MirrorChordStretchSiblings();
                ShowStretchSnapLineForEnd(_resizeSegmentStartAbs, _resizeHeadStartAbs, _resizeRect.Width);
                return;
            }

            // From the start: the right edge stays put and the left edge follows the
            // pointer, never before the start of the piece.
            double rightPx = _resizeOrigLeftPx + _resizeOrigWidthPx;
            double maxLeftPx = Math.Max(0.0, rightPx - minPx);
            double newLeftPx = Math.Clamp(_resizeOrigLeftPx + dx, 0.0, maxLeftPx);
            Canvas.SetLeft(_resizeRect, newLeftPx);
            _resizeRect.Width = Math.Max(1.0, rightPx - newLeftPx);
            MirrorChordStretchSiblings();
            ShowStretchSnapLineForStart(_resizeSegmentEndAbs, _resizeChainEndAbs, newLeftPx);
        }

        /// <summary>
        /// True for the one mouse-move event in which a note rectangle's own handler
        /// has just placed the snap-to line at a stretch edge. The event reaches
        /// NoteCanvas_MouseMove next, which would otherwise hide or move the line.
        /// </summary>
        private bool _stretchSnapLineHover;

        /// <summary>
        /// Where the stretched note's END will be stored if the pointer is released
        /// with the grabbed segment's rectangle at <paramref name="widthPx"/>: the
        /// pointer's position, moved to the toolbar's snap-to grid when Snap is on.
        /// Measured from the start of the grabbed SEGMENT — the note's own start, or
        /// for a tied note the last bar line it crosses. The end never comes back
        /// past that segment's start (D106 second amendment: a shortening drag stops
        /// at the last bar line the note crosses, and landing there removes the
        /// segment past it); a note that crosses no bar line keeps the shortest
        /// length. The one computation behind both the line shown during the drag
        /// and the length written on release, so the two cannot disagree.
        /// </summary>
        private static ulong StretchedEndChronon(
            ulong segmentStartAbs, ulong headStartAbs, double widthPx, double pxPerChronon, PianoRollViewModel? vm)
        {
            double newEndPx = segmentStartAbs * pxPerChronon + widthPx;
            ulong endAbs = (ulong)Math.Max(0.0, Math.Round(newEndPx / pxPerChronon));
            if (vm != null && vm.SnapEnabled)
                endAbs = SnapChrononToGrid(endAbs, vm.SnapToGridDivision, headStartAbs);
            ulong minEndAbs = segmentStartAbs > headStartAbs
                ? segmentStartAbs
                : headStartAbs + MinStretchChronons;
            return endAbs < minEndAbs ? minEndAbs : endAbs;
        }

        /// <summary>
        /// The mirror for a stretch from the note's START (D106 fourth amendment):
        /// where the start will be stored if the pointer is released with the grabbed
        /// segment's left edge at <paramref name="leftPx"/>, moved to the snap-to grid
        /// when Snap is on — never at or past the note's end. The start never passes
        /// the grabbed segment's end (for a tied note, the first bar line it crosses;
        /// landing there removes the segment before it); a note that crosses no bar
        /// line keeps the shortest length.
        /// </summary>
        private static ulong StretchedStartChronon(
            ulong segmentEndAbs, ulong chainEndAbs, double leftPx, double pxPerChronon, PianoRollViewModel? vm)
        {
            ulong startAbs = (ulong)Math.Max(0.0, Math.Round(leftPx / pxPerChronon));
            if (vm != null && vm.SnapEnabled)
                startAbs = SnapChrononToGridBelow(startAbs, vm.SnapToGridDivision, chainEndAbs);
            ulong maxStartAbs = segmentEndAbs < chainEndAbs
                ? segmentEndAbs
                : (chainEndAbs > MinStretchChronons ? chainEndAbs - MinStretchChronons : 0UL);
            return startAbs > maxStartAbs ? maxStartAbs : startAbs;
        }

        /// <summary>
        /// His order 2026-10-08: while Snap is on, the snap-to line stands at the grid
        /// position the stretched edge will take on release — during the drag, and
        /// already while the pointer rests in the grab zone with the resize cursor
        /// showing. The note's edge itself still follows the pointer smoothly (D106
        /// item 1). With Snap off nothing will move on release, so no line is shown.
        /// </summary>
        private void ShowStretchSnapLineForEnd(ulong segmentStartAbs, ulong headStartAbs, double widthPx)
        {
            var vm = GetPianoRollViewModel();
            double pxPerChronon = GetPixelsPerChronon();
            if (vm == null || !vm.SnapEnabled || pxPerChronon <= 0)
            {
                SnapCrosshairCanvas.Visibility = Visibility.Collapsed;
                return;
            }
            ShowStretchSnapLineAt(
                StretchedEndChronon(segmentStartAbs, headStartAbs, widthPx, pxPerChronon, vm) * pxPerChronon);
        }

        private void ShowStretchSnapLineForStart(ulong segmentEndAbs, ulong chainEndAbs, double leftPx)
        {
            var vm = GetPianoRollViewModel();
            double pxPerChronon = GetPixelsPerChronon();
            if (vm == null || !vm.SnapEnabled || pxPerChronon <= 0)
            {
                SnapCrosshairCanvas.Visibility = Visibility.Collapsed;
                return;
            }
            ShowStretchSnapLineAt(
                StretchedStartChronon(segmentEndAbs, chainEndAbs, leftPx, pxPerChronon, vm) * pxPerChronon);
        }

        private void ShowStretchSnapLineAt(double x)
        {
            SnapCrosshairV.X1 = x;
            SnapCrosshairV.X2 = x;
            SnapCrosshairV.Stroke = StretchSnapLineBrush;
            SnapCrosshairCanvas.Visibility = Visibility.Visible;
        }

        private static readonly Brush StretchSnapLineBrush = FrozenBrush(Color.FromRgb(0xFF, 0xD7, 0x00));

        private void CommitNoteStretch()
        {
            var rect = _resizeRect;
            var note = _resizeNote;
            bool wasStretching = _isResizing;
            bool fromLeft = _resizeFromLeft;

            if (rect != null && rect.IsMouseCaptured)
            {
                try { rect.ReleaseMouseCapture(); } catch { }
            }

            _pendingResize = false;
            _isResizing = false;
            _resizeRect = null;
            _resizeNote = null;
            var stretchedChord = _resizeChord;
            _resizeChord = null;
            if (wasStretching) SnapCrosshairCanvas.Visibility = Visibility.Collapsed;

            // His order 2026-10-20: a chord stretch commits through its own path.
            if (rect != null && stretchedChord != null)
            {
                CommitChordStretch(rect, stretchedChord, wasStretching, fromLeft);
                return;
            }

            if (rect == null || note == null) { AbandonActiveEdit(); return; }

            if (!wasStretching)
            {
                // Pressed on the edge but never moved: an ordinary selecting click.
                AbandonActiveEdit();
                rect.Stroke = _resizeOrigStroke;
                rect.StrokeThickness = _resizeOrigStrokeThickness;
                SelectByClick(rect, note, skipPreview: true);
                return;
            }

            double pxPerChronon = GetPixelsPerChronon();
            if (pxPerChronon <= 0) { AbandonActiveEdit(); RenderContent(); return; }

            if (fromLeft)
            {
                CommitNoteStretchFromStart(rect, note, pxPerChronon);
                return;
            }

            // The grabbed segment is the logical note's last; its chain head owns the
            // length. The END is measured from the grabbed segment's start, because the
            // rectangle that was dragged is that segment's; the LENGTH is then counted
            // from the head's start.
            var chain = CollectTiedChain(note, OrderedNotesOnChannel(note.Channel));
            var head = chain.Count > 0 ? chain[0] : note;

            var vm = GetPianoRollViewModel();
            bool snapped = vm != null && vm.SnapEnabled;
            ulong desiredEndAbs = StretchedEndChronon(
                note.AbsoluteStartTime, head.AbsoluteStartTime, rect.Width, pxPerChronon, vm);
            ulong newTotal = desiredEndAbs - head.AbsoluteStartTime;

            ulong oldTotal = 0;
            foreach (var seg in chain) oldTotal += seg.MetricChronons ?? 0UL;

            // The keypad lane's three buttons say what a lengthening note does to what
            // follows (D269, which replaced D167's two-state button). SHIFT held through
            // the drag still gives the other behaviour for that one drag, but with three
            // modes "the other" needs saying: Shift over OVERWRITE gives PUSH, and
            // Shift over EITHER push mode gives OVERWRITE. Push All is reachable
            // from the buttons only. [DESIGNER — D167 gave Shift the two-mode inversion
            // and a third mode leaves it undefined; his word can replace this.]
            // Room is cleared BEFORE the note takes its new length, so the display-width
            // clip against the next note (BuildMonophonicDisplayDurations) no longer bites
            // — that clip is what made the first build appear to snap back on release even
            // though the model had changed.
            var mode = CurrentLengthenMode();
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                mode = mode == Services.Settings.LengthenMode.Overwrite
                    ? Services.Settings.LengthenMode.Push
                    : Services.Settings.LengthenMode.Overwrite;
            }
            if (newTotal > oldTotal)
                MakeRoomForLengthenedNote(chain, newTotal - oldTotal, mode);

            ApplyLogicalNoteLength(head, chain, newTotal);

            // D107: no space may be left unfilled in a channel's visual representation.
            // A shortened note therefore hands its vacated span to artifacts, exactly as
            // a deleted note does — one per bar the span covers, so the per-bar offset
            // bookkeeping stays intact. His report 2026-10-08 (a lengthened note left
            // "a gap ... with no rest artifact"): the walk now runs from the note's
            // start to the start of whatever follows it afterwards, in BOTH directions
            // of the stretch, and fills every hole it finds rather than one assumed span.
            ulong newEndAbs = head.AbsoluteStartTime + newTotal;
            ulong oldEndAbs = head.AbsoluteStartTime + oldTotal;
            // D440: a shortened note's time goes to what follows it — a rest or an artifact
            // extended over it, a rest before a note.
            if (newTotal < oldTotal)
                FillShortenedGap(head.Channel, newEndAbs, oldEndAbs, gapAfterNote: true);
            FillGapsInSpan(
                head.Channel,
                head.AbsoluteStartTime,
                Math.Max(oldEndAbs, NextEventStartAtOrAfter(head.Channel, newEndAbs) ?? newEndAbs));
            RenderContent();

            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"Note stretched:{head.GetNoteName()} ch{head.Channel} " +
                    $"{DescribeLength(oldTotal)} → {DescribeLength(newTotal)} " +
                    $"({(snapped ? $"snapped to {vm!.SelectedSnapTo.Label}" : "free, snap off")}" +
                    $"{(newTotal > oldTotal ? mode switch
                    {
                        Services.Settings.LengthenMode.Push => ", pushed what follows right on this channel",
                        Services.Settings.LengthenMode.PushAll => ", pushed what follows right on every channel",
                        _ => ", wrote over what follows",
                    } : "")}).");
            }
            catch { }

            CommitActiveEdit();
        }

        /// <summary>
        /// The release of a stretch from the note's START (D106 fourth amendment, his
        /// order 2026-10-08). The end stays where it is; the start moves. A start
        /// moved EARLIER writes over what stood there — his choice that day between
        /// writing over and a leftward push: the event before the note keeps its
        /// start and is shortened to end where the note now begins, and is removed if
        /// covered whole. The keypad lane's buttons and Shift do not apply, since
        /// "push right" has no meaning for growth to the left. A start moved LATER
        /// hands the vacated span to artifacts (D107).
        /// </summary>
        private void CommitNoteStretchFromStart(Rectangle rect, ZyNote note, double pxPerChronon)
        {
            // The grabbed segment is the logical note's first — its head.
            var chain = CollectTiedChain(note, OrderedNotesOnChannel(note.Channel));
            var head = chain.Count > 0 ? chain[0] : note;
            var tail = chain.Count > 0 ? chain[^1] : note;
            ulong oldStartAbs = head.AbsoluteStartTime;
            ulong chainEndAbs = tail.AbsoluteStartTime + (tail.MetricChronons ?? 0UL);
            ulong segmentEndAbs = note.AbsoluteStartTime + (note.MetricChronons ?? 0UL);

            var vm = GetPianoRollViewModel();
            bool snapped = vm != null && vm.SnapEnabled;
            ulong newStartAbs = StretchedStartChronon(segmentEndAbs, chainEndAbs, RectLeftPx(rect), pxPerChronon, vm);

            ulong oldTotal = 0;
            foreach (var seg in chain) oldTotal += seg.MetricChronons ?? 0UL;

            // What the growth does to what stood BEFORE the note is the keypad lane's
            // three buttons, read exactly as for a growth to the right (D269; his
            // reversal 2026-10-08 of the morning's write-over-only choice). Shift
            // gives the other behaviour for this one drag, as in CommitNoteStretch.
            var mode = CurrentLengthenMode();
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                mode = mode == Services.Settings.LengthenMode.Overwrite
                    ? Services.Settings.LengthenMode.Push
                    : Services.Settings.LengthenMode.Overwrite;
            }
            bool limitedByPieceStart = false;
            if (newStartAbs < oldStartAbs)
            {
                ulong growth = oldStartAbs - newStartAbs;
                if (mode == Services.Settings.LengthenMode.Overwrite)
                {
                    ClearChannelSpan(head.Channel, newStartAbs, oldStartAbs);
                }
                else
                {
                    ulong pushed = PushEventsEarlier(
                        head.Channel, oldStartAbs, growth,
                        allChannels: mode == Services.Settings.LengthenMode.PushAll);
                    if (pushed < growth)
                    {
                        // The push met the start of the piece: the note grows only as
                        // far as the room allowed.
                        limitedByPieceStart = true;
                        newStartAbs = oldStartAbs - pushed;
                    }
                }
            }
            ulong newTotal = chainEndAbs - newStartAbs;

            ApplyLogicalNoteStart(head, chain, newStartAbs, newTotal);

            // D440: a start moved later gives [old start, new start) to what came before
            // the note — a rest or an artifact extended over it, a rest after a note.
            if (newStartAbs > oldStartAbs)
                FillShortenedGap(head.Channel, oldStartAbs, newStartAbs, gapAfterNote: false);

            // D107: a start moved later leaves [old start, new start) to artifacts;
            // a start moved earlier leaves no hole, what came before having been
            // shortened or moved to meet it.
            FillGapsInSpan(head.Channel, Math.Min(oldStartAbs, newStartAbs), chainEndAbs);

            RenderContent();

            string startMoved = newStartAbs < oldStartAbs
                ? $"{DescribeLength(oldStartAbs - newStartAbs)} earlier" + mode switch
                {
                    Services.Settings.LengthenMode.Push => ", pushed what came before earlier on this channel",
                    Services.Settings.LengthenMode.PushAll => ", pushed what came before earlier on every channel",
                    _ => ", wrote over what came before",
                }
                : newStartAbs > oldStartAbs
                    ? $"{DescribeLength(newStartAbs - oldStartAbs)} later"
                    : "unchanged";
            if (limitedByPieceStart) startMoved += ", limited by the start of the piece";

            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"Note stretched from its start: {head.GetNoteName()} ch{head.Channel} " +
                    $"{DescribeLength(oldTotal)} → {DescribeLength(newTotal)}, start {startMoved} " +
                    $"({(snapped ? $"snapped to {vm!.SelectedSnapTo.Label}" : "free, snap off")}).");
            }
            catch { }

            CommitActiveEdit();
        }

        /// <summary>
        /// Gives the logical note the start <paramref name="newStartAbs"/> and the
        /// length <paramref name="newTotal"/>, its end therefore unmoved. As
        /// <see cref="ApplyLogicalNoteLength"/> does, every continuation segment is
        /// removed and the head re-split from scratch; the head is taken out of its
        /// bar and put back where its new start falls, since that may be another bar.
        /// </summary>
        private void ApplyLogicalNoteStart(ZyNote head, List<ZyNote> chain, ulong newStartAbs, ulong newTotal)
        {
            ulong oldTotal = 0;
            foreach (var seg in chain) oldTotal += seg.MetricChronons ?? 0UL;

            foreach (var seg in chain)
            {
                if (ReferenceEquals(seg, head)) continue;
                _selectedEvents.Remove(seg);
                FindChannelBarForEvent(seg)?.RemoveEvent(seg);
            }
            ClearTieFlag(head, TieFlags.Right);

            ulong oldStartAbs = head.AbsoluteStartTime;
            if (newStartAbs != oldStartAbs)
            {
                FindChannelBarForEvent(head)?.RemoveEvent(head);
                head.MetricChronons = newTotal;
                if (!PlaceEventAtChronon(head, newStartAbs))
                {
                    // No bar holds that position: put the note back where it was
                    // rather than lose it.
                    head.MetricChronons = oldTotal;
                    PlaceEventAtChronon(head, oldStartAbs);
                    return;
                }
            }
            else
            {
                head.MetricChronons = newTotal;
            }
            if (newTotal != oldTotal)
                head.AlteredByUser = true;
            try { SplitNoteAtBarLinesIfMetric(head); } catch { }
        }

        #region Channel transfer (ruling D219)

        /// <summary>
        /// The destination channels a drag on this lane writes its events to
        /// (ruling D219) — the channels picked on the Velocity / Aftertouch lane's
        /// circle buttons while that lane stands in its A state with no solo running, narrowed to
        /// the channels THIS lane draws. A picked channel the lane does not draw is
        /// dropped rather than refused: it is a pitch-surface channel outside the
        /// current view set, and material written there would land where nothing shows
        /// it. An empty list means no destination is named and the drag stays on its
        /// own channels.
        /// </summary>
        private List<int> ResolveTransferDestinations()
        {
            var vm = GetPianoRollViewModel();
            var picked = vm?.TransferDestinationChannels;
            if (picked == null || picked.Count == 0) return new List<int>();

            var drawn = ChannelIndices != null ? new HashSet<int>(ChannelIndices) : null;
            var result = new List<int>();
            foreach (int ch in picked)
                if (drawn == null || drawn.Contains(ch)) result.Add(ch);
            result.Sort();
            return result;
        }

        /// <summary>
        /// One logical event a transfer carries. A tied chain of per-bar segments is ONE
        /// item: <see cref="Head"/> is its first segment, <see cref="TotalLength"/> the
        /// whole sounding length, and <see cref="TiedChain"/> every segment. Anything
        /// else — a rest, an artifact, a chord, an a-metric event — is one item with a
        /// null chain and its own length.
        /// </summary>
        private readonly record struct TransferItem(
            ChannelEvent Head,
            int SourceChannel,
            ulong OriginalStart,
            ulong OriginalEnd,
            ulong TotalLength,
            List<ZyNote>? TiedChain,
            List<ZyChord>? ChordChain = null);   // D386: a tied chord's segments

        /// <summary>
        /// The logical events the drag is carrying, one entry per sounding thing —
        /// collected before anything is written, so the tie chains read here are the
        /// ones that stood at the press.
        /// </summary>
        private List<TransferItem> CollectTransferItems(List<ChannelEvent>? from = null)
        {
            // D384: the copy box collects from the selection; a drag from its origins.
            var moving = from ?? (_groupDragOrigins.Count > 0
                ? _groupDragOrigins.Keys.ToList()
                : (_dragEvent != null ? new List<ChannelEvent> { _dragEvent } : new List<ChannelEvent>()));

            var items = new List<TransferItem>();
            var seenHeads = new HashSet<ChannelEvent>();
            var orderedByChannel = new Dictionary<int, List<ZyNote>>();

            foreach (var evt in moving)
            {
                if (evt is ZyNote note)
                {
                    if (!orderedByChannel.TryGetValue(note.Channel, out var ordered))
                        orderedByChannel[note.Channel] = ordered = OrderedNotesOnChannel(note.Channel);
                    var chain = CollectTiedChain(note, ordered);
                    if (chain.Count == 0) chain = new List<ZyNote> { note };
                    var head = chain[0];
                    // Two segments of one tied note may both be selected; the note is
                    // carried once.
                    if (!seenHeads.Add(head)) continue;
                    ulong total = 0;
                    foreach (var seg in chain) total += seg.MetricChronons ?? 0UL;
                    var tail = chain[chain.Count - 1];
                    items.Add(new TransferItem(
                        head, head.Channel, head.AbsoluteStartTime,
                        tail.AbsoluteStartTime + (tail.MetricChronons ?? 0UL), total, chain));
                }
                else if (evt is ZyChord chord && chord.Tie != TieFlags.None)
                {
                    // D386: a tied chord is carried once, whole, as a tied note is.
                    var chordChain = CollectTiedChordChain(chord);
                    var chordHead = chordChain[0];
                    if (!seenHeads.Add(chordHead)) continue;
                    var chordTail = chordChain[chordChain.Count - 1];
                    items.Add(new TransferItem(
                        chordHead, chordHead.Channel, chordHead.AbsoluteStartTime,
                        chordTail.AbsoluteStartTime + (chordTail.MetricChronons ?? 0UL),
                        ChainLength(chordChain), null, chordChain));
                }
                else
                {
                    if (!seenHeads.Add(evt)) continue;
                    ulong len = evt.MetricChronons ?? 0UL;
                    items.Add(new TransferItem(
                        evt, evt.Channel, evt.AbsoluteStartTime,
                        evt.AbsoluteStartTime + len, len, null));
                }
            }
            return items;
        }

        /// <summary>
        /// Commits a drag that carries its events onto destination channels, copies
        /// them where they fall, or both (ruling D219). This is the one path for every
        /// drag that is not a plain single-channel move; the plain move keeps its own
        /// path and its Write / Shift Right menu.
        ///
        /// <para>What it does, in order: maps source channels onto destination channels;
        /// applies pitch; takes the moved material out of its source channels (a move)
        /// or clones it (a copy); REPLACES the covered span on each destination channel;
        /// writes the material there; and fills every span left unfilled, at the source
        /// and at the destination alike, with artifacts (D107).</para>
        ///
        /// <para>Returns true when something was written. Sets
        /// <paramref name="refusalReason"/> and returns false when the source and
        /// destination channel counts do not correspond — nothing is written in that
        /// case, the check running before any mutation.</para>
        /// </summary>
        private bool CommitChannelTransfer(
            IReadOnlyList<int> destinations, long deltaChronons, int newMidi, out string? refusalReason,
            List<ChannelEvent>? carried = null, ChannelTransfer.Mapping? givenMapping = null)
        {
            refusalReason = null;
            // D562: the Notation names the events carried and the mapping (each staff onto the
            // staff the drag put it on) itself; the roll's own drag names neither.
            var items = CollectTransferItems(carried);
            if (items.Count == 0) return false;

            var sources = items.Select(i => i.SourceChannel).Distinct().OrderBy(c => c).ToList();
            var mapping = givenMapping ?? ChannelTransfer.MapChannels(sources, destinations, out refusalReason);
            if (refusalReason != null) return false;
            if (mapping == null)
            {
                // No destination named: every channel writes to itself. The pass still
                // runs, because it is what carries a multi-channel move and a Ctrl-held
                // in-place copy.
                var identity = new Dictionary<int, IReadOnlyList<int>>();
                foreach (int s in sources) identity[s] = new[] { s };
                mapping = new ChannelTransfer.Mapping(identity);
            }

            // ISS-147: the recording covers every channel the pass can touch — the
            // sources it vacates and the destinations it replaces.
            var touchedChannels = new HashSet<int>(sources);
            foreach (int d in mapping.Destinations) touchedChannels.Add(d);
            _activeEdit = BeginEdit(DescribeTransfer(items.Count, mapping), touchedChannels);
            _editAwaitingMenu = false;

            // Pitch. A MOVE takes the full D142 commit on the dragged notes first —
            // each channel's own context, its spelling, and the inflection pass over
            // that channel's neighbours — and the notes then travel carrying their new
            // pitches. A COPY cannot take that pass: it rewrites NEIGHBOURS of the moved
            // notes to keep the mutable-step rules, and a copy must leave its source
            // exactly as it found it. So a copy takes the per-channel delta and the
            // spelling alone, and arrives un-reinflected — against neither the source's
            // neighbours nor the destination's.
            var copyPitchTargets = new Dictionary<ChannelEvent, int>();
            if (newMidi != _dragInitialPitch)
            {
                if (!_dragIsCopy)
                {
                    CommitPitchMove(newMidi);
                }
                else if (_dragEvent is ZyNote draggedNote)
                {
                    foreach (var perChannel in BuildPerChannelPitchTargets(newMidi, draggedNote))
                        foreach (var kv in perChannel.Value)
                            copyPitchTargets[kv.Key] = kv.Value;
                }
            }

            // Every span the pass disturbs, to be reconciled against D107 at the end.
            var spansToReconcile = new List<(int channel, ulong start, ulong end)>();
            var placements = new List<(ChannelEvent evt, int destChannel, ulong newStart)>();

            foreach (var item in items)
            {
                if (!mapping.SourceToDestinations.TryGetValue(item.SourceChannel, out var dests)) continue;
                ulong newStart = (ulong)Math.Max(0L, (long)item.OriginalStart + deltaChronons);

                for (int i = 0; i < dests.Count; i++)
                {
                    // On a move the first destination takes the original event itself;
                    // any further destination takes a copy, the material having to
                    // exist in more than one place. Every placement of a copy drag is
                    // a copy.
                    bool reuseOriginal = !_dragIsCopy && i == 0;
                    ChannelEvent placed = reuseOriginal
                        ? TakeItemOutOfSourceChannel(item, spansToReconcile)
                        : CloneTransferItem(item, copyPitchTargets);
                    placements.Add((placed, dests[i], newStart));
                }
            }

            if (placements.Count == 0) return false;

            // Replace the covered spans on each destination BEFORE writing: the
            // material arriving takes the space, and what stood there is written
            // over — shortened where an arrival overlaps it, gone where an arrival
            // covers it whole. EACH EVENT'S OWN SPAN, not the selection's bounding
            // span: destination material lying between two arriving events is not
            // covered by either and stands. The moved events were taken out of their
            // bars above, so a destination that is also a source cannot clear away
            // its own travelling material.
            foreach (var (evt, destChannel, newStart) in placements)
            {
                ulong len = evt.MetricChronons ?? 0UL;
                if (len == 0) continue;
                EnsureWorkspaceLength(newStart + len);
                ClearChannelSpan(destChannel, newStart, newStart + len);
                spansToReconcile.Add((destChannel, newStart, newStart + len));
            }

            bool wroteAnything = false;
            foreach (var (evt, destChannel, newStart) in placements)
            {
                evt.Channel = destChannel;
                // D141: the user's hand put this event here.
                evt.AlteredByUser = true;
                if (!PlaceEventAtChronon(evt, newStart)) continue;
                wroteAnything = true;
                // A note landing on a metric channel is cut into per-bar tied segments
                // again, so the invariant holds at the destination: no metric event
                // longer than the measure holding it. A no-op on a-metric bars (D112).
                if (evt is ZyNote placedNote) { try { SplitNoteAtBarLinesIfMetric(placedNote); } catch { } }
                else if (evt is ZyChord placedChord) { try { SplitChordAtBarLines(placedChord); } catch { } }   // D386
            }

            // D107: no space may be left unfilled. Every span the pass vacated or
            // replaced is walked and its holes filled with artifacts.
            foreach (var (channel, start, end) in spansToReconcile)
                FillGapsInSpan(channel, start, end);

            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"{(_dragIsCopy ? "Copied" : "Moved")} {items.Count} event(s) from channel(s) " +
                    $"{string.Join(",", sources)} to {string.Join(",", mapping.Destinations)}" +
                    $"{(deltaChronons != 0 ? $", {DescribeLength((ulong)Math.Abs(deltaChronons))} {(deltaChronons > 0 ? "later" : "earlier")}" : "")}.");
            }
            catch { }

            return wroteAnything;
        }

        /// <summary>The undo history's name for a transfer.</summary>
        private string DescribeTransfer(int itemCount, ChannelTransfer.Mapping mapping)
        {
            string what = itemCount == 1 ? "event" : $"{itemCount} events";
            if (mapping.IsIdentity) return _dragIsCopy ? $"Copy {what}" : $"Move {what}";
            string where = mapping.Destinations.Count == 1
                ? $"to channel {mapping.Destinations[0] + 1}"
                : $"to {mapping.Destinations.Count} channels";
            return _dragIsCopy ? $"Copy {what} {where}" : $"Move {what} {where}";
        }

        /// <summary>
        /// Lifts a moved item out of the channel it came from: the tied chain's
        /// continuation segments are removed, the head keeps the whole length with its
        /// forward tie cleared, and the head itself leaves its bar. The vacated span is
        /// recorded for the D107 reconciliation rather than filled here — the material
        /// may be landing back over part of it.
        /// </summary>
        private ChannelEvent TakeItemOutOfSourceChannel(
            TransferItem item, List<(int channel, ulong start, ulong end)> spansToReconcile)
        {
            if (item.TiedChain is { Count: > 0 } chain)
            {
                foreach (var seg in chain)
                {
                    if (ReferenceEquals(seg, item.Head)) continue;
                    _selectedEvents.Remove(seg);
                    FindChannelBarForEvent(seg)?.RemoveEvent(seg);
                }
                if (item.Head is ZyNote headNote)
                {
                    ClearTieFlag(headNote, TieFlags.Right);
                    headNote.MetricChronons = item.TotalLength;
                }
            }
            if (item.ChordChain is { Count: > 0 } chordChain && item.Head is ZyChord headChord)
            {
                // D386: the same for a tied chord.
                foreach (var seg in chordChain)
                {
                    if (ReferenceEquals(seg, headChord)) continue;
                    _selectedEvents.Remove(seg);
                    FindChannelBarForEvent(seg)?.RemoveEvent(seg);
                }
                headChord.Tie = TieFlags.None;
                headChord.MetricChronons = item.TotalLength;
                foreach (var tone in headChord.Notes) tone.MetricChronons = item.TotalLength;
            }
            _selectedEvents.Remove(item.Head);
            FindChannelBarForEvent(item.Head)?.RemoveEvent(item.Head);
            spansToReconcile.Add((item.SourceChannel, item.OriginalStart, item.OriginalEnd));
            return item.Head;
        }

        /// <summary>
        /// A fresh event carrying the same material as <paramref name="item"/>, for a
        /// copy. A tied chain is copied as ONE note of the whole length with its ties
        /// cleared — the destination re-cuts it at its own bar lines. Velocity,
        /// aftertouch, accidental spelling, the D124 provenance and every other field
        /// the type's Clone carries travel with it; the clone takes a new event
        /// identity, so the two are separate events from the moment they exist.
        /// </summary>
        private ChannelEvent CloneTransferItem(
            TransferItem item, IReadOnlyDictionary<ChannelEvent, int> pitchTargets)
        {
            if (item.Head is not ICloneable cloneable || cloneable.Clone() is not ChannelEvent copy)
                return item.Head;

            copy.MetricChronons = item.TotalLength;
            if (copy is ZyChord copiedChord)
            {
                // D386: cut and tied again where it lands.
                copiedChord.Tie = TieFlags.None;
                foreach (var tone in copiedChord.Notes) tone.MetricChronons = item.TotalLength;
            }

            if (copy is ZyNote copyNote)
            {
                ClearTieFlag(copyNote, TieFlags.Right);
                ClearTieFlag(copyNote, TieFlags.Left);

                // The drag's pitch target was recorded against whichever segment of the
                // chain was captured, which need not be the head.
                int? target = null;
                if (pitchTargets.TryGetValue(item.Head, out int headTarget)) target = headTarget;
                else if (item.TiedChain != null)
                    foreach (var seg in item.TiedChain)
                        if (pitchTargets.TryGetValue(seg, out int segTarget)) { target = segTarget; break; }

                if (target is int midi)
                {
                    copyNote.MidiNoteNum = midi;
                    var ctx = _dragChannelContexts.TryGetValue(item.SourceChannel, out var resolved)
                        ? resolved
                        : PitchContextResolver.NeutralChromatic();
                    NoteTransposition.ApplySpelling(copyNote, ctx);
                }
            }
            return copy;
        }

        /// <summary>
        /// Puts <paramref name="evt"/> at <paramref name="newAbsStart"/> on the channel
        /// it currently names, binding it to that time's measure and bar. Unlike
        /// <see cref="RelocateEventToChronon"/> this removes nothing and back-fills
        /// nothing: the transfer has already taken its material out of the source and
        /// cleared the destination span. Returns false when the time lies past the end
        /// of the material, in which case nothing is written.
        /// </summary>
        private bool PlaceEventAtChronon(ChannelEvent evt, ulong newAbsStart)
        {
            var measures = GetMeasuresList();
            if (measures == null) return false;
            var measure = measures.FirstOrDefault(m =>
                newAbsStart >= m.StartTime && newAbsStart < m.StartTime + m.Duration);
            if (measure == null) return false;

            evt.AbsoluteStartTime = newAbsStart;
            evt.StartTime = newAbsStart - measure.StartTime;
            evt.MeasureNumber = measure.MeasureNumber;
            evt.Composition = Composition;
            measure.GetChannelBar(evt.Channel)?.AddEvent(evt);
            return true;
        }

        /// <summary>
        /// Empties the span [<paramref name="spanStart"/>, <paramref name="spanEnd"/>)
        /// on one channel so arriving material can take it (ruling D219's replace).
        /// What stood there is written over by the same rule the D106 stretch uses: an
        /// event the span covers whole is removed; an event the span overlaps is
        /// shortened by the overlap; an event the span sits inside keeps only the part
        /// before it, the tail being lost. Ties at the boundary are severed, the two
        /// sides no longer being one sound.
        /// <para>With <paramref name="takeTimeOut"/> (D439 fourth amendment, Resize all: the
        /// span is TAKEN OUT and what follows closes up) an event the span sits inside keeps
        /// its tail instead: it is shortened by the span's length and its ties stand, since
        /// the music after the span moves up to meet its head.</para>
        /// </summary>
        private void ClearChannelSpan(int channel, ulong spanStart, ulong spanEnd,
            ISet<ChannelEvent>? spare = null, bool takeTimeOut = false)
        {
            if (spanEnd <= spanStart) return;
            var measures = GetMeasuresList();
            if (measures == null) return;

            var toRemove = new List<(ChannelBar bar, ChannelEvent evt)>();
            var toShorten = new List<(ChannelEvent evt, ulong newLength)>();
            var toPushStart = new List<(ChannelEvent evt, ulong newStart, ulong newLength)>();

            foreach (var m in measures)
            {
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var evt in bar.Events.ToList())
                {
                    // The events being moved are not written over by their own arrival.
                    if (spare != null && spare.Contains(evt)) continue;
                    ulong evtStart = evt.AbsoluteStartTime;
                    ulong evtLen = evt.MetricChronons ?? 0UL;
                    ulong evtEnd = evtStart + evtLen;
                    if (evtEnd <= spanStart || evtStart >= spanEnd) continue;

                    bool startsInside = evtStart >= spanStart;
                    bool endsInside = evtEnd <= spanEnd;

                    if (startsInside && endsInside)
                    {
                        toRemove.Add((bar, evt));
                    }
                    else if (!startsInside && !endsInside && takeTimeOut)
                    {
                        // Sounds across the whole span being taken out: it loses that
                        // much and keeps head and tail (D439 fourth amendment).
                        toShorten.Add((evt, evtLen - (spanEnd - spanStart)));
                    }
                    else if (!startsInside)
                    {
                        // Overlaps the left edge — and, when it also runs past the right
                        // edge, the part beyond is lost, exactly as a note written over
                        // by a lengthening neighbour loses its covered part.
                        toShorten.Add((evt, spanStart - evtStart));
                        if (evt is ZyNote leftNote) ClearTieFlag(leftNote, TieFlags.Right);
                        if (evt is ZyChord leftChord) SeverChordTiesOnSide(leftChord, TieFlags.Right);   // D386
                    }
                    else
                    {
                        toPushStart.Add((evt, spanEnd, evtEnd - spanEnd));
                        if (evt is ZyNote rightNote) ClearTieFlag(rightNote, TieFlags.Left);
                        if (evt is ZyChord rightChord) SeverChordTiesOnSide(rightChord, TieFlags.Left);   // D386
                    }
                }
            }

            foreach (var (bar, evt) in toRemove)
            {
                _selectedEvents.Remove(evt);
                if (evt is ZyNote removedNote) BreakTiesToNeighbors(removedNote);
                if (evt is ZyChord removedChord) SeverChordTies(removedChord);   // D386
                bar.RemoveEvent(evt);
            }
            foreach (var (evt, newLength) in toShorten)
                evt.MetricChronons = newLength;
            foreach (var (evt, newStart, newLength) in toPushStart)
            {
                FindChannelBarForEvent(evt)?.RemoveEvent(evt);
                evt.MetricChronons = newLength;
                PlaceEventAtChronon(evt, newStart);
            }
        }

        /// <summary>
        /// Walks one channel across a span and fills every hole in it with artifacts
        /// (ruling D107). Used after a transfer, where a span may be part vacated and
        /// part re-occupied: filling the holes rather than the whole span is what keeps
        /// the pass from writing an artifact over material that has just arrived.
        /// </summary>
        private void FillGapsInSpan(int channel, ulong spanStart, ulong spanEnd)
        {
            foreach (var (s, e) in ComputeHolesInSpan(channel, spanStart, spanEnd))
                FillSpanWithArtifacts(channel, s, e);
        }

        /// <summary>
        /// The start of the earliest event on <paramref name="channel"/> that starts at
        /// or after <paramref name="fromAbs"/>, or null when nothing follows.
        /// </summary>
        private ulong? NextEventStartAtOrAfter(int channel, ulong fromAbs)
        {
            var measures = GetMeasuresList();
            if (measures == null) return null;
            ulong? earliest = null;
            foreach (var m in measures)
            {
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var evt in bar.Events)
                {
                    ulong s = evt.AbsoluteStartTime;
                    if (s >= fromAbs && (earliest == null || s < earliest.Value)) earliest = s;
                }
            }
            return earliest;
        }

        /// <summary>
        /// Walks one channel across a span and returns every hole — every sub-span
        /// no event covers — in ascending order. The D107 fill passes build on it:
        /// <see cref="FillGapsInSpan"/> fills each hole per bar, and the Close the
        /// Gap pass (ruling D259) fills each with one spanning event on an a-metric
        /// channel.
        /// </summary>
        private List<(ulong Start, ulong End)> ComputeHolesInSpan(int channel, ulong spanStart, ulong spanEnd)
        {
            var holes = new List<(ulong Start, ulong End)>();
            if (spanEnd <= spanStart) return holes;
            var measures = GetMeasuresList();
            if (measures == null) return holes;

            var occupied = new List<(ulong start, ulong end)>();
            foreach (var m in measures)
            {
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var evt in bar.Events)
                {
                    ulong s = evt.AbsoluteStartTime;
                    ulong e = s + (evt.MetricChronons ?? 0UL);
                    if (e <= spanStart || s >= spanEnd) continue;
                    occupied.Add((Math.Max(s, spanStart), Math.Min(e, spanEnd)));
                }
            }
            occupied.Sort((a, b) => a.start.CompareTo(b.start));

            ulong cursor = spanStart;
            foreach (var (s, e) in occupied)
            {
                if (s > cursor) holes.Add((cursor, s));
                if (e > cursor) cursor = e;
                if (cursor >= spanEnd) break;
            }
            if (cursor < spanEnd) holes.Add((cursor, spanEnd));
            return holes;
        }

        #endregion

        /// <summary>
        /// Fills a vacated span on one channel with artifacts, one per bar the span
        /// covers (ruling D107: no space may be left unfilled in a channel's visual
        /// representation). Splitting per bar keeps the same bar-local offset
        /// bookkeeping every other event on the channel uses.
        /// </summary>
        private void FillSpanWithArtifacts(int channel, ulong spanStart, ulong spanEnd)
        {
            if (spanEnd <= spanStart) return;
            var measures = GetMeasuresList();
            if (measures == null) return;

            ulong cursor = spanStart;
            foreach (var m in measures)
            {
                ulong measureStart = m.StartTime;
                ulong measureEnd = measureStart + m.Duration;
                if (measureEnd <= cursor) continue;
                if (measureStart >= spanEnd) break;

                ulong segStart = Math.Max(cursor, measureStart);
                ulong segEnd = Math.Min(spanEnd, measureEnd);
                if (segEnd <= segStart) continue;

                var bar = m.GetChannelBar(channel);
                // The annotation channel holds markers only, no filler — its bar refuses an
                // artifact outright. Close the Gap and Resize all take every channel in, and
                // their hole pass reached it whenever a marker stood after the gap: the program
                // closed on the refusal (his report 2026-11-24, a dot key under Resize all).
                if (bar != null && bar is not ChannelBar_Annotation)
                {
                    var artifact = new ZyArtifact(segStart - measureStart, segEnd - segStart, channel)
                    {
                        AbsoluteStartTime = segStart,
                        MeasureNumber = m.MeasureNumber,
                        Composition = Composition
                    };
                    bar.AddEvent(artifact);
                }

                cursor = segEnd;
                if (cursor >= spanEnd) break;
            }
        }

        /// <summary>
        /// Clears the space a lengthening note is growing into, in whichever of the three
        /// ways the keypad lane's buttons name (ruling D269, replacing D167's two):
        /// <list type="bullet">
        /// <item>OVERWRITE — the events after it are shortened, and consumed outright
        /// where the growth covers them whole. Nothing moves.</item>
        /// <item>PUSH — everything later on the note's OWN channel moves right by
        /// the growth. Other channels stand.</item>
        /// <item>PUSH ALL — everything later on EVERY channel moves right by the
        /// growth, so the voices keep their alignment. A running channel solo narrows
        /// that to the soloed channels, the same scope Close the Gap uses (D259).</item>
        /// </list>
        /// Under either push, the span the pushed events left on the note's OWN channel is
        /// emptied for the note to grow into: a move leaves an artifact where each event
        /// stood, which the other channels keep and which the growing note, lengthened in
        /// place, would otherwise lie over (his 2026-10-30 report of several rests on one
        /// note line).
        /// </summary>
        private void MakeRoomForLengthenedNote(List<ZyNote> chain, ulong delta, Services.Settings.LengthenMode mode)
        {
            if (delta == 0 || chain.Count == 0) return;
            // GetMeasuresList (not GetActiveMeasures) — the concrete List the
            // split/consume helpers below take. Both hand back the same Measure objects.
            var measures = GetMeasuresList();
            if (measures == null) return;

            var tail = chain[chain.Count - 1];
            ulong fromAbs = tail.AbsoluteStartTime + (tail.MetricChronons ?? 0UL);

            if (mode == Services.Settings.LengthenMode.Push)
            {
                PushChannelEventsLater(tail.Channel, fromAbs, delta, measures);
                ClearChannelSpan(tail.Channel, fromAbs, fromAbs + delta);
                return;
            }

            if (mode == Services.Settings.LengthenMode.PushAll)
            {
                // The note's own channel always moves; the rest is the Close the Gap
                // scope, so a solo narrows this exactly as it narrows a close.
                foreach (int channel in GetCloseGapScopeChannels(new[] { tail.Channel }))
                    PushChannelEventsLater(channel, fromAbs, delta, measures);
                ClearChannelSpan(tail.Channel, fromAbs, fromAbs + delta);
                return;
            }

            int tailMeasureIdx = measures.FindIndex(m => m.MeasureNumber == tail.MeasureNumber);
            if (tailMeasureIdx < 0) return;
            ConsumeForwardAcrossMeasures(tail, delta, measures, tailMeasureIdx);
        }

        /// <summary>
        /// Moves every event on <paramref name="channel"/> starting at or after
        /// <paramref name="fromAbs"/> later by <paramref name="delta"/> chronons, latest
        /// first so the relocations never collide with each other.
        /// </summary>
        private void PushChannelEventsLater(int channel, ulong fromAbs, ulong delta, List<Measure> measures)
        {
            // Which events move, and in what order, is the stream service's — lifted out
            // of here on 2026-10-21 so the row staff's stream (D388) shares it. The moves
            // stay the lane's own: its relocation keeps the D107 back-fill and D141 marks.
            var toShift = StreamPush.EventsAtOrAfter(measures, new[] { channel }, fromAbs);
            // 2026-12-24 (the record under D439): a note or chord sounding across the point keeps
            // its place whole, its parts tied over a bar line as well; what comes after it moves.
            // Until then its later parts were pushed away from the first, the tie left on nothing.
            List<ZyNote>? ordered = null;
            toShift.RemoveAll(e => e is ZyNote or ZyChord
                                   && TiedPartsOf(e, ref ordered)[0].AbsoluteStartTime < fromAbs);
            if (toShift.Count == 0) return;

            ulong neededEnd = 0;
            foreach (var evt in toShift)
            {
                ulong end = evt.AbsoluteStartTime + delta + (evt.MetricChronons ?? 0UL);
                if (end > neededEnd) neededEnd = end;
            }
            // The same steps as the drag's Shift Right (ApplyShiftRight, 2026-10-20), which
            // the keypad's push had not been given (his 2026-10-30 report of blank places and
            // of several rests on one note line): a composition grows too, by bars in its
            // last meter — before, an event pushed past its last bar was not moved at all
            // and stayed under what was pushed up behind it; and each pushed event is cut
            // at the bar lines it now crosses — before, it was dropped whole into the bar it
            // starts in, running on over the next bar's own events.
            ulong oldEnd = MaterialEnd();
            EnsureMaterialLength(neededEnd);

            ulong opened = toShift[^1].AbsoluteStartTime;   // latest first: the earliest is last
            foreach (var evt in toShift)
                RelocateEventToChronon(evt, evt.AbsoluteStartTime + delta, markAlteredByUser: false);   // D141 sixth amendment: pushed aside, not moved by his hand

            foreach (var evt in toShift)
                CutAtBarLines(evt);
            // 2026-12-24 (the record under D439): the whole time opened becomes artifacts (D107).
            // The move above leaves one only where each moved note stood, so an opening longer
            // than the first event moved left blank time after it in the other voices.
            if (measures[0].GetChannelBar(channel) is ChannelBar_Voice)
                FillGapsInSpan(channel, opened, opened + delta);
            FillGrownMeasuresWithRests(oldEnd);
        }

        /// <summary>
        /// D440 (his order 2026-11-04): what fills the time a SHORTENED note or chord gives
        /// up. His words: "when the user shortens a note, if it's followed by a rest, the rest
        /// extended to fills the gap; If it's followed by an artifact, the gap is filled by
        /// extending that artifact. If it is followed by a note, the gap is filled with a rest."
        /// The neighbor is the event on the channel that starts where the gap ends — or, for a
        /// note shortened from its START (<paramref name="gapAfterNote"/> false), the event that
        /// ends where the gap begins, the same rule mirrored. A rest extends over the gap, an
        /// artifact likewise; a note or chord gets a rest in the gap; with nothing there (the
        /// end of the material) the gap becomes an artifact (D107). The neighbor is extended
        /// within its own bar; the part of the gap across a bar line takes events of the same
        /// kind, one per bar, as every rest is written. An a-metric channel takes one event.
        /// </summary>
        private void FillShortenedGap(int channel, ulong gapStart, ulong gapEnd, bool gapAfterNote)
        {
            if (gapEnd <= gapStart) return;
            var measures = GetMeasuresList();
            if (measures == null) return;

            ChannelEvent? neighbor = null;
            Measure? neighborMeasure = null;
            foreach (var m in measures)
            {
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var evt in bar.Events)
                {
                    ulong len = evt.MetricChronons ?? 0UL;
                    if (len == 0) continue;
                    ulong s = evt.AbsoluteStartTime;
                    if (gapAfterNote ? s == gapEnd : s + len == gapStart)
                    {
                        neighbor = evt;
                        neighborMeasure = m;
                        break;
                    }
                }
                if (neighbor != null) break;
            }

            bool artifact = neighbor is null or ZyArtifact or ZyAMArtifact;
            var gapMeasure = measures.FirstOrDefault(m => gapStart >= m.StartTime && gapStart < m.StartTime + m.Duration);
            bool aMetric = gapMeasure?.GetChannelBar(channel) is ChannelBar_AMetricVoice;
            if (aMetric)
            {
                AddSpanningFill(channel, gapStart, gapEnd - gapStart, restFill: !artifact);
                return;
            }

            ulong fillStart = gapStart, fillEnd = gapEnd;
            if (neighbor is ZyRest or ZyArtifact && neighborMeasure != null
                && FindChannelBarForEvent(neighbor) is { } neighborBar)
            {
                ulong mStart = neighborMeasure.StartTime;
                ulong mEnd = mStart + neighborMeasure.Duration;
                if (gapAfterNote)
                {
                    // The rest after the gap reaches back over it, as far as its bar allows.
                    ulong from = Math.Max(gapStart, mStart);
                    if (from < gapEnd)
                    {
                        neighborBar.RemoveEvent(neighbor);
                        neighbor.MetricChronons = (neighbor.MetricChronons ?? 0UL) + (gapEnd - from);
                        neighbor.StartTime = from - mStart;
                        neighbor.AbsoluteStartTime = from;
                        neighborBar.AddEvent(neighbor);
                        fillEnd = from;
                    }
                }
                else
                {
                    // The rest before the gap reaches on over it, as far as its bar allows.
                    ulong to = Math.Min(gapEnd, mEnd);
                    if (to > gapStart)
                    {
                        neighborBar.RemoveEvent(neighbor);
                        neighbor.MetricChronons = (neighbor.MetricChronons ?? 0UL) + (to - gapStart);
                        neighborBar.AddEvent(neighbor);
                        fillStart = to;
                    }
                }
            }

            if (fillEnd > fillStart)
                WriteRestSpan(channel, fillStart, fillEnd - fillStart, null, artifact, measures,
                    aMetric: false, markAltered: false);
        }

        /// <summary>
        /// D439: the channels a keypad key's move takes in — the selected event's own under
        /// Insert and Resize, every channel (the Close the Gap scope, D259) under Insert all
        /// and Resize all.
        /// </summary>
        private HashSet<int> StreamScopeChannels(int ownChannel)
            => CurrentLengthenMode() == Services.Settings.LengthenMode.PushAll
                ? GetCloseGapScopeChannels(new[] { ownChannel })
                : new HashSet<int> { ownChannel };

        /// <summary>
        /// Starts the undo step of an edit applied by the stream entry in force (the keypad's
        /// list, D439): it records every channel the entry can move — all of them under Insert
        /// all and Resize all. Until 2026-11-24 these steps recorded the edited channel alone,
        /// so an undo put that channel back and left every other channel moved (his report: a
        /// Ctrl+Z after a length change under Resize all).
        /// </summary>
        private UndoableEdit? BeginStreamEdit(string description, int ownChannel)
            => BeginEdit(description, StreamScopeChannels(ownChannel));

        /// <summary>
        /// D439 (the row pad's Resize, D388 first amendment): takes the time
        /// [<paramref name="a"/>, <paramref name="b"/>) out of each channel of
        /// <paramref name="scope"/>, so everything starting at or after <paramref name="b"/>
        /// moves EARLIER by b − a, re-cut at the bar lines it now crosses. A rest or artifact
        /// in the span is cut away by it (<see cref="ClearChannelSpan"/>); the time freed at
        /// each channel's end becomes artifacts (D107), the bars staying as they are. The
        /// caller has emptied the span on <paramref name="ownChannel"/> (the event that shrank
        /// ends at a). D439 fourth amendment (his choice 2026-11-24, "let Resize all go
        /// ahead"): a note or chord of another channel sounding in the span is no longer a
        /// reason to refuse — it loses the part inside the span (one inside it whole goes; one
        /// sounding across the whole span keeps its head and tail, shortened by the span).
        /// </summary>
        private void PullChannelEventsEarlier(ICollection<int> scope, int ownChannel, ulong a, ulong b)
        {
            if (b <= a) return;
            var measures = GetMeasuresList();
            if (measures == null) return;
            ulong delta = b - a;

            // Where each channel ends before anything moves; the own channel at least
            // reaches b, the end of what shrank.
            var oldEnd = new Dictionary<int, ulong> { [ownChannel] = b };
            foreach (var m in measures)
            {
                foreach (int ch in scope)
                {
                    var bar = m.GetChannelBar(ch);
                    if (bar == null) continue;
                    foreach (var evt in bar.Events)
                    {
                        ulong e = evt.AbsoluteStartTime + (evt.MetricChronons ?? 0UL);
                        if (!oldEnd.TryGetValue(ch, out var cur) || e > cur) oldEnd[ch] = e;
                    }
                }
            }

            // 2026-12-24 (the record under D439): a tied note that loses part of its time is
            // still one note where its parts meet again, so its ties are put back below.
            var tiedNotes = new List<List<ChannelEvent>>();
            foreach (int ch in scope)
            {
                List<ZyNote>? ordered = null;
                var counted = new HashSet<ChannelEvent>(ReferenceEqualityComparer.Instance);
                foreach (var evt in EventsOnChannel(ch, measures).Where(e => e is ZyNote or ZyChord
                             && e.AbsoluteStartTime < b && e.AbsoluteStartTime + (e.MetricChronons ?? 0UL) > a).ToList())
                {
                    if (!counted.Add(evt)) continue;
                    var parts = TiedPartsOf(evt, ref ordered);
                    foreach (var part in parts) counted.Add(part);
                    if (parts.Count > 1) tiedNotes.Add(parts);
                }
            }

            foreach (int ch in scope)
            {
                // 2026-11-24 (the record under D439): an annotation standing inside the time
                // given up is not deleted with it — it moves to where that time began, the
                // music it marked having closed up to there. Every other channel's span is
                // cleared as before.
                if (IsAnnotationChannel(ch, measures)) MoveMarkersInsideSpanTo(ch, a, b, measures);
                else ClearChannelSpan(ch, a, b, takeTimeOut: true);
            }

            // Leftmost first, so no move lands on an event that has not moved yet.
            var toShift = new List<ChannelEvent>();
            foreach (var m in GetMeasuresList()!)
            {
                foreach (int ch in scope)
                {
                    var bar = m.GetChannelBar(ch);
                    if (bar == null) continue;
                    foreach (var evt in bar.Events)
                        if (evt.AbsoluteStartTime >= b) toShift.Add(evt);
                }
            }
            toShift.Sort((x, y) => x.AbsoluteStartTime.CompareTo(y.AbsoluteStartTime));
            foreach (var evt in toShift)
                RelocateEventToChronon(evt, evt.AbsoluteStartTime - delta, backfillOrigin: false, markAlteredByUser: false);
            foreach (var parts in tiedNotes)
            {
                var left = parts.Where(p => p.OwningBar != null).ToList();
                for (int i = 1; i < left.Count; i++)
                    if (left[i - 1].AbsoluteStartTime + (left[i - 1].MetricChronons ?? 0UL) == left[i].AbsoluteStartTime)
                        TieTogether(left[i - 1], left[i]);
            }
            foreach (var evt in toShift)
                CutAtBarLines(evt);

            bool ametric = GetPianoRollViewModel()?.IsActiveAssetAmetric == true;
            foreach (int ch in scope)
            {
                if (!oldEnd.TryGetValue(ch, out var chEnd) || chEnd <= a) continue;
                if (IsAnnotationChannel(ch, measures)) continue;   // markers only, never filler
                foreach (var (hs, he) in ComputeHolesInSpan(ch, a, chEnd))
                {
                    if (ametric) AddSpanningFill(ch, hs, he - hs, restFill: false);
                    else FillSpanWithArtifacts(ch, hs, he);
                }
            }
        }

        /// <summary>Whether <paramref name="channel"/> is the annotation channel: its bars hold
        /// markers (<see cref="ChronLine"/>s) only, never notes, rests or artifacts.</summary>
        private static bool IsAnnotationChannel(int channel, IEnumerable<Measure> measures)
            => measures.FirstOrDefault()?.GetChannelBar(channel) is ChannelBar_Annotation;

        /// <summary>
        /// The annotation channel's part in a Resize all (2026-11-24): each marker standing
        /// after <paramref name="a"/> and before <paramref name="b"/> — inside the time given
        /// up — moves to <paramref name="a"/>, so none is lost; markers at or after b move
        /// earlier with everything else.
        /// </summary>
        private void MoveMarkersInsideSpanTo(int channel, ulong a, ulong b, IEnumerable<Measure> measures)
        {
            var inside = new List<ChannelEvent>();
            foreach (var m in measures)
            {
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var evt in bar.Events)
                    if (evt.AbsoluteStartTime > a && evt.AbsoluteStartTime < b) inside.Add(evt);
            }
            foreach (var evt in inside)
                RelocateEventToChronon(evt, a, backfillOrigin: false, markAlteredByUser: false);
        }

        /// <summary>
        /// The mirror of <see cref="PushChannelEventsLater"/> for a note growing from
        /// its START (D106 fourth amendment, item 15 as he reversed it): every event
        /// that ends at or before <paramref name="beforeAbs"/> — on the note's own
        /// channel, or under Push All on every channel in the Close the Gap scope
        /// (D259) — moves EARLIER by <paramref name="delta"/>, earliest first so the
        /// moves never collide. Nothing can move before the start of the piece, so
        /// the push is limited to the room the earliest such event has before it;
        /// the amount actually pushed is returned and the caller grows the note by
        /// that much. His ruling 2026-10-08: when that room runs out THE GROWTH IS
        /// LIMITED TO IT (chosen over cutting off what is pushed past the start, and
        /// over letting the channel's opening rest absorb the push), so a push
        /// against a channel whose material begins at the start of the piece moves
        /// nothing and the note does not grow.
        /// </summary>
        private ulong PushEventsEarlier(int channel, ulong beforeAbs, ulong delta, bool allChannels)
        {
            if (delta == 0) return 0;
            var measures = GetMeasuresList();
            if (measures == null) return 0;

            IEnumerable<int> channels = allChannels
                ? GetCloseGapScopeChannels(new[] { channel })
                : new[] { channel };
            // The selection, its order and the room before it are the stream service's
            // (lifted out of here 2026-10-21, as in PushChannelEventsLater).
            var toShift = StreamPush.EventsEndingAtOrBefore(measures, channels, beforeAbs);
            if (toShift.Count == 0) return delta;

            ulong allowed = StreamPush.RoomBefore(toShift, delta);
            if (allowed == 0) return 0;

            foreach (var evt in toShift)
            {
                // Knock-on shifts of neighbours: no artifact left at the origin (the
                // note, or the next pushed event, takes it) and no D141 mark.
                RelocateEventToChronon(evt, evt.AbsoluteStartTime - allowed,
                    backfillOrigin: false, markAlteredByUser: false);
            }
            return allowed;
        }

        /// <summary>
        /// Rounds an absolute chronon position to the toolbar's snap-to grid — the same
        /// grid measured from the start of the piece that a Ctrl+Click note lands on.
        /// Never returns a position at or before <paramref name="floorAbs"/>: a note
        /// snapped that far back would have no length, so it takes the next grid line.
        /// </summary>
        private static ulong SnapChrononToGrid(ulong absolute, int division, ulong floorAbs)
        {
            if (division <= 0) return absolute;
            ulong unit = Math.Max(1UL, ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)division);
            ulong snapped = (absolute + unit / 2) / unit * unit; // whole numbers (D391): a double is exact only to 73 whole notes
            while (snapped <= floorAbs) snapped += unit;
            return snapped;
        }

        /// <summary>
        /// The mirror of <see cref="SnapChrononToGrid"/> for a note's START: rounds to
        /// the nearest grid line, and never returns a position at or past
        /// <paramref name="ceilingAbs"/> — a start snapped that far forward would
        /// leave no length, so it takes the previous grid line.
        /// </summary>
        private static ulong SnapChrononToGridBelow(ulong absolute, int division, ulong ceilingAbs)
        {
            if (division <= 0) return absolute;
            ulong unit = Math.Max(1UL, ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)division);
            ulong snapped = (absolute + unit / 2) / unit * unit; // whole numbers (D391): a double is exact only to 73 whole notes
            while (snapped >= ceilingAbs && snapped >= unit) snapped -= unit;
            return snapped;
        }

        /// <summary>
        /// Gives the logical note — a single note, or a tied chain of per-bar segments —
        /// the length <paramref name="newTotal"/>. Every continuation segment is removed
        /// and the head re-split from scratch, so growing across a new bar line and
        /// shrinking back out of one both run through the one path that already builds
        /// tied segments (<see cref="SplitNoteAtBarLinesIfMetric"/>, a no-op on a-metric
        /// bars, where a note floats uncut across the guides).
        /// </summary>
        private void ApplyLogicalNoteLength(ZyNote head, List<ZyNote> chain, ulong newTotal)
        {
            ulong oldTotal = 0;
            foreach (var seg in chain) oldTotal += seg.MetricChronons ?? 0UL;

            foreach (var seg in chain)
            {
                if (ReferenceEquals(seg, head)) continue;
                _selectedEvents.Remove(seg);
                FindChannelBarForEvent(seg)?.RemoveEvent(seg);
            }
            ClearTieFlag(head, TieFlags.Right);
            head.MetricChronons = newTotal;
            // D141 fourth amendment: the stretch marks the note only when the
            // length actually changed — a drag released at the original edge
            // doesn't count. Re-split segments clone the head, so the mark
            // travels with them.
            if (newTotal != oldTotal)
                head.AlteredByUser = true;
            try { SplitNoteAtBarLinesIfMetric(head); } catch { }
        }

        /// <summary>
        /// Sets a note's length to a written note value, doing everything a drag-resize
        /// does and nothing else: it clears room for a lengthening note by writing over
        /// what follows, applies the length across the whole tied chain, hands a
        /// shortening note's vacated span to artifacts (D107), re-splits at bar lines,
        /// redraws and writes one Inspector line. The undo scope is opened and committed
        /// here, so one call is one undoable edit.
        ///
        /// This is what the keypad calls when a note is selected, so a length set from
        /// the keypad and a length set by dragging the note's edge cannot behave
        /// differently — they run the same code from here down.
        ///
        /// Returns false when this lane does not hold the note, which is how the caller
        /// finds the lane that does: it offers the note to each in turn.
        /// </summary>
        public bool TrySetLogicalNoteLength(ZyNote note, MetricLength length)
        {
            if (note == null || length == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(note.Channel)) return false;

            var ordered = OrderedNotesOnChannel(note.Channel);
            if (!ordered.Any(n => ReferenceEquals(n, note))) return false;

            ulong newTotal = Math.Max(MinStretchChronons, length.GetDurationInChronons());

            var chain = CollectTiedChain(note, ordered);
            var head = chain.Count > 0 ? chain[0] : note;

            ulong oldTotal = 0;
            foreach (var seg in chain) oldTotal += seg.MetricChronons ?? 0UL;

            // The note is ours either way — say so — but do not open an undo scope for a
            // length that is already what was asked for.
            if (newTotal == oldTotal) return true;

            // D439: under Insert and Resize (and their "all"), a shorter note closes up what
            // follows, as on the row pad — refused, nothing changed, when another channel's
            // notes sound in the time given up.
            ulong startAbs = head.AbsoluteStartTime;
            bool closeUp = newTotal < oldTotal && ShorteningClosesUp();
            HashSet<int>? pullScope = null;
            if (closeUp)
            {
                // D439 fourth amendment: no refusal; other voices sounding in the time
                // given up lose that part (ClearChannelSpan with takeTimeOut).
                pullScope = StreamScopeChannels(head.Channel);
            }

            _activeEdit = BeginStreamEdit("Change note length", head.Channel);

            // Which of the three happens is the keypad lane's buttons (D269). The keypad
            // has no modifier key, so unlike a drag there is nothing to invert it here —
            // the lit button is the whole answer.
            if (newTotal > oldTotal)
                MakeRoomForLengthenedNote(chain, newTotal - oldTotal, CurrentLengthenMode());

            ApplyLogicalNoteLength(head, chain, newTotal);

            if (closeUp)
            {
                PullChannelEventsEarlier(pullScope!, head.Channel, startAbs + newTotal, startAbs + oldTotal);
            }
            else if (newTotal < oldTotal)
            {
                // D440: the time given up goes to what follows — a rest or an artifact
                // extended over it, a rest before a note.
                FillShortenedGap(head.Channel, startAbs + newTotal, startAbs + oldTotal, gapAfterNote: true);
            }

            RenderContent();

            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"Note length set from keypad: {head.GetNoteName()} ch{head.Channel} " +
                    $"{DescribeLength(oldTotal)} → {DescribeLength(newTotal)} ({length.GetDescription()}).");
            }
            catch { }

            CommitActiveEdit();
            return true;
        }

        /// <summary>
        /// A tie key pressed with a note selected (D431 second amendment, 2026-11-03):
        /// TieLeft (<paramref name="side"/> Left) ties it to the same-pitch note just
        /// before it, TieRight to the one just after it, and either unties the note where
        /// it is already tied on that side — <see cref="Zylafaun.Services.Editing.NoteTies.Toggle"/>.
        /// One undo step. False from every lane but the one holding the note, as for a length.
        /// </summary>
        public bool TryTieNote(ZyNote note, TieFlags side)
        {
            if (note == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(note.Channel)) return false;

            var ordered = OrderedNotesOnChannel(note.Channel);
            if (!ordered.Any(n => ReferenceEquals(n, note))) return false;
            // D445 first amendment: the touching note may be one note of a chord.
            var chords = ChordsOnChannel(note.Channel).OrderBy(c => c.AbsoluteStartTime).ToList();
            if (!Zylafaun.Services.Editing.NoteTies.CanToggle(note, ordered, side, chords)) return true;

            _activeEdit = BeginEdit("Tie notes", note.Channel);
            var change = Zylafaun.Services.Editing.NoteTies.Toggle(note, ordered, side, chords);
            RenderContent();

            Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "PianoRoll",
                $"Tie from keypad: {note.GetNoteName()} ch{note.Channel} {(change == Zylafaun.Services.Editing.NoteTies.TieChange.Untied ? "untied from" : "tied to")} " +
                $"the note {(side == TieFlags.Left ? "before" : "after")} it.");

            CommitActiveEdit();
            return true;
        }

        /// <summary>
        /// D547 (his order 2026-11-25): "Convert to rest", the one entry of the menu the lit
        /// length key opens. The selected note alone — not the notes tied to it — becomes a
        /// rest of its own length in its own place, its written value kept (a tuplet member's
        /// rest stays in the group); nothing moves. The notes tied to it lose their tie to it,
        /// their partner gone. One undo step; the rest is selected in the note's stead.
        /// Returns false when this lane does not hold the note.
        /// </summary>
        public bool TryConvertNoteToRest(ZyNote note)
        {
            if (note == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(note.Channel)) return false;
            if (!OrderedNotesOnChannel(note.Channel).Any(n => ReferenceEquals(n, note))) return false;
            var bar = FindChannelBarForEvent(note);
            var measures = GetMeasuresList();
            if (bar == null || measures == null) return false;

            int channel = note.Channel;
            ulong start = note.AbsoluteStartTime;
            ulong total = note.MetricChronons ?? 0UL;
            if (total == 0) return true;   // ours, nothing to convert
            MetricLength? written = note.WrittenValue;
            bool aMetric = bar is ChannelBar_AMetricVoice;
            bool inTuplet = TupletEndOf(note) != null;
            string pitch = note.GetNoteName();

            _activeEdit = BeginEdit("Convert note to rest", channel);

            ClearSelection();
            // Removes the note and breaks its ties to the notes either side (BreakTiesToNeighbors).
            ClearChannelSpan(channel, start, start + total);
            ChannelEvent? rest = WriteRestSpan(channel, start, total, written, artifact: false, measures, aMetric);
            if (inTuplet) NotateTupletMembers(rest?.OwningBar);   // D542

            RenderContent();

            string said = $"{pitch} converted to a rest of {DescribeLength(total)}.";
            try { Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("PianoRoll", $"Convert to rest from keypad: {pitch} ch{channel}, {DescribeLength(total)}."); } catch { }
            var vm = GetPianoRollViewModel();
            if (vm != null) vm.StatusText = said;

            CommitActiveEdit();
            // The bar's tidying at the commit (D497) may have joined the rest to a rest beside
            // it: then that joined rest is the one selected.
            var standing = rest != null && rest.OwningBar != null ? rest : RestCovering(channel, start);
            if (standing != null) SetSelectionAndRender(standing);
            return true;
        }

        /// <summary>
        /// D548 (his order 2026-11-25): "within a channel, when a rest and a note that follows
        /// it immediately are selected together and the note of that pair is clicked, the rest
        /// becomes a note of that same pitch and those two notes are fused together as one. Not
        /// tied one note of the combined length, unless, of course, it crosses a barline." With
        /// exactly two events selected — a rest and the note beginning where it ends, on one
        /// channel — the note takes the rest's start and the two lengths together; its pitch,
        /// spelling, velocity and a tie on to the note after it stand. Across a bar line it is
        /// written as tied notes, one per bar, as any note is. Both outside every tuplet, or both
        /// in the same one. One undo step; the fused note is selected alone. False — the click
        /// selects as before — when the selection is not such a pair with <paramref name="note"/>
        /// its note.
        /// </summary>
        public bool TryFuseRestIntoNote(ZyNote note)
        {
            if (note == null || _selectedEvents.Count != 2) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(note.Channel)) return false;
            if (!_selectedEvents.Any(e => ReferenceEquals(e, note))) return false;
            var rest = _selectedEvents.FirstOrDefault(e => !ReferenceEquals(e, note));
            if (rest is not (ZyRest or ZyAMRest) || rest.Channel != note.Channel) return false;
            ulong restLength = rest.MetricChronons ?? 0UL;
            ulong noteLength = note.MetricChronons ?? 0UL;
            if (restLength == 0 || noteLength == 0) return false;
            if (rest.AbsoluteStartTime + restLength != note.AbsoluteStartTime) return false;
            var restGroup = Services.Editing.TupletGroups.GroupOf(rest);
            var noteGroup = Services.Editing.TupletGroups.GroupOf(note);
            if (!ReferenceEquals(restGroup?.Open, noteGroup?.Open)) return false;
            var restBar = FindChannelBarForEvent(rest);
            var noteBar = FindChannelBarForEvent(note);
            if (restBar == null || noteBar == null) return false;

            int channel = note.Channel;
            ulong start = rest.AbsoluteStartTime;
            ulong total = restLength + noteLength;
            bool tiedOn = note.TiedRight;
            string pitch = note.GetNoteName();

            _activeEdit = BeginEdit("Fuse rest into note", channel);

            ClearSelection();
            restBar.RemoveEvent(rest);
            noteBar.RemoveEvent(note);
            ClearTieFlag(note, TieFlags.Left);   // a rest stood before it: nothing was tied in
            note.MetricChronons = total;
            if (!PlaceEventAtChronon(note, start))
            {
                // Cannot happen with the rest's own start; put things back rather than lose them.
                noteBar.AddEvent(note);
                restBar.AddEvent(rest);
                CommitActiveEdit();
                return true;
            }
            // Across a bar line: tied notes, one per bar (the original keeps the first bar).
            try
            {
                if (SplitNoteAtBarLinesIfMetric(note) && tiedOn
                    && OrderedNotesOnChannel(channel).LastOrDefault(n => n.MidiNoteNum == note.MidiNoteNum
                           && n.AbsoluteStartTime + (n.MetricChronons ?? 0UL) == start + total) is { } last)
                    last.TiedRight = true;   // the split's last part carries the tie on, as the note did
            }
            catch { }
            if (noteGroup != null) NotateTupletMembers(note.OwningBar);   // D542

            RenderContent();

            string said = $"Rest and {pitch} fused into one note of {DescribeLength(total)}.";
            try { Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("PianoRoll", said + $" ch{channel}"); } catch { }
            var vm = GetPianoRollViewModel();
            if (vm != null) vm.StatusText = said;

            CommitActiveEdit();
            if (note.OwningBar != null) SetSelectionAndRender(note);
            return true;
        }

        /// <summary>D547: the rest on <paramref name="channel"/> sounding at <paramref name="at"/>, or null.</summary>
        private ChannelEvent? RestCovering(int channel, ulong at)
        {
            var measures = GetMeasuresList();
            if (measures == null) return null;
            foreach (var m in measures)
            {
                if (m.StartTime > at) break;
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var e in bar.Events)
                {
                    if (e is not ZyRest) continue;   // an artifact is not a ZyRest
                    ulong s = e.AbsoluteStartTime, end = s + (e.MetricChronons ?? 0UL);
                    if (s <= at && at < end) return e;
                }
            }
            return null;
        }

        /// <summary>
        /// A rest or artifact key pressed with a NOTE selected (his order 2026-10-13,
        /// closing D352 item 4): the FRONT of the note becomes a rest or artifact of the
        /// pressed length, and what is left of the note stands after it at the same
        /// pitch — a whole note given a quarter rest becomes a quarter rest and a dotted
        /// half note. The note is the logical one, a tied chain counted as a whole. A
        /// rest as long as the note or longer replaces it outright, the excess making
        /// room by the keypad lane's mode (Overwrite / Push / Push All, D269) as a
        /// chord's replacement does. The rest is written one event per bar on a metric
        /// channel. One undo scope; the rest is selected in the note's stead. Returns
        /// false when this lane does not hold the note.
        /// </summary>
        public bool TryReplaceNoteFrontWithRest(ZyNote note, MetricLength length, bool artifact)
        {
            if (note == null || length == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(note.Channel)) return false;

            var ordered = OrderedNotesOnChannel(note.Channel);
            if (!ordered.Any(n => ReferenceEquals(n, note))) return false;
            var measures = GetMeasuresList();
            if (measures == null) return false;

            var chain = CollectTiedChain(note, ordered);
            var head = chain.Count > 0 ? chain[0] : note;

            ulong oldTotal = 0;
            foreach (var seg in chain) oldTotal += seg.MetricChronons ?? 0UL;
            if (oldTotal == 0) oldTotal = note.MetricChronons ?? 0UL;

            // D542: in a tuplet the key names the members' written value, and the rest stays
            // inside the group: nothing is pushed, and a rest that would run past its end is refused.
            string kind = artifact ? "artifact" : "rest";
            ulong? tupletEnd = TupletEndOf(head);
            var keyLength = length;
            length = InTupletOf(head, length);

            ulong restTotal = Math.Max(MinStretchChronons, length.GetDurationInChronons());
            ulong startAbs = head.AbsoluteStartTime;
            int channel = head.Channel;
            string pitch = head.GetNoteName();
            bool aMetric = FindChannelBarForEvent(head) is ChannelBar_AMetricVoice;
            if (tupletEnd is ulong groupEnd && startAbs + restTotal > groupEnd)
            {
                RefuseTupletOverrun(kind, keyLength);
                return true;
            }

            _activeEdit = BeginStreamEdit($"Replace note's front with {kind}", channel);

            if (restTotal > oldTotal && tupletEnd == null)
            {
                ulong delta = restTotal - oldTotal;
                ulong fromAbs = startAbs + oldTotal;
                switch (CurrentLengthenMode())
                {
                    case Services.Settings.LengthenMode.Push:
                        PushChannelEventsLater(channel, fromAbs, delta, measures);
                        break;
                    case Services.Settings.LengthenMode.PushAll:
                        foreach (int ch in GetCloseGapScopeChannels(new[] { channel }))
                            PushChannelEventsLater(ch, fromAbs, delta, measures);
                        break;
                }
                // The piece grows to hold the rest — a composition as well as an asset — and
                // the rest is written into the bars as they now stand (found 2026-11-04 by the
                // random tiling test: a rest pushed past the last bar left the new bar empty).
                EnsureMaterialLength(startAbs + restTotal);
                measures = GetMeasuresList()!;
            }

            // D141: the segment the rest ends inside is the one cut short; it carries
            // the mark. Segments after it stand as they were, still tied to it.
            foreach (var seg in chain)
            {
                ulong segStartAbs = seg.AbsoluteStartTime;
                ulong segEndAbs = segStartAbs + (seg.MetricChronons ?? 0UL);
                if (segStartAbs < startAbs + restTotal && segEndAbs > startAbs + restTotal)
                    seg.AlteredByUser = true;
            }

            // Takes the note's front (and, in Overwrite, whatever a longer rest covers):
            // a segment covered whole is removed, the one the span ends inside keeps its
            // tail, moved to the span's end.
            ClearChannelSpan(channel, startAbs, startAbs + restTotal);

            ChannelEvent? first = WriteRestSpan(channel, startAbs, restTotal, length, artifact, measures, aMetric);
            if (tupletEnd != null) NotateTupletMembers(first?.OwningBar);   // D542

            RenderContent();

            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"Note's front replaced by {kind} from keypad: {pitch} ch{channel} " +
                    $"{DescribeLength(oldTotal)} → {kind} {DescribeLength(restTotal)} ({length.GetDescription()})" +
                    (restTotal < oldTotal
                        ? $" + {pitch} {DescribeLength(oldTotal - restTotal)}."
                        : ", the whole note replaced."));
            }
            catch { }

            CommitActiveEdit();
            if (first != null) SetSelectionAndRender(first);
            return true;
        }

        /// <summary>
        /// Gives a committed chord, selected whole, the length a keypad duration or dot
        /// key named (D352, his order 2026-10-10: "the entire chord should be changed to
        /// that value"). The whole chord takes it, every tone with it, doing what a
        /// note's length change does: room is made for a longer chord by the keypad
        /// lane's mode (Overwrite / Push / Push All, D269), a shorter chord's vacated
        /// span goes to artifacts (D107), one undo scope. A chord is one event with no
        /// tied segments, so it cannot cross a bar line: a length that would is capped
        /// at the bar's end, and the Inspector line says so. Returns false when this
        /// lane does not hold the chord's channel, which is how the caller finds the
        /// lane that does.
        /// </summary>
        public bool TrySetChordLength(ZyChord chord, MetricLength length)
        {
            if (chord == null || length == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(chord.Channel)) return false;
            var bar = FindChannelBarForEvent(chord);
            if (bar == null) return false;
            var measures = GetMeasuresList();
            if (measures == null) return false;

            // D386: the chord is the logical one, a tied chain counted as a whole, and a
            // length running past the bar's end is no longer capped: the chord is cut at
            // the bar lines it crosses and its parts tied, as a note's are.
            var chain = CollectTiedChordChain(chord);
            ulong oldTotal = ChainLength(chain);
            ulong newTotal = Math.Max(MinStretchChronons, length.GetDurationInChronons());
            bool capped = false;
            if (newTotal == 0 || newTotal == oldTotal) return true;

            // D439: a shorter chord closes up what follows under Insert and Resize, as a note does.
            bool closeUp = newTotal < oldTotal && ShorteningClosesUp();
            HashSet<int>? pullScope = null;
            if (closeUp)
            {
                pullScope = StreamScopeChannels(chord.Channel);   // D439 fourth amendment: no refusal
            }

            _activeEdit = BeginStreamEdit("Change chord length", chord.Channel);
            chord = CollapseTiedChordChain(chord);
            ulong startAbs = chord.AbsoluteStartTime;
            EnsureMaterialLength(startAbs + newTotal);
            measures = GetMeasuresList()!;

            if (newTotal > oldTotal)
            {
                ulong delta = newTotal - oldTotal;
                ulong fromAbs = startAbs + oldTotal;
                switch (CurrentLengthenMode())
                {
                    case Services.Settings.LengthenMode.Push:
                        PushChannelEventsLater(chord.Channel, fromAbs, delta, measures);
                        break;
                    case Services.Settings.LengthenMode.PushAll:
                        foreach (int channel in GetCloseGapScopeChannels(new[] { chord.Channel }))
                            PushChannelEventsLater(channel, fromAbs, delta, measures);
                        break;
                }
                // Overwrite clears the span the chord grows into; a push leaves an artifact
                // where each moved event stood, which the chord, lengthened in place, would
                // lie over — emptied here as well (see MakeRoomForLengthenedNote).
                ClearChannelSpan(chord.Channel, fromAbs, fromAbs + delta);
            }

            chord.MetricChronons = newTotal;
            chord.MetricLength = (capped ? chord.GetMetricLengthSynced() : null) ?? length;
            foreach (var tone in chord.Notes) tone.MetricChronons = newTotal;
            chord.AlteredByUser = true;

            if (closeUp)
                PullChannelEventsEarlier(pullScope!, chord.Channel, startAbs + newTotal, startAbs + oldTotal);
            else if (newTotal < oldTotal)
                FillShortenedGap(chord.Channel, startAbs + newTotal, startAbs + oldTotal, gapAfterNote: true);   // D440

            SplitChordAtBarLines(chord);   // D386
            RenderContent();

            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"Chord length set from keypad: ch{chord.Channel}, {chord.Notes.Count} notes, " +
                    $"{DescribeLength(oldTotal)} → {DescribeLength(newTotal)} ({length.GetDescription()})" +
                    $"{(capped ? ", capped at the bar's end" : "")}.");
            }
            catch { }

            CommitActiveEdit();
            return true;
        }

        /// <summary>
        /// D352, second sentence, as he read it for me the same day ("two, definitely"):
        /// a rest or artifact key pressed with a chord selected whole REPLACES the chord
        /// with a single rest or artifact of that length, in the chord's place on its
        /// channel. The length follows the rules a chord's own length change follows:
        /// longer than the chord, room is made by the keypad lane's mode (Overwrite /
        /// Push / Push All, D269); shorter, the span given up goes to artifacts (D107);
        /// capped at the bar's end, the replacement being one event in one bar; one undo
        /// scope. The new event is selected in the chord's stead, so the Event Data
        /// dialog follows it and the chord session ends with the chord. Returns false
        /// when this lane does not hold the chord's channel.
        /// </summary>
        public bool TryReplaceChordWithRest(ZyChord chord, MetricLength length, bool artifact)
        {
            if (chord == null || length == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(chord.Channel)) return false;
            var bar = FindChannelBarForEvent(chord);
            if (bar == null || bar is ChannelBar_AMetricVoice) return false;
            var measures = GetMeasuresList();
            if (measures == null) return false;

            // D386: a tied chord is replaced whole; the replacement may run past the bar's
            // end, and is then cut at the bar lines it crosses.
            var chordChain = CollectTiedChordChain(chord);
            ulong oldTotal = ChainLength(chordChain);
            ulong newTotal = Math.Max(MinStretchChronons, length.GetDurationInChronons());
            bool capped = false;
            if (newTotal == 0) return true;

            // D439: a shorter replacement closes up what follows under Insert and Resize.
            bool closeUp = newTotal < oldTotal && ShorteningClosesUp();
            HashSet<int>? pullScope = null;
            if (closeUp)
            {
                pullScope = StreamScopeChannels(chord.Channel);   // D439 fourth amendment: no refusal
            }

            string kind = artifact ? "artifact" : "rest";
            _activeEdit = BeginStreamEdit($"Replace chord with {kind}", chord.Channel);
            chord = CollapseTiedChordChain(chord);
            bar = FindChannelBarForEvent(chord)!;
            ulong startAbs = chord.AbsoluteStartTime;
            EnsureMaterialLength(startAbs + newTotal);
            measures = GetMeasuresList()!;
            var measure = measures.First(m => startAbs >= m.StartTime && startAbs < m.StartTime + m.Duration);

            if (newTotal > oldTotal)
            {
                ulong delta = newTotal - oldTotal;
                ulong fromAbs = startAbs + oldTotal;
                switch (CurrentLengthenMode())
                {
                    case Services.Settings.LengthenMode.Push:
                        PushChannelEventsLater(chord.Channel, fromAbs, delta, measures);
                        break;
                    case Services.Settings.LengthenMode.PushAll:
                        foreach (int channel in GetCloseGapScopeChannels(new[] { chord.Channel }))
                            PushChannelEventsLater(channel, fromAbs, delta, measures);
                        break;
                }
                // Overwrite clears the span the chord grows into; a push leaves an artifact
                // where each moved event stood, which the chord, lengthened in place, would
                // lie over — emptied here as well (see MakeRoomForLengthenedNote).
                ClearChannelSpan(chord.Channel, fromAbs, fromAbs + delta);
            }

            _selectedEvents.Remove(chord);
            bar.RemoveEvent(chord);

            ulong barLocalStart = startAbs - measure.StartTime;
            ChannelEvent replacement = artifact
                ? new ZyArtifact(barLocalStart, newTotal, chord.Channel)
                : new ZyRest(barLocalStart, newTotal, chord.Channel);
            replacement.AbsoluteStartTime = startAbs;
            replacement.MeasureNumber = measure.MeasureNumber;
            replacement.Composition = Composition;
            replacement.MetricLength = (capped ? replacement.GetMetricLengthSynced() : null) ?? length;
            replacement.AlteredByUser = true;
            // Written WITHOUT the composition: given it, the bar cuts the event off at its own
            // end, and the part past the bar line — the next line's to carry over — was lost,
            // leaving a hole at the next bar's start (found 2026-10-30 after his report of
            // blank places).
            bar.AddEvent(replacement);
            CutAtBarLines(replacement);   // D386: no longer capped at the bar's end

            if (closeUp)
                PullChannelEventsEarlier(pullScope!, chord.Channel, startAbs + newTotal, startAbs + oldTotal);
            else if (newTotal < oldTotal)
                FillSpanWithArtifacts(chord.Channel, startAbs + newTotal, startAbs + oldTotal);

            RenderContent();

            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"Chord replaced by {kind} from keypad: ch{chord.Channel}, {chord.Notes.Count} notes, " +
                    $"{DescribeLength(oldTotal)} → {kind} {DescribeLength(newTotal)} ({length.GetDescription()})" +
                    $"{(capped ? ", capped at the bar's end" : "")}.");
            }
            catch { }

            CommitActiveEdit();
            SetSelectionAndRender(replacement);
            return true;
        }

        /// <summary>
        /// Writes a rest or an artifact over [<paramref name="startAbs"/>,
        /// <paramref name="startAbs"/> + <paramref name="total"/>) on one channel, into a
        /// span already emptied: one event per bar on a metric channel, one event on an
        /// a-metric one. The written value goes on an event only when that one event carries
        /// the whole length. Returns the first event written.
        /// </summary>
        private ChannelEvent? WriteRestSpan(int channel, ulong startAbs, ulong total, MetricLength? length,
            bool artifact, IReadOnlyList<Measure> measures, bool aMetric, bool markAltered = true)
        {
            ChannelEvent? first = null;
            ulong cursor = startAbs;
            ulong spanEnd = startAbs + total;
            foreach (var m in measures)
            {
                ulong measureStart = m.StartTime;
                ulong measureEnd = measureStart + m.Duration;
                if (measureEnd <= cursor) continue;
                if (measureStart >= spanEnd) break;
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;

                ulong segStart = Math.Max(cursor, measureStart);
                ulong segEnd = aMetric ? spanEnd : Math.Min(spanEnd, measureEnd);
                ChannelEvent piece = artifact
                    ? new ZyArtifact(segStart - measureStart, segEnd - segStart, channel)
                    : new ZyRest(segStart - measureStart, segEnd - segStart, channel,
                        markAltered ? EventSourceKind.User : EventSourceKind.Generated); // D141 seventh amendment: an unmarked fill is filler
                piece.AbsoluteStartTime = segStart;
                piece.MeasureNumber = m.MeasureNumber;
                piece.Composition = Composition;
                if (length != null && segEnd - segStart == total) piece.MetricLength = length;
                piece.AlteredByUser = markAltered;
                bar.AddEvent(piece, Composition);
                first ??= piece;

                cursor = segEnd;
                if (cursor >= spanEnd) break;
            }
            return first;
        }

        /// <summary>
        /// D433 (his report 2026-11-04: "I cannot change an artifact from the keypad. I
        /// can't convert it into a rest or a note"). A key pressed with a REST or an
        /// ARTIFACT selected alone turns it into what the key names — a duration key on the
        /// Notes page makes a note, a key on the Rests/Artifacts page a rest or an artifact
        /// — of the key's length, by the rules the keys already follow for a selected note:
        /// <list type="bullet">
        /// <item>Of another kind and SHORTER: its front becomes the new kind and what is left
        /// stays what it was, as a note's remainder stays a note when its front becomes a
        /// rest (his order 2026-10-13).</item>
        /// <item>Of the SAME kind the key is a length change: shorter, the span given up goes
        /// to artifacts (D107), as a note's does; the same length changes nothing.</item>
        /// <item>LONGER: the excess makes room by the keypad lane's mode (Overwrite / Push /
        /// Push All, D269), as for a note.</item>
        /// <item>A NOTE takes the pitch of the row the rest is drawn on — the last note before
        /// it on its channel, the first after it for a rest before the channel's first note,
        /// else the free row nearest middle C (<see cref="BuildRestArtifactLayers"/>) — so it
        /// appears where the rest stood. One crossing a bar line is split into tied parts.</item>
        /// </list>
        /// One undo scope; the new event is selected in the old one's stead, so a second key
        /// acts on it. Returns false when this lane does not hold the event.
        /// </summary>
        public bool TryRetypeRest(ChannelEvent rest, MetricLength length, PianoRollViewModel.RestKeyTarget target)
        {
            if (rest is not (ZyRest or ZyArtifact) || length == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(rest.Channel)) return false;
            var bar = FindChannelBarForEvent(rest);
            if (bar == null) return false;
            var measures = GetMeasuresList();
            if (measures == null) return false;

            bool wasArtifact = rest is ZyArtifact;
            bool sameKind = target switch
            {
                PianoRollViewModel.RestKeyTarget.Artifact => wasArtifact,
                PianoRollViewModel.RestKeyTarget.Rest => !wasArtifact,
                _ => false
            };
            // D542: in a tuplet the key names the members' written value, and the new event stays
            // inside the group: nothing moves, and one that would run past its end is refused.
            ulong? tupletEnd = TupletEndOf(rest);
            var keyLength = length;
            length = InTupletOf(rest, length);
            ulong oldTotal = rest.MetricChronons ?? 0UL;
            ulong newTotal = Math.Max(MinStretchChronons, length.GetDurationInChronons());
            if (oldTotal == 0 || (sameKind && newTotal == oldTotal)) return true;
            if (tupletEnd is ulong groupEnd && rest.AbsoluteStartTime + newTotal > groupEnd)
            {
                RefuseTupletOverrun(target switch
                {
                    PianoRollViewModel.RestKeyTarget.Note => "note",
                    PianoRollViewModel.RestKeyTarget.Rest => "rest",
                    _ => "artifact"
                }, keyLength);
                return true;
            }

            int channel = rest.Channel;
            ulong startAbs = rest.AbsoluteStartTime;
            bool aMetric = bar is ChannelBar_AMetricVoice;
            int pitch = target == PianoRollViewModel.RestKeyTarget.Note ? AnchorPitchOf(rest) : 0;
            string fromKind = wasArtifact ? "artifact" : "rest";
            string toKind = target switch
            {
                PianoRollViewModel.RestKeyTarget.Note => "note",
                PianoRollViewModel.RestKeyTarget.Rest => "rest",
                _ => "artifact"
            };

            // D439: under Insert and Resize (and their "all") the whole rest becomes the new
            // kind and what follows moves by the difference, earlier when it is shorter, as
            // the row pad does ("the entry decides only whether what follows moves").
            bool shorter = newTotal < oldTotal;
            bool closeUp = shorter && tupletEnd == null && ShorteningClosesUp();
            HashSet<int>? pullScope = null;
            if (closeUp)
            {
                pullScope = StreamScopeChannels(channel);   // D439 fourth amendment: no refusal
            }

            _activeEdit = BeginStreamEdit($"Change {fromKind} to {toKind}", channel);

            if (newTotal > oldTotal && tupletEnd == null)
            {
                ulong delta = newTotal - oldTotal;
                ulong fromAbs = startAbs + oldTotal;
                switch (CurrentLengthenMode())
                {
                    case Services.Settings.LengthenMode.Push:
                        PushChannelEventsLater(channel, fromAbs, delta, measures);
                        break;
                    case Services.Settings.LengthenMode.PushAll:
                        foreach (int ch in GetCloseGapScopeChannels(new[] { channel }))
                            PushChannelEventsLater(ch, fromAbs, delta, measures);
                        break;
                }
                EnsureMaterialLength(startAbs + newTotal);
                measures = GetMeasuresList()!;
            }

            // The new event takes the span from the old one's start. Under Overwrite and
            // Decompose, of another kind and shorter, the old one's tail is kept, moved to the
            // span's end; of the same kind and shorter, all of it goes and the part given up
            // becomes artifacts below. Under the other entries all of it goes and what follows
            // closes up.
            _selectedEvents.Remove(rest);
            bool lengthChangeShorter = shorter && !closeUp && sameKind;
            ClearChannelSpan(channel, startAbs, startAbs + (lengthChangeShorter || closeUp ? oldTotal : newTotal));

            ChannelEvent? made;
            if (target == PianoRollViewModel.RestKeyTarget.Note)
            {
                var vm = GetPianoRollViewModel();
                int channelCount = vm != null && vm.IsAssetMode && vm.AssetWorkspace != null
                    ? vm.AssetWorkspace.ChannelCount
                    : Composition?.ChannelCount ?? 16;
                var note = NotePlacement.PlaceNote(
                    measures, channelCount, startAbs, pitch, length, velocity: 80, channel: channel);
                if (note != null)
                {
                    try { SplitNoteAtBarLinesIfMetric(note); } catch { }
                }
                made = note;
            }
            else
            {
                made = WriteRestSpan(channel, startAbs, newTotal, length,
                    target == PianoRollViewModel.RestKeyTarget.Artifact, measures, aMetric);
            }

            if (closeUp)
                PullChannelEventsEarlier(pullScope!, channel, startAbs + newTotal, startAbs + oldTotal);
            else if (lengthChangeShorter)
                FillSpanWithArtifacts(channel, startAbs + newTotal, startAbs + oldTotal);
            if (tupletEnd != null) NotateTupletMembers(bar);   // D542

            RenderContent();

            try
            {
                string pitchText = made is ZyNote placed ? $" {placed.GetNoteName()}" : "";
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"{(wasArtifact ? "Artifact" : "Rest")} changed from keypad: ch{channel} " +
                    $"{fromKind} {DescribeLength(oldTotal)} → {toKind}{pitchText} {DescribeLength(newTotal)} " +
                    $"({length.GetDescription()}).");
            }
            catch { }

            CommitActiveEdit();
            if (made != null) SetSelectionAndRender(made);
            return true;
        }

        /// <summary>
        /// D439, the row pad's INSERT (D390 fourth and fifth amendments: "it should add a
        /// quarter note in front of the existing quarter note"; "the selected note's pitch,
        /// repeated"): a NOTE of <paramref name="length"/> at the selected note's pitch and
        /// velocity — or a REST or an ARTIFACT, as <paramref name="kind"/> says — goes in
        /// directly before the selected note (the head of its tied chain), and the note and
        /// everything after it move later by that length, on its channel (Insert, Resize) or
        /// on every channel (Insert all, Resize all; the time opened on the others becomes
        /// artifacts, D107). Under Overwrite nothing moves and it is written over what stands
        /// there. One undo step; the selected note stays selected, so a second key inserts
        /// again before it. False when this lane does not hold the note.
        /// </summary>
        public bool TryInsertBeforeNote(ZyNote note, MetricLength length, PianoRollViewModel.RestKeyTarget kind)
        {
            if (note == null || length == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(note.Channel)) return false;
            var ordered = OrderedNotesOnChannel(note.Channel);
            if (!ordered.Any(n => ReferenceEquals(n, note))) return false;
            var measures = GetMeasuresList();
            if (measures == null) return false;

            var chain = CollectTiedChain(note, ordered);
            var head = chain.Count > 0 ? chain[0] : note;
            int channel = head.Channel;
            ulong at = head.AbsoluteStartTime;
            ulong total = Math.Max(MinStretchChronons, length.GetDurationInChronons());
            bool aMetric = FindChannelBarForEvent(head) is ChannelBar_AMetricVoice;
            string what = kind switch
            {
                PianoRollViewModel.RestKeyTarget.Note => "note",
                PianoRollViewModel.RestKeyTarget.Rest => "rest",
                _ => "artifact"
            };

            _activeEdit = BeginStreamEdit($"Insert {what}", channel);

            switch (CurrentLengthenMode())
            {
                case Services.Settings.LengthenMode.Push:
                    PushChannelEventsLater(channel, at, total, measures);
                    break;
                case Services.Settings.LengthenMode.PushAll:
                    foreach (int ch in GetCloseGapScopeChannels(new[] { channel }))
                        PushChannelEventsLater(ch, at, total, measures);
                    break;
            }
            measures = GetMeasuresList()!;

            // A push leaves an artifact where each moved event stood; the inserted event
            // takes that span on its own channel.
            ClearChannelSpan(channel, at, at + total);

            ChannelEvent? made;
            if (kind == PianoRollViewModel.RestKeyTarget.Note)
            {
                var placed = NotePlacement.PlaceNote(
                    measures, ActiveChannelCount(), at, head.MidiNoteNum, length, velocity: head.Velocity, channel: channel);
                if (placed != null)
                {
                    try { SplitNoteAtBarLinesIfMetric(placed); } catch { }
                }
                made = placed;
            }
            else
            {
                made = WriteRestSpan(channel, at, total, length,
                    kind == PianoRollViewModel.RestKeyTarget.Artifact, measures, aMetric);
            }

            RenderContent();

            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"Inserted from keypad: {what}{(made is ZyNote n ? " " + n.GetNoteName() : "")} " +
                    $"{DescribeLength(total)} ({length.GetDescription()}) before {head.GetNoteName()} ch{channel}.");
            }
            catch { }

            CommitActiveEdit();
            if (FindChannelBarForEvent(note) != null) SetSelectionAndRender(note);
            else if (made != null) SetSelectionAndRender(made);
            return true;
        }

        /// <summary>
        /// D439, the row pad's DECOMPOSE (D390 tenth amendment: "the note is decomposed into
        /// as many notes of the selected length as it can"): the selected note — its whole
        /// tied chain — becomes as many notes of <paramref name="length"/> as fit, of its
        /// pitch and velocity, and a note of the remainder when one is left; its total length
        /// stands and nothing moves. A length as long as the note or longer does nothing. One
        /// undo step; the first of the new notes is selected. False when this lane does not
        /// hold the note.
        /// </summary>
        public bool TryDecomposeNote(ZyNote note, MetricLength length)
        {
            if (note == null || length == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(note.Channel)) return false;
            var ordered = OrderedNotesOnChannel(note.Channel);
            if (!ordered.Any(n => ReferenceEquals(n, note))) return false;

            var chain = CollectTiedChain(note, ordered);
            ulong total = 0;
            foreach (var seg in chain) total += seg.MetricChronons ?? 0UL;
            ulong unit = length.GetDurationInChronons();
            if (unit == 0 || unit >= total) return true;   // ours, and nothing to do

            _activeEdit = BeginEdit("Decompose note", note.Channel);
            var made = DecomposeChain(chain, length);
            RenderContent();
            CommitActiveEdit();
            if (made.Count > 0) SetSelectionAndRender(made[0]);
            return true;
        }

        /// <summary>
        /// D439 first amendment (his order 2026-11-13: "When I select a group of notes and then
        /// hit a length key on the keypad in decompose mode, it should decompose all the longer
        /// notes into the length selected for decomposition. Notes shorter than that are left
        /// alone."): every selected note in this lane longer than <paramref name="length"/> — a
        /// tied chain counted whole, once, by its total — is decomposed as
        /// <see cref="TryDecomposeNote"/> decomposes one; a note as long as the length or shorter,
        /// and every chord, rest and artifact in the selection, is left as it is. One undo step
        /// for the whole group. Afterwards the group stays selected: the notes made in place of
        /// the decomposed ones, and the members left alone. Returns the number of notes
        /// decomposed, or −1 when this lane holds fewer than two selected notes (the group is
        /// not this lane's, and the one-note route stands).
        /// </summary>
        public int TryDecomposeSelection(MetricLength length)
        {
            if (length == null || ChannelIndices == null) return -1;
            var selectedNotes = _selectedEvents.OfType<ZyNote>().ToList();
            // D439 second amendment: the selected rests and artifacts are decomposed too.
            var selectedRests = _selectedEvents.Where(e => e is ZyRest or ZyArtifact).ToList();
            if (selectedNotes.Count + selectedRests.Count < 2) return -1;
            // D439 seventh amendment: with rests and artifacts alone selected a length key makes notes of them.
            if (selectedNotes.Count == 0 && SelectedRestMembers() is { } restsAlone)
                return TurnRestsIntoNotes(restsAlone, length);

            ulong unit = length.GetDurationInChronons();
            if (unit == 0) return 0;

            // Each selected note's whole tied chain, once, in time order.
            var chains = new List<List<ZyNote>>();
            var covered = new HashSet<ZyNote>(ReferenceEqualityComparer.Instance);
            foreach (var group in selectedNotes.GroupBy(n => n.Channel))
            {
                var ordered = OrderedNotesOnChannel(group.Key);
                foreach (var note in group.OrderBy(n => n.AbsoluteStartTime))
                {
                    if (covered.Contains(note)) continue;
                    var chain = CollectTiedChain(note, ordered);
                    if (chain.Count == 0) chain = new List<ZyNote> { note };
                    foreach (var seg in chain) covered.Add(seg);
                    chains.Add(chain);
                }
            }

            static ulong Total(List<ZyNote> chain)
            {
                ulong t = 0;
                foreach (var seg in chain) t += seg.MetricChronons ?? 0UL;
                return t;
            }
            var longer = chains.Where(c => Total(c) > unit).ToList();
            var longerRests = selectedRests
                .Where(r => (r.MetricChronons ?? 0UL) > InTupletOf(r, length).GetDurationInChronons())
                .OrderBy(r => r.AbsoluteStartTime)
                .ToList();
            if (longer.Count == 0 && longerRests.Count == 0)
            {
                var vmNone = GetPianoRollViewModel();
                if (vmNone != null) vmNone.StatusText = $"Decompose: nothing selected is longer than {length.GetDescription()}; nothing changed.";
                return 0;
            }

            var keep = _selectedEvents
                .Where(e => !longer.Any(c => c.Any(seg => ReferenceEquals(seg, e))) && !longerRests.Any(r => ReferenceEquals(r, e)))
                .ToList();
            _activeEdit = BeginEdit($"Decompose {longer.Count + longerRests.Count} events",
                longer.Select(c => c[0].Channel).Concat(longerRests.Select(r => r.Channel)).Distinct());
            // D439 second amendment: decomposed rests and artifacts stand; this step merges nothing back (D497).
            if (_activeEdit != null && longerRests.Count > 0) _activeEdit.TidyChangedBars = null;
            var made = new List<ChannelEvent>();
            foreach (var chain in longer)
                made.AddRange(DecomposeChain(chain, length));
            foreach (var r in longerRests)
                made.AddRange(DecomposeRestEvent(r, InTupletOf(r, length)));

            ExitChordEdit();   // D381
            SetSelectedChordTone(null);
            _selectedRects.Clear();
            _selectedEvents.Clear();
            foreach (var e in keep.Concat(made)) _selectedEvents.Add(e);
            var vm = GetPianoRollViewModel();
            if (vm != null)
            {
                vm.SelectedNote = null;
                vm.SelectedChord = null;
                vm.SelectedRest = null;
                int alone = chains.Count - longer.Count + selectedRests.Count - longerRests.Count;
                vm.StatusText = $"Decomposed {longer.Count} note{(longer.Count == 1 ? "" : "s")}"
                                + (longerRests.Count > 0 ? $" and {longerRests.Count} rest{(longerRests.Count == 1 ? "" : "s")} or artifact{(longerRests.Count == 1 ? "" : "s")}" : "")
                                + $" into pieces of {length.GetDescription()}; {alone} left alone.";
            }

            RenderContent();
            CommitActiveEdit();
            return longer.Count + longerRests.Count;
        }

        /// <summary>
        /// The core of D439's Decompose, with no undo step and no selection of its own: the tied
        /// chain (its total length kept, nothing moved) becomes as many notes of
        /// <paramref name="length"/> as fit, of the head's pitch, spelling and velocity, then a
        /// note of the remainder when one is left. Returns the notes made, in time order.
        /// </summary>
        private List<ZyNote> DecomposeChain(List<ZyNote> chain, MetricLength length)
        {
            var made = new List<ZyNote>();
            if (chain.Count == 0) return made;
            var head = chain[0];
            ulong total = 0;
            foreach (var seg in chain) total += seg.MetricChronons ?? 0UL;
            ulong unit = length.GetDurationInChronons();
            if (unit == 0 || unit >= total) return made;

            int channel = head.Channel;
            int pitch = head.MidiNoteNum;
            var accidental = head.Accidental;
            int velocity = head.Velocity;
            ulong start = head.AbsoluteStartTime;
            ulong end = start + total;

            foreach (var seg in chain) _selectedEvents.Remove(seg);
            ClearChannelSpan(channel, start, end);   // the chain, covered whole, goes

            var measures = GetMeasuresList()!;
            for (ulong at = start; at < end; )
            {
                ulong len = Math.Min(unit, end - at);
                var measure = measures.FirstOrDefault(m => at >= m.StartTime && at < m.StartTime + m.Duration);
                var bar = measure?.GetChannelBar(channel);
                if (measure == null || bar == null) break;
                var piece = new ZyNote
                {
                    MidiNoteNum = pitch,
                    Velocity = velocity,
                    Channel = channel,
                    StartTime = at - measure.StartTime,
                    AbsoluteStartTime = at,
                    MetricChronons = len,
                };
                piece.Accidental = accidental;
                if (len == unit) piece.MetricLength = length;
                piece.AlteredByUser = true;
                bar.AddEvent(piece);
                try { SplitNoteAtBarLinesIfMetric(piece); } catch { }
                made.Add(piece);
                at += len;
            }

            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"Decomposed from keypad: {head.GetNoteName()} ch{channel} {DescribeLength(total)} " +
                    $"into {made.Count} notes of {length.GetDescription()}" +
                    (total % unit != 0 ? $", the last {DescribeLength(total % unit)}." : "."));
            }
            catch { }
            return made;
        }

        /// <summary>The channel count of the document the lane is editing.</summary>
        private int ActiveChannelCount()
        {
            var vm = GetPianoRollViewModel();
            return vm != null && vm.IsAssetMode && vm.AssetWorkspace != null
                ? vm.AssetWorkspace.ChannelCount
                : Composition?.ChannelCount ?? 16;
        }

        /// <summary>
        /// The pitch row a rest or an artifact is drawn on, worked out from the same events,
        /// in the same order, by the same rule the drawing uses (<see cref="RenderNotes"/>,
        /// <see cref="BuildRestArtifactLayers"/>). Middle C when it is not found.
        /// </summary>
        private int AnchorPitchOf(ChannelEvent evt) => AnchorPitches().GetValueOrDefault(evt, 60);

        /// <summary>The same for every rest and artifact of this lane at once.</summary>
        private Dictionary<ChannelEvent, int> AnchorPitches()
        {
            var rows = new Dictionary<ChannelEvent, int>(ReferenceEqualityComparer.Instance);
            var vm = GetPianoRollViewModel();
            IEnumerable<ChannelEvent> events;
            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
            {
                events = vm.InputWorkspace.GetAllEvents().Where(e => e.MetricChronons.HasValue);
            }
            else if (Composition != null)
            {
                var set = ChannelIndices != null ? new HashSet<int>(ChannelIndices) : new HashSet<int>();
                events = Composition.Measures
                    .SelectMany(m => m.GetAllEvents())
                    .Where(e => set.Contains(e.Channel) && e.MetricChronons.HasValue);
            }
            else
            {
                return rows;
            }

            var ordered = events.OrderBy(e => e.AbsoluteStartTime).ThenBy(e => e.Channel).ToList();
            var (artifacts, rests) = BuildRestArtifactLayers(ordered);
            foreach (var (drawn, midi) in artifacts.Concat(rests))
                rows.TryAdd(drawn, Math.Clamp(midi, 0, 127));
            return rows;
        }

        /// <summary>
        /// What a note that GROWS does to the events after it — the sub-mode chosen by
        /// the three buttons in the keypad's bottom lane (D269, replacing D167's
        /// two-state button). Read at the moment the length changes, not cached, so a
        /// button press takes effect on the next edit without anything having to be told
        /// about it. A settings file that cannot be read falls back to writing over,
        /// which is what the editor did before any of these buttons existed.
        /// <para>Since D439 (2026-11-04) the buttons are a drop list of six entries, and
        /// this is the entry's SCOPE: Insert and Resize move this channel (Push), Insert
        /// all and Resize all every channel (Push All), Overwrite and Decompose nothing.</para>
        /// </summary>
        private static Services.Settings.LengthenMode CurrentLengthenMode()
            => Services.Settings.RowStreamModeSetting.ScopeOf(CurrentStreamMode());

        /// <summary>The keypad list's entry in force (D439).</summary>
        private static Services.Settings.RowStreamMode CurrentStreamMode()
            => Services.Settings.PianoRollStreamModeSetting.Read();

        /// <summary>
        /// D439: true when the list's entry makes a keypad key that SHORTENS something close
        /// up what follows, as on the row pad — Insert, Insert all, Resize, Resize all.
        /// Under Overwrite and Decompose the time given up becomes artifacts (D107).
        /// </summary>
        private static bool ShorteningClosesUp()
            => CurrentLengthenMode() != Services.Settings.LengthenMode.Overwrite;

        /// <summary>
        /// Puts a committed chord into the bar holding its root position, on its own
        /// channel (his ruling 2026-08-15). Returns false when this lane does not hold that
        /// channel, which is how the caller finds the lane that does.
        ///
        /// <para>Exclusivity is the BAR's doing, not this method's: `AddEvent` subtracts an
        /// incoming event's span from everything it overlaps, so the chord clears its own
        /// channel for its own duration — including the note that was selected as its root,
        /// which the chord now contains. Nothing here has to remove that note by hand, and
        /// nothing should: doing it twice is how a stray artifact gets left behind.</para>
        /// </summary>
        public bool TryCommitChord(ZyChord chord, ZyChord? replacing = null)
        {
            if (chord == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(chord.Channel)) return false;

            var vm = GetPianoRollViewModel();
            IReadOnlyList<Measure>? measures =
                (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
                    ? vm.InputWorkspace.Measures
                    : Composition?.Measures;
            if (measures == null) return false;

            Measure? target = null;
            foreach (var m in measures)
            {
                if (chord.AbsoluteStartTime >= m.StartTime && chord.AbsoluteStartTime < m.StartTime + m.Duration)
                {
                    target = m;
                    break;
                }
            }
            if (target == null) return false;

            var bar = target.GetChannelBar(chord.Channel);
            if (bar == null) return false;

            var edit = BeginEdit("Commit chord", chord.Channel);

            // D351 (his order 2026-10-10): a session's second and later Enters REPLACE
            // the chord the session placed before, in the same place.
            if (replacing != null && !ReferenceEquals(replacing, chord))
            {
                _selectedEvents.Remove(replacing);
                FindChannelBarForEvent(replacing)?.RemoveEvent(replacing);
            }

            chord.StartTime = chord.AbsoluteStartTime - target.StartTime;
            bar.AddEvent(chord, Composition);

            RenderContent();

            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"Chord committed: ch{chord.Channel}, {chord.Notes.Count} notes " +
                    $"[{string.Join(" ", chord.Notes.Select(n => n.MidiNoteNum))}], " +
                    $"root {chord.RootMidiNoteNum}, inversion {chord.Inversion}.");
            }
            catch { }

            edit?.Commit();   // was CommitActiveEdit(), which commits a slot this method never filled: the commit was never recorded for undo (his report 2026-10-10)
            return true;
        }

        /// <summary>
        /// Selects a chord this lane has just placed, whole (D351: it stays selected after
        /// Enter, so the keypad keeps acting on it).
        /// </summary>
        internal void SelectCommittedChord(ZyChord chord) => SetSelectionAndRender(chord);

        private List<ZyNote> OrderedNotesOnChannel(int channel)
            => EnumerateChannelNotes(channel)
                .Where(n => n.MetricChronons is > 0)
                .OrderBy(n => n.AbsoluteStartTime)
                .ThenBy(n => n.EventId)
                .ToList();

        /// <summary>Reads a chronon length back as a note value for the Inspector line.</summary>
        private static string DescribeLength(ulong chronons)
        {
            if (chronons == 0) return "0";
            double quarters = chronons / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            return $"{quarters:0.###}q";
        }

        #endregion

        /// <summary>
        /// Commits a drag-to-move time translation. <paramref name="moves"/> lists every
        /// dragged event paired with its new absolute start (computed from the same
        /// <paramref name="deltaChronons"/>). On a monophonic channel, if the destination
        /// span(s) collide with any non-moved <see cref="ZyNote"/> on the same channel,
        /// the user is prompted with Write / Shift Right (per
        /// <see cref="Services.Settings.SharedSettings.MonophonicMoveAlwaysPrompt"/>).
        /// Pure rests/artifacts in the drop span never trigger the prompt.
        /// Multi-channel moves must be filtered out before calling.
        /// </summary>
        private void CommitTimeMove(IList<(ChannelEvent evt, ulong newAbs)> moves, long deltaChronons)
        {
            if (moves == null || moves.Count == 0 || deltaChronons == 0) return;

            int channel = moves[0].evt.Channel;
            var movedSet = new HashSet<ChannelEvent>(moves.Select(m => m.evt));

            // Compute the destination bounding span and detect note collisions on
            // the same channel that aren't members of the moving group.
            ulong spanStart = ulong.MaxValue;
            ulong spanEnd = 0;
            foreach (var (evt, newAbs) in moves)
            {
                ulong dur = evt.MetricChronons ?? 0UL;
                if (newAbs < spanStart) spanStart = newAbs;
                ulong endAbs = newAbs + dur;
                if (endAbs > spanEnd) spanEnd = endAbs;
            }
            if (spanStart >= spanEnd) spanStart = moves[0].newAbs;

            bool isMonophonic = IsChannelMonophonic(channel);
            List<ChannelEvent> collidingNotes = isMonophonic
                ? FindCollidingNotes(channel, spanStart, spanEnd, movedSet)
                : new List<ChannelEvent>();

            // Pure filler in the drop span: just place; never prompt.
            if (collidingNotes.Count == 0)
            {
                foreach (var (evt, newAbs) in moves)
                    RelocateEventToChronon(evt, newAbs);
                return;
            }

            bool alwaysPrompt = true;
            try { alwaysPrompt = new Services.Settings.SharedSettingsStore().Load().MonophonicMoveAlwaysPrompt; }
            catch { }

            if (!alwaysPrompt)
            {
                ApplyWrite(moves, collidingNotes);
                return;
            }

            // Always-prompt path: build a small Write / Shift Right context menu
            // in the house dark look (DarkContextMenu — the stock items drew the
            // system's light icon column over the labels, his report 2026-08-11).
            // ISS-147: the drag's recording stays open until an item is picked.
            _editAwaitingMenu = _activeEdit != null;
            var menu = DarkContextMenu.Create();
            if (_dragEvent?.ProgenitorLink?.SourceWordId is string wordId && !string.IsNullOrEmpty(wordId))
            {
                var regenerateItem = new MenuItem
                {
                    Header = "Regenerate Source Word",
                    ToolTip = "Marks this word for full chant-studio regeneration."
                };
                regenerateItem.Click += (_, _) =>
                {
                    var mainWindow = Application.Current?.Windows
                        .OfType<MainWindow>()
                        .FirstOrDefault(w => w.IsActive)
                        ?? Application.Current?.MainWindow as MainWindow;
                    mainWindow?.MarkWordSurfaceStale(wordId);
                    RenderContent();
                };
                menu.Items.Add(regenerateItem);
                menu.Items.Add(DarkContextMenu.CreateSeparator());
            }
            var writeItem = new MenuItem { Header = "Write" };
            writeItem.Click += (_, _) =>
            {
                ApplyWrite(moves, collidingNotes);
                ResplitPendingChain(); // D143: never leave a collapsed chain behind
                CommitActiveEdit();
                RenderContent();
            };
            var shiftItem = new MenuItem { Header = "Shift Right" };
            shiftItem.Click += (_, _) =>
            {
                ApplyShiftRight(moves, channel, spanStart, spanEnd, movedSet);
                ResplitPendingChain();
                CommitActiveEdit();
                RenderContent();
            };
            menu.Items.Add(writeItem);
            menu.Items.Add(shiftItem);
            // Dismissing the menu (a click elsewhere, Esc) applies neither choice,
            // but the dragged rectangles were left at the drop point — re-render
            // from the model so the notes visibly return to where they stand, and
            // take the drag back. Posted behind the item handlers, which run after
            // the menu has closed: a pick clears the flag before this reads it.
            menu.Closed += (_, _) =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_editAwaitingMenu) TakeBackMoveAwaitingMenu(moves);
                    RenderContent();
                }), System.Windows.Threading.DispatcherPriority.Background);
            };
            menu.PlacementTarget = this;
            menu.IsOpen = true;
        }

        /// <summary>
        /// The Write / Shift Right menu was closed without a choice: the drag is taken back
        /// WHOLE. His report 2026-12-07 ("Undo doesn't work on moving the group-selected
        /// note"): the release writes the drag's change of pitch BEFORE the move in time
        /// raises the menu, and closing the menu only dropped the recording — so the group
        /// stood at its new pitches, in its old place, with nothing for Ctrl+Z to take back.
        /// Now whatever the drag wrote is put back as the recording found it
        /// (<see cref="UndoableEdit.Revert"/>). The selection: a menu closed by Esc leaves
        /// the group selected again as it was before the drag; a menu closed by a press
        /// elsewhere in the roll leaves whatever that press selected, or nothing.
        /// </summary>
        private void TakeBackMoveAwaitingMenu(IList<(ChannelEvent evt, ulong newAbs)> moves)
        {
            // The move in time was never made, so splitting a collapsed tied chain again
            // puts it back as it stood.
            ResplitPendingChain();

            // What the drag moved is still selected (D452 fifth amendment) when the menu was
            // closed by Esc. A press elsewhere has already run by now and made its own
            // selection, which stands.
            var selectedNow = _selectedEvents.ToList();

            var edit = _activeEdit;
            _activeEdit = null;
            _editAwaitingMenu = false;
            bool putBack = edit?.Revert() == true;

            // A restore replaces the events with fresh objects of the same identity and
            // drops the selection; what was selected is found again in what now stands.
            if (putBack)
            {
                foreach (var was in selectedNow)
                    if (FindSameEvent(was.Channel, was) is { } standing) _selectedEvents.Add(standing);
            }
            if (putBack && GetPianoRollViewModel() is { } vm)
                vm.StatusText = "The move was not made: every note stands where it was, at its own pitch.";
        }

        /// <summary>
        /// Determines whether the given channel should be treated as monophonic for
        /// drag-to-move overlap policy. Asset/input mode uses the workspace flag;
        /// composition mode uses per-channel <see cref="ChannelMetadata.IsMonophonic"/>.
        /// </summary>
        private bool IsChannelMonophonic(int channel)
        {
            var vm = GetPianoRollViewModel();
            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
                return vm.InputWorkspace.IsMonophonic;
            if (Composition != null)
            {
                var md = Composition.GetChannelMetadata(channel);
                if (md != null) return md.IsMonophonic;
            }
            return true;
        }

        /// <summary>
        /// Returns the sounding events — notes and chords — on <paramref name="channel"/>
        /// that overlap [<paramref name="spanStart"/>, <paramref name="spanEnd"/>) and are
        /// not in <paramref name="excluded"/>. Rests and artifacts are ignored. Chords
        /// joined 2026-10-20 (his order): before, a drop onto a chord raised no Write /
        /// Shift Right menu and the chord was cut back silently.
        /// </summary>
        private List<ChannelEvent> FindCollidingNotes(int channel, ulong spanStart, ulong spanEnd, HashSet<ChannelEvent> excluded)
        {
            var hits = new List<ChannelEvent>();
            var measures = GetActiveMeasures();
            if (measures == null) return hits;
            foreach (var m in measures)
            {
                ulong mEnd = m.StartTime + m.Duration;
                if (mEnd <= spanStart || m.StartTime >= spanEnd) continue;
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var evt in bar.Events)
                {
                    if (evt is not (ZyNote or ZyChord)) continue;
                    if (excluded.Contains(evt)) continue;
                    ulong nStart = evt.AbsoluteStartTime;
                    ulong nEnd = nStart + (evt.MetricChronons ?? 0UL);
                    if (nStart < spanEnd && nEnd > spanStart) hits.Add(evt);
                }
            }
            return hits;
        }

        private IList<Measure>? GetActiveMeasures()
        {
            var vm = GetPianoRollViewModel();
            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
                return vm.InputWorkspace.Measures;
            return Composition?.Measures;
        }

        /// <summary>
        /// Write policy (his order 2026-10-20): the moved events write over ONLY the
        /// spans they land on. A note or chord they partly cover keeps its uncovered
        /// part, with its tie severed at the cut — the rule every other overwrite in the
        /// roll follows (the stretch, the Ctrl+drag transfer, the copy box). Until then
        /// Write deleted every note the drop touched, whole.
        /// </summary>
        private void ApplyWrite(IList<(ChannelEvent evt, ulong newAbs)> moves, IList<ChannelEvent> collidingNotes)
        {
            var moving = new HashSet<ChannelEvent>(moves.Select(m => m.evt));
            foreach (var (evt, newAbs) in moves)
            {
                ulong len = evt.MetricChronons ?? 0UL;
                if (len == 0) continue;
                EnsureMaterialLength(newAbs + len);
                ClearChannelSpan(evt.Channel, newAbs, newAbs + len, moving);
            }
            foreach (var (evt, newAbs) in moves)
                RelocateEventToChronon(evt, newAbs);
        }

        /// <summary>
        /// Shift Right policy: rigidly translate every event on the channel that starts
        /// at or after <paramref name="spanStart"/> (and isn't part of the moving group)
        /// by the moved-region length (spanEnd-spanStart), appending new measures if
        /// any shifted event would land past the current end-of-workspace. Then relocate
        /// the moved events into the now-vacated span.
        /// </summary>
        private void ApplyShiftRight(IList<(ChannelEvent evt, ulong newAbs)> moves, int channel,
            ulong spanStart, ulong spanEnd, HashSet<ChannelEvent> movedSet)
        {
            ulong shiftAmount = spanEnd - spanStart;
            if (shiftAmount == 0)
            {
                foreach (var (evt, newAbs) in moves) RelocateEventToChronon(evt, newAbs);
                return;
            }

            // Collect all events on this channel that start at/after spanStart and
            // are not members of the moving group; sort descending so right-shifts
            // don't collide with each other during relocation.
            var measures = GetActiveMeasures();
            if (measures == null) return;
            var toShift = new List<ChannelEvent>();
            foreach (var m in measures)
            {
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var evt in bar.Events)
                {
                    if (movedSet.Contains(evt)) continue;
                    if (evt.AbsoluteStartTime >= spanStart) toShift.Add(evt);
                }
            }
            toShift.Sort((a, b) => b.AbsoluteStartTime.CompareTo(a.AbsoluteStartTime));

            // Ensure enough measures exist to host the shifted tail — in a composition
            // too (2026-10-20: only the asset workspace grew before, and an event pushed
            // past a composition's last bar line stayed where it was, under the next).
            ulong neededEnd = 0;
            foreach (var evt in toShift)
            {
                ulong end = evt.AbsoluteStartTime + shiftAmount + (evt.MetricChronons ?? 0UL);
                if (end > neededEnd) neededEnd = end;
            }
            ulong oldEnd = MaterialEnd();
            EnsureMaterialLength(neededEnd);

            foreach (var evt in toShift)
                RelocateEventToChronon(evt, evt.AbsoluteStartTime + shiftAmount, markAlteredByUser: false);   // D141 sixth amendment: pushed aside, not moved by his hand

            // His order 2026-10-20: what was pushed is cut at the bar lines it now
            // crosses — a note or chord tied over each line, a rest or artifact split —
            // instead of standing over-long in its bar.
            foreach (var evt in toShift)
                CutAtBarLines(evt);

            foreach (var (evt, newAbs) in moves)
                RelocateEventToChronon(evt, newAbs);
            FillGrownMeasuresWithRests(oldEnd);
        }

        /// <summary>
        /// Appends measures (asset/input mode only) until the workspace covers
        /// <paramref name="requiredEndChronons"/>. Composition-mode growth is left
        /// to the caller's existing measure-management flow.
        /// </summary>
        private void EnsureWorkspaceLength(ulong requiredEndChronons)
        {
            var vm = GetPianoRollViewModel();
            if (vm == null || !vm.IsInputMode || vm.InputWorkspace == null) return;
            var ws = vm.InputWorkspace;
            int safety = 0;
            while (ws.TotalDurationChronons < requiredEndChronons && safety++ < 4096)
                ws.AppendMeasure();
        }

        /// <summary>
        /// Moves <paramref name="evt"/> to <paramref name="newAbsStart"/> chronons,
        /// re-binding it to the correct <see cref="Measure"/>'s <see cref="ChannelBar"/>.
        /// Used by drag-to-move; intentionally bypasses overlap resolution so a
        /// multi-selection moved as a unit doesn't displace its own members.
        /// The Close the Gap shift (ruling D259) passes <paramref name="backfillOrigin"/>
        /// false — its vacated spans close instead of taking artifacts, and one hole
        /// pass at the end fills what remains — and <paramref name="markAlteredByUser"/>
        /// false, because its moves are knock-on shifts of neighbors, which D141
        /// deliberately leaves unmarked.
        /// </summary>
        private void RelocateEventToChronon(ChannelEvent evt, ulong newAbsStart,
            bool backfillOrigin = true, bool markAlteredByUser = true)
        {
            var vm = GetPianoRollViewModel();

            // Capture original span/measure-binding before mutating, so the vacated
            // hole can be back-filled with a ZyArtifact (per the project rule that
            // notes/rests removed from a channel are always replaced by an artifact
            // placeholder of identical span). Artifact sources are skipped — moving
            // an artifact doesn't need another artifact left behind.
            ulong origAbs = evt.AbsoluteStartTime;
            ulong origStart = evt.StartTime;
            int origMeasureNum = evt.MeasureNumber;
            ulong origDur = evt.MetricChronons ?? 0UL;
            int origChannel = evt.Channel;
            // ISS-159: a chord vacates its span the same way a note does, so it leaves
            // the same artifact placeholder behind.
            bool needsBackfill = backfillOrigin && origDur > 0 && (evt is ZyNote || evt is ZyRest || evt is ZyChord);

            // D141: every move commit funnels through here — the user's hand
            // moved this event. Knock-on shifts of NEIGHBORS (Shift Right,
            // make-room pushes) are deliberately NOT marked: the mark means
            // the event the user's gesture targeted.
            if (markAlteredByUser)
                evt.AlteredByUser = true;

            // Asset/input-mode workspace path
            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
            {
                var ws = vm.InputWorkspace;
                Measure? oldMeasure = ws.Measures.FirstOrDefault(m =>
                    origAbs >= m.StartTime && origAbs < m.StartTime + m.Duration);
                Measure? newMeasure = ws.Measures.FirstOrDefault(m =>
                    newAbsStart >= m.StartTime && newAbsStart < m.StartTime + m.Duration);
                if (newMeasure == null) return; // out of range — leave as-is

                if (oldMeasure != null)
                    oldMeasure.GetChannelBar(origChannel)?.RemoveEvent(evt);

                // The placeholder goes in BEFORE the moved event (his report 2026-10-20):
                // written after, it cut away whatever part of the moved event still lay
                // over the old span — a chord dragged right by less than its length lost
                // its left part to a rest. Written first, the moved event cuts it instead.
                if (needsBackfill && oldMeasure != null)
                {
                    var oldBar = oldMeasure.GetChannelBar(origChannel);
                    oldBar?.AddEvent(new ZyArtifact(origStart, origDur, origChannel)
                    {
                        AbsoluteStartTime = origAbs,
                        MeasureNumber = origMeasureNum,
                        Composition = evt.Composition
                    });
                }

                evt.AbsoluteStartTime = newAbsStart;
                evt.StartTime = newAbsStart - newMeasure.StartTime;
                evt.MeasureNumber = newMeasure.MeasureNumber;
                newMeasure.GetChannelBar(evt.Channel)?.AddEvent(evt);
                return;
            }

            // Composition-mode path
            if (Composition != null)
            {
                Measure? oldMeasure = Composition.Measures.FirstOrDefault(m =>
                    origAbs >= m.StartTime && origAbs < m.StartTime + m.Duration);
                Measure? newMeasure = Composition.Measures.FirstOrDefault(m =>
                    newAbsStart >= m.StartTime && newAbsStart < m.StartTime + m.Duration);
                if (newMeasure == null) return;

                if (oldMeasure != null)
                    oldMeasure.GetChannelBar(origChannel)?.RemoveEvent(evt);

                // Placeholder first, moved event second — see the workspace path above.
                if (needsBackfill && oldMeasure != null)
                {
                    var oldBar = oldMeasure.GetChannelBar(origChannel);
                    oldBar?.AddEvent(new ZyArtifact(origStart, origDur, origChannel)
                    {
                        AbsoluteStartTime = origAbs,
                        MeasureNumber = origMeasureNum,
                        Composition = evt.Composition
                    });
                }

                evt.AbsoluteStartTime = newAbsStart;
                evt.StartTime = newAbsStart - newMeasure.StartTime;
                evt.MeasureNumber = newMeasure.MeasureNumber;
                newMeasure.GetChannelBar(evt.Channel)?.AddEvent(evt);
            }
        }
        private void NoteChannelLane_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // D384: Escape removes the copy box first; while the box is held, it takes the
            // drag back instead (seventh amendment).
            if (e.Key == Key.Escape && HasCopyBox)
            {
                if (IsDraggingCopyBox) CancelCopyBoxDrag();
                else RemoveCopyBox();
                e.Handled = true;
                return;
            }

            // Escape: clear current selection (if any).
            // PianoRollView's PreviewKeyDown tunnels first and consumes Escape in asset mode,
            // so reaching this point means we're free to use it for selection clearing.
            if ((e.Key == Key.Escape && (_selectedEvents.Count > 0 || _editChord != null))
                || (e.Key == Key.Enter && _editChord != null))   // D381 second amendment
            {
                ClearSelection();
                e.Handled = true;
                return;
            }

            // R key: Create resource from selection
            if (e.Key == Key.R && _selectedEvents.OfType<ZyNote>().Any())
            {
                CreateResourceFromSelection();
                e.Handled = true;
                return;
            }

            // D178: with a single chord tone selected, Delete removes that TONE from the
            // chord — the chord itself stays, as an interval when two tones remain, and
            // keeps behaving as one thing (grab a notehead, the remainder highlights and
            // moves together). Deleting the LAST tone deletes the chord event itself —
            // an empty chord would occupy its span invisibly — so its vacated span takes
            // the user's pick from the delete menu (ruling D259).
            if (e.Key == Key.Delete && _selectedChordTone is { } toneToDelete)
            {
                ExitChordEdit();   // D381: deleting the moving note ends Edit Chord mode
                DeleteChordTone(toneToDelete.Chord, toneToDelete.Tone);
                e.Handled = true;
                return;
            }

            // Delete key: delete the selected events. What becomes of the vacated
            // time — rests, artifacts, or closing the gap — is the user's pick from
            // the delete menu (ruling D259); existing artifacts are never targets.
            if (e.Key == Key.Delete && _selectedEvents.Count > 0)
            {
                var deletables = _selectedEvents.Where(x => x is not ZyArtifact).ToList();
                if (deletables.Count > 0)
                {
                    PromptDeleteWithFill(deletables, breakTiesFirst: false,
                        deletables.Count > 1 ? $"Delete {deletables.Count} events" : "Delete event");
                    e.Handled = true;
                    return;
                }
            }

            // Arrow keys: always consume to prevent ScrollViewer scrolling
            if (e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Up || e.Key == Key.Down)
                e.Handled = true;

            // Left / Right: the selection steps to the event before or after in time.
            if (e.Key == Key.Left || e.Key == Key.Right)
            {
                StepSelectionInTime(later: e.Key == Key.Right);
                e.Handled = true; // Ensure handled
                return;
            }
            // Up / Down act on a selection; with none there is nothing to do.
            if (_selectedRects.Count == 0 && _selectedEvents.Count == 0)
                return;
            // D539 first amendment (his order 2026-11-28): with Shift, the selection moves
            // down or up one channel, to the event starting nearest the note selected when
            // the first of these presses was made.
            if ((e.Key == Key.Up || e.Key == Key.Down) && Keyboard.Modifiers == ModifierKeys.Shift)
            {
                GetPianoRollView()?.StepSelectionToNeighbourChannel(this, down: e.Key == Key.Down);
                return;
            }
            if (e.Key == Key.Up || e.Key == Key.Down)
            {
                // D539: in every lane, one channel or several, the arrows change the
                // pitch of the selected notes by a semitone.
                TransposeSelectedNotes(e.Key == Key.Up ? 1 : -1);
            }
        }

        /// <summary>The events selected in this lane, as data.</summary>
        internal IReadOnlyCollection<ChannelEvent> SelectedEvents => _selectedEvents;

        /// <summary>
        /// The Left and Right arrow keys: the selection moves to the event after
        /// (<paramref name="later"/> true) or before the selected one in time, the cursor
        /// moves to its start, and a note sounds for a quarter note. With nothing selected,
        /// the first event (later) or the last (earlier) is selected, without sound.
        ///
        /// <para>D543 first amendment (his word 2026-11-22: "the Left / Right arrows should
        /// be silent there too"): a note tied from the note before it has no attack of its
        /// own — it is the continuation of the one tied note — so stepping onto it, from
        /// either side, sounds nothing. A click on it still sounds it (his word the same
        /// day); that is <see cref="SeekAndPreviewNote"/>, not this.</para>
        /// Returns true when the selection moved.
        /// </summary>
        internal bool StepSelectionInTime(bool later)
        {
            // Only treat this as "no selection" when there is no logical selection either.
            // While arrow-stepping, SetSelectionAndRender clears _selectedRects and records
            // the note in _selectedEvents; at a measure boundary the next note's rectangle
            // isn't drawn in this lane, so _selectedRects stays empty even though we DO have
            // a live selection. Without this _selectedEvents guard the next Right press would
            // snap back to allEvents[0] (the first note) — the "jump to the beginning at the
            // end of the measure" bug. With a logical selection present the index navigation
            // below anchors on _selectedEvents and steps correctly across the boundary.
            if (_selectedRects.Count == 0 && _selectedEvents.Count == 0)
            {
                // No selection at all: pick the first or the last event to start navigating.
                var events = GetAllVisibleEventsSorted();
                if (events.Count == 0) return false;
                SetSelectionAndRender(later ? events[0] : events[^1]);
                return true;
            }

            // Navigate selection to previous/next event in time order
            var allEvents = GetAllVisibleEventsSorted();
            if (allEvents.Count == 0) return false;

            // Use the first selected event as anchor (time-ordered)
            var anchor = _selectedEvents.OrderBy(n => n.AbsoluteStartTime)
                        .First();

            // Robust search using reference or ID match
            int anchorIdx = allEvents.FindIndex(n => n.Equals(anchor));

            // Fallback: if not found, search by time proximity
            if (anchorIdx < 0)
            {
                var closest = allEvents.OrderBy(n => n.AbsoluteStartTime > anchor.AbsoluteStartTime
                    ? n.AbsoluteStartTime - anchor.AbsoluteStartTime
                    : anchor.AbsoluteStartTime - n.AbsoluteStartTime).FirstOrDefault();
                anchorIdx = closest != null ? allEvents.IndexOf(closest) : 0;
            }

            int targetIdx = later
                ? Math.Min(anchorIdx + 1, allEvents.Count - 1)
                : Math.Max(anchorIdx - 1, 0);
            if (targetIdx == anchorIdx) return false;

            var target = allEvents[targetIdx];
            SetSelectionAndRender(target);
            // Stop prior preview, seek without silencing, then audition the new note
            StopTimedPreview();
            var prv = GetPianoRollView();
            prv?.SeekToTicks(target.AbsoluteStartTime, silenceNotes: false);
            // D543 first amendment: a note tied from the one before it is not struck.
            if (target is ZyNote note && !note.TiedLeft)
                PreviewNoteAudition(note);
            return true;
        }

        /// <summary>
        /// D539 (his order 2026-11-21: "always change pitch of selected note(s) by a
        /// semitone"): the Up and Down arrows move every selected note up or down a semitone,
        /// whether the lane shows one channel or several, as one undo step. Before, a lane
        /// showing several channels (Viewing: All Channels) took the arrows as a move to the
        /// next channel, done by changing each event's channel number only — the event stayed
        /// stored in its own voice's bar, so a tuplet member turned the next voice's colour
        /// inside its own voice's tuplet (his report the same day). Moving material to another
        /// voice is the drag onto the voices picked in the lane's A state (D219).
        ///
        /// <para>The notes are the selection as data (<c>_selectedEvents</c>), so a selected
        /// note drawn nowhere near the screen (a tuplet member selected whole by Shift+click)
        /// moves with the rest. A note tied to another carries it along; a tied partner that
        /// is itself selected is moved once, not twice. Chords keep their pitches, as before.
        /// Returns how many selected notes moved.</para>
        /// </summary>
        internal int TransposeSelectedNotes(int delta)
        {
            var notes = _selectedEvents.OfType<ZyNote>()
                .Distinct(ReferenceEqualityComparer.Instance).Cast<ZyNote>()
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();
            if (notes.Count == 0 || delta == 0) return 0;

            var arrowEdit = BeginEdit(
                delta > 0 ? "Transpose up a semitone" : "Transpose down a semitone",
                notes.Select(n => n.Channel).Distinct());

            var original = new Dictionary<ZyNote, int>(ReferenceEqualityComparer.Instance);
            foreach (var n in notes) original[n] = n.MidiNoteNum;

            var measures = GetMeasuresList();
            var composition = EditedComposition();
            var moved = new List<ZyNote>();
            foreach (var n in notes)
            {
                // Already carried by a tie from a selected partner moved before it.
                if (n.MidiNoteNum != original[n]) continue;
                int newPitch = Math.Clamp(original[n] + delta, VisiblePitchMin, VisiblePitchMax);
                if (newPitch == n.MidiNoteNum) continue;
                // D539 first amendment: with no key signature in force, a note moved up is
                // written sharp and one moved down flat; under a key signature the key spells it.
                var spelling = PitchLetterKeys.DirectionSpelling(
                    PitchLetterKeys.KeySignatureInForce(composition, measures, n.Channel, n.AbsoluteStartTime), delta);
                if (spelling is { } preferred) n.Accidental = preferred;
                n.MidiNoteNum = newPitch;
                n.AlteredByUser = true; // D141
                PropagatePitchToTiedNotes(n, newPitch);
                if (spelling is { } tiedPreferred && measures != null)
                {
                    foreach (var partner in NoteTies.Chain(n, NoteTies.OrderedNotesOnChannel(measures, n.Channel)))
                        if (!ReferenceEquals(partner, n) && partner.Accidental != tiedPreferred)
                            partner.Accidental = tiedPreferred;
                }
                moved.Add(n);
            }

            // The Notation redraws on a bar's announcement; a pitch changed in place makes
            // none of its own (his report 2026-11-28, row 0pr82).
            if (moved.Count > 0) AnnouncePitchChanges(moved, measures);
            // Each press stops the pitches the last one sounded and sounds the new
            // ones for a quarter note (his report 2026-11-12: they piled into a cluster).
            if (moved.Count > 0) PreviewNotesTimed(moved);
            // Redrawn from the data, the selection kept; tied notes that moved follow.
            RenderNotes();
            // Update open event properties dialog if showing one of the moved notes.
            // D452 second amendment: a window showing a group stays on it (the
            // redraw above has brought it up to date).
            if (_openEventDialog != null && _openEventDialog.IsVisible && !_dialogFollowsSelection)
            {
                var movedNote = _selectedEvents.OfType<ZyNote>().FirstOrDefault();
                if (movedNote != null)
                    _openEventDialog.UpdateEvent(movedNote);
            }
            // Records nothing when the presses ran into the ends of the keyboard and
            // moved no note.
            arrowEdit?.Commit();
            return moved.Count;
        }

        private void NoteRect_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Rectangle rect) return;
            if (rect.Tag is ZyChord chordHit)
            {
                ShowChordContextMenu(rect, chordHit, ChordToneAtPitch(chordHit, PitchOfRectangle(rect)), rect);
                e.Handled = true;
                return;
            }
            if (rect.Tag is not ZyNote note) return;
            ShowNoteContextMenu(rect, note);
            e.Handled = true;
        }

        /// <summary>
        /// The right-click menu on a note: Copy, Delete, Channel Properties, and Properties for a selected group. Opened
        /// by a right-click on the note's rectangle, and (D562) on its notehead in the Notation,
        /// <paramref name="target"/> then being the Notation's score.
        /// </summary>
        private void ShowNoteContextMenu(UIElement target, ZyNote note)
        {
            // If the clicked note is part of a multi-selection, the menu acts on the
            // entire selection. Otherwise it acts on just this note (and we treat the
            // single note as the "selection" for menu-item enable state).
            bool isPartOfMulti = _selectedEvents.Contains(note) && _selectedEvents.Count > 1;
            int targetCount = isPartOfMulti ? _selectedEvents.Count : 1;

            var menu = DarkContextMenu.Create();
            menu.PlacementTarget = target;

            var copyItem = new MenuItem { Header = isPartOfMulti ? $"Copy ({targetCount} events)" : "Copy" };
            copyItem.Click += (_, _) =>
            {
                // D384: a selected group is lifted into the copy box above it.
                if (isPartOfMulti) { BeginCopyBox(); return; }
                try { Clipboard.SetText(BuildNotePlainText(note)); }
                catch { }
            };
            menu.Items.Add(copyItem);

            var deleteItem = new MenuItem { Header = isPartOfMulti ? $"Delete ({targetCount} events)" : "Delete Note" };
            deleteItem.Click += (_, _) =>
            {
                // The vacated time takes the user's pick from the delete menu
                // (ruling D259). This gesture severs the deleted note's ties, so
                // only its own segment goes — unchanged from before the menu.
                var targets = isPartOfMulti
                    ? _selectedEvents.Where(x => x is not ZyArtifact).ToList()
                    : new List<ChannelEvent> { note };
                PromptDeleteWithFill(targets, breakTiesFirst: true,
                    isPartOfMulti ? $"Delete {targetCount} events" : "Delete note");
            };
            menu.Items.Add(deleteItem);

            // D460 third amendment (his order 2026-12-15: "Let's remove that from the right-click
            // menu"): one note's window opens on a double-click. A group's stays here (D452): a
            // double-click reaches one event only.
            if (isPartOfMulti) AddGroupPropertiesItem(menu, targetCount);

            AddMarkAndEmptyItems(menu, note);   // D141 sixth amendment, D584

            var channelPropsItem = new MenuItem { Header = "Channel Properties" };
            channelPropsItem.Click += (_, _) => OpenChannelPropertiesDialog(note.Channel);
            menu.Items.Add(channelPropsItem);

            menu.IsOpen = true;
        }

        /// <summary>
        /// The right-click menu on a chord's notehead (his report 2026-10-10: a plain
        /// note had one, a chord's notehead had nothing, the handler having looked only
        /// for note-tagged rectangles; a chord's noteheads are all tagged with the chord,
        /// ISS-159). It offers the chord what a note's menu offers a note, plus the one
        /// thing a chord has that a note has not, its tones: Copy, Delete Tone (the
        /// notehead pressed, D178), Delete Chord, Properties and Channel Properties. A
        /// chord that is part of a multi-selection acts on the whole selection, as a
        /// note does.
        /// </summary>
        // D562: also opened from a chord's notehead in the Notation — target the Notation's
        // score, tone the notehead right-clicked there, and no rectangle of the roll.
        private void ShowChordContextMenu(UIElement target, ZyChord chord, ZyNote? tone, Rectangle? rect)
        {
            bool isPartOfMulti = _selectedEvents.Contains(chord) && _selectedEvents.Count > 1;
            int targetCount = isPartOfMulti ? _selectedEvents.Count : 1;

            var menu = DarkContextMenu.Create();
            menu.PlacementTarget = target;

            // D381: the first entry. The note right-clicked becomes the one that moves.
            var editItem = new MenuItem
            {
                Header = "Edit Chord",
                IsEnabled = !isPartOfMulti && tone != null && !ReferenceEquals(_editChord, chord),
            };
            if (tone != null) editItem.Click += (_, _) => EnterChordEdit(rect, chord, tone);
            menu.Items.Add(editItem);

            var copyItem = new MenuItem { Header = isPartOfMulti ? $"Copy ({targetCount} events)" : "Copy Chord" };
            copyItem.Click += (_, _) =>
            {
                // D384: a selected group is lifted into the copy box above it.
                if (isPartOfMulti) { BeginCopyBox(); return; }
                try { Clipboard.SetText(BuildChordPlainText(chord)); }
                catch { }
            };
            menu.Items.Add(copyItem);

            if (!isPartOfMulti && tone != null && chord.Notes.Count > 1)
            {
                var toneItem = new MenuItem
                {
                    Header = $"Delete Tone {tone.GetNoteNameUnicode()}",
                    ToolTip = "Removes this one note from the chord; the chord stays."
                };
                toneItem.Click += (_, _) => DeleteChordTone(chord, tone);
                menu.Items.Add(toneItem);
            }

            // D353 (his order 2026-10-10): the chord collapses to its root note alone.
            if (!isPartOfMulti)
            {
                var rootItem = new MenuItem
                {
                    Header = "Reduce to Root",
                    ToolTip = "Replaces the chord with its root note alone."
                };
                rootItem.Click += (_, _) => ReduceChordToRoot(chord);
                menu.Items.Add(rootItem);
            }

            var deleteItem = new MenuItem { Header = isPartOfMulti ? $"Delete ({targetCount} events)" : "Delete Chord" };
            deleteItem.Click += (_, _) =>
            {
                // The vacated time takes the user's pick from the delete menu (D259). A
                // chord has no ties of its own; the notes of a mixed selection keep the
                // note menu's rule, which severs theirs.
                var targets = isPartOfMulti
                    ? _selectedEvents.Where(x => x is not ZyArtifact).ToList()
                    : new List<ChannelEvent> { chord };
                PromptDeleteWithFill(targets, breakTiesFirst: isPartOfMulti,
                    isPartOfMulti ? $"Delete {targetCount} events" : "Delete chord");
            };
            menu.Items.Add(deleteItem);

            var propsItem = new MenuItem
            {
                Header = isPartOfMulti ? $"Properties ({targetCount} events)" : "Properties",
                ToolTip = isPartOfMulti ? GroupPropertiesToolTip(targetCount) : null
            };
            propsItem.Click += (_, _) => { if (isPartOfMulti) TryOpenEventDialogForSelection(); else TryOpenEventDialog(chord); };
            menu.Items.Add(propsItem);

            AddMarkAndEmptyItems(menu, chord);   // D141 sixth amendment, D584

            var channelPropsItem = new MenuItem { Header = "Channel Properties" };
            channelPropsItem.Click += (_, _) => OpenChannelPropertiesDialog(chord.Channel);
            menu.Items.Add(channelPropsItem);

            menu.IsOpen = true;
        }

        /// <summary>
        /// D353 (his order 2026-10-10): "Reduce to Root" on a chord notehead's menu. The
        /// chord becomes ONE note, its root, in the chord's place: the root tone's own
        /// pitch (so an inverted chord's root keeps the octave it stood in), velocity
        /// and spelling, with the chord's start, length and channel. The note takes the
        /// chord's exact span, so nothing around it is touched; one undo scope; the
        /// note is selected in the chord's stead, which ends a chord session (D351).
        /// </summary>
        private void ReduceChordToRoot(ZyChord chord)
        {
            if (chord == null || chord.Notes.Count == 0) return;
            if (FindChannelBarForEvent(chord) == null) return;

            ZyNote rootTone = RootToneOf(chord, out bool rootKnown);
            var edit = BeginEdit("Reduce chord to root", chord.Channel);
            // D386: a tied chord is reduced whole, to one note tied as the chord was.
            chord = CollapseTiedChordChain(chord);
            var bar = FindChannelBarForEvent(chord);
            var measure = GetMeasuresList()?.FirstOrDefault(m => m.MeasureNumber == chord.MeasureNumber);
            if (bar == null || measure == null) { edit?.Abandon(); return; }

            var note = new ZyNote
            {
                MidiNoteNum = rootTone.MidiNoteNum,
                Velocity = rootTone.Velocity,
                Accidental = rootTone.Accidental,
                IsSpellingManual = rootTone.IsSpellingManual,
                Channel = chord.Channel,
                StartTime = chord.StartTime,
                AbsoluteStartTime = chord.AbsoluteStartTime,
                MetricChronons = chord.MetricChronons,
                MeasureNumber = measure.MeasureNumber,
                Composition = Composition,
                AlteredByUser = true
            };
            note.MetricLength = chord.MetricLength ?? note.GetMetricLengthSynced();

            _selectedEvents.Remove(chord);
            bar.RemoveEvent(chord);
            bar.AddEventDirect(note);
            try { SplitNoteAtBarLinesIfMetric(note); } catch { }   // D386

            RenderContent();
            edit?.Commit();

            var vm = GetPianoRollViewModel();
            if (vm != null)
                vm.StatusText = rootKnown
                    ? $"Chord reduced to its root, {note.GetNoteName()}."
                    : $"Chord reduced to its lowest note, {note.GetNoteName()} (it recorded no root).";
            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PianoRoll",
                    $"Chord reduced to root: ch{chord.Channel}, " +
                    $"[{string.Join(" ", chord.Notes.Select(n => n.MidiNoteNum).OrderBy(p => p))}] → {note.MidiNoteNum}" +
                    $"{(rootKnown ? "" : " (no root recorded; lowest tone taken)")}.");
            }
            catch { }

            SetSelectionAndRender(note);
        }

        /// <summary>
        /// The tone a chord stands on: the tone at the chord's recorded root pitch; failing
        /// that, the lowest tone of the root's pitch class (a root re-read after a tone
        /// moved); failing that, the bass, with <paramref name="rootKnown"/> false.
        /// </summary>
        private static ZyNote RootToneOf(ZyChord chord, out bool rootKnown)
        {
            var tones = chord.Notes.OrderBy(n => n.MidiNoteNum).ToList();
            rootKnown = true;
            if (chord.RootMidiNoteNum is int root)
            {
                var exact = tones.FirstOrDefault(n => n.MidiNoteNum == root);
                if (exact != null) return exact;
                var sameClass = tones.FirstOrDefault(n => ((n.MidiNoteNum - root) % 12 + 12) % 12 == 0);
                if (sameClass != null) return sameClass;
            }
            rootKnown = false;
            return tones[0];
        }

        /// <summary>
        /// D178: removes ONE tone from a committed chord. The chord itself stays, as an
        /// interval when two tones remain, and keeps behaving as one thing (grab a
        /// notehead, the remainder highlights and moves together). Removing the LAST
        /// tone deletes the chord event itself, since an empty chord would occupy its
        /// span invisibly, so its vacated span takes the user's pick from the delete
        /// menu (D259). Reached from the Delete key on a selected tone and from the
        /// notehead's right-click menu.
        /// </summary>
        private void DeleteChordTone(ZyChord chord, ZyNote tone)
        {
            if (chord.Notes.Count > 1)
            {
                var toneEdit = BeginEdit("Delete chord tone", chord.Channel);
                SeverChordToneTiesToNotes(chord, TieFlags.Both, tone);   // D445 first amendment
                if (chord.RemoveNote(tone))
                {
                    PropagateChordToTiedSegments(chord);   // D386
                    toneEdit?.Commit();
                    var toneVm = GetPianoRollViewModel();
                    if (toneVm != null)
                        toneVm.StatusText =
                            $"{tone.GetNoteName()} removed from the chord " +
                            $"({chord.Notes.Count} note{(chord.Notes.Count == 1 ? "" : "s")} remain).";
                    ClearSelection();
                    RenderContent();
                }
                else
                {
                    toneEdit?.Abandon();
                }
                return;
            }

            PromptDeleteWithFill(new List<ChannelEvent> { chord }, breakTiesFirst: false, "Delete chord");
        }

        /// <summary>The clipboard text for a chord: its tones, channel, offset and duration.</summary>
        private static string BuildChordPlainText(ZyChord chord)
        {
            var sb = new System.Text.StringBuilder();
            string tones = string.Join(" ", chord.Notes.OrderBy(n => n.MidiNoteNum).Select(n => n.GetNoteNameUnicode()));
            sb.AppendLine($"Chord: {tones} ({chord.Notes.Count} notes, root MIDI {chord.RootMidiNoteNum}, inversion {chord.Inversion})");
            sb.AppendLine($"Channel: {chord.Channel}");
            var startMetric = ChrononTime.ToMetricLength(chord.AbsoluteStartTime);
            sb.AppendLine($"Offset: {startMetric.GetUnicodeSymbol()} {startMetric.GetDescription()} ({chord.AbsoluteStartTime:N0} chronons)");
            if (chord.MetricChronons.HasValue)
            {
                var durMetric = ChrononTime.ToMetricLength(chord.MetricChronons.Value);
                sb.AppendLine($"Duration: {durMetric.GetUnicodeSymbol()} {durMetric.GetDescription()} ({chord.MetricChronons.Value:N0} chronons)");
            }
            return sb.ToString();
        }

        private void NonNoteRect_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Rectangle rect || rect.Tag is not ChannelEvent evt) return;
            ShowNonNoteContextMenu(rect, evt);
            e.Handled = true;
        }

        /// <summary>The right-click menu on a rest or an artifact; D562: also from its sign in the Notation.</summary>
        private void ShowNonNoteContextMenu(UIElement target, ChannelEvent evt, bool fromTheNotation = false)
        {
            bool isPartOfMulti = _selectedEvents.Contains(evt) && _selectedEvents.Count > 1;
            int targetCount = isPartOfMulti ? _selectedEvents.Count : 1;

            var menu = DarkContextMenu.Create();
            menu.PlacementTarget = target;

            // D460 third amendment: as on a note. In the Notation a double-click on a rest makes
            // it a note (C124), so a rest's Properties stays in the menu there.
            if (isPartOfMulti) AddGroupPropertiesItem(menu, targetCount);
            else if (fromTheNotation)
            {
                var propsItem = new MenuItem { Header = "Properties" };
                propsItem.Click += (_, _) => TryOpenEventDialog(evt);
                menu.Items.Add(propsItem);
            }

            // Deleting a rest routes through the delete menu like a note (ruling
            // D259). Existing artifacts are already artifacts, so no Delete entry
            // (unless the multi-selection contains deletable items).
            if (isPartOfMulti)
            {
                bool anyDeletable = _selectedEvents.Any(x => x is not ZyArtifact);
                if (anyDeletable)
                {
                    var deleteItem = new MenuItem { Header = $"Delete ({targetCount} events)" };
                    deleteItem.Click += (_, _) =>
                    {
                        PromptDeleteWithFill(
                            _selectedEvents.Where(x => x is not ZyArtifact).ToList(),
                            breakTiesFirst: true, $"Delete {targetCount} events");
                    };
                    menu.Items.Add(deleteItem);
                }
            }
            else if (evt is ZyRest rest)
            {
                var deleteItem = new MenuItem { Header = "Delete Rest" };
                deleteItem.Click += (_, _) =>
                {
                    PromptDeleteWithFill(new List<ChannelEvent> { rest },
                        breakTiesFirst: false, "Delete rest");
                };
                menu.Items.Add(deleteItem);
            }

            AddMarkAndEmptyItems(menu, evt);   // D141 sixth amendment, D584

            var channelPropsItem = new MenuItem { Header = "Channel Properties" };
            channelPropsItem.Click += (_, _) => OpenChannelPropertiesDialog(evt.Channel);
            menu.Items.Add(channelPropsItem);

            menu.IsOpen = true;
        }

        /// <summary>
        /// Removes <paramref name="evt"/> from its owning bar/workspace and inserts
        /// a <see cref="ZyArtifact"/> occupying exactly the same span and channel —
        /// the Fill with Artifacts choice of the delete menu (ruling D259), and the
        /// standing fill every internal removal (Write collisions, transfers) uses.
        /// Returns true if the event was found and replaced.
        /// </summary>
        private bool DeleteEventReplaceWithArtifact(ChannelEvent evt)
            => DeleteEventReplaceWithFill(evt, restFill: false);

        /// <summary>
        /// Rest counterpart (ruling D259): removes <paramref name="evt"/> and fills
        /// its span with a <see cref="ZyRest"/> instead. Tied chains and the
        /// a-metric spanning rule are handled the same way. Deleting a rest under
        /// rest fill would recreate what already stands, so it changes nothing.
        /// </summary>
        private bool DeleteEventReplaceWithRest(ChannelEvent evt)
            => evt is not ZyRest && DeleteEventReplaceWithFill(evt, restFill: true);

        private bool DeleteEventReplaceWithFill(ChannelEvent evt, bool restFill)
        {
            // A note tied across a bar line is one indivisible logical event split
            // into per-bar segments only for bar-local offset bookkeeping. Deleting
            // it must remove (and artifact) EVERY segment — otherwise the segments in
            // the other bars are orphaned and their span is left unfilled (they render
            // at display-width 0). Expand the clicked segment to its full tied chain.
            if (evt is ZyNote tied && (HasTie(tied, TieFlags.Left) || HasTie(tied, TieFlags.Right)))
            {
                var ordered = EnumerateChannelNotes(tied.Channel)
                    .Where(n => n.MetricChronons is > 0)
                    .OrderBy(n => n.AbsoluteStartTime)
                    .ThenBy(n => n.EventId)
                    .ToList();
                var chain = CollectTiedChain(tied, ordered);
                if (chain.Count > 1)
                {
                    // A-metric channel: the note's bar-line split is offset bookkeeping,
                    // not a real tie — replace the whole chain with ONE fill spanning the
                    // bar line (a-metric events float uncut across the guides), not one
                    // per bar. Metric: one fill event per vacated bar segment.
                    if (GetPianoRollViewModel()?.IsActiveAssetAmetric == true)
                        return DeleteTiedChainAsSpanningFill(chain, restFill);

                    bool any = false;
                    foreach (var seg in chain)
                        any |= RemoveSingleEventReplaceWithFill(seg, restFill);
                    return any;
                }
            }

            // D386: a tied chord is deleted whole, as a tied note is.
            if (evt is ZyChord tiedChord && tiedChord.Tie != TieFlags.None)
            {
                bool anyChord = false;
                foreach (var seg in CollectTiedChordChain(tiedChord))
                    anyChord |= RemoveSingleEventReplaceWithFill(seg, restFill);
                return anyChord;
            }

            return RemoveSingleEventReplaceWithFill(evt, restFill);
        }

        /// <summary>
        /// Removes a single event and drops a same-span fill event — a
        /// <see cref="ZyRest"/> or a <see cref="ZyArtifact"/> — in its place (the
        /// project rule that vacated note/rest spans are back-filled, D107; which
        /// fill is the user's pick, D259). Does NOT follow tie chains —
        /// <see cref="DeleteEventReplaceWithFill"/> handles that.
        /// </summary>
        private bool RemoveSingleEventReplaceWithFill(ChannelEvent evt, bool restFill)
        {
            try
            {
                var vm = GetPianoRollViewModel();
                if (!restFill && vm != null && vm.IsInputMode && vm.InputWorkspace != null && evt is ZyNote note)
                {
                    // InputWorkspace.RemoveNote already inserts a replacement ZyArtifact.
                    return vm.InputWorkspace.RemoveNote(note);
                }
                if (restFill && vm != null && vm.IsInputMode && vm.InputWorkspace != null)
                {
                    // Input-mode rest fill: remove bare, then place the rest in the
                    // same bar (InputWorkspace.RemoveNote would insert an artifact).
                    foreach (var m in vm.InputWorkspace.Measures)
                    {
                        var wsBar = m.GetChannelBar(evt.Channel);
                        if (wsBar != null && wsBar.RemoveEvent(evt))
                        {
                            if (evt.MetricChronons is > 0)
                                wsBar.AddEvent(new ZyRest(evt.StartTime, evt.MetricChronons.Value, evt.Channel, EventSourceKind.Generated) // D141 seventh amendment: filler, not set by the user
                                {
                                    AbsoluteStartTime = evt.AbsoluteStartTime,
                                    MeasureNumber = evt.MeasureNumber
                                });
                            return true;
                        }
                    }
                    return false;
                }

                ChannelBar? bar = FindChannelBarForEvent(evt);
                if (bar == null) return false;
                if (!bar.RemoveEvent(evt)) return false;

                if (evt.MetricChronons.HasValue && evt.MetricChronons.Value > 0)
                {
                    ChannelEvent fill = restFill
                        ? new ZyRest(evt.StartTime, evt.MetricChronons.Value, evt.Channel, EventSourceKind.Generated) // D141 seventh amendment: filler, not set by the user
                        {
                            AbsoluteStartTime = evt.AbsoluteStartTime,
                            MeasureNumber = evt.MeasureNumber,
                            Composition = evt.Composition
                        }
                        : new ZyArtifact(evt.StartTime, evt.MetricChronons.Value, evt.Channel)
                        {
                            AbsoluteStartTime = evt.AbsoluteStartTime,
                            MeasureNumber = evt.MeasureNumber,
                            Composition = evt.Composition
                        };
                    bar.AddEvent(fill);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Deletes every segment of an a-metric tied chain and drops a SINGLE fill
        /// event — a <see cref="ZyRest"/> or a <see cref="ZyArtifact"/> — spanning
        /// the whole original note (head start → tail end), uncut across the bar
        /// guides — because an a-metric note floats across bar lines, deleting it
        /// leaves one fill, not one per bar.
        /// </summary>
        private bool DeleteTiedChainAsSpanningFill(List<ZyNote> chain, bool restFill)
        {
            if (chain.Count == 0) return false;
            var head = chain[0];
            var tail = chain[^1];
            ulong spanStart = head.AbsoluteStartTime;
            ulong spanEnd = tail.AbsoluteStartTime + (tail.MetricChronons ?? 0);
            if (spanEnd <= spanStart) return false;
            int channel = head.Channel;

            bool removedAny = false;
            foreach (var seg in chain)
                removedAny |= RemoveEventNoArtifact(seg);
            if (!removedAny) return false;

            AddSpanningFill(channel, spanStart, spanEnd - spanStart, restFill);
            return true;
        }

        /// <summary>Removes an event from its bar without dropping a replacement placeholder.</summary>
        private bool RemoveEventNoArtifact(ChannelEvent evt)
        {
            var vm = GetPianoRollViewModel();
            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
            {
                foreach (var m in vm.InputWorkspace.Measures)
                {
                    var bar = m.GetChannelBar(evt.Channel);
                    if (bar != null && bar.RemoveEvent(evt)) return true;
                }
                return false;
            }
            var cbar = FindChannelBarForEvent(evt);
            return cbar != null && cbar.RemoveEvent(evt);
        }

        /// <summary>
        /// Adds one fill event — a <see cref="ZyRest"/> or a <see cref="ZyArtifact"/>
        /// — of <paramref name="span"/> chronons in the bar that contains
        /// <paramref name="absStart"/>, via AddEventDirect so the placeholder may
        /// extend past that bar's right edge (a-metric float).
        /// </summary>
        private void AddSpanningFill(int channel, ulong absStart, ulong span, bool restFill)
        {
            var vm = GetPianoRollViewModel();
            IEnumerable<Measure> measures =
                (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
                    ? vm.InputWorkspace.Measures
                    : (Composition?.Measures ?? Enumerable.Empty<Measure>());

            foreach (var m in measures)
            {
                ulong mStart = m.StartTime;
                if (absStart >= mStart && absStart < mStart + m.Duration)
                {
                    var bar = m.GetChannelBar(channel);
                    // The annotation channel takes markers only (2026-11-24): this write goes
                    // round the bar's own refusal, so it must not reach it.
                    if (bar == null || bar is ChannelBar_Annotation) return;
                    ChannelEvent fill = restFill
                        ? new ZyRest(absStart - mStart, span, channel, EventSourceKind.Generated) // D141 seventh amendment: filler, not set by the user
                        {
                            AbsoluteStartTime = absStart,
                            MeasureNumber = m.MeasureNumber,
                            Composition = (vm != null && vm.IsInputMode) ? null : Composition
                        }
                        : new ZyArtifact(absStart - mStart, span, channel)
                        {
                            AbsoluteStartTime = absStart,
                            MeasureNumber = m.MeasureNumber,
                            Composition = (vm != null && vm.IsInputMode) ? null : Composition
                        };
                    bar.AddEventDirect(fill);
                    return;
                }
            }
        }

        // ── The delete menu (ruling D259) ──────────────────────────────────────

        /// <summary>
        /// The delete menu (ruling D259): every delete gesture funnels through it.
        /// The user picks how the vacated time is treated — spans filled with rests,
        /// spans filled with artifacts, or the gap closed by shifting every later
        /// event leftward. Dismissing the menu (a click elsewhere, Esc) deletes
        /// nothing. <paramref name="breakTiesFirst"/> carries each call site's
        /// existing tie handling: true severs the deleted note's ties so only its
        /// own segment goes (the right-click deletes), false follows the tied chain
        /// (the Delete key).
        /// </summary>
        private ContextMenu? PromptDeleteWithFill(List<ChannelEvent> targets, bool breakTiesFirst, string gestureName)
        {
            if (targets.Count == 0) return null;

            var menu = DarkContextMenu.Create();

            var restsItem = new MenuItem
            {
                Header = "Fill with Rests",
                ToolTip = "Deletes the selected events and fills their spans with rests."
            };
            restsItem.Click += (_, _) => ApplyDeleteWithFill(targets, breakTiesFirst, gestureName, restFill: true);
            menu.Items.Add(restsItem);

            var artifactsItem = new MenuItem
            {
                Header = "Fill with Artifacts",
                ToolTip = "Deletes the selected events and fills their spans with artifacts."
            };
            artifactsItem.Click += (_, _) => ApplyDeleteWithFill(targets, breakTiesFirst, gestureName, restFill: false);
            menu.Items.Add(artifactsItem);

            var closeItem = new MenuItem
            {
                Header = "Close the Gap",
                ToolTip = "Deletes the selected events, shifting later events leftward to close the gap."
            };
            closeItem.Click += (_, _) => ApplyDeleteCloseGap(targets, breakTiesFirst, gestureName);
            menu.Items.Add(closeItem);

            menu.PlacementTarget = this;
            menu.IsOpen = true;
            return menu;   // D562: the Notation's Delete key watches it close
        }

        /// <summary>
        /// Applies the two fill choices of the delete menu (ruling D259): removes
        /// each target and fills its span with rests or with artifacts. Deleting a
        /// rest under rest fill recreates what already stands, so it is skipped.
        /// </summary>
        private void ApplyDeleteWithFill(List<ChannelEvent> targets, bool breakTiesFirst, string gestureName, bool restFill)
        {
            var edit = BeginEdit(
                restFill ? $"{gestureName}, filling with rests" : $"{gestureName}, filling with artifacts",
                targets.Select(x => x.Channel));
            bool any = false;
            foreach (var evt in targets.ToList())
            {
                if (evt is ZyArtifact) continue;
                if (restFill && evt is ZyRest) continue;
                if (breakTiesFirst && evt is ZyNote zn) BreakTiesToNeighbors(zn);
                if (restFill ? DeleteEventReplaceWithRest(evt) : DeleteEventReplaceWithArtifact(evt))
                    any = true;
            }
            if (any)
            {
                edit?.Commit();
                ClearSelection();
                RenderContent();
                var vm = GetPianoRollViewModel();
                if (vm != null)
                    vm.StatusText = restFill
                        ? "Deleted; the vacated spans were filled with rests."
                        : "Deleted; the vacated spans were filled with artifacts.";
            }
            else edit?.Abandon();
        }

        /// <summary>
        /// The Close the Gap choice of the delete menu (ruling D259): removes the
        /// targets outright and shifts every later event on every in-scope channel
        /// leftward by the removed length, so the deleted time closes instead of
        /// being filled. In scope are ALL channels of the active surface; with a
        /// channel solo running (D183) only the soloed channels shift — his rule,
        /// so a solo lets voices move independently. A note or chord that was not
        /// deleted but sounds inside a deleted span blocks the whole operation
        /// (nothing changes and a message names the obstacle) — closing over it
        /// would crush material the user did not delete. Rests and artifacts inside
        /// the deleted spans are consumed, and every hole that remains afterwards —
        /// the vacated tail, and the spans themselves on channels with nothing to
        /// shift — is filled with artifacts (D107).
        /// </summary>
        private void ApplyDeleteCloseGap(List<ChannelEvent> targets, bool breakTiesFirst, string gestureName)
        {
            var measures = GetMeasuresList();
            if (measures == null || measures.Count == 0) return;

            // The removal set: the targets, with a tied note expanded to its whole
            // chain when the gesture follows chains. Nothing is mutated yet — tie
            // severing waits until the operation is validated and recording.
            var removal = new List<ChannelEvent>();
            var removalSet = new HashSet<ChannelEvent>();
            foreach (var t in targets)
            {
                if (t is ZyArtifact) continue;
                if (!breakTiesFirst && t is ZyNote tied
                    && (HasTie(tied, TieFlags.Left) || HasTie(tied, TieFlags.Right)))
                {
                    var ordered = EnumerateChannelNotes(tied.Channel)
                        .Where(n => n.MetricChronons is > 0)
                        .OrderBy(n => n.AbsoluteStartTime)
                        .ThenBy(n => n.EventId)
                        .ToList();
                    foreach (var seg in CollectTiedChain(tied, ordered))
                        if (removalSet.Add(seg)) removal.Add(seg);
                    continue;
                }
                if (!breakTiesFirst && t is ZyChord tiedChord && tiedChord.Tie != TieFlags.None)
                {
                    // D386: a tied chord goes whole, as a tied note does.
                    foreach (var seg in CollectTiedChordChain(tiedChord))
                        if (removalSet.Add(seg)) removal.Add(seg);
                    continue;
                }
                if (removalSet.Add(t)) removal.Add(t);
            }
            if (removal.Count == 0) return;
            // D386: a chord segment leaving on its own unties its neighbours from it.
            foreach (var removedChord in removal.OfType<ZyChord>().ToList()) SeverChordTies(removedChord);

            // The deleted time, as merged timeline slices.
            var slices = Services.Editing.GapClose.MergeSlices(removal
                .Where(x => (x.MetricChronons ?? 0UL) > 0)
                .Select(x => (x.AbsoluteStartTime, x.AbsoluteStartTime + x.MetricChronons!.Value)));
            if (slices.Count == 0) return;

            var scope = GetCloseGapScopeChannels(removal.Select(x => x.Channel));

            // Obstacles: a note or chord not being deleted that sounds inside a
            // deleted span.
            var obstacleChannels = new SortedSet<int>();
            int obstacleCount = 0;
            foreach (var m in measures)
            {
                foreach (int ch in scope)
                {
                    var bar = m.GetChannelBar(ch);
                    if (bar == null) continue;
                    foreach (var evt in bar.Events)
                    {
                        if (removalSet.Contains(evt)) continue;
                        if (evt is not ZyNote && evt is not ZyChord) continue;
                        ulong s = evt.AbsoluteStartTime;
                        ulong e = s + (evt.MetricChronons ?? 0UL);
                        if (Services.Editing.GapClose.OverlapsAny(s, e, slices))
                        {
                            obstacleChannels.Add(ch);
                            obstacleCount++;
                        }
                    }
                }
            }
            if (obstacleCount > 0)
            {
                string channelNames = string.Join(", ", obstacleChannels.Select(ch =>
                    Composition?.GetChannelMetadata(ch)?.Name is string nm && !string.IsNullOrEmpty(nm)
                        ? nm : $"channel {ch}"));
                MessageBoxLite.Show(
                    $"The gap cannot be closed: {obstacleCount} note(s) or chord(s) on {channelNames} " +
                    "sound inside the deleted span(s) and were not deleted. Closing would write over them. " +
                    "Nothing has been changed.",
                    "Close the Gap refused",
                    Window.GetWindow(this));
                return;
            }

            // Where each in-scope channel ends before anything moves — the hole
            // pass at the end fills back to here (D107).
            var oldEnd = new Dictionary<int, ulong>();
            foreach (var m in measures)
            {
                foreach (int ch in scope)
                {
                    var bar = m.GetChannelBar(ch);
                    if (bar == null) continue;
                    foreach (var evt in bar.Events)
                    {
                        ulong e = evt.AbsoluteStartTime + (evt.MetricChronons ?? 0UL);
                        if (!oldEnd.TryGetValue(ch, out var cur) || e > cur) oldEnd[ch] = e;
                    }
                }
            }

            var edit = BeginEdit($"{gestureName}, closing the gap", scope);

            bool removedAny = false;
            foreach (var evt in removal)
            {
                if (breakTiesFirst && evt is ZyNote zn) BreakTiesToNeighbors(zn);
                removedAny |= RemoveEventNoArtifact(evt);
            }
            if (!removedAny)
            {
                edit?.Abandon();
                return;
            }

            // Filler standing inside a deleted span is consumed whole; any part of
            // it outside the span is re-filled by the hole pass below.
            var fillerToRemove = new List<ChannelEvent>();
            foreach (var m in measures)
            {
                foreach (int ch in scope)
                {
                    var bar = m.GetChannelBar(ch);
                    if (bar == null) continue;
                    foreach (var evt in bar.Events)
                    {
                        if (evt is not ZyRest && evt is not ZyArtifact) continue;
                        ulong s = evt.AbsoluteStartTime;
                        ulong e = s + (evt.MetricChronons ?? 0UL);
                        if (Services.Editing.GapClose.OverlapsAny(s, e, slices))
                            fillerToRemove.Add(evt);
                    }
                }
            }
            foreach (var f in fillerToRemove) RemoveEventNoArtifact(f);

            // The shift, leftmost first so no move lands on an event that has not
            // moved out of the way yet.
            var toShift = new List<ChannelEvent>();
            foreach (var m in measures)
            {
                foreach (int ch in scope)
                {
                    var bar = m.GetChannelBar(ch);
                    if (bar == null) continue;
                    foreach (var evt in bar.Events)
                        if (Services.Editing.GapClose.ShiftAmountAt(evt.AbsoluteStartTime, slices) > 0)
                            toShift.Add(evt);
                }
            }
            toShift.Sort((a, b) => a.AbsoluteStartTime.CompareTo(b.AbsoluteStartTime));
            foreach (var evt in toShift)
            {
                ulong shift = Services.Editing.GapClose.ShiftAmountAt(evt.AbsoluteStartTime, slices);
                RelocateEventToChronon(evt, evt.AbsoluteStartTime - shift,
                    backfillOrigin: false, markAlteredByUser: false);
            }

            // The hole pass (D107): fill what remains unoccupied from the first
            // deleted span to each channel's former end — the vacated tail, the
            // uncovered parts of consumed filler, and the spans themselves on
            // channels with nothing to shift.
            bool ametric = GetPianoRollViewModel()?.IsActiveAssetAmetric == true;
            ulong fillFrom = slices[0].Start;
            foreach (int ch in scope)
            {
                if (!oldEnd.TryGetValue(ch, out var chEnd) || chEnd <= fillFrom) continue;
                foreach (var (hs, he) in ComputeHolesInSpan(ch, fillFrom, chEnd))
                {
                    if (ametric) AddSpanningFill(ch, hs, he - hs, restFill: false);
                    else FillSpanWithArtifacts(ch, hs, he);
                }
            }

            edit?.Commit();
            ClearSelection();
            RenderContent();
            var statusVm = GetPianoRollViewModel();
            if (statusVm != null)
                statusVm.StatusText =
                    $"Deleted {removal.Count} event(s); the gap was closed across {scope.Count} channel(s).";
        }

        /// <summary>
        /// The channels a Close the Gap delete shifts (ruling D259): every channel
        /// of the active surface by default; with a channel solo running (D183)
        /// only the soloed channels — plus the deleted events' own channels, which
        /// always shift. Solo is a composition-mode concept; asset/input workspaces
        /// always take every channel.
        /// </summary>
        private HashSet<int> GetCloseGapScopeChannels(IEnumerable<int> targetChannels)
        {
            var scope = new HashSet<int>(targetChannels);
            var vm = GetPianoRollViewModel();
            bool workspaceSurface = vm?.IsAssetMode == true || vm?.IsInputMode == true;
            if (!workspaceSurface && Composition != null)
            {
                var solo = Composition.SoloedChannelIndices();
                if (solo.Count > 0)
                {
                    foreach (var ch in solo) scope.Add(ch);
                    return scope;
                }
            }
            var measures = GetMeasuresList();
            if (measures != null)
                foreach (var m in measures)
                    for (int ch = 0; ch < m.ChannelCount; ch++)
                        scope.Add(ch);
            return scope;
        }

        /// <summary>
        /// Enumerates the <see cref="ZyNote"/>s on a channel from the active source
        /// (asset workspace or composition), unordered.
        /// </summary>
        private IEnumerable<ZyNote> EnumerateChannelNotes(int channel)
        {
            var vm = GetPianoRollViewModel();
            IEnumerable<Measure> measures =
                (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
                    ? vm.InputWorkspace.Measures
                    : (Composition?.Measures ?? Enumerable.Empty<Measure>());

            foreach (var m in measures)
            {
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var e in bar.Events.ToList())
                    if (e is ZyNote zn) yield return zn;
            }
        }

        /// <summary>
        /// Collects every segment of the tied chain that <paramref name="note"/>
        /// belongs to, in order. Walks left to the chain head (via reciprocal
        /// Right/Left ties + same pitch + contiguity), then right to the tail —
        /// the same adjacency the piano-roll merge uses to render the chain as one
        /// visual note. Returns just <paramref name="note"/> when it isn't tied.
        /// </summary>
        // The walk lives in Services/Editing/NoteTies since D431 second amendment
        // (2026-11-03), so the keypad's tie keys read the same chain the lane does.
        private static List<ZyNote> CollectTiedChain(ZyNote note, IReadOnlyList<ZyNote> ordered)
            => Zylafaun.Services.Editing.NoteTies.Chain(note, ordered);

        private void OpenChannelPropertiesDialog(int channelIndex)
        {
            try
            {
                var metadata = Composition?.GetChannelMetadata(channelIndex);
                var dlg = new ChannelPropertiesDialog(channelIndex, metadata, Composition,
                    Services.Midi.MidiInstrumentSettings.Load()) { Owner = Window.GetWindow(this) };
                dlg.Show();
            }
            catch { }
        }

        /// <summary>Alt-Click on a note = channel selection. Enters channel-marker mode for the
        /// note's channel (which dims every other channel via <see cref="MarkerFocusChannel"/>),
        /// opens the Channel Properties dialog, and opens the keypad — already switched to the
        /// MARKERS palette — near the click point.</summary>
        // Takes any sounding event, not only a ZyNote: a chord's noteheads are tagged
        // with the chord (ISS-159) and Alt-clicking one selects its channel just the same.
        private void EnterChannelSelectionFromEvent(ChannelEvent soundingEvent, MouseButtonEventArgs e)
        {
            var clickScreen = PointToScreen(e.GetPosition(this));
            GetPianoRollViewModel()?.EnterChannelMarkerMode(soundingEvent.Channel);
            OpenChannelPropertiesDialog(soundingEvent.Channel);
            FindAncestor<PianoRollView>(this)?.OpenKeypadNearScreenPoint(clickScreen);
        }

        /// <summary>True when channel-marker mode is active and its target channel lives in THIS
        /// lane. A lane can host several channels, so membership — not just the first index —
        /// decides (the old first-index test silently swallowed placement clicks whenever the
        /// selected channel was not the lane's first).</summary>
        private bool IsMarkerTargetLane(PianoRollViewModel? vm) =>
            vm != null && vm.CurrentMarkerMode == MarkerMode.Channel
            && ChannelIndices != null && ChannelIndices.Contains(vm.MarkerTargetChannel);

        /// <summary>Place the armed marker at the click position: chronon from pixel,
        /// render-consistent (pxPerChronon = PixelsPerUnit / CHRONONS_PER_QUARTER_NOTE), snapped
        /// to the grid division. The VM stores it into whichever document is active; no
        /// InputWorkspace requirement. Always targets the SELECTED channel, not the lane's first.</summary>
        private void PlaceChannelMarkerAtPoint(Point posInNotesCanvas, PianoRollViewModel vm)
        {
            double pxPerChronon = GetPixelsPerChronon();
            ulong raw = pxPerChronon > 0 ? (ulong)Math.Max(0.0, posInNotesCanvas.X / pxPerChronon) : 0UL;
            int g = vm.SnapToGridDivision > 0 ? vm.SnapToGridDivision : 16;
            ulong gridSize = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)Math.Max(1, g);
            ulong snapped = gridSize > 0 ? (raw / gridSize) * gridSize : raw;
            vm.PlaceChannelMarkerAt(vm.MarkerTargetChannel, snapped);
        }

        private static Cursor? _markerPlacementCursor;

        /// <summary>Crosshair mouse cursor in the marker cyan (0x1DDDE0 — the same colour the roll
        /// cursor turns in marker mode), shown over the selected channel's lane while a marker is
        /// ready to place. Built once; falls back to the standard crosshair if building fails.</summary>
        private static Cursor MarkerPlacementCursor
        {
            get
            {
                if (_markerPlacementCursor == null)
                {
                    try { _markerPlacementCursor = BuildCrossCursor(Color.FromRgb(0x1D, 0xDD, 0xE0)); }
                    catch { _markerPlacementCursor = Cursors.Cross; }
                }
                return _markerPlacementCursor;
            }
        }

        private static Cursor BuildCrossCursor(Color color)
        {
            const int size = 32;
            const int hot = 16;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var pen = new Pen(new SolidColorBrush(color), 2.0);
                dc.DrawLine(pen, new Point(hot, 3), new Point(hot, size - 3));
                dc.DrawLine(pen, new Point(3, hot), new Point(size - 3, hot));
            }
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(visual);
            return CrosshairCursors.FromPicture(bmp, hot);
        }

        private int _markerFocusChannel = -1;

        /// <summary>The channel currently selected for marker work, or -1 for none. While a
        /// channel is selected, every event rect belonging to a DIFFERENT channel is dimmed so
        /// the selected channel stands out. Set by PianoRollView when marker mode changes.</summary>
        public int MarkerFocusChannel
        {
            get => _markerFocusChannel;
            set
            {
                // No equality short-circuit: the dim is computed from the view model, so
                // this setter is a request to recalculate, not the value being applied.
                _markerFocusChannel = value;
                ApplyMarkerFocusDim();
            }
        }

        /// <summary>
        /// The channel the dim is actually applied for, which is READ FROM THE VIEW MODEL
        /// and not from the pushed <see cref="MarkerFocusChannel"/> copy.
        ///
        /// The pushed copy is why the stuck dim kept coming back (his report 2026-08-08:
        /// "the notes of all but the Soprano Channel are dulled out ... we had this
        /// problem before, and it wasn't solved or it came back"). PianoRollView pushed
        /// the value into every lane it could FIND when marker mode changed, so any lane
        /// it did not reach at that instant — one inside a closed channel set, one built
        /// afterwards — kept a dim for a mode that had already ended, and nothing would
        /// ever fire again to clear it. Each earlier repair closed one route out of
        /// marker mode; the next route reopened the defect.
        ///
        /// Reading the mode instead of storing it removes the class of defect: the dim
        /// cannot outlive marker mode, because there is no second copy of the mode to go
        /// stale. The pushed setter is kept, but only to trigger this recalculation.
        /// </summary>
        private int EffectiveMarkerFocusChannel()
        {
            var vm = GetPianoRollViewModel();
            if (vm == null) return _markerFocusChannel;
            return vm.CurrentMarkerMode == MarkerMode.Channel ? vm.MarkerTargetChannel : -1;
        }

        /// <summary>Post-pass over the rendered event rects: dim events outside the focus
        /// channel, restore normal opacity otherwise (notes 1.0, rests/artifacts 0.90). Runs
        /// after every render so the dim survives redraws while a channel is selected.
        /// <para>A SELECTED event is never dimmed, whatever channel it is in. Selection is
        /// the user's own act and its white is what reports it; dimming a selected note to
        /// 0.18 turned that white grey, which is what he saw ("the selection/highlight
        /// color was changed from white to grey") — the highlight had not changed at all.</para></summary>
        private void ApplyMarkerFocusDim()
        {
            if (NotesCanvas == null) return;
            int focus = EffectiveMarkerFocusChannel();

            // His report 2026-12-07: "the visual muting of channels when another channel is
            // soloed often disappears, even though it continues to sound in muted mode." This
            // pass runs after every full draw and set every event back to full strength,
            // wiping the solo's faint drawing (D183) that RenderNotes had just applied; a
            // solo click redraws by RenderNotes alone, so the faint voices showed until the
            // next full draw — during playback, the next scroll past what the lane had built.
            // A voice outside a running solo now keeps its faint strength here too.
            var vm = GetPianoRollViewModel();
            bool workspace = vm != null && vm.IsInputMode && vm.InputWorkspace != null;
            var soloed = workspace || Composition == null ? null : Composition.SoloedChannelIndices();
            bool soloRunning = soloed != null && soloed.Count > 0;
            bool Faint(int channel) => soloRunning && !soloed!.Contains(channel);

            foreach (var child in NotesCanvas.Children)
            {
                // A map shape (OverviewMode) is one channel's, tagged with the channel.
                if (child is System.Windows.Shapes.Path mapShape && mapShape.Tag is int mapChannel)
                {
                    double mapNormal = Faint(mapChannel) ? UnsoloedChannelOpacity : 1.0;
                    mapShape.Opacity = focus < 0 || mapChannel == focus ? mapNormal : 0.18;
                    continue;
                }
                if (child is not Rectangle r || r.Tag is not ChannelEvent evt) continue;
                double normal = Faint(evt.Channel) ? UnsoloedChannelOpacity
                    : (evt is ZyRest || evt is ZyArtifact) ? 0.90 : 1.0;
                bool full = focus < 0 || evt.Channel == focus || _selectedEvents.Contains(evt);
                r.Opacity = full ? normal : 0.18;
            }
        }

        private static string BuildNotePlainText(ZyNote note)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Note: {note.GetNoteNameUnicode()} (MIDI {note.MidiNoteNum})");
            sb.AppendLine($"Channel: {note.Channel}");
            sb.AppendLine($"Velocity: {note.Velocity}");
            var startMetric = ChrononTime.ToMetricLength(note.AbsoluteStartTime);
            sb.AppendLine($"Offset: {startMetric.GetUnicodeSymbol()} {startMetric.GetDescription()} ({note.AbsoluteStartTime:N0} chronons)");
            if (note.MetricChronons.HasValue)
            {
                var durMetric = ChrononTime.ToMetricLength(note.MetricChronons.Value);
                sb.AppendLine($"Duration: {durMetric.GetUnicodeSymbol()} {durMetric.GetDescription()} ({note.MetricChronons.Value:N0} chronons)");
            }
            return sb.ToString();
        }

        private void TryOpenEventDialog(ChannelEvent evt) => OpenEventDialog(evt, null);

        /// <summary>"Properties (N events)" on a menu opened on one of several selected events (D452).</summary>
        private void AddGroupPropertiesItem(ContextMenu menu, int count)
        {
            var item = new MenuItem { Header = $"Properties ({count} events)", ToolTip = GroupPropertiesToolTip(count) };
            item.Click += (_, _) => TryOpenEventDialogForSelection();
            menu.Items.Add(item);
        }

        /// <summary>
        /// D452 (his order 2026-11-06): the right-click menu's Properties, with several events
        /// selected, opens the Event Data window on all of them, its Type list changing every
        /// one. The selected events in channel and time order.
        /// </summary>
        private void TryOpenEventDialogForSelection()
        {
            var group = _selectedEvents
                .OrderBy(e => e.Channel).ThenBy(e => e.AbsoluteStartTime)
                .ToList();
            if (group.Count == 0) return;
            OpenEventDialog(group[0], group);
        }

        /// <summary>Points the open Event Data window at one event, or at a group when <paramref name="group"/> is given (D452).</summary>
        private void PointEventDialogAt(ChannelEvent evt, List<ChannelEvent>? group)
        {
            if (_openEventDialog == null) return;
            _dialogGroup = group;
            _dialogEvent = group == null ? evt : null;
            _dialogEventChannel = evt.Channel;
            _dialogFollowsSelection = group != null;
            _dialogGroupSignature = group != null ? GroupSignature(group) : null;
            if (group == null) _openEventDialog.UpdateEvent(evt);
            else _openEventDialog.ShowGroup(group);
        }

        /// <summary>
        /// D452 second amendment (his order 2026-11-06: "the window should continue to show
        /// the group until the user deselects the group one way or another"). While the
        /// Event Data window shows a group, it shows whatever is selected: called after every
        /// change to the selection (<see cref="ClearSelection"/>) and every redraw of the notes
        /// (<see cref="RenderNotes"/>), so an edit that leaves the group selected — the arrow
        /// keys, a kind change, a drag — leaves the window on the group, brought up to date
        /// with the channels and measures the events now stand in. Once the group is
        /// deselected, the window shows one event when one is selected, and nothing when
        /// nothing is. Selected events no longer in the piece are not counted. A window
        /// showing one event is not touched here (D452 first amendment, choice (c)).
        /// </summary>
        private void ReconcileEventDialogWithSelection()
        {
            if (!_dialogFollowsSelection || _openEventDialog == null) return;
            var now = SelectedEventsInOrder()
                .Where(e => e.OwningBar is { } bar && bar.Events.Contains(e))
                .ToList();
            if (now.Count > 1)
            {
                bool same = _dialogGroup != null && _dialogGroup.Count == now.Count
                    && _dialogGroup.Zip(now).All(p => ReferenceEquals(p.First, p.Second))
                    && GroupSignature(now) == _dialogGroupSignature;
                if (!same) PointEventDialogAt(now[0], now);
            }
            else if (now.Count == 1)
            {
                PointEventDialogAt(now[0], null);
            }
            else
            {
                ShowNoEventInDialog();
            }
        }

        /// <summary>
        /// D452 second and third amendments (the third his order 2026-11-06: "the event
        /// data dialog should clear when a selection is removed"): the open Event Data window
        /// shows no event, and shows the next event or group selected. Called when the
        /// selection is removed — whether the window showed a group or one event.
        /// </summary>
        private void ShowNoEventInDialog()
        {
            if (_openEventDialog == null) return;
            _dialogFollowsSelection = true;
            if (_dialogGroup == null && _dialogEvent == null
                && _openEventDialog.CurrentEvent == null && _openEventDialog.CurrentGroup == null) return;
            _dialogGroup = null;
            _dialogEvent = null;
            _dialogGroupSignature = null;
            _openEventDialog.ShowNothing();
        }

        /// <summary>True while an undo or a redo puts the lane back in step (AfterUndoRestore): not the user removing a selection.</summary>
        private bool _restoringAfterUndo;

        /// <summary>What the group view shows of each member that an edit can change: its kind, channel and measure.</summary>
        private static string GroupSignature(IEnumerable<ChannelEvent> group)
            => string.Join(",", group.Select(e => $"{e.GetType().Name}:{e.Channel}:{e.MeasureNumber}"));

        private void OpenEventDialog(ChannelEvent evt, List<ChannelEvent>? group)
        {
            try
            {
                if (_openEventDialog != null)
                {
                    if (MinimizedDialogManager.TryRestore(_openEventDialog))
                    {
                        _openEventDialog.Owner = Window.GetWindow(this);
                    }

                    if (_openEventDialog.IsVisible)
                    {
                        _openEventDialog.Owner = Window.GetWindow(this);
                        _openEventDialog.Activate();
                    }

                    _openEventDialog.ShowTabLastChosen();   // D138 second amendment
                    PointEventDialogAt(evt, group);

                    if (_openEventDialog.IsVisible)
                        return;
                }

                var dlg = new EventPropertiesDialog(evt) { Owner = Window.GetWindow(this) };
                dlg.FindNeighborNote = BuildNeighborFinder();
                dlg.ChannelNameOf = ch => Composition?.GetChannelMetadata(ch)?.Name;   // D553
                dlg.FindChordToneNeighbor = (note, direction) =>   // D445 first amendment
                    Zylafaun.Services.Editing.NoteTies.ChordNeighbor(note,
                        ChordsOnChannel(note.Channel).OrderBy(c => c.AbsoluteStartTime).ToList(),
                        direction > 0 ? TieFlags.Right : TieFlags.Left)?.Tone;
                // Show & edit the effective velocity (D104: note data) so the dialog
                // agrees with the velocity lane and playback. Setting writes the base
                // Velocity such that Velocity + SemiologicalOffset lands on the typed
                // value, keeping the interpreter's term its own.
                dlg.IsAmetricEvent = IsAmetricEventContext(evt);
                dlg.EffectiveVelocityProvider = EffectiveVelocity;
                dlg.EffectiveVelocitySetter = (n, v) =>
                    n.Velocity = Math.Clamp(v, 0, 127) - (n.SemiologicalOffset ?? 0);
                dlg.NavigationRequested += OnEventDialogNavigationRequested;
                dlg.EventPropertyChanged += (_, _) => RenderContent();
                dlg.KindChangeRequested += OnEventDialogKindChangeRequested;
                dlg.RestInsertRequested += OnRestInsertRequested;
                dlg.RestConsumeRequested += OnRestConsumeRequested;
                dlg.EditBeginning += OnEventDialogEditBeginning;
                dlg.EditEnded += OnEventDialogEditEnded;
                dlg.Closed += (_, _) =>
                {
                    if (ReferenceEquals(_openEventDialog, dlg))
                        _openEventDialog = null;
                    _dialogEdit?.Abandon();
                    _dialogEdit = null;
                    _dialogEvent = null;
                    _dialogGroup = null;
                    _dialogKindChanges = null;
                    _dialogFollowsSelection = false;
                    _dialogGroupSignature = null;
                };
                _openEventDialog = dlg;
                PointEventDialogAt(evt, group);
                dlg.Show();
            }
            catch { }
        }

        /// <summary>
        /// Builds the delegate the Event Data dialog uses to find a note's TIE PARTNER in
        /// a direction (+1 forward, -1 backward): the note on the SAME channel, at the
        /// SAME pitch, that begins exactly where this one ends, or ends exactly where
        /// this one begins. Queries the live note source on each call so it stays right
        /// after structural edits (consume, split, convert, insert). Null when there is
        /// no such note.
        ///
        /// <para>Until 2026-10-11 this took the next note in a list of EVERY channel's
        /// notes and gave up unless that one happened to match, so a partner with any
        /// other note between them in the list — another channel's note at the same
        /// moment was enough — went unfound. Unchecking a tie then cleared this note's
        /// flag and left the partner still marked tied, with nothing to be tied to (his
        /// report that day).</para>
        /// </summary>
        private Func<ZyNote, int, ZyNote?>? BuildNeighborFinder()
        {
            return (note, direction) =>
            {
                var vm = GetPianoRollViewModel();
                IEnumerable<ZyNote>? noteSource = null;
                if (vm != null && vm.IsAssetMode && vm.AssetWorkspace != null)
                    noteSource = vm.AssetWorkspace.GetAllNotes();
                else if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
                    noteSource = vm.InputWorkspace.GetAllNotes();
                else if (Composition != null)
                {
                    noteSource = Composition.Measures
                        .SelectMany(m => m.GetAllEvents())
                        .OfType<ZyNote>();
                }

                if (noteSource == null) return null;

                ulong start = note.AbsoluteStartTime;
                ulong end = start + (note.MetricChronons ?? 0UL);
                return noteSource.FirstOrDefault(n =>
                    !ReferenceEquals(n, note)
                    && !n.Equals(note)
                    && n.Channel == note.Channel
                    && n.MidiNoteNum == note.MidiNoteNum
                    && n.MetricChronons is > 0
                    && (direction > 0
                        ? n.AbsoluteStartTime == end
                        : n.AbsoluteStartTime + n.MetricChronons!.Value == start));
            };
        }

        private void OnEventDialogNavigationRequested(object? sender, int direction)
        {
            if (_selectedEvents.Count == 0) return;
            var current = _selectedEvents.OrderBy(e => e.AbsoluteStartTime).First();
            var next = direction > 0 ? current.NextEvent() : current.PreviousEvent();
            if (next == null) return;

            SetSelectionAndRender(next);
        }

        /// <summary>
        /// The Event Data window's Type list (D452): the kind picked is asked of the one event
        /// it shows or of the whole group it shows. The change is made by
        /// <see cref="ChangeEventKinds"/>; the window is then pointed at what stands — the new
        /// event, or the old one when it was left as it was (which puts the list back), or the
        /// group as it now stands.
        /// </summary>
        private void OnEventDialogKindChangeRequested(object? sender, (IReadOnlyList<ChannelEvent> Events, EventKind Target) request)
        {
            try
            {
                bool wasGroup = _dialogGroup != null;
                var shownBefore = request.Events.Count > 0 ? request.Events[0] : null;
                var result = ChangeEventKinds(request.Events, request.Target);
                if (_openEventDialog == null || shownBefore == null) return;

                if (wasGroup)
                {
                    var now = SelectedEventsInOrder();
                    if (now.Count > 0) PointEventDialogAt(now[0], now);
                }
                else
                {
                    var made = result?.Changed.FirstOrDefault(c => ReferenceEquals(c.Old, shownBefore)).New;
                    PointEventDialogAt(made ?? shownBefore, null);
                }
                // Kept so an undo or a redo can find the other side (RefindForEventDialog).
                if (result != null && result.Changed.Count > 0)
                    _dialogKindChanges = result.Changed.ToList();
            }
            catch { }
        }

        /// <summary>
        /// The event standing now for <paramref name="e"/> after an undo or a redo: itself
        /// restored, or — when the restore took it away and it was one side of the last kind
        /// change made from the window — the other side (D452). Null when neither stands.
        /// </summary>
        private ChannelEvent? RefindForEventDialog(ChannelEvent e)
        {
            var same = FindSameEvent(e.Channel, e);
            if (same != null || _dialogKindChanges == null) return same;
            foreach (var (old, made) in _dialogKindChanges)
            {
                if (made.Equals(e)) return FindSameEvent(old.Channel, old);
                if (old.Equals(e)) return FindSameEvent(made.Channel, made);
            }
            return null;
        }

        /// <summary>The tooltip of the right-click menu's Properties with several events selected (D452).</summary>
        private static string GroupPropertiesToolTip(int count) =>
            $"Opens the Event Data window on all {count} events selected in the piano roll, not only the one under the pointer. "
            + "Its Type list then changes every one of them: a note or a chord becomes a rest or an artifact of the same length, "
            + "a note tied over bar lines whole. A rest or an artifact becomes a note at the pitch of the note before it on its "
            + "channel; with no note before it, at the pitch of the first note after it; with no note on the channel, at middle C. "
            + "Each change is one Ctrl+Z step.";

        private List<ChannelEvent> SelectedEventsInOrder()
            => _selectedEvents.OrderBy(e => e.Channel).ThenBy(e => e.AbsoluteStartTime).ToList();

        /// <summary>
        /// D452 (his order 2026-11-06): changes <paramref name="events"/> to
        /// <paramref name="target"/> by <see cref="EventKindChange.Change"/> — notes and
        /// chords to rests or artifacts of their own spans, a held note whole; rests and
        /// artifacts to notes at the pitch of the note before them on their channel, else of
        /// the first note after them, else middle C (D452 fourth amendment) — as ONE undo step
        /// over the channels touched.
        /// The selection becomes what now stands where the events stood (the new events and
        /// the ones left as they were, with any other parts of a held note that went whole);
        /// the status line and the Inspector say how many changed and how many were left.
        /// Null when the lane has no material.
        /// </summary>
        internal EventKindChangeResult? ChangeEventKinds(IReadOnlyList<ChannelEvent> events, EventKind target)
        {
            var measures = GetMeasuresList();
            if (measures == null || events.Count == 0) return null;

            var edit = BeginEdit(events.Count == 1
                    ? $"Change to {EventKindChange.Singular(target)}"
                    : $"Change {events.Count} events to {EventKindChange.Plural(target)}",
                EventKindChange.ChannelsOf(events));
            var result = EventKindChange.Change(measures, events, target);

            foreach (var (_, made) in result.Changed)
            {
                if (made is ZyNote placed)
                {
                    try { SplitNoteAtBarLinesIfMetric(placed); } catch { }
                }
            }

            var replaced = new HashSet<ChannelEvent>(result.Changed.Select(c => c.Old), ReferenceEqualityComparer.Instance);
            var selection = events.Where(e => !replaced.Contains(e))
                .Concat(result.Changed.Select(c => c.New))
                .ToList();
            ExitChordEdit();   // D381
            SetSelectedChordTone(null);
            _selectedRects.Clear();
            _selectedEvents.Clear();
            foreach (var e in selection) _selectedEvents.Add(e);

            var vm = GetPianoRollViewModel();
            if (vm != null)
            {
                var only = selection.Count == 1 ? selection[0] : null;
                vm.SelectedNote = only as ZyNote;
                vm.SelectedChord = only as ZyChord;
                vm.SelectedRest = only;   // D433: kept only when it is a rest or an artifact
                if (vm.Composition != null && only != null)
                    vm.Composition.CurrentSelection = only;
            }

            RenderContent();

            string said = result.Describe(target);
            if (vm != null) vm.StatusText = said;
            try
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("PianoRoll",
                    $"Event Data Type list: {said}");
            }
            catch { }

            if (result.Changed.Count > 0) edit?.Commit();
            else edit?.Abandon();
            return result;
        }

        private void OnRestInsertRequested(object? sender, ChannelEvent rest)
        {
            try
            {
                ChannelBar? bar = FindChannelBarForEvent(_selectedEvents.FirstOrDefault() ?? rest);
                if (bar == null) return;
                bar.AddEventDirect(rest);
                RenderContent();
            }
            catch { }
        }

        private void OnRestConsumeRequested(object? sender, (ChannelEvent Event, ulong ChrononsDelta) args)
        {
            try
            {
                var (evt, delta) = args;
                if (delta == 0) return;

                bool isMonophonic = GetChannelIsMonophonic(evt.Channel);
                var measures = GetMeasuresList();
                if (measures == null) return;

                int startMeasureIdx = measures.FindIndex(m => m.MeasureNumber == evt.MeasureNumber);
                if (startMeasureIdx < 0) return;

                // Step 1 (monophonic only): consume/shrink subsequent events across measures
                if (isMonophonic)
                {
                    ConsumeForwardAcrossMeasures(evt, delta, measures, startMeasureIdx);
                }

                // Step 2: split at every bar line the modified event crosses.
                // Notes get tied segments; rests are simply split (no ties on rests).
                if (evt is ZyNote note)
                {
                    SplitNoteAcrossBarLines(note, measures, startMeasureIdx);
                }
                else if (evt is ZyRest rest)
                {
                    SplitRestAcrossBarLines(rest, measures, startMeasureIdx);
                }

                RenderContent();

                // Keep modeless dialog in sync with the (still-existing) edited event
                // after structural changes from consumption / splitting.
                UpdateModelessEventDialog(evt);
            }
            catch { }
        }

        /// <summary>
        /// Walks forward across measure boundaries, removing or shrinking subsequent events
        /// in the same channel until <paramref name="delta"/> chronons have been absorbed.
        /// </summary>
        private void ConsumeForwardAcrossMeasures(ChannelEvent evt, ulong delta, List<Measure> measures, int startMeasureIdx)
        {
            ulong remaining = delta;
            int measureIdx = startMeasureIdx;
            ChannelEvent? nextEvt = FindNextEventInBar(evt, measures[measureIdx].GetChannelBar(evt.Channel));

            while (remaining > 0)
            {
                if (nextEvt == null)
                {
                    // Move to the next measure's bar and grab its first event
                    measureIdx++;
                    if (measureIdx >= measures.Count) break;
                    var nextBar = measures[measureIdx].GetChannelBar(evt.Channel);
                    if (nextBar == null || nextBar.EventCount == 0) continue;
                    nextEvt = nextBar.Events.FirstOrDefault(x => x is not ChronLine);
                    if (nextEvt == null) continue;
                }

                ulong nextDur = nextEvt.MetricChronons ?? 0UL;
                if (nextDur == 0) break;

                if (remaining >= nextDur)
                {
                    var toRemove = nextEvt;
                    var ownerBar = measures[measureIdx].GetChannelBar(toRemove.Channel);
                    nextEvt = FindNextEventInBar(toRemove, ownerBar);
                    // If we're removing a tied note, break ties on its surviving neighbors.
                    if (toRemove is ZyNote removedNote)
                        BreakTiesToNeighbors(removedNote);
                    ownerBar?.RemoveEvent(toRemove);
                    remaining -= nextDur;
                }
                else
                {
                    // The trailing event survives but its start moves forward, which breaks
                    // any incoming tie from a left-neighbor note.
                    if (nextEvt is ZyNote shifted)
                        BreakLeftTie(shifted);
                    // The start moves forward by the overlap ONCE, and the length
                    // shrinks by the same amount, so the event's END stays where it
                    // was. Until 2026-10-08 the start was moved twice — StartTime by
                    // the overlap, then AbsoluteStartTime (which is DERIVED from the
                    // already-moved StartTime) by the overlap again — so the surviving
                    // event landed twice as far right: a gap opened after the grown
                    // note, and the survivor's end ran into the event after it.
                    ulong shiftedAbs = nextEvt.AbsoluteStartTime + remaining;
                    nextEvt.StartTime += remaining;
                    if (nextEvt.AbsoluteStartTime != shiftedAbs)
                        nextEvt.AbsoluteStartTime = shiftedAbs;
                    nextEvt.MetricChronons = nextDur - remaining;
                    remaining = 0;
                }
            }
        }

        /// <summary>
        /// If the given note's duration extends past its measure's end, split it at every
        /// bar line crossed, producing tied note segments (Right tie on leading, Left tie
        /// on trailing). The original note is shortened to fit its own measure.
        /// </summary>
        private static void SplitNoteAcrossBarLines(ZyNote note, List<Measure> measures, int startMeasureIdx)
        {
            if (!note.MetricChronons.HasValue || note.MetricChronons.Value == 0) return;

            var startMeasure = measures[startMeasureIdx];
            ulong noteAbsStart = note.AbsoluteStartTime;
            ulong noteAbsEnd = noteAbsStart + note.MetricChronons.Value;
            ulong measureEndAbs = startMeasure.StartTime + startMeasure.Duration;

            if (noteAbsEnd <= measureEndAbs) return; // no crossing

            // Shorten the original note to end at the measure boundary and mark Right tie
            ulong leadingDur = measureEndAbs - noteAbsStart;
            note.MetricChronons = leadingDur;
            ApplyTieFlags(note, addRight: true, addLeft: false);

            // Walk through subsequent measures, creating tied segments
            ulong cursor = measureEndAbs;
            int measureIdx = startMeasureIdx + 1;
            while (cursor < noteAbsEnd && measureIdx < measures.Count)
            {
                var m = measures[measureIdx];
                ulong mEndAbs = m.StartTime + m.Duration;
                ulong segEndAbs = Math.Min(noteAbsEnd, mEndAbs);
                ulong segDur = segEndAbs - cursor;

                bool isLastSegment = segEndAbs >= noteAbsEnd;
                var tie = TieFlags.Left | (isLastSegment ? TieFlags.None : TieFlags.Right);

                var bar = m.GetChannelBar(note.Channel);
                if (bar == null) break;

                ulong relativeStart = cursor - m.StartTime;
                var segment = new ZyNote(relativeStart, segDur, note.MidiNoteNum, note.Velocity, note.Channel)
                {
                    AbsoluteStartTime = cursor
                };
                ApplyTieFlags(segment, addRight: !isLastSegment, addLeft: true);
                bar.AddEventDirect(segment);

                cursor = segEndAbs;
                measureIdx++;
            }
        }

        /// <summary>
        /// If the given rest's duration extends past its measure's end, split it at every
        /// bar line crossed, producing additional rest segments. Rests do NOT carry ties.
        /// The original rest is shortened to fit its own measure.
        /// </summary>
        private static void SplitRestAcrossBarLines(ZyRest rest, List<Measure> measures, int startMeasureIdx)
        {
            if (!rest.MetricChronons.HasValue || rest.MetricChronons.Value == 0) return;

            var startMeasure = measures[startMeasureIdx];
            ulong restAbsStart = rest.AbsoluteStartTime;
            ulong restAbsEnd = restAbsStart + rest.MetricChronons.Value;
            ulong measureEndAbs = startMeasure.StartTime + startMeasure.Duration;

            if (restAbsEnd <= measureEndAbs) return; // no crossing

            // Shorten the original rest to end at the measure boundary
            ulong leadingDur = measureEndAbs - restAbsStart;
            rest.MetricChronons = leadingDur;

            // Walk through subsequent measures, creating rest segments
            ulong cursor = measureEndAbs;
            int measureIdx = startMeasureIdx + 1;
            while (cursor < restAbsEnd && measureIdx < measures.Count)
            {
                var m = measures[measureIdx];
                ulong mEndAbs = m.StartTime + m.Duration;
                ulong segEndAbs = Math.Min(restAbsEnd, mEndAbs);
                ulong segDur = segEndAbs - cursor;

                var bar = m.GetChannelBar(rest.Channel);
                if (bar == null) break;

                ulong relativeStart = cursor - m.StartTime;
                var segment = new ZyRest(relativeStart, segDur, rest.Channel, rest.SourceKind) // D141 seventh amendment: a piece keeps the rest's origin
                {
                    AlteredByUser = rest.AlteredByUser,
                    AbsoluteStartTime = cursor,
                    MeasureNumber = m.MeasureNumber
                };
                bar.AddEventDirect(segment);

                cursor = segEndAbs;
                measureIdx++;
            }
        }

        private static void ApplyTieFlags(ZyNote note, bool addRight, bool addLeft)
        {
            if (addRight) note.TiedRight = true;
            if (addLeft) note.TiedLeft = true;
        }

        /// <summary>
        /// If <paramref name="note"/> sits on a metric channel bar and crosses bar lines,
        /// split it into tied segments using the proven <see cref="SplitNoteAcrossBarLines"/>
        /// helper. A-metric channels (<see cref="ChannelBar_AMetricVoice"/>) are exempt
        /// per design: their events do not split across bar lines.
        ///
        /// If the original note was in the current selection, the resulting tied segments
        /// are also added to the selection so the user retains a multi-selection across
        /// the full tied chain.
        /// </summary>
        /// <returns>true if a split was performed.</returns>
        private bool SplitNoteAtBarLinesIfMetric(ZyNote note)
        {
            if (!note.MetricChronons.HasValue || note.MetricChronons.Value == 0) return false;

            var measures = GetMeasuresList();
            if (measures == null) return false;

            int startMeasureIdx = measures.FindIndex(m => m.MeasureNumber == note.MeasureNumber);
            if (startMeasureIdx < 0) return false;

            var bar = measures[startMeasureIdx].GetChannelBar(note.Channel);
            if (bar == null) return false;

            // A-metric channels are exempt: events on these bars are not split at bar lines.
            if (bar is ChannelBar_AMetricVoice) return false;

            // Quick check: does the note actually cross a bar line?
            ulong noteAbsEnd = note.AbsoluteStartTime + note.MetricChronons.Value;
            ulong startMeasureEndAbs = measures[startMeasureIdx].StartTime + measures[startMeasureIdx].Duration;
            if (noteAbsEnd <= startMeasureEndAbs) return false;

            bool wasSelected = _selectedEvents.Contains(note);

            // Snapshot existing events on every measure that may receive a segment so
            // we can identify the freshly-added tied segments after the split.
            var preExistingByMeasure = new Dictionary<int, HashSet<ChannelEvent>>();
            for (int i = startMeasureIdx + 1; i < measures.Count; i++)
            {
                var b = measures[i].GetChannelBar(note.Channel);
                if (b == null) continue;
                preExistingByMeasure[i] = new HashSet<ChannelEvent>(b.Events);
                ulong mEndAbs = measures[i].StartTime + measures[i].Duration;
                if (noteAbsEnd <= mEndAbs) break;
            }

            SplitNoteAcrossBarLines(note, measures, startMeasureIdx);

            if (wasSelected)
            {
                // Original note is still selected (shortened in place). Add each new
                // tied segment to the selection so the full tied chain stays selected.
                foreach (var (idx, preSet) in preExistingByMeasure)
                {
                    var b = measures[idx].GetChannelBar(note.Channel);
                    if (b == null) continue;
                    foreach (var evt in b.Events)
                    {
                        if (!preSet.Contains(evt) && evt is ZyNote seg && seg.MidiNoteNum == note.MidiNoteNum)
                            _selectedEvents.Add(seg);
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Clears any matching tie flag on notes that were tied to <paramref name="vanishing"/>.
        /// Call this BEFORE removing/converting/shifting a note so its surviving neighbors
        /// don't keep dangling ties pointing at nothing.
        /// </summary>
        private void BreakTiesToNeighbors(ZyNote vanishing)
        {
            var tieFlags = vanishing.Tie;
            if ((tieFlags & TieFlags.Both) == TieFlags.None) return;

            var allNotes = GetAllVisibleNotesSorted();

            // If vanishing has a Right tie, find the right-neighbor and clear its Left tie.
            if ((tieFlags & TieFlags.Right) != 0)
            {
                ulong endTime = vanishing.AbsoluteStartTime + (vanishing.MetricChronons ?? 0);
                var right = allNotes.FirstOrDefault(n =>
                    n != vanishing &&
                    n.Channel == vanishing.Channel &&
                    n.AbsoluteStartTime == endTime &&
                    (n.Tie & TieFlags.Left) != 0);
                if (right != null) ClearTieFlag(right, TieFlags.Left);
                // D445 first amendment: or one note of the chord beginning there.
                else if (ChordToneTiedAlone(vanishing.Channel, endTime, TieFlags.Left, vanishing.MidiNoteNum) is { } tone)
                    ClearTieFlag(tone, TieFlags.Left);
            }

            // If vanishing has a Left tie, find the left-neighbor and clear its Right tie.
            if ((tieFlags & TieFlags.Left) != 0)
            {
                ulong startTime = vanishing.AbsoluteStartTime;
                var left = allNotes.FirstOrDefault(n =>
                    n != vanishing &&
                    n.Channel == vanishing.Channel &&
                    n.AbsoluteStartTime + (n.MetricChronons ?? 0) == startTime &&
                    (n.Tie & TieFlags.Right) != 0);
                if (left != null) ClearTieFlag(left, TieFlags.Right);
                // D445 first amendment: or one note of the chord ending there.
                else if (ChordToneTiedAlone(vanishing.Channel, startTime, TieFlags.Right, vanishing.MidiNoteNum) is { } tone)
                    ClearTieFlag(tone, TieFlags.Right);
            }
        }

        /// <summary>
        /// Clears a left-incoming tie on <paramref name="shifted"/> and the matching right tie
        /// on its left-neighbor. Use when a note's start is moved forward, which severs any
        /// existing left tie.
        /// </summary>
        private void BreakLeftTie(ZyNote shifted)
        {
            var tieFlags = shifted.Tie;
            if ((tieFlags & TieFlags.Left) == 0) return;

            ulong startTime = shifted.AbsoluteStartTime;
            var allNotes = GetAllVisibleNotesSorted();
            var left = allNotes.FirstOrDefault(n =>
                n != shifted &&
                n.Channel == shifted.Channel &&
                n.AbsoluteStartTime + (n.MetricChronons ?? 0) == startTime &&
                (n.Tie & TieFlags.Right) != 0);
            if (left != null) ClearTieFlag(left, TieFlags.Right);
            // D445 first amendment: or one note of the chord ending there.
            else if (ChordToneTiedAlone(shifted.Channel, startTime, TieFlags.Right, shifted.MidiNoteNum) is { } tone)
                ClearTieFlag(tone, TieFlags.Right);

            ClearTieFlag(shifted, TieFlags.Left);
        }

        private static void ClearTieFlag(ZyNote note, TieFlags flagToClear) => note.Tie &= ~flagToClear;

        private static ChannelEvent? FindNextEventInBar(ChannelEvent evt, ChannelBar? bar)
        {
            if (bar == null) return null;
            bool found = false;
            foreach (var e in bar.Events)
            {
                // D458 stage 3: a marker (a tuplet brace's mark, a key signature) has no length
                // and is no next event; before, it stopped a note growing into what follows.
                if (found && e is not ChronLine) return e;
                if (e.Equals(evt)) found = true;
            }
            return null;
        }

        private void TryBackPropagatePitchToSourceWord(ZyNote note, int midiPitch)
        {
            if (note.ProgenitorLink is not { } progenitorLink)
                return;

            var mainWindow = Window.GetWindow(this) as MainWindow;
            bool updated = mainWindow?.TryBackPropagateSelectedNotePitch(progenitorLink, midiPitch) == true;
            if (updated)
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "LinkToTree",
                    $"Back-propagated pitch edit: sourceWordId='{progenitorLink.SourceWordId}', entryIndex={progenitorLink.EntryIndex}, midi={midiPitch}");
            }
        }

        private bool GetChannelIsMonophonic(int channelIndex)
        {
            // Composition mode has metadata; default true elsewhere.
            var meta = Composition?.GetChannelMetadata(channelIndex);
            return meta?.IsMonophonic ?? true;
        }

        private List<Measure>? GetMeasuresList()
        {
            var vm = GetPianoRollViewModel();
            if (vm?.IsAssetMode == true && vm.AssetWorkspace != null)
                return vm.AssetWorkspace.Measures.ToList();
            if (vm?.IsInputMode == true && vm.InputWorkspace != null)
                return vm.InputWorkspace.Measures.ToList();
            if (Composition != null)
                return Composition.Measures.ToList();
            return null;
        }

        private ChannelBar? FindChannelBarForEvent(ChannelEvent evt)
        {
            var vm = GetPianoRollViewModel();

            // Asset mode
            if (vm?.IsAssetMode == true && vm.AssetWorkspace != null)
            {
                foreach (var measure in vm.AssetWorkspace.Measures)
                {
                    var bar = measure.GetChannelBar(evt.Channel);
                    if (bar != null && bar.Events.Contains(evt))
                        return bar;
                }
            }

            // Composition mode
            if (Composition != null)
            {
                var measure = Composition.GetMeasure(evt.MeasureNumber);
                if (measure != null)
                {
                    var bar = measure.GetChannelBar(evt.Channel);
                    if (bar != null && bar.Events.Contains(evt))
                        return bar;
                }
            }

            return null;
        }

        /// <summary>
        /// D452 first amendment (his order 2026-11-06: "if the Event Properties dialog is
        /// open from examining a single note and a group is selected, that dialog's contents
        /// should transform to the one used for editing a group selection's properties").
        /// Called when the user's selection changes — a click, a Shift+click adding to it, a
        /// box drawn around events. With more than one event selected, an open Event Data
        /// window shows the whole selection as a group, whether it was showing one event or
        /// an earlier group; this holds while the window is parked in the lane too, so it
        /// comes back showing the group. With one event selected the window follows that
        /// event as before (only while it is on screen); with none, or a box holding one
        /// event, it is left as it is.
        /// </summary>
        private void SyncEventDialogToSelection(ChannelEvent? clicked)
        {
            if (_openEventDialog == null) return;
            if (_selectedEvents.Count > 1)
            {
                var group = SelectedEventsInOrder();
                PointEventDialogAt(group[0], group);
            }
            else if (_dialogFollowsSelection)
            {
                // D452 second amendment: the group is deselected; the window shows what is.
                ReconcileEventDialogWithSelection();
            }
            else if (clicked != null)
            {
                UpdateModelessEventDialog(clicked);
            }
        }

        private void UpdateModelessEventDialog(ChannelEvent evt)
        {
            if (_openEventDialog != null && _openEventDialog.IsVisible)
                PointEventDialogAt(evt, null);
        }

        /// <summary>
        /// His order 2026-10-08: the piano roll's accessory windows follow the roll's
        /// own visibility. The lane's open Event Data dialog is hidden with the roll
        /// and shown again with it — hidden, not closed, so nothing it holds is lost
        /// and nothing is recorded as a close. Called by <see cref="PianoRollView"/>.
        /// </summary>
        internal void SetAccessoryWindowsVisible(bool visible)
        {
            var dlg = _openEventDialog;
            if (dlg == null) return;
            try
            {
                if (!visible)
                {
                    if (dlg.IsVisible) { dlg.Hide(); _eventDialogHiddenWithRoll = true; }
                }
                else if (_eventDialogHiddenWithRoll)
                {
                    _eventDialogHiddenWithRoll = false;
                    dlg.Show();
                }
            }
            catch { }
        }

        private bool _eventDialogHiddenWithRoll;

        /// <summary>
        /// Re-points the open Event Properties dialog at the event lying under the
        /// piano-roll cursor, searching the same channel as the event the dialog is
        /// already showing. Called by <see cref="PianoRollView"/> on every manual
        /// cursor move (drag scrub, marker-lane click, transport seek) so the
        /// dialog — all its tabs, the Note Annotations tab included — follows the
        /// cursor. When the cursor sits over no event in that channel, or over the
        /// event already shown, the dialog is left as it is.
        /// </summary>
        internal void RetargetEventDialogToCursor(ulong cursorChronon)
        {
            if (_openEventDialog is not { IsVisible: true }) return;
            var current = _openEventDialog.CurrentEvent;
            if (current == null) return;

            var measures = GetMeasuresList();
            if (measures == null) return;

            foreach (var measure in measures)
            {
                var bar = measure.GetChannelBar(current.Channel);
                if (bar == null) continue;

                foreach (var evt in bar.Events)
                {
                    ulong duration = evt.MetricChronons ?? 0UL;
                    if (duration == 0) continue;
                    ulong start = evt.AbsoluteStartTime;
                    if (cursorChronon < start || cursorChronon >= start + duration) continue;

                    if (!ReferenceEquals(evt, current))
                        _openEventDialog.UpdateEvent(evt);
                    return;
                }
            }
        }

        // ────────────────────────────────────────────────────────────
        //  Commit / Revert support for the modeless event dialog
        // ────────────────────────────────────────────────────────────

        /// <summary>
        /// D354 (his order 2026-10-11): every edit made in the Event Data dialog lands at
        /// once and is one undo step. The dialog says when an edit is about to change the
        /// event and when it is complete; the undo scope is opened and closed here, where
        /// every other gesture's scope lives, on the event's channel, the only channel a
        /// dialog edit touches (its rests, its conversion, its tie partner).
        /// </summary>
        private void OnEventDialogEditBeginning(object? sender, (string What, ChannelEvent Event) edit)
        {
            _dialogEdit?.Abandon();
            _dialogEdit = BeginEdit(edit.What, edit.Event.Channel);
        }

        private void OnEventDialogEditEnded(object? sender, ChannelEvent evt)
        {
            _dialogEdit?.Commit();
            _dialogEdit = null;
        }

        /// <summary>
        /// After an undo or a redo the event the open dialog shows has been replaced by a
        /// fresh object carrying the same identity; the dialog is pointed at that object,
        /// so its fields read the restored state (D354). An event the restore removed
        /// outright leaves the dialog as it was.
        /// </summary>
        private void RepointEventDialogAfterRestore()
        {
            if (_openEventDialog == null) return;
            // D452 second amendment: a window showing a group has already been put on the
            // group as reselected (AfterUndoRestore, then the redraw).
            if (_dialogFollowsSelection) return;
            if (_dialogEvent != null && _dialogKindChanges != null && RefindForEventDialog(_dialogEvent) is { } changed
                && !changed.Equals(_dialogEvent))
            {
                PointEventDialogAt(changed, null);
                return;
            }
            if (_dialogEvent == null) return;
            var current = FindSameEvent(_dialogEventChannel, _dialogEvent);
            if (current != null) _openEventDialog.UpdateEvent(current);
        }

        private ChannelEvent? FindSameEvent(int channel, ChannelEvent? wanted)
        {
            if (wanted == null) return null;
            var measures = GetMeasuresList();
            if (measures == null) return null;
            foreach (var measure in measures)
            {
                var bar = measure.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var e in bar.Events)
                {
                    if (e.Equals(wanted)) return e;
                }
            }
            return null;
        }

        private void NoteRect_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is not Rectangle rect || rect.Tag is not ZyNote note) return;
            if (_lastHoverNote == note && (DateTime.UtcNow - _lastHoverTime).TotalMilliseconds < 200) return;

            _lastHoverNote = note;
            _lastHoverTime = DateTime.UtcNow;
        }

        /// <summary>
        /// A click's selection: the event alone, or with Shift added to what is selected —
        /// and, D460 (2026-11-07, built 2026-11-11 with the tuplet brace of D458 stage 3), a
        /// Shift-click on any member of a tuplet group adds EVERY member of the group, its
        /// notes, chords and rests alike (readings (a) and (b) of D460); inside a group within
        /// a group, the inner group (reading (c)).
        /// </summary>
        private void SelectByClick(Rectangle rect, ChannelEvent model, bool skipPreview = false)
        {
            bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            if (shift && SelectTupletGroupOf(model, skipPreview)) return;
            SelectEvent(rect, model, additive: shift, skipPreview: skipPreview);
        }

        /// <summary>
        /// Adds every member of the tuplet group <paramref name="member"/> stands in to the
        /// selection (D460). False when it stands in none. A member this lane does not draw is
        /// selected in the model alone.
        /// </summary>
        internal bool SelectTupletGroupOf(ChannelEvent member, bool skipPreview = true)
        {
            if (Services.Editing.TupletGroups.GroupOf(member) is not { } group) return false;
            foreach (var each in group.Members)
            {
                var rect = NotesCanvas.Children.OfType<Rectangle>().FirstOrDefault(r => ReferenceEquals(r.Tag, each));
                if (rect != null)
                    SelectEvent(rect, each, additive: true, skipPreview: skipPreview || !ReferenceEquals(each, member));
                else
                    _selectedEvents.Add(each);
            }
            var vm = GetPianoRollViewModel();
            if (vm != null)
                vm.StatusText = $"Selected the tuplet group: {group.Members.Count} members, {group.Ratio}.";
            return true;
        }

        private void SelectEvent(Rectangle rect, ChannelEvent model, bool additive, bool skipPreview = false, bool seek = true)
        {
            if (!additive) ClearSelection();
            if (_selectedEvents.Add(model))
            {
                // A note goes solid white. A rest or an artifact keeps its own bar
                // pattern and fills the transparent gaps between the bars with the
                // highlight white. The a-metric rest and artifact are sibling types,
                // not subclasses, so both names have to be spelled out here.
                if (model is ZyRest or ZyAMRest or ZyArtifact or ZyAMArtifact)
                {
                    rect.Fill = CreateVerticalBarBrush(
                        RestArtifactBarColor(model),
                        RestArtifactSpacerColor(isSelected: true),
                        rect.Width);
                    rect.Stroke = null;
                    rect.StrokeThickness = 0;
                }
                else
                {
                    PaintSelectedNote(rect);   // D111 first amendment
                }
                if (!_selectedRects.Contains(rect)) _selectedRects.Add(rect);

                // ISS-159: one model can be drawn as SEVERAL rectangles — a chord is one
                // event with a notehead per tone, every one tagged with the chord. All of
                // them take the selection look, and all of them are recorded here so
                // ClearSelection puts all of them back.
                if (model is ZyChord)
                {
                    foreach (UIElement child in NotesCanvas.Children)
                    {
                        if (child is not Rectangle sibling || ReferenceEquals(sibling, rect)) continue;
                        if (!ReferenceEquals(sibling.Tag, model)) continue;
                        PaintSelectedNote(sibling);   // D111 first amendment
                        if (!_selectedRects.Contains(sibling)) _selectedRects.Add(sibling);
                    }
                }
            }

            // The selection just changed, and a selected event is exempt from the
            // marker-focus dim, so the dim has to be recomputed here. Without this a note
            // selected in an unfocused channel would keep its 0.18 opacity and its white
            // would read as grey until something else forced a redraw.
            ApplyMarkerFocusDim();

            // Sync selection to the ViewModel so keypad commands can query it in any mode.
            // D178: SelectedChord is what lets the keypad's + add a doubling to a chord
            // selected whole; it works in composition and workspace mode alike, which
            // Composition.CurrentSelection does not.
            var vm = GetPianoRollViewModel();
            if (vm != null && _selectedEvents.Count == 1)
            {
                vm.SelectedNote = model as ZyNote;
                vm.SelectedChord = model as ZyChord;
                vm.SelectedRest = model;   // D433: kept only when it is a rest or an artifact
                if (vm.Composition != null)
                    vm.Composition.CurrentSelection = model;
            }
            else if (vm != null)
            {
                vm.SelectedRest = null;    // D433: the keys act on a rest selected alone
            }

            SyncEventDialogToSelection(model);   // D452 first amendment

            // Move playhead and preview; for non-notes, just seek and stop any lingering
            // preview. A selection arriving from OUTSIDE the roll (seek: false — e.g. a
            // notehead clicked in the Notation window) highlights only: the playhead
            // stays where it is and nothing sounds.
            if (!seek) return;
            if (model is ZyNote selectedNote)
            {
                if (skipPreview)
                    GetPianoRollView()?.SeekToTicks(selectedNote.AbsoluteStartTime);
                else
                    SeekAndPreviewNote(selectedNote);
            }
            else
            {
                StopTimedPreview();
                GetPianoRollView()?.SeekToTicks(model.AbsoluteStartTime);
            }
        }

        /// <summary>
        /// Whether the given event currently carries this lane's selection highlight —
        /// the test that tells a selection this lane made itself from one arriving from
        /// another surface.
        /// </summary>
        internal bool IsEventSelected(ChannelEvent evt) => evt != null && _selectedEvents.Contains(evt);

        /// <summary>
        /// Applies the selection highlight to the given note as if it had been clicked in
        /// this lane, but WITHOUT moving the playhead and without the audio preview — the
        /// entry point for a selection made on another surface (the Notation window's
        /// notehead click, D298). Matches the note's own rectangle first, else the
        /// rectangle of a chord holding it. Returns false when this lane renders no
        /// rectangle for the note (wrong channel, note not drawn).
        /// </summary>
        internal bool TryShowExternalSelection(ZyNote note)
        {
            if (note == null) return false;
            if (_selectedEvents.Contains(note)) return true; // already shown here

            Rectangle? rect = null;
            ChannelEvent? model = null;
            foreach (UIElement child in NotesCanvas.Children)
            {
                if (child is not Rectangle r || r.Tag is not ChannelEvent evt) continue;
                if (ReferenceEquals(evt, note)) { rect = r; model = evt; break; }
                if (model == null && evt is ZyChord chord)
                {
                    foreach (var tone in chord.Notes)
                        if (ReferenceEquals(tone, note)) { rect = r; model = evt; break; }
                }
            }
            if (rect == null || model == null)
            {
                // The note may be this lane's and simply lie outside what is built (only
                // the events near the screen are drawn): select it as data, so it is
                // white when the roll is scrolled to it.
                if (ChannelIndices != null && ChannelIndices.Contains(note.Channel)
                    && OrderedNotesOnChannel(note.Channel).Any(n => ReferenceEquals(n, note)))
                {
                    SetSelectionAndRender(note);
                    return true;
                }
                return false;
            }

            SelectEvent(rect, model, additive: false, skipPreview: true, seek: false);
            return true;
        }

        /// <summary>
        /// C124 second amendment (his 2026-11-08 "I still can't select rests"): a rest or an
        /// artifact selected on another surface (a press on it in the Notation) lit here as
        /// if pressed in this lane, without moving the playhead. Returns false when this
        /// lane does not draw the rest's channel.
        /// </summary>
        internal bool TryShowExternalRestSelection(ChannelEvent rest)
        {
            if (rest is not (ZyRest or ZyArtifact)) return false;
            if (_selectedEvents.Contains(rest)) return true;
            foreach (UIElement child in NotesCanvas.Children)
            {
                if (child is Rectangle r && ReferenceEquals(r.Tag, rest))
                {
                    SelectEvent(r, rest, additive: false, skipPreview: true, seek: false);
                    return true;
                }
            }
            // Drawn nowhere near the screen: selected as data, lit when scrolled to.
            if (ChannelIndices != null && ChannelIndices.Contains(rest.Channel))
            {
                SetSelectionAndRender(rest);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Clears existing selection, sets the given event as the sole selection,
        /// then re-renders so all rects are rebuilt with correct visual state.
        /// </summary>
        private void SetSelectionAndRender(ChannelEvent target)
        {
            // 2026-12-24 (the third record under D439): the rest a key just made may have joined the
            // rest before it as the edit was finished (D497); the one now standing is selected.
            // Until then the keypad held the one that was gone, and the next key did nothing.
            if (target.OwningBar == null && _restsMergedInto.TryGetValue(target, out var standing) && standing.OwningBar != null)
                target = standing;
            SetSoleSelection(target);
            RenderNotes();
            UpdateModelessEventDialog(target);
        }

        /// <summary>Makes the event the sole selection, here and in the view-model; the caller draws the lane again.</summary>
        private void SetSoleSelection(ChannelEvent target)
        {
            ExitChordEdit();   // D381
            _selectedRects.Clear();
            _selectedEvents.Clear();
            SetSelectedChordTone(null);
            _selectedEvents.Add(target);

            var vm = GetPianoRollViewModel();
            if (vm != null)
            {
                vm.SelectedNote = target as ZyNote;
                vm.SelectedChord = target as ZyChord;
                vm.SelectedRest = target;   // D433: kept only when it is a rest or an artifact
                if (vm.Composition != null)
                    vm.Composition.CurrentSelection = target;
            }
        }

        private void ClearSelection()
        {
            // D178: a single-tone selection clears with everything else. Its rectangle is
            // in _selectedRects, so the repaint loop below returns it to channel colour.
            // D381: so does Edit Chord mode, which stands on that selection.
            bool hadSelection = _selectedEvents.Count > 0 || _selectedChordTone != null;
            ExitChordEdit();
            SetSelectedChordTone(null);

            var vm = GetPianoRollViewModel();
            bool isWs = vm != null && vm.IsInputMode && vm.InputWorkspace != null;
            foreach (var r in _selectedRects)
            {
                if (r.Tag is ChannelEvent evt)
                {
                    // Repaints a deselected rect to its resting look. Both the metric
                    // and a-metric name of each class is spelled out: they are sibling
                    // types with no inheritance between them, so a check on one never
                    // catches the other. A rest or an artifact returns to its bars with
                    // COMPLETELY TRANSPARENT gaps; a note of either kind returns to its fill.
                    if (evt is ZyRest or ZyAMRest or ZyArtifact or ZyAMArtifact)
                    {
                        r.Fill = CreateVerticalBarBrush(
                            RestArtifactBarColor(evt),
                            RestArtifactSpacerColor(isSelected: false),
                            r.Width);
                        r.Stroke = null;
                        r.StrokeThickness = 0;
                        r.Opacity = RestArtifactOpacity;
                    }
                    else if (isWs)
                    {
                        r.Fill = AssetModeFillBrush;
                        r.Stroke = AssetModeStrokeBrush;
                        r.StrokeThickness = 1;
                    }
                    else
                    {
                        r.Fill = GetChannelFill(evt.Channel);
                        r.Stroke = GetChannelStroke(evt.Channel);
                        r.StrokeThickness = 1;
                    }
                }
            }
            _selectedRects.Clear();
            _selectedEvents.Clear();

            // Clear model-level selection
            if (vm != null)
            {
                vm.SelectedNote = null;
                vm.SelectedChord = null;
                vm.SelectedRest = null;    // D433
                if (vm.Composition != null)
                    vm.Composition.CurrentSelection = null;
            }

            // D452 second and third amendments: a selection removed clears the
            // Event Data window, whether it showed a group or one event, until whatever is
            // selected next (often at once, by the same gesture) is shown. An undo or a redo
            // is not a removal (AfterUndoRestore).
            if (!_restoringAfterUndo)
            {
                if (hadSelection) ShowNoEventInDialog();
                else ReconcileEventDialogWithSelection();
            }
        }

        private List<ZyNote> GetAllVisibleNotesSorted()
        {
            var vm = GetPianoRollViewModel();
            IEnumerable<ZyNote> notes;
            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
            {
                notes = vm.InputWorkspace.GetAllNotes();
            }
            else if (Composition != null)
            {
                var set = ChannelIndices != null ? new HashSet<int>(ChannelIndices) : new HashSet<int>();
                notes = Composition.Measures
                    .SelectMany(m => m.GetAllEvents())
                    .OfType<ZyNote>()
                    .Where(n => n.MetricChronons.HasValue && (set.Count == 0 || set.Contains(n.Channel)));
            }
            else
            {
                return new List<ZyNote>();
            }

            return notes
                .Where(n => n.MetricChronons.HasValue)
                .OrderBy(n => n.AbsoluteStartTime)
                .ThenBy(n => n.MidiNoteNum)
                .ToList();
        }

        /// <summary>
        /// When a note's pitch changes, propagate the new pitch to all notes in its tie chain
        /// (walking both left and right through TieFlags connections).
        /// </summary>
        private void PropagatePitchToTiedNotes(ZyNote changed, int newPitch)
        {
            var tieFlags = changed.Tie;
            // No ties at all — nothing to propagate
            if ((tieFlags & TieFlags.Both) == TieFlags.None) return;

            var allNotes = GetAllVisibleNotesSorted();

            // Walk right: if this note has TieFlags.Right, find the next note at the same channel
            // whose start == this note's end and that has TieFlags.Left.
            if ((tieFlags & TieFlags.Right) != 0)
            {
                var current = changed;
                while (true)
                {
                    var curTie = current.Tie;
                    if ((curTie & TieFlags.Right) == 0) break;
                    ulong endTime = current.AbsoluteStartTime + (current.MetricChronons ?? 0);
                    var next = allNotes.FirstOrDefault(n =>
                        n != current &&
                        n.Channel == current.Channel &&
                        n.AbsoluteStartTime == endTime &&
                        (n.Tie & TieFlags.Left) != 0);
                    // D445 first amendment: a chain running on into one note of a chord is
                    // untied there instead — the chord keeps its pitches.
                    if (next == null && ChordToneTiedAlone(current.Channel, endTime, TieFlags.Left) is { } tone
                        && tone.MidiNoteNum != newPitch)
                    {
                        ClearTieFlag(tone, TieFlags.Left);
                        ClearTieFlag(current, TieFlags.Right);
                    }
                    if (next == null || next.MidiNoteNum == newPitch) break;
                    next.MidiNoteNum = newPitch;
                    next.AlteredByUser = true; // D141: one sound, one mark
                    current = next;
                }
            }

            // Walk left: if this note has TieFlags.Left, find the previous note at the same channel
            // whose end == this note's start and that has TieFlags.Right.
            if ((tieFlags & TieFlags.Left) != 0)
            {
                var current = changed;
                while (true)
                {
                    var curTie = current.Tie;
                    if ((curTie & TieFlags.Left) == 0) break;
                    ulong startTime = current.AbsoluteStartTime;
                    var prev = allNotes.FirstOrDefault(n =>
                        n != current &&
                        n.Channel == current.Channel &&
                        n.AbsoluteStartTime + (n.MetricChronons ?? 0) == startTime &&
                        (n.Tie & TieFlags.Right) != 0);
                    // D445 first amendment: a chain running back into one note of a chord
                    // is untied there instead — the chord keeps its pitches.
                    if (prev == null && ChordToneTiedAlone(current.Channel, startTime, TieFlags.Right) is { } tone
                        && tone.MidiNoteNum != newPitch)
                    {
                        ClearTieFlag(tone, TieFlags.Right);
                        ClearTieFlag(current, TieFlags.Left);
                    }
                    if (prev == null || prev.MidiNoteNum == newPitch) break;
                    prev.MidiNoteNum = newPitch;
                    prev.AlteredByUser = true; // D141: one sound, one mark
                    current = prev;
                }
            }
        }

        private List<ChannelEvent> GetAllVisibleEventsSorted()
        {
            var vm = GetPianoRollViewModel();
            IEnumerable<ChannelEvent> events;
            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
            {
                events = vm.InputWorkspace.GetAllEvents();
            }
            else if (Composition != null)
            {
                var set = ChannelIndices != null ? new HashSet<int>(ChannelIndices) : new HashSet<int>();
                events = Composition.Measures
                    .SelectMany(m => m.GetAllEvents())
                    .Where(evt => evt.MetricChronons.HasValue && (set.Count == 0 || set.Contains(evt.Channel)));
            }
            else
            {
                return new List<ChannelEvent>();
            }

            return events
                .Where(evt => evt.MetricChronons.HasValue)
                .OrderBy(evt => evt.AbsoluteStartTime)
                .ThenBy(evt => evt is ZyNote n ? n.MidiNoteNum : 0)
                .ToList();
        }

        private void SelectEventByModel(ChannelEvent target, bool additive)
        {
            // Find the Rectangle in NotesCanvas whose Tag matches this event model
            foreach (UIElement child in NotesCanvas.Children)
            {
                if (child is Rectangle rect && ReferenceEquals(rect.Tag, target))
                {
                    SelectEvent(rect, target, additive);
                    return;
                }
            }
        }

        private void SelectNoteByModel(ZyNote target, bool additive)
        {
            SelectEventByModel(target, additive);
        }

        private void NoteCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Explicitly focus this control when clicking anywhere (canvas or background) so that keyboard events work
            Focus();

            // D384 seventh amendment (2026-12-07): a click off the copy box no longer removes
            // it — a stray click lost the box, and the group had to be copied again. Only Esc
            // removes it (the second amendment had a click on empty grid do so too).

            // Accept clicks on canvas layers OR on row background rectangles (piano keys)
            // But NOT on note rectangles (those have their own handlers)
            bool isCanvasClick = e.OriginalSource is Canvas ||
                                 (e.OriginalSource is UIElement elem && elem.GetType() == typeof(Canvas));

            bool isRowBackgroundClick = e.OriginalSource is Rectangle rect &&
                                        rect.Tag == null; // Row backgrounds don't have Tag, note rectangles do

            if (!isCanvasClick && !isRowBackgroundClick)
            {
                // Clicked on a note rectangle or other UI element - let note handlers deal with it
                return;
            }

            var vm = GetPianoRollViewModel();

            // Marker-insertion mode: a left-click on the target channel's lane places the armed marker
            // at the quantized position — committed via PlaceChannelMarkerAt. Clicks on other lanes
            // while in channel-marker mode are swallowed so they don't create notes.
            if (vm != null && vm.CurrentMarkerMode == MarkerMode.Channel)
            {
                if (IsMarkerTargetLane(vm))
                    PlaceChannelMarkerAtPoint(e.GetPosition(NotesCanvas), vm);
                e.Handled = true;
                return;
            }

            // Ctrl+click creates a note in the ACTIVE document — asset workspace OR composition, identically
            // (per the "create = Ctrl-click" rule). TryCreateNoteAtClick resolves which document is active.
            if (vm != null && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                TryCreateNoteAtClick(e.GetPosition(NotesCanvas), vm);
                e.Handled = true;
                return;
            }

            // Shift+drag: additive box selection (preserve existing selection)
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                StartBoxSelection(e.GetPosition(NotesCanvas));
                e.Handled = true;
                return;
            }

            // Plain left-drag: replace-mode box selection.
            // Clear any prior selection first so a click-with-no-drag also clears,
            // and a drag that hits no notes leaves selection empty.
            ClearSelection();
            StartBoxSelection(e.GetPosition(NotesCanvas));
            e.Handled = true;
        }

        private void NoteCanvas_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Right-click on empty canvas/row background clears the current selection.
            bool isCanvasClick = e.OriginalSource is Canvas ||
                                 (e.OriginalSource is UIElement elem && elem.GetType() == typeof(Canvas));
            bool isRowBackgroundClick = e.OriginalSource is Rectangle rect && rect.Tag == null;
            if (!isCanvasClick && !isRowBackgroundClick) return;

            if (_selectedEvents.Count == 0) return;
            ClearSelection();
            Focus();
            e.Handled = true;
        }

        private void NoteCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isBoxSelecting)
            {
                UpdateBoxSelection(e.GetPosition(NotesCanvas));
                e.Handled = true;
                return;
            }

            UpdateHoverLabel(e.GetPosition(NotesCanvas));
            ShowGridPointer();   // D579: lit while Ctrl is held

            // A note rectangle's handler has just placed the snap-to line at its
            // stretch edge for this same event; leave it there.
            if (_stretchSnapLineHover)
            {
                _stretchSnapLineHover = false;
                return;
            }

            // Position snap crosshair overlay at quantized grid position
            var vm = GetPianoRollViewModel();

            // In channel-marker mode targeting THIS lane, the crosshair is shown regardless of snap
            // and coloured the marker cyan — and the mouse cursor itself turns the same cyan so it
            // is visible that a marker is ready to place.
            bool markerHere = IsMarkerTargetLane(vm);

            int gridDiv = vm?.SnapToGridDivision ?? 0;
            if (vm == null || _isDragging
                || (!markerHere && (gridDiv <= 0 || vm.InputWorkspace == null)))
            {
                SnapCrosshairCanvas.Visibility = Visibility.Collapsed;
                return;
            }

            int effGrid = gridDiv > 0 ? gridDiv : 16;

            Point posInCanvas = e.GetPosition(NoteCanvas);
            double mouseX = posInCanvas.X;

            // Convert pixel X to chronons, quantize, convert back. The workspace does the math in
            // asset mode; in composition mode (no InputWorkspace) the render-consistent
            // pxPerChronon formula is used instead, matching PlaceChannelMarkerAtPoint.
            double snappedX;
            if (vm.InputWorkspace != null)
            {
                ulong rawChronons = vm.InputWorkspace.PixelToChronon(
                    mouseX, PixelsPerUnit, vm.InputWorkspace.TicksPerQuarterNote);
                ulong snappedChronons = vm.InputWorkspace.QuantizeToGrid(rawChronons, effGrid);
                snappedX = vm.InputWorkspace.ChrononToPixel(
                    snappedChronons, PixelsPerUnit, vm.InputWorkspace.TicksPerQuarterNote);
            }
            else
            {
                double pxPerChronon = GetPixelsPerChronon();
                ulong raw = pxPerChronon > 0 ? (ulong)Math.Max(0.0, mouseX / pxPerChronon) : 0UL;
                ulong gridSize = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)Math.Max(1, effGrid);
                ulong snapped = gridSize > 0 ? (raw / gridSize) * gridSize : raw;
                snappedX = snapped * pxPerChronon;
            }

            // Position the crosshair vertical line at the snapped X. The horizontal
            // line was removed; its opacity is now bound to BeatLineOpacity in XAML.
            SnapCrosshairV.X1 = snappedX;
            SnapCrosshairV.X2 = snappedX;
            SnapCrosshairV.Stroke = markerHere
                ? new SolidColorBrush(Color.FromRgb(0x1D, 0xDD, 0xE0))   // pure cyan (LightTeal)
                : new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00));  // gold (default)
            SnapCrosshairCanvas.Visibility = Visibility.Visible;
        }

        private void NoteCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isBoxSelecting)
            {
                CompleteBoxSelection();
                e.Handled = true;
            }
        }

        private void NoteCanvas_MouseEnter(object sender, MouseEventArgs e)
        {
            ShowGridPointer();
        }

        private void NoteCanvas_MouseLeave(object sender, MouseEventArgs e)
        {
            Cursor = Cursors.Arrow;
            ForceCursor = false;
            SnapCrosshairCanvas.Visibility = Visibility.Collapsed;
            HideHoverLabel();
        }

        private void UpdateHoverLabel(Point mousePosInCanvas)
        {
            if (NotesCanvas == null) return;
            // Gated by the αⁿₓ toggle in the piano-roll button lane (inherited
            // attached property). When off, never surface the hover label.
            if (!GetHoverNoteInfoEnabled(this))
            {
                HideHoverLabel();
                return;
            }

            // A Shift-pinned stack stays frozen while Shift is held and the
            // pointer stays near it (on the label, on the anchor note, or in
            // the gap between). Shift released or pointer gone -> unpin and
            // fall through to the normal recompute.
            bool shiftDown = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            if (_hoverStackPinned)
            {
                if (shiftDown && IsWithinPinnedStackRegion(mousePosInCanvas))
                    return;
                UnpinHoverStack();
            }

            double rowH = NoteHeight * VerticalScale;
            double maxVerticalDist = HoverDetectionLanesFromRowCenter * rowH;
            double mouseX = mousePosInCanvas.X;
            double mouseY = mousePosInCanvas.Y;
            Rectangle? bestRect = null;
            ChannelEvent? bestEvent = null;
            double bestDist = double.MaxValue;
            double bestTop = double.MaxValue;

            foreach (UIElement child in NotesCanvas.Children)
            {
                if (child is not Rectangle rect || HoverEventOfRectangle(rect) is not { } evt) continue;

                double left = Canvas.GetLeft(rect);
                double top = Canvas.GetTop(rect);
                if (double.IsNaN(left) || double.IsNaN(top)) continue;

                double width = rect.Width;
                double height = rect.Height;

                // Horizontal: mouse-X must be inside the note's time range.
                if (mouseX < left || mouseX > left + width) continue;

                // Vertical: distance from mouse-Y to the note's row center.
                double centerY = top + height / 2.0;
                double verticalDist = Math.Abs(mouseY - centerY);
                if (verticalDist > maxVerticalDist) continue;

                // Closest wins; tie -> higher pitch (smaller Canvas.Top).
                if (verticalDist < bestDist || (verticalDist == bestDist && top < bestTop))
                {
                    bestRect = rect;
                    bestEvent = evt;
                    bestDist = verticalDist;
                    bestTop = top;
                }
            }

            if (bestRect == null || bestEvent == null)
            {
                HideHoverLabel();
                return;
            }

            // Collect EVERY event occupying the winning row at the cursor's X —
            // two channels can hold the same pitch at the same time, a rest is
            // drawn at the pitch of the note before it, and the topmost rectangle
            // hides the ones under it. Walk the children in reverse: later
            // children of NotesCanvas paint on top, so reverse order lists the
            // events topmost first, matching their Z stacking.
            var stack = new List<(ChannelEvent Event, Rectangle Rect)>();
            for (int i = NotesCanvas.Children.Count - 1; i >= 0; i--)
            {
                if (NotesCanvas.Children[i] is not Rectangle rect || HoverEventOfRectangle(rect) is not { } evt) continue;

                double left = Canvas.GetLeft(rect);
                double top = Canvas.GetTop(rect);
                if (double.IsNaN(left) || double.IsNaN(top)) continue;
                if (mouseX < left || mouseX > left + rect.Width) continue;
                if (Math.Abs(top - bestTop) > 0.5) continue;

                stack.Add((evt, rect));
            }

            ShowHoverLabelStack(stack);

            // Shift held over two or more co-occupying events pins the stack:
            // the entries become clickable and the pointer may travel onto them.
            if (shiftDown && stack.Count > 1)
                PinHoverStack(stack);
        }

        /// <summary>Makes the currently shown label stack clickable and frozen
        /// in place: the overlay canvas turns hit-testable so the entry plates
        /// receive the mouse, and <see cref="UpdateHoverLabel"/> stops
        /// recomputing while Shift is held and the pointer stays near.</summary>
        private void PinHoverStack(List<(ChannelEvent Event, Rectangle Rect)> entries)
        {
            _hoverStackPinned = true;
            _pinnedStackEntries = entries;
            if (PitchOverlayCanvas != null) PitchOverlayCanvas.IsHitTestVisible = true;
        }

        private void UnpinHoverStack()
        {
            _hoverStackPinned = false;
            _pinnedStackEntries = null;
            if (PitchOverlayCanvas != null) PitchOverlayCanvas.IsHitTestVisible = false;
        }

        /// <summary>Whether the pointer is still inside the pinned stack's
        /// region: the label host's bounds united with the anchor note's
        /// rectangle, inflated a few pixels so the gap between them counts.</summary>
        private bool IsWithinPinnedStackRegion(Point mousePosInCanvas)
        {
            if (HoveredNoteLabelHost == null || _pinnedStackEntries == null || _pinnedStackEntries.Count == 0)
                return false;

            double labelLeft = Canvas.GetLeft(HoveredNoteLabelHost);
            double labelTop = Canvas.GetTop(HoveredNoteLabelHost);
            if (double.IsNaN(labelLeft) || double.IsNaN(labelTop)) return false;
            var region = new Rect(labelLeft, labelTop,
                HoveredNoteLabelHost.DesiredSize.Width, HoveredNoteLabelHost.DesiredSize.Height);

            var anchor = _pinnedStackEntries[0].Rect;
            double aLeft = Canvas.GetLeft(anchor);
            double aTop = Canvas.GetTop(anchor);
            if (!double.IsNaN(aLeft) && !double.IsNaN(aTop))
                region.Union(new Rect(aLeft, aTop, anchor.Width, anchor.Height));

            region.Inflate(8, 8);
            return region.Contains(mousePosInCanvas);
        }

        /// <summary>Click on a frozen stack entry (Shift+hover): the clicked event
        /// is SELECTED, as a click on it in the roll selects it, so the open Event
        /// Data dialog follows it (D372, his order 2026-10-17: "the event Dialog
        /// should update whenever a different event than it's currently showing is
        /// selected"). It also becomes the stack's NEW TOP, so its selection white
        /// shows: its rectangle moves to the end of NotesCanvas's children — later
        /// children paint on top — and the label stack redraws in the new order
        /// without moving from its frozen spot. The selection REPLACES what was
        /// selected: the gesture picks one event out of the stack, though Shift is
        /// held to keep the stack frozen. A chord's notehead entry selects the chord
        /// whole; a rest's entry pushes its Navigator link as the roll's own rest
        /// click does. The reorder is a drawing-order change only; a lane redraw
        /// (channel edits, reload) rebuilds the default order.</summary>
        private void HoverStackEntry_Click(object sender, MouseButtonEventArgs e)
        {
            if (!_hoverStackPinned || _pinnedStackEntries == null) return;
            if (sender is not Border plate || plate.Tag is not int index) return;
            if (index < 0 || index >= _pinnedStackEntries.Count) return;
            e.Handled = true;

            var picked = _pinnedStackEntries[index];

            // Select what the rectangle stands for: the chord whole for a chord's
            // notehead (the entry names one tone of it), otherwise the event itself.
            // SelectEvent re-points the open Event Data dialog (UpdateModelessEventDialog).
            if (picked.Rect.Tag is ChannelEvent target)
            {
                Focus();
                SelectEvent(picked.Rect, target, additive: false);
                if (target is ZyRest or ZyAMRest)
                    GetPianoRollView()?.SyncSelectionFromNonNoteEvent(target);
            }

            // Raise the picked rectangle to the top of the notes canvas.
            if (NotesCanvas != null && index > 0)
            {
                int childIdx = NotesCanvas.Children.IndexOf(picked.Rect);
                if (childIdx >= 0)
                {
                    NotesCanvas.Children.RemoveAt(childIdx);
                    NotesCanvas.Children.Add(picked.Rect);
                }
            }

            // Redraw the label stack with the picked event first (its plate now
            // shows the selection), keeping the label exactly where it was so the
            // pointer stays on it.
            var reordered = new List<(ChannelEvent Event, Rectangle Rect)>(_pinnedStackEntries.Count) { picked };
            for (int i = 0; i < _pinnedStackEntries.Count; i++)
                if (i != index) reordered.Add(_pinnedStackEntries[i]);

            double keepLeft = Canvas.GetLeft(HoveredNoteLabelHost);
            double keepTop = Canvas.GetTop(HoveredNoteLabelHost);
            ShowHoverLabelStack(reordered);
            Canvas.SetLeft(HoveredNoteLabelHost, keepLeft);
            Canvas.SetTop(HoveredNoteLabelHost, keepTop);
            _pinnedStackEntries = reordered;
        }

        // Accidental-PREPENDED pitch-class names for the hover label. Flat spelling
        // is the default — the current repertoire is Gregorian chant, whose only
        // inflection is the soft B, so MIDI 70 must read ♭B, never ♯A (the sharp
        // spelling misled the melody-3 mm. 56–57 reading). A note explicitly
        // spelled Sharp via ZyNote.Accidental keeps the sharp name; later musical
        // paradigms stamp that field per their own spelling logic.
        private static readonly string[] PitchClassSharpNames =
            { "C", "♯C", "D", "♯D", "E", "F", "♯F", "G", "♯G", "A", "♯A", "B" };
        private static readonly string[] PitchClassFlatNames =
            { "C", "♭D", "D", "♭E", "E", "F", "♭G", "G", "♭A", "A", "♭B", "B" };

        // midiOverride: during a drag the note model still holds the pre-drag pitch
        // (it commits on mouse-up), so the drag handler passes the pitch the drag
        // currently entails; hover calls leave it null and read the note itself.
        private void ShowHoverLabel(ZyNote note, Rectangle rect, int? midiOverride = null)
            => ShowHoverLabelStack(new List<(ChannelEvent, Rectangle)> { (note, rect) }, midiOverride);

        // Shows one label entry per event in the given list, stacked vertically in
        // the list's order — callers pass the events topmost-in-Z first, so the
        // top entry names the event whose rectangle is the visible one. Each entry
        // carries its own event's channel color as its background. The whole stack
        // sits above the first event's rectangle. midiOverride applies to the
        // first entry only (it exists for the single-note drag path).
        private void ShowHoverLabelStack(IReadOnlyList<(ChannelEvent Event, Rectangle Rect)> entries, int? midiOverride = null)
        {
            if (HoveredNoteLabelHost == null) return;
            if (entries.Count == 0)
            {
                HideHoverLabel();
                return;
            }

            HoveredNoteLabelHost.Children.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                var (evt, rect) = entries[i];
                Border entry;
                if (evt is ZyNote note)
                {
                    ulong? chordDuration = rect.Tag is ZyChord entryChord ? entryChord.MetricChronons : null;
                    entry = BuildHoverLabelEntry(note, rect.Stroke, i == 0 ? midiOverride : null, chordDuration);
                }
                else
                {
                    // A rest's or an artifact's rectangle carries no channel colour
                    // (its bars are white or gray, its gaps transparent), so the
                    // plate takes the channel's stroke brush directly.
                    entry = BuildHoverNonNoteEntry(evt, GetChannelStroke(evt.Channel));
                }
                if (i > 0) entry.Margin = new Thickness(0, 2, 0, 0);
                // Each plate is clickable while the stack is Shift-pinned:
                // clicking one selects its event and makes it the new top
                // (HoverStackEntry_Click, D372).
                // Unpinned, the overlay canvas is not hit-testable, so the
                // handler never fires and hover behaves as before.
                entry.Tag = i;
                entry.Cursor = Cursors.Hand;
                entry.MouseLeftButtonDown += HoverStackEntry_Click;
                HoveredNoteLabelHost.Children.Add(entry);
            }

            HoveredNoteLabelHost.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double labelW = HoveredNoteLabelHost.DesiredSize.Width;
            double labelH = HoveredNoteLabelHost.DesiredSize.Height;

            var anchor = entries[0].Rect;
            double rectLeft = Canvas.GetLeft(anchor);
            double rectTop = Canvas.GetTop(anchor);

            double labelLeft = Math.Max(0, rectLeft + anchor.Width / 2.0 - labelW / 2.0);
            double labelTop = Math.Max(0, rectTop - labelH - 18);

            Canvas.SetLeft(HoveredNoteLabelHost, labelLeft);
            Canvas.SetTop(HoveredNoteLabelHost, labelTop);
            HoveredNoteLabelHost.Visibility = Visibility.Visible;
        }

        // Builds one hover-label entry: a bordered plate holding the note's
        // duration glyph, letter name, accidental and octave. The plate's
        // background takes the note rectangle's stroke — its channel color — so
        // stacked entries stay tellable apart by channel.
        private Border BuildHoverLabelEntry(ZyNote note, Brush? channelStroke, int? midiOverride, ulong? durationOverride = null)
        {
            var label = NewHoverLabelText();

            int midi = midiOverride ?? note.MidiNoteNum;
            var names = note.Accidental == Models.Accidental.Sharp
                ? PitchClassSharpNames : PitchClassFlatNames;
            string pitchName = names[midi % 12];
            int octave = midi / 12 - 1;

            // The name tables prepend the accidental (e.g. "♯C"). Split it off so it
            // can sit as a superscript on the RIGHT, directly above the octave —
            // instead of being prepended on the left.
            string accidental = pitchName.Length > 1 ? pitchName.Substring(0, 1) : string.Empty;
            string letter = pitchName.Length > 1 ? pitchName.Substring(1) : pitchName;

            // Lead with the note value itself — the duration glyph — ahead of the
            // pitch name and octave. A-metric notes carry no metric duration, so
            // there is no glyph to prepend for them (the label stays name-only).
            bool ametric = GetPianoRollViewModel()?.IsActiveAssetAmetric == true;
            ulong? shownDuration = durationOverride ?? note.MetricChronons;
            if (!ametric && shownDuration is > 0)
            {
                string durGlyph = ChrononTime.ToMetricLength(shownDuration.Value).GetUnicodeSymbol();
                if (!string.IsNullOrEmpty(durGlyph))
                    label.Inlines.Add(new Run(durGlyph + " "));
            }

            label.Inlines.Add(new Run(letter));

            if (accidental.Length > 0)
            {
                // Right-hand vertical stack at one x-position: accidental on top
                // (reads as a superscript), octave below it (subscript).
                var rightStack = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(1, 0, 0, 0),
                };
                rightStack.Children.Add(new TextBlock
                {
                    Text = accidental,
                    FontSize = 9,
                    FontWeight = FontWeights.Bold,
                    Foreground = label.Foreground,
                    Margin = new Thickness(0, 0, 0, -2),
                });
                rightStack.Children.Add(new TextBlock
                {
                    Text = octave.ToString(),
                    FontSize = 9,
                    FontWeight = FontWeights.Bold,
                    Foreground = label.Foreground,
                    Margin = new Thickness(0, -2, 0, 0),
                });
                label.Inlines.Add(new InlineUIContainer(rightStack) { BaselineAlignment = BaselineAlignment.Center });
            }
            else
            {
                label.Inlines.Add(new Run(octave.ToString()) { FontSize = 10, BaselineAlignment = BaselineAlignment.Subscript });
            }
            return WrapHoverPlate(label, channelStroke);
        }

        // Builds one hover-label entry for a REST or an ARTIFACT (D371 and its first
        // amendment, his orders 2026-10-17: "note info on hover should show both rests
        // and notes that are being hovered over"; "It should show the rests and the
        // notes that are active at that point", said of a MIDI import's gray bars,
        // which are artifacts): the rest glyph of its length — rests and artifacts
        // are the same shapes in different colours, so the glyph serves both — then
        // the word "rest" or "artifact". An a-metric event, or one in an a-metric
        // asset, has no metric length to draw, so its plate reads the word alone. The
        // plate's background is the event's channel colour, as a note's is.
        private Border BuildHoverNonNoteEntry(ChannelEvent evt, Brush? channelStroke)
        {
            var label = NewHoverLabelText();
            bool ametric = evt is ZyAMRest or ZyAMArtifact || GetPianoRollViewModel()?.IsActiveAssetAmetric == true;
            if (!ametric && evt.MetricChronons is > 0)
            {
                string glyph = ChrononTime.ToMetricLength(evt.MetricChronons.Value).GetUnicodeRestSymbol();
                if (!string.IsNullOrEmpty(glyph))
                    label.Inlines.Add(new Run(glyph + " "));
            }
            label.Inlines.Add(new Run(evt is ZyArtifact or ZyAMArtifact ? "artifact" : "rest"));
            return WrapHoverPlate(label, channelStroke);
        }

        // The text block every hover-label entry is set in.
        private static TextBlock NewHoverLabelText() => new TextBlock
        {
            Foreground = Brushes.Black,
            FontWeight = FontWeights.Bold,
            FontSize = 16,
            FontFamily = new FontFamily("Segoe UI Symbol, Segoe UI Emoji, Arial Unicode MS"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // The plate around one hover-label entry. Its BACKGROUND is the event's
        // channel color (his order 2026-08-18, replacing the gray plate with a
        // channel-colored border), so each entry in a stack identifies its channel
        // at a glance.
        private static Border WrapHoverPlate(TextBlock label, Brush? channelStroke) => new Border
        {
            Background = channelStroke ?? new SolidColorBrush(Color.FromRgb(0x91, 0x91, 0x91)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x60, 0x60, 0x60)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(4, 2, 4, 2),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = label,
        };

        private void HideHoverLabel()
        {            if (_hoverStackPinned) UnpinHoverStack();
            if (HoveredNoteLabelHost == null) return;
            if (HoveredNoteLabelHost.Visibility != Visibility.Collapsed)
            {
                HoveredNoteLabelHost.Visibility = Visibility.Collapsed;
            }
        }

        #endregion

        #region Box Selection

        private void StartBoxSelection(Point startPoint)
        {
            _isBoxSelecting = true;
            _boxSelectStart = startPoint;

            // Create selection rectangle
            _selectionBox = new Rectangle
            {
                Stroke = new SolidColorBrush(Color.FromRgb(0, 200, 255)),
                StrokeThickness = 2,
                Fill = new SolidColorBrush(Color.FromArgb(30, 0, 200, 255)),
                StrokeDashArray = new DoubleCollection { 4, 2 }
            };

            NotesCanvas.Children.Add(_selectionBox);
            Canvas.SetLeft(_selectionBox, startPoint.X);
            Canvas.SetTop(_selectionBox, startPoint.Y);
            _selectionBox.Width = 0;
            Canvas.SetTop(_selectionBox, startPoint.Y);
            _selectionBox.Height = 0;

            NotesCanvas.CaptureMouse();
        }

        private void UpdateBoxSelection(Point currentPoint)
        {
            if (_selectionBox == null) return;

            double x = Math.Min(_boxSelectStart.X, currentPoint.X);
            double y = Math.Min(_boxSelectStart.Y, currentPoint.Y);
            double width = Math.Abs(currentPoint.X - _boxSelectStart.X);
            double height = Math.Abs(currentPoint.Y - _boxSelectStart.Y);

            Canvas.SetLeft(_selectionBox, x);
            Canvas.SetTop(_selectionBox, y);
            _selectionBox.Width = width;
            _selectionBox.Height = height;
        }

        private void CompleteBoxSelection()
        {
            if (_selectionBox == null) return;

            try
            {
                // Get selection bounds
                double left = Canvas.GetLeft(_selectionBox);
                double top = Canvas.GetTop(_selectionBox);
                double right = left + _selectionBox.Width;
                double bottom = top + _selectionBox.Height;

                // Find all events (notes, rests, artifacts) within the selection box.
                // Rests and artifacts are anchored visually to the most recent note pitch
                // on their channel, mirroring RenderNotes's traversal.
                var vm = GetPianoRollViewModel();
                IEnumerable<ChannelEvent> allEvents;

                if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
                {
                    // In input mode, select from workspace
                    allEvents = vm.InputWorkspace.GetAllEvents();
                }
                else if (Composition != null)
                {
                    // In view mode, select from composition
                    allEvents = Composition.Measures.SelectMany(m => m.GetAllEvents());
                }
                else
                {
                    allEvents = Enumerable.Empty<ChannelEvent>();
                }

                var set = ChannelIndices != null ? new HashSet<int>(ChannelIndices) : null;

                // His report 2026-12-07 ("When I solo a line and then group select, the group
                // select selects non-soloed lines as well. That should not be the case."):
                // while a solo runs (D183), the box takes events of the soloed voices only.
                // Solo belongs to a composition; an asset being made has none.
                HashSet<int>? soloed = null;
                bool selectingInWorkspace = vm != null && vm.IsInputMode && vm.InputWorkspace != null;
                if (!selectingInWorkspace && Composition != null)
                {
                    var running = Composition.SoloedChannelIndices();
                    if (running.Count > 0) soloed = running;
                }

                // Filter to events within bounds. Iterate in render order so rest/artifact
                // anchor pitches match the visible row.
                double pxPerChronon = GetPixelsPerChronon();
                if (pxPerChronon <= 0) pxPerChronon = 1e-12;
                double rowH = NoteHeight * VerticalScale;

                var orderedEvents = allEvents
                    .Where(evt => evt.MetricChronons.HasValue)
                    .Where(evt => set == null || set.Contains(evt.Channel))
                    .Where(evt => soloed == null || soloed.Contains(evt.Channel))
                    .OrderBy(evt => evt.AbsoluteStartTime)
                    .ThenBy(evt => evt.Channel)
                    .ToList();

                var lastNotePitchByChannel = new Dictionary<int, int>();

                foreach (var evt in orderedEvents)
                {
                    int anchorMidi;
                    if (evt is ZyNote note)
                    {
                        anchorMidi = note.MidiNoteNum;
                        lastNotePitchByChannel[note.Channel] = anchorMidi;
                    }
                    else if (evt is ZyRest)
                    {
                        if (!lastNotePitchByChannel.TryGetValue(evt.Channel, out anchorMidi))
                            continue; // No anchor yet; rest is not visually rendered.
                    }
                    else if (evt is ZyArtifact)
                    {
                        if (!lastNotePitchByChannel.TryGetValue(evt.Channel, out anchorMidi))
                            anchorMidi = FindFallbackAnchorPitch(evt.Channel, lastNotePitchByChannel);
                    }
                    else
                    {
                        continue;
                    }

                    if (anchorMidi < VisiblePitchMin || anchorMidi > VisiblePitchMax) continue;

                    int idx = VisiblePitchMax - anchorMidi;
                    double evtTop = idx * rowH + 1;
                    double evtLeft = evt.AbsoluteStartTime * pxPerChronon;
                    double evtRight = evtLeft + (evt.MetricChronons!.Value * pxPerChronon);
                    double evtBottom = evtTop + rowH - 2;

                    // Check if event overlaps with selection box
                    bool overlaps = !(evtRight < left || evtLeft > right || evtBottom < top || evtTop > bottom);
                    if (overlaps)
                    {
                        _selectedEvents.Add(evt);
                    }
                }

                // Re-render to show selected notes
                RenderNotes();
                CopyBoxTrace($"box selection: {_selectedEvents.Count} event(s) selected");   // TEMPORARY, with the other [COPYBOX] lines

                // D452 first amendment: an open Event Data window turns to the group.
                SyncEventDialogToSelection(null);
            }
            finally
            {
                // Clean up selection box
                if (_selectionBox != null)
                {
                    NotesCanvas.Children.Remove(_selectionBox);
                    _selectionBox = null;
                }

                _isBoxSelecting = false;
                NotesCanvas.ReleaseMouseCapture();
            }
        }

        /// <summary>
        /// Opens the resource creation dialog for the current selection.
        /// </summary>
        public void CreateResourceFromSelection()
        {
            if (!_selectedEvents.OfType<ZyNote>().Any())
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("No notes selected. Use Shift+drag to select notes.", "No Selection",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var vm = GetPianoRollViewModel();
            Composition? compositionContext = Composition;

            // If no composition but we have an InputWorkspace, create a temporary composition context
            if (compositionContext == null && vm?.InputWorkspace != null)
            {
                // Create a minimal composition from the workspace for resource creation
                compositionContext = new Composition(
                    surfaceChannelCount: vm.InputWorkspace.ChannelCount,
                    initialMeasureCount: vm.InputWorkspace.MeasureCount
                );
                compositionContext.TicksPerQuarterNote = vm.InputWorkspace.TicksPerQuarterNote;

                // Copy measures from workspace
                for (int i = 0; i < vm.InputWorkspace.Measures.Count; i++)
                {
                    if (i < compositionContext.Measures.Count)
                    {
                        var workspaceMeasure = vm.InputWorkspace.Measures[i];
                        var compMeasure = compositionContext.Measures[i];
                        // Assign meter by ID instead of direct meter object
                        if (workspaceMeasure.MeterId != null)
                        {
                            compMeasure.MeterId = workspaceMeasure.MeterId;
                        }
                        compMeasure.StartTime = workspaceMeasure.StartTime;
                        compMeasure.Duration = workspaceMeasure.Duration;
                    }
                }
            }

            if (compositionContext == null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("No composition or workspace available for resource creation.", "No Context",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var dialog = new ResourceCreationDialog(_selectedEvents.OfType<ZyNote>().ToList(), compositionContext)
                {
                    Owner = Window.GetWindow(this)
                };

                if (dialog.ShowDialog() == true && dialog.CreatedResource != null)
                {
                    // TODO: Register the resource in the ResourceRegistry
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Resource '{dialog.CreatedResource.Label}' created successfully!\n\n" +
                                   "Note: Resource registration not yet implemented.",
                                   "Success", MessageBoxButton.OK, MessageBoxImage.Information);

                    // Clear selection after resource creation
                    ClearSelection();
                    RenderNotes();
                }
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Error creating resource: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region Input Mode Helpers

        private void TryCreateNoteAtClick(Point clickPosition, PianoRollViewModel vm)
        {
            // Resolve the ACTIVE document (asset workspace OR composition) and place the note there. Note
            // creation behaves identically in either surface for a given channel kind — one placer, one set
            // of overlap rules (NotePlacement). Parallel to the marker-placement fix.
            var (measures, channelCount) = DocumentToWriteIn(vm);
            if (measures == null)
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "NotePlacement", "Ctrl-click note ignored: no active document (composition or asset).");
                return;
            }

            try
            {
                // MIDI pitch from Y position.
                double rowH = NoteHeight * VerticalScale;
                int rowIndex = Math.Clamp((int)(clickPosition.Y / rowH), 0, VisiblePitchCount - 1);
                int midiPitch = VisiblePitchMax - rowIndex;

                // Chronon from X, render-consistent (the same pxPerChronon the crosshair + markers use, so
                // the note lands where the cursor shows), then quantize to the snap grid.
                double pxPerChronon = GetPixelsPerChronon();
                ulong rawChronons = pxPerChronon > 0 ? (ulong)Math.Max(0.0, clickPosition.X / pxPerChronon) : 0UL;
                int g = vm.SnapToGridDivision > 0 ? vm.SnapToGridDivision : 16;
                ulong gridSize = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)Math.Max(1, g);
                ulong quantizedChronons = gridSize > 0 ? (rawChronons / gridSize) * gridSize : rawChronons;

                // Target channel = first channel in this lane's ChannelIndices (Foundation as fallback).
                int targetChannel = ChannelIndices != null && ChannelIndices.Count > 0 ? ChannelIndices[0] : 0;
                CreateNoteAt(measures, channelCount, quantizedChronons, midiPitch, targetChannel, vm);
            }
            catch (Exception ex)
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "NotePlacement", $"Error creating note: {ex.Message}");
            }
        }

        /// <summary>
        /// Writes the note a Ctrl+click asks for — the keypad's armed length, velocity 80 — one
        /// undo step, split at the bar lines it crosses, drawn and sounded. D562: the Notation's
        /// Ctrl+click comes here too, with the time and pitch read from the engraving. Null when
        /// the placer wrote nothing.
        /// </summary>
        private ZyNote? CreateNoteAt(IReadOnlyList<Measure> measures, int channelCount, ulong quantizedChronons,
            int midiPitch, int targetChannel, PianoRollViewModel vm)
        {
            try
            {
                MetricLength duration = vm.SelectedNoteDuration;

                // ISS-147: record the placement, including whatever the placer
                // displaces and whatever the bar-line split adds.
                var edit = BeginEdit("Create note", targetChannel);

                var note = NotePlacement.PlaceNote(
                    measures, channelCount, quantizedChronons, midiPitch, duration, velocity: 80, channel: targetChannel);

                if (note == null)
                {
                    edit?.Abandon();
                    Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                        "NotePlacement",
                        $"Note not created at {quantizedChronons} chronons on channel {targetChannel} (out of bounds or missing bar).");
                    return null;
                }

                // One concise line to the Inspector so note creation is visible live (replaces the old
                // ~20-line Debug.WriteLine dump that vanished into the system debug console).
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "NotePlacement",
                    $"Note placed: ch {targetChannel}, MIDI {midiPitch}, chronon {quantizedChronons}, dur {duration}.");

                // If the new note crosses bar lines on a metric channel, split it into tied segments.
                try { SplitNoteAtBarLinesIfMetric(note); } catch { }

                edit?.Commit();

                // Render immediately; adding the first note also brings the transport back if it was hidden.
                RenderNotes();
                try { GetPianoRollView()?.RefreshTransportForWorkspaceChange(); } catch { }

                // Preview the pitch.
                try
                {
                    var sound = NewPreviewSound();
                    sound.Strike(targetChannel, midiPitch, 80, unchecked((long)quantizedChronons));
                    var off = new DispatcherTimer { Interval = System.TimeSpan.FromMilliseconds(200) };
                    off.Tick += (_, _) => { off.Stop(); sound.Silence(); };
                    off.Start();
                }
                catch { }
                return note;
            }
            catch (Exception ex)
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "NotePlacement", $"Error creating note: {ex.Message}");
                return null;
            }
        }

        private PianoRollViewModel? GetPianoRollViewModel()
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

        private PianoRollView? GetPianoRollView()
        {
            try
            {
                DependencyObject? current = this;
                while (current != null)
                {
                    if (current is PianoRollView prv)
                        return prv;
                    current = VisualTreeHelper.GetParent(current);
                }
            }
            catch { }
            return null;
        }

        /// <summary>
        /// Moves the playhead to the note's start and plays a quarter-note-length preview.
        /// </summary>
        private void SeekAndPreviewNote(ZyNote note)
        {
            // Move playhead to note start
            GetPianoRollView()?.SeekToTicks(note.AbsoluteStartTime);
            PreviewNoteAudition(note);
        }

        private void PreviewNoteAudition(ZyNote note) => PreviewNotesTimed(new[] { note });

        /// <summary>
        /// Sounds <paramref name="notes"/> at their present pitches for a quarter note at the
        /// tempo, after stopping whatever the last timed preview left sounding. Used by the
        /// arrow-key steps along the lane and the Up / Down transposition — his report
        /// 2026-11-12: moving a note with the arrows sounded every pitch it passed and none
        /// stopped, so they piled into a cluster (the transposition sent a note-on per press
        /// and never a note-off).
        /// </summary>
        internal void PreviewNotesTimed(IEnumerable<ZyNote> notes)
        {
            var vm = GetPianoRollViewModel();
            int bpm = vm?.AssetTempo ?? 120;
            if (vm?.Composition is { } comp && comp.Tempo > 0)
                bpm = comp.Tempo;
            bpm = Math.Max(20, bpm);
            double quarterMs = 60000.0 / bpm;

            // Stop any prior timed preview
            StopTimedPreview();

            // Play the notes, on the outputs playback uses
            foreach (var note in notes)
            {
                int channel = PreviewSoundingChannel(note.Channel);
                int pitch = note.MidiNoteNum;
                int velocity = Math.Clamp(EffectiveVelocity(note), 1, 127);
                try
                {
                    _timedPreviewSound ??= NewPreviewSound();
                    _timedPreviewSound.Strike(note.Channel, pitch, velocity, unchecked((long)note.AbsoluteStartTime));
                }
                catch { }
                _timedPreviewNotes.Add((channel, pitch));
            }
            if (_timedPreviewNotes.Count == 0) return;

            // Schedule the note-offs after a quarter note
            _previewOffTimer = new DispatcherTimer { Interval = System.TimeSpan.FromMilliseconds(quarterMs) };
            _previewOffTimer.Tick += PreviewOffTimer_Tick;
            _previewOffTimer.Start();
        }

        private void PreviewOffTimer_Tick(object? sender, EventArgs e)
        {
            StopTimedPreview();
        }

        private void StopTimedPreview()
        {
            if (_previewOffTimer != null)
            {
                _previewOffTimer.Stop();
                _previewOffTimer.Tick -= PreviewOffTimer_Tick;
                _previewOffTimer = null;
            }
            try { _timedPreviewSound?.Silence(); } catch { }
            _timedPreviewSound = null;
            _timedPreviewNotes.Clear();
        }

        #endregion
    }
}
