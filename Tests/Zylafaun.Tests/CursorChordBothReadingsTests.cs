using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D598 fourth amendment (2026-12-23, his "Both readings side by side"): where a note is
/// set aside, the Chord at the cursor window shows the reading in context and the reading from
/// the notes alone beside each other, each with its chord name and its root.
/// </summary>
public class CursorChordBothReadingsTests
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    /// <summary>Measure 1: E4 on two staves, C5 held, and on beat 4 a D5 that passes from E5 to
    /// the C5 of measure 2 (check 263, measure 14). Under an A Aeolian key marker.</summary>
    private static Composition PassingToneUnderAChurchMode()
    {
        var comp = new Composition(surfaceChannelCount: 4, initialMeasureCount: 2);
        var ch = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).Select(c => c.ChannelIndex).Take(4).ToList();
        Add(comp, ch[0], 0, 0, 3, 76); Add(comp, ch[0], 0, 3, 1, 74); Add(comp, ch[0], 1, 0, 4, 72);
        Add(comp, ch[1], 0, 0, 4, 72); Add(comp, ch[1], 1, 0, 4, 69);
        Add(comp, ch[2], 0, 0, 4, 64); Add(comp, ch[2], 1, 0, 4, 64);
        Add(comp, ch[3], 0, 0, 4, 64); Add(comp, ch[3], 1, 0, 4, 57);
        comp.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(9, "Aeolian")));
        return comp;
    }

    private static void Add(Composition comp, int channel, int measure, int beat, int quarters, int pitch)
    {
        var m = comp.Measures[measure];
        m.GetChannelBar(channel)!.AddEvent(new ZyNote(
            startTime: (ulong)beat * Q, duration: (ulong)quarters * Q, pitch: pitch, velocity: 80,
            channel: channel, sourceKind: EventSourceKind.Generated)
        {
            AbsoluteStartTime = m.StartTime + (ulong)beat * Q,
            MetricChronons = (ulong)quarters * Q,
        }, comp);
    }

    /// <summary>D598 fifth amendment (2026-12-25, his "Idiom/style is carried in the sketch
    /// window"): where the piece has a style, the style standing at the cursor decides whether
    /// the chord is read in context; the key marker decides only where the piece has none.</summary>
    [Fact]
    public void TheStyleStandingAtTheCursor_DecidesWhetherTheChordIsReadInContext()
    {
        var comp = PassingToneUnderAChurchMode();
        var ch = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).Select(c => c.ChannelIndex).Take(4).ToList();

        // No style in the piece: the key marker decides, as before.
        Assert.True(CursorChordWindow.ReadsInContextAt(comp, ch, 3 * Q, "Aeolian"));
        Assert.False(CursorChordWindow.ReadsInContextAt(comp, ch, 3 * Q, "Major"));
        Assert.False(CursorChordWindow.ReadsInContextAt(comp, ch, 3 * Q, null));

        // Palestrina, a style of the Diatonic Modal idiom: in context under any key marker and under none.
        SketchStylesTests.Define(comp, 0, "Mine", "Palestrina",
            SketchStylesTests.Of(Zylafaun.Models.Pitch.Syntax.DiatonicModalTempered, SketchStylesTests.White), 1.0);
        Assert.True(CursorChordWindow.ReadsInContextAt(comp, ch, 3 * Q, null));
        Assert.True(CursorChordWindow.ReadsInContextAt(comp, ch, 3 * Q, "Major"));

        // The name of a collection of styles is no style (D599 second amendment), whatever the
        // record's idiom says: the key marker decides. The check pieces of December 2026 are so.
        var collection = PassingToneUnderAChurchMode();
        SketchStylesTests.Define(collection, 0, "Modal", "Late Renaissance polyphony", Zylafaun.Models.Pitch.IdiomDefaults.DefaultCMajorLike(), 1.0);
        Assert.True(CursorChordWindow.ReadsInContextAt(collection, ch, 3 * Q, "Aeolian"));
        Assert.False(CursorChordWindow.ReadsInContextAt(collection, ch, 3 * Q, "Major"));

        // Free Chromaticism: the notes alone, under a church-mode key marker too.
        var free = PassingToneUnderAChurchMode();
        SketchStylesTests.Define(free, 0, "Free", "Free Chromaticism",
            SketchStylesTests.Of(Zylafaun.Models.Pitch.Syntax.Chromaticism, SketchStylesTests.All), 1.0);
        Assert.False(CursorChordWindow.ReadsInContextAt(free, ch, 3 * Q, "Aeolian"));
    }

    [Fact]
    public void TheNotesAloneAreReadWithTheirNameAndTheirRoot()
    {
        // E4 C5 D5, no key: the reading of D101's second amendment, and its root's note name.
        var (name, root) = CursorChordWindow.ReadingOfTheNotesAlone(new[] { 64, 72, 74 }, key: null);
        Assert.Equal("Major ninth, first inversion", name);
        Assert.Equal("C", root);

        // One pitch, or a unison, has no reading.
        Assert.Equal((string.Empty, string.Empty), CursorChordWindow.ReadingOfTheNotesAlone(new[] { 64, 64 }, key: null));
    }

    [Fact]
    public void WhereANoteIsSetAside_BothReadingsStandSideBySide_AndNowhereElse()
    {
        var comp = PassingToneUnderAChurchMode();
        Assert.True(CursorChordWindow.ShowsBothReadings);   // as shipped

        TestApplication.RunOnApplicationThread(() =>
        {
            var window = new CursorChordWindow { Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false };
            window.Show();
            try
            {
                string Text(string name) => ((TextBlock)window.FindName(name)).Text;
                var grid = (FrameworkElement)window.FindName("BothReadingsGrid");

                // Beat 4: the D5 is a passing tone. In context E4, E4, C5; alone E4, E4, C5, D5.
                window.ShowChordAt(comp, 3 * Q);
                Assert.Equal(Visibility.Visible, grid.Visibility);
                Assert.Equal("D5 passing tone", Text("ContextText"));
                Assert.Equal("Minor Sixth", Text("ChordNameText"));
                Assert.Equal("Minor Sixth", Text("InContextNameText"));
                Assert.Equal("Root C", Text("InContextRootText"));
                Assert.Equal("Major ninth, first inversion", Text("NotesAloneNameText"));
                Assert.Equal("Root C", Text("NotesAloneRootText"));

                // Beat 3: nothing is set aside, the two readings are one reading: no second column.
                window.ShowChordAt(comp, 2 * Q);
                Assert.Equal(Visibility.Collapsed, grid.Visibility);
                Assert.Equal(string.Empty, Text("NotesAloneNameText"));

                // The switch off: the reading in context only, as before the amendment.
                CursorChordWindow.ShowsBothReadings = false;
                try
                {
                    window.ShowChordAt(comp, 3 * Q);
                    Assert.Equal(Visibility.Collapsed, grid.Visibility);
                    Assert.Equal("Minor Sixth", Text("ChordNameText"));
                }
                finally { CursorChordWindow.ShowsBothReadings = true; }
            }
            finally { window.Close(); }
        });
    }
}
