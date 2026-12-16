using System.Collections.Immutable;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Resolves a <see cref="MelodicSegmentKind"/> to its executable
/// <see cref="IMelodicSegmentBehavior"/>. Sits beside
/// <see cref="MelodicSegmentBehaviorRegistry"/> (which continues to own per-kind
/// metadata) and is the single dispatch point used by
/// <see cref="ChantWordProjector"/>.
///
/// Today every kind resolves to a <see cref="DefaultMelodicSegmentBehavior"/>
/// because all per-kind variation is metadata-driven. Specialized behaviors can
/// be plugged in via <see cref="Override"/> when a kind requires a divergent
/// realization path.
/// </summary>
public static class MelodicSegmentBehaviorDispatcher
{
    private static ImmutableDictionary<MelodicSegmentKind, IMelodicSegmentBehavior> _behaviors =
        BuildDefaultBehaviors();

    private static ImmutableDictionary<MelodicSegmentKind, IMelodicSegmentBehavior> BuildDefaultBehaviors() =>
        Enum.GetValues<MelodicSegmentKind>()
            .ToImmutableDictionary(
                kind => kind,
                kind => (IMelodicSegmentBehavior)new DefaultMelodicSegmentBehavior(kind));

    /// <summary>
    /// Resolve the executable behavior for the given kind. Always returns a
    /// non-null instance; missing entries surface as <see cref="InvalidOperationException"/>
    /// so taxonomy drift is caught loudly rather than producing silent empty
    /// realizations.
    /// </summary>
    public static IMelodicSegmentBehavior Resolve(MelodicSegmentKind kind)
    {
        if (_behaviors.TryGetValue(kind, out var behavior))
            return behavior;

        throw new InvalidOperationException(
            $"No IMelodicSegmentBehavior registered for {kind}.");
    }

    /// <summary>
    /// Replace (or install) the executable behavior for a specific kind.
    /// Intended for specialization and for test isolation; production code
    /// should rely on the default registration.
    /// </summary>
    public static void Override(MelodicSegmentKind kind, IMelodicSegmentBehavior behavior)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        if (behavior.Kind != kind)
            throw new ArgumentException(
                $"Behavior reports Kind={behavior.Kind} but was registered for {kind}.",
                nameof(behavior));

        _behaviors = _behaviors.SetItem(kind, behavior);
    }

    /// <summary>
    /// Restore the default (every-kind → <see cref="DefaultMelodicSegmentBehavior"/>)
    /// registration. Used by tests to undo <see cref="Override"/> calls.
    /// </summary>
    public static void ResetToDefaults()
    {
        _behaviors = BuildDefaultBehaviors();
    }

    /// <summary>Snapshot of the current dispatch table.</summary>
    public static IReadOnlyDictionary<MelodicSegmentKind, IMelodicSegmentBehavior> All => _behaviors;
}
