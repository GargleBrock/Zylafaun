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

/// <summary>Ruling C204 fifteenth amendment (2026-12-27): the paces of a piece's sections, slow, in crotchets and
/// with quavers, and the passing notes joined where a section goes in crotchets.</summary>
public class SectionPacesTests
{
    private static readonly long Bar = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly long Minim = Bar / 2, Crotchet = Bar / 4;
    private static readonly int[] Plain = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly IReadOnlyList<VoiceEvent>[] None = Array.Empty<IReadOnlyList<VoiceEvent>>();

    private static VoiceEvent Note(long start, long length, int pitch) => new(start, length, pitch);

    private static List<IReadOnlyList<VoiceEvent>> Minims(int measures)
        => new[] { 64, 60 }.Select(p => (IReadOnlyList<VoiceEvent>)Enumerable.Range(0, 2 * measures).Select(i => Note(i * Minim, Minim, p)).ToList()).ToList();

    private static List<(long Start, long End)> Sections(int count, int measures)
        => Enumerable.Range(0, count).Select(i => (i * measures * Bar, (i + 1) * measures * Bar)).ToList();

    private static List<PacedSection> Chosen(SectionPaceShares shares, long seed, int count = 15, int measures = 6, bool mayBeHalved = true)
        => SectionPaces.Choose(Minims(count * measures), Sections(count, measures), Plain, shares, seed, Bar, count * measures * Bar, mayBeHalved);

    // ── The paces chosen ─────────────────────────────────────────────────────────

    [Fact]
    public void ThePiecesTime_IsDividedAsTheSharesAsk_AsItSounds()
    {
        for (long seed = 1; seed <= 40; seed++)
        {
            var paces = Chosen(new SectionPaceShares(35, 29, 36, 0.6, 0.61, 6), seed);
            var time = new double[3];
            foreach (var p in paces)
            {
                Assert.Equal(p.Pace != SectionPace.Slow, p.Halved is not null);
                double measures = (p.End - p.Start) / (p.Halved is null ? 1.0 : 2.0);
                // Minims at half their value sound as crotchets; a part of the measures is given quick notes.
                double quick = p.Pace == SectionPace.WithQuavers ? SectionPaces.GivenAQuickNote : 0;
                time[(int)SectionPace.WithQuavers] += quick * measures;
                time[(int)(p.Pace == SectionPace.Slow ? SectionPace.Slow : SectionPace.InCrotchets)] += (1 - quick) * measures;
            }
            Assert.InRange(time[0] / time.Sum(), 0.25, 0.45);
            Assert.InRange(time[1] / time.Sum(), 0.19, 0.39);
            Assert.InRange(time[2] / time.Sum(), 0.26, 0.46);
            // Fourteen joins, six in ten of them a change of pace, and the last measures slow.
            Assert.InRange(Enumerable.Range(1, 14).Count(i => paces[i].Pace != paces[i - 1].Pace), 6, 11);
            Assert.Equal(SectionPace.Slow, paces[^1].Pace);
        }
    }

    [Fact]
    public void AsManyPiecesBeginSlow_AsTheShareAsks_AndTheSameSeedGivesTheSamePaces()
    {
        int Slow(double share) => Enumerable.Range(1, 200).Count(seed => Chosen(new SectionPaceShares(35, 29, 36, 0.6, share, 6), seed)[0].Pace == SectionPace.Slow);
        Assert.Equal(200, Slow(1));
        Assert.Equal(0, Slow(0));
        Assert.InRange(Slow(0.61), 100, 144);
        var shares = new SectionPaceShares(35, 29, 36, 0.6, 0.61, 6);
        Assert.Equal(Chosen(shares, 9), Chosen(shares, 9));
    }

    /// <summary>Thirty-seventh amendment (2027-01-01): where some sections were cut longer because they are to be sung at half the
    /// note values, those are the ones given a quick pace, and the others stay slow; the piece's time is divided as before.</summary>
    [Fact]
    public void TheSectionsCutLonger_AreTheOnesSungAtHalfTheNoteValues()
    {
        bool[] longer = { false, true, false, true, true, false, true, false, true, true, false, true, false };
        var sections = new List<(long Start, long End)>();
        foreach (bool l in longer) { long at = sections.Count == 0 ? 0 : sections[^1].End; sections.Add((at, at + (l ? 12 : 6) * Bar)); }
        long end = sections[^1].End;
        (double Right, double Slow) Of(double quickFrom)
        {
            int right = 0; double slow = 0, all = 0;
            for (long seed = 1; seed <= 40; seed++)
            {
                var paces = SectionPaces.Choose(Minims((int)(end / Bar)), sections, Plain,
                    new SectionPaceShares(35, 29, 36, 0.6, 0.61, 4) { QuickFromMeasures = quickFrom }, seed, Bar, end, true);
                right += Enumerable.Range(1, longer.Length - 1).Count(i => paces[i].Pace != SectionPace.Slow == longer[i]);
                foreach (var p in paces)
                {
                    double sounds = (p.End - p.Start) / (double)Bar / (p.Halved is null ? 1 : 2);
                    all += sounds; if (p.Pace == SectionPace.Slow) slow += sounds;
                }
            }
            return (right / (40.0 * (longer.Length - 1)), slow / all);
        }
        var (told, toldSlow) = Of(6 * Math.Sqrt(2)); var (untold, _) = Of(0);
        Assert.True(told > 0.85 && untold < 0.75, $"{told:0.00} of the sections as they were cut, {untold:0.00} where none is told from another");
        Assert.InRange(toldSlow, 0.25, 0.55);
    }

    [Fact]
    public void SlowAlone_LeavesThePieceAsComposed_AndAPaceAtNoShareIsNotChosen()
    {
        Assert.Empty(Chosen(new SectionPaceShares(1, 0, 0, 0.6, 0.61, 6), 3));
        Assert.Empty(Chosen(default, 3));
        for (long seed = 1; seed <= 20; seed++)
        {
            Assert.DoesNotContain(Chosen(new SectionPaceShares(50, 0, 50, 0.6, 0.61, 6), seed), p => p.Pace == SectionPace.InCrotchets);
            Assert.DoesNotContain(Chosen(new SectionPaceShares(50, 50, 0, 0.6, 0.61, 6), seed), p => p.Pace == SectionPace.WithQuavers);
        }
    }

    [Fact]
    public void APieceWhoseLengthIsGiven_IsNotHalved_AndHasNoSectionInCrotchets()
    {
        for (long seed = 1; seed <= 20; seed++)
        {
            var paces = Chosen(new SectionPaceShares(35, 29, 36, 0.6, 0.61, 6), seed, mayBeHalved: false);
            Assert.All(paces, p => Assert.Null(p.Halved));
            Assert.DoesNotContain(paces, p => p.Pace == SectionPace.InCrotchets);
            Assert.Contains(paces, p => p.Pace == SectionPace.WithQuavers);
        }
    }

    /// <summary>Every second section holds crotchets of a soggetto's entry, which are not joined and at half
    /// their value would sound as quavers.</summary>
    [Fact]
    public void WhereNoQuaversAreWanted_ASectionWhoseCrotchetsCannotBeJoined_StaysAsComposed()
    {
        var entry = CounterpointNoteRole.Make(entry: new ImitationEntryTag(1, 0, 2, 0, ImitationEntryState.Realized, true, false, default));
        var sections = Sections(10, 6);
        var voices = Minims(60);
        voices[0] = Enumerable.Range(0, 60).SelectMany(m => m / 6 % 2 == 0
            ? new[] { Note(m * Bar, Minim, 64), Note(m * Bar + Minim, Minim, 64) }
            : new[] { new VoiceEvent(m * Bar, Crotchet, 64, entry), new VoiceEvent(m * Bar + Crotchet, Crotchet, 65, entry), new VoiceEvent(m * Bar + Minim, Minim, 64, entry) }).ToList();
        for (long seed = 1; seed <= 20; seed++)
        {
            var paces = SectionPaces.Choose(voices, sections, Plain, new SectionPaceShares(0, 100, 0, 1, 0, 0), seed, Bar, 60 * Bar, true);
            Assert.Equal(Enumerable.Range(0, 10).Select(i => i % 2 == 0 ? SectionPace.InCrotchets : SectionPace.Slow), paces.Select(p => p.Pace));
        }
    }

    // ── The passing notes joined ─────────────────────────────────────────────────

    private static string Joined(IReadOnlyList<VoiceEvent> line, IReadOnlyList<VoiceEvent> other)
    {
        var (made, _) = PassingNotesJoined.Write(new[] { line, other }, None, new[] { (0L, 4 * Bar) }, Bar);
        Assert.Equal(line.Sum(e => e.LengthChronons), made[0].Sum(e => e.LengthChronons));
        Assert.Equal(other, made[1]);
        return string.Join(" ", made[0].Select(e => $"{e.Pitch}:{(double)e.LengthChronons / Crotchet:0.#}"));
    }

    [Fact]
    public void ACrotchetThatPasses_IsJoinedToTheNoteBeforeIt()
        // E, D, C over a held C: the D is joined to the E.
        => Assert.Equal("64:2 60:2", Joined(new[] { Note(0, Crotchet, 64), Note(Crotchet, Crotchet, 62), Note(Minim, Minim, 60) }, new[] { Note(0, Bar, 48) }));

    [Fact]
    public void WhereTheNoteBeforeCannotBeHeld_TheCrotchetIsSungInItsPlace_OrBothStay()
    {
        // C goes down to B while the other voice goes from A to G: the C cannot be held over G's fourth
        // below, and the B, which would make a second with the A, cannot take its place.
        var line = new[] { Note(0, Crotchet, 60), Note(Crotchet, Crotchet, 59), Note(Minim, Minim, 60) };
        Assert.Equal("60:1 59:1 60:2", Joined(line, new[] { Note(0, Crotchet, 57), Note(Crotchet, 3 * Crotchet, 55) }));
        // D over F, then the E over C: the D would be a second above the C; the E makes a seventh with the F.
        // Over A and then C the E takes the place of the D.
        var up = new[] { Note(0, Crotchet, 62), Note(Crotchet, Crotchet, 64), Note(Minim, Minim, 65) };
        Assert.Equal("64:2 65:2", Joined(up, new[] { Note(0, Crotchet, 57), Note(Crotchet, 3 * Crotchet, 48) }));
    }

    [Fact]
    public void ANoteOfACadence_AndANoteOutsideTheSectionsInCrotchets_StayAsComposed()
    {
        var other = new[] { Note(0, Bar, 48) };
        var cadence = new[] { Note(0, Crotchet, 64), new VoiceEvent(Crotchet, Crotchet, 62, CounterpointNoteRole.Make(cadence: CadenceRole.Altizans)), Note(Minim, Minim, 60) };
        Assert.Equal("64:1 62:1 60:2", Joined(cadence, other));
        var line = new[] { Note(0, Crotchet, 64), Note(Crotchet, Crotchet, 62), Note(Minim, Minim, 60) };
        var (made, joined) = PassingNotesJoined.Write(new[] { line, other }, None, new[] { (Bar, 4 * Bar) }, Bar);
        Assert.Equal(0, joined);
        Assert.Equal(line, made[0]);
    }

    // ── The altered triads ───────────────────────────────────────────────────────

    [Fact]
    public void EveryTriadOfGesualdos_IsRead_AndItsNamesAreInTheOtherStylesToo()
    {
        Assert.Equal(14, AlteredTriads.Gesualdos.Count);
        Assert.Equal((2, true), AlteredTriads.Read("D major"));
        Assert.Equal((6, false), AlteredTriads.Read("F sharp minor"));
        foreach (string name in AlteredTriads.Gesualdos.Keys) AlteredTriads.Read(name);
        Assert.Equal(14, AlteredTriads.Gesualdos.Keys.Select(AlteredTriads.Read).Distinct().Count());
        Assert.Equal(AlteredTriads.Gesualdos.Keys, AlteredTriads.NoneCounted.Keys);
        Assert.All(AlteredTriads.NoneCounted.Values, w => Assert.Equal(0, w));
        foreach (string wrong in new[] { "D", "H major", "D diminished", "" }) Assert.Throws<ArgumentException>(() => AlteredTriads.Read(wrong));
    }

    /// <summary>C major, E minor, A minor, as in <see cref="ChromaticTriadWritingTests"/>: E minor becomes E major, and
    /// does not where E major, or the length, or the slow music has weight 0.</summary>
    [Fact]
    public void ATriad_ALength_AndAPace_AtNoWeight_AreNotMade()
    {
        var voices = new[] { new[] { 72, 71, 72 }, new[] { 67, 67, 69 }, new[] { 64, 64, 64 }, new[] { 48, 52, 57 } }
            .Select(l => (IReadOnlyList<VoiceEvent>)l.Select((p, i) => Note(i * Bar, Bar, p)).ToList()).ToList();
        var kinds = new Dictionary<string, double> { ["major, then major a major third up"] = 1 };
        int Altered(IReadOnlyDictionary<string, double>? triads = null, IReadOnlyDictionary<string, double>? first = null, IReadOnlyDictionary<string, double>? second = null, IReadOnlyDictionary<string, double>? pace = null)
            => ChromaticTriadWriting.Write(voices, None, Plain, new ChromaticShares(6, kinds, triads, first, second, pace), 1, Bar).Altered.Count;
        static IReadOnlyDictionary<string, double> Without(IReadOnlyDictionary<string, double> table, params string[] names) => table.ToDictionary(e => e.Key, e => names.Contains(e.Key) ? 0 : e.Value);
        Assert.Equal(1, Altered());
        Assert.Equal(1, Altered(AlteredTriads.Gesualdos, AlteredTriads.GesualdosFirstLengths, AlteredTriads.GesualdosSecondLengths, AlteredTriads.GesualdosByPace));
        Assert.Equal(0, Altered(triads: Without(AlteredTriads.Gesualdos, "E major")));
        Assert.Equal(1, Altered(triads: Without(AlteredTriads.Gesualdos, "D major")));
        Assert.Equal(0, Altered(triads: AlteredTriads.NoneCounted));
        Assert.Equal(0, Altered(first: Without(AlteredTriads.LengthsAlike, AlteredTriads.Lengths.ToArray())));
        Assert.Equal(0, Altered(second: Without(AlteredTriads.LengthsAlike, AlteredTriads.Lengths.ToArray())));
        Assert.Equal(0, Altered(pace: Without(AlteredTriads.PacesAlike, "Slow music")));
        Assert.Equal(1, Altered(pace: Without(AlteredTriads.PacesAlike, "Quick music")));
    }
}
