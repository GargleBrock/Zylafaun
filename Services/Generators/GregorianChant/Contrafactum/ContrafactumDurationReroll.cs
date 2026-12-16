using System;
using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Tonal;

namespace Zylafaun.Services.Generators.GregorianChant.Contrafactum;

/// <summary>
/// Re-rolls a contrafactum repeat's per-note durations: same pitches, freely
/// re-timed rhythm. Each interior (non-cadence) note is rescaled by an independent,
/// seeded, bounded jitter; cadence-flagged notes (the structural skeleton — finals,
/// mediations) keep their allocated durations. The total span is NOT preserved — we
/// don't target a length, we just don't pin it — which is safe because
/// <see cref="SchematicProcessor"/> reconciles the word's <c>Length</c> to the
/// emitted total (<c>Length = cursor</c>). Deterministic for a given salt.
/// </summary>
public static class ContrafactumDurationReroll
{
    private const ChantNoteFlags CadenceMask =
          ChantNoteFlags.CadenceFinal
        | ChantNoteFlags.CadenceConfinal
        | ChantNoteFlags.CadenceInternal
        | ChantNoteFlags.CadenceTenor;

    /// <summary>Minimum chronons any interior note keeps after the re-roll.</summary>
    private const ulong Floor = 1;

    /// <summary>
    /// Returns a freely re-timed copy of <paramref name="durations"/> (same length;
    /// total span free to differ). A no-op — returning the input array — when
    /// <paramref name="salt"/> is 0, the word has fewer than two notes, or nothing
    /// actually changed.
    /// </summary>
    public static ulong[] Reroll(ulong[] durations, ImmutableArray<ChantNoteFlags> flags, int salt)
    {
        ArgumentNullException.ThrowIfNull(durations);
        int n = durations.Length;
        if (n < 2 || salt == 0) return durations;

        var rng = new Random(salt);
        var result = (ulong[])durations.Clone();
        bool changed = false;
        for (int i = 0; i < n; i++)
        {
            // Cadence notes keep their durations — the phrase skeleton stays put.
            bool isAnchor = !flags.IsDefaultOrEmpty && i < flags.Length
                            && (flags[i] & CadenceMask) != ChantNoteFlags.None;
            if (isAnchor) continue;

            // Freely re-time each interior note with an independent, bounded jitter.
            // Mean 1.0, so the span lands in the source's ballpark rather than
            // drifting systematically, but it is not held to the original total.
            double factor = 0.5 + rng.NextDouble();          // [0.5, 1.5), mean 1.0
            double scaled = Math.Round(durations[i] * factor);
            ulong d = scaled < Floor ? Floor : (ulong)scaled;
            if (d != durations[i]) { result[i] = d; changed = true; }
        }

        return changed ? result : durations;
    }
}
