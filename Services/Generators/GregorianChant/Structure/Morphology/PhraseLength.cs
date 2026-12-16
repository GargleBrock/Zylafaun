namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;

// ─────────────────────────────────────────────────────────────────────────────
// Phrase-length classification — ANALYSIS ONLY (Working Specification §1–§6).
//
// A *phrase* here is a span terminating at a mediatio or final cadence. The
// PRIMARY length metric is the EFFECTIVE sounded-pitch count (raw count minus
// reciting-tone repetitions, §2) — tempo-free and chant-internal. Seconds are a
// DERIVED ESTIMATE only (§3), never an absolute and never a target: nothing in
// here drives note durations or budgets. These pieces classify and estimate; the
// scorer may read them, but they change no generation behavior (the long-phrase
// obligation of §5 and the budget governor are deliberately NOT wired here).
//
// The thresholds are ENGINEERING DISCRETIZATIONS, not empirical categories: the
// one computational study touching this (Cornelissen et al. 2026) argues melodic
// contour is continuous, with no discrete clustering of phrase shapes. Treat
// every boundary as a tunable constant, not a natural kind.
//
// Texture (syllabic / neumatic / melismatic) is a SEPARATE dimension from length —
// see MelodicDensity on MelodicMorphologyProfile. A phrase can be long without
// melisma (extended recitation) or melismatic without being long (a short
// jubilus), so the top length class is "Exceptional", not "Melismatic".
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Length class of a chant phrase, keyed on EFFECTIVE sounded-pitch count
/// (see <see cref="PhraseLengthClassifier"/>). Length is independent of texture
/// (<see cref="MelodicDensity"/>); the top class is <see cref="Exceptional"/>,
/// not "Melismatic". Boundaries are tunable engineering discretizations
/// (<see cref="PhraseLengthThresholds"/>), not empirical categories.
/// </summary>
public enum PhraseLengthClass
{
    /// <summary>4–8 effective pitches.</summary>
    Short,

    /// <summary>9–15 effective pitches (the corpus-typical mode).</summary>
    Normal,

    /// <summary>16–25 effective pitches — above the corpus-typical range.</summary>
    Long,

    /// <summary>26–40 effective pitches.</summary>
    VeryLong,

    /// <summary>≥ 41 effective pitches — almost always melisma-dominant; the flat
    /// seconds model over-estimates here, so prefer the syllable-aware estimate.</summary>
    Exceptional
}

/// <summary>
/// Inclusive lower bounds for <see cref="PhraseLengthClass"/>. These are engineering
/// discretizations chosen for decision-making, NOT empirically discovered categories
/// (contour is continuous — Cornelissen et al. 2026). Tune freely.
/// </summary>
public static class PhraseLengthThresholds
{
    public const int NormalMin      = 9;   // Short      : 4 .. 8
    public const int LongMin        = 16;  // Normal     : 9 .. 15
    public const int VeryLongMin    = 26;  // Long       : 16 .. 25
    public const int ExceptionalMin = 41;  // VeryLong   : 26 .. 40
                                           // Exceptional: >= 41
}

/// <summary>
/// Classifies a chant phrase by EFFECTIVE melodic length (§1–§2). Pure and
/// stateless; reads nothing and mutates nothing — safe to call anywhere.
/// </summary>
public static class PhraseLengthClassifier
{
    /// <summary>
    /// Classifies a phrase by its effective melodic length:
    /// <c>effectiveLength = soundedPitchCount − recitedToneRepetitions</c> (floored at 0).
    /// Subtracting reciting-tone repetitions keeps a long psalm-verse recitation from
    /// being filed as elaborate "VeryLong" material when it is musically one sustained
    /// tenor (§2); its DURATION is recovered separately via
    /// <see cref="PhraseDurationEstimator"/>, where reciting syllables contribute at the
    /// syllabic rate and scale with text, not with melodic complexity.
    /// </summary>
    /// <param name="soundedPitchCount">Total sounded pitches in the phrase.</param>
    /// <param name="recitedToneRepetitions">
    /// Tenor per-syllable repetitions to collapse so recitation is not mistaken for
    /// melodic elaboration (§2). Zero for free melody.
    /// </param>
    public static PhraseLengthClass Classify(
        int soundedPitchCount,
        int recitedToneRepetitions = 0)
    {
        int effectiveLength =
            System.Math.Max(0, soundedPitchCount - recitedToneRepetitions);

        if (effectiveLength >= PhraseLengthThresholds.ExceptionalMin) return PhraseLengthClass.Exceptional;
        if (effectiveLength >= PhraseLengthThresholds.VeryLongMin)    return PhraseLengthClass.VeryLong;
        if (effectiveLength >= PhraseLengthThresholds.LongMin)        return PhraseLengthClass.Long;
        if (effectiveLength >= PhraseLengthThresholds.NormalMin)      return PhraseLengthClass.Normal;
        return PhraseLengthClass.Short;
    }
}

/// <summary>
/// Estimates a phrase's sounded DURATION in seconds (§3). There is no chant-internal
/// absolute duration — Gregorian rhythm is not pseudo-metric in the modern sense, and the
/// semiological account ties note duration to elastic syllabic/textual time. Every
/// figure here is therefore derived from an ASSUMED performance pulse and is an
/// estimate only; it is never a target and never drives generation.
/// </summary>
public static class PhraseDurationEstimator
{
    /// <summary>Seconds per note for a note bearing one syllable.</summary>
    public const double SyllabicRate  = 0.50; // r_syll
    /// <summary>Seconds per ornamental note within a melisma (sung faster than syllabic).</summary>
    public const double MelismaRate   = 0.25; // r_melisma
    /// <summary>Minimum final/mediant lengthening + breath padding.</summary>
    public const double CadencePadMin = 0.5;
    /// <summary>Maximum final/mediant lengthening + breath padding.</summary>
    public const double CadencePadMax = 2.0;

    /// <summary>
    /// Preferred estimate (§3): respects the syllabic/melismatic distinction, so a
    /// 40-note melisma lands well below what a flat per-note rate would give, and
    /// psalm-tone recitation scales with syllable count automatically. Returns the
    /// (min, max) seconds range across the cadence-padding band.
    /// </summary>
    /// <param name="syllabicOnsets">Notes bearing a syllable onset (one note ↔ one syllable).</param>
    /// <param name="intraMelismaNotes">Ornamental notes within melismas (no new syllable).</param>
    public static (double min, double max) Estimate(
        int syllabicOnsets,
        int intraMelismaNotes)
    {
        double core = syllabicOnsets    * SyllabicRate
                    + intraMelismaNotes * MelismaRate;
        return (core + CadencePadMin, core + CadencePadMax);
    }

    /// <summary>
    /// Fallback (§3) when syllable structure is unavailable:
    /// <c>seconds ≈ soundedPitches × 0.5 + 0.5..2.0</c>. Valid for syllabic-dominant
    /// material only — it is wrong by construction for melisma-heavy phrases, which is
    /// exactly the high-count region, so treat it as LOW CONFIDENCE for any phrase
    /// classified <see cref="PhraseLengthClass.Exceptional"/>.
    /// </summary>
    public static (double min, double max) EstimateFlat(int soundedPitchCount)
    {
        double core = soundedPitchCount * 0.5;
        return (core + CadencePadMin, core + CadencePadMax);
    }
}
