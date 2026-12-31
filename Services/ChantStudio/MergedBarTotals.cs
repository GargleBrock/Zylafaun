using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.ChantStudio;

/// <summary>
/// The single authority for a saved melody asset's TotalChronons (ISS-112).
///
/// Rule: every bar before the last bar that HOLDS note content counts at its full
/// width; that last note-bearing bar counts its note-content span (which may
/// overhang the bar when a note filed by its start bar crosses the barline);
/// trailing bars with no notes contribute nothing.
///
/// This replaces two duplicated per-file computations (the Monophony studio save
/// and the headless CF pipeline) that measured content at the last bar of the
/// ARRAY: when the merge left a trailing empty bar behind (a unit's tail bar held
/// only rests/artifacts, which the note-only merge strips), the content
/// measurement landed on the empty bar and the partially-filled bar before it was
/// counted at full width — overshooting the last note end and violating the
/// CF-partition invariant (FormTreeBuilder: the last phrase run must end exactly
/// at TotalChronons).
/// </summary>
public static class MergedBarTotals
{
    /// <summary>
    /// End of the sounding (note) content within <paramref name="bar"/>, in
    /// chronons from the bar's start: the maximum of StartTime + MetricChronons
    /// over its ZyNote / ZyAMNote events and its chords (D613). 0 when the bar
    /// holds none. May exceed the bar's width when a note overhangs the barline.
    /// </summary>
    public static ulong NoteContentChronons(ChannelBar bar)
    {
        ulong contentEnd = 0;
        // Snapshot: Events is an ObservableCollection.
        foreach (var evt in bar.Events.ToList())
        {
            if (evt is not (ZyNote or ZyAMNote or ZyChord))
                continue;
            ulong end = evt.StartTime + (evt.MetricChronons ?? 0);
            if (end > contentEnd)
                contentEnd = end;
        }
        return contentEnd;
    }

    /// <summary>
    /// TotalChronons for an ordered uniform-width bar list per the rule above.
    /// 0 when no bar holds a note.
    /// </summary>
    public static ulong TotalChronons(IReadOnlyList<ChannelBar> bars, ulong barWidth)
    {
        for (int i = bars.Count - 1; i >= 0; i--)
        {
            ulong content = NoteContentChronons(bars[i]);
            if (content > 0)
                return (ulong)i * barWidth + content;
        }
        return 0;
    }
}
