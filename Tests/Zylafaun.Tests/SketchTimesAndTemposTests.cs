using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Models.Sketch;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D487 fifth amendment and D589 third amendment (his "yes, build that and run it", 2026-12-19,
/// to "Do you want me to build that, so the time signature and tempo show on every block in gold
/// and white, like the key?"): the Sketch's time signatures and tempos are one with the score's.
/// </summary>
public class SketchTimesAndTemposTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static SketchSettingShown Gold(string name) => new(name, Begins: true);
    private static SketchSettingShown White(string name) => new(name, Begins: false);
    private static SketchTimeSignature Time(int beats, int unit) => new() { BeatsPerMeasure = beats, BeatUnit = unit };
    private static ZyMeter Meter(int beats, int unit) => new(new TimeSignature(beats, unit));

    /// <summary>One voice; A (bars 1 to 3), B (4 to 6), C (7 to 9), in 4/4 at 120, nothing set.</summary>
    private static (Composition Score, FormSection A, FormSection B, FormSection C) Three()
    {
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 9) { Title = "Three" };
        var sections = new[] { "A", "B", "C" }.Select(n => new FormSection { Label = n }).ToList();
        score.SketchForm.Members.AddRange(sections);
        for (int i = 0; i < 9; i++) score.Measures[i].SketchLeafId = sections[i / 3].Id;
        score.Tempo = 120;
        PianoRollView.LayDefaultTempoCurve(score);
        return (score, sections[0], sections[1], sections[2]);
    }

    private static string Numbers(Composition score, int bar)
    {
        var t = MeterLookup.SharedTime(score.Measures[bar - 1]);
        return $"{t.BeatsPerMeasure}/{t.BeatUnit}";
    }

    private static string AllNumbers(Composition score) =>
        string.Join(" ", Enumerable.Range(1, score.Measures.Count).Select(b => Numbers(score, b)));

    private static int Tempo(Composition score, int bar) => (int)Math.Round(TempoLine.AtStartOf(score, bar));

    private static int[] Tempos(Composition score) => Enumerable.Range(1, score.Measures.Count).Select(b => Tempo(score, b)).ToArray();

    private static MeterRewriteRequest? NeverAsked(SketchScoreStretch s, int f, int l, ZyMeter m) =>
        throw new Xunit.Sdk.XunitException($"asked about {s.Name}, bars {f} to {l}");

    private static void Draw(Composition score, params (int Bar, int Beat, double Bpm)[] points)
    {
        int n = score.Measures.Count;
        var domain = new MeasureSpanEx(StartPositionEx.Create(1, 1), StartPositionEx.Create(n + 1, 1));
        score.SetFunctionCurve(TempoLine.Channel(score)!.Value, Composition.TempoCurveName, new PiecewiseCurve(domain,
            points.Select(p => new MeteredAnchor(StartPositionEx.Create(p.Bar, p.Beat), Composition.CurveYFromTempoBpm(p.Bpm))),
            Enumerable.Repeat(new SegmentDef(CurveSegmentKind.Linear, null), points.Length - 1)));
    }

    private static void Note(Composition score, int bar, int pitch = 60) =>
        score.Measures[bar - 1].GetChannelBar(1)!.AddEvent(new ZyNote(0UL, W, pitch, channel: 1), score);

    // ------------------------------------------------------------------ what the blocks show

    [Fact]
    public void TheFirstBarAndAChangeAreGold_WhatCarriesOverIsWhite()
    {
        var (score, a, b, c) = Three();
        score.ChangeMeter(4, 9, Meter(3, 4));
        TempoLine.Write(score, 7, 9, 96);
        SketchTimeTempoMirror.FromScore(score);
        var shown = SketchTimeTempoMirror.Shown(score, score.SketchForm);

        Assert.Equal(new(Gold("4/4"), Gold("♩ = 120")), shown.Composition);
        Assert.Equal(new(Gold("4/4"), Gold("♩ = 120")), shown.Members[a]);
        Assert.Equal(new(Gold("3/4"), White("♩ = 120")), shown.Members[b]);
        Assert.Equal(new(White("3/4"), Gold("♩ = 96")), shown.Members[c]);
    }

    [Fact]
    public void ATimeSignatureInTheMiddleOfASection_DecidesTheNextSectionsColor()
    {
        var (score, _, b, _) = Three();
        score.ChangeMeter(3, 3, Meter(3, 4));   // the last bar of A
        SketchTimeTempoMirror.FromScore(score);
        Assert.Equal(Gold("4/4"), SketchTimeTempoMirror.Shown(score, score.SketchForm).Members[b].Time);
    }

    [Fact]
    public void ATempoThatRisesAcrossTheBarLine_CarriesOver()
    {
        var (score, _, b, c) = Three();
        Draw(score, (1, 1, 80), (7, 1, 140), (7, 1, 60), (10, 1, 60));
        SketchTimeTempoMirror.FromScore(score);
        var shown = SketchTimeTempoMirror.Shown(score, score.SketchForm);
        Assert.Equal(White("♩ = 110"), shown.Members[b].Tempo);   // halfway up, at bar 4
        Assert.Equal(Gold("♩ = 60"), shown.Members[c].Tempo);      // a jump down at bar 7
    }

    [Fact]
    public void ASketchWithNoScore_ComparesEachPartWithTheOneBeforeIt()
    {
        var (score, a, b, c) = Three();
        b.TimeSignature = Time(3, 4);
        b.InitialTempo = SketchTempo.Of(90);
        var shown = SketchTimeTempoMirror.Shown(null, score.SketchForm);
        Assert.Equal(new(Gold("4/4"), Gold("♩ = 120")), shown.Members[a]);
        Assert.Equal(new(Gold("3/4"), Gold("♩ = 90")), shown.Members[b]);
        Assert.Equal(new(Gold("4/4"), Gold("♩ = 120")), shown.Members[c]);
    }

    // ------------------------------------------------------------------ the score read

    [Fact]
    public void AChangeInTheScore_IsReadIntoTheSection_AndNothingIsReadTwice()
    {
        var (score, a, b, c) = Three();
        Assert.Empty(SketchTimeTempoMirror.FromScore(score));

        score.ChangeMeter(4, 6, Meter(3, 4));
        TempoLine.Write(score, 4, 6, 96);
        var wouldRead = SketchTimeTempoMirror.FromScore(score, apply: false);
        Assert.Null(b.TimeSignature);
        var read = Assert.Single(SketchTimeTempoMirror.FromScore(score));
        Assert.Equal(new SketchSettingRead(b, Time: true, Tempo: true), read);
        Assert.Equal(read, Assert.Single(wouldRead));
        Assert.Equal("3/4", b.TimeSignature!.Numbers);
        Assert.Equal(96, b.InitialTempo!.CrotchetsPerMinute);
        Assert.Null(a.TimeSignature);
        Assert.Null(c.TimeSignature);
        Assert.Empty(SketchTimeTempoMirror.FromScore(score));

        // Back to what the section would follow: it sets none of its own again.
        score.ChangeMeter(4, 6, Meter(4, 4));
        TempoLine.Write(score, 4, 6, 120);
        SketchTimeTempoMirror.FromScore(score);
        Assert.Null(b.TimeSignature);
        Assert.Null(b.InitialTempo);
    }

    [Fact]
    public void TheFirstSectionsOwnTimeAndTempo_NeverBecomeTheCompositions()
    {
        var (score, a, b, _) = Three();
        a.TimeSignature = Time(3, 4);
        a.InitialTempo = SketchTempo.Of(80);
        Assert.True(SketchTimeTempoMirror.Write(score, NeverAsked).Changed);
        Assert.Empty(SketchTimeTempoMirror.FromScore(score));
        Assert.Null(score.SketchForm.TimeSignature);
        Assert.Null(score.SketchForm.InitialTempo);
        Assert.Null(b.TimeSignature);
        Assert.Equal("3/4 3/4 3/4 4/4 4/4 4/4 4/4 4/4 4/4", AllNumbers(score));
        Assert.Equal(new[] { 80, 80, 80, 120, 120, 120, 120, 120, 120 }, Tempos(score));

        // Then the composition's own: B and C follow it, A keeps its own.
        score.SketchForm.TimeSignature = Time(6, 8);
        score.SketchForm.InitialTempo = SketchTempo.Of(132);
        Assert.True(SketchTimeTempoMirror.Write(score, NeverAsked).Changed);
        Assert.Empty(SketchTimeTempoMirror.FromScore(score));
        Assert.Equal("3/4 3/4 3/4 6/8 6/8 6/8 6/8 6/8 6/8", AllNumbers(score));
        Assert.Equal(new[] { 80, 80, 80, 132, 132, 132, 132, 132, 132 }, Tempos(score));
    }

    // ------------------------------------------------------------------ the score written

    [Fact]
    public void ABarOfUnwrittenTime_HoldsOnlyUnwrittenTimeInItsNewLength()
    {
        var (score, _, b, _) = Three();
        b.TimeSignature = Time(5, 4);
        SketchTimeTempoMirror.Write(score, NeverAsked);
        var only = Assert.IsType<ZyArtifact>(Assert.Single(score.Measures[3].GetChannelBar(1)!.Events));
        Assert.Equal(score.Measures[3].Duration, only.MetricChronons);
        Assert.Equal("5/4", Numbers(score, 6));
        Assert.Equal("4/4", Numbers(score, 7));
    }

    [Fact]
    public void BarsHoldingMusicAsk_OneUndoBringsTheNotesBack_AndCancelLeavesTheScore()
    {
        var (score, _, b, _) = Three();
        Note(score, 5);
        b.TimeSignature = Time(3, 4);

        Assert.True(SketchTimeTempoMirror.Write(score, (_, _, _, _) => null).Cancelled);
        Assert.Equal("4/4", Numbers(score, 4));
        SketchTimeTempoMirror.FromScore(score);
        Assert.Null(b.TimeSignature);   // the Sketch shows what the score has

        UndoRedoManager.Instance.Clear();
        b.TimeSignature = Time(3, 4);
        var asked = new List<(string, int, int)>();
        var written = SketchTimeTempoMirror.Write(score, (s, f, l, m) =>
        {
            asked.Add((s.Name, f, l));
            return new MeterRewriteRequest(f, l, m, MeterRewriteMode.Erase);
        });
        Assert.True(written.Changed);
        Assert.Equal(("B", 4, 6), Assert.Single(asked));
        Assert.Same(written.Step, UndoRedoManager.Instance.NextUndo);
        Assert.Equal("3/4", Numbers(score, 4));
        Assert.DoesNotContain(score.Measures.SelectMany(m => m.GetChannelBar(1)!.Events), e => e is ZyNote);

        UndoRedoManager.Instance.Undo();
        Assert.Equal("4/4", Numbers(score, 4));
        Assert.Single(score.Measures[4].GetChannelBar(1)!.Events.OfType<ZyNote>());
    }

    [Fact]
    public void ATempoOverADrawnStretch_SetsItsStart_AndKeepsWhatIsDrawn()
    {
        var (score, _, b, _) = Three();
        Draw(score, (1, 1, 120), (4, 1, 120), (5, 1, 100), (7, 1, 140), (10, 1, 140));
        SketchTimeTempoMirror.FromScore(score);
        b.InitialTempo = SketchTempo.Of(60);
        Assert.True(SketchTimeTempoMirror.Write(score, NeverAsked).Changed);
        Assert.Equal(new[] { 120, 120, 120, 60, 100, 120, 140, 140, 140 }, Tempos(score));
        Assert.Equal(120, (int)Math.Round(TempoLine.JustBefore(score, 4)));
    }

    [Fact]
    public void ATempoTheLaneCannotHold_IsTheNearestItCan()
    {
        var (score, _, b, _) = Three();
        b.InitialTempo = SketchTempo.Of(300);
        SketchTimeTempoMirror.Write(score, NeverAsked);
        Assert.False(SketchTimeTempoMirror.Differs(score));
        SketchTimeTempoMirror.FromScore(score);
        Assert.Equal(208, b.InitialTempo!.CrotchetsPerMinute);
    }

    [Fact]
    public void ATempoIsWrittenAsShown_WhenTheLinesRangeIsScaled()
    {
        var (score, _, b, c) = Three();
        TempoLine.Write(score, 7, 9, 200);
        TempoLine.Of(score)!.RangeScale = -0.5;
        SketchTimeTempoMirror.FromScore(score);
        var (before, after) = (Tempo(score, 1), Tempo(score, 7));
        b.InitialTempo = SketchTempo.Of(60);
        SketchTimeTempoMirror.Write(score, NeverAsked);
        Assert.Equal(new[] { before, before, before, 60, 60, 60, after, after, after }, Tempos(score));
        Assert.Equal(after, c.InitialTempo!.CrotchetsPerMinute);
    }

    // ------------------------------------------------------------------ bars that move

    [Fact]
    public void ASectionMoved_TakesItsTempoWithIt_AndANewOneHoldsTheTempoBeforeIt()
    {
        var (score, a, b, c) = Three();
        Draw(score, (1, 1, 120), (4, 1, 120), (4, 1, 60), (6, 1, 100), (7, 1, 100), (7, 1, 140), (10, 1, 140));
        SketchTimeTempoMirror.FromScore(score);
        Assert.Equal(new[] { 120, 120, 120, 60, 80, 100, 140, 140, 140 }, Tempos(score));

        var form = score.SketchForm;
        form.Members.Remove(b);
        form.Members.Add(b);
        SketchLeafBars.Apply(score, form);
        Assert.Equal(new[] { 120, 120, 120, 140, 140, 140, 60, 80, 100 }, Tempos(score));
        Assert.Empty(SketchTimeTempoMirror.FromScore(score));

        var d = new FormSection { Label = "D" };
        form.Members.Insert(1, d);
        var result = SketchLeafBars.Apply(score, form);
        Assert.Same(d, Assert.Single(result.NewLeaves!));
        Assert.Equal(new[] { 120, 120, 120, 120, 140, 140, 140, 60, 80, 100 }, Tempos(score));

        form.Members.Remove(c);
        SketchLeafBars.Apply(score, form);
        Assert.Equal(new[] { 120, 120, 120, 120, 60, 80, 100 }, Tempos(score));
        Assert.Equal(8, TempoLine.Of(score)!.Domain.End.MeasureNumber);
        Assert.Same(a, form.Members[0]);
    }

    [Fact]
    public void ALevelTempoLine_StaysTwoPoints_WhenBarsAreAdded()
    {
        var (score, _, _, _) = Three();
        score.SketchForm.Members.Insert(1, new FormSection { Label = "D" });
        SketchLeafBars.Apply(score, score.SketchForm);
        Assert.Equal(2, TempoLine.Of(score)!.Anchors.Count);
        Assert.Equal(11, TempoLine.Of(score)!.Domain.End.MeasureNumber);
    }

    // ------------------------------------------------------------------ a piece opened

    [Fact]
    public void AtOpening_TheSketchsGoIntoAnUnwrittenScore_AndGiveWayToAWrittenOne()
    {
        var (score, _, b, c) = Three();
        Note(score, 8);
        b.TimeSignature = Time(3, 4);
        b.InitialTempo = SketchTempo.Of(72);
        c.TimeSignature = Time(3, 4);   // over music: the score stands
        var (written, said) = SketchTimeTempoMirror.Reconcile(score);
        Assert.True(written);
        Assert.Equal("4/4 4/4 4/4 3/4 3/4 3/4 4/4 4/4 4/4", AllNumbers(score));
        Assert.Equal(new[] { 120, 120, 120, 72, 72, 72, 120, 120, 120 }, Tempos(score));
        Assert.Null(c.TimeSignature);
        Assert.Contains(said, line => line.Contains("3/4") && line.Contains("for C"));

        // A tempo line already written: the score stands.
        b.InitialTempo = SketchTempo.Of(100);
        Assert.False(SketchTimeTempoMirror.Reconcile(score).Written);
        Assert.Equal(72, b.InitialTempo!.CrotchetsPerMinute);
    }

    // ------------------------------------------------------------------ the window

    private static void EnsureApplicationResources()
    {
        if (Application.Current != null) return;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
    }

    private static void Pump(int rounds = 12)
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

    private static IEnumerable<DependencyObject> Inside(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var deeper in Inside(child)) yield return deeper;
        }
    }

    /// <summary>The line drawn on a member's block: "4/4 gold, C major gold, ♩ = 120 gold".</summary>
    private static string Drawn(SketchView view, FormTimelineMember member)
    {
        var block = Inside(view).OfType<Border>().Single(b => ReferenceEquals(b.Tag, member));
        var line = Inside(block).OfType<TextBlock>().Single(t => t.Inlines.OfType<Run>().Any(r => r.Text.StartsWith("♩")));
        return string.Join(", ", line.Inlines.OfType<Run>().Where(r => r.Text != " · ")
            .Select(r => $"{r.Text} {(((SolidColorBrush)r.Foreground).Color == Colors.White ? "white" : "gold")}"));
    }

    /// <summary>The Sketch on <paramref name="score"/> in a window off the screen, opened to its sections.</summary>
    private static void WithSketch(Composition score, SketchMeterAsk ask, Action<SketchView, Window> body)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                EnsureApplicationResources();
                UndoRedoManager.Instance.Clear();
                var view = new SketchView { WriteMeterSource = () => Array.Empty<ZyMeter>(), WriteMeterAskOverride = ask };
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
                    view.SetComposition(score);
                    Pump();
                    Call(view, "OpenComposition");
                    Pump();
                    body(view, window);
                }
                finally { window.Close(); }
            }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    /// <summary>A time signature or a tempo set as the drawer sets one, and its edit closed.</summary>
    private static void Set(SketchView view, Action change)
    {
        change();
        Call(view, "TimeOrTempoSet");
        Call(view, "CommitPendingSketchEdit");
        Pump();
    }

    [Fact]
    public void ThePiecesBlocks_AreDrawnGoldAndWhite_AndFollowTheScoreByThemselves()
    {
        var (score, a, b, c) = Three();
        WithSketch(score, NeverAsked, (view, window) =>
        {
            Assert.Equal("4/4 gold, C major gold, ♩ = 120 gold", Drawn(view, a));
            Assert.Equal("4/4 white, C major white, ♩ = 120 white", Drawn(view, b));

            // In the score: 3/4 from bar 4 on; a tempo point moved in place, as the tempo lane does.
            score.ChangeMeter(4, 9, Meter(3, 4));
            TempoLine.Write(score, 7, 9, 96);
            Pump();
            Assert.Equal("3/4 gold, C major white, ♩ = 120 white", Drawn(view, b));
            Assert.Equal("3/4 white, C major white, ♩ = 96 gold", Drawn(view, c));
            if (Environment.GetEnvironmentVariable("SKETCH_TIMES_PNG") is { Length: > 0 } png) Save(window, png);

            var line = TempoLine.Of(score)!;
            for (int i = 0; i < line.Anchors.Count; i++) line.SetAnchor(i, line.Anchors[i] with { Y = Composition.CurveYFromTempoBpm(50) });
            score.NoteValueChangedInPlace();
            Pump();
            Assert.Equal("3/4 white, C major white, ♩ = 50 white", Drawn(view, c));

            // None of it is an edit of the Sketch: its Ctrl+Z has nothing to take back.
            Call(view, "UndoSketchEdit");
            Pump();
            Assert.Equal("3/4", Numbers(score, 4));
            Assert.Equal(50, Tempo(score, 7));
        });
    }

    /// <summary>A press of the left button as the mouse gives it: first from the window in to the
    /// element, then from the element out. Setting a control's value alone misses what the first does.</summary>
    private static void Press(UIElement on)
    {
        foreach (var part in new[] { Mouse.PreviewMouseDownEvent, Mouse.MouseDownEvent, Mouse.PreviewMouseUpEvent, Mouse.MouseUpEvent })
            on.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = part });
        Pump();
    }

    private static Border BlockOf(SketchView view, FormTimelineMember member) =>
        Inside(view).OfType<Border>().Single(b => ReferenceEquals(b.Tag, member));

    /// <summary>What a drop bar's title shows in gold.</summary>
    private static string GoldOn(DropdownBar bar) =>
        string.Concat(((TextBlock)bar.FindName("PART_Title")).Inlines.OfType<Run>()
            .Where(r => r.Foreground is SolidColorBrush { Color: { R: 0xE0, G: 0xC8, B: 0x7A } }).Select(r => r.Text));

    /// <summary>D487 sixth amendment; his report 2026-12-19: "Trying to set the Phrygian section tempo
    /// sets all tempos to that value". The press on "Set here" unselected the block.</summary>
    [Fact]
    public void PressesInTheDrawer_LeaveTheBlockSelected_SoWhatIsSetIsThatSectionsAlone()
    {
        var (score, a, b, c) = Three();
        WithSketch(score, NeverAsked, (view, _) =>
        {
            T Named<T>(string name) => (T)view.FindName(name);
            var bar = Named<DropdownBar>("ChannelBar");
            var tempo = Named<TextBox>("SigTempoBox");

            Press(BlockOf(view, b));
            Assert.Equal("B", GoldOn(bar));   // the name alone, not the c's and b's elsewhere in the title
            Press((UIElement)bar.FindName("PART_Bar"));   // rolls the drawer open
            Assert.True(bar.IsOpen);
            Assert.Equal("B", GoldOn(bar));

            var own = Named<CheckBox>("SigOwnTempoCheck");
            Press(own);
            Assert.Equal(Visibility.Visible, own.Visibility);
            own.IsChecked = true;
            Press(tempo);
            Keyboard.Focus(tempo);
            tempo.Text = "72";
            Press(BlockOf(view, b));
            Assert.Equal(new[] { 120, 120, 120, 72, 72, 72, 120, 120, 120 }, Tempos(score));
            Assert.Null(score.SketchForm.InitialTempo);
            Assert.Equal("4/4 white, C major white, ♩ = 72 gold", Drawn(view, b));
            Assert.Equal("4/4 white, C major white, ♩ = 120 gold", Drawn(view, c));

            // A press on the drawer's own ground enters a tempo too.
            Keyboard.Focus(tempo);
            tempo.Text = "60";
            Press(Named<Grid>("SignatureContent"));
            Assert.Equal(new[] { 120, 120, 120, 60, 60, 60, 120, 120, 120 }, Tempos(score));

            // The time signature, with its list dropped open (an entry stands in a window of its own).
            var ownTime = Named<CheckBox>("SigOwnTimeCheck");
            Press(ownTime);
            ownTime.IsChecked = true;
            var list = Named<DropList>("SigMeterList");
            list.IsDropDownOpen = true;
            Pump();
            Press((UIElement)list.ItemContainerGenerator.ContainerFromIndex(0));
            list.IsDropDownOpen = false;
            Assert.Equal("B", GoldOn(bar));
            list.SelectedItem = list.Items.OfType<Zylafaun.Services.Notation.MeterChoice>().First(m => m.Display == "3/4");
            Pump();
            Assert.Equal("4/4 4/4 4/4 3/4 3/4 3/4 4/4 4/4 4/4", AllNumbers(score));
            Assert.Null(a.TimeSignature);
            Assert.Null(score.SketchForm.TimeSignature);

            // A press elsewhere in the Sketch still unselects.
            Press(view);
            Assert.StartsWith("Three", GoldOn(bar));
        });
    }

    /// <summary>D487 sixth amendment, his words 2026-12-19: "It should be at the top, as it is in all
    /// the other sections."</summary>
    [Fact]
    public void TheCompositionsLine_AndADivisions_StandAtTheTopOfTheBlock_AboveTheName()
    {
        var (score, a, b, c) = Three();
        var division = new FormDivision { Label = "Division" };
        division.Sections.AddRange(new[] { a, b });
        score.SketchForm.Members.Clear();
        score.SketchForm.Members.AddRange(new FormTimelineMember[] { division, c });
        WithSketch(score, NeverAsked, (view, window) =>
        {
            (double LineTop, double LineBottom, double NameTop) In(FrameworkElement block, string name)
            {
                var texts = Inside(block).OfType<TextBlock>().ToList();
                var line = texts.Single(t => t.Inlines.OfType<Run>().Any(r => r.Text.StartsWith("♩")));
                var title = texts.Single(t => t.Text.StartsWith(name));
                double TopOf(FrameworkElement e) => e.TransformToAncestor(block).Transform(new Point(0, 0)).Y;
                return (TopOf(line), TopOf(line) + line.ActualHeight, TopOf(title));
            }

            var inDivision = In(BlockOf(view, division), "Division");
            Assert.InRange(inDivision.LineTop, 0, 8);
            Assert.True(inDivision.LineBottom <= inDivision.NameTop);
            if (Environment.GetEnvironmentVariable("SKETCH_TOP_PNG") is { Length: > 0 } png) Save(window, png + "-sections.png");

            Call(view, "CloseToComposition");
            Pump(60);
            var inWhole = In((FrameworkElement)view.GetType().GetField("_compositionBlockElement", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!, "Three");
            Assert.InRange(inWhole.LineTop, 0, 8);
            Assert.True(inWhole.LineBottom <= inWhole.NameTop);
            if (Environment.GetEnvironmentVariable("SKETCH_TOP_PNG") is { Length: > 0 } png2) Save(window, png2 + "-whole.png");
        });
    }

    [Fact]
    public void SetInTheSketch_ItIsInTheScoreAtOnce_AndTheSketchsUndoTakesItBack()
    {
        var (score, a, b, _) = Three();
        Note(score, 5);
        WithSketch(score, (_, f, l, m) => new MeterRewriteRequest(f, l, m, MeterRewriteMode.Erase), (view, _) =>
        {
            int redrawn = 0;
            view.ScoreWritten += (_, _) => redrawn++;
            Set(view, () => b.TimeSignature = Time(3, 4));
            Assert.Equal(1, redrawn);
            Assert.Equal("4/4 4/4 4/4 3/4 3/4 3/4 4/4 4/4 4/4", AllNumbers(score));
            Assert.Empty(score.Measures[4].GetChannelBar(1)!.Events.OfType<ZyNote>());
            Set(view, () => a.InitialTempo = SketchTempo.Of(80));
            Assert.Equal(new[] { 80, 80, 80, 120, 120, 120, 120, 120, 120 }, Tempos(score));
            Assert.Equal("3/4 gold, C major white, ♩ = 120 gold", Drawn(view, (FormSection)score.SketchForm.Members[1]));

            Call(view, "UndoSketchEdit");
            Pump();
            Assert.All(Tempos(score), tempo => Assert.Equal(120, tempo));
            Assert.Equal("3/4", Numbers(score, 4));

            // The erased note comes back with the 4/4.
            Call(view, "UndoSketchEdit");
            Pump();
            Assert.Equal("4/4", Numbers(score, 4));
            Assert.Single(score.Measures[4].GetChannelBar(1)!.Events.OfType<ZyNote>());
            Assert.Equal("4/4 white, C major white, ♩ = 120 white", Drawn(view, (FormSection)score.SketchForm.Members[1]));

            Call(view, "RedoSketchEdit");
            Call(view, "RedoSketchEdit");
            Pump();
            Assert.Equal("3/4", Numbers(score, 4));
            Assert.Empty(score.Measures[4].GetChannelBar(1)!.Events.OfType<ZyNote>());
            Assert.Equal(80, Tempo(score, 1));
            Assert.Equal(120, Tempo(score, 4));
        });
    }

    [Fact]
    public void TheSketchsUndo_LeavesATimeSignatureChangedInTheScoreSince()
    {
        var (score, a, _, _) = Three();
        WithSketch(score, NeverAsked, (view, _) =>
        {
            a.Label = "Opening";
            Call(view, "RefreshSketchBody");
            Call(view, "CommitPendingSketchEdit");
            Pump();

            score.ChangeMeter(4, 6, Meter(3, 4));   // in the piano roll
            Pump();
            Assert.Equal("3/4", ((FormSection)score.SketchForm.Members[1]).TimeSignature!.Numbers);

            Call(view, "UndoSketchEdit");
            Pump();
            Assert.Equal("A", ((FormSection)score.SketchForm.Members[0]).Label);
            Assert.Equal("3/4", Numbers(score, 4));
            Assert.Equal("3/4", ((FormSection)score.SketchForm.Members[1]).TimeSignature!.Numbers);
        });
    }

    [Fact]
    public void TheSketchsCancel_PutsBackWhatTheSketchSet_AndLeavesTheScoresOwn()
    {
        var (score, a, b, _) = Three();
        WithSketch(score, NeverAsked, (view, _) =>
        {
            view.SketchCancelAskOverride = _ => true;
            score.ChangeMeter(7, 9, Meter(6, 8));   // in the piano roll
            Pump();
            Set(view, () => a.TimeSignature = Time(2, 2));
            Set(view, () => b.InitialTempo = SketchTempo.Of(66));
            Call(view, "SketchCancelButton_Click", view, new RoutedEventArgs());
            Pump();
            Assert.Equal("4/4 4/4 4/4 4/4 4/4 4/4 6/8 6/8 6/8", AllNumbers(score));
            Assert.All(Tempos(score), tempo => Assert.Equal(120, tempo));

            Call(view, "UndoSketchEdit");
            Pump();
            Assert.Equal("2/2 2/2 2/2 4/4 4/4 4/4 6/8 6/8 6/8", AllNumbers(score));
            Assert.Equal(66, Tempo(score, 4));
        });
    }

    [Fact]
    public void TheSketchsCancel_BringsBackMusicReBarred_AskingNothing()
    {
        var (score, _, b, c) = Three();
        for (int bar = 1; bar <= 9; bar++) Note(score, bar, 59 + bar);
        var asked = new List<string>();
        WithSketch(score, (s, f, l, m) => { asked.Add($"{s.Name}, bars {f} to {l}, {m.Signature.BeatsPerMeasure}/{m.Signature.BeatUnit}"); return new MeterRewriteRequest(f, l, m, MeterRewriteMode.Rebar); }, (view, _) =>
        {
            view.SketchCancelAskOverride = _ => true;
            Set(view, () => b.InitialTempo = SketchTempo.Of(72));
            Set(view, () => b.TimeSignature = Time(3, 4));
            Assert.Equal("B, bars 4 to 6, 3/4", string.Join("; ", asked));
            Assert.Equal("4/4 4/4 4/4 3/4 3/4 3/4 3/4 4/4 4/4 4/4", AllNumbers(score));   // twelve crotchets: four bars
            Assert.Equal("3/4 gold, C major white, ♩ = 72 gold", Drawn(view, (FormSection)score.SketchForm.Members[1]));

            Call(view, "SketchCancelButton_Click", view, new RoutedEventArgs());
            Pump();
            Assert.Equal("B, bars 4 to 6, 3/4", string.Join("; ", asked));
            Assert.Equal("4/4 4/4 4/4 4/4 4/4 4/4 4/4 4/4 4/4", AllNumbers(score));
            Assert.All(Tempos(score), tempo => Assert.Equal(120, tempo));
            Assert.Equal(Enumerable.Range(60, 9), score.Measures.Select(m => Assert.Single(m.GetChannelBar(1)!.Events.OfType<ZyNote>()).MidiNoteNum));
            Assert.Equal("4/4 white, C major white, ♩ = 120 white", Drawn(view, (FormSection)score.SketchForm.Members[1]));
        });
    }

    [Fact]
    public void TheScoresUndo_OfWhatTheSketchSet_IsReadBackAndKeepsAKeySetSince()
    {
        var (score, _, b, c) = Three();
        WithSketch(score, NeverAsked, (view, _) =>
        {
            Set(view, () => b.TimeSignature = Time(3, 4));
            c.KeySignature = new SketchKeySignature { TonicLetter = 4, Mode = "Major" };
            Call(view, "SignatureChanged");
            Call(view, "MirrorKeysToScore");
            Call(view, "CommitPendingSketchEdit");
            Pump();

            UndoRedoManager.Instance.Undo();   // Ctrl+Z in the piano roll
            Pump();
            Assert.Equal("4/4", Numbers(score, 4));
            Assert.Null(b.TimeSignature);
            Assert.Single(score.Measures[6].GetChannelBar(1)!.Events.OfType<ZyKeySignature>());
        });
    }

    [Fact]
    public void ANewSection_TakesWhatItsLevelSets()
    {
        var (score, _, b, c) = Three();
        WithSketch(score, NeverAsked, (view, _) =>
        {
            Set(view, () => c.TimeSignature = Time(3, 4));
            Set(view, () => c.InitialTempo = SketchTempo.Of(90));

            // After C, in the composition's 4/4 at 120: the 3/4 and the 90 cover C alone.
            var d = new FormSection { Label = "D" };
            score.SketchForm.Members.Add(d);
            Call(view, "RefreshSketchBody");
            Call(view, "CommitPendingSketchEdit");
            Pump();
            Assert.Equal("4/4", Numbers(score, 10));
            Assert.Equal(120, Tempo(score, 10));
            Assert.Null(d.TimeSignature);
            Assert.Equal("4/4 gold, C major white, ♩ = 120 gold", Drawn(view, d));

            // Two parts inside C follow C.
            c.Subsections.Add(new FormSection { Label = "c1" });
            c.Subsections.Add(new FormSection { Label = "c2" });
            Call(view, "RefreshSketchBody");
            Call(view, "CommitPendingSketchEdit");
            Pump();
            Assert.Equal("4/4 4/4 4/4 4/4 4/4 4/4 3/4 3/4 3/4 3/4 4/4", AllNumbers(score));
            Assert.Equal(90, Tempo(score, 10));
            Assert.Equal(120, Tempo(score, 11));
            Assert.Null(c.Subsections[1].TimeSignature);

            Call(view, "UndoSketchEdit");
            Call(view, "UndoSketchEdit");
            Pump();
            Assert.Equal("4/4 4/4 4/4 4/4 4/4 4/4 3/4 3/4 3/4", AllNumbers(score));
            Assert.Equal(new[] { 120, 120, 120, 120, 120, 120, 90, 90, 90 }, Tempos(score));
            Assert.Null(b.TimeSignature);
        });
    }

    private static void Save(Window window, string png)
    {
        var image = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)window.ActualWidth * 2, (int)window.ActualHeight * 2, 192, 192, PixelFormats.Pbgra32);
        image.Render((Visual)window.Content);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        using var file = System.IO.File.Create(png);
        encoder.Save(file);
    }

    /// <summary>
    /// His report 2026-12-20: "When I remove key changes from sections and they show as being changed
    /// in the sketch window, they don't seem to be changed anywhere else." The key's "Set here" box
    /// cleared on two sections, one after the other: the second one's key stayed in the score.
    /// </summary>
    [Fact]
    public void KeysClearedInTheDrawer_SectionAfterSection_LeaveTheScore_AndUndoBringsThemBack()
    {
        var (score, a, b, c) = Three();
        SketchKeySignature Key(int letter, string mode) => new() { TonicLetter = letter, Mode = mode };
        (a.KeySignature, b.KeySignature, c.KeySignature) = (Key(1, "Dorian"), Key(4, "Mixolydian"), Key(2, "Phrygian"));
        SketchKeyMirror.Reconcile(score);   // as at a composition's install
        string Keys() => string.Join(", ", score.Measures.SelectMany(m => m.GetChannelBar(1)!.Events.OfType<ZyKeySignature>()
            .Select(k => $"{m.MeasureNumber} {k.Signature.ImpliedKey!.Value.Mode}")));
        Assert.Equal("1 Dorian, 4 Mixolydian, 7 Phrygian", Keys());

        WithSketch(score, NeverAsked, (view, _) =>
        {
            int redrawn = 0;
            view.ScoreWritten += (_, _) =>   // as the main window answers it
            {
                redrawn++;
                if (SketchKeyMirror.FromScore(score, out var _)) view.ScoreKeysChanged();
                else view.RedrawIfKeysShownDiffer();
            };
            var bar = (DropdownBar)view.FindName("ChannelBar");
            var own = (CheckBox)view.FindName("SigOwnKeyCheck");
            void Clear(FormTimelineMember section)
            {
                Press(BlockOf(view, section));
                if (!bar.IsOpen) Press((UIElement)bar.FindName("PART_Bar"));   // rolls the drawer open, which fills it
                Assert.True(own.IsChecked);
                own.IsChecked = false;
                Call(view, "CommitPendingSketchEdit");
                Pump();
            }

            Clear(b);
            Assert.Equal("1 Dorian, 7 Phrygian", Keys());
            Assert.Equal(1, redrawn);
            Clear(c);
            Assert.Equal("1 Dorian", Keys());
            Assert.Equal(2, redrawn);
            Assert.Equal("4/4 white, D Dorian white, ♩ = 120 white", Drawn(view, c));

            Call(view, "UndoSketchEdit");
            Pump();
            Assert.Equal("1 Dorian, 7 Phrygian", Keys());
            Call(view, "UndoSketchEdit");
            Pump();
            Assert.Equal("1 Dorian, 4 Mixolydian, 7 Phrygian", Keys());
            Call(view, "RedoSketchEdit");
            Call(view, "RedoSketchEdit");
            Pump();
            Assert.Equal("1 Dorian", Keys());
        });
    }

    // ------------------------------------------------------------------ a section's key and the composition's

    // D589 fourth amendment (his words 2026-12-26: "continue the default that a key set for the first
    // section belongs to the whole composition. When a section is added and given a different key, that
    // different key holds for that entire section, but not for the following sections. They continue to
    // hold the key of the first section unless overridden by the system or the user.").

    private static SketchKeySignature Key(int letter, string mode) => new() { TonicLetter = letter, Mode = mode };

    /// <summary>The key signatures standing in the score: "1 Dorian, 4 Mixolydian".</summary>
    private static string KeysIn(Composition score) => string.Join(", ", score.Measures.SelectMany(m => m.GetChannelBar(1)!.Events.OfType<ZyKeySignature>()
        .Select(k => $"{m.MeasureNumber} {k.Signature.ImpliedKey!.Value.Mode}")));

    /// <summary>What each member sets of its own: "Dorian, -, Mixolydian", the composition's first.</summary>
    private static string Own(Composition score) => string.Join(", ", new[] { score.SketchForm.KeySignature?.Mode ?? "-" }
        .Concat(score.SketchForm.Members.Select(m => m.KeySignature?.Mode ?? "-")));

    private static void AnswerAsTheMainWindow(SketchView view, Composition score) => view.ScoreWritten += (_, _) =>
    {
        if (SketchKeyMirror.FromScore(score, out var _)) view.ScoreKeysChanged();
        else view.RedrawIfKeysShownDiffer();
    };

    /// <summary>The key picked in the drawer for a section: its block pressed, Set here ticked, the
    /// letter and then the mode picked in their lists.</summary>
    private static void PickKey(SketchView view, FormTimelineMember? section, string letter, string mode)
    {
        var bar = (DropdownBar)view.FindName("ChannelBar");
        if (section is not null) Press(BlockOf(view, section));
        if (!bar.IsOpen) Press((UIElement)bar.FindName("PART_Bar"));
        var own = (CheckBox)view.FindName("SigOwnKeyCheck");
        if (own.IsChecked != true) { own.IsChecked = true; Pump(); }
        var letters = (Selector)view.FindName("SigLetterList");
        var modes = (Selector)view.FindName("SigModeList");
        letters.SelectedIndex = letters.Items.Cast<object>().ToList().FindIndex(i => i.ToString() == letter);
        Pump();
        Assert.True(modes.IsEnabled);
        modes.SelectedIndex = SketchSignatures.KeyModeIndex(mode, false);
        Pump();
        Call(view, "CommitPendingSketchEdit");
        Pump();
    }

    [Fact]
    public void AKeyPickedForTheFirstSection_IsTheWholeCompositions()
    {
        var (score, a, b, c) = Three();
        WithSketch(score, NeverAsked, (view, _) =>
        {
            AnswerAsTheMainWindow(view, score);
            PickKey(view, a, "D", "Dorian");
            Assert.Equal("1 Dorian", KeysIn(score));
            Assert.Equal("Dorian, Dorian, -, -", Own(score));
            Assert.Contains("D Dorian gold", Drawn(view, a));
            Assert.Contains("D Dorian white", Drawn(view, b));
            Assert.Contains("D Dorian white", Drawn(view, c));

            // A section with a key of its own keeps it; the one after it goes on in the first section's.
            PickKey(view, b, "G", "Mixolydian");
            Assert.Equal("1 Dorian, 4 Mixolydian, 7 Dorian", KeysIn(score));
            Assert.Equal("Dorian, Dorian, Mixolydian, -", Own(score));
            PickKey(view, a, "E", "Phrygian");
            Assert.Equal("1 Phrygian, 4 Mixolydian, 7 Phrygian", KeysIn(score));
            Assert.Equal("Phrygian, Phrygian, Mixolydian, -", Own(score));

            Call(view, "UndoSketchEdit");
            Pump();
            Assert.Equal("1 Dorian, 4 Mixolydian, 7 Dorian", KeysIn(score));
            Assert.Equal("Dorian, Dorian, Mixolydian, -", Own(score));
        });
    }

    [Fact]
    public void ASectionAdded_AfterOneInAnotherKey_TakesTheFirstSectionsKey_AndAKeyGivenItIsItsAlone()
    {
        var (score, a, b, c) = Three();
        score.SketchForm.KeySignature = Key(1, "Dorian");
        c.KeySignature = Key(4, "Mixolydian");
        SketchKeyMirror.Reconcile(score);
        Assert.Equal("1 Dorian, 7 Mixolydian", KeysIn(score));
        WithSketch(score, NeverAsked, (view, _) =>
        {
            AnswerAsTheMainWindow(view, score);
            Call(view, "AddSectionButton_Click", null, new RoutedEventArgs());
            Pump();
            var d = score.SketchForm.Members[3];
            Assert.Equal("1 Dorian, 7 Mixolydian, 10 Dorian", KeysIn(score));
            Assert.Equal("Dorian, -, -, Mixolydian, -", Own(score));
            Assert.Contains("D Dorian gold", Drawn(view, d));

            Call(view, "AddSectionButton_Click", null, new RoutedEventArgs());
            Pump();
            Assert.Equal("1 Dorian, 7 Mixolydian, 10 Dorian", KeysIn(score));
            PickKey(view, d, "E", "Phrygian");
            Assert.Equal("1 Dorian, 7 Mixolydian, 10 Phrygian, 11 Dorian", KeysIn(score));
            Assert.Equal("Dorian, -, -, Mixolydian, Phrygian, -", Own(score));
        });
    }

    [Fact]
    public void AKeyGivenTheFirstPartOfADivision_IsThatPartsAlone_AndTheOthersFollowOn()
    {
        var (score, a, b, c) = Three();
        score.SketchForm.KeySignature = Key(1, "Dorian");
        var parts = new[] { "B1", "B2" }.Select(n => new FormSection { Label = n }).ToList();
        b.Subsections.AddRange(parts);
        score.Measures[3].SketchLeafId = parts[0].Id;
        score.Measures[4].SketchLeafId = score.Measures[5].SketchLeafId = parts[1].Id;
        SketchKeyMirror.Reconcile(score);
        Assert.Equal("1 Dorian", KeysIn(score));

        parts[0].KeySignature = Key(4, "Mixolydian");
        SketchKeyMirror.ToScore(score);
        SketchKeyMirror.FromScore(score, out _);
        Assert.Equal("1 Dorian, 4 Mixolydian, 5 Dorian", KeysIn(score));
        Assert.Equal("Dorian, -, -, -", Own(score));
        Assert.Equal(("Mixolydian", null), (parts[0].KeySignature?.Mode, parts[1].KeySignature?.Mode));
    }

    [Fact]
    public void ASectionMovedAfterOneInAnotherKey_KeepsItsOwn()
    {
        var (score, a, b, c) = Three();
        score.SketchForm.KeySignature = Key(1, "Dorian");
        b.KeySignature = Key(4, "Mixolydian");
        SketchKeyMirror.Reconcile(score);
        Assert.Equal("1 Dorian, 4 Mixolydian, 7 Dorian", KeysIn(score));
        WithSketch(score, NeverAsked, (view, _) =>
        {
            AnswerAsTheMainWindow(view, score);
            Call(view, "AddSectionButton_Click", null, new RoutedEventArgs());   // D, after C, in the composition's key
            Pump();
            Assert.Equal("1 Dorian, 4 Mixolydian, 7 Dorian", KeysIn(score));

            // C, which holds the key signature that brings the Dorian back, goes before B: A C B D.
            score.SketchForm.Members.Remove(c);
            score.SketchForm.Members.Insert(1, c);
            Call(view, "RefreshSketchBody");
            Pump();
            Assert.Equal("Dorian, -, -, Mixolydian, -", Own(score));
            Assert.Contains("D Dorian white", Drawn(view, c));
            Assert.Contains("G Mixolydian gold", Drawn(view, b));
            Assert.Contains("D Dorian gold", Drawn(view, score.SketchForm.Members[3]));
        });
    }

    [Fact]
    public void AKeyPickedForTheComposition_IsTheFirstSectionsToo_AndIsNotPutBack()
    {
        var (score, a, b, c) = Three();
        (a.KeySignature, b.KeySignature) = (Key(1, "Dorian"), Key(4, "Mixolydian"));
        SketchKeyMirror.Reconcile(score);
        SketchSignatures.SetKey(score.SketchForm, null, Key(2, "Phrygian"));
        SketchKeyMirror.ToScore(score);
        SketchKeyMirror.FromScore(score, out _);
        Assert.StartsWith("Phrygian, Phrygian, Mixolydian", Own(score));
        Assert.StartsWith("1 Phrygian, 4 Mixolydian", KeysIn(score));
    }
}
