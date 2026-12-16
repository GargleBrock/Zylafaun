using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Models.Sketch;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D472 (his words 2026-11-08): a Shift+click on a control point in a function lane sends it
/// sideways to the nearest unit division line, from the left or from the right, so that two
/// points can stand at one time and the curve jumps there. The models keep such a pair as
/// the two sides of a jump; the lane is the real one, in an off-screen window, on the
/// sketch's stand-in piece of 64 quarters.
/// </summary>
public class FunctionLaneJumpTests
{
    // ── The sketch's drawn shape ──

    private static TimeCurve Shape(params (double X, double Y)[] points) => new()
    {
        Points = points.Select(p => new TimeCurvePoint { X = p.X, Y = p.Y }).ToList(),
    };

    [Fact]
    public void A_pair_inside_is_a_readable_jump_but_three_at_one_place_or_a_pair_at_an_end_is_not()
    {
        Assert.True(Shape((0, 0.2), (0.5, 0.2), (0.5, 0.8), (1, 0.8)).IsValid);
        Assert.False(Shape((0, 0.2), (0.5, 0.2), (0.5, 0.5), (0.5, 0.8), (1, 0.8)).IsValid);
        Assert.False(Shape((0, 0.2), (0, 0.8), (1, 0.8)).IsValid);
        Assert.False(Shape((0, 0.2), (1, 0.2), (1, 0.8)).IsValid);
        Assert.False(Shape((0, 0.2), (0.6, 0.2), (0.5, 0.8), (1, 0.8)).IsValid);
    }

    [Fact]
    public void At_a_jump_the_height_is_the_one_after_it()
    {
        var shape = Shape((0, 0.2), (0.5, 0.2), (0.5, 0.8), (1, 0.8));
        Assert.Equal(0.8, shape.LinearValueAt(0.5), 9);
        Assert.Equal(0.2, shape.LinearValueAt(0.4999), 9);

        var lane = TimeCurveLaneMapping.ToLaneCurve(shape);
        Assert.Equal(0.8, lane.Evaluate(TimeCurveLaneMapping.PositionAt(0.5)), 9);
        Assert.Equal(0.2, lane.Evaluate(TimeCurveLaneMapping.PositionAt(0.49)), 9);
    }

    [Fact]
    public void Read_back_from_the_lane_a_pair_is_kept_as_a_jump()
    {
        var shape = Shape((0, 0.2), (0.5, 0.2), (0.5, 0.8), (1, 0.8));
        var back = TimeCurveLaneMapping.FromLaneCurve(TimeCurveLaneMapping.ToLaneCurve(shape));
        Assert.True(back.IsValid);
        Assert.Equal(4, back.Points.Count);
        Assert.Equal(back.Points[1].X, back.Points[2].X);
        Assert.Equal(new[] { 0.2, 0.8 }, new[] { back.Points[1].Y, back.Points[2].Y });
    }

    [Fact]
    public void A_curved_stretch_beside_a_jump_is_not_bent_by_the_other_side()
    {
        var shape = Shape((0, 0.2), (0.5, 0.2), (0.5, 0.8), (1, 0.8));
        foreach (var p in shape.Points) p.CurvedToNext = true;
        var lane = TimeCurveLaneMapping.ToLaneCurve(shape);
        Assert.Equal(0.2, lane.Evaluate(TimeCurveLaneMapping.PositionAt(0.4)), 6);
        Assert.Equal(0.8, lane.Evaluate(TimeCurveLaneMapping.PositionAt(0.6)), 6);
    }

    [Fact]
    public void A_member_ending_at_a_jump_ends_before_it_and_the_next_starts_after_it()
    {
        // The jump stands on the boundary a third of the way, at its grid place.
        double j = TimeCurveLaneMapping.PlaceOf(TimeCurveLaneMapping.PositionAt(1.0 / 3));
        var shape = Shape((0, 0.5), (j, 0.2), (j, 0.8), (1, 0.5));

        var first = TimeCurveLaneMapping.StretchOf(shape, 0, 1.0 / 3);
        Assert.True(first.IsValid);
        Assert.Equal(0.2, first.Points[^1].Y, 9);
        Assert.Equal(2, first.Points.Count);

        var second = TimeCurveLaneMapping.StretchOf(shape, 1.0 / 3, 1);
        Assert.True(second.IsValid);
        Assert.Equal(0.8, second.Points[0].Y, 9);
        Assert.Equal(2, second.Points.Count);
    }

    [Fact]
    public void A_stretch_drawn_inside_a_member_keeps_the_jump_on_its_edge()
    {
        double j = TimeCurveLaneMapping.PlaceOf(TimeCurveLaneMapping.PositionAt(1.0 / 3));
        var shape = Shape((0, 0.5), (j, 0.2), (j, 0.8), (1, 0.5));

        // The second member's stretch, raised at its start and given a point inside.
        var drawn = Shape((0, 0.9), (0.5, 0.6), (1, 0.5));
        var spliced = TimeCurveLaneMapping.Spliced(shape, 1.0 / 3, 1, drawn);
        Assert.True(spliced.IsValid);
        Assert.True(spliced.TryFindJump(1.0 / 3, TimeCurveLaneMapping.Tolerance, out int at));
        Assert.Equal(0.2, spliced.Points[at].Y, 9);       // the first member's side, as it was
        Assert.Equal(0.9, spliced.Points[at + 1].Y, 9);   // the drawn side

        // The first member's stretch, drawn: the second member's side stays.
        var spliced2 = TimeCurveLaneMapping.Spliced(shape, 0, 1.0 / 3, Shape((0, 0.5), (1, 0.1)));
        Assert.True(spliced2.IsValid);
        Assert.True(spliced2.TryFindJump(1.0 / 3, TimeCurveLaneMapping.Tolerance, out int at2));
        Assert.Equal(0.1, spliced2.Points[at2].Y, 9);
        Assert.Equal(0.8, spliced2.Points[at2 + 1].Y, 9);
    }

    // ── The lane ──

    private static void EnsureApplicationResources()
    {
        if (Application.Current != null) return;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
    }

    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static void Pump(int rounds = 8)
    {
        for (int i = 0; i < rounds; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    /// <summary>A lane on the sketch's stand-in piece, in an off-screen window, running
    /// <paramref name="body"/> with it.</summary>
    private static void WithLane(TimeCurve shape, double[] lines, Action<FunctionChannelLane, PiecewiseCurve> body)
    {
        RunOnStaThread(() =>
        {
            var lane = new FunctionChannelLane { RecordsUndo = false, ShowMeasureLines = false, PixelsPerUnit = 10 };
            lane.Composition = new Composition(surfaceChannelCount: 0, initialMeasureCount: TimeCurveLaneMapping.Measures);
            var curve = TimeCurveLaneMapping.ToLaneCurve(shape);
            lane.Curve = curve;
            lane.DivisionLines = lines;
            lane.IsOpen = true;
            var window = new Window
            {
                Content = lane,
                Left = -20000, Top = -20000, Width = 900, Height = 200,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                Pump();
                body(lane, curve);
            }
            finally { window.Close(); }
        });
    }

    private static double Quarters(PiecewiseCurve curve, int i) =>
        TimeCurveLaneMapping.PlaceOf(curve.Anchors[i].Position) * TimeCurveLaneMapping.TotalQuarters;

    [Fact]
    public void ShiftClick_sends_points_from_the_left_and_the_right_onto_one_line_and_the_line_jumps()
    {
        // Points at 28 and 36 quarters either side of a line at 32.
        WithLane(Shape((0, 0.5), (28.0 / 64, 0.2), (36.0 / 64, 0.8), (1, 0.5)), new[] { 32.0 }, (lane, curve) =>
        {
            Assert.True(lane.SnapAnchorToDivisionLine(curve, 1));
            Assert.Equal(32.0, Quarters(curve, 1), 9);
            Assert.Equal(0.2, curve.Anchors[1].Y, 9);   // sideways only

            Assert.True(lane.SnapAnchorToDivisionLine(curve, 2));
            Assert.Equal(0, PositionComparer.Compare(curve.Anchors[1].Position, curve.Anchors[2].Position));
            Assert.Equal(0.8, curve.Anchors[2].Y, 9);

            var at = TimeCurveLaneMapping.PositionAt(0.5);
            Assert.Equal(0.8, curve.Evaluate(at), 9);
            var stored = TimeCurveLaneMapping.FromLaneCurve(curve);
            Assert.True(stored.IsValid);
            Assert.True(stored.TryFindJump(0.5, TimeCurveLaneMapping.Tolerance, out _));
        });
    }

    [Fact]
    public void A_third_point_cannot_join_a_jump_and_the_ends_keep_their_time()
    {
        WithLane(Shape((0, 0.5), (0.5, 0.2), (0.5, 0.8), (40.0 / 64, 0.6), (1, 0.5)), new[] { 32.0 }, (lane, curve) =>
        {
            Assert.False(lane.SnapAnchorToDivisionLine(curve, 3));
            Assert.Equal(40.0, Quarters(curve, 3), 9);
            Assert.False(lane.SnapAnchorToDivisionLine(curve, 0));
            Assert.False(lane.SnapAnchorToDivisionLine(curve, 4));
        });
    }

    [Fact]
    public void A_line_beyond_a_neighbour_is_not_reached()
    {
        WithLane(Shape((0, 0.5), (10.0 / 64, 0.2), (20.0 / 64, 0.8), (1, 0.5)), new[] { 32.0 }, (lane, curve) =>
        {
            Assert.False(lane.SnapAnchorToDivisionLine(curve, 1));
            Assert.Equal(10.0, Quarters(curve, 1), 9);
        });
    }

    [Fact]
    public void Of_two_lines_the_nearer_is_taken()
    {
        WithLane(Shape((0, 0.5), (30.0 / 64, 0.2), (1, 0.5)), new[] { 16.0, 32.0, 48.0 }, (lane, curve) =>
        {
            Assert.True(lane.SnapAnchorToDivisionLine(curve, 1));
            Assert.Equal(32.0, Quarters(curve, 1), 9);
        });
    }

    // ── In the sketch ──

    private static object? Call(object target, string method, params object?[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
            .Invoke(target, args);

    [Fact]
    public void In_the_sketch_the_marker_lines_are_the_division_lines_and_the_jump_is_stored()
    {
        RunOnStaThread(() =>
        {
            var comp = new Composition { Title = "Jumps" };
            foreach (var label in new[] { "A", "B", "C" })
                comp.SketchForm.Members.Add(new FormSection { Kind = FormSectionKind.Custom, Label = label, RelativeWeight = 1.0 });
            var view = new SketchView();
            var window = new Window
            {
                Content = view,
                Left = -20000, Top = -20000, Width = 1400, Height = 900,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                view.SetComposition(comp);
                Pump();
                Call(view, "OpenComposition");
                Pump();
                view.ApplyToShownLevel(new ZyAttribute
                {
                    Name = "Swell",
                    TimeShape = BasicCurveShape.Curve,
                    TimeCurve = Shape((0, 0.5), (0.30, 0.2), (0.37, 0.8), (1, 0.5)),
                    Atoms = { new Atom { Symbol = ZySymbol.Tempo } },
                });
                Pump(12);
                var applied = Assert.Single(comp.SketchForm.TimelineAttributes);
                Call(view, "ToggleAssetLane", applied, "");
                Pump(12);

                var panel = (StackPanel)view.FindName("AttributeLanesPanel");
                var row = Assert.Single(panel.Children.OfType<Grid>());
                var lane = row.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<FunctionChannelLane>()).Single();
                var curve = (PiecewiseCurve)lane.Curve!;

                // The lines where the three sections meet, a third and two thirds of the way.
                Assert.NotNull(lane.DivisionLines);
                Assert.Equal(new[] { 64.0 / 3, 128.0 / 3 }, lane.DivisionLines!.Select(q => Math.Round(q, 9)).Select(q => q).ToArray(),
                    new Tolerant());

                Assert.True(lane.SnapAnchorToDivisionLine(curve, 1));
                Assert.True(lane.SnapAnchorToDivisionLine(curve, 2));
                Pump();

                var stored = applied.TimeCurve!;
                Assert.True(stored.IsValid);
                Assert.True(stored.TryFindJump(1.0 / 3, TimeCurveLaneMapping.Tolerance, out int at));
                Assert.Equal(0.2, stored.Points[at].Y, 9);
                Assert.Equal(0.8, stored.Points[at + 1].Y, 9);
            }
            finally { window.Close(); }
        });
    }

    private sealed class Tolerant : System.Collections.Generic.IEqualityComparer<double>
    {
        public bool Equals(double a, double b) => Math.Abs(a - b) < 1e-6;
        public int GetHashCode(double d) => 0;
    }
}
