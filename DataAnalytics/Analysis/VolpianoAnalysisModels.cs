using System.Collections.Immutable;

namespace Zylafaun.DataAnalytics.Analysis;

/// <summary>
/// Complete structural analysis of a single Volpiano melody corpus entry.
/// Extracts pitch sequence, syllabic weight, melismatic extent, phrase boundaries,
/// and cadential pitch data from the raw Volpiano encoding.
/// </summary>
public sealed record VolpianoAnalysis(
    string MelodyId,
    string Genre,
    int Mode,

    /// <summary>True for ductus entries ("1-x-x-x" format); false for full Volpiano.</summary>
    bool IsDuctus,

    /// <summary>
    /// Diatonic pitch indices using the skip-i Volpiano mapping:
    /// a=0, b=1, c=2, d=3, e=4, f=5, g=6, h=7, j=8, k=9, l=10, m=11, n=12, o=13, p=14, q=15, r=16, s=17.
    /// Special: '8'=-2 (Gamma), '9'=-1 (low A).
    /// </summary>
    ImmutableArray<int> AbsolutePitches,

    /// <summary>Phrase-level structural decomposition (empty for ductus entries).</summary>
    ImmutableArray<VolpianoPhraseData> Phrases,

    /// <summary>Average notes per syllable across the entire melody (1.0 = purely syllabic).</summary>
    double MeanSyllabicWeight,

    /// <summary>Total number of syllables detected.</summary>
    int TotalSyllables,

    /// <summary>Number of syllables carrying more than one note (melismatic).</summary>
    int MelismaticSyllableCount,

    /// <summary>Longest melisma measured in note count.</summary>
    int MaxMelismaLength,

    /// <summary>Proportion of syllables that are melismatic (0.0–1.0).</summary>
    double MelismaRatio,

    /// <summary>Absolute diatonic pitch of the final note (proxy for modal final).</summary>
    int? ModalFinal,

    /// <summary>Absolute diatonic pitch of the last note in each phrase (cadential targets).</summary>
    ImmutableArray<int> PhraseFinalPitches
);

/// <summary>
/// Structural group delimited by three or more consecutive dashes in Volpiano encoding.
/// Note: the tokenizer uses pre-CANTUS naming where "phrase" corresponds to 3+ dashes;
/// in standard CANTUS convention, 3 dashes = word boundary and 4+ dashes = phrase boundary.
/// </summary>
public sealed record VolpianoPhraseData(
    /// <summary>Index into the parent analysis' AbsolutePitches where this phrase begins.</summary>
    int PitchStartIndex,

    /// <summary>Number of pitches in this phrase.</summary>
    int PitchCount,

    /// <summary>Words within this phrase, delimited by double dashes.</summary>
    ImmutableArray<VolpianoWordData> Words
);

/// <summary>
/// Structural group delimited by double dashes.
/// Note: in standard CANTUS convention, double dashes = syllable boundaries;
/// the tokenizer predates the CANTUS alignment and labels these as "word" level.
/// </summary>
public sealed record VolpianoWordData(
    int PitchStartIndex,
    int PitchCount,

    /// <summary>Syllables within this word, delimited by single dashes.</summary>
    ImmutableArray<VolpianoSyllableData> Syllables
);

/// <summary>
/// A group of pitches delimited by single dashes (or no dashes).
/// In standard CANTUS convention, single dashes are same-syllable spacers;
/// the tokenizer predates the CANTUS alignment and labels these as "syllable" level.
/// </summary>
public sealed record VolpianoSyllableData(
    int PitchStartIndex,
    int NoteCount,

    /// <summary>True if at least one pitch character was uppercase (liquescent neume).</summary>
    bool HasLiquescent
);

/// <summary>
/// Aggregate statistics over the entire corpus (or a filtered subset).
/// </summary>
public sealed record CorpusAnalysisReport(
    int TotalEntries,
    int FullVolpianoEntries,
    int DuctusEntries,

    /// <summary>Per-entry analyses, same order as the corpus.</summary>
    ImmutableArray<VolpianoAnalysis> Analyses,

    CorpusAggregateStats FullVolpianoStats,
    CorpusAggregateStats DuctusStats
);

/// <summary>
/// Aggregate numeric statistics for a subset of the corpus.
/// </summary>
public sealed record CorpusAggregateStats(
    double MeanMelodyLength,
    double MeanSyllabicWeight,
    double MeanMelismaRatio,
    int MaxMelismaLength,

    /// <summary>Count of entries per church mode (index 0 = mode 0/unknown, 1–8 = modes 1–8).</summary>
    ImmutableArray<int> ModeDistribution,

    /// <summary>
    /// Histogram of modal finals (last pitch). Key = absolute diatonic pitch index, Value = count.
    /// </summary>
    ImmutableArray<KeyValuePair<int, int>> ModalFinalDistribution,

    /// <summary>Genre breakdown. Key = genre string, Value = count.</summary>
    ImmutableArray<KeyValuePair<string, int>> GenreDistribution
);

// ════════════════════════════════════════════════════════════════════════
//  Per-pitch scale degree extraction (full Volpiano chants only)
// ════════════════════════════════════════════════════════════════════════

/// <summary>
/// Rhythmic accent level derived from Volpiano dash delimiters using the
/// standard CANTUS database convention:
///   <c>-</c>   = same-syllable spacer → <see cref="Smooth"/>
///   <c>--</c>  = syllable boundary   → <see cref="Syllabic"/>
///   <c>---</c> = word boundary        → <see cref="Word"/>
///   <c>----</c>= phrase/chant-section boundary → <see cref="Phrase"/>
/// </summary>
public enum ChantAccent
{
    /// <summary>No dash or single-dash spacer — continuation within a syllable / neume group.</summary>
    Smooth = 0,

    /// <summary>Double dash (<c>--</c>) — syllable boundary within a word.</summary>
    Syllabic = 1,

    /// <summary>Triple dash (<c>---</c>) — word boundary.</summary>
    Word = 2,

    /// <summary>Quadruple dash (<c>----</c>) — phrase or chant-section boundary.</summary>
    Phrase = 3
}

/// <summary>
/// Traditional neume classification based on pitch contour within a contiguous group.
/// </summary>
public enum NeumeType
{
    /// <summary>Single note (Punctum or Virga).</summary>
    Punctum,

    /// <summary>Two notes, Low-High.</summary>
    Podatus,

    /// <summary>Two notes, High-Low.</summary>
    Clivis,

    /// <summary>Two notes, Same pitch.</summary>
    Distropha,

    /// <summary>Three notes, Low-High-Low.</summary>
    Torculus,

    /// <summary>Three notes, High-Low-High.</summary>
    Porrectus,

    /// <summary>Three notes, Low-Middle-High (Ascending).</summary>
    Scandicus,

    /// <summary>Three notes, High-Middle-Low (Descending).</summary>
    Climacus,

    /// <summary>Three notes, Same pitch.</summary>
    Tristropha,

    /// <summary>Three notes, High-High-Low.</summary>
    Pressus,  // Approx for H-H-L contour

    /// <summary>Three notes, Low-Low-High.</summary>
    Salicus,  // Approx for L-L-H contour

    /// <summary>Complex multi-note grouping (4+ notes or irregular contour).</summary>
    Compound
}

/// <summary>
/// Classification of a cadence based on convergence to modal structural tones.
/// </summary>
public enum CadenceType
{
    None,

    /// <summary>Ends on the Modal Final (Authentic/Perfect).</summary>
    Final,

    /// <summary>Ends on the Modal Tenor/Dominant (Imperfect/Half).</summary>
    Confinal,

    /// <summary>Ends on another pitch.</summary>
    Other
}

/// <summary>
/// One pitch event in a chant melody, carrying its scale degree relative to the
/// modal final and the accent level of its onset. Designed to hold additional
/// rhythmic attributes in later iterations.
/// </summary>
public sealed record ChantScaleDegreeNode(
    /// <summary>
    /// Diatonic scale degree offset from the modal final.
    /// 0 = the final itself; positive = above; negative = below.
    /// </summary>
    int ScaleDegree,

    /// <summary>Accent level at this pitch's onset, derived from the preceding dash delimiter.</summary>
    ChantAccent Accent,

    /// <summary>
    /// The neume classification of the group this note belongs to.
    /// Determined by the contour of contiguous pitches interrupted by any dash.
    /// </summary>
    NeumeType NeumeType,

    /// <summary>True if this note is the first in its neume group.</summary>
    bool IsNeumeStart,

    /// <summary>
    /// True if this note is a local melodic peak (higher than immediate neighbors within the neume).
    /// Used as a proxy for accentuation/stress.
    /// </summary>
    bool IsMelodicPeak,

    /// <summary>
    /// Cadential status if this note ends a phrase or chant section.
    /// </summary>
    CadenceType Cadence
);

/// <summary>
/// Extracted per-pitch scale degree sequence for a single full-Volpiano chant.
/// Ductus entries are excluded — they have no dash-delimited structure.
/// </summary>
public sealed record ChantExtract(
    string MelodyId,
    string Genre,
    int Mode,

    /// <summary>Absolute diatonic pitch of the modal final (e.g. D=3 for mode 1).</summary>
    int ModalFinalPitch,

    /// <summary>Ordered pitch events, one per note, with scale degree and accent.</summary>
    ImmutableArray<ChantScaleDegreeNode> Nodes
);
