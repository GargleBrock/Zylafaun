namespace Zylafaun.Services.Generators.Lully;

/// <summary>One note of a motive: when it begins after the bar line the motive is counted from, its length, and its height as the dessus first has it.</summary>
public readonly record struct LullyMotiveNote(long On, long Length, int Step)
{
    public long Off => On + Length;
}

/// <summary>The motive of one measure that the parts of a fast section take over from each other.</summary>
public sealed record LullyMotive(IReadOnlyList<LullyMotiveNote> Notes)
{
    public long From => Notes[0].On;
    public long To => Notes[^1].Off;
    public int Lowest => Notes.Min(n => n.Step);
    public int Highest => Notes.Max(n => n.Step);

    /// <summary>The rhythm of the measure the dessus has it in; where it begins after the bar line, the time before it is a rest, or a note of its own.</summary>
    public string Cell(bool restBefore)
    {
        var notes = Notes.Select(n => new LullyRhythmNote(n.On, n.Length, false, false, false)).ToList();
        if (From > 0) notes.Insert(0, new LullyRhythmNote(0, From, restBefore, false, false));
        return LullyRhythm.Write(notes);
    }
}

/// <summary>One statement of the motive: its part (0 the dessus, 4 the basse), the time it is counted from, and how many steps it stands above its first one.</summary>
public readonly record struct LullyStatement(int Part, long Start, int Shift);

/// <summary>A strain's motive and all its statements; the parts enter with their first ones.</summary>
public sealed class LullyTheme
{
    public LullyMotive Motive { get; }
    public IReadOnlyList<LullyStatement> Statements { get; }

    public LullyTheme(LullyMotive motive, IReadOnlyList<LullyStatement> statements) { Motive = motive; Statements = statements; }

    public LullyTheme With(IEnumerable<LullyStatement> more) => new(Motive, Statements.Concat(more).ToList());

    /// <summary>When a part begins to sound.</summary>
    public long Enters(int part) => Statements.Where(s => s.Part == part).Select(s => s.Start + Motive.From).DefaultIfEmpty(0).Min();

    /// <summary>The height a part must have at a time, because a statement sounds there; -1 when it is free.</summary>
    public int StepAt(int part, long time)
    {
        foreach (var s in Statements)
        {
            if (s.Part != part || time < s.Start + Motive.From || time >= s.Start + Motive.To) continue;
            foreach (var n in Motive.Notes) if (time >= s.Start + n.On && time < s.Start + n.Off) return n.Step + s.Shift;
        }
        return -1;
    }

    /// <summary>How badly a chord that sounds from one time to another carries the statements that sound with it.</summary>
    public double Cost(long from, long to, LullyChord chord, LullyMeter meter)
    {
        double cost = 0;
        foreach (var s in Statements)
        {
            if (s.Start + Motive.To <= from || s.Start + Motive.From >= to) continue;
            foreach (var n in Motive.Notes)
            {
                long a = s.Start + n.On, b = s.Start + n.Off;
                if (b <= from || a >= to) continue;
                int letter = (((n.Step + s.Shift) % 7) + 7) % 7;
                if (s.Part == 4 && a <= from)
                {
                    if (letter != LullyPitch.LetterOfFifths(chord.BassFifths)) cost += 14;      // the basse names the chord's lowest note
                    continue;
                }
                if (chord.MemberOnLetter(letter) != 4) continue;
                int strength = meter.Strength(Math.Max(a, from));
                long sounding = Math.Min(b, to) - Math.Max(a, from);
                cost += a < from ? 1.6 : strength <= 1 ? 2.6 : strength == 2 ? (sounding < meter.Unit ? 0.9 : 1.6) : sounding >= meter.Unit ? 1.4 : 0.25;
            }
        }
        return cost;
    }

    /// <summary>Silences a part until it enters and puts its statements in the place of what it had there.</summary>
    public void Place(int part, List<LullyNote> notes)
    {
        Clear(notes, long.MinValue / 2, Enters(part));
        foreach (var s in Statements.Where(s => s.Part == part))
        {
            Clear(notes, s.Start + Motive.From, s.Start + Motive.To);
            notes.AddRange(Motive.Notes.Select(n => new LullyNote { On = s.Start + n.On, Length = n.Length, Pitch = new LullyPitch(n.Step + s.Shift, 0) }));
        }
        notes.Sort((a, b) => a.On.CompareTo(b.On));
    }

    internal static void Clear(List<LullyNote> notes, long from, long to)
    {
        var tails = new List<LullyNote>();
        notes.RemoveAll(n => n.On >= from && n.Off <= to);
        foreach (var n in notes)
        {
            if (n.Off <= from || n.On >= to) continue;
            if (n.On < from && n.Off > to) tails.Add(new LullyNote { On = to, Length = n.Off - to, Pitch = n.Pitch });
            if (n.On < from) n.Length = from - n.On;
            else { n.Length = n.Off - to; n.On = to; }
        }
        notes.AddRange(tails);
    }
}

/// <summary>How the parts of a fast section enter one after another.</summary>
/// <param name="HalfMeasures">When each of the five parts begins its first statement, in half measures from the first bar line.</param>
/// <param name="LaterStatements">How many statements follow in each measure after the entries, on the average.</param>
public sealed record LullyEntries(IReadOnlyList<int> HalfMeasures, double LaterStatements)
{
    /// <summary>The first phrase holds every entry and closes after the last.</summary>
    public int MeasuresOfFirstPhrase(int more) => ((HalfMeasures[^1] + 3) / 2) + 2 + more;
}

/// <summary>Draws the motives a fast section can be built on, and where they are stated.</summary>
public sealed class LullyImitationWriter
{
    private readonly LullyDanceTables _dance;
    private readonly LullyMeter _meter;
    private readonly LullyKey _home;
    private readonly LullyWeights _choices;
    private readonly Random _random;

    public LullyImitationWriter(LullyStyleTables tables, LullyDanceTables dance, LullyKey home, Random random)
    {
        _dance = dance; _choices = tables.ChoicesFor(dance); _meter = dance.Meter; _home = home; _random = random;
    }

    /// <summary>The entries of the parts in Lully's overtures (Le Bourgeois gentilhomme, Atys, Isis, Psyché), in half measures of 6/4, and one entry a measure.</summary>
    private static readonly int[][] EntryTimes = { new[] { 0, 2, 8, 12, 14 }, new[] { 0, 2, 4, 5, 6 }, new[] { 0, 1, 5, 7, 9 }, new[] { 0, 1, 2, 6, 9 }, new[] { 0, 2, 4, 6, 8 } };

    /// <summary>How the entries stand to the first one, in steps without the octave: 3 is the fourth above or the fifth below.</summary>
    private static readonly int[][] EntryLevels = { new[] { 0, 3, 3, 0, 3 }, new[] { 0, 0, 3, 0, 3 }, new[] { 0, 3, 0, 3, 0 }, new[] { 0, 3, 6, 3, 6 } };

    /// <summary>The middle of each part's range, where its statements are kept.</summary>
    private static readonly double[] Middle = { 36.7, 33.3, 30.1, 27.3, 21.8 };
    private static readonly int[] Lowest = { LullyOuterVoiceChoices.LowestDessus, LullyInnerChoices.Lowest[0], LullyInnerChoices.Lowest[1], LullyInnerChoices.Lowest[2], 14 };
    private static readonly int[] Highest = { LullyOuterVoiceChoices.HighestDessus, LullyInnerChoices.Highest[0], LullyInnerChoices.Highest[1], LullyInnerChoices.Highest[2], 29 };

    public LullyEntries DrawEntries(int measures)
    {
        var usable = EntryTimes.Where(t => (t[^1] / 2) + 8 <= measures).ToList();
        // Lully states his motive again in 0 to 1.2 of the measures that follow the entries
        return new LullyEntries((usable.Count == 0 ? EntryTimes[1] : usable[_random.Next(usable.Count)]), 0.25 + (0.75 * _random.NextDouble()));
    }

    /// <summary>Draws a motive: a rhythm of a measure from the scores, and a line over the tonic and dominant chords, drawn as the dessus is.</summary>
    public LullyMotive? DrawMotive()
    {
        long quarter = _meter.Unit;
        var rhythms = _dance.DessusRhythms[LullyPlace.First].Concat(_dance.DessusRhythms[LullyPlace.Middle])
            .Where(r => r.Key.IndexOfAny(new[] { '~', '+' }) < 0).ToList();
        for (int attempt = 0; attempt < 60; attempt++)
        {
            var cell = LullyRhythm.Parse(LullyDraw.From(rhythms, _random)).ToList();
            bool late = cell.Any(n => n.On == quarter) && _random.NextDouble() < 0.45;
            if (late) cell.RemoveAll(n => n.On < quarter);
            while (cell.Count > 0 && cell[0].Rest) cell.RemoveAt(0);
            if (cell.Count is < 4 or > 8 || cell.Any(n => n.Rest) || cell[0].On > quarter || cell.Sum(n => n.Length) != _meter.Measure - cell[0].On) continue;

            long half = _meter.Measure / 2;
            LullyChord tonic = new(_home.Tonic, _home.Minor ? LullyChordKind.Minor : LullyChordKind.Major, 0), dominant = new(_home.Tonic + 1, LullyChordKind.Major, 0);
            var pattern = _random.Next(4) switch { 0 => new[] { tonic, tonic }, 1 => new[] { tonic, dominant }, 2 => new[] { dominant, dominant }, _ => new[] { dominant, tonic } };
            var chords = new List<LullyChordSpan>();
            foreach (var (chord, on, length) in new[] { (pattern[0], 0L, half), (pattern[1], half, half), (tonic, 2 * half, 6 * half) })
                if (chords.Count > 0 && chords[^1].Chord == chord) chords[^1] = chords[^1] with { Length = chords[^1].Length + length };
                else chords.Add(new LullyChordSpan(on, length, chord, _home, new LullyPitch(0, 0)));
            var line = new LullyStrainLine(_meter, chords, new[] { new LullyPhrase(0, 4, LullyClose.OnTonic, _home) }, 4 * _meter.Measure);
            foreach (var chord in chords) line.BassStep.Add(21 + ((((LullyPitch.LetterOfFifths(chord.Chord.Root) - 21) % 7) + 7) % 7) - (LullyPitch.LetterOfFifths(chord.Chord.Root) > 3 ? 7 : 0));
            foreach (var n in cell) { line.On.Add(n.On); line.Length.Add(n.Length); }

            // it begins on the fifth of the key as most of Lully's do, or on the tonic, or on the fifth of the dominant
            double draw = _random.NextDouble();
            int degree = draw < 0.65 ? 4 : draw < 0.8 || _home.Minor ? 0 : 1, letter = (_home.TonicLetter + degree) % 7;
            int first = 32; while (first % 7 != letter) first++;
            line.Step.Add(first);
            Span<int> places = stackalloc int[LullyOuterVoiceChoices.MostFeatures];
            Span<double> scores = stackalloc double[9];
            for (int i = 1; i < cell.Count; i++)
            {
                var context = line.MelodyContext(i, i + 1 < cell.Count ? cell[i + 1].On : _meter.Measure);
                for (int move = -4; move <= 4; move++)
                {
                    var f = new LullyFeatureList(places);
                    LullyOuterVoiceChoices.Melody(context, context.Previous + move, ref f);
                    scores[move + 4] = _choices.Sum(f.Features);
                }
                line.Step.Add(context.Previous + LullyDraw.ByScore(scores, _random, out _) - 4);
            }
            var steps = line.Step;
            int compass = steps.Max() - steps.Min(), repeated = Enumerable.Range(1, steps.Count - 1).Count(i => steps[i] == steps[i - 1]);
            if (compass is < 2 or > 5 || repeated > 2 || steps.Distinct().Count() < 3) continue;
            if (Enumerable.Range(0, steps.Count).Any(i => _meter.Strength(line.On[i]) <= 1 && line.Chords[line.ChordAt(line.On[i])].Chord.MemberOnLetter(steps[i] % 7) == 4)) continue;
            return new LullyMotive(cell.Select((n, i) => new LullyMotiveNote(n.On, n.Length, steps[i])).ToList());
        }
        return null;
    }

    /// <summary>The first statements of the five parts; null when one lies outside its part's range.</summary>
    public LullyTheme? Enter(LullyMotive motive, LullyEntries entries)
    {
        var levels = EntryLevels[_random.Next(EntryLevels.Length)];
        var statements = new List<LullyStatement>();
        for (int part = 0; part < 5; part++)
        {
            int shift = part == 0 ? 0 : NearestShift(motive, part, levels[part]);
            if (!Fits(motive, part, shift)) return null;
            statements.Add(new LullyStatement(part, entries.HalfMeasures[part] * _meter.Measure / 2, shift));
        }
        return new LullyTheme(motive, statements);
    }

    /// <summary>Statements inside a later phrase: most often in the basse, sometimes a second one a step lower a measure later.</summary>
    public List<LullyStatement> DrawLater(LullyMotive motive, LullyPhrase phrase, int howMany)
    {
        var result = new List<LullyStatement>();
        long first = phrase.FirstMeasure * _meter.Measure, close = phrase.LastMeasure * _meter.Measure;
        for (int attempt = 0; attempt < 40 && result.Count < howMany; attempt++)
        {
            LullyStatement next;
            if (result.Count > 0 && _random.NextDouble() < 0.5) next = result[^1] with { Start = result[^1].Start + _meter.Measure, Shift = result[^1].Shift - 1 };
            else
            {
                double draw = _random.NextDouble();
                int part = draw < 0.42 ? 4 : draw < 0.62 ? 0 : draw < 0.74 ? 1 : draw < 0.88 ? 2 : 3;
                long start = first + (_random.Next(Math.Max(1, phrase.Measures - 1)) * _meter.Measure);
                if (part != 0 && _random.NextDouble() < 0.3) start += _meter.Measure / 2;
                next = new LullyStatement(part, start, NearestShift(motive, part, _random.Next(7)));
            }
            if (next.Start < first || next.Start + _meter.Measure > close || !Fits(motive, next.Part, next.Shift)) continue;
            if (result.Any(s => s.Part == next.Part && Math.Abs(s.Start - next.Start) < _meter.Measure)) continue;
            result.Add(next);
        }
        return result;
    }

    private static bool Fits(LullyMotive motive, int part, int shift) => motive.Lowest + shift >= Lowest[part] && motive.Highest + shift <= Highest[part];

    private static int NearestShift(LullyMotive motive, int part, int level)
    {
        double at = motive.Notes.Average(n => n.Step);
        int best = 0; double nearest = double.MaxValue;
        for (int shift = level - 35; shift <= level + 14; shift += 7)
            if (Math.Abs(at + shift - Middle[part]) is var away && away < nearest) { nearest = away; best = shift; }
        return best;
    }
}
