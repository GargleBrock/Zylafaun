using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D462 second amendment (his "1, build it." 2026-12-07): BREATHING PLACES INSIDE LONG
/// PHRASES. With the rhythm page's switch on, an ordinary word that ends a run of a dozen notes
/// or more without a real pause (a rest, or a note written a minim or longer) has its last note
/// held a written minim, and a rest of the Phrase Subordinate length follows; not where fewer
/// than six notes remain before the phrase's end. Off at start.</summary>
public class BreathingPlacesTests
{
    private const double Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    // Pseudo-metric proper; the cadence's-last-note rule (D443 nineteenth amendment) is turned
    // off here, because it reads the notes back to the previous rest and so would answer a
    // breathing place with another length for a later cadence note.
    private static readonly RhythmRealizationParameters Off = new()
    {
        PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0, UsageWeightSedecuplum = 0.0,
        CadenceFinalMedialRatio = 0, CadenceFinalClosingRatio = 0, CadenceFinalChantEndRatio = 0,
    };

    private static readonly RhythmRealizationParameters On = Off with { BreathingPlaces = true };

    [Fact]
    public void The_switch_is_off_at_start_and_a_dozen_notes_and_six_are_its_numbers()
    {
        Assert.False(new RhythmRealizationParameters().BreathingPlaces);
        Assert.False(RhythmRealizationParameters.PlaygroundDefault.BreathingPlaces);
        Assert.Equal(12, RhythmRealizationParameters.PlaygroundDefault.BreathingPlaceAfterNotes);
        Assert.Equal(6, RhythmRealizationParameters.PlaygroundDefault.BreathingPlaceNotesToPhraseEnd);
    }

    [Fact]
    public void A_breathing_place_asks_for_the_switch_an_ordinary_word_a_dozen_notes_and_room_before_the_phrases_end()
    {
        Assert.True(BreathPlacement.IsBreathingPlace(true, false, 12, 6, On));
        Assert.True(BreathPlacement.IsBreathingPlace(true, false, 20, 30, On));
        Assert.False(BreathPlacement.IsBreathingPlace(true, false, 12, 6, Off));    // the switch is off
        Assert.False(BreathPlacement.IsBreathingPlace(false, false, 12, 6, On));    // not an ordinary word
        Assert.False(BreathPlacement.IsBreathingPlace(true, true, 12, 6, On));      // the phrase's last word is next
        Assert.False(BreathPlacement.IsBreathingPlace(true, false, 11, 6, On));     // fewer than a dozen notes
        Assert.False(BreathPlacement.IsBreathingPlace(true, false, 12, 5, On));     // the phrase's end is near
        Assert.False(BreathPlacement.IsBreathingPlace(true, false, 40, 40, On with { BreathingPlaceAfterNotes = 0 }));
        Assert.True(BreathPlacement.IsBreathingPlace(true, false, 8, 2, On with { BreathingPlaceAfterNotes = 8, BreathingPlaceNotesToPhraseEnd = 2 }));
    }

    private sealed record Sung(double Start, double Length, int Pitch, string? Word, MelodicSegmentKind Kind)
    {
        public double GapAfter { get; set; }
        /// <summary>A real pause: a rest after the note, or the note a minim or longer.</summary>
        public bool Pauses => GapAfter > 1e-9 || Length >= 1.75;
    }

    /// <summary>One antiphon laid out by the plan (the Profile's words), its notes in written
    /// crotchets, ties merged, each with the rest after it; how many breathing places were made;
    /// where the piece ends.</summary>
    private static (List<Sung> Notes, int Places, double End) Sing(RhythmRealizationParameters rhythm, int seed, int mode)
    {
        var suite = new ChantSuiteNode { ArsisThesisDials = ArsisThesisControls.Starting };
        suite.Children.Add(new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode });
        var recipe = ChantGenerationRecipeService.Build(suite, seed, RhythmApproach.PseudoMetric, "System", "Breathing", null, null);
        recipe.PseudoMetricRhythm = rhythm;
        BreathPlacement.BreathingPlacesMade = 0;
        var asset = HeadlessChantAssetPipeline.Generate(recipe, seed, "Breathing", mode, root =>
        {
            root.WordMaker = ChantWordMaker.Profile;
            var vm = new StructuralTimelineViewModel();
            foreach (var unit in root.Children.OfType<ChantUnitNode>())
            {
                unit.Children.Clear();
                vm.FinishTree(unit, new Random(seed * 31));
            }
        });
        int places = BreathPlacement.BreathingPlacesMade;
        Assert.NotNull(asset);
        var notes = new List<Sung>();
        bool tieOn = false;
        foreach (var n in asset!.Bars.SelectMany(b => b.Events).OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime))
        {
            double start = n.AbsoluteStartTime / Q, len = (n.MetricChronons ?? 0) / Q;
            if (tieOn && notes.Count > 0 && Math.Abs(notes[^1].Start + notes[^1].Length - start) < 1e-9)
                notes[^1] = notes[^1] with { Length = notes[^1].Length + len };
            else
                notes.Add(new Sung(start, len, n.MidiNoteNum, n.ProgenitorLink?.SourceWordId, n.ProgenitorLink?.SegmentKind ?? MelodicSegmentKind.Body));
            tieOn = n.TiedRight;
        }
        for (int i = 0; i + 1 < notes.Count; i++)
            notes[i].GapAfter = Math.Max(0, notes[i + 1].Start - (notes[i].Start + notes[i].Length));
        return (notes, places, notes.Count == 0 ? 0 : notes[^1].Start + notes[^1].Length);
    }

    private static int LongestRunWithoutARealPause(List<Sung> notes)
    {
        int longest = 0, run = 0;
        foreach (var n in notes)
        {
            if (n.Length >= 1.75) { run = 0; continue; }
            run++;
            longest = Math.Max(longest, run);
            if (n.GapAfter > 1e-9) run = 0;
        }
        return longest;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void A_breathing_place_holds_an_ordinary_words_last_note_a_minim_and_rests_after_a_dozen_notes(int mode)
    {
        int made = 0;
        long longestOff = 0, longestOn = 0;
        for (int seed = 1; seed <= 8; seed++)
        {
            var off = Sing(Off, seed, mode);
            var on = Sing(On, seed, mode);
            Assert.Equal(0, off.Places);
            // the same notes in the same order: only lengths and rests differ
            Assert.Equal(off.Notes.Select(n => n.Pitch), on.Notes.Select(n => n.Pitch));

            int found = 0;
            for (int i = 0; i + 1 < on.Notes.Count; i++)
            {
                // A breathing place adds time at its note (a breath mark, D462, moves none).
                double slotOn = on.Notes[i].Length + on.Notes[i].GapAfter;
                double slotOff = off.Notes[i].Length + off.Notes[i].GapAfter;
                if (slotOn <= slotOff + 1e-9) continue;
                found++;
                var n = on.Notes[i];
                string where = $"mode {mode} seed {seed} note {i}";
                Assert.True(n.Kind == MelodicSegmentKind.Body, $"{where}: after a {n.Kind} word");
                Assert.True(n.Word != on.Notes[i + 1].Word, $"{where}: not a word's last note");
                Assert.True(Math.Abs(n.Length - 2.0) < 1e-6, $"{where}: held {n.Length} crotchets, not a minim");
                Assert.True(Math.Abs(n.GapAfter - 0.5) < 1e-6, $"{where}: a rest of {n.GapAfter} crotchets, not the Phrase Subordinate quaver");
                // a dozen notes in a row with no real pause, this one the last of them
                int run = 1;
                for (int j = i - 1; j >= 0 && !on.Notes[j].Pauses; j--) run++;
                Assert.True(run >= On.BreathingPlaceAfterNotes, $"{where}: only {run} notes since the last real pause");
            }
            Assert.Equal(on.Places, found);
            made += found;
            longestOff += LongestRunWithoutARealPause(off.Notes);
            longestOn += LongestRunWithoutARealPause(on.Notes);
        }
        Assert.True(made >= 8, $"mode {mode}: {made} breathing places in eight antiphons of two long phrases");
        Assert.True(longestOn < longestOff, $"mode {mode}: the longest runs without a real pause {longestOn} with the switch on, {longestOff} off");
    }

    [Fact]
    public void Free_Metric_makes_breathing_places_too()
    {
        int made = 0;
        for (int seed = 1; seed <= 4; seed++)
            made += Sing(On with { GradientRealization = 1.0 }, seed, 1).Places;
        Assert.True(made >= 2, $"{made} breathing places in four Free Metric antiphons");
    }
}
