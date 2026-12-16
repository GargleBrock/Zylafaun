namespace MelodicFigures;

/// <summary>The naming vocabulary this commission measures in: signed diatonic intervals with
/// quality, duration classes, and the accent convention the commission states. Every one of
/// these is a translation of a fact the corpus already carries — nothing here is a judgment.</summary>
public static class Vocab
{
    // ------------------------------------------------------------------ intervals

    /// <summary>Semitones above the lower tone for each generic size within an octave:
    /// unison 0, 2nd 2, 3rd 4, 4th 5, 5th 7, 6th 9, 7th 11, octave 12.</summary>
    static readonly int[] RefSemitones = { 0, 2, 4, 5, 7, 9, 11, 12 };

    /// <summary>Generic sizes whose quality vocabulary is perfect/augmented/diminished rather
    /// than major/minor: unison, 4th, 5th, octave (as generic step counts 0, 3, 4, 7).</summary>
    static bool IsPerfectClass(int generic) => generic is 0 or 3 or 4 or 7;

    /// <summary>One melodic interval between two SPELLED notes, named the way the practice names
    /// it. <paramref name="genericSteps"/> is the signed diatonic step difference (up positive),
    /// so a rising third is +2 and a falling third is -2; <paramref name="semitones"/> is the
    /// signed sounding difference. Returns e.g. "+M2", "-m3", "+P5", "-A4", "P1".
    ///
    /// Compound intervals (beyond the octave) are named by their actual size — "+P12" — rather
    /// than reduced, because whether Palestrina writes a tenth or a third is exactly the kind of
    /// fact this measurement exists to report.</summary>
    public static string Name(int genericSteps, int semitones)
    {
        int g = Math.Abs(genericSteps);
        int s = Math.Abs(semitones);
        string sign = genericSteps > 0 ? "+" : genericSteps < 0 ? "-" : "";

        // Reference semitones for any size, octave-extended.
        int octaves = g / 7;
        int within = g % 7;
        int reference = octaves * 12 + RefSemitones[within];
        // The octave itself lands as octaves=1, within=0 -> 12, which is right.

        int dev = s - reference;
        bool perfectClass = IsPerfectClass(within);
        string quality = perfectClass
            ? dev switch { 0 => "P", 1 => "A", 2 => "AA", -1 => "d", -2 => "dd", _ => $"?{dev:+0;-0}" }
            : dev switch { 0 => "M", -1 => "m", 1 => "A", -2 => "d", -3 => "dd", _ => $"?{dev:+0;-0}" };

        return $"{sign}{quality}{g + 1}";
    }

    /// <summary>Generic size as a count of diatonic steps, unsigned: 0 = unison (a repeated
    /// note), 1 = second, 2 = third, and so on. This is what "leap" and "step" are defined
    /// on, and what M9 compares.</summary>
    public static int GenericSize(int genericSteps) => Math.Abs(genericSteps);

    /// <summary>A step is a second; a leap is a third or larger; a repetition is a unison.</summary>
    public static string MotionKind(int genericSteps) => Math.Abs(genericSteps) switch
    {
        0 => "repeat",
        1 => "step",
        _ => "leap",
    };

    public static string Direction(int genericSteps) =>
        genericSteps > 0 ? "up" : genericSteps < 0 ? "down" : "same";

    // ------------------------------------------------------------------ durations

    /// <summary>The duration classes the commission names, plus the two buckets it does not
    /// name and the corpus nonetheless contains: values shorter than a quaver, and the
    /// triplet-flavoured values kern writes as `3` and `6` (256 and 128 ticks). Those get
    /// their own visible labels rather than being folded into a neighbour — a duration
    /// silently placed in the wrong class is exactly the kind of defect this project has
    /// been bitten by before (ISS-164).</summary>
    public static string DurationClass(long ticks) => ticks switch
    {
        < NoteValue.Fusa => "shorter-than-quaver",
        NoteValue.Fusa => "quaver",                                  //  96
        NoteValue.Fusa + NoteValue.Fusa / 2 => "dotted-quaver",      // 144
        NoteValue.Semiminim => "crotchet",                           // 192
        NoteValue.Semiminim + NoteValue.Fusa => "dotted-crotchet",   // 288
        NoteValue.Minim => "minim",                                  // 384
        NoteValue.Minim + NoteValue.Semiminim => "dotted-minim",     // 576
        NoteValue.Semibreve => "semibreve",                          // 768
        > NoteValue.Semibreve => "longer",
        _ => $"other-{ticks}",
    };

    /// <summary>Compact codes for the figure keys of M11, so a key stays one readable token
    /// per note instead of a sentence.</summary>
    public static string DurationCode(long ticks) => DurationClass(ticks) switch
    {
        "shorter-than-quaver" => "s",
        "quaver" => "Q",
        "dotted-quaver" => "Q.",
        "crotchet" => "C",
        "dotted-crotchet" => "C.",
        "minim" => "M",
        "dotted-minim" => "M.",
        "semibreve" => "S",
        "longer" => "L",
        var other => other,
    };

    // ------------------------------------------------------------------ accent

    /// <summary>The commission's accent convention, applied to a note's ONSET: the minim beat is
    /// the unit; within a measure the odd minims (the 1st, 3rd, …) are accented and the even ones
    /// unaccented; within a minim the first crotchet is accented and the second unaccented.
    ///
    /// Returned as two independent facts, because M10 asks about the crotchet level while the
    /// figures of M11 sit inside the minim level, and pooling the two would hide which one a
    /// finding belongs to. In a triple measure (3/2) the rule as stated makes the third minim
    /// accented again; that is the convention applied literally, and the report says so.</summary>
    public static (string MinimAccent, string CrotchetPosition) AccentAt(Movement mov, long tick)
    {
        double beat = mov.Locate(tick).Beat;              // 1-based quarter within the measure
        long ticksIntoMeasure = (long)Math.Round((beat - 1.0) * NoteValue.Tpq);
        if (ticksIntoMeasure < 0) ticksIntoMeasure = 0;

        long minimIndex = ticksIntoMeasure / NoteValue.Minim;
        long offsetInMinim = ticksIntoMeasure % NoteValue.Minim;

        string minimAccent = minimIndex % 2 == 0 ? "accented-minim" : "unaccented-minim";
        string crotchetPosition =
            offsetInMinim == 0 ? "first-crotchet"
            : offsetInMinim == NoteValue.Semiminim ? "second-crotchet"
            : "off-crotchet";
        return (minimAccent, crotchetPosition);
    }

    /// <summary>The crotchet-level accent alone — the split M10 is stated in. "off-crotchet" is
    /// an onset that falls on neither crotchet position of its minim (a quaver offbeat, say),
    /// kept separate rather than forced into one of the two.</summary>
    public static string CrotchetAccent(Movement mov, long tick) =>
        AccentAt(mov, tick).CrotchetPosition switch
        {
            "first-crotchet" => "accented",
            "second-crotchet" => "unaccented",
            _ => "off-crotchet",
        };
}
