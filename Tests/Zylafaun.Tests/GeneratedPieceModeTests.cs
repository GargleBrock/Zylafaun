using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Models.Sketch;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// D408 ninth amendment (2026-12-12, his "yes, put it on every staff"): the mode the
/// Counterpoint agent generates in stands as a key-signature marker on every pitched staff of
/// what it generates, authentic or plagal as the agent read it.
/// </summary>
public class GeneratedPieceModeTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static MelodyAsset Melody(int? finalis = null, int? mode = null) => new()
    {
        Bars = ImmutableArray<ChannelBar>.Empty,
        ResourceNameId = "generated-piece-mode-test",
        FinalisMidi = finalis,
        Mode = mode,
    };

    private static IdiomSignature? SignatureOn(Composition piece, int channel, ulong at)
        => (piece.ChannelKeySignatureAt(channel, at) ?? piece.RootKeySignatureAt(at))?.Signature;

    [Theory]
    [InlineData(1, ModeAmbitus.Authentic)]
    [InlineData(2, ModeAmbitus.Plagal)]
    public void AMelodyNamingItsFinalAndModeNumber_GivesTheModeAndItsForm(int number, ModeAmbitus ambitus)
    {
        // The mode asked of the agent is not read where the melody names its own.
        var asked = CounterpointAgentApplication.ModeSignatureOf(PolyphonyMode.Ionian, ModeAmbitus.Authentic, 0);
        var signature = GeneratedPieceMode.SignatureFor(asked, Melody(62, number), ("D", "Dorian"));
        Assert.Equal(new ChantModeSignature(1, 0, ChantMode.Dorian, ambitus), signature);
    }

    [Fact]
    public void AMelodyNamingNoMode_TakesTheModeAsked_PlagalIncluded()
    {
        var asked = CounterpointAgentApplication.ModeSignatureOf(PolyphonyMode.Aeolian, ModeAmbitus.Plagal, 9);
        var signature = GeneratedPieceMode.SignatureFor(asked, Melody(finalis: 69), ("A", "Ionian"));
        Assert.Equal(new GlareanModeSignature(5, 0, GlareanMode.Aeolian, ModeAmbitus.Plagal), signature);
    }

    [Fact]
    public void WithNeither_TheDeclaredModeStands_Authentic_AndAModeWithNoLetterGivesNone()
    {
        Assert.Equal(new GlareanModeSignature(0, 0, GlareanMode.Ionian, ModeAmbitus.Authentic),
            GeneratedPieceMode.SignatureFor(null, Melody(), ("C", "Ionian")));
        Assert.Equal(new ChantModeSignature(4, 0, ChantMode.Dorian, ModeAmbitus.Authentic),
            GeneratedPieceMode.SignatureFor(null, Melody(), ("G", "Dorian")));
        Assert.Null(GeneratedPieceMode.SignatureFor(null, Melody(), ("B", "Locrian")));
    }

    [Fact]
    public void TheModeGoesOnEveryPitchedStaff_Once()
    {
        var piece = new Composition(surfaceChannelCount: 4, initialMeasureCount: 3);
        var staves = ModalStaves.PitchedStaves(piece);
        Assert.Equal(4, staves.Count);
        var hypoionian = new GlareanModeSignature(0, 0, GlareanMode.Ionian, ModeAmbitus.Plagal);

        Assert.Equal(4, GeneratedPieceMode.PutOnEveryStaff(piece, hypoionian));
        Assert.All(staves, ch => Assert.Equal(hypoionian, SignatureOn(piece, ch, 0)));
        // Again: it governs already, nothing is written; no mode, nothing.
        Assert.Equal(0, GeneratedPieceMode.PutOnEveryStaff(piece, hypoionian));
        Assert.Equal(0, GeneratedPieceMode.PutOnEveryStaff(piece, null));
    }

    [Fact]
    public void AStaffAddedLater_TakesTheModeItsFellowsStandIn()
    {
        var piece = new Composition(surfaceChannelCount: 3, initialMeasureCount: 2);
        var staves = ModalStaves.PitchedStaves(piece);
        var phrygian = new ChantModeSignature(2, 0, ChantMode.Phrygian, ModeAmbitus.Authentic);
        Assert.Equal(0, GeneratedPieceMode.ShareTheModeStandingAtTheStart(piece));

        MarkerPlacement.PlaceMarker(piece.Measures, 0, new ZyKeySignature(phrygian, 0, staves[0]), staves[0]);
        Assert.Equal(2, GeneratedPieceMode.ShareTheModeStandingAtTheStart(piece));
        Assert.All(staves, ch => Assert.Equal(phrygian, SignatureOn(piece, ch, 0)));
    }

    [Fact]
    public void APieceTheAgentGenerates_CarriesItsModeOnEveryStaffAtBarOne()
    {
        var cf = StoreCfTestSource.FirstWellFormedMetricCf();
        if (cf is null) return; // no local store: self-skip, as the deployment tests do

        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Mode letter test agent", new List<TextureUnitEntry> { new("organum-a", 1.0) });
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, 424242, cf, new GregorianCantusFirmusCommissioner());
        Assert.True(result.Success, result.Message);

        var piece = result.Assembled!.Composition;
        var declared = CounterpointAssetAdapter.ReadModeName(cf, CounterpointRequest.DefaultModalHome)!.Value;
        var expected = GeneratedPieceMode.SignatureFor(null, cf, declared);
        Assert.NotNull(expected);
        Assert.Equal(declared.ModeName, piece.Definition!.KeyMode);
        var staves = ModalStaves.PitchedStaves(piece);
        Assert.True(staves.Count >= 2, "the melody's staff and the generated voice's");
        Assert.All(staves, ch => Assert.Equal(expected, SignatureOn(piece, ch, 0)));
    }

    /// <summary>The agent applied over bars 3 to 11. A score standing in no key takes the mode
    /// from bar 1, so the letter opens every staff; one with a key before the span takes it at
    /// the span's start and keeps what stood before.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheAgentAppliedOverASpan_PutsTheModeOnEveryStaff(bool aKeyStandsBeforeTheSpan)
    {
        // The melody in bars 3 to 11 of the first staff; the score's idiom names Hypodorian on D.
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 12);
        var cMajor = new TonalKeySignature(new KeySignature(0, "Major"));
        if (aKeyStandsBeforeTheSpan)
        {
            int first = ModalStaves.PitchedStaves(score)[0];
            MarkerPlacement.PlaceMarker(score.Measures, 0, new ZyKeySignature(cMajor, 0, first), first);
        }
        var record = score.Idioms[0];
        record.Name = "Modal";
        record.Idiom = IdiomDefaults.DefaultCMajorLike();
        record.StyleName = "Late Renaissance polyphony";
        var attribute = new ZyAttribute { Name = "Mode", AttributeType = AttributeType.Idiomatic };
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Hypodorian" });
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = "62" });
        record.Attributes.TryAdd(attribute);

        int melodyStaff = score.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;
        int[] pitches = { 62, 65, 64, 62, 0, 65, 67, 64, 62 };
        for (int i = 0; i < pitches.Length; i++)
        {
            if (pitches[i] == 0) continue; // a bar's rest between the two phrases
            var measure = score.GetMeasure(3 + i)!;
            var note = new ZyNote(0UL, W, pitches[i], velocity: 90, channel: melodyStaff, sourceKind: EventSourceKind.User)
            {
                AbsoluteStartTime = measure.StartTime,
                MetricChronons = W,
                MeasureNumber = measure.MeasureNumber,
            };
            measure.GetChannelBar(melodyStaff)!.AddEvent(note, score);
        }

        var agent = CounterpointStyleAgentDefinition.CreateNew(
                "Mode letter span agent",
                new List<TextureUnitEntry> { new("organum-a", 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 0) })
            with
            {
                StyleLabel = "Late Renaissance polyphony",
                StyleYear = 1570,
                RealizationManner = "StyleApproximation",
                PlanSettings = CounterpointPlanSettings.Values.PracticeDefault
                    with { SubjectSource = SubjectSourceApproach.CantusFirmus },
            };
        var span = new ChrononSpan(2 * W, 9 * W);
        var outcome = CounterpointAgentApplication.Apply(score, span, agent, seed: 7);
        Assert.True(outcome.Success, outcome.Message);

        var hypodorian = new ChantModeSignature(1, 0, ChantMode.Dorian, ModeAmbitus.Plagal);
        var staves = ModalStaves.PitchedStaves(score);
        Assert.Equal(3, staves.Count); // the two the score had and the generated voice's
        Assert.All(staves, ch => Assert.Equal(hypodorian, SignatureOn(score, ch, span.Start)));
        if (aKeyStandsBeforeTheSpan)
        {
            // Bar 1 is as it stood: the first staff in C major, the others in no key.
            Assert.Equal(cMajor, SignatureOn(score, staves[0], 0));
            Assert.All(staves.Skip(1), ch => Assert.Null(SignatureOn(score, ch, 0)));
        }
        else
        {
            Assert.All(staves, ch => Assert.Equal(hypodorian, SignatureOn(score, ch, 0)));
        }
    }
}
