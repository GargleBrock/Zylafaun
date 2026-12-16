using System.Collections.Generic;
using System.Linq;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C99 (2026-11-01): the §4 dissonance grammar grades Jeppesen's consonant fourth
/// — a fourth over the lowest voice struck on a weak minim, held dissonant across the
/// strong one and resolving down by step — a held suspension from the strong minim, and
/// the struck tone that meets that suspension on the strong minim is its agent even when
/// it stands a fourth below an upper voice struck with it. The constructed bar is the
/// final cadence of Credo_56_d, the found case: bass D held, the alto F–G–F♯, the tenor
/// D then A, the cantus D restruck with the tenor's A.
/// </summary>
public class ConsonantFourthGrammarTests
{
    const long M = NoteValue.Minim;

    static VoicePart Voice(string name, int rank, params (int Pitch, long On, long Off)[] notes) => new()
    {
        Name = name, Channel = rank, Rank = rank,
        Notes = notes.Select(n => new CorpusNote(rank, n.Pitch, n.On, n.Off)).ToList(),
    };

    /// <summary>One 4/2 bar as the corpus is barred, or the same notes as two 2/2 bars, as
    /// the Harmonic Flow window reads the app's semibreve bar.</summary>
    static Movement CredoCadence(int num, int den) => new()
    {
        RelPath = "test", Mass = "", Name = "test", Division = (int)NoteValue.Tpq,
        Voices = new List<VoicePart>
        {
            Voice("Cantus", 0, (74, 0, 2 * M), (74, 2 * M, 4 * M)),
            Voice("Alto",   1, (65, 0, M), (67, M, 3 * M), (66, 3 * M, 4 * M)),
            Voice("Tenor",  2, (62, 0, 2 * M), (57, 2 * M, 4 * M)),
            Voice("Bass",   3, (50, 0, 4 * M)),
        },
        TimeSigs = new List<TimeSigEvent> { new(0, num, den) },
        LastOffTick = 4 * M, FinalPc = 2,
    };

    [Theory]
    [InlineData(4, 2)]
    [InlineData(2, 2)]
    public void TheAltosFourth_IsASuspensionFromTheStrongMinim(int num, int den)
    {
        var events = DissonanceAnalyzer.Analyze(CredoCadence(num, den));

        var g = Assert.Single(events, e => e.VoiceIndex == 1 && e.NoteIndex == 1);
        Assert.Equal("suspension", g.Kind);
        Assert.True(g.ConsonantFourth);
        Assert.False(g.Struck);
        Assert.Equal(2 * M, g.Tick);
        Assert.Equal(M, g.DurTicks);
        Assert.Equal("strong-quarter", g.BeatClass);
    }

    [Fact]
    public void TheTenorsA_IsTheSuspensionsAgent_TheFourthBelowTheCantusIsConsonant()
    {
        var events = DissonanceAnalyzer.Analyze(CredoCadence(4, 2));

        var a = Assert.Single(events, e => e.VoiceIndex == 2 && e.NoteIndex == 1);
        Assert.Equal("agent-of-suspension", a.Kind);
        Assert.DoesNotContain(events, e => e.VoiceIndex == 0);
    }

    /// <summary>The same G entered on the STRONG minim is not the figure: struck dissonant
    /// where the bar is strong, it keeps its struck grading.</summary>
    [Fact]
    public void AFourthStruckOnTheStrongMinim_IsNotTheFigure()
    {
        var mov = CredoCadence(4, 2);
        mov.Voices[1].Notes = new List<CorpusNote>
        {
            new(1, 65, 0, 2 * M), new(1, 67, 2 * M, 3 * M), new(1, 66, 3 * M, 4 * M),
        };

        var events = DissonanceAnalyzer.Analyze(mov);

        var g = Assert.Single(events, e => e.VoiceIndex == 1 && e.NoteIndex == 1);
        Assert.False(g.ConsonantFourth);
        Assert.True(g.Struck);
    }
}
