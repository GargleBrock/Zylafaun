using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C204, sixteenth amendment (2026-12-27): THE FULL STOPS OF GESUALDO'S STYLE ARE SHORTER, at his "yes,
// build those three changes for Gesualdo's style". He had heard that a piece "sounds much more
// musical if I slow it down to a tempo of 90 or so beats per minute. But in that case, the cadences
// and places with the breves should be whacked back to semibreves."
//
// A full stop (ruling C182) is composed as Palestrina's Kyries have it: every voice holds one chord a
// breve, then all rest a measure. Measured in the 44 madrigals of Gesualdo's Books V and VI, at the
// 229 silences of every voice: the chord before the silence is a minim in 76 of 100, a semibreve in 10, a breve
// never; the silence is a minim in 56, a crotchet in 40. The music begins again inside a measure in 97
// of 100, on the third crotchet in 54.
//
// The search composes the full stop as before. When the piece is finished, the chord is given the
// length drawn from one table of weights, and the silent measure the length drawn from another; all
// that follows comes earlier by the difference. As shipped: a semibreve, his word, and a minim. After a
// semibreve and a minim the next section begins on the third crotchet of a measure.
//
// A chord that changes while it is held (the chromatic turn: two triads, a measure each) is
// shortened in proportion and is never shorter than a semibreve, so that each triad is a minim.
// A voice that enters less than a minim late keeps its distance from the others.
//
// The last chord of the piece, a breve as composed where the piece goes on after its last cadence, becomes a
// semibreve too. After an odd number of such full stops the piece would end inside a measure; its last
// chord is then held to the end of the measure, for six crotchets in place of four. Gesualdo's pieces end with a whole
// measure in 86 of 100, and their last chord lasts five crotchets on average.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>A full stop of the piece as composed: the section it closes, where its chord, its silent measure and the
/// next section begin.</summary>
public readonly record struct FullStop(int Section, long Chord, long Silence, long Next);

/// <summary>Chooses how long the held chord and the rest of every full stop last.</summary>
public static class FullStopLengths
{
    /// <summary>The lengths the held chord can have.</summary>
    public static IReadOnlyList<string> ChordNames { get; } = new[] { "A minim", "A semibreve", "A breve" };

    /// <summary>The lengths the rest after it can have.</summary>
    public static IReadOnlyList<string> RestNames { get; } = new[] { "A minim", "A semibreve" };

    /// <summary>The full stop as composed: a breve, then a semibreve of rest.</summary>
    public static IReadOnlyDictionary<string, double> ChordAsComposed { get; } = Chord(0, 0, 1);
    public static IReadOnlyDictionary<string, double> RestAsComposed { get; } = Rest(0, 1);

    public static IReadOnlyDictionary<string, double> Chord(double minim, double semibreve, double breve) => Table(ChordNames, minim, semibreve, breve);
    public static IReadOnlyDictionary<string, double> Rest(double minim, double semibreve) => Table(RestNames, minim, semibreve);

    private static IReadOnlyDictionary<string, double> Table(IReadOnlyList<string> names, params double[] weights)
        => names.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => weights[x.i], StringComparer.Ordinal);

    /// <summary>The full stops among the piece's sections: the last measure of the section is silent in every
    /// voice, and the two before it hold its closing chord. The piece's own end is none. To be found before quick
    /// notes are written: a run can lead into the next section through the silent measure.</summary>
    public static IEnumerable<FullStop> Find(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<(long Start, long End)> sections, long semibreve)
    {
        for (int i = 0; i + 1 < sections.Count; i++)
        {
            long next = sections[i].End, silence = next - semibreve, chord = silence - 2 * semibreve;
            if (chord < sections[i].Start || sections[i + 1].Start < next) continue;
            if (voices.Any(v => v.Any(e => e.StartChronons < next && e.StartChronons + e.LengthChronons > silence))) continue;
            if (!voices.Any(v => v.Any(e => e.StartChronons + e.LengthChronons == silence))) continue;
            yield return new(i, chord, silence, next);
        }
    }

    /// <summary>The parts of the piece that are shortened; none where both tables ask for the full stop as
    /// composed. <paramref name="halved"/>: the sections sung at half the note values, which decide how
    /// long a voice's own rest at the start of the next section sounds.</summary>
    public static List<SoundingPart> Choose(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<FullStop> stops,
        IReadOnlyList<(long Start, long End)> halved, IReadOnlyDictionary<string, double> chordWeights, IReadOnlyDictionary<string, double> restWeights,
        long seed, long semibreve)
    {
        long minim = semibreve / 2, breve = 2 * semibreve;
        var made = new List<SoundingPart>();
        var half = SoundingTime.AtHalf(halved).ToList();
        foreach (var (section, chord, silence, next) in stops)
        {
            if (halved.Any(h => h.Start < next && h.End > chord)) continue;
            long lasts = Drawn(ChordNames, chordWeights, seed, section, 0) switch { 0 => minim, 1 => semibreve, _ => breve };
            if (lasts < breve)
            {
                // Where the voices strike inside the chord: a change of the chord, or a voice that comes late.
                var struck = voices.SelectMany(v => v).Select(e => e.StartChronons - chord).Where(at => at > 0 && at < breve).Distinct().OrderBy(at => at).ToList();
                var changes = struck.Where(at => at >= minim).ToList();
                if (changes.Count > 0) lasts = Math.Max(lasts, semibreve);
                long Proportional(long at) => (long)((Int128)at * lasts / breve);
                long late = struck.Where(at => at < minim).DefaultIfEmpty(0).Last();
                long nextStroke = changes.Count > 0 ? changes[0] : breve;
                bool keptLate = late > 0 && 2 * late <= Proportional(nextStroke);
                if (keptLate) made.Add(new SoundingPart(chord + late, chord + nextStroke, Proportional(nextStroke) - late));
                if (!keptLate) made.Add(new SoundingPart(chord, silence, lasts));
                else if (nextStroke < breve) made.Add(new SoundingPart(chord + nextStroke, silence, lasts - Proportional(nextStroke)));
            }
            if (Drawn(RestNames, restWeights, seed, section, 1) == 0)
            {
                // The rest counts from the chord's end to the first voice that sings again, in the silent measure (a
                // run that leads into the section) or after it (the section's own rest). Of the silent measure
                // no, one or two minims are left out, so that the rest comes nearest to a minim.
                long first = voices.SelectMany(v => v).Where(e => e.StartChronons >= silence).Select(e => e.StartChronons).DefaultIfEmpty(next).Min();
                long silent = Math.Min(first, next) - silence, rests = silent + SoundingTime.Mapped(Math.Max(first, next), half) - SoundingTime.Mapped(next, half);
                long without = new[] { semibreve, minim, 0 }.Where(less => less <= silent && less < rests).DefaultIfEmpty(0).MinBy(less => Math.Abs(rests - less - minim));
                if (without > 0) made.Add(new SoundingPart(silence, silence + silent, silent - without));
            }
        }
        return made;
    }

    /// <summary>The last chord of the piece as it sounds; null where it lasts as composed. A breve becomes a
    /// semibreve, unless <paramref name="chordWeights"/> give a breve; then it is held to the end of its measure.
    /// <paramref name="parts"/>: the parts of the piece that last another time.</summary>
    public static SoundingPart? LastChord(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<SoundingPart> parts,
        IReadOnlyDictionary<string, double> chordWeights, long seed, long semibreve)
    {
        var notes = voices.SelectMany(v => v).ToList();
        if (notes.Count == 0) return null;
        long end = notes.Max(e => e.StartChronons + e.LengthChronons), last = notes.Max(e => e.StartChronons);
        if (parts.Any(p => p.End > last)) return null;
        long begins = SoundingTime.Mapped(last, parts), length = end - last;
        if (length > semibreve && Drawn(ChordNames, chordWeights, seed, -1, 0) != ChordNames.Count - 1) length = semibreve;
        else if (parts.Count == 0) return null;
        long over = (begins + length) % semibreve;
        if (over != 0) length += semibreve - over;
        return length == end - last ? null : new SoundingPart(last, end, length);
    }

    /// <summary>One of the names by its weight, drawn from the seed and the place.</summary>
    private static int Drawn(IReadOnlyList<string> names, IReadOnlyDictionary<string, double> weights, long seed, int section, int which)
    {
        double Of(int i) => Math.Max(0, weights.GetValueOrDefault(names[i]));
        double sum = Enumerable.Range(0, names.Count).Sum(Of);
        if (sum <= 0) return names.Count - 1;
        ulong z = unchecked((ulong)seed + 0x9E3779B97F4A7C15UL * (ulong)(section * 4 + which + 0x20410));
        z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
        z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
        z ^= z >> 31;
        double at = (z >> 11) / (double)(1UL << 53) * sum;
        for (int i = 0; i < names.Count; i++) if (Of(i) > 0 && (at -= Of(i)) < 0) return i;
        return Enumerable.Range(0, names.Count).Last(i => Of(i) > 0);
    }
}
