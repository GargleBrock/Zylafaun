# Periodicity Rhythms — Implementation Spec

Scope: Schillinger interference-technique rhythm generation + audit. No ring-algebra framing (rejected — see note at bottom). This is plain combinatorics on integer onset sets. Target: C# module for Zylafaun, blackboard/NRules-compatible.

## 1. Core data model

```csharp
namespace Zylafaun.Rhythm.Periodicity
{
    /// A single regular pulse stream. Period is in abstract time units
    /// (caller maps units -> actual note values, e.g. 1 unit = 1 sixteenth).
    public readonly record struct Generator(int Period)
    {
        public Generator {
            if (Period <= 0) throw new ArgumentOutOfRangeException(nameof(Period));
        }
    }

    /// Result of combining generators: onset positions within one full cycle.
    public sealed class Resultant
    {
        public int CycleLength { get; init; }          // lcm of all generator periods
        public IReadOnlyList<Generator> Generators { get; init; }
        public IReadOnlyList<int> Onsets { get; init; } // sorted, 0-based, within [0, CycleLength)
        public IReadOnlyList<int> Durations { get; init; } // gaps between consecutive onsets, wraps around
    }

    /// Result of auditing an arbitrary onset set.
    public sealed class AuditResult
    {
        public int DeclaredCycleLength { get; init; }
        public int TrueCycleLength { get; init; }       // minimal period found
        public bool IsReducible => TrueCycleLength < DeclaredCycleLength;
        public IReadOnlyList<Generator>? RecoveredGenerators { get; init; } // null if no clean factorization found
        public double InformationDensity { get; init; }  // onsets / cycle length, for flagging sparse/redundant generator sets
    }
}
```

## 2. Generation algorithm

```
GenerateResultant(generators[]):
    n = lcm(generators.periods)
    onsetSet = {}
    for each g in generators:
        for k in 0 .. (n/g.Period - 1):
            onsetSet.add(k * g.Period)
    sortedOnsets = sort(onsetSet)
    durations = consecutive differences, with wrap: last gap = n - sortedOnsets[last] + sortedOnsets[0]
    return Resultant(n, generators, sortedOnsets, durations)
```

Complexity trivial (O(n)); n rarely exceeds a few hundred for realistic generator sets. No need for CRT/coprime optimization unless generator counts get large (defer).

Edge case: single generator → resultant is trivially that generator's own pulse; still valid, tool should not special-case-reject it, just flag low information density in audit if ever run back through.

## 3. Audit algorithm (period detection)

Given an arbitrary onset set `S` over declared cycle length `n` (e.g. imported rhythm, hand-edited pattern):

```
FindTruePeriod(S, n):
    for d in divisors(n) ascending:
        if IsPeriodic(S, n, d):
            return d
    return n   // no shorter period found; n itself is minimal

IsPeriodic(S, n, d):
    // true iff translating the whole pattern by d maps S onto itself
    for each onset t in S:
        if (t + d) mod n not in S: return false
    return true
```

This is just brute-force divisor testing — cheap for musically realistic n (< 200). No need for FFT-based autocorrelation unless n gets large; not expected here.

### Recovering generators from an audited pattern

Not always possible (many onset sets aren't clean interference resultants at all — that's the point of the audit). Approach:

1. Compute true period `d` via `FindTruePeriod`.
2. Restrict to one cycle of length `d`.
3. Attempt to express the restricted onset set as a union of arithmetic progressions starting at 0 (candidate generator periods = divisors of `d`).
4. Try small combinations (2–4 generators) of divisor-periods and check if their union reproduces `S` exactly.
5. If found, report as `RecoveredGenerators`. If not found after reasonable search (bound combination count, e.g. up to 4-generator combos), report `null` — pattern is not a clean Schillinger resultant, which is itself useful audit information.

This step is best-effort, not guaranteed — say so in the API doc/XML comments, don't let it silently fail.

## 4. Public API surface (minimum for first pass)

```csharp
public static class PeriodicityRhythm
{
    public static Resultant Generate(params Generator[] generators);
    public static AuditResult Audit(IReadOnlyList<int> onsets, int cycleLength);
}
```

Keep pure/stateless — no dependency on blackboard session state at this layer. Blackboard integration (below) wraps this, not the reverse.

## 5. Blackboard/NRules integration points

- This module produces **onset facts** only (attack instants + durations). It does not itself decide idiom, form, or register.
- **Positioning in the generative tree (supersedes the earlier "Surface layer" framing).** An *assigned* rhythm is an **override the user may place at any division**, not a root-only fact. Its scope is that division's subtree — everything **above** it toward the surface — and a nearer assignment higher up re-overrides within its own region; placing it at the root is simply the whole-composition (maximal-scope) case. Realization *begins* from the assigned rhythm **within its scope**, and no branch is obliged to use it (see CLAUDE.md → "Rhythm assignment is an override placeable at any level"). Only where **no** assignment governs a point — generator periods *derived* downstream — does periodicity behave as a Surface-layer consumer of upstream Form/Idiom parameters. The flat "periodicity sits at the Surface layer" claim carried over from `IDIOM_FORM_SURFACE_MODEL.md` described only that derived case and must not be read as the general rule. Assignments must be editable on complete or partial trees (add/change/remove, including deleting and replacing a branch); incomplete trees stay saveable.
- Suggest a fact type `RhythmicResultantFact { CycleLength, Onsets, Durations, SourceGenerators }` inserted into the blackboard by whichever rule selects generator periods; downstream rules (accent/dynamics assignment, obligation-model weighting) consume it — do not have this module reach upstream.
- Audit is a **tooling/editor-facing operation**, not a blackboard inference step — it's for the user inspecting/importing a rhythm, not for runtime generation logic. Keep it decoupled; expose via UI/editor layer calling `PeriodicityRhythm.Audit` directly, not via NRules session.
- PRNG/determinism: generation here is fully deterministic given generator inputs — no seed needed at this layer. If upstream rules randomly select which generators to use, that seed lives upstream, not here.

## 6. Test cases to seed the test suite

- `Generate([2,3])` → cycle 6, onsets `{0,2,3,4}`, durations `{2,1,1,2}`.
- `Generate([2,4])` → cycle 4, onsets `{0,2}` (redundant generator, low density — verify audit flags this).
- `Generate([2,3,5])` → cycle 30, verify onset count matches inclusion-exclusion by hand for a spot check.
- `Audit` on a hand-built pattern that is actually period-4 but declared as cycle-8 → `IsReducible == true`, `TrueCycleLength == 4`.
- `Audit` on the exact output of `Generate([2,3])` → should round-trip: `RecoveredGenerators` recovers `{2,3}` (or an equivalent factorization).
- `Audit` on a genuinely non-resultant hand-edited pattern → `RecoveredGenerators == null`, still returns correct `TrueCycleLength`.

## Note on prior framing

An earlier pass expressed this as ideal/subgroup algebra over `Z_n` (ring-theoretic). That framing was an intuitive guess and is rejected per direction — treat this spec as the sole source of truth for implementation; no ring/ideal vocabulary should appear in code, comments, or the user-facing help file.
