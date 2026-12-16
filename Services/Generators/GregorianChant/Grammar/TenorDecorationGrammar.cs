using System;
using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// Generalises the flex into a tenor decoration grammar (per the tenor
/// pitch-ornamentation contract). The recitation core emits the reciting tone by
/// default; this pass turns some of those plateau notes into modally-licit
/// <b>neighbour figures</b> — a tenor note flanked by tenor notes becomes
/// tenor → neighbour → tenor. The flex (one step below the tenor) is the
/// structural limiting case of exactly this gesture; ordinary decoration is the
/// same move, smaller and more frequent.
///
/// <para><b>Placement vs. realisation.</b> This is the <i>placement</i> half (the
/// grammar): which neighbour figures are licit and how dense they are. The
/// rhythmic/dynamic life of each figure is left to the three rhythm regimes — the
/// pass only chooses pitches, never durations.</para>
///
/// <para><b>Licit by construction.</b> Decoration only ever circles the tenor, and
/// the melodic grammar already sanctions tenor-centred circling
/// (<see cref="MelodicGrammarAnalyzer.ContainsUnlicensedCircling"/> exempts the
/// reciting tone). The lower neighbour (subtonium) is the common case; the upper
/// neighbour is rarer and is suppressed when it would leave the ambitus or frame a
/// tritone against the tenor.</para>
///
/// <para><b>Density is a default, not a constraint.</b> The fraction of eligible
/// notes decorated defaults from the <see cref="TextureState"/> (Recitative austere,
/// Ornate dense), per the contract's "historically-correct densities are the
/// defaults; beyond the default the dial is free." Texture is the user-facing
/// control (the node-level texture combo), inherited and overrideable.</para>
///
/// <para><b>Note-count-neutral and deterministic.</b> The pass replaces a tenor note
/// in place (it never inserts or deletes notes), so downstream NoteFlags /
/// AccentWeights / budget arrays stay length-aligned. All randomness is drawn from
/// the supplied seeded <see cref="Random"/>, and a word with no eligible notes draws
/// none — so non-recitation words stay byte-identical.</para>
/// </summary>
public static class TenorDecorationGrammar
{
    /// <summary>
    /// Of the decorated notes, the fraction that use the UPPER neighbour rather than
    /// the lower (subtonium). The subtonium is the most common decoration; the upper
    /// neighbour is present but rarer, so it is the minority share.
    /// </summary>
    private const double UpperNeighbourShare = 0.30;

    /// <summary>
    /// Derives a process-stable seed from the realized degrees, mode, and texture so the
    /// caller can run decoration on its own rng rather than consuming from the word's
    /// shared walk stream (which would shift every following word). Deterministic and
    /// not subject to .NET's randomized string hashing — same content → same seed.
    /// </summary>
    public static int DeriveSeed(ImmutableArray<int> degrees, int mode)
    {
        unchecked
        {
            int seed = 17;
            seed = seed * 31 + mode;
            if (!degrees.IsDefaultOrEmpty)
                for (int i = 0; i < degrees.Length; i++)
                    seed = seed * 31 + degrees[i];
            return seed;
        }
    }

    /// <summary>
    /// Applies texture-defaulted neighbour decoration to a realized degree sequence.
    /// Returns the input unchanged when the texture density is zero, the contract is
    /// unavailable, or the sequence is too short to carry an interior figure.
    /// </summary>
    /// <param name="degrees">The realized recitation degrees (scale steps relative to the finalis).</param>
    /// <param name="density">Decoration density [0,1] — the fraction of eligible plateau notes
    /// turned into a neighbour figure. Supplied by the unit's tenor pitch-ornamentation slider.</param>
    /// <param name="contract">The modal contract (tenor degree, ambitus, tritone test).</param>
    /// <param name="rng">Seeded RNG — decoration is deterministic in (degrees, density, contract, seed).</param>
    public static ImmutableArray<int> Decorate(
        ImmutableArray<int> degrees,
        double density,
        ModalContract contract,
        Random rng)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(rng);

        density = Math.Clamp(density, 0.0, 1.0);
        if (density <= 0.0 || degrees.IsDefaultOrEmpty || degrees.Length < 3)
            return degrees;

        int tenor = contract.TenorDegree;
        int subtonium = tenor - 1;
        int upper = tenor + 1;

        // Pre-resolve which neighbours are licit for this mode. The subtonium is
        // available whenever it stays within the ambitus floor; the upper neighbour
        // additionally must not leave the ceiling or frame a tritone against the tenor.
        bool subtoniumLicit = subtonium >= contract.AmbitusFloor && !contract.IsTritone(tenor, subtonium);
        bool upperLicit = upper <= contract.Ambitusceiling && !contract.IsTritone(tenor, upper);
        if (!subtoniumLicit && !upperLicit)
            return degrees;

        var result = degrees.ToBuilder();
        int lastDecorated = -2; // spacing guard: never decorate two adjacent notes

        // Interior notes only — the opening and the closing/cadential note are owned
        // by other passes (intonation attachment, cadential approach).
        for (int i = 1; i < degrees.Length - 1; i++)
        {
            // Eligible only when this note IS the tenor and is flanked by the tenor on
            // both sides, so the resulting figure provably returns to the reciting tone
            // (tenor → neighbour → tenor). Reading result[] (not degrees[]) keeps an
            // already-placed figure from spawning an adjacent one.
            if (result[i] != tenor || result[i - 1] != tenor || result[i + 1] != tenor)
                continue;
            if (i - lastDecorated < 2)
                continue;
            if (rng.NextDouble() >= density)
                continue;

            bool useUpper = upperLicit && rng.NextDouble() < UpperNeighbourShare;
            int neighbour = useUpper ? upper : (subtoniumLicit ? subtonium : -1);
            if (neighbour < 0)
                continue; // subtonium illicit and upper not chosen — leave the tenor

            result[i] = neighbour;
            lastDecorated = i;
        }

        return result.MoveToImmutable();
    }
}
