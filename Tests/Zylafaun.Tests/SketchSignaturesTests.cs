using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D487 first amendment (his words 2026-11-11): "time signature and key signature should
/// be able to override higher-level settings within them, whatever level they were
/// assigned at. The default for division might be 3/4, but a section could be in 4/4, and
/// that would cover just that section and whatever subsections were in it".
/// </summary>
public class SketchSignaturesTests
{
    private static SketchTimeSignature Time(int beats, int unit) => new() { BeatsPerMeasure = beats, BeatUnit = unit };

    private static SketchKeySignature Key(int letter, int alteration, string mode) =>
        new() { TonicLetter = letter, TonicAlteration = alteration, Mode = mode };

    /// <summary>His example: a division in 3/4 holding a section in 4/4 that holds a
    /// subsection, and a second section; a loose section beside the division.</summary>
    private static (FormDefinition Form, FormDivision Division, FormSection InFour, FormSection Sub,
        FormSection Other, FormSection Loose) HisExample()
    {
        var sub = new FormSection { Label = "a" };
        var inFour = new FormSection { Label = "A", TimeSignature = Time(4, 4), Subsections = { sub } };
        var other = new FormSection { Label = "B" };
        var division = new FormDivision { Label = "Exposition", TimeSignature = Time(3, 4), Sections = { inFour, other } };
        var loose = new FormSection { Label = "Coda" };
        var form = new FormDefinition { Members = { division, loose } };
        return (form, division, inFour, sub, other, loose);
    }

    [Fact]
    public void A_level_s_own_setting_covers_it_and_everything_inside_it()
    {
        var (form, division, inFour, sub, other, loose) = HisExample();

        Assert.Equal("3/4", SketchSignatures.TimeAt(form, division).Value.Numbers);
        Assert.Same(division, SketchSignatures.TimeAt(form, division).Owner);
        Assert.Equal("4/4", SketchSignatures.TimeAt(form, inFour).Value.Numbers);
        // The subsection follows its section, not the division.
        Assert.Equal("4/4", SketchSignatures.TimeAt(form, sub).Value.Numbers);
        Assert.Same(inFour, SketchSignatures.TimeAt(form, sub).Owner);
        // The division's other section stays in 3/4.
        Assert.Equal("3/4", SketchSignatures.TimeAt(form, other).Value.Numbers);
        Assert.Same(division, SketchSignatures.TimeAt(form, other).Owner);
        // A member outside the division follows the composition: unset, the starting 4/4.
        var looseTime = SketchSignatures.TimeAt(form, loose);
        Assert.Equal("4/4", looseTime.Value.Numbers);
        Assert.Null(looseTime.Owner);

        // The composition's own setting reaches every level that sets none.
        form.TimeSignature = Time(2, 2);
        Assert.Equal("2/2", SketchSignatures.TimeAt(form, loose).Value.Numbers);
        Assert.Same(form, SketchSignatures.TimeAt(form, loose).Owner);
        Assert.Equal("4/4", SketchSignatures.TimeAt(form, sub).Value.Numbers);
        Assert.Equal("2/2", SketchSignatures.TimeAt(form, null).Value.Numbers);
    }

    [Fact]
    public void The_key_is_separate_from_the_time_signature()
    {
        var (form, division, inFour, sub, other, _) = HisExample();
        // Unset everywhere: C major.
        var start = SketchSignatures.KeyAt(form, sub);
        Assert.Equal("C major", start.Value.Name);
        Assert.Null(start.Owner);

        division.KeySignature = Key(4, 0, "Major");   // G major
        other.KeySignature = Key(4, 0, "Minor");      // G minor
        Assert.Equal("G major", SketchSignatures.KeyAt(form, sub).Value.Name);
        Assert.Same(division, SketchSignatures.KeyAt(form, sub).Owner);
        Assert.Equal("G minor", SketchSignatures.KeyAt(form, other).Value.Name);
        // The section in 4/4 set no key of its own: its time is its own, its key the division's.
        Assert.Same(inFour, SketchSignatures.TimeAt(form, inFour).Owner);
        Assert.Same(division, SketchSignatures.KeyAt(form, inFour).Owner);
    }

    [Fact]
    public void What_a_level_would_follow_skips_its_own_setting()
    {
        var (form, division, inFour, sub, _, loose) = HisExample();
        Assert.Equal("3/4", SketchSignatures.InheritedTime(form, inFour).Value.Numbers);
        Assert.Same(division, SketchSignatures.InheritedTime(form, inFour).Owner);
        Assert.Equal("4/4", SketchSignatures.InheritedTime(form, sub).Value.Numbers);
        Assert.Null(SketchSignatures.InheritedTime(form, division).Owner);
        Assert.Same(division, SketchSignatures.Enclosing(form, inFour));
        Assert.Same(inFour, SketchSignatures.Enclosing(form, sub));
        Assert.Null(SketchSignatures.Enclosing(form, loose));
        Assert.Null(SketchSignatures.PathTo(form, new FormSection()));
        Assert.Equal(new FormTimelineMember[] { division, inFour, sub }, SketchSignatures.PathTo(form, sub));
    }

    [Fact]
    public void The_settings_are_saved_with_the_composition_and_undone_with_the_sketch()
    {
        var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "Opus 2" };
        Assert.False(comp.SketchForm.HoldsAnything);
        // The composition's own setting alone is worth saving (no member).
        comp.SketchForm.KeySignature = Key(3, 1, "Major");   // F♯ major
        Assert.True(comp.SketchForm.HoldsAnything);
        var file = CompositionMapper.ToFileDto(comp);
        Assert.NotNull(file.Composition.SketchForm);
        var reread = CompositionMapper.FromFileDto(file);
        Assert.Equal("F♯ major", reread.SketchForm.KeySignature!.Name);
        Assert.Null(reread.SketchForm.TimeSignature);

        // A member's settings ride with the member.
        var (form, _, _, _, _, _) = HisExample();
        comp.SketchForm.Members.AddRange(form.Members);
        comp.SketchForm.TimeSignature = Time(6, 8);
        var again = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));
        var division = Assert.IsType<FormDivision>(again.SketchForm.Members[0]);
        Assert.Equal("3/4", division.TimeSignature!.Numbers);
        Assert.Equal("4/4", division.Sections[0].TimeSignature!.Numbers);
        Assert.Null(division.Sections[0].Subsections[0].TimeSignature);
        Assert.Null(division.Sections[1].TimeSignature);
        Assert.Equal("6/8", again.SketchForm.TimeSignature!.Numbers);

        // Undo puts back the composition's own and the members'.
        string snapshot = SketchFormSnapshot.Capture(comp.SketchForm, comp.ChannelResources);
        comp.SketchForm.TimeSignature = null;
        comp.SketchForm.KeySignature = null;
        ((FormDivision)comp.SketchForm.Members[0]).TimeSignature = null;
        Assert.True(SketchFormSnapshot.RestoreInto(comp.SketchForm, comp.ChannelResources, snapshot));
        Assert.Equal("6/8", comp.SketchForm.TimeSignature!.Numbers);
        Assert.Equal("F♯ major", comp.SketchForm.KeySignature!.Name);
        Assert.Equal("3/4", ((FormDivision)comp.SketchForm.Members[0]).TimeSignature!.Numbers);
    }

    [Fact]
    public void A_block_shows_each_gold_where_it_begins_and_white_where_it_carries_over()
    {
        // D487 fourth and fifth amendments.
        Assert.Empty(SketchView.SignatureLine(null, null));
        Assert.Equal(new[] { ("3/4", true) }, SketchView.SignatureLine(new SketchSettingShown("3/4", true), null));
        Assert.Equal(new[] { ("B♭ major", true) }, SketchView.SignatureLine(null, new SketchKeyShown("B♭ major", true)));
        Assert.Equal(new[] { ("B♭ major", false) }, SketchView.SignatureLine(null, new SketchKeyShown("B♭ major", false)));
        Assert.Equal(new[] { ("3/4", true), ("G major", false), ("♩ = 96", true) },
            SketchView.SignatureLine(new SketchSettingShown("3/4", true), new SketchKeyShown("G major", false), new SketchSettingShown("♩ = 96", true)));
        Assert.Equal(new[] { ("3/4", false), ("♩ = 96", false) },
            SketchView.SignatureLine(new SketchSettingShown("3/4", false), null, new SketchSettingShown("♩ = 96", false)));
    }

    // ── D487 second amendment: the modes, and the initial tempo ──────────────

    [Fact]
    public void The_key_list_holds_the_modes_by_their_full_names()
    {
        var names = SketchSignatures.KeyModes.Select(m => m.Display).ToArray();
        Assert.Equal(new[]
        {
            "Major", "Minor", "Dorian", "Hypodorian", "Phrygian", "Hypophrygian", "Lydian", "Hypolydian",
            "Mixolydian", "Hypomixolydian", "Ionian", "Hypoionian", "Aeolian", "Hypoaeolian",
            "Locrian", "Hypolocrian",
        }, names);

        // A plagal mode is kept as its authentic name and the plagal mark, as a marker keeps it.
        var hypodorian = SketchSignatures.KeyModes[SketchSignatures.KeyModeIndex("Dorian", plagal: true)];
        Assert.Equal(("Hypodorian", "Dorian", true), hypodorian);
        Assert.Equal(2, SketchSignatures.KeyModeIndex("Dorian", plagal: false));
        Assert.Equal(1, SketchSignatures.KeyModeIndex("Minor", plagal: true));
        Assert.Equal(0, SketchSignatures.KeyModeIndex("Nonsense", plagal: false));

        var g = new SketchKeySignature { TonicLetter = 4, Mode = "Dorian", Plagal = true };
        Assert.Equal("G Hypodorian", g.Name);
        Assert.Equal("D Dorian", new SketchKeySignature { TonicLetter = 1, Mode = "Dorian" }.Name);
        Assert.Equal("E minor", new SketchKeySignature { TonicLetter = 2, Mode = "Minor", Plagal = true }.Name);
        // The signature a Dorian on G writes: one flat.
        Assert.Equal(-1, KeySignatureSpelling.Fifths(g.Key));
        Assert.True(g.Copy().Plagal);
    }

    [Fact]
    public void The_initial_tempo_follows_the_same_rule_and_starts_at_the_composition_s_tempo()
    {
        var (form, division, inFour, sub, other, loose) = HisExample();
        // Unset everywhere: the composition's own tempo, with no owner.
        var start = SketchSignatures.TempoAt(form, sub, startingTempo: 72);
        Assert.Equal(72, start.Value.CrotchetsPerMinute);
        Assert.Null(start.Owner);

        division.InitialTempo = SketchTempo.Of(96);
        inFour.InitialTempo = SketchTempo.Of(60);
        Assert.Equal(60, SketchSignatures.TempoAt(form, sub, 72).Value.CrotchetsPerMinute);
        Assert.Same(inFour, SketchSignatures.TempoAt(form, sub, 72).Owner);
        Assert.Equal(96, SketchSignatures.TempoAt(form, other, 72).Value.CrotchetsPerMinute);
        Assert.Equal(72, SketchSignatures.TempoAt(form, loose, 72).Value.CrotchetsPerMinute);
        Assert.Equal(96, SketchSignatures.InheritedTempo(form, inFour, 72).Value.CrotchetsPerMinute);

        form.InitialTempo = SketchTempo.Of(132);
        Assert.Equal(132, SketchSignatures.TempoAt(form, loose, 72).Value.CrotchetsPerMinute);
        Assert.Same(form, SketchSignatures.TempoAt(form, loose, 72).Owner);

        // Kept within 20 to 400.
        Assert.Equal(20, SketchTempo.Of(3).CrotchetsPerMinute);
        Assert.Equal(400, SketchTempo.Of(999).CrotchetsPerMinute);

        // Saved, and undone with the sketch.
        var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2);
        comp.SketchForm.InitialTempo = SketchTempo.Of(84);
        Assert.True(comp.SketchForm.HoldsAnything);
        comp.SketchForm.Members.AddRange(form.Members);
        comp.SketchForm.KeySignature = new SketchKeySignature { TonicLetter = 1, Mode = "Dorian", Plagal = true };
        var again = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));
        Assert.Equal(84, again.SketchForm.InitialTempo!.CrotchetsPerMinute);
        Assert.Equal("D Hypodorian", again.SketchForm.KeySignature!.Name);
        Assert.Equal(96, ((FormDivision)again.SketchForm.Members[0]).InitialTempo!.CrotchetsPerMinute);
        string snapshot = SketchFormSnapshot.Capture(comp.SketchForm, comp.ChannelResources);
        comp.SketchForm.InitialTempo = null;
        Assert.True(SketchFormSnapshot.RestoreInto(comp.SketchForm, comp.ChannelResources, snapshot));
        Assert.Equal(84, comp.SketchForm.InitialTempo!.CrotchetsPerMinute);
    }

    // ── D487 third amendment (lengths in bars) was taken out 2026-11-22 ──────

    [Fact]
    public void A_sketch_saved_with_lengths_in_bars_reads_without_them()
    {
        // D74 second amendment: no length in bars is kept. A file written between 2026-11-11
        // and 2026-11-22 may carry "bars" on the composition's sketch and on its members.
        var (form, _, _, _, _, _) = HisExample();
        var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2);
        comp.SketchForm.Members.AddRange(form.Members);
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ZylafaunBars_" + System.Guid.NewGuid().ToString("N") + ".zycomp");
        try
        {
            CompositionFileService.Save(comp, path);
            var root = System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(path))!.AsObject();
            var sketch = root["composition"]!["sketchForm"]!.AsObject();
            Assert.DoesNotContain("bars", sketch.Select(p => p.Key));
            sketch["bars"] = 40;
            sketch["members"]![0]!.AsObject()["bars"] = 32;
            System.IO.File.WriteAllText(path, root.ToJsonString());

            var read = CompositionFileService.Load(path).Composition;
            Assert.Equal(form.Members.Count, read.SketchForm.Members.Count);
        }
        finally
        {
            try { System.IO.File.Delete(path); } catch { }
        }

        // A bare sketch with nothing set holds nothing worth saving.
        Assert.False(new Composition(surfaceChannelCount: 0, initialMeasureCount: 2).SketchForm.HoldsAnything);
    }

    // ── The view ─────────────────────────────────────────────────────────────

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

    private static T Field<T>(object target, string name) =>
        (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target)!;

    /// <summary>The headers of the open context menu, found among the popups on show.</summary>
    private static List<MenuItem> OpenMenuItems()
    {
        foreach (PresentationSource source in PresentationSource.CurrentSources)
        {
            if (!source.CheckAccess()) continue;
            if (source.RootVisual is not DependencyObject root) continue;
            var found = Descendants(root).OfType<MenuItem>().ToList();
            if (found.Count > 0) return found;
        }
        return new List<MenuItem>();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        int n = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
            foreach (var d in Descendants(VisualTreeHelper.GetChild(root, i)))
                yield return d;
    }

    private static int MeterIndex(DropList list, int beats, int unit)
    {
        var choices = (IReadOnlyList<MeterChoice>)list.ItemsSource;
        for (int i = 0; i < choices.Count; i++)
            if (choices[i].Meter.Signature.BeatsPerMeasure == beats && choices[i].Meter.Signature.BeatUnit == unit
                && choices[i].Display == $"{beats}/{unit}")
                return i;
        throw new Xunit.Sdk.XunitException($"no {beats}/{unit} in the list");
    }

    [Fact]
    public void Write_to_the_Score_from_the_composition_block_writes_tells_and_undoes()
    {
        RunOnStaThread(() =>
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2) { Title = "Opus 4" };
            string? report = null;
            int written = 0;
            int fillAsked = 0;
            bool? fill = null;
            var view = new SketchView
            {
                WriteMeterSource = () => Array.Empty<ZyMeter>(),
                WriteMeterAskOverride = (_, _, _, _) => throw new Xunit.Sdk.XunitException("asked over bars with no music"),
                WriteReportSink = text => report = text,
                WriteFillAskOverride = () => { fillAsked++; return fill; },   // D494 third amendment
            };
            view.ScoreWritten += (_, _) => written++;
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
                Zylafaun.Services.UndoRedoManager.Instance.Clear();

                // D494 third amendment: Cancel at the Rests / Artifacts question writes nothing.
                view.CreateScore();
                Assert.Equal(1, fillAsked);
                Assert.Equal(2, comp.Measures.Count);
                Assert.DoesNotContain(comp.Measures, m => m.GetChannelBar(1)!.Events.Any(e => e is ZyRest));
                Assert.Equal(0, written);
                fill = true;   // rests

                // D494 second amendment: the button stands on the undivided composition's one
                // rectangle, at its bottom left, and pressing it writes.
                var block = (Grid)typeof(SketchView)
                    .GetField("_compositionBlockElement", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var button = block.Children.OfType<Button>().Single(b =>
                    System.Windows.Automation.AutomationProperties.GetAutomationId(b) == "CreateScoreButton");
                Assert.Equal("Create Score", button.Content);
                Assert.Equal(HorizontalAlignment.Left, button.HorizontalAlignment);
                Assert.Equal(VerticalAlignment.Bottom, button.VerticalAlignment);
                button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.Equal(2, fillAsked);   // the voice's bars are empty: the question was put
                Assert.Equal(2, comp.Measures.Count);   // D544 second amendment: no bar added
                Assert.All(comp.Measures, m => Assert.IsType<ZyRest>(Assert.Single(m.GetChannelBar(1)!.Events)));
                Assert.Equal(1, written);
                Assert.Contains("2 empty bars filled with rests", report);
                Assert.DoesNotContain("added", report);

                // Writing again: no empty bar to ask about, nothing to do, nothing announced.
                view.CreateScore();
                Assert.Equal(2, fillAsked);
                Assert.Equal(2, comp.Measures.Count);
                Assert.Equal(1, written);
                Assert.Contains("nothing needed writing", report);

                // The piano roll's undo takes the write back and the roll is told.
                Zylafaun.Services.UndoRedoManager.Instance.Undo();
                Assert.Equal(2, comp.Measures.Count);
                Assert.DoesNotContain(comp.Measures, m => m.GetChannelBar(1)!.Events.Any(e => e is ZyRest));
                Assert.Equal(2, written);

                // No bar is ever taken away: a score holding a note keeps every bar.
                comp.Measures[1].GetChannelBar(1)!.AddEvent(
                    new ZyNote(0UL, Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE, 60, channel: 1), comp);
                view.CreateScore();
                Assert.Equal(2, comp.Measures.Count);

                // D487 fifth amendment: a time signature written in the score inside the one
                // section, just before the press, is not written over.
                comp.ChangeMeter(2, 2, new ZyMeter(new TimeSignature(3, 4)));
                view.CreateScore();
                Assert.Equal(new[] { 4, 3 }, comp.Measures.Select(m => MeterLookup.SharedTime(m).BeatsPerMeasure));
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void The_sketchs_leaves_hold_bars_and_deleting_bars_with_notes_asks_first()
    {
        // D544: a bar comes into being with its leaf; a deleted section's bars go, and when
        // they hold notes a caution box asks first, Cancel putting the sketch back.
        RunOnStaThread(() =>
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1) { Title = "Opus 6" };
            string? asked = null;
            bool answer = false;
            int written = 0;
            var view = new SketchView { DeleteBarsAskOverride = text => { asked = text; return answer; } };
            view.ScoreWritten += (_, _) => written++;
            var window = new Window
            {
                Content = view,
                Left = -20000, Top = -20000, Width = 1400, Height = 900,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            void Call(string name) => typeof(SketchView)
                .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(view, null);
            string?[] LeafIds() => comp.Measures.Select(m => m.SketchLeafId).ToArray();
            try
            {
                view.SetComposition(comp);
                Pump();

                // Two sections: the composition's one bar goes to A, B gets a new one.
                comp.SketchForm.Members.Add(new FormSection { Label = "A" });
                comp.SketchForm.Members.Add(new FormSection { Label = "B" });
                Call("RefreshSketchBody");
                Call("CommitPendingSketchEdit");
                string aId = comp.SketchForm.Members[0].Id, bId = comp.SketchForm.Members[1].Id;
                Assert.Equal(new[] { aId, bId }, LeafIds());
                Assert.Equal(1, written);
                comp.Measures[1].GetChannelBar(1)!.AddEvent(
                    new ZyNote(0UL, Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE, 62, channel: 1), comp);

                // B deleted, its bar holding a note: asked; Cancel puts B back and keeps the bar.
                comp.SketchForm.Members.RemoveAt(1);
                Call("RefreshSketchBody");
                Assert.NotNull(asked);
                Assert.Contains("deletes B", asked);
                Assert.Contains("notes in bar 2", asked);
                Assert.Equal(new[] { "A", "B" }, comp.SketchForm.Members.Select(m => ((FormSection)m).Label));
                Assert.Equal(bId, comp.SketchForm.Members[1].Id);
                Assert.Equal(new[] { aId, bId }, LeafIds());
                Assert.Single(comp.Measures[1].GetChannelBar(1)!.Events.OfType<ZyNote>());

                // Deleted again, Delete them: the bar goes with its note.
                asked = null;
                answer = true;
                comp.SketchForm.Members.RemoveAt(1);
                Call("RefreshSketchBody");
                Call("CommitPendingSketchEdit");
                Assert.NotNull(asked);
                Assert.Equal(new[] { aId }, LeafIds());

                // Ctrl+Z in the Sketch (D544 first amendment): B is back with its own bar and
                // the note in it; no tie was lost, so no box.
                asked = null;
                string? tiesReport = null;
                view.LostTiesReportSink = text => tiesReport = text;
                Call("UndoSketchEdit");
                Pump();
                Assert.Equal(new[] { aId, bId }, LeafIds());
                Assert.Single(comp.Measures[1].GetChannelBar(1)!.Events.OfType<ZyNote>());
                Assert.Null(tiesReport);
                // Ctrl+Shift+Z: B goes again, asked again since its bar holds a note.
                Call("RedoSketchEdit");
                Assert.NotNull(asked);
                Assert.Equal(new[] { aId }, LeafIds());

                // A tie from A into B, undone by the deletion: Ctrl+Z names it.
                Call("UndoSketchEdit");
                Pump();
                comp.Measures[0].GetChannelBar(1)!.AddEvent(
                    new ZyNote(0UL, Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE, 62, channel: 1) { Tie = TieFlags.Right }, comp);
                comp.Measures[1].GetChannelBar(1)!.Events.OfType<ZyNote>().Single().Tie = TieFlags.Left;
                Call("RedoSketchEdit");
                Assert.Equal(new[] { aId }, LeafIds());
                Call("UndoSketchEdit");
                Pump();
                Assert.Equal(new[] { aId, bId }, LeafIds());
                Assert.NotNull(tiesReport);
                Assert.Contains("B is back", tiesReport);
                Assert.Contains("a tie into bar 2 from the bar before it", tiesReport);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void The_drawer_bars_stand_always_and_follow_the_selection()
    {
        // D484 third amendment: no right-click needed; a click on a member aims both drawers.
        RunOnStaThread(() =>
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "Opus 5" };
            var (form, division, inFour, sub, _, _) = HisExample();
            comp.SketchForm.Members.AddRange(form.Members);
            var view = new SketchView { SignatureMeterSource = () => new[] { new ZyMeter(new TimeSignature(3, 4)) } };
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
                // D484 fourteenth amendment: one bar; the time, key and tempo stand in the
                // voice drawer, right of the channel controls.
                var channelBar = (DropdownBar)view.FindName("ChannelBar");
                Assert.Null(view.FindName("SignatureBar"));
                Assert.Equal(Visibility.Collapsed, channelBar.Visibility);   // no composition: no bar

                view.SetComposition(comp);
                Pump();

                // The bar on screen, rolled shut, aimed at the composition.
                Assert.Equal(Visibility.Visible, channelBar.Visibility);
                Assert.False(channelBar.IsOpen);
                Assert.Contains("Opus 5", channelBar.Title);
                Assert.Same(comp.SketchForm, Aim("_signatureTarget"));
                Assert.Same(comp.SketchForm.ChannelInstantiations, Field<List<int>>(view, "_channelTargetIds"));

                void Select(FormTimelineMember member)
                {
                    var type = typeof(SketchView);
                    const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
                    type.GetField("_atComposition", f)!.SetValue(view, false);
                    type.GetField("_selected", f)!.SetValue(view, member);
                    type.GetMethod("RebuildTimeline", f)!.Invoke(view, null);
                    Pump();
                }
                object? Aim(string field) =>
                    typeof(SketchView).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view);

                // A division selected: both drawers aim at it, and stay rolled as they were.
                Select(division);
                Assert.Same(division, Aim("_signatureTarget"));
                Assert.Same(division, Aim("_channelAim"));
                // D484 fourth amendment: setting no staves of its own, it shows the composition's.
                Assert.Same(comp.SketchForm.ChannelInstantiations, Aim("_channelTargetIds"));
                Assert.Contains("the staves of the whole composition", channelBar.Title);
                Assert.False(channelBar.IsOpen);

                // A section of the division: aimed at it, the composition's staves shown.
                Select(inFour);
                Assert.Same(inFour, Aim("_signatureTarget"));
                Assert.Same(inFour, Aim("_channelAim"));
                Assert.Same(comp.SketchForm.ChannelInstantiations, Aim("_channelTargetIds"));

                // A subsection: the signatures aim at it; it holds no staves of its own and
                // shows those it has, its controls dead.
                Select(sub);
                Assert.Same(sub, Aim("_signatureTarget"));
                Assert.Same(comp.SketchForm.ChannelInstantiations, Aim("_channelTargetIds"));
                Assert.Contains("holds no staves of its own", channelBar.Title);
                Assert.False(((FrameworkElement)view.FindName("ChannelGroup")).IsEnabled);
                // The time, key and tempo beside the dead channel controls stay live.
                Assert.True(((FrameworkElement)view.FindName("SignatureContent")).IsEnabled);
                Assert.True(((FrameworkElement)view.FindName("SigOwnTimeCheck")).IsEnabled);

                // Rolled open, the drawer shows the subsection's time, key and tempo; rolled
                // shut, the bar stays on screen with its aim.
                channelBar.IsOpen = true;
                Pump();
                Assert.Equal(Visibility.Visible, ((FrameworkElement)view.FindName("SigOwnTimeCheck")).Visibility);
                channelBar.IsOpen = false;
                Pump(40);
                Assert.Equal(Visibility.Visible, channelBar.Visibility);
                Assert.Same(sub, Aim("_signatureTarget"));

                // A section selected again: the channel controls come alive.
                Select(inFour);
                Assert.True(((FrameworkElement)view.FindName("ChannelGroup")).IsEnabled);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void The_drawer_sets_the_composition_and_a_member_and_a_member_follows_until_ticked()
    {
        RunOnStaThread(() =>
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "Opus 3" };
            var (form, division, inFour, sub, other, _) = HisExample();
            comp.SketchForm.Members.AddRange(form.Members);
            var view = new SketchView
            {
                SignatureMeterSource = () => new[]
                {
                    new ZyMeter(new TimeSignature(2, 2)), new ZyMeter(new TimeSignature(3, 4)),
                    new ZyMeter(new TimeSignature(6, 8)),
                },
            };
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

                // The composition block's right-click: channels, then the signatures.
                var block = Field<FrameworkElement>(view, "_compositionBlockElement");
                block.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right)
                {
                    RoutedEvent = UIElement.MouseRightButtonUpEvent,
                });
                Pump();
                var items = OpenMenuItems();
                // (D494 first amendment: no Write to the Score entry; Create Score is a button.)
                Assert.Equal(new[] { "Add/Edit Channels", "Style, Time, Key and Tempo" },
                    items.Select(i => i.Header as string).ToArray());
                var item = items[1];
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                ((ContextMenu)ItemsControl.ItemsControlFromItemContainer(item)).IsOpen = false;
                Pump();

                // D484 fourteenth amendment: the entry opens the voice drawer, whose time,
                // key and tempo stand right of its channel controls.
                var bar = (DropdownBar)view.FindName("ChannelBar");
                Assert.True(bar.IsOpen);
                var ownTime = (CheckBox)view.FindName("SigOwnTimeCheck");
                var ownKey = (CheckBox)view.FindName("SigOwnKeyCheck");
                var meters = (DropList)view.FindName("SigMeterList");
                var letters = (DropList)view.FindName("SigLetterList");
                var modes = (DropList)view.FindName("SigModeList");
                Assert.Equal(Visibility.Visible, bar.Visibility);
                Assert.Contains("Opus 3", bar.Title);
                // The composition carries no box; its lists are live; it starts in 4/4.
                Assert.Equal(Visibility.Hidden, ownTime.Visibility);
                Assert.True(meters.IsEnabled);
                Assert.Equal("4/4", ((MeterChoice)meters.SelectedItem).Display);
                Assert.Equal("C", letters.SelectedItem);

                // 2/2 picked for the composition.
                meters.SelectedIndex = MeterIndex(meters, 2, 2);
                Assert.Equal("2/2", comp.SketchForm.TimeSignature!.Numbers);
                Assert.Null(comp.SketchForm.KeySignature);

                // Aimed at the division's other section: it follows the division (3/4).
                Call(view, "OpenSignatureDrawer", other, "B");
                Assert.Equal(Visibility.Visible, ownTime.Visibility);
                Assert.False(ownTime.IsChecked);
                Assert.False(meters.IsEnabled);
                Assert.Equal("3/4", ((MeterChoice)meters.SelectedItem).Display);
                Assert.Equal("follows Exposition", ((TextBlock)view.FindName("SigTimeSourceText")).Text);
                Assert.Equal("follows the composition (its starting value)", ((TextBlock)view.FindName("SigKeySourceText")).Text);

                // Ticked: it takes the 3/4 it followed as its own (a copy), then 6/8.
                ownTime.IsChecked = true;
                Assert.Equal("3/4", other.TimeSignature!.Numbers);
                Assert.NotSame(division.TimeSignature, other.TimeSignature);
                Assert.True(meters.IsEnabled);
                meters.SelectedIndex = MeterIndex(meters, 6, 8);
                Assert.Equal("6/8", other.TimeSignature!.Numbers);
                Assert.Equal("3/4", division.TimeSignature!.Numbers);

                // Its key ticked and set to E minor; the subsection elsewhere is untouched.
                ownKey.IsChecked = true;
                letters.SelectedIndex = Array.IndexOf(KeySignatureSpelling.Letters, "E");
                modes.SelectedIndex = 1;
                Assert.Equal("E minor", other.KeySignature!.Name);
                Assert.Null(sub.KeySignature);
                Assert.Equal("C major", SketchSignatures.KeyAt(comp.SketchForm, sub).Value.Name);

                // D487 second amendment: a mode picked — Hypodorian on E is E Dorian, plagal.
                Assert.Equal(16, modes.Items.Count);
                modes.SelectedItem = "Hypodorian";
                Assert.Equal("Dorian", other.KeySignature!.Mode);
                Assert.True(other.KeySignature.Plagal);
                Assert.Equal("E Hypodorian", other.KeySignature.Name);
                // Refilled from what is stored, the list still reads Hypodorian.
                Call(view, "RefreshSignaturePanel");
                Assert.Equal("Hypodorian", modes.SelectedItem);

                // The initial tempo: followed (the composition's own tempo) until ticked.
                var ownTempo = (CheckBox)view.FindName("SigOwnTempoCheck");
                var tempoBox = (TextBox)view.FindName("SigTempoBox");
                Assert.False(ownTempo.IsChecked);
                Assert.False(tempoBox.IsEnabled);
                Assert.Equal(comp.Tempo.ToString(), tempoBox.Text);
                ownTempo.IsChecked = true;
                Assert.Equal(comp.Tempo, other.InitialTempo!.CrotchetsPerMinute);
                tempoBox.Text = "88";
                Call(view, "CommitSignatureTempo");
                Assert.Equal(88, other.InitialTempo!.CrotchetsPerMinute);
                tempoBox.Text = "1000";
                Call(view, "CommitSignatureTempo");
                // D487 fifth amendment: the score's tempo line holds 40 to 208.
                Assert.Equal(208, other.InitialTempo!.CrotchetsPerMinute);
                Assert.Equal("208", tempoBox.Text);
                tempoBox.Text = "";
                Call(view, "CommitSignatureTempo");
                Assert.Equal(208, other.InitialTempo!.CrotchetsPerMinute);
                Assert.Equal("208", tempoBox.Text);
                Assert.Null(division.InitialTempo);

                // At the composition, the box holding its own tempo unchanged sets nothing.
                Call(view, "OpenSignatureDrawer", comp.SketchForm, "Opus 3");
                Assert.True(tempoBox.IsEnabled);
                Call(view, "CommitSignatureTempo");
                Assert.Null(comp.SketchForm.InitialTempo);
                tempoBox.Text = "100";
                Call(view, "CommitSignatureTempo");
                Assert.Equal(100, comp.SketchForm.InitialTempo!.CrotchetsPerMinute);
                Call(view, "OpenSignatureDrawer", other, "B");

                // D74 second amendment: the drawer has no Length line any more.
                Assert.Null(view.FindName("SigBarsBox"));
                Assert.StartsWith("Voice / Surface Channel Creation — B", bar.Title);
                // The channel controls turned to the same level.
                Assert.Same(other, Field<object?>(view, "_channelAim"));

                // D484 fourteenth amendment: Delete pressed in the time, key and tempo takes
                // out no staff and deletes no block.
                Call(view, "AddChannelAtTarget", ClefType.TrebleG);
                var channelList = (ListBox)view.FindName("ChannelListBox");
                channelList.SelectedIndex = 0;
                int staves = channelList.Items.Count;
                int sections = division.Sections.Count;
                var source = PresentationSource.FromVisual(meters)!;
                var delete = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, System.Windows.Input.Key.Delete)
                {
                    RoutedEvent = Keyboard.PreviewKeyDownEvent,
                };
                meters.RaiseEvent(delete);
                Assert.True(delete.Handled);
                Assert.Equal(staves, channelList.Items.Count);
                Assert.Equal(sections, division.Sections.Count);
                Call(view, "RestChannelInitPanel");

                // Cleared: it follows the division again.
                ownTime.IsChecked = false;
                Assert.Null(other.TimeSignature);
                Assert.Equal("3/4", ((MeterChoice)meters.SelectedItem).Display);

                // A member deleted while aimed at: the bar stays on screen (D484 third
                // amendment) and the drawer turns to what is selected, here the composition.
                division.Sections.Remove(other);
                Call(view, "RebuildTimeline");
                Assert.Equal(Visibility.Visible, bar.Visibility);
                Assert.Same(comp.SketchForm, Field<object?>(view, "_signatureTarget"));
            }
            finally { window.Close(); }
        });
    }
}
