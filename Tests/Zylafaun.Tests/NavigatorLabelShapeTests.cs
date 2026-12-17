using System.Linq;
using Xunit;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D591 (his report 2026-12-17: the labels "are stretched horizontally, and the font
    /// proportions are not the same. Sometimes text is quite blurry when you zoom in"):
    /// a label's picture keeps the shape of its place on the box, and holds the text only.
    /// </summary>
    public class NavigatorLabelShapeTests
    {
        [Theory]
        [InlineData(480.0, 3.0)]      // a long thin box, thinner than the smallest picture
        [InlineData(2.0, 6.0)]        // a narrow box
        [InlineData(12000.0, 40.0)]   // a box far longer than the largest picture
        [InlineData(200.0, 20.0)]     // drawn as it shows
        public void A_label_picture_keeps_the_shape_of_its_place_on_the_box(double widthPixels, double heightPixels)
        {
            const double unitsPerPixel = 0.01;
            var (w, h) = DeepStructureControl.LabelPixelSize(widthPixels * unitsPerPixel, heightPixels * unitsPerPixel, unitsPerPixel, unitsPerPixel);
            Assert.Equal(widthPixels / heightPixels, w / h, 6);
            Assert.True(System.Math.Max(w, h) <= 5000.0 + 1e-6);
        }

        [Fact]
        public void The_plate_shows_the_text_in_its_middle_and_the_picture_edge_at_its_ends()
        {
            var mesh = DeepStructureControl.LabelPlateMesh(plateWidth: 10.0, textWidth: 2.0, height: 1.0);
            Assert.Equal(12, mesh.Positions.Count);
            Assert.Equal(-5.0, mesh.Positions.Min(p => p.X), 9);
            Assert.Equal(5.0, mesh.Positions.Max(p => p.X), 9);
            // Left end: the picture's left edge only; middle: the whole picture; right end: its right edge.
            Assert.All(Enumerable.Range(0, 4), i => Assert.Equal(0.0, mesh.TextureCoordinates[i].X));
            Assert.Equal(new[] { 0.0, 1.0 }, Enumerable.Range(4, 4).Select(i => mesh.TextureCoordinates[i].X).Distinct().OrderBy(x => x));
            Assert.All(Enumerable.Range(8, 4), i => Assert.Equal(1.0, mesh.TextureCoordinates[i].X));

            // Text as wide as the plate: one piece.
            Assert.Equal(4, DeepStructureControl.LabelPlateMesh(10.0, 10.0, 1.0).Positions.Count);
        }
    }
}
