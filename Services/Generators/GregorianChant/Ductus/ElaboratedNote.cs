namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Output unit of ductus elaboration. Carries diatonic pitch, octave displacement,
    /// and a flag indicating whether the note maps to a structural (skeletal) event of
    /// the source <see cref="Ductus"/> or to an ornamenting note added by the elaborator.
    ///
    /// <para><b>Octave reference (arbitrary convention — chosen 2025-12; revisit if a
    /// different anchor proves more natural for downstream MIDI translation):</b>
    /// <see cref="Octave"/> is a <i>relative</i> displacement measured in diatonic octaves
    /// from the elaborator's anchor pitch (<see cref="Ductus.Target"/>, or the ductus's
    /// modal final when no target is set). <c>Octave == 0</c> means the same octave as the
    /// anchor; positive values are above the anchor, negative below. The wrap boundary in
    /// the natural-letter ladder is between <see cref="DiatonicPitch.B"/> and
    /// <see cref="DiatonicPitch.C"/>: stepping up past B increments the octave, stepping
    /// down past C decrements it. Translation to a concrete absolute octave (e.g. MIDI
    /// number) is the responsibility of a later layer that knows the anchor's MIDI
    /// register.</para>
    ///
    /// <para>Duration, accent, and chronon mapping remain deferred until the elaborator
    /// surface is exercised end-to-end.</para>
    /// </summary>
    public readonly record struct ElaboratedNote(DiatonicPitch Pitch, int Octave, bool IsStructural)
    {
        /// <summary>Convenience for the common identity case where every note is structural at octave 0.</summary>
        public static ElaboratedNote Structural(DiatonicPitch pitch) => new(pitch, 0, true);

        /// <summary>Structural note at an explicit relative octave.</summary>
        public static ElaboratedNote Structural(DiatonicPitch pitch, int octave) => new(pitch, octave, true);

        /// <summary>Convenience for ornamenting notes inserted by the elaborator (octave 0).</summary>
        public static ElaboratedNote Ornament(DiatonicPitch pitch) => new(pitch, 0, false);

        /// <summary>Ornament at an explicit relative octave.</summary>
        public static ElaboratedNote Ornament(DiatonicPitch pitch, int octave) => new(pitch, octave, false);
    }
}
