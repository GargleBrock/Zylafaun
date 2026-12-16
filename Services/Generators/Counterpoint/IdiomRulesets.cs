using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// The library of available idioms, keyed by <see cref="IIdiomRuleset.IdiomId"/>,
    /// for the style-agent configuration to pick from — the same shape as
    /// <see cref="DissonanceMethods"/>. One entry today; the seam is the point.
    ///
    /// An idiom is configured with a dissonance judge at construction, so besides
    /// the default-configured listing (<see cref="All"/>, for id/name pickers) the
    /// registry offers <see cref="Create"/> to build an instance wired to the judge
    /// a specific agent configuration names.
    /// </summary>
    public static class IdiomRulesets
    {
        /// <summary>Default-configured instances, for listing ids and names.</summary>
        public static IReadOnlyList<IIdiomRuleset> All { get; } =
            new IIdiomRuleset[] { new ModalRuleset() };

        /// <summary>The idiom used when a configuration names none.</summary>
        public static IIdiomRuleset Default => All[0];

        /// <summary>Look an idiom up by its stable id; null when unknown.</summary>
        public static IIdiomRuleset? ById(string idiomId) =>
            All.FirstOrDefault(i => string.Equals(i.IdiomId, idiomId, StringComparison.Ordinal));

        /// <summary>
        /// Build an instance of the idiom configured with the given dissonance
        /// judge; null when the id is unknown (the caller decides the fallback).
        /// </summary>
        public static IIdiomRuleset? Create(string idiomId, IDissonanceMethod judge) =>
            idiomId switch
            {
                ModalRuleset.Id => new ModalRuleset(judge),
                _ => null,
            };
    }
}
