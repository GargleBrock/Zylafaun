namespace Zylafaun.Services.Generators.Lully;

/// <summary>What a melodic move costs by its size with the signs counted. Lully's parts hardly ever make an augmented
/// move; a diminished fifth or fourth and a chromatic semitone are rare in them, and rarer in the inner parts.</summary>
public static class LullyMelodicMoves
{
    /// <summary>What the chromatic semitone costs in the basse, where Lully has it most, and in the inner parts, where it is rare.</summary>
    public const double SemitoneInBasse = 0.3, SemitoneInside = 1.8;

    /// <summary>0 for the moves of the scale; more for one Lully seldom or never makes.</summary>
    public static double Fault(LullyPitch from, LullyPitch to, double semitone = 0.8)
    {
        int fifths = Math.Abs(to.Fifths - from.Fifths), steps = Math.Abs(to.Step - from.Step);
        if (fifths < 6) return 0;
        return (fifths, steps % 7) switch
        {
            (6, 3) => 4,                                // augmented fourth
            (6, 4) => 1.5,                              // diminished fifth
            (7, 0) => steps == 0 ? semitone : 4,             // chromatic semitone; the same letter an octave away with another sign
            (8, 3) => 0.6,                              // diminished fourth
            (9, 6) => 3,                                // diminished seventh
            _ => 5,                                     // augmented second, augmented fifth, and those beyond
        };
    }

    /// <summary>True when two notes that sound together have the same letter and different signs.</summary>
    public static bool Clash(LullyPitch one, LullyPitch other) => one.Letter == other.Letter && one.Alteration != other.Alteration;
}
