using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Services.Generators.Counterpoint.Form;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C200, first amendment (2026-12-23): THE SUPPLEMENTUM, the extension after the last cadence.
//
// Scholars: "The principal voices S and T … remain lying on their closing tone; the other voices move on a
// little further" (Pfisterer, Studien zur Kompositionstechnik bei Orlando di Lasso, 2008, p. 253, translated;
// pp. 252-262). Every sonority in it holds the final: the triads on the first, the fourth and the sixth degree,
// and the first degree's with its third lowest; at the very end the lowest voice rises a fifth (or falls a
// fourth) from the fourth degree to the final. The word is Burmeister's.
//
// Measured in Lassus's four-voice pieces: 7 of 11 motets, 1 of 6 songs, 1 of 9 Mass movements end so, two or three
// semibreves mostly, a new sonority every semibreve; the last sonority is held about two semibreves and holds the
// third. In the commonest form two voices stand on the final and the fifth's neighbours move: fifth to sixth to
// fifth, third to fourth to third, lowest voice final to fourth to final.
//
// The piece's own last sonority becomes the first of the extension; everything before it stands as composed.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Writes the extension after a finished piece's last cadence.</summary>
public static class Supplementum
{
    /// <summary>The finished lines with the extension, where the piece now ends, which voice keeps the final, and the
    /// degrees the lowest voice takes (for the report).</summary>
    public sealed record Written(IReadOnlyList<List<VoiceEvent>> Voices, long End, int Holder, string Degrees);

    /// <summary>One sonority of a form: the degree its triad stands on (1, 4 or 6), whether its third is lowest, and its
    /// length in minims.</summary>
    private readonly record struct Station(int Degree, bool ThirdLowest, int Minims);

    // The forms, with their weights. [DESIGNER] The shares are read off his nine extensions: four go to the fourth
    // degree and back, three go twice, two take in the sixth degree or the third in the lowest voice.
    private static readonly (double Weight, Station[] Stations)[] Forms =
    {
        (0.40, new[] { new Station(4, false, 2) }),
        (0.20, new[] { new Station(4, false, 2), new Station(1, false, 2), new Station(4, false, 2) }),
        (0.20, new[] { new Station(4, false, 2), new Station(1, false, 1), new Station(1, true, 1), new Station(4, false, 2) }),
        (0.20, new[] { new Station(6, false, 2), new Station(4, false, 2) }),
    };

    /// <summary>The last sonority's length, in minims.</summary>
    private const int LastMinims = 4;

    /// <summary>Whether this seed's piece takes the extension, at the style's share.</summary>
    public static bool DrawnFor(long seed, double share) => share > 0 && (share >= 1 || Stream(seed).NextDouble() < share);

    /// <summary>The piece with its extension; null where none can be written without a fault: fewer than three voices, a
    /// voice silent at the end, no voice above the lowest on the final.</summary>
    /// <param name="ranges">Each voice's range, lowest and highest pitch.</param>
    /// <param name="mode">The mode's pitch classes.</param>
    public static Written? Write(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<(int Lowest, int Highest)> ranges,
        IReadOnlyCollection<int> mode, long semibreve, long seed)
    {
        int n = voices.Count;
        if (n < 3 || ranges.Count != n || voices.Any(v => v.Count == 0)) return null;
        long end = voices.Max(v => v[^1].StartChronons + v[^1].LengthChronons);
        long arrival = voices.Max(v => v[^1].StartChronons);
        if (voices.Any(v => v[^1].StartChronons + v[^1].LengthChronons != end)
            || end - arrival < semibreve / 2 || end % (semibreve / 2) != 0) return null;

        var closing = voices.Select(v => v[^1].Pitch).ToArray();
        int lowest = Array.IndexOf(closing, closing.Min());
        int final = Mod12(closing[lowest]);
        // The voice that keeps the final: the highest that ends on it.
        int holder = -1;
        for (int v = 0; v < n; v++)
            if (v != lowest && Mod12(closing[v]) == final && (holder < 0 || closing[v] > closing[holder])) holder = v;
        if (holder < 0 || closing[holder] == closing[lowest]) return null;

        bool minorThird = mode.Contains(Mod12(final + 3)) && !mode.Contains(Mod12(final + 4));
        bool raisedAtTheArrival = minorThird && closing.Any(p => Mod12(p - final) == 4);
        int thirdWithin = closing.Any(p => Mod12(p - final) == 4) || !minorThird ? 4 : 3;

        // The form drawn first, then the others by weight.
        var stream = Stream(seed);
        stream.NextDouble();
        double mark = stream.NextDouble();
        int drawn = 0;
        while (drawn < Forms.Length - 1 && (mark -= Forms[drawn].Weight) >= 0) drawn++;
        foreach (int f in Enumerable.Range(0, Forms.Length).OrderBy(i => i == drawn ? 0 : 1).ThenByDescending(i => Forms[i].Weight))
        {
            var stations = Forms[f].Stations.ToList();
            // A sharpened third does not go to the sixth degree's triad, which holds the natural one.
            if (raisedAtTheArrival && stations.Any(s => s.Degree == 6)) continue;
            stations.Add(new Station(1, false, LastMinims));
            var chords = stations.Select((s, i) => Triad(s, minorThird, i == stations.Count - 1 ? 4 : thirdWithin)).ToList();
            if (Positions(closing, lowest, holder, final, chords, ranges, mode) is not { } path) continue;
            return Lines(voices, path, stations, lowest, holder, final, end, semibreve / 2);
        }
        return null;
    }

    /// <summary>The triad's tones above the final, and the one its lowest voice takes.</summary>
    private static (int Lowest, int[] Tones, int Third) Triad(Station s, bool minorThird, int third) => s.Degree switch
    {
        // The fourth over the final is always the perfect one, and the sixth between two fifths is the lower one
        // where the final's third is minor (in Dorian Lassus lowers it at 52 of 70 such places).
        4 => (5, new[] { 5, minorThird ? 8 : 9, 0 }, minorThird ? 8 : 9),
        6 => (minorThird ? 8 : 9, new[] { minorThird ? 8 : 9, 0, minorThird ? 3 : 4 }, 0),
        _ => (s.ThirdLowest ? third : 0, new[] { 0, third, 7 }, third),
    };

    /// <summary>The voices' pitches in each sonority, by the least movement the rules allow; null where they allow none.</summary>
    private static List<int[]>? Positions(
        int[] closing, int lowest, int holder, int final, IReadOnlyList<(int Lowest, int[] Tones, int Third)> chords,
        IReadOnlyList<(int Lowest, int Highest)> ranges, IReadOnlyCollection<int> mode)
    {
        int n = closing.Length;
        var order = Enumerable.Range(0, n).OrderBy(v => closing[v]).ThenBy(v => ranges[v].Lowest + ranges[v].Highest).ToArray();
        var states = new List<(int[] At, double Cost, List<int[]> Path)> { (closing, 0, new List<int[]>()) };
        for (int c = 0; c < chords.Count; c++)
        {
            var (low, tones, third) = chords[c];
            bool last = c == chords.Count - 1;
            var next = new Dictionary<string, (int[] At, double Cost, List<int[]> Path)>();
            foreach (var (from, cost, path) in states)
            {
                var choices = new List<int>[n];
                for (int v = 0; v < n; v++)
                {
                    if (v == holder) { choices[v] = new List<int> { closing[holder] }; continue; }
                    choices[v] = new List<int>();
                    int most = v == lowest ? 12 : 7;
                    for (int p = Math.Max(ranges[v].Lowest, from[v] - most); p <= Math.Min(ranges[v].Highest, from[v] + most); p++)
                    {
                        int tone = Mod12(p - final);
                        if (v == lowest ? tone != low : !tones.Contains(tone)) continue;
                        if (MayMove(from[v], p, mode)) choices[v].Add(p);
                    }
                }
                foreach (var to in Combined(choices, order))
                {
                    if (!Sounds(to, order, final, tones, third, mode) || Parallel(from, to, order)) continue;
                    double moved = cost;
                    for (int v = 0; v < n; v++)
                    {
                        int step = Math.Abs(to[v] - from[v]);
                        moved += v == lowest ? step * 0.2 : step + (step > 4 ? 4 : 0);
                    }
                    for (int i = 1; i < n; i++) if (to[order[i]] == to[order[i - 1]]) moved += 3;   // a unison
                    if (!to.Any(p => Mod12(p - final) == third)) moved += 6;          // in three voices: the third where it can be had
                    if (last)
                    {
                        if (to[lowest] - from[lowest] == 7) moved -= 3;          // the rising fifth at the end
                        moved += Math.Abs(to[lowest] - closing[lowest]) * 0.3;   // on the tone it had arrived on
                    }
                    string key = string.Join(",", to);
                    if (!next.TryGetValue(key, out var known) || moved < known.Cost)
                        next[key] = (to, moved, new List<int[]>(path) { to });
                }
            }
            if (next.Count == 0) return null;
            states = next.Values.OrderBy(s => s.Cost).Take(96).ToList();
        }
        return states[0].Path;
    }

    /// <summary>Every choice of one pitch for each voice in which no voice crosses another and the lowest stays lowest.</summary>
    private static IEnumerable<int[]> Combined(IReadOnlyList<List<int>> choices, int[] order)
    {
        var made = new List<int[]> { new int[choices.Count] };
        for (int i = 0; i < order.Length; i++)
        {
            var longer = new List<int[]>();
            foreach (var so in made)
                foreach (int p in choices[order[i]])
                {
                    if (i > 0 && (p < so[order[i - 1]] || (i == 1 && p == so[order[0]]))) continue;
                    var more = (int[])so.Clone();
                    more[order[i]] = p;
                    longer.Add(more);
                }
            made = longer;
        }
        return made;
    }

    /// <summary>The sonority is complete (in three voices it holds two tones of its triad), and no sharpened or lowered tone and no third
    /// in the lowest voice is doubled.</summary>
    private static bool Sounds(int[] at, int[] order, int final, int[] tones, int third, IReadOnlyCollection<int> mode)
    {
        var sung = at.Select(p => Mod12(p - final)).ToArray();
        if (at.Length >= 4 ? !tones.All(t => sung.Contains(t)) : sung.Distinct().Count() < 2) return false;
        foreach (int t in tones)
            if (sung.Count(s => s == t) > 1 && (!mode.Contains(Mod12(final + t)) || (t == third && sung[order[0]] == third)))
                return false;
        return true;
    }

    /// <summary>A step or leap a voice may sing here: no tritone, sixth or seventh, no chromatic semitone, and from or to a
    /// tone outside the mode only as such a tone is led.</summary>
    private static bool MayMove(int from, int to, IReadOnlyCollection<int> mode)
    {
        int step = to - from, size = Math.Abs(step);
        if (step == 0) return true;
        if (size is 6 or 8 or 9 or 10 or 11 || size > 12) return false;
        bool outsideBefore = !mode.Contains(Mod12(from)), outsideAfter = !mode.Contains(Mod12(to));
        if (outsideBefore && outsideAfter) return false;
        if (outsideBefore || outsideAfter)
        {
            int outside = Mod12(outsideBefore ? from : to), other = Mod12(outsideBefore ? to : from);
            bool sharpened = outside is 1 or 6 or 8;
            int natural = sharpened ? outside - 1 : outside + 1;
            if (Mod12(natural) == other) return false;   // the same note, sharpened or lowered
        }
        return true;
    }

    /// <summary>Two voices in parallel fifths, octaves or unisons, or the outer voices leaping one way into one.</summary>
    private static bool Parallel(int[] from, int[] to, int[] order)
    {
        int low = order[0], high = order[^1];
        for (int i = 0; i < order.Length; i++)
            for (int j = i + 1; j < order.Length; j++)
            {
                int a = order[i], b = order[j];
                int moveA = to[a] - from[a], moveB = to[b] - from[b];
                if (moveA == 0 || moveB == 0) continue;
                int now = Mod12(to[b] - to[a]);
                if (now is not (0 or 7)) continue;
                if (now == Mod12(from[b] - from[a])) return true;
                if (a == low && b == high && Math.Sign(moveA) == Math.Sign(moveB) && Math.Abs(moveB) > 2) return true;
            }
        return false;
    }

    /// <summary>The voices' lines with the extension: a voice that keeps its pitch holds it, every other strikes the new one.</summary>
    private static Written Lines(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<int[]> path, IReadOnlyList<Station> stations,
        int lowest, int holder, int final, long end, long minim)
    {
        var made = new List<List<VoiceEvent>>();
        for (int v = 0; v < voices.Count; v++)
        {
            var line = voices[v].ToList();
            long at = end;
            for (int c = 0; c < path.Count; c++)
            {
                long length = stations[c].Minims * minim;
                int pitch = path[c][v];
                if (line[^1].Pitch == pitch) line[^1] = Held(line[^1], line[^1].LengthChronons + length);
                else line.Add(Struck(line[^1], pitch, at, length, Mod12(pitch - final),
                    v == lowest ? -1 : pitch - path[c][lowest]));
                at += length;
            }
            made.Add(line);
        }
        return new Written(made, end + stations.Sum(s => s.Minims) * minim, holder,
            string.Join(" ", new[] { "1" }.Concat(stations.Select(s => s.ThirdLowest ? "3" : s.Degree.ToString()))));
    }

    private static VoiceEvent Held(VoiceEvent e, long length) => e with
    {
        LengthChronons = length,
        Annotation = e.Annotation is not { } record ? null : record with { GeneratedLengthChronons = length },
    };

    private static VoiceEvent Struck(VoiceEvent before, int pitch, long start, long length, int aboveFinal, int aboveLowest)
        => new(start, length, pitch, CounterpointNoteRole.Make(DissonanceRole.None),
            Annotation: before.Annotation is not { } record ? null : record with
            {
                GeneratedPitch = pitch,
                GeneratedStartChronons = start,
                GeneratedLengthChronons = length,
                Binding = NoteBindingKind.FreeDraw,
                ShapeDrawn = 255,
                Charges = Array.Empty<NoteChargeEntry>(),
                Cadence = null,
                AboveFinal = aboveFinal,
                AboveLowestVoice = aboveLowest,
            });

    private static Random Stream(long seed) => new(unchecked((int)(seed ^ (seed >> 32)) * 31 ^ 0x5C20A1));

    private static int Mod12(int pitch) => ((pitch % 12) + 12) % 12;
}
