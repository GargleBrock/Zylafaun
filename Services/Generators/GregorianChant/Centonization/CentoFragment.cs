using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization
{
    /// <summary>
    /// A reusable centonization fragment.
    /// <para>
    /// Carries (in addition to the abstract <see cref="Degrees"/> sequence):
    /// </para>
    /// <list type="bullet">
    ///   <item><description>
    ///     <see cref="Volpiano"/> — the eagerly-sliced raw Volpiano substring this
    ///     fragment was cut from (empty string for non-Volpiano sources, e.g. the
    ///     markdown chant-fragment table).
    ///   </description></item>
    ///   <item><description>
    ///     <see cref="LeadingDashCounts"/> — per-note metric data, length-aligned 1:1
    ///     with <see cref="Degrees"/>. <c>LeadingDashCounts[i]</c> is the number of
    ///     dash glyphs that immediately precede pitch <c>i</c> inside <see cref="Volpiano"/>.
    ///     Defaults to a same-length zero-filled array for non-Volpiano sources.
    ///   </description></item>
    ///   <item><description>
    ///     <see cref="SourceMelodyId"/> + <see cref="SourcePitchRange"/> — back-reference
    ///     to the source <see cref="CantusAnnotatedMelodyEntry"/> the fragment was
    ///     extracted from (empty/default for non-corpus sources). The pair is
    ///     deliberately lighter than holding the full entry; the entry can be
    ///     re-resolved via the corpus when needed.
    ///   </description></item>
    ///   <item><description>
    ///     <see cref="FlatClasses"/> — per-note stored modal color (D235(1)),
    ///     length-aligned 1:1 with <see cref="Degrees"/>: MarkedFlat where the
    ///     transcriber wrote the flat, InferredFlat where the D233 rules reach an
    ///     unmarked B (computed against the WHOLE source melody at extraction —
    ///     the inference window crosses the fragment's own boundaries), Undecided
    ///     for other corpus B notes, None elsewhere and for non-corpus sources
    ///     (an all-None array). The modal-color pass weighs these as Strong-tier
    ///     evidence (D236(4)); they never change the degrees themselves.
    ///   </description></item>
    /// </list>
    /// <para>
    /// <b>Construction-path contract (load-bearing):</b> Any new construction path
    /// that builds a <see cref="CentoFragment"/> from a <see cref="CantusAnnotatedMelodyEntry"/>
    /// MUST route through <see cref="VolpianoIndexMapService.Instance"/> to obtain the
    /// <see cref="VolpianoCharRange"/> used to slice <see cref="CantusAnnotatedMelodyEntry.Raw"/>.
    /// Direct slicing of <c>entry.Raw</c> is forbidden — the shared singleton's per-entry
    /// cache (keyed by <c>MelodyId</c>) is the only thing that keeps index-map
    /// computation amortized across the many fragment lookups that centonization performs.
    /// </para>
    /// </summary>
    public sealed record CentoFragment(
        int Mode,
        CantusFunctionalKind Kind,
        string Id,
        string Label,
        ImmutableArray<int> Degrees,
        string Volpiano,
        ImmutableArray<byte> LeadingDashCounts,
        string SourceMelodyId,
        PitchIndexRange SourcePitchRange,
        ImmutableArray<StoredFlatClass> FlatClasses);
}
