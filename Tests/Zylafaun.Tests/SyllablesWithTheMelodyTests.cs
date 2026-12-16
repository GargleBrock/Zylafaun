using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.NoteRoles;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D462 third and fourth amendments (2026-12-07, 2026-12-08): A WORD'S SYLLABLES ARE MADE
/// WITH ITS MELODY. Behind the suite's switch "Syllables with the melody" (off at start): each
/// word's syllable count and accent drawn first, each note drawn together with what it begins,
/// knowing its whole neume so far and its syllable's place from the accent; a closing word's
/// figure laid on its last syllables by its accent; the notes marked with what they begin and
/// the accent; a breathing place inside a long word at a syllable's end.</summary>
public class SyllablesWithTheMelodyTests
{
    [Theory]
    [InlineData("dominus", "do mi nus")]
    [InlineData("gloria", "glo ri a")]
    [InlineData("alleluia", "al le lu ia")]
    [InlineData("eius", "e ius")]
    [InlineData("sanctus", "sanc tus")]
    [InlineData("quoniam", "quo ni am")]
    [InlineData("caelum", "cae lum")]
    [InlineData("iustitiae", "ius ti ti ae")]
    [InlineData("patris", "pa tris")]
    [InlineData("Iurávi", "iu ra vi")]
    public void A_Latin_word_is_divided_into_its_syllables(string word, string syllables)
        => Assert.Equal(syllables, string.Join(" ", LatinSyllables.Syllabify(word)));

    [Theory]
    [InlineData("deus", 2)]          // two syllables: the first
    [InlineData("aeternam", 2)]      // the second-to-last is closed
    [InlineData("gloria", 3)]        // the second-to-last ends in a vowel before a vowel
    [InlineData("dominus", null)]    // the spelling does not settle it
    [InlineData("in", 1)]
    public void The_accent_is_read_from_the_spelling_where_it_settles_it(string word, int? fromEnd)
        => Assert.Equal(fromEnd, LatinSyllables.AccentFromEndByRule(LatinSyllables.Syllabify(word)));

    [Fact]
    public void The_look_up_key_makes_the_manuscripts_and_the_books_spellings_alike()
    {
        Assert.Equal(LatinSyllables.Key("mihi"), LatinSyllables.Key("michi"));
        Assert.Equal(LatinSyllables.Key("gratia"), LatinSyllables.Key("gracia"));
        Assert.Equal(LatinSyllables.Key("caelum"), LatinSyllables.Key("celum"));
        Assert.Equal(LatinSyllables.Key("jerusalem"), LatinSyllables.Key("hierusalem"));
        Assert.NotEqual(LatinSyllables.Key("dominus"), LatinSyllables.Key("domine"));
    }

    [Fact]
    public void The_books_words_are_read_from_a_gabc_text_with_their_accents()
    {
        var words = GregoBaseAccentList.WordsOf(
            "name:x;\n%%\n(c4) AL(g)le(g)lú(gggvFE'f)ia.(d.) *(;) <i>ij.</i>(de) <sp>V/</sp>.(::) Ju(g)rá(g)vi,(d.) (,) et(de)").ToList();
        Assert.Equal(["AL le lú ia", "Ju rá vi", "et"], words.Select(w => string.Join(" ", w)));
        Assert.True(LatinSyllables.HasAcute(words[0][2]));
        Assert.False(LatinSyllables.HasAcute(words[0][1]));
    }

    [Fact]
    public void A_neumes_moves_so_far_are_named_and_read_back()
    {
        int p = 0;
        foreach (int d in new[] { 0, 1, 1 }) p = NeumeContext.Append(p, d);
        Assert.Equal("udd", NeumeContext.Name(p));
        Assert.Equal(p, NeumeContext.Parse("udd"));
        int longer = NeumeContext.Append(p, 2);
        Assert.Equal("~ddr", NeumeContext.Name(longer));
        Assert.Equal(longer, NeumeContext.Parse("~ddr"));
        Assert.Equal(NeumeContext.Parse("dr"), NeumeContext.LastTwo(longer));
        Assert.True(NeumeContext.IsNode(NeumeContext.BeginsSyllable, 0, 0));
        Assert.False(NeumeContext.IsNode(NeumeContext.BeginsNeume, 0, 0));       // only the word's first note has no move before it
        Assert.True(NeumeContext.IsNode(NeumeContext.BeginsNothing, 3, p));       // a step down, the neume's last move down
        Assert.False(NeumeContext.IsNode(NeumeContext.BeginsNothing, 2, p));      // a step up does not end "udd"
    }

    private static WordMorphologyLibrary Library()
        => WordMorphologyLibraryStore.Read(WordMorphologyLibraryStore.NewestVersion()!.Value).Library!;

    private static WordSyllableModel Model() => new(Library().Syllables!);

    [Fact]
    public void The_newest_library_holds_the_syllable_tables_and_the_switch_is_off_at_start()
    {
        var library = Library();
        Assert.True(library.Version >= 14);
        Assert.NotNull(library.Syllables);
        Assert.NotEmpty(library.Syllables!.UnitLayouts);
        Assert.NotEmpty(library.Syllables.WordAccents);
        // the opening and a recitation hold several text words; an ordinary word is one
        Assert.Contains(library.Syllables.UnitLayouts, r => r.Kind == "Initium" && r.WordSyllables.Length > 1);
        Assert.All(library.Syllables.UnitLayouts.Where(r => r.Kind == "Body"), r => Assert.Single(r.WordSyllables));
        Assert.NotEmpty(library.Syllables.NoteSteps);
        Assert.NotEmpty(library.Syllables.FigureLayouts);
        Assert.Contains(library.Syllables.NoteSteps, r => r.NextBegins == NeumeContext.EndsWord);
        Assert.Null(new WordMorphologySettings().SyllablesWithTheMelody);
        Assert.True(new WordMorphologySettings().IsEmpty);
        Assert.False(new WordMorphologySettings { SyllablesWithTheMelody = true }.IsEmpty);
        Assert.Null(new ChantSuiteNode().WordMorphology?.SyllablesWithTheMelody);
    }

    [Fact]
    public void A_words_plans_hold_no_more_syllables_than_notes_and_an_accent_inside_the_word()
    {
        var model = Model();
        foreach (string row in new[] { "Body", "Initium", "Termination", "Mediatio", "Tenor", "InternalTermination", "ConjunctiveClosure" })
            foreach (int n in new[] { 1, 2, 3, 5, 9, 17, 40, 70 })
            {
                var plans = model.PlansFor(row, n, new Random(n));
                Assert.NotEmpty(plans);
                Assert.All(plans, p =>
                {
                    Assert.True(p.Plan.IsValid);
                    Assert.InRange(p.Plan.Syllables, 1, n);
                    Assert.Equal(p.Plan.Syllables, p.Plan.WordSyllables.Sum());
                    // each text word carries one accent, on one of its own syllables
                    Assert.Equal(p.Plan.Words, Enumerable.Range(0, p.Plan.Syllables).Count(p.Plan.IsAccented));
                    Assert.Equal(p.Plan.Words, Enumerable.Range(0, p.Plan.Syllables).Count(p.Plan.BeginsWord));
                    Assert.True(p.Weight > 0);
                });
            }
        // a word of one syllable is accented on it, of two on the first
        Assert.Equal((1, 1.0), Assert.Single(model.AccentsOf("Body", 1)));
        Assert.Equal((2, 1.0), Assert.Single(model.AccentsOf("Body", 2)));
        // an opening of many notes is, more often than not, several text words
        var opening = model.LayoutsFor("Initium", 12);
        Assert.True(opening.Where(l => l.WordSyllables.Length > 1).Sum(l => l.Weight) > opening.Where(l => l.WordSyllables.Length == 1).Sum(l => l.Weight));
        // the places of a unit of two text words: each word's syllables from its own accent, its last syllable marked
        var two = new SyllablePlan([2, 3], [2, 2]);
        Assert.Equal(5, two.Syllables);
        Assert.Equal([true, false, true, false, false], Enumerable.Range(0, 5).Select(two.BeginsWord));
        Assert.Equal([true, false, false, true, false], Enumerable.Range(0, 5).Select(two.IsAccented));
        Assert.Equal(WordSyllableModel.PlaceOf(1, 0, 2), two.PlaceOf(1));
        Assert.Equal(WordSyllableModel.PlaceOf(0, 1, 3), two.PlaceOf(2));
        Assert.False(new SyllablePlan([2, 3], [2, 4]).IsValid);
        Assert.Equal(1.0, model.AccentsFor("Body", 4).Sum(p => p.Weight), 6);
    }

    [Fact]
    public void After_a_note_the_outcomes_shares_sum_to_one()
    {
        var model = Model();
        for (int place = 0; place < WordSyllableModel.Places; place++)
            for (int node = 0; node < model.NodeCount; node++)
            {
                double sum = 0;
                for (int o = 0; o < WordSyllableModel.Outcomes; o++) sum += model.Share[(place * model.NodeCount + node) * WordSyllableModel.Outcomes + o];
                Assert.Equal(1.0, sum, 6);
            }
    }

    private static (WordMorphologyRowTables Tables, HeldFillContext Context) Body(int mode)
    {
        var library = Library();
        var contract = ModalContract.Get(mode);
        var tables = WordMorphologyTables.Resolve(library, "Body", mode, contract.TenorDegree,
            WordMorphologySettingsResolver.Resolve("Body", null, null, new WordMorphologySettings()), 0)!;
        return (tables, HeldFillContext.For(mode, recitationWord: false));
    }

    private static int SyllablesOf(ImmutableArray<int> begins) => begins.Count(b => b == NeumeContext.BeginsSyllable);

    [Fact]
    public void A_filled_word_keeps_its_outline_and_begins_exactly_its_syllables()
    {
        var model = Model();
        var (tables, context) = Body(1);
        var rng = new Random(11);
        int made = 0;
        foreach (var (n, r, start, end) in new[] { (2, 1, 0, 1), (3, 2, 0, 0), (5, 3, 1, 0), (6, 2, 2, 2), (8, 4, 0, 2), (12, 5, 0, 0) })
            foreach (var plan in new[] { new SyllablePlan(1, 1), new SyllablePlan(2, 2), new SyllablePlan(3, 2), new SyllablePlan(3, 3), new SyllablePlan(5, 2) })
            {
                if (plan.Syllables > n) continue;
                for (int lowest = Math.Max(start, end) - r; lowest <= Math.Min(start, end); lowest++)
                {
                    int contour = HeldWordFill.ContourOf(start, end, lowest, r, context.LevelAmbitusMax, context.ContourMinRise);
                    var outline = new DrawnWordOutline(n, r, contour, null, start, end);
                    var held = context with { LowestNote = lowest, HighestNote = lowest + r };
                    for (int k = 0; k < 5; k++)
                    {
                        if (SyllabicWordFill.Fill(outline, tables, held, model, plan, rng) is not { } fill) continue;
                        made++;
                        Assert.Equal(n, fill.Notes.Length);
                        Assert.Equal(n, fill.Begins.Length);
                        Assert.Equal(start, fill.Notes[0]);
                        Assert.Equal(end, fill.Notes[^1]);
                        Assert.Equal(lowest, fill.Notes.Min());
                        Assert.Equal(lowest + r, fill.Notes.Max());
                        Assert.Equal(NeumeContext.BeginsSyllable, fill.Begins[0]);
                        Assert.Equal(plan.Syllables, SyllablesOf(fill.Begins));
                        for (int i = 1; i < n; i++) Assert.True(Math.Abs(fill.Notes[i] - fill.Notes[i - 1]) <= HeldWordFill.MaxMove);
                    }
                }
            }
        Assert.True(made > 100, $"only {made} words could be filled");
    }

    [Fact]
    public void A_unit_of_several_text_words_is_filled_with_each_words_syllables_and_marked_with_their_starts_and_accents()
    {
        var model = Model();
        var (tables, context) = Body(1);
        var rng = new Random(17);
        var plan = new SyllablePlan([2, 1, 3], [2, 1, 2]);
        var outline = new DrawnWordOutline(10, 4, HeldWordFill.ContourOf(0, 2, 0, 4, context.LevelAmbitusMax, context.ContourMinRise), null, 0, 2);
        var held = context with { LowestNote = 0, HighestNote = 4 };
        int made = 0;
        for (int k = 0; k < 20; k++)
        {
            if (SyllabicWordFill.Fill(outline, tables, held, model, plan, rng) is not { } fill) continue;
            made++;
            Assert.Equal(6, SyllablesOf(fill.Begins));
            var flags = ChantWordProjectionEngine.WithSyllables(
                [.. Enumerable.Repeat(ChantNoteFlags.StartOfNeume, 10)], fill.Begins, plan);
            // three text words: the second and third begin with a word mark; three accents
            Assert.Equal(2, flags.Count(x => (x & ChantNoteFlags.StartOfWord) != 0));
            Assert.Equal(3, flags.Count(x => (x & ChantNoteFlags.AccentWord) != 0));
            Assert.All(flags.Where(x => (x & (ChantNoteFlags.StartOfWord | ChantNoteFlags.AccentWord)) != 0),
                x => Assert.True((x & ChantNoteFlags.StartOfSyllable) != 0));
        }
        Assert.True(made > 0);
        // laid on finished notes, the same unit keeps its three words
        var laid = SyllabicWordFill.LayOn([0, 1, 2, 2, 1, 0, 1, 3, 4, 2], model, [(plan, 1.0)], rng);
        Assert.NotNull(laid);
        Assert.Equal(6, SyllablesOf(laid!.Value.Fill.Begins));
    }

    [Fact]
    public void A_fixed_endings_notes_and_what_they_begin_are_kept()
    {
        var model = Model();
        var (tables, context) = Body(1);
        var rng = new Random(5);
        ImmutableArray<int> ending = [1, 0, 0];
        ImmutableArray<int> begins = [NeumeContext.BeginsSyllable, NeumeContext.BeginsNothing, NeumeContext.BeginsSyllable];
        var outline = new DrawnWordOutline(6, 3, HeldWordFill.ContourOf(2, 0, 0, 3, context.LevelAmbitusMax, context.ContourMinRise), null, 2, 0);
        var held = context with { LowestNote = 0, HighestNote = 3 };
        int made = 0;
        for (int k = 0; k < 20; k++)
        {
            if (SyllabicWordFill.Fill(outline, tables, held, model, new SyllablePlan(3, 3), rng, ending, begins) is not { } fill) continue;
            made++;
            Assert.Equal(ending.ToArray(), fill.Notes.TakeLast(3).ToArray());
            Assert.Equal(begins.ToArray(), fill.Begins.TakeLast(3).ToArray());
            Assert.Equal(3, SyllablesOf(fill.Begins));
        }
        Assert.True(made > 0);
        // a layout the word cannot hold: more syllable starts than the plan's syllables
        Assert.Null(SyllabicWordFill.Fill(outline, tables, held, model, new SyllablePlan(1, 1), rng, ending, begins));
    }

    [Fact]
    public void Syllables_laid_on_finished_notes_keep_the_notes_and_a_stored_words_syllables()
    {
        var model = Model();
        var rng = new Random(3);
        int[] notes = [0, 1, 2, 2, 1, 0, 0];
        var free = SyllabicWordFill.LayOn(notes, model, model.PlansFor("Body", notes.Length, rng), rng);
        Assert.NotNull(free);
        Assert.Equal(notes, free!.Value.Fill.Notes);
        Assert.Equal(free.Value.Plan.Syllables, SyllablesOf(free.Value.Fill.Begins));
        Assert.Equal(NeumeContext.BeginsSyllable, free.Value.Fill.Begins[0]);

        int[] sizes = [3, 1, 2, 1];
        for (int k = 0; k < 10; k++)
        {
            var stored = SyllabicWordFill.LayOn(notes, model, model.AccentsFor("Body", sizes.Length), rng, sizes);
            Assert.NotNull(stored);
            var begins = stored!.Value.Fill.Begins;
            Assert.Equal(4, stored.Value.Plan.Syllables);
            Assert.Equal([0, 3, 4, 6], Enumerable.Range(0, notes.Length).Where(i => begins[i] == NeumeContext.BeginsSyllable));
        }
        // no plan of three syllables lies on a word stored with four
        Assert.Null(SyllabicWordFill.LayOn(notes, model, model.AccentsFor("Body", 3), rng, sizes));
    }

    [Fact]
    public void A_word_made_with_its_syllables_is_marked_with_what_its_notes_begin_and_its_accent()
    {
        var flags = ImmutableArray.Create(
            ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,
            ChantNoteFlags.StartOfNeume, ChantNoteFlags.StartOfNeume, ChantNoteFlags.StartOfNeume,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal);
        ImmutableArray<int> begins = [NeumeContext.BeginsSyllable, NeumeContext.BeginsNothing, NeumeContext.BeginsSyllable,
            NeumeContext.BeginsNeume, NeumeContext.BeginsSyllable];
        var marked = ChantWordProjectionEngine.WithSyllables(flags, begins, new SyllablePlan(3, 2));
        Assert.Equal(ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume | ChantNoteFlags.StartOfSyllable, marked[0]);
        Assert.Equal(ChantNoteFlags.None, marked[1]);
        Assert.Equal(ChantNoteFlags.StartOfNeume | ChantNoteFlags.StartOfSyllable | ChantNoteFlags.AccentWord, marked[2]);
        Assert.Equal(ChantNoteFlags.StartOfNeume, marked[3]);
        Assert.Equal(ChantNoteFlags.StartOfNeume | ChantNoteFlags.StartOfSyllable | ChantNoteFlags.CadenceFinal, marked[4]);
        // a word made without syllables keeps its marks
        Assert.Equal(flags, ChantWordProjectionEngine.WithSyllables(flags, [], null));
    }

    private sealed record Sung(int Pitch, double Length, double GapAfter, ChantNoteFlags Flags, Guid Word);

    private static (List<Sung> Notes, int InsideWords) Sing(int seed, int mode, bool syllables, bool breathing)
    {
        const double Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        var suite = new ChantSuiteNode { ArsisThesisDials = ArsisThesisControls.Starting };
        suite.Children.Add(new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode });
        var recipe = ChantGenerationRecipeService.Build(suite, seed, RhythmApproach.PseudoMetric, "System", "Syllables", null, null);
        recipe.PseudoMetricRhythm = new RhythmRealizationParameters
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0, UsageWeightSedecuplum = 0.0,
            CadenceFinalMedialRatio = 0, CadenceFinalClosingRatio = 0, CadenceFinalChantEndRatio = 0,
            BreathingPlaces = breathing,
        };
        BreathPlacement.BreathingPlacesInsideWords = 0;
        var asset = HeadlessChantAssetPipeline.Generate(recipe, seed, "Syllables", mode, root =>
        {
            root.WordMaker = ChantWordMaker.Profile;
            if (syllables) root.WordMorphology = (root.WordMorphology ?? new WordMorphologySettings()) with { SyllablesWithTheMelody = true };
            var vm = new StructuralTimelineViewModel();
            foreach (var unit in root.Children.OfType<ChantUnitNode>())
            {
                unit.Children.Clear();
                vm.FinishTree(unit, new Random(seed * 31));
            }
        });
        int inside = BreathPlacement.BreathingPlacesInsideWords;
        Assert.NotNull(asset);
        var raw = new List<(double Start, double Length, int Pitch, ChantNoteFlags Flags, Guid Word, bool Repeat)>();
        bool tieOn = false;
        foreach (var n in asset!.Bars.SelectMany(b => b.Events).OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime))
        {
            double start = n.AbsoluteStartTime / Q, len = (n.MetricChronons ?? 0) / Q;
            if (tieOn && raw.Count > 0 && Math.Abs(raw[^1].Start + raw[^1].Length - start) < 1e-9)
                raw[^1] = raw[^1] with { Length = raw[^1].Length + len };
            else
            {
                var role = ChantNoteRole.Read(n.Role);
                raw.Add((start, len, n.MidiNoteNum, role?.NoteFlags ?? ChantNoteFlags.None, n.ProgenitorLink?.SchematicId ?? Guid.Empty,
                    role is { IsRepercussionRepetition: true }));
            }
            tieOn = n.TiedRight;
        }
        var notes = new List<Sung>();
        for (int i = 0; i < raw.Count; i++)
        {
            double gap = i + 1 < raw.Count ? Math.Max(0, raw[i + 1].Start - (raw[i].Start + raw[i].Length)) : 0;
            if (!raw[i].Repeat) notes.Add(new Sung(raw[i].Pitch, raw[i].Length, gap, raw[i].Flags, raw[i].Word));
        }
        return (notes, inside);
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(4, 11)]
    [InlineData(8, 29)]
    public void With_the_switch_off_no_note_is_marked_as_beginning_a_syllable_and_with_it_on_every_word_is(int mode, int seed)
    {
        var (off, _) = Sing(seed, mode, syllables: false, breathing: false);
        Assert.DoesNotContain(off, n => (n.Flags & ChantNoteFlags.StartOfSyllable) != 0);
        Assert.All(off, n => Assert.True((n.Flags & ChantNoteFlags.StartOfNeume) != 0));

        var (on, _) = Sing(seed, mode, syllables: true, breathing: false);
        var words = on.GroupBy(n => n.Word).ToList();
        Assert.True(words.Count >= 3);
        foreach (var word in words)
        {
            var list = word.ToList();
            // the word's first note begins a syllable, a syllable's first note a neume, and one note carries the accent
            Assert.True((list[0].Flags & ChantNoteFlags.StartOfSyllable) != 0);
            Assert.All(list, n => Assert.True((n.Flags & ChantNoteFlags.StartOfSyllable) == 0 || (n.Flags & ChantNoteFlags.StartOfNeume) != 0));
            // one accent for each text word of the unit (the opening and a recitation hold several)
            Assert.Equal(1 + list.Skip(1).Count(n => (n.Flags & ChantNoteFlags.StartOfWord) != 0),
                list.Count(n => (n.Flags & ChantNoteFlags.AccentWord) != 0));
            Assert.Contains(list, n => (n.Flags & ChantNoteFlags.AccentWord) != 0 && (n.Flags & ChantNoteFlags.StartOfSyllable) != 0);
        }
        // some note lies inside a neume: no longer is every note a neume's first
        Assert.Contains(on, n => (n.Flags & ChantNoteFlags.StartOfNeume) == 0);
    }

    [Fact]
    public void With_breathing_places_on_a_long_word_holds_a_note_at_a_syllables_end()
    {
        int places = 0;
        for (int seed = 1; seed <= 40 && places < 3; seed++)
        {
            var (notes, inside) = Sing(seed, 1 + seed % 8, syllables: true, breathing: true);
            places += inside;
            if (inside == 0) continue;
            // a note held a minim inside a word, the next note beginning a syllable of the same word
            Assert.Contains(Enumerable.Range(0, notes.Count - 1), i =>
                notes[i].Length >= 1.75 && notes[i].GapAfter < 1e-9 && notes[i + 1].Word == notes[i].Word
                && (notes[i + 1].Flags & ChantNoteFlags.StartOfSyllable) != 0);
        }
        Assert.True(places > 0, "no breathing place was made inside a word in forty antiphons");

        // without the syllables no word has a syllable's end to breathe at
        var (_, none) = Sing(1, 1, syllables: false, breathing: true);
        Assert.Equal(0, none);
    }

    [Fact]
    public void The_profile_tabs_switch_sets_the_suites_setting()
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                var suite = new ChantSuiteNode();
                var tab = new ProfileSettingsEditorControl { Target = suite };
                Assert.False(tab.SyllablesSwitch.IsChecked);
                tab.SyllablesSwitch.IsChecked = true;
                Assert.True(suite.WordMorphology.SyllablesWithTheMelody);
                // the other switches keep their settings
                tab.RangeBox.IsChecked = true;
                Assert.True(suite.WordMorphology.SyllablesWithTheMelody);
                tab.SyllablesSwitch.IsChecked = false;
                Assert.Null(suite.WordMorphology.SyllablesWithTheMelody);
                Assert.True(suite.WordMorphology.RangeFromARealAntiphon);
                suite.WordMorphology = new WordMorphologySettings { SyllablesWithTheMelody = true };
                Assert.True(tab.SyllablesSwitch.IsChecked);
                Assert.Equal(ProfileSettingsEditorControl.SyllablesTitle, Views.Help.HelpCard.GetTitle(tab.SyllablesSwitch));
            }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }
}
