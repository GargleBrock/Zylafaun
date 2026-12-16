using System;
using System.Collections.Generic;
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
/// D450 first amendment: an attribute applied to the timeline applies to the whole of the
/// level shown, and its function lane runs the full width of the timeline — from the first
/// block's left edge to the last block's right — with the members shown marked on its plot
/// by inert vertical lines. A finished gesture stores the curve on the attribute. The real
/// SketchView in an off-screen window.
/// </summary>
public class SketchAttributeLaneTests
{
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

    private static object? Call(object target, string method, params object?[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
            .Invoke(target, args);

    private static Composition ThreeSections()
    {
        var comp = new Composition { Title = "Lanes" };
        foreach (var label in new[] { "A", "B", "C" })
            comp.SketchForm.Members.Add(new FormSection { Kind = FormSectionKind.Custom, Label = label, RelativeWeight = 1.0 });
        return comp;
    }

    [Fact]
    public void AppliedAttribute_LaneRunsTheFullWidth_WithInertMemberMarkers_AndStoresGestures()
    {
        RunOnStaThread(() =>
        {
            var comp = ThreeSections();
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

                var prototype = new ZyAttribute { Name = "Swell", Atoms = { new Atom { Symbol = ZySymbol.Tempo } } };
                view.ApplyToShownLevel(prototype);
                Pump(12);

                // Applied to the whole composition, as a copy.
                var applied = Assert.Single(comp.SketchForm.TimelineAttributes);
                Assert.NotSame(prototype, applied);

                // D461: a plate under the timeline, and no lane until the asset is opened.
                var panel = (StackPanel)view.FindName("AttributeLanesPanel");
                Assert.Empty(panel.Children);
                var plates = (WrapPanel)view.FindName("ShownAssetButtons");
                Assert.Same(applied, ((FrameworkElement)Assert.Single(plates.Children)).Tag);
                Open(view, applied);
                var row = Assert.Single(panel.Children.OfType<Grid>());
                var lane = row.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<FunctionChannelLane>()).Single();
                var markers = row.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<Canvas>()).Single();
                var plotHost = (Grid)lane.Parent;

                // The strip's first and last blocks.
                var blocks = (System.Collections.IList)view.GetType()
                    .GetField("_layoutBlocks", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                Assert.Equal(3, blocks.Count);
                var first = (FrameworkElement)blocks[0]!.GetType().GetField("Item1")!.GetValue(blocks[0])!;
                var last = (FrameworkElement)blocks[2]!.GetType().GetField("Item1")!.GetValue(blocks[2])!;
                double left = first.TranslatePoint(new Point(0, 0), plotHost).X;
                double right = last.TranslatePoint(new Point(last.ActualWidth, 0), plotHost).X;

                double plotLeft = lane.TranslatePoint(new Point(1, 0), plotHost).X;
                Assert.InRange(plotLeft, left - 1.0, left + 1.0);
                Assert.InRange(lane.ActualWidth - 2, right - left - 1.0, right - left + 1.0);

                // Two inert markers, at a third and two thirds of the width.
                var lines = markers.Children.OfType<System.Windows.Shapes.Line>().OrderBy(l => l.X1).ToList();
                Assert.Equal(2, lines.Count);
                Assert.InRange(lines[0].X1, left + (right - left) / 3 - 1, left + (right - left) / 3 + 1);
                Assert.False(markers.IsHitTestVisible);

                // A finished gesture stores the curve on the applied attribute.
                var curve = (PiecewiseCurve)lane.Curve!;
                curve.InsertAnchor(TimeCurveLaneMapping.PositionAt(0.5), 0.9);
                Call(view, "StoreLaneCurve", LaneRows(view)[0]);
                Assert.NotNull(applied.TimeCurve);
                Assert.Equal(3, applied.TimeCurve!.Points.Count);
                Assert.Equal(0.5, applied.TimeCurve.Points[1].X, 3);
                Assert.Equal(0.9, applied.TimeCurve.Points[1].Y, 9);

                // Opened again (a second double-click) the lane goes; the asset stays.
                Open(view, applied);
                Assert.Empty(panel.Children);
                Assert.Single(comp.SketchForm.TimelineAttributes);
                Open(view, applied);
                Assert.Single(panel.Children);

                // Remove takes it off and its lane goes.
                Call(view, "RemoveAsset", comp.SketchForm.TimelineAttributes, applied);
                Pump();
                Assert.Empty(comp.SketchForm.TimelineAttributes);
                Assert.Empty(panel.Children);
                Assert.Empty(plates.Children);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>
    /// D456 fourth amendment: which atoms have lanes of their own. Only the atoms whose
    /// own time shape is a Curve, and only while the attribute's time shapes are on its
    /// atoms; an attribute with a curve of its own has the one lane it had before.
    /// </summary>
    [Fact]
    public void CurveAtoms_AreTheAtomsShapedCurve_WhileTheTimeShapesAreOnTheAtoms()
    {
        var own = new ZyAttribute
        {
            Name = "Own curve", TimeShape = BasicCurveShape.Curve,
            Atoms = { new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64Range", Value = "[60, 120]" } },
        };
        Assert.Empty(own.CurveAtoms);
        Assert.True(own.HasCurveLanes);

        var constantAtom = new ZyAttribute
        {
            Name = "Constant atom", TimeShape = BasicCurveShape.None,
            Atoms = { new Atom { Symbol = ZySymbol.Tempo, TimeShape = BasicCurveShape.Constant } },
        };
        Assert.Equal(TimeShapeTarget.Atoms, constantAtom.TimeShapeTarget);
        Assert.Empty(constantAtom.CurveAtoms);
        Assert.False(constantAtom.HasCurveLanes);

        var curveAtom = new ZyAttribute
        {
            Name = "Curve atom", TimeShape = BasicCurveShape.None,
            Atoms =
            {
                new Atom { Symbol = ZySymbol.TextureDensity },
                new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64Range", Value = "[60, 120]", TimeShape = BasicCurveShape.Curve },
            },
        };
        Assert.Same(curveAtom.Atoms[1], Assert.Single(curveAtom.CurveAtoms));
        Assert.False(curveAtom.HasCurve);
        Assert.True(curveAtom.HasCurveLanes);

        var none = new ZyAttribute
        {
            Name = "No shape", TimeShape = BasicCurveShape.None,
            Atoms = { new Atom { Symbol = ZySymbol.Tempo } },
        };
        Assert.Empty(none.CurveAtoms);
        Assert.False(none.HasCurveLanes);
    }

    /// <summary>
    /// D456 fourth amendment (his words 2026-12-01: "a function Lane should open up for
    /// the curve to be defined in"; "let's drop the endpoints altogether ... The user can
    /// set those in the function Lane, but let's retain the min/max"): an applied
    /// attribute whose time shapes are on its atoms opens one lane for each atom shaped
    /// Curve, headed by the attribute's name, the atom's symbol and its range; a finished
    /// gesture is stored on that atom alone, and the attribute keeps no shape of its own.
    /// With SKETCH_ATOM_LANES_PICTURE naming a PNG path, the view is written there.
    /// </summary>
    [Fact]
    public void AtomsShapedCurve_EachOpenALaneOfTheirOwn_AndAGestureIsStoredOnItsAtom()
    {
        RunOnStaThread(() =>
        {
            var comp = ThreeSections();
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
                    Name = "Slowing",
                    PrimarySymbol = ZySymbol.Tempo,
                    TimeShape = BasicCurveShape.None,
                    Atoms =
                    {
                        new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64Range", Value = "[60, 120]", TimeShape = BasicCurveShape.Curve },
                        new Atom { Symbol = ZySymbol.TextureDensity },
                        new Atom { Symbol = ZySymbol.TextureDensity, ValueType = "doubleRange", Value = "[0, 1]", TimeShape = BasicCurveShape.Curve },
                    },
                });
                Pump(12);
                var applied = Assert.Single(comp.SketchForm.TimelineAttributes);

                // One asset button, and no lane until the asset is opened (D461).
                var panel = (StackPanel)view.FindName("AttributeLanesPanel");
                var plates = (WrapPanel)view.FindName("ShownAssetButtons");
                Assert.Single(plates.Children);
                Assert.Empty(panel.Children);

                // Opened: one lane for each atom shaped Curve, in the atoms' order; the
                // atom with no time shape has none.
                Open(view, applied);
                Assert.Equal(2, panel.Children.Count);
                var rows = LaneRows(view);
                Assert.StartsWith("Slowing: Tempo [60, 120] — the whole of ", RowHeader(rows[0]!));
                Assert.StartsWith("Slowing: TextureDensity [0, 1] — the whole of ", RowHeader(rows[1]!));

                // A finished gesture on the second lane is stored on the second Curve atom.
                var lane = LaneOf(rows[1]!);
                ((PiecewiseCurve)lane.Curve!).InsertAnchor(TimeCurveLaneMapping.PositionAt(0.5), 0.9);
                Call(view, "StoreLaneCurve", rows[1]);
                Assert.Null(applied.Atoms[0].TimeCurve);
                Assert.Null(applied.Atoms[1].TimeCurve);
                var drawn = applied.Atoms[2].TimeCurve;
                Assert.NotNull(drawn);
                Assert.Equal(3, drawn!.Points.Count);
                Assert.Equal(0.5, drawn.Points[1].X, 3);
                Assert.Equal(0.9, drawn.Points[1].Y, 9);

                // The attribute keeps no time shape of its own.
                Assert.Null(applied.TimeCurve);
                Assert.Equal(BasicCurveShape.None, applied.TimeShape);
                Assert.Equal(TimeShapeTarget.Atoms, applied.TimeShapeTarget);

                if (Environment.GetEnvironmentVariable("SKETCH_ATOM_LANES_PICTURE") is { Length: > 0 } picture)
                {
                    lane.RenderContent();
                    Pump(12);
                    var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
                        (int)view.ActualWidth, (int)view.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    bitmap.Render(view);
                    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                    using var file = System.IO.File.Create(picture);
                    encoder.Save(file);
                }

                // A second double-click puts both lanes away; a third brings them back,
                // the second with the curve that was drawn.
                Open(view, applied);
                Assert.Empty(panel.Children);
                Open(view, applied);
                Assert.Equal(2, panel.Children.Count);
                var again = TimeCurveLaneMapping.FromLaneCurve(LaneOf(LaneRows(view)[1]!).Curve!);
                Assert.Equal(3, again.Points.Count);
                Assert.Equal(0.9, again.Points[1].Y, 9);

                // Remove takes the asset off, and both lanes go.
                Call(view, "RemoveAsset", comp.SketchForm.TimelineAttributes, applied);
                Pump();
                Assert.Empty(comp.SketchForm.TimelineAttributes);
                Assert.Empty(panel.Children);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>A lane row's function lane.</summary>
    private static FunctionChannelLane LaneOf(object row) =>
        (FunctionChannelLane)row.GetType().GetProperty("Lane")!.GetValue(row)!;

    [Fact]
    public void AttributeApplied_InAnOpenedSection_BelongsToThatSection()
    {
        RunOnStaThread(() =>
        {
            var comp = ThreeSections();
            var b = (FormSection)comp.SketchForm.Members[1];
            b.Subsections.Add(new FormSection { Label = "b1", RelativeWeight = 1.0 });
            b.Subsections.Add(new FormSection { Label = "b2", RelativeWeight = 1.0 });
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
                view.GetType().GetMethod("OpenContainer", BindingFlags.Instance | BindingFlags.NonPublic,
                    new[] { typeof(FormTimelineMember) })?.Invoke(view, new object[] { b });
                Pump(12);

                view.ApplyToShownLevel(new ZyAttribute { Name = "Inner", Atoms = { new Atom { Symbol = ZySymbol.Tempo } } });
                Pump();
                Assert.Single(b.TimelineAttributes);
                Assert.Empty(comp.SketchForm.TimelineAttributes);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>
    /// D461, his words 2026-11-07: "assets are not subdivisions ... They direct and
    /// constrain what is built in the division or section to which they are applied."
    /// An asset dropped on a section's block is applied to the whole of that section and
    /// adds no member; its plate stands on the block; opening it opens the section to fill
    /// the timeline with the asset's lane under it, the full width, the subsections marked
    /// by inert lines in line with their boundaries.
    /// </summary>
    [Fact]
    public void AssetOnABlock_AppliesToThatMember_AddsNoMember_AndOpensFullWidth()
    {
        RunOnStaThread(() =>
        {
            var comp = ThreeSections();
            var b = (FormSection)comp.SketchForm.Members[1];
            b.Subsections.Add(new FormSection { Label = "b1", RelativeWeight = 1.0 });
            b.Subsections.Add(new FormSection { Label = "b2", RelativeWeight = 1.0 });
            b.Subsections.Add(new FormSection { Label = "b3", RelativeWeight = 2.0 });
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
                Pump(12);

                // The block under a point on the strip is the member the asset goes on.
                var blocks = (System.Collections.IList)view.GetType()
                    .GetField("_layoutBlocks", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var blockB = (Border)blocks[1]!.GetType().GetField("Item1")!.GetValue(blocks[1])!;
                double middleOfB = Canvas.GetLeft(blockB) + blockB.Width / 2;
                var hit = (Border?)Call(view, "BlockAtCanvasX", middleOfB);
                Assert.Same(b, hit!.Tag);

                view.ApplyAssetToMember(b, new ZyAttribute { Name = "Swell", Atoms = { new Atom { Symbol = ZySymbol.Tempo } } });
                Pump(12);

                // Applied to the whole of B; nothing added to the form anywhere.
                var asset = Assert.Single(b.TimelineAttributes);
                Assert.Equal(3, comp.SketchForm.Members.Count);
                Assert.Equal(3, b.Subsections.Count);
                Assert.Empty(comp.SketchForm.TimelineAttributes);

                // Its plate stands on B's block; no lane is open.
                blockB = (Border)blocks[1]!.GetType().GetField("Item1")!.GetValue(blocks[1])!;
                Assert.Contains(Descendants(blockB).OfType<Border>(), e => ReferenceEquals(e.Tag, asset));
                var panel = (StackPanel)view.FindName("AttributeLanesPanel");
                Assert.Empty(panel.Children);

                // Opening it from the block opens B to fill the timeline, its lane open.
                Call(view, "OpenAssetOfMember", b, asset);
                Pump(12);
                Assert.Equal(3, blocks.Count); // b1, b2, b3 now on the strip
                var rows = LaneRows(view);
                Assert.Equal(1, rows.Count);
                Assert.Equal("Swell — the whole of section B", RowHeader(rows[0]!));

                var row = Assert.Single(panel.Children.OfType<Grid>());
                var lane = row.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<FunctionChannelLane>()).Single();
                var markers = row.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<Canvas>()).Single();
                var plotHost = (Grid)lane.Parent;
                var first = (FrameworkElement)blocks[0]!.GetType().GetField("Item1")!.GetValue(blocks[0])!;
                var second = (FrameworkElement)blocks[1]!.GetType().GetField("Item1")!.GetValue(blocks[1])!;
                var last = (FrameworkElement)blocks[2]!.GetType().GetField("Item1")!.GetValue(blocks[2])!;
                double left = first.TranslatePoint(new Point(0, 0), plotHost).X;
                double right = last.TranslatePoint(new Point(last.ActualWidth, 0), plotHost).X;
                Assert.InRange(lane.ActualWidth - 2, right - left - 1.0, right - left + 1.0);

                // b1, b2, b3 weigh 1:1:2 — two lines, near a quarter and a half, each
                // exactly where the blocks meet (D461 first amendment).
                var lines = markers.Children.OfType<System.Windows.Shapes.Line>().OrderBy(l => l.X1).ToList();
                Assert.Equal(2, lines.Count);
                Assert.InRange(lines[0].X1, left + (right - left) / 4 - 4, left + (right - left) / 4 + 4);
                Assert.InRange(lines[1].X1, left + (right - left) / 2 - 4, left + (right - left) / 2 + 4);
                Assert.False(markers.IsHitTestVisible);
                AssertLinesAtBlockJoins(blocks, plotHost, lines);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>
    /// D464 first amendment, his words 2026-11-07: "I want the undivided representation of
    /// the composition to be the root level." Every composition is bound resting on its own
    /// single block, one with members as well as an empty one; its members are seen by
    /// opening it (D438).
    /// </summary>
    [Fact]
    public void ABoundSketch_RestsOnTheUndividedComposition_WithMembersOrWithout()
    {
        RunOnStaThread(() =>
        {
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
                var blocks = (System.Collections.IList)view.GetType()
                    .GetField("_layoutBlocks", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var atComposition = view.GetType().GetField("_atComposition", BindingFlags.Instance | BindingFlags.NonPublic)!;

                view.SetComposition(ThreeSections());
                Pump(12);
                Assert.True((bool)atComposition.GetValue(view)!);
                Assert.Empty(blocks);
                Assert.NotNull(view.GetType().GetField("_compositionBlockElement",
                    BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view));

                // Opened, the members stand across the strip.
                Call(view, "OpenComposition");
                Pump(12);
                Assert.False((bool)atComposition.GetValue(view)!);
                Assert.Equal(3, blocks.Count);

                view.SetComposition(new Composition { Title = "Empty" });
                Pump(12);
                Assert.True((bool)atComposition.GetValue(view)!);
                Assert.Empty(blocks);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>Each marker line stands in the middle of the gap where two blocks meet.</summary>
    private static void AssertLinesAtBlockJoins(System.Collections.IList blocks, FrameworkElement plotHost,
        List<System.Windows.Shapes.Line> lines)
    {
        Assert.Equal(blocks.Count - 1, lines.Count);
        for (int i = 0; i < lines.Count; i++)
        {
            var a = (FrameworkElement)blocks[i]!.GetType().GetField("Item1")!.GetValue(blocks[i])!;
            var b = (FrameworkElement)blocks[i + 1]!.GetType().GetField("Item1")!.GetValue(blocks[i + 1])!;
            double join = (a.TranslatePoint(new Point(a.ActualWidth, 0), plotHost).X
                           + b.TranslatePoint(new Point(0, 0), plotHost).X) / 2;
            Assert.InRange(lines[i].X1, join - 0.5, join + 0.5);
        }
    }

    /// <summary>
    /// D461 first amendment, his report 2026-11-07 on a Sonata (Introduction 5.7%, Coda
    /// 6.9%): "the vertical lines in the function Lane that are supposed to be aligned with
    /// the segmentations ... are all off except one towards the center." A short member is
    /// held open at its minimum width, so the blocks are not in proportion to time. Every
    /// line must stand where the blocks meet, and the curve's scale is bent to match: the
    /// time of each boundary is drawn on its line, and a reading back gives that time.
    /// </summary>
    [Fact]
    public void ShortMembersHeldOpen_LinesStandWhereTheBlocksMeet_AndTheCurveFollows()
    {
        RunOnStaThread(() =>
        {
            var comp = new Composition { Title = "Sonata" };
            foreach (var (label, weight) in new[] { ("Intro", 0.06), ("Expo", 0.36), ("Dev", 0.18), ("Recap", 0.33), ("Coda", 0.07) })
                comp.SketchForm.Members.Add(new FormSection { Kind = FormSectionKind.Custom, Label = label, RelativeWeight = weight });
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
                Pump(12);
                view.ApplyToShownLevel(new ZyAttribute { Name = "Texture", Atoms = { new Atom { Symbol = ZySymbol.TextureDensity } } });
                Pump();
                Open(view, Assert.Single(comp.SketchForm.TimelineAttributes));

                var panel = (StackPanel)view.FindName("AttributeLanesPanel");
                var row = Assert.Single(panel.Children.OfType<Grid>());
                var lane = row.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<FunctionChannelLane>()).Single();
                var markers = row.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<Canvas>()).Single();
                var plotHost = (Grid)lane.Parent;
                var blocks = (System.Collections.IList)view.GetType()
                    .GetField("_layoutBlocks", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                Assert.Equal(5, blocks.Count);
                var first = (FrameworkElement)blocks[0]!.GetType().GetField("Item1")!.GetValue(blocks[0])!;
                var last = (FrameworkElement)blocks[4]!.GetType().GetField("Item1")!.GetValue(blocks[4])!;
                double left = first.TranslatePoint(new Point(0, 0), plotHost).X;
                double right = last.TranslatePoint(new Point(last.ActualWidth, 0), plotHost).X;

                // The Introduction is held open wider than its 6% (the premise of his report).
                Assert.True(first.ActualWidth > 0.06 * (right - left) + 10,
                    $"Intro block {first.ActualWidth:0} px of {right - left:0}");

                var lines = markers.Children.OfType<System.Windows.Shapes.Line>().OrderBy(l => l.X1).ToList();
                AssertLinesAtBlockJoins(blocks, plotHost, lines);

                // The curve's scale is bent to match: each boundary's time is drawn on its
                // line, and the pixel of the line reads back as that time.
                var toPixels = typeof(FunctionChannelLane).GetMethod("QuartersToPixels", BindingFlags.Instance | BindingFlags.NonPublic)!;
                var toQuarters = typeof(FunctionChannelLane).GetMethod("PixelsToQuarters", BindingFlags.Instance | BindingFlags.NonPublic)!;
                double total = TimeCurveLaneMapping.TotalQuarters;
                double running = 0, sum = 0.06 + 0.36 + 0.18 + 0.33 + 0.07;
                var weights = new[] { 0.06, 0.36, 0.18, 0.33 };
                for (int i = 0; i < 4; i++)
                {
                    running += weights[i];
                    double q = running / sum * total;
                    double x = left + (double)toPixels.Invoke(lane, new object[] { q })!;
                    Assert.InRange(x, lines[i].X1 - 0.5, lines[i].X1 + 0.5);
                    double back = (double)toQuarters.Invoke(lane, new object[] { lines[i].X1 - left })!;
                    Assert.InRange(back, q - 0.01, q + 0.01);
                }
            }
            finally { window.Close(); }
        });
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var d in Descendants(child)) yield return d;
        }
    }

    /// <summary>Opens (or closes) an asset of the level shown, as a double-click on its
    /// plate does (D461).</summary>
    private static void Open(SketchView view, ZyAttribute asset)
    {
        Call(view, "ToggleAssetLane", asset, "");
        Pump(12);
    }

    /// <summary>The view's lane rows, in the order they stand under the timeline.</summary>
    private static System.Collections.IList LaneRows(SketchView view) =>
        (System.Collections.IList)view.GetType()
            .GetField("_attributeLaneRows", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;

    private static string RowHeader(object row)
    {
        var grid = (Grid)row.GetType().GetProperty("Row")!.GetValue(row)!;
        return grid.Children.OfType<DockPanel>().Single().Children.OfType<TextBlock>().Single().Text;
    }

    /// <summary>
    /// D451: inside an opened member, an enclosing level's attribute shows the stretch of
    /// its curve that falls in the member, widened to the full width, the member's own
    /// members marked; a gesture there is spliced into the enclosing curve over that stretch;
    /// the member's own lanes stand above the enclosing levels'.
    /// </summary>
    [Fact]
    public void OpenedMember_ShowsTheStretchOfTheEnclosingCurve_AndAGestureSplicesIntoIt()
    {
        RunOnStaThread(() =>
        {
            var comp = ThreeSections();
            var b = (FormSection)comp.SketchForm.Members[1];
            b.Subsections.Add(new FormSection { Label = "b1", RelativeWeight = 1.0 });
            b.Subsections.Add(new FormSection { Label = "b2", RelativeWeight = 1.0 });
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

                // Applied to the whole composition, with a drawn shape: anchors at the
                // section boundaries.
                view.ApplyToShownLevel(new ZyAttribute { Name = "Swell", Atoms = { new Atom { Symbol = ZySymbol.Tempo } } });
                Pump();
                var applied = Assert.Single(comp.SketchForm.TimelineAttributes);
                applied.TimeCurve = new TimeCurve
                {
                    Points =
                    {
                        new TimeCurvePoint { X = 0, Y = 0.2 },
                        new TimeCurvePoint { X = 1.0 / 3.0, Y = 0.8 },
                        new TimeCurvePoint { X = 2.0 / 3.0, Y = 0.4 },
                        new TimeCurvePoint { X = 1, Y = 0.6 },
                    },
                };
                Open(view, applied);

                view.GetType().GetMethod("OpenContainer", BindingFlags.Instance | BindingFlags.NonPublic,
                    new[] { typeof(FormTimelineMember) })?.Invoke(view, new object[] { b });
                Pump(12);

                // One lane: the composition's attribute over B's stretch, named so.
                var rows = LaneRows(view);
                Assert.Equal(1, rows.Count);
                Assert.Contains("the whole of the composition Lanes, its stretch over section B", RowHeader(rows[0]!));

                var panel = (StackPanel)view.FindName("AttributeLanesPanel");
                var row = Assert.Single(panel.Children.OfType<Grid>());
                var lane = row.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<FunctionChannelLane>()).Single();
                var markers = row.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<Canvas>()).Single();
                var plotHost = (Grid)lane.Parent;

                // The stretch: the curve's heights at B's ends, and nothing between.
                var curve = (PiecewiseCurve)lane.Curve!;
                Assert.Equal(2, curve.Anchors.Count);
                Assert.Equal(0.8, curve.Anchors[0].Y, 6);
                Assert.Equal(0.4, curve.Anchors[1].Y, 6);

                // Full width, with B's own sectioning marked: one line at its middle.
                var blocks = (System.Collections.IList)view.GetType()
                    .GetField("_layoutBlocks", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                Assert.Equal(2, blocks.Count);
                var first = (FrameworkElement)blocks[0]!.GetType().GetField("Item1")!.GetValue(blocks[0])!;
                var last = (FrameworkElement)blocks[1]!.GetType().GetField("Item1")!.GetValue(blocks[1])!;
                double left = first.TranslatePoint(new Point(0, 0), plotHost).X;
                double right = last.TranslatePoint(new Point(last.ActualWidth, 0), plotHost).X;
                Assert.InRange(lane.ActualWidth - 2, right - left - 1.0, right - left + 1.0);
                var line = Assert.Single(markers.Children.OfType<System.Windows.Shapes.Line>());
                Assert.InRange(line.X1, left + (right - left) / 2 - 1, left + (right - left) / 2 + 1);

                // A gesture on the stretch is spliced into the composition's curve: the
                // anchors outside B stay, the new one lands at B's middle.
                curve.InsertAnchor(TimeCurveLaneMapping.PositionAt(0.5), 0.9);
                Call(view, "StoreLaneCurve", rows[0]);
                var points = applied.TimeCurve!.Points;
                Assert.Equal(5, points.Count);
                Assert.Equal(new[] { 0.2, 0.8, 0.9, 0.4, 0.6 }, points.Select(p => System.Math.Round(p.Y, 6)));
                Assert.Equal(0.5, points[2].X, 6);
                Assert.Equal(1.0 / 3.0, points[1].X, 9);
                Assert.Equal(2.0 / 3.0, points[3].X, 9);
                Assert.True(applied.TimeCurve.IsValid);

                // B's own attribute stands above the composition's stretch.
                view.ApplyToShownLevel(new ZyAttribute { Name = "Inner", Atoms = { new Atom { Symbol = ZySymbol.Tempo } } });
                Pump(12);
                Open(view, Assert.Single(b.TimelineAttributes));
                rows = LaneRows(view);
                Assert.Equal(2, rows.Count);
                Assert.Equal("Inner — the whole of section B", RowHeader(rows[0]!));
                Assert.Contains("Swell — the whole of the composition Lanes, its stretch", RowHeader(rows[1]!));

                // Closing back to the composition: its own lane over the whole, no stretch.
                Call(view, "CloseOpenedContainer");
                Pump(12);
                rows = LaneRows(view);
                Assert.Equal(1, rows.Count);
                Assert.Equal("Swell — the whole of the composition Lanes", RowHeader(rows[0]!));
            }
            finally { window.Close(); }
        });
    }
}
