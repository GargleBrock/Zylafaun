using Xunit;

// The chant generation pipeline exposes process-global mutable statics —
// notably PseudoMetricRhythmAllocator.Parameters and SolesmesRhythmAllocator.Parameters.
// Several test classes mutate these and restore them per-test via IDisposable
// (save in the ctor, restore in Dispose), a pattern that is only correct under
// sequential execution. xUnit's default cross-class parallelism breaks it: while
// one class has a static mutated, a class running in parallel that reads the same
// static observes the wrong value, producing non-deterministic failures.
//
// Disable test-collection parallelization for the whole assembly so those
// save/restore patterns hold. The suite runs in ~1s, so the cost is negligible.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
