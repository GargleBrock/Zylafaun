using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Attributes;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// The styles assigned in the Sketch (D599, his order 2026-12-23, and its first amendment the same
/// day): at the top of the drawer where time signatures and keys are set; "once the idiom style has
/// been defined in composition initialization, the idiom can remain tacit, and we'll deal with the
/// style name"; with one style only, "these controls are not needed. The style just needs to be
/// asserted in a label". What the Sketch sets stands in the score (<see cref="StyleChangesTests"/>).
/// </summary>
public class SketchStylesTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    internal const int Modal = 0, Free = 1, Josquin = 2;

    internal static Idiom Of(Syntax kind, params int[] pitchClasses) =>
        IdiomDefaults.Create(pitchClasses.ToImmutableArray(), IdiomOrigin.Unknown(), kind);

    internal static void Define(Composition score, int id, string typed, string style, Idiom idiom, double weight)
    {
        var record = score.Idioms[id];
        record.Name = typed;
        record.StyleName = style;
        record.Idiom = idiom;
        record.Weight = weight;
        record.CreatedAt = new DateTime(2026, 12, 23).AddMinutes(id);
        score.Idioms.RecalculateOrders();
    }

    internal static readonly int[] White = { 0, 2, 4, 5, 7, 9, 11 };
    internal static readonly int[] All = Enumerable.Range(0, 12).ToArray();

    /// <summary>
    /// Eight bars of 4/4 and three voices: division "One" holding sections A (bars 1-2) and B
    /// (3-4), then section C (5-8).
    /// </summary>
    internal static (Composition Score, FormDivision One, FormSection A, FormSection B, FormSection C) Sketched(int styles = 2)
    {
        var score = new Composition(surfaceChannelCount: 0, initialMeasureCount: 8) { Title = "Two styles" };
        if (styles > 0) Define(score, Modal, "Mine", "Palestrina", Of(Syntax.DiatonicModalTempered, White), 0.8);
        if (styles > 1) Define(score, Free, "Loose", "Free Chromaticism", Of(Syntax.Chromaticism, All), 0.5);
        if (styles > 2) Define(score, Josquin, "Earlier", "Josquin", Of(Syntax.DiatonicModalTempered, White), 0.2);
        foreach (string name in new[] { "Soprano", "Alto", "Bass" })
            score.SketchForm.ChannelInstantiations.Add(score.ChannelResources.Add(new ChannelResource { Name = name }).Id);
        score.SyncSurfaceChannelsToInstantiations();

        var a = new FormSection { Label = "A" };
        var b = new FormSection { Label = "B" };
        var c = new FormSection { Label = "C" };
        var one = new FormDivision { Label = "One", Sections = { a, b } };
        score.SketchForm.Members.Add(one);
        score.SketchForm.Members.Add(c);
        var leaves = new[] { a, a, b, b, c, c, c, c };
        for (int i = 0; i < leaves.Length; i++) score.Measures[i].SketchLeafId = leaves[i].Id;
        return (score, one, a, b, c);
    }

    /// <summary>An edit of the Sketch, and what it changes written into the score, as the Sketch does it.</summary>
    internal static void Edit(Composition score, Action edit)
    {
        var stood = SketchStyleMirror.Take(score);
        edit();
        SketchStyleMirror.ToScore(score, stood);
    }

    internal static void Set(Composition score, FormTimelineMember? level, int style) =>
        Edit(score, () => Assert.True(SketchStyles.Set(score.SketchForm, level, style, score.Idioms)));

    internal static void SetVoice(Composition score, FormTimelineMember? level, string voice, int style) =>
        Edit(score, () => Assert.True(SketchStyles.SetVoice(score.SketchForm, level, Voice(score, voice), style, score.Idioms)));

    internal static int Voice(Composition score, string name) => score.ChannelResources.Resources.Single(r => r.Name == name).Id;

    internal static int Channel(Composition score, string name) =>
        score.ChannelMetadata.Values.Single(m => ScoreStyles.VoiceOf(score, m.ChannelIndex) == Voice(score, name)).ChannelIndex;

    internal static string? InForce(Composition score, string voice, int bar) => At(score, voice, (ulong)(bar - 1) * W);

    internal static string? At(Composition score, string voice, ulong at) =>
        ScoreStyles.InForce(score, Channel(score, voice), at) is { } style ? ScoreStyles.NameOf(style, score.Idioms) : null;

    // ---------------------------------------------------------------- the assignment

    [Fact]
    public void One_style_stands_everywhere_with_nothing_assigned()
    {
        var (score, one, a, _, c) = Sketched(styles: 1);
        foreach (var level in new FormTimelineMember?[] { null, one, a, c })
        {
            var standing = SketchStyles.At(score.SketchForm, level, score.Idioms);
            Assert.Equal(Modal, standing!.Value.Value.Style);
            Assert.Null(standing.Value.Owner);
        }
        for (int bar = 1; bar <= 8; bar++) Assert.Equal("Palestrina", InForce(score, "Alto", bar));

        var only = Assert.Single(ScoreStyles.Stretches(score));
        Assert.Null(only.Span);
        Assert.Null(only.Channels);
        // No block shows a style that could be no other.
        var shown = ScoreStyles.Shown(score, score.SketchForm);
        Assert.Null(shown.Composition);
        Assert.Empty(shown.Members);
    }

    [Fact]
    public void With_no_style_defined_none_stands()
    {
        var (score, _, a, _, _) = Sketched(styles: 0);
        Assert.Null(SketchStyles.At(score.SketchForm, a, score.Idioms));
        Assert.Null(ScoreStyles.InForce(score, Channel(score, "Alto"), 0));
        Assert.Empty(ScoreStyles.Stretches(score));
        Assert.False(SketchStyles.Set(score.SketchForm, a, Modal, score.Idioms));
        Assert.Null(a.Style);
    }

    [Fact]
    public void Of_several_styles_the_one_of_greatest_weight_stands_until_one_is_assigned()
    {
        var (score, _, a, _, _) = Sketched();
        Assert.Equal("Palestrina", SketchStyles.Starting(score.Idioms)!.StyleName);
        score.Idioms[Free].Weight = 0.9;
        Assert.Equal("Free Chromaticism", SketchStyles.Starting(score.Idioms)!.StyleName);
        Assert.Equal(Free, SketchStyles.At(score.SketchForm, a, score.Idioms)!.Value.Value.Style);
        // The same weight: the earliest installed.
        score.Idioms[Modal].Weight = 0.9;
        Assert.Equal("Palestrina", SketchStyles.Starting(score.Idioms)!.StyleName);
    }

    [Fact]
    public void Alternating_a_level_s_own_style_covers_it_and_everything_inside_it()
    {
        var (score, one, a, b, c) = Sketched(styles: 3);
        Set(score, one, Free);
        Set(score, b, Josquin);

        Assert.Same(one, SketchStyles.At(score.SketchForm, a, score.Idioms)!.Value.Owner);
        Assert.Equal(new[] { "Free Chromaticism", "Free Chromaticism", "Josquin", "Josquin", "Palestrina", "Palestrina", "Palestrina", "Palestrina" },
            Enumerable.Range(1, 8).Select(bar => InForce(score, "Alto", bar)).ToArray());
        Assert.Equal(new[] { "Free Chromaticism 1-2", "Josquin 3-4", "Palestrina 5-8" },
            ScoreStyles.Stretches(score).Select(s => $"{ScoreStyles.NameOf(s.Style, score.Idioms)} {s.FirstMeasure}-{s.LastMeasure}").ToArray());

        // A style no longer defined is passed over, and what stood before it goes on.
        score.Idioms[Josquin].Clear();
        Assert.Equal("Free Chromaticism", InForce(score, "Alto", 3));
        Assert.Null(c.Style);
    }

    [Fact]
    public void Overlapping_some_voices_stand_in_one_style_while_others_stand_in_another()
    {
        var (score, _, a, _, _) = Sketched();
        SetVoice(score, a, "Bass", Free);

        Assert.Equal("Palestrina", InForce(score, "Soprano", 1));
        Assert.Equal("Palestrina", InForce(score, "Alto", 1));
        Assert.Equal("Free Chromaticism", InForce(score, "Bass", 1));
        // Outside section A the bass is back among the others.
        Assert.Equal("Palestrina", InForce(score, "Bass", 3));

        var stretches = ScoreStyles.Stretches(score);
        var free = Assert.Single(stretches, s => ScoreStyles.NameOf(s.Style, score.Idioms) == "Free Chromaticism");
        Assert.Equal((1, 2), (free.FirstMeasure, free.LastMeasure));
        Assert.Equal(new[] { Channel(score, "Bass") }, free.Channels!.ToArray());

        // The level's style changed: the bass, set apart, keeps its own unless it is that one.
        Set(score, a, Free);
        Assert.Empty(a.Style!.Voices);
        Assert.Equal("Free Chromaticism", InForce(score, "Soprano", 1));

        // Put back in the level's style, a voice is among the rest again.
        SetVoice(score, a, "Alto", Modal);
        Assert.Equal("Palestrina", InForce(score, "Alto", 1));
        SetVoice(score, a, "Alto", Free);
        Assert.Empty(a.Style.Voices);
    }

    [Fact]
    public void What_a_level_sets_starts_as_a_copy_of_what_it_followed()
    {
        var (score, _, a, _, _) = Sketched();
        var form = score.SketchForm;
        SetVoice(score, null, "Bass", Free);
        SetVoice(score, a, "Alto", Free);

        Assert.Equal(2, a.Style!.Voices.Count);
        Assert.Single(form.Style!.Voices);
        Assert.Equal("Free Chromaticism", InForce(score, "Bass", 1));
        Assert.Equal("Free Chromaticism", InForce(score, "Alto", 1));
        Assert.Equal("Palestrina", InForce(score, "Alto", 5));
    }

    // ---------------------------------------------------------------- what is kept

    [Fact]
    public void The_assignment_is_saved_with_the_composition_and_taken_back_by_undo()
    {
        var (score, _, a, _, _) = Sketched();
        string before = SketchFormSnapshot.Capture(score.SketchForm, score.ChannelResources, score.SketchPalette);
        Set(score, null, Free);
        SetVoice(score, a, "Bass", Modal);
        string after = SketchFormSnapshot.Capture(score.SketchForm, score.ChannelResources, score.SketchPalette);
        Assert.NotEqual(before, after);

        var again = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(score));
        Assert.Equal(ScoreStyles.Standing(score), ScoreStyles.Standing(again));
        Assert.Equal("Palestrina", InForce(again, "Bass", 1));
        Assert.Equal("Free Chromaticism", InForce(again, "Alto", 1));

        Edit(score, () => Assert.True(SketchFormSnapshot.RestoreInto(score.SketchForm, score.ChannelResources, before, score.SketchPalette)));
        Assert.Null(score.SketchForm.Style);
        Assert.Equal("Palestrina", InForce(score, "Alto", 1));
        Edit(score, () => Assert.True(SketchFormSnapshot.RestoreInto(score.SketchForm, score.ChannelResources, after, score.SketchPalette)));
        Assert.Equal(ScoreStyles.Standing(again), ScoreStyles.Standing(score));

        // A composition whose sketch holds nothing but a style is worth saving.
        Assert.True(new FormDefinition { Style = new SketchStyleSetting { Style = Free } }.HoldsAnything);
    }

    [Fact]
    public void A_form_saved_to_the_library_carries_no_styles()
    {
        var (score, one, a, _, _) = Sketched();
        SketchStyles.Set(score.SketchForm, one, Free, score.Idioms);
        SketchStyles.Set(score.SketchForm, a, Modal, score.Idioms);
        score.SketchForm.Name = "Mine";
        string folder = Path.Combine(Path.GetTempPath(), "ZylafaunIdiomForms_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            Assert.True(new FormTemplateStore(folder).Save(score.SketchForm));
            var stored = new FormTemplateStore(folder).Create("Mine")!;
            Assert.Null(stored.Members[0].Style);
            Assert.Null(((FormDivision)stored.Members[0]).Sections[0].Style);
        }
        finally { Directory.Delete(folder, recursive: true); }
        Assert.NotNull(a.Style);   // the composition keeps its own
    }

    // ---------------------------------------------------------------- what follows it

    [Fact]
    public void The_blocks_show_the_style_gold_where_it_begins_and_white_where_it_carries_over()
    {
        var (score, one, a, b, c) = Sketched();
        SetVoice(score, c, "Bass", Free);
        var shown = ScoreStyles.Shown(score, score.SketchForm);

        Assert.Equal(new SketchSettingShown("Palestrina", true), shown.Composition);
        Assert.Equal(new SketchSettingShown("Palestrina", true), shown.Members[one]);
        Assert.Equal(new SketchSettingShown("Palestrina", true), shown.Members[a]);
        Assert.Equal(new SketchSettingShown("Palestrina", false), shown.Members[b]);
        Assert.Equal(new SketchSettingShown("Palestrina + Free Chromaticism", true), shown.Members[c]);

        // It stands first on the line, as it stands first in the drawer.
        var line = SketchView.SignatureLine(new SketchSettingShown("4/4", true), new SketchKeyShown("C major", true),
            new SketchSettingShown("♩ = 96", true), shown.Members[c]);
        Assert.Equal(new[] { "Palestrina + Free Chromaticism", "4/4", "C major", "♩ = 96" }, line.Select(p => p.Text).ToArray());
    }

    [Fact]
    public void A_note_is_spelled_by_the_style_its_voice_stands_in()
    {
        var (score, _, a, _, _) = Sketched();
        SetVoice(score, a, "Bass", Free);

        PitchContext At(string voice, int bar) =>
            PitchContextResolver.Resolve(score, Channel(score, voice), (ulong)(bar - 1) * W, out _)!;
        Assert.Equal(PitchRegime.Chromatic, At("Bass", 1).Regime);
        Assert.True(At("Bass", 1).SpellSharpSide);
        Assert.NotEqual(PitchRegime.Chromatic, At("Alto", 1).Regime);
        Assert.NotEqual(PitchRegime.Chromatic, At("Bass", 3).Regime);

        // The half step above D: a D sharp in Free Chromaticism; in Palestrina's style the note
        // above D is E, the next step of the scale.
        var raised = new ZyNote(0UL, W, 51, velocity: 90, channel: Channel(score, "Bass"), sourceKind: EventSourceKind.User);
        NoteTransposition.ApplySpelling(raised, At("Bass", 1));
        Assert.Equal("D#3", raised.GetNoteName());
        Assert.Equal(52, NoteTransposition.TransposeDiatonic(50, 1, At("Alto", 1)));
    }

    [Fact]
    public void A_style_s_attributes_reach_the_blackboard_only_where_it_stands()
    {
        var (score, _, a, _, c) = Sketched(styles: 3);
        score.Idioms[Modal].Attributes.TryAdd(new ZyAttribute { Name = "Mode", PrimarySymbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Dorian" });
        score.Idioms[Free].Attributes.TryAdd(new ZyAttribute { Name = "Mode", PrimarySymbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Phrygian" });
        score.Idioms[Josquin].Attributes.TryAdd(new ZyAttribute { Name = "Josquin's own" });
        Set(score, c, Free);
        SetVoice(score, c, "Soprano", Modal);

        var store = CompositionAttributePass.Fill(score, out var without);
        Assert.Empty(store.Refusals);
        var modes = store.All.Where(e => e.Attribute.Name == "Mode").ToList();
        var phrygian = Assert.Single(modes, e => Equals(e.Attribute.Value, "Phrygian"));
        Assert.Equal(new ChrononSpan(4 * W, 4 * W), phrygian.Span);
        Assert.Equal(new[] { Channel(score, "Alto"), Channel(score, "Bass") }, phrygian.Channels!.ToArray());
        // Defined and assigned nowhere: named as standing in no bar.
        Assert.DoesNotContain(store.All, e => e.Attribute.Name == "Josquin's own");
        Assert.Contains(without, w => w.Contains("Josquin", StringComparison.Ordinal));

        string? Read(int firstBar, int bars, params string[] voices) => CounterpointModeReader.ModeOver(score,
            new ChrononSpan((ulong)(firstBar - 1) * W, (ulong)bars * W), out _, voices.Select(v => Channel(score, v)).ToList())?.LaneName;
        Assert.Equal("D Dorian (authentic)", Read(1, 4, "Alto"));
        Assert.Equal("E Phrygian (authentic)", Read(5, 4, "Alto", "Bass"));
        Assert.Equal("D Dorian (authentic)", Read(5, 4, "Soprano"));
        Assert.NotNull(a);
    }

    // ---------------------------------------------------------------- the drawer

    private static void EnsureApplicationResources()
    {
        if (Application.Current != null) return;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
    }

    internal static void OnView(Composition score, Action<SketchView> check)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                EnsureApplicationResources();
                var view = new SketchView();
                var window = new Window
                {
                    Content = view, Left = -20000, Top = -20000, Width = 1400, Height = 900,
                    ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
                };
                window.Show();
                try { view.SetComposition(score); Pump(); check(view); }
                finally { window.Close(); }
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    internal static void Pump(int rounds = 8)
    {
        for (int i = 0; i < rounds; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    internal static object? Call(object target, string method, params object?[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.Invoke(target, args);

    private static T Named<T>(SketchView view, string name) where T : class => (T)view.FindName(name);

    private static List<(string Name, DropList List)> VoiceRows(SketchView view) =>
        Named<StackPanel>(view, "SigVoiceStyleRows").Children.OfType<Grid>()
            .Select(g => (g.Children.OfType<TextBlock>().Single().Text, g.Children.OfType<DropList>().Single())).ToList();

    [Fact]
    public void With_one_style_the_drawer_says_its_name_at_the_top_and_offers_no_control()
    {
        var (score, _, a, _, _) = Sketched(styles: 1);
        OnView(score, view =>
        {
            foreach (object level in new object[] { score.SketchForm, a })
            {
                Call(view, "OpenSignatureDrawer", level, "A");
                Pump();
                Assert.Equal(Visibility.Visible, Named<TextBlock>(view, "SigStyleLabel").Visibility);
                var only = Named<TextBlock>(view, "SigOnlyStyleText");
                Assert.True(only.IsVisible);
                Assert.Equal("Palestrina", only.Text);
                foreach (string control in new[] { "SigStyleList", "SigOwnStyleCheck", "SigStyleSourceText", "SigVoiceStyleScroll" })
                    Assert.Equal(Visibility.Collapsed, Named<FrameworkElement>(view, control).Visibility);
            }
            // At the top: above the time signature, the key and the tempo.
            double Top(string name)
            {
                var element = Named<FrameworkElement>(view, name);
                return element.TransformToAncestor(Named<Grid>(view, "SignatureContent")).Transform(new Point(0, 0)).Y;
            }
            Assert.True(Top("SigOnlyStyleText") < Top("SigMeterList"));
            Assert.True(Top("SigMeterList") < Top("SigLetterList"));
            Assert.True(Top("SigLetterList") < Top("SigTempoBox"));
            StyleChangesTests.Picture(view, "one style");
        });
    }

    [Fact]
    public void With_two_styles_the_drawer_assigns_them_to_a_section_and_to_single_voices()
    {
        var (score, _, a, _, c) = Sketched();
        OnView(score, view =>
        {
            int drawn = 0;
            view.ScoreWritten += (_, _) => drawn++;
            Call(view, "OpenSignatureDrawer", c, "C");
            Pump();
            var style = Named<DropList>(view, "SigStyleList");
            var own = Named<CheckBox>(view, "SigOwnStyleCheck");
            Assert.Equal(new[] { "Palestrina", "Free Chromaticism" }, style.Items.Cast<object>().Select(i => i.ToString()).ToArray());
            Assert.Equal(Visibility.Visible, own.Visibility);
            Assert.False(own.IsChecked);
            Assert.False(style.IsEnabled);
            Assert.Equal(new[] { "Soprano", "Alto", "Bass" }, VoiceRows(view).Select(r => r.Name).ToArray());
            Assert.All(VoiceRows(view), r => Assert.False(r.List.IsEnabled));

            // Ticked, then the bass alone set to the other style, then the whole section.
            own.IsChecked = true;
            Assert.Equal(Modal, c.Style!.Style);
            Assert.True(style.IsEnabled);
            VoiceRows(view)[2].List.SelectedIndex = 1;
            Assert.Equal("Free Chromaticism", InForce(score, "Bass", 5));
            Assert.Equal("Palestrina", InForce(score, "Alto", 5));
            Assert.Equal("Palestrina", style.SelectedItem?.ToString());
            Assert.True(drawn >= 1);   // the score changed, and the piano roll is drawn again

            Call(view, "CommitPendingSketchEdit");   // changes close together are one step of undo
            style.SelectedIndex = 1;
            Assert.All(VoiceRows(view), r => Assert.Equal("Free Chromaticism", r.List.SelectedItem?.ToString()));
            Assert.Equal("Free Chromaticism", InForce(score, "Alto", 5));
            Assert.Equal("Palestrina", InForce(score, "Alto", 1));

            StyleChangesTests.Picture(view, "two styles");
            // The voices' lists stand in one column with the level's.
            Named<FrameworkElement>(view, "SignatureContent").UpdateLayout();
            double Left(FrameworkElement e) => e.TransformToAncestor(Named<Grid>(view, "SignatureContent")).Transform(new Point(0, 0)).X;
            Assert.All(VoiceRows(view), r => Assert.Equal(Left(style), Left(r.List), 1));

            // Undone, step by step, and the piano roll is drawn again with it.
            int before = drawn;
            Call(view, "UndoSketchEdit");
            Pump();
            Assert.Equal("Palestrina", InForce(score, "Alto", 5));
            Assert.Equal("Free Chromaticism", InForce(score, "Bass", 5));
            Assert.True(drawn > before);

            // Cleared at the section, it follows the composition; there no box stands.
            var section = (FormSection)score.SketchForm.Members[1];
            Call(view, "OpenSignatureDrawer", section, "C");
            Pump();
            Named<CheckBox>(view, "SigOwnStyleCheck").IsChecked = false;
            Assert.Null(section.Style);
            Assert.Equal("Palestrina", InForce(score, "Bass", 5));
            Call(view, "OpenSignatureDrawer", score.SketchForm, "Two styles");
            Pump();
            Assert.Equal(Visibility.Hidden, own.Visibility);
            Assert.True(style.IsEnabled);
            style.SelectedIndex = 1;
            Assert.Equal(Free, score.SketchForm.Style!.Style);
            Assert.Equal("Free Chromaticism", InForce(score, "Alto", 1));
        });
        Assert.NotNull(a);
    }

    [Fact]
    public void A_voice_added_or_taken_out_gets_or_loses_its_row()
    {
        var (score, _, _, _, _) = Sketched();
        OnView(score, view =>
        {
            Call(view, "OpenSignatureDrawer", score.SketchForm, "Two styles");
            Pump();
            Assert.Equal(3, VoiceRows(view).Count);
            Call(view, "AddChannelAtTarget", Zylafaun.Models.Theory.ClefType.BassF);
            Pump();
            Assert.Equal(4, VoiceRows(view).Count);
            Assert.Equal("Palestrina", VoiceRows(view)[3].List.SelectedItem?.ToString());
        });
    }

    [Fact]
    public void Every_card_made_in_the_sketch_s_code_has_its_words_in_the_page()
    {
        foreach (string key in new[] { "CreateScore", "AddEditChannels", "AddEditChannelsOfTheComposition", "StyleTimeKeyAndTempo", "VoiceStyle" })
            Assert.False(string.IsNullOrWhiteSpace(Zylafaun.Views.Help.HelpPageCardWords.Part("sketch-cards.md", key).Words), key);
    }
}
