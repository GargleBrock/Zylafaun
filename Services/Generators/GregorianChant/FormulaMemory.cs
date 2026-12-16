using System.Collections.Concurrent;
using System.Collections.Generic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Identity key for a <see cref="FormulaMotive"/> stored in
/// <see cref="FormulaMemory"/>. Combines the <see cref="MelodicSegmentKind"/>
/// with the modal context and a role identifier so distinct roles of the same
/// kind (e.g., two unrelated cento references, two differentiae) do not
/// collide while the same role recurring within a run hits the same entry.
/// </summary>
public readonly record struct FormulaMemoryKey(
    MelodicSegmentKind Kind,
    int Mode,
    string RoleId);

/// <summary>
/// Per-run memory of recurring melodic motives. Lifetime is bound to a single
/// chant generation invocation (one <see cref="ChantMelodyGenerator.GenerateMelodies"/>
/// call); never global, never static. Intended to be read/written by
/// <see cref="IMelodicSegmentBehavior"/> implementations through the
/// <see cref="MelodicSegmentRequest.FormulaMemory"/> hook so that segment kinds
/// flagged as recurring (opening cells, respond formulae, strophic modules,
/// melodic rhymes, thematic terminations, differentiae) reuse a single
/// realized motive rather than re-rolling stochastically each occurrence.
/// </summary>
public sealed class FormulaMemory
{
    private readonly ConcurrentDictionary<FormulaMemoryKey, FormulaMotive> _entries = new();

    /// <summary>Snapshot count of stored motives. Intended for diagnostics/tests.</summary>
    public int Count => _entries.Count;

    /// <summary>
    /// Try to retrieve a previously-stored motive. Returns false on a miss so
    /// the caller can realize and <see cref="Store"/> the result.
    /// </summary>
    public bool TryGet(FormulaMemoryKey key, out FormulaMotive motive)
    {
        if (_entries.TryGetValue(key, out var stored))
        {
            motive = stored;
            return true;
        }

        motive = null!;
        return false;
    }

    /// <summary>
    /// Store the motive under the given key. First-store wins: subsequent
    /// stores for the same key are ignored so the canonical shape stays
    /// stable for the lifetime of the memory instance.
    /// </summary>
    public void Store(FormulaMemoryKey key, FormulaMotive motive)
    {
        ArgumentNullException.ThrowIfNull(motive);
        _entries.TryAdd(key, motive);
    }

    /// <summary>Diagnostic snapshot of stored entries.</summary>
    public IReadOnlyDictionary<FormulaMemoryKey, FormulaMotive> Snapshot() =>
        new Dictionary<FormulaMemoryKey, FormulaMotive>(_entries);

    /// <summary>
    /// Puts the memory back as <paramref name="snapshot"/> held it (D294 hundredth amendment:
    /// an antiphon made again after a making that missed its drawn range forgets what that
    /// making stored, so only the kept making's formulas reach the units after it).
    /// </summary>
    public void RestoreTo(IReadOnlyDictionary<FormulaMemoryKey, FormulaMotive> snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _entries.Clear();
        foreach (var (key, motive) in snapshot) _entries[key] = motive;
    }

    /// <summary>
    /// Set of <see cref="MelodicSegmentKind"/>s whose realization is mediated
    /// through the formula memory. Other kinds bypass it entirely so their
    /// behavior remains identical to the pre-memory dispatch path.
    /// </summary>
    public static IReadOnlySet<MelodicSegmentKind> RecurringKinds { get; } =
        new HashSet<MelodicSegmentKind>
        {
            // The recurring kinds: the canonical Termination (formerly
            // MelodicRhyme/ThematicTermination) and the explicit conjunctive
            // closure (formerly Differentia).
            // D518 (2026-11-16): Body is NOT recurring. It once stood for the
            // respond formula and the strophic module; it is now the ordinary
            // interior word, and replaying it made every ordinary word of a
            // unit a copy of the unit's first (measured: 220 distinct note
            // sequences in 2,585 walker Body words).
            MelodicSegmentKind.Termination,
            MelodicSegmentKind.ConjunctiveClosure,
        };
}
