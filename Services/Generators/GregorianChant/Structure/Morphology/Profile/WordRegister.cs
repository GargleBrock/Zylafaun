using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>Counts from one note: index k of <see cref="Counts"/> is a reach of k steps (the
/// last index: that many or more), for a join the move k − <see cref="WordRegister.JoinCap"/>,
/// for a move inside a word the move k − <see cref="WordRegister.MoveCap"/>.</summary>
public sealed record RegisterCounts(int From, ImmutableArray<double> Counts);

/// <summary>D294 hundred-and-fourth amendment: how many of the antiphons' ordinary words starting
/// on <see cref="First"/>, of <see cref="Notes"/> notes (the last value: that many or more), reach
/// <see cref="Below"/> steps below that note and <see cref="Above"/> steps above it.</summary>
public sealed record WordReachCount(int First, int Notes, int Below, int Above, double Count);

/// <summary>D294 hundred-and-fifth amendment: how many of the antiphons' ordinary words starting on
/// <see cref="First"/> have <see cref="Notes"/> notes (one or more, not capped).</summary>
public sealed record WordNoteCount(int First, int Notes, double Count);

/// <summary>D294 hundred-and-fifth amendment: how many of the antiphons' ordinary words of two notes
/// or more starting on <see cref="First"/>, of <see cref="Notes"/> notes (the last value
/// <see cref="WordRegister.ReachNotesCap"/>: that many or more), reaching <see cref="Below"/> steps
/// below it and <see cref="Above"/> above it, end on <see cref="Last"/>.</summary>
public sealed record WordLastNoteCount(int First, int Notes, int Below, int Above, int Last, double Count);

/// <summary>
/// D294 ninety-seventh amendment (his "1, build it" 2026-11-25): THE REGISTER OF A WORD, per
/// mode, as the Cantus Database folder's antiphons sing it (psalm-tone ending removed, words by
/// the corpus classifier, all word kinds pooled): from each first note, how far the word's
/// notes reach BELOW it and ABOVE it; from each word's last note, the MOVE into the next word;
/// and (ninety-eighth amendment, version 6 on) from each note inside a word, the MOVE to the
/// note after it in the same word. The profile reads them through <see cref="WordRegister"/>.
/// </summary>
public sealed record WordRegisterTables
{
    public required int Mode { get; init; }

    /// <summary>Words of two notes or more, by first note: their lowest note's distance below it.</summary>
    public required ImmutableArray<RegisterCounts> ReachBelow { get; init; }

    /// <summary>Words of two notes or more, by first note: their highest note's distance above it.</summary>
    public required ImmutableArray<RegisterCounts> ReachAbove { get; init; }

    /// <summary>Two words in a row, by the first one's last note: the move to the second's first
    /// note (within a sixth either way).</summary>
    public required ImmutableArray<RegisterCounts> JoinFrom { get; init; }

    /// <summary>D294 ninety-eighth amendment (version 6 on): two neighbouring notes inside one
    /// word, by the first of them: the move to the second (within a fifth either way). Absent
    /// from version 5, whose register fingerprint is computed without it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<RegisterCounts> MoveFrom { get; init; }

    /// <summary>D294 hundredth amendment (version 7 on): every word's first note in the mode's
    /// antiphons (degrees from the final, within an octave and a fifth). Absent before version 7,
    /// whose register fingerprints are computed without it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<WeightedCount> FirstNote { get; init; }

    /// <summary>D294 hundredth amendment (version 7 on): every word's last note.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<WeightedCount> LastNote { get; init; }

    /// <summary>D294 hundredth amendment (version 7 on): the tables above counted again in the
    /// antiphons of each range (lowest note, highest note) the mode's antiphons have.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<RangeRegisterCounts> ByRange { get; init; }

    /// <summary>D294 hundredth amendment (version 7 on): the mode's antiphons by lowest note,
    /// highest note, words and soundings of the highest note — what an antiphon's range is
    /// drawn from (<see cref="AntiphonRange.Draw"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<AntiphonRangeEntry> Antiphons { get; init; }

    /// <summary>D294 hundred-and-fourth amendment (version 10 on): the mode's antiphons' ORDINARY
    /// words (Body) of two notes or more, by first note and number of notes, with how far each
    /// reaches below and above its first note — what an ordinary word's reach is drawn from
    /// (<see cref="WordRegister.ReachesFrom"/>). Absent before version 10, whose register
    /// fingerprints are computed without it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<WordReachCount> OrdinaryWordReach { get; init; }

    /// <summary>D294 hundred-and-fifth amendment (version 13 on): the mode's antiphons' ordinary
    /// words of one note or more, by first note and number of notes — what an ordinary word's note
    /// count is drawn from (<see cref="WordRegister.NoteCountsFrom"/>). Absent before version 13,
    /// whose register fingerprints are computed without it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<WordNoteCount> OrdinaryWordNotes { get; init; }

    /// <summary>D294 hundred-and-fifth amendment (version 13 on): the mode's antiphons' ordinary
    /// words of two notes or more, by first note, number of notes, reach below and above, and last
    /// note — what an ordinary word's last note is weighed by (<see cref="WordRegister.LastNoteShare"/>).
    /// Absent before version 13.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<WordLastNoteCount> OrdinaryWordLastNote { get; init; }
}

/// <summary>[DESIGNER] knobs of the ninety-seventh amendment; process-ambient like
/// <see cref="ModalColorOptions.Current"/>.</summary>
public sealed record WordRegisterOptions
{
    public static WordRegisterOptions Default { get; } = new();
    public static WordRegisterOptions Current { get; set; } = Default;

    /// <summary>A word reaches below its first note as the antiphons' words from that note do.
    /// Default true; false = the profile's shape tables alone, as before.</summary>
    public bool ReachBelowByFirstNote { get; init; } = true;

    /// <summary>A word reaches above its first note as the antiphons' words from that note do.
    /// Default true; false = as before.</summary>
    public bool ReachAboveByFirstNote { get; init; } = true;

    /// <summary>The move into a word follows how the antiphons move on from the previous word's
    /// last note. Default true; false = the join tables alone, as before.</summary>
    public bool JoinByPreviousNote { get; init; } = true;

    /// <summary>Ninety-eighth amendment: each move inside a word follows how the antiphons' words
    /// move on from the note it starts from. Default true; false = the move-after-move and
    /// inner-notes tables alone, as before.</summary>
    public bool MoveByStartingNote { get; init; } = true;

    /// <summary>D294 hundred-and-fourth amendment: an ordinary word (the Body row) places its first
    /// note first, then draws its note count, then how far it reaches below and above that note as
    /// the antiphons' ordinary words from that note of that length do
    /// (<see cref="WordRegister.ReachesFrom"/>), in place of the range from its length band's table;
    /// the contour and apex third, then the last note, follow inside that reach. Default true;
    /// false = the seventy-second amendment's order (range, contour, apex, then the first and last
    /// notes), as before. Acts only with a library of version 10 on.</summary>
    public bool OrdinaryWordReachFirst { get; init; } = true;

    /// <summary>D294 hundred-and-fifth amendment: an ordinary word made reach first draws its note
    /// count from the antiphons' ordinary words starting on its first note
    /// (<see cref="WordRegister.NoteCountsFrom"/>), in place of the Body row's note-count table
    /// (counted from the catalogue, pooled over every first note). Default true; false = the row's
    /// table, as before. Acts only with a library of version 13 on.</summary>
    public bool OrdinaryWordNoteCountByFirstNote { get; init; } = true;

    /// <summary>D294 hundred-and-fifth amendment: an ordinary word made reach first, whose last note
    /// nothing fixes, weighs its last note by the antiphons' ordinary words of the same first note,
    /// reach and number of notes (<see cref="WordRegister.LastNoteShare"/>), in place of the Body
    /// row's last-note table; its contour is still drawn first from the row's table, the last note
    /// among those that give it. Default true; false = as before. Acts only with a library of
    /// version 13 on.</summary>
    public bool OrdinaryWordLastNoteByReach { get; init; } = true;

    /// <summary>D512 first amendment: a profile word opening a phrase (not the antiphon's first) is
    /// joined to the note before it by the word-to-word table, as a word inside a phrase is, with
    /// no move before it (the table's first line). Default true; false = it is drawn from its
    /// entry table times its row's join table, as before.</summary>
    public bool JoinAcrossPhraseStarts { get; init; } = true;

    /// <summary>D512 second amendment: a profile word opening a phrase after a cadence word (a
    /// closing word inside the antiphon or a medial cadence word) is joined as the antiphons' words
    /// are after that kind of cadence word, from the note it ends on
    /// (<see cref="Zylafaun.Services.Generators.GregorianChant.Grammar.CadenceWordJoinMoves"/>), in place of the word-to-word table's first line
    /// times the join factor. Default true; false = as the first amendment. Acts only with
    /// <see cref="JoinAcrossPhraseStarts"/> on.</summary>
    public bool JoinAfterCadenceWords { get; init; } = true;

    /// <summary>How many words a first note's own counts weigh against the mode's counts over all
    /// first notes (a thin note leans on the mode). Ten, as trialled.</summary>
    public double Smoothing { get; init; } = 10;

    /// <summary>The highest note the profile's words may sing in a plagal mode (2, 4, 6, 8), in
    /// steps above the final: 7, the octave above it — mode 2's D (ninety-seventh amendment),
    /// mode 4's e, mode 6's f, mode 8's g (ninety-ninth). Each plagal mode's own limit, a fifth
    /// above the final, is crossed by many of its antiphons (mode 2 one in five, mode 4 two in
    /// five, mode 6 one in eight, mode 8 one in five); the walker keeps that limit. Null = each
    /// mode's own limit.</summary>
    public int? PlagalHighestNote { get; init; } = 7;

    /// <summary>D294 hundredth amendment: how many times an antiphon is made at most before
    /// the last making is kept, when its range is drawn from a real antiphon. Sixteen, as
    /// trialled.</summary>
    public int RangeMakings { get; init; } = 16;

    /// <summary>D294 hundredth amendment: how many counts a range's own table weighs against the
    /// note's counts over all the mode's antiphons. Ten, as trialled.</summary>
    public double RangeSmoothing { get; init; } = 10;

    /// <summary>D294 hundredth amendment: the range is drawn among the antiphons whose number of
    /// words is within this share of the plan's (at least one word either way). A tenth, as
    /// trialled.</summary>
    public double RangeWordBand { get; init; } = 0.1;

    /// <summary>D294 hundredth amendment: the band is widened a word at a time until this many
    /// antiphons are in it. Twenty, as trialled.</summary>
    public int RangeMinimumAntiphons { get; init; } = 20;

    /// <summary>The highest note the profile's words may sing in <paramref name="mode"/>.</summary>
    public int HighestNote(int mode)
    {
        var contract = ModalContract.Get(mode);
        int own = contract.Ambitusceiling;
        return contract.ModeClass == ModeClass.Plagal && PlagalHighestNote is int h ? Math.Max(own, h) : own;
    }
}

/// <summary>
/// One mode's register tables made ready for the profile (ninety-seventh amendment). The pattern
/// is D512's join: the share of a value given the note it is counted from, over the share of that
/// value from any note — r(v) = P(v | note) / P(v), the note's counts smoothed toward the mode's
/// by <see cref="WordRegisterOptions.Smoothing"/>.
/// <list type="bullet">
///   <item>A finished word is kept with the chance r(below) / max r × r(above) / max r for its
///         first note; otherwise it is made again (<see cref="Keeps"/>).</item>
///   <item>The join move into a word is weighed by r(move) from the previous note
///         (<see cref="JoinFactor"/>).</item>
///   <item>Ninety-eighth amendment: each move the held fill weighs inside a word is weighed by
///         r(move) from the note it starts on (<see cref="MoveFactor"/>).</item>
/// </list>
/// </summary>
public sealed class WordRegister
{
    public const int ReachCap = 4;
    public const int JoinCap = 5;
    /// <summary>The widest move inside a word the table counts, in steps: a fifth, the held
    /// fill's own limit (<see cref="HeldWordFill.MaxMove"/>).</summary>
    public const int MoveCap = HeldWordFill.MaxMove;

    /// <summary>Hundredth amendment: a word's first and last notes are counted within an octave
    /// and a fifth of the final either way.</summary>
    public const int EndCap = 12;

    private readonly Dictionary<int, double[]> _below, _above, _join, _move;
    private readonly double[] _belowAll, _aboveAll, _joinAll, _moveAll;
    private readonly double _belowTotal, _aboveTotal, _joinTotal, _moveTotal;
    private readonly WordRegisterOptions _options;
    private readonly int _mode;
    private readonly double[] _firstAll, _lastAll;
    private readonly double _firstTotal, _lastTotal;
    private readonly Dictionary<(int Low, int High), RangeRegisterCounts> _rangeTables;
    private readonly Dictionary<(int Low, int High), RangeIndex> _ranges = new();

    /// <summary>Hundred-and-fourth amendment: an ordinary word's number of notes is counted up to
    /// ten (the last value: ten or more).</summary>
    public const int ReachNotesCap = 10;

    /// <summary>Hundred-and-fourth amendment: the ordinary words' reach counts by first note, then
    /// by (number of notes, below, above); empty before version 10.</summary>
    private readonly Dictionary<int, List<WordReachCount>> _reach;
    private readonly Dictionary<(int First, int Notes), List<((int Below, int Above) Reach, double Weight)>> _reachMade = new();

    /// <summary>One range's tables made ready (hundredth amendment).</summary>
    private sealed class RangeIndex
    {
        public required Dictionary<int, double[]> Below, Above, Join, Move;
        public required double[] First, Last;
    }

    private WordRegister(WordRegisterTables t, WordRegisterOptions options)
    {
        _options = options;
        _mode = t.Mode;
        (_below, _belowAll, _belowTotal) = Index(t.ReachBelow, ReachCap + 1);
        (_above, _aboveAll, _aboveTotal) = Index(t.ReachAbove, ReachCap + 1);
        (_join, _joinAll, _joinTotal) = Index(t.JoinFrom, 2 * JoinCap + 1);
        (_move, _moveAll, _moveTotal) = Index(t.MoveFrom.IsDefault ? [] : t.MoveFrom, 2 * MoveCap + 1);
        (_firstAll, _firstTotal) = EndIndex(t.FirstNote);
        (_lastAll, _lastTotal) = EndIndex(t.LastNote);
        _rangeTables = t.ByRange.IsDefaultOrEmpty ? new() : t.ByRange.ToDictionary(r => (r.Low, r.High));
        _reach = t.OrdinaryWordReach.IsDefaultOrEmpty ? new()
            : t.OrdinaryWordReach.GroupBy(c => c.First).ToDictionary(g => g.Key, g => g.ToList());
        // Hundred-and-fifth amendment.
        if (!t.OrdinaryWordNotes.IsDefaultOrEmpty)
            foreach (var c in t.OrdinaryWordNotes)
            {
                Add(_notesByFirst, (c.First, c.Notes), c.Count);
                Add(_notesFirstN, c.First, c.Count);
                Add(_notesAll, c.Notes, c.Count);
                _notesTotal += c.Count;
            }
        if (!t.OrdinaryWordLastNote.IsDefaultOrEmpty)
            foreach (var c in t.OrdinaryWordLastNote)
            {
                int band = WordShapeTableAccumulator.LengthBandOf(c.Notes);
                Add(_lastByFirst, (c.First, c.Last), c.Count); Add(_lastFirstN, c.First, c.Count);
                Add(_lastByReach, (c.First, c.Below, c.Above, c.Last), c.Count); Add(_lastReachN, (c.First, c.Below, c.Above), c.Count);
                Add(_lastByBand, (c.First, c.Below, c.Above, band, c.Last), c.Count); Add(_lastBandN, (c.First, c.Below, c.Above, band), c.Count);
                Add(_lastByLength, (c.First, c.Below, c.Above, c.Notes, c.Last), c.Count); Add(_lastLengthN, (c.First, c.Below, c.Above, c.Notes), c.Count);
            }
    }

    private static void Add<TKey>(Dictionary<TKey, double> d, TKey k, double by) where TKey : notnull
        => d[k] = d.GetValueOrDefault(k) + by;

    // Hundred-and-fifth amendment: the ordinary words' note counts by first note, and their last
    // notes by first note, reach and number of notes (and the same pooled), from the library.
    private readonly Dictionary<(int First, int Notes), double> _notesByFirst = new();
    private readonly Dictionary<int, double> _notesFirstN = new(), _notesAll = new();
    private double _notesTotal;
    private readonly Dictionary<(int First, int Notes), List<KeyValuePair<int, double>>> _notesMade = new();
    private readonly Dictionary<(int First, int Last), double> _lastByFirst = new();
    private readonly Dictionary<int, double> _lastFirstN = new();
    private readonly Dictionary<(int First, int Below, int Above, int Last), double> _lastByReach = new();
    private readonly Dictionary<(int First, int Below, int Above), double> _lastReachN = new();
    private readonly Dictionary<(int First, int Below, int Above, int Band, int Last), double> _lastByBand = new();
    private readonly Dictionary<(int First, int Below, int Above, int Band), double> _lastBandN = new();
    private readonly Dictionary<(int First, int Below, int Above, int Notes, int Last), double> _lastByLength = new();
    private readonly Dictionary<(int First, int Below, int Above, int Notes), double> _lastLengthN = new();

    /// <summary>Hundred-and-fifth amendment: whether an ordinary word made reach first draws its
    /// note count by its first note — the switch is on and the library holds the table (version 13
    /// on).</summary>
    public bool NoteCountByFirstNote => _options.OrdinaryWordNoteCountByFirstNote && _notesTotal > 0;

    /// <summary>Hundred-and-fifth amendment: whether an ordinary word made reach first weighs its last
    /// note by its first note, reach and number of notes — the switch is on and the library holds
    /// the table (version 13 on).</summary>
    public bool LastNoteByReach => _options.OrdinaryWordLastNoteByReach && _lastFirstN.Count > 0;

    /// <summary>
    /// Hundred-and-fifth amendment: the note counts an ordinary word starting on
    /// <paramref name="first"/> is drawn from, each with its weight, in ascending order: the share of
    /// the antiphons' ordinary words from that note having that many notes, smoothed by
    /// <see cref="WordRegisterOptions.Smoothing"/> words toward the mode's ordinary words of every
    /// first note. Every count some ordinary word of the mode has is listed.
    /// </summary>
    public IReadOnlyList<KeyValuePair<int, double>> NoteCountsFrom(int first)
    {
        lock (_notesMade)
        {
            if (_notesMade.TryGetValue((first, 0), out var made)) return made;
            double nf = _notesFirstN.GetValueOrDefault(first), s = _options.Smoothing;
            made = [.. _notesAll.Keys.Order().Select(n => new KeyValuePair<int, double>(n,
                (_notesByFirst.GetValueOrDefault((first, n)) + s * (_notesAll[n] / _notesTotal)) / (nf + s)))];
            _notesMade[(first, 0)] = made;
            return made;
        }
    }

    /// <summary>
    /// Hundred-and-fifth amendment: the share of last note <paramref name="last"/> among the
    /// antiphons' ordinary words of <paramref name="notes"/> notes starting on
    /// <paramref name="first"/> and reaching <paramref name="below"/> steps below and
    /// <paramref name="above"/> above it — smoothed by <see cref="WordRegisterOptions.Smoothing"/>
    /// words toward the same length band (<see cref="WordShapeTableAccumulator.LengthBandOf"/>),
    /// those toward every length of that reach, those toward every word from that note. Zero when
    /// no ordinary word of two notes or more starts there.
    /// </summary>
    public double LastNoteShare(int first, int below, int above, int notes, int last)
    {
        double nf = _lastFirstN.GetValueOrDefault(first);
        if (nf <= 0) return 0;
        double s = _options.Smoothing;
        double p0 = _lastByFirst.GetValueOrDefault((first, last)) / nf;
        double p1 = (_lastByReach.GetValueOrDefault((first, below, above, last)) + s * p0)
            / (_lastReachN.GetValueOrDefault((first, below, above)) + s);
        int band = WordShapeTableAccumulator.LengthBandOf(notes), n = Math.Min(notes, ReachNotesCap);
        double p2 = (_lastByBand.GetValueOrDefault((first, below, above, band, last)) + s * p1)
            / (_lastBandN.GetValueOrDefault((first, below, above, band)) + s);
        return (_lastByLength.GetValueOrDefault((first, below, above, n, last)) + s * p2)
            / (_lastLengthN.GetValueOrDefault((first, below, above, n)) + s);
    }

    /// <summary>Hundred-and-fourth amendment: whether an ordinary word draws its reach first — the
    /// switch is on and the library holds the table (version 10 on).</summary>
    public bool OrdinaryWordReachFirst => _options.OrdinaryWordReachFirst && _reach.Count > 0;

    /// <summary>Hundred-and-fourth amendment: whether any of the antiphons' ordinary words starts on
    /// <paramref name="first"/>.</summary>
    public bool HasReachFrom(int first) => _reach.ContainsKey(first);

    /// <summary>
    /// Hundred-and-fourth amendment: the reaches — (steps below, steps above) the first note — an
    /// ordinary word of <paramref name="notes"/> notes starting on <paramref name="first"/> is drawn
    /// from, each with its weight, in ascending order: the share of the antiphons' ordinary words
    /// from that note of that number of notes, smoothed by <see cref="WordRegisterOptions.Smoothing"/>
    /// words toward those of the same length band (<see cref="WordShapeTableAccumulator.LengthBandOf"/>),
    /// and those toward every length from that note. Every reach some word from that note has is
    /// listed; empty when none starts there.
    /// </summary>
    public IReadOnlyList<((int Below, int Above) Reach, double Weight)> ReachesFrom(int first, int notes)
    {
        int key = Math.Min(notes, ReachNotesCap);
        lock (_reachMade)
        {
            if (_reachMade.TryGetValue((first, key), out var made)) return made;
            made = [];
            if (_reach.TryGetValue(first, out var counts))
            {
                int band = WordShapeTableAccumulator.LengthBandOf(notes);
                var all = new Dictionary<(int, int), double>();
                var inBand = new Dictionary<(int, int), double>();
                var ofLength = new Dictionary<(int, int), double>();
                foreach (var c in counts)
                {
                    var x = (c.Below, c.Above);
                    all[x] = all.GetValueOrDefault(x) + c.Count;
                    if (WordShapeTableAccumulator.LengthBandOf(c.Notes) == band) inBand[x] = inBand.GetValueOrDefault(x) + c.Count;
                    if (c.Notes == key) ofLength[x] = ofLength.GetValueOrDefault(x) + c.Count;
                }
                double nAll = all.Values.Sum(), nBand = inBand.Values.Sum(), nLength = ofLength.Values.Sum();
                double s = _options.Smoothing;
                foreach (var x in all.Keys.Order())
                {
                    double pAll = all[x] / nAll;
                    double pBand = (inBand.GetValueOrDefault(x) + s * pAll) / (nBand + s);
                    made.Add((x, (ofLength.GetValueOrDefault(x) + s * pBand) / (nLength + s)));
                }
            }
            _reachMade[(first, key)] = made;
            return made;
        }
    }

    private static (double[] All, double Total) EndIndex(ImmutableArray<WeightedCount> counts)
    {
        var all = new double[2 * EndCap + 1];
        if (!counts.IsDefault)
            foreach (var c in counts)
                if (Math.Abs(c.Value) <= EndCap) all[c.Value + EndCap] += c.Weight;
        return (all, all.Sum());
    }

    /// <summary>The tables of the range drawn for the antiphon being made in this mode
    /// (<see cref="AntiphonRangeScope"/>); null outside such an antiphon, or when the library
    /// holds no table for that range (the mode's own counts then stand).</summary>
    private RangeIndex? CurrentRange()
    {
        if (AntiphonRangeScope.Current is not { } draw || draw.Mode != _mode) return null;
        var key = (draw.Drawn.Low, draw.Drawn.High);
        lock (_ranges)
        {
            if (_ranges.TryGetValue(key, out var made)) return made;
            if (!_rangeTables.TryGetValue(key, out var t)) return null;
            static Dictionary<int, double[]> ByNote(ImmutableArray<NoteCounts> rows, int width)
            {
                var d = new Dictionary<int, double[]>();
                foreach (var r in rows.IsDefault ? [] : rows)
                {
                    var c = new double[width];
                    for (int k = 0; k < width && k < r.Counts.Length; k++) c[k] = r.Counts[k];
                    d[r.From] = c;
                }
                return d;
            }
            made = new RangeIndex
            {
                Below = ByNote(t.ReachBelow, ReachCap + 1),
                Above = ByNote(t.ReachAbove, ReachCap + 1),
                Join = ByNote(t.JoinFrom, 2 * JoinCap + 1),
                Move = ByNote(t.MoveFrom, 2 * MoveCap + 1),
                First = EndIndex(t.FirstNote).All,
                Last = EndIndex(t.LastNote).All,
            };
            _ranges[key] = made;
            return made;
        }
    }

    /// <summary>The register for <paramref name="mode"/> from <paramref name="library"/>; null
    /// when the library has none for it or every switch is off.</summary>
    public static WordRegister? For(WordMorphologyLibrary library, int mode, WordRegisterOptions? options = null)
    {
        options ??= WordRegisterOptions.Current;
        if (!(options.ReachBelowByFirstNote || options.ReachAboveByFirstNote || options.JoinByPreviousNote
              || options.MoveByStartingNote || options.OrdinaryWordReachFirst)) return null;
        if (library is null || library.Register.IsDefaultOrEmpty) return null;
        var t = library.Register.FirstOrDefault(x => x.Mode == mode);
        return t is null ? null : new WordRegister(t, options);
    }

    private static (Dictionary<int, double[]> ByNote, double[] All, double Total) Index(ImmutableArray<RegisterCounts> rows, int width)
    {
        var byNote = new Dictionary<int, double[]>();
        var all = new double[width];
        double total = 0;
        foreach (var r in rows)
        {
            var c = new double[width];
            for (int k = 0; k < width && k < r.Counts.Length; k++) { c[k] = r.Counts[k]; all[k] += c[k]; total += c[k]; }
            byNote[r.From] = c;
        }
        return (byNote, all, total);
    }

    /// <summary>r(v) for counts from one note, against the mode's. Hundredth amendment: inside an
    /// antiphon whose range was drawn, the range's counts from that note (<paramref name="range"/>)
    /// are smoothed toward the note's by <see cref="WordRegisterOptions.RangeSmoothing"/>.</summary>
    private double Ratio(double[]? note, double[] all, double total, int v, double[]? range = null)
    {
        if (total <= 0) return 1;
        double p = all[v] / total;
        if (p <= 0) return 1;
        double n = note?.Sum() ?? 0;
        double cond = ((note?[v] ?? 0) + _options.Smoothing * p) / (n + _options.Smoothing);
        if (range is not null)
            cond = (range[v] + _options.RangeSmoothing * cond) / (range.Sum() + _options.RangeSmoothing);
        return cond / p;
    }

    /// <summary>r(v) / max r over every value, for the counts from <paramref name="from"/>.</summary>
    private double KeepChance(Dictionary<int, double[]> byNote, double[] all, double total, int from, int v,
        Dictionary<int, double[]>? rangeByNote)
    {
        if (total <= 0) return 1;
        byNote.TryGetValue(from, out var note);
        double[]? range = rangeByNote?.GetValueOrDefault(from);
        double max = 0;
        for (int k = 0; k < all.Length; k++) max = Math.Max(max, Ratio(note, all, total, k, range));
        return max <= 0 ? 1 : Ratio(note, all, total, v, range) / max;
    }

    /// <summary>The chance a finished word is kept, by how far it reaches below and above its first
    /// note; 1 for a word of one note. Hundredth amendment: inside an antiphon whose range was
    /// drawn, counted in the antiphons of that range; and with the second switch, 0 for a word
    /// that would sound the drawn highest note more often than the drawn antiphon does.</summary>
    public double KeepChance(IReadOnlyList<int> notes)
    {
        if (notes is null || notes.Count < 2) return 1;
        int first = notes[0];
        var range = CurrentRange();
        double p = 1;
        if (_options.ReachBelowByFirstNote)
            p *= KeepChance(_below, _belowAll, _belowTotal, first, Math.Min(ReachCap, first - notes.Min()), range?.Below);
        if (_options.ReachAboveByFirstNote)
            p *= KeepChance(_above, _aboveAll, _aboveTotal, first, Math.Min(ReachCap, notes.Max() - first), range?.Above);
        if (WouldExceedTheDrawnTop(notes)) p = 0;
        return p;
    }

    /// <summary>Hundredth amendment, second switch: whether a word would sound the drawn highest
    /// note more often than the drawn antiphon does, inside an antiphon whose range was drawn in
    /// this mode; false outside one, or with the second switch off. Hundred-and-fourth amendment:
    /// an ordinary word made reach first is refused by this alone.</summary>
    public bool WouldExceedTheDrawnTop(IReadOnlyList<int> notes)
        => AntiphonRangeScope.Current is { } draw && draw.Mode == _mode && draw.WouldExceed(notes);

    /// <summary>Hundredth amendment: the factor on a word from <paramref name="start"/> to
    /// <paramref name="end"/> inside an antiphon whose range was drawn — the share of words with
    /// that first note in the antiphons of that range over its share in all the mode's, times the
    /// same for the last note (the range's counts smoothed toward the mode's by
    /// <see cref="WordRegisterOptions.RangeSmoothing"/>); 1 outside such an antiphon.</summary>
    public double EndsFactor(int start, int end)
    {
        var range = CurrentRange();
        if (range is null || Math.Abs(start) > EndCap || Math.Abs(end) > EndCap) return 1;
        return EndRatio(range.First, _firstAll, _firstTotal, start + EndCap)
             * EndRatio(range.Last, _lastAll, _lastTotal, end + EndCap);
    }

    private double EndRatio(double[] range, double[] all, double total, int v)
    {
        if (total <= 0) return 1;
        double p = all[v] / total;
        if (p <= 0) return 1;
        return (range[v] + _options.RangeSmoothing * p) / (range.Sum() + _options.RangeSmoothing) / p;
    }

    /// <summary>Whether a finished word is kept: always at a chance of 1 or more (no draw is
    /// made); otherwise one draw.</summary>
    public bool Keeps(IReadOnlyList<int> notes, Random rng)
    {
        double p = KeepChance(notes);
        return p >= 1 || rng.NextDouble() < p;
    }

    /// <summary>The factor on the join move <paramref name="move"/> from <paramref name="from"/>;
    /// 1 when the switch is off or the move is wider than the table.</summary>
    public double JoinFactor(int from, int move)
    {
        if (!_options.JoinByPreviousNote || Math.Abs(move) > JoinCap) return 1;
        _join.TryGetValue(from, out var note);
        return Ratio(note, _joinAll, _joinTotal, move + JoinCap, CurrentRange()?.Join.GetValueOrDefault(from));
    }

    /// <summary>Ninety-eighth amendment: the factor on a move of <paramref name="move"/> steps
    /// inside a word from <paramref name="from"/>; 1 when the switch is off, the library has no
    /// such table (before version 6) or the move is wider than a fifth.</summary>
    public double MoveFactor(int from, int move)
    {
        if (!_options.MoveByStartingNote || Math.Abs(move) > MoveCap) return 1;
        _move.TryGetValue(from, out var note);
        return Ratio(note, _moveAll, _moveTotal, move + MoveCap, CurrentRange()?.Move.GetValueOrDefault(from));
    }
}

/// <summary>Counts the <see cref="WordRegisterTables"/> of modes 1–8 from the Cantus Database
/// folder (ninety-seventh amendment).</summary>
public static class WordRegisterMeasurement
{
    /// <summary>The folder's ANTIPHONS the register is counted from: whole melodies of an antiphon
    /// in modes 1–8, not transposed, with no music missing, the psalm-tone ending removed (a record
    /// whose ending cannot be told apart is left out). D294 hundred-and-first amendment: the opening
    /// word's library rows are counted from the same antiphons.</summary>
    public static IEnumerable<CantusChantRecord> Antiphons(CantusChantCorpus cantusFolder)
    {
        ArgumentNullException.ThrowIfNull(cantusFolder);
        foreach (var r in cantusFolder.Records)
        {
            if (r.Genre != "A" || !r.HasMelody || !r.IsFullMelody() || r.HasMissingMusicMarker()
                || r.Mode is < 1 or > 8 || r.Transposed) continue;
            if (ConjunctiveClosureMeasurementService.WithoutEuouae(r) is { } melody) yield return melody;
        }
    }

    public static ImmutableArray<WordRegisterTables> Measure(CantusChantCorpus cantusFolder, WordMorphologyMeasurementOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(cantusFolder);
        var opt = options ?? WordMorphologyMeasurementOptions.Default;
        var seg = CorpusMeasurementOptions.Default;
        var cad = CadenceDetectionTable.CreateDefault();
        var below = new Dictionary<(int Mode, int From), double[]>();
        var above = new Dictionary<(int Mode, int From), double[]>();
        var join = new Dictionary<(int Mode, int From), double[]>();
        var inside = new Dictionary<(int Mode, int From), double[]>();
        static void Add(Dictionary<(int, int), double[]> d, int mode, int from, int index, int width)
        {
            if (!d.TryGetValue((mode, from), out var c)) d[(mode, from)] = c = new double[width];
            c[index]++;
        }

        // Hundredth amendment: the same counts by each antiphon's range, each word's first and
        // last notes (pooled and by range), and each antiphon's range, words and top soundings.
        const int Below = 0, Above = 1, Join = 2, Move = 3;
        int[] width = [WordRegister.ReachCap + 1, WordRegister.ReachCap + 1, 2 * WordRegister.JoinCap + 1, 2 * WordRegister.MoveCap + 1];
        var byRange = new Dictionary<(int Mode, int Low, int High, int Table, int From), double[]>();
        var firstAll = new Dictionary<(int Mode, int Note), double>();
        var lastAll = new Dictionary<(int Mode, int Note), double>();
        var firstByRange = new Dictionary<(int Mode, int Low, int High, int Note), double>();
        var lastByRange = new Dictionary<(int Mode, int Low, int High, int Note), double>();
        var antiphons = new Dictionary<(int Mode, int Low, int High, int Words, int Top), double>();
        var reach = new Dictionary<(int Mode, int First, int Notes, int Below, int Above), double>();
        var notes = new Dictionary<(int Mode, int First, int Notes), double>();
        var lastNotes = new Dictionary<(int Mode, int First, int Notes, int Below, int Above, int Last), double>();
        void AddRange(int mode, int low, int high, int table, int from, int index)
        {
            var key = (mode, low, high, table, from);
            if (!byRange.TryGetValue(key, out var c)) byRange[key] = c = new double[width[table]];
            c[index]++;
        }

        foreach (var melody in Antiphons(cantusFolder))
        {
            var r = melody;
            var degrees = melody.DegreesFromFinal;
            if (degrees.Length < 3 || degrees[^1] != 0) continue;
            var c = CorpusMorphemeKindClassifier.Classify(melody, opt, seg, cad);
            if (!c.PositionallyClassified) continue;
            int lo = degrees.Min(), hi = degrees.Max();

            var ordered = c.Units.Where(u => u.ChainPosition is null && u.NoteIndices.Length > 0)
                .OrderBy(u => u.NoteIndices[0]).ToList();
            for (int i = 0; i + 1 < ordered.Count; i++)
            {
                int a = ordered[i].NoteIndices[^1], b = ordered[i + 1].NoteIndices[0];
                if (b != a + 1 || a < 0 || b >= degrees.Length) continue;
                int move = degrees[b] - degrees[a];
                if (Math.Abs(move) > WordRegister.JoinCap) continue;
                Add(join, r.Mode, degrees[a], move + WordRegister.JoinCap, 2 * WordRegister.JoinCap + 1);
                AddRange(r.Mode, lo, hi, Join, degrees[a], move + WordRegister.JoinCap);
            }
            foreach (var u in c.Units.Where(u => u.ChainPosition is null))
            {
                // Hundredth amendment: the word's first and last notes.
                var ends = u.NoteIndices.Where(n => n >= 0 && n < degrees.Length).OrderBy(n => n).ToArray();
                if (ends.Length > 0 && Math.Abs(degrees[ends[0]]) <= WordRegister.EndCap && Math.Abs(degrees[ends[^1]]) <= WordRegister.EndCap)
                {
                    int f = degrees[ends[0]], l = degrees[ends[^1]];
                    firstAll[(r.Mode, f)] = firstAll.GetValueOrDefault((r.Mode, f)) + 1;
                    lastAll[(r.Mode, l)] = lastAll.GetValueOrDefault((r.Mode, l)) + 1;
                    firstByRange[(r.Mode, lo, hi, f)] = firstByRange.GetValueOrDefault((r.Mode, lo, hi, f)) + 1;
                    lastByRange[(r.Mode, lo, hi, l)] = lastByRange.GetValueOrDefault((r.Mode, lo, hi, l)) + 1;
                }
                if (u.NoteIndices.Length < 2) continue;
                // Ninety-eighth amendment: each pair of neighbouring notes inside the word.
                var inWord = u.NoteIndices.Where(n => n >= 0 && n < degrees.Length).OrderBy(n => n).ToArray();
                for (int i = 1; i < inWord.Length; i++)
                {
                    if (inWord[i] != inWord[i - 1] + 1) continue;
                    int step = degrees[inWord[i]] - degrees[inWord[i - 1]];
                    if (Math.Abs(step) > WordRegister.MoveCap) continue;
                    Add(inside, r.Mode, degrees[inWord[i - 1]], step + WordRegister.MoveCap, 2 * WordRegister.MoveCap + 1);
                    AddRange(r.Mode, lo, hi, Move, degrees[inWord[i - 1]], step + WordRegister.MoveCap);
                }
                var d = u.NoteIndices.Where(n => n >= 0 && n < degrees.Length).Select(n => degrees[n]).ToArray();
                if (d.Length < 2) continue;
                Add(below, r.Mode, d[0], Math.Min(WordRegister.ReachCap, d[0] - d.Min()), WordRegister.ReachCap + 1);
                Add(above, r.Mode, d[0], Math.Min(WordRegister.ReachCap, d.Max() - d[0]), WordRegister.ReachCap + 1);
                AddRange(r.Mode, lo, hi, Below, d[0], Math.Min(WordRegister.ReachCap, d[0] - d.Min()));
                AddRange(r.Mode, lo, hi, Above, d[0], Math.Min(WordRegister.ReachCap, d.Max() - d[0]));
            }

            // Hundredth amendment: the antiphon's words are the runs of notes of one classifier
            // word (notes in no word make words of their own), as the trial counted them.
            var units = c.Units.Where(u => u.ChainPosition is null).OrderBy(u => u.NoteIndices.Length > 0 ? u.NoteIndices[0] : int.MaxValue).ToList();
            var unitOf = new int[degrees.Length];
            Array.Fill(unitOf, -1);
            for (int ui = 0; ui < units.Count; ui++)
                foreach (int n in units[ui].NoteIndices)
                    if (n >= 0 && n < degrees.Length && unitOf[n] < 0) unitOf[n] = ui;
            int words = 1;
            for (int n = 1; n < degrees.Length; n++) if (unitOf[n] != unitOf[n - 1]) words++;
            int top = degrees.Count(x => x == hi);
            var akey = (r.Mode, lo, hi, words, top);
            antiphons[akey] = antiphons.GetValueOrDefault(akey) + 1;

            // Hundred-and-fourth amendment: each ordinary word (Body) of two notes or more, on the
            // same runs, by first note and number of notes: how far it reaches below and above it.
            int start = 0;
            for (int n = 1; n <= degrees.Length; n++)
            {
                if (n < degrees.Length && unitOf[n] == unitOf[start]) continue;
                int len = n - start;
                // Hundred-and-fifth amendment: every ordinary word, one note or more, by first note
                // and number of notes.
                if (unitOf[start] >= 0 && units[unitOf[start]].Kind == MelodicSegmentKind.Body)
                {
                    var nkey = (r.Mode, degrees[start], len);
                    notes[nkey] = notes.GetValueOrDefault(nkey) + 1;
                }
                if (len >= 2 && unitOf[start] >= 0 && units[unitOf[start]].Kind == MelodicSegmentKind.Body)
                {
                    int f = degrees[start], wlo = f, whi = f;
                    for (int x = start; x < n; x++) { wlo = Math.Min(wlo, degrees[x]); whi = Math.Max(whi, degrees[x]); }
                    var rkey = (r.Mode, f, Math.Min(len, WordRegister.ReachNotesCap), f - wlo, whi - f);
                    reach[rkey] = reach.GetValueOrDefault(rkey) + 1;
                    // Hundred-and-fifth amendment: and its last note.
                    var lkey = (r.Mode, f, Math.Min(len, WordRegister.ReachNotesCap), f - wlo, whi - f, degrees[n - 1]);
                    lastNotes[lkey] = lastNotes.GetValueOrDefault(lkey) + 1;
                }
                start = n;
            }
        }

        static ImmutableArray<RegisterCounts> Rows(Dictionary<(int Mode, int From), double[]> d, int mode)
            => [.. d.Where(kv => kv.Key.Mode == mode).OrderBy(kv => kv.Key.From)
                    .Select(kv => new RegisterCounts(kv.Key.From, [.. kv.Value]))];

        static ImmutableArray<WeightedCount> Ends(IEnumerable<KeyValuePair<int, double>> d)
            => [.. d.OrderBy(kv => kv.Key).Select(kv => new WeightedCount(kv.Key, kv.Value))];

        var rangeLookup = byRange.ToLookup(kv => (kv.Key.Mode, kv.Key.Low, kv.Key.High, kv.Key.Table));
        ImmutableArray<NoteCounts> RangeRows(int mode, int low, int high, int table)
            => [.. rangeLookup[(mode, low, high, table)]
                    .OrderBy(kv => kv.Key.From)
                    .Select(kv => new NoteCounts(kv.Key.From, [.. kv.Value]))];

        ImmutableArray<RangeRegisterCounts> Ranges(int mode)
            => [.. antiphons.Keys.Where(k => k.Mode == mode).Select(k => (k.Low, k.High)).Distinct()
                    .OrderBy(k => k.Low).ThenBy(k => k.High)
                    .Select(k => new RangeRegisterCounts
                    {
                        Low = k.Low,
                        High = k.High,
                        ReachBelow = RangeRows(mode, k.Low, k.High, Below),
                        ReachAbove = RangeRows(mode, k.Low, k.High, Above),
                        JoinFrom = RangeRows(mode, k.Low, k.High, Join),
                        MoveFrom = RangeRows(mode, k.Low, k.High, Move),
                        FirstNote = Ends(firstByRange.Where(kv => kv.Key.Mode == mode && kv.Key.Low == k.Low && kv.Key.High == k.High)
                            .Select(kv => KeyValuePair.Create(kv.Key.Note, kv.Value))),
                        LastNote = Ends(lastByRange.Where(kv => kv.Key.Mode == mode && kv.Key.Low == k.Low && kv.Key.High == k.High)
                            .Select(kv => KeyValuePair.Create(kv.Key.Note, kv.Value))),
                    })];

        return [.. Enumerable.Range(1, 8).Select(m => new WordRegisterTables
        {
            Mode = m,
            ReachBelow = Rows(below, m),
            ReachAbove = Rows(above, m),
            JoinFrom = Rows(join, m),
            MoveFrom = Rows(inside, m),
            FirstNote = Ends(firstAll.Where(kv => kv.Key.Mode == m).Select(kv => KeyValuePair.Create(kv.Key.Note, kv.Value))),
            LastNote = Ends(lastAll.Where(kv => kv.Key.Mode == m).Select(kv => KeyValuePair.Create(kv.Key.Note, kv.Value))),
            ByRange = Ranges(m),
            Antiphons = [.. antiphons.Where(kv => kv.Key.Mode == m)
                .OrderBy(kv => kv.Key.Low).ThenBy(kv => kv.Key.High).ThenBy(kv => kv.Key.Words).ThenBy(kv => kv.Key.Top)
                .Select(kv => new AntiphonRangeEntry(kv.Key.Low, kv.Key.High, kv.Key.Words, kv.Key.Top, kv.Value))],
            OrdinaryWordReach = [.. reach.Where(kv => kv.Key.Mode == m)
                .OrderBy(kv => kv.Key.First).ThenBy(kv => kv.Key.Notes).ThenBy(kv => kv.Key.Below).ThenBy(kv => kv.Key.Above)
                .Select(kv => new WordReachCount(kv.Key.First, kv.Key.Notes, kv.Key.Below, kv.Key.Above, kv.Value))],
            OrdinaryWordNotes = [.. notes.Where(kv => kv.Key.Mode == m)
                .OrderBy(kv => kv.Key.First).ThenBy(kv => kv.Key.Notes)
                .Select(kv => new WordNoteCount(kv.Key.First, kv.Key.Notes, kv.Value))],
            OrdinaryWordLastNote = [.. lastNotes.Where(kv => kv.Key.Mode == m)
                .OrderBy(kv => kv.Key.First).ThenBy(kv => kv.Key.Notes).ThenBy(kv => kv.Key.Below).ThenBy(kv => kv.Key.Above).ThenBy(kv => kv.Key.Last)
                .Select(kv => new WordLastNoteCount(kv.Key.First, kv.Key.Notes, kv.Key.Below, kv.Key.Above, kv.Key.Last, kv.Value))],
        })];
    }
}
