using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

namespace Zylafaun.Tests;

/// <summary>D462 fifth amendment (2026-12-08, his "yes, 3F"): A USER'S CELL MAY SAY ITS SYLLABLES
/// — the notes on each syllable and which syllable carries the accent — and a closing word that
/// ends with it is then laid exactly as written: the cell's syllables the word's last, the word's
/// accent where the cell says. A cell that says nothing is laid by the program as before.</summary>
public class CellSyllablesTests
{
    private static WordMorphologyLibrary Library()
        => WordMorphologyLibraryStore.Read(WordMorphologyLibraryStore.NewestVersion()!.Value).Library!;

    [Fact]
    public void A_cells_syllables_are_checked_against_its_notes()
    {
        ImmutableArray<int> notes = [1, 0, 0];
        Assert.Null(SyllableCell.SyllablesFault(notes, [], null));
        Assert.Null(SyllableCell.SyllablesFault(notes, [2, 1], null));
        Assert.Null(SyllableCell.SyllablesFault(notes, [2, 1], 1));
        Assert.Null(SyllableCell.SyllablesFault(notes, [2, 1], 0));
        Assert.Null(SyllableCell.SyllablesFault(notes, [1, 1, 1], 2));
        Assert.NotNull(SyllableCell.SyllablesFault(notes, [], 1));         // an accent with no syllables
        Assert.NotNull(SyllableCell.SyllablesFault(notes, [2, 2], null));  // four notes said, three there
        Assert.NotNull(SyllableCell.SyllablesFault(notes, [3, 0], null));  // a syllable of no note
        Assert.NotNull(SyllableCell.SyllablesFault(notes, [2, 1], 3));     // no third syllable
        Assert.NotNull(SyllableCell.SyllablesFault(notes, [1, 1, 1], 0));  // an accent before three syllables

        Assert.False(new SyllableCell { FinalRelative = notes }.SaysItsSyllables);
        Assert.True(new SyllableCell { FinalRelative = notes, SyllableGroups = [2, 1], AccentedGroup = 0 }.SaysItsSyllables);
        Assert.False(new SyllableCell { FinalRelative = notes, SyllableGroups = [2, 2] }.SaysItsSyllables);
        Assert.Null(CellSyllables.Of(new SyllableCell { FinalRelative = notes }));
        Assert.Null(CellSyllables.Of(new SyllableCell { FinalRelative = notes, SyllableGroups = [2, 2] }));
    }

    [Fact]
    public void A_cells_syllables_lie_on_its_notes_as_they_sound()
    {
        int syl = NeumeContext.BeginsSyllable, inside = NeumeContext.InsideSyllable;
        var plain = CellSyllables.Of(new SyllableCell { FinalRelative = [1, 0, 0], SyllableGroups = [2, 1], AccentedGroup = 1 })!;
        Assert.Equal([syl, inside, syl], plain.Begins.ToArray());
        Assert.Equal(2, plain.Groups);
        Assert.Equal(1, plain.AccentedGroup);

        // a repeated note's soundings stay on its syllable: 4 4 3 | 4
        var repeated = CellSyllables.Of(new SyllableCell
        {
            FinalRelative = [4, 3, 4], RepercussionCounts = [2, 1, 1], SyllableGroups = [2, 1],
        })!;
        Assert.Equal([syl, inside, inside, syl], repeated.Begins.ToArray());
        Assert.Null(repeated.AccentedGroup);
    }

    [Fact]
    public void A_cells_syllables_are_saved_with_it_and_a_cell_without_them_is_saved_as_before()
    {
        string folder = Path.Combine(Path.GetTempPath(), "zy-cell-syllables-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new FunctionalCellSetStore(folder);
            var set = new FunctionalCellSet
            {
                Id = "X1_Phrase_Final_Final_Cells", Mode = 1, Function = CellFunction.PhraseFinal, Provenance = "user",
                Cells =
                [
                    new SyllableCell { FinalRelative = [1, 0, 0], SyllableGroups = [2, 1], AccentedGroup = 0 },
                    new SyllableCell { FinalRelative = [2, 1, 0], SyllableGroups = [1, 1, 1], AccentedGroup = 2 },
                    new SyllableCell { FinalRelative = [3, 1, 0], SyllableGroups = [2, 1] },
                    new SyllableCell { FinalRelative = [1, 1, 0] },
                ],
            };
            store.SaveUserSets([set]);
            var read = Assert.Single(store.LoadUserSets()).Cells;
            Assert.Equal(4, read.Length);
            Assert.Equal([2, 1], read[0].SyllableGroups.ToArray());
            Assert.Equal(0, read[0].AccentedGroup);
            Assert.Equal([1, 1, 1], read[1].SyllableGroups.ToArray());
            Assert.Equal(2, read[1].AccentedGroup);
            Assert.Equal([2, 1], read[2].SyllableGroups.ToArray());
            Assert.Null(read[2].AccentedGroup);
            Assert.True(read[3].SyllableGroups.IsDefaultOrEmpty);
            Assert.Null(read[3].AccentedGroup);

            // a set of cells that say nothing is written without the two new entries
            store.SaveUserSets([new FunctionalCellSet
            {
                Id = "X1_Plain_Cells", Mode = 1, Function = CellFunction.PhraseFinal, Provenance = "user",
                Cells = [new SyllableCell { FinalRelative = [1, 1, 0] }],
            }]);
            string text = File.ReadAllText(store.FilePath);
            Assert.DoesNotContain("SyllableGroups", text);
            Assert.DoesNotContain("AccentedGroup", text);
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }
    }

    [Theory]
    [InlineData(1, 2)]   // [2, 1] accent on the first of the cell's syllables: the word's second-to-last
    [InlineData(2, 1)]   // on the cell's last syllable: the word's last
    [InlineData(0, 3)]   // before the cell: the word's third-to-last
    public void A_words_plans_for_a_cell_keep_the_cells_syllables_last_and_its_accent(int accented, int accentFromEnd)
    {
        var model = new WordSyllableModel(Library().Syllables!);
        var cell = CellSyllables.Of(new SyllableCell { FinalRelative = [1, 0, 0], SyllableGroups = [2, 1], AccentedGroup = accented })!;
        foreach (int notes in new[] { 3, 4, 5, 7, 10 })
        {
            var plans = model.PlansForCell("Termination", notes, 3, cell);
            if (notes == 3 && accented == 0)
            {
                // the word is the cell whole: no syllable lies before it to carry the accent
                Assert.Empty(plans);
                continue;
            }
            Assert.NotEmpty(plans);
            foreach (var (plan, weight) in plans)
            {
                Assert.True(plan.IsValid);
                Assert.True(weight > 0);
                Assert.Equal(1, plan.Words);
                Assert.Equal(accentFromEnd, plan.AccentFromEnd);
                if (notes == 3) Assert.Equal(2, plan.Syllables);
                else Assert.InRange(plan.Syllables, 3, 2 + notes - 3);
            }
        }
    }

    [Fact]
    public void A_cell_that_does_not_say_its_accent_takes_any_accent_the_word_may_take()
    {
        var model = new WordSyllableModel(Library().Syllables!);
        var cell = CellSyllables.Of(new SyllableCell { FinalRelative = [1, 0, 0], SyllableGroups = [2, 1] })!;
        var accents = model.PlansForCell("Termination", 7, 3, cell).Select(p => p.Plan.AccentFromEnd).Distinct().ToList();
        Assert.Contains(2, accents);
        Assert.Contains(3, accents);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void A_closing_word_ending_with_a_cell_that_says_its_syllables_is_laid_as_written(int accented)
    {
        var lib = Library();
        var model = new WordSyllableModel(lib.Syllables!);
        // the cell: two notes on one syllable, then the last note on the last syllable
        var set = new FunctionalCellSet
        {
            Id = "X1_Phrase_Final_Final_Cells", Mode = 1, Function = CellFunction.PhraseFinal, Provenance = "user",
            Cells = [new SyllableCell { FinalRelative = [1, 0, 0], SyllableGroups = [2, 1], AccentedGroup = accented }],
        };
        var cells = ClosingFigures.UserCellsFor("Termination", 1, [set]);
        Assert.NotNull(Assert.Single(cells).Syllables);
        var tables = WordMorphologyTables.Resolve(lib, "Termination", 1, ModalContract.Get(1).TenorDegree,
            new WordKindKnobs { UserCellProbability = 1.0 })!;
        var rng = new Random(20261208);
        int fromUser = 0, longer = 0;
        for (int i = 0; i < 600; i++)
        {
            var w = ProfileWordGenerator.Generate(new ProfileWordRequest
            {
                Tables = tables,
                Context = HeldFillContext.For(1, recitationWord: false),
                UserCells = cells,
                Syllables = model,
            }, rng);
            Assert.NotNull(w);
            if (!w!.FigureFromUserCells) continue;
            fromUser++;
            int n = w.Degrees.Length;
            Assert.Equal([1, 0, 0], w.Degrees.ToArray()[^3..]);
            Assert.Equal(n, w.Begins.Length);
            var plan = w.Syllables!;
            // the cell's notes begin their syllables as written: a syllable, inside it, a syllable
            Assert.Equal(NeumeContext.BeginsSyllable, w.Begins[n - 3]);
            Assert.NotEqual(NeumeContext.BeginsSyllable, w.Begins[n - 2]);
            Assert.Equal(NeumeContext.BeginsSyllable, w.Begins[n - 1]);
            // the cell's two syllables are the word's last two
            int syllables = w.Begins.Count(b => b == NeumeContext.BeginsSyllable);
            Assert.Equal(plan.Syllables, syllables);
            Assert.Equal(syllables - 2, w.Begins.Take(n - 3).Count(b => b == NeumeContext.BeginsSyllable));
            // the accent where the cell says: on its first syllable (the word's second-to-last),
            // or before the cell (the word's third-to-last)
            Assert.Equal(accented == 1 ? 2 : 3, plan.AccentFromEnd);
            if (accented == 0) Assert.True(n > 3);
            if (n > 3) longer++;
        }
        Assert.True(fromUser > 100, $"only {fromUser} words took the cell");
        Assert.True(longer > 0);
    }

    [Fact]
    public void The_profile_tabs_slider_sets_how_often_a_closing_word_takes_a_user_cell()
    {
        Exception? error = null;
        var t = new System.Threading.Thread(() =>
        {
            try
            {
                var suite = new Zylafaun.ViewModels.ChantStudio.ChantSuiteNode();
                var tab = new Zylafaun.Views.Controls.ProfileSettingsEditorControl { Target = suite };
                Assert.Equal(0, tab.CellsSlider.Value);
                tab.CellsSlider.Value = 50;
                Assert.Equal(0.5, suite.WordMorphology.AllKinds!.UserCellProbability);
                // the switches keep their settings, and the slider keeps its own
                tab.SyllablesSwitch.IsChecked = true;
                Assert.Equal(0.5, suite.WordMorphology.AllKinds!.UserCellProbability);
                Assert.True(suite.WordMorphology.SyllablesWithTheMelody);
                // at 0 nothing is set
                tab.CellsSlider.Value = 0;
                Assert.Null(suite.WordMorphology.AllKinds);
                // a setting read from a recipe shows on the slider, and other knobs are kept
                suite.WordMorphology = new WordMorphologySettings
                {
                    AllKinds = new WordKindKnobs { UserCellProbability = 1.0, MoveRepeat = 0.5 },
                };
                Assert.Equal(100, tab.CellsSlider.Value);
                tab.CellsSlider.Value = 0;
                Assert.Equal(0.5, suite.WordMorphology.AllKinds!.MoveRepeat);
                Assert.Null(suite.WordMorphology.AllKinds!.UserCellProbability);
                Assert.Equal(Zylafaun.Views.Controls.ProfileSettingsEditorControl.CellsTitle,
                    Zylafaun.Views.Help.HelpCard.GetTitle(tab.CellsSlider));
            }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(System.Threading.ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    [Fact]
    public void A_cell_that_says_nothing_is_laid_by_the_program_as_before()
    {
        var lib = Library();
        var model = new WordSyllableModel(lib.Syllables!);
        var set = new FunctionalCellSet
        {
            Id = "X1_Phrase_Final_Final_Cells", Mode = 1, Function = CellFunction.PhraseFinal, Provenance = "user",
            Cells = [new SyllableCell { FinalRelative = [1, 0, 0] }],
        };
        var cells = ClosingFigures.UserCellsFor("Termination", 1, [set]);
        Assert.Null(Assert.Single(cells).Syllables);
        var tables = WordMorphologyTables.Resolve(lib, "Termination", 1, ModalContract.Get(1).TenorDegree,
            new WordKindKnobs { UserCellProbability = 1.0 })!;
        var rng = new Random(20261208);
        var layouts = new System.Collections.Generic.HashSet<string>();
        for (int i = 0; i < 400; i++)
        {
            var w = ProfileWordGenerator.Generate(new ProfileWordRequest
            {
                Tables = tables,
                Context = HeldFillContext.For(1, recitationWord: false),
                UserCells = cells,
                Syllables = model,
            }, rng);
            Assert.NotNull(w);
            if (!w!.FigureFromUserCells) continue;
            Assert.Equal([1, 0, 0], w.Degrees.ToArray()[^3..]);
            layouts.Add(string.Join(",", w.Begins.TakeLast(3)));
        }
        // the program lays it more than one way
        Assert.True(layouts.Count > 1);
    }
}
