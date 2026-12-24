using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Form;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C200, first amendment (2026-12-23), from Pfisterer's study of Lassus: the degrees his
/// cadences stand on, mode by mode; the inner voice that steps down onto the goal under the
/// suspension; and the supplementum, the extension after the last cadence.
/// </summary>
public class LassusCadenceTests
{
    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly int[] White = { 0, 2, 4, 5, 7, 9, 11 };

    // ── The degrees by mode ───────────────────────────────────────────────────

    [Fact]
    public void EveryModeHasATableOfLassuss_AndPalestrinasStandAsTheyWere()
    {
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
        {
            var his = CadenceDegreeDraw.DegreesFor(mode, StyleLibrary.Lassus);
            Assert.Same(CadenceDegreeDraw.LassusDegrees[mode], his);
            Assert.Equal(7, his.Length);
            Assert.InRange(his.Sum(), 97, 103);   // percent, rounded in print
        }
        // On E he closes on the final once in nine and hardly ever on the fifth.
        Assert.Equal((11.0, 33.0, 1.0), (CadenceDegreeDraw.DegreesFor("Phrygian", StyleLibrary.Lassus)[0],
            CadenceDegreeDraw.DegreesFor("Phrygian", StyleLibrary.Lassus)[3], CadenceDegreeDraw.DegreesFor("Phrygian", StyleLibrary.Lassus)[4]));
        Assert.Same(CadenceDegreeDraw.Lassus, CadenceDegreeDraw.DegreesFor("a mode without a table", StyleLibrary.Lassus));
        Assert.Same(CadenceDegreeDraw.Dorian, CadenceDegreeDraw.DegreesFor("Dorian"));
        Assert.Same(CadenceDegreeDraw.Phrygian, CadenceDegreeDraw.DegreesFor("Hypophrygian"));
    }

    // ── The inner voice steps down ────────────────────────────────────────────

    private static FreeVoiceSlotSpec Voice(string name, bool above, int stack, int low, int high) =>
        new(name, above, stack, new Ambitus(low, high), SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static readonly FreeVoiceSlotSpec[] FourVoices =
    {
        Voice("Soprano", true, 2, 66, 80), Voice("Alto", true, 1, 58, 72),
        Voice("Tenor", true, 0, 53, 69), Voice("Bass", false, 1, 43, 60),
    };

    /// <summary>Two phrases of four bars, both closing on D; between them the lowest voice falls
    /// from A to D.</summary>
    private static IReadOnlyList<CadencePlanEntry> Plan(double share, long seed = 1, FreeVoiceSlotSpec[]? voices = null, CadenceProfile? style = null)
    {
        var line = new List<VoiceEvent>();
        var phrases = new List<(ulong, ulong)>();
        for (int p = 0; p < 2; p++)
        {
            long at = p * 4 * W;
            foreach (var (bar, pitch) in new[] { (0, 62), (1, 62), (2, 46), (3, 62) }) line.Add(new(at + bar * W, W, pitch));
            phrases.Add(((ulong)at, (ulong)(at + 4 * W)));
        }
        return CadencePlanner.Plan(line, phrases, voices ?? FourVoices,
            new ModeContext(62, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true),
            CadencePlannerOptions.PracticeDefault, seed: seed, cantusSounds: false,
            experiments: new CadenceExperiments(InnerVoiceStepsDownUnderTheSuspensionShare: share), style: style);
    }

    private static string Text(IEnumerable<CadencePlanEntry> plans) => string.Join(" | ", plans.Select(c => $"{c.Phrase} {c.Grade} "
        + string.Join("; ", c.Voices.Select(v => $"{v.Slot} {v.Role} {v.Device} {string.Join(",", v.Pins)} / {string.Join(",", v.Shapes)}"))));

    [Fact]
    public void TheTenorStrikesTheToneAboveTheGoalWithTheDissonance_HoldsItForTheBar_AndStepsDown()
    {
        var plans = Plan(1);
        var inside = plans.Single(c => c.Phrase == 0);
        var tenor = inside.Voices.Single(v => v.Slot == 2);
        Assert.Equal(CadenceRole.StepClose, tenor.Role);
        Assert.True(tenor.Yielding);
        Assert.Contains(new PlannedPitch(2, 0, 64), tenor.Pins);                      // E
        Assert.Contains(new PlannedPitch(3, 0, 62, ClosingTone: true), tenor.Pins);   // D
        Assert.Contains(new PlannedShape(2, GivenNoteRhythm.SingleNote), tenor.Shapes);
        // The soprano holds the D over it and the lowest voice leaps, as before.
        Assert.Equal(CadenceDevice.Suspension, inside.Voices.Single(v => v.Slot == 0).Device);
        Assert.Equal(CadenceRole.Basizans, inside.Voices.Single(v => v.Slot == 3).Role);
        // Never at the piece's last cadence.
        Assert.DoesNotContain(plans.Single(c => c.Phrase == 1).Voices, v => v.Role == CadenceRole.StepClose);
    }

    [Fact]
    public void AtHalfOfThem_TheStepComesDownFromTheFourthAboveTheGoal()
    {
        int from = 0, thirds = 0;
        for (long seed = 1; seed <= 200; seed++)
        {
            var inside = Plan(1, seed).Single(c => c.Phrase == 0);
            var tenor = inside.Voices.Single(v => v.Slot == 2);
            if (tenor.Pins.Count == 4)
            {
                from++;
                Assert.Equal(new[] { 67, 65, 64, 62 }, tenor.Pins.Select(p => p.Pitch));   // G F E D
            }
            // The alto never doubles the goal; at four of five it takes the third.
            var alto = inside.Voices.Single(v => v.Slot == 1).Pins.Single(p => p.ClosingTone).Pitch;
            Assert.NotEqual(2, alto % 12);
            if (alto % 12 == 5) thirds++;
        }
        Assert.InRange(from, 70, 130);
        Assert.InRange(thirds, 150, 195);
    }

    /// <summary>Ruling C202: the shares of the step's own form are values of the style.</summary>
    [Fact]
    public void TheStepsDescentAndTheThirdBesideIt_ComeAtTheStylesShares()
    {
        for (long seed = 1; seed <= 40; seed++)
        {
            var always = Plan(1, seed, style: new CadenceProfile(InnerStepComesDownFromTheFourthShare: 1, ThirdBesideTheInnerStepShare: 1)).Single(c => c.Phrase == 0);
            Assert.Equal(4, always.Voices.Single(v => v.Slot == 2).Pins.Count);
            Assert.Equal(5, always.Voices.Single(v => v.Slot == 1).Pins.Single(p => p.ClosingTone).Pitch % 12);
            var never = Plan(1, seed, style: new CadenceProfile(InnerStepComesDownFromTheFourthShare: 0)).Single(c => c.Phrase == 0);
            Assert.Equal(2, never.Voices.Single(v => v.Slot == 2).Pins.Count);
        }
    }

    /// <summary>Ruling C202: where the tenor cannot take the step, the alto takes it at the style's share.</summary>
    [Fact]
    public void AHigherVoiceTakesTheStep_AtTheStylesShare()
    {
        var voices = FourVoices.ToArray();
        voices[2] = Voice("Tenor", true, 0, 63, 66);   // holds no D the step can come down to
        bool AltoSteps(double share, long seed) => Plan(1, seed, voices, new CadenceProfile(HigherInnerVoiceStepsDownShare: share))
            .Single(c => c.Phrase == 0).Voices.Any(v => v.Slot == 1 && v.Role == CadenceRole.StepClose);
        for (long seed = 1; seed <= 40; seed++)
        {
            Assert.True(AltoSteps(1, seed));
            Assert.False(AltoSteps(0, seed));
        }
    }

    /// <summary>Ruling C202: the tone an inner voice closes on is drawn at the style's weights.</summary>
    [Theory]
    [InlineData(1, 0, 0, 2)]
    [InlineData(0, 1, 0, 9)]
    [InlineData(0, 0, 1, 5)]
    public void AnInnerVoiceClosesOnTheToneTheStyleWeighs(double goal, double fifth, double third, int pitchClass)
    {
        var style = new CadenceProfile(InnerVoiceClosesOnTheGoalWeight: goal, InnerVoiceClosesOnTheFifthWeight: fifth, InnerVoiceClosesOnTheThirdWeight: third);
        for (long seed = 1; seed <= 20; seed++)
        {
            var closes = Plan(0, seed, style: style).Single(c => c.Phrase == 0).Voices.Where(v => v.Slot is 1 or 2)
                .SelectMany(v => v.Pins).Where(p => p.ClosingTone).Select(p => p.Pitch % 12).ToList();
            Assert.Contains(pitchClass, closes);
        }
    }

    [Fact]
    public void WhereTheTenorsRangeHoldsTheGoalOnlyOnTheLowestVoicesNote_TheyMeetInAUnison_TheLowestVoiceRisingAFourth()
    {
        var voices = FourVoices.ToArray();
        voices[2] = Voice("Tenor", true, 0, 48, 61);   // holds D only an octave lower, the lowest voice's own
        var inside = Plan(1, voices: voices).Single(c => c.Phrase == 0);
        var tenor = inside.Voices.Single(v => v.Slot == 2);
        var bass = inside.Voices.Single(v => v.Slot == 3);
        Assert.Equal(50, tenor.Pins.Single(p => p.ClosingTone).Pitch);
        Assert.Equal(50, bass.Pins.Single(p => p.ClosingTone).Pitch);
        Assert.Equal(45, bass.Pins.Single(p => !p.ClosingTone).Pitch);   // A, under the tenor's E
    }

    [Fact]
    public void AtZeroNothingChanges_AndAtAShareItIsDrawnByThePlace()
    {
        Assert.Equal(Text(Plan(0)), Text(Plan(0, voices: FourVoices.ToArray())));
        Assert.DoesNotContain(Plan(0).SelectMany(c => c.Voices), v => v.Role == CadenceRole.StepClose);
        int stepping = Enumerable.Range(1, 200).Count(seed => Plan(0.5, seed)[0].Voices.Any(v => v.Role == CadenceRole.StepClose));
        Assert.InRange(stepping, 70, 130);
        Assert.Equal(0.0, new CadenceProfile().InnerVoiceStepsDownUnderTheSuspensionShare);
        Assert.Equal(0.4, (new CadenceProfile() with { InnerVoiceStepsDownUnderTheSuspensionShare = 0.4 })
            .ExperimentSwitches().InnerVoiceStepsDownUnderTheSuspensionShare);
    }

    // ── The supplementum ──────────────────────────────────────────────────────

    private static readonly (int, int)[] Ranges = { (60, 79), (55, 74), (48, 69), (41, 62) };

    /// <summary>Voices that end together on one chord a semibreve long, after a semibreve before it.</summary>
    private static List<IReadOnlyList<VoiceEvent>> Ending(params int[] chord)
        => chord.Select(p => (IReadOnlyList<VoiceEvent>)new List<VoiceEvent> { new(0, W, p + 2), new(W, W, p) }).ToList();

    private static List<int[]> Chords(Supplementum.Written written)
    {
        var chords = new List<int[]>();
        for (long at = W; at < written.End; at += W / 2)
        {
            var chord = written.Voices.Select(v => v.Single(e => e.StartChronons <= at && e.StartChronons + e.LengthChronons > at).Pitch).ToArray();
            if (chords.Count == 0 || !chords[^1].SequenceEqual(chord)) chords.Add(chord);
        }
        return chords;
    }

    [Theory]
    [InlineData(74, 69, 62, 50)]    // D, its fifth, D, D: no third
    [InlineData(74, 66, 62, 50)]    // with the sharpened third
    [InlineData(74, 69, 65, 50)]    // with the natural third
    [InlineData(76, 71, 64, 52)]    // on E
    [InlineData(77, 69, 60, 53)]    // on F, whose fourth is B flat
    [InlineData(72, 67, 64, 48)]    // on C
    public void OneVoiceKeepsTheFinal_EverySonorityHoldsIt_AndTheLowestVoiceComesFromTheFourthDegree(params int[] chord)
    {
        int final = chord[^1] % 12;
        var forms = new HashSet<string>();
        for (long seed = 1; seed <= 60; seed++)
        {
            var before = Ending(chord);
            var written = Supplementum.Write(before, Ranges, White, W, seed);
            Assert.NotNull(written);
            forms.Add(written!.Degrees);
            Assert.InRange(written.End / W, 5, 7);          // two bars before, one to three added, the last chord two
            // The voice that keeps the final has one note from the arrival to the end.
            Assert.Equal((chord[written.Holder], W, written.End - W),
                (written.Voices[written.Holder][^1].Pitch, written.Voices[written.Holder][^1].StartChronons, written.Voices[written.Holder][^1].LengthChronons));
            Assert.Equal(final, chord[written.Holder] % 12);
            var chords = Chords(written);
            foreach (var c in chords.Skip(1))
            {
                Assert.Contains(final, c.Select(p => p % 12));
                Assert.Equal(3, c.Select(p => p % 12).Distinct().Count());          // a complete triad
                Assert.Equal(c.Min(), c[^1]);                                       // the lowest voice stays lowest
                for (int i = 1; i < c.Length; i++) Assert.True(c[i - 1] >= c[i]);   // no voices cross
                for (int v = 0; v < c.Length; v++) Assert.InRange(c[v], Ranges[v].Item1, Ranges[v].Item2);
            }
            // The last chord is the final's with the major third, from the fourth degree's.
            Assert.Equal(new[] { 0, 4, 7 }, chords[^1].Select(p => (p - final + 120) % 12).Distinct().OrderBy(x => x));
            Assert.Contains(chords[^1][^1] - chords[^2][^1], new[] { 7, -5 });
            for (int k = 1; k < chords.Count; k++)
                for (int i = 0; i < 4; i++)
                {
                    Assert.NotEqual(6, Math.Abs(chords[k][i] - chords[k - 1][i]));
                    for (int j = i + 1; j < 4; j++)
                    {
                        bool bothMove = chords[k][i] != chords[k - 1][i] && chords[k][j] != chords[k - 1][j];
                        int was = (chords[k - 1][i] - chords[k - 1][j]) % 12, now = (chords[k][i] - chords[k][j]) % 12;
                        Assert.False(bothMove && was == now && (now == 0 || now == 7), $"parallels {string.Join(",", chords[k - 1])} {string.Join(",", chords[k])}");
                    }
                }
            // What stood before the arrival stands as it was.
            Assert.All(written.Voices.Zip(before), p => Assert.Equal(p.Second[0], p.First[0]));
        }
        Assert.True(forms.Count >= 3, string.Join("; ", forms));
    }

    [Fact]
    public void TheSixthIsTheLowerOneWhereTheFinalsThirdIsMinor()
    {
        // On D: the fourth degree's triad is G, B flat, D.
        for (long seed = 1; seed <= 20; seed++)
        {
            var written = Supplementum.Write(Ending(74, 66, 62, 50), Ranges, White, W, seed)!;
            var before = Chords(written)[^2];
            Assert.Equal(new[] { 2, 7, 10 }, before.Select(p => p % 12).Distinct().OrderBy(x => x));
        }
    }

    [Fact]
    public void ThreeAndFiveVoicesTakeItToo_AndWhereNoVoiceKeepsTheFinalNoneIsWritten()
    {
        Assert.NotNull(Supplementum.Write(Ending(74, 65, 50), new[] { (60, 79), (55, 74), (41, 62) }, White, W, 3));
        Assert.NotNull(Supplementum.Write(Ending(74, 69, 66, 62, 50), new[] { (60, 79), (58, 76), (55, 74), (48, 69), (41, 62) }, White, W, 3));
        Assert.Null(Supplementum.Write(Ending(74, 50), new[] { (60, 79), (41, 62) }, White, W, 3));          // two voices
        Assert.Null(Supplementum.Write(Ending(77, 69, 65, 50), Ranges, White, W, 3));                        // the final in the lowest voice only
        var silent = Ending(74, 69, 62, 50);
        silent[1] = new List<VoiceEvent> { new(0, W, 69) };                                                    // a voice silent at the end
        Assert.Null(Supplementum.Write(silent, Ranges, White, W, 3));
    }

    [Fact]
    public void ItIsDrawnAtTheStylesShare_AndTheSameSeedDrawsTheSame()
    {
        Assert.InRange(Enumerable.Range(1, 1000).Count(seed => Supplementum.DrawnFor(seed, 0.45)), 400, 500);
        Assert.DoesNotContain(Enumerable.Range(1, 100), seed => Supplementum.DrawnFor(seed, 0));
        Assert.Equal(0.0, new CadenceProfile().SupplementumShare);
        var one = Supplementum.Write(Ending(74, 69, 62, 50), Ranges, White, W, 8)!;
        var two = Supplementum.Write(Ending(74, 69, 62, 50), Ranges, White, W, 8)!;
        Assert.Equal(one.Voices.SelectMany(v => v), two.Voices.SelectMany(v => v));
    }
}
