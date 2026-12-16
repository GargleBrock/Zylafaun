namespace Zylafaun.Services.Generators.GregorianChant.Centonization
{
    /// <summary>
    /// Optional ranking signals consumed by <see cref="CentoFragmentPicker.Pick(int, Corpus.CantusFunctionalKind, CentoSelectionContext, System.Random)"/>.
    /// All fields are nullable; any field left null is excluded from the ranking score so the
    /// picker degrades cleanly to a length-only ranking when the caller has no extra context
    /// to supply. This keeps the descriptor layer purely mechanical and avoids encoding
    /// musicological claims the corpus segmentation cannot support.
    ///
    /// <para>
    /// <see cref="TargetLength"/> mirrors the legacy <c>targetLength</c> parameter so the
    /// new overload is a strict superset of the old one.
    /// </para>
    /// </summary>
    /// <param name="DesiredTenorShare">
    /// Desired fraction of the fragment's notes that should sound the reciting tone
    /// (tenor degree), in [0,1] — the repercussion dial reinterpreted as a SELECTION
    /// criterion for recitation slots. A purely mechanical, mode-derived,
    /// bucket-independent signal (it does not depend on the <see cref="CantusFunctionalKind"/>
    /// bucket meaning what its name suggests), so it is honest under the picker's scope
    /// discipline — the same permission granted to <see cref="PreviousTailDegree"/>. Null
    /// inherits the length-only behavior. Set by the recitation (Sustained) word path only.
    /// </param>
    public readonly record struct CentoSelectionContext(
        int? TargetLength = null,
        int? DesiredOpeningDegree = null,
        int? DesiredClosingDegree = null,
        int? PreviousTailDegree = null,
        double? DesiredTenorShare = null)
    {
        /// <summary>
        /// True when no ranking signal is set; callers can use this to short-circuit
        /// to uniform random sampling.
        /// </summary>
        public bool IsEmpty
            => TargetLength is null
            && DesiredOpeningDegree is null
            && DesiredClosingDegree is null
            && PreviousTailDegree is null
            && DesiredTenorShare is null;
    }
}
