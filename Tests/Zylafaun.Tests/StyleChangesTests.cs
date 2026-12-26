using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Theory;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Serialization;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;
using static Zylafaun.Tests.SketchStylesTests;

namespace Zylafaun.Tests;

/// <summary>
/// The styles standing in the score (D599 first amendment, his words 2026-12-23): "Styles can be
/// changed at any point in the score, just as time signatures and key signatures can", "An agent
/// cannot be applied to passages that don't match its style", and "the idiom, free chromaticism can
/// also be its singular style". What the Sketch does with them is in <see cref="SketchStylesTests"/>.
/// On the one edit history, so the class runs beside no other test.
/// </summary>
[Collection(PianoRollWindowAloneCollection.Name)]
public class StyleChangesTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static readonly string[] Staves = { "Soprano", "Alto", "Bass" };

    private static string[] Stand(Composition score, string voice) => ScoreStyles.Of(score, Channel(score, voice))
        .Select(s => $"{s.At / (W / 4)}: {ScoreStyles.NameOf(s.Style, score.Idioms)}").ToArray();   // in crotchets

    private static int Changes(Composition score, string voice) => ScoreStyles.ChangesOn(score, Channel(score, voice)).Count();

    // ---------------------------------------------------------------- a stretch of one staff

    [Fact]
    public void A_style_may_begin_inside_a_bar_and_stands_to_the_staff_s_next_change()
    {
        var (score, _, _, _, _) = Sketched(styles: 3);
        int alto = Channel(score, "Alto");
        Assert.True(StyleChanges.Write(score, alto, Josquin, W + W / 2, null));
        Assert.Equal(new[] { "0: Palestrina", "6: Josquin" }, Stand(score, "Alto"));
        Assert.Equal("Palestrina", At(score, "Alto", W + W / 2 - 1));
        Assert.Equal("Josquin", At(score, "Alto", W + W / 2));
        Assert.Equal("Josquin", InForce(score, "Alto", 8));

        // Over measures 5 and 6 only: after them the staff goes on as it did.
        Assert.True(StyleChanges.Write(score, alto, Free, 4 * W, 6 * W));
        Assert.Equal(new[] { "0: Palestrina", "6: Josquin", "16: Free Chromaticism", "24: Josquin" }, Stand(score, "Alto"));
        // Written again, nothing is left to change.
        Assert.False(StyleChanges.Write(score, alto, Free, 4 * W, 6 * W));
        Assert.Equal(3, Changes(score, "Alto"));

        // The other staves are untouched.
        Assert.Equal(new[] { "0: Palestrina" }, Stand(score, "Soprano"));
        Assert.Equal(0, Changes(score, "Bass"));
    }

    [Fact]
    public void A_stretch_takes_out_the_changes_inside_it_and_none_is_left_that_changes_nothing()
    {
        var (score, _, _, _, _) = Sketched(styles: 3);
        int alto = Channel(score, "Alto");
        StyleChanges.Write(score, alto, Josquin, 2 * W, null);
        Assert.True(StyleChanges.Write(score, alto, Free, W, 4 * W));
        Assert.Equal(new[] { "0: Palestrina", "4: Free Chromaticism", "16: Josquin" }, Stand(score, "Alto"));
        Assert.Equal(2, Changes(score, "Alto"));

        // The style before it written over the stretch: no change is needed where it begins.
        Assert.True(StyleChanges.Write(score, alto, Modal, W, 4 * W));
        Assert.Equal(new[] { "0: Palestrina", "16: Josquin" }, Stand(score, "Alto"));
        Assert.Equal(1, Changes(score, "Alto"));
        // And the style after it: the change moves to where the stretch begins.
        Assert.True(StyleChanges.Write(score, alto, Josquin, 3 * W, 4 * W));
        Assert.Equal(new[] { "0: Palestrina", "12: Josquin" }, Stand(score, "Alto"));
        Assert.Equal(1, Changes(score, "Alto"));

        // An ID that holds no style writes nothing.
        score.Idioms[Free].Clear();
        Assert.False(StyleChanges.Write(score, alto, Free, 0, W));
    }

    [Fact]
    public void The_styles_of_the_score_are_saved_with_it()
    {
        var (score, _, _, _, _) = Sketched(styles: 3);
        StyleChanges.Write(score, Channel(score, "Alto"), Josquin, W + W / 4, 5 * W);
        StyleChanges.Write(score, Channel(score, "Bass"), Free, 0, null);
        string path = Path.Combine(Path.GetTempPath(), "ZylafaunStyles_" + Guid.NewGuid().ToString("N") + ".zycomp");
        try
        {
            CompositionFileService.Save(score, path, storeDerivedAnnotations: true, storeGenerativeTree: true);
            var again = CompositionFileService.Load(path).Composition;
            foreach (string voice in Staves) Assert.Equal(Stand(score, voice), Stand(again, voice));
            Assert.Equal(new[] { "0: Palestrina", "5: Josquin", "20: Palestrina" }, Stand(again, "Alto"));
            Assert.Equal(new[] { "0: Free Chromaticism" }, Stand(again, "Bass"));
        }
        finally { File.Delete(path); }
    }

    // ---------------------------------------------------------------- the measure numbers' Signatures editor

    [Fact]
    public void The_signatures_editor_changes_the_style_on_one_staff_or_on_all_in_one_step_of_undo()
    {
        var (score, _, _, _, _) = Sketched();
        int alto = Channel(score, "Alto");
        UndoRedoManager.Instance.Clear();
        EditHistory.Reset();
        try
        {
            // This staff, from the measure's beginning to its next change of style.
            int redrawn = 0;
            var one = BarSignatureEditor.Apply(score, alto, 3, StyleEdit(StyleId: Free), () => redrawn++);
            Assert.True(one.StyleChanged);
            Assert.False(one.KeyChanged || one.MeterChanged || one.ClefChanged);
            Assert.Equal(new[] { "0: Palestrina", "8: Free Chromaticism" }, Stand(score, "Alto"));
            Assert.Equal(new[] { "0: Palestrina" }, Stand(score, "Soprano"));

            // Every staff, before a note in the middle of the measure.
            Assert.True(BarSignatureEditor.Apply(score, alto, 2, StyleEdit(StyleId: Free, StyleAllStaves: true, StyleOffset: W / 2), () => redrawn++).StyleChanged);
            foreach (string voice in Staves) Assert.Equal(new[] { "0: Palestrina", "6: Free Chromaticism" }, Stand(score, voice));

            // Every staff, over the measures named.
            Assert.True(BarSignatureEditor.Apply(score, alto, 5, StyleEdit(StyleId: Modal, StyleAllStaves: true, StyleFirst: 5, StyleLast: 6), () => redrawn++).StyleChanged);
            foreach (string voice in Staves)
                Assert.Equal(new[] { "0: Palestrina", "6: Free Chromaticism", "16: Palestrina", "24: Free Chromaticism" }, Stand(score, voice));

            // Each is one step.
            UndoRedoManager.Instance.Undo();
            foreach (string voice in Staves) Assert.Equal(new[] { "0: Palestrina", "6: Free Chromaticism" }, Stand(score, voice));
            UndoRedoManager.Instance.Undo();
            Assert.Equal(new[] { "0: Palestrina", "8: Free Chromaticism" }, Stand(score, "Alto"));
            Assert.Equal(new[] { "0: Palestrina" }, Stand(score, "Bass"));
            UndoRedoManager.Instance.Undo();
            Assert.All(Staves, voice => Assert.Equal(0, Changes(score, voice)));
            Assert.Equal(3, redrawn);
            UndoRedoManager.Instance.Redo();
            Assert.Equal(new[] { "0: Palestrina", "8: Free Chromaticism" }, Stand(score, "Alto"));

            // The style that stands there already: nothing changes, and nothing is left to undo for it.
            Assert.False(BarSignatureEditor.Apply(score, alto, 4, StyleEdit(StyleId: Free)).StyleChanged);
            Assert.Throws<ArgumentOutOfRangeException>(() => BarSignatureEditor.Apply(score, alto, 1, StyleEdit(StyleId: Free, StyleFirst: 1, StyleLast: 9)));
        }
        finally { UndoRedoManager.Instance.Clear(); EditHistory.Reset(); }
    }

    private static BarSignatureEdit StyleEdit(int StyleId, bool StyleAllStaves = false, ulong StyleOffset = 0, int? StyleFirst = null, int? StyleLast = null) =>
        new(null, false, null, null) { StyleId = StyleId, StyleAllStaves = StyleAllStaves, StyleOffset = StyleOffset, StyleFirst = StyleFirst, StyleLast = StyleLast };

    private static void Press(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static void OnEditor(Composition score, int bar, Action<BarSignatureEditDialog> check) => TestApplication.RunOnApplicationThread(() =>
    {
        var measure = score.Measures[bar - 1];
        var lane = BarSignatures.Build(score, measure).Single(l => l.ChannelIndex == Channel(score, "Alto"));
        var dialog = new BarSignatureEditDialog(lane, score, measure, Array.Empty<ZyMeter>())
        {
            Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
        };
        dialog.Show();
        try { dialog.UpdateLayout(); check(dialog); }
        finally { if (dialog.IsVisible) dialog.Close(); }
    });

    private static T Named<T>(FrameworkElement owner, string name) where T : class => (T)owner.FindName(name);

    private static void Accept(BarSignatureEditDialog dialog)
    {
        try { typeof(BarSignatureEditDialog).GetMethod("Accept", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(dialog, null); }
        catch (TargetInvocationException ex) when (ex.InnerException is InvalidOperationException) { }   // shown, not as a dialog
    }

    [Fact]
    public void The_editor_offers_the_style_at_its_top_only_when_the_composition_has_two()
    {
        OnEditor(Sketched(styles: 1).Score, 3, dialog =>
        {
            foreach (string part in new[] { "StyleLabel", "StyleList", "StyleSpan", "StyleSwitches" })
                Assert.Equal(Visibility.Collapsed, Named<FrameworkElement>(dialog, part).Visibility);
        });
        OnEditor(Sketched(styles: 3).Score, 3, dialog =>
        {
            var list = Named<DropList>(dialog, "StyleList");
            Assert.Equal(new[] { "Palestrina", "Free Chromaticism", "Josquin" }, list.Items.Cast<object>().Select(i => i.ToString()).ToArray());
            Assert.Equal("Palestrina", list.SelectedItem?.ToString());
            Assert.Equal(("1", "8"), (Named<TextBox>(dialog, "StyleStartBox").Text, Named<TextBox>(dialog, "StyleEndBox").Text));
            double Top(string name) => Named<FrameworkElement>(dialog, name).TransformToAncestor(dialog).Transform(new Point(0, 0)).Y;
            Assert.True(Top("StyleList") < Top("StyleSwitches"));
            Assert.True(Top("StyleSwitches") < Top("MeterList"));
            Assert.True(Top("MeterList") < Top("LetterList"));
            // Nothing picked: no style is asked for.
            Accept(dialog);
            Assert.True(dialog.Result is null || dialog.Result.StyleId is null);
        });
    }

    [Fact]
    public void The_editor_s_style_line_says_which_measures_and_staves_it_writes()
    {
        var (score, _, _, _, _) = Sketched();
        OnEditor(score, 3, dialog =>
        {
            var list = Named<DropList>(dialog, "StyleList");
            var start = Named<TextBox>(dialog, "StyleStartBox");
            var end = Named<TextBox>(dialog, "StyleEndBox");
            list.SelectedIndex = 1;
            Assert.Equal(("3", "8"), (start.Text, end.Text));
            Press(Named<Button>(dialog, "StyleScopeToggle"));
            Assert.Equal(("3", "3"), (start.Text, end.Text));
            end.Text = "4";
            Picture((FrameworkElement)dialog.Content, "editor");
            Press(Named<Button>(dialog, "StyleStavesToggle"));
            Assert.Equal("All staves", Named<Button>(dialog, "StyleStavesToggle").Content);
            Accept(dialog);
            Assert.Equal((Free, true, 0UL, 3, 4), (dialog.Result!.StyleId, dialog.Result.StyleAllStaves, dialog.Result.StyleOffset,
                dialog.Result.StyleFirst, dialog.Result.StyleLast));
            Assert.Null(dialog.Result.Key);
            Assert.Null(dialog.Result.Meter);
            BarSignatureEditor.Apply(score, Channel(score, "Alto"), 3, dialog.Result);
            UndoRedoManager.Instance.Clear();
        });
        foreach (string voice in Staves)
            Assert.Equal(new[] { "0: Palestrina", "8: Free Chromaticism", "16: Palestrina" }, Stand(score, voice));

        // Opened again there, it shows the style standing in that measure, with the measures it stands over.
        OnEditor(score, 4, dialog =>
        {
            Assert.Equal("Free Chromaticism", Named<DropList>(dialog, "StyleList").SelectedItem?.ToString());
            Assert.Equal(("3", "4"), (Named<TextBox>(dialog, "StyleStartBox").Text, Named<TextBox>(dialog, "StyleEndBox").Text));
        });
    }

    // ---------------------------------------------------------------- the marker lane

    [Fact]
    public void A_change_made_on_all_staves_is_deleted_or_given_another_style_on_all_of_them()
    {
        var (score, _, _, _, _) = Sketched(styles: 3);
        UndoRedoManager.Instance.Clear();
        EditHistory.Reset();
        try
        {
            BarSignatureEditor.Apply(score, Channel(score, "Alto"), 3, StyleEdit(StyleId: Free, StyleAllStaves: true));
            BarSignatureEditor.Apply(score, Channel(score, "Bass"), 6, StyleEdit(StyleId: Josquin));
            var change = ScoreStyles.ChangesOn(score, Channel(score, "Soprano")).Single();
            Assert.Equal(3, StyleChanges.Together(score, change).Count);

            Assert.Equal(3, StyleChanges.ChangeTo(score, change, Josquin, null));
            Assert.Equal(new[] { "0: Palestrina", "8: Josquin" }, Stand(score, "Soprano"));
            Assert.Equal(new[] { "0: Palestrina", "8: Josquin" }, Stand(score, "Bass"));
            UndoRedoManager.Instance.Undo();
            Assert.Equal(new[] { "0: Palestrina", "8: Free Chromaticism", "20: Josquin" }, Stand(score, "Bass"));

            change = ScoreStyles.ChangesOn(score, Channel(score, "Soprano")).Single();
            Assert.Equal(3, StyleChanges.Delete(score, change, null));
            Assert.Equal(new[] { "0: Palestrina" }, Stand(score, "Soprano"));
            Assert.Equal(new[] { "0: Palestrina", "20: Josquin" }, Stand(score, "Bass"));
            UndoRedoManager.Instance.Undo();
            Assert.Equal(new[] { "0: Palestrina", "8: Free Chromaticism" }, Stand(score, "Soprano"));
            Assert.Equal(new[] { "0: Palestrina", "8: Free Chromaticism", "20: Josquin" }, Stand(score, "Bass"));
            UndoRedoManager.Instance.Redo();
            Assert.Equal(new[] { "0: Palestrina" }, Stand(score, "Alto"));
        }
        finally { UndoRedoManager.Instance.Clear(); EditHistory.Reset(); }
    }

    [Fact]
    public void The_marker_lane_shows_a_change_of_style_and_its_editor_the_composition_s_styles()
    {
        var change = new ZyStyleChange(Free);
        object? Lane(string method) => typeof(PianoRollView).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, new object[] { change });
        Assert.Equal(true, Lane("ShowsInMarkerLane"));
        Assert.Equal("style change", Lane("MarkerDisplayName"));
        Assert.Equal("Sets the style from this point.", Lane("MarkerFunctionDescription"));

        TestApplication.RunOnApplicationThread(() =>
        {
            var dialog = new StyleChangeMarkerDialog(Sketched(styles: 3).Score, change);
            var list = Named<DropList>(dialog, "StyleList");
            Assert.Equal(new[] { "Palestrina", "Free Chromaticism", "Josquin" }, list.Items.Cast<object>().Select(i => i.ToString()).ToArray());
            Assert.Equal("Free Chromaticism", list.SelectedItem?.ToString());
            dialog.Close();
        });
    }

    private static void OnRoll(Composition score, Action<PianoRollView, PianoRollViewModel> check) => OnStaThread(() =>
    {
        var view = new PianoRollView();
        var window = OffScreen(view);
        window.Show();
        try
        {
            Pump();
            var vm = (PianoRollViewModel)view.DataContext;
            view.EnsureDefaultTempoCurve(score);
            vm.Composition = score;
            view.LoadComposition(score);
            Pump(20);
            check(view, vm);
        }
        finally { window.Close(); }
    });

    private static Window OffScreen(UIElement content) => new()
    {
        Content = content, Left = -20000, Top = -20000, Width = 1400, Height = 800,
        ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
    };

    private static void OnStaThread(Action body)
    {
        Exception? error = null;
        var thread = new System.Threading.Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static List<System.Windows.Shapes.Polygon> StyleTriangles(PianoRollView view) =>
        Named<Canvas>(view, "MarkerTrianglesCanvas").Children.OfType<System.Windows.Shapes.Polygon>().Where(p => p.Tag is ZyStyleChange).ToList();

    private static void Click(UIElement element) => element.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(
        System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });

    [Fact]
    public void A_click_on_the_triangle_of_a_change_of_style_names_it_under_the_band()
    {
        var (score, _, _, _, _) = Sketched();
        OnRoll(score, (view, vm) =>
        {
            Assert.Empty(StyleTriangles(view));
            BarSignatureEditor.Apply(score, Channel(score, "Alto"), 3, StyleEdit(StyleId: Free, StyleAllStaves: true), vm.NotifyMarkersChanged);
            BarSignatureEditor.Apply(score, Channel(score, "Alto"), 6, StyleEdit(StyleId: Modal, StyleOffset: W / 2), vm.NotifyMarkersChanged);
            vm.NotifyMarkersChanged();
            Pump(20);
            try
            {
                var triangles = StyleTriangles(view);
                Assert.Equal(4, triangles.Count);   // three staves at measure 3, one inside measure 6
                Click(triangles.Last(t => ((ZyStyleChange)t.Tag).AbsoluteStartTime == 2 * W));
                Assert.Equal("Style — Free Chromaticism", Named<TextBlock>(view, "MarkerInfoName").Text);
                Assert.True(Named<Button>(view, "MarkerEditButton").IsEnabled);
                Assert.True(Named<Button>(view, "MarkerDeleteButton").IsEnabled);
                Click(StyleTriangles(view).Single(t => ((ZyStyleChange)t.Tag).AbsoluteStartTime == 5 * W + W / 2));
                Assert.Equal("Style — Palestrina", Named<TextBlock>(view, "MarkerInfoName").Text);
                Picture(view, "roll");

                UndoRedoManager.Instance.Undo();
                Pump(10);
                Assert.Equal(3, StyleTriangles(view).Count);
            }
            finally { UndoRedoManager.Instance.Clear(); EditHistory.Reset(); }
        });
    }

    /// <summary>With STYLE_PICTURES naming a folder, a picture of the element is written there; else nothing.</summary>
    internal static void Picture(FrameworkElement element, string name)
    {
        if (Environment.GetEnvironmentVariable("STYLE_PICTURES") is not { Length: > 0 } folder) return;
        element.UpdateLayout();
        var picture = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth * 1.5),
            (int)Math.Ceiling(element.ActualHeight * 1.5), 144, 144, System.Windows.Media.PixelFormats.Pbgra32);
        picture.Render(element);
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(picture));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(file);
    }

    [Fact]
    public void A_note_after_a_change_inside_its_bar_is_spelled_by_the_new_style()
    {
        var (score, _, _, _, _) = Sketched();
        int alto = Channel(score, "Alto");
        StyleChanges.Write(score, alto, Free, W + W / 2, null);
        Assert.NotEqual(PitchRegime.Chromatic, PitchContextResolver.Resolve(score, alto, W, out _)!.Regime);
        Assert.Equal(PitchRegime.Chromatic, PitchContextResolver.Resolve(score, alto, W + W / 2, out _)!.Regime);
    }

    // ---------------------------------------------------------------- the Sketch and the score

    [Fact]
    public void A_style_changed_in_the_score_at_a_section_s_beginning_is_that_section_s_in_the_Sketch()
    {
        var (score, one, a, b, c) = Sketched(styles: 3);
        foreach (string voice in Staves) StyleChanges.Write(score, Channel(score, voice), Free, 4 * W, null);
        Assert.Same(c, Assert.Single(SketchStyleMirror.FromScore(score, apply: false)).Member);
        Assert.Null(c.Style);
        SketchStyleMirror.FromScore(score);
        Assert.Equal(Free, c.Style!.Style);
        Assert.Empty(c.Style.Voices);
        Assert.Null(score.SketchForm.Style);
        Assert.Null(one.Style);

        // One staff of it: that voice's own.
        StyleChanges.Write(score, Channel(score, "Bass"), Josquin, 2 * W, 4 * W);
        SketchStyleMirror.FromScore(score);
        Assert.Equal(Modal, b.Style!.Style);
        Assert.Equal(new[] { (Voice(score, "Bass"), Josquin) }, b.Style.Voices.Select(v => (v.Key, v.Value)).ToArray());
        Assert.Null(a.Style);
        Assert.Empty(SketchStyleMirror.FromScore(score));

        // The same over everything: the composition's own, and no level holds another. The section
        // that stood in it already keeps it as its own.
        foreach (string voice in Staves) StyleChanges.Write(score, Channel(score, voice), Free, 0, 8 * W);
        SketchStyleMirror.FromScore(score);
        Assert.Equal(Free, score.SketchForm.Style!.Style);
        Assert.All(new FormTimelineMember[] { one, a, b }, level => Assert.Null(level.Style));
        Assert.Equal(Free, c.Style!.Style);
    }

    [Fact]
    public void A_style_changed_inside_a_section_stays_in_the_score_whatever_the_Sketch_then_sets()
    {
        var (score, _, _, _, c) = Sketched(styles: 3);
        foreach (string voice in Staves) StyleChanges.Write(score, Channel(score, voice), Free, 5 * W + W / 2, null);
        Assert.Empty(SketchStyleMirror.FromScore(score));   // it begins no section

        Set(score, c, Josquin);
        foreach (string voice in Staves)
            Assert.Equal(new[] { "0: Palestrina", "16: Josquin", "22: Free Chromaticism" }, Stand(score, voice));
        // The very style that begins inside it: that change stays standing, and the style set back
        // to the one before finds it again.
        Set(score, c, Free);
        Assert.Equal(new[] { "0: Palestrina", "16: Free Chromaticism" }, Stand(score, "Alto"));
        Set(score, c, Modal);
        Assert.Equal(new[] { "0: Palestrina", "22: Free Chromaticism" }, Stand(score, "Alto"));
    }

    [Fact]
    public void The_styles_follow_their_bars_when_sections_are_moved_or_added()
    {
        var (score, one, a, b, c) = Sketched(styles: 3);
        Set(score, b, Free);
        SetVoice(score, b, "Bass", Josquin);
        one.Sections.Clear();
        one.Sections.Add(b);
        one.Sections.Add(a);
        Assert.True(SketchLeafBars.Apply(score, score.SketchForm).Changed);
        Assert.Equal(new[] { "0: Free Chromaticism", "8: Palestrina" }, Stand(score, "Alto"));
        Assert.Equal(new[] { "0: Josquin", "8: Palestrina" }, Stand(score, "Bass"));
        Assert.Empty(SketchStyleMirror.FromScore(score, apply: false));   // the two agree

        // A new section with a style of its own: its bars stand in it.
        var stood = SketchStyleMirror.Take(score);
        var d = new FormSection { Label = "D", Style = new SketchStyleSetting { Style = Josquin } };
        score.SketchForm.Members.Insert(1, d);
        Assert.True(SketchLeafBars.Apply(score, score.SketchForm).Changed);
        SketchStyleMirror.ToScore(score, stood);
        int first = score.Measures.First(m => m.SketchLeafId == d.Id).MeasureNumber;
        int after = score.Measures.First(m => m.SketchLeafId == c.Id).MeasureNumber;
        Assert.True(first == 5 && after > first);
        foreach (string voice in Staves)
        {
            Assert.Equal("Palestrina", InForce(score, voice, first - 1));
            Assert.Equal("Josquin", InForce(score, voice, first));
            Assert.Equal("Josquin", InForce(score, voice, after - 1));
            Assert.Equal("Palestrina", InForce(score, voice, after));
        }
    }

    [Fact]
    public void A_voice_added_in_the_Sketch_stands_in_its_sections_styles()
    {
        var (score, _, _, _, c) = Sketched();
        Set(score, c, Free);
        OnView(score, view =>
        {
            var before = ScoreStyles.VoiceChannels(score).ToHashSet();
            Call(view, "OpenSignatureDrawer", score.SketchForm, "Two styles");
            Pump();
            Call(view, "AddChannelAtTarget", ClefType.BassF);
            Pump();
            int added = Assert.Single(ScoreStyles.VoiceChannels(score), v => !before.Contains(v));
            Assert.Equal(new[] { 0, 4 }, ScoreStyles.Of(score, added).Select(s => (int)(s.At / W)).ToArray());
            Assert.Equal("Free Chromaticism", ScoreStyles.NameOf(ScoreStyles.InForce(score, added, 4 * W)!, score.Idioms));
        });
    }

    // ---------------------------------------------------------------- Free Chromaticism

    [Fact]
    public void Free_Chromaticism_is_its_own_one_style()
    {
        var set = new CompositionIdiomSet();
        set[0].Idiom = Of(Syntax.Chromaticism, All);
        Assert.Equal("Free Chromaticism", IdiomSpecControl.StyleOf(set[0]));
        Assert.True(IdiomSpecControl.IsFullySpecified(set[0]));
        // A modal idiom is not complete until a style of it is chosen.
        set[1].Idiom = Of(Syntax.DiatonicModalTempered, White);
        Assert.Null(IdiomSpecControl.StyleOf(set[1]));
        Assert.False(IdiomSpecControl.IsFullySpecified(set[1]));
        set[1].StyleName = "Palestrina";
        Assert.Equal("Palestrina", IdiomSpecControl.StyleOf(set[1]));
        Assert.True(IdiomSpecControl.IsFullySpecified(set[1]));
    }

    [Fact]
    public void Two_IDs_with_one_style_are_told_apart_by_the_names_typed_for_them()
    {
        var (score, _, _, _, _) = Sketched();
        Assert.Equal(new[] { "Palestrina", "Free Chromaticism" }, ScoreStyles.Choices(score.Idioms).Select(c => c.Name).ToArray());
        Define(score, Josquin, "Strict", "Palestrina", Of(Syntax.DiatonicModalTempered, White), 0.2);
        Assert.Equal(new[] { "Palestrina (Mine)", "Free Chromaticism", "Palestrina (Strict)" },
            ScoreStyles.Choices(score.Idioms).Select(c => c.Name).ToArray());
    }

    // ---------------------------------------------------------------- the agent

    private static CounterpointStyleAgentDefinition Agent(string? style, int? year = null, int above = 1) =>
        CounterpointStyleAgentDefinition.CreateNew("Agent in a style",
            new List<TextureUnitEntry> { new("organum-a", 1.0, FreeVoicesAbove: above, FreeVoicesBelow: 0) })
        with { StyleLabel = style, StyleYear = year, RealizationManner = "StyleApproximation", 
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { SoggettoSource = SoggettoSourceApproach.CantusFirmus } };

    [Theory]
    [InlineData("Palestrina", null, "Palestrina", true)]
    [InlineData("Late Renaissance polyphony", 1570, "Palestrina", false)]
    [InlineData("Gesualdo", null, "Gesualdo", true)]
    [InlineData("Gesualdo", null, "Lassus", false)]
    [InlineData("Roman school", null, "Palestrina", true)]
    [InlineData("Josquin", null, "Josquin", true)]
    [InlineData("Franco-Flemish polyphony", 1500, "Josquin", true)]
    [InlineData("Franco-Flemish polyphony", 1470, "Josquin", false)]
    [InlineData("Josquin", null, "Palestrina", false)]
    [InlineData("Late Renaissance polyphony", 1570, "Josquin", false)]
    [InlineData("Lassus", null, "Palestrina", false)]
    [InlineData("Lassus", 1580, "Lassus", true)]
    [InlineData("Palestrina", null, "Lassus", false)]
    [InlineData("Late Renaissance polyphony", 1570, "Lassus", false)]
    [InlineData("Roman school", null, "Lassus", false)]
    [InlineData(null, null, "Palestrina", false)]
    public void An_agent_matches_a_style_of_the_same_name_or_the_same_settings(string? agents, int? year, string passages, bool matches)
    {
        var (score, _, _, _, _) = Sketched(styles: 1);
        score.Idioms[Modal].StyleName = passages;
        Assert.Equal(matches, AgentStyleRule.Matches(Agent(agents, year), score.Idioms[Modal]));
    }

    [Fact]
    public void No_agent_matches_Free_Chromaticism_and_a_modal_idiom_without_a_style_refuses_none()
    {
        var (score, _, _, _, _) = Sketched();
        Assert.False(AgentStyleRule.Matches(Agent("Palestrina"), score.Idioms[Free]));
        score.Idioms[Modal].StyleName = "";
        Assert.True(AgentStyleRule.Matches(Agent("Palestrina"), score.Idioms[Modal]));
        Assert.True(AgentStyleRule.Matches(Agent(null), score.Idioms[Modal]));
    }

    /// <summary>His words 2026-12-23: "Late Renaissance polyphony is a collection of styles."</summary>
    [Fact]
    public void Late_Renaissance_polyphony_is_no_style_but_holds_Palestrina_and_Lassus()
    {
        const string collection = StyleSettingsPresets.LateRenaissancePolyphony;
        Assert.True(IdiomSpecControl.IsStyleCategory(collection));
        Assert.All(new[] { "Palestrina", "Lassus", "Roman school", "Josquin", "", null }, name => Assert.False(IdiomSpecControl.IsStyleCategory(name)));
        Assert.Equal(collection, IdiomSpecControl.CategoryHoldingStyle("Lassus"));

        // A piece made before 2026-11-24 can hold the collection's name where a style belongs: it has
        // no style, is not shown under that name, and refuses no agent.
        var (score, _, _, _, _) = Sketched(styles: 1);
        score.Idioms[Modal].Name = "Modal";
        score.Idioms[Modal].StyleName = collection;
        Assert.Null(IdiomSpecControl.StyleOf(score.Idioms[Modal]));
        Assert.False(IdiomSpecControl.IsFullySpecified(score.Idioms[Modal]));
        Assert.Equal("Modal", ScoreStyles.NameOf(score.Idioms[Modal], score.Idioms));
        Assert.True(AgentStyleRule.Matches(Agent("Palestrina"), score.Idioms[Modal]));
        Assert.True(AgentStyleRule.Matches(Agent("Lassus"), score.Idioms[Modal]));

        // The collection's name is no agent's style either (D599 third amendment).
        Assert.Null(AgentStyleRule.StyleOf(Agent(collection, 1570)));
        score.Idioms[Modal].StyleName = "Lassus";
        Assert.Equal("An agent can be applied only to a passage in its own style. This agent's style is Palestrina. "
            + "The span's style is Lassus.", AgentStyleRule.Refusal(score, new ChrononSpan(0, 4 * W), Agent("Palestrina", 1570), new[] { Channel(score, "Alto") }));
    }

    [Fact]
    public void The_agent_is_refused_where_a_staff_it_writes_on_stands_in_another_style()
    {
        var (score, _, _, _, _) = Sketched();
        int alto = Channel(score, "Alto"), bass = Channel(score, "Bass");
        var agent = Agent("Palestrina");
        var whole = new ChrononSpan(0, 8 * W);
        Assert.Null(AgentStyleRule.Refusal(score, whole, agent, new[] { alto, bass }));
        Assert.Null(AgentStyleRule.Refusal(score, whole, agent, null));

        StyleChanges.Write(score, bass, Free, 4 * W, 6 * W);
        Assert.Equal("An agent can be applied only to a passage in its own style. This agent's style is Palestrina. "
            + "The staff 'Bass' is in the style Free Chromaticism in measures 5 to 6.", AgentStyleRule.Refusal(score, whole, agent, new[] { alto, bass }));
        // Not where the span ends before it, and not when the agent writes on the alto alone.
        Assert.Null(AgentStyleRule.Refusal(score, new ChrononSpan(0, 4 * W), agent, new[] { alto, bass }));
        Assert.Null(AgentStyleRule.Refusal(score, whole, agent, new[] { alto }));
        // The whole span in one other style: said once.
        Assert.Equal("An agent can be applied only to a passage in its own style. This agent's style is Josquin. "
            + "The span's style is Palestrina.", AgentStyleRule.Refusal(score, new ChrononSpan(0, 4 * W), Agent("Josquin"), new[] { alto, bass }));
        Assert.Contains("saved without a style", AgentStyleRule.Refusal(score, whole, Agent(null), new[] { alto }));
    }

    private static Composition WithAMelody(out ChrononSpan span)
    {
        var (score, _, _, _, _) = Sketched(styles: 3);
        score.Idioms[Modal].Attributes.TryAdd(new ZyAttribute { Name = "Mode", PrimarySymbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Dorian" });
        long at = 0;
        var melody = new[] { 62, 65, 64, 67, 65, 64, 64, 62 }
            .Select(p => { var e = new VoiceEvent(at, (long)W, p); at += (long)W; return e; }).ToList();
        PieceAssembler.ReplaceRange(score, Channel(score, "Soprano"), melody, 0UL, 8 * W);
        span = new ChrononSpan(0, 8 * W);
        return score;
    }

    [Fact]
    public void Applied_over_another_style_the_agent_writes_nothing_and_says_why()
    {
        var score = WithAMelody(out var span);
        int soprano = Channel(score, "Soprano"), bass = Channel(score, "Bass");
        var agent = Agent("Palestrina", 1570);
        var on = CounterpointAgentApplication.GeneratedVoicesOf(agent).Select(v => new CounterpointAgentApplication.VoiceStaff(v, bass)).ToList();

        StyleChanges.Write(score, bass, Josquin, 4 * W, null);
        var refused = CounterpointAgentApplication.Apply(score, span, agent, seed: 7, melodyChannel: soprano, voiceStaves: on);
        Assert.False(refused.Success);
        Assert.Contains("The staff 'Bass' is in the style Josquin in measures 5 to 8.", refused.Message);
        Assert.DoesNotContain(score.Measures.SelectMany(m => m.GetChannelBar(bass)!.Events), e => e is ZyNote);

        // The staff it writes on in its own style, the melody's in another: it is asked for nothing more.
        StyleChanges.Write(score, bass, Modal, 4 * W, null);
        StyleChanges.Write(score, soprano, Josquin, 0, null);
        var prepared = CounterpointAgentApplication.Prepare(score, span, agent, seed: 7, melodyChannel: soprano, voiceStaves: on);
        Assert.True(prepared.Request is not null, prepared.ToString());
    }

    [Fact]
    public void The_Apply_box_says_at_once_that_the_style_is_another_and_starts_on_staves_in_the_agent_s()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            var score = WithAMelody(out var span);
            foreach (string voice in new[] { "Soprano", "Alto" }) StyleChanges.Write(score, Channel(score, voice), Josquin, 0, null);
            var palestrinas = Agent("Palestrina");
            var josquins = Agent("Josquin") with { Name = "Josquin's" };
            var box = new ApplyCounterpointAgentDialog(new[] { palestrinas, josquins }, Array.Empty<string>(), score, span);
            box.SetChoices(0, "5", 0);

            // The alto is empty and stands higher, but in Josquin's style: the bass is offered first.
            Assert.Equal(2, box.StaffLists.Single().SelectedIndex);
            Assert.True(box.ApplyEnabled);
            box.StaffLists.Single().SelectedIndex = 1;
            Assert.False(box.ApplyEnabled);
            Assert.Contains("This agent's style is Palestrina. The span's style is Josquin.", box.StavesNoteText);
            if (Environment.GetEnvironmentVariable("STYLE_PICTURES") is { Length: > 0 })
            {
                (box.Left, box.Top, box.ShowActivated, box.WindowStartupLocation) = (-20000, -20000, false, WindowStartupLocation.Manual);
                box.Show();
                Pump();
                Picture(box, "apply");
            }

            // The other agent writes there.
            box.SetChoices(1, "5", 0);
            Assert.Equal(1, box.StaffLists.Single().SelectedIndex);
            Assert.True(box.ApplyEnabled);
            box.Close();
        });
    }
}
