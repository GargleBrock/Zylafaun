using System;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D435 third amendment: the antiphon's opening word must sound the reciting tone only as
/// often as the corpus's opening words do, by its mode, its length and the kind of word after it.</summary>
public class OpeningWordReachTests
{
    private static readonly WalkerParameters EveryOpeningReaches = WalkerParameters.Default with
    {
        WordEndings = WalkerParameters.Default.WordEndings with { OpeningWordReachesItAsOftenAsTheCorpus = false }
    };

    [Fact]
    public void Before_a_cadence_word_the_corpus_opening_word_seldom_sounds_the_reciting_tone()
    {
        // Mode 1, four notes or more: before an ordinary word 95.1%, before a medial cadence word
        // 37.9%, before a closing word 11.4%.
        Assert.InRange(OpeningWordReach.Share(1, 6, MelodicSegmentKind.Body), 0.9, 1.0);
        Assert.InRange(OpeningWordReach.Share(1, 6, MelodicSegmentKind.Mediatio), 0.3, 0.45);
        Assert.InRange(OpeningWordReach.Share(1, 6, MelodicSegmentKind.Termination), 0.05, 0.2);
        // A word not known to follow reads as any other word.
        Assert.Equal(OpeningWordReach.Share(1, 6, MelodicSegmentKind.Body), OpeningWordReach.Share(1, 6, null));
    }

    [Fact]
    public void A_thin_line_takes_the_line_of_every_mode()
    {
        // Mode 3 has two opening words of four notes or more before a closing word.
        int col = OpeningWordReach.Column(6, MelodicSegmentKind.Termination);
        Assert.True(OpeningWordReach.ByMode[2][col].All < OpeningWordReach.ThinLine);
        long reach = OpeningWordReach.ByMode.Sum(m => m[col].Reach), all = OpeningWordReach.ByMode.Sum(m => m[col].All);
        Assert.Equal((double)reach / all, OpeningWordReach.Share(3, 6, MelodicSegmentKind.Termination));
        Assert.Equal((double)reach / all, OpeningWordReach.Share(9, 6, MelodicSegmentKind.Termination));
    }

    private static double SoundsTenor(WalkerParameters parameters, int mode, MelodicSegmentKind next, int notes)
    {
        int tenor = ModalContract.Get(mode).TenorDegree;
        int n = 300, sounds = 0;
        for (int seed = 0; seed < n; seed++)
        {
            var d = StochasticWordGenerator.Generate(mode, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, notes, new Random(seed * 13 + mode), parameters: parameters, nextWordKind: next);
            if (d.Contains(tenor)) sounds++;
        }
        return (double)sounds / n;
    }

    [Fact]
    public void Before_a_closing_word_fewer_opening_words_sound_the_reciting_tone()
    {
        double now = SoundsTenor(WalkerParameters.Default, 1, MelodicSegmentKind.Termination, 6);
        double before = SoundsTenor(EveryOpeningReaches, 1, MelodicSegmentKind.Termination, 6);
        // (Every opening word required to reach it, a six-note word that repeats notes (D435 fifth
        // amendment) does in a little over half its walks; the nearest try is kept.)
        Assert.True(before > 0.5, $"knob off {before:P1}");
        Assert.True(now < before - 0.25, $"knob on {now:P1}, off {before:P1}");
    }

    [Fact]
    public void Before_an_ordinary_word_the_opening_word_still_sounds_it_nearly_always()
    {
        // (In the antiphon pipeline 88.6% of them do, corpus 96.0%; a bare six-note walk with no
        // phrase around it, fewer.)
        double now = SoundsTenor(WalkerParameters.Default, 1, MelodicSegmentKind.Body, 6);
        Assert.True(now > 0.7, $"knob on {now:P1}");
    }

    // ── D435 fourth amendment ──

    private static readonly WalkerParameters FourthOff = WalkerParameters.Default with
    {
        Opening = WalkerParameters.Default.Opening with { ThreeNoteOpeningFromCorpus = false },
        WordEndings = WalkerParameters.Default.WordEndings with { OpeningLastNoteByWhetherItReaches = false }
    };

    [Fact]
    public void A_three_note_opening_is_a_corpus_three_note_opening()
    {
        var corpus = OpeningWordReach.ThreeNoteOpenings.Where(e => e.Mode == 1 && e.Next == 2)
            .Select(e => (e.First, e.Second, e.Third)).ToHashSet();
        int tenor = ModalContract.Get(1).TenorDegree, sounds = 0, n = 200;
        for (int seed = 0; seed < n; seed++)
        {
            var d = StochasticWordGenerator.Generate(1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, 3, new Random(seed), nextWordKind: MelodicSegmentKind.Body);
            Assert.Equal(3, d.Length);
            Assert.Contains((d[0], d[1], d[2]), corpus);
            if (d.Contains(tenor)) sounds++;
        }
        // The corpus's mode-1 three-note openings before an ordinary word sound it 91.6% of the time.
        Assert.True((double)sounds / n > 0.8, $"sounds the reciting tone {(double)sounds / n:P1}");
    }

    [Fact]
    public void A_thin_three_note_line_is_walked()
    {
        // Mode 3 has no three-note opening before a closing word.
        Assert.Null(OpeningWordReach.DrawThreeNoteOpening(3, MelodicSegmentKind.Termination, new Random(1)));
        Assert.NotNull(OpeningWordReach.DrawThreeNoteOpening(1, MelodicSegmentKind.Termination, new Random(1)));
    }

    [Fact]
    public void An_opening_word_that_need_not_sound_the_reciting_tone_seldom_does()
    {
        // Mode 1, six notes, before a closing word: the corpus's sound it 11.4%. Left free, those
        // that need not sounded it about two times in five.
        // D435 eighth amendment: with "Length by the next word" on (the start) the share is that of
        // the corpus's opening words of four to ten notes (mode 1 before a closing word 12 of 258,
        // 4.7%); off, that of every opening of four notes or more (44 of 343), as the test was written.
        var pooled = WalkerParameters.Default with { Opening = WalkerParameters.Default.Opening with { LengthByNextWord = false } };
        double now = SoundsTenor(pooled, 1, MelodicSegmentKind.Termination, 6);
        double split = SoundsTenor(WalkerParameters.Default, 1, MelodicSegmentKind.Termination, 6);
        Assert.InRange(split, 0.01, 0.10);
        // The walker before the fourth amendment: its knobs off, and the sixth amendment's.
        var beforeFourth = FourthOff with { Opening = FourthOff.Opening with { HighestNoteFromCorpus = false, LongRuns = false } };
        double before = SoundsTenor(beforeFourth, 1, MelodicSegmentKind.Termination, 6);
        Assert.True(now < 0.25, $"knob on {now:P1}");
        // Since the sixth amendment the words that must sound it reach it more often (a drawn highest
        // note at or above it, three times the tries): the share is the corpus's (11.3% when
        // written), and the words that need not still keep below it.
        Assert.InRange(now, 0.06, 0.18);
        Assert.True(now < before - 0.04, $"knob on {now:P1}, off {before:P1}");
    }

    [Fact]
    public void A_reaching_opening_word_takes_a_last_note_of_the_reaching_corpus_words()
    {
        // Before a medial cadence word, mode 1: the corpus's opening words of four notes or more that
        // sound the reciting tone end on it 53.3% of the time; those that never do, never.
        var rng = new Random(5);
        int tenor = ModalContract.Get(1).TenorDegree, onTenor = 0, n = 2000;
        for (int i = 0; i < n; i++)
            if (OpeningWordReach.DrawLastNote(1, MelodicSegmentKind.Mediatio, true, rng) == tenor) onTenor++;
        Assert.InRange((double)onTenor / n, 0.45, 0.6);
        for (int i = 0; i < n; i++)
            Assert.NotEqual(tenor, OpeningWordReach.DrawLastNote(1, MelodicSegmentKind.Mediatio, false, rng));
        Assert.Null(OpeningWordReach.DrawLastNote(3, MelodicSegmentKind.Termination, true, rng));
    }

    // ── D435 fifth amendment ──

    [Fact]
    public void A_long_opening_word_starts_on_a_first_note_of_the_corpus_line()
    {
        // Mode 1 before a closing word: the corpus's long opening words start on the final or the
        // subfinal (94.6%), a few elsewhere; every walked start is one its line holds.
        var held = OpeningWordReach.FirstNotesByReach.Where(e => e.Mode == 1 && e.Next == 0).Select(e => e.First).ToHashSet();
        int onFinal = 0, n = 300;
        for (int seed = 0; seed < n; seed++)
        {
            var d = StochasticWordGenerator.Generate(1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, 6, new Random(seed * 7 + 1), nextWordKind: MelodicSegmentKind.Termination);
            Assert.Contains(d[0], held);
            if (d[0] == 0) onFinal++;
        }
        Assert.InRange((double)onFinal / n, 0.35, 0.8);
    }

    [Fact]
    public void A_long_opening_word_may_repeat_a_note()
    {
        static double WithRepeat(WalkerParameters p)
        {
            int n = 300, with = 0;
            for (int seed = 0; seed < n; seed++)
            {
                var d = StochasticWordGenerator.Generate(1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                    null, 7, new Random(seed), parameters: p, nextWordKind: MelodicSegmentKind.Body);
                if (Enumerable.Range(1, d.Length - 1).Any(i => d[i] == d[i - 1])) with++;
            }
            return (double)with / n;
        }
        // Walked notes only: a corpus initium figure may hold a repeat as written.
        var walked = WalkerParameters.Default with
        {
            Opening = WalkerParameters.Default.Opening with { UseCorpusInitiumFigures = false }
        };
        var refused = walked with
        {
            // D435 sixth amendment: a walk cornered under its drawn highest note repeats the note
            // before as its last resort, so the highest-note draw is off here.
            Opening = walked.Opening with { RepeatWeight = 0, SecondNoteRepeatWeight = 0, LastNoteRepeatWeight = 0, HighestNoteFromCorpus = false }
        };
        // The corpus's opening words of four notes or more repeat a note 88% of the time.
        double on = WithRepeat(walked), off = WithRepeat(refused);
        Assert.True(on > 0.6, $"with a repeat {on:P1}");
        Assert.Equal(0.0, off);
    }

    // ── D435 seventh amendment ──

    [Fact]
    public void A_long_opening_word_often_starts_by_repeating_its_first_note()
    {
        static double SecondRepeatsFirst(WalkerParameters p)
        {
            int n = 400, with = 0;
            for (int seed = 0; seed < n; seed++)
            {
                var d = StochasticWordGenerator.Generate(1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                    null, 7, new Random(seed * 3 + 1), parameters: p, nextWordKind: MelodicSegmentKind.Body);
                if (d[1] == d[0]) with++;
            }
            return (double)with / n;
        }
        // Walked notes only: a corpus initium figure is written as the corpus has it.
        var walked = WalkerParameters.Default with { Opening = WalkerParameters.Default.Opening with { UseCorpusInitiumFigures = false } };
        var oneWeight = walked with { Opening = walked.Opening with { SecondNoteRepeatWeight = walked.Opening.RepeatWeight } };
        // The corpus's long opening words: their second note repeats the first 43.3% of the time.
        double on = SecondRepeatsFirst(walked), off = SecondRepeatsFirst(oneWeight);
        Assert.True(on > off + 0.1, $"second-note weight {on:P1}, the one weight {off:P1}");
        Assert.InRange(on, 0.2, 0.7);
    }

    // ── D435 sixth amendment ──

    private static readonly WalkerParameters SixthOff = WalkerParameters.Default with
    {
        Opening = WalkerParameters.Default.Opening with { HighestNoteFromCorpus = false, LongRuns = false }
    };

    [Fact]
    public void A_long_opening_word_keeps_to_a_corpus_shape()
    {
        // Mode 1 before a closing word: the corpus's long opening words take the note above the final
        // as their highest note 0.4% of the time; drawn apart, the first and last notes left the walk
        // free to turn on it. Every walked word's first, highest and last notes are a shape its line
        // holds, nearly always.
        var held = OpeningWordReach.ShapesByReach.Where(e => e.Mode == 1 && e.Next == 0)
            .Select(e => (e.First, e.Highest, e.Last)).ToHashSet();
        static (double OnTheNoteAbove, double Held) Walk(WalkerParameters p, System.Collections.Generic.HashSet<(int, int, int)> held)
        {
            int n = 400, above = 0, inLine = 0;
            for (int seed = 0; seed < n; seed++)
            {
                var d = StochasticWordGenerator.Generate(1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                    null, 6, new Random(seed * 11 + 3), parameters: p, nextWordKind: MelodicSegmentKind.Termination);
                if (d.Max() == 1) above++;
                if (held.Contains((d[0], d.Max(), d[^1]))) inLine++;
            }
            return ((double)above / n, (double)inLine / n);
        }
        var on = Walk(WalkerParameters.Default, held);
        var off = Walk(SixthOff, held);
        Assert.True(on.OnTheNoteAbove < 0.12 && off.OnTheNoteAbove > 0.15, $"knob on {on.OnTheNoteAbove:P1}, off {off.OnTheNoteAbove:P1}, in a shape of the line {on.Held:P1}");
        Assert.True(on.OnTheNoteAbove < off.OnTheNoteAbove - 0.05, $"knob on {on.OnTheNoteAbove:P1}, off {off.OnTheNoteAbove:P1}");
        Assert.True(on.Held > 0.85, $"in a shape of the line {on.Held:P1}");
    }

    [Fact]
    public void A_drawn_shape_is_one_the_line_holds()
    {
        var rng = new Random(9);
        var never = OpeningWordReach.ShapesByReach.Where(e => e.Mode == 1 && e.Next == 0 && !e.Reaches)
            .Select(e => (e.First, e.Highest, e.Last)).ToHashSet();
        int belowFinal = 0, n = 4000;
        for (int i = 0; i < n; i++)
        {
            var s = OpeningWordReach.DrawShape(1, MelodicSegmentKind.Termination, false, rng)!.Value;
            Assert.Contains(s, never);
            if (s.Highest <= 0) belowFinal++;
        }
        // The corpus's: 65 of 263 stay at or below the final.
        Assert.InRange((double)belowFinal / n, 0.2, 0.3);
        // Mode 3 has two long opening words before a closing word.
        Assert.Null(OpeningWordReach.DrawShape(3, MelodicSegmentKind.Termination, false, rng));
    }

    [Fact]
    public void An_opening_word_may_sound_one_pitch_four_times_running()
    {
        static double RunOfFour(WalkerParameters p)
        {
            int n = 400, with = 0;
            for (int seed = 0; seed < n; seed++)
            {
                var d = StochasticWordGenerator.Generate(1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                    null, 9, new Random(seed * 5 + 2), parameters: p, nextWordKind: MelodicSegmentKind.Termination);
                for (int i = 3; i < d.Length; i++)
                    if (d[i] == d[i - 1] && d[i] == d[i - 2] && d[i] == d[i - 3]) { with++; break; }
            }
            return (double)with / n;
        }
        // Walked notes only: a corpus initium figure is written as the corpus has it.
        var walked = WalkerParameters.Default with { Opening = WalkerParameters.Default.Opening with { UseCorpusInitiumFigures = false } };
        // With long runs off, a walk cornered under its drawn highest note still repeats the note
        // before as its last resort, so the walker before the amendment is both knobs off.
        var refused = walked with { Opening = walked.Opening with { LongRuns = false, HighestNoteFromCorpus = false } };
        double on = RunOfFour(walked), off = RunOfFour(refused);
        Assert.True(on > 0.05, $"long runs on {on:P1}");
        Assert.True(off < 0.02, $"long runs off {off:P1}");
    }

    [Fact]
    public void Every_mode_and_kind_has_a_share()
    {
        foreach (int mode in Enumerable.Range(1, 8))
            foreach (MelodicSegmentKind? next in new MelodicSegmentKind?[] { null, MelodicSegmentKind.Termination, MelodicSegmentKind.Mediatio, MelodicSegmentKind.Body })
                foreach (int notes in new[] { 3, 4, 10 })
                    Assert.InRange(OpeningWordReach.Share(mode, notes, next), 0.0, 1.0);
    }

    /// <summary>The shipped table is the corpus's, measured again from the Cantus Database folder
    /// (skipped when it is absent).</summary>
    [Fact]
    public void The_shipped_counts_match_the_corpus()
    {
        var corpus = CantusDatabaseCorpusFolder.TryLoad();
        if (corpus is null) return;
        var opt = WordMorphologyMeasurementOptions.Default;
        var segOptions = CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();
        var counts = Enumerable.Range(0, 8).Select(_ => new (long Reach, long All)[6]).ToArray();
        var longCounts = Enumerable.Range(0, 8).Select(_ => new (long Reach, long All)[3]).ToArray(); // D435 eighth amendment
        var threes = new System.Collections.Generic.Dictionary<(int, int, int, int, int), long>();
        var lasts = new System.Collections.Generic.Dictionary<(int, int, bool, int), long>();
        var firsts = new System.Collections.Generic.Dictionary<(int, int, bool, int), long>();
        var shapes = new System.Collections.Generic.Dictionary<(int, int, bool, int, int, int), long>();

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
            int tenor = ModalContract.Get(r.Mode).TenorDegree;
            for (int wi = 0; wi < words.Count; wi++)
            {
                if (words[wi].Kind != MelodicSegmentKind.Initium || words[wi].NoteIndices.Length < 3) continue;
                MelodicSegmentKind? next = wi + 1 < words.Count ? words[wi + 1].Kind : null;
                int col = OpeningWordReach.Column(words[wi].NoteIndices.Length, next);
                bool reaches = words[wi].NoteIndices.Any(i => degrees[i] == tenor);
                var cell = counts[r.Mode - 1][col];
                counts[r.Mode - 1][col] = (cell.Reach + (reaches ? 1 : 0), cell.All + 1);
                if (words[wi].NoteIndices.Length >= OpeningWordReach.LongFrom)
                {
                    var lc = longCounts[r.Mode - 1][col / 2];
                    longCounts[r.Mode - 1][col / 2] = (lc.Reach + (reaches ? 1 : 0), lc.All + 1);
                }
                // D435 fourth amendment: three-note words as written; longer ones' last notes by reach.
                int next3 = next switch { MelodicSegmentKind.Termination => 0, MelodicSegmentKind.Mediatio => 1, _ => 2 };
                var d = words[wi].NoteIndices.Select(i => degrees[i]).ToArray();
                if (d.Length == 3)
                    threes[(r.Mode, next3, d[0], d[1], d[2])] = threes.GetValueOrDefault((r.Mode, next3, d[0], d[1], d[2])) + 1;
                else
                {
                    lasts[(r.Mode, next3, reaches, d[^1])] = lasts.GetValueOrDefault((r.Mode, next3, reaches, d[^1])) + 1;
                    firsts[(r.Mode, next3, reaches, d[0])] = firsts.GetValueOrDefault((r.Mode, next3, reaches, d[0])) + 1;
                    // D435 sixth amendment: first, highest and last notes together.
                    var shape = (r.Mode, next3, reaches, d[0], d.Max(), d[^1]);
                    shapes[shape] = shapes.GetValueOrDefault(shape) + 1;
                }
            }
        }
        // D295 first amendment (2026-11-30): every table printed as the source writes it, so it
        // can be put in when the corpus reading changes.
        static string B(bool b) => b ? "true" : "false";
        string measured = "MEASURED:\nby mode:\n" + string.Join("\n", counts.Select((l, m) =>
                $"        [{string.Join(", ", l.Select(x => $"({x.Reach}, {x.All})"))}], // mode {m + 1}"))
            + "\nlong (eleven notes or more):\n" + string.Join("\n", longCounts.Select((l, m) =>
                $"        [{string.Join(", ", l.Select(x => $"({x.Reach}, {x.All})"))}], // mode {m + 1}"))
            + "\nthrees:\n" + string.Join("\n", threes.OrderBy(kv => kv.Key).Select(kv =>
                $"        ({kv.Key.Item1}, {kv.Key.Item2}, {kv.Key.Item3}, {kv.Key.Item4}, {kv.Key.Item5}, {kv.Value}),"))
            + "\nlasts:\n" + string.Join("\n", lasts.OrderBy(kv => kv.Key).Select(kv =>
                $"        ({kv.Key.Item1}, {kv.Key.Item2}, {B(kv.Key.Item3)}, {kv.Key.Item4}, {kv.Value}),"))
            + "\nfirsts:\n" + string.Join("\n", firsts.OrderBy(kv => kv.Key).Select(kv =>
                $"        ({kv.Key.Item1}, {kv.Key.Item2}, {B(kv.Key.Item3)}, {kv.Key.Item4}, {kv.Value}),"))
            + "\nshapes:\n" + string.Join("\n", shapes.OrderBy(kv => kv.Key).Select(kv =>
                $"        ({kv.Key.Item1}, {kv.Key.Item2}, {B(kv.Key.Item3)}, {kv.Key.Item4}, {kv.Key.Item5}, {kv.Key.Item6}, {kv.Value}),"));
        Assert.True(threes.Count == OpeningWordReach.ThreeNoteOpenings.Length, measured);
        foreach (var e in OpeningWordReach.ThreeNoteOpenings)
            Assert.True(threes.GetValueOrDefault((e.Mode, e.Next, e.First, e.Second, e.Third)) == e.Count, $"three-note opening {e}\n" + measured);
        Assert.True(lasts.Count == OpeningWordReach.LastNotesByReach.Length, measured);
        foreach (var e in OpeningWordReach.LastNotesByReach)
            Assert.True(lasts.GetValueOrDefault((e.Mode, e.Next, e.Reaches, e.Last)) == e.Count, $"last note {e}\n" + measured);
        Assert.True(firsts.Count == OpeningWordReach.FirstNotesByReach.Length, measured);
        foreach (var e in OpeningWordReach.FirstNotesByReach)
            Assert.True(firsts.GetValueOrDefault((e.Mode, e.Next, e.Reaches, e.First)) == e.Count, $"first note {e}\n" + measured);
        Assert.True(shapes.Count == OpeningWordReach.ShapesByReach.Length, measured);
        foreach (var e in OpeningWordReach.ShapesByReach)
            Assert.True(shapes.GetValueOrDefault((e.Mode, e.Next, e.Reaches, e.First, e.Highest, e.Last)) == e.Count, $"shape {e}\n" + measured);
        for (int m = 0; m < 8; m++)
            Assert.True(OpeningWordReach.ByMode[m].SequenceEqual(counts[m]), measured);
        Assert.True(OpeningWordReach.LongByMode.Length == 8, measured);
        for (int m = 0; m < 8; m++)
            Assert.True(OpeningWordReach.LongByMode[m].SequenceEqual(longCounts[m]), measured);
    }
}
