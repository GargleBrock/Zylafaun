using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C183 (2026-12-12, his "yes, trace it and correct it"): the generated pieces went
/// down to MIDI note 36 and up to 84, where no movement of Palestrina's goes under 40 and one
/// of 1,319 above 79. Two causes, both corrected: the ranges drawn for a piece reached outside
/// those notes, and with the frame silent the lowest voice's cadence tones were placed an
/// octave under the plan's line whatever that voice's range.
/// </summary>
public class VoiceRangeLimitTests
{
    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static readonly ImmutableArray<int> WhiteKeys = ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static readonly ModeContext Dorian = new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static readonly (string Name, ModeContext Mode)[] SixModes =
    {
        ("Dorian", new ModeContext(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true)),
        ("Phrygian", new ModeContext(Finalis: 64, PitchClasses: WhiteKeys, AllowFicta: true)),
        ("Lydian", new ModeContext(Finalis: 65, PitchClasses: WhiteKeys, AllowFicta: true)),
        ("Mixolydian", new ModeContext(Finalis: 67, PitchClasses: WhiteKeys, AllowFicta: true)),
        ("Aeolian", new ModeContext(Finalis: 69, PitchClasses: WhiteKeys, AllowFicta: true)),
        ("Ionian", new ModeContext(Finalis: 60, PitchClasses: WhiteKeys, AllowFicta: true)),
    };

    private static FreeVoiceSlotSpec Florid(string name, bool above, int stack, int low, int high) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(low, high),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static List<FreeVoiceSlotSpec> FourVoices() => new()
    {
        Florid("Free voice 2 (above)", true, 2, 60, 77),
        Florid("Free voice 1 (above)", true, 1, 53, 69),
        Florid("Cantus voice", true, 0, 48, 65),
        Florid("Free voice 1 (below)", false, 1, 43, 57),
    };

    /// <summary>Three sections of four bars. The first closes on D3 (the octave under it,
    /// D2, lies five semitones under the lowest voice's range), the second on D5 (the
    /// octave under it, D4, lies five semitones above that range), the third on D4.</summary>
    private static (List<VoiceEvent> Line, List<(ulong Start, ulong End)> Phrases) Line()
    {
        int[] pitches = { 57, 55, 52, 50, 69, 72, 76, 74, 60, 64, 64, 62 };
        var line = pitches.Select((p, i) => new VoiceEvent(i * W, W, p)).ToList();
        var phrases = new List<(ulong Start, ulong End)>
        {
            (0UL, (ulong)(4 * W)), ((ulong)(4 * W), (ulong)(8 * W)), ((ulong)(8 * W), (ulong)(12 * W)),
        };
        return (line, phrases);
    }

    private const int LowestSlot = 3;

    // ── The lowest voice's cadence tones ─────────────────────────────────────

    [Fact]
    public void WithTheFrameSilent_TheLowestVoicesCadenceTonesLieInsideItsRange()
    {
        var (line, phrases) = Line();
        var slots = FourVoices();
        var range = slots[LowestSlot].Window;
        for (long seed = 1; seed <= 24; seed++)
        {
            var plans = CadencePlanner.Plan(line, phrases, slots, Dorian, CadencePlannerOptions.PracticeDefault, seed, cantusSounds: false);
            var lowest = plans.SelectMany(e => e.Voices.Where(v => v.Slot == LowestSlot).Select(v => (e.Phrase, Voice: v))).ToList();
            Assert.NotEmpty(lowest);
            foreach (var (phrase, voice) in lowest)
                foreach (var pin in voice.Pins)
                    Assert.True(pin.Pitch >= range.Lowest && pin.Pitch <= range.Highest,
                        $"seed {seed}, section {phrase + 1}: the lowest voice's fixed tone {pin.Pitch} lies outside its range {range.Lowest} to {range.Highest}");
            // Each close is the section's closing tone in the range's own octave: D3.
            foreach (var (phrase, voice) in lowest.Where(x => x.Phrase < 2))
                Assert.Equal(50, voice.Pins.Single(pin => pin.ClosingTone).Pitch);
        }
    }

    [Fact]
    public void TheTestSwitchGivesTheTonesAsBefore_AnOctaveUnderTheLineWhateverTheRange()
    {
        var (line, phrases) = Line();
        var slots = FourVoices();
        try
        {
            CadencePlanner.ProbeCadenceTonesOutsideTheRange = true;
            var plans = CadencePlanner.Plan(line, phrases, slots, Dorian, CadencePlannerOptions.PracticeDefault, seed: 7, cantusSounds: false);
            var first = plans.First(e => e.Phrase == 0).Voices.Single(v => v.Slot == LowestSlot);
            Assert.Equal(38, first.Pins.Single(pin => pin.ClosingTone).Pitch);
        }
        finally { CadencePlanner.ProbeCadenceTonesOutsideTheRange = false; }
    }

    [Fact]
    public void UnderAFrameThatSounds_TheLowestVoiceClosesAnOctaveUnderIt_AsBefore()
    {
        var (line, phrases) = Line();
        var slots = FourVoices();
        var plans = CadencePlanner.Plan(line, phrases, slots, Dorian, CadencePlannerOptions.PracticeDefault, seed: 7, cantusSounds: true);
        var first = plans.First(e => e.Phrase == 0).Voices.Single(v => v.Slot == LowestSlot);
        Assert.Equal(38, first.Pins.Single(pin => pin.ClosingTone).Pitch);
    }

    // ── The ranges drawn for a piece ─────────────────────────────────────────

    [Fact]
    public void TheTenorsDrawnLowestNoteLiesInTheOctavePalestrinasTenorKeeps_InEveryMode()
    {
        foreach (var (name, mode) in SixModes)
        {
            int final = MultiVoiceComposer.PartFinal(mode);
            for (int seed = 0; seed < 300; seed++)
            {
                var (low, high) = MultiVoiceComposer.DrawTenorCompass(name, final, new Random(seed),
                    MultiVoiceComposer.PartWindowKind.DrawnLowestThenSpan);
                Assert.True(low >= PalestrinaCorpusProfiles.VoiceRanges.TenorLowestNoteOctaveFrom
                    && low < PalestrinaCorpusProfiles.VoiceRanges.TenorLowestNoteOctaveFrom + 12,
                    $"{name}, seed {seed}: the tenor's lowest note {low}");
                Assert.InRange(high - low, 10, 16);
            }
        }
    }

    [Fact]
    public void TheTestSwitchDrawsTheTenorAsBefore_UnderItsOctaveInIonian()
    {
        var ionian = SixModes.Single(m => m.Name == "Ionian").Mode;
        int final = MultiVoiceComposer.PartFinal(ionian);
        try
        {
            MultiVoiceComposer.ProbePartRangesAsBefore = true;
            var lows = Enumerable.Range(0, 300).Select(seed => MultiVoiceComposer.DrawTenorCompass(
                "Ionian", final, new Random(seed), MultiVoiceComposer.PartWindowKind.DrawnLowestThenSpan).Low).ToList();
            Assert.Contains(lows, low => low < PalestrinaCorpusProfiles.VoiceRanges.TenorLowestNoteOctaveFrom);
        }
        finally { MultiVoiceComposer.ProbePartRangesAsBefore = false; }
    }

    [Fact]
    public void ARangeInsidePalestrinasNotesIsKeptAsFirstDrawn()
    {
        int calls = 0;
        var kept = MultiVoiceComposer.WithinTheStylesLimits(() => { calls++; return new Ambitus(41, 55); }, Dorian);
        Assert.Equal(new Ambitus(41, 55), kept);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void ARangeReachingOutsideIsDrawnAgain()
    {
        var draws = new Queue<Ambitus>(new[] { new Ambitus(36, 50), new Ambitus(70, 84), new Ambitus(43, 57) });
        var kept = MultiVoiceComposer.WithinTheStylesLimits(() => draws.Dequeue(), Dorian);
        Assert.Equal(new Ambitus(43, 57), kept);
        Assert.Empty(draws);
    }

    [Theory]
    [InlineData(36, 50)]
    [InlineData(33, 48)]
    [InlineData(70, 84)]
    [InlineData(72, 88)]
    public void WhereEveryDrawReachesOutside_TheRangeIsMovedInside_KeepingItsWidth(int low, int high)
    {
        var moved = MultiVoiceComposer.WithinTheStylesLimits(() => new Ambitus(low, high), Dorian);
        Assert.True(moved.Lowest >= PalestrinaCorpusProfiles.VoiceRanges.LowestNote, $"lowest {moved.Lowest}");
        Assert.True(moved.Highest <= PalestrinaCorpusProfiles.VoiceRanges.HighestNote, $"highest {moved.Highest}");
        Assert.True(Dorian.IsInMode(moved.Lowest) && Dorian.IsInMode(moved.Highest));
        Assert.InRange((moved.Highest - moved.Lowest) - (high - low), -2, 2);
    }

    [Fact]
    public void TheTestSwitchKeepsARangeReachingOutside()
    {
        try
        {
            MultiVoiceComposer.ProbePartRangesAsBefore = true;
            int calls = 0;
            var kept = MultiVoiceComposer.WithinTheStylesLimits(() => { calls++; return new Ambitus(36, 50); }, Dorian);
            Assert.Equal(new Ambitus(36, 50), kept);
            Assert.Equal(1, calls);
        }
        finally { MultiVoiceComposer.ProbePartRangesAsBefore = false; }
    }
}
