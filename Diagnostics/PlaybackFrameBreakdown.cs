using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;

namespace Zylafaun.Diagnostics
{
    /// <summary>
    /// Splits the time between two playback frames on the UI thread into parts, for the
    /// playback summary in the Inspector log (his report 2026-12-08: the scroll still
    /// hesitates after the per-frame rebuilds were removed, and frames still come up to
    /// about 52 ms apart while the piano roll's own frame work takes 2 to 4 ms).
    ///
    /// <para>The parts of one interval, from one frame to the next:</para>
    /// <list type="bullet">
    /// <item>ours: the piano roll's own frame work (its Rendering handler);</item>
    /// <item>layout: from the end of that work until the screen layout pass has finished,
    /// which includes the controls drawing their content;</item>
    /// <item>commit: from there to the end of the frame's work on the UI thread, when the
    /// frame's changes are handed to the graphics thread;</item>
    /// <item>other: any other work the UI thread did in the interval, with the longest
    /// piece of it named;</item>
    /// <item>waiting: the rest, when the UI thread had nothing to do. A late frame that is
    /// mostly waiting was held by the graphics thread or the display, not by the
    /// program's own work on the UI thread.</item>
    /// </list>
    ///
    /// <para>Work the UI thread does outside the dispatcher's queue (window messages such
    /// as mouse input) is counted as waiting. Runs on the UI thread only.</para>
    /// </summary>
    internal sealed class PlaybackFrameBreakdown
    {
        private const double LateFrameMs = 33.4;

        private readonly Dispatcher _dispatcher;
        private readonly UIElement _layoutSource;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private bool _attached;

        // The dispatcher work now running (the outermost piece, when pieces nest).
        private int _depth;
        private double _opStartMs;
        private DispatcherOperation? _opNow;

        // The current interval: from the start of one frame's handler to the next.
        private double _intervalStartMs = -1;
        private DispatcherOperation? _frameOp;
        private double _busyMs, _preMs, _oursMs, _layoutMs, _commitMs;
        private double _handlerEndMs = -1, _layoutEndMs = -1;
        private double _longestOtherMs;
        private DispatcherOperation? _longestOther;

        // The worst interval of the reporting window, and the late intervals by kind.
        private double _worstGapMs, _worstBusyMs, _worstPreMs, _worstOursMs, _worstLayoutMs, _worstCommitMs, _worstLongestMs;
        private DispatcherOperation? _worstLongest;
        private int _lateWaiting, _lateBusy;
        private double _lateLayoutMaxMs;

        public PlaybackFrameBreakdown(Dispatcher dispatcher, UIElement layoutSource)
        {
            _dispatcher = dispatcher;
            _layoutSource = layoutSource;
        }

        public void Attach()
        {
            if (_attached) return;
            _attached = true;
            _depth = 0;
            _opNow = null;
            _intervalStartMs = -1;
            ResetWindow();
            _dispatcher.Hooks.OperationStarted += OnOperationStarted;
            _dispatcher.Hooks.OperationCompleted += OnOperationEnded;
            _dispatcher.Hooks.OperationAborted += OnOperationEnded;
            _layoutSource.LayoutUpdated += OnLayoutUpdated;
        }

        public void Detach()
        {
            if (!_attached) return;
            _attached = false;
            _dispatcher.Hooks.OperationStarted -= OnOperationStarted;
            _dispatcher.Hooks.OperationCompleted -= OnOperationEnded;
            _dispatcher.Hooks.OperationAborted -= OnOperationEnded;
            _layoutSource.LayoutUpdated -= OnLayoutUpdated;
        }

        /// <summary>Called first thing in the piano roll's frame handler.</summary>
        public void FrameStarted()
        {
            if (!_attached) return;
            double now = _clock.Elapsed.TotalMilliseconds;
            if (_intervalStartMs >= 0)
            {
                double gap = now - _intervalStartMs;
                double pre = 0;
                if (_depth > 0)
                {
                    double runningSince = Math.Max(_opStartMs, _intervalStartMs);
                    _busyMs += now - runningSince;
                    pre = now - runningSince;   // this frame's work before the handler ran
                }
                CloseInterval(gap, pre);
            }
            _intervalStartMs = now;
            _frameOp = _depth > 0 ? _opNow : null;
            _busyMs = 0; _oursMs = 0; _layoutMs = 0; _commitMs = 0; _preMs = 0;
            _handlerEndMs = -1; _layoutEndMs = -1;
            _longestOtherMs = 0; _longestOther = null;
        }

        /// <summary>Called last thing in the piano roll's frame handler.</summary>
        public void FrameHandlerEnded()
        {
            if (!_attached || _intervalStartMs < 0) return;
            double now = _clock.Elapsed.TotalMilliseconds;
            _oursMs = now - _intervalStartMs;
            _handlerEndMs = now;
        }

        private void OnLayoutUpdated(object? sender, EventArgs e)
        {
            if (_handlerEndMs < 0 || _layoutEndMs >= 0) return;
            double now = _clock.Elapsed.TotalMilliseconds;
            _layoutMs = now - _handlerEndMs;
            _layoutEndMs = now;
        }

        private void OnOperationStarted(object? sender, DispatcherHookEventArgs e)
        {
            if (_depth++ == 0)
            {
                _opStartMs = _clock.Elapsed.TotalMilliseconds;
                _opNow = e.Operation;
            }
        }

        private void OnOperationEnded(object? sender, DispatcherHookEventArgs e)
        {
            if (_depth == 0) return;   // began before this was attached
            if (--_depth > 0) return;
            double now = _clock.Elapsed.TotalMilliseconds;
            var op = _opNow;
            _opNow = null;
            if (_intervalStartMs < 0) return;
            double counted = now - Math.Max(_opStartMs, _intervalStartMs);
            _busyMs += counted;
            if (op != null && ReferenceEquals(op, _frameOp))
            {
                double from = _layoutEndMs >= 0 ? _layoutEndMs : _handlerEndMs;
                if (from >= 0) _commitMs = now - from;
                _frameOp = null;
            }
            else if (counted > _longestOtherMs)
            {
                _longestOtherMs = counted;
                _longestOther = op;
            }
        }

        private void CloseInterval(double gap, double pre)
        {
            _preMs = pre;
            if (gap > LateFrameMs)
            {
                if (gap - _busyMs >= gap / 2) _lateWaiting++; else _lateBusy++;
                if (_layoutMs > _lateLayoutMaxMs) _lateLayoutMaxMs = _layoutMs;
            }
            if (gap > _worstGapMs)
            {
                _worstGapMs = gap;
                _worstBusyMs = _busyMs;
                _worstPreMs = _preMs;
                _worstOursMs = _oursMs;
                _worstLayoutMs = _layoutMs;
                _worstCommitMs = _commitMs;
                _worstLongestMs = _longestOtherMs;
                _worstLongest = _longestOther;
            }
        }

        /// <summary>One line describing the worst interval since the last call and how the
        /// late intervals divide; resets the figures.</summary>
        public string TakeReport()
        {
            double known = _worstPreMs + _worstOursMs + _worstLayoutMs + _worstCommitMs;
            double other = Math.Max(0, _worstBusyMs - known);
            double waiting = Math.Max(0, _worstGapMs - _worstBusyMs);
            string longest = _worstLongest != null && _worstLongestMs > 0.5
                ? $" (longest {NameOf(_worstLongest)} {_worstLongestMs:F1})"
                : "";
            string line =
                $"FRAMES worst={_worstGapMs:F1}ms: ours {_worstOursMs:F1}, layout {_worstLayoutMs:F1}, " +
                $"commit {_worstCommitMs:F1}, before {_worstPreMs:F1}, other {other:F1}{longest}, waiting {waiting:F1} · " +
                $"late frames: {_lateWaiting} mostly waiting, {_lateBusy} mostly busy; layout max in late {_lateLayoutMaxMs:F1}ms";
            ResetWindow();
            return line;
        }

        private void ResetWindow()
        {
            _worstGapMs = 0; _worstBusyMs = 0; _worstPreMs = 0; _worstOursMs = 0;
            _worstLayoutMs = 0; _worstCommitMs = 0; _worstLongestMs = 0; _worstLongest = null;
            _lateWaiting = 0; _lateBusy = 0; _lateLayoutMaxMs = 0;
        }

        private static readonly PropertyInfo? OperationNameProperty =
            typeof(DispatcherOperation).GetProperty("Name", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo? OperationMethodField =
            typeof(DispatcherOperation).GetField("_method", BindingFlags.Instance | BindingFlags.NonPublic);

        private static string NameOf(DispatcherOperation op)
        {
            try
            {
                if (OperationNameProperty?.GetValue(op) is string name && name.Length > 0)
                    return Shorten(name) + "@" + op.Priority;
                if (OperationMethodField?.GetValue(op) is Delegate d)
                    return Shorten(d.Method.DeclaringType?.Name + "." + d.Method.Name) + "@" + op.Priority;
            }
            catch { }
            return "work@" + op.Priority;
        }

        private static string Shorten(string name)
        {
            int dot = name.LastIndexOf('.', Math.Max(0, name.LastIndexOf('.') - 1));
            return dot > 0 ? name.Substring(dot + 1) : name;
        }
    }
}
