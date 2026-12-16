using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// Runtime owner of the active cell catalog and the <see cref="CellResolver"/> built
/// from it. The catalog is the merge of <see cref="BuiltInFunctionalCellSets.All"/>
/// (system <c>M*</c> seed) with the user-edited sets read from
/// <see cref="FunctionalCellSetStore"/>; the merge semantics (user <c>Id</c>
/// overrides system <c>Id</c>) are delegated to
/// <see cref="FunctionalCellSetStore.LoadAllMerged"/> so there is exactly one
/// implementation of that rule.
/// </summary>
/// <remarks>
/// The provider is lazy on first read and rebuilds on <see cref="Refresh"/>. A single
/// internal lock is sufficient: chant generation runs single-threaded today; the
/// editor publishes new cells from the dispatcher thread via <see cref="Refresh"/>,
/// and a generation reader briefly stalling on the lock is acceptable because the
/// merge is sub-millisecond on today's catalog size.
/// </remarks>
public sealed class CellCatalogProvider
{
    // ───────────────────────────────────────────────────────────
    // Process-wide default
    // ───────────────────────────────────────────────────────────

    private static readonly object s_defaultGate = new();
    private static CellCatalogProvider? s_default;

    /// <summary>
    /// Process-wide default provider, lazily constructed on first read against the
    /// real <c>%AppData%\Zylafaun\Cells</c> store. This is the well-known seam
    /// the chant generation pipeline reaches for; production code should consume
    /// this rather than constructing its own provider.
    /// </summary>
    public static CellCatalogProvider Default
    {
        get
        {
            // Double-checked: hot path takes no lock once initialized.
            var snapshot = s_default;
            if (snapshot is not null) return snapshot;
            lock (s_defaultGate)
            {
                s_default ??= new CellCatalogProvider();
                return s_default;
            }
        }
    }

    /// <summary>
    /// TEST SEAM ONLY. Replaces <see cref="Default"/> with the supplied provider
    /// (typically one backed by an isolated temp-folder store) so tests can pin
    /// the catalog without touching the user's real cell library. Pair with
    /// <see cref="ResetDefault"/> to restore lazy construction.
    /// </summary>
    public static void OverrideDefault(CellCatalogProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        lock (s_defaultGate)
        {
            s_default = provider;
        }
    }

    /// <summary>
    /// TEST SEAM ONLY. Clears any override installed by <see cref="OverrideDefault"/>
    /// so the next read of <see cref="Default"/> rebuilds against the real store.
    /// </summary>
    public static void ResetDefault()
    {
        lock (s_defaultGate)
        {
            s_default = null;
        }
    }

    // ───────────────────────────────────────────────────────────
    // Instance state
    // ───────────────────────────────────────────────────────────

    private readonly FunctionalCellSetStore _store;
    private readonly object _gate = new();

    private ImmutableArray<FunctionalCellSet> _catalog;
    private CellResolver? _resolver;
    private bool _loaded;

    /// <summary>
    /// Build a provider over <paramref name="store"/>, defaulting to a store that
    /// reads/writes the standard <c>%AppData%\Zylafaun\Cells</c> location.
    /// </summary>
    public CellCatalogProvider(FunctionalCellSetStore? store = null)
    {
        _store = store ?? new FunctionalCellSetStore();
        _catalog = ImmutableArray<FunctionalCellSet>.Empty;
    }

    /// <summary>
    /// The merged system+user catalog snapshot used to build <see cref="Current"/>.
    /// Useful for inspectors, debugging, and tests; the orchestrator should normally
    /// go through <see cref="Current"/> instead.
    /// </summary>
    public ImmutableArray<FunctionalCellSet> Catalog
    {
        get
        {
            EnsureLoaded();
            return _catalog;
        }
    }

    /// <summary>
    /// The current resolver. Built lazily on first access and rebuilt by
    /// <see cref="Refresh"/>. Always non-null — even an empty catalog yields a
    /// resolver that returns <c>false</c> from every <c>TryResolve</c>.
    /// </summary>
    public CellResolver Current
    {
        get
        {
            EnsureLoaded();
            // _resolver is assigned inside EnsureLoaded under the same lock; the
            // null-forgiving operator captures that invariant for the compiler.
            return _resolver!;
        }
    }

    /// <summary>
    /// Re-read the user catalog from disk and rebuild <see cref="Current"/>. Call
    /// this after the cell editor saves so the generator picks up the user's edits
    /// without a process restart.
    /// </summary>
    public void Refresh()
    {
        lock (_gate)
        {
            Reload();
        }
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        lock (_gate)
        {
            if (_loaded) return;
            Reload();
        }
    }

    private void Reload()
    {
        // The store owns the merge rule (system seed plus user sets, user Id wins on
        // collision). Calling it here keeps that rule single-sourced.
        _catalog = _store.LoadAllMerged();
        _resolver = new CellResolver(_catalog);
        _loaded = true;
    }
}
