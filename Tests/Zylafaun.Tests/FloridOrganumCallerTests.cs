using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// The florid organum caller (FLORID_ORGANUM_CALLER_DESIGN): the taste-bearing
/// generator for the sustained-tenor styles. Pins: seed determinism; genuinely
/// florid output (more notes than the tenor); exact tiling of every tenor span;
/// structural consonances (unison/fourth/fifth/octave — ruling #4) on every
/// tenor onset with the final restricted to unison/fifth/octave; the phrase-
/// final as one held tone; and diatonic discipline inside the ambitus.
/// </summary>
public class FloridOrganumCallerTests
{
    private const long Seed = 4242;

    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    // A sustained-tenor phrase in D-Dorian: whole-note tenor tones, stepwise,
    // arching to A and closing on the final.
    private static GivenVoice Tenor()
    {
        long w = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        int[] pitches = { 62, 64, 65, 67, 65, 64, 62 }; // D E F G F E D
        var notes = new List<VoiceEvent>();
        for (int i = 0; i < pitches.Length; i++)
            notes.Add(new VoiceEvent(StartChronons: i * w, LengthChronons: w, Pitch: pitches[i]));
        return new GivenVoice(notes);
    }

    private static TextureTopology FloridUpper()
    {
        var voices = new List<LateralTreeNode>
        {
            new(ChannelIndex: 0, Kind: VoiceKind.Given, MelodicSalience: 1.0,
                Range: new Ambitus(60, 72), Species: SpeciesLevel.OneToOne),
            new(ChannelIndex: 1, Kind: VoiceKind.Free, MelodicSalience: 1.0,
                Range: new Ambitus(62, 82), Species: SpeciesLevel.Florid),
        };
        var edges = new List<InterTreeObligation> { new(FromVoice: 1, ToVoice: 0, Directional: true) };
        return new TextureTopology(voices, edges);
    }

    private static FloridOrganumCaller Caller() => new(
        new CounterpointTechnician(
            new ModalRuleset(new GrammarParser(IntervalTables.Medieval))));

    private static GenerationOutcome Generate(long seed = Seed) =>
        Caller().Generate(Tenor(), FloridUpper(), RuleWeights.None, DDorian(), seed);

    private static int IntervalClass(int a, int b) =>
        ((System.Math.Abs(a - b) % 12) + 12) % 12;

    /// <summary>The free events whose onset falls inside one tenor note's span, in order.</summary>
    private static List<VoiceEvent> EventsInSpan(IReadOnlyList<VoiceEvent> free, VoiceEvent tenorNote) =>
        free.Where(e => e.StartChronons >= tenorNote.StartChronons
                        && e.StartChronons < tenorNote.StartChronons + tenorNote.LengthChronons)
            .OrderBy(e => e.StartChronons)
            .ToList();

    [Fact]
    public void SameSeed_SameOutput()
    {
        var a = Generate();
        var b = Generate();
        Assert.Equal(a.FreeVoice, b.FreeVoice);
    }

    [Fact]
    public void DifferentSeeds_DifferentLines()
    {
        var a = Generate(seed: 4242);
        var b = Generate(seed: 977);
        Assert.NotEqual(a.FreeVoice, b.FreeVoice);
    }

    [Fact]
    public void Output_IsGenuinelyFlorid()
    {
        var outcome = Generate();
        // More notes than the tenor: the whole point of the caller. (1:1 would
        // return exactly the tenor's count.)
        Assert.True(outcome.FreeVoice.Count > Tenor().Notes.Count,
            $"expected a florid line, got {outcome.FreeVoice.Count} notes over "
            + $"{Tenor().Notes.Count} tenor notes");
    }

    [Fact]
    public void EveryTenorSpan_IsTiledExactly()
    {
        var outcome = Generate();
        foreach (var tenorNote in Tenor().Notes)
        {
            var group = EventsInSpan(outcome.FreeVoice, tenorNote);
            Assert.NotEmpty(group);

            // Opens at the tenor onset; contiguous; sums to the tenor length.
            Assert.Equal(tenorNote.StartChronons, group[0].StartChronons);
            for (int j = 1; j < group.Count; j++)
                Assert.Equal(group[j - 1].StartChronons + group[j - 1].LengthChronons,
                             group[j].StartChronons);
            Assert.Equal(tenorNote.LengthChronons, group.Sum(e => e.LengthChronons));
        }
    }

    [Fact]
    public void TenorOnsets_CarryStructuralConsonances()
    {
        var outcome = Generate();
        var tenor = Tenor().Notes;
        for (int i = 0; i < tenor.Count; i++)
        {
            var first = EventsInSpan(outcome.FreeVoice, tenor[i])[0];
            int ic = IntervalClass(first.Pitch, tenor[i].Pitch);
            if (i == tenor.Count - 1)
                Assert.Contains(ic, new[] { 0, 7 });       // final: unison/5th/8ve
            else
                Assert.Contains(ic, new[] { 0, 5, 7 });    // interior admits the 4th
        }
    }

    [Fact]
    public void PhraseFinal_IsOneHeldTone()
    {
        var outcome = Generate();
        var last = Tenor().Notes[^1];
        var group = EventsInSpan(outcome.FreeVoice, last);
        Assert.Single(group);
        Assert.Equal(last.LengthChronons, group[0].LengthChronons);
    }

    [Fact]
    public void AllPitches_DiatonicAndInAmbitus()
    {
        var outcome = Generate();
        var mode = DDorian();
        foreach (var e in outcome.FreeVoice)
        {
            Assert.True(mode.IsInMode(e.Pitch), $"pitch {e.Pitch} is outside the mode");
            Assert.InRange(e.Pitch, 62, 82);
        }
    }
}
