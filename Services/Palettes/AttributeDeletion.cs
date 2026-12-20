using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Palettes
{
    /// <summary>
    /// Deletes an attribute from the tree it lives in, and its button from the palettes
    /// that hold one (D258 fourteenth amendment, his words 2026-12-19: "When a user
    /// right-clicks an attribute name in the leftmost listbox, it should offer to delete
    /// the attribute from the system with a warning box"). It asks nothing and shows
    /// nothing: the caller warns first, with <see cref="PalettesHolding"/>.
    /// <para>
    /// A button holds a reference to its attribute and never a copy (D252 point 3), so a
    /// button whose attribute is gone draws nothing. The buttons are taken off the
    /// palettes that can be reached, the saved System palettes and those of the open
    /// composition, so none is left to come back should another attribute be given the
    /// same name. A palette in a composition that is not open keeps its reference, which
    /// draws nothing there.
    /// </para>
    /// </summary>
    public static class AttributeDeletion
    {
        /// <summary>
        /// Whether the saved System palettes are this attribute's to leave. A test's stand-in
        /// for the attribute library may hold a name the user's own palettes hold too, and
        /// those are never to be changed by a test.
        /// </summary>
        private static bool ReachesSystemPalettes(PaletteReference attribute) =>
            attribute.Scope == PaletteScope.System && !SystemAttributeLibrary.Instance.IsStandIn;

        /// <summary>
        /// The names of the saved palettes that hold a button of this attribute: the
        /// System palettes first, then those of the open composition. A Local attribute
        /// can stand only on the composition's own.
        /// </summary>
        public static IReadOnlyList<string> PalettesHolding(PaletteReference attribute, Composition? composition)
        {
            ArgumentNullException.ThrowIfNull(attribute);

            var system = ReachesSystemPalettes(attribute)
                ? PaletteAssetRegistry.Instance.GetAll().AsEnumerable()
                : Enumerable.Empty<PaletteDefinition>();
            var local = composition?.Palettes.AsEnumerable() ?? Enumerable.Empty<PaletteDefinition>();
            return system.Concat(local)
                .Where(palette => palette.HoldsButtonOf(attribute))
                .Select(palette => palette.Name)
                .ToList();
        }

        /// <summary>
        /// Deletes the attribute from the system attribute library or from the open
        /// composition, whichever <paramref name="attribute"/> names, and takes its button
        /// off the saved palettes. False, having changed nothing, when it is not there.
        /// </summary>
        public static bool Delete(PaletteReference attribute, Composition? composition)
        {
            ArgumentNullException.ThrowIfNull(attribute);

            bool system = attribute.Scope == PaletteScope.System;
            bool deleted = system
                ? SystemAttributeLibrary.Instance.Remove(attribute.TargetId)
                : composition?.Attributes.Remove(attribute.TargetId) == true;
            if (!deleted) return false;

            int buttons = ReachesSystemPalettes(attribute) ? PaletteAssetRegistry.Instance.RemoveButtonsOf(attribute) : 0;
            int local = composition?.Palettes.Sum(palette => palette.RemoveButtonsOf(attribute)) ?? 0;

            // Either is a change to the composition that its file does not hold yet.
            if (composition is not null && (!system || local > 0)) composition.NotePalettesChanged();

            TraceLogger.LogInspectorEvent("Attributes",
                $"Deleted the {attribute.Scope} attribute \"{attribute.TargetId}\" and {buttons + local} palette button(s) of it.");
            return true;
        }
    }
}
