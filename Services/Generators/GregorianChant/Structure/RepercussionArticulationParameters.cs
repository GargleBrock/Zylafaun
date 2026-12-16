namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Governs the repercussion (strophic) ARTICULATION layer — bistropha / tristropha on a
/// single structural note, realized as <c>N</c> soundings at <see cref="Models.SchematicProcessor"/>.
/// This is distinct from the generation-side recitation dial
/// (<c>StochasticWordGenerator.RepercussionParameters.Dial</c>, the tenor share of a walk):
/// THIS record governs the authored / cadential articulation and its dynamic shaping.
///
/// <para>The whole feature is a no-op when <see cref="Enabled"/> is false (every note sounds
/// once, byte-identical to the pre-repercussion pipeline). The single governance choke point
/// is <c>ChantWordProjectionEngine.BuildRepercussionCounts</c>, which reads
/// <see cref="Current"/>.</para>
/// </summary>
public sealed record RepercussionArticulationParameters
{
    /// <summary>Master switch. When false the whole repercussion-articulation feature is
    /// inert — authored counts are flattened to 1 and no default strophicus is applied.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Hard cap on any single note's sounding count, applied to both authored and
    /// default counts so a runaway value can never drone. Default 3 (tristropha).</summary>
    public int MaxRun { get; init; } = 3;

    /// <summary>
    /// Per-sounding accent damping for the strophic LIFT: the first sounding keeps the note's
    /// accent, each tail sounding <c>k</c> is multiplied by <c>TailAccentDamping^k</c> so the
    /// 2nd/3rd attacks are lighter. Default 0.8. Set to 1.0 for equal accents.
    /// </summary>
    public double TailAccentDamping { get; init; } = 0.8;

    /// <summary>
    /// Floor on the strophic lift factor: a tail sounding's accent never drops below this
    /// fraction of the first sounding's, so a LONG run (a recitation collapsed to a count of
    /// up to 6) does not fade to silence while a short cadential strophicus still keeps its
    /// geometric lift. Default 0.5.
    /// </summary>
    public double TailAccentFloor { get; init; } = 0.5;

    /// <summary>
    /// D278 as amended (2026-09-03): a FIXED chronon increment ADDED to the LAST sounding
    /// of a repercussion run whose count is at least
    /// <see cref="FinalSoundingExtensionMinimumCount"/> — his rule "a tenor repercussion
    /// greater than two in number should generally extend the length of the last
    /// repercussion", checked against the corpus, with his scaling: the extension is
    /// absolute, so a quick sounding (an eighth) doubles while an already-long sounding
    /// gains proportionally less — the extension follows the run's velocity, NEVER its
    /// count (his explicit exclusion). The INIT default is 0 (no-op) deliberately: a
    /// stored recipe saved before this field existed deserializes to 0 and regenerates
    /// byte-identically. The ACTIVE default for fresh runs is set on
    /// <see cref="Default"/> (one eighth note). A per-rhythm-approach dimension
    /// (pseudo-Solesmes, metric interpretation, Solesmes) is anticipated — ISS-221.
    /// </summary>
    public ulong FinalSoundingExtensionChronons { get; init; } = 0;

    /// <summary>
    /// Minimum repercussion count for <see cref="FinalSoundingExtensionChronons"/> to
    /// apply. Default 3 — "greater than two in number"; a bistropha is untouched.
    /// </summary>
    public int FinalSoundingExtensionMinimumCount { get; init; } = 3;

    // ── Corpus-shaped cell repercussion (his order 2026-09-04: "bring the cell
    // treatment in line with what the corpus indicates"). Measured over 658
    // mode-known chants, cadential (phrase-final / chant-final) words n=664:
    // 10.4% hold a within-syllable run of 2+, and 1.1% a run of 3+ (so ~10% of
    // drawn runs are tristrophas); of the runs, 11.8% sit at the word's opening
    // and 2.4% at its close — the rest interior; degrees are unrestricted
    // (tenor 21%, final 19%, other 60%). The probability INIT default is 0
    // (no-op, no rng drawn) so stored recipes reproduce byte-identically; the
    // active value lives on Default, the D278 pattern.

    /// <summary>Probability that one cell-cadence word draws a sampled repercussion run
    /// (corpus 0.104). INIT 0 = feature inert, no rng drawn; active on <see cref="Default"/>.</summary>
    public double CadentialWordRunProbability { get; init; } = 0;

    /// <summary>Given a drawn run: probability it is a TRISTROPHA (count 3) rather than a
    /// bistropha (corpus ~0.10 — 1.1 of 10.4). Gated by <see cref="CadentialWordRunProbability"/>.</summary>
    public double CadentialRunTristrophaShare { get; init; } = 0.10;

    /// <summary>Given a drawn run: probability its site is the word's FIRST note (corpus 0.12).</summary>
    public double CadentialRunOpeningShare { get; init; } = 0.12;

    /// <summary>Given a drawn run: probability its site is the word's LAST note (corpus 0.02);
    /// the remaining mass falls uniformly on the interior notes.</summary>
    public double CadentialRunCloseShare { get; init; } = 0.02;

    /// <summary>The feature-on default for fresh generation runs. Carries the active
    /// final-sounding extension (one eighth note added) and the corpus-shaped cell
    /// repercussion (sampled run probability 0.10; the corpus puts an opening run in ~2% of
    /// cadential words, so openings emerge through the sampled model). The record's INIT
    /// defaults stay at the old behavior (extension 0, probability 0) so pre-D278 and
    /// pre-cell-treatment recipes rehydrate as-stored. D527 (2026-11-18): the field
    /// CadentialTenorCount — the Direct Cadence's opening-tenor strophicus — is removed with
    /// the descent it articulated; a stored recipe naming it still loads (the name is
    /// skipped).</summary>
    public static RepercussionArticulationParameters Default { get; } = new()
    {
        FinalSoundingExtensionChronons = Models.ChrononTime.CHRONONS_PER_EIGHTH_NOTE,
        CadentialWordRunProbability = 0.104
    };

    /// <summary>A feature-off preset — every word stays count-1 (byte-identical baseline).</summary>
    public static RepercussionArticulationParameters Disabled { get; } = new() { Enabled = false };

    /// <summary>
    /// The parameters active for the current generation run: the
    /// <see cref="ChantGenerationOptions.Current"/> snapshot when set, otherwise the legacy
    /// static fallback. Mirrors <c>PseudoMetricRhythmAllocator.Parameters</c>.
    /// </summary>
    public static RepercussionArticulationParameters Current
    {
        get => ChantGenerationOptions.Current?.RepercussionArticulation ?? _fallback;
        set => _fallback = value ?? Default;
    }

    private static RepercussionArticulationParameters _fallback = Default;
}
