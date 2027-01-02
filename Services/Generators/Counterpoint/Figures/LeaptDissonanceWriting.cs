using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C204, twenty-eighth amendment (2026-12-31): VOICES THAT LEAP INTO A DISSONANCE, OR ENTER ON ONE AFTER A REST, at
// his "yes, let voices leap into dissonances as often as Gesualdo does".
//
// In Gesualdo's Books V and VI 0.77 of 100 notes are struck dissonant and reached by a leap, 0.34 are struck dissonant after a
// rest (a note that clashes only with another voice's suspension is not counted). The search does not write them: in its
// pieces such a note comes about in 0.08 of 100 notes, after a rest in none.
//
// This pass writes them into the finished piece, last of all, when every other note stands. A place is
//
//   CHANGED   a note of the piece takes another pitch;
//   DIVIDED   the second part of a note takes another pitch, reached by a leap from the first;
//   RESTED    the first part of a note becomes a rest, and the voice enters again on another pitch;
//   EARLIER   a voice that rests enters a quaver to a minim sooner, on another pitch.
//
// The new note clashes where it is struck with one other voice or two: a second, a seventh, a ninth, or a fourth or tritone
// over the lowest voice. Every note struck in another voice while it is held agrees with it, and the note after it is the one the
// piece had there. Which places are taken is drawn so that the leaps, the ways out, the lengths, the chords and the places in the
// bar come as often as they were counted.
//
// Left as composed: a note of a cadence, of an imitation's entry, of a run or figure; a dissonance and the notes before
// and after it; an altered note; and every note that sounds with a cadence or a suspension. Refused: fifths or octaves in one
// direction, a crossing the piece did not have, a note outside the voice's range or the mode, two forms of one
// degree within a crotchet, a tritone outlined, and two leaps in one direction that do not add up to a fifth, a sixth or an octave.
//
// Thirty-third amendment (2027-01-01), on his "117, measure 10, first beat, anonymous non-triadic chord it's very wrong": F, A flat, A.
// The altered note is named from its chord (A flat with F, G sharp with E; it was a G sharp everywhere), and the chord
// the new note makes is one that such a note of Gesualdo's makes in two madrigals or more (ChordsFound).
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>How often voices leap into a dissonance or enter on one, and of which kinds.</summary>
/// <param name="LeapsPer100Notes">The dissonances reached by a leap, in 100 notes of the piece.</param>
/// <param name="AfterRestPer100Notes">Those struck after a rest.</param>
/// <param name="Leaps">The weights of the leaps (<see cref="LeaptDissonances.Leaps"/>).</param>
/// <param name="WaysOut">The weights of the ways the note is left (<see cref="LeaptDissonances.WaysOut"/>).</param>
/// <param name="Lengths">The weights of its lengths (<see cref="LeaptDissonances.Lengths"/>).</param>
/// <param name="Chords">The weights of the chords it is struck in (<see cref="LeaptDissonances.Chords"/>).</param>
public sealed record LeaptDissonanceShares(double LeapsPer100Notes, double AfterRestPer100Notes, IReadOnlyDictionary<string, double> Leaps,
    IReadOnlyDictionary<string, double> WaysOut, IReadOnlyDictionary<string, double> Lengths, IReadOnlyDictionary<string, double> Chords)
{
    public bool Any => LeapsPer100Notes > 0 || AfterRestPer100Notes > 0;
}

/// <summary>One dissonance written: the voice, its place in composed time, its pitch, and whether it stands after a rest.</summary>
public sealed record LeaptDissonance(int Voice, long Start, long Length, int Pitch, bool AfterRest);

/// <summary>Writes the dissonances that a voice enters by a leap or after a rest into a finished piece.</summary>
public static class LeaptDissonanceWriting
{
    /// <summary>The voices with the dissonances written, and what was written. <paramref name="alsoSounding"/>: the lines that sound with them
    /// and are not changed. <paramref name="sounding"/>: the parts of the piece that will last another time than they were composed.
    /// <paramref name="runs"/>: the runs and figures, which stay as they are. <paramref name="closed"/>: the times in which nothing is written
    /// (the full stops).</summary>
    public static (List<IReadOnlyList<VoiceEvent>> Voices, List<LeaptDissonance> Written) Write(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> alsoSounding,
        IReadOnlyCollection<int> modePitchClasses, LeaptDissonanceShares shares, long seed, long semibreve,
        IReadOnlyList<SoundingPart> sounding, IReadOnlyList<WrittenRun> runs, IReadOnlyList<(long Start, long End)> closed)
    {
        var written = new List<LeaptDissonance>();
        if (!shares.Any || modePitchClasses.Count == 0) return (voices.ToList(), written);
        var writer = new Writer(voices, alsoSounding, modePitchClasses, shares, seed, semibreve, sounding, runs, closed);
        // Those the piece holds count. A part of one is drawn for.
        double notes = voices.Sum(v => v.Count);
        double leaps = Whole(shares.LeapsPer100Notes), afterRest = Whole(shares.AfterRestPer100Notes);
        while (written.Count < MostWritten)
        {
            var (heldLeaps, heldAfterRest) = writer.Held();
            double missingLeaps = Math.Max(0, leaps - heldLeaps), missingAfterRest = Math.Max(0, afterRest - heldAfterRest);
            if (missingLeaps + missingAfterRest <= 0) break;
            bool rest = writer.Draw() * (missingLeaps + missingAfterRest) >= missingLeaps;
            if (writer.WriteOne(rest) is { } one) { written.Add(one); continue; }
            // No place left for one of that kind: the other kind alone.
            if (rest) afterRest = 0; else leaps = 0;
        }
        return (written.Count == 0 ? voices.ToList() : writer.Lines(), written);

        double Whole(double per100) { double n = notes * per100 / 100; return Math.Floor(n) + (writer.Draw() < n - Math.Floor(n) ? 1 : 0); }
    }

    /// <summary>The dissonances of a piece that a voice enters by a leap, and those struck after a rest, as they are counted here.</summary>
    internal static (int Leaps, int AfterRest) Count(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices)
        => new Writer(voices, Array.Empty<IReadOnlyList<VoiceEvent>>(), Array.Empty<int>(), new LeaptDissonanceShares(0, 0, Empty, Empty, Empty, Empty), 0, 4,
            Array.Empty<SoundingPart>(), Array.Empty<WrittenRun>(), Array.Empty<(long, long)>()).Held();

    private static readonly IReadOnlyDictionary<string, double> Empty = new Dictionary<string, double>();
    private const int MostWritten = 400;

    // Counted with the lists of LeaptDissonances (Books V and VI; those by a leap, then those after a rest), in 100.
    // The lists of the lengths and of the chords hold both kinds together. Counted apart: a quaver stands after a leap in 33 of 100, after a rest
    // in 16; a six-four chord in 24 and in 37. A weight counts here by the part its kind has of the list's own number.
    private static readonly double[][] LengthsApart = { new double[] { 76, 63, 7, 44, 8, 33 }, new double[] { 16, 43, 1, 30, 1, 10 } };
    private static readonly double[][] ChordsApart = { new double[] { 55, 74, 102 }, new double[] { 37, 25, 39 } };
    // The sharpest clash: a semitone (minor second, major seventh), a whole tone (major second, minor seventh), a fourth or tritone over the lowest voice.
    private static readonly double[][] ByClash = { new double[] { 18, 50, 32 }, new double[] { 12, 40, 48 } };
    // The place: the bar's first or third crotchet, its second or fourth, half a crotchet later.
    private static readonly double[][] ByPlace = { new double[] { 42, 35, 23 }, new double[] { 45, 41, 14 } };
    // The clash is with notes struck with it, with held notes, with both.
    private static readonly double[][] ByStruck = { new double[] { 52, 35, 13 }, new double[] { 53, 40, 7 } };
    // One other voice clashes with it, or two.
    private static readonly double[][] ByCount = { new double[] { 68, 32 }, new double[] { 80, 20 } };
    // The clashing notes struck with it are reached by a step or on the same note (held notes among them); one of them by a leap or after a rest.
    private static readonly double[][] ByPartner = { new double[] { 94, 6 }, new double[] { 88, 12 } };
    // As it goes on, the clashing notes all move too, all hold, some hold; a rest follows.
    private static readonly double[][] ByEnd = { new double[] { 57, 29, 5, 9 }, new double[] { 66, 27, 6, 1 } };
    // Which goes on by a step: the note itself alone; another down; the note itself and another down; none; the note itself and another up; another up.
    private static readonly double[][] ByStep = { new double[] { 32, 27, 14, 13, 7, 6 }, new double[] { 39, 19, 14, 11, 10, 8 } };
    // No clashing note goes on by a leap; one does.
    private static readonly double[][] ByLeapOut = { new double[] { 90, 10 }, new double[] { 83, 17 } };
    // The top voice, each inner voice (he has three), the lowest.
    private static readonly double[][] ByVoice = { new double[] { 19, 23.7, 10 }, new double[] { 30, 19.7, 11 } };

    private sealed record Note(long Start, long End, int Pitch, VoiceEvent From, CounterpointNoteRole? Role, bool Written);

    /// <summary>One place for a dissonance: the voice, the note it changes, how, and its place in each of the counted lists.</summary>
    private sealed record Place(int Voice, int Index, Form Form, long Start, long End, int Pitch, int[] Kinds)
    {
        public double Weight { get; set; } = 1;
    }

    private enum Form { Changed, Divided, Rested, Earlier }

    private sealed class Writer
    {
        private readonly List<Note>[] _lines;
        private readonly int _own;
        private readonly LeaptDissonanceShares _shares;
        private readonly HashSet<int> _mode;
        private readonly int _flat, _tonic;
        private readonly (int Low, int High)[] _ranges;
        private readonly int[] _heights;   // 0 the top voice, 1 an inner one, 2 the lowest
        private readonly long _semibreve, _end;
        private readonly IReadOnlyList<SoundingPart> _sounding;
        private readonly IReadOnlyList<WrittenRun> _runs;
        private readonly IReadOnlyList<(long Start, long End)> _closed;
        private ulong _state;

        public Writer(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> also, IReadOnlyCollection<int> mode, LeaptDissonanceShares shares,
            long seed, long semibreve, IReadOnlyList<SoundingPart> sounding, IReadOnlyList<WrittenRun> runs, IReadOnlyList<(long Start, long End)> closed)
        {
            _own = voices.Count; _shares = shares; _semibreve = semibreve; _sounding = sounding; _runs = runs; _closed = closed;
            _lines = voices.Concat(also).Select(l => l.Select(e => new Note(e.StartChronons, End(e), e.Pitch, e, CounterpointNoteRole.Read(e.Role), false)).ToList()).ToArray();
            _end = _lines.SelectMany(l => l).Select(n => n.End).DefaultIfEmpty(0).Max();
            _mode = mode.Select(Mod12).ToHashSet();
            _tonic = Math.Max(0, ChromaticTriadWriting.CollectionTonic(_mode));
            // A scale that holds a degree in both its forms (B flat and B).
            _flat = _mode.Where(p => _mode.Contains(Mod12(p + 1)) && _mode.Contains(Mod12(p - 1)) && _mode.Contains(Mod12(p + 2))).DefaultIfEmpty(-1).First();
            _ranges = voices.Select(v => v.Count == 0 ? (0, 0) : (v.Min(e => e.Pitch), v.Max(e => e.Pitch))).ToArray();
            var byHeight = Enumerable.Range(0, _own).Where(v => voices[v].Count > 0).OrderByDescending(v => voices[v].Average(e => e.Pitch)).ToList();
            _heights = Enumerable.Range(0, _own).Select(v => byHeight.Count == 0 || byHeight[0] == v ? 0 : byHeight[^1] == v ? 2 : 1).ToArray();
            _state = Mixed(unchecked((ulong)seed * 0xD6E8FEB86659FD93UL + 0x1EA9UL));
        }

        public double Draw() { _state = unchecked(_state + 0x9E3779B97F4A7C15UL); return (Mixed(_state) >> 11) / (double)(1UL << 53); }

        private static ulong Mixed(ulong x)
        {
            x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL); x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBUL);
            return x ^ (x >> 31);
        }

        // ── What the piece holds ────────────────────────────────────────────────

        public (int Leaps, int AfterRest) Held()
        {
            int leaps = 0, afterRest = 0;
            for (int v = 0; v < _own; v++)
                for (int i = 0; i < _lines[v].Count; i++)
                {
                    var note = _lines[v][i];
                    bool sungOn = i > 0 && _lines[v][i - 1].End == note.Start;
                    if (sungOn && Math.Abs(note.Pitch - _lines[v][i - 1].Pitch) <= 2) continue;
                    if (Clashes(v, note.Pitch, note.Start) is not { Count: > 0 } clashes || !Dissonant(clashes, note.Pitch) || AgainstASuspension(clashes, note.Start)) continue;
                    if (sungOn) leaps++; else afterRest++;
                }
            return (leaps, afterRest);
        }

        /// <summary>The notes of the other voices that clash with that pitch at that moment.</summary>
        private List<(int Voice, int Index)> Clashes(int voice, int pitch, long at)
        {
            var sounding = Others(voice, at);
            int lowest = sounding.Aggregate(pitch, (low, o) => Math.Min(low, _lines[o.Voice][o.Index].Pitch));
            return sounding.Where(o => Clash(pitch, _lines[o.Voice][o.Index].Pitch, lowest)).ToList();
        }

        /// <summary>A note is dissonant by a second, a seventh or a ninth, or by a fourth or tritone over the lowest voice; the lowest voice is not
        /// dissonant with a fourth or tritone above it.</summary>
        private bool Dissonant(List<(int Voice, int Index)> clashes, int pitch)
            => clashes.Any(o => _lines[o.Voice][o.Index].Pitch is var other && (Mod12(Math.Abs(other - pitch)) is not (5 or 6) || other < pitch));

        private List<(int Voice, int Index)> Others(int voice, long at)
        {
            var found = new List<(int, int)>(4);
            for (int o = 0; o < _lines.Length; o++) if (o != voice && IndexAt(_lines[o], at) is >= 0 and var i) found.Add((o, i));
            return found;
        }

        /// <summary>Every clashing note is held from before, and one of them goes on by a step down: the note struck is the one a suspension stands against.</summary>
        private bool AgainstASuspension(List<(int Voice, int Index)> clashes, long at)
            => clashes.All(o => _lines[o.Voice][o.Index].Start < at)
               && clashes.Any(o => _lines[o.Voice] is var line && o.Index + 1 < line.Count && line[o.Index + 1].Start == line[o.Index].End && line[o.Index].Pitch - line[o.Index + 1].Pitch is 1 or 2);

        // ── One dissonance ──────────────────────────────────────────────────────

        public LeaptDissonance? WriteOne(bool afterRest)
        {
            var places = new List<Place>();
            for (int v = 0; v < _own; v++) for (int i = 0; i < _lines[v].Count; i++) Find(places, v, i, afterRest);
            if (Drawn(places, afterRest) is not { } place) return null;
            var line = _lines[place.Voice];
            var note = line[place.Index];
            var made = new Note(place.Start, place.End, place.Pitch, note.From, CounterpointNoteRole.Read(CounterpointNoteRole.Make(DissonanceRole.LeaptOrAfterRest)), true);
            switch (place.Form)
            {
                case Form.Divided: line[place.Index] = note with { End = place.Start }; line.Insert(place.Index + 1, made); break;
                case Form.Earlier: line.Insert(place.Index, made); break;
                default: line[place.Index] = made; break;
            }
            return new LeaptDissonance(place.Voice, place.Start, place.End - place.Start, place.Pitch, afterRest);
        }

        /// <summary>One of the places, drawn so that every counted kind comes as often as its weight says: the places of a kind that is
        /// found too often are weighed down and the others up, list after list, until all the lists agree.</summary>
        private Place? Drawn(List<Place> places, bool afterRest)
        {
            int how = afterRest ? 1 : 0;
            int inner = _heights.Count(h => h == 1);
            // Where a piece's places cannot answer every list, the last ones are answered best: the lists of the Style Library.
            var wanted = new List<double[]>
            {
                ByCount[how], ByStruck[how], ByPlace[how], new[] { ByVoice[how][0], ByVoice[how][1] * inner, ByVoice[how][2] }, ByEnd[how], ByPartner[how], ByLeapOut[how], ByClash[how], ByStep[how],
                Apart(Weights(LeaptDissonances.Lengths, _shares.Lengths), LengthsApart), Weights(LeaptDissonances.WaysOut, _shares.WaysOut),
                afterRest ? new double[] { 1 } : Weights(LeaptDissonances.Leaps, _shares.Leaps), Apart(Weights(LeaptDissonances.Chords, _shares.Chords), ChordsApart),
            };
            // A kind at weight 0 is not written.
            places = places.Where(p => wanted.Select((w, list) => w[p.Kinds[list]] > 0).All(b => b)).ToList();
            if (places.Count == 0) return null;
            for (int round = 0; round < 25; round++)
                for (int list = 0; list < wanted.Count; list++)
                {
                    var sums = new double[wanted[list].Length];
                    foreach (var p in places) sums[p.Kinds[list]] += p.Weight;
                    foreach (var p in places) p.Weight *= wanted[list][p.Kinds[list]] / sums[p.Kinds[list]];
                }
            double at = Draw() * places.Sum(p => p.Weight);
            foreach (var p in places) if ((at -= p.Weight) < 0) return p;
            return places[^1];

            double[] Apart(double[] weights, double[][] counted) => weights.Select((w, i) => w * counted[how][i] / (counted[0][i] + counted[1][i])).ToArray();

            static double[] Weights(IReadOnlyList<string> names, IReadOnlyDictionary<string, double> given) => names.Select(n => Math.Max(0, given.GetValueOrDefault(n))).ToArray();
        }

        /// <summary>The places that this note of the voice offers.</summary>
        private void Find(List<Place> places, int v, int i, bool afterRest)
        {
            var line = _lines[v];
            var note = line[i];
            if (!Free(v, note)) return;
            long crotchet = CrotchetAt(note.Start), quaver = crotchet / 2;
            bool sungOn = i > 0 && line[i - 1].End == note.Start, goesOn = i + 1 < line.Count && line[i + 1].Start == note.End;
            if (goesOn && !MayFollow(line[i + 1])) return;
            if (!goesOn && note.End >= _end) return;
            var next = goesOn ? line[i + 1] : null;
            long length = note.End - note.Start;
            if (CrotchetAt(note.End - 1) != crotchet) return;

            // The whole note.
            if (sungOn && !afterRest && Leaves(v, i - 1)) Leapt(Form.Changed, note.Start, line[i - 1].Pitch);
            if (!sungOn && afterRest && i > 0) AfterARest(Form.Changed, note.Start, note.End, next?.Pitch);
            // The second part of it, by a leap from the first or after a rest.
            for (long at = note.Start + quaver; at < note.End; at += quaver)
            {
                if (!afterRest) Leapt(Form.Divided, at, note.Pitch);
                else if ((at - note.Start) / (double)crotchet is 0.5 or 1 or 2 && OnACrotchet(note.Start) && (!sungOn || Leaves(v, i - 1)) && TwoOthersSoundThroughout(v, note.Start, at))
                    AfterARest(Form.Rested, at, note.End, next?.Pitch);
            }
            // Before it, in the rest.
            if (afterRest && !sungOn && i > 0)
                foreach (long before in new[] { quaver, crotchet, 2 * crotchet })
                    if (note.Start - before - line[i - 1].End >= quaver && CrotchetAt(note.Start - before) == crotchet && !Closed(note.Start - before, note.Start)) AfterARest(Form.Earlier, note.Start - before, note.Start, note.Pitch);

            void Leapt(Form form, long at, int from)
            {
                if (LengthOf(at, note.End) is not { } lasts) return;
                foreach (int far in LeapsSung)
                    foreach (int way in new[] { -1, 1 })
                        Consider(form, at, note.End, from + way * far, from, next?.Pitch, lasts, LeapNamed(far) + (way > 0 ? 5 : 0));
            }

            void AfterARest(Form form, long at, long end, int? to)
            {
                if (to is not { } goal || LengthOf(at, end) is not { } lasts) return;
                foreach (int move in WaysOutSung) Consider(form, at, end, goal - move, null, goal, lasts, 0);
            }

            // Its length by the list; none where it begins off the crotchet and is longer than a quaver, or lasts a dotted minim or longer from the bar's second or fourth crotchet on.
            int? LengthOf(long at, long end)
            {
                int quavers = (int)((end - at) / quaver);
                if (quavers * quaver != end - at) return null;
                if (quavers > 1 && !OnACrotchet(at) || quavers >= 6 && InTheBar(at) % 2 != 0) return null;
                return quavers switch { 1 => 0, 2 => 1, 3 => 2, 4 => 3, 6 => 4, 8 => 5, _ => null };
            }

            void Consider(Form form, long at, long end, int pitch, int? from, int? to, int lasts, int leap)
            {
                if (pitch < _ranges[v].Low || pitch > _ranges[v].High || !_mode.Contains(Mod12(pitch))) return;
                if (to is { } goal && !Sung(goal - pitch)) return;
                if (!Melodic(line, i, form, from, pitch, to)) return;
                if (to is not null && TwoForms(v, form == Form.Earlier ? i : i + 1, pitch)) return;
                if (Judged(v, form == Form.Earlier ? at : note.Start, at, end, from, pitch, to, note.Pitch, form != Form.Earlier, form == Form.Rested) is not { } heard) return;
                int wayOut = to is not { } last ? 5 : (last - pitch) switch { 0 => 2, -1 or -2 => 0, 1 or 2 => 1, < 0 => 3, _ => 4 };
                double place = InTheBar(at);
                int where = place % 1 != 0 ? 2 : place % 2 == 0 ? 0 : 1;
                places.Add(new Place(v, i, form, at, end, pitch, new[] { heard.Count, heard.Struck, where, _heights[v], heard.End, heard.Partner, heard.LeapOut, heard.Clash, heard.Step, lasts, wayOut, leap, heard.Chord }));
            }
        }

        private static readonly int[] LeapsSung = { 3, 4, 5, 7, 8, 9, 12 };
        private static readonly int[] WaysOutSung = { 0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 7, -7 };
        private static int LeapNamed(int semitones) => semitones switch { 3 or 4 => 0, 5 => 1, 7 => 2, 8 or 9 => 3, _ => 4 };
        private static bool Sung(int move) => Math.Abs(move) is 0 or 1 or 2 or 3 or 4 or 5 or 7 or 8 or 9 or 12;

        /// <summary>A note that may be changed.</summary>
        private bool Free(int v, Note note)
            => !note.Written && _mode.Contains(Mod12(note.Pitch))
               && (note.Role is not { } role || role.Dissonance == DissonanceRole.None && role.Cadence is null && role.Entry is not { State: ImitationEntryState.Realized })
               && !_runs.Any(r => r.Voice == v && r.Start < note.End && note.Start <= r.End) && !Closed(note.Start, note.End);

        private bool Closed(long from, long to) => _closed.Any(c => c.Start < to && from < c.End);

        /// <summary>A note that may be left by a leap or for a rest: consonant where it ends, and no suspension or other dissonance of its own.</summary>
        private bool Leaves(int v, int i)
            => _lines[v][i] is var note && (note.Role is not { } role || role.Dissonance == DissonanceRole.None && (role.Cadence is null || role.ClosesTheCadence)) && Clashes(v, note.Pitch, note.End - 1).Count == 0;

        /// <summary>A note that may be reached from the new one: struck consonant, with no part in a cadence.</summary>
        private static bool MayFollow(Note note)
            => !note.Written && (note.Role is not { } role || role.Cadence is null
                && role.Dissonance is DissonanceRole.None or DissonanceRole.Suspension76 or DissonanceRole.Suspension43 or DissonanceRole.Suspension23 or DissonanceRole.Suspension98);

        private bool TwoOthersSoundThroughout(int v, long from, long to)
            => Enumerable.Range(0, _lines.Length).Count(o => o != v && Covers(_lines[o], from, to)) >= 2;

        private static bool Covers(List<Note> line, long from, long to)
        {
            for (int i = IndexAt(line, from); i >= 0 && i < line.Count; i++)
            {
                if (line[i].End >= to) return true;
                if (i + 1 >= line.Count || line[i + 1].Start != line[i].End) return false;
            }
            return false;
        }

        // ── The voice's own line ────────────────────────────────────────────────

        private bool Melodic(List<Note> line, int i, Form form, int? from, int pitch, int? to)
        {
            // The notes sung without a rest before and after the new one, up to three on either side.
            var sung = new List<int>(8);
            if (from is { } left)
            {
                int k = form == Form.Divided ? i : i - 1;
                sung.Add(left);
                for (int taken = 1; taken < 3 && k > 0 && line[k - 1].End == line[k].Start; taken++) sung.Insert(0, line[--k].Pitch);
            }
            int here = sung.Count;
            sung.Add(pitch);
            if (to is { } goal)
            {
                int k = form == Form.Earlier ? i : i + 1;
                sung.Add(goal);
                for (int taken = 1; taken < 3 && k + 1 < line.Count && line[k].End == line[k + 1].Start; taken++) sung.Add(line[++k].Pitch);
            }
            for (int k = 2; k < sung.Count; k++)
            {
                int one = sung[k - 1] - sung[k - 2], two = sung[k] - sung[k - 1];
                if (k - 2 > here || k < here) continue;
                if (Math.Abs(one) > 2 && Math.Abs(two) > 2 && Math.Sign(one) == Math.Sign(two) && Math.Abs(one + two) is not (7 or 8 or 9 or 12)) return false;
                // After a leap of a sixth or an octave the voice does not go further the same way.
                if (Math.Abs(one) >= 8 && Math.Sign(one) == Math.Sign(two)) return false;
            }
            if (QuaverWriting.BackAndForth(sung) || QuaverWriting.BackAndForthByLeap(sung)) return false;
            for (int k = 1; k + 2 < sung.Count; k++) if (QuaverWriting.NeighbourThenLeap(sung, k)) return false;
            // A tritone between the two ends of a movement in one direction.
            int turned = 0;
            for (int k = 1; k < sung.Count; k++)
            {
                bool turns = k == sung.Count - 1 || Math.Sign(sung[k + 1] - sung[k]) != Math.Sign(sung[k] - sung[k - 1]);
                if (!turns) continue;
                if (Math.Abs(sung[k] - sung[turned]) == 6 && turned <= here && k >= here) return false;
                turned = k;
            }
            return true;
        }

        // ── Beside the other voices ─────────────────────────────────────────────

        /// <summary>The new note beside the other voices: null where it is refused or clashes with none; otherwise the chord, the clash and
        /// whether the clashing notes are struck with it, how many they are, how they are reached, whether they hold as it goes on and how they go on themselves, each by its place in the counted lists.</summary>
        private (int Chord, int Clash, int Struck, int Count, int Partner, int End, int Step, int LeapOut)? Judged(int v, long changedFrom, long start, long end, int? from, int pitch, int? to, int composed, bool replaces, bool rested)
        {
            var at = Others(v, start);
            int lowest = at.Aggregate(pitch, (low, o) => Math.Min(low, _lines[o.Voice][o.Index].Pitch));
            var clashes = at.Where(o => Clash(pitch, _lines[o.Voice][o.Index].Pitch, lowest)).ToList();
            if (clashes.Count is 0 or > 2 || !Dissonant(clashes, pitch) || AgainstASuspension(clashes, start)) return null;
            if (!ChordsFound[Mod12(pitch - lowest)].Contains(at.Aggregate(1 << Mod12(pitch - lowest), (held, o) => held | 1 << Mod12(_lines[o.Voice][o.Index].Pitch - lowest)))) return null;
            foreach (var o in clashes) if (_lines[o.Voice][o.Index] is var struck && struck.Role is { Dissonance: not DissonanceRole.None }) return null;

            long crotchet = CrotchetAt(start);
            var times = new SortedSet<long> { changedFrom, start };
            for (int o = 0; o < _lines.Length; o++)
            {
                if (o == v) continue;
                var line = _lines[o];
                for (int k = FirstEndingAfter(line, start - crotchet); k < line.Count && line[k].Start < end + crotchet; k++)
                {
                    var note = line[k];
                    // Another voice's altered form of this note within a crotchet of it.
                    if (TwoForms(o, k, pitch)) return null;
                    if (note.End <= changedFrom || note.Start >= end) continue;
                    if (note.Written) return null;   // what a dissonance written before clashes with stays as it is
                    if (note.Role is { } role && (role.Cadence is not null || role.Dissonance is DissonanceRole.Suspension76 or DissonanceRole.Suspension43 or DissonanceRole.Suspension23
                            or DissonanceRole.Suspension98 or DissonanceRole.ConsonantFourth or DissonanceRole.CadentialTritone)) return null;
                    if (note.Start > changedFrom) times.Add(note.Start);
                    if (note.End < end) times.Add(note.End);
                    if (note.End <= start) continue;
                    // No crossing that the piece did not have.
                    if (note.Pitch != composed && note.Pitch != pitch && Math.Sign(note.Pitch - composed) != Math.Sign(note.Pitch - pitch)) return null;
                }
            }
            // While it sounds, and while the voice now rests: no clash but those it is struck with.
            foreach (long t in times)
            {
                if (t >= end) continue;
                bool sounds = t >= start;
                var others = Others(v, t).Select(o => _lines[o.Voice][o.Index]).ToList();
                int? now = sounds ? pitch : rested ? null : composed, was = replaces ? composed : null;
                int lowNow = others.Aggregate(now ?? int.MaxValue, (low, o) => Math.Min(low, o.Pitch)), lowWas = others.Aggregate(was ?? int.MaxValue, (low, o) => Math.Min(low, o.Pitch));
                for (int a = 0; a < others.Count; a++)
                {
                    if (sounds && t > start && Clash(pitch, others[a].Pitch, lowNow) && (others[a].Start > start || !Clash(pitch, others[a].Pitch, lowest))) return null;
                    for (int b = a + 1; b < others.Count; b++)
                        if (Clash(others[a].Pitch, others[b].Pitch, lowNow) && !Clash(others[a].Pitch, others[b].Pitch, lowWas)) return null;
                }
            }
            // Fifths or octaves in one direction, into it and out of it.
            foreach (var line in _lines.Where((_, o) => o != v))
            {
                if (from is { } left && IndexAt(line, start) is >= 0 and var k && k > 0 && line[k].Start == start && line[k - 1].End == start && Parallel(left, line[k - 1].Pitch, pitch, line[k].Pitch)) return null;
                if (to is { } goal && IndexAt(line, end) is >= 0 and var m && m > 0 && line[m].Start == end && line[m - 1].End == end && Parallel(pitch, line[m - 1].Pitch, goal, line[m].Pitch)) return null;
            }
            int sharpest = clashes.Min(o => Mod12(Math.Abs(_lines[o.Voice][o.Index].Pitch - pitch)) switch { 1 or 11 => 0, 2 or 10 => 1, _ => 2 });
            bool held = clashes.All(o => _lines[o.Voice][o.Index].Start < start), together = clashes.All(o => _lines[o.Voice][o.Index].Start == start);
            bool ByLeap((int Voice, int Index) o) => _lines[o.Voice] is var line && line[o.Index].Start == start
                && (o.Index == 0 || line[o.Index - 1].End != start || Math.Abs(line[o.Index].Pitch - line[o.Index - 1].Pitch) > 2);
            int GoesOn((int Voice, int Index) o) => _lines[o.Voice] is var line && o.Index + 1 < line.Count && line[o.Index + 1].Start == line[o.Index].End ? line[o.Index + 1].Pitch - line[o.Index].Pitch : 0;
            bool itself = to is { } after && Math.Abs(after - pitch) is 1 or 2, down = clashes.Any(o => GoesOn(o) is -1 or -2), up = clashes.Any(o => GoesOn(o) is 1 or 2);
            int holding = clashes.Count(o => _lines[o.Voice][o.Index].End > end);
            return (Chord(at.Select(o => _lines[o.Voice][o.Index].Pitch).Append(pitch), lowest), sharpest, together ? 0 : held ? 1 : 2,
                clashes.Count - 1, clashes.Any(ByLeap) ? 1 : 0, to is null ? 3 : holding == 0 ? 0 : holding == clashes.Count ? 1 : 2,
                (itself, down, up) switch { (true, true, _) => 2, (true, _, true) => 4, (true, _, _) => 0, (_, true, _) => 1, (_, _, true) => 5, _ => 3 }, clashes.Any(o => Math.Abs(GoesOn(o)) > 2) ? 1 : 0);
        }

        // The chords in which such a note stands in two of his 107 madrigals or more, by a leap or after a rest, his five voices read with every choice of
        // fewer voices that leaves the note, the lowest voice and one clash. First the chords with the new note lowest, then those with it a semitone over the lowest, and
        // so on (an octave more or less counts alike); in each the other tones in semitones over the lowest. Two madrigals whose printed parts do not fit together are left out.
        private static readonly HashSet<int>[] ChordsFound = new[]
        {
            "1, 2, 1 3, 2 3, 2 4, 5, 1 5, 2 5, 3 5, 1 3 5, 2 3 5, 6, 2 6, 4 6, 1 7, 2 7, 2 3 7, 2 4 7, 5 7, 1 8, 2 8, 1 3 8, 2 3 8, 5 8, 1 5 8, 2 9, 2 4 9, 5 9, 2 5 9, 6 9, 2 6 9, 10, 2 10, 3 10, 2 3 10, 4 10, 5 10, 7 10, 2 7 10, 3 7 10, 4 7 10, 5 7 10, 8 10, 3 8 10, 4 8 10, 5 8 10, 7 8 10, 3 7 8 10, 11, 2 11, 4 11, 2 4 11, 6 11, 4 6 11, 7 11, 4 7 11, 9 11, 4 9 11",
            "1, 1 3, 1 5, 1 8, 1 3 8, 1 5 8, 1 10, 1 5 10",
            "2, 2 3, 2 4, 2 5, 2 6, 2 7, 2 3 7, 2 4 7, 2 8, 2 9, 2 5 9, 2 6 9, 2 7 9, 2 10, 2 3 10, 2 5 10, 2 7 10, 2 11, 2 4 11, 2 6 11, 2 7 11, 2 4 7 11",
            "1 3, 2 3, 3 5, 1 3 5, 2 3 5, 1 3 7, 2 3 7, 3 5 7, 1 3 8, 2 3 8, 3 5 8, 2 3 10",
            "2 4, 4 5, 4 6, 2 4 7, 4 5 7, 2 4 9, 4 5 9, 4 6 9, 2 4 11, 4 6 11",
            "5, 1 5, 2 5, 3 5, 4 5, 5 7, 2 5 7, 5 8, 1 5 8, 3 5 8, 5 9, 2 5 9, 4 5 9, 5 7 9, 5 10, 1 5 10, 3 5 10",
            "6, 2 6, 3 6, 6 7, 6 8, 3 6 8, 6 11, 2 6 11",
            "5 7, 2 5 7, 3 5 7, 4 5 7, 6 7, 4 6 7, 7 8, 3 7 8, 5 7 8, 7 9, 3 7 9, 4 7 9, 5 7 10",
            "6 8, 3 6 8, 7 8, 3 7 8, 5 7 8, 8 10, 2 8 10, 3 8 10, 5 8 10, 7 8 10, 3 7 8 10",
            "7 9, 4 7 9, 5 7 9, 9 10, 2 9 10, 7 9 10",
            "10, 1 10, 2 10, 3 10, 2 3 10, 4 10, 5 10, 1 5 10, 2 5 10, 3 5 10, 7 10, 2 7 10, 3 7 10, 8 10",
            "11, 2 11, 4 11, 2 4 11, 6 11, 4 6 11, 7 11, 2 7 11, 4 7 11, 2 4 7 11",
        }.Select(row => row.Split(',').Select(chord => chord.Split(' ', StringSplitOptions.RemoveEmptyEntries).Aggregate(1, (held, tone) => held | 1 << int.Parse(tone))).ToHashSet()).ToArray();

        private static readonly int[] SeventhChords = { Tones(0, 4, 7, 10), Tones(0, 3, 7, 10), Tones(0, 4, 7, 11), Tones(0, 3, 7, 11), Tones(0, 3, 6, 10), Tones(0, 3, 6, 9), Tones(0, 4, 10), Tones(0, 3, 10), Tones(0, 4, 11) };
        private static int Tones(params int[] above) => above.Aggregate(0, (held, a) => held | 1 << a);

        /// <summary>0: a major or minor triad with its fifth lowest; 1: a seventh chord, whole or without its fifth; 2: another.</summary>
        private static int Chord(IEnumerable<int> pitches, int lowest)
        {
            int tones = pitches.Aggregate(0, (held, p) => held | 1 << Mod12(p - lowest));
            if (tones == Tones(0, 5, 9) || tones == Tones(0, 5, 8)) return 0;
            for (int root = 0; root < 12; root++)
                if (SeventhChords.Contains(((tones >> root) | (tones << (12 - root))) & 0xFFF)) return 1;
            return 2;
        }

        // ── Time ────────────────────────────────────────────────────────────────

        /// <summary>What sounds as a crotchet at that place of the composed piece.</summary>
        private long CrotchetAt(long at)
        {
            foreach (var part in _sounding)
                if (at >= part.Start && at < part.End && part.Length > 0) return (long)((Int128)(_semibreve / 4) * (part.End - part.Start) / part.Length);
            return _semibreve / 4;
        }

        /// <summary>A moment as it will sound, in crotchets from the bar's beginning.</summary>
        private double InTheBar(long at) => Math.Round(SoundingTime.Mapped(at, _sounding) / (_semibreve / 4.0) * 64) / 64 % 4;

        private bool OnACrotchet(long at) => InTheBar(at) % 1 == 0;

        /// <summary>That note of a voice and the pitch are two forms of one degree: C sharp and C, E flat and E, B flat and B; G sharp and G, or A flat and A,
        /// as the chord it is struck in names it.</summary>
        private bool TwoForms(int voice, int index, int pitch)
        {
            var note = _lines[voice][index];
            int other = Mod12(note.Pitch), own = Mod12(pitch);
            if (_mode.Contains(other)) return _flat >= 0 && (other, own) is var p && (p == (_flat, _flat + 1) || p == (_flat + 1, _flat));
            int tones = _lines.Aggregate(0, (held, line) => IndexAt(line, note.Start) is >= 0 and var k ? held | 1 << Mod12(line[k].Pitch) : held);
            bool rises = index + 1 < _lines[voice].Count && _lines[voice][index + 1] is var next && next.Start == note.End && next.Pitch == note.Pitch + 1;
            return own == AlteredNoteForms.Unaltered(other, tones, rises, _tonic);
        }

        public List<IReadOnlyList<VoiceEvent>> Lines()
            => _lines.Take(_own).Select(line => (IReadOnlyList<VoiceEvent>)line.Select(n =>
                n.Written ? QuaverWriting.Placed(n.From, n.Pitch, n.Start, n.End - n.Start, CounterpointNoteRole.Make(DissonanceRole.LeaptOrAfterRest))
                : n.End != End(n.From) ? QuaverWriting.Placed(n.From, n.Pitch, n.Start, n.End - n.Start, n.From.Role) : n.From).ToList()).ToList();
    }

    // ── Shared small readings ────────────────────────────────────────────────────

    private static long End(VoiceEvent e) => e.StartChronons + e.LengthChronons;
    private static int Mod12(int pitch) => ((pitch % 12) + 12) % 12;

    private static bool Clash(int a, int b, int lowest)
    {
        int apart = Mod12(Math.Abs(a - b));
        return apart is 1 or 2 or 10 or 11 || (apart is 5 or 6 && Math.Min(a, b) == lowest);
    }

    private static bool Parallel(int from, int otherFrom, int to, int otherTo)
        => from != to && otherFrom != otherTo && Math.Sign(to - from) == Math.Sign(otherTo - otherFrom)
           && Math.Abs(from - otherFrom) % 12 == Math.Abs(to - otherTo) % 12 && Math.Abs(to - otherTo) % 12 is 0 or 7;

    private static int FirstEndingAfter(List<Note> line, long at)
    {
        int low = 0, high = line.Count;
        while (low < high) { int middle = (low + high) / 2; if (line[middle].End <= at) low = middle + 1; else high = middle; }
        return low;
    }

    /// <summary>The note that sounds at that time; -1 where the line rests.</summary>
    private static int IndexAt(List<Note> line, long at) => FirstEndingAfter(line, at) is var i && i < line.Count && line[i].Start <= at ? i : -1;
}
