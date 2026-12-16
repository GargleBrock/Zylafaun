using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Playback;
using Zylafaun.ViewModels;
using AtColor = AlphaTab.Model.Color;
using AtNote = AlphaTab.Model.Note;
using AtNoteBounds = AlphaTab.Rendering.Utils.NoteBounds;

namespace Zylafaun.Views
{
    /// <summary>
    /// The Notation tab: renders the current piano-roll content as standard music notation via
    /// alphaTab, as a document tab of the main window beside Sketch and Piano Roll, opened from
    /// View ▸ Notation (his order 2026-10-08; from its first build until then it was a separate
    /// resizable DialogLite window, NotationWindow, opened from Inspector Test Routines button 5).
    /// Metric material only (see <see cref="CompositionToAlphaTab"/>); a-metric content is
    /// quantized to the nearest notatable value and belongs on the piano roll.
    ///
    /// <para>Engine host (D395, 2026-10-23): the engraving is alphaTab's rendering engine driven
    /// by <see cref="Controls.AlphaTabEngineHost"/> on an element of ours inside our own
    /// ScrollViewer — the stock WPF control is no longer used here. The host's coordinates are
    /// the engine's page space and the overlay canvases share its cell, so the playback cursor
    /// (now drawn by this view from the bounds tables through
    /// <see cref="NotationCursorGeometry"/>), the true bar numbers and the selection marker
    /// need no offset arithmetic and scroll with the engraving.</para>
    ///
    /// <para>Deep integration (D298): the app owns all audio; the cursor is fed from
    /// <see cref="PlaybackPositionFeed"/>; the view re-renders itself when the shown content
    /// changes (via <see cref="CompositionChangeRelay"/>), marks the app's selected note, and a
    /// click on a notehead selects that note app-wide (<see cref="PianoRollViewModel.SelectedNote"/>).
    /// The playback display is a static page of whole systems (D299).</para>
    ///
    /// <para>Editing (D397, 2026-10-23): a notehead dragged up or down moves its note one staff
    /// position per half staff space, letter by letter under the key or mode in force
    /// (<see cref="StaffLetterMap"/>, <see cref="NotationPitchEdit"/>); the model is edited and
    /// the score rebuilt at every step, and the gesture is recorded for undo.</para>
    ///
    /// <para>Being a tab it takes the main window's size (a score reader benefits from widening to
    /// reflow; the tab can also be dragged out to float). The status line that was the window's
    /// chrome title is the readout at the right end of the control lane. The host opens the tab,
    /// calls <see cref="LoadFromPianoRoll"/>, and calls <see cref="Shutdown"/> when the tab closes;
    /// a standing tab re-binds itself when the roll's content source changes.</para>
    /// </summary>
    public partial class NotationView : System.Windows.Controls.UserControl, Help.HelpCard.IHelpCardHost
    {
        // Last-built score + its identity record. The map is valid only for this score;
        // every rebuild replaces both together (plan L4).
        private AlphaTab.Model.Score? _lastScore;
        private NotationBuildMap? _map;

        // What the view currently shows, for gating the cursor to the matching playback.
        private PlaybackContentSource? _renderedSource;

        // The piano-roll view-model the content came from; selection flows both ways through it.
        private PianoRollViewModel? _vm;

        // ---- static-page playback display (D299) ----
        // The playback display is a static page of whole systems; the cursor reads
        // across it and the display advances only at the page's last bar. When nothing
        // plays, the view keeps the whole-score scrolled view (my default under the
        // D298/D299 delegation; a stop leaves the finished page standing).
        private const int ScoutChunkDefault = 64;
        private bool _pageMode;                    // playback display state
        private bool _renderIsPage;                // what the current render shows
        // The score's title stands over its first page as over the whole score (2026-12-13),
        // unless the title and the first line do not both fit the view.
        private bool _titleOnFirstPage = true;
        private bool _renderHasTitle = true;       // what the current render shows
        private int _currentPage = -1;
        private readonly List<NotationPageRange> _pages = new();
        private double _pageStartChronon;
        private bool _paginationDirty;             // size/scale changed while paging
        private bool _scoutBusy;
        private int _scoutFrom;
        private int _scoutChunk = ScoutChunkDefault;
        private double? _pendingChronon;           // position awaiting page discovery

        // The bound content, snapshotted at each rebuild; pages index into these.
        private IReadOnlyList<Measure>? _measuresSnapshot;
        private IReadOnlyList<int>? _channelsSnapshot;
        private string _titleSnapshot = "";
        private string _kindSnapshot = "Composition";   // what the readout calls it: Composition or Asset
        private Func<int, string>? _nameOfSnapshot;

        // Content-change aggregation over the shown measures; debounced into one rebuild.
        private CompositionChangeRelay? _relay;
        private readonly DispatcherTimer _rebuildDebounce;

        // A slider drag (Size; Gray on the black ground) settles into ONE re-layout, run
        // shortly after the last tick (his 2026-10-23 report: a drag queued a full layout
        // per tick and the redraw "takes forever").
        private readonly DispatcherTimer _settingsDebounce;

        // The readout's standing text; " — engraving" is appended while a layout is in
        // flight so a long piece visibly works rather than seeming to ignore the change.
        private string _statusBase = "";
        private int _rendersInFlight;

        // ---- cursor (ours since D395) ----
        // Hidden until something plays; then it stands where the last position put it,
        // frozen on stop (the piano-roll playhead stays visible after a stop too), and is
        // re-placed after every layout from the stored ABSOLUTE position.
        private bool _cursorShown;
        private double? _cursorChronon;
        private long _lastPushStamp;                   // Environment.TickCount64 of last position push

        // True = black ground with white notation; false = white ground with black notation.
        private bool _blackGround;

        // Set when the selection changes; the next successful placement scrolls the
        // selected note into the viewport, then clears it (so the user's own scrolling is
        // never fought).
        private bool _scrollSelectionIntoView;

        // The rendered notes now engraved in the selection color (every tied segment of the
        // selected note), valid for _lastScore only — replaced at every build, as the map is.
        private List<AtNote> _markedNotes = new();

        // Guards the settings write while the Gray slider is being seeded from the store. True
        // from the start (2026-12-05): the slider's value in the XAML, set while the view is
        // being built, would otherwise be written to the store as if moved by hand, putting the
        // saved value back to the XAML's before it was read.
        private bool _seedingGraySlider = true;

        // The content margin around the host inside the scroll viewer (NotationContent's
        // Margin in the XAML): scroll offsets and the host's coordinates differ by it.
        private const double ContentMargin = 12.0;

        // ---- pitch drag (D397) ----
        // A press on a notehead selects it (D298) and arms a drag: the pointer's vertical
        // distance, in staff positions, moves the note's pitch letter by letter under the key
        // or mode in force, the model edited and the score rebuilt at every step. The edit is
        // recorded for undo at the first step (a plain click records nothing) and committed
        // when the button is released.
        private NotationPitchDrag? _pitchDrag;
        private UndoableEdit? _pitchEdit;
        private StaffLetterMap? _pitchLetters;

        // The staff letters in force, per channel and bar, for the notes of one build.
        private readonly Dictionary<(int Channel, int Measure), StaffLetterMap> _lettersCache = new();

        // The clefs of each channel's staff, for one build (D408 second amendment).
        private readonly Dictionary<int, StaffClefs?> _clefsCache = new();

        public NotationView()
        {
            InitializeComponent();

            // The ⊝ button's remembered state (his order 2026-08-17, following D123's
            // per-dialog rule): this tab is its own help-card context, keyed by its type
            // name exactly as a DialogLite is, so it opens the way it was last left.
            HelpCardsHidden = Zylafaun.Services.Settings.HelpCardVisibility.IsHiddenFor(HelpCardSettingKey);
            ApplyHelpCardsButtonState();

            // Seed the Gray slider from the persisted setting; thereafter the slider is the
            // live source and each change is written back to the store.
            _seedingGraySlider = true;
            var shared = new Zylafaun.Services.Settings.SharedSettingsStore().Load();
            var pct = shared.NotationDarkFontGrayPercent;
            GraySlider.Value = Math.Clamp(pct, GraySlider.Minimum, GraySlider.Maximum);
            GrayReadout.Text = $"{Math.Round(GraySlider.Value)}%";
            _seedingGraySlider = false;

            // D564: the Advance list starts at the saved choice (page turn or zip).
            SeedAdvance(shared.NotationAdvance);

            _rebuildDebounce = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = System.TimeSpan.FromMilliseconds(200)
            };
            _rebuildDebounce.Tick += (_, _) => { _rebuildDebounce.Stop(); RebuildContent(); };

            _settingsDebounce = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = System.TimeSpan.FromMilliseconds(150)
            };
            _settingsDebounce.Tick += (_, _) => { _settingsDebounce.Stop(); ApplyRender(); };

            // A layout landed (full render, partial update, resize): the overlays are
            // re-placed from the fresh bounds.
            NotationHost.RenderFinished += (_, _) => OnRenderFinishedUi();
            // D415 eighth amendment: a change of width re-folds the score; its place is kept.
            NotationHost.WidthChanging += (_, _) => NoteReflowAnchor();
            NotationHost.Error += (_, ex) =>
            {
                _rendersInFlight = 0;
                SetStatus(_statusBase);
                TraceLogger.LogInspectorEvent("Notation", "alphaTab error: " + ex);
            };

            // A size change alters how many systems fit a page; repagination happens on
            // the next playback frame rather than mid-layout.
            SizeChanged += (_, _) => { if (_pageMode) _paginationDirty = true; };

            // Click selection is resolved HERE, from the raw point over the bounds
            // tables — not through alphaTab's own click lookups (its note test is a
            // zero-tolerance rectangle and its beat search ignores Y, which selected
            // notes on the wrong staff and never on an accidental — his 2026-09-08
            // reports). The host's coordinates are the bounds' coordinates. The same press
            // arms the pitch drag (D397); the pointer is captured until the button is released.
            NotationHost.MouseLeftButtonDown += (_, e) =>
            {
                var at = e.GetPosition(NotationHost);
                // D569: Copy or Move waiting for the click that names where the selection goes.
                if (PlaceAt(at)) { e.Handled = true; return; }
                // D566: a press in the span lane above a line is the lane's, whatever the keys.
                if (SpanLanePress(at, Keyboard.Modifiers, e.ClickCount)) { e.Handled = true; return; }
                bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
                bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
                // D408 tenth and eleventh amendments: the left button held on a key signature
                // shows its name above the staff until the release, and on a mode's letter the
                // mode's sharps or flats in the letter's place.
                if (!shift && !ctrl && BeginSignatureHoldAt(at)) { e.Handled = true; return; }
                // D569: Ctrl let go without its key-up reaching this view (the keyboard was elsewhere).
                if (_boxSelecting && !ctrl) AbandonCtrlSelection();
                // D562 first amendment (7b): a double-click on a chord's notehead selects that
                // one note of the chord and arms its drag up or down; a press on the note so
                // selected drags it again (D178).
                if (!shift && !ctrl)
                {
                    if (e.ClickCount == 2 && SelectChordToneAt(at)) { e.Handled = true; return; }
                    if (e.ClickCount == 1 && BeginSelectedToneDragAt(at)) { e.Handled = true; return; }
                }
                // D562: off the noteheads, a whole tuplet's bracket removes it (after asking), and
                // above a bar's top staff, where its number stands, a double-click opens the bar
                // signatures window (a single click there leaves the selection alone).
                if (!shift && !ctrl && !OnANotehead(at))
                {
                    if (RemoveTupletAt(at)) { e.Handled = true; return; }
                    if (BarAboveStaffAt(at) != null)
                    {
                        if (e.ClickCount == 2) OpenBarSignaturesAt(at);
                        e.Handled = true;
                        return;
                    }
                }
                // D562: Ctrl on a notehead arms a copy onto another staff; off them, a Ctrl+click
                // makes a note. D569: off them a Ctrl drag draws a box (the note is made only when
                // the button comes up without a drag), and between the boxes of a Ctrl selection
                // every Ctrl press is another box, or a click that adds the note under it.
                if (ctrl && !shift)
                {
                    if (_boxSelecting) { if (BeginCtrlBoxPress(at)) e.Handled = true; return; }
                    if (BeginCopyPressAt(at) || BeginCtrlBoxPress(at)) e.Handled = true;
                    return;
                }
                // C124 second amendment (2026-11-08, his "I can't select rests in the
                // notation window"): a double-click on a rest turns it into a note, as the
                // roll's Event Data window does (D452); a single click selects it.
                if (e.ClickCount == 2 && !shift && RestAt(at) is { } restToChange)
                {
                    CancelSelectionPress();
                    ChangeRestToNote(restToChange);
                    e.Handled = true;
                    return;
                }
                // D460 third amendment (his order 2026-12-15): a double-click on a note opens the
                // Event Data window, as in the piano roll.
                if (e.ClickCount == 2 && !shift && !ctrl && OpenEventDataAt(at)) { e.Handled = true; return; }
                // D561: a press on a notehead selects it (Shift adds it) and arms the pitch
                // drag; a press off the noteheads becomes a box when dragged, else a click.
                if (BeginPressAt(at, shift)) e.Handled = true;
            };
            NotationHost.MouseMove += (_, e) =>
            {
                // D569: Ctrl let go while the keyboard was elsewhere ends a Ctrl selection here.
                if (_boxSelecting && _selectionPress == null && !CtrlHeld()) EndCtrlSelectionByKey();
                if (_placing != null) ShowPlacingAt(e.GetPosition(NotationHost));   // D569
                else if (_spanEndDragging) MoveSpanEndDragTo(e.GetPosition(NotationHost));   // D566
                else if (_toneDrag != null) MoveToneDragTo(e.GetPosition(NotationHost).Y);   // D562 first amendment
                else if (_staffDrag != null) MoveStaffDragTo(e.GetPosition(NotationHost));   // D562
                else if (_pitchDrag != null) MovePitchDragTo(e.GetPosition(NotationHost).Y);
                else if (_selectionPress != null) MoveSelectionPressTo(e.GetPosition(NotationHost));
                else ShowSpanLanePointer(e.GetPosition(NotationHost));   // D566
            };
            NotationHost.MouseLeftButtonUp += (_, e) =>
            {
                if (_heldSignatureBar != null) { EndSignatureHold(); e.Handled = true; }   // D408 tenth amendment
                else if (_spanEndDragging) { EndSpanEndDrag(); e.Handled = true; }   // D566
                else if (_toneDrag != null) { EndToneDrag(); e.Handled = true; }
                else if (_staffDrag != null) { EndStaffDrag(released: true); e.Handled = true; }
                else if (_pitchDrag != null) { EndPitchDrag(released: true); e.Handled = true; }
                else if (_selectionPress != null) { EndSelectionPress(); e.Handled = true; }
            };
            NotationHost.LostMouseCapture += (_, _) => { EndSignatureHold(); EndSpanEndDrag(); EndToneDrag(); EndPitchDrag(); CancelSelectionPress(); CancelStaffDrag(); };
            // D562: the right button released on a notehead or a rest's sign opens the roll's
            // menu for it, above a bar's top staff the Add bars window; elsewhere it clears the
            // selection, as on the roll's grid (D561).
            NotationHost.MouseRightButtonUp += (_, e) =>
            {
                // D569: a right-click gives up a Copy or Move waiting for its click.
                if (_placing != null)
                {
                    EndPlacing();
                    Say("Copy / Move given up; nothing changed.");
                    e.Handled = true;
                    return;
                }
                // D566: in the span lane, the roll's span menu.
                if (SpanLaneRightClick(e.GetPosition(NotationHost))) { e.Handled = true; return; }
                if (RightClickAt(e.GetPosition(NotationHost))) e.Handled = true;
            };

            // D419 third amendment: the cursor's grab drags the cursor (its own capture,
            // so a drag that passes over a notehead never arms the pitch drag).
            CursorGrab.MouseLeftButtonDown += (_, e) =>
            {
                if (!BeginCursorDrag()) return;
                if (!CursorGrab.CaptureMouse()) { _cursorDragging = false; return; }
                e.Handled = true;
            };
            CursorGrab.MouseMove += (_, e) =>
            {
                if (!_cursorDragging) return;
                MoveCursorDragTo(e.GetPosition(NotationHost));
                e.Handled = true;
            };
            CursorGrab.MouseLeftButtonUp += (_, e) =>
            {
                if (!_cursorDragging) return;
                EndCursorDrag();
                CursorGrab.ReleaseMouseCapture();
                e.Handled = true;
            };
            CursorGrab.LostMouseCapture += (_, _) => EndCursorDrag();

            // Ctrl+Z undoes and Ctrl+Shift+Z redoes here as in the piano roll and the sketch
            // (D199), in the one history, wherever the view stands — its own window, the
            // docking Notation, the Notation tab (his report 2026-10-30: "undo and redo do not
            // work in the notation window"). A press anywhere on the view takes the keyboard,
            // so the keys arrive here once the score has been clicked.
            Focusable = true;
            FocusVisualStyle = null;
            PreviewMouseDown += (_, _) => { if (!IsKeyboardFocusWithin) Keyboard.Focus(this); };
            PreviewKeyDown += OnEditHistoryKey;
            PreviewKeyDown += OnArrowKey;   // D539 second amendment
            PreviewKeyDown += OnBoxMenuKey;     // D569: Esc gives up Copy / Move
            PreviewKeyDown += OnSelectionKey;   // D561: Esc clears the selection
            PreviewKeyUp += OnBoxSelectKeyUp;   // D569: Ctrl let go ends a Ctrl selection
            PreviewKeyDown += OnRollEditKey;    // D562: Delete
            HookPointer();                      // D579: the crosshair; Space is PointerPlaceKeys'

            PlaybackPositionFeed.Instance.PositionChanged += OnPlaybackPosition;
            HookSpanLane();   // D566: the edit span drawn in the lanes whenever it changes
        }

        /// <summary>
        /// D539 second amendment (his report 2026-11-28: "Nor does a selected note in the
        /// notation window respond to the arrow keys in the same manner as the piano roll"):
        /// with a note, a rest or an artifact selected (here or in the roll — it is one
        /// selection), the arrow keys act on it through the roll exactly as in the roll: Up and
        /// Down move the selected notes a semitone, Shift+Up and Shift+Down move the selection
        /// one channel, Left and Right step it in time. The keyboard stays here. With nothing
        /// selected, or during a pitch drag, the keys are left to the view.
        /// </summary>
        private void OnArrowKey(object sender, KeyEventArgs e)
        {
            if (e.Handled || _pitchDrag != null) return;
            if (e.Key is not (Key.Up or Key.Down or Key.Left or Key.Right)) return;
            var mods = Keyboard.Modifiers;
            if (mods != ModifierKeys.None && mods != ModifierKeys.Shift) return;
            var key = e.Key;
            bool taken = false;
            RollCall(m => taken = m.RollArrowKey(key, mods == ModifierKeys.Shift), "Handing an arrow key to the piano roll");
            if (taken) e.Handled = true;
        }

        /// <summary>Ctrl+Z and Ctrl+Shift+Z on the one edit history; an empty history says so
        /// in the Inspector log (ISS-147). Not during a pitch drag, whose edit is still open.</summary>
        private void OnEditHistoryKey(object sender, KeyEventArgs e)
        {
            if (e.Handled || e.Key != Key.Z || !Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
            e.Handled = true;
            if (_pitchDrag != null) return;
            var history = Zylafaun.Services.UndoRedoManager.Instance;
            if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                if (history.CanUndo) history.Undo();
                else TraceLogger.LogInspectorEvent("EditHistory", "Nothing to undo.");
            }
            else
            {
                if (history.CanRedo) history.Redo();
                else TraceLogger.LogInspectorEvent("EditHistory", "Nothing to redo.");
            }
        }

        /// <summary>
        /// True when the score shown is completely drawn — no rebuild or layout on its way and
        /// every system in view painted. The change between the Notation window and the
        /// docking Notation (D415 fifth amendment) keeps its still picture up until then.
        /// </summary>
        public bool IsDrawn => !_rebuildDebounce.IsEnabled && NotationHost.IsSettled;

        /// <summary>
        /// Releases everything the view holds outside itself — the playback feed
        /// subscription, the content relay, the view-model subscription, the engine
        /// thread — so a closed tab leaves nothing behind. The host calls this from the
        /// tab's Closed event (the window's own Closed event did this while the notation
        /// was a window).
        /// </summary>
        public void Shutdown()
        {
            // C124 third amendment (2026-11-08, his "Closing the Notation window no longer
            // ends the stop"): a hot-spot stop standing when the Notation closes stays
            // standing — the main window keeps it and shows it again in the next Notation
            // opened on the same piece. (Before: answered "Stop", ending the Audit.)
            ClearHotSpot();
            PlaybackPositionFeed.Instance.PositionChanged -= OnPlaybackPosition;
            UnhookSpanLane();   // D566
            EndZip(keepRoom: false);   // D564: lets go of the drawn-frame event a slide holds
            _pitchEdit?.Abandon();
            _pitchEdit = null;
            _pitchDrag = null;
            _rebuildDebounce.Stop();
            _settingsDebounce.Stop();
            _relay?.Dispose();
            _relay = null;
            if (_vm != null) { _vm.PropertyChanged -= OnVmPropertyChanged; }
            _vm = null;
            NotationHost.Dispose();
        }

        // ------------------------------------------------------------------ help

        /// <summary>The lane's "?" button: overview of the Notation tab's function.</summary>
        private void HelpButton_Click(object sender, System.Windows.RoutedEventArgs e)
            => Help.HelpService.Show("notation", System.Windows.Window.GetWindow(this));

        /// <summary>
        /// Whether THIS tab's help cards are turned off. The tab is its own help-card
        /// context, exactly as a DialogLite is one (D123): silencing reaches the cards
        /// on this tab's controls and nothing else.
        /// </summary>
        public bool HelpCardsHidden { get; private set; }

        /// <summary>The name this tab's help-card choice is remembered under — its own
        /// type, the same rule <c>DialogLiteWindow.HelpCardSettingKey</c> applies.</summary>
        private string HelpCardSettingKey => GetType().FullName ?? GetType().Name;

        /// <summary>The ⊝ button TOGGLES this tab's help cards: a click turns them off,
        /// closing any card now showing; the next click turns them back on. The choice
        /// persists, so the tab opens the way it was last left.</summary>
        private void HelpCardsButton_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            HelpCardsHidden = !HelpCardsHidden;
            Zylafaun.Services.Settings.HelpCardVisibility.SetHiddenFor(HelpCardSettingKey, HelpCardsHidden);
            ApplyHelpCardsButtonState();
            if (HelpCardsHidden) Help.HelpCard.CloseCardsFor(this);

            TraceLogger.LogInspectorEvent("HelpCard",
                $"{HelpCardSettingKey}: help cards {(HelpCardsHidden ? "hidden" : "shown")}");
        }

        // The ⊝ button's tooltip names what a CLICK would do — the DialogLite chrome's
        // pair of words, so the symbol reads one way everywhere — and the glyph carries
        // the state the D123 way: LightTeal while the cards show, white once hidden.
        private void ApplyHelpCardsButtonState()
        {
            HelpCardsButton.ToolTip = HelpCardsHidden
                ? Dialogs.DialogLiteWindow.EnableHelpCardsTooltip
                : Dialogs.DialogLiteWindow.DisableHelpCardsTooltip;
            HelpCardsButton.Foreground = HelpCardsHidden
                ? System.Windows.Media.Brushes.White
                : (TryFindResource("LightTeal") as System.Windows.Media.Brush
                   ?? System.Windows.Media.Brushes.White);
        }

        // ------------------------------------------------------------------ binding

        /// <summary>
        /// Binds the view to whatever the piano roll currently shows, using the app's standard
        /// mode gate (asset workspace vs composition), renders it, and from then on keeps itself
        /// current: edits to the shown content re-render automatically, and a switch of the
        /// roll's content (another composition loaded, the roll cleared, asset mode entered or
        /// left) re-binds — until <see cref="Shutdown"/> or this is called again.
        /// </summary>
        public void LoadFromPianoRoll(PianoRollViewModel? vm)
        {
            if (_vm != null) { _vm.PropertyChanged -= OnVmPropertyChanged; }
            _vm = vm;
            if (_vm != null) { _vm.PropertyChanged += OnVmPropertyChanged; }

            BindContent();
        }

        // Points the content relay at the roll's current source (asset workspace or
        // composition) and renders it from the whole-score view.
        private void BindContent()
        {
            var vm = _vm;

            // C118: a hot-spot stop belongs to the incomplete piece it was shown on; when
            // the roll moves to another composition the stop is answered "Stop" and goes.
            if (_hotSpot is { } standing && !ReferenceEquals(vm?.Composition, standing.Composition))
            {
                standing.Decide(Controls.HotSpotChoice.Stop);
                ClearHotSpot();
            }

            _relay?.Dispose();
            _relay = null;

            // A fresh bind always starts in the whole-score view (D299: the page model
            // governs the playback display; entering it happens on the first playing frame).
            _pageMode = false;
            InvalidatePagination();
            EndZip(keepRoom: false);   // D564: the zip's cover and room belonged to the last piece
            // D419: the line starts at the roll's cursor; it is placed, and scrolled into view
            // (first amendment), once the score has drawn.
            _cursorShown = vm != null;
            _cursorChronon = vm?.CursorChronon;
            PlaceCursor();
            _scrollCursorIntoView = vm != null;   // after: the render about to land does it

            if (vm == null) { ShowNothing("Notation — no piano-roll view-model"); return; }

            if (vm.IsAssetMode && vm.InputWorkspace != null)
                _relay = new CompositionChangeRelay(vm.InputWorkspace.Measures);
            else if (vm.Composition != null)
                _relay = new CompositionChangeRelay(vm.Composition.Measures, vm.Composition);

            if (_relay != null)
                _relay.ContentChanged += OnContentChanged;

            RebuildContent();
        }

        // D556 (his report 2026-11-29: "Adding or changing an accidental incurs a slight
        // delay before updating"). Measured on his piece (113 bars, four staves): 340 to 400 ms
        // from the change to the drawing, 200 of them this timer's wait. A change that comes
        // alone — after a quiet moment, with no mouse button held — is drawn as soon as the
        // operation that made it has finished (FirstChangeDelay: every notice of the one
        // operation falls inside it and makes one rebuild). A change that follows another
        // within SettlingDelay, or comes while a button is held (a drag in the roll), waits
        // as before until the changes have stopped for SettlingDelay, so a stream of changes
        // makes one rebuild at its end.
        private static readonly System.TimeSpan FirstChangeDelay = System.TimeSpan.FromMilliseconds(15);
        private static readonly System.TimeSpan SettlingDelay = System.TimeSpan.FromMilliseconds(200);
        private long _lastContentChangeTicks = long.MinValue / 2;

        private void OnContentChanged(object? sender, EventArgs e)
        {
            long now = Environment.TickCount64;
            // A bulk operation (a generator writing thousands of notes) raises thousands of
            // notices; those of one clock tick (about 16 ms) restart the timer once.
            if (_rebuildDebounce.IsEnabled && now == _lastContentChangeTicks) return;
            bool quiet = now - _lastContentChangeTicks >= (long)SettlingDelay.TotalMilliseconds;
            _lastContentChangeTicks = now;
            // The first change's quick rebuild is already coming: this notice belongs to it.
            if (_rebuildDebounce.IsEnabled && _rebuildDebounce.Interval == FirstChangeDelay) return;
            bool buttonHeld = Mouse.LeftButton == MouseButtonState.Pressed || Mouse.RightButton == MouseButtonState.Pressed;
            _rebuildDebounce.Stop();
            _rebuildDebounce.Interval = quiet && !buttonHeld ? FirstChangeDelay : SettlingDelay;
            _rebuildDebounce.Start();
        }

        /// <summary>Re-extracts the bound content from the view-model and renders it —
        /// the whole score when nothing plays, the page under the cursor when the
        /// change arrived mid-playback (D299).</summary>
        private void RebuildContent()
        {
            var vm = _vm;
            if (vm == null) return;

            if (vm.IsAssetMode && vm.InputWorkspace != null)
            {
                _renderedSource = PlaybackContentSource.AssetWorkspace;
                // Asset content lives on channel 0 (may still be polyphonic — chords/cadences).
                _measuresSnapshot = vm.InputWorkspace.Measures.ToList();
                _channelsSnapshot = new[] { 0 };
                _kindSnapshot = "Asset";
                _titleSnapshot = TitleOf(vm);
                _nameOfSnapshot = _ => "Asset";
            }
            else if (vm.Composition != null)
            {
                _renderedSource = PlaybackContentSource.Composition;
                var comp = vm.Composition;
                _measuresSnapshot = comp.Measures.ToList();
                _channelsSnapshot = comp.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
                _kindSnapshot = "Composition";
                _titleSnapshot = TitleOf(vm);
                _nameOfSnapshot = idx => comp.GetChannelMetadata(idx)?.Name ?? $"Voice {idx}";
            }
            else
            {
                _renderedSource = null;
                _measuresSnapshot = null;
                ShowNothing("Notation — nothing loaded to notate");
                return;
            }

            var feed = PlaybackPositionFeed.Instance;
            if (_pageMode && feed.IsPlaying && feed.Source == _renderedSource)
            {
                // Edited while playing this content: repaginate, stay under the cursor.
                InvalidatePagination();
                EnterPageAt(feed.PositionChronons);
            }
            else
            {
                _pageMode = false;
                InvalidatePagination();
                // D564: edited while the zip plays, the zip keeps the view; edited while
                // stopped, the room it left below the score goes.
                if (!(_zipPlaying && feed.IsPlaying)) EndZip(keepRoom: false);
                RenderWholeScore();
            }
        }

        // His order 2026-12-13: "It should say 'asset:' and then give the name of the loaded asset."
        // And of a composition, the same day: "Yes, give the composition's title its name too". One that
        // was never named ("Untitled") shows no name.
        private static string TitleOf(PianoRollViewModel vm)
        {
            string kind = vm.IsAssetMode ? "Asset" : "Composition";
            string name = (vm.LoadedItemName ?? string.Empty).Trim();
            return name.Length == 0 || (!vm.IsAssetMode && Composition.IsDefaultTitle(name)) ? kind : $"{kind}: {name}";
        }

        private void RenderWholeScore()
        {
            var measures = _measuresSnapshot;
            if (measures == null || _channelsSnapshot == null) return;
            try
            {
                var map = new NotationBuildMap();
                _lastScore = CompositionToAlphaTab.Build(measures, _channelsSnapshot, _titleSnapshot, _nameOfSnapshot, map, LettersForBuild(),
                    clefForBar: ClefsForBuild(), keyChangesInBar: KeyChangesInBar);
                if (ShowsUnfinishedPiece()) OpenTheEnd(_lastScore);
                _map = map;
                _markedNotes = ApplySelectionAtBuild(map);
                _pageStartChronon = 0;
                _renderIsPage = false;
                _renderHasTitle = true;
                ApplyRender();
                SetStatus(StatusFor($"{_channelsSnapshot.Count} voice(s), {measures.Count} bar(s)"));
                TraceLogger.LogInspectorEvent("Notation",
                    $"Rendered {_titleSnapshot}: {_channelsSnapshot.Count} voice(s), {measures.Count} bar(s), {map.Count} note(s) mapped.");
            }
            catch (Exception ex)
            {
                SetStatus("Notation — build failed (see Inspector log)");
                TraceLogger.LogInspectorEvent("Notation", "Build failed: " + ex);
            }
        }

        // The readout: what is notated, then what is shown of it. The name stands in the title.
        private string StatusFor(string shown) => $"Notation — {_kindSnapshot}: {shown}";

        // Nothing to notate (an empty roll, or the roll cleared while the tab stands): the
        // last score would otherwise stand in the tab as if it were current, so the
        // notation area is blanked and the readout says why. The next render shows it again.
        private void ShowNothing(string status)
        {
            _lastScore = null;
            _map = null;
            _markedNotes = new List<AtNote>();
            _cursorShown = false;
            _cursorChronon = null;
            PlaceCursor();
            NotationHost.Clear();
            NotationHost.Visibility = System.Windows.Visibility.Hidden;
            SetStatus(status);
        }

        // Hand the current score to the engine host at the slider's scale. Page layout
        // folds systems to the host's width (so no horizontal scroll is needed). The host
        // renders when it has a width and coalesces requests that arrive while one runs.
        private void ApplyRender()
        {
            if (_lastScore == null) return;
            _settingsDebounce.Stop();
            NotationHost.Visibility = System.Windows.Visibility.Visible;
            var tracks = Enumerable.Range(0, _lastScore.Tracks.Count).ToList();
            NotationHost.Render(_lastScore, tracks, BuildSettings(withTitle: _renderHasTitle));
            _rendersInFlight++;
            SetStatus(_statusBase + " — engraving");
            ApplyGroundBrush();
        }

        // A render setting changed under a slider: one layout, shortly after the last tick.
        private void ScheduleRender()
        {
            if (_lastScore == null) return;
            _settingsDebounce.Stop();
            _settingsDebounce.Start();
        }

        // The notation area's ground. On the black ground the Gray slider colors the
        // ENGRAVING (via the render settings); on the white ground it colors the GROUND
        // itself (his 2026-09-08 order) — 100% is pure white, lower values darken it.
        // A ground change alone never re-renders the score.
        private void ApplyGroundBrush()
        {
            System.Windows.Media.Color ground;
            if (_blackGround)
            {
                ground = System.Windows.Media.Color.FromRgb(0x0D, 0x0D, 0x0D);
            }
            else
            {
                var g = (byte)Math.Round(Math.Clamp(GraySlider?.Value ?? 100.0, 0.0, 100.0) * 2.55);
                ground = System.Windows.Media.Color.FromRgb(g, g, g);
            }
            var brush = new System.Windows.Media.SolidColorBrush(ground);
            brush.Freeze();
            NotationGround.Background = brush;
            ZipCover.Fill = brush;   // D564: the zip's cover is the ground
            ShadeMeasureLanes();     // D566 fifth amendment: a shade off the ground
        }

        /// <summary>
        /// One settings builder for the shown score and the pagination scout, so the
        /// scout's layout matches the page's exactly. No player block any more: the
        /// cursor is this view's own drawing (D395), fed by the app's clock (D298).
        /// </summary>
        private AlphaTab.Settings BuildSettings(bool withTitle)
        {
            var settings = new AlphaTab.Settings();
            settings.Display.Scale = ScaleSlider?.Value ?? 0.75;
            settings.Display.LayoutMode = AlphaTab.LayoutMode.Page;
            settings.Core.IncludeNoteBounds = true;
            settings.Core.EnableLazyLoading = true;
            settings.Player.PlayerMode = AlphaTab.PlayerMode.Disabled;
            // D566: room above every line for its span lane. alphaTab scales its paddings by
            // Size, so the room, fixed on screen, is divided by it.
            double scale = Math.Max(0.1, settings.Display.Scale);
            settings.Display.SystemPaddingTop += NotationSpanLanes.RoomAboveLine / scale;
            settings.Display.FirstSystemPaddingTop += NotationSpanLanes.RoomAboveLine / scale;
            // D566 first and second amendments (his words 2026-12-05): the bar numbers stand over
            // the span lane, above the bar lines, drawn by this view; alphaTab's own, over the top
            // staff, are off.
            // A line's top is then the top of the highest thing drawn above its top staff (a
            // high note, its ledger lines, a tempo mark), and the lane sits that far above the
            // staff, with the gap below kept by the first staff's own top padding.
            settings.Notation.Elements.Set(AlphaTab.NotationElement.BarNumber, false);
            settings.Display.FirstNotationStaffPaddingTop = NotationSpanLanes.GapBelowLane / scale;

            if (!withTitle)
            {
                // A page after the first is systems only: no title block.
                var el = settings.Notation.Elements;
                el.Set(AlphaTab.NotationElement.ScoreTitle, false);
                el.Set(AlphaTab.NotationElement.ScoreSubTitle, false);
                el.Set(AlphaTab.NotationElement.ScoreArtist, false);
                el.Set(AlphaTab.NotationElement.ScoreAlbum, false);
                el.Set(AlphaTab.NotationElement.ScoreWords, false);
                el.Set(AlphaTab.NotationElement.ScoreMusic, false);
                el.Set(AlphaTab.NotationElement.ScoreWordsAndMusic, false);
                el.Set(AlphaTab.NotationElement.ScoreCopyright, false);
            }

            if (_blackGround)
            {
                // Everything except the staff lines takes the lane's Gray slider value.
                var g = (byte)Math.Round(Math.Clamp(GraySlider?.Value ?? 78.0, 0.0, 100.0) * 2.55);
                var res = settings.Display.Resources;
                res.MainGlyphColor = new AtColor(g, g, g, 255);
                res.SecondaryGlyphColor = new AtColor(g, g, g, 102);
                res.ScoreInfoColor = new AtColor(g, g, g, 255);
                res.StaffLineColor = new AtColor(150, 150, 150, 255);
                res.BarSeparatorColor = new AtColor(g, g, g, 255);
                res.BarNumberColor = new AtColor(g, g, g, 255);
            }
            else
            {
                // alphaTab draws LEDGER lines from this same StaffLineColor resource
                // (verified in its 1.8.3 source: both paint under the staff-line element
                // style). Its stock value is light gray (165), which disappears once the
                // Gray slider darkens the white ground toward it — the short ledger
                // strokes first (his 2026-09-08 report). On the light ground every line
                // is drawn like the rest of the engraving: solid black, at any ground gray.
                settings.Display.Resources.StaffLineColor = new AtColor(0, 0, 0, 255);
            }
            return settings;
        }

        // A layout landed in the host: page renders get their true bar numbers, the
        // cursor is re-seated from its stored position, and a fresh selection is
        // scrolled into view (its color was engraved at build time).
        private void OnRenderFinishedUi()
        {
            // Superseded requests never land, so the count is reset rather than decremented.
            _rendersInFlight = 0;
            SetStatus(_statusBase);
            RestoreReflowAnchor();
            DrawSpanLanes();   // D566; its bar numbers too (D566 first amendment)
            PlaceCursor();
            FollowZip();   // D564: a new layout during zip playback, the view placed again
            PlaceHotSpot();
            if (_scrollSelectionIntoView) ScrollSelectionIntoView();
        }

        // The scroll viewer tells the host what is in view, so only those tiles (and a
        // viewport each side) are rasterized; the rest follow as they scroll in.
        private void NotationScroll_ScrollChanged(object sender, System.Windows.Controls.ScrollChangedEventArgs e)
        {
            NotationHost.SetViewport(e.VerticalOffset - ContentMargin, e.ViewportHeight);
            NoteScrollForZip(e.VerticalOffset);   // D564
        }

        // ------------------------------------------------------------------ cursor drive

        private void OnPlaybackPosition(object? sender, PlaybackPositionEventArgs e)
        {
            if (!e.IsPlaying)
            {
                // Playback ended: the cursor freezes where it stands, on the page it stands
                // on. The whole view returns with the next content change made while stopped.
                // D564: under the zip the view stands where it is and the cover goes.
                if (_zipPlaying) EndZip(keepRoom: true);
                return;
            }

            if (_renderedSource == null || e.Source != _renderedSource || _measuresSnapshot == null)
            {
                if (_zipPlaying) EndZip(keepRoom: true);
                return;
            }

            // D419 third amendment: while the grab is held the line is the hand's, and the
            // page does not turn under it; the release moves the playback there.
            if (_cursorDragging) return;

            // D564: under the zip the whole score stands and moves up a line at a time.
            if (_advance == Zylafaun.Services.Settings.NotationAdvance.Zip)
            {
                OnZipPlaybackFrame(e.PositionChronons);
                return;
            }

            // D299: the playback display is the static page holding the cursor.
            if (!_pageMode || _paginationDirty)
            {
                if (_paginationDirty) InvalidatePagination();
                EnterPageAt(e.PositionChronons);
                return;
            }
            if (_currentPage < 0 || _currentPage >= _pages.Count)
            {
                EnterPageAt(e.PositionChronons);
                return;
            }
            if (!_pages[_currentPage].ContainsChronon(e.PositionChronons))
            {
                // The cursor left this page: turn forward, or jump for a restart earlier.
                EnterPageAt(e.PositionChronons);
                return;
            }

            // The feed publishes once per displayed frame (~60/s); the cursor needs no more
            // than ~30 placements/s.
            long now = Environment.TickCount64;
            if (_cursorShown && now - _lastPushStamp < 33) return;
            _lastPushStamp = now;

            PushPosition(e.PositionChronons);
        }

        /// <summary>
        /// D419 (his order 2026-10-30: the line "should always follow the cursor"): while
        /// nothing plays, the line stands at the piano roll's cursor and moves when the cursor
        /// is moved by hand — dragged, stepped, jumped by the transport buttons. During
        /// playback the playback feed drives it as before. Stopped on the last played page
        /// (D299 (a)), a cursor moved off that page returns the view to the whole score, and
        /// the line is placed once that has drawn.
        /// </summary>
        private void FollowRollCursor()
        {
            if (_vm == null || PlaybackPositionFeed.Instance.IsPlaying) return;
            // D419 third amendment: the roll's cursor is following this view's grab; the line
            // already stands where the hand put it, and the score must not scroll under it.
            if (_cursorDragging) return;
            double at = _vm.CursorChronon;
            _cursorChronon = at;
            _cursorShown = true;
            _scrollCursorIntoView = true;
            // The page's own end counts as on it: playback running to the end of the piece
            // puts the cursor there as it stops, and the last page stays standing (D299 (a)).
            if (_pageMode && (_currentPage < 0 || _currentPage >= _pages.Count
                              || at < _pages[_currentPage].StartChronon || at > _pages[_currentPage].EndChronon))
            {
                RebuildContent();
                return;
            }
            PlaceCursor();
        }

        // Remembers the ABSOLUTE position and places the cursor on the current render.
        private void PushPosition(double positionChronons)
        {
            _cursorChronon = positionChronons;
            _cursorShown = true;
            PlaceCursor();
        }

        /// <summary>
        /// Puts the line at the stored position's place inside its bar, over the current
        /// render (a page's timeline starts at the page's first bar, D299). Hidden when there
        /// is no position, when there are no bounds, or when the position is not on the
        /// rendered content. The bar holding it is not shaded (D419).
        /// </summary>
        private void PlaceCursor()
        {
            if (!_cursorShown || _cursorChronon is not double abs || _map == null)
            {
                HideCursor();
                return;
            }
            double rel = abs - (_renderIsPage ? _pageStartChronon : 0.0);
            if (rel < 0 || !NotationCursorGeometry.TryPlace(NotationHost.Bounds, _map, rel, out var p))
            {
                HideCursor();
                return;
            }
            System.Windows.Controls.Canvas.SetLeft(CursorLine, p.LineX - CursorLine.Width / 2.0);
            System.Windows.Controls.Canvas.SetTop(CursorLine, p.BarY);
            CursorLine.Height = Math.Max(0, p.BarH);
            CursorLine.Visibility = System.Windows.Visibility.Visible;
            // D419 third amendment: the grab's point stands on the line's top end.
            System.Windows.Controls.Canvas.SetLeft(CursorGrab, p.LineX - CursorGrabWidth / 2.0);
            System.Windows.Controls.Canvas.SetTop(CursorGrab, p.BarY - CursorGrabHeight);
            CursorGrab.Visibility = System.Windows.Visibility.Visible;
            if (_scrollCursorIntoView) ScrollLineIntoView(p.BarY - CursorGrabHeight, p.BarH + CursorGrabHeight);
        }

        private void HideCursor()
        {
            CursorLine.Visibility = System.Windows.Visibility.Collapsed;
            // A grab held while the score redraws keeps its capture; it is hidden only when
            // no drag is under way, and is placed again by the next placement.
            if (!_cursorDragging) CursorGrab.Visibility = System.Windows.Visibility.Collapsed;
        }

        // ------------------------------------------------------------------ the cursor's grab (D419 third amendment)

        // The grab's size: the piano roll's playhead handle (PianoRollView.HandleWidth and
        // HandleHeight), drawn by the Points of CursorGrab in NotationView.xaml.
        private const double CursorGrabWidth = 12;
        private const double CursorGrabHeight = 8;

        private bool _cursorDragging;
        // True for a drag begun while nothing plays: it runs the piano roll's own cursor drag.
        private bool _dragScrubsRoll;
        // Where the line stood when the grab was pressed (a drag made during playback).
        private ulong? _dragStartChronon;

        /// <summary>
        /// D419 third amendment (his orders 2026-11-25: "allow us to move it from the notation
        /// window"; "notes should sound while you drag. Want the behavior of that cursor to
        /// match across the two windows as closely as possible"): the press on the grab.
        /// While nothing plays it is the press of the piano roll's own cursor drag, so the
        /// drag that follows does what dragging the roll's cursor does. Refused while nothing
        /// is laid out, or while a pitch drag is open.
        /// </summary>
        internal bool BeginCursorDrag()
        {
            if (_vm == null || _map == null || NotationHost.Bounds == null || _pitchDrag != null) return false;
            _cursorDragging = true;
            _dragStartChronon = _cursorChronon is double c ? (ulong)Math.Max(0, Math.Round(c)) : null;
            _dragScrubsRoll = !PlaybackPositionFeed.Instance.IsPlaying && MainWindowOf() != null;
            if (_dragScrubsRoll) RollCall(m => m.BeginRollCursorDrag(), "Starting the piano roll's cursor drag");
            return true;
        }

        /// <summary>
        /// The grab moved to a point of the engraving (page pixels): the line goes to the
        /// position that point stands for, in the bar under it, on the line of the score
        /// nearest it. While nothing plays the piano roll's cursor moves with it at each move,
        /// sounding the notes it crosses as the roll's own drag does; while the piece plays
        /// the roll waits for the release.
        /// </summary>
        internal void MoveCursorDragTo(System.Windows.Point at)
        {
            if (!_cursorDragging) return;
            if (!NotationCursorGeometry.TryLocatePoint(NotationHost.Bounds, _map, at.X, at.Y, out double rel)) return;
            double abs = rel + (_renderIsPage ? _pageStartChronon : 0.0);
            _cursorChronon = abs;
            _cursorShown = true;
            _scrollCursorIntoView = false;
            PlaceCursor();
            if (_dragScrubsRoll) RollCall(m => m.DragRollCursorTo(abs), "Moving the piano roll's cursor with the Notation's cursor");
        }

        /// <summary>The release (or a lost capture): the release of the roll's own drag, the
        /// line then standing on the roll's cursor as the roll placed it; for a drag made
        /// during playback, the roll's cursor goes where the line stands and the playback goes
        /// on from there.</summary>
        internal void EndCursorDrag()
        {
            if (!_cursorDragging) return;
            _cursorDragging = false;
            if (_dragScrubsRoll)
            {
                _dragScrubsRoll = false;
                RollCall(m => m.EndRollCursorDrag(), "Ending the piano roll's cursor drag");
                if (_vm != null) _cursorChronon = _vm.CursorChronon;
            }
            else if (_cursorChronon is double abs)
            {
                ulong chronon = (ulong)Math.Max(0, Math.Round(abs));
                if (chronon != _dragStartChronon)
                    SeekRollTo(chronon, "Moving the piano roll's cursor with the Notation's cursor");
            }
            _dragStartChronon = null;
            PlaceCursor();
        }

        // A call on the main window's piano roll, its failure logged rather than thrown.
        private void RollCall(Action<MainWindow> call, string what)
        {
            try
            {
                if (MainWindowOf() is { } main) call(main);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", what + " failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Set when the roll's cursor moves while nothing plays, or when the view is bound
        /// (D419 first amendment): the next placement of the line scrolls it into view.
        /// Left standing while the line cannot be placed yet, so a finished render completes it.
        /// </summary>
        private bool _scrollCursorIntoView;

        /// <summary>
        /// D419 first amendment (his order 2026-10-30: "if you move the cursor outside the
        /// part of the score in view, the Notation should scroll to show the line"): a line
        /// standing outside the part in view is brought to the middle of it; a line in view
        /// moves nothing. A page during playback fits the view and is never scrolled here.
        /// </summary>
        private void ScrollLineIntoView(double top, double height)
        {
            _scrollCursorIntoView = false;
            if (_renderIsPage || NotationScroll.ViewportHeight <= 0) return;
            double contentY = top + ContentMargin;
            double offset = NotationScroll.VerticalOffset;
            double viewport = NotationScroll.ViewportHeight;
            const double margin = 24;
            if (contentY >= offset + margin && contentY + height <= offset + viewport - margin) return;
            NotationScroll.ScrollToVerticalOffset(Math.Max(0, contentY - Math.Max(0, (viewport - height) / 2)));
        }

        // ------------------------------------------------------------------ the place across a re-fold (D415 eighth amendment)

        /// <summary>The bar kept in place while the score re-folds to a new width, and how far
        /// below the top of the part in view its line of the score stood. Null when no re-fold
        /// is waiting.</summary>
        private (int Bar, double FromViewTop)? _reflowAnchor;

        /// <summary>The bar the last re-fold kept and the scroll offset it set: the next resize
        /// keeps the same bar while the score has not been scrolled since, so narrowing and
        /// widening again bring back the same lines.</summary>
        private ((int Bar, double FromViewTop) Anchor, double Offset)? _keptAnchor;

        /// <summary>His order 2026-11-26 (the window made resizable): a re-fold keeps the
        /// place. Noted at the first change of width of a resize, so a drag that pauses keeps
        /// the bar it began with; the playback's page fits the view and is never scrolled.</summary>
        private void NoteReflowAnchor()
        {
            if (_reflowAnchor != null || _renderIsPage) return;
            if (_keptAnchor is { } kept && Math.Abs(NotationScroll.VerticalOffset - kept.Offset) < 0.5)
                _reflowAnchor = kept.Anchor;
            else
                _reflowAnchor = FindReflowAnchor();
            _keptAnchor = null;
        }

        /// <summary>The cursor's bar when its line stands in view; otherwise the first bar of
        /// the first line of the score whose top is at or below the top of the part in view
        /// (the last line when none is).</summary>
        internal (int Bar, double FromViewTop)? FindReflowAnchor()
        {
            var systems = NotationHost.Bounds?.StaffSystems;
            if (systems == null || systems.Count == 0 || NotationScroll.ViewportHeight <= 0) return null;
            double viewTop = NotationScroll.VerticalOffset - ContentMargin;
            double viewBottom = viewTop + NotationScroll.ViewportHeight;

            if (CursorLine.Visibility == System.Windows.Visibility.Visible)
            {
                double lineTop = System.Windows.Controls.Canvas.GetTop(CursorLine);
                double lineX = System.Windows.Controls.Canvas.GetLeft(CursorLine) + CursorLine.Width / 2.0;
                if (lineTop >= viewTop && lineTop < viewBottom)
                {
                    foreach (var s in systems)
                    {
                        if (s?.Bars == null || s.Bars.Count == 0) continue;
                        var r = s.VisualBounds;
                        if (lineTop < r.Y - 0.5 || lineTop > r.Y + r.H) continue;
                        var bar = s.Bars[0];
                        foreach (var mb in s.Bars)
                            if (mb != null && lineX >= mb.VisualBounds.X) bar = mb;
                        return ((int)bar.Index, r.Y - viewTop);
                    }
                }
            }

            AlphaTab.Rendering.Utils.StaffSystemBounds? anchor = null;
            foreach (var s in systems)
            {
                if (s?.Bars == null || s.Bars.Count == 0) continue;
                anchor = s;
                if (s.VisualBounds.Y >= viewTop - 0.5) break;
            }
            return anchor == null ? null : ((int)anchor.Bars[0].Index, anchor.VisualBounds.Y - viewTop);
        }

        /// <summary>Once the re-folded score has landed (no change of width still waiting), the
        /// line of the score holding the noted bar is scrolled to where its line stood.</summary>
        private void RestoreReflowAnchor()
        {
            if (_reflowAnchor is not { } anchor || NotationHost.IsResizePending) return;
            _reflowAnchor = null;
            if (_renderIsPage || NotationHost.Bounds?.StaffSystems is not { } systems) return;
            foreach (var s in systems)
            {
                if (s?.Bars == null) continue;
                foreach (var mb in s.Bars)
                {
                    if (mb == null || (int)mb.Index != anchor.Bar) continue;
                    double extent = NotationHost.ContentHeight + 2 * ContentMargin;
                    double maxOffset = Math.Max(0, extent - NotationScroll.ViewportHeight);
                    double offset = Math.Clamp(s.VisualBounds.Y + ContentMargin - anchor.FromViewTop, 0, maxOffset);
                    NotationScroll.ScrollToVerticalOffset(offset);
                    _keptAnchor = (anchor, offset);
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ the hot spot (C118)

        // The counterpoint thread's hook (RULINGS C118, 2026-11-06; noted on the ALPHATAB
        // card at the merge): a Counterpoint Agent Studio Audit that dead-ends shows its
        // incomplete piece here with the place it was stuck marked, and the advisor pane
        // beside the score. The pane's buttons answer the waiting Audit through the stop.
        private Controls.HotSpotStop? _hotSpot;
        private bool _scrollHotSpotIntoView;

        /// <summary>Shows a hot-spot stop: the advisor pane at the right of the score and
        /// the amber band at the stuck column, scrolled into view once the score has drawn.
        /// A stop already standing is answered "Stop" first. The pane and band go when the
        /// stop is decided, by its buttons or by <see cref="Shutdown"/>.</summary>
        public void ShowHotSpot(Controls.HotSpotStop stop)
        {
            if (stop.IsDecided) return;
            if (_hotSpot is { } old && !old.IsDecided && !ReferenceEquals(old, stop)) old.Decide(Controls.HotSpotChoice.Stop);
            _hotSpot = stop;
            AdvisorHost.Content = new Controls.HotSpotAdvisorPane(stop);
            AdvisorHost.Visibility = System.Windows.Visibility.Visible;
            _scrollHotSpotIntoView = true;
            PlaceHotSpot();
            stop.Choice.ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (ReferenceEquals(_hotSpot, stop)) ClearHotSpot();
            })), System.Threading.Tasks.TaskScheduler.Default);
        }

        private void ClearHotSpot()
        {
            _hotSpot = null;
            _scrollHotSpotIntoView = false;
            AdvisorHost.Content = null;
            AdvisorHost.Visibility = System.Windows.Visibility.Collapsed;
            HotSpotBand.Visibility = System.Windows.Visibility.Collapsed;
        }

        /// <summary>Puts the band over the stuck note's time, across every staff of its bar:
        /// from just before the column's onset to the next onset after the note's end, or
        /// the bar's end when the note reaches it. Hidden when the score has no place for
        /// it (not drawn yet, or a page that does not hold it).</summary>
        private void PlaceHotSpot()
        {
            // The stuck column, or (C124) the last bar of a stretch awaiting approval.
            if (_hotSpot?.BandStartChronons is not { } bandStart || _map == null)
            {
                HotSpotBand.Visibility = System.Windows.Visibility.Collapsed;
                return;
            }
            double rel = bandStart - (_renderIsPage ? _pageStartChronon : 0.0);
            if (rel < 0 || !NotationCursorGeometry.TryPlace(NotationHost.Bounds, _map, rel, out var p))
            {
                HotSpotBand.Visibility = System.Windows.Visibility.Collapsed;
                return;
            }
            double x1 = Math.Max(p.BarX, p.LineX - 8);
            double x2 = p.BarX + p.BarW;
            if (NotationCursorGeometry.TryPlace(NotationHost.Bounds, _map, rel + _hotSpot.BandLengthChronons, out var q)
                && q.BarIndex == p.BarIndex)
                x2 = q.LineX - 4;
            System.Windows.Controls.Canvas.SetLeft(HotSpotBand, x1);
            System.Windows.Controls.Canvas.SetTop(HotSpotBand, p.BarY - 4);
            HotSpotBand.Width = Math.Max(12, x2 - x1);
            HotSpotBand.Height = Math.Max(0, p.BarH + 8);
            HotSpotBand.Visibility = System.Windows.Visibility.Visible;
            if (_scrollHotSpotIntoView && !_renderIsPage && NotationScroll.ViewportHeight > 0)
            {
                _scrollHotSpotIntoView = false;
                double viewport = NotationScroll.ViewportHeight;
                NotationScroll.ScrollToVerticalOffset(
                    Math.Max(0, p.BarY + ContentMargin - Math.Max(0, (viewport - p.BarH) / 2)));
            }
        }

        // ------------------------------------------------------------------ static-page display (D299)

        /// <summary>Shows the page containing the position, discovering pagination forward
        /// as needed. Safe to call on every frame — it early-outs while a scout runs.</summary>
        private void EnterPageAt(double chronon)
        {
            _pageMode = true;
            _pendingChronon = chronon;
            if (_scoutBusy) return;
            int idx = NotationPageMap.FindPage(_pages, chronon);
            if (idx >= 0)
            {
                _pendingChronon = null;
                if (idx != _currentPage || !_renderIsPage) RenderPage(idx);
                else PushPosition(chronon);
            }
            else
            {
                StartScout();
            }
        }

        private void InvalidatePagination()
        {
            _pages.Clear();
            _currentPage = -1;
            _scoutBusy = false;
            _courtesyCheckToken++;
            _scoutChunk = ScoutChunkDefault;
            _pendingChronon = null;
            _paginationDirty = false;
            _titleOnFirstPage = true;
        }

        // Whether the page beginning at this measure carries the score's title: the first does.
        private bool PageHasTitle(int startMeasure) => startMeasure == 0 && _titleOnFirstPage;

        private string TitleOfPage(int startMeasure) => PageHasTitle(startMeasure) ? _titleSnapshot : "";

        /// <summary>Lays the next undiscovered measure run out on the host's scout (never
        /// shown); the page cut is read from the systems it reports.</summary>
        private void StartScout()
        {
            var measures = _measuresSnapshot;
            if (measures == null || _channelsSnapshot == null || _scoutBusy) return;

            int from = _pages.Count == 0 ? 0 : _pages[_pages.Count - 1].EndMeasureExclusive;
            if (from >= measures.Count)
            {
                // Position beyond the content: clamp to the last page.
                _pendingChronon = null;
                if (_pages.Count > 0 && (_currentPage != _pages.Count - 1 || !_renderIsPage))
                    RenderPage(_pages.Count - 1);
                return;
            }

            double width = Math.Floor(NotationHost.ActualWidth);
            if (width <= 0) return; // not laid out yet; the next playback frame retries

            _scoutBusy = true;
            _scoutFrom = from;
            int take = Math.Min(_scoutChunk, measures.Count - from);
            var slice = new List<Measure>(take);
            for (int i = 0; i < take; i++) slice.Add(measures[from + i]);
            try
            {
                var score = CompositionToAlphaTab.Build(slice, _channelsSnapshot, TitleOfPage(from), _nameOfSnapshot, null, LettersForBuild(),
                    clefForBar: ClefsForBuild(), keyChangesInBar: KeyChangesInBar);
                var tracks = Enumerable.Range(0, score.Tracks.Count).ToList();
                NotationHost.MeasureSystems(score, tracks, BuildSettings(PageHasTitle(from)), width, OnScouted);
            }
            catch (Exception ex)
            {
                _scoutBusy = false;
                TraceLogger.LogInspectorEvent("Notation", "Pagination scout failed: " + ex.Message);
            }
        }

        private void OnScouted(IReadOnlyList<ScoutedSystem> systems)
        {
            if (!_scoutBusy) return;
            var measures = _measuresSnapshot;
            if (measures == null) { _scoutBusy = false; return; }
            try
            {
                double viewport = Math.Max(80, NotationScroll.ViewportHeight - 2 * ContentMargin);
                if (PageHasTitle(_scoutFrom) && systems.Count > 0 && systems[0].Bottom > viewport)
                {
                    // The title and the first line do not both fit: the line comes first.
                    _titleOnFirstPage = false;
                    _scoutBusy = false;
                    StartScout();
                    return;
                }
                int bars = NotationPageMap.CutPage(systems, viewport, out bool allFit);
                if (bars <= 0) { _scoutBusy = false; return; }

                int available = measures.Count - _scoutFrom;
                if (allFit && _scoutChunk < available)
                {
                    // Every scouted system fit — the run was too short to fill the page.
                    _scoutChunk = Math.Min(_scoutChunk * 2, available);
                    _scoutBusy = false;
                    StartScout();
                    return;
                }

                bars = Math.Min(bars, available);

                // D400: a page ending just before a new time or key signature carries a
                // courtesy bar; first make sure it fits on the page's last line.
                if (CourtesyAfter(measures, _scoutFrom + bars, LettersForBuild()) != null)
                {
                    StartCourtesyCheck(bars, viewport);
                    return;
                }
                CompletePage(bars);
            }
            catch (Exception ex)
            {
                _scoutBusy = false;
                TraceLogger.LogInspectorEvent("Notation", "Pagination read failed: " + ex.Message);
            }
        }

        /// <summary>Adds the page of <paramref name="bars"/> bars from the scout's start and goes on toward a pending position.</summary>
        private void CompletePage(int bars)
        {
            var measures = _measuresSnapshot;
            if (measures == null || bars <= 0) { _scoutBusy = false; return; }
            var firstM = measures[_scoutFrom];
            var lastM = measures[_scoutFrom + bars - 1];
            _pages.Add(new NotationPageRange(
                _scoutFrom, _scoutFrom + bars,
                firstM.StartTime,
                (double)lastM.StartTime + lastM.Duration));
            _scoutBusy = false;
            _scoutChunk = ScoutChunkDefault;

            if (_pendingChronon is double want)
            {
                int idx = NotationPageMap.FindPage(_pages, want);
                if (idx >= 0)
                {
                    _pendingChronon = null;
                    RenderPage(idx);
                }
                else
                {
                    StartScout(); // keep discovering forward toward the position
                }
            }
        }

        // D400: the courtesy-bar fit check. A check in flight carries this token; a new
        // pagination drops the answer of an old one.
        private int _courtesyCheckToken;

        /// <summary>
        /// The measure whose new time or key signature a page ending before index
        /// <paramref name="endExclusive"/> must show as a courtesy (D400), or null when the
        /// page ends the piece or nothing changes there.
        /// </summary>
        private Measure? CourtesyAfter(IReadOnlyList<Measure> measures, int endExclusive,
            Func<int, Measure, StaffLetterMap> letters)
        {
            if (_channelsSnapshot == null || endExclusive <= 0 || endExclusive >= measures.Count) return null;
            var next = measures[endExclusive];
            return CompositionToAlphaTab.NeedsCourtesy(measures[endExclusive - 1], next, _channelsSnapshot, letters, KeyChangesInBar)
                ? next
                : null;
        }

        /// <summary>
        /// Lays the page's run out again with its courtesy bar appended and reads whether the
        /// bar still fits on the page's last line. If it does not, the page is cut one bar
        /// earlier: the change then falls inside the next page, which needs no courtesy.
        /// </summary>
        private void StartCourtesyCheck(int bars, double viewport)
        {
            var measures = _measuresSnapshot;
            if (measures == null || _channelsSnapshot == null) { _scoutBusy = false; return; }
            double width = Math.Floor(NotationHost.ActualWidth);
            if (width <= 0) { CompletePage(bars); return; }

            int token = ++_courtesyCheckToken;
            int from = _scoutFrom;
            var slice = new List<Measure>(bars);
            for (int i = 0; i < bars; i++) slice.Add(measures[from + i]);
            try
            {
                var letters = LettersForBuild();
                var next = CourtesyAfter(measures, from + bars, letters);
                var score = CompositionToAlphaTab.Build(slice, _channelsSnapshot, TitleOfPage(from), _nameOfSnapshot, null, letters, next, ClefsForBuild(), keyChangesInBar: KeyChangesInBar);
                var tracks = Enumerable.Range(0, score.Tracks.Count).ToList();
                NotationHost.MeasureSystems(score, tracks, BuildSettings(PageHasTitle(from)), width,
                    systems => OnCourtesyScouted(token, from, bars, viewport, systems));
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Courtesy check failed: " + ex.Message);
                CompletePage(bars);
            }
        }

        private void OnCourtesyScouted(int token, int from, int bars, double viewport, IReadOnlyList<ScoutedSystem> systems)
        {
            if (!_scoutBusy || token != _courtesyCheckToken || from != _scoutFrom) return;
            var measures = _measuresSnapshot;
            if (measures == null) { _scoutBusy = false; return; }
            try
            {
                if (bars <= 1 || NotationPageMap.CourtesyFits(systems, bars, viewport))
                {
                    CompletePage(bars);
                    return;
                }
                int shorter = bars - 1;
                if (CourtesyAfter(measures, from + shorter, LettersForBuild()) != null)
                    StartCourtesyCheck(shorter, viewport);
                else
                    CompletePage(shorter);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Courtesy check read failed: " + ex.Message);
                CompletePage(bars);
            }
        }

        private void RenderPage(int idx)
        {
            var measures = _measuresSnapshot;
            if (measures == null || _channelsSnapshot == null || idx < 0 || idx >= _pages.Count) return;
            var range = _pages[idx];
            try
            {
                var slice = new List<Measure>(range.EndMeasureExclusive - range.StartMeasure);
                for (int i = range.StartMeasure; i < range.EndMeasureExclusive && i < measures.Count; i++)
                    slice.Add(measures[i]);

                // D400: a page ending just before a new time or key signature shows it in a
                // courtesy bar after its last bar, so the change is seen before the page turns.
                var map = new NotationBuildMap();
                var letters = LettersForBuild();
                var courtesy = CourtesyAfter(measures, range.EndMeasureExclusive, letters);
                _lastScore = CompositionToAlphaTab.Build(slice, _channelsSnapshot, TitleOfPage(range.StartMeasure), _nameOfSnapshot, map, letters, courtesy, ClefsForBuild(), keyChangesInBar: KeyChangesInBar);
                if (range.EndMeasureExclusive >= measures.Count && courtesy == null && ShowsUnfinishedPiece()) OpenTheEnd(_lastScore);
                _map = map;
                _markedNotes = ApplySelectionAtBuild(map);
                _currentPage = idx;
                _pageStartChronon = range.StartChronon;
                _renderIsPage = true;
                _renderHasTitle = PageHasTitle(range.StartMeasure);
                ApplyRender();
                SetStatus(StatusFor($"bars {range.StartMeasure + 1}–{range.EndMeasureExclusive} of {measures.Count}"));
            }
            catch (Exception ex)
            {
                SetStatus("Notation — page build failed (see Inspector log)");
                TraceLogger.LogInspectorEvent("Notation", "Page build failed: " + ex);
            }
        }

        // ------------------------------------------------------------------ pitch drag (D397)

        /// <summary>
        /// A press on the engraving, as a plain click makes it (<see cref="BeginPressAt"/>):
        /// selects the nearest notehead app-wide (D298) and, when that note can be edited, arms
        /// a pitch drag from the press point — for the note, or for its whole group (D561).
        /// Returns true when a drag is armed. A staff position is half a staff space of the
        /// staff the head sits on, so the drag follows the engraving at any Size.
        /// </summary>
        internal bool BeginPitchDragAt(System.Windows.Point position)
        {
            BeginPressAt(position, shift: false);
            if (_pitchDrag != null) return true;
            CancelSelectionPress();
            return false;
        }

        /// <summary>
        /// The pointer at <paramref name="y"/> (the engraving's coordinates): when the step
        /// count changes, the model moves and the score rebuilds. Every note the drag moves
        /// (D561: the whole group, when a note of a group was pressed) moves the same number of
        /// staff positions, each in its own key or mode; a step that would take any of them past
        /// the ends of the MIDI range is not taken.
        /// </summary>
        internal void MovePitchDragTo(double y)
        {
            var drag = _pitchDrag;
            if (drag == null || !drag.Update(y)) return;
            ApplyPitchDragSteps();
        }

        /// <summary>The model brought to the drag's step count, and the score rebuilt.</summary>
        private void ApplyPitchDragSteps()
        {
            var drag = _pitchDrag;
            if (drag == null) return;
            var measures = EditableMeasures();
            if (measures == null) return;
            var members = _pitchDragMembers.Count > 0 ? _pitchDragMembers : new List<DragMember> { new(drag.Note) };

            if (_pitchEdit == null)
            {
                // The first step makes the gesture an edit: the state before it is captured
                // for undo — one history with the piano roll (D390 first amendment).
                _pitchLetters = LettersFor(drag.Note);
                foreach (var m in members) m.Letters = LettersFor(m.Note);
                _pitchEdit = UndoableEdit.Begin("Change pitch (notation)", EditDocument(), measures,
                    members.Select(m => m.Note.Channel).Distinct().ToArray(), AfterPitchRestore);
                NotationHost.Cursor = Cursors.SizeNS;
            }

            foreach (var m in members)
            {
                int target = drag.Steps == 0 ? m.OriginalMidi
                    : (m.Letters ?? StaffLetterMap.CMajor).Step(m.OriginalMidi, m.OriginalSpelling, drag.Steps);
                if (target < 0 || target > 127) return;
            }
            if (NotationPitchEdit.SetSteps(measures, drag.Note, drag.OriginalMidi, drag.OriginalSpelling, drag.Steps,
                    _pitchLetters ?? StaffLetterMap.CMajor) == null)
                return;
            foreach (var m in members)
            {
                if (ReferenceEquals(m.Note, drag.Note)) continue;
                NotationPitchEdit.SetSteps(measures, m.Note, m.OriginalMidi, m.OriginalSpelling, drag.Steps,
                    m.Letters ?? StaffLetterMap.CMajor);
            }

            // The model changed under the engraving: rebuild NOW, not after the relay's
            // settling delay — a pitch set raises no bar-level notice, and the drag wants each
            // step seen as it is made. Layouts superseded mid-drag skip themselves in the host.
            _rebuildDebounce.Stop();
            RebuildContent();
        }

        /// <summary>
        /// Ends the drag: the capture released, the edit committed when a pitch changed. A
        /// drag back to its start, or a plain click, records nothing. <paramref name="released"/>
        /// is true when the button was let go (not when the capture was lost): a note of a group
        /// pressed and released without a drag is then selected alone, as in the roll (D561).
        /// </summary>
        internal void EndPitchDrag(bool released = false)
        {
            var drag = _pitchDrag;
            if (drag == null) return;
            _pitchDrag = null;
            var members = _pitchDragMembers;
            _pitchDragMembers = new List<DragMember>();
            var sole = _soleSelectOnRelease;
            _soleSelectOnRelease = null;
            var edit = _pitchEdit;
            _pitchEdit = null;
            var letters = _pitchLetters ?? StaffLetterMap.CMajor;
            _pitchLetters = null;
            NotationHost.Cursor = null;
            if (NotationHost.IsMouseCaptured) NotationHost.ReleaseMouseCapture();
            // D562 first amendment (9b): the click on the note of a selected rest-and-note pair
            // fuses the two, as in the roll (D548); else the note is selected alone (D561).
            if (released && sole != null && !drag.Moved
                && !(sole is ZyNote soleNote && Keyboard.Modifiers == ModifierKeys.None && FuseRestIntoNoteFromHere(soleNote)))
            {
                SelectFromHere(new[] { sole }, additive: false);
                SeekRollToNote(sole);
                TraceLogger.LogInspectorEvent("Notation",
                    $"Click on a note of the group: {Describe(sole)} selected alone; the piano roll's cursor moved to it.");
            }
            if (edit == null) return;

            var measures = EditableMeasures();
            int final = drag.Note.MidiNoteNum;
            var moved = members.Where(m => m.Note.MidiNoteNum != m.OriginalMidi).ToList();
            if (measures != null && moved.Count > 1)
            {
                foreach (var m in moved) NotationPitchEdit.MarkUserSet(measures, m.Note);   // D141
                edit.Commit();
                foreach (var m in moved) BackPropagatePitch(m.Note, m.Note.MidiNoteNum);
                int count = Math.Abs(drag.Steps);
                TraceLogger.LogInspectorEvent("Notation",
                    $"Pitch: {moved.Count} notes of the group moved {count} staff position{(count == 1 ? "" : "s")} " +
                    $"{(drag.Steps > 0 ? "up" : "down")}, each in its own key or mode.");
            }
            else if (measures != null && final != drag.OriginalMidi)
            {
                NotationPitchEdit.MarkUserSet(measures, drag.Note);   // D141: the user's hand moved it
                edit.Commit();
                BackPropagatePitch(drag.Note, final);
                int count = Math.Abs(drag.Steps);
                TraceLogger.LogInspectorEvent("Notation",
                    $"Pitch: {letters.NameOf(drag.OriginalMidi, drag.OriginalSpelling)} → {letters.NameOf(final, drag.Note.Accidental)} " +
                    $"({count} step{(count == 1 ? "" : "s")} {(drag.Steps > 0 ? "up" : "down")}), bar {drag.Note.MeasureNumber}, channel {drag.Note.Channel}.");
            }
            else
            {
                edit.Commit();   // nothing changed, so nothing is recorded
                TraceLogger.LogInspectorEvent("Notation",
                    $"Pitch drag returned to {letters.NameOf(final, drag.Note.Accidental)}; nothing changed.");
            }
        }

        // The measures the drag edits — the roll's content source, as the relay watches it.
        private System.Collections.ObjectModel.ObservableCollection<Measure>? EditableMeasures()
        {
            var vm = _vm;
            if (vm == null) return null;
            return vm.IsAssetMode && vm.InputWorkspace != null ? vm.InputWorkspace.Measures : vm.Composition?.Measures;
        }

        // The document the edit belongs to, for the one undo history (UndoableEdit).
        private object? EditDocument()
        {
            var vm = _vm;
            if (vm == null) return null;
            return vm.IsAssetMode && vm.InputWorkspace != null ? vm.InputWorkspace : vm.Composition;
        }

        // After an undo or redo the restore has replaced the bar's events with fresh objects;
        // a selection pointing at a note no longer in any bar is dropped (the roll does the
        // same). The relay sees the restore and rebuilds the score.
        private void AfterPitchRestore()
        {
            var vm = _vm;
            var selected = vm?.SelectedNote;
            if (vm != null && selected != null && selected.OwningBar == null) vm.SelectedNote = null;
        }

        // ------------------------------------------------------------------ open end (C124 5th)

        /// <summary>C124 fifth amendment (2026-11-08, his "Since it's not the end, we should
        /// just have no bar line there at all and just leave it open"): whether the score
        /// shown is a counterpoint piece not yet finished (a dead end's incomplete piece or
        /// a stretch awaiting approval).</summary>
        private bool ShowsUnfinishedPiece()
            => _vm is { IsAssetMode: false } vm && vm.Composition?.IsUnfinished == true;

        /// <summary>C124 fifth amendment: no bar line at all after the score's last bar, on
        /// every staff — the music is left open, not ended.</summary>
        private static void OpenTheEnd(AlphaTab.Model.Score score)
        {
            foreach (var track in score.Tracks)
                foreach (var staff in track.Staves)
                    if (staff.Bars.Count > 0)
                        staff.Bars[staff.Bars.Count - 1].BarLineRight = AlphaTab.Model.BarLineStyle.None;
        }

        // ------------------------------------------------------------------ rests (C124 2nd)

        /// <summary>
        /// The rest whose drawn shape lies under <paramref name="position"/> (the engraving's
        /// coordinates), or null — the Row Studio staff's rule (D390 twenty-second
        /// amendment): the rest's own width, the staff's height, padded a little. D561: an
        /// artifact drawn as rests (empty time in a bar that holds notes) is found too, as the
        /// roll selects artifacts.
        /// </summary>
        // D562: onSignOnly — the rest's own sign only, not the nearest rest in the bar (the right-click's menu).
        private ChannelEvent? RestAt(System.Windows.Point position, bool onSignOnly = false)
        {
            if (_map == null || NotationHost.Bounds is not { } bl) return null;
            const double pad = 3.0;
            try
            {
                foreach (var system in bl.StaffSystems)
                {
                    if (system?.Bars == null) continue;
                    foreach (var masterBar in system.Bars)
                    {
                        if (masterBar?.Bars == null) continue;
                        foreach (var staffBar in masterBar.Bars)
                        {
                            if (staffBar?.Beats == null) continue;
                            // His report 2026-11-08 ("I still can't select a rest"): the
                            // press anywhere in a staff's bar finds the rest nearest it
                            // there — a whole-bar rest is a small sign in a wide empty bar.
                            // (A note near the press is taken first, by the note search.)
                            var barBox = staffBar.VisualBounds;
                            bool inBar = barBox != null && barBox.W > 0
                                && position.X >= barBox.X && position.X <= barBox.X + barBox.W
                                && position.Y >= barBox.Y - pad && position.Y <= barBox.Y + barBox.H + pad;
                            ChannelEvent? nearest = null;
                            double nearestDistance = double.MaxValue;
                            foreach (var beat in staffBar.Beats)
                            {
                                if (beat?.Beat == null || (beat.Notes != null && beat.Notes.Count > 0)) continue;
                                var v = beat.VisualBounds;
                                if (v.W <= 0 || v.H <= 0) continue;
                                if (!_map.RestSourceOf.TryGetValue(beat.Beat, out var rest) || rest is not (ZyRest or ZyArtifact)) continue;
                                bool onSign = position.X >= v.X - pad && position.X <= v.X + v.W + pad
                                    && position.Y >= v.Y - pad && position.Y <= v.Y + v.H + pad;
                                if (onSign) return rest;
                                if (!inBar || onSignOnly) continue;
                                double d = position.X < v.X ? v.X - position.X
                                    : position.X > v.X + v.W ? position.X - (v.X + v.W) : 0;
                                if (d < nearestDistance) { nearestDistance = d; nearest = rest; }
                            }
                            if (nearest != null) return nearest;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Rest lookup failed: " + ex.Message);
            }
            return null;
        }

        /// <summary>
        /// C124 second amendment: a rest double-clicked becomes a note of its own length, by
        /// the roll's own change (D452 and its fourth amendment: the pitch of the note before
        /// it on its channel, else of the first note after it, else middle C), one undo step;
        /// the new note is selected and marked as the user's (D141), ready to be dragged to
        /// its pitch.
        /// </summary>
        private void ChangeRestToNote(ChannelEvent rest)
        {
            var measures = EditableMeasures();
            if (measures == null || _vm == null) return;
            var edit = UndoableEdit.Begin("Change to note (notation)", EditDocument(), measures,
                new[] { rest.Channel }, AfterPitchRestore);
            var result = Services.Editing.EventKindChange.Change(measures, new ChannelEvent[] { rest },
                Services.Editing.EventKind.Note);
            var made = result.Changed.Select(c => c.New).OfType<ZyNote>().FirstOrDefault();
            if (made != null) NotationPitchEdit.MarkUserSet(measures, made);
            edit.Commit();
            if (made != null)
            {
                SelectFromHere(new ChannelEvent[] { made }, additive: false);
                SeekRollToNote(made);
            }
            _rebuildDebounce.Stop();
            RebuildContent();
            TraceLogger.LogInspectorEvent("Notation", made != null
                ? $"Rest in bar {rest.MeasureNumber}, channel {rest.Channel} changed to a note (MIDI {made.MidiNoteNum}); drag it to its pitch."
                : $"The rest in bar {rest.MeasureNumber} could not be changed to a note.");
        }

        // D419 second amendment: the piano roll's cursor to the clicked note's start, through
        // the main window (in the floating Notation window this view's own window is not it).
        private void SeekRollToNote(ChannelEvent note)
            => SeekRollTo(note.AbsoluteStartTime, "Moving the piano roll's cursor to the note");

        // The piano roll's cursor to a chronon, as a manual move (D419 second and third
        // amendments): notes silenced, a running playback goes on from there.
        private void SeekRollTo(ulong chronon, string what)
        {
            try
            {
                MainWindowOf()?.SeekRollCursorTo(chronon);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", what + " failed: " + ex.Message);
            }
        }

        // The main window holding the piano roll. In the floating Notation window (D415 first
        // amendment) the view's own window is not it, so the application's main window is asked.
        private MainWindow? MainWindowOf()
        {
            if (System.Windows.Window.GetWindow(this) is MainWindow own) return own;
            var app = System.Windows.Application.Current;
            return app != null && app.Dispatcher.CheckAccess() ? app.MainWindow as MainWindow : null;
        }

        // A note that came from a chant word (ProgenitorLink) writes its new pitch back into
        // the word's schematic, as the roll's drag does — the main window holds that path.
        // In the floating Notation window (D415 first amendment) the view's own window is
        // not the main window, so the application's main window is asked instead.
        private void BackPropagatePitch(ZyNote note, int midi)
        {
            if (note.ProgenitorLink is not { } link) return;
            try
            {
                var main = MainWindowOf();
                if (main != null && main.TryBackPropagateSelectedNotePitch(link, midi))
                    TraceLogger.LogInspectorEvent("LinkToTree",
                        $"Back-propagated pitch edit from the notation: sourceWordId='{link.SourceWordId}', entryIndex={link.EntryIndex}, midi={midi}");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Pitch write-back to the source word failed: " + ex.Message);
            }
        }

        /// <summary>
        /// The staff letters for the bars of one build: the cache is emptied, then each staff
        /// bar asks for the key or mode its channel stands in at the bar's start — the bar's
        /// key signature and its notes' spelling (D397 and its first amendment).
        /// </summary>
        private Func<int, Measure, StaffLetterMap> LettersForBuild()
        {
            _lettersCache.Clear();
            return LettersForBar;
        }

        private StaffLetterMap LettersForBar(int channel, Measure measure)
            => LettersAt(channel, measure.MeasureNumber, measure.StartTime);

        private Func<int, Measure, Models.Theory.ClefType?> ClefsForBuild()
        {
            _clefsCache.Clear();
            return ClefForBar;
        }

        /// <summary>
        /// The clef a channel's staff is drawn in at a bar (D408 second amendment): its clef
        /// marker in force at the bar's start, else the clef the program chooses for that bar
        /// by the instrument's common practice, a clef its metadata names being the part's own
        /// (D552 and its first amendment), else that named clef; null (a failed lookup) leaves
        /// the register's treble or bass. Asset mode reads the workspace's own markers.
        /// </summary>
        private Models.Theory.ClefType? ClefForBar(int channel, Measure measure)
        {
            if (!_clefsCache.TryGetValue(channel, out var clefs))
            {
                var vm = _vm;
                try
                {
                    if (vm?.IsAssetMode == true && vm.InputWorkspace != null)
                        clefs = new StaffClefs(vm.InputWorkspace.Measures, channel, null);
                    else if (vm?.Composition is { } composition)
                        clefs = new StaffClefs(composition.Measures, channel, composition.GetChannelMetadata(channel));
                }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent("Notation", "Clef lookup failed; the register's clef used: " + ex.Message);
                }
                _clefsCache[channel] = clefs;
            }
            return clefs?.At(measure.StartTime);
        }

        /// <summary>The staff letters in force for a note, for the drag's steps: its channel's key or mode where it stands.</summary>
        private StaffLetterMap LettersFor(ZyNote note)
            => LettersAt(note.Channel, note.MeasureNumber, note.AbsoluteStartTime - note.StartTime, note.StartTime);

        /// <summary>The same at a point inside a bar, as drawn: the key or mode the last change at or
        /// before it brought (D399 seventh amendment), else the one at the bar's start.</summary>
        private StaffLetterMap LettersAt(int channel, int measureNumber, ulong barStartChronon, ulong offset)
        {
            var atStart = LettersAt(channel, measureNumber, barStartChronon);
            if (offset == 0 || !EngravedKeyChanges.IsInstalled) return atStart;
            var measure = _measuresSnapshot?.FirstOrDefault(m => m.MeasureNumber == measureNumber);
            return measure == null ? atStart : KeyChangesInMeasure.At(offset, atStart, KeyChangesInBar(channel, measure));
        }

        // D399 seventh amendment: the keys that begin inside a bar, for the build and the drags.
        private IReadOnlyList<KeyChangeInMeasure> KeyChangesInBar(int channel, Measure measure)
        {
            var vm = _vm;
            try
            {
                if (vm == null) return Array.Empty<KeyChangeInMeasure>();
                return vm.IsAssetMode && vm.InputWorkspace != null
                    ? KeyChangesInMeasure.OfAsset(vm.InputWorkspace.Measures, channel, measure, vm.SourceAssetTemplate)
                    : KeyChangesInMeasure.Of(vm.Composition, channel, measure);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Reading the keys inside a bar failed: " + ex.Message);
                return Array.Empty<KeyChangeInMeasure>();
            }
        }

        /// <summary>
        /// The key or mode a channel stands in at a bar — the key-signature marker on the
        /// channel, else on the master channel, else the context's mode, else C major (which
        /// is also what the engraving draws for it). Asset mode takes the loaded melody asset's
        /// mode. Cached per channel and bar for the build; a marker placed inside a bar is read
        /// by <see cref="KeyChangesInBar"/>. The staff's drawing and the
        /// letters a drag steps by are the same: D408 seventh amendment (2026-11-22, his "Yes,
        /// show the letter on every chant staff") draws a chant mode's letter on every staff
        /// that stands in it, whatever sounds with it — D414 part 2a's drawing of a chant
        /// section that is not a solo in another idiom, or in its mode's sharps and flats, is
        /// withdrawn.
        /// </summary>
        private StaffLetterMap LettersAt(int channel, int measureNumber, ulong barStartChronon)
        {
            var key = (channel, measureNumber);
            if (_lettersCache.TryGetValue(key, out var cached)) return cached;
            var vm = _vm;
            var letters = StaffLetterMap.CMajor;
            if (vm != null)
            {
                try
                {
                    if (vm.IsAssetMode && vm.InputWorkspace != null)
                        letters = StaffLetterMap.ResolveForAsset(vm.InputWorkspace.Measures, channel, barStartChronon, vm.SourceAssetTemplate);   // D475: its own key marker first
                    else
                        letters = StaffLetterMap.Resolve(vm.Composition, channel, barStartChronon);
                }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent("Notation", "Key or mode lookup failed; C major letters used: " + ex.Message);
                }
            }
            _lettersCache[key] = letters;
            return letters;
        }

        private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            // The roll's content SOURCE changed under a standing tab — another composition
            // loaded (or the roll cleared), asset mode entered or left, a new asset
            // workspace — so the tab re-binds to what the roll shows now. The window never
            // needed this: re-clicking its Inspector button re-bound it by hand.
            if (e.PropertyName is nameof(PianoRollViewModel.Composition)
                or nameof(PianoRollViewModel.IsAssetMode)
                or nameof(PianoRollViewModel.AssetWorkspace))
            {
                BindContent();
                return;
            }

            if (e.PropertyName == nameof(PianoRollViewModel.CursorChronon))
            {
                FollowRollCursor();
                return;
            }

            // The name the title gives, typed in the Name box or given by a load or a save:
            // drawn once the typing has stopped.
            if (e.PropertyName == nameof(PianoRollViewModel.LoadedItemName))
            {
                if (_vm is { } shown && TitleOf(shown) != _titleSnapshot
                    && _renderedSource == (shown.IsAssetMode ? PlaybackContentSource.AssetWorkspace : PlaybackContentSource.Composition))
                {
                    _rebuildDebounce.Stop();
                    _rebuildDebounce.Interval = SettlingDelay;
                    _rebuildDebounce.Start();
                }
                return;
            }

            // D561: any change of the selection — a note or a rest selected alone (C124 second
            // amendment), or the roll's whole group — is drawn once the gesture that made it
            // has finished: a selection change passes through a cleared state first (the roll
            // clears, then selects). See NotationView.GroupSelection.cs.
            if (e.PropertyName is nameof(PianoRollViewModel.SelectedNote)
                or nameof(PianoRollViewModel.SelectedRest)
                or nameof(PianoRollViewModel.SelectedEvents)
                or nameof(PianoRollViewModel.SelectedChordTone))   // D562 first amendment: one note of a chord
                QueueSelectionUpdate();
        }

        // Scrolls the viewer so the selected note's first notehead is visible, once per
        // selection change; an already-visible note causes no movement. Leaves the flag
        // standing when the bounds are not ready, so RenderFinished completes it.
        private void ScrollSelectionIntoView()
        {
            var bl = NotationHost.Bounds;
            if (bl == null || _markedNotes.Count == 0) return;
            try
            {
                var atNote = _markedNotes[0];
                var beatBounds = bl.FindBeat(atNote.Beat);
                if (beatBounds?.Notes == null) return;
                foreach (var nb in beatBounds.Notes)
                {
                    if (!ReferenceEquals(nb.Note, atNote)) continue;
                    _scrollSelectionIntoView = false;
                    var b = nb.NoteHeadBounds;
                    if (NotationScroll.ViewportHeight <= 0) return;
                    double contentY = b.Y + ContentMargin;
                    double offset = NotationScroll.VerticalOffset;
                    double viewport = NotationScroll.ViewportHeight;
                    const double margin = 24;
                    if (contentY >= offset + margin && contentY + b.H <= offset + viewport - margin) return;
                    NotationScroll.ScrollToVerticalOffset(Math.Max(0, contentY - viewport / 2));
                    return;
                }
            }
            catch { /* bounds mid-rebuild; the next RenderFinished completes it */ }
        }

        // The color the selected note and the selected rest are engraved in, on both grounds:
        // #FF4242 (D559 first amendment, his order 2026-12-01: "The magenta doesn't stand out
        // quite well enough. Try this for the highlight color in the notation window.
        // #FF4242"). Before it: the cursor's magenta (D559, one evening), and before that the
        // house highlight teal (ZySplitBorderHighlight, #02D1D4), which he could not see on a
        // bright ground. The cursor line keeps its magenta.
        internal static readonly System.Windows.Media.Color NoteSelectionColor =
            System.Windows.Media.Color.FromRgb(0xFF, 0x42, 0x42);

        // The selection's color as an engraving color for alphaTab.
        private static AtColor SelectionColor()
            => new AtColor(NoteSelectionColor.R, NoteSelectionColor.G, NoteSelectionColor.B, 255);

        // ------------------------------------------------------------------ lane controls

        // Ground toggle: flip between black-on-white and white-on-black, then re-render.
        private void InvertButton_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            _blackGround = !_blackGround;
            ApplyRender();
        }

        // Gray slider: update the readout, apply the value — on the black ground it is
        // the engraving gray (a render setting, so re-render); on the white ground it is
        // the ground's own gray (a brush change only, no render) — and persist via
        // load-modify-save so concurrent settings edits aren't clobbered.
        private void GraySlider_ValueChanged(object sender, System.Windows.RoutedPropertyChangedEventArgs<double> e)
        {
            if (GrayReadout != null)
                GrayReadout.Text = $"{Math.Round(e.NewValue)}%";

            if (_seedingGraySlider) return;

            if (_blackGround) ScheduleRender();
            else ApplyGroundBrush();
            try
            {
                var store = new Zylafaun.Services.Settings.SharedSettingsStore();
                var s = store.Load();
                s.NotationDarkFontGrayPercent = e.NewValue;
                store.Save(s);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Saving gray setting failed: " + ex.Message);
            }
        }

        // Font-size slider: update the readout and re-render at the new scale, once the
        // drag settles. A scale change also changes how many bars fit a page, so paging
        // marks itself stale.
        private void ScaleSlider_ValueChanged(object sender, System.Windows.RoutedPropertyChangedEventArgs<double> e)
        {
            if (ScaleReadout != null)
                ScaleReadout.Text = $"{Math.Round(e.NewValue * 100)}%";
            if (_pageMode) _paginationDirty = true;
            ScheduleRender();
        }

        // The lane's status readout (the window's chrome title bar carried this line
        // while the notation was a window). What is set here is the standing text; the
        // " — engraving" suffix comes and goes with the layouts in flight.
        private void SetStatus(string text)
        {
            if (!text.EndsWith(" — engraving", StringComparison.Ordinal)) _statusBase = text;
            StatusReadout.Text = _rendersInFlight > 0 ? _statusBase + " — engraving" : _statusBase;
        }
    }
}
