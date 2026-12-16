using System.Windows;
using Xunit;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D415 eighth amendment (his order 2026-11-26): the Notation window resizes from a frame
    /// 6 units wide on the left, right and bottom and from the top 5 units of its title bar,
    /// its buttons excepted. The hit test that tells Windows which edge a point is on.
    /// </summary>
    public class WindowEdgeResizeTests
    {
        private static readonly Size Window = new(600, 400);
        private const double Side = 6, Top = 5, Corner = 16;

        // The title bar's button groups as the Notation window has them: top left and top right.
        private static readonly Rect[] Buttons = { new(1, 1, 34, 16), new(600 - 52, 1, 52, 16) };

        private static int At(double x, double y) => WindowEdgeResize.HitTest(Window, new Point(x, y), Side, Top, Corner, Buttons);

        [Fact]
        public void EachEdgeBandGivesItsEdge()
        {
            Assert.Equal(WindowEdgeResize.HTLEFT, At(2, 200));
            Assert.Equal(WindowEdgeResize.HTRIGHT, At(597, 200));
            Assert.Equal(WindowEdgeResize.HTBOTTOM, At(300, 397));
            Assert.Equal(WindowEdgeResize.HTTOP, At(300, 2));
        }

        [Fact]
        public void EachCornerGivesItsCorner_AlongBothEdges()
        {
            Assert.Equal(WindowEdgeResize.HTBOTTOMLEFT, At(2, 390));
            Assert.Equal(WindowEdgeResize.HTBOTTOMLEFT, At(12, 397));
            Assert.Equal(WindowEdgeResize.HTBOTTOMRIGHT, At(597, 390));
            Assert.Equal(WindowEdgeResize.HTBOTTOMRIGHT, At(588, 397));
            // The top corners lie under the title-bar buttons but for the accent line above them.
            Assert.Equal(WindowEdgeResize.HTTOPLEFT, At(10, 0.5));
            Assert.Equal(WindowEdgeResize.HTTOPRIGHT, At(590, 0.5));
        }

        [Fact]
        public void TheTitleBarButtons_TheScoreAndTheLaneStayTheWindowsOwn()
        {
            Assert.Equal(WindowEdgeResize.HTCLIENT, At(20, 4));    // the ? and ⊝, top left
            Assert.Equal(WindowEdgeResize.HTCLIENT, At(590, 4));   // the dock button and the red X
            Assert.Equal(WindowEdgeResize.HTCLIENT, At(300, 200)); // the score
            Assert.Equal(WindowEdgeResize.HTCLIENT, At(590, 200)); // the score's scroll bar, inside the frame
            Assert.Equal(WindowEdgeResize.HTCLIENT, At(300, 385)); // the control lane, above the bottom edge
            Assert.Equal(WindowEdgeResize.HTCLIENT, At(300, 10));  // the title bar below its top edge: it moves the window
        }

        [Fact]
        public void APointOutsideTheWindowIsNotAnEdge()
        {
            Assert.Equal(WindowEdgeResize.HTCLIENT, At(-1, 200));
            Assert.Equal(WindowEdgeResize.HTCLIENT, At(600, 200));
        }
    }
}
