using System.Collections.Generic;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// One page of the static-page playback display (D299): a run of whole measures
    /// whose engraved systems fit the window height together. Chronon bounds are the
    /// run's start and end positions in the whole content; pages are contiguous, so
    /// EndChronon of one page is StartChronon of the next.
    /// </summary>
    public readonly struct NotationPageRange
    {
        public NotationPageRange(int startMeasure, int endMeasureExclusive, double startChronon, double endChronon)
        {
            StartMeasure = startMeasure;
            EndMeasureExclusive = endMeasureExclusive;
            StartChronon = startChronon;
            EndChronon = endChronon;
        }

        public int StartMeasure { get; }
        public int EndMeasureExclusive { get; }
        public double StartChronon { get; }
        public double EndChronon { get; }

        public bool ContainsChronon(double c) => c >= StartChronon && c < EndChronon;
    }

    /// <summary>A system read back from a scout render: which bars of the scouted run it
    /// holds (0-based indices WITHIN the run) and where its bottom edge lies, in the same
    /// pixel space the renderer's bounds tables use.</summary>
    public readonly struct ScoutedSystem
    {
        public ScoutedSystem(int firstBarIndex, int lastBarIndex, double bottom)
        {
            FirstBarIndex = firstBarIndex;
            LastBarIndex = lastBarIndex;
            Bottom = bottom;
        }

        public int FirstBarIndex { get; }
        public int LastBarIndex { get; }
        public double Bottom { get; }
    }

    /// <summary>The page-cutting arithmetic of the D299 static-page display, kept free of
    /// any window or renderer so it is testable and callable without UI (D78).</summary>
    public static class NotationPageMap
    {
        /// <summary>
        /// Cuts one page from a scouted run: the prefix of whole systems whose bottoms fit
        /// the viewport. Always at least one system — a single system taller than the
        /// viewport is taken whole and clips rather than producing an empty page.
        /// <paramref name="allFit"/> is true when EVERY scouted system fit, which means the
        /// scouted run may have been too short to fill the page.
        /// </summary>
        public static int CutPage(IReadOnlyList<ScoutedSystem> systems, double viewportHeight, out bool allFit)
        {
            allFit = true;
            if (systems == null || systems.Count == 0) return 0;

            int lastBar = systems[0].LastBarIndex; // first system always counts
            for (int i = 1; i < systems.Count; i++)
            {
                if (systems[i].Bottom <= viewportHeight)
                {
                    lastBar = systems[i].LastBarIndex;
                }
                else
                {
                    allFit = false;
                    break;
                }
            }
            if (systems[0].Bottom > viewportHeight) allFit = false;
            return lastBar + 1;
        }

        /// <summary>
        /// Whether a page of <paramref name="realBars"/> bars still fits with its courtesy bar
        /// (D400) — read from a scout of the page's run with that bar appended at index
        /// <paramref name="realBars"/>. It fits when the courtesy bar shares a system with the
        /// page's last real bar (it did not wrap onto a line of its own) and that system's
        /// bottom is inside the viewport; a page of one system is taken whole, as
        /// <see cref="CutPage"/> takes it.
        /// </summary>
        public static bool CourtesyFits(IReadOnlyList<ScoutedSystem> systems, int realBars, double viewportHeight)
        {
            if (systems == null || systems.Count == 0 || realBars <= 0) return false;
            for (int i = 0; i < systems.Count; i++)
            {
                var s = systems[i];
                if (s.FirstBarIndex > realBars || s.LastBarIndex < realBars) continue;
                if (s.FirstBarIndex > realBars - 1) return false;   // the courtesy bar wrapped
                return i == 0 || s.Bottom <= viewportHeight;
            }
            return false;
        }

        /// <summary>Index of the page containing the chronon position, or -1 when the
        /// discovered pages do not cover it yet.</summary>
        public static int FindPage(IReadOnlyList<NotationPageRange> pages, double chronon)
        {
            if (pages == null) return -1;
            for (int i = 0; i < pages.Count; i++)
                if (pages[i].ContainsChronon(chronon)) return i;
            return -1;
        }
    }
}
