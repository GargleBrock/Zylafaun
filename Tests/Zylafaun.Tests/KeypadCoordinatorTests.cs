using System.Windows;
using Xunit;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>D396: the changed-over keypad slides from where the old one stood to its own
    /// place. The slide's starting offset is the two corners' difference in layout units.</summary>
    public class KeypadCoordinatorTests
    {
        [Fact]
        public void SlideDelta_IsTheOldCornerLessTheNew_InLayoutUnits()
        {
            // The old keypad stood at (900, 400) on a 150% screen; the new one opens at (300, 700).
            var (dx, dy) = KeypadCoordinator.SlideDelta(new Point(900, 400), new Point(300, 700), 1.5, 1.5);
            Assert.Equal(400, dx);
            Assert.Equal(-200, dy);
        }

        [Fact]
        public void SlideDelta_IsZeroWhenTheTwoPlacesAgree()
        {
            var (dx, dy) = KeypadCoordinator.SlideDelta(new Point(120, 80), new Point(120, 80), 1.0, 1.0);
            Assert.Equal(0, dx);
            Assert.Equal(0, dy);
        }
    }
}
