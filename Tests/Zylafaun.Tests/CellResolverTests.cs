using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

namespace Zylafaun.Tests;

/// <summary>
/// Unit tests for <see cref="CellResolver"/>. The resolver is the authoritative
/// cadential micro-realization service: when any cell coverage exists for a
/// <c>(Mode, Function, TargetRole)</c> slot, it must be the source of truth.
/// These tests pin the contract: deterministic weighted picking, zero-weight
/// exclusion, missing-slot handling, union of system + user catalogs, defensive
/// validation of invalid inputs, and exhaustive coverage of the 16 built-in slots.
/// </summary>
public class CellResolverTests
{
    // ──────────────────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────────────────

    private static FunctionalCellSet Set(
        string id,
        int mode,
        CellFunction function,
        CellTargetRole targetRole,
        double setWeight,
        params (int[] degrees, double weight)[] variants)
        => new()
        {
            Id = id,
            CellKind = CellKind.FinalResolutionCell,
            Mode = mode,
            ModeFinal = "D",
            Function = function,
            TargetRole = targetRole,
            TargetPitch = "A",
            TargetOffsetFromFinal = 4,
            Provenance = id.StartsWith("M") ? "system" : "user",
            Weight = setWeight,
            Cells = variants
                .Select(v => new SyllableCell
                {
                    FinalRelative = v.degrees.ToImmutableArray(),
                    PitchSequence = ImmutableArray<string>.Empty,
                    Weight = v.weight
                })
                .ToImmutableArray()
        };

    // ──────────────────────────────────────────────────────────
    // Built-in catalog: exhaustive 18-slot coverage (9 modes × 2 functions)
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Builtin_Catalog_Resolves_Every_Mediatio_Tenor_Slot()
    {
        // The seed library defines a Mediatio→Tenor set for every mode 1..9
        // (octoechos plus the Aeolian extension, which inherits the patterns).
        // This test pins that contract; if a mode is removed from the seed,
        // the orchestrator's cadential path would silently fall back, and
        // we want a loud failure here instead.
        var resolver = new CellResolver(BuiltInFunctionalCellSets.All);
        for (int mode = 1; mode <= 9; mode++)
        {
            var ok = resolver.TryResolve(
                new CellSlotRequest(mode, CellFunction.Mediatio, CellTargetRole.Tenor),
                new Random(Seed: mode),
                out var resolution);
            Assert.True(ok, $"Mode {mode} Mediatio→Tenor should be covered by the seed library.");
            Assert.NotNull(resolution);
            Assert.Equal(mode, resolution!.Set.Mode);
            Assert.Equal(CellFunction.Mediatio, resolution.Set.Function);
            Assert.Equal(CellTargetRole.Tenor, resolution.Set.TargetRole);
            Assert.False(resolution.FinalRelative.IsDefaultOrEmpty);
        }
    }

    [Fact]
    public void Builtin_Catalog_Resolves_Every_PhraseFinal_ModeFinal_Slot()
    {
        var resolver = new CellResolver(BuiltInFunctionalCellSets.All);
        for (int mode = 1; mode <= 9; mode++)
        {
            var ok = resolver.TryResolve(
                new CellSlotRequest(mode, CellFunction.PhraseFinal, CellTargetRole.ModeFinal),
                new Random(Seed: mode),
                out var resolution);
            Assert.True(ok, $"Mode {mode} PhraseFinal→ModeFinal should be covered by the seed library.");
            Assert.NotNull(resolution);
            // The seed library's PhraseFinal cells always land on degree 0 (the final).
            Assert.Equal(0, resolution!.FinalRelative[^1]);
        }
    }

    [Fact]
    public void ResolveAll_Returns_Both_Variants_For_A_Builtin_Slot()
    {
        // The seed library packs two variants (3-note + 2-note ridge) per slot.
        var resolver = new CellResolver(BuiltInFunctionalCellSets.All);
        var pairs = resolver
            .ResolveAll(new CellSlotRequest(1, CellFunction.Mediatio, CellTargetRole.Tenor))
            .ToList();
        Assert.Equal(2, pairs.Count);
        Assert.All(pairs, p => Assert.Equal("M1_Mediatio_Final_Cells", p.Set.Id));
    }

    // ──────────────────────────────────────────────────────────
    // Determinism
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void TryResolve_Is_Deterministic_For_Same_Seed()
    {
        var resolver = new CellResolver(BuiltInFunctionalCellSets.All);
        var req = new CellSlotRequest(1, CellFunction.Mediatio, CellTargetRole.Tenor);

        Assert.True(resolver.TryResolve(req, new Random(42), out var a));
        Assert.True(resolver.TryResolve(req, new Random(42), out var b));
        Assert.Equal(a!.Variant.FinalRelative, b!.Variant.FinalRelative);
    }

    [Fact]
    public void TryResolve_Different_Seeds_Can_Pick_Different_Variants()
    {
        // Two equally-weighted variants; some pair of seeds must split them.
        // We try a small range of seeds and assert the picked variants are not
        // all identical — a weaker but seed-stable assertion than naming a seed.
        var resolver = new CellResolver(BuiltInFunctionalCellSets.All);
        var req = new CellSlotRequest(1, CellFunction.Mediatio, CellTargetRole.Tenor);
        var seen = new HashSet<int>();
        for (int s = 0; s < 32; s++)
        {
            Assert.True(resolver.TryResolve(req, new Random(s), out var r));
            seen.Add(r!.Variant.FinalRelative.Length);
        }
        Assert.True(seen.Count > 1,
            "Across 32 seeds the picker should select both the 3-note and 2-note variants at least once.");
    }

    // ──────────────────────────────────────────────────────────
    // Weight semantics
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void ZeroWeight_Variant_Is_Never_Picked()
    {
        // One variant at weight 0 must be excluded; the surviving variant must
        // be returned every time, regardless of seed.
        var set = Set("M1_Test", 1, CellFunction.Mediatio, CellTargetRole.Tenor,
            setWeight: 1.0,
            variants: new[]
            {
                (degrees: new[] { 4, 3, 4 }, weight: 0.0),  // excluded
                (degrees: new[] { 3, 4 },     weight: 1.0)  // sole survivor
            });
        var resolver = new CellResolver(new[] { set });
        var req = new CellSlotRequest(1, CellFunction.Mediatio, CellTargetRole.Tenor);

        for (int s = 0; s < 16; s++)
        {
            Assert.True(resolver.TryResolve(req, new Random(s), out var r));
            Assert.Equal(new[] { 3, 4 }, r!.FinalRelative);
        }
    }

    [Fact]
    public void ZeroWeight_Set_Is_Never_Picked()
    {
        var excluded = Set("M1_Excluded", 1, CellFunction.Mediatio, CellTargetRole.Tenor,
            setWeight: 0.0,
            variants: new[] { (new[] { 9, 9 }, 1.0) });
        var kept = Set("M1_Kept", 1, CellFunction.Mediatio, CellTargetRole.Tenor,
            setWeight: 1.0,
            variants: new[] { (new[] { 4, 3, 4 }, 1.0) });
        var resolver = new CellResolver(new[] { excluded, kept });
        var req = new CellSlotRequest(1, CellFunction.Mediatio, CellTargetRole.Tenor);

        for (int s = 0; s < 16; s++)
        {
            Assert.True(resolver.TryResolve(req, new Random(s), out var r));
            Assert.Equal("M1_Kept", r!.Set.Id);
        }
    }

    [Fact]
    public void Set_With_Only_ZeroWeight_Variants_Is_Skipped()
    {
        // A set whose every variant is weight-0 contributes no usable mass and
        // must not be selectable, even if its own set-weight is positive.
        var dead = Set("M1_AllDead", 1, CellFunction.Mediatio, CellTargetRole.Tenor,
            setWeight: 5.0,
            variants: new[] { (new[] { 1 }, 0.0), (new[] { 2 }, 0.0) });
        var live = Set("M1_Live", 1, CellFunction.Mediatio, CellTargetRole.Tenor,
            setWeight: 1.0,
            variants: new[] { (new[] { 4, 3, 4 }, 1.0) });
        var resolver = new CellResolver(new[] { dead, live });
        var req = new CellSlotRequest(1, CellFunction.Mediatio, CellTargetRole.Tenor);

        for (int s = 0; s < 16; s++)
        {
            Assert.True(resolver.TryResolve(req, new Random(s), out var r));
            Assert.Equal("M1_Live", r!.Set.Id);
        }
    }

    [Fact]
    public void Negative_Set_Weight_Throws_On_Construction()
    {
        var bad = Set("M1_Bad", 1, CellFunction.Mediatio, CellTargetRole.Tenor,
            setWeight: -1.0,
            variants: new[] { (new[] { 4 }, 1.0) });
        Assert.Throws<ArgumentException>(() => new CellResolver(new[] { bad }));
    }

    [Fact]
    public void Negative_Variant_Weight_Throws_On_Construction()
    {
        var bad = Set("M1_Bad", 1, CellFunction.Mediatio, CellTargetRole.Tenor,
            setWeight: 1.0,
            variants: new[] { (new[] { 4 }, -0.5) });
        Assert.Throws<ArgumentException>(() => new CellResolver(new[] { bad }));
    }

    // ──────────────────────────────────────────────────────────
    // Missing slot
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void TryResolve_Returns_False_When_No_Coverage()
    {
        // No set in the catalog matches mode 4 with TargetRole.ModeFinal under Mediatio
        // — Mediatio in the seed library targets Tenor, not ModeFinal.
        var resolver = new CellResolver(BuiltInFunctionalCellSets.All);
        var ok = resolver.TryResolve(
            new CellSlotRequest(4, CellFunction.Mediatio, CellTargetRole.ModeFinal),
            new Random(0),
            out var r);
        Assert.False(ok);
        Assert.Null(r);
    }

    // ──────────────────────────────────────────────────────────
    // System + user union (X-set future-proofing)
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Union_Catalog_Lets_User_X_Set_Cover_Same_Slot_As_System_M_Set()
    {
        // The X-set covers the same M1 Mediatio→Tenor slot. With both at weight 1
        // either may be chosen; ResolveAll must enumerate both sources.
        var x = Set("X1_Mediatio_Final_Cells", 1, CellFunction.Mediatio, CellTargetRole.Tenor,
            setWeight: 1.0,
            variants: new[] { (new[] { 5, 4, 5 }, 1.0) });

        var catalog = BuiltInFunctionalCellSets.All.Add(x);
        var resolver = new CellResolver(catalog);

        var ids = resolver
            .ResolveAll(new CellSlotRequest(1, CellFunction.Mediatio, CellTargetRole.Tenor))
            .Select(p => p.Set.Id)
            .Distinct()
            .OrderBy(s => s)
            .ToArray();

        Assert.Equal(new[] { "M1_Mediatio_Final_Cells", "X1_Mediatio_Final_Cells" }, ids);
    }

    [Fact]
    public void Heavy_X_Set_Dominates_Selection_Distribution()
    {
        // Statistical sanity check: an X-set weighted 1000× a single M-set should
        // dominate selection across many seeds. We don't pin an exact count — we
        // assert it's the overwhelming majority.
        var m = Set("M1_Only", 1, CellFunction.Mediatio, CellTargetRole.Tenor,
            setWeight: 1.0,
            variants: new[] { (new[] { 4, 3, 4 }, 1.0) });
        var x = Set("X1_Heavy", 1, CellFunction.Mediatio, CellTargetRole.Tenor,
            setWeight: 1000.0,
            variants: new[] { (new[] { 5, 4, 5 }, 1.0) });
        var resolver = new CellResolver(new[] { m, x });
        var req = new CellSlotRequest(1, CellFunction.Mediatio, CellTargetRole.Tenor);

        int xPicks = 0;
        const int trials = 200;
        for (int s = 0; s < trials; s++)
        {
            Assert.True(resolver.TryResolve(req, new Random(s), out var r));
            if (r!.Set.Id == "X1_Heavy") xPicks++;
        }
        Assert.True(xPicks >= trials * 0.95,
            $"Expected the 1000× weighted set to win at least 95% of {trials} trials; got {xPicks}.");
    }

    // ──────────────────────────────────────────────────────────
    // Defensive input validation
    // ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10)] // 9 is now valid (Aeolian)
    public void Invalid_Mode_Throws(int mode)
    {
        var resolver = new CellResolver(BuiltInFunctionalCellSets.All);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            resolver.TryResolve(
                new CellSlotRequest(mode, CellFunction.Mediatio, CellTargetRole.Tenor),
                new Random(0),
                out _));
    }

    [Fact]
    public void Unknown_Function_Throws()
    {
        var resolver = new CellResolver(BuiltInFunctionalCellSets.All);
        Assert.Throws<ArgumentException>(() =>
            resolver.TryResolve(
                new CellSlotRequest(1, CellFunction.Unknown, CellTargetRole.Tenor),
                new Random(0),
                out _));
    }

    [Fact]
    public void Unknown_TargetRole_Throws()
    {
        var resolver = new CellResolver(BuiltInFunctionalCellSets.All);
        Assert.Throws<ArgumentException>(() =>
            resolver.TryResolve(
                new CellSlotRequest(1, CellFunction.Mediatio, CellTargetRole.Unknown),
                new Random(0),
                out _));
    }

    [Fact]
    public void Null_Catalog_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new CellResolver(null!));
    }

    [Fact]
    public void Null_Rng_Throws()
    {
        var resolver = new CellResolver(BuiltInFunctionalCellSets.All);
        Assert.Throws<ArgumentNullException>(() =>
            resolver.TryResolve(
                new CellSlotRequest(1, CellFunction.Mediatio, CellTargetRole.Tenor),
                null!,
                out _));
    }
}
