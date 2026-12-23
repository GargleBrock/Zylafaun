using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// D581 (2026-12-15, his words: "name the branches as the staves but they should carry the
/// structural information, such as free voice, cantus voice; or fixed voice, when the agent
/// is applied and has to work around existing material"): each voice's branch of a generated
/// piece's tree is named after its staff, and its role says what the voice is.
/// </summary>
public class VoiceBranchNamesTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    [Fact]
    public void InAnAssembledPiece_EachVoicesBranchIsNamedAfterItsStaff_AndItsRoleSaysWhatItIs()
    {
        var cf = StoreCfTestSource.FirstWellFormedMetricCf();
        if (cf is null) return; // self-skip
        var piece = MultiVoiceComposer.Compose(cf, 777001, 2, 1);
        var assembled = PieceAssembler.Assemble(piece, "D581");
        var tree = assembled.Composition.GenerativeTree!;
        var score = assembled.Composition;

        for (int v = 0; v < piece.Voices.Count; v++)
        {
            var branch = VoiceBranchNames.BranchOfVoice(tree, piece.Voices[v].Name);
            Assert.NotNull(branch);
            Assert.Equal(score.GetChannelMetadata(assembled.VoiceChannelIndices[v])!.Name, branch!.Name);
            Assert.StartsWith("Free voice", branch.Role);
        }
        // No voice was composed in the Cantus's place: the Cantus sounds, a voice among the others.
        var side = VoiceBranchNames.BranchOfTheGivenMelody(tree)!;
        Assert.Equal(score.GetChannelMetadata(assembled.CfChannelIndex)!.Name, side.Name);
        Assert.Equal(VoiceBranchNames.GivenMelodyAsCantus, side.Role);
        // The Cantus as the source of them all keeps its own name (D597).
        Assert.StartsWith("Cantus", CantusTrunk.Of(tree)!.Name);
        // Every staff that sounds names exactly one branch (D509 follows the cursor by it).
        var staves = assembled.VoiceChannelIndices.Append(assembled.CfChannelIndex)
            .Select(c => score.GetChannelMetadata(c)!.Name).ToList();
        Assert.Equal(new[] { "Soprano", "Alto", "Tenor", "Bass" }.OrderBy(s => s), staves.OrderBy(s => s));
        Assert.All(staves, s => Assert.Single(CantusTrunk.VoicesOf(tree), b => b.Name == s));
        // Assembled again (the deployment and the window each may), the names stay.
        PieceAssembler.Assemble(piece, "D581 again");
        Assert.All(staves, s => Assert.Single(CantusTrunk.VoicesOf(tree), b => b.Name == s));
    }

    private static int Ch(Composition score, int n) => score.GetSurfaceChannelsByScoreOrder().ElementAt(n).ChannelIndex;

    private static void PutWholeNotes(Composition score, int channel, int firstBar, params int[] pitches)
    {
        for (int i = 0; i < pitches.Length; i++)
        {
            ulong at = (ulong)(firstBar - 1 + i) * W;
            var measure = score.Measures.Last(m => m.StartTime <= at);
            var note = new ZyNote(at - measure.StartTime, W, pitches[i], velocity: 90, channel: channel, sourceKind: EventSourceKind.User)
            {
                AbsoluteStartTime = at,
                MetricChronons = W,
                MeasureNumber = measure.MeasureNumber,
            };
            measure.GetChannelBar(channel)!.AddEvent(note, score);
        }
    }

    [Fact]
    public void AppliedOverASpan_TheVoiceTakesItsStaffsName_TheMelodyItsStaff_AndAStandingVoiceIsAFixedVoice()
    {
        var score = new Composition(surfaceChannelCount: 4, initialMeasureCount: 12);
        var record = score.Idioms[0];
        record.Name = "Modal";
        record.Idiom = IdiomDefaults.DefaultCMajorLike();
        record.StyleName = "Late Renaissance polyphony";
        var attribute = new ZyAttribute { Name = "Mode", AttributeType = AttributeType.Idiomatic };
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Dorian" });
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = "62" });
        record.Attributes.TryAdd(attribute);

        int melody = Ch(score, 2), standing = Ch(score, 3), chosen = Ch(score, 0);
        PutWholeNotes(score, melody, 3, 62, 65, 64, 62);
        PutWholeNotes(score, melody, 8, 65, 67, 64, 62);
        PutWholeNotes(score, standing, 3, 50, 53, 52, 50);   // his bass, standing in the span
        var span = new ChrononSpan(2 * W, 8 * W);
        var agent = CounterpointStyleAgentDefinition.CreateNew(
                "Branch test agent",
                new List<TextureUnitEntry> { new("organum-a", 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 0) })
            with
            {
                StyleLabel = "Late Renaissance polyphony",
                StyleYear = 1570,
                RealizationManner = "StyleApproximation",
                PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with
                {
                    SubjectSource = SubjectSourceApproach.CantusFirmus,
                    WritingTechnique = WritingTechnique.ByRhythmFigureFirst,
                },
            };
        var staves = CounterpointAgentApplication.GeneratedVoicesOf(agent)
            .Select(v => new CounterpointAgentApplication.VoiceStaff(v, chosen)).ToList();

        var outcome = CounterpointAgentApplication.Apply(score, span, agent, seed: 7,
            melodyChannel: melody, voiceStaves: staves);

        Assert.True(outcome.Success, outcome.Message);
        var tree = score.GenerativeTree!;
        var voice = Assert.Single(CantusTrunk.VoicesOf(tree), b => b.BranchIndex >= TwoSidedTreeBranches.ComposedSide
                                                     && b.Role?.StartsWith("Free voice") == true);
        Assert.Equal("Soprano", voice.Name);
        var side = Assert.Single(CantusTrunk.VoicesOf(tree), b => b.Name == "Tenor");
        // Both on the sections of the Cantus, their phrases named after their staves (D597 first amendment).
        var sections = CantusTrunk.SectionsOf(tree).Select(s => s.Node).ToList();
        foreach (var made in new[] { side, voice })
        {
            Assert.True(made.IsMadeFromTheCantus);
            Assert.NotEmpty(made.Phrases);
            Assert.All(made.PhraseNodes, p => Assert.Contains(p.Parent, sections));
            Assert.All(made.PhraseNodes, p => Assert.StartsWith(made.Name + " ", p.Name));
        }
        Assert.Equal(VoiceBranchNames.GivenMelodyStanding, side.Role);
        var fixedVoice = Assert.Single(tree.Children, b => b.Role == VoiceBranchNames.FixedVoice);
        Assert.Equal("Bass", fixedVoice.Name);
        // Not generated from the Cantus: it grows from the root (D597).
        Assert.Same(tree, fixedVoice.Parent);
        Assert.True(fixedVoice.BranchIndex > voice.BranchIndex);
        // Its notes stand on it as a composed voice's do: a phrase, the four notes above it.
        var notes = fixedVoice.Children.SelectMany(p => p.Children).ToList();
        Assert.Equal(new[] { "D3", "F3", "E3", "D3" }, notes.Select(n => n.Name));
        Assert.All(notes, n => Assert.True(n.IsSurface));
    }
}
