using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.Form;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Free-fabric Phase 1 (rulings C34/C37): the FormPlan, the chant-phrase
/// mirror, and the silent-scaffold emitter. The scaffold must tile its point
/// exactly, open with the soggetto, close on the cadence tone, and solve in
/// the joint voice search as a non-sounding fixed voice.
/// </summary>
public class FormPlanningTests
{
    private static readonly long W =
        checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    private static FreeVoiceSlotSpec FloridAbove() =>
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(66, 80),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec FloridBelow() =>
        new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(43, 60),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    /// <summary>Nine semibreves in D dorian — one phrase, long enough for the
    /// vocabulary's soggetto minimum (eight given notes).</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) OnePhrase()
    {
        int[] shape = { 62, 64, 62, 60, 62, 64, 65, 64, 62 };
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < shape.Length; i++)
            cf.Add(new VoiceEvent(i * W, W, shape[i]));
        return (cf, new List<(ulong, ulong)> { (0UL, (ulong)(9 * W)) });
    }

    private static FormPlan Mirror(
        List<VoiceEvent> cf, List<(ulong, ulong)> phrases, long seed = 5)
    {
        var vocabulary = FigureVocabularyPlanner.Plan(
            cf, phrases, DDorian(), FigureVocabularyOptions.PracticeDefault, seed);
        var plan = ChantPhraseMirror.MirrorPhrase(cf, phrases, 0, vocabulary);
        Assert.NotNull(plan);
        return plan!;
    }

    [Fact]
    public void Mirror_CarriesLengthSoggettoAndFinal()
    {
        var (cf, phrases) = OnePhrase();
        var plan = Mirror(cf, phrases);

        var point = Assert.Single(plan.Points);
        Assert.Equal(9 * W, point.LengthChronons);
        Assert.Equal(9 * W, plan.TotalChronons);
        Assert.Equal(FigureKind.Soggetto, point.Soggetto.Kind);
        Assert.Equal(62, point.CadenceTone);          // the phrase's final tone
        Assert.Equal(
            cf[point.Soggetto.FirstGivenIndex].Pitch, point.SoggettoStartTone);
    }

    [Fact]
    public void Mirror_ReturnsNull_WhenThePhraseHasNoSoggetto()
    {
        // Five given notes — under the vocabulary's eight-note phrase minimum,
        // so no soggetto is planned and the phrase cannot be mirrored.
        int[] shape = { 62, 64, 62, 60, 62 };
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < shape.Length; i++)
            cf.Add(new VoiceEvent(i * W, W, shape[i]));
        var phrases = new List<(ulong, ulong)> { (0UL, (ulong)(5 * W)) };
        var vocabulary = FigureVocabularyPlanner.Plan(
            cf, phrases, DDorian(), FigureVocabularyOptions.PracticeDefault, 5);

        Assert.Null(ChantPhraseMirror.MirrorPhrase(cf, phrases, 0, vocabulary));
    }

    [Fact]
    public void Scaffold_TilesThePointExactly_AndOpensWithTheSoggetto()
    {
        var (cf, phrases) = OnePhrase();
        var plan = Mirror(cf, phrases);
        var point = plan.Points[0];

        var (events, spans) = FormPlanScaffoldEmitter.Emit(plan, DDorian());

        // One phrase span, the point's exact extent.
        var span = Assert.Single(spans);
        Assert.Equal((0UL, (ulong)(9 * W)), span);

        // The events tile [0, 9W) with no gap and no overlap.
        long t = 0;
        foreach (var e in events)
        {
            Assert.Equal(t, e.StartChronons);
            Assert.True(e.LengthChronons > 0);
            t += e.LengthChronons;
        }
        Assert.Equal(9 * W, t);

        // The opening realizes the soggetto: the mirrored contour walked from
        // the chant's own start tone reproduces the chant's opening tones, at
        // the canonical durations.
        int tones = point.Soggetto.ToneCount;
        for (int i = 0; i < tones; i++)
        {
            Assert.Equal(cf[point.Soggetto.FirstGivenIndex + i].Pitch, events[i].Pitch);
            Assert.Equal(point.Soggetto.CanonicalDurations[i], events[i].LengthChronons);
        }

        // The close: the last given tone is the point's cadence tone.
        Assert.Equal(point.CadenceTone, events[^1].Pitch);

        // The filler between soggetto and close sits on the finalis
        // (the FLAGGED PLACEHOLDER tone).
        foreach (var e in events.Skip(tones).Take(events.Count - tones - 1))
            Assert.Equal(62, e.Pitch);
    }

    [Fact]
    public void Scaffold_FractionalSoggetto_WholeSemibreveFillers_TheCloseAbsorbsTheFraction()
    {
        // Ruling C45 (2026-08-12, his seed-1004 report "measure 2 ... contains
        // 16th notes"): when the soggetto's canonical durations leave the
        // semibreve lattice, the fraction goes to the CLOSE — one longer held
        // final — and every interior filler is exactly one semibreve. The old
        // rule emitted the fraction as a short filler slot, which the florid
        // voices then subdivided into semiquavers.
        int[] shape = { 62, 64, 62, 60, 62, 64, 65, 64, 62 };
        var cf = new List<VoiceEvent>();
        long t0 = 0;
        for (int i = 0; i < shape.Length; i++)
        {
            // The first note a dotted minim, the rest minims: whatever length
            // the derivation picks for the soggetto, its total sits OFF the
            // semibreve lattice.
            long len = i == 0 ? 3 * W / 4 : W / 2;
            cf.Add(new VoiceEvent(t0, len, shape[i]));
            t0 += len;
        }
        // The phrase span runs to 6 whole semibreves (the trailing gap is the
        // phrase's own breath), so the point the mirror carries is 6W long.
        var phrases = new List<(ulong, ulong)> { (0UL, (ulong)(6 * W)) };
        var plan = Mirror(cf, phrases);
        var point = plan.Points[0];

        long soggettoTotal = point.Soggetto.CanonicalDurations.Sum();
        Assert.NotEqual(0, soggettoTotal % W); // the case genuinely exercises the rule

        var (events, _) = FormPlanScaffoldEmitter.Emit(plan, DDorian());

        // Tiling is exact.
        long t = 0;
        foreach (var e in events)
        {
            Assert.Equal(t, e.StartChronons);
            t += e.LengthChronons;
        }
        Assert.Equal(6 * W, t);

        // Every filler between soggetto and close is exactly one semibreve.
        int tones = point.Soggetto.ToneCount;
        foreach (var filler in events.Skip(tones).Take(events.Count - tones - 1))
            Assert.Equal(W, filler.LengthChronons);

        // The close carries the fraction: at least a semibreve, under a breve,
        // and exactly semibreve + (what the soggetto left off the lattice).
        long close = events[^1].LengthChronons;
        Assert.InRange(close, W, 2 * W - 1);
        Assert.Equal(W + (6 * W - soggettoTotal) % W, close);

        // And no slot anywhere sits below the soggetto's own shortest value.
        long shortest = point.Soggetto.CanonicalDurations.Min();
        Assert.All(events, e => Assert.True(e.LengthChronons >= Math.Min(shortest, W)));
    }

    [Fact]
    public void Scaffold_IsDeterministic()
    {
        var (cf, phrases) = OnePhrase();
        var plan = Mirror(cf, phrases);

        var (a, _) = FormPlanScaffoldEmitter.Emit(plan, DDorian());
        var (b, _) = FormPlanScaffoldEmitter.Emit(plan, DDorian());

        Assert.Equal(a, b);
    }

    [Fact]
    public void SilentScaffold_Solves_LikeItsChantClockedTwin()
    {
        var (cf, phrases) = OnePhrase();
        var plan = Mirror(cf, phrases);
        var (scaffold, spans) = FormPlanScaffoldEmitter.Emit(plan, DDorian());

        JointVoiceSearchResult Solve(IReadOnlyList<VoiceEvent> given, bool sounding,
            IReadOnlyList<(ulong, ulong)> givenSpans)
            => new JointVoiceSearchEngine(CalmPolicy()).Solve(new JointVoiceSearchRequest(
                new List<FixedVoiceSpec>
                    { new("Cantus", given, JudgePairwise: true, Sounding: sounding) },
                new List<FreeVoiceSlotSpec> { FloridAbove(), FloridBelow() },
                givenSpans, DDorian(), RuleWeights.None,
                Seed: 12345));

        var fabric = Assert.IsType<JointVoiceSearchSuccess>(
            Solve(scaffold, sounding: false, spans));
        Assert.IsType<JointVoiceSearchSuccess>(
            Solve(cf, sounding: true, phrases));

        // The free voices span the scaffold's clock, not the chant's.
        foreach (var voice in fabric.Voices)
        {
            Assert.NotEmpty(voice.Events);
            foreach (var e in voice.Events)
            {
                Assert.InRange(e.StartChronons, 0, 9 * W - 1);
                Assert.True(e.StartChronons + e.LengthChronons <= 9 * W);
            }
        }
    }
}
