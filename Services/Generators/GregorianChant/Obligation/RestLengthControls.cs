using System;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// The four graded levels of the chant breathing hierarchy (ISS-073). Each level owns one
/// authorable rest length; together they grade comma &lt; phrase-end &lt; verse-end so a slow,
/// solemn form (e.g. a Tract) can breathe broadly at verse boundaries while keeping light
/// commas inside a phrase.
/// </summary>
public enum RestLevel
{
    /// <summary>The rest between consecutive chant units (verse-end / major stop).
    /// Absorbs the legacy <c>InterChantRestChronons</c>.</summary>
    ChantUnit,

    /// <summary>The rest terminating a phrase's final cadence (within a unit).</summary>
    PhraseFinalCadence,

    /// <summary>The rest at a medial cadence (mediatio comma) mid-phrase.</summary>
    PhraseMedialCadence,

    /// <summary>Non-cadential pauses: light incisio breaths and forced phrase-length breaks.</summary>
    PhraseSubordinate,
}

/// <summary>Enumeration helpers for <see cref="RestLevel"/>.</summary>
public static class RestLevels
{
    /// <summary>All levels, in serialization / display order.</summary>
    public static readonly RestLevel[] All =
    {
        RestLevel.ChantUnit,
        RestLevel.PhraseFinalCadence,
        RestLevel.PhraseMedialCadence,
        RestLevel.PhraseSubordinate,
    };

    /// <summary>The number of levels.</summary>
    public const int Count = 4;
}

/// <summary>
/// The fully-resolved rest-length surface handed to surface emission as INPUT: exactly one
/// rest duration (in chronons) per <see cref="RestLevel"/>, all present. Immutable and
/// value-equal. Mirrors the concrete-on-suite half of the ArsisThesis controls idiom
/// (see <see cref="ArsisThesisControls"/>).
///
/// <para>The four durations are held as named fields rather than a dictionary so the
/// serialization order is fixed — the same seed-reproducibility consideration as
/// <see cref="ArsisThesisControls"/>.</para>
/// </summary>
public sealed record RestLengthControls(
    ulong ChantUnit,
    ulong PhraseFinalCadence,
    ulong PhraseMedialCadence,
    // D468: the Phrase Subordinate row sets the BREATH MARK's length, taken out of the note
    // it follows. Saved under the name "BreathMark" so a value stored while the row changed
    // no note (an eighth, the old default) is not read: missing, it starts at a sixteenth.
    [property: System.Text.Json.Serialization.JsonPropertyName("BreathMark")]
    ulong PhraseSubordinate = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE)
{
    /// <summary>
    /// The factory baseline: the chant-unit rest a quarter note (the legacy
    /// <c>DefaultInterChantRestChronons</c>), the phrase-final and medial cadence rests an
    /// eighth, and the breath mark a sixteenth (D468; its length as ruled 2026-08-13).
    /// </summary>
    public static readonly RestLengthControls Default = new(
        ChantUnit: ChrononTime.CHRONONS_PER_QUARTER_NOTE,
        PhraseFinalCadence: ChrononTime.CHRONONS_PER_EIGHTH_NOTE,
        PhraseMedialCadence: ChrononTime.CHRONONS_PER_EIGHTH_NOTE,
        PhraseSubordinate: ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE);

    /// <summary>The rest length for one level.</summary>
    public ulong this[RestLevel level] => level switch
    {
        RestLevel.ChantUnit => ChantUnit,
        RestLevel.PhraseFinalCadence => PhraseFinalCadence,
        RestLevel.PhraseMedialCadence => PhraseMedialCadence,
        RestLevel.PhraseSubordinate => PhraseSubordinate,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Unknown rest level"),
    };

    /// <summary>A copy with one level's rest length replaced.</summary>
    public RestLengthControls With(RestLevel level, ulong chronons) => level switch
    {
        RestLevel.ChantUnit => this with { ChantUnit = chronons },
        RestLevel.PhraseFinalCadence => this with { PhraseFinalCadence = chronons },
        RestLevel.PhraseMedialCadence => this with { PhraseMedialCadence = chronons },
        RestLevel.PhraseSubordinate => this with { PhraseSubordinate = chronons },
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Unknown rest level"),
    };

    /// <summary>
    /// Applies a sparse override bag: each level the bag specifies replaces this length;
    /// unspecified levels pass through unchanged. A null or empty bag returns this instance
    /// unchanged (the byte-identical inherit contract). One step of the suite→unit cascade.
    /// </summary>
    public RestLengthControls Resolve(RestLengthOverrides? overrides)
    {
        if (overrides is null || overrides.IsEmpty)
            return this;

        var result = this;
        foreach (var level in RestLevels.All)
        {
            if (overrides[level] is ulong chronons)
                result = result.With(level, chronons);
        }
        return result;
    }

    /// <summary>
    /// Resolves the suite→unit cascade, nearest-ancestor-wins: the suite's concrete controls,
    /// then the unit override bag (applied last, so the unit wins). Rest lengths are floored at
    /// the phrase (chant unit), so there is no phrase-level override level.
    /// </summary>
    public static RestLengthControls Cascade(
        RestLengthControls suite,
        RestLengthOverrides? unit)
        => suite.Resolve(unit);

    /// <summary>A copy with every rest level clamped to at least an eighth note (the minimum
    /// breathing increment; also keeps the running offset on the eighth-note grid), and the
    /// breath mark to at least a sixteenth (it takes no time of its own, D468).</summary>
    public RestLengthControls Clamped() => new(
        ChantUnit: Math.Max(ChrononTime.CHRONONS_PER_EIGHTH_NOTE, ChantUnit),
        PhraseFinalCadence: Math.Max(ChrononTime.CHRONONS_PER_EIGHTH_NOTE, PhraseFinalCadence),
        PhraseMedialCadence: Math.Max(ChrononTime.CHRONONS_PER_EIGHTH_NOTE, PhraseMedialCadence),
        PhraseSubordinate: Math.Max(ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE, PhraseSubordinate));
}
