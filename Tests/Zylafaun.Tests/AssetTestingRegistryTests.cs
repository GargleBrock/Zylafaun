using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// The Asset Testing lane's store. Pins the feature the user asked for: an audit
/// result now carries a frozen, complete copy of the agent that produced it, so a
/// reloaded record can bring that exact agent back for examination. Also pins that
/// records written without an embedded agent (the pre-feature shape) still load,
/// with a null agent — the format grew additively.
/// </summary>
public class AssetTestingRegistryTests : IDisposable
{
    private readonly string _storageDir = Path.Combine(
        Path.GetTempPath(), "ZylafaunTests", "AssetTesting", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_storageDir, recursive: true); } catch { }
    }

    private static CounterpointStyleAgentDefinition SampleAgent(string name) =>
        new(
            AgentId: Guid.NewGuid(),
            Name: name,
            IdiomId: ModalRuleset.Id,
            DissonanceMethodId: SimpleLookup.Id, IntervalTableId: "renaissance",
            RuleWeightValues: ModalRuleKeys.All.ToDictionary(k => k, _ => 100.0),
            TextureSection: new List<TextureUnitEntry>
            {
                new("organum-a", 2.0),
                new("cf-drone", 1.0),
            });

    private static LastCompositionSnapshot SampleSnapshot() => new(
        ComposedAt: "2026-07-23T10:00:00.0000000+00:00",
        AgentName: "Sample",
        Seed: 12345,
        CantusFirmusName: "some-cf",
        CantusFirmusCommissioned: false,
        DissonanceMethodId: SimpleLookup.Id, IntervalTableId: "renaissance",
        TextureKeys: new List<string> { "organum-a", "cf-drone" },
        DeployMessage: "ok",
        Voices: new List<RetainedVoice>
        {
            new("Cantus", new List<RetainedVoiceEvent> { new(0, 480, 62), new(480, 480, 64) }),
        });

    [Fact]
    public void Add_EmbedsTheAgent_AndRoundTripsItAcrossInstances()
    {
        var agent = SampleAgent("Embedded") with
        {
            BaseIdiomName = "Diatonic Modality",
            StyleLabel = "Late Renaissance polyphony",
            StyleYear = 1550,
        };

        var first = new AssetTestingRegistry(_storageDir);
        string name = first.Add("run", SampleSnapshot(),
            CounterpointStyleAgentDto.FromDefinition(agent));

        // A fresh instance reads the file: the embedded agent survives, and
        // ToDefinition reconstructs the exact agent field for field.
        var second = new AssetTestingRegistry(_storageDir);
        var record = second.Get(name);
        Assert.NotNull(record);
        Assert.NotNull(record!.Agent);

        var loaded = record.Agent!.ToDefinition();
        Assert.Equal(agent.AgentId, loaded.AgentId);
        Assert.Equal(agent.Name, loaded.Name);
        Assert.Equal(agent.IdiomId, loaded.IdiomId);
        Assert.Equal(agent.DissonanceMethodId, loaded.DissonanceMethodId);
        Assert.Equal(
            agent.RuleWeightValues.OrderBy(kv => kv.Key),
            loaded.RuleWeightValues.OrderBy(kv => kv.Key));
        Assert.Equal(agent.TextureSection, loaded.TextureSection);
        Assert.Equal("Diatonic Modality", loaded.BaseIdiomName);
        Assert.Equal("Late Renaissance polyphony", loaded.StyleLabel);
        Assert.Equal(1550, loaded.StyleYear);
    }

    [Fact]
    public void Add_WithoutAnAgent_LoadsWithANullAgent()
    {
        // The pre-feature shape: no agent stored. WhenWritingNull omits the field
        // entirely, and a file without it loads as a null agent — the composition
        // itself is unaffected.
        var first = new AssetTestingRegistry(_storageDir);
        string name = first.Add("legacy", SampleSnapshot());

        var second = new AssetTestingRegistry(_storageDir);
        var record = second.Get(name);
        Assert.NotNull(record);
        Assert.Null(record!.Agent);
        Assert.Equal(12345, record.Composition.Seed);
        Assert.Equal(2, record.Composition.Voices[0].Events.Count);
    }

    [Fact]
    public void Add_EmbedsTheStudioState_AndRoundTripsItAcrossInstances()
    {
        // Ruling D71 (2026-07-31): the studio's full control state saves with
        // each audit record, so a reloaded record restores the studio as it
        // stood — including the Style combo's SHOWN selection, the remembered
        // last pick, the wheel year, and the touched flags.
        var state = new CounterpointStudioStateDto(
            AgentNameText: "my agent",
            BaseIdiomName: "Diatonic Modality",
            StyleComboSelection: null,               // blank combo at audit time
            LastStyleLabel: "Josquin",               // the remembered pick
            WheelYear: 1564.0,
            DissonanceMethodId: GrammarParser.Id, IntervalTableId: "renaissance",
            RefinementValues: new Dictionary<string, double> { ["suspension-4-3"] = 12.5 },
            RefinementTouched: true,
            TextureSection: new List<TextureUnitEntryDto>
            {
                new("cf-free-above-below", 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 1),
            },
            TextureTouched: false,
            StyleTouched: false,
            SeedText: "kyrie eleison",
            CantusFirmusSelection: "(commission automatically)");

        var first = new AssetTestingRegistry(_storageDir);
        string name = first.Add("stateful", SampleSnapshot(), agent: null, studioState: state);

        var second = new AssetTestingRegistry(_storageDir);
        var loaded = second.Get(name)!.StudioState;
        Assert.NotNull(loaded);
        Assert.Equal("my agent", loaded!.AgentNameText);
        Assert.Null(loaded.StyleComboSelection);
        Assert.Equal("Josquin", loaded.LastStyleLabel);
        Assert.Equal(1564.0, loaded.WheelYear);
        Assert.Equal(GrammarParser.Id, loaded.DissonanceMethodId);
        Assert.Equal(12.5, loaded.RefinementValues["suspension-4-3"]);
        Assert.True(loaded.RefinementTouched);
        var unit = Assert.Single(loaded.TextureSection);
        Assert.Equal("cf-free-above-below", unit.TextureKey);
        Assert.Equal(1, unit.FreeVoicesAbove);
        Assert.False(loaded.StyleTouched);
        Assert.Equal("kyrie eleison", loaded.SeedText);
        Assert.Equal("(commission automatically)", loaded.CantusFirmusSelection);
    }

    [Fact]
    public void Add_WithoutStudioState_LoadsWithANullStudioState()
    {
        // Records written before D71 have no StudioState field: they load with
        // null and the reload path falls back to the embedded-agent restore.
        var first = new AssetTestingRegistry(_storageDir);
        string name = first.Add("pre-d66", SampleSnapshot(),
            CounterpointStyleAgentDto.FromDefinition(SampleAgent("Old")));

        var second = new AssetTestingRegistry(_storageDir);
        var record = second.Get(name);
        Assert.NotNull(record);
        Assert.Null(record!.StudioState);
        Assert.NotNull(record.Agent);
    }

    [Fact]
    public void Dto_FromDefinition_ThenToDefinition_PreservesTextureParameters()
    {
        // A per-unit drone parameter must survive the embed round-trip too — the
        // shared TextureUnitEntryDto is what guarantees it.
        var agent = SampleAgent("Droned") with
        {
            TextureSection = new List<TextureUnitEntry>
            {
                new("cf-drone", 1.0) { DroneOctave = -1, DroneRestsAtStructuralBreaks = true },
            },
        };

        var restored = CounterpointStyleAgentDto.FromDefinition(agent).ToDefinition();
        var unit = Assert.Single(restored.TextureSection);
        Assert.Equal(-1, unit.DroneOctave);
        Assert.True(unit.DroneRestsAtStructuralBreaks);
    }
}
