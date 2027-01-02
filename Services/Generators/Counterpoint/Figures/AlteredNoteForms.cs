namespace Zylafaun.Services.Generators.Counterpoint.Figures;

/// <summary>
/// Which degree an altered note is a form of (ruling C204, thirty-third amendment, 2027-01-01): the black key under A is the A flat of
/// F, A flat, C and the G sharp of E, G sharp, B. Told from the chord the note is struck in, as the score names it
/// (<see cref="Composing.AlteredNoteSpelling"/>, which reads <see cref="InATriad"/> too).
/// </summary>
internal static class AlteredNoteForms
{
    /// <summary>The degree's own form of an altered note: A for A flat, G for G sharp. Everything by pitch class. <paramref name="tones"/>: the
    /// pitch classes sounding as the note is struck, a bit each; <paramref name="rises"/>: the voice goes on a semitone higher;
    /// <paramref name="tonic"/>: the major scale whose tones the mode holds.</summary>
    public static int Unaltered(int altered, int tones, bool rises, int tonic)
    {
        int above = Mod12(altered - tonic);
        bool With(int semitones) => (tones & 1 << Mod12(altered + semitones)) != 0;
        bool flat = InATriad(altered, tones, tonic) is { } named ? named
            : above == 8 && With(-3) && !With(-4) || !(With(-4) && !With(4)) && above is not (1 or 6 or 8) && !rises;
        return Mod12(altered + (flat ? 1 : -1));
    }

    /// <summary>Whether the complete major or minor triad that holds the note makes it a flat (true) or a sharp (false): C, F and G minor, B flat
    /// major and minor, E flat and A flat major have flats where the scale is the white keys, every other triad sharps. Null: it is in no complete triad.</summary>
    public static bool? InATriad(int pitchClass, int tones, int tonic)
    {
        tones |= 1 << pitchClass;
        for (int root = 0; root < 12; root++)
            foreach (int third in new[] { 4, 3 })
            {
                int triad = (1 << root) | (1 << (root + third) % 12) | (1 << (root + 7) % 12);
                if ((tones & triad) == triad && (triad & (1 << pitchClass)) != 0)
                    return third == 4 ? Mod12(root - tonic) is 3 or 8 or 10 : Mod12(root - tonic) is 0 or 5 or 7 or 10;
            }
        return null;
    }

    private static int Mod12(int pitch) => ((pitch % 12) + 12) % 12;
}
