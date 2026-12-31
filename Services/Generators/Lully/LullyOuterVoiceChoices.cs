namespace Zylafaun.Services.Generators.Lully;

/// <summary>What is known when the next note of the dessus is chosen.</summary>
public struct LullyMelodyContext
{
    /// <summary>The note before, as diatonic steps above C0; -1 when there is none.</summary>
    public int Previous;
    /// <summary>The note before in the bass at the time of the dessus's note before, and the bass note now; -1 when there is none.</summary>
    public int BassBefore, BassNow;
    public int PreviousMove;        // bucket, 9 = none
    public int PreviousLength;      // length class
    public int PreviousMember;      // which note of its chord the note before was, 4 = none of them
    public int Strength, Length;
    public LullyChord Chord;
    public LullyChord NextChord;
    public bool ChordChangesNext;   // the chord has changed when the following note begins
    public bool SameChord;          // the note before stood in the same chord
    public LullyKey Key;
    public bool Close, BeforeClose; // the note that closes the phrase, and the one before it
    public int CloseKind;           // 0 on the tonic, 1 on the dominant, 2 other
    public int MeasuresToClose;     // 0 to 3 and more
    public int Highest;             // the highest note of the phrase so far, -1 = none
    // the same place one, two, four and eight measures before: the move made there and the note reached, 99 = no like place
    public int MoveBack1, MoveBack2, MoveBack4, MoveBack8;
    public int NoteBack1, NoteBack2, NoteBack4, NoteBack8;
    /// <summary>The line the note stands in, and the chords that begin under the note while it sounds: the first of them and how many.</summary>
    public LullyStrainLine Line;
    public int FirstArriving, Arriving;
    /// <summary>What the note before was in the last chord that began under it, as <see cref="LullyOuterVoiceChoices.HeldAs"/> says; -1 = none began.</summary>
    public int PreviousHeldAs;
    /// <summary>The kind of seventh the note before made over the bass when it ended, -1 = none, and whether it only passed between two beats.</summary>
    public int PreviousSeventh;
    public bool PreviousPassed;
}

/// <summary>What is known when the bass note of the next chord is given its octave.</summary>
public struct LullyBassContext
{
    public int Previous, PreviousMove;
    public bool Close, BeforeClose;
    public int CloseKind;
    public int MoveBack1, MoveBack2, MoveBack4, MoveBack8;
    public int NoteBack4;
    public int Strength;
}

/// <summary>The features of the choices the two outer voices make.</summary>
public static class LullyOuterVoiceChoices
{
    public const int LowestDessus = 29, HighestDessus = 42;    // D4 to C6
    public const int LowestBass = 13, HighestBass = 31;        // B-flat 1 to F4
    public const int NoLikePlace = 99;
    public const int MostFeatures = 42;

    /// <summary>0 down a sixth or more, 1 down a fourth or fifth, 2 down a third, 3 down a step, 4 the same,
    /// 5 up a step, 6 up a third, 7 up a fourth or fifth, 8 up a sixth or more.</summary>
    public static int MoveBucket(int move) => move switch
    {
        <= -5 => 0, -4 or -3 => 1, -2 => 2, -1 => 3, 0 => 4, 1 => 5, 2 => 6, 3 or 4 => 7, _ => 8,
    };

    private static int Exact(int move) => Math.Clamp(move, -7, 8) + 7;
    private static int LetterOf(int step) => ((step % 7) + 7) % 7;

    /// <summary>How two voices go from one pair of notes to the next: 1 parallel octaves or unisons, 2 parallel fifths,
    /// 3 an octave reached by like motion, 4 a fifth reached by like motion, 5 contrary motion, 6 one voice stays,
    /// 7 other like motion, 0 both stay or unknown.</summary>
    public static int Motion(int lowBefore, int highBefore, int lowNow, int highNow)
    {
        if (lowBefore < 0 || highBefore < 0 || lowNow < 0) return 0;
        int low = Math.Sign(lowNow - lowBefore), high = Math.Sign(highNow - highBefore);
        if (low == 0 && high == 0) return 0;
        if (low == 0 || high == 0) return 6;
        if (low != high) return 5;
        int now = LetterOf(highNow - lowNow), before = LetterOf(highBefore - lowBefore);
        if (now == 0) return before == 0 ? 1 : 3;
        if (now == 4) return before == 4 ? 2 : 4;
        return 7;
    }

    private const int MostArriving = 3;

    /// <summary>What a note held into a chord is there: 0 its root, 1 its third, 2 its fifth, 3 its seventh, 4 outside it,
    /// 5 the leading tone under the chord's root.</summary>
    public static int HeldAs(int fifths, LullyChord chord)
    {
        if (fifths - chord.Root == 5) return 5;
        int member = chord.MemberOnLetter(LullyPitch.LetterOfFifths(fifths));
        return member != 4 && chord.NoteFifths(member) == fifths ? member : 4;
    }

    public static void Melody(in LullyMelodyContext c, int step, ref LullyFeatureList f)
    {
        int letter = LetterOf(step);
        int member = c.Chord.MemberOnLetter(letter);
        int degree = LetterOf(letter - c.Key.TonicLetter);
        int mode = c.Key.Minor ? 1 : 0;
        bool foreign = member == 4;
        int height = Math.Clamp(step - 27, 0, 15);
        f.Add(7, height);
        f.Add(2, member, c.Strength, c.Length >= 2 ? 1 : 0);
        f.Add(5, degree, mode, c.Strength <= 1 ? 0 : 1);
        if (c.BassNow >= 0) f.Add(8, LetterOf(step - c.BassNow), c.Strength);
        if (c.Close) f.Add(10, member, c.CloseKind);
        int own = foreign ? c.Key.ScaleFifths(letter, rising: false) : c.Chord.NoteFifths(member);
        if (LullySevenths.KindOf(own, c.Chord.BassFifths, c.Chord) is >= 0 and int seventh)
            f.Add(LullySevenths.Had, seventh, c.Previous < 0 ? LullySevenths.AtTheBeginning : c.Strength == 3 || (c.SameChord && c.Previous == step) ? LullySevenths.GoesOn : c.Previous == step ? LullySevenths.ThereBefore : LullySevenths.New, 0);
        if (c.Previous < 0)
        {
            f.Add(17, member, mode);
            return;
        }
        int move = step - c.Previous, bucket = MoveBucket(move);
        f.Add(0, Exact(move), c.PreviousLength);
        f.Add(1, c.PreviousMove, bucket, c.PreviousLength == 0 ? 0 : 1);
        f.Add(6, degree, bucket, mode);
        f.Add(21, Math.Clamp((step - 29) / 3, 0, 5), bucket);
        f.Add(15, c.MeasuresToClose, bucket);
        f.Add(20, member, c.PreviousMember, c.SameChord ? 1 : 0);
        if (foreign)
        {
            f.Add(3, bucket, c.Strength);
            bool early = c.ChordChangesNext && c.NextChord.MemberOnLetter(letter) != 4;
            f.Add(16, early ? 1 : 0, c.Length, bucket);
        }
        if (c.PreviousMember == 4) f.Add(4, c.PreviousMove, bucket, foreign ? 1 : 0);
        f.Add(9, Motion(c.BassBefore, c.Previous, c.BassNow, step), c.Strength <= 1 ? 0 : 1);
        if (c.Close) f.Add(11, bucket, c.CloseKind);
        if (c.BeforeClose) f.Add(12, degree, c.CloseKind);
        // what the note becomes in each chord that begins under it, and where a note held so goes on to
        for (int k = 0; k < c.Arriving && k < MostArriving; k++)
        {
            var arriving = c.Line.Chords[c.FirstArriving + k];
            f.Add(22, HeldAs(own, arriving.Chord), c.Line.Meter.Strength(arriving.On) <= 1 ? 0 : 1);
            if (LullySevenths.KindOf(own, arriving.Chord.BassFifths, arriving.Chord) is >= 0 and int kept) f.Add(LullySevenths.Had, kept, LullySevenths.ThereBefore, 0);
        }
        if (c.PreviousSeventh >= 0) f.Add(LullySevenths.Left, c.PreviousSeventh, bucket, c.PreviousPassed ? 2 : 0);
        if (c.PreviousHeldAs >= 0) f.Add(23, c.PreviousHeldAs, bucket);
        if (c.Highest >= 0) f.Add(18, step > c.Highest ? 2 : step == c.Highest ? 1 : 0, c.MeasuresToClose);
        Like(ref f, 0, c.MoveBack1, c.NoteBack1, move, step);
        Like(ref f, 1, c.MoveBack2, c.NoteBack2, move, step);
        Like(ref f, 2, c.MoveBack4, c.NoteBack4, move, step);
        Like(ref f, 3, c.MoveBack8, c.NoteBack8, move, step);
    }

    private static void Like(ref LullyFeatureList f, int which, int moveThere, int noteThere, int move, int step)
    {
        if (moveThere == NoLikePlace) return;
        f.Add(13, which, moveThere == move ? 0 : Math.Sign(moveThere) == Math.Sign(move) ? 1 : 2);
        f.Add(14, which, noteThere == step ? 0 : 1);
    }

    public static void Bass(in LullyBassContext c, int step, ref LullyFeatureList f)
    {
        f.Add(32, Math.Clamp(step - 13, 0, 15));
        if (c.Close) f.Add(36, Math.Clamp((step - 13) / 2, 0, 8), c.CloseKind);
        if (c.Previous < 0) return;
        int move = step - c.Previous, bucket = MoveBucket(move);
        f.Add(30, Exact(move));
        f.Add(31, c.PreviousMove, bucket);
        f.Add(33, Math.Clamp((step - 13) / 3, 0, 5), bucket);
        if (c.Close) f.Add(34, Exact(move), c.CloseKind);
        if (c.BeforeClose) f.Add(37, bucket, c.CloseKind);
        if (c.MoveBack1 != NoLikePlace) f.Add(35, 0, c.MoveBack1 == move ? 0 : 1);
        if (c.MoveBack2 != NoLikePlace) f.Add(35, 1, c.MoveBack2 == move ? 0 : 1);
        if (c.MoveBack4 != NoLikePlace) { f.Add(35, 2, c.MoveBack4 == move ? 0 : 1); f.Add(35, 4, c.NoteBack4 == step ? 0 : 1); }
        if (c.MoveBack8 != NoLikePlace) f.Add(35, 3, c.MoveBack8 == move ? 0 : 1);
    }
}
