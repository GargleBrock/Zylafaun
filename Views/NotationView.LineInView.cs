using System;
using System.Windows.Threading;
using Zylafaun.Services.Notation;
using AtStaffSystemBounds = AlphaTab.Rendering.Utils.StaffSystemBounds;

namespace Zylafaun.Views
{
    /// <summary>
    /// D515 fourth amendment (his words 2026-12-19: "I want the notation roll to scroll the
    /// selected note into view with its entire set of staves to which it belongs shown."): the
    /// line of the score holding the selected note, or the cursor, is shown whole — every
    /// staff, with the two lanes above them.
    ///
    /// <para>The request (<see cref="_scrollSelectionIntoView"/>, <see cref="_scrollCursorIntoView"/>)
    /// stands until the line is seen to be in view on a finished layout. It used to be dropped
    /// at the first scroll asked for, and the scroll was then lost: in a window just opened the
    /// scroll bar's appearance narrows the view and the score is laid out a second time; in one
    /// standing open the place was read from the layout about to be replaced.</para>
    /// </summary>
    public partial class NotationView
    {
        // Scrolls asked for since a line was last seen in view. More than this many without
        // arriving means something else is moving the view (the user's own wheel): it is left alone.
        private const int MostScrollsForOneLine = 4;
        private int _scrollsForLine;
        private bool _lineCheckQueued;

        /// <summary>
        /// The selected note is shown with its whole line although the selection has not
        /// changed (a second click on the same note's sphere in the Navigator, after the score
        /// was scrolled away from it).
        /// </summary>
        internal void BringSelectionIntoView() => QueueSelectionUpdate();

        /// <summary>True while the selected note's line, or the cursor's, has still to be shown
        /// (a cursor with no place in the score, past its end, has no line to show).</summary>
        private bool LineIsAwaited
            => (_scrollCursorIntoView && CursorLine.Visibility == System.Windows.Visibility.Visible)
               || (_scrollSelectionIntoView && _markedNotes.Count > 0);

        /// <summary>
        /// Shows the line of the selection's first drawn note. A line already whole in view
        /// causes no movement. Leaves the request standing while the layout is not finished, so
        /// the finished render completes it. During the zip the playback places the view.
        /// </summary>
        private void ScrollSelectionIntoView()
        {
            if (_zipPlaying) { _scrollSelectionIntoView = false; return; }
            if (!NotationHost.IsLayoutCurrent || NotationHost.Bounds is not { } bounds) return;
            if (_markedNotes.Count == 0) { _scrollSelectionIntoView = false; return; }
            try
            {
                var atNote = _markedNotes[0];
                if (bounds.FindBeat(atNote.Beat)?.Notes is not { } drawn) return;
                foreach (var nb in drawn)
                {
                    if (!ReferenceEquals(nb.Note, atNote)) continue;
                    if (LineHoldingBar(nb.BeatBounds.BarBounds.MasterBarBounds.Index) is not { } line) return;
                    var head = nb.NoteHeadBounds;
                    if (!ShowWholeLine(line, head.Y, head.Y + head.H)) return;
                    _scrollSelectionIntoView = false;
                    _scrollCursorIntoView = false;   // the view is the selection's
                    return;
                }
            }
            catch { /* bounds mid-rebuild; the next RenderFinished completes it */ }
        }

        /// <summary>
        /// D419 first amendment: the cursor's line of the score, when it does not stand whole in
        /// view, is brought to the middle of it; a line in view moves nothing. A page during
        /// playback fits the view and is never scrolled here. A selected note still to be shown
        /// goes first.
        /// </summary>
        private void ScrollCursorLineIntoView(int bar)
        {
            if (_renderIsPage) { _scrollCursorIntoView = false; return; }
            if (_scrollSelectionIntoView && _markedNotes.Count > 0) return;
            if (LineHoldingBar(bar) is { } line && ShowWholeLine(line, null, null)) _scrollCursorIntoView = false;
        }

        private AtStaffSystemBounds? LineHoldingBar(double bar)
        {
            if (NotationHost.Bounds?.StaffSystems is not { } lines) return null;
            foreach (var line in lines)
            {
                if (line?.Bars == null) continue;
                foreach (var mb in line.Bars)
                    if (mb != null && (int)mb.Index == (int)bar) return line;
            }
            return null;
        }

        /// <summary>
        /// Scrolls to show the line, from the top of its measure lane to the foot of its lowest
        /// staff. True when there is nothing left to do; false when a scroll is on its way (it
        /// is looked at again once the view has been laid out) or the layout is not finished.
        /// </summary>
        private bool ShowWholeLine(AtStaffSystemBounds line, double? noteTop, double? noteBottom)
        {
            double viewport = NotationScroll.ViewportHeight;
            if (viewport <= 0 || !NotationHost.IsLayoutCurrent) return false;
            var staves = line.VisualBounds;
            double offset = NotationScroll.VerticalOffset;
            double target = NotationLineInView.OffsetFor(
                staves.Y - NotationSpanLanes.Height - NotationSpanLanes.MeasureLaneHeight + ContentMargin,
                staves.Y + staves.H + ContentMargin,
                noteTop + ContentMargin, noteBottom + ContentMargin,
                offset, viewport, NotationHost.ContentHeight + 2 * ContentMargin - viewport);
            if (Math.Abs(target - offset) < 0.5 || ++_scrollsForLine > MostScrollsForOneLine)
            {
                _scrollsForLine = 0;
                return true;
            }
            NotationScroll.ScrollToVerticalOffset(target);
            if (!_lineCheckQueued)
            {
                _lineCheckQueued = true;
                // After the scroll has been laid out, which may bring in the scroll bar and
                // narrow the view; the layout that follows then finishes the request.
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    _lineCheckQueued = false;
                    if (_scrollSelectionIntoView) ScrollSelectionIntoView();
                    if (_scrollCursorIntoView) PlaceCursor();
                }));
            }
            return false;
        }
    }
}
