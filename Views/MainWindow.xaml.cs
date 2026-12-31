using AvalonDock.Layout;
using AvalonDock.Layout.Serialization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Zylafaun.Diagnostics;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Settings;
using Zylafaun.Services.Generators.ByzantineChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.ChantStudio;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        // DEV-TOOLS GATE
        // This is a simple, explicit runtime switch for exposing developer-only UI.
        // It is intended to prevent accidental use in normal builds; it is NOT a security boundary.
        // To enable dev tools locally, set this to true.
        private const bool EnableDevTools = false;

        // Blackboard + abstractions (no scheduler needed - direct execution)
        private readonly InMemoryBlackboard _board = new();
        private readonly CompositionRoot _compositionRoot;
        private readonly CancellationTokenSource _cts = new();
        private AvalonDock.DockingManager? _dockingManager;

        /// <summary>Collapses the right-hand tabbed window to a band and restores it (D474).</summary>
        private RightHandWindowCollapse? _rightHandWindowCollapse;

        /// <summary>Runs a layout save with the right-hand tabbed window at its open width, so
        /// a saved layout never records the band (D474: the collapse is not kept).</summary>
        private void SaveWithRightHandWindowOpen(Action save)
        {
            if (_rightHandWindowCollapse != null) _rightHandWindowCollapse.WithWindowOpenForSaving(save);
            else save();
        }
        private readonly PlaybackEngine _playbackEngine = new();
        private readonly WindowSettingsStore _windowSettingsStore = new();
        private readonly WordStalenessTracker _wordStalenessTracker = new();
        private readonly WordSurfaceSyncService _wordSurfaceSyncService;
        private string? _currentFilePath;
        private DiatonicModalMonophonyStudioWindow? _modalChantStudioWindow;
        private Dialogs.TwelveToneRowDialog? _twelveToneRowDialog;
        private ContrapuntalStylesWindow? _contrapuntalStylesWindow;

        // Title-bar colors (Windows 11 DWMWA_CAPTION_COLOR / DWMWA_TEXT_COLOR).
        // COLORREF byte order is 0x00BBGGRR, so house highlight #1DDDE0 -> 0x00E0DD1D.
        // Background is black to continue the black menu bar directly below it.
        private const int DwmwaCaptionColor = 35;
        private const int DwmwaTextColor = 36;
        private const int TitleBarBackgroundColorRef = 0x00000000;
        private const int TitleBarTextColorRef = 0x00E0DD1D;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var hwnd = new WindowInteropHelper(this).Handle;
            int titleBackgroundColor = TitleBarBackgroundColorRef;
            DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref titleBackgroundColor, sizeof(int));
            int titleTextColor = TitleBarTextColorRef;
            DwmSetWindowAttribute(hwnd, DwmwaTextColor, ref titleTextColor, sizeof(int));

            HwndSource.FromHwnd(hwnd)?.AddHook(DeviceChangeHook);

            // D430: the box at the bottom right corner that names each long process running.
            Controls.LongRunningWorkIndicator.Start(this);
        }

        private const int WmDeviceChange = 0x0219;
        private const int DbtDevNodesChanged = 0x0007;
        private const int DbtDeviceArrival = 0x8000;
        private const int DbtDeviceRemoveComplete = 0x8004;

        // Windows' notice that a device was connected or removed. The window only
        // passes it on; opening and closing the MIDI devices is the services' work.
        private static IntPtr DeviceChangeHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WmDeviceChange)
            {
                int kind = wParam.ToInt32();
                if (kind == DbtDevNodesChanged || kind == DbtDeviceArrival || kind == DbtDeviceRemoveComplete)
                    Services.Midi.MidiDevicePresence.NotifyDevicesChanged();
            }
            return IntPtr.Zero;
        }

        public MainWindow()
        {
            StartupLogger.Log("MainWindow.ctor entered");

            _wordSurfaceSyncService = new WordSurfaceSyncService(_wordStalenessTracker);

            // D141 notification guard (fifth amendment: check first and
            // confirm, never after the fact): the service holds the
            // operation; the view supplies only the asking — the house
            // MessageBoxLite confirmation, owned by this window when it is
            // up. The answer travels back as the caller's permission.
            Services.NotificationGuard.Confirmer = message =>
                Dispatcher.Invoke(() => Dialogs.MessageBoxLite.ShowConfirmOverride(
                    message, "Notification guard", IsLoaded ? this : null,
                    overrideButtonText: "Proceed", cancelButtonText: "Cancel"));

            // Ruling C147: the question whether to keep a counterpoint piece whose last
            // chord could only be closed by breaking the style's rule. Keep is the safe
            // default (the piece is not lost by Esc or the corner X); Reject only by its
            // own button. Asked from the composing worker, shown on this window's thread.
            Services.Composing.LastChordNegotiation.Asker = message =>
                !Dispatcher.Invoke(() => Dialogs.MessageBoxLite.ShowConfirmOverride(
                    message, "Counterpoint: the last chord", IsLoaded ? this : null,
                    overrideButtonText: "Reject this seed", cancelButtonText: "Keep this piece",
                    mode: Dialogs.MessageBoxLiteMode.OptionSelection));

            // Ruling C165 seventh to ninth amendments (2026-12-03): where the Counterpoint agent
            // scouts a given melody that is not in chant note lengths, a rest of a whole note's
            // equivalent or longer is put to the user: the melody sounds through it, or has left
            // there; a checkbox says whether to ask at each such rest. The same hook pattern as
            // the last chord's question above. (In an Audit the melody stands on no score yet,
            // so the dialog names the rest's place by the melody's own bar and beat.)
            Services.Composing.ByLengthPitchTogetherWriting.AskAboutRest = rest => Dispatcher.Invoke(() =>
            {
                long whole = (long)Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                // Ruling C168 (2026-12-04): a melody standing in a span of a score is named by
                // the rest's measure and beat in the score.
                string place = rest.PlaceInTheScore is { Length: > 0 } inTheScore
                    ? $"{inTheScore} of the score"
                    : $"bar {rest.Start / whole + 1}, beat {(rest.Start % whole) / (double)(whole / 4) + 1:0.##} of the melody";
                int choice = Dialogs.MessageBoxLite.ShowChoicesWithCheck(
                    $"The given melody '{rest.MelodyName}' rests from {place}, for "
                    + $"{rest.WholeNotes:0.##} whole note(s) counted in the melody's own ordinary note.\n\n"
                    + "Is the melody still sounding through this rest, or has it left there?\n\n"
                    + "Where it has left, the generated voices go on without it until it enters again, and the "
                    + "stretch after the rest takes a limit from its own notes if it holds notes enough (the "
                    + "temporary list 'Least given notes of a stretch' in the Counterpoint Agent Studio window, "
                    + "to the right of 'Writing technique').\n\n"
                    + "With 'Ask me at each such rest' not ticked, the choice you make now is applied without a "
                    + "notice at every later such rest shorter than two measures. A rest of two measures or longer "
                    + "is put to you again, unless another given melody sounds through it.",
                    "Counterpoint agent: a rest in the given melody", IsLoaded ? this : null,
                    new[] { "The melody sounds through this rest", "The melody has left at this rest" },
                    "Ask me at each such rest", checkedAtFirst: true, out bool askEachTime,
                    cancelButtonText: "Close (the melody sounds through)");
                return new Services.Composing.GivenMelodyRestAnswer(
                    choice == 1 ? Services.Composing.GivenMelodyRestChoice.HasLeft
                                : Services.Composing.GivenMelodyRestChoice.SoundsThrough,
                    askEachTime);
            });

            // Ruling C169 first amendment (2026-12-05, his "When a melody opens a phrase in long,
            // even notes, notify the user of that option with a checkbox for whether or not to
            // continue to have that choice"): asked from Apply to Span, before the agent runs, for
            // each phrase the melody opens in long even notes. Closing the box any other way is
            // the point of imitation, as before.
            Services.Composing.ChordalBlockOpeningOffer.Asker = question => Dispatcher.Invoke(() =>
            {
                int choice = Dialogs.MessageBoxLite.ShowChoicesWithCheck(
                    Services.Composing.ChordalBlockOpeningOffer.QuestionText(question),
                    Services.Composing.ChordalBlockOpeningOffer.Caption, IsLoaded ? this : null,
                    Services.Composing.ChordalBlockOpeningOffer.Choices,
                    Services.Composing.ChordalBlockOpeningOffer.CheckText,
                    checkedAtFirst: true, out bool keepOffering,
                    cancelButtonText: Services.Composing.ChordalBlockOpeningOffer.CloseText);
                return new Services.Composing.ChordalBlockOpeningAnswer(choice == 0, keepOffering);
            });

            // Before any lane paints: the saved asset-mode note colour is a static on
            // NoteChannelColors that the lane reads at render time.
            ApplyAssetModeNoteColorFromSettings();

            // Same pattern for the note lanes' B/C and E/F boundary lines: their
            // brightness and short-lane dimming are statics on NoteChannelLane.
            ApplyLaneBoundaryLineSettings();

            // MIDI devices (D281): open the saved output and input devices, by
            // name. A missing or unplugged device leaves that side closed and
            // logs why; nothing throws at startup.
            OpenMidiDevicesFromSettings();

            // After the MIDI out ports: Kontakt is ready when it listens to one of them
            // (D281 eleventh amendment).
            Services.Midi.KontaktPresence.Start();

            InitializeComponent();

            // A test copy never takes the keyboard (D417): its window opens unactivated. WPF
            // will not open a maximized window unactivated, so a test copy's window opens
            // unmaximized (RestoreWindowConfiguration has it fill the work area instead).
            if (App.IsTestCopy)
            {
                ShowActivated = false;
                WindowState = WindowState.Normal;
            }

            // Several worktrees run at once and every one of their executables is
            // named Zylafaun. The title names the tree and the branch it was built
            // from, with the distinguishing part first because taskbar buttons
            // truncate from the right.
            Title = Services.Infrastructure.BuildIdentity.WindowTitle;

            deepStructureControl.WordEdited += DeepStructureControl_WordEdited;
            deepStructureControl.WordRegenerateRequested += DeepStructureControl_WordRegenerateRequested;
            deepStructureControl.NodeRegenerateRequested += DeepStructureControl_NodeRegenerateRequested;
            deepStructureControl.NodeDeleteRequested += DeepStructureControl_NodeDeleteRequested;
            deepStructureControl.NodeSelected += DeepStructureControl_NodeSelected;
            deepStructureControl.NavigateToTimelineRequested += DeepStructureControl_NavigateToTimelineRequested;
            deepStructureControl.PhraseSoundRequested += (_, e) =>
            {
                if (e.Phrase is { } phrase) pianoRollView.PlayOrStopPhrase(phrase, e.Start);
                else pianoRollView.StopPhrase();
            };
            pianoRollView.PhraseNoteSounding += deepStructureControl.MarkSoundingNote;
            // D508 fifteenth amendment: the voices' notes are those of the score the tree belongs to.
            deepStructureControl.ScoreOfTree = root => ScoreWithTree(pianoRollView.DataContext, root);
            _wordStalenessTracker.StaleWordsChanged += (_, _) => UpdateStaleWordStatus();

            // Tint the OS title bar to a medium gray (Win11 22H2+; no-op on older OS).
            WindowChromeHelper.ApplyCaptionColor(this, Color.FromRgb(0x80, 0x80, 0x80));

            // Hide dev-only menu entries unless explicitly enabled.
            if (!EnableDevTools && devToolsMenuItem != null)
            {
                devToolsMenuItem.Visibility = Visibility.Collapsed;
                devToolsMenuItem.IsEnabled = false;
            }

            StartupLogger.Log($"MainWindow.ctor after InitializeComponent: Visibility={Visibility}, WindowState={WindowState}, ShowInTaskbar={ShowInTaskbar}, Left={Left}, Top={Top}, Width={Width}, Height={Height}");

            blackboardInspector.BlkBoard = _board; // wire the Blackboard to the board

            // Wire Inspector to TraceLogger for verbose chant generation logging
            TraceLogger.SetInspector(inspectorControl);

            // Build-stamp the session as the first Inspector line. Repeated
            // "still broken" retests against a stale binary (the exe copy is
            // blocked whenever the app is running during a build) are
            // indistinguishable from real failures without this — the stamp
            // settles WHICH build produced any pasted log (cf. ISS-046).
            try
            {
                string asmPath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                TraceLogger.LogInspectorEvent("Session",
                    $"Binary built {System.IO.File.GetLastWriteTime(asmPath):yyyy-MM-dd HH:mm:ss}");
            }
            catch { }

            // Initialize abstractions and composition root
            var channelCreator = new SurfaceChannelCreator("surface-channel-creator", treeId: "treeA");
            var tempo = new TempoFunctionAbstraction("tempo-func-1", treeId: "treeA");
            var rhythm = new ExampleRhythmAbstraction("rhythm-1", treeId: "treeA");

            _compositionRoot = new CompositionRoot(
                id: "composition-root",
                treeId: "treeA",
                channelCreator: channelCreator,
                tempoFunc: tempo,
                targets: rhythm);

            WireAssetExplorerToPianoRoll();
            WireInspectorFirstCompositionToPianoRoll();
            WireSketchToComposition();
            Loaded += MainWindow_Loaded;

            ContentRendered += (_, __) =>
            {
                StartupLogger.Log($"MainWindow.ContentRendered: IsVisible={IsVisible}, WindowState={WindowState}, ActualWidth={ActualWidth}, ActualHeight={ActualHeight}, Left={Left}, Top={Top}");
            };

            Activated += (_, __) =>
            {
                StartupLogger.Log($"MainWindow.Activated: IsVisible={IsVisible}, WindowState={WindowState}");
            };

            Closed += (_, __) =>
            {
                StartupLogger.Log("MainWindow.Closed");
                SaveWindowConfiguration();
                _playbackEngine.Dispose();
            };
        }

        private void InitInference()
        {
            // No longer needed - abstractions initialized in constructor
        }

        private void SyncPianoRollTransport()
        {
            try
            {
                if (pianoRollView == null)
                {
                    return;
                }

                bool isDisplayed = pianoRollView.IsVisible == true;
                if (!isDisplayed)
                {
                    pianoRollView.UpdateTransportAvailability(isActive: false);
                    return;
                }

                var vm = pianoRollView.DataContext as PianoRollViewModel;
                bool hasComposition = vm?.Composition != null;
                bool hasWorkspace = vm?.IsAssetMode == true && vm.InputWorkspace != null;
                bool hasAnyNotes = false;
                try
                {
                    // ISS-159: sounding, so a document holding only chords enables the transport.
                    hasAnyNotes = vm?.Composition?.Measures
                        .SelectMany(m => m.GetAllEvents())
                        .SoundingNotes()
                        .Any() == true;
                    if (!hasAnyNotes && hasWorkspace)
                        hasAnyNotes = vm!.InputWorkspace!.GetSoundingNotes().Any();
                }
                catch { }

                bool isActiveDoc = pianoRollDocument?.IsActive == true || pianoRollDocument?.IsSelected == true;

                // Primary rule: only enable when the document is active.
                // Fallback: if notes exist, allow enablement even if AvalonDock's active flags are stale.
                bool allow = (hasComposition || hasWorkspace) && (isActiveDoc || hasAnyNotes);

                // KeyPad needs a stricter gate: only when the piano roll is truly the focused content.
                // IsSelected stays true for the sole document tab even when anchorables have focus.
                bool isPianoRollFocused = _dockingManager?.ActiveContent == pianoRollView;

                pianoRollView.UpdateTransportAvailability(isActive: allow, isDocumentOpen: isPianoRollFocused);
            }
            catch { }
        }

        private async void MainWindow_Loaded(object? sender, RoutedEventArgs e)
        {
            StartupLogger.Log($"MainWindow.Loaded entered: IsVisible={IsVisible}, WindowState={WindowState}, ActualWidth={ActualWidth}, ActualHeight={ActualHeight}");

            // Ensure transport starts disabled until we can positively confirm the piano roll is displayed.
            try { pianoRollView?.UpdateTransportAvailability(isActive: false); } catch { }

            // Find the DockingManager in the visual tree
            _dockingManager = FindVisualChild<AvalonDock.DockingManager>(this);
            StartupLogger.Log($"MainWindow.Loaded: DockingManager found={_dockingManager != null}");

            // AvalonDock appends its theme dictionary to DockingManager.Resources.MergedDictionaries
            // AFTER XAML parsing, so any XAML-merged overrides are shadowed (last-merged-wins).
            // Re-merge our override dictionary here so it sits at the end and wins.
            if (_dockingManager != null)
            {
                try
                {
                    var overrideDict = new ResourceDictionary
                    {
                        Source = new Uri("/Styles/AvalonDockThemeOverride.xaml", UriKind.Relative)
                    };
                    _dockingManager.Resources.MergedDictionaries.Add(overrideDict);
                }
                catch (Exception ex)
                {
                    StartupLogger.Log($"MainWindow.Loaded: failed to apply AvalonDock override: {ex.Message}");
                }
            }

            // Re-evaluate transport when active content changes (e.g. user clicks an anchorable)
            if (_dockingManager != null)
            {
                _dockingManager.ActiveContentChanged += (_, __) => SyncPianoRollTransport();

                // Keep every anchorable pane's tab strip alphabetized by
                // Title. Sort lives on the view (ItemCollection
                // .SortDescriptions), not on LayoutAnchorablePane.Children,
                // so saved layouts and the model order are not modified.
                // Re-apply after LayoutChanged because AvalonDock may create
                // new LayoutAnchorablePaneControl instances when the layout
                // structure changes; the call is idempotent.
                ApplyAlphabeticalTabSort();
                _dockingManager.LayoutChanged += (_, __) =>
                    Dispatcher.BeginInvoke(
                        (Action)ApplyAlphabeticalTabSort,
                        System.Windows.Threading.DispatcherPriority.Loaded);

                // D416: the side panels' X hides them, a closed Sketch lets go of its view
                // so View ▸ Sketch can show it again, and the tab row keeps its fixed order.
                _dockingManager.AnchorableClosing += DockingManager_AnchorableClosing;
                _dockingManager.DocumentClosed += DockingManager_DocumentClosed;
                // D415 fifth amendment: no Windows opening animation on the docking window a
                // Notation change creates.
                _dockingManager.LayoutFloatingWindowControlCreated += DockingManager_FloatingWindowCreated;
                _dockingManager.LayoutChanged += (_, __) => WatchMainDocumentOrder();
                WatchMainDocumentOrder();

                // D474: the right-hand tabbed window has no title bar, and the button at the
                // right end of the tab row collapses it to a band and restores it.
                _rightHandWindowCollapse = new RightHandWindowCollapse(_dockingManager);
                CommandBindings.Add(new System.Windows.Input.CommandBinding(RightHandWindowChrome.ToggleCollapseCommand,
                    (_, __) => _rightHandWindowCollapse?.Toggle()));
                // D557 (his order 2026-11-30): Ctrl+B in the main window does what that
                // button does. Read as the key comes down from the window, before any panel,
                // lane or text box inside it sees the key, so it works wherever the keyboard is.
                PreviewKeyDown += (_, e) =>
                {
                    if (!RightHandWindowChrome.IsToggleCollapseKey(e.Key, System.Windows.Input.Keyboard.Modifiers) || e.IsRepeat) return;
                    _rightHandWindowCollapse?.Toggle();
                    e.Handled = true;
                };

                // TEMPORARY (2026-10-30): the record of his docking actions, until the crash
                // he met while moving a window is found (Diagnostics/DockingActionTrace.cs).
                DockingActionTrace.Start();
                DockingActionTrace.Watch(this);
                _dockingManager.LayoutChanged += (_, __) => TraceLayoutChanges();
                TraceLayoutChanges();
            }

            // Restore window position/size/state from previous session
            RestoreWindowConfiguration();

            // The docking Notation's return button and Ctrl+drag (D415 fourth amendment) and
            // the floating windows' maximize glyph (D416) reach each floating docking window
            // as it loads — registered BEFORE the layout loads, so that the floating windows
            // a saved layout brings back are reached too.
            RegisterNotationDockingHooks();

            // Auto-load layout (prefers last session, falls back to default)
            LoadDefaultLayout();

            ApplySharedPlaybackSettingsToUi();

            // Keep Piano Roll transport enablement in sync with document activation/visibility.
            try
            {
                if (pianoRollDocument != null)
                {
                    pianoRollDocument.IsActiveChanged += (_, __) => SyncPianoRollTransport();
                    pianoRollDocument.IsSelectedChanged += (_, __) => SyncPianoRollTransport();
                    pianoRollDocument.PropertyChanged += (_, __) => SyncPianoRollTransport();

                    // Also re-evaluate when the VM assigns/clears a composition.
                    if (pianoRollView?.DataContext is PianoRollViewModel vm)
                    {
                        vm.PropertyChanged += (_, args) =>
                        {
                            try
                            {
                                if (args.PropertyName == nameof(PianoRollViewModel.Composition) ||
                                    args.PropertyName == nameof(PianoRollViewModel.ActiveDataChannels))
                                {
                                    SyncPianoRollTransport();
                                }
                            }
                            catch { }
                        };

                        vm.WorkspaceCleared += (_, __) =>
                        {
                            try
                            {
                                // The Clear button empties every view of the
                                // asset. Close any modeless editor windows that
                                // are showing the now-cleared asset (Word Editor,
                                // note/event editor, phrase/suite properties)
                                // before the Navigator tree is blanked, so none
                                // are left editing content that no longer exists.
                                CloseOpenAssetViews();

                                deepStructureControl.TreeRoot = null;

                                // Clear fully resets the piano-roll → Navigator
                                // linkage (ISS-046 follow-up): the LinkToTree
                                // toggle goes OFF (TwoWay-bound, so the button
                                // visually resets instead of sitting stuck-ON
                                // over an empty workspace), and the session
                                // fallback tree is dropped — the cleared chant
                                // is no longer a valid resolution target, and a
                                // stale fallback would resurrect the OLD
                                // chant's tree after the next asset loads.
                                // Note an ordinary studio-window close does NOT
                                // come through here and must keep the fallback
                                // (see _lastShownChantTreeRoot).
                                _lastShownChantTreeRoot = null;
                                if (pianoRollView != null)
                                {
                                    pianoRollView.LinkSelectionToTree = false;
                                    // Nothing left to save once the view is cleared,
                                    // so drop the Save button's red unsaved-changes ring.
                                    pianoRollView.SetStudioEditsUnsaved(false);
                                }

                                // The composition is gone with the clear, so the
                                // transport must stop offering its channels.
                                SyncPianoRollTransport();
                            }
                            catch { }
                        };
                    }

                    SyncPianoRollTransport();
                }
            }
            catch { }

            try
            {
                if (pianoRollView != null)
                {
                    pianoRollView.TransportAvailabilityRequested += (_, isDisplayed) =>
                    {
                        try
                        {
                            if (!isDisplayed)
                            {
                                pianoRollView.UpdateTransportAvailability(isActive: false);
                                return;
                            }

                            // Reuse the same gating as the document-based logic.
                            SyncPianoRollTransport();
                        }
                        catch { }
                    };

                    // Clear Word-editor and tree selections when the user
                    // manually jumps the playhead (transport buttons, marker-
                    // lane click). Playback advancement does NOT trigger this —
                    // it uses a lower-level positioning path and is expected to
                    // maintain / re-establish highlights on its own. Drag is
                    // handled separately via PlayheadDragStarted/Released below.
                    pianoRollView.PlayheadManuallyMoved += (_, _) =>
                    {
                        try { deepStructureControl?.ClearSelectionsForManualCursorMove(); }
                        catch { }
                    };

                    // Clear the selection highlight (and blank any open Word
                    // Editor) while the user holds and moves the playhead, so
                    // the displayed highlight doesn't lie about the new
                    // location. The tree itself remains visible — only the
                    // selection highlight disappears. On release, we reselect
                    // the word at the new playhead position and repopulate
                    // the editor.
                    pianoRollView.PlayheadDragStarted += (_, _) =>
                    {
                        try
                        {
                            deepStructureControl?.ClearSelectionsForManualCursorMove();
                        }
                        catch { }
                    };
                    pianoRollView.PlayheadDragReleased += (_, _) =>
                    {
                        try
                        {
                            // Precise path: the surface note overlapping the
                            // playhead goes to SyncSelectionFromPianoRoll, which
                            // highlights the source word in the Navigator and
                            // retargets any open Word Editor with the schematic
                            // entry that produced the note. The note is NOT
                            // selected: the selection and the cursor are
                            // independent (D565; before it the release selected
                            // the note, so the selection followed the cursor).
                            if (pianoRollView.NoteNearestPlayhead() is { } nearNote)
                            {
                                SyncSelectionFromPianoRoll(nearNote);
                                return;
                            }
                            // Fallback: no surface note found (empty timeline
                            // or playhead far from any event). Highlight the
                            // word leaf without entry index; leave the editor
                            // blank (retargetOpenEditor: false) since there is
                            // no specific note to highlight in it.
                            var leaf = pianoRollView.GetWordLeafAtCurrentPlayhead();
                            if (leaf != null)
                                deepStructureControl?.SelectNodeById(leaf.Id,
                                    highlightEntryIndex: null,
                                    openWordEditor: false,
                                    retargetOpenEditor: false);
                        }
                        catch { }
                    };

                    // The piano roll's treble-clef button (D415 and its first amendment):
                    // on opens the Notation view in a floating window, off closes it.
                    pianoRollView.NotationWindowToggled += (_, open) =>
                    {
                        if (open) OpenNotationWindow();
                        else CloseNotationWindow();
                    };

                    // D480 second amendment: the cursor lane's Apply agent submenu.
                    pianoRollView.ApplyAgentToSpanRequested += (_, agent) => ApplyAgentToSpan(agent);
                    // D583 eighth amendment: "Generate this passage again" opens the same box,
                    // set for the agent the piece holds.
                    pianoRollView.GenerateAgainRequested += (_, _) =>
                        ApplyAgentToSpan(Zylafaun.Models.Spans.SpanAgent.Counterpoint, thePiecesOwnAgent: true);
                }
            }
            catch { }

            // A test copy given a file opens it once everything has loaded (D417); so does a
            // copy started on a file by itself, as by a double click on it (D510).
            if ((App.TestCopyOpenPath ?? App.LaunchFilePath) is string startPath)
                _ = Dispatcher.BeginInvoke(new Action(() => OpenFileAtStart(startPath)),
                    System.Windows.Threading.DispatcherPriority.ApplicationIdle);

            // ISS-282: a melody asset the library holds and the program cannot read is named to
            // the user, now and whenever the library is read again.
            Services.MelodyAssetManager.Instance.AssetsChanged += (_, _) => NameUnreadableMelodiesSoon();
            NameUnreadableMelodiesSoon();

            // D510: under the one-copy rule a later copy hands this one its start.
            if (App.OneCopyClaim is { } claim)
                claim.Summoned += path => Dispatcher.BeginInvoke(new Action(() => AnswerLaterCopy(path)));

            // No scheduler - direct execution
            await Task.CompletedTask;
        }

        private readonly HashSet<string> _unreadableMelodiesNamed = new(StringComparer.Ordinal);

        private void NameUnreadableMelodiesSoon() => _ = Dispatcher.BeginInvoke(
            new Action(NameUnreadableMelodies), System.Windows.Threading.DispatcherPriority.ApplicationIdle);

        /// <summary>
        /// A message box naming each melody asset that could not be read, once in a run of the
        /// program (ISS-282). A test copy says it in the startup log only (D417).
        /// </summary>
        private void NameUnreadableMelodies()
        {
            var names = Services.MelodyAssetManager.Instance.UnreadableAssets
                .Select(u => u.Name).Where(_unreadableMelodiesNamed.Add).ToList();
            if (names.Count == 0) return;
            StartupLogger.Log("Melody assets that could not be read: " + string.Join("; ", names));
            if (!App.IsTestCopy)
                MessageBoxLite.Show(Services.UnreadableMelodies.Words(names), "Melody assets", this);
        }

        /// <summary>
        /// D510: a copy started while this one runs ended at once and handed over the file it
        /// was given, if any. This window comes to the front, restored if it was minimized, and
        /// the file opens as a dropped file does (D355): when the piano roll holds a piece, a
        /// box asks first whether to save it or let it go, and Cancel leaves it as it was.
        /// </summary>
        private void AnswerLaterCopy(string? path)
        {
            StartupLogger.Log($"One-copy rule (D510): a later copy handed over {path ?? "nothing"}.");
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            if (!App.IsTestCopy)
            {
                Activate();
                // Activate alone may only flash the taskbar button; a moment on top brings it
                // in front of the window he was in.
                Topmost = true;
                Topmost = false;
            }
            if (!string.IsNullOrWhiteSpace(path)) OpenDroppedFile(path, boxTitle: "Open file");
        }

        /// <summary>
        /// Opens a composition or MIDI file as File ▸ Open does, without its dialog: a test
        /// copy's <c>--open</c> (D417), so a check can run on a piece with nothing typed, or a
        /// file the program was started on (D510).
        /// </summary>
        private void OpenFileAtStart(string path)
        {
            try
            {
                using (Services.Infrastructure.LongRunningWork.Begin($"Opening {Path.GetFileName(path)}"))
                {
                    if (Services.Midi.MidiFileImporter.IsMidiPath(path))
                        InstallMidiFile(path);
                    else
                    {
                        var (comp, fileDto) = CompositionFileService.Load(path);
                        InstallComposition(comp, path);
                        // As File ▸ Open: the layout a composition was saved with (D482
                        // fourth amendment).
                        ApplyCompositionLayout(fileDto.WindowLayout);
                    }
                }
                TraceLogger.LogInspectorEvent("TestCopy", $"Opened {Path.GetFileName(path)} at start.");
                StartupLogger.Log($"OpenFileAtStart: opened {path}");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("TestCopy", $"Could not open {path} at start: {ex.Message}");
                StartupLogger.Log($"OpenFileAtStart: could not open {path}: {ex}");
            }
        }

        private void ApplySharedPlaybackSettingsToUi()
        {
            _playbackEngine.TryApplySettings();

            if (pianoRollView?.DataContext is PianoRollViewModel vm)
            {
                vm.SoundfontPlayer = _playbackEngine.Player;
            }
        }

        /// <summary>
        /// Creates an <see cref="XmlLayoutSerializer"/> with a callback that migrates
        /// legacy ContentIds (e.g. "explorerControl" → "assetExplorerControl") so that
        /// saved layouts from before the Explorer→AssetExplorer rename still restore correctly.
        /// </summary>
        private XmlLayoutSerializer CreateLayoutSerializer()
        {
            var serializer = new XmlLayoutSerializer(_dockingManager);
            serializer.LayoutSerializationCallback += (_, args) =>
            {
                // Map legacy "explorerControl" ContentId to the current AssetExplorer control.
                if (args.Model.ContentId is "explorerControl")
                {
                    args.Content = assetExplorerControl;
                    args.Model.Title = "Assets";
                }

                // The docking Blackboard of a named layout or a composition's layout (D482
                // fourth amendment): it takes the one Blackboard view, which ApplyLayout freed
                // first. Should the view still be held elsewhere, the entry is dropped.
                if (args.Model.ContentId == BlackboardDockingContentId)
                {
                    if (args.Model is AvalonDock.Layout.LayoutAnchorable tool && BlackboardViewIsFree())
                        args.Content = AttachBlackboardDocking(tool);
                    else
                        args.Cancel = true;
                }

                // The Motivic Row Studio tab is NOT restored from a saved layout
                // (his ruling 2026-08-08, D116): it comes up only when Amanuenses
                // > 12-Tone Motivic Row Studio is clicked (Asset Creation > Atonalities
                // > Motivic Row Composition until D424).
                // Layouts written on 2026-08-07 and 2026-08-08 hold it under
                // one of two ContentIds ("toneRowAtonalityView" was its name
                // for a few hours between D113's first amendment and D114);
                // both are left without content here and the document itself is
                // dropped by DiscardRestoredOnDemandDocuments after the
                // deserialize, since a callback cannot remove a node.
            };
            return serializer;
        }

        /// <summary>
        /// Puts the Sketch tab back at the far left of the Piano Roll's tab row when no
        /// Sketch tab stands anywhere. Runs after every layout load — a layout saved before
        /// the Sketch tab existed, or saved with the Sketch closed (it has had an X since
        /// D416), does not name it — so each launch opens with the Sketch; and View ▸ Sketch
        /// runs it to open a closed Sketch again. The same view comes back, holding what it
        /// held when it was closed.
        /// </summary>
        private void EnsureSketchDocument()
        {
            if (_dockingManager?.Layout == null) return;

            var docs = _dockingManager.Layout.Descendents()
                .OfType<AvalonDock.Layout.LayoutDocument>().ToList();
            if (docs.Any(d => ReferenceEquals(d.Content, sketchView) || d.ContentId == "sketchView"))
                return;

            var pianoDoc = docs.FirstOrDefault(d => ReferenceEquals(d.Content, pianoRollView));
            var pane = pianoDoc?.Parent as AvalonDock.Layout.LayoutDocumentPane
                       ?? _dockingManager.Layout.Descendents()
                              .OfType<AvalonDock.Layout.LayoutDocumentPane>().FirstOrDefault();
            if (pane == null)
            {
                StartupLogger.Log("EnsureSketchDocument: no document pane found; Sketch tab not restored");
                return;
            }

            var doc = new AvalonDock.Layout.LayoutDocument
            {
                Title = "Sketch",
                ContentId = "sketchView",
                CanClose = true,
                IsEnabled = IsSketchAvailable(),
                Content = sketchView
            };
            pane.Children.Insert(0, doc);
            StartupLogger.Log("EnsureSketchDocument: Sketch tab inserted at the far left of the tab row");
        }

        private AvalonDock.Layout.LayoutDocument? FindSketchDocument()
            => _dockingManager?.Layout?.Descendents()
                .OfType<AvalonDock.Layout.LayoutDocument>()
                .FirstOrDefault(d => ReferenceEquals(d.Content, sketchView));

        private AvalonDock.Layout.LayoutDocument? FindPianoRollDocument()
            => _dockingManager?.Layout?.Descendents()
                .OfType<AvalonDock.Layout.LayoutDocument>()
                .FirstOrDefault(d => ReferenceEquals(d.Content, pianoRollView));

        // ── The Sketch's availability (D425) ──────────────────────────────────────────
        // The Sketch tab stays disabled — grey, taking no click — until a composition that
        // holds sketch data is loaded or File ▸ New makes one. Judged when the loaded
        // composition changes and after every layout load, never while the Sketch is
        // being edited: emptying an open sketch does not shut its tab.

        /// <summary>The composition File ▸ New made in this run; its Sketch opens empty.</summary>
        private Composition? _compositionBegunHere;

        /// <summary>The Sketch document whose selection is watched; a layout load can
        /// replace it.</summary>
        private AvalonDock.Layout.LayoutDocument? _watchedSketchDocument;

        /// <summary>True when a composition holds sketch data: a section or a division on
        /// its form, or a channel defined in the sketch's channel drawer.</summary>
        internal static bool HasSketchData(Composition composition)
            => composition.SketchForm.Members.Count > 0
               || composition.ChannelResources.Resources.Count > 0;

        /// <summary>D425 first amendment (his report 2026-11-10: a composition with no
        /// channels defined yet, opened from its file, "the Sketch window tab is grayed out,
        /// so I can't add channels to it"): a composition with no surface channel — nothing
        /// but its Tempo Function and other deep or annotation channels — is still being
        /// begun, whichever run made it, so its Sketch opens as File ▸ New's does.</summary>
        internal static bool IsStillBeingBegun(Composition composition)
            => !composition.ChannelMetadata.Values.Any(c => c.IsSurface);

        /// <summary>The Sketch opens for a composition that holds sketch data or is still
        /// being begun (D425 and its first amendment).</summary>
        internal static bool SketchOpensFor(Composition composition)
            => HasSketchData(composition) || IsStillBeingBegun(composition);

        private bool IsSketchAvailable()
        {
            var composition = (pianoRollView?.DataContext as PianoRollViewModel)?.Composition;
            return composition != null
                   && (ReferenceEquals(composition, _compositionBegunHere) || SketchOpensFor(composition));
        }

        private void UpdateSketchAvailability()
        {
            bool available = IsSketchAvailable();
            if (sketchView != null) sketchView.IsEnabled = available;
            if (viewSketchMenuItem != null) viewSketchMenuItem.IsEnabled = available;

            var doc = FindSketchDocument();
            if (!ReferenceEquals(doc, _watchedSketchDocument))
            {
                if (_watchedSketchDocument != null)
                    _watchedSketchDocument.IsSelectedChanged -= SketchDocument_IsSelectedChanged;
                _watchedSketchDocument = doc;
                if (doc != null) doc.IsSelectedChanged += SketchDocument_IsSelectedChanged;
            }
            if (doc == null || doc.IsEnabled == available) return;

            bool wasSelected = doc.IsSelected;
            doc.IsEnabled = available;
            if (!available && wasSelected) SelectPianoRollTab();
        }

        /// <summary>A disabled Sketch selected by any way the tab itself does not guard —
        /// the docking manager's Ctrl+Tab list, a reveal from the Navigator — hands the
        /// tab row back to the Piano Roll.</summary>
        private void SketchDocument_IsSelectedChanged(object? sender, EventArgs e)
        {
            if (sender is AvalonDock.Layout.LayoutDocument { IsSelected: true, IsEnabled: false })
                Dispatcher.BeginInvoke(new Action(SelectPianoRollTab));
        }

        /// <summary>Brings the Piano Roll tab forward: at every launch (D425), and when the
        /// Sketch is disabled while it was showing.</summary>
        private void SelectPianoRollTab()
        {
            var piano = FindPianoRollDocument();
            if (piano == null) return;
            piano.IsSelected = true;
            piano.IsActive = true;
        }

        /// <summary>The three side panels: Assets, Inspector, Navigator. The Blackboard was the
        /// fourth until D482; it now opens in a window of its own.</summary>
        private bool IsSidePanel(AvalonDock.Layout.LayoutContent content)
            => content.Content is { } view
               && (ReferenceEquals(view, assetExplorerControl) || ReferenceEquals(view, inspectorControl)
                   || ReferenceEquals(view, deepStructureControl));

        /// <summary>
        /// What every standing content keeps whatever a saved layout says (D416). A layout
        /// written before D416 stores the old values and loading it restores them, so this
        /// runs after every load.
        /// <list type="bullet">
        /// <item>The Piano Roll has no X and cannot float: it stays in the main window. One
        /// a saved layout left floating is put back into the main window's tab row.</item>
        /// <item>The Sketch has an X; View ▸ Sketch opens it again.</item>
        /// <item>The three side panels' X works on their tab in the tab row too: that X
        /// closes rather than hides, so they carry CanClose, and
        /// <see cref="DockingManager_AnchorableClosing"/> turns the close into a hide.</item>
        /// </list>
        /// </summary>
        private void ApplyStandingContentRules()
        {
            var layout = _dockingManager?.Layout;
            if (layout == null) return;

            var piano = FindPianoRollDocument();
            if (piano != null)
            {
                piano.CanClose = false;
                piano.CanFloat = false;
                if (AvalonDock.Layout.Extensions.FindParent<AvalonDock.Layout.LayoutFloatingWindow>(piano) != null)
                    ReturnPianoRollToMainWindow(piano);
            }

            if (FindSketchDocument() is { } sketch) sketch.CanClose = true;

            foreach (var panel in layout.Descendents().OfType<AvalonDock.Layout.LayoutAnchorable>()
                         .Concat(layout.Hidden).Distinct().Where(IsSidePanel))
                panel.CanClose = true;

            EnforceDocumentTabOrder();

            // A saved layout stores no availability of its own worth keeping (D425).
            UpdateSketchAvailability();
        }

        /// <summary>
        /// Moves a Piano Roll that a saved layout left floating into the main window's tab
        /// row (D416: it is always present there), creating the row's pane if the main
        /// window has none.
        /// </summary>
        private void ReturnPianoRollToMainWindow(AvalonDock.Layout.LayoutDocument piano)
        {
            var layout = _dockingManager!.Layout;
            if (piano.Parent is AvalonDock.Layout.ILayoutContainer holder) holder.RemoveChild(piano);

            var pane = layout.Descendents().OfType<AvalonDock.Layout.LayoutDocumentPane>()
                .FirstOrDefault(p => AvalonDock.Layout.Extensions.FindParent<AvalonDock.Layout.LayoutFloatingWindow>(p) == null);
            if (pane == null)
            {
                pane = new AvalonDock.Layout.LayoutDocumentPane();
                layout.RootPanel.Children.Insert(0, pane);
            }
            pane.Children.Insert(0, piano);
            layout.CollectGarbage();
            StartupLogger.Log("ApplyStandingContentRules: Piano Roll moved from a floating window into the main window");
        }

        /// <summary>
        /// A side panel's X — on its pane title bar, its floating window, or its tab in the
        /// tab row — hides it rather than closing it, so the View menu shows it again where
        /// it stood (D416). Closing would take it out of the layout altogether.
        /// </summary>
        private void DockingManager_AnchorableClosing(object? sender, AvalonDock.AnchorableClosingEventArgs e)
        {
            if (!IsSidePanel(e.Anchorable)) return;
            e.Cancel = true;
            var panel = e.Anchorable;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!panel.IsHidden) panel.Hide();
            }));
        }

        /// <summary>
        /// A closed Sketch tab lets go of its view, so that the tab View ▸ Sketch builds can
        /// take it: a view held by the closed tab's presenter cannot be placed in another.
        /// </summary>
        private void DockingManager_DocumentClosed(object? sender, AvalonDock.DocumentClosedEventArgs e)
        {
            if (ReferenceEquals(e.Document.Content, sketchView)) e.Document.Content = null;
        }

        private AvalonDock.Layout.LayoutPanel? _watchedRootPanel;
        private AvalonDock.Layout.LayoutRoot? _watchedLayout;
        private bool _documentOrderQueued;

        /// <summary>
        /// Watches the main window's layout for any change below its root panel — a tab
        /// added, removed, dropped in or dragged along the row — and queues
        /// <see cref="EnforceDocumentTabOrder"/>. A loaded layout is a new layout root, and
        /// docking at the window's outer edge can replace the root panel; both re-attach.
        /// </summary>
        private void WatchMainDocumentOrder()
        {
            var layout = _dockingManager?.Layout;
            if (layout == null) return;
            if (!ReferenceEquals(layout, _watchedLayout))
            {
                if (_watchedLayout != null) _watchedLayout.PropertyChanged -= WatchedLayout_PropertyChanged;
                _watchedLayout = layout;
                layout.PropertyChanged += WatchedLayout_PropertyChanged;
            }
            WatchRootPanel(layout.RootPanel);
            QueueDocumentTabOrder();
        }

        private void WatchedLayout_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(AvalonDock.Layout.LayoutRoot.RootPanel)) return;
            WatchRootPanel(_watchedLayout?.RootPanel);
            QueueDocumentTabOrder();
        }

        private void WatchRootPanel(AvalonDock.Layout.LayoutPanel? panel)
        {
            if (ReferenceEquals(panel, _watchedRootPanel)) return;
            if (_watchedRootPanel != null) _watchedRootPanel.ChildrenTreeChanged -= WatchedRootPanel_ChildrenTreeChanged;
            _watchedRootPanel = panel;
            if (panel != null) panel.ChildrenTreeChanged += WatchedRootPanel_ChildrenTreeChanged;
        }

        private void WatchedRootPanel_ChildrenTreeChanged(object? sender, AvalonDock.Layout.ChildrenTreeChangedEventArgs e)
            => QueueDocumentTabOrder();

        private void QueueDocumentTabOrder()
        {
            if (_documentOrderQueued) return;
            _documentOrderQueued = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _documentOrderQueued = false;
                EnforceDocumentTabOrder();
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        /// <summary>
        /// The fixed order of the Piano Roll's tab row (D416, his order 2026-10-29): the
        /// Sketch first, at the far left; the Piano Roll next; the Notation immediately
        /// right of the Piano Roll, with nothing between them; every other tab after
        /// those, in the order it stands. A Sketch or Notation that is not in this row —
        /// floating, docked in a side pane, or in a second tab row beside this one — is left
        /// where it is. The selected tab stays selected.
        /// </summary>
        private void EnforceDocumentTabOrder()
        {
            if (FindPianoRollDocument()?.Parent is not AvalonDock.Layout.LayoutDocumentPane pane) return;

            var standing = pane.Children.ToList();
            var wanted = standing.OrderBy(RankInTabRow).ToList();   // OrderBy keeps ties in place
            if (standing.SequenceEqual(wanted)) return;

            var selected = pane.SelectedContent;
            for (int i = 0; i < wanted.Count; i++)
            {
                int at = pane.Children.IndexOf(wanted[i]);
                if (at != i) pane.MoveChild(at, i);
            }
            if (selected != null) pane.SelectedContentIndex = pane.Children.IndexOf(selected);
        }

        private int RankInTabRow(AvalonDock.Layout.LayoutContent content)
            => ReferenceEquals(content.Content, sketchView) ? 0
             : ReferenceEquals(content.Content, pianoRollView) ? 1
             : NotationIn(content) != null ? 2
             : 3;

        /// <summary>
        /// The ContentIds of every ON-DEMAND document tab — a tab that is not
        /// part of the standing layout and comes up only when its menu item is
        /// clicked (his ruling 2026-08-08, D116). A saved layout may name any
        /// of them, because the layout is written when the program closes and
        /// it records whatever was open; restoring one would put the tab back
        /// on the next launch, which is exactly what he ruled out. They are
        /// dropped after every deserialize instead.
        /// "toneRowAtonalityView" is the Motivic Row Studio tab's former
        /// ContentId, carried by layouts written between D113's first amendment
        /// and D114 on 2026-08-08. "notationView" is the Notation tab (View ▸
        /// Notation, his order 2026-10-08). "inspector" is the Blackboard's tab in the
        /// right-hand tabbed window, written into every layout saved before D482
        /// (2026-11-10): the Blackboard now opens from View ▸ Blackboard only, in a window
        /// of its own, and a restored tab would come back with nothing in it.
        /// "blackboardView" is the docking Blackboard that window turns into (D482 first
        /// amendment), wherever it was docked or floating at the last exit.
        /// </summary>
        private static readonly string[] OnDemandDocumentContentIds =
            { "motivicToneRowView", "toneRowAtonalityView", "notationView", "inspector", BlackboardDockingContentId };

        /// <summary>
        /// Removes every on-demand document a restored layout brought back, so
        /// the document pane holds only the standing tabs (Sketch, Piano Roll).
        /// Called after each deserialize; the serialization callback cannot do
        /// this itself, since it resolves content and does not remove nodes.
        /// </summary>
        private void DiscardRestoredOnDemandDocuments()
        {
            if (_dockingManager?.Layout == null) return;

            // LayoutContent, not LayoutDocument alone: the Notation made dockable from its
            // window is a docking tool window (D415 second amendment) and may be saved as one.
            // The docking Blackboard is not dropped here: a layout that keeps it (a named
            // layout, a composition's) keeps it on purpose, and every other reading has left it
            // out before the docking library saw it (ReadLayout).
            var stale = _dockingManager.Layout.Descendents()
                .OfType<AvalonDock.Layout.LayoutContent>()
                .Where(d => d.ContentId != null
                            && d.ContentId != BlackboardDockingContentId
                            && OnDemandDocumentContentIds.Contains(d.ContentId, StringComparer.Ordinal))
                .ToList();

            foreach (var doc in stale)
            {
                if (doc.Parent is AvalonDock.Layout.ILayoutContainer container)
                    container.RemoveChild(doc);
                StartupLogger.Log(
                    $"DiscardRestoredOnDemandDocuments: dropped restored '{doc.ContentId}' tab (opens from its menu only)");
            }

            motivicToneRowView = null;
            notationView = null;
        }

        /// <summary>
        /// Reads a saved layout with every on-demand document taken out BEFORE the docking
        /// manager sees it, and with any floating window that held nothing else taken out
        /// with it. An on-demand tab left floating at the last exit is written inside a
        /// floating window of its own, and the manager builds that window's control while it
        /// deserializes; removing the document afterwards (as
        /// <see cref="DiscardRestoredOnDemandDocuments"/> does for docked tabs) left the
        /// window standing, and once its model was removed too, dragging it threw inside the
        /// docking library and ended the program (2026-10-29: the floating Notation of the
        /// first D415 build, written into the layout at that run's exit).
        /// </summary>
        internal static TextReader ReadLayoutWithoutOnDemandDocuments(string layoutFile)
            => ReadLayout(System.Xml.Linq.XDocument.Load(layoutFile), keepDockingBlackboard: false, out _);

        /// <summary>
        /// <see cref="ReadLayoutWithoutOnDemandDocuments"/> for a layout already read, and the
        /// Blackboard's place it records (D482 fourth amendment), taken out of it: null when it
        /// records none. With <paramref name="keepDockingBlackboard"/> the docking Blackboard
        /// is kept where the layout docks it — a named layout and a layout saved with the
        /// composition put it back; the layout of the last session does not (D482 (c): nothing
        /// of the Blackboard opens by itself at a launch).
        /// </summary>
        internal static TextReader ReadLayout(System.Xml.Linq.XDocument xml, bool keepDockingBlackboard, out BlackboardPlace? blackboard)
        {
            blackboard = BlackboardLayoutRecord.Take(xml);

            // A docking tool window too (LayoutAnchorable): the Notation made dockable from its
            // window is one (D415 second amendment), wherever the user docked it.
            var onDemand = xml.Descendants()
                .Where(e => e.Name.LocalName is "LayoutDocument" or "LayoutAnchorable"
                            && (string?)e.Attribute("ContentId") is { } id
                            && OnDemandDocumentContentIds.Contains(id, StringComparer.Ordinal)
                            && !(keepDockingBlackboard && id == BlackboardDockingContentId))
                .ToList();
            foreach (var e in onDemand)
            {
                e.Remove();
                StartupLogger.Log(
                    $"ReadLayoutWithoutOnDemandDocuments: left out saved '{(string?)e.Attribute("ContentId")}' tab");
            }

            var emptyFloating = xml.Descendants()
                .Where(e => e.Name.LocalName.EndsWith("FloatingWindow", StringComparison.Ordinal)
                            && !e.Descendants().Any(d => d.Name.LocalName is "LayoutDocument" or "LayoutAnchorable"))
                .ToList();
            foreach (var e in emptyFloating)
            {
                e.Remove();
                StartupLogger.Log("ReadLayoutWithoutOnDemandDocuments: left out a floating window that held nothing else");
            }

            return new StringReader(xml.ToString());
        }

        /// <summary>
        /// The Motivic Row Studio tab's view while the tab stands open, null when
        /// it does not. A fresh view is built each time the tab is opened and
        /// the field is cleared when it is closed, so a closed tab leaves
        /// nothing subscribed to the tone row store. The 12 Tone Row Studio's
        /// Save reads this to refresh the Row list, and does nothing when the
        /// tab is not open — there is no list to refresh then.
        /// </summary>
        internal MotivicToneRowView? motivicToneRowView;

        /// <summary>
        /// Amanuenses &gt; 12-Tone Motivic Row Studio (D424, 2026-11-01; until then
        /// Asset Creation &gt; Atonalities &gt; Motivic Row Composition; his order
        /// 2026-08-08, D114, as Chromatic Atonality &gt; Motivic Tone Row; opened
        /// on demand by D116 the same day; both names changed by D261,
        /// 2026-08-28): opens the Motivic Row Studio tab in the document pane
        /// beside Sketch and Piano Roll, or brings it forward when it already
        /// stands there.
        ///
        /// The tab carries an X close button (CanClose true), unlike the two
        /// standing tabs, and closing it removes it until this menu item is
        /// clicked again. It is placed at the END of the pane, after whatever
        /// is already open, and it is NOT written into the standing layout —
        /// see <see cref="DiscardRestoredOnDemandDocuments"/>.
        /// </summary>
        private void OpenMotivicToneRow_Click(object sender, RoutedEventArgs e)
        {
            if (_dockingManager?.Layout == null) return;

            var docs = _dockingManager.Layout.Descendents()
                .OfType<AvalonDock.Layout.LayoutDocument>().ToList();

            var open = docs.FirstOrDefault(
                d => motivicToneRowView != null && ReferenceEquals(d.Content, motivicToneRowView));
            if (open != null)
            {
                open.IsSelected = true;
                open.IsActive = true;
                return;
            }

            var pane = docs.FirstOrDefault(d => ReferenceEquals(d.Content, pianoRollView))?.Parent
                           as AvalonDock.Layout.LayoutDocumentPane
                       ?? _dockingManager.Layout.Descendents()
                              .OfType<AvalonDock.Layout.LayoutDocumentPane>().FirstOrDefault();
            if (pane == null)
            {
                Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "TwelveToneRow", "Motivic Row Studio: no document pane to open the tab in.");
                return;
            }

            motivicToneRowView = new MotivicToneRowView();
            var doc = new AvalonDock.Layout.LayoutDocument
            {
                Title = "Motivic Row Studio",
                ContentId = "motivicToneRowView",
                CanClose = true,
                Content = motivicToneRowView
            };
            doc.Closed += (_, __) => motivicToneRowView = null;

            pane.Children.Add(doc);
            doc.IsSelected = true;
            doc.IsActive = true;

            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "TwelveToneRow", "Motivic Row Studio tab opened.");
        }

        private void LoadDefaultLayout()
        {
            if (_dockingManager == null) return;

            try
            {
                var layoutsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Layouts");
                var lastSessionFile = Path.Combine(layoutsDir, "_last_session.xml");
                var defaultLayoutFile = Path.Combine(layoutsDir, "default.xml");

                // Prefer the last-session layout; fall back to default
                var layoutFile = File.Exists(lastSessionFile) ? lastSessionFile : defaultLayoutFile;

                if (File.Exists(layoutFile))
                {
                    using (var reader = ReadLayoutWithoutOnDemandDocuments(layoutFile))
                    {
                        var serializer = CreateLayoutSerializer();
                        serializer.Deserialize(reader);
                    }
                    var which = layoutFile == lastSessionFile ? "_last_session.xml" : "default.xml";
                    System.Diagnostics.Debug.WriteLine($"Layout loaded: {which}");
                    StartupLogger.Log($"LoadDefaultLayout: {which} deserialized");
                }
                else
                {
                    StartupLogger.Log("LoadDefaultLayout: No layout file found, using initial layout");
                }

                EnsureSketchDocument();
                DiscardRestoredOnDemandDocuments();
                ApplyStandingContentRules();

                // Every launch opens on the Piano Roll, whatever tab the saved layout had
                // forward (D425).
                SelectPianoRollTab();

                // Always ensure window is visible on a valid monitor after layout load
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    try
                    {
                        EnsureWindowVisible();
                    }
                    catch (Exception ex)
                    {
                        StartupLogger.Log("EnsureWindowVisible failed: " + ex);
                    }
                }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to load default layout: {ex.Message}");
                StartupLogger.Log("LoadDefaultLayout failed: " + ex);
                // Silently fail - don't show error on startup
            }
        }

        private void EnsureWindowVisible()
        {
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }

            if (double.IsNaN(Width) || double.IsInfinity(Width) || Width <= 0) Width = 1200;
            if (double.IsNaN(Height) || double.IsInfinity(Height) || Height <= 0) Height = 800;

            var area = SystemParameters.WorkArea;

            if (double.IsNaN(Left) || double.IsInfinity(Left)) Left = area.Left + 50;
            if (double.IsNaN(Top) || double.IsInfinity(Top)) Top = area.Top + 50;

            var right = Left + Math.Max(1, ActualWidth > 0 ? ActualWidth : Width);
            var bottom = Top + Math.Max(1, ActualHeight > 0 ? ActualHeight : Height);

            var offHoriz = right < area.Left + 20 || Left > area.Right - 20;
            var offVert = bottom < area.Top + 20 || Top > area.Bottom - 20;

            if (offHoriz || offVert)
            {
                Left = area.Left + 50;
                Top = area.Top + 50;
            }

            if (!IsVisible)
            {
                Show();
            }

            // A test copy never takes the keyboard nor brings itself to the front (D417).
            if (!App.IsTestCopy)
            {
                Activate();
                Topmost = true;
                Topmost = false;
            }

            StartupLogger.Log($"EnsureWindowVisible applied: WindowState={WindowState}, Left={Left}, Top={Top}, Width={Width}, Height={Height}, IsVisible={IsVisible}");
        }

        private void MainWindow_Closed(object? sender, EventArgs e)
        {
            _cts.Cancel();
        }

        private void SaveWindowConfiguration()
        {
            try
            {
                // Capture Normal-state bounds even when maximized. RestoreBounds is
                // Rect.Empty (±Infinity) when the window has been maximized for its whole
                // lifetime and never held a normal position. JsonSerializer rejects
                // Infinity/NaN, so an unsanitized write threw every close — which is why
                // window.json was never persisted. Coerce every field to a finite value:
                // a sane default size, and a position centered in the work area so a later
                // un-maximize lands the window on-screen.
                var bounds = RestoreBounds;
                var area = SystemParameters.WorkArea;
                double width = FiniteOr(bounds.Width, ActualWidth > 0 ? ActualWidth : 1200);
                double height = FiniteOr(bounds.Height, ActualHeight > 0 ? ActualHeight : 700);
                double left = FiniteOr(bounds.Left, area.Left + Math.Max(0, (area.Width - width) / 2));
                double top = FiniteOr(bounds.Top, area.Top + Math.Max(0, (area.Height - height) / 2));
                var settings = new WindowSettings
                {
                    Left = left,
                    Top = top,
                    Width = width,
                    Height = height,
                    WindowState = (int)(WindowState == WindowState.Minimized ? WindowState.Normal : WindowState)
                };

                // Save AvalonDock layout
                if (_dockingManager != null)
                {
                    var layoutsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Layouts");
                    Directory.CreateDirectory(layoutsDir);
                    var layoutFile = Path.Combine(layoutsDir, "_last_session.xml");
                    using var writer = new StreamWriter(layoutFile);
                    var serializer = new XmlLayoutSerializer(_dockingManager);
                    // D474: the collapse is not kept between runs; the layout records the
                    // right-hand tabbed window open.
                    SaveWithRightHandWindowOpen(() => serializer.Serialize(writer));
                    settings.HasSavedLayout = true;
                }

                _windowSettingsStore.Save(settings);
                StartupLogger.Log($"SaveWindowConfiguration: Left={settings.Left}, Top={settings.Top}, Width={settings.Width}, Height={settings.Height}, State={settings.WindowState}");
            }
            catch (Exception ex)
            {
                StartupLogger.Log("SaveWindowConfiguration failed: " + ex.Message);
            }
        }

        /// <summary>Returns <paramref name="value"/> if it is a finite number,
        /// otherwise <paramref name="fallback"/>. Guards window-geometry fields
        /// against the NaN/Infinity that <see cref="Window.RestoreBounds"/> yields
        /// for an always-maximized window (JsonSerializer rejects those).</summary>
        private static double FiniteOr(double value, double fallback)
            => double.IsNaN(value) || double.IsInfinity(value) ? fallback : value;

        private void RestoreWindowConfiguration()
        {
            try
            {
                var settings = _windowSettingsStore.Load();

                if (!double.IsNaN(settings.Left)) Left = settings.Left;
                if (!double.IsNaN(settings.Top)) Top = settings.Top;
                if (settings.Width > 0) Width = settings.Width;
                if (settings.Height > 0) Height = settings.Height;

                var state = (WindowState)settings.WindowState;
                if (App.IsTestCopy && state == WindowState.Maximized)
                {
                    // Maximizing would activate the window and take the keyboard; a test copy
                    // fills the work area unmaximized instead (D417).
                    var area = SystemParameters.WorkArea;
                    Left = area.Left;
                    Top = area.Top;
                    Width = area.Width;
                    Height = area.Height;
                    state = WindowState.Normal;
                }
                WindowState = state;

                StartupLogger.Log($"RestoreWindowConfiguration: Left={Left}, Top={Top}, Width={Width}, Height={Height}, State={WindowState}");
            }
            catch (Exception ex)
            {
                StartupLogger.Log("RestoreWindowConfiguration failed: " + ex.Message);
            }
        }

        // The Inspector's "build first composition" button (button 3) produces a
        // finished two-voice Composition; load it into the piano roll so it reads as a
        // score, exactly like a newly-created composition (same load path).
        private void WireInspectorFirstCompositionToPianoRoll()
        {
            if (inspectorControl == null || pianoRollView == null) return;

            inspectorControl.FirstCompositionBuilt += (s, result) => LoadComposedPiece(result);
            inspectorControl.ShowVoiceStaffRequested += (s, e) => ShowVoiceStaffWindow();
            inspectorControl.ShowEngravedStaffTrialRequested += (s, e) => ShowEngravedStaffTrialWindow();
        }

        /// <summary>
        /// The Notation tab's view while the tab stands open, null when it does not.
        /// His order 2026-10-08: the alphaTab notation, a separate DialogLite window
        /// opened from Inspector Test Routines button 5 since its first build, becomes
        /// a VIEW — listed in the View menu and opened as a tab of the document pane
        /// beside Sketch and Piano Roll — and leaves the Inspector's button row. A
        /// fresh view is built each time the tab is opened and the field is cleared
        /// when it is closed, so a closed tab leaves nothing subscribed to the
        /// playback position feed or the content-change relay.
        /// </summary>
        private NotationView? notationView;

        /// <summary>View ▸ Notation.</summary>
        // D415 sixth amendment (2026-11-08, his order "By default, the Notation window opens as
        // a dialog, not a docked Avalon window"): View ▸ Notation opens the Notation window;
        // its dock button still makes it a docking window, and a Notation standing docked is
        // brought forward where it stands.
        private void ViewNotation_Click(object sender, RoutedEventArgs e) => ShowNotationWhereItStands();

        /// <summary>
        /// D419 second amendment (2026-11-08): a note clicked in the Notation moves the piano
        /// roll's cursor to its start, exactly as a click on the note in the roll does (a
        /// manual move; a running playback goes on from there).
        /// </summary>
        internal void SeekRollCursorTo(ulong chronon)
            => pianoRollView?.SeekToTicks(chronon);

        /// <summary>
        /// D419 third amendment (2026-11-25): the Notation's cursor grab runs the piano roll's
        /// own cursor drag — press, moves (the notes crossed sounding) and release — so the
        /// cursor behaves alike in both windows.
        /// </summary>
        internal void BeginRollCursorDrag() => pianoRollView?.BeginCursorDrag();
        internal void DragRollCursorTo(double chronon) => pianoRollView?.DragCursorTo(chronon);
        internal void EndRollCursorDrag() => pianoRollView?.EndCursorDrag();
        /// <summary>
        /// D539 second amendment (his report 2026-11-28: "Nor does a selected note in the
        /// notation window respond to the arrow keys in the same manner as the piano roll"):
        /// an arrow key pressed in the Notation acts on the roll's selection as the same key
        /// in the roll does. True when the roll took it.
        /// </summary>
        internal bool RollArrowKey(System.Windows.Input.Key key, bool shift)
            => pianoRollView?.ArrowKeyFromAnotherSurface(key, shift) == true;
        /// <summary>D419 third amendment item 7: the keypad the Notation answers K for.</summary>
        internal Controls.IKeypadHost? RollKeypadHost => pianoRollView;
        /// <summary>D562: the piano roll whose operations the Notation offers (PianoRollView.FromAnotherSurface).</summary>
        internal PianoRollView? PianoRollForNotation => pianoRollView;

        /// <summary>
        /// C124 third amendment (2026-11-08): the counterpoint stop (a hot spot, or a
        /// stretch awaiting approval) not yet answered — kept here so that closing the
        /// Notation does not end it; every Notation opened on the same piece shows it
        /// again. Null when none stands.
        /// </summary>
        private Controls.HotSpotStop? _standingStop;

        /// <summary>C124 third amendment: shows the standing stop in a Notation just
        /// opened or brought forward, when it belongs to the piece the roll shows.</summary>
        private void ReattachStandingStop(NotationView? view)
        {
            if (view == null || _standingStop is not { IsDecided: false } stop) return;
            var vm = pianoRollView?.DataContext as PianoRollViewModel;
            if (!ReferenceEquals(vm?.Composition, stop.Composition)) return;
            view.ShowHotSpot(stop);
        }

        /// <summary>
        /// D415 sixth amendment: the Notation brought up for the user — the one standing open,
        /// wherever it stands (the window, or the docking Notation the user made of it), else
        /// the Notation WINDOW (never the tab by default). Returns its view, or null.
        /// </summary>
        private NotationView? ShowNotationWhereItStands()
        {
            var vm = pianoRollView?.DataContext as PianoRollViewModel;
            if (_notationWindow != null)
            {
                OpenNotationWindow();
                return _notationWindow?.View;
            }
            if (FindNotationDocument() is { } docked && notationView != null)
            {
                docked.IsSelected = true;
                docked.IsActive = true;
                notationView.LoadFromPianoRoll(vm);
                ReattachStandingStop(notationView);
                return notationView;
            }
            OpenNotationWindow();
            return _notationWindow?.View;
        }

        /// <summary>
        /// Opens the Notation tab in the document pane beside Sketch and Piano Roll, or
        /// brings it forward when it already stands there, and binds it to whatever the
        /// piano roll currently shows — a composed piece (via <c>Composition</c>) or an
        /// asset expressed as MIDI (via the asset <c>InputWorkspace</c>). Once bound the
        /// tab keeps itself current: edits re-render it, and a switch of the roll's
        /// content re-binds it. Like the Motivic Row Studio tab it carries an X close
        /// button and is NOT written into the standing layout — see
        /// <see cref="DiscardRestoredOnDemandDocuments"/>; unlike it, it is placed
        /// immediately right of the Piano Roll, and kept there (D416).
        /// One Notation view at a time (D415 first amendment): the floating Notation
        /// window, if it stands open, is closed and the tab takes its place.
        /// </summary>
        private void OpenNotationDocument()
        {
            try
            {
                if (_dockingManager?.Layout == null) return;

                CloseNotationWindow();

                var vm = pianoRollView?.DataContext as PianoRollViewModel;
                var docs = _dockingManager.Layout.Descendents()
                    .OfType<AvalonDock.Layout.LayoutDocument>().ToList();

                var open = FindNotationDocument();
                if (open != null)
                {
                    open.IsSelected = true;
                    open.IsActive = true;
                    notationView!.LoadFromPianoRoll(vm);
                    ReattachStandingStop(notationView);
                    return;
                }

                var pianoDoc = docs.FirstOrDefault(d => ReferenceEquals(d.Content, pianoRollView));
                var pane = pianoDoc?.Parent as AvalonDock.Layout.LayoutDocumentPane
                           ?? _dockingManager.Layout.Descendents()
                                  .OfType<AvalonDock.Layout.LayoutDocumentPane>().FirstOrDefault();
                if (pane == null)
                {
                    TraceLogger.LogInspectorEvent("Notation", "Notation: no document pane to open the tab in.");
                    return;
                }

                var view = new NotationView();
                notationView = view;
                var doc = new AvalonDock.Layout.LayoutDocument
                {
                    Title = "Notation",
                    ContentId = "notationView",
                    CanClose = true,
                    Content = NotationDockingFrame(view)
                };
                doc.Closed += (_, __) =>
                {
                    if (ReferenceEquals(notationView, view)) notationView = null;
                    // Ctrl+drag of this tab moves the view into a house window (D415 fourth
                    // amendment); it keeps running there.
                    if (ReferenceEquals(_notationViewInMotion, view)) return;
                    view.Shutdown();
                };

                // Immediately right of the Piano Roll (D416).
                int pianoAt = pianoDoc != null ? pane.Children.IndexOf(pianoDoc) : -1;
                if (pianoAt >= 0) pane.Children.Insert(pianoAt + 1, doc);
                else pane.Children.Add(doc);
                doc.IsSelected = true;
                doc.IsActive = true;

                view.LoadFromPianoRoll(vm);
                ReattachStandingStop(view);
                TraceLogger.LogInspectorEvent("Notation", "Notation tab opened.");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Failed to open the Notation tab: " + ex);
            }
        }

        /// <summary>
        /// The docking system's Notation while it stands open, else null: the Notation tab
        /// (a document), or the Notation made dockable from its window (a tool window, D415
        /// second amendment), wherever it is docked or floating.
        /// </summary>
        private AvalonDock.Layout.LayoutContent? FindNotationDocument()
            => notationView == null
                ? null
                : _dockingManager?.Layout?.Descendents()
                    .OfType<AvalonDock.Layout.LayoutContent>()
                    .FirstOrDefault(d => ReferenceEquals(NotationIn(d), notationView));

        /// <summary>
        /// The frame the Notation view is handed to the docking system in (D415 fourth
        /// amendment): a plain border holding it. The docking manager makes whatever it is
        /// given its own logical child and never lets go, so a view given directly could not be
        /// put into a window again; given in a frame, the view is lifted out of the frame and is
        /// free at once, and the empty frame is left to the docking system.
        /// </summary>
        private static System.Windows.Controls.Border NotationDockingFrame(NotationView view)
            => new() { Child = view };

        /// <summary>The Notation view a docking content holds, framed or not; else null.</summary>
        private static NotationView? NotationIn(LayoutContent content)
            => content.Content as NotationView
               ?? (content.Content as System.Windows.Controls.Border)?.Child as NotationView;

        /// <summary>
        /// The Notation view's floating window while it stands open, null when it does not
        /// (D415 first amendment). A window of our own rather than a docking float: a
        /// floating docking document is a small tab pane and always carries its tab.
        /// </summary>
        private NotationFloatingWindow? _notationWindow;

        /// <summary>
        /// The piano roll's treble-clef button turned on (D415 and its first amendment):
        /// opens the Notation view in a floating house window, no tab, centred over this
        /// window at seventy percent of its width and height and bound to whatever the
        /// piano roll shows, exactly as the tab is. One Notation view at a time: a Notation
        /// tab standing open is closed and the window takes its place. An open window is
        /// brought forward. The button is lit exactly while the window stands open.
        /// </summary>
        private void OpenNotationWindow()
        {
            try
            {
                var vm = pianoRollView?.DataContext as PianoRollViewModel;
                if (_notationWindow != null)
                {
                    _notationWindow.Activate();
                    _notationWindow.View.LoadFromPianoRoll(vm);
                    ReattachStandingStop(_notationWindow.View);
                    return;
                }

                FindNotationDocument()?.Close();

                var window = new NotationFloatingWindow { Owner = this };
                PlaceNotationWindow(window);
                ShowNotationWindow(window);
                window.View.LoadFromPianoRoll(vm);
                ReattachStandingStop(window.View);
                TraceLogger.LogInspectorEvent("Notation", "Notation window opened.");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Failed to open the Notation window: " + ex);
            }
            finally
            {
                pianoRollView?.SetNotationWindowToggle(_notationWindow != null);
            }
        }

        /// <summary>
        /// Shows a Notation house window, already placed, as THE Notation window: its close
        /// darkens the treble-clef button, its dock button hands it to the docking system.
        /// </summary>
        private void ShowNotationWindow(NotationFloatingWindow window)
        {
            DockingActionTrace.Watch(window);
            DockingActionTrace.Log("Notation window shown");
            // From the moment it starts to close: the window fades out for half a second, and the
            // treble-clef button is dark, and opens a new one, while it does (2026-12-13).
            window.Closing += (_, __) =>
            {
                if (!ReferenceEquals(_notationWindow, window)) return;
                _notationWindow = null;
                pianoRollView?.SetNotationWindowToggle(false);
            };
            window.MakeDockableRequested += (_, __) => MakeNotationWindowDockable(window);
            _notationWindow = window;
            window.Show();
        }

        /// <summary>
        /// The Notation view while it is being moved out of the docking system into a house
        /// window (D415 fourth amendment): the docking content's Closed handler leaves this
        /// view running instead of shutting it down. Null at every other time.
        /// </summary>
        private NotationView? _notationViewInMotion;

        /// <summary>
        /// Closes the floating Notation window if it stands open: the treble-clef button
        /// turned off, or the Notation tab opened in its place. Its Closing handler darkens
        /// the button.
        /// </summary>
        private void CloseNotationWindow()
        {
            try { _notationWindow?.Close(); }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Failed to close the Notation window: " + ex);
            }
        }

        /// <summary>
        /// The Notation window's dock button (D415 second amendment): the window's Notation
        /// view, still bound and drawn, is moved into a floating docking window standing where
        /// the house window stood, at its size, and the house window closes (its Closing handler
        /// darkens the treble-clef button). The user may dock it anywhere or leave it floating.
        ///
        /// A docking TOOL window (LayoutAnchorable), not a document: only a tool window can be
        /// docked at the main window's edges and among the side panels as well as in the tab
        /// row; a document docks in the tab row only. It is put into the side-panel pane first
        /// and floated from there, so the docking menu's Dock returns it to that pane.
        ///
        /// Its X closes it: hiding is turned into closing, since a hidden tool window would
        /// keep its view alive with no way back to it. Closing shuts the view down.
        /// </summary>
        private void MakeNotationWindowDockable(NotationFloatingWindow window)
        {
            DockingActionTrace.Log($"dock button pressed{(_notationSwapping ? " (ignored: a change is under way)" : "")}");
            if (_notationSwapping || _dockingManager?.Layout == null || !ReferenceEquals(_notationWindow, window)) return;

            // Where the house window and its view stand now, in WPF units on the screen. The
            // docking window is placed so the view lands on the same spot at the same width
            // (D415 fifth amendment), from the docking window's border and title bar as last
            // measured; failing that, where the house window stands.
            var houseRect = WindowScreenRect(window)
                            ?? new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight);
            Rect? viewRect = ScreenRectOf(window.View);
            if (viewRect is Rect seen && window.WindowState == WindowState.Normal)
                _houseNotationChrome = ChromeAround(houseRect, seen);
            Rect target = KeepTitleBarOnScreen(
                viewRect is Rect want && _dockingNotationChrome is Thickness chrome
                    ? AroundView(want, chrome)
                    : houseRect,
                MonitorWorkArea.For(window), window.MinHeight);

            // The still picture over both places while the windows change; the change itself
            // waits until Windows shows the picture.
            _notationSwapping = true;
            var cover = WindowSwapCover.Show(ToScreenPixels(Rect.Union(houseRect, target), SwapCoverMargin));
            if (cover != null)
                cover.WhenShown(() => DockNotationWindow(window, cover, viewRect, target));
            else
                DockNotationWindow(window, null, viewRect, target);
        }

        /// <summary>
        /// The dock button's change itself (<see cref="MakeNotationWindowDockable"/>), run once
        /// the still picture is on the screen: the view moves into a floating docking window
        /// at <paramref name="target"/>, the house window closes, and the picture goes once
        /// the docking window has drawn the score.
        /// </summary>
        private void DockNotationWindow(NotationFloatingWindow window, WindowSwapCover? cover, Rect? viewRect, Rect target)
        {
            try
            {
                if (_dockingManager?.Layout == null || !ReferenceEquals(_notationWindow, window) || !window.IsVisible)
                {
                    _notationSwapping = false;
                    cover?.Remove();
                    return;
                }

                double left = target.Left, top = target.Top;
                double width = target.Width, height = target.Height;

                // No tooltip of the view may stay open across the move (ToolTipDismissal; the
                // crash met moving the Blackboard the same way, D482 first amendment).
                ToolTipDismissal.DismissAll();
                var view = window.ReleaseView();
                WindowSwapCover.DisableTransitions(window);
                window.Close();

                var tool = new AvalonDock.Layout.LayoutAnchorable
                {
                    Title = "Notation",
                    ContentId = "notationView",
                    CanClose = true,
                    CanHide = true,
                    CanFloat = true,
                    Content = NotationDockingFrame(view),
                    FloatingLeft = left,
                    FloatingTop = top,
                    FloatingWidth = width,
                    FloatingHeight = height
                };
                tool.Hiding += (_, e) =>
                {
                    e.Cancel = true;
                    Dispatcher.BeginInvoke(new Action(() => tool.Close()));
                };
                tool.Closed += (_, __) =>
                {
                    if (ReferenceEquals(notationView, view)) notationView = null;
                    if (ReferenceEquals(_notationViewInMotion, view)) return;
                    view.Shutdown();
                    TraceLogger.LogInspectorEvent("Notation", "Docking Notation closed.");
                };
                notationView = view;

                // The docking Notation enters the layout inside a floating-window record of its
                // own, never in a pane of the main window. AvalonDock reports an addition to any
                // pane as a change to every panel above it, and the main window's grid then takes
                // every pane off the screen and puts it back: the piano roll laid out and drawn
                // again in full, 0.6 to 0.8 s with a piece loaded, all of it spent while the still
                // picture waits (his 2026-10-30 report of a long wait and a blink, with a
                // composition loaded only). Float() moves the content from this record into the
                // docking window it creates, and AvalonDock's clean-up in the same call removes
                // the emptied record; no window is ever made for the record itself. The record
                // leaves the docking Notation with no pane to return to, so its Dock command
                // takes AvalonDock's own choice: the side panels' pane on the right, where the
                // former route through that pane returned it.
                var holding = new AvalonDock.Layout.LayoutAnchorableFloatingWindow
                {
                    RootPanel = new AvalonDock.Layout.LayoutAnchorablePaneGroup(
                        new AvalonDock.Layout.LayoutAnchorablePane(tool))
                };
                _dockingManager.Layout.FloatingWindows.Add(holding);
                tool.Float();

                // Once the docking window has drawn: measure where the view actually landed,
                // move the window by the difference, keep the measured border for next time,
                // and take the picture away.
                var floatWindow = FloatingWindowHolding(tool);
                var swapCover = cover;
                cover = null;
                if (swapCover != null)
                    swapCover.RemoveWhenDrawn(() =>
                    {
                        _notationSwapping = false;
                        if (floatWindow != null && viewRect is Rect wanted)
                            _dockingNotationChrome = AlignViewTo(floatWindow, view, wanted) ?? _dockingNotationChrome;
                    }, () => view.IsDrawn);
                else
                    _notationSwapping = false;

                TraceLogger.LogInspectorEvent("Notation", "Notation window made a docking window.");
            }
            catch (Exception ex)
            {
                _notationSwapping = false;
                cover?.Remove();
                TraceLogger.LogInspectorEvent("Notation", "Failed to make the Notation window dockable: " + ex);
            }
        }

        /// <summary>
        /// True while the Notation is being moved between its window and the docking system
        /// (D415 fifth amendment): a floating docking window created in that time gets no
        /// Windows opening animation (<see cref="DockingManager_FloatingWindowCreated"/>).
        /// </summary>
        private bool _notationSwapping;

        /// <summary>
        /// The space the docking Notation's window and the Notation window put around the
        /// view — left, top, right, bottom, in WPF units — measured on the last change between
        /// them in this run, so the next change can place the new window with the view on the
        /// same spot at once (D415 fifth amendment). Null until measured; the first change of a
        /// run corrects the place under the still picture instead.
        /// </summary>
        private static Thickness? _dockingNotationChrome, _houseNotationChrome;

        /// <summary>How far the still picture reaches past the two windows' places, in WPF
        /// units, so that a first change, placed before its border was measured, stays under
        /// it.</summary>
        private const double SwapCoverMargin = 40;

        /// <summary>A floating docking window just created: during a Notation change, no
        /// Windows opening animation (D415 fifth amendment); nor during a Blackboard change
        /// (D482 first amendment).</summary>
        private void DockingManager_FloatingWindowCreated(object? sender, AvalonDock.LayoutFloatingWindowControlCreatedEventArgs e)
        {
            if (_notationSwapping || _blackboardSwapping) WindowSwapCover.DisableTransitions(e.LayoutFloatingWindowControl);
        }

        /// <summary>The floating docking window holding <paramref name="content"/>, else null.</summary>
        private AvalonDock.Controls.LayoutFloatingWindowControl? FloatingWindowHolding(LayoutContent content)
            => _dockingManager?.FloatingWindows
                .FirstOrDefault(fw => fw.Model is ILayoutContainer c && c.Descendents().Contains(content));

        /// <summary>Where <paramref name="element"/> stands on the screen, in WPF units; null
        /// when it is not shown.</summary>
        private static Rect? ScreenRectOf(FrameworkElement element)
        {
            var source = PresentationSource.FromVisual(element);
            if (source?.CompositionTarget == null || !element.IsVisible) return null;
            var topLeft = source.CompositionTarget.TransformFromDevice.Transform(element.PointToScreen(new Point(0, 0)));
            return new Rect(topLeft, new Size(element.ActualWidth, element.ActualHeight));
        }

        /// <summary>The space a window puts around a view inside it.</summary>
        private static Thickness ChromeAround(Rect window, Rect view)
            => new(view.Left - window.Left, view.Top - window.Top, window.Right - view.Right, window.Bottom - view.Bottom);

        /// <summary>The window place that puts a view with <paramref name="chrome"/> around it
        /// on <paramref name="view"/>.</summary>
        private static Rect AroundView(Rect view, Thickness chrome)
            => new(view.Left - chrome.Left, view.Top - chrome.Top,
                   view.Width + chrome.Left + chrome.Right, view.Height + chrome.Top + chrome.Bottom);

        /// <summary>
        /// Moves and resizes <paramref name="window"/> so that <paramref name="view"/>, inside
        /// it, stands on <paramref name="wanted"/>, and returns the space the window puts around
        /// the view, as measured; null when the view is not shown.
        /// </summary>
        private static Thickness? AlignViewTo(Window window, FrameworkElement view, Rect wanted)
        {
            if (ScreenRectOf(view) is not Rect got) return null;
            var chrome = ChromeAround(
                WindowScreenRect(window) ?? new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight), got);
            double dx = wanted.Left - got.Left, dy = wanted.Top - got.Top;
            double dw = wanted.Width - got.Width, dh = wanted.Height - got.Height;
            if (Math.Abs(dx) >= 0.5 || Math.Abs(dy) >= 0.5 || Math.Abs(dw) >= 0.5 || Math.Abs(dh) >= 0.5)
            {
                var place = KeepTitleBarOnScreen(
                    new Rect(window.Left + dx, window.Top + dy, window.ActualWidth + dw, window.ActualHeight + dh),
                    MonitorWorkArea.For(window), window.MinHeight);
                window.Left = place.Left;
                window.Top = place.Top;
                window.Width = place.Width;
                window.Height = place.Height;
            }
            return window.WindowState == WindowState.Normal ? chrome : null;
        }

        /// <summary>
        /// <paramref name="place"/> (WPF units on the screen) with its top edge kept inside
        /// <paramref name="workArea"/>, so the window's title bar and its buttons stay on the
        /// screen: a window that would stand higher is moved down to the area's top and made
        /// shorter by as much, its bottom edge kept (but never below the area's bottom, and
        /// never shorter than <paramref name="minHeight"/>). His 2026-10-30 report: with the
        /// Notation window at the top of a screen, the dock button opened the docking window
        /// with its title bar above the screen — the view placed on the same spot, under a
        /// taller title bar and tab row — "locked in place", no X to reach.
        /// </summary>
        internal static Rect KeepTitleBarOnScreen(Rect place, Rect workArea, double minHeight)
        {
            if (place.IsEmpty || workArea.IsEmpty || place.Top >= workArea.Top) return place;
            double bottom = Math.Min(place.Bottom, workArea.Bottom);
            double height = Math.Max(minHeight, bottom - workArea.Top);
            return new Rect(place.Left, workArea.Top, place.Width, height);
        }

        /// <summary>
        /// Where a window stands on the screen, in WPF units, read from its outermost element:
        /// a maximized window's Left and Top keep its restored place, not where it stands.
        /// Null before it is shown.
        /// </summary>
        private static Rect? WindowScreenRect(Window window)
            => VisualTreeHelper.GetChildrenCount(window) > 0 && VisualTreeHelper.GetChild(window, 0) is FrameworkElement root
                ? ScreenRectOf(root)
                : null;

        /// <summary><paramref name="area"/> (WPF units on the screen) widened by
        /// <paramref name="margin"/> on every side, in screen pixels.</summary>
        private Int32Rect ToScreenPixels(Rect area, double margin)
        {
            area.Inflate(margin, margin);
            var source = PresentationSource.FromVisual(this);
            if (source?.CompositionTarget == null) return Int32Rect.Empty;
            var toDevice = source.CompositionTarget.TransformToDevice;
            var a = toDevice.Transform(area.TopLeft);
            var b = toDevice.Transform(area.BottomRight);
            int x = (int)Math.Floor(a.X), y = (int)Math.Floor(a.Y);
            return new Int32Rect(x, y, (int)Math.Ceiling(b.X) - x, (int)Math.Ceiling(b.Y) - y);
        }

        /// <summary>
        /// The docking Notation turned back into the house window (D415 fourth amendment) —
        /// by the button its title bar carries (<see cref="NotationReturnButton_Click"/>), or
        /// by a Ctrl+press on its title bar or tab (<see cref="OnDockingPreviewMouseLeftButtonDown"/>,
        /// <see cref="NotationFloatCaptionHook"/>). The view is MOVED, not rebuilt, so the score
        /// keeps its scroll place and is not drawn again; the docking content closes and the
        /// house window takes it, lighting the treble-clef button.
        ///
        /// Placement: floating, it opens where the docking window stood, at its size; docked,
        /// centred over this window as the clef button opens it. With
        /// <paramref name="pointerOnScreen"/> (screen pixels; the Ctrl+drag) it opens under the
        /// pointer instead, the pointer on its title bar, and is dragged on from there.
        /// </summary>
        private void ReturnNotationToHouseWindow(LayoutContent content, Point? pointerOnScreen)
        {
            DockingActionTrace.Log($"return to the Notation window {(pointerOnScreen == null ? "by the return button" : "by Ctrl+press")}, "
                + $"from {(FloatingWindowHolding(content) != null ? "a floating docking window" : "a docked place")}{(_notationSwapping ? " (ignored: a change is under way)" : "")}");
            if (_notationSwapping || _dockingManager == null || NotationIn(content) is not NotationView view) return;

            // Where the docking Notation floats and where its view stands, in WPF units on the
            // screen, read before it closes.
            var floatWindow = FloatingWindowHolding(content);
            Rect? floatPlace = floatWindow == null
                ? null
                : WindowScreenRect(floatWindow)
                  ?? new Rect(floatWindow.Left, floatWindow.Top, floatWindow.ActualWidth, floatWindow.ActualHeight);
            Rect? viewRect = ScreenRectOf(view);
            if (floatPlace is Rect fp && viewRect is Rect seen && floatWindow!.WindowState == WindowState.Normal)
                _dockingNotationChrome = ChromeAround(fp, seen);

            // The still picture over the change (D415 fifth amendment): over the floating
            // window, or over the main window when the Notation is docked in it; the change
            // itself waits until Windows shows the picture. Not for the Ctrl+drag, whose new
            // window must follow the pointer at once.
            WindowSwapCover? cover = null;
            if (pointerOnScreen == null)
            {
                Rect? area = floatPlace is Rect over
                    ? over
                    : (Content as FrameworkElement) is { } client ? ScreenRectOf(client) : null;
                if (area is Rect a)
                    cover = WindowSwapCover.Show(ToScreenPixels(a, floatPlace != null ? SwapCoverMargin : 0));
            }
            if (cover != null)
            {
                _notationSwapping = true;
                cover.WhenShown(() =>
                    ReturnNotationNow(content, view, floatWindow, floatPlace, viewRect, null, cover));
            }
            else
                ReturnNotationNow(content, view, floatWindow, floatPlace, viewRect, pointerOnScreen, null);
        }

        /// <summary>
        /// The change itself of <see cref="ReturnNotationToHouseWindow"/>, run once the still
        /// picture is on the screen (at once for the Ctrl+drag, which has none): the view
        /// leaves the docking content, which closes, and a house window takes it; the picture
        /// goes once that window has drawn the score.
        /// </summary>
        private void ReturnNotationNow(LayoutContent content, NotationView view,
            AvalonDock.Controls.LayoutFloatingWindowControl? floatWindow, Rect? floatPlace, Rect? viewRect,
            Point? pointerOnScreen, WindowSwapCover? cover)
        {
            try
            {
                if (_dockingManager == null || !ReferenceEquals(NotationIn(content), view) || content.Root == null)
                {
                    _notationSwapping = false;
                    cover?.Remove();
                    return;
                }
                if (floatWindow != null) WindowSwapCover.DisableTransitions(floatWindow);
                ToolTipDismissal.DismissAll();

                // Lift the view out of its frame (see NotationDockingFrame); a window cannot
                // take a view that still has a parent. Should it hold on, the Notation stays
                // where it is and the failure is logged.
                var frame = content.Content as System.Windows.Controls.Border;
                if (frame != null) frame.Child = null;
                else content.Content = null;
                if (VisualTreeHelper.GetParent(view) != null || LogicalTreeHelper.GetParent(view) != null)
                {
                    if (frame != null) frame.Child = view;
                    else content.Content = view;
                    _notationSwapping = false;
                    cover?.Remove();
                    TraceLogger.LogInspectorEvent("Notation",
                        "The docking Notation could not be released to the Notation window; it stays where it is.");
                    StartupLogger.Log("ReturnNotationToHouseWindow: the view is still held by "
                        + (LogicalTreeHelper.GetParent(view) ?? VisualTreeHelper.GetParent(view))?.GetType().Name);
                    return;
                }

                _notationViewInMotion = view;
                try { content.Close(); }
                finally { _notationViewInMotion = null; }

                CloseNotationWindow();
                var window = new NotationFloatingWindow(view) { Owner = this, AppearsAtOnce = true };
                if (floatPlace is Rect r)
                {
                    // The view on the same spot at the same width, from the Notation window's
                    // border and title bar as last measured (D415 fifth amendment); failing
                    // that, where the docking window stood, corrected once it has drawn.
                    var place = KeepTitleBarOnScreen(
                        viewRect is Rect want && _houseNotationChrome is Thickness chrome && pointerOnScreen == null
                            ? AroundView(want, chrome)
                            : r,
                        floatWindow != null ? MonitorWorkArea.For(floatWindow) : MonitorWorkArea.For(this),
                        window.MinHeight);
                    window.Width = Math.Max(window.MinWidth, place.Width);
                    window.Height = Math.Max(window.MinHeight, place.Height);
                    window.Left = place.Left;
                    window.Top = place.Top;
                }
                else
                    PlaceNotationWindow(window);

                var source = PresentationSource.FromVisual(this);
                if (pointerOnScreen is Point px && source?.CompositionTarget != null)
                {
                    // Keep the pointer's distance from the left edge where it was on a floating
                    // window, else put it a little in; vertically, on the title bar.
                    var p = source.CompositionTarget.TransformFromDevice.Transform(px);
                    double fromLeft = floatPlace is Rect fr ? p.X - fr.Left : 120;
                    fromLeft = Math.Clamp(fromLeft, 60, Math.Max(60, window.Width - 60));
                    window.Left = p.X - fromLeft;
                    window.Top = p.Y - 9;
                }

                WindowSwapCover.DisableTransitions(window);
                ShowNotationWindow(window);
                TraceLogger.LogInspectorEvent("Notation", "Docking Notation made the Notation window again.");

                // Once the window has drawn: from a floating docking window, measure where the
                // view actually landed and move the window by the difference, keeping the
                // measured border for next time; then take the picture away.
                var swapCover = cover;
                cover = null;
                if (swapCover != null)
                    swapCover.RemoveWhenDrawn(() =>
                    {
                        _notationSwapping = false;
                        if (floatPlace != null && viewRect is Rect wanted)
                            _houseNotationChrome = AlignViewTo(window, view, wanted) ?? _houseNotationChrome;
                    }, () => view.IsDrawn);
                else
                    _notationSwapping = false;

                if (pointerOnScreen != null
                    && System.Windows.Input.Mouse.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
                {
                    System.Windows.Input.Mouse.Capture(null);
                    try { window.DragMove(); }
                    catch (InvalidOperationException) { }
                }
            }
            catch (Exception ex)
            {
                _notationSwapping = false;
                cover?.Remove();
                TraceLogger.LogInspectorEvent("Notation", "Failed to make the docking Notation a window: " + ex);
                StartupLogger.Log("ReturnNotationToHouseWindow failed: " + ex);
            }
            finally
            {
                pianoRollView?.SetNotationWindowToggle(_notationWindow != null);
            }
        }

        /// <summary>
        /// The button in the docking Notation's title bar (D415 fourth amendment). Deferred,
        /// since the click arrives inside the docking window the move closes.
        /// </summary>
        private void NotationReturnButton_Click(object sender, RoutedEventArgs e)
        {
            var content = FindNotationDocument();
            if (content == null) return;
            Dispatcher.BeginInvoke(new Action(() => ReturnNotationToHouseWindow(content, null)));
        }

        /// <summary>
        /// Puts the Notation's return button into a docking title bar (D415 fourth amendment),
        /// immediately left of its close button: a docked pane's title bar
        /// (<see cref="AvalonDock.Controls.AnchorablePaneTitle"/>, close button "PART_HidePin")
        /// or a floating tool window's (<see cref="AvalonDock.Controls.LayoutAnchorableFloatingWindowControl"/>,
        /// "PART_PinClose"). Both hold their buttons in the last columns of one grid, so a column
        /// is inserted before the close button's and the button placed in it. The button shows
        /// only while the title bar belongs to the Notation — the pane title's selected content,
        /// the floating window's single pane's selected content — following that binding as the
        /// selection changes. A title bar already carrying the button is left alone.
        ///
        /// A title bar can change its template while it stands: the docked pane's title takes
        /// another one when its pane becomes the active one, and the new template's parts carry
        /// no button — so the Notation docked among the side panels showed none (his 2026-10-30
        /// "I don't know anything about a return button"). Every template a title bar takes gets
        /// the button: the title bar is watched from here until it leaves the screen.
        ///
        /// The Blackboard's return button (D482 first amendment) is put into the same title
        /// bars the same way, immediately left of the X too, shown only while the title bar
        /// belongs to the docking Blackboard; at most one of the two shows at a time.
        /// </summary>
        private void InstallReturnButtons(System.Windows.Controls.Control titleBar, string closeButtonName, string contentPath)
        {
            WatchTitleBarTemplate(titleBar, () => InstallReturnButtons(titleBar, closeButtonName, contentPath));
            InstallReturnButton(titleBar, closeButtonName, contentPath,
                "NotationReturnButton", "notationView", NotationReturnButton_Click);
            InstallReturnButton(titleBar, closeButtonName, contentPath,
                "BlackboardReturnButton", BlackboardDockingContentId, BlackboardReturnButton_Click);
        }

        /// <summary>One return button of <see cref="InstallReturnButtons"/>: in a column inserted
        /// before the close button's, shown while the title bar's content is
        /// <paramref name="contentId"/>. A title bar already carrying it is left alone.</summary>
        private void InstallReturnButton(System.Windows.Controls.Control titleBar, string closeButtonName, string contentPath,
            string buttonName, string contentId, RoutedEventHandler click)
        {
            if (titleBar.Template?.FindName(closeButtonName, titleBar) is not FrameworkElement close) return;
            if (VisualTreeHelper.GetParent(close) is not System.Windows.Controls.Grid grid) return;
            if (grid.Children.OfType<System.Windows.Controls.Button>()
                    .Any(b => b.Name == buttonName)) return;
            if ((TryFindResource(buttonName) as DataTemplate)?.LoadContent() is not System.Windows.Controls.Button button) return;

            int closeColumn = System.Windows.Controls.Grid.GetColumn(close);
            grid.ColumnDefinitions.Insert(closeColumn,
                new System.Windows.Controls.ColumnDefinition { Width = GridLength.Auto });
            foreach (UIElement child in grid.Children)
            {
                int column = System.Windows.Controls.Grid.GetColumn(child);
                if (column >= closeColumn) System.Windows.Controls.Grid.SetColumn(child, column + 1);
            }

            button.Name = buttonName;
            System.Windows.Controls.Grid.SetColumn(button, closeColumn);
            Microsoft.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            button.SetBinding(VisibilityProperty, new System.Windows.Data.Binding(contentPath)
            {
                Source = titleBar,
                Converter = new ContentIdToVisibility(contentId),
                FallbackValue = Visibility.Collapsed
            });
            button.Click += click;
            grid.Children.Add(button);
        }

        // ---------------------------------------------------------------- TEMPORARY (2026-10-30)
        // The record of his docking actions (Diagnostics/DockingActionTrace.cs): every change
        // in where the docking windows and their contents sit, and the whole arrangement at a
        // crash. Remove with that class once the crash he met while moving a window is found.
        private AvalonDock.Layout.LayoutRoot? _tracedLayout;

        private void TraceLayoutChanges()
        {
            var layout = _dockingManager?.Layout;
            if (layout == null || ReferenceEquals(layout, _tracedLayout)) return;
            _tracedLayout = layout;
            layout.ElementAdded += (_, e) => DockingActionTrace.Log($"layout: added {TraceName(e.Element)}");
            layout.ElementRemoved += (_, e) => DockingActionTrace.Log($"layout: removed {TraceName(e.Element)}");
            layout.FloatingWindows.CollectionChanged += (_, e) => DockingActionTrace.Log(
                $"layout: floating-window records {e.Action}, now {layout.FloatingWindows.Count}");
            TraceDockingState("layout loaded");
        }

        private static string TraceName(AvalonDock.Layout.ILayoutElement? e) => e switch
        {
            null => "nothing",
            AvalonDock.Layout.LayoutContent c => $"{c.GetType().Name} '{c.Title}'",
            AvalonDock.Layout.ILayoutContainer k => $"{e.GetType().Name} holding [{string.Join(",", k.Descendents().OfType<AvalonDock.Layout.LayoutContent>().Select(c => c.Title))}]",
            _ => e.GetType().Name
        };

        /// <summary>Writes where every docking window and content stands now.</summary>
        internal void TraceDockingState(string when)
        {
            try
            {
                var layout = _dockingManager?.Layout;
                if (layout == null) { DockingActionTrace.Log($"state {when}: no layout"); return; }
                DockingActionTrace.Log($"state {when}: main panel {TraceName(layout.RootPanel)}; floating-window records {layout.FloatingWindows.Count}: "
                    + string.Join(" | ", layout.FloatingWindows.Select(fw => TraceName(fw) + (fw.Root == null ? " DETACHED" : ""))));
                foreach (var fw in _dockingManager!.FloatingWindows)
                    DockingActionTrace.Log($"state {when}: window {DockingActionTrace.WindowName(fw)}, visible {fw.IsVisible}, dragging {fw.IsDragging}");
                var notation = FindNotationDocument();
                DockingActionTrace.Log($"state {when}: docking Notation {(notation == null ? "none" : notation.Root == null ? "DETACHED" : FloatingWindowHolding(notation) != null ? "floating" : "docked")}; Notation window {(_notationWindow == null ? "none" : "open")}; {DockingActionTrace.CtrlState}");
            }
            catch (Exception ex)
            {
                DockingActionTrace.Log($"state {when}: could not be read: {ex.GetType().Name}");
            }
        }
        // ---------------------------------------------------------------- end TEMPORARY

        /// <summary>The title bars whose template changes are being watched, each with the handler
        /// that re-installs the return button.</summary>
        private readonly Dictionary<System.Windows.Controls.Control, EventHandler> _watchedTitleBars = new();

        /// <summary>
        /// Runs <paramref name="install"/> each time <paramref name="titleBar"/> takes a new
        /// template, once the new template's parts exist. The watch is dropped when the title bar
        /// has left the screen for good — still gone once the program is idle, so a closed
        /// docking window is not kept alive by it; a title bar the docking library takes off
        /// and puts straight back (a drop among the panes rebuilds them) stays watched.
        /// </summary>
        private void WatchTitleBarTemplate(System.Windows.Controls.Control titleBar, Action install)
        {
            if (_watchedTitleBars.ContainsKey(titleBar)) return;
            var templateProperty = System.ComponentModel.DependencyPropertyDescriptor
                .FromProperty(System.Windows.Controls.Control.TemplateProperty, titleBar.GetType());
            if (templateProperty == null) return;
            EventHandler onTemplate = (_, _) => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
            {
                titleBar.ApplyTemplate();
                install();
            }));
            RoutedEventHandler? onUnloaded = null;
            onUnloaded = (_, _) => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, new Action(() =>
            {
                if (titleBar.IsLoaded) return;
                titleBar.Unloaded -= onUnloaded;
                templateProperty.RemoveValueChanged(titleBar, onTemplate);
                _watchedTitleBars.Remove(titleBar);
            }));
            templateProperty.AddValueChanged(titleBar, onTemplate);
            titleBar.Unloaded += onUnloaded;
            _watchedTitleBars[titleBar] = onTemplate;
        }

        /// <summary>Visible for one ContentId (the Notation's, the docking Blackboard's),
        /// collapsed for every other.</summary>
        private sealed class ContentIdToVisibility(string contentId) : System.Windows.Data.IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
                => value as string == contentId ? Visibility.Visible : Visibility.Collapsed;
            public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
                => throw new NotSupportedException();
        }

        private static bool _notationDockingHooksRegistered;

        /// <summary>
        /// Registers, once for the program, the two ways back from the docking Notation to the
        /// Notation window (D415 fourth amendment), which serve the docking Blackboard too (D482
        /// first amendment).
        ///
        /// The return button: every docked pane title bar and every floating tool window gets
        /// it as it loads (<see cref="InstallReturnButtons"/>), shown only while that
        /// title bar belongs to the Notation.
        ///
        /// The Ctrl+drag: a Ctrl+press on the Notation's title bar or tab, docked or floating,
        /// turns it into the house window under the pointer and drags that on. Class handlers
        /// reach the docked Notation (inside the docking manager) and the tab of a floating one
        /// (inside a floating docking window); a floating window's title bar is outside WPF's
        /// mouse events (the system draws and moves it), so each floating window also gets
        /// <see cref="NotationFloatCaptionHook"/> on its window messages.
        ///
        /// Each floating docking window also gets the Windows-form maximize and restore
        /// glyphs as it loads (D416).
        /// </summary>
        private static void RegisterNotationDockingHooks()
        {
            if (_notationDockingHooksRegistered) return;
            _notationDockingHooksRegistered = true;
            var press = new System.Windows.Input.MouseButtonEventHandler(OnDockingPreviewMouseLeftButtonDown);
            EventManager.RegisterClassHandler(typeof(AvalonDock.DockingManager),
                PreviewMouseLeftButtonDownEvent, press);
            EventManager.RegisterClassHandler(typeof(AvalonDock.Controls.LayoutFloatingWindowControl),
                PreviewMouseLeftButtonDownEvent, press);
            EventManager.RegisterClassHandler(typeof(AvalonDock.Controls.LayoutFloatingWindowControl),
                LoadedEvent, new RoutedEventHandler((sender, _) =>
                {
                    if (sender is not Window w) return;
                    DockingActionTrace.Watch(w);
                    DockingActionTrace.Log($"docking window shown: {DockingActionTrace.WindowName(w)}");
                    if (Application.Current?.MainWindow is MainWindow owner)
                        owner.ApplyHouseWindowGlyphs(w);
                    HwndSource.FromHwnd(new WindowInteropHelper(w).Handle)?.AddHook(NotationFloatCaptionHook);
                    if (w is AvalonDock.Controls.LayoutAnchorableFloatingWindowControl tools
                        && Application.Current?.MainWindow is MainWindow main)
                        main.InstallReturnButtons(tools, "PART_PinClose",
                            "Model.SinglePane.SelectedContent.ContentId");
                }));
            EventManager.RegisterClassHandler(typeof(AvalonDock.Controls.AnchorablePaneTitle),
                LoadedEvent, new RoutedEventHandler((sender, _) =>
                {
                    if (sender is AvalonDock.Controls.AnchorablePaneTitle title
                        && Application.Current?.MainWindow is MainWindow main)
                        main.InstallReturnButtons(title, "PART_HidePin", "Model.ContentId");
                }));
        }

        /// <summary>
        /// A floating docking window's maximize and restore glyphs in the Windows form
        /// (D416): the glyph shapes "HouseMaximizeGlyph" and "HouseRestoreGlyph" from this
        /// window's resources replace the docking library's, which carry a thick bar along
        /// the top edge. The buttons are found by their template names and their glyph is
        /// set on the shape they hold.
        /// </summary>
        private void ApplyHouseWindowGlyphs(System.Windows.Controls.Control window)
        {
            foreach (var (buttonName, key) in new[] { ("PART_PinMaximize", "HouseMaximizeGlyph"), ("PART_PinRestore", "HouseRestoreGlyph") })
            {
                if (window.Template?.FindName(buttonName, window) is not System.Windows.Controls.ContentControl button
                    || TryFindResource(key) is not Geometry glyph)
                    continue;
                var shape = button.Content as System.Windows.Shapes.Path
                            ?? FindVisualChild<System.Windows.Shapes.Path>(button);
                if (shape != null) shape.Data = glyph;
                else StartupLogger.Log($"ApplyHouseWindowGlyphs: no glyph shape found in {buttonName}");
            }
        }

        private static bool CtrlIsDown
            => (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0;

        private static void OnDockingPreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (!CtrlIsDown || e.Handled) return;
            if (Application.Current?.MainWindow is not MainWindow main) return;
            if (e.OriginalSource is not DependencyObject source) return;
            if (sender is not Visual surface || sender is not IInputElement input) return;

            // The Notation's grip (D415 fourth amendment), else the docking Blackboard's (D482
            // first amendment).
            if (main.FindNotationDocument() is { } notation && IsDockingGripOf(source, notation))
            {
                e.Handled = true;
                DockingActionTrace.Log("Ctrl+press on the Notation's tab or title bar: turning it into the Notation window");
                var pointer = surface.PointToScreen(e.GetPosition(input));
                main.Dispatcher.BeginInvoke(
                    new Action(() => main.ReturnNotationToHouseWindow(notation, pointer)),
                    System.Windows.Threading.DispatcherPriority.Input);
            }
            else if (main.FindBlackboardDocking() is { } blackboard && IsDockingGripOf(source, blackboard))
            {
                e.Handled = true;
                DockingActionTrace.Log("Ctrl+press on the Blackboard's tab or title bar: turning it into the Blackboard window");
                var pointer = surface.PointToScreen(e.GetPosition(input));
                main.Dispatcher.BeginInvoke(
                    new Action(() => main.ReturnBlackboardToHouseWindow(blackboard, pointer)),
                    System.Windows.Threading.DispatcherPriority.Input);
            }
        }

        /// <summary>
        /// Whether a press landed on a docking content's grip: its tab (in a side-panel pane, a
        /// floating window or the tab row) or its pane title bar — not on a button there, and
        /// not in the content itself (the Notation's score, the Blackboard's lists).
        /// </summary>
        private static bool IsDockingGripOf(DependencyObject start, LayoutContent content)
        {
            for (DependencyObject? cur = start; cur != null;
                 cur = cur is Visual or System.Windows.Media.Media3D.Visual3D
                     ? VisualTreeHelper.GetParent(cur)
                     : LogicalTreeHelper.GetParent(cur))
            {
                switch (cur)
                {
                    case System.Windows.Controls.Primitives.ButtonBase:
                    case AvalonDock.Controls.LayoutAnchorableControl:
                    case AvalonDock.Controls.LayoutDocumentControl:
                        return false;
                    case AvalonDock.Controls.LayoutAnchorableTabItem tab:
                        return ReferenceEquals(tab.Model, content);
                    case AvalonDock.Controls.LayoutDocumentTabItem tab:
                        return ReferenceEquals(tab.Model, content);
                    case AvalonDock.Controls.AnchorablePaneTitle title:
                        return ReferenceEquals(title.Model, content);
                }
            }
            return false;
        }

        /// <summary>
        /// A floating docking window's messages: a Ctrl+press on its title bar, when it holds
        /// the Notation, is kept from starting the system's move and turns the Notation into the
        /// house window under the pointer instead (D415 fourth amendment).
        /// </summary>
        private static IntPtr NotationFloatCaptionHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_NCLBUTTONDOWN = 0x00A1, HTCAPTION = 2;
            if (msg != WM_NCLBUTTONDOWN || wParam.ToInt64() != HTCAPTION || !CtrlIsDown) return IntPtr.Zero;
            if (Application.Current?.MainWindow is not MainWindow main) return IntPtr.Zero;
            if (HwndSource.FromHwnd(hwnd)?.RootVisual is not AvalonDock.Controls.LayoutFloatingWindowControl fw)
                return IntPtr.Zero;
            if (fw.Model is not ILayoutContainer held) return IntPtr.Zero;

            long packed = lParam.ToInt64();
            var pointer = new Point((short)(packed & 0xFFFF), (short)((packed >> 16) & 0xFFFF));

            // The Notation's floating window (D415 fourth amendment), else the docking
            // Blackboard's (D482 first amendment).
            if (main.FindNotationDocument() is { } notation && held.Descendents().Contains(notation))
            {
                handled = true;
                DockingActionTrace.Log("Ctrl+press on the docking window's title bar: turning it into the Notation window");
                main.Dispatcher.BeginInvoke(
                    new Action(() => main.ReturnNotationToHouseWindow(notation, pointer)),
                    System.Windows.Threading.DispatcherPriority.Input);
            }
            else if (main.FindBlackboardDocking() is { } blackboard && held.Descendents().Contains(blackboard))
            {
                handled = true;
                DockingActionTrace.Log("Ctrl+press on the docking window's title bar: turning it into the Blackboard window");
                main.Dispatcher.BeginInvoke(
                    new Action(() => main.ReturnBlackboardToHouseWindow(blackboard, pointer)),
                    System.Windows.Threading.DispatcherPriority.Input);
            }
            return IntPtr.Zero;
        }

        /// <summary>
        /// Seventy percent of this window's width and height, centred over it, measured
        /// where this window actually stands on screen — a maximized main window on either
        /// monitor gets the notation window in front of it.
        /// </summary>
        private void PlaceNotationWindow(Window window)
        {
            var source = PresentationSource.FromVisual(this);
            if (source?.CompositionTarget == null || ActualWidth <= 0 || ActualHeight <= 0) return;

            // D415 seventh amendment (2026-11-08, his order "if there are two monitors, it
            // should be opened on the monitor that is not occupied by the main window"): on
            // another monitor, centred at eighty-five percent of its working area (the
            // session's choice, named in the ruling). One monitor: over this window as before.
            if (MonitorWorkArea.OtherThan(this) is Rect other)
            {
                window.Width = Math.Max(window.MinWidth, other.Width * 0.85);
                window.Height = Math.Max(window.MinHeight, other.Height * 0.85);
                window.Left = other.Left + (other.Width - window.Width) / 2;
                window.Top = other.Top + (other.Height - window.Height) / 2;
                return;
            }

            // Screen pixels to WPF units: a window's Left and Top are in WPF units.
            var topLeft = source.CompositionTarget.TransformFromDevice
                .Transform(PointToScreen(new Point(0, 0)));
            window.Width = Math.Max(window.MinWidth, ActualWidth * 0.7);
            window.Height = Math.Max(window.MinHeight, ActualHeight * 0.7);
            window.Left = topLeft.X + (ActualWidth - window.Width) / 2;
            window.Top = topLeft.Y + (ActualHeight - window.Height) / 2;
        }

        // Single reused voice-staff window instance (recreated after close).
        private VoiceStaffWindow? _voiceStaffWindow;

        /// <summary>
        /// Open (or re-focus) the Voice Staff window — the app's own single-staff notation
        /// control — on whatever the piano roll currently shows. Re-clicking refreshes it.
        /// </summary>
        private void ShowVoiceStaffWindow()
        {
            try
            {
                var vm = pianoRollView?.DataContext as PianoRollViewModel;

                if (_voiceStaffWindow == null || !_voiceStaffWindow.IsLoaded)
                {
                    _voiceStaffWindow = new VoiceStaffWindow { Owner = this };
                    _voiceStaffWindow.Closed += (_, _) => _voiceStaffWindow = null;
                }

                if (!_voiceStaffWindow.IsVisible)
                    _voiceStaffWindow.Show();
                else
                    _voiceStaffWindow.Activate();

                _voiceStaffWindow.LoadFromPianoRoll(vm);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("VoiceStaff", "Failed to open voice-staff window: " + ex);
            }
        }

        // Single reused Engraved Staff trial window (recreated after close).
        private EngravedStaffTrialWindow? _engravedStaffTrialWindow;

        /// <summary>
        /// Open (or re-focus) the Engraved Staff trial window — alphaTab engraving one staff
        /// under our own editing layer, on the window's own sample bars (2026-10-20 trial).
        /// </summary>
        private void ShowEngravedStaffTrialWindow()
        {
            try
            {
                if (_engravedStaffTrialWindow == null || !_engravedStaffTrialWindow.IsLoaded)
                {
                    _engravedStaffTrialWindow = new EngravedStaffTrialWindow { Owner = this };
                    _engravedStaffTrialWindow.Closed += (_, _) => _engravedStaffTrialWindow = null;
                }

                if (!_engravedStaffTrialWindow.IsVisible)
                    _engravedStaffTrialWindow.Show();
                else
                    _engravedStaffTrialWindow.Activate();
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EngravedStaff", "Failed to open the Engraved Staff trial window: " + ex);
            }
        }

        /// <summary>
        /// Load a machine-composed piece into the piano roll (as a score) and push its
        /// structural tree into the Navigator. Shared by the Inspector's
        /// first-composition button and the Contrapuntal Styles window's Compose action.
        /// </summary>
        // His ruling of 2026-08-30 ("2b"): true while the loaded composition is
        // the incomplete piece a counterpoint dead end handed over - the save
        // paths refuse it (its seed regenerates the FAILURE, not this partial
        // state, so a saved copy could never be reproduced from its own seed).
        // Cleared by the next ordinary load.
        private bool _loadedCompositionIsViewOnly;

        /// <summary>Ruling D455 (2026-11-06, his words: "Never automatically open something
        /// in the menu bar unless the user left it there on their last run" — the menu bar
        /// being the piano roll's right-side lane of parked dialogs, D212): a Counterpoint
        /// Agent Studio the program opens for him — an Audit record's, or an agent
        /// double-clicked in the Assets pane — is shown on screen and brought forward,
        /// never parked in the lane. The lane keeps nothing across runs, so nothing is
        /// ever restored into it.</summary>
        private static void ShowStudioOnScreen(ContrapuntalStylesWindow studio)
        {
            studio.Show();
            studio.Activate();
        }

        /// <summary>The hot-spot advisor (RULINGS C118): opens the Notation tab (or brings
        /// it forward) on the roll's content and shows the stop there. Answers the stop
        /// <see cref="Controls.HotSpotChoice.NotShown"/> when the tab cannot be had, so the
        /// Studio falls back to its dialog.</summary>
        private void ShowHotSpotInNotation(Controls.HotSpotStop stop)
        {
            try
            {
                // D415 sixth amendment: the stop opens the Notation WINDOW (on the other
                // monitor when there is one), or uses the Notation standing open.
                // C124 third amendment: the stop is kept here until it is answered, so a
                // Notation closed and opened again shows it again.
                _standingStop = stop;
                stop.Choice.ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (ReferenceEquals(_standingStop, stop)) _standingStop = null;
                })), System.Threading.Tasks.TaskScheduler.Default);
                if (ShowNotationWhereItStands() is { } view) view.ShowHotSpot(stop);
                else stop.Decide(Controls.HotSpotChoice.NotShown);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", $"The hot spot could not be shown: {ex.Message}");
                stop.Decide(Controls.HotSpotChoice.NotShown);
            }
        }

        private void LoadComposedPiece(Inspector.FirstCompositionResult? result, Window? producedBy = null)
        {
            var composition = result?.Composition;
            if (composition == null || pianoRollView == null) return;
            var vm = pianoRollView.DataContext as PianoRollViewModel;
            if (vm == null) return;
            // C124 third amendment: a standing counterpoint stop belongs to its piece;
            // another piece loaded answers it "Stop" (as the Notation does when it is open).
            if (_standingStop is { IsDecided: false } standing && !ReferenceEquals(standing.Composition, composition))
                standing.Decide(Controls.HotSpotChoice.Stop);
            _loadedCompositionIsViewOnly = result!.ViewOnly;

            // The window that produced the piece goes with it: Clear empties the
            // views AND closes it, the same treatment a melody asset's generator
            // window gets.
            // D212 sixth amendment (his words 2026-11-12, after the roll's Clear closed the
            // Studio in the middle of amanuensis over a span: "I expected it to clear the piano
            // roll and the composition that was being worked on by the agent, but not to clear
            // the agent"): the Counterpoint Agent Studio does NOT go with its piece.
            vm.SetOwningGeneratorWindow(producedBy is ContrapuntalStylesWindow ? null : producedBy);

            pianoRollView.EnsureDefaultTempoCurve(composition);
            vm.Composition = composition;
            pianoRollView.LoadComposition(composition);
            SyncPianoRollTransport();

            if (deepStructureControl != null)
                deepStructureControl.Composition = composition;

            // Push the composition's OWN form-tree into the Navigator. Until now the
            // form-tree was built and dropped, so the Navigator showed only its empty
            // chant state (a bare root) — never the composition's structure. This
            // surfaces the tree exactly as built (currently the flat CF phrase-spine),
            // so its shape can be seen and judged.
            if (result!.FormRoot != null)
            {
                // D503: the piece keeps its tree, so a save can store it.
                composition.GenerativeTree = result.FormRoot;
                var title = string.IsNullOrWhiteSpace(composition.Title)
                    ? "Composition"
                    : composition.Title;
                ShowDeepStructure(
                    new Models.CompositionFormTreeRoot(title, result.FormRoot),
                    activatePane: true);
            }
        }


        /// <summary>
        /// The one chokepoint binding the sketch surface to the loaded
        /// composition (ruling A19: the sketch is part of the composition).
        /// Every load path — file open, Asset Explorer creation, the Inspector's
        /// composed piece, retained last composition — sets
        /// PianoRollViewModel.Composition, so following that one property keeps
        /// the sketch pointed at the current composition's own sketch form
        /// without touching each load site.
        /// </summary>
        private void WireSketchToComposition()
        {
            if (sketchView == null) return;
            if (pianoRollView?.DataContext is not PianoRollViewModel vm) return;

            sketchView.SetComposition(vm.Composition);
            UpdateSketchAvailability();

            // D494 step 3: the Sketch's Write to the Score changed the score (or its undo or
            // redo ran): the roll redraws whole, as after a time-signature change, and the
            // marker listeners are told.
            sketchView.ScoreWritten += (_, _) =>
            {
                var comp = vm.Composition;
                if (comp == null || pianoRollView == null) return;
                try { pianoRollView.LoadComposition(comp); } catch { }
                try { vm.NotifyMarkersChanged(); } catch { }
            };

            // D589 second amendment: the score's key-signature events are the one truth; after
            // any marker change the Sketch's members read their keys from the score again, and
            // the Sketch is drawn again when one changed, or when a block would show its key in
            // the other color (D487 fourth amendment).
            vm.MarkersChanged += (_, _) =>
            {
                var comp = vm.Composition;
                if (comp?.SketchForm == null) return;
                // D487 fifth amendment: the time signatures and tempos first, before the keys' own
                // reading is recorded.
                sketchView.ReadTimesTemposAndStylesFromScore();
                try
                {
                    if (!Services.Editing.SketchKeyMirror.FromScore(comp, out var said))
                    {
                        sketchView.RedrawIfKeysShownDiffer();
                        return;
                    }
                    foreach (var line in said) TraceLogger.LogInspectorEvent("Sketch", line);
                    sketchView.ScoreKeysChanged();
                }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent("Sketch", "Reading the keys from the score failed: " + ex.Message);
                }
            };

            // D484 fourth amendment, found on the way: a voice added in the Sketch's channel
            // drawer reaches the Piano Roll at once. The roll builds its note lane from its
            // channel view set and rebuilds it only when told the set changed; nothing told it,
            // so a voice made in the Sketch showed only after the piece was opened again.
            sketchView.VoicesChanged += (_, _) =>
            {
                try { vm.NotifyChannelSetsEdited(); } catch { }
            };

            // D558: the Sketch's Clear asks Save & Clear / Clear / Cancel; Save & Clear saves
            // the piece as File > Save does (to its file, or through Save As), and a cancelled
            // or failed save stops the clear.
            sketchView.SaveComposition = TrySaveCompositionForReplacement;

            // D551: a section renamed or moved in the Sketch with no bar moved changes only what
            // its section start says; the marker lane reads the markers again.
            sketchView.SectionStartsChanged += (_, _) =>
            {
                try { vm.NotifyMarkersChanged(); } catch { }
            };

            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(PianoRollViewModel.Composition))
                {
                    sketchView.SetComposition(vm.Composition);
                    UpdateSketchAvailability();
                }
            };
        }

        private void WireAssetExplorerToPianoRoll()
        {
            if (assetExplorerControl == null || pianoRollView == null) return;
            var vm = pianoRollView.DataContext as PianoRollViewModel;
            if (vm == null) return;

            assetExplorerControl.CompositionCreated += (s, e) =>
            {
                // Register the default tempo curve BEFORE assigning vm.Composition so the
                // ChannelSetHost binding rebuild sees the curve and creates the tempo lane.
                // Without this, Rebuild() runs before EnsureDefaultTempoCurve and the lane never
                // gets created (HandleFunctionCurveChanged only updates existing lanes).
                pianoRollView.EnsureDefaultTempoCurve(e.Composition);
                _loadedCompositionIsViewOnly = false;
                vm.Composition = e.Composition;
                pianoRollView.LoadComposition(e.Composition);

                // Make transport available immediately if the document is active/selected.
                SyncPianoRollTransport();

                // Pass composition to Deep Structure control if it exists
                if (deepStructureControl != null)
                {
                    deepStructureControl.Composition = e.Composition;
                }

                // Seed a simple Meter constraint over the whole composition span
                var total = e.Composition.TotalDuration;
                if (total > 0)
                {
                    _board.PublishConstraint(new Constraint(
                        Name: "Meter",
                        Time: new Span(0, (ulong)total),
                        Payload: new { BeatsPerBar = 4, BeatUnit = 4 },
                        Provenance: Provenance.Generated("system")));

                    // Execute composition root directly (no scheduler)
                    var span = new Span(0, (ulong)total);
                    var result = _compositionRoot.Construct(_board, span, _cts.Token);

                    System.Diagnostics.Debug.WriteLine($"Composition construction: {(result.Success ? "Success" : $"Deferred/Failed: {result.Message}")}");
                }
            };

            // Double-click melody asset → load into piano roll in Asset mode
            assetExplorerControl.AssetViewRequested += (s, e) =>
            {
                // If the Diatonic Modal Monophony Studio is open and this melody is the chant
                // it most recently generated, treat the studio as the asset's
                // owning generator window. Clearing the piano roll workspace will
                // then also close the studio so its parameters cannot be edited
                // against an asset that is no longer present.
                Window? owningGenerator = null;
                var studio = DiatonicModalMonophonyStudioWindow.Instance;
                if (studio != null &&
                    !string.IsNullOrEmpty(studio.LastGeneratedAssetId) &&
                    string.Equals(studio.LastGeneratedAssetId, e.Melody.ResourceNameId, StringComparison.Ordinal))
                {
                    owningGenerator = studio;
                }

                vm.LoadMelodyAsset(e.Melody, owningGenerator);

                // Ensure the piano roll document is visible/active
                if (pianoRollDocument != null)
                {
                    pianoRollDocument.IsActive = true;
                }
            };

            // Double-click an Asset Testing record → load its companion .zycomp
            // (annotations, roles, theme table, tension tags — C50 fourth
            // amendment) into the piano roll; a record with no companion file
            // rebuilds from its recorded voices as before.
            assetExplorerControl.AssetTestViewRequested += (s, e) =>
            {
                var composition = Services.AuditCompositionFileStore.Instance.Recall(
                    e.Record.Composition, e.Record.Name);
                if (composition == null)
                {
                    TraceLogger.LogInspectorEvent("AssetTesting",
                        $"'{e.Record.Name}' holds no voices — nothing to load.");
                    return;
                }

                // No structure tree is stored with an audit record, so only the
                // notes are loaded (FormRoot stays empty and the Navigator is
                // left as it is).
                LoadComposedPiece(new Inspector.FirstCompositionResult(
                    composition, null!));

                if (pianoRollDocument != null)
                    pianoRollDocument.IsActive = true;

                TraceLogger.LogInspectorEvent("AssetTesting",
                    $"Audit result '{e.Record.Name}' loaded into the piano roll "
                    + $"(agent '{e.Record.Composition.AgentName}', seed {e.Record.Composition.Seed}, "
                    + $"{e.Record.Composition.Voices.Count} voice(s)).");

                // If the record carries its producing agent, bring that agent back
                // in its own Counterpoint Agent Studio, OPENED ON SCREEN (ruling D455,
                // 2026-11-06: nothing is parked in the piano roll's right-side lane unless
                // the user put it there; before, it landed collapsed in that lane and he
                // did not see it). Its minus button parks it there at his word.
                // A record carrying the full studio state
                // (ruling D71, 2026-07-31) restores the studio exactly as it
                // stood when the audit ran; older records restore the embedded
                // agent alone.
                if (e.Record.StudioState is Services.Generators.Counterpoint.CounterpointStudioStateDto studioState)
                {
                    // Null when a studio was already open and the user cancelled the
                    // dialog asking what to do with it (D212 second amendment).
                    var studio = BuildContrapuntalStudioWindow();
                    if (studio == null) return;
                    studio.DialogTitle =
                        $"{e.Record.Composition.AgentName} · seed {e.Record.Composition.Seed}";
                    studio.CornerButtonMode = Dialogs.DialogLiteCornerButtons.MinusClose;
                    studio.RestoreStudioState(studioState, e.Record.Composition.Seed);
                    ShowStudioOnScreen(studio); // D455: on screen, never parked in the lane unasked

                    TraceLogger.LogInspectorEvent("AssetTesting",
                        $"Studio state of '{e.Record.Name}' restored and opened on screen (D455) "
                        + "beside the piano roll.");
                }
                else if (e.Record.Agent is Services.Generators.Counterpoint.CounterpointStyleAgentDto agentDto)
                {
                    var studio = BuildContrapuntalStudioWindow();
                    if (studio == null) return;
                    studio.DialogTitle = $"{agentDto.Name} · seed {e.Record.Composition.Seed}";
                    studio.CornerButtonMode = Dialogs.DialogLiteCornerButtons.MinusClose;
                    studio.LoadAgentForExamination(
                        agentDto.ToDefinition(),
                        e.Record.Composition.Seed,
                        e.Record.Composition.CantusFirmusName,
                        e.Record.Composition.CantusFirmusCommissioned);
                    ShowStudioOnScreen(studio); // D455

                    TraceLogger.LogInspectorEvent("AssetTesting",
                        $"Agent '{agentDto.Name}' opened on screen (D455) "
                        + "for examination.");
                }
            };

            // Double-click a saved agent in the Counterpoint Agents lane → load it
            // into its own studio OPENED ON SCREEN (D455), and load
            // that agent's most recent audit output into the piano roll. An agent
            // with no saved audit loads by itself, leaving the piano roll as it is.
            assetExplorerControl.AgentExamineRequested += (s, e) =>
            {
                var agent = e.Agent;

                // The agent's most recent saved audit: matched by the embedded agent
                // id (recent audits) or by the recorded agent name (every audit),
                // newest first — GetAll is already ordered newest-first.
                var record = Services.AssetTestingRegistry.Instance.GetAll().FirstOrDefault(r =>
                    r.Agent?.AgentId == agent.AgentId
                    || string.Equals(r.Composition.AgentName, agent.Name, StringComparison.OrdinalIgnoreCase));

                var studio = BuildContrapuntalStudioWindow();
                if (studio == null) return;
                studio.CornerButtonMode = Dialogs.DialogLiteCornerButtons.MinusClose;

                if (record != null)
                {
                    studio.DialogTitle = $"{agent.Name} · seed {record.Composition.Seed}";
                    studio.LoadAgentForExamination(
                        agent,
                        record.Composition.Seed,
                        record.Composition.CantusFirmusName,
                        record.Composition.CantusFirmusCommissioned);

                    // Its notes into the piano roll — the companion .zycomp when
                    // the record carries one (C50 fourth amendment), the recorded
                    // voices otherwise (no structure tree in an audit record, so
                    // the Navigator is left untouched).
                    var composition = Services.AuditCompositionFileStore.Instance.Recall(
                        record.Composition, record.Name);
                    if (composition != null)
                    {
                        LoadComposedPiece(new Inspector.FirstCompositionResult(
                            composition, null!));
                        if (pianoRollDocument != null)
                            pianoRollDocument.IsActive = true;
                    }

                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                        $"Agent '{agent.Name}' loaded (opened on screen, D455) with its "
                        + $"most recent audit '{record.Name}' in the piano roll.");
                }
                else
                {
                    studio.DialogTitle = agent.Name;
                    studio.LoadAgent(agent);

                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                        $"Agent '{agent.Name}' loaded (opened on screen, D455); it has no "
                        + "saved audit output yet, so the piano roll is unchanged.");
                }

                ShowStudioOnScreen(studio); // D455
            };

            assetExplorerControl.MelodyAssetsDeleted += (s, e) =>
            {
                var vm = pianoRollView?.DataContext as PianoRollViewModel;

                // Scrub each deleted asset's traces independently. The piano-roll
                // match decides only whether the piano-roll workspace is cleared
                // for THIS id — it does NOT gate the Navigator/Studio cleanup,
                // which must run for every deleted id regardless. Previously a
                // missed piano-roll match suppressed the Navigator/Studio scrub
                // entirely; that's the bug this loop shape fixes.
                foreach (var deletedId in e.ResourceNameIds)
                {
                    vm?.ClearWorkspaceForDeletedAsset(deletedId);
                    ClearNavigatorForDeletedAsset(deletedId);
                }
            };
        }

        // ── Composition Initialization: modeless ──
        //
        // The dialog is shown with Show(), not ShowDialog(). Until 2026-12-05 the main
        // window was locked by hand while it stood open (menu bar off, every docked
        // panel dimmed and deaf, the Assets panel woken only for an asset pick). His
        // note of 2026-12-04 on the idiom help page — "This needs to be a modeless
        // dialog" — took the lock away (A9 first amendment): the menus, the Glossary
        // and every panel stay usable beside it. Kept: one such dialog at a time (the
        // routes that would make a second, or open a file under it, bring it forward
        // instead), the main window does not close out from under it, and File ▸ New's
        // Accept asks first when the composition it replaces was changed meanwhile.

        /// <summary>The open Composition Initialization dialog, or null when none is.</summary>
        private CompositionDialog? _openCompositionDialog;

        // True while a file box (Open, Save As) is up, and the file dropped on the
        // roll meanwhile, if any. His way of opening a file is to drag it out of the Open
        // box itself (2026-10-14): the drop closes the box, and the file opens once the
        // box's caller has let go. Until that day the file opened under the box, which
        // stayed standing behind the roll, holding the window. Since D504 (2026-11-14) the
        // box is the house file dialog, not the Windows one.
        private bool _modalFileDialogOpen;
        private string? _droppedWhileFileBoxUp;
        private HouseFileDialog? _openFileBox;

        private bool? ShowFileDialog(HouseFileDialog dialog)
        {
            _modalFileDialogOpen = true;
            _openFileBox = dialog;
            bool? result;
            try { result = dialog.ShowDialog(this); }
            finally
            {
                _modalFileDialogOpen = false;
                _openFileBox = null;
            }

            if (_droppedWhileFileBoxUp is { } dropped)
            {
                _droppedWhileFileBoxUp = null;
                Dispatcher.BeginInvoke(new Action(() => OpenDroppedFile(dropped)),
                    System.Windows.Threading.DispatcherPriority.Background);
            }
            return result;
        }

        /// <summary>Closes the file box now up, as its Cancel does.</summary>
        private void CloseFileBox() => _openFileBox?.CloseAsCancelled();

        /// <summary>
        /// What File ▸ Open offers: a composition file or a MIDI file (his report
        /// 2026-10-14 — a MIDI file picked there was read as a composition and refused
        /// with "'M' is an invalid start of a value").
        /// </summary>
        private const string OpenFileFilter =
            "Compositions and MIDI files (*.zycomp;*.mid;*.midi;*.smf)|*.zycomp;*.mid;*.midi;*.smf|"
            + "Zylafaun Composition (*.zycomp)|*.zycomp|"
            + "MIDI files (*.mid;*.midi;*.smf)|*.mid;*.midi;*.smf|"
            + "All Files (*.*)|*.*";

        /// <summary>
        /// Brings the already-open dialog forward instead of letting a second one be
        /// made, or a file opened under it. Callers check this before constructing a
        /// dialog or opening a file: the menus stay usable while the dialog is open
        /// (A9 first amendment), so every route that would make one is reachable.
        /// </summary>
        internal bool TryActivateOpenCompositionDialog()
        {
            if (_openCompositionDialog == null) return false;

            if (!_openCompositionDialog.IsVisible) _openCompositionDialog.Show();
            _openCompositionDialog.Activate();
            return true;
        }

        /// <summary>
        /// Shows the Composition Initialization dialog modeless, the main window left
        /// usable beside it (A9 first amendment), and runs <paramref name="onAccepted"/>
        /// when it closes by Accept. Cancel and plain closing run nothing.
        /// </summary>
        internal void ShowCompositionDialogModeless(CompositionDialog dlg, Action onAccepted)
        {
            _openCompositionDialog = dlg;
            dlg.Owner = this;

            dlg.Closed += (_, _) =>
            {
                _openCompositionDialog = null;
                if (dlg.WasAccepted) onAccepted();
            };

            // Save and Continue fires after the dialog has closed and onAccepted has
            // run (so the composition is applied and loaded as the current one): write
            // it to a .zycomp file — a file save dialog opens — which keeps it as the
            // current composition and titles the window "Zylafaun — <name>".
            dlg.SaveAndContinueRequested += (_, _) => SaveAsCompositionMenu_Click(this, new RoutedEventArgs());

            dlg.Show();
        }

        /// <summary>
        /// File ▸ New's question before its Accept replaces the loaded composition, the
        /// dialog being modeless (A9 first amendment). Asked only when what is loaded now
        /// holds unsaved work that the "Composition Creation" box at File ▸ New did not
        /// already answer for: the same composition changed since, or another one loaded
        /// meanwhile. True lets Accept go on; false keeps the dialog open.
        /// </summary>
        internal bool ConfirmReplacingCompositionChangedMeanwhile(
            Window owner, Composition? answeredFor, DateTime? answeredForStamp)
        {
            var now = (pianoRollView?.DataContext as PianoRollViewModel)?.Composition;
            if (!CompositionChangedMeanwhile(now, answeredFor, answeredForStamp)) return true;

            var choice = SaveClearConfirmDialog.Show(
                owner,
                message: $"\"{now!.Title}\" was changed while Composition Initialization was open. " +
                         "Close it (save it), or it will be terminated (discarded), before the new " +
                         "composition replaces it. Cancel returns to Composition Initialization.",
                title: "Composition Creation",
                saveLabel: "Save & Close",
                discardLabel: "Terminate");

            return choice switch
            {
                SaveClearChoice.SaveAndClear => TrySaveCompositionForReplacement(),
                SaveClearChoice.ClearWithoutSave => true,
                _ => false,
            };
        }

        /// <summary>
        /// True when <paramref name="now"/> holds unsaved work the File ▸ New box did not
        /// answer for: it is the composition answered for and was changed after the box
        /// (its <see cref="Composition.ModifiedAt"/> moved), or it is another composition.
        /// A composition just loaded from a file holds no unsaved work, so is not asked
        /// about; nor is one saved after its last change.
        /// </summary>
        internal static bool CompositionChangedMeanwhile(
            Composition? now, Composition? answeredFor, DateTime? answeredForStamp)
        {
            if (now == null || !now.HasUnsavedChanges) return false;
            if (!ReferenceEquals(now, answeredFor)) return true;
            return now.ModifiedAt != answeredForStamp;
        }

        /// <summary>
        /// The Assets panel's anchorable as it exists in the CURRENT docking layout.
        /// The x:Name field assetExplorerAnchorable is only the anchorable the XAML
        /// built at startup: restoring a saved layout (LoadDefaultLayout —
        /// Layouts\_last_session.xml on every launch) replaces the whole layout tree
        /// with NEW anchorable objects, leaving that field pointing at a detached
        /// one whose Show()/IsSelected/IsActive change nothing on screen. This was
        /// why Choose… stopped bringing the Assets panel forward: it looked like it
        /// worked only while the saved layout happened to have the Assets tab in
        /// front. Resolve by the panel's content, which the layout restore re-attaches.
        /// </summary>
        private AvalonDock.Layout.LayoutAnchorable LiveAssetsAnchorable() =>
            dockingManager.Layout.Descendents()
                .OfType<AvalonDock.Layout.LayoutAnchorable>()
                .FirstOrDefault(a => ReferenceEquals(a.Content, assetExplorerControl))
            ?? assetExplorerAnchorable;

        /// <summary>
        /// Shows the Assets panel and makes it the selected, active one — same steps
        /// the Inspector's View menu item takes. Called when a choose-an-asset
        /// request begins, so the panel the user must act in is in front of her.
        /// </summary>
        public void BringAssetsPanelForward()
        {
            var anchorable = LiveAssetsAnchorable();
            if (anchorable.IsHidden) anchorable.Show();
            if (anchorable.IsAutoHidden) anchorable.ToggleAutoHide();
            anchorable.IsSelected = true;
            anchorable.IsActive = true;
        }

        private void NewCompositionMenu_Click(object sender, RoutedEventArgs e)
        {
            if (TryActivateOpenCompositionDialog()) return;

            // Single-composition invariant: only one composition exists at a time. If one
            // is already open, the composer must first deal with it — close (save) it, or
            // let it be terminated (discarded) — before a new one replaces it.
            var existingVm = pianoRollView?.DataContext as PianoRollViewModel;
            if (existingVm?.Composition != null)
            {
                var choice = SaveClearConfirmDialog.Show(
                    this,
                    message: "A composition is already open, and only one composition can be worked on " +
                             "at a time. Close the current composition (save it), or it will be terminated " +
                             "(discarded), before creating a new one.",
                    title: "Composition Creation",
                    saveLabel: "Save & Close",
                    discardLabel: "Terminate");

                switch (choice)
                {
                    case SaveClearChoice.Cancel:
                        return;
                    case SaveClearChoice.SaveAndClear:
                        // D496: a save that was cancelled (Save As, or the name-change
                        // question) or failed leaves the open composition in place.
                        if (!TrySaveCompositionForReplacement()) return;
                        break;
                    case SaveClearChoice.ClearWithoutSave:
                        break; // proceed; the current composition is discarded when replaced below
                }
            }

            // The dialog is modeless (A9 first amendment): the composition answered for
            // above stays loaded and can be worked on while the dialog stands open. Its
            // state is marked now, and Accept asks again if it was changed since.
            var answeredFor = existingVm?.Composition;
            var answeredForStamp = answeredFor?.ModifiedAt;

            var dlg = new CompositionDialog();
            dlg.BeforeAccept = () => ConfirmReplacingCompositionChangedMeanwhile(dlg, answeredFor, answeredForStamp);
            ShowCompositionDialogModeless(dlg, () =>
            {
                var vm = pianoRollView.DataContext as PianoRollViewModel;
                if (vm == null) return;

                var init = dlg.BuildInitData();

                // Create fresh composition with initial measure count
                var comp = new Composition(surfaceChannelCount: init.SurfaceChannelCount, initialMeasureCount: Math.Max(1, init.MeasureCount));

                // A new composition takes the velocity ceiling named in the Audio /
                // SoundFont settings as its starting value, and carries its own from
                // then on — changing the setting later never reaches it (D136 first
                // amendment).
                try
                {
                    comp.VelocityCeiling = new Services.Settings.SharedSettingsStore().Load().NewCompositionVelocityCeiling;
                }
                catch { /* a settings file that cannot be read leaves the model default */ }

                // Persist composition-level attributes for rehydration (no file save/restore yet)
                comp.Attributes.Clear();
                foreach (var a in dlg.GetAttributes())
                    comp.Attributes.Add(a);

                // The three idiom IDs (α, β, γ) the dialog collected, with their names,
                // idioms, styles, weights and attributes. Before 2026-08-12 nothing
                // carried them out of the dialog and they were discarded here.
                comp.Idioms.CopyFrom(dlg.IdiomSet);

                // Persist init data into the composition so the dialog can be
                // restored reliably on reopen. No channel blueprint travels with
                // it (D168): channels are defined in the sketch window and
                // materialize by instantiation.
                comp.ApplyInitData(init);

                // Seed blackboard constraints representing initial defaults (future changes will append events instead)
                if (comp.TotalDuration > 0)
                {
                    _board.ClearAll();
                    _board.SetComposition(comp);

                    if (init.MeterSpecified)
                        _board.PublishConstraint(new Constraint("Meter", new Span(0, (ulong)comp.TotalDuration), new { init.BeatsPerBar, init.BeatUnit }, Provenance.Generated("system")));

                    _board.PublishConstraint(new Constraint("Tempo", new Span(0, (ulong)comp.TotalDuration), new { Bpm = init.InitialTempo }, Provenance.Generated("system")));
                    _board.PublishConstraint(new Constraint("Key", new Span(0, (ulong)comp.TotalDuration), new { Name = init.KeyDisplay }, Provenance.Generated("system")));

                    // Push initial "realize composition" goal onto blackboard stack (triggers goal-driven construction)
                    var span = new Span(0, (ulong)comp.TotalDuration);
                    var initialGoal = new Goal(
                        TargetAbstractionId: _compositionRoot.Id,
                        Action: "Construct",
                        DomainSpan: span,
                        Priority: GoalPriority.Normal,
                        Args: System.Collections.Immutable.ImmutableDictionary<string, object?>.Empty,
                        TreeId: _compositionRoot.TreeId,
                        Dimension: _compositionRoot.Dimension,
                        SheafId: comp.RootSheaf.Id); // Link primary goal to root sheaf

                    // Register root sheaf and composition root abstraction with blackboard
                    _board.RegisterSheaf(comp.RootSheaf);
                    _board.RegisterAbstraction(_compositionRoot);

                    // Push goal - this will add root sheaf to composition tree
                    _board.EnqueueGoal(initialGoal);

                    // Execute composition root directly (synchronous execution, not scheduled)
                    var result = _compositionRoot.Construct(_board, span, _cts.Token);

                    System.Diagnostics.Debug.WriteLine($"Composition construction: {(result.Success ? "Success" : $"Deferred/Failed: {result.Message}")}");
                }

                _loadedCompositionIsViewOnly = false;
                // Composition creation has begun: its Sketch opens, empty (D425).
                _compositionBegunHere = comp;
                vm.Composition = comp;
                pianoRollView.LoadComposition(comp);

                // Make transport available immediately if the document is active/selected.
                SyncPianoRollTransport();

                // Pass composition to Deep Structure control if it exists
                if (deepStructureControl != null)
                {
                    deepStructureControl.Composition = comp;
                }

                // Initialization complete: the Sketch comes to the front on its own (D436).
                // The Sketch tab was enabled when vm.Composition changed above, so this
                // selection is not handed back to the Piano Roll. The file save box that
                // Save and Continue asks for opens after this callback returns.
                ShowSketchTab();
            });
        }

        // Reopens the Composition Initialization dialog on the CURRENTLY LOADED
        // composition. NO MENU ITEM CALLS THIS as of 2026-08-03: File ▸ Edit
        // Composition was removed at the user's order, and it was the last menu item
        // that opened this dialog. The method is kept whole so a menu item can be
        // attached to it again wherever he decides it belongs — see ISS-091. The
        // Navigator opens the same dialog from a double-click on the root node,
        // through its own code.
        private void CompositionPropertiesMenu_Click(object sender, RoutedEventArgs e)
        {
            if (TryActivateOpenCompositionDialog()) return;

            var vm = pianoRollView?.DataContext as PianoRollViewModel;
            var comp = vm?.Composition;
            if (comp == null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("No composition is loaded. Create or open one first.",
                    "Composition Properties", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new CompositionDialog();
            dlg.LoadFromComposition(comp);

            // The dialog's Accept() writes title/creator/tempo/ppq/attributes back
            // into the loaded composition itself. Here we also apply any structural
            // (channel/meter) edits via ApplyInitData, mirroring the Navigator path.
            ShowCompositionDialogModeless(dlg, () =>
            {
                // A window opened on an existing composition is FROZEN (D76): nothing
                // it shows can have been edited, so there is nothing to apply. Skipping
                // the structural apply is not an optimization — ApplyInitData rebuilds
                // the channel table and empties the measure list whenever it is handed
                // a blueprint, and this path always hands it one, so applying would
                // destroy the score in order to write back values identical to those
                // already there.
                if (!dlg.IsInitializationFrozen)
                {
                    var init = dlg.BuildInitData();

                    // Preserve attributes across ApplyInitData, which may rebuild internal
                    // structures; always reapply (even empty) so the rebuild can't clobber them.
                    var attrs = dlg.GetAttributes().ToList();

                    comp.ApplyInitData(init);

                    comp.Attributes.Clear();
                    foreach (var a in attrs) comp.Attributes.Add(a);

                    // The three idiom IDs as the dialog leaves them, the same handoff the
                    // new-composition path above makes.
                    comp.Idioms.CopyFrom(dlg.IdiomSet);
                }

                // Reflect the edited title in the window caption and refresh the views.
                Title = Services.Infrastructure.BuildIdentity.WindowTitleFor(comp.Title);
                pianoRollView.LoadComposition(comp);
                SyncPianoRollTransport();
                deepStructureControl?.Refresh(preserveCamera: true);
            });
        }

        // ── Dropped files (D355, his order 2026-10-11) ──────────────────────────

        /// <summary>
        /// D355: a MIDI file dropped on the piano roll opens in it. When the roll already
        /// holds content, a box asks first whether to save or discard that content, and
        /// Cancel leaves everything as it was; a save that is cancelled or fails also
        /// leaves everything as it was. A composition file dropped there opens the same
        /// way. Called by the roll's Drop handler, after the drag has let go, and with a box
        /// title of its own for a file handed over by a later copy (D510).
        /// </summary>
        internal void OpenDroppedFile(string path, string boxTitle = "Open dropped file")
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            // Dropped out of a Windows file box: close the box, and open once it has
            // gone (ShowFileDialog), not under it.
            if (_modalFileDialogOpen)
            {
                _droppedWhileFileBoxUp = path;
                CloseFileBox();
                return;
            }
            string name = System.IO.Path.GetFileName(path);
            bool isMidi = Services.Midi.MidiFileImporter.IsMidiPath(path);
            bool isComposition = string.Equals(System.IO.Path.GetExtension(path),
                CompositionFileService.FileExtension, StringComparison.OrdinalIgnoreCase);
            if (!isMidi && !isComposition)
            {
                MessageBoxLite.Show(
                    $"\"{name}\" is neither a MIDI file (.mid) nor a Zylafaun composition ({CompositionFileService.FileExtension}).",
                    boxTitle, this);
                return;
            }
            if (TryActivateOpenCompositionDialog()) return;

            var existing = (pianoRollView?.DataContext as PianoRollViewModel)?.Composition;
            if (existing != null && CompositionHasContent(existing))
            {
                var choice = SaveClearConfirmDialog.Show(
                    this,
                    message: (existing.HasUnsavedChanges
                                 ? $"The piano roll holds \"{existing.Title}\", with changes not yet saved to a file."
                                 : $"The piano roll holds \"{existing.Title}\".") +
                             $"\n\nSave it, or discard it, before \"{name}\" opens in its place.",
                    title: boxTitle,
                    saveLabel: "Save, then open",
                    discardLabel: "Discard, then open",
                    saveToolTip: "Writes the current composition to its file first; asks where if it has none.",
                    discardToolTip: "Lets the current composition go. It is not written anywhere.",
                    cancelToolTip: "Leaves the current composition as it is. Nothing opens.");
                switch (choice)
                {
                    case SaveClearChoice.Cancel:
                        return;
                    case SaveClearChoice.SaveAndClear:
                        if (!TrySaveCompositionForReplacement()) return;
                        break;
                }
            }

            try
            {
                if (isComposition)
                {
                    var (comp, _) = CompositionFileService.Load(path);
                    InstallComposition(comp, path);
                    return;
                }

                InstallMidiFile(path);
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(this, boxTitle, ex);
            }
        }

        /// <summary>
        /// Reads a MIDI file and makes it the open composition, with no file of its own
        /// (D355), so that Save asks where. File ▸ Open and a dropped file both come here.
        /// Before the piece opens, two windows come first: every voice, for the user to name
        /// and to give its instrument and the key the instrument is in (D411, D412 first
        /// amendment); then, when there are any, the voices whose own track named keys other
        /// than the file's, with the keys chosen there placed (D403 second amendment).
        /// </summary>
        private void InstallMidiFile(string path)
        {
            var result = Services.Midi.MidiFileImporter.Import(path);
            var keyLines = new List<string>();

            // D411 and D412's first amendment: the user names every voice and gives it its
            // instrument and the key the instrument is in. D411 third amendment: one box, its
            // text both the voice's name and the instrument's name.
            var voices = result.Voices;
            var renamed = new Dictionary<int, string>();
            if (voices.Count > 0)
            {
                // A test copy (D417) never waits on a window: the voices keep their names from
                // the file, as when the window is cancelled.
                var entries = App.IsTestCopy ? null : ImportedVoicesDialog.Show(this, voices, System.IO.Path.GetFileName(path));
                if (entries != null)
                    for (int i = 0; i < voices.Count; i++)
                    {
                        var voice = voices[i];
                        string entered = entries[i].Instrument?.Trim() ?? string.Empty;
                        string voiceName = voice.Name;
                        if (entered.Length > 0 && entered != voice.Name
                            && Services.Midi.MidiFileImporter.RenameVoice(result.Composition, voice.ChannelIndex, entered))
                        {
                            renamed[voice.ChannelIndex] = entered;
                            voiceName = entered;
                            keyLines.Add($"MIDI voice: MIDI channel {voice.MidiChannel}, \"{voice.Name}\", named \"{entered}\" by the user.");
                        }
                        Services.Midi.MidiFileImporter.SetVoiceInstrument(result.Composition, voice.ChannelIndex,
                            entered, entries[i].KeyLetter, entries[i].KeyAlteration);
                        if (result.Composition.GetChannelMetadata(voice.ChannelIndex)?.Instrument is VoiceInstrument instrument)
                            keyLines.Add($"MIDI instrument: \"{voiceName}\" " +
                                (instrument.Name.Length > 0 && instrument.Name != voiceName ? $"is \"{instrument.Name}\", " : "") +
                                $"in {instrument.KeyName}" +
                                (voice.KeyFromName is VoiceInstrument read
                                    ? (read.KeyLetter == instrument.KeyLetter && read.KeyAlteration == instrument.KeyAlteration
                                        ? ", as its track's name says."
                                        : $", chosen by the user; its track's name says {read.KeyName}.")
                                    : ", chosen by the user."));
                        else if (voice.KeyFromName is VoiceInstrument unused && !unused.SoundsAsWritten)
                            keyLines.Add($"MIDI instrument: \"{voiceName}\" given none by the user; its track's name says {unused.KeyName}.");
                    }
            }

            if (result.KeyChoices.Count > 0)
            {
                var keyChoices = result.KeyChoices
                    .Select(c => renamed.TryGetValue(c.ChannelIndex, out var n) ? c with { VoiceName = n } : c)
                    .ToList();
                var picks = ImportedKeyChoiceDialog.Show(this, result.Composition, keyChoices);
                for (int i = 0; i < keyChoices.Count; i++)
                {
                    var choice = keyChoices[i];
                    bool useFileKeys = picks != null ? picks[i] : choice.FileKeysApplied;
                    if (useFileKeys != choice.FileKeysApplied)
                        Services.Midi.MidiFileImporter.ApplyKeyChoice(result.Composition, choice, useFileKeys);
                    var keys = useFileKeys ? choice.FileKeys : choice.TrackKeys;
                    keyLines.Add(
                        $"MIDI key: \"{choice.VoiceName}\" given {(useFileKeys ? "the file's keys" : "its track's keys")} " +
                        $"({Services.Midi.MidiFileImporter.DescribeKeys(result.Composition, keys)})" +
                        (useFileKeys == choice.FileKeysApplied ? ", as the import chose" : ", chosen by the user") +
                        $"; notes fitting its track's keys {choice.NotesFittingTrackKeys} of {choice.NoteCount}, " +
                        $"the file's keys {choice.NotesFittingFileKeys} of {choice.NoteCount}.");
                }
            }
            InstallComposition(result.Composition, filePath: null);
            NoteRecentFile(path);
            try { TraceLogger.LogInspectorEvent("PianoRoll", "MIDI file opened: " + result.Summary); } catch { }
            foreach (var line in keyLines)
                try { TraceLogger.LogInspectorEvent("PianoRoll", line); } catch { }
            var vm = pianoRollView?.DataContext as PianoRollViewModel;
            if (vm != null) vm.StatusText = result.Summary;
        }

        /// <summary>
        /// "Content" for D355's question: any note or chord on any channel, or changes
        /// not yet saved to a file. An empty new composition is replaced without asking.
        /// </summary>
        private static bool CompositionHasContent(Composition comp)
        {
            if (comp.HasUnsavedChanges) return true;
            foreach (var measure in comp.Measures)
                foreach (var evt in measure.GetAllEvents())
                    if (evt is ZyNote or ZyChord or ZyAMNote) return true;
            return false;
        }

        /// <summary>
        /// Saves the open composition for the sake of replacing it (D355): to its file,
        /// or through Save As when it has none. False when there is nothing to save, the
        /// composition is view-only (a dead end's partial piece, his ruling 2026-08-30
        /// "2b"), the Save As was cancelled, or the write failed — the caller then leaves
        /// everything as it was.
        /// </summary>
        private bool TrySaveCompositionForReplacement()
        {
            var comp = (pianoRollView?.DataContext as PianoRollViewModel)?.Composition;
            if (comp == null) return false;
            if (_loadedCompositionIsViewOnly)
            {
                MessageBoxLite.Show(
                    "This is the incomplete piece of a search dead end, shown for examination only."
                    + " It cannot be saved: regenerating its seed reproduces the failure, not this partial state.",
                    "Save", this);
                return false;
            }
            string? path = _currentFilePath;
            if (string.IsNullOrEmpty(path))
            {
                var dlg = new HouseFileDialog(HouseFileDialogKind.Save)
                {
                    Filter = CompositionFileService.FileFilter,
                    DefaultExt = CompositionFileService.FileExtension,
                    FileName = comp.Title,
                    Title = "Save Composition As"
                };
                if (ShowFileDialog(dlg) != true) return false;
                path = dlg.FileName;
                _currentFilePath = path;
                return SaveToFile(comp, path);
            }
            // D496: a title changed since the last save asks before the old file is written.
            return SaveToCurrentFileAsking(comp);
        }

        /// <summary>
        /// Makes <paramref name="comp"/> the open composition: the one sequence File ▸ Open
        /// and a dropped file (D355) both go through — the board, the roll's view model and
        /// surface, the transport, the deep-structure control, the asset explorer and the
        /// title. <paramref name="filePath"/> is the file it came from, or null for one
        /// that has no file yet (a MIDI import), so that Save asks where.
        /// </summary>
        private void InstallComposition(Composition comp, string? filePath)
        {
            var vm = pianoRollView?.DataContext as PianoRollViewModel;
            if (vm == null) return;
            // Timed and reported (his report 2026-10-11 that a dropped symphony movement
            // took "forever"): the install itself, then the moment the screen has settled,
            // with the number of full lane draws the load caused and their cost.
            var installClock = System.Diagnostics.Stopwatch.StartNew();
            int lanesDrawnBefore = Controls.NoteChannelLane.RenderCount;
            long laneDrawMsBefore = Controls.NoteChannelLane.RenderMilliseconds;

            // A composition saved before it was ever titled reads its file's name (D446),
            // before any view is given it; it stays saved, the file still holding
            // "Untitled" until the next save writes the name.
            comp.NameFromFileIfUntitled(filePath, markChanged: false);

            // D589 second amendment: a key the Sketch holds and the score lacks goes into the
            // score, then the Sketch's members read their keys from the score.
            try
            {
                var (written, _, said) = Services.Editing.SketchKeyMirror.Reconcile(comp);
                if (written > 0)
                    TraceLogger.LogInspectorEvent("Sketch", $"Key signatures the Sketch held and the score lacked were written into the score: {written} staff bar(s).");
                foreach (var line in said) TraceLogger.LogInspectorEvent("Sketch", line);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Sketch", "Reconciling the Sketch's keys with the score failed: " + ex.Message);
            }

            // D487 fifth amendment: the same for the time signatures and tempos; over music, or over
            // a time signature or tempo the score was given, the score stands.
            try
            {
                foreach (var line in Services.Editing.SketchTimeTempoMirror.Reconcile(comp, Services.MeterRegistry.Instance.GetAllMeters()).Said)
                    TraceLogger.LogInspectorEvent("Sketch", line);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Sketch", "Reconciling the Sketch's time signatures and tempos with the score failed: " + ex.Message);
            }

            // D599 first amendment: the Sketch's levels read their styles from the score.
            try { Services.Editing.SketchStyleMirror.FromScore(comp); }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Sketch", "Reading the Sketch's styles from the score failed: " + ex.Message);
            }

            _currentFilePath = filePath;
            _board.ClearAll();
            _board.SetComposition(comp);

            _loadedCompositionIsViewOnly = false;
            vm.Composition = comp;
            pianoRollView!.LoadComposition(comp);
            SyncPianoRollTransport();

            if (deepStructureControl != null)
                deepStructureControl.Composition = comp;

            assetExplorerControl.RefreshCompositionAssets();

            Title = Services.Infrastructure.BuildIdentity.WindowTitleFor(comp.Title);

            NoteRecentFile(filePath);

            // The timeline is always shown (D464, his words 2026-11-07): a composition
            // whose sketch holds members opens on the Sketch tab, resting at its root level,
            // the composition undivided (D464 first amendment), and the Navigator shows the
            // sketch's tree as it did while the sketch was built — the deep-structure control was
            // handed the bare composition above, after the sketch had shown its tree. A
            // composition with an empty sketch (a MIDI import, a piece of notes) keeps the
            // Piano Roll in front.
            if (comp.SketchForm?.Members.Count > 0)
            {
                ShowSketchTab();
                Dispatcher.BeginInvoke(new Action(() => sketchView?.ShowTreeInNavigatorAgain()),
                    System.Windows.Threading.DispatcherPriority.Loaded);
            }
            // D503: a composition whose file holds its generative tree shows it in the
            // Navigator, growing from the root (the sketch's tree keeps its place where
            // the composition has a sketch).
            else if (comp.GenerativeTree is { } generativeTree)
            {
                ShowDeepStructure(
                    new Models.CompositionFormTreeRoot(
                        string.IsNullOrWhiteSpace(comp.Title) ? "Composition" : comp.Title, generativeTree),
                    activatePane: false);
            }

            long installMs = installClock.ElapsedMilliseconds;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    TraceLogger.LogInspectorEvent("PianoRoll",
                        $"Composition installed: {installMs} ms to install, screen settled after {installClock.ElapsedMilliseconds} ms " +
                        $"({Controls.NoteChannelLane.RenderCount - lanesDrawnBefore} lane draws, " +
                        $"{Controls.NoteChannelLane.RenderMilliseconds - laneDrawMsBefore} ms drawing).");
                }
                catch { }
            }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        private void OpenCompositionMenu_Click(object sender, RoutedEventArgs e)
        {
            // While Composition Initialization is open nothing is opened under it, as
            // File ▸ New and a dropped file already refuse (2026-11-19).
            if (TryActivateOpenCompositionDialog()) return;

            var dlg = new HouseFileDialog(HouseFileDialogKind.Open)
            {
                Filter = OpenFileFilter,
                DefaultExt = CompositionFileService.FileExtension,
                Title = "Open Composition"
            };

            if (ShowFileDialog(dlg) != true) return;

            OpenCompositionOrMidiFile(dlg.FileName);
        }

        /// <summary>File ▸ Open's work once a file is named, shared with Open Recent
        /// (D426).</summary>
        private void OpenCompositionOrMidiFile(string path)
        {
            try
            {
                // D430: the indicator names the file while it is read and laid out; the
                // entry ends before any error message is shown.
                using var opening = Services.Infrastructure.LongRunningWork.Begin($"Opening {Path.GetFileName(path)}");

                // A MIDI file goes in the way a dropped one does (D355). As before, File ▸
                // Open does not ask about the composition already open; the drop does.
                if (Services.Midi.MidiFileImporter.IsMidiPath(path))
                {
                    InstallMidiFile(path);
                    return;
                }
                var (comp, fileDto) = CompositionFileService.Load(path);
                InstallComposition(comp, path);
                // D482 fourth amendment: a composition saved with its layout puts it back.
                ApplyCompositionLayout(fileDto.WindowLayout);
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to open composition:\n{ex.Message}", "Open Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ── File ▸ Open Recent (D426, his order 2026-11-02) ──────────────────────────
        // The files last opened or saved, most recent first (RecentFilesStore). A pick
        // opens the file as File ▸ Open does. A test copy (D417) reads the list but never
        // writes it.

        private void FileMenu_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource, sender)) return;
            RebuildOpenRecentMenu();
        }

        private void RebuildOpenRecentMenu()
        {
            openRecentMenuItem.Items.Clear();
            var paths = Services.RecentFilesStore.Instance.Load();
            for (int i = 0; i < paths.Count; i++)
            {
                // Numbered 1 to 9, then 0, each its key; an underscore in a file name is
                // doubled so the menu shows it rather than taking it as a key mark.
                string number = i < 9 ? $"_{i + 1}" : "1_0";
                var entry = new System.Windows.Controls.MenuItem
                {
                    Header = $"{number}  {Path.GetFileName(paths[i]).Replace("_", "__")}",
                    ToolTip = paths[i],
                    Tag = paths[i]
                };
                entry.Click += OpenRecentEntry_Click;
                openRecentMenuItem.Items.Add(entry);
            }
            if (paths.Count > 0)
            {
                openRecentMenuItem.Items.Add(new System.Windows.Controls.Separator());
                var clear = new System.Windows.Controls.MenuItem { Header = "_Clear Recent List" };
                clear.Click += (_, __) => Services.RecentFilesStore.Instance.Clear();
                openRecentMenuItem.Items.Add(clear);
            }
            openRecentMenuItem.IsEnabled = paths.Count > 0;
        }

        private void OpenRecentEntry_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as System.Windows.Controls.MenuItem)?.Tag is not string path) return;
            if (TryActivateOpenCompositionDialog()) return;
            if (!File.Exists(path))
            {
                if (!App.IsTestCopy) Services.RecentFilesStore.Instance.Remove(path);
                MessageBoxLite.Show(
                    $"\"{Path.GetFileName(path)}\" can no longer be found at\n{path}\n\nIt has been taken off the recent list.",
                    "Open Recent", this);
                return;
            }
            OpenCompositionOrMidiFile(path);
        }

        /// <summary>Puts a file just opened or saved at the top of File ▸ Open Recent.</summary>
        private static void NoteRecentFile(string? path)
        {
            if (App.IsTestCopy || string.IsNullOrWhiteSpace(path)) return;
            Services.RecentFilesStore.Instance.Add(path);
        }

        /// <summary>
        /// D478 (his ruling 2026-11-09): the piano roll's Save button, in Composition or
        /// Performance mode, saves the composition the roll shows exactly as File ▸ Save
        /// does; with Shift it is Save As.
        /// </summary>
        internal void SaveCompositionFromPianoRoll(bool saveAs)
        {
            if (saveAs) SaveAsCompositionMenu_Click(this, new RoutedEventArgs());
            else SaveCompositionMenu_Click(this, new RoutedEventArgs());
        }

        private void SaveCompositionMenu_Click(object sender, RoutedEventArgs e)
        {
            // His ruling of 2026-08-30 ("2b"): the incomplete piece a dead end
            // handed over is view-only - its seed regenerates the FAILURE, not
            // this partial state, so a saved copy could never be reproduced.
            if (_loadedCompositionIsViewOnly)
            {
                Zylafaun.Views.Dialogs.MessageBoxLite.Show(
                    "This is the incomplete piece of a search dead end, shown for"
                    + " examination only. It cannot be saved: regenerating its seed"
                    + " reproduces the failure, not this partial state.",
                    "Save", this);
                return;
            }
            var vm = pianoRollView?.DataContext as PianoRollViewModel;
            if (vm?.Composition == null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("No composition to save.", "Save", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (string.IsNullOrEmpty(_currentFilePath))
            {
                SaveAsCompositionMenu_Click(sender, e);
                return;
            }

            SaveToCurrentFileAsking(vm.Composition);
        }

        /// <summary>
        /// Saves the composition to the file it came from — unless its title (the piano roll's
        /// Name box) has been changed since it was loaded or last saved. Then, by ruling D496
        /// (2026-11-13), it asks: save a NEW file under the typed name in the same folder (the
        /// old file stays as it was), RENAME the file to the typed name (the new file is written,
        /// then the old one is deleted and taken off Open Recent), or Cancel (nothing is saved,
        /// the box keeps the typed name). A file of the typed name already in the folder is
        /// replaced only after a second question. When the file already bears the typed name
        /// there is nothing to ask and the piece is saved to it. True when the piece was saved.
        /// </summary>
        private bool SaveToCurrentFileAsking(Composition comp)
        {
            string current = _currentFilePath!;
            string typed = (comp.Title ?? string.Empty).Trim();
            string saved = comp.SavedTitle ?? Path.GetFileNameWithoutExtension(current);
            if (!Services.Editing.SaveNameChange.MustAsk(typed, saved))
                return SaveToFile(comp, current);

            string? problem = Services.Editing.SaveNameChange.FileNameProblem(typed);
            if (problem != null)
            {
                MessageBoxLite.Show(problem, "Save", this);
                return false;
            }

            string target = Services.Editing.SaveNameChange.TargetPath(current, typed);
            if (Services.Editing.SaveNameChange.SamePath(target, current))
                return SaveToFile(comp, current);

            int choice = MessageBoxLite.ShowChoices(
                Services.Editing.SaveNameChange.Question(saved, typed, "file"),
                "Save", this,
                Services.Editing.SaveNameChange.Choices(saved, typed, "file"));
            if (choice < 0) return false;
            bool rename = choice == Services.Editing.SaveNameChange.Rename;

            if (File.Exists(target)
                && MessageBoxLite.ShowChoices(
                       Services.Editing.SaveNameChange.ReplaceQuestion(typed, "file"),
                       "Save", this,
                       new[] { Services.Editing.SaveNameChange.ReplaceChoice(typed) },
                       mode: MessageBoxLiteMode.DeletionWarning) != 0)
            {
                return false;
            }

            _currentFilePath = target;
            if (!SaveToFile(comp, target))
            {
                _currentFilePath = current;
                return false;
            }
            TraceLogger.LogInspectorEvent("Save",
                rename ? $"Composition file renamed: '{current}' -> '{target}'."
                       : $"Composition saved as a new file '{target}'; '{current}' left as it was.");

            if (rename)
            {
                try
                {
                    File.Delete(current);
                    if (!App.IsTestCopy) Services.RecentFilesStore.Instance.Remove(current);
                }
                catch (Exception ex)
                {
                    MessageBoxLite.Show(
                        $"The piece was saved as “{Path.GetFileName(target)}”, but the old file "
                        + $"“{Path.GetFileName(current)}” could not be removed: {ex.Message}",
                        "Save", this);
                }
            }
            return true;
        }

        private void SaveAsCompositionMenu_Click(object sender, RoutedEventArgs e)
        {
            // His ruling of 2026-08-30 ("2b"): the incomplete piece a dead end
            // handed over is view-only - its seed regenerates the FAILURE, not
            // this partial state, so a saved copy could never be reproduced.
            if (_loadedCompositionIsViewOnly)
            {
                Zylafaun.Views.Dialogs.MessageBoxLite.Show(
                    "This is the incomplete piece of a search dead end, shown for"
                    + " examination only. It cannot be saved: regenerating its seed"
                    + " reproduces the failure, not this partial state.",
                    "Save", this);
                return;
            }
            var vm = pianoRollView?.DataContext as PianoRollViewModel;
            if (vm?.Composition == null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("No composition to save.", "Save As", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new HouseFileDialog(HouseFileDialogKind.Save)
            {
                Filter = CompositionFileService.FileFilter,
                DefaultExt = CompositionFileService.FileExtension,
                FileName = vm.Composition.Title,
                Title = "Save Composition As"
            };

            if (ShowFileDialog(dlg) != true) return;

            // A composition never given a title takes the name the file is given here
            // (D446): Save and Continue's save box is where a new composition is named.
            vm.Composition.NameFromFileIfUntitled(dlg.FileName, markChanged: true);

            _currentFilePath = dlg.FileName;
            SaveToFile(vm.Composition, _currentFilePath);
        }

        private bool SaveToFile(Composition comp, string filePath)
        {
            try
            {
                // D440 third amendment (his order 2026-11-05): the bar where the music ends is
                // rest-filled to its bar line, and the empty bars after it go unless Settings
                // keeps them — done in memory first, so the screen and the file agree.
                bool keepTrailingBars = false;
                try { keepTrailingBars = new Services.Settings.SharedSettingsStore().Load().KeepEmptyBarsAfterLastNoteOnSave; }
                catch { }
                Services.Editing.CompositionEndTidy.Outcome tidy = pianoRollView != null
                    ? pianoRollView.TidyCompositionEndForSave(comp, keepTrailingBars)
                    : Services.Editing.CompositionEndTidy.Apply(comp, keepTrailingBars);

                // D482 fourth amendment: with Windows ▸ Save Layout With Composition ticked, the
                // window layout, the Blackboard's place in it, goes into the file too.
                CompositionFileService.Save(comp, filePath, comp.Resources,
                    windowLayout: LayoutForCompositionSave());
                if ((tidy.ChangedAnything || tidy.KeptBecause != null)
                    && pianoRollView?.DataContext is PianoRollViewModel tidyVm)
                {
                    tidyVm.StatusText = DescribeEndTidy(tidy);
                }
                // What is in memory and what is on disk now agree, so the
                // unsaved-changes flag stands down (his order 2026-08-30). This
                // is the one chokepoint both Save and Save As pass through.
                comp.MarkSaved();
                Title = Services.Infrastructure.BuildIdentity.WindowTitleFor(comp.Title);
                NoteRecentFile(filePath);
                return true;
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to save composition:\n{ex.Message}", "Save Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        /// <summary>The status line after a save tidied the end of the piece (D440 third amendment).</summary>
        private static string DescribeEndTidy(Services.Editing.CompositionEndTidy.Outcome tidy)
        {
            var parts = new List<string>();
            if (tidy.RestsWritten > 0)
                parts.Add($"bar {tidy.LastBar} filled with rests to its bar line");
            if (tidy.BarsRemoved > 0)
                parts.Add($"{tidy.BarsRemoved} empty bar{(tidy.BarsRemoved == 1 ? "" : "s")} after it removed");
            if (tidy.KeptBecause != null)
                parts.Add($"bars after the music kept: {tidy.KeptBecause}");
            return "Saved. " + string.Join("; ", parts) + "."
                + (tidy.Undoable ? " Ctrl+Z undoes the tidy." : "");
        }

        private void ExitMenu_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void OpenModalGenerator_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var vm = pianoRollView?.DataContext as PianoRollViewModel;
                var composition = vm?.Composition;

                bool created = DiatonicModalMonophonyStudioWindow.Instance == null;
                _modalChantStudioWindow = DiatonicModalMonophonyStudioWindow.ShowOrActivate(this, composition, _playbackEngine.Player);

                if (created)
                {
                    _modalChantStudioWindow.AssetSaved += (_, __) => assetExplorerControl.RefreshCompositionAssets();
                    _modalChantStudioWindow.Closed += (_, __) => _modalChantStudioWindow = null;
                    _modalChantStudioWindow.ContentReset += (_, __) =>
                    {
                        var prVm = pianoRollView?.DataContext as PianoRollViewModel;
                        prVm?.ClearWorkspaceContent();
                        // Reset/Clear discards unsaved structural edits, so drop the highlight.
                        pianoRollView?.SetStudioEditsUnsaved(false);
                    };
                    _modalChantStudioWindow.TimelineWordRegenerateRequested += wordId =>
                    {
                        var studio = DiatonicModalMonophonyStudioWindow.Instance;
                        if (studio == null) return;
                        if (!studio.RegenerateWordsById([wordId], GetActiveRegenerateTarget())) return;
                        ReloadActiveAssetAfterRegenerate(studio);
                        RefreshDisplayedChantTree();
                        pianoRollView?.SetStudioEditsUnsaved(true);
                        SetWordSyncStatus("Word regenerated from timeline editor.");
                    };
                    // Drive the red unsaved-changes highlight on the piano-roll Save button
                    // from the studio's structural-edit (delete / regenerate) dirty state.
                    _modalChantStudioWindow.StructuralDirtyChanged += dirty =>
                        pianoRollView?.SetStudioEditsUnsaved(dirty);
                }
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to open Diatonic Modal Monophony Studio:\n\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenByzantineChantStudio_Click(object sender, RoutedEventArgs e)
        {
            try { OpenByzantineChantStudio(); }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to open Byzantine Chant Studio:\n\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Opens the Byzantine chant studio (D580), or brings the open one forward, on the
        /// shared player; null where the formula library is not on this machine. The main menu
        /// and the opening of a saved Byzantine chant both come here.
        /// </summary>
        public ByzantineChantStudioWindow? OpenByzantineChantStudio()
        {
            bool created = ByzantineChantStudioWindow.Instance == null;
            var vm = pianoRollView?.DataContext as PianoRollViewModel;
            var studio = ByzantineChantStudioWindow.ShowOrActivate(this, vm?.Composition, _playbackEngine.Player,
                restoreTuning: () => (pianoRollView?.DataContext as PianoRollViewModel)?.SoundInTuningOfWhatIsShown());
            if (created && studio != null)
                studio.AssetSaved += (_, _) => assetExplorerControl.RefreshCompositionAssets();
            return studio;
        }

        /// <summary>
        /// Asset Creation &gt; Musica Semina &gt; the four kinds (his order
        /// 2026-08-04). ROWS opens the 12 Tone Row Studio, ruled 2026-08-07
        /// (D113 second amendment): a tone row is a semen musicum, so the
        /// studio that makes one is reached through the kind it makes, and the
        /// separate top-level "12 Tone Studio" entry is gone. The other three
        /// have no creation surface yet — there is none for a motif, an idée
        /// fixe or a leitmotif — so each records the click in the Inspector log
        /// and does nothing else until he says what it should reach. Recorded
        /// in LOOSE_ENDS.
        /// </summary>
        private void NewSententiaMotif_Click(object sender, RoutedEventArgs e)
            => LogSententiaNotWired("Motifs");

        private void NewSententiaRow_Click(object sender, RoutedEventArgs e)
            => OpenTwelveToneRowStudio();

        private void NewSententiaIdeeFixe_Click(object sender, RoutedEventArgs e)
            => LogSententiaNotWired("Idée Fixe");

        private void NewSententiaLeitmotif_Click(object sender, RoutedEventArgs e)
            => LogSententiaNotWired("Leitmotifs");

        private static void LogSententiaNotWired(string kind)
            => Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "Assets", $"Musica Semina > {kind}: no creation surface is connected to this item yet.");

        /// <summary>
        /// The window's shared synthesizer — the one the 12 Tone Row Studio and
        /// the modal chant studio are already handed. Published so a tab hosted
        /// INSIDE this window can audition notes on a click without owning a
        /// synthesizer of its own (the Motivic Row Studio tab's click-to-play,
        /// D132): a second SoundfontPlayer would load the soundfont again and
        /// hold its own audio device.
        /// </summary>
        public Services.SoundfontPlayer SharedSoundfontPlayer => _playbackEngine.Player;

        /// <summary>
        /// Opens the 12 Tone Row Studio (or brings the open one forward) and
        /// returns it. Reached from Asset Creation &gt; Musica Semina &gt;
        /// Rows, and from the Motivic Row Studio tab's Edit Row button, which
        /// opens the studio to hand it a saved row (D113).
        /// </summary>
        public Dialogs.TwelveToneRowDialog OpenTwelveToneRowStudio()
        {
            if (_twelveToneRowDialog is { IsLoaded: true })
            {
                _twelveToneRowDialog.Activate();
                return _twelveToneRowDialog;
            }

            _twelveToneRowDialog = new Dialogs.TwelveToneRowDialog(_playbackEngine.Player) { Owner = this };
            _twelveToneRowDialog.Closed += (_, __) => _twelveToneRowDialog = null;
            _twelveToneRowDialog.Show();
            return _twelveToneRowDialog;
        }


        private void NewMeter_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new MeterAccentDialog
                {
                    Owner = this
                };

                if (dialog.ShowDialog() == true && dialog.Result != null)
                {
                    assetExplorerControl.RefreshSystemAssets();
                }
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to create meter:\n\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void NewRhythm_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                RhythmStudioWindow.ShowOrActivate(this);
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to open Rhythm Studio:\n\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// The composition open in the piano roll, or null when none is loaded. The
        /// Palette Creation Studio reads it through this for a Local palette (D252),
        /// whether opened from the Asset Creation menu or from the Assets panel.
        /// </summary>
        internal Composition? OpenComposition =>
            (pianoRollView?.DataContext as PianoRollViewModel)?.Composition;

        // Asset Creation ▸ Palettes: the Palette Creation Studio (ruling D252). It
        // authors a palette into either tree, so it is handed the live composition —
        // a Local palette is saved into that composition and a local attribute is
        // resolved in it.
        private void NewPalette_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var studio = new Dialogs.PaletteCreationStudioDialog
                {
                    Owner = this,
                    CompositionProvider = () => OpenComposition,
                };
                studio.Show();
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to open the Palette Creation Studio:\n\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Asset Creation ▸ Harmonic Analyzers ▸ Sans Context: open the Harmonic
        // Analyzer Studio in create mode (no asset loaded — Default values + the
        // seed chord, per D20's opened-cleared rule). Saved analyzers reopen for
        // editing from the Assets panel's Harmonic Analyzers lane instead.
        private void OpenHarmonicAnalyzerSansContext_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var studio = new Dialogs.HarmonicAnalyzerStudioWindow { Owner = this };
                studio.ShowDialog();
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to open Harmonic Analyzer Studio:\n\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Tools ▸ Harmonic Flow Analysis (moved from Asset Creation ▸ Harmonic Analyzers
        // by the D424 first amendment, 2026-11-02): the C91 window —
        // the harmonic-flow curves of the composition now in the piano roll, modeless so
        // the plot can stand beside the roll while he scans it. Single-instance
        // (his word 2026-09-07): a live window showing the SAME composition is
        // restored and raised; one bound to a composition no longer in the roll
        // is replaced (the type's single-instance rule closes it).
        private void OpenHarmonicCogency_Click(object sender, RoutedEventArgs e)
        {
            var composition = (pianoRollView?.DataContext as PianoRollViewModel)?.Composition;
            if (composition == null)
            {
                Dialogs.NotificationWindow.Show(
                    "No composition is loaded in the piano roll, so there is nothing to measure. "
                    + "Open or compose one first.",
                    owner: this);
                return;
            }

            var existing = Dialogs.DialogLiteWindow.LiveSingleInstance<Dialogs.HarmonicCogencyWindow>();
            if (existing != null && ReferenceEquals(existing.MeasuredComposition, composition))
            {
                Dialogs.MinimizedDialogManager.TryRestore(existing);
                existing.Activate();
                return;
            }

            var window = new Dialogs.HarmonicCogencyWindow(composition) { Owner = this };
            window.AttachRollSync(pianoRollView);
            window.Show();
        }

        /// <summary>
        /// Builds a Counterpoint Agent Studio window with the common wiring the app
        /// needs — owner, live blackboard, composition provider, the compose→piano
        /// roll hook, and the L/S "reveal agents lane" hook. The caller owns the
        /// window's lifetime, but only one studio exists at a time (D212 amendment):
        /// the window is single-instance.
        ///
        /// <para>Returns NULL when a studio is already open (or parked in the piano
        /// roll's right-side lane) and the user answers Cancel to the dialog that
        /// asks what to do with it — D212 second amendment. Every caller must check
        /// for null and do nothing in that case.</para>
        /// </summary>
        private ContrapuntalStylesWindow? BuildContrapuntalStudioWindow()
        {
            // D212 second amendment (2026-08-21): a second studio no longer closes the
            // first one silently. The user is asked, and may save the open studio's
            // agent into the Counterpoint Agent library before it closes.
            var openStudio = Dialogs.DialogLiteWindow.LiveSingleInstance<ContrapuntalStylesWindow>();
            if (openStudio != null && openStudio.HoldsNoAgent)
            {
                // D212 third amendment (2026-11-11): an EMPTY open studio — no agent
                // name, no texture — is no clash. His words: "the system should infer
                // that being ... opened from an empty agent means load, not clash." It
                // is closed without a question and the asset loads in the new studio.
                openStudio.Close();
            }
            else if (openStudio != null)
            {
                var choice = Dialogs.SaveClearConfirmDialog.Show(
                    this,
                    message:
                        "A Counterpoint Agent Studio is already open, or parked in the piano roll's "
                        + "right-side lane. Only one studio exists at a time, so opening another one "
                        + "closes it.",
                    title: "A Counterpoint Agent Studio is already open",
                    saveLabel: "Save & Close",
                    discardLabel: "Close",
                    saveToolTip: "Saves the open studio's agent, then closes that studio.",
                    discardToolTip: "Closes the open studio without saving its agent.",
                    cancelToolTip: "Opens nothing; the open studio stays as it is.");

                if (choice == Dialogs.SaveClearChoice.Cancel)
                    return null;

                if (choice == Dialogs.SaveClearChoice.SaveAndClear
                    && !openStudio.SaveAgentToLibrary())
                {
                    // The open studio cannot be saved as it stands — no agent name, or
                    // no textures on its timeline. Nothing is closed and nothing is
                    // opened; the Inspector log carries which of the two it was.
                    Dialogs.NotificationWindow.Show(
                        "The open Counterpoint Agent Studio could not be saved: its agent needs a "
                        + "name in the Agent name box, and its texture timeline needs at least one "
                        + "texture.\n\nNothing was closed and no new studio was opened.",
                        owner: this);
                    return null;
                }

                openStudio.Close();
            }

            var window = new ContrapuntalStylesWindow
            {
                Owner = this,
                // Deployments run on the app's live board so the goal audit
                // trail shows in the Blackboard inspector.
                Blackboard = _board,
                // The Idiom dimension lists the live composition's weighted
                // idiom foundations; pulled fresh on each drawer open.
                CompositionProvider = () =>
                    (pianoRollView?.DataContext as PianoRollViewModel)?.Composition,
                // C126 Apply to Span: the composition the roll shows, outside Asset mode —
                // the EditSpan belongs to what the roll shows (D480).
                SpanScoreProvider = () =>
                    pianoRollView?.DataContext is PianoRollViewModel vm && !vm.IsAssetMode
                        ? vm.Composition
                        : null,
            };
            window.PieceComposed += (sender, result) =>
            {
                LoadComposedPiece(result, sender as Window);
            };
            // C126 fifth amendment: amanuensis over a span stood its working piece in the
            // roll (view-only); the work has ended, so the roll takes his score back.
            window.ScoreRestoreRequested += (_, score) =>
            {
                if (pianoRollView?.DataContext is not PianoRollViewModel vm
                    || ReferenceEquals(vm.Composition, score))
                    return;
                if (_standingStop is { IsDecided: false } standing)
                    standing.Decide(Controls.HotSpotChoice.Stop);
                pianoRollView.EnsureDefaultTempoCurve(score);
                _loadedCompositionIsViewOnly = false;
                vm.SetOwningGeneratorWindow(null);
                vm.Composition = score;
                pianoRollView.LoadComposition(score);
                SyncPianoRollTransport();
                if (deepStructureControl != null)
                    deepStructureControl.Composition = score;
            };
            // C126: the agent wrote new channels over the span; show them, unless the roll
            // has moved on to other material while the search ran.
            window.ScoreWrittenOverSpan += (_, written) =>
            {
                if (pianoRollView?.DataContext is PianoRollViewModel vm
                    && ReferenceEquals(vm.Composition, written))
                {
                    // The composition is the same object, so the roll's lanes were built
                    // for the channels it had before; the viewed channel set is read again
                    // so the new voices' channels are shown (his report 2026-11-12: the
                    // message named four new channels and the roll showed none).
                    vm.NotifyChannelSetsEdited();
                    pianoRollView.LoadComposition(written);
                    // The agent put its mode on every staff at the span's start: the marker
                    // listeners, the Sketch among them (D589 second amendment), are told.
                    try { vm.NotifyMarkersChanged(); } catch { }
                }
            };
            // D592 third amendment: a style's Mode attribute was changed at the Apply box; the
            // Sketch takes it into the states its Ctrl+Z and its Cancel start from.
            window.StylesModeChanged += (_, changed) =>
            {
                if (pianoRollView?.DataContext is PianoRollViewModel vm && ReferenceEquals(vm.Composition, changed))
                    try { vm.NotifyMarkersChanged(); } catch { }
            };
            // The hot-spot advisor (counterpoint thread, RULINGS C118, 2026-11-06): a
            // dead-ended Audit's stop is shown in the Notation tab, opened on the
            // incomplete piece the Studio has just loaded into the roll.
            window.HotSpotStopRequested += (_, stop) => ShowHotSpotInNotation(stop);
            // L/S locus buttons: bring the Asset Explorer pane forward with
            // its Counterpoint Agents lane expanded.
            window.AgentsFolderRequested += (_, _) =>
            {
                try
                {
                    // Through LiveAssetsAnchorable, not the x:Name field —
                    // the field is stale after a layout restore (see there).
                    BringAssetsPanelForward();
                    assetExplorerControl?.RevealCounterpointAgents();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"AgentsFolderRequested: {ex.Message}");
                }
            };
            // D212 fourth amendment (his order 2026-11-11): the studio's Clear button.
            window.ClearRequested += (_, _) => ClearContrapuntalStudio(window);
            return window;
        }

        /// <summary>
        /// The Studio's Clear button (D212 fourth amendment): the studio is closed and a fresh,
        /// empty one opened where it stood, with the plan settings back at their defaults. The
        /// Studio has already asked (D212 fifth amendment: Save &amp; Clear, Clear or Cancel)
        /// before it raises the request; the library and the piano roll are not touched.
        /// </summary>
        private void ClearContrapuntalStudio(ContrapuntalStylesWindow studio)
        {
            try
            {
                double left = studio.Left, top = studio.Top;
                studio.Close();
                Services.Generators.Counterpoint.CounterpointPlanSettings.Current =
                    Services.Generators.Counterpoint.CounterpointPlanSettings.Values.NewAgentStart;
                var fresh = BuildContrapuntalStudioWindow();
                if (fresh == null) return;
                _contrapuntalStylesWindow = fresh;
                fresh.Closed += (_, _) =>
                {
                    if (ReferenceEquals(_contrapuntalStylesWindow, fresh)) _contrapuntalStylesWindow = null;
                };
                fresh.WindowStartupLocation = WindowStartupLocation.Manual;
                fresh.Left = left;
                fresh.Top = top;
                fresh.Show();
                fresh.Activate();
                TraceLogger.LogInspectorEvent("CounterpointAgents", "Studio cleared: a fresh, empty studio stands in its place.");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents", $"Clear failed: {ex.Message}");
            }
        }

        /// <summary>
        /// D480 second amendment (his order 2026-11-10): an agent chosen from the piano roll's
        /// cursor lane, Apply agent ▸ …, applied over the EditSpan. D212 sixth amendment (his
        /// words 2026-11-12: "agents shouldn't be applied from the agent. They're applied by
        /// right-clicking the span in the piano roll. The Agent Studio is for creating
        /// agents"): the counterpoint agent is a SAVED agent picked in the Apply box
        /// (<see cref="Dialogs.ApplyCounterpointAgentDialog"/>: the agent, the seed, where the
        /// soggetti come from). The Studio need not be open and what it holds is not read.
        /// The run's code still stands in the Studio's class (amanuensis over a span shares
        /// the Audit's loop there): an open Studio hosts it; with none open, one is built,
        /// never shown, and closed when the run ends.
        /// <para>Ruling C172 (2026-12-05, his "The Apply counterpoint agent should remain
        /// visible"): the box does not block this window and stays open after Apply, so that
        /// another seed or agent is one press. Its Apply button calls
        /// <see cref="RunCounterpointAgentFromBoxAsync"/>. One box exists at a time: asking for
        /// it again closes the open one and opens a new one for the span as it now stands.</para>
        /// </summary>
        private void ApplyAgentToSpan(Zylafaun.Models.Spans.SpanAgent agent, bool thePiecesOwnAgent = false)
        {
            try
            {
                switch (agent)
                {
                    case Zylafaun.Models.Spans.SpanAgent.Counterpoint:
                    {
                        if (_applyCounterpointAgentBox is { } open)
                        {
                            if (open.IsRunning)
                            {
                                open.Activate();
                                return;
                            }
                            open.Close();
                        }
                        // D560 (his "1", 2026-12-04): the box lists the staves of the score the
                        // roll shows, one list for each voice the agent generates.
                        var shown = CompositionShownInTheRoll();
                        var marked = Services.Composing.CounterpointAgentApplication.SpanOf(
                            Zylafaun.Models.Spans.MarkedSpans.EditSpan, out _);
                        var box = new Dialogs.ApplyCounterpointAgentDialog(shown, marked, TrySaveCompositionForReplacement)
                        {
                            Owner = this,
                            ShownScore = CompositionShownInTheRoll,
                            Run = RunCounterpointAgentFromBoxAsync,
                        };
                        box.Closed += (_, _) =>
                        {
                            if (ReferenceEquals(_applyCounterpointAgentBox, box)) _applyCounterpointAgentBox = null;
                        };
                        _applyCounterpointAgentBox = box;
                        if (thePiecesOwnAgent) box.ChooseThePiecesOwnAgent();
                        NearInvocationPlacement.Apply(box);
                        box.Show();
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents", $"Apply agent failed: {ex.Message}");
            }
        }

        /// <summary>C172: the Apply box now open (it does not block this window), or null.</summary>
        private Dialogs.ApplyCounterpointAgentDialog? _applyCounterpointAgentBox;

        /// <summary>The composition the piano roll shows, outside Asset mode; else null.</summary>
        private Composition? CompositionShownInTheRoll()
            => pianoRollView?.DataContext is PianoRollViewModel rollVm && !rollVm.IsAssetMode
                ? rollVm.Composition : null;

        /// <summary>
        /// C172: the run behind the Apply box's Apply button: the box's choices applied over
        /// the edit span, on the open Studio or on one built for the run, never shown, and
        /// closed when the run ends. The answer is what was generated into the score, or
        /// null when nothing was.
        /// </summary>
        private async System.Threading.Tasks.Task<Services.Composing.CounterpointAgentApplication.Outcome?>
            RunCounterpointAgentFromBoxAsync(Dialogs.ApplyCounterpointAgentDialog box)
        {
            ContrapuntalStylesWindow? builtForTheRun = null;
            try
            {
                if (box.Agent is null) return null;
                var shown = box.Score;
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Apply agent ▸ Counterpoint agent: '{box.Agent.Name}', seed {box.Seed}, soggetti from "
                    + (box.SoggettoAsset is { } m ? $"the melody asset '{m.ResourceNameId}'." : "the span's own melody.")
                    + (box.VoiceStaves is { } staves
                        ? " Staves: " + string.Join(", ", staves.Select(v =>
                            $"{v.Voice.Name} on '{shown?.GetChannelMetadata(v.Channel)?.Name ?? $"Channel {v.Channel}"}'")) + "."
                        : ""));

                var host = Dialogs.DialogLiteWindow.LiveSingleInstance<ContrapuntalStylesWindow>();
                if (host == null)
                {
                    host = builtForTheRun = BuildContrapuntalStudioWindow();
                    if (host == null) return null;
                }
                return await host.ApplyAgentOverSpanAsync(
                    box.Agent, box.Seed, box.SoggettoAsset, box.VoiceStaves, box.BlockOpeningAnswers);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents", $"Apply agent failed: {ex.Message}");
                return null;
            }
            finally
            {
                // The Studio built only to host this run was never shown; it goes with the run.
                if (builtForTheRun is { IsVisible: false })
                    try { builtForTheRun.Close(); } catch { }
            }
        }

        private void OpenContrapuntalStyles_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_contrapuntalStylesWindow == null)
                {
                    // Null when a studio was already open and the user cancelled the
                    // dialog asking what to do with it (D212 second amendment).
                    var built = BuildContrapuntalStudioWindow();
                    if (built == null) return;
                    _contrapuntalStylesWindow = built;
                    _contrapuntalStylesWindow.Closed += (_, _) => _contrapuntalStylesWindow = null;
                }

                if (!_contrapuntalStylesWindow.IsVisible)
                {
                    _contrapuntalStylesWindow.Show();
                }
                else
                {
                    _contrapuntalStylesWindow.Activate();
                }
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to open Contrapuntal Styles:\n\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>Asset Creation ▸ Drone and Early Organum (ruling C218): opens the window, or
        /// brings the open one forward. A piece composed there takes the place of the one in the piano
        /// roll, whose unsaved changes are asked about first; the window's own last piece, not
        /// changed since, is replaced without a question. The piece has no file yet, so Save asks where.</summary>
        private void OpenDroneAndOrganum_Click(object sender, RoutedEventArgs e)
        {
            if (DialogLiteWindow.LiveSingleInstance<DroneAndOrganumWindow>() is { } open)
            {
                if (!MinimizedDialogManager.TryRestore(open)) open.Activate();
                return;
            }

            var window = new DroneAndOrganumWindow { Owner = this, Blackboard = _board };
            (window.MayReplaceThePiece, var composed) = ReplacingThePiece(window);
            window.PieceComposed += composed;
            window.Show();
        }

        /// <summary>Asset Creation ▸ Lully's Style (ruling D608): opens the window, or brings the open one
        /// forward. Its dances take the place of the piece in the piano roll as those of Drone and Early
        /// Organum do.</summary>
        private void OpenLullyStyle_Click(object sender, RoutedEventArgs e)
        {
            if (DialogLiteWindow.LiveSingleInstance<LullyStyleWindow>() is { } open)
            {
                if (!MinimizedDialogManager.TryRestore(open)) open.Activate();
                return;
            }

            var window = new LullyStyleWindow { Owner = this };
            (window.MayReplaceThePiece, var composed) = ReplacingThePiece(window);
            window.PieceComposed += composed;
            window.Show();
        }

        /// <summary>What a window that composes whole pieces is given: the question asked before a piece
        /// replaces the one in the piano roll, and what puts the new piece there.</summary>
        private (Func<bool> MayReplace, EventHandler<Inspector.FirstCompositionResult> Composed) ReplacingThePiece(DialogLiteWindow window)
        {
            Composition? lastPiece = null;
            DateTime? lastPieceStamp = null;
            bool MayReplace()
            {
                var now = (pianoRollView?.DataContext as PianoRollViewModel)?.Composition;
                if (now is null || !CompositionHasContent(now) || !CompositionChangedMeanwhile(now, lastPiece, lastPieceStamp)) return true;
                return SaveClearConfirmDialog.Show(
                    window,
                    message: $"The piano roll holds \"{now.Title}\", with changes not yet saved to a file."
                        + "\n\nSave it, or discard it, before the new piece takes its place.",
                    title: window.DialogTitle,
                    saveLabel: "Save, then compose",
                    discardLabel: "Discard, then compose",
                    saveToolTip: "Writes the current composition to its file first; asks where if it has none.",
                    discardToolTip: "Lets the current composition go. It is not written anywhere.",
                    cancelToolTip: "Leaves the current composition as it is. Nothing is composed.") switch
                {
                    SaveClearChoice.SaveAndClear => TrySaveCompositionForReplacement(),
                    SaveClearChoice.ClearWithoutSave => true,
                    _ => false,
                };
            }
            void Composed(object? sender, Inspector.FirstCompositionResult result)
            {
                _currentFilePath = null;
                LoadComposedPiece(result);
                Title = Services.Infrastructure.BuildIdentity.WindowTitleFor(result.Composition.Title);
                (lastPiece, lastPieceStamp) = (result.Composition, result.Composition.ModifiedAt);
            }
            return (MayReplace, Composed);
        }

        /// <summary>View ▸ Sketch: brings the Sketch tab forward, opening it again at the far
        /// left of the tab row when it was closed (D416). Greyed while the Sketch is
        /// unavailable (D425).</summary>
        private void ViewSketch_Click(object sender, RoutedEventArgs e) => ShowSketchTab();

        /// <summary>Brings the Sketch tab forward when the Sketch is available: View ▸ Sketch,
        /// and the completion of File ▸ New's Composition Initialization (D436). The tab is
        /// selected, not given the keyboard.</summary>
        private void ShowSketchTab()
        {
            if (!IsSketchAvailable()) return;
            EnsureSketchDocument();
            var doc = FindSketchDocument();
            if (doc != null)
            {
                doc.IsSelected = true;
            }
        }

        private void ViewPianoRoll_Click(object sender, RoutedEventArgs e)
        {
            var doc = FindLayoutDocumentByTitle("Piano Roll");
            if (doc != null)
            {
                doc.IsSelected = true;
            }
        }

        private void ViewAssets_Click(object sender, RoutedEventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("ViewAssets_Click: Starting");

            // Ensure DockingManager is loaded
            if (_dockingManager == null)
            {
                System.Diagnostics.Debug.WriteLine("ViewAssets_Click: DockingManager is null, finding it...");
                _dockingManager = FindVisualChild<AvalonDock.DockingManager>(this);
                System.Diagnostics.Debug.WriteLine($"ViewAssets_Click: DockingManager found = {_dockingManager != null}");
            }

            if (_dockingManager == null)
            {
                System.Diagnostics.Debug.WriteLine("ViewAssets_Click: ERROR - DockingManager not found!");
                return;
            }

            // Try to find the Assets anchorable in all possible locations
            AvalonDock.Layout.LayoutAnchorable? anchorable = null;

            // First try the layout tree
            anchorable = FindLayoutAnchorableByTitle("Assets");
            System.Diagnostics.Debug.WriteLine($"ViewAssets_Click: Found in layout tree = {anchorable != null}");

            // If not found in tree, check if it's in the hidden elements
            if (anchorable == null && _dockingManager.Layout != null)
            {
                System.Diagnostics.Debug.WriteLine("ViewAssets_Click: Searching in HiddenAnchorables...");
                var hidden = _dockingManager.Layout.Hidden;
                if (hidden != null)
                {
                    foreach (var hiddenItem in hidden)
                    {
                        System.Diagnostics.Debug.WriteLine($"  Hidden: {hiddenItem.Title}");
                        if (hiddenItem.Title == "Assets")
                        {
                            anchorable = hiddenItem;
                            break;
                        }
                    }
                }
            }

            if (anchorable != null)
            {
                System.Diagnostics.Debug.WriteLine($"ViewAssets_Click: IsHidden={anchorable.IsHidden}, IsAutoHidden={anchorable.IsAutoHidden}, IsVisible={anchorable.IsVisible}");

                // Handle all possible hidden states
                if (anchorable.IsHidden)
                {
                    System.Diagnostics.Debug.WriteLine("ViewAssets_Click: Calling Show()");
                    anchorable.Show();
                }
                if (anchorable.IsAutoHidden)
                {
                    System.Diagnostics.Debug.WriteLine("ViewAssets_Click: Toggling AutoHide");
                    anchorable.ToggleAutoHide();
                }

                System.Diagnostics.Debug.WriteLine("ViewAssets_Click: Setting IsSelected and IsActive");
                anchorable.IsSelected = true;
                anchorable.IsActive = true;
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("ViewAssets_Click: ERROR - anchorable not found anywhere!");
            }
        }

        private void ViewInspector_Click(object sender, RoutedEventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("ViewInspector_Click: Starting");

            // Ensure DockingManager is loaded
            if (_dockingManager == null)
            {
                System.Diagnostics.Debug.WriteLine("ViewInspector_Click: DockingManager is null, finding it...");
                _dockingManager = FindVisualChild<AvalonDock.DockingManager>(this);
                System.Diagnostics.Debug.WriteLine($"ViewInspector_Click: DockingManager found = {_dockingManager != null}");
            }

            if (_dockingManager == null)
            {
                System.Diagnostics.Debug.WriteLine("ViewInspector_Click: ERROR - DockingManager not found!");
                return;
            }

            // Try to find the Inspector anchorable in all possible locations
            AvalonDock.Layout.LayoutAnchorable? anchorable = null;

            // First try the layout tree
            anchorable = FindLayoutAnchorableByTitle("Inspector");
            System.Diagnostics.Debug.WriteLine($"ViewInspector_Click: Found in layout tree = {anchorable != null}");

            // If not found in tree, check if it's in the hidden elements
            if (anchorable == null && _dockingManager.Layout != null)
            {
                System.Diagnostics.Debug.WriteLine("ViewInspector_Click: Searching in HiddenAnchorables...");
                var hidden = _dockingManager.Layout.Hidden;
                if (hidden != null)
                {
                    foreach (var hiddenItem in hidden)
                    {
                        System.Diagnostics.Debug.WriteLine($"  Hidden: {hiddenItem.Title}");
                        if (hiddenItem.Title == "Inspector")
                        {
                            anchorable = hiddenItem;
                            break;
                        }
                    }
                }
            }

            if (anchorable != null)
            {
                System.Diagnostics.Debug.WriteLine($"ViewInspector_Click: IsHidden={anchorable.IsHidden}, IsAutoHidden={anchorable.IsAutoHidden}, IsVisible={anchorable.IsVisible}");

                // Handle all possible hidden states
                if (anchorable.IsHidden)
                {
                    System.Diagnostics.Debug.WriteLine("ViewInspector_Click: Calling Show()");
                    anchorable.Show();
                }
                if (anchorable.IsAutoHidden)
                {
                    System.Diagnostics.Debug.WriteLine("ViewInspector_Click: Toggling AutoHide");
                    anchorable.ToggleAutoHide();
                }

                System.Diagnostics.Debug.WriteLine("ViewInspector_Click: Setting IsSelected and IsActive");
                anchorable.IsSelected = true;
                anchorable.IsActive = true;
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("ViewInspector_Click: ERROR - anchorable not found anywhere!");
            }
        }

        private void ViewDeepStructure_Click(object sender, RoutedEventArgs e)
        {
            if (_dockingManager == null)
                _dockingManager = FindVisualChild<AvalonDock.DockingManager>(this);
            if (_dockingManager == null)
                return;

            var anchorable = FindLayoutAnchorableByTitle("Navigator");
            if (anchorable != null)
            {
                if (anchorable.IsHidden) anchorable.Show();
                if (anchorable.IsAutoHidden) anchorable.ToggleAutoHide();
                anchorable.IsSelected = true;
                anchorable.IsActive = true;

                // Pass the current composition to the DeepStructureControl
                if (deepStructureControl != null)
                {
                    var vm = pianoRollView?.DataContext as PianoRollViewModel;
                    if (vm?.Composition != null)
                    {
                        deepStructureControl.Composition = vm.Composition;
                    }
                }

                // Resize host to half the Piano Roll width
                if (pianoRollView != null && pianoRollView.ActualWidth > 0)
                {
                    double half = pianoRollView.ActualWidth / 2.0;
                    if (anchorable.Parent is AvalonDock.Layout.LayoutAnchorablePane pane && pane.Parent is AvalonDock.Layout.LayoutPanel panel)
                    {
                        // Set panel's desired size hint; exact behavior depends on layout orientation
                        panel.DockWidth = new GridLength(half, GridUnitType.Pixel);
                    }
                }
            }
        }

        /// <summary>
        /// Shows the Deep Structure panel and loads the given tree root into it.
        /// If a different tree is already displayed, it is pushed onto the stack
        /// so it can be restored later via <see cref="HideDeepStructure"/>.
        /// Called from the Diatonic Modal Monophony Studio to display timeline structure
        /// in the embedded navigator without opening a separate window.
        /// </summary>
        // The last CHANT tree root pushed into the Navigator this session.
        // This is what keeps the piano roll's tree toggle alive after the
        // Diatonic Modal Monophony Studio window closes: the studio nulls its singleton and
        // pops its tree on close, but the piano-roll notes still reference the
        // chant's WordNodes, so this cached root remains the correct (and only)
        // resolution target for the toggle's ShowActiveChantTreeForSelection.
        // Cleared in exactly two places — the piano-roll workspace Clear (the
        // notes referencing this tree are gone, and the toggle resets OFF with
        // it) and deletion of the bound asset. Do NOT clear it on an ordinary
        // studio-window close; surviving that close is its entire purpose.
        private ChantTimelineTreeRoot? _lastShownChantTreeRoot;

        /// <summary>
        /// Lights, on the Navigator, the place a surface says it is standing:
        /// <paramref name="current"/> takes the primary (yellow) highlight and
        /// everything in <paramref name="path"/> the secondary one. Pass null
        /// for <paramref name="current"/> to light nothing.
        /// <para>
        /// Does NOTHING unless the Navigator is showing <paramref name="treeRoot"/>
        /// itself — a surface may only light its OWN tree, so a sketch click
        /// cannot disturb a chant tree the user has brought forward. The camera
        /// is left where it is: this reports a position, it does not ask to
        /// look at one.
        /// </para>
        /// <para>
        /// Added 2026-08-02 for the sketch ("as I go through the sketch, going
        /// through different divisions and down into sections, the
        /// corresponding sheave nodes on the tree should highlight"), and
        /// written for any surface with a tree in the Navigator, not for the
        /// sketch alone.
        /// </para>
        /// </summary>
        public void HighlightNavigatorPosition(
            INavigableTreeRoot treeRoot,
            DeepStructureNode? current,
            IEnumerable<DeepStructureNode>? path = null)
        {
            if (deepStructureControl == null) return;
            if (treeRoot == null || !deepStructureControl.IsShowingTree(treeRoot)) return;

            deepStructureControl.SetSecondarySourceHighlight(path);
            if (current != null) deepStructureControl.SelectNode(current, moveCamera: false);
            else deepStructureControl.ClearSelection();
        }

        public void ShowDeepStructure(INavigableTreeRoot treeRoot, bool activatePane = true)
        {
            // Capture every chant tree that reaches the Navigator — from the
            // studio's Lane/Tree button, the auto-open machinery, and the
            // piano-roll toggle alike — so the toggle keeps working after the
            // studio window closes (see _lastShownChantTreeRoot).
            if (treeRoot is ChantTimelineTreeRoot chantRoot)
                _lastShownChantTreeRoot = chantRoot;

            if (_dockingManager == null)
                _dockingManager = FindVisualChild<AvalonDock.DockingManager>(this);
            if (_dockingManager == null)
                return;

            var anchorable = FindLayoutAnchorableByTitle("Navigator");
            if (anchorable != null)
            {
                if (anchorable.IsHidden) anchorable.Show();
                if (anchorable.IsAutoHidden) anchorable.ToggleAutoHide();
                // activatePane is false for piano-roll-driven HIGHLIGHT syncs: marking the
                // anchorable IsSelected/IsActive makes AvalonDock move keyboard focus into
                // the Navigator pane, which yanks the arrow keys away from the piano roll
                // mid-scrub (ISS-066). Explicit user actions (Lane/Tree button, LinkToTree
                // toggle) still pass activatePane: true so the pane comes forward as before.
                if (activatePane)
                {
                    anchorable.IsSelected = true;
                    anchorable.IsActive = true;
                }

                if (deepStructureControl != null)
                {
                    if (deepStructureControl.IsShowingTree(treeRoot))
                    {
                        // Already showing this tree — refresh content in place but
                        // KEEP the user's current camera. Re-fitting here would
                        // re-center the whole tree, which on playback start reads
                        // as the camera jumping. (First-time shows go through
                        // PushAndShow below, which does frame the new tree.)
                        deepStructureControl.Refresh(preserveCamera: true);
                    }
                    else
                    {
                        deepStructureControl.PushAndShow(treeRoot);
                    }
                }
            }
        }

        /// <summary>
        /// Removes the specified tree from the navigator and restores the
        /// previously displayed tree from the stack.
        /// </summary>
        public void HideDeepStructure(INavigableTreeRoot treeRoot)
        {
            if (deepStructureControl == null) return;

            if (deepStructureControl.IsShowingTree(treeRoot))
            {
                deepStructureControl.PopAndRestore();
            }
        }

        /// <summary>
        /// True when the Navigator panel is genuinely visible to the user AND is
        /// currently displaying the given tree. Lets a caller's open/close toggle
        /// distinguish "already on screen" from a stale cached root left behind by
        /// the studio's auto-open machinery (which sets the cached root even when the
        /// panel is hidden or showing a different tree) — so the toggle reliably
        /// shows the chant instead of hiding nothing.
        /// </summary>
        public bool IsDeepStructureVisible(INavigableTreeRoot treeRoot)
        {
            if (deepStructureControl == null || !deepStructureControl.IsShowingTree(treeRoot))
                return false;
            if (_dockingManager == null)
                _dockingManager = FindVisualChild<AvalonDock.DockingManager>(this);
            var anchorable = FindLayoutAnchorableByTitle("Navigator");
            return anchorable != null && !anchorable.IsHidden && !anchorable.IsAutoHidden;
        }

        /// <summary>
        /// Closes every modeless editor window that is a view of the asset shown
        /// in the piano roll / Navigator. Called when the Clear button empties the
        /// workspace so no editor is left bound to content that has been cleared.
        /// Scoped deliberately to asset-view dialog types — generic auxiliary
        /// windows (Help, Transport, mixers, settings) are left untouched. Modal
        /// property dialogs are not included: they cannot be open while the Clear
        /// button is clicked.
        /// </summary>
        private void CloseOpenAssetViews()
        {
            try
            {
                var assetViews = Application.Current?.Windows.OfType<Window>()
                    .Where(w => w is Dialogs.WordEditorDialog
                             or EventPropertiesDialog
                             or Dialogs.PhrasePropertiesDialog
                             or Dialogs.ChantSuitePropertiesDialog)
                    .ToList();
                if (assetViews == null) return;
                foreach (var view in assetViews)
                {
                    try { view.Close(); } catch { }
                }
            }
            catch { }
        }

        private void ClearNavigatorForDeletedAsset(string resourceNameId)
        {
            var studio = DiatonicModalMonophonyStudioWindow.Instance;
            if (studio == null) return;

            // The studio is "bound" to the deleted asset if EITHER:
            //   - it most recently saved/exported that asset (LastGeneratedAssetId), or
            //   - it most recently loaded that asset's recipe (CurrentRecipeAssetId).
            // The latter catches the "opened-for-edit" case the original guard
            // missed: ApplyRecipe(MelodyAsset) sets CurrentRecipeAssetId so a
            // deletion of the opened asset can close this session even when
            // nothing has been saved yet.
            bool matchesSaved   = string.Equals(studio.LastGeneratedAssetId,   resourceNameId, StringComparison.Ordinal);
            bool matchesLoaded  = string.Equals(studio.CurrentRecipeAssetId,   resourceNameId, StringComparison.Ordinal);
            if (!matchesSaved && !matchesLoaded)
                return;

            // No user prompt here. The pre-delete gate lives in
            // AssetExplorer.DeleteSelection, where the user has already been
            // warned that closing the studio would lose in-progress edits and
            // explicitly chose to proceed. A second prompt at this point would
            // be redundant; declining it would leave the studio in a phantom
            // state (bound to an asset that no longer exists in the registry),
            // which is the broken state we're specifically avoiding.

            // If the studio is parked in the MinimizedDialogsLane, restore it
            // through the manager BEFORE closing so the lane removes its entry
            // and doesn't retain a reference to a closed window.
            if (MinimizedDialogManager.IsMinimized(studio))
            {
                MinimizedDialogManager.Restore(studio);
            }

            // Close() triggers OnClosing → ChantFormControl.ReleaseNavigatorTree
            // → MainWindow.HideDeepStructure with the studio's stored tree-root
            // reference, which is what actually pops the tree from the
            // Navigator's stack and clears the 3D scene's per-node maps. An
            // explicit HideDeepStructure call here would be a no-op (it would
            // pass a freshly-constructed wrapper that fails the ReferenceEquals
            // check in DeepStructureControl.IsShowingTree), so we rely on
            // Close() to drive the full cleanup chain.
            //
            // Also drop the piano-roll toggle's fallback tree: its content
            // belonged to the deleted asset's session. This is the ONLY place
            // the fallback is cleared — an ordinary studio close must leave it
            // alive (see _lastShownChantTreeRoot).
            _lastShownChantTreeRoot = null;
            try { studio.Close(); } catch { }
        }

        /// <summary>
        /// Selects a node in the Navigator by depth and ordinal index.
        /// Called from the structural timeline when a node is selected.
        /// Uses ordinal index so duplicate-named siblings are correctly distinguished.
        /// </summary>
        public void SelectNavigatorNode(int depth, int ordinalIndex)
        {
            deepStructureControl?.SelectNodeByIndex(depth, ordinalIndex);
        }

        /// <summary>
        /// Safe selection sync by direct node ID.
        /// </summary>
        public void SelectNavigatorNodeById(string nodeId)
        {
            deepStructureControl?.SelectNodeById(nodeId);
        }

        /// <summary>
        /// Safe selection sync by direct node ID plus schematic entry index.
        /// Used by piano-roll note selection/playback to highlight the source word
        /// in the Navigator. The word editor remains user-opened by double-click.
        /// </summary>
        public void SelectNavigatorNodeByProgenitorLink(ProgenitorLink progenitorLink)
        {
            if (string.IsNullOrEmpty(progenitorLink.SourceWordId))
                return;

            deepStructureControl?.SelectNodeById(
                progenitorLink.SourceWordId,
                progenitorLink.EntryIndex,
                openWordEditor: false);
        }

        /// <summary>
        /// Updates the open Word editor's entry highlight to reflect a played
        /// or piano-roll-selected note. Delegates to
        /// <see cref="DeepStructureControl.HighlightPlaybackNoteInOpenWordEditor"/>.
        /// Callers (notably the piano roll's playback loop) are expected to
        /// throttle invocations during fast tempos to avoid UI flicker.
        /// </summary>
        public void HighlightPlaybackNoteInOpenWordEditor(ProgenitorLink progenitorLink)
        {
            deepStructureControl?.HighlightPlaybackNoteInOpenWordEditor(progenitorLink);
        }

        // Re-entrancy guard for cross-pane selection sync. Set while a sync push
        // is in flight so the receiving pane's resulting state changes do not
        // echo back into the source pane (which would cause flicker, redundant
        // work, or — at worst — an infinite ping-pong between Navigator and
        // piano-roll selection handlers).
        private bool _isSyncingSelection;

        /// <summary>
        /// Single sync entry point invoked by the piano roll whenever its
        /// <see cref="PianoRollViewModel.SelectedNote"/> changes. Pushes the
        /// note's source-word selection into the Navigator and, if the Word
        /// Editor is already open, retargets it to the same word and highlights
        /// the schematic entry that produced the selected note. Per the user's
        /// design decision (Phase 1):
        ///   - Always pushes (not gated by <c>LinkSelectionToTree</c>; that
        ///     toggle continues to govern only the visual highlight overlay
        ///     and the playback-driven push).
        ///   - Never opens the Word Editor; only retargets it when already open.
        ///   - Reprise word leaves resolve to the originator (id-based path).
        /// Notes lacking a <see cref="ProgenitorLink.SourceWordId"/>
        /// (user-entered notes, rests, artifacts) are silent no-ops.
        /// </summary>
        public void SyncSelectionFromPianoRoll(ZyNote? note)
        {
            if (_isSyncingSelection) return;
            if (deepStructureControl == null) return;

            var link = note?.ProgenitorLink;
            if (!link.HasValue || string.IsNullOrEmpty(link.Value.SourceWordId))
            {
                // D509: a note with no link back to a word — every note of a composed piece
                // opened from its file. Its leaf is found by its start and its voice. Done
                // after the click, as below, so the cursor move that follows the selection
                // does not wipe the highlight.
                if (note is not null)
                {
                    if (pianoRollView?.LinkSelectionToTree == true) ShowByzantineTreeOfRoll(activatePane: false);
                    ulong at = note.AbsoluteStartTime;
                    int channel = note.Channel;
                    Dispatcher.BeginInvoke(new Action(() => SelectNavigatorLeafAtTime(at, channel)),
                        System.Windows.Threading.DispatcherPriority.Background);
                }
                return;
            }

            // When the LinkToTree toggle is ON, replicate the toggle button's
            // OWN sequence exactly — re-show/rebuild the chant tree, then apply
            // the selection on a Background-deferred pass. The toggle's off/on
            // cycle reliably produced a visible highlight while a direct
            // SelectNodeById from this method did not, even with byte-identical
            // post-render state (ISS-046 follow-up 6: identical scene, center
            // and camera logged for both paths; only this sequencing differed).
            // Do not "simplify" this back to a direct call without re-running
            // the manual check: toggle ON → click a note → the word must
            // visibly highlight WITHOUT touching the toggle again.
            var theLink = link.Value;
            if (pianoRollView?.LinkSelectionToTree == true)
            {
                // activatePane: false — update the Navigator highlight WITHOUT activating
                // its dock pane, which would steal keyboard focus from the piano roll and
                // break arrow-key scrubbing (ISS-066).
                ShowActiveChantTreeForSelection(activatePane: false);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_isSyncingSelection) return;
                    _isSyncingSelection = true;
                    try
                    {
                        deepStructureControl.SelectNodeById(
                            theLink.SourceWordId, theLink.EntryIndex, openWordEditor: false);
                        deepStructureControl.RetargetOpenWordEditorForProgenitorLink(theLink);
                    }
                    finally
                    {
                        _isSyncingSelection = false;
                    }
                }), System.Windows.Threading.DispatcherPriority.Background);
                return;
            }

            // His report 2026-11-13 ("Clicking a note in the Piano Roll no longer highlights its
            // position in the Navigator tree"): a click on a note selects it — which brings us
            // here — and THEN moves the playhead to it as a manual move, whose handler clears
            // the Navigator's selection; done at once, the highlight was drawn and wiped by the
            // same click. Deferred to after the click, as the toggle-ON path above already is,
            // it stands. (Rests, which seek first and push after, kept theirs throughout.)
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_isSyncingSelection) return;
                _isSyncingSelection = true;
                try
                {
                    // Originator wins for reprise leaves (id-based selection always
                    // resolves to the first leaf bearing this WordNode.Id).
                    deepStructureControl.SelectNodeById(
                        theLink.SourceWordId,
                        theLink.EntryIndex,
                        openWordEditor: false);

                    // Retarget the open editor only — do not open one. Same word
                    // short-circuits inside LoadWord; different word repaints.
                    deepStructureControl.RetargetOpenWordEditorForProgenitorLink(theLink);
                }
                finally
                {
                    _isSyncingSelection = false;
                }
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        /// <summary>
        /// D509: highlights the Navigator leaf whose span holds <paramref name="time"/>, in
        /// the voice of <paramref name="channel"/> (its name is the branch's name); null
        /// keeps the voice last followed. Only a composition's own generative tree is
        /// followed this way; returns false on any other tree.
        /// </summary>
        public bool SelectNavigatorLeafAtTime(ulong time, int? channel)
        {
            if (deepStructureControl is null || _isSyncingSelection) return false;
            // D582: a Byzantine chant's tree follows the piano roll only while the roll shows that chant.
            if (deepStructureControl.TreeRoot is ByzantineChantTreeRoot chant && !chant.IsTreeOf(ByzantineChantInTheRoll?.ByzantineRecipe))
                return false;
            string? voice = channel is int c ? deepStructureControl.Composition?.GetChannelMetadata(c)?.Name : null;
            _isSyncingSelection = true;
            try { return deepStructureControl.SelectLeafAtTime(time, voice); }
            catch { return false; }
            finally { _isSyncingSelection = false; }
        }

        // ── The tree of a Byzantine chant (D582) ─────────────────────────────

        // The tree made for a chant standing in the piano roll that the studio does not hold.
        private ByzantineChantTreeRoot? _byzantineTreeOfRoll;

        /// <summary>The saved Byzantine chant the piano roll shows, or null.</summary>
        private Models.Resources.Melodies.MelodyAsset? ByzantineChantInTheRoll
            => pianoRollView?.DataContext is PianoRollViewModel { IsAssetMode: true, SourceAssetTemplate: { ByzantineRecipe: not null } asset } ? asset : null;

        /// <summary>
        /// Shows the tree of the Byzantine chant standing in the piano roll: the studio's own
        /// tree where the studio holds that chant, otherwise one made from what was saved with
        /// it. False when the roll shows no Byzantine chant.
        /// </summary>
        public bool ShowByzantineTreeOfRoll(bool activatePane)
        {
            if (ByzantineChantInTheRoll is not { ByzantineRecipe: { } recipe } asset) return false;
            var tree = ByzantineChantStudioWindow.Instance?.Tree is { } studios && studios.IsTreeOf(recipe) ? studios
                : _byzantineTreeOfRoll is { } made && made.IsTreeOf(recipe) ? made : null;
            if (tree == null)
            {
                string? failure = "The Byzantine formula library is not on this machine.";
                try
                {
                    if (ByzantineChantStudioWindow.SharedLibrary() is { } library
                        && ByzantineChantDraft.FromRecipe(library, recipe, out failure) is { } draft)
                        tree = _byzantineTreeOfRoll = new ByzantineChantTreeRoot(draft, asset.ResourceNameId);
                }
                catch (Exception ex) { failure = ex.Message; }
                if (tree == null)
                {
                    TraceLogger.LogInspectorEvent("LinkToTree", $"The tree of '{asset.ResourceNameId}' could not be made. {failure}");
                    return true;
                }
            }
            if (activatePane || deepStructureControl?.IsShowingTree(tree) != true) ShowDeepStructure(tree, activatePane);
            return true;
        }

        /// <summary>The Byzantine studio closes: its tree leaves the Navigator, unless the piano
        /// roll shows that chant.</summary>
        internal void ReleaseByzantineTree(ByzantineChantTreeRoot tree)
        {
            if (tree.IsTreeOf(ByzantineChantInTheRoll?.ByzantineRecipe)) _byzantineTreeOfRoll = tree;
            else HideDeepStructure(tree);
        }

        /// <summary>A node of a Byzantine chant's tree was clicked: the studio goes to its
        /// place, and the piano roll's cursor to its first note, each where it holds that chant.</summary>
        private void GoToByzantinePlace(ByzantineChantTreeRoot tree, DeepStructureNode node)
        {
            if (node.SourceNode is not ByzantineTreePlace place) return;
            if (ByzantineChantStudioWindow.Instance is { } studio && ReferenceEquals(studio.Tree, tree)) studio.RevealPlace(place);

            if (pianoRollView == null || !tree.IsTreeOf(ByzantineChantInTheRoll?.ByzantineRecipe)) return;
            ulong start = 0;
            for (var at = node; at != null; at = at.Parent) start += at.Offset;
            var first = (pianoRollView.DataContext as PianoRollViewModel)?.InputWorkspace?.GetAllNotes()
                .Where(n => n.AbsoluteStartTime >= start).OrderBy(n => n.AbsoluteStartTime).FirstOrDefault();
            if (first != null) pianoRollView.SeekToTicks(first.AbsoluteStartTime, centerInViewport: true, manual: false);
        }

        /// <summary>
        /// Selects a Navigator node by direct reference. Used by piano-roll playback
        /// to advance the primary highlight monotonically through reprise word leaves
        /// (which share their originator's WordNode.Id and so cannot be addressed by Id).
        /// </summary>
        public void SelectNavigatorNode(Models.DeepStructureNode node)
        {
            deepStructureControl?.SelectNode(node);
        }

        /// <summary>
        /// Continuously scrolls the Navigator to follow the playhead during playback.
        /// Called every frame (not once per word) with the currently-sounding word
        /// leaf and how far the playhead has advanced through it, so the view glides
        /// along with the music rather than hopping between word centres.
        /// </summary>
        public void TrackNavigatorPlaybackPosition(Models.DeepStructureNode leaf, double fractionWithinLeaf)
        {
            deepStructureControl?.TrackPlaybackPosition(leaf, fractionWithinLeaf);
        }

        /// <summary>
        /// Snapshots the WordNode-bearing leaves of the current Navigator tree in
        /// document order. Used to map playback chronons onto a monotonic per-leaf
        /// highlight progression.
        /// </summary>
        public IReadOnlyList<Models.DeepStructureNode> SnapshotNavigatorWordLeaves()
            => deepStructureControl?.SnapshotWordLeaves() ?? System.Array.Empty<Models.DeepStructureNode>();

        /// <summary>
        /// Sets (or clears) the navigator's secondary-source highlight (light blue).
        /// Used by playback to mark the originator word whose material the currently
        /// playing reprise leaf is replaying.
        /// </summary>
        public void SetNavigatorSecondarySourceHighlight(IEnumerable<Models.DeepStructureNode>? nodes)
        {
            deepStructureControl?.SetSecondarySourceHighlight(nodes);
        }

        /// <summary>
        /// Seeks the piano-roll cursor to the first surface event of the given
        /// navigator word leaf. Used by single-click selection in the navigator
        /// so reprise leaves seek to their own first note (not the originator's).
        /// Returns true if the seek occurred.
        /// </summary>
        public bool SeekPianoRollToWordLeaf(Models.DeepStructureNode leaf)
        {
            if (leaf == null || pianoRollView == null) return false;
            if (pianoRollView.Visibility != Visibility.Visible || !pianoRollView.IsVisible) return false;
            return pianoRollView.TrySeekToWordLeaf(leaf);
        }

        /// <summary>
        /// Seeks the piano-roll cursor to the TRUE first event of a structural node
        /// at any level (word, phrase, unit, suite): the earliest surface note,
        /// by absolute start time, belonging to ANY descendant word of the node.
        ///
        /// <para>Reads the realized surface by provenance id, so it does not depend
        /// on the navigator tree's child offsets being in surface-time order — the
        /// failure mode behind "click a node, the cursor jumps to the wrong event."
        /// Resolving a single "head word" via tree order (<c>FirstWordLeaf</c>) and
        /// seeking to ITS first note lands wrong whenever a later-ordered descendant
        /// word actually owns the span's earliest note. Returns false when no
        /// descendant word has a surface note (e.g. an unrealized span), so callers
        /// can fall back to the reference/head-word paths.</para>
        /// </summary>
        public bool SeekPianoRollToFirstEventOfNode(Models.DeepStructureNode node)
        {
            if (node == null || pianoRollView == null) return false;
            if (pianoRollView.Visibility != Visibility.Visible || !pianoRollView.IsVisible) return false;
            if (pianoRollView.DataContext is not PianoRollViewModel vm) return false;

            var wordIds = new List<string>();
            CollectDescendantWordIds(node, wordIds);
            if (wordIds.Count == 0) return false;

            IEnumerable<ZyNote> sourceNotes;
            if (vm.IsAssetMode && vm.InputWorkspace != null)
                sourceNotes = vm.InputWorkspace.GetAllNotes();
            else if (vm.Composition != null)
                sourceNotes = vm.Composition.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>();
            else
                return false;

            var tick = WordSurfaceSyncService.FirstEventTickForWordIds(sourceNotes, wordIds);
            if (tick is null) return false;

            // Navigator node click: center the target note in the viewport
            // rather than just scrolling it barely into view (which left it
            // hugging the right edge).
            pianoRollView.SeekToTicks(tick.Value, centerInViewport: true, manual: false);
            return true;
        }

        /// <summary>
        /// Seeks the piano-roll cursor to the first note of a specific OCCURRENCE
        /// of a word — the exact reprise-aware seek. <paramref name="occurrenceIndex"/>
        /// is the clicked leaf's position among the navigator's same-id leaves, so a
        /// reprised word jumps to its OWN occurrence rather than the originator's, and
        /// lands precisely on that occurrence's head note (no proportional estimate,
        /// which was landing a note short on every reprised word). Returns false when
        /// the word has no surface notes.
        /// </summary>
        public bool SeekPianoRollToWordOccurrence(string wordId, int occurrenceIndex)
        {
            if (string.IsNullOrEmpty(wordId) || pianoRollView == null) return false;
            if (pianoRollView.Visibility != Visibility.Visible || !pianoRollView.IsVisible) return false;
            if (pianoRollView.DataContext is not PianoRollViewModel vm) return false;

            IEnumerable<ZyNote> sourceNotes;
            if (vm.IsAssetMode && vm.InputWorkspace != null)
                sourceNotes = vm.InputWorkspace.GetAllNotes();
            else if (vm.Composition != null)
                sourceNotes = vm.Composition.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>();
            else
                return false;

            var tick = WordSurfaceSyncService.FirstEventTickForWordOccurrence(sourceNotes, wordId, occurrenceIndex);
            if (tick is null) return false;

            // Navigator node click: center the target note in the viewport
            // rather than just scrolling it barely into view (which left it
            // hugging the right edge).
            pianoRollView.SeekToTicks(tick.Value, centerInViewport: true, manual: false);
            return true;
        }

        private static void CollectDescendantWordIds(Models.DeepStructureNode node, List<string> sink)
        {
            // A word node is a leaf for provenance purposes; its Id is the join key
            // that the surface notes carry as ProgenitorLink.SourceWordId.
            if (node.SourceNode is Zylafaun.ViewModels.ChantStudio.WordNode)
            {
                sink.Add(node.Id);
                return;
            }
            foreach (var child in node.Children)
                CollectDescendantWordIds(child, sink);
        }

        public bool TryBackPropagateSelectedNotePitch(ProgenitorLink progenitorLink, int midiPitch)
        {
            if (string.IsNullOrEmpty(progenitorLink.SourceWordId))
                return false;

            var wordNode = deepStructureControl?.FindWordNodeById(progenitorLink.SourceWordId);
            if (wordNode?.LastSchematic is not { } schematic)
                return false;

            int entryIndex = progenitorLink.EntryIndex;
            if (entryIndex < 0 || entryIndex >= schematic.Degrees.Length)
                return false;

            if (!TryMapMidiPitchToChantDegree(midiPitch, schematic.Mode, schematic.FinalisMidi, out int degree))
                return false;

            var degrees = schematic.Degrees.ToBuilder();
            degrees[entryIndex] = degree;

            wordNode.LastSchematic = schematic with
            {
                Degrees = degrees.ToImmutable(),
                SourceWordId = progenitorLink.SourceWordId,
                PhraseComponent = progenitorLink.PhraseComponent,
                // A hand-edited pitch makes this word the user's: the origin badge
                // reads "User" and the auto-lock below freezes it against ancestor
                // regeneration.
                Provenance = Models.WordProvenance.User,
            };

            // Auto-lock on manual event edit (ISS-033): a hand-edited word becomes a
            // fixed point — regenerating an ancestor must not overwrite the user's
            // edit. The edit lives in LastSchematic (above), which lock enforcement
            // preserves through regeneration. A hand-edited word is *protected*, not
            // *stale*, so clear any pending regeneration flag.
            wordNode.IsLocked = true;
            _wordSurfaceSyncService.ClearStale(wordNode);

            deepStructureControl?.RefreshOpenWordEditor(progenitorLink.SourceWordId, entryIndex);

            return true;
        }

        private void DeepStructureControl_WordEdited(object? sender, DeepStructureControl.WordEditorEventArgs e)
        {
            var sourceNotes = GetCurrentPianoRollNotes();
            if (sourceNotes.Count == 0)
            {
                _wordSurfaceSyncService.MarkStale(e.Word);
                RefreshOpenWordEditorStaleState(e.Word);
                SetWordSyncStatus($"Word '{e.Word.Label}' changed; no surface span is loaded, so it is marked stale.");
                return;
            }

            var span = WordSurfaceSyncService.LocateSpan(e.Word, sourceNotes);
            if (_wordSurfaceSyncService.TryRefreshPitchesInPlace(e.Word, span))
            {
                RefreshPianoRollAfterWordSurfaceChange();
                SetWordSyncStatus($"Word '{e.Word.Label}' refreshed in place.");
            }
            else
            {
                SetWordSyncStatus($"Word '{e.Word.Label}' needs full regeneration.");
            }

            RefreshOpenWordEditorStaleState(e.Word);
        }

        private void DeepStructureControl_WordRegenerateRequested(object? sender, DeepStructureControl.WordEditorEventArgs e)
        {
            // Regeneration mints a new seed on this word and re-runs the chant-studio
            // pipeline (ISS-033). The surface is the studio's batch-emission output, so
            // regeneration must go back through the studio; if it isn't open we cannot
            // rebuild the surface.
            if (RegenerateStaleWords(new[] { e.Word.Id.ToString("N") }))
                SetWordSyncStatus($"Word '{e.Word.Label}' regenerated.");
        }

        /// <summary>
        /// Handles the navigator node menu's "Regeneration" option. Like word
        /// regeneration, the surface is the studio's batch output, so this routes to the
        /// live studio (seed mint + subtree re-roll there) and then reloads the asset.
        /// </summary>
        /// <summary>
        /// Reverse selection sync: when the user clicks a node in the 3D Navigator,
        /// the surface the tree came from goes to the clicked node. Which surface
        /// that is comes from the tree being shown — the SKETCH's tree drives the
        /// sketch timeline (ruling D172), a chant tree drives the Diatonic Modal
        /// Monophony Studio timeline, and a tree from anywhere else drives
        /// nothing. No-op when that surface is not available (the studio is
        /// closed) or the clicked node has no source of its own.
        /// <para>
        /// The forward directions (timeline → navigator) live in
        /// StructuralTimelineControl.SyncNavigatorSelection and
        /// SketchView.SyncNavigatorHighlight; the navigator raises NodeSelected
        /// only on a genuine user click, never on a programmatic selection, so
        /// the two directions cannot loop.
        /// </para>
        /// </summary>
        private void DeepStructureControl_NodeSelected(object? sender, DeepStructureControl.NodeSelectedEventArgs e)
        {
            if (deepStructureControl?.TreeRoot is ByzantineChantTreeRoot byzantine)
            {
                GoToByzantinePlace(byzantine, e.Node);
                return;
            }

            // The sketch's own tree. A member's node carries the timeline member
            // it was built from, and the tree's root carries the sketch form, so
            // a click on the root means the whole timeline.
            if (deepStructureControl?.TreeRoot is Zylafaun.Models.Sketch.SketchFormTreeRoot)
            {
                switch (e.Node.SourceNode)
                {
                    case Zylafaun.Models.Sketch.FormTimelineMember member:
                        RevealSketchMemberFromNavigator(member);
                        return;
                    case Zylafaun.Models.Sketch.FormDefinition:
                        RevealSketchMemberFromNavigator(null);
                        return;
                }
            }

            var studio = DiatonicModalMonophonyStudioWindow.Instance;
            if (studio == null)
                return;

            if (e.Node.SourceNode is Zylafaun.ViewModels.ChantStudio.ChantTimelineNode timelineNode)
                studio.RevealTimelineNodeFromNavigator(timelineNode);
        }

        /// <summary>
        /// Brings the Sketch tab forward and sends it to the clicked member
        /// (ruling D172). The tab is brought forward FIRST: the sketch measures
        /// the strip it is about to widen a block across, and a tab standing
        /// behind another has no width to measure.
        /// <para>
        /// The tab is SELECTED but not made active, so the keyboard stays with
        /// the Navigator and one node after another can be clicked without
        /// having to go back to it each time.
        /// </para>
        /// </summary>
        private void RevealSketchMemberFromNavigator(Zylafaun.Models.Sketch.FormTimelineMember? member)
        {
            if (sketchView == null) return;
            BringSketchTabForward();
            sketchView.RevealMemberFromNavigator(member);
        }

        /// <summary>
        /// Selects the Sketch tab without making it active, so the surface a
        /// Navigator gesture is about to move is visible while the keyboard
        /// stays with the Navigator (D172, D206). A closed Sketch is opened
        /// again first (D416 gave it an X), since the gesture moves it.
        /// </summary>
        private void BringSketchTabForward()
        {
            if (_dockingManager == null)
                _dockingManager = FindVisualChild<AvalonDock.DockingManager>(this);

            EnsureSketchDocument();
            var document = FindSketchDocument();
            if (document != null) document.IsSelected = true;
        }

        private void DeepStructureControl_NavigateToTimelineRequested(object? sender, DeepStructureControl.NodeSelectedEventArgs e)
        {
            var studio = DiatonicModalMonophonyStudioWindow.Instance;
            if (studio == null)
            {
                MessageBoxLite.Show(
                    "Open the Diatonic Modal Monophony Studio to fill this slot — the structural timeline lives there.",
                    "Node Artifact", this);
                return;
            }

            // Bring the studio forward and select the hole's node on the structural timeline
            // so the user can drop a component into the blank space (the refill path). The
            // studio is a DialogLiteWindow that minimizes into the MinimizedDialogsLane (NOT
            // native WindowState.Minimized), so route restore through the manager — mirrors
            // DiatonicModalMonophonyStudioWindow.ShowOrActivate. The old WindowState check never matched
            // a lane-parked studio, so "Go to Mode Timeline" did nothing when minimized.
            if (MinimizedDialogManager.IsMinimized(studio))
                MinimizedDialogManager.Restore(studio);
            else if (!studio.IsVisible)
                studio.Show();
            else
                studio.Activate();

            if (e.Node.SourceNode is Zylafaun.ViewModels.ChantStudio.ChantTimelineNode timelineNode)
                studio.RevealTimelineNodeFromNavigator(timelineNode);
        }

        private void DeepStructureControl_NodeRegenerateRequested(object? sender, DeepStructureControl.NodeRegenerateEventArgs e)
        {
            // The menu's Generate entries belong to the chant machinery. On the
            // SKETCH's tree they are a stated no-op (D206): the sketch has no
            // generator behind it, and the chant studio's message would be a
            // mis-route — the same tree-blindness the Delete entries had.
            if (deepStructureControl?.TreeRoot is Zylafaun.Models.Sketch.SketchFormTreeRoot)
            {
                Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Sketch",
                    "Navigator: a Generate entry was clicked on the sketch's tree — the sketch has " +
                    "no generator behind it, so there is nothing to regenerate. Nothing was changed.");
                return;
            }

            var studio = DiatonicModalMonophonyStudioWindow.Instance;
            if (studio == null)
            {
                MessageBoxLite.Show(
                    "Open the Diatonic Modal Monophony Studio to regenerate. The chant surface is the studio's output, so regeneration runs there.",
                    "Regenerate", this);
                return;
            }

            var target = GetActiveRegenerateTarget();
            bool ok = e.Mode switch
            {
                DeepStructureControl.NodeRegenerateMode.Missing => studio.GenerateMissingFromNode(e.Node.Id, target),
                DeepStructureControl.NodeRegenerateMode.Children => studio.GenerateChildrenFromNode(e.Node.Id, target),
                _ => studio.RegenerateSubtreeFromNode(e.Node.Id, target),
            };
            if (!ok)
                return;

            // "Generate Children" is a structure-only edit that deliberately leaves the
            // new level incomplete, so it produced no fresh asset to reload — only the
            // tree refreshes. The complete-tree modes (Subtree / Missing) rendered and
            // saved a new asset, so reload it into the piano roll.
            if (e.Mode != DeepStructureControl.NodeRegenerateMode.Children)
                ReloadActiveAssetAfterRegenerate(studio);

            // Rebuild the on-screen tree from the live timeline so the regenerated
            // structure shows even when the Navigator is displayed via the piano-roll
            // LinkToTree path (which the studio's own refresh handler doesn't reach).
            RefreshDisplayedChantTree();
            pianoRollView?.SetStudioEditsUnsaved(true);
            SetWordSyncStatus(e.Mode switch
            {
                DeepStructureControl.NodeRegenerateMode.Missing => $"Generated missing structure under '{e.Node.Name}'.",
                DeepStructureControl.NodeRegenerateMode.Children => $"Generated next level under '{e.Node.Name}' (fill it in, then Save).",
                _ => $"Regenerated subtree from '{e.Node.Name}'.",
            });
        }

        private void DeepStructureControl_NodeDeleteRequested(object? sender, DeepStructureControl.NodeDeleteEventArgs e)
        {
            // The SKETCH's own tree (D206, from his report that these menu
            // entries answered with the chant studio's message on a sketch
            // node): its structure is deleted on the sketch surface — route by
            // the tree in front, exactly as NodeSelected routes (D172). A
            // member node carries its member; the root node carries the form.
            if (deepStructureControl?.TreeRoot is Zylafaun.Models.Sketch.SketchFormTreeRoot)
            {
                Zylafaun.Models.Sketch.FormTimelineMember? target;
                switch (e.Node.SourceNode)
                {
                    case Zylafaun.Models.Sketch.FormTimelineMember member: target = member; break;
                    case Zylafaun.Models.Sketch.FormDefinition: target = null; break;
                    default: return;
                }
                BringSketchTabForward();
                sketchView?.DeleteMemberFromNavigator(target, e.ChildrenOnly);
                return;
            }

            var studio = DiatonicModalMonophonyStudioWindow.Instance;
            if (studio == null)
            {
                MessageBoxLite.Show(
                    "Open the Diatonic Modal Monophony Studio to delete structure. The chant surface is the studio's output, so structural edits run there.",
                    "Delete", this);
                return;
            }

            bool ok = e.ChildrenOnly
                ? studio.DeleteTimelineNodeChildren(e.Node.Id)
                : studio.DeleteTimelineNode(e.Node.Id);
            if (!ok)
                return;

            // The studio's own StructureChanged only rebuilds the Navigator when
            // ChantFormControl owns the displayed tree. When the tree is on screen via
            // the piano-roll LinkToTree path (MainWindow-owned), that handler early-
            // returns, so refresh the displayed tree here directly.
            RefreshDisplayedChantTree();
            pianoRollView?.SetStudioEditsUnsaved(true);

            // Structure-only edit (memory only) — the asset on disk is untouched until
            // an explicit Save. The piano-roll surface stays until the next Generate/Save.
            SetWordSyncStatus(e.ChildrenOnly
                ? $"Deleted all children of '{e.Node.Name}' (Save to persist)."
                : $"Deleted '{e.Node.Name}' (Save to persist).");
        }

        /// <summary>
        /// Commits the studio's pending structural edits (Navigator deletes / regenerations)
        /// when the piano-roll Save button is clicked. Returns true when it handled the save
        /// (i.e. there were unsaved structural changes), so the caller skips the normal
        /// workspace save. On a successful write the asset reloads and the tree refreshes;
        /// a failed write (e.g. an incomplete suite hitting the full-build gate) leaves the
        /// dirty highlight on, but is still "handled" so we don't fall through.
        /// </summary>
        public bool TrySaveStudioStructuralChanges()
        {
            var studio = DiatonicModalMonophonyStudioWindow.Instance;
            if (studio?.HasUnsavedStructuralChanges != true)
                return false;

            if (studio.SaveStructuralChanges(GetActiveRegenerateTarget()))
            {
                ReloadActiveAssetAfterRegenerate(studio);
                RefreshDisplayedChantTree();
                pianoRollView?.SetStudioEditsUnsaved(false);
                SetWordSyncStatus("Saved structural changes.");
            }
            return true;
        }

        /// <summary>
        /// Rebuilds the chant tree currently shown in the Navigator from the live studio
        /// timeline, in place (camera preserved). Used after an in-memory structural edit
        /// (e.g. a Navigator delete) so the view reflects the change even when the tree is
        /// displayed via the piano-roll LinkToTree path rather than the studio's own.
        /// </summary>
        private void RefreshDisplayedChantTree()
        {
            var studio = DiatonicModalMonophonyStudioWindow.Instance;
            var timelineVm = studio?.ChantFormControl?.StructuralTimeline?.TimelineViewModel;
            if (timelineVm == null || deepStructureControl == null)
                return;

            if (_lastShownChantTreeRoot is { } cached
                && ReferenceEquals(cached.ViewModel, timelineVm)
                && cached.Rebuild(timelineVm)
                && deepStructureControl.IsShowingTree(cached))
            {
                // Rebuild raises RootNode PropertyChanged, which the control already
                // handles with Refresh(preserveCamera). The explicit call is a harmless
                // backstop in case the displayed instance differs.
                deepStructureControl.Refresh(preserveCamera: true);
            }
        }

        /// <summary>
        /// Confirms every close of the main window (ruling C52 — only a
        /// deliberate click of the Exit button ends the program), then warns
        /// when closing with unsaved structural edits in the Diatonic Modal
        /// Monophony Studio (e.g. Navigator deletes that haven't been written
        /// back to the asset), so the user can go back and Save instead of
        /// silently losing them.
        /// </summary>
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            // While Composition Initialization is open (shown or parked), the main
            // window may not be closed out from under it — the dialog's Cancel/Accept
            // are the only ways out, as they were when it was modal. It is brought
            // forward instead.
            if (TryActivateOpenCompositionDialog())
            {
                e.Cancel = true;
                return;
            }

            // Ruling C52 (2026-08-16): EVERY close of the main window asks first.
            // The menu bar's access keys make File ▸ Exit reachable by three
            // stray single keypresses (Alt, F, E) — that sequence closed the app
            // under his hands on 2026-08-16, reading as a crash. The affirmative
            // fires only on a deliberate click of its button; Enter, Space,
            // Escape and the corner X all keep the program open.
            // His order 2026-08-30: when the composition holds work that has not
            // been written to a file, this same box states the LOSS OF DATA and
            // takes the red inner border (magenta since 2026-11-02, D247 first amendment) — MessageBoxLiteMode.DeletionWarning,
            // the mode that means proceeding the wrong way loses data. With
            // nothing unsaved it stays the blue OptionSelection box C52 built.
            var unsavedComposition = (pianoRollView?.DataContext as PianoRollViewModel)?.Composition;
            bool hasUnsaved = unsavedComposition?.HasUnsavedChanges == true;

            bool exit = MessageBoxLite.ShowConfirmOverride(
                hasUnsaved
                    ? "This composition has changes that have not been saved to a file. " +
                      "Exiting now loses them, and they cannot be recovered.\n\n" +
                      "Stay open to save the composition first, or exit and lose the changes."
                    : "End the Zylafaun program?",
                "Exit",
                this,
                overrideButtonText: hasUnsaved ? "Exit & lose changes" : "Exit",
                cancelButtonText: "Stay open",
                mode: hasUnsaved
                    ? MessageBoxLiteMode.DeletionWarning
                    : MessageBoxLiteMode.OptionSelection,
                clearOfTaskbar: true);   // the X on the taskbar's own list or preview (D606)
            if (!exit)
            {
                e.Cancel = true;
                return;
            }

            if (DiatonicModalMonophonyStudioWindow.Instance?.HasUnsavedStructuralChanges == true)
            {
                bool discard = MessageBoxLite.ShowConfirmOverride(
                    "The Diatonic Modal Monophony Studio has unsaved structural changes (e.g. deleted nodes). " +
                    "Closing now will discard them.\n\n" +
                    "Cancel to go back and Save, or Discard to close anyway.",
                    "Unsaved changes",
                    this,
                    overrideButtonText: "Discard & Close",
                    cancelButtonText: "Cancel");

                if (!discard)
                {
                    e.Cancel = true;
                    return;
                }
            }

            base.OnClosing(e);
        }

        /// <summary>
        /// Mints a new seed on each given word (via the live studio's own tree),
        /// re-runs the chant pipeline, clears their stale flags, and reloads the
        /// regenerated asset into the piano roll. Returns true on success.
        /// </summary>
        private bool RegenerateStaleWords(IReadOnlyCollection<string> wordIds)
        {
            if (wordIds is null || wordIds.Count == 0)
                return false;

            var studio = DiatonicModalMonophonyStudioWindow.Instance;
            if (studio == null)
            {
                MessageBoxLite.Show(
                    "Open the Diatonic Modal Monophony Studio to regenerate. The chant surface is the studio's output, so regeneration runs there.",
                    "Regenerate", this);
                return false;
            }

            if (!studio.RegenerateWordsById(wordIds, GetActiveRegenerateTarget()))
                return false;

            // The words are no longer stale — they were just rebuilt.
            foreach (var id in wordIds)
            {
                var word = deepStructureControl?.FindWordNodeById(id);
                if (word != null)
                {
                    _wordSurfaceSyncService.ClearStale(word);
                    RefreshOpenWordEditorStaleState(word);
                }
                else
                {
                    _wordStalenessTracker.ClearStale(id);
                }
            }

            ReloadActiveAssetAfterRegenerate(studio);
            RefreshDisplayedChantTree();
            pianoRollView?.SetStudioEditsUnsaved(true);
            return true;
        }

        /// <summary>
        /// The asset currently loaded in the piano roll, expressed as an in-place
        /// regenerate target (ISS-034 item 6). Piano-roll assets load through
        /// <see cref="Zylafaun.Services.MelodyAssetManager"/>, so the re-save scope is
        /// System. Returns null when no asset is loaded — regenerate then falls back to
        /// the studio form's own Configuration Name + scope (legacy behavior).
        /// <para>Without this, regenerate re-saved under whatever the studio form held,
        /// which could fork a new asset and leave the loaded one (and the visible
        /// surface) unchanged.</para>
        /// </summary>
        private DiatonicModalMonophonyStudioWindow.RegenerateTarget? GetActiveRegenerateTarget()
        {
            if (pianoRollView?.DataContext is not PianoRollViewModel vm)
                return null;

            var id = vm.ActiveAssetNameId;
            if (string.IsNullOrEmpty(id))
                return null;

            return new DiatonicModalMonophonyStudioWindow.RegenerateTarget(
                id, Zylafaun.ViewModels.ChantStudio.ResourceStorageScope.System);
        }

        /// <summary>
        /// Re-fetches the asset the studio just re-registered and reloads it into the
        /// piano roll so the regenerated surface is shown.
        /// </summary>
        private void ReloadActiveAssetAfterRegenerate(DiatonicModalMonophonyStudioWindow studio)
        {
            if (pianoRollView?.DataContext is not PianoRollViewModel vm)
                return;

            string? id = vm.ActiveAssetNameId ?? studio.LastGeneratedAssetId;
            if (string.IsNullOrEmpty(id))
                return;

            var asset = Zylafaun.Services.MelodyAssetManager.Instance.Get(id);
            if (asset != null)
                vm.LoadMelodyAsset(asset, studio);
        }

        private IReadOnlyList<ZyNote> GetCurrentPianoRollNotes()
        {
            if (pianoRollView?.DataContext is not PianoRollViewModel vm)
                return System.Array.Empty<ZyNote>();

            if (vm.IsAssetMode && vm.InputWorkspace != null)
                return vm.InputWorkspace.GetAllNotes().ToList();

            if (vm.Composition != null)
            {
                return vm.Composition.Measures
                    .SelectMany(m => m.GetAllEvents())
                    .OfType<ZyNote>()
                    .ToList();
            }

            return System.Array.Empty<ZyNote>();
        }

        /// <summary>
        /// Returns the realized-surface rest durations (in chronons) that belong to
        /// the word identified by <paramref name="sourceWordId"/> — the breath/cadence
        /// rests stamped with that word's id at emission time (ISS-075). Distinct
        /// durations in surface-time order; a reprised word's duplicate trailing rest
        /// collapses to a single entry. Empty when no surface is loaded or the word
        /// owns no rest. Lets the Word Editor list a word's breath alongside its
        /// pitches, since the rest is on the realized surface, not in the schematic.
        /// </summary>
        public IReadOnlyList<ulong> GetWordSurfaceRestDurations(string sourceWordId)
        {
            if (string.IsNullOrEmpty(sourceWordId)) return System.Array.Empty<ulong>();
            if (pianoRollView?.DataContext is not PianoRollViewModel vm) return System.Array.Empty<ulong>();

            IEnumerable<ChannelEvent> events;
            if (vm.IsAssetMode && vm.InputWorkspace != null)
                events = vm.InputWorkspace.GetAllEvents();
            else if (vm.Composition != null)
                events = vm.Composition.Measures.SelectMany(m => m.GetAllEvents());
            else
                return System.Array.Empty<ulong>();

            var seen = new HashSet<ulong>();
            var result = new List<ulong>();
            foreach (var e in events
                .Where(ev => ev is ZyRest or ZyAMRest)
                .OrderBy(ev => ev.AbsoluteStartTime))
            {
                if (e.ProgenitorLink is not { } pl
                    || !string.Equals(pl.SourceWordId, sourceWordId, System.StringComparison.OrdinalIgnoreCase))
                    continue;
                ulong dur = e.MetricChronons ?? 0;
                if (dur == 0) continue;
                if (seen.Add(dur)) result.Add(dur);
            }
            return result;
        }

        private void RefreshOpenWordEditorStaleState(Zylafaun.ViewModels.ChantStudio.WordNode word)
            => deepStructureControl?.RefreshOpenWordEditor(word.Id.ToString("N"), highlightEntryIndex: null);

        private void RefreshPianoRollAfterWordSurfaceChange()
        {
            if (pianoRollView?.DataContext is not PianoRollViewModel vm)
                return;

            if (vm.Composition != null)
                pianoRollView.LoadComposition(vm.Composition);
        }

        private void SetWordSyncStatus(string message)
        {
            if (pianoRollView?.DataContext is PianoRollViewModel vm)
                vm.StatusText = message;
        }

        private void UpdateStaleWordStatus()
        {
            if (FindName("WordStaleStatusItem") is not FrameworkElement statusItem
                || FindName("WordStaleStatusText") is not System.Windows.Controls.TextBlock statusText)
                return;

            int count = _wordStalenessTracker.Count;
            statusItem.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
            statusText.Text = count == 1
                ? "1 word needs regeneration"
                : $"{count} words need regeneration";
        }

        private void RegenerateAllStaleWords_Click(object sender, RoutedEventArgs e)
        {
            if (!_wordStalenessTracker.HasStale)
                return;

            // Snapshot the ids first — ClearStale mutates the tracker mid-loop.
            var staleIds = _wordStalenessTracker.StaleWordIds.ToList();
            int count = staleIds.Count;
            if (RegenerateStaleWords(staleIds))
                SetWordSyncStatus($"{count} word(s) regenerated.");
        }

        public bool IsWordSurfaceStale(string? sourceWordId)
            => _wordStalenessTracker.IsStale(sourceWordId);

        public void MarkWordSurfaceStale(string? sourceWordId)
        {
            if (string.IsNullOrWhiteSpace(sourceWordId))
                return;

            var word = deepStructureControl?.FindWordNodeById(sourceWordId);
            if (word == null)
            {
                _wordStalenessTracker.MarkStale(sourceWordId);
                return;
            }

            _wordSurfaceSyncService.MarkStale(word);
            RefreshOpenWordEditorStaleState(word);
            SetWordSyncStatus($"Word '{word.Label}' needs full regeneration.");
            RefreshPianoRollAfterWordSurfaceChange();
        }

        /// <summary>
        /// Moves the piano-roll cursor to the first surface event generated from the given word.
        /// The chant line is monophonic at word level; two first notes at the same chronon
        /// position indicate invalid surface data and are reported immediately.
        /// </summary>
        public void SeekPianoRollToFirstWordEvent(string wordNodeId)
        {
            if (string.IsNullOrWhiteSpace(wordNodeId))
                return;

            if (pianoRollView == null || pianoRollDocument == null)
                return;

            if (pianoRollView.Visibility != Visibility.Visible || pianoRollView.IsVisible != true)
                return;

            var vm = pianoRollView.DataContext as PianoRollViewModel;
            if (vm == null)
                return;

            IEnumerable<ZyNote> sourceNotes;
            if (vm.IsAssetMode && vm.InputWorkspace != null)
            {
                sourceNotes = vm.InputWorkspace.GetAllNotes();
            }
            else if (vm.Composition != null)
            {
                sourceNotes = vm.Composition.Measures
                    .SelectMany(m => m.GetAllEvents())
                    .OfType<ZyNote>();
            }
            else
            {
                return;
            }

            var matches = sourceNotes
                .Where(n => string.Equals(n.ProgenitorLink?.SourceWordId, wordNodeId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();

            if (matches.Count == 0)
                return;

            ulong firstStart = matches[0].AbsoluteStartTime;
            int firstStartCount = matches.Count(n => n.AbsoluteStartTime == firstStart);
            if (firstStartCount > 1)
            {
                throw new InvalidOperationException(
                    $"Word node '{wordNodeId}' has {firstStartCount} surface notes at its first chronon {firstStart}; chant word playback is monophonic.");
            }

            // Navigator node click: center the target note in the viewport.
            pianoRollView.SeekToTicks(firstStart, centerInViewport: true, manual: false);
        }

        private static bool TryMapMidiPitchToChantDegree(int midiPitch, int mode, int finalisMidi, out int degree)
        {
            int semitoneOffset = midiPitch - finalisMidi;
            var contract = ModalContract.Get(mode);

            for (int candidate = -64; candidate <= 64; candidate++)
            {
                if (contract.DegreeToSemitone(candidate) == semitoneOffset)
                {
                    degree = candidate;
                    return true;
                }
            }

            degree = 0;
            return false;
        }

        /// <summary>
        /// Ensures the Navigator is showing the active chant tree before
        /// piano-roll note selection pushes a source-word highlight into it.
        /// Prefers the live studio timeline; falls back to the last chant tree
        /// shown this session when the studio window is closed.
        /// </summary>
        /// <remarks>
        /// ──────────────────────────────────────────────────────────────────
        /// REGRESSION MAGNET — read before changing (broken repeatedly).
        /// This is the entire backend of the piano roll's tree (LinkToTree)
        /// toggle. Every early exit here makes that button "do nothing" with
        /// no visible feedback, which the user experiences as "the tree view
        /// button is broken again". Invariants:
        ///   1. The toggle MUST keep working after the Diatonic Modal Monophony Studio
        ///      window closes while its notes are still in the piano roll —
        ///      the studio nulls its singleton and pops its tree on close, so
        ///      the _lastShownChantTreeRoot fallback below is what keeps the
        ///      button alive. Do not remove it, and do not gate it on the
        ///      studio being open.
        ///   2. Never return silently: log every bail-out to the Inspector
        ///      under "LinkToTree" so the next failure self-diagnoses.
        ///   3. Manual check after touching this chain: generate a chant →
        ///      close the studio window → click the piano roll's tree button.
        ///      The Navigator must open showing the chant.
        /// ──────────────────────────────────────────────────────────────────
        /// </remarks>
        public void ShowActiveChantTreeForSelection(bool activatePane = true)
        {
            if (ShowByzantineTreeOfRoll(activatePane)) return;   // D582

            var studio = DiatonicModalMonophonyStudioWindow.Instance;
            var timelineVm = studio?.ChantFormControl?.StructuralTimeline?.TimelineViewModel;

            if (timelineVm != null)
            {
                // Rebuild the cached root in place when it came from this same
                // VM (mirrors the studio button's rebuild-in-place, preserving
                // Navigator selection); otherwise project a fresh tree.
                if (_lastShownChantTreeRoot is { } cached
                    && ReferenceEquals(cached.ViewModel, timelineVm)
                    && cached.Rebuild(timelineVm))
                {
                    ShowDeepStructure(cached, activatePane);
                    return;
                }

                if (ChantTimelineTreeRoot.FromViewModel(timelineVm) is { } treeRoot)
                {
                    ShowDeepStructure(treeRoot, activatePane);
                    return;
                }

                TraceLogger.LogInspectorEvent("LinkToTree",
                    "ShowActiveChantTree: studio timeline is empty; trying the last shown chant tree.");
            }
            else
            {
                TraceLogger.LogInspectorEvent("LinkToTree",
                    "ShowActiveChantTree: studio window is closed; using the last shown chant tree.");
            }

            // Studio closed or empty. The piano-roll notes still reference the
            // chant's WordNodes, so the last chant tree shown this session is
            // the correct resolution target (invariant 1 above).
            if (_lastShownChantTreeRoot is { } last)
            {
                ShowDeepStructure(last, activatePane);
                return;
            }

            TraceLogger.LogInspectorEvent("LinkToTree",
                "ShowActiveChantTree: no chant tree available — the studio is closed and no chant " +
                "tree was shown this session. Open the chant in the Diatonic Modal Monophony Studio once.");
        }

        /// <summary>
        /// Opens the Navigator on the active chant tree and turns ON the piano
        /// roll's selection-to-tree link (lighting the "tree button"), so a
        /// double-clicked generator-backed asset shows its structural tree and
        /// that tree's relationship to the piano-roll notes. Safe to call when
        /// the link is already on — it just (re)projects and shows the tree.
        /// </summary>
        public void RevealGeneratedAssetTree()
        {
            if (pianoRollView == null) return;

            if (pianoRollView.LinkSelectionToTree)
            {
                // Already linked: setting the property again won't re-fire its
                // changed-callback, so (re)show the active tree directly.
                ShowActiveChantTreeForSelection();
            }
            else
            {
                // Turning the link ON lights the tree button and, via its
                // changed-callback, opens the Navigator on the active chant tree.
                pianoRollView.LinkSelectionToTree = true;
            }
        }

        /// <summary>
        /// Clears any current Navigator (Deep Structure) selection highlight.
        /// Invoked when an external linkage (e.g. piano-roll selection-to-tree
        /// highlight toggle) is turned off so any previously pushed highlight
        /// no longer remains visible.
        /// </summary>
        public void ClearNavigatorSelection()
        {
            deepStructureControl?.ClearSelection();
        }

        private void AddSurfaceChannel_Click(object sender, RoutedEventArgs e)
        {
            var vm = pianoRollView?.DataContext as PianoRollViewModel;
            var comp = vm?.Composition;

            if (comp == null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("No composition is currently loaded.", "No Composition", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Show channel creation dialog with default treble clef
            var dialog = new SurfaceChannelInitializationDialog(ClefType.TrebleG)
            {
                Owner = this
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    // Determine next score order (add to end)
                    int nextScoreOrder = comp.GetSurfaceChannelsByScoreOrder().Any()
                        ? comp.GetSurfaceChannelsByScoreOrder().Max(c => c.ScoreOrder ?? 0) + 1
                        : 0;

                    // Create the new surface channel
                    int channelIndex = comp.CreateSurfaceChannel(dialog.ChannelName, nextScoreOrder);

                    // Update channel metadata with user's settings
                    var metadata = comp.GetChannelMetadata(channelIndex);
                    if (metadata != null)
                    {
                        // Store clef, MIDI settings, etc. in metadata
                        // (ChannelMetadata would need additional properties for clef, MIDI program, etc.)
                        // For now, the channel is created with the name
                    }

                    // Refresh piano roll to show new channel
                    pianoRollView?.LoadComposition(comp);

                    Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Surface channel '{dialog.ChannelName}' added successfully.",
                        "Channel Added", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    CopyableErrorDialog.Show(this, "Error", ex);
                }
            }
        }

        private AvalonDock.Layout.LayoutDocument? FindLayoutDocumentByTitle(string title)
        {
            if (_dockingManager?.Layout == null) return null;

            // Manually traverse the layout tree
            var root = _dockingManager.Layout;
            return FindDocumentRecursive(root, title);
        }

        private AvalonDock.Layout.LayoutAnchorable? FindLayoutAnchorableByTitle(string title)
        {
            if (_dockingManager?.Layout == null)
            {
                System.Diagnostics.Debug.WriteLine("FindLayoutAnchorableByTitle: DockingManager or Layout is null!");
                return null;
            }

            System.Diagnostics.Debug.WriteLine($"FindLayoutAnchorableByTitle: Searching for '{title}'");
            System.Diagnostics.Debug.WriteLine($"FindLayoutAnchorableByTitle: Layout type = {_dockingManager.Layout.GetType().Name}");

            // List all anchorables in the tree
            var allAnchorables = new List<AvalonDock.Layout.LayoutAnchorable>();
            CollectAllAnchorables(_dockingManager.Layout, allAnchorables);

            System.Diagnostics.Debug.WriteLine($"FindLayoutAnchorableByTitle: Found {allAnchorables.Count} total anchorables");
            foreach (var anch in allAnchorables)
            {
                System.Diagnostics.Debug.WriteLine($"  - Anchorable: Title='{anch.Title}', IsHidden={anch.IsHidden}, IsVisible={anch.IsVisible}");
            }

            // Manually traverse the layout tree
            var root = _dockingManager.Layout;
            return FindAnchorableRecursive(root, title);
        }

        private void CollectAllAnchorables(AvalonDock.Layout.ILayoutElement element, List<AvalonDock.Layout.LayoutAnchorable> list)
        {
            if (element is AvalonDock.Layout.LayoutAnchorable anchorable)
                list.Add(anchorable);

            if (element is AvalonDock.Layout.ILayoutContainer container)
            {
                foreach (var child in container.Children)
                {
                    CollectAllAnchorables(child, list);
                }
            }
        }

        private AvalonDock.Layout.LayoutDocument? FindDocumentRecursive(AvalonDock.Layout.ILayoutElement element, string title)
        {
            if (element is AvalonDock.Layout.LayoutDocument doc && doc.Title == title)
                return doc;

            if (element is AvalonDock.Layout.ILayoutContainer container)
            {
                foreach (var child in container.Children)
                {
                    var found = FindDocumentRecursive(child, title);
                    if (found != null) return found;
                }
            }

            return null;
        }

        private AvalonDock.Layout.LayoutAnchorable? FindAnchorableRecursive(AvalonDock.Layout.ILayoutElement element, string title)
        {
            if (element is AvalonDock.Layout.LayoutAnchorable anchorable && anchorable.Title == title)
                return anchorable;

            if (element is AvalonDock.Layout.ILayoutContainer container)
            {
                foreach (var child in container.Children)
                {
                    var found = FindAnchorableRecursive(child, title);
                    if (found != null) return found;
                }
            }

            return null;
        }

        private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;

            int childrenCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childrenCount; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild)
                    return typedChild;

                var foundChild = FindVisualChild<T>(child);
                if (foundChild != null)
                    return foundChild;
            }
            return null;
        }

        private static System.Collections.Generic.IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) yield break;

            int childrenCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childrenCount; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild)
                    yield return typedChild;

                foreach (var grandChild in FindVisualChildren<T>(child))
                    yield return grandChild;
            }
        }

        private void ApplyAlphabeticalTabSort()
        {
            if (_dockingManager == null) return;

            foreach (var pane in FindVisualChildren<AvalonDock.Controls.LayoutAnchorablePaneControl>(_dockingManager))
            {
                var sortDescriptions = pane.Items.SortDescriptions;
                bool alreadySorted = false;
                foreach (var sd in sortDescriptions)
                {
                    if (sd.PropertyName == nameof(AvalonDock.Layout.LayoutContent.Title))
                    {
                        alreadySorted = true;
                        break;
                    }
                }

                if (!alreadySorted)
                {
                    sortDescriptions.Add(new System.ComponentModel.SortDescription(
                        nameof(AvalonDock.Layout.LayoutContent.Title),
                        System.ComponentModel.ListSortDirection.Ascending));
                }
            }
        }

        private void SaveLayout_Click(object sender, RoutedEventArgs e)
        {
            if (_dockingManager == null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Docking manager not initialized.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // Prompt for layout name
            var dialog = new ValueInputDialog("Layout Name");
            if (dialog.ShowDialog() == true)
            {
                var layoutName = dialog.EnteredText;
                if (string.IsNullOrWhiteSpace(layoutName))
                {
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("Layout name cannot be empty.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                try
                {
                    // Create layouts directory if it doesn't exist
                    var layoutsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Layouts");
                    Directory.CreateDirectory(layoutsDir);

                    // Save layout to XML file
                    var layoutFile = Path.Combine(layoutsDir, $"{layoutName}.xml");
                    // D474: a layout records the right-hand tabbed window open; D482 fourth
                    // amendment: and where the Blackboard stands (CaptureLayoutXml).
                    File.WriteAllText(layoutFile, CaptureLayoutXml() ?? "");

                    // Success - no dialog needed
                }
                catch (Exception ex)
                {
                    CopyableErrorDialog.Show(this, "Error", ex);
                }
            }
        }

        private void LoadLayout_Click(object sender, RoutedEventArgs e)
        {
            if (_dockingManager == null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Docking manager not initialized.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                // Get list of saved layouts
                var layoutsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Layouts");
                if (!Directory.Exists(layoutsDir))
                {
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("No saved layouts found.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var layoutFiles = Directory.GetFiles(layoutsDir, "*.xml");
                if (layoutFiles.Length == 0)
                {
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("No saved layouts found.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // Show dropdown selection dialog
                var layoutNames = layoutFiles.Select(f => Path.GetFileNameWithoutExtension(f)).ToList();
                var selectionDialog = new LayoutSelectionDialog(layoutNames) { Owner = this };

                if (selectionDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(selectionDialog.SelectedLayout))
                {
                    var selectedName = selectionDialog.SelectedLayout;
                    var layoutFile = Path.Combine(layoutsDir, $"{selectedName}.xml");

                    if (!File.Exists(layoutFile))
                    {
                        Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Layout '{selectedName}' not found.",
                            "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    // The layout and the Blackboard where it records it (D482 fourth
                    // amendment); the standing tabs repaired as at a launch (ApplyLayout).
                    ApplyLayout(System.Xml.Linq.XDocument.Load(layoutFile));

                    // Success - no dialog needed
                }
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(this, "Error", ex);
            }
        }

        private void SharedSettingsMenu_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SharedSettingsDialog(new SharedSettingsStore(), opacityPercent => pianoRollView?.ApplyBeatLineOpacityPercent(opacityPercent))
            {
                Owner = this
            };
            dlg.ShowDialog();

            ApplySharedPlaybackSettingsToUi();

            // The dialog's OK wrote the lane boundary-line statics; repaint so the
            // open roll shows the new values without waiting for its next render.
            if (dlg.DialogResult == true)
                pianoRollView?.RepaintLanes();
        }

        /// <summary>
        /// Settings ▸ Asset Mode Note Colour. Picks the fill the piano roll paints
        /// asset-mode (input workspace) notes with. They were drawn white until white
        /// became the selection highlight (2026-08-07), at which point a selected note
        /// and an ordinary one were the same colour; they now default to channel 0's
        /// colour and this is where that is changed. Saved to settings.json and
        /// applied to the open roll without a restart.
        /// </summary>
        private void AssetModeNoteColorMenu_Click(object sender, RoutedEventArgs e)
        {
            // D522: the color window with no channel being colored — one patch for the color.
            var dlg = new Dialogs.ChannelColorDialog(NoteChannelColors.AssetModeNoteFill)
            {
                Owner = this
            };

            if (dlg.ShowDialog() != true) return;

            NoteChannelColors.AssetModeNoteFill = dlg.SelectedColor;

            var store = new SharedSettingsStore();
            var settings = store.Load();
            settings.AssetModeNoteColor = dlg.SelectedColor.ToString();
            store.Save(settings);

            pianoRollView?.RepaintLanes();

            TraceLogger.LogInspectorEvent(
                "Settings", $"Asset-mode note colour set to {dlg.SelectedColor}");
        }

        /// <summary>
        /// Reads the saved asset-mode note colour into
        /// <see cref="NoteChannelColors.AssetModeNoteFill"/> at startup. A missing or
        /// unreadable value leaves the built-in default (channel 0's colour) in place.
        /// </summary>
        private static void ApplyAssetModeNoteColorFromSettings()
        {
            try
            {
                var saved = new SharedSettingsStore().Load().AssetModeNoteColor;
                if (string.IsNullOrWhiteSpace(saved)) return;

                if (ColorConverter.ConvertFromString(saved) is Color c)
                    NoteChannelColors.AssetModeNoteFill = c;
            }
            catch { }
        }

        /// <summary>
        /// Opens the devices of the three MIDI out ports and the MIDI in device
        /// named in settings (D281), at startup. Any name may be null (none
        /// chosen) or name a device that is not present — that port, or the
        /// input, then stays closed, with the reason in the Inspector log, until
        /// the device is switched on
        /// (<see cref="Services.Midi.MidiDevicePresence"/>).
        /// </summary>
        private static void OpenMidiDevicesFromSettings()
        {
            try
            {
                var settings = new SharedSettingsStore().Load();
                // One saved device name for each of the three MIDI out ports (D281
                // fourth amendment); a port with no saved name is left closed.
                for (int port = 0; port < Services.Midi.MidiOutputService.PortCount; port++)
                {
                    string? outputDeviceName = settings.MidiOutputDeviceNameOf(port);
                    if (outputDeviceName != null)
                        Services.Midi.MidiOutputService.Instance.Open(port, outputDeviceName);
                }
                if (!string.IsNullOrWhiteSpace(settings.MidiInputDeviceName))
                    Services.Midi.MidiInputService.Instance.Open(settings.MidiInputDeviceName);
                // The plugin instrument (D611) is named here and loaded when a composition
                // first plays through it, so a start costs nothing for a plugin not used.
                Services.Playback.PluginInstrumentOutput.Instance.Want(settings.PluginInstrumentPath);
            }
            catch { }
        }

        /// <summary>
        /// Reads the saved brightness of the note lanes' B/C and E/F boundary lines,
        /// and their short-lane dimming, into the statics on
        /// <see cref="NoteChannelLane"/> at startup. An unreadable settings file
        /// leaves the built-in defaults in place.
        /// </summary>
        private static void ApplyLaneBoundaryLineSettings()
        {
            try
            {
                var settings = new SharedSettingsStore().Load();
                NoteChannelLane.BCBoundaryLineBrightnessPercent = settings.BCBoundaryLineBrightnessPercent;
                NoteChannelLane.EFBoundaryLineBrightnessPercent = settings.EFBoundaryLineBrightnessPercent;
                NoteChannelLane.BoundaryLineShortLaneDimmingPercent = settings.BoundaryLineShortLaneDimmingPercent;
            }
            catch { }
        }

        private void AudioSettingsMenu_Click(object sender, RoutedEventArgs e)
        {
            // Reverb edits and stop changes preview live on the piano-roll player;
            // program/path changes are saved and picked up by players on their next
            // init. A Cancel puts both previews back to what was persisted.
            var dlg = new AudioSettingsDialog(
                new SharedSettingsStore(),
                rs => pianoRollView?.ApplyReverb(rs),
                stops => pianoRollView?.ApplyStopSet(stops),
                pianoRollView?.LoadedComposition)
            {
                Owner = this
            };
            dlg.ShowDialog();

            ApplySharedPlaybackSettingsToUi();
        }

        private void PluginPatchMenu_Click(object sender, RoutedEventArgs e)
        {
            new Dialogs.PluginPatchPickerDialog(new SharedSettingsStore()) { Owner = this }
                .ShowDialog();
        }

        // Tools ▸ SynfulOrchestra ▸ Install SynfulOrchestra (D609). Modeless, one at a time:
        // an open one is brought forward.
        private void InstallSynfulOrchestra_Click(object sender, RoutedEventArgs e)
        {
            if (Dialogs.DialogLiteWindow.LiveSingleInstance<Dialogs.InstallSynfulOrchestraDialog>() is { } open)
            {
                if (!Dialogs.MinimizedDialogManager.TryRestore(open)) open.Activate();
                return;
            }
            new Dialogs.InstallSynfulOrchestraDialog { Owner = this }.Show();
        }

        private void LicenceMenu_Click(object sender, RoutedEventArgs e)
        {
            new Dialogs.LicenceDialog { Owner = this }.ShowDialog();
        }

        private void AcknowledgmentsMenu_Click(object sender, RoutedEventArgs e)
        {
            new Dialogs.AcknowledgmentsDialog { Owner = this }.ShowDialog();
        }

        // Help ▸ Menu Options — explains the top-level menu bar (File, Edit, View, etc.).
        private void HelpMenuOptions_Click(object sender, RoutedEventArgs e)
        {
            Help.HelpService.Show("top-level-menus", owner: this);
        }

        // Help ▸ Introduction — the overview of Zylafaun's goals, structure, and use.
        private void HelpIntroduction_Click(object sender, RoutedEventArgs e)
        {
            Help.HelpService.Show("main-window", owner: this);
        }

        // Help ▸ Glossary — the searchable reference of musical terms and foreign
        // words (D102). Non-modal, so it can stand open beside the work. One at a time
        // (D563 first amendment): an open one is brought forward.
        private void HelpGlossary_Click(object sender, RoutedEventArgs e)
        {
            GlossaryWindow.Open(this);
        }

        private void OpenDevTools_Click(object sender, RoutedEventArgs e)
        {
            if (!EnableDevTools)
            {
                return;
            }

            var dlg = new CantusCorpusBuilderDialog { Owner = this };
            dlg.Show();
        }
    }
}