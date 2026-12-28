using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

/// <summary>A part of the piece as composed that lasts another time as it sounds: a section sung at half the
/// note values (<see cref="HalvedSections"/>), or the held chord and the rest of a full stop
/// (<see cref="FullStopLengths"/>).</summary>
/// <param name="Start">Where it begins in the piece as composed.</param>
/// <param name="End">Where it ends there.</param>
/// <param name="Length">How long it lasts as it sounds.</param>
public readonly record struct SoundingPart(long Start, long End, long Length);

/// <summary>Maps the times of the piece as composed to the times at which it sounds. The parts are given
/// in order and do not overlap; what lies in none of them lasts as composed.</summary>
public static class SoundingTime
{
    /// <summary>The sections sung at half the note values.</summary>
    public static IEnumerable<SoundingPart> AtHalf(IEnumerable<(long Start, long End)> halved)
        => halved.Select(h => new SoundingPart(h.Start, h.End, (h.End - h.Start) / 2));

    /// <summary>A place of the piece as composed, as it sounds.</summary>
    public static long Mapped(long at, IReadOnlyList<SoundingPart> parts)
    {
        long sounding = at;
        foreach (var part in parts)
        {
            if (at <= part.Start) break;
            long within = Math.Min(at, part.End) - part.Start;
            sounding += (long)((Int128)within * part.Length / (part.End - part.Start)) - within;
        }
        return sounding;
    }

    /// <summary>A line with every note at the place and of the length at which it sounds.</summary>
    public static List<VoiceEvent> Mapped(IReadOnlyList<VoiceEvent> line, IReadOnlyList<SoundingPart> parts)
    {
        var made = new List<VoiceEvent>(line.Count);
        foreach (var e in line)
        {
            long start = Mapped(e.StartChronons, parts), length = Mapped(e.StartChronons + e.LengthChronons, parts) - start;
            made.Add(e with
            {
                StartChronons = start,
                LengthChronons = length,
                Annotation = e.Annotation is not { } record ? null : record with
                {
                    GeneratedStartChronons = start,
                    GeneratedLengthChronons = length,
                },
            });
        }
        return made;
    }
}
