namespace Zylafaun.Services.Generators.GregorianChant.Dynamics;

/// <summary>
/// Per-note structural / prosodic record consumed by every
/// <see cref="IDynamicInterpreter"/>. One instance per emitted sounding note;
/// rests are not represented here.
///
/// <para>The fields cover the union of signals needed by the three planned
/// interpreters (Solesmes, Semiological, PseudoMetric). An interpreter that
/// doesn't need a given field simply ignores it. Fields that the current
/// projector doesn't populate (e.g. per-syllable boundaries inside a melismatic
/// word) get a coarse fallback in <c>ChantNoteAccentDataBuilder</c>; the
/// degraded behavior is documented at the source where the mapping happens.</para>
/// </summary>
public sealed record ChantNoteAccentData
{
    /// <summary>Index into the per-unit emitted-note sequence (0-based).</summary>
    public required int NoteIndex { get; init; }

    /// <summary>
    /// Absolute diatonic pitch index of this note, matching
    /// <see cref="DataAnalytics.Analysis.VolpianoParser"/> conventions
    /// (A=0, B=1, C=2, D=3, E=4, F=5, G=6, A'=7, …). Computed by
    /// <c>ChantNoteAccentDataBuilder</c> from
    /// <c>VolpianoParser.GetModalFinalPitch(mode) + ChantSchematic.Degrees[i]</c>.
    /// MIDI semitone arithmetic is intentionally absent from this layer —
    /// dynamics synthesis operates entirely in diatonic-degree space.
    /// </summary>
    public required int Pitch { get; init; }

    /// <summary>True when this note opens its syllable (i.e. neume's first note).</summary>
    public bool IsFirstNoteOfSyllable { get; init; }

    /// <summary>True when this note closes its syllable (i.e. neume's last note).</summary>
    public bool IsLastNoteOfSyllable { get; init; }

    /// <summary>0-based position of this note inside its neume / syllable group.</summary>
    public int NeumePositionIndex { get; init; }

    /// <summary>Total number of notes inside this note's neume / syllable group.</summary>
    public int NeumeGroupSize { get; init; }

    /// <summary>True when this note opens a word.</summary>
    public bool IsFirstNoteOfWord { get; init; }

    /// <summary>True when this note opens a phrase.</summary>
    public bool IsFirstNoteOfPhrase { get; init; }

    /// <summary>True when this note is the last note before a syllable boundary.</summary>
    public bool IsAtSyllableBoundary { get; init; }

    /// <summary>True when this note is the last note before a word boundary.</summary>
    public bool IsAtWordBoundary { get; init; }

    /// <summary>True when this note is the last note before a phrase boundary.</summary>
    public bool IsAtPhraseBoundary { get; init; }

    /// <summary>
    /// True when this note is the last note before a major divisio (full-stop).
    /// In the current pipeline, mapped from <see cref="Models.ChantNoteFlags.CadenceFinal"/>.
    /// </summary>
    public bool IsAtMajorDivisio { get; init; }

    /// <summary>0-based index of this note within its enclosing phrase.</summary>
    public int PhraseNoteIndex { get; init; }

    /// <summary>Total number of notes inside this note's enclosing phrase.</summary>
    public int PhraseTotalNotes { get; init; }

    /// <summary>
    /// True when the note's syllable carries the Latin tonic accent.
    /// Currently sourced from <see cref="Models.ChantNoteFlags.AccentWord"/>.
    /// </summary>
    public bool IsTonicAccentSyllable { get; init; }

    /// <summary>
    /// True when this note is a liquescent. Sourced from
    /// <see cref="Models.ChantNoteFlags.Liquescent"/>; the projector does not
    /// currently emit liquescents from text, so this is presently always false.
    /// </summary>
    public bool IsLiquescent { get; init; }

    /// <summary>
    /// Absolute diatonic pitch index of the modal final, from
    /// <see cref="DataAnalytics.Analysis.VolpianoParser.GetModalFinalPitch"/>
    /// (Mode 1/2 → D=3, Mode 3/4 → E=4, Mode 5/6 → F=5, Mode 7/8 → G=6).
    /// </summary>
    public int ModalFinalPitch { get; init; }

    /// <summary>
    /// Absolute diatonic pitch index of the modal tenor (dominant), from
    /// <see cref="DataAnalytics.Analysis.VolpianoParser.GetModalTenorPitch"/>.
    /// </summary>
    public int ModalTenorPitch { get; init; }
}
