using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models.Curves;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// Carries a drawn time shape (<see cref="TimeCurve"/>, in proportions of its span)
    /// into and out of the function lane's curve (ruling D450). The lane works in bars and
    /// beats; the sketch's span has none, so the lane is given a stand-in piece of
    /// <see cref="Measures"/> bars of 4/4 laid exactly across the span, and a proportion
    /// of the span is that share of the stand-in's quarters.
    /// </summary>
    public static class TimeCurveLaneMapping
    {
        /// <summary>Bars of 4/4 the stand-in piece holds: 64 quarters across the span.</summary>
        public const int Measures = 16;

        /// <summary>Quarters across the whole span.</summary>
        public const double TotalQuarters = Measures * 4.0;

        /// <summary>Fraction denominator anchors are placed to within a beat.</summary>
        private const int FractionDenominator = 64;

        /// <summary>
        /// One step of the grid anchors are placed on, as a share of the span: two places
        /// this close are one place. A boundary between members (an exact share such as a
        /// third) and an anchor sent onto it in the lane (placed on the grid) differ by less.
        /// </summary>
        public const double Tolerance = 1.0 / (TotalQuarters * FractionDenominator);

        /// <summary>
        /// Adds <paramref name="p"/> after the points already laid, if it keeps them in
        /// order: a later place, or the same place as the last one as the second side of a
        /// jump (D472) — never a third at one place, and never a jump at the first point.
        /// </summary>
        private static void AddInOrder(List<TimeCurvePoint> points, TimeCurvePoint p)
        {
            if (points.Count == 0 || p.X > points[^1].X) { points.Add(p); return; }
            if (p.X == points[^1].X && points.Count >= 2 && points[^2].X < p.X) points.Add(p);
        }

        /// <summary>The stand-in's domain: the first bar's downbeat to the bar after the last.</summary>
        public static MeasureSpanEx Domain =>
            new(StartPositionEx.Create(1, 1), StartPositionEx.Create(Measures + 1, 1));

        /// <summary>A place across the span (0..1) as a position in the stand-in piece.</summary>
        public static StartPositionEx PositionAt(double x01)
        {
            double q = Math.Clamp(x01, 0, 1) * TotalQuarters;
            int wholeQuarters = (int)Math.Floor(q);
            int numerator = (int)Math.Round((q - wholeQuarters) * FractionDenominator);
            if (numerator >= FractionDenominator) { wholeQuarters++; numerator = 0; }
            int measure = wholeQuarters / 4 + 1;
            int beat = wholeQuarters % 4 + 1;
            return numerator == 0
                ? StartPositionEx.Create(measure, beat)
                : StartPositionEx.Create(measure, beat, numerator, FractionDenominator);
        }

        /// <summary>A position in the stand-in piece as a place across the span (0..1).</summary>
        public static double PlaceOf(StartPositionEx position)
        {
            double fraction = position.FractionDenominator > 0
                ? (double)position.FractionNumerator / position.FractionDenominator
                : 0.0;
            double q = (position.MeasureNumber - 1) * 4.0 + (position.BeatNumber - 1) + fraction;
            return Math.Clamp(q / TotalQuarters, 0, 1);
        }

        /// <summary>The lane's curve for a drawn shape: one anchor per point, Linear or
        /// Curve (the lane's smooth kind) per stretch.</summary>
        public static PiecewiseCurve ToLaneCurve(TimeCurve shape)
        {
            var source = shape.IsValid ? shape : TimeCurve.Level();
            var anchors = source.Points.Select(p => new MeteredAnchor(PositionAt(p.X), Math.Clamp(p.Y, 0, 1)));
            var segments = source.Points.Take(source.Points.Count - 1).Select(p => p.CurvedToNext
                ? new SegmentDef(CurveSegmentKind.CubicBezier, new CubicBezierParams())
                : new SegmentDef(CurveSegmentKind.Linear, new LinearParams()));
            return new PiecewiseCurve(Domain, anchors, segments.ToList());
        }

        /// <summary>The drawn shape the lane's curve now holds, in proportions of the
        /// span; the first anchor at 0 and the last at 1, as the lane keeps its ends. Two
        /// anchors at one place are kept as a jump (D472); an anchor out of order, a third
        /// at one place, or one standing on an end, gives way.</summary>
        public static TimeCurve FromLaneCurve(IPiecewiseMeteredCurve curve)
        {
            var anchors = curve.Anchors;
            var segments = curve.Segments;
            var points = new List<TimeCurvePoint>(anchors.Count);
            for (int i = 0; i < anchors.Count; i++)
            {
                bool end = i == 0 || i == anchors.Count - 1;
                double x = i == 0 ? 0 : i == anchors.Count - 1 ? 1 : PlaceOf(anchors[i].Position);
                if (!end && !(x > 0 && x < 1)) continue;
                var p = new TimeCurvePoint
                {
                    X = x,
                    Y = Math.Clamp(anchors[i].Y, 0, 1),
                    CurvedToNext = i < segments.Count && segments[i].Kind != CurveSegmentKind.Linear,
                };
                if (end) points.Add(p);
                else AddInOrder(points, p);
            }
            return new TimeCurve { Points = points };
        }

        /// <summary>
        /// The part of a curve over the stretch <paramref name="start"/>..<paramref name="end"/>
        /// of its span, re-spanned to 0..1 (ruling D451): what an enclosing level's curve
        /// shows inside an opened member, widened to the full width of the timeline. The
        /// stretch's end heights are the curve's heights there, read through the lane's own
        /// curve so a curved stretch is cut where it really runs; the anchors inside keep
        /// their places and kinds; the kind entering the stretch is kept on its first anchor.
        /// A stretch that is the whole span, or an empty one, gives the whole curve.
        /// </summary>
        public static TimeCurve StretchOf(TimeCurve whole, double start, double end)
        {
            var source = whole.IsValid ? whole : TimeCurve.Level();
            start = Math.Clamp(start, 0, 1);
            end = Math.Clamp(end, 0, 1);
            if (!(end > start) || (start <= 0 && end >= 1)) return source.Clone();
            double width = end - start;
            var lane = ToLaneCurve(source);
            // A jump on the stretch's own edge (D472): the stretch starts from the height
            // after a jump at its start, and ends at the height before one at its end.
            double startY = source.TryFindJump(start, Tolerance, out int js)
                ? source.Points[js + 1].Y
                : Math.Clamp(lane.Evaluate(PositionAt(start)), 0, 1);
            double endY = source.TryFindJump(end, Tolerance, out int je)
                ? source.Points[je].Y
                : Math.Clamp(lane.Evaluate(PositionAt(end)), 0, 1);
            var points = new List<TimeCurvePoint>
            {
                new()
                {
                    X = 0,
                    Y = startY,
                    CurvedToNext = KindThrough(source, start + Tolerance),
                },
            };
            foreach (var p in source.Points)
            {
                if (!(p.X > start + Tolerance) || !(p.X < end - Tolerance)) continue;
                double x = (p.X - start) / width;
                if (!(x < 1)) continue;
                AddInOrder(points, new TimeCurvePoint { X = x, Y = p.Y, CurvedToNext = p.CurvedToNext });
            }
            points.Add(new TimeCurvePoint { X = 1, Y = endY });
            return new TimeCurve { Points = points };
        }

        /// <summary>
        /// The curve with the stretch <paramref name="start"/>..<paramref name="end"/> of its
        /// span replaced by <paramref name="stretch"/>, drawn over 0..1 as the lane keeps it
        /// (ruling D451): the anchors outside the stretch stay as they were, the drawn
        /// anchors are laid across it, and the kind of the whole's own stretch running out
        /// of it is kept on the drawn curve's last anchor. A stretch that is the whole span
        /// gives the drawn curve itself.
        /// </summary>
        public static TimeCurve Spliced(TimeCurve whole, double start, double end, TimeCurve stretch)
        {
            var source = whole.IsValid ? whole : TimeCurve.Level();
            var drawn = stretch.IsValid ? stretch : TimeCurve.Level();
            start = Math.Clamp(start, 0, 1);
            end = Math.Clamp(end, 0, 1);
            if (!(end > start)) return source.Clone();
            if (start <= 0 && end >= 1) return drawn.Clone();
            bool kindOut = KindThrough(source, end + Tolerance);
            // A jump on the stretch's own edge (D472) keeps its outer side: the height before
            // a jump at the start and the height after one at the end are the neighbouring
            // members', and the drawn stretch is laid exactly at the jump's place.
            bool jumpAtStart = source.TryFindJump(start, Tolerance, out int js);
            bool jumpAtEnd = source.TryFindJump(end, Tolerance, out int je);
            double startX = jumpAtStart ? source.Points[js].X : start;
            double endX = jumpAtEnd ? source.Points[je].X : end;
            var points = new List<TimeCurvePoint>();
            foreach (var p in source.Points)
            {
                if (!(p.X < start - Tolerance)) break;
                points.Add(p.Clone());
            }
            if (jumpAtStart) AddInOrder(points, source.Points[js].Clone());
            for (int i = 0; i < drawn.Points.Count; i++)
            {
                var p = drawn.Points[i];
                bool last = i == drawn.Points.Count - 1;
                double x = i == 0 ? startX : last ? endX : startX + p.X * (endX - startX);
                AddInOrder(points, new TimeCurvePoint { X = x, Y = p.Y, CurvedToNext = last ? kindOut : p.CurvedToNext });
            }
            if (jumpAtEnd) AddInOrder(points, source.Points[je + 1].Clone());
            foreach (var p in source.Points)
            {
                if (!(p.X > end + Tolerance)) continue;
                AddInOrder(points, p.Clone());
            }
            return new TimeCurve { Points = points };
        }

        /// <summary>Whether the stretch of <paramref name="curve"/> running through
        /// <paramref name="x"/> is the lane's Curve kind: the kind leaving the last anchor
        /// at or before it.</summary>
        private static bool KindThrough(TimeCurve curve, double x)
        {
            bool curved = false;
            for (int i = 0; i < curve.Points.Count - 1; i++)
            {
                if (!(curve.Points[i].X <= x)) break;
                curved = curve.Points[i].CurvedToNext;
            }
            return curved;
        }
    }
}
