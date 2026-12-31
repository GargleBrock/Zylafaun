using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C154 (2026-11-23): the ByLengthPitchTogether writing technique, the test program's
/// melody-as-source writing carried into the app as the second writing technique of ruling C122.
/// </summary>
public class ByLengthPitchTogetherWritingTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly long Crotchet = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);

    private static CounterpointStyleAgentDefinition Agent(WritingTechnique technique) =>
        CounterpointStyleAgentDefinition.CreateNew(
            "By length pitch together test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(StyleSettingsPresets.Palestrina)!.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.Palestrina,
            StyleYear = 1570,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = technique },
        };

    [Fact]
    public void ANewAgentWritesByRhythmFigureFirst()
    {
        Assert.Equal(WritingTechnique.ByRhythmFigureFirst, CounterpointPlanSettings.Values.PracticeDefault.WritingTechnique);
        var request = new CounterpointRequest(Agent(WritingTechnique.ByRhythmFigureFirst), 1);
        Assert.False(ByLengthPitchTogetherWriting.IsAskedFor(request));
        Assert.True(ByLengthPitchTogetherWriting.IsAskedFor(request with { Agent = Agent(WritingTechnique.ByLengthPitchTogether) }));
    }

    [Fact]
    public void TheTechniqueIsSavedWithTheAgent_AndAnOlderFileLoadsAsByRhythmFigureFirst()
    {
        var plan = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether };
        var row = CounterpointPlanSettingsDto.FromValues(plan);
        Assert.Equal("ByLengthPitchTogether", row.WritingTechnique);
        Assert.Equal(WritingTechnique.ByLengthPitchTogether, row.ToValues().WritingTechnique);
        // A file written before the field holds none; a name no build knows is not taken.
        Assert.Equal(WritingTechnique.ByRhythmFigureFirst, (row with { WritingTechnique = null }).ToValues().WritingTechnique);
        Assert.Equal(WritingTechnique.ByRhythmFigureFirst, (row with { WritingTechnique = "Unknown" }).ToValues().WritingTechnique);
        Assert.Equal(WritingTechnique.ByRhythmFigureFirst, (row with { WritingTechnique = "7" }).ToValues().WritingTechnique);
    }

    [Theory]
    [InlineData(PolyphonyMode.Dorian, ModeAmbitus.Authentic, "Dorian", 783, 13)]
    [InlineData(PolyphonyMode.Dorian, ModeAmbitus.Plagal, "Hypodorian", 887, 4)]
    [InlineData(PolyphonyMode.Phrygian, ModeAmbitus.Authentic, "Phrygian", 7, 45)]
    [InlineData(PolyphonyMode.Phrygian, ModeAmbitus.Plagal, "Hypophrygian", 53, 52)]
    [InlineData(PolyphonyMode.Lydian, ModeAmbitus.Authentic, "Lydian", 268, 93)]
    [InlineData(PolyphonyMode.Lydian, ModeAmbitus.Plagal, "Hypolydian", 813, 19)]
    [InlineData(PolyphonyMode.Mixolydian, ModeAmbitus.Authentic, "Mixolydian", 665, 87)]
    [InlineData(PolyphonyMode.Mixolydian, ModeAmbitus.Plagal, "Hypomixolydian", 212, 80)]
    public void EachOfTheEightModesHasItsOwnFittedSettings(
        PolyphonyMode mode, ModeAmbitus ambitus, string name, double suspensionPreference, double consonantFourthWeight)
    {
        Assert.Equal(name, ByLengthPitchTogetherWritingSettings.ModeName(mode, ambitus));
        Assert.Contains(name, ByLengthPitchTogetherWritingSettings.FittedModes);
        var settings = ByLengthPitchTogetherWritingSettings.For(mode, ambitus);
        Assert.Equal(suspensionPreference, settings.HeldSuspensionPreference);
        Assert.Equal(consonantFourthWeight, settings.ConsonantFourthWeight);
        // The tables by voice: the top voice, the inner voices, the bottom voice.
        Assert.Equal(3, settings.NoteLengthFactorsByVoice.Length);
        Assert.All(settings.NoteLengthFactorsByVoice, row => Assert.Equal(6, row.Length));
        Assert.Equal(3, settings.MovePricesByVoice.Length);
        Assert.All(settings.MovePricesByVoice, row => Assert.Equal(4, row.Length));
        // The values every mode shares stand in every mode's set.
        Assert.Equal(0.9, settings.HeldStepDownOnlyShare);
        Assert.Equal(4, settings.NoteLengthWeightsByPlace.Count);
        Assert.False(settings.SuspensionFiguresPlanned);
    }

    [Fact]
    public void TheEightModesAreAllThere_AndNoTwoAreTheSameSet()
    {
        var preferences = new[] { PolyphonyMode.Dorian, PolyphonyMode.Phrygian, PolyphonyMode.Lydian, PolyphonyMode.Mixolydian }
            .SelectMany(m => new[] { ModeAmbitus.Authentic, ModeAmbitus.Plagal }
                .Select(a => ByLengthPitchTogetherWritingSettings.For(m, a).HeldSuspensionPreference))
            .ToList();
        Assert.Equal(8, preferences.Distinct().Count());
    }

    /// <summary>Ruling C170 (2026-12-04): Aeolian and Ionian, each authentic and plagal, beside
    /// the eight. Each has a set of its own in the table, fitted to his movements of the mode
    /// the same day; no mode stands at another's values any more.</summary>
    [Fact]
    public void AeolianAndIonian_AuthenticAndPlagal_StandBesideTheEight()
    {
        Assert.Empty(ByLengthPitchTogetherWritingSettings.StandInValuesFrom);
        // The twelve sets are twelve different sets.
        Assert.Equal(12, ByLengthPitchTogetherWritingSettings.FittedModes
            .Select(m => string.Join(",", ByLengthPitchTogetherWritingSettings.ShippedFor(m).NoteLengthFactorsByVoice[0])).Distinct().Count());
        Assert.Equal(1372, ByLengthPitchTogetherWritingSettings.ShippedFor("Aeolian").HeldSuspensionPreference);
        Assert.Equal(98, ByLengthPitchTogetherWritingSettings.ShippedFor("Ionian").ConsonantFourthWeight);
        Assert.Equal(
            new[]
            {
                "Dorian", "Hypodorian", "Phrygian", "Hypophrygian", "Lydian", "Hypolydian", "Mixolydian", "Hypomixolydian",
                "Aeolian", "Hypoaeolian", "Ionian", "Hypoionian",
            },
            ByLengthPitchTogetherWritingSettings.FittedModes);
        Assert.Equal("Hypoaeolian", ByLengthPitchTogetherWritingSettings.ModeName(PolyphonyMode.Aeolian, ModeAmbitus.Plagal));
        Assert.Equal("Ionian", ByLengthPitchTogetherWritingSettings.ModeName(PolyphonyMode.Ionian, ModeAmbitus.Authentic));
        // Every one of the twelve has a set; a stand-in's set is its lender's, value for value.
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
            Assert.NotNull(ByLengthPitchTogetherWritingSettings.ShippedFor(mode));
        foreach (var (mode, from) in ByLengthPitchTogetherWritingSettings.StandInValuesFrom)
        {
            Assert.Contains(mode, ByLengthPitchTogetherWritingSettings.FittedModes);
            Assert.Equal(ByLengthPitchTogetherWritingSettings.ShippedFor(from), ByLengthPitchTogetherWritingSettings.ShippedFor(mode));
        }
    }

    [Theory]
    [InlineData(PolyphonyMode.Dorian, ModeAmbitus.Authentic, 1)]
    [InlineData(PolyphonyMode.Mixolydian, ModeAmbitus.Plagal, 8)]
    [InlineData(PolyphonyMode.Aeolian, ModeAmbitus.Authentic, 9)]
    [InlineData(PolyphonyMode.Aeolian, ModeAmbitus.Plagal, 10)]
    [InlineData(PolyphonyMode.Ionian, ModeAmbitus.Authentic, 11)]
    [InlineData(PolyphonyMode.Ionian, ModeAmbitus.Plagal, 12)]
    public void AModesNumberInTheCountOfTwelve_AndBack(PolyphonyMode mode, ModeAmbitus ambitus, int number)
    {
        Assert.Equal(number, PolyphonyModeSignature.NumberOf(mode, ambitus));
        Assert.Equal((mode, ambitus), PolyphonyModeSignature.OfNumber(number));
        Assert.Null(PolyphonyModeSignature.OfNumber(0));
        Assert.Null(PolyphonyModeSignature.OfNumber(13));
        Assert.Null(PolyphonyModeSignature.OfNumber(null));
    }

    [Theory]
    [InlineData(PolyphonyMode.Aeolian, 9, new[] { 0, 2, 4, 5, 7, 9, 11 })]     // A Aeolian: the white keys
    [InlineData(PolyphonyMode.Ionian, 0, new[] { 0, 2, 4, 5, 7, 9, 11 })]      // C Ionian: the white keys
    [InlineData(PolyphonyMode.Aeolian, 2, new[] { 0, 2, 4, 5, 7, 9, 10 })]     // D Aeolian: one flat
    [InlineData(PolyphonyMode.Ionian, 5, new[] { 0, 2, 4, 5, 7, 9, 10 })]      // F Ionian: one flat
    public void AeolianAndIonian_TheirCollectionIsTheDiatonicSetWithTheFinalOnItsDegree(PolyphonyMode mode, int finalPc, int[] collection)
    {
        var signature = CounterpointAgentApplication.ModeSignatureOf(mode, ModeAmbitus.Authentic, finalPc);
        var context = CounterpointRequest.ModeContextOf(signature);
        Assert.Equal(finalPc, context.Finalis % 12);
        Assert.Equal(collection, context.PitchClasses.OrderBy(x => x));
        // A melody that names the mode's number gives the same mode back, and the engine the same collection.
        var notes = new List<VoiceEvent> { new(0, Crotchet, 60 + finalPc), new(Crotchet, Crotchet, 60 + finalPc) };
        var melody = CounterpointAgentApplication.MelodyAssetOf(notes, (ulong)(2 * Crotchet), signature);
        Assert.Equal(mode == PolyphonyMode.Aeolian ? 9 : 11, melody.Mode);
        var read = ByLengthPitchTogetherWriting.ModeOf(melody, notes, asked: null);
        Assert.Equal(mode, read.Mode);
        Assert.Equal(finalPc, read.Key.TonicPitchClass);
        var engine = CounterpointAssetAdapter.ReadModeContext(melody, CounterpointRequest.DefaultModalHome);
        Assert.Equal(collection, engine.PitchClasses.OrderBy(x => x));
        Assert.Equal(mode.ToString(), CounterpointAssetAdapter.ReadModeName(melody, CounterpointRequest.DefaultModalHome)!.Value.ModeName);
    }

    [Fact]
    public void TheMelodysShortestNoteIsReadAsACrotchet_AndItsRepeatedNotesAreJoined()
    {
        long quaver = Crotchet / 2;
        // Quavers D D E, a quaver's rest, then F: the two Ds abut, the rest keeps E and F apart.
        var melody = new List<VoiceEvent>
        {
            new(0, quaver, 62), new(quaver, quaver, 62), new(2 * quaver, quaver, 64), new(4 * quaver, 2 * quaver, 65),
        };
        var (events, total) = ByLengthPitchTogetherWriting.ReadMelody(melody, (ulong)(6 * quaver), ByLengthPitchTogetherWritingSettings.Common);
        Assert.Equal(3, events.Count);
        Assert.Equal(new VoiceEvent(0, 2 * Crotchet, 62), events[0]);               // the two Ds, one minim
        Assert.Equal(new VoiceEvent(2 * Crotchet, Crotchet, 64), events[1]);        // the quaver, a crotchet
        Assert.Equal(new VoiceEvent(4 * Crotchet, 2 * Crotchet, 65), events[2]);    // after the rest, now a crotchet long
        Assert.Equal((ulong)(6 * Crotchet), total);

        // A melody whose shortest note is already a crotchet or longer keeps its lengths.
        var slow = new List<VoiceEvent> { new(0, 2 * Crotchet, 62), new(2 * Crotchet, 4 * Crotchet, 64) };
        var (kept, keptTotal) = ByLengthPitchTogetherWriting.ReadMelody(slow, (ulong)(6 * Crotchet), ByLengthPitchTogetherWritingSettings.Common);
        Assert.Equal(slow, kept);
        Assert.Equal((ulong)(6 * Crotchet), keptTotal);
    }

    [Theory]
    [InlineData(62, PolyphonyMode.Dorian)]
    [InlineData(64, PolyphonyMode.Phrygian)]
    [InlineData(65, PolyphonyMode.Lydian)]
    [InlineData(67, PolyphonyMode.Mixolydian)]
    [InlineData(69, PolyphonyMode.Aeolian)]    // ruling C170: no one of the four holds every white key on A
    [InlineData(60, PolyphonyMode.Ionian)]     // nor on C
    public void AMelodyThatNamesNoMode_TakesTheModeWhoseCollectionHoldsItsNotesOnItsLastNote(int last, PolyphonyMode expected)
    {
        // The white keys, ending on the note named: a melody drawn by hand names no mode and no final.
        var notes = new[] { 60, 62, 64, 65, 67, 69, 71, last }
            .Select((pitch, i) => new VoiceEvent(i * Crotchet, Crotchet, pitch)).ToList();
        var melody = CounterpointAgentApplication.MelodyAssetOf(notes, (ulong)(notes.Count * Crotchet),
            CounterpointAgentApplication.ModeSignatureOf(PolyphonyMode.Dorian, ModeAmbitus.Authentic, 2))
            with { Mode = null, FinalisMidi = null };
        var mode = ByLengthPitchTogetherWriting.ModeOf(melody, notes, asked: null);
        Assert.Equal(expected, mode.Mode);
        Assert.Equal(ModeAmbitus.Authentic, mode.Ambitus);
        Assert.Equal(last % 12, mode.Key.TonicPitchClass);
    }

    [Fact]
    public void AChantsOwnChurchModeAndFinalAreTheMode()
    {
        var notes = new List<VoiceEvent> { new(0, Crotchet, 64), new(Crotchet, Crotchet, 65), new(2 * Crotchet, Crotchet, 64) };
        var melody = CounterpointAgentApplication.MelodyAssetOf(notes, (ulong)(3 * Crotchet),
            CounterpointAgentApplication.ModeSignatureOf(PolyphonyMode.Dorian, ModeAmbitus.Authentic, 2))
            with { Mode = 4, FinalisMidi = 64 };   // the fourth church mode: Hypophrygian, on E
        var asked = CounterpointAgentApplication.ModeSignatureOf(PolyphonyMode.Mixolydian, ModeAmbitus.Authentic, 7);
        var mode = ByLengthPitchTogetherWriting.ModeOf(melody, notes, asked);
        Assert.Equal(PolyphonyMode.Phrygian, mode.Mode);
        Assert.Equal(ModeAmbitus.Plagal, mode.Ambitus);
        Assert.Equal(4, mode.Key.TonicPitchClass);
        // A melody naming no church mode takes the mode asked for.
        Assert.Same(asked, ByLengthPitchTogetherWriting.ModeOf(melody with { Mode = null }, notes, asked));
    }

    [Fact]
    public void TheAgentIsDeployedWithTheTechniquesOwnPlanValuesAndWeakMinimWeights()
    {
        var agent = Agent(WritingTechnique.ByLengthPitchTogether) with
        {
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with
            {
                WritingTechnique = WritingTechnique.ByLengthPitchTogether,
                SoggettoSource = SoggettoSourceApproach.CantusFirmus,
            },
            RuleWeightValues = new Dictionary<string, double>
            {
                [ModalRuleKeys.ConsonantFourth] = 1,
                ["some-other-rule"] = 42,
            },
        };
        var settings = ByLengthPitchTogetherWritingSettings.For(PolyphonyMode.Lydian, ModeAmbitus.Authentic);
        var deployed = ByLengthPitchTogetherWriting.AgentUnder(agent, settings);
        Assert.Equal(SoggettoSourceApproach.ChantParaphrase, deployed.PlanSettings!.SoggettoSource);
        // Ruling C177 (2026-12-06): the voices no longer rest until their entry; a waiting
        // voice sings on and rests before it enters for whole bars, and at the piece's first
        // section it is silent until it enters. With the old value the old plan comes back.
        Assert.True(deployed.PlanSettings.Imitation.SingThroughEntryDelay);
        Assert.True(deployed.PlanSettings.Imitation.EntryRestsOfWholeBars);
        Assert.True(deployed.PlanSettings.Imitation.OpeningVoicesSilentUntilTheyEnter);
        var asBefore = ByLengthPitchTogetherWriting.AgentUnder(agent, settings with { VoicesRestUntilTheirEntry = true });
        Assert.False(asBefore.PlanSettings!.Imitation.SingThroughEntryDelay);
        Assert.False(asBefore.PlanSettings.Imitation.EntryRestsOfWholeBars);
        Assert.Equal(93, deployed.RuleWeightValues[ModalRuleKeys.ConsonantFourth]);
        Assert.Equal(54, deployed.RuleWeightValues[ModalRuleKeys.PassingCrotchetOnWeakMinim]);
        Assert.Equal(75, deployed.RuleWeightValues[ModalRuleKeys.AscendingPassingMinim]);
        Assert.Equal(42, deployed.RuleWeightValues["some-other-rule"]);
        // The agent given is not changed.
        Assert.Equal(1, agent.RuleWeightValues[ModalRuleKeys.ConsonantFourth]);
        Assert.Equal(SoggettoSourceApproach.CantusFirmus, agent.PlanSettings!.SoggettoSource);
    }

    [Fact]
    public void TheSettingsAreInForceForOneCompositionOnly()
    {
        Assert.Null(ByLengthPitchTogetherWriting.InForce);
        var settings = ByLengthPitchTogetherWritingSettings.For(PolyphonyMode.Phrygian, ModeAmbitus.Plagal);
        var seams = Zylafaun.Services.Generators.Counterpoint.Texture.SeamPlannerOptions.PracticeDefault;
        using (ByLengthPitchTogetherWriting.PutInForce(settings))
        {
            Assert.Same(settings, ByLengthPitchTogetherWriting.InForce);
            Assert.NotNull(JointVoiceSearchEngine.ProbeNoteLengths);
            Assert.NotNull(JointVoiceSearchEngine.ProbeBarRhythms);
            Assert.NotNull(MultiVoiceComposer.ProbeChantLedPlan);
            Assert.Equal(0.9, JointVoiceSearchEngine.ProbeHeldStepDownOnlyShare);
            Assert.Equal(settings.MovePrices, JointVoiceSearchEngine.ProbeMovePrices);
            Assert.True(GrammarParser.ProbeUpperNeighbourRefused);
            // A semitone, a whole tone, a fourth, a tritone, a minor seventh, a major seventh.
            var notDown = JointVoiceSearchEngine.ProbeStruckOverHeldNotDownPrice!;
            Assert.Equal(new double[] { 0, 1800, 900, 0, 0, 1800, 3600, 0, 0, 0, 3600, 3600 }, notDown);
            var under = ByLengthPitchTogetherWriting.SeamOptionsOver(seams);
            // Ruling C177 (2026-12-06): 1 and 8 (they were 0.9 and 6).
            Assert.Equal(1, under.RestRate);
            Assert.Equal(8, under.RestExtensionGivenNotes);
            // Rulings C174 to C176: the three new values reach the search.
            Assert.True(JointVoiceSearchEngine.ProbeClosingOnHeldToneRefused);
            Assert.True(JointVoiceSearchEngine.ProbeLastNoteBeforeRestWhole);
            Assert.Equal(800, JointVoiceSearchEngine.ProbeIncompleteTriadPrice);
            Assert.Equal(1000, JointVoiceSearchEngine.ProbeCompleteTriadStrength);   // C199; Palestrina since C203's first amendment
            Assert.Equal((0.0, 0.0), (JointVoiceSearchEngine.ProbeVoiceCrossingPrice, JointVoiceSearchEngine.ProbeMinorTriadPrice));   // C200
            Assert.Null(JointVoiceSearchEngine.ProbeRootMovePrices);
        }
        // Ruling C221 (2026-12-31): the four shares for the lowest voice's passing crotchets reach
        // the search, each in its place, and nothing is left standing afterwards.
        using (ByLengthPitchTogetherWriting.PutInForce(settings with
        {
            LowestFallingCrotchetDissonantWithAllOnTheSecondWithheldShare = 0.1,
            LowestFallingCrotchetDissonantWithAllOnTheFourthWithheldShare = 0.2,
            LowestStepIntoUnisonAfterTheSecondCrotchetWithheldShare = 0.3,
            LowestStepIntoUnisonAfterTheFourthCrotchetWithheldShare = 0.4,
        }))
        {
            Assert.Equal((0.1, 0.2), JointVoiceSearchEngine.ProbeLowestFallingCrotchetDissonantWithAllWithheld);
            Assert.Equal((0.3, 0.4), JointVoiceSearchEngine.ProbeLowestStepIntoUnisonWithheld);
        }
        Assert.Equal((0.0, 0.0), JointVoiceSearchEngine.ProbeLowestFallingCrotchetDissonantWithAllWithheld);
        Assert.Equal((0.0, 0.0), JointVoiceSearchEngine.ProbeLowestStepIntoUnisonWithheld);
        Assert.Null(ByLengthPitchTogetherWriting.InForce);
        Assert.Null(JointVoiceSearchEngine.ProbeNoteLengths);
        Assert.Null(JointVoiceSearchEngine.ProbeBarRhythms);
        Assert.Null(MultiVoiceComposer.ProbeChantLedPlan);
        Assert.Null(MultiVoiceComposer.ProbeScaffoldReplace);
        Assert.Equal(0, JointVoiceSearchEngine.ProbeHeldStepDownOnlyShare);
        Assert.Null(JointVoiceSearchEngine.ProbeMovePrices);
        Assert.False(GrammarParser.ProbeUpperNeighbourRefused);
        Assert.Null(JointVoiceSearchEngine.ProbeStruckOverHeldNotDownPrice);
        Assert.False(JointVoiceSearchEngine.ProbeClosingOnHeldToneRefused);
        Assert.False(JointVoiceSearchEngine.ProbeLastNoteBeforeRestWhole);
        Assert.Equal(0, JointVoiceSearchEngine.ProbeIncompleteTriadPrice);
        // Ruling C199: Lassus does, and nothing is left standing after his piece.
        var lassus = ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian", Zylafaun.Services.Styles.StyleLibrary.Lassus);
        using (ByLengthPitchTogetherWriting.PutInForce(lassus))
        {
            Assert.Equal(lassus.CompleteTriadStrength, JointVoiceSearchEngine.ProbeCompleteTriadStrength);
            Assert.Equal(lassus.VoiceCrossingPrice, JointVoiceSearchEngine.ProbeVoiceCrossingPrice);
            Assert.Equal(lassus.MinorTriadPrice, JointVoiceSearchEngine.ProbeMinorTriadPrice);
            // By the semitones the root rises: 5 = falls a fifth, 7 = rises a fifth, 6 = a tritone.
            var moves = JointVoiceSearchEngine.ProbeRootMovePrices!;
            Assert.Equal((lassus.RootMovePrices.FallsAFifth, lassus.RootMovePrices.RisesAFifth, lassus.RootMovePrices.MovesATritone, 0.0),
                (moves[5], moves[7], moves[6], moves[0]));
        }
        Assert.Equal(0, JointVoiceSearchEngine.ProbeCompleteTriadStrength);
        Assert.Equal((0.0, 0.0), (JointVoiceSearchEngine.ProbeVoiceCrossingPrice, JointVoiceSearchEngine.ProbeMinorTriadPrice));
        Assert.Null(JointVoiceSearchEngine.ProbeRootMovePrices);
        Assert.Same(seams, ByLengthPitchTogetherWriting.SeamOptionsOver(seams));
    }

    // ── Ruling C168 (2026-12-04): the agent applied to a span of a score that holds a melody. ──

    /// <summary>The n-th surface channel's index, in score order.</summary>
    private static int Ch(Composition score, int n) => score.GetSurfaceChannelsByScoreOrder().ElementAt(n).ChannelIndex;

    /// <summary>A 4/4 score of <paramref name="bars"/> bars with two staves, its idiom naming D Dorian.</summary>
    private static Composition DorianScore(int bars, int staves = 2)
    {
        var score = new Composition(surfaceChannelCount: staves, initialMeasureCount: bars);
        var record = score.Idioms[0];
        record.Name = "Modal";
        record.Idiom = Zylafaun.Models.Pitch.IdiomDefaults.DefaultCMajorLike();
        record.StyleName = "Palestrina";
        var attribute = new Zylafaun.Models.Sketch.ZyAttribute { Name = "Mode", AttributeType = Zylafaun.Models.Sketch.AttributeType.Idiomatic };
        attribute.Atoms.Add(new Zylafaun.Models.Sketch.Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Dorian" });
        attribute.Atoms.Add(new Zylafaun.Models.Sketch.Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = "62" });
        record.Attributes.TryAdd(attribute);
        return score;
    }

    /// <summary>The notes put on a staff from the start of <paramref name="firstBar"/> (1-based),
    /// a note that crosses a bar line as tied notes, the rest of the staff rests.</summary>
    private static void PutNotes(Composition score, int channel, int firstBar, IEnumerable<VoiceEvent> notes, int transpose = 0)
    {
        ulong origin = score.GetMeasure(firstBar)!.StartTime;
        var placed = notes
            .Select(e => e with { StartChronons = e.StartChronons + (long)origin, Pitch = e.Pitch + transpose })
            .ToList();
        PieceAssembler.ReplaceRange(score, channel, placed, 0UL, (ulong)score.Measures.Count * W);
    }

    /// <summary>Palestrina's tenor of the Benedictus of Missa Gia fu chi m'ebbe cara at half its
    /// lengths: 36 notes in ten measures, two runs of eighth notes, a G sharp and a C sharp.
    /// The melody of the listening pieces he passed on 2026-12-03.</summary>
    private static List<VoiceEvent> TenorWithRunsOfEighthNotes() => InEighthNotes(
        (0, 4, 62), (4, 4, 62), (8, 4, 62), (18, 2, 60), (20, 2, 60), (22, 2, 60), (24, 1, 62), (25, 1, 64), (26, 1, 65),
        (27, 1, 64), (28, 1, 62), (29, 1, 60), (30, 1, 59), (31, 1, 57), (32, 2, 55), (34, 4, 57), (38, 2, 56), (40, 2, 57),
        (42, 2, 64), (44, 2, 64), (46, 2, 64), (48, 1, 65), (49, 1, 67), (50, 1, 69), (51, 1, 67), (52, 1, 65), (53, 1, 64),
        (54, 1, 62), (55, 1, 60), (56, 4, 62), (60, 3, 67), (63, 1, 65), (64, 2, 64), (66, 4, 62), (70, 2, 61), (72, 8, 62));

    /// <summary>A second line under that tenor, consonant with it (a voice generated against it
    /// on 2026-12-03), for a span whose second staff holds notes too.</summary>
    private static List<VoiceEvent> LineUnderTheTenor() => InEighthNotes(
        (0, 8, 55), (8, 4, 57), (12, 6, 59), (18, 2, 57), (20, 4, 64), (28, 4, 59), (32, 4, 64), (36, 4, 64), (40, 4, 64),
        (44, 8, 57), (52, 8, 62), (60, 4, 59), (64, 4, 55), (68, 4, 57), (72, 8, 50));

    private static List<VoiceEvent> InEighthNotes(params (int Start, int Length, int Pitch)[] notes)
        => notes.Select(n => new VoiceEvent(n.Start * (Crotchet / 2), n.Length * (Crotchet / 2), n.Pitch)).ToList();

    /// <summary>The agent applied over measures 3 to 12 of a fresh score whose first staff holds
    /// the tenor from measure 3 and, where asked, whose second staff holds the line under it.</summary>
    private static (Composition Score, CounterpointAgentApplication.Outcome Outcome) ApplyOverTheTenor(long seed, bool secondStaff)
    {
        var score = DorianScore(14);
        PutNotes(score, Ch(score, 0), 3, TenorWithRunsOfEighthNotes());
        if (secondStaff) PutNotes(score, Ch(score, 1), 3, LineUnderTheTenor());
        var outcome = CounterpointAgentApplication.Apply(
            score, new ChrononSpan(2 * W, 10 * W), Agent(WritingTechnique.ByLengthPitchTogether), seed,
            melodyChannel: Ch(score, 0),
            timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(120), _ => false), captureAnnotations: false);
        return (score, outcome);
    }

    [Fact]
    public void OverASpanOfAScore_TheMelodyStandingThereSounds_AndTheGeneratedVoicesGoOnNewStaves()
    {
        var span = new ChrononSpan(2 * W, 10 * W);
        var melody = TenorWithRunsOfEighthNotes();
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var (score, outcome) = ApplyOverTheTenor(seed: 4, secondStaff: false);
            Assert.True(outcome.Success, outcome.Message);
            Assert.Equal("D Dorian (authentic)", outcome.Mode!.LaneName);
            // The melody's staff is as it was, note for note; it is not placed a second time.
            Assert.Equal(melody, CounterpointAgentApplication.EventsIn(score, Ch(score, 0), span));
            Assert.Empty(NotesOn(score, Ch(score, 1)));
            // Three generated voices, each on a new staff, inside the span, ending with the melody.
            Assert.Equal(3, outcome.ChannelsWritten!.Count);
            Assert.Equal(5, score.GetSurfaceChannelsByScoreOrder().Count());
            var generated = outcome.ChannelsWritten.Select(c => CounterpointAgentApplication.EventsIn(score, c, span)).ToList();
            foreach (int channel in outcome.ChannelsWritten)
            {
                var notes = NotesOn(score, channel);
                Assert.NotEmpty(notes);
                Assert.All(notes, n => Assert.InRange(n.Start, span.Start, span.Start + span.Duration - 1));
                Assert.All(notes, n => Assert.True(n.Start + n.Length <= span.Start + span.Duration));
            }
            Assert.All(generated, voice => Assert.NotEqual(melody, voice));
            // The melody SOUNDS: it is the piece's cantus line, every note as it stands in the
            // score, and no voice is generated in its place (in an Audit, where the melody is
            // not heard, a fourth voice is generated there).
            var piece = outcome.Deployment!.Piece!;
            Assert.Equal(3, piece.Voices.Count);
            Assert.Equal(
                melody.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)),
                piece.CantusFirmus.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)));
            // The passage was scouted before anything was generated: eighth notes among quarter
            // and half notes, the limit a quarter note, one stretch.
            var scouting = ByLengthPitchTogetherWriting.LastScouting;
            Assert.NotNull(scouting);
            Assert.False(scouting!.AsNow);
            Assert.Equal(PassageScout.Crotchet, Assert.Single(scouting.Stretches).Limit);
            // Nothing of the technique is left in force.
            Assert.Null(ByLengthPitchTogetherWriting.InForce);

            // The same seed over the same span generates the same notes.
            var (again, second) = ApplyOverTheTenor(seed: 4, secondStaff: false);
            Assert.True(second.Success, second.Message);
            for (int v = 0; v < generated.Count; v++)
                Assert.Equal(generated[v], CounterpointAgentApplication.EventsIn(again, second.ChannelsWritten![v], span));
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling D560 (his "1", 2026-12-04): with a staff chosen for each generated voice,
    /// the same seed writes the same notes, into those staves, and makes no staff.</summary>
    [Fact]
    public void OverASpanOfAScore_TheGeneratedVoicesGoIntoTheStavesChosen_TheSameNotes()
    {
        var span = new ChrononSpan(2 * W, 10 * W);
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var (newStaves, before) = ApplyOverTheTenor(seed: 4, secondStaff: false);
            Assert.True(before.Success, before.Message);

            // Five staves, the melody on the third; the voices above on the first two, the one
            // below on the fourth; the fifth is left alone.
            var score = DorianScore(14, staves: 5);
            PutNotes(score, Ch(score, 2), 3, TenorWithRunsOfEighthNotes());
            var agent = Agent(WritingTechnique.ByLengthPitchTogether);
            var voices = CounterpointAgentApplication.GeneratedVoicesOf(agent);
            Assert.Equal(new[] { "Free voice 2 (above)", "Free voice 1 (above)", "Free voice 1 (below)" },
                voices.Select(v => v.Name));
            var staves = new[] { Ch(score, 0), Ch(score, 1), Ch(score, 3) }
                .Select((c, i) => new CounterpointAgentApplication.VoiceStaff(voices[i], c)).ToList();
            var outcome = CounterpointAgentApplication.Apply(
                score, span, agent, seed: 4, melodyChannel: Ch(score, 2),
                timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(120), _ => false), captureAnnotations: false,
                voiceStaves: staves);

            Assert.True(outcome.Success, outcome.Message);
            Assert.Equal(5, score.GetSurfaceChannelsByScoreOrder().Count());
            Assert.Empty(NotesOn(score, Ch(score, 4)));
            var piece = before.Deployment!.Piece!;
            for (int k = 0; k < piece.Voices.Count; k++)
            {
                int chosen = staves.Single(s => s.Voice.Is(piece.Voices[k])).Channel;
                Assert.Equal(CounterpointAgentApplication.EventsIn(newStaves, before.ChannelsWritten![k], span),
                    CounterpointAgentApplication.EventsIn(score, chosen, span));
            }
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Seed 43 (14 until ruling C192 of 2026-12-19, 30 until ruling C203's first
    /// amendment and 16 until ruling C205, both of 2026-12-25). The seed is chosen by measurement: over
    /// seeds 1 to 128, 33, 43, 81, 101 and 103 meet what is asserted here (2026-12-25). Around two
    /// melodies that both move in eighth notes few pieces are finished: 21 of 256 seeds, 22 before
    /// ruling C205.</summary>
    [Fact]
    public void OverASpanOfAScore_NotesOnAnotherStaffAreHeardAndLeftAlone() => TheOtherStaffIsHeard(seed: 43);

    internal static void TheOtherStaffIsHeard(long seed)
    {
        var span = new ChrononSpan(2 * W, 10 * W);
        var melody = TenorWithRunsOfEighthNotes();
        var under = LineUnderTheTenor();
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var (score, outcome) = ApplyOverTheTenor(seed, secondStaff: true);
            Assert.True(outcome.Success, outcome.Message);
            // Both staves are as they were.
            Assert.Equal(melody, CounterpointAgentApplication.EventsIn(score, Ch(score, 0), span));
            Assert.Equal(under, CounterpointAgentApplication.EventsIn(score, Ch(score, 1), span));
            Assert.Equal(3, outcome.ChannelsWritten!.Count);
            var generated = outcome.ChannelsWritten.Select(c => CounterpointAgentApplication.EventsIn(score, c, span)).ToList();
            Assert.All(generated, voice => Assert.NotEmpty(voice));
            // Both staves were scouted together as given melodies of the passage (C165 fifth
            // amendment): 36 and 15 notes in one stretch.
            Assert.Equal(51, Assert.Single(ByLengthPitchTogetherWriting.LastScouting!.Stretches).GivenNotes);

            // The other staff is heard: without it the same seed generates other notes.
            var (alone, without) = ApplyOverTheTenor(seed, secondStaff: false);
            Assert.True(without.Success, without.Message);
            Assert.NotEqual(
                generated.SelectMany(v => v).ToList(),
                without.ChannelsWritten!.SelectMany(c => CounterpointAgentApplication.EventsIn(alone, c, span)).ToList());
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    private static List<(ulong Start, ulong Length, int Pitch)> NotesOn(Composition score, int channel) => score.Measures
        .Select(m => m.GetChannelBar(channel))
        .Where(b => b is not null)
        .SelectMany(b => b!.Events.OfType<ZyNote>())
        .OrderBy(n => n.AbsoluteStartTime)
        .Select(n => (n.AbsoluteStartTime, n.MetricChronons ?? 0UL, n.MidiNoteNum))
        .ToList();

    [Fact]
    public void OverASpanOfAScore_WithNoNoteInTheSpan_NothingIsWritten()
    {
        var score = DorianScore(8);
        var prepared = CounterpointAgentApplication.Prepare(
            score, new ChrononSpan(0, 8 * W), Agent(WritingTechnique.ByLengthPitchTogether), seed: 3);
        Assert.Null(prepared.Request);
        Assert.Contains("No channel holds a note in the span", prepared.Message);

        // A request with a span built by hand, which does not say its melody stands in the score, is refused.
        var melody = CounterpointAgentApplication.MelodyAssetOf(
            new List<VoiceEvent> { new(0, (long)W, 62), new((long)W, (long)W, 64) }, 2 * W,
            CounterpointAgentApplication.ModeSignatureOf(PolyphonyMode.Dorian, ModeAmbitus.Authentic, 2));
        var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(),
            new CounterpointRequest(Agent(WritingTechnique.ByLengthPitchTogether), 3, GivenMelody: melody, Span: new ChrononSpan(0, 8 * W)));
        Assert.False(result.Success);
        Assert.Equal(ByLengthPitchTogetherWriting.SpanWithoutAStandingMelody, result.Message);
    }

    [Fact]
    public void OverASpanOfAScore_TheRequestSaysTheMelodyStandsInTheScore_AndCarriesTheScouting()
    {
        var score = DorianScore(26);
        PutNotes(score, Ch(score, 0), 3, DorianMelody(), transpose: -12);
        var span = new ChrononSpan(2 * W, 23 * W);
        // The agent's Soggetto source is Chant paraphrase (the starting value) and a melody asset is
        // named: under this technique neither is read, the span's melody is the given melody.
        var named = CounterpointAgentApplication.MelodyAssetOf(
            new List<VoiceEvent> { new(0, (long)W, 62) }, W,
            CounterpointAgentApplication.ModeSignatureOf(PolyphonyMode.Dorian, ModeAmbitus.Authentic, 2), "Named asset");
        var prepared = CounterpointAgentApplication.Prepare(
            score, span, Agent(WritingTechnique.ByLengthPitchTogether), seed: 3, soggettoAsset: named);
        Assert.NotNull(prepared.Request);
        Assert.True(prepared.Request!.GivenMelodyStandsInTheScore);
        Assert.Equal(Ch(score, 0), prepared.MelodyChannel);
        Assert.Null(prepared.Request.StandingMaterial);
        Assert.Equal(DorianMelody().Count, MultiVoiceComposer.ReadCfEvents(prepared.Request.GivenMelody!).Count);
        // The passage was scouted once, here: minims and crotchets on the beat, the limit a crotchet.
        var scouting = prepared.Request.Scouting;
        Assert.NotNull(scouting);
        Assert.True(scouting!.AsNow);
        Assert.Equal(PassageScout.Crotchet, Assert.Single(scouting.MelodyLimits));

        // The first technique's request is as it was: no mark, no scouting.
        var first = CounterpointAgentApplication.Prepare(
            score, span, Agent(WritingTechnique.ByRhythmFigureFirst), seed: 3);
        Assert.False(first.Request!.GivenMelodyStandsInTheScore);
        Assert.Null(first.Request.Scouting);
    }

    [Fact]
    public void ARestIsPutToTheUserWithItsPlaceInTheScore_Once()
    {
        long quaver = Crotchet / 2;
        // A melody mostly in quavers (the limit a quaver) off the chant's lengths, with a rest of a
        // whole note's equivalent (four quavers) from the third beat of measure 4 of the score.
        var notes = new List<VoiceEvent>();
        for (int i = 0; i < 12; i++) notes.Add(new VoiceEvent(i * quaver, quaver, 62 + (i % 3)));
        notes[11] = notes[11] with { LengthChronons = quaver / 2 };
        notes.Add(new VoiceEvent(12 * quaver, quaver, 62));        // ends at 13 quavers; the rest follows
        for (int i = 0; i < 8; i++) notes.Add(new VoiceEvent((20 + i) * quaver, quaver, 64 - (i % 3)));
        var score = DorianScore(10);
        // From the start of measure 3: the melody rests from 13 quavers on, measure 4, beat 3.5.
        PutNotes(score, Ch(score, 0), 3, notes);
        var asked = new List<GivenMelodyRest>();
        var before = ByLengthPitchTogetherWriting.AskAboutRest;
        try
        {
            ByLengthPitchTogetherWriting.AskAboutRest = rest =>
            {
                // Only a melody standing in a score carries its place there (another test's
                // composition may reach this hook while it is set).
                if (rest.PlaceInTheScore is not null) asked.Add(rest);
                return new GivenMelodyRestAnswer(GivenMelodyRestChoice.SoundsThrough, AskEachTime: true);
            };
            var prepared = CounterpointAgentApplication.Prepare(
                score, new ChrononSpan(2 * W, 6 * W), Agent(WritingTechnique.ByLengthPitchTogether), seed: 3);
            Assert.NotNull(prepared.Request);
            var rest = Assert.Single(asked);
            Assert.Equal("measure 4, beat 3.5", rest.PlaceInTheScore);
            Assert.Equal(1, prepared.Request!.Scouting!.TimesAsked);
        }
        finally
        {
            ByLengthPitchTogetherWriting.AskAboutRest = before;
        }
    }

    /// <summary>A melody in D Dorian, three phrases with a bar's rest between them, each
    /// ending by step on a note the mode closes on (D, A, D). Lengths in crotchets.</summary>
    private static List<VoiceEvent> DorianMelody()
    {
        (int Pitch, int Crotchets)[] notes =
        {
            (62, 2), (65, 2), (67, 2), (69, 2), (69, 1), (67, 1), (65, 2), (64, 2), (65, 1), (67, 1),
            (69, 2), (67, 2), (65, 2), (64, 2), (62, 4), (-1, 4),
            (69, 2), (72, 2), (71, 2), (69, 2), (67, 2), (65, 2), (67, 2), (69, 2), (71, 1), (72, 1), (74, 2),
            (72, 2), (71, 2), (69, 4), (-1, 4),
            (65, 2), (67, 2), (69, 2), (65, 2), (64, 2), (62, 2), (64, 2), (65, 2), (67, 2), (65, 2), (64, 4), (62, 4),
        };
        var events = new List<VoiceEvent>();
        long at = 0;
        foreach (var (pitch, crotchets) in notes)
        {
            if (pitch >= 0) events.Add(new VoiceEvent(at, crotchets * Crotchet, pitch));
            at += crotchets * Crotchet;
        }
        return events;
    }

    [Fact]
    public void AGivenMelodyIsWrittenByLengthPitchTogether_TheMelodyNotHeard_TheSamePieceEveryTime()
    {
        var notes = DorianMelody();
        ulong extent = (ulong)notes.Max(e => e.StartChronons + e.LengthChronons);
        var melody = CounterpointAgentApplication.MelodyAssetOf(notes, extent,
            CounterpointAgentApplication.ModeSignatureOf(PolyphonyMode.Dorian, ModeAmbitus.Authentic, 2), "Dorian test melody");
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            CounterpointAgentDeployment.DeploymentResult Compose() => CounterpointAgentDeployment.Deploy(
                new InMemoryBlackboard(),
                new CounterpointRequest(Agent(WritingTechnique.ByLengthPitchTogether), Seed: 5, GivenMelody: melody,
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(120), _ => false),
                    CaptureAnnotations: false));
            var first = Compose();
            Assert.True(first.Success, first.Message);
            Assert.NotNull(first.Piece);
            // Four voices: the three free voices and the voice composed in the cantus's place.
            Assert.Equal(3, first.Piece!.Voices.Count);
            Assert.NotEmpty(first.Piece.CantusFirmus);
            var all = first.Piece.Voices.Select(v => (IReadOnlyList<VoiceEvent>)v.Events)
                .Append(first.Piece.CantusFirmus).ToList();
            // The melody is not heard: no voice of the piece is the melody's notes.
            Assert.All(all, voice => Assert.False(
                voice.Select(e => (e.StartChronons, e.Pitch)).SequenceEqual(notes.Select(e => (e.StartChronons, e.Pitch)))));
            // ByLengthPitchTogether: no note shorter than a crotchet, every note on the crotchet lattice.
            Assert.All(all.SelectMany(v => v), e =>
            {
                Assert.True(e.LengthChronons >= Crotchet);
                Assert.Equal(0, e.StartChronons % Crotchet);
            });
            // The caller is handed back the melody it gave, and nothing of the technique is left in force.
            Assert.Same(melody, first.CantusFirmusUsed);
            Assert.False(first.CantusFirmusWasCommissioned);
            Assert.Null(ByLengthPitchTogetherWriting.InForce);
            Assert.Null(JointVoiceSearchEngine.ProbeNoteLengths);

            var second = Compose();
            Assert.True(second.Success, second.Message);
            for (int v = 0; v < first.Piece.Voices.Count; v++)
                Assert.Equal(first.Piece.Voices[v].Events, second.Piece!.Voices[v].Events);
            Assert.Equal(first.Piece.CantusFirmus, second.Piece!.CantusFirmus);
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>C154 third amendment (2026-12-13, his "yes, start new agents with By length
    /// pitch together"): the values a new agent starts with hold that technique and are the
    /// practice defaults in everything else; the practice defaults themselves, which an agent
    /// with no plan values of its own composes with, keep the first technique.</summary>
    [Fact]
    public void ANewAgentStartsWithByLengthPitchTogether()
    {
        var start = CounterpointPlanSettings.Values.NewAgentStart;
        Assert.Equal(WritingTechnique.ByLengthPitchTogether, start.WritingTechnique);
        Assert.Equal(WritingTechnique.ByRhythmFigureFirst, CounterpointPlanSettings.Values.PracticeDefault.WritingTechnique);
        Assert.Equal(CounterpointPlanSettings.Values.PracticeDefault,
            start with { WritingTechnique = WritingTechnique.ByRhythmFigureFirst });
    }
}
