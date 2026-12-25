using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;

namespace Zylafaun.Tests;

/// <summary>Ruling C204 third amendment (2026-12-24): sections sung at half the note values. Which
/// part of a section is halved, and how the piece's times are mapped.</summary>
public class HalvedSectionsTests
{
    private static readonly long Bar = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly long Minim = Bar / 2, Crotchet = Bar / 4;
    private static readonly int[] Plain = { 0, 2, 4, 5, 7, 9, 11 };

    /// <summary>Two voices in minims over the given measures, on C and E.</summary>
    private static List<IReadOnlyList<VoiceEvent>> Minims(int measures)
    {
        var a = new List<VoiceEvent>(); var b = new List<VoiceEvent>();
        for (long at = 0; at < measures * Bar; at += Minim) { a.Add(new VoiceEvent(at, Minim, 64)); b.Add(new VoiceEvent(at, Minim, 60)); }
        return new List<IReadOnlyList<VoiceEvent>> { a, b };
    }

    private static List<(long Start, long End)> Chosen(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices,
        IReadOnlyList<(long Start, long End)> sections, int measures, double share = 1)
        => HalvedSections.Choose(voices, sections, Plain, share, 5, Bar, measures * Bar);

    [Fact]
    public void ASectionOfAnEvenNumberOfMeasures_IsHalvedWhole_AndOfAnOddNumberButItsLastMeasure()
    {
        var voices = Minims(40);
        Assert.Equal(new[] { (0L, 6 * Bar) }, Chosen(voices, new[] { (0L, 6 * Bar) }, 40));
        Assert.Equal(new[] { (0L, 6 * Bar) }, Chosen(voices, new[] { (0L, 7 * Bar) }, 40));
        // Under four measures: none.
        Assert.Empty(Chosen(voices, new[] { (0L, 3 * Bar) }, 40));
        // At share 0: none.
        Assert.Empty(Chosen(voices, new[] { (0L, 6 * Bar) }, 40, share: 0));
    }

    [Fact]
    public void TheCloseOfThePieceStaysSlow()
    {
        var voices = Minims(40);
        // The last fourteen measures: a section that ends at measure 30 has only measures 1 to 26 before them.
        Assert.Equal(new[] { (20 * Bar, 26 * Bar) }, Chosen(voices, new[] { (20 * Bar, 30 * Bar) }, 40));
        Assert.Empty(Chosen(voices, new[] { (30 * Bar, 40 * Bar) }, 40));
    }

    [Fact]
    public void AFullStopStaysSlow_TheNotesHeldIntoTheRestOfAllVoices()
    {
        // Six measures of minims, a triad held two measures, a measure of rest, then minims again.
        var voices = Minims(6).Select(v => v.ToList()).ToList();
        voices[0].Add(new VoiceEvent(6 * Bar, 2 * Bar, 64)); voices[1].Add(new VoiceEvent(6 * Bar, 2 * Bar, 60));
        for (long at = 9 * Bar; at < 40 * Bar; at += Minim) { voices[0].Add(new VoiceEvent(at, Minim, 64)); voices[1].Add(new VoiceEvent(at, Minim, 60)); }
        var lines = voices.Select(v => (IReadOnlyList<VoiceEvent>)v).ToList();
        Assert.Equal(new[] { (0L, 6 * Bar) }, Chosen(lines, new[] { (0L, 9 * Bar) }, 40));
    }

    [Fact]
    public void AChromaticTurnStaysSlow_ALongNoteOutsideTheMode()
    {
        var voices = Minims(4).Select(v => v.ToList()).ToList();
        voices[0].Add(new VoiceEvent(4 * Bar, Bar, 61)); voices[1].Add(new VoiceEvent(4 * Bar, Bar, 57));   // C sharp over A
        for (long at = 5 * Bar; at < 40 * Bar; at += Minim) { voices[0].Add(new VoiceEvent(at, Minim, 64)); voices[1].Add(new VoiceEvent(at, Minim, 60)); }
        var lines = voices.Select(v => (IReadOnlyList<VoiceEvent>)v).ToList();
        Assert.Equal(new[] { (0L, 4 * Bar) }, Chosen(lines, new[] { (0L, 8 * Bar) }, 40));
    }

    [Fact]
    public void TimesAreMapped_ThePartInAHalvedSectionCountedHalf()
    {
        var halved = new[] { (4 * Bar, 8 * Bar), (10 * Bar, 14 * Bar) };
        Assert.Equal(3 * Bar, HalvedSections.Mapped(3 * Bar, halved));
        Assert.Equal(4 * Bar, HalvedSections.Mapped(4 * Bar, halved));
        Assert.Equal(5 * Bar, HalvedSections.Mapped(6 * Bar, halved));
        Assert.Equal(6 * Bar, HalvedSections.Mapped(8 * Bar, halved));
        Assert.Equal(8 * Bar, HalvedSections.Mapped(10 * Bar, halved));
        Assert.Equal(10 * Bar, HalvedSections.Mapped(14 * Bar, halved));
        Assert.Equal(16 * Bar, HalvedSections.Mapped(20 * Bar, halved));
    }

    [Fact]
    public void ALineIsMapped_ACrotchetInsideBecomesAQuaver_AndANoteAcrossTheStartKeepsItsPartBefore()
    {
        var halved = new[] { (4 * Bar, 8 * Bar) };
        var line = new[]
        {
            new VoiceEvent(3 * Bar, Bar, 60),                    // before: as it was
            new VoiceEvent(4 * Bar, Crotchet, 62),               // inside: a quaver
            new VoiceEvent(4 * Bar + Crotchet, 3 * Crotchet, 64),
            new VoiceEvent(7 * Bar + Minim, Bar, 65),            // a minim inside, a minim after
            new VoiceEvent(8 * Bar + Minim, Minim, 67),          // after: as long as it was, two measures earlier
        };
        var mapped = HalvedSections.Mapped(line, halved).Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)).ToList();
        Assert.Equal(new[]
        {
            (3 * Bar, Bar, 60),
            (4 * Bar, Crotchet / 2, 62),
            (4 * Bar + Crotchet / 2, 3 * Crotchet / 2, 64),
            (5 * Bar + 3 * Crotchet, Crotchet + Minim, 65),
            (6 * Bar + Minim, Minim, 67),
        }, mapped);
    }
}
