using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// The rhythmic interpretation approach for a chant composition.
/// Determines how durations are calculated and mapped to time.
/// </summary>
public enum RhythmApproach : byte
{
    /// <summary>
    /// PseudoMetric (named Mensuralist until 2026-11-04, D441, then QuasiMetric until
    /// 2026-11-10, D485): uses tempo and note
    /// length to fit compositions to time; its two modes are Pseudo-metric and
    /// Free Metric. Durations are expressed in chronons (composition mode).
    /// Emits metric bars with <see cref="Models.ZyNote"/> events. Saved files keep
    /// the old stored name (<see cref="RhythmApproachNames.StoredPseudoMetric"/>).
    /// </summary>
    [JsonStringEnumMemberName(RhythmApproachNames.StoredPseudoMetric)]
    PseudoMetric,

    /// <summary>
    /// Solesmes: Near-equalist approach based on Dom Mocquereau's method.
    /// Durations are expressed in chronons (composition mode) via the
    /// near-equalist <see cref="SolesmesRhythmAllocator"/>.
    /// Shares PseudoMetric's shaping passes (phrase breaths, mora vocis, cadence
    /// detection, finalis sustain) but emits a-metric bars with
    /// <see cref="Models.ZyAMNote"/> events — the events float freely under the
    /// 4/4 visual guides rather than being sliced onto a metric grid.
    /// </summary>
    Solesmes,

    /// <summary>
    /// Semiological: Approach based on Cardine's semiology with richer
    /// durational vocabulary than Solesmes (3–4 distinct values plus
    /// articulatory nuances).
    /// Durations are expressed in chronons (composition mode).
    /// Emits a-metric bars with <see cref="Models.ZyAMNote"/> events.
    /// </summary>
    Semiological
}

/// <summary>
/// The names a <see cref="RhythmApproach"/> is stored under in saved files (D441). The
/// pseudo-metric approach was named Mensuralist until 2026-11-04 and KEEPS that stored
/// name: the melody store is shared by every copy of the program, and a copy built
/// before the rename would not know a new name and would drop it the next time it saved.
/// Reading accepts both the stored name and the new one.
/// </summary>
public static class RhythmApproachNames
{
    /// <summary>The stored name of <see cref="RhythmApproach.PseudoMetric"/>.</summary>
    public const string StoredPseudoMetric = "Mensuralist";

    /// <summary>The name written to a file for <paramref name="approach"/>.</summary>
    public static string ToStored(RhythmApproach approach) =>
        approach == RhythmApproach.PseudoMetric ? StoredPseudoMetric : approach.ToString();

    /// <summary>Reads a stored name (old or new); false when it names no approach.</summary>
    public static bool TryParseStored(string? stored, out RhythmApproach approach)
    {
        if (stored == StoredPseudoMetric) { approach = RhythmApproach.PseudoMetric; return true; }
        return Enum.TryParse(stored, out approach);
    }
}
