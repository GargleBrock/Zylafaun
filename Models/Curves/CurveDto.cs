using System;
using System.Collections.Generic;

namespace Zylafaun.Models.Curves
{
 // Serializable DTOs for persisting piecewise curves
 public sealed class StartExDto
 {
 public int MeasureNumber { get; set; }
 public int BeatNumber { get; set; }
 public int FractionNumerator { get; set; }
 public int FractionDenominator { get; set; }
 }
 public sealed class TangentDto
 {
 public double dBeats { get; set; }
 public double dY { get; set; }
 }
 public sealed class AnchorDto
 {
 public StartExDto Position { get; set; } = new();
 public double Y { get; set; }
 public TangentDto? In { get; set; }
 public TangentDto? Out { get; set; }
 }
 public sealed class SegmentParamDto
 {
 public string Kind { get; set; } = "Linear";
 public double? Tension { get; set; }
 public double? Bias { get; set; }
 public bool? AutoHandles { get; set; }
 public object? Payload { get; set; }
 }
 public sealed class SegmentDto
 {
 public string Kind { get; set; } = "Linear";
 public SegmentParamDto? Params { get; set; }
 }
 public sealed class CurveDto
 {
 public StartExDto DomainStart { get; set; } = new();
 public StartExDto DomainEnd { get; set; } = new();
 public string Continuity { get; set; } = "C0";
 public List<AnchorDto> Anchors { get; set; } = new();
 public List<SegmentDto> Segments { get; set; } = new();
 /// <summary>D520: the curve's range scale, −1 to +1; left out of the file when 0.</summary>
 public double? RangeScale { get; set; }
 }
 }
