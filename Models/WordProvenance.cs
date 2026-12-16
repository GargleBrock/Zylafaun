namespace Zylafaun.Models;

/// <summary>
/// Origin of a word's realized <see cref="ChantSchematic"/> — the answer to
/// "where did these notes come from?" surfaced to the user as a one-word badge
/// in the Word Editor (between the "Annotated Pitch List" header and the Re-gen
/// button).
///
/// <para>The states are genuinely mutually exclusive, not a priority ranking.
/// <see cref="Repeat"/> means a formula-memory pitch shape was replayed
/// VERBATIM — same pitches, same rhythm. Re-rhythming those reused pitches with
/// the contrafactum pass converts the word, by definition, into a
/// <see cref="Contrafactum"/> (same pitches, new rhythm); it is no longer a
/// repeat. A subsequent hand-edit overwrites either with <see cref="User"/>,
/// the live truth once the user touches the notes.</para>
/// </summary>
public enum WordProvenance
{
    /// <summary>
    /// Freshly realized by the generation pipeline (centonization, corpus query,
    /// stochastic walk, or an authored cell placement). The default.
    /// </summary>
    Generated,

    /// <summary>
    /// Reused verbatim from the per-run formula memory — a recurring (kind, mode,
    /// role) motive that was realized once and replayed for this occurrence.
    /// See <see cref="Zylafaun.Services.Generators.GregorianChant.FormulaMemory"/>.
    /// </summary>
    Repeat,

    /// <summary>
    /// Generated pitches whose rhythm/accent annotation was borrowed from the
    /// corpus by the intra-unit contrafactum pass (same pitches, new rhythm).
    /// See <see cref="Zylafaun.Services.Generators.GregorianChant.Contrafactum.ContrafactumRhythmBorrower"/>.
    /// </summary>
    Contrafactum,

    /// <summary>
    /// Frozen because the user changed all or part of the word's notes by hand.
    /// Stamped by the piano-roll back-propagation path, which also locks the word.
    /// </summary>
    User,
}
