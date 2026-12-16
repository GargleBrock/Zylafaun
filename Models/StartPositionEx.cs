using System;

namespace Zylafaun.Models
{
 /// <summary>
 /// Extended, meter-aware start position (measure, beat, fraction of the beat). Immutable.
 /// Used for positions that must not move with tempo: function-curve anchors and lookups such
 /// as the tempo at a position. Notes and rests no longer carry one (removed 2026-11-03,
 /// wip/note-length-lookup): it was a copy of their start time that nothing read.
 /// </summary>
 public sealed record StartPositionEx
 {
 /// <summary>
 ///1-based measure number.
 /// </summary>
 public int MeasureNumber { get; init; }
 /// <summary>
 ///1-based beat number within the measure.
 /// </summary>
 public int BeatNumber { get; init; }
 /// <summary>
 /// Fraction numerator within the beat.0 means on the beat.
 /// </summary>
 public int FractionNumerator { get; init; }
 /// <summary>
 /// Fraction denominator within the beat.1 means whole beat.
 /// </summary>
 public int FractionDenominator { get; init; }

 private StartPositionEx(int measureNumber, int beatNumber, int fracNum, int fracDen)
 {
 if (measureNumber <1) throw new ArgumentOutOfRangeException(nameof(measureNumber));
 if (beatNumber <1) throw new ArgumentOutOfRangeException(nameof(beatNumber));
 if (fracDen <1) throw new ArgumentOutOfRangeException(nameof(fracDen));
 if (fracNum <0 || fracNum >= fracDen) throw new ArgumentOutOfRangeException(nameof(fracNum), "0 <= num < den");

 MeasureNumber = measureNumber;
 BeatNumber = beatNumber;
 FractionNumerator = fracNum;
 FractionDenominator = fracDen;
 }

 /// <summary>
 /// Factory method with basic validation. Denominator defaults to1 if zero is provided.
 /// </summary>
 public static StartPositionEx Create(int measureNumber, int beatNumber, int fractionNumerator =0, int fractionDenominator =1)
 => new(measureNumber, beatNumber, fractionNumerator, Math.Max(1, fractionDenominator));

 public override string ToString()
 => FractionNumerator ==0
 ? $"m{MeasureNumber}:{BeatNumber}"
 : $"m{MeasureNumber}:{BeatNumber}+{FractionNumerator}/{FractionDenominator}";
 }
}
