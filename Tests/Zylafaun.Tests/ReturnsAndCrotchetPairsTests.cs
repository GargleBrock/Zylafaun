using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C192 (2026-12-19): a voice does not step down onto a crotchet on the bar's second or
/// fourth beat and back while another voice holds the pitch it left; a bar that begins with two
/// crotchets after a minim, a longer note or a rest does not go on with a minim. Four written
/// voices over a frame that is not heard, each note's length and pitch chosen together.
/// </summary>
public class ReturnsAndCrotchetPairsTests
{
    private readonly ITestOutputHelper _output;
    public ReturnsAndCrotchetPairsTests(ITestOutputHelper output) => _output = output;

    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly long Q = W / 4;

    private static JointVoiceSearchSuccess? Solve(bool returnRefused, bool pairRefused, long seed)
    {
        int[] tones = { 62, 64, 65, 67, 69, 67, 65, 64, 62, 60, 62, 65, 64, 62 };
        var given = tones.Select((p, i) => new VoiceEvent(i * W, W, p)).ToList();
        var policy = new SonorityPolicy(Tension: _ => 8.2, TensionWithout: (_, _) => 8.2, Limit: 8.2);
        var mode = new ModeContext(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);
        // The voices' ranges lie close together, so that two of them often stand on one pitch.
        FreeVoiceSlotSpec Slot(string name, bool above, int stack, int low, int high)
            => new(name, Above: above, StackIndex: stack, new Ambitus(low, high), SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));
        var request = new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Frame", given, JudgePairwise: true, Sounding: false) },
            new List<FreeVoiceSlotSpec>
            {
                Slot("Free voice 3 (above)", true, 3, 64, 77),
                Slot("Free voice 2 (above)", true, 2, 60, 74),
                Slot("Free voice 1 (above)", true, 1, 57, 71),
                Slot("Free voice 1 (below)", false, 1, 48, 64),
            },
            new List<(ulong, ulong)> { (0UL, (ulong)(tones.Length * W)) }, mode, RuleWeights.None, Seed: seed,
            SonorityProfile: new SonorityProfile(ReturnToAPitchAnotherVoiceHoldsRefused: returnRefused),
            MelodicProfile: new MelodicProfile(CrotchetPairAtBarStartBetweenMinimsRefused: pairRefused));
        using (ByLengthPitchTogetherWriting.PutInForce(ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian")))
            return new JointVoiceSearchEngine(policy).Solve(request) as JointVoiceSearchSuccess;
    }

    private sealed record Note(long Start, long End, int Pitch)
    {
        public long Length => End - Start;
    }

    /// <summary>The places of each fault: a return to a pitch another voice holds; two crotchets
    /// at a bar's start, between a minim, a longer note or a rest and a minim.</summary>
    private static (int Returns, int Pairs) Faults(JointVoiceSearchSuccess r)
    {
        var voices = r.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons)
            .Select(e => new Note(e.StartChronons, e.StartChronons + e.LengthChronons, e.Pitch)).ToList()).ToList();
        int returns = 0, pairs = 0;
        for (int v = 0; v < voices.Count; v++)
            for (int i = 0; i + 2 < voices[v].Count; i++)
            {
                Note a = voices[v][i], b = voices[v][i + 1], c = voices[v][i + 2];
                if (a.End != b.Start || b.End != c.Start || b.Length != Q) continue;
                if (b.Start % (2 * Q) == Q && a.Pitch == c.Pitch && a.Pitch - b.Pitch is 1 or 2
                    && voices.Where((_, w) => w != v).Any(l => l.Any(n => n.Pitch == a.Pitch && n.Start < b.Start && n.End >= b.End))) returns++;
                if (a.Start % W == 0 && a.Length == Q && c.Length == 2 * Q
                    && !(i > 0 && voices[v][i - 1].End == a.Start && voices[v][i - 1].Length <= Q)) pairs++;
            }
        return (returns, pairs);
    }

    [Fact]
    public void FourVoices_HoldNeitherFault_AndHoldBothWithoutTheRules()
    {
        int solved = 0, solvedWithout = 0, returns = 0, pairs = 0, returnsWithout = 0, pairsWithout = 0;
        for (long seed = 1; seed <= 24; seed++)
        {
            if (Solve(true, true, seed) is { } r) { solved++; var f = Faults(r); returns += f.Returns; pairs += f.Pairs; }
            if (Solve(false, false, seed) is { } q) { solvedWithout++; var f = Faults(q); returnsWithout += f.Returns; pairsWithout += f.Pairs; }
        }
        _output.WriteLine($"with the rules: {solved} of 24 solved, {returns} returns, {pairs} pairs; without: {solvedWithout} of 24, {returnsWithout} returns, {pairsWithout} pairs");
        Assert.True(solved >= 12, $"{solved} of 24 solved");
        Assert.Equal((0, 0), (returns, pairs));
        Assert.True(returnsWithout > 0 && pairsWithout > 0, "no fault without the rules: the test shows nothing");
    }

    [Fact]
    public void EachRuleActsAlone()
    {
        int returns = 0, pairs = 0, pairsOfTheFirst = 0, returnsOfTheSecond = 0;
        for (long seed = 1; seed <= 24; seed++)
        {
            if (Solve(true, false, seed) is { } r) { var f = Faults(r); returns += f.Returns; pairsOfTheFirst += f.Pairs; }
            if (Solve(false, true, seed) is { } q) { var f = Faults(q); pairs += f.Pairs; returnsOfTheSecond += f.Returns; }
        }
        _output.WriteLine($"the first rule alone: {returns} returns, {pairsOfTheFirst} pairs; the second alone: {returnsOfTheSecond} returns, {pairs} pairs");
        Assert.Equal((0, 0), (returns, pairs));
        Assert.True(pairsOfTheFirst > 0 && returnsOfTheSecond > 0, "one rule does the other's work: the test shows nothing");
    }

    [Fact]
    public void TheTwoValuesAsShipped()
    {
        Assert.True(new SonorityProfile().ReturnToAPitchAnotherVoiceHoldsRefused);
        Assert.True(new MelodicProfile().CrotchetPairAtBarStartBetweenMinimsRefused);
    }
}
