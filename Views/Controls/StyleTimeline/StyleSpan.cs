namespace Zylafaun.Views.Controls.StyleTimeline;

/// <summary>What kind of thing occupies a lane span. Styles are here today;
/// composer periods join later (how a composer's period is determined is a
/// pending user specification — the lane machinery is deliberately generic).</summary>
public enum StyleSpanKind
{
    Style,
    Composer
}

/// <summary>
/// How the style's NAME is justified in the scholarship (recorded per name in
/// `Design, etc/DIATONIC_MODALITY_STYLE_TIMELINE.md`): a term the period itself
/// used, a near-contemporary retrospection, or a modern historiographical
/// construction. Display may cue this subtly; it never affects behavior.
/// </summary>
public enum ProvenanceClass
{
    Contemporary,
    Retrospective,
    Modern
}

/// <summary>
/// One dated span on the idiom's style timeline. Years are conventional
/// scholarly bracketings ("circa" throughout); overlap is legal and expected —
/// concurrent styles are the norm, and the lane allocator parks them in
/// separate lanes. <paramref name="StationRef"/> optionally names the ISS-094
/// station / ISS-093 triangle corner this label resolves to, keeping the wheel
/// display vocabulary over the dial machinery rather than a second rule system.
/// </summary>
public sealed record StyleSpan(
    int StartYear,
    int EndYear,
    string Label,
    string LaneTag,
    ProvenanceClass Provenance,
    StyleSpanKind Kind = StyleSpanKind.Style,
    string? StationRef = null)
{
    /// <summary>Span containment uses [Start, End): back-to-back styles do not overlap.</summary>
    public bool Contains(int year) => year >= StartYear && year < EndYear;
}
