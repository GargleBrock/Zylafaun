using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Services;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Playback;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;
using DurationModel = Zylafaun.Models.Duration;
using InputKey = System.Windows.Input.Key;

namespace Zylafaun.Views
{
    public partial class PianoRollView : UserControl, Controls.IKeypadHost, Help.HelpCard.IHelpCardHost
    {
        private sealed class BeatLineOption
        {
            public required string DisplayText { get; init; }
            public required string MenuKey { get; init; }
            public required ulong DurationChronons { get; init; }
        }

        private enum PlaybackScrollMode { Free, MoveUntilCenter, LockAtCenter, LockAtAnchor }
        private PlaybackScrollMode _scrollMode = PlaybackScrollMode.Free;
        private double _playScrollAnchorScreenX;
        private const double AnchorTolerancePx = 6;

        private const int TotalMidiNotes = 88;
        private const int LowestMidiNote = 21;
        private const double NoteHeight = 32;
        private const double KeyWidth = 54;

        private double _horizontalScale = 1.0;
        private const double ScaleIncrement = 0.1;
        // Small enough never to be the floor in practice: the W zoom stops where the whole
        // piece fits the screen (the fit check in the wheel handler). The old 0.02 stopped
        // a symphony movement at some 260 measures (his report 2026-10-14).
        private const double MinScaleHorizontal = 0.001;
        private const double MaxScale = 5.0;

        /// <summary>
        /// His order 2026-10-14: past the zoom at which the piece's SHORTEST note is
        /// this many pixels wide, the roll stops drawing notes and draws the map — one
        /// block per measure per sounding channel — and the measure ruler keeps only
        /// every tenth measure. Until that day the W zoom put twenty-odd thousand shapes
        /// on the screen of a symphony movement and each turn of the wheel took seconds.
        /// </summary>
        private const double ShortestNoteMinimumWidthPx = 4.0;

        /// <summary>Whether the zoom now in force is past that point (the map). Set by
        /// <see cref="UpdateOverviewMode"/> before the lanes draw.</summary>
        private bool _overviewZoom;
        private const double ScrollIncrement = 50.0;
        private const double BasePixelsPerQuarter = 80.0;

        private Composition? _composition;
        private static readonly bool[] BlackKeyPattern = { false, true, false, true, false, false, true, false, true, false, true, false };

        private bool _isQPressed, _isWPressed, _isYPressed, _isEPressed;

        private bool _isDraggingPlayhead;
        private Point _dragStart;
        private double _playheadXTicks;
        private HashSet<(int Channel, int Pitch, long Start)> _scrubHeldNotes = new();
        // D543: the notes one drag of the cursor is measured against, tied chains joined
        // into one note each; made at the drag's first move, discarded at its press and release.
        private List<ZyNote>? _scrubJoinedNotes;
        // D585 first amendment: what sounds those notes, on the outputs playback uses; made
        // and discarded with them.
        private Services.Playback.AuditionSound? _scrubSound;
        private int? _lastSelectedScrubChannel;
        private string? _statusBeforeScrub;
        private const double HandleWidth = 12;
        private const double HandleHeight = 8;
        // D550: a marker triangle in the cursor lane is isosceles, its point down and sharper
        // than an equilateral triangle's 60 degrees: 6 wide over the grip's height of 8, about
        // 41 degrees at the point (the playhead grip keeps HandleWidth).
        private const double MarkerTriangleWidth = 6;
        private TextBlock? _startExOverlay;

        public static readonly DependencyProperty QuantizePlayheadWhileDraggingProperty = DependencyProperty.Register(
            nameof(QuantizePlayheadWhileDragging), typeof(bool), typeof(PianoRollView), new PropertyMetadata(true));
        public bool QuantizePlayheadWhileDragging
        {
            get => (bool)GetValue(QuantizePlayheadWhileDraggingProperty);
            set => SetValue(QuantizePlayheadWhileDraggingProperty, value);
        }

        private DispatcherTimer? _playTimer;
        private Stopwatch? _playWatch;
        private double _msPerTick = 1.0;
        private double _playStartTicks;
        private bool _isRunning;
        private bool _suppressToggle;
        private readonly List<PlaybackNote> _playbackNotes = new();
        private readonly List<PlaybackNote> _activeNotes = new();
        // Tracks the source word currently highlighted in the Navigator tree by
        // playback. Used to suppress redundant pushes for every NoteOn within
        // the same word's run, while still pushing on every word transition
        // (including revisits to a previously-played word, e.g. A → B → A).
        // A cumulative HashSet would silently swallow revisits and leave the
        // Navigator stuck on the last successfully-pushed word.
        //
        // Tracked by DSN reference (not WordNode.Id) so reprise word leaves —
        // which share their originator's WordNode.Id — are distinguishable.
        private Models.DeepStructureNode? _lastPlaybackHighlightedDsn;
        private DateTime _lastEditorHighlightTime = DateTime.MinValue;
        private const int EditorHighlightThrottleMs = 30;

        // Snapshot taken at StartPlayback that maps surface chronon ranges to
        // the WordNode-bearing leaves of the current Navigator tree, in document
        // order. Drives the primary yellow highlight monotonically with the
        // playback cursor regardless of source-word provenance, so reprise
        // material does not jump back to its originator word.
        private readonly List<(Models.DeepStructureNode Dsn, long StartChr, long EndChr)> _playbackWordSlots = new();
        // Parallel snapshot of the same leaves in document order. Used to find
        // the originator leaf (by shared WordNode.Id at an earlier index) of a
        // currently-playing reprise leaf, so we can light it up in blue.
        private IReadOnlyList<Models.DeepStructureNode>? _playbackWordLeaves;
        private int _nextNoteOnIndex;

        // Incremental tempo-curve playback state. _playbackCurveComposition is
        // the composition whose measure grid maps ticks to metered positions for
        // curve evaluation and whose set Tempo is the fallback: the shadow
        // composition in asset mode, the real composition in composition mode.
        private double _currentTicks;
        private Models.Curves.IPiecewiseMeteredCurve? _playbackTempoCurve;
        private Models.Composition? _playbackCurveComposition;
        private int _playbackBaseTempo = 120;

        // Dedicated-thread note scheduler (ISS-009 follow-up). Owns NoteOn/Off
        // timing so UI hitches can no longer delay audio; the UI timer tick
        // only reads its clock to drive visuals.
        private Services.Playback.PlaybackNoteScheduler? _noteScheduler;

        // MIDI recording (D326): what is played during a take, and the channel and mode
        // the take was started under — read at the start so that changing the keypad
        // while playing cannot redirect a take already running.
        private readonly Services.Midi.Recording.MidiTakeCapture _takeCapture = new();
        private int[] _takeChannels = System.Array.Empty<int>();
        private Services.Midi.Recording.TakeWriteMode _takeMode;
        // D329: a take waits for its first note. While waiting the transport is not
        // running; the first note-on starts it from _takeStartChronons, the cursor.
        private bool _awaitingFirstNote;
        private bool _takeActive;      // from the press of Start until the take is written or cancelled
        private bool _takeClickOn;
        private bool _takeMusicOn;
        private double _takeStartChronons;
        private double _takeStartDelayMs;
        private bool _takeCompensatesOutputDelay;
        // The click that sounds while a take waits for its first note (D336), where the
        // cursor stands within its beat, and — once the first note has arrived — the
        // instant the cursor's position is taken to have sounded at (0 = none).
        private Services.Playback.CountInClick? _countIn;
        private double _countInCursorOffsetMs;
        private long _takeAnchorTimestamp;
        private DispatcherTimer? _takeAnchorTimer;

        // Frame-synced visual updates: scroll + cursor are repositioned in
        // CompositionTarget.Rendering (once per real frame) instead of the
        // 15 ms Background timer, whose interval aliases against the ~16.7 ms
        // frame cadence and produces uneven scroll steps under layout load.
        private bool _renderingHooked;
        private System.TimeSpan _lastRenderingTime;

        // Transform-based playback scrolling (ISS-009 round 4). While a locked
        // scroll mode is active, content motion is a TranslateTransform on
        // TimelineContentHost — a render-only matrix change — instead of
        // ScrollToHorizontalOffset, which re-runs layout on the whole lane
        // stack every frame and was the source of the residual dropped frames
        // (g20≈12–27/2s during LockAtCenter vs ≈6 baseline). The ScrollViewer
        // offset is frozen at its value when the lock engaged ("base"); the
        // virtual offset = base - transform.X. On stop/seek the transform is
        // committed back into a real ScrollToHorizontalOffset.
        private TranslateTransform? _playbackScrollTransform;
        private double _playbackScrollBaseOffset;
        private bool _transformScrollActive;

        // Frame-time-based visual clock (ISS-009 round 6). WPF's Rendering
        // callbacks fire at irregular wall-clock moments (observed alternating
        // ~13/~30 ms) even when frames present on schedule; sampling the audio
        // clock at callback time therefore produces uneven motion steps —
        // judder — independent of scene cost. The visual position instead
        // advances by RenderingTime deltas (the frame's INTENDED display
        // time, quantized to whole refresh periods) at the current tempo
        // rate, with a gentle proportional pull toward the audio clock to
        // bound drift. Audio, highlights and end detection keep using the
        // scheduler clock directly.
        private double _visualTicks;
        private bool _visualClockValid;
        private double _playbackTicksPerQuarterForVisual = 480;

        private double _perfTickMaxMs;          // worst OnPlayTimerTick self-time
        private int _timerThrottleCounter;      // ~10 Hz gate for text displays

        // Playback perf instrumentation (ISS-009): summarized to the Inspector
        // log every ~2 s while playing, so stutter reports come with numbers.
        private Stopwatch? _perfWatch;
        private double _perfLastFrameMs;
        private double _perfMaxFrameGapMs;
        private int _perfFrameCount;
        private double _perfLastReportMs;
        private int _perfGc0, _perfGc1, _perfGc2;
        private int _perfGapOver20, _perfGapOver33;     // dropped-frame counts per window
        private double _perfHandlerMaxMs;               // worst self-time of the frame handler
        private Diagnostics.PlaybackFrameBreakdown? _frameBreakdown;   // what the UI thread did between frames (2026-12-08)
        private double _perfWorstScrollMs, _perfWorstPlayheadMs;      // the slowest handler run, split: scroll and read-outs / playhead and cursor

        private class PlaybackNote { public int Pitch { get; init; } public int Channel { get; init; } public long Start { get; init; } public long End { get; init; } public int Velocity { get; init; } public ProgenitorLink? ProgenitorLink { get; init; } public Services.Playback.AftertouchCurveSnapshot? Curve { get; init; } public ChannelAftertouch Aftertouch { get; init; } = ChannelAftertouch.Default; public int Expression { get; init; } = ChannelMetadata.FullExpression; }

        /// <summary>SoundfontPlayer obtained from the ViewModel (shared app-level instance).</summary>
        private SoundfontPlayer? SfPlayer => VM?.SoundfontPlayer;

        private PianoRollViewModel? VM => DataContext as PianoRollViewModel;

        /// <summary>
        /// The composition open in this roll, or null (asset mode, or nothing
        /// loaded). The Audio/MIDI dialog edits its two output toggles (D281
        /// first amendment) through this.
        /// </summary>
        public Composition? LoadedComposition => _composition;
        private bool _vmEventsHooked;
        private ChannelViewSetsDialog? _channelViewSetsDialog;
        private TransportDialogLite? _transportDialog;

        /// <summary>
        /// True while the Channel View Sets dialog is open. Surfaced as a
        /// dependency property so the <c>OnOffBorderChannel</c> style's
        /// DataTrigger (bound via RelativeSource AncestorType=UserControl)
        /// can highlight the "+" button while the dialog is visible. Updated
        /// only from the dialog open/close path in this code-behind.
        /// </summary>
        public static readonly DependencyProperty IsChannelViewSetsOpenProperty =
            DependencyProperty.Register(
                nameof(IsChannelViewSetsOpen),
                typeof(bool),
                typeof(PianoRollView),
                new PropertyMetadata(false));

        public bool IsChannelViewSetsOpen
        {
            get => (bool)GetValue(IsChannelViewSetsOpenProperty);
            private set => SetValue(IsChannelViewSetsOpenProperty, value);
        }

        private double _keyboardVerticalScale = 1.0;
        private DependencyPropertyDescriptor? _noteLaneVScaleDescriptor;
        private NoteChannelLane? _trackedNoteLaneForVerticalScale;
        private bool _suppressPersistedNoteRowHeightSave;

        private bool _autoMinVerticalApplied;
        private const double KeyboardNoteHeight = 30.0;
        private const double MinVerticalRowHeightPx = 4.0;
        // Default opening row height for note lanes when the piano roll is first displayed.
        // Sits 4 px above the absolute minimum so lanes don't open at the floor; the user can still
        // manually roll them down to MinVerticalRowHeightPx via vertical zoom.
        private const double DefaultOpeningRowHeightPx = MinVerticalRowHeightPx + 4.0;

        private static bool _rollUpRanThisSession = false;

        private bool _hasAnyNotes;

        // Pitch focus state
        private bool _pitchFocusActive;
        private int _pitchFocusMin;
        private int _pitchFocusMax;
        private const int PitchFocusMargin = 4; // semitones of margin above/below note range
        private static readonly IReadOnlyList<BeatLineOption> _beatLineOptions = new ReadOnlyCollection<BeatLineOption>(new[]
        {
            new BeatLineOption { DisplayText = new MetricLength(1).UnicodeSymbol, MenuKey = "whole", DurationChronons = ChrononTime.CHRONONS_PER_WHOLE_NOTE },
            new BeatLineOption { DisplayText = new MetricLength(2, 1).UnicodeSymbol, MenuKey = "dotted-half", DurationChronons = ChrononTime.GetNoteLength(2, 1) },
            new BeatLineOption { DisplayText = new MetricLength(2).UnicodeSymbol, MenuKey = "half", DurationChronons = ChrononTime.CHRONONS_PER_HALF_NOTE },
            new BeatLineOption { DisplayText = new MetricLength(4, 1).UnicodeSymbol, MenuKey = "dotted-quarter", DurationChronons = ChrononTime.GetNoteLength(4, 1) },
            new BeatLineOption { DisplayText = new MetricLength(4).UnicodeSymbol, MenuKey = "quarter", DurationChronons = ChrononTime.CHRONONS_PER_QUARTER_NOTE },
            new BeatLineOption { DisplayText = new MetricLength(8).UnicodeSymbol, MenuKey = "eighth", DurationChronons = ChrononTime.CHRONONS_PER_EIGHTH_NOTE },
            new BeatLineOption { DisplayText = new MetricLength(16).UnicodeSymbol, MenuKey = "sixteenth", DurationChronons = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE }
        });

        public IReadOnlyList<string> BeatLineMenuItems => _beatLineOptions.Select(option => option.MenuKey).ToList();

        public bool ShowBeatLines
        {
            get => (bool)GetValue(ShowBeatLinesProperty);
            set => SetValue(ShowBeatLinesProperty, value);
        }

        public static readonly DependencyProperty ShowBeatLinesProperty = DependencyProperty.Register(
            nameof(ShowBeatLines), typeof(bool), typeof(PianoRollView), new PropertyMetadata(false, OnBeatLinesStateChanged));

        public string SelectedBeatLineDisplayText
        {
            get => (string)GetValue(SelectedBeatLineDisplayTextProperty);
            private set => SetValue(SelectedBeatLineDisplayTextProperty, value);
        }

        public static readonly DependencyProperty SelectedBeatLineDisplayTextProperty = DependencyProperty.Register(
            nameof(SelectedBeatLineDisplayText), typeof(string), typeof(PianoRollView), new PropertyMetadata(_beatLineOptions[4].DisplayText));

        public ulong SelectedBeatLineDurationChronons
        {
            get => (ulong)GetValue(SelectedBeatLineDurationChrononsProperty);
            private set => SetValue(SelectedBeatLineDurationChrononsProperty, value);
        }

        public static readonly DependencyProperty SelectedBeatLineDurationChrononsProperty = DependencyProperty.Register(
            nameof(SelectedBeatLineDurationChronons), typeof(ulong), typeof(PianoRollView), new PropertyMetadata(ChrononTime.CHRONONS_PER_QUARTER_NOTE, OnBeatLinesStateChanged));

        public double BeatLineOpacity
        {
            get => (double)GetValue(BeatLineOpacityProperty);
            set => SetValue(BeatLineOpacityProperty, value);
        }

        public static readonly DependencyProperty BeatLineOpacityProperty = DependencyProperty.Register(
            nameof(BeatLineOpacity), typeof(double), typeof(PianoRollView), new PropertyMetadata(0.35, OnBeatLinesStateChanged));

        private static void OnBeatLinesStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is PianoRollView view)
            {
                view.ApplyBeatLinesToVisibleLanes();
            }
        }

        private void ApplyBeatLinesToVisibleLanes()
        {
            try
            {
                if (DeepHost == null) return;

                foreach (var lane in FindVisualChildren<NoteChannelLane>(DeepHost))
                {
                    lane.ShowBeatLines = ShowBeatLines;
                    lane.BeatLineDurationChronons = SelectedBeatLineDurationChronons;
                    lane.BeatLineOpacity = BeatLineOpacity;
                    lane.RenderContent();
                }
            }
            catch { }
        }

        /// <summary>
        /// Repaints every visible lane without touching any note. Used when a colour
        /// preference changes — Settings ▸ Asset Mode Note Colour — so the new colour
        /// appears at once instead of at the next render the user happens to cause.
        /// </summary>
        public void RepaintLanes()
        {
            try
            {
                if (DeepHost == null) return;

                foreach (var lane in FindVisualChildren<NoteChannelLane>(DeepHost))
                    lane.RenderContent();
                // D568: the Settings window's OK may have changed how often bar numbers appear.
                DrawLaneBars();
            }
            catch { }
        }

        public void ApplyBeatLineOpacityPercent(double opacityPercent)
        {
            BeatLineOpacity = Math.Clamp(opacityPercent, 0.0, 100.0) / 100.0;
            ApplyBeatLinesToVisibleLanes();
        }

        public double GetBeatLineOpacityPercent()
        {
            return Math.Clamp(BeatLineOpacity * 100.0, 0.0, 100.0);
        }

        /// <summary>Live-apply reverb to this view's player (Audio Settings preview).</summary>
        public void ApplyReverb(Services.Playback.ReverbSettings settings)
            => SfPlayer?.ApplyReverb(settings);

        /// <summary>
        /// Live-apply the set of sounding stops to this view's player (Audio Settings
        /// preview). Changing only a level is heard immediately; turning a stop on or
        /// off rebuilds the player, which silences anything currently sounding.
        /// </summary>
        public void ApplyStopSet(Services.Playback.SoundfontStopSet stopSet)
            => SfPlayer?.ApplyStopSet(stopSet);

        private void LoadBeatLineOpacitySetting()
        {
            try
            {
                var settings = new Services.Settings.SharedSettingsStore().Load();
                ApplyBeatLineOpacityPercent(settings.BeatLineOpacityPercent);
            }
            catch
            {
                ApplyBeatLineOpacityPercent(35.0);
            }
        }

        public static readonly DependencyProperty IsHelpOpenProperty = DependencyProperty.Register(
            nameof(IsHelpOpen), typeof(bool), typeof(PianoRollView), new PropertyMetadata(false));
        public bool IsHelpOpen
        {
            get => (bool)GetValue(IsHelpOpenProperty);
            private set => SetValue(IsHelpOpenProperty, value);
        }
        private HelpWindow? _helpWindow;

        // ----------------------------------------------------------------------------------
        // Selection -> Navigator-tree highlight linkage.
        //
        // When LinkSelectionToTree is ON, selecting a note in the piano roll pushes the
        // note's ProgenitorLink.SourceWordId to the Deep Structure (Navigator) tree,
        // which highlights the originating WordNode. This makes the structural origin of
        // sounding events visible at a glance during composition editing.
        //
        // The DP defaults to OFF (purely view-state, not persisted). Toggling OFF clears
        // any previously pushed highlight so a stale selection is not left visible after
        // the user disables the linkage. Notes lacking a progenitor link (user-entered notes,
        // rests, artifacts) are silently ignored — we only push when SourceWordId is set.
        //
        // REGRESSION MAGNET: this toggle's entire visible effect depends on
        // MainWindow.ShowActiveChantTreeForSelection, which MUST keep working after the
        // Diatonic Modal Monophony Studio window closes (it falls back to the last chant tree shown
        // this session — see the invariants documented on that method). Manual check
        // after touching anything in this chain: generate a chant → close the studio →
        // click this toggle → the Navigator must open showing the chant.
        // ----------------------------------------------------------------------------------
        public bool LinkSelectionToTree
        {
            get => (bool)GetValue(LinkSelectionToTreeProperty);
            set => SetValue(LinkSelectionToTreeProperty, value);
        }

        public static readonly DependencyProperty LinkSelectionToTreeProperty = DependencyProperty.Register(
            nameof(LinkSelectionToTree), typeof(bool), typeof(PianoRollView),
            new PropertyMetadata(false, OnLinkSelectionToTreeChanged));

        private static void OnLinkSelectionToTreeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not PianoRollView view) return;
            bool newOn = (bool)e.NewValue;
            TraceLogger.LogInspectorEvent("LinkToTree",
                $"Toggle changed -> {(newOn ? "ON" : "OFF")}");
            if (newOn)
            {
                // Ensure the chant tree is shown so highlight pushes have a
                // tree to resolve against.
                view.GetOwningMainWindow()?.ShowActiveChantTreeForSelection();

                // Honor the button's tooltip contract (user directive,
                // 2026-06-11, reversing the earlier "double-click/playback
                // only" decision): turning the link ON immediately highlights
                // the currently-selected note's source word. Deferred to
                // Background priority so the Navigator panel and 3D scene
                // finish layout/render of a freshly-pushed tree before the
                // selection highlight is applied. No selected note (or one
                // without a ProgenitorLink) is a silent no-op.
                view.Dispatcher.BeginInvoke(
                    new Action(view.PushCurrentSelectionToNavigator),
                    System.Windows.Threading.DispatcherPriority.Background);
            }
            else
            {
                view.GetOwningMainWindow()?.ClearNavigatorSelection();
            }
        }

        private MainWindow? GetOwningMainWindow()
        {
            return Window.GetWindow(this) as MainWindow;
        }
        // ── Dropped files (D355, his order 2026-10-11) ──────────────────────────

        /// <summary>
        /// A file dragged over the roll is offered as a drop when it is a MIDI file or a
        /// composition file; anything else shows the no-drop cursor. The opening itself
        /// is the main window's (<see cref="MainWindow.OpenDroppedFile"/>), which owns
        /// the question of what becomes of the composition already open.
        /// </summary>
        private void PianoRollRoot_DragOver(object sender, DragEventArgs e)
        {
            if (!_dragImageHidden) SetShellDragImageShown(false);
            e.Effects = DroppedOpenablePath(e) != null ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void PianoRollRoot_DragLeave(object sender, DragEventArgs e)
        {
            if (_dragImageHidden) SetShellDragImageShown(true);
        }

        // The shell draws its own picture of the dragged file beside the pointer — a MIDI
        // file came with what looked like a photograph (his report 2026-10-14). While the
        // file is over the roll the shell's drag-image manager is asked to hide it, so only
        // the pointer is seen (the arrow with the copy sign); it is shown again when the
        // file leaves the roll or is dropped.
        private ShellDragImage.IDropTargetHelper? _dropTargetHelper;
        private bool _dragImageHidden;

        private void SetShellDragImageShown(bool shown)
        {
            try
            {
                _dropTargetHelper ??= (ShellDragImage.IDropTargetHelper)new ShellDragImage.DragDropHelper();
                _dropTargetHelper.Show(shown);
                _dragImageHidden = !shown;
            }
            catch { }
        }

        private static class ShellDragImage
        {
            [System.Runtime.InteropServices.ComImport,
             System.Runtime.InteropServices.Guid("4657278A-411B-11d2-839A-00C04FD918D0")]
            public class DragDropHelper { }

            [System.Runtime.InteropServices.ComImport,
             System.Runtime.InteropServices.Guid("4657278B-411B-11d2-839A-00C04FD918D0"),
             System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
            public interface IDropTargetHelper
            {
                void DragEnter(IntPtr targetWindow, System.Runtime.InteropServices.ComTypes.IDataObject data, ref ShellPoint point, int effect);
                void DragLeave();
                void DragOver(ref ShellPoint point, int effect);
                void Drop(System.Runtime.InteropServices.ComTypes.IDataObject data, ref ShellPoint point, int effect);
                void Show([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)] bool show);
            }

            [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
            public struct ShellPoint { public int X; public int Y; }
        }

        private void PianoRollRoot_Drop(object sender, DragEventArgs e)
        {
            SetShellDragImageShown(true);
            string? path = DroppedOpenablePath(e);
            if (path == null) return;
            e.Handled = true;
            // After the drag's own message loop has let go, so the boxes the opening may
            // show do not sit inside the drop callback.
            Dispatcher.BeginInvoke(new Action(() => GetOwningMainWindow()?.OpenDroppedFile(path)),
                DispatcherPriority.Background);
        }

        /// <summary>The first dropped file the roll can open, or null.</summary>
        private static string? DroppedOpenablePath(DragEventArgs e)
        {
            if (e.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return null;
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return null;
            foreach (var file in files)
            {
                if (Services.Midi.MidiFileImporter.IsMidiPath(file)) return file;
                if (string.Equals(System.IO.Path.GetExtension(file),
                        Services.Serialization.CompositionFileService.FileExtension,
                        StringComparison.OrdinalIgnoreCase))
                    return file;
            }
            return null;
        }


        // Called (deferred) by the toggle's ON transition so the button does
        // what its tooltip promises: highlight the selected note's source word
        // the moment the link is enabled. Routes through the same gated entry
        // point as the right-click Properties path, so the no-link / no-selection cases
        // no-op identically.
        private void PushCurrentSelectionToNavigator()
        {
            var note = VM?.SelectedNote;
            RequestNavigatorHighlightForNote(note);
        }

        /// <summary>
        /// Public entry point used by the note lane's right-click Properties item
        /// (a double-click until D460 second amendment) to
        /// request a Navigator-tree highlight for the source word of the given
        /// note. Gated by <see cref="LinkSelectionToTree"/>: when the toggle is
        /// off, this is a silent no-op. Notes lacking a <see cref="ProgenitorLink"/>
        /// (user-entered notes, rests, artifacts) also no-op.
        /// </summary>
        public void RequestNavigatorHighlightForNote(ZyNote? note)
        {
            if (!LinkSelectionToTree) return;
            var progenitorLink = note?.ProgenitorLink;
            var sourceWordId = progenitorLink?.SourceWordId;
            TraceLogger.LogInspectorEvent("LinkToTree",
                $"Push: note={(note != null ? "set" : "null")}, " +
                $"hasProgenitorLink={(note?.ProgenitorLink != null)}, " +
                $"sourceWordId='{sourceWordId ?? "<null>"}', " +
                $"mainWindow={(GetOwningMainWindow() != null ? "ok" : "null")}");
            if (!progenitorLink.HasValue || string.IsNullOrEmpty(sourceWordId)) return;
            GetOwningMainWindow()?.SelectNavigatorNodeByProgenitorLink(progenitorLink.Value);
        }

        /// <summary>
        /// Reveals the owning word node for a NON-note surface event (a breath/
        /// cadence rest, now stamped with the preceding word's id — ISS-075).
        /// Mirrors the single-click note → Navigator push: a rest cannot flow
        /// through <see cref="PianoRollViewModel.SelectedNote"/> (it is not a
        /// <see cref="ZyNote"/>), so the lane calls this directly. Ungated, like
        /// the note <c>SelectedNote</c> sync, so clicking a rest selects its node.
        /// Events without a source-word link (user-drawn rests, artifacts, gap
        /// fill) silently no-op.
        /// </summary>
        public void SyncSelectionFromNonNoteEvent(ChannelEvent? evt)
        {
            var link = evt?.ProgenitorLink;
            if (link is null || string.IsNullOrEmpty(link.Value.SourceWordId)) return;
            GetOwningMainWindow()?.SelectNavigatorNodeByProgenitorLink(link.Value);
        }

        public event EventHandler<bool>? TransportAvailabilityRequested;

        /// <summary>
        /// Fires when the user manually jumps the playhead via an atomic
        /// operation — transport buttons (rewind, advance, step, etc.) or a
        /// marker-lane click. Does NOT fire during playback advancement (which
        /// uses the lower-level <c>PositionPlayheadByTicks</c> path) and does
        /// NOT fire during a playhead drag (which uses the separate
        /// <see cref="PlayheadDragStarted"/> / <see cref="PlayheadDragReleased"/>
        /// pair). Listeners typically use this to clear stale UI selections so
        /// the user starts from a clean state after the jump.
        /// </summary>
        public event EventHandler? PlayheadManuallyMoved;

        /// <summary>
        /// Fires when the user grabs the PlayheadHandle to begin dragging.
        /// Distinct from <see cref="PlayheadManuallyMoved"/> because a drag is
        /// a held interaction: listeners may want to suppress UI surfaces
        /// (e.g., blank the navigator tree) for the duration of the drag and
        /// restore them on <see cref="PlayheadDragReleased"/>.
        /// </summary>
        public event EventHandler? PlayheadDragStarted;

        /// <summary>
        /// Fires when the user releases the PlayheadHandle after dragging.
        /// Pairs with <see cref="PlayheadDragStarted"/>. Listeners typically
        /// restore surfaces hidden on drag-start and reflect the new playhead
        /// position (e.g., select the word at the new chronon).
        /// </summary>
        public event EventHandler? PlayheadDragReleased;

        private bool _keyboardDrawnAfterNonZeroHeight;

        private void RaiseTransportAvailabilityFromVisibility()
        {
            try
            {
                bool isDisplayed = IsVisible && Visibility == Visibility.Visible;
                TransportAvailabilityRequested?.Invoke(this, isDisplayed);
            }
            catch { }
        }

        private void EnsureKeyboardDrawnWhenSized()
        {
            try
            {
                if (PianoKeysCanvas == null) return;
                if (_keyboardDrawnAfterNonZeroHeight) return;
                if (PianoKeysCanvas.ActualHeight <= 0) return;

                DrawPianoKeyboard();
                _keyboardDrawnAfterNonZeroHeight = true;

                PianoKeysCanvas.SizeChanged -= PianoKeysCanvas_SizeChanged;
            }
            catch { }
        }

        private void PianoKeysCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            EnsureKeyboardDrawnWhenSized();
        }

        private void BeatLineDisplayButton_Click(object sender, MouseButtonEventArgs e)
        {
            try
            {
                if (BeatLineSelectorPopup != null)
                {
                    BeatLineSelectorPopup.IsOpen = !BeatLineSelectorPopup.IsOpen;
                }
            }
            catch { }
        }

        private void BeatLineMenuItem_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is FrameworkElement { Tag: string menuText })
                {
                    var option = _beatLineOptions.FirstOrDefault(candidate => candidate.MenuKey == menuText);
                    if (option != null)
                    {
                        SelectedBeatLineDisplayText = option.DisplayText;
                        SelectedBeatLineDurationChronons = option.DurationChronons;
                        ShowBeatLines = true;
                    }
                }
            }
            catch { }
            finally
            {
                if (BeatLineSelectorPopup != null)
                    BeatLineSelectorPopup.IsOpen = false;
            }
        }

        private void SnapToDisplayGlyph_Click(object sender, MouseButtonEventArgs e)
        {
            try
            {
                if (SnapToSelectorPopup != null)
                {
                    SnapToSelectorPopup.IsOpen = !SnapToSelectorPopup.IsOpen;
                }
            }
            catch { }
        }

        private void SnapToMenuItem_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is FrameworkElement { Tag: string label } && VM != null)
                {
                    var option = VM.SnapToOptions.FirstOrDefault(candidate => string.Equals(candidate.Label, label, StringComparison.Ordinal));
                    if (option != null)
                    {
                        VM.SelectedSnapTo = option;
                    }
                }
            }
            catch { }
            finally
            {
                if (SnapToSelectorPopup != null)
                    SnapToSelectorPopup.IsOpen = false;
            }
        }

        private void EnsureRollBackground()
        {
            try
            {
                if (TimelineScrollViewer == null) return;

                if (_composition == null)
                {
                    TimelineScrollViewer.Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));
                }
                else if (VM?.IsAssetMode == true)
                {
                    TimelineScrollViewer.Background = new SolidColorBrush(Color.FromArgb(10, 0, 255, 0));
                }
                else
                {
                    TimelineScrollViewer.Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));
                }
            }
            catch { }
        }

        private static double ClampNoteLaneVerticalScale(double verticalScale)
        {
            return System.Math.Clamp(verticalScale, MinVerticalRowHeightPx / NoteHeight, MaxScale);
        }

        private static double ClampNoteRowHeightPx(double rowHeightPx)
        {
            return System.Math.Clamp(rowHeightPx, MinVerticalRowHeightPx, NoteHeight * MaxScale);
        }

        private static double NoteRowHeightPxToVerticalScale(double rowHeightPx)
        {
            return ClampNoteLaneVerticalScale(ClampNoteRowHeightPx(rowHeightPx) / NoteHeight);
        }

        private static bool TryGetSavedNoteRowHeightPx(out double rowHeightPx)
        {
            rowHeightPx = 0;
            try
            {
                var settings = new Services.Settings.SharedSettingsStore().Load();
                if (settings.PianoRollNoteRowHeightPx is not double savedRowHeightPx
                    || double.IsNaN(savedRowHeightPx)
                    || double.IsInfinity(savedRowHeightPx))
                {
                    return false;
                }

                rowHeightPx = ClampNoteRowHeightPx(savedRowHeightPx);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private bool ApplySavedNoteRowHeightIfAvailable()
        {
            if (!TryGetSavedNoteRowHeightPx(out double rowHeightPx))
                return false;

            ApplyNoteLaneVerticalScale(NoteRowHeightPxToVerticalScale(rowHeightPx));
            return true;
        }

        private void ApplyNoteLaneVerticalScale(double verticalScale)
        {
            try
            {
                if (DeepHost == null) return;

                verticalScale = ClampNoteLaneVerticalScale(verticalScale);
                _suppressPersistedNoteRowHeightSave = true;

                foreach (var lane in FindVisualChildren<NoteChannelLane>(DeepHost))
                {
                    lane.VerticalScale = verticalScale;
                }

                try { DeepHost.NotesVerticalScale = verticalScale; } catch { }
                _keyboardVerticalScale = verticalScale;
                DrawPianoKeyboard();
                EnsureKeyboardDrawnWhenSized();
            }
            catch { }
            finally
            {
                _suppressPersistedNoteRowHeightSave = false;
            }
        }

        private void PersistNoteRowHeightFromVerticalScale(double verticalScale)
        {
            if (_suppressPersistedNoteRowHeightSave || _behindAnotherWindow)
                return;

            try
            {
                double rowHeightPx = ClampNoteRowHeightPx(NoteHeight * ClampNoteLaneVerticalScale(verticalScale));
                var settingsStore = new Services.Settings.SharedSettingsStore();
                var settings = settingsStore.Load();

                if (settings.PianoRollNoteRowHeightPx is double savedRowHeightPx
                    && !double.IsNaN(savedRowHeightPx)
                    && !double.IsInfinity(savedRowHeightPx)
                    && System.Math.Abs(savedRowHeightPx - rowHeightPx) < 0.0001)
                {
                    return;
                }

                settings.PianoRollNoteRowHeightPx = rowHeightPx;
                settingsStore.Save(settings);
            }
            catch { }
        }

        public PianoRollView() : this(new PianoRollViewModel(), behindAnotherWindow: false) { }

        /// <summary>
        /// A piano roll that stands, not shown, behind a window whose Notation writes through it (ruling C204,
        /// thirty-fourth amendment: the Figure window). It takes nothing from the MIDI input, opens no window of its
        /// own, takes the keypad from no other window and saves no setting of the main window's roll.
        /// </summary>
        public PianoRollView(PianoRollViewModel viewModel) : this(viewModel, behindAnotherWindow: true) { }

        /// <summary>True for a roll that stands behind another window and is never shown.</summary>
        private readonly bool _behindAnotherWindow;

        private PianoRollView(PianoRollViewModel viewModel, bool behindAnotherWindow)
        {
            _behindAnotherWindow = behindAnotherWindow;
            InitializeComponent();
            HelpCardsHidden = Services.Settings.HelpCardVisibility.IsHiddenFor(HelpCardSettingKey);
            ApplyHelpCardsButtonState();
            // Subscribe to suite-level intensity changes from the Dynamics dialog.
            // We're the right owner since we have access to the active workspace/composition
            // and their velocity envelopes.
            //
            // Subscribe on every Load and tear down on every Unload. WPF unloads
            // and later reloads this control (tab switches, window layering,
            // opening the Diatonic Modal Monophony Studio over the main window). Subscribing once in
            // the constructor while unsubscribing on Unloaded permanently lost the
            // subscription after the first unload — so the Dynamics dialog's OK had
            // no subscriber and silently did nothing. The -= before += keeps the
            // re-subscription idempotent across repeated Loaded events.
            Loaded += (_, __) =>
            {
                Views.Dialogs.DynamicsDialog.IntensityApplyRequested -= OnSuiteIntensityApplyRequestedAsync;
                Views.Dialogs.DynamicsDialog.IntensityApplyRequested += OnSuiteIntensityApplyRequestedAsync;
            };
            Unloaded += (_, __) => Views.Dialogs.DynamicsDialog.IntensityApplyRequested -= OnSuiteIntensityApplyRequestedAsync;
            SelectedBeatLineDisplayText = _beatLineOptions[4].DisplayText;
            SelectedBeatLineDurationChronons = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            LoadBeatLineOpacitySetting();
            LoadHoverNoteInfoSetting();

            try
            {
                UpdateTransportAvailability(isActive: false);
            }
            catch { }

            DataContext = viewModel;
            if (VM != null && !_vmEventsHooked)
            {
                VM.PropertyChanged += OnViewModelPropertyChanged;
                VM.OpenChannelViewSetsRequested += Vm_OpenChannelViewSetsRequested;
                VM.ChordKeypadLitKeysChanged += Vm_ChordKeypadLitKeysChanged;
                VM.ChordInEditChanged += Vm_ChordInEditChanged;           // D381
                VM.KeypadChordNameChanged += Vm_KeypadChordNameChanged;   // D381
                if (PianoKeypad != null)
                    PianoKeypad.ChordAnalysisAllNotesChanged += Keypad_ChordAnalysisAllNotesChanged;
                VM.FunctionCurveChanged += OnViewModelFunctionCurveChanged;
                VM.AssetModeChanged += OnAssetModeChanged;
                VM.AssetSetAsideForComposition += Vm_AssetSetAsideForComposition;   // D422 first amendment
                VM.TupletStripRequested += Vm_TupletStripRequested;
                VM.TupletEditRestored += Vm_TupletEditRestored;
                VM.MarkerModeChanged += OnMarkerModeChanged;
                VM.MarkersChanged += OnMarkersChanged;
                // MIDI recording (D326): the MIDI page's Start / Stop key drives this
                // transport, and what arrives on the MIDI input is collected during a take.
                VM.RecordTakeToggleRequested += (_, __) => ToggleTake();
                VM.RecordChannelListRequested += (_, __) => OpenRecordChannelList();
                if (!behindAnotherWindow)
                    Services.Midi.MidiInputService.Instance.NoteReceived += _takeCapture.OnNoteReceived;
                VM.SelectedNoteLengthChangeRequested += Vm_SelectedNoteLengthChangeRequested;
                VM.SelectedChordLengthChangeRequested += Vm_SelectedChordLengthChangeRequested;
                VM.SelectedChordReplaceRequested += Vm_SelectedChordReplaceRequested;
                VM.SelectedNoteRestRequested += Vm_SelectedNoteRestRequested;
                VM.SelectedNoteTieRequested += Vm_SelectedNoteTieRequested;   // D431 second amendment
                VM.SelectedRestRetypeRequested += Vm_SelectedRestRetypeRequested;   // D433
                VM.SelectedNoteInsertRequested += Vm_SelectedNoteInsertRequested;   // D439
                VM.SelectedNoteDecomposeRequested += Vm_SelectedNoteDecomposeRequested;   // D439
                VM.SelectedRestDecomposeRequested += Vm_SelectedRestDecomposeRequested;   // D439 second amendment
                VM.WholeTupletReplaceRequested = ReplaceSelectedWholeTuplet;                 // D542 second amendment
                VM.SelectionDecomposeRequested = DecomposeSelectedGroup;                     // D439 first amendment
                VM.SelectionLengthRequested = length => ChangeSelectedGroup(lane => lane.TrySetSelectionLength(length));   // D439 fifth amendment
                VM.SelectionRestRequested = (length, artifact) => ChangeSelectedGroup(lane => lane.TryGiveSelectionRests(length, artifact));   // D439 sixth amendment
                VM.SelectionDotsRequested = dots => ChangeSelectedGroup(lane => lane.TryToggleSelectionDots(dots));         // D439 fifth amendment
                VM.SelectedNoteKeyMenuRequested = OpenSelectedNoteKeyMenu;                   // D547
                VM.SelectedNoteConvertToRestRequested += Vm_SelectedNoteConvertToRestRequested;   // D547
                WirePitchKeys(VM);                                                           // D555
                WireSharedSelection(VM);                                                     // D561
                WireTransposition(VM);                                                       // D577
                VM.ChordCommitRequested += Vm_ChordCommitRequested;
                VM.ChordDoublingRequested += Vm_ChordDoublingRequested;
                VM.ChordChangeRequested += Vm_ChordChangeRequested;   // D178 second amendment
                VM.AssetFunctionCurveCapture = CaptureAssetFunctionCurves;
                VM.StatusText = $"Mode: {VM.ModeName}";
                if (VM.Composition != null) LoadComposition(VM.Composition);
                _vmEventsHooked = true;
            }

            // When the keypad closes, restore its normal anchoring under the toggle button —
            // marker-mode entry may have moved it to the click point (OpenKeypadNearScreenPoint).
            if (KeyPadPopup != null)
                KeyPadPopup.Closed += (_, __) =>
                {
                    // Not when set aside for another window (D392 second amendment) or hidden
                    // with the roll: it is to come back where it was.
                    if (_hidingKeypadWithRoll) return;
                    KeyPadPopup.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                    KeyPadPopup.HorizontalOffset = 0;
                    KeyPadPopup.VerticalOffset = 0;
                };
            // D392: one keypad at a time, program-wide; this one joins the rule.
            if (!behindAnotherWindow) Controls.KeypadCoordinator.Register(this);

            Loaded += PianoRollView_Loaded;
            MouseDown += (_, e) => FocusScrubTarget(e.OriginalSource as DependencyObject);
            // Reclaim keyboard focus for a scrub lane when the user clicks in the piano
            // roll (ISS-066). Tunneling PreviewMouseDown fires even when a child marks the
            // click handled. Focus a NoteChannelLane (NOT the root) so arrows scrub instead
            // of walking focus out to the Navigator. Instrumented (startup-log.txt +
            // Inspector "ArrowDiag") so the focus flow can be confirmed.
            PreviewMouseDown += (_, e) =>
            {
                var before = System.Windows.Input.Keyboard.FocusedElement as System.Windows.FrameworkElement;
                bool within = IsKeyboardFocusWithin;
                FocusScrubTarget(e.OriginalSource as DependencyObject);
                var after = System.Windows.Input.Keyboard.FocusedElement as System.Windows.FrameworkElement;
                ArrowDiag($"PianoRoll.PreviewMouseDown src={e.OriginalSource?.GetType().Name} within={within} before={before?.GetType().Name} after={after?.GetType().Name}");
            };
            PreviewKeyDown += UserControl_PreviewKeyDown;
            PreviewKeyUp += UserControl_PreviewKeyUp;

            try
            {
                if (PianoKeysCanvas != null)
                {
                    PianoKeysCanvas.SizeChanged -= PianoKeysCanvas_SizeChanged;
                    PianoKeysCanvas.SizeChanged += PianoKeysCanvas_SizeChanged;
                }
            }
            catch { }

            EnsureRollBackground();

            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                try
                {
                    if (DeepHost != null)
                    {
                        DeepHost.LanesRebuilt -= DeepHost_LanesRebuilt;
                        DeepHost.LanesRebuilt += DeepHost_LanesRebuilt;
                        DeepHost.SizeChanged -= DeepHost_SizeChanged;
                        DeepHost.SizeChanged += DeepHost_SizeChanged;
                    }
                }
                catch { }
            }));

            IsVisibleChanged += (_, __) => RaiseTransportAvailabilityFromVisibility();
            IsVisibleChanged += (_, __) => SyncAccessoriesToRollVisibility();
            Unloaded += (_, __) => TransportAvailabilityRequested?.Invoke(this, false);
            Unloaded += (_, __) => HideAccessoriesWithRoll();
            Loaded += (_, __) => { StartSaveLightTimer(); ApplySaveLight(VM?.SaveLightLit == true); };   // D478
            Unloaded += (_, __) => StopSaveLightTimer();
            Loaded += (_, __) => HookEditSpan();     // D480
            Unloaded += (_, __) => UnhookEditSpan();
            // The docking layout can unload and reload the roll while it stays on screen —
            // a Notation tab floated out of its pane does (D415). Unloaded is raised after
            // the visibility change, so its hide comes last and no visibility change follows
            // to undo it; the reload puts the roll's accessories and transport back.
            Loaded += (_, __) => RaiseTransportAvailabilityFromVisibility();
            Loaded += (_, __) => SyncAccessoriesToRollVisibility();
        }

        #region Accessories follow the roll's visibility (his order 2026-10-08)

        // His order 2026-10-08: "When the piano roll is not visible, its accessory
        // windows and controls, such as the transport, the chord at cursor, and the
        // keypad, should all be hidden." The roll's document tab going behind another,
        // or the view being unloaded, HIDES them — nothing is closed, no toggle changes
        // state on the user's behalf, no setting is written — and the roll coming back
        // shows again exactly those that were showing. Covered: the transport, the
        // chord-at-the-cursor window, the keypad, the Channel View Sets dialog, and the
        // lanes' open Event Data dialog.
        private bool _accessoriesHiddenWithRoll;
        private bool _keypadOpenBeforeHide;
        private System.Windows.Controls.Primitives.PlacementMode _keypadPlacementBeforeHide;
        private double _keypadHorizontalOffsetBeforeHide;
        private double _keypadVerticalOffsetBeforeHide;
        private bool _hidingKeypadWithRoll;
        private bool _channelViewSetsShownBeforeHide;

        /// <summary>True while the roll is actually on screen: in the visual tree and not collapsed.</summary>
        private bool IsRollDisplayed => IsVisible && Visibility == Visibility.Visible;

        private void SyncAccessoriesToRollVisibility()
        {
            if (IsRollDisplayed) ShowAccessoriesWithRoll();
            else HideAccessoriesWithRoll();
        }

        private void HideAccessoriesWithRoll()
        {
            if (_accessoriesHiddenWithRoll) return;
            _accessoriesHiddenWithRoll = true;

            try
            {
                // The keypad popup is bound two-way to its toggle, so it is closed
                // through the toggle. Its placement is kept, because the popup's own
                // Closed handler resets it to "below the toggle"; and the close is
                // flagged so KeyPadPopup_Closed does not end marker mode, which the
                // keypad carries (his order 2026-08-07) — the mode is still wanted when
                // the roll comes back.
                _keypadOpenBeforeHide = KeyPadPopup?.IsOpen == true;
                if (_keypadOpenBeforeHide && KeyPadPopup != null && KeyPadToggle != null)
                {
                    _keypadPlacementBeforeHide = KeyPadPopup.Placement;
                    _keypadHorizontalOffsetBeforeHide = KeyPadPopup.HorizontalOffset;
                    _keypadVerticalOffsetBeforeHide = KeyPadPopup.VerticalOffset;
                    _hidingKeypadWithRoll = true;
                    try { KeyPadToggle.IsChecked = false; }
                    finally { _hidingKeypadWithRoll = false; }
                }
            }
            catch { }

            try
            {
                if (_transportDialog != null && _transportDialog.IsVisible)
                    _transportDialog.Hide();
            }
            catch { }

            try
            {
                if (_cursorChordWindow != null && _cursorChordWindow.IsVisible) _cursorChordWindow.Hide();
            }
            catch { }

            try
            {
                _channelViewSetsShownBeforeHide = _channelViewSetsDialog != null && _channelViewSetsDialog.IsVisible;
                if (_channelViewSetsShownBeforeHide) _channelViewSetsDialog!.Hide();
            }
            catch { }

            try { HideBarSignaturesWithRoll(); } catch { }

            ForEachNoteLane(lane => lane.SetAccessoryWindowsVisible(false));
        }

        private void ShowAccessoriesWithRoll()
        {
            bool wereHidden = _accessoriesHiddenWithRoll;
            _accessoriesHiddenWithRoll = false;

            // The transport's own rule decides whether it shows at all — there must be
            // something to play. It is asked again now, because while the roll was away
            // EnsureTransportDialogVisibility refused to show it.
            try { EnsureTransportDialogVisibility(HasAnyPlayableNotes()); } catch { }
            // D540: the Chord at the Cursor window, while its button is on, follows the same rule
            // of bar lines; it exists only while the button is on.
            SyncCursorChordWindowToBarLines();

            if (!wereHidden) return;

            try { if (_channelViewSetsShownBeforeHide && _channelViewSetsDialog != null) _channelViewSetsDialog.Show(); } catch { }
            try { ShowBarSignaturesWithRoll(); } catch { }
            ForEachNoteLane(lane => lane.SetAccessoryWindowsVisible(true));

            try
            {
                if (_keypadOpenBeforeHide && KeyPadPopup != null && KeyPadToggle != null)
                {
                    KeyPadPopup.Placement = _keypadPlacementBeforeHide;
                    KeyPadPopup.HorizontalOffset = _keypadHorizontalOffsetBeforeHide;
                    KeyPadPopup.VerticalOffset = _keypadVerticalOffsetBeforeHide;
                    KeyPadToggle.IsChecked = true;
                }
            }
            catch { }

            _keypadOpenBeforeHide = false;
            _channelViewSetsShownBeforeHide = false;
        }

        private void ForEachNoteLane(Action<NoteChannelLane> action)
        {
            try
            {
                if (DeepHost == null) return;
                foreach (var element in FindVisualChildren<FrameworkElement>(DeepHost))
                    if (element is NoteChannelLane lane) action(lane);
            }
            catch { }
        }

        #endregion

        /// <summary>
        /// Captures the live asset-mode function-lane curves from the host's shadow
        /// composition so <see cref="PianoRollViewModel.SaveCurrentAsset"/> can persist them.
        /// </summary>
        private IReadOnlyList<(string Name, Models.Curves.IPiecewiseMeteredCurve Curve)> CaptureAssetFunctionCurves()
        {
            var result = new List<(string, Models.Curves.IPiecewiseMeteredCurve)>();
            var shadow = DeepHost?.ShadowComposition;
            if (shadow != null)
            {
                foreach (var (_, name, curve) in shadow.GetAllFunctionCurves())
                    if (curve != null && !string.IsNullOrWhiteSpace(name))
                        result.Add((name, curve));
            }
            return result;
        }

        private void OnAssetModeChanged(object? sender, EventArgs e)
        {
            UpdateAssetModeVisuals();
            ClearEditSpanForNewMaterial();   // D480: the span belongs to the material shown

            if (DeepHost != null)
            {
                try
                {
                    var rebuildMethod = DeepHost.GetType().GetMethod("Rebuild",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

                    rebuildMethod?.Invoke(DeepHost, null);
                }
                catch { }
            }

            RenderComposition();

            // Auto-fit vertical zoom and scroll to the note range of the loaded asset
            if (VM?.IsAssetMode == true && VM.InputWorkspace != null)
            {
                ScheduleAutoFitVertical(retryCount: 0);
            }

            // Refresh transport so play button enables for workspace notes
            // and the transport dialog hides when the workspace has been cleared.
            UpdateKeyboardVisibilityFromDeepHost();
            RaiseTransportAvailabilityFromVisibility();
        }

        private void UpdateAssetModeVisuals()
        {
            if (VM == null) return;

            try
            {
                if (VM.IsAssetMode)
                {
                    Cursor = Cursors.Arrow;
                    if (TimelineScrollViewer != null)
                    {
                        TimelineScrollViewer.Background = new SolidColorBrush(Color.FromArgb(10, 0, 255, 0));
                    }
                }
                else
                {
                    Cursor = Cursors.Arrow;
                    EnsureRollBackground();
                }
            }
            catch { }
        }

        // ── Mode drop list wiring (ruling D422) ──
        //
        // The list offers Composition, Performance, and Asset. The first two map
        // directly to PianoRollMode. Asset is a submenu: it is never selected by a
        // click, and a pick among its kinds arrives at ModeSelector_SubmenuEntryPicked,
        // which asks the name and begins the asset. While an asset stands set aside, a
        // click on Asset brings up the set-aside question instead of the submenu
        // (ModeSelector_SubmenuOpening, D422 third amendment).

        private bool _suppressModeSelectorChange;

        private void ModeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressModeSelectorChange) return;
            if (VM == null) return;
            if (ModeSelector?.SelectedItem is not string choice)
            {
                SyncModeSelectorFromMode();
                return;
            }

            switch (choice)
            {
                case PianoRollViewModel.ModeMenuComposition:
                case PianoRollViewModel.ModeMenuPerformance:
                    // D420 third amendment: the two entries are greyed in the list until a
                    // composition is loaded; a choice reaching here anyway changes nothing.
                    if (!VM.HasComposition)
                    {
                        SyncModeSelectorFromMode();
                        break;
                    }
                    // D383: leaving an asset that holds unsaved notes asks first.
                    bool discard = false;
                    if (!VM.IsAssetMode || ConfirmLeavingAsset("Leave the asset?", out discard, offerSetAside: true))
                    {
                        VM.Mode = choice == PianoRollViewModel.ModeMenuComposition
                            ? PianoRollViewModel.PianoRollMode.Composition
                            : PianoRollViewModel.PianoRollMode.Performance;
                        if (discard) VM.DiscardSetAsideAsset();
                    }
                    SyncModeSelectorFromMode();
                    break;
            }
        }

        /// <summary>
        /// D422 third amendment: a click on Asset while an unsaved asset stands set aside
        /// brings up the "Begin a new asset?" box at once, in place of the submenu; the
        /// list closes first. Resume returns to the asset; Discard it drops its notes and
        /// opens the list again with the asset kinds showing; Cancel changes nothing.
        /// </summary>
        private void ModeSelector_SubmenuOpening(object? sender, DropListSubmenuOpeningEventArgs e)
        {
            if (VM == null || !VM.HasSetAsideAsset || !ReferenceEquals(e.Submenu, VM.ModeMenuAssetEntry)) return;

            e.Cancel = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(AskAboutSetAsideAssetFromModeList));
        }

        /// <summary>The set-aside question asked from the Mode list's Asset entry, and its
        /// answer carried out (D422 third amendment).</summary>
        internal void AskAboutSetAsideAssetFromModeList()
        {
            if (VM == null || !VM.HasSetAsideAsset) return;

            if (ConfirmReplacingSetAsideAsset())
            {
                VM.DiscardSetAsideAsset();
                ModeSelector.OpenWithSubmenu(VM.ModeMenuAssetEntry);
            }
            SyncModeSelectorFromMode();
        }

        /// <summary>
        /// A kind picked under Asset (ruling D422): the name dialog, then the new asset.
        /// A cancelled dialog, or an unsaved asset the user chooses to keep editing
        /// (D383), changes nothing.
        /// </summary>
        private void ModeSelector_SubmenuEntryPicked(object? sender, DropListSubmenuPickedEventArgs e)
        {
            if (VM == null) return;
            if (e.Entry is not PianoRollViewModel.AssetKindMenuEntry picked) return;

            var dlg = new NewAssetNameDialog(picked.SingularName)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true)
                BeginNamedAsset(picked.Kind, dlg.AssetName, dlg.AssetMeter, dlg.AssetKey, dlg.AssetSpelling);
            SyncModeSelectorFromMode();
        }

        /// <summary>
        /// Begins a new, empty asset of <paramref name="kind"/> named
        /// <paramref name="name"/> — the name already accepted by the name dialog — after
        /// D383's question when the asset being entered holds unsaved notes. Returns
        /// whether the asset was begun.
        /// </summary>
        internal bool BeginNamedAsset(AssetKind kind, string name, ZyMeter? meter = null, KeySignature? key = null,
            ChromaticSpelling spelling = ChromaticSpelling.Flats)
        {
            if (VM == null) return false;
            // D383: beginning a new asset replaces the one being entered, so an asset
            // holding unsaved notes asks first.
            if (VM.IsAssetMode && !ConfirmLeavingAsset("Begin a new asset?", out _)) return false;
            // D422 first amendment: so does one set aside when a composition was loaded.
            if (VM.HasSetAsideAsset && !ConfirmReplacingSetAsideAsset()) return false;

            VM.BeginAssetCreation(kind, name, meter, key, spelling);   // D475: in the meter and key asked (and, second amendment, the spelling)
            if (kind == AssetKind.Melody)
                ShowMelodyHandwritingExitNotice(Window.GetWindow(this));
            SyncModeSelectorFromMode();
            return true;
        }

        /// <summary>
        /// Shown whenever the piano roll enters melody handwriting (ISS-120): the
        /// menu route (Asset Creation ▸ Melodies ▸ Handwritten Melody) and the
        /// mode combo's Create Asset… ▸ Melody route both call this after
        /// BeginAssetCreation. A notification per ruling D22 — borderless, with
        /// the don't-show-again checkbox, dismissed by a click anywhere.
        /// </summary>
        public static void ShowMelodyHandwritingExitNotice(Window? owner)
        {
            NotificationWindow.Show(
                "To exit melody handwriting, click the piano roll's Save button or its Clear button.\n\n" +
                "If the melody has not been previously saved, the Clear button deletes the current work.",
                suppressionKey: "pianoRoll.melodyHandwritingExit",
                suppressionTitle: "Melody handwriting: exit via Save or Clear",
                owner: owner);
        }

        /// <summary>
        /// Ruling D383: before asset mode is left, or its asset replaced, while the asset
        /// holds notes not yet saved, a three-way box asks: save the asset, leave and
        /// discard it, or keep editing. Keep editing is the safe answer and is what Esc,
        /// Space and the box's X give. Returns true when the caller may go ahead. A save
        /// refused (no name) keeps the asset open, so nothing is lost over it.
        /// <paramref name="discard"/> is set when the user chose to discard the notes;
        /// a caller that leaves the asset then drops them (D422 first amendment), so
        /// they do not come back on a later return to Asset mode.
        /// D422 second amendment: when the roll is leaving for Composition or Performance
        /// (<paramref name="offerSetAside"/>), a fourth answer keeps the asset as work in
        /// progress — unsaved, set aside as a loaded composition sets it aside, and
        /// brought back by Asset ▸ Resume (D422 third amendment). Not offered before a new asset, which
        /// would replace it.
        /// </summary>
        private bool ConfirmLeavingAsset(string caption, out bool discard, bool offerSetAside = false)
        {
            discard = false;
            if (VM == null || !VM.IsAssetMode || !VM.HasUnsavedAssetWork) return true;

            string name = VM.LoadedItemName;
            string named = string.IsNullOrWhiteSpace(name) ? "This asset" : $"The asset '{name}'";
            string resume = new PianoRollViewModel.ResumeAssetMenuEntry(name?.Trim() ?? string.Empty).ToString();
            int choice = MessageBoxLite.ShowChoices(
                offerSetAside
                    ? $"{named} holds notes that are not saved. Save it, keep it as work in progress, " +
                      $"or discard it. Work in progress comes back by Asset in the Mode list, then {resume}."
                    : $"{named} holds notes that are not saved. Leaving it now discards them.",
                caption, Window.GetWindow(this),
                LeavingAssetChoices(offerSetAside),
                cancelButtonText: "Keep editing",
                mode: MessageBoxLiteMode.DeletionWarning);

            if (choice == 0) return SaveAssetAsking();   // D496: asks if the name was changed
            if (offerSetAside && choice == 1)
            {
                TraceLogger.LogInspectorEvent("PianoRoll", $"Asset '{name}' kept as work in progress, unsaved.");
                return true;
            }
            if (choice == (offerSetAside ? 2 : 1))
            {
                TraceLogger.LogInspectorEvent("PianoRoll", $"Asset '{name}' left; its unsaved notes were discarded.");
                discard = true;
                return true;
            }
            return false;
        }

        /// <summary>The choice buttons of D383's box, top to bottom; "Keep as work in
        /// progress" second when the roll is leaving the asset for a composition (D422
        /// second amendment).</summary>
        internal static string[] LeavingAssetChoices(bool offerSetAside)
            => offerSetAside
                ? new[] { "Save the asset", "Keep as work in progress", "Leave and discard it" }
                : new[] { "Save the asset", "Leave and discard it" };

        /// <summary>
        /// Answers the "Begin a new asset?" box in place of the user — 0 Resume, 1 Discard
        /// it, anything else Cancel — so a test can take the box's paths without a modal
        /// window. Null, as in the program, shows the box.
        /// </summary>
        internal Func<int>? AnswerSetAsideQuestion { get; set; }

        /// <summary>
        /// D422 first amendment: before a new asset replaces one set aside when a
        /// composition was loaded, while it holds notes not yet saved, a three-way box
        /// asks: go back to it, discard it, or cancel. Returns true when the new asset
        /// may be begun. Since D422 third amendment the Mode list's Asset entry asks it
        /// at once while an asset stands set aside.
        /// </summary>
        private bool ConfirmReplacingSetAsideAsset()
        {
            if (VM == null || !VM.HasSetAsideAsset) return true;

            var resume = new PianoRollViewModel.ResumeAssetMenuEntry(VM.InputWorkspace?.Name?.Trim() ?? string.Empty);
            string named = string.IsNullOrWhiteSpace(resume.AssetName) ? "The asset" : $"The asset '{resume.AssetName}'";
            int choice = AnswerSetAsideQuestion?.Invoke() ?? MessageBoxLite.ShowChoices(
                $"{named}, set aside as work in progress, holds notes that are not saved. " +
                "Beginning a new asset discards them.",
                "Begin a new asset?", Window.GetWindow(this),
                new[] { resume.ToString(), "Discard it" },
                cancelButtonText: "Cancel",
                mode: MessageBoxLiteMode.DeletionWarning);

            if (choice == 0)
            {
                VM.ResumeSetAsideAsset();
                return false;
            }
            if (choice == 1)
            {
                TraceLogger.LogInspectorEvent("PianoRoll", $"Set-aside asset '{resume.AssetName}' discarded for a new asset.");
                return true;
            }
            return false;
        }

        /// <summary>
        /// D422 first amendment: a composition was loaded while the asset being entered
        /// held unsaved notes; the roll is in Composition mode and the asset stands set
        /// aside. Told once the composition has drawn.
        /// </summary>
        private void Vm_AssetSetAsideForComposition(object? sender, PianoRollViewModel.AssetSetAsideEventArgs e)
        {
            string piece = string.IsNullOrWhiteSpace(e.CompositionTitle) ? "The composition" : $"'{e.CompositionTitle}'";
            string asset = string.IsNullOrWhiteSpace(e.AssetName) ? "Your asset" : $"Your asset '{e.AssetName}'";
            string resume = new PianoRollViewModel.ResumeAssetMenuEntry(e.AssetName).ToString();
            string message =
                $"{piece} is loaded.\n\n" +
                $"{asset} is set aside, unsaved, with all its notes. To continue it, open the " +
                $"Mode list and choose Asset, then {resume}.";

            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
                MessageBoxLite.Show(message, "Composition loaded", Window.GetWindow(this),
                    mode: MessageBoxLiteMode.Informational)));
        }

        private void SyncModeSelectorFromMode()
        {
            if (ModeSelector == null || VM == null) return;
            // In Asset mode the closed list shows Asset (ruling D422), and so it does
            // with no composition loaded, Composition and Performance being greyed then
            // (D422 first amendment).
            object target = VM.Mode switch
            {
                PianoRollViewModel.PianoRollMode.Asset => VM.ModeMenuAssetEntry,
                _ when !VM.HasComposition => VM.ModeMenuAssetEntry,
                PianoRollViewModel.PianoRollMode.Performance => PianoRollViewModel.ModeMenuPerformance,
                _ => PianoRollViewModel.ModeMenuComposition
            };
            if (Equals(ModeSelector.SelectedItem, target)) return;

            _suppressModeSelectorChange = true;
            try { ModeSelector.SelectedItem = target; }
            finally { _suppressModeSelectorChange = false; }
        }

        private void ScheduleAutoFitVertical(int retryCount)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                double vh = TimelineScrollViewer?.ViewportHeight ?? 0;
                if (vh <= 0) vh = TimelineScrollViewer?.ActualHeight ?? 0;
                if (vh <= 0 && retryCount < 5)
                {
                    ScheduleAutoFitVertical(retryCount + 1);
                    return;
                }
                AutoFitVerticalForAsset();
            }), DispatcherPriority.Background);
        }

        /// <summary>
        /// Computes a vertical scale and scroll offset so the note range of the
        /// current asset workspace is visible and centered in the viewport.
        /// </summary>
        private void AutoFitVerticalForAsset()
        {
            try
            {
                if (VM?.InputWorkspace == null || DeepHost == null || TimelineScrollViewer == null) return;

                if (ApplySavedNoteRowHeightIfAvailable())
                    return;

                var notes = VM.InputWorkspace.GetAllNotes().ToList();
                if (notes.Count == 0) return;

                int minPitch = notes.Min(n => n.MidiNoteNum);
                int maxPitch = notes.Max(n => n.MidiNoteNum);

                // Add a margin of a few semitones so notes aren't flush against the edges
                int margin = 4;
                minPitch = System.Math.Max(LowestMidiNote, minPitch - margin);
                maxPitch = System.Math.Min(LowestMidiNote + TotalMidiNotes - 1, maxPitch + margin);

                int pitchSpan = maxPitch - minPitch + 1;
                if (pitchSpan <= 0) return;

                double viewportHeight = TimelineScrollViewer.ViewportHeight;
                if (viewportHeight <= 0) viewportHeight = TimelineScrollViewer.ActualHeight;
                if (viewportHeight <= 0) return;

                // Compress to 4px row height so the full note range is visible
                double newScale = NoteRowHeightPxToVerticalScale(MinVerticalRowHeightPx);

                // Apply the scale to all note lanes and the keyboard
                ApplyNoteLaneVerticalScale(newScale);

                // Calculate scroll offset to center the note range
                double rowH = NoteHeight * newScale;
                // Row index 0 is the highest MIDI note (LowestMidiNote + TotalMidiNotes - 1)
                int topRowIndex = (TotalMidiNotes - 1) - (maxPitch - LowestMidiNote);
                double topPx = topRowIndex * rowH;
                double rangePx = pitchSpan * rowH;
                double scrollTarget = topPx - (viewportHeight - rangePx) / 2.0;
                scrollTarget = System.Math.Max(0, scrollTarget);

                TimelineScrollViewer.ScrollToVerticalOffset(scrollTarget);
                PianoKeysScrollViewer?.ScrollToVerticalOffset(scrollTarget);
            }
            catch { }
        }

        /// <summary>
        /// Collects the min/max MIDI pitch from all notes currently visible in the piano roll.
        /// Returns false if no notes are found.
        /// </summary>
        private bool TryGetNotePitchRange(out int minPitch, out int maxPitch)
        {
            minPitch = int.MaxValue;
            maxPitch = int.MinValue;

            try
            {
                // Asset mode: use workspace notes (ISS-159: sounding, so a chord's
                // tones count toward the range too)
                if (VM?.IsAssetMode == true && VM.InputWorkspace != null)
                {
                    foreach (var note in VM.InputWorkspace.GetSoundingNotes())
                    {
                        if (note.MidiNoteNum < minPitch) minPitch = note.MidiNoteNum;
                        if (note.MidiNoteNum > maxPitch) maxPitch = note.MidiNoteNum;
                    }
                }

                // Composition mode: scan notes across visible channels
                if (_composition != null)
                {
                    var channelIndices = VM?.SelectedChannelIndices;
                    var channelSet = channelIndices != null ? new HashSet<int>(channelIndices) : new HashSet<int>();
                    foreach (var measure in _composition.Measures)
                    {
                        // ISS-159: a chord's own notes count toward the range too.
                        foreach (var note in measure.GetAllEvents().SoundingNotes())
                        {
                            if (channelSet.Count != 0 && !channelSet.Contains(note.Channel)) continue;
                            if (note.MidiNoteNum < minPitch) minPitch = note.MidiNoteNum;
                            if (note.MidiNoteNum > maxPitch) maxPitch = note.MidiNoteNum;
                        }
                    }
                }
            }
            catch { }

            return minPitch <= maxPitch;
        }

        /// <summary>
        /// Restricts the displayed pitch range to the notes' actual range plus margin.
        /// Does not change note lane row heights — reduces the total number of visible rows.
        /// </summary>
        private void ApplyPitchFocus()
        {
            try
            {
                if (!TryGetNotePitchRange(out int minPitch, out int maxPitch))
                {
                    if (VM != null) VM.StatusText = "Pitch focus: no notes found";
                    PitchFocusToggle.IsChecked = false;
                    return;
                }

                // Add margin, clamped to valid MIDI range
                _pitchFocusMin = System.Math.Max(LowestMidiNote, minPitch - PitchFocusMargin);
                _pitchFocusMax = System.Math.Min(LowestMidiNote + TotalMidiNotes - 1, maxPitch + PitchFocusMargin);
                _pitchFocusActive = true;
                _pitchFocusSource = PitchFocusSource;

                // Apply to all NoteChannelLane children
                foreach (var lane in FindVisualChildren<NoteChannelLane>(DeepHost))
                {
                    lane.VisiblePitchMin = _pitchFocusMin;
                    lane.VisiblePitchMax = _pitchFocusMax;
                }

                // Redraw keyboard to match restricted range
                DrawPianoKeyboard();

                // Scroll to top of the restricted content (it's already compact)
                TimelineScrollViewer?.ScrollToVerticalOffset(0);
                PianoKeysScrollViewer?.ScrollToVerticalOffset(0);

                if (VM != null)
                    VM.StatusText = $"Pitch focus: MIDI {_pitchFocusMin}-{_pitchFocusMax} ({_pitchFocusMax - _pitchFocusMin + 1} rows)";
            }
            catch { }
        }

        /// <summary>The piece or asset whose notes the pitch focus range was measured from.</summary>
        private object? _pitchFocusSource;

        /// <summary>What the lanes show: the asset's workspace in asset mode, else the composition; null for the empty roll (D420).</summary>
        private object? PitchFocusSource =>
            VM?.InputWorkspace != null && (VM.IsInputMode || VM.IsAssetMode)
                ? VM.InputWorkspace
                : (object?)VM?.Composition ?? _composition;

        /// <summary>
        /// Pitch focus is set on the lanes when its button is pressed. A lane built later
        /// (another piece opened, asset mode entered or left, a lane added) started with
        /// all 88 rows while the keyboard kept the narrowed range, and the keys no longer
        /// stood beside their rows (his report 2026-10-31; measured: middle C's key and
        /// row 255 pixels apart). Every rebuilt lane now takes the range in force; when
        /// the lanes show another piece or asset, the range is measured again from its
        /// notes once it has loaded, as pressing the button does — and with no notes the
        /// focus goes off, as the button does.
        /// </summary>
        private void CarryPitchFocusToRebuiltLanes()
        {
            if (!_pitchFocusActive || DeepHost == null) return;
            foreach (var lane in FindVisualChildren<NoteChannelLane>(DeepHost))
            {
                lane.VisiblePitchMin = _pitchFocusMin;
                lane.VisiblePitchMax = _pitchFocusMax;
            }
            if (!ReferenceEquals(PitchFocusSource, _pitchFocusSource))
                Dispatcher.BeginInvoke(new Action(() => { if (_pitchFocusActive) ApplyPitchFocus(); }), DispatcherPriority.Loaded);
        }

        /// <summary>
        /// Restores the full 88-key pitch range display.
        /// </summary>
        private void RemovePitchFocus()
        {
            try
            {
                _pitchFocusActive = false;

                // Restore full range on all NoteChannelLane children
                foreach (var lane in FindVisualChildren<NoteChannelLane>(DeepHost))
                {
                    lane.VisiblePitchMin = LowestMidiNote;
                    lane.VisiblePitchMax = LowestMidiNote + TotalMidiNotes - 1;
                }

                // Redraw keyboard at full range
                DrawPianoKeyboard();

                if (VM != null)
                    VM.StatusText = $"Mode: {VM.ModeName}";
            }
            catch { }
        }

        private void DeepHost_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            try
            {
                UpdateCursorLineHeight();
                SyncMarkerLaneToTimelineHorizontal();
                UpdateKeyboardCanvasHeightPadding();
            }
            catch { }
        }

        /// <summary>The keys' own height, before the padding below — set by
        /// <see cref="DrawPianoKeyboard"/> from the drawn range and row height.</summary>
        private double _keyboardNaturalHeightPx;

        /// <summary>
        /// The keyboard column follows the lanes by copying the timeline's vertical
        /// scroll offset into its own scroller, and the copy only lands on the same
        /// row when the two scrollers have the SAME scrollable height. The timeline's
        /// content is taller than the keys — the footer bands and the non-note lanes
        /// below the note rows add to it — so an unpadded keyboard canvas runs out of
        /// scroll room first and the copy clamps there: the lanes keep moving, the
        /// keys stand still, and the two diverge (his report 2026-09-04; leaving
        /// pitch focus exposed it every time, because focus parks the view at the top
        /// and the scroll down to the notes is where the clamp bites). The canvas is
        /// therefore padded with empty space below the keys to the timeline content's
        /// full height, so both scrollers run out of room at the same offset. Called
        /// from <see cref="DrawPianoKeyboard"/> and whenever the timeline content
        /// resizes; it re-copies the current offset because the padding may have just
        /// given the keyboard the room the last copy lacked.
        /// </summary>
        private void UpdateKeyboardCanvasHeightPadding()
        {
            try
            {
                if (PianoKeysCanvas == null) return;
                double contentH = DeepHost?.ActualHeight ?? 0.0;
                PianoKeysCanvas.Height = System.Math.Max(_keyboardNaturalHeightPx, contentH);
                if (TimelineScrollViewer != null)
                    PianoKeysScrollViewer?.ScrollToVerticalOffset(TimelineScrollViewer.VerticalOffset);
            }
            catch { }
        }

        private void DeepHost_LanesRebuilt(object? sender, EventArgs e)
        {
            CarryPitchFocusToRebuiltLanes();
            ApplyBeatLinesToVisibleLanes();
            AttachNoteLaneVerticalScaleWatcher();
            UpdateKeyboardVisibilityFromDeepHost();
            DrawPianoKeyboard();
            EnsureKeyboardDrawnWhenSized();
            UpdateCursorLineHeight();
            PositionPlayheadByTicks(_playheadXTicks);
            FitEmptyRollRows();
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e) => PianoRollView_Loaded(sender, e);

        /// <summary>
        /// The αⁿₓ button gates the on-hover note-info label. Set the inherited
        /// <see cref="Controls.NoteChannelLane.HoverNoteInfoEnabledProperty"/> on this
        /// root so every NoteChannelLane descendant — present or created later —
        /// picks it up. (Set in code rather than via an ElementName binding, which
        /// can't resolve a child element from the root and trips the binding-error
        /// throwing listener.)
        /// </summary>
        private void HoverNoteInfoToggle_Toggled(object sender, RoutedEventArgs e)
        {
            bool enabled = HoverNoteInfoToggle.IsChecked == true;
            Controls.NoteChannelLane.SetHoverNoteInfoEnabled(this, enabled);

            // Persist the user's choice so it survives restarts. Skipped while the
            // setting is being applied programmatically at construction (the load
            // below sets IsChecked, which re-enters this handler).
            if (_suppressHoverNoteInfoSave) return;
            try
            {
                var store = new Services.Settings.SharedSettingsStore();
                var settings = store.Load();
                settings.HoverNoteInfoEnabled = enabled;
                store.Save(settings);
            }
            catch { }
        }

        private bool _suppressHoverNoteInfoSave;

        /// <summary>
        /// Restores the persisted αⁿₓ hover note-info toggle state at startup. Sets the
        /// inherited attached property on this root explicitly (so it holds even when the
        /// saved value equals the unchecked default and the Toggled handler does not fire).
        /// </summary>
        private void LoadHoverNoteInfoSetting()
        {
            try
            {
                bool enabled = new Services.Settings.SharedSettingsStore().Load().HoverNoteInfoEnabled;
                _suppressHoverNoteInfoSave = true;
                HoverNoteInfoToggle.IsChecked = enabled;
                Controls.NoteChannelLane.SetHoverNoteInfoEnabled(this, enabled);
            }
            catch { }
            finally { _suppressHoverNoteInfoSave = false; }
        }

        #region Chord at the cursor

        // The open chord window, or null when the toggle is off. Where he last dragged it
        // is kept in the settings file, so it reopens there on this run and the next (D250
        // second amendment).
        private Views.Dialogs.CursorChordWindow? _cursorChordWindow;
        // Set while the toggle itself is closing the window, so the Closed handler does not
        // push the toggle back through a second time.
        private bool _closingCursorChordWindow;

        /// <summary>
        /// The chord button opens the cursor-chord window and starts feeding it the cursor's
        /// position. The window shows the chord the cursor line is crossing; it is closed by
        /// double-clicking it, which turns this button off again.
        /// </summary>
        private void CursorChordToggle_Checked(object sender, RoutedEventArgs e)
        {
            SaveCursorChordOpenSetting(true);
            if (_cursorChordWindow != null) return;

            var window = new Views.Dialogs.CursorChordWindow();
            try { window.Owner = Window.GetWindow(this); } catch { }
            window.Closed += CursorChordWindow_Closed;
            window.DraggedByUser += CursorChordWindow_DraggedByUser;
            _cursorChordWindow = window;

            if (VM != null)
            {
                VM.PropertyChanged += Vm_PropertyChanged_CursorChord;
                // A marker edit can change the key in force at a stationary cursor.
                VM.MarkersChanged += Vm_MarkersChanged_CursorChord;
            }

            PlaceCursorChordWindow(window);
            // D540: shown only once the roll has bar lines; until then the button stays on and
            // the window waits, hidden, for a piece or an asset.
            SyncCursorChordWindowToBarLines();
        }

        /// <summary>
        /// D540 (his order 2026-11-22): the Chord at the Cursor window stands on screen only while
        /// the roll is shown and has bar lines. Its button keeps its state, so a window turned on
        /// (or restored at launch) before any piece or asset is open appears with the bar lines
        /// and goes again when they go.
        /// </summary>
        private void SyncCursorChordWindowToBarLines()
        {
            var window = _cursorChordWindow;
            if (window == null) return;
            try
            {
                bool show = IsRollDisplayed && RollShowsBarLines();
                if (show && !window.IsVisible)
                {
                    window.Show();
                    PushCursorChord();
                }
                else if (!show && window.IsVisible)
                {
                    window.Hide();
                }
            }
            catch { }
        }

        private void CursorChordToggle_Unchecked(object sender, RoutedEventArgs e)
        {
            _cursorChordOpenedByEdit = false;
            SaveCursorChordOpenSetting(false);
            var window = _cursorChordWindow;
            if (window == null) return;

            _closingCursorChordWindow = true;
            try { window.Close(); }
            catch { }
            finally { _closingCursorChordWindow = false; }
        }

        private void CursorChordWindow_Closed(object? sender, EventArgs e)
        {
            if (sender is Views.Dialogs.CursorChordWindow window)
            {
                window.Closed -= CursorChordWindow_Closed;
                window.DraggedByUser -= CursorChordWindow_DraggedByUser;
            }
            _cursorChordWindow = null;
            if (VM != null)
            {
                VM.PropertyChanged -= Vm_PropertyChanged_CursorChord;
                VM.MarkersChanged -= Vm_MarkersChanged_CursorChord;
            }

            // Double-clicking the window closed it, so the button has to follow it off.
            // D250: only that USER close is recorded in the settings file. A close the
            // user did not perform — the owner window closing at application exit takes
            // its owned windows with it — still turns the button off on screen, but the
            // stored state keeps the value the user last set, so the next launch
            // restores the window the exit closed.
            if (!_closingCursorChordWindow && CursorChordToggle != null)
            {
                bool userClosed = (sender as Views.Dialogs.CursorChordWindow)?.ClosedByUser == true;
                _suppressCursorChordOpenSave = !userClosed;
                try { CursorChordToggle.IsChecked = false; }
                finally { _suppressCursorChordOpenSave = false; }
            }
        }

        private bool _suppressCursorChordOpenSave;

        /// <summary>
        /// Restores the persisted chord-at-the-cursor toggle state at startup (D250,
        /// 2026-08-27). Setting IsChecked raises the Checked event, which opens the
        /// window; the suppress flag keeps that programmatic set from writing the
        /// settings file back. A stored false needs no action — the toggle starts off.
        /// </summary>
        private void LoadCursorChordOpenSetting()
        {
            try
            {
                if (!new Services.Settings.SharedSettingsStore().Load().CursorChordWindowOpen) return;
                _suppressCursorChordOpenSave = true;
                CursorChordToggle.IsChecked = true;
            }
            catch { }
            finally { _suppressCursorChordOpenSave = false; }
        }

        /// <summary>Writes the toggle's state to the settings file (D250) so the next
        /// launch restores it. Skipped while a programmatic set is in progress — the
        /// startup restore, and the button following a window close the user did not
        /// perform.</summary>
        private void SaveCursorChordOpenSetting(bool open)
        {
            if (_suppressCursorChordOpenSave) return;
            try
            {
                var store = new Services.Settings.SharedSettingsStore();
                var settings = store.Load();
                settings.CursorChordWindowOpen = open;
                store.Save(settings);
            }
            catch { }
        }

        /// <summary>Writes the place he dragged the window to into the settings file (D250
        /// second amendment). A place mostly off the desktop is not stored, so the next
        /// open never has to pass it over.</summary>
        private void CursorChordWindow_DraggedByUser(object? sender, EventArgs e)
        {
            if (sender is not Window window) return;
            try
            {
                if (!Views.Dialogs.CursorChordWindow.IsReachableOnScreen(window.Left, window.Top)) return;
                var store = new Services.Settings.SharedSettingsStore();
                var settings = store.Load();
                settings.CursorChordWindowLeft = window.Left;
                settings.CursorChordWindowTop = window.Top;
                store.Save(settings);
            }
            catch { }
        }

        /// <summary>Where the window opens: where he last dragged it, read from the settings
        /// file so the place outlasts a restart (D250 second amendment), else clear of the
        /// piano roll's top-right corner. A stored place no longer on the desktop (a
        /// monitor since disconnected) is passed over for the default.</summary>
        private void PlaceCursorChordWindow(Window window)
        {
            try
            {
                var settings = new Services.Settings.SharedSettingsStore().Load();
                double left = settings.CursorChordWindowLeft, top = settings.CursorChordWindowTop;
                if (!double.IsNaN(left) && !double.IsNaN(top)
                    && Views.Dialogs.CursorChordWindow.IsReachableOnScreen(left, top))
                {
                    window.Left = left;
                    window.Top = top;
                    return;
                }

                var owner = Window.GetWindow(this);
                if (owner != null)
                {
                    window.Left = owner.Left + Math.Max(0, owner.ActualWidth - 300);
                    window.Top = owner.Top + 120;
                }
            }
            catch { }
        }

        private void Vm_PropertyChanged_CursorChord(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PianoRollViewModel.CursorChronon)) PushCursorChord();
        }

        private void Vm_MarkersChanged_CursorChord(object? sender, EventArgs e) => PushCursorChord();

        private void PushCursorChord()
        {
            var window = _cursorChordWindow;
            if (window == null) return;
            try
            {
                // D381: while a chord is in Edit Chord mode the window shows that chord.
                if (VM?.ChordInEdit is { } editing)
                    window.ShowChord(editing, _composition,
                        VM.KeyOnChannelAt(editing.Channel, editing.AbsoluteStartTime),
                        PianoKeypad?.ChordAnalysisAllNotes == true);
                else
                    window.ShowChordAt(_composition, VM?.CursorChronon ?? 0UL);
            }
            catch { }
        }

        /// <summary>
        /// D381: on entering Edit Chord mode, the keypad opens on its Chords palette and
        /// the chord-at-the-cursor window opens (if it is not already open) and is placed
        /// beside the chord, clear of it; on each change of the chord both follow it.
        /// Opening the window this way is not written to the settings file as his choice
        /// to keep it open.
        /// </summary>
        internal void ShowChordEditCompanions(ZyChord chord, NoteChannelLane lane, bool place = true)
        {
            try
            {
                _chordEditLane = lane;
                if (place)
                {
                    OpenKeypad();
                    VM?.ShowChordsPalette();

                    if (_cursorChordWindow == null && CursorChordToggle != null)
                    {
                        _suppressCursorChordOpenSave = true;
                        try { CursorChordToggle.IsChecked = true; }
                        finally { _suppressCursorChordOpenSave = false; }
                        // 3b: a window the edit opened closes when the edit ends.
                        _cursorChordOpenedByEdit = _cursorChordWindow != null;
                    }
                }

                PushCursorChord();

                if (place && _cursorChordWindow is { } window && lane.ScreenBoundsOfChord(chord) is { } bounds)
                    PlaceBesideChord(window, bounds);
            }
            catch { }
        }

        /// <summary>
        /// Puts the window to the right of the chord with a gap, its middle level with
        /// the chord's; to the left when the right side has no room. Bounds and window
        /// position are both in device-independent units.
        /// </summary>
        private static void PlaceBesideChord(Window window, Rect chord)
        {
            const double gap = 16;
            window.UpdateLayout();
            double w = window.ActualWidth > 0 ? window.ActualWidth : 170;
            double h = window.ActualHeight > 0 ? window.ActualHeight : 180;
            double screenRight = SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth;
            double screenBottom = SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight;

            double left = chord.Right + gap;
            if (left + w > screenRight) left = chord.Left - gap - w;
            double top = chord.Top + chord.Height / 2 - h / 2;
            top = Math.Max(SystemParameters.VirtualScreenTop, Math.Min(top, screenBottom - h));

            window.Left = left;
            window.Top = top;
        }

        /// <summary>The lane holding the chord in Edit Chord mode, for Enter to end it.</summary>
        private NoteChannelLane? _chordEditLane;

        /// <summary>
        /// True when the Chord at the cursor window was opened by a chord edit rather than
        /// by him; it then closes when the edit ends (D381 second amendment: it stays
        /// open afterwards "only if it was open before the chord edit").
        /// </summary>
        private bool _cursorChordOpenedByEdit;

        private void Vm_ChordInEditChanged(object? sender, ZyChord? chord)
        {
            if (chord != null) return;
            _chordEditLane = null;

            if (_cursorChordOpenedByEdit && CursorChordToggle != null)
            {
                _cursorChordOpenedByEdit = false;
                _suppressCursorChordOpenSave = true;
                try { CursorChordToggle.IsChecked = false; }
                finally { _suppressCursorChordOpenSave = false; }
                return;
            }
            PushCursorChord();   // back to the chord at the cursor
        }

        private void Keypad_ChordAnalysisAllNotesChanged(object? sender, bool allNotes) => PushCursorChord();

        private void Vm_KeypadChordNameChanged(object? sender, string name)
        {
            try { if (PianoKeypad != null) PianoKeypad.ChordName = name; } catch { }
        }

        #endregion

        #region Floating notation window (D415)

        /// <summary>
        /// The treble-clef button was pressed on (true) or off (false) by the user. The main
        /// window owns the Notation view and the docking layout, so it does the opening (as a
        /// floating window) and the closing, and reports back through
        /// <see cref="SetNotationWindowToggle"/>.
        /// </summary>
        public event EventHandler<bool>? NotationWindowToggled;

        // Set while the main window is moving the button to follow the Notation view, so the
        // Checked/Unchecked handlers do not send the change back as a user press.
        private bool _settingNotationWindowToggle;

        /// <summary>
        /// Lights the treble-clef button while the Notation window stands open and darkens it
        /// when the window closes, without raising <see cref="NotationWindowToggled"/>.
        /// </summary>
        public void SetNotationWindowToggle(bool open)
        {
            if (NotationWindowToggle == null || NotationWindowToggle.IsChecked == open) return;
            _settingNotationWindowToggle = true;
            try { NotationWindowToggle.IsChecked = open; }
            finally { _settingNotationWindowToggle = false; }
        }

        private void NotationWindowToggle_Checked(object sender, RoutedEventArgs e)
        {
            if (_settingNotationWindowToggle) return;
            NotationWindowToggled?.Invoke(this, true);
        }

        private void NotationWindowToggle_Unchecked(object sender, RoutedEventArgs e)
        {
            if (_settingNotationWindowToggle) return;
            NotationWindowToggled?.Invoke(this, false);
        }

        #endregion

        private void PianoRollView_Loaded(object? sender, RoutedEventArgs e)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                try
                {
                    EnsureRollBackground();
                    UpdateCursorLineHeight();
                    PositionPlayheadByTicks(_playheadXTicks);
                    UpdateKeyboardVisibilityFromDeepHost();
                    EnsureKeyboardDrawnWhenSized();
                }
                catch { }
            }));

            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => { try { Focus(); } catch { } }));
            if (VM?.Composition != null) EnsureDefaultTempoCurve(VM.Composition);
            PositionPlayheadByTicks(0);
            UpdateZoomDisplay();
            DrawPianoKeyboard();
            EnsureKeyboardDrawnWhenSized();
            DrawLaneBars();
            SyncMarkerLaneToTimelineHorizontal();
            SyncModeSelectorFromMode();
            // D250: restore the chord-at-the-cursor toggle here, not in the constructor —
            // opening the window needs the owning Window and the view model, and both
            // exist only once the view is loaded. Re-entry on later Loaded events is
            // harmless: the stored value then equals the toggle's current state.
            if (!_behindAnotherWindow) LoadCursorChordOpenSetting();
        }

        private void UpdateCursorLineHeight()
        {
            try
            {
                if (CursorLine == null) return;

                double h = 0;
                if (CursorOverlayCanvas != null)
                {
                    h = CursorOverlayCanvas.ActualHeight;
                }

                if (h <= 0 && TimelineScrollViewer != null)
                {
                    h = TimelineScrollViewer.ViewportHeight;
                    if (h <= 0) h = TimelineScrollViewer.ActualHeight;
                }

                if (h <= 0) h = 500;

                CursorLine.Y1 = 0;
                CursorLine.Y2 = h;

                if (PlayheadHandle?.Stroke is Brush handleStroke)
                {
                    CursorLine.Stroke = handleStroke;
                }

                CursorLine.Visibility = Visibility.Visible;
            }
            catch { }
        }

        /// <summary>Opens the keypad popup, if it is not already open, in the vicinity of a click
        /// given as a SCREEN point (just below-right of it), so controls that live below this view
        /// (e.g. NoteChannelLane's Alt-Click channel selection) have the marker keys at hand where
        /// marker mode was entered. Opening goes through <c>KeyPadToggle.IsChecked</c> — the popup's
        /// IsOpen owner — so toggle and popup stay in sync. The placement override is undone by the
        /// popup's Closed handler (wired in the constructor), which restores the normal
        /// below-the-toggle anchoring. If the keypad is already open, it is left where the user has
        /// it.</summary>
        public void OpenKeypadNearScreenPoint(Point screenPoint)
        {
            try
            {
                if (KeyPadToggle == null) return;
                OpenKeypadAt(KeyPadToggle.PointFromScreen(screenPoint));
            }
            catch { }
        }

        /// <summary>The keypad closing leaves marker mode with it (2026-08-07, his
        /// order "definitely both"). Marker mode's only exit was a button ON the
        /// keypad — picking another function — so closing the keypad took the exit
        /// away and left every voice but one dimmed with no way back. The keypad
        /// carries the mode, so the keypad going away ends it.
        /// <para>Harmless when marker mode is already off: <c>ExitMarkerMode</c>
        /// returns at once. Note the popup is <c>StaysOpen="True"</c>, so it closes
        /// only when the toggle is clicked off — never from a stray click on the
        /// roll, which would otherwise make this fire under the user's hands.</para></summary>
        private void KeyPadPopup_Closed(object? sender, EventArgs e)
        {
            // Closed because the roll itself went off screen (his order 2026-10-08):
            // the keypad comes back with the roll, so marker mode stays.
            if (_hidingKeypadWithRoll) return;
            try { VM?.ExitMarkerMode(); } catch { }
        }

        /// <inheritdoc/>
        /// <remarks>The piano roll always carries a keypad once its parts are built.</remarks>
        public bool IsKeypadAvailable => KeyPadToggle != null && KeyPadPopup != null;

        /// <summary>
        /// D175: the `k` key's answer. Opens the keypad at its normal anchoring below the
        /// toggle button — there is no click point to place it near, unlike
        /// <see cref="OpenKeypadNearScreenPoint"/> — and leaves an already-open keypad exactly
        /// where the user has it. It never closes one: closing also leaves marker mode
        /// (his order 2026-08-07), which is not what a press meaning "show me the pad" asks
        /// for.
        /// </summary>
        public void OpenKeypad()
        {
            try
            {
                if (KeyPadToggle == null || KeyPadPopup == null) return;
                if (IsKeypadOpen) return;
                KeyPadToggle.IsChecked = true;
            }
            catch { }
        }

        /// <summary>
        /// D541 fourth amendment: K with the keypad open shuts it through the toggle, as a
        /// click on the keypad button does — marker mode ends with it (his order 2026-08-07,
        /// <see cref="KeyPadPopup_Closed"/>), exactly as it does for that click.
        /// </summary>
        public void CloseKeypad()
        {
            try
            {
                if (KeyPadToggle == null || KeyPadPopup?.IsOpen != true) return;
                KeyPadToggle.IsChecked = false;
            }
            catch { }
        }

        /// <inheritdoc/>
        public bool IsKeypadOpen => _keypadStandsInItsWindow || KeyPadPopup?.IsOpen == true;

        // True once the window this roll stands behind has the keypad in it (ruling C204, thirty-fourth amendment).
        private bool _keypadStandsInItsWindow;

        /// <summary>
        /// The keypad, taken out of its popup for the window this roll stands behind, where it is always open. It stays this
        /// roll's: its keys, its pages and its lit keys act and show as in the piano roll.
        /// </summary>
        internal Controls.KeypadControl KeypadForItsWindow()
        {
            if (!_keypadStandsInItsWindow)
            {
                if (PianoKeypad.Parent is System.Windows.Controls.Border frame) frame.Child = null;
                PianoKeypad.DataContext = VM;
                _keypadStandsInItsWindow = true;
            }
            return PianoKeypad;
        }

        /// <summary>
        /// For the window this roll stands behind, as it closes: the playback stops, and the player, which the main window's roll
        /// plays through too, is silent. (The windows the roll opened are owned by that window and close with it.)
        /// </summary>
        internal void ReleaseBehindItsWindow()
        {
            if (_isRunning) StopPlayback();
            _scrubSound?.Silence();
            SfPlayer?.AllNotesOff();
        }

        /// <summary>Whether this roll is playing.</summary>
        internal bool IsPlayingNow => _isRunning;

        /// <inheritdoc/>
        public System.Windows.Controls.Primitives.Popup? HostedKeypadPopup => KeyPadPopup;

        /// <summary>D392: another window's keypad takes over. Shut through the toggle, the
        /// popup's IsOpen owner, flagged as the roll-hiding close is, so marker mode stays
        /// for when the user comes back.</summary>
        public void SetKeypadAsideForHandoff()
        {
            if (KeyPadToggle == null || KeyPadPopup?.IsOpen != true) return;
            _hidingKeypadWithRoll = true;
            try { KeyPadToggle.IsChecked = false; }
            catch { }
            finally { _hidingKeypadWithRoll = false; }
        }

        /// <summary>
        /// D175 second part: the palette letters and the numpad keys reach this keypad from
        /// anywhere in the window, not only while the keyboard focus is inside the roll.
        /// The press goes through the same <see cref="ExecuteKeypadKey"/> a focused press
        /// always used, which works whether the pad is on screen or shut.
        /// </summary>
        public bool TryExecuteKeypadKey(Models.KeypadKey key)
        {
            try
            {
                // D381 second amendment: Enter ends Edit Chord mode, as Esc does.
                if (key == Models.KeypadKey.Enter && VM?.ChordInEdit != null && _chordEditLane != null)
                {
                    _chordEditLane.EndChordEdit();
                    return true;
                }
                ExecuteKeypadKey(key);
                return true;
            }
            catch { return false; }
        }

        private void OpenKeypadAt(Point pointInToggleCoords)
        {
            if (KeyPadPopup == null || KeyPadToggle == null || KeyPadPopup.IsOpen) return;
            KeyPadPopup.Placement = System.Windows.Controls.Primitives.PlacementMode.Relative;
            KeyPadPopup.HorizontalOffset = pointInToggleCoords.X + 12;
            KeyPadPopup.VerticalOffset = pointInToggleCoords.Y + 12;
            KeyPadToggle.IsChecked = true;
        }

        private void OnMarkersChanged(object? sender, EventArgs e)
        {
            // A marker was stored (channel crosshair-click or root keypad drop) — refresh the
            // MarkerLane triangles so the new marker appears immediately. A selected marker that an
            // undo took out of the piece is selected no more; one whose key changed is named again.
            try
            {
                if (_selectedMarker is { } selected && GetActiveMeasures() is { } measures
                    && !Services.Editing.MarkerEdits.Stands(measures, selected))
                    _selectedMarker = null;
                RefreshMarkerInfoLane();
                DrawMarkerTriangles();
            }
            catch { }
        }

        private void OnMarkerModeChanged(object? sender, EventArgs e)
        {
            // Channel selection (channel-marker mode): dim every other channel's events in
            // every note lane; clear the dim when the mode ends.
            int focusChannel = VM?.CurrentMarkerMode == MarkerMode.Channel
                ? (VM?.MarkerTargetChannel ?? -1)
                : -1;
            try
            {
                foreach (var lane in FindVisualChildren<NoteChannelLane>(DeepHost))
                    lane.MarkerFocusChannel = focusChannel;
            }
            catch { }
        }

        private double GetTopLaneOriginPx()
        {
            try { return TopLaneCanvas?.Margin.Left ?? 0.0; } catch { return 0.0; }
        }

        private double GetMarkerLaneOriginPx()
        {
            try { return MarkerLaneCanvas?.Margin.Left ?? 0.0; } catch { return 0.0; }
        }

        private void UpdatePlayheadVisualsAtContentX(double contentX, double? effectiveScrollOffset = null)
        {
            double x = System.Math.Max(0, contentX);
            if (_isDraggingPlayhead && QuantizePlayheadWhileDragging)
            {
                x = System.Math.Round(x);
            }

            double markerOriginPx = GetMarkerLaneOriginPx();
            double markerX = x - markerOriginPx;

            if (PlayheadHandle is Polygon tri)
            {
                tri.Points = new PointCollection(new[]
                {
                    new Point(markerX, 16),
                    new Point(markerX - HandleWidth / 2, 16 - HandleHeight),
                    new Point(markerX + HandleWidth / 2, 16 - HandleHeight)
                });
            }

            if (PlayheadLine is Line stem)
            {
                stem.Visibility = Visibility.Collapsed;
            }

            if (CursorLine != null && TimelineScrollViewer != null)
            {
                // During locked playback scrolling the caller passes the offset
                // it just REQUESTED; the live HorizontalOffset getter lags one
                // arrange pass behind and made the cursor oscillate (ISS-009).
                double scrollOffset = effectiveScrollOffset ?? TimelineScrollViewer.HorizontalOffset;
                double viewportX = x - scrollOffset;

                CursorLine.X1 = viewportX;
                CursorLine.X2 = viewportX;
                CursorLine.Visibility = Visibility.Visible;
                UpdateCursorLineHeight();
            }

            DrawPlayheadStartExLabel();
        }

        private void Vm_OpenChannelViewSetsRequested(object? sender, EventArgs e)
        {
            if (sender is not PianoRollViewModel vm) return;
            try
            {
                if (_channelViewSetsDialog != null && _channelViewSetsDialog.IsLoaded)
                { _channelViewSetsDialog.Close(); return; }
                if (_channelViewSetsDialog == null || !_channelViewSetsDialog.IsLoaded)
                {
                    _channelViewSetsDialog = new ChannelViewSetsDialog(vm) { Owner = Window.GetWindow(this) };
                    _channelViewSetsDialog.Closed += (_, __) =>
                    {
                        _channelViewSetsDialog = null;
                        IsChannelViewSetsOpen = false;
                    };
                    _channelViewSetsDialog.Show();
                    IsChannelViewSetsOpen = true;
                }
                else
                {
                    if (_channelViewSetsDialog.WindowState == WindowState.Minimized)
                        _channelViewSetsDialog.WindowState = WindowState.Normal;
                    _channelViewSetsDialog.Activate();
                }
            }
            catch { }
        }

        /// <summary>
        /// A duration or dot key was pressed with a note selected, so that note's length
        /// changes rather than the length of the next note placed (his ruling D166).
        ///
        /// The note lives in one lane and the lane owns the operation — room-making,
        /// artifact fill and the undo scope. The lane holding it is found by offering the
        /// note to each in turn: <see cref="Controls.NoteChannelLane.TrySetLogicalNoteLength"/>
        /// returns false from every lane but the one that has it.
        /// </summary>
        private void Vm_SelectedNoteLengthChangeRequested(object? sender, MetricLength length)
        {
            if (sender is not PianoRollViewModel vm) return;
            if (vm.SelectedNote is not { } note || length == null) return;

            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TrySetLogicalNoteLength(note, length))
                    return;
            }
        }

        /// <summary>
        /// D352 (his order 2026-10-10): a duration or dot key pressed with a chord selected
        /// whole gives the WHOLE chord that length. The lane holding the chord's channel
        /// is found as for a note.
        /// </summary>
        private void Vm_SelectedChordLengthChangeRequested(object? sender, MetricLength length)
        {
            if (sender is not PianoRollViewModel vm) return;
            if (vm.SelectedChord is not { } chord || length == null) return;

            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TrySetChordLength(chord, length))
                    return;
            }
        }

        /// <summary>
        /// D352's second sentence (his reading, 2026-10-10): a rest or artifact key pressed
        /// with a chord selected whole replaces the chord with a single rest or artifact of
        /// that length. The lane holding the chord's channel is found as for a note.
        /// </summary>
        private void Vm_SelectedChordReplaceRequested(object? sender, (MetricLength Length, bool Artifact) request)
        {
            if (sender is not PianoRollViewModel vm) return;
            if (vm.SelectedChord is not { } chord || request.Length == null) return;

            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TryReplaceChordWithRest(chord, request.Length, request.Artifact))
                    return;
            }
        }

        /// <summary>
        /// His order 2026-10-13 (closing D352 item 4): a rest or artifact key pressed with
        /// a note selected turns the note's front into a rest or artifact of that length;
        /// the remainder stays a note. The lane holding the note is found as for a length.
        /// </summary>
        private void Vm_SelectedNoteRestRequested(object? sender, (MetricLength Length, bool Artifact) request)
        {
            if (sender is not PianoRollViewModel vm) return;
            if (vm.SelectedNote is not { } note || request.Length == null) return;

            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TryReplaceNoteFrontWithRest(note, request.Length, request.Artifact))
                    return;
            }
        }

        /// <summary>
        /// D547 (his order 2026-11-25): the lit length key, pressed with a note selected alone,
        /// opens beside that key a menu of one entry, "Convert to rest". A click anywhere off it
        /// closes it (the house drop list, D80 amendment 7); a pick turns the note into a rest.
        /// False, the key going its ordinary way, when the keypad is shut.
        /// </summary>
        private bool OpenSelectedNoteKeyMenu(KeypadKey key)
        {
            if (PianoKeypad == null || !IsKeypadOpen) return false;
            // The keypad's own key handler is still running; open after it has finished.
            Dispatcher.BeginInvoke(new Action(() =>
                PianoKeypad.OpenChoiceList(key,
                    new[] { new KeypadControl.KeyChoice(ConvertToRestEntry, ConvertToRestEntryBrush, ConvertToRestEntry) },
                    _ => VM?.ConvertSelectedNoteToRest())));
            return true;
        }

        /// <summary>D547: the menu's one entry, in his words.</summary>
        internal const string ConvertToRestEntry = "Convert to rest";

        /// <summary>D547: the house drop list's entry colour (Generic.xaml, #FFE6E6E6).</summary>
        private static readonly Brush ConvertToRestEntryBrush = CreateFrozenBrush(Color.FromRgb(0xE6, 0xE6, 0xE6));

        /// <summary>D547: "Convert to rest" picked. The lane holding the note is found as for a length.</summary>
        private void Vm_SelectedNoteConvertToRestRequested(object? sender, ZyNote note)
        {
            if (note == null) return;
            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TryConvertNoteToRest(note))
                    return;
            }
        }

        /// <summary>
        /// D433 (his report 2026-11-04): a key pressed with a rest or an artifact selected
        /// alone turns it into a note, a rest or an artifact of the key's length. The lane
        /// holding it is found as for a note.
        /// </summary>
        private void Vm_SelectedRestRetypeRequested(object? sender,
            (MetricLength Length, PianoRollViewModel.RestKeyTarget Target) request)
        {
            if (sender is not PianoRollViewModel vm) return;
            if (vm.SelectedRest is not { } rest || request.Length == null) return;

            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TryRetypeRest(rest, request.Length, request.Target))
                    return;
            }
        }

        /// <summary>
        /// D439: a key that puts a note, rest or artifact before the selected note (the
        /// keypad list's Insert, or a rest key under Insert and Resize). The lane holding the
        /// note is found as for a length.
        /// </summary>
        private void Vm_SelectedNoteInsertRequested(object? sender,
            (MetricLength Length, PianoRollViewModel.RestKeyTarget Kind) request)
        {
            if (sender is not PianoRollViewModel vm) return;
            if (vm.SelectedNote is not { } note || request.Length == null) return;

            // D542: inserting before a tuplet member would push the group's end and change its
            // ratio, so a rest or artifact key on a member replaces the member's front under every
            // entry of the keypad's list, as under Overwrite.
            if (request.Kind != PianoRollViewModel.RestKeyTarget.Note
                && Services.Editing.TupletGroups.GroupOf(note) != null)
            {
                foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
                {
                    if (lane.TryReplaceNoteFrontWithRest(note, request.Length,
                            request.Kind == PianoRollViewModel.RestKeyTarget.Artifact))
                        return;
                }
                return;
            }

            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TryInsertBeforeNote(note, request.Length, request.Kind))
                    return;
            }
        }

        /// <summary>
        /// D439 second amendment: a key under Decompose with a rest or an artifact selected alone
        /// splits it into pieces of its own kind. The lane holding it is found as for a note.
        /// </summary>
        private void Vm_SelectedRestDecomposeRequested(object? sender, MetricLength length)
        {
            if (sender is not PianoRollViewModel vm) return;
            if (vm.SelectedRest is not { } rest || length == null) return;

            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TryDecomposeRest(rest, length))
                    return;
            }
        }

        /// <summary>
        /// D439: a length key under the keypad list's Decompose splits the selected note into
        /// notes of that length. The lane holding the note is found as for a length.
        /// </summary>
        /// <summary>
        /// D439 first amendment: a length key under Decompose with a group of notes selected
        /// decomposes every one longer than the length; each lane holding such a group does
        /// its own (one undo step per lane). False when no lane holds two or more selected notes.
        /// </summary>
        private bool DecomposeSelectedGroup(MetricLength length)
        {
            bool any = false;
            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TryDecomposeSelection(length) >= 0) any = true;
            }
            return any;
        }

        /// <summary>
        /// D439 fifth and sixth amendments: a length key or a dot key (under every entry but
        /// Decompose), a rest key or an artifact key (under every entry), with several notes
        /// selected. The lane holding the group changes all of it, one undo step. False when no
        /// lane holds such a group.
        /// </summary>
        private bool ChangeSelectedGroup(System.Func<Controls.NoteChannelLane, int> change)
        {
            bool any = false;
            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
                if (change(lane) >= 0) any = true;
            return any;
        }

        private void Vm_SelectedNoteDecomposeRequested(object? sender, MetricLength length)
        {
            if (sender is not PianoRollViewModel vm) return;
            if (vm.SelectedNote is not { } note || length == null) return;

            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TryDecomposeNote(note, length))
                    return;
            }
        }

        /// <summary>
        /// D431 second amendment (his order 2026-11-03): a tie key ties the selected note to
        /// the same-pitch note just before it (TieLeft) or just after it (TieRight). The lane
        /// holding the note is found as for a length.
        /// </summary>
        private void Vm_SelectedNoteTieRequested(object? sender, TieFlags side)
        {
            if (sender is not PianoRollViewModel vm) return;
            if (vm.SelectedNote is { } note)
            {
                foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
                {
                    if (lane.TryTieNote(note, side))
                        return;
                }
                return;
            }

            // D445 second amendment (his "chord note tying", 2026-11-08): one note of a
            // chord, selected by itself with a double-click.
            if (vm.SelectedChordTone is { } sel)
            {
                foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
                {
                    if (lane.TryTieChordTone(sel.Chord, sel.Tone, side))
                        return;
                }
            }
        }

        /// <summary>
        /// Enter committed a chord (his ruling 2026-08-15). The chord goes into the bar
        /// holding its root, on the root's own channel, and holds that channel exclusively
        /// for its duration — which the bar does for itself, its AddEvent already
        /// subtracting an incoming event's span from everything it overlaps.
        ///
        /// <para>The lane holding the channel is found by offering the chord to each in
        /// turn, the same way a length change finds its lane.</para>
        /// </summary>
        private void Vm_ChordCommitRequested(object? sender, ZyChord chord)
        {
            if (sender is not PianoRollViewModel vm || chord == null) return;

            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TryCommitChord(chord, replacing: vm.ChordSessionCommitted))
                {
                    // D351 (his order 2026-10-10): the placed chord stays selected, so the
                    // keypad keeps acting on it until he clicks blank space or another
                    // note. Until that day the selection was cleared here, which is what
                    // cut the keypad off the moment Enter was pressed.
                    lane.SelectCommittedChord(chord);
                    return;
                }
            }
        }

        /// <summary>D351: the Chords palette's lit keys follow the chord in hand.</summary>
        private void Vm_ChordKeypadLitKeysChanged(object? sender, IReadOnlyCollection<KeypadKey> keys)
        {
            try { PianoKeypad?.SetLitKeys(keys); } catch { }
        }

        /// <summary>
        /// + pressed with a committed chord selected whole (D178): the chord gets a
        /// doubling. The lane holding the chord's channel is found by offering it to each
        /// in turn, the same way a commit finds its lane; the lane owns the operation and
        /// its undo scope.
        /// </summary>
        private void Vm_ChordDoublingRequested(object? sender, Models.ZyChord chord)
        {
            if (chord == null) return;
            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TryAddChordDoubling(chord))
                    return;
            }
        }

        /// <summary>
        /// D178 second amendment: a quality or position key changed a placed chord; the lane
        /// holding its channel writes the change, found as the doubling finds it.
        /// </summary>
        private void Vm_ChordChangeRequested(object? sender, PianoRollViewModel.ChordChangeRequest request)
        {
            if (request == null) return;
            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TryChangePlacedChord(request.Chord, request.Change, request.Description))
                    return;
            }
        }

        private void Vm_TupletStripRequested(object? sender, EventArgs e)
        {
            if (sender is not PianoRollViewModel vm) return;
            var targetNote = vm.SelectedNote;
            if (targetNote == null) return;

            // Defer the modal dialog to the next dispatcher frame so it does not
            // open inside a PreviewKeyDown handler — borderless transparent windows
            // can lose activation immediately when shown during keyboard input processing.
            var owner = Window.GetWindow(this);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    // Re-check selection; it could have changed during the dispatch.
                    var note = vm.SelectedNote;
                    if (note == null) return;

                    var dlg = new TupletStripWindow();
                    if (owner != null) dlg.Owner = owner;
                    if (dlg.ShowDialog() == true && dlg.SelectedTuplet >= 2)
                    {
                        vm.ApplyTuplet(dlg.SelectedTuplet, note);

                        // Re-render note lanes so the subdivision is visible
                        foreach (var lane in FindVisualChildren<NoteChannelLane>(this))
                            lane.RenderContent();
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"TupletStrip error: {ex}");
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show(ex.ToString(), "Tuplet Error");
                }
            }), DispatcherPriority.Background);
        }

        /// <summary>
        /// An undo or a redo of a tuplet put its bars back: each note lane drops its selection
        /// (the restored events are fresh objects) and redraws. The marks were redrawn by
        /// MarkersChanged, raised just before.
        /// </summary>
        private void Vm_TupletEditRestored(object? sender, EventArgs e)
        {
            try
            {
                foreach (var lane in FindVisualChildren<NoteChannelLane>(this))
                {
                    lane.ClearSelectionPublic();
                    lane.RenderContent();
                }
            }
            catch { }
        }

        private void OnViewModelFunctionCurveChanged(object? sender, FunctionCurveChangedEventArgs e)
        {
            if (DeepHost == null) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    DeepHost.HandleFunctionCurveChanged(e);
                }
                catch { }
            }), DispatcherPriority.Background);
        }

        // Recompute velocity diamonds for every chant unit under the suite. Each
        // unit uses its own effective dynamics (per-field override ?? suite value)
        // to map phrase position (parabolic arch) and pitch contour into MIDI.
        // The UI-thread phase walks the unit tree once and indexes notes by
        // SourceWordId — O(N + U) lookups instead of O(N*U) Where() scans (ISS-007).
        // Pure math runs on a worker so the props dialog spinner remains animated
        // (ISS-008); writes are applied back on the UI thread.
        private async System.Threading.Tasks.Task OnSuiteIntensityApplyRequestedAsync(
            Zylafaun.ViewModels.ChantStudio.ChantSuiteNode suite)
        {
            var workspace = VM?.InputWorkspace;
            if (workspace == null && VM?.Composition == null)
            {
                Views.Dialogs.MessageBoxLite.Show(
                    "Dynamics could not be applied: no melody or composition is open in the piano roll. " +
                    "Open the melody/asset in the piano roll first, then reapply.",
                    "Dynamics — nothing to apply", Window.GetWindow(this));
                return;
            }

            // D104: velocity is note data — the composed dynamics are written onto
            // the notes themselves at the end of this method.
            IEnumerable<ZyNote> allNotes = workspace != null
                ? workspace.GetAllNotes()
                : VM!.Composition!.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>();

            int totalNotes = 0;
            var notesByWordId = new Dictionary<string, List<ZyNote>>(System.StringComparer.Ordinal);
            foreach (var n in allNotes)
            {
                totalNotes++;
                if (n.ProgenitorLink is { } pl && pl.SourceWordId is string wid)
                {
                    if (!notesByWordId.TryGetValue(wid, out var list))
                        notesByWordId[wid] = list = new List<ZyNote>();
                    list.Add(n);
                }
            }
            if (notesByWordId.Count == 0)
            {
                Views.Dialogs.MessageBoxLite.Show(
                    $"Dynamics could not be applied: none of the {totalNotes} note(s) in this view carry a source-word link " +
                    "back to the chant tree, so they can't be matched to the suite's units. " +
                    "This usually means the notes were regenerated from a different tree than the one being edited. " +
                    "Regenerate the melody, then reapply the dynamics.",
                    "Dynamics — no matchable notes", Window.GetWindow(this));
                return;
            }

            var jobs = new List<Zylafaun.Services.ChantStudio.VelocityEnvelopeComposer.UnitDynamicsJob>();
            int unitIndex = -1;
            foreach (var unit in EnumerateChantUnits(suite))
            {
                unitIndex++;
                var wordIds = new HashSet<string>(System.StringComparer.Ordinal);
                CollectWordIds(unit, wordIds);
                if (wordIds.Count == 0) continue;

                var unitNotes = new List<ZyNote>();
                foreach (var wid in wordIds)
                    if (notesByWordId.TryGetValue(wid, out var list))
                        unitNotes.AddRange(list);
                if (unitNotes.Count == 0) continue;
                unitNotes.Sort((a, b) => a.AbsoluteStartTime.CompareTo(b.AbsoluteStartTime));

                ulong unitArchStart = unitNotes[0].AbsoluteStartTime;
                ulong unitArchEnd = unitNotes[^1].AbsoluteStartTime;

                // Unit pitch range — used to scale per-phrase arch depth below.
                int unitLow = int.MaxValue, unitHigh = int.MinValue;
                foreach (var n in unitNotes)
                {
                    if (n.MidiNoteNum < unitLow) unitLow = n.MidiNoteNum;
                    if (n.MidiNoteNum > unitHigh) unitHigh = n.MidiNoteNum;
                }

                // The arsis–thesis arch always breathes PER PHRASE: each PhraseNode
                // gets its own 4t(1-t) domain so it rises to its own middle and
                // falls, rather than one slow hump stretched across the whole unit.
                // Orphan words (descendants of the unit with no PhraseNode ancestor)
                // and units that contain no PhraseNode at all fall back to the
                // unit-wide arch.
                //
                // ArsisThesisStrengthVariabilityByPhrase: when on, each phrase's
                // arch DEPTH is scaled by how high its pitch apex climbs relative to
                // the unit's pitch range — soaring phrases breathe to full Max while
                // flatter phrases arch less. When off, every phrase arches to the
                // same (full) depth.
                bool varyDepth = unit.ArsisThesisStrengthVariabilityByPhraseOverride
                                 ?? suite.ArsisThesisStrengthVariabilityByPhrase;

                double unitSpan = unitArchEnd > unitArchStart ? (double)(unitArchEnd - unitArchStart) : 0.0;

                Dictionary<string, (ulong ArchStart, ulong ArchEnd)>? archByWordId = null;
                Dictionary<string, double>? depthByWordId = null;
                // ISS-070 Stage 3a — resolved gestalt breath per phrase (Dynamic-dial
                // Bias = endpoint debt; length pool = Rhythmic weight × phrase length).
                // Both inert at the seeded Neutral default → byte-identical output.
                Dictionary<string, double>? biasByWordId = null;
                Dictionary<string, double>? lengthPoolByWordId = null;
                {
                    var phraseGroups = CollectPhraseGroups(unit);
                    // ISS-070 Stage 3b — only the real phrases feed the debt ledger.
                    var realPhrases = phraseGroups.FindAll(g => g.Phrase != null);
                    if (realPhrases.Count > 0)
                    {
                        archByWordId = new Dictionary<string, (ulong, ulong)>(System.StringComparer.Ordinal);
                        if (varyDepth)
                            depthByWordId = new Dictionary<string, double>(System.StringComparer.Ordinal);
                        biasByWordId = new Dictionary<string, double>(System.StringComparer.Ordinal);
                        lengthPoolByWordId = new Dictionary<string, double>(System.StringComparer.Ordinal);

                        // ISS-070 Stage 3b — the structure-layer debt ledger (mirrors
                        // VelocityEnvelopeComposer.BuildJobs): resolve each phrase's
                        // cascaded dials, then run the pre-pass so a phrase's arsis
                        // incurrence is repaid as thesis settling in its successor(s).
                        // Inert at the Neutral factory profile (Rate 0) → byte-identical.
                        var cascaded = new List<Zylafaun.Services.Generators.GregorianChant.Obligation.ArsisThesisControls>(realPhrases.Count);
                        foreach (var (phrase, _) in realPhrases)
                            cascaded.Add(Zylafaun.Services.Generators.GregorianChant.Obligation.ArsisThesisControls.Cascade(
                                suite.ArsisThesisDials,
                                unit.ArsisThesisDialOverrides,
                                phrase!.ArsisThesisDialOverrides));
                        var unitProfile = Zylafaun.Services.Generators.GregorianChant.Obligation.ThesisViolationProfile.Resolve(
                            suite.ThesisViolation, unit.ThesisViolationOverride);
                        var resolvedControls = Zylafaun.Services.Generators.GregorianChant.Obligation.ThesisDebtLedger.Resolve(
                            cascaded, unitProfile, unitIndex);

                        int phraseIndex = -1;
                        foreach (var (phrase, ids) in realPhrases)
                        {
                            phraseIndex++;
                            ulong gStart = ulong.MaxValue, gEnd = ulong.MinValue;
                            int apex = int.MinValue;
                            bool any = false;
                            foreach (var wid in ids)
                                if (notesByWordId.TryGetValue(wid, out var list))
                                    foreach (var n in list)
                                    {
                                        if (n.AbsoluteStartTime < gStart) gStart = n.AbsoluteStartTime;
                                        if (n.AbsoluteStartTime > gEnd) gEnd = n.AbsoluteStartTime;
                                        if (n.MidiNoteNum > apex) apex = n.MidiNoteNum;
                                        any = true;
                                    }
                            if (!any) continue;
                            foreach (var wid in ids)
                                archByWordId[wid] = (gStart, gEnd);
                            if (depthByWordId != null)
                            {
                                // Map the phrase apex into [0.25, 1.0] so even the
                                // lowest phrase keeps a gentle breath (floor 0.25)
                                // and the phrase reaching the unit's top pitch arches
                                // to full depth.
                                double norm = unitHigh > unitLow
                                    ? (double)(apex - unitLow) / (unitHigh - unitLow)
                                    : 1.0;
                                double depth = 0.25 + 0.75 * System.Math.Clamp(norm, 0.0, 1.0);
                                foreach (var wid in ids)
                                    depthByWordId[wid] = depth;
                            }

                            var ctl = resolvedControls[phraseIndex];
                            double bias = ctl.Dynamic.Bias;
                            double phraseSpan = gEnd > gStart ? (double)(gEnd - gStart) : 0.0;
                            // Provisional length normalisation (phrase span ÷ unit
                            // span) pending the durational-channel design; inert
                            // until the Rhythmic dial's weight rises above 0.
                            double lengthNorm = unitSpan > 0 ? System.Math.Clamp(phraseSpan / unitSpan, 0.0, 1.0) : 1.0;
                            double lengthPool = ctl.Rhythmic.Weight * lengthNorm;
                            foreach (var wid in ids)
                            {
                                biasByWordId[wid] = bias;
                                lengthPoolByWordId[wid] = lengthPool;
                            }
                        }
                    }
                }

                var pairs = new List<(ulong Start, int Midi, ulong ArchStart, ulong ArchEnd, int SemOffset, double DepthScale, double DynamicBias, double LengthPool)>(unitNotes.Count);
                foreach (var n in unitNotes)
                {
                    ulong aStart = unitArchStart, aEnd = unitArchEnd;
                    double depthScale = 1.0;
                    double bias = 0.0, lengthPool = 0.0;
                    if (n.ProgenitorLink is { } pl && pl.SourceWordId is string wid2)
                    {
                        if (archByWordId != null && archByWordId.TryGetValue(wid2, out var arch))
                        {
                            aStart = arch.ArchStart;
                            aEnd = arch.ArchEnd;
                        }
                        if (depthByWordId != null && depthByWordId.TryGetValue(wid2, out var d))
                            depthScale = d;
                        if (biasByWordId != null && biasByWordId.TryGetValue(wid2, out var b))
                            bias = b;
                        if (lengthPoolByWordId != null && lengthPoolByWordId.TryGetValue(wid2, out var lp))
                            lengthPool = lp;
                    }
                    pairs.Add((n.AbsoluteStartTime, n.MidiNoteNum, aStart, aEnd, n.SemiologicalOffset ?? 0, depthScale, bias, lengthPool));
                }

                jobs.Add(new Zylafaun.Services.ChantStudio.VelocityEnvelopeComposer.UnitDynamicsJob
                {
                    Notes = pairs,
                    BaseV = unit.IntensityBaseOverride ?? suite.IntensityBase,
                    MinV = unit.IntensityMinOverride ?? suite.IntensityMin,
                    MaxV = unit.IntensityMaxOverride ?? suite.IntensityMax,
                    ArsisStrength = unit.ArsisThesisStrengthOverride ?? suite.ArsisThesisStrength,
                    SemiologicalStrength = unit.SemiologicalStrengthOverride ?? suite.SemiologicalStrength,
                    PitchPercent = unit.PitchContourPercentOverride ?? suite.PitchContourPercent,
                    MaxDelta = unit.MaxDeltaBetweenNotesOverride ?? suite.MaxDeltaBetweenNotes,
                });
            }

            int matchedNotes = jobs.Sum(j => j.Notes.Count);
            if (jobs.Count == 0 || matchedNotes == 0)
            {
                Views.Dialogs.MessageBoxLite.Show(
                    $"Dynamics could not be applied: the suite's units matched none of the {totalNotes} note(s) in this view. " +
                    "The notes' source-word links don't line up with the current chant tree's words. " +
                    "Regenerate the melody from the tree you're editing, then reapply.",
                    "Dynamics — no notes matched", Window.GetWindow(this));
                return;
            }

            var (writes, report) = await System.Threading.Tasks.Task.Run(
                () => Zylafaun.Services.ChantStudio.VelocityEnvelopeComposer.ComputeVelocityWrites(jobs));

            // Write the composed dynamics onto the matched notes (D104). Applied on
            // the UI thread; the velocity lane redraws from the notes' change events.
            Zylafaun.Services.ChantStudio.VelocityEnvelopeComposer.ApplyWrites(
                notesByWordId.Values.SelectMany(l => l), writes);

            // Out-of-range velocities are always compressed (not clamped) back into
            // [Min, Max], preserving relative shape. Record the excursion to the
            // inspector log and notify the user that compression was applied, with
            // the three ways to reduce it — tailored to which rail was breached.
            if (report.HighExcursions > 0 || report.LowExcursions > 0)
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "Dynamics",
                    $"compressed to fit Min/Max — over:{report.HighExcursions} (max +{report.MaxOvershoot}), " +
                    $"under:{report.LowExcursions} (max -{report.MaxUndershoot}), scale:{report.MinScale:0.00}");

                bool low = report.LowExcursions > 0;
                bool high = report.HighExcursions > 0;

                var msg = new System.Text.StringBuilder();
                msg.AppendLine(
                    "Some notes' composed velocity fell outside your Min/Max range, so the affected unit(s) " +
                    "were automatically compressed to fit. Compression always applies to such violations; it " +
                    "preserves the relative shape of the notes rather than flattening them onto the Min/Max rail.");
                msg.AppendLine();
                if (low)
                    msg.AppendLine($"• {report.LowExcursions} note(s) fell below your Min (by up to {report.MaxUndershoot}).");
                if (high)
                    msg.AppendLine($"• {report.HighExcursions} note(s) rose above your Max (by up to {report.MaxOvershoot}).");
                msg.AppendLine();
                msg.AppendLine("To reduce or avoid the compression, you can:");
                msg.AppendLine();
                msg.AppendLine(
                    "1. Lower the influence sliders (Arsis Thesis Strength and/or Semiological Strength) so the " +
                    "dynamics swing less.");
                msg.AppendLine();

                msg.Append("2. Re-center the range around Mid: ");
                if (low && high)
                    msg.AppendLine("for the low breach raise Mid (or lower Min); for the high breach lower Mid (or raise Max).");
                else if (low)
                    msg.AppendLine("raise Mid (or lower Min) to give the low side more room.");
                else
                    msg.AppendLine("lower Mid (or raise Max) to give the high side more room.");
                msg.AppendLine();

                msg.Append("3. Widen the breached limit: ");
                if (low && high)
                    msg.AppendLine("lower Min for the low breach; raise Max for the high breach.");
                else if (low)
                    msg.AppendLine("lower Min.");
                else
                    msg.AppendLine("raise Max.");

                Views.Dialogs.MessageBoxLite.Show(
                    msg.ToString(), "Dynamics — compressed to fit Min/Max", Window.GetWindow(this),
                    suppressionKey: "dynamics.compression");
            }
        }

        private static IEnumerable<Zylafaun.ViewModels.ChantStudio.ChantUnitNode> EnumerateChantUnits(
            Zylafaun.ViewModels.ChantStudio.ChantTimelineNode root)
        {
            if (root is Zylafaun.ViewModels.ChantStudio.ChantUnitNode u)
                yield return u;
            foreach (var child in root.Children)
                foreach (var nested in EnumerateChantUnits(child))
                    yield return nested;
        }

        private static void CollectWordIds(
            Zylafaun.ViewModels.ChantStudio.ChantTimelineNode node,
            HashSet<string> into)
        {
            if (node is Zylafaun.ViewModels.ChantStudio.WordNode word)
                into.Add(word.Id.ToString("N"));
            foreach (var child in node.Children)
                CollectWordIds(child, into);
        }

        // Groups a unit's words by their containing PhraseNode. Each PhraseNode
        // descendant of the unit produces one group containing every WordNode in
        // its subtree. Words descended from the unit without a PhraseNode
        // ancestor land in a trailing fallback group (Phrase == null), which the
        // caller treats as the unit-level arch domain.
        private static List<(Zylafaun.ViewModels.ChantStudio.PhraseNode? Phrase, HashSet<string> WordIds)>
            CollectPhraseGroups(Zylafaun.ViewModels.ChantStudio.ChantUnitNode unit)
        {
            var groups = new List<(Zylafaun.ViewModels.ChantStudio.PhraseNode?, HashSet<string>)>();
            var orphan = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (var child in unit.Children)
                WalkForPhraseGrouping(child, groups, orphan);
            if (orphan.Count > 0) groups.Add((null, orphan));
            return groups;
        }

        private static void WalkForPhraseGrouping(
            Zylafaun.ViewModels.ChantStudio.ChantTimelineNode node,
            List<(Zylafaun.ViewModels.ChantStudio.PhraseNode?, HashSet<string>)> groups,
            HashSet<string> orphanBucket)
        {
            if (node is Zylafaun.ViewModels.ChantStudio.PhraseNode phrase)
            {
                var ids = new HashSet<string>(System.StringComparer.Ordinal);
                CollectWordIds(phrase, ids);
                if (ids.Count > 0) groups.Add((phrase, ids));
                return;
            }
            if (node is Zylafaun.ViewModels.ChantStudio.WordNode w)
                orphanBucket.Add(w.Id.ToString("N"));
            foreach (var c in node.Children)
                WalkForPhraseGrouping(c, groups, orphanBucket);
        }

        internal void EnsureDefaultTempoCurve(Composition composition) => LayDefaultTempoCurve(composition);

        /// <summary>The work of <see cref="EnsureDefaultTempoCurve"/>, needing no view.</summary>
        internal static void LayDefaultTempoCurve(Composition composition)
        {
            var foundation = composition.GetChannelsByHierarchy().FirstOrDefault(c => c.HierarchyLevel == 0);
            if (foundation == null) return;
            if (composition.TryGetFunctionCurve(foundation.ChannelIndex, "tempo", out _)) return;
            var first = composition.Measures.FirstOrDefault();
            var last = composition.Measures.LastOrDefault() ?? first;
            // Domain is half-open [Start..End). Use last+1 so the curve
            // spans through the end of the final measure.
            int domainEndMeasure = (last?.MeasureNumber ?? 4) + 1;
            var domain = new MeasureSpanEx(StartPositionEx.Create(first?.MeasureNumber ?? 1, 1), StartPositionEx.Create(domainEndMeasure, 1));
            // Seed a flat line at the composition's set tempo on the lane's fixed
            // absolute 40..208 BPM range (ruling 2026-07-17).
            double tempoY = Composition.CurveYFromTempoBpm(composition.Tempo);
            var anchors = new[]
            {
                new MeteredAnchor(StartPositionEx.Create(domain.Start.MeasureNumber, 1, 0, 1), tempoY),
                new MeteredAnchor(StartPositionEx.Create(domainEndMeasure, 1, 0, 1), tempoY)
            };
            // His order 2026-11-15: loading a composition does not make it unsaved. The flat
            // line the roll lays under a piece that has none is the roll's own furnishing, made
            // again at every opening, not an edit of his: a composition that was saved stays saved.
            bool wasSaved = !composition.HasUnsavedChanges;
            composition.SetFunctionCurve(foundation.ChannelIndex, "tempo", new PiecewiseCurve(domain, anchors));
            if (wasSaved) composition.MarkSaved();
        }

        /// <summary>
        /// Empty room after the last bar line, in WPF units, fixed whatever the zoom (his
        /// report 2026-11-05: on the last notes of a piece "I could only grab the tabbed
        /// window on the right" — the last bar ended flush with the roll's right side, so a
        /// pointer aimed at a last note's end landed on the Assets panel's divider).
        /// </summary>
        internal const double TrailingRoomPx = 48.0;

        /// <summary>
        /// Gives the roll its <see cref="TrailingRoomPx"/> after the last bar while a piece
        /// or an asset is open; none while the roll is empty, which stays exactly as wide as
        /// the window (D420).
        /// </summary>
        private void ApplyTrailingRoom()
        {
            if (TimelineContentHost == null) return;
            bool material = VM?.Composition != null || (VM?.IsInputMode == true && VM.InputWorkspace != null);
            var wanted = new Thickness(0, 0, material ? TrailingRoomPx : 0, 0);
            if (TimelineContentHost.Margin != wanted) TimelineContentHost.Margin = wanted;
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            ApplyTrailingRoom();
            if (e.PropertyName == nameof(PianoRollViewModel.Composition))
            {
                if (VM?.Composition != null) LoadComposition(VM.Composition);
                else UnloadComposition();
            }
            else if (e.PropertyName == nameof(PianoRollViewModel.SaveLightLit))
            {
                ApplySaveLight(VM?.SaveLightLit == true);   // D478
            }
            else if (e.PropertyName == nameof(PianoRollViewModel.ArmedMarkerKeypadKey))
            {
                // Hold the armed marker key highlighted on the keypad until marker mode ends.
                try { if (PianoKeypad != null) PianoKeypad.LatchedKey = VM?.ArmedMarkerKeypadKey; } catch { }
            }
            else if (e.PropertyName == nameof(PianoRollViewModel.RecordModeKeypadKey))
            {
                // Hold the key of the recording mode in force — Add, Replace or Push —
                // lit while the MIDI page shows (D331).
                try { if (PianoKeypad != null) PianoKeypad.LatchedKey = VM?.RecordModeKeypadKey; } catch { }
            }
            else if (e.PropertyName == nameof(PianoRollViewModel.RecordClickLevel))
            {
                // A Softer or Louder key was pressed (D337): set the click to the new
                // level and sound it once, so the level is heard as it is chosen.
                try
                {
                    ApplyRecordClickLevel();
                    if (SfPlayer?.IsInitialized == true && !_awaitingFirstNote && !_isRunning)
                    {
                        SfPlayer.Start();
                        SfPlayer.Click(false);
                    }
                }
                catch { }
            }
            else if (e.PropertyName == nameof(PianoRollViewModel.ShowStartExDebug))
            {
                if (VM!.ShowStartExDebug) DrawPlayheadStartExLabel();
                else ClearStartExLabel();
            }
            else if (e.PropertyName == nameof(PianoRollViewModel.Mode) ||
                     e.PropertyName == nameof(PianoRollViewModel.IsCompositionMode) ||
                     e.PropertyName == nameof(PianoRollViewModel.IsPerformanceMode) ||
                     e.PropertyName == nameof(PianoRollViewModel.IsAssetMode))
            {
                VM!.StatusText = $"Mode: {VM.ModeName}";
                SyncModeSelectorFromMode();
            }
            else if (e.PropertyName == nameof(PianoRollViewModel.HasComposition))
            {
                // D422 first amendment: with no composition the closed list shows Asset.
                SyncModeSelectorFromMode();
            }
            else if (e.PropertyName == nameof(PianoRollViewModel.AssetTempo))
            {
                // Propagate base tempo to shadow composition so the FunctionChannelLane BPM display updates
                if (DeepHost?.ShadowComposition != null && VM != null)
                {
                    DeepHost.ShadowComposition.Tempo = VM.AssetTempo;
                }
            }
            else if (e.PropertyName == nameof(PianoRollViewModel.SelectedNote))
            {
                // Phase 1 cross-pane selection sync: piano-roll single-click
                // (and any other path that mutates SelectedNote) pushes to the
                // Navigator and to the open Word Editor. This is intentionally
                // ungated by LinkSelectionToTree — that toggle continues to
                // govern only the playback-driven Navigator highlight push and
                // the visual highlight overlay. Notes lacking a ProgenitorLink
                // are silently no-op'd inside SyncSelectionFromPianoRoll.
                TraceLogger.LogInspectorEvent("LinkToTree",
                    $"SelectedNote changed; hasNote={(VM?.SelectedNote != null)} -> SyncSelectionFromPianoRoll");
                GetOwningMainWindow()?.SyncSelectionFromPianoRoll(VM?.SelectedNote);

                // A selection made on ANOTHER surface (the Notation window's notehead
                // click, D298) reaches the roll only through this property, so the lanes
                // are told to show it. A selection the roll made itself is already lit —
                // the lane that lit it reports it selected and nothing further happens.
                ApplyExternalNoteSelection(VM?.SelectedNote);
            }
            else if (e.PropertyName == nameof(PianoRollViewModel.SelectedRest))
            {
                // C124 second amendment: a rest selected on another surface (a press on it
                // in the Notation) is lit in the lane drawing it, as a note is (D298).
                ApplyExternalRestSelection(VM?.SelectedRest);
            }
            else if (e.PropertyName == nameof(PianoRollViewModel.SelectedEvents))
            {
                KeepKeypadOnTheSelection();
            }
        }

        private void ApplyExternalRestSelection(ChannelEvent? rest)
        {
            if (rest == null || _applyingExternalSelection || DeepHost == null) return;
            _applyingExternalSelection = true;
            try
            {
                var lanes = FindVisualChildren<Controls.NoteChannelLane>(DeepHost).ToList();
                foreach (var lane in lanes)
                    if (lane.IsEventSelected(rest)) return; // the roll made this selection itself
                foreach (var lane in lanes)
                    if (lane.TryShowExternalRestSelection(rest)) return;
            }
            catch (System.Exception ex)
            {
                TraceLogger.LogInspectorEvent("PianoRoll", "External rest selection sync failed: " + ex.Message);
            }
            finally
            {
                _applyingExternalSelection = false;
            }
        }

        // Re-entrancy guard: applying an external selection runs the lane's own selection
        // path, which re-assigns VM.SelectedNote (a no-op for the same note, but the
        // transient null from its clear step re-enters this handler).
        private bool _applyingExternalSelection;

        private void ApplyExternalNoteSelection(Models.ZyNote? note)
        {
            if (note == null || _applyingExternalSelection || DeepHost == null) return;
            _applyingExternalSelection = true;
            try
            {
                var lanes = FindVisualChildren<Controls.NoteChannelLane>(DeepHost).ToList();
                foreach (var lane in lanes)
                    if (lane.IsEventSelected(note)) return; // the roll made this selection itself
                foreach (var lane in lanes)
                    if (lane.TryShowExternalSelection(note)) return;
            }
            catch (System.Exception ex)
            {
                TraceLogger.LogInspectorEvent("PianoRoll", "External selection sync failed: " + ex.Message);
            }
            finally
            {
                _applyingExternalSelection = false;
            }
        }

        public void LoadComposition(Composition composition)
        {
            if (_composition != null)
            {
                try { _composition.PropertyChanged -= OnCompositionPropertyChanged; } catch { }
            }
            if (!ReferenceEquals(_composition, composition))
            {
                CloseBarSignaturesWindow();
                ClearEditSpanForNewMaterial();   // D480
                // A piece opens with no solo (D183). The solo is saved in the file but not
                // put back on opening. Until 2026-12-07 the velocity bar emptied it whenever
                // it was rebuilt; it now keeps the composition's solo (his report that day),
                // so the solo is ended here, and the bar is told.
                if (composition.SoloedChannelIndices().Count > 0)
                {
                    composition.SetSoloedChannels(System.Array.Empty<int>());
                    foreach (var velocityLane in FindVisualChildren<VelocityAftertouchLane>(this))
                        velocityLane.TakeSoloFromComposition();
                }
            }

            _composition = composition;
            try { _composition.PropertyChanged += OnCompositionPropertyChanged; } catch { }

            _autoMinVerticalApplied = false;
            _keyboardDrawnAfterNonZeroHeight = false;

            EnsureDefaultTempoCurve(composition);
            // Pitch Range channel deliberately NOT attached (ruling D30,
            // 2026-07-27): the experiment is reserved for the electronica work
            // and stays parked until that is built. EnsureDefaultPitchRange-
            // ChannelAndCurve below is kept for that day.
            VM?.StatusText = $"Loaded composition: {composition.Title}";
            _hasAnyNotes = composition.Measures.SelectMany(m => m.GetAllEvents()).SoundingNotes().Any();
            RenderComposition();
        }

        /// <summary>
        /// Releases the loaded composition — the counterpart of
        /// <see cref="LoadComposition"/>, run when the view model's Composition goes
        /// null (the Clear button). The lanes themselves are rebuilt by the
        /// ChannelSetHost, which binds to the same property; this drops the view's
        /// own reference and subscription and repaints what the view draws directly
        /// (lane bars, keyboard, playhead).
        /// </summary>
        internal void UnloadComposition()
        {
            if (_composition != null)
            {
                try { _composition.PropertyChanged -= OnCompositionPropertyChanged; } catch { }
            }
            CloseBarSignaturesWindow();
            ClearEditSpanForNewMaterial();   // D480
            _composition = null;
            _hasAnyNotes = false;
            _autoMinVerticalApplied = false;
            _keyboardDrawnAfterNonZeroHeight = false;
            _playheadXTicks = 0;
            RenderComposition();
        }

        // PARKED (ruling D30, 2026-07-27): pitch range is reserved for the
        // electronica work. No caller — reattach in LoadComposition when that
        // work begins.
        private void EnsureDefaultPitchRangeChannelAndCurve(Composition composition)
        {
            // Create a dedicated deep structure channel for pitch-range constraints.
            // This keeps the curve separate from tempo/foundation concerns.
            var existing = composition.GetChannelsByHierarchy()
                .FirstOrDefault(c => string.Equals(c.GetParameter<string>("ChannelFunction"), Composition.PitchRangeChannelFunctionName, StringComparison.OrdinalIgnoreCase));

            int channelId;
            if (existing != null)
            {
                channelId = existing.ChannelIndex;
            }
            else
            {
                channelId = composition.CreateDeepStructureChannel("Pitch Range", hierarchyLevel: 1);
                var md = composition.GetChannelMetadata(channelId);
                if (md != null)
                {
                    md.SetParameter("ChannelFunction", Composition.PitchRangeChannelFunctionName);
                    md.SetParameter("PreferredCurveName", Composition.PitchRangeCurveName);
                    md.SetParameter("LaneHeader", "Pitch Range");
                }

                // Ensure the default channel set includes the new channel so its lane shows up.
                composition.EnsureDefaultChannelSet();
            }

            if (composition.TryGetFunctionCurve(channelId, Composition.PitchRangeCurveName, out _))
                return;

            var first = composition.Measures.FirstOrDefault();
            var last = composition.Measures.LastOrDefault() ?? first;
            var domain = new MeasureSpanEx(
                StartPositionEx.Create(first?.MeasureNumber ?? 1, 1),
                StartPositionEx.Create(last?.MeasureNumber ?? 4, 1));

            // Y values remain normalized 0..1 at the curve model level.
            // Editors map this to actual MIDI-note range (0..127) as needed.
            var anchors = new[]
            {
                new MeteredAnchor(StartPositionEx.Create(domain.Start.MeasureNumber, 1, 0, 1), 0.25),
                new MeteredAnchor(StartPositionEx.Create((domain.Start.MeasureNumber + domain.End.MeasureNumber) / 2, 1, 0, 1), 0.75),
                new MeteredAnchor(StartPositionEx.Create(domain.End.MeasureNumber, 1, 0, 1), 0.25)
            };

            var curve = new PiecewiseCurve(domain, anchors) { Title = "Pitch Range" };
            composition.SetFunctionCurve(channelId, Composition.PitchRangeCurveName, curve);
        }

        private void OnCompositionPropertyChanged(object? sender, PropertyChangedEventArgs e) { }

        // The physical-key to keypad-key map moved to KeypadShortcut.MapToKeypadKey (D175,
        // 2026-08-15) so that one table serves every keypad host. It lived here, reachable
        // only while the focus was inside this roll.

        /// <summary>
        /// Executes a keypad key command. Uses the on-screen KeypadControl when the
        /// popup is open; otherwise falls back to the ViewModel's KeypadMode directly
        /// (the KeypadControl's CurrentMode binding doesn't resolve when the popup is closed).
        /// </summary>
        private void ExecuteKeypadKey(KeypadKey key)
        {
            if (IsKeypadOpen && PianoKeypad != null)
            {
                PianoKeypad.ExecuteKey(key);
                return;
            }

            var mode = VM?.KeypadMode;
            if (mode?.KeyDefinitions.TryGetValue(key, out var def) == true)
            {
                if (def.Command?.CanExecute(def.CommandParameter) == true)
                {
                    def.Command.Execute(def.CommandParameter);
                }
            }
        }

        // ── ISS-066 arrow-key diagnostic (temporary) — writes to startup-log.txt + Inspector ──
        private static void ArrowDiag(string m)
        {
            Zylafaun.Diagnostics.StartupLogger.Log("[ARROWDIAG] " + m);
            try { Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("ArrowDiag", m); } catch { }
        }

        /// <summary>
        /// Put keyboard focus on a <see cref="NoteChannelLane"/> so arrow keys scrub the
        /// roll. Clicking the roll used to force focus onto the PianoRollView <em>root</em>,
        /// where arrow keys are unhandled — WPF then runs directional focus-navigation that
        /// walks focus out of the roll and into the docked Navigator, which swallows every
        /// subsequent arrow (ISS-066). Focusing a lane (the one under the click, else the
        /// first visible one) keeps arrows scrubbing the roll. Falls back to the root only
        /// when no lane exists.
        /// </summary>
        private void FocusScrubTarget(DependencyObject? clickedOrigin)
        {
            try
            {
                // A click inside an open popup belongs to that popup, and moving keyboard
                // focus out from under it destroys the interaction in progress.
                //
                // This is what broke the keypad's palette drop list (his report
                // 2026-08-08: "when I click on the drop list and select Rests, nothing
                // happens. It continues to show notes."). The drop list's entries live in
                // a popup, and the piano roll's PreviewMouseDown reaches them, so pressing
                // "Rests" moved focus to a note lane, the combo box closed its list on
                // losing focus, and the release never landed on the entry — no selection,
                // no palette switch, and no error to see.
                if (OriginatesInPopup(clickedOrigin)) return;

                var lanes = FindVisualChildren<NoteChannelLane>(this).ToList();
                if (lanes.Count == 0) { Focus(); return; }

                // Already inside a lane → leave focus where it is.
                if (lanes.Any(l => l.IsKeyboardFocusWithin)) return;

                // Prefer the lane under the click.
                NoteChannelLane? target = null;
                for (var d = clickedOrigin; d != null; d = VisualTreeHelper.GetParent(d))
                {
                    if (d is NoteChannelLane lane) { target = lane; break; }
                }
                target ??= lanes.FirstOrDefault(l => l.IsVisible) ?? lanes[0];
                System.Windows.Input.Keyboard.Focus(target);
            }
            catch { try { Focus(); } catch { } }
        }

        /// <summary>
        /// Whether a clicked element sits inside an open popup — a drop list's entries, a
        /// context menu, a tool tip's content, the keypad in its own popup.
        ///
        /// A popup's content is a separate visual tree whose root is a PopupRoot; the walk
        /// therefore stops at the first PopupRoot it meets. The type is internal to WPF, so
        /// it is recognised by name. <see cref="NextVisualOrLogicalParent"/> is used rather
        /// than VisualTreeHelper.GetParent alone because a click can originate on flow
        /// content (a Run inside a text block), which is a ContentElement and not a Visual.
        /// </summary>
        private static bool OriginatesInPopup(DependencyObject? origin)
        {
            for (DependencyObject? node = origin; node != null; node = NextVisualOrLogicalParent(node))
            {
                if (node.GetType().Name == "PopupRoot") return true;
            }
            return false;
        }

        private static DependencyObject? NextVisualOrLogicalParent(DependencyObject node)
        {
            if (node is Visual or System.Windows.Media.Media3D.Visual3D)
            {
                var parent = VisualTreeHelper.GetParent(node);
                if (parent != null) return parent;
            }
            return LogicalTreeHelper.GetParent(node);
        }

        private void UserControl_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is InputKey.Left or InputKey.Right or InputKey.Up or InputKey.Down)
            {
                var fe = System.Windows.Input.Keyboard.FocusedElement as System.Windows.FrameworkElement;
                ArrowDiag($"PianoRoll.PreviewKeyDown key={e.Key} focused={fe?.GetType().Name} focusWithinRoll={IsKeyboardFocusWithin} src={e.OriginalSource?.GetType().Name}");
            }

            // The palette letters (N/R/H/U) and the numpad keys used to be routed to the
            // keypad HERE, which is why they only ever worked while the keyboard focus was
            // inside this roll — his report of 2026-08-15, that he could not build a chord
            // because H and + did nothing from anywhere else in the window. D175 moved the
            // routing to KeypadShortcut, a class handler on Window, which answers them for
            // any surface implementing IKeypadHost. Being a PreviewKeyDown handler further
            // up the tunnel, it marks the press handled before this method is reached, so
            // there is nothing left to do here and nothing that can double-fire.

            if (e.Key == InputKey.Q) _isQPressed = true;
            if (e.Key == InputKey.W) _isWPressed = true;
            if (e.Key == InputKey.Y) _isYPressed = true;
            if (e.Key == InputKey.E) _isEPressed = true;

            if (e.Key == InputKey.R && VM != null && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                if (VM.Mode == PianoRollViewModel.PianoRollMode.Asset)
                {
                    if (ConfirmLeavingAsset("Leave the asset?", out bool discard, offerSetAside: true))   // D383, D422 second amendment
                    {
                        VM.Mode = PianoRollViewModel.PianoRollMode.Composition;
                        if (discard) VM.DiscardSetAsideAsset();   // D422 first amendment
                    }
                    SyncModeSelectorFromMode();
                }
                else
                {
                    VM.Mode = PianoRollViewModel.PianoRollMode.Asset;
                }
                e.Handled = true;
                return;
            }

            // Marker mode is the most trapping state on this surface, so Escape
            // leaves it FIRST — before clearing a selection or dropping asset
            // mode — and it works whether or not the keypad is open. Until
            // 2026-08-07 the only way out was picking another function ON the
            // keypad, so closing the keypad stranded the user in a mode whose
            // exit had gone with it: every voice but one dimmed, and no gesture
            // to undo it. His words: "if the keypad was not open, does that mean
            // I was not in marker mode?" — it did not.
            if (e.Key == InputKey.Escape && VM != null && VM.IsInMarkerMode)
            {
                VM.ExitMarkerMode();
                e.Handled = true;
                return;
            }

            // D384: Escape removes a standing copy box before anything else it does; while
            // the box is held, it takes the drag back instead (seventh amendment).
            if (e.Key == InputKey.Escape)
            {
                var lanesWithBox = FindVisualChildren<NoteChannelLane>(this).Where(l => l.HasCopyBox).ToList();
                if (lanesWithBox.Count > 0)
                {
                    var held = lanesWithBox.Where(l => l.IsDraggingCopyBox).ToList();
                    if (held.Count > 0) foreach (var lane in held) lane.CancelCopyBoxDrag();
                    else foreach (var lane in lanesWithBox) lane.RemoveCopyBox();
                    e.Handled = true;
                    return;
                }
            }

            if (e.Key == InputKey.Escape && VM != null && VM.IsAssetMode)
            {
                // If any visible NoteChannelLane has an active selection, let Escape
                // clear that selection rather than exiting asset mode. Each lane handles
                // its own Esc in its PreviewKeyDown when focus is within it; here we
                // forward to all lanes that report a selection so the user doesn't
                // accidentally drop the entire workspace just to deselect.
                var lanesWithSelection = FindVisualChildren<NoteChannelLane>(this)
                    .Where(l => l.HasSelection)
                    .ToList();
                if (lanesWithSelection.Count > 0)
                {
                    foreach (var lane in lanesWithSelection)
                        lane.ClearSelectionPublic();
                    e.Handled = true;
                    return;
                }

                // Ruling D383: Escape never leaves asset mode. It did until 2026-10-20,
                // and a second Escape dropped a motif being entered with no way back on
                // screen. Leaving is by the mode list (which asks first), Save, or Clear.
                e.Handled = true;
                return;
            }

            if (VM != null && VM.IsAssetMode && !Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                switch (e.Key)
                {
                    // Through ArmDuration, not by assigning SelectedNoteDuration, so these
                    // shortcuts carry the keypad's armed dots like every other duration key.
                    // Assigning the plain static value here would silently drop the dots.
                    case InputKey.D1: VM.ArmDuration(1); e.Handled = true; return;
                    case InputKey.D2: VM.ArmDuration(2); e.Handled = true; return;
                    case InputKey.D3: VM.ArmDuration(4); e.Handled = true; return;
                    case InputKey.D4: VM.ArmDuration(8); e.Handled = true; return;
                    case InputKey.D5: VM.ArmDuration(16); e.Handled = true; return;
                }
            }

            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                // Ctrl+Z undoes and Ctrl+Shift+Z redoes (his order 2026-08-24,
                // replacing Ctrl+Y for the redo); the sketch already reads these
                // two the same way (D199).
                // ISS-147: an undo or a redo writes one line to the Inspector log
                // saying what it put back — the roll shows the change but names
                // nothing, and an empty history would otherwise look like a fault.
                if (e.Key == InputKey.Z && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                {
                    if (UndoRedoManager.Instance.CanUndo) UndoRedoManager.Instance.Undo();
                    else Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                        "EditHistory", "Nothing to undo.");
                    e.Handled = true;
                }
                else if (e.Key == InputKey.Z && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                {
                    if (UndoRedoManager.Instance.CanRedo) UndoRedoManager.Instance.Redo();
                    else Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                        "EditHistory", "Nothing to redo.");
                    e.Handled = true;
                }
                // Ctrl+C and Ctrl+V (D384 seventh and ninth amendments) are heard from the
                // window by RollCopyKeys, which calls CopySelectionByKey and PasteCopyByKey.
            }

            // Arrow keys: a NoteChannelLane scrubs the roll and marks the key handled.
            //  - If focus is already inside a lane, let the key tunnel down untouched.
            //  - If focus is within the roll but NOT in a lane (the root UserControl, a
            //    ToggleButton, etc.), redirect focus to a lane and mark the key handled so
            //    WPF directional focus-navigation can never walk focus out of the roll and
            //    into the docked Navigator, which would swallow all further arrows (ISS-066).
            // A selected MarkerLane marker owns the Delete key — with the fail-safe deletion warning.
            if (_selectedMarker != null && (e.Key == InputKey.Delete || e.Key == InputKey.Back))
            {
                DeleteSelectedMarker();
                e.Handled = true;
                return;
            }

            // A selected MarkerLane marker captures Left/Right to walk the selection chronologically,
            // before the arrow keys fall through to the lane-scrub behavior below.
            if (_selectedMarker != null && (e.Key == InputKey.Left || e.Key == InputKey.Right))
            {
                MoveMarkerSelection(e.Key == InputKey.Right ? +1 : -1);
                e.Handled = true;
                return;
            }

            if (e.Key == InputKey.Left || e.Key == InputKey.Right || e.Key == InputKey.Up || e.Key == InputKey.Down)
            {
                var lanes = FindVisualChildren<NoteChannelLane>(this).ToList();
                if (lanes.Any(n => n.IsKeyboardFocusWithin))
                    return; // lane scrubs + marks handled

                var lane = lanes.FirstOrDefault(l => l.IsVisible) ?? lanes.FirstOrDefault();
                if (lane != null)
                    System.Windows.Input.Keyboard.Focus(lane);
                e.Handled = true; // never let the arrow escape the roll
                return;
            }
        }

        private void UserControl_PreviewKeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == InputKey.Q) _isQPressed = false;
            else if (e.Key == InputKey.W) _isWPressed = false;
            else if (e.Key == InputKey.Y) _isYPressed = false;
            else if (e.Key == InputKey.E) _isEPressed = false;
        }

        private void UserControl_KeyDown(object sender, KeyEventArgs e) => UserControl_PreviewKeyDown(sender, e);
        private void UserControl_KeyUp(object sender, KeyEventArgs e) => UserControl_PreviewKeyUp(sender, e);

        private void UserControl_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Handled) return;
            // Let Ctrl+Wheel tunnel through to descendants (e.g. tempo lane constant-line shift).
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) return;
            double notches = e.Delta / 120.0;
            bool qDown = Keyboard.IsKeyDown(InputKey.Q);
            bool wDown = Keyboard.IsKeyDown(InputKey.W);
            bool yDown = Keyboard.IsKeyDown(InputKey.Y);
            bool eDown = Keyboard.IsKeyDown(InputKey.E);

            if (qDown)
            {
                if (TimelineScrollViewer != null)
                {
                    double viewport = TimelineScrollViewer.ViewportWidth;
                    double contentWidth = ConvertPositionToPixels(GetActiveTimelineEnd());
                    double maxOffset = System.Math.Max(0, contentWidth - viewport);
                    double target = System.Math.Max(0, System.Math.Min(TimelineScrollViewer.HorizontalOffset - notches * ScrollIncrement, maxOffset));
                    TimelineScrollViewer.ScrollToHorizontalOffset(target);
                    SyncMarkerLaneToTimelineHorizontal();
                }
                e.Handled = true;
                return;
            }

            if (wDown)
            {
                double newScale = _horizontalScale * (1.0 + (ScaleIncrement * notches));
                newScale = System.Math.Max(MinScaleHorizontal, System.Math.Min(MaxScale, newScale));

                if (TimelineScrollViewer != null)
                {
                    long activeEnd = GetActiveTimelineEnd();
                    double viewport = TimelineScrollViewer.ViewportWidth;
                    if (viewport > 0 && activeEnd > 0)
                    {
                        double widthAtNewScale = ConvertPositionToPixels(activeEnd, newScale);
                        if (widthAtNewScale < viewport)
                        {
                            double widthAtUnitScale = ConvertPositionToPixels(activeEnd, 1.0);
                            if (widthAtUnitScale > 0)
                            {
                                double minScaleToFit = viewport / widthAtUnitScale;
                                newScale = System.Math.Max(newScale, minScaleToFit);
                            }
                        }
                    }
                }

                if (System.Math.Abs(newScale - _horizontalScale) > 0.0001)
                {
                    // His report 2026-10-13: on a large piece each notch redrew every lane
                    // before the next notch was read, so a spin of the wheel played back
                    // notch by notch long after the hand had stopped. A notch now only
                    // moves the scale and the zoom readout; ONE redraw runs once the
                    // wheel's waiting input has been read, at the scale it ended on.
                    // His order 2026-10-14: the measure under the pointer stays where it
                    // is. The time under the pointer is taken at the first notch of a
                    // spin, at the scale the spin started from.
                    _zoomAnchor ??= TimeUnderPointer(e);
                    _horizontalScale = newScale;
                    UpdateZoomDisplay();
                    if (!_horizontalZoomRedrawQueued)
                    {
                        _horizontalZoomRedrawQueued = true;
                        Dispatcher.BeginInvoke(new Action(ApplyHorizontalZoom), DispatcherPriority.Background);
                    }
                }

                e.Handled = true;
                return;
            }

            if (yDown || eDown)
            {
                return;
            }

            if (TimelineScrollViewer != null)
            {
                double target = System.Math.Max(0, System.Math.Min(TimelineScrollViewer.VerticalOffset - notches * 60.0, TimelineScrollViewer.ScrollableHeight));
                TimelineScrollViewer.ScrollToVerticalOffset(target);
                e.Handled = true;
            }
        }

        private bool _horizontalZoomRedrawQueued;

        /// <summary>
        /// The point of the music a horizontal zoom keeps in place (his order
        /// 2026-10-14): a time in chronons and the distance from the left of the roll's
        /// visible area at which it is to stand once the zoom has been drawn. Null when
        /// the zoom has nothing to hold.
        /// </summary>
        private (double Chronon, double ViewX)? _zoomAnchor;

        /// <summary>The scale the last W click set, so the next W click can tell it
        /// follows on from it.</summary>
        private double? _lastWClickScale;

        private static double PixelsPerChrononAt(double scale)
            => scale * BasePixelsPerQuarter / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        /// <summary>
        /// The time under the pointer and the pointer's distance from the left of the
        /// roll's visible area, read through the first note lane's canvas, whose x is
        /// the time times the pixels per chronon. Null with no note lane or no scroller.
        /// </summary>
        private (double Chronon, double ViewX)? TimeUnderPointer(MouseEventArgs e)
        {
            if (DeepHost == null || TimelineScrollViewer == null) return null;
            var lane = FindVisualChildren<NoteChannelLane>(DeepHost).FirstOrDefault();
            if (lane?.NotesCanvas == null) return null;
            double canvasX = e.GetPosition(lane.NotesCanvas).X;
            var inView = e.GetPosition(TimelineScrollViewer);
            double viewX = inView.X;
            if (viewX < 0 || viewX > TimelineScrollViewer.ViewportWidth
                || inView.Y < 0 || inView.Y > TimelineScrollViewer.ViewportHeight) return null;
            return (System.Math.Max(0, canvasX) / PixelsPerChrononAt(_horizontalScale), viewX);
        }

        /// <summary>
        /// Scrolls so the anchored time stands at its place in the visible area, as far
        /// as the ends of the piece allow. Lays out first, so the scroller knows the
        /// width the new scale gives the piece.
        /// </summary>
        private void ScrollToZoomAnchor()
        {
            if (_zoomAnchor is not { } anchor) return;
            _zoomAnchor = null;
            if (DeepHost == null || TimelineScrollViewer == null) return;
            var lane = FindVisualChildren<NoteChannelLane>(DeepHost).FirstOrDefault();
            if (lane?.NotesCanvas == null) return;

            TimelineScrollViewer.UpdateLayout();
            double canvasOriginX;
            try { canvasOriginX = lane.NotesCanvas.TranslatePoint(new Point(0, 0), TimelineScrollViewer).X; }
            catch { return; }
            double anchorNowX = canvasOriginX + anchor.Chronon * PixelsPerChrononAt(_horizontalScale);
            double target = TimelineScrollViewer.HorizontalOffset + (anchorNowX - anchor.ViewX);
            target = System.Math.Clamp(target, 0, System.Math.Max(0, TimelineScrollViewer.ScrollableWidth));
            TimelineScrollViewer.ScrollToHorizontalOffset(target);
            TimelineScrollViewer.UpdateLayout();
        }

        /// <summary>
        /// His order 2026-10-14: a left click while W is held sets the zoom to eight
        /// measures across the roll's visible area — eight of the clicked measure's
        /// length — with the clicked measure centred under the pointer, as far as the
        /// ends of the piece allow. The click does nothing else: no note is selected or
        /// written.
        /// </summary>
        private void PianoRollRoot_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!Keyboard.IsKeyDown(InputKey.W) || TimelineScrollViewer == null) return;
            if (TimeUnderPointer(e) is not { } pointer) return;
            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0) return;
            ulong at = (ulong)pointer.Chronon;
            var measure = measures.FirstOrDefault(m => at >= m.StartTime && at < m.StartTime + m.Duration)
                          ?? measures[^1];
            double viewport = TimelineScrollViewer.ViewportWidth;
            if (viewport <= 0 || measure.Duration == 0) return;

            // A W click made while the zoom still stands where the last W click put it
            // shows four measures instead of eight (his order 2026-10-15: "successively
            // clicking it ... should zoom in to show 4 measures"), so a double click
            // lands on four. Any other zoom in between starts again at eight.
            bool successive = _lastWClickScale is { } last && System.Math.Abs(_horizontalScale - last) < 1e-9;
            if (!successive) _wClickReturnScales.Clear();
            int measuresAcross = successive ? 4 : 8;
            double scale = viewport / (measuresAcross * (double)measure.Duration * PixelsPerChrononAt(1.0));
            _wClickReturnScales.Push(_horizontalScale);
            _horizontalScale = System.Math.Clamp(scale, MinScaleHorizontal, MaxScale);
            _lastWClickScale = _horizontalScale;
            _zoomAnchor = (measure.StartTime + measure.Duration / 2.0, pointer.ViewX);
            UpdateZoomDisplay();
            ApplyHorizontalZoom();
            e.Handled = true;
        }

        /// <summary>
        /// The zooms the W left clicks came from, latest on top, so W right clicks can
        /// step back through them. Emptied when a W click starts afresh at eight.
        /// </summary>
        private readonly Stack<double> _wClickReturnScales = new();
        private bool _swallowRightButtonUp;

        /// <summary>
        /// His order 2026-10-15: a right click while W is held reverses the W left
        /// clicks, one step per click — from four measures back to eight, from eight
        /// back to the zoom that stood before the first W click — keeping the point
        /// under the pointer in place. With no W left click to reverse it does nothing.
        /// The click opens no menu.
        /// </summary>
        private void PianoRollRoot_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!Keyboard.IsKeyDown(InputKey.W) || TimelineScrollViewer == null) return;
            if (TimeUnderPointer(e) is not { } pointer) return;
            e.Handled = true;
            _swallowRightButtonUp = true;

            bool stillWhereLeft = _lastWClickScale is { } last && System.Math.Abs(_horizontalScale - last) < 1e-9;
            if (!stillWhereLeft || _wClickReturnScales.Count == 0)
            {
                _wClickReturnScales.Clear();
                _lastWClickScale = null;
                return;
            }

            _horizontalScale = _wClickReturnScales.Pop();
            // Back at the eight-measure step, a W left click goes on to four again.
            _lastWClickScale = _wClickReturnScales.Count > 0 ? _horizontalScale : null;
            _zoomAnchor = pointer;
            UpdateZoomDisplay();
            ApplyHorizontalZoom();
        }

        private void PianoRollRoot_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_swallowRightButtonUp) return;
            _swallowRightButtonUp = false;
            e.Handled = true;
        }

        /// <summary>
        /// Redraws the roll at the horizontal scale the W + wheel zoom has reached. Queued
        /// below input priority by the wheel handler, so however many notches arrived it
        /// runs once, after the last of them.
        /// </summary>
        private void ApplyHorizontalZoom()
        {
            _horizontalZoomRedrawQueued = false;
            double newPixelsPerUnit = _horizontalScale * BasePixelsPerQuarter;
            UpdateOverviewMode();

            if (DeepHost != null)
            {
                var measurePositions = BuildMeasurePositions01();
                DeepHost.PixelsPerUnit = newPixelsPerUnit;
                DeepHost.MeasurePositions01 = measurePositions;
                // Scroll to the held point before the lanes draw, so they draw what will
                // be on screen.
                ScrollToZoomAnchor();
                foreach (var funcLane in FindVisualChildren<FunctionChannelLane>(DeepHost))
                {
                    funcLane.PixelsPerUnit = newPixelsPerUnit;
                    funcLane.MeasurePositions01 = measurePositions;
                    funcLane.RenderContent();
                }
                foreach (var velLane in FindVisualChildren<VelocityAftertouchLane>(DeepHost))
                    velLane.OverviewMode = _overviewZoom;
                foreach (var noteLane in FindVisualChildren<NoteChannelLane>(DeepHost))
                {
                    noteLane.OverviewMode = _overviewZoom;
                    noteLane.PixelsPerUnit = newPixelsPerUnit;
                    noteLane.MeasurePositions01 = measurePositions;
                    noteLane.ShowBeatLines = ShowBeatLines;
                    noteLane.BeatLineDurationChronons = SelectedBeatLineDurationChronons;
                    noteLane.BeatLineOpacity = BeatLineOpacity;
                    noteLane.RenderContent();
                }
            }

            DrawLaneBars();

            if (TimelineScrollViewer != null)
            {
                double viewport = TimelineScrollViewer.ViewportWidth;
                double contentWidth = ConvertPositionToPixels(GetActiveTimelineEnd());
                double maxOffset = System.Math.Max(0, contentWidth - viewport);
                if (TimelineScrollViewer.HorizontalOffset > maxOffset)
                {
                    TimelineScrollViewer.ScrollToHorizontalOffset(maxOffset);
                }
                SyncMarkerLaneToTimelineHorizontal();
            }

            PositionPlayheadByTicks(_playheadXTicks);

            // His report 2026-10-16: a quick turn of the wheel zoomed no further than one
            // notch. The redraw replaces the lane shapes, and the mouse still points at the
            // removed shape under the pointer until it moves; wheel notches waiting in the
            // queue were sent to that shape, outside the window, and lost. Read what is
            // under the pointer again now, so the waiting notches reach the roll.
            Mouse.Synchronize();
        }

        /// <summary>
        /// The horizontal scale below which the roll draws the map (his order
        /// 2026-10-14): the scale at which the shortest sounding note is
        /// <see cref="ShortestNoteMinimumWidthPx"/> wide. Two choices of mine, his to
        /// change: a note shorter than a 64th counts as a 64th, so a stray sliver cannot
        /// put the map on at every zoom; and the tied segments of a note crossing a bar
        /// line do not count, since the pair is drawn as one note. With nothing on the
        /// roll the map is never drawn.
        /// </summary>
        private double OverviewThresholdScale()
        {
            if (ShortestSoundingNoteChronons() is not { } shortest) return MinScaleHorizontal;
            shortest = System.Math.Max(shortest, ChrononTime.CHRONONS_PER_WHOLE_NOTE / 64UL);
            double widthAtUnitScale = ConvertPositionToPixels(unchecked((long)shortest), 1.0);
            if (widthAtUnitScale <= 0) return MinScaleHorizontal;
            return System.Math.Clamp(ShortestNoteMinimumWidthPx / widthAtUnitScale, MinScaleHorizontal, MaxScale);
        }

        /// <summary>
        /// The length of the shortest sounding note or chord of the active document — the
        /// asset workspace or the composition — in chronons, or null when it holds none.
        /// Rests and artifacts do not count. Notes carrying a tie are passed over, the
        /// tied pair being one note on the screen; they count only when no untied note
        /// exists.
        /// </summary>
        private ulong? ShortestSoundingNoteChronons()
        {
            IEnumerable<ChannelEvent> events;
            if (IsWorkspaceTimelineActive && VM?.InputWorkspace != null)
                events = VM.InputWorkspace.GetAllEvents();
            else if (_composition != null)
                events = _composition.Measures.SelectMany(m => m.GetAllEvents());
            else
                return null;

            ulong? shortestUntied = null, shortestAny = null;
            foreach (var evt in events)
            {
                if (evt is not (ZyNote or ZyAMNote or ZyChord)) continue;
                ulong length = evt.MetricChronons ?? 0UL;
                if (length == 0) continue;
                if (shortestAny == null || length < shortestAny) shortestAny = length;
                bool tied = evt is ZyNote n && n.Tie != TieFlags.None;
                if (!tied && (shortestUntied == null || length < shortestUntied)) shortestUntied = length;
            }
            return shortestUntied ?? shortestAny;
        }

        /// <summary>
        /// Reads the content's threshold and sets whether the zoom now in force draws the
        /// map. Called wherever the zoom or the content changes, before the lanes draw;
        /// the threshold is read from the content at that moment, so an edit that adds or
        /// removes the shortest note is in force at the next zoom or load.
        /// </summary>
        private void UpdateOverviewMode()
        {
            _overviewZoom = _horizontalScale < OverviewThresholdScale();
        }

        private void UserControl_PreviewMouseWheel(object sender, MouseWheelEventArgs e) => UserControl_MouseWheel(sender, e);

        // The "?" at the start of the note lane offers three help topics rather than opening
        // one fixed page: the note-lane controls, the piano roll itself, and the function lanes.
        // ── The ⊝ help-card half-button (his order 2026-08-29, D262) ─────────

        /// <summary>
        /// Whether THIS tab's help cards are turned off. The tab is
        /// its own help-card context, exactly as a DialogLite is one (D123) and
        /// the Motivic Row Studio tab is one (D187): silencing reaches the
        /// cards on this tab's controls and nothing else — not the other tabs,
        /// not the dialogs, not the help window.
        /// </summary>
        public bool HelpCardsHidden { get; private set; }

        /// <summary>The name this tab's help-card choice is remembered under —
        /// its own type, the same rule the DialogLite chrome applies.</summary>
        private string HelpCardSettingKey => GetType().FullName ?? GetType().Name;

        /// <summary>
        /// The ⊝ half-button in front of the "?" (D262). It TOGGLES: a click
        /// turns the tab's cards off, closing any card now showing; the next
        /// click turns them back on. The choice persists, so the tab opens the
        /// way it was last left.
        /// </summary>
        private void HelpCardsButton_Click(object sender, RoutedEventArgs e)
            => ToggleHelpCards();

        /// <summary>Turns this tab's help cards off or on: the ⊝ button's click, and Z over it (D603).</summary>
        public void ToggleHelpCards()
        {
            HelpCardsHidden = !HelpCardsHidden;
            Services.Settings.HelpCardVisibility.SetHiddenFor(HelpCardSettingKey, HelpCardsHidden);
            ApplyHelpCardsButtonState();
            if (HelpCardsHidden) Help.HelpCard.CloseCardsFor(this);

            TraceLogger.LogInspectorEvent("HelpCard",
                $"{HelpCardSettingKey}: help cards {(HelpCardsHidden ? "hidden" : "shown")}");
        }

        /// <summary>
        /// Puts the state on the ⊝ button: the tooltip names what a CLICK
        /// would do (the DialogLite chrome's pair of words), and the glyph
        /// carries the state the D123 way — LightTeal while the cards show,
        /// white once they are hidden.
        /// </summary>
        private void ApplyHelpCardsButtonState()
        {
            HelpCardsButton.ToolTip = HelpCardsHidden
                ? DialogLiteWindow.EnableHelpCardsTooltip
                : DialogLiteWindow.DisableHelpCardsTooltip;
            HelpCardsButton.Foreground = HelpCardsHidden
                ? Brushes.White
                : (TryFindResource("LightTeal") as Brush ?? Brushes.White);
        }

        private void HelpButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button) return;

            // Capture the control images now, while the toolbar is fully visible and nothing
            // (menu popup or help window) is covering it. Cached, so this is a no-op after the
            // first time unless an image file was deleted.
            RenderNoteLaneControlImages();

            var menu = new ContextMenu
            {
                PlacementTarget = button,
                Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom
            };

            menu.Items.Add(BuildHelpMenuItem("Piano roll controls", "note-lane-controls"));
            menu.Items.Add(BuildHelpMenuItem("The piano roll and its note lanes", "piano-roll"));
            menu.Items.Add(BuildHelpMenuItem("Function lanes (tempo, velocity, aftertouch, …)", "function-lanes"));

            menu.IsOpen = true;
        }

        private MenuItem BuildHelpMenuItem(string header, string topicKey)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, __) => ShowHelpTopic(topicKey);
            return item;
        }

        // Opens (or reuses) the shared help window on the given topic. Closing the previously
        // open help window first keeps a single help surface, matching the old single-page behavior.
        private void ShowHelpTopic(string topicKey)
        {
            try
            {
                if (_helpWindow != null && _helpWindow.IsLoaded)
                    _helpWindow.Close();

                _helpWindow = Zylafaun.Views.Help.HelpService.Show(topicKey, Window.GetWindow(this));
                IsHelpOpen = true;
                _helpWindow.Closed += (_, __) => { _helpWindow = null; IsHelpOpen = false; };
            }
            catch { }
        }

        // Renders each toolbar control to a PNG under Help/Content/images/note-lane so the
        // note-lane-controls help page can show each control as the heading of its item.
        // Images are cached: an existing PNG is reused unless deleted. The toolbar strip's
        // background is painted behind each control so transparent areas read correctly.
        private void RenderNoteLaneControlImages()
        {
            var baseDir = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Help", "Content", "images", "note-lane");

            // Maps the help-image key (matching the markdown reference) to the named control.
            var controls = new (string Key, FrameworkElement? Element)[]
            {
                ("help", HelpButton),
                ("mode-selector", ModeSelector),
                ("name-box", LoadedItemNameBox),
                ("save", SaveButton),
                ("clear", ClearButton),
                ("keypad", KeyPadToggle),
                ("snap", SnapToggle),
                ("snap-to", SnapToDisplayGlyph),
                ("pitch-focus", PitchFocusToggle),
                ("channel-set", ChannelSetSelector),
                ("channel-view-sets", ChannelViewSetsButton),
                ("time-signature", TimeSignatureDisplay),
                ("bar-lines", BarLinesToggle),
                ("beat-lines", BeatLinesToggle),
                ("beat-line-level", BeatLineDisplayButton),
                ("link-to-tree", LinkToTreeToggle),
                ("hover-note-info", HoverNoteInfoToggle),
                ("cursor-chord", CursorChordToggle),
            };

            // Capture each control from the screen (matches exactly what the user sees, for every
            // control type). The toolbar must be visible and unobscured at this moment.
            foreach (var (key, element) in controls)
            {
                if (element == null) continue;
                var path = System.IO.Path.Combine(baseDir, key + ".png");
                Zylafaun.Services.Help.ControlImageRenderer.CaptureOnScreen(element, path);
            }
        }

        private void PitchFocusToggle_Checked(object sender, RoutedEventArgs e)
        {
            ApplyPitchFocus();
        }

        private void PitchFocusToggle_Unchecked(object sender, RoutedEventArgs e)
        {
            RemovePitchFocus();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;

            // D478 (his ruling 2026-11-09): the button saves what the roll shows. In
            // Composition and Performance mode that is the composition, saved as File ▸
            // Save does (Shift: Save As).
            if (VM?.IsAssetMode != true)
            {
                GetOwningMainWindow()?.SaveCompositionFromPianoRoll(saveAs: shift);
                return;
            }

            // If the Diatonic Modal Monophony Studio has pending structural edits (a Navigator delete
            // or regeneration), this Save commits those through the studio's pipeline —
            // that's what the red highlight is signalling. Otherwise fall back to the
            // normal piano-roll workspace save.
            if (GetOwningMainWindow()?.TrySaveStudioStructuralChanges() == true)
                return;

            // D496 (2026-11-13): Click and Shift+Click alike save the asset, asking first when
            // the Name box no longer holds the name it was saved under (the silent Shift+Click
            // rename is withdrawn).
            SaveAssetAsking();
        }

        /// <summary>
        /// Saves the asset in the workspace under the name in the Name box. Ruling D496: when
        /// that name is not the one the asset was loaded or last saved under, it asks first —
        /// save a NEW asset under the typed name (the old one stays as it was), RENAME the old
        /// asset to the typed name (the old name is gone), or Cancel (nothing is saved, the box
        /// keeps the typed name). An asset of the typed name already in the library is replaced
        /// only after a second question. True when the asset was saved.
        /// </summary>
        private bool SaveAssetAsking()
        {
            if (VM == null) return false;
            string typed = (VM.LoadedItemName ?? string.Empty).Trim();
            string? saved = VM.SavedAssetName;
            var window = Window.GetWindow(this);

            bool rename = false;
            if (Services.Editing.SaveNameChange.MustAsk(typed, saved))
            {
                int choice = MessageBoxLite.ShowChoices(
                    Services.Editing.SaveNameChange.Question(saved!, typed, "asset"),
                    "Save", window,
                    Services.Editing.SaveNameChange.Choices(saved!, typed, "asset"));
                if (choice < 0) return false;
                rename = choice == Services.Editing.SaveNameChange.Rename;
            }

            bool replacesAnother = typed.Length > 0
                && !string.Equals(typed, saved?.Trim(), StringComparison.OrdinalIgnoreCase)
                && Services.MelodyAssetManager.Instance.HasAssetNamed(typed);
            if (replacesAnother
                && MessageBoxLite.ShowChoices(
                       Services.Editing.SaveNameChange.ReplaceQuestion(typed, "asset"),
                       "Save", window,
                       new[] { Services.Editing.SaveNameChange.ReplaceChoice(typed) },
                       mode: MessageBoxLiteMode.DeletionWarning) != 0)
            {
                return false;
            }

            return VM.SaveCurrentAsset(renameInPlace: rename);
        }

        /// <summary>
        /// Tells the roll whether the Diatonic Modal Monophony Studio holds structural edits
        /// (a Navigator delete or regeneration) not yet saved. Called by MainWindow. Under
        /// D478 this is one source of the Save button's light, counted on the asset's side;
        /// the light itself is <see cref="PianoRollViewModel.SaveLightLit"/>.
        /// </summary>
        public void SetStudioEditsUnsaved(bool dirty)
        {
            if (VM != null) VM.StudioHoldsUnsavedEdits = dirty;
        }

        /// <summary>
        /// Follows <see cref="PianoRollViewModel.SaveLightLit"/> (D478). D506 (his order
        /// 2026-11-15): with unsaved changes the Save button can be pressed and its disk icon
        /// is drawn in the house highlight colour (<c>ZySplitBorderHighlight</c>); with none it
        /// cannot be pressed and is dimmed to 40 percent, as an unusable menu item is (D505).
        /// The red edge of D478 is gone.
        /// </summary>
        private void ApplySaveLight(bool lit)
        {
            if (SaveButton == null)
                return;

            SaveButton.IsEnabled = lit;
            SaveButton.Opacity = lit ? 1.0 : 0.4;
            SaveButton.Foreground = lit
                ? (TryFindResource("ZySplitBorderHighlight") as Brush
                   ?? new SolidColorBrush(Color.FromRgb(0x02, 0xD1, 0xD4)))
                : Brushes.White;
        }

        private DispatcherTimer? _saveLightTimer;

        /// <summary>
        /// D478: an asset's notes announce no change of their own, so while the roll shows an
        /// asset its unsaved state is re-read a few times a second (a fingerprint of at most
        /// eight bars of events). Composition changes announce themselves and need no timer.
        /// </summary>
        private void StartSaveLightTimer()
        {
            if (_saveLightTimer == null)
            {
                _saveLightTimer = new DispatcherTimer(DispatcherPriority.Background)
                {
                    Interval = System.TimeSpan.FromMilliseconds(400)
                };
                _saveLightTimer.Tick += (_, __) =>
                {
                    if (VM?.IsAssetMode == true) VM.RefreshSaveLight();
                    // D500: in every mode, so the transport stands with the roll from the
                    // start and its buttons go live or dead as notes come and go.
                    RefreshAssetTransportIfNotesCameOrWent();
                };
            }
            _assetHadPlayableNotes = null;
            _rollHadBarLines = null;
            _saveLightTimer.Start();
        }

        private bool? _assetHadPlayableNotes;

        /// <summary>
        /// D119 repair (his report 2026-11-13, "the transport control isn't showing up in the
        /// asset mode"): the transport shows whenever the roll holds notes, but in Asset mode the
        /// notes written by the keypad (a rest retyped into a note, an inserted note, a committed
        /// chord), by a paste or by an undo announce nothing, so the transport was asked again
        /// only at the next lane rebuild — a new asset filled from the keypad never showed it.
        /// The same few-times-a-second reading that keeps the Save light asks again the moment
        /// the asset gains its first note or loses its last.
        /// </summary>
        private void RefreshAssetTransportIfNotesCameOrWent()
        {
            bool hasNotes = HasAnyPlayableNotes();
            // D540: the transport and the Chord at the Cursor window come with the bar lines and
            // go with them (a piece opened or closed, an asset begun or left).
            bool hasBarLines = RollShowsBarLines();
            if (_assetHadPlayableNotes == hasNotes && _rollHadBarLines == hasBarLines) return;
            bool barLinesCameOrWent = _rollHadBarLines != hasBarLines;
            _assetHadPlayableNotes = hasNotes;
            _rollHadBarLines = hasBarLines;
            EnsureTransportDialogVisibility(hasNotes);
            if (barLinesCameOrWent) SyncCursorChordWindowToBarLines();
            RaiseTransportAvailabilityFromVisibility();
        }

        private bool? _rollHadBarLines;

        private void StopSaveLightTimer() => _saveLightTimer?.Stop();

        // Transport handlers (now invoked from TransportDialogLite via public Transport_* wrappers)
        internal void Transport_RewindToStart() { SeekToTicks(0); TimelineScrollViewer?.ScrollToHorizontalOffset(0); }
        internal void Transport_RewindPrevious()
        {
            bool prevRest = ShouldAdvanceToNextRest();
            TraceLogger.LogInspectorEvent("Transport",
                $"RewindPrevious: prevRest={prevRest} assetMode={IsWorkspaceTimelineActive} " +
                $"assetGregorian={VM?.IsActiveAssetGregorian} compGregorian={_composition?.IsGregorianStyle}");
            if (prevRest)
            {
                RewindToPreviousRest();
                return;
            }

            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0) return;
            SeekToTicks(Services.Editing.MeasureSteps.Move(measures, _playheadXTicks, -TransportStepMeasures));
        }

        /// <summary>
        /// D617 (his order 2026-12-31): how many measures the transport's ⏪ and ⏩ move the
        /// cursor. (They moved it back four and forward one, whatever their tooltips said.)
        /// </summary>
        internal const int TransportStepMeasures = 8;

        internal void Transport_AdvanceNext()
        {
            bool nextRest = ShouldAdvanceToNextRest();
            TraceLogger.LogInspectorEvent("Transport",
                $"AdvanceNext: nextRest={nextRest} assetMode={IsWorkspaceTimelineActive} " +
                $"assetGregorian={VM?.IsActiveAssetGregorian} compGregorian={_composition?.IsGregorianStyle}");
            if (nextRest)
            {
                AdvanceToNextRest();
                return;
            }

            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0) return;
            SeekToTicks(Services.Editing.MeasureSteps.Move(measures, _playheadXTicks, TransportStepMeasures));
        }
        internal void Transport_AdvanceToEnd() { SeekToTicks(GetActiveTimelineEnd()); }

        // --- Chant-aware "advance" semantics --------------------------------
        //
        // For Gregorian content (and ONLY Gregorian — gated on generator
        // provenance, not channel kind), the ⏩ transport button advances to the
        // NEXT REST instead of stepping a fixed span of bars, and its tooltip
        // relabels to match. Provenance: asset mode → the loaded asset's generator
        // recipe (PianoRollViewModel.IsActiveAssetGregorian); composition mode →
        // Composition.IsGregorianStyle (stamped at generation, round-tripped on save).
        //
        // Asset mode is single-channel, so a confirmed Gregorian always uses
        // next-rest. In composition mode the metric/a-metric layering refines:
        // a focused lane decides (a-metric → next-rest, metric → bars); with no
        // focused lane, a pure a-metric display (no metric channels) uses
        // next-rest, while one layered with metric channels falls back to bars.
        // (Layering isn't built yet, so today this is effectively next-rest.)
        // Non-Gregorian content always keeps the standard bar-stepping behavior.

        private static bool IsAmetricSurfaceKind(ChannelKind? kind)
            => kind is ChannelKind.AmetricPitchSurface or ChannelKind.AmetricIndefPitchSurface;

        private static bool IsMetricSurfaceKind(ChannelKind? kind)
            => kind is ChannelKind.MetricPitchSurface or ChannelKind.MetricIndefPitchSurface;

        private bool LaneIsAmetric(NoteChannelLane lane)
        {
            if (_composition == null || lane.ChannelIndices == null) return false;
            foreach (var ch in lane.ChannelIndices)
                if (IsAmetricSurfaceKind(_composition.GetChannelMetadata(ch)?.ChannelKind))
                    return true;
            return false;
        }

        private bool ShouldAdvanceToNextRest()
        {
            try
            {
                // Asset mode: single-channel workspace, so provenance alone decides — a
                // Gregorian advances to the next rest. (The metric/a-metric distinction
                // only governs layering, which isn't built yet.)
                if (IsWorkspaceTimelineActive)
                    return VM?.IsActiveAssetGregorian == true;

                // Composition mode: gate on the composition's Gregorian provenance.
                if (_composition?.IsGregorianStyle != true || DeepHost == null) return false;

                var lanes = FindVisualChildren<NoteChannelLane>(DeepHost)
                    .Where(l => l.IsVisible)
                    .ToList();
                // Confirmed Gregorian with no resolvable lanes → next rest.
                if (lanes.Count == 0) return true;

                bool anyMetric = false;
                NoteChannelLane? focusedLane = null;
                foreach (var lane in lanes)
                {
                    if (lane.IsKeyboardFocusWithin) focusedLane = lane;
                    foreach (var ch in lane.ChannelIndices ?? (IReadOnlyList<int>)System.Array.Empty<int>())
                    {
                        if (IsMetricSurfaceKind(_composition.GetChannelMetadata(ch)?.ChannelKind))
                            anyMetric = true;
                    }
                }

                // A focused lane decides directly (a-metric → next-rest, metric → bars).
                if (focusedLane != null) return LaneIsAmetric(focusedLane);

                // No focus: pure a-metric chant → next-rest; layered w/ metric → bars.
                return !anyMetric;
            }
            catch { return false; }
        }

        /// <summary>Channels whose rests the next-rest jump scans, or null to scan all.</summary>
        private HashSet<int>? ResolveRestScanChannels()
        {
            if (IsWorkspaceTimelineActive || _composition == null || DeepHost == null)
                return null;

            var lanes = FindVisualChildren<NoteChannelLane>(DeepHost)
                .Where(l => l.IsVisible)
                .ToList();
            var focusedLane = lanes.FirstOrDefault(l => l.IsKeyboardFocusWithin);

            IEnumerable<NoteChannelLane> source =
                focusedLane != null && LaneIsAmetric(focusedLane)
                    ? new[] { focusedLane }
                    : lanes;

            var channels = new HashSet<int>();
            foreach (var lane in source)
                foreach (var ch in lane.ChannelIndices ?? (IReadOnlyList<int>)System.Array.Empty<int>())
                    if (IsAmetricSurfaceKind(_composition.GetChannelMetadata(ch)?.ChannelKind))
                        channels.Add(ch);

            return channels.Count > 0 ? channels : null;
        }

        private void AdvanceToNextRest()
        {
            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0) return;

            var scanChannels = ResolveRestScanChannels();
            double current = _playheadXTicks;
            const double epsilon = 1.0;
            long? next = null;

            foreach (var measure in measures)
            {
                foreach (var ev in measure.GetAllEvents())
                {
                    if (ev is not (ZyRest or ZyAMRest)) continue;
                    if (scanChannels != null && !scanChannels.Contains(ev.Channel)) continue;

                    long start = unchecked((long)ev.AbsoluteStartTime);
                    if (start > current + epsilon && (next == null || start < next.Value))
                        next = start;
                }
            }

            // No further rest: advance to the timeline end rather than parking the
            // playhead, matching the "advance" intent of the button. Center the rest
            // in the viewport (right-justifying when the score runs out near the end).
            SeekToTicks(next ?? GetActiveTimelineEnd(), centerInViewport: true);
        }

        private void RewindToPreviousRest()
        {
            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0) return;

            var scanChannels = ResolveRestScanChannels();
            double current = _playheadXTicks;
            const double epsilon = 1.0;
            long? prev = null;

            foreach (var measure in measures)
            {
                foreach (var ev in measure.GetAllEvents())
                {
                    if (ev is not (ZyRest or ZyAMRest)) continue;
                    if (scanChannels != null && !scanChannels.Contains(ev.Channel)) continue;

                    long start = unchecked((long)ev.AbsoluteStartTime);
                    if (start < current - epsilon && (prev == null || start > prev.Value))
                        prev = start;
                }
            }

            // No earlier rest: rewind to the start. Center the rest in the viewport
            // (left-justifying — clamped to 0 — when the score runs out near the start).
            SeekToTicks(prev ?? 0, centerInViewport: true);
        }

        /// <summary>
        /// Tooltip for the transport's ⏩ button, reflecting the current
        /// chant-aware advance mode. Queried by the transport dialog on hover.
        /// </summary>
        public string GetAdvanceNextTooltip()
            => ShouldAdvanceToNextRest()
                ? "Advance to next rest"
                : $"Forward {TransportStepMeasures} measures";

        /// <summary>
        /// Tooltip for the transport's ⏪ button, reflecting the current
        /// chant-aware rewind mode. Queried by the transport dialog on hover.
        /// </summary>
        public string GetRewindPreviousTooltip()
            => ShouldAdvanceToNextRest()
                ? "Rewind to previous rest"
                : $"Back {TransportStepMeasures} measures";

        internal void Transport_ToggleRunStopChecked() { if (!_suppressToggle) ToggleRunStop_Click(this, new RoutedEventArgs()); }
        internal void Transport_ToggleRunStopUnchecked() { if (!_suppressToggle) ToggleRunStop_Click(this, new RoutedEventArgs()); }

        private void ToggleRunStop_Click(object sender, RoutedEventArgs e)
        {
            // A take still waiting for its first note (D329) is not running yet; the
            // same press that would stop a running take cancels a waiting one.
            if (_awaitingFirstNote) { CancelAwaitingFirstNote(); return; }
            if (_isRunning) StopPlayback(); else StartPlayback();
        }

        /// <param name="manual">
        /// True for a genuine USER scrub (transport buttons, clicking a note in the
        /// roll): raises <see cref="PlayheadManuallyMoved"/> so listeners clear the
        /// stale Word-editor / tree selection. False for PROGRAMMATIC navigation
        /// (e.g. clicking a node in the navigator to show where it sounds): the
        /// cursor moves but the selection the caller just made is preserved. This
        /// replaces the old cross-object <c>_suppressManualCursorClear</c> flag —
        /// the caller declares intent instead of suppressing a side effect.
        /// </param>
        internal void SeekToTicks(double targetTicks, bool silenceNotes = true, bool centerInViewport = false, bool manual = true)
        {
            CommitPlaybackScroll();
            PositionPlayheadByTicks(targetTicks);
            if (centerInViewport)
                CenterPlayheadInViewport();
            else
                EnsurePlayheadVisible();

            if (silenceNotes)
                SfPlayer?.AllNotesOff();

            // Manual cursor move: clear stale Word-editor and tree selections.
            // Fires for transport buttons (Rewind, Advance, Step, Home, End) and
            // user note clicks. Programmatic navigation passes manual:false so it
            // does NOT wipe the selection it just made. Playback's own cursor
            // advancement does NOT come through here.
            if (manual)
            {
                PlayheadManuallyMoved?.Invoke(this, EventArgs.Empty);
                RetargetEventDialogsToCursor();
            }

            if (_isRunning)
            {
                _playStartTicks = _playheadXTicks;
                _playWatch?.Restart();
                BuildPlaybackSequence();
                _lastPlaybackHighlightedDsn = null;
                BuildPlaybackWordSlots();
                _nextNoteOnIndex = _playbackNotes.FindIndex(n => n.Start >= (long)_playStartTicks);
                if (_nextNoteOnIndex < 0) _nextNoteOnIndex = _playbackNotes.Count;
                _activeNotes.Clear();
                _currentTicks = _playStartTicks;
                StartNoteScheduler();
            }
        }

        private void MarkerLaneCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // In timeline pixels: the lane's canvas stands its margin right of the timeline's
            // origin (2026-11-12; the playhead and a Ctrl+click mark landed that much left of
            // the pointer).
            double ticks = PixelsToTicks(System.Math.Max(0, MarkerLaneContentX(e)));
            // D480 third amendment: a press on an end of the EditSpan takes hold of it;
            // it then drags left and right. The playhead stays where it is.
            if (TryBeginEditSpanDrag(e))
            {
                e.Handled = true;
                return;
            }
            // D480 first amendment: Ctrl+click on the cursor lane marks an end of the
            // EditSpan (was Shift+click); the playhead stays where it is.
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                MarkEditSpanEndAt(ticks);
                e.Handled = true;
                return;
            }
            SfPlayer?.AllNotesOff();
            PositionPlayheadByTicks(ticks);
            EnsurePlayheadVisible();
            // Manual cursor move: clear stale selections.
            PlayheadManuallyMoved?.Invoke(this, EventArgs.Empty);
            RetargetEventDialogsToCursor();
            // A click on empty marker-lane area (a triangle would have handled its own click) also
            // deselects any selected marker.
            if (_selectedMarker != null)
            {
                SetSelectedMarker(null);
            }
            e.Handled = true;
        }

        private void PlayheadHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            BeginCursorDrag();
            _dragStart = e.GetPosition(MarkerLaneCanvas);
            PlayheadHandle.CaptureMouse();
            e.Handled = true;
        }

        private void PlayheadHandle_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDraggingPlayhead) return;

            var pos = e.GetPosition(MarkerLaneCanvas);
            double dx = pos.X - _dragStart.X;
            double currentContentX = TicksToPixels(_playheadXTicks);
            double newContentX = System.Math.Max(0, currentContentX + dx);
            MoveDraggedCursor(newContentX, PixelsToTicks(newContentX));
            _dragStart = pos;
            e.Handled = true;
        }

        private void PlayheadHandle_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDraggingPlayhead)
            {
                PlayheadHandle.ReleaseMouseCapture();
                EndCursorDrag();
                e.Handled = true;
            }
        }

        // The mouse taken away in mid-drag (another window came to the front) ends the drag as
        // the Notation's grab does; without this its notes would go on sounding.
        private void PlayheadHandle_LostMouseCapture(object sender, MouseEventArgs e) => EndCursorDrag();

        /// <summary>
        /// The cursor drag's press, shared by the handle above and the Notation's grab (D419
        /// third amendment, his words 2026-11-25: "Want the behavior of that cursor to match
        /// across the two windows as closely as possible"): the scrub's notes are forgotten,
        /// the status line kept for the release, and listeners told so they can blank UI
        /// surfaces (e.g., the navigator tree's selection) until release.
        /// </summary>
        internal void BeginCursorDrag()
        {
            _isDraggingPlayhead = true;
            EndScrubSound();
            _scrubHeldNotes.Clear();
            _scrubJoinedNotes = null;
            _statusBeforeScrub = VM?.StatusText;
            PlayheadDragStarted?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// The Notation's grab moved the cursor to a chronon (D419 third amendment): the same
        /// step as a move of the handle, the notes crossed sounding; the roll then scrolls to
        /// keep its cursor in view, as a seek does, since the hand is not on the roll.
        /// </summary>
        internal void DragCursorTo(double chronon)
        {
            if (!_isDraggingPlayhead) return;
            double ticks = System.Math.Max(0, chronon);
            MoveDraggedCursor(TicksToPixels(ticks), ticks);
            EnsurePlayheadVisible();
        }

        /// <summary>The cursor drag's release, shared by the handle and the Notation's grab.</summary>
        internal void EndCursorDrag()
        {
            if (!_isDraggingPlayhead) return;
            _isDraggingPlayhead = false;
            EndScrubSound();
            SfPlayer?.AllNotesOff();
            _scrubHeldNotes.Clear();
            _scrubJoinedNotes = null;
            if (VM != null)
                VM.StatusText = string.IsNullOrWhiteSpace(_statusBeforeScrub) ? "Ready" : _statusBeforeScrub;
            _statusBeforeScrub = null;
            PositionPlayheadByTicks(_playheadXTicks);
            // Drag released: notify listeners so they can restore surfaces
            // and reflect the new playhead position.
            PlayheadDragReleased?.Invoke(this, EventArgs.Empty);
        }

        // One step of the cursor drag: the playhead drawn at the content X, the position
        // published, the notes crossed since the last step sounded.
        private void MoveDraggedCursor(double newContentX, double newTicks)
        {
            double previousTicks = _playheadXTicks;
            UpdatePlayheadVisualsAtContentX(newContentX);
            _playheadXTicks = newTicks;
            UpdateMeasureBeatDisplay(_playheadXTicks);
            // Publish the moving cursor DURING the drag (user order 2026-07-27):
            // the annotation lane's tension readout follows CursorChronon and must
            // show each onset's value as the cursor crosses it — before this,
            // the value was published only on release (PositionPlayheadByTicks).
            if (VM != null) VM.CursorChronon = (ulong)System.Math.Max(0, _playheadXTicks);
            // The open Event Properties dialog follows the cursor: each event the
            // cursor enters in the dialog's channel repopulates the dialog live
            // during the drag, not only on release.
            RetargetEventDialogsToCursor();
            AuditionNotesInRange(previousTicks, _playheadXTicks);
            DeepHost?.SetCursorQuarters(PlayheadToQuarters());
        }

        /// <summary>
        /// Tells every note lane to re-point its open Event Properties dialog at the
        /// event now under the cursor (in the dialog's own channel). A lane with no
        /// open dialog does nothing. Called only on MANUAL cursor moves — the drag
        /// scrub, the marker-lane click, and transport seeks — never from playback's
        /// own cursor advancement.
        /// </summary>
        private void RetargetEventDialogsToCursor()
        {
            ulong cursorChronon = (ulong)System.Math.Max(0, _playheadXTicks);
            foreach (var lane in FindVisualChildren<NoteChannelLane>(this))
                lane.RetargetEventDialogToCursor(cursorChronon);
        }

        private void AuditionNotesInRange(double startTicks, double endTicks)
        {
            // With no sound to be had the drag still follows the notes, so the status line
            // names them (and a test with no sound can see the drag reach them).

            // The notes the cursor crosses sound whatever staves are shown (his report
            // 2026-12-15: "Dragging the piano roll cursor no longer plays notes"). The drag
            // used to stop here unless ONE channel could be named: with no note selected it
            // found the channel set's every channel, the annotation channel among them, and
            // sounded nothing. The one staff in hand now chooses only what the status line
            // names: its note when there is one such staff, otherwise every note sounding.
            var activeChannels = ResolveActiveDisplayChannels();
            if (!IsWorkspaceTimelineActive && _composition != null)
                activeChannels = activeChannels
                    .Where(ch => _composition.GetChannelMetadata(ch) is { } md && Services.Midi.StaffMidiNumbers.IsVoice(md))
                    .ToList();
            // In asset mode with no explicit channel selection, channel 0 is the one staff.
            if (activeChannels.Count == 0 && IsWorkspaceTimelineActive)
                activeChannels = [0];
            int? displayChannel = activeChannels.Count == 1 ? activeChannels[0] : null;

            // D543: the drag is measured against the notes with every chain of tied notes
            // joined into one, so a tied note is attacked once and released once; the
            // cursor crossing the place where two tied parts meet sounds nothing. The
            // joined list is made once per drag (the press and the release discard it):
            // joining sorts every note of the piece, too much to repeat at each move.
            if (_scrubJoinedNotes == null)
            {
                IEnumerable<ZyNote> sourceNotes;
                if (IsWorkspaceTimelineActive && VM?.InputWorkspace != null)
                {
                    // ISS-159: sounding, so a scrub over a chord sounds its tones here too.
                    sourceNotes = VM.InputWorkspace.GetSoundingNotes();
                }
                else if (_composition != null)
                {
                    // ISS-159: SoundingNotes so a scrub over a chord sounds its tones.
                    sourceNotes = _composition.Measures.SelectMany(m => m.GetAllEvents()).SoundingNotes();
                }
                else
                {
                    return;
                }
                _scrubJoinedNotes = CursorDragAudition.JoinTiedNotes(sourceNotes);
                _scrubSound = NewAuditionSound();
            }

            // The steps name each note by its own channel; the staff's sounding channel
            // (D281 fourth amendment) is found by the drag's sound. A staff with no MIDI
            // number sounds nothing, and its status line still follows.
            var steps = CursorDragAudition.StepsCrossed(_scrubJoinedNotes, startTicks, endTicks, _scrubHeldNotes);
            _scrubSound?.MoveWheelsTo((long)endTicks);
            foreach (var step in steps)
            {
                if (step.IsAttack)
                {
                    _scrubSound?.Strike(step.Channel, step.Pitch, step.Velocity, step.Start);

                    if (step.Channel == displayChannel && VM != null)
                    {
                        _lastSelectedScrubChannel = step.Channel;
                        VM.StatusText = $"Scrub: {FormatDisplayNoteName(step.Pitch)}";
                    }
                }
                else
                {
                    _scrubSound?.Release(step.Channel, step.Pitch, step.Start);

                    if (step.Channel == displayChannel && VM != null)
                    {
                        var fallback = FindHeldNoteForChannel(step.Channel);
                        VM.StatusText = fallback.HasValue
                            ? $"Scrub: {FormatDisplayNoteName(fallback.Value.Pitch)}"
                            : (string.IsNullOrWhiteSpace(_statusBeforeScrub) ? "Ready" : _statusBeforeScrub);
                    }
                }
            }

            // No one staff in hand: the status line names every note sounding, low to high.
            if (displayChannel == null && steps.Count > 0 && VM != null)
                VM.StatusText = _scrubHeldNotes.Count > 0
                    ? "Scrub: " + string.Join(" ", _scrubHeldNotes.Select(n => n.Pitch).Distinct().OrderBy(p => p).Select(FormatDisplayNoteName))
                    : (string.IsNullOrWhiteSpace(_statusBeforeScrub) ? "Ready" : _statusBeforeScrub);
        }

        /// <summary>
        /// What sounds one drag of the cursor or one voicing: the outputs playback would use
        /// now, sent what playback sends them (D585 first and second amendments).
        /// </summary>
        private Services.Playback.AuditionSound NewAuditionSound()
            => Services.Playback.AuditionSound.OnOutputsInEffect(
                _composition, IsWorkspaceTimelineActive ? null : _composition, SfPlayer);

        /// <summary>Ends whatever the cursor's drag has sounding.</summary>
        private void EndScrubSound()
        {
            _scrubSound?.Silence();
            _scrubSound = null;
        }

        /// <summary>The outputs the drag under way sounds on; null between drags. For tests.</summary>
        internal IReadOnlyCollection<Services.Playback.IPlaybackNoteSink>? CursorDragSinks => _scrubSound?.Sinks;

        private List<int> ResolveActiveDisplayChannels()

        {
            var channels = new HashSet<int>();

            // The channels as they stand in the composition (or the asset): no longer
            // held within 0 to 15, which named the wrong channel for every staff past
            // the sixteenth (D281 fourth amendment).
            if (VM?.SelectedNote != null)
            {
                channels.Add(VM.SelectedNote.Channel);
            }
            else if (_composition?.CurrentSelection is ZyNote selected)
            {
                channels.Add(selected.Channel);
            }
            else if (_lastSelectedScrubChannel.HasValue)
            {
                channels.Add(_lastSelectedScrubChannel.Value);
            }

            if (channels.Count == 0 && VM?.SelectedChannelIndices != null)
            {
                foreach (var ch in VM.SelectedChannelIndices)
                    channels.Add(ch);
            }

            return channels.OrderBy(c => c).ToList();
        }

        private (int Pitch, long Start)? FindHeldNoteForChannel(int channel)
        {
            foreach (var n in _scrubHeldNotes.OrderByDescending(n => n.Start))
            {
                if (n.Channel == channel)
                    return (n.Pitch, n.Start);
            }

            return null;
        }

        private string FormatDisplayNoteName(int midiPitch)
        {
            // Future-proof: read composition key context when available.
            // Current fallback keeps unicode accidental naming from MIDI class.
            var note = new ZyNote { MidiNoteNum = midiPitch };
            return note.GetNoteNameUnicode();
        }

        private void TimelineScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (e.HorizontalChange != 0)
            {
                SyncMarkerLaneToTimelineHorizontal();
                PositionPlayheadByTicks(_playheadXTicks);
            }
            if (e.VerticalChange != 0)
            {
                PianoKeysScrollViewer?.ScrollToVerticalOffset(TimelineScrollViewer.VerticalOffset);
            }
            if (e.ViewportWidthChange != 0) RefitDefaultZoomToWidth();   // D617
            if (e.ViewportHeightChange != 0)
            {
                UpdateCursorLineHeight();
                FitEmptyRollRows();
            }
        }

        /// <summary>Below the empty roll's rows: the note lane's 16-pixel footer bar and the 6 pixels under its frame.</summary>
        private const double EmptyRollBelowRowsPx = 16.0 + 6.0;

        /// <summary>
        /// D420: with no piece and no asset the roll shows its 88 pitch rows filling the
        /// window — the rows take the height that fits all 88 into the height the lanes
        /// stand in, refitted when the window changes height (never below the smallest
        /// row height, past which the rows scroll). This height is not saved as the row
        /// height a piece opens with. Returns false when the roll is not empty or not yet
        /// laid out.
        /// </summary>
        private bool FitEmptyRollRows()
        {
            if (PitchFocusSource != null || DeepHost == null || TimelineScrollViewer == null) return false;
            double viewport = TimelineScrollViewer.ViewportHeight;
            if (viewport <= 0) viewport = TimelineScrollViewer.ActualHeight;
            if (viewport <= 0) return false;
            double rowsHeight = viewport - ChannelSetHost.LaneFrameTopMargin - EmptyRollBelowRowsPx - 0.5;
            ApplyNoteLaneVerticalScale(rowsHeight / TotalMidiNotes / NoteHeight);
            return true;
        }

        private void BuildPlaybackSequence()
        {
            _playbackNotes.Clear();

            IEnumerable<ZyNote> sourceNotes;
            if (IsWorkspaceTimelineActive && VM?.InputWorkspace != null)
            {
                // ISS-159 second face: this branch runs FIRST, so in the workspace
                // timeline the composition-side expansion below never gathers — a chord
                // committed in the workspace rendered and moved but PLAYED SILENCE
                // (his report 2026-08-15). Sounding notes here too.
                sourceNotes = VM.InputWorkspace.GetSoundingNotes();
            }
            else if (_composition != null)
            {
                // ISS-159: SoundingNotes, so a committed chord plays every tone it holds.
                // The chord's notes arrive stamped with the chord's own start and length;
                // they are clones and go no further than this sequence.
                sourceNotes = _composition.Measures.SelectMany(m => m.GetAllEvents()).SoundingNotes();
                // Channel solo (D183): with one or more channels soloed in the
                // Velocity Lane's bar, only those channels sound. With none soloed —
                // the ordinary condition — this returns the notes untouched.
                sourceNotes = Services.Playback.ScheduledPlaybackService.ApplyChannelSolo(
                    sourceNotes, _composition.SoloedChannelIndices());
            }
            else
            {
                return;
            }

            // Merge tied segments so tied notes produce a single sustained NoteOn/NoteOff
            var mergedNotes = Services.Playback.ScheduledPlaybackService.MergeTiedSegments(sourceNotes);

            // Every staff of a composition sounds on its own MIDI number, 1 to 48
            // (D281 fourth and seventh amendments): the note carries the staff's
            // SOUNDING CHANNEL (number less one), which the soundfont engine uses as
            // its own channel and the MIDI output spreads across three ports. A staff
            // that has no number (more staves than numbers) does not sound; the
            // Inspector log names it. An asset's workspace holds channels 0 to 15 and
            // has no staves, so there the note's own channel stands, as before.
            IReadOnlyDictionary<int, int>? soundingChannels = null;
            bool workspace = IsWorkspaceTimelineActive && VM?.InputWorkspace != null;
            if (!workspace && _composition != null)
            {
                soundingChannels = Services.Midi.StaffMidiNumbers.SoundingChannels(_composition);
                var unnumbered = Services.Midi.StaffMidiNumbers.VoicesWithoutANumber(_composition);
                if (unnumbered.Count > 0)
                    Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                        "Playback",
                        $"{unnumbered.Count} staves have no MIDI number (all {Services.Midi.StaffMidiNumbers.Highest} are in use) and do not sound: "
                        + string.Join(", ", unnumbered.Select(md => md.Name)));
            }

            var instrumentSettings = Services.Midi.MidiInstrumentSettings.Load();
            foreach (var note in mergedNotes)
            {
                if (!note.MetricChronons.HasValue || note.MetricChronons.Value <= 0) continue;

                int soundingChannel;
                if (soundingChannels == null)
                    soundingChannel = System.Math.Clamp(note.Channel, 0, 15);
                else if (!soundingChannels.TryGetValue(note.Channel, out soundingChannel))
                    continue;

                long start = unchecked((long)note.AbsoluteStartTime);
                long end = start + unchecked((long)note.MetricChronons.Value);
                // Velocity is note data (D104): the note's EffectiveVelocity is what sounds.
                int vel = note.EffectiveVelocity;
                _playbackNotes.Add(new PlaybackNote
                {
                    Pitch = note.MidiNoteNum,
                    Channel = soundingChannel,
                    Start = start,
                    End = end,
                    Velocity = System.Math.Clamp(vel, 1, 127),
                    ProgenitorLink = note.ProgenitorLink,
                    // The aftertouch curve is copied out of the note here, on the UI
                    // thread, so the scheduler thread never reads a live model object
                    // (D136). Null for a note carrying no anchors, which is most of them.
                    Curve = Services.Playback.AftertouchCurveSnapshot.FromNote(note, System.Math.Clamp(vel, 1, 127)),
                    // How the note's channel sends its aftertouch over MIDI out (D281 tenth
                    // amendment): its own setting, or its MIDI number's (fifteenth). An asset
                    // workspace's channels have none of their own.
                    Aftertouch = instrumentSettings.AftertouchInForce(
                        workspace ? null : _composition?.GetChannelMetadata(note.Channel), soundingChannel),
                    // The channel's Expression, controller 11, sent over MIDI out at the start
                    // (D281 thirteenth amendment).
                    Expression = (workspace ? null : _composition?.GetChannelMetadata(note.Channel)?.Expression)
                        ?? ChannelMetadata.FullExpression
                });
            }
            _playbackNotes.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.Pitch.CompareTo(b.Pitch));
            _hasAnyNotes = _playbackNotes.Count > 0;
        }

        private void StartPlayback()
        {
            if (_composition == null && !IsWorkspaceTimelineActive)
            {
                if (VM != null) VM.StatusText = "No composition/workspace loaded.";
                return;
            }

            if (SfPlayer?.IsInitialized != true)
            {
                if (VM != null) VM.StatusText = "Playback unavailable: no soundfont initialized.";
                return;
            }

            _scrubSound?.Silence();   // Play pressed in the middle of a drag of the cursor
            StopPhrase();             // or while the Navigator's phrase sounds
            SfPlayer.AllNotesOff();
            SfPlayer.Start();

            // Capture the tempo curve for variable-tempo playback
            _playbackTempoCurve = null;
            _playbackCurveComposition = null;
            _playbackBaseTempo = 120;

            int tempo;
            if (IsWorkspaceTimelineActive)
            {
                tempo = System.Math.Max(1, VM?.AssetTempo ?? 120);
                _playbackBaseTempo = tempo;
                _playbackTempoCurve = DeepHost?.ActiveTempoCurve;
                _playbackCurveComposition = DeepHost?.ShadowComposition;
                // Workspace uses chronon-based timing: 1 quarter = CHRONONS_PER_QUARTER_NOTE chronons
                _msPerTick = 60000.0 / (tempo * (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE);
            }
            else
            {
                tempo = System.Math.Max(1, _composition?.Tempo ?? 120);
                _playbackBaseTempo = tempo;
                // Composition mode reads the tempo curve from the composition
                // itself — the same "tempo" function curve the tempo lane edits
                // and EnsureDefaultTempoCurve seeds (asset mode reads the shadow
                // composition's copy instead). Before this, only asset playback
                // followed the curve; a composed piece always ran at the flat
                // set tempo (user report 2026-07-23).
                var foundation = _composition?.GetFoundationChannel();
                if (foundation != null
                    && _composition!.TryGetFunctionCurve(
                        foundation.ChannelIndex, Composition.TempoCurveName, out var tempoCurve))
                {
                    _playbackTempoCurve = tempoCurve;
                    _playbackCurveComposition = _composition;
                }
                // The playback timeline (PlaybackNote.Start/End, _playheadXTicks, the
                // pixel grid) is in CHRONONS, not MIDI ticks — same as workspace mode.
                // Using TicksPerQuarterNote (480) here scaled a chronon-scale note start
                // to ~511,000 s, so only the first onset ever sounded.
                _msPerTick = 60000.0 / (tempo * (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE);
            }

            BuildPlaybackSequence();
            _lastPlaybackHighlightedDsn = null;
            // Only ensure the chant tree is shown for playback highlighting when
            // the user has opted in via the LinkSelectionToTree toggle.
            if (LinkSelectionToTree
                && _playbackNotes.Any(n => n.ProgenitorLink?.SourceWordId != null))
                GetOwningMainWindow()?.ShowActiveChantTreeForSelection();
            else if (LinkSelectionToTree)
                GetOwningMainWindow()?.ShowByzantineTreeOfRoll(activatePane: false);   // D582
            // Snapshot the active Navigator tree's word leaves AFTER the chant
            // tree has been ensured visible, so the snapshot reflects the tree
            // the user is about to see scroll alongside the cursor.
            BuildPlaybackWordSlots();

            // Replay-from-end: playback stops with the playhead parked AT the end
            // (OnPlayTimerTick → PositionPlayheadByTicks(end)). If the user presses Play
            // again while the playhead is at/past the end, rewind to the start so the
            // piece replays instead of finding no notes ahead of the playhead (which
            // left the transport silent after the first stop).
            long timelineEnd = IsWorkspaceTimelineActive && VM?.InputWorkspace != null
                ? unchecked((long)VM.InputWorkspace.TotalDurationChronons)
                : unchecked((long)(_composition?.TotalDuration ?? 0UL));
            if (timelineEnd > 0 && _playheadXTicks >= timelineEnd)
                PositionPlayheadByTicks(0);

            _playStartTicks = _playheadXTicks;
            _nextNoteOnIndex = _playbackNotes.FindIndex(n => n.Start >= (long)_playStartTicks);
            if (_nextNoteOnIndex < 0) _nextNoteOnIndex = _playbackNotes.Count;
            _activeNotes.Clear();

            if (TimelineScrollViewer != null)
            {
                double viewport = TimelineScrollViewer.ViewportWidth;
                double offset = TimelineScrollViewer.HorizontalOffset;
                double xContent = TicksToPixels(_playheadXTicks);
                double xScreen = xContent - offset;
                double centerScreen = viewport / 2.0;
                if (viewport > 0)
                {
                    if (System.Math.Abs(xScreen - centerScreen) <= AnchorTolerancePx)
                    {
                        _scrollMode = PlaybackScrollMode.LockAtCenter;
                        _playScrollAnchorScreenX = centerScreen;
                    }
                    else if (xScreen < centerScreen)
                    {
                        _scrollMode = PlaybackScrollMode.MoveUntilCenter;
                        _playScrollAnchorScreenX = centerScreen;
                    }
                    else
                    {
                        _scrollMode = PlaybackScrollMode.LockAtAnchor;
                        _playScrollAnchorScreenX = xScreen;
                    }
                }
            }

            _playWatch = Stopwatch.StartNew();
            _currentTicks = _playStartTicks;
            StartNoteScheduler();
            _playTimer ??= new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = System.TimeSpan.FromMilliseconds(15)
            };
            _playTimer.Tick -= OnPlayTimerTick;
            _playTimer.Tick += OnPlayTimerTick;
            _playTimer.Start();

            if (!_renderingHooked)
            {
                System.Windows.Media.CompositionTarget.Rendering += OnPlaybackFrameRendering;
                _renderingHooked = true;
            }

            _perfWatch = Stopwatch.StartNew();
            _perfLastFrameMs = 0; _perfMaxFrameGapMs = 0; _perfFrameCount = 0; _perfLastReportMs = 0;
            _perfGapOver20 = 0; _perfGapOver33 = 0; _perfHandlerMaxMs = 0;
            _perfGc0 = System.GC.CollectionCount(0); _perfGc1 = System.GC.CollectionCount(1); _perfGc2 = System.GC.CollectionCount(2);
            _frameBreakdown ??= new Diagnostics.PlaybackFrameBreakdown(Dispatcher, this);
            _frameBreakdown.Attach();
            Diagnostics.AudioBlockTiming.Restart();
            Diagnostics.AudioBlockTiming.Take();
            try
            {
                string asmPath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "PlaybackPerf",
                    $"START build={System.IO.File.GetLastWriteTime(asmPath):yyyy-MM-dd HH:mm:ss} notes={_playbackNotes.Count} " +
                    $"tempoCurve={(_playbackTempoCurve != null ? "yes" : "no")} mode={_scrollMode} frameSync=on " +
                    $"renderTier={System.Windows.Media.RenderCapability.Tier >> 16}");
            }
            catch { }

            _isRunning = true;
            UpdatePlayIconRunning();
            UpdateTimeDisplay(System.TimeSpan.Zero);
            UpdateMeasureBeatDisplay(_playStartTicks);
            PlaybackRunStateChanged?.Invoke(this, true);
        }

        /// <summary>Where this roll's playback positions are sent: its view model's feed.</summary>
        private Services.Playback.PlaybackPositionFeed PlaybackPositions
            => VM?.PlaybackPositions ?? Services.Playback.PlaybackPositionFeed.Instance;

        private void StopPlayback()
        {
            _playTimer?.Stop();
            _playWatch?.Stop();
            PlaybackPositions.PublishStopped();
            if (_renderingHooked)
            {
                System.Windows.Media.CompositionTarget.Rendering -= OnPlaybackFrameRendering;
                _renderingHooked = false;
            }
            CommitPlaybackScroll();
            _perfWatch = null;
            _frameBreakdown?.Detach();
            _playbackTempoCurve = null;
            _playbackCurveComposition = null;
            // Read where the take ends BEFORE the scheduler goes: a key still held ends there.
            // The capture is closed here too, while the clock can still stamp: a note-off
            // arriving after the scheduler is gone would be placed at the take's start.
            double takeEndChronons = -1;
            IReadOnlyList<Services.Midi.Recording.CapturedNoteEvent>? playedTake = null;
            if (_takeCapture.IsCapturing)
            {
                takeEndChronons = TakePositionChronons();
                playedTake = _takeCapture.End();
            }
            _awaitingFirstNote = false;
            StopCountIn();
            _noteScheduler?.Stop();
            _noteScheduler = null;
            foreach (var n in _activeNotes.ToList())
            {
                try { SfPlayer?.NoteOff(n.Channel, n.Pitch); } catch { }
            }
            _activeNotes.Clear();
            _lastPlaybackHighlightedDsn = null;
            _playbackWordSlots.Clear();
            _playbackWordLeaves = null;
            GetOwningMainWindow()?.SetNavigatorSecondarySourceHighlight(null);
            // D253: Stop ends the notes only. The audio device keeps running, so the
            // releases and the reverb ring out instead of being cut mid-buffer, and no
            // frozen voice fragment can sound under the next playback's start.
            SfPlayer?.Stop();
            _isRunning = false;
            UpdatePlayIconRunning();
            PlaybackRunStateChanged?.Invoke(this, false);
            FinishTake(playedTake, takeEndChronons);

            // Clear playback tracking on function lanes
            DeepHost?.SetPlaybackBpm(-1);
        }

        /// <summary>
        /// Drives the open Word editor's entry highlight from each playback
        /// note-on. Throttled to <see cref="EditorHighlightThrottleMs"/> ms so
        /// fast-tempo or melismatic passages don't flicker. The audio thread
        /// is not blocked by this; the throttle is purely a visual concern.
        /// </summary>
        private void HighlightPlaybackEntryInEditor(PlaybackNote note)
        {
            if (note.ProgenitorLink is not { } link) return;

            var now = DateTime.UtcNow;
            if ((now - _lastEditorHighlightTime).TotalMilliseconds < EditorHighlightThrottleMs)
                return;
            _lastEditorHighlightTime = now;

            try { GetOwningMainWindow()?.HighlightPlaybackNoteInOpenWordEditor(link); }
            catch { /* highlight is best-effort; never crash playback */ }
        }

        private void HighlightPlaybackWordIfFirstEvent(PlaybackNote note)
        {
            // Gate playback-driven highlighting on the same toggle the
            // double-click path uses, so the user controls navigator-tree
            // highlighting from a single button regardless of source.
            if (!LinkSelectionToTree) return;

            // Lazy slot-map (re)build. The slot snapshot is normally taken at
            // StartPlayback — but only AFTER the Navigator tree is shown, so when the
            // user opens the tree (toggles this link ON) MID-playback, the snapshot
            // taken at start was empty and highlights never appeared until a
            // stop/restart. Rebuild on demand here: cheap while the tree is still
            // closed (SnapshotNavigatorWordLeaves returns empty and the builder bails),
            // and the first note-on after the tree opens fills the slots so the
            // highlight starts tracking immediately — no restart, no waiting for the
            // next phrase boundary. Mirrors the lazy build in
            // GetWordLeafAtCurrentPlayhead; once populated it is not rebuilt again.
            if (_playbackWordSlots.Count == 0)
                BuildPlaybackWordSlots();
            if (_playbackWordSlots.Count == 0)
            {
                // D509: no word leaves to map onto — a composition's own generative tree.
                // Its leaf is found by time, in the voice last followed.
                if (note.Start < 0) return;
                ulong at = (ulong)note.Start;
                var window = GetOwningMainWindow();
                window?.Dispatcher.BeginInvoke(DispatcherPriority.Background, new System.Action(() =>
                {
                    if (!_isRunning) return;
                    // His report 2026-12-07 (the scroll jerks where many voices attack): this
                    // runs once for every note struck; its time goes into the playback summary.
                    var followClock = Stopwatch.StartNew();
                    window.SelectNavigatorLeafAtTime(at, null);
                    RecordNavigatorFollow(followClock);
                }));
                return;
            }

            // Resolve the active word leaf by playback chronon position rather
            // than by ProgenitorLink.SourceWordId. This makes the primary
            // highlight advance monotonically through reprise units' OWN word
            // leaves instead of jumping back to the originator word whose
            // schematic the reprise generator copied.
            var dsn = ResolveWordLeafForChronon(note.Start);
            if (dsn == null) return;
            if (ReferenceEquals(dsn, _lastPlaybackHighlightedDsn)) return;
            _lastPlaybackHighlightedDsn = dsn;

            var main = GetOwningMainWindow();
            if (main == null) return;
            // If this leaf is a reprise of an earlier leaf with the same
            // WordNode.Id, mark that earlier originator with the secondary
            // (blue) highlight so the user sees both the source and its
            // current replay simultaneously. Otherwise clear the secondary set.
            var originator = FindEarlierOriginatorLeaf(dsn);
            // Navigator selection does real 3D work (selection marker, camera
            // track). Defer it below render priority so the frame whose
            // scroll/cursor we just updated commits first; the word highlight
            // landing a frame later is imperceptible, a skipped scroll frame
            // is not. Skip if playback stopped before the deferred work ran.
            main.Dispatcher.BeginInvoke(DispatcherPriority.Background, new System.Action(() =>
            {
                if (!_isRunning) return;
                var followClock = Stopwatch.StartNew();
                main.SelectNavigatorNode(dsn);
                if (originator != null)
                    main.SetNavigatorSecondarySourceHighlight(new[] { originator });
                else
                    main.SetNavigatorSecondarySourceHighlight(null);
                RecordNavigatorFollow(followClock);
            }));
        }

        // The Navigator's following of the notes struck, per two-second playback summary:
        // how many times it ran, its total and its longest time (his report 2026-12-07).
        private int _perfFollowCount;
        private double _perfFollowTotalMs, _perfFollowMaxMs;

        /// <summary>
        /// His report 2026-12-07 (the playback scroll jerks where many voices attack): the
        /// Navigator's following runs on the window's thread once for every note struck,
        /// outside the frame handler, so the summary's own timings never saw it. Its time is
        /// added to the next two-second summary line.
        /// </summary>
        private void RecordNavigatorFollow(Stopwatch clock)
        {
            double ms = clock.Elapsed.TotalMilliseconds;
            _perfFollowCount++;
            _perfFollowTotalMs += ms;
            if (ms > _perfFollowMaxMs) _perfFollowMaxMs = ms;
        }

        /// <summary>
        /// If <paramref name="currentLeaf"/> is a reprise (i.e. an earlier leaf
        /// in the snapshot has the same WordNode.Id), returns that earlier leaf;
        /// otherwise returns null.
        /// </summary>
        private Models.DeepStructureNode? FindEarlierOriginatorLeaf(Models.DeepStructureNode currentLeaf)
        {
            var leaves = _playbackWordLeaves;
            if (leaves == null || leaves.Count == 0) return null;
            int currentIndex = -1;
            for (int i = 0; i < leaves.Count; i++)
            {
                if (ReferenceEquals(leaves[i], currentLeaf)) { currentIndex = i; break; }
            }
            if (currentIndex <= 0) return null; // not found, or already first
            for (int i = 0; i < currentIndex; i++)
            {
                if (string.Equals(leaves[i].Id, currentLeaf.Id, StringComparison.Ordinal))
                    return leaves[i];
            }
            return null;
        }

        /// <summary>
        /// Builds <see cref="_playbackWordSlots"/> from the actual playback note
        /// positions, using each note's <see cref="ProgenitorLink.SourceWordId"/>
        /// to identify which Navigator word leaf owns it. Slot boundaries are the
        /// note ranges themselves — NOT proportions of the DSN tree's
        /// <c>Length</c> field — so the highlight stays in sync with audio even
        /// when the DSN tree's Length values are stale (e.g. before a structural
        /// rebuild fires) or don't account for inter-phrase rest gaps.
        ///
        /// <para><b>Reprise handling.</b> Reprise leaves share their source
        /// originator's <c>WordNode.Id</c>. We disambiguate by walking the leaf
        /// snapshot strictly forward: each new run of notes with a changed
        /// <c>SourceWordId</c> claims the NEXT leaf in tree order whose Id matches.
        /// Reprise leaves come after their source unit's leaves in tree order, so
        /// when a reprise unit's notes replay the source's IDs, the leaf pointer
        /// has already advanced past the source leaves and lands on the reprise
        /// leaf as intended.</para>
        ///
        /// <para>Slots are extended so each slot's <c>EndChr</c> meets the next
        /// slot's <c>StartChr</c> — phrase-end rest gaps stay attached to the
        /// preceding word, matching the musical reading that "the singer is
        /// breathing after finishing that word."</para>
        /// </summary>
        private void BuildPlaybackWordSlots()
        {
            _playbackWordSlots.Clear();
            _playbackWordLeaves = null;
            if (!LinkSelectionToTree) return;
            if (_playbackNotes.Count == 0) return;

            var leaves = GetOwningMainWindow()?.SnapshotNavigatorWordLeaves();
            if (leaves == null || leaves.Count == 0) return;
            _playbackWordLeaves = leaves;

            // ─── Two-pass slot construction ────────────────────────────
            //
            // Pass 1: walk playback notes word-by-word and forward-search
            //   ONLY. Each word-id transition produces a Segment: either
            //   Matched (forward search found a leaf) or Gap (it didn't).
            //
            // Pass 2: classify each contiguous run of Gap segments. A run
            //   is a real reprise iff its sequence of distinct ids matches
            //   a contiguous run of leaf Ids of the same length (>= 2)
            //   starting somewhere in the leaves list. Real reprise runs
            //   are converted to Matched (one leaf per gap segment, in
            //   order). Otherwise the gaps are dropped; stitching below
            //   then extends the preceding Matched slot to absorb their
            //   time range.
            //
            // This replaces the older "wrap-around always" fallback, which
            // teleported the yellow highlight backwards whenever a stray
            // trailing note shared its SourceWordId with an earlier leaf.
            // The >= 2-id threshold keeps Case B working (compositions
            // whose Navigator tree has no dedicated reprise leaves: a full
            // sequential replay still re-highlights through the original
            // leaves in order) while making short trailing strays just
            // extend the last successfully-mapped slot.

            // Segment: IsMatched + (Dsn if matched, Id for gap classification),
            // plus the playback chronon span this word covers.
            var segments = new System.Collections.Generic.List<(bool IsMatched, Models.DeepStructureNode? Dsn, string Id, long Start, long End)>();
            int leafIdx = 0;
            string? currentId = null;

            // ── Pass 1 ─────────────────────────────────────────────────
            for (int i = 0; i < _playbackNotes.Count; i++)
            {
                var note = _playbackNotes[i];
                var noteId = note.ProgenitorLink?.SourceWordId;
                if (string.IsNullOrEmpty(noteId)) continue;

                if (noteId == currentId)
                {
                    // Same word — extend the last segment's End.
                    var s = segments[^1];
                    if (note.End > s.End) s.End = note.End;
                    segments[^1] = s;
                    continue;
                }

                int searchIdx = leafIdx;
                while (searchIdx < leaves.Count
                    && !string.Equals(leaves[searchIdx].Id, noteId, System.StringComparison.Ordinal))
                {
                    searchIdx++;
                }

                if (searchIdx < leaves.Count)
                {
                    segments.Add((true, leaves[searchIdx], noteId, note.Start, note.End));
                    leafIdx = searchIdx + 1;
                }
                else
                {
                    segments.Add((false, null, noteId, note.Start, note.End));
                }
                currentId = noteId;
            }

            if (segments.Count == 0) return;

            // ── Pass 2 ─────────────────────────────────────────────────
            int p = 0;
            while (p < segments.Count)
            {
                if (segments[p].IsMatched) { p++; continue; }

                int gapStart = p;
                int gapEnd = p;
                while (gapEnd + 1 < segments.Count && !segments[gapEnd + 1].IsMatched)
                    gapEnd++;

                int regionLen = gapEnd - gapStart + 1;
                int matchStart = -1;

                // Strict consecutive match: look for any leaves[s..s+regionLen-1]
                // whose Ids equal segments[gapStart..gapEnd].Id in order.
                for (int s = 0; s + regionLen <= leaves.Count; s++)
                {
                    bool ok = true;
                    for (int k = 0; k < regionLen; k++)
                    {
                        if (!string.Equals(
                                leaves[s + k].Id,
                                segments[gapStart + k].Id,
                                System.StringComparison.Ordinal))
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (ok) { matchStart = s; break; }
                }

                bool isReprise = matchStart >= 0 && regionLen >= 2;

                if (isReprise)
                {
                    for (int k = 0; k < regionLen; k++)
                    {
                        var seg = segments[gapStart + k];
                        segments[gapStart + k] = (true, leaves[matchStart + k], seg.Id, seg.Start, seg.End);
                    }
                }
                // else: stray run. Leave the Gap segments as-is; the
                // compaction below drops them, and the stitching pass
                // extends the preceding Matched slot to absorb their span.

                p = gapEnd + 1;
            }

            // ── Compaction ─────────────────────────────────────────────
            var raw = new System.Collections.Generic.List<(Models.DeepStructureNode Dsn, long Start, long End)>();
            foreach (var seg in segments)
            {
                if (seg.IsMatched && seg.Dsn != null)
                    raw.Add((seg.Dsn, seg.Start, seg.End));
            }

            if (raw.Count == 0) return;

            // Find the total surface end so the LAST slot extends to absorb any
            // trailing rest gap.
            long surfaceEnd = raw[^1].End;
            for (int i = 0; i < _playbackNotes.Count; i++)
                if (_playbackNotes[i].End > surfaceEnd) surfaceEnd = _playbackNotes[i].End;

            // Stitch into contiguous slots: each slot's EndChr extends to meet the
            // next slot's StartChr (or, for the last slot, to surfaceEnd). This
            // attaches phrase-end rest gaps to the preceding word.
            for (int i = 0; i < raw.Count; i++)
            {
                long slotStart = raw[i].Start;
                long slotEnd = (i + 1 < raw.Count) ? raw[i + 1].Start : surfaceEnd;
                if (slotEnd <= slotStart) slotEnd = slotStart + 1; // guarantee non-empty
                _playbackWordSlots.Add((raw[i].Dsn, slotStart, slotEnd));
            }
        }

        /// <summary>
        /// Returns the sum of <c>Length</c> across the first <paramref name="countToInclude"/>
        /// leaves. Retained for <see cref="TrySeekToWordLeaf"/>, which still uses the
        /// proportional slot mapping for click-to-seek (its desync risk is lower than
        /// the playback highlight path that <see cref="BuildPlaybackWordSlots"/> serves).
        /// </summary>
        private static double CumulativeLength(IReadOnlyList<Models.DeepStructureNode> leaves, int countToInclude)
        {
            double sum = 0;
            for (int i = 0; i < countToInclude && i < leaves.Count; i++)
                sum += leaves[i].Length;
            return sum;
        }

        /// <summary>
        /// Continuously scrolls the Navigator to follow the playhead. Resolves the
        /// word slot under <paramref name="chronon"/> (the live playback clock) and
        /// the fraction the playhead has advanced through it, then hands both to the
        /// Navigator so it can glide WITH the sounding word instead of hopping to
        /// each new word's centre. Called every playback frame; kept cheap (one
        /// binary search). The Navigator no-ops when the tree already fits or while
        /// a camera tween owns the view.
        /// </summary>
        private void TrackNavigatorToPlayhead(double chronon)
        {
            if (!LinkSelectionToTree) return;

            // Lazy slot build mirrors the highlight path, so opening the tree
            // mid-playback starts the scroll without a stop/restart.
            if (_playbackWordSlots.Count == 0)
                BuildPlaybackWordSlots();
            if (_playbackWordSlots.Count == 0) return;

            long c = (long)System.Math.Max(0.0, chronon);

            int lo = 0, hi = _playbackWordSlots.Count - 1, found = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                var s = _playbackWordSlots[mid];
                if (c < s.StartChr) hi = mid - 1;
                else if (c >= s.EndChr) lo = mid + 1;
                else { found = mid; break; }
            }
            // Clamp: before the first / after the last slot, pin to the edge slot.
            if (found < 0)
                found = c < _playbackWordSlots[0].StartChr ? 0 : _playbackWordSlots.Count - 1;

            var slot = _playbackWordSlots[found];
            long span = slot.EndChr - slot.StartChr;
            double fraction = span > 0
                ? System.Math.Clamp((double)(c - slot.StartChr) / span, 0.0, 1.0)
                : 0.0;

            GetOwningMainWindow()?.TrackNavigatorPlaybackPosition(slot.Dsn, fraction);
        }

        /// <summary>
        /// Binary-searches <see cref="_playbackWordSlots"/> for the slot whose
        /// chronon range contains <paramref name="chronon"/>. Slots are contiguous
        /// and ordered, so a single bsearch is sufficient.
        /// </summary>
        private Models.DeepStructureNode? ResolveWordLeafForChronon(long chronon)
        {
            int lo = 0, hi = _playbackWordSlots.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                var slot = _playbackWordSlots[mid];
                if (chronon < slot.StartChr) hi = mid - 1;
                else if (chronon >= slot.EndChr) lo = mid + 1;
                else return slot.Dsn;
            }
            // Clamp: notes before/after the snapshot range fall to the edge slot.
            if (_playbackWordSlots.Count == 0) return null;
            if (chronon < _playbackWordSlots[0].StartChr) return _playbackWordSlots[0].Dsn;
            return _playbackWordSlots[^1].Dsn;
        }

        /// <summary>
        /// Returns the navigator word leaf at the current playhead position, or
        /// null if no playback word-slot map is available (e.g. nothing has been
        /// played yet, or <see cref="LinkSelectionToTree"/> is off). Used by the
        /// drag-release handler in <c>MainWindow</c> to refresh tree selection
        /// after the user lets go of the playhead.
        /// </summary>
        public Models.DeepStructureNode? GetWordLeafAtCurrentPlayhead()
        {
            // Ensure the slot map exists; build on demand if playback hasn't
            // populated it yet. BuildPlaybackWordSlots is cheap and idempotent.
            if (_playbackWordSlots.Count == 0)
                BuildPlaybackWordSlots();
            return ResolveWordLeafForChronon((long)_playheadXTicks);
        }

        /// <summary>
        /// Finds the surface note overlapping the current playhead position
        /// (or the nearest one if the playhead sits in a gap), or null when
        /// there is none. The note is NOT selected: the selection and the
        /// cursor are independent (D565, his words 2026-12-04: "The selection
        /// follows the cursor, which it should not. The selection and the
        /// cursor are independent."). Before D565 this assigned the note to
        /// <c>VM.SelectedNote</c> at every cursor drag's release, so the
        /// selection in the roll and the Notation jumped to the cursor. The
        /// main window hands the note to <c>SyncSelectionFromPianoRoll</c>
        /// itself, so the Navigator's word is still reselected at the new place.
        /// </summary>
        public ZyNote? NoteNearestPlayhead()
        {
            if (VM == null) return null;
            long ph = (long)_playheadXTicks;

            IEnumerable<ZyNote> sourceNotes;
            if (IsWorkspaceTimelineActive && VM.InputWorkspace != null)
                sourceNotes = VM.InputWorkspace.GetAllNotes();
            else if (_composition != null)
                sourceNotes = _composition.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>();
            else
                return null;

            ZyNote? containing = null;
            ZyNote? nearest = null;
            long nearestDist = long.MaxValue;
            foreach (var n in sourceNotes)
            {
                if (!n.MetricChronons.HasValue || n.MetricChronons.Value <= 0) continue;
                long s = unchecked((long)n.AbsoluteStartTime);
                long e = s + unchecked((long)n.MetricChronons.Value);
                if (ph >= s && ph < e)
                {
                    containing = n;
                    break;
                }
                long dist = ph < s ? s - ph : ph - e;
                if (dist < nearestDist)
                {
                    nearestDist = dist;
                    nearest = n;
                }
            }
            return containing ?? nearest;
        }

        /// <summary>
        /// Seeks the piano-roll cursor to the first surface event that belongs to
        /// the given navigator word leaf. Uses the same proportional slot mapping
        /// as playback highlighting so reprise word leaves (which share their
        /// originator's WordNode.Id) seek to their OWN first event rather than
        /// jumping back to the originator's first event.
        /// </summary>
        public bool TrySeekToWordLeaf(Models.DeepStructureNode leaf)
        {
            if (leaf == null) return false;

            // Snapshot leaves from the current Navigator tree.
            var leaves = GetOwningMainWindow()?.SnapshotNavigatorWordLeaves();
            if (leaves == null || leaves.Count == 0) return false;

            int leafIndex = -1;
            for (int i = 0; i < leaves.Count; i++)
            {
                if (ReferenceEquals(leaves[i], leaf)) { leafIndex = i; break; }
            }
            if (leafIndex < 0) return false;

            // Collect surface notes (asset or composition mode) and their span.
            IEnumerable<ZyNote> sourceNotes;
            if (IsWorkspaceTimelineActive && VM?.InputWorkspace != null)
                sourceNotes = VM.InputWorkspace.GetAllNotes();
            else if (_composition != null)
                sourceNotes = _composition.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>();
            else
                return false;

            var noteList = sourceNotes
                .Where(n => n.MetricChronons.HasValue && n.MetricChronons.Value > 0)
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();
            if (noteList.Count == 0) return false;

            // ── ISS-066 diagnostic probe (temporary) — writes to startup-log.txt ──
            {
                var surfaceWordIds = noteList
                    .Where(n => n.ProgenitorLink.HasValue && n.ProgenitorLink.Value.SourceWordId != null)
                    .Select(n => n.ProgenitorLink!.Value.SourceWordId!)
                    .Distinct()
                    .ToList();
                bool leafInSurface = surfaceWordIds.Any(id =>
                    string.Equals(id, leaf.Id, System.StringComparison.OrdinalIgnoreCase));
                int linked = noteList.Count(n => n.ProgenitorLink.HasValue);
                Zylafaun.Diagnostics.StartupLogger.Log(
                    $"[WORDSYNC] SeekToWordLeaf leaf.Id={leaf.Id} leaf.Name='{leaf.Name}' " +
                    $"notes={noteList.Count} linked={linked} leafInSurface={leafInSurface} " +
                    $"surfaceWordIds=[{string.Join(",", surfaceWordIds.Take(12))}]");
            }

            // Exact provenance seek for the common (non-reprise) case. When this leaf's
            // id is unique among the word leaves, the word's first surface note is
            // unambiguous: the earliest note whose provenance points at this word.
            // (noteList is sorted by start, so the first match is the earliest.) This
            // replaces the fragile proportional estimate below — which could land a few
            // chronons into the word and seek to its SECOND note (i.e. the end of the
            // first note). The proportional mapping is kept only to disambiguate REPRISE
            // leaves, which deliberately share the originator's WordNode.Id.
            int sameIdCount = 0;
            for (int i = 0; i < leaves.Count; i++)
                if (string.Equals(leaves[i].Id, leaf.Id, System.StringComparison.OrdinalIgnoreCase))
                    sameIdCount++;

            if (sameIdCount == 1)
            {
                foreach (var n in noteList)
                {
                    if (string.Equals(n.ProgenitorLink?.SourceWordId, leaf.Id, System.StringComparison.OrdinalIgnoreCase))
                    {
                        SeekToTicks(unchecked((long)n.AbsoluteStartTime), centerInViewport: true, manual: false);
                        return true;
                    }
                }
                // No provenance match (e.g. legacy surface without links) — fall through
                // to the proportional estimate below.
            }

            long surfaceStart = unchecked((long)noteList[0].AbsoluteStartTime);
            long surfaceEnd = surfaceStart;
            for (int i = 0; i < noteList.Count; i++)
            {
                long s = unchecked((long)noteList[i].AbsoluteStartTime);
                long e = s + unchecked((long)noteList[i].MetricChronons!.Value);
                if (s < surfaceStart) surfaceStart = s;
                if (e > surfaceEnd) surfaceEnd = e;
            }
            long surfaceSpan = surfaceEnd - surfaceStart;
            if (surfaceSpan <= 0) return false;

            double totalLen = 0;
            for (int i = 0; i < leaves.Count; i++) totalLen += leaves[i].Length;
            if (totalLen <= 0) return false;

            // Estimate the clicked leaf's surface start proportionally (its position in
            // the leaf sequence maps to a position in the surface span). The nearest
            // surface note start to this estimate is the word's head note.
            double cumBefore = CumulativeLength(leaves, leafIndex);
            long slotStart = surfaceStart + (long)System.Math.Round(surfaceSpan * (cumBefore / totalLen));

            // Seek to the note whose start is NEAREST the (proportionally estimated)
            // slot boundary. slotStart is an approximation — word Lengths in the
            // navigator tree aren't perfectly proportional to surface note durations —
            // so it can land a few chronons INSIDE the word's first note. A strict
            // "first note with start >= slotStart" then skipped that first note and
            // grabbed the next one, whose start equals the first note's END (the
            // reported bug). Nearest-start lands on the word's actual head note
            // regardless of which side the rounding fell on. noteList is sorted by
            // start, so |start - slotStart| is unimodal: stop at the first increase.
            long? targetStart = null;
            long bestDist = long.MaxValue;
            foreach (var n in noteList)
            {
                long s = unchecked((long)n.AbsoluteStartTime);
                long dist = System.Math.Abs(s - slotStart);
                if (dist <= bestDist) { bestDist = dist; targetStart = s; }
                else break;
            }
            if (!targetStart.HasValue) return false;

            SeekToTicks(targetStart.Value, centerInViewport: true, manual: false);
            return true;
        }

        private void UpdatePlayIconRunning()
        {
            _suppressToggle = true;
            try { var tb = _transportDialog?.ToggleButton; if (tb != null) tb.IsChecked = _isRunning; }
            catch { }
            finally { _suppressToggle = false; }
        }

        /// <summary>
        /// Updates the toolbar time display with the given elapsed time as MM:SS.
        /// </summary>
        private void UpdateTimeDisplay(System.TimeSpan elapsed)
        {
            int minutes = (int)elapsed.TotalMinutes;
            int seconds = elapsed.Seconds;

            int fps = 30;
            try
            {
                var s = new Services.Settings.SharedSettingsStore().Load();
                if (s.PlaybackFramesPerSecond is 24 or 30 or 100)
                    fps = s.PlaybackFramesPerSecond;
            }
            catch { /* fall back to default */ }

            int frames = (int)((elapsed.Milliseconds / 1000.0) * fps);
            if (frames >= fps) frames = fps - 1;

            _transportDialog?.SetRunningTime($"{minutes:D2}:{seconds:D2}|{frames:D2}");
        }

        /// <summary>
        /// D500 first amendment: the transport's right-hand read-out shows the measure and
        /// beat of the play position — at the start of playback and with the running time
        /// while it plays — in the active measures (the asset's own in Asset mode).
        /// </summary>
        private (int Measure, int Beat) _measureBeatShown = (-1, -1);

        private void UpdateMeasureBeatDisplay(double chronons)
        {
            if (_transportDialog == null) return;
            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0) return;
            ulong at = chronons <= 0 ? 0UL : (ulong)chronons;
            var (measure, beat) = Services.Playback.TransportReadout.MeasureAndBeatAt(measures, at);
            if ((measure, beat) == _measureBeatShown) return;   // called every frame: write only a change
            _measureBeatShown = (measure, beat);
            _transportDialog.SetMeasureBeat(Services.Playback.TransportReadout.MeasureBeatText(measure, beat));
        }

        /// <summary>
        /// Per-frame visual update during playback, fired by
        /// <c>CompositionTarget.Rendering</c>. Reads the scheduler clock and
        /// repositions scroll + playhead for the frame about to be rendered,
        /// so motion is sampled exactly once per displayed frame (a fixed
        /// 15 ms timer aliases against the ~16.7 ms frame cadence and yields
        /// visibly uneven scroll steps).
        /// </summary>
        private void OnPlaybackFrameRendering(object? sender, EventArgs e)
        {
            // Rendering can fire more than once per frame; dedupe on the
            // frame's rendering time.
            double renderDeltaMs = -1;
            if (e is System.Windows.Media.RenderingEventArgs re)
            {
                if (re.RenderingTime == _lastRenderingTime) return;
                if (_lastRenderingTime != System.TimeSpan.Zero)
                    renderDeltaMs = (re.RenderingTime - _lastRenderingTime).TotalMilliseconds;
                _lastRenderingTime = re.RenderingTime;
            }
            if (!_isRunning || _noteScheduler == null) return;

            // Frame-interval stats for the perf report.
            double handlerStartMs = 0;
            if (_perfWatch != null)
            {
                double nowMs = _perfWatch.Elapsed.TotalMilliseconds;
                if (_perfFrameCount > 0)
                {
                    double gap = nowMs - _perfLastFrameMs;
                    if (gap > _perfMaxFrameGapMs) _perfMaxFrameGapMs = gap;
                    if (gap > 33.4) _perfGapOver33++;
                    else if (gap > 20.0) _perfGapOver20++;
                }
                _perfLastFrameMs = nowMs;
                _perfFrameCount++;
                handlerStartMs = nowMs;
                _frameBreakdown?.FrameStarted();
            }

            double audioTicks = _noteScheduler.CurrentTicks;
            _currentTicks = audioTicks;

            // Advance the visual clock by frame time, not callback wall time.
            double curTicks = audioTicks;
            if (_visualClockValid && renderDeltaMs > 0 && renderDeltaMs < 200)
            {
                double bpm = System.Math.Max(1, _noteScheduler.InstantBpm);
                double msPerTick = 60000.0 / (bpm * _playbackTicksPerQuarterForVisual);
                _visualTicks += renderDeltaMs / msPerTick;
                // Gentle pull toward the audio clock (≈8 %/frame) bounds drift
                // without re-importing the callbacks' timing jitter; snap if
                // they ever diverge by more than ~250 ms of motion.
                _visualTicks += (audioTicks - _visualTicks) * 0.08;
                if (System.Math.Abs(audioTicks - _visualTicks) > 250.0 / msPerTick)
                    _visualTicks = audioTicks;
                curTicks = _visualTicks;
            }
            else
            {
                _visualTicks = audioTicks;
                _visualClockValid = true;
            }

            // Scroll first, then position the playhead overlay from the SAME
            // offset we just requested. Reading HorizontalOffset after a
            // ScrollToHorizontalOffset call returns the PREVIOUS offset (WPF
            // applies the scroll on the next arrange pass), which put the
            // overlay one frame out of phase with the content — the ISS-009
            // jitter. The marker-lane transform is NOT set here: it follows in
            // TimelineScrollViewer_ScrollChanged when the offset really moves.
            _playheadXTicks = System.Math.Max(0, curTicks);
            UpdateMeasureBeatDisplay(_playheadXTicks);   // the read-out stands where the cursor is drawn

            // Publish the same frame-smoothed position app-wide (plan M2/OD2 under
            // D298): listeners (the notation window's cursor) read this feed, never
            // this view's scheduler. Chronons, same clock as the playhead above.
            PlaybackPositions.Publish(
                _playheadXTicks,
                IsWorkspaceTimelineActive
                    ? Services.Playback.PlaybackContentSource.AssetWorkspace
                    : Services.Playback.PlaybackContentSource.Composition);
            double? effectiveOffset = null;
            if (TimelineScrollViewer != null)
            {
                double viewport = TimelineScrollViewer.ViewportWidth;
                double offset = TimelineScrollViewer.HorizontalOffset;
                double xContent = TicksToPixels(_playheadXTicks);
                double xScreen = xContent - offset;
                double centerScreen = viewport / 2.0;
                switch (_scrollMode)
                {
                    case PlaybackScrollMode.LockAtCenter:
                        {
                            double desiredOffset = xContent - centerScreen;
                            double clamped = System.Math.Max(0, System.Math.Min(desiredOffset, TimelineScrollViewer.ScrollableWidth));
                            ApplyPlaybackScroll(clamped);
                            effectiveOffset = clamped;
                            break;
                        }
                    case PlaybackScrollMode.MoveUntilCenter:
                        {
                            if (xScreen >= centerScreen - AnchorTolerancePx)
                            {
                                _scrollMode = PlaybackScrollMode.LockAtCenter;
                                _playScrollAnchorScreenX = centerScreen;
                            }
                            break;
                        }
                    case PlaybackScrollMode.LockAtAnchor:
                        {
                            double desiredOffset = xContent - _playScrollAnchorScreenX;
                            double clamped = System.Math.Max(0, System.Math.Min(desiredOffset, TimelineScrollViewer.ScrollableWidth));
                            ApplyPlaybackScroll(clamped);
                            effectiveOffset = clamped;
                            break;
                        }
                }
            }

            double scrollDoneMs = _perfWatch?.Elapsed.TotalMilliseconds ?? 0;
            PositionPlayheadByTicks(curTicks, effectiveOffset);
            double playheadDoneMs = _perfWatch?.Elapsed.TotalMilliseconds ?? 0;

            // Drive the Navigator's horizontal scroll from the SAME continuous clock
            // as the cursor, so the tree glides along with the playhead instead of
            // hopping word-to-word. Cheap: a binary search plus one cross-window call.
            if (LinkSelectionToTree)
                TrackNavigatorToPlayhead(curTicks);

            // The playhead position, in CHRONONS, for any listening window (the
            // Harmonic Flow Analysis plot follows it — C91 fourth amendment). Raised only
            // for the composition timeline; a workspace playback means nothing to a
            // window measuring the composition. Cheap: one multiply, one call.
            if (!IsWorkspaceTimelineActive && _playbackTicksPerQuarterForVisual > 0)
                PlaybackFrameChronon?.Invoke(this,
                    System.Math.Max(0, curTicks) / _playbackTicksPerQuarterForVisual
                    * (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE);

            // Self-time: how much of the frame budget THIS handler consumed.
            // Distinguishes "our scroll/cursor work is slow" from "the frame
            // was dropped elsewhere (layout/render/other handlers)".
            if (_perfWatch != null)
            {
                double selfMs = _perfWatch.Elapsed.TotalMilliseconds - handlerStartMs;
                if (selfMs > _perfHandlerMaxMs)
                {
                    _perfHandlerMaxMs = selfMs;
                    _perfWorstScrollMs = scrollDoneMs - handlerStartMs;
                    _perfWorstPlayheadMs = playheadDoneMs - scrollDoneMs;
                }
                _frameBreakdown?.FrameHandlerEnded();
            }
        }

        /// <summary>Raised once per rendered playback frame with the playhead
        /// position in chronons — the composition timeline only, never a
        /// workspace's. The Harmonic Flow Analysis window follows it (C91 fourth
        /// amendment).</summary>
        public event EventHandler<double>? PlaybackFrameChronon;

        /// <summary>Raised when the transport starts (true) or stops (false).</summary>
        public event EventHandler<bool>? PlaybackRunStateChanged;

        /// <summary>Whether the transport is running right now.</summary>
        internal bool IsTransportRunning => _isRunning;

        // ── Voicing audition for the Harmonic Flow Analysis window (C91 fourth
        //    amendment): hovering a root event in the plot sounds the notes
        //    SOUNDING AT THE EVENT'S START — the same first sounding voicing the
        //    Hindemith reading is taken from — held until the hover moves on or
        //    ends. A separate held set from the playhead scrub's, so the two can
        //    never silence each other's notes. ──

        private readonly Dictionary<(int SoundingChannel, int Pitch), int> _voicingHeldNotes = new();
        private Services.Playback.AuditionSound? _voicingSound;

        /// <summary>Sounds the composition's notes sounding at <paramref name="chronon"/>
        /// (every surface channel), replacing whatever voicing this path already
        /// holds, on the outputs playback uses (D585 second amendment). No-op without a
        /// composition.</summary>
        internal void AuditionVoicingAt(ulong chronon)
        {
            if (_composition == null) return;

            // Each note on its staff's sounding channel (D281 fourth amendment), so two
            // staves holding the same pitch are two notes here, as they are in playback;
            // two staves on one MIDI number (ninth amendment) holding it are one.
            var soundingChannels = Services.Midi.StaffMidiNumbers.SoundingChannels(_composition);
            var wanted = new Dictionary<(int SoundingChannel, int Pitch), ZyNote>();
            foreach (var note in _composition.Measures.SelectMany(m => m.GetAllEvents()).SoundingNotes())
            {
                if (!note.MetricChronons.HasValue || note.MetricChronons.Value == 0) continue;
                if (note.AbsoluteStartTime > chronon
                    || chronon >= note.AbsoluteStartTime + note.MetricChronons.Value) continue;
                if (!soundingChannels.TryGetValue(note.Channel, out int soundingChannel)) continue;
                wanted[(soundingChannel, note.MidiNoteNum)] = note;
            }

            // The voice each held note was struck for is kept, so the release names it. A
            // voicing has one note to a key, so its notes need no start of their own.
            var sound = _voicingSound ??= NewAuditionSound();
            foreach (var (key, voice) in _voicingHeldNotes.ToList())
                if (!wanted.ContainsKey(key))
                {
                    sound.Release(voice, key.Pitch, 0);
                    _voicingHeldNotes.Remove(key);
                }
            sound.MoveWheelsTo((long)chronon);
            foreach (var (key, note) in wanted)
                if (_voicingHeldNotes.TryAdd(key, note.Channel))
                    sound.Strike(note.Channel, key.Pitch, note.Velocity, 0);
        }

        /// <summary>Silences every note the voicing audition holds.</summary>
        internal void EndVoicingAudition()
        {
            _voicingSound?.Silence();
            _voicingSound = null;
            _voicingHeldNotes.Clear();
        }

        private void OnPlayTimerTick(object? sender, EventArgs e)
        {
            // Slow-rate tick (15 ms, Background priority): highlights, text
            // displays, end-of-playback detection and perf reporting. All
            // motion (scroll + cursor) lives in OnPlaybackFrameRendering; all
            // audio timing lives in the PlaybackNoteScheduler thread.
            if ((_composition == null && !IsWorkspaceTimelineActive) || _noteScheduler == null) { StopPlayback(); return; }

            double tickStartMs = _perfWatch?.Elapsed.TotalMilliseconds ?? 0;
            double curTicks = _noteScheduler.CurrentTicks;
            ShowLiveTake();   // D333: the notes of a take, as they are played
            long curLong = (long)curTicks;

            // Playback-driven highlights for exactly the notes that sounded
            // since the previous UI tick.
            int fired = _noteScheduler.FiredNoteCount;
            while (_nextNoteOnIndex < fired && _nextNoteOnIndex < _playbackNotes.Count)
            {
                var n = _playbackNotes[_nextNoteOnIndex++];
                HighlightPlaybackWordIfFirstEvent(n);
                HighlightPlaybackEntryInEditor(n);
            }

            // Text readouts at ~10 Hz, not 66 Hz: the time display lives in a
            // second window (its layout/render shares this UI thread) and the
            // BPM readout re-evaluates every function lane. Eyes can't read
            // faster than 10 Hz anyway.
            if (++_timerThrottleCounter % 7 == 0)
            {
                UpdateTimeDisplay(_playWatch?.Elapsed ?? System.TimeSpan.Zero);
                DeepHost?.SetPlaybackBpm(_noteScheduler.InstantBpm);
            }

            ReportPlaybackPerfIfDue();

            if (_perfWatch != null)
            {
                double tickMs = _perfWatch.Elapsed.TotalMilliseconds - tickStartMs;
                if (tickMs > _perfTickMaxMs) _perfTickMaxMs = tickMs;
            }

            long end;
            if (IsWorkspaceTimelineActive && VM?.InputWorkspace != null)
                end = unchecked((long)VM.InputWorkspace.TotalDurationChronons);
            else if (_composition != null)
                end = unchecked((long)_composition.TotalDuration);
            else
            { StopPlayback(); return; }

            if (_noteScheduler?.Finished == true || curLong >= end)
            {
                StopPlayback();
                PositionPlayheadByTicks(end);
            }
        }

        /// <summary>
        /// Emits a one-line playback performance summary to the Inspector log
        /// every ~2 s: rendered frames + worst frame gap (visual stutter shows
        /// up here), worst scheduler loop gap (audio stutter shows up here),
        /// and GC collection counts (allocation churn shows up here).
        /// </summary>
        private void ReportPlaybackPerfIfDue()
        {
            if (_perfWatch == null || _noteScheduler == null) return;
            double nowMs = _perfWatch.Elapsed.TotalMilliseconds;
            double windowMs = nowMs - _perfLastReportMs;
            if (windowMs < 2000) return;

            int gc0 = System.GC.CollectionCount(0);
            int gc1 = System.GC.CollectionCount(1);
            int gc2 = System.GC.CollectionCount(2);
            double fps = _perfFrameCount * 1000.0 / System.Math.Max(1.0, windowMs);
            var audio = Diagnostics.AudioBlockTiming.Take();
            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "PlaybackPerf",
                $"fps={fps:F1} maxFrameGap={_perfMaxFrameGapMs:F1}ms g20={_perfGapOver20} g33={_perfGapOver33} " +
                $"selfMax={_perfHandlerMaxMs:F1}ms (scroll {_perfWorstScrollMs:F1}, playhead {_perfWorstPlayheadMs:F1}) tickMax={_perfTickMaxMs:F1}ms schedMaxGap={_noteScheduler.TakeMaxLoopGapMs():F1}ms " +
                $"gc0=+{gc0 - _perfGc0} gc1=+{gc1 - _perfGc1} gc2=+{gc2 - _perfGc2} mode={_scrollMode} " +
                $"follow={_perfFollowCount}x/{_perfFollowTotalMs:F0}ms max={_perfFollowMaxMs:F1}ms " +
                $"sound: blocks={audio.Blocks} makeMax={audio.MaxMakeMs:F1}ms gapMax={audio.MaxIntervalMs:F1}ms late={audio.Late}");
            if (_frameBreakdown != null)
                Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("PlaybackPerf", _frameBreakdown.TakeReport());

            _perfFollowCount = 0; _perfFollowTotalMs = 0; _perfFollowMaxMs = 0;
            _perfLastReportMs = nowMs;
            _perfFrameCount = 0;
            _perfMaxFrameGapMs = 0;
            _perfGapOver20 = 0; _perfGapOver33 = 0;
            _perfHandlerMaxMs = 0;
            _perfWorstScrollMs = 0; _perfWorstPlayheadMs = 0;
            _perfTickMaxMs = 0;
            _perfGc0 = gc0; _perfGc1 = gc1; _perfGc2 = gc2;
        }

        /// <summary>
        /// Stops any running note scheduler and starts a fresh one from
        /// <see cref="_playStartTicks"/> against the current
        /// <see cref="_playbackNotes"/> snapshot. The tempo curve (if any) is
        /// pre-sampled here on the UI thread so the scheduler thread never
        /// touches shared curve/composition objects. The UI does not allow
        /// grabbing tempo anchors while playback runs, so a start/seek-time
        /// snapshot is exact — no live-update path is needed.
        /// </summary>
        private void StartNoteScheduler()
        {
            _noteScheduler?.Stop();
            _noteScheduler = null;
            if (SfPlayer == null) return;

            var events = new Services.Playback.PlaybackNoteScheduler.NoteEvent[_playbackNotes.Count];
            for (int i = 0; i < _playbackNotes.Count; i++)
            {
                var n = _playbackNotes[i];
                events[i] = new Services.Playback.PlaybackNoteScheduler.NoteEvent(n.Pitch, n.Channel, n.Velocity, n.Start, n.End, n.Curve, n.Aftertouch,
                    expression: n.Expression);
            }

            long end;
            if (IsWorkspaceTimelineActive && VM?.InputWorkspace != null)
                end = unchecked((long)VM.InputWorkspace.TotalDurationChronons);
            else if (_composition != null)
                end = unchecked((long)_composition.TotalDuration);
            else
                return;

            // The playback timeline is in CHRONONS in BOTH modes (see the
            // _msPerTick note in StartPlayback). Composition mode used to pass
            // the composition's MIDI TicksPerQuarterNote (480) here; that value
            // was harmless while the tempo map was null (the scheduler then runs
            // on the pre-computed _baseMsPerTick), but the moment composition
            // mode gained a tempo map the scheduler divided by it and time
            // advanced ~a billion times too slowly — the first notes sounded
            // and sustained until Stop (user report 2026-07-23).
            double ticksPerQuarter = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            _playbackTicksPerQuarterForVisual = ticksPerQuarter;
            _visualTicks = _playStartTicks;
            _visualClockValid = false;
            _lastRenderingTime = System.TimeSpan.Zero;

            double[]? tempoMap = BuildTempoMapSnapshot(out double stepTicks);

            // With no destination the clock still runs, silently.
            var sinks = Services.Playback.PlaybackOutputs.SinksInEffect(_composition, SfPlayer);

            // MIDI recording (D315): during a take begun with "Music off" on the keypad's
            // MIDI page, the composition stays silent and the take runs against the
            // click alone. The clock, the playhead and the click still run.
            if (_takeActive && !_takeMusicOn)
                sinks.Clear();

            // SynfulOrchestra knows its notes one second ahead: it plays from a clock of its own,
            // that much before everything else (D612). A take is played along with, so there it
            // stays among the others, without the look ahead.
            var synful = _takeActive ? null : Services.Playback.SynfulOrchestraPlayback.Take(sinks, events, _composition);

            // A note the voice's own instrument does not have goes to one that does (D281
            // twelfth amendment). MIDI out and the plugin have instruments with a range (D611).
            var instrumentSettings = Services.Midi.MidiInstrumentSettings.Load();
            if (Services.Midi.OutOfRangeNotePassing.For(sinks) is { } passing)
            {
                Services.Playback.PlaybackNoteScheduler.PassOutOfRangeNotes(events, passing, instrumentSettings);
                if (passing.Account(events.Select(n => (n.Channel, n.Pitch))) is { } account)
                    Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("MidiOut", account);
            }

            // Done last, after everything above that takes time, so the clock starts
            // as near the reckoned position as it can.
            if (_takeActive && _takeAnchorTimestamp != 0)
                AdvanceStartToTakeAnchor(end);

            _noteScheduler = new Services.Playback.PlaybackNoteScheduler(
                sinks.ToArray(),
                events,
                _nextNoteOnIndex,
                _playStartTicks,
                end,
                _msPerTick,
                _playbackBaseTempo,
                ticksPerQuarter,
                tempoMap,
                stepTicks,
                _composition?.VelocityCeiling ?? Services.Playback.AftertouchLevels.DefaultVelocityCeiling);
            if (_takeActive && _takeClickOn)
                AttachRecordingClick(_noteScheduler);
            if (synful != null || sinks.Any(sink => sink is Services.Playback.IExternalNoteSink))
            {
                // Each voice's mod wheel lane, then the wheels that stand at the position of
                // their MIDI number (D281 fourteenth and sixteenth amendments).
                var wheels = !IsWorkspaceTimelineActive && _composition != null
                    ? Services.Midi.ModWheelCurveSampler.LanesForPlayback(_composition, end)
                    : new System.Collections.Generic.List<Services.Playback.PlaybackNoteScheduler.ModWheelLane>();
                synful?.Join(_noteScheduler, wheels);
                wheels.AddRange(Services.Playback.PlaybackNoteScheduler.ModWheelsAtRest(events, instrumentSettings));
                _noteScheduler.SetModWheelLanes(wheels);
            }
            _noteScheduler.Start();
        }

        #region MIDI recording (rulings D314–D317, D326, D327, D329, D331, D332)

        // A take is begun ONLY by the Start key of the keypad's MIDI page
        // (ToggleTake). The ordinary transport — Space, the transport window — plays
        // and never records, whatever channels are chosen.

        /// <summary>
        /// The MIDI page's Start / Stop key. Not running: arm a take, which then waits
        /// for its first note (D329). Waiting: cancel it. Running — a take, or ordinary
        /// playback — stop it; a take is written as it stops.
        /// </summary>
        private void ToggleTake()
        {
            if (_awaitingFirstNote) { CancelAwaitingFirstNote(); return; }
            if (_isRunning) { StopPlayback(); return; }
            BeginAwaitingFirstNote();
        }

        /// <summary>
        /// Gives the scheduler the metronome click (D315): one click on every beat of
        /// every measure, the beats being the measure's own (a dotted quarter in 6/8),
        /// the first of each measure accented. Sounded through the soundfont player's
        /// output so the click and the music share one delay.
        /// </summary>
        private void AttachRecordingClick(Services.Playback.PlaybackNoteScheduler scheduler)
        {
            var player = SfPlayer;
            var target = CurrentTakeTarget();
            if (target == null || player == null) return;

            var ticks = new List<long>();
            var accents = new List<bool>();
            foreach (var measure in target.Measures)
            {
                var beats = BeatsOf(measure, target);
                for (int i = 0; i < beats.Count; i++)
                {
                    ticks.Add((long)System.Math.Round(beats[i].Start));
                    accents.Add(i == 0);
                }
            }

            scheduler.SetClicks(ticks.ToArray(), accents.ToArray(), player.Click);
        }

        // A measure's beats, in chronons: the measure's own (a dotted quarter in 6/8).
        private static List<(double Start, double Length)> BeatsOf(Measure measure, TakeTarget target)
        {
            var signature = SignatureOf(measure, target);
            IReadOnlyList<double> lengths;
            try
            {
                lengths = new Services.Midi.Quantization.QuantizationTimeSignature(
                    signature.Numerator, signature.Denominator).BeatLengths;
            }
            catch (ArgumentException)
            {
                lengths = new[] { measure.Duration / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE };
            }

            var beats = new List<(double Start, double Length)>(lengths.Count);
            double beatStart = measure.StartTime;
            for (int i = 0; i < lengths.Count; i++)
            {
                if (beatStart >= measure.StartTime + measure.Duration) break;
                double length = lengths[i] * ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                beats.Add((beatStart, length));
                beatStart += length;
            }
            return beats;
        }

        /// <summary>Sets the click to the level chosen on the MIDI page (D337).</summary>
        private void ApplyRecordClickLevel()
        {
            var player = SfPlayer;
            if (player == null || VM == null) return;
            player.ClickLevel = Services.Playback.MetronomeClickSampleProvider.LevelOfStep(VM.RecordClickLevel);
        }

        // The tempo in force at a position: the tempo curve's where there is one, the
        // set tempo otherwise. The same sources StartPlayback reads.
        private double TempoBpmAt(double chronons)
        {
            int setTempo;
            Models.Curves.IPiecewiseMeteredCurve? curve = null;
            Models.Composition? curveComposition = null;
            if (IsWorkspaceTimelineActive)
            {
                setTempo = System.Math.Max(1, VM?.AssetTempo ?? 120);
                curve = DeepHost?.ActiveTempoCurve;
                curveComposition = DeepHost?.ShadowComposition;
            }
            else
            {
                setTempo = System.Math.Max(1, _composition?.Tempo ?? 120);
                var foundation = _composition?.GetFoundationChannel();
                if (foundation != null
                    && _composition!.TryGetFunctionCurve(
                        foundation.ChannelIndex, Composition.TempoCurveName, out var tempoCurve))
                {
                    curve = tempoCurve;
                    curveComposition = _composition;
                }
            }
            if (curve == null || curveComposition == null) return setTempo;
            try
            {
                int measureHint = 0;
                var pos = StartPositionExHelpers.FromTicks(curveComposition, (ulong)System.Math.Max(0, chronons), ref measureHint);
                return System.Math.Max(1, Composition.TempoBpmFromCurveY(System.Math.Clamp(curve.Evaluate(pos), 0, 1)));
            }
            catch { return setTempo; }
        }

        /// <summary>
        /// Starts the click that sounds while the take waits for its first note (ruling
        /// D336): a plain click on every beat, at the tempo in force at the cursor, the
        /// first one at once. The beat is the one the cursor stands in.
        /// </summary>
        private void StartCountIn(TakeTarget target)
        {
            StopCountIn();
            var player = SfPlayer;
            if (player?.IsInitialized != true) return;

            double cursor = _takeStartChronons;
            double beatStart = cursor;
            double beatLength = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            foreach (var measure in target.Measures)
            {
                if (cursor < measure.StartTime || cursor >= measure.StartTime + measure.Duration) continue;
                foreach (var beat in BeatsOf(measure, target))
                {
                    if (cursor >= beat.Start + beat.Length) continue;
                    beatStart = beat.Start;
                    beatLength = beat.Length;
                    break;
                }
                break;
            }

            double msPerChronon = 60000.0 / (TempoBpmAt(cursor) * (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE);
            _countInCursorOffsetMs = System.Math.Max(0, cursor - beatStart) * msPerChronon;
            player.Start();
            _countIn = new Services.Playback.CountInClick(beatLength * msPerChronon, player.Click);
            _countIn.Start();
        }

        private void StopCountIn()
        {
            _countIn?.Stop();
            _countIn = null;
            _takeAnchorTimer?.Stop();
            _takeAnchorTimer = null;
            _takeAnchorTimestamp = 0;
        }

        /// <summary>
        /// A take that waited with the click running starts its clock a little way past
        /// the cursor: by as much as has gone by since the click the first note was
        /// played to. That keeps the take's own clicks on the instants the waiting click
        /// was sounding at. The music's notes are still taken from the cursor, so one
        /// standing exactly there is sounded and not skipped.
        /// </summary>
        private void AdvanceStartToTakeAnchor(long endTick)
        {
            double lateMs = (Stopwatch.GetTimestamp() - _takeAnchorTimestamp) * 1000.0 / Stopwatch.Frequency;
            if (lateMs <= 0) return;
            double chrononsPerMs = TempoBpmAt(_takeStartChronons) * (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE / 60000.0;
            double start = System.Math.Min(_takeStartChronons + lateMs * chrononsPerMs,
                System.Math.Max(_takeStartChronons, endTick - 1));
            _playStartTicks = start;
            _currentTicks = start;
            _visualTicks = start;
        }

        /// <summary>
        /// Arms a take (ruling D329): nothing moves and nothing is recorded until the
        /// first note arrives. That note is stamped with the cursor's position as it
        /// stands now, and its arrival starts the clock, the click and the playback
        /// from there.
        /// </summary>
        private void BeginAwaitingFirstNote()
        {
            if (VM == null) return;
            var log = Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent;

            var target = CurrentTakeTarget();
            if (target == null)
            {
                VM.StatusText = "Recording needs a composition or an asset open in the piano roll.";
                log("MidiRecord", "Start pressed: nothing is open in the piano roll — nothing armed.");
                return;
            }

            // An asset has one channel, so there is nothing to choose (D334); a
            // composition records into the channels chosen from the Channels list (D332).
            var channels = target.IsAsset ? new[] { 0 } : VM.RecordArmedChannels.ToArray();
            if (channels.Length == 0)
            {
                VM.StatusText = "No channel is chosen for recording: press the Channels key and pick one.";
                log("MidiRecord", "Start pressed: no channel is chosen — nothing armed.");
                return;
            }

            if (_playheadXTicks >= (double)target.TotalChronons)
            {
                VM.StatusText = $"The cursor is at the end of the {(target.IsAsset ? "asset" : "composition")}: move it to where the take should begin.";
                log("MidiRecord", "Start pressed: the cursor is at the end — nothing armed.");
                return;
            }

            _takeChannels = channels;
            _takeMode = VM.RecordMode;
            _takeClickOn = VM.RecordClickOn;
            _takeMusicOn = VM.RecordMusicOn;
            // What the player hears is behind the clock by the output delay, and they
            // play to what they hear — but only when there IS something to hear. With
            // the click and the music both off they play to their own pulse, and no
            // allowance is made.
            _takeCompensatesOutputDelay = _takeClickOn || _takeMusicOn;
            _takeStartChronons = System.Math.Max(0, _playheadXTicks);
            _takeStartDelayMs = 0;
            _takeActive = true;
            _awaitingFirstNote = true;
            _takeCapture.Begin(TakePositionChronons, OnFirstTakeNoteArrived);

            // The click starts now, before any note (D336); the cursor still waits.
            ApplyRecordClickLevel();
            if (_takeClickOn) StartCountIn(target);

            VM.NotifyRecordingTake(true);
            bool inputOpen = Services.Midi.MidiInputService.Instance.IsOpen;
            VM.StatusText = inputOpen
                ? $"Recording into {DescribeTakeChannels()}: waiting for the first note. Press Stop to cancel."
                : "Recording is waiting, but NO MIDI input device is open: pick one in Settings > Audio/MIDI.";
            log("MidiRecord",
                $"take armed on {DescribeTakeChannels()}, waiting for the first note ({_takeMode}, " +
                $"click {(_takeClickOn ? "on" : "off")}, music {(_takeMusicOn ? "on" : "off")})" +
                (inputOpen ? "" : " — NO MIDI input device is open"));
        }

        private string DescribeTakeChannels() =>
            IsWorkspaceTimelineActive
                ? "the asset"
                : string.Join(", ", _takeChannels.Select(c => $"Voice {c + 1}"));

        /// <summary>
        /// What a take is recorded into: the composition, or — in asset mode — the asset
        /// workspace (ruling D334). <c>Document</c> is what the undo history files the
        /// take under.
        /// </summary>
        private sealed record TakeTarget(object Document, List<Measure> Measures, TimeSignature? Meter, ulong TotalChronons, bool IsAsset);

        private TakeTarget? CurrentTakeTarget()
        {
            if (IsWorkspaceTimelineActive)
            {
                var workspace = VM?.InputWorkspace;
                if (workspace == null) return null;
                return new TakeTarget(workspace, workspace.Measures.ToList(), workspace.Meter?.Signature,
                    workspace.TotalDurationChronons, IsAsset: true);
            }
            if (_composition == null) return null;
            return new TakeTarget(_composition, _composition.Measures.ToList(), null, _composition.TotalDuration, IsAsset: false);
        }

        // A measure's own meter; failing that the meter of what holds it (an asset's
        // measures carry none of their own); failing that common time.
        private static TimeSignature SignatureOf(Measure measure, TakeTarget target) =>
            MeterLookup.SharedMeter(measure)?.Signature ?? target.Meter ?? new TimeSignature(4, 4);

        private DateTime _liveTakeShownAt;

        /// <summary>
        /// Draws the take so far on the piano roll while it is being played (ruling
        /// D333): each note where and as long as it was played, a key still down
        /// growing with the cursor. Called from the playback timer and held to about
        /// twenty redraws a second. The notes shown are NOT yet written or quantized;
        /// FinishTake writes them and clears this.
        /// </summary>
        private void ShowLiveTake(bool force = false)
        {
            if (!_takeCapture.IsCapturing || DeepHost == null) return;
            var now = DateTime.UtcNow;
            if (!force && (now - _liveTakeShownAt).TotalMilliseconds < 50) return;
            _liveTakeShownAt = now;

            var notes = Services.Midi.Recording.TakeAssembler.AsPlayed(_takeCapture.Snapshot(), TakePositionChronons());
            foreach (var lane in FindVisualChildren<NoteChannelLane>(DeepHost))
                lane.ShowLiveTake(notes, _takeChannels);
        }

        private void ClearLiveTake()
        {
            try
            {
                if (DeepHost == null) return;
                var none = System.Array.Empty<(double, double, int)>();
                foreach (var lane in FindVisualChildren<NoteChannelLane>(DeepHost))
                    lane.ShowLiveTake(none, System.Array.Empty<int>());
            }
            catch { }
        }

        // Called on the MIDI driver's thread when the take's first note-on arrives.
        private void OnFirstTakeNoteArrived(long arrivalTicks)
        {
            try
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() => StartTakeClock(arrivalTicks)));
            }
            catch { }
        }

        /// <summary>
        /// The first note has arrived: start the clock from the cursor. The time that
        /// passed between the note's arrival and the clock actually running is measured
        /// and added back to every later note's position, so the notes that follow are
        /// placed against the moment the first one was PLAYED, not the moment the
        /// program got round to starting.
        /// </summary>
        ///
        /// <para>With the click running (D336) the first note is taken to have been
        /// played to the click nearest it, and the clock is started against that
        /// click, so the click carries on unbroken. A note played ahead of its click
        /// holds the clock back until the click comes.</para>
        private void StartTakeClock(long firstNoteArrivalTicks)
        {
            if (!_awaitingFirstNote || _takeAnchorTimestamp != 0) return;

            var countIn = _countIn;
            if (countIn == null) { BeginTakeClock(firstNoteArrivalTicks); return; }

            // The player plays to what they HEAR, which is behind what was asked for
            // by the output delay; so the note is matched to the clicks as asked for,
            // that much earlier.
            long outputDelay = (long)(Services.SoundfontPlayer.OutputLatencyMs * Stopwatch.Frequency / 1000.0);
            long anchor = Services.Playback.CountInClick.NearestInstant(
                countIn.FirstClickTimestamp, countIn.BeatMs, _countInCursorOffsetMs, firstNoteArrivalTicks - outputDelay);
            _takeAnchorTimestamp = anchor;
            countIn.EndAfter(anchor);

            double fromClickMs = (firstNoteArrivalTicks - outputDelay - anchor) * 1000.0 / Stopwatch.Frequency;
            double waitMs = (anchor - Stopwatch.GetTimestamp()) * 1000.0 / Stopwatch.Frequency;
            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("MidiRecord",
                $"first note: {System.Math.Abs(fromClickMs):0.0} ms {(fromClickMs < 0 ? "ahead of" : "behind")} its click" +
                (waitMs > 1 ? $"; the clock waits {waitMs:0.0} ms for that click" : ""));

            if (waitMs <= 1) { BeginTakeClock(firstNoteArrivalTicks); return; }

            _takeAnchorTimer = new DispatcherTimer(DispatcherPriority.Send)
            {
                Interval = System.TimeSpan.FromMilliseconds(waitMs)
            };
            _takeAnchorTimer.Tick += (_, _) =>
            {
                _takeAnchorTimer?.Stop();
                _takeAnchorTimer = null;
                BeginTakeClock(firstNoteArrivalTicks);
            };
            _takeAnchorTimer.Start();
        }

        private void BeginTakeClock(long firstNoteArrivalTicks)
        {
            if (!_awaitingFirstNote) return;
            _awaitingFirstNote = false;
            bool againstClick = _takeAnchorTimestamp != 0;

            StartPlayback();
            StopCountIn();

            if (!_isRunning)
            {
                // Playback could not start (StartPlayback has said why on the status line).
                _takeCapture.End();
                EndTakeState();
                return;
            }

            if (againstClick)
            {
                // The clock was started where the click puts it; nothing to add back.
                _takeStartDelayMs = 0;
            }
            else
            {
                _takeStartDelayMs = System.Math.Max(0,
                    (Stopwatch.GetTimestamp() - firstNoteArrivalTicks) * 1000.0 / Stopwatch.Frequency);
                Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("MidiRecord",
                    $"first note: clock started {_takeStartDelayMs:0.0} ms after it arrived (allowed for)");
            }
            ShowLiveTake(force: true);
        }

        /// <summary>Ends a take that is still waiting for its first note. Nothing is written.</summary>
        private void CancelAwaitingFirstNote()
        {
            if (!_awaitingFirstNote) return;
            _awaitingFirstNote = false;
            _takeCapture.End();
            EndTakeState();
            UpdatePlayIconRunning();
            if (VM != null) VM.StatusText = "Take cancelled before the first note: nothing written.";
        }

        private void EndTakeState()
        {
            StopCountIn();
            _takeActive = false;
            _takeChannels = System.Array.Empty<int>();
            VM?.NotifyRecordingTake(false);
        }

        // Read on the MIDI driver's thread: touches only plain fields and the scheduler's
        // lock-free readouts. Before the clock runs, every note stands at the take's
        // start — the cursor (D329) — so a chord struck to begin a take stays one chord.
        private double TakePositionChronons()
        {
            var scheduler = _noteScheduler;
            if (scheduler == null) return _takeStartChronons;
            double chrononsPerMs = scheduler.InstantBpm * ChrononTime.CHRONONS_PER_QUARTER_NOTE / 60000.0;
            double allowanceMs = _takeStartDelayMs
                - (_takeCompensatesOutputDelay ? Services.SoundfontPlayer.OutputLatencyMs : 0);
            return System.Math.Max(_takeStartChronons, scheduler.CurrentTicks + allowanceMs * chrononsPerMs);
        }

        /// <summary>
        /// Ends the take: quantizes what was played (D327) and writes it into every
        /// channel chosen (D332) as ONE undo step, in the mode that stood when the take
        /// began (D331). Nothing played writes nothing.
        /// </summary>
        private void FinishTake(IReadOnlyList<Services.Midi.Recording.CapturedNoteEvent>? played, double takeEndChronons)
        {
            if (played == null) return;
            var channels = _takeChannels;
            var mode = _takeMode;
            EndTakeState();
            ClearLiveTake();
            var target = CurrentTakeTarget();
            if (target == null || channels.Length == 0) return;

            var log = Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent;
            try
            {
                if (played.Count == 0)
                {
                    if (VM != null) VM.StatusText = "Take ended: nothing was played, nothing written.";
                    return;
                }

                var measures = target.Measures;
                var takeMeasures = measures.Select(m =>
                {
                    var signature = SignatureOf(m, target);
                    return new Services.Midi.Recording.TakeMeasure(m.StartTime, m.Duration, signature.Numerator, signature.Denominator);
                }).ToArray();

                int leftOut = 0;
                var notes = VM?.AssetInRollIsAChant == true   // D616: a chant is monophonic
                    ? Services.Midi.Recording.TakeAssembler.AssembleMonophonic(played, takeMeasures, takeEndChronons, out leftOut)
                    : Services.Midi.Recording.TakeAssembler.Assemble(played, takeMeasures, takeEndChronons);

                var edit = Services.Editing.UndoableEdit.Begin(
                    "Record take", target.Document, measures, channels, RepaintLanesAfterTake);
                int written = 0, dropped = 0;
                foreach (int channel in channels)
                {
                    written = System.Math.Max(written,
                        Services.Midi.Recording.TakeWriter.Write(measures, channel, notes, mode, out int droppedHere));
                    dropped += droppedHere;
                }
                edit?.Commit();
                RepaintLanesAfterTake();

                string where = target.IsAsset ? "the asset" : string.Join(", ", channels.Select(c => $"Voice {c + 1}"));
                string how = mode switch
                {
                    Services.Midi.Recording.TakeWriteMode.Replace => "replacing",
                    Services.Midi.Recording.TakeWriteMode.Push => "pushing what followed later",
                    _ => "adding",
                };
                string summary = written == 0
                    ? $"Take ended: nothing could be written to {where}."
                    : $"Take recorded: {written} note{(written == 1 ? "" : "s")} written to {where} ({how}).";
                if (dropped > 0)
                    summary += $" {dropped} existing event{(dropped == 1 ? " was" : "s were")} pushed past the end and removed — Ctrl+Z brings {(dropped == 1 ? "it" : "them")} back.";
                if (leftOut > 0)
                    summary += $" {leftOut} note{(leftOut == 1 ? "" : "s")} struck together with a higher one {(leftOut == 1 ? "was" : "were")} left out: a chant holds no chords.";
                if (VM != null) VM.StatusText = summary;
                log("MidiRecord", $"{summary} {played.Count} MIDI messages received.");
            }
            catch (Exception ex)
            {
                log("MidiRecord", $"take NOT written: {ex.GetType().Name} — {ex.Message}");
            }
        }

        /// <summary>
        /// D440 third amendment (his order 2026-11-05): run by the composition save just
        /// before it writes. The bar where the last note ends is rest-filled to its bar line on
        /// every voice, and the empty bars after it are removed unless
        /// <paramref name="keepTrailingBars"/> (the Settings check box). One undo step while the
        /// piano roll is editing this composition — not while it shows an asset, since an edit
        /// begun against the composition then would empty the asset's undo history.
        /// </summary>
        public Services.Editing.CompositionEndTidy.Outcome TidyCompositionEndForSave(
            Models.Composition composition, bool keepTrailingBars)
        {
            Services.Editing.UndoableEdit? edit = null;
            if (VM != null && !VM.IsInputMode && ReferenceEquals(VM.Composition, composition)
                && composition.Measures.Count > 0)
            {
                int channelCount = composition.Measures.Max(m => m.ChannelCount);
                edit = Services.Editing.UndoableEdit.Begin(
                    "Tidy the end of the piece (save)", composition, composition.Measures.ToList(),
                    Enumerable.Range(0, channelCount), RepaintLanesAfterTake,
                    () => composition.Measures.ToList(), list => composition.RestoreMeasureList(list));
            }

            var outcome = Services.Editing.CompositionEndTidy.Apply(composition, keepTrailingBars);
            if (outcome.ChangedAnything)
            {
                edit?.Commit();
                RepaintLanesAfterTake();
                return outcome with { Undoable = edit != null };
            }
            edit?.Abandon();
            return outcome;
        }

        private void RepaintLanesAfterTake()
        {
            try
            {
                if (DeepHost == null) return;
                foreach (var noteLane in FindVisualChildren<NoteChannelLane>(DeepHost))
                    noteLane.RenderContent();
                foreach (var velocityLane in FindVisualChildren<VelocityAftertouchLane>(DeepHost))
                    velocityLane.RenderContent();
                RefreshTransportForWorkspaceChange();
            }
            catch { }
        }

        /// <summary>
        /// The MIDI page's Channels key (D332): opens, beside that key, the list of
        /// voice channels, each in its own color and marked when it is already chosen.
        /// Picking one adds it to the channels recorded into, or takes it out.
        /// </summary>
        private void OpenRecordChannelList()
        {
            if (VM == null || PianoKeypad == null) return;
            var channels = VM.RecordableChannels();
            if (channels.Count == 0)
            {
                VM.StatusText = IsWorkspaceTimelineActive
                    ? "An asset has one channel, so there is nothing to choose: Start records into it."
                    : "There is no voice channel to record into: open a composition first.";
                return;
            }

            // The keypad's own key handler is still running; open after it has finished.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var chosen = VM.RecordArmedChannels;
                var choices = channels.Select(channel =>
                {
                    var brush = new SolidColorBrush(NoteChannelColors.FillColor(channel));
                    brush.Freeze();
                    string mark = chosen.Contains(channel) ? "●" : "○";
                    return new KeypadControl.KeyChoice($"{mark}  Voice {channel + 1}", brush, channel);
                }).ToList();
                PianoKeypad.OpenChoiceList(KeypadKey.Enter, choices, value =>
                {
                    if (value is int channel) VM.ToggleRecordChannel(channel);
                });
            }));
        }

        #endregion

        /// <summary>
        /// Samples the active tempo curve into a flat yNorm array (one sample
        /// per 32nd note) for lock-free use by the scheduler thread. Returns
        /// null when playback runs at constant rate (no curve captured),
        /// matching the old per-tick evaluation's fallback. Works in both
        /// modes: asset mode samples over the workspace span, composition
        /// mode over the composition's span.
        /// </summary>
        private double[]? BuildTempoMapSnapshot(out double stepTicks)
        {
            stepTicks = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE / 8.0;
            if (_playbackTempoCurve == null || _playbackCurveComposition == null)
                return null;
            ulong total = IsWorkspaceTimelineActive
                ? (VM?.InputWorkspace?.TotalDurationChronons ?? 0)
                : (_composition?.TotalDuration ?? 0);
            if (total == 0) return null;

            long sampleCount = (long)(total / (ulong)stepTicks) + 2;
            if (sampleCount > 200_000) sampleCount = 200_000; // safety cap (~25k quarters)
            var map = new double[sampleCount];
            int measureHint = 0; // monotonic sweep: O(samples + measures)
            double fallbackY = Composition.CurveYFromTempoBpm(_playbackCurveComposition.Tempo);
            for (long i = 0; i < sampleCount; i++)
            {
                try
                {
                    var pos = StartPositionExHelpers.FromTicks(_playbackCurveComposition, (ulong)(i * stepTicks), ref measureHint);
                    map[i] = System.Math.Clamp(_playbackTempoCurve.Evaluate(pos), 0, 1);
                }
                catch { map[i] = fallbackY; } // the set tempo on the fixed 40..208 lane range
            }
            return map;
        }


        /// <summary>
        /// Scrolls so the playhead sits at the horizontal center of the viewport.
        /// Clamped at both ends: near the start the offset clamps to 0 (cursor sits
        /// left of center), and near the end it clamps to the maximum scroll so the
        /// score is right-justified and the cursor sits right of center — because
        /// there isn't enough score left to keep centering. Used by the chant
        /// "advance to next rest" jump.
        /// </summary>
        private void CenterPlayheadInViewport()
        {
            if (TimelineScrollViewer == null) return;

            double viewport = TimelineScrollViewer.ViewportWidth;
            if (viewport <= 0) return;

            double x = TicksToPixels(_playheadXTicks);
            double scrollMax = TimelineScrollViewer.ScrollableWidth;

            double target = x - viewport / 2.0;
            target = System.Math.Max(0, System.Math.Min(target, scrollMax));

            TimelineScrollViewer.ScrollToHorizontalOffset(target);
            SyncMarkerLaneToTimelineHorizontal();
        }

        private void EnsurePlayheadVisible()
        {
            if (TimelineScrollViewer == null) return;

            double x = TicksToPixels(_playheadXTicks);
            double viewport = TimelineScrollViewer.ViewportWidth;
            if (viewport <= 0) return;

            const double margin = 40;
            double left = TimelineScrollViewer.HorizontalOffset;
            double right = left + viewport;
            double scrollMax = TimelineScrollViewer.ScrollableWidth;

            if (x > right - margin)
            {
                // Playhead past right edge: scroll just enough to place it at the right margin,
                // but if the score end is already in view, don't scroll — let the cursor move to the end.
                double newLeft = x - viewport + margin;
                newLeft = System.Math.Min(newLeft, scrollMax);
                if (newLeft > left)
                {
                    TimelineScrollViewer.ScrollToHorizontalOffset(newLeft);
                    SyncMarkerLaneToTimelineHorizontal();
                }
            }
            else if (x < left + margin)
            {
                // Playhead past left edge: scroll just enough to place it at the left margin,
                // but if the score start is already in view, don't scroll — let the cursor move to the beginning.
                double newLeft = x - margin;
                newLeft = System.Math.Max(0, newLeft);
                if (newLeft < left)
                {
                    TimelineScrollViewer.ScrollToHorizontalOffset(newLeft);
                    SyncMarkerLaneToTimelineHorizontal();
                }
            }
        }

        private void DrawPianoKeyboard()
        {
            if (PianoKeysCanvas == null) return;

            if (PianoKeysCanvas.ActualHeight <= 0)
            {
                _keyboardDrawnAfterNonZeroHeight = false;
                return;
            }

            PianoKeysCanvas.Children.Clear();
            double rowH = NoteHeight * _keyboardVerticalScale;
            // The note lane's first row stands below the room above its frame; the keys
            // start at the same height (measured 2026-10-31: they stood 2 pixels high).
            double top = ChannelSetHost.LaneFrameTopMargin;

            int kbMin = _pitchFocusActive ? _pitchFocusMin : LowestMidiNote;
            int kbMax = _pitchFocusActive ? _pitchFocusMax : LowestMidiNote + TotalMidiNotes - 1;
            int kbCount = kbMax - kbMin + 1;

            double totalH = top + kbCount * rowH;
            _keyboardNaturalHeightPx = totalH;
            UpdateKeyboardCanvasHeightPadding();
            for (int i = 0; i < kbCount; i++)
            {
                int midi = kbMax - i;
                int noteInOctave = midi % 12;
                bool isBlack = BlackKeyPattern[noteInOctave];
                var rect = new Rectangle
                {
                    Width = KeyWidth,
                    Height = rowH,
                    Fill = isBlack ? new SolidColorBrush(Color.FromRgb(22, 22, 22)) : new SolidColorBrush(Color.FromRgb(230, 230, 230)),
                    Stroke = Brushes.Black,
                    StrokeThickness = 0.5,
                    // The key's MIDI note number. The keys carry no names (D421: the C
                    // labels removed at his order).
                    Tag = midi
                };
                Canvas.SetLeft(rect, 0);
                Canvas.SetTop(rect, top + i * rowH);
                PianoKeysCanvas.Children.Add(rect);
            }
        }

        // internal since 2026-09-07: the Harmonic Flow Analysis window's sync reads it to
        // stand down while the roll plays a workspace instead of the composition.
        internal bool IsWorkspaceTimelineActive => VM?.IsAssetMode == true && VM.InputWorkspace != null;

        private IReadOnlyList<Measure>? GetActiveMeasures()
        {
            if (IsWorkspaceTimelineActive && VM?.InputWorkspace != null)
            {
                return VM.InputWorkspace.Measures;
            }

            return _composition?.Measures;
        }

        private long GetActiveTimelineEnd()
        {
            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0)
            {
                return 0;
            }

            return unchecked((long)measures[^1].EndTime);
        }

        private double ConvertPositionToPixels(long absolutePosition, double? scaleOverride = null)
        {
            double pixelsPerQuarter = (scaleOverride ?? _horizontalScale) * BasePixelsPerQuarter;

            if (IsWorkspaceTimelineActive && VM?.InputWorkspace != null)
            {
                return VM.InputWorkspace.ChrononToPixel(absolutePosition, pixelsPerQuarter, VM.InputWorkspace.TicksPerQuarterNote);
            }

            // Composition positions are in CHRONONS (measure grid + note times are
            // chronons), so the horizontal scale is pixels-per-chronon, NOT pixels-per-
            // MIDI-tick. Dividing by TicksPerQuarterNote (480) here made the pixel/playhead
            // grid ~1e9× too large (an 11.7-trillion-pixel content host), which scrolled the
            // score off-screen during playback. Matches NoteChannelLane's pxPerChronon.
            double pixelsPerChronon = pixelsPerQuarter / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            return absolutePosition * pixelsPerChronon;
        }

        private void DrawLaneBars()
        {
            if (TopLaneCanvas == null || MarkerBarsCanvas == null)
            {
                return;
            }

            TopLaneCanvas.Children.Clear();
            MarkerBarsCanvas.Children.Clear();

            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0)
            {
                return;
            }

            double contentWidth = ConvertPositionToPixels(GetActiveTimelineEnd());
            contentWidth = System.Math.Ceiling(System.Math.Max(1, contentWidth));

            double topOriginPx = GetTopLaneOriginPx();
            double markerOriginPx = GetMarkerLaneOriginPx();

            TopLaneCanvas.Width = contentWidth;
            if (MarkerLaneCanvas != null)
            {
                MarkerLaneCanvas.Width = contentWidth;
            }

            double ht = TopLaneCanvas.Height;
            double hm = MarkerBarsCanvas.Height;
            // D480: the EditSpan's yellow band goes in first, so the bar lines, the marker
            // triangles and the playhead all draw over it.
            DrawEditSpanBackground(markerOriginPx, hm);
            // D551: the bar line where a section or subsection of the sketch begins is blue.
            var sectionStarts = SectionStartTimes();
            // D594: the time signature stands beside the measure number where it begins.
            var signaturesBeginning = MeasureLaneText.Beginning(measures);
            var laneEntries = new List<MeasureLaneEntry>(measures.Count);
            for (int i = 0; i < measures.Count; i++)
            {
                var measure = measures[i];
                // On the map (his orders 2026-10-14) a bar line stands at every measure
                // once a measure is wider than 20 pixels, else only at measure 1 and
                // every tenth; a number stands only at measure 1 and every tenth either way.
                // A section's first bar line stands on the map whatever its number.
                double barWidthPx = ConvertPositionToPixels(unchecked((long)measure.Duration));
                // D568: at the ordinary zoom, as often as the Settings window's Bar numbers list
                // says when its "Also in the piano roll" box is ticked (every bar otherwise).
                bool numbered = _overviewZoom
                    ? NoteChannelLane.IsOverviewMeasureNumber(measure.MeasureNumber)
                    : Zylafaun.Services.Settings.BarNumbering.ShowsInPianoRoll(measure.MeasureNumber);
                bool sectionStart = sectionStarts.Contains(measure.StartTime);

                double contentX = ConvertPositionToPixels(unchecked((long)measure.StartTime));

                double xTop = contentX - topOriginPx;
                double xMarker = contentX - markerOriginPx;

                if (numbered || signaturesBeginning[i] != null)
                    laneEntries.Add(new MeasureLaneEntry(xTop, numbered ? measure.MeasureNumber.ToString() : null,
                        signaturesBeginning[i]?.ToString()));

                if (_overviewZoom && !sectionStart && !NoteChannelLane.IsOverviewBarLineDrawn(measure.MeasureNumber, barWidthPx)) continue;

                TopLaneCanvas.Children.Add(new Line
                {
                    X1 = xTop,
                    X2 = xTop,
                    Y1 = 0,
                    Y2 = ht,
                    Stroke = sectionStart ? NoteChannelLane.SectionStartLineBrush : new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                    StrokeThickness = sectionStart ? NoteChannelLane.SectionStartLineThickness : 1
                });
                MarkerBarsCanvas.Children.Add(new Line
                {
                    X1 = xMarker,
                    X2 = xMarker,
                    Y1 = 0,
                    Y2 = hm,
                    Stroke = sectionStart ? NoteChannelLane.SectionStartLineBrush : new SolidColorBrush(Color.FromRgb(130, 130, 130)),
                    StrokeThickness = sectionStart ? NoteChannelLane.SectionStartLineThickness : 1
                });
            }

            foreach (var text in MeasureLaneText.Place(laneEntries, MeasureLaneTextWidth))
            {
                var label = MeasureLaneTextBlock(text.Text,
                    text.IsTimeSignature ? SketchView.SignatureTextBrush : _measureNumberBrush);
                TopLaneCanvas.Children.Add(label);
                Canvas.SetLeft(label, text.X);
                Canvas.SetTop(label, 2);
            }

            double endXTop = TopLaneCanvas.Width - topOriginPx;
            TopLaneCanvas.Children.Add(new Line
            {
                X1 = endXTop,
                X2 = endXTop,
                Y1 = 0,
                Y2 = ht,
                Stroke = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                StrokeThickness = 1
            });

            double endXMarker = MarkerBarsCanvas.Width - markerOriginPx;
            MarkerBarsCanvas.Children.Add(new Line
            {
                X1 = endXMarker,
                X2 = endXMarker,
                Y1 = 0,
                Y2 = hm,
                Stroke = new SolidColorBrush(Color.FromRgb(130, 130, 130)),
                StrokeThickness = 1
            });

            DrawMarkerTriangles();
        }

        private static readonly Brush _measureNumberBrush = CreateFrozenBrush(Color.FromRgb(200, 200, 200));

        /// <summary>A text of the measure-number lane: a measure's number, or the time signature that begins there.</summary>
        private static TextBlock MeasureLaneTextBlock(string text, Brush color) => new()
        {
            Text = text,
            Foreground = color,
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            IsHitTestVisible = false
        };

        /// <summary>The width <paramref name="text"/> takes in the measure-number lane.</summary>
        private static double MeasureLaneTextWidth(string text)
        {
            var block = MeasureLaneTextBlock(text, _measureNumberBrush);
            block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return block.DesiredSize.Width;
        }

        /// <summary>
        /// Renders the context/meta markers of the active document as downward triangles in the TOP half
        /// of the marker band (the playhead grip owns the bottom half; the divider at y=<see cref="HandleHeight"/>
        /// is invisible). Fill follows each marker's score-visibility DataTag: score-visible →
        /// bright green, meta → sky blue (D550 first amendment). Rendering only for now; focus filtering, selection, and the info lane
        /// are a later increment. See CONTEXT_META_MARKERS_DESIGN.md §6.
        /// </summary>
        private void DrawMarkerTriangles()
        {
            if (MarkerTrianglesCanvas == null) return;
            MarkerTrianglesCanvas.Children.Clear();

            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0) return;

            if (MarkerLaneCanvas != null) MarkerTrianglesCanvas.Width = MarkerLaneCanvas.Width;
            double markerOriginPx = GetMarkerLaneOriginPx();

            // The playhead grip's height, in the top half: base at y=0, point down at the invisible
            // divider (y=HandleHeight); narrower than the grip (D550), so the point is about 41
            // degrees. All channels' markers are shown (the unfocused state); Alt-click focus
            // filtering comes with the interaction increment.
            // D550 integration of D551: where triangles share a place, the section starts lie
            // under the rest, so an edit marker standing on a section's first bar line stays seen
            // and clickable (the blue bar line still shows the section there); the selected
            // marker is drawn last, over every other.
            foreach (var marker in measures.SelectMany(m => m.GetAllEvents()).OfType<ChronLine>()
                                           .Where(ShowsInMarkerLane)
                                           .OrderBy(m => ReferenceEquals(m, _selectedMarker) ? 2 : m is ZySectionStart ? 0 : 1))
            {
                double contentX = ConvertPositionToPixels(unchecked((long)marker.AbsoluteStartTime));
                double x = contentX - markerOriginPx;

                bool selected = ReferenceEquals(marker, _selectedMarker);
                var tri = new Polygon
                {
                    Points = new PointCollection(new[]
                    {
                        new Point(x - MarkerTriangleWidth / 2, 0),
                        new Point(x + MarkerTriangleWidth / 2, 0),
                        new Point(x, HandleHeight)
                    }),
                    Fill = MarkerLaneBrush(marker),
                    // Default: thin dark outline for legibility on white. Selected: bold magenta outline.
                    Stroke = selected ? _markerSelectedStroke : _markerTriangleStroke,
                    StrokeThickness = selected ? 2.0 : 0.75,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Tag = marker
                };
                tri.MouseLeftButtonDown += MarkerTriangle_MouseLeftButtonDown;
                MarkerTrianglesCanvas.Children.Add(tri);
            }

            // D480 fifth amendment: the chevron of a span being marked, over everything here.
            DrawEditSpanChevron(markerOriginPx);
        }

        /// <summary>
        /// Whether a marker gets a triangle in the MarkerLane.
        ///
        /// The lane used to draw every <see cref="ChronLine"/> in the piece without
        /// asking. Nothing chose to put harmonic tension there: the analyzer writes one
        /// <see cref="ZyHarmonicTension"/> per distinct onset of an audited piece, that
        /// type inherits from ChronLine, and drawing everything therefore drew one
        /// triangle per onset — a solid row of them carrying a number none of them
        /// shows. His ruling of 2026-08-08: they do not belong there.
        ///
        /// The measurement itself is untouched. ZyHarmonicTension is still derived at
        /// piece assembly and still read by the analyzer surfaces; only its triangle in
        /// this lane is withheld.
        /// </summary>
        private static bool ShowsInMarkerLane(ChronLine marker) => marker is not ZyHarmonicTension;

        // Shared outline brush for marker triangles (frozen once).
        private static readonly Brush _markerTriangleStroke = CreateFrozenBrush(Color.FromRgb(0x33, 0x33, 0x33));

        // Bold outline for the selected marker triangle (magenta, matching the transport accent).
        private static readonly Brush _markerSelectedStroke = CreateFrozenBrush(Color.FromRgb(0xFF, 0x00, 0xFF));

        // The currently selected MarkerLane marker, if any. Left/Right arrows walk the selection.
        private ChronLine? _selectedMarker;

        private static Brush CreateFrozenBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        /// <summary>Marker-triangle fill for the MarkerLane — the view-side mapping of the model's
        /// <see cref="ScoreColor"/> token: score-visible → bright green, meta → sky blue. Yellow is the edit span's alone (D550 first amendment).</summary>
        internal static Brush MarkerLaneBrush(ChronLine marker)
        {
            ScoreColor color = marker.Visibility?.Color ?? ScoreColor.ScoreGreen;
            Color rgb = color == ScoreColor.MetaSkyBlue
                ? Color.FromRgb(0x56, 0xB6, 0xE8)   // sky blue (meta)
                : Color.FromRgb(0x00, 0xFF, 0x00);  // bright green (score-visible)
            var brush = new SolidColorBrush(rgb);
            brush.Freeze();
            return brush;
        }

        /// <summary>Click a marker triangle to select it (bold magenta outline). Handled so the click does
        /// not fall through to the marker lane's playhead-set. Focus moves here so Left/Right arrows walk
        /// the selection. Rendering/selection only — the info lane and edit/delete are a later increment.</summary>
        private void MarkerTriangle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is Polygon p && p.Tag is ChronLine marker)
            {
                Focus();
                e.Handled = true;
                // D542 second amendment: with every note of a tuplet selected, a click on its brace
                // (either of its two marks here) removes the tuplet, after asking.
                if (marker is ZyTuplet tupletMark && TryRemoveSelectedTupletByBrace(tupletMark)) return;
                SetSelectedMarker(marker);
            }
        }

        /// <summary>
        /// D542 second amendment (his words 2026-11-22: "The other way of removing a tuplet should be
        /// by selecting all the notes in the tuplet and then selecting the brace"): when a lane has
        /// selected exactly the members of the tuplet <paramref name="mark"/> belongs to, a click on
        /// the mark asks (Remove / Cancel, the deletion box) and, on Remove, the tuplet goes and one
        /// rest of its whole length stands in its place. True when the click was taken here, asked
        /// and answered either way; false leaves it to select the marker as before.
        /// </summary>
        private bool TryRemoveSelectedTupletByBrace(ZyTuplet mark)
        {
            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.SelectedWholeTuplet() is not { } group) continue;
                if (!ReferenceEquals(group.Open, mark) && !ReferenceEquals(group.Close, mark)) continue;

                if (ConfirmAndRemoveTuplet(lane, group, Window.GetWindow(this)))
                    SetSelectedMarker(null);
                return true;
            }
            return false;
        }

        /// <summary>
        /// D542 second amendment: asks (Remove / Cancel, the deletion box) and, on Remove, the
        /// tuplet goes and one rest of its whole length stands in its place. True when removed.
        /// D562: the Notation's click on the tuplet's bracket comes here too.
        /// </summary>
        internal static bool ConfirmAndRemoveTuplet(Controls.NoteChannelLane lane, Services.Editing.TupletGroups.Group group, Window? owner)
        {
            bool remove = Zylafaun.Views.Dialogs.MessageBoxLite.ShowConfirmOverride(
                $"Remove this tuplet ({group.Ratio})? Its {group.Members.Count} members go, and one rest of the same length stands in their place.",
                "Remove tuplet",
                owner,
                overrideButtonText: "Remove",
                cancelButtonText: "Cancel",
                mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.DeletionWarning);
            if (remove) lane.RemoveTuplet(group);
            return remove;
        }

        /// <summary>D542 second amendment: a key with one whole tuplet selected; see <see cref="Controls.NoteChannelLane.TryReplaceSelectedTuplet"/>.</summary>
        private bool ReplaceSelectedWholeTuplet(MetricLength length, PianoRollViewModel.RestKeyTarget target)
        {
            foreach (var lane in FindVisualChildren<Controls.NoteChannelLane>(DeepHost))
            {
                if (lane.TryReplaceSelectedTuplet(length, target)) return true;
            }
            return false;
        }

        /// <summary>Markers currently shown in the lane, in chronological order (by absolute chronon).</summary>
        private System.Collections.Generic.List<ChronLine> ShownMarkersInOrder()
        {
            var measures = GetActiveMeasures();
            if (measures == null) return new System.Collections.Generic.List<ChronLine>();
            return measures.SelectMany(m => m.GetAllEvents()).OfType<ChronLine>()
                .Where(ShowsInMarkerLane)
                .OrderBy(m => m.AbsoluteStartTime).ToList();
        }

        /// <summary>Move the marker selection to the previous/next marker chronologically (clamped at the
        /// ends). With nothing selected, a first press picks the first (Right) or last (Left) marker.</summary>
        private void MoveMarkerSelection(int dir)
        {
            var ordered = ShownMarkersInOrder();
            if (ordered.Count == 0) return;
            int idx = _selectedMarker != null ? ordered.FindIndex(m => ReferenceEquals(m, _selectedMarker)) : -1;
            int next = idx < 0 ? (dir > 0 ? 0 : ordered.Count - 1) : System.Math.Clamp(idx + dir, 0, ordered.Count - 1);
            SetSelectedMarker(ordered[next]);
        }

        /// <summary>A friendly kind name for a marker, for confirmations and (later) the info lane.</summary>
        private static string MarkerDisplayName(ChronLine m) => m switch
        {
            ZyTimeSignature => "time signature",
            ZyKeySignature => "key signature",
            ZyTempoChange => "tempo",
            ZyClef => "clef",
            ZyStyleChange => "style change",
            ZyTuplet => "tuplet",
            ZySlur => "slur",
            ZyHairpin => "hairpin",
            ZyOttava => "ottava",
            ZyPedal => "pedal",
            ZySectionStart => "section start",
            _ => "marker"
        };

        /// <summary>Deletes the selected marker after a fail-safe deletion warning (the custom
        /// MessageBoxLite in red DeletionWarning mode). Shared by the Delete key and, later, the info-lane
        /// Delete button. No-op if nothing is selected or the user does not confirm.</summary>
        private void DeleteSelectedMarker()
        {
            var marker = _selectedMarker;
            if (marker == null) return;

            // D551: a section start is made from the Sketch; it is not deleted here.
            if (marker is ZySectionStart sectionStart)
            {
                try
                {
                    Zylafaun.Views.Dialogs.MessageBoxLite.Show(
                        $"This marks where {sectionStart.PathText} begins. It is made from the Sketch's sections and the bars they hold: " +
                        "it moves and goes with them, and is not deleted here.",
                        "Section start", Window.GetWindow(this),
                        mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.Informational);
                }
                catch { }
                return;
            }

            // D408 seventh amendment: a mode's marker stands on every staff of a modal piece,
            // so it goes from every staff at that instant.
            var composition = VM is { IsAssetMode: false } vm ? vm.Composition : null;
            bool modal = composition != null && marker is ZyKeySignature { Signature: LetteredModeSignature };

            // D599 first amendment: a style changed on several staves at once is one change.
            var style = composition != null ? marker as ZyStyleChange : null;
            int styleStaves = style != null ? Services.Editing.StyleChanges.Together(composition!, style).Count : 0;

            bool confirmed = Zylafaun.Views.Dialogs.MessageBoxLite.ShowConfirmOverride(
                $"Delete this {MarkerDisplayName(marker)} marker?"
                    + (modal ? " A modal piece shares its mode on every staff: the same marker goes from every staff." : string.Empty)
                    + (styleStaves > 1 ? $" The style changes here on {styleStaves} staves: the change goes from all of them." : string.Empty),
                "Delete marker",
                Window.GetWindow(this),
                overrideButtonText: "Delete",
                cancelButtonText: "Cancel",
                mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.DeletionWarning);

            if (!confirmed) return;

            // One undo step, and in the composition a change not yet saved (2026-12-13: until then
            // a deleted marker could not be brought back with Ctrl+Z).
            if (VM is { } owner && owner.ActiveDocument() is { } document && GetActiveMeasures() is { } measures)
            {
                int gone = style != null
                    ? Services.Editing.StyleChanges.Delete(composition!, style, owner.NotifyMarkersChanged)
                    : Services.Editing.MarkerEdits.Delete(document, measures, composition, marker, owner.NotifyMarkersChanged);
                if (gone > 1 && style == null)
                    TraceLogger.LogInspectorEvent("MarkerLane",
                        $"Mode marker at chronon {marker.AbsoluteStartTime} deleted on {gone - 1} other staves too (a modal piece shares its mode).");
                SetSelectedMarker(null);
                owner.NotifyMarkersChanged();
            }
        }

        /// <summary>The single seam for changing marker selection: assigns it, refreshes the quick-info
        /// lane (open/close + content), and redraws the triangles. Every selection change routes here so
        /// the info lane can never fall out of step with the highlighted triangle.</summary>
        private void SetSelectedMarker(ChronLine? marker)
        {
            _selectedMarker = marker;
            RefreshMarkerInfoLane();
            DrawMarkerTriangles();
        }

        /// <summary>Opens the quick-info lane on the selected marker (name + function description), or
        /// collapses it when nothing is selected. The lane's row is Auto, so collapsing it reclaims the
        /// space and lifts the piano roll back up.</summary>
        private void RefreshMarkerInfoLane()
        {
            if (MarkerInfoLane == null) return;
            if (_selectedMarker == null)
            {
                MarkerInfoLane.Visibility = Visibility.Collapsed;
                return;
            }
            string name = MarkerDisplayName(_selectedMarker);
            if (name.Length > 0) name = char.ToUpperInvariant(name[0]) + name.Substring(1);
            // A marker carrying an editable value shows it beside its kind name, so the
            // value set through [Edit] is visible without reopening the dialog.
            if (_selectedMarker is ZyKeySignature keyMarker)
                name += " — " + Views.Dialogs.KeySignatureMarkerDialog.DisplayText(keyMarker.Signature);
            if (_selectedMarker is ZyStyleChange styleMarker)
                name = "Style — " + Services.Editing.ScoreStyles.NameOf(styleMarker.StyleId, VM is { IsAssetMode: false } roll ? roll.Composition : null);
            // D551: a section start names the members in force from it.
            if (_selectedMarker is ZySectionStart sectionStart)
                name += " — " + sectionStart.PathText;
            MarkerInfoName.Text = name;
            MarkerInfoDesc.Text = MarkerFunctionDescription(_selectedMarker);
            // A section start comes from the Sketch: nothing to edit or delete here.
            bool fromSketch = _selectedMarker is ZySectionStart;
            MarkerEditButton.IsEnabled = !fromSketch;
            MarkerDeleteButton.IsEnabled = !fromSketch;
            MarkerInfoLane.Visibility = Visibility.Visible;
        }

        /// <summary>A one-line plain description of what a marker kind does, shown in the info lane.</summary>
        private static string MarkerFunctionDescription(ChronLine m) => m switch
        {
            ZyTimeSignature => "Sets the metre from this point.",
            ZyKeySignature => "Sets the key, chant mode or atonal context from this point.",
            ZyTempoChange => "Changes the tempo from this point.",
            ZyClef => "Sets the reading clef from this point.",
            ZyStyleChange => "Sets the style from this point.",
            ZyTuplet => "Tuplet span endpoint (gesture-created on a note).",
            ZySlur => "Phrase-structural slur span.",
            ZyHairpin => "Dynamic hairpin span (crescendo / diminuendo).",
            ZyOttava => "Octave-transposition span.",
            ZyPedal => "Sustain-pedal span.",
            ZySectionStart s => SectionStartDescription(s),
            _ => "Context / meta marker."
        };

        /// <summary>
        /// D551: what a section start says in the info lane — which members of the sketch begin
        /// here, and within which they stand ("Here begin the section First theme and its
        /// subsection a, within the division Exposition."), then where it comes from.
        /// </summary>
        internal static string SectionStartDescription(ZySectionStart s)
        {
            int count = s.Path.Count;
            int begins = Math.Clamp(s.Begins, 0, count);
            string Named(int i) => (i < s.PathKinds.Count ? s.PathKinds[i] + " " : "") + s.Path[i];
            var beginning = Enumerable.Range(count - begins, begins).Select(i => "the " + Named(i)).ToList();
            var within = Enumerable.Range(0, count - begins).Select(i => "the " + Named(i)).ToList();
            string Join(List<string> words) => words.Count <= 1
                ? string.Join("", words)
                : string.Join(", ", words.Take(words.Count - 1)) + " and " + words[^1];
            string text = beginning.Count == 0
                ? "A section start."
                : $"Here {(beginning.Count == 1 ? "begins" : "begin")} {Join(beginning)}"
                  + (within.Count > 0 ? $", within {string.Join(", ", within)}." : ".");
            return text + " Made from the Sketch: it moves and goes with its sections.";
        }

        private void MarkerDeleteButton_Click(object sender, RoutedEventArgs e) => DeleteSelectedMarker();

        /// <summary>[Edit] opens the per-kind value dialog where a marker's value is set (4/4 vs 3/4,
        /// D minor, ♩=120, tuplet ratio…). Built so far: the key signature
        /// (<see cref="Views.Dialogs.KeySignatureMarkerDialog"/>) and the style
        /// (<see cref="Views.Dialogs.StyleChangeMarkerDialog"/>). The remaining kinds log the
        /// intent so the seam stays exercised until their dialogs are built.</summary>
        private void MarkerEditButton_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedMarker == null) return;

            if (_selectedMarker is ZyKeySignature keyMarker)
            {
                var dlg = new Views.Dialogs.KeySignatureMarkerDialog(keyMarker.Signature)
                {
                    Owner = Window.GetWindow(this)
                };
                if (dlg.ShowDialog() == true)
                {
                    // D408 seventh amendment (his rule 2026-11-22): in a modal piece every
                    // staff shares the mode, so a chant mode — or any key set where the staves
                    // stand in one — goes on every pitched staff at that instant.
                    if (VM is not { } owner || owner.ActiveDocument() is not { } document) return;
                    var composition = owner.IsAssetMode ? null : owner.Composition;
                    // D399 eighth amendment: a staff in the middle of a note or a rest there takes
                    // the key at its next one, if the user agrees; else nothing is changed.
                    if (composition != null)
                    {
                        var held = Services.Editing.MarkerEdits.StavesTakingItLater(composition, keyMarker, dlg.Result);
                        if (held.Count > 0 && !Views.Dialogs.BarSignatureEditDialog.AskAboutHeldStaves(
                                Services.Editing.KeyChangePoints.Question(composition, keyMarker.AbsoluteStartTime, held, dlg.Result,
                                    "At the place of this key"), Window.GetWindow(this)))
                            return;
                    }
                    // D592 second amendment: another mode standing there by an attribute.
                    var met = composition == null ? null : Services.Editing.MarkerEdits.ModeMet(composition, keyMarker, dlg.Result);
                    if (met != null && !Views.Dialogs.BarSignatureEditDialog.AskAboutStandingMode(met,
                            $"the key signature at measure {Services.Editing.KeyChangePoints.MeasureNumberAt(composition!, keyMarker.AbsoluteStartTime)}",
                            Window.GetWindow(this)))
                        return;
                    // One undo step, and in the composition a change not yet saved.
                    int shared = Services.Editing.MarkerEdits.ChangeKey(document, composition, keyMarker, dlg.Result, owner.NotifyMarkersChanged, met);
                    TraceLogger.LogInspectorEvent("MarkerLane",
                        $"Key signature at chronon {keyMarker.AbsoluteStartTime} set to {Views.Dialogs.KeySignatureMarkerDialog.DisplayText(dlg.Result)}"
                        + (shared > 0 ? $", and on {shared} other staves (a modal piece shares its mode)." : ".")
                        + (met != null ? " " + met.Outcome : ""));
                    RefreshMarkerInfoLane();
                    VM?.NotifyMarkersChanged();
                }
                return;
            }

            if (_selectedMarker is ZyStyleChange styleMarker)
            {
                if (VM is not { IsAssetMode: false, Composition: { } composition } owner) return;
                var dlg = new Views.Dialogs.StyleChangeMarkerDialog(composition, styleMarker) { Owner = Window.GetWindow(this) };
                if (dlg.ShowDialog() != true || dlg.Result is not int picked || picked == styleMarker.StyleId) return;
                ulong at = styleMarker.AbsoluteStartTime;
                int channel = styleMarker.Channel;
                int changed = Services.Editing.StyleChanges.ChangeTo(composition, styleMarker, picked, owner.NotifyMarkersChanged);
                TraceLogger.LogInspectorEvent("MarkerLane",
                    $"Style at chronon {at} set to {Services.Editing.ScoreStyles.NameOf(picked, composition)} on {changed} staves.");
                // The change standing there now, selected in the old one's place; none when the
                // style picked is the one before it.
                SetSelectedMarker(ShownMarkersInOrder().OfType<ZyStyleChange>()
                    .FirstOrDefault(m => m.AbsoluteStartTime == at && m.Channel == channel));
                owner.NotifyMarkersChanged();
                return;
            }

            TraceLogger.LogInspectorEvent("MarkerLane",
                $"[Edit] requested for {MarkerDisplayName(_selectedMarker)} marker — per-kind value dialog not yet built.");
        }

        private void SyncMarkerLaneToTimelineHorizontal()
        {
            if (TimelineScrollViewer == null) return;
            SyncMarkerLanesToOffset(TimelineScrollViewer.HorizontalOffset);
        }

        private void SyncMarkerLanesToOffset(double ox)
        {
            // Mutate the existing transforms instead of allocating new ones —
            // this runs on every scroll change / playback frame.
            if (MarkerLaneCanvas != null)
            {
                if (MarkerLaneCanvas.RenderTransform is TranslateTransform mt) mt.X = -ox;
                else MarkerLaneCanvas.RenderTransform = new TranslateTransform(-ox, 0);
            }
            if (TopLaneCanvas != null)
            {
                if (TopLaneCanvas.RenderTransform is TranslateTransform tt) tt.X = -ox;
                else TopLaneCanvas.RenderTransform = new TranslateTransform(-ox, 0);
            }
        }

        /// <summary>
        /// Slides the timeline content to <paramref name="virtualOffset"/> via
        /// RenderTransform (no layout), keeping marker lanes and lane headers
        /// in step. Engaged lazily on the first locked-mode frame.
        /// </summary>
        private void ApplyPlaybackScroll(double virtualOffset)
        {
            if (TimelineScrollViewer == null || TimelineContentHost == null) return;
            if (!_transformScrollActive)
            {
                _playbackScrollBaseOffset = TimelineScrollViewer.HorizontalOffset;
                _playbackScrollTransform = TimelineContentHost.RenderTransform as TranslateTransform;
                if (_playbackScrollTransform == null)
                {
                    _playbackScrollTransform = new TranslateTransform();
                    TimelineContentHost.RenderTransform = _playbackScrollTransform;
                }
                _transformScrollActive = true;
            }
            _playbackScrollTransform!.X = -(virtualOffset - _playbackScrollBaseOffset);
            SyncMarkerLanesToOffset(virtualOffset);
            DeepHost?.SetPlaybackScrollOffset(virtualOffset);
        }

        /// <summary>
        /// Ends transform scrolling by writing the virtual offset back into
        /// the ScrollViewer as a real scroll (one layout pass; ScrollChanged
        /// then resyncs marker lanes and lane headers from the true offset).
        /// </summary>
        private void CommitPlaybackScroll()
        {
            if (!_transformScrollActive) return;
            _transformScrollActive = false;
            double finalOffset = _playbackScrollBaseOffset - (_playbackScrollTransform?.X ?? 0);
            if (_playbackScrollTransform != null) _playbackScrollTransform.X = 0;
            TimelineScrollViewer?.ScrollToHorizontalOffset(finalOffset);
        }

        private void PositionPlayheadByTicks(double absoluteTicks, double? effectiveScrollOffset = null)
        {
            _playheadXTicks = System.Math.Max(0, absoluteTicks);
            UpdateMeasureBeatDisplay(_playheadXTicks);
            // Keep the VM's cursor position current so a master marker can be dropped at the cursor.
            if (VM != null) VM.CursorChronon = (ulong)System.Math.Max(0, _playheadXTicks);
            double contentX = ConvertPositionToPixels((long)_playheadXTicks);
            double contentWidth = 0;
            if (IsWorkspaceTimelineActive && VM?.InputWorkspace != null)
            {
                contentWidth = ConvertPositionToPixels((long)VM.InputWorkspace.TotalDurationChronons);
            }
            else if (_composition != null && _composition.Measures.Count > 0)
            {
                contentWidth = TicksToPixels(_composition.Measures.Last().EndTime);
            }
            double clamped = System.Math.Max(0, System.Math.Min(contentX, System.Math.Max(0, contentWidth - 1)));
            UpdatePlayheadVisualsAtContentX(clamped, effectiveScrollOffset);
            DeepHost?.SetCursorQuarters(PlayheadToQuarters());
            UpdateTimeSignatureDisplay();
        }

        private void UpdateTimeSignatureDisplay()
        {
            try
            {
                if (TimeSigNumerator == null || TimeSigDenominator == null) return;

                Models.TimeSignature? sig = null;

                if (IsWorkspaceTimelineActive && VM?.InputWorkspace?.Meter is { } wsMeter)
                {
                    sig = wsMeter.Signature;
                }
                else if (_composition != null && _composition.Measures.Count > 0)
                {
                    ulong t = (ulong)System.Math.Max(0, _playheadXTicks);
                    Models.Measure? hit = null;
                    foreach (var m in _composition.Measures)
                    {
                        if (t >= m.StartTime && t < m.EndTime) { hit = m; break; }
                    }
                    hit ??= _composition.Measures.Last();
                    if (Models.MeterLookup.SharedMeter(hit) is { } hitMeter) sig = hitMeter.Signature;
                }

                var s = sig ?? new Models.TimeSignature(4, 4);
                TimeSigNumerator.Text = s.BeatsPerMeasure.ToString();
                TimeSigDenominator.Text = s.BeatUnit.ToString();
            }
            catch { }
        }

        private double PlayheadToQuarters()
        {
            if (IsWorkspaceTimelineActive)
                return _playheadXTicks / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            double ppq = System.Math.Max(1.0, _composition?.TicksPerQuarterNote ?? 480);
            return _playheadXTicks / ppq;
        }

        private void DrawPlayheadStartExLabel()
        {
            if (VM == null || !VM.ShowStartExDebug || _composition == null) { ClearStartExLabel(); return; }
            double x = TicksToPixels(_playheadXTicks);
            var sp = StartPositionExHelpers.FromTicks(_composition, unchecked((ulong)(long)_playheadXTicks));
            string text = $"m{sp.MeasureNumber}:{sp.BeatNumber}" + (sp.FractionNumerator == 0 ? string.Empty : $"+{sp.FractionNumerator}/{sp.FractionDenominator}");
            if (_startExOverlay == null)
            {
                _startExOverlay = new TextBlock { Foreground = Brushes.Magenta, FontSize = 10, FontWeight = FontWeights.SemiBold, Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), Padding = new Thickness(2, 0, 2, 0) };
                TopLaneCanvas.Children.Add(_startExOverlay);
            }
            _startExOverlay.Text = text;

            double topOriginPx = GetTopLaneOriginPx();
            Canvas.SetLeft(_startExOverlay, System.Math.Max(0, (x - topOriginPx) + 6));
            Canvas.SetTop(_startExOverlay, 2);
        }

        private void ClearStartExLabel()
        {
            if (_startExOverlay != null)
            {
                TopLaneCanvas.Children.Remove(_startExOverlay);
                _startExOverlay = null;
            }
        }

        /// <summary>
        /// D551 (his order 2026-11-26): the composition's section starts — the context markers
        /// where the sketch's sections and subsections begin — are put in step with the sketch
        /// and the bars before the roll is drawn, so a bar added, removed or moved here, an undo,
        /// or a piece just opened shows them where they now belong. Composition mode only; an
        /// asset has no sketch.
        /// </summary>
        private void RefreshSectionStarts()
        {
            if (IsWorkspaceTimelineActive || _composition == null) return;
            try
            {
                if (!Services.Editing.SectionStartMarkers.Refresh(_composition)) return;
                TraceLogger.LogInspectorEvent("MarkerLane",
                    $"Section starts put in step with the sketch: {Services.Editing.SectionStartMarkers.Present(_composition).Count}.");
                if (_selectedMarker is ZySectionStart) SetSelectedMarker(null);   // the one selected was made again
                VM?.NotifyMarkersChanged();
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("MarkerLane", $"Section starts not put in step: {ex.Message}");
            }
        }

        /// <summary>The instants the section starts stand at (D551), for the blue bar lines;
        /// none in an asset.</summary>
        private HashSet<ulong> SectionStartTimes()
        {
            if (IsWorkspaceTimelineActive || _composition == null) return new HashSet<ulong>();
            return new HashSet<ulong>(Services.Editing.SectionStartMarkers.Times(_composition));
        }

        private IReadOnlyList<double>? BuildMeasurePositions01()
        {
            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0)
            {
                return null;
            }

            double total = System.Math.Max(1.0, (double)measures[^1].EndTime);
            var positions = new List<double>(measures.Count);
            foreach (var measure in measures)
            {
                double normalized = System.Math.Clamp(((double)measure.StartTime) / total, 0.0, 1.0);
                positions.Add(normalized);
            }

            return positions;
        }

        private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) yield break;
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T t) yield return t;
                foreach (var inner in FindVisualChildren<T>(child)) yield return inner;
            }
        }

        private double GetPixelsPerTickSafe()
        {
            // Composition timeline is in CHRONONS, so this is pixels-per-chronon (not
            // per MIDI tick). See ConvertPositionToPixels for why using 480 broke playback.
            //
            // His report 2026-11-12 ("It always places the end some measures back ...
            // clicking in the cursor lane doesn't bring the cursor to the click point"):
            // this used to be held at no less than 1e-12. A quarter note is some 3.1e13
            // chronons, so 1e-12 pixels per chronon is 30.8 pixels per quarter — the
            // 38.5% zoom. Below that zoom every click on the cursor lane (the playhead,
            // the edit span's ends) was read as if the roll stood at 38.5% while it was
            // drawn at the real zoom, so a click at the end of bar 21 at 34% became bar
            // 19 and a half. Only a scale of nothing is guarded now.
            double perChronon = PixelsPerChrononAt(_horizontalScale);
            return perChronon > 0 && double.IsFinite(perChronon) ? perChronon : PixelsPerChrononAt(MinScaleHorizontal);
        }

        private double TicksToPixels(double ticks)
        {
            if (IsWorkspaceTimelineActive && VM?.InputWorkspace != null)
                return ConvertPositionToPixels((long)ticks);
            return ticks * GetPixelsPerTickSafe();
        }

        private double PixelsToTicks(double pixels)
        {
            if (IsWorkspaceTimelineActive && VM?.InputWorkspace != null)
            {
                double pixelsPerQuarter = _horizontalScale * BasePixelsPerQuarter;
                return (double)VM.InputWorkspace.PixelToChronon(pixels, pixelsPerQuarter, VM.InputWorkspace.TicksPerQuarterNote);
            }
            return pixels / GetPixelsPerTickSafe();
        }

        private void UpdateZoomDisplay()
        {
            ZoomHorizontalText.Text = $"H-Zoom: {_horizontalScale * 100:F0}%";
            ZoomVerticalText.Text = "V-Zoom: lane-local (E+Wheel)";
        }

        private void RenderComposition()
        {
            RefreshSectionStarts();
            SetZoomForMaterial();   // D617
            UpdateOverviewMode();
            DrawLaneBars();
            UpdateZoomDisplay();
            EnsureRollBackground();
            if (DeepHost != null)
            {
                DeepHost.PixelsPerUnit = _horizontalScale * BasePixelsPerQuarter;
                DeepHost.MeasurePositions01 = BuildMeasurePositions01();
                var measurePositions = DeepHost.MeasurePositions01;
                double ppu = DeepHost.PixelsPerUnit;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    foreach (var funcLane in FindVisualChildren<FunctionChannelLane>(DeepHost))
                    {
                        funcLane.PixelsPerUnit = ppu;
                        funcLane.MeasurePositions01 = measurePositions;
                        funcLane.RenderContent();
                    }
                    foreach (var velLane in FindVisualChildren<VelocityAftertouchLane>(DeepHost))
                    {
                        velLane.OverviewMode = _overviewZoom;
                        velLane.PixelsPerUnit = ppu;
                        velLane.MeasurePositions01 = measurePositions;
                        velLane.RenderContent();
                    }
                    foreach (var noteLane in FindVisualChildren<NoteChannelLane>(DeepHost))
                    {
                        noteLane.OverviewMode = _overviewZoom;
                        noteLane.PixelsPerUnit = ppu;
                        noteLane.MeasurePositions01 = measurePositions;
                        noteLane.ShowBeatLines = ShowBeatLines;
                        noteLane.BeatLineDurationChronons = SelectedBeatLineDurationChronons;
                        noteLane.BeatLineOpacity = BeatLineOpacity;
                        noteLane.RenderContent();
                    }
                    AttachNoteLaneVerticalScaleWatcher();
                    UpdateKeyboardVisibilityFromDeepHost();
                    if (FitEmptyRollRows())
                    {
                        // D420: the empty roll's rows fill the window; a piece opened
                        // next takes the saved row height as before.
                    }
                    else if (ApplySavedNoteRowHeightIfAvailable())
                    {
                        _autoMinVerticalApplied = true;
                        _rollUpRanThisSession = true;
                    }
                    else if (!_rollUpRanThisSession && !_autoMinVerticalApplied && (_composition != null || VM?.IsAssetMode == true))
                    {
                        AnimateNoteLanesToMinVerticalScale(System.TimeSpan.FromMilliseconds(600));
                        _autoMinVerticalApplied = true;
                        _rollUpRanThisSession = true;
                    }
                }), DispatcherPriority.Loaded);
            }
            SyncMarkerLaneToTimelineHorizontal();
            PositionPlayheadByTicks(_playheadXTicks);
            DrawPianoKeyboard();
            EnsureKeyboardDrawnWhenSized();
        }

        private void AnimateNoteLanesToMinVerticalScale(System.TimeSpan duration)
        {
            try
            {
                if (DeepHost == null) return;
                var lanes = FindVisualChildren<NoteChannelLane>(DeepHost).ToList();
                if (lanes.Count == 0) return;
                // Open at +4 px above the absolute minimum row height; user can still roll down to the minimum manually.
                double minScale = DefaultOpeningRowHeightPx / KeyboardNoteHeight;

                int remaining = 0;
                var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };

                foreach (var lane in lanes)
                {
                    double from = lane.VerticalScale;
                    double to = minScale;
                    if (from <= to + 1e-6)
                    {
                        lane.VerticalScale = to;
                        continue;
                    }
                    remaining++;
                    var anim = new DoubleAnimation
                    {
                        From = from,
                        To = to,
                        Duration = new System.Windows.Duration(duration),
                        EasingFunction = ease,
                        FillBehavior = FillBehavior.Stop
                    };
                    anim.Completed += (_, __) =>
                    {
                        lane.VerticalScale = to;
                        if (System.Threading.Interlocked.Decrement(ref remaining) == 0)
                        {
                            try { DeepHost.NotesVerticalScale = to; } catch { }
                            _keyboardVerticalScale = to;
                            DrawPianoKeyboard();
                            EnsureKeyboardDrawnWhenSized();
                        }
                    };
                    lane.BeginAnimation(NoteChannelLane.VerticalScaleProperty, anim);
                }

                if (remaining == 0)
                {
                    try { DeepHost.NotesVerticalScale = minScale; } catch { }
                    _keyboardVerticalScale = minScale;
                    DrawPianoKeyboard();
                    EnsureKeyboardDrawnWhenSized();
                }
            }
            catch { }
        }

        private void AttachNoteLaneVerticalScaleWatcher()
        {
            if (DeepHost == null) return;
            var lanes = FindVisualChildren<NoteChannelLane>(DeepHost).ToList();
            if (lanes.Count == 0) return;

            var firstLane = lanes[0];
            if (_trackedNoteLaneForVerticalScale != null && _noteLaneVScaleDescriptor != null)
            {
                try { _noteLaneVScaleDescriptor.RemoveValueChanged(_trackedNoteLaneForVerticalScale, NoteLaneVerticalScaleChanged); } catch { }
            }

            _trackedNoteLaneForVerticalScale = firstLane;
            _keyboardVerticalScale = firstLane.VerticalScale;
            DrawPianoKeyboard();
            EnsureKeyboardDrawnWhenSized();

            _noteLaneVScaleDescriptor = DependencyPropertyDescriptor.FromProperty(NoteChannelLane.VerticalScaleProperty, typeof(NoteChannelLane));
            _noteLaneVScaleDescriptor?.AddValueChanged(firstLane, NoteLaneVerticalScaleChanged);

            var isOpenDesc = DependencyPropertyDescriptor.FromProperty(NoteChannelLane.IsOpenProperty, typeof(NoteChannelLane));
            foreach (var lane in lanes)
            {
                try
                {
                    isOpenDesc?.AddValueChanged(lane, (_, __) => UpdateKeyboardVisibilityFromDeepHost());
                }
                catch { }
            }
        }

        private void NoteLaneVerticalScaleChanged(object? sender, EventArgs e)
        {
            if (_trackedNoteLaneForVerticalScale == null)
                return;

            _keyboardVerticalScale = _trackedNoteLaneForVerticalScale.VerticalScale;
            DrawPianoKeyboard();
            EnsureKeyboardDrawnWhenSized();
            PersistNoteRowHeightFromVerticalScale(_trackedNoteLaneForVerticalScale.VerticalScale);
        }

        /// <summary>
        /// D540 (his order 2026-11-22): true while the roll draws bar lines — an asset is open in
        /// Asset mode, or a composition is loaded — the same test the lanes use to choose between
        /// the asset, the composition and the empty roll of D420. The transport and the Chord at
        /// the Cursor window are shown only while this holds.
        /// </summary>
        private bool RollShowsBarLines()
        {
            try
            {
                if (VM?.IsInputMode == true && VM.InputWorkspace != null)
                    return VM.InputWorkspace.MeasureCount > 0 || VM.InputWorkspace.TotalDurationChronons > 0;
                var piece = VM?.Composition;
                return piece != null && piece.Measures.Count > 0;
            }
            catch { return false; }
        }

        private bool HasAnyPlayableNotes()
        {
            try
            {
                if (IsWorkspaceTimelineActive && VM?.InputWorkspace != null)
                {
                    // ISS-159: a workspace holding only chords still has something to play.
                    return VM.InputWorkspace.GetSoundingNotes().Any();
                }
                if (_composition != null)
                {
                    // ISS-159: a composition holding only chords still has something to play.
                    return _composition.Measures.SelectMany(m => m.GetAllEvents()).SoundingNotes().Any();
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Re-evaluates transport dialog visibility after the workspace content
        /// changes (e.g. a note is dropped into an empty workspace following a Clear).
        /// </summary>
        internal void RefreshTransportForWorkspaceChange()
        {
            UpdateKeyboardVisibilityFromDeepHost();
            RaiseTransportAvailabilityFromVisibility();
        }

        private void UpdateKeyboardVisibilityFromDeepHost()
        {
            try
            {
                bool hasAnyNoteLane = false;
                bool anyOpen = false;
                foreach (var lane in FindVisualChildren<FrameworkElement>(DeepHost))
                {
                    if (lane is NoteChannelLane nl)
                    {
                        hasAnyNoteLane = true;
                        if (nl.IsOpen) anyOpen = true;
                    }
                }
                bool active = hasAnyNoteLane && anyOpen;
                if (PianoKeysCanvas != null)
                {
                    PianoKeysCanvas.Visibility = active ? Visibility.Visible : Visibility.Hidden;
                }

                if (KeyPadToggle != null)
                {
                    // D420: the empty roll shows its rows and keys, but with no piece and
                    // no asset there is nothing for the keypad to write into.
                    bool canWrite = active && PitchFocusSource != null;
                    KeyPadToggle.IsEnabled = canWrite;
                    if (!canWrite)
                        KeyPadToggle.IsChecked = false;
                }

                // Transport is shown whenever there is something to play, and on
                // nothing else. His ruling 2026-08-08: "When there are notes in the
                // piano roll, the transport should always ... appear."
                //
                // It used to be gated on `active` as well — a note lane had to be
                // present AND open. That is a lane-drawer state, not a fact about
                // whether the piece can be played: closing every lane drawer, with
                // the notes still there and still playable, took the transport away
                // and left no way to start playback. The gate is the notes.
                EnsureTransportDialogVisibility(HasAnyPlayableNotes());
                SyncCursorChordWindowToBarLines();   // D540
            }
            catch { }
        }

        /// <summary>
        /// D500 (his order 2026-11-13, replacing D119's "the gate is the notes"): the transport
        /// is on screen with the piano roll; <paramref name="hasContent"/> — the roll holds
        /// something to play — only decides whether its buttons are live. Without content every
        /// button is greyed and the window can still be moved.
        /// <para>D540 (his order 2026-11-22): not before the roll has bar lines — the empty roll
        /// of D420, with no piece and no asset, shows no transport at all.</para>
        /// </summary>
        private void EnsureTransportDialogVisibility(bool hasContent)
        {
            try
            {
                // His order 2026-10-08: while the roll itself is not on screen, none of
                // its accessories is — the transport included.
                // ShowAccessoriesWithRoll asks again when the roll comes back.
                bool show = IsRollDisplayed && RollShowsBarLines();

                if (show)
                {
                    if (_transportDialog == null)
                    {
                        _transportDialog = new TransportDialogLite { OwnerView = this };
                        try { _transportDialog.Owner = Window.GetWindow(this); } catch { }
                        _transportDialog.Closed += (_, __) => { _transportDialog = null; _measureBeatShown = (-1, -1); };
                        // Its place: his saved one, else the default beside the main menu
                        // (D500) — the window places itself as it is first shown.
                    }
                    if (!_transportDialog.IsVisible)
                        _transportDialog.Show();
                    BringTransportDialogOnScreen();
                    _transportDialog.SetControlsEnabled(hasContent);
                    if (!hasContent && _isRunning) StopPlayback();
                    // Sync state
                    try
                    {
                        if (_transportDialog.ToggleButton != null)
                            _transportDialog.ToggleButton.IsChecked = _isRunning;
                    }
                    catch { }
                }
                else
                {
                    if (_transportDialog != null && _transportDialog.IsVisible)
                        _transportDialog.Hide();
                }
            }
            catch { }
        }

        /// <summary>
        /// Moves the transport window back over the desktop if its restored position
        /// lies wholly outside it.
        ///
        /// The position is persisted between runs, so a window left on a monitor that
        /// is later unplugged, or on a desktop that later shrinks, reopens at
        /// coordinates no display covers. It is then shown, and reports itself
        /// visible, while nothing is on screen — which is indistinguishable to the
        /// user from the transport not appearing at all. His ruling of 2026-08-08 is
        /// that the transport is always to be reachable when there are notes, so a
        /// saved position is not allowed to take it away.
        /// </summary>
        private void BringTransportDialogOnScreen()
        {
            if (_transportDialog == null) return;
            try
            {
                double w = _transportDialog.Width;
                double h = _transportDialog.Height;
                if (double.IsNaN(w) || w <= 0) w = _transportDialog.ActualWidth;
                if (double.IsNaN(h) || h <= 0) h = _transportDialog.ActualHeight;
                if (w <= 0 || h <= 0) { w = 320; h = 60; }

                var desktop = new Rect(
                    SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
                var placed = new Rect(_transportDialog.Left, _transportDialog.Top, w, h);
                if (placed.IntersectsWith(desktop)) return;

                // D500: back to its default place beside the main menu.
                _transportDialog.PlaceAtDefault();
                TraceLogger.LogInspectorEvent("Transport",
                    "Saved transport position was off the desktop; moved back to its default place beside the main menu.");
            }
            catch { }
        }

        internal void UpdateTransportAvailability(bool isActive, bool isDocumentOpen = false)
        {
            try
            {
                bool hasComposition = VM?.Composition != null;
                bool hasWorkspace = IsWorkspaceTimelineActive;
                bool enabled = isActive && (hasComposition || hasWorkspace);

                var tb = _transportDialog?.ToggleButton;
                if (tb != null)
                {
                    tb.IsEnabled = enabled;
                    if (!enabled)
                    {
                        tb.IsChecked = false;
                        StopPlayback();
                    }
                }

            }
            catch { }
        }

        // ?????????????????????????? MIDI Export ??????????????????????????

        private void ExportMidi_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var notes = new List<MidiExporter.ExportNote>();
                int tempo = 120;
                string sourceLabel;
                // The piece's title, signatures and voice names for the file's tracks
                // (D402: one track per voice), read by the exporter, not here (D78).
                MidiExporter.ExportLayout? layout = null;

                if (VM == null)
                {
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("No data available to export.", "Export MIDI", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (VM.IsAssetMode && VM.InputWorkspace != null)
                {
                    sourceLabel = "Asset Mode";
                    tempo = VM.AssetTempo;
                    layout = MidiExporter.LayoutFrom(VM.InputWorkspace.Measures);

                    // Collect ZyNotes, merge tied segments, then convert to ExportNote.
                    // Velocity is note data (D104): EffectiveVelocity is what exports.
                    // ISS-159: sounding, so a chord exports every tone it holds.
                    var rawNotes = VM.InputWorkspace.GetSoundingNotes()
                        .Where(n => n.MetricChronons is > 0)
                        .ToList();
                    var mergedNotes = ScheduledPlaybackService.MergeTiedSegments(rawNotes);
                    foreach (var n in mergedNotes)
                    {
                        if (n.MetricChronons is not > 0) continue;
                        notes.Add(new MidiExporter.ExportNote(
                            n.MidiNoteNum, n.EffectiveVelocity, n.Channel,
                            n.AbsoluteStartTime, n.MetricChronons!.Value)
                        {
                            // The note's aftertouch curve. The exporter writes it as the
                            // message its channel is set to (D136, D281 tenth amendment).
                            AftertouchAnchors = n.AftertouchAnchors.Count > 0 ? n.AftertouchAnchors.ToList() : null,
                            AftertouchSegmentKinds = n.AftertouchAnchors.Count > 0 ? n.GetAftertouchSegmentKinds().ToList() : null
                        });
                    }

                    foreach (var am in VM.InputWorkspace.GetAllEvents().OfType<ZyAMNote>())
                    {
                        if (am.MetricChronons is not > 0) continue;
                        notes.Add(new MidiExporter.ExportNote(
                            am.MidiNoteNum, am.Velocity, am.Channel,
                            am.AbsoluteStartTime, am.MetricChronons!.Value));
                    }
                }
                else
                {
                    var composition = VM.Composition;
                    if (composition == null)
                    {
                        Zylafaun.Views.Dialogs.HouseMessageBox.Show("No composition loaded.", "Export MIDI", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }

                    sourceLabel = VM.IsPerformanceMode ? "Performance Mode" : "Composition Mode";
                    tempo = composition.Tempo;
                    layout = MidiExporter.LayoutFrom(composition, Services.Midi.MidiInstrumentSettings.Load());

                    // Collect ZyNotes and ZyAMNotes separately. ISS-159: SoundingNotes, so
                    // a committed chord exports every tone it holds rather than nothing.
                    var rawNotes = new List<ZyNote>();
                    var amNotes = new List<ZyAMNote>();
                    foreach (var measure in composition.Measures)
                    {
                        var events = measure.GetAllEvents().ToList();
                        foreach (var n in events.SoundingNotes())
                        {
                            if (n.MetricChronons is > 0) rawNotes.Add(n);
                        }
                        foreach (var am in events.OfType<ZyAMNote>())
                        {
                            if (am.MetricChronons is > 0) amNotes.Add(am);
                        }
                    }

                    // Merge tied ZyNote segments before export. Velocity is note
                    // data (D104): EffectiveVelocity is what exports.
                    var mergedNotes = ScheduledPlaybackService.MergeTiedSegments(rawNotes);
                    foreach (var n in mergedNotes)
                    {
                        if (n.MetricChronons is not > 0) continue;
                        notes.Add(new MidiExporter.ExportNote(
                            n.MidiNoteNum, n.EffectiveVelocity, n.Channel,
                            n.AbsoluteStartTime, n.MetricChronons!.Value)
                        {
                            // The note's aftertouch curve. The exporter writes it as the
                            // message its channel is set to (D136, D281 tenth amendment).
                            AftertouchAnchors = n.AftertouchAnchors.Count > 0 ? n.AftertouchAnchors.ToList() : null,
                            AftertouchSegmentKinds = n.AftertouchAnchors.Count > 0 ? n.GetAftertouchSegmentKinds().ToList() : null
                        });
                    }

                    foreach (var am in amNotes)
                    {
                        notes.Add(new MidiExporter.ExportNote(
                            am.MidiNoteNum, am.Velocity, am.Channel,
                            am.AbsoluteStartTime, am.MetricChronons!.Value));
                    }
                }

                if (notes.Count == 0)
                {
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("No notes to export.", "Export MIDI", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // Sort by time for clean MIDI output
                notes.Sort((a, b) => a.AbsoluteStartChronons.CompareTo(b.AbsoluteStartChronons));

                var dialog = new MidiExportDialog(
                    notes, tempo, sourceLabel, layout)
                {
                    Owner = Window.GetWindow(this)
                };
                dialog.ShowDialog();
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to open MIDI export:\n\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Remaining members (e.g. channel lane rendering helpers) are implemented elsewhere in this file in the real project.
    }
}
