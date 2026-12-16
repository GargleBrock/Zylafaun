using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;
using Zylafaun.Services;

namespace Zylafaun.Tests;

/// <summary>
/// Rhythm asset contract: the level grid round-trips through the sparse onset
/// form; the percussion-note flattening gives each attack the span to the next
/// attack (the last one fills to the end of the strip); and the registry's JSON
/// form round-trips losslessly.
/// </summary>
public class RhythmAssetTests
{
    private static readonly TimeSignature FourFour = new(4, 4);

    /// <summary>4/4, 1 bar, 8-position grid (grid unit = eighth note).</summary>
    private static RhythmAsset MakeSimpleAsset(params (int Index, int Level)[] onsets)
    {
        var levels = new int[8];
        foreach (var (index, level) in onsets)
            levels[index] = level;

        return RhythmAsset.FromLevelGrid(
            "Test Rhythm", FourFour, barCount: 1, gridResolution: 8, levels);
    }

    [Fact]
    public void FromLevelGrid_KeepsOnlyNonZeroPositions()
    {
        var asset = MakeSimpleAsset((0, 8), (4, 6));

        Assert.Equal(2, asset.Onsets.Length);
        Assert.Equal(new RhythmOnset(0, 8), asset.Onsets[0]);
        Assert.Equal(new RhythmOnset(4, 6), asset.Onsets[1]);
    }

    [Fact]
    public void ToLevelGrid_RoundTripsTheGrid()
    {
        var original = new[] { 8, 0, 3, 0, 6, 0, 0, 2 };
        var asset = RhythmAsset.FromLevelGrid(
            "RT", FourFour, barCount: 1, gridResolution: 8, original);

        Assert.Equal(original, asset.ToLevelGrid());
    }

    [Fact]
    public void EnumerateNotes_DurationsRunToNextAttack()
    {
        // Attacks on positions 0 and 4 of an 8-position 4/4 bar: two half notes.
        var asset = MakeSimpleAsset((0, 8), (4, 6));
        var notes = asset.EnumerateNotes().ToList();

        ulong half = ChrononTime.CHRONONS_PER_HALF_NOTE;
        Assert.Equal(2, notes.Count);
        Assert.Equal(new RhythmNote(0, half, 8), notes[0]);
        Assert.Equal(new RhythmNote(half, half, 6), notes[1]);
    }

    [Fact]
    public void EnumerateNotes_LastNoteFillsToStripEnd()
    {
        // Single attack on the second eighth: it fills the remaining 7 eighths.
        var asset = MakeSimpleAsset((1, 4));
        var notes = asset.EnumerateNotes().ToList();

        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        Assert.Single(notes);
        Assert.Equal(eighth, notes[0].StartChronons);
        Assert.Equal(7 * eighth, notes[0].DurationChronons);
        Assert.Equal(4, notes[0].AccentLevel);
    }

    [Fact]
    public void EnumerateNotes_SpansBarlines()
    {
        // 2 bars of 4/4, grid of 4 per bar (quarters). Attacks on bar 1 beat 1 and
        // bar 2 beat 2: the first note lasts 5 quarters, the second fills 3.
        var levels = new int[8];
        levels[0] = 8;
        levels[5] = 5;
        var asset = RhythmAsset.FromLevelGrid(
            "Across", FourFour, barCount: 2, gridResolution: 4, levels);

        var notes = asset.EnumerateNotes().ToList();

        ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        Assert.Equal(2, notes.Count);
        Assert.Equal(5 * quarter, notes[0].DurationChronons);
        Assert.Equal(5 * quarter, notes[1].StartChronons);
        Assert.Equal(3 * quarter, notes[1].DurationChronons);
    }

    [Fact]
    public void EnumerateNotes_EmptyGridYieldsNothing()
    {
        var asset = MakeSimpleAsset();
        Assert.Empty(asset.EnumerateNotes());
    }

    [Fact]
    public void EnumerateNotes_WrittenDurationLeavesRestRemainder()
    {
        // Attack at 0 written as a quarter (2 positions of 8), next attack at 4:
        // the note is a quarter, positions 2-3 are silent (rest), not sustained.
        var levels = new int[8];
        levels[0] = 8;
        levels[4] = 6;
        var durations = new int?[8];
        durations[0] = 2;

        var asset = RhythmAsset.FromLevelGrid(
            "Written", FourFour, barCount: 1, gridResolution: 8, levels, durations: durations);

        var notes = asset.EnumerateNotes().ToList();
        ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong half = ChrononTime.CHRONONS_PER_HALF_NOTE;

        Assert.Equal(2, notes.Count);
        Assert.Equal(quarter, notes[0].DurationChronons);   // written value, not the gap
        Assert.Equal(half, notes[1].StartChronons);
    }

    [Fact]
    public void EnumerateNotes_WrittenDurationClampsToNextAttack()
    {
        // A written half note but the next attack comes after one eighth: clamp.
        var levels = new int[8];
        levels[0] = 8;
        levels[1] = 3;
        var durations = new int?[8];
        durations[0] = 4;

        var asset = RhythmAsset.FromLevelGrid(
            "Clamp", FourFour, barCount: 1, gridResolution: 8, levels, durations: durations);

        var notes = asset.EnumerateNotes().ToList();
        Assert.Equal(ChrononTime.CHRONONS_PER_EIGHTH_NOTE, notes[0].DurationChronons);
    }

    [Fact]
    public void DurationGrid_RoundTrips()
    {
        var levels = new int[8];
        levels[0] = 8;
        levels[2] = 4;
        var durations = new int?[8];
        durations[0] = 2;

        var asset = RhythmAsset.FromLevelGrid(
            "DurGrid", FourFour, barCount: 1, gridResolution: 8, levels, durations: durations);

        var restored = asset.ToDurationGrid();
        Assert.Equal(2, restored[0]);
        Assert.Null(restored[2]);   // attack without written duration
        Assert.Null(restored[1]);   // no attack
    }

    [Fact]
    public void RegistryJson_RoundTripsWrittenDurations()
    {
        var levels = MakeLevels(8, (0, 8), (4, 5));
        var durations = new int?[8];
        durations[0] = 2;

        var asset = RhythmAsset.FromLevelGrid(
            "Json Durations", FourFour, barCount: 1, gridResolution: 8, levels, durations: durations);

        string json = RhythmAssetRegistry.SerializeAssets(new[] { asset });
        var loaded = RhythmAssetRegistry.DeserializeAssets(json).Single();

        Assert.Equal(2, loaded.Onsets[0].DurationPositions);
        Assert.Null(loaded.Onsets[1].DurationPositions);
    }

    [Fact]
    public void RegistryJson_RoundTripsAssets()
    {
        var a = RhythmAsset.FromLevelGrid(
            "Json A", new TimeSignature(6, 8), barCount: 3, gridResolution: 12,
            MakeLevels(36, (0, 8), (12, 7), (30, 2)),
            meterId: "abc123", meterLabel: "6-8_Compound",
            createdUtc: new DateTime(2026, 7, 5, 12, 0, 0, DateTimeKind.Utc));
        var b = RhythmAsset.FromLevelGrid(
            "Json B", FourFour, barCount: 1, gridResolution: 4,
            MakeLevels(4, (0, 8)));

        string json = RhythmAssetRegistry.SerializeAssets(new[] { a, b });
        var loaded = RhythmAssetRegistry.DeserializeAssets(json)
            .ToDictionary(r => r.ResourceNameId);

        Assert.Equal(2, loaded.Count);

        var la = loaded["Json A"];
        Assert.Equal(a.Signature, la.Signature);
        Assert.Equal(a.MeterId, la.MeterId);
        Assert.Equal(a.MeterLabel, la.MeterLabel);
        Assert.Equal(a.BarCount, la.BarCount);
        Assert.Equal(a.GridResolution, la.GridResolution);
        Assert.Equal(a.Onsets.ToArray(), la.Onsets.ToArray());
        Assert.Equal(a.CreatedUtc, la.CreatedUtc);

        var lb = loaded["Json B"];
        Assert.Equal(b.ToLevelGrid(), lb.ToLevelGrid());
    }

    [Fact]
    public void RegistryJson_RoundTripsTheGenerationRecipe()
    {
        // D198 point 4: the recipe rides on the saved asset so a generated rhythm
        // can be regenerated and edited at the recipe level. A hand-authored asset
        // (no recipe) stays recipe-free through the round trip.
        var recipe = new Zylafaun.Services.Generators.Periodicity.RhythmRecipe
        {
            Sources = new[]
            {
                new Zylafaun.Services.Generators.Periodicity.RhythmSourceSet
                {
                    Clocks = new[] { new Zylafaun.Services.Generators.Periodicity.PeriodicSourceSpec(3), new Zylafaun.Services.Generators.Periodicity.PeriodicSourceSpec(5) },
                    SpanPositions = 15
                }
            },
            Pipeline = new Zylafaun.Services.Generators.Periodicity.RhythmTransformStep[]
            {
                new Zylafaun.Services.Generators.Periodicity.RotateStep(2)
            },
            Seed = 99
        };

        var generated = RhythmAsset.FromLevelGrid(
            "With Recipe", FourFour, barCount: 1, gridResolution: 8, MakeLevels(8, (0, 8))) with
        { Recipe = recipe };
        var manual = RhythmAsset.FromLevelGrid(
            "By Hand", FourFour, barCount: 1, gridResolution: 8, MakeLevels(8, (0, 8)));

        string json = RhythmAssetRegistry.SerializeAssets(new[] { generated, manual });
        var loaded = RhythmAssetRegistry.DeserializeAssets(json).ToDictionary(r => r.ResourceNameId);

        var loadedRecipe = loaded["With Recipe"].Recipe;
        Assert.NotNull(loadedRecipe);
        Assert.Equal(99UL, loadedRecipe!.Seed);
        Assert.Equal(15, loadedRecipe.Sources[0].SpanPositions);
        var rotate = Assert.IsType<Zylafaun.Services.Generators.Periodicity.RotateStep>(
            Assert.Single(loadedRecipe.Pipeline));
        Assert.Equal(2, rotate.Offset);

        Assert.Null(loaded["By Hand"].Recipe);
    }

    [Fact]
    public void RegistryJson_RoundTripsTheTemplateRecipe()
    {
        // D242: a template realization's recipe — template name, slider parameters,
        // seed — rides on the saved asset so the realization can be re-realized.
        // A hand-authored asset stays free of it through the round trip.
        var templateRecipe = new Zylafaun.Services.Generators.Periodicity.RhythmTemplateRecipe
        {
            TemplateName = "Waltz 3/4",
            Parameters = new Zylafaun.Services.Generators.Periodicity.RhythmTemplateParameters
            {
                Density = 0.25,
                Syncopation = 0.1,
                CellFidelity = 0.9,
                StyleStrength = 0.8,
                ChoiceFreedom = 0.5
            },
            Seed = 4242
        };

        var realized = RhythmAsset.FromLevelGrid(
            "From Template", FourFour, barCount: 1, gridResolution: 8, MakeLevels(8, (0, 8))) with
        { TemplateRecipe = templateRecipe };
        var manual = RhythmAsset.FromLevelGrid(
            "By Hand", FourFour, barCount: 1, gridResolution: 8, MakeLevels(8, (0, 8)));

        string json = RhythmAssetRegistry.SerializeAssets(new[] { realized, manual });
        var loaded = RhythmAssetRegistry.DeserializeAssets(json).ToDictionary(r => r.ResourceNameId);

        var loadedRecipe = loaded["From Template"].TemplateRecipe;
        Assert.NotNull(loadedRecipe);
        Assert.Equal("Waltz 3/4", loadedRecipe!.TemplateName);
        Assert.Equal(4242UL, loadedRecipe.Seed);
        Assert.Equal(0.25, loadedRecipe.Parameters.Density);
        Assert.Equal(0.1, loadedRecipe.Parameters.Syncopation);
        Assert.Equal(0.9, loadedRecipe.Parameters.CellFidelity);
        Assert.Equal(0.8, loadedRecipe.Parameters.StyleStrength);
        Assert.Equal(0.5, loadedRecipe.Parameters.ChoiceFreedom);

        Assert.Null(loaded["By Hand"].TemplateRecipe);
        Assert.Null(loaded["From Template"].Recipe);
    }

    // ── System cells (plan phase 8a): provenance + seed-once behavior ──

    [Fact]
    public void SystemCells_AreShortFlaggedSurfaceDescriptors()
    {
        foreach (var cell in Zylafaun.Services.SystemTraditionalRhythms.All)
        {
            Assert.True(cell.IsSystemRhythm, $"'{cell.ResourceNameId}' must carry system provenance.");
            Assert.NotEmpty(cell.Onsets);
        }
    }

    [Fact]
    public void BossaNovaCell_MatchesTheSpecification_AndItsRecipeRegeneratesIt()
    {
        var cell = Zylafaun.Services.SystemTraditionalRhythms.All
            .Single(c => c.ResourceNameId == "Bossa-Nova Timeline");

        // §11: attacks at 0,3,6,10,13 of 16 sixteenths; §10.1 accents 1,0,0,1,0 as
        // grid levels 2,1,1,2,1 under the 0-based mapping.
        Assert.Equal(new[] { 0, 3, 6, 10, 13 }, cell.Onsets.Select(o => o.Index));
        Assert.Equal(new[] { 2, 1, 1, 2, 1 }, cell.Onsets.Select(o => o.Level));

        // The attached recipe is not decoration: run it and the surface comes back.
        var run = Zylafaun.Services.Generators.Periodicity.RhythmRecipeRunner.Generate(cell.Recipe!);
        Assert.True(run.Success, run.FailureReason);
        Assert.Equal(new[] { 3, 3, 4, 3, 3 }, run.Rhythm!.Events.Select(e => e.Duration));
        Assert.Equal(new[] { 1, 0, 0, 1, 0 }, run.Rhythm!.Events.Select(e => e.Accent));
    }

    [Fact]
    public void SystemCellSeeding_SeedsOnce_AndTheUsersActionsStand()
    {
        var cells = Zylafaun.Services.SystemTraditionalRhythms.All;
        var assets = new Dictionary<string, RhythmAsset>(StringComparer.Ordinal);
        var seeded = new HashSet<string>(StringComparer.Ordinal);

        // First launch: every cell lands.
        Assert.True(RhythmAssetRegistry.ApplySystemRhythmSeeding(assets, seeded, cells));
        Assert.All(cells, c => Assert.True(assets.ContainsKey(c.ResourceNameId)));

        // Later launches: nothing changes.
        Assert.False(RhythmAssetRegistry.ApplySystemRhythmSeeding(assets, seeded, cells));

        // The user deletes a cell: it stays deleted at the next launch.
        assets.Remove(cells[0].ResourceNameId);
        Assert.False(RhythmAssetRegistry.ApplySystemRhythmSeeding(assets, seeded, cells));
        Assert.False(assets.ContainsKey(cells[0].ResourceNameId));

        // A user asset already under a system name is never overwritten, even on a
        // first seeding of that name.
        var freshAssets = new Dictionary<string, RhythmAsset>(StringComparer.Ordinal);
        var freshSeeded = new HashSet<string>(StringComparer.Ordinal);
        var usersOwn = RhythmAsset.FromLevelGrid(
            cells[0].ResourceNameId, FourFour, barCount: 1, gridResolution: 4, MakeLevels(4, (0, 8)));
        freshAssets[usersOwn.ResourceNameId] = usersOwn;
        RhythmAssetRegistry.ApplySystemRhythmSeeding(freshAssets, freshSeeded, cells);
        Assert.False(freshAssets[usersOwn.ResourceNameId].IsSystemRhythm);
    }

    [Fact]
    public void SystemCellSeeding_RefreshesAnUntouchedCopy_ButNotTheUsersOwn()
    {
        var cells = Zylafaun.Services.SystemTraditionalRhythms.All;
        var assets = new Dictionary<string, RhythmAsset>(StringComparer.Ordinal);
        var seeded = new HashSet<string>(StringComparer.Ordinal);
        RhythmAssetRegistry.ApplySystemRhythmSeeding(assets, seeded, cells);

        // An earlier build's geometry for a cell the user never touched: the next
        // seeding pass replaces it with the compiled one.
        string name = cells[0].ResourceNameId;
        assets[name] = RhythmAsset.FromLevelGrid(
            name, FourFour, barCount: 1, gridResolution: 4, MakeLevels(4, (0, 1)))
            with
        { IsSystemRhythm = true };
        Assert.True(RhythmAssetRegistry.ApplySystemRhythmSeeding(assets, seeded, cells));
        Assert.Equal(cells[0].GridResolution, assets[name].GridResolution);
        Assert.Equal(cells[0].Onsets.Length, assets[name].Onsets.Length);

        // The same grid under the user's own name keeps its edits: provenance false
        // means the copy is his, and a refresh must not reach it.
        assets[name] = RhythmAsset.FromLevelGrid(
            name, FourFour, barCount: 1, gridResolution: 4, MakeLevels(4, (0, 8)));
        Assert.False(RhythmAssetRegistry.ApplySystemRhythmSeeding(assets, seeded, cells));
        Assert.Equal(8, assets[name].Onsets.Single().Level);
    }

    [Fact]
    public void ARetiredSystemCell_IsRemovedFromTheStore_UnlessItIsTheUsersOwn()
    {
        var cells = Zylafaun.Services.SystemTraditionalRhythms.All;
        var retired = new[] { "Bo Diddley Beat" };

        // A copy left behind by a build that still shipped the cell: it goes, and its
        // name leaves the seeded set.
        var assets = new Dictionary<string, RhythmAsset>(StringComparer.Ordinal);
        var seeded = new HashSet<string>(StringComparer.Ordinal) { retired[0] };
        assets[retired[0]] = RhythmAsset.FromLevelGrid(
            retired[0], FourFour, barCount: 1, gridResolution: 4, MakeLevels(4, (0, 1)))
            with
        { IsSystemRhythm = true };

        Assert.True(RhythmAssetRegistry.ApplySystemRhythmSeeding(assets, seeded, cells, retired));
        Assert.False(assets.ContainsKey(retired[0]));
        Assert.DoesNotContain(retired[0], seeded);

        // The user's own asset under the same name is his work and is never removed.
        var usersOwn = new Dictionary<string, RhythmAsset>(StringComparer.Ordinal)
        {
            [retired[0]] = RhythmAsset.FromLevelGrid(
                retired[0], FourFour, barCount: 1, gridResolution: 4, MakeLevels(4, (0, 8)))
        };
        RhythmAssetRegistry.ApplySystemRhythmSeeding(
            usersOwn, new HashSet<string>(StringComparer.Ordinal), cells, retired);
        Assert.True(usersOwn.ContainsKey(retired[0]));
        Assert.Equal(8, usersOwn[retired[0]].Onsets.Single().Level);
    }

    [Fact]
    public void RegistryJson_RoundTripsProvenanceAndSeededNames()
    {
        var cell = Zylafaun.Services.SystemTraditionalRhythms.All[0];
        var manual = RhythmAsset.FromLevelGrid(
            "Plain", FourFour, barCount: 1, gridResolution: 8, MakeLevels(8, (0, 8)));

        string json = RhythmAssetRegistry.SerializeAssets(
            new[] { cell, manual }, new[] { cell.ResourceNameId });
        var (loaded, seeded) = RhythmAssetRegistry.DeserializeStore(json);

        Assert.Equal(new[] { cell.ResourceNameId }, seeded);
        Assert.True(loaded.Single(a => a.ResourceNameId == cell.ResourceNameId).IsSystemRhythm);
        Assert.False(loaded.Single(a => a.ResourceNameId == "Plain").IsSystemRhythm);
    }

    private static int[] MakeLevels(int length, params (int Index, int Level)[] onsets)
    {
        var levels = new int[length];
        foreach (var (index, level) in onsets)
            levels[index] = level;
        return levels;
    }
}
