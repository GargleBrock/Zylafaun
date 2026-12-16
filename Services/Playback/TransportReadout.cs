using System;
using System.Collections.Generic;
using Zylafaun.Models;

namespace Zylafaun.Services.Playback;

/// <summary>
/// The transport's measure-and-beat read-out (D500 first amendment, 2026-11-13): which
/// measure, and which beat of it, a position in chronons falls in. The beat is counted in the
/// beat unit of the measure's own time signature, as the rest of the program counts positions
/// (<see cref="StartPositionExHelpers"/>): in 6/8 the beats are the six eighths.
/// </summary>
public static class TransportReadout
{
    /// <summary>
    /// The measure number and beat (from 1) at <paramref name="chronons"/>. A position before
    /// the first measure counts as its start; one at or past the last measure's end counts as
    /// that measure's last beat. A measure with no meter is read as 4/4.
    /// </summary>
    public static (int Measure, int Beat) MeasureAndBeatAt(IReadOnlyList<Measure> measures, ulong chronons)
    {
        if (measures == null || measures.Count == 0) return (1, 1);

        int index = 0;
        for (int i = 0; i < measures.Count; i++)
        {
            if (chronons < measures[i].StartTime) break;
            index = i;
            if (chronons < measures[i].EndTime) break;
        }

        var measure = measures[index];
        var signature = MeterLookup.SharedTime(measure);
        ulong beatLength = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)signature.BeatUnit;
        ulong into = chronons > measure.StartTime ? chronons - measure.StartTime : 0UL;
        ulong beatIndex = beatLength == 0 ? 0UL : into / beatLength;
        int beat = (int)Math.Min(beatIndex, (ulong)(signature.BeatsPerMeasure - 1)) + 1;
        return (measure.MeasureNumber, beat);
    }

    /// <summary>The read-out's text: the measure in three digits, a colon, the beat in two.</summary>
    public static string MeasureBeatText(int measure, int beat) => $"{measure:D3}:{beat:D2}";
}
