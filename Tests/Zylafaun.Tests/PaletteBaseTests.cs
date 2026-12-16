using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Sketch;
using Zylafaun.Services;
using Zylafaun.Services.Colors;
using Zylafaun.Services.Palettes;
using Zylafaun.Views.Controls.Palettes;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D252 point 1 as amended 2026-10-20: a palette is configured by its
/// consumer when it is made and not after. The configuration refuses a size it
/// could not be made at; the palette keeps the definition as it stood when made;
/// and its size cannot be changed afterwards.
/// </summary>
public class PaletteBaseTests
{
    /// <summary>A composition holding attributes of these names, all of Sememe Cadence, so their buttons are drawn and stand together.</summary>
    private static Composition Holding(params string[] names)
    {
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
        foreach (string name in names)
            Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = name, PrimarySymbol = ZySymbol.Cadence }));
        return composition;
    }

    /// <summary>A reference to an attribute the composition does not hold, so it makes no button.</summary>
    private static PaletteReference Unresolvable(string id) => new() { Scope = PaletteScope.Local, TargetId = id };

    /// <summary>A reference to one the composition holds (<see cref="Holding"/>), so its button is drawn.</summary>
    private static PaletteReference Drawn(string id) => new() { Scope = PaletteScope.Local, TargetId = id };

    private static PaletteDefinition TwoButtons() => new()
    {
        Name = "Two",
        Buttons = { Unresolvable("a"), Unresolvable("b") },
    };

    [Fact]
    public void TheConfigurationRefusesASizeNoPaletteCouldBeMadeAt()
    {
        var palette = TwoButtons();

        Assert.Throws<ArgumentOutOfRangeException>(() => new PaletteConfiguration(palette, null, 0, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PaletteConfiguration(palette, null, 100, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PaletteConfiguration(palette, null, double.PositiveInfinity, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PaletteConfiguration(palette, null, 100, 100, itemSpacing: -1));
    }

    [Fact]
    public void ThePaletteIsTheDefinitionAsItStoodWhenMade()
    {
        RunOnStaThread(() =>
        {
            var definition = TwoButtons();
            var control = new PaletteControl(new PaletteConfiguration(definition, null, 300, 100));

            Assert.Equal(300, control.Width);
            Assert.Equal(100, control.Height);
            Assert.Equal(2, control.VanishedButtonCount);   // no such attributes
            Assert.Equal(0, control.ButtonCount);

            definition.Buttons.Add(Unresolvable("c"));

            Assert.Equal(2, control.Palette.Buttons.Count);
            Assert.NotSame(definition, control.Palette);
        });
    }

    [Fact]
    public void TheSizeCannotBeChangedAfterThePaletteIsMade()
    {
        RunOnStaThread(() =>
        {
            var control = new PaletteControl(new PaletteConfiguration(TwoButtons(), null, 300, 100));

            Assert.Throws<InvalidOperationException>(() => control.Width = 400);
            Assert.Throws<InvalidOperationException>(() => control.Height = 50);

            // The refused change left the size as configured.
            Assert.Equal(300, control.Width);
            Assert.Equal(100, control.Height);

            // Setting the same value again changes nothing and is not an error.
            control.Width = 300;
        });
    }

    [Fact]
    public void TheSelectionIsNamedByIndexInThePaletteAndSkipsWhatWasNotDrawn()
    {
        // D252 fifth amendment: the buttons are selectable, and the selection is
        // reported by index into the palette's button list, so a consumer can act on
        // the definition. The reference at index 3 makes no button, so it cannot be
        // selected however it is asked for. (The buttons of one type stand together,
        // D252 eleventh amendment, so the undrawn one — a type of its own — is
        // written here where the palette would put it: after the three of the
        // drawn type.)
        RunOnStaThread(() =>
        {
            var definition = new PaletteDefinition
            {
                Name = "Four",
                Buttons = { Drawn("a"), Drawn("c"), Drawn("d"), Unresolvable("gone") },
            };
            var control = new PaletteControl(new PaletteConfiguration(definition, Holding("a", "c", "d"), 300, 100));
            Assert.Equal(3, control.ButtonCount);

            int told = 0;
            control.SelectionChanged += (_, _) => told++;

            control.SetSelection(new[] { 3, 2, 0 });

            Assert.Equal(new[] { 0, 2 }, control.SelectedIndices);
            Assert.Equal(new[] { "a", "d" }, control.SelectedReferences.Select(r => r.TargetId));
            Assert.Equal(1, told);

            control.ClearSelection();
            Assert.Empty(control.SelectedIndices);
            Assert.Equal(2, told);

            // Clearing an empty selection changes nothing and says nothing.
            control.ClearSelection();
            Assert.Equal(2, told);
        });
    }

    [Fact]
    public void APaletteIsMadeWithTheButtonsOfEachTypeTogether()
    {
        // D252 eleventh amendment: every palette shows the buttons of one type
        // together, whatever order its definition was stored in; the consumer's own
        // definition is left as it was given.
        RunOnStaThread(() =>
        {
            var definition = new PaletteDefinition
            {
                Name = "Mixed",
                Buttons = { Drawn("a"), Unresolvable("gone"), Drawn("c") },
            };
            var control = new PaletteControl(new PaletteConfiguration(definition, Holding("a", "c"), 300, 100));

            Assert.Equal(new[] { "a", "c", "gone" }, control.Palette.Buttons.Select(r => r.TargetId));
            Assert.Equal(new[] { "a", "gone", "c" }, definition.Buttons.Select(r => r.TargetId));
        });
    }

    [Fact]
    public void ACellButtonsOutlineIsTwoPixelsOfItsTypesColorAtAnyHeight()
    {
        // D252 seventh and eighth amendments: a button's outline is its type's color,
        // two device pixels wide whatever the button height — the cell plate is
        // scaled into the height, and the outline must stand outside that scaling.
        RunOnStaThread(() =>
        {
            var attribute = AssetAttributes.Make(SystemRhythmCells.All[0]);
            var expected = AttributeTypeColors.Of(AttributeType.RhythmicCells);

            foreach (double height in new[] { 15.0, 21.0, 60.0 })
            {
                var visual = PaletteButtonVisualRegistry.CreateVisual(attribute, new PaletteVisualContext { ButtonHeight = height });
                var border = Assert.IsType<Border>(visual);

                Assert.Equal(new Thickness(PaletteButtonVisuals.TypeOutlineWidth), border.BorderThickness);
                var brush = Assert.IsType<SolidColorBrush>(border.BorderBrush);
                Assert.Equal(Color.FromRgb(expected.R, expected.G, expected.B), brush.Color);

                visual.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Assert.Equal(height, visual.DesiredSize.Height, 1);
            }
        });
    }

    [Fact]
    public void AnAttributeButtonIsAsWideAsItsName_SixPixelsEitherSide_InTwelvePointText()
    {
        // D252 twelfth amendment (his order 2026-11-29): "Increase the font size of the
        // pallet button text. Set the width of the pallet buttons to fit the text with 6
        // pixels margin on either side of the text." Until then every attribute plate
        // was 117 wide in 9-point text, and a longer name was cut short.
        RunOnStaThread(() =>
        {
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = "Cadence Phrygian Half Cadence" }));
            Assert.True(composition.Attributes.TryAdd(new ZyAttribute { Name = "Mode" }));

            Border Plate(string name, double height, double maxWidth = double.PositiveInfinity)
            {
                var visual = PaletteButtonVisualRegistry.CreateVisual(
                    new PaletteReference { Scope = PaletteScope.Local, TargetId = name },
                    new PaletteVisualContext { ButtonHeight = height, Composition = composition, MaxButtonWidth = maxWidth });
                var plate = Assert.IsType<Border>(visual);
                plate.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                return plate;
            }

            foreach (string name in new[] { "Cadence Phrygian Half Cadence", "Mode" })
            {
                var plate = Plate(name, 21);
                var label = Assert.IsType<TextBlock>(plate.Child);
                Assert.Equal(12, label.FontSize);
                Assert.Equal(new Thickness(6, 0, 6, 0), label.Margin);
                // The label's desired width carries its two margins; the outline adds its own.
                Assert.Equal(label.DesiredSize.Width + 2 * PaletteButtonVisuals.TypeOutlineWidth, plate.DesiredSize.Width, 3);
                Assert.Equal(name, label.Text);
            }

            // The long name is wider than the old fixed plate; the short one narrower.
            Assert.True(Plate("Cadence Phrygian Half Cadence", 21).DesiredSize.Width > 117);
            Assert.True(Plate("Mode", 21).DesiredSize.Width < 117);

            // A name wider than a lane stops at the lane's width.
            Assert.True(Plate("Cadence Phrygian Half Cadence", 21, maxWidth: 80).DesiredSize.Width <= 80);

            // A button too low for 12-point text takes the largest size that fits.
            Assert.Equal(12, PaletteButtonVisuals.AttributeTextSizeFor(21));
            Assert.True(PaletteButtonVisuals.AttributeTextSizeFor(14) < 12);
            Assert.True(PaletteButtonVisuals.AttributeTextSizeFor(14) * 1.35 <= 14 - 2 * PaletteButtonVisuals.TypeOutlineWidth);
        });
    }

    private static void RunOnStaThread(ThreadStart testBody)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try { testBody(); }
            catch (Exception ex) { exception = ex; }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (exception is not null)
            throw new Xunit.Sdk.XunitException(exception.ToString());
    }
}
