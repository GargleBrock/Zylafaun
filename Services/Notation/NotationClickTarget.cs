using System.Collections.Generic;
using AtNote = AlphaTab.Model.Note;
using AtNoteBounds = AlphaTab.Rendering.Utils.NoteBounds;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// Resolves a click on the notation to the note it means. alphaTab's own lookups are
    /// unusable for this: its note hit-test is an exact ~8x7 px rectangle on the notehead
    /// (zero tolerance, and an accidental glyph lies wholly outside it), and its
    /// beat-from-click search inside a system runs on X ALONE, so a click on one staff
    /// can return a beat from another (both read from the decompiled 1.8.3 DLL; his
    /// 2026-09-08 reports: accidental notes never selected, and selections landed on the
    /// wrong staff). The house behavior instead: the nearest rendered NOTEHEAD to the
    /// click point, distance measured to the head's center with Y fully counted — so the
    /// staff under the pointer always wins — and only within <see cref="MaxReach"/>, so
    /// a click in empty space selects nothing.
    /// </summary>
    public static class NotationClickTarget
    {
        /// <summary>How far (render-space pixels) a click may sit from a notehead center
        /// and still mean that note. Covers the accidental left of a head and a sloppy
        /// click beside one; empty-space clicks stay empty.</summary>
        public const double MaxReach = 24.0;

        /// <summary>Nearest notehead to (x, y) across every rendered system, or null when
        /// none lies within <see cref="MaxReach"/>.</summary>
        public static AtNote? Resolve(AlphaTab.Rendering.Utils.BoundsLookup? lookup, double x, double y)
            => Nearest(EnumerateNoteBounds(lookup), x, y, MaxReach);

        /// <summary>The nearest notehead's bounds — the same resolution as <see cref="Resolve"/>,
        /// keeping the geometry a drag needs (the head, its beat, its staff bar) — or null.</summary>
        public static AtNoteBounds? ResolveBounds(AlphaTab.Rendering.Utils.BoundsLookup? lookup, double x, double y)
            => NearestBounds(EnumerateNoteBounds(lookup), x, y, MaxReach);

        /// <summary>Every NoteBounds in the lookup, walked system → masterbar → staff bar
        /// → beat → note.</summary>
        public static IEnumerable<AtNoteBounds> EnumerateNoteBounds(AlphaTab.Rendering.Utils.BoundsLookup? lookup)
        {
            if (lookup == null) yield break;
            foreach (var system in lookup.StaffSystems)
            {
                if (system?.Bars == null) continue;
                foreach (var masterBar in system.Bars)
                {
                    if (masterBar?.Bars == null) continue;
                    foreach (var staffBar in masterBar.Bars)
                    {
                        if (staffBar?.Beats == null) continue;
                        foreach (var beat in staffBar.Beats)
                        {
                            if (beat?.Notes == null) continue;
                            foreach (var nb in beat.Notes)
                                if (nb != null) yield return nb;
                        }
                    }
                }
            }
        }

        /// <summary>Nearest note among the candidates by notehead-center distance, or
        /// null when the nearest lies beyond <paramref name="maxReach"/>.</summary>
        public static AtNote? Nearest(IEnumerable<AtNoteBounds> candidates, double x, double y, double maxReach)
            => NearestBounds(candidates, x, y, maxReach)?.Note;

        /// <summary>The nearest notehead's bounds among the candidates, or null beyond <paramref name="maxReach"/>.</summary>
        public static AtNoteBounds? NearestBounds(IEnumerable<AtNoteBounds> candidates, double x, double y, double maxReach)
        {
            AtNoteBounds? best = null;
            double bestDist = maxReach * maxReach;
            foreach (var nb in candidates)
            {
                var h = nb.NoteHeadBounds;
                double cx = h.X + h.W / 2.0;
                double cy = h.Y + h.H / 2.0;
                double dist = (cx - x) * (cx - x) + (cy - y) * (cy - y);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    best = nb;
                }
            }
            return best;
        }
    }
}
