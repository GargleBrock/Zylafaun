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
            givenStatesSoggettoFirst: false);
        return root;
    }

    private static TreeVoice Voice(DeepStructureNode root, string name)
        => CantusTrunk.VoicesOf(root).Single(v => v.Name == name);

    private static ulong StartOf(DeepStructureNode node)
    {
        ulong at = 0;
        for (var n = node; n is not null; n = n.Parent) at += n.Offset;
        return at;
    }

    [Fact]
    public void The_Cantus_stands_on_the_root_with_its_sections_and_each_voices_phrase_on_the_section_it_was_made_from()
    {
        var root = CutPiece();

        var cantus = Assert.Single(root.Children);
        Assert.Same(cantus, CantusTrunk.Of(root));
        Assert.Equal("Cantus: A chant", cantus.Name);
        Assert.Equal(root.BranchIndex, cantus.BranchIndex);
        Assert.Equal(new[] { "Section 1", "Section 2", "Section 3" }, CantusTrunk.SectionsOf(root).Select(s => s.Node.Name));
        Assert.Equal(new[] { 0UL, (ulong)(4 * W), (ulong)(6 * W) }, CantusTrunk.SectionsOf(root).Select(s => s.Start));
        // D597 first amendment: nothing but the sections stands on the Cantus. No voice has a
        // node; the Cantus holds what each keeps for the whole piece.
        Assert.Equal(CantusTrunk.SectionsOf(root).Select(s => s.Node), cantus.Children);
        Assert.Equal(new[] { "Soprano", "Alto" }, cantus.Voices!.Select(v => v.Name));
        Assert.Equal(new[] { 1, 2 }, cantus.Voices!.Select(v => v.BranchIndex));
        Assert.Equal(new[] { "Soprano", "Alto" }, CantusTrunk.VoicesOf(root).Select(v => v.Name));
        Assert.All(CantusTrunk.VoicesOf(root), v => Assert.Null(v.OwnNode));
        // Each phrase stands on its section and carries its voice's name and the section's number.
        Assert.Equal(new[] { "Soprano 1", "Alto 1" }, cantus.Children[0].Children.Select(p => p.Name));
        Assert.Equal(new[] { "Soprano 2" }, cantus.Children[1].Children.Select(p => p.Name));
        Assert.Equal(new[] { "Soprano 3", "Alto 3" }, cantus.Children[2].Children.Select(p => p.Name));
        // Levels are counted from the root at every depth.
        Assert.Equal(1, cantus.DepthFromRoot);
        Assert.All(cantus.Children, c => Assert.Equal(2, c.DepthFromRoot));
        Assert.All(Voice(root, "Alto").PhraseNodes, p => Assert.Equal(3, p.DepthFromRoot));
        // The plan the voices were generated from is on the Cantus (D508).
        Assert.Null(root.PlanSections);
        Assert.Equal(3, cantus.PlanSections!.Count);
        // The record of each phrase names the section the phrase stands on.
        Assert.All(CantusTrunk.VoicesOf(root).SelectMany(v => v.Phrases), p =>
        {
            Assert.Equal(p.Section, p.Node.PhraseRecord!.Section);
            Assert.Same(CantusTrunk.SectionsOf(root)[p.Section - 1].Node, p.Node.Parent);
        });
    }

    /// <summary>
    /// A phrase covers its section, its rests taken in. Where its last note is held past the
    /// section it ends with that note, and the voice's next phrase begins there; the opened tree
    /// keeps it so.
    /// </summary>
    [Fact]
    public void A_voices_phrases_meet_end_to_end_and_one_held_past_its_section_ends_with_its_last_note()
    {
        var sections = new List<(ulong Start, ulong End)> { (0, (ulong)(4 * W)), ((ulong)(4 * W), (ulong)(8 * W)), ((ulong)(8 * W), (ulong)(12 * W)) };
        // Section 1: silent for a bar, then three notes, the last held a bar into section 2.
        // Section 2: two notes, then silence to the section's end. Section 3: four notes.
        var held = new List<VoiceEvent> { new(W, W, 65), new(2 * W, W, 67), new(3 * W, 2 * W, 69) };
        var root = TwoSidedTreeBuilder.Build(Melody((ulong)(12 * W)),
            new List<(string, IReadOnlyList<IReadOnlyList<VoiceEvent>>)> { ("Alto", new[] { held, Notes(5 * W, 67, 65), Notes(8 * W, 64, 65, 67, 65) }) },
            (ulong)(12 * W), cantusSections: sections);
        root = new CompositionFormTreeRoot("Opened", root).RootNode;

        var phrases = Voice(root, "Alto").Phrases;
        Assert.Equal(new[] { 0UL, (ulong)(5 * W), (ulong)(8 * W) }, phrases.Select(p => p.Start));
        Assert.Equal(new[] { (ulong)(5 * W), (ulong)(8 * W), (ulong)(12 * W) }, phrases.Select(p => p.Start + p.Node.Length));
        Assert.Equal(new[] { 1, 2, 3 }, phrases.Select(p => p.Section));
        foreach (var phrase in phrases)
        {
            Assert.Equal(phrase.Start, StartOf(phrase.Node));
            // Its notes fill it, and each note's own start lies within its leaf.
            ulong reached = phrase.Start;
            foreach (var leaf in phrase.Node.Children)
            {
                Assert.Equal(reached, StartOf(leaf));
                reached += leaf.Length;
                Assert.InRange((ulong)((VoiceEvent)leaf.SourceNode!).StartChronons, StartOf(leaf), reached - 1);
            }
            Assert.Equal(phrase.Start + phrase.Node.Length, reached);
        }
    }

    /// <summary>A piece saved between 20 and 23 December 2026 has a node for each voice on the
    /// Cantus, with the voice's phrases on it: it is read and shown as it was saved.</summary>
    [Fact]
    public void A_tree_with_a_node_for_each_voice_is_still_read_as_it_was_saved()
    {
        DeepStructureNode Node(string name, string role, long start, long length, int branch, params DeepStructureNode[] children)
        {
            var n = new DeepStructureNode { Name = name, Role = role, Offset = (ulong)(start * W), Length = (ulong)(length * W), BranchIndex = branch };
            foreach (var child in children) n.AddChild(child);
            return n;
        }
        var second = Node("Phrase 2", "Phrase", 4, 2, 1);
        second.PhraseRecord = new VoicePhraseRecord { Section = 2 };
        var first = Node("Phrase 1", "Phrase", 0, 4, 1);
        first.PhraseRecord = new VoicePhraseRecord { Section = 1 };
        var alto = Node("Alto", "Free voice 1 (above)", 0, 6, 1, first, second);
        alto.VoiceRangeAndPlace = new VoiceRangeAndPlaceRecord { LowestPitch = 55, HighestPitch = 67, NumberFromTheTop = 1, Place = VoicePlace.Top };
        var cantus = Node("Cantus: A chant", CantusTrunk.Role, 0, 6, 0,
            Node("Section 1", CantusTrunk.SectionRole, 0, 4, 0), Node("Section 2", CantusTrunk.SectionRole, 4, 2, 0), alto);
        var root = new CompositionFormTreeRoot("Saved", Node("Counterpoint root", "Foundation", 0, 6, 0, cantus)).RootNode;

        var voice = Assert.Single(CantusTrunk.VoicesOf(root));
        Assert.Same(alto, voice.OwnNode);
        Assert.Equal("Alto", voice.Name);
        Assert.Equal(55, voice.RangeAndPlace!.LowestPitch);
        Assert.Equal(new[] { first, second }, voice.PhraseNodes);
        Assert.Equal(new[] { second }, CantusTrunk.MadeWith(root, cantus.Children[1]));
        Assert.Same(cantus.Children[0], Assert.Single(CantusTrunk.MadeWith(root, first)));
        Assert.Contains("Range: G3 to G4", TreeNodeContents.Describe(root, alto, null));
        Assert.Contains("Phrases made from it: 1", TreeNodeContents.Describe(root, cantus.Children[1], null));
    }

    [Fact]
    public void A_section_leads_to_the_phrases_made_from_it_and_each_phrase_back_to_its_section()
    {
        var root = CutPiece();
        var sections = CantusTrunk.SectionsOf(root).Select(s => s.Node).ToList();
        var soprano = Voice(root, "Soprano").PhraseNodes;
        var alto = Voice(root, "Alto").PhraseNodes;

        Assert.Equal(new[] { soprano[0], alto[0] }, CantusTrunk.MadeWith(root, sections[0]));
        Assert.Equal(new[] { soprano[1] }, CantusTrunk.MadeWith(root, sections[1]));
        // The Alto's SECOND phrase was made from the THIRD section.
        Assert.Equal(new[] { soprano[2], alto[1] }, CantusTrunk.MadeWith(root, sections[2]));
        Assert.Same(sections[2], Assert.Single(CantusTrunk.MadeWith(root, alto[1])));
        Assert.Same(sections[1], Assert.Single(CantusTrunk.MadeWith(root, soprano[1])));

        // Nothing else is joined: not the root, the Cantus or a note.
        foreach (var other in new[] { root, CantusTrunk.Of(root)!, alto[1].Children[0] })
            Assert.Empty(CantusTrunk.MadeWith(root, other));
    }

    [Fact]
    public void A_fixed_voice_of_the_score_grows_from_the_root_and_the_sounding_Cantus_stands_on_its_sections()
    {
        var root = CutPiece();
        VoiceBranchNames.AddFixedVoice(root, "Bass", Notes(0, 48, 50, 52, 50, 48, 47), (ulong)(12 * W));

        var voice = Voice(root, "Bass");
        var bass = voice.OwnNode!;
        Assert.False(voice.IsMadeFromTheCantus);
        Assert.Same(root, bass.Parent);
        Assert.Equal(VoiceBranchNames.FixedVoice, bass.Role);
        Assert.Equal(3, bass.BranchIndex);
        Assert.All(bass.Children, p => Assert.Empty(CantusTrunk.MadeWith(root, p)));
        Assert.DoesNotContain(CantusTrunk.SectionsOf(root).SelectMany(s => CantusTrunk.MadeWith(root, s.Node)),
            p => ReferenceEquals(p.Parent, bass));

        // The melody standing in the score is the Cantus, sounding.
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 12);
        int channel = score.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;
        VoiceBranchNames.NameStandingMelody(root, score, channel, Notes(0, 60, 62, 64, 62, 60, 59, 60, 62));
        var melody = VoiceBranchNames.BranchOfTheGivenMelody(root);
        Assert.NotNull(melody);
        Assert.Null(melody!.OwnNode);
        Assert.Equal(VoiceBranchNames.StaffName(score, channel), melody.Name);
        Assert.Equal(VoiceBranchNames.GivenMelodyStanding, melody.Role);
        Assert.Equal(4, melody.BranchIndex);
        // Its notes stand on the sections they were cut into: four, two and two of them.
        Assert.Equal(new[] { 1, 2, 3 }, melody.Phrases.Select(p => p.Section));
        Assert.Equal(new[] { 4, 2, 2 }, melody.PhraseNodes.Select(p => p.Children.Count));
        Assert.Equal($"{melody.Name} 3", melody.PhraseNodes[2].Name);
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
        Assert.Contains("Number of branches: 1", text);
        Assert.DoesNotContain("Phrases made from it", text);   // they are its branches
        Assert.DoesNotContain("Voice:", text);

        string phrase = TreeNodeContents.Describe(root, Voice(root, "Alto").PhraseNodes[1], null);
        Assert.Contains("Name: Alto 3", phrase);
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
            Assert.Equal(new[] { Voice(root, "Soprano").PhraseNodes[2], Voice(root, "Alto").PhraseNodes[1] },
                CantusTrunk.MadeWith(root, sections[2]));
            Assert.Equal(new[] { "Soprano 3", "Alto 3" }, sections[2].Children.Select(p => p.Name));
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

        // Its own phrases stand on it, since no plan cut it, and each voice's phrases stand on them.
        Assert.NotEmpty(CantusTrunk.SectionsOf(root));
        Assert.All(cantus.Children, c => Assert.Equal(cantus.BranchIndex, c.BranchIndex));
        Assert.All(CantusTrunk.VoicesOf(root), v => Assert.Null(v.OwnNode));
        Assert.Equal(4, CantusTrunk.VoicesOf(root).Count);
        foreach (var (section, _) in CantusTrunk.SectionsOf(root))
            Assert.Equal(4, CantusTrunk.MadeWith(root, section).Count);

        // The sounding Cantus, between the two voices above it and the one below, has every note.
        var sounding = VoiceBranchNames.BranchOfTheGivenMelody(root)!;
        Assert.Equal(3, sounding.BranchIndex);
        Assert.Equal(piece.CantusFirmus.Select(e => e.Pitch),
            sounding.PhraseNodes.SelectMany(p => p.Children).Select(n => ((VoiceEvent)n.SourceNode!).Pitch));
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
            var soprano = Voice(root, "Soprano").PhraseNodes;
            var alto = Voice(root, "Alto").PhraseNodes;
            var bass = Voice(root, "Bass").OwnNode!;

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
                void StandsAt(DeepStructureNode node, double levels) =>
                    Assert.True(Math.Abs(boxes[node].Bounds.Y - boxes[root].Bounds.Y - levels * level) < 1e-6, $"{node.Name} is not {levels} levels above the root");
                Assert.All(sections, s => StandsAt(s, 2));
                // Every phrase on one level above the sections, one voice behind another.
                double phrases = (boxes[soprano[0]].Bounds.Y - boxes[root].Bounds.Y) / level;
                Assert.True(phrases > 3);
                Assert.All(soprano.Concat(alto), p => StandsAt(p, phrases));
                Assert.All(soprano, p => Assert.Equal(boxes[soprano[0]].Bounds.Z, boxes[p].Bounds.Z, 6));
                Assert.All(alto, p => Assert.True(boxes[p].Bounds.Z < boxes[soprano[0]].Bounds.Z));
                Assert.All(soprano, p => Assert.Equal(boxes[p.Parent!].Bounds.X, boxes[p].Bounds.X, 6));
                StandsAt(bass, phrases);        // beside them, though it grows from the root
                // The root, the Cantus and the sections under the middle of the voices made from it.
                double InDepth(DeepStructureNode node) => boxes[node].Bounds.Z + boxes[node].Bounds.SizeZ / 2;
                Assert.All(sections.Append(cantus).Append(root),
                    n => Assert.Equal((InDepth(soprano[0]) + InDepth(alto[0])) / 2, InDepth(n), 6));

                // The Height slider moves the levels of the root tree; the phrases keep their distance from it.
                double above = boxes[soprano[0]].Bounds.Y - boxes[sections[0]].Bounds.Y;
                double heightWas = navigator.sliderEdgeHeight.Value;
                navigator.sliderEdgeHeight.Value = 90;
                Pump();
                boxes = navigator.RenderedBoxes().ToDictionary(b => b.Node);
                double higher = boxes[cantus].Bounds.Y - boxes[root].Bounds.Y;
                Assert.True(higher > level * 1.2);
                level = higher;
                Assert.All(sections, s => StandsAt(s, 2));
                Assert.All(soprano.Concat(alto).Append(bass), p => Assert.Equal(above, boxes[p].Bounds.Y - boxes[sections[0]].Bounds.Y, 6));
                navigator.sliderEdgeHeight.Value = heightWas;
                Pump();

                // Nothing selected: the Cantus's own colour on it and its sections, and on nothing else.
                foreach (var box in boxes.Values)
                    Assert.Equal(ReferenceEquals(box.Node, cantus) || sections.Contains(box.Node),
                        box.Color == DeepStructureControl.CantusBoxColor);

                // A section selected lights the phrases made from it, solid and labelled.
                navigator.ClickNode(sections[2], multi: false, isolate: false);
                Pump();
                AssertLit(navigator, soprano[2], alto[1]);
                WritePictureWhenAsked(navigator, "cantus-section-selected");

                // A phrase selected lights its section; the others go out.
                navigator.ClickNode(alto[0], multi: false, isolate: false);
                Pump();
                AssertLit(navigator, sections[0]);
                WritePictureWhenAsked(navigator, "cantus-phrase-selected");
                // The rest of its voice stays solid and labelled; the other voice fades.
                var beside = navigator.RenderedBoxes().ToDictionary(b => b.Node);
                Assert.False(beside[alto[1]].InTranslucentLayer);
                Assert.All(soprano, p => Assert.True(beside[p].InTranslucentLayer));

                // A fixed voice's phrase was made from no section.
                navigator.ClickNode(bass.Children[0], multi: false, isolate: false);
                Pump();
                AssertLit(navigator);

                // The cursor is followed in the voices, never onto the Cantus.
                Assert.True(navigator.SelectLeafAtTime((ulong)(5 * W), "Soprano"));
                Assert.Same(soprano[1].Children[1], navigator.HighlightedNode);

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
    /// D597 fifth amendment (his order 2026-12-24: "what I think we want to maintain is the angle
    /// made by connecting the rightmost and leftmost branches"): the lines from a section to its
    /// two outermost voices meet at a right angle, whatever the number of voices and wherever the
    /// Height and Depth sliders stand; where that would bring the voices nearer than the other
    /// levels are to each other, they stand as far as those.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(6)]
    public void The_outermost_branches_of_a_section_meet_at_one_angle_whatever_the_number_of_voices(int voices)
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var root = TwoSidedTreeBuilder.Build(Melody((ulong)(8 * W)),
                Enumerable.Range(1, voices).Select(v => ($"Voice {v}",
                    (IReadOnlyList<IReadOnlyList<VoiceEvent>>)new[] { Notes(0, 72 - v, 74 - v, 76 - v, 74 - v), Notes(4 * W, 72 - v, 71 - v, 72 - v, 74 - v) })).ToList(),
                (ulong)(8 * W), cantusSections: new List<(ulong Start, ulong End)> { (0, (ulong)(4 * W)), ((ulong)(4 * W), (ulong)(8 * W)) });
            var section = CantusTrunk.SectionsOf(root)[0].Node;
            Assert.Equal(voices, section.Children.Count);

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
                navigator.TreeRoot = new CompositionFormTreeRoot("Piece", root);
                foreach (double depth in new[] { 50.0, 0.0, 100.0 })
                    foreach (double height in new[] { 50.0, 0.0, 100.0 })
                    {
                        navigator.sliderBranchDepth.Value = depth;
                        navigator.sliderEdgeHeight.Value = height;
                        Pump();
                        var boxes = navigator.RenderedBoxes().ToDictionary(b => b.Node, b => b.Bounds);
                        double level = boxes[section].Y - boxes[section.Parent!].Y;
                        double sideways = (section.Children.Max(p => boxes[p].Z) - section.Children.Min(p => boxes[p].Z)) / 2;
                        // The lines run from the top of the section's box to the bottom of the phrases'.
                        double rise = boxes[section.Children[0]].Y - (boxes[section].Y + boxes[section].SizeY);
                        double angle = 2 * Math.Atan2(sideways, rise) * 180 / Math.PI;
                        string where = $"{voices} voices, Depth {depth}, Height {height}: {angle:0.00} degrees";
                        if (boxes[section.Children[0]].Y - boxes[section].Y > level + 1e-6)
                            Assert.True(Math.Abs(angle - DeepStructureControl.AngleOfTheOutermostBranches) < 1e-6, where);
                        else
                        {
                            Assert.Equal(level, boxes[section.Children[0]].Y - boxes[section].Y, 6);
                            Assert.True(angle <= DeepStructureControl.AngleOfTheOutermostBranches, where);
                        }
                        if (voices >= 2 && depth == 50 && height == 50)
                            Assert.True(Math.Abs(angle - DeepStructureControl.AngleOfTheOutermostBranches) < 1e-6, where);
                    }
            }
            finally { window.Close(); }
        });
    }

    /// <summary>
    /// D509 first amendment (his order 2026-12-22): a note chosen in the piano roll or the
    /// Notation lights its node and every node from it to the root, with the lines joining
    /// them, in the highlight's bright blue (third amendment, 2026-12-24): its phrase, the section the phrase was made from, the
    /// Cantus and the root; nothing else takes that colour, and a click in the Navigator ends it.
    /// </summary>
    [Fact]
    public void A_note_chosen_lights_its_path_to_the_root()
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var root = CutPiece();
            var cantus = CantusTrunk.Of(root)!;
            var soprano = Voice(root, "Soprano").PhraseNodes;
            var alto = Voice(root, "Alto").PhraseNodes;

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
                var leaf = soprano[1].Children[1];
                Assert.Same(leaf, navigator.HighlightedNode);
                var path = new[] { soprano[1], cantus.Children[1], cantus, root };
                Assert.Equal(path.Select(n => n.Id).OrderBy(id => id), navigator.PathToRootNodes.Select(n => n.Id).OrderBy(id => id));

                var boxes = navigator.RenderedBoxes().ToDictionary(b => b.Node);
                Assert.Equal(DeepStructureControl.HighlightColor, boxes[leaf].Color);
                var onPath = boxes.Values.Where(b => b.Color == DeepStructureControl.HighlightColor && b.Node != leaf).ToList();
                Assert.Equal(path.Select(n => n.Id).OrderBy(id => id), onPath.Select(b => b.Node.Id).OrderBy(id => id));
                Assert.All(onPath, b => Assert.False(b.InTranslucentLayer));
                Assert.All(onPath.Where(b => !b.IsSphere), b => Assert.Equal(1.0, b.LabelOpacity));
                Assert.Equal(4, navigator.RenderedRodColors().Count(c => c == DeepStructureControl.HighlightColor));

                // Another note: the path moves with it.
                Assert.True(navigator.SelectLeafAtTime((ulong)(7 * W), "Alto"));
                Pump();
                Assert.Contains(alto[1], navigator.PathToRootNodes);
                Assert.Contains(cantus.Children[2], navigator.PathToRootNodes);
                Assert.DoesNotContain(soprano[1], navigator.PathToRootNodes);
                Assert.DoesNotContain(cantus.Children[1], navigator.PathToRootNodes);

                // A node chosen in the Navigator itself lights no path.
                navigator.ClickNode(soprano[0], multi: false, isolate: false);
                Pump();
                Assert.Empty(navigator.PathToRootNodes);
                Assert.Same(soprano[0], Assert.Single(navigator.RenderedBoxes(), b => b.Color == DeepStructureControl.HighlightColor).Node);
                Assert.DoesNotContain(navigator.RenderedRodColors(), c => c == DeepStructureControl.HighlightColor);
            }
            finally { window.Close(); }
        });
    }

    /// <summary>
    /// D509 third amendment (his order 2026-12-24: "Change the navigator background to pure black
    /// and make the highlight color bright blue"): seen on the screen, not only set in the code.
    /// The scene's lamps alone would leave the blue at seven tenths of its brightness.
    /// </summary>
    [Fact]
    public void The_highlight_is_seen_in_its_full_bright_blue_on_pure_black()
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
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
                navigator.TreeRoot = new CompositionFormTreeRoot("Cut piece", CutPiece());
                Pump();
                var blue = DeepStructureControl.HighlightColor;
                Assert.Equal(0, Seen(navigator, blue).Count);

                Assert.True(navigator.SelectLeafAtTime((ulong)(5 * W), "Soprano"));
                Pump();
                var (count, corner) = Seen(navigator, blue);
                Assert.True(count > 1000, $"{count} pixels of the highlight's colour");
                Assert.Equal(System.Windows.Media.Colors.Black, corner);

                navigator.ShowWholeTree();
                Pump();
                Assert.Equal(0, Seen(navigator, blue).Count);
            }
            finally { window.Close(); }
        });

        // How many pixels of the tree's view stand in the colour, and its lower left corner.
        static (int Count, System.Windows.Media.Color Corner) Seen(DeepStructureControl navigator, System.Windows.Media.Color wanted)
        {
            var place = navigator.viewport.TransformToAncestor(navigator).TransformBounds(new Rect(navigator.viewport.RenderSize));
            int width = (int)navigator.ActualWidth, height = (int)navigator.ActualHeight;
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(navigator);
            var pixels = new byte[width * height * 4];
            bitmap.CopyPixels(pixels, width * 4, 0);
            System.Windows.Media.Color At(int x, int y)
            {
                int i = (y * width + x) * 4;
                return System.Windows.Media.Color.FromRgb(pixels[i + 2], pixels[i + 1], pixels[i]);
            }
            int count = 0;
            for (int y = (int)place.Top + 1; y < (int)place.Bottom - 1; y++)
                for (int x = 0; x < width; x++)
                {
                    var c = At(x, y);
                    if (Math.Abs(c.R - wanted.R) <= 4 && Math.Abs(c.G - wanted.G) <= 4 && Math.Abs(c.B - wanted.B) <= 4) count++;
                }
            return (count, At((int)place.Left + 3, (int)place.Bottom - 4));
        }
    }

    /// <summary>
    /// D19 sixth amendment (his report 2026-12-23: "Double-clicking on an unselected node does not
    /// bring it forward. If I select it first and then double-click, it does"): the first click on
    /// a node not yet selected draws the tree again, and the second press must still arrive.
    /// </summary>
    [Fact]
    public void A_double_click_on_the_name_of_an_unselected_node_brings_it_near()
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var root = CutPiece();
            VoiceBranchNames.AddFixedVoice(root, "Bass", Notes(0, 48, 50, 52, 50, 48, 47), (ulong)(12 * W));
            // Not focusable: a press gives the Navigator the keyboard, and Windows would then put
            // this window in front of the one the user is typing in (and of another test's open
            // menu, which closes; found 2026-12-23).
            var navigator = new DeepStructureControl { Focusable = false };
            var place = SyntheticMouse.PlaceOfAWindowOfItsOwn;
            var window = new Window
            {
                Left = place.X, Top = place.Y, Width = 1100, Height = 650,
                ShowActivated = false, ShowInTaskbar = false, Content = navigator
            };
            window.Show();
            try
            {
                Pump();
                navigator.TreeRoot = new CompositionFormTreeRoot("Cut piece", root);
                Pump();
                var mouse = new SyntheticMouse(navigator);

                System.Windows.Media.Media3D.Point3D Middle(DeepStructureNode n)
                {
                    var b = navigator.RenderedBoxes().Single(x => ReferenceEquals(x.Node, n)).Bounds;
                    return new(b.X + b.SizeX / 2, b.Y + b.SizeY / 2, b.Z + b.SizeZ);
                }
                System.Windows.Media.Media3D.Point3D Eye() =>
                    ((System.Windows.Media.Media3D.PerspectiveCamera)navigator.viewport.Camera).Position;
                double Away(DeepStructureNode n) => (Eye() - Middle(n)).Length;

                // Waits until the camera has stood still for a third of a second, however busy the machine is.
                void UntilTheCameraRests()
                {
                    var limit = DateTime.UtcNow.AddSeconds(20);
                    var since = DateTime.UtcNow;
                    var last = Eye();
                    while (DateTime.UtcNow - since < System.TimeSpan.FromMilliseconds(350))
                    {
                        Assert.True(DateTime.UtcNow < limit, "the camera never came to rest");
                        PumpFor(System.TimeSpan.FromMilliseconds(20));
                        if ((Eye() - last).Length > 1e-9) { last = Eye(); since = DateTime.UtcNow; }
                    }
                }

                // Where the node is seen from the front: the middle, where its name is, or for a phrase that
                // stands partly behind another voice's, the part of it that shows.
                Point PlaceSeen(DeepStructureNode n, bool mayStandBehindAnother)
                {
                    var toScreen = navigator.modelContainer.TransformToAncestor(navigator.viewport);
                    var middle = toScreen.Transform(Middle(n));
                    if (!mayStandBehindAnother || ReferenceEquals(navigator.HitTestNodeOrLabel(middle), n)) return middle;
                    var b = navigator.RenderedBoxes().Single(x => ReferenceEquals(x.Node, n)).Bounds;
                    return (from up in Enumerable.Range(0, 11) from along in Enumerable.Range(1, 39)
                            select toScreen.Transform(new System.Windows.Media.Media3D.Point3D(
                                b.X + b.SizeX * along / 40, b.Y + b.SizeY * up / 10, b.Z + b.SizeZ)))
                        .First(p => ReferenceEquals(navigator.HitTestNodeOrLabel(p), n));
                }

                var alto = Voice(root, "Alto").PhraseNodes[1];
                UntilTheCameraRests();

                foreach (var node in new[]
                {
                    CantusTrunk.SectionsOf(root)[0].Node, CantusTrunk.SectionsOf(root)[2].Node,
                    Voice(root, "Soprano").PhraseNodes[0], alto, CantusTrunk.Of(root)!, root,
                })
                {
                    double before = Away(node);
                    Assert.NotSame(node, navigator.HighlightedNode);
                    navigator.UpdateLayout();
                    var seen = PlaceSeen(node, mayStandBehindAnother: ReferenceEquals(node, alto));
                    Assert.Same(node, navigator.HitTestNodeOrLabel(seen));
                    navigator.PointerPlaceInTests = seen;

                    mouse.MoveTo(navigator.viewport, seen);
                    mouse.Click(afterMilliseconds: 2000);
                    Assert.Same(node, navigator.HighlightedNode);
                    mouse.Click(afterMilliseconds: 120);
                    PumpFor(System.TimeSpan.FromSeconds(1));
                    UntilTheCameraRests();
                    Assert.True(Away(node) < 9 && Away(node) < before / 3, $"'{node.Name}': from {before} to {Away(node)}");

                    // Back to the whole tree; then another node is the selected one.
                    navigator.LeftClickAt(
                        (from y in Enumerable.Range(1, 50) from x in Enumerable.Range(1, 50)
                         select new Point(x * navigator.viewport.ActualWidth / 51, y * navigator.viewport.ActualHeight / 51))
                        .First(p => navigator.HitTestNodeOrLabel(p) is null));
                    PumpFor(System.TimeSpan.FromSeconds(1));
                    UntilTheCameraRests();
                    Assert.Null(navigator.HighlightedNode);
                    Assert.Equal(before, Away(node), 3);
                    navigator.SelectNode(CantusTrunk.SectionsOf(root)[1].Node, moveCamera: false);
                    Pump();
                }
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
