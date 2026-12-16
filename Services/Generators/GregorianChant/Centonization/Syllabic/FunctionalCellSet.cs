using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// A functional cadential slot — identified by mode + function + target role — that owns
/// an arbitrary number of <see cref="SyllableCell"/> variants. Realizers look up a set by
/// its canonical id (e.g. <c>M1_Phrase_Final_Final_Cells</c> for system, <c>X1_…</c> for a
/// user alternative covering the same slot) and pick a variant via weighted random
/// selection driven by both the set-level <see cref="Weight"/> (used when multiple sets
/// cover the same slot) and the per-variant <see cref="SyllableCell.Weight"/>.
/// </summary>
/// <remarks>
/// The set's <see cref="Id"/> is the canonical lookup key. The structured fields
/// (<see cref="Mode"/>, <see cref="Function"/>, <see cref="TargetRole"/>,
/// <see cref="Provenance"/>) are kept alongside as a parsed view; the editor validates
/// the id against these fields on save so the two cannot silently drift apart.
/// </remarks>
public sealed class FunctionalCellSet
{
    /// <summary>Canonical, human-facing id, e.g. <c>M1_Phrase_Final_Final_Cells</c>.</summary>
    public string Id { get; set; } = string.Empty;

    public CellKind CellKind { get; set; } = CellKind.Unknown;

    /// <summary>Octoechos mode number (1..8).</summary>
    public int Mode { get; set; }

    public string ModeFinal { get; set; } = string.Empty;

    public CellFunction Function { get; set; } = CellFunction.Unknown;

    public CellTargetRole TargetRole { get; set; } = CellTargetRole.Unknown;

    public string TargetPitch { get; set; } = string.Empty;

    /// <summary>Offset of the target pitch above the modal final, in scale degrees.</summary>
    public int TargetOffsetFromFinal { get; set; }

    /// <summary>
    /// Set-level provenance. Inferred from the id prefix: <c>M*</c> ⇒ <c>"system"</c>,
    /// <c>X*</c> ⇒ <c>"user"</c>. Inner variants do not carry separate provenance.
    /// </summary>
    public string Provenance { get; set; } = "user";

    /// <summary>
    /// Set-level selection weight used when multiple sets cover the same functional slot
    /// (e.g. an M-set and one or more X-set alternatives). Default <c>1.0</c>; a value of
    /// <c>0.0</c> excludes this set from random selection. Negative weights are invalid.
    /// </summary>
    public double Weight { get; set; } = 1.0;

    /// <summary>Variant cells available for this slot. Order is not significant.</summary>
    public ImmutableArray<SyllableCell> Cells { get; set; } = ImmutableArray<SyllableCell>.Empty;

    public FunctionalCellSet Clone()
        => new()
        {
            Id = Id,
            CellKind = CellKind,
            Mode = Mode,
            ModeFinal = ModeFinal,
            Function = Function,
            TargetRole = TargetRole,
            TargetPitch = TargetPitch,
            TargetOffsetFromFinal = TargetOffsetFromFinal,
            Provenance = Provenance,
            Weight = Weight,
            Cells = Cells.Select(c => c.Clone()).ToImmutableArray()
        };
}
