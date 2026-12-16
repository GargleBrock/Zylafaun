using System;
using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// One count of the antiphons' units of a kind (D462 fourth amendment): units of this kind and
/// note count made of these text words, each given as its syllable count. A unit is what the
/// studio calls a word: one text word, except the opening (the text words up to the first touch
/// of the reciting tone, D294 second amendment) and a recitation (a run of recited text words),
/// which hold several.
/// </summary>
public sealed record UnitLayoutRow(string Kind, int Notes, ImmutableArray<int> WordSyllables, double Count);

/// <summary>
/// One count of the antiphons' text words of three syllables or more whose accent is known: in a
/// unit of this kind, words of this many syllables accented on the syllable
/// <see cref="AccentFromEnd"/> counted from the word's end (1 the last, 2 the second-to-last, 3
/// the third-to-last).
/// </summary>
public sealed record WordAccentRow(string Kind, int Syllables, int AccentFromEnd, double Count);

/// <summary>
/// One count of a step inside the antiphons' words, from one note to the next (D462 third and
/// fourth amendments). The note left: what it begins (<see cref="NeumeContext.BeginsSyllable"/>,
/// <see cref="NeumeContext.BeginsNeume"/> inside a syllable, or <see cref="NeumeContext.BeginsNothing"/>
/// inside a neume), the move into it as a line of the move-after-move table, the directions of the
/// moves inside its neume so far (u up, d down, r repeated; "~" before the last three when there
/// were more; empty when the note begins its neume), and its syllable's place from the accented
/// syllable (−2 two or more before it, 0 the accented one, 2 two or more after it; null where the
/// accent is not known), and whether that syllable is the word's last. The step: the move to the next
/// note, at most a fifth either way, and what the next note begins — or, for a word's last note,
/// that the word ends there (<see cref="NeumeContext.EndsWord"/>, the move 0).
/// </summary>
public sealed record NoteStepRow(int Begins, int Line, string Neume, int? AccentPlace, bool LastSyllable, int Move, int NextBegins, double Count);

/// <summary>
/// One count of how a closing word's last notes (three, or all of a shorter word's) lie on its
/// syllables (D462 fourth amendment): their degrees from the word's last note, what each begins,
/// the word's syllables (3: three or more) and its accented syllable from the end (null where not
/// known). Counted in the antiphons' cadence words, all modes together.
/// </summary>
public sealed record FigureLayoutRow(ImmutableArray<int> Shape, ImmutableArray<int> Begins, int Syllables, int? AccentFromEnd, double Count);

/// <summary>
/// THE SYLLABLE TABLES of the word library (version 14 on; D462 third and fourth amendments):
/// counted in the antiphons of the Cantus Database folder, psalm-tone ending removed, each
/// antiphon's manuscript text divided by the rules of Latin syllables and laid on the melody's
/// syllables (<see cref="WordMeasurement.LatinSyllables"/>), its accents by rule or from the
/// accents the Solesmes books print (<see cref="Corpus.GregoBaseAccentList"/>).
/// </summary>
public sealed record WordSyllableTables
{
    public required ImmutableArray<UnitLayoutRow> UnitLayouts { get; init; }
    public required ImmutableArray<WordAccentRow> WordAccents { get; init; }
    public required ImmutableArray<NoteStepRow> NoteSteps { get; init; }
    public required ImmutableArray<FigureLayoutRow> FigureLayouts { get; init; }

    /// <summary>The antiphons and words counted, the words whose text lay on their syllables, and
    /// how their accents were known.</summary>
    public required int Antiphons { get; init; }
    public required int Words { get; init; }
    public required int WordsLaidOnTheirText { get; init; }
    public required int AccentsBySpelling { get; init; }
    public required int AccentsFromTheBooks { get; init; }
}

/// <summary>
/// The CONTEXT a note is drawn from in a word made with its syllables (D462 fourth amendment):
/// what the note before begins, the move into it (a line of the move-after-move table), and the
/// moves inside its neume so far — so a neume's every note is drawn knowing the whole of the
/// neume before it, which is drawing the neume whole. Each context is one node; the measurement
/// and the fill share this numbering.
/// </summary>
public static class NeumeContext
{
    public const int BeginsSyllable = 0;
    public const int BeginsNeume = 1;
    public const int BeginsNothing = 2;

    /// <summary>In a counted step, in place of what the next note begins: there is no next note,
    /// the word ends.</summary>
    public const int EndsWord = 3;

    /// <summary>In a fixed ending's given beginnings only (a user's cell that says its syllables,
    /// D462 fifth amendment): the note does not begin a syllable; whether it begins a neume inside
    /// its syllable or continues one is drawn with the fill.</summary>
    public const int InsideSyllable = 4;

    /// <summary>The neume prefixes: 0 none; 1–3 one move; 4–12 two; 13–39 three; 40–66 more
    /// than three, the last three kept.</summary>
    public const int Prefixes = 67;

    public static int DirectionOf(int move) => move > 0 ? 0 : move < 0 ? 1 : 2;

    private static readonly char[] DirectionLetters = ['u', 'd', 'r'];

    public static int LengthOf(int prefix) => prefix == 0 ? 0 : prefix <= 3 ? 1 : prefix <= 12 ? 2 : prefix <= 39 ? 3 : 4;

    private static int DigitsOf(int prefix) => prefix switch
    {
        0 => 0,
        <= 3 => prefix - 1,
        <= 12 => prefix - 4,
        <= 39 => prefix - 13,
        _ => prefix - 40,
    };

    /// <summary>The prefix after one more move of <paramref name="direction"/>.</summary>
    public static int Append(int prefix, int direction)
    {
        int len = LengthOf(prefix), digits = DigitsOf(prefix);
        return len switch
        {
            0 => 1 + direction,
            1 => 4 + digits * 3 + direction,
            2 => 13 + digits * 3 + direction,
            _ => 40 + (digits % 9) * 3 + direction,
        };
    }

    /// <summary>The direction of the last move of a prefix (none for 0).</summary>
    public static int LastDirection(int prefix) => DigitsOf(prefix) % 3;

    /// <summary>The prefix's last two moves, as a two-move prefix; a one-move prefix as itself.</summary>
    public static int LastTwo(int prefix) => LengthOf(prefix) <= 2 ? prefix : 4 + DigitsOf(prefix) % 9;

    public static string Name(int prefix)
    {
        int len = LengthOf(prefix), digits = DigitsOf(prefix);
        int shown = Math.Min(len, 3);
        var c = new char[shown];
        for (int i = shown - 1; i >= 0; i--) { c[i] = DirectionLetters[digits % 3]; digits /= 3; }
        return (len == 4 ? "~" : "") + new string(c);
    }

    public static int Parse(string name)
    {
        int p = 0;
        foreach (char ch in name.TrimStart('~')) p = Append(p, Array.IndexOf(DirectionLetters, ch));
        if (name.StartsWith('~') && LengthOf(p) == 3) p = 40 + DigitsOf(p);
        return p;
    }

    /// <summary>Whether a note can stand in this context: a note beginning a syllable or neume has
    /// no prefix, a note inside a neume has one, whose last move agrees with the line (repeated
    /// on line 1, up on 2 and 4, down on 3 and 5); line 0 (no move: the word's first note) only
    /// for the note beginning the word.</summary>
    public static bool IsNode(int begins, int line, int prefix)
    {
        if (begins != BeginsNothing) return prefix == 0 && (line > 0 || begins == BeginsSyllable);
        if (prefix == 0 || line == 0) return false;
        int dir = LastDirection(prefix);
        return line switch { 1 => dir == 2, 2 or 4 => dir == 0, _ => dir == 1 };
    }

    /// <summary>The node index of a context, every context numbered (begins × line × prefix).</summary>
    public static int Index(int begins, int line, int prefix) => (begins * 6 + line) * Prefixes + prefix;

    public const int Count = 3 * 6 * Prefixes;
}
