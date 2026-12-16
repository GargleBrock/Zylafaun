using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D294 hundred-and-third amendment (his "build and run it" 2026-11-28, to the question's first
/// choice): THE PROFILE'S WORD BEFORE THE CLOSING WORD DRAWS ITS LAST NOTE FIRST. An ordinary word
/// (Body) followed by the closing word (Termination) takes a last note drawn from the antiphons'
/// ordinary words before a closing word (<see cref="BodyWordLastNotes"/>, D532, as the walker's)
/// and is made to end on it; a word that cannot end there is made as before.
/// </summary>
public class LastNoteBeforeTheClosingWordTests
{
    private static ProfileWordRequest Request(string kind, int mode, MelodicSegmentKind? next, int? endNote = null)
    {
        var lib = WordMorphologyLibraryStore.Read(WordMorphologyLibraryStore.NewestVersion()!.Value).Library!;
        var tables = WordMorphologyTables.Resolve(lib, kind, mode, ModalContract.Get(mode).TenorDegree)!;
        return new ProfileWordRequest
        {
            Tables = tables,
            Context = HeldFillContext.For(mode, recitationWord: false),
            PreviousNote = 2,
            EndNote = endNote,
            NextWordKind = next,
        };
    }

    [Fact]
    public void OnlyAnOrdinaryWordBeforeTheClosingWord_DrawsItsLastNoteFirst()
    {
        var rng = new Random(5);
        Assert.NotNull(ProfileWordGenerator.LastNoteBeforeTheClosingWord(Request("Body", 7, MelodicSegmentKind.Termination), rng));
        Assert.Null(ProfileWordGenerator.LastNoteBeforeTheClosingWord(Request("Body", 7, MelodicSegmentKind.Body), rng));
        Assert.Null(ProfileWordGenerator.LastNoteBeforeTheClosingWord(Request("Body", 7, MelodicSegmentKind.Mediatio), rng));
        Assert.Null(ProfileWordGenerator.LastNoteBeforeTheClosingWord(Request("Body", 7, null), rng));
        Assert.Null(ProfileWordGenerator.LastNoteBeforeTheClosingWord(Request("Initium", 7, MelodicSegmentKind.Termination), rng));
        // a last note the caller fixes is kept
        Assert.Null(ProfileWordGenerator.LastNoteBeforeTheClosingWord(Request("Body", 7, MelodicSegmentKind.Termination, endNote: 3), rng));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void TheWord_EndsOnTheDrawnLastNote(int mode)
    {
        var request = Request("Body", mode, MelodicSegmentKind.Termination);
        int made = 0, ended = 0;
        for (int seed = 1; seed <= 300; seed++)
        {
            int drawn = ProfileWordGenerator.LastNoteBeforeTheClosingWord(request, new Random(seed))!.Value;
            var word = ProfileWordGenerator.Generate(request, new Random(seed));
            if (word is null) continue;
            made++;
            if (word.Degrees[^1] == drawn) ended++;
        }
        Assert.True(made >= 290, $"{made} of 300 words made");
        // measured in the trial: 99.6% of these words end on the note drawn (2026-11-28)
        Assert.True(ended >= 0.95 * made, $"{ended} of {made} words end on the drawn last note");
    }

    private static List<int> LastNotesBeforeTheClosingWord(int mode, int antiphons)
    {
        var notes = new List<int>();
        for (int seed = 1; seed <= antiphons; seed++)
        {
            var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile };
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode };
            root.Children.Add(unit);
            new StructuralTimelineViewModel().FinishTree(unit, new Random(seed * 31 + mode));
            root.NodeSeed = seed * 7919 + mode;
            foreach (var melody in ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009))
                         .Where(u => u.Genre == ChantLevelKind.Antiphon))
            {
                var sung = melody.Words.Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty).ToList();
                if (sung.Count >= 2 && sung[^1].Segment == MelodicSegmentKind.Termination && sung[^2].Segment == MelodicSegmentKind.Body)
                    notes.Add(sung[^2].Schematic.Degrees[^1]);
            }
        }
        return notes;
    }

    [Fact]
    public void InMode7_TheWordBeforeTheClosingWord_SeldomEndsOnTheRecitingTone()
    {
        // the antiphons: 1.9% end on the reciting tone (D), 47.0% on the step above the final (A);
        // version 9's Profile before this amendment 24.4% and 13.1%; as built 9.2% and 37.5%
        // (720 antiphons, measured 2026-11-28)
        var notes = LastNotesBeforeTheClosingWord(7, 60);
        Assert.True(notes.Count >= 40, $"{notes.Count} words before a closing word");
        double onTheRecitingTone = 100.0 * notes.Count(n => n == 4) / notes.Count;
        double onTheStepAbove = 100.0 * notes.Count(n => n == 1) / notes.Count;
        Assert.True(onTheRecitingTone < 16, $"{onTheRecitingTone:0.0}% end on the reciting tone");
        Assert.True(onTheStepAbove > 25, $"{onTheStepAbove:0.0}% end on the step above the final");
    }
}
