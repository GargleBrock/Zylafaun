using System.IO;
using System.Windows;
using Xunit;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D250 second amendment (his order 2026-10-28): the Chord at Cursor window reopens where
    /// he last dragged it, on this run and the next. The place is kept in the settings file;
    /// a place no longer on the desktop is passed over for the default.
    /// </summary>
    public class CursorChordWindowPlaceTests
    {
        [Fact]
        public void ThePlace_IsStoredInTheSettingsFile_AndIsUnsetUntilHeDragsIt()
        {
            string path = Path.Combine(Path.GetTempPath(), $"zy-cursor-chord-{System.Guid.NewGuid():N}.json");
            try
            {
                var store = new SharedSettingsStore(path);
                var fresh = store.Load();
                Assert.True(double.IsNaN(fresh.CursorChordWindowLeft));
                Assert.True(double.IsNaN(fresh.CursorChordWindowTop));

                fresh.CursorChordWindowLeft = 1234.5;
                fresh.CursorChordWindowTop = 210;
                store.Save(fresh);

                var reloaded = new SharedSettingsStore(path).Load();
                Assert.Equal(1234.5, reloaded.CursorChordWindowLeft);
                Assert.Equal(210, reloaded.CursorChordWindowTop);
            }
            finally { File.Delete(path); }
        }

        [Theory]
        [InlineData(100, 100, true)]
        [InlineData(-60, 0, true)]        // partly off the left edge, still 80 units showing
        [InlineData(1900, 1000, true)]
        [InlineData(-200, 100, false)]    // off the left edge
        [InlineData(1950, 100, false)]    // off the right edge
        [InlineData(100, -10, false)]     // above the top
        [InlineData(100, 1050, false)]    // off the bottom
        [InlineData(3000, 100, false)]    // on a second monitor no longer connected
        public void APlace_MustLeaveTheWindowOnTheDesktop(double left, double top, bool reachable)
        {
            var desktop = new Rect(0, 0, 2000, 1100);
            Assert.Equal(reachable, CursorChordWindow.IsReachableOnScreen(left, top, desktop));
        }
    }
}
