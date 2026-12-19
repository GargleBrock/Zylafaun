using System;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// Where the Notation scrolls to so that a line of the score — its whole set of staves,
    /// with the span lane and the measure lane above them — stands in view (D515 fourth
    /// amendment, his words 2026-12-19: "I want the notation roll to scroll the selected note
    /// into view with its entire set of staves to which it belongs shown."). Kept free of any
    /// window so it is testable without UI (D78).
    /// </summary>
    public static class NotationLineInView
    {
        /// <summary>The clear space kept below a note shown in a line too tall for the view, in pixels.</summary>
        public const double GapBelowNote = 24;

        /// <summary>
        /// The scroll offset that shows the line from <paramref name="lineTop"/> to
        /// <paramref name="lineBottom"/> in a view <paramref name="viewport"/> high, now at
        /// <paramref name="offset"/>. All are in the scrolled content's pixels.
        /// <list type="bullet">
        /// <item>A line shown whole already moves nothing.</item>
        /// <item>Any other line that fits is brought to the middle of the view.</item>
        /// <item>A line taller than the view is shown from its top, or from as far down as the
        /// note from <paramref name="noteTop"/> to <paramref name="noteBottom"/> needs to be
        /// seen; a view already full of that line, the note in it, moves nothing.</item>
        /// </list>
        /// </summary>
        public static double OffsetFor(double lineTop, double lineBottom, double? noteTop, double? noteBottom,
            double offset, double viewport, double maxOffset)
        {
            const double tolerance = 0.5;
            double target;
            if (lineBottom - lineTop <= viewport)
            {
                if (lineTop >= offset - tolerance && lineBottom <= offset + viewport + tolerance) return offset;
                target = lineTop - (viewport - (lineBottom - lineTop)) / 2.0;
            }
            else
            {
                bool viewIsInLine = offset >= lineTop - tolerance && offset + viewport <= lineBottom + tolerance;
                bool noteIsSeen = noteTop is not double top || noteBottom is not double bottom
                                  || (top >= offset && bottom <= offset + viewport);
                if (viewIsInLine && noteIsSeen) return offset;
                target = lineTop;
                if (noteBottom is double below)
                    target = Math.Max(target, Math.Min(below + GapBelowNote, lineBottom) - viewport);
            }
            return Math.Clamp(target, 0.0, Math.Max(0.0, maxOffset));
        }
    }
}
