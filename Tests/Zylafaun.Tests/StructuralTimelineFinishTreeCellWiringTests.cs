using System.Linq;
using Xunit;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Pins that <see cref="StructuralTimelineViewModel.FinishTree"/> routes
/// WordNode realization through <c>ChantPhraseOrchestrator.ProjectPhrase</c>
/// so cadential cells (Mediatio, PhraseFinal) are actually applied. Before
/// this wiring change the per-leaf path called <c>cwd.Project()</c> directly,
/// leaving <c>PlannedCellPlacement</c> null and bypassing the cell layer.
///
/// We rely on the production <see cref="Services.Generators.GregorianChant.Centonization.Syllabic.CellCatalogProvider.Default"/>
/// here because the seed catalog (<c>BuiltInFunctionalCellSets.All</c>) covers
/// every (mode, Mediatio/Tenor) and (mode, PhraseFinal/ModeFinal) slot, so the
/// orchestrator will always stamp a "cell:" CentoReference on Mediatio and
/// Termination words for any mode 1..8.
/// </summary>
public class StructuralTimelineFinishTreeCellWiringTests
{
    // Fixed node identities. Node ids are NO LONGER load-bearing for seed derivation:
    // a word's generation seed now derives from (parent effective seed, structural
    // index), so reproducibility is "same seed tree + same structure + same params"
    // regardless of Guids. These ids are pinned only for stability of any id-based
    // behavior; the same-seed reproducibility test would pass with fresh Guids too.
    private static readonly System.Guid PhraseId = System.Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly System.Guid MediatioId = System.Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");
    private static readonly System.Guid TerminationId = System.Guid.Parse("aaaaaaaa-0000-0000-0000-000000000003");

    private static (PhraseNode phrase, WordNode mediatio, WordNode termination)
        BuildPhraseWithCadentialWords(int mode)
    {
        var phrase = new PhraseNode(PhraseComponentKind.Intonation);
        phrase.RestoreId(PhraseId);
        phrase.Mode = mode;
        var mediatio = new WordNode(MelodicSegmentKind.Mediatio);
        mediatio.RestoreId(MediatioId);
        var termination = new WordNode(MelodicSegmentKind.Termination);
        termination.RestoreId(TerminationId);
        phrase.Children.Add(mediatio);
        phrase.Children.Add(termination);
        return (phrase, mediatio, termination);
    }

    [Fact]
    public void FinishTree_AppliesMediatioCellToMediatioWord()
    {
        var vm = new StructuralTimelineViewModel { Seed = 12345 };
        var (phrase, mediatio, _) = BuildPhraseWithCadentialWords(mode: 1);

        vm.FinishTree(phrase);

        Assert.NotNull(mediatio.LastSchematic);
        Assert.StartsWith("cell:Mediatio/Tenor@m1", mediatio.LastSchematic!.CentoReference);
    }

    [Fact]
    public void FinishTree_AppliesPhraseFinalCellToTerminationWord()
    {
        var vm = new StructuralTimelineViewModel { Seed = 12345 };
        var (phrase, _, termination) = BuildPhraseWithCadentialWords(mode: 1);

        vm.FinishTree(phrase);

        Assert.NotNull(termination.LastSchematic);
        Assert.StartsWith("cell:PhraseFinal/ModeFinal@m1", termination.LastSchematic!.CentoReference);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void FinishTree_AllModes_StampsCellMarkersOnCadentialWords(int mode)
    {
        var vm = new StructuralTimelineViewModel { Seed = 42 };
        var (phrase, mediatio, termination) = BuildPhraseWithCadentialWords(mode);

        vm.FinishTree(phrase);

        Assert.NotNull(mediatio.LastSchematic);
        Assert.NotNull(termination.LastSchematic);
        Assert.StartsWith($"cell:Mediatio/Tenor@m{mode}", mediatio.LastSchematic!.CentoReference);
        // D529 first amendment: a closing word of one to three notes drawn from the corpus by
        // the note before is the corpus's word as written, not the planned cell (here in modes
        // 2 and 6 at this seed); a longer one still carries the cell.
        string closing = termination.LastSchematic!.CentoReference!;
        Assert.True(closing.StartsWith($"cell:PhraseFinal/ModeFinal@m{mode}", System.StringComparison.Ordinal)
            || closing == $"corpus closing word@m{mode}", closing);
    }

    [Fact]
    public void FinishTree_SameSeed_ProducesIdenticalCadentialPitches()
    {
        // Reproducibility guarantee: the studio seed must drive the cell
        // resolver's variant choice, so two runs with the same seed must
        // produce identical authored pitches on every cadence.
        var vmA = new StructuralTimelineViewModel { Seed = 9001 };
        var (phraseA, mediatioA, terminationA) = BuildPhraseWithCadentialWords(mode: 3);
        vmA.FinishTree(phraseA);

        var vmB = new StructuralTimelineViewModel { Seed = 9001 };
        var (phraseB, mediatioB, terminationB) = BuildPhraseWithCadentialWords(mode: 3);
        vmB.FinishTree(phraseB);

        Assert.NotNull(mediatioA.LastSchematic);
        Assert.NotNull(mediatioB.LastSchematic);
        var mA = mediatioA.LastSchematic!.Degrees;
        var mB = mediatioB.LastSchematic!.Degrees;
        Assert.True(mA.SequenceEqual(mB),
            $"Mediatio differs.\n  A ({mA.Length}): [{string.Join(", ", mA)}]\n  B ({mB.Length}): [{string.Join(", ", mB)}]");

        Assert.NotNull(terminationA.LastSchematic);
        Assert.NotNull(terminationB.LastSchematic);
        var tA = terminationA.LastSchematic!.Degrees;
        var tB = terminationB.LastSchematic!.Degrees;
        Assert.True(tA.SequenceEqual(tB),
            $"Termination differs.\n  A ({tA.Length}): [{string.Join(", ", tA)}]\n  B ({tB.Length}): [{string.Join(", ", tB)}]");
    }
}
