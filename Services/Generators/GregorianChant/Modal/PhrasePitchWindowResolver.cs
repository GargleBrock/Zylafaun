using Zylafaun.Services.Generators.GregorianChant.Obligation;

namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// Resolves the symbolic <see cref="PitchConstraint"/> bands of the phrase-type
/// registry against a concrete <see cref="ModalContract"/> (ISS-044 step 1).
///
/// <para>The registry's named bands (<see cref="PitchConstraint.Tenor"/> = 4..5,
/// <see cref="PitchConstraint.UpperAmbitus"/> = 6..8, …) are written in the shape
/// of the AUTHENTIC modes, where the reciting tone sits a fifth above the final
/// (degree 4) and the ambitus tops out at the octave (degree 7). In the plagal
/// modes the tenor is degree 2 or 3 and the ceiling degree 4, so consuming the
/// bands literally mis-aims: a "Tenor" window of 4..5 does not even contain the
/// mode-2 reciting tone (F, degree 2). This resolver maps each NAMED band to the
/// contract's actual structural degrees; in the tenor-at-4 authentic modes every
/// resolution is byte-identical to the literal band (and in mode 3, whose tenor
/// is degree 5 because B♮ is avoided, the Tenor band correctly shifts to 5..6).</para>
///
/// <para>Bands are recognized by VALUE equality with the named statics. Custom
/// windows (e.g. DeepIntonation's entry −1..1, Parenthetical's 2..4) pass
/// through unresolved: they are authored as final-relative degrees, which is
/// mode-independent for the low windows; the upper-plateau customs (2..4) stay
/// approximately right in every mode because the mediant is degree 2
/// everywhere. Both detection (PhraseConformanceAnalyzer) and any later
/// generation-side enforcement must resolve through HERE so the two stay in
/// parity (the ISS-040 analyzer-parity discipline).</para>
/// </summary>
public static class PhrasePitchWindowResolver
{
    /// <summary>
    /// Resolves a registry pitch band to the concrete degree window it denotes
    /// in the given mode. Returned as a <see cref="PitchConstraint"/> so callers
    /// keep <see cref="PitchConstraint.IsSatisfiedBy"/> / <see cref="PitchConstraint.Match"/>.
    /// </summary>
    public static PitchConstraint Resolve(PitchConstraint band, ModalContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);

        if (band == PitchConstraint.Finalis)
            return band; // final-relative by definition; mode-independent

        if (band == PitchConstraint.SubFinalis)
        {
            // The lower neighbor exists only where the mode permits it (mode 5's
            // floor IS the final), and never below the modal floor.
            int floor = contract.SubfinalPermitted
                ? Math.Max(contract.SubfinalDegree, contract.AmbitusFloor)
                : 0;
            return new PitchConstraint(floor, 0);
        }

        if (band == PitchConstraint.Tenor)
        {
            // The reciting tone plus its upper neighbor — the same shape as the
            // literal 4..5 band carries in the tenor-at-4 modes.
            return new PitchConstraint(contract.TenorDegree, contract.TenorDegree + 1);
        }

        if (band == PitchConstraint.Confinalis)
        {
            // The secondary pole: the mediant and its upper neighbor (the
            // mediant is degree 2 in every mode, so this reproduces 2..3).
            return new PitchConstraint(contract.MediantDegree, contract.MediantDegree + 1);
        }

        if (band == PitchConstraint.UpperAmbitus)
        {
            // Top of the modal range, with the registry band's one degree of
            // latitude above the ceiling (chant occasionally brushes the ninth):
            // authentic ceiling 7 → 6..8, the literal band.
            return new PitchConstraint(contract.Ambitusceiling - 1, contract.Ambitusceiling + 1);
        }

        if (band == PitchConstraint.ModalAmbitus)
            return new PitchConstraint(contract.AmbitusFloor, contract.Ambitusceiling + 1);

        if (band == PitchConstraint.NonFinalis)
            return new PitchConstraint(1, contract.Ambitusceiling + 1);

        // Custom window: authored final-relative, pass through unresolved.
        return band;
    }
}
