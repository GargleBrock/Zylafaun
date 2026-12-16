namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// D288 (2026-09-06): the corpus is analysis-only — no verbatim corpus degree
/// material is placed into generated output. His words: "we can't do that.
/// We're going to have to give up the corpus except for analysis."
///
/// <para>This is the single gate. When <see cref="QuotationEnabled"/> is false
/// (the standing default), the two verbatim supply routes — centonization
/// fragments (<c>ChantNoteOrigin.CorpusFragment</c>) and the corpus word query
/// (<c>ChantNoteOrigin.CorpusWordQuery</c>) — are never consulted at
/// realization: the stochastic walker takes every slot they would have
/// supplied. The quotation machinery itself stays in the codebase (it serves
/// analysis, and the gate keeps the retirement reversible by his word alone),
/// but no production caller enables it.</para>
///
/// <para>What the gate does NOT touch: every aggregate/statistical product of
/// the corpus — the D248 corpus-shaped walker defaults, the initium figure
/// tables (aggregate under D248's justification; his D288 boundary answer can
/// still retire them), the D232 morphology rows, the D279/D280 fits, the D233
/// flat-inference calibration — and the measurement pipelines.</para>
///
/// <para>Settable so tests of the quotation machinery can exercise it
/// (parallelization is disabled assembly-wide in Zylafaun.Tests; a mutating
/// test restores the value in a finally block).</para>
/// </summary>
public static class CorpusQuotationPolicy
{
    /// <summary>True to allow verbatim corpus material into realized output.
    /// False — the D288 standing default — routes those slots to the walker.</summary>
    public static bool QuotationEnabled { get; set; }
}
