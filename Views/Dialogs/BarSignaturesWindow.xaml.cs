using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Zylafaun.Models;
using Zylafaun.Services.Notation;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>What an edit made through the signatures window did; the roll refreshes on it.</summary>
    public sealed class BarSignaturesEditedEventArgs : EventArgs
    {
        public BarSignaturesEditedEventArgs(bool meterChanged, string summary)
        {
            MeterChanged = meterChanged;
            Summary = summary;
        }

        /// <summary>True when a time signature changed, so measures moved and the roll must redraw whole.</summary>
        public bool MeterChanged { get; }
        public string Summary { get; }
    }

    /// <summary>
    /// The piano roll's bar-signatures window (his order 2026-10-24, D398): for one
    /// measure, a column of lanes, one per channel the roll shows, each beginning with
    /// the channel's number in the channel's colour and continuing with a staff carrying
    /// the channel's clef, its key signature and the time signature in effect over that
    /// measure, then the channel's name (D398 sixth amendment). A signature that comes into
    /// effect at the measure's start or inside it is drawn in the highlight colour.
    /// Modeless; a double-click on another measure number refills it through
    /// <see cref="ShowMeasure"/>; the chrome's red X closes it. No tooltips. Topmost (D398
    /// eighth amendment), except while a window that waits for an answer is open.
    /// A click on a staff opens the editor for that channel (D399), whose changes are
    /// written through <see cref="BarSignatureEditor"/> and announced by
    /// <see cref="SignaturesEdited"/>.
    /// </summary>
    public partial class BarSignaturesWindow : DialogLiteWindow
    {
        private Composition? _composition;
        private Measure? _measure;
        private List<int>? _channelIndices;

        /// <summary>The measure the window shows, so a marker change can refill it.</summary>
        public int MeasureNumber { get; private set; }

        /// <summary>Raised after an edit made from this window (or its undo or redo) changed the composition.</summary>
        public event EventHandler<BarSignaturesEditedEventArgs>? SignaturesEdited;

        /// <summary>How many lanes the window shows before its scroll bar appears (D398 fifth amendment).</summary>
        public const int LanesBeforeScrolling = 16;

        /// <summary>The span marked on what this window shows: the program's edit span, unless the piano roll it was opened from has its own.</summary>
        internal Models.Spans.MarkedSpan? EditSpan { get; init; }

        public BarSignaturesWindow()
        {
            InitializeComponent();
            ConfineToScreen = true;
            // Sixteen lanes and the stack's top and bottom inset (3 + 4), one pixel to spare
            // against rounding, so sixteen channels show whole with no scroll bar.
            LaneScroll.MaxHeight = LanesBeforeScrolling * BarSignatureLaneControl.LaneHeightPx + 7 + 1;
            HelpButtonToolTipText =
                "The clef, key signature and time signature in effect over one measure, channel " +
                "by channel: the channel's number in its colour, then its staff, then the channel's " +
                "name when it has one. A signature drawn " +
                "in teal comes into effect at the start of this measure or inside it. Under the pointer " +
                "a channel's staff lines and name light up: click there to change that channel's " +
                "signatures at this measure. Double-click another measure " +
                "number to show that measure; the red X closes the window.";

            SourceInitialized += (_, _) =>
            {
                ComponentDispatcher.EnterThreadModal += GiveWay;
                ComponentDispatcher.LeaveThreadModal += StandInFront;
            };
            Closed += (_, _) =>
            {
                ComponentDispatcher.EnterThreadModal -= GiveWay;
                ComponentDispatcher.LeaveThreadModal -= StandInFront;
            };
        }

        /// <summary>
        /// A window that waits for an answer has opened (the editor, Add bars, a file dialog). This
        /// one cannot be moved until it closes, so it must not cover it: it stops being topmost, and
        /// since Windows then puts it in front of every ordinary window, that window is raised over it.
        /// </summary>
        private void GiveWay(object? sender, EventArgs e)
        {
            Topmost = false;
            IntPtr waiting = WindowWaitingForAnAnswer();
            if (waiting != IntPtr.Zero && waiting != new WindowInteropHelper(this).Handle)
                SetWindowPos(waiting, IntPtr.Zero, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
        }

        private void StandInFront(object? sender, EventArgs e) => Topmost = true;

        /// <summary>The window that has just opened and holds the keyboard. Tests, whose windows never take it, name their own.</summary>
        internal Func<IntPtr> WindowWaitingForAnAnswer { get; set; } = GetActiveWindow;

        private const uint SwpNoSize = 0x0001, SwpNoMove = 0x0002, SwpNoActivate = 0x0010;
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

        /// <summary>
        /// His order (D398 third amendment, the "?" restored by the fifth): the top-left
        /// button that turns the toolhelp cards on and off goes; the "?" stays. The title
        /// closes up behind the "?" as the chrome does when only one button stands there.
        /// </summary>
        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            if (GetTemplateChild("HelpCardsButton") is UIElement helpCards) helpCards.Visibility = Visibility.Collapsed;
            if (GetTemplateChild("TitleLabel") is FrameworkElement title) title.Margin = new Thickness(20, 2, 0, 0);
        }

        /// <summary>
        /// Fills the window with <paramref name="measure"/>'s signatures on the channels
        /// of <paramref name="channelIndices"/> in that order (null: every surface
        /// channel). Every lane's staff is drawn at the length the longest needs.
        /// </summary>
        public void ShowMeasure(Composition composition, Measure measure, IEnumerable<int>? channelIndices)
        {
            _composition = composition;
            _measure = measure;
            _channelIndices = channelIndices?.ToList();
            MeasureNumber = measure.MeasureNumber;
            DialogTitle = $"Measure {measure.MeasureNumber}";   // D398 eighth amendment

            var lanes = BarSignatures.Build(composition, measure, _channelIndices);
            double staffWidth = lanes.Count == 0
                ? 0
                : lanes.Max(l => BarSignatureLaneControl.RequiredStaffWidth(l, BarSignatureLaneControl.DefaultSpace));
            double numberWidth = lanes.Count == 0
                ? 0
                : lanes.Max(l => BarSignatureLaneControl.NumberTextWidth(l.ChannelIndex));

            LaneStack.Children.Clear();
            foreach (var lane in lanes)
            {
                // No tooltips in this window (his order, D398 third amendment). The lane is
                // marked interactive: DialogLiteWindow starts a window drag on a left press over
                // anything it does not count as a control, and that drag swallowed the release
                // a click on the staff opens the editor with (his report 2026-10-24: "clicking on
                // a staff in that pop-up does nothing at all"). The title bar still moves the window.
                var control = new BarSignatureLaneControl
                {
                    Lane = lane,
                    StaffWidth = staffWidth,
                    NumberWidth = numberWidth,
                    Tag = "Interactive"
                };
                control.StaffClicked += (_, _) => EditLane(lane);
                LaneStack.Children.Add(control);
            }
        }

        /// <summary>Refills the window for the measure it shows, from the composition as it now stands.</summary>
        public void Refill()
        {
            if (_composition == null || _measure == null) return;
            var measure = _composition.Measures.FirstOrDefault(m => m.MeasureNumber == MeasureNumber) ?? _measure;
            ShowMeasure(_composition, measure, _channelIndices);
        }

        /// <summary>A click on a lane's staff: the editor, then the write and the refill (D399).</summary>
        private void EditLane(BarSignatureLane lane)
        {
            if (_composition == null || _measure == null) return;
            var composition = _composition;
            int measureNumber = _measure.MeasureNumber;

            var dialog = new BarSignatureEditDialog(lane, composition, _measure);
            try { dialog.Owner = this; } catch { }
            if (dialog.ShowDialog() != true || dialog.Result == null || dialog.Result.IsEmpty) return;

            Action afterUndoRedo = RedrawAfterUndoRedo();

            // D494: a time signature changed over bars holding music asks Erase, Push or
            // Re-bar, and is made by the meter rewrite; what is left (key, clef) goes on as before.
            var edit = dialog.Result;
            string? rewriteSummary = null;
            try
            {
                var asked = AskMeterOverMusic(composition, measureNumber, edit, afterUndoRedo);
                if (asked.Cancelled) return;
                if (asked.Summary != null)
                {
                    rewriteSummary = asked.Summary;
                    edit = edit with { Time = null, Meter = null, MeterFirst = null, MeterLast = null };
                }
            }
            catch (Exception ex)
            {
                Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("BarSignatures",
                    $"Time signature change failed: {ex.Message}");
                return;
            }

            BarSignatureEditResult result;
            try
            {
                result = edit.IsEmpty
                    ? new BarSignatureEditResult(false, false, false, "")
                    : BarSignatureEditor.Apply(composition, lane.ChannelIndex, measureNumber, edit, afterUndoRedo);
            }
            catch (Exception ex)
            {
                Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("BarSignatures",
                    $"Signatures edit failed: {ex.Message}");
                return;
            }

            string summary = rewriteSummary == null ? result.Summary
                : result.Summary.Length == 0 ? rewriteSummary
                : rewriteSummary + " " + result.Summary;
            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("BarSignatures", summary);
            Refill();
            SignaturesEdited?.Invoke(this, new BarSignaturesEditedEventArgs(result.MeterChanged || rewriteSummary != null, summary));
        }

        /// <summary>
        /// What runs after an undo or a redo of an edit made from this window. Those who were
        /// listening when the edit was made are told, even after the window has closed (his
        /// report 2026-12-09: "Undo after changing the meter doesn't work." The meter was
        /// changed here, the window closed, then Ctrl+Z: the score was taken back, but the roll
        /// stops listening to a closed window, so it was never drawn again and still showed
        /// the new meter). The window refills itself only while it is open.
        /// </summary>
        internal Action RedrawAfterUndoRedo()
        {
            var listeners = SignaturesEdited;
            return () =>
            {
                if (!_closed) Refill();
                listeners?.Invoke(this, new BarSignaturesEditedEventArgs(meterChanged: true, "Undo or redo of a signatures edit."));
            };
        }

        private bool _closed;

        protected override void OnClosed(EventArgs e)
        {
            _closed = true;
            base.OnClosed(e);
        }

        /// <summary>
        /// D494: when the edit changes the time signature over bars that hold music, asks
        /// Erase, Push or Re-bar (with an edit span active, also the voices), then — for a push
        /// carrying music past the last bar — whether to cut it at the end or add bars, and makes
        /// the change. Returns the change's summary when it was made, Cancelled when he dismissed
        /// a window (nothing at all is then changed), and neither when the edit changes no time
        /// signature or the bars hold no music (the edit then goes on as it always has).
        /// </summary>
        private (bool Cancelled, string? Summary) AskMeterOverMusic(Composition composition, int measureNumber,
            BarSignatureEdit edit, Action afterUndoRedo)
        {
            if (edit.Meter == null && edit.Time == null) return (false, null);

            int first = measureNumber, last = measureNumber;
            if (edit.MeterFirst is int a && edit.MeterLast is int b) { first = a; last = b; }
            else if (edit.TimeThroughNextChange && composition.MeterRunAround(measureNumber) is { } run) last = run.Last;

            var signature = edit.Meter?.Signature ?? edit.Time!.Value;
            bool alreadyStands = composition.Measures
                .Where(m => m.MeasureNumber >= first && m.MeasureNumber <= last)
                .All(m => edit.Meter != null ? m.MeterId == edit.Meter.Id
                                             : MeterLookup.SharedTime(m).Equals(signature));
            if (alreadyStands || !Services.Editing.MeterRewrite.HoldsMusic(composition, first, last)) return (false, null);

            // The window (with the voices when an edit span is active) and the past-the-end question.
            var meter = edit.Meter
                ?? composition.Meters.Values.FirstOrDefault(m => m.Signature.Equals(signature))
                ?? new ZyMeter(signature);
            var asked = MeterChangeChoiceDialog.Ask(this, composition, first, last, meter, editSpan: EditSpan);
            if (asked.Cancelled || asked.Request == null) return (true, null);

            var done = Services.Editing.MeterRewrite.Apply(composition, asked.Request, afterUndoRedo);
            return (false, done.Changed ? done.Summary : null);
        }
    }
}
