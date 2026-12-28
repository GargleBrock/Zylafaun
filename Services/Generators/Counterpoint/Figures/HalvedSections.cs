using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C204, third amendment (2026-12-24): SECTIONS SUNG AT HALF THE NOTE VALUES, at his
// "implement 3A, 2, 3C" (his number of quick notes; quick notes in several voices at once;
// semiquavers and leaps inside a group of quick notes).
//
// Gesualdo's music changes sharply between slow and quick: in 35 of 100 breves of his
// madrigals three or more notes are struck in a crotchet, and there the voices move in quick
// notes together (a quick note is struck with a quick note of another voice in 68 of 100).
// Quavers written into the composed notes one voice at a time (the second amendment) reach
// neither his number nor that.
//
// So sections of the piece are sung at HALF THE NOTE VALUES (which ones: SectionPaces): every note of the
// section, in every voice, lasts half as long, and the section half as long. A crotchet
// becomes a quaver, a minim a crotchet; the quavers the second amendment wrote there become
// semiquavers. The music is the search's own, note for note: what sounds together still
// sounds together, so the counterpoint is as it was composed.
//
// Of a section the part from its start is halved, an even number of measures and four or
// more as composed (the music after it then keeps its places in the measure). The part ends
// before the notes the voices hold into a place where every voice rests (a full stop stays
// slow), before the first note outside the mode that lasts a semibreve or longer (the
// chromatic turn stays slow: his chromatic notes stand in slow music), and well before the
// piece's close. Where a section has an odd number of measures,
// its last measure, with its cadence, stays at the composed values.
//
// A note that begins before such a section and ends in it, or begins in it and ends after
// it, has the part that lies inside halved; its length is then not one of the plain values
// (a minim and a quaver, for one).
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Finds the part of a section that can be sung at half the note values and maps the piece's times.</summary>
public static class HalvedSections
{
    /// <summary>The part of a section that can be sung at half the note values, from its start; null
    /// where there is none of four measures or more. <paramref name="leftSlowAtTheEnd"/>: nothing is
    /// halved in this many last measures of the piece.</summary>
    public static (long Start, long End)? Halvable(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, (long Start, long End) section,
        IReadOnlyCollection<int> modePitchClasses, long semibreve, long pieceEnd, int leftSlowAtTheEnd)
    {
        long minim = semibreve / 2, breve = 2 * semibreve;
        var (start, end) = section;
        if (end <= start || start % semibreve != 0) return null;
        // Up to the first long note outside the mode, the notes held into the first place where every
        // voice rests, and the slow close of the piece.
        long until = Math.Min(end, pieceEnd - leftSlowAtTheEnd * semibreve);
        foreach (var line in voices)
            foreach (var e in line)
            {
                long from = e.StartChronons, to = from + e.LengthChronons;
                if (to <= start || from >= until) continue;
                bool slow = e.LengthChronons >= semibreve && modePitchClasses.Count > 0
                    && !modePitchClasses.Contains(((e.Pitch % 12) + 12) % 12);
                if (slow) until = Math.Min(until, from);
            }
        // The chord of a full stop has its own lengths (FullStopLengths).
        if (FullStopLengths.Find(voices, new[] { section, (end, end) }, semibreve).Any()) until = Math.Min(until, end - 3 * semibreve);
        if (until > start && FirstRestOfAll(voices, start, until, minim) is { } rest)
        {
            // A full stop: the notes every voice holds into the rest stay at their values.
            until = Math.Min(until, rest);
            foreach (var line in voices)
                foreach (var e in line)
                    if (e.StartChronons + e.LengthChronons == rest && e.LengthChronons >= semibreve)
                        until = Math.Min(until, e.StartChronons);
        }
        // An even number of measures, so that the music after it keeps its places in the
        // measure; four or more as composed.
        long length = (until - start) / breve * breve;
        return length < 2 * breve ? null : (start, start + length);
    }

    /// <summary>A place in the piece after the halving: the time before it, with the parts
    /// that lie in halved sections counted half.</summary>
    public static long Mapped(long at, IReadOnlyList<(long Start, long End)> halved)
        => SoundingTime.Mapped(at, SoundingTime.AtHalf(halved).ToList());

    /// <summary>A line with every note at its mapped place and of its mapped length.</summary>
    public static List<VoiceEvent> Mapped(IReadOnlyList<VoiceEvent> line, IReadOnlyList<(long Start, long End)> halved)
        => SoundingTime.Mapped(line, SoundingTime.AtHalf(halved).ToList());

    /// <summary>The first place in the span where every voice rests for a minim or longer.</summary>
    private static long? FirstRestOfAll(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, long start, long end, long minim)
    {
        var sounding = new List<(long From, long To)>();
        foreach (var line in voices)
            foreach (var e in line)
            {
                long from = Math.Max(start, e.StartChronons), to = Math.Min(end, e.StartChronons + e.LengthChronons);
                if (to > from) sounding.Add((from, to));
            }
        sounding.Sort();
        long covered = start;
        foreach (var (from, to) in sounding)
        {
            if (from - covered >= minim) return covered;
            covered = Math.Max(covered, to);
        }
        return end - covered >= minim ? covered : null;
    }
}
