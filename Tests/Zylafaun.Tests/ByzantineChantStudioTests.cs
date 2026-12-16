using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Generators.ByzantineChant;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;
using Zylafaun.ViewModels;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// The Byzantine chant studio (D580): the chant being worked on, its saved form, and the window.
/// They read the St Anthony formula library and skip where its folder
/// (<see cref="ByzantineFormulaLibraryFolder"/>) is absent. With BYZANTINE_STUDIO_PICTURE set to
/// a file path the window test also writes pictures of the window beside that path.
/// </summary>
public class ByzantineChantStudioTests
{
    private static readonly Lazy<ByzantineFormulaLibrary?> Library = new(() => ByzantineFormulaLibraryFolder.TryLoad());

    private static ByzantineChantDraft? Draft(string document = "main/Formula1")
        => Library.Value is { } library ? new ByzantineChantDraft(library.PreferredFormOf(document)!) : null;

    private static void AssertJoins(ByzantineChantDraft draft)
    {
        int? at = null;
        foreach (var phrase in draft.Phrases)
        {
            if (at is int end) Assert.Equal(end, phrase.Built!.StartDegree);
            at = phrase.Built!.StartDegree;
            foreach (var formula in phrase.Built.Formulas)
            {
                Assert.Equal(at, formula.PrecedingDegree);
                at = formula.ExitDegree;
            }
        }
    }

    [Fact]
    public void A_locked_phrase_keeps_its_formulas_and_the_others_are_built_to_join_it()
    {
        if (Draft() is not { } draft) return;
        Assert.Null(draft.Generate(1));
        AssertJoins(draft);
        Assert.Null(draft.SetLocked(3, true));
        var kept = draft.Phrases[3].Built;
        for (int seed = 2; seed < 30; seed++)
        {
            Assert.Null(draft.Generate(seed));
            Assert.Same(kept, draft.Phrases[3].Built);
            AssertJoins(draft);
        }
        Assert.NotNull(draft.RegeneratePhrase(3, 5));
        Assert.Same(kept, draft.Phrases[3].Built);
    }

    [Fact]
    public void New_formulas_for_one_phrase_leave_the_others_as_they_are()
    {
        if (Draft() is not { } draft) return;
        Assert.Null(draft.Generate(1));
        for (int i = 0; i < draft.Phrases.Count; i++)
        {
            var before = draft.Phrases.Select(p => p.Built).ToList();
            string? failure = draft.RegeneratePhrase(i, 100 + i);
            AssertJoins(draft);
            for (int k = 0; k < before.Count; k++)
                if (k != i) Assert.Same(before[k], draft.Phrases[k].Built);
            if (failure == null) Assert.False(before[i]!.Formulas.SequenceEqual(draft.Phrases[i].Built!.Formulas));
        }
    }

    [Fact]
    public void Another_formula_in_the_place_of_one_joins_as_it_did()
    {
        if (Draft() is not { } draft) return;
        Assert.Null(draft.Generate(1));
        int replaced = 0;
        for (int p = 0; p < draft.Phrases.Count; p++)
            for (int f = 0; f < draft.Phrases[p].Built!.Formulas.Length; f++)
            {
                var before = draft.Phrases[p].Built!.Formulas[f];
                if (draft.AlternativesTo(p, f).Count == 0) continue;
                Assert.Null(draft.RegenerateFormula(p, f, 7));
                Assert.NotEqual(before.VariantId, draft.Phrases[p].Built!.Formulas[f].VariantId);
                AssertJoins(draft);
                replaced++;
            }
        Assert.True(replaced > 0);
    }

    [Fact]
    public void A_cadence_an_accent_pattern_and_a_ruled_out_formula_are_obeyed()
    {
        if (Draft() is not { } draft) return;
        int cadence = draft.CadenceDegrees().First(d => d != draft.Phrases[0].CadenceDegree);
        draft.SetCadence(0, cadence);
        Assert.NotNull(draft.SetAccentPattern(1, "01x"));
        Assert.Null(draft.SetAccentPattern(1, "0 1 0 0"));
        Assert.Null(draft.Generate(3));
        Assert.Equal(cadence, draft.Phrases[0].Built!.ExitDegree);
        Assert.Equal("0100", draft.Phrases[1].Built!.AccentPattern);

        var used = draft.Phrases[4].Built!.Formulas[0];
        draft.SetAllowed(used, false);
        for (int seed = 0; seed < 20; seed++)
        {
            Assert.Null(draft.Generate(seed));
            Assert.DoesNotContain(draft.Phrases.SelectMany(p => p.Built!.Formulas), f => f.VariantId == used.VariantId);
        }
    }

    [Fact]
    public void Phrases_are_added_before_the_closing_one_and_removing_that_one_makes_another_close()
    {
        if (Draft() is not { } draft) return;
        Assert.Null(draft.Generate(1));
        var closing = draft.Phrases[^1].Built;
        Assert.Null(draft.AddPhrase());
        Assert.False(draft.IsBuilt);
        Assert.Same(closing, draft.Phrases[^1].Built);
        Assert.Null(draft.Generate(2));
        Assert.Null(draft.RemovePhrase(draft.Phrases.Count - 1));
        Assert.Null(draft.Phrases[^1].Built);
        Assert.Null(draft.Generate(3));
        Assert.Equal(ByzantineFormulaRole.Final, ByzantineChantAssembler.DefaultRoleOf(draft.Phrases[^1].Built!.Formulas[^1]));
        AssertJoins(draft);
    }

    [Fact]
    public void Every_form_makes_a_chant_and_comes_back_from_its_saved_asset_note_for_note()
    {
        if (Library.Value is not { } library) return;
        foreach (var form in library.Forms)
        {
            var draft = new ByzantineChantDraft(form) { BeatsPerMinute = 84 };
            Assert.Null(draft.Generate(11));
            draft.SetLocked(0, true);
            var asset = draft.BuildAsset("chant", 11);

            string json = JsonSerializer.Serialize(CompositionMapper.ToDto(asset));
            var back = CompositionMapper.FromDto(JsonSerializer.Deserialize<MelodyAssetDto>(json)!);
            Assert.Equal(asset.Tuning, back.Tuning);
            Assert.Equal(84, back.DefaultTempoBpm);
            Assert.Equal(MelodyAsset.GeneratorByzantine, back.GeneratorProvenance);

            var reopened = ByzantineChantDraft.FromRecipe(library, back.ByzantineRecipe!, out string? failure);
            Assert.Null(failure);
            Assert.Equal(draft.Notes(), reopened!.Notes());
            Assert.True(reopened.Phrases[0].IsLocked);
            Assert.Equal(draft.Notes().Select(n => (n.StartChronons, n.LengthChronons, n.Key)),
                back.Bars.SelectMany(b => b.Events).OfType<ZyAMNote>()
                    .Select(n => (n.AbsoluteStartTime, n.MetricChronons ?? 0, n.MidiNoteNum)));
        }
    }

    [Fact]
    public void The_piano_roll_takes_the_chants_tuning_with_it_and_drops_it_for_what_has_none()
    {
        if (Draft("main/Formula2") is not { } draft) return;
        Assert.Null(draft.Generate(1));
        TestApplication.RunOnApplicationThread(() =>
        {
            var vm = new PianoRollViewModel();
            Assert.Null(vm.TuningOfWhatIsShown);

            var asset = draft.BuildAsset("chant", 1);
            vm.LoadMelodyAsset(asset);
            Assert.Equal(asset.Tuning, vm.TuningOfWhatIsShown);
            var sounding = ScheduledNotesOf(vm);
            Assert.Equal(draft.Notes().Select(n => (n.StartChronons, n.LengthChronons, n.Key)), sounding);

            var piece = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            vm.Composition = piece;
            Assert.True(vm.IsCompositionMode);
            Assert.Null(vm.TuningOfWhatIsShown);
            piece.Tuning = asset.Tuning;
            Assert.Equal(asset.Tuning, vm.TuningOfWhatIsShown);
        });
    }

    private static (ulong, ulong, int)[] ScheduledNotesOf(PianoRollViewModel vm)
        => Services.Playback.ScheduledPlaybackService.MergeTiedSegments(vm.InputWorkspace!.GetSoundingNotes())
            .OrderBy(n => n.AbsoluteStartTime)
            .Select(n => (n.AbsoluteStartTime, n.MetricChronons ?? 0, n.MidiNoteNum)).ToArray();

    [Fact]
    public void The_player_keeps_the_wanted_tuning_through_a_change_of_soundfont()
    {
        string? font = FindSoundfont();
        if (font == null) return;
        using var player = new SoundfontPlayer();
        var tuning = ByzantineScale.SoftChromatic.BuildTuning();
        player.SoundInTuning(tuning);                  // asked before there is a synthesizer
        if (!player.Initialize(font)) return;
        double vou = tuning.BuildTuningTable().CentsFor(64);
        Assert.Equal(vou, player.ActiveTuning!.CentsFor(64), 6);
        Assert.True(player.Initialize(font));
        Assert.Equal(vou, player.ActiveTuning!.CentsFor(64), 6);
        player.SoundInTuning(null);
        Assert.Null(player.ActiveTuning);
        player.SoundInTuning(tuning with { ScaleFileText = "not a scale" });
        Assert.Null(player.ActiveTuning);
    }

    private static string? FindSoundfont()
    {
        for (var at = new DirectoryInfo(AppContext.BaseDirectory); at != null; at = at.Parent)
        {
            string folder = Path.Combine(at.FullName, "SoundFonts");
            if (Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*.sf2").FirstOrDefault() is { } found) return found;
        }
        return null;
    }

    [Fact]
    public void The_tree_grows_from_the_chant_to_its_phrases_and_their_formulas_in_the_notes_own_time()
    {
        foreach (string document in new[] { "main/Formula1", "main/Formula2", "main/Formula3", "main/Formula8" })
        {
            if (Draft(document) is not { } draft) return;
            Assert.Null(draft.Generate(4));
            var root = new ByzantineChantTreeRoot(draft, "A chant").RootNode;
            Assert.Equal("A chant", root.Name);
            Assert.Equal(draft.Phrases.Count, root.Children.Count);

            var notes = draft.Notes();
            Assert.Equal(notes[^1].StartChronons + notes[^1].LengthChronons, root.Length);
            foreach (var node in root.SelfAndDescendants())
            {
                Assert.True(node.ValidateChildren(), node.ToString());
                Assert.Equal(node.Parent == null ? 0 : node.Parent.DepthFromRoot + 1, node.DepthFromRoot);
            }
            // Every note stands within the leaf of its own formula.
            foreach (var note in notes)
            {
                var phrase = root.Children[note.Source.PhraseIndex];
                var leaf = phrase.Children.Single(n => ((ByzantineTreePlace)n.SourceNode!).Formula == note.Source.FormulaIndex);
                ulong start = phrase.Offset + leaf.Offset;
                Assert.InRange(note.StartChronons, start, start + leaf.Length - 1);
                Assert.True(note.StartChronons + note.LengthChronons <= start + leaf.Length);
            }
            Assert.DoesNotContain("Voice:", Zylafaun.Services.Composing.TreeNodeContents.Describe(root, root.Children[0].Children[0], null));
        }
    }

    [Fact]
    public void A_chant_put_in_a_composition_takes_its_generator_with_it_through_the_file()
    {
        if (Draft() is not { } first) return;
        var form = first.Form;
        var chant = ByzantineChantAssembler.Assemble(form, ByzantineChantPlan.Default(form, 8), 3);
        var draft = ByzantineChantDraft.FromChant(chant);
        var asset = draft.BuildAsset("Held", 3);
        Assert.True(asset.HasGenerator);
        Assert.False((asset with { ByzantineRecipe = null }).HasGenerator);

        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
        var reference = composition.RegisterMelodyAsset(asset);
        composition.GenerativeTree = ByzantineChantTree.BuildForComposition(chant, 1, "A piece", "Chant");
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".zycomp");
        try
        {
            CompositionFileService.Save(composition, path, storeDerivedAnnotations: false, storeGenerativeTree: true);
            var loaded = CompositionFileService.Load(path).Composition;
            Assert.True(loaded.Resources.TryResolve(reference, out var held));
            var back = ByzantineChantDraft.FromRecipe(Library.Value!, ((MelodyAsset)held!).ByzantineRecipe!, out _)!;
            Assert.Equal(draft.Notes(), back.Notes());
            var chantNode = Assert.Single(loaded.GenerativeTree!.Children);
            Assert.Equal("Chant", chantNode.Name);
            Assert.Equal(8, chantNode.Children.Count);
            Assert.Equal(3, chantNode.Children[0].Children[0].DepthFromRoot);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void The_tree_follows_the_chant_and_knows_the_saved_chant_it_belongs_to()
    {
        if (Draft() is not { } draft) return;
        Assert.Null(draft.Generate(5));
        var tree = new ByzantineChantTreeRoot(draft, "A");
        var saved = draft.BuildAsset("A", 5).ByzantineRecipe!;
        Assert.True(tree.IsTreeOf(saved));
        Assert.False(tree.IsTreeOf(null));

        int changes = 0;
        tree.PropertyChanged += (_, _) => changes++;
        Assert.False(tree.Rebuild(draft, "A"));
        string place = tree.NodeAt(2, 0)!.Id;
        Assert.Null(draft.RegeneratePhrase(1, 9));
        Assert.True(tree.Rebuild(draft, "A"));
        Assert.Equal(1, changes);
        Assert.Equal(place, tree.NodeAt(2, 0)!.Id);
        Assert.False(tree.IsTreeOf(saved));

        // A phrase that holds no formulas yet is a node with nothing growing from it.
        Assert.Null(draft.AddPhrase());
        tree.Rebuild(draft, "A");
        Assert.Contains(tree.RootNode.Children, p => p.Children.Count == 0);
    }

    [Fact]
    public void The_navigator_draws_the_tree_and_finds_the_formula_sounding_at_a_time()
    {
        if (Draft() is not { } draft) return;
        Assert.Null(draft.Generate(6));
        string? picture = Environment.GetEnvironmentVariable("BYZANTINE_STUDIO_PICTURE");
        TestApplication.RunOnApplicationThread(() =>
        {
            var tree = new ByzantineChantTreeRoot(draft, "A chant of the First Mode");
            var navigator = new DeepStructureControl();
            var window = new Window
            {
                Width = 1400, Height = 700, Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Content = navigator,
            };
            window.Show();
            try
            {
                Wait(300);
                navigator.PushAndShow(tree);
                Wait(500);
                foreach (var note in draft.Notes())
                {
                    Assert.True(navigator.SelectLeafAtTime(note.StartChronons, null));
                    Assert.Equal(new ByzantineTreePlace(note.Source.PhraseIndex, note.Source.FormulaIndex), navigator.HighlightedNode!.SourceNode);
                }
                navigator.SelectLeafAtTime(draft.Notes().First(n => n.Source.PhraseIndex == 3).StartChronons, null);
                Wait(500);
                if (!string.IsNullOrWhiteSpace(picture)) SavePicture(navigator, Path.ChangeExtension(picture, ".tree.png"));

                // A tree shown again is not on the stack twice.
                var other = new ByzantineChantTreeRoot(draft, "Another");
                navigator.PushAndShow(other);
                navigator.PushAndShow(tree);
                navigator.PopAndRestore();
                Assert.True(navigator.IsShowingTree(other));
                navigator.PopAndRestore();
                Assert.Null(navigator.TreeRoot);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void The_window_generates_a_chant_and_shows_every_phrase()
    {
        if (Library.Value is not { } library) return;
        string? picture = Environment.GetEnvironmentVariable("BYZANTINE_STUDIO_PICTURE");
        TestApplication.RunOnApplicationThread(() =>
        {
            var window = new ByzantineChantStudioWindow(library)
            {
                Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            window.Show();
            try
            {
                Wait(600);
                window.Left = -20000;
                Click(window.GenerateButton);
                Wait(300);
                Assert.True(window.Draft.IsBuilt);
                Assert.Equal(window.Draft.Phrases.Count, window.PhraseRows.Items.Count);
                var tree = window.Tree!;
                Assert.True(tree.IsTreeOf(window.Draft.ToRecipe(0)));
                Click(window.AddPhraseButton);
                Assert.Equal(window.Draft.Phrases.Count, tree.RootNode.Children.Count);
                Click(window.GenerateButton);
                Assert.Same(tree, window.Tree);
                Assert.True(tree.IsTreeOf(window.Draft.ToRecipe(0)));
                window.RevealPlace(new ByzantineTreePlace(1, 0));
                Assert.NotEqual(string.Empty, window.FormulaDetail.Text);
                int seed = window.ResourceStorageControl.Seed;
                Click(window.GenerateButton);          // nothing changed: another seed
                Assert.NotEqual(seed, window.ResourceStorageControl.Seed);
                Wait(300);
                if (!string.IsNullOrWhiteSpace(picture))
                    for (int tab = 0; tab < window.ModeTabs.Items.Count; tab++)
                    {
                        window.ModeTabs.SelectedIndex = tab;
                        Wait(300);
                        SavePicture((FrameworkElement)VisualTreeHelper.GetChild(window, 0), Path.ChangeExtension(picture, $".{tab}.png"));
                    }
            }
            finally
            {
                window.Draft.SelectForm(window.Draft.Form);   // nothing left to ask about
                window.Close();
            }
        });
    }

    private static void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));

    private static void Wait(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = System.TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void SavePicture(FrameworkElement element, string path)
    {
        const double scale = 1.5;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawRectangle(new VisualBrush(element), null, new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        var bitmap = new RenderTargetBitmap((int)(element.ActualWidth * scale), (int)(element.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
