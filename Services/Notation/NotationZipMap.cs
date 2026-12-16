using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// One engraved system of the score as the engine host draws it: the bars it holds
    /// (master-bar indexes of the rendered score) and the top and bottom of its tile, in page
    /// pixels. The tiles of a layout stand one under another, so one system's band ends where
    /// the next begins.
    /// </summary>
    public readonly struct SystemBand
    {
        public SystemBand(int firstBar, int lastBar, double top, double bottom)
        {
            FirstBar = firstBar;
            LastBar = lastBar;
            Top = top;
            Bottom = bottom;
        }

        public int FirstBar { get; }
        public int LastBar { get; }
        public double Top { get; }
        public double Bottom { get; }
    }

    /// <summary>
    /// The arithmetic of the zip advance during playback (D564, ISS-231; D299's second
    /// behaviour): the view shows whole systems from a top system down; the cursor reads them
    /// top to bottom while they stand still, and when it goes on from the last whole system in
    /// view to the next, every system moves up by one: the top one leaves, the one just read
    /// stands above, and the next comes in at the bottom, where the cursor then reads. After
    /// the first such step the cursor reads in the bottom place. Kept free of any window or
    /// renderer so it is testable without UI (D78), as <see cref="NotationPageMap"/> is.
    /// </summary>
    public static class NotationZipMap
    {
        // Tile edges are whole page pixels in practice; half a pixel absorbs rounding.
        private const double Tolerance = 0.5;

        /// <summary>
        /// The systems with the score's title counted as part of the first (his report 2026-12-13:
        /// "When playback begins, the title lane is removed, and the score jumps up. We don't want
        /// that"): the first system's band begins at <paramref name="scoreTop"/>, so while it
        /// stands at the top the view shows the score from its beginning, title and all. Where the
        /// title and the first system do not both fit the view, the systems are returned as they
        /// are: the line being read comes before the title.
        /// </summary>
        public static IReadOnlyList<SystemBand> WithTitle(IReadOnlyList<SystemBand> systems, double scoreTop, double viewportHeight)
        {
            if (systems == null || systems.Count == 0) return Array.Empty<SystemBand>();
            var first = systems[0];
            if (first.FirstBar != 0 || first.Top <= scoreTop || first.Bottom - scoreTop > viewportHeight + Tolerance)
                return systems;
            var with = new List<SystemBand>(systems);
            with[0] = new SystemBand(first.FirstBar, first.LastBar, scoreTop, first.Bottom);
            return with;
        }

        /// <summary>The index of the system holding the bar, or -1 when none does.</summary>
        public static int SystemOfBar(IReadOnlyList<SystemBand> systems, int bar)
        {
            if (systems == null) return -1;
            for (int i = 0; i < systems.Count; i++)
                if (bar >= systems[i].FirstBar && bar <= systems[i].LastBar) return i;
            return -1;
        }

        /// <summary>The first system whose top stands at or below the top of the part in view
        /// (page pixels) — the top whole system; the last system when none does; -1 when there
        /// are none.</summary>
        public static int TopSystemAt(IReadOnlyList<SystemBand> systems, double viewTop)
        {
            if (systems == null || systems.Count == 0) return -1;
            for (int i = 0; i < systems.Count; i++)
                if (systems[i].Top >= viewTop - Tolerance) return i;
            return systems.Count - 1;
        }

        /// <summary>The last system shown whole when <paramref name="top"/> stands at the top of
        /// a view <paramref name="viewportHeight"/> high; the top system itself when even it is
        /// taller than the view.</summary>
        public static int LastWholeSystem(IReadOnlyList<SystemBand> systems, int top, double viewportHeight)
        {
            if (systems == null || top < 0 || top >= systems.Count) return top;
            int last = top;
            for (int i = top + 1; i < systems.Count; i++)
            {
                if (systems[i].Bottom - systems[top].Top <= viewportHeight + Tolerance) last = i;
                else break;
            }
            return last;
        }

        /// <summary>
        /// The system that stands at the top of the view while the cursor reads system
        /// <paramref name="reading"/>, given the one at the top now. Unchanged while the reading
        /// system is shown whole; the reading system itself when the cursor went back above the
        /// view (a restart or a jump back shows it at the top, as a page does); otherwise the
        /// first system below the present top under which the reading system is shown whole —
        /// one system on for the ordinary step from the last system in view to the next.
        /// </summary>
        public static int TopFor(IReadOnlyList<SystemBand> systems, int reading, int currentTop, double viewportHeight)
        {
            if (systems == null || reading < 0 || reading >= systems.Count) return currentTop;
            if (currentTop < 0 || currentTop >= systems.Count || reading < currentTop) return reading;
            if (reading <= LastWholeSystem(systems, currentTop, viewportHeight)) return currentTop;
            for (int j = currentTop + 1; j <= reading; j++)
                if (systems[reading].Bottom - systems[j].Top <= viewportHeight + Tolerance) return j;
            return reading;
        }

        /// <summary>
        /// True for the step the zip shows as a slide: the cursor has gone on from the last
        /// whole system in view to the system right after it. Any other move — a jump back, a
        /// jump forward past the next system, a first placing — is shown at once.
        /// </summary>
        public static bool IsZipStep(IReadOnlyList<SystemBand> systems, int reading, int currentTop, double viewportHeight)
        {
            if (systems == null || currentTop < 0 || currentTop >= systems.Count) return false;
            return reading == LastWholeSystem(systems, currentTop, viewportHeight) + 1
                   && TopFor(systems, reading, currentTop, viewportHeight) > currentTop;
        }

        /// <summary>
        /// How far down the view, from its top, the whole systems end when <paramref name="top"/>
        /// stands at the top: below that point the view shows only part of the next system,
        /// which the zip covers with the ground, so that only whole systems are seen, as on a
        /// page. Never more than the view's height.
        /// </summary>
        public static double WholeSystemsDepth(IReadOnlyList<SystemBand> systems, int top, double viewportHeight)
        {
            if (systems == null || top < 0 || top >= systems.Count) return viewportHeight;
            int last = LastWholeSystem(systems, top, viewportHeight);
            return Math.Min(viewportHeight, systems[last].Bottom - systems[top].Top);
        }
    }
}
