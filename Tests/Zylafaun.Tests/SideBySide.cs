using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;

namespace Zylafaun.Tests;

/// <summary>
/// Composes several pieces at the same time, a thread for each, on the processors the test run may
/// use (ruling D619: "multiple cores should be used whenever available"). The composing code keeps
/// what belongs to one piece per thread, so the pieces are those composed one after another. A
/// switch of a test's own is set on the thread that composes: it must be [ThreadStatic]. For the
/// counterpoint only: the chant generator does not keep to its seed on several threads (ISS-255).
/// </summary>
internal static class SideBySide
{
    /// <summary>What <paramref name="compose"/> gives for each item, in the items' order.</summary>
    internal static TResult[] Compose<TItem, TResult>(IEnumerable<TItem> items, Func<TItem, TResult> compose)
    {
        var all = items.ToList();
        var results = new TResult[all.Count];
        try
        {
            Parallel.For(0, all.Count,
                new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(all.Count, Environment.ProcessorCount)) },
                i => results[i] = compose(all[i]));
        }
        catch (AggregateException failed)
        {
            // The first failure as it was thrown, so the report shows the assertion.
            ExceptionDispatchInfo.Capture(failed.Flatten().InnerExceptions[0]).Throw();
        }
        return results;
    }
}
