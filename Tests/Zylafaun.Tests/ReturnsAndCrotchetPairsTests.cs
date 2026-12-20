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

    // ── first amendment (2026-12-20): the return a GIVEN voice makes ──

    // (length in quarter notes, MIDI pitch; 0 = a rest): nine steps down to a quarter note on
    // beat 2 or 4 and straight back, in 17 measures.
    private static readonly (int Length, int Pitch)[] GivenWithReturns =
    {
        (1, 62), (1, 60), (2, 62), (2, 65), (1, 67), (1, 65), (2, 67), (2, 69), (1, 72), (1, 71), (2, 72), (2, 69), (2, 67),
        (1, 65), (1, 64), (2, 65), (2, 67), (1, 69), (1, 67), (4, 69), (2, 0), (2, 69), (1, 72), (1, 71), (2, 72),
        (2, 69), (1, 71), (1, 69), (2, 71), (2, 67), (1, 69), (1, 67), (2, 69), (2, 65), (2, 64), (2, 65), (1, 64), (1, 62),
        (4, 64), (4, 62),
    };

    /// <summary>The places where a generated voice holds the pitch the given melody steps down
    /// from and goes back to, the agent applied to the melody as the Apply box does; null where
    /// no voices were written.</summary>
    private static int? HeldUnderTheGivenVoicesReturns(long seed)
    {
        var given = new List<VoiceEvent>();
        long at = 0;
        foreach (var (length, pitch) in GivenWithReturns)
        {
            if (pitch > 0) given.Add(new VoiceEvent(at * Q, length * Q, pitch));
            at += length;
        }
        int bars = (int)(at / 4);
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Returning notes test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.LateRenaissancePolyphony,
            StyleYear = 1570,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };
        var score = SpanTechniqueTrial.ScoreWith(bars + 2, "Dorian", 62, 1, given, null, "Melody", emptyAbove: 2, emptyBelow: 1);
        var span = new ChrononSpan(0, (ulong)(bars * W));
        var voices = CounterpointAgentApplication.GeneratedVoicesOf(agent);
        var offers = CounterpointAgentApplication.StavesOf(score, span);
        var staves = CounterpointAgentApplication.DefaultStaves(voices, offers);
        int melodyOn = offers.Single(o => o.HoldsNotesInSpan).Channel;
        var outcome = CounterpointAgentApplication.Apply(score, span, agent, seed, melodyChannel: melodyOn,
            timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(60), _ => false), captureAnnotations: false,
            voiceStaves: voices.Select((v, i) => new CounterpointAgentApplication.VoiceStaff(v, staves[i]!.Value)).ToList());
        if (!outcome.Success) return null;
        int held = 0;
        for (int i = 1; i + 1 < given.Count; i++)
        {
            VoiceEvent a = given[i - 1], b = given[i], c = given[i + 1];
            if (b.LengthChronons != Q || b.StartChronons % (2 * Q) != Q || a.StartChronons + a.LengthChronons != b.StartChronons
                || c.StartChronons != b.StartChronons + Q || a.Pitch != c.Pitch || a.Pitch - b.Pitch is not (1 or 2)) continue;
            held += offers.Where(o => o.Channel != melodyOn).Sum(o => CounterpointAgentApplication.EventsIn(score, o.Channel, span)
                .Count(e => e.Pitch == a.Pitch && e.StartChronons < b.StartChronons && e.StartChronons + e.LengthChronons >= c.StartChronons));
        }
        return held;
    }

    [Fact]
    public void NoGeneratedVoiceHoldsThePitchTheGivenMelodyStepsDownFromAndBackTo()
    {
        int solved = 0, solvedWithout = 0, held = 0, heldWithout = 0;
        try
        {
            for (long seed = 1; seed <= 8; seed++)
            {
                JointVoiceSearchEngine.ProbeGivenVoicesReturnNotJudged = false;
                if (HeldUnderTheGivenVoicesReturns(seed) is int n) { solved++; held += n; }
                JointVoiceSearchEngine.ProbeGivenVoicesReturnNotJudged = true;
                if (HeldUnderTheGivenVoicesReturns(seed) is int m) { solvedWithout++; heldWithout += m; }
            }
        }
        finally { JointVoiceSearchEngine.ProbeGivenVoicesReturnNotJudged = false; }
        _output.WriteLine($"with the rule: {solved} of 8 written, {held} held; without: {solvedWithout} of 8, {heldWithout} held");
        Assert.True(solved >= 6, $"{solved} of 8 written");
        Assert.Equal(0, held);
        Assert.True(heldWithout > 0, "no such place without the rule: the test shows nothing");
    }

    [Fact]
    public void TheTwoValuesAsShipped()
    {
        Assert.True(new SonorityProfile().ReturnToAPitchAnotherVoiceHoldsRefused);
        Assert.True(new MelodicProfile().CrotchetPairAtBarStartBetweenMinimsRefused);
    }
}
