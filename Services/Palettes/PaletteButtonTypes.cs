using System;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Colors;

namespace Zylafaun.Services.Palettes
{
    /// <summary>
    /// What a palette button stands with (ruling D252 eleventh amendment, his order
    /// 2026-11-27, and fifteenth amendment, his answer 2026-12-06). The buttons that
    /// stand with one another stand together on a palette, and the outline color shows
    /// what a button stands with: the symbol group of its attribute's Sememe (its own
    /// symbol), or, for a Sememe in no group, the attributes of the same Sememe
    /// (<see cref="SememeColors.StandingOf"/>). The attributes with no Sememe stand
    /// together, gray. Every button is an attribute's (sixteenth amendment), so there is
    /// no other rule: a rhythm put on a palette is an attribute of Sememe Rhythm, and
    /// the rhythms stand together by it.
    /// <para>
    /// It is read from the attribute each time it is asked for and is stored nowhere: a
    /// palette button holds a reference and no copy (D252 point 3), so a Sememe changed
    /// later is found the next time the palette is drawn
    /// (<see cref="PaletteDefinition.GatherByType"/>).
    /// </para>
    /// </summary>
    public static class PaletteButtonTypes
    {
        /// <summary>The key of the attributes with no Sememe, and of those that cannot be found.</summary>
        public const string NoSememeKey = "Undefined";

        /// <summary>
        /// The key of what this button stands with. Two buttons stand together exactly
        /// when their keys are equal. An attribute that cannot be found — a Local one
        /// when no composition is open or the open one does not hold it, a System one
        /// the system attribute library does not hold — makes no button and counts as
        /// having no Sememe.
        /// </summary>
        public static string KeyOf(PaletteReference reference, Composition? composition)
        {
            var sememe = AttributeOf(reference, composition)?.PrimarySymbol ?? ZySymbol.Undefined;
            return SememeColors.StandingOf(sememe)?.Key ?? NoSememeKey;
        }

        /// <summary>
        /// <see cref="KeyOf"/> with the composition given once: the function
        /// <see cref="PaletteDefinition"/>'s ordering methods take.
        /// </summary>
        public static Func<PaletteReference, string> In(Composition? composition) =>
            reference => KeyOf(reference, composition);

        /// <summary>
        /// The attribute a button names, or null when it cannot be found: a Local one is
        /// looked for in the composition's attribute index, a System one in the system
        /// attribute library.
        /// </summary>
        public static ZyAttribute? AttributeOf(PaletteReference reference, Composition? composition)
        {
            ArgumentNullException.ThrowIfNull(reference);

            return reference.Scope == PaletteScope.Local
                ? composition?.Attributes[reference.TargetId]
                : SystemAttributeLibrary.Instance.Get(reference.TargetId);
        }
    }
}
