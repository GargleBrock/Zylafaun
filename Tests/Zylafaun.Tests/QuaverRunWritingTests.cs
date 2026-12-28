using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Tests;

/// <summary>Ruling C204 fourth amendment (2026-12-25): runs of three and more quick notes written into a
/// finished piece in Gesualdo's shapes, a shape passing from one voice to another.</summary>
public class QuaverRunWritingTests
{
    private static readonly long Semibreve = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly long Minim = Semibreve / 2, Crotchet = Semibreve / 4, Quaver = Semibreve / 8;
    private static readonly int[] Plain = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly IReadOnlyList<VoiceEvent>[] None = Array.Empty<IReadOnlyList<VoiceEvent>>();
    private const int Measures = 24;

    private static readonly double[] OneAnswer = { 1, 0, 0, 0, 0, 0 };
    private static readonly double[] AnyDelay = { 1, 1, 1, 1, 1, 1, 1, 1 };

    private static QuaverRunShares Shares(double per100, double answered, double together, params string[] shapes)
        => new(per100, answered, together, OneAnswer, AnyDelay, shapes.ToDictionary(s => s, _ => 1.0));

    /// <summary>Four voices in minims through plain triads; each ends on a semibreve.</summary>
    private static List<IReadOnlyList<VoiceEvent>> Voices(NoteRoleRecord role = default)
    {
        int[][] chords = { new[] { 72, 67, 64, 48 }, new[] { 72, 69, 65, 53 }, new[] { 74, 67, 59, 55 }, new[] { 76, 67, 60, 48 }, new[] { 76, 69, 60, 57 }, new[] { 74, 69, 62, 50 } };
        var lines = Enumerable.Range(0, 4).Select(_ => new List<VoiceEvent>()).ToList();
        for (int m = 0; m < 2 * Measures - 2; m++)
            for (int v = 0; v < 4; v++) lines[v].Add(new VoiceEvent(m * Minim, Minim, chords[m % chords.Length][v], role));
        for (int v = 0; v < 4; v++) lines[v].Add(new VoiceEvent((Measures - 1) * Semibreve, Semibreve, chords[0][v]));
        return lines.Select(l => (IReadOnlyList<VoiceEvent>)l).ToList();
    }

    private static readonly QuickStretch[] Whole = { new(0, Measures * Semibreve, Quaver) };

    private static (List<IReadOnlyList<VoiceEvent>> Voices, List<WrittenRun> Runs) Write(QuaverRunShares shares, long seed = 3,
        List<IReadOnlyList<VoiceEvent>>? voices = null, QuickStretch[]? stretches = null)
        => QuaverRunWriting.Write(voices ?? Voices(), None, Plain, shares, seed, stretches ?? Whole, 4 * Measures);

    // ── The names of the shapes ──────────────────────────────────────────────────

    [Fact]
    public void AShapesName_GivesTheLengthsAndTheMoves()
    {
        var shape = RunShape.Read("1 quaver and 2 semiquavers: down a third, up");
        Assert.Equal(new[] { 2, 1, 1 }, shape.Lengths);
        Assert.Equal(new[] { -2, 1 }, shape.Moves);
        shape = RunShape.Read("4 quavers: same, up a fourth, down an octave");
        Assert.Equal(new[] { 2, 2, 2, 2 }, shape.Lengths);
        Assert.Equal(new[] { 0, 3, -7 }, shape.Moves);
    }

    [Theory]
    [InlineData("3 quavers")]
    [InlineData("3 quavers: up")]                 // three notes have two moves
    [InlineData("2 quavers: up")]                 // two notes are no run
    [InlineData("3 quavers: up, sideways")]
    [InlineData("3 quavers: up, up a tenth")]
    [InlineData("3 crotchets: up, up")]
    public void WordsThatAreNoShape_AreRefused(string name) => Assert.Throws<ArgumentException>(() => RunShape.Read(name));

    [Fact]
    public void EveryShapeOfGesualdos_IsRead_EndsOnACrotchetsPlaceOrBeginsOffOne_AndTheOtherStylesHoldItAtZero()
    {
        Assert.Equal(95, QuaverRunShapes.Gesualdos.Count);
        Assert.All(QuaverRunShapes.Gesualdos, s => { Assert.True(s.Value > 0); Assert.InRange(RunShape.Read(s.Key).Lengths.Length, 3, 12); });
        Assert.Equal(QuaverRunShapes.Gesualdos.Keys, QuaverRunShapes.NoneCounted.Keys);
        Assert.All(QuaverRunShapes.NoneCounted.Values, w => Assert.Equal(0, w));
    }

    // ── What is written ──────────────────────────────────────────────────────────

    [Fact]
    public void ARunIsSungInItsShape_AndLeadsToALongerNoteOnACrotchetsPlace()
    {
        var (voices, runs) = Write(Shares(20, 0.5, 0.3, "3 quavers: down, down", "4 quavers: up, up, up", "3 quavers: down a third, up"));
        Assert.True(runs.Count >= 6, $"{runs.Count} run(s)");
        foreach (var run in runs)
        {
            var notes = voices[run.Voice].Where(e => e.StartChronons >= run.Start && e.StartChronons < run.End).ToList();
            Assert.Equal(run.Shape.Lengths.Select(l => l * Quaver / 2), notes.Select(e => e.LengthChronons));
            var degrees = notes.Select(e => 7 * (e.Pitch / 12) + Array.IndexOf(Plain, e.Pitch % 12)).ToList();
            Assert.Equal(run.Shape.Moves, degrees.Zip(degrees.Skip(1), (a, b) => b - a));
            Assert.Equal(0, run.End % Crotchet);
            var next = Assert.Single(voices[run.Voice], e => e.StartChronons == run.End);
            Assert.True(next.LengthChronons >= Crotchet);
        }
    }

    [Fact]
    public void AnAnsweredShape_IsSungByAnotherVoice_WithinEightCrotchets_AndNotOnlyTogether()
    {
        int answered = 0;
        for (long seed = 1; seed <= 12; seed++)
        {
            var (_, runs) = Write(Shares(20, 1, 0.5, "3 quavers: down, down", "3 quavers: up, up", "4 quavers: down, down, down"), seed);
            foreach (var shape in runs.GroupBy(r => r.Passing))
            {
                var sung = shape.OrderBy(r => r.Start).ToList();
                Assert.Equal(2, sung.Count);
                Assert.Single(sung.Select(r => r.Shape).Distinct());
                Assert.NotEqual(sung[0].Voice, sung[1].Voice);
                Assert.InRange(sung[1].Start - sung[0].Start, 1, 8 * Crotchet);
                answered++;
            }
        }
        Assert.True(answered >= 24, $"{answered} shape(s) answered");
        // At an answered share of 0 every run is single, but for the first drawn: none is answered yet.
        var (_, single) = Write(Shares(20, 0, 0.5, "3 quavers: down, down", "3 quavers: up, up"));
        Assert.InRange(single.GroupBy(r => r.Passing).Count(g => g.Count() > 1), 0, 1);
    }

    /// <summary>Ruling C204 twelfth amendment: no run while another voice holds a note outside the mode for a crotchet or
    /// longer. The A minor triads of the piece are made A major; as composed, runs stand over them.</summary>
    [Fact]
    public void NoRunIsSungOverANoteOutsideTheMode()
    {
        var plain = Voices();
        var altered = Voices();
        altered[2] = altered[2].Select((e, i) => i % 6 == 4 && i < 2 * Measures - 2 ? e with { Pitch = 61 } : e).ToList();
        string[] shapes = { "3 quavers: down, down", "3 quavers: up, up", "4 quavers: down, down, down", "4 quavers: up, up, up" };
        int over = 0, written = 0;
        for (long seed = 1; seed <= 12; seed++)
        {
            bool Over(WrittenRun r) => altered[2].Any(e => e.Pitch == 61 && e.StartChronons < r.End && r.Start < e.StartChronons + e.LengthChronons);
            over += Write(Shares(20, 0.5, 0.3, shapes), seed, plain).Runs.Count(Over);
            var (_, runs) = Write(Shares(20, 0.5, 0.3, shapes), seed, altered);
            Assert.DoesNotContain(runs, Over);
            written += runs.Count;
        }
        Assert.True(over >= 12, $"{over} run(s) over the triads as composed");
        Assert.True(written >= 40, $"{written} run(s) beside the altered triads");
    }

    /// <summary>The rules of the counterpoint, read from the finished lines by this test's own code: no
    /// overlap, and no rest but a quaver's before a run that leads out of it; a quick note on a crotchet's place, or reached or left by leap, agrees with
    /// every voice; no fifths or octaves in one direction.</summary>
    [Fact]
    public void TheRunsKeepTheRulesOfTheCounterpoint()
    {
        string[] shapes = QuaverRunShapes.Gesualdos.Keys.ToArray();
        int quick = 0;
        for (long seed = 1; seed <= 12; seed++)
        {
            var (voices, runs) = Write(Shares(20, 0.5, 0.4, shapes), seed);
            for (int v = 0; v < 4; v++)
            {
                var line = voices[v];
                Assert.Equal(Measures * Semibreve, line[^1].StartChronons + line[^1].LengthChronons);
                for (int i = 0; i < line.Count; i++)
                {
                    var e = line[i];
                    long rest = e.StartChronons - (i > 0 ? line[i - 1].StartChronons + line[i - 1].LengthChronons : 0);
                    Assert.True(rest == 0 || (rest == Quaver && runs.Any(r => r.Voice == v && r.Start == e.StartChronons)));
                    int? before = i > 0 && rest == 0 ? line[i - 1].Pitch : null, after = i + 1 < line.Count ? line[i + 1].Pitch : null;
                    bool byStep = before is { } b && after is { } a && Math.Abs(b - e.Pitch) is 1 or 2 && Math.Abs(a - e.Pitch) is 1 or 2;
                    var sounding = voices.Where((_, o) => o != v).SelectMany(o => o.Where(x => x.StartChronons <= e.StartChronons && x.StartChronons + x.LengthChronons > e.StartChronons)).ToList();
                    int lowest = Math.Min(e.Pitch, sounding.Min(x => x.Pitch));
                    if (e.LengthChronons < Crotchet)
                    {
                        quick++;
                        foreach (var other in sounding.Where(x => Dissonant(e.Pitch, x.Pitch, lowest)))
                            Assert.True(byStep && e.StartChronons % Crotchet != 0 && other.StartChronons < e.StartChronons,
                                $"seed {seed}, voice {v}, crotchet {e.StartChronons / (double)Crotchet}: {e.Pitch} against {other.Pitch}");
                    }
                    if (before is not { } from || from == e.Pitch) continue;
                    for (int o = 0; o < 4; o++)
                    {
                        if (o == v) continue;
                        int at = voices[o].ToList().FindIndex(x => x.StartChronons == e.StartChronons);
                        if (at < 1 || voices[o][at - 1].StartChronons + voices[o][at - 1].LengthChronons < e.StartChronons || (e.LengthChronons >= Crotchet && line[i - 1].LengthChronons >= Crotchet)) continue;
                        int otherFrom = voices[o][at - 1].Pitch, otherTo = voices[o][at].Pitch;
                        bool sameWay = Math.Sign(e.Pitch - from) == Math.Sign(otherTo - otherFrom);
                        int apart = Math.Abs(e.Pitch - otherTo) % 12;
                        Assert.False(sameWay && apart is 0 or 7 && Math.Abs(from - otherFrom) % 12 == apart, $"seed {seed}, voices {v} and {o}, crotchet {e.StartChronons / (double)Crotchet}");
                    }
                }
            }
        }
        Assert.True(quick > 300, $"{quick} quick notes");

        static bool Dissonant(int a, int b, int lowest)
            => Math.Abs(a - b) % 12 is var d && (d is 1 or 2 or 6 or 10 or 11 || (d == 5 && Math.Min(a, b) == lowest));
    }

    /// <summary>His report of 2026-12-24 ("a number of figures in this pattern: G A G A G") and his word of
    /// 2026-12-25 ("allowed about as often as Gesualdo uses it"): three shapes of the table hold four notes back
    /// and forth between two pitches, and only inside a run of such a shape are they sung; no run makes the
    /// figure together with the notes beside it.</summary>
    [Fact]
    public void FourNotesInARowThatGoBackAndForth_AreSungOnlyInsideARunWhoseShapeHoldsThem()
    {
        static bool HoldsIt(RunShape shape) => Enumerable.Range(0, Math.Max(0, shape.Moves.Length - 2))
            .Any(i => shape.Moves[i] != 0 && shape.Moves[i] == -shape.Moves[i + 1] && shape.Moves[i] == shape.Moves[i + 2]);
        Assert.Equal(new[]
            {
                "2 quavers and 4 semiquavers: up, up, up, down, up",
                "4 quavers: up, down, up",
                "4 semiquavers and 2 quavers: up, up, down, up, same",
            },
            QuaverRunShapes.Gesualdos.Keys.Where(name => HoldsIt(RunShape.Read(name))).OrderBy(name => name, StringComparer.Ordinal));

        int sung = 0;
        foreach (string[] shapes in new[]
        {
            new[] { "3 quavers: up, down", "3 quavers: down, up", "3 quavers: down a third, up a third" },
            new[] { "4 quavers: up, down, up", "4 semiquavers and 2 quavers: up, up, down, up, same", "3 quavers: down, up" },
        })
            for (long seed = 1; seed <= 20; seed++)
            {
                var (voices, runs) = Write(Shares(20, 0.5, 0.3, shapes), seed);
                Assert.NotEmpty(runs);
                sung += runs.Count(r => HoldsIt(r.Shape));
                for (int v = 0; v < voices.Count; v++)
                    for (int i = 0; i + 3 < voices[v].Count; i++)
                    {
                        var four = voices[v].Skip(i).Take(4).ToList();
                        if (four[0].Pitch == four[1].Pitch || four[0].Pitch != four[2].Pitch || four[1].Pitch != four[3].Pitch) continue;
                        var touched = runs.Where(r => r.Voice == v && four.Any(e => e.StartChronons >= r.Start && e.StartChronons < r.End)).ToList();
                        if (touched.Count == 0) continue;   // composed notes alone
                        Assert.True(touched.Any(r => HoldsIt(r.Shape) && four.All(e => e.StartChronons >= r.Start && e.StartChronons < r.End)),
                            $"seed {seed}, voice {v}, crotchet {four[0].StartChronons / (double)Crotchet}: {string.Join(" ", four.Select(e => e.Pitch))}");
                    }
            }
        Assert.True(sung >= 10, $"{sung} run(s) of a shape that holds the figure");
    }

    /// <summary>His "yes, allow those as often as Gesualdo has them" (2026-12-25): with a weight above 0 a run may make
    /// the figure together with the notes beside it, in some places and not in all; a run that holds the figure
    /// already is not carried on with it.</summary>
    [Fact]
    public void WithAWeight_ARunMakesTheFigureWithTheNotesBesideIt_ButDoesNotCarryItOnFromItsOwn()
    {
        int beside = 0, all = 0, own = 0;
        for (long seed = 1; seed <= 20; seed++)
        {
            var (voices, runs) = Write(Shares(20, 0.5, 0.3, "3 quavers: up, down", "3 quavers: down, up", "4 quavers: up, down, up") with { BackAndForthBesideRunWeight = 1 }, seed);
            foreach (var run in runs)
            {
                var line = voices[run.Voice].ToList(); int first = line.FindIndex(e => e.StartChronons == run.Start), count = run.Shape.Lengths.Length;
                bool Sung(int i) => i >= first && i < first + count;
                bool made = false;
                for (int i = Math.Max(0, first - 3); i < first + count && i + 3 < line.Count; i++)
                {
                    if (line[i].Pitch == line[i + 1].Pitch || line[i].Pitch != line[i + 2].Pitch || line[i + 1].Pitch != line[i + 3].Pitch) continue;
                    int inTheRun = Enumerable.Range(i, 4).Count(Sung);
                    if (inTheRun is > 0 and < 4) made = true;
                    if (run.Shape.Moves.Length == 3) Assert.True(inTheRun != 3, $"seed {seed}: the figure is carried on by the note beside the run");
                }
                all++;
                if (run.Shape.Moves.Length == 3) own++; else if (made) beside++;
            }
        }
        Assert.InRange(beside, 10, all - 10);
        Assert.True(own >= 10, $"{own} run(s) of the shape that holds the figure");
    }

    // ── A note, its neighbour, the note again and a leap ─────────────────────────

    /// <summary>His report of 2026-12-25 on the piece Dorian seed 3 ("Figures like A4, B4, A4, F4 which are approached from
    /// a leap and end on a leap") and his order: as often as Gesualdo, or fewer. No run makes the figure together with the
    /// notes beside it; a shape that holds it is seldom reached by a leap.</summary>
    [Fact]
    public void ANeighbourAndThenALeap_IsSungOnlyWhereTheShapeHoldsIt_AndIsSeldomReachedByALeap()
    {
        int own = 0, others = 0;
        foreach (string[] shapes in new[]
        {
            new[] { "3 quavers: up, down", "3 quavers: down, up", "3 quavers: down a third, up", "4 quavers: down, down, up" },
            new[] { "4 quavers: down, up, down a third", "4 quavers: up, down, down a third" },
        })
            for (long seed = 1; seed <= 60; seed++)
            {
                var (voices, runs) = Write(Shares(20, 0.5, 0.3, shapes), seed);
                foreach (var run in runs)
                {
                    var line = voices[run.Voice].ToList(); int first = line.FindIndex(e => e.StartChronons == run.Start), last = first + run.Shape.Lengths.Length - 1;
                    bool Joined(int i) => i >= 0 && i + 1 < line.Count && line[i].StartChronons + line[i].LengthChronons == line[i + 1].StartChronons;
                    if (shapes.Length == 2) own++; else others++;
                    for (int n = first; n <= last; n++)
                    {
                        if (!Joined(n - 1) || !Joined(n) || !Joined(n + 1) || line[n - 1].Pitch != line[n + 1].Pitch
                            || Math.Abs(line[n].Pitch - line[n - 1].Pitch) is not (1 or 2) || Math.Abs(line[n + 2].Pitch - line[n + 1].Pitch) <= 2) continue;
                        Assert.True(n - 1 >= first && n + 2 <= last,
                            $"seed {seed}, voice {run.Voice}, {run.Shape.Name}: {string.Join(" ", line.Skip(n - 1).Take(4).Select(e => e.Pitch))}");
                    }
                }
            }
        Assert.True(own >= 100 && others >= 100, $"{own} run(s) of the shapes that hold it, {others} of the others");

        // From the ninth measure on one voice sings alone, so that every way in is open: there few are reached by a leap.
        int alone = 0, byLeap = 0;
        for (long seed = 1; seed <= 30; seed++)
        {
            var (voices, runs) = Write(Shares(20, 0, 0, "4 quavers: down, up, down a third", "4 quavers: up, down, down a third"), seed, new() { Voices()[0], Voices()[3].Take(16).ToList() });
            var line = voices[0].ToList();
            foreach (var run in runs.Where(r => r.Start >= 8 * Semibreve + Crotchet))
            {
                int first = line.FindIndex(e => e.StartChronons == run.Start);
                alone++;
                if (first > 0 && Math.Abs(line[first].Pitch - line[first - 1].Pitch) > 2) byLeap++;
            }
        }
        Assert.True(alone >= 60 && byLeap <= 0.1 * alone, $"reached by a leap: {byLeap} of {alone}");
    }

    // ── Leaps that turn back ─────────────────────────────────────────────────────

    /// <summary>His report of 2026-12-27 on the piece Mixolydian seed 4, measures 34 and 35: "too jagged to fit musically
    /// within the context in which it occurs". Between held chords the voices sang A F A F C. No run makes A, F, A, F
    /// with the notes beside it, and three leaps in a row that each turn back stand only in a passage of quick notes
    /// longer than six crotchets, as it sounds.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeapsThatTurnBackThreeTimes_AreNotSungInAShortPassageOfQuickNotes(bool halved)
    {
        long quaver = halved ? Crotchet : Quaver, longer = quaver / Quaver;
        var composed = Voices().Select(l => (IReadOnlyList<VoiceEvent>)l.Select(e => new VoiceEvent(e.StartChronons * longer, e.LengthChronons * longer, e.Pitch)).ToList()).ToList();
        int runsInShort = 0, turningInLong = 0;
        foreach (double per100 in new[] { 5.0, 60.0 })
            for (long seed = 1; seed <= 80; seed++)
            {
                var (voices, runs) = Write(Shares(per100, 0.5, 0.5, "3 quavers: down a third, up a third", "3 quavers: up a third, down a third", "4 quavers: down a third, up a third, down a fourth", "3 quavers: down, down"),
                    seed, composed, new QuickStretch[] { new(0, longer * Measures * Semibreve, quaver) });
                var quick = voices.SelectMany(l => l).Where(e => e.LengthChronons < 2 * quaver).OrderBy(e => e.StartChronons).ToList();
                var passages = new List<(long Start, long End)>();
                foreach (var e in quick)
                    if (passages.Count > 0 && e.StartChronons - passages[^1].End < 6 * quaver) passages[^1] = (passages[^1].Start, Math.Max(passages[^1].End, e.StartChronons + e.LengthChronons));
                    else passages.Add((e.StartChronons, e.StartChronons + e.LengthChronons));
                foreach (var run in runs)
                {
                    var line = voices[run.Voice].ToList();
                    int first = line.FindIndex(e => e.StartChronons == run.Start), last = first + run.Shape.Lengths.Length - 1;
                    int Move(int i) => i >= 0 && i + 1 < line.Count && line[i].StartChronons + line[i].LengthChronons == line[i + 1].StartChronons ? line[i + 1].Pitch - line[i].Pitch : 0;
                    bool Turns(int i) => Math.Abs(Move(i)) > 2 && Math.Abs(Move(i + 1)) > 2 && Math.Sign(Move(i)) != Math.Sign(Move(i + 1));
                    // Four notes with a note of the run among them.
                    for (int i = first - 3; i <= last; i++)
                        Assert.False(Turns(i) && Turns(i + 1) && line[i].Pitch == line[i + 2].Pitch && line[i + 1].Pitch == line[i + 3].Pitch, $"seed {seed}: back and forth by leap");
                    bool turning = Enumerable.Range(first - 3, last - first + 4).Any(i => Turns(i) && Turns(i + 1));
                    var passage = passages.Single(p => p.Start <= run.Start && run.Start < p.End);
                    if (passage.End - passage.Start > 12 * quaver) { if (turning) turningInLong++; continue; }
                    runsInShort++;
                    Assert.False(turning, $"seed {seed}, crotchet {run.Start / (double)Crotchet}: {string.Join(" ", line.Skip(Math.Max(0, first - 2)).Take(7).Select(e => e.Pitch))}");
                }
            }
        Assert.True(runsInShort >= 60, $"{runsInShort} run(s) in short passages");
        Assert.True(turningInLong >= 5, $"{turningInLong} in long passages");
    }

    // ── What is left ─────────────────────────────────────────────────────────────

    [Fact]
    public void NotesOfACadenceOfADissonanceOrOfAnEntry_AreNotReplaced()
    {
        var shares = Shares(20, 0.5, 0.3, "3 quavers: down, down", "3 quavers: up, up", "3 quavers: down a third, up");
        Assert.NotEmpty(Write(shares).Runs);
        Assert.Empty(Write(shares, voices: Voices(CounterpointNoteRole.Make(cadence: (CadenceRole)0))).Runs);
        Assert.Empty(Write(shares, voices: Voices(CounterpointNoteRole.Make(DissonanceRole.Suspension76))).Runs);
    }

    [Fact]
    public void RunsStandOnlyInTheStretchesGiven_AndTheRestIsAsItWas()
    {
        var stretch = new QuickStretch(8 * Semibreve, 14 * Semibreve, Quaver);
        var before = Voices();
        var (voices, runs) = Write(Shares(20, 0.5, 0.3, "3 quavers: down, down", "3 quavers: up, up"), stretches: new[] { stretch });
        Assert.NotEmpty(runs);
        Assert.All(runs, r => Assert.True(r.Start >= stretch.Start && r.End <= stretch.End));
        for (int v = 0; v < 4; v++)
        {
            Assert.Equal(before[v].Where(e => e.StartChronons < 7 * Semibreve + Minim), voices[v].Where(e => e.StartChronons < 7 * Semibreve + Minim));
            Assert.Equal(before[v].Where(e => e.StartChronons > stretch.End), voices[v].Where(e => e.StartChronons > stretch.End));
        }
    }

    [Fact]
    public void WhereTheNoteValuesWillBeHalved_ARunIsWrittenInCrotchets()
    {
        var (voices, runs) = Write(Shares(20, 0.5, 0.3, QuaverRunShapes.Gesualdos.Keys.Where(s => !s.Contains("semiquaver")).ToArray()),
            stretches: new[] { new QuickStretch(0, Measures * Semibreve, Crotchet) });
        Assert.NotEmpty(runs);
        foreach (var run in runs)
            Assert.All(voices[run.Voice].Where(e => e.StartChronons >= run.Start && e.StartChronons < run.End), e => Assert.Equal(Crotchet, e.LengthChronons));
    }

    [Fact]
    public void AtNoRuns_OrNoShapes_OrNoQuickStretch_NothingIsChanged()
    {
        var before = Voices();
        foreach (var (shares, stretches) in new[]
        {
            (Shares(0, 0.5, 0.3, "3 quavers: down, down"), Whole),
            (new QuaverRunShares(20, 0.5, 0.3, OneAnswer, AnyDelay, QuaverRunShapes.NoneCounted), Whole),
            (Shares(20, 0.5, 0.3, "3 quavers: down, down"), Array.Empty<QuickStretch>()),
        })
        {
            var (voices, runs) = Write(shares, stretches: stretches);
            Assert.Empty(runs);
            for (int v = 0; v < 4; v++) Assert.Equal(before[v], voices[v]);
        }
    }

    [Fact]
    public void TheSameSeedWritesTheSameRuns()
    {
        var shares = Shares(20, 0.5, 0.3, QuaverRunShapes.Gesualdos.Keys.ToArray());
        Assert.Equal(Write(shares, 9).Voices.SelectMany(v => v), Write(shares, 9).Voices.SelectMany(v => v));
        Assert.NotEqual(Write(shares, 9).Voices.SelectMany(v => v), Write(shares, 10).Voices.SelectMany(v => v));
    }
}
