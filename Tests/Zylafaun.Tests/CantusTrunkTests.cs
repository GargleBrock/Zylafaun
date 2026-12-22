using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// D597 (2026-12-20, his report: "the Cantus is generated first, and it becomes the source
/// material for the voices ... its influence is really from the root up. The tree does not show
/// this relationship"): the Cantus is the trunk of a generated piece's tree.
/// </summary>
public class CantusTrunkTests
{
    private static long W => (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static MelodyAsset Melody(ulong length) => new()
    {
        Bars = ImmutableArray<ChannelBar>.Empty,
        BarKind = SurfaceBarKind.Metric,
        ChannelKey = 0,
        ResourceNameId = "A chant",
        TotalChronons = length,
    };

    private static IReadOnlyList<VoiceEvent> Notes(long start, params int[] pitches)
        => pitches.Select((p, i) => new VoiceEvent(start + i * W, W, p)).ToList();

    /// <summary>
    /// A piece of 12 bars cut into three sections (4, 2 and 6 bars). The Soprano has a phrase
    /// made from each; the Alto is silent in the second.
    /// </summary>
    private static DeepStructureNode CutPiece()
    {
        var sections = new List<(ulong Start, ulong End)>
        {
            (0, (ulong)(4 * W)), ((ulong)(4 * W), (ulong)(6 * W)), ((ulong)(6 * W), (ulong)(12 * W)),
        };
        var root = TwoSidedTreeBuilder.Build(Melody((ulong)(12 * W)),
            new List<(string, IReadOnlyList<IReadOnlyList<VoiceEvent>>)>
            {
                ("Soprano", new[] { Notes(0, 72, 74, 76, 74), Notes(4 * W, 72, 71), Notes(6 * W, 72, 74, 76, 77, 76, 74) }),
                ("Alto", new[] { Notes(W, 65, 67, 69), Notes(7 * W, 65, 67, 69, 67, 65) }),
            },
            (ulong)(12 * W), cantusSections: sections);
        GenerationRecordWriter.Record(root, sections, Notes(0, 60, 62, 64, 62, 60, 59, 60, 62, 64, 65, 64, 62),
            imitation: null, cadences: null, new Dictionary<string, int> { ["Soprano"] = 0, ["Alto"] = 1 },
            givenStatesSubjectFirst: false);
        return root;
    }

    private static DeepStructureNode Voice(DeepStructureNode root, string name)
        => CantusTrunk.VoicesOf(root).Single(v => v.Name == name);

    [Fact]
    public void The_Cantus_stands_on_the_root_with_its_sections_and_the_voices_growing_from_it()
    {
        var root = CutPiece();

        var cantus = Assert.Single(root.Children);
        Assert.Same(cantus, CantusTrunk.Of(root));
        Assert.Equal("Cantus: A chant", cantus.Name);
        Assert.Equal(root.BranchIndex, cantus.BranchIndex);
        Assert.Equal(new[] { "Section 1", "Section 2", "Section 3" }, CantusTrunk.SectionsOf(root).Select(s => s.Node.Name));
        Assert.Equal(new[] { 0UL, (ulong)(4 * W), (ulong)(6 * W) }, CantusTrunk.SectionsOf(root).Select(s => s.Start));
        Assert.Equal(new[] { "Soprano", "Alto" }, CantusTrunk.VoicesOf(root).Select(v => v.Name));
        Assert.All(CantusTrunk.VoicesOf(root), v => Assert.Same(cantus, v.Parent));
        // Levels are counted from the root at every depth.
        Assert.Equal(1, cantus.DepthFromRoot);
        Assert.All(cantus.Children, c => Assert.Equal(2, c.DepthFromRoot));
        Assert.All(Voice(root, "Alto").Children, p => Assert.Equal(3, p.DepthFromRoot));
        // The plan the voices were generated from is on the Cantus, their parent (D508).
        Assert.Null(root.PlanSections);
        Assert.Equal(3, cantus.PlanSections!.Count);
    }

    [Fact]
    public void A_section_leads_to_the_phrases_made_from_it_and_each_phrase_back_to_its_section()
    {
        var root = CutPiece();
        var sections = CantusTrunk.SectionsOf(root).Select(s => s.Node).ToList();
        var soprano = Voice(root, "Soprano").Children;
        var alto = Voice(root, "Alto").Children;

        Assert.Equal(new[] { soprano[0], alto[0] }, CantusTrunk.MadeWith(root, sections[0]));
        Assert.Equal(new[] { soprano[1] }, CantusTrunk.MadeWith(root, sections[1]));
        // The Alto's SECOND phrase was made from the THIRD section: the record says so, not the count.
        Assert.Equal(new[] { soprano[2], alto[1] }, CantusTrunk.MadeWith(root, sections[2]));
        Assert.Same(sections[2], Assert.Single(CantusTrunk.MadeWith(root, alto[1])));
        Assert.Same(sections[1], Assert.Single(CantusTrunk.MadeWith(root, soprano[1])));

        // Nothing else is joined: not the root, the Cantus, a voice's branch or a note.
        foreach (var other in new[] { root, CantusTrunk.Of(root)!, Voice(root, "Alto"), alto[1].Children[0] })
            Assert.Empty(CantusTrunk.MadeWith(root, other));
    }

    [Fact]
    public void A_fixed_voice_of_the_score_grows_from_the_root_and_the_sounding_Cantus_from_the_Cantus()
    {
        var root = CutPiece();
        VoiceBranchNames.AddFixedVoice(root, "Bass", Notes(0, 48, 50, 52, 50, 48, 47), (ulong)(12 * W));

        var bass = Voice(root, "Bass");
        Assert.Same(root, bass.Parent);
        Assert.Equal(VoiceBranchNames.FixedVoice, bass.Role);
        Assert.Equal(3, bass.BranchIndex);
        Assert.All(bass.Children, p => Assert.Empty(CantusTrunk.MadeWith(root, p)));
        Assert.DoesNotContain(CantusTrunk.SectionsOf(root).SelectMany(s => CantusTrunk.MadeWith(root, s.Node)),
            p => ReferenceEquals(p.Parent, bass));

        // The melody standing in the score is the Cantus, sounding.
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 12);
        int channel = score.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;
        VoiceBranchNames.NameStandingMelody(root, score, channel, Notes(0, 60, 62, 64, 62), (ulong)(12 * W));
        var melody = VoiceBranchNames.BranchOfTheGivenMelody(root);
        Assert.NotNull(melody);
        Assert.Same(CantusTrunk.Of(root), melody!.Parent);
        Assert.Equal(VoiceBranchNames.StaffName(score, channel), melody.Name);
        Assert.Equal(VoiceBranchNames.GivenMelodyStanding, melody.Role);
        Assert.Equal(4, melody.BranchIndex);
    }

    [Fact]
    public void The_contents_of_a_section_and_of_a_phrase_say_what_was_made_from_what()
    {
        var root = CutPiece();
        var section = CantusTrunk.SectionsOf(root)[1].Node;
        string text = TreeNodeContents.Describe(root, section, null);
        Assert.Contains("Name: Section 2", text);
        Assert.Contains($"Role: {CantusTrunk.SectionRole}", text);
        Assert.Contains("bar 5 to bar 7", text);
        Assert.Contains("Phrases made from it: 1", text);
        Assert.DoesNotContain("Voice:", text);

        string phrase = TreeNodeContents.Describe(root, Voice(root, "Alto").Children[1], null);
        Assert.Contains("Voice: Alto", phrase);
        Assert.Contains("Level: 3 above the root", phrase);
        Assert.Contains("Made from section 3 of the Cantus", phrase);
        Assert.DoesNotContain("Phrases made from it", phrase);
    }

    [Fact]
    public void The_whole_shape_comes_back_from_a_file()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 12) { GenerativeTree = CutPiece() };
        string path = Path.Combine(Path.GetTempPath(), $"d597-{Guid.NewGuid():N}.zycomp");
        try
        {
            CompositionFileService.Save(composition, path, storeDerivedAnnotations: false, storeGenerativeTree: true);
            var root = new CompositionFormTreeRoot("Read back", CompositionFileService.Load(path).Composition.GenerativeTree!).RootNode;
            var sections = CantusTrunk.SectionsOf(root).Select(s => s.Node).ToList();
            Assert.Equal(3, sections.Count);
            Assert.Equal(3, CantusTrunk.Of(root)!.PlanSections!.Count);
            Assert.Equal(new[] { Voice(root, "Soprano").Children[2], Voice(root, "Alto").Children[1] },
                CantusTrunk.MadeWith(root, sections[2]));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void In_a_generated_cantus_firmus_piece_the_Cantus_is_the_trunk_and_a_voice_among_the_voices()
    {
        var cf = StoreCfTestSource.FirstWellFormedMetricCf();
        if (cf is null) return; // self-skip: no local melody store
        var piece = MultiVoiceComposer.Compose(cf, 777001, 2, 1);
        var root = piece.StructureTree;
        var cantus = CantusTrunk.Of(root)!;

        // Its own phrases stand on it, since no plan cut it, and each voice's phrases join them.
        Assert.NotEmpty(CantusTrunk.SectionsOf(root));
        Assert.All(CantusTrunk.VoicesOf(root), v => Assert.Same(cantus, v.Parent));
        Assert.Equal(4, CantusTrunk.VoicesOf(root).Count());
        foreach (var (section, _) in CantusTrunk.SectionsOf(root))
            Assert.Equal(4, CantusTrunk.MadeWith(root, section).Count);

        // The sounding Cantus, between the two voices above it and the one below, has every note.
        var sounding = VoiceBranchNames.BranchOfTheGivenMelody(root)!;
        Assert.Equal(3, sounding.BranchIndex);
        Assert.Equal(piece.CantusFirmus.Select(e => e.Pitch),
            sounding.Children.SelectMany(p => p.Children).Select(n => ((VoiceEvent)n.SourceNode!).Pitch));
    }

    /// <summary>What the Navigator draws: the levels, the Cantus's colour, and what a selection lights.</summary>
    [Fact]
    public void The_Navigator_stands_the_Cantus_on_the_root_and_lights_what_was_made_from_a_section()
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var root = CutPiece();
            VoiceBranchNames.AddFixedVoice(root, "Bass", Notes(0, 48, 50, 52, 50, 48, 47), (ulong)(12 * W));
            var cantus = CantusTrunk.Of(root)!;
            var sections = CantusTrunk.SectionsOf(root).Select(s => s.Node).ToList();
            var soprano = Voice(root, "Soprano");
            var alto = Voice(root, "Alto");
            var bass = Voice(root, "Bass");

            var navigator = new DeepStructureControl();
            var window = new Window
            {
                Left = -4000, Top = -4000, Width = 1100, Height = 650,
                ShowActivated = false, ShowInTaskbar = false, Content = navigator
            };
            window.Show();
            try
            {
                Pump();
                navigator.TreeRoot = new CompositionFormTreeRoot("Cut piece", root);
                Pump();
                WritePictureWhenAsked(navigator, "cantus-trunk");

                var boxes = navigator.RenderedBoxes().ToDictionary(b => b.Node);
                double level = boxes[cantus].Bounds.Y - boxes[root].Bounds.Y;
                Assert.True(level > 0);
                void StandsAt(DeepStructureNode node, int levels) =>
                    Assert.True(Math.Abs(boxes[node].Bounds.Y - boxes[root].Bounds.Y - levels * level) < 1e-6, $"{node.Name} is not {levels} levels above the root");
                Assert.All(sections, s => StandsAt(s, 2));
                StandsAt(soprano, 3);
                StandsAt(alto, 3);
                StandsAt(bass, 3);              // beside them, though it grows from the root
                StandsAt(alto.Children[0], 4);

                // Nothing selected: the Cantus's own colour on it and its sections, and on nothing else.
                foreach (var box in boxes.Values)
                    Assert.Equal(ReferenceEquals(box.Node, cantus) || sections.Contains(box.Node),
                        box.Color == DeepStructureControl.CantusBoxColor);

                // A section selected lights the phrases made from it, solid and labelled.
                navigator.ClickNode(sections[2], multi: false, isolate: false);
                Pump();
                AssertLit(navigator, soprano.Children[2], alto.Children[1]);
                WritePictureWhenAsked(navigator, "cantus-section-selected");

                // A phrase selected lights its section; the others go out.
                navigator.ClickNode(alto.Children[0], multi: false, isolate: false);
                Pump();
                AssertLit(navigator, sections[0]);
                WritePictureWhenAsked(navigator, "cantus-phrase-selected");

                // A fixed voice's phrase was made from no section.
                navigator.ClickNode(bass.Children[0], multi: false, isolate: false);
                Pump();
                AssertLit(navigator);

                // The cursor is followed in the voices, never onto the Cantus.
                Assert.True(navigator.SelectLeafAtTime((ulong)(5 * W), "Soprano"));
                Assert.Same(soprano.Children[1].Children[1], navigator.HighlightedNode);

                navigator.ShowWholeTree();
                Pump();
                AssertLit(navigator);
                navigator.RotateViewBy(140, 60);
                Pump();
                WritePictureWhenAsked(navigator, "cantus-rotated");
            }
            finally { window.Close(); }
        });
    }

    /// <summary>
    /// D509 first amendment (his order 2026-12-22): a note chosen in the piano roll or the
    /// Notation lights its node yellow and every node from it to the root, with the lines
    /// joining them, in the path's colour, across the voice's branch, the Cantus and the root
    /// alike; nothing else takes that colour, and a click in the Navigator ends it.
    /// </summary>
    [Fact]
    public void A_note_chosen_lights_its_path_to_the_root()
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var root = CutPiece();
            var cantus = CantusTrunk.Of(root)!;
            var soprano = Voice(root, "Soprano");
            var alto = Voice(root, "Alto");

            var navigator = new DeepStructureControl();
            var window = new Window
            {
                Left = -4000, Top = -4000, Width = 1100, Height = 650,
                ShowActivated = false, ShowInTaskbar = false, Content = navigator
            };
            window.Show();
            try
            {
                Pump();
                navigator.TreeRoot = new CompositionFormTreeRoot("Cut piece", root);
                Pump();

                Assert.True(navigator.SelectLeafAtTime((ulong)(5 * W), "Soprano"));
                Pump();
                WritePictureWhenAsked(navigator, "path-to-root");
                var leaf = soprano.Children[1].Children[1];
                Assert.Same(leaf, navigator.HighlightedNode);
                var path = new[] { soprano.Children[1], soprano, cantus, root };
                Assert.Equal(path.Select(n => n.Id).OrderBy(id => id), navigator.PathToRootNodes.Select(n => n.Id).OrderBy(id => id));

                var boxes = navigator.RenderedBoxes().ToDictionary(b => b.Node);
                Assert.Equal(System.Windows.Media.Colors.Yellow, boxes[leaf].Color);
                var onPath = boxes.Values.Where(b => b.Color == DeepStructureControl.PathToRootColor).ToList();
                Assert.Equal(path.Select(n => n.Id).OrderBy(id => id), onPath.Select(b => b.Node.Id).OrderBy(id => id));
                Assert.All(onPath, b => Assert.False(b.InTranslucentLayer));
                Assert.All(onPath.Where(b => !b.IsSphere), b => Assert.Equal(1.0, b.LabelOpacity));
                Assert.Equal(4, navigator.RenderedRodColors().Count(c => c == DeepStructureControl.PathToRootColor));

                // Another note: the path moves with it.
                Assert.True(navigator.SelectLeafAtTime((ulong)(7 * W), "Alto"));
                Pump();
                Assert.Contains(alto, navigator.PathToRootNodes);
                Assert.DoesNotContain(soprano, navigator.PathToRootNodes);

                // A node chosen in the Navigator itself lights no path.
                navigator.ClickNode(soprano.Children[0], multi: false, isolate: false);
                Pump();
                Assert.Empty(navigator.PathToRootNodes);
                Assert.DoesNotContain(navigator.RenderedBoxes(), b => b.Color == DeepStructureControl.PathToRootColor);
                Assert.DoesNotContain(navigator.RenderedRodColors(), c => c == DeepStructureControl.PathToRootColor);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>Not a check: with ZZ_NAVIGATOR_PIECE naming a saved piece, draws its tree (see WritePictureWhenAsked).</summary>
    [Fact]
    public void Draws_a_saved_piece_when_asked()
    {
        if (Environment.GetEnvironmentVariable("ZZ_NAVIGATOR_PIECE") is not { Length: > 0 } path) return;
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var navigator = new DeepStructureControl();
            var window = new Window
            {
                Left = -6000, Top = -6000, Width = 1900, Height = 1000,
                ShowActivated = false, ShowInTaskbar = false, Content = navigator
            };
            window.Show();
            try
            {
                Pump();
                var root = new CompositionFormTreeRoot("Saved piece", CompositionFileService.Load(path).Composition.GenerativeTree!);
                navigator.TreeRoot = root;
                Pump();
                WritePictureWhenAsked(navigator, "piece");
                if (navigator.SelectLeafAtTime(root.RootNode.Length / 3, "Alto"))
                {
                    Pump();
                    WritePictureWhenAsked(navigator, "piece-note-chosen");
                    navigator.ShowWholeTree();
                    Pump();
                }
                var sections = CantusTrunk.SectionsOf(root.RootNode);
                if (sections.Count > 2)
                {
                    navigator.ClickNode(sections[2].Node, multi: false, isolate: false);
                    Pump();
                    WritePictureWhenAsked(navigator, "piece-section-selected");
                    navigator.ShowWholeTree();
                }
                navigator.RotateViewBy(140, 60);
                Pump();
                WritePictureWhenAsked(navigator, "piece-rotated");
                if (sections.Count > 2)
                {
                    navigator.ClickNode(sections[2].Node, multi: false, isolate: false);
                    Pump();
                    WritePictureWhenAsked(navigator, "piece-rotated-section-clicked");
                    PumpFor(System.TimeSpan.FromSeconds(2));
                    WritePictureWhenAsked(navigator, "piece-rotated-section-clicked-later");
                    var arrival = navigator.DoubleClickNode(sections[2].Node);
                    while (!arrival.IsCompleted) PumpFor(System.TimeSpan.FromMilliseconds(50));
                    PumpFor(System.TimeSpan.FromSeconds(1));
                    WritePictureWhenAsked(navigator, "piece-section-double-clicked");
                }
            }
            finally { window.Close(); }
        });
    }

    private static void PumpFor(System.TimeSpan time)
    {
        var end = DateTime.UtcNow + time;
        while (DateTime.UtcNow < end) { Pump(); Thread.Sleep(5); }
    }

    private static void AssertLit(DeepStructureControl navigator, params DeepStructureNode[] expected)
    {
        var lit = navigator.RenderedBoxes().Where(b => b.Color == DeepStructureControl.MadeWithSelectionColor).ToList();
        Assert.Equal(expected.Select(n => n.Id).OrderBy(id => id), lit.Select(b => b.Node.Id).OrderBy(id => id));
        Assert.All(lit, b => Assert.Equal(1.0, b.LabelOpacity));
        Assert.All(lit, b => Assert.False(b.InTranslucentLayer));
    }

    private static void WritePictureWhenAsked(FrameworkElement view, string name)
    {
        if (Environment.GetEnvironmentVariable("ZZ_NAVIGATOR_PNG") is not { Length: > 0 } folder) return;
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)view.ActualWidth, (int)view.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, $"navigator-{name}.png"));
        encoder.Save(file);
    }

    private static void EnsureApplicationResources()
    {
        if (Application.Current != null) return;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
            });
    }

    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            try { body(); }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static void Pump()
    {
        for (int i = 0; i < 6; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }
}
