using Xunit;
using Zylafaun.Models;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D425 and its first amendment (his report 2026-11-10): the Sketch tab opens for a
    /// composition that holds sketch data, and for one with no surface channel yet — still being
    /// begun, whichever run made it — so a composition saved from File ▸ New before any channel
    /// was defined can be given its channels in the Sketch when it is opened again.
    /// </summary>
    public class SketchAvailabilityTests
    {
        [Fact]
        public void A_composition_with_no_surface_channel_opens_its_sketch()
        {
            var composition = new Composition(surfaceChannelCount: 0, initialMeasureCount: 4);
            Assert.False(MainWindow.HasSketchData(composition));
            Assert.True(MainWindow.IsStillBeingBegun(composition));
            Assert.True(MainWindow.SketchOpensFor(composition));
        }

        [Fact]
        public void A_composition_with_music_channels_and_no_sketch_data_keeps_its_sketch_shut()
        {
            var composition = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            Assert.False(MainWindow.HasSketchData(composition));
            Assert.False(MainWindow.IsStillBeingBegun(composition));
            Assert.False(MainWindow.SketchOpensFor(composition));
        }
    }
}
