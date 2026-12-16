using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

public class StochasticWordGeneratorTests
{
    // D248 (2026-08-26): a phrase-initial Opening may open with a corpus initium
    // figure — AUTHORED corpus material, exempt from the sampled walk's step
    // grammar exactly as cento fragments are. The grammar sweeps below pin the
    // SAMPLED walker's own contract, so they run with the figure mechanism off;
    // InitiumFigureTableTests covers the figure path.
    private static readonly WalkerParameters SampledWalkOnly =
        WalkerParameters.Default with
        {
            // The walker's own sampling: no corpus initium figure, and (D435 fifth amendment) no
            // first note drawn from the corpus's opening words.
            Opening = WalkerParameters.Default.Opening with { UseCorpusInitiumFigures = false, FirstNoteFromCorpus = false }
        };

    // ═══════════════════════════════════════════════════════════════
    // Hard constraint compliance — all 8 modes
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void Generate_AllModes_ProducesNonEmptyWithinAmbitus(int mode)
    {
        var contract = ModalContract.Get(mode);
        var rng = new Random(mode * 100);

        var result = StochasticWordGenerator.Generate(
            mode, MelodicSegmentKind.Tenor, TextureState.SemiOrnate,
            null, 0, rng);

        Assert.False(result.IsDefaultOrEmpty);
        foreach (int d in result)
        {
            Assert.True(d >= contract.AmbitusFloor && d <= contract.Ambitusceiling,
                $"Mode {mode}: degree {d} outside [{contract.AmbitusFloor}, {contract.Ambitusceiling}]");
        }
    }

    [Fact]
    public void Generate_NoTritoneLeaps()
    {
        var contract = ModalContract.Get(5); // Mode 5 has tritone pair (0, 3)
        for (int trial = 0; trial < 100; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                5, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, 8, new Random(trial));

            for (int i = 1; i < result.Length; i++)
            {
                Assert.False(contract.IsTritone(result[i - 1], result[i]),
                    $"Tritone leap from degree {result[i - 1]} to {result[i]} in trial {trial}");
            }
        }
    }

    [Fact]
    public void Generate_NoIntervalWiderThanAFifth()
    {
        // LEAP-MAX-01 (ISS-040): the walker must never emit a single interval wider
        // than a fifth (±4 scale degrees) — a sixth, seventh, or octave is a Hard
        // grammar violation, not a merely-improbable outcome. This is the source the
        // cadence-approach sixths/sevenths/octaves were traced to. Sweep every mode,
        // every segment kind, many seeds and lengths.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 40; trial++)
                {
                    var result = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.Ornate, null, 10, new Random(trial));

                    for (int i = 1; i < result.Length; i++)
                    {
                        int size = Math.Abs(result[i] - result[i - 1]);
                        Assert.True(size <= 4,
                            $"Mode {mode} {kind} trial {trial}: interval {result[i - 1]}->{result[i]} " +
                            $"spans {size} scale degrees (> a fifth).");
                    }
                }
            }
        }
    }

    [Fact]
    public void Generate_EveryFifthLandsOnAStructuralTone()
    {
        // ISS-056 (user obs 2026-06-14): "I object to leaps of a fifth that don't end
        // on a structural tone." A fifth (±4 scale degrees) is the widest legal leap;
        // it is licensed ONLY when it arrives on a tone of repose — the final or the
        // tenor (IsStructuralLeapTarget). Sweep every mode, segment kind, many seeds
        // and lengths: no fifth may land on an ordinary passing tone.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            var contract = ModalContract.Get(mode);
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 40; trial++)
                {
                    var result = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.Ornate, null, 10, new Random(trial),
                        parameters: SampledWalkOnly);

                    for (int i = 1; i < result.Length; i++)
                    {
                        if (Math.Abs(result[i] - result[i - 1]) != 4) continue;
                        Assert.True(contract.IsStructuralLeapTarget(result[i]),
                            $"Mode {mode} {kind} trial {trial}: fifth {result[i - 1]}->{result[i]} " +
                            $"lands on a non-structural tone (degree {result[i]}).");
                    }
                }
            }
        }
    }

    [Fact]
    public void Generate_EveryFifthIsAnswered_ByContraryStepOrRepetition()
    {
        // ISS-060 (user obs "1-2" m33): a fifth — EVEN one landing on a structural
        // tone (final/tenor) — must be ANSWERED, not left to leap-and-move-on. The
        // walker now requires the note after any fifth to be a contrary step
        // (descent) or a repetition (dwelling / recitation on the tenor); landing on
        // a structural tone no longer self-heals a fifth (it still does for a fourth).
        // Sweep modes/kinds/seeds: every non-trailing fifth's successor complies.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 40; trial++)
                {
                    var r = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.Ornate, null, 12, new Random(trial),
                        parameters: SampledWalkOnly);

                    for (int i = 1; i < r.Length - 1; i++)
                    {
                        int leap = r[i] - r[i - 1];
                        if (Math.Abs(leap) != 4) continue; // only fifths
                        int next = r[i + 1] - r[i];
                        bool contraryStep = Math.Abs(next) == 1 && Math.Sign(next) == -Math.Sign(leap);
                        bool repetition = next == 0;
                        Assert.True(contraryStep || repetition,
                            $"Mode {mode} {kind} trial {trial}: fifth {r[i - 1]}->{r[i]} answered by " +
                            $"{r[i]}->{r[i + 1]} (neither a contrary step nor a repetition). " +
                            $"[{string.Join(",", r)}]");
                    }
                }
            }
        }
    }

    [Fact]
    public void BounceWeight_IsGradedBySizeAndDirection()
    {
        // ISS-060: the framed-bounce penalty is graded so a third is least
        // constrained and a fifth most (lower weight = more penalty), and an
        // off-the-TOP bounce (leapt up, +1) is constrained harder than an
        // off-the-BOTTOM one (leapt down, -1) for every size. None is ever zero —
        // "maximum constraint doesn't mean none".
        // Size grading (off the top): third > fourth > fifth.
        Assert.True(StochasticWordGenerator.BounceWeight(2, +1, WalkerParameters.Default.IntervalWeights) > StochasticWordGenerator.BounceWeight(3, +1, WalkerParameters.Default.IntervalWeights));
        Assert.True(StochasticWordGenerator.BounceWeight(3, +1, WalkerParameters.Default.IntervalWeights) > StochasticWordGenerator.BounceWeight(4, +1, WalkerParameters.Default.IntervalWeights));
        // Direction grading: off-the-bottom is more permissive than off-the-top.
        Assert.True(StochasticWordGenerator.BounceWeight(2, -1, WalkerParameters.Default.IntervalWeights) > StochasticWordGenerator.BounceWeight(2, +1, WalkerParameters.Default.IntervalWeights));
        Assert.True(StochasticWordGenerator.BounceWeight(3, -1, WalkerParameters.Default.IntervalWeights) > StochasticWordGenerator.BounceWeight(3, +1, WalkerParameters.Default.IntervalWeights));
        Assert.True(StochasticWordGenerator.BounceWeight(4, -1, WalkerParameters.Default.IntervalWeights) > StochasticWordGenerator.BounceWeight(4, +1, WalkerParameters.Default.IntervalWeights));
        // Never a hard ban.
        Assert.True(StochasticWordGenerator.BounceWeight(4, +1, WalkerParameters.Default.IntervalWeights) > 0.0);
    }

    [Fact]
    public void Generate_PreviousTail_StartsTheWordOnThatTail_SmoothingTheJoin()
    {
        // Word-join smoothing (LEAP-HEAL-03 across boundaries, ISS-040): mid-phrase the
        // orchestrator supplies the previous word's last degree, and the walk must
        // continue from it rather than re-anchoring to the profile's register — so the
        // join is not a leap. Sweep modes/kinds/seeds with a deliberately off-profile
        // tail and assert the opening sits on it (the walk then moves to its target).
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            foreach (var kind in new[]
            {
                MelodicSegmentKind.Initium, MelodicSegmentKind.Tenor,
                MelodicSegmentKind.Body, MelodicSegmentKind.Termination,
            })
            {
                foreach (int tail in new[] { -1, 1, 3, 4 })
                {
                    for (int trial = 0; trial < 10; trial++)
                    {
                        var result = StochasticWordGenerator.Generate(
                            mode, kind, TextureState.SemiOrnate, null, 5, new Random(trial),
                            previousTailDegree: tail);

                        // The opening is the in-pool pitch nearest the tail, so the join
                        // interval is no greater than the tail's distance to the ambitus.
                        int join = Math.Abs(result[0] - tail);
                        Assert.True(join <= 2,
                            $"Mode {mode} {kind} tail {tail} trial {trial}: opened on {result[0]}, " +
                            $"a {join}-degree leap from the previous tail.");
                    }
                }
            }
        }
    }

    [Fact]
    public void Generate_DefaultDial_IsConjunctDominant_NoAdjacentDisjuncts()
    {
        // Conjunct-dominance dial (ISS-040) defaults to maximally constrained (1.0),
        // which is the strictest regime (4,1): a disjunct interval (a third or larger)
        // may not immediately follow another, so the walker can't chain thirds into the
        // triadic "A-F-A-G-C" shape. Asserted at the default — no global mutation here,
        // to stay safe under the suite's parallel reproducibility tests.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            int tenor = ModalContract.Get(mode).TenorDegree;
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 30; trial++)
                {
                    var r = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.Ornate, null, 10, new Random(trial),
                        parameters: SampledWalkOnly);

                    for (int i = 2; i < r.Length; i++)
                    {
                        bool curDisjunct = Math.Abs(r[i] - r[i - 1]) >= 2;
                        bool prevDisjunct = Math.Abs(r[i - 1] - r[i - 2]) >= 2;
                        // D279 first amendment: inside a recitation word's tenor
                        // ornament (the step leaves the tenor upward or continues
                        // from above it) the conjunct budget yields to the
                        // corpus-fit ornament profile — his overruling.
                        bool ornamentLicensed = kind == MelodicSegmentKind.Tenor
                            && (r[i - 1] > tenor || (r[i - 1] == tenor && r[i] > tenor));
                        Assert.False(curDisjunct && prevDisjunct && !ornamentLicensed,
                            $"Mode {mode} {kind} trial {trial}: [{string.Join(",", r)}] " +
                            $"has adjacent disjunct intervals ending at {i}.");
                    }
                }
            }
        }
    }

    [Fact]
    public void Generate_NoOscillationOrRepeatedCell_WithinAWord()
    {
        // Anti-oscillation / anti-loop (ISS-040): the walker must not emit a period-2
        // wobble (A-B-A-B, the F-A-F-A third-oscillation) or a period-3 loop
        // (A-B-C-A-B-C). Sweep modes/kinds/seeds over long words and assert no such
        // immediate cell repeat appears.
        //
        // Contract migration (2026-06-11, repercussion licensing): a repeated-note
        // RUN (A-A-A) is recitation — the strophic neumes — not oscillation, so
        // unison cells are exempt here (the tristropha run cap is asserted
        // separately in the repercussion tests). Only cells containing real
        // MOTION count as loops.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            int tenor = ModalContract.Get(mode).TenorDegree;
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 30; trial++)
                {
                    var r = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.Ornate, null, 10, new Random(trial));

                    foreach (int cell in new[] { 2, 3, 4 })
                        for (int i = 2 * cell - 1; i < r.Length; i++)
                        {
                            bool repeat = true;
                            bool allSame = true;
                            for (int j = 0; j < cell; j++)
                            {
                                if (r[i - cell + 1 + j] != r[i - 2 * cell + 1 + j]) { repeat = false; break; }
                                if (r[i - 2 * cell + 1 + j] != r[i - 2 * cell + 1]) allSame = false;
                            }
                            // D279 first amendment: the period-2 wobble ban yields
                            // inside a recitation word's tenor ornament (a repeated
                            // neighbor figure whose upper note lies above the
                            // tenor) — his overruling. Period-3/4 loops stay banned
                            // on the SAMPLED path — but a FORCED repercussion
                            // sounding (always a repetition of the prior note, on
                            // the reciting tone) bypasses every ban by the dial's
                            // ruled contract and can complete a raw cell repeat
                            // (audit 2001: [4,3,3|4,3,3] with 3 the mode-4 tenor);
                            // its collapsed form is the licensed two-pitch
                            // alternation, still guarded by the collapsed-stream
                            // test below.
                            bool ornamentLicensed = kind == MelodicSegmentKind.Tenor
                                && ((cell == 2 && Math.Max(r[i], r[i - 1]) > tenor)
                                    || (r[i] == tenor && r[i] == r[i - 1]));
                            Assert.False(repeat && !allSame && !ornamentLicensed,
                                $"Mode {mode} {kind} trial {trial}: [{string.Join(",", r)}] repeats a {cell}-note cell ending at {i}.");
                        }
                }
            }
        }
    }

    [Fact]
    public void Generate_IntervalDistribution_TracksTheCorpus()
    {
        // ISS-052 (user obs: "too many leaps, especially fifths"). The Cantus corpus
        // (2122 melodies, ~51k MOVING intervals) is: step 76.3%, 3rd 18.2%, 4th 3.8%,
        // 5th 1.6%, 6th+ 0.05%, leaps≥4th 5.5% — and fifths are markedly RARER than
        // fourths. Before the leap-weight split the walker over-produced fifths
        // (≈2× the corpus, weighted equal to fourths); the fourth/fifth soft weights
        // (0.30 / 0.12) now bring the walk onto the corpus. Bounds are generous so
        // the guard is not brittle; the load-bearing claims are "fifths < fourths"
        // and "leaps stay near the corpus, never a sixth."
        int[] b = new int[9];
        int total = 0;
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
                for (int trial = 0; trial < 40; trial++)
                {
                    var r = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.SemiOrnate, null, 12, new Random(trial));
                    for (int i = 1; i < r.Length; i++)
                    {
                        int d = Math.Min(8, Math.Abs(r[i] - r[i - 1]));
                        if (d == 0) continue; // moving intervals only (corpus comparison)
                        b[d]++; total++;
                    }
                }

        double Pct(int x) => 100.0 * b[x] / total;
        double fourth = Pct(3), fifth = Pct(4);
        double leaps = Pct(3) + Pct(4) + Pct(5) + Pct(6) + Pct(7) + Pct(8);
        double sixthPlus = Pct(5) + Pct(6) + Pct(7) + Pct(8);
        string ctx = $"step={Pct(1):N2} 3rd={Pct(2):N2} 4th={fourth:N2} 5th={fifth:N2} " +
                     $"6th+={sixthPlus:N2} leaps={leaps:N2}";

        Assert.True(Pct(1) > 72.0, $"steps below the corpus floor: {ctx}");
        Assert.True(fifth < fourth, $"fifths must be rarer than fourths (corpus): {ctx}");
        Assert.True(leaps < 7.0, $"leaps materially above the corpus (~5.5%): {ctx}");
        Assert.True(sixthPlus < 0.10, $"sixths are near-absent in the corpus: {ctx}");
    }

    [Fact]
    public void Generate_NoUncompensatedLeap_WithinAWord()
    {
        // LEAP-HEAL-03 (ISS-040): the walker must not leave a leap (≥ a fourth)
        // uncompensated within a word — interior leaps resolve by contrary step, and
        // a trailing leap is only allowed onto a structural tone. Assert the analyzer
        // reports no LEAP-HEAL-03 over the walker's own output, all modes / kinds / seeds.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 30; trial++)
                {
                    var result = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.Ornate, null, 8, new Random(trial),
                        parameters: SampledWalkOnly);

                    var unhealed = Services.Generators.GregorianChant.Grammar.MelodicGrammarAnalyzer
                        .Analyze(result, mode)
                        .Where(f => f.RuleId == "LEAP-HEAL-03")
                        .ToList();

                    Assert.True(unhealed.Count == 0,
                        $"Mode {mode} {kind} trial {trial}: [{string.Join(",", result)}] " +
                        $"left an uncompensated leap: {string.Join("; ", unhealed.Select(f => f.Reason))}");
                }
            }
        }
    }

    [Fact]
    public void Generate_EndAnchor_PullsTerminalOntoTheAnchor()
    {
        // Join-target convergence (ISS-040): when an end anchor is supplied — the
        // cadence approach's anchor is the spliced cell's opening — the walk's
        // terminal must gravitate onto it instead of the profile's generic target.
        // A Termination's default target is the finalis (0); anchoring it at the
        // tenor (4) must move the terminal up there in a strong majority of seeds,
        // closing the seam leap into the cell.
        // Relative claim (robust to walk-distribution shifts as new constraints land):
        // with the anchor set to the tenor, the terminal lands near the tenor FAR more
        // often than the unanchored walk (which targets the finalis) does. We compare
        // the same seeds with and without the anchor and require a decisive gap, rather
        // than pinning an absolute hit-rate that every new filter nudges.
        const int anchor = 4;
        int anchoredNearTenor = 0, unanchoredNearTenor = 0;
        for (int trial = 0; trial < 60; trial++)
        {
            var anchored = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Termination, TextureState.SemiOrnate,
                null, 5, new Random(trial), endAnchorDegree: anchor);
            var unanchored = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Termination, TextureState.SemiOrnate,
                null, 5, new Random(trial));

            if (Math.Abs(anchored[^1] - anchor) <= 1) anchoredNearTenor++;
            if (Math.Abs(unanchored[^1] - anchor) <= 1) unanchoredNearTenor++;
        }

        Assert.True(anchoredNearTenor >= unanchoredNearTenor + 20,
            $"Anchor did not decisively pull the terminal to the tenor: " +
            $"anchored {anchoredNearTenor}/60 vs unanchored {unanchoredNearTenor}/60 near the tenor.");
    }

    [Fact]
    public void Generate_NoConsecutiveSameDirectionLeaps()
    {
        for (int trial = 0; trial < 100; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Tenor, TextureState.Ornate,
                null, 10, new Random(trial));

            for (int i = 2; i < result.Length; i++)
            {
                int prev = result[i - 1] - result[i - 2];
                int curr = result[i] - result[i - 1];
                if (Math.Abs(prev) >= 3 && Math.Abs(curr) >= 3)
                {
                    Assert.NotEqual(Math.Sign(prev), Math.Sign(curr));
                }
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // Segment profile behavior
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Opening_StartsNearFinalis()
    {
        var contract = ModalContract.Get(1);
        int minStart = contract.SubfinalPermitted ? contract.SubfinalDegree : 0;

        for (int trial = 0; trial < 50; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, 4, new Random(trial),
                parameters: SampledWalkOnly);

            Assert.True(result[0] >= minStart && result[0] <= 2,
                $"Opening started at {result[0]}, expected [{minStart}, 2]");
        }
    }

    [Fact]
    public void Terminal_EndsNearFinalis_Statistically()
    {
        int nearFinalisCount = 0;
        for (int trial = 0; trial < 50; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Termination, TextureState.SemiOrnate,
                null, 4, new Random(trial));

            if (Math.Abs(result[^1]) <= 2)
                nearFinalisCount++;
        }

        Assert.True(nearFinalisCount >= 30,
            $"Only {nearFinalisCount}/50 terminal words ended within 2 scale degrees of finalis");
    }

    [Fact]
    public void Sustained_StaysNearTenor_Statistically()
    {
        var contract = ModalContract.Get(1);
        int nearTenorCount = 0;
        int totalNotes = 0;

        for (int trial = 0; trial < 50; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Tenor, TextureState.SemiOrnate,
                null, 4, new Random(trial));

            foreach (int d in result)
            {
                totalNotes++;
                if (Math.Abs(d - contract.TenorDegree) <= 2)
                    nearTenorCount++;
            }
        }

        double ratio = (double)nearTenorCount / totalNotes;
        Assert.True(ratio >= 0.5,
            $"Only {ratio:P0} of notes were near tenor (expected ≥50%)");
    }

    // ═══════════════════════════════════════════════════════════════
    // Texture note counts
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Recitative_ProducesProfileSizedSequences()
    {
        var contract = ModalContract.Get(1);
        var profile = StochasticProfile.ForSegment(
            MelodicSegmentKind.Tenor, TextureState.Recitative, contract);

        for (int trial = 0; trial < 20; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Tenor, TextureState.Recitative,
                null, 0, new Random(trial));

            Assert.InRange(result.Length, profile.MinNotes, profile.MaxNotes);
        }
    }

    [Fact]
    public void Ornate_ProducesLongerSequences()
    {
        for (int trial = 0; trial < 20; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Tenor, TextureState.Ornate,
                null, 0, new Random(trial));

            Assert.True(result.Length >= 5,
                $"Ornate produced only {result.Length} notes (expected ≥5)");
        }
    }

    [Fact]
    public void ExplicitTargetCount_Respected()
    {
        var result = StochasticWordGenerator.Generate(
            1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
            null, 7, new Random(42));

        Assert.Equal(7, result.Length);
    }

    // ═══════════════════════════════════════════════════════════════
    // Deterministic reproducibility
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void SameSeeded_ProducesSameOutput()
    {
        var result1 = StochasticWordGenerator.Generate(
            1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
            null, 6, new Random(42));

        var result2 = StochasticWordGenerator.Generate(
            1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
            null, 6, new Random(42));

        Assert.Equal(result1.ToArray(), result2.ToArray());
    }

    // ═══════════════════════════════════════════════════════════════
    // DiatonicPitchPool (now scale degree integer range)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void PitchPool_Mode1_ContainsStructuralDegrees()
    {
        var pool = DiatonicPitchPool.Build(1);

        Assert.Contains(0, pool);  // Finalis (D)
        Assert.Contains(4, pool);  // Tenor (A) — now degree 4
        Assert.Contains(2, pool);  // Mediant (F) — now degree 2
    }

    [Fact]
    public void PitchPool_IsContiguousIntegerRange()
    {
        // In scale degree space, the pool is [AmbitusFloor..AmbitusCeiling]
        var contract = ModalContract.Get(1);
        var pool = DiatonicPitchPool.Build(1);

        Assert.Equal(contract.Ambitusceiling - contract.AmbitusFloor + 1, pool.Length);
        for (int i = 0; i < pool.Length; i++)
        {
            Assert.Equal(contract.AmbitusFloor + i, pool[i]);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void PitchPool_AllModes_ContainFinalisAndTenor(int mode)
    {
        var contract = ModalContract.Get(mode);
        var pool = DiatonicPitchPool.Build(mode);

        Assert.Contains(0, pool);
        Assert.Contains(contract.TenorDegree, pool);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void PitchPool_AllModes_WithinAmbitus(int mode)
    {
        var contract = ModalContract.Get(mode);
        var pool = DiatonicPitchPool.Build(mode);

        foreach (int d in pool)
        {
            Assert.True(d >= contract.AmbitusFloor && d <= contract.Ambitusceiling,
                $"Mode {mode}: pool degree {d} outside [{contract.AmbitusFloor}, {contract.Ambitusceiling}]");
        }
    }

    [Fact]
    public void PitchPool_IsSorted()
    {
        for (int mode = 1; mode <= 8; mode++)
        {
            var pool = DiatonicPitchPool.Build(mode);
            for (int i = 1; i < pool.Length; i++)
            {
                Assert.True(pool[i] > pool[i - 1],
                    $"Mode {mode}: pool not sorted at index {i} ({pool[i - 1]}, {pool[i]})");
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // ObligationState integration
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void WithObligationState_ProducesValidSequence()
    {
        var contract = ModalContract.Get(1);
        var state = new ObligationState(contract, 5);
        state.Advance(ImmutableArray.Create(0, 1, 2));

        var result = StochasticWordGenerator.Generate(
            1, MelodicSegmentKind.Tenor, TextureState.SemiOrnate,
            state, 4, new Random(42));

        Assert.False(result.IsDefaultOrEmpty);

        // Validate via scorer
        var snapshot = state.Snapshot();
        var score = ObligationScorer.Evaluate(snapshot, result);
        Assert.True(score.IsValid, $"Violations: {string.Join("; ", score.Violations)}");
    }

    // ═══════════════════════════════════════════════════════════════
    // MelodicSegmentBehaviorRegistry
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void BehaviorRegistry_AllSegmentKindsResolveToAuditedBehavior()
    {
        var kinds = Enum.GetValues<MelodicSegmentKind>();

        Assert.Equal(kinds.Length, MelodicSegmentBehaviorRegistry.All.Count);

        foreach (var kind in kinds)
        {
            var behavior = MelodicSegmentBehaviorRegistry.ForKind(kind);

            Assert.Equal(kind, behavior.Kind);
            Assert.Equal(kind.GetCategory(), behavior.Category);
            Assert.False(string.IsNullOrWhiteSpace(behavior.AuditNote));
            Assert.True(MelodicSegmentBehaviorRegistry.All.ContainsKey(kind));
        }
    }

    [Fact]
    public void BehaviorRegistry_AuditFlagsIdentifySpecializedAndDefaultedKinds()
    {
        var specializedKinds = new[]
        {
            MelodicSegmentKind.HighOpening,
            MelodicSegmentKind.WideBody,
            MelodicSegmentKind.Flexa,
            MelodicSegmentKind.InternalMelisma,
            MelodicSegmentKind.Preparatio,
            MelodicSegmentKind.ConjunctiveClosure,
            MelodicSegmentKind.SoftDescentClosure,
            MelodicSegmentKind.FinalisLandingClosure,
            MelodicSegmentKind.EmphaticFinalisLandingClosure,
            MelodicSegmentKind.TerminalMelismaAppendage,
            MelodicSegmentKind.CadentialExtension,
            MelodicSegmentKind.Inventio,
            MelodicSegmentKind.Transitus
        };

        foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
        {
            var behavior = MelodicSegmentBehaviorRegistry.ForKind(kind);
            Assert.Equal(specializedKinds.Contains(kind), behavior.IsSpecialized);
        }
    }

    [Theory]
    [InlineData(MelodicSegmentKind.Initium, MelodicSegmentCategory.Opening, CantusFunctionalKind.Incipit)]
    [InlineData(MelodicSegmentKind.Tenor, MelodicSegmentCategory.Sustained, CantusFunctionalKind.Mediation)]
    [InlineData(MelodicSegmentKind.Body, MelodicSegmentCategory.Body, CantusFunctionalKind.Mediation)]
    [InlineData(MelodicSegmentKind.Mediatio, MelodicSegmentCategory.Inflection, CantusFunctionalKind.Mediation)]
    [InlineData(MelodicSegmentKind.Termination, MelodicSegmentCategory.Terminal, CantusFunctionalKind.Termination)]
    [InlineData(MelodicSegmentKind.Cauda, MelodicSegmentCategory.Appendage, CantusFunctionalKind.Melisma)]
    public void BehaviorRegistry_PreservesCategoryDefaults(
        MelodicSegmentKind kind,
        MelodicSegmentCategory category,
        CantusFunctionalKind functionalKind)
    {
        var behavior = MelodicSegmentBehaviorRegistry.ForKind(kind);

        Assert.Equal(kind, behavior.Kind);
        Assert.Equal(category, behavior.Category);
        Assert.Equal(functionalKind, behavior.FunctionalKind);
    }

    [Fact]
    public void BehaviorRegistry_TerminalRequiresCadence()
    {
        var terminal = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Termination);
        var opening = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Initium);

        Assert.True(terminal.RequiresCadence);
        Assert.True(terminal.FinalCadence);
        Assert.Equal(0.9, terminal.FinalAccentWeight);
        Assert.Equal(MelodicClosurePolicy.ForceFinalis, terminal.ClosurePolicy);
        Assert.False(opening.RequiresCadence);
        Assert.True(opening.AccentWordOnFirstNote);
        Assert.Equal(0.8, opening.FirstAccentWeight);
        Assert.Equal(MelodicClosurePolicy.PreserveGeneratedEnding, opening.ClosurePolicy);
    }

    [Fact]
    public void BehaviorRegistry_Preparatio_UsesTransitionBehavior()
    {
        var behavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Preparatio);

        Assert.Equal(MelodicSegmentCategory.Terminal, behavior.Category);
        Assert.Equal(MelodicSegmentCategory.Inflection, behavior.StochasticProfileCategory);
        Assert.Equal(CantusFunctionalKind.Mediation, behavior.FunctionalKind);
        Assert.False(behavior.RequiresCadence);
        Assert.False(behavior.FinalCadence);
        Assert.True(behavior.InternalCadence);
        Assert.Equal(0.5, behavior.CadentialChrononMultiplier);
        Assert.Equal(MelodicClosurePolicy.DeferClosure, behavior.ClosurePolicy);
    }

    [Fact]
    public void BehaviorRegistry_Jubilus_UsesTerminalMelismaBehavior()
    {
        var behavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.TerminalMelismaAppendage);

        Assert.Equal(MelodicSegmentCategory.Appendage, behavior.Category);
        Assert.Equal(MelodicSegmentCategory.Appendage, behavior.StochasticProfileCategory);
        Assert.Equal(CantusFunctionalKind.Melisma, behavior.FunctionalKind);
        Assert.True(behavior.RequiresCadence);
        Assert.True(behavior.FinalCadence);
        Assert.Equal(0.9, behavior.FinalAccentWeight);
        Assert.Equal(0, behavior.StartDegreeOffsetFromFinalis);
        Assert.Equal(0, behavior.TargetDegreeOffsetFromFinalis);
    }

    [Fact]
    public void BehaviorRegistry_Flexa_UsesStrongerDescendingInflectionBias()
    {
        var behavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Flexa);

        Assert.Equal(MelodicSegmentCategory.Inflection, behavior.Category);
        Assert.True(behavior.InternalCadence);
        Assert.Equal(-0.45, behavior.AscentBiasOverride);
    }

    [Fact]
    public void BehaviorRegistry_InternalMelisma_UsesMelismaWithoutCadence()
    {
        var behavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.InternalMelisma);

        Assert.Equal(MelodicSegmentCategory.Inflection, behavior.Category);
        Assert.Equal(MelodicSegmentCategory.Appendage, behavior.StochasticProfileCategory);
        Assert.Equal(CantusFunctionalKind.Melisma, behavior.FunctionalKind);
        Assert.False(behavior.InternalCadence);
        Assert.Equal(0.0, behavior.CadentialChrononMultiplier);
    }

    [Fact]
    public void BehaviorRegistry_CadentialExtension_UsesTerminalAppendageBehavior()
    {
        var behavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.CadentialExtension);

        Assert.Equal(MelodicSegmentCategory.Appendage, behavior.Category);
        Assert.True(behavior.RequiresCadence);
        Assert.True(behavior.FinalCadence);
        Assert.Equal(0.9, behavior.FinalAccentWeight);
        Assert.Equal(0, behavior.StartDegreeOffsetFromFinalis);
        Assert.Equal(0, behavior.TargetDegreeOffsetFromFinalis);
    }

    [Fact]
    public void BehaviorRegistry_FinalCell_ForcesFinalisResolution()
    {
        var behavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.FinalisLandingClosure);

        Assert.Equal(MelodicSegmentCategory.Terminal, behavior.Category);
        Assert.True(behavior.RequiresCadence);
        Assert.True(behavior.FinalCadence);
        Assert.Equal(0, behavior.TargetDegreeOffsetFromFinalis);
        Assert.Equal(-0.6, behavior.AscentBiasOverride);
    }

    [Fact]
    public void BehaviorRegistry_Inventio_UsesFreeBodyBehavior()
    {
        var behavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Inventio);

        Assert.Equal(MelodicSegmentCategory.Body, behavior.Category);
        Assert.True(behavior.IsSpecialized);
        Assert.Equal(MelodicSegmentCategory.Body, behavior.StochasticProfileCategory);
        Assert.Equal(CantusFunctionalKind.Mediation, behavior.FunctionalKind);
        Assert.Equal(0.0, behavior.AscentBiasOverride);
    }

    [Fact]
    public void BehaviorRegistry_Transitus_UsesNonCadentialBridgeBehavior()
    {
        var behavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Transitus);

        Assert.Equal(MelodicSegmentCategory.Body, behavior.Category);
        Assert.True(behavior.IsSpecialized);
        Assert.Equal(MelodicSegmentCategory.Body, behavior.StochasticProfileCategory);
        Assert.Equal(CantusFunctionalKind.Mediation, behavior.FunctionalKind);
        Assert.False(behavior.RequiresCadence);
        Assert.False(behavior.FinalCadence);
        Assert.False(behavior.InternalCadence);
        Assert.Equal(0.0, behavior.CadentialChrononMultiplier);
        Assert.Equal(MelodicClosurePolicy.DeferClosure, behavior.ClosurePolicy);
    }

    [Fact]
    public void BehaviorRegistry_DifferentiaDefersClosure()
    {
        var behavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.ConjunctiveClosure);

        Assert.Equal(MelodicSegmentCategory.Terminal, behavior.Category);
        Assert.Equal(MelodicClosurePolicy.DeferClosure, behavior.ClosurePolicy);
    }

    // ═══════════════════════════════════════════════════════════════
    // ChantWordProjector behavior consumption
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Projector_OpeningBehavior_AppliesFirstAccentAndWordFlag()
    {
        var projector = CreateProjector(MelodicSegmentKind.Initium, [0, 1, 2]);

        projector.Project();

        Assert.NotNull(projector.Output);
        var output = projector.Output;
        Assert.Equal(0.8, output.AccentWeights[0]);
        Assert.Equal(0.5, output.AccentWeights[^1]);
        Assert.True((output.NoteFlags[0] & ChantNoteFlags.AccentWord) != 0);
        Assert.True((output.NoteFlags[^1] & ChantNoteFlags.CadenceFinal) == 0);
        Assert.True((output.NoteFlags[^1] & ChantNoteFlags.CadenceInternal) == 0);
    }

    [Fact]
    public void Projector_PreparatioBehavior_AppliesInternalCadenceWithoutTerminalAccent()
    {
        var projector = CreateProjector(MelodicSegmentKind.Preparatio, [4, 2, 1]);

        // Simulate post-promotion role: in production, a Preparatio that wins
        // the MediatioPromotionService contest is reassigned to the Mediatio
        // role, which bypasses MelodicSegmentBehaviorRegistry.ForRoleAdjusted's
        // softening pass. Without this, the default InternalCadentialEvent
        // role triggers the softening (Preparatio is in the cadence-shaped
        // softening set), which strips InternalCadence and the test's
        // CadenceInternal flag assertion fails. The test name implies the
        // unsoftened behavior — set the role explicitly to match.
        projector.CadentialRole = CadentialEventRole.Mediatio;
        projector.Project();

        Assert.NotNull(projector.Output);
        var output = projector.Output;
        Assert.All(output.AccentWeights, weight => Assert.Equal(0.5, weight));
        Assert.True((output.NoteFlags[^1] & ChantNoteFlags.CadenceInternal) != 0);
        Assert.True((output.NoteFlags[^1] & ChantNoteFlags.CadenceFinal) == 0);
    }

    [Fact]
    public void Projector_JubilusBehavior_AppliesTerminalCadenceAndExtension()
    {
        var projector = CreateProjector(MelodicSegmentKind.TerminalMelismaAppendage, [0, 1, 0]);

        projector.Project();

        Assert.NotNull(projector.Output);
        var output = projector.Output;
        Assert.Equal(0.9, output.AccentWeights[^1]);
        Assert.True((output.NoteFlags[^1] & ChantNoteFlags.CadenceFinal) != 0);
        Assert.True((output.NoteFlags[^1] & ChantNoteFlags.CadenceInternal) == 0);
        Assert.True(output.EstimatedChronons > ChrononTime.CHRONONS_PER_QUARTER_NOTE);
    }

    [Fact]
    public void Projector_TerminalBehavior_AppliesFinalCadenceMetadata()
    {
        var projector = CreateProjector(MelodicSegmentKind.Termination, [2, 1, 0]);

        projector.Project();

        Assert.NotNull(projector.Output);
        var output = projector.Output;
        Assert.Equal(0.9, output.AccentWeights[^1]);
        Assert.True((output.NoteFlags[^1] & ChantNoteFlags.CadenceFinal) != 0);
        Assert.True(output.EstimatedChronons > ChrononTime.CHRONONS_PER_QUARTER_NOTE);
        Assert.Equal(MelodicClosurePolicy.ForceFinalis, output.ClosurePolicy);
    }

    [Fact]
    public void Projector_TransitusBehavior_PropagatesDeferredClosurePolicy()
    {
        var projector = CreateProjector(MelodicSegmentKind.Transitus, [4, 3, 2]);

        projector.Project();

        Assert.NotNull(projector.Output);
        Assert.Equal(MelodicClosurePolicy.DeferClosure, projector.Output.ClosurePolicy);
    }

    [Fact]
    public void Processor_ForceFinalis_AddsBridgeNotesToFinalis()
    {
        var schematic = CreateSchematic(
            MelodicSegmentKind.Termination,
            MelodicClosurePolicy.ForceFinalis,
            [3]);
        var processor = new SchematicProcessor
        {
            Length = ChrononTime.CHRONONS_PER_WHOLE_NOTE,
            TargetChannel = 0
        };

        processor.Process(schematic);

        Assert.NotNull(processor.Output);
        Assert.Equal(4, processor.Output.Entries.Length);
        Assert.Equal(62, processor.Output.Entries[^1].MidiPitch);
    }

    [Fact]
    public void Processor_PreserveGeneratedEnding_DoesNotAddFinalisBridgeNotes()
    {
        var schematic = CreateSchematic(
            MelodicSegmentKind.Inventio,
            MelodicClosurePolicy.PreserveGeneratedEnding,
            [3]);
        var processor = new SchematicProcessor
        {
            Length = ChrononTime.CHRONONS_PER_WHOLE_NOTE,
            TargetChannel = 0
        };

        processor.Process(schematic);

        Assert.NotNull(processor.Output);
        Assert.Single(processor.Output.Entries);
        Assert.NotEqual(62, processor.Output.Entries[^1].MidiPitch);
    }

    [Fact]
    public void Processor_DeferClosure_DoesNotAddFinalisBridgeNotes()
    {
        var schematic = CreateSchematic(
            MelodicSegmentKind.Transitus,
            MelodicClosurePolicy.DeferClosure,
            [3]);
        var processor = new SchematicProcessor
        {
            Length = ChrononTime.CHRONONS_PER_WHOLE_NOTE,
            TargetChannel = 0
        };

        processor.Process(schematic);

        Assert.NotNull(processor.Output);
        Assert.Single(processor.Output.Entries);
        Assert.NotEqual(62, processor.Output.Entries[^1].MidiPitch);
    }

    // ═══════════════════════════════════════════════════════════════
    // StochasticProfile
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Profile_Opening_HasPositiveAscentBias()
    {
        var contract = ModalContract.Get(1);
        var profile = StochasticProfile.ForSegment(
            MelodicSegmentCategory.Opening, TextureState.SemiOrnate, contract);

        Assert.True(profile.AscentBias > 0);
        Assert.Equal(contract.TenorDegree, profile.TargetDegree);
    }

    [Fact]
    public void Profile_Terminal_TargetsFinalis()
    {
        var contract = ModalContract.Get(1);
        var profile = StochasticProfile.ForSegment(
            MelodicSegmentCategory.Terminal, TextureState.SemiOrnate, contract);

        Assert.True(profile.AscentBias < 0);
        Assert.Equal(0, profile.TargetDegree);
    }

    [Fact]
    public void Profile_Sustained_NeutralBias()
    {
        var contract = ModalContract.Get(1);
        var profile = StochasticProfile.ForSegment(
            MelodicSegmentCategory.Sustained, TextureState.SemiOrnate, contract);

        Assert.Equal(0.0, profile.AscentBias);
        Assert.Equal(contract.TenorDegree, profile.TargetDegree);
    }

    [Fact]
    public void Profile_KindEntryPoint_MatchesCategoryDefault()
    {
        var contract = ModalContract.Get(1);
        var kindProfile = StochasticProfile.ForSegment(
            MelodicSegmentKind.Initium, TextureState.SemiOrnate, contract);
        var categoryProfile = StochasticProfile.ForSegment(
            MelodicSegmentCategory.Opening, TextureState.SemiOrnate, contract);

        Assert.Equal(categoryProfile, kindProfile);
    }

    [Fact]
    public void Profile_Preparatio_UsesTransitionOverride()
    {
        var contract = ModalContract.Get(1);
        var preparatioProfile = StochasticProfile.ForSegment(
            MelodicSegmentKind.Preparatio, TextureState.SemiOrnate, contract);
        var terminalProfile = StochasticProfile.ForSegment(
            MelodicSegmentCategory.Terminal, TextureState.SemiOrnate, contract);

        Assert.Equal(contract.TenorDegree, preparatioProfile.StartDegree);
        Assert.Equal(contract.MediantDegree, preparatioProfile.TargetDegree);
        Assert.Equal(-0.35, preparatioProfile.AscentBias);
        Assert.NotEqual(terminalProfile.TargetDegree, preparatioProfile.TargetDegree);
    }

    [Fact]
    public void Profile_Jubilus_UsesFinalisMelismaOverride()
    {
        var contract = ModalContract.Get(1);
        var profile = StochasticProfile.ForSegment(
            MelodicSegmentKind.TerminalMelismaAppendage, TextureState.SemiOrnate, contract);

        Assert.Equal(0, profile.StartDegree);
        Assert.Equal(0, profile.TargetDegree);
        Assert.Equal(0.0, profile.AscentBias);
    }

    [Fact]
    public void Profile_Flexa_UsesStrongerDescendingBias()
    {
        var contract = ModalContract.Get(1);
        var profile = StochasticProfile.ForSegment(
            MelodicSegmentKind.Flexa, TextureState.SemiOrnate, contract);

        Assert.Equal(contract.TenorDegree, profile.StartDegree);
        Assert.Equal(contract.MediantDegree, profile.TargetDegree);
        Assert.Equal(-0.45, profile.AscentBias);
    }

    [Fact]
    public void Profile_InternalMelisma_UsesAppendageRangeWithoutCadenceBias()
    {
        var contract = ModalContract.Get(1);
        var profile = StochasticProfile.ForSegment(
            MelodicSegmentKind.InternalMelisma, TextureState.SemiOrnate, contract);
        var appendageProfile = StochasticProfile.ForSegment(
            MelodicSegmentCategory.Appendage, TextureState.SemiOrnate, contract);

        Assert.Equal(appendageProfile.MinNotes, profile.MinNotes);
        Assert.Equal(appendageProfile.MaxNotes, profile.MaxNotes);
        Assert.Equal(0.0, profile.AscentBias);
    }

    [Fact]
    public void Profile_CadentialExtension_UsesFinalisMelismaOverride()
    {
        var contract = ModalContract.Get(1);
        var profile = StochasticProfile.ForSegment(
            MelodicSegmentKind.CadentialExtension, TextureState.SemiOrnate, contract);

        Assert.Equal(0, profile.StartDegree);
        Assert.Equal(0, profile.TargetDegree);
        Assert.Equal(0.0, profile.AscentBias);
    }

    [Fact]
    public void Profile_FinalCell_StrengthensTerminalResolution()
    {
        var contract = ModalContract.Get(1);
        var profile = StochasticProfile.ForSegment(
            MelodicSegmentKind.FinalisLandingClosure, TextureState.SemiOrnate, contract);

        Assert.Equal(0, profile.TargetDegree);
        Assert.Equal(-0.6, profile.AscentBias);
    }

    // ═══════════════════════════════════════════════════════════════
    // Contrary-after-leap obligation (2026-06-10)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Replays the leap-debt automaton over a sequence and fails on any violation
    /// while debt is outstanding: same-direction disjunct motion, or ANY further
    /// leap ≥ a fourth (a contrary leap is the zigzag angularity, not
    /// compensation). Debts come from the default parameter record (D248: fifth
    /// and fourth each owe 1 — the corpus median recovery); contrary steps/thirds
    /// repay their size; repetition and same-direction steps defer. Mirrors the
    /// intonation discharge: an ascending +4 fifth from a final-class degree onto
    /// the tenor clears its remaining debt after two further tenor soundings.
    /// </summary>
    private static void AssertNoSameDirectionDisjunctWhilePending(
        ImmutableArray<int> degrees, int initialDebt, int tenorDegree, string context)
    {
        int debt = initialDebt;
        bool intonationEligible = initialDebt > 0 && degrees[0] == tenorDegree;
        int tenorSoundings = 0;

        for (int i = 1; i < degrees.Length; i++)
        {
            int interval = degrees[i] - degrees[i - 1];
            int abs = Math.Abs(interval);
            if (debt != 0)
            {
                Assert.False(abs >= 2 && Math.Sign(interval) == Math.Sign(debt),
                    $"{context}: same-direction disjunct {degrees[i - 1]}->{degrees[i]} " +
                    $"while leap debt {debt} is outstanding. Sequence: {string.Join(",", degrees)}");
                Assert.False(abs >= 3,
                    $"{context}: leap {degrees[i - 1]}->{degrees[i]} while leap debt " +
                    $"{debt} is outstanding. Sequence: {string.Join(",", degrees)}");
            }
            if (abs >= 3)
            {
                var motion = WalkerParameters.Default.Motion;
                debt = Math.Sign(interval)
                    * (abs >= 4 ? motion.FifthLeapDebt : motion.FourthLeapDebt);
                intonationEligible = interval == 4 && degrees[i] == tenorDegree
                    && (((degrees[i - 1] % 7) + 7) % 7) == 0;
                tenorSoundings = 0;
            }
            else
            {
                if (interval != 0 && debt != 0 && Math.Sign(interval) == -Math.Sign(debt))
                    debt = Math.Sign(debt) * Math.Max(0, Math.Abs(debt) - abs);
                if (debt > 0 && intonationEligible && degrees[i] == tenorDegree
                    && ++tenorSoundings >= 2)
                    debt = 0;
            }
        }
    }

    [Fact]
    public void Generate_NoConsecutiveLeaps_EitherDirection()
    {
        // "Improper angularity" (2026-06-10, melody-2 m20: A↓D↑G): two adjacent
        // intervals each >= a fourth are forbidden whether they compound or
        // zigzag. Stacked thirds remain legal (the relaxed grammar rule).
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 30; trial++)
                {
                    var result = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.SemiOrnate, null, 10, new Random(trial));

                    for (int i = 2; i < result.Length; i++)
                    {
                        int a = Math.Abs(result[i - 1] - result[i - 2]);
                        int b = Math.Abs(result[i] - result[i - 1]);
                        Assert.False(a >= 3 && b >= 3,
                            $"Mode {mode} {kind} trial {trial}: consecutive leaps " +
                            $"{result[i - 2]}->{result[i - 1]}->{result[i]}. " +
                            $"Sequence: {string.Join(",", result)}");
                    }
                }
            }
        }
    }

    [Fact]
    public void Generate_RecitationWord_NeverOvershootsBelowTheFinal()
    {
        // ISS-053 (user obs melody-2 mm. 35–36: A-G-D-C-D-E-F-A — a Tenor
        // recitation whose G→D fourth lands on the final, then a step overshoots
        // to the subfinal C). A Sustained word in an AUTHENTIC mode must never drop
        // below the final by way of a leap. Sweep the recitation kind across the
        // authentic modes and many seeds; the walker's per-note floor must hold —
        // the shared predicate finds zero overshoots.
        var authentic = new[] { 1, 3, 5, 7 };
        foreach (int mode in authentic)
        {
            var contract = ModalContract.Get(mode);
            for (int trial = 0; trial < 80; trial++)
            {
                var result = StochasticWordGenerator.Generate(
                    mode, MelodicSegmentKind.Tenor, TextureState.SemiOrnate, null, 12,
                    new Random(trial), previousTailDegree: 0);

                Assert.False(
                    Services.Generators.GregorianChant.Grammar.MelodicGrammarAnalyzer
                        .ContainsSubfinalOvershoot(result, contract),
                    $"Mode {mode} trial {trial}: recitation overshot below the final: " +
                    $"[{string.Join(",", result)}]");
            }
        }
    }

    [Fact]
    public void Generate_PlagalRecitation_MayDescendBelowTheFinal_RuleSelfDisables()
    {
        // The floor is AUTHENTIC-only: in the plagal modes the final sits
        // mid-ambitus and below-final recitation is native (mode 2 floor = a third
        // below the final). The predicate must report no overshoot regardless of
        // shape, so the walker is never wrongly constrained there.
        foreach (int mode in new[] { 2, 4, 6, 8 })
        {
            var contract = ModalContract.Get(mode);
            // A literal leap-then-below shape: in a plagal mode it is licit.
            Assert.False(contract.IsSubfinalOvershoot(3, 0, -1),
                $"Mode {mode}: the sub-final floor must self-disable in the plagal modes.");
        }
    }

    [Fact]
    public void Generate_InheritedValley_ApexNeverFramesATritoneAcrossTheJoin()
    {
        // ISS-057 (asset "2-4" mm. 11–12): the Tenor word dips to a valley E and the
        // next Termination word's arch peaks on B♭ a tritone above it — a CROSS-word
        // frame the within-word filters cannot see. The orchestrator threads the prior
        // word's contour low; the walker seeds its running minimum with it, so the
        // first apex after a join is judged against the inherited valley. Mode 1:
        // seed the valley E (degree 1) and the join tail F (degree 2, the specimen),
        // sweep arching kinds and many seeds; reconstructing the full contour
        // [valley, ...word] must carry no framed tritone (no apex 6 semitones above
        // the valley — the walker either lifts the apex to C or caps the arch).
        var contract = ModalContract.Get(1);
        const int valleyE = 1;
        foreach (var kind in new[]
        {
            MelodicSegmentKind.Termination, MelodicSegmentKind.Body,
            MelodicSegmentKind.Tenor, MelodicSegmentKind.Cauda,
        })
        {
            for (int trial = 0; trial < 80; trial++)
            {
                var result = StochasticWordGenerator.Generate(
                    1, kind, TextureState.Ornate, null, 8, new Random(trial),
                    previousTailDegree: 2, previousContourLowDegree: valleyE);

                var framed = new[] { valleyE }.Concat(result).ToArray();
                Assert.False(
                    Services.Generators.GregorianChant.Grammar.MelodicGrammarAnalyzer
                        .ContainsFramedTritone(framed, contract),
                    $"{kind} trial {trial}: an apex frames a tritone over the inherited " +
                    $"valley E: [{string.Join(",", result)}]");
            }
        }
    }

    [Fact]
    public void Generate_NoFramedTritone_WithinAWord_AllModesKindsSeeds()
    {
        // ISS-057 intra-word backstop: even without an inherited valley, the walker
        // must never build an arch whose apex frames a tritone over a valley INSIDE
        // the same word (the running minimum is seeded with the word's own start).
        // Sweep every mode, segment kind, many seeds and a long length.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            var contract = ModalContract.Get(mode);
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 40; trial++)
                {
                    var result = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.Ornate, null, 12, new Random(trial));

                    Assert.False(
                        Services.Generators.GregorianChant.Grammar.MelodicGrammarAnalyzer
                            .ContainsFramedTritone(result, contract),
                        $"Mode {mode} {kind} trial {trial}: intra-word framed tritone: " +
                        $"[{string.Join(",", result)}]");
                }
            }
        }
    }

    [Fact]
    public void Generate_NeverEmitsAFifthBounce_AllModesKindsSeeds()
    {
        // ISS-058: the walker bans two leaps in a row (the consecutive-leap filter
        // and the leap-debt obligation both block a second fifth), so it can never
        // emit a double-fifth bounce at all — resolved or not. The bounce rule
        // therefore governs only AUTHORED material; this sweep guards that the walker
        // stays bounce-free across every mode, kind, and seed (cadential or not, the
        // predicate finds nothing because there is no bounce to find).
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            var contract = ModalContract.Get(mode);
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 40; trial++)
                {
                    var result = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.Ornate, null, 12, new Random(trial));

                    Assert.False(
                        Services.Generators.GregorianChant.Grammar.MelodicGrammarAnalyzer
                            .ContainsUnresolvedFifthBounce(result, contract, wordIsCadential: false),
                        $"Mode {mode} {kind} trial {trial}: walker emitted a fifth bounce: " +
                        $"[{string.Join(",", result)}]");
                }
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // Join clamp under a pending leap (2026-06-10, melody-2 m20)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Clamp_TailArrivedByDownLeap_ContraryOpeningClampedToAThird()
    {
        // The m20 case verbatim: previous word ended ...A,D (fifth down, tail 0,
        // pending -1); the realized opening was 3 (a fourth up = zigzag). The
        // clamp must pull it to a third above the tail.
        var clamped = DefaultMelodicSegmentBehavior.ClampOpeningLeapAfterFinalisLanding(
            previousTailDegree: 0, previousTailLeapDebt: -1, [3, 1, 2]);

        Assert.Equal(new[] { 2, 1, 2 }, clamped);
    }

    [Fact]
    public void Clamp_TailArrivedByDownLeap_SameDirectionOpeningClampedToAStep()
    {
        // Continuing the leap's own direction disjunctly is the pending
        // violation: at most a step below the tail.
        var clamped = DefaultMelodicSegmentBehavior.ClampOpeningLeapAfterFinalisLanding(
            previousTailDegree: 0, previousTailLeapDebt: -1, [-3, 0, 1]);

        Assert.Equal(new[] { -1, 0, 1 }, clamped);
    }

    [Fact]
    public void Clamp_NoPendingLeap_LegacyFourthRegimeUnchanged()
    {
        // Legacy re-anchor regime: tail at/below finalis, opening more than a
        // fourth away pulled to within a fourth, direction preserved.
        var clamped = DefaultMelodicSegmentBehavior.ClampOpeningLeapAfterFinalisLanding(
            previousTailDegree: 0, previousTailLeapDebt: 0, [5, 4, 3]);

        Assert.Equal(new[] { 3, 4, 3 }, clamped);

        // Within a fourth: untouched.
        var untouched = DefaultMelodicSegmentBehavior.ClampOpeningLeapAfterFinalisLanding(
            previousTailDegree: 0, previousTailLeapDebt: 0, [3, 1, 2]);
        Assert.Equal(new[] { 3, 1, 2 }, untouched);
    }

    [Fact]
    public void Clamp_PendingLeap_ConjunctOpeningsUntouched()
    {
        // A step or third on the contrary side is proper compensation — no clamp.
        var third = DefaultMelodicSegmentBehavior.ClampOpeningLeapAfterFinalisLanding(
            previousTailDegree: 0, previousTailLeapDebt: -1, [2, 1, 0]);
        Assert.Equal(new[] { 2, 1, 0 }, third);

        var repetition = DefaultMelodicSegmentBehavior.ClampOpeningLeapAfterFinalisLanding(
            previousTailDegree: 0, previousTailLeapDebt: -1, [0, 1, 0]);
        Assert.Equal(new[] { 0, 1, 0 }, repetition);
    }

    [Fact]
    public void Clamp_TailAboveFinalis_WideDescendingLeap_ClampedToFifth()
    {
        // ISS-077 #2 (asset 1-2 m20): recitation tail A (degree 4), mediation opening C
        // (degree -1) — a descending SIXTH (5 steps). No leap debt and the tail is ABOVE
        // the finalis, so neither legacy regime fired and the sixth shipped. The general
        // seam cap pulls the opening to within a fifth, preserving direction: the A→C
        // sixth becomes the idiomatic A→D fifth.
        var clamped = DefaultMelodicSegmentBehavior.ClampOpeningLeapAfterFinalisLanding(
            previousTailDegree: 4, previousTailLeapDebt: 0, [-1, 0, 1]);

        Assert.Equal(new[] { 0, 0, 1 }, clamped);
    }

    [Fact]
    public void Clamp_TailAboveFinalis_FifthOrLess_Untouched()
    {
        // A fifth (4 steps) from a mid-register tail is licit; the general seam cap only
        // forbids the sixth-and-wider, so a fifth join (A → D) is left alone.
        var clamped = DefaultMelodicSegmentBehavior.ClampOpeningLeapAfterFinalisLanding(
            previousTailDegree: 4, previousTailLeapDebt: 0, [0, 1]);

        Assert.Equal(new[] { 0, 1 }, clamped);
    }

    [Fact]
    public void Clamp_SeamTritone_NudgedTowardTailToBreakIt()
    {
        // A tail→opening tritone (mode 1: B♭ degree 5 → E degree 1) passes the fifth width
        // cap (a 4-step span) but is never acceptable. With the contract supplied, the
        // opening is nudged one step toward the tail (E → F), so B♭→F is a clean fourth.
        var clamped = DefaultMelodicSegmentBehavior.ClampOpeningLeapAfterFinalisLanding(
            previousTailDegree: 5, previousTailLeapDebt: 0, [1, 0],
            ModalContract.Get(1));

        Assert.Equal(new[] { 2, 0 }, clamped);
    }

    [Fact]
    public void Generate_NoSameDirectionDisjunctMotion_WhileALeapIsPending()
    {
        // A leap (>= a fourth) — even one discharged onto a structural tone —
        // may not be continued by further same-direction disjunct motion until
        // contrary motion arrives; repetition and same-direction steps defer.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 30; trial++)
                {
                    var result = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.SemiOrnate, null, 10, new Random(trial),
                        parameters: SampledWalkOnly);

                    AssertNoSameDirectionDisjunctWhilePending(
                        result, 0, ModalContract.Get(mode).TenorDegree,
                        $"Mode {mode} {kind} trial {trial}");
                }
            }
        }
    }

    [Fact]
    public void Generate_InheritedPendingLeap_ConstrainsTheOpeningMotion()
    {
        // The previous word ended with an under-compensated ascending fifth onto
        // the tenor (the m4 case: D->A, joined by repetition). The next word
        // inherits debt +3 and must repay it with contrary conjunct motion before
        // any disjunct rise or further leap.
        var contract = ModalContract.Get(1);
        for (int trial = 0; trial < 60; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Tenor, TextureState.SemiOrnate, null, 10,
                new Random(trial),
                previousTailDegree: contract.TenorDegree,
                previousTailLeapDebt: +3);

            AssertNoSameDirectionDisjunctWhilePending(
                result, +3, contract.TenorDegree, $"trial {trial}");
        }
    }

    // D248 (2026-08-26): the debt economy is corpus-shaped — a fifth now owes ONE
    // contrary step (the corpus median recovery), not three; a fourth still owes
    // one. The pre-D248 expectations (fifth owes 3) are in this file's history.
    [Theory]
    [InlineData(new[] { 0, 4 }, +1)]           // ascending fifth: owes one (corpus median)
    [InlineData(new[] { 4, 0 }, -1)]           // descending fifth: owes one
    [InlineData(new[] { 0, 3 }, +1)]           // a fourth owes one (the original heal contract)
    [InlineData(new[] { 0, 3, 2 }, 0)]         // fourth repaid by one contrary step
    [InlineData(new[] { 0, 4, 3 }, 0)]         // fifth: one contrary step repays it whole
    [InlineData(new[] { 0, 4, 2 }, 0)]         // a contrary third more than covers it
    [InlineData(new[] { 0, 4, 3, 2, 1 }, 0)]   // further contrary steps keep it discharged
    [InlineData(new[] { 0, 4, 4 }, +1)]        // repetition defers, not repays (one sounding < discharge)
    [InlineData(new[] { 0, 4, 5 }, +1)]        // same-direction step defers
    [InlineData(new[] { 0, 1, 2 }, 0)]         // no leap, no debt
    [InlineData(new[] { 0, 4, 3, 4 }, 0)]      // repaid before the deferral
    [InlineData(new[] { 3, -1, 0 }, 0)]        // the m44 approach: one step up now repays the fifth (D248)
    [InlineData(new[] { 0, 4, 5, 4 }, 0)]      // the contrary step repays the whole debt
    [InlineData(new[] { 0, 4, 5, 4, 5, 4 }, 0)]
    [InlineData(new[] { 0, 4, 3, 4, 5, 4 }, 0)]
    [InlineData(new[] { 1, 4, 5, 4, 5, 4 }, 0)]
    // Intonation discharge (tenor = 4): repetition never repays, so only the
    // second tenor sounding clears the final→tenor fifth — recitation IS the
    // stabilization. Still reachable at debt 1.
    [InlineData(new[] { 0, 4, 4, 4 }, 0)]      // second sounding discharges
    public void PendingLeapDebt_ReplaysTheObligationAutomaton(int[] degrees, int expected)
    {
        Assert.Equal(expected,
            StochasticWordGenerator.PendingLeapDebt([.. degrees], tenorDegree: 4));
    }

    [Fact]
    public void PendingLeapDebt_InheritedDebtOnTheTenor_DischargesByRepercussion()
    {
        // Cross-join case: the previous word ended final→tenor (debt +3); this
        // word starts ON the tenor (join smoothing) and recites. Two tenor
        // soundings discharge the inherited debt.
        Assert.Equal(0, StochasticWordGenerator.PendingLeapDebt(
            [4, 5, 4, 5, 4], tenorDegree: 4, initialDebt: +3));

        // One sounding is not enough (the contrary step also repaid 1 → 2 left).
        Assert.Equal(+2, StochasticWordGenerator.PendingLeapDebt(
            [4, 5, 4], tenorDegree: 4, initialDebt: +3));

        // Inherited debt NOT starting on the tenor gets no discharge shortcut.
        Assert.Equal(+3, StochasticWordGenerator.PendingLeapDebt(
            [2, 2], tenorDegree: 4, initialDebt: +3));
    }

    /// <summary>The walker as before D435's second amendment: the opening word's note count two
    /// to four, a two-note opening the final, then the reciting tone.</summary>
    private static readonly WalkerParameters OpeningAsBefore = WalkerParameters.Default with
    {
        Opening = WalkerParameters.Default.Opening with { NoteCountFromCorpus = false }
    };

    [Fact]
    public void Generate_TwoNoteOpening_IsTheIntonation_FinalToTenor()
    {
        // Coherent intonation plan (melody-1 m1): a phrase-initial 2-note Opening
        // cannot establish the reciting tone from the subfinal (the tenor is a
        // sixth away), so it IS the intonation: final→tenor, whenever that fifth
        // is legal in the mode. D435 second amendment: only with the Opening knob
        // "Note count from the corpus" at 0 (see OpeningWordNoteCountsTests for 1).
        foreach (int mode in new[] { 1, 2, 5, 7 }) // modes whose tenor sits within a fifth of the final
        {
            var contract = ModalContract.Get(mode);
            for (int trial = 0; trial < 10; trial++)
            {
                var result = StochasticWordGenerator.Generate(
                    mode, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                    null, 2, new Random(trial), parameters: OpeningAsBefore);

                Assert.Equal(2, result.Length);
                Assert.Equal(0, result[0]);
                Assert.Equal(contract.TenorDegree, result[1]);
            }
        }
    }

    [Fact]
    public void Generate_DrawnOpenings_DirectFifthIntonationIsTheRareGesture()
    {
        // Intonation species weighting (user obs: openings more often ascend
        // note-wise to the tenor than by leap; the direct fifth is the marked
        // initium gesture, not the default). Drawn Opening budgets (the knob at 0) are the max of two
        // uniforms over 2–4, so the 2-note budget — the one that forces the
        // direct fifth — lands ~1/9 of the time, not a coin flip.
        // D435 second amendment: only with the Opening knob "Note count from the corpus"
        // at 0; at 1 the count is the corpus's (OpeningWordNoteCountsTests).
        int twoNote = 0, total = 200;
        for (int trial = 0; trial < total; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, 0, new Random(trial), parameters: OpeningAsBefore);

            Assert.InRange(result.Length, 2, 4);
            if (result.Length == 2) twoNote++;
        }

        Assert.True(twoNote > 0,
            "The direct-fifth intonation should remain in the vocabulary.");
        Assert.True(twoNote <= total / 4,
            $"{twoNote}/{total} drawn openings were the 2-note direct fifth — " +
            "the marked gesture is supposed to be rare.");
    }

    [Fact]
    public void Generate_DrawnOpenings_StartRegisterVaries_IncludingAboveTheFinal()
    {
        // Intonation start-register draw (user obs): the repertoire's most common
        // intonation climbs from ABOVE the final (mode-1 psalm tone F–G–A starts
        // on the mediant), which the old subfinal-only profile start could never
        // produce. Drawn phrase-initial openings must show all three registers.
        var contract = ModalContract.Get(1);
        bool sawFinal = false, sawMediant = false, sawSubfinal = false;
        for (int trial = 0; trial < 200; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, 0, new Random(trial));

            if (result.Length < 3) continue; // forced [0, tenor] intonation
            if (result[0] == 0) sawFinal = true;
            if (result[0] == contract.MediantDegree) sawMediant = true;
            if (result[0] == contract.SubfinalDegree) sawSubfinal = true;
        }

        Assert.True(sawFinal, "No drawn opening started on the final.");
        Assert.True(sawMediant, "No drawn opening started on the mediant (the F–G–A species).");
        Assert.True(sawSubfinal, "The subfinal start should remain in the vocabulary.");
    }

    [Fact]
    public void Generate_DrawnOpenings_TheStepwiseIntonationExists()
    {
        // The point of the wider budget + raised start register: a genuinely
        // conjunct ascent that establishes the reciting tone (F–G–A: no interval
        // larger than a third, tenor sounded or handed off within a step) must be
        // generatable — previously the only tenor-reaching openings were the
        // direct fifth or stacked thirds.
        var contract = ModalContract.Get(1);
        bool found = false;
        for (int trial = 0; trial < 200 && !found; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, 0, new Random(trial));

            if (result.Length < 3) continue;

            bool conjunct = true;
            for (int i = 1; i < result.Length; i++)
                if (Math.Abs(result[i] - result[i - 1]) > 2) conjunct = false;

            bool establishesTenor = result.Contains(contract.TenorDegree)
                || Math.Abs(result[^1] - contract.TenorDegree) <= 1;

            found = conjunct && establishesTenor;
        }

        Assert.True(found,
            "No drawn opening was a conjunct ascent establishing the tenor — " +
            "the repertoire's most common intonation species is ungeneratable.");
    }

    // ═══════════════════════════════════════════════════════════════
    // Repercussion licensing + centricity (2026-06-11, tessitura work)
    // ═══════════════════════════════════════════════════════════════

    private static int CountRepeats(int mode, MelodicSegmentKind kind, int trials, int count)
    {
        int repeats = 0;
        for (int trial = 0; trial < trials; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                mode, kind, TextureState.SemiOrnate, null, count, new Random(trial));
            for (int i = 1; i < result.Length; i++)
                if (result[i] == result[i - 1]) repeats++;
        }
        return repeats;
    }

    [Fact]
    public void Generate_RepercussionDial_AddsRecitation_OverTheDialZeroBaseline()
    {
        // The dial 0 baseline carries only the legacy total-weight-collapse
        // fallback's rare repeats; dial 1.0 must add LICENSED repercussion on
        // top of it (same seeds, same words).
        double prior = RepercussionParameters.Dial;
        try
        {
            RepercussionParameters.Dial = 0.0;
            int atZero = CountRepeats(1, MelodicSegmentKind.Tenor, trials: 60, count: 10);

            RepercussionParameters.Dial = 1.0;
            int atOne = CountRepeats(1, MelodicSegmentKind.Tenor, trials: 60, count: 10);

            Assert.True(atOne > atZero,
                $"Dial 1.0 should add recitation over the dial-0 baseline: dial0={atZero}, dial1={atOne}.");
        }
        finally
        {
            RepercussionParameters.Dial = prior;
        }
    }

    [Fact]
    public void Generate_RepercussionDialFull_RecitesEntirelyOnTheTenor()
    {
        // Dial 1.0 (reinterpreted 2026-06-18) = the tenor FRACTION is 1: EVERY note
        // of a Sustained word is the reciting tone — a full drone. The walk starts on
        // the tenor (Sustained profile StartDegree) and every body note is forced to
        // repeat it, the tristropha cap deliberately lifted. (Cento/corpus
        // realizations bypass this; the stochastic walker is exercised directly here.)
        double prior = RepercussionParameters.Dial;
        try
        {
            RepercussionParameters.Dial = 1.0;
            var contract = ModalContract.Get(1);
            for (int trial = 0; trial < 60; trial++)
            {
                var result = StochasticWordGenerator.Generate(
                    1, MelodicSegmentKind.Tenor, TextureState.SemiOrnate,
                    null, 10, new Random(trial));

                Assert.All(result, d => Assert.Equal(contract.TenorDegree, d));
            }
        }
        finally
        {
            RepercussionParameters.Dial = prior;
        }
    }

    [Fact]
    public void Generate_RepercussionDialMid_RecitesButArticulates()
    {
        // An intermediate dial is a PARTIAL tenor fraction: recitation occurs on the
        // reciting tone, but the word is not a pure drone — at least some notes leave
        // the tenor (the soft path articulates around it). Bounds the new dial between
        // its endpoints (0 = no recitation, 1 = full drone).
        double prior = RepercussionParameters.Dial;
        try
        {
            RepercussionParameters.Dial = 0.5;
            var contract = ModalContract.Get(1);
            int tenorNotes = 0, totalNotes = 0;
            for (int trial = 0; trial < 60; trial++)
            {
                var result = StochasticWordGenerator.Generate(
                    1, MelodicSegmentKind.Tenor, TextureState.SemiOrnate,
                    null, 10, new Random(trial));

                foreach (int d in result)
                {
                    if (d == contract.TenorDegree) tenorNotes++;
                    totalNotes++;
                }
            }

            Assert.True(tenorNotes > 0, "Mid dial produced no tenor recitation at all.");
            Assert.True(tenorNotes < totalNotes,
                $"Mid dial should not be a full drone: tenor={tenorNotes}/{totalNotes}.");
        }
        finally
        {
            RepercussionParameters.Dial = prior;
        }
    }

    [Fact]
    public void Generate_RepercussionRun_NeverExceedsRunMax_BelowDialOne()
    {
        // Audit 2001 (2026-09-04): the forcing draw formerly chained past the run
        // cap geometrically (each step another dial draw), so 9-sounding runs
        // shipped at dial 0.65 while RunMax (D248, corpus P95 = 3) capped only the
        // weighted candidate path. ForcingArmed now honors the same cap, so below
        // dial 1.0 NO same-pitch run may exceed RunMax. Dial 1.0 keeps its ruled
        // lifted-cap meaning (asserted by the full-drone test above).
        double prior = RepercussionParameters.Dial;
        try
        {
            RepercussionParameters.Dial = 0.65;
            int runMax = WalkerParameters.Current.Recitation.RunMax;
            foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
            {
                for (int trial = 0; trial < 60; trial++)
                {
                    var r = StochasticWordGenerator.Generate(
                        mode, MelodicSegmentKind.Tenor, TextureState.SemiOrnate,
                        null, 12, new Random(trial));

                    int run = 1;
                    for (int i = 1; i < r.Length; i++)
                    {
                        run = r[i] == r[i - 1] ? run + 1 : 1;
                        Assert.True(run <= runMax,
                            $"Mode {mode} trial {trial}: [{string.Join(",", r)}] holds a " +
                            $"{run}-sounding run at {i} (cap {runMax}, dial 0.65).");
                    }
                }
            }
        }
        finally
        {
            RepercussionParameters.Dial = prior;
        }
    }

    [Fact]
    public void Generate_Repercussion_NotLicensedOutsideSustainedWords()
    {
        // For non-Sustained kinds the dial licenses NO candidate, so the walk
        // is byte-identical at any dial setting — openings, bodies, and
        // cadence words keep the unison ban exactly as before.
        double prior = RepercussionParameters.Dial;
        try
        {
            foreach (var kind in new[]
            {
                MelodicSegmentKind.Initium, MelodicSegmentKind.Body,
                MelodicSegmentKind.Termination,
            })
            {
                for (int trial = 0; trial < 40; trial++)
                {
                    RepercussionParameters.Dial = 0.0;
                    var atZero = StochasticWordGenerator.Generate(
                        1, kind, TextureState.SemiOrnate, null, 8, new Random(trial));

                    RepercussionParameters.Dial = 1.0;
                    var atOne = StochasticWordGenerator.Generate(
                        1, kind, TextureState.SemiOrnate, null, 8, new Random(trial));

                    Assert.Equal(atZero.ToArray(), atOne.ToArray());
                }
            }
        }
        finally
        {
            RepercussionParameters.Dial = prior;
        }
    }

    [Fact]
    public void Generate_TenorHover_PrefersTheLowerNeighbor()
    {
        // Neighbor economy (2026-06-11): chant's hover is A–G–A, not A–B♭–A —
        // the upper-neighbor move from the tenor is damped and the mutable
        // degree (B♭, degree 5 in mode 1) carries a scarcity weight. This is a
        // property of the WALK around the tenor, so the dial is pinned to 0 (no
        // forcing) — at the default 1.0 the word is a pure drone with no neighbors
        // to compare. Across a sweep of hover words the lower neighbor must dominate.
        double prior = RepercussionParameters.Dial;
        try
        {
            RepercussionParameters.Dial = 0.0;
            var contract = ModalContract.Get(1);
            int lower = 0, upper = 0;
            for (int trial = 0; trial < 100; trial++)
            {
                var result = StochasticWordGenerator.Generate(
                    1, MelodicSegmentKind.Tenor, TextureState.SemiOrnate,
                    null, 10, new Random(trial));
                foreach (int d in result)
                {
                    if (d == contract.TenorDegree - 1) lower++;
                    if (d == contract.TenorDegree + 1) upper++;
                }
            }

            Assert.True(lower > upper,
                $"Lower neighbor (G) should dominate the upper (B♭): G={lower}, B♭={upper}.");
        }
        finally
        {
            RepercussionParameters.Dial = prior;
        }
    }

    [Fact]
    public void Generate_RegisterCeiling_HomesTheWalk()
    {
        // Register licensing (2026-06-11): with a ceiling at tenor+1 (the
        // recitation-phrase license), the walk treats the degree above the
        // tenor as an inflection and rarely trespasses beyond it.
        var contract = ModalContract.Get(1);
        int ceiling = contract.TenorDegree + 1;
        int total = 0, above = 0;
        for (int trial = 0; trial < 100; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Tenor, TextureState.SemiOrnate,
                null, 10, new Random(trial),
                registerCeilingDegree: ceiling);
            foreach (int d in result)
            {
                total++;
                if (d > ceiling) above++;
            }
        }

        Assert.True(above <= total * 0.05,
            $"Ceiled walks trespassed above tenor+1 in {above}/{total} notes (> 5%).");
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 5)]
    [InlineData(5, 3)]
    [InlineData(6, 3)]
    [InlineData(7, 2)]
    [InlineData(8, 2)]
    public void ModalContract_MutableStepMod7_MatchesTheBStep(int mode, int expected)
    {
        Assert.Equal(expected, ModalContract.Get(mode).MutableStepMod7);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void ModalContract_MutableStepMod7_NullForDeuterus(int mode)
    {
        // Deuterus B is natively B-natural — fully diatonic, no scarcity.
        Assert.Null(ModalContract.Get(mode).MutableStepMod7);
    }

    [Fact]
    public void Generate_Anchored_ProducesALegalSeam()
    {
        // Anchored walks (cell approaches) know the note that follows their last
        // note — the cell opening. The melody-3 m44 class: an approach must not
        // arrive at the seam carrying leap debt AND leap again into the cell, nor
        // form a seam tritone / interval wider than a fifth. Sweep cadential
        // kinds, modes, seeds, and short approach lengths against the tenor and
        // mediant anchors.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            var contract = ModalContract.Get(mode);
            foreach (int anchor in new[] { contract.TenorDegree, contract.MediantDegree })
            {
                foreach (var kind in new[] { MelodicSegmentKind.Mediatio, MelodicSegmentKind.Termination })
                {
                    for (int trial = 0; trial < 25; trial++)
                    {
                        var result = StochasticWordGenerator.Generate(
                            mode, kind, TextureState.SemiOrnate, null, 3,
                            new Random(trial), endAnchorDegree: anchor);

                        if (result.IsDefaultOrEmpty) continue;
                        string ctx = $"Mode {mode} {kind} anchor {anchor} trial {trial}: " +
                                     $"[{string.Join(",", result)}] | {anchor}";

                        int seam = anchor - result[^1];
                        int seamAbs = Math.Abs(seam);
                        Assert.True(seamAbs <= 4, $"{ctx}: seam wider than a fifth");
                        Assert.False(contract.IsTritone(result[^1], anchor), $"{ctx}: seam tritone");

                        int debt = StochasticWordGenerator.PendingLeapDebt(result, contract.TenorDegree);
                        Assert.False(seamAbs >= 3 && debt != 0,
                            $"{ctx}: seam leap while debt {debt} is outstanding");
                    }
                }
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // Recitation-function honesty (2026-06-10)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Generate_TenorWithDisplacedEnds_StillRecitesTowardTheTenor()
    {
        // The m17 case: a Tenor word squeezed between a low previous tail (-1)
        // and a low end anchor (0) recited around the FINAL and never touched
        // the tenor. With the recitation waypoint the body must rise toward the
        // reciting tone before converging on the anchor. Aggregate claim so the
        // soft gravity isn't over-pinned: most walks reach the tenor's
        // neighborhood, and on average the peak sits well above the final.
        var contract = ModalContract.Get(1); // tenor = 4
        int reachedNeighborhood = 0;
        double peakSum = 0;
        const int Trials = 60;

        for (int trial = 0; trial < Trials; trial++)
        {
            var result = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Tenor, TextureState.SemiOrnate, null, 10,
                new Random(trial),
                endAnchorDegree: 0,
                previousTailDegree: -1);

            int peak = result.Max();
            peakSum += peak;
            if (peak >= contract.TenorDegree - 1)
                reachedNeighborhood++;
        }

        double averagePeak = peakSum / Trials;
        Assert.True(averagePeak >= 2.5,
            $"Average peak {averagePeak:0.00} — Tenor words are still reciting in the final's register.");
        Assert.True(reachedNeighborhood >= Trials / 2,
            $"Only {reachedNeighborhood}/{Trials} walks reached the tenor's neighborhood.");
    }

    // ═══════════════════════════════════════════════════════════════
    // Shape discipline (ISS-048, melody-2 mm. 4–5: A-G-F-G-A + C→A→F)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Generate_NoUnanchoredMirrorPalindrome_WithinAWord()
    {
        // CONTOUR-SYM-01: the walker must not emit a strictly-moving 5-note mirror
        // (X-Y-Z-Y-X, every interval sounding) unless it is FINAL-ANCHORED — an
        // endpoint or the center on the final (any octave). D-E-F-E-D stays legal
        // (asserts the final); A-G-F-G-A (mediant–tenor third suspended, final
        // absent) must never appear. Sweep modes / kinds / seeds over long words.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 30; trial++)
                {
                    var r = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.Ornate, null, 10, new Random(trial));

                    for (int i = 4; i < r.Length; i++)
                    {
                        bool mirror = r[i] == r[i - 4] && r[i - 1] == r[i - 3]
                            && r[i - 3] != r[i - 4] && r[i - 2] != r[i - 3]
                            && r[i] != r[i - 1];
                        // Only complete FIGURES count: the window's first note must
                        // be a contour extremum (or the walk's start) — interior
                        // windows of a longer stepwise arch are licensed.
                        bool figureStart = i - 5 < 0
                            || Math.Sign(r[i - 4] - r[i - 5]) != Math.Sign(r[i - 3] - r[i - 4]);
                        bool anchored = Mod7Test(r[i]) == 0 || Mod7Test(r[i - 2]) == 0;
                        Assert.False(mirror && figureStart && !anchored,
                            $"Mode {mode} {kind} trial {trial}: [{string.Join(",", r)}] completes an unanchored mirror at {i}.");
                    }
                }
            }
        }
    }

    [Fact]
    public void Generate_StackedThirds_OnlyOnTheModalTriad()
    {
        // LEAP-CONSEC-04 triad confinement: two same-direction thirds may only
        // arpeggiate the modal triad (final/mediant/tenor, any octave — the
        // authentic intonation). Dial the conjunct-dominance budget OFF so adjacent
        // thirds are reachable at all: this rule is what holds at loose dials,
        // where the windowed budget no longer masks it.
        double prior = ConjunctDominanceParameters.Dial;
        try
        {
            ConjunctDominanceParameters.Dial = 0.0;
            foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
            {
                var contract = ModalContract.Get(mode);
                foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
                {
                    for (int trial = 0; trial < 30; trial++)
                    {
                        var r = StochasticWordGenerator.Generate(
                            mode, kind, TextureState.Ornate, null, 10, new Random(trial));

                        for (int i = 2; i < r.Length; i++)
                        {
                            int a = r[i - 1] - r[i - 2];
                            int b = r[i] - r[i - 1];
                            bool chain = Math.Abs(a) == 2 && Math.Abs(b) == 2
                                && Math.Sign(a) == Math.Sign(b);
                            bool onTriad = contract.IsTriadDegree(r[i - 2])
                                && contract.IsTriadDegree(r[i - 1])
                                && contract.IsTriadDegree(r[i]);
                            Assert.False(chain && !onTriad,
                                $"Mode {mode} {kind} trial {trial}: [{string.Join(",", r)}] stacks off-triad thirds at {i}.");
                        }
                    }
                }
            }
        }
        finally
        {
            ConjunctDominanceParameters.Dial = prior;
        }
    }

    [Fact]
    public void Generate_NoArticulatedFigureLoop_OnTheCollapsedStream()
    {
        // The melody-6 v2 mm. 17–18 class (A-B♭-A-A-B♭-…): a pressus between
        // rotations defeats the raw period checks, but the contour still cycles.
        // Collapse repetitions out of the walker's output and assert no immediate
        // period-2/3/4 cell repeat survives, all modes / kinds / seeds.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            int tenor = ModalContract.Get(mode).TenorDegree;
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 30; trial++)
                {
                    var r = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.Ornate, null, 12, new Random(trial));

                    var collapsed = new List<int>();
                    foreach (int d in r)
                        if (collapsed.Count == 0 || collapsed[^1] != d)
                            collapsed.Add(d);

                    foreach (int cell in new[] { 2, 3, 4 })
                        for (int i = 2 * cell - 1; i < collapsed.Count; i++)
                        {
                            bool repeat = true;
                            for (int j = 0; j < cell && repeat; j++)
                                if (collapsed[i - cell + 1 + j] != collapsed[i - 2 * cell + 1 + j])
                                    repeat = false;
                            // D279 first amendment: the collapsed period-2 wobble ban
                            // yields inside a recitation word's tenor ornament — his
                            // overruling. Period-3/4 loops stay banned.
                            bool ornamentLicensed = cell == 2
                                && kind == MelodicSegmentKind.Tenor
                                && Math.Max(collapsed[i], collapsed[i - 1]) > tenor;
                            Assert.False(repeat && !ornamentLicensed,
                                $"Mode {mode} {kind} trial {trial}: [{string.Join(",", r)}] " +
                                $"cycles a {cell}-note figure on the collapsed stream at {i}.");
                        }
                }
            }
        }
    }

    [Fact]
    public void Generate_NoCirclingOffTheRecitingTone()
    {
        // CONTOUR-CIRC-01 (ISS-050, melody-7 mm. 24–25: D-C-D-E-D): the walker
        // must never strike the same off-tenor tone three times in five notes
        // with opposite-side conjunct interjections. Sweep modes/kinds/seeds.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            var contract = ModalContract.Get(mode);
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 30; trial++)
                {
                    var r = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.Ornate, null, 10, new Random(trial));

                    Assert.False(
                        Services.Generators.GregorianChant.Grammar.MelodicGrammarAnalyzer
                            .ContainsUnlicensedCircling(r, contract),
                        $"Mode {mode} {kind} trial {trial}: [{string.Join(",", r)}] circles off the tenor.");
                }
            }
        }
    }

    [Fact]
    public void Generate_NoUnanchoredMirrorGesture_WholeWord()
    {
        // CONTOUR-SYM-02 (ISS-048 follow-up, melody-5 mm. 35–36): the walker's
        // final note may not complete a whole-word near-mirror. Sweep modes,
        // kinds, seeds, and the word lengths where the rule is live (≥ 6).
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                foreach (int length in new[] { 6, 7, 8 })
                {
                    for (int trial = 0; trial < 15; trial++)
                    {
                        var r = StochasticWordGenerator.Generate(
                            mode, kind, TextureState.Ornate, null, length, new Random(trial));

                        Assert.False(
                            Services.Generators.GregorianChant.Grammar.MelodicGrammarAnalyzer
                                .IsUnanchoredMirrorGesture(r),
                            $"Mode {mode} {kind} len {length} trial {trial}: " +
                            $"[{string.Join(",", r)}] is an unanchored mirror gesture.");
                    }
                }
            }
        }
    }

    [Fact]
    public void Generate_NoTritoneBySemitoneCount_AnyMode()
    {
        // ISS-045: tritones are measured by SEMITONE count (6), not by a named
        // degree pair — the pair table missed E–B♭ in every B♭ mode (melody-4
        // mm. 12–13: B♭4→E4). No adjacent pair in walker output may span 6
        // semitones, in any mode.
        foreach (int mode in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            var contract = ModalContract.Get(mode);
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                for (int trial = 0; trial < 30; trial++)
                {
                    var r = StochasticWordGenerator.Generate(
                        mode, kind, TextureState.Ornate, null, 10, new Random(trial));

                    for (int i = 1; i < r.Length; i++)
                    {
                        int semis = Math.Abs(
                            contract.DegreeToSemitone(r[i]) - contract.DegreeToSemitone(r[i - 1]));
                        Assert.False(semis == 6,
                            $"Mode {mode} {kind} trial {trial}: [{string.Join(",", r)}] has a tritone at {i}.");
                    }
                }
            }
        }
    }

    private static int Mod7Test(int degree)
    {
        int r = degree % 7;
        return r < 0 ? r + 7 : r;
    }

    private static ChantWordProjector CreateProjector(
        MelodicSegmentKind segmentKind,
        ImmutableArray<int> degrees) =>
        new()
        {
            SegmentKind = segmentKind,
            Texture = TextureState.SemiOrnate,
            Hint = RealizationHint.Stochastic,
            Mode = 1,
            TargetDegreeCount = degrees.Length,
            Rng = new Random(0),
            FragmentPicker = new CentoFragmentPicker(new FixedCentoFragmentSource(
                new CentoFragment(
                    1,
                    MelodicSegmentBehaviorRegistry.ForKind(segmentKind).FunctionalKind,
                    $"test_{segmentKind}",
                    segmentKind.ToString(),
                    degrees,
                    string.Empty,
                    ImmutableArray.CreateRange(Enumerable.Repeat((byte)0, degrees.Length)),
                    string.Empty,
                    default,
                    ImmutableArray.Create(
                        new Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference.StoredFlatClass[degrees.Length]))))
        };

    private static ChantSchematic CreateSchematic(
        MelodicSegmentKind segmentKind,
        MelodicClosurePolicy closurePolicy,
        ImmutableArray<int> degrees) =>
        new()
        {
            Degrees = degrees,
            AccentWeights = ImmutableArray.CreateRange(Enumerable.Repeat(0.5, degrees.Length)),
            NoteFlags = ImmutableArray.CreateRange(Enumerable.Repeat(ChantNoteFlags.None, degrees.Length)),
            Mode = 1,
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            SegmentKind = segmentKind,
            ClosurePolicy = closurePolicy,
            EstimatedChronons = ChrononTime.CHRONONS_PER_WHOLE_NOTE
        };

    private sealed class FixedCentoFragmentSource(CentoFragment fragment) : ICentoFragmentSource
    {
        public IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind)
        {
            if (fragment.Mode == mode && fragment.Kind == kind)
                yield return fragment;
        }
    }
}

