using System;
using System.Collections.Generic;
using System.IO;
using Xunit;
using Zylafaun.Services.Composing;

namespace Zylafaun.Tests;

/// <summary>
/// Pins the retained-last-composition lifecycle (user ruling 2026-07-11): the
/// newest Compose result is kept on disk the moment it is made; the next
/// composition replaces it; creating a new melody asset discards it.
/// </summary>
public class LastCompositionStoreTests : IDisposable
{
    private readonly string _dir;

    public LastCompositionStoreTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "ZylafaunTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private static LastCompositionSnapshot MakeSnapshot(long seed, string agent = "(unsaved agent)") => new(
        ComposedAt: "2026-07-11T12:00:00.0000000-07:00",
        AgentName: agent,
        Seed: seed,
        CantusFirmusName: $"Commissioned CF (seed {seed})",
        CantusFirmusCommissioned: true,
        DissonanceMethodId: "grammar-parser", IntervalTableId: "renaissance",
        TextureKeys: new List<string> { "cf-intermittent-drone" },
        DeployMessage: "Composed 1 free voice(s).",
        Voices: new List<RetainedVoice>
        {
            new("Cantus", new List<RetainedVoiceEvent>
            {
                new(0, 490497638400, 62),
                new(490497638400, 245248819200, 65),
            }),
            new("Drone", new List<RetainedVoiceEvent>
            {
                new(0, 1961990553600, 50),
            }),
        });

    [Fact]
    public void Load_NoFile_ReturnsNull()
    {
        var store = new LastCompositionStore(_dir);
        Assert.Null(store.Load());
    }

    [Fact]
    public void SaveThenLoad_RoundTripsTheComposition()
    {
        var store = new LastCompositionStore(_dir);
        store.Save(MakeSnapshot(seed: 12345));

        var loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.Equal("(unsaved agent)", loaded!.AgentName);
        Assert.Equal(12345, loaded.Seed);
        Assert.Equal("Commissioned CF (seed 12345)", loaded.CantusFirmusName);
        Assert.True(loaded.CantusFirmusCommissioned);
        Assert.Equal("grammar-parser", loaded.DissonanceMethodId);
        Assert.Equal(new[] { "cf-intermittent-drone" }, loaded.TextureKeys);
        Assert.Equal(2, loaded.Voices.Count);
        Assert.Equal("Cantus", loaded.Voices[0].Name);
        Assert.Equal(2, loaded.Voices[0].Events.Count);
        Assert.Equal(490497638400, loaded.Voices[0].Events[1].Start);
        Assert.Equal(65, loaded.Voices[0].Events[1].Pitch);
        Assert.Equal("Drone", loaded.Voices[1].Name);
        Assert.Equal(50, loaded.Voices[1].Events[0].Pitch);
        Assert.Equal(1961990553600, loaded.Voices[1].Events[0].Length);
    }

    [Fact]
    public void Save_ReplacesThePreviousComposition()
    {
        var store = new LastCompositionStore(_dir);
        store.Save(MakeSnapshot(seed: 12345));
        store.Save(MakeSnapshot(seed: 777, agent: "My Agent"));

        var loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.Equal(777, loaded!.Seed);
        Assert.Equal("My Agent", loaded.AgentName);
    }

    [Fact]
    public void Discard_DeletesTheRetainedComposition()
    {
        var store = new LastCompositionStore(_dir);
        store.Save(MakeSnapshot(seed: 12345));
        Assert.NotNull(store.Load());

        store.Discard("new melody asset 'test'");

        Assert.Null(store.Load());
    }

    [Fact]
    public void Discard_WithNothingRetained_IsANoOp()
    {
        var store = new LastCompositionStore(_dir);
        store.Discard("new melody asset 'test'"); // must not throw
        Assert.Null(store.Load());
    }
}
