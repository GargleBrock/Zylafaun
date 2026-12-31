using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C204 twentieth amendment (2026-12-29), his "shall I go on to the quick notes, so that those figures also come back
/// as often as in Gesualdo? Yes, but give us parameters to control the frequency and character of those figures": the points of
/// imitation on a quick figure, written into a plain piece of four voices; and that each of the ten values does what it says. How
/// often the figures come back in whole pieces is measured, not tested.
/// </summary>
public class QuickFigureWritingTests
{
    private readonly ITestOutputHelper _output;
    public QuickFigureWritingTests(ITestOutputHelper output) => _output = output;

    private static readonly long Crotchet = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE) / 4;
    private static readonly int[] WhiteKeys = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly long[] Seeds = { 1, 2, 3, 4, 5, 6 };

    // Sixteen chords of a minim, sung over and over.
    private static readonly int[][] Chords =
    {
        new[] { 72, 67, 64, 48 }, new[] { 71, 67, 62, 55 }, new[] { 72, 67, 64, 60 }, new[] { 74, 69, 65, 50 },
        new[] { 72, 69, 65, 53 }, new[] { 72, 67, 64, 48 }, new[] { 74, 67, 59, 55 }, new[] { 76, 67, 60, 48 },
        new[] { 76, 72, 67, 60 }, new[] { 74, 71, 67, 55 }, new[] { 77, 69, 65, 50 }, new[] { 79, 71, 62, 55 },
        new[] { 79, 72, 64, 48 }, new[] { 77, 69, 60, 53 }, new[] { 76, 67, 60, 48 }, new[] { 74, 67, 59, 55 },
    };
    private const int Minims = 48;

    private static List<IReadOnlyList<VoiceEvent>> Piece(Func<int, int, NoteRoleRecord>? role = null) => Enumerable.Range(0, 4)
        .Select(v => (IReadOnlyList<VoiceEvent>)Enumerable.Range(0, Minims).Select(i => new VoiceEvent(i * 2 * Crotchet, 2 * Crotchet, Chords[i % Chords.Length][v],
            role?.Invoke(v, i) ?? CounterpointNoteRole.Make())).ToList()).ToList();

    private static QuickFigureShares Shares => ByLengthPitchTogetherWriting.QuickFiguresOf(
        ByLengthPitchTogetherWritingSettings.ShippedFor(ByLengthPitchTogetherWritingSettings.FittedModes[0], StyleLibrary.Gesualdo));

    private static (List<IReadOnlyList<VoiceEvent>> Voices, List<WrittenRun> Statements) Write(QuickFigureShares shares, long seed, List<IReadOnlyList<VoiceEvent>>? piece = null)
        => QuickFigureWriting.Write(piece ?? Piece(), Array.Empty<IReadOnlyList<VoiceEvent>>(), WhiteKeys, shares, seed,
            new[] { new QuickStretch(0, Minims * 2 * Crotchet, Crotchet / 2) }, 2 * Minims);

    /// <summary>The piece of every seed, written side by side.</summary>
    private static (long Seed, List<IReadOnlyList<VoiceEvent>> Voices, List<WrittenRun> Statements)[] WriteAll(QuickFigureShares shares)
        => SideBySide.Compose(Seeds, seed => { var (voices, stated) = Write(shares, seed); return (seed, voices, stated); });

    private static VoiceEvent? At(IReadOnlyList<VoiceEvent> line, long at)
        => line.Where(e => e.StartChronons <= at && at < e.StartChronons + e.LengthChronons).Select(e => (VoiceEvent?)e).FirstOrDefault();

    private static int Degree(int pitch) => 7 * (pitch / 12) + Array.IndexOf(WhiteKeys, pitch % 12);

    [Fact]
    public void EveryStatementStandsInItsVoice_NoteForNote()
    {
        int statements = 0;
        foreach (var (seed, voices, stated) in WriteAll(Shares))
        {
            foreach (var s in stated) StandsNoteForNote(voices, s, seed);
            statements += stated.Count;
            Assert.All(stated.GroupBy(s => s.Passing), p => Assert.True(p.Select(s => s.Voice).Distinct().Count() > 1));
        }
        _output.WriteLine($"{statements} statements in {Seeds.Length} pieces");
        Assert.True(statements > 10 * Seeds.Length);
    }

    private static void StandsNoteForNote(List<IReadOnlyList<VoiceEvent>> voices, WrittenRun s, long seed)
    {
        var line = voices[s.Voice]; int i = line.ToList().FindIndex(e => e.StartChronons == s.Start);
        Assert.True(i >= 0, $"seed {seed}: no note where a statement begins");
        long at = s.Start;
        for (int k = 0; k <= s.Shape.Lengths.Length; k++)
        {
            Assert.Equal(at, line[i + k].StartChronons);
            if (k < s.Shape.Lengths.Length) { Assert.Equal(s.Shape.Lengths[k] * Crotchet / 4, line[i + k].LengthChronons); at += line[i + k].LengthChronons; }
            if (k < s.Shape.Moves.Length) Assert.Equal(s.Shape.Moves[k], Degree(line[i + k + 1].Pitch) - Degree(line[i + k].Pitch));
        }
        Assert.Equal(s.End, at);
        Assert.Equal(0, at % Crotchet);   // the figure's last note stands on a crotchet's place
        Assert.True(line[i + s.Shape.Lengths.Length].LengthChronons >= Crotchet);
    }

    /// <summary>Ruling C204 twenty-fourth amendment (2026-12-30): a suspension that stays keeps the note it is dissonant with. In every
    /// eighth chord the second voice's note is a cadence's suspension, a fourth from the first voice's note or from the third's. No
    /// statement is planned over the note kept with it: until then the second half of such a statement was left out.</summary>
    [Fact]
    public void BesideASuspensionThatStays_EveryStatementIsSungWhole_AndTheNoteItIsDissonantWithStays()
    {
        var held = CounterpointNoteRole.Make(DissonanceRole.Suspension43, CadenceRole.Cantizans);
        int statements = 0;
        var piece = Piece((v, i) => v == 1 && i % 8 == 0 ? held : CounterpointNoteRole.Make());
        foreach (var (seed, (voices, stated)) in SideBySide.Compose(Enumerable.Range(1, 24), seed => (seed, Write(Shares, seed, piece))))
        {
            foreach (var s in stated) StandsNoteForNote(voices, s, seed);
            for (int i = 0; i < Minims; i += 8)
            {
                int beside = i % 16 == 0 ? 0 : 2;
                Assert.Equal(5, Math.Abs(piece[1][i].Pitch - piece[beside][i].Pitch));
                Assert.Equal(piece[beside][i].Pitch, At(voices[beside], piece[beside][i].StartChronons)?.Pitch);
            }
            statements += stated.Count;
        }
        Assert.True(statements > 5 * 24);
    }

    [Fact]
    public void TheCounterpointHolds_AndNoVoiceLeavesItsRange()
    {
        var composed = Piece();
        foreach (var (seed, voices, stated) in WriteAll(Shares))
        {
            Assert.NotEmpty(stated);
            for (int v = 0; v < 4; v++)
            {
                Assert.InRange(voices[v].Min(e => e.Pitch), composed[v].Min(e => e.Pitch), 127);
                Assert.InRange(voices[v].Max(e => e.Pitch), 0, composed[v].Max(e => e.Pitch));
                for (int i = 1; i < voices[v].Count; i++)
                    Assert.True(voices[v][i].StartChronons >= voices[v][i - 1].StartChronons + voices[v][i - 1].LengthChronons);
                Assert.All(voices[v], e => Assert.True(e.LengthChronons >= Crotchet / 4 && WhiteKeys.Contains(e.Pitch % 12)));
            }
            var places = voices.SelectMany(l => l).Select(e => e.StartChronons).Distinct().OrderBy(t => t).ToList();
            foreach (long at in places)
                for (int a = 0; a < 4; a++)
                    for (int b = a + 1; b < 4; b++)
                    {
                        if (At(voices[a], at) is not { } one || At(voices[b], at) is not { } other) continue;
                        bool struckOne = one.StartChronons == at, struckOther = other.StartChronons == at;
                        if (!struckOne && !struckOther) continue;
                        Assert.True(one.Pitch >= other.Pitch, $"seed {seed}: voices {a} and {b} cross");
                        if ((one.Pitch - other.Pitch) % 12 is 1 or 2 or 6 or 10 or 11)
                            Assert.True(at % Crotchet != 0 && struckOne != struckOther, $"seed {seed}: {one.Pitch} against {other.Pitch} at crotchet {(double)at / Crotchet}");
                        if (at == 0 || At(voices[a], at - 1) is not { } oneBefore || At(voices[b], at - 1) is not { } otherBefore) continue;
                        int was = oneBefore.Pitch - otherBefore.Pitch, now = one.Pitch - other.Pitch, up = Math.Sign(one.Pitch - oneBefore.Pitch);
                        Assert.False(now % 12 is 0 or 7 && was % 12 == now % 12 && up != 0 && up == Math.Sign(other.Pitch - otherBefore.Pitch),
                            $"seed {seed}: fifths or octaves in one direction at crotchet {(double)at / Crotchet}");
                    }
        }
    }

    /// <summary>Every fourth chord a cadence, and in the third voice an imitation's entry in every chord after one: those notes stay; one
    /// may be held on for a quaver, up to a statement that begins off the crotchet's place.</summary>
    [Fact]
    public void TheNotesOfACadenceAndOfAnEntryStay()
    {
        var entry = CounterpointNoteRole.Make(entry: new ImitationEntryTag(1, 0, 2, 4, ImitationEntryState.Realized, true, false, default));
        var cadence = CounterpointNoteRole.Make(cadence: CadenceRole.Cantizans);
        bool Cadence(int i) => i % 16 == 15; bool Entry(int v, int i) => v == 2 && i % 16 is 0 or 1;
        int statements = 0;
        var piece = Piece((v, i) => Cadence(i) ? cadence : Entry(v, i) ? entry : CounterpointNoteRole.Make());
        foreach (var (seed, (voices, stated)) in SideBySide.Compose(Seeds, seed => (seed, Write(Shares, seed, piece))))
        {
            statements += stated.Count;
            for (int v = 0; v < 4; v++)
                foreach (var (e, i) in piece[v].Select((e, i) => (e, i)).Where(p => Cadence(p.i) || Entry(v, p.i)))
                    Assert.True(voices[v].Any(n => n.StartChronons == e.StartChronons && n.LengthChronons >= e.LengthChronons && n.LengthChronons < e.LengthChronons + Crotchet && n.Pitch == e.Pitch),
                        $"seed {seed}, voice {v}, chord {i}, pitch {e.Pitch}: " + string.Join(", ", voices[v].Where(n => Math.Abs(n.StartChronons - e.StartChronons) <= 4 * Crotchet)
                            .Select(n => $"{n.Pitch} at {(double)(n.StartChronons - e.StartChronons) / Crotchet} for {(double)n.LengthChronons / Crotchet}")));
        }
        Assert.True(statements > 5 * Seeds.Length);
    }

    [Fact]
    public void WithNoPoints_EveryNoteStays_AndTheSameSeedGivesTheSameNotes()
    {
        var piece = Piece();
        var (voices, stated) = Write(Shares with { PointsPer100Crotchets = 0 }, 1, piece);
        Assert.Empty(stated);
        Assert.Equal(piece.SelectMany(l => l), voices.SelectMany(l => l));
        Assert.Equal(Write(Shares, 3).Voices.SelectMany(l => l), Write(Shares, 3).Voices.SelectMany(l => l));
    }

    // ---- HOW OFTEN -------------------------------------------------------------------------------------------------------

    [Fact]
    public void ALargerNumberOfPoints_GivesMoreOfThem()
    {
        int Points(double asked) => WriteAll(Shares with { PointsPer100Crotchets = asked }).Sum(p => p.Statements.Select(s => s.Passing).Distinct().Count());
        int one = Points(1), three = Points(3), six = Points(6);
        _output.WriteLine($"points in {Seeds.Length} pieces: {one} at 1, {three} at 3, {six} at 6");
        Assert.InRange(one, Seeds.Length, 2 * Seeds.Length);   // 96 crotchets a piece
        Assert.True(three > 1.5 * one && six > 1.3 * three);
    }

    [Fact]
    public void AFigureIsSungAsManyTimes_AsSoon_AndAsFarAway_AsTheWeightsSay()
    {
        var alone = Shares with { PointsPer100Crotchets = 3, TogetherShare = 0, AfterRestShare = 0 };
        List<List<WrittenRun>> Points(QuickFigureShares shares) => WriteAll(shares).SelectMany(w => w.Statements.GroupBy(s => s.Passing).Select(p => p.ToList())).ToList();
        var twice = Points(alone with { StatementCountWeights = new double[] { 1, 0, 0, 0, 0, 0, 0 } });
        Assert.True(twice.Count > 10);
        Assert.All(twice, p => Assert.Equal(2, p.Count));
        var often = Points(alone with { StatementCountWeights = new double[] { 0, 0, 0, 1, 0, 0, 0 } });
        _output.WriteLine($"five asked for: {often.Average(p => (double)p.Count):0.0} times on average");
        Assert.True(often.Average(p => (double)p.Count) > 2.8 && often.All(p => p.Count <= 5));
        foreach (int delay in new[] { 2, 4 })
        {
            var apart = Points(alone with { DelayWeights = Enumerable.Range(1, 8).Select(d => d == delay ? 1.0 : 0).ToArray() });
            Assert.True(apart.Count > 5);
            Assert.All(apart.SelectMany(p => p.Zip(p.Skip(1))), p => Assert.Equal(delay * Crotchet, p.Second.Start - p.First.Start));
        }
    }

    [Fact]
    public void AFigureStandsFromTheOneBeforeIt_AtTheIntervalsThatHaveAWeight()
    {
        foreach (var (kind, steps) in new[] { (QuickFigures.Intervals[0], new[] { 0 }), (QuickFigures.Intervals[1], new[] { 3, 4 }), (QuickFigures.Intervals[2], new[] { 2, 5 }) })
        {
            var shares = Shares with
            {
                PointsPer100Crotchets = 4, TogetherShare = 0, IntervalWeights = QuickFigures.Intervals.ToDictionary(k => k, k => k == kind ? 1.0 : 0),
            };
            int pairs = 0;
            foreach (var (_, voices, stated) in WriteAll(shares))
            {
                foreach (var point in stated.GroupBy(s => s.Passing).Select(p => p.ToList()))
                    foreach (var (one, other) in point.Zip(point.Skip(1)))
                    {
                        int apart = Math.Abs(Degree(At(voices[one.Voice], one.Start)!.Value.Pitch) - Degree(At(voices[other.Voice], other.Start)!.Value.Pitch)) % 7;
                        Assert.Contains(apart, steps); pairs++;
                    }
            }
            _output.WriteLine($"{kind}: {pairs} pairs");
            Assert.True(pairs > 5);
        }
    }

    [Fact]
    public void ASecondVoiceSingsAlong_AndAVoiceRestsBefore_WhereTheSharesSaySo()
    {
        var shares = Shares with { PointsPer100Crotchets = 4 };
        (int Together, int All) Together(double share) => WriteAll(shares with { TogetherShare = share }).Select(p => p.Statements)
            .Aggregate((0, 0), (n, s) => (n.Item1 + s.GroupBy(x => (x.Passing, x.Start)).Count(g => g.Count() > 1), n.Item2 + s.Count));
        var (none, _) = Together(0); var (all, of) = Together(1);
        double Rests(double share) => WriteAll(shares with { AfterRestShare = share }).Sum(p =>
            p.Statements.Count(s => s.Start > 0 && At(p.Voices[s.Voice], s.Start / Crotchet * Crotchet - 1) is null) / (double)Math.Max(1, p.Statements.Count)) / Seeds.Length;
        double without = Rests(0), with = Rests(1);
        _output.WriteLine($"together: {none} at 0, {all} of {of} at 1; after a rest: {without:0.00} at 0, {with:0.00} at 1");
        Assert.Equal(0, none);
        Assert.True(all > of / 8);
        Assert.True(with > without + 0.3);
    }

    [Fact]
    public void AFigureReturns_WhereTheShareSaysSo()
    {
        double PointsToAFigure(double share) => WriteAll(Shares with { PointsPer100Crotchets = 5, ReturnShare = share }).Average(w =>
        {
            var points = w.Statements.GroupBy(s => s.Passing).Select(p => p.First().Shape).ToList();
            return points.Count / (double)points.Select(s => string.Join(' ', s.Lengths) + "/" + string.Join(' ', s.Moves)).Distinct().Count();
        });
        double never = PointsToAFigure(0), always = PointsToAFigure(1);
        _output.WriteLine($"points to a figure: {never:0.0} at 0, {always:0.0} at 1");
        Assert.True(always > 1.5 * never);
    }

    // ---- WHAT THEY ARE LIKE ----------------------------------------------------------------------------------------------

    private static List<QuickFigure> Drawn(QuickFigureShares shares, int count = 400)
    {
        var random = new Random(1);
        return Enumerable.Range(0, count).Select(_ => QuickFigures.Draw(shares, random.NextDouble)).Where(f => f is not null).Select(f => f!).ToList();
    }

    [Fact]
    public void EveryKindOfRhythmAndMelody_AndEveryNumberOfNotes_ComesAloneWhereItAloneHasAWeight()
    {
        foreach (string kind in QuickFigures.Rhythms)
        {
            var figures = Drawn(Shares with { RhythmWeights = QuickFigures.Rhythms.ToDictionary(k => k, k => k == kind ? 1.0 : 0) });
            Assert.True(figures.Count > 300, $"{kind}: {figures.Count}");
            Assert.All(figures, f => Assert.Equal(kind, f.Lengths.Contains(1) ? "With semiquavers" : f.Lengths.Contains(6) ? "Dotted notes"
                : f.Lengths.All(l => l == 2) ? "Quavers alone" : "Quavers and longer notes"));
        }
        foreach (string kind in QuickFigures.Melodies)
        {
            var figures = Drawn(Shares with { MelodyWeights = QuickFigures.Melodies.ToDictionary(k => k, k => k == kind ? 1.0 : 0) });
            Assert.True(figures.Count > 200, $"{kind}: {figures.Count}");
            Assert.All(figures, f => Assert.Equal(kind, QuickFigures.MelodyOf(f.Moves)));
        }
        for (int notes = 4; notes <= 9; notes++)
        {
            var figures = Drawn(Shares with { NoteCountWeights = Enumerable.Range(4, 6).Select(n => n == notes ? 1.0 : 0).ToArray() });
            Assert.True(figures.Count > 300, $"{notes} notes: {figures.Count}");
            Assert.All(figures, f => Assert.Equal(notes, f.NoteCount));
        }
    }

    [Fact]
    public void EveryFigureEndsOnACrotchetsPlace_HasAQuickNote_AndStaysWithinAnOctave()
    {
        Assert.All(Drawn(Shares, 2000), f =>
        {
            Assert.Equal(0, (f.Offset + f.Lengths.Sum()) % 4);
            Assert.Contains(f.Lengths, l => l < 4);
            Assert.Equal(f.Lengths.Length, f.Moves.Length);
            var at = f.Moves.Aggregate(new List<int> { 0 }, (list, move) => { list.Add(list[^1] + move); return list; });
            Assert.InRange(at.Max() - at.Min(), 1, 7);
        });
        Assert.Null(QuickFigures.Draw(Shares with { MelodyWeights = QuickFigures.Table(QuickFigures.Melodies, 0, 0, 0, 0, 0, 0) }, new Random(1).NextDouble));
    }

    /// <summary>In the music, not only in the drawing: with one kind of melody and one number of notes every statement is of that kind.</summary>
    [Fact]
    public void TheStatementsInTheMusicHaveTheCharacterAskedFor()
    {
        var shares = Shares with
        {
            RhythmWeights = QuickFigures.Table(QuickFigures.Rhythms, 1, 0, 0, 0), MelodyWeights = QuickFigures.Table(QuickFigures.Melodies, 1, 0, 0, 0, 0, 0),
            NoteCountWeights = new double[] { 0, 1, 0, 0, 0, 0 },
        };
        var stated = WriteAll(shares).SelectMany(p => p.Statements).ToList();
        _output.WriteLine($"{stated.Count} statements of five falling quavers");
        Assert.True(stated.Count > 10);
        Assert.All(stated, s => { Assert.Equal(new[] { 2, 2, 2, 2 }, s.Shape.Lengths); Assert.All(s.Shape.Moves, m => Assert.Equal(-1, m)); });
    }
}
