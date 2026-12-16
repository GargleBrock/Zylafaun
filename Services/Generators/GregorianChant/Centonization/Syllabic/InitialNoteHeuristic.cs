using System;
using System.Collections.Generic;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// Heuristic that picks the head note of an initium's first syllable.
/// Composes the phrase type's structural entry constraint
/// (<see cref="PhraseTypeRegistry"/>) with the mode's empirical
/// per-degree distribution within the incipit lock-in window
/// (<see cref="ModalIncipitProfile.IncipitWindowDegreeDistribution"/>).
///
/// The composition is: filter the empirical distribution to the degrees
/// admissible under the entry constraint, renormalize, and sample with the
/// supplied <see cref="Random"/>. If the empirical filter yields nothing,
/// fall back to a uniform pick over the constraint's admissible degrees.
/// </summary>
/// <remarks>
/// The structural entry-constraint values exposed via
/// <see cref="PhraseTypeRegistry"/> (e.g. Tenor, SubFinalis, UpperAmbitus
/// from <see cref="PitchConstraint"/>) are consumed here as diatonic scale
/// degrees relative to finalis — the same integer space as
/// <see cref="ModalIncipitProfile.IncipitWindowDegreeDistribution"/> keys
/// and <c>CantusMelodyEntry.RelativeSteps</c>. Per project policy this layer
/// never works in semitones.
/// </remarks>
public static class InitialNoteHeuristic
{
    /// <summary>
    /// Pick the head degree for the first syllable of an initium of phrase
    /// type <paramref name="phraseType"/> in mode <paramref name="mode"/>.
    /// </summary>
    /// <param name="mode">Church mode 1..8.</param>
    /// <param name="phraseType">The initium phrase type whose entry constraint applies.</param>
    /// <param name="incipitProfile">The mode's empirical incipit profile (may be null; fallback is uniform).</param>
    /// <param name="rng">Random source.</param>
    public static int PickInitium(
        int mode,
        PhraseTypeKind phraseType,
        ModalIncipitProfile? incipitProfile,
        Random rng)
    {
        if (rng is null) throw new ArgumentNullException(nameof(rng));

        var metadata = PhraseTypeRegistry.GetMetadata(phraseType);
        var entry = metadata.PitchProfile.EntryConstraint;

        // Build the admissible-degree set from the constraint range.
        var admissible = new List<int>(entry.MaxPitch - entry.MinPitch + 1);
        for (int d = entry.MinPitch; d <= entry.MaxPitch; d++)
            admissible.Add(d);

        if (admissible.Count == 0)
        {
            // Degenerate constraint; fall back to finalis.
            return 0;
        }

        // Composition step: weight admissible degrees by the empirical incipit
        // distribution. Degrees absent from the empirical map carry weight 0;
        // if all weights end up zero we fall through to a uniform pick.
        if (incipitProfile is not null)
        {
            double total = 0.0;
            var weights = new double[admissible.Count];
            for (int i = 0; i < admissible.Count; i++)
            {
                if (incipitProfile.IncipitWindowDegreeDistribution.TryGetValue(admissible[i], out var w) && w > 0)
                {
                    weights[i] = w;
                    total += w;
                }
            }

            if (total > 0)
            {
                double pick = rng.NextDouble() * total;
                double acc = 0.0;
                for (int i = 0; i < admissible.Count; i++)
                {
                    acc += weights[i];
                    if (pick <= acc) return admissible[i];
                }
                // Floating-point fallthrough — return last positive-weight admissible.
                for (int i = admissible.Count - 1; i >= 0; i--)
                    if (weights[i] > 0) return admissible[i];
            }
        }

        // Uniform fallback over the structural constraint.
        return admissible[rng.Next(admissible.Count)];
    }
}
