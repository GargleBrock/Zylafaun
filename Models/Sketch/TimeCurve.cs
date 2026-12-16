using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// A DRAWN time shape (ruling D450, 2026-11-05): a curve drawn in the function lane,
    /// stored with an attribute in place of one of the fixed <see cref="BasicCurveShape"/>
    /// glyphs. His words: "I would like to be able to store a curve drawn in our function
    /// control as the time shape rather than the simpler, set of fixed shapes."
    /// <para>
    /// It is stored in PROPORTIONS of the span it is drawn over, so it fits whatever width
    /// that span takes: each anchor's place across the span (0 at its start, 1 at its end),
    /// its height (0 at the bottom of the lane, 1 at the top), and whether the stretch
    /// leaving it is straight or curved — the function lane's own two kinds, Linear and
    /// Curve. The first anchor stands at 0 and the last at 1.
    /// </para>
    /// </summary>
    public sealed class TimeCurve
    {
        /// <summary>The anchors, in order across the span.</summary>
        public List<TimeCurvePoint> Points { get; set; } = new();

        /// <summary>
        /// A level line at <paramref name="height"/> (0..1): the curve a newly opened
        /// function lane starts from.
        /// </summary>
        public static TimeCurve Level(double height = 0.5) => new()
        {
            Points =
            {
                new TimeCurvePoint { X = 0, Y = Clamp01(height) },
                new TimeCurvePoint { X = 1, Y = Clamp01(height) },
            },
        };

        /// <summary>
        /// True when the curve can be drawn and read: two anchors or more, the first at 0
        /// and the last at 1, each place after the one before it, every height in 0..1 —
        /// except that two anchors between the ends may share one place (D472): the two
        /// sides of a JUMP, the height before it on the first and after it on the second.
        /// Three at one place, or a second anchor at 0 or at 1, is not readable.
        /// </summary>
        public bool IsValid
        {
            get
            {
                if (Points.Count < 2) return false;
                if (Points[0].X != 0 || Points[^1].X != 1) return false;
                for (int i = 0; i < Points.Count; i++)
                {
                    if (Points[i].Y < 0 || Points[i].Y > 1 || double.IsNaN(Points[i].Y)) return false;
                    if (i == 0) continue;
                    if (Points[i].X > Points[i - 1].X) continue;
                    bool pairInside = Points[i].X == Points[i - 1].X && i >= 2 && i <= Points.Count - 2 &&
                                      Points[i - 2].X < Points[i].X;
                    if (!pairInside) return false;
                }
                return true;
            }
        }

        /// <summary>
        /// Whether a jump stands at <paramref name="x"/>, within <paramref name="tolerance"/>
        /// (D472): two anchors sharing one place there. Gives the index of the first of the
        /// two, which holds the height before the jump; the second holds the height after.
        /// </summary>
        public bool TryFindJump(double x, double tolerance, out int firstIndex)
        {
            for (int i = 1; i + 1 < Points.Count; i++)
            {
                if (Points[i].X == Points[i + 1].X && Math.Abs(Points[i].X - x) <= tolerance)
                {
                    firstIndex = i;
                    return true;
                }
            }
            firstIndex = -1;
            return false;
        }

        /// <summary>A deep, independent copy.</summary>
        public TimeCurve Clone() => new() { Points = Points.Select(p => p.Clone()).ToList() };

        /// <summary>
        /// The height at <paramref name="x"/> (0..1 across the span) along STRAIGHT
        /// stretches between anchors. A curved stretch is read the same way here: its
        /// exact form is the function lane's, and a reader that needs it reads the lane's
        /// curve (see the sketch's lane adapter). Outside 0..1 the end heights hold. At a
        /// jump (D472) the height is the one after it, as the lane's curve reads it.
        /// </summary>
        public double LinearValueAt(double x)
        {
            if (Points.Count == 0) return 0;
            if (x <= Points[0].X) return Points[0].Y;
            // The stretch that starts at or before x and ends after it.
            for (int i = 1; i < Points.Count; i++)
            {
                if (x < Points[i].X)
                {
                    var a = Points[i - 1];
                    var b = Points[i];
                    double t = (x - a.X) / Math.Max(1e-12, b.X - a.X);
                    return a.Y + t * (b.Y - a.Y);
                }
            }
            return Points[^1].Y;
        }

        /// <summary>Writes the curve into an attribute's hash (ruling A20).</summary>
        internal void WriteHash(BinaryWriter writer)
        {
            writer.Write(Points.Count);
            foreach (var p in Points)
            {
                writer.Write(p.X);
                writer.Write(p.Y);
                writer.Write(p.CurvedToNext);
            }
        }

        private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }

    /// <summary>One anchor of a <see cref="TimeCurve"/>.</summary>
    public sealed class TimeCurvePoint
    {
        /// <summary>Place across the span: 0 at its start, 1 at its end.</summary>
        public double X { get; set; }

        /// <summary>Height: 0 at the bottom of the lane, 1 at the top.</summary>
        public double Y { get; set; }

        /// <summary>True when the stretch leaving this anchor is the lane's Curve kind;
        /// false for Linear. Meaningless on the last anchor.</summary>
        public bool CurvedToNext { get; set; }

        public TimeCurvePoint Clone() => new() { X = X, Y = Y, CurvedToNext = CurvedToNext };
    }
}
