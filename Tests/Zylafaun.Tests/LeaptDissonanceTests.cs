using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>Ruling C204 twenty-eighth amendment (2026-12-31): VOICES THAT LEAP INTO A DISSONANCE, OR ENTER ON ONE AFTER A REST, at his
/// "yes, let voices leap into dissonances as often as Gesualdo does".</summary>
public class LeaptDissonanceTests
{
    private readonly ITestOutputHelper _output;
    public LeaptDissonanceTests(ITestOutputHelper output) => _output = output;

    private const long Semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE, Crotchet = Semibreve / 4;
    private static readonly int[] White = { 0, 2, 4, 5, 7, 9, 11 };

    /// <summary>Four voices in the C major scale, a chord a minim, 64 measures; each voice in turn rests for a minim every eighth measure.</summary>
    private static List<IReadOnlyList<VoiceEvent>> Piece(Func<int, long, NoteRoleRecord>? role = null)
    {
        int[][] chords = { new[] { 72, 67, 64, 48 }, new[] { 72, 69, 65, 53 }, new[] { 71, 67, 62, 55 }, new[] { 72, 69, 64, 57 }, new[] { 74, 69, 65, 50 }, new[] { 71, 67, 62, 55 }, new[] { 72, 67, 64, 52 }, new[] { 72, 65, 60, 53 } };
        var voices = Enumerable.Range(0, 4).Select(_ => new List<VoiceEvent>()).ToArray();
        for (int k = 0; k < 128; k++)
            for (int v = 0; v < 4; v++)
            {
                long at = k * 2 * Crotchet;
                if (k % 16 == 4 * v + 3) continue;
                voices[v].Add(new VoiceEvent(at, 2 * Crotchet, chords[(k * 5 + k / 8) % 8][v], role?.Invoke(v, at) ?? default));
            }
        return voices.Select(v => (IReadOnlyList<VoiceEvent>)v).ToList();
    }

    private static LeaptDissonanceShares Shares(double leaps, double afterRest, IReadOnlyDictionary<string, double>? by = null)
        => new(leaps, afterRest, by ?? LeaptDissonances.GesualdosLeaps, LeaptDissonances.GesualdosWaysOut, LeaptDissonances.GesualdosLengths, LeaptDissonances.GesualdosChords);

    private static (List<IReadOnlyList<VoiceEvent>> Voices, List<LeaptDissonance> Written) Write(IReadOnlyList<IReadOnlyList<VoiceEvent>> piece, LeaptDissonanceShares shares, long seed = 1,
        IReadOnlyList<WrittenRun>? runs = null, IReadOnlyList<(long, long)>? closed = null)
        => LeaptDissonanceWriting.Write(piece, Array.Empty<IReadOnlyList<VoiceEvent>>(), White, shares, seed, Semibreve, Array.Empty<SoundingPart>(), runs ?? Array.Empty<WrittenRun>(), closed ?? Array.Empty<(long, long)>());

    private static int Sounding(IReadOnlyList<VoiceEvent> line, long at)
        => line.Where(e => e.StartChronons <= at && e.StartChronons + e.LengthChronons > at).Select(e => e.Pitch).DefaultIfEmpty(-1).First();

    [Fact]
    public void TheyComeAsOftenAsAsked_AndEveryOtherNoteStaysInItsPlace()
    {
        var piece = Piece();
        double notes = piece.Sum(v => v.Count);
        var before = LeaptDissonanceWriting.Count(piece);
        var (made, written) = Write(piece, Shares(3, 1.5));
        var after = LeaptDissonanceWriting.Count(made);
        _output.WriteLine($"{notes} notes; by a leap {before.Leaps}, then {after.Leaps}; after a rest {before.AfterRest}, then {after.AfterRest}; {written.Count} written");
        Assert.InRange(after.Leaps, 0.03 * notes - 1, 0.03 * notes + 2);
        Assert.InRange(after.AfterRest, 0.015 * notes - 1, 0.015 * notes + 2);
        for (int v = 0; v < 4; v++)
            foreach (long at in made[v].SelectMany(e => new[] { e.StartChronons, e.StartChronons + e.LengthChronons - 1 }))
            {
                bool changed = written.Any(w => w.Voice == v && at >= w.Start - 2 * Crotchet && at < w.Start + w.Length);
                if (!changed) Assert.Equal(Sounding(piece[v], at), Sounding(made[v], at));
            }
        // Each stands in the piece under its own name in the record.
        Assert.All(written, w => Assert.Equal(DissonanceRole.LeaptOrAfterRest,
            CounterpointNoteRole.Read(made[w.Voice].Single(e => e.StartChronons == w.Start && e.Pitch == w.Pitch && e.LengthChronons == w.Length).Role)!.Value.Dissonance));
        Assert.Equal("dissonance entered by a leap or after a rest", DissonanceRoleMap.DisplayName(DissonanceRole.LeaptOrAfterRest));
        // The same seed, the same notes.
        Assert.Equal(written, Write(piece, Shares(3, 1.5)).Written);
    }

    [Fact]
    public void EachIsReachedByALeapOrAfterARest_ClashesWhereItIsStruck_AndMakesNoParallels()
    {
        foreach (long seed in new long[] { 1, 2, 3, 4 })
        {
            var (made, written) = Write(Piece(), Shares(3, 1.5), seed);
            Assert.Contains(written, w => w.AfterRest);
            foreach (var w in written)
            {
                int left = Sounding(made[w.Voice], w.Start - 1);
                if (w.AfterRest) Assert.Equal(-1, left); else Assert.True(left >= 0 && Math.Abs(left - w.Pitch) > 2);
                var others = Enumerable.Range(0, 4).Where(o => o != w.Voice).Select(o => Sounding(made[o], w.Start)).Where(p => p >= 0).ToList();
                int lowest = others.Append(w.Pitch).Min();
                Assert.Contains(others, p => Math.Abs(p - w.Pitch) % 12 is 1 or 2 or 10 or 11 || p == lowest && (w.Pitch - p) % 12 is 5 or 6);
                foreach (long at in new[] { w.Start, w.Start + w.Length })
                    foreach (int o in Enumerable.Range(0, 4).Where(o => o != w.Voice))
                    {
                        int a = Sounding(made[w.Voice], at - 1), b = Sounding(made[w.Voice], at), c = Sounding(made[o], at - 1), d = Sounding(made[o], at);
                        if (a < 0 || b < 0 || c < 0 || d < 0 || a == b || c == d || Math.Sign(b - a) != Math.Sign(d - c)) continue;
                        Assert.False(Math.Abs(a - c) % 12 == Math.Abs(b - d) % 12 && Math.Abs(b - d) % 12 is 0 or 7, $"seed {seed}, voice {w.Voice + 1} at {at / Crotchet}");
                    }
            }
        }
    }

    [Fact]
    public void AtZeroNothingIsWritten_AndALeapAtWeightZeroIsNotMade()
    {
        var piece = Piece();
        var (same, none) = Write(piece, Shares(0, 0));
        Assert.Empty(none);
        for (int v = 0; v < 4; v++) Assert.Equal(piece[v], same[v]);

        var thirdsDown = LeaptDissonances.Leaps.ToDictionary(l => l, l => l == "Down a third" ? 1.0 : 0.0);
        var (made, written) = Write(piece, Shares(4, 0, thirdsDown));
        Assert.NotEmpty(written);
        Assert.All(written, w => Assert.InRange(Sounding(made[w.Voice], w.Start - 1) - w.Pitch, 3, 4));
        Assert.Empty(Write(piece, Shares(4, 0, LeaptDissonances.None(LeaptDissonances.Leaps))).Written);
    }

    [Fact]
    public void ACadenceASuspensionAnEntryARunAndAFullStop_StayAsTheyWereComposed()
    {
        // Measures 1 to 16 belong to cadences, 17 to 24 to an entry, 25 to 32 hold suspensions, 33 to 40 are a run of every voice, 41 to 48 a full stop.
        long M(int measure) => (measure - 1) * Semibreve;
        NoteRoleRecord Role(int v, long at) => at < M(17) ? CounterpointNoteRole.Make(cadence: Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceRole.Cantizans)
            : at < M(25) ? CounterpointNoteRole.Make(entry: new ImitationEntryTag(1, 0, 4, 0, ImitationEntryState.Realized, true, false, default))
            : at < M(33) ? CounterpointNoteRole.Make(DissonanceRole.Suspension43) : default;
        var piece = Piece(Role);
        var runs = Enumerable.Range(0, 4).Select(v => new WrittenRun(v, M(33), M(41), new RunShape("held", Array.Empty<int>(), Array.Empty<int>()), v)).ToList();
        var (made, written) = Write(piece, Shares(8, 4), runs: runs, closed: new[] { (M(41), M(49)) });
        Assert.NotEmpty(written);
        Assert.All(written, w => Assert.True(w.Start >= M(49), $"measure {w.Start / Semibreve + 1}"));
        for (int v = 0; v < 4; v++)
            Assert.Equal(piece[v].Where(e => e.StartChronons < M(48)), made[v].Where(e => e.StartChronons < M(48)));
        // The last chord too.
        IEnumerable<VoiceEvent> Last(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices) => voices.SelectMany(v => v).Where(e => e.StartChronons + e.LengthChronons == 64 * Semibreve);
        Assert.Equal(3, Last(piece).Count());   // the fourth voice rests there
        Assert.Equal(Last(piece), Last(made));
    }

    /// <summary>C204 thirty-third amendment (2027-01-01), on his "117, measure 10, first beat, anonymous non-triadic chord it's very wrong": F, A flat, A.</summary>
    [Fact]
    public void AgainstAnAlteredNote_TheOtherFormOfItsDegreeIsNeverSung()
    {
        // F minor, F major, F minor, C major: the A flat was taken for a G sharp, and the top voice sang A against it.
        int[][] chords = { new[] { 72, 68, 60, 53 }, new[] { 81, 65, 60, 53 }, new[] { 77, 68, 60, 53 }, new[] { 79, 67, 60, 48 } };
        var voices = Enumerable.Range(0, 4).Select(_ => new List<VoiceEvent>()).ToArray();
        for (int k = 0; k < 256; k++) for (int v = 0; v < 4; v++) if (k % 16 != 4 * v + 3) voices[v].Add(new VoiceEvent(k * 2 * Crotchet, 2 * Crotchet, chords[k % 4][v], default));
        int found = 0;
        foreach (long seed in new long[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            var (made, written) = Write(voices, Shares(5, 3), seed);
            found += written.Count;
            foreach (var w in written)
                Assert.DoesNotContain(Enumerable.Range(0, 4).Where(o => o != w.Voice), o => Sounding(made[o], w.Start) is >= 0 and var other && other % 12 == 8 && w.Pitch % 12 == 9);
        }
        Assert.True(found > 20, $"{found} written");
    }

    [Theory]
    [InlineData(8, new[] { 5, 0 }, false, 9)]      // A flat of F, A flat, C: a form of A
    [InlineData(8, new[] { 5, 9 }, false, 9)]      // with F and A, without a fifth
    [InlineData(8, new[] { 4, 11 }, false, 7)]     // G sharp of E, G sharp, B: a form of G
    [InlineData(8, new int[0], false, 7)]
    [InlineData(3, new[] { 0, 7 }, false, 4)]      // E flat of C, E flat, G
    [InlineData(3, new[] { 11, 6 }, false, 2)]     // D sharp of B, D sharp, F sharp
    [InlineData(3, new[] { 11 }, false, 2)]
    [InlineData(3, new int[0], true, 2)]           // rising to E
    [InlineData(10, new[] { 2, 7 }, false, 11)]    // B flat of G, B flat, D
    [InlineData(10, new[] { 6, 1 }, false, 9)]     // A sharp of F sharp, A sharp, C sharp
    [InlineData(1, new[] { 9, 4 }, false, 0)]      // C sharp of A, C sharp, E
    [InlineData(1, new[] { 10, 5 }, false, 2)]     // D flat of B flat, D flat, F
    public void AnAlteredNoteIsAFormOfTheDegreeItsChordNamesItFrom(int altered, int[] others, bool rises, int degree)
        => Assert.Equal(degree, AlteredNoteForms.Unaltered(altered, others.Aggregate(1 << altered, (held, o) => held | 1 << o), rises, 0));

    [Fact]
    public void OnlyGesualdosStyleHasThem()
    {
        foreach (string mode in new[] { "Dorian", "Aeolian" })
        {
            Assert.False(ByLengthPitchTogetherWriting.LeaptDissonancesOf(ByLengthPitchTogetherWritingSettings.ShippedFor(mode, StyleLibrary.Palestrina)).Any);
            Assert.False(ByLengthPitchTogetherWriting.LeaptDissonancesOf(ByLengthPitchTogetherWritingSettings.ShippedFor(mode, StyleLibrary.Lassus)).Any);
            var his = ByLengthPitchTogetherWriting.LeaptDissonancesOf(ByLengthPitchTogetherWritingSettings.ShippedFor(mode, StyleLibrary.Gesualdo));
            Assert.Equal((0.77, 0.34), (his.LeapsPer100Notes, his.AfterRestPer100Notes));
        }
    }
}
