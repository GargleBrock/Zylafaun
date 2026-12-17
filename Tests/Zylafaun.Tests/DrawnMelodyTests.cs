using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Models.Sketch;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// 2026-11-13 (his report): a melody drawn in the piano roll and saved to the melodies did not
/// appear in the Studio's Cantus firmus list, nor in the Apply box's "Subjects from". Such a
/// melody carries no generator recipe and no final. It is now listed, its phrases are told by
/// its rests, and its last note is its final.
/// </summary>
public class DrawnMelodyTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private readonly ITestOutputHelper _out;
    public DrawnMelodyTests(ITestOutputHelper output) => _out = output;

    /// <summary>Two phrases of whole notes in D Dorian with a minim rest between them, as a
    /// melody drawn by hand is stored: metric, no recipe, no mode, no final.</summary>
    private static MelodyAsset Drawn()
    {
        int[] first = { 62, 64, 65, 67, 69, 67, 65, 64 };
        int[] second = { 62, 65, 64, 62, 60, 62, 64, 62 };
        var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
        ulong t = 0;
        void Put(int pitch)
        {
            bar.AddEventDirect(new ZyNote(t, W, pitch, velocity: 80, channel: 0, sourceKind: EventSourceKind.User)
            {
                AbsoluteStartTime = t,
                MetricChronons = W,
            });
            t += W;
        }
        foreach (var p in first) Put(p);
        t += W / 2;                                                    // the minim rest
        foreach (var p in second) Put(p);
        return new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Metric,
            ChannelKey = 0,
            ResourceNameId = "Drawn",
            TotalChronons = t,
        };
    }

    private static CounterpointStyleAgentDefinition Agent(SubjectSourceApproach source) =>
        CounterpointStyleAgentDefinition.CreateNew(
            "Drawn melody test agent",
            new List<TextureUnitEntry> { new("organum-a", 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 0) })
        with
        {
            StyleLabel = "Late Renaissance polyphony",
            StyleYear = 1570,
            RealizationManner = "StyleApproximation",
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { SubjectSource = source },
        };

    [Fact]
    public void ADrawnMelody_HasItsPhrasesByItsRests_AndItsLastNoteAsItsFinal()
    {
        var drawn = Drawn();
        Assert.Null(drawn.Recipe);
        Assert.Null(drawn.FinalisMidi);

        var (read, phrases) = CounterpointAgentDeployment.ReadDrawnMelody(drawn, null);
        Assert.Equal(62, read.FinalisMidi);
        Assert.NotNull(phrases);
        Assert.Equal(2, phrases!.Count);
        Assert.Equal(new ChrononSpan(0, 8 * W), phrases[0]);
        Assert.Equal(new ChrononSpan(8 * W + W / 2, 8 * W), phrases[1]);

        // Phrases that come with the request are kept.
        var given = new[] { new ChrononSpan(0, drawn.TotalChronons) };
        Assert.Same(given, CounterpointAgentDeployment.ReadDrawnMelody(drawn, given).Phrases);
    }

    /// <summary>The Studio's Audit: a drawn melody as the cantus firmus. Before, the pipeline
    /// refused it ("cantus firmus carries no recipe").</summary>
    [Theory]
    [InlineData(SubjectSourceApproach.CantusFirmus)]
    [InlineData(SubjectSourceApproach.ChantParaphrase)]
    public void ADrawnMelody_IsACantusFirmusForAnAudit(SubjectSourceApproach source)
    {
        CounterpointAgentDeployment.DeploymentResult? result = null;
        for (long seed = 1; seed <= 8 && result is not { Success: true }; seed++)
        {
            result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                Agent(source), seed, GivenMelody: Drawn(), Commissioner: new GregorianCantusFirmusCommissioner(),
                CaptureAnnotations: false));
            _out.WriteLine($"seed {seed}: {result.Success} {result.Message}");
        }
        Assert.True(result!.Success, result.Message);
        Assert.NotEmpty(result.Piece!.Voices);
    }

    /// <summary>The Apply box: a drawn melody as the source of the subjects.</summary>
    [Fact]
    public void ADrawnMelody_IsASourceOfSubjects()
    {
        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
        var record = score.Idioms[0];
        record.Name = "Modal";
        record.Idiom = IdiomDefaults.DefaultCMajorLike();
        record.StyleName = "Late Renaissance polyphony";
        var attribute = new ZyAttribute { Name = "Mode", AttributeType = AttributeType.Idiomatic };
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Dorian" });
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = "62" });
        record.Attributes.TryAdd(attribute);
        var mode = CounterpointModeReader.ModeOver(score, new ChrononSpan(0, 1), out _)!;

        var (events, phrases, moved) = CounterpointAgentApplication.SoggettoSourceOf(Drawn(), mode);
        Assert.Equal(16, events.Count);
        Assert.Equal(2, phrases.Count);
        Assert.Equal(0, moved);
    }

    /// <summary>Run by hand: a melody from the real store as an Audit's cantus firmus, under
    /// both subject sources, seeds 1 to 12. DRAWN_MELODY_NAME names it.</summary>
    [Fact]
    public void Probe_AStoredDrawnMelody()
    {
        string? name = Environment.GetEnvironmentVariable("DRAWN_MELODY_NAME");
        if (string.IsNullOrWhiteSpace(name)) return;
        var melody = MelodyAssetManager.Instance.Get(name);
        Assert.NotNull(melody);
        var (read, phrases) = CounterpointAgentDeployment.ReadDrawnMelody(melody!, null);
        _out.WriteLine($"'{name}': recipe {(melody!.Recipe is null ? "none" : "yes")}, final {read.FinalisMidi}, "
            + $"{phrases?.Count} phrase(s), {MultiVoiceComposer.ReadCfEvents(melody).Count} note(s), "
            + $"{melody.TotalChronons / (double)W:0.##} whole notes long");
        foreach (var source in new[] { SubjectSourceApproach.CantusFirmus, SubjectSourceApproach.ChantParaphrase })
        {
            int written = 0;
            for (long seed = 1; seed <= 12; seed++)
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(source), seed, GivenMelody: melody, Commissioner: new GregorianCantusFirmusCommissioner(),
                    CaptureAnnotations: false));
                if (result.Success) written++;
                else _out.WriteLine($"  {source} seed {seed}: {result.Message}");
            }
            _out.WriteLine($"{source}: {written} of 12 seeds written");
        }
    }
}
