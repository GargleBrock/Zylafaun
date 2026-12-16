using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// The windowed leader/follower negotiation — the user's own design, ruling
/// C10-3, with C10-4/6/7 fixing its quantities and C10-8 leaving two policies to
/// be settled by measurement. These pin the shape of the negotiation and, above
/// all, that the OPTIONS of C10-8 are genuinely alternative and that the
/// pre-C10 linear construction is untouched.
/// </summary>
public class WindowedNegotiationTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    /// <summary>A policy that actually refuses: 4.5 for every dissonant pair in
    /// the sounding set, against a limit of 5.0, so a second dissonance is over
    /// the line. Without something that bites, the follower fits every window on
    /// its first try and the negotiation never has to retract anything —
    /// which is exactly what the C10-3 design is FOR.</summary>
    private static SonorityPolicy TightPolicy() => new(
        Tension: DissonantLoad,
        TensionWithout: (pitches, k) =>
        {
            // The set without the element at k, on the stack (the policy's
            // delegates take spans since 2026-11-06).
            Span<int> rest = stackalloc int[pitches.Length - 1];
            for (int i = 0, w = 0; i < pitches.Length; i++)
                if (i != k) rest[w++] = pitches[i];
            return DissonantLoad(rest);
        },
        Limit: 5.0);

    private static double DissonantLoad(ReadOnlySpan<int> pitches)
    {
        double total = 0;
        for (int i = 0; i < pitches.Length; i++)
            for (int j = i + 1; j < pitches.Length; j++)
            {
                int interval = Math.Abs(pitches[i] - pitches[j]) % 12;
                if (interval > 6) interval = 12 - interval;
                if (interval is 1 or 2 or 6) total += 4.5;
            }
        return total;
    }

    /// <summary>An outer pair whose lower voice has barely room to move — three
    /// pitches — so the follower really does fail to fit some windows and the
    /// negotiation has to retract the leader. Measured while these tests were
    /// written: at this width the linear construction takes 39 steps and the
    /// negotiation 56, writing a different soprano; widen the lower voice even
    /// to five pitches and the follower fits every window first time, so the
    /// negotiation correctly produces the identical piece and proves nothing.</summary>
    private static List<FreeVoiceSlotSpec> ConstrainedPair() => new()
    {
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(67, 81)),
        new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(53, 55)),
    };

    private static List<VoiceEvent> Cantus(int count) =>
        Enumerable.Range(0, count)
            .Select(i => new VoiceEvent(i * 480L, 480L,
                new[] { 62, 64, 65, 67, 65, 64, 62, 62 }[i % 8]))
            .ToList();

    /// <summary>An outer pair: one voice above the cantus, one below — so the
    /// engine's register ranking makes them soprano and bass, and the
    /// negotiation has a leader and a follower (C10-4).</summary>
    private static List<FreeVoiceSlotSpec> OuterPair(
        SpeciesLevel soprano = SpeciesLevel.OneToOne,
        SpeciesLevel bass = SpeciesLevel.OneToOne) => new()
    {
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(67, 84), soprano),
        new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(45, 61), bass),
    };

    private static JointVoiceSearchRequest Request(
        IReadOnlyList<FreeVoiceSlotSpec> slots,
        OuterVoiceConstruction construction,
        WindowReproposal reproposal = WindowReproposal.VaryTheFirstNote,
        WindowExhaustion exhaustion = WindowExhaustion.FailThePhrase,
        int cantusNotes = 12,
        long seed = 12345)
    {
        var cantus = Cantus(cantusNotes);
        return new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Cantus", cantus, JudgePairwise: true) },
            slots,
            new List<(ulong, ulong)>
            {
                (0UL, (ulong)(cantusNotes / 2 * 480)),
                ((ulong)(cantusNotes / 2 * 480), (ulong)(cantusNotes * 480)),
            },
            DDorian(), RuleWeights.None, seed,
            construction, reproposal, exhaustion);
    }

    [Fact]
    public void WhereTheFollowerFitsEveryWindow_TheNegotiationCostsNothingExtra()
    {
        // An unconstrained input: the follower never fails, so the leader never
        // retracts and the negotiation degenerates to the linear construction.
        // That is the design working, not the design idle — worth pinning,
        // because it is what keeps the negotiation affordable on easy material.
        var linear = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(OuterPair(), OuterVoiceConstruction.Linear)));
        var windowed = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(OuterPair(), OuterVoiceConstruction.WindowedNegotiation)));

        Assert.Equal(linear.Diagnostics.StepsUsed, windowed.Diagnostics.StepsUsed);
        for (int v = 0; v < linear.Voices.Count; v++)
            Assert.Equal(linear.Voices[v].Events, windowed.Voices[v].Events);
    }

    [Fact]
    public void TheNegotiationSolvesTheOuterPair()
    {
        var result = new JointVoiceSearchEngine(CalmPolicy())
            .Solve(Request(OuterPair(), OuterVoiceConstruction.WindowedNegotiation));

        var success = Assert.IsType<JointVoiceSearchSuccess>(result);
        Assert.Equal(2, success.Voices.Count);
        foreach (var voice in success.Voices)
        {
            Assert.Equal(12, voice.Events.Count);
            Assert.All(voice.Events,
                e => Assert.InRange(e.Pitch, voice.Slot.Window.Lowest, voice.Slot.Window.Highest));
        }
    }

    [Fact]
    public void TheLinearConstructionIsUntouched()
    {
        // The default is Linear and must stay exactly what it was: the whole
        // determinism story of the earlier stages rests on this.
        var linear = new JointVoiceSearchEngine(CalmPolicy())
            .Solve(Request(OuterPair(), OuterVoiceConstruction.Linear));
        var byDefault = new JointVoiceSearchEngine(CalmPolicy()).Solve(
            new JointVoiceSearchRequest(
                new List<FixedVoiceSpec> { new("Cantus", Cantus(12), JudgePairwise: true) },
                OuterPair(),
                new List<(ulong, ulong)> { (0UL, 6 * 480UL), (6 * 480UL, 12 * 480UL) },
                DDorian(), RuleWeights.None, Seed: 12345));

        var a = Assert.IsType<JointVoiceSearchSuccess>(linear);
        var b = Assert.IsType<JointVoiceSearchSuccess>(byDefault);
        for (int v = 0; v < a.Voices.Count; v++)
            Assert.Equal(a.Voices[v].Events, b.Voices[v].Events);
    }

    [Fact]
    public void TheNegotiationIsSeedDeterministic()
    {
        var a = new JointVoiceSearchEngine(CalmPolicy())
            .Solve(Request(OuterPair(), OuterVoiceConstruction.WindowedNegotiation));
        var b = new JointVoiceSearchEngine(CalmPolicy())
            .Solve(Request(OuterPair(), OuterVoiceConstruction.WindowedNegotiation));

        var sa = Assert.IsType<JointVoiceSearchSuccess>(a);
        var sb = Assert.IsType<JointVoiceSearchSuccess>(b);
        for (int v = 0; v < sa.Voices.Count; v++)
            Assert.Equal(sa.Voices[v].Events, sb.Voices[v].Events);
    }

    [Fact]
    public void TheNegotiationWritesADifferentPieceFromTheLinearConstruction()
    {
        // If the two produced the same notes, the negotiation would be an
        // expensive way to do nothing — the whole point of C10-3 is that the
        // follower's difficulties reach back into the leader's line. That only
        // shows on an input where the follower actually struggles.
        var linear = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(TightPolicy())
                .Solve(Request(ConstrainedPair(), OuterVoiceConstruction.Linear)));
        var windowed = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(TightPolicy())
                .Solve(Request(ConstrainedPair(), OuterVoiceConstruction.WindowedNegotiation)));

        bool anyDifference = linear.Voices
            .Zip(windowed.Voices, (l, w) => !l.Events.SequenceEqual(w.Events))
            .Any(different => different);
        Assert.True(anyDifference,
            "the negotiation produced the identical piece the linear construction did");
    }

    [Theory]
    [InlineData(WindowReproposal.VaryTheFirstNote, WindowExhaustion.FailThePhrase)]
    [InlineData(WindowReproposal.VaryTheFirstNote, WindowExhaustion.BackUpPastTheWindow)]
    [InlineData(WindowReproposal.VaryTheLastNoteFirst, WindowExhaustion.FailThePhrase)]
    [InlineData(WindowReproposal.VaryTheLastNoteFirst, WindowExhaustion.BackUpPastTheWindow)]
    public void EveryPolicyPairSolvesAndStaysDeterministic(
        WindowReproposal reproposal, WindowExhaustion exhaustion)
    {
        // Ruling C10-8: all four must WORK before any of them can be measured.
        var request = Request(OuterPair(), OuterVoiceConstruction.WindowedNegotiation,
            reproposal, exhaustion);

        var first = new JointVoiceSearchEngine(CalmPolicy()).Solve(request);
        var again = new JointVoiceSearchEngine(CalmPolicy()).Solve(request);

        var a = Assert.IsType<JointVoiceSearchSuccess>(first);
        var b = Assert.IsType<JointVoiceSearchSuccess>(again);
        for (int v = 0; v < a.Voices.Count; v++)
            Assert.Equal(a.Voices[v].Events, b.Voices[v].Events);
    }

    [Fact]
    public void TheMeasuredPoliciesAreTheDefaults()
    {
        // Ruling C10-8 settled these by measurement on 2026-08-01
        // (`Tools\CounterpointSweep policies`): vary-the-first-note with
        // back-up-past-the-window was cheapest at 40,626 steps against 44,091,
        // 68,541 and 1,109,838, on the same solve set as every other setting.
        // If a later measurement moves the winner, this test moves with it —
        // it exists so the defaults cannot drift silently away from the number
        // that chose them.
        var request = new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Cantus", Cantus(12), JudgePairwise: true) },
            OuterPair(),
            new List<(ulong, ulong)> { (0UL, 6 * 480UL), (6 * 480UL, 12 * 480UL) },
            DDorian(), RuleWeights.None, Seed: 12345);

        Assert.Equal(WindowReproposal.VaryTheFirstNote, request.Reproposal);
        Assert.Equal(WindowExhaustion.BackUpPastTheWindow, request.Exhaustion);
        // C10-12 amendment (2026-08-02): the negotiation rung is pulled from
        // the deployed ladder — the florid measurement showed it solving 0/20
        // while consuming every budget scale (250k/1M/4M steps), with the
        // interleaved rebuilds behind it solving 20/20 at ~4,870 steps. Linear
        // (which still falls to the rebuilds) is the deployed default.
        Assert.Equal(OuterVoiceConstruction.Linear, request.OuterConstruction);
    }

    [Fact]
    public void TheLadderTriesLinearFirst_SoASolvableRunIsUntouched()
    {
        // Ruling C10-12's whole point: linear stays the method, because writing
        // the leader's line whole keeps its contour under control. A run the
        // linear construction solves must therefore be identical under the
        // ladder — the negotiation never gets asked.
        var linearOnly = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(OuterPair(), OuterVoiceConstruction.Linear)));
        var ladder = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(OuterPair(), OuterVoiceConstruction.LinearThenNegotiation)));

        Assert.Equal(linearOnly.Diagnostics.StepsUsed, ladder.Diagnostics.StepsUsed);
        for (int v = 0; v < linearOnly.Voices.Count; v++)
            Assert.Equal(linearOnly.Voices[v].Events, ladder.Voices[v].Events);
    }

    [Fact]
    public void TheTwoReproposalPoliciesAreGenuinelyDifferent()
    {
        // They vary opposite ends of a failed window, so on some input they must
        // part company; if they never did, C10-8's measurement would be empty.
        bool everDiffered = false;
        foreach (long seed in new long[] { 1, 2, 3, 12345, 777, 424242, 345, 65646456 })
        {
            var first = new JointVoiceSearchEngine(TightPolicy()).Solve(
                Request(ConstrainedPair(), OuterVoiceConstruction.WindowedNegotiation,
                    WindowReproposal.VaryTheFirstNote, seed: seed));
            var last = new JointVoiceSearchEngine(TightPolicy()).Solve(
                Request(ConstrainedPair(), OuterVoiceConstruction.WindowedNegotiation,
                    WindowReproposal.VaryTheLastNoteFirst, seed: seed));

            if (first is JointVoiceSearchSuccess fa && last is JointVoiceSearchSuccess la)
            {
                if (fa.Diagnostics.StepsUsed != la.Diagnostics.StepsUsed) everDiffered = true;
                if (fa.Voices.Zip(la.Voices, (x, y) => !x.Events.SequenceEqual(y.Events)).Any(d => d))
                    everDiffered = true;
            }
            else everDiffered = true;   // one solved where the other did not
        }
        Assert.True(everDiffered,
            "the two re-proposal policies behaved identically on every seed tried");
    }

    [Fact]
    public void TheNegotiationCarriesAVoiceWritingTwoNotesPerGivenNote()
    {
        // C10-6's point: the window is three GIVEN notes, so a leader writing
        // six notes against them negotiates the same window as one writing three.
        var result = new JointVoiceSearchEngine(CalmPolicy()).Solve(
            Request(OuterPair(soprano: SpeciesLevel.TwoToOne),
                OuterVoiceConstruction.WindowedNegotiation));

        var success = Assert.IsType<JointVoiceSearchSuccess>(result);
        Assert.Equal(24, success.Voices[0].Events.Count);
        Assert.Equal(12, success.Voices[1].Events.Count);
    }

    [Fact]
    public void ASingleOuterVoiceFallsBackToTheLinearConstruction()
    {
        // There is nobody to negotiate with; asking for the negotiation must not
        // break the run.
        var cantus = Cantus(12);
        var request = new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Cantus", cantus, JudgePairwise: true) },
            new List<FreeVoiceSlotSpec>
            {
                new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(67, 84)),
            },
            new List<(ulong, ulong)> { (0UL, 6 * 480UL), (6 * 480UL, 12 * 480UL) },
            DDorian(), RuleWeights.None, Seed: 12345,
            OuterVoiceConstruction.WindowedNegotiation);

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(request));
        Assert.Equal(12, success.Voices[0].Events.Count);
    }
}
