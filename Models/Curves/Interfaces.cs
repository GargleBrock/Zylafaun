using System;
using System.Collections.Generic;
using System.Windows;
using Zylafaun.Models;

namespace Zylafaun.Models.Curves
{
 // Segment kind per interval
 public enum CurveSegmentKind
 {
 Linear,
 CubicBezier, // Treated as the generic smooth "Curve" kind
 [System.Obsolete("Use CubicBezier instead")] CatmullRom,
 [System.Obsolete("Use CubicBezier instead")] Hermite,
 [System.Obsolete("Use CubicBezier instead")] Constant,
 [System.Obsolete("Use CubicBezier instead")] Custom
 }

 // Parameter bag per segment kind (extensible)
 public abstract record SegmentParams;
 public record LinearParams() : SegmentParams;
 public record CubicBezierParams(bool AutoHandles = true) : SegmentParams;
 public record CatmullRomParams(double Tension =0.5) : SegmentParams;
 public record HermiteParams(double Tension =0.0, double Bias =0.0) : SegmentParams;
 public record CustomParams(object Payload) : SegmentParams;

 public enum ContinuityOrder { C0, C1, C2 }
 public enum DerivativeSide { Auto, Left, Right }

 // Comparer for StartPositionEx in metered order (measure, beat, fraction)
 public static class PositionComparer
 {
 public static int Compare(StartPositionEx a, StartPositionEx b)
 {
 if (a.MeasureNumber != b.MeasureNumber) return a.MeasureNumber.CompareTo(b.MeasureNumber);
 if (a.BeatNumber != b.BeatNumber) return a.BeatNumber.CompareTo(b.BeatNumber);
 double fa = a.FractionDenominator >0 ? (double)a.FractionNumerator / a.FractionDenominator :0.0;
 double fb = b.FractionDenominator >0 ? (double)b.FractionNumerator / b.FractionDenominator :0.0;
 return fa.CompareTo(fb);
 }
 }

 // Metered domain span (composition mode)
 public readonly record struct MeasureSpanEx(StartPositionEx Start, StartPositionEx End)
 {
 public bool IsEmpty => PositionComparer.Compare(Start, End) >=0;
 public override string ToString() => $"[{Start}..{End})";
 }

 // Editing primitives
 public readonly record struct Tangent(double dBeats, double dY);

 public readonly record struct MeteredAnchor(
 StartPositionEx Position,
 double Y,
 Tangent? In = null,
 Tangent? Out = null);

 public readonly record struct SegmentDef(CurveSegmentKind Kind, SegmentParams? Params);

 // Projector maps metered positions to scalar x in [0..1]
 public interface IPositionProjector
 {
 double ToScalar01(StartPositionEx pos, MeasureSpanEx domain, Composition composition);
 StartPositionEx FromScalar01(double x, MeasureSpanEx domain, Composition composition);
 double BeatsBetween(StartPositionEx a, StartPositionEx b, Composition composition);
 }

 // Read-only piecewise metered curve
 public interface IPiecewiseMeteredCurve
 {
 MeasureSpanEx Domain { get; }
 IReadOnlyList<MeteredAnchor> Anchors { get; }
 IReadOnlyList<SegmentDef> Segments { get; } // Segments.Count == Anchors.Count-1
 ContinuityOrder Continuity { get; }

 double Evaluate(StartPositionEx pos);
 double Derivative(StartPositionEx pos, DerivativeSide side = DerivativeSide.Auto);
 (double y, double dy) EvaluateWithDerivative(StartPositionEx pos);

 IReadOnlyList<Point> Resample(int samples, IPositionProjector projector, Composition composition);
 }

 // Optional change-notification contract for observable curves (ISS-002).
 // Kept separate from IPiecewiseMeteredCurve so a curve can be a pure read
 // source without being forced to raise change events. Consumers that want
 // live updates probe for it: `if (curve is ICurveChangeSource src) ...`.
 public interface ICurveChangeSource
 {
 event EventHandler? Changed;
 int Version { get; }
 }

 /// <summary>
 /// D520 (his order 2026-11-16): a curve whose whole range of values can be squeezed toward
 /// the average of its control points or spread about it by one number, the range scale,
 /// without changing any control point.
 ///
 /// <para>Two values are told apart. The DIMENSION MINIMUM is the lowest value the lane's
 /// dimension allows — height 0 on every lane: the lowest tempo allowed on the tempo lane,
 /// velocity zero on a velocity lane. A control point's SET VALUE is the height it was
 /// calculated at or set to by hand — <see cref="MeteredAnchor.Y"/>, never changed by the
 /// range scale. The SHOWN VALUE is what is drawn and played: the set value passed through
 /// the range scale.</para>
 ///
 /// <para>D520 fourth amendment (2026-11-17): the range scale works about the AVERAGE of the
 /// control points' set values, and keeps their order. Range scale −1: every shown value is
 /// the average. 0: every shown value is its set value. Between −1 and 0: each point stands
 /// at that fraction of its distance from the average. +1: the points are spread about the
 /// average until the first of them reaches the top or the bottom of the lane. Between 0 and
 /// +1: in between. The arithmetic is <see cref="RangeScaleMap.About"/>. (Until this
 /// amendment −1 laid every value on the dimension minimum, and +1 put the lowest point on
 /// the bottom and the highest on the top.)</para>
 ///
 /// <para>For any one range scale the shown value is the set value times
 /// <see cref="RangeGain"/> plus <see cref="RangeOffset"/>, kept within 0 to 1.
 /// <see cref="IPiecewiseMeteredCurve.Evaluate"/> answers with shown values.</para>
 /// </summary>
 public interface IRangeScaledCurve
 {
 /// <summary>−1 to +1; 0 leaves every value at its set value.</summary>
 double RangeScale { get; set; }
 double RangeGain { get; }
 double RangeOffset { get; }
 /// <summary>The shown value of a set value under the present range scale.</summary>
 double ShownValue(double setValue);
 /// <summary>The curve's height at a position in set values, the range scale left out.</summary>
 double EvaluateSetValue(StartPositionEx pos);
 }

 // Editable curve (optional for editors)
 public interface IEditablePiecewiseMeteredCurve : IPiecewiseMeteredCurve
 {
 void SetDomain(MeasureSpanEx domain);
 int InsertAnchor(StartPositionEx pos, double y);
 void SetAnchor(int index, MeteredAnchor anchor);
 void RemoveAnchorAt(int index);
 void SetSegmentKindAfterAnchor(int anchorIndex, CurveSegmentKind kind, SegmentParams parameters);
 }
}
