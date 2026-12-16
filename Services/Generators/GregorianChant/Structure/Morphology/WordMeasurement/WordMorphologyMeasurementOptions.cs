using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>
/// The [DESIGNER] knobs of the ISS-226 Phase-1 word-morphology measurement
/// (D294 first amendment). Every threshold that shapes a measured number lives
/// here and is printed in the rendered report; none is corpus-derived. Nothing
/// in this pipeline changes a generation default — the rendered
/// <c>Design, etc/WORD_MORPHOLOGY_ROWS.md</c> is a review gate.
/// </summary>
public sealed record WordMorphologyMeasurementOptions
{
    public static WordMorphologyMeasurementOptions Default { get; } = new();

    // ── Population ──────────────────────────────────────────────────────────

    /// <summary>
    /// [DESIGNER] Exclude melodies whose raw Volpiano carries pitch content
    /// after an interior 0–7 digit — the ISS-228 truncation population (156 BD
    /// melodies whose stored degrees end at their first interior division
    /// mark). Their endings are not endings, so every positional role read
    /// from them would be false.
    /// </summary>
    public bool ExcludeTruncatedMelodies { get; init; } = true;

    /// <summary>
    /// [DESIGNER] Exclude a known-mode melody whose last note is not the modal
    /// final (D294 twenty-sixth amendment, 2026-10-21). Of 658 such melodies
    /// 58 end off the final, 42 of them with a shifted frame — the stored
    /// final never sounds, or the melody ends a third or fourth below a final
    /// it sounds: transposed or misassigned modes, every degree off by the
    /// same amount — so every row read from them would be off. Mode-0
    /// melodies are untouched (they are re-based to their last note).
    /// </summary>
    public bool ExcludeOffFinalEndings { get; init; } = true;

    /// <summary>
    /// [DESIGNER] Exclude a catalogue incipit cut at the end of its field
    /// (D294 thirty-fifth amendment, 2026-10-23). The Schlager Alleluia
    /// melodies (ids beginning <see cref="CutIncipitIdPrefix"/>) are a
    /// 51-character dash-padded incipit field: a string with fewer than
    /// <see cref="CutIncipitMinTrailingPadding"/> trailing dashes filled the
    /// field and may stop inside its jubilus, so its last note is not its
    /// final and the annex re-basing would be wrong. 19 of 527 at the default.
    /// </summary>
    public bool ExcludeCutIncipits { get; init; } = true;

    /// <summary>
    /// [DESIGNER] Melody-id prefix of the fixed-width incipit field the cut
    /// rule applies to: "msch", the Schlager Alleluia catalogue. The hymns,
    /// the Benedicamus Domino melodies and the office chants are not padded
    /// fields and are never tested.
    /// </summary>
    public string CutIncipitIdPrefix { get; init; } = "msch";

    /// <summary>
    /// [DESIGNER] Trailing dashes at or above which a padded incipit counts as
    /// complete. Below it the string is treated as cut.
    /// </summary>
    public int CutIncipitMinTrailingPadding { get; init; } = 5;

    /// <summary>
    /// [DESIGNER] Measure mode-0 melodies (re-based to final = last note, the
    /// D232 assumption) as a separate labeled annex scope. They never enter
    /// per-mode rows or the dimension-10 mode tests.
    /// </summary>
    public bool IncludeModeZeroAnnex { get; init; } = true;

    /// <summary>
    /// [DESIGNER] A melody contributes positional word roles (Initium,
    /// Termination, interior kinds) only when it has at least this many
    /// morphemes (D296: morpheme = the corpus's text-word note group); below
    /// it, positions cannot be told apart. Such melodies still contribute the
    /// terminal-melisma observable.
    /// </summary>
    public int MinMorphemesForPositionalRoles { get; init; } = 3;

    /// <summary>
    /// [DESIGNER] A kind × scope row below this unit count is marked
    /// FALLBACK-TO-GLOBAL (the D248 thin-scope rule).
    /// </summary>
    public int MinUnitsPerRow { get; init; } = 30;

    // ── Classification ──────────────────────────────────────────────────────

    /// <summary>
    /// [DESIGNER] The Initium unit extends to the first tenor contact (D294
    /// second amendment, his 2b answer: "I take your recommendation for the
    /// remeasure"): it merges the melody's leading morphemes through the
    /// morpheme holding the first note on the recitation axis, stopping
    /// before the first Tenor unit, before the first Mediatio, and before
    /// the Termination morpheme; a melody that never touches the axis keeps
    /// the first morpheme alone. False restores the first-morpheme-only
    /// reading.
    /// </summary>
    public bool InitiumUnitExtendsToTenorContact { get; init; } = true;

    /// <summary>
    /// [DESIGNER] An interior morpheme is recitational when at least this
    /// share of its notes sits on the recitation axis.
    /// </summary>
    public double TenorMorphemeAxisShare { get; init; } = 0.6;

    /// <summary>
    /// [DESIGNER] A maximal run of consecutive recitational morphemes becomes
    /// one Tenor unit when its notes total at least this many. The merge
    /// exists because a morpheme is one TEXT word of the source: recitation
    /// spreads over several short morphemes, while the studio's Tenor word is
    /// the whole recitation stretch.
    /// </summary>
    public int TenorUnitMinNotes { get; init; } = 4;

    /// <summary>
    /// [DESIGNER] A syllable carrying this many notes is an InternalMelisma
    /// unit — the syllable's notes alone, an overlay; the word carrying it
    /// keeps its own kind (D294 twenty-first and twenty-second amendments).
    /// The melody's last syllable is left to the terminal-melisma kinds.
    /// </summary>
    public int InternalMelismaMinSyllableNotes { get; init; } = 6;

    /// <summary>
    /// [DESIGNER] A ChainedMelisma member is a syllable of at least this many
    /// notes (D294 seventeenth amendment, his knob).
    /// </summary>
    public int ChainedMelismaMinSyllableNotes { get; init; } = 4;

    /// <summary>
    /// [DESIGNER] A ChainedMelisma is at least this many consecutive member
    /// syllables, word boundaries ignored (D294 seventeenth and eighteenth
    /// amendments, his knob).
    /// </summary>
    public int ChainedMelismaMinSyllables { get; init; } = 2;

    /// <summary>
    /// [DESIGNER] The final morpheme's last syllable is a terminal-melisma
    /// unit (TerminalMelismaAppendage for the Alleluia genre, Cauda elsewhere) when it reaches
    /// this many notes.
    /// </summary>
    public int TerminalMelismaMinSyllableNotes { get; init; } = 6;

    // ── Contour classification ──────────────────────────────────────────────

    /// <summary>[DESIGNER] A unit whose ambitus is at most this is Level.</summary>
    public int LevelAmbitusMax { get; init; } = 1;

    /// <summary>
    /// [DESIGNER] Arch/Trough need at least this rise on BOTH flanks of the
    /// interior apex/nadir.
    /// </summary>
    public int ContourMinRise { get; init; } = 2;

    // ── Register bands (mean degree relative to the final) ──────────────────

    /// <summary>[DESIGNER] Mean degree at or below this is the Low band.</summary>
    public double RegisterLowMax { get; init; } = 1.0;

    /// <summary>[DESIGNER] Mean degree at or below this (above Low) is Mid; above is Upper.</summary>
    public double RegisterMidMax { get; init; } = 3.0;

    // ── Formula concentration (dimension 8) ─────────────────────────────────

    /// <summary>[DESIGNER] A unit shape enters the shape table at this count.</summary>
    public int MinShapeCount { get; init; } = 3;

    /// <summary>[DESIGNER] Shapes listed per table.</summary>
    public int TopShapesReported { get; init; } = 8;

    /// <summary>[DESIGNER] The concentration statistic is the share of units covered by the top K shapes.</summary>
    public int TopShapeCoverageK { get; init; } = 5;

    // ── Flexa figures (the C5 observable) ───────────────────────────────────

    /// <summary>
    /// [DESIGNER] A below-axis dip inside a Tenor unit is flexa-eligible when
    /// its depth is at most this many diatonic degrees; deeper departures are
    /// counted separately as departures, not flexae.
    /// </summary>
    public int FlexaMaxDipDegrees { get; init; } = 3;

    // ── Dimension-10 mode-dependence tests ──────────────────────────────────

    /// <summary>[DESIGNER] A mode's cell enters a G-test only with at least this many observations.</summary>
    public int MinCellForTest { get; init; } = 20;

    /// <summary>[DESIGNER] Bins are merged until every expected count reaches this.</summary>
    public double MinExpectedPerBin { get; init; } = 5.0;

    /// <summary>[DESIGNER] Family-wise significance level; Holm-adjusted within each kind × dimension family.</summary>
    public double SignificanceAlpha { get; init; } = 0.05;

    /// <summary>
    /// [DESIGNER] A statistically significant mode difference is called
    /// PER-MODE only when its effect size (Cramér's V) also reaches this —
    /// large samples make trivial differences significant.
    /// </summary>
    public double MinEffectSize { get; init; } = 0.10;

    // ── Report bands ────────────────────────────────────────────────────────

    /// <summary>[DESIGNER] Low percentile of reported bands.</summary>
    public int BandLowPercentile { get; init; } = 10;

    /// <summary>[DESIGNER] High percentile of reported bands.</summary>
    public int BandHighPercentile { get; init; } = 90;

    /// <summary>
    /// [DESIGNER] Bin edges for the note-count dimension in the mode tests
    /// (upper edges, last bin open).
    /// </summary>
    public ImmutableArray<int> NoteCountBinUppers { get; init; } = [1, 2, 3, 4, 5, 8, 12];

    /// <summary>
    /// [DESIGNER] Half-width of the entry/exit window histograms; degrees
    /// beyond ±this collapse into the edge bins of the mode tests.
    /// </summary>
    public int WindowBinHalfWidth { get; init; } = 3;
}
