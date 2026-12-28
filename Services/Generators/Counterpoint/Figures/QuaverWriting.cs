using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C204, second amendment (2026-12-24): QUAVERS IN THE WRITING TECHNIQUE, at his
// "1b. Add quavers to the writing technique."
//
// The technique By length pitch together composes in crotchets and longer notes. A quarter of
// Gesualdo's notes are quavers or shorter (Lassus 2 in 100, Palestrina 1). Measured in his 107
// five-voice madrigals, his quick notes stand in groups, 25 groups in 100 crotchets of music:
// 38 in 100 groups are two quick notes, 26 one (85 in 100 of those after a dotted crotchet),
// 16 four; inside a group 62 in 100 moves are steps and 17 the same note again. His music
// changes sharply between slow and quick: in 35 of 100 breves three or more notes are struck
// in a crotchet, in 17 fewer than one and a half; the notes outside the signature stand in
// the slow ones (17 in 100 notes there, 5 in the quick).
//
// The quavers are written into the finished piece, as ruling C200 writes the two quavers at a
// cadence's resolution: every note the piece was composed with keeps its place and its pitch,
// so what the counterpoint rests on is as it was composed. Some of the piece's SECTIONS are
// quick (SectionPaces); only there are quavers written. In a quick section, where a voice goes from one note
// to the next, the end of the first note is sung as a GROUP of quavers that leads by step to
// the second:
//
//   ONE   the last quaver of a minim or a longer note (the minim becomes a dotted crotchet):
//         the scale's note between a third, the note below or above a note sung again, or,
//         before a step down, the second note sung a quaver early.
//   TWO   a crotchet sung as two quavers, the second as under ONE; or the last crotchet of a
//         longer note sung as two quavers that lead by step to the next note.
//   FOUR  the last minim of a note sung as four quavers by step (a minim keeps its own pitch
//         as the first of the four).
//
// A crotchet that takes none of these may be sung as two quavers on its own pitch (REPEATED).
// Every draw is made for the place in time and not for the voice, so the voices that can take
// quavers at one place take them together.
//
// Inside a group every move is a step of the scale; the group is left by step (or, sung
// early, on the same note). A quaver on a crotchet's place agrees with every sounding voice.
// A quaver off it may be dissonant with a note another voice holds, at a share of its own
// (35 in 100 of his quick notes off the beat are dissonant with a sounding voice). Refused: a
// quaver dissonant with a note struck with it, fifths or octaves in one direction with
// another voice, and a crossing the composed notes did not have.
//
// Not while another voice holds a note outside the mode for a crotchet or longer (twelfth amendment,
// 2026-12-26): in Gesualdo's Books V and VI a voice sings quick notes over such a crotchet in 14 of 100,
// over a minim in 6, over a semibreve in 2; the program did in 29, 23 and 5, and they cut its altered
// triads short. The same holds for the runs (QuaverRunWriting). With none written there the notes the
// piece was composed with leave 24, 14 and 4.
//
// Left as composed: a note of a cadence's plan, a note with a dissonance role (a suspension
// and its resolution), a note of an imitation's entry, a note outside the mode, a semibreve
// or a longer note (the held triads of a full stop and of the chromatic turn), and the given
// melody.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>The shares of the quaver writing.</summary>
/// <param name="One">In a quick section, of the places that admit it, the share given one quaver.</param>
/// <param name="Two">The same for a group of two quavers.</param>
/// <param name="Four">The same for a group of four quavers.</param>
/// <param name="Repeated">The share of a quick section's crotchet places at which a crotchet is sung as two quavers on its own pitch.</param>
/// <param name="Dissonant">Of the groups that hold a quaver dissonant with a held note, the share written.</param>
public readonly record struct QuaverShares(double One, double Two, double Four, double Repeated, double Dissonant)
{
    public bool Any => One > 0 || Two > 0 || Four > 0 || Repeated > 0;
}

/// <summary>What was written: the groups of each size, and the sections that are quick.</summary>
public readonly record struct QuaverTally(int One, int Two, int Four, int Repeated, int QuickSections, int Sections)
{
    public int Groups => One + Two + Four + Repeated;
}

/// <summary>Writes quavers into a finished piece at the technique's shares.</summary>
public static class QuaverWriting
{
    /// <summary>The voices with the quavers written, and what was written.
    /// <paramref name="alsoSounding"/>: the lines that sound with them and are not changed
    /// (the given melody). <paramref name="sections"/>: the piece's sections, start and end;
    /// none: the whole piece is one section. <paramref name="halved"/>: the sections that
    /// will be sung at half the note values; there the groups are written at
    /// <paramref name="inHalved"/> of their shares. <paramref name="quick"/>: the sections at the
    /// composed values in which quavers are written; none given: all that are not halved.
    /// <paramref name="runs"/>: the runs written before (<see cref="QuaverRunWriting"/>), which stay
    /// as they are; none given: the groups may join into runs of their own.</summary>
    public static (List<IReadOnlyList<VoiceEvent>> Voices, QuaverTally Tally) Write(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> alsoSounding,
        IReadOnlyCollection<int> modePitchClasses, QuaverShares shares, long seed, long semibreve,
        IReadOnlyList<(long Start, long End)>? sections = null,
        IReadOnlyList<(long Start, long End)>? halved = null, double inHalved = 0, IReadOnlyList<WrittenRun>? runs = null,
        IReadOnlyList<(long Start, long End)>? quick = null)
    {
        var made = voices.ToList();
        bool groups = shares.One > 0 || shares.Two > 0 || shares.Four > 0;
        bool inTheHalved = halved is { Count: > 0 } && inHalved > 0 && groups;
        if ((!shares.Any && !inTheHalved) || modePitchClasses.Count == 0) return (made, default);
        long minim = semibreve / 2, crotchet = semibreve / 4, quaver = semibreve / 8;
        var mode = modePitchClasses.ToHashSet();

        var parts = sections is { Count: > 0 } ? sections : new[] { (Start: 0L, End: long.MaxValue) };
        // A section to be sung at half the note values (ruling C204 third amendment) takes the
        // groups at a share of their shares, and no crotchet divided on its own pitch: what is
        // written there will sound as semiquavers.
        bool Halved(long at) => halved is not null && halved.Any(p => at >= p.Start && at < p.End);
        quick ??= parts.Where(p => !Halved(p.Start)).ToList();
        double Rate(long at) => Halved(at) ? (inTheHalved ? inHalved : 0) : quick.Any(p => at >= p.Start && at < p.End) ? 1 : 0;
        int one = 0, two = 0, four = 0, repeated = 0;

        for (int v = 0; v < voices.Count; v++)
        {
            var line = voices[v];
            var others = made.Where((_, o) => o != v).Concat(alsoSounding).ToList();
            var written = new List<VoiceEvent>(line.Count + 16);
            bool changed = false;
            for (int i = 0; i < line.Count; i++)
            {
                VoiceEvent first = line[i];
                double rate = i + 1 >= line.Count ? 0 : Rate(first.StartChronons);
                if (rate <= 0 || !Divisible(first, crotchet, semibreve, mode)
                    || (runs is not null && runs.Any(r => r.Voice == v && first.StartChronons >= r.Start && first.StartChronons < r.End)))
                { written.Add(first); continue; }
                VoiceEvent second = line[i + 1];
                long end = second.StartChronons;
                if (first.StartChronons + first.LengthChronons != end || second.LengthChronons < crotchet
                    || end % crotchet != 0 || !Plain(second) || !mode.Contains(Mod12(second.Pitch)))
                { written.Add(first); continue; }

                // The notes this voice sang just before, for the refusal of a figure that goes back
                // and forth across two groups.
                int[] before = written.Skip(Math.Max(0, written.Count - 3)).Select(e => e.Pitch).ToArray();
                // The note after the second, where the voice sings on.
                int? after = i + 2 < line.Count && line[i + 2].StartChronons == end + second.LengthChronons ? line[i + 2].Pitch : null;
                // The sizes this place is drawn for, the longest first.
                int[]? group = null; int size = 0;
                bool dissonantAllowed = Drawn(seed, v, end, 5) < shares.Dissonant;
                if (Steps(first.Pitch, second.Pitch, mode) is { } apart)
                {
                    if (first.LengthChronons >= minim && Drawn(seed, -1, end, 4) < shares.Four * rate)
                    { group = Group(others, first, second, apart, 4, first.LengthChronons == minim, mode, dissonantAllowed, seed, v, quaver, crotchet, before, after); size = 4; }
                    if (group is null && Drawn(seed, -1, end, 2) < shares.Two * rate)
                    { group = Group(others, first, second, apart, 2, first.LengthChronons == crotchet, mode, dissonantAllowed, seed, v, quaver, crotchet, before, after); size = 2; }
                    if (group is null && first.LengthChronons >= minim && Drawn(seed, -1, end, 1) < shares.One * rate)
                    { group = Group(others, first, second, apart, 1, false, mode, dissonantAllowed, seed, v, quaver, crotchet, before, after); size = 1; }
                }

                if (group is not null && OverANoteOutsideTheMode(end - group.Length * quaver)) { group = null; size = 0; }
                if (group is not null && runs is not null && MakesARun(group.Length, first.LengthChronons - group.Length * quaver)) { group = null; size = 0; }
                if (group is not null)
                {
                    long from = end - group.Length * quaver;
                    if (from > first.StartChronons)
                        written.Add(Placed(first, first.Pitch, first.StartChronons, from - first.StartChronons, first.Role));
                    for (int k = 0; k < group.Length; k++)
                    {
                        long at = from + k * quaver;
                        bool own = at == first.StartChronons;
                        var role = own ? first.Role : CounterpointNoteRole.Make(Agrees(others, group[k], at) ? DissonanceRole.None
                            : group[k] == second.Pitch ? DissonanceRole.Anticipation : DissonanceRole.PassingTone);
                        written.Add(Placed(first, group[k], at, quaver, role));
                    }
                    changed = true;
                    if (size == 4) four++; else if (size == 2) two++; else one++;
                    continue;
                }

                // The same pitch twice, for the place in time: the voices that strike a crotchet
                // there are divided together.
                if (first.LengthChronons == crotchet && shares.Repeated > 0 && !Halved(first.StartChronons)
                    && Drawn(seed, -1, first.StartChronons, 6) < shares.Repeated && Agrees(others, first.Pitch, first.StartChronons + quaver) && !OverANoteOutsideTheMode(first.StartChronons) && (runs is null || !MakesARun(2, 0)))
                {
                    written.Add(Placed(first, first.Pitch, first.StartChronons, quaver, first.Role));
                    written.Add(Placed(first, first.Pitch, first.StartChronons + quaver, quaver, CounterpointNoteRole.Make(DissonanceRole.None)));
                    changed = true; repeated++;
                    continue;
                }
                written.Add(first);

                // From there to the second note another voice sings a note outside the mode that lasts a
                // crotchet or longer, as it will sound.
                bool OverANoteOutsideTheMode(long from)
                {
                    long slow = Halved(from) ? 2 * crotchet : crotchet;
                    foreach (var o in others)
                        foreach (var e in o)
                        {
                            if (e.StartChronons >= end) break;
                            if (e.StartChronons + e.LengthChronons > from && e.LengthChronons >= slow && !mode.Contains(Mod12(e.Pitch))) return true;
                        }
                    return false;
                }

                // Ruling C204 fourth amendment: where runs are written in his shapes, a group makes
                // no run of its own: with the quick notes that stand beside it, it stays under three.
                bool MakesARun(int group, long left)
                {
                    long slow = Halved(first.StartChronons) ? 2 * crotchet : crotchet;   // what sounds as a crotchet
                    int count = group; long at = first.StartChronons;
                    if (left >= slow) return count >= 3;
                    if (left > 0) count++;
                    for (int k = written.Count - 1; k >= 0 && written[k].LengthChronons < slow && written[k].StartChronons + written[k].LengthChronons == at; k--)
                    { count++; at = written[k].StartChronons; }
                    at = end;
                    for (int k = i + 1; k < line.Count && line[k].LengthChronons < slow && line[k].StartChronons == at; k++)
                    { count++; at += line[k].LengthChronons; }
                    return count >= 3;
                }
            }
            if (changed) made[v] = written;
        }
        return (made, new QuaverTally(one, two, four, repeated, quick.Count, parts.Count));
    }

    /// <summary>The groups of quick notes in every section that has them, at the lengths they SOUND (ruling C204
    /// fifteenth amendment, 2026-12-27). In a section sung at half the note values a composed minim sounds as a
    /// crotchet: there the shares are read with every length doubled, so that a sounding crotchet is
    /// sung as two quavers as often as in a section at the composed values. Until then the shares
    /// acted at the composed values alone, where almost no section with quavers is. After them the semiquavers, at
    /// <paramref name="semiquavers"/> of the shares.</summary>
    public static (List<IReadOnlyList<VoiceEvent>> Voices, QuaverTally Tally) WriteAsItSounds(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> alsoSounding,
        IReadOnlyCollection<int> modePitchClasses, QuaverShares shares, long seed, long semibreve,
        IReadOnlyList<(long Start, long End)> sections, IReadOnlyList<(long Start, long End)> halved, double semiquavers,
        IReadOnlyList<WrittenRun>? runs, IReadOnlyList<(long Start, long End)> quick)
    {
        var (made, first) = Write(voices, alsoSounding, modePitchClasses, shares, seed, 2 * semibreve, sections, runs: runs, quick: halved);
        (made, var second) = Write(made, alsoSounding, modePitchClasses, shares, seed, semibreve, sections, halved, semiquavers, runs, quick);
        return (made, new QuaverTally(first.One + second.One, first.Two + second.Two, first.Four + second.Four, first.Repeated + second.Repeated,
            halved.Count + quick.Count, sections.Count));
    }

    /// <summary>A note of one to three crotchets on a crotchet's place, in the mode, with no
    /// part in a cadence, a dissonance figure or an imitation's entry. A semibreve and a
    /// longer note stay whole: the held triads of a full stop and of the chromatic turn are
    /// slow music.</summary>
    private static bool Divisible(VoiceEvent note, long crotchet, long semibreve, HashSet<int> mode)
        => note.LengthChronons >= crotchet && note.LengthChronons < semibreve && note.LengthChronons % crotchet == 0
           && note.StartChronons % crotchet == 0 && Plain(note) && mode.Contains(Mod12(note.Pitch));

    internal static long End(VoiceEvent note) => note.StartChronons + note.LengthChronons;

    /// <summary>A note with no part in a cadence, a dissonance figure or an imitation's entry.</summary>
    internal static bool Plain(VoiceEvent note)
        => CounterpointNoteRole.Read(note.Role) is not { } role
           || (role.Dissonance == DissonanceRole.None && role.Cadence is null && role.Entry is null);

    /// <summary>The steps of the scale from one pitch to another, up to five either way;
    /// null where the second is further or not a note of the scale.</summary>
    private static int? Steps(int from, int to, HashSet<int> mode)
    {
        if (from == to) return 0;
        int way = Math.Sign(to - from), pitch = from;
        for (int n = 1; n <= 5; n++)
        {
            if (Step(pitch, way, mode) is not { } next) return null;
            pitch = next;
            if (pitch == to) return way * n;
            if (way * (pitch - to) > 0) return null;
        }
        return null;
    }

    /// <summary>The scale's next note above (way 1) or below (way -1), a semitone or a tone.</summary>
    private static int? Step(int pitch, int way, HashSet<int> mode)
    {
        // A scale that holds a degree in both its forms, B flat and B: from one form the step
        // goes to the next degree, not to the other form of the same one.
        if (mode.Contains(Mod12(pitch + way)) && mode.Contains(Mod12(pitch + 2 * way)) && !mode.Contains(Mod12(pitch + 3 * way))) return pitch + 2 * way;
        return mode.Contains(Mod12(pitch + way)) ? pitch + way : mode.Contains(Mod12(pitch + 2 * way)) ? pitch + 2 * way : null;
    }

    /// <summary>A group of <paramref name="size"/> quavers that ends the first note and leads
    /// by step to the second; null where none is admitted. <paramref name="whole"/>: the
    /// group takes the whole of the first note, whose own pitch is then its first quaver.</summary>
    private static int[]? Group(IReadOnlyList<IReadOnlyList<VoiceEvent>> others, VoiceEvent first, VoiceEvent second,
        int apart, int size, bool whole, HashSet<int> mode, bool dissonantAllowed, long seed, int voice, long quaver, long crotchet, int[] before, int? after)
    {
        long end = second.StartChronons, from = end - size * quaver;
        if (from < first.StartChronons || (from == first.StartChronons) != whole) return null;
        // The moves: from the first note's pitch through the quavers to the second note. Where
        // the group takes the whole note, its first quaver is the note itself.
        int free = whole ? size - 1 : size, moves = free + 1;

        // One quaver before a step down: the second note sung early. Before a step up no
        // single quaver leads there by step, and none is written.
        if (free == 1 && apart == 1) return null;
        if (free == 1 && apart == -1)
        {
            var early = whole ? new[] { first.Pitch, second.Pitch } : new[] { second.Pitch };
            return Admitted(others, first, second, early, from, quaver, crotchet, dissonantAllowed) ? early : null;
        }
        if (Math.Abs(apart) > moves || (moves - Math.Abs(apart)) % 2 != 0) return null;

        var found = new List<(int[] Group, int Turns, double Draw)>();
        for (int mask = 0; mask < 1 << moves; mask++)
        {
            int sum = 0, turns = 0;
            for (int k = 0; k < moves; k++) { sum += (mask >> k & 1) == 1 ? 1 : -1; if (k > 0 && (mask >> k & 1) != (mask >> (k - 1) & 1)) turns++; }
            if (sum != apart) continue;
            var pitches = new int[free]; int pitch = first.Pitch; bool inScale = true;
            for (int k = 0; k < free && inScale; k++)
            {
                if (Step(pitch, (mask >> k & 1) == 1 ? 1 : -1, mode) is { } next) pitches[k] = pitch = next; else inScale = false;
            }
            if (!inScale || Step(pitch, (mask >> free & 1) == 1 ? 1 : -1, mode) != second.Pitch) continue;
            var group = whole ? new[] { first.Pitch }.Concat(pitches).ToArray() : pitches;
            if (BothFormsOfADegree(first.Pitch, pitches, second.Pitch, mode)) continue;
            if (BackAndForth(before, first.Pitch, pitches, second.Pitch)) continue;
            // The group ends on the neighbour of the note it leads to, which it left just before, and that note is left by a leap.
            if (after is { } leapt && NeighbourThenLeap(new[] { free > 1 ? pitches[^2] : first.Pitch, pitches[^1], second.Pitch, leapt }, 1)) continue;
            if (!Admitted(others, first, second, group, from, quaver, crotchet, dissonantAllowed)) continue;
            found.Add((group, turns, Drawn(seed, voice, end, 16 + mask)));
        }
        return found.Count == 0 ? null : found.OrderBy(f => f.Turns).ThenBy(f => f.Draw).First().Group;
    }

    /// <summary>Four notes in a row that go back and forth between two pitches (G, A, G, A),
    /// counting the three notes sung before the group and the note after it. His report of 2026-12-24 on
    /// the piece Dorian seed 3 ("a number of figures in this pattern: G A G A G, or G G A G
    /// A"); measured, his madrigals hold it in 7 of 100 groups of four or more quick notes
    /// and in a quarter of the madrigals, the program held it in 35 of 100.</summary>
    private static bool BackAndForth(int[] before, int first, int[] pitches, int second)
    {
        var all = new List<int>(before.Length + pitches.Length + 2);
        all.AddRange(before); all.Add(first);
        all.AddRange(pitches); all.Add(second);
        return BackAndForth(all);
    }

    /// <summary>Four of these notes in a row that go back and forth between two pitches. Not counted:
    /// four that all stand among the <paramref name="runCount"/> notes from <paramref name="runFrom"/> on, a
    /// run whose shape holds the figure.</summary>
    internal static bool BackAndForth(IReadOnlyList<int> notes, int runFrom = 0, int runCount = 0)
    {
        for (int i = 0; i + 3 < notes.Count; i++)
            if (notes[i] != notes[i + 1] && notes[i] == notes[i + 2] && notes[i + 1] == notes[i + 3]
                && !(i >= runFrom && i + 3 < runFrom + runCount)) return true;
        return false;
    }

    /// <summary>Four of these notes in a row that go back and forth between two pitches a third or more
    /// apart (A, F, A, F).</summary>
    internal static bool BackAndForthByLeap(IReadOnlyList<int> notes)
    {
        for (int i = 0; i + 3 < notes.Count; i++)
            if (Math.Abs(notes[i + 1] - notes[i]) > 2 && notes[i] == notes[i + 2] && notes[i + 1] == notes[i + 3]) return true;
        return false;
    }

    /// <summary>The note at <paramref name="neighbour"/> is the upper or lower neighbour of one pitch that
    /// stands before it and after it, and that pitch is then left by a leap (A, B, A, F).</summary>
    internal static bool NeighbourThenLeap(IReadOnlyList<int> notes, int neighbour)
        => neighbour >= 1 && neighbour + 2 < notes.Count && notes[neighbour - 1] == notes[neighbour + 1]
           && Math.Abs(notes[neighbour] - notes[neighbour + 1]) is 1 or 2 && Math.Abs(notes[neighbour + 2] - notes[neighbour + 1]) > 2;

    /// <summary>In a scale that holds a degree in both its forms (B flat and B), the two forms
    /// within one group: two of its notes a semitone apart that do not follow one another
    /// (B, A, B flat, C).</summary>
    private static bool BothFormsOfADegree(int first, int[] pitches, int second, HashSet<int> mode)
    {
        var all = new List<int>(pitches.Length + 2) { first };
        all.AddRange(pitches); all.Add(second);
        for (int i = 0; i < all.Count; i++)
            for (int j = i + 2; j < all.Count; j++)
            {
                // The two forms stand a semitone apart with a note of the scale a semitone on
                // either side (A, B flat, B, C); E and F, or B and C, do not.
                int a = Mod12(all[i]), b = Mod12(all[j]);
                if (Mod12(a - b) != 1 && Mod12(b - a) != 1) continue;
                int low = Mod12(a - b) == 1 ? b : a;
                if (mode.Contains(Mod12(low - 1)) && mode.Contains(Mod12(low + 2))) return true;
            }
        return false;
    }

    /// <summary>Every quaver of the group: on a crotchet's place it agrees with every sounding
    /// voice; off it, it may be dissonant with a held note where that is allowed; it is not
    /// dissonant with a note struck with it, makes no fifths or octaves in one direction with
    /// another voice, and crosses no voice.</summary>
    private static bool Admitted(IReadOnlyList<IReadOnlyList<VoiceEvent>> others, VoiceEvent first, VoiceEvent second,
        int[] group, long from, long quaver, long crotchet, bool dissonantAllowed)
    {
        int before = first.Pitch;
        for (int k = 0; k <= group.Length; k++)
        {
            long at = from + k * quaver;
            bool arrival = k == group.Length;                 // the second note itself: only the motion into it is judged
            int pitch = arrival ? second.Pitch : group[k];
            bool own = at == first.StartChronons;             // the composed note at its own place
            if (!own)
            {
                int lowest = pitch;
                foreach (var o in others) if (Sounding(o, at) is { } e) lowest = Math.Min(lowest, e.Pitch);
                foreach (var o in others)
                {
                    if (Sounding(o, at) is not { } with) continue;
                    if (!arrival)
                    {
                        // No crossing that the composed notes did not have.
                        if (with.Pitch != first.Pitch && Math.Sign(with.Pitch - first.Pitch) != Math.Sign(with.Pitch - pitch)) return false;
                        bool clash = Clash(pitch, with.Pitch, lowest);
                        if (clash && (with.StartChronons == at || at % crotchet == 0 || !dissonantAllowed)) return false;
                        // A shorter note struck while the quaver sounds agrees with it.
                        foreach (var e in o)
                        {
                            if (e.StartChronons >= at + quaver) break;
                            if (e.StartChronons > at && Clash(pitch, e.Pitch, Math.Min(lowest, e.Pitch))) return false;
                        }
                    }
                    // Fifths or octaves in one direction, where the other voice moves here too.
                    if (with.StartChronons == at && pitch != before && Sounding(o, at - 1) is { } was && was.Pitch != with.Pitch
                        && Perfect(before, was.Pitch) && Math.Abs(before - was.Pitch) % 12 == Math.Abs(pitch - with.Pitch) % 12
                        && Math.Sign(pitch - before) == Math.Sign(with.Pitch - was.Pitch)) return false;
                }
            }
            before = pitch;
        }
        return true;
    }

    private static bool Perfect(int a, int b) => Math.Abs(a - b) % 12 is 0 or 7;

    private static bool Clash(int a, int b, int lowest)
    {
        int apart = Mod12(Math.Abs(a - b));
        return apart is 1 or 2 or 6 or 10 or 11 || (apart == 5 && Math.Min(a, b) == lowest);
    }

    internal static bool Agrees(IReadOnlyList<IReadOnlyList<VoiceEvent>> others, int pitch, long at)
    {
        int lowest = pitch;
        foreach (var o in others) if (Sounding(o, at) is { } e) lowest = Math.Min(lowest, e.Pitch);
        foreach (var o in others)
            if (Sounding(o, at) is { } e && Clash(pitch, e.Pitch, lowest)) return false;
        return true;
    }

    internal static VoiceEvent? Sounding(IReadOnlyList<VoiceEvent> line, long at)
    {
        foreach (var e in line)
        {
            if (e.StartChronons > at) break;
            if (e.StartChronons + e.LengthChronons > at) return e;
        }
        return null;
    }

    internal static VoiceEvent Placed(VoiceEvent like, int pitch, long start, long length, Zylafaun.Models.NoteRoleRecord role) => like with
    {
        Pitch = pitch,
        StartChronons = start,
        LengthChronons = length,
        Role = role,
        Annotation = like.Annotation is not { } record ? null : record with
        {
            GeneratedPitch = pitch,
            GeneratedStartChronons = start,
            GeneratedLengthChronons = length,
        },
    };

    private static double Drawn(long seed, int voice, long at, int form)
    {
        ulong x = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + (ulong)at * 0xBF58476D1CE4E5B9UL
                            + (ulong)(voice + 2) * 0x94D049BB133111EBUL + (ulong)form * 0xD6E8FEB86659FD93UL);
        x ^= x >> 30; x = unchecked(x * 0xBF58476D1CE4E5B9UL); x ^= x >> 27; x = unchecked(x * 0x94D049BB133111EBUL); x ^= x >> 31;
        return (x >> 11) / (double)(1UL << 53);
    }

    private static int Mod12(int pitch) => ((pitch % 12) + 12) % 12;
}
