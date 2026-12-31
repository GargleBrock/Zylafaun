namespace Zylafaun.Services.Generators.Lully;

/// <summary>
/// Sevenths over the bass (ruling D608 seventh amendment). In Lully's scores a seventh over the bass is mostly there before, in the same
/// part, and goes on a step down; the features here say how often, by the kind of seventh and by the part that has it, and the writer's
/// choices are weighed with them. Three rules besides are kept whatever the weights say: see <see cref="DessusStrikesAgainst"/>.
/// </summary>
public static class LullySevenths
{
    /// <summary>The families of features: a seventh that a part has, the way on from it, the dessus on the bass note over a major seventh, and the
    /// fifth that sounds or is left out in a seventh chord.</summary>
    public const int Had = 24, Left = 25, UnderTheBassNote = 26, Fifth = 27;

    /// <summary>The kinds told apart, in the order of their numbers: a major seventh, a minor one over a major third, a minor one over a minor
    /// third, and any other.</summary>
    public const int Kinds = 4;

    /// <summary>How a part comes to a seventh: it did not have the note before, it had it, the strain begins there, or neither the note nor the
    /// bass is new (for the dessus also: the note begins between the beats).</summary>
    public const int New = 0, ThereBefore = 1, AtTheBeginning = 2, GoesOn = 3;

    private static int LetterOf(int step) => ((step % 7) + 7) % 7;

    /// <summary>A step on the line of fifths: as the chord has it, or as the key has it where it stands outside the chord.</summary>
    public static int FifthsOf(int step, LullyChord chord, LullyKey key)
    {
        int letter = LetterOf(step), member = chord.MemberOnLetter(letter);
        return member != 4 ? chord.NoteFifths(member) : key.ScaleFifths(letter, rising: false);
    }

    /// <summary>The kind of seventh a note makes over a bass note in a chord, both on the line of fifths; -1 where it makes none.</summary>
    public static int KindOf(int note, int bass, LullyChord chord)
    {
        int low = LullyPitch.LetterOfFifths(bass);
        if (LetterOf(LullyPitch.LetterOfFifths(note) - low) != 6) return -1;
        if (note - bass == 5) return 0;
        if (note - bass != -2) return 3;
        int third = chord.MemberOnLetter((low + 2) % 7);
        return third == 4 ? 3 : (chord.NoteFifths(third) - bass) switch { 4 => 1, -3 => 2, _ => 3 };
    }

    /// <summary>The kind of seventh a step makes over a bass step in a chord; -1 where it makes none.</summary>
    public static int KindOf(int step, int bassStep, LullyChord chord, LullyKey key) =>
        LetterOf(step - bassStep) != 6 ? -1 : KindOf(FifthsOf(step, chord, key), FifthsOf(bassStep, chord, key), chord);

    /// <summary>The kind of the seventh that stands over the bass in a chord by itself; -1 where none does.</summary>
    public static int KindIn(LullyChord chord) => chord.Size == 4 && chord.Position == 0 ? KindOf(chord.NoteFifths(3), chord.Root, chord) : -1;

    /// <summary>True where a chord has the note that is the seventh over the bass in the next one, so that a part can keep it.</summary>
    public static bool Prepares(LullyChord before, LullyChord chord)
    {
        int seventh = chord.NoteFifths(3);
        foreach (int above in before.Above) if (before.Root + above == seventh) return true;
        return false;
    }

    /// <summary>True where the dessus comes to a note and strikes it against one an inner part keeps, in a way Lully never does. In the scores the
    /// dessus comes 14,399 times to a new note. A semitone above a kept note and next to it, it comes 64 times: always by step, and never to the
    /// note the basse has. With an octave or more between the two it never comes on a beat to the basse's note a semitone above a kept
    /// one. And it never comes on a beat to the note next below a kept one.</summary>
    /// <param name="dessus">The new note of the dessus.</param>
    /// <param name="kept">The note the inner part keeps.</param>
    /// <param name="byStep">The dessus comes by step from its note right before.</param>
    /// <param name="onTheBassNote">The basse has the dessus's note, in any octave.</param>
    /// <param name="onABeat">The dessus's note begins on a beat.</param>
    public static bool DessusStrikesAgainst(LullyPitch dessus, LullyPitch kept, bool byStep, bool onTheBassNote, bool onABeat)
    {
        int steps = dessus.Step - kept.Step;
        if (steps == -1) return onABeat;
        if (steps < 1 || steps % 7 != 1 || (dessus.Midi - kept.Midi) % 12 != 1) return false;
        return steps == 1 ? onTheBassNote || !byStep : onTheBassNote && onABeat;
    }
}
