using System;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D435 first amendment: the antiphon's opening word must reach the reciting tone, and
/// its last note is drawn from the corpus's opening words by the kind of word after it.</summary>
public class OpeningWordLastNotesTests
{
    private static double TenorShare(long[][] table)
    {
        long all = 0, onTenor = 0;
        for (int m = 1; m <= 8; m++)
        {
            int tenor = ModalContract.Get(m).TenorDegree;
            var line = table[m - 1];
            all += line.Sum();
            int col = tenor - OpeningWordLastNotes.MinDegree;
            if (col >= 0 && col < line.Length) onTenor += line[col];
        }
        return (double)onTenor / all;
    }

    [Fact]
    public void Before_a_closing_word_the_opening_word_seldom_ends_on_the_reciting_tone()
    {
        double closing = TenorShare(OpeningWordLastNotes.BeforeClosingWord);
        double medial = TenorShare(OpeningWordLastNotes.BeforeMedialCadenceWord);
        Assert.True(closing < medial, $"before a closing word {closing:P1}, before a medial one {medial:P1}");
        Assert.InRange(closing, 0.0, 0.15);
    }

    [Fact]
    public void Every_mode_draws_a_last_note_whatever_comes_next()
    {
        var rng = new Random(7);
        foreach (int mode in Enumerable.Range(1, 8))
            foreach (MelodicSegmentKind? next in new MelodicSegmentKind?[] { null, MelodicSegmentKind.Termination, MelodicSegmentKind.Mediatio, MelodicSegmentKind.Body })
            {
                var drawn = OpeningWordLastNotes.DrawBefore(mode, next, rng);
                Assert.NotNull(drawn);
                Assert.InRange(drawn!.Value, OpeningWordLastNotes.MinDegree, OpeningWordLastNotes.MaxDegree);
            }
        Assert.Null(OpeningWordLastNotes.DrawBefore(9, null, rng));
    }

    private static (double EndsOnTenor, double SoundsTenor) WalkOpenings(WalkerParameters parameters, PhraseTypeKind? type)
    {
        long all = 0, ends = 0, sounds = 0;
        for (int mode = 1; mode <= 8; mode++)
        {
            var modal = ModalContract.Get(mode);
            var contract = type is { } t ? PhraseRealizationContract.For(t, modal, PhraseWordPosition.First) : null;
            for (int seed = 0; seed < 150; seed++)
            {
                var d = StochasticWordGenerator.Generate(mode, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                    null, 5, new Random(seed * 31 + mode), phraseContract: contract, parameters: parameters,
                    nextWordKind: MelodicSegmentKind.Termination);
                all++;
                if (d[^1] == modal.TenorDegree) ends++;
                if (d.Contains(modal.TenorDegree)) sounds++;
            }
        }
        return ((double)ends / all, (double)sounds / all);
    }

    [Fact]
    public void A_rising_opening_reaches_the_reciting_tone_and_need_not_end_on_it()
    {
        // Under D435 as first built a rising opening ended on the reciting tone every time; now
        // it ends where the corpus's opening words before a closing word end (7.6% on it), and
        // most walks still sound it on the way. (Every opening word must sound it: the D435 third
        // amendment's knob at 0; with it at 1 most before a closing word need not.)
        var everyReaches = WalkerParameters.Default with
        {
            WordEndings = WalkerParameters.Default.WordEndings with { OpeningWordReachesItAsOftenAsTheCorpus = false }
        };
        var (ends, sounds) = WalkOpenings(everyReaches, PhraseTypeKind.Intonation);
        Assert.InRange(ends, 0.0, 0.5);
        Assert.InRange(sounds, 0.5, 1.0);
    }

    [Fact]
    public void With_the_knob_off_a_rising_opening_ends_on_the_reciting_tone()
    {
        var firstBuilt = WalkerParameters.Default with
        {
            WordEndings = WalkerParameters.Default.WordEndings with { OpeningWordReachesRecitingTone = false }
        };
        var (ends, _) = WalkOpenings(firstBuilt, PhraseTypeKind.Intonation);
        Assert.Equal(1.0, ends);
    }

    [Fact]
    public void Routing_through_the_reciting_tone_makes_more_openings_sound_it()
    {
        // The same drawn endings without the reach: the walker's opening walk alone, no rising
        // phrase, the knob off (no drawn end, no reach) against on — with every opening word required
        // to reach it (the D435 third amendment's knob at 0; at 1 most before a closing word need not).
        var off = WalkerParameters.Default with
        {
            WordEndings = WalkerParameters.Default.WordEndings with { OpeningWordReachesRecitingTone = false }
        };
        var everyReaches = WalkerParameters.Default with
        {
            WordEndings = WalkerParameters.Default.WordEndings with { OpeningWordReachesItAsOftenAsTheCorpus = false }
        };
        var (_, soundsOff) = WalkOpenings(off, null);
        var (_, soundsOn) = WalkOpenings(everyReaches, null);
        Assert.True(soundsOn > soundsOff, $"knob on {soundsOn:P1}, off {soundsOff:P1}");
    }

    [Fact]
    public void D435_still_holds_a_rising_phrase_whose_first_word_is_not_the_opening_word()
    {
        foreach (int mode in Enumerable.Range(1, 8))
        {
            var modal = ModalContract.Get(mode);
            var contract = PhraseRealizationContract.For(PhraseTypeKind.Intonation, modal, PhraseWordPosition.First)!;
            for (int seed = 0; seed < 25; seed++)
            {
                var d = StochasticWordGenerator.Generate(mode, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                    null, 5, new Random(seed), phraseContract: contract);
                Assert.True(d[^1] == modal.TenorDegree, $"mode {mode} seed {seed}: [{string.Join(",", d)}]");
            }
        }
    }

    /// <summary>The shipped tables are the corpus's, measured again from the Cantus Database
    /// folder (skipped when it is absent).</summary>
    [Fact]
    public void The_shipped_counts_match_the_corpus()
    {
        var corpus = CantusDatabaseCorpusFolder.TryLoad();
        if (corpus is null) return;
        var opt = WordMorphologyMeasurementOptions.Default;
        var segOptions = CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();
        int width = OpeningWordLastNotes.MaxDegree - OpeningWordLastNotes.MinDegree + 1;
        long[][] New() => Enumerable.Range(0, 8).Select(_ => new long[width]).ToArray();
        var closing = New();
        var medial = New();
        var other = New();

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
            for (int wi = 0; wi < words.Count; wi++)
            {
                if (words[wi].Kind != MelodicSegmentKind.Initium) continue;
                int last = degrees[words[wi].NoteIndices[^1]];
                if (last < OpeningWordLastNotes.MinDegree || last > OpeningWordLastNotes.MaxDegree) continue;
                MelodicSegmentKind? next = wi + 1 < words.Count ? words[wi + 1].Kind : null;
                Assert.True(next is not null, "the corpus now holds an opening word with no word after it; give it its own table");
                var table = next switch
                {
                    MelodicSegmentKind.Termination => closing,
                    MelodicSegmentKind.Mediatio => medial,
                    _ => other,
                };
                table[r.Mode - 1][last - OpeningWordLastNotes.MinDegree]++;
            }
        }
        static string Lines(long[][] t) => string.Join("\n", t.Select((l, m) => $"        [{string.Join(", ", l)}], // mode {m + 1}"));
        string measured = "closing:\n" + Lines(closing) + "\nmedial:\n" + Lines(medial) + "\nother:\n" + Lines(other);
        for (int m = 0; m < 8; m++)
        {
            Assert.True(OpeningWordLastNotes.BeforeClosingWord[m].SequenceEqual(closing[m]), "MEASURED:\n" + measured);
            Assert.True(OpeningWordLastNotes.BeforeMedialCadenceWord[m].SequenceEqual(medial[m]), "MEASURED:\n" + measured);
            Assert.True(OpeningWordLastNotes.BeforeOtherWord[m].SequenceEqual(other[m]), "MEASURED:\n" + measured);
        }
    }
}
