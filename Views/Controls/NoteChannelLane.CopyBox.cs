using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Ruling D384 with its amendments (2026-10-20): Copy on a selected group's
    /// right-click menu lifts the group into a box drawn just above it. The box holds
    /// every event of the selection at its own length and its own vertical distance from
    /// the others, but no pitch of its own: where the box is dropped decides the pitches,
    /// keeping either scale degrees or semitone intervals by the toggle on its top edge.
    /// Grabbed, its outline takes the highlight colour and two lines project where its
    /// start and end would fall. Every event lands in the channel it was copied from. The
    /// box stays after a drop, moving up to sit just above what it wrote.
    ///
    /// <para>Seventh amendment (his "all five", 2026-12-07, ISS-246, "a little awkward to
    /// use"): Ctrl+C raises the box as the menu's Copy does; the pitches follow only how
    /// far the box is moved up or down, so a straight sideways drag copies at the same
    /// pitches (outlines show where the notes will land while it is dragged); the roll
    /// scrolls by itself while the box is dragged near its left or right edge; Overwrite /
    /// Push is a switch on the box's top edge beside Degrees / Semitones; only Esc removes
    /// the box (Esc during a drag takes the drag back).</para>
    ///
    /// <para>Eighth amendment (his order 2026-12-16, "I don't want letting go to actually
    /// invoke the replacement ... ask before it happens"): letting go no longer writes. A
    /// small menu at the pointer asks first: "Write the copy here (Overwrite)" or "(Push)",
    /// by the switch, and Cancel. Until he answers the box keeps its highlight, its two
    /// lines and its landing outlines; Cancel, Esc or a click away from the menu writes
    /// nothing and leaves the box where it was let go.</para>
    ///
    /// <para>Ninth amendment (his order 2026-12-16, "make Control-C copy and Control-V paste
    /// operate that way on box-selected notes"): Ctrl+C and Ctrl+V are heard while the pointer
    /// is over the lanes, wherever the keyboard is in the window (RollCopyKeys). Ctrl+V pastes
    /// the latest group copied: the box, raised again if Esc removed it, moves to the pointer's
    /// place in time with its pitches as it shows them, and the same question is asked.</para>
    /// </summary>
    public partial class NoteChannelLane
    {
        private sealed class CopyBoxState
        {
            public required List<TransferItem> Items;
            public required HashSet<int> Channels;
            public ulong OriginStart;     // where the copied span began in the source
            public ulong Length;          // the copied span's length
            public int MinPitch;          // lowest sounding pitch in the copy (source pitches)
            public int MaxPitch;          // highest
            public ulong Start;           // where the box stands now
            public int Offset;            // semitones the drop moves the source pitches by
            public int Lift;              // rows the box is drawn above (below, if negative) the rows its notes would land on (seventh amendment)
            public bool ByDegrees = true; // the toggle (D384 first amendment)
            public bool Push;             // the Overwrite / Push switch (seventh amendment)
        }

        private CopyBoxState? _copyBox;
        private Canvas? _copyBoxLayer;
        private Canvas? _copyBoxElement;
        private Rectangle? _copyBoxFrame;
        private Line? _copyBoxStartLine;
        private Line? _copyBoxEndLine;
        private bool _copyBoxDragging;
        private bool _copyBoxMoved;
        private bool _copyBoxPointerDown;
        private Point _copyBoxPressPoint;
        private ulong _copyBoxPressStart;
        private int _copyBoxPressOffset;
        private System.Windows.Threading.DispatcherTimer? _copyBoxScrollTimer;

        // Eighth amendment: the menu asking whether to write the copy where the box was let
        // go, and whether that question is still open.
        private ContextMenu? _copyBoxAskMenu;
        private bool _copyBoxAwaitingApproval;
        private int _copyBoxPlaced;

        /// <summary>True while the menu asking whether to write the copy stands open (eighth amendment).</summary>
        public bool IsAskingCopyBoxDrop => _copyBox != null && _copyBoxAwaitingApproval;

        // Ninth amendment: what the latest Copy of a group in this lane lifted, kept for Ctrl+V
        // after Esc has removed the box, and when it was copied (the latest copy of all lanes
        // is the one Ctrl+V pastes when the pointer is over no lane holding one).
        private CopyBoxState? _copyForPaste;
        private static long _copyCounter;

        /// <summary>True when a group has been copied in this lane, so Ctrl+V has something to paste (ninth amendment).</summary>
        public bool HasCopyToPaste => _copyForPaste != null;

        /// <summary>Which copy is the latest: higher is later, across every lane.</summary>
        public long CopyStamp { get; private set; }

        /// <summary>How many events are selected in this lane.</summary>
        public int SelectionCount => _selectedEvents.Count;

        /// <summary>
        /// TEMPORARY (2026-12-16, his report "the box appeared, but letting go wrote
        /// nothing"): each step of a copy-box drag goes to startup-log.txt as a [COPYBOX]
        /// line, so the next try shows where it stops. Remove once the drop is confirmed.
        /// </summary>
        private static void CopyBoxTrace(string message)
            => Zylafaun.Diagnostics.StartupLogger.Log("[COPYBOX] " + message);

        // Seventh amendment: the Overwrite / Push switch keeps its last setting for the rest
        // of the session, so it is set once (session's choice; it starts on Overwrite).
        private static bool _copyBoxPushRemembered;

        // How near the scroller's left or right edge the pointer must come for the roll to
        // scroll during a drag, and how fast it then scrolls (WPF units, per 30 ms tick).
        private const double CopyBoxEdgeZone = 48.0;
        private const double CopyBoxSlowestStep = 4.0;
        private const double CopyBoxFastestStep = 40.0;

        private static readonly SolidColorBrush CopyBoxRestingStroke = CreateFrozen(Color.FromRgb(0xB0, 0xB0, 0xB0));
        private static readonly SolidColorBrush CopyBoxBackground = CreateFrozen(Color.FromArgb(0x55, 0x10, 0x10, 0x10));
        private static readonly SolidColorBrush CopyBoxNoteFill = CreateFrozen(Color.FromRgb(0xD8, 0xD8, 0xD8));
        private static readonly SolidColorBrush CopyBoxRestFill = CreateFrozen(Color.FromArgb(0x90, 0x80, 0x80, 0x80));
        private static readonly SolidColorBrush CopyBoxToggleBackground = CreateFrozen(Color.FromRgb(0x30, 0x30, 0x30));

        /// <summary>True while a copy box stands in this lane.</summary>
        public bool HasCopyBox => _copyBox != null;

        /// <summary>True while the box is held down by the pointer (seventh amendment: Esc then takes the drag back).</summary>
        public bool IsDraggingCopyBox => _copyBox != null && _copyBoxPointerDown;

        /// <summary>Removes the copy box, if any (Escape, a new Copy).</summary>
        public void RemoveCopyBox()
        {
            if (_copyBox == null) return;
            StopCopyBoxScroll();
            CloseCopyBoxAskMenu();
            if (_copyBoxPointerDown && _copyBoxElement?.IsMouseCaptured == true) Mouse.Capture(null);
            _copyBoxPointerDown = false;
            _copyBox = null;
            _copyBoxDragging = false;
            _copyBoxLayer?.Children.Clear();
            _copyBoxElement = null;
            _copyBoxFrame = null;
            _copyBoxStartLine = null;
            _copyBoxEndLine = null;
        }

        /// <summary>
        /// Lifts the current selection into a copy box (D384). Rests and artifacts travel
        /// with the notes (third amendment); a tied chain travels as one note.
        /// </summary>
        private void BeginCopyBox()
        {
            if (_selectedEvents.Count == 0) return;
            RemoveCopyBox();
            // Seventh amendment: the box now stays through clicks and edits, so it holds its
            // own copy of what was copied; a later change to the source does not reach it.
            var items = CollectTransferItems(_selectedEvents.ToList())
                .Select(i => i.Head is ICloneable c && c.Clone() is ChannelEvent held ? i with { Head = held } : i)
                .ToList();
            if (items.Count == 0) return;

            var pitches = new List<int>();
            foreach (var item in items) pitches.AddRange(SoundingPitchesOf(item.Head));

            ulong originStart = items.Min(i => i.OriginalStart);
            ulong originEnd = items.Max(i => i.OriginalEnd);
            int min = pitches.Count > 0 ? pitches.Min() : 60;
            int max = pitches.Count > 0 ? pitches.Max() : 60;

            var box = new CopyBoxState
            {
                Items = items,
                Channels = new HashSet<int>(items.Select(i => i.SourceChannel)),
                OriginStart = originStart,
                Length = Math.Max(1UL, originEnd - originStart),
                MinPitch = min,
                MaxPitch = max,
                Start = originStart,
                Offset = 0,
                Push = _copyBoxPushRemembered,
            };
            // Seventh amendment: the box stands above the group, but its notes would land
            // on the group's own rows until it is moved up or down.
            box.Lift = OffsetJustAbove(box, 0);
            _copyBox = box;
            _copyForPaste = new CopyBoxState
            {
                Items = items, Channels = box.Channels, OriginStart = originStart,
                Length = box.Length, MinPitch = min, MaxPitch = max, Start = originStart,
            };
            CopyStamp = System.Threading.Interlocked.Increment(ref _copyCounter);
            ClearSelection();
            DrawCopyBox();
            CopyBoxTrace($"raised: {items.Count} event(s) on channel(s) {string.Join(",", box.Channels.OrderBy(c => c))}, " +
                         $"at {box.Start}, length {box.Length}, pitches {min}-{max}, drawn={_copyBoxElement != null}, push={box.Push}");

            var vm = GetPianoRollViewModel();
            if (vm != null)
                vm.StatusText = $"Copied {items.Count} event(s) into the box: drag it to where it should go, or point there and press Ctrl+V. Esc removes it.";
        }

        /// <summary>
        /// Ctrl+C (seventh amendment): what the right-click menu's Copy does — a group of two
        /// or more events is lifted into the copy box; one note or one chord is copied to the
        /// clipboard as text. False when nothing is selected that Copy acts on.
        /// </summary>
        public bool CopySelectionByKey()
        {
            if (_selectedEvents.Count >= 2) { BeginCopyBox(); return _copyBox != null; }
            if (_selectedEvents.Count != 1) return false;
            string? text = _selectedEvents.First() switch
            {
                ZyNote n => BuildNotePlainText(n),
                ZyChord c => BuildChordPlainText(c),
                _ => null,
            };
            if (text == null) return false;
            try { Clipboard.SetText(text); } catch { }
            return true;
        }

        /// <summary>
        /// Ctrl+V (ninth amendment): pastes the latest group copied in this lane. When Esc has
        /// removed the box it is raised again from the copy. With the pointer over the lanes the
        /// box moves to the pointer's place in time, snapped when snap is on; its pitches stay
        /// as the box shows them. Then the question "Write the copy here" is asked, as at the end
        /// of a drag: nothing is written until it is answered. False when nothing was copied.
        /// </summary>
        public bool PasteCopyByKey(bool pointerOverLanes)
        {
            if (_copyForPaste is not { } copy) return false;
            if (_copyBox == null)
            {
                var box = new CopyBoxState
                {
                    Items = copy.Items, Channels = copy.Channels, OriginStart = copy.OriginStart,
                    Length = copy.Length, MinPitch = copy.MinPitch, MaxPitch = copy.MaxPitch,
                    Start = copy.OriginStart, Offset = 0, Push = _copyBoxPushRemembered,
                };
                box.Lift = OffsetJustAbove(box, 0);
                _copyBox = box;
            }
            var standing = _copyBox;
            CloseCopyBoxAskMenu();
            if (pointerOverLanes && NoteCanvas != null)
                standing.Start = ChrononUnderPointer(Mouse.GetPosition(NoteCanvas).X);
            _copyBoxDragging = true;   // the lines and the landing outlines are drawn while it asks
            CopyBoxTrace($"paste: to {standing.Start}, offset {standing.Offset}, pointer over the lanes: {pointerOverLanes}");
            AskCopyBoxDrop();
            return true;
        }

        /// <summary>The time at <paramref name="x"/> on the notes canvas, snapped as a drag of the box snaps.</summary>
        private ulong ChrononUnderPointer(double x)
        {
            double px = GetPixelsPerChronon();
            if (px <= 0) return _copyBox?.Start ?? 0UL;
            ulong at = (ulong)Math.Max(0L, (long)Math.Round(x / px));
            var vm = GetPianoRollViewModel();
            if (vm != null && vm.SnapEnabled && vm.SnapToGridDivision > 0)
            {
                ulong unit = Math.Max(1UL, ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)vm.SnapToGridDivision);
                at = (at + unit / 2) / unit * unit;
            }
            return at;
        }

        /// <summary>
        /// The offset that seats the box's lowest row two rows above the top of material
        /// standing at <paramref name="currentOffset"/> — one empty row between — or, when
        /// that runs past the top of the drawn range, two rows below its bottom.
        /// </summary>
        private int OffsetJustAbove(CopyBoxState box, int currentOffset)
        {
            int span = box.MaxPitch - box.MinPitch;
            int above = currentOffset + span + 2;
            if (box.MaxPitch + above <= VisiblePitchMax) return above;
            int below = currentOffset - span - 2;
            if (box.MinPitch + below >= VisiblePitchMin) return below;
            return currentOffset;
        }

        private static IEnumerable<int> SoundingPitchesOf(ChannelEvent evt) => evt switch
        {
            ZyNote n => new[] { n.MidiNoteNum },
            ZyAMNote a => new[] { a.MidiNoteNum },
            ZyChord c => c.Notes.Select(t => t.MidiNoteNum),
            _ => Array.Empty<int>(),
        };

        // ── Drawing ───────────────────────────────────────────────────────────────

        private void EnsureCopyBoxLayer()
        {
            if (_copyBoxLayer != null || NoteCanvas == null) return;
            _copyBoxLayer = new Canvas { Background = null };
            Panel.SetZIndex(_copyBoxLayer, 6);
            NoteCanvas.Children.Add(_copyBoxLayer);
        }

        /// <summary>Draws the box where it stands. Called after every lane draw.</summary>
        private void DrawCopyBox()
        {
            if (_copyBox is not { } box) { _copyBoxLayer?.Children.Clear(); return; }
            EnsureCopyBoxLayer();
            if (_copyBoxLayer == null) return;
            _copyBoxLayer.Children.Clear();

            double px = GetPixelsPerChronon();
            double rowH = NoteHeight * VerticalScale;
            int rows = box.MaxPitch - box.MinPitch + 1;
            double width = Math.Max(4.0, box.Length * px);
            double height = rows * rowH;
            double left = box.Start * px;
            double top = (VisiblePitchMax - (box.MaxPitch + box.Offset + box.Lift)) * rowH;

            var element = new Canvas
            {
                Width = width,
                Height = height,
                Background = CopyBoxBackground,
                Cursor = Cursors.SizeAll,
                ToolTip = "The copied events. Drag the box: straight sideways keeps their pitches, up or down moves them. Or point where they should go and press Ctrl+V. Either way you are asked before anything is written. Esc removes it.",
            };
            Canvas.SetLeft(element, left);
            Canvas.SetTop(element, top);

            foreach (var item in box.Items)
            {
                double x = (item.OriginalStart - box.OriginStart) * px;
                double w = Math.Max(1.0, item.TotalLength * px);
                var pitches = SoundingPitchesOf(item.Head).ToList();
                if (pitches.Count == 0)
                {
                    // A rest or an artifact has no pitch: it is drawn along the box's
                    // bottom row, dimmed, so the silences the box carries can be seen.
                    var bar = new Rectangle
                    {
                        Width = w, Height = Math.Max(2.0, rowH * 0.35),
                        Fill = CopyBoxRestFill, IsHitTestVisible = false,
                    };
                    Canvas.SetLeft(bar, x);
                    Canvas.SetTop(bar, height - rowH * 0.5 - bar.Height / 2);
                    element.Children.Add(bar);
                    continue;
                }
                foreach (int p in pitches)
                {
                    var bar = new Rectangle
                    {
                        Width = w, Height = Math.Max(2.0, rowH - 2),
                        Fill = CopyBoxNoteFill, IsHitTestVisible = false,
                        RadiusX = 1, RadiusY = 1,
                    };
                    Canvas.SetLeft(bar, x);
                    Canvas.SetTop(bar, (box.MaxPitch - p) * rowH + 1);
                    element.Children.Add(bar);
                }
            }

            _copyBoxFrame = new Rectangle
            {
                Width = width, Height = height,
                Stroke = _copyBoxDragging ? HighlightBrush : CopyBoxRestingStroke,
                StrokeThickness = _copyBoxDragging ? 2 : 1,
                StrokeDashArray = _copyBoxDragging ? null : new DoubleCollection { 4, 2 },
                IsHitTestVisible = false,
            };
            element.Children.Add(_copyBoxFrame);

            element.MouseLeftButtonDown += CopyBox_MouseLeftButtonDown;
            element.MouseMove += CopyBox_MouseMove;
            element.MouseLeftButtonUp += CopyBox_MouseLeftButtonUp;
            element.LostMouseCapture += CopyBox_LostMouseCapture;
            element.MouseRightButtonDown += (_, e) => e.Handled = true;
            element.MouseRightButtonUp += (_, e) => e.Handled = true;
            _copyBoxElement = element;
            _copyBoxLayer.Children.Add(element);

            // The two switches on the box's top edge: Degrees / Semitones (first amendment)
            // and Overwrite / Push (seventh amendment).
            var switches = new StackPanel { Orientation = Orientation.Horizontal };
            switches.Children.Add(CopyBoxSwitch(
                box.ByDegrees ? "Degrees" : "Semitones",
                box.ByDegrees
                    ? "The drop keeps scale degrees of the key or mode there (semitones where none is declared). Click for semitones."
                    : "The drop keeps semitone intervals. Click for scale degrees.",
                () => { if (_copyBox != null) _copyBox.ByDegrees = !_copyBox.ByDegrees; }));
            var pushSwitch = CopyBoxSwitch(
                box.Push ? "Push" : "Overwrite",
                box.Push
                    ? "A drop moves every channel right by the box's length from where it lands and writes the copy in the space opened. Click for Overwrite."
                    : "A drop replaces everything from the box's start to its end, on the box's channels, with the copy. Click for Push.",
                () =>
                {
                    if (_copyBox == null) return;
                    _copyBox.Push = !_copyBox.Push;
                    _copyBoxPushRemembered = _copyBox.Push;
                });
            pushSwitch.Margin = new Thickness(3, 0, 0, 0);
            switches.Children.Add(pushSwitch);
            Canvas.SetLeft(switches, left);
            Canvas.SetTop(switches, top - 16);
            _copyBoxLayer.Children.Add(switches);

            if (_copyBoxDragging)
            {
                double laneHeight = NoteCanvas?.Height ?? (VisiblePitchCount * rowH);
                _copyBoxStartLine = ProjectionLine(left, laneHeight);
                _copyBoxEndLine = ProjectionLine(left + width, laneHeight);
                _copyBoxLayer.Children.Add(_copyBoxStartLine);
                _copyBoxLayer.Children.Add(_copyBoxEndLine);
                DrawCopyBoxLandingOutlines(box, left, px, rowH);
            }

            // A draw replaces the box element; while the pointer holds the box, the new
            // element takes the mouse over, so a draw during the drag (a scroll near the
            // edge of what the lane has built) does not end it.
            if (_copyBoxPointerDown && Mouse.LeftButton == MouseButtonState.Pressed)
                element.CaptureMouse();
        }

        /// <summary>One switch on the box's top edge: its word, its tooltip, and what a click on it changes.</summary>
        private Border CopyBoxSwitch(string word, string toolTip, Action flip)
        {
            var toggle = new Border
            {
                Child = new TextBlock
                {
                    Text = word,
                    Foreground = Brushes.White,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(5, 0, 5, 1),
                },
                Background = CopyBoxToggleBackground,
                BorderBrush = CopyBoxRestingStroke,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = toolTip,
            };
            toggle.MouseLeftButtonDown += (_, e) =>
            {
                flip();
                e.Handled = true;
                DrawCopyBox();
            };
            toggle.MouseLeftButtonUp += (_, e) => e.Handled = true;
            return toggle;
        }

        /// <summary>
        /// Seventh amendment: while the box is dragged, an outline on each row a copied note
        /// would be written to, so the drop's pitches can be seen before the release. Rests
        /// and artifacts take no outline.
        /// </summary>
        private void DrawCopyBoxLandingOutlines(CopyBoxState box, double left, double px, double rowH)
        {
            if (_copyBoxLayer == null) return;
            var maps = new Dictionary<int, Func<int, int>>();
            foreach (int ch in box.Channels)
                maps[ch] = PitchMapFor(box, ch, out _, preview: true);

            foreach (var item in box.Items)
            {
                var pitches = SoundingPitchesOf(item.Head).ToList();
                if (pitches.Count == 0 || !maps.TryGetValue(item.SourceChannel, out var map)) continue;
                double x = left + (item.OriginalStart - box.OriginStart) * px;
                double w = Math.Max(1.0, item.TotalLength * px);
                foreach (int p in pitches)
                {
                    int q = map(p);
                    if (q < VisiblePitchMin || q > VisiblePitchMax) continue;
                    var outline = new Rectangle
                    {
                        Width = w,
                        Height = Math.Max(2.0, rowH - 2),
                        Stroke = HighlightBrush,
                        StrokeThickness = 1,
                        IsHitTestVisible = false,
                        RadiusX = 1, RadiusY = 1,
                    };
                    Canvas.SetLeft(outline, x);
                    Canvas.SetTop(outline, (VisiblePitchMax - q) * rowH + 1);
                    _copyBoxLayer.Children.Add(outline);
                }
            }
        }

        private static Line ProjectionLine(double x, double height) => new()
        {
            X1 = x, X2 = x, Y1 = 0, Y2 = height,
            Stroke = HighlightBrush,
            StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection { 3, 3 },
            IsHitTestVisible = false,
            SnapsToDevicePixels = true,
        };

        // ── Dragging ──────────────────────────────────────────────────────────────

        private void CopyBox_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_copyBox == null || NoteCanvas == null) return;
            CloseCopyBoxAskMenu();
            Focus();
            _copyBoxDragging = true;
            _copyBoxPointerDown = true;
            _copyBoxMoved = false;
            _copyBoxPressPoint = e.GetPosition(NoteCanvas);
            _copyBoxPressStart = _copyBox.Start;
            _copyBoxPressOffset = _copyBox.Offset;
            DrawCopyBox();   // takes the mouse (the pointer is down)
            e.Handled = true;
            CopyBoxTrace($"press at {_copyBoxPressStart}, offset {_copyBoxPressOffset}; box has the mouse: {_copyBoxElement?.IsMouseCaptured == true}");
        }

        private void CopyBox_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_copyBoxPointerDown || _copyBox == null || NoteCanvas == null) return;
            MoveCopyBoxTo(e.GetPosition(NoteCanvas));
            WatchCopyBoxEdgeScroll();
            e.Handled = true;
        }

        /// <summary>
        /// Puts the held box where the pointer at <paramref name="at"/> (notes-canvas
        /// coordinates) puts it: its start in time by the pointer's sideways travel since the
        /// press, snapped when snap is on; its pitch by the pointer's travel up or down, in
        /// whole rows (seventh amendment: the box's own height above the notes counts for
        /// nothing, so a straight sideways drag keeps the pitches).
        /// </summary>
        private void MoveCopyBoxTo(Point at)
        {
            if (_copyBox is not { } box) return;
            double px = GetPixelsPerChronon();
            double rowH = NoteHeight * VerticalScale;
            if (px <= 0 || rowH <= 0) return;

            long rawStart = (long)_copyBoxPressStart + (long)Math.Round((at.X - _copyBoxPressPoint.X) / px);
            ulong start = (ulong)Math.Max(0L, rawStart);
            var vm = GetPianoRollViewModel();
            if (vm != null && vm.SnapEnabled && vm.SnapToGridDivision > 0)
            {
                ulong unit = Math.Max(1UL, ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)vm.SnapToGridDivision);
                start = (start + unit / 2) / unit * unit; // whole numbers (D391): a double is exact only to 73 whole notes
            }

            int offset = _copyBoxPressOffset - (int)Math.Round((at.Y - _copyBoxPressPoint.Y) / rowH);
            offset = ClampCopyBoxOffset(box, offset);

            if (start == box.Start && offset == box.Offset) return;
            box.Start = start;
            box.Offset = offset;
            if (!_copyBoxMoved) CopyBoxTrace($"first move: to {start}, offset {offset}");
            _copyBoxMoved = true;
            DrawCopyBox();
        }

        /// <summary>
        /// The pitch move held to what can be drawn: the notes it writes stay within the
        /// lane's rows, and so does the box, drawn <see cref="CopyBoxState.Lift"/> rows away.
        /// </summary>
        private int ClampCopyBoxOffset(CopyBoxState box, int offset)
        {
            int lo = Math.Max(VisiblePitchMin - box.MinPitch, VisiblePitchMin - box.MinPitch - box.Lift);
            int hi = Math.Min(VisiblePitchMax - box.MaxPitch, VisiblePitchMax - box.MaxPitch - box.Lift);
            return lo <= hi ? Math.Clamp(offset, lo, hi) : offset;
        }

        private void CopyBox_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            CopyBoxTrace($"release: held={_copyBoxPointerDown}, moved={_copyBoxMoved}, box={_copyBox != null}");
            if (!_copyBoxPointerDown) return;
            e.Handled = true;
            _copyBoxPointerDown = false;   // before the capture goes, so its loss is not read as a cancel
            StopCopyBoxScroll();
            Mouse.Capture(null);
            if (!_copyBoxMoved || _copyBox == null)
            {
                _copyBoxDragging = false;
                DrawCopyBox();
                return;
            }
            // Eighth amendment: letting go asks first; the switch on the box says Overwrite or Push.
            AskCopyBoxDrop();
        }

        /// <summary>
        /// Eighth amendment: the question at the release. A small menu at the pointer offers
        /// "Write the copy here" (naming Overwrite or Push, by the switch) and Cancel. The
        /// box stays highlighted with its lines and landing outlines until it is answered;
        /// the write entry has the keyboard, so Enter writes and Esc writes nothing.
        /// </summary>
        private void AskCopyBoxDrop()
        {
            if (_copyBox is not { } box) return;
            CloseCopyBoxAskMenu();
            // D616: a chant holds no chords, so a copy with one in it (made in a composition or
            // another asset) is not offered there.
            if (GetPianoRollViewModel() is { AssetInRollIsAChant: true } chantVm && box.Items.Any(i => i.Head is ZyChord))
            {
                _copyBoxDragging = false;
                DrawCopyBox();
                chantVm.StatusText = "Nothing written: the copy holds a chord. " + ViewModels.PianoRollViewModel.ChantHoldsNoChords;
                CopyBoxTrace("refused: a chord, and a chant in the roll");
                return;
            }
            _copyBoxAwaitingApproval = true;   // _copyBoxDragging stays true: the outlines stay drawn
            DrawCopyBox();

            var menu = DarkContextMenu.Create();
            var write = new MenuItem { Header = box.Push ? "Write the copy here (Push)" : "Write the copy here (Overwrite)" };
            write.Click += (_, _) => ApproveCopyBoxDrop();
            var cancel = new MenuItem { Header = "Cancel" };
            cancel.Click += (_, _) => DeclineCopyBoxDrop();
            menu.Items.Add(write);
            menu.Items.Add(cancel);
            menu.Opened += (_, _) => write.Focus();
            menu.Closed += (_, _) =>
            {
                // A click away from the menu, or Esc, closes it unanswered: nothing written.
                // (A click on an entry has answered before the menu closes.)
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (ReferenceEquals(_copyBoxAskMenu, menu) && _copyBoxAwaitingApproval) DeclineCopyBoxDrop();
                }), System.Windows.Threading.DispatcherPriority.Background);
            };
            menu.PlacementTarget = _copyBoxElement ?? (UIElement)this;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            _copyBoxAskMenu = menu;
            // A lane not on screen (the tests) has nowhere to show the menu; the question then
            // stands open, answered by ApproveCopyBoxDrop or DeclineCopyBoxDrop.
            if (PresentationSource.FromVisual(this) != null)
            {
                try { menu.IsOpen = true; }
                catch (Exception ex) { CopyBoxTrace($"ask menu could not open: {ex.Message}"); }
            }
            CopyBoxTrace($"asked: write at {box.Start}, offset {box.Offset}, push={box.Push}; menu open={menu.IsOpen}");
            if (GetPianoRollViewModel() is { } vm)
                vm.StatusText = "Write the copy here? Choose on the menu; Cancel or Esc writes nothing.";
        }

        /// <summary>Eighth amendment: the answer "Write the copy here".</summary>
        private void ApproveCopyBoxDrop()
        {
            if (!_copyBoxAwaitingApproval || _copyBox is not { } box) return;
            _copyBoxAwaitingApproval = false;
            CopyBoxTrace("answer: write");
            FinishCopyBoxDrop(push: box.Push);
        }

        /// <summary>
        /// Eighth amendment: Cancel, Esc, or a click away from the menu. Nothing is written;
        /// the box stays where it was let go, ready to be dragged again.
        /// </summary>
        private void DeclineCopyBoxDrop()
        {
            if (!_copyBoxAwaitingApproval) return;
            _copyBoxAwaitingApproval = false;
            _copyBoxDragging = false;
            CopyBoxTrace("answer: cancel");
            DrawCopyBox();
            if (GetPianoRollViewModel() is { } vm)
                vm.StatusText = "Nothing written. The box stays where you let it go: drag it again, or Esc removes it.";
        }

        /// <summary>Closes the question's menu, if it stands, as unanswered.</summary>
        private void CloseCopyBoxAskMenu()
        {
            var menu = _copyBoxAskMenu;
            if (menu == null) return;
            bool wasAsking = _copyBoxAwaitingApproval;
            _copyBoxAwaitingApproval = false;
            _copyBoxAskMenu = null;
            if (wasAsking) _copyBoxDragging = false;
            if (menu.IsOpen) menu.IsOpen = false;
        }

        /// <summary>
        /// The box lost the mouse while still held, and not to a new drawing of itself: the
        /// button was let go somewhere the release never reached (another window took the
        /// mouse). The drag is taken back, nothing written.
        /// </summary>
        private void CopyBox_LostMouseCapture(object sender, MouseEventArgs e)
        {
            if (!_copyBoxPointerDown || !ReferenceEquals(sender, _copyBoxElement)) return;
            if (Mouse.LeftButton == MouseButtonState.Pressed)
            {
                CopyBoxTrace($"the box lost the mouse while held, to {Mouse.Captured?.GetType().Name ?? "nothing"}");
                return;
            }
            CopyBoxTrace("the box lost the mouse with the button up: drag taken back");
            CancelCopyBoxDrag();
        }

        /// <summary>
        /// Esc while the box is held (seventh amendment): the box goes back to where the press
        /// found it and nothing is written. The box stays; a second Esc removes it.
        /// </summary>
        public void CancelCopyBoxDrag()
        {
            if (_copyBox is not { } box) return;
            bool held = _copyBoxPointerDown;
            _copyBoxPointerDown = false;
            StopCopyBoxScroll();
            if (held && _copyBoxElement?.IsMouseCaptured == true) Mouse.Capture(null);
            box.Start = _copyBoxPressStart;
            box.Offset = _copyBoxPressOffset;
            _copyBoxDragging = false;
            _copyBoxMoved = false;
            DrawCopyBox();
            if (GetPianoRollViewModel() is { } vm)
                vm.StatusText = "The copy box is back where it was; nothing was written. Esc again removes it.";
        }

        // ── Scrolling while the box is dragged near an edge (seventh amendment) ────

        /// <summary>
        /// Starts the edge scroll when the held pointer is within <see cref="CopyBoxEdgeZone"/>
        /// of the scroller's left or right edge, or beyond it; the timer stops itself once
        /// the pointer leaves the zone or the button is let go.
        /// </summary>
        private void WatchCopyBoxEdgeScroll()
        {
            if (CopyBoxEdgeScrollStep() == 0) { StopCopyBoxScroll(); return; }
            if (_copyBoxScrollTimer == null)
            {
                _copyBoxScrollTimer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input)
                {
                    Interval = System.TimeSpan.FromMilliseconds(30),
                };
                _copyBoxScrollTimer.Tick += CopyBoxScrollTimer_Tick;
            }
            if (!_copyBoxScrollTimer.IsEnabled) _copyBoxScrollTimer.Start();
        }

        private void CopyBoxScrollTimer_Tick(object? sender, EventArgs e)
        {
            if (!_copyBoxPointerDown || _copyBox == null || NoteCanvas == null
                || Mouse.LeftButton != MouseButtonState.Pressed || !IsLoaded)
            {
                StopCopyBoxScroll();
                return;
            }
            // The scroll asked for on the last tick has been laid out by now: the canvas has
            // moved under the still pointer, and the box follows it.
            MoveCopyBoxTo(Mouse.GetPosition(NoteCanvas));
            double step = CopyBoxEdgeScrollStep();
            if (step == 0 || DrawWindowScroller() is not { } scroller) { StopCopyBoxScroll(); return; }
            double target = Math.Clamp(scroller.HorizontalOffset + step, 0, Math.Max(0, scroller.ExtentWidth - scroller.ViewportWidth));
            if (target != scroller.HorizontalOffset) scroller.ScrollToHorizontalOffset(target);
        }

        /// <summary>
        /// How far one tick scrolls: negative toward the start, positive toward the end, 0
        /// outside the edge zones. Faster the deeper the pointer is in a zone.
        /// </summary>
        private double CopyBoxEdgeScrollStep()
        {
            if (DrawWindowScroller() is not { } scroller || scroller.ViewportWidth <= CopyBoxEdgeZone * 2) return 0;
            double x = Mouse.GetPosition(scroller).X;
            double depth;
            if (x < CopyBoxEdgeZone) depth = -(CopyBoxEdgeZone - x);
            else if (x > scroller.ViewportWidth - CopyBoxEdgeZone) depth = x - (scroller.ViewportWidth - CopyBoxEdgeZone);
            else return 0;
            double fraction = Math.Min(1.0, Math.Abs(depth) / CopyBoxEdgeZone);
            double step = CopyBoxSlowestStep + (CopyBoxFastestStep - CopyBoxSlowestStep) * fraction;
            return Math.Sign(depth) * step;
        }

        private void StopCopyBoxScroll() => _copyBoxScrollTimer?.Stop();

        private void FinishCopyBoxDrop(bool push)
        {
            _copyBoxDragging = false;
            if (_copyBox is not { } box) return;
            _copyBoxPlaced = 0;
            bool wrote = push ? PushCopyBox(box) : OverwriteWithCopyBox(box);
            CopyBoxTrace($"{(push ? "push" : "overwrite")} at {box.Start}: wrote={wrote}, placed {_copyBoxPlaced} of {box.Items.Count} event(s)");
            if (wrote)
            {
                // Second amendment: the box stays, moved up to sit just above what it wrote;
                // seventh: it carries the pitches it just wrote, so the next straight sideways
                // drag writes them again.
                box.Lift = OffsetJustAbove(box, box.Offset) - box.Offset;
                if (box.ByDegrees && _copyBoxDegreesUnavailable && GetPianoRollViewModel() is { } vm)
                    vm.StatusText = "Pasted keeping semitones: no key or mode is declared here to count scale degrees in.";
            }
            RenderContent();
        }

        // ── Pitches at the drop ───────────────────────────────────────────────────

        /// <summary>
        /// The pitch each copied pitch takes at the drop, per channel. Semitones: every
        /// pitch moves by the box's offset. Degrees: the channel's lowest copied pitch is
        /// carried to the row the box puts it on, counted in scale degrees of the pitch
        /// context in force at the drop (assigned mode, key signature, melody resource),
        /// and every other pitch of the channel moves by the same number of degrees.
        /// </summary>
        private Func<int, int> PitchMapFor(CopyBoxState box, int channel, out PitchContext ctx, bool preview = false)
        {
            // A preview (the landing outlines, drawn at every step of a drag) reads the same
            // answer but writes nothing to the Inspector and leaves the drop's flag alone.
            ctx = ResolveDropContext(channel, box.Start, quiet: preview);
            int offset = box.Offset;
            if (!box.ByDegrees)
                return p => Math.Clamp(p + offset, 0, 127);

            var channelPitches = box.Items
                .Where(i => i.SourceChannel == channel)
                .SelectMany(i => SoundingPitchesOf(i.Head))
                .ToList();
            if (channelPitches.Count == 0) return p => p;
            int reference = channelPitches.Min();
            // D384 sixth amendment (his report 2026-11-14, "losing notes and misplacing
            // them"): with no church mode in force the context carries no scale, and the
            // degree count below threw — after the drop had already cleared or shifted what
            // stood there. Degrees are counted in the key's own scale under a major or minor
            // key, and where no scale is declared at all the drop keeps semitones.
            var vmForScale = GetPianoRollViewModel();
            var scale = PitchContextResolver.DegreeScale(
                vmForScale != null && vmForScale.IsInputMode ? null : (vmForScale?.Composition ?? Composition),
                channel, box.Start, ctx);
            if (scale == null)
            {
                if (!preview) _copyBoxDegreesUnavailable = true;
                return p => Math.Clamp(p + offset, 0, 127);
            }
            int degrees = NoteTransposition.DegreeDistance(
                NoteTransposition.SnapToScale(reference, scale),
                NoteTransposition.SnapToScale(reference + offset, scale), scale);
            return p => Math.Clamp(NoteTransposition.TransposeDiatonic(p, degrees, scale), 0, 127);
        }

        private PitchContext ResolveDropContext(int channel, ulong at, bool quiet = false)
        {
            var vm = GetPianoRollViewModel();
            string? broken;
            PitchContext? resolved = vm != null && vm.IsInputMode
                ? PitchContextResolver.ResolveForAsset(vm.SourceAssetTemplate, out broken)
                : PitchContextResolver.Resolve(vm?.Composition ?? Composition, channel, at, out broken);
            if (broken != null && !quiet)
                TraceLogger.LogInspectorEvent("PianoRoll",
                    $"Copy box: channel {channel}'s pitch context could not be read ({broken}); semitones used.");
            return resolved ?? PitchContextResolver.NeutralChromatic();
        }

        /// <summary>A fresh copy of one item for the drop, at its new pitches.</summary>
        private static ChannelEvent CloneForDrop(TransferItem item, Func<int, int> map, PitchContext ctx)
        {
            if (item.Head is not ICloneable cloneable || cloneable.Clone() is not ChannelEvent copy)
                return item.Head;
            copy.MetricChronons = item.TotalLength;
            copy.AlteredByUser = true;
            switch (copy)
            {
                case ZyNote note:
                    ClearTieFlag(note, TieFlags.Right);
                    ClearTieFlag(note, TieFlags.Left);
                    note.MidiNoteNum = map(note.MidiNoteNum);
                    NoteTransposition.ApplySpelling(note, ctx);
                    break;
                case ZyAMNote am:
                    am.MidiNoteNum = map(am.MidiNoteNum);
                    break;
                case ZyChord chord:
                    foreach (var tone in chord.Notes)
                    {
                        tone.MidiNoteNum = map(tone.MidiNoteNum);
                        NoteTransposition.ApplySpelling(tone, ctx);
                    }
                    if (chord.RootMidiNoteNum is int root) chord.RootMidiNoteNum = map(root);
                    chord.Tie = TieFlags.None;   // D386: re-tied where it is cut again
                    foreach (var tone in chord.Notes)
                    {
                        tone.MetricChronons = item.TotalLength;
                        tone.Tie = TieFlags.None;   // D445 first amendment: nor tied alone
                    }
                    break;
            }
            return copy;
        }

        // True when the last drop was set to Degrees but a channel had no scale to count in.
        private bool _copyBoxDegreesUnavailable;

        /// <summary>
        /// The pitch map of every channel in the box. Read BEFORE the drop changes anything,
        /// so that a fault in reading the pitch context leaves the music as it stood.
        /// </summary>
        private Dictionary<int, (Func<int, int> Map, PitchContext Ctx)> CopyBoxPitchMaps(CopyBoxState box)
        {
            _copyBoxDegreesUnavailable = false;
            var maps = new Dictionary<int, (Func<int, int> Map, PitchContext Ctx)>();
            foreach (int ch in box.Channels)
            {
                var map = PitchMapFor(box, ch, out var ctx);
                maps[ch] = (map, ctx);
            }
            return maps;
        }

        private string CopyBoxPitchRule(CopyBoxState box)
            => !box.ByDegrees ? "keeping semitones"
                : _copyBoxDegreesUnavailable ? "keeping semitones (no scale is declared here to count degrees in)"
                : "keeping scale degrees";

        /// <summary>Writes the box's events into [start, start+length) on their own channels.</summary>
        private void WriteCopyBoxEvents(CopyBoxState box, Dictionary<int, (Func<int, int> Map, PitchContext Ctx)> maps)
        {
            foreach (var item in box.Items)
            {
                var (map, ctx) = maps[item.SourceChannel];
                var copy = CloneForDrop(item, map, ctx);
                copy.Channel = item.SourceChannel;   // fourth amendment
                ulong at = box.Start + (item.OriginalStart - box.OriginStart);
                if (!PlaceEventAtChronon(copy, at))
                {
                    CopyBoxTrace($"could not place a {copy.GetType().Name} of channel {item.SourceChannel} at {at}");
                    continue;
                }
                _copyBoxPlaced++;
                CutAtBarLines(copy);
            }
        }

        // ── Overwrite ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Overwrite (third amendment): on each of the box's channels everything from the
        /// box's start to its end is replaced by the box's events, rests included; a
        /// stretch of the span the copy did not cover takes artifacts (D107).
        /// </summary>
        private bool OverwriteWithCopyBox(CopyBoxState box)
        {
            ulong start = box.Start, end = box.Start + box.Length;
            var maps = CopyBoxPitchMaps(box);   // before anything is changed
            _activeEdit = BeginEdit($"Paste {box.Items.Count} copied events (overwrite)", box.Channels);
            _editAwaitingMenu = false;

            ulong oldEnd = MaterialEnd();
            EnsureMaterialLength(end);
            foreach (int ch in box.Channels) ClearChannelSpan(ch, start, end);
            WriteCopyBoxEvents(box, maps);
            foreach (int ch in box.Channels) FillGapsInSpan(ch, start, end);
            FillGrownMeasuresWithRests(oldEnd);

            CommitActiveEdit();
            TraceLogger.LogInspectorEvent("PianoRoll",
                $"Copy box: overwrote {DescribeLength(box.Length)} at {start} on channel(s) {string.Join(",", box.Channels.OrderBy(c => c))}, " +
                $"{CopyBoxPitchRule(box)}.");
            return true;
        }

        // ── Push ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// Push (fifth amendment): every channel moves right by the box's length from the
        /// drop point — an event sounding across the drop point is cut there, a note's two
        /// parts tied — and the opened span takes the box's events on its own channels and
        /// a rest on every other channel.
        /// </summary>
        private bool PushCopyBox(CopyBoxState box)
        {
            var measures = GetMeasuresList();
            if (measures == null) return false;
            ulong start = box.Start, len = box.Length, end = start + len;

            var maps = CopyBoxPitchMaps(box);   // before anything is changed
            var scope = AllChannels(measures, box.Channels);
            _activeEdit = BeginEdit($"Paste {box.Items.Count} copied events (push)", scope);
            _editAwaitingMenu = false;

            ulong oldEnd = MaterialEnd();
            // Room at the end first, and the measures grown for it emptied, so the shifted
            // music lands on clear bars (a new asset measure arrives already holding a rest).
            EnsureMaterialLength(oldEnd + len);
            measures = GetMeasuresList()!;
            foreach (int ch in scope) RemoveEventsFrom(ch, oldEnd, measures);

            foreach (int ch in scope)
            {
                foreach (var straddler in EventsOnChannel(ch, measures)
                             .Where(e => e.AbsoluteStartTime < start
                                         && e.AbsoluteStartTime + (e.MetricChronons ?? 0UL) > start)
                             .ToList())
                {
                    // The copy goes between the two parts, so they are not tied: the
                    // part after the copy is struck again.
                    var tail = CutEventAt(straddler, start);
                    if (straddler is ZyNote headNote && tail is ZyNote tailNote)
                    {
                        ClearTieFlag(headNote, TieFlags.Right);
                        ClearTieFlag(tailNote, TieFlags.Left);
                    }
                    else if (straddler is ZyChord headChord && tail is ZyChord tailChord)
                    {
                        headChord.Tie &= ~TieFlags.Right;
                        tailChord.Tie &= ~TieFlags.Left;
                    }
                }

                var toShift = EventsOnChannel(ch, measures)
                    .Where(e => e.AbsoluteStartTime >= start)
                    .OrderByDescending(e => e.AbsoluteStartTime)
                    .ToList();
                foreach (var evt in toShift)
                    RelocateEventToChronon(evt, evt.AbsoluteStartTime + len,
                        backfillOrigin: false, markAlteredByUser: false);
                foreach (var evt in toShift)
                    CutAtBarLines(evt);
            }

            WriteCopyBoxEvents(box, maps);
            foreach (int ch in scope)
            {
                if (box.Channels.Contains(ch)) FillGapsInSpan(ch, start, end);
                else FillHolesWithRests(ch, start, end);
            }
            FillGrownMeasuresWithRests(oldEnd);

            CommitActiveEdit();
            TraceLogger.LogInspectorEvent("PianoRoll",
                $"Copy box: pushed every channel right by {DescribeLength(len)} at {start} and wrote the copy on channel(s) " +
                $"{string.Join(",", box.Channels.OrderBy(c => c))}, {CopyBoxPitchRule(box)}.");
            return true;
        }

        /// <summary>
        /// Every channel the material has bars for, plus <paramref name="also"/>. Push
        /// moves EVERY channel (fifth amendment); a solo does not narrow it.
        /// </summary>
        private static HashSet<int> AllChannels(List<Measure> measures, IEnumerable<int> also)
        {
            var all = new HashSet<int>(also);
            foreach (var m in measures)
                for (int ch = 0; ch < m.ChannelCount; ch++)
                    if (m.GetChannelBar(ch) != null) all.Add(ch);
            return all;
        }

        private static IEnumerable<ChannelEvent> EventsOnChannel(int channel, List<Measure> measures)
        {
            foreach (var m in measures)
            {
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var e in bar.Events.ToList()) yield return e;
            }
        }

        private void RemoveEventsFrom(int channel, ulong fromAbs, List<Measure> measures)
        {
            foreach (var m in measures)
            {
                if (m.StartTime + m.Duration <= fromAbs) continue;
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var e in bar.Events.Where(e => e.AbsoluteStartTime >= fromAbs).ToList())
                    bar.RemoveEvent(e);
            }
        }

        /// <summary>
        /// Cuts one event in two at <paramref name="at"/>: the first part keeps the
        /// event, the second is a copy placed at <paramref name="at"/>. A note's two parts
        /// are tied; a rest, an artifact or a chord simply becomes two.
        /// </summary>
        private ChannelEvent? CutEventAt(ChannelEvent evt, ulong at)
        {
            ulong s = evt.AbsoluteStartTime;
            ulong e = s + (evt.MetricChronons ?? 0UL);
            if (at <= s || at >= e) return null;
            if (evt is not ICloneable c || c.Clone() is not ChannelEvent tail) return null;

            bool hadRight = evt is ZyNote n0 && (n0.Tie & TieFlags.Right) != 0;
            evt.MetricChronons = at - s;
            tail.MetricChronons = e - at;
            if (evt is ZyNote head && tail is ZyNote tailNote)
            {
                ApplyTieFlags(head, addRight: true, addLeft: false);
                ClearTieFlag(tailNote, TieFlags.Right);
                ClearTieFlag(tailNote, TieFlags.Left);
                ApplyTieFlags(tailNote, addRight: hadRight, addLeft: true);
            }
            else if (evt is ZyChord headChord && tail is ZyChord tailChord)
            {
                // D386: a chord's two parts are tied, as a note's are.
                bool chordHadRight = (headChord.Tie & TieFlags.Right) != 0;
                headChord.Tie |= TieFlags.Right;
                tailChord.Tie = TieFlags.Left | (chordHadRight ? TieFlags.Right : TieFlags.None);
                foreach (var tone in headChord.Notes) tone.MetricChronons = headChord.MetricChronons;
                foreach (var tone in tailChord.Notes) tone.MetricChronons = tailChord.MetricChronons;
            }
            return PlaceEventAtChronon(tail, at) ? tail : null;
        }

        /// <summary>
        /// Cuts a metric event that runs past its measure's end at every bar line it
        /// crosses. A-metric bars are exempt (D112). Notes go through the tied split.
        /// </summary>
        private void CutAtBarLines(ChannelEvent evt)
        {
            var measures = GetMeasuresList();
            if (measures == null) return;
            var current = evt;
            for (int guard = 0; guard < 4096; guard++)
            {
                var m = measures.FirstOrDefault(x =>
                    current.AbsoluteStartTime >= x.StartTime && current.AbsoluteStartTime < x.StartTime + x.Duration);
                if (m == null) return;
                if (m.GetChannelBar(current.Channel) is ChannelBar_AMetricVoice) return;
                ulong mEnd = m.StartTime + m.Duration;
                ulong eEnd = current.AbsoluteStartTime + (current.MetricChronons ?? 0UL);
                if (eEnd <= mEnd) return;
                var next = CutEventAt(current, mEnd);
                if (next == null) return;
                current = next;
            }
        }

        // ── Length of the material ────────────────────────────────────────────────

        private ulong MaterialEnd()
        {
            var measures = GetMeasuresList();
            return measures == null || measures.Count == 0
                ? 0UL
                : measures[measures.Count - 1].StartTime + measures[measures.Count - 1].Duration;
        }

        /// <summary>
        /// Grows the material until it reaches <paramref name="requiredEnd"/>: the asset
        /// workspace by its own measures, a composition by measures in its last meter.
        /// The new bars take the last bar's own registered meter
        /// (<see cref="Composition.InsertMeasureLike"/>): before 2026-11-09 they were made by
        /// <see cref="Composition.AddMeasure"/> from the last bar's numbers, a meter never
        /// registered, which reads as 4/4 — so a 3/4 piece pushed past its end grew 4/4 bars
        /// (found at D471, fixed at his "Yes, fix that").
        /// </summary>
        private void EnsureMaterialLength(ulong requiredEnd)
        {
            var vm = GetPianoRollViewModel();
            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
            {
                EnsureWorkspaceLength(requiredEnd);
                return;
            }
            if (Composition == null) return;
            for (int guard = 0; guard < 4096 && MaterialEnd() < requiredEnd; guard++)
            {
                var last = Composition.Measures.LastOrDefault();
                if (last == null) return;
                Composition.InsertMeasureLike(Composition.Measures.Count, last);
            }
        }

        /// <summary>
        /// Every hole in the measures grown past <paramref name="oldEnd"/> takes a rest on
        /// every channel, so no channel has an undefined region (D363).
        /// </summary>
        private void FillGrownMeasuresWithRests(ulong oldEnd)
        {
            ulong newEnd = MaterialEnd();
            if (newEnd <= oldEnd) return;
            var measures = GetMeasuresList();
            if (measures == null) return;
            foreach (int ch in AllChannels(measures, Array.Empty<int>()))
                FillHolesWithRests(ch, oldEnd, newEnd);
        }

        /// <summary>Fills each hole of [start, end) on one channel with rests, one per bar crossed.</summary>
        private void FillHolesWithRests(int channel, ulong start, ulong end)
        {
            var measures = GetMeasuresList();
            if (measures == null) return;
            foreach (var (s, e) in ComputeHolesInSpan(channel, start, end))
            {
                foreach (var m in measures)
                {
                    ulong ms = m.StartTime, me = m.StartTime + m.Duration;
                    ulong a = Math.Max(s, ms), b = Math.Min(e, me);
                    if (b > a) AddSpanningFill(channel, a, b - a, restFill: true);
                }
            }
        }
    }
}
