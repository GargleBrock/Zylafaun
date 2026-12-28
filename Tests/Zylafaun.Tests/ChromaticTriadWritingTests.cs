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

/// <summary>Ruling C204 ninth amendment (2026-12-25): the chromatic successions of triads of Gesualdo's
/// Books V and VI, written into a finished piece by altering tones of its triads.</summary>
public class ChromaticTriadWritingTests
{
    private static readonly long Semibreve = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly long Minim = Semibreve / 2, Crotchet = Semibreve / 4;
    private static readonly int[] Plain = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly IReadOnlyList<VoiceEvent>[] None = Array.Empty<IReadOnlyList<VoiceEvent>>();

    private static ChromaticShares Shares(double per100, params string[] kinds) => new(per100, kinds.ToDictionary(k => k, _ => 1.0));

    /// <summary>One chord after another, each held for its length; a row of pitches for each chord, the top voice first.</summary>
    private static List<IReadOnlyList<VoiceEvent>> Chords(params (long Length, int[] Pitches, NoteRoleRecord Role)[] chords)
    {
        var lines = chords[0].Pitches.Select(_ => new List<VoiceEvent>()).ToList();
        long at = 0;
        foreach (var (length, pitches, role) in chords)
        {
            for (int v = 0; v < pitches.Length; v++) lines[v].Add(new VoiceEvent(at, length, pitches[v], role));
            at += length;
        }
        return lines.Select(l => (IReadOnlyList<VoiceEvent>)l).ToList();
    }

    private static (long, int[], NoteRoleRecord) Chord(long length, params int[] pitches) => (length, pitches, default);

    private static string Sung(IReadOnlyList<VoiceEvent> line) => string.Join(" ", line.Select(e => $"{e.Pitch}:{(double)e.LengthChronons / Crotchet:0.#}"));

    // ── The names of the kinds ───────────────────────────────────────────────────

    [Fact]
    public void EveryKindOfGesualdos_IsRead_AndIsChromatic_AndNoneIsMissing()
    {
        Assert.Equal(27, ChromaticSuccessions.Gesualdos.Count);
        foreach (string name in ChromaticSuccessions.Gesualdos.Keys)
        {
            var kind = ChromaticSuccession.Read(name);
            Assert.Equal(name, kind.Name);
            Assert.True(kind.IsChromatic);
        }
        Assert.Equal(new ChromaticSuccession(true, 4, true), ChromaticSuccession.Read("major, then major a major third up"));
        Assert.Equal(new ChromaticSuccession(false, 0, true), ChromaticSuccession.Read("minor, then major on the same root"));
        Assert.All(ChromaticSuccessions.NoneCounted.Values, w => Assert.Equal(0, w));
    }

    [Theory]
    [InlineData("major, then major a fourth up")]        // C major, F major: one scale holds both
    [InlineData("major, then minor a minor third down")] // C major, A minor
    [InlineData("major, then minor")]
    [InlineData("C major, E major")]
    public void ANameThatIsNoChromaticSuccession_IsRefused(string name)
        => Assert.Throws<ArgumentException>(() => ChromaticSuccession.Read(name));

    // ── Near a cadence (eighteenth amendment) ────────────────────────────────────

    /// <summary>Thirteen semibreves: G major, which gives the voices their highest notes, then D minor and A minor in turn,
    /// each of which can become major in its second half; a cadence closes on the ninth.</summary>
    private static List<IReadOnlyList<VoiceEvent>> WithACadenceAtTheNinth()
    {
        var closes = CounterpointNoteRole.Make(DissonanceRole.None, CadenceRole.Basizans, closesTheCadence: true);
        return Chords(Enumerable.Range(0, 13).Select(i => (Semibreve, i == 0 ? new[] { 79, 74, 71, 55 } : i % 2 == 0 ? new[] { 76, 72, 69, 57 } : new[] { 77, 74, 69, 50 }, i == 8 ? closes : default(NoteRoleRecord))).ToArray());
    }

    [Fact]
    public void NearACadence_TriadsAreAlteredAtThatShareOfTheCadences_AndElsewhereAsBefore()
    {
        var voices = WithACadenceAtTheNinth();
        // Where the altered triads begin, in semibreves, in forty seeds.
        List<double> Where(double second, double before, double chord, double after)
        {
            var shares = Shares(40, "minor, then major on the same root") with { NearCadences = new Dictionary<string, double>
                { ["Second measure before"] = second, ["Measure before"] = before, ["Cadence chord"] = chord, ["Measure after"] = after } };
            return Enumerable.Range(1, 40).SelectMany(seed => ChromaticTriadWriting.Write(voices, None, Plain, shares, seed, Semibreve).Altered)
                .Select(a => (double)a.Start / Semibreve).ToList();
        }
        // The cadence's chord begins at 8: 6 to 7 is the second measure before it, 7 to 8 the measure before, 8 to 9 the measure after.
        static int In(List<double> places, int measure) => places.Count(at => (measure == 8 ? at > measure : at >= measure) && at < measure + 1);
        var open = Where(1, 1, 1, 1);
        foreach (int measure in new[] { 6, 7, 8 }) Assert.True(In(open, measure) >= 20, $"measure {measure}: {In(open, measure)}");

        var none = Where(0, 0, 0, 0);
        foreach (int measure in new[] { 6, 7, 8 }) Assert.Equal(0, In(none, measure));
        Assert.True(none.Count(at => at < 6) >= open.Count(at => at < 6) * 0.8);

        // Each place by itself, and a share between none and all.
        var places = new[] { (6, Where(0, 1, 1, 1)), (7, Where(1, 0, 1, 1)), (8, Where(1, 1, 1, 0)) };
        foreach (var (closed, at) in places)
            foreach (int measure in new[] { 6, 7, 8 })
                if (measure == closed) Assert.Equal(0, In(at, measure)); else Assert.True(In(at, measure) >= 20);
        var half = Where(0.5, 0.5, 0.5, 0.5);
        foreach (int measure in new[] { 6, 7, 8 }) Assert.InRange(In(half, measure), In(open, measure) / 5, In(open, measure) * 4 / 5);
    }

    /// <summary>At the arrival the major triad on the goal, and before it the major triad on the fifth above it, may always be made.</summary>
    [Fact]
    public void NearACadence_ItsOwnTwoChordsAreLetThrough()
    {
        var closes = CounterpointNoteRole.Make(DissonanceRole.None, CadenceRole.Basizans, closesTheCadence: true);
        var row = new[] { new[] { 77, 74, 69, 50 }, new[] { 76, 72, 69, 57 }, new[] { 77, 74, 69, 50 }, new[] { 76, 72, 69, 57 } };
        var voices = Chords(row.Select((chord, i) => (Semibreve, chord, i == 2 ? closes : default(NoteRoleRecord))).ToArray());
        var shares = Shares(60, "minor, then major on the same root") with { NearCadences = AlteredTriads.NearCadences.ToDictionary(p => p, _ => 0.0) };
        // A minor before D: A major is the chord on the fifth. D minor in the second measure before is not one of the two.
        var made = Enumerable.Range(1, 20).SelectMany(seed => ChromaticTriadWriting.Write(voices, None, Plain, shares, seed, Semibreve).Altered).ToList();
        Assert.Contains(made, a => a is { RootAfter: 9, MajorAfter: true } && a.Start > Semibreve && a.Start < 2 * Semibreve);
        Assert.DoesNotContain(made, a => a.Start < Semibreve || a.Start > 2 * Semibreve && a.Start < 3 * Semibreve);
    }

    [Fact]
    public void WithEveryShareAtOne_NothingChanges()
    {
        var voices = WithACadenceAtTheNinth();
        var shares = new ChromaticShares(30, ChromaticSuccessions.Gesualdos);
        for (int seed = 1; seed <= 10; seed++)
            Assert.Equal(ChromaticTriadWriting.Write(voices, None, Plain, shares, seed, Semibreve).Voices.Select(Sung),
                ChromaticTriadWriting.Write(voices, None, Plain, shares with { NearCadences = AlteredTriads.NearCadencesAsElsewhere }, seed, Semibreve).Voices.Select(Sung));
    }

    // ── What is altered ──────────────────────────────────────────────────────────

    [Fact]
    public void AHeldMinorTriad_BecomesMajorWhileItIsHeld()
    {
        var voices = Chords(Chord(2 * Semibreve, 69, 65, 62, 50), Chord(Semibreve, 67, 67, 59, 55));
        var (made, altered) = ChromaticTriadWriting.Write(voices, None, Plain, Shares(6, "minor, then major on the same root"), 1, Semibreve);
        var one = Assert.Single(altered);
        Assert.Equal((2, 2, true, 1), (one.RootBefore, one.RootAfter, one.MajorAfter, one.NotesAltered));
        Assert.Equal(new[] { 65, 66, 67 }, made[1].Select(e => e.Pitch));   // F, F sharp, G in one voice
        Assert.Equal(2 * Semibreve, made[1][0].LengthChronons + made[1][1].LengthChronons);
        Assert.Equal(made[1][0].StartChronons + made[1][0].LengthChronons, made[1][1].StartChronons);
        foreach (int v in new[] { 0, 2, 3 }) Assert.Equal(voices[v], made[v]);
    }

    [Fact]
    public void AMinorTriadAMajorThirdAboveAMajorOne_BecomesMajor()
    {
        // C major, E minor, A minor: the G of E minor becomes a G sharp and goes on to A.
        var voices = Chords(Chord(Semibreve, 72, 67, 64, 48), Chord(Semibreve, 71, 67, 64, 52), Chord(Semibreve, 72, 69, 64, 57));
        var (made, altered) = ChromaticTriadWriting.Write(voices, None, Plain, Shares(6, "major, then major a major third up"), 1, Semibreve);
        Assert.Equal((4, 4, true), (Assert.Single(altered).RootBefore, altered[0].RootAfter, altered[0].MajorAfter));
        Assert.Equal(new[] { 67, 68, 69 }, made[1].Select(e => e.Pitch));
        foreach (int v in new[] { 0, 2, 3 }) Assert.Equal(voices[v], made[v]);
    }

    [Fact]
    public void WithNothingAskedFor_NothingIsAltered()
    {
        var voices = Chords(Chord(2 * Semibreve, 69, 65, 62, 50), Chord(Semibreve, 67, 67, 59, 55));
        foreach (var shares in new[] { new ChromaticShares(0, ChromaticSuccessions.Gesualdos), new ChromaticShares(7, ChromaticSuccessions.NoneCounted) })
        {
            var (made, altered) = ChromaticTriadWriting.Write(voices, None, Plain, shares, 1, Semibreve);
            Assert.Empty(altered);
            for (int v = 0; v < 4; v++) Assert.Same(voices[v], made[v]);
        }
    }

    // ── What is refused ──────────────────────────────────────────────────────────

    /// <summary>D minor, G minor, B flat major: with the root and the fifth of G minor lowered the triad would sound as
    /// F sharp major, named G flat, B flat, D flat, which he does not write. From F sharp minor it is made.</summary>
    [Fact]
    public void FSharpMajor_IsNotMadeFromGMinor_ButFromFSharpMinor()
    {
        var kinds = Shares(20, "minor, then major a major third up", "minor, then major on the same root");
        var fromG = Chords(Chord(Semibreve, 69, 65, 62, 50), Chord(Semibreve, 70, 67, 62, 55), Chord(Semibreve, 70, 65, 62, 58));
        Assert.All(ChromaticTriadWriting.Write(fromG, None, Plain, kinds, 1, Semibreve).Altered, a => Assert.NotEqual(6, a.RootAfter));
        var fromFSharp = Chords(Chord(2 * Semibreve, 73, 69, 66, 54), Chord(Semibreve, 74, 71, 66, 59), Chord(Semibreve, 72, 67, 64, 60));
        Assert.Contains(Enumerable.Range(1, 20).SelectMany(seed => ChromaticTriadWriting.Write(fromFSharp, None, Plain, kinds, seed, Semibreve).Altered), a => (a.RootAfter, a.MajorAfter) == (6, true));
    }

    [Fact]
    public void TheLastTriad_ACadencesPlan_AndADissonance_StayAsComposed()
    {
        var kinds = Shares(20, "minor, then major on the same root", "major, then major a major third up");
        // The last triad.
        var voices = Chords(Chord(Semibreve, 72, 67, 64, 48), Chord(2 * Semibreve, 71, 67, 64, 52));
        Assert.Empty(ChromaticTriadWriting.Write(voices, None, Plain, kinds, 1, Semibreve).Altered);
        // The notes of a cadence's plan, and a note held in suspension.
        foreach (var role in new[] { CounterpointNoteRole.Make(cadence: CadenceRole.Altizans), CounterpointNoteRole.Make(DissonanceRole.Suspension76) })
        {
            voices = Chords(Chord(Semibreve, 72, 67, 64, 48), (2 * Semibreve, new[] { 71, 67, 64, 52 }, role), Chord(Semibreve, 72, 69, 64, 57));
            Assert.Empty(ChromaticTriadWriting.Write(voices, None, Plain, kinds, 1, Semibreve).Altered);
        }
        // But the third of the triad a cadence closes on may be altered.
        var closes = CounterpointNoteRole.Make(cadence: CadenceRole.Altizans, closesTheCadence: true);
        voices = Chords(Chord(Semibreve, 72, 67, 64, 48), (2 * Semibreve, new[] { 71, 67, 64, 52 }, closes), Chord(Semibreve, 72, 69, 64, 57));
        Assert.NotEmpty(ChromaticTriadWriting.Write(voices, None, Plain, kinds, 1, Semibreve).Altered);
    }

    /// <summary>Before a silence of every voice a held triad changes its third only where the changed triad then lasts
    /// a minim or longer (so in all 20 such places in the madrigals).</summary>
    [Fact]
    public void BeforeASilenceOfEveryVoice_AnAlteredTriadLastsAMinimOrLonger()
    {
        var kinds = Shares(20, "minor, then major on the same root", "major, then major a major third up");
        long silence = Semibreve; int altered = 0;
        for (int seed = 1; seed <= 60; seed++)
        {
            // D minor held for a breve, or C major and then E minor for a crotchet; every voice rests; G major.
            foreach (var first in new[] { Chords(Chord(2 * Semibreve, 69, 65, 62, 50)), Chords(Chord(Semibreve, 72, 67, 64, 48), Chord(Crotchet, 71, 67, 64, 52)) })
            {
                long end = first[0].Sum(e => e.LengthChronons);
                var voices = first.Select((line, v) => (IReadOnlyList<VoiceEvent>)line.Append(new VoiceEvent(end + silence, Semibreve, new[] { 67, 67, 59, 55 }[v])).ToList()).ToList();
                var (made, changes) = ChromaticTriadWriting.Write(voices, None, Plain, kinds, seed, Semibreve);
                long shortest = made.SelectMany(l => l).Where(e => e.StartChronons + e.LengthChronons == end).Min(e => e.LengthChronons);
                altered += changes.Count;
                if (end == 2 * Semibreve) Assert.True(shortest >= Minim, $"seed {seed}: a part of {shortest / (double)Crotchet:0.#} crotchets before the silence");
                else Assert.DoesNotContain(changes, c => c.End == end);
            }
        }
        Assert.True(altered > 0, "no triad was altered before a silence");

        // D minor held for a breve becomes D major at first, one change being wanted: what is left of it as composed lasts a
        // minim or longer before the silence, and where music follows at once a crotchet too. In both it is most often a
        // minim where the weights ask for minims (thirteenth amendment).
        kinds = Shares(4, "major, then minor on the same root") with { SecondLengths = AlteredTriads.Lengths.Zip(new[] { 0.55, 1, 0.05, 0.3, 0.01 }).ToDictionary(p => p.First, p => p.Second) };
        foreach (long rest in new[] { silence, 0 })
        {
            int crotchets = 0;
            var left = new Dictionary<long, int>();
            for (int seed = 1; seed <= 1200; seed++)
            {
                var voices = Chords(Chord(2 * Semibreve, 69, 65, 62, 50)).Select((line, v) => (IReadOnlyList<VoiceEvent>)line.Append(new VoiceEvent(2 * Semibreve + rest, Semibreve, new[] { 67, 67, 59, 55 }[v])).ToList()).ToList();
                var (_, changes) = ChromaticTriadWriting.Write(voices, None, Plain, kinds, seed, Semibreve);
                Assert.All(changes, c => Assert.True(c.End - c.Start >= Minim));
                crotchets += changes.Count(c => c.End == 2 * Semibreve - Crotchet);
                foreach (var c in changes.Where(c => c.Start == 0)) left[2 * Semibreve - c.End] = left.GetValueOrDefault(2 * Semibreve - c.End) + 1;
            }
            Assert.Equal(rest > 0, crotchets == 0);
            Assert.Equal(Minim, left.MaxBy(l => l.Value).Key);
        }
    }

    /// <summary>Ruling C204 twelfth amendment: a triad of a crotchet is not altered, one of a minim is; and of a held
    /// triad no part shorter than a minim.</summary>
    [Fact]
    public void AnAlteredTriad_LastsAMinimOrLonger()
    {
        var kinds = Shares(20, "minor, then major on the same root", "major, then major a major third up");
        int minims = 0, held = 0;
        for (int seed = 1; seed <= 40; seed++)
        {
            // C major, E minor, A minor.
            List<IReadOnlyList<VoiceEvent>> Through(long length) => Chords(Chord(Semibreve, 72, 67, 64, 48), Chord(length, 71, 67, 64, 52), Chord(Semibreve, 72, 69, 64, 57));
            Assert.Empty(ChromaticTriadWriting.Write(Through(Crotchet), None, Plain, kinds, seed, Semibreve).Altered);
            minims += ChromaticTriadWriting.Write(Through(Minim), None, Plain, kinds, seed, Semibreve).Altered.Count;
            // D minor held for three crotchets, G major.
            var (_, parts) = ChromaticTriadWriting.Write(Chords(Chord(Minim + Crotchet, 69, 65, 62, 50), Chord(Semibreve, 67, 67, 59, 55)), None, Plain, kinds, seed, Semibreve);
            Assert.All(parts, p => Assert.True(p.End - p.Start >= Minim, $"seed {seed}: {(p.End - p.Start) / (double)Crotchet:0.#} crotchets"));
            held += parts.Count;
        }
        Assert.True(minims >= 40 && held > 0, $"{minims} of a minim, {held} of the held triad");
    }

    [Fact]
    public void ALineThatSoundsWithTheVoices_IsNotAltered_AndNeitherIsTheDegreeItSings()
    {
        // The given melody holds the G of E minor: no voice sings a G sharp against it.
        var voices = Chords(Chord(Semibreve, 72, 67, 64), Chord(2 * Semibreve, 71, 67, 64), Chord(Semibreve, 72, 69, 64));
        var given = Chords(Chord(Semibreve, 60), Chord(2 * Semibreve, 55), Chord(Semibreve, 57));
        var (made, altered) = ChromaticTriadWriting.Write(voices, given, Plain, Shares(20, "minor, then major on the same root", "major, then major a major third up"), 1, Semibreve);
        Assert.Empty(altered);
        Assert.Equal(voices.SelectMany(v => v), made.SelectMany(v => v));
    }

    [Fact]
    public void AnEntryThatHoldsAnAlteredNote_IsToldAsNotSungAsPlanned()
    {
        var entry = CounterpointNoteRole.Make(entry: new ImitationEntryTag(1, 0, 2, 0, ImitationEntryState.Realized, true, false, default));
        var voices = Chords((Semibreve, new[] { 72, 67, 64, 48 }, entry), Chord(Semibreve, 71, 67, 64, 52), Chord(Semibreve, 72, 69, 64, 57));
        voices[1] = new[] { new VoiceEvent(0, Semibreve, 67, entry), new VoiceEvent(Semibreve, Semibreve, 67, entry), new VoiceEvent(2 * Semibreve, Semibreve, 69) };
        var (made, altered) = ChromaticTriadWriting.Write(voices, None, Plain, Shares(6, "major, then major a major third up"), 1, Semibreve);
        Assert.Single(altered);
        Assert.Equal(new[] { 67, 68, 69 }, made[1].Select(e => e.Pitch));
        foreach (int i in new[] { 0, 1 }) Assert.Equal(ImitationEntryState.Unrealized, CounterpointNoteRole.Read(made[1][i].Role)!.Value.Entry!.Value.State);
        Assert.Equal(ImitationEntryState.Realized, CounterpointNoteRole.Read(made[0][0].Role)!.Value.Entry!.Value.State);
    }

    // ── A longer piece ───────────────────────────────────────────────────────────

    /// <summary>Triads of the plain scale one after another, each a semibreve or two, the upper three voices led to
    /// the nearest tones.</summary>
    private static List<IReadOnlyList<VoiceEvent>> Piece(int seed, int count)
    {
        var random = new Random(seed);
        var lines = Enumerable.Range(0, 4).Select(_ => new List<VoiceEvent>()).ToList();
        int[] roots = { 0, 2, 4, 5, 7, 9 };
        int[] upper = { 72, 67, 64 };
        long at = 0; int root = 0;
        for (int k = 0; k < count; k++)
        {
            int[] tones = { root, Plain.First(p => (p - root + 12) % 12 is 3 or 4), (root + 7) % 12 };
            var best = new[] { (0, 1, 2), (0, 2, 1), (1, 0, 2), (1, 2, 0), (2, 0, 1), (2, 1, 0) }
                .Select(o => new[] { Near(upper[0], tones[o.Item1]), Near(upper[1], tones[o.Item2]), Near(upper[2], tones[o.Item3]) })
                .MinBy(p => p.Zip(upper, (a, b) => Math.Abs(a - b)).Sum())!;
            long length = random.Next(3) == 0 ? 2 * Semibreve : Semibreve;
            for (int v = 0; v < 3; v++) lines[v].Add(new VoiceEvent(at, length, best[v]));
            lines[3].Add(new VoiceEvent(at, length, 48 + root - (root > 7 ? 12 : 0)));
            upper = best; at += length;
            int next; do next = roots[random.Next(roots.Length)]; while (next == root);
            root = next;
        }
        return lines.Select(l => (IReadOnlyList<VoiceEvent>)l).ToList();
        static int Near(int pitch, int tone) => Enumerable.Range(56, 24).Where(p => p % 12 == tone).MinBy(p => Math.Abs(p - pitch));
    }

    private static int Parallels(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices)
    {
        int count = 0;
        for (int a = 0; a < voices.Count; a++)
            for (int b = a + 1; b < voices.Count; b++)
                foreach (long at in voices[a].Skip(1).Select(e => e.StartChronons).Intersect(voices[b].Skip(1).Select(e => e.StartChronons)))
                {
                    int Before(int v) => voices[v].Last(e => e.StartChronons < at).Pitch;
                    int Now(int v) => voices[v].First(e => e.StartChronons == at).Pitch;
                    int was = Math.Abs(Before(a) - Before(b)) % 12, now = Math.Abs(Now(a) - Now(b)) % 12;
                    if (was == now && now is 0 or 7 && was is 0 or 7 && was == now && Before(a) != Now(a) && Math.Sign(Now(a) - Before(a)) == Math.Sign(Now(b) - Before(b))) count++;
                }
        return count;
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)]
    public void ALongerPiece_HoldsMoreChromaticSuccessions_EveryTriadStillATriad_AndNoNewParallels(int seed)
    {
        var voices = Piece(seed, 60);
        var (made, altered) = ChromaticTriadWriting.Write(voices, None, Plain, new ChromaticShares(7, ChromaticSuccessions.Gesualdos), seed, Semibreve);
        Assert.True(altered.Count >= 6, $"only {altered.Count} triads were altered");
        // Every altered triad lasts a minim or longer, and so does every altered note: none is divided again afterwards.
        Assert.All(altered, a => Assert.True(a.End - a.Start >= Minim));
        Assert.All(made.SelectMany(v => v).Where(e => !Plain.Contains(e.Pitch % 12)), e => Assert.True(e.LengthChronons >= Minim));

        static int Chromatic(IReadOnlyList<IReadOnlyList<VoiceEvent>> lines)
        {
            var triads = ChromaticTriadWriting.Triads(lines, Plain);
            return Enumerable.Range(1, triads.Count - 1).Count(i => triads[i].Follows
                && new ChromaticSuccession(triads[i - 1].Major, (triads[i].Root - triads[i - 1].Root + 12) % 12, triads[i].Major).IsChromatic);
        }
        Assert.Equal(0, Chromatic(voices));
        double crotchets = voices[0].Sum(e => e.LengthChronons) / (double)Crotchet;
        Assert.InRange(100 * Chromatic(made) / crotchets, 3, 12);

        Assert.True(Parallels(made) <= Parallels(voices), $"{Parallels(made)} parallels, {Parallels(voices)} as composed");
        for (int v = 0; v < 4; v++)
        {
            // The voice lasts as long as before with no gap, and every note keeps its letter.
            Assert.Equal(voices[v].Sum(e => e.LengthChronons), made[v].Sum(e => e.LengthChronons));
            for (int i = 1; i < made[v].Count; i++) Assert.Equal(made[v][i - 1].StartChronons + made[v][i - 1].LengthChronons, made[v][i].StartChronons);
            foreach (var e in made[v])
            {
                var was = voices[v].Last(w => w.StartChronons <= e.StartChronons);
                Assert.True(Math.Abs(e.Pitch - was.Pitch) <= 1);
                Assert.True(e.LengthChronons >= Crotchet);
            }
        }
        // Every sonority is a major or a minor triad still.
        foreach (long at in made.SelectMany(v => v).Select(e => e.StartChronons).Distinct())
        {
            var tones = made.Select(v => v.Last(e => e.StartChronons <= at).Pitch % 12).Distinct().ToList();
            Assert.Contains(Enumerable.Range(0, 24), k => tones.All(t => (t - k % 12 + 12) % 12 is var up && (up == 0 || up == 7 || up == (k < 12 ? 4 : 3))));
        }
        // The same seed makes the same piece again.
        var again = ChromaticTriadWriting.Write(voices, None, Plain, new ChromaticShares(7, ChromaticSuccessions.Gesualdos), seed, Semibreve);
        Assert.Equal(made.SelectMany(v => v), again.Voices.SelectMany(v => v));
        Assert.Equal(altered, again.Altered);
    }

    // ── Half-step slides (ruling C204 seventeenth amendment, 2026-12-27) ─────────

    /// <summary>Slides into that triad alone, and the chromatic successions they make.</summary>
    private static ChromaticShares Sliding(string into, params string[] kinds)
        => Shares(20, kinds) with { SlidesPer100Crotchets = 12, Slides = new Dictionary<string, double> { [into] = 1 } };

    /// <summary>The same with no slides asked for: the places stay as composed.</summary>
    private static void WithoutSlidesNothingIsAltered(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, ChromaticShares shares)
        => Assert.Empty(ChromaticTriadWriting.Write(voices, None, Plain, shares with { SlidesPer100Crotchets = 0 }, 1, Semibreve).Altered);

    /// <summary>His definition, counted from the notes: two voices move a semitone the same way at one moment from tones
    /// of the mode, and one of them alone leaves it.</summary>
    private static List<(long At, int[] Arrived)> Slides(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices)
    {
        var found = new List<(long, int[])>();
        foreach (long at in voices.SelectMany(v => v).Select(e => e.StartChronons).Distinct().Where(t => t > 0).OrderBy(t => t))
        {
            var moves = voices.Select(v => (Was: v.Where(e => e.StartChronons + e.LengthChronons == at).Select(e => (int?)e.Pitch).LastOrDefault(), Is: v.Where(e => e.StartChronons == at).Select(e => (int?)e.Pitch).FirstOrDefault()))
                .Where(m => m.Was is int was && m.Is is int now && Math.Abs(now - was) == 1 && Plain.Contains(was % 12)).Select(m => (By: m.Is!.Value - m.Was!.Value, Stays: Plain.Contains(m.Is!.Value % 12))).ToList();
            if (moves.Any(a => a.Stays && moves.Any(b => !b.Stays && b.By == a.By)))
                found.Add((at, voices.Select(v => v.Last(e => e.StartChronons <= at).Pitch % 12).Distinct().Order().ToArray()));
        }
        return found;
    }

    /// <summary>A minor, G major, E minor: G major becomes B major, E falling to D sharp while C falls to B.</summary>
    [Fact]
    public void TwoVoicesSlideIntoBMajor_ThoughTheTriadComposedThereIsAnother()
    {
        var voices = Chords(Chord(Semibreve, 72, 69, 64, 45), Chord(Semibreve, 71, 67, 62, 47), Chord(Semibreve, 71, 67, 64, 52));
        var shares = Sliding("B major", "minor, then major a whole tone up", "major, then minor a fourth up");
        WithoutSlidesNothingIsAltered(voices, shares);
        var (made, altered) = ChromaticTriadWriting.Write(voices, None, Plain, shares, 1, Semibreve);
        var one = Assert.Single(altered);
        Assert.Equal((7, 11, true), (one.RootBefore, one.RootAfter, one.MajorAfter));
        Assert.Equal(new[] { 72, 71, 71 }, made[0].Select(e => e.Pitch));
        Assert.Equal(new[] { 69, 66, 67 }, made[1].Select(e => e.Pitch));
        Assert.Equal(new[] { 64, 63, 64 }, made[2].Select(e => e.Pitch));
        Assert.Equal(new[] { 45, 47, 52 }, made[3].Select(e => e.Pitch));
        Assert.Equal(new[] { 3, 6, 11 }, Assert.Single(Slides(made)).Arrived);
    }

    /// <summary>E minor, F major, D minor: F major becomes C sharp major, G rising to G sharp while E rises to E sharp,
    /// which is the F of the mode.</summary>
    [Fact]
    public void TwoVoicesSlideIntoCSharpMajor_TheESharpBeingTheFOfTheMode()
    {
        var voices = Chords(Chord(Semibreve, 71, 67, 64), Chord(Semibreve, 72, 69, 65), Chord(Semibreve, 74, 69, 62));
        var shares = Sliding("C sharp major", "minor, then major a minor third down", "major, then minor a semitone up");
        WithoutSlidesNothingIsAltered(voices, shares);
        var (made, altered) = ChromaticTriadWriting.Write(voices, None, Plain, shares, 1, Semibreve);
        Assert.Equal((1, true), (Assert.Single(altered).RootAfter, altered[0].MajorAfter));
        Assert.Equal(new[] { 71, 73, 74 }, made[0].Select(e => e.Pitch));
        Assert.Equal(new[] { 67, 68, 69 }, made[1].Select(e => e.Pitch));
        Assert.Equal(new[] { 64, 65, 62 }, made[2].Select(e => e.Pitch));
        Assert.Equal(new[] { 1, 5, 8 }, Assert.Single(Slides(made)).Arrived);
    }

    /// <summary>A held A minor becomes B major while it is held: the third voice leaves A by a whole tone or a third.</summary>
    [Fact]
    public void AHeldTriad_SlidesIntoAnotherWhileItIsHeld()
    {
        var voices = Chords(Chord(2 * Semibreve, 72, 64, 57), Chord(Semibreve, 71, 64, 52));
        var shares = Sliding("B major", "minor, then major a whole tone up", "major, then minor a fourth up");
        WithoutSlidesNothingIsAltered(voices, shares);
        for (int seed = 1; seed <= 10; seed++)
        {
            var (made, altered) = ChromaticTriadWriting.Write(voices, None, Plain, shares, seed, Semibreve);
            Assert.Equal((9, 11, true), (Assert.Single(altered).RootBefore, altered[0].RootAfter, altered[0].MajorAfter));
            Assert.True(altered[0].End - altered[0].Start >= Minim);
            Assert.Equal(new[] { 72, 71, 71 }, made[0].Select(e => e.Pitch));
            Assert.Equal(new[] { 64, 63, 64 }, made[1].Select(e => e.Pitch));
            Assert.Contains(made[2][1].Pitch, new[] { 59, 54 });
            Assert.Single(Slides(made));
        }
    }

    /// <summary>F major, E minor, A minor: the G sharp that makes E major also makes a slide (A to G sharp, F to E). Where
    /// slides are sought and none into E major is wanted, it is not written.</summary>
    [Fact]
    public void ASlideThatIsNotWanted_IsAvoided()
    {
        var voices = Chords(Chord(Semibreve, 72, 69, 65), Chord(Semibreve, 71, 67, 64), Chord(Semibreve, 72, 69, 64));
        var kinds = Shares(9, "major, then major a semitone down");
        var plain = ChromaticTriadWriting.Write(voices, None, Plain, kinds, 1, Semibreve);
        Assert.Equal((4, true), (Assert.Single(plain.Altered).RootAfter, plain.Altered[0].MajorAfter));
        Assert.Single(Slides(plain.Voices));
        Assert.Empty(ChromaticTriadWriting.Write(voices, None, Plain, kinds with { SlidesPer100Crotchets = 5, Slides = new Dictionary<string, double> { ["B major"] = 1 } }, 1, Semibreve).Altered);
        Assert.Single(ChromaticTriadWriting.Write(voices, None, Plain, kinds with { SlidesPer100Crotchets = 12, Slides = new Dictionary<string, double> { ["E major"] = 1 } }, 1, Semibreve).Altered);
    }

    [Fact]
    public void WithNoSlidesAskedFor_ThePieceIsAsItIsWithoutThem()
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            var voices = Piece(seed, 60);
            var shares = new ChromaticShares(7, ChromaticSuccessions.Gesualdos);
            var without = ChromaticTriadWriting.Write(voices, None, Plain, shares, seed, Semibreve);
            foreach (var none in new[] { shares with { Slides = AlteredTriads.GesualdosSlides }, shares with { SlidesPer100Crotchets = 0.8, Slides = AlteredTriads.NoSlides } })
            {
                var (made, altered) = ChromaticTriadWriting.Write(voices, None, Plain, none, seed, Semibreve);
                Assert.Equal(without.Altered, altered);
                Assert.Equal(without.Voices.SelectMany(v => v), made.SelectMany(v => v));
            }
        }
    }

    [Fact]
    public void ALongerPiece_HoldsMoreSlidesIntoDistantTriads_EveryTriadStillATriad_AndNoNewParallels()
    {
        int with = 0, without = 0;
        for (int seed = 1; seed <= 12; seed++)
        {
            var voices = Piece(seed, 60);
            var shares = new ChromaticShares(7, ChromaticSuccessions.Gesualdos);
            var (made, altered) = ChromaticTriadWriting.Write(voices, None, Plain, shares with { SlidesPer100Crotchets = 3, Slides = new Dictionary<string, double> { ["B major"] = 1, ["C sharp major"] = 1 } }, seed, Semibreve);
            static int Distant(IReadOnlyList<IReadOnlyList<VoiceEvent>> lines) => Slides(lines).Count(s => s.Arrived.SequenceEqual(new[] { 3, 6, 11 }) || s.Arrived.SequenceEqual(new[] { 1, 5, 8 }));
            with += Distant(made); without += Distant(ChromaticTriadWriting.Write(voices, None, Plain, shares, seed, Semibreve).Voices);

            Assert.All(altered, a => Assert.True(a.End - a.Start >= Minim));
            Assert.True(Parallels(made) <= Parallels(voices), $"seed {seed}: {Parallels(made)} parallels, {Parallels(voices)} as composed");
            for (int v = 0; v < 4; v++)
            {
                Assert.Equal(voices[v].Sum(e => e.LengthChronons), made[v].Sum(e => e.LengthChronons));
                for (int i = 1; i < made[v].Count; i++) Assert.Equal(made[v][i - 1].StartChronons + made[v][i - 1].LengthChronons, made[v][i].StartChronons);
                Assert.True(made[v].Min(e => e.Pitch) >= voices[v].Min(e => e.Pitch) - 1 && made[v].Max(e => e.Pitch) <= voices[v].Max(e => e.Pitch));
            }
            foreach (long at in made.SelectMany(v => v).Select(e => e.StartChronons).Distinct())
            {
                var tones = made.Select(v => v.Last(e => e.StartChronons <= at).Pitch % 12).Distinct().ToList();
                Assert.Contains(Enumerable.Range(0, 24), k => tones.All(t => (t - k % 12 + 12) % 12 is var up && (up == 0 || up == 7 || up == (k < 12 ? 4 : 3))));
            }
        }
        Assert.True(with >= without + 12, $"{with} slides into B major and C sharp major where they are asked for, {without} where they are not");
    }

    [Fact]
    public void EveryTriadSlidInto_IsAmongTheTriadsThatAreMade()
    {
        Assert.Equal(7, AlteredTriads.GesualdosSlides.Count);
        Assert.All(AlteredTriads.GesualdosSlides.Keys, k => { AlteredTriads.Read(k); Assert.True(AlteredTriads.Gesualdos[k] > 0, k); });
        Assert.All(AlteredTriads.NoSlides.Values, w => Assert.Equal(0, w));
    }

    [Fact]
    public void WhereTheNoteValuesWillBeHalved_NoPartOfADividedNoteIsShorterThanAMinimAsComposed()
    {
        var voices = Piece(9, 60);
        long end = voices[0].Sum(e => e.LengthChronons);
        var (made, altered) = ChromaticTriadWriting.Write(voices, None, Plain, new ChromaticShares(12, ChromaticSuccessions.Gesualdos), 9, Semibreve, new[] { new SoundingPart(0, end, end / 2) });
        Assert.NotEmpty(altered);
        Assert.All(made.SelectMany(v => v), e => Assert.True(e.LengthChronons >= Minim, Sung(new[] { e })));
    }
}
