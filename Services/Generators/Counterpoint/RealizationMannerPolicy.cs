using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The realization manner (RULINGS C10-5/9/10/11, stage 5 of the D61 build):
    // HOW an agent's free voices realize rhythm against the given voice.
    //
    // Two manners exist, and they share the machinery that turns a rhythm shape
    // into notes (per-voice grids, stage 1-2) while differing in what CHOOSES
    // the shape (C10-11):
    //
    //   Fux (pedagogical)   — C10-9's verbatim label. The user picks a classical
    //                         species; species one to four ARE the shape at every
    //                         given note (no chooser), and the fifth species runs
    //                         the named Fux rules (FuxFloridShapeChooser).
    //   Style approximation — C10-10: the species tier approximates the school's
    //                         or composer's style. A style with a researched
    //                         weight table (StyleFloridShapeChooser.ByStyle)
    //                         realizes the florid mixture drawn from that table.
    //
    // WHAT IS DELIBERATELY NOT HERE:
    //  - A style WITHOUT a researched table realizes as it always has (1:1, or
    //    the sustained-tenor florid organum caller). Ruling C10-1 makes
    //    Late Renaissance polyphony the first style; routing an unresearched style
    //    through the Balanced fallback table would invent its surface.
    //  - The sustained-tenor styles (Aquitanian, Notre Dame) keep their florid
    //    organum caller under Style approximation — that caller IS their
    //    approximation, built and pinned. The Fux manner still applies to them
    //    when chosen: a species exercise over their tenor is a coherent
    //    pedagogical request.
    //  - Fux at first species resolves to NO plan: 1:1 note-against-note is
    //    exactly what the engine already writes, so first species deploys
    //    byte-identically to every stored audit.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>The two realization manners of ruling C10-5. Stored on the agent
    /// by enum NAME (additive-nullable string; null = the pre-C10 realization).</summary>
    public enum RealizationManner
    {
        Fux,
        StyleApproximation,
    }

    /// <summary>A resolved realization: what species EACH free voice writes —
    /// per voice since ruling C10-13 — and, for the florid mixture, what
    /// chooses each given note's shape. <paramref name="Description"/> is the
    /// Inspector's name for it. The per-side lists are indexed by stack
    /// index − 1 and already resolved (no nulls remain — an untouched pick has
    /// been replaced by the style's assignment).</summary>
    public sealed record RealizationPlan(
        IReadOnlyList<SpeciesLevel> AboveSpecies,
        IReadOnlyList<SpeciesLevel> BelowSpecies,
        IFloridShapeChooser? FloridChooser,
        string Description)
    {
        /// <summary>The species for one free voice; a stack beyond the resolved
        /// lists (a count widened after resolution) writes first species.</summary>
        public SpeciesLevel SpeciesFor(bool above, int stackIndex)
        {
            var side = above ? AboveSpecies : BelowSpecies;
            int i = stackIndex - 1;
            return i >= 0 && i < side.Count ? side[i] : SpeciesLevel.OneToOne;
        }
    }

    public static class RealizationMannerPolicy
    {
        /// <summary>Stored string → manner; unknown or null reads as null (the
        /// legacy realization) rather than failing an old or foreign file.</summary>
        public static RealizationManner? ParseManner(string? stored) =>
            Enum.TryParse<RealizationManner>(stored, out var manner) ? manner : null;

        /// <summary>Stored string → species; null/unknown reads as first species.</summary>
        public static SpeciesLevel ParseSpecies(string? stored) =>
            Enum.TryParse<SpeciesLevel>(stored, out var species) ? species : SpeciesLevel.OneToOne;

        /// <summary>The species a style ASSIGNS its voices (C10-10/11): the
        /// florid mixture for a style with a researched weight table, first
        /// species otherwise. This is each per-voice picker's starting value,
        /// and what an untouched pick deploys.</summary>
        public static SpeciesLevel StyleAssignedSpecies(string? styleLabel) =>
            styleLabel is not null && StyleFloridShapeChooser.ByStyle.ContainsKey(styleLabel)
                ? SpeciesLevel.Florid
                : SpeciesLevel.OneToOne;

        /// <summary>
        /// The agent's stored manner + style + the texture unit's per-voice
        /// species picks (C10-13) + the deploying voice counts → the plan the
        /// composer executes, or null for the pre-C10 realization (1:1, or the
        /// sustained-tenor florid caller). See the file header for exactly
        /// which combinations resolve to null and why; additionally, a Fux
        /// request whose EVERY deploying voice is first species resolves to
        /// null — that is exactly the existing 1:1 realization.
        /// </summary>
        /// <param name="aboveCount">Composed voices above, as deployment
        /// resolved them (counts override / unit picks / style / nature).</param>
        /// <param name="belowCount">Composed voices below — the drone, being
        /// placed rather than composed, is not among them; its stack is skipped
        /// by <paramref name="firstBelowStack"/>.</param>
        /// <param name="firstBelowStack">The first COMPOSED below stack: 2 when
        /// a drone occupies stack 1, else 1.</param>
        public static RealizationPlan? Resolve(
            string? storedManner, string? styleLabel,
            IReadOnlyList<string?>? fuxSpeciesAbove, IReadOnlyList<string?>? fuxSpeciesBelow,
            int aboveCount, int belowCount, int firstBelowStack = 1)
        {
            switch (ParseManner(storedManner))
            {
                case RealizationManner.Fux:
                    var fallback = StyleAssignedSpecies(styleLabel);
                    var above = ResolveSide(fuxSpeciesAbove, aboveCount, firstStack: 1, fallback);
                    var below = ResolveSide(fuxSpeciesBelow, belowCount, firstBelowStack, fallback);
                    if (above.All(s => s == SpeciesLevel.OneToOne)
                        && below.All(s => s == SpeciesLevel.OneToOne))
                        return null; // first species throughout IS the existing 1:1 realization
                    bool anyFlorid = above.Concat(below).Any(s => s == SpeciesLevel.Florid);
                    return new RealizationPlan(
                        above, below,
                        anyFlorid ? new FuxFloridShapeChooser() : null,
                        $"Fux species (pedagogical): {DescribeSides(above, below)}");

                case RealizationManner.StyleApproximation:
                    if (styleLabel is not null
                        && StyleFloridShapeChooser.ByStyle.ContainsKey(styleLabel))
                    {
                        // The style's fabric decides — the per-voice picks are
                        // the Fux manner's affair (C10-11/13).
                        var florid = Enumerable.Repeat(SpeciesLevel.Florid, Math.Max(aboveCount, 0)).ToList();
                        var floridBelow = Enumerable.Repeat(SpeciesLevel.Florid, Math.Max(belowCount, 0)).ToList();
                        return new RealizationPlan(
                            florid, floridBelow,
                            new StyleFloridShapeChooser(styleLabel),
                            $"{styleLabel} style approximation");
                    }
                    return null; // no researched fabric — the style realizes as before

                default:
                    return null;
            }
        }

        /// <summary>One side's stored picks resolved against its deploying
        /// count: element i serves stack firstStack + i; a null or missing pick
        /// is the style's assignment. The returned list is indexed by
        /// stack − 1, so a drone's skipped stack holds a placeholder the plan
        /// never reads (the drone is not a composed voice).</summary>
        private static List<SpeciesLevel> ResolveSide(
            IReadOnlyList<string?>? stored, int count, int firstStack, SpeciesLevel fallback)
        {
            var side = new List<SpeciesLevel>();
            for (int stack = 1; stack < firstStack; stack++)
                side.Add(SpeciesLevel.OneToOne); // the drone's stack — never read
            for (int i = 0; i < count; i++)
            {
                int storedIdx = firstStack - 1 + i;
                string? pick = stored is not null && storedIdx < stored.Count ? stored[storedIdx] : null;
                side.Add(pick is null ? fallback : ParseSpecies(pick));
            }
            return side;
        }

        private static string DescribeSides(
            IReadOnlyList<SpeciesLevel> above, IReadOnlyList<SpeciesLevel> below)
        {
            var parts = new List<string>();
            for (int i = 0; i < above.Count; i++)
                parts.Add($"above {i + 1} {SpeciesName(above[i])}");
            for (int i = 0; i < below.Count; i++)
                parts.Add($"below {i + 1} {SpeciesName(below[i])}");
            return string.Join(", ", parts);
        }

        /// <summary>The classical name of each species the Fux picker offers.</summary>
        public static string SpeciesName(SpeciesLevel species) => species switch
        {
            SpeciesLevel.OneToOne => "first species (1:1)",
            SpeciesLevel.TwoToOne => "second species (2:1)",
            SpeciesLevel.ThreeToOne => "three against one (3:1)",
            SpeciesLevel.FourToOne => "third species (4:1)",
            SpeciesLevel.Syncopated => "fourth species (syncopated)",
            SpeciesLevel.Florid => "fifth species (florid)",
            _ => species.ToString(),
        };
    }
}
