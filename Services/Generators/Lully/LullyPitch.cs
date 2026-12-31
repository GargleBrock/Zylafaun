namespace Zylafaun.Services.Generators.Lully;

/// <summary>A pitch by its letter and its alteration. Step counts diatonic steps above C0 (middle C is 28).</summary>
public readonly record struct LullyPitch(int Step, int Alteration)
{
    private static readonly int[] SemitonesOfLetter = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly int[] FifthsOfLetter = { 0, 2, 4, -1, 1, 3, 5 };

    /// <summary>0 = C … 6 = B.</summary>
    public int Letter => ((Step % 7) + 7) % 7;
    public int Octave => (Step - Letter) / 7;
    public int Midi => 12 + (Octave * 12) + SemitonesOfLetter[Letter] + Alteration;
    /// <summary>The place on the line of fifths, C = 0, G = 1, F = -1.</summary>
    public int Fifths => FifthsOfLetter[Letter] + (7 * Alteration);

    public static int LetterOfFifths(int fifths) => (((fifths * 4) % 7) + 7) % 7;
    public static int AlterationOfFifths(int fifths) => (fifths - FifthsOfLetter[LetterOfFifths(fifths)]) / 7;
    public static LullyPitch At(int step, int fifths) => new(step, AlterationOfFifths(fifths));

    public override string ToString() =>
        "CDEFGAB"[Letter] + (Alteration switch { 2 => "##", 1 => "#", -1 => "b", -2 => "bb", _ => "" }) + Octave;
}

/// <summary>A key by its tonic on the line of fifths and its mode.</summary>
public readonly record struct LullyKey(int Tonic, bool Minor)
{
    public int TonicLetter => LullyPitch.LetterOfFifths(Tonic);

    /// <summary>The scale note on a letter; in minor the sixth and seventh are raised when the line rises.</summary>
    public int ScaleFifths(int letter, bool rising)
    {
        int degree = (((letter - TonicLetter) % 7) + 7) % 7;
        int above = Minor
            ? degree switch { 0 => 0, 1 => 2, 2 => -3, 3 => -1, 4 => 1, 5 => rising ? 3 : -4, _ => rising ? 5 : -2 }
            : degree switch { 0 => 0, 1 => 2, 2 => 4, 3 => -1, 4 => 1, 5 => 3, _ => 5 };
        return Tonic + above;
    }
}

/// <summary>The kinds of chord the measurements tell apart.</summary>
public enum LullyChordKind { Major, Minor, Diminished, DominantSeventh, MinorSeventh, MajorSeventh, HalfDiminishedSeventh, DiminishedSeventh, Augmented }

/// <summary>A chord by its root on the line of fifths, its kind, and which of its notes is in the bass
/// (0 the root, 1 the third, 2 the fifth, 3 the seventh).</summary>
public readonly record struct LullyChord(int Root, LullyChordKind Kind, int Position)
{
    private static readonly int[][] Notes =
    {
        new[] { 0, 4, 1 }, new[] { 0, -3, 1 }, new[] { 0, -3, -6 }, new[] { 0, 4, 1, -2 }, new[] { 0, -3, 1, -2 },
        new[] { 0, 4, 1, 5 }, new[] { 0, -3, -6, -2 }, new[] { 0, -3, -6, -9 }, new[] { 0, 4, 8 },
    };

    /// <summary>The chord's notes above the root on the line of fifths: root, third, fifth, seventh.</summary>
    public int[] Above => Notes[(int)Kind];
    public int Size => Above.Length;
    public int NoteFifths(int which) => Root + Above[which];
    public int BassFifths => NoteFifths(Math.Min(Position, Size - 1));

    /// <summary>Which note of the chord stands on a letter: 0 root, 1 third, 2 fifth, 3 seventh, 4 none.</summary>
    public int MemberOnLetter(int letter)
    {
        int above = (((letter - LullyPitch.LetterOfFifths(Root)) % 7) + 7) % 7;
        return above switch { 0 => 0, 2 => 1, 4 => 2, 6 when Size == 4 => 3, _ => 4 };
    }

    public LullyChord Transposed(int fifths) => this with { Root = Root + fifths };

    /// <summary>True for the dominant of a key on its root, a triad or a seventh chord: the chord before the end of a piece.</summary>
    public bool IsDominantOnItsRootIn(int tonic) => Root == tonic + 1 && Position == 0 && Kind is (LullyChordKind.Major or LullyChordKind.DominantSeventh);

    /// <summary>How many notes two chords have in common.</summary>
    public int SharedWith(LullyChord other)
    {
        int count = 0;
        foreach (int one in Above) foreach (int two in other.Above) if (Root + one == other.Root + two) count++;
        return count;
    }
}

/// <summary>One note or rest of a part. Times are counted in ticks, 40320 to a whole note.</summary>
public sealed class LullyNote
{
    public const long Whole = 40320;
    public const long Quarter = Whole / 4;

    public long On { get; set; }
    public long Length { get; set; }
    public LullyPitch? Pitch { get; set; }
    public bool Trill { get; set; }
    public long Off => On + Length;
}

/// <summary>A chord that sounds for a time, with the key it stands in.</summary>
public sealed record LullyChordSpan(long On, long Length, LullyChord Chord, LullyKey Key, LullyPitch Bass)
{
    public long Off => On + Length;
}
