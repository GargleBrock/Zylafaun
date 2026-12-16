using System;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Services.Generators.GregorianChant.Ductus;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;
using StructureNs = Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Tests.Ductus;

/// <summary>
/// Verifies the phrase-scoped cell pre-pass added to
/// <see cref="DuctusMelodyGenerator"/>:
/// <list type="bullet">
///   <item>A phrase that ends on Termination receives a Resolved terminal cell;
///         the realized word ends on the modal final (degree 0) verbatim from
///         the authored cell pitches.</item>
///   <item>A phrase with more than one Mediatio keeps at most one medial cell
///         (the one closest to the temporal centre).</item>
///   <item>Cell-eligible words land with the authored cell as the surface, not
///         the ductus selector's output (CentoReference carries the
///         <c>cell:</c> provenance prefix).</item>
///   <item>A non-cell-eligible word in the same phrase still goes through the
///         normal ductus pathway and produces a non-empty schematic.</item>
/// </list>
/// </summary>
public class DuctusCellWiringTests
{
    private static (ChantSuiteNode root, ChantUnitNode unit, PhraseNode phrase) BuildAntiphon(int mode)
    {
        var root = new ChantSuiteNode();
        var unit = new ChantUnitNode(StructureNs.ChantLevelKind.Antiphon) { Mode = mode };
        var phrase = new PhraseNode(PhraseComponentKind.StableRecitation);
        unit.Children.Add(phrase);
        root.Children.Add(unit);
        return (root, unit, phrase);
    }

    private static System.Collections.Generic.IReadOnlyList<ChantMelodyGenerator.WordSchematic>
        Generate(ChantSuiteNode root, int seed = 17)
    {
        var prior = DuctusPipelineSwitch.Active;
        DuctusPipelineSwitch.Active = true;
        try
        {
            var results = ChantMelodyGenerator.GenerateMelodies(
                root,
                fragmentPicker: null!,
                rng: new Random(seed),
                cancellationToken: default);
            Assert.Single(results);
            return results[0].Words;
        }
        finally
        {
            DuctusPipelineSwitch.Active = prior;
        }
    }

    // ──────────────────────────────────────────────────────────
    // Terminal cell lands on the finalis (degree 0).
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Phrase_Ending_With_Termination_Lands_On_Finalis_Via_Cell()
    {
        // Mode 1 has cell coverage for PhraseFinal/ModeFinal in the built-in catalog.
        var (root, _, phrase) = BuildAntiphon(mode: 1);
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Initium));
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Tenor));
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Termination));

        var words = Generate(root);
        Assert.Equal(3, words.Count);

        // The terminal word must come from the cell layer: its CentoReference
        // is stamped "cell:PhraseFinal/ModeFinal@m1" by EmitFromCell.
        var terminal = words[^1].Schematic;
        Assert.StartsWith("cell:PhraseFinal/ModeFinal@m", terminal.CentoReference ?? string.Empty);

        // Authored cell ends on the modal final (degree 0 = finalis).
        Assert.False(terminal.Degrees.IsDefaultOrEmpty);
        Assert.Equal(0, terminal.Degrees[^1]);
    }

    // ──────────────────────────────────────────────────────────
    // At most ONE medial cell per phrase: closest to temporal centre.
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Phrase_With_Multiple_Mediatios_Gives_Each_Its_Cell()
    {
        // D532 (2026-11-19): every Mediatio-kind word keeps its role and its cell, wherever it
        // stands (before, only the one nearer the phrase's temporal centre was promoted and the
        // other fell through to normal realization).
        var (root, _, phrase) = BuildAntiphon(mode: 1);
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Initium));   // 0
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Mediatio));  // 1
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Tenor));     // 2
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Mediatio));  // 3
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Termination));

        var words = Generate(root);
        Assert.Equal(5, words.Count);

        bool IsCell(int i) =>
            (words[i].Schematic.CentoReference ?? string.Empty).StartsWith("cell:", StringComparison.Ordinal);
        bool IsMediatioCell(int i) =>
            (words[i].Schematic.CentoReference ?? string.Empty).StartsWith("cell:Mediatio/", StringComparison.Ordinal);

        Assert.True(IsMediatioCell(1), "Expected the first Mediatio (index 1) to carry its cell.");
        Assert.True(IsMediatioCell(3), "Expected the second Mediatio (index 3) to carry its cell too (D532).");

        // The terminal still resolves to a PhraseFinal cell.
        Assert.True(IsCell(4));
    }

    // ──────────────────────────────────────────────────────────
    // Cell-bearing word's schematic preserves authored pitches.
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Resolved_Cell_Preserves_Authored_Pitches_And_Closure_Policy()
    {
        var (root, _, phrase) = BuildAntiphon(mode: 1);
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Tenor));
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Termination));

        var words = Generate(root);
        var terminal = words[^1].Schematic;

        // The cell short-circuit emits PreserveGeneratedEnding so SchematicProcessor
        // does NOT splice a finalis-bridge tail onto the authored cell pitches.
        Assert.Equal(MelodicClosurePolicy.PreserveGeneratedEnding, terminal.ClosurePolicy);

        // Plan a cell with the same RNG seed (17 advances inside ChantMelodyGenerator
        // by the time the terminal word is reached) is not deterministic from
        // outside; instead verify the authored shape invariants: a non-empty cell
        // ending on the modal final, with the last-note flag marking a cadence.
        Assert.False(terminal.Degrees.IsDefaultOrEmpty);
        Assert.Equal(0, terminal.Degrees[^1]);
        Assert.True(
            (terminal.NoteFlags[^1] & ChantNoteFlags.CadenceFinal) != 0,
            "Terminal cell's last note must carry CadenceFinal.");
    }

    // ──────────────────────────────────────────────────────────
    // Mediatio cell is flagged as a tenor cadence.
    // The CadenceTenor stamping lives in
    // ChantWordProjectionEngine.BuildNoteFlags so both the Ductus path
    // (via EmitFromCell → Project) and the non-Ductus path (via
    // ChantWordProjector → Project) receive the refinement.
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Mediatio_Cell_Last_Note_Carries_CadenceTenor_Flag()
    {
        var (root, _, phrase) = BuildAntiphon(mode: 1);
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Initium));    // 0
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Mediatio));   // 1  ← cell
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Tenor));      // 2
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Termination));// 3

        var words = Generate(root);
        var mediatio = words[1].Schematic;

        Assert.StartsWith("cell:Mediatio/Tenor@m",
            mediatio.CentoReference ?? string.Empty);

        Assert.False(mediatio.NoteFlags.IsDefaultOrEmpty);
        Assert.True(
            (mediatio.NoteFlags[^1] & ChantNoteFlags.CadenceTenor) != 0,
            $"Mediatio cell's last note must carry CadenceTenor. " +
            $"Got flags = {mediatio.NoteFlags[^1]}.");

        var terminal = words[^1].Schematic;
        Assert.StartsWith("cell:PhraseFinal/ModeFinal@m",
            terminal.CentoReference ?? string.Empty);
        Assert.False(terminal.NoteFlags.IsDefaultOrEmpty);
        Assert.True(
            (terminal.NoteFlags[^1] & ChantNoteFlags.CadenceTenor) == 0,
            "PhraseFinal cell's last note must NOT carry CadenceTenor — " +
            "it lands on the modal final, not the tuba.");
    }

    // ──────────────────────────────────────────────────────────
    // Approach material is spliced in front of the cell pitches.
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Terminal_Cell_Word_Has_Approach_Prepended_To_Cell_Pitches()
    {
        // EmitFromCell routes through ChantWordProjectionEngine.Project, which
        // generates a short approach figure and splices it before the authored
        // cell pitches. The approach generator pulls from the embedded Cantus
        // corpus via CentoFragmentPickerProvider — when the picker is missing
        // the engine silently falls back to cell-only emission, which would
        // also pass this test's "ends on degree 0" check but defeat the bug
        // fix. Skip in that environment so the assertion below remains
        // meaningful when it does run.
        if (Zylafaun.Services.Generators.GregorianChant.Centonization
                .CentoFragmentPickerProvider.Instance is null)
        {
            return;
        }

        var (root, _, phrase) = BuildAntiphon(mode: 1);
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Initium));
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Tenor));
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Termination));

        var words = Generate(root);
        var terminal = words[^1].Schematic;

        // Provenance is still cell-driven: the splice happens inside the cell
        // branch of the engine, which stamps the cell:… reference.
        Assert.StartsWith("cell:PhraseFinal/ModeFinal@m",
            terminal.CentoReference ?? string.Empty);

        // The terminal lands on the modal final (degree 0). The note just before it is
        // NOT pinned: the deterministic engine path makes it the cell's degree 1 (E), but
        // the full Ductus pipeline may legitimately elaborate the close with a sub-final
        // lower-neighbour resolution (…E-C-D), which is environment-dependent. The mode-1
        // closing cell's approach (walked since D527) is asserted deterministically in
        // RepercussionArticulationTests.ClosingCell_ApproachIsWalked_AndTheCellLands.
        Assert.True(terminal.Degrees.Length >= 2, "Terminal must carry at least the cell suffix.");
        Assert.Equal(0, terminal.Degrees[^1]);

        // The regression check: with approach prepended, the terminal word
        // must have strictly more degrees than the longest cell variant
        // (3 notes). A length <= 3 means the engine fell back to cell-only
        // emission — the very bug this work was meant to fix.
        Assert.True(terminal.Degrees.Length > 3,
            $"Terminal word should have an approach prepended to its cell pitches. " +
            $"Got {terminal.Degrees.Length} degrees: [{string.Join(", ", terminal.Degrees)}]. " +
            $"Mode 1 PhraseFinal cell variants are 2 or 3 notes — any total " +
            $"≤ 3 means no approach was spliced in.");
    }

    // The mode-1 closing cell's contract (the cell F-E-D lands; since D527 its approach is
    // walked, the fixed A-G descent retired) is asserted deterministically against the engine in
    // RepercussionArticulationTests.ClosingCell_ApproachIsWalked_AndTheCellLands —
    // driving it through the full Ductus pipeline (which may elaborate the close) made the
    // exact-shape assertion environment-fragile, so it lives at the deterministic layer.

    // ──────────────────────────────────────────────────────────
    // Non-cell words coexist with cell words in the same phrase.
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void NonCell_Words_Still_Use_Ductus_Path_When_Phrase_Has_A_Cell()
    {
        var (root, _, phrase) = BuildAntiphon(mode: 1);
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Initium));     // ductus
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Tenor));       // ductus
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Termination)); // cell

        var words = Generate(root);
        Assert.Equal(3, words.Count);

        // The first two words must NOT come from the cell layer.
        Assert.False((words[0].Schematic.CentoReference ?? string.Empty)
            .StartsWith("cell:", StringComparison.Ordinal));
        Assert.False((words[1].Schematic.CentoReference ?? string.Empty)
            .StartsWith("cell:", StringComparison.Ordinal));

        // They must still produce non-empty schematics.
        Assert.False(words[0].Schematic.Degrees.IsDefaultOrEmpty);
        Assert.False(words[1].Schematic.Degrees.IsDefaultOrEmpty);

        // The terminal IS a cell.
        Assert.StartsWith("cell:PhraseFinal/ModeFinal@m",
            words[2].Schematic.CentoReference ?? string.Empty);
    }
}
