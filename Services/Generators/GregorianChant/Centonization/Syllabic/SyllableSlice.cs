using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Analysis;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// A single syllable-aligned slice taken from one mode-N corpus melody.
/// Carries everything downstream needs:
/// the source melody reference (for provenance), the Volpiano character span
/// (so rhythmic dash information is recoverable), the relative-degree sequence
/// for the slice, and the per-pitch leading-dash counts that define syllable
/// and word boundaries within the slice.
/// </summary>
/// <param name="SourceMelody">The corpus entry the slice was taken from.</param>
/// <param name="CharSpan">The Volpiano character span [Start, End) inside <see cref="CantusMelodyEntry.Raw"/>.</param>
/// <param name="PitchStartIndex">Inclusive start index into <see cref="CantusMelodyEntry.RelativeSteps"/>.</param>
/// <param name="PitchEndIndex">Exclusive end index into <see cref="CantusMelodyEntry.RelativeSteps"/>.</param>
/// <param name="Degrees">Relative-degree sequence for this slice, copied from the source melody.</param>
/// <param name="LeadingDashCounts">
/// Per-pitch leading-dash counts (0..4): 0 = no dash (continuation),
/// 1 = intra-neume, 2 = syllable boundary, 3 = word boundary, 4 = phrase boundary.
/// Length matches <paramref name="Degrees"/>. Bytes saturate at 255 to match
/// the convention used by <c>CantusIndexCentoFragmentSource</c>.
/// </param>
public sealed record SyllableSlice(
    CantusMelodyEntry SourceMelody,
    VolpianoPitchCharSpan CharSpan,
    int PitchStartIndex,
    int PitchEndIndex,
    ImmutableArray<int> Degrees,
    ImmutableArray<byte> LeadingDashCounts)
{
    /// <summary>Pitch count of this slice.</summary>
    public int Length => Degrees.Length;

    /// <summary>First (head) degree of the slice.</summary>
    public int HeadDegree => Degrees[0];

    /// <summary>Last (tail) degree of the slice.</summary>
    public int TailDegree => Degrees[Degrees.Length - 1];
}
