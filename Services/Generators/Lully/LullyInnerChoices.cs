namespace Zylafaun.Services.Generators.Lully;

/// <summary>The five parts at one beat, as diatonic steps above C0: dessus, haute-contre, taille, quinte, bass. -1 where a part rests.</summary>
public readonly record struct LullyBeat(int Dessus, int HauteContre, int Taille, int Quinte, int Bass)
{
    public int this[int part] => part switch { 0 => Dessus, 1 => HauteContre, 2 => Taille, 3 => Quinte, _ => Bass };
}

/// <summary>What is known when the three inner parts are given their notes on a beat.</summary>
public struct LullyInnerContext
{
    public bool HasBefore;
    public LullyBeat Before;             // the beat before, all five parts
    public int MoveBefore1, MoveBefore2, MoveBefore3;   // the move each inner part made to reach it, as a bucket, 9 = none
    public LullyChord ChordBefore, Chord;
    public LullyKey KeyBefore, Key;
    public int DessusNow, BassNow;
    public int Strength;
    public bool SameChord;
    public bool DessusThereBefore, BassThereBefore;   // the outer voice has this note right before the beat too: held, or struck again
    public LullyPitch DessusPitch;       // the dessus's note with its alteration
    public bool DessusByStep, DessusNew; // the dessus comes to its note by step from the one right before; it did not have this note, with this alteration, before
    public LullyPitch BassPitch;         // the basse's note with its alteration
    public bool BassNew;                 // the basse did not have this note, with this alteration, before
}

/// <summary>The features of the choices the inner parts make.</summary>
public static class LullyInnerChoices
{
    public const int MostFeatures = 90;
    /// <summary>The lowest and highest note of haute-contre, taille and quinte (A3 to F5, E3 to D5, C3 to B4).</summary>
    public static readonly int[] Lowest = { 26, 23, 21 };
    public static readonly int[] Highest = { 38, 36, 34 };

    private static int LetterOf(int step) => ((step % 7) + 7) % 7;

    public static void Chord(in LullyInnerContext c, int hauteContre, int taille, int quinte, ref LullyFeatureList f)
    {
        Span<int> now = stackalloc int[] { c.DessusNow, hauteContre, taille, quinte, c.BassNow };
        Span<int> movesBefore = stackalloc int[] { c.MoveBefore1, c.MoveBefore2, c.MoveBefore3 };
        Span<int> members = stackalloc int[5];
        Span<int> counts = stackalloc int[5];
        int leading = 0, seventh = c.Key.Tonic + 5;
        for (int v = 0; v < 5; v++)
        {
            members[v] = c.Chord.MemberOnLetter(LetterOf(now[v]));
            counts[members[v]]++;
            if (members[v] != 4 && c.Chord.NoteFifths(members[v]) == seventh) leading++;
        }
        bool triad = c.Chord.Size == 3;
        f.Add(triad ? 40 : 41, Math.Min(counts[0], 5), Math.Min(counts[1], 5), Math.Min(counts[2], 5));
        if (!triad) f.Add(42, Math.Min(counts[3], 3), Math.Min(counts[1], 3));
        f.Add(43, leading);
        f.Add(44, counts[4]);
        for (int v = 1; v <= 3; v++)
        {
            int i = v - 1;
            f.Add(45, Math.Clamp((now[v] - 20) / 2, 0, 10), i);
            f.Add(46, members[v], i, triad ? 0 : 1);
            int below = c.DessusNow - now[v];
            f.Add(47, below < 0 ? 0 : below == 0 ? 1 : below < 3 ? 2 : below < 5 ? 3 : below < 8 ? 4 : below < 11 ? 5 : 6, i);
            if (now[v] <= c.BassNow) f.Add(48, now[v] == c.BassNow ? 0 : 1, i);
            if (!c.HasBefore) continue;
            int move = now[v] - c.Before[v], bucket = LullyOuterVoiceChoices.MoveBucket(move);
            f.Add(49, Math.Clamp(move, -7, 8) + 7, i);
            f.Add(50, movesBefore[i], bucket);
            f.Add(51, bucket, i, c.SameChord ? 1 : 0);
            f.Add(52, bucket == 4 ? 1 : 0, c.Strength, c.SameChord ? 1 : 0);
            if (members[v] == 4) f.Add(53, bucket, c.Strength);
            if (c.ChordBefore.MemberOnLetter(LetterOf(c.Before[v])) == 4) f.Add(54, bucket, members[v] == 4 ? 1 : 0);
            f.Add(55, LullyOuterVoiceChoices.Motion(c.Before[v], c.Before.Dessus, now[v], c.DessusNow), i);
            f.Add(56, LullyOuterVoiceChoices.Motion(c.Before.Bass, c.Before[v], c.BassNow, now[v]), i);
        }
        for (int a = 1; a <= 3; a++)
            for (int b = a + 1; b <= 3; b++)
            {
                int pair = a == 1 ? b - 2 : 2, apart = now[a] - now[b];
                f.Add(57, apart < -2 ? 0 : apart < 0 ? 1 : apart == 0 ? 2 : apart < 3 ? 3 : apart < 5 ? 4 : apart < 8 ? 5 : 6, pair);
                if (c.HasBefore) f.Add(58, LullyOuterVoiceChoices.Motion(c.Before[b], c.Before[a], now[b], now[a]), pair);
            }
        // Ruling D608 fifth amendment: a second between two parts, by the parts and by whether one of the two notes was there before.
        // The families above put a second and a third in one class. (Family 38 is the basse's: LullyBassFigureWriter.)
        for (int a = 0; a < 5; a++)
            for (int b = Math.Max(1, a + 1); b < 5; b++)
                if ((a > 0 || b < 4) && Math.Abs(now[a] - now[b]) == 1)
                    f.Add(39, a == 0 ? 0 : b == 4 ? 2 : 1, !c.HasBefore ? 2 : ThereBefore(c, a, now[a]) || ThereBefore(c, b, now[b]) ? 1 : 0);
        // Ruling D608 seventh amendment: whether a seventh chord has its fifth, by its kind (Lully leaves it out of half his minor sevenths over a
        // minor third, and of one dominant seventh in fourteen); a seventh over the bass, whether the part had the note before, and where it goes
        if (!triad) f.Add(LullySevenths.Fifth, (int)c.Chord.Kind, Math.Min(counts[2], 2), c.Chord.Position == 0 ? 0 : 1);
        for (int v = 1; v <= 3; v++)
        {
            int kind = LullySevenths.KindOf(now[v], c.BassNow, c.Chord, c.Key);
            if (kind >= 0)
            {
                bool there = ThereBefore(c, v, now[v]);
                f.Add(LullySevenths.Had, kind, !c.HasBefore ? LullySevenths.AtTheBeginning : !there ? LullySevenths.New : c.SameChord && c.BassThereBefore ? LullySevenths.GoesOn : LullySevenths.ThereBefore, 1);
                if (kind == 0 && LetterOf(c.DessusNow - c.BassNow) == 0) f.Add(LullySevenths.UnderTheBassNote, c.DessusNow - now[v] == 1 ? 0 : c.DessusNow > now[v] ? 1 : 2, c.DessusThereBefore ? 1 : 0);
            }
            if (c.HasBefore && LullySevenths.KindOf(c.Before[v], c.Before.Bass, c.ChordBefore, c.Key) is >= 0 and int left)
                f.Add(LullySevenths.Left, left, LullyOuterVoiceChoices.MoveBucket(now[v] - c.Before[v]), 1);
        }
    }

    /// <summary>True where a part has this note right before the beat too.</summary>
    public static bool ThereBefore(in LullyInnerContext c, int part, int step) => c.HasBefore && part switch
    {
        0 => c.DessusThereBefore,
        4 => c.BassThereBefore,
        _ => c.Before[part] == step,
    };

    /// <summary>True where an inner part and the dessus strike a second together and neither note was there before. Lully does it twice with
    /// a minor second in 15,291 beats and 11 times with a major one; the writer never does (ruling D608 fifth amendment).</summary>
    public static bool StrikesASecond(in LullyInnerContext c, int part, int step)
        => Math.Abs(c.DessusNow - step) == 1 && (c.DessusNew || !ThereBefore(c, 0, c.DessusNow)) && !HadThisNote(c, part, step);

    // the inner part had this note right before the beat, with this alteration
    private static bool HadThisNote(in LullyInnerContext c, int part, int step) => ThereBefore(c, part, step)
        && LullyOuterVoiceWriter.Spell(step, c.ChordBefore, c.KeyBefore, null, null) == LullyOuterVoiceWriter.Spell(step, c.Chord, c.Key, null, null);

    /// <summary>True where an inner part has a major seventh over the basse and the dessus the basse's own note right above it, new or not. Lully
    /// has 192 such sevenths and never this (ruling D608 seventh amendment).</summary>
    public static bool LiesUnderTheBassNote(in LullyInnerContext c, LullyPitch pitch)
        => c.DessusNow - pitch.Step == 1 && c.DessusPitch.Midi - pitch.Midi == 1 && c.DessusPitch.Fifths == c.BassPitch.Fifths;

    /// <summary>True where an inner part and the basse strike a minor second together and neither note was there before. In Lully's 15,291 beats
    /// it does not happen (ruling D608 seventh amendment).</summary>
    public static bool StrikesTheBasse(in LullyInnerContext c, int part, LullyPitch pitch)
        => Math.Abs(c.BassNow - pitch.Step) == 1 && Math.Abs(c.BassPitch.Midi - pitch.Midi) == 1 && (c.BassNew || !c.HasBefore) && !HadThisNote(c, part, pitch.Step);

    /// <summary>The kind of a beat's rhythm in one part: 0 held over, 1 one new note, 2 divided after a held note, 3 divided.</summary>
    public static int RhythmKind(LullyFigureNote[] figure) => (figure[0].FromBefore ? 0 : 1) + (figure.Length > 1 ? 2 : 0);

    /// <summary>What stands around one beat of an inner part when its rhythm is chosen.</summary>
    public struct RhythmContext
    {
        public int Part;                 // 0 haute-contre, 1 taille, 2 quinte
        public int Strength;
        public bool DessusBegins, BassBegins, DessusDivides, BassDivides;
        public int KindBack;             // the kind one measure before in the same part, 4 = none
        public int KindAbove;            // the kind chosen in the inner part above on this beat, 4 = none
        public int KindBefore;           // the kind on the beat before in this part, 4 = none
    }

    public static void Rhythm(in RhythmContext c, LullyFigureNote[] figure, ref LullyFeatureList f)
    {
        int kind = RhythmKind(figure);
        f.Add(59, kind, c.Strength, (c.DessusBegins ? 1 : 0) + (c.BassBegins ? 2 : 0));
        f.Add(60, kind, (c.DessusDivides ? 1 : 0) + (c.BassDivides ? 2 : 0), c.Part);
        f.Add(61, kind, c.KindBack);
        f.Add(62, kind, c.KindAbove);
        f.Add(63, kind, c.KindBefore);
    }
}
