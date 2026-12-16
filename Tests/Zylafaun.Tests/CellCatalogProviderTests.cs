using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

namespace Zylafaun.Tests;

/// <summary>
/// Unit tests for <see cref="CellCatalogProvider"/>. The provider is the runtime
/// owner of the merged system+user cell catalog and the <see cref="CellResolver"/>
/// built from it. These tests pin: lazy first-read behavior, that the snapshot
/// equals the built-ins when no user file exists, that <see cref="CellCatalogProvider.Refresh"/>
/// observes user-file changes, that user Id collisions override the system entry,
/// and that <see cref="CellCatalogProvider.Current"/> exposes a working resolver.
///
/// Tests use an isolated temp folder per instance so they don't touch the real
/// %AppData%\Zylafaun\Cells store.
/// </summary>
public class CellCatalogProviderTests : IDisposable
{
    private readonly string _tempFolder;

    public CellCatalogProviderTests()
    {
        _tempFolder = Path.Combine(Path.GetTempPath(), "Zy_CellCatalogProviderTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempFolder);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempFolder, recursive: true); } catch { /* best-effort */ }
    }

    private FunctionalCellSetStore NewStore() => new(_tempFolder);

    // ──────────────────────────────────────────────────────────
    // Lazy load + snapshot
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Catalog_With_No_User_File_Equals_BuiltIns()
    {
        var provider = new CellCatalogProvider(NewStore());

        var catalog = provider.Catalog;

        Assert.Equal(BuiltInFunctionalCellSets.All.Length, catalog.Length);
        foreach (var builtin in BuiltInFunctionalCellSets.All)
            Assert.Contains(catalog, c => string.Equals(c.Id, builtin.Id, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Current_Is_NonNull_And_Resolves_A_BuiltIn_Slot()
    {
        var provider = new CellCatalogProvider(NewStore());

        var resolver = provider.Current;

        // M1 Mediatio→Tenor exists in the seed library; this asserts the provider
        // built a usable resolver from the merged catalog rather than an empty one.
        var ok = resolver.TryResolve(
            new CellSlotRequest(Mode: 1, Function: CellFunction.Mediatio, TargetRole: CellTargetRole.Tenor),
            new Random(Seed: 1),
            out var resolution);

        Assert.True(ok);
        Assert.NotNull(resolution);
    }

    [Fact]
    public void Current_Is_Cached_Across_Reads()
    {
        var provider = new CellCatalogProvider(NewStore());

        var first = provider.Current;
        var second = provider.Current;

        Assert.Same(first, second);
    }

    // ──────────────────────────────────────────────────────────
    // Refresh round-trip
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Refresh_Picks_Up_New_User_Set_Written_After_First_Read()
    {
        var provider = new CellCatalogProvider(NewStore());

        // Force the lazy load to capture the built-in-only baseline.
        var baseline = provider.Catalog;
        Assert.DoesNotContain(baseline, s => s.Id == "U_Custom_Mediatio_Tenor_M1");

        // Write a brand-new user set via a separate store handle pointed at the
        // same temp folder, then ask the provider to re-read.
        var userSet = MakeUserSet("U_Custom_Mediatio_Tenor_M1", mode: 1,
            CellFunction.Mediatio, CellTargetRole.Tenor);
        NewStore().SaveUserSets(ImmutableArray.Create(userSet));

        provider.Refresh();

        Assert.Contains(provider.Catalog, s => s.Id == "U_Custom_Mediatio_Tenor_M1");
    }

    [Fact]
    public void Refresh_Rebuilds_Current_Resolver_Instance()
    {
        var provider = new CellCatalogProvider(NewStore());
        var before = provider.Current;

        provider.Refresh();
        var after = provider.Current;

        Assert.NotSame(before, after);
    }

    // ──────────────────────────────────────────────────────────
    // User Id override of system entry
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void User_Set_With_System_Id_Overrides_System_Entry()
    {
        // Reuse a known system Id so the merge rule fires.
        const string systemId = "M1_Mediatio_Final_Cells";
        Assert.Contains(BuiltInFunctionalCellSets.All, s => s.Id == systemId);

        var overrideSet = MakeUserSet(systemId, mode: 1,
            CellFunction.Mediatio, CellTargetRole.Tenor);
        NewStore().SaveUserSets(ImmutableArray.Create(overrideSet));

        var provider = new CellCatalogProvider(NewStore());

        var matches = provider.Catalog.Where(s =>
            string.Equals(s.Id, systemId, StringComparison.OrdinalIgnoreCase)).ToList();

        // Exactly one entry with this Id, and it must be the user version.
        Assert.Single(matches);
        Assert.Equal("user", matches[0].Provenance);
    }

    // ──────────────────────────────────────────────────────────
    // Default singleton + test seams
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Default_Returns_Same_Instance_Across_Reads()
    {
        // We don't override here, so we touch the real lazy default. Reading it twice
        // and comparing reference identity is enough to pin the singleton contract
        // without depending on the contents of the user's real cell library.
        var a = CellCatalogProvider.Default;
        var b = CellCatalogProvider.Default;

        Assert.Same(a, b);
    }

    [Fact]
    public void OverrideDefault_Redirects_Subsequent_Default_Reads()
    {
        var custom = new CellCatalogProvider(NewStore());
        try
        {
            CellCatalogProvider.OverrideDefault(custom);

            Assert.Same(custom, CellCatalogProvider.Default);
        }
        finally
        {
            // Always restore lazy creation so we don't leak the temp-store provider
            // into other tests that touch Default.
            CellCatalogProvider.ResetDefault();
        }
    }

    [Fact]
    public void ResetDefault_Restores_Lazy_Creation()
    {
        var custom = new CellCatalogProvider(NewStore());
        CellCatalogProvider.OverrideDefault(custom);
        CellCatalogProvider.ResetDefault();

        var afterReset = CellCatalogProvider.Default;

        Assert.NotSame(custom, afterReset);
    }

    [Fact]
    public void OverrideDefault_Throws_On_Null()
    {
        Assert.Throws<ArgumentNullException>(() => CellCatalogProvider.OverrideDefault(null!));
    }

    // ──────────────────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────────────────

    private static FunctionalCellSet MakeUserSet(
        string id,
        int mode,
        CellFunction function,
        CellTargetRole targetRole)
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
            Provenance = "user",
            Weight = 1.0,
            Cells = ImmutableArray.Create(new SyllableCell
            {
                FinalRelative = ImmutableArray.Create(4, 3, 4),
                PitchSequence = ImmutableArray<string>.Empty,
                Weight = 1.0
            })
        };
}
