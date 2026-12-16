using System;
using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;

// ─────────────────────────────────────────────────────────────────────────────
// ISS-189 (the modal-color plan, approved 2026-08-25): infer UNMARKED B♭s from
// the line, the way the singers' own rules ran. Every number here is a
// [DESIGNER] knob; the calibration harness (FlatInferenceCalibration) measures
// each rule against the corpus entries that DO mark flats, and HE rules which
// confidence classes count as "inferred flat" for which consumers before
// anything consumes the output.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Which of the inference rules spoke for one B note.</summary>
[Flags]
public enum FlatEvidence
{
    None = 0,
    /// <summary>A direct melodic leap between this B and the F a fourth below.</summary>
    TritoneLeap = 1,
    /// <summary>The F a fourth below occurs near this B (the outlined tritone).</summary>
    OutlinedTritone = 2,
    /// <summary>This B is a lone upper neighbor above A ("una nota super la").</summary>
    UpperNeighborAboveLa = 4,
    /// <summary>The surrounding notes lie in the soft-hexachord span (F up to D) including the F.</summary>
    SoftHexachordContext = 8,
    /// <summary>The mode's prior favors B♭ (modes 5/6 strongly, 1/2 mildly).</summary>
    ModePrior = 16,
    /// <summary>
    /// D236(4): the note carries stored corpus color — a transcriber-marked or
    /// D233-inferred flat riding a corpus fragment copied into generation.
    /// Strong-tier testimony weighed by the modal-color pass; never set by the
    /// corpus-side inference itself.
    /// </summary>
    StoredCorpusColor = 32
}

/// <summary>
/// D235(1): the per-note stored modal color a corpus carrier (cento fragment,
/// syllable cell, corpus cantus firmus) keeps at full fidelity when corpus
/// material is copied into generation. One value per note, length-aligned with
/// the carrier's degree array. Consumers treat <see cref="MarkedFlat"/> and
/// <see cref="InferredFlat"/> identically (D235(3)); the distinction is kept
/// as provenance only. <see cref="Undecided"/> is a corpus B note no rule
/// reached — NOT evidence of B-natural; <see cref="None"/> is any note that is
/// not a corpus B (non-B letters, and every note of non-corpus material).
/// </summary>
public enum StoredFlatClass : byte
{
    None = 0,
    Undecided = 1,
    InferredFlat = 2,
    MarkedFlat = 3
}

/// <summary>The D235 consumption rule for stored color, named once.</summary>
public static class StoredFlatClassExtensions
{
    /// <summary>
    /// True when this stored class testifies FOR the flat — a transcriber mark
    /// or a D233-consumable inference, with equal standing (D235(3)).
    /// </summary>
    public static bool TestifiesFlat(this StoredFlatClass cls) =>
        cls >= StoredFlatClass.InferredFlat;

    /// <summary>
    /// Maintains a stored-color array across note-count-neutral value edits of
    /// its degree line: any note whose degree VALUE changed between
    /// <paramref name="born"/> and <paramref name="final"/> is no longer the
    /// corpus note and drops to None; a length mismatch anywhere drops the
    /// color entirely — absent evidence, never misaligned evidence.
    /// </summary>
    public static System.Collections.Immutable.ImmutableArray<StoredFlatClass> MaintainedAcross(
        this System.Collections.Immutable.ImmutableArray<StoredFlatClass> classes,
        System.Collections.Immutable.ImmutableArray<int> born,
        System.Collections.Immutable.ImmutableArray<int> final)
    {
        var empty = System.Collections.Immutable.ImmutableArray<StoredFlatClass>.Empty;
        if (classes.IsDefaultOrEmpty) return empty;
        if (born.IsDefaultOrEmpty || final.IsDefaultOrEmpty) return empty;
        if (classes.Length != born.Length || born.Length != final.Length) return empty;

        StoredFlatClass[]? mutated = null;
        for (int i = 0; i < final.Length; i++)
        {
            if (born[i] != final[i] && classes[i] != StoredFlatClass.None)
            {
                mutated ??= [.. classes];
                mutated[i] = StoredFlatClass.None;
            }
        }
        return mutated is null
            ? classes
            : System.Collections.Immutable.ImmutableArray.Create(mutated);
    }
}

/// <summary>
/// The graded confidence classes the engine assigns. His ruling D233
/// (2026-08-25): STRONG is the class that counts as an inferred flat for
/// consumers; Contextual and Undecidable are reported, never consumed. The
/// former Certain class (the direct tritone leap) was DEMOTED into Strong by
/// the calibration — 57.9% precision on 19 firings, below the 62.5% base rate.
/// </summary>
public enum FlatInferenceClass
{
    /// <summary>No rule spoke, or the evidence stayed below the contextual bound. NOT evidence of B♮.</summary>
    Undecidable,
    /// <summary>Context alone: hexachord and/or mode prior, without a tritone or neighbor figure.</summary>
    Contextual,
    /// <summary>A figure spoke: the tritone (leaped or outlined) or the upper-neighbor figure.</summary>
    Strong
}

/// <summary>The D233 consumption rule, named once.</summary>
public static class FlatInferenceClassExtensions
{
    /// <summary>True when his D233 ruling lets a consumer treat this B as an inferred flat.</summary>
    public static bool CountsAsInferredFlat(this FlatInferenceClass cls) =>
        cls >= FlatInferenceClass.Strong;
}

/// <summary>The knobs of the flat-inference engine (ISS-189).</summary>
public sealed record FlatInferenceOptions
{
    public static FlatInferenceOptions Default { get; } = new();

    /// <summary>
    /// [DESIGNER] How many notes on each side of a B the outlined-tritone and
    /// hexachord rules examine. Default 4.
    /// </summary>
    public int WindowNotes { get; init; } = 4;

    /// <summary>
    /// [DESIGNER] Per-rule score weights. The classes below are assigned from
    /// the fired rules directly, so these weights matter only for the reported
    /// per-note score (a tie-breaking convenience for later consumers), not for
    /// classification. Defaults 3 / 1.5 / 2 / 0.75.
    /// </summary>
    public double TritoneLeapWeight { get; init; } = 3.0;
    public double OutlinedTritoneWeight { get; init; } = 1.5;
    public double UpperNeighborWeight { get; init; } = 2.0;
    public double SoftHexachordWeight { get; init; } = 0.75;

    /// <summary>
    /// [DESIGNER] Per-mode prior weight added to the score, and — where positive —
    /// counted as the ModePrior evidence flag. Index by church mode 1–8; mode 0
    /// (unknown) contributes nothing. Defaults: modes 5/6 = 0.6 (B♭ near-default),
    /// modes 1/2 = 0.3 (often), modes 3/4 = -0.2, modes 7/8 = -0.5 (rarely).
    /// Agrees in direction with ModalContract's Protus/Tritus-with-B♭ step tables.
    /// </summary>
    public ImmutableArray<double> ModePriorByMode { get; init; } =
        [0.0, 0.3, 0.3, -0.2, -0.2, 0.6, 0.6, -0.5, -0.5];
}
