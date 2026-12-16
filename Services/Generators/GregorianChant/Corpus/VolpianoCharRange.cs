namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// A half-open range <c>[StartIndex, EndIndex)</c> of <b>character</b> positions into
    /// the raw Volpiano string of a <see cref="CantusAnnotatedMelodyEntry"/>
    /// (i.e. <see cref="CantusAnnotatedMelodyEntry.Raw"/>).
    /// <para>
    /// This type is intentionally distinct from <see cref="PitchIndexRange"/>: Volpiano
    /// characters include non-pitch glyphs (dashes, barlines, clefs, modifiers) so
    /// character indices and pitch indices are NOT interchangeable. Conversion from a
    /// <see cref="PitchIndexRange"/> requires a per-entry mapping table built by the
    /// Volpiano index map service.
    /// </para>
    /// </summary>
    public readonly record struct VolpianoCharRange(int StartIndex, int EndIndex)
    {
        /// <summary>Number of Volpiano characters covered by this range.</summary>
        public int Length => EndIndex - StartIndex;

        /// <summary>True when the range is non-negative and ordered. Does not bound-check against any specific Volpiano string.</summary>
        public bool IsValid => StartIndex >= 0 && EndIndex >= StartIndex;

        public override string ToString() => $"char[{StartIndex},{EndIndex})";
    }
}
