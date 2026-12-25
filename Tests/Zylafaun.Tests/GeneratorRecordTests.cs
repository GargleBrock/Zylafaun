using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Styles;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D583 sixth amendment (2026-12-25, his words: "A generated piece should store its agent's
/// style. A generated piece should store all the parameters necessary to reproduce the style it
/// generated so that the user can go back and apply the same generator over the same passage
/// with different seeds"): the root of a generated piece's tree holds the generator, saved with
/// the piece; a piece composed whole takes the agent's style as its own.
/// </summary>
public class GeneratorRecordTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static CounterpointStyleAgentDefinition Agent(string style = "Late Renaissance polyphony") =>
        CounterpointStyleAgentDefinition.CreateNew(
                "Generator record agent",
                new List<TextureUnitEntry> { new("organum-a", 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 0) })
            with
            {
                StyleLabel = style,
                StyleYear = 1570,
                UsesStylePresets = true,
                RealizationManner = "StyleApproximation",
                PlanSettings = CounterpointPlanSettings.Values.PracticeDefault
                    with { SubjectSource = SubjectSourceApproach.CantusFirmus },
            };

    /// <summary>A melody in bars 3 to 11 of the first staff of a score whose style record names
    /// Hypodorian on D (the score of GeneratedPieceModeTests).</summary>
    private static (Composition Score, int MelodyStaff) ScoreWithAMelody()
    {
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 12);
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
            if (pitches[i] == 0) continue;
            var measure = score.GetMeasure(3 + i)!;
            measure.GetChannelBar(melodyStaff)!.AddEvent(
                new ZyNote(0UL, W, pitches[i], velocity: 90, channel: melodyStaff, sourceKind: EventSourceKind.User)
                {
                    AbsoluteStartTime = measure.StartTime,
                    MetricChronons = W,
                    MeasureNumber = measure.MeasureNumber,
                }, score);
        }
        return (score, melodyStaff);
    }

    [Fact]
    public void TheAgentAppliedOverAPassage_LeavesItsGeneratorOnTheTreesRoot_AndItIsSavedWithThePiece()
    {
        var (score, melodyStaff) = ScoreWithAMelody();
        var agent = Agent();
        var span = new ChrononSpan(2 * W, 9 * W);
        var outcome = CounterpointAgentApplication.Apply(score, span, agent, seed: 7);
        Assert.True(outcome.Success, outcome.Message);

        var generator = score.GenerativeTree?.Generator;
        Assert.NotNull(generator);
        Assert.Equal("Counterpoint agent", generator!.Kind);
        Assert.Equal("Generator record agent", generator.AgentName);
        Assert.Equal(7, generator.Seed);
        // The style, never the collection's name the agent is saved under.
        Assert.Equal(StyleLibrary.Palestrina, generator.Style);
        // The agent whole, as the caller gave it.
        Assert.Equal(CounterpointStyleAgentDto.FromDefinition(agent).RuleWeightValues, generator.Agent!.RuleWeightValues);
        Assert.Equal(agent.AgentId, generator.Agent.AgentId);
        Assert.Equal(agent.PlanSettings, generator.Agent.ToDefinition().PlanSettings);
        // The style's values standing changed from the program's, and how many it holds in all.
        Assert.Equal(StyleLibrary.Current.ValuesChangedFromShipped(StyleLibrary.Palestrina).Select(v => v.Path),
            generator.StyleValuesChanged.Select(v => v.Path));
        Assert.True(generator.StyleValueCount > 800, $"{generator.StyleValueCount} values");
        // The passage, in the score's time, and the melody's staff.
        Assert.Equal((span.Start, span.Duration), (generator.PassageStart!.Value, generator.PassageLength!.Value));
        Assert.Equal(melodyStaff, generator.MelodyStaff);
        Assert.NotEqual(string.Empty, generator.ComposedUtc);

        // The Navigator's contents box says it on the root.
        string told = TreeNodeContents.Describe(score.GenerativeTree!, score.GenerativeTree!, score);
        Assert.Contains("Generated by: Counterpoint agent \"Generator record agent\", seed 7", told);
        Assert.Contains("Style: Palestrina", told);
        Assert.Contains("Applied over a passage of the score", told);

        // The score had a style record of its own: it is left as it stood.
        Assert.Equal("Modal", score.Idioms[0].Name);

        // Saved and read again, the record is whole.
        string file = Path.Combine(Path.GetTempPath(), $"generator-record-{Guid.NewGuid():N}.zycomp");
        try
        {
            CompositionFileService.Save(score, file, storeDerivedAnnotations: true, storeGenerativeTree: true);
            var (again, _) = CompositionFileService.Load(file);
            var read = again.GenerativeTree?.Generator;
            Assert.NotNull(read);
            Assert.Equal((generator.AgentName, generator.Style, generator.Seed), (read!.AgentName, read.Style, read.Seed));
            Assert.Equal((generator.PassageStart, generator.PassageLength, generator.MelodyStaff),
                (read.PassageStart, read.PassageLength, read.MelodyStaff));
            Assert.Equal(generator.StyleValueCount, read.StyleValueCount);
            Assert.Equal(generator.Agent.RuleWeightValues, read.Agent!.RuleWeightValues);
            Assert.Equal(generator.Agent.TextureSection.Count, read.Agent.TextureSection.Count);
            Assert.Equal(agent.PlanSettings, read.Agent.ToDefinition().PlanSettings);
            Assert.Equal(agent.StyleLabel, read.Agent.StyleLabel);

            // The same generator over the same passage with another seed: what the record holds is
            // enough to ask for it.
            var sameAgent = read.Agent.ToDefinition();
            var (fresh, _) = ScoreWithAMelody();
            var second = CounterpointAgentApplication.Apply(fresh,
                new ChrononSpan(read.PassageStart!.Value, read.PassageLength!.Value), sameAgent, seed: 8);
            Assert.True(second.Success, second.Message);
            Assert.Equal(8, fresh.GenerativeTree!.Generator!.Seed);
            Assert.Equal(StyleLibrary.Palestrina, fresh.GenerativeTree.Generator.Style);
        }
        finally { File.Delete(file); }
    }

    private static string Reading(Composition score) => string.Join(";", score.GetSurfaceChannelsByScoreOrder()
        .SelectMany(c => score.Measures.SelectMany(m => m.GetChannelBar(c.ChannelIndex)!.Events.OfType<ZyNote>()
            .OrderBy(e => e.StartTime).Select(e => $"{c.ChannelIndex}|{m.StartTime + e.StartTime}|{e.MetricChronons}|{e.MidiNoteNum}"))));

    /// <summary>
    /// D583 seventh amendment (2026-12-25, his "Stored values should be used"): the agent a piece
    /// holds composes with the style values the piece holds, whatever the Style Library holds by
    /// then; any other agent composes with the library's. The library itself is not changed by it.
    /// </summary>
    [Fact]
    public void TheAgentAPieceHolds_ComposesWithTheStyleValuesThePieceHolds_NotWithTheLibrarysOfTheDay()
    {
        var library = StyleLibrary.Current;
        var agent = Agent() with
        {
            PlanSettings = Agent().PlanSettings! with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };
        var span = new ChrononSpan(2 * W, 9 * W);
        (string Notes, GeneratorRecord Record) Compose(CounterpointStyleAgentDefinition with)
        {
            var (score, _) = ScoreWithAMelody();
            var outcome = CounterpointAgentApplication.Apply(score, span, with, seed: 7);
            Assert.True(outcome.Success, outcome.Message);
            return (Reading(score), score.GenerativeTree!.Generator!);
        }

        var asItStands = Compose(agent);
        Assert.True(asItStands.Record.StyleValues!.Count > 800);

        // A value of the style whose change changes these notes: the first found among the
        // technique's numbers, prices and weights first.
        var tried = library.ValuesOf(StyleLibrary.Palestrina)
            .Where(v => v.Current is double && v.Path.StartsWith("ByLengthPitchTogether/AllModes/", StringComparison.Ordinal))
            .OrderByDescending(v => v.Path.Contains("Price", StringComparison.Ordinal) || v.Path.Contains("Weight", StringComparison.Ordinal))
            .Take(80).ToList();
        string? path = null;
        object original = 0.0;
        double changedTo = 0;
        (string Notes, GeneratorRecord Record) changed = default;
        try
        {
            foreach (var value in tried)
            {
                double now = (double)value.Current;
                double other = now == 0 ? 1 : now * 4;
                if (library.Change(StyleLibrary.Palestrina, value.Path, other) is not null) continue;
                var composed = Compose(agent);
                if (composed.Notes != asItStands.Notes)
                {
                    (path, original, changedTo, changed) = (value.Path, value.Current, other, composed);
                    break;
                }
                Assert.Null(library.Change(StyleLibrary.Palestrina, value.Path, value.Current));
            }
            Assert.True(path is not null, $"none of {tried.Count} values changed the notes");
            Assert.Equal(StyleLibrary.TextOf(changedTo), changed.Record.StyleValues![path!]);
            Assert.Contains(changed.Record.StyleValuesChanged, v => v.Path == path);

            // The library back as it was: a saved agent composes as before the change,
            Assert.Null(library.Change(StyleLibrary.Palestrina, path!, original));
            Assert.Equal(asItStands.Notes, Compose(agent).Notes);
            // and the agent the changed piece holds composes the changed piece again.
            var held = StoredStyleValues.AgentOf(changed.Record)!;
            Assert.Equal(7, held.Seed);
            var again = Compose(held);
            Assert.Equal(changed.Notes, again.Notes);
            Assert.False(library.ComposingWithStoredValues);
            // What it composed holds the values it was composed with, not the library's.
            Assert.Equal(StyleLibrary.TextOf(changedTo), again.Record.StyleValues![path!]);
            Assert.Equal(StyleLibrary.TextOf(original), StyleLibrary.TextOf(
                library.ValuesOf(StyleLibrary.Palestrina).First(v => v.Path == path).Current));

            // The other way: the library changed, the agent of the piece composed before the
            // change composes that piece again.
            Assert.Null(library.Change(StyleLibrary.Palestrina, path!, changedTo));
            Assert.Equal(changed.Notes, Compose(agent).Notes);
            Assert.Equal(asItStands.Notes, Compose(StoredStyleValues.AgentOf(asItStands.Record)!).Notes);

            // A record of the morning of 2026-12-25 holds the changed values only: they are put in force.
            Assert.Null(library.Change(StyleLibrary.Palestrina, path!, original));
            var morning = changed.Record;
            morning.StyleValues = null;
            Assert.Equal(changed.Notes, Compose(StoredStyleValues.AgentOf(morning)!).Notes);
        }
        finally
        {
            if (path is not null) library.Change(StyleLibrary.Palestrina, path, original);
        }
    }

    /// <summary>The Apply Counterpoint Agent box, opened on a piece an agent generated, lists
    /// that agent first, as the piece holds it, and puts its seed in the Seed box.</summary>
    [Fact]
    public void TheApplyBox_ListsTheAgentThePieceHolds_First_WithItsSeed()
    {
        var (score, _) = ScoreWithAMelody();
        var span = new ChrononSpan(2 * W, 9 * W);
        var agent = Agent();
        Assert.True(CounterpointAgentApplication.Apply(score, span, agent, seed: 7).Success);
        var saved = Agent() with { Name = "Another saved agent" };

        TestApplication.RunOnApplicationThread(() =>
        {
            var box = new ApplyCounterpointAgentDialog(new[] { saved }, new string[0], score, span);
            Assert.True(box.PiecesOwnAgentListed);
            Assert.Equal(new[] { "Generator record agent (as stored in this piece)", "Another saved agent" }, box.AgentNamesListed);
            box.ChooseAgent(1);
            box.ChooseAgent(0);
            Assert.Equal("7", box.SeedBoxText);

            // A piece no agent generated lists the saved agents only.
            var plain = new ApplyCounterpointAgentDialog(new[] { saved }, new string[0], ScoreWithAMelody().Score, span);
            Assert.False(plain.PiecesOwnAgentListed);
            Assert.Equal(new[] { "Another saved agent" }, plain.AgentNamesListed);
        });
    }

    [Fact]
    public void APieceComposedWhole_TakesTheAgentsStyleAsItsOwn_AndAPieceWithAStyleKeepsIt()
    {
        var piece = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
        Assert.Null(SketchStyles.Starting(piece.Idioms));
        var dorianOnD = System.Collections.Immutable.ImmutableArray.Create(2, 4, 5, 7, 9, 11, 0);

        GenerationRecordWriter.GiveTheAgentsStyle(piece, Agent(), dorianOnD);
        var style = SketchStyles.Starting(piece.Idioms);
        Assert.NotNull(style);
        Assert.Equal(StyleLibrary.Palestrina, IdiomSpecControl.StyleOf(style!));
        Assert.True(IdiomSpecControl.IsFullySpecified(style!));
        Assert.Equal(Syntax.DiatonicModalTempered, style!.Idiom!.SystemKind);
        Assert.Equal(new[] { 0, 2, 4, 5, 7, 9, 11 }, style.Idiom.PitchClassSet.ToArray());
        Assert.Equal(1, piece.Idioms.AssignedCount);
        Assert.Equal("Palestrina", ScoreStyles.NameOf(style, piece.Idioms));
        // An agent of that style may be applied to it; an agent of another style is refused.
        Assert.True(AgentStyleRule.Matches(Agent(), style));
        Assert.False(AgentStyleRule.Matches(Agent(StyleLibrary.Lassus), style));
        // The Chord at the cursor window reads such a piece in context, with no key marker.
        var staves = piece.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
        Assert.True(CursorChordWindow.ReadsInContextAt(piece, staves, 0, keyMode: null));

        // A piece that holds a style keeps it.
        GenerationRecordWriter.GiveTheAgentsStyle(piece, Agent(StyleLibrary.Lassus), dorianOnD);
        Assert.Equal(StyleLibrary.Palestrina, IdiomSpecControl.StyleOf(SketchStyles.Starting(piece.Idioms)!));

        // Lassus's agent gives Lassus.
        var other = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
        GenerationRecordWriter.GiveTheAgentsStyle(other, Agent(StyleLibrary.Lassus), dorianOnD);
        Assert.Equal(StyleLibrary.Lassus, IdiomSpecControl.StyleOf(SketchStyles.Starting(other.Idioms)!));

        // An agent saved with no style gives none.
        var none = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
        GenerationRecordWriter.GiveTheAgentsStyle(none, Agent() with { StyleLabel = null }, dorianOnD);
        Assert.Null(SketchStyles.Starting(none.Idioms));
    }
}
