using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C193 first amendment (2026-12-22): where four note names that lie step by step sound
/// together, three of the pitches a second apart and the fourth in another octave (D4, E4, F4 with
/// C5), no more than two voices strike. Three voices generated around a given melody that moves
/// in crotchets, the agent applied as the Apply box does: the form with three voices striking
/// does not arise among four written voices over a silent frame (24 seeds, none).
/// </summary>
public class FourNoteNamesStepByStepTests
{
    private readonly ITestOutputHelper _output;
    public FourNoteNamesStepByStepTests(ITestOutputHelper output) => _output = output;

    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly long Q = W / 4;

    // (length in quarter notes, MIDI pitch; 0 = a rest): the melody of ReturnsAndCrotchetPairsTests,
    // nine steps down to a quarter note on beat 2 or 4 and straight back, in 17 measures.
    private static readonly (int Length, int Pitch)[] Given =
    {
        (1, 62), (1, 60), (2, 62), (2, 65), (1, 67), (1, 65), (2, 67), (2, 69), (1, 72), (1, 71), (2, 72), (2, 69), (2, 67),
        (1, 65), (1, 64), (2, 65), (2, 67), (1, 69), (1, 67), (4, 69), (2, 0), (2, 69), (1, 72), (1, 71), (2, 72),
        (2, 69), (1, 71), (1, 69), (2, 71), (2, 67), (1, 69), (1, 67), (2, 69), (2, 65), (2, 64), (2, 65), (1, 64), (1, 62),
        (4, 64), (4, 62),
    };

    /// <summary>The places in the piece the agent writes around the melody: all of them, and those
    /// where three or more voices strike; null where no voices were written.</summary>
    internal static (int All, int Bad)? PlacesAroundTheMelody(long seed)
    {
        var given = new List<VoiceEvent>();
        long at = 0;
        foreach (var (length, pitch) in Given)
        {
            if (pitch > 0) given.Add(new VoiceEvent(at * Q, length * Q, pitch));
            at += length;
        }
        int bars = (int)(at / 4);
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Four note names test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(StyleSettingsPresets.Palestrina)!.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.Palestrina,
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
        return Places(offers.Select(o => CounterpointAgentApplication.EventsIn(score, o.Channel, span).Where(e => e.Pitch > 0).OrderBy(e => e.StartChronons).ToList()).ToList());
    }

    /// <summary>The crotchets at which four note names lie step by step, three of the pitches
    /// next to each other and the fourth in another octave: all of them, and those where three
    /// or more voices strike.</summary>
    private static (int All, int Bad) Places(List<List<VoiceEvent>> voices)
    {
        long end = voices.Where(v => v.Count > 0).Max(v => v[^1].StartChronons + v[^1].LengthChronons);
        int all = 0, bad = 0;
        for (long x = 0; x < end; x += Q)
        {
            var here = voices.Select(v => v.FindIndex(e => e.StartChronons <= x && x < e.StartChronons + e.LengthChronons)).ToList();
            if (here.Count(i => i >= 0) < 4) continue;
            var pitches = here.Select((i, v) => voices[v][i].Pitch).Distinct().OrderBy(p => p).ToList();
            int run = 1, best = 1;
            for (int i = 1; i < pitches.Count; i++) { run = pitches[i] - pitches[i - 1] <= 2 ? run + 1 : 1; best = Math.Max(best, run); }
            var names = pitches.Select(p => p % 12).Distinct().OrderBy(p => p).ToList();
            int small = 0;
            if (names.Count == 4) for (int i = 0; i < 4; i++) if ((names[(i + 1) % 4] - names[i] + 12) % 12 <= 2) small++;
            if (best != 3 || small < 3) continue;
            all++;
            if (Enumerable.Range(0, voices.Count).Count(v => voices[v][here[v]].StartChronons == x) >= 3) bad++;
        }
        return (all, bad);
    }

    internal const string Value = nameof(SonorityProfile.FourNoteNamesStepByStepStruckByThreeVoicesRefused);

    // The seed at which the form with three voices striking arose without the rule, of 4,800 tried
    // (2026-12-31, since ruling C222: 1847 alone; with the rule it does not arise there). (Since ruling
    // C208, 2026-12-27: 2753, 3295 and 3690, of 4,800. After ruling C205: 636, of 960; after ruling
    // C203's first amendment 485; until then 46 and 294, of 480.)
    private static readonly long[] Seeds = { 1847 };

    [Fact]
    public void NoMoreThanTwoVoicesStrikeWhereFourNoteNamesLieStepByStep()
    {
        int written = 0, writtenWithout = 0, bad = 0, badWithout = 0;
        try
        {
            // The switch is one for all threads: every seed with the rule, then every seed without it.
            JointVoiceSearchEngine.ProbeOpeningAndForms.Remove(Value);
            foreach (var p in SideBySide.Compose(Seeds, PlacesAroundTheMelody))
                if (p is not null) { written++; bad += p.Value.Bad; }
            JointVoiceSearchEngine.ProbeOpeningAndForms[Value] = 0;
            foreach (var q in SideBySide.Compose(Seeds, PlacesAroundTheMelody))
                if (q is not null) { writtenWithout++; badWithout += q.Value.Bad; }
        }
        finally { JointVoiceSearchEngine.ProbeOpeningAndForms.Remove(Value); }
        _output.WriteLine($"with the rule: {written} of {Seeds.Length} written, {bad} places with three voices striking; without: {writtenWithout} of {Seeds.Length}, {badWithout}");
        Assert.Equal(Seeds.Length, written);
        Assert.Equal(0, bad);
        Assert.True(badWithout > 0, "no such place without the rule: the test shows nothing");
    }

    [Fact]
    public void TheValueAsShipped()
        => Assert.True(new SonorityProfile().FourNoteNamesStepByStepStruckByThreeVoicesRefused);
}
