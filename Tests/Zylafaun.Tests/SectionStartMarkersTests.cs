using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// D551 (his order 2026-11-26): "The score's semantic markers need to include these section and
/// subsection divisions as context marking events ... Add that to the channel data and make this
/// a context marker event." A <see cref="ZySectionStart"/> stands in the root channel at the first
/// bar of every leaf of the sketch, carrying the members in force from there; it is derived, kept
/// in step by <see cref="SectionStartMarkers.Refresh"/>, and never written to the file.
/// </summary>
public class SectionStartMarkersTests
{
    /// <summary>
    /// Exposition (a division) holding First theme (with subsections a and b) and Second theme,
    /// then Coda at the top level; six bars: a a b Second Second Coda.
    /// </summary>
    private static (Composition Comp, FormDivision Exposition, FormSection First, FormSection A,
        FormSection B, FormSection Second, FormSection Coda) Example()
    {
        var a = new FormSection { Label = "a" };
        var b = new FormSection { Label = "b" };
        var first = new FormSection { Label = "First theme", Subsections = { a, b } };
        var second = new FormSection { Label = "Second theme" };
        var exposition = new FormDivision { Label = "Exposition", Sections = { first, second } };
        var coda = new FormSection { Label = "Coda" };
        var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 6) { Title = "Opus 7" };
        comp.SketchForm.Members.Add(exposition);
        comp.SketchForm.Members.Add(coda);
        string[] leaves = { a.Id, a.Id, b.Id, second.Id, second.Id, coda.Id };
        for (int i = 0; i < leaves.Length; i++) comp.Measures[i].SketchLeafId = leaves[i];
        return (comp, exposition, first, a, b, second, coda);
    }

    [Fact]
    public void A_section_start_stands_at_the_first_bar_of_every_leaf_in_the_root_channel()
    {
        var (comp, _, _, a, b, second, coda) = Example();
        Assert.True(SectionStartMarkers.Refresh(comp));

        var starts = SectionStartMarkers.Present(comp);
        Assert.Equal(4, starts.Count);
        var root = comp.GetFoundationChannel()!;
        Assert.All(starts, s => Assert.Equal(root.ChannelIndex, s.Channel));

        // Bars 1, 3, 4 and 6, each at its bar's start.
        Assert.Equal(new[] { 0, 2, 3, 5 }.Select(i => comp.Measures[i].StartTime), SectionStartMarkers.Times(comp));
        Assert.Equal(new[] { a.Id, b.Id, second.Id, coda.Id }, starts.Select(s => s.LeafId));

        // The members in force from there, and how many begin there.
        Assert.Equal("Exposition › First theme › a", starts[0].PathText);
        Assert.Equal(new[] { "division", "section", "subsection" }, starts[0].PathKinds);
        Assert.Equal(3, starts[0].Begins);
        Assert.Equal("Exposition › First theme › b", starts[1].PathText);
        Assert.Equal(1, starts[1].Begins);
        Assert.Equal("Exposition › Second theme", starts[2].PathText);
        Assert.Equal(new[] { "division", "section" }, starts[2].PathKinds);
        Assert.Equal(1, starts[2].Begins);
        Assert.Equal("Coda", starts[3].PathText);
        Assert.Equal(new[] { "section" }, starts[3].PathKinds);
        Assert.Equal(1, starts[3].Begins);

        // A meta context marker: sky blue in the marker lane, derived, a point marker.
        Assert.All(starts, s =>
        {
            Assert.IsAssignableFrom<PointMarker>(s);
            Assert.Equal(ScoreColor.MetaSkyBlue, s.Visibility!.Color);
            Assert.Same(ReadingRole.Meta, s.Role);
            Assert.Equal(ChronOrigin.Derived, s.Origin);
            Assert.Equal(ChannelEventMidi.SectionStart, s.EventType);
        });
    }

    [Fact]
    public void Refresh_leaves_standing_markers_alone_and_follows_names_and_bars()
    {
        var (comp, _, _, a, b, second, _) = Example();
        SectionStartMarkers.Refresh(comp);
        var before = SectionStartMarkers.Present(comp);

        // Nothing changed: nothing is touched.
        Assert.False(SectionStartMarkers.Refresh(comp));
        Assert.Equal(before, SectionStartMarkers.Present(comp));

        // A name changed: the markers carry the new name.
        b.Label = "b′";
        Assert.True(SectionStartMarkers.Refresh(comp));
        Assert.Equal("Exposition › First theme › b′", SectionStartMarkers.Present(comp)[1].PathText);

        // Bar 3 given to a: b holds no bar, so it starts nowhere; Second theme still at bar 4.
        comp.Measures[2].SketchLeafId = a.Id;
        Assert.True(SectionStartMarkers.Refresh(comp));
        Assert.Equal(new[] { 0, 3, 5 }.Select(i => comp.Measures[i].StartTime), SectionStartMarkers.Times(comp));

        // A bar naming no leaf belongs to the leaf before it: no start there.
        comp.Measures[4].SketchLeafId = null;
        Assert.False(SectionStartMarkers.Refresh(comp));
        Assert.Equal(second.Id, SectionStartMarkers.Present(comp)[1].LeafId);
    }

    [Fact]
    public void An_undivided_composition_has_none_and_an_emptied_sketch_loses_them()
    {
        var plain = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4) { Title = "Plain" };
        Assert.False(SectionStartMarkers.Refresh(plain));
        Assert.Empty(SectionStartMarkers.Present(plain));

        var (comp, _, _, _, _, _, _) = Example();
        SectionStartMarkers.Refresh(comp);
        Assert.NotEmpty(SectionStartMarkers.Present(comp));
        comp.SketchForm.Members.Clear();
        foreach (var bar in comp.Measures) bar.SketchLeafId = null;
        Assert.True(SectionStartMarkers.Refresh(comp));
        Assert.Empty(SectionStartMarkers.Present(comp));
    }

    [Fact]
    public void Section_starts_do_not_mark_the_composition_changed_and_are_never_written()
    {
        var (comp, _, _, _, _, _, _) = Example();
        comp.MarkSaved();
        Assert.False(comp.HasUnsavedChanges);
        Assert.True(SectionStartMarkers.Refresh(comp));
        Assert.False(comp.HasUnsavedChanges);

        // Not written, even with the switch that stores derived tags on.
        var root = comp.GetFoundationChannel()!;
        var rootBar = comp.Measures[0].GetChannelBar(root.ChannelIndex)!;
        Assert.Contains(rootBar.Events, e => e is ZySectionStart);
        var dto = CompositionMapper.ToDto(rootBar, storeDerivedTags: true);
        Assert.DoesNotContain(dto.Events, e => e.Type is "UnknownMarker" or "ZySectionStart");
        Assert.Empty(dto.Events);
    }

    [Fact]
    public void The_info_lane_says_which_members_begin_here_and_within_which()
    {
        var (comp, _, _, _, _, _, _) = Example();
        SectionStartMarkers.Refresh(comp);
        var starts = SectionStartMarkers.Present(comp);
        Assert.Equal(
            "Here begin the division Exposition, the section First theme and the subsection a. Made from the Sketch: it moves and goes with its sections.",
            Zylafaun.Views.PianoRollView.SectionStartDescription(starts[0]));
        Assert.Equal(
            "Here begins the subsection b, within the division Exposition, the section First theme. Made from the Sketch: it moves and goes with its sections.",
            Zylafaun.Views.PianoRollView.SectionStartDescription(starts[1]));
        Assert.Equal(
            "Here begins the section Coda. Made from the Sketch: it moves and goes with its sections.",
            Zylafaun.Views.PianoRollView.SectionStartDescription(starts[3]));
    }

    // ── The views ──────────────────────────────────────────────────────────

    [Fact]
    public void The_note_lane_draws_a_blue_bar_line_at_each_section_start()
    {
        RunOnStaThread(() =>
        {
            var (comp, _, _, _, _, _, _) = Example();
            SectionStartMarkers.Refresh(comp);
            double total = comp.Measures[^1].EndTime;
            var lane = new Zylafaun.Views.Controls.NoteChannelLane
            {
                Composition = comp,
                ChannelIndices = new System.Collections.Generic.List<int> { 1 },
                MeasurePositions01 = comp.Measures.Select(m => m.StartTime / total).ToList(),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
            };
            var window = new System.Windows.Window
            {
                Left = -6000, Top = -3000, Width = 900, Height = 300,
                ShowActivated = false, ShowInTaskbar = false, Content = lane,
            };
            window.Show();
            try
            {
                Pump();
                var grid = (System.Windows.Controls.Canvas)lane.FindName("GridLinesCanvas");
                var blue = grid.Children.OfType<System.Windows.Shapes.Path>()
                    .Single(p => ReferenceEquals(p.Stroke, Zylafaun.Views.Controls.NoteChannelLane.SectionStartLineBrush));
                Assert.Equal(Zylafaun.Views.Controls.NoteChannelLane.SectionStartLineThickness, blue.StrokeThickness);
                double width = ((System.Windows.Controls.Canvas)lane.FindName("NotesCanvas")).Width;
                var xs = System.Windows.Media.PathGeometry.CreateFromGeometry(blue.Data).Figures
                    .Select(f => f.StartPoint.X).ToList();
                var expected = new[] { 0, 2, 3, 5 }.Select(i => comp.Measures[i].StartTime / total * width).ToList();
                Assert.Equal(expected.Count, xs.Count);
                for (int i = 0; i < xs.Count; i++) Assert.InRange(xs[i], expected[i] - 0.5, expected[i] + 0.5);

                // Bar lines turned off: no blue lines either.
                lane.ShowMeasureLines = false;
                Pump();
                Assert.DoesNotContain(grid.Children.OfType<System.Windows.Shapes.Path>(),
                    p => ReferenceEquals(p.Stroke, Zylafaun.Views.Controls.NoteChannelLane.SectionStartLineBrush));
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void The_sketch_puts_the_section_starts_in_step_as_it_changes()
    {
        RunOnStaThread(() =>
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "Opus 8" };
            var view = new Zylafaun.Views.SketchView();
            var window = new System.Windows.Window
            {
                Content = view, Left = -20000, Top = -20000, Width = 1400, Height = 900,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = System.Windows.WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                view.SetComposition(comp);
                Pump();
                Assert.Empty(SectionStartMarkers.Present(comp));   // undivided: none

                int scoreRedraws = 0, nameChanges = 0;
                view.ScoreWritten += (_, _) => scoreRedraws++;
                view.SectionStartsChanged += (_, _) => nameChanges++;

                // Two sections: each holds a bar, and each bar starts with a section start.
                var first = new FormSection { Label = "A" };
                var second = new FormSection { Label = "B" };
                comp.SketchForm.Members.Add(first);
                comp.SketchForm.Members.Add(second);
                Rebuild(view);
                var starts = SectionStartMarkers.Present(comp);
                Assert.Equal(new[] { "A", "B" }, starts.Select(s => s.PathText));
                Assert.Equal(comp.Measures.First(m => m.SketchLeafId == second.Id).StartTime, starts[1].AbsoluteStartTime);
                Assert.True(scoreRedraws > 0);

                // A name changed, no bar moved: the marker lane is told, the roll not redrawn.
                int redrawsBefore = scoreRedraws;
                second.Label = "B′";
                Rebuild(view);
                Assert.Equal("B′", SectionStartMarkers.Present(comp)[1].PathText);
                Assert.Equal(1, nameChanges);
                Assert.Equal(redrawsBefore, scoreRedraws);
            }
            finally { window.Close(); }
        });
    }

    private static void Rebuild(Zylafaun.Views.SketchView view)
    {
        typeof(Zylafaun.Views.SketchView)
            .GetMethod("RebuildTimeline", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(view, null);
        Pump();
    }

    private static void Pump()
    {
        for (int i = 0; i < 4; i++)
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle, new System.Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }
    }

    private static void RunOnStaThread(System.Threading.ThreadStart body)
    {
        System.Exception? error = null;
        var t = new System.Threading.Thread(() =>
        {
            try
            {
                if (System.Windows.Application.Current == null)
                {
                    var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
                    foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
                        app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary
                        {
                            Source = new System.Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", System.UriKind.Absolute)
                        });
                }
                body();
            }
            catch (System.Exception ex) { error = ex; }
        });
        t.SetApartmentState(System.Threading.ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }
}
