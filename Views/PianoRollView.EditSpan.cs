using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;
using Zylafaun.Models.Spans;

namespace Zylafaun.Views
{
    /// <summary>
    /// The EditSpan in the cursor lane — ruling D480 (his order 2026-11-09): "a facility for
    /// marking spans in the Cursor Lane; they should have markers, and the span between the
    /// markers should be bright yellow but it should be in the background, so the cursor and
    /// other markers write on top of it." The span itself is <see cref="MarkedSpans.EditSpan"/>,
    /// reachable from any method.
    ///
    /// <para>Marking: Ctrl+click on the cursor lane marks the first end, a second Ctrl+click
    /// the other end (either order), and a Ctrl+click on a set span begins a new one (D480
    /// first amendment; it was Shift+click). The lane's right-click menu clears it and applies
    /// an agent over it (D480 second amendment; its Span starts here / Span ends here items
    /// are gone). Each end lands on the Snap To value when Snap is on, else on the nearest
    /// sixteenth, and either end of a set span drags left and right (D480 third amendment). The span is
    /// drawn in the lane's background canvas: a bright yellow band between two gold marker
    /// lines, under the bar lines, the marker triangles and the playhead grip. It belongs to
    /// the material shown, and goes when a different composition or asset comes in.</para>
    ///
    /// <para>D480 fourth amendment (his order 2026-11-11): named the EDIT span (it was the
    /// ActiveSpan); it applies to every channel until channels are chosen from the menu's
    /// Channels submenu — All channels, then one line per channel the roll shows, ticked when
    /// chosen; a span limited to some channels names them in its band ("Ch 2, 4") and in the
    /// status line.</para>
    /// </summary>
    public partial class PianoRollView
    {
        // Internal: the Notation's span lane (D566) draws the span in the same two colours.
        internal static readonly Brush _editSpanFill = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0x00)));
        internal static readonly Brush _editSpanMarker = Freeze(new SolidColorBrush(Color.FromRgb(0xE0, 0xA0, 0x00)));
        private const double EditSpanMarkerWidth = 2;

        private static Brush Freeze(Brush brush) { brush.Freeze(); return brush; }

        private void HookEditSpan()
        {
            MarkedSpans.EditSpan.Changed -= OnEditSpanChanged;
            MarkedSpans.EditSpan.Changed += OnEditSpanChanged;
            HookEditSpanDrag();
        }

        private void UnhookEditSpan() => MarkedSpans.EditSpan.Changed -= OnEditSpanChanged;

        private void OnEditSpanChanged(object? sender, EventArgs e)
        {
            try { DrawLaneBars(); } catch { }
        }

        /// <summary>The span belongs to the material shown: new material clears it.</summary>
        private void ClearEditSpanForNewMaterial() => MarkedSpans.EditSpan.Clear();

        /// <summary>
        /// The place a span end takes for <paramref name="ticks"/>, held inside the timeline.
        /// D480 third amendment (his order 2026-11-11: "they should snap to whatever value is
        /// set in the Snap To Lane when it's activated"): with Snap on, the nearest line of
        /// the Snap To value (Whole, 1/2, 1/4, 1/8, 1/16), counted from the start of the bar
        /// the place lies in, a bar line included; with Snap off, the nearest sixteenth, as
        /// before.
        /// </summary>
        private ulong EditSpanChrononAt(double ticks)
        {
            double at = Math.Max(0, ticks);
            double end = Math.Max(0, (double)GetActiveTimelineEnd());
            int division = VM is { SnapEnabled: true } vm ? vm.SnapToGridDivision : 0;
            if (division <= 0)
            {
                double sixteenth = ChrononTime.CHRONONS_PER_QUARTER_NOTE / 4.0;
                return (ulong)Math.Min(Math.Round(at / sixteenth) * sixteenth, end);
            }
            double unit = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (double)division;
            var measures = GetActiveMeasures();
            var measure = measures?.FirstOrDefault(m => at >= m.StartTime && at < m.EndTime);
            if (measure == null)
                return (ulong)Math.Min(Math.Round(at / unit) * unit, end);
            // The lines inside the bar, and the bar's own end: the nearest wins.
            double inBar = Math.Round((at - measure.StartTime) / unit) * unit + measure.StartTime;
            if (inBar > measure.EndTime || Math.Abs(measure.EndTime - at) < Math.Abs(inBar - at))
                inBar = measure.EndTime;
            return (ulong)Math.Min(inBar, end);
        }

        // ── D480 third amendment: the span's ends drag left and right ────────────────
        // His report 2026-11-12: "I can no longer slide the terminals of a span." The reach
        // was measured from the wrong place: the cursor lane's canvas stands its margin (4
        // pixels) right of the timeline's origin, and everything drawn in it is placed that
        // much left, but a press was read as if the canvas stood at the origin. So the place
        // an end could be taken hold of lay 4 pixels right of the gold line, and a press on
        // the line's left side or on the yellow beside the right end missed it. Every press
        // in the lane is now read in timeline pixels (MarkerLaneContentX), the reach is
        // centred on the line drawn, and it is a little wider.
        private const double EditSpanGrabPixels = 6;
        private ulong? _draggedSpanFixedEnd;      // the end that stays while the other is dragged
        private MarkedSpan.State? _spanBeforeDrag; // the span as the drag found it, for its undo record
        private bool _draggingLoneSpanEnd;        // D480 sixth amendment: the one end of a span being marked is dragged
        private bool _editSpanDragHooked;

        /// <summary>
        /// The timeline x (the pixels <see cref="TicksToPixels"/> gives) of the pointer over
        /// the cursor lane: its place in the lane's canvas plus the canvas's margin, which
        /// every drawing in the lane takes off (<see cref="GetMarkerLaneOriginPx"/>).
        /// </summary>
        private double MarkerLaneContentX(MouseEventArgs e)
            => MarkerLaneContentX(e.GetPosition(MarkerLaneCanvas).X);

        /// <summary>The timeline x of a place <paramref name="canvasX"/> in the cursor lane's canvas.</summary>
        internal double MarkerLaneContentX(double canvasX) => canvasX + GetMarkerLaneOriginPx();

        /// <summary>The span end (its chronon) within reach of timeline x, or null.</summary>
        internal ulong? EditSpanEndNear(double contentX)
        {
            var span = MarkedSpans.EditSpan;
            ulong? best = null;
            double bestDistance = EditSpanGrabPixels;
            foreach (var end in new[] { span.Start, span.End })
            {
                if (end is not ulong at) continue;
                double d = Math.Abs(TicksToPixels(at) - contentX);
                if (d <= bestDistance) { bestDistance = d; best = at; }
            }
            return best;
        }

        /// <summary>
        /// A plain press on the cursor lane within reach of a span end begins dragging that
        /// end; true when it did (the press is then not a cursor move).
        /// </summary>
        private bool TryBeginEditSpanDrag(MouseButtonEventArgs e)
        {
            if (MarkerLaneCanvas == null) return false;
            var span = MarkedSpans.EditSpan;
            if (!span.HasStart && !span.HasEnd) return false;
            double x = MarkerLaneContentX(e);
            // D480 sixth amendment: the one end of a span still being marked drags too.
            if (EditSpanEndNear(x) is not ulong held) return false;
            _spanBeforeDrag = span.Capture();
            if (span.IsSet)
                _draggedSpanFixedEnd = held == span.Start!.Value ? span.End!.Value : span.Start!.Value;
            else
                _draggingLoneSpanEnd = true;
            MarkerLaneCanvas.CaptureMouse();
            return true;
        }

        /// <summary>
        /// D480 sixth amendment (his order 2026-11-12: "I should be able to adjust the start
        /// point even if I haven't added the end point"): the one end of a span still being
        /// marked moves to the snapped place under timeline x. True when it moved.
        /// </summary>
        internal bool MoveLoneEditSpanEndTo(double contentX)
            => MoveLoneEditSpanEndToTicks(PixelsToTicks(Math.Max(0, contentX)));

        /// <summary>The lone end moved to the snapped place for <paramref name="ticks"/>; true when it moved.</summary>
        private bool MoveLoneEditSpanEndToTicks(double ticks)
        {
            var span = MarkedSpans.EditSpan;
            if (span.IsSet || span.Start is not ulong was || span.HasEnd) return false;
            ulong moving = EditSpanChrononAt(ticks);
            if (moving == was) return false;
            span.SetStart(moving);
            if (VM != null) VM.StatusText = $"Edit span begins at {DescribeSpanPlace(moving)}. Ctrl+click the cursor lane where it ends.";
            return true;
        }

        private void HookEditSpanDrag()
        {
            if (_editSpanDragHooked || MarkerLaneCanvas == null) return;
            _editSpanDragHooked = true;
            MarkerLaneCanvas.MouseMove += (_, e) =>
            {
                double x = MarkerLaneContentX(e);
                if (_draggingLoneSpanEnd)
                {
                    MoveLoneEditSpanEndTo(x);
                    e.Handled = true;
                    return;
                }
                if (_draggedSpanFixedEnd is ulong fixedEnd)
                {
                    MoveDraggedSpanEndToTicks(fixedEnd, PixelsToTicks(Math.Max(0, x)));
                    e.Handled = true;
                    return;
                }
                // The pointer shows where an end can be taken hold of.
                MarkerLaneCanvas.Cursor = EditSpanEndNear(x) is not null ? Cursors.SizeWE : null;
            };
            MarkerLaneCanvas.MouseLeftButtonUp += (_, e) =>
            {
                if (_draggedSpanFixedEnd is null && !_draggingLoneSpanEnd) return;
                _draggedSpanFixedEnd = null;
                _draggingLoneSpanEnd = false;
                FinishEditSpanDrag();
                MarkerLaneCanvas.ReleaseMouseCapture();
                e.Handled = true;
            };
            MarkerLaneCanvas.LostMouseCapture += (_, __) =>
            {
                FinishEditSpanDrag();
                _draggedSpanFixedEnd = null;
                _draggingLoneSpanEnd = false;
            };
        }

        /// <summary>The dragged end of a set span moved to the snapped place for <paramref name="ticks"/>, the other end standing.</summary>
        private void MoveDraggedSpanEndToTicks(ulong fixedEnd, double ticks)
        {
            ulong moving = EditSpanChrononAt(ticks);
            var span = MarkedSpans.EditSpan;
            if (moving != fixedEnd && (span.Start != Math.Min(moving, fixedEnd) || span.End != Math.Max(moving, fixedEnd)))
            {
                span.Set(fixedEnd, moving);
                AnnounceEditSpan();
            }
        }

        // ── D566: the same span marked, moved and cleared from the Notation's span lane ──
        // The Notation reads its lanes in its own geometry and hands the roll a time; the roll
        // snaps it, records the undo step and announces the span exactly as for its own lane.

        /// <summary>D566: a Ctrl+click in the Notation's span lane at <paramref name="chronon"/>.</summary>
        internal void MarkEditSpanEndFromAnotherSurface(ulong chronon) => MarkEditSpanEndAt(chronon);

        /// <summary>
        /// D566: a press in the Notation's span lane on one end of the span
        /// (<paramref name="heldEnd"/>, its time as the span holds it) begins dragging that
        /// end. False when the span has no end there.
        /// </summary>
        internal bool BeginEditSpanEndDragFromAnotherSurface(ulong heldEnd)
        {
            var span = MarkedSpans.EditSpan;
            if (span.Start != heldEnd && span.End != heldEnd) return false;
            _spanBeforeDrag = span.Capture();
            if (span.IsSet)
                _draggedSpanFixedEnd = heldEnd == span.Start!.Value ? span.End!.Value : span.Start!.Value;
            else
                _draggingLoneSpanEnd = true;
            return true;
        }

        /// <summary>D566: the end held from the Notation moved to the snapped place for <paramref name="chronon"/>.</summary>
        internal void MoveEditSpanEndFromAnotherSurface(double chronon)
        {
            if (_draggingLoneSpanEnd) MoveLoneEditSpanEndToTicks(chronon);
            else if (_draggedSpanFixedEnd is ulong fixedEnd) MoveDraggedSpanEndToTicks(fixedEnd, chronon);
        }

        /// <summary>D566: the end held from the Notation let go: the whole drag is one undo step.</summary>
        internal void EndEditSpanEndDragFromAnotherSurface()
        {
            _draggedSpanFixedEnd = null;
            _draggingLoneSpanEnd = false;
            FinishEditSpanDrag();
        }

        /// <summary>D566: a right-click in the Notation's span lane: this lane's menu, at the pointer.</summary>
        internal bool ShowEditSpanMenuFromAnotherSurface(UIElement target)
        {
            var menu = BuildEditSpanMenu();
            if (menu == null) return false;
            menu.PlacementTarget = target;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menu.IsOpen = true;
            return true;
        }

        /// <summary>
        /// Ctrl+click: the first end of a new span, then its other end; on a set span a new
        /// span begins. A second end at the first end's place is refused.
        /// </summary>
        internal void MarkEditSpanEndAt(double ticks)
        {
            var span = MarkedSpans.EditSpan;
            ulong at = EditSpanChrononAt(ticks);
            var before = span.Capture();
            if (!span.HasStart || span.IsSet || (span.HasStart && span.HasEnd))
            {
                span.Clear();
                span.SetStart(at);
                if (VM != null) VM.StatusText = $"Edit span begins at {DescribeSpanPlace(at)}. Ctrl+click the cursor lane where it ends.";
                RecordEditSpanChange($"Edit span begun at {DescribeSpanPlace(at)}", before);
                return;
            }
            if (span.Start == at)
            {
                if (VM != null) VM.StatusText = "The span's other end must be somewhere else.";
                return;
            }
            span.SetEnd(at);
            AnnounceEditSpan();
            RecordEditSpanChange($"Edit span ended at {DescribeSpanPlace(at)}", before);
        }

        // ── Undo (his report 2026-11-12: "Control-Z doesn't work on the span adjustments/settings") ──
        // Every change he makes to the edit span — an end marked, an end dragged, the span
        // cleared, its channels chosen — is one step in the roll's undo history, beside the
        // note edits, so Ctrl+Z puts the span back as it stood and Ctrl+Shift+Z puts the
        // change back again. A span cleared because other material came in is not a step.

        /// <summary>The material the span belongs to: the asset being made, else the composition.</summary>
        private object? EditSpanDocument => IsWorkspaceTimelineActive ? VM?.InputWorkspace : _composition;

        /// <summary>
        /// Records the change from <paramref name="before"/> to the span as it now stands as
        /// one undo step; nothing when the span did not change or no material is open.
        /// </summary>
        private void RecordEditSpanChange(string description, MarkedSpan.State before)
        {
            var span = MarkedSpans.EditSpan;
            var after = span.Capture();
            if (after.SameAs(before)) return;
            var document = EditSpanDocument;
            if (document == null) return;
            Services.Editing.EditHistory.EnterDocument(document);
            Services.UndoRedoManager.Instance.Push(description,
                undo: () => RestoreEditSpan(document, before, "Undone", description),
                redo: () => RestoreEditSpan(document, after, "Redone", description));
        }

        /// <summary>
        /// Puts the span back as <paramref name="state"/> holds it, when the material it was
        /// marked on is still the one shown; a span from other material is never put back.
        /// </summary>
        private void RestoreEditSpan(object document, MarkedSpan.State state, string verb, string description)
        {
            if (!ReferenceEquals(document, EditSpanDocument) || !Services.Editing.EditHistory.IsCurrentDocument(document))
            {
                Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' was not {verb.ToLowerInvariant()}: it belongs to material that is no longer open.");
                return;
            }
            MarkedSpans.EditSpan.Restore(state);
            AnnounceEditSpan();
            if (VM != null) VM.StatusText = $"{verb}: {description}. " + VM.StatusText;
            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("EditHistory", $"{verb}: {description}.");
        }

        /// <summary>A drag of a span end has ended: the whole drag is one undo step.</summary>
        private void FinishEditSpanDrag()
        {
            if (_spanBeforeDrag is not MarkedSpan.State before) return;
            _spanBeforeDrag = null;
            var span = MarkedSpans.EditSpan;
            string where = span.IsSet
                ? $"{DescribeSpanPlace(span.Start!.Value)} to {DescribeSpanPlace(span.End!.Value)}"
                : span.Start is ulong lone ? DescribeSpanPlace(lone) : "";
            RecordEditSpanChange($"Edit span end moved ({where})", before);
        }

        private void AnnounceEditSpan()
        {
            var span = MarkedSpans.EditSpan;
            if (VM == null) return;
            string channels = span.AppliesToAllChannels ? "all channels" : DescribeSpanChannels(span);
            if (span.IsSet)
                VM.StatusText = $"Edit span: {DescribeSpanPlace(span.Start!.Value)} to {DescribeSpanPlace(span.End!.Value)}, {channels}.";
            else if (span.HasStart || span.HasEnd)
                VM.StatusText = $"Edit span: one end at {DescribeSpanPlace(span.Start ?? span.End!.Value)}, {channels}.";
            else
                VM.StatusText = "Edit span cleared.";
        }

        /// <summary>"channel 2 (Soprano)", "channels 2 (Soprano) and 4 (Bass)": the channels chosen, by number and name.</summary>
        private string DescribeSpanChannels(MarkedSpan span)
        {
            var names = span.Channels.Select(ChannelLabel).ToList();
            if (names.Count == 1) return "channel " + names[0];
            return "channels " + string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
        }

        /// <summary>A channel's number, with its name when it has one: "2 (Soprano)".</summary>
        private string ChannelLabel(int channel)
        {
            string? name = _composition?.GetChannelMetadata(channel)?.Name;
            return string.IsNullOrWhiteSpace(name) ? channel.ToString() : $"{channel} ({name})";
        }

        /// <summary>
        /// The channels the Channels submenu lists: those the roll shows, else every surface
        /// channel of the composition, lowest first.
        /// </summary>
        private List<int> EditSpanChannelChoices()
        {
            var shown = RollChannelIndices()?.ToList();
            if (shown != null && shown.Count > 0) return shown.OrderBy(c => c).ToList();
            if (_composition == null) return new List<int>();
            return _composition.ChannelMetadata.Values
                .Where(m => m.IsSurface && !m.IsFoundation)
                .Select(m => m.ChannelIndex)
                .OrderBy(c => c)
                .ToList();
        }

        /// <summary>"M3" for a chronon in bar 3, "M3 + 1.5 beats" inside it; "the end" past the last bar.</summary>
        private string DescribeSpanPlace(ulong chronon)
        {
            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0) return chronon.ToString();
            var measure = measures.FirstOrDefault(m => chronon >= m.StartTime && chronon < m.EndTime);
            if (measure == null) return chronon >= measures[^1].EndTime ? "the end" : chronon.ToString();
            ulong into = chronon - measure.StartTime;
            if (into == 0) return $"M{measure.MeasureNumber}";
            double beats = into / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            return $"M{measure.MeasureNumber} + {beats:0.##} beats";
        }

        /// <summary>
        /// D480 second amendment: an agent was chosen from the cursor lane's Apply agent
        /// submenu. The main window runs it over <see cref="MarkedSpans.EditSpan"/>.
        /// </summary>
        public event EventHandler<SpanAgent>? ApplyAgentToSpanRequested;

        /// <summary>
        /// The lane's right-click menu (D480 second amendment, his order 2026-11-10): Clear
        /// span first, then Apply agent, whose submenu lists every agent that can be applied
        /// to the span (<see cref="SpanAgents.All"/>; today the counterpoint agent alone). The
        /// span's ends are marked by Ctrl+click only; the menu no longer marks them.
        /// </summary>
        private void MarkerLaneCanvas_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (MarkerLaneCanvas == null) return;
            // W + right click belongs to the zoom (D364 third amendment).
            if (Keyboard.IsKeyDown(Key.W)) return;
            var menu = BuildEditSpanMenu();
            if (menu == null) return;
            menu.PlacementTarget = MarkerLaneCanvas;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menu.IsOpen = true;
            e.Handled = true;
        }

        /// <summary>
        /// The span's menu (Clear span, Channels, Apply agent), for this lane and the
        /// Notation's span lane (D566); null when no bars are shown. The caller places it.
        /// </summary>
        private ContextMenu? BuildEditSpanMenu()
        {
            var measures = GetActiveMeasures();
            if (measures == null || measures.Count == 0) return null;

            var span = MarkedSpans.EditSpan;

            var menu = Controls.DarkContextMenu.Create();

            var clear = new MenuItem { Header = "Clear span", IsEnabled = span.HasStart || span.HasEnd };
            clear.Click += (_, __) =>
            {
                var before = span.Capture();
                span.Clear();
                AnnounceEditSpan();
                RecordEditSpanChange("Edit span cleared", before);
            };
            menu.Items.Add(clear);

            // D480 fourth amendment: the channels the span applies to. All channels is the
            // default; a channel ticked makes the span apply to the ticked channels alone.
            // The submenu stays open, so several can be ticked in turn.
            var choices = EditSpanChannelChoices();
            var channelsItem = new MenuItem { Header = "Channels", IsEnabled = choices.Count > 0 && !(VM?.IsAssetMode ?? false) };
            // The dark menu draws no tick, so a chosen line carries one in its text.
            static string Ticked(bool on, string text) => (on ? "✓  " : "   ") + text;
            var all = new MenuItem { StaysOpenOnClick = true };
            var perChannel = new List<(MenuItem Item, int Channel)>();
            void Refresh()
            {
                all.Header = Ticked(span.AppliesToAllChannels, "All channels");
                foreach (var (item, channel) in perChannel)
                    item.Header = Ticked(!span.AppliesToAllChannels && span.AppliesTo(channel), "Channel " + ChannelLabel(channel));
            }
            all.Click += (_, __) =>
            {
                var before = span.Capture();
                span.SetChannels(null);
                Refresh();
                AnnounceEditSpan();
                RecordEditSpanChange("Edit span set to all channels", before);
            };
            channelsItem.Items.Add(all);
            channelsItem.Items.Add(Controls.DarkContextMenu.CreateSeparator());
            foreach (int channel in choices)
            {
                int c = channel;
                var item = new MenuItem { StaysOpenOnClick = true };
                item.Click += (_, __) =>
                {
                    var before = span.Capture();
                    span.ToggleChannel(c);
                    Refresh();
                    AnnounceEditSpan();
                    RecordEditSpanChange($"Edit span channel {c} {(span.AppliesTo(c) && !span.AppliesToAllChannels ? "chosen" : "taken off")}", before);
                };
                perChannel.Add((item, c));
                channelsItem.Items.Add(item);
            }
            Refresh();
            menu.Items.Add(channelsItem);

            // Greyed until both ends stand: an agent works over a whole span.
            var apply = new MenuItem { Header = "Apply agent", IsEnabled = span.IsSet };
            if (!span.IsSet)
            {
                apply.ToolTip = "Mark both ends of the span first: Ctrl+click the cursor lane at each end.";
                ToolTipService.SetShowOnDisabled(apply, true);
            }
            foreach (var agent in SpanAgents.All)
            {
                var chosen = agent;
                var item = new MenuItem { Header = SpanAgents.MenuName(chosen) };
                item.Click += (_, __) => ApplyAgentToSpanRequested?.Invoke(this, chosen);
                apply.Items.Add(item);
            }
            menu.Items.Add(apply);

            // D583 eighth amendment (2026-12-25, his "yes, build that command"): one command
            // for generating again what the piece's own generator generated. It marks the
            // edit span over the passage the piece holds (the whole piece, where it was
            // composed whole) and opens the Apply box with the piece's agent, its seed and
            // its staves chosen.
            var passage = VM is { IsAssetMode: false }
                ? Services.Composing.CounterpointAgentApplication.StoredPassageOf(_composition) : null;
            var again = new MenuItem { Header = "Generate this passage again", IsEnabled = passage is not null };
            if (passage is null)
            {
                again.ToolTip = "For a piece a counterpoint agent generated: the piece keeps the agent, its seed and the passage.";
                ToolTipService.SetShowOnDisabled(again, true);
            }
            else
            {
                var stored = passage.Value;
                again.Click += (_, __) =>
                {
                    var before = span.Capture();
                    span.Set(stored.Start, stored.Start + stored.Duration);
                    AnnounceEditSpan();
                    RecordEditSpanChange("Edit span set to the generated passage", before);
                    GenerateAgainRequested?.Invoke(this, EventArgs.Empty);
                };
            }
            menu.Items.Add(again);
            return menu;
        }

        /// <summary>
        /// D583 eighth amendment: "Generate this passage again" was chosen and the edit span
        /// now stands over the passage the piece holds. The main window opens the Apply box
        /// set for the piece's own agent.
        /// </summary>
        public event EventHandler? GenerateAgainRequested;

        /// <summary>
        /// Draws the EditSpan into the marker lane's background canvas: the yellow band
        /// between its ends and a gold marker line at each end that stands. Called first
        /// by <see cref="DrawLaneBars"/>, so everything else in the lane draws over it.
        /// </summary>
        private void DrawEditSpanBackground(double markerOriginPx, double laneHeight)
        {
            if (MarkerBarsCanvas == null) return;
            var span = MarkedSpans.EditSpan;
            if (!span.HasStart && !span.HasEnd) return;

            double? xs = span.Start.HasValue ? ConvertPositionToPixels(unchecked((long)span.Start.Value)) - markerOriginPx : null;
            double? xe = span.End.HasValue ? ConvertPositionToPixels(unchecked((long)span.End.Value)) - markerOriginPx : null;

            if (span.IsSet && xs.HasValue && xe.HasValue && xe.Value > xs.Value)
            {
                var band = new Rectangle
                {
                    Width = xe.Value - xs.Value,
                    Height = laneHeight,
                    Fill = _editSpanFill,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(band, xs.Value);
                Canvas.SetTop(band, 0);
                MarkerBarsCanvas.Children.Add(band);

                // D480 fourth amendment: a span limited to some channels names them in the
                // band — "Ch 2, 4" — in black on the yellow, cut to the band's width.
                if (!span.AppliesToAllChannels)
                {
                    var label = new TextBlock
                    {
                        Text = "Ch " + string.Join(", ", span.Channels),
                        Foreground = Brushes.Black,
                        FontSize = Math.Max(8, Math.Min(11, laneHeight - 2)),
                        FontWeight = FontWeights.SemiBold,
                        MaxWidth = Math.Max(0, xe.Value - xs.Value - 6),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(label, xs.Value + 4);
                    Canvas.SetTop(label, 0);
                    MarkerBarsCanvas.Children.Add(label);
                }
            }
            if (xs.HasValue) MarkerBarsCanvas.Children.Add(EditSpanMarkerLine(xs.Value, laneHeight));
            if (xe.HasValue && xe != xs) MarkerBarsCanvas.Children.Add(EditSpanMarkerLine(xe.Value, laneHeight));
        }

        /// <summary>The Tag of the two strokes that make the chevron of a span being marked.</summary>
        internal const string EditSpanChevronTag = "EditSpanChevron";
        private const double EditSpanChevronHalfWidth = 4;
        private const double EditSpanChevronTop = 1;
        private const double EditSpanChevronTip = 13;

        /// <summary>
        /// D480 fifth amendment (his order 2026-11-12): while a span is being marked — its
        /// first end stands and the other does not yet — a downward chevron stands over that
        /// end, its point on the place. His reason: the one gold line "can't be seen when it's
        /// up against the bar line" (the bar line is drawn over it). The chevron is drawn last
        /// in the triangles canvas, over the bar lines and the marker triangles, in the span's
        /// gold over a black edge so it shows on the white lane and on a green key marker
        /// alike. It goes when the second end is marked (the yellow band then shows the span)
        /// or the span is cleared.
        /// </summary>
        private void DrawEditSpanChevron(double markerOriginPx)
        {
            if (MarkerTrianglesCanvas == null) return;
            var span = MarkedSpans.EditSpan;
            if (span.IsSet || !(span.Start ?? span.End).HasValue) return;
            double x = ConvertPositionToPixels(unchecked((long)(span.Start ?? span.End)!.Value)) - markerOriginPx;
            // His correction the same day ("Chevron was wrong"): not an open V but a filled
            // isosceles triangle narrower than an equilateral one, the point where its two
            // equal sides meet turned down onto the place. 8 wide and 12 high: 37 degrees
            // at the point.
            MarkerTrianglesCanvas.Children.Add(new Polygon
            {
                Points = new PointCollection(new[]
                {
                    new Point(x - EditSpanChevronHalfWidth, EditSpanChevronTop),
                    new Point(x + EditSpanChevronHalfWidth, EditSpanChevronTop),
                    new Point(x, EditSpanChevronTip)
                }),
                Fill = _editSpanMarker,
                Stroke = Brushes.Black,
                StrokeThickness = 0.75,
                StrokeLineJoin = PenLineJoin.Miter,
                IsHitTestVisible = false,
                Tag = EditSpanChevronTag
            });
        }

        private static Line EditSpanMarkerLine(double x, double laneHeight) => new()
        {
            X1 = x, X2 = x, Y1 = 0, Y2 = laneHeight,
            Stroke = _editSpanMarker,
            StrokeThickness = EditSpanMarkerWidth,
            IsHitTestVisible = false
        };
    }
}
