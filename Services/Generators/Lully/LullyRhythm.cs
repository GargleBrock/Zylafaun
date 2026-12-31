using System.Collections.Concurrent;
using System.Globalization;

namespace Zylafaun.Services.Generators.Lully;

/// <summary>One note of a measure's rhythm: where it begins, how long it lasts, whether it rests, whether it goes on
/// from the measure before, and whether it goes on into the next.</summary>
public readonly record struct LullyRhythmNote(long On, long Length, bool Rest, bool FromBefore, bool IntoNext);

/// <summary>
/// The rhythm of one measure, written as text: each note "beginning:length" in 1/96 of a whole note, with "r" for a
/// rest, "~" before a note held over from the measure before, "+" after one held into the next. The measure begins with the upbeat of the
/// dance, so the text of a gavotte's measure runs from one half measure to the next.
/// </summary>
public static class LullyRhythm
{
    public const long Grain = LullyNote.Whole / 96;
    private static readonly ConcurrentDictionary<string, LullyRhythmNote[]> Known = new();

    public static LullyRhythmNote[] Parse(string text) => Known.GetOrAdd(text, static t =>
    {
        if (t.Length == 0) return Array.Empty<LullyRhythmNote>();
        return t.Split(' ').Select(part =>
        {
            bool before = part[0] == '~', into = part[^1] == '+', rest = part.Contains('r');
            var numbers = part.Trim('~', '+').Replace("r", "").Split(':');
            return new LullyRhythmNote(long.Parse(numbers[0], CultureInfo.InvariantCulture) * Grain, long.Parse(numbers[1], CultureInfo.InvariantCulture) * Grain, rest, before, into);
        }).ToArray();
    });

    public static string Write(IEnumerable<LullyRhythmNote> notes) => string.Join(' ', notes.Select(n =>
        (n.FromBefore ? "~" : "") + (n.On / Grain).ToString(CultureInfo.InvariantCulture) + ":" + (n.Rest ? "r" : "") + (n.Length / Grain).ToString(CultureInfo.InvariantCulture) + (n.IntoNext ? "+" : "")));
}

/// <summary>One note of the bass while a chord lasts: where it begins, its length, and its distance in steps from the chord's bass note.</summary>
public readonly record struct LullyFigureNote(long On, long Length, int Offset, bool FromBefore);

/// <summary>What the bass does while a chord lasts, written "beginning:length:steps", "~" before a first note held over from the chord before.</summary>
public static class LullyBassFigure
{
    private static readonly ConcurrentDictionary<string, LullyFigureNote[]> Known = new();
    public static LullyFigureNote[] Parse(string text) => Known.GetOrAdd(text, static t => t.Split(' ').Select(part =>
    {
        var numbers = part.TrimStart('~').Split(':');
        return new LullyFigureNote(long.Parse(numbers[0], CultureInfo.InvariantCulture) * LullyRhythm.Grain, long.Parse(numbers[1], CultureInfo.InvariantCulture) * LullyRhythm.Grain, int.Parse(numbers[2], CultureInfo.InvariantCulture), part[0] == '~');
    }).ToArray());
    public static string Write(IEnumerable<LullyFigureNote> notes) => string.Join(' ', notes.Select(n => FormattableString.Invariant($"{(n.FromBefore ? "~" : "")}{n.On / LullyRhythm.Grain}:{n.Length / LullyRhythm.Grain}:{n.Offset}")));
    public static string Place(long length, int nextMove) => FormattableString.Invariant($"{length / LullyRhythm.Grain}>{(nextMove == 99 ? 99 : Math.Clamp(nextMove, -7, 7))}");
}
