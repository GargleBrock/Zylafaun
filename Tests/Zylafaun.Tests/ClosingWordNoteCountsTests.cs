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

/// <summary>D529: a closing word (Termination) takes its whole note count from the corpus's
/// closing words of its mode and place.</summary>
public class ClosingWordNoteCountsTests
{
    private static readonly int[] FinalisMidiByMode = { 0, 62, 62, 64, 64, 65, 65, 67, 67 };

    private static readonly WalkerParameters Off = WalkerParameters.Default with
    {
        ClosingWords = new WalkerClosingWordParameters { NoteCountFromCorpus = false }
    };

    /// <summary>D529 as first built: the note count from the corpus, the closing word NOT drawn
    /// by the note before (D529 first amendment's knob at 0). These words always have the
    /// reciting tone before them, and the corpus's closing words after the reciting tone are
    /// longer than its closing words at large, so the amendment would move the length test.</summary>
    private static readonly WalkerParameters AsFirstBuilt = WalkerParameters.Default with
    {
        ClosingWords = new WalkerClosingWordParameters { NoteCountFromCorpus = true, DrawnByTheNoteBefore = false }
    };

    /// <summary>Every closing (PhraseFinal) cell set of modes 1-8, each projected over
    /// <paramref name="seeds"/> seeds as the melody's last word or as a closing word inside it.</summary>
    private static List<ChantSchematic> ClosingWords(WalkerParameters parameters, bool endsUnit, int seeds)
    {
        var made = new List<ChantSchematic>();
        using var scope = WalkerParameters.BeginScope(parameters);
        foreach (var set in CellCatalogProvider.Default.Catalog)
        {
            if (set.Mode is < 1 or > 8 || set.Cells.IsDefaultOrEmpty || set.Function != CellFunction.PhraseFinal) continue;
            var contract = ModalContract.Get(set.Mode);
            var cell = set.Cells.First(c => !c.FinalRelative.IsDefaultOrEmpty);
            for (int seed = 0; seed < seeds; seed++)
            {
                var placement = CellPlacement.FromResolved(
                    new CellSlotRequest(set.Mode, set.Function, set.TargetRole), cell, set.Cells);
                var request = new ChantWordProjectionRequest(
                    SegmentKind: MelodicSegmentKind.Termination,
                    CadentialRole: CadentialEventRole.Terminatio,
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
                    PreviousTailDegree: contract.TenorDegree,
                    NextWordOpeningHint: null,
                    InflectionPolicy: null,
                    PlannedCellPlacement: placement,
                    EndsUnit: endsUnit);
                if (ChantWordProjectionEngine.Project(request) is { } schematic && !schematic.Degrees.IsDefaultOrEmpty)
                    made.Add(schematic);
            }
        }
        return made;
    }

    [Fact]
    public void A_draw_is_a_note_count_the_mode_holds()
    {
        foreach (bool last in new[] { false, true })
            for (int mode = 1; mode <= 8; mode++)
            {
                var line = (last ? ClosingWordNoteCounts.TheMelodysLastWord : ClosingWordNoteCounts.InsideTheMelody)[mode - 1];
                Assert.Equal(ClosingWordNoteCounts.MaxNotes, line.Length);
                var rng = new Random(mode);
                for (int i = 0; i < 2000; i++)
                    Assert.InRange(ClosingWordNoteCounts.Draw(mode, last, rng)!.Value, 1, ClosingWordNoteCounts.MaxNotes);
            }
        Assert.Null(ClosingWordNoteCounts.Draw(9, true, new Random(1)));
    }

    /// <summary>The closing words are about as long as the corpus's (4.09 notes, a third of them one
    /// or two notes), where the three-note approach in front of every cell gave five notes or more
    /// and none of one or two.</summary>
    [Fact]
    public void Closing_words_are_as_long_as_the_corpus()
    {
        foreach (bool last in new[] { false, true })
        {
            var now = ClosingWords(AsFirstBuilt, last, seeds: 150);
            var before = ClosingWords(Off, last, seeds: 150);
            Assert.True(now.Count > 800 && before.Count > 800, $"too few words ({now.Count}, {before.Count})");

            double meanNow = now.Average(s => s.Degrees.Length);
            double shortNow = now.Count(s => s.Degrees.Length <= 2) / (double)now.Count;
            double oneNow = now.Count(s => s.Degrees.Length == 1) / (double)now.Count;
            Assert.InRange(meanNow, 3.6, 4.7);
            Assert.InRange(shortNow, 0.22, 0.42);
            Assert.InRange(oneNow, last ? 0.02 : 0.07, last ? 0.10 : 0.20);

            Assert.True(before.Average(s => s.Degrees.Length) > 5.0);
            Assert.DoesNotContain(before, s => s.Degrees.Length == 1);
        }
    }

    /// <summary>Every closing word still ends on the final, the one-note word included.</summary>
    [Fact]
    public void Every_closing_word_ends_on_the_final()
    {
        foreach (bool last in new[] { false, true })
            foreach (var schematic in ClosingWords(WalkerParameters.Default, last, seeds: 60))
                Assert.True(schematic.Degrees[^1] == 0,
                    $"mode {schematic.Mode} {schematic.CentoReference}: [{string.Join(",", schematic.Degrees)}]");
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
        var inside = Enumerable.Range(0, 8).Select(_ => new long[ClosingWordNoteCounts.MaxNotes]).ToArray();
        var lastWord = Enumerable.Range(0, 8).Select(_ => new long[ClosingWordNoteCounts.MaxNotes]).ToArray();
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
            var words = c.Units.Where(u => u.ChainPosition is null).OrderBy(u => u.NoteIndices[0]).ToList();
            for (int i = 0; i < words.Count; i++)
            {
                if (words[i].Kind != MelodicSegmentKind.Termination) continue;
                int n = words[i].NoteIndices.Length;
                if (n > ClosingWordNoteCounts.MaxNotes) { longer++; continue; }
                (i == words.Count - 1 ? lastWord : inside)[r.Mode - 1][n - 1]++;
            }
        }
        static string Lines(long[][] t) => string.Join("\n", t.Select((l, m) => $"        [{string.Join(", ", l)}], // mode {m + 1}"));
        string measured = "inside:\n" + Lines(inside) + "\nlast word:\n" + Lines(lastWord) + $"\n// longer {longer}";
        for (int m = 0; m < 8; m++)
        {
            Assert.True(ClosingWordNoteCounts.InsideTheMelody[m].SequenceEqual(inside[m]), "MEASURED:\n" + measured);
            Assert.True(ClosingWordNoteCounts.TheMelodysLastWord[m].SequenceEqual(lastWord[m]), "MEASURED:\n" + measured);
        }
    }
}
