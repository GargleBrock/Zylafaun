using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C157 (2026-11-28, ISS-264): parallel octaves, unisons and fifths. The style's
/// "Parallel fifths and octaves only as the last choice" (SonorityProfile, shipped yes
/// for the two Palestrina styles): a note that moves with another voice's note in such
/// motion stands behind every other candidate, a planned tone that would move so is
/// refused, and the cadence planner plans no tone that sings the sounding chant's own
/// motion in octaves.
/// </summary>
public class ParallelPerfectRefusalTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    private const long U = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static List<VoiceEvent> Cantus(params int[] pitches) =>
        pitches.Select((p, i) => new VoiceEvent(i * U, U, p)).ToList();

    private static FreeVoiceSlotSpec Above(int lo = 66, int hi = 80) =>
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(lo, hi));

    private static FreeVoiceSlotSpec Below(int lo = 43, int hi = 60) =>
        new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(lo, hi));

    private static FreeVoiceSlotSpec FloridAbove() =>
        Above() with
        {
            Species = SpeciesLevel.Florid,
            FloridShapeChooser = new StyleFloridShapeChooser((string?)null),
        };

    private static FreeVoiceSlotSpec FloridBelow() =>
        Below() with
        {
            Species = SpeciesLevel.Florid,
            FloridShapeChooser = new StyleFloridShapeChooser((string?)null),
        };

    private static IReadOnlyList<(ulong, ulong)> OnePhrase(int noteCount) =>
        new List<(ulong, ulong)> { (0UL, (ulong)(noteCount * U)) };

    private static readonly SonorityProfile LastChoice = new();
    private static readonly SonorityProfile PricedOnly = new(ParallelFifthsAndOctavesOnlyAsTheLastChoice: false);

    private static JointVoiceSearchRequest Request(
        IReadOnlyList<VoiceEvent> cantus, IReadOnlyList<CadencePlanEntry>? plans, SonorityProfile? sonority,
        params FreeVoiceSlotSpec[] slots)
        => new(
            new List<FixedVoiceSpec> { new("Cantus", cantus, JudgePairwise: true) },
            slots.ToList(),
            new List<(ulong, ulong)> { (0UL, (ulong)(cantus.Count * U)) },
            DDorian(), RuleWeights.None, Seed: 12345,
            CadencePlans: plans, SonorityProfile: sonority);

    /// <summary>The moments where two lines both strike a new pitch, move the same way and
    /// stand an octave, a unison or a perfect fifth apart before and after.</summary>
    private static int ParallelPerfects(IReadOnlyList<VoiceEvent> a, IReadOnlyList<VoiceEvent> b)
    {
        int count = 0;
        for (int i = 1; i < a.Count; i++)
        {
            long t = a[i].StartChronons;
            if (a[i - 1].StartChronons + a[i - 1].LengthChronons != t) continue;
            int j = -1;
            for (int k = 1; k < b.Count; k++) if (b[k].StartChronons == t) { j = k; break; }
            if (j < 1 || b[j - 1].StartChronons + b[j - 1].LengthChronons != t) continue;
            int a0 = a[i - 1].Pitch, a1 = a[i].Pitch, b0 = b[j - 1].Pitch, b1 = b[j].Pitch;
            if (a0 == a1 || b0 == b1 || Math.Sign(a1 - a0) != Math.Sign(b1 - b0)) continue;
            int before = Math.Abs(a0 - b0) % 12, after = Math.Abs(a1 - b1) % 12;
            if (before == after && before is 0 or 7) count++;
        }
        return count;
    }

    // ── The style ─────────────────────────────────────────────────────────────

    [Fact]
    public void TheTwoPalestrinaStyles_ShipTheValueOn_AndRefuseOnlyTheTwoDevices()
    {
        Assert.True(StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!.SonorityProfile!
            .ParallelFifthsAndOctavesOnlyAsTheLastChoice);
        Assert.True(StyleSettingsPresets.For(StyleSettingsPresets.RomanSchool)!.SonorityProfile!
            .ParallelFifthsAndOctavesOnlyAsTheLastChoice);
        // The list of refused devices holds devices only (ruling C115), as before.
        Assert.Equal(new[] { ModalRuleKeys.Anticipation, ModalRuleKeys.Cambiata }.OrderBy(n => n, StringComparer.Ordinal),
            StyleSettingsPresets.PalestrinaRefusedDevices.OrderBy(n => n, StringComparer.Ordinal));
    }

    // ── The search ────────────────────────────────────────────────────────────

    /// <summary>A plan that asks a voice above the chant to sing the chant's last step
    /// (E to D) with it an octave higher.</summary>
    private static List<CadencePlanEntry> OctavesWithTheChant() => new()
    {
        new(Phrase: 0, Grade: CadenceGrade.Weakened, ClosingTone: 62,
            Voices: new[]
            {
                new CadenceVoicePlan(Slot: 0, CadenceRole.Cantizans, CadenceDevice.None,
                    Shapes: Array.Empty<PlannedShape>(),
                    Pins: new[] { new PlannedPitch(6, 0, 76), new PlannedPitch(7, 0, 74) }),
            }),
    };

    [Fact]
    public void WithoutTheRefusal_APlannedToneIsTakenThoughItMovesInOctavesWithTheChant()
    {
        // How the search stood before the ruling: the rule is a price, and a planned
        // tone is its decision's only candidate, so the price decides nothing.
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(
                Request(cf, OctavesWithTheChant(), PricedOnly, Above())));

        var above = success.Voices.Single().Events;
        Assert.Equal(76, above.Single(e => e.StartChronons == 6 * U).Pitch);
        Assert.Equal(74, above.Single(e => e.StartChronons == 7 * U).Pitch);
        Assert.True(ParallelPerfects(above, cf) > 0);
    }

    [Fact]
    public void WithTheRefusal_ThePlannedOctavesAreRefused_AndThePieceIsStillWritten()
    {
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(
                Request(cf, OctavesWithTheChant(), LastChoice, Above())));

        // The planned E to D over the chant's E to D was refused as a planned tone, and
        // the plan was given up. (What the voice then sings there is its own choice: under
        // the built policy the same two notes may still be written, as the last choice.)
        Assert.True(success.Diagnostics.RefusalCounts.ContainsKey(JointVoiceSearchEngine.ParallelPerfectCadencePinRefused));
        Assert.True(success.Diagnostics.RefusalCounts.ContainsKey("cadence-plan-abandoned"));
    }

    [Fact]
    public void WithTheRefusal_TheVoicesMoveInParallelPerfectIntervalsNoMoreOftenThanWithoutIt()
    {
        // The built policy: such a note stands behind every other candidate, so it is
        // taken only where every other note was refused or led to a dead end.
        var cf = Cantus(62, 64, 65, 67, 69, 67, 65, 64, 62, 60, 62, 65, 64, 62);
        int Count(SonorityProfile? sonority)
        {
            var success = Assert.IsType<JointVoiceSearchSuccess>(
                new JointVoiceSearchEngine(CalmPolicy()).Solve(Request(cf, null, sonority, Above(), Below())));
            var above = success.Voices.Single(v => v.Slot.Above).Events;
            var below = success.Voices.Single(v => !v.Slot.Above).Events;
            return ParallelPerfects(above, cf) + ParallelPerfects(below, cf) + ParallelPerfects(above, below);
        }
        Assert.True(Count(LastChoice) <= Count(PricedOnly));
    }

    [Fact]
    public void TheBuiltPolicy_RanksSuchANoteBehindEveryOther()
    {
        Assert.Equal(JointVoiceSearchEngine.ParallelPerfectPolicy.LastInTheRanking,
            JointVoiceSearchEngine.BuiltParallelPerfectPolicy);
    }

    // ── Ruling C158: refused outright under Note by note; the two lowest voices' licence ──

    [Fact]
    public void ThePalestrinaStyle_RefusesThemOutrightUnderNoteByNote_AndLicensesTheLowestTwoFromSevenVoices()
    {
        var sonority = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!.SonorityProfile!;
        Assert.True(sonority.ParallelFifthsAndOctavesRefusedUnderNoteByNote);
        Assert.Equal(7, sonority.LowestTwoVoicesMayMoveInOctavesFromVoices);
    }

    [Fact]
    public void RefusedOutright_NoVoiceMovesInParallelPerfectIntervals()
    {
        var cf = Cantus(62, 64, 65, 67, 69, 67, 65, 64, 62, 60, 62, 65, 64, 62);
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(
                Request(cf, null, LastChoice, Above(), Below()) with { ParallelPerfectRefusedOutright = true }));
        var above = success.Voices.Single(v => v.Slot.Above).Events;
        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        Assert.Equal(0, ParallelPerfects(above, cf) + ParallelPerfects(below, cf) + ParallelPerfects(above, below));
    }

    /// <summary>A plan that asks the voice below the chant to sing the chant's last step
    /// (E to D) with it an octave lower. With the chant between the two free voices, the
    /// chant and the voice below are the piece's two lowest voices.</summary>
    private static List<CadencePlanEntry> OctavesUnderTheChant() => new()
    {
        new(Phrase: 0, Grade: CadenceGrade.Weakened, ClosingTone: 50,
            Voices: new[]
            {
                new CadenceVoicePlan(Slot: 1, CadenceRole.Basizans, CadenceDevice.None,
                    Shapes: Array.Empty<PlannedShape>(),
                    Pins: new[] { new PlannedPitch(6, 0, 52), new PlannedPitch(7, 0, 50) }),
            }),
    };

    [Fact]
    public void RefusedOutright_TheLowestTwoVoicesOctavesAreRefused_InAPieceOfFewerVoicesThanTheLicenceNames()
    {
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var outcome = new JointVoiceSearchEngine(CalmPolicy()).Solve(
            Request(cf, OctavesUnderTheChant(), LastChoice, Above(), Below())
                with { ParallelPerfectRefusedOutright = true, LowestTwoOctavesLicensedFromVoices = 7 });
        var success = Assert.IsType<JointVoiceSearchSuccess>(outcome);
        Assert.True(success.Diagnostics.RefusalCounts.ContainsKey(JointVoiceSearchEngine.ParallelPerfectCadencePinRefused));
        Assert.False(success.Diagnostics.RefusalCounts.ContainsKey("parallel-perfect-lowest-two-licensed"));
    }

    [Fact]
    public void RefusedOutright_TheLowestTwoVoicesOctavesAreLicensed_InAPieceOfAsManyVoicesAsTheLicenceNames()
    {
        // Three voices here, the licence from three: the planned octaves under the chant are
        // the two lowest voices' and are taken (as the last choice), not refused.
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(
                Request(cf, OctavesUnderTheChant(), LastChoice, Above(), Below())
                    with { ParallelPerfectRefusedOutright = true, LowestTwoOctavesLicensedFromVoices = 3 }));
        Assert.True(success.Diagnostics.RefusalCounts.ContainsKey("parallel-perfect-lowest-two-licensed"));
        Assert.False(success.Diagnostics.RefusalCounts.ContainsKey(JointVoiceSearchEngine.ParallelPerfectCadencePinRefused));
        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        Assert.Equal(52, below.Single(e => e.StartChronons == 6 * U).Pitch);
        Assert.Equal(50, below.Single(e => e.StartChronons == 7 * U).Pitch);
    }

    // ── The cadence planner ───────────────────────────────────────────────────

    [Fact]
    public void WhereTheChantRisesAToneOntoItsLastNote_NoApproachAndNoSuspensionIsPlannedAboveIt()
    {
        // The chant ends D, C, D. The leading note above it could only be C natural
        // (C sharp would stand against the chant's C), and C to D above the chant's
        // C to D is the chant's own step in octaves. Before the ruling the suspension
        // was staged there: D held over the chant's C, C, D.
        var cf = Cantus(62, 64, 65, 67, 65, 62, 60, 62);
        var plans = CadencePlanner.Plan(cf, OnePhrase(8),
            new[] { FloridAbove(), FloridBelow() }, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 1);

        var cantizans = Assert.Single(plans).Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(CadenceDevice.None, cantizans.Device);
        var pin = Assert.Single(cantizans.Pins);
        Assert.True(pin.ClosingTone);
        Assert.Equal(74, pin.Pitch);
    }

    [Fact]
    public void WhereTheChantStepsDownOntoItsLastNote_TheSuspensionIsPlannedAsBefore()
    {
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var plans = CadencePlanner.Plan(cf, OnePhrase(8),
            new[] { FloridAbove(), FloridBelow() }, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 1);

        var cantizans = Assert.Single(plans).Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(CadenceDevice.Suspension, cantizans.Device);
        Assert.Contains(new PlannedPitch(6, 0, 73), cantizans.Pins);
    }

    [Fact]
    public void WhereTheChantFallsAFifthOntoItsLastNote_TheLowestVoiceDoesNotFallTheSameFifthUnderIt()
    {
        // The chant ends on A, D. The lowest voice closes on D3; from A3 it would fall the
        // chant's fifth an octave lower. It comes from A2 instead, rising a fourth.
        var cf = Cantus(62, 64, 65, 67, 65, 67, 69, 62);
        var plans = CadencePlanner.Plan(cf, OnePhrase(8),
            new[] { FloridAbove(), FloridBelow() }, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 1);

        var bass = Assert.Single(plans).Voices.Single(v => !new[] { CadenceRole.Cantizans, CadenceRole.Altizans }.Contains(v.Role));
        Assert.Equal(50, bass.Pins.Single(p => p.ClosingTone).Pitch);
        var approach = bass.Pins.Single(p => !p.ClosingTone);
        Assert.Equal(45, approach.Pitch);
    }
}
