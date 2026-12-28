using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Colors;
using Zylafaun.Services;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Controls.Palettes
{
    /// <summary>
    /// The button visuals, one registration method each (ruling D252 point 10: a
    /// button's look belongs to what it stands for). Every button stands for an
    /// attribute (D252 sixteenth amendment). An attribute shows its name on a plate; one
    /// that stands for a rhythm or a rhythmic cell shows the notation of it, drawn from
    /// the copy the attribute holds, as the rhythm and cell buttons looked when they were
    /// assets. A further kind of asset gains a drawing by getting a method here and a line
    /// in <see cref="RegisterAll"/>; until then its attributes show their names.
    /// <para>
    /// EVERY PLATE'S OUTLINE IS THE COLOR OF ITS ATTRIBUTE'S SEMEME (D252 seventh
    /// amendment, his order 2026-10-23, and fifteenth, 2026-12-06): a maker takes its
    /// border brush from <see cref="SememeOutline"/>, so the buttons that stand together
    /// are told from the next by their outline alone, with no band behind them. An
    /// attribute with no Sememe keeps the passive gray every plate had before.
    /// The outline is <see cref="TypeOutlineWidth"/> device pixels wide on every
    /// button (his order 2026-10-23: "widen the borders to 2 pixels"); a plate that
    /// is scaled into the button height gets it OUTSIDE the scaling, through
    /// <see cref="OutlinedAndScaled"/>, so the line is never thinned with the plate.
    /// A new maker does the same.
    /// </para>
    /// </summary>
    public static class PaletteButtonVisuals
    {
        /// <summary>The width of every button's type outline, in device pixels. A knob.</summary>
        public const double TypeOutlineWidth = 2;

        /// <summary>
        /// The attribute plate's text size (D252 twelfth amendment, his order
        /// 2026-11-29: "Increase the font size of the pallet button text"; it was 9).
        /// A knob. A button too low for it takes the largest size that fits.
        /// </summary>
        public const double AttributeTextSize = 12;

        /// <summary>
        /// The room between an attribute plate's name and its outline, at either side
        /// (D252 twelfth amendment, his order 2026-11-29: "Set the width of the pallet
        /// buttons to fit the text with 6 pixels margin on either side of the text").
        /// The plate's width follows its name; until then every plate was 117 wide and
        /// a longer name was cut short.
        /// </summary>
        public const double AttributeTextMargin = 6;

        /// <summary>A line of text stands about this many times its size tall.</summary>
        private const double LineHeightPerTextSize = 1.35;

        /// <summary>The smallest text an attribute plate shows, on the lowest button.</summary>
        private const double SmallestAttributeTextSize = 6;

        /// <summary>
        /// The text size of an attribute plate on a button this tall:
        /// <see cref="AttributeTextSize"/>, or the largest size whose line fits inside
        /// the outline when the button is lower than that needs.
        /// </summary>
        public static double AttributeTextSizeFor(double buttonHeight)
        {
            double inside = buttonHeight - 2 * TypeOutlineWidth;
            double fits = Math.Floor(inside / LineHeightPerTextSize);
            return Math.Max(SmallestAttributeTextSize, Math.Min(AttributeTextSize, fits));
        }

        private static bool _registered;

        /// <summary>
        /// Puts every authored visual into the registry. Called once, from the
        /// registry's static constructor.
        /// </summary>
        public static void RegisterAll()
        {
            if (_registered) return;
            _registered = true;

            RegisterRhythmicCellVisual();
            RegisterRhythmVisual();
            RegisterAttributeVisual();
        }

        /// <summary>
        /// An attribute that stands for a rhythmic cell, in the rhythmic-cell style: the
        /// cell drawn by <see cref="RhythmCellStrip"/> at the unit it was authored at,
        /// with the attribute's name under it, on the black plate — the same look the
        /// Rhythm Studio's cell palette gives a cell. A cell carrying a tuplet shows no
        /// name text, the strip taking that band for its tuplet brace, as it does there.
        /// <para>
        /// The drawing has a natural height of its own, and a palette gives every
        /// button ONE height, so the finished plate is scaled uniformly into the
        /// palette's height; its width follows from that, which is exactly the free
        /// width D252 point 2 allows.
        /// </para>
        /// </summary>
        private static void RegisterRhythmicCellVisual()
        {
            PaletteButtonVisualRegistry.Register(AssetAttributes.RhythmicCellKind,
                static (attribute, context) =>
                {
                    if (AssetAttributes.AssetOf(attribute) is not RhythmCell cell) return null;

                    var strip = new RhythmCellStrip();
                    strip.Show(cell, cell.AuthoredUnitDenominator);

                    var stack = new StackPanel();
                    stack.Children.Add(strip);

                    if (!cell.HasTuplet)
                    {
                        stack.Children.Add(new TextBlock
                        {
                            // "Rhythmic Mode" is abbreviated on the plate only, as it is
                            // in the Rhythm Studio; the name itself is untouched.
                            Text = attribute.DisplayName.Replace("Rhythmic Mode", "R.M."),
                            FontSize = 10,
                            Foreground = new SolidColorBrush(Color.FromRgb(0xBB, 0xBB, 0xBB)),
                            TextWrapping = TextWrapping.NoWrap,
                            Margin = new Thickness(4, 0, 4, 2),
                            HorizontalAlignment = HorizontalAlignment.Center,
                        });
                    }

                    var button = OutlinedAndScaled(stack, context.ButtonHeight, SememeOutline(attribute.PrimarySymbol));

                    HelpPageCardWords.GiveCard(button, attribute.DisplayName, CardPage, "RhythmicCell",
                        ("cell", cell.Name), ("lengths", cell.DescribeLengths()));
                    return button;
                });
        }

        /// <summary>
        /// An attribute that stands for a rhythm, drawn by <see cref="RhythmAssetStrip"/>
        /// (D276): the rhythm's time signature, its event line, and only the events that
        /// fit on the button — on the same black plate, scaled uniformly into the
        /// palette's button height the way the cell plate is. No name text: the signature
        /// band takes the room the cell's name band takes, which is what keeps the two
        /// kinds' note glyphs at near the same size on one palette.
        /// <para>
        /// Right-clicking the button opens the Rhythm Studio displaying the rhythm
        /// read-only — only playing works there (D276). What it displays is the copy the
        /// attribute holds at the click.
        /// </para>
        /// </summary>
        private static void RegisterRhythmVisual()
        {
            PaletteButtonVisualRegistry.Register(AssetAttributes.RhythmKind,
                static (attribute, context) =>
                {
                    if (AssetAttributes.AssetOf(attribute) is not RhythmAsset rhythm) return null;

                    var strip = new RhythmAssetStrip();
                    strip.Show(rhythm);

                    var button = OutlinedAndScaled(strip, context.ButtonHeight, SememeOutline(attribute.PrimarySymbol));

                    button.MouseRightButtonUp += (sender, e) =>
                    {
                        e.Handled = true;
                        if (AssetAttributes.AssetOf(attribute) is not RhythmAsset current) return;
                        Views.RhythmStudioWindow.ShowAssetReadOnly(
                            Window.GetWindow((System.Windows.DependencyObject)sender!), current);
                    };

                    HelpPageCardWords.GiveCard(button, attribute.DisplayName, CardPage, "Rhythm",
                        ("rhythm", rhythm.ResourceNameId),
                        ("time signature", $"{rhythm.Signature.Numerator}/{rhythm.Signature.Denominator}"),
                        ("bars", $"{rhythm.BarCount} bar{(rhythm.BarCount == 1 ? "" : "s")}"),
                        ("attacks", $"{rhythm.Onsets.Length}"));
                    return button;
                });
        }

        /// <summary>
        /// Any other attribute: a black plate carrying the attribute's name in white,
        /// outlined in its Sememe's color. The plate is as wide as its name, with
        /// <see cref="AttributeTextMargin"/> between the name and the outline at either
        /// side, and the name is <see cref="AttributeTextSize"/> (D252 twelfth
        /// amendment). Only a name wider than a lane of the palette is cut short, with
        /// an ellipsis, at the lane's width.
        /// </summary>
        private static void RegisterAttributeVisual()
        {
            PaletteButtonVisualRegistry.Register(PaletteButtonVisualRegistry.AttributeKey,
                static (attribute, context) =>
                {
                    var label = new TextBlock
                    {
                        Text = attribute.DisplayName,
                        Foreground = Brushes.White,
                        FontSize = AttributeTextSizeFor(context.ButtonHeight),
                        TextWrapping = TextWrapping.NoWrap,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(AttributeTextMargin, 0, AttributeTextMargin, 0),
                    };

                    // No Width: the plate takes its name's width, the margins and the
                    // outline (D252 twelfth amendment), up to a lane's width.
                    var plate = new Border
                    {
                        MaxWidth = context.MaxButtonWidth,
                        Height = context.ButtonHeight,
                        Background = Brushes.Black,
                        BorderBrush = SememeOutline(attribute.PrimarySymbol),
                        BorderThickness = new Thickness(TypeOutlineWidth),
                        Child = label,
                    };

                    HelpCard.SetTitle(plate, attribute.DisplayName);
                    HelpCard.SetParts(plate, () => AttributeCard(attribute));
                    return plate;
                });
        }

        /// <summary>The page the cards of a palette's buttons are written in.</summary>
        private const string CardPage = "palette-button-cards.md";

        /// <summary>The card of any other attribute: its description (<see cref="ZyAttribute.Description"/>),
        /// line by line, the words before each value written in the page.</summary>
        private static IReadOnlyList<HelpCardPart> AttributeCard(ZyAttribute attribute)
        {
            var lines = new List<HelpCardPart>
            {
                HelpCardPart.Made(attribute.DisplayName),
                HelpPageCardWords.Part(CardPage, "TimeShape").With(("time shape", attribute.TimeShapeText)),
            };
            if (attribute.PrimarySymbol != ZySymbol.Undefined)
                lines.Add(HelpPageCardWords.Part(CardPage, "Symbol").With(("symbol", attribute.PrimarySymbol.ToString())));
            if (attribute.CarriesValue)
                lines.Add(HelpPageCardWords.Part(CardPage, "Value").With(("value", attribute.ValueText)));
            lines.AddRange(attribute.Atoms.Select(a => HelpCardPart.Made(a.DisplayText)));
            return lines.Select(l => l.OnTheNextLine()).ToList();
        }

        /// <summary>
        /// A plate drawn at its own natural size — the black plate with its 2px padding
        /// around <paramref name="content"/> — scaled uniformly into the button height,
        /// with the type outline drawn AROUND the scaling at
        /// <see cref="TypeOutlineWidth"/>: the outline is never scaled with the plate,
        /// so it is the same two device pixels on every button whatever the height.
        /// The whole stands exactly <paramref name="buttonHeight"/> tall; its width
        /// follows from the plate's shape, as D252 point 2 allows.
        /// </summary>
        private static FrameworkElement OutlinedAndScaled(UIElement content, double buttonHeight, Brush outline)
        {
            var plate = new Border
            {
                Background = Brushes.Black,
                Padding = new Thickness(2),
                Child = content,
            };

            var scaled = new Viewbox
            {
                Height = Math.Max(1, buttonHeight - 2 * TypeOutlineWidth),
                Stretch = Stretch.Uniform,
                Child = plate,
            };

            return new Border
            {
                Background = Brushes.Black,
                BorderBrush = outline,
                BorderThickness = new Thickness(TypeOutlineWidth),
                Child = scaled,
            };
        }

        /// <summary>One frozen brush per standing (group or loose Sememe), shared.</summary>
        private static readonly Dictionary<string, Brush> SememeOutlines = new();

        /// <summary>
        /// The outline brush of an attribute plate (D252 fifteenth amendment, his answer
        /// 2026-12-06): the color of its Sememe's standing from
        /// <see cref="SememeColors"/> — the symbol group holding the Sememe, or the
        /// Sememe itself when it is in no group. No Sememe gives the passive outline.
        /// </summary>
        public static Brush SememeOutline(Zylafaun.Models.ZySymbol sememe)
        {
            if (SememeColors.StandingOf(sememe) is not { } standing) return PassiveOutline();

            lock (SememeOutlines)
            {
                if (!SememeOutlines.TryGetValue(standing.Key, out var brush))
                {
                    var color = SememeColors.Of(sememe);
                    brush = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
                    brush.Freeze();
                    SememeOutlines[standing.Key] = brush;
                }
                return brush;
            }
        }

        private static Brush PassiveOutline() =>
            Application.Current?.TryFindResource("ZyPassiveOutline") as Brush
            ?? new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x5A));
    }
}
