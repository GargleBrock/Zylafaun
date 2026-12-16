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
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Editing;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D484 fourth amendment (his words 2026-11-14): a level's staves stand in every level inside
/// it that sets none of its own; a division by default has the same staves throughout, and a
/// section in it may change them; on a composition of sections only, staves added to a section
/// go to every section or to that section only; staves added to a level may be applied to all
/// the levels inside it.
/// </summary>
public class SketchStavesTests
{
    private static (FormDefinition Form, FormSection First, FormSection Second) TwoSections()
    {
        var first = new FormSection { Label = "Section 1" };
        var second = new FormSection { Label = "Section 2" };
        return (new FormDefinition { Members = { first, second } }, first, second);
    }

    private static (FormDefinition Form, FormDivision Division, FormSection A, FormSection Sub, FormSection B, FormSection Coda) WithDivision()
    {
        var sub = new FormSection { Label = "a" };
        var a = new FormSection { Label = "A", Subsections = { sub } };
        var b = new FormSection { Label = "B" };
        var division = new FormDivision { Label = "Exposition", Sections = { a, b } };
        var coda = new FormSection { Label = "Coda" };
        return (new FormDefinition { Members = { division, coda } }, division, a, sub, b, coda);
    }

    [Fact]
    public void Sections_only_every_section_gives_both_sections_the_same_staves()
    {
        var (form, first, second) = TwoSections();

        // His polyF: two treble and two bass added on the first section, for every section.
        foreach (int id in new[] { 1, 2, 3, 4 }) SketchStaves.Add(form, first, id, everySection: true);

        Assert.Equal(new[] { 1, 2, 3, 4 }, form.ChannelInstantiations);
        Assert.Same(form, SketchStaves.At(form, first).Owner);
        Assert.Same(form, SketchStaves.At(form, second).Owner);
        Assert.False(SketchStaves.SetsOwn(first));
        Assert.False(SketchStaves.SetsOwn(second));
    }

    [Fact]
    public void This_section_only_starts_the_section_s_own_staves_from_those_it_had()
    {
        var (form, first, second) = TwoSections();
        foreach (int id in new[] { 1, 2, 3, 4 }) SketchStaves.Add(form, first, id, everySection: true);

        // A fifth voice for the second section only: it keeps the four and adds the fifth.
        SketchStaves.Add(form, second, 5, everySection: false);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, SketchStaves.At(form, second).Ids);
        Assert.Same(second, SketchStaves.At(form, second).Owner);
        Assert.Equal(new[] { 1, 2, 3, 4 }, SketchStaves.At(form, first).Ids);

        // One taken out of the first section only.
        SketchStaves.Remove(form, first, 1, everySection: false);
        Assert.Equal(new[] { 2, 3, 4 }, SketchStaves.At(form, first).Ids);
        Assert.Contains(1, SketchStaves.At(form, second).Ids);

        // Every section now reaches both sections' own lists, and the composition's.
        SketchStaves.Add(form, first, 6, everySection: true);
        Assert.Contains(6, form.ChannelInstantiations);
        Assert.Contains(6, first.ChannelInstantiations);
        Assert.Contains(6, second.ChannelInstantiations);
        SketchStaves.Remove(form, second, 2, everySection: true);
        Assert.DoesNotContain(2, form.ChannelInstantiations);
        Assert.DoesNotContain(2, first.ChannelInstantiations);
        Assert.DoesNotContain(2, second.ChannelInstantiations);
    }

    [Fact]
    public void A_section_emptied_for_itself_only_holds_no_staves_rather_than_following_again()
    {
        var (form, first, second) = TwoSections();
        SketchStaves.Add(form, first, 1, everySection: true);

        SketchStaves.Remove(form, second, 1, everySection: false);
        Assert.Empty(SketchStaves.At(form, second).Ids);
        Assert.Same(second, SketchStaves.At(form, second).Owner);
        Assert.True(second.SetsOwnStaves);
        Assert.Equal(new[] { 1 }, SketchStaves.At(form, first).Ids);

        // The undo snapshot carries it.
        var pool = new ChannelResourcePool();
        string snapshot = SketchFormSnapshot.Capture(form, pool);
        second.SetsOwnStaves = false;
        Assert.True(SketchFormSnapshot.RestoreInto(form, pool, snapshot));
        Assert.True(((FormSection)form.Members[1]).SetsOwnStaves);
    }

    [Fact]
    public void A_division_s_staves_stand_in_all_its_sections_and_a_section_may_change_them()
    {
        var (form, division, a, sub, b, coda) = WithDivision();

        // Added on the division: every section of it has them; the subsection has its section's.
        SketchStaves.Add(form, division, 1, everySection: true);
        SketchStaves.Add(form, division, 2, everySection: true);
        Assert.Equal(new[] { 1, 2 }, division.ChannelInstantiations);
        Assert.Same(division, SketchStaves.At(form, a).Owner);
        Assert.Same(division, SketchStaves.At(form, b).Owner);
        Assert.Same(division, SketchStaves.At(form, sub).Owner);
        // The section outside the division has the composition's: none.
        Assert.Empty(SketchStaves.At(form, coda).Ids);

        // Added on section A, every section: the division gets it, so B has it too.
        SketchStaves.Add(form, a, 3, everySection: true);
        Assert.Equal(new[] { 1, 2, 3 }, division.ChannelInstantiations);
        Assert.Same(division, SketchStaves.At(form, b).Owner);

        // A changes its own: one taken out for A only.
        SketchStaves.Remove(form, a, 2, everySection: false);
        Assert.Equal(new[] { 1, 3 }, SketchStaves.At(form, a).Ids);
        Assert.Equal(new[] { 1, 3 }, SketchStaves.At(form, sub).Ids);
        Assert.Equal(new[] { 1, 2, 3 }, SketchStaves.At(form, b).Ids);

        // On the division, applied to all its sections: A's own list gets it too.
        SketchStaves.Add(form, division, 4, everySection: true);
        Assert.Contains(4, SketchStaves.At(form, a).Ids);
        Assert.Contains(4, SketchStaves.At(form, b).Ids);

        // On the division only: A, having its own, is left as it is; B follows.
        SketchStaves.Add(form, division, 5, everySection: false);
        Assert.DoesNotContain(5, SketchStaves.At(form, a).Ids);
        Assert.Contains(5, SketchStaves.At(form, b).Ids);
    }

    [Fact]
    public void A_division_that_followed_the_composition_keeps_its_staves_when_it_sets_its_own()
    {
        var (form, division, a, _, b, coda) = WithDivision();
        SketchStaves.Add(form, null, 1, everySection: true);
        Assert.Same(form, SketchStaves.At(form, b).Owner);
        Assert.Equal(new[] { 1 }, SketchStaves.At(form, coda).Ids);

        // Section A, every section: made on its division, which starts from the composition's.
        SketchStaves.Add(form, a, 2, everySection: true);
        Assert.Equal(new[] { 1, 2 }, division.ChannelInstantiations);
        Assert.Equal(new[] { 1, 2 }, SketchStaves.At(form, b).Ids);
        Assert.Equal(new[] { 1 }, SketchStaves.At(form, coda).Ids);

        // The composition, every division and section: the division's own list gets it too.
        SketchStaves.Add(form, null, 3, everySection: true);
        Assert.Contains(3, division.ChannelInstantiations);
        Assert.Contains(3, SketchStaves.At(form, coda).Ids);

        // The composition only: the division, having its own, is left as it is.
        SketchStaves.Add(form, null, 4, everySection: false);
        Assert.DoesNotContain(4, SketchStaves.At(form, a).Ids);
        Assert.Contains(4, SketchStaves.At(form, coda).Ids);

        // The section beside the division, every section: the whole composition.
        Assert.Same(form, SketchStaves.EverySectionLevel(form, coda));
    }

    [Fact]
    public void A_subsection_never_takes_a_change()
    {
        var (form, _, a, sub, _, _) = WithDivision();
        Assert.Null(SketchStaves.EverySectionLevel(form, sub));
        SketchStaves.Add(form, sub, 1, everySection: true);
        SketchStaves.Add(form, sub, 2, everySection: false);
        Assert.Empty(sub.ChannelInstantiations);
        Assert.False(sub.SetsOwnStaves);
        Assert.Empty(SketchStaves.At(form, a).Ids);
    }

    // ── The drawer ───────────────────────────────────────────────────────────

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

    [Fact]
    public void The_drawer_gives_both_sections_the_same_four_voices_and_one_more_to_one_section_only()
    {
        RunOnStaThread(() =>
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "polyF" };
            var (form, first, second) = TwoSections();
            comp.SketchForm.Members.AddRange(form.Members);
            var view = new SketchView();
            int voicesChanged = 0;
            view.VoicesChanged += (_, _) => voicesChanged++;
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
                const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(SketchView);
                void Select(FormTimelineMember member)
                {
                    type.GetField("_atComposition", f)!.SetValue(view, false);
                    type.GetField("_selected", f)!.SetValue(view, member);
                    type.GetMethod("RebuildTimeline", f)!.Invoke(view, null);
                    Pump();
                }
                void Add(ClefType clef) => type.GetMethod("AddChannelAtTarget", f)!.Invoke(view, new object[] { clef });
                List<int>? Shown() => (List<int>?)type.GetField("_channelTargetIds", f)!.GetValue(view);
                var toggle = (Button)view.FindName("ChannelScopeToggle");
                var bar = (DropdownBar)view.FindName("ChannelBar");
                var list = (ListBox)view.FindName("ChannelListBox");

                // Section 1 selected: the button reads Every section, the starting state.
                Select(first);
                Assert.Equal(Visibility.Visible, toggle.Visibility);
                Assert.Equal("Every section", toggle.Content);
                Assert.Equal(SplitBorderToggleState.Initial, SplitBorderToggle.GetState(toggle));

                Add(ClefType.TrebleG);
                Add(ClefType.TrebleG);
                Add(ClefType.BassF);
                Add(ClefType.BassF);
                Assert.Equal(4, comp.SketchForm.ChannelInstantiations.Count);
                Assert.Equal(4, list.Items.Count);
                // Each voice added tells the main window, which tells the Piano Roll.
                Assert.Equal(4, voicesChanged);
                Assert.Contains("the staves of the whole composition", bar.Title);

                // Section 2 has the same four; the score has four staves.
                Select(second);
                Assert.Equal(comp.SketchForm.ChannelInstantiations, Shown());
                Assert.Equal(4, list.Items.Count);
                Assert.Equal(4, comp.ChannelMetadata.Values.Count(c => c.IsSurface));

                // This section only: a fifth voice in Section 2 alone.
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal("This section only", toggle.Content);
                Assert.Equal(SplitBorderToggleState.Alternate, SplitBorderToggle.GetState(toggle));
                Add(ClefType.AltoC);
                Assert.Equal(5, second.ChannelInstantiations.Count);
                Assert.Equal(5, list.Items.Count);
                Assert.DoesNotContain("the staves of", bar.Title);
                Assert.Equal(5, comp.ChannelMetadata.Values.Count(c => c.IsSurface));

                // Back on Section 1: its four, and the button back at Every section.
                Select(first);
                Assert.Equal(4, list.Items.Count);
                Assert.Equal("Every section", toggle.Content);

                // On the undivided composition's own rectangle the button is not shown.
                type.GetField("_atComposition", f)!.SetValue(view, true);
                type.GetField("_selected", f)!.SetValue(view, null);
                type.GetMethod("RebuildTimeline", f)!.Invoke(view, null);
                Pump();
                Assert.Equal(Visibility.Visible, toggle.Visibility);   // it holds sections
                Assert.Equal("Every section", toggle.Content);
                Assert.True(toggle.IsEnabled);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void On_an_undivided_composition_the_button_stands_greyed_until_a_section_is_added()
    {
        RunOnStaThread(() =>
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "polyo" };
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
                var toggle = (Button)view.FindName("ChannelScopeToggle");

                // D484 fifth amendment: on screen, greyed and dead, not hidden.
                Assert.Equal(Visibility.Visible, toggle.Visibility);
                Assert.False(toggle.IsEnabled);
                Assert.Equal(SurfaceChannelInitializationControl.DisabledOpacity, toggle.Opacity);
                Assert.Equal("Every section", toggle.Content);

                // A section added: the next rebuild brings it alive, aimed still at the composition.
                comp.SketchForm.Members.Add(new FormSection { Label = "Section 1" });
                typeof(SketchView).GetMethod("RebuildTimeline", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, null);
                Pump();
                Assert.True(toggle.IsEnabled);
                Assert.Equal(1.0, toggle.Opacity);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void A_sketch_change_marks_the_composition_unsaved_but_opening_it_does_not()
    {
        RunOnStaThread(() =>
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "hypododo" };
            var (form, _, _, _, _, _) = WithDivision();   // a division whose weight is still unset
            comp.SketchForm.Members.AddRange(form.Members);
            // D544: a file saved since holds each leaf's bars already.
            Zylafaun.Services.Editing.SketchLeafBars.Apply(comp, comp.SketchForm);
            comp.MarkSaved();   // as a file just opened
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
                Assert.False(comp.HasUnsavedChanges, "binding the sketch is not an edit");

                // A time signature given to a section: unsaved, so closing warns.
                ((FormDivision)comp.SketchForm.Members[0]).Sections[0].TimeSignature =
                    new SketchTimeSignature { BeatsPerMeasure = 3, BeatUnit = 4 };
                typeof(SketchView).GetMethod("RecordSketchEditIfChanged", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, null);
                Assert.True(comp.HasUnsavedChanges);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>D484 eleventh amendment (2026-11-22): the lane still folds, but holds no
    /// chant-mode buttons and no Octave offset list; a voice whose staff starts in a mode keeps
    /// its own clef, and its row shows the clef sign with the mode's letter after it, where a
    /// key signature stands.</summary>
    [Fact]
    public void The_lane_folds_holds_no_mode_buttons_and_a_mode_voice_keeps_its_clef_with_the_letter_after_it()
    {
        RunOnStaThread(() =>
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "chant" };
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

                // D484 sixth amendment: the lane folds onto further lines. Eleventh: no mode
                // buttons, no Octave offset list.
                var lane = Assert.IsType<WrapPanel>(view.FindName("ChannelEditLane"));
                var buttons = lane.Children.OfType<Button>().ToList();
                Assert.DoesNotContain(buttons, b => b.Name.EndsWith("ModeClef", StringComparison.Ordinal));
                Assert.Empty(lane.Children.OfType<StackPanel>()
                    .SelectMany(p => p.Children.OfType<Zylafaun.Views.Controls.DropList>()));

                // A bass voice in Hypophrygian (the idiom's mode, seventh amendment): its clef
                // stays the bass clef; the row shows the mark P with P beneath, and no clef above.
                var attribute = new ZyAttribute { Name = "Mode", AttributeType = AttributeType.Idiomatic };
                attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Hypophrygian" });
                comp.Idioms[0].Name = "Modal";
                comp.Idioms[0].Idiom = Zylafaun.Models.Pitch.IdiomDefaults.DefaultCMajorLike();
                comp.Idioms[0].Attributes.TryAdd(attribute);
                ((Button)view.FindName("BaseClef")).RaiseEvent(
                    new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                var resource = comp.ChannelResources.Find(Assert.Single(comp.SketchForm.ChannelInstantiations))!;
                Assert.Equal(ClefType.BassF, resource.ClefType);

                var list = (ListBox)view.FindName("ChannelListBox");
                object row = Assert.Single(list.Items.Cast<object>());
                string Text(string property) => (string)row.GetType().GetProperty(property)!.GetValue(row)!;
                Assert.Equal("P", Text("ModeLetter"));
                Assert.Equal("P", Text("ModeSubscript"));
                Assert.Null(row.GetType().GetProperty("ModeSuperscript"));
                Assert.Null(row.GetType().GetProperty("ClefSignVisibility"));   // the clef sign always stands
                Assert.Equal(Visibility.Visible, row.GetType().GetProperty("ModeMarkVisibility")!.GetValue(row));
                Assert.Equal(ClefType.BassF, row.GetType().GetProperty("ClefType")!.GetValue(row));
            }
            finally { window.Close(); }
        });
    }

    /// <summary>D484 seventh amendment: a voice added by a plain clef button starts in the mode
    /// the composition's idiom names; a percussion voice takes none; with no mode named, none.</summary>
    [Fact]
    public void A_plain_clef_button_makes_a_voice_in_the_mode_the_idiom_names()
    {
        RunOnStaThread(() =>
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "modal" };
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
                void Press(string name) => ((Button)view.FindName(name)).RaiseEvent(
                    new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                ChantModeSignature? ModeOfStaff(int resourceId)
                {
                    var staff = comp.ChannelMetadata.Values.Single(c => c.IsSurface
                        && c.Parameters.TryGetValue("ChannelResourceId", out var v) && v is int id && id == resourceId);
                    return comp.ChannelKeySignatureAt(staff.ChannelIndex, comp.Measures[0].StartTime)?.Signature as ChantModeSignature;
                }

                // The idiom names Hypophrygian: the first voice starts in it, on E.
                var attribute = new ZyAttribute { Name = "Mode", AttributeType = AttributeType.Idiomatic };
                attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Hypophrygian" });
                comp.Idioms[0].Name = "Modal";
                comp.Idioms[0].Idiom = Zylafaun.Models.Pitch.IdiomDefaults.DefaultCMajorLike();
                comp.Idioms[0].Attributes.TryAdd(attribute);
                Press("BaseClef");
                var mode = ModeOfStaff(comp.SketchForm.ChannelInstantiations[0]);
                Assert.NotNull(mode);
                Assert.Equal(ChantMode.Phrygian, mode!.Mode);
                Assert.Equal(ModeAmbitus.Plagal, mode.Ambitus);
                Assert.Equal(2, mode.TonicLetter);   // E
                Assert.Equal(ClefType.BassF, comp.ChannelResources.Find(comp.SketchForm.ChannelInstantiations[0])!.ClefType);

                // D408 seventh amendment: the next voice shares its fellows' mode, in the clef pressed.
                Press("TrebleClef");
                Assert.Equal(mode, ModeOfStaff(comp.SketchForm.ChannelInstantiations[1]));
                Assert.Equal(ClefType.TrebleG, comp.ChannelResources.Find(comp.SketchForm.ChannelInstantiations[1])!.ClefType);

                // A percussion voice takes no mode.
                Press("PrecussionClef");
                Assert.Null(ModeOfStaff(comp.SketchForm.ChannelInstantiations[2]));

                // Where the fellows stand in no mode, a new voice takes none either, whatever
                // the idiom names: the staves of a modal piece share one mode.
                var plain = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "plain" };
                view.SetComposition(plain);
                Pump();
                Press("BaseClef");
                plain.Idioms[0].Name = "Modal";
                plain.Idioms[0].Idiom = Zylafaun.Models.Pitch.IdiomDefaults.DefaultCMajorLike();
                plain.Idioms[0].Attributes.TryAdd(attribute);
                Press("TrebleClef");
                comp = plain;
                Assert.Null(ModeOfStaff(plain.SketchForm.ChannelInstantiations[1]));

                // D408 eighth amendment: an idiom naming Aeolian gives its first voice that mode, on A.
                var aeolian = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2) { Title = "aeolian" };
                view.SetComposition(aeolian);
                Pump();
                var aeolianMode = new ZyAttribute { Name = "Mode", AttributeType = AttributeType.Idiomatic };
                aeolianMode.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Aeolian" });
                aeolian.Idioms[0].Name = "Modal";
                aeolian.Idioms[0].Idiom = Zylafaun.Models.Pitch.IdiomDefaults.DefaultCMajorLike();
                aeolian.Idioms[0].Attributes.TryAdd(aeolianMode);
                Press("TrebleClef");
                var voice = aeolian.ChannelMetadata.Values.Single(c => c.IsSurface
                    && c.Parameters.TryGetValue("ChannelResourceId", out var v) && v is int id
                    && id == aeolian.SketchForm.ChannelInstantiations[0]);
                Assert.Equal(new GlareanModeSignature(5, 0, GlareanMode.Aeolian, ModeAmbitus.Authentic),
                    aeolian.ChannelKeySignatureAt(voice.ChannelIndex, aeolian.Measures[0].StartTime)?.Signature);
            }
            finally { window.Close(); }
        });
    }
}
