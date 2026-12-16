using System;
using System.Linq;

namespace Zylafaun.Models
{
 /// <summary>
 /// Helper conversions for StartPositionEx <-> chronons using Composition meters.
 /// Chronons are the metric position grid for composition mode.
 /// </summary>
 public static class StartPositionExHelpers
 {
 private static readonly int[] AllowedDenominators = new[] {1,2,3,4,5,6,8,10,12,16,24,32,48,64 };

 /// <summary>
 /// Builds a StartPositionEx from absolute chronons using the composition's measure map.
 /// Quantizes the beat fraction to common denominators.
 /// NOTE: Method name says "Ticks" for legacy compatibility but uses chronons.
 /// </summary>
 public static StartPositionEx FromTicks(Composition composition, ulong absoluteTicks)
 {
 if (composition == null) throw new ArgumentNullException(nameof(composition));

 var measures = composition.Measures;
 if (measures.Count == 0)
 return StartPositionEx.Create(1, 1, 0, 1);

 int measureIndex = 0;
 for (int i = 0; i < measures.Count; i++)
 {
 var m = measures[i];
 if (absoluteTicks >= m.StartTime && absoluteTicks < m.EndTime)
 { measureIndex = i; break; }
 if (absoluteTicks >= m.EndTime) measureIndex = i;
 }
 return FromMeasureAt(composition, measures[measureIndex], absoluteTicks);
 }

 /// <summary>
 /// Hint-carrying variant of <see cref="FromTicks(Composition, ulong)"/> for
 /// monotonic sweeps (e.g. sampling a tempo curve across a whole piece):
 /// the measure search starts at <paramref name="measureIndexHint"/> and the
 /// hint is updated to the resolved index, making a full sweep O(samples +
 /// measures) instead of O(samples × measures). Identical results.
 /// </summary>
 public static StartPositionEx FromTicks(Composition composition, ulong absoluteTicks, ref int measureIndexHint)
 {
 if (composition == null) throw new ArgumentNullException(nameof(composition));

 var measures = composition.Measures;
 if (measures.Count == 0)
 return StartPositionEx.Create(1, 1, 0, 1);

 int i = Math.Clamp(measureIndexHint, 0, measures.Count - 1);
 while (i > 0 && absoluteTicks < measures[i].StartTime) i--;
 while (i < measures.Count - 1 && absoluteTicks >= measures[i].EndTime) i++;
 measureIndexHint = i;
 return FromMeasureAt(composition, measures[i], absoluteTicks);
 }

 private static StartPositionEx FromMeasureAt(Composition composition, Measure measure, ulong absoluteTicks)
 {
 ulong ticksIntoMeasure = absoluteTicks >= measure.StartTime ? (absoluteTicks - measure.StartTime) : 0;

 var sig = MeterLookup.SharedTime(measure);
 // Chronons per beat (this grid is chronons, NOT MIDI ticks). Using
 // TicksPerQuarterNote (480) here collapsed every sub-measure position to the
 // barline because the beat offset was ~480 against a chronon-scale measure start.
 double ticksPerBeat = ChrononTime.CHRONONS_PER_QUARTER_NOTE * (4.0 / Math.Max(1, sig.BeatUnit));
 if (ticksPerBeat <= 0.0) ticksPerBeat = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

 int beatsPerMeasure = Math.Max(1, sig.BeatsPerMeasure);
 int beatNumber = (int)Math.Floor(ticksIntoMeasure / ticksPerBeat) + 1;
 if (beatNumber > beatsPerMeasure) beatNumber = beatsPerMeasure;

 double ticksIntoBeat = (double)ticksIntoMeasure - ((beatNumber - 1) * ticksPerBeat);
 double frac = ticksIntoBeat / ticksPerBeat;
 frac = Math.Max(0, Math.Min(0.999999, frac));

 int bestDen = 1; int bestNum = 0; double bestErr = double.MaxValue;
 foreach (var den in AllowedDenominators)
 {
 int num = (int)Math.Round(frac * den);
 if (num >= den) num = den - 1;
 double candidate = den == 0 ? 0 : (double)num / den;
 double err = Math.Abs(candidate - frac);
 if (err < bestErr)
 { bestErr = err; bestDen = den; bestNum = num; if (bestErr < 1e-6) break; }
 }

 return StartPositionEx.Create(measure.MeasureNumber, Math.Max(1, beatNumber), Math.Max(0, bestNum), Math.Max(1, bestDen));
 }

 /// <summary>
 /// Converts a StartPositionEx to absolute chronons using the composition's measure map.
 /// NOTE: Method name says "Ticks" for legacy compatibility but returns chronons.
 /// </summary>
 public static ulong ToTicks(Composition composition, StartPositionEx start)
 {
 if (composition == null) throw new ArgumentNullException(nameof(composition));
 if (start == null) throw new ArgumentNullException(nameof(start));

 var m = composition.GetMeasure(start.MeasureNumber) ?? composition.Measures.LastOrDefault();
 if (m == null) return 0;

 var sig = MeterLookup.SharedTime(m);
 // Chronons per beat (this grid is chronons, NOT MIDI ticks) — must match FromMeasureAt:
 // a whole note over the beat unit. Worked in whole numbers, in 128 bits (D391: a
 // chronon count never passes through a double, which is exact only to 73 whole notes
 // at the 2026-11-06 whole note): the position is the measure's start plus a whole note
 // times (beat index + fraction) over the beat unit, rounded to the nearest chronon.
 ulong beatUnit = (ulong)Math.Max(1, sig.BeatUnit);
 ulong beatIndex = (ulong)Math.Max(0, start.BeatNumber - 1);
 ulong den = start.FractionDenominator > 0 ? (ulong)start.FractionDenominator : 1UL;
 ulong num = start.FractionDenominator > 0 ? (ulong)Math.Max(0, start.FractionNumerator) : 0UL;

 UInt128 numerator = (UInt128)ChrononTime.CHRONONS_PER_WHOLE_NOTE * (beatIndex * den + num);
 UInt128 denominator = (UInt128)beatUnit * den;
 UInt128 offset = numerator / denominator;
 if ((numerator % denominator) * 2 >= denominator) offset++;
 UInt128 v = m.StartTime + offset;
 return v >= ulong.MaxValue ? ulong.MaxValue : (ulong)v;
 }

 /// <summary>
 /// Returns the metric position at the end of the given measure (the last tick inside it).
 /// This maps EndTime -1 back to StartPositionEx to avoid stepping into the next measure.
 /// </summary>
 public static StartPositionEx GetEndOfMeasure(Composition composition, int measureNumber)
 {
 if (composition == null) throw new ArgumentNullException(nameof(composition));
 var m = composition.GetMeasure(measureNumber) ?? composition.Measures.LastOrDefault();
 if (m == null) return StartPositionEx.Create(1, 1, 0, 1);
 ulong tickInside = m.EndTime > 0 ? (m.EndTime - 1) : 0;
 return FromTicks(composition, tickInside);
 }
 }
}
