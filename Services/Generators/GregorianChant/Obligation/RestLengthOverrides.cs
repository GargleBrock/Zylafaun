using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// A sparse, per-level override of <see cref="RestLengthControls"/>, stored on a chant-unit
/// node. Each level is nullable; <c>null</c> means "inherit the suite's resolved length".
/// An empty bag (all null) is indistinguishable from no override — the inherit-everything,
/// byte-identical case. Mirrors <see cref="ArsisThesisOverrides"/>. Immutable and value-equal.
/// </summary>
public sealed record RestLengthOverrides
{
    /// <summary>Chant-unit (verse-end) rest override, in chronons; null = inherit.</summary>
    public ulong? ChantUnit { get; init; }

    /// <summary>Phrase-final-cadence rest override, in chronons; null = inherit.</summary>
    public ulong? PhraseFinalCadence { get; init; }

    /// <summary>Phrase-medial-cadence rest override, in chronons; null = inherit.</summary>
    public ulong? PhraseMedialCadence { get; init; }

    /// <summary>The breath mark's length override (the Phrase Subordinate row, D468), in
    /// chronons; null = inherit. Saved as "BreathMark", so a value stored while the row
    /// changed no note is not read.</summary>
    [JsonPropertyName("BreathMark")]
    public ulong? PhraseSubordinate { get; init; }

    /// <summary>True when no level is overridden — equivalent to no override at all.</summary>
    [JsonIgnore]
    public bool IsEmpty =>
        ChantUnit is null && PhraseFinalCadence is null
        && PhraseMedialCadence is null && PhraseSubordinate is null;

    /// <summary>The override length for one level, or null if that level inherits.</summary>
    public ulong? this[RestLevel level] => level switch
    {
        RestLevel.ChantUnit => ChantUnit,
        RestLevel.PhraseFinalCadence => PhraseFinalCadence,
        RestLevel.PhraseMedialCadence => PhraseMedialCadence,
        RestLevel.PhraseSubordinate => PhraseSubordinate,
        _ => null,
    };
}
