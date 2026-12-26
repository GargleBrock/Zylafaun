using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>Ruling D503 (2026-11-14): a composition's generative tree is stored in its file,
/// comes back when the file is opened, and a save can leave it out.</summary>
public class GenerativeTreeStorageTests
{
    private static Composition WithTree()
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
        var root = new DeepStructureNode { Name = "Root", Role = "Composition", Offset = 0, Length = 2000 };
        var section = new DeepStructureNode { Name = "Section 1", Role = "Point of imitation", Offset = 0, Length = 1000, BranchIndex = 0 };
        root.AddChild(section);
        section.AddChild(new DeepStructureNode { Name = "Soggetto", Offset = 0, Length = 400 });
        section.AddChild(new DeepStructureNode { Name = "Cadence on A4", Offset = 600, Length = 400, BranchIndex = 1 });

        root.AddChild(new DeepStructureNode { Name = "Section 2", Offset = 1000, Length = 1000, BranchIndex = 1 });
        composition.GenerativeTree = root;
        return composition;
    }

    [Fact]
    public void ASavedTree_ComesBackWhenTheFileIsOpened()
    {
        string path = Path.Combine(Path.GetTempPath(), $"d503-{System.Guid.NewGuid():N}.zycomp");
        try
        {
            CompositionFileService.Save(WithTree(), path, storeDerivedAnnotations: false, storeGenerativeTree: true);
            var (loaded, _) = CompositionFileService.Load(path);
            var tree = loaded.GenerativeTree;
            Assert.NotNull(tree);
            Assert.Equal("Root", tree!.Name);
            Assert.Equal("Composition", tree.Role);
            Assert.Equal(2, tree.Children.Count);
            Assert.Equal("Section 1", tree.Children[0].Name);
            Assert.Equal(2, tree.Children[0].Children.Count);
            Assert.Equal("Cadence on A4", tree.Children[0].Children[1].Name);
            Assert.Equal(600UL, tree.Children[0].Children[1].Offset);
            Assert.Equal(1000UL, tree.Children[1].Offset);
            // Levels and branch numbers come back as stored.
            Assert.Equal(0, tree.DepthFromRoot);
            Assert.Equal(1, tree.Children[0].DepthFromRoot);
            Assert.Equal(2, tree.Children[0].Children[1].DepthFromRoot);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ASaveThatTurnsTheTreeOff_WritesNone()
    {
        string path = Path.Combine(Path.GetTempPath(), $"d503-{System.Guid.NewGuid():N}.zycomp");
        try
        {
            CompositionFileService.Save(WithTree(), path, storeDerivedAnnotations: false, storeGenerativeTree: false);
            Assert.DoesNotContain("generativeTree", File.ReadAllText(path), System.StringComparison.OrdinalIgnoreCase);
            Assert.Null(CompositionFileService.Load(path).Composition.GenerativeTree);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ACompositionWithoutATree_WritesNone()
    {
        string path = Path.Combine(Path.GetTempPath(), $"d503-{System.Guid.NewGuid():N}.zycomp");
        try
        {
            CompositionFileService.Save(new Composition(surfaceChannelCount: 1, initialMeasureCount: 1), path,
                storeDerivedAnnotations: false, storeGenerativeTree: true);
            Assert.DoesNotContain("generativeTree", File.ReadAllText(path), System.StringComparison.OrdinalIgnoreCase);
        }
        finally { File.Delete(path); }
    }

    /// <summary>D503 first amendment (2026-12-15, his report "trees built through the
    /// counterpoint agent only show a root"): a composed piece saved straight from its
    /// assembled composition, as the listening files are, holds its whole tree.</summary>
    [Fact]
    public void AComposedPieceSavedFromItsAssembly_HoldsItsWholeTree()
    {
        var cf = Zylafaun.Tests.StoreCfTestSource.FirstWellFormedMetricCf();
        if (cf is null) return; // self-skip
        var piece = Zylafaun.Services.Composing.MultiVoiceComposer.Compose(cf, 777001, 2, 1);
        var assembled = Zylafaun.Services.Composing.PieceAssembler.Assemble(piece, "D503 first amendment");
        Assert.Same(piece.StructureTree, assembled.Composition.GenerativeTree);

        string path = Path.Combine(Path.GetTempPath(), $"d503a1-{System.Guid.NewGuid():N}.zycomp");
        try
        {
            CompositionFileService.Save(assembled.Composition, path, storeDerivedAnnotations: true, storeGenerativeTree: true);
            var tree = CompositionFileService.Load(path).Composition.GenerativeTree;
            Assert.NotNull(tree);
            // The Cantus, the three composed voices and the sounding Cantus all come back.
            var cantus = Zylafaun.Services.Composing.CantusTrunk.Of(tree);
            Assert.NotNull(cantus);
            Assert.Equal(piece.StructureTree.Children[0].Children.Count, cantus!.Children.Count);
            var voices = Zylafaun.Services.Composing.CantusTrunk.VoicesOf(tree).ToList();
            Assert.Equal(4, voices.Count);
            Assert.All(voices, voice => Assert.NotEmpty(voice.Phrases));
            Assert.Equal(piece.StructureTree.SelfAndDescendants().Count(), tree!.SelfAndDescendants().Count());
        }
        finally { File.Delete(path); }
    }
}
