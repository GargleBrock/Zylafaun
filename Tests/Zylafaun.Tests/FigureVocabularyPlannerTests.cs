using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// The per-piece figure vocabulary, Phase A (ruling C32): the planner is a
/// pure, deterministic function of (chant, phrases, mode, options, seed);
/// figures derive from the chant's own tones; interior segments stay inside
/// the phrase body; nothing here touches the engine.
/// </summary>
public class FigureVocabularyPlannerTests
{
    private static readonly long W = checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static ModeContext Dorian() => new(
        Finalis: 62,
        PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
        AllowFicta: true);

    /// <summary>A one-phrase semibreve cantus on the given pitches.</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) Cantus(params int[] pitches)
    {
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < pitches.Length; i++)
            cf.Add(new VoiceEvent(i * W, W, pitches[i]));
        return (cf, new List<(ulong, ulong)> { (0UL, (ulong)(pitches.Length * W)) });
    }

    /// <summary>Two semibreve phrases with the ruled one-semibreve breath:
    /// the first on <paramref name="first"/>, the second on <paramref name="second"/>.</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) TwoPhraseCantus(
        int[] first, int[] second)
    {
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < first.Length; i++)
            cf.Add(new VoiceEvent(i * W, W, first[i]));
        long start2 = (first.Length + 1) * W;
        for (int i = 0; i < second.Length; i++)
            cf.Add(new VoiceEvent(start2 + i * W, W, second[i]));
        return (cf, new List<(ulong, ulong)>
        {
            (0UL, (ulong)(first.Length * W)),
            ((ulong)start2, (ulong)(start2 + second.Length * W)),
        });
    }

    // ── Ruling C42.4 (2026-08-11): "I'd lower the minimum length for soggetto
    // to five notes occasionally dipping to four." The five-note minimum is an
    // option the free-fabric source vocabulary passes; a four-given phrase is
    // admitted on a seeded draw at the dip rate. The PracticeDefault keeps the
    // chant-clocked mode's eight-note minimum (C39.3) — outputs untouched.

    [Fact]
    public void FiveNoteMinimum_AdmitsAFiveGivenPhrase_AndRefusesFourWithoutTheDip()
    {
        var (cf, phrases) = TwoPhraseCantus(
            first: new[] { 62, 64, 65, 64, 62 },   // 5 givens
            second: new[] { 69, 67, 65, 67 });     // 4 givens
        var v = FigureVocabularyPlanner.Plan(
            cf, phrases, Dorian(),
            FigureVocabularyOptions.PracticeDefault with { MinPhraseGivenNotes = 5 },
            seed: 1);

        Assert.Contains(v.Figures, f => f.Kind == FigureKind.Soggetto && f.Phrase == 0);
        Assert.DoesNotContain(v.Figures, f => f.Phrase == 1);
    }

    [Fact]
    public void TheDip_AdmitsAFourGivenPhrase_AtRateOne_AndNeverAtRateZero()
    {
        var (cf, phrases) = TwoPhraseCantus(
            first: new[] { 62, 64, 65, 64, 62 },
            second: new[] { 69, 67, 65, 67 });
        var options = FigureVocabularyOptions.PracticeDefault with
        {
            MinPhraseGivenNotes = 5,
            DipMinPhraseGivenNotes = 4,
        };

        var always = FigureVocabularyPlanner.Plan(
            cf, phrases, Dorian(), options with { DipAdmissionRate = 1.0 }, seed: 1);
        Assert.Contains(always.Figures,
            f => f.Kind == FigureKind.Soggetto && f.Phrase == 1);

        var never = FigureVocabularyPlanner.Plan(
            cf, phrases, Dorian(), options with { DipAdmissionRate = 0.0 }, seed: 1);
        Assert.DoesNotContain(never.Figures, f => f.Phrase == 1);

        // A three-given phrase never dips: it is under the dip minimum itself.
        var (cf3, phrases3) = TwoPhraseCantus(
            first: new[] { 62, 64, 65, 64, 62 },
            second: new[] { 69, 67, 65 });
        var three = FigureVocabularyPlanner.Plan(
            cf3, phrases3, Dorian(), options with { DipAdmissionRate = 1.0 }, seed: 1);
        Assert.DoesNotContain(three.Figures, f => f.Phrase == 1);
    }

    [Fact]
    public void TheDip_IsDeterministicInTheSeed()
    {
        var (cf, phrases) = TwoPhraseCantus(
            first: new[] { 62, 64, 65, 64, 62 },
            second: new[] { 69, 67, 65, 67 });
        var options = FigureVocabularyOptions.PracticeDefault with
        {
            MinPhraseGivenNotes = 5,
            DipMinPhraseGivenNotes = 4,
            DipAdmissionRate = 0.25,
        };

        for (long seed = 0; seed < 8; seed++)
        {
            var a = FigureVocabularyPlanner.Plan(cf, phrases, Dorian(), options, seed);
            var b = FigureVocabularyPlanner.Plan(cf, phrases, Dorian(), options, seed);
            Assert.Equal(
                a.Figures.Select(f => f.Name + f.ContourText),
                b.Figures.Select(f => f.Name + f.ContourText));
        }
    }

    [Fact]
    public void TheSoggetto_IsThePhraseHead_AsADegreeContour()
    {
        // D E F E D C D E F G A F — head (4 tones) D E F E → degrees +1 +1 −1.
        var (cf, phrases) = Cantus(62, 64, 65, 64, 62, 60, 62, 64, 65, 67, 69, 65);
        var v = FigureVocabularyPlanner.Plan(
            cf, phrases, Dorian(), FigureVocabularyOptions.PracticeDefault, seed: 1);

        var soggetto = v.Figures.Single(f => f.Kind == FigureKind.Soggetto);
        Assert.Equal("+1,+1,-1", soggetto.ContourText);
        Assert.Equal(0, soggetto.FirstGivenIndex);
        Assert.Equal(4, soggetto.ToneCount);
        // The first phrase's soggetto is the piece's head figure.
        Assert.Same(soggetto, v.Figures[v.HeadFigureIndex]);
    }

    [Fact]
    public void TheCells_AreTheSoggettosOpeningAndClosingTones()
    {
        var (cf, phrases) = Cantus(62, 64, 65, 64, 62, 60, 62, 64, 65, 67, 69, 65);
        var v = FigureVocabularyPlanner.Plan(
            cf, phrases, Dorian(), FigureVocabularyOptions.PracticeDefault, seed: 1);

        Assert.Equal("+1,+1", v.Figures.Single(f => f.Kind == FigureKind.HeadCell).ContourText);
        Assert.Equal("+1,-1", v.Figures.Single(f => f.Kind == FigureKind.TailCell).ContourText);
    }

    [Fact]
    public void InteriorSegments_StayInsideThePhraseBody()
    {
        var (cf, phrases) = Cantus(62, 64, 65, 64, 62, 60, 62, 64, 65, 67, 69, 65);
        var v = FigureVocabularyPlanner.Plan(
            cf, phrases, Dorian(), FigureVocabularyOptions.PracticeDefault, seed: 1);

        foreach (var f in v.Figures.Where(f => f.Kind == FigureKind.InteriorSegment))
        {
            // Body = after the 4 soggetto tones, before the cadence zone
            // (the last three given notes).
            Assert.True(f.FirstGivenIndex >= 4, "interior segment reaches into the soggetto");
            Assert.True(f.FirstGivenIndex + f.ToneCount <= cf.Count - 3,
                "interior segment reaches into the cadence zone");
        }
    }

    [Fact]
    public void TheSamePlanTwice_IsIdentical()
    {
        var (cf, phrases) = Cantus(62, 64, 65, 64, 62, 60, 62, 64, 65, 67, 69, 65);
        var a = FigureVocabularyPlanner.Plan(
            cf, phrases, Dorian(), FigureVocabularyOptions.PracticeDefault, seed: 7);
        var b = FigureVocabularyPlanner.Plan(
            cf, phrases, Dorian(), FigureVocabularyOptions.PracticeDefault, seed: 7);

        Assert.Equal(a.HeadFigureIndex, b.HeadFigureIndex);
        Assert.Equal(
            a.Figures.Select(f => (f.Name, f.Kind, f.Phrase, f.ContourText, f.FirstGivenIndex)),
            b.Figures.Select(f => (f.Name, f.Kind, f.Phrase, f.ContourText, f.FirstGivenIndex)));
    }

    [Fact]
    public void APhraseTooShort_ContributesNoFigures()
    {
        // 7 tones < MinPhraseGivenNotes (8): the vocabulary is empty and the
        // head-figure index says so.
        var (cf, phrases) = Cantus(62, 64, 65, 64, 62, 60, 62);
        var v = FigureVocabularyPlanner.Plan(
            cf, phrases, Dorian(), FigureVocabularyOptions.PracticeDefault, seed: 1);

        Assert.Empty(v.Figures);
        Assert.Equal(-1, v.HeadFigureIndex);
    }

    [Fact]
    public void AContourlessHead_YieldsNoSoggetto()
    {
        // A monotone head (D D D D) has no contour to state; the interior
        // (which moves) may still contribute.
        var (cf, phrases) = Cantus(62, 62, 62, 62, 64, 65, 64, 62, 60, 62, 64, 62);
        var v = FigureVocabularyPlanner.Plan(
            cf, phrases, Dorian(), FigureVocabularyOptions.PracticeDefault, seed: 1);

        Assert.DoesNotContain(v.Figures, f => f.Kind == FigureKind.Soggetto);
        Assert.Equal(-1, v.HeadFigureIndex);
    }

    [Fact]
    public void DescribeByPhrase_NamesEveryFigureOnItsPhraseLine()
    {
        var (cf, phrases) = Cantus(62, 64, 65, 64, 62, 60, 62, 64, 65, 67, 69, 65);
        var v = FigureVocabularyPlanner.Plan(
            cf, phrases, Dorian(), FigureVocabularyOptions.PracticeDefault, seed: 1);
        var lines = FigureVocabularyPlanner.DescribeByPhrase(v);

        Assert.StartsWith($"Figure vocabulary: {v.Figures.Count} figure(s)", lines[0]);
        Assert.Contains("head figure = P1 soggetto", lines[0]);
        Assert.Contains("soggetto@g1[+1,+1,-1]", lines[1]);
    }
}
