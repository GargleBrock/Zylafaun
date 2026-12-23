using System.Windows;

namespace Zylafaun.Models.Curves
{
    public sealed class PiecewiseCurve : IEditablePiecewiseMeteredCurve, ICurveChangeSource, IRangeScaledCurve
    {
        // ---- D520: the range scale (see IRangeScaledCurve) ----
        private double _rangeScale;
        private double _rangeGain = 1.0;
        private double _rangeOffset;

        public double RangeScale
        {
            get => _rangeScale;
            set
            {
                double v = double.IsNaN(value) ? 0.0 : Math.Clamp(value, -1.0, 1.0);
                if (v == _rangeScale) return;
                _rangeScale = v;
                Bump();
            }
        }

        public double RangeGain => _rangeGain;
        public double RangeOffset => _rangeOffset;

        public double ShownValue(double setValue) => Math.Clamp(setValue * _rangeGain + _rangeOffset, 0.0, 1.0);

        public double EvaluateSetValue(StartPositionEx pos) => EvaluateRaw(pos);

        /// <summary>
        /// The gain and offset the present range scale and control points give. Run whenever
        /// either changes, before the change is announced.
        /// </summary>
        private void RecomputeRangeMap()
        {
            var (gain, offset) = RangeScaleMap.About(_rangeScale, _anchors.Select(a => a.Y), 1.0);
            _rangeGain = gain;
            _rangeOffset = offset;
        }

        private readonly List<MeteredAnchor> _anchors;
        private readonly List<SegmentDef> _segments; // one per interval
        private MeasureSpanEx _domain;
        private int _version;
        public ContinuityOrder Continuity { get; init; } = ContinuityOrder.C0;
        // Optional title owned by the curve itself (for UI headers)
        public string? Title { get; set; }

        /// <summary>
        /// The time of a metric position in quarter notes, by the meters of the
        /// composition that holds this curve — set by that composition when the curve is
        /// registered or read (<see cref="Composition.AttachTimeRuler"/>). With it, the
        /// distance between two control points, and so the line's progress between them,
        /// follows the real bar lengths; without it (a curve outside any composition) the
        /// curve counts four beats to every measure, which is right only in 4/4 (ISS-001,
        /// his report 2026-10-18: a line between points on either side of a bar line
        /// "has a sharp angle at the measure bar ... as if there were another control
        /// very near, or at the measure bar").
        /// </summary>
        public Func<StartPositionEx, double>? TimeRuler { get; set; }
        // Change/version notification, surfaced via ICurveChangeSource (ISS-002).
        public int Version => _version;
        public event EventHandler? Changed;

        public PiecewiseCurve(MeasureSpanEx domain, IEnumerable<MeteredAnchor> anchors, IEnumerable<SegmentDef>? segmentDefs = null)
        {
            _domain = domain;
            _anchors = (anchors ?? Array.Empty<MeteredAnchor>())
            .OrderBy(a => a.Position, Comparer<StartPositionEx>.Create(PositionComparer.Compare))
            .ToList();
            if (_anchors.Count < 2)
            {
                _anchors.Clear();
                double y = 0.5;
                _anchors.Add(new MeteredAnchor(domain.Start, y));
                _anchors.Add(new MeteredAnchor(domain.End, y));
            }
            _segments = segmentDefs?.Select(sd => sd.Kind == CurveSegmentKind.Linear ? sd : new SegmentDef(CurveSegmentKind.CubicBezier, sd.Params)).ToList()
            ?? Enumerable.Repeat(new SegmentDef(CurveSegmentKind.CubicBezier, new CubicBezierParams()), _anchors.Count - 1).ToList();
            if (_segments.Count != _anchors.Count - 1)
            {
                while (_segments.Count < _anchors.Count - 1) _segments.Add(_segments.Last());
                while (_segments.Count > _anchors.Count - 1) _segments.RemoveAt(_segments.Count - 1);
            }
            _version = 0;
        }

        public MeasureSpanEx Domain => _domain;
        public IReadOnlyList<MeteredAnchor> Anchors => _anchors;
        public IReadOnlyList<SegmentDef> Segments => _segments;

        /// <summary>
        /// A separate curve with the same domain, control points, segments, range scale and
        /// title. Its time ruler is left unset: the composition that takes it attaches its own.
        /// </summary>
        public PiecewiseCurve Copy() => new(_domain, _anchors, _segments)
        {
            Continuity = Continuity,
            Title = Title,
            RangeScale = _rangeScale
        };

        public void SetDomain(MeasureSpanEx domain)
        {
            _domain = domain;
            Bump();
        }

        public int InsertAnchor(StartPositionEx pos, double y)
        {
            int idx = _anchors.FindIndex(a => PositionComparer.Compare(a.Position, pos) > 0);
            if (idx < 0) idx = _anchors.Count;
            _anchors.Insert(idx, new MeteredAnchor(pos, Math.Clamp(y, 0, 1)));
            _segments.Insert(Math.Max(0, Math.Min(idx - 1, _segments.Count)), _segments[Math.Max(0, Math.Min(_segments.Count - 1, idx - 1))]);
            Bump();
            return idx;
        }

        public void SetAnchor(int index, MeteredAnchor anchor)
        {
            if (index < 0 || index >= _anchors.Count) return;
            _anchors[index] = anchor with { Y = Math.Clamp(anchor.Y, 0, 1) };
            Bump();
        }

        public void RemoveAnchorAt(int index)
        {
            if (_anchors.Count <= 2 || index <= 0 || index >= _anchors.Count - 1) return; // keep endpoints
            _anchors.RemoveAt(index);
            if (_segments.Count >= 1 && index - 1 >= 0 && index - 1 < _segments.Count)
                _segments.RemoveAt(index - 1);
            Bump();
        }

        public void SetSegmentKindAfterAnchor(int anchorIndex, CurveSegmentKind kind, SegmentParams parameters)
        {
            if (anchorIndex < 0 || anchorIndex >= _anchors.Count - 1) return;
            // Collapse all non-linear requests to CubicBezier as the generic curve kind
            var effectiveKind = kind == CurveSegmentKind.Linear ? CurveSegmentKind.Linear : CurveSegmentKind.CubicBezier;
            _segments[anchorIndex] = new SegmentDef(effectiveKind, parameters);
            Bump();
        }

        /// <summary>The curve's shown value at a position (D520): its set-value height passed
        /// through the range scale. With the range scale at 0 this is the set-value height.</summary>
        public double Evaluate(StartPositionEx pos)
        {
            double raw = EvaluateRaw(pos);
            return _rangeScale == 0.0 ? raw : ShownValue(raw);
        }

        private double EvaluateRaw(StartPositionEx pos)
        {
            int segIdx = FindSegmentIndex(pos);
            if (segIdx < 0) return _anchors.First().Y;
            if (segIdx >= _segments.Count) return _anchors.Last().Y;
            return EvaluateSegment(segIdx, pos);
        }

        public double Derivative(StartPositionEx pos, DerivativeSide side = DerivativeSide.Auto)
        {
            int segIdx = FindSegmentIndex(pos, side);
            if (segIdx < 0) segIdx = 0;
            if (segIdx >= _segments.Count) segIdx = _segments.Count - 1;
            return DerivativeSegment(segIdx, pos) * _rangeGain;
        }

        public (double y, double dy) EvaluateWithDerivative(StartPositionEx pos)
        {
            int segIdx = FindSegmentIndex(pos);
            segIdx = Math.Clamp(segIdx, 0, Math.Max(0, _segments.Count - 1));
            double y = EvaluateSegment(segIdx, pos);
            double dy = DerivativeSegment(segIdx, pos);
            return _rangeScale == 0.0 ? (y, dy) : (ShownValue(y), dy * _rangeGain);
        }

        public IReadOnlyList<Point> Resample(int samples, IPositionProjector projector, Composition composition)
        {
            samples = Math.Max(2, samples);
            var list = new List<Point>(samples);
            for (int i = 0; i < samples; i++)
            {
                double x = i / (double)(samples - 1);
                var pos = projector.FromScalar01(x, _domain, composition);
                list.Add(new Point(x, Evaluate(pos)));
            }
            return list;
        }

        // === internals ===
        private void Bump()
        {
            RecomputeRangeMap();
            _version++;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private int FindSegmentIndex(StartPositionEx pos, DerivativeSide side = DerivativeSide.Auto)
        {
            for (int i = 0; i < _anchors.Count - 1; i++)
            {
                var a = _anchors[i].Position; var b = _anchors[i + 1].Position;
                int cmpA = PositionComparer.Compare(a, pos);
                int cmpB = PositionComparer.Compare(b, pos);
                if (cmpA <= 0 && cmpB > 0) return i; // inside [a,b)
                if (cmpB == 0 && side == DerivativeSide.Right) return i; // right-hand at joint
                if (cmpA == 0 && side == DerivativeSide.Left && i > 0) return i - 1; // left-hand at joint
            }
            return _anchors.Count - 2;
        }

        private double EvaluateSegment(int idx, StartPositionEx pos)
        {
            var a0 = _anchors[idx];
            var a1 = _anchors[idx + 1];
            double beats = BeatsBetween(a0.Position, a1.Position);
            double u = beats > 1e-9 ? BeatsBetween(a0.Position, pos) / beats : 0.0;
            u = Math.Clamp(u, 0.0, 1.0);
            var def = _segments[idx];
            return def.Kind switch
            {
                CurveSegmentKind.Linear => Lerp(a0.Y, a1.Y, u),
                CurveSegmentKind.Constant => a0.Y,
                CurveSegmentKind.CatmullRom => CatmullRomY(idx, u),
                CurveSegmentKind.Hermite => HermiteY(a0, a1, def.Params as HermiteParams, u, beats),
                CurveSegmentKind.CubicBezier => BezierY(idx, u),
                _ => Lerp(a0.Y, a1.Y, u)
            };
        }

        private double DerivativeSegment(int idx, StartPositionEx pos)
        {
            var a0 = _anchors[idx];
            var a1 = _anchors[idx + 1];
            double beats = BeatsBetween(a0.Position, a1.Position);
            double u = beats > 1e-9 ? BeatsBetween(a0.Position, pos) / beats : 0.0;
            u = Math.Clamp(u, 0.0, 1.0);
            var def = _segments[idx];
            return def.Kind switch
            {
                CurveSegmentKind.Linear => (a1.Y - a0.Y) / Math.Max(1e-9, beats),
                CurveSegmentKind.Constant => 0.0,
                CurveSegmentKind.CatmullRom => CatmullRomDy(idx, u) / Math.Max(1e-9, beats),
                CurveSegmentKind.Hermite => HermiteDy(a0, a1, def.Params as HermiteParams, u, beats),
                CurveSegmentKind.CubicBezier => BezierDy(idx, u) / Math.Max(1e-9, beats),
                _ => (a1.Y - a0.Y) / Math.Max(1e-9, beats)
            };
        }

        /// <summary>
        /// The distance from <paramref name="a"/> to <paramref name="b"/> in the curve's
        /// time unit: quarter notes by the composition's meters when a
        /// <see cref="TimeRuler"/> is attached, else beats counted four to the measure.
        /// </summary>
        private double BeatsBetween(StartPositionEx a, StartPositionEx b)
        {
            if (TimeRuler is { } ruler) return ruler(b) - ruler(a);
            double A = (a.BeatNumber - 1) + (a.FractionDenominator > 0 ? (double)a.FractionNumerator / a.FractionDenominator : 0.0);
            double B = (b.BeatNumber - 1) + (b.FractionDenominator > 0 ? (double)b.FractionNumerator / b.FractionDenominator : 0.0);
            return (b.MeasureNumber - a.MeasureNumber) * 4.0 + (B - A);
        }

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;

        private double CatmullRomY(int idx, double u)
        {
            double p0 = _anchors[Math.Max(0, idx - 1)].Y;
            double p1 = _anchors[idx].Y;
            double p2 = _anchors[idx + 1].Y;
            double p3 = _anchors[Math.Min(_anchors.Count - 1, idx + 2)].Y;
            return PiecewiseMath.CatmullRom(p0, p1, p2, p3, u);
        }
        private double CatmullRomDy(int idx, double u)
        {
            double p0 = _anchors[Math.Max(0, idx - 1)].Y;
            double p1 = _anchors[idx].Y;
            double p2 = _anchors[idx + 1].Y;
            double p3 = _anchors[Math.Min(_anchors.Count - 1, idx + 2)].Y;
            return PiecewiseMath.CatmullRomDeriv(p0, p1, p2, p3, u);
        }

        private double HermiteY(MeteredAnchor a0, MeteredAnchor a1, HermiteParams? hp, double u, double beats)
        {
            double m0 = (a0.Out?.dY ?? (a1.Y - a0.Y)) / Math.Max(1e-9, (a0.Out?.dBeats ?? beats));
            double m1 = (a1.In?.dY ?? (a1.Y - a0.Y)) / Math.Max(1e-9, (a1.In?.dBeats ?? beats));
            double u2 = u * u; double u3 = u2 * u;
            double h00 = 2 * u3 - 3 * u2 + 1;
            double h10 = u3 - 2 * u2 + u;
            double h01 = -2 * u3 + 3 * u2;
            double h11 = u3 - u2;
            return h00 * a0.Y + h10 * m0 * beats + h01 * a1.Y + h11 * m1 * beats;
        }
        private double HermiteDy(MeteredAnchor a0, MeteredAnchor a1, HermiteParams? hp, double u, double beats)
        {
            double m0 = (a0.Out?.dY ?? (a1.Y - a0.Y)) / Math.Max(1e-9, (a0.Out?.dBeats ?? beats));
            double m1 = (a1.In?.dY ?? (a1.Y - a0.Y)) / Math.Max(1e-9, (a1.In?.dBeats ?? beats));
            double u2 = u * u;
            double dh00 = 6 * u2 - 6 * u;
            double dh10 = 3 * u2 - 4 * u + 1;
            double dh01 = -6 * u2 + 6 * u;
            double dh11 = 3 * u2 - 2 * u;
            double dYdU = dh00 * a0.Y + dh10 * m0 * beats + dh01 * a1.Y + dh11 * m1 * beats;
            double du_dBeat = 1.0 / Math.Max(1e-9, beats);
            return dYdU * du_dBeat;
        }

        private (double dStart, double dEnd) AutoDerivatives(int segIndex)
        {
            // Approximate derivatives at the segment endpoints using neighboring anchors.
            // Derivatives are with respect to beats (y per beat).
            var a0 = _anchors[segIndex];
            var a1 = _anchors[segIndex + 1];

            // Beats distance of this segment
            double segBeats = BeatsBetween(a0.Position, a1.Position);
            if (segBeats < 1e-9) segBeats = 1e-9;

            // Derivative at start (a0). A neighbour at the same time is the other side of a
            // jump (D472): the line starts afresh there, as at the curve's first point, and
            // the height across the jump does not bend this stretch.
            double dStart;
            double beatsPrev = segIndex == 0 ? 0 : BeatsBetween(_anchors[segIndex - 1].Position, a0.Position);
            if (segIndex == 0 || beatsPrev < 1e-9)
            {
                // Forward difference
                dStart = (_anchors[segIndex + 1].Y - a0.Y) / segBeats;
            }
            else
            {
                var aPrev = _anchors[segIndex - 1];
                // Weighted central difference
                dStart = (a1.Y - aPrev.Y) / (beatsPrev + segBeats);
            }

            // Derivative at end (a1); likewise ending afresh at a jump.
            double dEnd;
            double beatsNext = segIndex >= _anchors.Count - 2 ? 0 : BeatsBetween(a1.Position, _anchors[segIndex + 2].Position);
            if (segIndex >= _anchors.Count - 2 || beatsNext < 1e-9)
            {
                // Backward difference
                dEnd = (a1.Y - a0.Y) / segBeats;
            }
            else
            {
                var aNext = _anchors[segIndex + 2];
                dEnd = (aNext.Y - a0.Y) / (segBeats + beatsNext);
            }

            // Clamp derivatives to keep curve within [0,1] range more stably (optional)
            // You can relax or remove if you want overshoot.
            dStart = Math.Clamp(dStart, -1.0, 1.0);
            dEnd = Math.Clamp(dEnd, -1.0, 1.0);
            return (dStart, dEnd);
        }

        private double BezierY(int idx, double u)
        {
            var a0 = _anchors[idx]; var a1 = _anchors[idx + 1];
            double y0 = a0.Y; double y3 = a1.Y;
            double beats = BeatsBetween(a0.Position, a1.Position);
            if (beats < 1e-9) beats = 1e-9;

            // If explicit tangents exist, use them; else auto-generate smooth derivatives.
            double d0 = a0.Out?.dY / Math.Max(1e-9, a0.Out?.dBeats ?? beats) ?? double.NaN;
            double d1 = a1.In?.dY / Math.Max(1e-9, a1.In?.dBeats ?? beats) ?? double.NaN;
            if (double.IsNaN(d0) || double.IsNaN(d1))
            {
                var auto = AutoDerivatives(idx);
                if (double.IsNaN(d0)) d0 = auto.dStart;
                if (double.IsNaN(d1)) d1 = auto.dEnd;
            }

            // Convert Hermite (y0,d0,y3,d1) to Bezier control points for cubic:
            // y1 = y0 + (d0 * beats)/3, y2 = y3 - (d1 * beats)/3
            double y1 = y0 + d0 * beats / 3.0;
            double y2 = y3 - d1 * beats / 3.0;
            return PiecewiseMath.Bezier(y0, y1, y2, y3, u);
        }
        private double BezierDy(int idx, double u)
        {
            var a0 = _anchors[idx]; var a1 = _anchors[idx + 1];
            double y0 = a0.Y; double y3 = a1.Y;
            double beats = BeatsBetween(a0.Position, a1.Position);
            if (beats < 1e-9) beats = 1e-9;

            double d0 = a0.Out?.dY / Math.Max(1e-9, a0.Out?.dBeats ?? beats) ?? double.NaN;
            double d1 = a1.In?.dY / Math.Max(1e-9, a1.In?.dBeats ?? beats) ?? double.NaN;
            if (double.IsNaN(d0) || double.IsNaN(d1))
            {
                var auto = AutoDerivatives(idx);
                if (double.IsNaN(d0)) d0 = auto.dStart;
                if (double.IsNaN(d1)) d1 = auto.dEnd;
            }
            double y1 = y0 + d0 * beats / 3.0;
            double y2 = y3 - d1 * beats / 3.0;
            // Bezier derivative with respect to normalized u, then scale by du/dBeat =1/beats
            double dy_du = PiecewiseMath.BezierDeriv(y0, y1, y2, y3, u);
            return dy_du / beats;
        }
    }
}
