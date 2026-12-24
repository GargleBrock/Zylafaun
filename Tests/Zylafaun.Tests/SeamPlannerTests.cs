using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Texture;

namespace Zylafaun.Tests;

/// <summary>
/// C34 item 1 piece B: the seam planner (bridges, planned rests, evasion
/// draws — pure and deterministic) and the engine's realization of bridge
/// pins at injected gap columns and planned rests as removed opening slots.
/// A null seam plan is byte-identical (the whole standing suite pins that).
/// </summary>
public class SeamPlannerTests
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

    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) TwoPhrases()
    {
        int[] shape = { 62, 64, 62, 60, 62, 64, 65, 64, 62 };
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < shape.Length; i++)
            cf.Add(new VoiceEvent(i * 480L, 480L, shape[i]));
        long second = 9 * 480L + W;
        for (int i = 0; i < shape.Length; i++)
            cf.Add(new VoiceEvent(second + i * 480L, 480L, shape[i]));
        var phrases = new List<(ulong, ulong)>
        {
            (0UL, (ulong)(9 * 480L)),
            ((ulong)second, (ulong)(second + 9 * 480L)),
        };
        return (cf, phrases);
    }

    // ── The planner ──────────────────────────────────────────────────────────

    [Fact]
    public void SameInputs_SamePlan_AndOnePlanPerBoundary()
    {
        var (cf, phrases) = TwoPhrases();
        var slots = new List<FreeVoiceSlotSpec> { FloridAbove(), FloridBelow() };
        var cadences = CadencePlanner.Plan(cf, phrases, slots, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 5);
        var imitation = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 5);

        var a = SeamPlanner.Plan(cf, phrases, slots, cadences, imitation,
            SeamPlannerOptions.PracticeDefault, seed: 5);
        var b = SeamPlanner.Plan(cf, phrases, slots, cadences, imitation,
            SeamPlannerOptions.PracticeDefault, seed: 5);

        Assert.Equal(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal(a[i].Boundary, b[i].Boundary);
            Assert.Equal(a[i].Bridges, b[i].Bridges);
            Assert.Equal(a[i].RestingSlots, b[i].RestingSlots);
            Assert.Equal(a[i].Evasion, b[i].Evasion);
        }
        Assert.Single(a); // two phrases → one boundary
        Assert.Equal(0, a[0].Boundary);
    }

    [Fact]
    public void RestsNeverTakeTheNextPointsFirstEntrant_AndStayOutOfTheCadenceZone()
    {
        var (cf, phrases) = TwoPhrases();
        var slots = new List<FreeVoiceSlotSpec> { FloridAbove(), FloridBelow() };
        var cadences = CadencePlanner.Plan(cf, phrases, slots, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 5);
        var imitation = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 5);
        var leaderOf = imitation.ToDictionary(
            p => p.Phrase,
            p => p.Entries.OrderBy(e => e.EntryGivenIndex).First().Slot);

        // Force resting on every seam so the exclusion is actually exercised.
        var options = SeamPlannerOptions.PracticeDefault with { RestRate = 1.0 };
        foreach (long seed in new[] { 1L, 2L, 3L, 4L, 5L, 6L, 7L })
        {
            var plans = SeamPlanner.Plan(cf, phrases, slots, cadences, imitation,
                options, seed);
            foreach (var seam in plans)
            {
                foreach (int rester in seam.RestingSlots)
                {
                    if (leaderOf.TryGetValue(seam.Boundary + 1, out int lead))
                        Assert.NotEqual(lead, rester);
                    Assert.DoesNotContain(seam.Bridges, br => br.Slot == rester);
                }
                // The rest region: from the next phrase's first given note,
                // ending before its cadence zone.
                Assert.Equal(9, seam.RestFromGivenIndex);
                Assert.InRange(seam.RestEntryGivenIndex, 10, 15);
            }
        }
    }

    [Fact]
    public void Bridges_CarryOnlyPlannedCloses()
    {
        var (cf, phrases) = TwoPhrases();
        var slots = new List<FreeVoiceSlotSpec> { FloridAbove(), FloridBelow() };
        var cadences = CadencePlanner.Plan(cf, phrases, slots, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 5);

        var plans = SeamPlanner.Plan(cf, phrases, slots, cadences, null,
            SeamPlannerOptions.PracticeDefault, seed: 5);

        var closes = cadences.Single(e => e.Phrase == 0).Voices
            .Where(v => v.Pins.Count > 0)
            .ToDictionary(v => v.Slot, v => v.Pins[^1].Pitch);
        foreach (var bridge in plans.Single().Bridges)
        {
            Assert.True(closes.ContainsKey(bridge.Slot));
            Assert.Equal(closes[bridge.Slot], bridge.Pitch);
        }
    }

    [Fact]
    public void C107_EveryClosingVoiceBridges_SaveTheResterAndThePreStater()
    {
        // MaxBridges is "all" by default: every voice with a planned close
        // consonant with the next phrase's head carries it across, save the
        // planned rester; and the next point's Form B leader never does — its
        // breath tones fill the gap (a bridge there wrote the old close over
        // its first pre-statement tone).
        var (cf, phrases) = TwoPhrases();
        var slots = new List<FreeVoiceSlotSpec> { FloridAbove(), FloridBelow() };
        int nextHead = cf[9].Pitch;
        for (long seed = 0; seed < 40; seed++)
        {
            var cadences = CadencePlanner.Plan(cf, phrases, slots, DDorian(),
                CadencePlannerOptions.PracticeDefault, seed);
            var closes = cadences.Single(e => e.Phrase == 0).Voices
                .Where(v => v.Pins.Count > 0)
                .ToDictionary(v => v.Slot, v => v.Pins[^1].Pitch);

            var plain = SeamPlanner.Plan(cf, phrases, slots, cadences, null,
                SeamPlannerOptions.PracticeDefault, seed).Single();
            var expected = closes
                .Where(c => !plain.RestingSlots.Contains(c.Key))
                .Where(c => Math.Abs(c.Value - nextHead) % 12 is 0 or 3 or 4 or 7 or 8 or 9)
                .Select(c => c.Key).OrderBy(s => s).ToList();
            Assert.Equal(expected, plain.Bridges.Select(b => b.Slot).OrderBy(s => s).ToList());

            var imitation = new List<ImitationPlanEntry>
            {
                new(Phrase: 1, FirstGivenIndex: 9, Entries: new[]
                {
                    new ImitationEntry(Slot: 0, PreStatement: true,
                        BreathTones: new[] { new BreathTone(cf[9].StartChronons - W, W, 74, IsStrong: true) },
                        EntryGivenIndex: 9,
                        Shapes: Array.Empty<PlannedShape>(),
                        Pins: Array.Empty<PlannedPitch>()),
                }),
            };
            var withLeader = SeamPlanner.Plan(cf, phrases, slots, cadences, imitation,
                SeamPlannerOptions.PracticeDefault, seed).Single();
            Assert.DoesNotContain(withLeader.Bridges, b => b.Slot == 0);
        }
    }

    // ── Evasion realization (piece C) ────────────────────────────────────────

    private static CadencePlanEntry HandPlan() => new(
        Phrase: 0, Grade: CadenceGrade.Full, ClosingTone: 62, Voices: new[]
        {
            new CadenceVoicePlan(Slot: 0, CadenceRole.Cantizans, CadenceDevice.Suspension,
                Array.Empty<PlannedShape>(),
                new[]
                {
                    new PlannedPitch(5, 1, 62),
                    new PlannedPitch(6, 0, 60),
                    new PlannedPitch(7, 0, 62),
                }),
            new CadenceVoicePlan(Slot: 1, CadenceRole.Basizans, CadenceDevice.None,
                Array.Empty<PlannedShape>(),
                new[]
                {
                    new PlannedPitch(6, -1, 57),
                    new PlannedPitch(7, 0, 50),
                }),
        });

    private static IReadOnlyList<SeamPlanEntry> EvasionSeam(int slot, EvasionKind kind) =>
        new[]
        {
            new SeamPlanEntry(Boundary: 0,
                Bridges: Array.Empty<SeamBridge>(),
                RestingSlots: Array.Empty<int>(),
                RestFromGivenIndex: 0, RestEntryGivenIndex: 0,
                GapStartChronons: 0, GapEndChronons: 0,
                Evasion: new CadenceEvasion(slot, kind)),
        };

    [Fact]
    public void Deflected_DropsTheCantizansClose_TwoDegreesToTheSixth()
    {
        var evaded = CadencePlanner.ApplyEvasions(
            new[] { HandPlan() }, EvasionSeam(0, EvasionKind.Deflected), DDorian());

        var cantizans = evaded.Single().Voices.Single(v => v.Role == CadenceRole.Cantizans);
        // D(62) falls two white-key degrees: C(60), then B(59) — the 7→6
        // escape, no longer the close's pitch class.
        Assert.Equal(59, cantizans.Pins[^1].Pitch);
        Assert.Equal(62, cantizans.Pins[0].Pitch); // preparation untouched
        Assert.Equal(60, cantizans.Pins[1].Pitch); // resolution untouched
        // The other voice is untouched.
        var basizans = evaded.Single().Voices.Single(v => v.Role == CadenceRole.Basizans);
        Assert.Equal(new[] { 57, 50 }, basizans.Pins.Select(p => p.Pitch));
    }

    [Fact]
    public void StepsUp_EntersTheCloseByRisingStep()
    {
        var evaded = CadencePlanner.ApplyEvasions(
            new[] { HandPlan() }, EvasionSeam(1, EvasionKind.StepsUp), DDorian());

        var basizans = evaded.Single().Voices.Single(v => v.Role == CadenceRole.Basizans);
        // The approach moves to the white-key degree below D(50): C(48).
        Assert.Equal(48, basizans.Pins[^2].Pitch);
        Assert.Equal(50, basizans.Pins[^1].Pitch); // the close stands
    }

    [Fact]
    public void Restruck_TheApproachTakesTheClosesOwnPitch()
    {
        var evaded = CadencePlanner.ApplyEvasions(
            new[] { HandPlan() }, EvasionSeam(1, EvasionKind.Restruck), DDorian());

        var basizans = evaded.Single().Voices.Single(v => v.Role == CadenceRole.Basizans);
        Assert.Equal(50, basizans.Pins[^2].Pitch);
        Assert.Equal(50, basizans.Pins[^1].Pitch);
    }

    [Fact]
    public void RestsAtResolution_RemovesTheClosePin_KeepsTheApproach()
    {
        var evaded = CadencePlanner.ApplyEvasions(
            new[] { HandPlan() }, EvasionSeam(1, EvasionKind.RestsAtResolution), DDorian());

        var basizans = evaded.Single().Voices.Single(v => v.Role == CadenceRole.Basizans);
        var pin = Assert.Single(basizans.Pins);
        Assert.Equal(57, pin.Pitch);
    }

    [Fact]
    public void TheDraw_NamesTheRoleTheKindBelongsTo()
    {
        // Rate 1.0: every interior boundary draws an evasion whose slot is
        // the role its kind names — cantizans for Deflected, basizans for
        // the rest — resolved from the plan, never fabricated.
        var (cf, phrases) = TwoPhrases();
        var slots = new List<FreeVoiceSlotSpec> { FloridAbove(), FloridBelow() };
        var cadences = CadencePlanner.Plan(cf, phrases, slots, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 5);
        var roles = cadences.Single(e => e.Phrase == 0).Voices
            .ToDictionary(v => v.Role, v => v.Slot);
        var options = SeamPlannerOptions.PracticeDefault with { Cadence = new CadenceProfile(EvasionRate: 1.0) };

        foreach (long seed in new[] { 1L, 2L, 3L, 4L, 5L })
        {
            var plans = SeamPlanner.Plan(cf, phrases, slots, cadences, null,
                options, seed);
            var evasion = plans.Single().Evasion;
            if (evasion is null) continue; // the named role absent from the plan
            var expectedRole = evasion.Kind == EvasionKind.Deflected
                ? CadenceRole.Cantizans
                : CadenceRole.Basizans;
            Assert.True(roles.ContainsKey(expectedRole));
            Assert.Equal(roles[expectedRole], evasion.Slot);
        }
    }

    /// <summary>Ruling C202: the ways a cadence is evaded are drawn at the style's weights.</summary>
    [Theory]
    [InlineData(1, 0, 0, 0, EvasionKind.Deflected)]
    [InlineData(0, 1, 0, 0, EvasionKind.RestsAtResolution)]
    [InlineData(0, 0, 1, 0, EvasionKind.StepsUp)]
    [InlineData(0, 0, 0, 1, EvasionKind.Restruck)]
    public void TheKindOfEvasionIsTheOneTheStyleWeighs(int rising, int resting, int steppingUp, int strikingAgain, EvasionKind kind)
    {
        var (cf, phrases) = TwoPhrases();
        var slots = new List<FreeVoiceSlotSpec> { FloridAbove(), FloridBelow() };
        // A full close is never evaded (C139), so the close of the example is a weakened one.
        var cadences = new[] { HandPlan() with { Grade = CadenceGrade.Weakened } };
        var options = SeamPlannerOptions.Of(null, new CadenceProfile(EvasionRate: 1.0, EvadedByTheRisingVoiceWeight: rising,
            EvadedByTheLowerVoiceRestingWeight: resting, EvadedByTheLowerVoiceSteppingUpWeight: steppingUp, EvadedByStrikingAgainWeight: strikingAgain));
        for (long seed = 1; seed <= 10; seed++)
            Assert.Equal(kind, SeamPlanner.Plan(cf, phrases, slots, cadences, null, options, seed).Single().Evasion?.Kind);
    }

    // ── The engine's realization ─────────────────────────────────────────────

    private static JointVoiceSearchSuccess Solve(
        IReadOnlyList<VoiceEvent> cf, IReadOnlyList<(ulong, ulong)> phrases,
        IReadOnlyList<SeamPlanEntry>? seams, params FreeVoiceSlotSpec[] slots)
        => Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(new JointVoiceSearchRequest(
                new List<FixedVoiceSpec> { new("Cantus", cf, JudgePairwise: true) },
                slots.ToList(), phrases,
                DDorian(), RuleWeights.None, Seed: 12345,
                SeamPlans: seams)));

    [Fact]
    public void ABridgePin_SoundsInTheGap()
    {
        // Today the gap is total silence; a planned bridge pins the voice's
        // close across it. Pitch 74 is the C20 suite's known-good gap tone
        // for the above window.
        var (cf, phrases) = TwoPhrases();
        long gapStart = 9 * 480L;
        var seams = new List<SeamPlanEntry>
        {
            new(Boundary: 0,
                Bridges: new[] { new SeamBridge(Slot: 0, Pitch: 74) },
                RestingSlots: Array.Empty<int>(),
                RestFromGivenIndex: 9, RestEntryGivenIndex: 9,
                GapStartChronons: 9 * 480L, GapEndChronons: 9 * 480L + W,
                Evasion: null),
        };

        var success = Solve(cf, phrases, seams, FloridAbove(), FloridBelow());

        var above = success.Voices.Single(v => v.Slot.Above).Events;
        var bridge = above.Single(e => e.StartChronons == gapStart);
        Assert.Equal(74, bridge.Pitch);
        // The whole gap sounds. The tone may legitimately run PAST the
        // barline to the voice's own next attack — a hold across the seam,
        // resolving inside the phrase (the sustained-tone grammar judges
        // it) — so the contract is coverage, not exact length.
        Assert.True(bridge.LengthChronons >= W,
            $"bridge covers {bridge.LengthChronons} of the {W}-chronon gap");
        Assert.True(bridge.LengthChronons <= W + 480,
            "bridge overruns the next phrase's first given note");

        // WITHOUT the plan, the gap is silent — the defect this fixes.
        var bare = Solve(cf, phrases, null, FloridAbove(), FloridBelow());
        Assert.DoesNotContain(
            bare.Voices.Single(v => v.Slot.Above).Events,
            e => e.StartChronons >= gapStart && e.StartChronons < gapStart + W);
    }

    [Fact]
    public void APlannedRest_SilencesTheVoiceIntoTheNextPhrase()
    {
        var (cf, phrases) = TwoPhrases();
        var seams = new List<SeamPlanEntry>
        {
            new(Boundary: 0,
                Bridges: Array.Empty<SeamBridge>(),
                RestingSlots: new[] { 1 },
                RestFromGivenIndex: 9, RestEntryGivenIndex: 12,
                GapStartChronons: 9 * 480L, GapEndChronons: 9 * 480L + W,
                Evasion: null),
        };

        var success = Solve(cf, phrases, seams, FloridAbove(), FloridBelow());

        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        // Planned silence from the next phrase's start to the re-entry given.
        Assert.DoesNotContain(below, e =>
            e.StartChronons >= cf[9].StartChronons
            && e.StartChronons < cf[12].StartChronons);
        // And the voice does come back.
        Assert.Contains(below, e => e.StartChronons >= cf[12].StartChronons);
    }

    // ── Ruling C177 third amendment (2026-12-10): a rest that ends at a bar's middle ──

    /// <summary>Sixteen given notes of a whole bar each, in two phrases of eight that abut.</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) TwoPhrasesOfWholeBars()
    {
        int[] shape = { 62, 64, 65, 64, 62, 60, 64, 62 };
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < 16; i++)
            cf.Add(new VoiceEvent(i * W, W, shape[i % 8]));
        var phrases = new List<(ulong, ulong)> { (0UL, (ulong)(8 * W)), ((ulong)(8 * W), (ulong)(16 * W)) };
        return (cf, phrases);
    }

    [Fact]
    public void ARestIsMarkedToEndAtABarsMiddle_AtTheShareGiven_AndNeverWhileItIsZero()
    {
        var (cf, phrases) = TwoPhrasesOfWholeBars();
        var slots = new List<FreeVoiceSlotSpec> { FloridAbove(), FloridBelow() };
        var resting = SeamPlannerOptions.PracticeDefault with { RestRate = 1.0 };
        int marked = 0;
        for (long seed = 1; seed <= 200; seed++)
        {
            var asShipped = SeamPlanner.Plan(cf, phrases, slots, null, null, resting, seed).Single();
            Assert.Single(asShipped.RestingSlots);
            Assert.False(asShipped.RestEndsAtBarMiddle);
            var always = SeamPlanner.Plan(cf, phrases, slots, null, null,
                resting with { RestEndsAtBarMiddleShare = 1 }, seed).Single();
            Assert.True(always.RestEndsAtBarMiddle);
            // The rest itself is drawn as before.
            Assert.Equal(asShipped.RestingSlots, always.RestingSlots);
            Assert.Equal(asShipped.RestEntryGivenIndex, always.RestEntryGivenIndex);
            if (SeamPlanner.Plan(cf, phrases, slots, null, null,
                    resting with { RestEndsAtBarMiddleShare = 0.5 }, seed).Single().RestEndsAtBarMiddle)
                marked++;
        }
        Assert.InRange(marked, 70, 130);
    }

    [Fact]
    public void ARestOverGivenNotesThatAreNotWholeBars_IsNotMarked()
    {
        var (cf, phrases) = TwoPhrases();
        var slots = new List<FreeVoiceSlotSpec> { FloridAbove(), FloridBelow() };
        var seam = SeamPlanner.Plan(cf, phrases, slots, null, null,
            SeamPlannerOptions.PracticeDefault with { RestRate = 1.0, RestEndsAtBarMiddleShare = 1 }, seed: 5).Single();
        Assert.Single(seam.RestingSlots);
        Assert.False(seam.RestEndsAtBarMiddle);
    }

    [Fact]
    public void ARestMarkedToEndAtABarsMiddle_IsAMinimShorter_AndTheVoiceEntersAtThatBarsMiddle()
    {
        var (cf, phrases) = TwoPhrasesOfWholeBars();
        SeamPlanEntry Seam(bool atMiddle) => new(Boundary: 0,
            Bridges: Array.Empty<SeamBridge>(),
            RestingSlots: new[] { 1 },
            RestFromGivenIndex: 8, RestEntryGivenIndex: 11,
            GapStartChronons: 8 * W, GapEndChronons: 8 * W,
            Evasion: null, RestEndsAtBarMiddle: atMiddle);

        var whole = Solve(cf, phrases, new[] { Seam(false) }, FloridAbove(), FloridBelow())
            .Voices.Single(v => !v.Slot.Above).Events;
        Assert.DoesNotContain(whole, e => e.StartChronons >= cf[8].StartChronons && e.StartChronons < cf[11].StartChronons);

        var shorter = Solve(cf, phrases, new[] { Seam(true) }, FloridAbove(), FloridBelow())
            .Voices.Single(v => !v.Slot.Above).Events;
        long middle = cf[10].StartChronons + W / 2;
        // Silent from the next phrase's start to the middle of the rest's last bar.
        Assert.DoesNotContain(shorter, e => e.StartChronons >= cf[8].StartChronons && e.StartChronons < middle);
        // The voice's note before the rest ends where the rest begins.
        Assert.DoesNotContain(shorter, e => e.StartChronons < cf[8].StartChronons
            && e.StartChronons + e.LengthChronons > cf[8].StartChronons);
        // It enters at that bar's middle.
        Assert.Contains(shorter, e => e.StartChronons == middle);
    }
}
