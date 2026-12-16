namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Phrase-relative size budget for one ductus realization.
    /// Renamed from <c>CadenceBudget</c> because budgets apply to all six modal functions,
    /// not only <see cref="ModalFunction.Terminatio"/>.
    ///
    /// Fractions are of the enclosing phrase's total note count
    /// (see <see cref="PhraseTotalNoteEstimate"/>). The selector / elaborator try to land
    /// inside <see cref="SoftRange"/>; <see cref="HardRange"/> defines the absolute clamp.
    /// </summary>
    public sealed class PhraseFractionBudget
    {
        /// <summary>Preferred fraction of the phrase consumed by this ductus realization.</summary>
        public double TargetFraction { get; init; }

        /// <summary>Inclusive (min, max) fraction range that elaborators try to honor.</summary>
        public (double Min, double Max) SoftRange { get; init; }

        /// <summary>Inclusive (min, max) fraction range that elaborators must not exceed.</summary>
        public (double Min, double Max) HardRange { get; init; }

        /// <summary>
        /// Estimated total note count of the enclosing phrase, in elaborated notes (not
        /// skeletal events). Used to convert fractions to concrete note budgets.
        /// </summary>
        public int PhraseTotalNoteEstimate { get; init; }

        /// <summary>
        /// Default Terminatio budget per the user-supplied figures: target 0.22, soft
        /// 0.15-0.33, hard 0.10-0.40. PhraseTotalNoteEstimate must be supplied per call.
        /// </summary>
        public static PhraseFractionBudget TerminatioDefault(int phraseTotalNoteEstimate) => new()
        {
            TargetFraction = 0.22,
            SoftRange = (0.15, 0.33),
            HardRange = (0.10, 0.40),
            PhraseTotalNoteEstimate = phraseTotalNoteEstimate,
        };

        /// <summary>No phrase-fraction constraint; elaborator may use any size.</summary>
        public static PhraseFractionBudget Unconstrained(int phraseTotalNoteEstimate) => new()
        {
            TargetFraction = 0.0,
            SoftRange = (0.0, 1.0),
            HardRange = (0.0, 1.0),
            PhraseTotalNoteEstimate = phraseTotalNoteEstimate,
        };

        /// <summary>
        /// Placeholder for non-Terminatio modal functions pending measurement. Intentionally
        /// equivalent to <see cref="Unconstrained"/> for now; replace as empirical fractions
        /// are gathered for Initium / Tenor / Flex / Mediatio / PhraseBody.
        /// </summary>
        public static PhraseFractionBudget BudgetUnknown(int phraseTotalNoteEstimate)
            => Unconstrained(phraseTotalNoteEstimate);

        /// <summary>
        /// Validate that Hard ⊇ Soft ⊇ Target, i.e. the target lies inside the soft range
        /// and the soft range lies inside the hard range. Also enforces non-negative
        /// PhraseTotalNoteEstimate and non-inverted ranges.
        /// </summary>
        public bool Validate(out string error)
        {
            if (PhraseTotalNoteEstimate < 0)
            {
                error = "PhraseTotalNoteEstimate cannot be negative";
                return false;
            }

            if (SoftRange.Min > SoftRange.Max)
            {
                error = "SoftRange is inverted";
                return false;
            }

            if (HardRange.Min > HardRange.Max)
            {
                error = "HardRange is inverted";
                return false;
            }

            if (HardRange.Min > SoftRange.Min || HardRange.Max < SoftRange.Max)
            {
                error = "HardRange must contain SoftRange";
                return false;
            }

            if (TargetFraction < SoftRange.Min || TargetFraction > SoftRange.Max)
            {
                error = "TargetFraction must lie inside SoftRange";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
