using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Zylafaun.Models;
using Zylafaun.Models.Curves;

namespace Zylafaun.Views.Controls
{
    internal static class CurveEditorAdapters
    {
        public static IReadOnlyList<Point> ToNormalizedEditorPoints(IPiecewiseMeteredCurve curve)
        {
            if (curve == null) return Array.Empty<Point>();

            // Editor X is normalized 0..1 across the curve domain.
            // Editor Y is normalized 0..1 (top=0 for these editors).
            var domain = curve.Domain;

            double startBeatFrac = (domain.Start.BeatNumber - 1) + (domain.Start.FractionDenominator > 0 ? (double)domain.Start.FractionNumerator / domain.Start.FractionDenominator : 0.0);
            double endBeatFrac = (domain.End.BeatNumber - 1) + (domain.End.FractionDenominator > 0 ? (double)domain.End.FractionNumerator / domain.End.FractionDenominator : 0.0);
            double denom = (domain.End.MeasureNumber - domain.Start.MeasureNumber) + (endBeatFrac - startBeatFrac) / 4.0;
            if (denom <= 0) denom = 1.0;

            return curve.Anchors
                .Select(a =>
                {
                    double aBeatFrac = (a.Position.BeatNumber - 1) + (a.Position.FractionDenominator > 0 ? (double)a.Position.FractionNumerator / a.Position.FractionDenominator : 0.0);
                    double num = (a.Position.MeasureNumber - domain.Start.MeasureNumber) + (aBeatFrac - startBeatFrac) / 4.0;
                    double x01 = Math.Clamp(num / denom, 0.0, 1.0);
                    double yEditor = Math.Clamp(1.0 - a.Y, 0.0, 1.0);
                    return new Point(x01, yEditor);
                })
                .OrderBy(p => p.X)
                .ToList();
        }

        public static void ApplyNormalizedEditorPoints(Composition composition, IEditablePiecewiseMeteredCurve curve, IEnumerable<Point> normalizedPoints)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (curve == null) throw new ArgumentNullException(nameof(curve));
            if (normalizedPoints == null) return;

            var ordered = normalizedPoints
                .Select(p => new Point(Math.Clamp(p.X, 0.0, 1.0), Math.Clamp(p.Y, 0.0, 1.0)))
                .OrderBy(p => p.X)
                .ToList();

            if (ordered.Count < 2)
                return;

            var domain = curve.Domain;

            // Fast path: if the point count matches the existing anchor count, mutate in-place.
            // This keeps identity stable during drag operations and avoids insert/delete churn.
            if (curve.Anchors.Count == ordered.Count)
            {
                for (int i = 0; i < ordered.Count; i++)
                {
                    var existing = curve.Anchors[i];
                    double y = Math.Clamp(1.0 - ordered[i].Y, 0.0, 1.0);
                    curve.SetAnchor(i, existing with { Y = y });
                }
                return;
            }

            // Slow path: rebuild anchor set only when the editor changed point cardinality.

            // Simple inverse mapping using a fixed 16-subdivision fraction.
            // Keeps this adapter consistent with existing lane scalar approximations.
            StartPositionEx FromX01(double x)
            {
                x = Math.Clamp(x, 0.0, 1.0);
                int m = (int)Math.Round(domain.Start.MeasureNumber + (domain.End.MeasureNumber - domain.Start.MeasureNumber) * x);
                int beat = 1;
                int den = 16;
                int num = 0;
                return StartPositionEx.Create(Math.Max(1, m), Math.Max(1, beat), num, den);
            }

            while (curve.Anchors.Count > 2)
            {
                curve.RemoveAnchorAt(1);
            }

            curve.SetAnchor(0, new MeteredAnchor(domain.Start, Math.Clamp(1.0 - ordered[0].Y, 0.0, 1.0)));
            curve.SetAnchor(curve.Anchors.Count - 1, new MeteredAnchor(domain.End, Math.Clamp(1.0 - ordered[^1].Y, 0.0, 1.0)));

            for (int i = 1; i < ordered.Count - 1; i++)
            {
                var pos = FromX01(ordered[i].X);
                double y = Math.Clamp(1.0 - ordered[i].Y, 0.0, 1.0);
                curve.InsertAnchor(pos, y);
            }
        }
    }
}
