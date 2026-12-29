using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The counterpoint agent found a style's Mode attribute, without the atom OrganizingElement,
    /// where a section, the composition or the score gives another mode (D592 (4)), and can generate
    /// nothing (D592 third amendment, his "yes, add that button", 2026-12-29): what the composer is
    /// asked, and what is done when they let the sections give the mode.
    /// </summary>
    /// <param name="StyleModes">Every style's Mode attribute in the way over the span.</param>
    /// <param name="Modes">The modes those attributes set, each once, in words.</param>
    /// <param name="Says">What sets which mode, a sentence for each collision.</param>
    public sealed record StyleModeCollision(IReadOnlyList<ZyAttribute> StyleModes, IReadOnlyList<string> Modes, string Says)
    {
        /// <summary>The button that hands the modes to the sections (his "add that button").</summary>
        public const string LetTheSectionsText = "Let the sections give the mode";

        /// <summary>The box's text.</summary>
        public string Question
        {
            get
            {
                string modes = Modes.Count == 1 ? Modes[0] : string.Join(", ", Modes.Take(Modes.Count - 1)) + " and " + Modes[^1];
                string takes = StyleModes.Count == 1 ? "the style's Mode attribute takes" : "the styles' Mode attributes take";
                return $"Nothing has been generated yet.\n\n{Says} Two modes cannot stand at one place.\n\n"
                    + $"If you let the sections give the mode, {takes} the atom OrganizingElement, in this piece only, "
                    + $"and {modes} still {(Modes.Count == 1 ? "stands" : "stand")} wherever the sections give none. The agent then generates the voices.";
            }
        }

        /// <summary>
        /// The composer lets the sections give the mode: each Mode attribute in the way is given the
        /// atom OrganizingElement in <paramref name="composition"/>, one step of its undo history.
        /// Returns how many were changed. <paramref name="afterUndoRedo"/> runs after that step is
        /// undone or done again.
        /// </summary>
        public int LetTheSectionsGiveTheMode(Composition composition, Action? afterUndoRedo = null)
        {
            ArgumentNullException.ThrowIfNull(composition);
            var undo = new List<Action>();
            var redo = new List<Action>();
            foreach (var style in composition.Idioms.Assigned)
                foreach (var attribute in style.Attributes.Where(a => StyleModes.Any(m => ReferenceEquals(m, a))).ToList())
                    HandToTheForm(style.Attributes, attribute, undo, redo);
            MarkerEdits.Record(LetTheSectionsText, composition, composition, undo, redo, afterUndoRedo);
            return undo.Count;
        }

        /// <summary>
        /// Gives a style's Mode attribute the atom OrganizingElement, so that its mode stands only
        /// where the form gives none (D592 (4)). The attribute itself is never changed, since a
        /// stored style may hold the same one: a copy takes its place in <paramref name="holder"/>.
        /// </summary>
        internal static void HandToTheForm(IList<ZyAttribute> holder, ZyAttribute attribute, List<Action>? undo, List<Action>? redo)
        {
            var handed = attribute.Clone();
            handed.Atoms.Add(new Atom { Symbol = ZySymbol.OrganizingElement });
            void Put(ZyAttribute now, ZyAttribute old)
            {
                int at = holder.IndexOf(old);
                if (at >= 0) holder[at] = now;
            }
            Put(handed, attribute);
            undo?.Add(() => Put(attribute, handed));
            redo?.Add(() => Put(handed, attribute));
        }
    }
}
