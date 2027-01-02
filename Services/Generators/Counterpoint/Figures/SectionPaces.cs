using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C204, fifteenth amendment (2026-12-27): SLOW AND QUICK SECTIONS, at his "we also need to
// control the interspersing of slow sections or sections without quavers and those that do."
//
// Gesualdo's music goes at three paces. Measured bar by bar in the 44 madrigals of Books V and VI:
// 35 in 100 bars are SLOW (minims and longer notes), 29 go IN CROTCHETS and hold no quick note, 36 have
// QUAVERS or shorter notes; 61 in 100 madrigals begin slow. Until this amendment each section of the
// program's pieces was drawn for itself: 41, 14 and 46 bars in 100, and 9 in 100 pieces began slow.
//
// Now the paces of the piece's sections are chosen together, for the whole piece:
//
//   SLOW          the section as composed; nothing is written into it. Mostly minims and longer notes; some of its
//                 measures hold crotchets.
//   IN CROTCHETS  the section sung at half the note values (HalvedSections), and the composed crotchets
//                 that pass between two notes, which would sound as quavers, joined to the note
//                 before them (PassingNotesJoined).
//   WITH QUAVERS  the section sung at half the note values, with the runs and the groups of quick notes
//                 written into it. A section that cannot be halved takes them at the composed values.
//
// In a section sung at half the note values some crotchets cannot be joined, those of a soggetto's
// entry and of a cadence first of all, and sound as quavers. So the measures of every section are
// counted as they would sound at each of the three paces, and the plan is chosen by that count:
// a section whose quavers cannot be taken out is left at the composed values where none are wanted.
//
// A section that cannot be halved is never in crotchets, and the close of the piece is slow.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>How fast a section goes.</summary>
public enum SectionPace { Slow, InCrotchets, WithQuavers }

/// <summary>What the paces of a piece are to be.</summary>
/// <param name="Slow">The part of the piece's time that is slow, against the two others.</param>
/// <param name="InCrotchets">The part that goes in crotchets.</param>
/// <param name="WithQuavers">The part that has quavers.</param>
/// <param name="ChangeShare">Of the places where one section ends and the next begins, the share at which the pace changes.</param>
/// <param name="BeginsSlowShare">The share of the pieces whose first section is slow.</param>
/// <param name="SlowMeasuresAtTheEnd">The last measures of the piece, all of them slow.</param>
public readonly record struct SectionPaceShares(double Slow, double InCrotchets, double WithQuavers, double ChangeShare, double BeginsSlowShare, int SlowMeasuresAtTheEnd)
{
    public bool Any => InCrotchets > 0 || WithQuavers > 0;

    /// <summary>From which composed length, in measures, a section was cut longer because it is to be sung at half the note
    /// values (ruling C204, thirty-seventh amendment). 0: no section was.</summary>
    public double QuickFromMeasures { get; init; }

    internal double Of(SectionPace pace) => Math.Max(0, pace switch { SectionPace.Slow => Slow, SectionPace.InCrotchets => InCrotchets, _ => WithQuavers });
}

/// <summary>A section of the piece, its pace, and the part of it sung at half the note values (none: the
/// section keeps the composed values).</summary>
public readonly record struct PacedSection(long Start, long End, SectionPace Pace, (long Start, long End)? Halved);

/// <summary>Chooses the pace of every section of a piece.</summary>
public static class SectionPaces
{
    private const int Beginnings = 60, ChangesTried = 40;

    /// <summary>In a section with quavers, of the measures without a composed quick note, the part that
    /// has one when the runs and the groups are written. Fitted in 352 pieces until the paces came out as asked.</summary>
    internal const double GivenAQuickNote = 0.75;

    /// <summary>The names of the paces, in the order of <see cref="SectionPace"/>.</summary>
    public static readonly string[] Names = { "Slow", "In crotchets", "With quavers" };

    /// <summary>The shares as the technique holds them, by name.</summary>
    public static IReadOnlyDictionary<string, double> Table(double slow, double inCrotchets, double withQuavers)
        => new Dictionary<string, double>(StringComparer.Ordinal) { [Names[0]] = slow, [Names[1]] = inCrotchets, [Names[2]] = withQuavers };

    /// <summary>The piece as composed.</summary>
    public static readonly IReadOnlyDictionary<string, double> AsComposed = Table(1, 0, 0);

    /// <summary>The piece's sections with their paces, in order; none where the shares ask for nothing
    /// but the piece as composed. <paramref name="mayBeHalved"/>: whether sections may be sung at half
    /// the note values (not where the piece's length is given, nor where other lines sound with
    /// these voices). <paramref name="fullStops"/>: the held chords and the rests that will be shorter than composed.</summary>
    public static List<PacedSection> Choose(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<(long Start, long End)> sections,
        IReadOnlyCollection<int> modePitchClasses, SectionPaceShares shares, long seed, long semibreve, long pieceEnd, bool mayBeHalved,
        IReadOnlyList<SoundingPart>? fullStops = null)
    {
        if (!shares.Any || sections.Count == 0) return new();
        int count = sections.Count;
        var parts = new (long Start, long End)?[count];
        long taken = 0;
        for (int i = 0; i < count && mayBeHalved; i++)
        {
            if (sections[i].Start < taken) continue;
            parts[i] = HalvedSections.Halvable(voices, sections[i], modePitchClasses, semibreve, pieceEnd, shares.SlowMeasuresAtTheEnd);
            if (parts[i] is { } part) taken = part.End;
        }
        long closeBegins = pieceEnd - shares.SlowMeasuresAtTheEnd * semibreve;
        bool Admits(int i, SectionPace pace) => pace switch
        {
            SectionPace.Slow => true,
            SectionPace.InCrotchets => parts[i] is not null,
            _ => parts[i] is not null || sections[i].End <= closeBegins,
        };

        // The measures of each section at each pace, as they sound: slow, in crotchets, with quick notes.
        var joined = PassingNotesJoined.Write(voices, Array.Empty<IReadOnlyList<VoiceEvent>>(), parts.OfType<(long Start, long End)>().ToList(), semibreve).Voices;
        var measures = new double[count][][];
        for (int i = 0; i < count; i++)
        {
            var (start, end) = sections[i];
            // A full stop is slow music; what it will be shorter by is not counted.
            double less = (fullStops ?? Array.Empty<SoundingPart>()).Where(p => p.Start >= start && p.End <= end).Sum(p => (p.End - p.Start - p.Length) / (double)semibreve);
            var composed = Shorter(Measures(voices, start, end, semibreve / 4), less);
            var quick = new[] { (1 - GivenAQuickNote) * composed[0], (1 - GivenAQuickNote) * composed[1], composed[2] + GivenAQuickNote * (composed[0] + composed[1]) };
            measures[i] = new[] { composed, composed, quick };
            if (parts[i] is not { } part) continue;
            var after = Shorter(Measures(voices, part.End, end, semibreve / 4), less);
            var halved = Measures(voices, part.Start, part.End, semibreve / 2);
            var inCrotchets = Measures(joined, part.Start, part.End, semibreve / 2);
            measures[i][1] = after.Zip(inCrotchets, (a, b) => a + b).ToArray();
            measures[i][2] = new[] { after[0] + (1 - GivenAQuickNote) * halved[0], after[1] + (1 - GivenAQuickNote) * halved[1], after[2] + halved[2] + GivenAQuickNote * (halved[0] + halved[1]) };
        }

        ulong state = Mixed(unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + 0x204F1UL));
        double Draw()
        {
            state = unchecked(state + 0x9E3779B97F4A7C15UL);
            return (Mixed(state) >> 11) / (double)(1UL << 53);
        }
        SectionPace[] all = { SectionPace.Slow, SectionPace.InCrotchets, SectionPace.WithQuavers };
        // The section as composed holds crotchets too: it is open where only crotchets are asked for.
        double Weight(SectionPace pace) => pace == SectionPace.Slow ? Math.Max(shares.Of(pace), shares.Of(SectionPace.InCrotchets) / 4) : shares.Of(pace);
        SectionPace Drawn(int i, SectionPace? other)
        {
            var open = all.Where(p => p != other && Weight(p) > 0 && Admits(i, p)).ToArray();
            if (open.Length == 0) return other is { } same && Admits(i, same) ? same : SectionPace.Slow;
            double at = Draw() * open.Sum(Weight);
            foreach (var pace in open) if ((at -= Weight(pace)) < 0) return pace;
            return open[^1];
        }

        // The first section's pace is drawn for the piece, and every plan tried keeps it. The plan taken
        // is the one that comes nearest to the shares and to the number of changes.
        var first = Draw() < shares.BeginsSlowShare ? SectionPace.Slow : Drawn(0, SectionPace.Slow);
        double sum = all.Sum(p => shares.Of(p));
        double Off(SectionPace[] plan)
        {
            var time = new double[3];
            int changes = 0;
            for (int i = 0; i < count; i++)
            {
                for (int k = 0; k < 3; k++) time[k] += measures[i][(int)plan[i]][k];
                if (i > 0 && plan[i] != plan[i - 1]) changes++;
            }
            double whole = time.Sum(), off = count > 1 ? 0.5 * Math.Abs(changes / (count - 1.0) - shares.ChangeShare) : 0;
            foreach (var pace in all) off += Math.Abs(time[(int)pace] / whole - shares.Of(pace) / sum);
            // The sections cut longer are the ones sung at half the note values, the others are not; the first is as drawn.
            if (shares.QuickFromMeasures > 0)
                for (int i = 1; i < count; i++)
                    if (parts[i] is not null && plan[i] != SectionPace.Slow != (sections[i].End - sections[i].Start >= shares.QuickFromMeasures * semibreve)) off += measures[i][(int)plan[i]].Sum() / whole;
            return off;
        }
        SectionPace[]? best = null;
        double least = double.MaxValue;
        for (int b = 0; b < Beginnings; b++)
        {
            var plan = new SectionPace[count];
            plan[0] = first;
            for (int i = 1; i < count; i++)
                plan[i] = Draw() >= shares.ChangeShare && Admits(i, plan[i - 1]) ? plan[i - 1] : Drawn(i, plan[i - 1]);
            double off = Off(plan);
            for (int c = 0; c < ChangesTried && count > 1; c++)
            {
                int i = 1 + (int)(Draw() * (count - 1));
                var was = plan[i];
                plan[i] = Drawn(i, was);
                double now = Off(plan);
                if (now < off) off = now; else plan[i] = was;
            }
            if (off < least) { least = off; best = plan; }
        }
        return sections.Select((s, i) => new PacedSection(s.Start, s.End, best![i], best[i] == SectionPace.Slow ? null : parts[i])).ToList();
    }

    /// <summary>Whether the seed's piece begins slow: the first draw <see cref="Choose"/> makes, known before a note is composed.</summary>
    public static bool BeginsSlow(SectionPaceShares shares, long seed)
    {
        ulong state = unchecked(Mixed(unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + 0x204F1UL)) + 0x9E3779B97F4A7C15UL);
        return !shares.Any || (Mixed(state) >> 11) / (double)(1UL << 53) < shares.BeginsSlowShare;
    }

    private static double[] Shorter(double[] measures, double less) => new[] { Math.Max(0, measures[0] - less), measures[1], measures[2] };

    /// <summary>The measures from one time to another by what the voices begin in them: slow, in crotchets
    /// (two crotchets or more, and no shorter note), with a note shorter than a crotchet.
    /// <paramref name="crotchet"/>: the composed length that sounds as a crotchet.</summary>
    private static double[] Measures(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, long from, long to, long crotchet)
    {
        long measure = 4 * crotchet;
        var kinds = new double[3];
        if (to <= from) return kinds;
        int count = (int)((to - from + measure - 1) / measure);
        var quick = new bool[count]; var crotchets = new int[count];
        foreach (var line in voices)
            foreach (var e in line)
            {
                if (e.StartChronons < from) continue;
                if (e.StartChronons >= to) break;
                int at = (int)((e.StartChronons - from) / measure);
                if (e.LengthChronons < crotchet) quick[at] = true;
                else if (e.LengthChronons < 2 * crotchet) crotchets[at]++;
            }
        for (int i = 0; i < count; i++) kinds[quick[i] ? 2 : crotchets[i] >= 2 ? 1 : 0]++;
        return kinds;
    }

    private static ulong Mixed(ulong x)
    {
        x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL); x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBUL);
        return x ^ (x >> 31);
    }
}

/// <summary>Joins the composed crotchets that pass between two notes to the note before them, so that a
/// section sung at half the note values goes in crotchets and not in quavers.</summary>
public static class PassingNotesJoined
{
    private const int Rounds = 3;

    /// <summary>The voices with the notes shorter than a minim in <paramref name="parts"/> joined where the
    /// counterpoint allows it, and how many were. A crotchet off the minim's place is joined to the
    /// note before it, which is held through it; where that note cannot be held, and is a crotchet
    /// itself, it is left out and the crotchet sung in its place. The note held agrees with every
    /// voice that sounds; no fifths or octaves in one direction and no leap of a tritone, a sixth
    /// wider than the minor or a seventh come of it. Left as composed: a note of a cadence's plan,
    /// of an imitation's entry or of a suspension.</summary>
    public static (List<IReadOnlyList<VoiceEvent>> Voices, int Joined) Write(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices,
        IReadOnlyList<IReadOnlyList<VoiceEvent>> alsoSounding, IReadOnlyList<(long Start, long End)> parts, long semibreve)
    {
        var made = voices.ToList();
        long minim = semibreve / 2;
        int joined = 0;
        for (int round = 0; round < Rounds && parts.Count > 0; round++)
        {
            int before = joined;
            for (int v = 0; v < made.Count; v++)
            {
                var others = made.Where((_, o) => o != v).Concat(alsoSounding).ToList();
                var line = made[v].ToList();
                bool changed = false;
                for (int i = 1; i < line.Count; i++)
                {
                    VoiceEvent held = line[i - 1], passing = line[i];
                    long from = passing.StartChronons, to = QuaverWriting.End(passing);
                    if (passing.LengthChronons >= minim || from % minim == 0 || to % minim != 0 || QuaverWriting.End(held) != from
                        || !Passes(passing) || !parts.Any(p => held.StartChronons >= p.Start && to <= p.End)) continue;
                    VoiceEvent? after = i + 1 < line.Count && line[i + 1].StartChronons == to ? line[i + 1] : null;
                    if (QuaverWriting.Plain(held) && Agrees(others, held.Pitch, from, to) && Sung(others, held.Pitch, after, to))
                    {
                        line[i - 1] = QuaverWriting.Placed(held, held.Pitch, held.StartChronons, to - held.StartChronons, held.Role);
                        line.RemoveAt(i--);
                        joined++; changed = true;
                    }
                    else if (held.LengthChronons < minim && held.StartChronons % minim == 0 && Passes(held) && Agrees(others, passing.Pitch, held.StartChronons, to)
                        && Sung(others, passing.Pitch, after, to) && (i < 2 || QuaverWriting.End(line[i - 2]) != held.StartChronons
                            || Sung(others, line[i - 2].Pitch, passing, held.StartChronons)))
                    {
                        line[i - 1] = QuaverWriting.Placed(passing, passing.Pitch, held.StartChronons, to - held.StartChronons, CounterpointNoteRole.Make(DissonanceRole.None));
                        line.RemoveAt(i--);
                        joined++; changed = true;
                    }
                }
                if (changed) made[v] = line;
            }
            if (joined == before) break;
        }
        return (made, joined);
    }

    /// <summary>A note that may be left out: no part in a cadence, an entry or a suspension.</summary>
    private static bool Passes(VoiceEvent note)
        => CounterpointNoteRole.Read(note.Role) is not { } role || (role.Cadence is null && role.Entry is null
            && role.Dissonance is DissonanceRole.None or DissonanceRole.PassingTone or DissonanceRole.NeighborTone or DissonanceRole.Cambiata
                or DissonanceRole.EscapeTone or DissonanceRole.Anticipation);

    /// <summary>The pitch agrees with every note the other voices sound in that time.</summary>
    private static bool Agrees(IReadOnlyList<IReadOnlyList<VoiceEvent>> others, int pitch, long from, long to)
    {
        var places = others.SelectMany(o => o).Where(e => e.StartChronons > from && e.StartChronons < to).Select(e => e.StartChronons).Append(from).Distinct();
        return places.All(at => QuaverWriting.Agrees(others, pitch, at));
    }

    /// <summary>The voice may go from that pitch to the note after it, at <paramref name="at"/>: a leap that is
    /// sung, and no fifths or octaves in one direction with another voice that moves there.</summary>
    private static bool Sung(IReadOnlyList<IReadOnlyList<VoiceEvent>> others, int pitch, VoiceEvent? after, long at)
    {
        if (after is not { } next || next.Pitch == pitch) return true;
        if (Math.Abs(next.Pitch - pitch) is not (<= 5 or 7 or 8 or 12)) return false;
        foreach (var o in others)
            if (QuaverWriting.Sounding(o, at) is { } with && with.StartChronons == at && QuaverWriting.Sounding(o, at - 1) is { } was && was.Pitch != with.Pitch
                && Math.Abs(pitch - was.Pitch) % 12 is 0 or 7 && Math.Abs(pitch - was.Pitch) % 12 == Math.Abs(next.Pitch - with.Pitch) % 12
                && Math.Sign(next.Pitch - pitch) == Math.Sign(with.Pitch - was.Pitch)) return false;
        return true;
    }
}
