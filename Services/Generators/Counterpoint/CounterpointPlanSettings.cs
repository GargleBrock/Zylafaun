namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>Ruling C73 (2026-08-28): WHERE THE SOGGETTI COME FROM — the
    /// four approaches of the repertory, a CATEGORICAL choice. This replaces
    /// the C38 freedom dial on the studio surface. Ruling C125 (2026-11-09)
    /// retired the C24 adherence scale that had survived underneath it: the
    /// approach alone now says how the cantus is treated. Two entries are
    /// wired today: ChantParaphrase is the free-fabric mode (rulings C41/C42,
    /// the chant a source of soggetti only) and CantusFirmus is the
    /// chant-as-given mode (the chant sounds as it stands). PolyphonicModel
    /// (the parody approach; its corpus licensing is ISS-206) and
    /// FreeInvention have no machinery yet — the studio lists them and
    /// deployment writes them as the free-fabric mode (LOOSE_ENDS row 0el).
    /// The integer values are the display order and must not be
    /// reordered.</summary>
    public enum SoggettoSourceApproach
    {
        PolyphonicModel = 0,
        ChantParaphrase = 1,
        CantusFirmus = 2,
        FreeInvention = 3,
    }

    /// <summary>Ruling C154 (2026-11-23): HOW THE VOICES ARE WRITTEN, a writing technique
    /// in the sense of ruling C122 (there may be several, each with its own settings,
    /// switched with the technique selected). Both entries write the voices in the same
    /// order (the top voice whole, the bottom voice whole, then the inner voices
    /// together). Stored with the agent by the entry's name; the integer values are the
    /// display order and must not be reordered.</summary>
    public enum WritingTechnique
    {
        /// <summary>The app's first technique, and what an agent saved without a technique
        /// reads as (a new agent starts with the other, C154 third amendment): the form planner draws
        /// the points, the plan's line is in whole notes, and each voice takes one rhythm
        /// figure at every note of that line.</summary>
        ByRhythmFigureFirst = 0,

        /// <summary>The test program's melody-as-source writing carried into the app
        /// (C154): the piece's plan is cut from the given melody itself, the melody is
        /// not heard, and each note takes its length and its pitch together, with the
        /// settings fitted to Palestrina's movements mode by mode
        /// (<see cref="Zylafaun.Services.Composing.ByLengthPitchTogetherWriting"/>).</summary>
        ByLengthPitchTogether = 1,
    }

    public static class CounterpointPlanSettings
    {
        /// <summary>
        /// The user-settable plan values for the counterpoint agents (rulings
        /// C20.5/C20.6 — the playground philosophy: every engine value is data
        /// with a practice-supported default, never hardcoded theory).
        /// <para>The settings surface writes <see cref="Current"/>; deployment
        /// reads it at each solve. A caller with no window sets it the same way
        /// (ruling D78) — the records are plain data, and assigning
        /// <see cref="Values.PracticeDefault"/> restores every default at once.</para>
        /// </summary>
        /// <param name="VoiceWindowReachSemitones">Ruling C22 (2026-08-04):
        /// how many semitones a FLORID free voice's register window reaches
        /// beyond the chant's extremes — and the further shift each additional
        /// voice on the same side takes. Smaller = a narrower texture. The
        /// default 7 (a fifth) is the measured style value: the swept solve
        /// rates at reaches 5–9 sit within noise of each other (two-voice
        /// solves everywhere; four-voice 3–5 of 10), so the narrowest value
        /// whose four-voice failures don't cluster at the piece's opening
        /// wins. 9 was the old fixed figure — it stacked a four-voice soprano
        /// two octaves over the chant. Florid realizations only; the 1:1
        /// windows are pinned and never read this. [CORPUS]-consistent (C25):
        /// the measured Palestrina tessitura — the band holding 80% of a
        /// voice's sounding time — is 7–12 semitones, so 7 sits at its
        /// bottom edge.</param>
        /// <param name="FormPointCount">Rulings C37.2/C42 (2026-08-11): in the
        /// free-fabric mode (the Chant paraphrase entry of the C73 Soggetto
        /// source list), the piece's
        /// length authority is a POINT COUNT: the form planner draws this many
        /// points of imitation from the corpus tables, and the chant serves
        /// only as the derivation source of their soggetti. This is the ruled
        /// INTERIM for a studio/generator run; a deployment over a span of
        /// score will FIT points to the commissioned span instead (C37.2).
        /// Read only in the free-fabric mode; the Cantus firmus mode keeps
        /// the chant-clocked frame and never consults it. C112 first amendment
        /// (2026-11-04): a fresh agent starts at 6 (was 7) — under C112's
        /// cadence spacing (median seven semibreves) six points make about
        /// fifty-five semibreves of music, near the length seven made under
        /// the old half-scale table; his word "starting at 6 points".</param>
        /// <param name="SoggettoSource">Ruling C73 (2026-08-28): the chosen
        /// approach — since ruling C125 (2026-11-09) the ONE value that says
        /// how the cantus is treated: CantusFirmus = the chant sounds as it
        /// stands (a fixed voice, its own rhythm; where the search cannot
        /// progress a tone change is suggested to the user, C23 and the
        /// hot-spot advisor); every other approach = the free-fabric mode
        /// (rulings C41/C42), the chant a source of soggetti only and a
        /// composed florid voice in the cantus channel. An agent saved in the
        /// freedom-dial era (before C73) loads as CantusFirmus when its stored
        /// value held the chant to any degree, else as ChantParaphrase; the
        /// stored degree itself is no longer read. The default matches the C43
        /// free-fabric default.</param>
        public sealed record Values(
            Cadences.CadencePlannerOptions Cadence,
            Imitation.ImitationPlannerOptions Imitation,
            int VoiceWindowReachSemitones = 7,
            int FormPointCount = 6,
            SoggettoSourceApproach SoggettoSource = SoggettoSourceApproach.ChantParaphrase,
            // Ruling C86's two knobs, promoted from constants on his word
            // (2026-09-04). The plan/register reconciliation: a drawn close's
            // bottom-voice landing is COMFORTABLE with at least
            // ReconciliationEdgeComfortSemitones of window on each side of
            // it; a phrase with no comfortable landing has its bottom floor
            // relieved to ReconciliationApproachRoomSemitones under the
            // deepest landing. Downward only; engages only at two or more
            // below voices. No UI sets these yet — callers read them here.
            int ReconciliationEdgeComfortSemitones = 2,
            int ReconciliationApproachRoomSemitones = 4,
            // Ruling C105: the planned suspension figures; null = the
            // practice default (planned, at the corpus's figures).
            Suspensions.SuspensionFigurePlannerOptions? SuspensionFigures = null,
            // Ruling C140 first amendment (2026-11-17): what the agent does, in
            // which order, where a figure does not fit the given material — the
            // user's priority list from the Counterpoint Agent Studio. Null =
            // the fresh list (every option used, none numbered). NOT YET READ
            // by the composer.
            PriorityOrder? FigureMisfit = null,
            // Ruling C154 (2026-11-23): the writing technique (C122). A new agent starts with
            // ByLengthPitchTogether (NewAgentStart, third amendment). The default here is
            // the app's first technique, so every agent saved before the field
            // composes as before.
            WritingTechnique WritingTechnique = WritingTechnique.ByRhythmFigureFirst)
        {
            public static Values PracticeDefault { get; } = new(
                Cadences.CadencePlannerOptions.PracticeDefault,
                Zylafaun.Services.Generators.Counterpoint.Imitation
                    .ImitationPlannerOptions.PracticeDefault);

            /// <summary>What a new agent starts with (C154 third amendment, 2026-12-13, his
            /// "yes, start new agents with By length pitch together"): the practice
            /// defaults, with that writing technique. The Counterpoint Agent Studio holds
            /// these when it opens and after it is cleared. An agent saved without a
            /// technique, or with no plan values of its own, is not a new agent and reads
            /// as before.</summary>
            public static Values NewAgentStart { get; } =
                PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether };
        }

        public static Values Current { get; set; } = Values.NewAgentStart;
    }
}
