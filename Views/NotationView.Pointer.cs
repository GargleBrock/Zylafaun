using System;
using System.Windows;
using System.Windows.Input;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views
{
    /// <summary>
    /// D579 (his words 2026-12-13, after describing the piano roll's pointer and its Space: "The
    /// mouse cursor in the notation window should perform the same."): over the score the pointer
    /// is a crosshair; while Ctrl is held, wherever a Ctrl+click writes a note, its vertical line
    /// takes the highlight colour and its horizontal line is red; and Space plays and stops
    /// whichever of the program's windows has the keyboard.
    ///
    /// <para>The crosshair is the ground's own pointer (<c>NotationGround</c>). The pointers that
    /// the engraving takes for a drag, for the end of a span, and for the cursor's triangle lie
    /// over it, and it shows again when they are let go.</para>
    ///
    /// <para>D566 fourth amendment (his words 2026-12-15): outside the score's reach (over the
    /// span lane and the measure lane, beside and between the lines, round the page) the
    /// pointer is the arrow (<see cref="WithinScoreReach"/>).</para>
    /// </summary>
    public partial class NotationView : IPlaysUnderPointer, IShowsCreatePointer
    {
        private void HookPointer()
        {
            // The arrow until the pointer is over the score (D566 fourth amendment).
            NotationGround.Cursor = Cursors.Arrow;
            NotationGround.MouseEnter += (_, _) => RefreshPointer();
            NotationGround.MouseMove += (_, _) => RefreshPointer();
            // The score scrolled under a pointer that stands still: what is under it now.
            NotationScroll.ScrollChanged += (_, _) => { if (NotationGround.IsMouseOver) RefreshPointer(); };
        }

        /// <summary>Ctrl went down or came up, or the pointer moved: the crosshair plain or lit.</summary>
        public void RefreshPointer()
        {
            if (_selectionPress != null || IsDraggingInScore) return;   // what the press began goes on
            ShowPointerFor(Mouse.GetPosition(NotationHost));
        }

        internal void ShowPointerFor(Point at)
        {
            Cursor pointer = !WithinScoreReach(at) ? Cursors.Arrow
                : CtrlClickWritesNoteAt(at) ? CrosshairCursors.CreateNote(this)
                : CrosshairCursors.OnLightGround(this);
            if (!ReferenceEquals(NotationGround.Cursor, pointer)) NotationGround.Cursor = pointer;
        }

        /// <summary>
        /// D566 fourth amendment (his words 2026-12-15: "when the cursor moves from the score into
        /// those (the measure and cursor lane, and actually anywhere out of the reach of the
        /// score), it should return to the arrow cursor"): true when a point of the engraving is
        /// within the score's reach, where the pointer is the crosshair: across a line's bars,
        /// from the foot of its span lane down to eight staff spaces below its lowest staff (the
        /// reach a Ctrl+click reads a note in, D562), and not under the zip's cover. The span
        /// lane, the measure lane, the room left of a line's first bar and right of its last, the
        /// room between the lines beyond that reach, and the ground round the page are out of it.
        /// </summary>
        internal bool WithinScoreReach(Point at)
        {
            if (SpanLaneAt(at) >= 0 || MeasureLaneAt(at) >= 0 || UnderZipCover(at)) return false;
            var systems = NotationHost.Bounds?.StaffSystems;
            if (systems == null) return false;
            try
            {
                foreach (var system in systems)
                {
                    if (system?.Bars == null || system.Bars.Count == 0) continue;
                    double left = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
                    foreach (var mb in system.Bars)
                    {
                        if (mb == null) continue;
                        var m = mb.VisualBounds;
                        left = Math.Min(left, m.X);
                        right = Math.Max(right, m.X + m.W);
                        bottom = Math.Max(bottom, m.Y + m.H);
                        if (mb.Bars == null) continue;
                        foreach (var b in mb.Bars)
                        {
                            if (b == null) continue;
                            var lines = b.VisualBounds;   // a staff's five lines: four spaces high
                            bottom = Math.Max(bottom, lines.Y + 3 * lines.H);
                        }
                    }
                    if (at.X >= left && at.X <= right && at.Y >= system.VisualBounds.Y && at.Y <= bottom) return true;
                }
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Reading the score's reach for the pointer failed: " + ex.Message);
            }
            return false;
        }

        // Under the zip's cover (D564) the notes are not seen and a click does nothing there.
        private bool UnderZipCover(Point at)
        {
            if (!IsZipCoverShown) return false;
            var p = NotationHost.TranslatePoint(at, ZipCover);
            return p.X >= 0 && p.Y >= 0 && p.X <= ZipCover.Width && p.Y <= ZipCover.Height;
        }

        private bool IsDraggingInScore =>
            _pitchDrag != null || _staffDrag != null || _toneDrag != null || _spanEndDragging || _cursorDragging;

        /// <summary>
        /// True when Ctrl is held and a click at this point writes a note (D562): off the
        /// noteheads (there Ctrl copies), off the span lane (there it marks a span's end), near
        /// enough to a staff, and neither between the boxes of a Ctrl selection nor while Copy or
        /// Move waits for its click.
        /// </summary>
        internal bool CtrlClickWritesNoteAt(Point at)
        {
            if (!CtrlHeld() || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) return false;
            if (_boxSelecting || _placing != null || Roll() == null) return false;
            return SpanLaneAt(at) < 0 && !OnANotehead(at) && TryNoteAt(at, out _, out _, out _);
        }

        /// <summary>Space over the score, and not during a drag in it, is play and stop (D562).</summary>
        bool IPlaysUnderPointer.PlaysAt(DependencyObject over)
            => _selectionPress == null && !IsDraggingInScore && PointerPlaceKeys.IsWithin(over, NotationGround);

        void IPlaysUnderPointer.PlayOrStop()
        {
            try { Roll()?.ToggleRunStopFromAnotherSurface(); }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Play / stop through the piano roll failed: " + ex.Message); }
        }
    }
}
