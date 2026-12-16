using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Local palettes travel in the composition file (ruling D252). A local palette
    /// may hold links to System objects as well as to local ones, so each button's
    /// own scope is written; the palette's own scope is not, because a palette in
    /// the composition file is a local palette by being there.
    /// </summary>
    public class LocalPalettePersistenceTests
    {
        [Fact]
        public void ALocalPaletteRoundTripsWithBothScopesOnItsButtons()
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 1);

            var palette = new PaletteDefinition
            {
                Name = "This piece",
                Scope = PaletteScope.Local,
                ButtonHeight = 28,
                IsUserExtensible = true,
            };
            palette.TryAdd(new PaletteReference
            {
                Scope = PaletteScope.System,
                TargetId = "Son Clave 3-2",
            });
            palette.TryAdd(new PaletteReference
            {
                Scope = PaletteScope.Local,
                TargetId = "Cadence_1",
            });
            comp.Palettes.Add(palette);

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));

            var back = Assert.Single(restored.Palettes);
            Assert.Equal("This piece", back.Name);
            Assert.Equal(PaletteScope.Local, back.Scope);
            Assert.Equal(28, back.ButtonHeight);
            Assert.True(back.IsUserExtensible);

            Assert.Equal(2, back.Buttons.Count);
            Assert.Equal(PaletteScope.System, back.Buttons[0].Scope);
            Assert.Equal("Son Clave 3-2", back.Buttons[0].TargetId);
            Assert.Equal(PaletteScope.Local, back.Buttons[1].Scope);
            Assert.Equal("Cadence_1", back.Buttons[1].TargetId);
        }

        [Fact]
        public void AFileWithNoPaletteBlockLoadsWithNoPalettes()
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 1);
            var dto = CompositionMapper.ToFileDto(comp);

            // A composition with no palettes writes no palette block at all — which
            // is also what every file written before palettes existed carries.
            Assert.Null(dto.Composition.Palettes);

            var restored = CompositionMapper.FromFileDto(dto);
            Assert.Empty(restored.Palettes);
        }

        [Fact]
        public void ButtonOrderIsTheFlowOrderAndSurvivesTheRoundTrip()
        {
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 1);
            var palette = new PaletteDefinition { Name = "Order", Scope = PaletteScope.Local };
            foreach (string id in new[] { "A", "B", "C" })
            {
                palette.TryAdd(new PaletteReference
                {
                    Scope = PaletteScope.Local,
                    TargetId = id,
                });
            }
            comp.Palettes.Add(palette);

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));

            Assert.Equal(
                new[] { "A", "B", "C" },
                Assert.Single(restored.Palettes).Buttons.Select(b => b.TargetId));
        }
    }
}
