namespace Zylafaun.Services.Generators.Lully;

/// <summary>
/// Fills the three inner parts, haute-contre, taille and quinte, between a finished dessus and bass. First every beat
/// gets one note in each part: the best run of chords through the strain is sought, all three parts together. Then
/// each part gets its rhythm: notes held or struck again, and passing notes between the beats.
/// </summary>
public sealed class LullyInnerPartWriter
{
    private readonly LullyStyleTables _tables;
    private readonly LullyWeights _choices;
    private readonly LullyBeatRhythms _together;
    private readonly Random _random;
    public LullyInnerPartWriter(LullyStyleTables tables, LullyDanceTables dance, Random random) { _tables = tables; _choices = tables.ChoicesFor(dance); _together = dance.Together; _random = random; }

    /// <summary>How many partial solutions are carried along.</summary>
    public int Width { get; init; } = 40;
    /// <summary>How much chance enters the choice; 0 always takes the best.</summary>
    public double Chance { get; init; } = 1.0;

    /// <summary>The times in which quinte and basse are silent and the taille has the bass line.</summary>
    public IReadOnlyList<LullyTrio> Trios { get; init; } = Array.Empty<LullyTrio>();

    private bool InTrio(long at) => Trios.Any(t => at >= t.From && at < t.To);

    /// <summary>A step of the bass, octaves higher, where the taille plays it.</summary>
    private static int InTaille(int step)
    {
        while (step < LullyInnerChoices.Lowest[1] + 3) step += 7;
        return step;
    }

    private sealed class Path
    {
        public Path? Before;
        public LullyBeat Beat;
        public int Move1 = 9, Move2 = 9, Move3 = 9;
        public double Score;
    }

    /// <param name="theme">In a fast section, the motive and its statements: they stand where they are, and a part is silent until its first one.</param>
    public List<List<LullyNote>> Write(LullyStrainLine line, IReadOnlyList<LullyNote> dessus, IReadOnlyList<LullyNote> bass, LullyTheme? theme = null)
    {
        var meter = line.Meter;
        long unit = meter.Unit, start = line.Chords[0].On, end = line.End;
        var times = new List<long>();
        for (long t = start; t < end; t += unit) times.Add(t);
        var weights = _choices;
        var front = new List<Path>();
        var enters = Enumerable.Range(0, 5).Select(part => theme?.Enters(part) ?? long.MinValue).ToArray();
        for (int i = 0; i < times.Count; i++)
        {
            long t = times[i];
            int chord = line.ChordAt(t);
            var span = line.Chords[chord];
            var spanBefore = line.Chords[i > 0 ? line.ChordAt(times[i - 1]) : chord];
            var context = new LullyInnerContext
            {
                Chord = line.Chords[chord].Chord, Key = line.Chords[chord].Key, Strength = meter.Strength(t),
                DessusNow = StepAt(dessus, t), BassNow = t < enters[4] ? line.BassStep[chord] : StepAt(bass, t),
            };
            var sounding = enters.Select(from => t >= from).ToArray();
            bool trio = InTrio(t);
            if (trio && InTrio(t - unit)) sounding[3] = sounding[4] = false;
            int many = sounding.Count(s => s);
            if (i > 0)
            {
                int before = line.ChordAt(times[i - 1]);
                context.ChordBefore = line.Chords[before].Chord; context.KeyBefore = line.Chords[before].Key; context.SameChord = before == chord; context.HasBefore = true;
                // a part that rests on the beat strikes nothing there
                context.DessusThereBefore = Sounds(dessus, t) is null || Sounds(dessus, t - 1)?.Step == context.DessusNow;
                context.BassThereBefore = Sounds(bass, t) is null || Sounds(bass, t - 1)?.Step == context.BassNow;
                context.DessusByStep = Sounds(dessus, t - 1) is LullyPitch came && Math.Abs(came.Step - context.DessusNow) == 1;
            }
            if (Sounds(dessus, t) is LullyPitch above) { context.DessusPitch = above; context.DessusNew = i > 0 && Sounds(dessus, t - 1) != above; }
            if (Sounds(bass, t) is LullyPitch under) { context.BassPitch = under; context.BassNew = i > 0 && Sounds(bass, t - 1) != under; }
            // everything that sounds on the beat together, where both outer parts sound
            bool whole = many > 2 && sounding[0] && sounding[4] && Sounds(dessus, t) is not null && Sounds(bass, t) is not null;
            ulong inDessus = whole ? LullySonority.Bit(context.BassPitch, context.DessusPitch) : 0;
            var newInDessus = NotesBetween(dessus, bass, t, unit);
            bool closing = t >= (line.Phrases[^1].LastMeasure * meter.Measure);
            // a part that takes another note here strikes this place of the beat, which the outer parts may leave free
            double strikes = 0;
            if (_together.Counts && i > 0)
            {
                long beat = LullyBeatRhythms.BeatOf(t);
                strikes = _together.Cost(LullyBeatRhythms.Struck(dessus, beat) | LullyBeatRhythms.Struck(bass, beat), LullyBeatRhythms.At(t, beat));
            }
            var next = new Dictionary<(int, int, int), Path>();
            var starts = i == 0 ? new List<Path?> { null } : front.Cast<Path?>().ToList();
            object gate = new();
            void Extend(Path? from)
            {
                var c = context;
                if (from != null) { c.Before = from.Beat; c.MoveBefore1 = from.Move1; c.MoveBefore2 = from.Move2; c.MoveBefore3 = from.Move3; }
                else { c.MoveBefore1 = c.MoveBefore2 = c.MoveBefore3 = 9; }
                Span<int> places = stackalloc int[LullyInnerChoices.MostFeatures];
                var choices = new List<int>[3];
                var costs = new double[3][];
                var sonority = new ulong[3][];
                for (int v = 0; v < 3; v++)
                {
                    int stated = theme?.StepAt(v + 1, t) ?? -1;
                    choices[v] = stated >= 0 ? new List<int> { stated } : Choices(c, v, from, closing);
                    if (trio && v == 1) choices[v] = new List<int> { InTaille(c.BassNow) };
                    if (choices[v].Count == 0) choices[v] = Choices(c, v, (int?)null, closing);
                    // the second upper part of a trio stays between the other two, a third or a sixth from the dessus where it can
                    if (trio && v == 0 && choices[v].Where(s => s >= InTaille(c.BassNow) && s <= c.DessusNow).ToList() is { Count: > 0 } between) choices[v] = between;
                    costs[v] = new double[choices[v].Count];
                    sonority[v] = new ulong[choices[v].Count];
                    if (whole && sounding[v + 1])
                        for (int k = 0; k < costs[v].Length; k++) sonority[v][k] = LullySonority.Bit(c.BassPitch, LullyOuterVoiceWriter.Spell(choices[v][k], span.Chord, span.Key, null, null));
                    if (trio && v == 0) for (int k = 0; k < costs[v].Length; k++) costs[v][k] = Math.Abs(c.DessusNow - choices[v][k]) % 7 is 2 or 5 ? 0 : 1.2;
                    if (sounding[v + 1] && newInDessus.Count > 0)
                        for (int k = 0; k < costs[v].Length; k++) costs[v][k] += AgainstNotesBetween(newInDessus, LullyOuterVoiceWriter.Spell(choices[v][k], span.Chord, span.Key, null, null));
                    if (from == null || !sounding[v + 1]) continue;
                    var last = LullyOuterVoiceWriter.Spell(from.Beat[v + 1], spanBefore.Chord, spanBefore.Key, null, null);
                    for (int k = 0; k < costs[v].Length; k++) costs[v][k] += LullyMelodicMoves.Fault(last, LullyOuterVoiceWriter.Spell(choices[v][k], span.Chord, span.Key, null, null), LullyMelodicMoves.SemitoneInside);
                }
                for (int ka = 0; ka < choices[0].Count; ka++)
                    for (int kb = 0; kb < choices[1].Count; kb++)
                        for (int kq = 0; kq < choices[2].Count; kq++)
                        {
                            int a = choices[0][ka], b = choices[1][kb], q = choices[2][kq];
                            var f = new LullyFeatureList(places);
                            LullyInnerChoices.Chord(c, a, b, q, ref f);
                            double score = (from?.Score ?? 0) + weights.Sum(f.Features) - Forbidden(c, a, b, q, sounding, many) - costs[0][ka] - costs[1][kb] - costs[2][kq];
                            if (whole) score -= _tables.SonorityCost(inDessus | sonority[0][ka] | sonority[1][kb] | sonority[2][kq]);
                            if (strikes > 0 && from != null && (a != from.Beat.HauteContre || b != from.Beat.Taille || q != from.Beat.Quinte)) score -= strikes;
                            if (Chance > 0) score += Chance * Gumbel(i, a, b, q);
                            var key = (a, b, q);
                            if (next.TryGetValue(key, out var there) && there.Score >= score) continue;
                            next[key] = new Path
                            {
                                Before = from, Beat = new LullyBeat(c.DessusNow, a, b, q, c.BassNow), Score = score,
                                Move1 = from == null ? 9 : LullyOuterVoiceChoices.MoveBucket(a - from.Beat.HauteContre),
                                Move2 = from == null ? 9 : LullyOuterVoiceChoices.MoveBucket(b - from.Beat.Taille),
                                Move3 = from == null ? 9 : LullyOuterVoiceChoices.MoveBucket(q - from.Beat.Quinte),
                            };
                        }
            }
            _ = gate;
            foreach (var from in starts) Extend(from);
            front = next.Values.OrderByDescending(p => p.Score).Take(Width).ToList();
        }
        var beats = new LullyBeat[times.Count];
        for (var (p, i) = (front[0], times.Count - 1); p != null; p = p.Before!, i--) beats[i] = p.Beat;
        return Rhythms(line, dessus, bass, times, beats, theme);
    }

    // one draw of chance for every beat and chord, the same whichever way the search comes to it
    private readonly Dictionary<(int, int, int, int), double> _gumbels = new();
    private double Gumbel(int beat, int a, int b, int c)
    {
        if (_gumbels.TryGetValue((beat, a, b, c), out double known)) return known;
        double g = -Math.Log(-Math.Log((_random.NextDouble() * 0.999998) + 0.000001));
        return _gumbels[(beat, a, b, c)] = g;
    }

    public static List<int> Choices(in LullyInnerContext c, int part, int? before, bool closing)
    {
        var result = new List<int>();
        int low = LullyInnerChoices.Lowest[part], high = LullyInnerChoices.Highest[part];
        for (int step = low; step <= high; step++)
        {
            bool inChord = c.Chord.MemberOnLetter(((step % 7) + 7) % 7) != 4;
            if (before is int from && Math.Abs(step - from) > 5) continue;
            if (!inChord && (closing || before is not int b || Math.Abs(step - b) > 1)) continue;
            result.Add(step);
        }
        return result;
    }
    private static List<int> Choices(in LullyInnerContext c, int part, Path? from, bool closing) =>
        Choices(c, part, from == null ? null : from.Beat[part + 1], closing);

    /// <summary>What a second struck together with the dessus costs, neither note there before: more than anything it could be good for.
    /// Between the beats such a second costs the same with the dessus, and less between two inner parts and with the basse.</summary>
    private const double StruckSecond = 30, StruckSecondInside = 2;

    // rules of the time that are kept whatever the count says: no parallel octaves or fifths, no doubled leading note, the third present,
    // no second struck together with the dessus, no minor second with the basse
    private static double Forbidden(in LullyInnerContext c, int a, int b, int q, bool[] sounding, int many)
    {
        double faults = 0;
        Span<int> now = stackalloc int[] { c.DessusNow, a, b, q, c.BassNow };
        for (int v = 1; v <= 3; v++) if (sounding[0] && sounding[v] && LullyInnerChoices.StrikesASecond(c, v, now[v])) faults += StruckSecond;
        for (int v = 1; v <= 3; v++)
            if (sounding[4] && sounding[v] && Math.Abs(now[v] - c.BassNow) == 1 && LullyInnerChoices.StrikesTheBasse(c, v, LullyOuterVoiceWriter.Spell(now[v], c.Chord, c.Key, null, null))) faults += StruckSecond;
        for (int v = 1; v <= 3; v++)
            if (sounding[0] && sounding[4] && sounding[v] && c.DessusNow - now[v] == 1 && LullyInnerChoices.LiesUnderTheBassNote(c, LullyOuterVoiceWriter.Spell(now[v], c.Chord, c.Key, null, null))) faults += StruckSecond;
        // nor does the dessus come to a note against one an inner part keeps, but as Lully has it (ruling D608 seventh amendment)
        if (c.HasBefore && sounding[0] && c.DessusNew)
            for (int v = 1; v <= 3; v++)
                if (sounding[v] && now[v] == c.Before[v] && LullySevenths.DessusStrikesAgainst(c.DessusPitch, LullyOuterVoiceWriter.Spell(now[v], c.Chord, c.Key, null, null), c.DessusByStep, (c.DessusNow - c.BassNow) % 7 == 0, onABeat: true)) faults += StruckSecond;
        if (many is > 1 and < 5)
        {
            // while parts are still silent, the others make the chord: its fifth is not the lowest note, its third is there
            int lowest = int.MaxValue; bool third = false;
            for (int i = 0; i < 5; i++)
                if (sounding[i]) { lowest = Math.Min(lowest, now[i]); third |= c.Chord.MemberOnLetter(((now[i] % 7) + 7) % 7) == 1; }
            if (c.Chord.MemberOnLetter(((lowest % 7) + 7) % 7) == 2) faults += 2;
            if (!third) faults += 1.2;
        }
        if (c.HasBefore)
            for (int i = 0; i < 5; i++)
                for (int j = i + 1; j < 5; j++)
                {
                    if ((i == 0 && j == 4) || !sounding[i] || !sounding[j]) continue;
                    int motion = LullyOuterVoiceChoices.Motion(Math.Min(c.Before[i], c.Before[j]), Math.Max(c.Before[i], c.Before[j]), now[i] <= now[j] == c.Before[i] <= c.Before[j] ? Math.Min(now[i], now[j]) : -1, Math.Max(now[i], now[j]));
                    if (motion is 1 or 2) faults += 0.8;
                }
        return faults;
    }

    /// <summary>What it costs an inner part to keep a note while the dessus comes, between two beats, to the one a semitone above it or to the one
    /// next below it. Lully has the first a quarter as often as the writer had without this cost, and the second a fifth as often.</summary>
    private const double BesideAKeptNote = 2.4;

    // the notes of the dessus that begin between a beat and the next, whether they come by step, and whether the basse has them too
    private static List<(long On, LullyPitch Pitch, bool ByStep, bool OnTheBassNote)> NotesBetween(IReadOnlyList<LullyNote> dessus, IReadOnlyList<LullyNote> bass, long beat, long unit)
    {
        var result = new List<(long, LullyPitch, bool, bool)>();
        for (int i = Math.Max(0, IndexAt(dessus, beat)); i < dessus.Count && dessus[i].On < beat + unit; i++)
        {
            if (dessus[i].On <= beat || dessus[i].Pitch is not LullyPitch pitch) continue;
            var before = Sounds(dessus, dessus[i].On - 1);
            if (before == pitch) continue;
            result.Add((dessus[i].On, pitch, before is LullyPitch came && Math.Abs(came.Step - pitch.Step) == 1, Sounds(bass, dessus[i].On)?.Letter == pitch.Letter));
        }
        return result;
    }

    private static double AgainstNotesBetween(List<(long On, LullyPitch Pitch, bool ByStep, bool OnTheBassNote)> between, LullyPitch kept, long from = long.MinValue, long to = long.MaxValue)
    {
        double cost = 0;
        foreach (var (on, pitch, byStep, onTheBassNote) in between)
            if (on <= from || on >= to) continue;
            else if (LullySevenths.DessusStrikesAgainst(pitch, kept, byStep, onTheBassNote, onABeat: false)) cost += StruckSecond;
            else if (pitch.Step - kept.Step == -1 || (pitch.Step - kept.Step == 1 && pitch.Midi - kept.Midi == 1)) cost += BesideAKeptNote;
        return cost;
    }

    private static bool DessusStrikesAgainst(IReadOnlyList<LullyNote> dessus, IReadOnlyList<LullyNote> bass, long beat, LullyPitch kept)
    {
        if (!Begins(dessus, beat, beat + 1) || Sounds(dessus, beat) is not LullyPitch pitch) return false;
        var before = Sounds(dessus, beat - 1);
        return before != pitch && LullySevenths.DessusStrikesAgainst(pitch, kept, before is LullyPitch came && Math.Abs(came.Step - pitch.Step) == 1, Sounds(bass, beat)?.Letter == pitch.Letter, onABeat: true);
    }

    private static int StepAt(IReadOnlyList<LullyNote> notes, long at)
    {
        int found = IndexAt(notes, at);
        return found < 0 ? -1 : notes[found].Pitch!.Value.Step;
    }
    private static int IndexAt(IReadOnlyList<LullyNote> notes, long at)
    {
        // where the part rests, the note before the rest still counts
        int low = 0, high = notes.Count - 1, found = notes.Count > 0 ? 0 : -1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            if (notes[middle].On <= at) { found = middle; low = middle + 1; } else high = middle - 1;
        }
        return found;
    }

    private List<List<LullyNote>> Rhythms(LullyStrainLine line, IReadOnlyList<LullyNote> dessus, IReadOnlyList<LullyNote> bass, List<long> times, LullyBeat[] beats, LullyTheme? theme)
    {
        long unit = line.Meter.Unit;
        var result = new List<List<LullyNote>>();
        var kinds = new int[3][];
        long closeAt = line.Phrases[^1].LastMeasure * line.Meter.Measure;
        var weights = _choices;
        for (int v = 0; v < 3; v++)
        {
            kinds[v] = new int[times.Count];
            var notes = new List<LullyNote>();
            for (int i = 0; i < times.Count; i++)
            {
                long t = times[i];
                int main = beats[i][v + 1], move = i + 1 < times.Count ? beats[i + 1][v + 1] - main : 99;
                bool same = i > 0 && beats[i - 1][v + 1] == main && notes.Count > 0 && notes[^1].Off == t && notes[^1].Pitch!.Value.Step == main
                    && Plain(line, main, t).Alteration == Plain(line, main, notes[^1].On).Alteration;
                if (t >= closeAt)
                {
                    if (t > closeAt && same) notes[^1].Length += unit; else notes.Add(new LullyNote { On = t, Length = unit, Pitch = new LullyPitch(main, 0) });
                    kinds[v][i] = t > closeAt ? 0 : 1;
                    continue;
                }
                var c = new LullyInnerChoices.RhythmContext
                {
                    Part = v, Strength = line.Meter.Strength(t),
                    DessusBegins = Begins(dessus, t, t + 1), BassBegins = Begins(bass, t, t + 1), DessusDivides = Begins(dessus, t + 1, t + unit), BassDivides = Begins(bass, t + 1, t + unit),
                    KindBack = i >= line.Meter.UnitsInMeasure ? kinds[v][i - line.Meter.UnitsInMeasure] : 4,
                    KindAbove = v > 0 ? kinds[v - 1][i] : 4, KindBefore = i > 0 ? kinds[v][i - 1] : 4,
                };
                var candidates = new List<LullyFigureNote[]>(); var scores = new List<double>();
                if (_tables.InnerFigures.TryGetValue(Place(line.Meter, move), out var table))
                    Collect(table, c, same, line, i, beats, v, t, candidates, scores, weights, dessus, bass, result, notes.Count > 0 ? notes[^1] : null, v == 0 && InTrio(t));
                if (candidates.Count == 0) { candidates.Add(new[] { new LullyFigureNote(0, unit, 0, same) }); scores.Add(0); }
                if (_together.Counts)
                {
                    // what this part may strike with the others in this beat (ruling D608 ninth amendment)
                    long beat = LullyBeatRhythms.BeatOf(t);
                    int struck = LullyBeatRhythms.Struck(dessus, beat) | LullyBeatRhythms.Struck(bass, beat) | LullyBeatRhythms.Struck(notes, beat);
                    foreach (var above in result) struck |= LullyBeatRhythms.Struck(above, beat);
                    for (int k = 0; k < candidates.Count; k++)
                    {
                        int added = 0;
                        foreach (var note in candidates[k]) if (!note.FromBefore) added |= LullyBeatRhythms.At(t + note.On, beat);
                        scores[k] -= _together.Cost(struck, added);
                    }
                }
                var chosen = candidates[LullyDraw.ByScore(scores.ToArray(), _random, out _)];
                kinds[v][i] = LullyInnerChoices.RhythmKind(chosen);
                foreach (var note in chosen)
                {
                    if (note.FromBefore) { notes[^1].Length += note.Length; continue; }
                    notes.Add(new LullyNote { On = t + note.On, Length = note.Length, Pitch = new LullyPitch(main + note.Offset, 0) });
                }
            }
            theme?.Place(v + 1, notes);
            foreach (var trio in Trios)
            {
                if (v == 2) LullyTheme.Clear(notes, trio.From + unit, trio.To);
                if (v != 1) continue;
                LullyTheme.Clear(notes, trio.From, trio.To);
                notes.AddRange(bass.Where(n => n.On >= trio.From && n.On < trio.To).Select(n => new LullyNote { On = n.On, Length = Math.Min(n.Off, trio.To) - n.On, Pitch = new LullyPitch(InTaille(n.Pitch!.Value.Step), 0) }));
                notes.Sort((a, b) => a.On.CompareTo(b.On));
            }
            LullyOuterVoiceWriter.SpellPart(line, notes);
            result.Add(notes);
        }
        return result;
    }

    private static void Collect(Dictionary<string, double> table, in LullyInnerChoices.RhythmContext c, bool same, LullyStrainLine line, int beat, LullyBeat[] beats, int part, long t,
        List<LullyFigureNote[]> candidates, List<double> scores, LullyWeights weights, IReadOnlyList<LullyNote> dessus, IReadOnlyList<LullyNote> bass,
        List<List<LullyNote>> partsAbove, LullyNote? before, bool withDessus)
    {
        Span<int> places = stackalloc int[LullyInnerChoices.MostFeatures];
        double all = table.Values.Sum();
        var (chord, key) = (line.Chords[line.ChordAt(t)].Chord, line.Chords[line.ChordAt(t)].Key);
        int? next = beat + 1 < beats.Length ? beats[beat + 1][part + 1] : null;
        var newInDessus = NotesBetween(dessus, bass, t, line.Meter.Unit);
        foreach (var (name, count) in table)
        {
            var figure = LullyBassFigure.Parse(name);
            if (figure[0].FromBefore && !same) continue;
            double score = Math.Log(count / all);
            var f = new LullyFeatureList(places);
            LullyInnerChoices.Rhythm(c, figure, ref f);
            score += weights.Sum(f.Features);
            // the second upper part of a trio moves with the dessus
            if (withDessus)
            {
                if (figure[0].FromBefore == c.DessusBegins) score -= 1.5;
                if (figure.Skip(1).Any(n => !Begins(dessus, t + n.On, t + n.On + 1))) score -= 1.5;
                if (c.DessusDivides && figure.Length == 1) score -= 1;
            }
            int main = beats[beat][part + 1];
            LullyPitch? last = before == null ? null : Plain(line, before.Pitch!.Value.Step, before.On), rightBefore = before?.Off == t ? last : null;
            var pitches = new LullyPitch[figure.Length];
            for (int i = 0; i < figure.Length; i++)
            {
                var pitch = LullyOuterVoiceWriter.Spell(main + figure[i].Offset, chord, key, i > 0 ? main + figure[i - 1].Offset : last?.Step, i + 1 < figure.Length ? main + figure[i + 1].Offset : next);
                if (last is LullyPitch from) score -= LullyMelodicMoves.Fault(from, pitch, LullyMelodicMoves.SemitoneInside);
                last = pitches[i] = pitch;
                long at = t + figure[i].On;
                if (newInDessus.Count > 0) score -= AgainstNotesBetween(newInDessus, pitch, at, at + figure[i].Length);
                if (Sounds(dessus, at) is LullyPitch d && LullyMelodicMoves.Clash(d, pitch)) score -= 5;
                if (Sounds(bass, at) is LullyPitch b && LullyMelodicMoves.Clash(b, pitch)) score -= 5;
                foreach (var other in partsAbove) if (Sounds(other, at) is LullyPitch o && LullyMelodicMoves.Clash(o, pitch)) score -= 5;
            }
            if (next is int following && last is LullyPitch end) score -= LullyMelodicMoves.Fault(end, Plain(line, following, t + line.Meter.Unit), LullyMelodicMoves.SemitoneInside);
            // Ruling D608 fifth amendment: seconds struck together, at every note of the figure and at the next beat's
            for (int i = 0; i < figure.Length; i++)
            {
                if (figure[i].FromBefore) continue;
                int step = main + figure[i].Offset; long at = t + figure[i].On;
                if ((i > 0 ? pitches[i - 1] : rightBefore) == pitches[i]) continue;
                if (BeginsASecondFrom(dessus, at, step)) score -= StruckSecond;
                if (StrikesTheBasse(bass, at, pitches[i])) score -= StruckSecond;
                if (i == 0) continue;
                if (BeginsASecondFrom(bass, at, step)) score -= StruckSecondInside;
                foreach (var other in partsAbove) if (BeginsASecondFrom(other, at, step)) score -= StruckSecondInside;
            }
            if (next is int after && pitches[^1] != Plain(line, after, t + line.Meter.Unit) && (BeginsASecondFrom(dessus, t + line.Meter.Unit, after) || StrikesTheBasse(bass, t + line.Meter.Unit, Plain(line, after, t + line.Meter.Unit)))) score -= StruckSecond;
            // a figure that comes to the next beat's note early keeps it into that beat
            if (next is int early && figure[^1].Offset != 0 && main + figure[^1].Offset == early && DessusStrikesAgainst(dessus, bass, t + line.Meter.Unit, Plain(line, early, t + line.Meter.Unit))) score -= StruckSecond;
            foreach (var note in figure)
            {
                if (note.Offset == 0) continue;
                int step = main + note.Offset;
                if (step < LullyInnerChoices.Lowest[part] || step > LullyInnerChoices.Highest[part]) { score -= 12; continue; }
                // a passing note is not struck a step from a note of the outer voices, unless both pass
                long at = t + note.On;
                foreach (var other in new[] { dessus, bass })
                {
                    int apart = Math.Abs(StepAt(other, at) - step) % 7;
                    if (apart is 1 or 6 && chord.MemberOnLetter(((step % 7) + 7) % 7) == 4) score -= 0.7;
                }
            }
            candidates.Add(figure); scores.Add(score);
        }
    }

    // the pitch of a step in the chord that sounds at a time, or in its key
    private static LullyPitch Plain(LullyStrainLine line, int step, long at)
    {
        var span = line.Chords[line.ChordAt(at)];
        return LullyOuterVoiceWriter.Spell(step, span.Chord, span.Key, null, null);
    }

    private static LullyPitch? Sounds(IReadOnlyList<LullyNote> notes, long at)
    {
        int found = IndexAt(notes, at);
        return found < 0 || notes[found].On > at || notes[found].Off <= at ? null : notes[found].Pitch;
    }

    // true where a part begins a new note at that time, one it does not have right before, a second from that step
    private static bool BeginsASecondFrom(IReadOnlyList<LullyNote> notes, long at, int step)
        => Begins(notes, at, at + 1) && StepAt(notes, at) is var other && Math.Abs(other - step) == 1 && Sounds(notes, at - 1) != Sounds(notes, at);

    // the basse comes to a note a semitone from this one, which begins with it
    private static bool StrikesTheBasse(IReadOnlyList<LullyNote> bass, long at, LullyPitch pitch)
        => Begins(bass, at, at + 1) && Sounds(bass, at) is LullyPitch under && Math.Abs(under.Step - pitch.Step) == 1 && Math.Abs(under.Midi - pitch.Midi) == 1 && Sounds(bass, at - 1) != under;

    public static bool Begins(IReadOnlyList<LullyNote> notes, long from, long to)
    {
        int found = IndexAt(notes, to - 1);
        return found >= 0 && notes[found].On >= from && notes[found].On < to;
    }

    /// <summary>The name of the table of inner figures: the unit of the meter and the move to the next beat's note.</summary>
    public static string Place(LullyMeter meter, int move) => (meter.Unit == LullyNote.Quarter ? "4>" : "8>") + (move == 99 ? 99 : Math.Clamp(move, -5, 5)).ToString(System.Globalization.CultureInfo.InvariantCulture);
}
