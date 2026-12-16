namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// A half-open range <c>[StartIndex, EndIndex)</c> of <b>pitch</b> indices into
    /// <see cref="CantusAnnotatedMelodyEntry.Pitches"/>.
    /// <para>
    /// This type is intentionally distinct from <see cref="VolpianoCharRange"/>: pitch
    /// indices and Volpiano character indices are NOT interchangeable. Conversion
    /// between the two requires a per-entry mapping (see the Volpiano index map service).
    /// </para>
    /// </summary>
    public readonly record struct PitchIndexRange(int StartIndex, int EndIndex)
    {
        /// <summary>Number of pitch positions covered by this range.</summary>
        public int Length => EndIndex - StartIndex;

        /// <summary>True when the range is non-negative and ordered. Does not bound-check against any specific entry.</summary>
        public bool IsValid => StartIndex >= 0 && EndIndex >= StartIndex;

        public override string ToString() => $"pitch[{StartIndex},{EndIndex})";
    }
}
