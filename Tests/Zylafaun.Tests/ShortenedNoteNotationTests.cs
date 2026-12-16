using System.Linq;
using System.Windows;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Notation;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report 2026-10-30: "When I shorten a note in a bar, the removed space in the
    /// notation window is not replaced with a rest." The span a shortened note gives up is an
    /// artifact (D107); the Notation writes it as rests of its length. And the docking
    /// window's placement keeps its title bar on the screen.
    /// </summary>
    public class ShortenedNoteNotationTests
    {
        [Fact]
        public void AnArtifactInABar_IsWrittenAsRestsOfItsLength()
        {
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var measures = composition.Measures.ToList();
            ulong bar = measures[0].Duration;
            ulong sixteenth = bar / 16;

            // A quarter, then five sixteenths of artifact (no one value holds it), then an
            // eighth, a dotted eighth and an eighth.
            NotePlacement.PlaceNote(measures, composition.ChannelCount, 0, 72, new MetricLength(4), 100, 1);
            NotePlacement.PlaceNote(measures, composition.ChannelCount, 9 * sixteenth, 74, new MetricLength(8), 100, 1);
            NotePlacement.PlaceNote(measures, composition.ChannelCount, 11 * sixteenth, 76, new MetricLength(8, 1), 100, 1);
            NotePlacement.PlaceNote(measures, composition.ChannelCount, 14 * sixteenth, 77, new MetricLength(8), 100, 1);
            var channelBar = measures[0].GetChannelBar(1)!;
            var artifact = Assert.Single(channelBar.Events.OfType<ZyArtifact>());
            Assert.Equal(5 * sixteenth, artifact.MetricChronons);

            var score = CompositionToAlphaTab.Build(measures, new[] { 1 });
            var beats = score.Tracks[0].Staves[0].Bars[0].Voices[0].Beats;

            // Quarter note; the artifact as a quarter rest and a sixteenth rest; then the
            // three notes.
            Assert.Equal(6, beats.Count);
            Assert.Empty(beats[1].Notes);
            Assert.Equal(AlphaTab.Model.Duration.Quarter, beats[1].Duration);
            Assert.Empty(beats[2].Notes);
            Assert.Equal(AlphaTab.Model.Duration.Sixteenth, beats[2].Duration);
        }

        [Fact]
        public void ABarOfArtifactsAlone_IsStillAWholeBarRest()
        {
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var score = CompositionToAlphaTab.Build(composition.Measures.ToList(), new[] { 1 });
            var beats = score.Tracks[0].Staves[0].Bars[0].Voices[0].Beats;
            Assert.Single(beats);
            Assert.Equal(AlphaTab.Model.Duration.Whole, beats[0].Duration);
        }

        [Fact]
        public void APlaceAboveTheScreen_IsMovedDown_ItsBottomKept()
        {
            var work = new Rect(1707, 0, 1707, 912);
            var placed = Views.MainWindow.KeepTitleBarOnScreen(new Rect(1707, -24, 853, 936), work, 200);
            Assert.Equal(0, placed.Top);
            Assert.Equal(912, placed.Bottom);
            Assert.Equal(853, placed.Width);

            var onScreen = new Rect(1800, 40, 600, 500);
            Assert.Equal(onScreen, Views.MainWindow.KeepTitleBarOnScreen(onScreen, work, 200));
        }
    }
}
