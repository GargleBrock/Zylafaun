using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D109 (2026-08-06), answering ISS-135(a): the stable ceiling stays a
/// REFUSAL, but where it refuses is gated by the attack's metric position. The
/// style's <see cref="SonorityProfile"/> carries one ceiling scale per metric
/// class; 1.0 is the flat ceiling exactly.
///
/// <para>The classes are the corpus's own grid read in engine units — the
/// corpus transcription's quarter is the engine's minim. Against a given note
/// divided four ways (fourth species here, so the grid is fixed and needs no
/// shape chooser) the attack ordinals fall: 0 strong minim, 1 off the grid,
/// 2 weak minim, 3 off the grid.</para>
///
/// <para>Every test drives the engine with STUB sonority policies (plain
/// delegates), so nothing here touches the harmonic analyzer's static tables.
/// The stub reports every sonority at 20.0 with the excess UNCONCENTRATED —
/// leave-one-out never rescues it — so the only thing that can admit a
/// sonority is the ceiling itself. That isolates the gate from the resolution
/// machinery entirely.</para>
/// </summary>
public class MetricCeilingGateTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static List<VoiceEvent> Cantus()
    {
        int[] pitches = { 62, 64, 65, 67, 65, 64, 62, 62 };
        return pitches.Select((p, i) => new VoiceEvent(i * 480L, 480L, p)).ToList();
    }

    private static IReadOnlyList<(ulong, ulong)> OnePhrase() =>
        new List<(ulong, ulong)> { (0UL, 8 * 480UL) };

    /// <summary>Every sonority at 20.0, the excess spread across all tones.
    /// Under the flat ceiling of 8.2 nothing can ever be placed; under a
    /// ceiling scaled past 20/8.2 = 2.44 everything can.</summary>
    private static SonorityPolicy FlatlyOverPolicy() =>
        new(Tension: _ => 20.0, TensionWithout: (_, _) => 20.0, Limit: 8.2);

    /// <summary>One above voice writing four notes to the given note, so its
    /// attacks cycle through all three metric classes.</summary>
    private static List<FreeVoiceSlotSpec> FourToOneSlot() => new()
    {
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(62, 81),
            Species: SpeciesLevel.FourToOne),
    };

    private static JointVoiceSearchRequest Request(SonorityProfile? profile) =>
        new(new List<FixedVoiceSpec> { new("Cantus", Cantus(), JudgePairwise: true) },
            FourToOneSlot(), OnePhrase(), DDorian(), RuleWeights.None,
            Seed: 12345,
            SonorityProfile: profile);

    [Fact]
    public void NoProfile_TheCeilingIsFlat_AndRefusesEveryClass()
    {
        // The pre-D109 behavior, unchanged: a style stating nothing gets the
        // flat ceiling at every metric position, so nothing over it is placed.
        var result = new JointVoiceSearchEngine(FlatlyOverPolicy()).Solve(Request(null));

        var dead = Assert.IsType<JointVoiceSearchDeadEnd>(result);
        Assert.True(dead.Diagnostics.RefusalCounts.ContainsKey("sonority-unresolvable"));
    }

    [Fact]
    public void EveryScaleAtOne_IsTheFlatCeilingExactly()
    {
        // The byte-identity guarantee the profile blocks are built on: a style
        // may carry a SonorityProfile and change nothing by it. Since C69 the
        // profile also carries the outlier refusal, so "change nothing" now
        // requires neutralizing that knob too — the stub's 20.0 stands at
        // 2.44× the 8.2 limit, past the 2.0 default.
        var flat = new SonorityProfile(
            OffGridCeilingScale: 1.0,
            StrongMinimCeilingScale: 1.0,
            WeakMinimCeilingScale: 1.0,
            OutlierTensionScale: double.PositiveInfinity);

        var withProfile = new JointVoiceSearchEngine(FlatlyOverPolicy()).Solve(Request(flat));
        var without = new JointVoiceSearchEngine(FlatlyOverPolicy()).Solve(Request(null));

        var a = Assert.IsType<JointVoiceSearchDeadEnd>(withProfile);
        var b = Assert.IsType<JointVoiceSearchDeadEnd>(without);
        Assert.Equal(b.VoiceName, a.VoiceName);
        Assert.Equal(
            b.Diagnostics.RefusalCounts.OrderBy(kv => kv.Key),
            a.Diagnostics.RefusalCounts.OrderBy(kv => kv.Key));
    }

    [Fact]
    public void RelaxingOffTheGridAlone_DoesNotRelaxTheOnGridClasses()
    {
        // The gate is per class, not a blanket raise. The off-grid scale is set
        // far past what the sonority needs; the strong and weak minim attacks —
        // ordinals 0 and 2 of every given note — still meet the flat ceiling
        // and still refuse, so the run cannot complete.
        var offGridOnly = new SonorityProfile(
            OffGridCeilingScale: 100.0,
            StrongMinimCeilingScale: 1.0,
            WeakMinimCeilingScale: 1.0,
            OutlierTensionScale: double.PositiveInfinity); // C69 neutralized: this test pins the D109 class gate alone

        var result = new JointVoiceSearchEngine(FlatlyOverPolicy()).Solve(Request(offGridOnly));

        var dead = Assert.IsType<JointVoiceSearchDeadEnd>(result);
        Assert.True(dead.Diagnostics.RefusalCounts.ContainsKey("sonority-unresolvable"));
    }

    [Fact]
    public void OutlierTension_IsRefusedOutright_WithNoDoor()
    {
        // Ruling C69 (2026-08-27): a vertical above its class ceiling by more
        // than OutlierTensionScale is refused with no preparation or
        // resolution-obligation escape. The stub's 20.0 is 2.44× the 8.2
        // limit, past the 2.0 default, so with any profile present the
        // on-grid refusals count `tension-outlier`; the neutralized profile
        // in EveryScaleAtOne_IsTheFlatCeilingExactly shows the same run
        // without it.
        var result = new JointVoiceSearchEngine(FlatlyOverPolicy())
            .Solve(Request(new SonorityProfile(
                OffGridCeilingScale: 1.0,
                StrongMinimCeilingScale: 1.0,
                WeakMinimCeilingScale: 1.0)));

        var dead = Assert.IsType<JointVoiceSearchDeadEnd>(result);
        Assert.True(dead.Diagnostics.RefusalCounts.ContainsKey("tension-outlier"));
    }

    [Fact]
    public void RelaxingEveryClass_AdmitsWhatTheFlatCeilingRefused()
    {
        // The other side of the same coin: with all three classes scaled past
        // the sonority's 20.0 the identical run solves. Together with the test
        // above this pins the gate to the metric class and to nothing else —
        // same policy, same seed, same slots, only the scales differ.
        var relaxed = new SonorityProfile(
            OffGridCeilingScale: 100.0,
            StrongMinimCeilingScale: 100.0,
            WeakMinimCeilingScale: 100.0);

        var result = new JointVoiceSearchEngine(FlatlyOverPolicy()).Solve(Request(relaxed));

        var success = Assert.IsType<JointVoiceSearchSuccess>(result);
        Assert.Equal(32, success.Voices[0].Events.Count); // 8 given notes × 4 attacks
    }

    [Fact]
    public void OneToOneWriting_IsGovernedByTheStrongMinimScale()
    {
        // At 1:1 the voice's single attack fills its given note, which is the
        // strong minim — so 1:1 writing follows StrongMinimCeilingScale and is
        // untouched by the off-grid relaxation. This is why the Palestrina
        // profile, which leaves the strong minim at 1.0, cannot disturb any
        // first-species output.
        var oneToOne = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(62, 81)),
        };
        JointVoiceSearchRequest Req(SonorityProfile? p) =>
            new(new List<FixedVoiceSpec> { new("Cantus", Cantus(), JudgePairwise: true) },
                oneToOne, OnePhrase(), DDorian(), RuleWeights.None,
                Seed: 12345, SonorityProfile: p);

        // Off-grid wide open changes nothing — 1:1 never attacks off the grid.
        Assert.IsType<JointVoiceSearchDeadEnd>(
            new JointVoiceSearchEngine(FlatlyOverPolicy())
                .Solve(Req(new SonorityProfile(OffGridCeilingScale: 100.0))));

        // The strong-minim scale is the one that governs it.
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(FlatlyOverPolicy())
                .Solve(Req(new SonorityProfile(StrongMinimCeilingScale: 100.0))));
        Assert.Equal(8, success.Voices[0].Events.Count);
    }

    [Fact]
    public void ThePalestrinaProfile_RelaxesOffTheGridOnly()
    {
        // The shipped values, stated as a test so a later edit to them is a
        // deliberate act: off the minim grid 2.5 (the corpus is above the flat
        // ceiling 58.4% of its off-grid time), both on-grid classes 1.0.
        var p = PalestrinaCorpusProfiles.Sonority;

        Assert.Equal(2.5, p.OffGridCeilingScale);
        Assert.Equal(1.0, p.StrongMinimCeilingScale);
        Assert.Equal(1.0, p.WeakMinimCeilingScale);
    }
}
