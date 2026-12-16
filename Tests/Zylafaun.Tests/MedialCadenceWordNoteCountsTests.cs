using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D530: a medial cadence word (Mediatio) takes its whole note count from the corpus's
/// medial cadence words of its mode.</summary>
public class MedialCadenceWordNoteCountsTests
{
    private static readonly int[] FinalisMidiByMode = { 0, 62, 62, 64, 64, 65, 65, 67, 67 };

    private static readonly WalkerParameters Off = WalkerParameters.Default with
    {
        MedialCadenceWords = new WalkerMedialCadenceWordParameters { NoteCountFromCorpus = false }
    };

    /// <summary>Every medial (not PhraseFinal) cell set of modes 1-8, each projected over
    /// <paramref name="seeds"/> seeds as a Mediatio word; each word with the last notes its set's
    /// variants end on.</summary>
    private static List<(ChantSchematic Word, HashSet<int> CellEnds)> MedialWords(WalkerParameters parameters, int seeds)
    {
        var made = new List<(ChantSchematic, HashSet<int>)>();
        using var scope = WalkerParameters.BeginScope(parameters);
        foreach (var set in CellCatalogProvider.Default.Catalog)
        {
            if (set.Mode is < 1 or > 8 || set.Cells.IsDefaultOrEmpty || set.Function == CellFunction.PhraseFinal) continue;
            var contract = ModalContract.Get(set.Mode);
            var ends = set.Cells.Where(c => !c.FinalRelative.IsDefaultOrEmpty).Select(c => c.FinalRelative[^1]).ToHashSet();
            var cell = set.Cells.First(c => !c.FinalRelative.IsDefaultOrEmpty);
            for (int seed = 0; seed < seeds; seed++)
            {
                var placement = CellPlacement.FromResolved(
                    new CellSlotRequest(set.Mode, set.Function, set.TargetRole), cell, set.Cells);
                var request = new ChantWordProjectionRequest(
                    SegmentKind: MelodicSegmentKind.Mediatio,
                    CadentialRole: CadentialEventRole.Mediatio,
                    InternalCadentialKind: InternalCadentialKind.Unspecified,
                    Texture: TextureState.SemiOrnate,
                    Hint: RealizationHint.Stochastic,
                    CentoReference: null,
                    Mode: set.Mode,
                    FinalisMidi: FinalisMidiByMode[set.Mode],
                    TargetDegreeCount: 0,
                    EndAnchorDegree: null,
                    FragmentPicker: null,
                    Rng: new Random(seed * 31 + set.Mode),
                    ObligationState: null,
                    FormulaMemory: null,
                    FormulaRoleId: null,
                    PreviousTailDegree: contract.TenorDegree - 2,
                    NextWordOpeningHint: null,
                    InflectionPolicy: null,
                    PlannedCellPlacement: placement);
                if (ChantWordProjectionEngine.Project(request) is { } schematic && !schematic.Degrees.IsDefaultOrEmpty)
                    made.Add((schematic, ends));
            }
        }
        return made;
    }

    [Fact]
    public void A_draw_is_a_note_count_the_mode_holds()
    {
        for (int mode = 1; mode <= 8; mode++)
        {
            Assert.Equal(MedialCadenceWordNoteCounts.MaxNotes, MedialCadenceWordNoteCounts.CorpusCounts[mode - 1].Length);
            var rng = new Random(mode);
            for (int i = 0; i < 2000; i++)
                Assert.InRange(MedialCadenceWordNoteCounts.Draw(mode, rng)!.Value, 1, MedialCadenceWordNoteCounts.MaxNotes);
        }
        Assert.Null(MedialCadenceWordNoteCounts.Draw(9, new Random(1)));
    }

    /// <summary>The medial cadence words are about as long as the corpus's (3.97 notes, 29.8% of
    /// one or two notes, 11.1% of one), where the three-note approach in front of every cell gave
    /// five notes or more and none of one or two.</summary>
    [Fact]
    public void Medial_cadence_words_are_as_long_as_the_corpus()
    {
        var now = MedialWords(WalkerParameters.Default, seeds: 150).Select(x => x.Word).ToList();
        var before = MedialWords(Off, seeds: 150).Select(x => x.Word).ToList();
        Assert.True(now.Count > 800 && before.Count > 800, $"too few words ({now.Count}, {before.Count})");

        Assert.InRange(now.Average(s => s.Degrees.Length), 3.3, 4.6);
        Assert.InRange(now.Count(s => s.Degrees.Length <= 2) / (double)now.Count, 0.20, 0.42);
        Assert.InRange(now.Count(s => s.Degrees.Length == 1) / (double)now.Count, 0.05, 0.18);

        Assert.True(before.Average(s => s.Degrees.Length) > 5.0);
        Assert.DoesNotContain(before, s => s.Degrees.Length <= 2);
    }

    /// <summary>Every medial cadence word still ends where its cadence figure ends, the one-note
    /// word included.</summary>
    [Fact]
    public void Every_medial_cadence_word_ends_on_its_cadence_note()
    {
        foreach (var (word, ends) in MedialWords(WalkerParameters.Default, seeds: 60))
            Assert.True(ends.Contains(word.Degrees[^1]),
                $"mode {word.Mode} {word.CentoReference}: [{string.Join(",", word.Degrees)}]");
    }

    /// <summary>The shipped counts are the corpus's, measured again from the Cantus Database
    /// folder (skipped when it is absent).</summary>
    [Fact]
    public void The_shipped_counts_match_the_corpus()
    {
        var corpus = CantusDatabaseCorpusFolder.TryLoad();
        if (corpus is null) return;
        var opt = WordMorphologyMeasurementOptions.Default;
        var segOptions = CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();
        var counts = Enumerable.Range(0, 8).Select(_ => new long[MedialCadenceWordNoteCounts.MaxNotes]).ToArray();
        long longer = 0;

        foreach (var r in corpus.Records)
        {
            if (r.Genre != "A" || !r.HasMelody || !r.IsFullMelody() || r.HasMissingMusicMarker()
                || r.Mode is < 1 or > 8 || r.Transposed) continue;
            if (ConjunctiveClosureMeasurementService.WithoutEuouae(r) is not { } melody) continue;
            var degrees = melody.DegreesFromFinal;
            if (degrees.Length < 3 || degrees[^1] != 0) continue;
            var c = CorpusMorphemeKindClassifier.Classify(melody, opt, segOptions, cadenceTable);
            if (!c.PositionallyClassified) continue;
            foreach (var w in c.Units.Where(u => u.ChainPosition is null && u.Kind == MelodicSegmentKind.Mediatio))
            {
                int n = w.NoteIndices.Length;
                if (n > MedialCadenceWordNoteCounts.MaxNotes) { longer++; continue; }
                counts[r.Mode - 1][n - 1]++;
            }
        }
        string measured = string.Join("\n", counts.Select((l, m) => $"        [{string.Join(", ", l)}], // mode {m + 1}")) + $"\n// longer {longer}";
        for (int m = 0; m < 8; m++)
            Assert.True(MedialCadenceWordNoteCounts.CorpusCounts[m].SequenceEqual(counts[m]), "MEASURED:\n" + measured);
    }
}
