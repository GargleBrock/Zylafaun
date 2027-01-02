using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C204, ninth amendment (2026-12-25): THE CHROMATIC WRITING OF GESUALDO'S FIFTH AND SIXTH
// BOOKS, at his "yes, take the chromatic writing from Books V and VI".
//
// A CHROMATIC SUCCESSION is two major or minor triads, one after the other, whose tones no one
// diatonic scale holds (C major, E major; D minor, D major). Measured in the 44 madrigals of
// Books V and VI: 7 in 100 crotchets of music. Of 100 successions of triads 15 are chromatic,
// against 5 in Palestrina's Masses and 5 to 7 in Gesualdo's own first four books. Which triad
// follows which is measured too: a minor triad and the major one on the same root 1.7 in 100, two
// major triads a major third apart 2.6, a minor triad and the major one a whole tone above it 0.9,
// and so on.
//
// The search composes in the mode. This pass goes through the finished piece as a row of
// triads and raises or lowers one tone of a triad, or two, where that makes a succession of
// one of those kinds: E minor after C major becomes E major; the second half of a held D
// minor becomes D major. Every kind is wanted as often as it is measured, and what the piece
// holds already is counted, so the pass writes only what is missing.
//
// Where: in slow music for the most part. In Books V and VI 28 in 100 successions are chromatic
// (by another root movement than the fifth) where fewer than 1.5 notes are struck in a crotchet,
// 19 where 1.5 to 3 are, 5 in quicker music. A place is weighed by those numbers.
//
// He also stays outside the mode between one such succession and the next (E major, A major): 14
// triads in 100 crotchets hold a tone outside the signature. Each of those triads is wanted as
// often as it is measured, too.
//
// How long (twelfth amendment, 2026-12-26, at his "Lengthen the altered chords"): an altered triad lasts
// a minim or longer. In Books V and VI a triad with a tone outside the signature lasts a crotchet in 28
// of 100, a minim in 38, a semibreve in 15; the program had 41, 22 and 12 while any crotchet could be
// altered. The cadences bring the crotchets he has. Two preferences go with it: for a place in which no
// voice sings quick notes, and for one where the two triads of the chromatic succession last as his do
// (thirteenth amendment: the second lasts a minim in 43 of 100, a crotchet in 22, a semibreve in 19).
//
// HALF-STEP SLIDES (seventeenth amendment, 2026-12-27, his words: "two voices slide half step together into a
// distant chord where one of voices remains in mode while the other half steps onto an altered tone violates
// it"). A minor, B major: E falls to D sharp while C falls to B. E minor, C sharp major: G rises to G sharp while
// E rises to E sharp, which sounds as the F of the mode. Counted by the triad arrived at, in Books V and VI, and
// each wanted as often. A triad may become another one for the sake of a slide even where its tones change their
// letters: E minor becomes B major (E to D sharp, G to F sharp), F major C sharp major (A to G sharp, C to C sharp).
//
// NEAR A CADENCE (eighteenth amendment, 2026-12-28, his words: "within a measure or two of a cadence, we want
// to reduce the chromatic excursions. But that does not mean eliminate them"). In Books V and VI the triads
// outside the mode grow fewer over the last two measures before a cadence and are fewest in the last one; there
// are some even there. At each cadence it is drawn, for each of the four places near it, whether triads may be
// altered there. The cadence's own chords are free of it: the major triad on its goal, and the one on the fifth.
//
// What is refused: altering a note of a cadence's plan (but for the third of the triad it closes
// on) or with a dissonance role; dividing a note into parts shorter than a crotchet; the two
// forms of a degree (F and F sharp) sounding together; an augmented or a diminished interval in
// a voice, the chromatic semitone and the diminished fourth apart; fifths or octaves in one direction that
// the composed notes did not have; a triad further from the signature than Gesualdo goes. Not
// refused: the two forms of a degree one after the other in DIFFERENT voices (half of his
// successions have them so); the altered degree in two voices (his C sharps are doubled in a
// third of their time); a note of an imitation's entry, whose record then says that the entry
// was not sung as planned.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>How chromatic the piece is to be.</summary>
/// <param name="Per100Crotchets">The chromatic successions in 100 crotchets of the piece as it sounds; 0: nothing is altered.</param>
/// <param name="Kinds">The kinds of chromatic succession by name (<see cref="ChromaticSuccession"/>), each with its weight.</param>
/// <param name="Triads">The triads outside the signature by name (<see cref="AlteredTriads"/>), each with how many 100 crotchets are to hold; none given: Gesualdo's.</param>
/// <param name="FirstLengths">The weights of the length of the first triad of a succession; none given: Gesualdo's.</param>
/// <param name="SecondLengths">The weights of the length of the second.</param>
/// <param name="ByPace">The weights of slow, moderate and quick music.</param>
/// <param name="SlidesPer100Crotchets">The half-step slides of two voices in 100 crotchets; 0: they are neither sought nor avoided.</param>
/// <param name="Slides">The triads slid into by name, each with its weight.</param>
/// <param name="NearCadences">The shares of the cadences at which triads may be altered near them, by <see cref="AlteredTriads.NearCadences"/>; none given: at every cadence.</param>
public sealed record ChromaticShares(double Per100Crotchets, IReadOnlyDictionary<string, double> Kinds, IReadOnlyDictionary<string, double>? Triads = null,
    IReadOnlyDictionary<string, double>? FirstLengths = null, IReadOnlyDictionary<string, double>? SecondLengths = null, IReadOnlyDictionary<string, double>? ByPace = null,
    double SlidesPer100Crotchets = 0, IReadOnlyDictionary<string, double>? Slides = null, IReadOnlyDictionary<string, double>? NearCadences = null)
{
    public bool Any => Per100Crotchets > 0 && Kinds.Values.Any(w => w > 0) && (Triads is null || Triads.Values.Any(w => w > 0));
}

/// <summary>A kind of chromatic succession: whether each triad is major, and the movement of the
/// root in semitones upward, 0 to 11.</summary>
public readonly record struct ChromaticSuccession(bool FirstMajor, int RootUp, bool SecondMajor)
{
    private static readonly string[] Movements =
    {
        "on the same root", "a semitone up", "a whole tone up", "a minor third up", "a major third up", "a fourth up",
        "a tritone away", "a fourth down", "a major third down", "a minor third down", "a whole tone down", "a semitone down",
    };

    public string Name => $"{(FirstMajor ? "major" : "minor")}, then {(SecondMajor ? "major" : "minor")} {Movements[RootUp]}";

    /// <summary>Reads a kind's name: "major, then major a major third up". Throws
    /// <see cref="ArgumentException"/> when it is not one.</summary>
    public static ChromaticSuccession Read(string name)
    {
        foreach (bool first in new[] { true, false })
            foreach (bool second in new[] { true, false })
                for (int up = 0; up < 12; up++)
                    if (new ChromaticSuccession(first, up, second) is var kind && kind.Name == name && kind.IsChromatic) return kind;
        throw new ArgumentException($"\"{name}\" is not the name of a chromatic succession of two triads.");
    }

    /// <summary>No one diatonic scale holds the tones of both triads.</summary>
    public bool IsChromatic => Chromatic[(FirstMajor ? 24 : 0) + (SecondMajor ? 12 : 0) + RootUp];

    private static readonly int[] Scales = Enumerable.Range(0, 12).Select(tonic => new[] { 0, 2, 4, 5, 7, 9, 11 }.Aggregate(0, (held, step) => held | 1 << (tonic + step) % 12)).ToArray();
    private static readonly bool[] Chromatic = Enumerable.Range(0, 48).Select(k => (Tones(0, k >= 24) | Tones(k % 12, k % 24 >= 12)) is var tones && Scales.All(scale => (tones & ~scale) != 0)).ToArray();

    internal static int Tones(int root, bool major) => (1 << root % 12) | (1 << (root + (major ? 4 : 3)) % 12) | (1 << (root + 7) % 12);
}

/// <summary>A triad as altered: where it stands (in composed time), what it was and what it
/// became, by the pitch class of the root.</summary>
public sealed record AlteredTriad(long Start, long End, int RootBefore, int RootAfter, bool MajorAfter, int NotesAltered);

/// <summary>Writes Gesualdo's chromatic successions of triads into a finished piece.</summary>
public static class ChromaticTriadWriting
{
    /// <summary>The voices with the triads altered, and what was altered. <paramref name="alsoSounding"/>:
    /// the lines that sound with them and are not changed. <paramref name="sounding"/>: the parts of
    /// the piece that will last another time than they were composed.</summary>
    public static (List<IReadOnlyList<VoiceEvent>> Voices, List<AlteredTriad> Altered) Write(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> alsoSounding,
        IReadOnlyCollection<int> modePitchClasses, ChromaticShares shares, long seed, long semibreve,
        IReadOnlyList<SoundingPart>? sounding = null, IReadOnlyList<WrittenRun>? figures = null)
    {
        var altered = new List<AlteredTriad>();
        int tonic = CollectionTonic(modePitchClasses);
        if (!shares.Any || tonic < 0) return (voices.ToList(), altered);
        var writer = new Writer(voices, alsoSounding, tonic, seed, semibreve, sounding ?? Array.Empty<SoundingPart>()) { Figures = figures ?? Array.Empty<WrittenRun>() };
        writer.Plan(shares);
        while (altered.Count < MostAltered && writer.AlterOne() is { } one) altered.Add(one);
        return (altered.Count == 0 ? voices.ToList() : writer.Lines(), altered);
    }

    /// <summary>The piece as this pass reads it: its major and minor triads in order, with the pitch class
    /// of the root, and whether the triad follows the one before it at once.</summary>
    internal static List<(long Start, long End, int Root, bool Major, bool Follows)> Triads(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyCollection<int> modePitchClasses)
        => CollectionTonic(modePitchClasses) is >= 0 and var tonic
            ? new Writer(voices, Array.Empty<IReadOnlyList<VoiceEvent>>(), tonic, 0, 0, Array.Empty<SoundingPart>()).Read() : new();

    private const int MostAltered = 400;

    private static readonly int[] MajorSteps = { 0, 2, 4, 5, 7, 9, 11 };

    /// <summary>The tonic of the major scale whose seven tones the mode holds, or -1.</summary>
    internal static int CollectionTonic(IReadOnlyCollection<int> mode)
    {
        for (int t = 0; t < 12; t++) if (MajorSteps.All(s => mode.Contains((t + s) % 12))) return t;
        return -1;
    }

    // The chromatic successions of Books V and VI in 100 crotchets. Where fewer are asked for, fewer
    // triads outside the signature are wanted too, in proportion.
    private const double SuccessionsCounted = 7.0;

    // Not every place that is wanted is found, and the quick notes written afterwards hide some. Wanted
    // at about twice the number asked for, the finished pieces hold as many as before the twelfth amendment,
    // which leaves fewer places (1.28 times before it, 2.05 times before the eighteenth amendment, which takes
    // places near the cadences away).
    private const double WantedForOneFound = 2.636;

    // Fitted likewise: the slides the search has composed count among those wanted.
    private const double SlidesWantedForOneFound = 2.166;

    // Fitted to the lengths of his triads outside the signature, and of the two triads of a chromatic
    // succession, together with the rule that an altered triad lasts a minim or longer.
    private const double WithQuickNotesWeight = 0.1;

    /// <summary>A note as this pass sees it: its degree counted in letters from the bottom of the
    /// pitch range, and how far it is raised or lowered from the signature's form of it.</summary>
    private sealed record Note(long Start, long End, int Pitch, int Letter, int Raised, VoiceEvent From, bool Written);

    /// <summary>A stretch in which every note belongs to one triad. Root -1: none is told.</summary>
    private sealed record Harmony(long Start, long End, int Root, int Third, int Fifth)
    {
        public bool IsMajor => Root >= 0 && Third == 4 && Fifth == 7;
        public bool IsMinor => Root >= 0 && Third == 3 && Fifth == 7;
        public bool IsTriad => IsMajor || IsMinor;
    }

    private sealed record Choice(long Start, long End, Harmony Before, Harmony After, List<Note>?[] Changed, double Score, int Notes);

    private sealed class Writer
    {
        private readonly List<Note>[] _lines;
        private readonly int _own, _tonic;
        /// <summary>The statements of the quick figures (<see cref="QuickFigureWriting"/>), whose notes stay as they are.</summary>
        public IReadOnlyList<WrittenRun> Figures { get; init; } = Array.Empty<WrittenRun>();
        private readonly (int Low, int High)[] _ranges;
        private readonly long _semibreve;
        private readonly IReadOnlyList<SoundingPart> _sounding;
        private readonly Dictionary<ChromaticSuccession, double> _wanted = new();
        private readonly Dictionary<(int Root, bool Major), double> _wantedTriads = new();
        // The weights by length and by pace, in the order of AlteredTriads.Lengths and AlteredTriads.Paces.
        private double[] _firstLasts = { 1, 1, 1, 1, 1 }, _secondLasts = { 1, 1, 1, 1, 1 }, _byPace = { 1, 1, 1 };
        private List<Harmony> _harmonies = new();
        private Dictionary<ChromaticSuccession, int> _held = new();
        private Dictionary<(int Root, bool Major), int> _heldTriads = new();
        // The half-step slides by the triad arrived at; none wanted: they are not read.
        private readonly Dictionary<(int Root, bool Major), double> _wantedSlides = new();
        private Dictionary<(int Root, bool Major), int> _heldSlides = new();
        private ulong _state;
        // The arrivals of the cadences as they sound, in crotchets, with the root of the chord there; the shares near them, in the order of
        // AlteredTriads.NearCadences; null: a cadence changes nothing.
        private List<(double At, int Root, ulong Place)> _arrivals = new();
        private double[]? _nearCadences;
        private readonly ulong _seed;

        public Writer(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> also, int tonic, long seed, long semibreve, IReadOnlyList<SoundingPart> sounding)
        {
            _own = voices.Count; _tonic = tonic; _semibreve = semibreve; _sounding = sounding;
            _lines = voices.Concat(also).Select(l => l.Select(Read).ToList()).ToArray();
            // The seed is mixed first: seeds that follow one another would otherwise draw the same
            // numbers one place apart.
            _ranges = voices.Select(v => v.Count == 0 ? (0, 0) : (v.Min(e => e.Pitch), v.Max(e => e.Pitch))).ToArray();
            _state = Mixed(unchecked((ulong)seed * 0xD6E8FEB86659FD93UL + 0x204C9UL));
            _seed = _state;
        }

        // ── Letters and accidentals ─────────────────────────────────────────────

        // The degree of the signature's scale and the alteration of each pitch class above the
        // tonic: C sharp, F sharp, G sharp; E flat, B flat. A note this pass alters keeps its own
        // degree (D sharp, A sharp, A flat).
        private static readonly (int Degree, int Raised)[] Named =
            { (0, 0), (0, 1), (1, 0), (2, -1), (2, 0), (3, 0), (3, 1), (4, 0), (4, 1), (5, 0), (6, -1), (6, 0) };

        private Note Read(VoiceEvent e)
        {
            int above = e.Pitch - _tonic + 120, octave = above / 12;
            var (degree, raised) = Named[above % 12];
            return new Note(e.StartChronons, e.StartChronons + e.LengthChronons, e.Pitch, 7 * octave + degree, raised, e, false);
        }

        private int Natural(int degree) => (_tonic + MajorSteps[degree % 7]) % 12;

        // ── The plan ────────────────────────────────────────────────────────────

        private double Draw()
        {
            _state = unchecked(_state + 0x9E3779B97F4A7C15UL);
            return (Mixed(_state) >> 11) / (double)(1UL << 53);
        }

        private static ulong Mixed(ulong x)
        {
            x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL); x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBUL);
            return x ^ (x >> 31);
        }

        /// <summary>How many successions of each kind the piece is to hold, and how many of each triad
        /// outside the signature, by its length as it will sound; a part of one is drawn for.</summary>
        public void Plan(ChromaticShares shares)
        {
            double length = SoundingTime.Mapped(_lines.SelectMany(l => l).Select(n => n.End).DefaultIfEmpty(0).Max(), _sounding) / (_semibreve / 4.0);
            double crotchets = WantedForOneFound * length;
            double all = shares.Kinds.Values.Where(w => w > 0).Sum();
            foreach (var (name, weight) in shares.Kinds.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                if (weight <= 0) continue;
                _wanted[ChromaticSuccession.Read(name)] = Whole(crotchets * shares.Per100Crotchets / 100 * weight / all);
            }
            // A triad at weight 0 is not made. The drawing goes through all of them in one order.
            foreach (string name in AlteredTriads.Gesualdos.Keys)
            {
                double counted = (shares.Triads ?? AlteredTriads.Gesualdos).GetValueOrDefault(name), whole = Whole(crotchets * counted / 100 * shares.Per100Crotchets / SuccessionsCounted);
                if (counted > 0) _wantedTriads[AlteredTriads.Read(name)] = whole;
            }
            if (shares.SlidesPer100Crotchets > 0 && shares.Slides is { } slides && slides.Values.Where(w => w > 0).Sum() is > 0 and var together)
                foreach (string name in AlteredTriads.GesualdosSlides.Keys)
                    _wantedSlides[AlteredTriads.Read(name)] = Whole(length * SlidesWantedForOneFound * shares.SlidesPer100Crotchets / 100 * Math.Max(0, slides.GetValueOrDefault(name)) / together);
            Reread();
            _firstLasts = Weights(AlteredTriads.Lengths, shares.FirstLengths ?? AlteredTriads.GesualdosFirstLengths);
            _secondLasts = Weights(AlteredTriads.Lengths, shares.SecondLengths ?? AlteredTriads.GesualdosSecondLengths);
            _byPace = Weights(AlteredTriads.Paces, shares.ByPace ?? AlteredTriads.GesualdosByPace);
            if (shares.NearCadences is { } near && AlteredTriads.NearCadences.Any(place => near.GetValueOrDefault(place, 1) < 1))
            {
                _nearCadences = AlteredTriads.NearCadences.Select(place => near.GetValueOrDefault(place, 1)).ToArray();
                _arrivals = _lines.Take(_own).SelectMany(l => l).Where(n => CounterpointNoteRole.Read(n.From.Role) is { ClosesTheCadence: true }).Select(n => n.Start).Distinct().OrderBy(t => t)
                    .Select(at => (Sounding(at), _harmonies.FirstOrDefault(h => h.Start <= at && h.End > at)?.Root ?? -1, (ulong)at)).ToList();
            }
            static double[] Weights(IReadOnlyList<string> names, IReadOnlyDictionary<string, double> given) => names.Select(n => Math.Max(0, given.GetValueOrDefault(n))).ToArray();

            double Whole(double number) => Math.Floor(number) + (Draw() < number - Math.Floor(number) ? 1 : 0);
        }

        public List<(long Start, long End, int Root, bool Major, bool Follows)> Read()
        {
            Reread();
            var told = new List<(long, long, int, bool, bool)>();
            for (int i = 0; i < _harmonies.Count; i++)
                if (_harmonies[i] is { IsTriad: true } h) told.Add((h.Start, h.End, h.Root, h.IsMajor, i > 0 && Follows(i) && _harmonies[i - 1].IsTriad));
            return told;
        }

        private bool Follows(int i) => _harmonies[i - 1].End == _harmonies[i].Start;

        private void Reread()
        {
            _harmonies = Harmonies();
            _held = new Dictionary<ChromaticSuccession, int>();
            for (int i = 1; i < _harmonies.Count; i++)
                if (Follows(i) && Kind(_harmonies[i - 1], _harmonies[i]) is { } kind) _held[kind] = _held.GetValueOrDefault(kind) + 1;
            _heldTriads = _harmonies.Where(h => h.IsTriad && !InTheSignature(h)).GroupBy(Above).ToDictionary(g => g.Key, g => g.Count());
            if (_wantedSlides.Count > 0)
                _heldSlides = _harmonies.Where(h => h.IsTriad && !InTheSignature(h)).GroupBy(Above).ToDictionary(g => g.Key, g => g.Sum(SlidesWithin));
        }

        // ── Near a cadence ──────────────────────────────────────────────────────

        /// <summary>Whether a triad may be altered from that moment on: every cadence near it lets it. A cadence's own
        /// chords may always be made: the major triad on its fifth before it, and at the arrival the major triad on its goal.</summary>
        private bool LetByTheCadences(long start, Harmony form)
        {
            if (_nearCadences is null) return true;
            double here = Sounding(start);
            foreach (var (at, root, arrival) in _arrivals)
            {
                double crotchets = at - here;
                if (crotchets > 8 || crotchets < -4) continue;
                int place = crotchets > 4 ? 0 : crotchets > 0 ? 1 : crotchets == 0 ? 2 : 3;
                if (form.IsMajor && root >= 0 && (place == 2 && form.Root == root || place < 2 && form.Root == (root + 7) % 12)) continue;
                double draw = (Mixed(unchecked(_seed ^ arrival * 0x9E3779B97F4A7C15UL + (ulong)place)) >> 11) / (double)(1UL << 53);
                if (draw >= _nearCadences[place]) return false;
            }
            return true;
        }

        /// <summary>A moment as it will sound, in crotchets.</summary>
        private double Sounding(long at) => SoundingTime.Mapped(at, _sounding) / (_semibreve / 4.0);

        // ── Half-step slides ────────────────────────────────────────────────────

        private const double SlideWorth = 1;

        /// <summary>At that moment two voices move a semitone in one direction, one from a tone of the mode to a
        /// tone of the mode, the other from one to a tone outside it, and both stay there for a crotchet or longer.</summary>
        private bool SlidesInto(long at, List<Note>?[]? changed)
        {
            bool upWithin = false, upOut = false, downWithin = false, downOut = false;
            long crotchet = CrotchetAt(at);
            for (int v = 0; v < _lines.Length; v++)
            {
                var line = v < _own && changed?[v] is { } made ? made : _lines[v];
                int i = FirstEndingAfter(line, at);
                if (i == 0 || i >= line.Count || line[i].Start != at || line[i - 1].End != at || line[i].End - at < crotchet) continue;
                int by = line[i].Pitch - line[i - 1].Pitch;
                if (Math.Abs(by) != 1 || !OfTheSignature(line[i - 1].Pitch)) continue;
                bool within = OfTheSignature(line[i].Pitch);
                if (by > 0) { upWithin |= within; upOut |= !within; }
                else { downWithin |= within; downOut |= !within; }
            }
            return upWithin && upOut || downWithin && downOut;
        }

        /// <summary>The slides that arrive while the triad sounds: one, as a rule, where it begins.</summary>
        private int SlidesWithin(Harmony triad)
            => _lines.SelectMany(line => Enumerable.Range(FirstEndingAfter(line, triad.Start), line.Count - FirstEndingAfter(line, triad.Start)).Select(i => line[i])
                .TakeWhile(n => n.Start < triad.End)).Where(n => n.Start >= triad.Start && !OfTheSignature(n.Pitch)).Select(n => n.Start).Distinct().Count(at => SlidesInto(at, null));

        private bool OfTheSignature(int pitch) => Named[Mod12(pitch - _tonic)].Raised == 0;

        /// <summary>What one more slide into that triad is worth: the part of the wanted number that is missing; less
        /// than nothing where the piece has enough.</summary>
        private double WorthOfASlide(Harmony into)
        {
            if (!_wantedSlides.TryGetValue(Above(into), out double wanted)) return 0;
            double held = _heldSlides.GetValueOrDefault(Above(into));
            return held < wanted ? SlideWorth * (wanted - held) / wanted : -2 * SlideWorth;
        }

        /// <summary>What is lost with a slide the piece holds: nothing, and even a gain, where it has too many.</summary>
        private double LostWithASlide(Harmony into)
            => !_wantedSlides.TryGetValue(Above(into), out double wanted) ? 0 : _heldSlides.GetValueOrDefault(Above(into)) > wanted ? -SlideWorth : SlideWorth;

        /// <summary>What the slides gain by an alteration: those into the altered triad, and those out of it into the
        /// triad after it.</summary>
        private double GainedBySlides(Harmony here, Harmony? after, long start, long end, Harmony form, List<Note>?[] changed)
        {
            double gained = SlidesInto(start, changed) ? WorthOfASlide(form) : 0;
            if (start == here.Start && SlidesInto(start, null)) gained -= LostWithASlide(here);
            if (end == here.End && after is { IsTriad: true })
                gained += (SlidesInto(end, changed), SlidesInto(end, null)) switch { (true, false) => WorthOfASlide(after), (false, true) => -LostWithASlide(after), _ => 0 };
            return gained;
        }

        /// <summary>The triads this one can become for the sake of a slide, no tone moving by more than a semitone, where
        /// a tone changes its letter (E minor: B major, with E to D sharp and G to F sharp).
        /// <para>While a triad is held, the tone that does not slide may also go a whole tone or a third, to the
        /// tone of the new triad next to it (A minor, then B major: C to B, E to D sharp, and A to B or to F sharp).</para></summary>
        private IEnumerable<(int Root, bool Major, int[] Raised, int[] Letters, bool OnlyWhileHeld)> FormsForASlide(Harmony here)
        {
            if (_wantedSlides.Count == 0 || !here.IsTriad) yield break;
            int[] now = { here.Root, (here.Root + here.Third) % 12, (here.Root + here.Fifth) % 12 };
            var from = now.Select(tone => Named[Mod12(tone - _tonic)].Degree).ToArray();
            if (from.Distinct().Count() < 3) yield break;
            foreach (var ((above, major), wanted) in _wantedSlides)
            {
                if (_heldSlides.GetValueOrDefault((above, major)) >= wanted) continue;
                int root = (above + _tonic) % 12;
                var tones = new[] { root, (root + (major ? 4 : 3)) % 12, (root + 7) % 12 };
                int first = DegreeOfTheRoot(above, major);
                var near = Enumerable.Range(0, 3).Select(Near).ToArray();
                // Every tone a semitone away or the same, each going to another tone of the new triad.
                if (near.All(n => n is not null) && near.Select(n => n!.Value.To).Distinct().Count() == 3 && near.Any(n => n!.Value.Letter != 0))
                {
                    var (raised, letters) = (new int[7], new int[7]);
                    for (int k = 0; k < 3; k++) (raised[from[k]], letters[from[k]]) = (near[k]!.Value.By, near[k]!.Value.Letter);
                    yield return (root, major, raised, letters, false);
                }
                for (int far = 0; far < 3; far++)
                {
                    if (Enumerable.Range(0, 3).Any(k => k != far && near[k] is null)) continue;
                    var (raised, letters, reached) = (new int[7], new int[7], new bool[3]);
                    for (int k = 0; k < 3; k++) if (k != far) (raised[from[k]], letters[from[k]], reached[near[k]!.Value.To]) = (near[k]!.Value.By, near[k]!.Value.Letter, true);
                    for (int to = 0; to < 3; to++)
                    {
                        // The new triad has its root and its third.
                        if (!(reached[0] || to == 0) || !(reached[1] || to == 1)) continue;
                        int by = Mod12(tones[to] - now[far] + 5) - 5, letter = Mod7(first + 2 * to - from[far] + 3) - 3;
                        if ((Math.Abs(by), Math.Abs(letter)) is not ((2, 1) or (3, 2) or (4, 2)) || Math.Sign(by) != Math.Sign(letter)) continue;
                        var alsoRaised = (int[])raised.Clone(); var alsoLetters = (int[])letters.Clone();
                        alsoRaised[from[far]] = by; alsoLetters[from[far]] = letter;
                        yield return (root, major, alsoRaised, alsoLetters, true);
                    }
                }

                // The tone of the new triad a semitone away from the old one's, or the same.
                (int To, int By, int Letter)? Near(int k)
                {
                    for (int to = 0; to < 3; to++)
                    {
                        int by = Mod12(tones[to] - now[k] + 1) - 1, letter = Mod7(first + 2 * to - from[k] + 3) - 3;
                        if (Math.Abs(by) <= 1 && Math.Abs(letter) <= 1) return (to, by, by == 0 ? 0 : letter);
                    }
                    return null;
                }
            }
        }

        private static int Mod7(int value) => ((value % 7) + 7) % 7;

        /// <summary>The degree that names the root of a triad outside the signature: E flat and B flat major and the
        /// minor triads with a flat, all others with sharps.</summary>
        private static int DegreeOfTheRoot(int above, bool major)
            => Named[above] is { Raised: -1 } flat && !(major && above is 3 or 10 || !major && above == 10) ? (flat.Degree + 6) % 7 : Named[above].Degree;

        private static ChromaticSuccession? Kind(Harmony one, Harmony two)
            => one.IsTriad && two.IsTriad && new ChromaticSuccession(one.IsMajor, Mod12(two.Root - one.Root), two.IsMajor) is { IsChromatic: true } kind ? kind : null;

        // ── The piece as a row of triads ────────────────────────────────────────

        private List<Harmony> Harmonies()
        {
            var cuts = _lines.SelectMany(l => l).SelectMany(n => new[] { n.Start, n.End }).Distinct().OrderBy(t => t).ToArray();
            var made = new List<Harmony>();
            var at = new int[_lines.Length];
            int tones = 0; long from = 0, to = 0;
            void Close() { if (tones != 0) made.Add(Told(from, to, tones)); tones = 0; }
            for (int c = 0; c + 1 < cuts.Length; c++)
            {
                int here = 0;
                for (int v = 0; v < _lines.Length; v++)
                {
                    var line = _lines[v];
                    while (at[v] < line.Count && line[at[v]].End <= cuts[c]) at[v]++;
                    if (at[v] < line.Count && line[at[v]].Start <= cuts[c] && !PassesBy(line[at[v]])) here |= 1 << Mod12(line[at[v]].Pitch);
                }
                if (here == 0) { Close(); continue; }
                if (tones != 0 && InOneTriad(tones | here)) { tones |= here; to = cuts[c + 1]; continue; }
                Close();
                tones = here; from = cuts[c]; to = cuts[c + 1];
            }
            Close();
            return made;
        }

        /// <summary>A dissonance that passes by and does not belong to the triad it sounds with.</summary>
        private static bool PassesBy(Note note)
            => CounterpointNoteRole.Read(note.From.Role) is { } role && role.Dissonance is DissonanceRole.PassingTone or DissonanceRole.NeighborTone
                or DissonanceRole.Cambiata or DissonanceRole.EscapeTone or DissonanceRole.Anticipation;

        private static readonly (int Third, int Fifth)[] Triads = { (4, 7), (3, 7), (3, 6) };

        private static bool InOneTriad(int tones)
        {
            for (int root = 0; root < 12; root++)
                foreach (var (third, fifth) in Triads)
                    if ((tones & ~((1 << root) | (1 << (root + third) % 12) | (1 << (root + fifth) % 12))) == 0) return true;
            return false;
        }

        private static Harmony Told(long start, long end, int tones)
        {
            for (int root = 0; root < 12; root++)
                foreach (var (third, fifth) in Triads)
                {
                    int complete = (1 << root) | (1 << (root + third) % 12) | (1 << (root + fifth) % 12);
                    if (tones == complete || (fifth == 7 && tones == (complete & ~(1 << (root + fifth) % 12)))) return new Harmony(start, end, root, third, fifth);
                }
            return new Harmony(start, end, -1, 0, 0);
        }

        // ── One triad altered ───────────────────────────────────────────────────

        /// <summary>The next alteration, drawn among those that bring the piece nearer to the kinds
        /// it is to hold; null where there is none.</summary>
        public AlteredTriad? AlterOne()
        {
            Choice? best = null;
            for (int i = 0; i + 1 < _harmonies.Count; i++)   // the piece's last triad stays as it was composed
            {
                var here = _harmonies[i];
                if (here.Root < 0) continue;
                long crotchet = CrotchetAt(here.Start);
                long minim = 2 * crotchet;
                if (here.End - here.Start < minim || crotchet != CrotchetAt(here.End - 1)) continue;
                var before = i > 0 && Follows(i) ? _harmonies[i - 1] : null;
                var after = i + 1 < _harmonies.Count && Follows(i + 1) ? _harmonies[i + 1] : null;
                // An altered triad lasts a minim or longer; the part of a held triad left as composed a crotchet,
                // and before a silence of every voice a minim: the triad a chromatic succession ends on there
                // lasts a minim or longer in 131 of Gesualdo's 135, and in all 20 where only the third changes.
                long atLeast = after is null ? minim : crotchet;
                foreach (var (root, major, raised, letters, onlyWhileHeld) in FormsForASlide(here))
                {
                    if (HoldsAnAlteredNote(here)) break;
                    var form = Triad(here.Start, here.End, root, major);
                    double gain = Worth(form) + Worth(before, form) + Worth(form, after) - Lost(before, here) - Lost(here, after) - Lost(here);
                    if (!onlyWhileHeld) Consider(ref best, here, after, here.Start, here.End, form, raised, gain, Lengths(before, form) + Lengths(form, after), letters);
                    // The second part of a held triad: A minor, then C sharp major.
                    for (long t = (here.Start / crotchet + 1) * crotchet; t <= here.End - minim; t += crotchet)
                    {
                        if (t - here.Start < crotchet) continue;
                        var second = form with { Start = t };
                        Consider(ref best, here, after, t, here.End, form, raised, Worth(form) + Worth(here, form) + Worth(form, after) - Lost(here, after),
                            0.4 * Math.Log((double)Math.Min(t - here.Start, here.End - t) / crotchet) + Lengths(here with { End = t }, second) + Lengths(second, after), letters);
                    }
                }
                foreach (var (root, major, raised) in Forms(here))
                {
                    var form = Triad(here.Start, here.End, root, major);
                    double was = Lost(before, here) + Lost(here, after), triad = Worth(form);
                    Consider(ref best, here, after, here.Start, here.End, form, raised, triad + Worth(before, form) + Worth(form, after) - was - Lost(here), Lengths(before, form) + Lengths(form, after));
                    // A held triad changes its form while it is held. One altered before keeps its length.
                    if (!here.IsTriad || HoldsAnAlteredNote(here)) continue;
                    for (long t = (here.Start / crotchet + 1) * crotchet; t <= here.End - atLeast; t += crotchet)
                    {
                        if (t - here.Start < crotchet) continue;
                        double even = 0.4 * Math.Log((double)Math.Min(t - here.Start, here.End - t) / crotchet);
                        Harmony first = here with { End = t }, second = here with { Start = t };
                        if (here.End - t >= minim)
                            Consider(ref best, here, after, t, here.End, form, raised, triad + Worth(before, here) + Worth(here, form) + Worth(form, after) - was, even + Lengths(first, form with { Start = t }) + Lengths(form with { Start = t }, after));
                        if (t - here.Start >= minim)
                            Consider(ref best, here, after, here.Start, t, form, raised, triad + Worth(before, form) + Worth(form, here) + Worth(here, after) - was, even + Lengths(before, form with { End = t }) + Lengths(form with { End = t }, second));
                    }
                }
            }
            if (best is not { } chosen) return null;
            for (int v = 0; v < _own; v++) if (chosen.Changed[v] is { } line) _lines[v] = line;
            Reread();
            return new AlteredTriad(chosen.Start, chosen.End, chosen.Before.Root, chosen.After.Root, chosen.After.IsMajor, chosen.Notes);
        }

        private bool HoldsAnAlteredNote(Harmony here) => Holds(here.Start, here.End, n => n.Written);

        /// <summary>In that time a voice sings a note shorter than a crotchet, as it will sound.</summary>
        private bool HoldsAQuickNote(long start, long end)
        {
            long crotchet = CrotchetAt(start);
            return Holds(start, end, n => n.End - n.Start < crotchet);
        }

        private bool Holds(long start, long end, Func<Note, bool> which)
        {
            foreach (var line in _lines)
                for (int i = FirstEndingAfter(line, start); i < line.Count && line[i].Start < end; i++) if (which(line[i])) return true;
            return false;
        }

        /// <summary>What a chromatic succession gains or loses by how long its two triads last.</summary>
        private double Lengths(Harmony? one, Harmony? two)
            => one is not null && two is not null && Kind(one, two) is not null ? Math.Log(_firstLasts[Lasts(one)] * _secondLasts[Lasts(two)]) : 0;

        /// <summary>Under a minim as it will sound 0, under a dotted minim 1, under a semibreve 2, a semibreve 3, longer 4.</summary>
        private int Lasts(Harmony one)
        {
            double crotchets = (one.End - one.Start) / (double)CrotchetAt(one.Start);
            return crotchets < 2 ? 0 : crotchets < 3 ? 1 : crotchets < 4 ? 2 : crotchets < 4.01 ? 3 : 4;
        }

        private static Harmony Triad(long start, long end, int root, bool major) => new(start, end, root, major ? 4 : 3, 7);

        /// <summary>What one more succession of that kind is worth: the part of the wanted number that
        /// is missing; less than nothing where the piece has enough.</summary>
        private double Worth(Harmony? one, Harmony? two)
        {
            if (one is null || two is null || Kind(one, two) is not { } kind) return 0;
            double wanted = _wanted.GetValueOrDefault(kind), held = _held.GetValueOrDefault(kind);
            return held < wanted ? (wanted - held) / wanted : -1;
        }

        /// <summary>What is lost with a chromatic succession the piece holds already.</summary>
        private double Lost(Harmony? one, Harmony? two)
            => one is not null && two is not null && Kind(one, two) is { } kind ? _held.GetValueOrDefault(kind) > _wanted.GetValueOrDefault(kind) ? 0.3 : 1 : 0;

        /// <summary>What one more of that triad is worth, half as much as a succession; nothing where the
        /// signature holds it.</summary>
        private double Worth(Harmony triad)
        {
            if (InTheSignature(triad)) return 0;
            double wanted = _wantedTriads.GetValueOrDefault(Above(triad)), held = _heldTriads.GetValueOrDefault(Above(triad));
            return held < wanted ? TriadWorth * (wanted - held) / wanted : -TriadWorth;
        }

        private double Lost(Harmony triad)
            => !triad.IsTriad || InTheSignature(triad) || _heldTriads.GetValueOrDefault(Above(triad)) > _wantedTriads.GetValueOrDefault(Above(triad)) ? 0 : TriadWorth;

        private const double TriadWorth = 0.5;

        private (int Root, bool Major) Above(Harmony triad) => (Mod12(triad.Root - _tonic), triad.IsMajor);

        /// <summary>The major and minor triads that this one becomes when one of its tones, or two, are
        /// raised or lowered by a semitone, each tone keeping its letter: the root, whether major, and
        /// what is added to each degree of the scale.</summary>
        private IEnumerable<(int Root, bool Major, int[] Raised)> Forms(Harmony here)
        {
            var (degree, raisedRoot) = Named[Mod12(here.Root - _tonic)];
            int[] degrees = { degree, (degree + 2) % 7, (degree + 4) % 7 };
            int[] now = { here.Root, (here.Root + here.Third) % 12, (here.Root + here.Fifth) % 12 };
            // A triad whose tones do not stand on every other letter as they are read (one that was
            // altered before) is left as it is.
            var raisedNow = new int[3];
            for (int k = 0; k < 3; k++)
            {
                int apart = Mod12(now[k] - Natural(degrees[k]));
                if (apart is not (0 or 1 or 11)) yield break;
                raisedNow[k] = apart == 11 ? -1 : apart;
            }
            for (int r = -1; r <= 1; r++)
                for (int t = -1; t <= 1; t++)
                    for (int f = -1; f <= 1; f++)
                    {
                        int count = Math.Abs(r) + Math.Abs(t) + Math.Abs(f);
                        if (count is 0 or 3 || Math.Abs(raisedNow[0] + r) > 1 || Math.Abs(raisedNow[1] + t) > 1 || Math.Abs(raisedNow[2] + f) > 1) continue;
                        int root = Mod12(now[0] + r), third = Mod12(now[1] + t - root), fifth = Mod12(now[2] + f - root);
                        if (fifth != 7 || third is not (3 or 4)) continue;
                        // Its root is named as he names it: F sharp major is made from F sharp, A, C sharp,
                        // not from G, B flat, D lowered to G flat, B flat, D flat.
                        if (Named[Mod12(root - _tonic)].Degree != degree) continue;
                        var raised = new int[7];
                        raised[degrees[0]] = r; raised[degrees[1]] = t; raised[degrees[2]] = f;
                        yield return (root, third == 4, raised);
                    }
        }

        /// <summary>Judges one alteration and keeps it where it is better than the best before it.
        /// <paramref name="letters"/>: how many letters each degree moves; given only where the triad is altered for
        /// the sake of a half-step slide, and then refused without one.</summary>
        private void Consider(ref Choice? best, Harmony here, Harmony? after, long start, long end, Harmony form, int[] raised, double gain, double also, int[]? letters = null)
        {
            if (gain + Math.Max(0, WorthOfASlide(form)) < 0.05 || (!InTheSignature(form) && !_wantedTriads.ContainsKey(Above(form)))) return;
            if (!LetByTheCadences(start, form)) return;
            // A length or a pace at weight 0 is refused.
            if (double.IsNegativeInfinity(also) || _byPace[Pace(here) switch { < 1.5 => 0, < 3 => 1, _ => 2 }] is not (> 0 and var pace)) return;
            double score = also + (HoldsAQuickNote(start, end) ? Math.Log(WithQuickNotesWeight) : 0);

            var changed = new List<Note>?[_own];
            var where = new List<(int Degree, long Start, long End)>();
            for (int v = 0; v < _lines.Length; v++)
                if (!Altered(v, here, start, end, raised, letters, where, out var line)) return;
                else if (line is not null) changed[v] = line;
            if (where.Count == 0) return;
            if (_wantedSlides.Count > 0)
            {
                if (letters is not null && !SlidesInto(start, changed)) return;
                gain += GainedBySlides(here, after, start, end, form, changed);
                if (gain < 0.05) return;
            }
            score += Math.Log(gain);
            score += Math.Log(pace) - 0.5 * (where.Count - 1);
            foreach (var line in changed)
            {
                if (line is null) continue;
                if (Sung(line, start, end) is not { } moves) return;
                score += moves;
            }
            if (MakesParallels(changed, start, end)) return;
            score += -Math.Log(-Math.Log(Math.Clamp(Draw(), 1e-12, 1 - 1e-12)));
            if (best is null || score > best.Score) best = new Choice(start, end, here, form, changed, score, where.Count);
        }

        /// <summary>One voice with those degrees raised or lowered from <paramref name="start"/> to
        /// <paramref name="end"/>, a note that reaches beyond them divided there; null where it sings none of
        /// them. False where the alteration is refused.</summary>
        private bool Altered(int v, Harmony here, long start, long end, int[] raised, int[]? letters, List<(int Degree, long Start, long End)> where, out List<Note>? made)
        {
            var line = _lines[v];
            made = null;
            int i = FirstEndingAfter(line, start);
            for (; i < line.Count && line[i].Start < end; i++)
            {
                var note = line[i];
                int by = raised[note.Letter % 7];
                // Where letters change, every note must belong to the triad: a passing note would lose its step.
                if (letters is not null && Mod12(note.Pitch - here.Root) is var tone && tone != 0 && tone != here.Third && tone != here.Fifth) return false;
                if (by == 0) { made?.Add(note); continue; }
                int letter = note.Letter + (letters?[note.Letter % 7] ?? 0);
                // The degree is altered in every voice that sings it: its two forms never sound at once.
                if (v >= _own || !Alterable(note, here) || Figures.Any(f => f.Voice == v && f.Start < note.End && note.Start <= f.End) || note.Pitch + by < _ranges[v].Low - (letters is null ? 0 : 1) || note.Pitch + by > _ranges[v].High) return false;
                long from = Math.Max(note.Start, start), to = Math.Min(note.End, end);
                // A note is divided into parts of a crotchet or longer; an altered note that is not divided is a quaver or longer.
                bool divided = from > note.Start || note.End > to;
                if (to - from < CrotchetAt(from) / (divided ? 1 : 2) || (from > note.Start && from - note.Start < CrotchetAt(note.Start)) || (note.End > to && note.End - to < CrotchetAt(to))) return false;
                made ??= line.GetRange(0, i);
                if (from > note.Start) made.Add(note with { End = from });
                made.Add(note with { Start = from, End = to, Pitch = note.Pitch + by, Letter = letter, Raised = note.Pitch + by - _tonic + 120 - 12 * (letter / 7) - MajorSteps[letter % 7], Written = true });
                if (note.End > to) made.Add(note with { Start = to });
                where.Add((note.Letter % 7, from, to));
            }
            made?.AddRange(line.GetRange(i, line.Count - i));
            return true;
        }

        private bool InTheSignature(Harmony triad)
        {
            int scale = 0;
            foreach (int step in MajorSteps) scale |= 1 << (_tonic + step) % 12;
            return (ChromaticSuccession.Tones(triad.Root, triad.IsMajor) & ~scale) == 0;
        }

        /// <summary>A note with no part in a cadence's plan or a dissonance, and not altered already. The third of the triad a cadence closes on may be altered.</summary>
        private static bool Alterable(Note note, Harmony here)
            => !note.Written && (CounterpointNoteRole.Read(note.From.Role) is not { } role
                || (role.Dissonance == DissonanceRole.None && (role.Cadence is null || role.ClosesTheCadence && Mod12(note.Pitch - here.Root) == here.Third)));

        /// <summary>What sounds as a crotchet at that place of the composed piece.</summary>
        private long CrotchetAt(long at)
        {
            foreach (var part in _sounding)
                if (at >= part.Start && at < part.End && part.Length > 0) return (long)((Int128)(_semibreve / 4) * (part.End - part.Start) / part.Length);
            return _semibreve / 4;
        }

        /// <summary>The notes struck in a crotchet, as it will sound, in a stretch of a semibreve around
        /// the triad or in the triad where it is longer.</summary>
        private double Pace(Harmony here)
        {
            long crotchet = CrotchetAt(here.Start), middle = (here.Start + here.End) / 2;
            long from = Math.Min(here.Start, middle - 2 * crotchet), to = Math.Max(here.End, middle + 2 * crotchet);
            int struck = 0;
            foreach (var line in _lines)
                for (int i = FirstEndingAfter(line, from); i < line.Count && line[i].Start < to; i++) if (line[i].Start >= from) struck++;
            return struck / ((to - from) / (double)crotchet);
        }

        // ── The voices' moves ───────────────────────────────────────────────────

        /// <summary>How well the voice sings into and out of its altered notes; null where a move is
        /// refused.</summary>
        private static double? Sung(List<Note> line, long start, long end)
        {
            double score = 0;
            for (int i = Math.Max(0, FirstEndingAfter(line, start - 1) - 1); i + 1 < line.Count && line[i].Start < end; i++)
            {
                var one = line[i]; var two = line[i + 1];
                // C, C sharp, C: 7 of 100 of his chromatic semitones go back at once.
                if (i + 2 < line.Count && two.Written && two.Raised != one.Raised && one.Letter == two.Letter && line[i + 2].Pitch == one.Pitch
                    && one.End == two.Start && two.End == line[i + 2].Start) score -= 1.5;
                if (one.End != two.Start || !(one.Written && one.Start >= start || two.Written && two.Start >= start && two.Start < end)) continue;
                if (Move(one, two) is not { } move) return null;
                score += move;
            }
            return score;
        }

        // A raised note goes on by a semitone up in 28 of 100, on the same pitch in 24, by a step
        // down in 6, a chromatic semitone down in 5, a minor third up in 4; it is reached from the
        // semitone above in 25, on the same pitch in 24, from a tone below in 11, from the third
        // above in 8, by the chromatic semitone in 8. A lowered note is the same turned about.
        private static double? Move(Note one, Note two)
        {
            int letters = two.Letter - one.Letter, semitones = two.Pitch - one.Pitch;
            int far = Math.Abs(semitones);
            bool plain = letters == 0 ? far <= 1 : Math.Sign(letters) == Math.Sign(semitones) && (Math.Abs(letters), far) switch
            {
                (1, 1 or 2) or (2, 3 or 4) or (3, 5) or (4, 7) or (5, 8) or (7, 12) => true,
                _ => false,
            };
            // A diminished fourth (C down to G sharp) leads into 2 of 100 of his raised notes.
            bool diminishedFourth = Math.Abs(letters) == 3 && far == 4 && Math.Sign(letters) == Math.Sign(semitones);
            if (!plain && !diminishedFourth) return null;
            double score = diminishedFourth ? -1 : 0;
            if (one.Written && one.Raised != 0)
                score += (one.Raised * semitones, letters) switch { (0, _) => -0.2, (1, 0) => -0.8, (-1, 0) => -0.8, (1, _) => 0, (-2, _) => -1.3, (3, _) => -1.6, _ => -2.2 };
            if (two.Written && two.Raised != 0)
                score += (two.Raised * semitones, letters) switch { (0, _) => -0.2, (1, 0) => 0, (-1, 0) => -0.8, (-1, _) => 0, (2, _) => -0.5, (-3, _) => -0.9, _ => -2 };
            return score;
        }

        /// <summary>Fifths or octaves in one direction, into or out of an altered note, that the notes
        /// as they were did not make.</summary>
        private bool MakesParallels(List<Note>?[] changed, long start, long end)
        {
            for (int v = 0; v < _own; v++)
            {
                if (changed[v] is not { } line) continue;
                for (int i = Math.Max(1, FirstEndingAfter(line, start - 1)); i < line.Count && line[i].Start <= end; i++)
                {
                    long at = line[i].Start;
                    if (line[i - 1].End != at || !(line[i].Written || line[i - 1].Written)) continue;
                    for (int o = 0; o < _lines.Length; o++)
                    {
                        if (o == v) continue;
                        var other = o < _own && changed[o] is { } also ? also : _lines[o];
                        int there = FirstEndingAfter(other, at);
                        if (there == 0 || there >= other.Count || other[there].Start != at || other[there - 1].End != at) continue;
                        if (Parallel(line[i - 1].Pitch, other[there - 1].Pitch, line[i].Pitch, other[there].Pitch)) return true;
                    }
                }
            }
            return false;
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

        /// <summary>The voices as they are now. Every note of an imitation's entry that holds an altered
        /// note says in its record that the entry was not sung as it was planned.</summary>
        public List<IReadOnlyList<VoiceEvent>> Lines()
        {
            var made = new List<IReadOnlyList<VoiceEvent>>(_own);
            foreach (var line in _lines.Take(_own))
            {
                var changed = line.Where(n => n.Written).Select(n => EntryOf(n.From.Role)).Where(e => e is not null).ToHashSet();
                made.Add(line.Select(n =>
                {
                    var role = EntryOf(n.From.Role) is { } entry && changed.Contains(entry) ? NotAsPlanned(n.From.Role) : n.From.Role;
                    return n.Written || n.Start != n.From.StartChronons || n.End != n.From.StartChronons + n.From.LengthChronons || role != n.From.Role
                        ? QuaverWriting.Placed(n.From, n.Pitch, n.Start, n.End - n.Start, role) : n.From;
                }).ToList());
            }
            return made;
        }

        private static (int Point, int Ordinal)? EntryOf(Zylafaun.Models.NoteRoleRecord record)
            => CounterpointNoteRole.Read(record)?.Entry is { State: ImitationEntryState.Realized } entry ? (entry.Point, entry.Ordinal) : null;

        private static Zylafaun.Models.NoteRoleRecord NotAsPlanned(Zylafaun.Models.NoteRoleRecord record)
            => CounterpointNoteRole.Read(record) is { Entry: { } entry } role
                ? CounterpointNoteRole.Make(role.Dissonance, role.Cadence, role.Device, role.Figure, role.FigureIndex, role.ClosesTheCadence,
                    entry with { State = ImitationEntryState.Unrealized }) : record;
    }

    private static int Mod12(int value) => ((value % 12) + 12) % 12;
}
