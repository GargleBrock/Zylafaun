namespace Zylafaun.Services.Generators.Lully;

/// <summary>A strain with its two outer voices: the dessus, the bass line with its figures, and the chords.</summary>
public sealed class LullyOuterVoices
{
    public required LullyStrainLine Line { get; init; }
    public required List<LullyNote> Dessus { get; init; }
    public required List<LullyNote> Bass { get; init; }
    /// <summary>The motive the parts take over from each other, in a fast section; null elsewhere.</summary>
    public LullyTheme? Theme { get; init; }
}

/// <summary>
/// Composes the dessus and the bass of a strain phrase by phrase. For every phrase many drafts are made: chords, the bass
/// under them, the rhythm and the notes of the dessus, each drawn with the chance the measurements give it. The drafts
/// are judged together and one of the best is kept.
/// </summary>
public sealed class LullyOuterVoiceWriter
{
    private readonly LullyStyleTables _tables;
    private readonly LullyDanceTables _dance;
    private readonly LullyHarmonyPlanner _planner;
    private readonly LullyMeter _meter;
    private readonly LullyWeights _choices;
    private readonly int _homeTonic;
    private readonly bool _homeMinor;
    private readonly Random _random;

    /// <summary>How many chord plans are tried for a phrase, and how many melodies on each.</summary>
    public int Plans { get; init; } = 40;
    public int MelodiesOnEach { get; init; } = 8;
    /// <summary>How strongly the best drafts are preferred: higher means the pick stays closer to the best one.</summary>
    public double Choosiness { get; init; } = 8;

    public LullyOuterVoiceWriter(LullyStyleTables tables, LullyDanceTables dance, LullyHarmonyPlanner planner, int homeTonic, bool homeMinor, Random random)
    {
        _tables = tables; _dance = dance; _planner = planner; _choices = tables.ChoicesFor(dance); _meter = dance.Meter; _homeTonic = homeTonic; _homeMinor = homeMinor; _random = random;
    }

    private sealed class Draft
    {
        public required LullyStrainLine Line;
        public required List<string> Rhythms;       // one for each measure of the strain so far
        public required List<int> Changes;
        public required List<string> Figures;       // one for each chord
        public LullyTheme? Theme;
        public double Score;
    }

    /// <summary>Writes one strain, or gives null when its phrases cannot be joined. The phrases' keys are given relative to the home tonic.
    /// With <paramref name="entries"/> the parts enter one after another with a motive, which returns later. With
    /// <paramref name="grounds"/>, one for each phrase, the chords are given; a phrase longer than its ground ends on the tonic.</summary>
    public LullyOuterVoices? Write(IReadOnlyList<LullyPhrase> phrases, bool firstStrain, bool lastStrain, LullyEntries? entries = null, IReadOnlyList<LullyGround>? grounds = null)
    {
        var imitation = entries == null ? null : new LullyImitationWriter(_tables, _dance, new LullyKey(_homeTonic, _homeMinor), _random);
        long end = (phrases[^1].LastMeasure + 1) * _meter.Measure - _meter.Upbeat;
        var absolute = phrases.Select(p => p with { Key = p.Key with { Tonic = p.Key.Tonic + _homeTonic } }).ToList();
        var kept = new Draft { Line = new LullyStrainLine(_meter, Array.Empty<LullyChordSpan>(), absolute, end), Rhythms = new(), Changes = new(), Figures = new() };
        for (int p = 0; p < phrases.Count; p++)
        {
            if (phrases[p].OpensLike >= 0) kept = TakeOpening(kept, phrases[phrases[p].OpensLike], lastStrain && p == phrases.Count - 1 && grounds == null ? ForTheEnd(kept, phrases[phrases[p].OpensLike], phrases[p]) : phrases[p]);
            if (kept.Changes.Count > phrases[p].LastMeasure) continue;
            var drafts = new List<Draft>();
            double later = entries == null || p == 0 ? 0 : entries.LaterStatements * (phrases[p].Measures - 1);
            int statements = later > 0 ? (int)later + (_random.NextDouble() < later % 1 ? 1 : 0) : 0;
            for (int round = 0; drafts.Count == 0 && round < 6; round++)
                for (int plan = 0; plan < (p == 0 && imitation != null ? 6 * Plans : Plans); plan++)
                {
                    LullyTheme? theme = kept.Theme;
                    if (imitation != null && p == 0)
                    {
                        theme = imitation.DrawMotive() is { } motive ? imitation.Enter(motive, entries!) : null;
                        if (theme == null) continue;
                    }
                    else if (theme != null && statements > 0) theme = theme.With(imitation!.DrawLater(theme.Motive, phrases[p], statements));
                    var harmony = PlanPhrase(kept, phrases, p, firstStrain, lastStrain, theme, grounds?[p]);
                    if (harmony == null) continue;
                    for (int m = 0; m < MelodiesOnEach; m++)
                    {
                        var draft = AddMelody(harmony, phrases[p], p == phrases.Count - 1);
                        if (draft != null) drafts.Add(draft);
                    }
                }
            if (drafts.Count == 0) return null;     // these phrases cannot be joined; others are drawn
            var scores = drafts.Select(d => d.Score * Choosiness).ToArray();
            kept = drafts[LullyDraw.ByScore(scores, _random, out _)];
        }
        return Finish(kept, lastStrain);
    }

    /// <summary>The mean logarithm of the chance of the notes in Lully's own pieces; drafts as likely as those are preferred to likelier, plainer ones.</summary>
    public double CommonDessusChance { get; init; } = -0.78;
    public double CommonBassChance { get; init; } = -0.27;

    // the last phrase of a piece takes over an earlier one up to its last chord only where that is the dominant on its root
    private LullyPhrase ForTheEnd(Draft so, LullyPhrase from, LullyPhrase to)
    {
        if (to.Close != LullyClose.OnTonic || to.MeasuresAlike < to.Measures - 1) return to;
        var before = so.Line.Chords[so.Line.ChordAt(((from.FirstMeasure + to.Measures - 1) * _meter.Measure) - 1)].Chord;
        return before.IsDominantOnItsRootIn(to.Key.Tonic + _homeTonic) ? to : to with { MeasuresAlike = Math.Max(0, to.Measures - 2) };
    }

    // a phrase that opens as an earlier one did takes over its chords, bass, rhythm and notes
    private Draft TakeOpening(Draft so, LullyPhrase from, LullyPhrase to)
    {
        long shift = (to.FirstMeasure - from.FirstMeasure) * _meter.Measure;
        long start = (from.FirstMeasure * _meter.Measure) - _meter.Upbeat, end = start + (to.MeasuresAlike * _meter.Measure);
        var line = so.Line.Copy();
        var spans = new List<LullyChordSpan>(so.Line.Chords);
        var draft = new Draft { Line = line, Rhythms = new(so.Rhythms), Changes = new(so.Changes), Figures = new(so.Figures) };
        if ((so.Changes[from.FirstMeasure] & 1) == 0 || LullyRhythm.Parse(so.Rhythms[from.FirstMeasure])[0].FromBefore) return so;
        for (int m = 0; m < to.MeasuresAlike; m++) { draft.Rhythms.Add(so.Rhythms[from.FirstMeasure + m]); draft.Changes.Add(so.Changes[from.FirstMeasure + m]); }
        for (int c = 0; c < so.Line.Chords.Count; c++)
        {
            var span = so.Line.Chords[c];
            if (span.On < start || span.On >= end) continue;
            spans.Add(span with { On = span.On + shift, Length = Math.Min(span.Off, end) - span.On });
            line.BassStep.Add(so.Line.BassStep[c]);
        }
        for (int i = 0; i < so.Line.On.Count; i++)
        {
            if (so.Line.On[i] < start || so.Line.On[i] >= end) continue;
            line.On.Add(so.Line.On[i] + shift); line.Length.Add(Math.Min(so.Line.Length[i], end - so.Line.On[i])); line.Step.Add(so.Line.Step[i]);
        }
        line.Chords = spans;
        return draft;
    }

    // the units of a measure of a phrase on which its ground has a new chord
    private int MaskOf(LullyGround ground, int measure) =>
        measure >= LullyGround.Measures ? 1 : ground.Chords.Where(c => c.Beat / _meter.UnitsInMeasure == measure).Aggregate(0, (mask, c) => mask | (1 << (c.Beat % _meter.UnitsInMeasure)));

    private (LullyChord Chord, LullyKey Key) ChordOf(LullyGround ground, LullyPhrase phrase, long at)
    {
        long beat = (at - (phrase.FirstMeasure * _meter.Measure)) / _meter.Unit;
        if (beat >= LullyGround.Measures * _meter.UnitsInMeasure) return (new LullyChord(0, _homeMinor ? LullyChordKind.Minor : LullyChordKind.Major, 0), new LullyKey(0, _homeMinor));
        var chord = ground.Chords.Last(c => c.Beat <= beat);
        return (chord.Chord, chord.Key);
    }

    private Draft? PlanPhrase(Draft so, IReadOnlyList<LullyPhrase> phrases, int p, bool firstStrain, bool lastStrain, LullyTheme? theme, LullyGround? ground)
    {
        var phrase = phrases[p];
        bool last = p == phrases.Count - 1;
        int unitOfBar = (int)(_meter.Upbeat / _meter.Unit);
        var changes = new List<int>(so.Changes);
        var places = new List<LullyHarmonyPlanner.Place>();
        for (int m = so.Changes.Count; m <= phrase.LastMeasure; m++)
        {
            var place = PlaceOf(phrase, m, last);
            var table = _dance.ChordChanges[place];
            int mask = -1;
            if (ground != null) mask = MaskOf(ground, m - phrase.FirstMeasure);
            for (int attempt = 0; attempt < 60 && mask < 0; attempt++)
            {
                // the harmony often moves as it moved some measures before
                int back = m - (_random.NextDouble() < 0.5 ? 1 : _random.NextDouble() < 0.5 ? 2 : 4);
                int candidate = attempt < 6 && back >= phrase.FirstMeasure && _random.NextDouble() < 0.25 && place == LullyPlace.Middle ? changes[back] : LullyDraw.From(table, _random);
                if (m == 0 && (candidate & 1) == 0) continue;
                if (place is LullyPlace.Close or LullyPlace.StrainClose && (candidate >> unitOfBar & 1) == 0) continue;
                if (place == LullyPlace.StrainClose && candidate >> (unitOfBar + 1) != 0) continue;
                mask = candidate; break;
            }
            if (mask < 0) return null;
            changes.Add(mask);
            for (int u = 0; u < _meter.UnitsInMeasure; u++)
                if ((mask >> u & 1) != 0)
                {
                    long on = (m * _meter.Measure) - _meter.Upbeat + (u * _meter.Unit);
                    places.Add(new(on, _meter.Strength(on) <= 1, u == unitOfBar && m == phrase.LastMeasure));
                }
        }
        var lastChord = so.Line.Chords.Count == 0 ? ((LullyChord, LullyKey)?)null
            : (so.Line.Chords[^1].Chord.Transposed(-_homeTonic), so.Line.Chords[^1].Key with { Tonic = so.Line.Chords[^1].Key.Tonic - _homeTonic });
        var mode = _homeMinor ? _tables.HomeMinor : _tables.HomeMajor;
        long phraseEnd = Math.Min(so.Line.End, ((phrase.LastMeasure + 1) * _meter.Measure) - _meter.Upbeat);
        double Carries(int i, LullyChord chord) => theme!.Cost(places[i].On, i + 1 < places.Count ? places[i + 1].On : phraseEnd, chord.Transposed(_homeTonic), _meter);
        var chords = ground != null ? places.Select(at => ChordOf(ground, phrase, at.On)).ToArray() : _planner.Draw(places, lastChord, firstStrain ? mode.FirstChord : mode.FirstChordOfLaterStrain, phrase.Key, phrase.Close, last, _random,
            theme == null ? null : (i, chord) => Math.Exp(-Carries(i, chord)), endsThePiece: last && lastStrain);
        if (chords == null) return null;
        double carried = theme == null ? 0 : Enumerable.Range(0, chords.Length).Sum(i => Carries(i, chords[i].Chord));

        var spans = new List<LullyChordSpan>(so.Line.Chords);
        if (spans.Count > 0 && places[0].On > spans[^1].Off) spans[^1] = spans[^1] with { Length = places[0].On - spans[^1].On };
        for (int i = 0; i < chords.Length; i++)
        {
            long off = i + 1 < places.Count ? places[i + 1].On : phraseEnd;
            var chord = chords[i].Chord.Transposed(_homeTonic);
            spans.Add(new LullyChordSpan(places[i].On, off - places[i].On, chord, chords[i].Key with { Tonic = chords[i].Key.Tonic + _homeTonic }, new LullyPitch(0, 0)));
        }
        // the piece ends from the dominant on its root, whether that chord was drawn here or taken over
        if (last && lastStrain && ground == null && phrase.Close == LullyClose.OnTonic)
        {
            int close = spans.FindLastIndex(s => s.On <= phrase.LastMeasure * _meter.Measure);
            if (close > 0 && !spans[close - 1].Chord.IsDominantOnItsRootIn(phrase.Key.Tonic + _homeTonic)) return null;
        }
        var line = so.Line.Copy();
        line.Chords = spans;
        double score = 0;
        Span<int> places2 = stackalloc int[LullyOuterVoiceChoices.MostFeatures];
        Span<double> scores = stackalloc double[4];
        Span<int> steps = stackalloc int[4];
        var weights = _choices;
        int firstNew = line.BassStep.Count;
        for (int c = firstNew; c < spans.Count; c++)
        {
            int letter = LullyPitch.LetterOfFifths(spans[c].Chord.BassFifths);
            if (theme?.StepAt(4, spans[c].On) is int stated and >= 0)
            {
                if (((stated % 7) + 7) % 7 != letter) return null;
                line.BassStep.Add(stated); score += CommonBassChance;
                continue;
            }
            var context = line.BassContext(c);
            int n = 0;
            for (int step = LullyOuterVoiceChoices.LowestBass; step <= 30 && n < 4; step++)
            {
                if (((step % 7) + 7) % 7 != letter) continue;
                var f = new LullyFeatureList(places2);
                LullyOuterVoiceChoices.Bass(context, step, ref f);
                steps[n] = step; scores[n] = weights.Sum(f.Features);
                if (c > 0) scores[n] -= LullyMelodicMoves.Fault(LullyPitch.At(line.BassStep[c - 1], spans[c - 1].Chord.BassFifths), LullyPitch.At(step, spans[c].Chord.BassFifths), LullyMelodicMoves.SemitoneInBasse);
                n++;
            }
            int chosen = LullyDraw.ByScore(scores[..n], _random, out double log);
            score += log;
            line.BassStep.Add(steps[chosen]);
        }
        return new Draft { Line = line, Rhythms = new(so.Rhythms), Changes = changes, Figures = new(so.Figures), Theme = theme, Score = (0.4 * score / Math.Max(1, spans.Count - firstNew)) - (0.06 * carried) };
    }

    private static LullyPlace PlaceOf(LullyPhrase phrase, int measure, bool lastPhrase) =>
        measure == phrase.LastMeasure ? (lastPhrase ? LullyPlace.StrainClose : LullyPlace.Close)
        : measure == phrase.LastMeasure - 1 ? LullyPlace.BeforeClose
        : measure == phrase.FirstMeasure ? LullyPlace.First : LullyPlace.Middle;

    private Draft? AddMelody(Draft plan, LullyPhrase phrase, bool last)
    {
        var line = plan.Line.Copy();
        var rhythms = new List<string>(plan.Rhythms);
        // the rhythm of every measure of the phrase
        for (int m = rhythms.Count; m <= phrase.LastMeasure; m++)
        {
            var place = PlaceOf(phrase, m, last);
            bool held = rhythms.Count > 0 && LullyRhythm.Parse(rhythms[^1])[^1].IntoNext;
            var stated = plan.Theme?.Statements.FirstOrDefault(s => s.Part == 0 && s.Start == m * _meter.Measure, new LullyStatement(-1, 0, 0));
            string? chosen = stated is { Part: 0 } ? plan.Theme!.Motive.Cell(restBefore: m == 0) : PickRhythm(rhythms, place, m, held, phrase, line);
            if (chosen == null) return null;
            rhythms.Add(chosen);
            long from = (m * _meter.Measure) - _meter.Upbeat;
            foreach (var note in LullyRhythm.Parse(chosen))
            {
                if (note.Rest) continue;
                if (note.FromBefore && line.On.Count > 0) { line.Length[^1] += note.Length; continue; }
                line.On.Add(from + note.On); line.Length.Add(note.Length);
            }
        }
        int firstNew = line.Step.Count;
        // the last note of the phrase before, and those of an opening taken over
        for (int i = Math.Max(0, line.On.FindIndex(on => on >= (phrase.FirstMeasure * _meter.Measure) - _meter.Upbeat) - 1); i < firstNew - 1; i++)
            if (line.FailsToRise(i)) return null;
        double score = 0;
        Span<int> places = stackalloc int[LullyOuterVoiceChoices.MostFeatures];
        Span<double> scores = stackalloc double[20];
        var weights = _choices;
        for (int i = firstNew; i < line.On.Count; i++)
        {
            var context = line.MelodyContext(i, i + 1 < line.On.Count ? line.On[i + 1] : line.End);
            int low = context.Previous < 0 ? 30 : Math.Max(LullyOuterVoiceChoices.LowestDessus, context.Previous - 7);
            int high = context.Previous < 0 ? 38 : Math.Min(LullyOuterVoiceChoices.HighestDessus, context.Previous + 7);
            for (int step = low; step <= high; step++)
            {
                var f = new LullyFeatureList(places);
                LullyOuterVoiceChoices.Melody(context, step, ref f);
                scores[step - low] = weights.Sum(f.Features);
            }
            bool rises = i > 0 && line.MustRise(i - 1);
            if (plan.Theme?.StepAt(0, line.On[i]) is int stated and >= 0) { line.Step.Add(stated); score += CommonDessusChance; }
            else
            {
                int chosen = LullyDraw.ByScore(scores[..(high - low + 1)], _random, out double log);
                if (rises && line.Step[i - 1] + 1 is var tonic) { if (tonic > high) return null; log += scores[tonic - low] - scores[chosen]; chosen = tonic - low; }
                line.Step.Add(low + chosen);
                score += log;
            }
            if (rises && line.FailsToRise(i - 1)) return null;
        }
        if (last && line.MustRise(line.Step.Count - 1)) return null;
        int added = line.On.Count - firstNew;
        if (added == 0) return null;
        double faults = Faults(line, firstNew, phrase, last) + (plan.Theme == null ? 0 : FaultsWithStatements(line, plan.Theme, line.On[firstNew]));
        return new Draft { Line = line, Rhythms = rhythms, Changes = plan.Changes, Figures = plan.Figures, Theme = plan.Theme, Score = -Math.Abs(plan.Score - (0.4 * CommonBassChance)) - Math.Abs((score / added) - CommonDessusChance) - (faults / Math.Sqrt(added)) };
    }

    // the statements of the other parts against the dessus: parallels from beat to beat, and seconds and sevenths struck together
    private double FaultsWithStatements(LullyStrainLine line, LullyTheme theme, long from)
    {
        double faults = 0;
        foreach (var s in theme.Statements)
        {
            if (s.Part == 0 || s.Start < from) continue;
            int belowBefore = -1, aboveBefore = -1;
            LullyPitch? last = null;
            foreach (var note in theme.Motive.Notes)
            {
                long at = s.Start + note.On;
                var span = line.Chords[line.ChordAt(at)];
                var pitch = Spell(note.Step + s.Shift, span.Chord, span.Key, last?.Step, null);
                if (last is LullyPitch earlier) faults += 0.6 * LullyMelodicMoves.Fault(earlier, pitch);
                last = pitch;
                int index = line.On.FindLastIndex(on => on <= at);
                if (index < 0 || line.On[index] + line.Length[index] <= at) continue;
                int below = note.Step + s.Shift, above = line.Step[index];
                if (belowBefore >= 0 && LullyOuterVoiceChoices.Motion(belowBefore, aboveBefore, below, above) is 1 or 2) faults += 1.5;
                if (line.On[index] == at && (((above - below) % 7) + 7) % 7 is 1 or 6) faults += _meter.Strength(at) <= 2 ? 1.5 : 0.4;
                if (above < below) faults += 0.8;
                (belowBefore, aboveBefore) = (below, above);
            }
        }
        return faults;
    }

    // a rhythm heard some measures before is likely to come again
    private string? PickRhythm(List<string> rhythms, LullyPlace place, int measure, bool held, LullyPhrase phrase, LullyStrainLine line)
    {
        long from = (measure * _meter.Measure) - _meter.Upbeat;
        // for the chords that begin while one of the rhythm's notes sounds
        double Arriving(LullyRhythmNote[] notes)
        {
            double sum = 0;
            for (int c = Math.Max(1, line.ChordAt(from)); c < line.Chords.Count && line.Chords[c].On < from + _meter.Measure; c++)
                foreach (var note in notes)
                    if (!note.Rest && line.Chords[c].On - from is var at && at < note.On + note.Length && (at > note.On || (note.FromBefore && at == note.On)))
                        sum += _tables.ChordUnderANote[(_meter.Strength(line.Chords[c].On) <= 1 ? 0 : 4) + Math.Min(3, line.Chords[c - 1].Chord.SharedWith(line.Chords[c].Chord))];
            return sum;
        }
        // the beats the dessus would make with the basse, which strikes wherever a chord begins (ruling D608 ninth amendment)
        double Together(LullyRhythmNote[] notes)
        {
            if (!_dance.Together.Counts) return 0;
            double cost = 0;
            for (long beat = from; beat < from + _meter.Measure; beat += LullyBeatRhythms.Beat)
            {
                int dessus = 0, chords = 0;
                foreach (var note in notes) if (!note.Rest && !note.FromBefore) dessus |= LullyBeatRhythms.At(from + note.On, beat);
                for (int c = line.ChordAt(from); c < line.Chords.Count && line.Chords[c].On < beat + LullyBeatRhythms.Beat; c++) chords |= LullyBeatRhythms.At(line.Chords[c].On, beat);
                cost += _dance.Together.Cost(0, dessus) >= LullyBeatRhythms.Nowhere ? LullyBeatRhythms.Nowhere : _dance.Together.Cost(dessus, chords);
            }
            return cost;
        }
        var table = _dance.DessusRhythms[place];
        double all = table.Values.Sum();
        var names = new List<string>(); var scores = new List<double>();
        foreach (var (name, count) in table)
        {
            var notes = LullyRhythm.Parse(name);
            if (notes[0].FromBefore != held) continue;
            if (notes[^1].IntoNext && place is LullyPlace.Close or LullyPlace.StrainClose && notes[^1].IntoNext) continue;
            if (place == LullyPlace.StrainClose && notes[^1].On > _meter.Upbeat) continue;
            double score = Math.Log(count / all) + Arriving(notes) - Together(notes);
            for (int b = 0; b < Back.Length; b++)
            {
                int there = measure - Back[b];
                if (there >= 0 && there < rhythms.Count) score += rhythms[there] == name ? _tables.RhythmLikeBefore[b] + _dance.Adjustments.RhythmLikeBefore[b] : 0;
            }
            names.Add(name); scores.Add(score);
        }
        if (names.Count == 0)
        {
            // no counted rhythm fits what came before: the first note is struck where the scores hold it over, or the reverse
            foreach (var (name, count) in table)
            {
                var notes = LullyRhythm.Parse(name);
                if (notes[0].Rest || (notes[^1].IntoNext && place is LullyPlace.Close or LullyPlace.StrainClose && notes[^1].IntoNext)) continue;
                if (place == LullyPlace.StrainClose && notes[^1].On > _meter.Upbeat) continue;
                names.Add(held ? "~" + name : name.TrimStart('~')); scores.Add(Math.Log(count / all) + Arriving(LullyRhythm.Parse(names[^1])) - Together(LullyRhythm.Parse(names[^1])));
            }
        }
        if (names.Count == 0) return null;
        return names[LullyDraw.ByScore(scores.ToArray(), _random, out _)];
    }
    private static readonly int[] Back = { 1, 2, 4, 8 };

    // what the rules of the time forbid between the outer voices and inside the melody
    private double Faults(LullyStrainLine line, int firstNew, LullyPhrase phrase, bool last)
    {
        double faults = 0;
        var pitches = SpellDessus(line);
        for (int i = Math.Max(1, firstNew); i < line.On.Count; i++)
        {
            int before = line.ChordAt(line.On[i - 1]), now = line.ChordAt(line.On[i]);
            int motion = LullyOuterVoiceChoices.Motion(line.BassStep[before], line.Step[i - 1], line.BassStep[now], line.Step[i]);
            if (motion is 1 or 2) faults += 2.5;
            int steps = Math.Abs(line.Step[i] - line.Step[i - 1]);
            faults += 0.6 * LullyMelodicMoves.Fault(pitches[i - 1], pitches[i]);
            if (steps == 6) faults += 2;
            // a note held into a chord that has the same letter with another sign
            for (int c = before + 1; c <= now && line.Chords[c].On < line.On[i - 1] + line.Length[i - 1]; c++)
                if (line.Chords[c].Chord.MemberOnLetter(pitches[i - 1].Letter) is var held and not 4 && line.Chords[c].Chord.NoteFifths(held) != pitches[i - 1].Fifths) faults += 4;
            if (line.Step[i] <= line.BassStep[now] + 2) faults += 1;
        }
        // two chords in a row with the bass and the dessus in octaves at the bar lines
        int close = line.On.FindLastIndex(on => on <= phrase.LastMeasure * _meter.Measure);
        int chord = line.ChordAt(phrase.LastMeasure * _meter.Measure);
        int member = line.Chords[chord].Chord.MemberOnLetter(((line.Step[close] % 7) + 7) % 7);
        if (member == 4) faults += 3;
        if (last && (member != 0)) faults += phrase.Close == LullyClose.OnTonic ? 4 : 0;
        return faults;
    }

    /// <summary>Gives every note of the dessus its alteration from the chord, or from the key where it stands outside the chord.</summary>
    public static LullyPitch[] SpellDessus(LullyStrainLine line)
    {
        var result = new LullyPitch[line.Step.Count];
        for (int i = 0; i < result.Length; i++)
        {
            var span = line.Chords[line.ChordAt(line.On[i])];
            result[i] = Spell(line.Step[i], span.Chord, span.Key, i > 0 ? line.Step[i - 1] : null, i + 1 < result.Length ? line.Step[i + 1] : null);
        }
        return result;
    }

    public static LullyPitch Spell(int step, LullyChord chord, LullyKey key, int? before, int? after)
    {
        int letter = ((step % 7) + 7) % 7;
        int member = chord.MemberOnLetter(letter);
        if (member != 4) return LullyPitch.At(step, chord.NoteFifths(member));
        int degree = (((letter - key.TonicLetter) % 7) + 7) % 7;
        // the raised seventh when it touches the tonic above, the raised sixth when it goes to a raised seventh
        bool naturalSixth = key.Minor && chord.MemberOnLetter((key.TonicLetter + 5) % 7) is var sixth and not 4 && chord.NoteFifths(sixth) == key.Tonic - 4;
        bool rising = degree == 6 ? after == step + 1 && !(naturalSixth && before == step - 1) : degree == 5 && after == step + 1;
        if (degree == 5 && key.Minor)
        {
            int seventh = (letter + 1) % 7, at = chord.MemberOnLetter(seventh);
            bool raisedInChord = at != 4 && chord.NoteFifths(at) == key.Tonic + 5;
            if (raisedInChord && (before == step + 1 || after == step + 1)) rising = true;
            else if (at != 4 && !raisedInChord) rising = false;
        }
        return LullyPitch.At(step, key.ScaleFifths(letter, rising));
    }

    /// <summary>Gives every note of a part but the dessus its alteration, once all its notes stand.</summary>
    public static void SpellPart(LullyStrainLine line, IReadOnlyList<LullyNote> notes)
    {
        for (int i = 0; i < notes.Count; i++)
        {
            var span = line.Chords[line.ChordAt(notes[i].On)];
            notes[i].Pitch = Spell(notes[i].Pitch!.Value.Step, span.Chord, span.Key, i > 0 ? notes[i - 1].Pitch!.Value.Step : null, i + 1 < notes.Count ? notes[i + 1].Pitch!.Value.Step : null);
        }
    }

    private LullyOuterVoices Finish(Draft draft, bool lastStrain)
    {
        var line = draft.Line;
        var spelled = SpellDessus(line);
        var spans = new List<LullyChordSpan>();
        for (int c = 0; c < line.Chords.Count; c++)
            spans.Add(line.Chords[c] with { Bass = LullyPitch.At(line.BassStep[c], line.Chords[c].Chord.BassFifths) });
        line.Chords = spans;
        var dessus = new List<LullyNote>();
        for (int i = 0; i < line.On.Count; i++) dessus.Add(new LullyNote { On = line.On[i], Length = line.Length[i], Pitch = spelled[i] });
        LullyTrills.Mark(line, dessus, _tables.Trills, _random);
        var bass = new LullyBassFigureWriter(_dance, _choices, _random).Write(line, dessus, lastStrain);
        if (draft.Theme != null) { draft.Theme.Place(4, bass); SpellPart(line, bass); }
        return new LullyOuterVoices { Line = line, Dessus = dessus, Bass = bass, Theme = draft.Theme };
    }
}
