using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Composing
{
    /// <summary>What is chosen at a given melody's rest of a whole note's equivalent or longer
    /// (ruling C165 seventh amendment): the melody is counted as still sounding through the
    /// rest, or as having left there.</summary>
    public enum GivenMelodyRestChoice
    {
        SoundsThrough,
        HasLeft,
    }

    /// <summary>One given melody of the passage the agent is applied over: its notes' starts and
    /// lengths in chronons from the passage's start. The notes are never changed (C126).</summary>
    public sealed record GivenMelodyOfThePassage(string Name, IReadOnlyList<(long Start, long Length)> Notes);

    /// <summary>A rest inside a given melody: the silence between the end of one note and the
    /// start of the next. <see cref="Limit"/> is the melody's own limit, the unit the rest is
    /// measured in: a whole note's equivalent is four of it, two measures eight.</summary>
    public sealed record GivenMelodyRest(int Melody, string MelodyName, long Start, long Length, long Limit)
    {
        public long End => Start + Length;

        /// <summary>The rest's length in whole notes' equivalents (four times the limit).</summary>
        public double WholeNotes => Length / (4.0 * Limit);

        /// <summary>Ruling C168: where the melody stands in a score, the place of the rest's
        /// start there in words (its measure and beat), for the dialog that puts the rest to
        /// the user. Null where the melody stands on no score (an Audit).</summary>
        public string? PlaceInTheScore { get; init; }
    }

    /// <summary>The user's answer at such a rest: the choice, and whether the user wants to be
    /// asked at each such rest (C165 eighth amendment). Where the user does not, the choice is
    /// applied without a notice until a rest of two measures or longer that no other given
    /// melody sounds through (ninth amendment).</summary>
    public sealed record GivenMelodyRestAnswer(GivenMelodyRestChoice Choice, bool AskEachTime);

    /// <summary>One stretch of the passage: a time over which the same given melodies sound.
    /// <see cref="Limit"/> is what the generated voices take there as their crotchet;
    /// <see cref="LimitIsItsOwn"/> is false where the stretch holds too few given notes for a
    /// limit of its own and keeps the limit of the stretch before it (or, before the first
    /// such stretch, of the first stretch to come).</summary>
    public sealed record PassageStretch(
        long Start, long End, long Limit, bool LimitIsItsOwn, int GivenNotes, IReadOnlyList<int> Melodies);

    /// <summary>One rest of a whole note's equivalent or longer, what was chosen at it, and
    /// whether the user was asked there.</summary>
    public sealed record GivenMelodyRestDecision(GivenMelodyRest Rest, GivenMelodyRestChoice Choice, bool Asked);

    /// <summary>What the scouting pass found (ruling C165 and its amendments).</summary>
    public sealed record PassageScouting(
        IReadOnlyList<PassageStretch> Stretches,
        IReadOnlyList<long> MelodyLimits,
        bool EveryMelodyInChantNoteLengths,
        IReadOnlyList<GivenMelodyRestDecision> RestDecisions)
    {
        /// <summary>True where the agent proceeds as it did before the scouting pass existed:
        /// every given melody is in chant note lengths and the limit is a crotchet throughout.</summary>
        public bool AsNow => EveryMelodyInChantNoteLengths && Stretches.All(s => s.Limit == PassageScout.Crotchet);

        public int TimesAsked => RestDecisions.Count(d => d.Asked);

        /// <summary>The stretches in words, for the Inspector.</summary>
        public string Report()
        {
            string Length(long chronons) => (chronons / (double)PassageScout.Crotchet).ToString("0.###");
            return string.Join("; ", Stretches.Select(s =>
                $"{Length(s.Start)} to {Length(s.End)} crotchets: {s.GivenNotes} given note(s), limit {Length(s.Limit)} crotchet(s)"
                + (s.LimitIsItsOwn ? "" : " (kept)")))
                + (RestDecisions.Count == 0 ? ""
                    : $"; {RestDecisions.Count} rest(s) of a whole note's equivalent or longer, "
                      + $"{RestDecisions.Count(d => d.Choice == GivenMelodyRestChoice.HasLeft)} counted as the melody leaving, asked {TimesAsked} time(s)");
        }
    }

    /// <summary>
    /// The scouting pass (ruling C165, 2026-12-02, "The agent must begin by analyzing the passage
    /// over which it is applied", and its amendments to the eleventh, 2026-12-03). It reads the
    /// given melodies of the passage and changes none of them. What it decides:
    /// <list type="number">
    /// <item>Each melody's ORDINARY NOTE: the shortest note length that at least half of its
    /// notes do not exceed (third amendment). Its LIMIT is that length where it is shorter
    /// than a crotchet, and a crotchet otherwise.</item>
    /// <item>A melody is IN CHANT NOTE LENGTHS where no note of it is shorter than its limit,
    /// every note starts on the limit's beat and every note lasts a whole number of the limit.
    /// Where every given melody is, nothing is asked (tenth amendment).</item>
    /// <item>RESTS. Shorter than a whole note's equivalent (four times the melody's limit):
    /// the melody sounds through. A whole note's equivalent or longer: the user chooses, and
    /// may choose not to be asked each time (seventh, eighth). That choice is then applied
    /// without a notice at every such rest shorter than two measures (eight times the limit);
    /// at a rest of two measures or longer the user is asked again, unless another given
    /// melody sounds through that rest (ninth). With no one to ask: sounds through.</item>
    /// <item>STRETCHES: the passage is cut wherever the given melodies that sound change.</item>
    /// <item>Each stretch's LIMIT: the half rule over all the given notes that begin in it,
    /// counted together (fifth amendment). A stretch with fewer given notes than the least
    /// count (sixth: 12, 16 or 24, not decided) keeps the limit of the stretch before it; so
    /// does a stretch where no given melody sounds (eleventh).</item>
    /// </list>
    /// </summary>
    public static class PassageScout
    {
        public static readonly long Crotchet = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);

        /// <summary>The shortest note length that at least half of the notes do not exceed; a
        /// crotchet where there are no notes.</summary>
        public static long OrdinaryNote(IEnumerable<long> lengths)
        {
            var sorted = lengths.OrderBy(x => x).ToList();
            return sorted.Count == 0 ? Crotchet : sorted[(sorted.Count + 1) / 2 - 1];
        }

        /// <summary>The limit the notes give: their ordinary note, never longer than a crotchet.</summary>
        public static long LimitOf(IEnumerable<long> lengths) => Math.Min(OrdinaryNote(lengths), Crotchet);

        /// <summary>Whether the notes are in chant note lengths against <paramref name="limit"/>.
        /// The beats are counted from the passage's start, or from the first note where the
        /// melody does not start on one.</summary>
        public static bool InChantNoteLengths(IReadOnlyList<(long Start, long Length)> notes, long limit)
        {
            if (notes.Count == 0) return true;
            long first = notes.Min(n => n.Start);
            return notes.All(n => n.Length >= limit && n.Length % limit == 0)
                && (notes.All(n => n.Start % limit == 0) || notes.All(n => (n.Start - first) % limit == 0));
        }

        /// <summary>
        /// Scout the passage. <paramref name="leastGivenNotes"/> is the least number of given
        /// notes a stretch needs for a limit of its own; <paramref name="ask"/> puts a rest to
        /// the user and is null where no one can be asked.
        /// </summary>
        public static PassageScouting Scout(
            IReadOnlyList<GivenMelodyOfThePassage> melodies, long passageEnd, int leastGivenNotes,
            Func<GivenMelodyRest, GivenMelodyRestAnswer>? ask)
        {
            if (melodies is null) throw new ArgumentNullException(nameof(melodies));
            var notes = melodies.Select(m => m.Notes.OrderBy(n => n.Start).ToList()).ToList();
            var limits = notes.Select(n => LimitOf(n.Select(x => x.Length))).ToList();
            bool chant = Enumerable.Range(0, notes.Count).All(i => InChantNoteLengths(notes[i], limits[i]));
            foreach (var n in notes)
                if (n.Count > 0) passageEnd = Math.Max(passageEnd, n.Max(x => x.Start + x.Length));

            // The rests of each melody, in the order they begin.
            var rests = new List<GivenMelodyRest>();
            for (int m = 0; m < notes.Count; m++)
            {
                long lastEnd = long.MinValue;
                foreach (var (start, length) in notes[m])
                {
                    if (lastEnd != long.MinValue && start > lastEnd)
                        rests.Add(new GivenMelodyRest(m, melodies[m].Name, lastEnd, start - lastEnd, limits[m]));
                    lastEnd = Math.Max(lastEnd, start + length);
                }
            }
            rests = rests.OrderBy(r => r.Start).ThenBy(r => r.Melody).ToList();

            var chosen = new Dictionary<(int Melody, long Start), GivenMelodyRestChoice>();
            var decisions = new List<GivenMelodyRestDecision>();
            GivenMelodyRestChoice? standing = null;

            // Whether another given melody is counted as sounding at every moment of the rest:
            // by its notes, by its rests shorter than a whole note's equivalent, and by its
            // longer rests as the choices made (or the choice in force) have them.
            bool AnotherSoundsThrough(GivenMelodyRest rest)
            {
                for (int b = 0; b < notes.Count; b++)
                {
                    if (b == rest.Melody || notes[b].Count == 0) continue;
                    if (notes[b][0].Start > rest.Start || notes[b].Max(n => n.Start + n.Length) < rest.End) continue;
                    bool through = true;
                    foreach (var other in rests)
                    {
                        if (other.Melody != b || other.Start >= rest.End || other.End <= rest.Start) continue;
                        if (other.Length < 4 * other.Limit) continue;
                        if (chosen.TryGetValue((b, other.Start), out var made))
                        {
                            if (made == GivenMelodyRestChoice.SoundsThrough) continue;
                        }
                        else if (other.Length < 8 * other.Limit && standing == GivenMelodyRestChoice.SoundsThrough) continue;
                        through = false;
                        break;
                    }
                    if (through) return true;
                }
                return false;
            }

            foreach (var rest in rests)
            {
                if (rest.Length < 4 * rest.Limit) continue;       // the program decides: sounds through
                GivenMelodyRestChoice choice;
                bool asked = false;
                if (chant || ask is null) choice = GivenMelodyRestChoice.SoundsThrough;
                else if (standing is { } held && (rest.Length < 8 * rest.Limit || AnotherSoundsThrough(rest))) choice = held;
                else
                {
                    var answer = ask(rest);
                    asked = true;
                    choice = answer.Choice;
                    standing = answer.AskEachTime ? null : answer.Choice;
                }
                chosen[(rest.Melody, rest.Start)] = choice;
                decisions.Add(new GivenMelodyRestDecision(rest, choice, asked));
            }

            // Where each melody sounds: from its first note to its last, less the rests it left at.
            var sounding = new List<List<(long Start, long End)>>();
            for (int m = 0; m < notes.Count; m++)
            {
                var spans = new List<(long Start, long End)>();
                if (notes[m].Count > 0)
                {
                    long from = notes[m][0].Start;
                    foreach (var rest in rests)
                    {
                        if (rest.Melody != m || !chosen.TryGetValue((m, rest.Start), out var made)
                            || made != GivenMelodyRestChoice.HasLeft) continue;
                        spans.Add((from, rest.Start));
                        from = rest.End;
                    }
                    spans.Add((from, notes[m].Max(n => n.Start + n.Length)));
                }
                sounding.Add(spans);
            }

            var cuts = new SortedSet<long> { 0, passageEnd };
            foreach (var spans in sounding)
                foreach (var (start, end) in spans)
                {
                    if (start > 0 && start < passageEnd) cuts.Add(start);
                    if (end > 0 && end < passageEnd) cuts.Add(end);
                }

            var edges = cuts.ToList();
            var found = new List<(long Start, long End, List<int> Melodies, List<long> Lengths)>();
            for (int i = 0; i + 1 < edges.Count; i++)
            {
                long a = edges[i], b = edges[i + 1];
                var here = Enumerable.Range(0, notes.Count)
                    .Where(m => sounding[m].Any(s => s.Start <= a && s.End >= b)).ToList();
                var lengths = here.SelectMany(m => notes[m].Where(n => n.Start >= a && n.Start < b).Select(n => n.Length)).ToList();
                found.Add((a, b, here, lengths));
            }

            // The limits: a stretch's own where it holds notes enough, else the one before it.
            var own = found.Select(f => f.Lengths.Count > 0 && f.Lengths.Count >= leastGivenNotes
                ? LimitOf(f.Lengths) : (long?)null).ToList();
            long opening = own.FirstOrDefault(l => l is not null)
                ?? LimitOf(notes.SelectMany(n => n.Select(x => x.Length)));
            var stretches = new List<PassageStretch>();
            long inForce = opening;
            for (int i = 0; i < found.Count; i++)
            {
                if (own[i] is long l) inForce = l;
                stretches.Add(new PassageStretch(found[i].Start, found[i].End, inForce, own[i] is not null,
                    found[i].Lengths.Count, found[i].Melodies));
            }
            return new PassageScouting(stretches, limits, chant, decisions);
        }

        /// <summary>
        /// The melody as the search hears it (the session's choice, named in the ruling C165
        /// eleventh amendment's build): the search works on the crotchet's beat, so a note is
        /// heard from the first beat at which it sounds to the beat at or after its end; a
        /// note that begins and ends between two beats is not heard. Every note still sounds
        /// in the finished piece as it was given; the generated voices hold through the notes
        /// that are not heard. <paramref name="melody"/> is in the search's time. Returned as
        /// it is where every note already stands on the beat in whole crotchets.
        /// </summary>
        public static IReadOnlyList<VoiceEvent> HeardOnTheBeat(IReadOnlyList<VoiceEvent> melody, out int notHeard)
        {
            notHeard = 0;
            long c = Crotchet;
            if (melody.All(e => e.StartChronons % c == 0 && e.LengthChronons % c == 0)) return melody;
            static long Up(long t, long unit) => (t + unit - 1) / unit * unit;
            var heard = new List<VoiceEvent>();
            foreach (var e in melody.OrderBy(e => e.StartChronons))
            {
                long start = Up(e.StartChronons, c), end = Up(e.StartChronons + e.LengthChronons, c);
                if (heard.Count > 0) start = Math.Max(start, heard[^1].StartChronons + heard[^1].LengthChronons);
                if (end <= start) { notHeard++; continue; }
                heard.Add(e with { StartChronons = start, LengthChronons = end - start });
            }
            return heard;
        }
    }

    /// <summary>
    /// The passage's time against the search's time (ruling C165). The search generates on the
    /// crotchet; in a stretch whose limit is shorter than a crotchet the limit is the search's
    /// crotchet, so the passage is heard there at crotchet-over-limit times its lengths and
    /// what the search generates is put on the page at limit-over-crotchet of its lengths: the
    /// given melody stands untouched and the generated voices are in notes that much shorter.
    /// The map is in pieces, one for each run of stretches with the same limit; a piece's
    /// start is moved to the nearest beat of the piece before it, so every piece begins on a
    /// crotchet of the search.
    /// </summary>
    public sealed class PassageTimeMap
    {
        private readonly long[] _page;
        private readonly long[] _search;
        private readonly long[] _limit;

        private PassageTimeMap(long[] page, long[] search, long[] limit)
        {
            _page = page;
            _search = search;
            _limit = limit;
        }

        /// <summary>The map for the stretches; null where the limit is a crotchet throughout
        /// (the two times are then the same).</summary>
        public static PassageTimeMap? From(IReadOnlyList<PassageStretch> stretches)
        {
            var page = new List<long>();
            var limit = new List<long>();
            foreach (var s in stretches)
            {
                if (limit.Count == 0) { page.Add(0); limit.Add(s.Limit); continue; }
                if (limit[^1] == s.Limit) continue;
                long before = limit[^1];
                long steps = (s.Start - page[^1] + before / 2) / before;
                if (steps <= 0) { limit[^1] = s.Limit; continue; }      // the piece before is too short to stand
                page.Add(page[^1] + steps * before);
                limit.Add(s.Limit);
            }
            if (limit.Count == 0 || limit.All(l => l == PassageScout.Crotchet)) return null;
            var search = new long[page.Count];
            for (int i = 1; i < page.Count; i++)
                search[i] = checked(search[i - 1] + (page[i] - page[i - 1]) / limit[i - 1] * PassageScout.Crotchet);
            return new PassageTimeMap(page.ToArray(), search, limit.ToArray());
        }

        /// <summary>The number of pieces the map is in.</summary>
        public int Pieces => _page.Length;

        /// <summary>A time of the passage, in the search's time.</summary>
        public long ToSearch(long page)
        {
            int i = PieceAt(_page, page);
            return _search[i] + Scaled(page - _page[i], PassageScout.Crotchet, _limit[i]);
        }

        /// <summary>A time of the search, on the page.</summary>
        public long ToPage(long search)
        {
            int i = PieceAt(_search, search);
            return _page[i] + Scaled(search - _search[i], _limit[i], PassageScout.Crotchet);
        }

        private static int PieceAt(long[] starts, long time)
        {
            int i = starts.Length - 1;
            while (i > 0 && starts[i] > time) i--;
            return i;
        }

        private static long Scaled(long amount, long times, long over)
        {
            Int128 product = (Int128)amount * times;
            Int128 half = over / 2;
            return (long)(product >= 0 ? (product + half) / over : -((-product + half) / over));
        }
    }
}
