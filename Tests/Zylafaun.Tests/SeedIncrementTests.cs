using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C151 (2026-11-21, his "mark where a failure is, try new seeds until it succeeds at
/// that point"): the seed's increments. An increment enters the search's weighed choices beside
/// the seed, so an incremented writing draws other notes and stays a pure function of the
/// originating seed — the same seed and the same increment always give the same notes, and no
/// increment is the seed as given.
/// </summary>
public class SeedIncrementTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    /// <summary>A 16-note D-dorian cantus in two 8-note phrases, 480 chronons a note.</summary>
    private static List<VoiceEvent> Cantus()
    {
        int[] pitches = { 62, 64, 65, 67, 65, 64, 62, 62, 65, 67, 69, 67, 65, 64, 62, 62 };
        return pitches.Select((p, i) => new VoiceEvent(i * 480L, 480L, p)).ToList();
    }

    private static IReadOnlyList<(ulong, ulong)> TwoPhrases() =>
        new List<(ulong, ulong)> { (0UL, 8 * 480UL), (8 * 480UL, 16 * 480UL) };

    /// <summary>A sonority policy that never refuses (tension always zero).</summary>
    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    private static JointVoiceSearchRequest Request(int seedIncrement = 0, long seed = 12345) =>
        new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Cantus", Cantus(), JudgePairwise: true) },
            new List<FreeVoiceSlotSpec>
            {
                new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(60, 76)),
                new("Free voice 2 (above)", Above: true, StackIndex: 2, new Ambitus(72, 88)),
            },
            TwoPhrases(), DDorian(), RuleWeights.None, seed) with { SeedIncrement = seedIncrement };

    private static string Notes(JointVoiceSearchRequest request)
    {
        var solved = Assert.IsType<JointVoiceSearchSuccess>(new JointVoiceSearchEngine(CalmPolicy()).Solve(request));
        return string.Join("|", solved.Voices.Select(v =>
            string.Join(",", v.Events.Select(e => $"{e.StartChronons}:{e.Pitch}"))));
    }

    [Fact]
    public void NoIncrement_IsTheSeedAsGiven()
    {
        var plain = new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Cantus", Cantus(), JudgePairwise: true) },
            Request().FreeSlots, TwoPhrases(), DDorian(), RuleWeights.None, 12345);
        Assert.Equal(0, plain.SeedIncrement);
        Assert.Equal(Notes(plain), Notes(Request(seedIncrement: 0)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(8)]
    public void TheSameSeedAndIncrement_GiveTheSameNotes(int increment)
    {
        Assert.Equal(Notes(Request(increment)), Notes(Request(increment)));
    }

    [Fact]
    public void Increments_DrawOtherNotes()
    {
        // Not every increment must differ from the seed as given on so small a piece, but the
        // eight the ruling allows must not all write the first writing again.
        var writings = Enumerable.Range(0, MultiVoiceComposer.SeedIncrementLimit + 1)
            .Select(i => Notes(Request(i))).Distinct().Count();
        Assert.True(writings > 1, "Every increment of the seed wrote the same notes as the seed as given.");
    }

    [Fact]
    public void AnIncrement_IsNotTheNextSeed()
    {
        // The increment enters the hash by its own multiplier: seed 12345 incremented once and
        // seed 12346 as given are different draws (a piece's increments never borrow a
        // neighbouring seed's piece). On this small piece the two could agree by chance in one
        // pairing; over eight pairings they must not agree in all.
        int agree = Enumerable.Range(1, 8).Count(i => Notes(Request(i)) == Notes(Request(0, seed: 12345 + i)));
        Assert.True(agree < 8, "Every increment of the seed wrote the piece of the seed that many places on.");
    }

    [Fact]
    public void TheRulingsValues()
    {
        // Ruling C151: eight increments a piece, the notes alone for the first half, the plans
        // as well for the rest; no test switch stands in production.
        Assert.Equal(8, MultiVoiceComposer.SeedIncrementLimit);
        Assert.Null(MultiVoiceComposer.ProbeSeedIncrementManner);
        Assert.Equal(0, MultiVoiceComposer.ProbeSeedIncrementLimit);
        Assert.Equal(0, MultiVoiceComposer.ProbeSeedIncrementBackPhrases);
    }
}
