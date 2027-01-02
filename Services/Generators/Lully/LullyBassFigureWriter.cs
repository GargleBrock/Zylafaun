namespace Zylafaun.Services.Generators.Lully;

/// <summary>Gives the bass its figures: what it does while each chord lasts, held, repeated, an octave leap, or notes
/// that lead to the next bass note.</summary>
public sealed class LullyBassFigureWriter
{
    private readonly LullyDanceTables _dance;
    private readonly Random _random;
    private readonly LullyWeights _weights;
    public LullyBassFigureWriter(LullyDanceTables dance, LullyWeights weights, Random random) { _dance = dance; _weights = weights; _random = random; }

    /// <summary>The feature of a figure: how often it goes by step, stays, and leaps, the move to the next chord's note among them.</summary>
    public static int Feature(LullyFigureNote[] figure, int nextMove)
    {
        int steps = 0, same = 0, leaps = 0;
        for (int i = 0; i < figure.Length; i++)
        {
            int move = i + 1 < figure.Length ? figure[i + 1].Offset - figure[i].Offset : nextMove - figure[i].Offset;
            if (nextMove == 99 && i + 1 == figure.Length) break;
            if (move == 0) same++; else if (Math.Abs(move) == 1) steps++; else leaps++;
        }
        return LullyWeights.Feature(38, Math.Min(steps, 7), Math.Min(same, 3), Math.Min(leaps, 3));
    }

    /// <summary>How much likelier a figure becomes when the same place one, two or four measures before had it.</summary>
    public double LikeBefore { get; init; } = 0.8;

    /// <param name="line">The strain: its chords and the step of the bass under each.</param>
    /// <param name="dessus">The upper voice.</param>
    /// <param name="ends">True for the last strain of a dance, whose bass ends on the note of its last chord; in the others it may lead back.</param>
    public List<LullyNote> Write(LullyStrainLine line, IReadOnlyList<LullyNote> dessus, bool ends)
    {
        var chosen = new string[line.Chords.Count];
        var notes = new List<LullyNote>();
        for (int c = 0; c < line.Chords.Count; c++)
        {
            var span = line.Chords[c];
            int root = line.BassStep[c], move = c + 1 < line.Chords.Count ? line.BassStep[c + 1] - root : 99;
            var candidates = new List<(string Name, double Score)>();
            Collect(LullyBassFigure.Place(span.Length, move), 1);
            if (candidates.Count < 4) for (int other = -7; other <= 7; other++) if (Math.Abs(other - move) == 1 || move == 99) Collect(LullyBassFigure.Place(span.Length, other), 0.05);
            if (candidates.Count == 0) candidates.Add((LullyBassFigure.Write(new[] { new LullyFigureNote(0, span.Length, 0, false) }), 0));
            var scores = new double[candidates.Count];
            for (int i = 0; i < scores.Length; i++)
            {
                scores[i] = candidates[i].Score - Faults(candidates[i].Name) + _weights.Values[Feature(LullyBassFigure.Parse(candidates[i].Name), move)];
                foreach (int back in new[] { 1, 2, 4 })
                {
                    long at = span.On - (back * line.Meter.Measure);
                    int there = line.ChordAt(at);
                    if (there < c && at >= line.Chords[0].On && line.Chords[there].On == at && chosen[there] == candidates[i].Name) scores[i] += LikeBefore;
                }
            }
            chosen[c] = candidates[LullyDraw.ByScore(scores, _random, out _)].Name;
            foreach (var note in LullyBassFigure.Parse(chosen[c]))
            {
                int step = root + note.Offset;
                if (note.FromBefore && notes.Count > 0 && notes[^1].Pitch!.Value.Step == step && notes[^1].Off == span.On) { notes[^1].Length += note.Length; continue; }
                notes.Add(new LullyNote { On = span.On + note.On, Length = note.Length, Pitch = Spelled(c, step) });
            }

            void Collect(string place, double share)
            {
                if (!_dance.BassFigures.TryGetValue(place, out var table)) return;
                foreach (var (name, count) in table)
                {
                    var figure = LullyBassFigure.Parse(name);
                    if (figure[0].FromBefore && (notes.Count == 0 || notes[^1].Off != span.On || notes[^1].Pitch!.Value != Spelled(c, root))) continue;
                    if (ends && c + 1 == line.Chords.Count && figure[^1].Offset % 7 != 0) continue;
                    if (candidates.Any(x => x.Name == name)) continue;
                    candidates.Add((name, Math.Log(count * share)));
                }
            }

            double Faults(string name)
            {
                double faults = 0;
                var figure = LullyBassFigure.Parse(name);
                LullyPitch? last = notes.Count > 0 ? notes[^1].Pitch : null;
                for (int i = 0; i <= figure.Length; i++)
                {
                    if (i == figure.Length && move == 99) break;
                    var pitch = i == figure.Length ? Spelled(c + 1, line.BassStep[c + 1])
                        : LullyOuterVoiceWriter.Spell(root + figure[i].Offset, span.Chord, span.Key, i > 0 ? root + figure[i - 1].Offset : last?.Step, i + 1 < figure.Length ? root + figure[i + 1].Offset : move == 99 ? null : root + move);
                    if (last is LullyPitch from) faults += LullyMelodicMoves.Fault(from, pitch, LullyMelodicMoves.SemitoneInBasse);
                    last = pitch;
                }
                foreach (var note in figure)
                {
                    int step = root + note.Offset;
                    if (step is < LullyOuterVoiceChoices.LowestBass or > LullyOuterVoiceChoices.HighestBass) faults += 12;
                    long at = span.On + note.On;
                    // no note where the dessus and the basse's own notes before leave the beat free, but as Lully has it (ruling D608 ninth amendment)
                    if (_dance.Together.Counts && !note.FromBefore)
                    {
                        long beat = LullyBeatRhythms.BeatOf(at);
                        int own = LullyBeatRhythms.Struck(notes, beat), now = LullyBeatRhythms.At(at, beat);
                        foreach (var earlier in figure) if (earlier.On < note.On && !earlier.FromBefore) own |= LullyBeatRhythms.At(span.On + earlier.On, beat);
                        faults += _dance.OfTheBasse.HasNot(own | now) ? LullyBeatRhythms.Nowhere : _dance.Together.Cost(LullyBeatRhythms.Struck(dessus, beat) | own, now);
                    }
                    // against the dessus: a figure note must not run in octaves or fifths with it, nor clash on a beat
                    int above = Sounding(dessus, at), aboveBefore = Sounding(dessus, at - 1);
                    int below = notes.Count > 0 && note.On == 0 ? notes[^1].Pitch!.Value.Step : note.On > 0 ? root + LullyBassFigure.Parse(name).Last(n => n.On < note.On).Offset : -1;
                    if (above < 0 || aboveBefore < 0 || below < 0) continue;
                    int motion = LullyOuterVoiceChoices.Motion(below, dessus[aboveBefore].Pitch!.Value.Step, step, dessus[above].Pitch!.Value.Step);
                    if (motion is 1 or 2) faults += 2.5;
                    if (note.Offset != 0 && at % line.Meter.Unit == 0)
                    {
                        int apart = (((dessus[above].Pitch!.Value.Step - step) % 7) + 7) % 7;
                        if (apart is 1 or 6) faults += 0.8;
                    }
                    // nor pass through the tonic under a leading tone that is held
                    if (note.Offset != 0 && dessus[above].On < at && dessus[above].Pitch!.Value.Fifths - Spelled(c, step).Fifths == 5) faults += 0.9;
                }
                return faults;
            }
        }
        // leading-note inflections need the neighbours, so the alterations are given last
        LullyOuterVoiceWriter.SpellPart(line, notes);
        return notes;

        LullyPitch Spelled(int c, int step) => LullyOuterVoiceWriter.Spell(step, line.Chords[c].Chord, line.Chords[c].Key, null, null);
    }

    private static int Sounding(IReadOnlyList<LullyNote> notes, long at)
    {
        int low = 0, high = notes.Count - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            if (notes[middle].Off <= at) low = middle + 1; else if (notes[middle].On > at) high = middle - 1; else return middle;
        }
        return -1;
    }
}
