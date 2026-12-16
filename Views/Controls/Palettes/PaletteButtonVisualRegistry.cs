using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Sketch;
using Zylafaun.Services;
using Zylafaun.Services.Palettes;

namespace Zylafaun.Views.Controls.Palettes
{
    /// <summary>
    /// What a palette button visual is made from: the palette's button height, and
    /// the open composition when there is one (a LOCAL attribute is found in it).
    /// </summary>
    public sealed class PaletteVisualContext
    {
        /// <summary>The height the visual must take — every button on a palette has it.</summary>
        public double ButtonHeight { get; init; } = PaletteDefinition.DefaultButtonHeight;

        /// <summary>
        /// The open composition, where a Local reference finds its attribute. Null when
        /// no composition is open, which makes every Local reference unresolvable.
        /// </summary>
        public Composition? Composition { get; init; }

        /// <summary>
        /// The widest a button may be: the width a lane of the palette offers. A visual
        /// whose width follows its own text (the attribute plate, D252 twelfth amendment)
        /// stops here and cuts its text short with an ellipsis rather than run past the
        /// palette's edge. Unbounded where no palette is drawing (the preview area).
        /// </summary>
        public double MaxButtonWidth { get; init; } = double.PositiveInfinity;
    }

    /// <summary>
    /// Makes the visual for one palette button from the attribute it stands for, or
    /// returns null when it cannot; the attribute's name on a plate is drawn then.
    /// </summary>
    public delegate FrameworkElement? PaletteButtonVisualFactory(
        ZyAttribute attribute, PaletteVisualContext context);

    /// <summary>
    /// The one place a palette button's look comes from (ruling D252 point 10: the
    /// look belongs to what the button stands for, not to the palette). The palette
    /// control and the creation studio both ask this registry, so an attribute looks the
    /// same wherever it is shown.
    /// <para>
    /// Every button stands for an attribute (D252 sixteenth amendment), and every
    /// attribute has a look: its name on a plate, registered under
    /// <see cref="AttributeKey"/>. An attribute that stands for an asset
    /// (<see cref="AssetAttributes.AssetAtomOf"/>) is drawn by the maker registered under
    /// that asset's kind, when there is one: a rhythm and a rhythmic cell show their
    /// notation. Until that amendment an asset type without a maker could not be put on a
    /// palette, and the studio showed a notice saying so (D257); no such type is left.
    /// </para>
    /// <para>
    /// Registrations live in <see cref="PaletteButtonVisuals"/> — one method per
    /// kind. That is where a new kind's maker is added.
    /// </para>
    /// </summary>
    public static class PaletteButtonVisualRegistry
    {
        /// <summary>The key of the plate carrying an attribute's name.</summary>
        public const string AttributeKey = "Attribute";

        private static readonly Dictionary<string, PaletteButtonVisualFactory> Factories =
            new(StringComparer.Ordinal);

        static PaletteButtonVisualRegistry()
        {
            PaletteButtonVisuals.RegisterAll();
        }

        /// <summary>
        /// The key an attribute's look is found under: the kind of the asset it stands
        /// for when that kind has a maker, and otherwise <see cref="AttributeKey"/>.
        /// </summary>
        public static string KeyFor(ZyAttribute attribute) =>
            AssetAttributes.AssetAtomOf(attribute)?.AssetKind is { } kind && Factories.ContainsKey(kind)
                ? kind
                : AttributeKey;

        /// <summary>
        /// Registers the maker for one key, replacing any maker already standing under it.
        /// </summary>
        public static void Register(string key, PaletteButtonVisualFactory factory)
        {
            ArgumentNullException.ThrowIfNull(factory);
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("A key is required.", nameof(key));

            Factories[key] = factory;
        }

        /// <summary>The keys that have a maker, ordered.</summary>
        public static IReadOnlyList<string> RegisteredKeys =>
            Factories.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();

        /// <summary>
        /// The visual for this button, or null when its attribute cannot be found — it was
        /// deleted, or the composition holding a Local one is not the open one. A null
        /// makes the button vanish from the palette (his ruling, 2026-08-27).
        /// </summary>
        public static FrameworkElement? CreateVisual(PaletteReference reference, PaletteVisualContext context) =>
            PaletteButtonTypes.AttributeOf(reference, context.Composition) is { } attribute
                ? CreateVisual(attribute, context)
                : null;

        /// <summary>
        /// The visual of an attribute's button. An attribute whose drawing cannot be made
        /// — the copy it holds cannot be read — shows its name.
        /// </summary>
        public static FrameworkElement? CreateVisual(ZyAttribute attribute, PaletteVisualContext context)
        {
            ArgumentNullException.ThrowIfNull(attribute);

            string key = KeyFor(attribute);
            return Make(key, attribute, context)
                ?? (key == AttributeKey ? null : Make(AttributeKey, attribute, context));
        }

        /// <summary>A maker that throws is reported and gives nothing, rather than breaking the whole palette.</summary>
        private static FrameworkElement? Make(string key, ZyAttribute attribute, PaletteVisualContext context)
        {
            if (!Factories.TryGetValue(key, out var factory)) return null;

            try
            {
                return factory(attribute, context);
            }
            catch (Exception ex)
            {
                Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Palettes",
                    $"The visual maker for {key} failed on \"{attribute.Name}\": {ex.Message}");
                return null;
            }
        }
    }
}
