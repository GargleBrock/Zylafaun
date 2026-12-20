using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// One measure as the piano roll's measure-number lane is to write it: where its bar line
    /// stands, its number (null where none is shown) and the time signature that begins there
    /// (null where it carries over).
    /// </summary>
    internal readonly record struct MeasureLaneEntry(double BarLineX, string? Number, string? TimeSignature);

    /// <summary>One text of the measure-number lane and its left edge.</summary>
    internal readonly record struct MeasureLaneLabel(string Text, double X, bool IsTimeSignature);

    /// <summary>
    /// What the piano roll's measure-number lane writes (D594): each measure's number, and beside
    /// it the time signature at measure 1 and at every measure where it changes.
    /// </summary>
    internal static class MeasureLaneText
    {
        /// <summary>From a bar line to the first text after it.</summary>
        internal const double AfterBarLine = 3.0;

        /// <summary>Between two texts.</summary>
        internal const double BetweenTexts = 4.0;

        /// <summary>
        /// The time signature that begins at each measure, in order: the first measure's, and a
        /// later measure's where its numbers are not those of the measure before; null elsewhere.
        /// The grouping of the beats (5/4 as 2+3 or as 3+2) does not count, as in the Sketch
        /// (D487 fifth amendment).
        /// </summary>
        internal static IReadOnlyList<TimeSignature?> Beginning(IReadOnlyList<Measure> measures)
        {
            var begins = new TimeSignature?[measures.Count];
            TimeSignature? before = null;
            for (int i = 0; i < measures.Count; i++)
            {
                var here = MeterLookup.SharedTime(measures[i]);
                if (before != here) begins[i] = here;
                before = here;
            }
            return begins;
        }

        /// <summary>
        /// Places the texts so that none covers another. Where the measures are too narrow for
        /// all, the time signature stands and a neighbouring measure's number is left out; a time
        /// signature with no room after the one before it is left out.
        /// </summary>
        /// <param name="entries">The measures in order.</param>
        /// <param name="widthOf">The width a text takes when drawn.</param>
        internal static IReadOnlyList<MeasureLaneLabel> Place(IEnumerable<MeasureLaneEntry> entries, Func<string, double> widthOf)
        {
            var placed = new List<MeasureLaneLabel>();
            double signatureEnd = double.NegativeInfinity;   // right edge of the last time signature
            foreach (var entry in entries)
            {
                double x = entry.BarLineX + AfterBarLine;
                bool room = x >= signatureEnd + BetweenTexts;

                if (entry.TimeSignature is { } signature && room)
                {
                    // The numbers of earlier measures that reach this far give way.
                    while (placed.Count > 0 && !placed[^1].IsTimeSignature
                           && placed[^1].X + widthOf(placed[^1].Text) + BetweenTexts > x)
                        placed.RemoveAt(placed.Count - 1);

                    if (entry.Number is { } own)
                    {
                        placed.Add(new MeasureLaneLabel(own, x, false));
                        x += widthOf(own) + BetweenTexts;
                    }
                    placed.Add(new MeasureLaneLabel(signature, x, true));
                    signatureEnd = x + widthOf(signature);
                }
                else if (entry.Number is { } number && room)
                {
                    placed.Add(new MeasureLaneLabel(number, x, false));
                }
            }
            return placed;
        }
    }
}
