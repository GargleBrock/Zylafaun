using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Curves;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The score's tempo line (the tempo curve on the foundation channel) read and written by
    /// bars, for the Sketch (D487 fifth amendment): the tempo at a bar's start, a tempo held from
    /// one bar to another, and the line following its bars when the Sketch adds, moves or takes
    /// away bars. A point of the line is kept by its bar's number, so without
    /// <see cref="Follow"/> the tempo of a moved section stayed where the section had stood.
    /// Tempos are crotchets per minute as the line shows them (its range scale applied). Runs
    /// with no window (D78).
    /// </summary>
    public static class TempoLine
    {
        private const double Same = 1e-9;

        private static StartPositionEx StartOf(int bar) => StartPositionEx.Create(Math.Max(1, bar), 1, 0, 1);

        private static int Order(StartPositionEx a, StartPositionEx b) => PositionComparer.Compare(a, b);

        /// <summary>The channel the tempo line belongs to; null when the piece has none.</summary>
        internal static int? Channel(Composition composition) =>
            (composition.GetFoundationChannel()
             ?? composition.GetChannelsByHierarchy().FirstOrDefault(c => c.HierarchyLevel == 0))?.ChannelIndex;

        /// <summary>The tempo line; null while the piece has none (it then stands at its own tempo throughout).</summary>
        public static PiecewiseCurve? Of(Composition composition) =>
            Channel(composition) is int ch
            && composition.TryGetFunctionCurve(ch, Composition.TempoCurveName, out var curve)
                ? curve as PiecewiseCurve
                : null;

        /// <summary>A tempo as the line can hold it: brought within the tempo lane's 40 to 208.
        /// Unchanged for a piece with no channel to hold the line.</summary>
        public static int Held(Composition composition, int crotchetsPerMinute) =>
            Channel(composition) is null
                ? crotchetsPerMinute
                : (int)Math.Round(Composition.TempoBpmFromCurveY(Composition.CurveYFromTempoBpm(crotchetsPerMinute)));

        /// <summary>The tempo the bar starts at: after the jump, where the line jumps at its bar line.</summary>
        public static double AtStartOf(Composition composition, int bar) =>
            Of(composition) is { } line ? Composition.TempoBpmFromCurveY(line.ShownValue(After(line, StartOf(bar)))) : composition.Tempo;

        /// <summary>The tempo the bar before ends at: before the jump, where the line jumps at the bar line.</summary>
        public static double JustBefore(Composition composition, int bar) =>
            Of(composition) is { } line ? Composition.TempoBpmFromCurveY(line.ShownValue(Before(line, StartOf(bar)))) : composition.Tempo;

        /// <summary>True while the line is the one a new piece is given: level, at the piece's own tempo.</summary>
        public static bool IsUnwritten(Composition composition)
        {
            if (Of(composition) is not { } line) return true;
            double own = Composition.CurveYFromTempoBpm(composition.Tempo);
            return line.Anchors.All(a => Math.Abs(line.ShownValue(a.Y) - own) < Same);
        }

        /// <summary>The set value just before <paramref name="at"/> (of two points at one place, the first).</summary>
        private static double Before(PiecewiseCurve line, StartPositionEx at)
        {
            foreach (var a in line.Anchors)
                if (Order(a.Position, at) == 0) return a.Y;
            return line.EvaluateSetValue(at);
        }

        /// <summary>The set value from <paramref name="at"/> on (of two points at one place, the last).</summary>
        private static double After(PiecewiseCurve line, StartPositionEx at)
        {
            for (int i = line.Anchors.Count - 1; i >= 0; i--)
                if (Order(line.Anchors[i].Position, at) == 0) return line.Anchors[i].Y;
            return line.EvaluateSetValue(at);
        }

        // ------------------------------------------------------------------ writing

        /// <summary>
        /// Writes a tempo at the start of <paramref name="first"/>: held to the end of
        /// <paramref name="last"/> where the line is level over those bars; where a change of tempo
        /// is drawn inside them, only its start is set and what is drawn is kept. The line before
        /// the first bar and after the last is not changed. True when the line changed.
        /// </summary>
        public static bool Write(Composition composition, int first, int last, int crotchetsPerMinute)
        {
            int n = composition.Measures.Count;
            if (first < 1 || first > n) return false;
            last = Math.Clamp(last, first, n);

            if (Channel(composition) is not int channel)
            {
                // Nowhere to hold a line: the piece's own tempo is all there is.
                if (first != 1 || composition.Tempo == crotchetsPerMinute) return false;
                composition.Tempo = crotchetsPerMinute;
                return true;
            }

            var domain = new MeasureSpanEx(StartOf(1), StartOf(n + 1));
            var old = Of(composition) ?? Level(domain, Composition.CurveYFromTempoBpm(composition.Tempo));
            old = WithShownValuesSet(old);
            double y = Composition.CurveYFromTempoBpm(crotchetsPerMinute);
            var (s, e) = (StartOf(first), StartOf(last + 1));

            double leftOfStart = Before(old, s), rightOfStart = After(old, s);
            double leftOfEnd = Before(old, e), rightOfEnd = After(old, e);
            bool drawn = Math.Abs(rightOfStart - leftOfEnd) > Same
                || old.Anchors.Any(a => Order(a.Position, s) > 0 && Order(a.Position, e) < 0 && Math.Abs(a.Y - rightOfStart) > Same);

            var points = new List<Point>();
            for (int i = 0; i < old.Anchors.Count; i++)
                if (Order(old.Anchors[i].Position, s) < 0) points.Add(new Point(old.Anchors[i], i));
            if (first > 1) points.Add(new Point(new MeteredAnchor(s, leftOfStart), -1));
            points.Add(new Point(new MeteredAnchor(s, y), -1));
            if (drawn)
            {
                for (int i = 0; i < old.Anchors.Count; i++)
                    if (Order(old.Anchors[i].Position, s) > 0 && Order(old.Anchors[i].Position, e) < 0)
                        points.Add(new Point(old.Anchors[i], i));
                points.Add(new Point(new MeteredAnchor(e, leftOfEnd), -1));
            }
            else
                points.Add(new Point(new MeteredAnchor(e, y), -1));
            if (last < n)
            {
                points.Add(new Point(new MeteredAnchor(e, rightOfEnd), -1));
                for (int i = 0; i < old.Anchors.Count; i++)
                    if (Order(old.Anchors[i].Position, e) > 0 && Order(old.Anchors[i].Position, domain.End) < 0)
                        points.Add(new Point(old.Anchors[i], i));
                // The line ends where the bars end, whatever length it was drawn at.
                int end = FirstAt(old, domain.End);
                points.Add(end >= 0 ? new Point(old.Anchors[end], end) : new Point(new MeteredAnchor(domain.End, Before(old, domain.End)), -1));
            }
            return Stand(composition, channel, old, points, domain);
        }

        /// <summary>The same line with its range scale worked into its points, so that a tempo written is the tempo shown.</summary>
        private static PiecewiseCurve WithShownValuesSet(PiecewiseCurve line)
        {
            if (line.RangeScale == 0.0) return line;
            Tangent? Scaled(Tangent? t) => t is { } x ? x with { dY = x.dY * line.RangeGain } : null;
            return new PiecewiseCurve(line.Domain,
                line.Anchors.Select(a => a with { Y = line.ShownValue(a.Y), In = Scaled(a.In), Out = Scaled(a.Out) }),
                line.Segments) { Title = line.Title, TimeRuler = line.TimeRuler };
        }

        private static PiecewiseCurve Level(MeasureSpanEx domain, double y) =>
            new(domain, new[] { new MeteredAnchor(domain.Start, y), new MeteredAnchor(domain.End, y) },
                new[] { new SegmentDef(CurveSegmentKind.Linear, null) }) { Title = "Tempo" };

        /// <summary>A point of a line being made, and its place in the line it comes from (-1: a new one).</summary>
        private readonly record struct Point(MeteredAnchor Anchor, int OldIndex);

        /// <summary>
        /// Puts the line the points make in the old one's place: a point that changes nothing, on a
        /// level stretch, is left out; a stretch between two points that stood next to each other
        /// keeps its shape, any other is straight. False when the same line stands already.
        /// </summary>
        private static bool Stand(Composition composition, int channel, PiecewiseCurve old, List<Point> points, MeasureSpanEx domain)
        {
            // Two points at one place at one height are one.
            for (int i = points.Count - 2; i >= 0; i--)
                if (Order(points[i].Anchor.Position, points[i + 1].Anchor.Position) == 0
                    && Math.Abs(points[i].Anchor.Y - points[i + 1].Anchor.Y) < Same)
                    points.RemoveAt(points[i].OldIndex < 0 ? i : i + 1);

            // The first and last points of the old line mark its ends; they are not drawn points.
            bool Drawn(Point p) => p.OldIndex > 0 && p.OldIndex < old.Anchors.Count - 1;
            for (int i = points.Count - 2; i > 0; i--)
            {
                if (Drawn(points[i])) continue;
                double y = points[i].Anchor.Y;
                if (Math.Abs(points[i - 1].Anchor.Y - y) < Same && Math.Abs(points[i + 1].Anchor.Y - y) < Same
                    && Order(points[i - 1].Anchor.Position, points[i].Anchor.Position) < 0)
                    points.RemoveAt(i);
            }

            var segments = new List<SegmentDef>();
            for (int i = 0; i + 1 < points.Count; i++)
            {
                int a = points[i].OldIndex, b = points[i + 1].OldIndex;
                segments.Add(a >= 0 && b == a + 1 && a < old.Segments.Count
                    ? old.Segments[a]
                    : new SegmentDef(CurveSegmentKind.Linear, null));
            }

            bool same = Of(composition) is { } now
                && now.RangeScale == old.RangeScale
                && Order(now.Domain.End, domain.End) == 0
                && now.Anchors.Count == points.Count
                && now.Anchors.Zip(points, (x, p) => Order(x.Position, p.Anchor.Position) == 0 && Math.Abs(x.Y - p.Anchor.Y) < Same).All(ok => ok);
            if (same) return false;

            composition.SetFunctionCurve(channel, Composition.TempoCurveName,
                new PiecewiseCurve(domain, points.Select(p => p.Anchor), segments)
                {
                    Title = old.Title ?? "Tempo",
                    RangeScale = old.RangeScale,
                });
            return true;
        }

        // ------------------------------------------------------------------ the line following its bars

        /// <summary>The line as it stood over its bars, taken before the bars change.</summary>
        public sealed class StoodOver
        {
            internal int ChannelIndex { get; init; }
            internal PiecewiseCurve Line { get; init; } = null!;
            internal Dictionary<Measure, int> IndexOf { get; init; } = null!;

            /// <summary>Each point's time, in chronons from the piece's start.</summary>
            internal ulong[] Times { get; init; } = null!;

            /// <summary>Each bar line's set value after and before it (0-based bar; one more than there are bars).</summary>
            internal double[] After { get; init; } = null!;
            internal double[] Before { get; init; } = null!;
        }

        /// <summary>What <see cref="Follow"/> needs of the line before the bars change; null when the piece has no line.</summary>
        public static StoodOver? Take(Composition composition)
        {
            if (Channel(composition) is not int channel || Of(composition) is not { } line) return null;
            int n = composition.Measures.Count;
            var indexOf = new Dictionary<Measure, int>(ReferenceEqualityComparer.Instance);
            for (int i = 0; i < n; i++) indexOf[composition.Measures[i]] = i;
            return new StoodOver
            {
                ChannelIndex = channel,
                Line = line,
                IndexOf = indexOf,
                Times = line.Anchors.Select(a => StartPositionExHelpers.ToTicks(composition, a.Position)).ToArray(),
                After = Enumerable.Range(1, n + 1).Select(b => After(line, StartOf(b))).ToArray(),
                Before = Enumerable.Range(1, n + 1).Select(b => Before(line, StartOf(b))).ToArray(),
            };
        }

        /// <summary>
        /// Lays the line over the bars as they now stand: every bar that stood before keeps the
        /// tempos drawn over it, wherever it now is; a new bar holds the tempo the bar before it
        /// ends at (the first bar's, when it is the first). True when the line changed.
        /// </summary>
        public static bool Follow(Composition composition, StoodOver? stood)
        {
            if (stood == null) return false;
            var bars = composition.Measures;
            int n = bars.Count;
            if (n == 0) return false;
            var from = bars.Select(b => stood.IndexOf.TryGetValue(b, out int i) ? i : -1).ToArray();
            if (n == stood.IndexOf.Count && from.Select((f, i) => f == i).All(x => x)) return false;
            return Lay(composition, stood, from, newBarsHoldTheNext: false);
        }

        /// <summary>
        /// The line after a push (D494) put <paramref name="count"/> bars in before bar
        /// <paramref name="at"/>: the tempos from there on move with their bars, and the bars put in
        /// hold the tempo of the bar they stand before. True when the line changed.
        /// </summary>
        public static bool FollowPush(Composition composition, StoodOver? stood, int at, int count)
        {
            if (stood == null || composition.Measures.Count == 0) return false;
            var from = Enumerable.Range(0, composition.Measures.Count)
                .Select(k => k < at - 1 ? k : k < at - 1 + count ? -1 : k - count).ToArray();
            return Lay(composition, stood, from, newBarsHoldTheNext: true);
        }

        /// <summary>
        /// The line after bars <paramref name="first"/> to <paramref name="last"/> were re-barred
        /// (D494) into <paramref name="became"/> bars: what is drawn over them stays where it was in
        /// time, what is drawn after them moves with its bars. True when the line changed.
        /// </summary>
        public static bool FollowRebar(Composition composition, StoodOver? stood, int first, int last, int became)
        {
            int n = composition.Measures.Count;
            if (stood == null || n == 0) return false;
            var old = stood.Line;
            var (s, e) = (StartOf(first), StartOf(last + 1));
            int shift = became - (last - first + 1);
            StartPositionEx Moved(StartPositionEx p) => p with { MeasureNumber = p.MeasureNumber + shift };

            var points = new List<Point>();
            for (int i = 0; i < old.Anchors.Count; i++)
                if (Order(old.Anchors[i].Position, s) <= 0) points.Add(new Point(old.Anchors[i], i));
            // A slope across the edge of the re-barred bars keeps its tempo there.
            if (FirstAt(old, s) < 0) points.Add(new Point(new MeteredAnchor(s, stood.After[first - 1]), -1));
            for (int i = 0; i < old.Anchors.Count; i++)
                if (Order(old.Anchors[i].Position, s) > 0 && Order(old.Anchors[i].Position, e) < 0)
                    points.Add(new Point(old.Anchors[i] with { Position = StartPositionExHelpers.FromTicks(composition, stood.Times[i]) }, i));
            if (FirstAt(old, e) < 0) points.Add(new Point(new MeteredAnchor(Moved(e), stood.After[last]), -1));
            for (int i = 0; i < old.Anchors.Count; i++)
                if (Order(old.Anchors[i].Position, e) >= 0)
                    points.Add(new Point(old.Anchors[i] with { Position = Moved(old.Anchors[i].Position) }, i));
            return Stand(composition, stood.ChannelIndex, old, points, new MeasureSpanEx(StartOf(1), StartOf(n + 1)));
        }

        /// <summary>The line laid over the bars as they stand, bar k taking what was drawn over
        /// the old bar from[k] (both from 0; -1: a new bar).</summary>
        private static bool Lay(Composition composition, StoodOver stood, int[] from, bool newBarsHoldTheNext)
        {
            int n = from.Length;
            var old = stood.Line;
            var points = new List<Point>();
            for (int k = 0; k < n;)
            {
                int run = 1;
                if (from[k] < 0)
                {
                    while (k + run < n && from[k + run] < 0) run++;
                    double? next = k + run < n ? stood.After[from[k + run]] : null;
                    double? before = points.Count > 0 ? points[^1].Anchor.Y : null;
                    double y = (newBarsHoldTheNext ? next ?? before : before ?? next) ?? stood.After[0];
                    points.Add(new Point(new MeteredAnchor(StartOf(k + 1), y), -1));
                    points.Add(new Point(new MeteredAnchor(StartOf(k + run + 1), y), -1));
                }
                else
                {
                    int j = from[k];
                    while (k + run < n && from[k + run] == j + run) run++;
                    var (s, e) = (StartOf(j + 1), StartOf(j + run + 1));
                    int startPoint = LastAt(old, s), endPoint = FirstAt(old, e);
                    points.Add(startPoint >= 0
                        ? new Point(old.Anchors[startPoint] with { Position = StartOf(k + 1) }, startPoint)
                        : new Point(new MeteredAnchor(StartOf(k + 1), stood.After[j]), -1));
                    for (int i = 0; i < old.Anchors.Count; i++)
                    {
                        var p = old.Anchors[i].Position;
                        if (Order(p, s) <= 0 || Order(p, e) >= 0) continue;
                        points.Add(new Point(old.Anchors[i] with { Position = p with { MeasureNumber = p.MeasureNumber - j + k } }, i));
                    }
                    points.Add(endPoint >= 0
                        ? new Point(old.Anchors[endPoint] with { Position = StartOf(k + run + 1) }, endPoint)
                        : new Point(new MeteredAnchor(StartOf(k + run + 1), stood.Before[j + run]), -1));
                }
                k += run;
            }
            return Stand(composition, stood.ChannelIndex, old, points, new MeasureSpanEx(StartOf(1), StartOf(n + 1)));
        }

        private static int FirstAt(PiecewiseCurve line, StartPositionEx at)
        {
            for (int i = 0; i < line.Anchors.Count; i++) if (Order(line.Anchors[i].Position, at) == 0) return i;
            return -1;
        }

        private static int LastAt(PiecewiseCurve line, StartPositionEx at)
        {
            for (int i = line.Anchors.Count - 1; i >= 0; i--) if (Order(line.Anchors[i].Position, at) == 0) return i;
            return -1;
        }
    }
}
