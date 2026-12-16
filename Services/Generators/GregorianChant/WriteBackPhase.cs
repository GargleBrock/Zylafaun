using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Applies all post-generation tree mutations in a single, auditable phase.
///
/// <para>During generation, word and unit nodes accumulate derived values
/// (durations, schematics, differentia IDs).  WriteBackPhase consolidates the
/// structural mutations — back-propagation and reprise duration mirroring —
/// that must run after all unit results are complete.</para>
///
/// <para>This is Step 8 of the pipeline refactor: making tree writes visible as a
/// distinct phase rather than side-effects scattered through generation code.
/// Word-level mutations (Duration, LastSchematic) remain inside the unit strategies
/// for now and will migrate here in a subsequent pass once the strategy contracts
/// are updated to return deltas rather than applying them inline.</para>
/// </summary>
public static class WriteBackPhase
{
    /// <summary>
    /// Applies structural tree mutations that depend on the completed
    /// <paramref name="results"/>: back-propagates durations bottom-up, then
    /// mirrors each reprise unit's duration from its source unit.
    /// </summary>
    public static void Apply(
        IReadOnlyList<ChantMelodyGenerator.ChantUnitResult> results,
        ChantSuiteNode root)
    {
        // Phase 7a: bottom-up duration back-propagation so every non-leaf node
        // reflects the sum of its children's generated note counts.
        ChantMelodyGenerator.BackPropagateDurations(root);

        // Phase 7b: reprise units have no children, so BackPropagateDurations is
        // a no-op for them.  Mirror the source unit's post-propagation duration
        // directly so the structural timeline shows matching widths.
        var unitSnapshots = root.Children.OfType<ChantUnitNode>().ToList();
        foreach (var child in unitSnapshots)
        {
            if (child.IsReprise && child.RepriseSourceIndex >= 0)
            {
                var source = unitSnapshots.ElementAtOrDefault(child.RepriseSourceIndex);
                if (source is not null)
                    child.Duration = source.Duration;
            }
        }
    }
}
