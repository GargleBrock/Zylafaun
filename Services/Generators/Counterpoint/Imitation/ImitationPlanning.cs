using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Imitation
{
    // ─────────────────────────────────────────────────────────────────────────
    // The Soggetto / Imitation Presentation Engine, Stage 1 (ruling C20; plan in
    // Design, etc/IMITATION_ENGINE_PLAN.md; corpus §IV Phase-1 engine 8).
    //
    // The absence it corrects: every phrase opened with all voices attacking
    // together on the chant's first tone — block texture, no entries. The
    // practice opens a phrase as a POINT OF IMITATION: a soggetto derived from
    // the chant phrase head, stated by the voices in succession at modal
    // transpositions, dissolving into free counterpoint that the cadence plan
    // then closes (corpus §12.A, §11.B, II.13.E).
    //
    // Stage 1 is Vorimitation against the RETAINED cantus: the chant stays the
    // fixed sounding voice; only the free voices' phrase openings change. Each
    // planned entry is (a rest until its entry point) + (the soggetto head as
    // PINNED tones on prescribed rhythm shapes) + free continuation. Under the
    // C20.5 switch, default ON, the phrase's first entry PRE-STATES the soggetto
    // in the phrase-breath measure (the silent semibreve before the phrase), so
    // a voice leads and the chant answers — the historical Vorimitation shape.
    //
    // Stage 2 (ruling C21, 2026-08-04) is the DISSOLVED cantus: the chant is
    // material only (a silent scaffold — FixedVoiceSpec.Sounding false), so
    // there is no chant statement to answer. The LEADER makes the first
    // statement at the phrase's first given note (pre-stating in the breath
    // when C20.5 is on and the breath exists); the followers enter at the
    // successive delays as before. Verification drops the side-vs-chant and
    // consonance-vs-chant tests — nothing sounds there — and gains the
    // CROSS-ENTRY test: a strong-position tone must be consonant with every
    // EARLIER-planned pinned tone sounding at the same moment (statements
    // overlap at the entry delay, and a fifth answer against the soggetto can
    // strike a strong seventh — truncate, never pin a defect). The prime
    // (offset 0) joins the transposition candidates first on both sides, so
    // some voice can state the soggetto in the chant's own register.
    //
    // Ruling C23 (2026-08-05) amends C21: the dissolved cantus is withdrawn
    // as an OUTPUT — the Stage 2 machinery here stays, and the structured-
    // paraphrase treatment adds the paraphraseSlot parameter: a composed
    // cantus voice that is the standing leader of every point, stating each
    // soggetto at the prime in the chant's own register.
    //
    // The planner is a PURE function of (given voice, phrases, free slots,
    // mode, options, seed) — no search state, no UI (ruling D78). Degree-offset
    // transposition through the MODE'S OWN scale is what the corpus means by
    // modal/hexachordal transposition (II.13.E.2): a fifth answer re-sung on
    // the mode's degrees adjusts itself (the tonal answer), and no ficta is
    // ever pinned. Every planned tone is verified against the chant it will
    // sound against (side, consonance, melodic legality); a tone that fails
    // truncates the statement rather than pinning a defect. The engine keeps
    // the last word: a pin one of its gates refuses is abandoned per voice per
    // phrase (histogram "imitation-entry-abandoned"), never forced.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One pre-statement tone in the phrase-breath measure (Form B,
    /// ruling C20.5): where it sounds, for how long, and its metric weight.
    /// <paramref name="SourceGiven"/> (D124 Stage C) is the given note the
    /// tone was derived from — a breath tone pre-states soggetto tone i, so it
    /// derives from the phrase head's given note gFirst + i; −1 in hand-built
    /// plans that carry no derivation.</summary>
    public readonly record struct BreathTone(
        long StartChronons, long LengthChronons, int Pitch, bool IsStrong,
        int SourceGiven = -1);

    /// <summary>One free voice's planned entry in one point of imitation.
    /// <paramref name="EntryGivenIndex"/> is the first given note (absolute
    /// index) the voice states the soggetto on. <paramref name="PreStatement"/>
    /// marks the Form B leader, whose <paramref name="BreathTones"/> sound in
    /// the phrase-breath measure.
    /// <para><paramref name="RestMinims"/> (ruling C107): how many minims the
    /// voice rests just before its entry (a given note is one semibreve, two
    /// minims); it sings freely through the rest of the delay. −1 (hand-built
    /// plans, and the planner with the switch off) = the C20 rest over the
    /// whole delay, from the phrase's first given note. The engine removes the
    /// voice's slots over [<see cref="RestFromGivenIndex"/>,
    /// <paramref name="EntryGivenIndex"/>), and an odd count rests the second
    /// half of the given note before those too (<see cref="HalfRestGivenIndex"/>:
    /// the voice sings one note in its first half), so the rest is real
    /// silence.</para>
    /// <para><paramref name="EntryAtBarMiddle"/> (ruling C177 second amendment,
    /// 2026-12-09, an experiment): the odd rest of <paramref name="RestMinims"/>
    /// begins on a given note's start and ENDS at the middle of the entry's own
    /// given note: the whole given notes before the entry, then the first half of
    /// the entry's (its prescribed rhythm there is <c>RestThenNote</c>, the
    /// soggetto's first tone a minim long). No second half of an earlier given
    /// note is rested.</para></summary>
    public sealed record ImitationEntry(
        int Slot,
        bool PreStatement,
        IReadOnlyList<BreathTone> BreathTones,
        int EntryGivenIndex,
        IReadOnlyList<PlannedShape> Shapes,
        IReadOnlyList<PlannedPitch> Pins,
        int RestMinims = -1,
        bool EntryAtBarMiddle = false,
        // Ruling C203 first amendment: the same statement begun on other notes, one pitch for each
        // of <see cref="Pins"/>, in the order they are to be tried where the search cannot sing it
        // as planned (ImitationProfile.StatementsMovedToAnotherPitch). Null = it stands or falls.
        IReadOnlyList<int[]>? OtherPitches = null,
        // Ruling C203 first amendment: the rest may begin before the point's first given note
        // (ImitationProfile.StatementsAfterARestShare).
        bool RestReachesBeforeThePoint = false)
    {
        /// <summary>The first given note the voice's rest before its entry
        /// removes whole: the point's first given note under C20, or the
        /// whole semibreves of <see cref="RestMinims"/> before the entry under
        /// C107 (never before the point's first).</summary>
        public int RestFromGivenIndex(int pointFirstGivenIndex) =>
            RestMinims < 0
                ? pointFirstGivenIndex
                : Math.Max(RestReachesBeforeThePoint ? 0 : pointFirstGivenIndex, EntryGivenIndex - RestMinims / 2);

        /// <summary>C107: the given note whose SECOND half the rest takes (an
        /// odd <see cref="RestMinims"/>) — the voice sings one note over its
        /// first half; −1 when the rest is whole semibreves or would fall
        /// before the point's first given note.</summary>
        public int HalfRestGivenIndex(int pointFirstGivenIndex)
        {
            if (RestMinims < 0 || RestMinims % 2 == 0 || EntryAtBarMiddle) return -1;
            int g = EntryGivenIndex - RestMinims / 2 - 1;
            return g >= (RestReachesBeforeThePoint ? 0 : pointFirstGivenIndex) ? g : -1;
        }
    }

    /// <summary>One phrase's point of imitation.</summary>
    public sealed record ImitationPlanEntry(
        int Phrase,
        int FirstGivenIndex,
        IReadOnlyList<ImitationEntry> Entries);

    /// <summary>Ruling C109 (2026-11-03): how the free-fabric form groups the
    /// scaffold's phrases into points of imitation. A point may hold several
    /// phrases, each ending in a cadence, and its entries run on past the
    /// cadences inside it, as Palestrina's do. <paramref name="PointOfPhrase"/>
    /// gives each phrase's point index (consecutive phrases with the same
    /// index are one point); <paramref name="VoicesStating"/> and
    /// <paramref name="Designs"/> are per point — the number of voices the
    /// form drew to state its soggetto (0 = not drawn, the planner draws) and
    /// the soggetto's imitative design, drawn by the form planner so the
    /// point's length holds its entries (null = the planner draws).</summary>
    /// <remarks><paramref name="EntryGaps"/> (ruling C110): per point, the gap
    /// in given notes before each follower (index 0 = before the second
    /// entry), drawn by the form planner from the corpus; null = every
    /// follower at the design's one lag (C71/C72).</remarks>
    public sealed record ImitationPointLayout(
        IReadOnlyList<int> PointOfPhrase,
        IReadOnlyList<int> VoicesStating,
        IReadOnlyList<SoggettoImitationDesign?> Designs,
        IReadOnlyList<IReadOnlyList<int>?>? EntryGaps = null)
    {
        /// <summary>True when phrase <paramref name="phrase"/> continues the
        /// point the phrase before it belongs to.</summary>
        public bool Continues(int phrase) =>
            phrase > 0 && phrase < PointOfPhrase.Count
            && PointOfPhrase[phrase] == PointOfPhrase[phrase - 1];

        /// <summary>The last phrase of the point phrase
        /// <paramref name="phrase"/> belongs to.</summary>
        public int LastPhraseOfPoint(int phrase)
        {
            int q = phrase;
            while (q + 1 < PointOfPhrase.Count && PointOfPhrase[q + 1] == PointOfPhrase[phrase]) q++;
            return q;
        }
    }

    /// <summary>The CANTUS VOICE's slot in the free-slot list — the composed
    /// voice that occupies the cantus channel in the free-fabric mode. It is
    /// an ordinary florid voice in the planner's eyes: leadership rotates over
    /// every florid slot, itself included, and its statements may be
    /// transposed like any other's. (Ruling C125, 2026-11-09, retired the
    /// C24 adherence scale with its standing leadership, prime-only
    /// statements and interior chant-tone pins — the dial's middle, which no
    /// Studio control had reached since C73.)</summary>
    public sealed record CantusVoiceRole(int Slot);

    /// <summary>The planner's user-facing values — practice-supported defaults,
    /// all settable (ruling C20.6, the playground philosophy: values are data,
    /// never hardcoded theory).</summary>
    public sealed record ImitationPlannerOptions(
        bool PlanImitation = true,
        // Ruling C20.5: the entry-space switch, user-set; the default is the
        // recommended Form B — the first entry pre-states the soggetto in the
        // phrase-breath measure and the chant answers.
        bool PreImitation = true,
        // Ruling C208 (2026-12-27): how many notes a soggetto has, the one number for all of
        // it: the notes cut from the given melody, the notes every voice of the point states,
        // the soggetto of the figure vocabulary, and the notes the Navigator shows in blue.
        // Until then the style held a second number (the notes stated, 5) and the figure
        // vocabulary a third (4). [CORPUS] Palestrina's soggetti: half have 6 to 9 notes, the
        // median 7, 95 in 100 at most 12 (6,494 soggetti). 5 as shipped: the longest with which
        // the program's phrases open in imitation about as often as his (measured side by side,
        // 48 pieces each: 4 notes 41 in 100 phrases, 5 notes 63, 6 notes 58, 7 notes 53; his 66).
        int SoggettoToneCount = 5,
        // SUPERSEDED by ruling C72 (2026-08-28): the entry delay is no longer
        // a fixed value — it is drawn per soggetto, JOINTLY with the head
        // rhythm and the entry interval (SoggettoImitationDesign below), per
        // his "That shouldn't be fixed now... It should be calculated to
        // provide the most musical results." The field survives so agent
        // files that stored it still load; the planner no longer reads it,
        // and the studio drawer no longer shows it.
        int EntryDelayGivenNotes = 2,
        // A phrase shorter than this takes no point of imitation — its opening
        // would collide with its own cadence plan ([DESIGNER]).
        int MinPhraseGivenNotes = 8,
        // Decision 5: every phrase carries a point for the first audition; the
        // Palestrina alternation dial comes after his verdict.
        bool EveryPhrase = true,
        // Ruling C107 (2026-11-03): a following voice SINGS THROUGH its entry
        // delay and rests only just before its entry, for a length drawn from
        // the corpus's rests before imitative entries (EntryRests below).
        // False = the C20 rest over the whole delay. Not stored in agent files
        // (the stored row has no column for it), so every agent takes the
        // default.
        bool SingThroughEntryDelay = true,
        // Ruling C108 (2026-11-03): a point plans entries for as many voices
        // as the corpus's points have (EntryCounts below), and a voice whose
        // entry would fall in the cadence zone does not enter — it sings on
        // freely; no two entries are paired. False = every voice enters
        // every point, the late ones PAIRED where the room runs out (the
        // ISS-133 repair 4 of 2026-08-10). Not stored in agent files.
        bool CorpusEntryCount = true,
        // Ruling C177 (2026-12-06, an experiment of the technique By length pitch
        // together): the rest before an entry, drawn under SingThroughEntryDelay,
        // is made a whole number of semibreves (an odd count of minims takes one
        // more, or one fewer where the delay has no room), so that it begins on
        // a bar's start and the voice's last note before it can be held the whole
        // bar. Palestrina's rests begin on the bar's start 98.2% of the time; the
        // C107 half-bar rest begins on its middle. Not stored in agent files.
        bool EntryRestsOfWholeBars = false,
        // Ruling C177 (the same experiment): at the piece's FIRST point a following
        // voice does not sing through its delay; it is silent until it enters, so the
        // piece opens with the leader and the voices come in one after another (the
        // corpus's table of rests before entries leaves the movement's opening out;
        // Palestrina's four-voice movements begin with one voice alone for a
        // semibreve or more about two times in three). Not stored in agent files.
        bool OpeningVoicesSilentUntilTheyEnter = false,
        // Ruling C180 sixth amendment (2026-12-08, an experiment of the technique By
        // length pitch together, 0 as shipped): at this share of the full cadences
        // inside a piece, the voice whose head would stand on the second minim of the
        // cadence's arrival bar states its soggetto ONE BAR EARLIER: the head on the
        // second minim of the bar before the arrival, the next tone on the arrival.
        // Only a voice that is neither of the cadence's two voices, and only where the
        // head and the tone on the arrival are consonant with the cadence's own planned
        // tones. Palestrina: a voice begins a phrase in the two semibreves before the
        // arrival at 33.9% of his full cadences (half a semibreve before it at 16 in
        // 100). Not stored in agent files.
        double ElidingEntryBeginsBeforeTheArrivalShare = 0,
        // Ruling C177 second amendment (2026-12-09, an experiment of the technique By
        // length pitch together, 0 as shipped; read only under EntryRestsOfWholeBars):
        // at this share of the rests before an entry that are drawn an odd count of
        // minims, the rest keeps its length: it begins on a bar's start and ENDS at
        // the middle of the entry's bar, where the soggetto's first tone, a whole bar
        // long in the plan, is struck a minim long (or, where the statement could not
        // be laid, the voice enters freely there). The others take one minim more as
        // before. Palestrina's rests inside a voice begin on the bar's start at 98.6%
        // and end at its middle at 78.1%; the program's ended there at 9.1%. Not
        // stored in agent files.
        double EntryRestEndsAtBarMiddleShare = 0,
        // Ruling C182 (2026-12-12, an experiment of the technique By length pitch
        // together, off as shipped): the plan's line holds full stops (a closing note two
        // bars long, then one silent bar: ChantDivisions.EndsWithAFullStop). The section
        // after one takes a point of imitation at the shorter floor of an elided section,
        // no voice states its soggetto in the silent bar, and a voice that enters later is
        // silent until it does. Not stored in agent files.
        bool PointsAfterFullStops = false,
        // Ruling C208 first amendment (2026-12-31, his "If the user does not set a number, the
        // system should set a number between 4 and 9 again with section lengths appropriately
        // fitted"): true = the user has set no number; under the technique By length pitch
        // together each section then draws its own number of soggetto notes by the style's
        // weights ("Soggetto note weights where the program sets the number"), and
        // SoggettoToneCount is read only where one number serves a whole piece (the other
        // technique, the opening before a given melody's question). False = SoggettoToneCount
        // for every section. Either way a section is cut longer for a longer soggetto (the
        // technique's "Section measures more for each soggetto note"). TRUE FOR A NEW AGENT
        // since ruling C222 (2026-12-31), with the fitted values of Palestrina's style; an
        // agent saved before that has no such entry and keeps its number.
        bool SoggettoTonesSetByTheProgram = true)
    {
        public static ImitationPlannerOptions PracticeDefault { get; } = new();

        /// <summary>The fewest and the most notes the setting offers a soggetto (C208).</summary>
        public const int FewestSoggettoTones = 2, MostSoggettoTones = 12;
    }

    /// <summary>Ruling C71 (2026-08-28): a soggetto's RHYTHM is part of its
    /// identity, as essential as its pitches. Each soggetto draws ONE head
    /// rhythm from the style's weights, keyed by the soggetto's own
    /// interval sequence — so the same soggetto leading several points carries
    /// the same rhythm everywhere, and every entry of a point states it (the
    /// corpus preserves the head's rhythm between paired entries 70.3% of the
    /// time; stating it always is the [DESIGNER] simplification).</summary>
    public static class SoggettoHeadRhythms
    {
        // The rhythms a soggetto's head may have are what the prescribed bar rhythms
        // (SingleNote / TwoNotes on semibreve given notes) can carry: minims (2 quarters)
        // and semibreves (4), every semibreve on a semibreve boundary. How often each is
        // drawn is the STYLE's (ruling C202: ImitationProfile.HeadRhythmWeights, where the
        // counts of Palestrina's 7,330 points stand). The order is the draw's order.
        internal static IReadOnlyList<(int[] Pattern, int Weight)> Entries(ImitationProfile style) =>
            // A rhythm that would hold a note over the bar line wherever it began is not written
            // under a style that holds none over.
            Entries(style.HeadRhythmWeights)
                .Where(e => !(SoggettoImitationDesign.OnlyFromBarMiddle(e.Pattern) && SoggettoImitationDesign.OnlyFromBarStart(e.Pattern))).ToArray();

        internal static IReadOnlyList<(int[] Pattern, int Weight)> Entries(SoggettoHeadRhythmWeights w)
        {
            return new[]
            {
                (new[] { 4, 2, 2, 2 }, Math.Max(0, w.SemibreveThreeMinims)),
                (new[] { 2, 2, 2, 2 }, Math.Max(0, w.FourMinims)),
                (new[] { 4, 2, 2, 4 }, Math.Max(0, w.SemibreveTwoMinimsSemibreve)),
                (new[] { 4, 4, 2, 2 }, Math.Max(0, w.TwoSemibrevesTwoMinims)),
                (new[] { 4, 4, 4, 4 }, Math.Max(0, w.FourSemibreves)),
                (new[] { 2, 2, 4, 2 }, Math.Max(0, w.TwoMinimsSemibreveMinim)),
                (new[] { 4, 4, 4, 2 }, Math.Max(0, w.ThreeSemibrevesMinim)),
                (new[] { 2, 2, 4, 4 }, Math.Max(0, w.TwoMinimsTwoSemibreves)),
                (new[] { 3, 1, 2, 2 }, Math.Max(0, w.DottedMinimCrotchetTwoMinims)),
                (new[] { 3, 1, 1, 1 }, Math.Max(0, w.DottedMinimThreeCrotchets)),
                (new[] { 2, 3, 1, 2 }, Math.Max(0, w.MinimDottedMinimCrotchetMinim)),
                (new[] { 2, 2, 2, 4 }, Math.Max(0, w.ThreeMinimsSemibreve)),
                (new[] { 2, 4, 2, 2 }, Math.Max(0, w.MinimSemibreveTwoMinims)),
                (new[] { 2, 1, 1, 2 }, Math.Max(0, w.MinimTwoCrotchetsMinim)),
                (new[] { 2, 2, 1, 1 }, Math.Max(0, w.TwoMinimsTwoCrotchets)),
                // Ruling C205. A fifth note: the crotchet after a dotted minim.
                (new[] { 2, 2, 2, 3, 1 }, Math.Max(0, w.ThreeMinimsDottedMinim)),
                (new[] { 4, 2, 4, 2 }, Math.Max(0, w.SemibreveMinimSemibreveMinim)),
                (new[] { 4, 2, 2, 3, 1 }, Math.Max(0, w.SemibreveTwoMinimsDottedMinim)),
                (new[] { 4, 2, 3, 1 }, Math.Max(0, w.SemibreveMinimDottedMinimCrotchet)),
                (new[] { 4, 2, 4, 4 }, Math.Max(0, w.SemibreveMinimTwoSemibreves)),
                (new[] { 6, 2, 2, 2 }, Math.Max(0, w.DottedSemibreveThreeMinims)),
            };
        }

        /// <summary>The soggetto's drawn head rhythm, in corpus quarters
        /// (minim 2, semibreve 4), deterministic in (seed, the soggetto's
        /// interval sequence). Tones beyond the pattern's four take minims —
        /// the old "then halves" continuation.</summary>
        public static int[] Draw(long seed, IReadOnlyList<int> soggetto, ImitationProfile? style = null)
        {
            ulong h = unchecked((ulong)seed);
            for (int i = 1; i < soggetto.Count; i++)
                h = Mix(h ^ (ulong)(uint)(soggetto[i] - soggetto[i - 1] + 128));
            h = Mix(h);
            var table = Entries(style ?? PalestrinaCorpusProfiles.Imitation);
            long total = table.Sum(e => (long)e.Weight);
            if (total <= 0) return table[0].Pattern;
            long pick = (long)(h % (ulong)total);
            foreach (var (p, w) in table)
            {
                pick -= w;
                if (pick < 0) return p;
            }
            return table[0].Pattern;
        }

        internal static ulong Mix(ulong z)
        {
            unchecked
            {
                z += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }

    /// <summary>Ruling C72 (2026-08-28, resolving its own calculated-delay
    /// question) building on ruling C71: a soggetto's imitative design — head
    /// RHYTHM, entry LAG, and entry INTERVAL class — is drawn ONCE per
    /// soggetto, JOINTLY. The practice composed soggetto and lag as one act, the
    /// soggetto built to sound well against its own transposition at the
    /// chosen lag; with the pitches corpus-fixed (C70), the joint choice runs
    /// over the dimensions that remain ours: only (rhythm, lag, interval)
    /// combinations in which the soggetto sounds well against itself survive
    /// the draw, and the corpus weights choose among the survivors.
    /// Deterministic in (seed, the soggetto's interval sequence) — the C71
    /// identity invariant: the same soggetto carries the same design at every
    /// point it leads.</summary>
    public sealed record SoggettoImitationDesign(
        int[] HeadRhythm, int LagGivenNotes, int EntryIntervalSemitones, bool AndAHalf = false,
        // Ruling C205: where in the bar the soggetto's first statement begins, drawn with its rhythm;
        // null = the style has one table of rhythms, and the place is drawn for each point.
        bool? AtBarMiddle = null)
    {
        /// <summary>Ruling C205: whether a style has rhythms of their own for the soggetti begun at
        /// the middle of a bar, and so holds a soggetto's note over the bar line.</summary>
        internal static bool HoldsNotesOver(ImitationProfile style) => style.PointEntersAtBarMiddleShare > 0
            && SoggettoHeadRhythms.Entries(style.HeadRhythmWeightsFromBarMiddle).Any(e => e.Weight > 0);

        /// <summary>Ruling C205: the rhythm for this many notes, the ones after it minims.</summary>
        internal static int[] ForNotes(int[] pattern, int count) =>
            Enumerable.Range(0, count).Select(i => i < pattern.Length ? pattern[i] : 2).ToArray();

        /// <summary>Ruling C205: the bars a statement touches, from the one it begins in.</summary>
        internal static int BarsNeeded(int[] pattern, int count, bool atBarMiddle) =>
            (ForNotes(pattern, count).Sum() + (atBarMiddle ? 2 : 0) + 3) / 4;

        /// <summary>The distance between two entries in minims (ruling C203: half a semibreve
        /// more than the whole ones where <paramref name="AndAHalf"/>).</summary>
        public int LagMinims => 2 * LagGivenNotes + (AndAHalf ? 1 : 0);
        // Ruling C202: the weights are the STYLE's (ImitationProfile). The entry lags stand
        // on the semibreve grid, 1 semibreve and up; the interval classes are the
        // unison/octave, the fourth and the fifth, one semitone representative each (the
        // other intervals of the corpus, 14.3% of Palestrina's entries, are excluded — a named
        // limit). BuildEntry realizes the class on the voice's own side of the texture,
        // octave-adjusted to its window.
        // C203: in minims.
        private static (int Lag, int Weight)[] LagsOf(ImitationProfile style) =>
            style.EntryLagWeights.Select((w, i) => (2 * (i + 1), Math.Max(0, w)))
                .Concat(style.PointEntersAtBarMiddleShare > 0
                    ? style.EntryHalfLagWeights.Select((w, i) => (2 * i + 1, Math.Max(0, w))).Where(l => l.Item2 > 0)
                    : Array.Empty<(int, int)>()).ToArray();

        private static (int Semitones, int Weight)[] IntervalsOf(ImitationProfile style) => new[]
        {
            (0, Math.Max(0, style.EntryOctaveWeight)),
            (5, Math.Max(0, style.EntryFourthWeight)),
            (7, Math.Max(0, style.EntryFifthWeight)),
        }.Concat(style.SoggettoDesignsTried > 1
            // C204 nineteenth amendment: and the seconds, thirds, sixths and sevenths, at which close entries sound well.
            ? OtherIntervals.Select(i => (i, Math.Max(0, style.EntryOtherIntervalWeight) / OtherIntervals.Length))
            : Array.Empty<(int, int)>()).ToArray();
        private static readonly int[] OtherIntervals = { 2, 3, 4, 8, 9, 10 };

        private static readonly int[] Consonant = { 0, 3, 4, 7, 8, 9 };

        /// <param name="roomGivenNotes">C72 second amendment (his "I take your
        /// recommendation", 2026-08-28): the given notes available to a
        /// statement before the cadence zone at the SHORTEST point this
        /// soggetto leads in the current form. The drawn rhythm must FIT that
        /// room (all-minim carries four tones on two notes; all-semibreve
        /// needs four), so a soggetto leading a short point draws a rhythm
        /// the point can actually hold. int.MaxValue = unconstrained (tests,
        /// hand-built plans). Within one form the room is one number per
        /// soggetto, so the C71 identity holds; across forms it may differ —
        /// the identity was always per piece.</param>
        /// <param name="opensThePiece">Ruling C205: the soggetto of the piece's first point, which
        /// begins with its bar.</param>
        public static SoggettoImitationDesign Draw(
            long seed, IReadOnlyList<int> soggetto, int[] scale,
            int roomGivenNotes = int.MaxValue, ImitationProfile? style = null, bool opensThePiece = false)
        {
            style ??= PalestrinaCorpusProfiles.Imitation;
            var heads = HoldsNotesOver(style) ? RhythmsAndPlaces(style, soggetto.Count, opensThePiece)
                : SoggettoHeadRhythms.Entries(style).Select(e => (e.Pattern, Weight: (long)e.Weight, AtBarMiddle: (bool?)null)).ToList();
            int Bars(int[] p, bool? middle) => middle is bool m ? BarsNeeded(p, soggetto.Count, m) : NotesNeeded(p, soggetto.Count);
            var lags = LagsOf(style);
            var intervals = IntervalsOf(style);
            // The C71 hash key — the soggetto's own intervals — under this
            // draw's own salt, so the joint draw EXTENDS the identity draw
            // rather than coining a second identity.
            ulong h = unchecked((ulong)seed ^ 0x0C72C72C72C72C72UL);
            for (int i = 1; i < soggetto.Count; i++)
                h = SoggettoHeadRhythms.Mix(h ^ (ulong)(uint)(soggetto[i] - soggetto[i - 1] + 128));
            h = SoggettoHeadRhythms.Mix(h);

            // The constraint LADDER: the full joint fit first; failing that,
            // the elided-anchoring parity rule is dropped (elision then falls
            // to the per-entry plain fallback); then the room fit (a short
            // point loses its statement, longer ones keep theirs); last, the
            // raw corpus weights — the engine's own gates then carry the
            // whole vertical judgment, as they did before C72. Relaxing in
            // order keeps the strongest satisfiable set instead of throwing
            // every constraint away at the first empty rung.
            var rungs = new Func<int[], bool?, int, int, bool>[]
            {
                // C203: first of all, room for a second statement before the cadence.
                (p, m, lag, iv) => style.RoomForASecondStatement
                    && Bars(p, m) + (lag + 1) / 2 <= roomGivenNotes
                    && SoundsWellAtMinims(soggetto, scale, p, lag, iv, elidedParity: true, everyNote: style.SoggettoNotesKeptClear, atBarMiddle: m),
                (p, m, lag, iv) => style.RoomForASecondStatement
                    && Bars(p, m) + (lag + 1) / 2 <= roomGivenNotes
                    && SoundsWellAtMinims(soggetto, scale, p, lag, iv, elidedParity: false, everyNote: style.SoggettoNotesKeptClear, atBarMiddle: m),
                (p, m, lag, iv) => Bars(p, m) <= roomGivenNotes
                    && SoundsWellAtMinims(soggetto, scale, p, lag, iv, elidedParity: true, everyNote: style.SoggettoNotesKeptClear, atBarMiddle: m),
                (p, m, lag, iv) => Bars(p, m) <= roomGivenNotes
                    && SoundsWellAtMinims(soggetto, scale, p, lag, iv, elidedParity: false, everyNote: style.SoggettoNotesKeptClear, atBarMiddle: m),
                (p, m, lag, iv) =>
                    SoundsWellAtMinims(soggetto, scale, p, lag, iv, elidedParity: false, atBarMiddle: m),
                (p, m, lag, iv) => true,
            };
            // C205: the place in the bar is drawn first, at the style's share, then the rhythm and the
            // rest among those that fit there; the other place where none does.
            bool? firstPlace = heads[0].AtBarMiddle is null || opensThePiece ? null
                : (SoggettoHeadRhythms.Mix(h ^ 0x205UL) >> 11) / (double)(1UL << 53) < style.PointEntersAtBarMiddleShare;
            var turns = firstPlace is null ? rungs.Select(r => (Fits: r, Place: (bool?)null))
                : rungs.Take(4).Select(r => (Fits: r, Place: firstPlace)).Concat(rungs.Select(r => (Fits: r, Place: (bool?)null)));
            var everyHead = heads;
            foreach (var (fits, place) in turns)
            {
                heads = place is null ? everyHead : everyHead.Where(e => e.AtBarMiddle == place).ToList();
                // C205: the rhythm by its own weight among those that fit at some distance and interval
                // (drawn together with these, a short rhythm came out twice as often as it should, for
                // it fits at more of them), then the distance and the interval.
                if (everyHead[0].AtBarMiddle is not null)
                {
                    var fitting = heads.Where(e => lags.Any(l => l.Weight > 0 && intervals.Any(i => i.Weight > 0 && fits(e.Pattern, e.AtBarMiddle, l.Lag, i.Semitones)))).ToList();
                    if (fitting.Count == 0) continue;
                    long which = (long)(SoggettoHeadRhythms.Mix(h ^ 0x2050UL) % (ulong)Math.Max(1, fitting.Sum(e => e.Weight)));
                    foreach (var head in fitting)
                    {
                        which -= head.Weight;
                        if (which >= 0) continue;
                        heads = new() { head };
                        break;
                    }
                }
                long total = 0;
                foreach (var (p, pw, m) in heads)
                    foreach (var (lag, lw) in lags)
                        foreach (var (iv, iw) in intervals)
                            if (fits(p, m, lag, iv))
                                total += pw * lw * iw;
                if (total == 0) continue;
                long pick = (long)(h % (ulong)total);
                foreach (var (p, pw, m) in heads)
                    foreach (var (lag, lw) in lags)
                        foreach (var (iv, iw) in intervals)
                        {
                            if (!fits(p, m, lag, iv)) continue;
                            pick -= pw * lw * iw;
                            if (pick < 0) return new SoggettoImitationDesign(p, lag / 2, iv, lag % 2 == 1, m);
                        }
            }
            return new SoggettoImitationDesign(
                everyHead[0].Pattern, 2, 0, AtBarMiddle: everyHead[0].AtBarMiddle); // only where every weight of one kind is 0
        }

        /// <summary>Ruling C205: every rhythm with its place in the bar: the style's share of the
        /// soggetti begins at the middle of a bar, with the rhythms of that place, the others with
        /// the bar, with theirs. A rhythm the bars cannot write from its place is left out.</summary>
        private static List<(int[] Pattern, long Weight, bool? AtBarMiddle)> RhythmsAndPlaces(
            ImitationProfile style, int notes, bool opensThePiece)
        {
            var all = new List<(int[] Pattern, long Weight, bool? AtBarMiddle)>();
            double fromMiddle = opensThePiece ? 0 : Math.Clamp(style.PointEntersAtBarMiddleShare, 0, 1);
            foreach (var (table, middle, share) in new[]
                { (style.HeadRhythmWeights, false, 1 - fromMiddle), (style.HeadRhythmWeightsFromBarMiddle, true, fromMiddle) })
            {
                var written = SoggettoHeadRhythms.Entries(table)
                    .Where(e => e.Weight > 0 && ImitationPlanner.CanBeWritten(ForNotes(e.Pattern, notes), middle)).ToList();
                double sum = written.Sum(e => (double)e.Weight);
                foreach (var (pattern, weight) in written)
                    if (share > 0) all.Add((pattern, (long)Math.Round(1e6 * share * weight / sum), middle));
            }
            if (all.Count == 0) all.Add((new[] { 2, 2, 2, 2 }, 1, false));
            return all;
        }

        /// <summary>How many given notes a statement of
        /// <paramref name="toneCount"/> tones consumes on the pattern — the
        /// StatementLayout walk: a semibreve takes a note, minims go two per
        /// note, a trailing odd minim takes a note's first half.</summary>
        internal static int NotesNeeded(int[] pattern, int toneCount)
        {
            if (HasCrotchets(pattern))
                return (Enumerable.Range(0, toneCount).Sum(i => i < pattern.Length ? pattern[i] : 2) + 3) / 4;
            int notes = 0, halfFilled = 0;
            for (int i = 0; i < toneCount; i++)
            {
                int dur = i < pattern.Length ? pattern[i] : 2;
                if (dur >= 4 && halfFilled == 0) notes++;
                else
                {
                    halfFilled++;
                    if (halfFilled == 2) { notes++; halfFilled = 0; }
                }
            }
            return notes + (halfFilled == 1 ? 1 : 0);
        }

        /// <summary>Whether the soggetto, stated on the pattern's rhythm,
        /// sounds acceptably against its own transposition entering at the
        /// lag: every attack either statement makes on a STRONG position (a
        /// semibreve boundary) while the other statement holds a tone must be
        /// consonant with that tone — the same interval classes the planner's
        /// own verification and the engine's categorical gate use. Pure
        /// arithmetic on the quarter grid. An interval class the mode's scale
        /// cannot realize from the soggetto's first tone is infeasible
        /// outright.</summary>
        internal static bool SoundsWellAgainstItself(
            IReadOnlyList<int> soggetto, int[] scale,
            int[] pattern, int lagGivenNotes, int intervalSemitones,
            bool elidedParity = true, bool everyNote = false)
            => SoundsWellAtMinims(soggetto, scale, pattern, 2 * lagGivenNotes, intervalSemitones, elidedParity, everyNote);

        /// <summary>Ruling C203: whether a rhythm holds dotted minims and crotchets, and so is
        /// laid bar by bar (the whole note and two halves of the other rhythms are not).</summary>
        internal static bool HasCrotchets(int[] pattern) => pattern.Any(q => q is 1 or 3);

        /// <summary>Whether a rhythm can begin only at a bar's middle, or only with a bar: begun
        /// at the other place, one of its notes would be held over a bar line, which no
        /// prescribed bar rhythm writes.</summary>
        internal static bool OnlyFromBarMiddle(int[] pattern) => HeldOverALine(pattern, 0);
        internal static bool OnlyFromBarStart(int[] pattern) => HeldOverALine(pattern, 2);
        private static bool HeldOverALine(int[] pattern, int from)
        {
            int at = from;
            foreach (int q in pattern)
            {
                if (at % 4 + q > 4) return true;
                at += q;
            }
            return false;
        }

        /// <summary>The same with the lag in minims (ruling C203).</summary>
        private static bool SoundsWellAtMinims(
            IReadOnlyList<int> soggetto, int[] scale,
            int[] pattern, int lagMinims, int intervalSemitones,
            bool elidedParity = true, bool everyNote = false, bool? atBarMiddle = null)
        {
            int n = soggetto.Count;
            // C203: a crotchet is reached and left by step or on the same pitch; the entries of a
            // rhythm with crotchets stand whole bars apart.
            // (C205: where notes are held over the bar line, any that can be written from there.)
            if (atBarMiddle is bool from) { if (lagMinims % 2 == 1 && !ImitationPlanner.CanBeWritten(ForNotes(pattern, n), !from)) return false; }
            else if (everyNote && lagMinims % 2 == 1 && (OnlyFromBarMiddle(pattern) || OnlyFromBarStart(pattern))) return false;
            if (HasCrotchets(pattern))
            {
                for (int i = 1; i < n; i++)
                    if (Math.Abs(soggetto[i] - soggetto[i - 1]) > 2
                        && ((i < pattern.Length && pattern[i] == 1) || (i - 1 < pattern.Length && pattern[i - 1] == 1))) return false;
            }

            // The soggetto's own LEAPS must land on STRONG attacks under this
            // pattern: the florid grammar enters a weak minim by step, so a
            // pattern that puts a leap's arrival mid-note truncates the
            // statement at plan time. Part of the joint fit — the rhythm is
            // chosen FOR this soggetto's contour. Transposition-invariant (a
            // degree step stays a step, a degree leap stays a leap).
            {
                int at = 0;
                for (int i = 0; i < n; i++)
                {
                    if (!everyNote && i > 0 && Math.Abs(soggetto[i] - soggetto[i - 1]) > 2
                        && at % 4 != 0)
                        return false;
                    at += i < pattern.Length ? pattern[i] : 2;
                }
            }

            // The same leap rule on the ELIDED anchoring (C72 second
            // amendment): an eliding leader's head tone moves to the seam
            // minim and the body re-anchors at the phrase start — a pattern
            // opening with a minim shifts every later position's parity. A
            // design that survives BOTH anchorings elides without falling to
            // the plain-entry fallback. Dropped on the ladder's second rung
            // (elision degrades gracefully; the statement itself must not).
            if (elidedParity && !everyNote)
            {
                int at = 0; // the body grid: tone 1 stands at the phrase start
                for (int i = 1; i < n; i++)
                {
                    if (i >= 2 && Math.Abs(soggetto[i] - soggetto[i - 1]) > 2
                        && at % 4 != 0)
                        return false;
                    at += i < pattern.Length ? pattern[i] : 2;
                }
            }

            // The transposed statement, by degree arithmetic on the mode's
            // scale (the tonal answer, exactly as BuildEntry realizes it).
            int[] follower = new int[n];
            if (intervalSemitones == 0)
            {
                for (int i = 0; i < n; i++) follower[i] = soggetto[i];
            }
            else
            {
                int s = scale.Length;
                int baseDeg = ImitationPlanner.DegreeOf(soggetto[0], scale);
                int offset = int.MinValue;
                for (int d = 1; d < 2 * s && offset == int.MinValue; d++)
                    foreach (int cand in new[] { d, -d })
                        if (ImitationPlanner.PitchOfDegree(baseDeg + cand, scale) - soggetto[0]
                            == intervalSemitones)
                        { offset = cand; break; }
                if (offset == int.MinValue) return false;
                for (int i = 0; i < n; i++)
                    follower[i] = ImitationPlanner.PitchOfDegree(
                        ImitationPlanner.DegreeOf(soggetto[i], scale) + offset, scale);
            }

            // Attack times and spans in quarters; tones beyond the pattern's
            // four take minims (the C71 continuation).
            var starts = new int[n];
            var ends = new int[n];
            int t = 0;
            for (int i = 0; i < n; i++)
            {
                starts[i] = t;
                t += i < pattern.Length ? pattern[i] : 2;
                ends[i] = t;
            }
            int shift = lagMinims * 2;

            bool ClashesAt(int attackTime, int attackPitch, int[] other, int otherShift)
            {
                if (attackTime % 4 != 0 && !everyNote) return false; // weak: the grammar's to judge
                for (int j = 0; j < n; j++)
                {
                    int os = starts[j] + otherShift, oe = ends[j] + otherShift;
                    if (os > attackTime || oe <= attackTime) continue;
                    int iv = Math.Abs(attackPitch - other[j]) % 12;
                    if (Array.IndexOf(Consonant, iv) < 0) return true;
                }
                return false;
            }
            int[] leader = new int[n];
            for (int i = 0; i < n; i++) leader[i] = soggetto[i];
            for (int i = 0; i < n; i++)
            {
                if (ClashesAt(starts[i] + shift, follower[i], leader, 0)) return false;
                if (ClashesAt(starts[i], leader[i], follower, shift)) return false;
            }
            // C203: nor fifths, octaves or unisons in a row between the statement and its answer.
            if (everyNote)
                for (int i = 1; i < n; i++)
                    for (int j = 1; j < n; j++)
                        if (starts[i] == starts[j] + shift && ends[i - 1] == starts[i]
                            && Math.Sign(leader[i] - leader[i - 1]) is int way && way != 0
                            && way == Math.Sign(follower[j] - follower[j - 1])
                            && Math.Abs(leader[i - 1] - follower[j - 1]) % 12 is int apart && apart is 0 or 7
                            && Math.Abs(leader[i] - follower[j]) % 12 == apart) return false;
            return true;
        }
    }

    /// <summary>Builds the per-phrase imitation plans (deterministic; the seed
    /// parameter feeds exactly one graded choice, the C71 soggetto-rhythm
    /// draw — every other decision is forced).</summary>
    /// <summary>Ruling C107 (2026-11-03, his "As always, the question is which
    /// better fits the corpus?"): the rest a following voice takes just before
    /// its entry. In the corpus a voice waiting for its entry is still singing
    /// the previous material and rests only briefly before it enters, so the
    /// voices rest IN TURN (four-voice movements: four voices sounding 49% of
    /// the time, three 38%, one alone 1.8%); the C20 delay as silence from the
    /// point's start made ours rest TOGETHER (all four 67%, three 6%, one alone
    /// 20%, 82% of that one-voice time a leader stating alone while every
    /// follower waited).</summary>
    public static class EntryRests
    {
        // Ruling C202: the weights are the STYLE's (ImitationProfile.RestBeforeEntryWeights,
        // where Palestrina's counts and their source stand), by the piece's voice count:
        // index 0 = a rest of up to one minim, index 23 = twenty-four minims or more.

        /// <summary>The rest in MINIMS (1 or more) before one entry, for a
        /// voice whose entry stands <paramref name="delayGivenNotes"/> after its
        /// point's first given note (two minims each). The draw is CONDITIONED
        /// on fitting the delay — the rest cannot begin before the point's
        /// first given note, whose earlier notes the previous point's cadence
        /// owns. Deterministic in (seed, phrase, slot).</summary>
        public static int Draw(long seed, int phrase, int slot, int delayGivenNotes, int voiceCount, ImitationProfile? style = null)
            => DrawUpTo(seed, phrase, slot, 2 * delayGivenNotes, voiceCount, style);

        /// <summary>The same with the longest rest there is room for given in minims.</summary>
        public static int DrawUpTo(long seed, int phrase, int slot, int mostMinims, int voiceCount, ImitationProfile? style = null)
        {
            if (mostMinims <= 0) return 0;
            int[] table = (style ?? PalestrinaCorpusProfiles.Imitation).RestBeforeEntryWeights.For(voiceCount);
            int top = Math.Min(mostMinims, table.Length);
            long total = 0;
            for (int r = 0; r < top; r++) total += table[r];
            if (total <= 0) return 1;
            ulong z = unchecked((ulong)seed + 0x9E3779B97F4A7C15UL * (ulong)(phrase * 64 + slot + 1) + 0xC107UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            double roll = (z >> 11) * (1.0 / (1UL << 53)) * total;
            for (int r = 0; r < top; r++)
            {
                roll -= table[r];
                if (roll < 0) return r + 1;
            }
            return top;
        }
    }

    /// <summary>Ruling C108 (2026-11-03, his "yes." to planning each point
    /// with the corpus's number of entries and no pairing): how many voices
    /// state the soggetto in one point. Our points planned an entry for every
    /// voice, the late ones paired where the room ran out, so 41% of entries
    /// shared their moment with an earlier one and the followers rested
    /// together; the corpus's four-voice points have two voices stating the
    /// soggetto 52% of the time, three 25%, all four 23%, and 2.5% of their
    /// entries share a moment with another.</summary>
    public static class EntryCounts
    {
        // Ruling C202: the weights are the STYLE's (ImitationProfile.VoicesStatingWeights,
        // where Palestrina's counts and their source stand), by the piece's voice count;
        // index 0 = two voices.

        /// <summary>How many voices state the soggetto in one point (2 or
        /// more, at most <paramref name="available"/>), drawn from the corpus
        /// for <paramref name="voiceCount"/> voices. Deterministic in (seed,
        /// phrase).</summary>
        public static int Draw(long seed, int phrase, int voiceCount, int available, ImitationProfile? style = null)
        {
            if (available <= 2) return available;
            int[] table = (style ?? PalestrinaCorpusProfiles.Imitation).VoicesStatingWeights.For(voiceCount);
            int top = Math.Min(available - 1, table.Length);   // index top-1 = top+1 voices
            long total = 0;
            for (int i = 0; i < top; i++) total += table[i];
            if (total <= 0) return available;
            ulong z = unchecked((ulong)seed + 0x9E3779B97F4A7C15UL * (ulong)(phrase + 1) + 0xC108UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            double roll = (z >> 11) * (1.0 / (1UL << 53)) * total;
            // The table's last row is "every voice" — so in a texture of more
            // voices than the table holds, it means all of them.
            for (int i = 0; i < top; i++)
            {
                roll -= table[i];
                if (roll < 0) return i == table.Length - 1 ? available : i + 2;
            }
            return top == table.Length ? available : top + 1;
        }
    }

    /// <summary>Ruling C110 (2026-11-03, his "yes." to spacing the followers
    /// as Palestrina's are): the gap before each entry of a point, drawn from
    /// the corpus by how many voices state the soggetto and by the entry's
    /// place. One gap per soggetto (C71/C72) spaced every follower alike, at a
    /// median of three to four notes; his four-voice points open with a short
    /// gap and widen — medians 2, 4, 4 semibreves.</summary>
    public static class EntryGaps
    {
        // Ruling C202: NOT a style value. The table is Palestrina's and is read only with
        // FormPlannerOptions.CorpusPointSpans, off as shipped and on no screen; its 238
        // figures would stand in the Style Library doing nothing. If that option is ever put
        // in force the table must first become the style's: LassusStyleTests then fails and
        // names "distances between entries by voices".
        // [CORPUS] The gap before entry k + 1 (index 0 = one semibreve … 6 =
        // seven), whole semibreves rounded, from imitation_entries.csv's §9
        // clusters with voices counted as PARTS (the Rank column), by the
        // movement's part count, then by voices stating (2 to all), then by k.
        // Simultaneous entries are left out (C108: no pairing); gaps of eight
        // semibreves or more, the analyzer's open-ended last class, are left
        // out (a named limit — the C72 table stopped at six).
        private static readonly int[][][] ThreeParts =
        {
            new[] { new[] { 10, 11, 16, 18, 7, 5, 10 } },
            new[] { new[] { 58, 28, 32, 41, 7, 7, 1 }, new[] { 8, 21, 27, 38, 30, 23, 14 } },
        };
        private static readonly int[][][] FourParts =
        {
            new[] { new[] { 246, 199, 187, 138, 91, 99, 51 } },
            new[] { new[] { 118, 105, 110, 104, 58, 51, 21 }, new[] { 86, 107, 87, 91, 71, 54, 40 } },
            new[] { new[] { 217, 153, 106, 83, 46, 36, 28 }, new[] { 96, 109, 116, 113, 82, 73, 47 },
                    new[] { 96, 104, 110, 101, 78, 69, 40 } },
        };
        private static readonly int[][][] FiveParts =
        {
            new[] { new[] { 135, 123, 125, 128, 101, 149, 61 } },
            new[] { new[] { 91, 81, 73, 80, 65, 33, 29 }, new[] { 70, 63, 74, 74, 65, 55, 26 } },
            new[] { new[] { 90, 72, 63, 45, 25, 18, 10 }, new[] { 48, 56, 50, 60, 45, 37, 26 },
                    new[] { 62, 54, 48, 47, 39, 38, 12 } },
            new[] { new[] { 116, 70, 53, 34, 15, 15, 9 }, new[] { 62, 69, 60, 60, 40, 31, 8 },
                    new[] { 65, 41, 56, 52, 43, 32, 16 }, new[] { 53, 41, 48, 62, 26, 36, 20 } },
        };
        private static readonly int[][][] SixParts =
        {
            new[] { new[] { 89, 83, 70, 97, 66, 55, 44 } },
            new[] { new[] { 61, 41, 42, 42, 22, 17, 11 }, new[] { 49, 25, 49, 50, 17, 25, 12 } },
            new[] { new[] { 42, 17, 21, 18, 10, 13, 7 }, new[] { 12, 20, 29, 22, 22, 12, 9 },
                    new[] { 26, 11, 21, 19, 12, 10, 10 } },
            new[] { new[] { 27, 29, 22, 13, 4, 8, 3 }, new[] { 21, 22, 21, 14, 13, 17, 3 },
                    new[] { 22, 14, 20, 21, 10, 12, 7 }, new[] { 23, 15, 13, 15, 11, 13, 4 } },
            new[] { new[] { 40, 24, 12, 10, 5, 1, 3 }, new[] { 26, 22, 14, 10, 7, 13, 4 },
                    new[] { 16, 23, 10, 16, 11, 12, 7 }, new[] { 21, 18, 13, 16, 14, 11, 2 },
                    new[] { 18, 14, 11, 13, 12, 4, 3 } },
        };

        /// <summary>The gap in semibreves (1 to 7) before entry
        /// <paramref name="k"/> + 1 of a point where
        /// <paramref name="voicesStating"/> of <paramref name="voiceCount"/>
        /// voices state the soggetto. The draw is CONDITIONED on
        /// <paramref name="fits"/> — the soggetto sounding well against itself
        /// at that gap (C72's test) — and falls back to the whole table when
        /// no gap passes. Deterministic in (seed, point, k).</summary>
        public static int Draw(long seed, int point, int voiceCount, int voicesStating, int k, Func<int, bool>? fits = null)
        {
            PalestrinaValueReads.Note("distances between entries by voices");
            var byCount = voiceCount <= 3 ? ThreeParts
                : voiceCount == 4 ? FourParts
                : voiceCount == 5 ? FiveParts
                : SixParts;
            var byPlace = byCount[Math.Clamp(voicesStating, 2, byCount.Length + 1) - 2];
            int[] table = byPlace[Math.Clamp(k, 1, byPlace.Length) - 1];
            ulong z = unchecked((ulong)seed + 0x9E3779B97F4A7C15UL * (ulong)(point * 16 + k + 1) + 0xC110UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            double unit = (z >> 11) * (1.0 / (1UL << 53));
            foreach (bool conditioned in new[] { true, false })
            {
                if (conditioned && fits is null) continue;
                long total = 0;
                for (int g = 0; g < table.Length; g++)
                    if (!conditioned || fits!(g + 1)) total += table[g];
                if (total <= 0) continue;
                double roll = unit * total;
                for (int g = 0; g < table.Length; g++)
                {
                    if (conditioned && !fits!(g + 1)) continue;
                    roll -= table[g];
                    if (roll < 0) return g + 1;
                }
                for (int g = table.Length - 1; g >= 0; g--)
                    if (!conditioned || fits!(g + 1)) return g + 1;
            }
            return 1;
        }
    }

    public static class ImitationPlanner
    {
        /// <summary>Probe (C120 first amendment's diagnosis): true = where the side
        /// rule is lifted, a soggetto tone is still not planned in unison with the
        /// sounding chant. Per thread; false in production.</summary>
        [ThreadStatic]
        internal static bool ProbePlannedUnisonRefused;

        /// <summary>Probe (2026-11-14, the chant-led plan; test program only): true =
        /// the given line is read as SOUNDING the soggetto at each point's start (the
        /// frame there holds the sounding melody's own notes), so no free voice states
        /// it with the melody; the others answer, or one pre-states. Per thread.</summary>
        [ThreadStatic]
        internal static bool ProbeChantIsAnEntry;

        private static readonly long Semibreve =
            checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);

        // Ruling C72: the phrase floor at an ELIDED boundary — the computed
        // geometric bound (leader elides at the seam; its statement head must
        // clear the cadence zone of a five-given-note phrase), [DESIGNER]
        // computed, not corpus-measured. Non-elided phrases keep the user's
        // MinPhraseGivenNotes.
        private const int ElidedMinPhraseGivenNotes = 5;

        /// <summary>Test switch (C139 trace, 2026-11-17): true = a cantizans planned with
        /// a suspension is still a candidate to begin the next point inside the close.</summary>
        internal static bool ProbeSuspendedCantizansMayElide;

        /// <param name="cantusSounds">True for Stage 1 (the retained cantus:
        /// the chant states the soggetto and the free voices answer); false for
        /// Stage 2 (rulings C17/C21, the dissolved cantus: the chant is a
        /// silent scaffold, the LEADER makes the first statement at the phrase
        /// start, and planned tones are verified against the other entries'
        /// pins instead of against the chant).</param>
        /// <param name="cantusVoice">Rulings C23/C24: the cantus voice's role,
        /// or null when the texture has no composed cantus voice. Its slot
        /// stands in the chant's place — when it leads, it states each
        /// phrase's soggetto (at the PRIME when so restricted), pre-stating in
        /// the phrase breath where the breath exists, and the other florid
        /// slots follow at the successive delays, their entry order rotating
        /// phrase by phrase; when leadership is freed, it takes its place in
        /// the ordinary rotation. Requires the Stage 2 scaffold
        /// (<paramref name="cantusSounds"/> false).</param>
        /// <param name="cadencePlans">Ruling C72: the cadence plans, read at
        /// ELIDED boundaries only — the voice that elides into the previous
        /// point's close must carry no role in that point's cadence plan,
        /// because it sings through the cadence. Null keeps every boundary's
        /// eliding-voice choice uncoordinated (hand-built plans, tests).</param>
        /// <param name="pointLayout">Ruling C109: the form's grouping of phrases
        /// into points. A phrase that continues a point takes no point of its
        /// own; the point's entries are laid out over all its phrases, clear
        /// only of its LAST phrase's cadence zone, with the form's drawn
        /// number of voices and soggetto design. Null = every phrase is its
        /// own point (the chant-clocked frame, tests).</param>
        public static IReadOnlyList<ImitationPlanEntry> Plan(
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            ModeContext mode,
            ImitationPlannerOptions options,
            long seed,
            bool cantusSounds = true,
            CantusVoiceRole? cantusVoice = null,
            IReadOnlyList<CadencePlanEntry>? cadencePlans = null,
            ImitationPointLayout? pointLayout = null,
            bool cantusSideFree = false,
            // Ruling C202: the style's figures (null = Palestrina's).
            ImitationProfile? style = null,
            // Ruling C203: every phrase a point of its own whose late statements run on through
            // its cadence (ImitationProfile.StatementsRunPastTheCadence). Read where no
            // <paramref name="pointLayout"/> is given.
            bool statementsRunPastTheCadence = false,
            // Ruling C208: each phrase's soggetto, note for note, as the piece's plan names it
            // (null, or no entry for a phrase: its first given notes, as many as the options say).
            // The given line of a plan holds one note a bar, and past a soggetto cut shorter only
            // the mode's final: the soggetto is not read from it.
            IReadOnlyList<IReadOnlyList<int>?>? soggetti = null,
            // Ruling C204 thirty-first amendment: how many voices begin the piece, and when the others come in.
            PieceOpening.Places? openingPlaces = null)
        {
            if (cf is null) throw new ArgumentNullException(nameof(cf));
            if (phrases is null) throw new ArgumentNullException(nameof(phrases));
            if (freeSlots is null) throw new ArgumentNullException(nameof(freeSlots));
            if (!options.PlanImitation || cf.Count == 0) return Array.Empty<ImitationPlanEntry>();
            style ??= PalestrinaCorpusProfiles.Imitation;
            EveryNoteJudged = style.SoggettoNotesKeptClear;
            // Probe (2026-11-14): the sounding melody is itself one entry of each point.
            if (ProbeChantIsAnEntry) cantusSounds = true;

            // Degree arithmetic needs the mode's own scale; an unconstrained
            // mode (empty collection) has no degrees to transpose on.
            if (mode.PitchClasses.IsDefaultOrEmpty) return Array.Empty<ImitationPlanEntry>();
            int[] scale = mode.PitchClasses
                .Select(pc => ((pc % 12) + 12) % 12).Distinct().OrderBy(x => x).ToArray();
            if (scale.Length < 5) return Array.Empty<ImitationPlanEntry>();
            // C203: where the mode has a note in two forms (B natural and B flat), a soggetto is
            // carried to another pitch on the scale with the form it sings itself, B natural
            // where it sings neither: on a scale with both, a step came out as a semitone from
            // the one form to the other, which the search refuses.
            int[] wholeScale = scale;
            int[] ScaleOf(IReadOnlyList<int> sung)
            {
                if (!style.SoggettoNotesKeptClear || wholeScale.Length != 8) return wholeScale;
                for (int i = 0; i < 8; i++)
                {
                    int low = wholeScale[i], high = wholeScale[(i + 1) % 8], above = wholeScale[(i + 2) % 8], below = wholeScale[(i + 7) % 8];
                    if ((high - low + 12) % 12 != 1 || (above - high + 12) % 12 != 1 || (low - below + 12) % 12 != 1) continue;
                    bool singsLow = sung.Any(t => ((t % 12) + 12) % 12 == low), singsHigh = sung.Any(t => ((t % 12) + 12) % 12 == high);
                    if (singsLow && singsHigh) return wholeScale;
                    return wholeScale.Where(pc => pc != (singsLow ? high : low)).ToArray();
                }
                return wholeScale;
            }

            // Stage 1 plans FLORID voices only: the entry shapes (an opening
            // long, then halves) are the florid vocabulary's; a species voice
            // keeps its rhythm contract untouched (C10-11).
            var floridSlots = Enumerable.Range(0, freeSlots.Count)
                .Where(i => freeSlots[i].Species == SpeciesLevel.Florid)
                .OrderByDescending(i =>
                    (freeSlots[i].Window.Lowest + freeSlots[i].Window.Highest) / 2.0)
                .ToList();
            if (floridSlots.Count == 0) return Array.Empty<ImitationPlanEntry>();

            int PhraseOf(long start)
            {
                int p = 0;
                for (int i = 0; i < phrases.Count; i++)
                    if (phrases[i].Start <= (ulong)start) p = i; else break;
                return p;
            }
            int phraseCount = Math.Max(1, phrases.Count);
            var phraseOf = new int[cf.Count];
            for (int g = 0; g < cf.Count; g++) phraseOf[g] = PhraseOf(cf[g].StartChronons);
            var firstOf = new int[phraseCount];
            var lastOf = new int[phraseCount];
            for (int p = 0; p < phraseCount; p++) { firstOf[p] = -1; lastOf[p] = -1; }
            for (int g = 0; g < cf.Count; g++)
            {
                if (firstOf[phraseOf[g]] < 0) firstOf[phraseOf[g]] = g;
                lastOf[phraseOf[g]] = g;
            }

            // One preparation for both passes below. Ruling C72 (boundary
            // treatment): a one-semibreve gap before the phrase is the
            // C46/C15 breath (Form B territory); NO gap — the phrases abut —
            // is an ELIDED boundary: the free-fabric emitter drew elision
            // there, and this point's leader enters DURING the previous
            // point's closing semibreve, as the practice does. Elision needs
            // the close to be exactly one semibreve (the emitter guarantees
            // it wherever it elides), so the entry lands on a clean minim;
            // chant-clocked frames always carry the breath and never reach
            // this. The floor: at an elided boundary the entry region
            // straddles the seam, so the old 8-note floor's geometry no
            // longer binds — the computed bound is what a leader eliding at
            // the seam needs ([DESIGNER]; the corpus's median point is 5
            // semibreves); a non-elided phrase keeps the user's floor. The
            // soggetto: the phrase head's sounding tones, truncated at the
            // first tone outside the mode's scale (a union-inflected tone
            // has no single degree to transpose on).
            // C182: the phrase whose first given note is g follows a full stop of the line.
            bool AfterAFullStop(int g) => options.PointsAfterFullStops && g > 0 && g < cf.Count
                && ChantDivisions.EndsWithAFullStop(cf[g - 1], cf[g]);

            bool TryPrepare(int p, out int gFirstP, out int gLastP,
                out bool breathP, out bool elideP, out List<int> soggettoP)
            {
                gFirstP = firstOf[p]; gLastP = lastOf[p];
                breathP = false; elideP = false; soggettoP = new List<int>();
                // C109: a phrase continuing a point is part of that point —
                // the point runs to its last phrase's close.
                if (pointLayout is not null)
                {
                    if (pointLayout.Continues(p)) return false;
                    int lastPhrase = pointLayout.LastPhraseOfPoint(p);
                    if (lastPhrase < phraseCount && lastOf[lastPhrase] >= 0) gLastP = lastOf[lastPhrase];
                }
                int pointIndex = pointLayout is not null && p < pointLayout.PointOfPhrase.Count
                    ? pointLayout.PointOfPhrase[p] : p;
                if (!options.EveryPhrase && pointIndex % 2 == 1) return false;
                if (gFirstP < 0) return false;                int given = gLastP - gFirstP + 1;
                if (gFirstP > 0)
                {
                    long gap = cf[gFirstP].StartChronons
                        - (cf[gFirstP - 1].StartChronons + cf[gFirstP - 1].LengthChronons);
                    breathP = gap == Semibreve;
                    elideP = !cantusSounds && gap == 0
                        && cf[gFirstP - 1].LengthChronons == Semibreve;
                }
                // Ruling C182 (an experiment, off as shipped): after a full stop of the
                // plan's line the silent bar is no breath to state a soggetto in, and the
                // section takes a point at the shorter floor (it is a bar shorter than the
                // melody's section).
                bool afterStopP = AfterAFullStop(gFirstP);
                if (afterStopP) breathP = false;
                // C203 first amendment: the piece's first section takes a point at that floor too.
                bool opensP = gFirstP == 0 && !cantusSounds && style.StatementsAfterARestShare > 0;
                int floorP = elideP || afterStopP || opensP
                    ? Math.Min(options.MinPhraseGivenNotes, ElidedMinPhraseGivenNotes)
                    : options.MinPhraseGivenNotes;
                if (given < floorP) return false;
                var tones = soggetti is not null && p < soggetti.Count && soggetti[p] is { Count: > 0 } named ? named
                    : cf.Skip(gFirstP).Take(Math.Min(Math.Max(2, options.SoggettoToneCount), given)).Select(e => e.Pitch).ToList();
                foreach (int pitch in tones)
                {
                    if (Array.IndexOf(scale, ((pitch % 12) + 12) % 12) < 0) break;
                    soggettoP.Add(pitch);
                }
                return soggettoP.Count >= 2;
            }
            // C203: the sections that take the soggetto of the section before, and the section
            // it was first stated in.
            var carriedOn = new List<int>?[phraseCount];
            var soggettoFrom = new int[phraseCount];
            if (style.SoggettoCarriedOnShare > 0 && !cantusSounds)
            {
                List<int>? standing = null;
                int standingFrom = -1;
                var waiting = new List<int>();
                for (int p = 0; p < phraseCount; p++)
                {
                    if (!TryPrepare(p, out int gF, out _, out _, out _, out var own)) continue;
                    // First amendment: nor is a head with two leaps one after the other the same way
                    // made a soggetto (Palestrina's phrases in imitation: 2 in 100). Where no other stands
                    // yet, at the piece's beginning, the section takes the next one that has no such leaps.
                    bool leapsTwice = style.StatementsMovedToAnotherPitch && LeapsTwiceOneWay(own);
                    if (standing is not null && (LineEndingClosePlanner.Roll(seed, gF, 0, 0x203) < style.SoggettoCarriedOnShare
                        || leapsTwice))
                    {
                        carriedOn[p] = standing;
                        soggettoFrom[p] = standingFrom;
                    }
                    else if (leapsTwice) waiting.Add(p);
                    else
                    {
                        standing = own;
                        standingFrom = gF;
                        foreach (int before in waiting)
                        {
                            carriedOn[before] = own;
                            soggettoFrom[before] = gF;
                        }
                        waiting.Clear();
                    }
                }
            }
            static string KeyOf(List<int> s) => string.Join(",",
                Enumerable.Range(1, s.Count - 1).Select(i => s[i] - s[i - 1]));

            // C72 second amendment (the room pass): each soggetto's design
            // must FIT the shortest point it leads in this form — the room is
            // the given notes before that point's cadence zone — so the draw
            // runs once per soggetto at the minimum room, and every point the
            // soggetto leads states the same realizable rhythm (C71).
            var roomOf = new Dictionary<string, int>();
            var soggettoRepOf = new Dictionary<string, List<int>>();
            for (int p = 0; p < phraseCount; p++)
            {
                if (!TryPrepare(p, out int gF, out int gL, out _, out _, out var subj))
                    continue;
                subj = carriedOn[p] ?? subj;
                string sig = KeyOf(subj);
                // C109: the form drew each point's length to hold its entries
                // under the design it drew unconstrained, so the planner's own
                // draw (used only where the form supplied none) is unconstrained
                // too and agrees with it.
                int room = pointLayout is not null ? int.MaxValue : (gL - 2) - gF;
                if (!roomOf.TryGetValue(sig, out int held) || room < held) roomOf[sig] = room;
                if (!soggettoRepOf.ContainsKey(sig)) soggettoRepOf[sig] = subj;
            }
            var designOf = new Dictionary<string, SoggettoImitationDesign>();
            string? openingSoggetto = TryPrepare(0, out _, out _, out _, out _, out var opening) ? KeyOf(carriedOn[0] ?? opening) : null;
            foreach (var (sig, room) in roomOf)
                designOf[sig] = SoggettoImitationDesign.Draw(
                    seed, soggettoRepOf[sig], ScaleOf(soggettoRepOf[sig]), room, style,
                    opensThePiece: sig == openingSoggetto);

            var plans = new List<ImitationPlanEntry>();
            int? lastNoteBefore = null;   // C203: the first note of the last statement of the section before
            // C109: statements a point's last entries carry past its close
            // into the next point — per slot, the last given note they pin,
            // and their tones' spans.
            var carriedUntil = new Dictionary<int, int>();
            var carriedSpans = new List<(long Start, long End, int Pitch)>();
            // C204 nineteenth amendment: a point laid again with another design of its soggetto.
            int designTried = 0, bestDesign = 0, mostStating = -1;
            bool designSettled = false;
            for (int p = 0; p < phraseCount; p++)
            {
                OwnRhythmInForce = false;
                OpeningJudgesEveryTone = false;
                if (!TryPrepare(p, out int gFirst, out int gLast,
                    out bool breath, out bool elide, out var soggetto))
                    continue;
                // Ruling C224 stage 2: a section in which every voice that could state is held silent has no point.
                if (EngagedVoices.SilentGivens is not null && floridSlots.All(s => EngagedVoices.IsSilentIn(s, gFirst, Math.Min(gLast, gFirst + 3))))
                    continue;
                int givenCount = gLast - gFirst + 1;
                soggetto = carriedOn[p] ?? soggetto;
                int soggettoSource = carriedOn[p] is null ? -1 : soggettoFrom[p];
                int[] soggettoScale = ScaleOf(soggetto);

                // C109: the voices still stating the PREVIOUS point's soggetto
                // here — its last entries carry their statements past its
                // close, as the corpus's points overlap the next one.
                var busyUntil = new Dictionary<int, int>();
                var carriedUntilBefore = carriedUntil.ToList();
                var carriedSpansBefore = carriedSpans.ToList();
                foreach (var (carrier, until) in carriedUntil)
                    if (until >= gFirst) busyUntil[carrier] = until;
                var carriedHere = busyUntil.Count > 0
                    ? carriedSpans.ToList() : new List<(long Start, long End, int Pitch)>();
                carriedUntil.Clear();
                carriedSpans.Clear();
                // C109: may this point's last entries carry their statements
                // past its close? Only where the next point abuts it (an
                // elided boundary — a breath would cut the statement), and
                // then no further than the next point's own closing zone.
                int gLastExt = gLast;
                if (pointLayout is not null)
                {
                    int nextPhrase = pointLayout.LastPhraseOfPoint(p) + 1;
                    if (nextPhrase < phraseCount && firstOf[nextPhrase] >= 0
                        && cf[firstOf[nextPhrase]].StartChronons
                           == cf[gLast].StartChronons + cf[gLast].LengthChronons)
                    {
                        int nextLastPhrase = pointLayout.LastPhraseOfPoint(nextPhrase);
                        if (nextLastPhrase < phraseCount && lastOf[nextLastPhrase] > gLast)
                            gLastExt = lastOf[nextLastPhrase];
                    }
                }
                else if (statementsRunPastTheCadence && p + 1 < phraseCount && firstOf[p + 1] >= 0 && lastOf[p + 1] > gLast
                    && cf[firstOf[p + 1]].StartChronons == cf[gLast].StartChronons + cf[gLast].LengthChronons)
                    gLastExt = lastOf[p + 1];
                bool carries = gLastExt > gLast;

                // Rulings C71 + C72: the soggetto's one imitative design —
                // rhythm, lag, and entry-interval class drawn JOINTLY, keyed
                // by its own intervals and fitted to the shortest point it
                // leads — every entry of this point (and any other point this
                // soggetto leads) states the rhythm, and the followers space
                // themselves at the drawn lag.
                var design = designOf[KeyOf(soggetto)];
                int layoutPoint = pointLayout is not null && p < pointLayout.PointOfPhrase.Count
                    ? pointLayout.PointOfPhrase[p] : -1;
                if (layoutPoint >= 0 && layoutPoint < pointLayout!.Designs.Count
                    && pointLayout.Designs[layoutPoint] is { } formDesign)
                    design = formDesign;
                if (designTried > 0)
                {
                    var other = SoggettoImitationDesign.Draw(unchecked(seed + designTried * 7919L * 104729L), soggetto, soggettoScale,
                        roomOf[KeyOf(soggetto)], style);
                    // A soggetto stated before keeps its rhythm.
                    design = carriedOn[p] is null ? other
                        : design with { LagGivenNotes = other.LagGivenNotes, AndAHalf = other.AndAHalf, EntryIntervalSemitones = other.EntryIntervalSemitones };
                }
                int[] headRhythm = design.HeadRhythm;
                // Ruling C194 second part: where the plan was cut from a melody, the soggetto
                // is stated in the melody's own note lengths.
                OwnRhythmInForce = OwnSoggettoRhythms is { } ownRhythms && p < ownRhythms.Count
                    && ownRhythms[p] is { Length: > 0 };
                if (OwnRhythmInForce) headRhythm = OwnSoggettoRhythms![p]!;
                bool exactPlaces = style.PointEntersAtBarMiddleShare > 0 && !cantusSounds && !(options.PreImitation && breath) && !OwnRhythmInForce;
                bool triesDesigns = style.SoggettoDesignsTried > 1 && exactPlaces && gFirst > 0;
                // A rhythm of the middle of the bar opens no piece: its first point has even minims.
                // So has a point whose entries are not laid to the half bar (the chant sounds, or a
                // voice states the soggetto before it), where the drawn rhythm has crotchets.
                // (C205: a style that holds a soggetto's notes over the bar line drew the place with
                // the rhythm. Its rhythms are written where each given note fills a bar; over given
                // notes of another length the soggetto has even minims.)
                bool eachFillsABar = Enumerable.Range(gFirst, gLast - gFirst).All(g => cf[g].LengthChronons == Semibreve);
                bool held = exactPlaces && design.AtBarMiddle is not null && eachFillsABar;
                if (held && p == 0 && !CanBeWritten(SoggettoImitationDesign.ForNotes(headRhythm, soggetto.Count), atBarMiddle: false)
                    || exactPlaces && design.AtBarMiddle is not null && !eachFillsABar
                    || !held && !OwnRhythmInForce && (exactPlaces ? p == 0 && SoggettoImitationDesign.OnlyFromBarMiddle(headRhythm)
                        : SoggettoImitationDesign.HasCrotchets(headRhythm) || SoggettoImitationDesign.OnlyFromBarMiddle(headRhythm)))
                    headRhythm = new[] { 2, 2, 2, 2 };
                // The opening's soggetto, in a later section: from the middle at the style's share, where its notes can stand there.
                bool fromBarMiddle = held ? p > 0 && (KeyOf(soggetto) != openingSoggetto ? design.AtBarMiddle == true
                        : LineEndingClosePlanner.Roll(seed, gFirst, 1, 0x203) < style.PointEntersAtBarMiddleShare
                            && CanBeWritten(SoggettoImitationDesign.ForNotes(headRhythm, soggetto.Count), atBarMiddle: true))
                    : exactPlaces && SoggettoImitationDesign.OnlyFromBarMiddle(headRhythm);
                bool fromBarStart = held ? !fromBarMiddle
                    : exactPlaces && !fromBarMiddle && SoggettoImitationDesign.OnlyFromBarStart(headRhythm);
                if (exactPlaces && (held || SoggettoImitationDesign.HasCrotchets(headRhythm)))
                {
                    int[] drawnRhythm = headRhythm;
                    headRhythm = Enumerable.Range(0, soggetto.Count).Select(i => i < drawnRhythm.Length ? drawnRhythm[i] : 2).ToArray();
                }
                // C205: over a cadence the soggetto's first note is a minim, struck on the second half
                // of the cadence's last bar, and its second note stands on the bar line after it.
                int[]? overTheCadence = null;
                if (held && headRhythm[0] is 2 or 4)
                {
                    int[] itsFirstAMinim = headRhythm.Select((quarters, i) => i == 0 ? 2 : quarters).ToArray();
                    if (CanBeWritten(itsFirstAMinim, atBarMiddle: true)) overTheCadence = itsFirstAMinim;
                }
                if (fromBarStart && overTheCadence is null) elide = false;   // each entry begins with its bar

                // Form B needs the ruled phrase breath: exactly one silent
                // semibreve between the previous phrase's last tone and this
                // phrase's first (C12/C15) — computed above with the C72
                // elision detection. Any other gap shape falls back to the
                // chant leading (Form A) for this phrase.
                bool preImitate = options.PreImitation && breath;
                // Probe (2026-11-14, his "yes, let's try that"): the melody's place in
                // the order is drawn per point — a voice sings the soggetto ahead of it
                // in about half the points, and the melody leads in the others.
                if (ProbeChantIsAnEntry
                    && ((ulong)unchecked(seed * 2654435761L + (p + 1) * 40503L) >> 7) % 2 == 0)
                    preImitate = false;

                // Entry order alternates the leading register phrase by phrase
                // (corpus [R]); delays are successive multiples of the
                // entry-delay value. With pre-imitation the leader stands in
                // the breath and the chant itself is the answer at the phrase
                // start; the remaining voices follow inside the phrase.
                // Without it every free voice follows the chant.
                // The florid slots rotate their entry order phrase by phrase;
                // a composed cantus voice (the free-fabric mode) takes its
                // place in the rotation like any other slot (C125 retired its
                // C24 standing leadership).
                int leaderPos = (p + designTried) % floridSlots.Count;
                int cadenceZoneStart = gLast - 2; // the cadence plan's zone
                // C203: the notes this section's cadence has planned, which a statement that
                // runs through it must agree with, and the voices that make it.
                var ownCadence = statementsRunPastTheCadence ? cadencePlans?.FirstOrDefault(c => c.Phrase == p && !c.LineEnding) : null;
                int PartInTheCadence(int slot) => ownCadence?.Voices.FirstOrDefault(v => v.Slot == slot) is not { } part ? 0
                    : part.Role == CadenceRole.Altizans ? 1 : 2;
                var pointOrder = new List<int>();
                for (int i = 0; i < floridSlots.Count; i++)
                    pointOrder.Add(floridSlots[(leaderPos + i) % floridSlots.Count]);
                // C109: a voice still stating the previous soggetto enters last,
                // if at all — after its statement ends.
                if (busyUntil.Count > 0)
                {
                    var stillStating = pointOrder.Where(busyUntil.ContainsKey).ToList();
                    pointOrder.RemoveAll(busyUntil.ContainsKey);
                    pointOrder.AddRange(stillStating);
                }
                // Ruling C224 stage 2: a voice held silent where this section's entries stand (its
                // first four given notes) states nothing in it; the order of the entries is that
                // of the engaged voices, and a voice that comes in with the section, after rests
                // the user set, states first.
                int voicesComingIn = 0;
                if (EngagedVoices.SilentGivens is not null)
                {
                    pointOrder.RemoveAll(s => EngagedVoices.IsSilentIn(s, gFirst, Math.Min(gLast, gFirst + 3)));
                    var comingIn = pointOrder.Where(s => gFirst > 0 && EngagedVoices.IsSilent(s, gFirst - 1)).ToList();
                    if (comingIn.Count > 0)
                    {
                        pointOrder.RemoveAll(comingIn.Contains);
                        pointOrder.InsertRange(0, comingIn);
                        voicesComingIn = comingIn.Count;
                    }
                    EngagedVoices.ProbeTrace?.Invoke($"section {p + 1}: given notes {gFirst} to {gLast}, order of the engaged voices {string.Join(",", pointOrder)}, coming in {voicesComingIn}");
                }

                // C72: the eliding voice sings ON through the previous
                // point's cadence — the practice's RESTRUCK close: it strikes
                // its own arrival tone on the close's first minim and leaves
                // it for the soggetto head on the second (the composer opens
                // its cadence-plan close to TwoNotes, ElidedCloseRewriter).
                // Not every role can do that: the BASS holds the final's
                // fundament through the close, and a SUSPENSION is still
                // resolving into it — neither may leave. Preference: a voice
                // with no closing role at all, then the completing Altizans,
                // then a suspension-free Cantizans.
                // ISS-209 repair 1 (2026-08-30): the eliding voice's OWN
                // planned closing tone. The seam tests judged the head against
                // `cf[gFirst - 1].Pitch` — the SCAFFOLD's given note — but what
                // sounds under the head, and what the head is reached from, is
                // the voice's re-struck close, which the cadence plan pins.
                // The scaffold tone is the right reference for neither test.
                int? ClosePitchOf(CadencePlanEntry? cadence, int slot)
                {
                    var vp = cadence?.Voices.FirstOrDefault(v => v.Slot == slot);
                    if (vp is null) return null;
                    foreach (var pin in vp.Pins)
                        if (pin.ClosingTone) return pin.Pitch;
                    // No pin is marked as the close (a role that only
                    // approaches): the last pin standing on the closing given
                    // note is the tone the voice is on when the seam arrives.
                    int? last = null;
                    foreach (var pin in vp.Pins)
                        if (pin.GivenIndex == gFirst - 1) last = pin.Pitch;
                    return last;
                }

                // The eliding voice's candidates, in cadence-role priority
                // order; the first that can actually carry the head keeps the
                // elision (ISS-209 repair 1).
                var elideCandidates = new List<int>();
                if (elide && cadencePlans is not null)
                {
                    var previousCadence = cadencePlans.FirstOrDefault(c => c.Phrase == p - 1);
                    int ElidePriority(int slot)
                    {
                        var role = previousCadence?.Voices.FirstOrDefault(v => v.Slot == slot);
                        return role is null ? 0
                            : role.Role == CadenceRole.Altizans ? 1
                            : role.Role == CadenceRole.Cantizans
                                && (role.Device != CadenceDevice.Suspension || ProbeSuspendedCantizansMayElide) ? 2
                            : int.MaxValue;
                    }
                    // ISS-209 repair 1, his ruling of 2026-08-30: EVERY
                    // eligible voice is a candidate, in priority order, not
                    // just the best-priority one. When the chosen voice
                    // cannot leap from its own close into the soggetto head,
                    // the elision passes to the next eligible voice instead
                    // of collapsing to a plain entry — the measured elision
                    // rate (42.7% of boundaries) already stands below the
                    // corpus's 53.4%, so an overlap is not to be spent
                    // where another voice can carry it.
                    elideCandidates = pointOrder
                        .Select(slotIndex => (Slot: slotIndex, Priority: ElidePriority(slotIndex)))
                        .Where(x => x.Priority != int.MaxValue)
                        .OrderBy(x => x.Priority)
                        .Select(x => x.Slot)
                        .ToList();
                    if (elideCandidates.Count == 0) elide = false;
                    // C224 stage 2: nor can a voice that is held silent at that close: it comes in
                    // with the section and has no tone there to leave.
                    if (EngagedVoices.SilentGivens is not null)
                    {
                        elideCandidates.RemoveAll(s => EngagedVoices.IsSilent(s, gFirst - 1));
                        if (elideCandidates.Count == 0) elide = false;
                    }
                    // C109: a voice still stating the previous soggetto cannot
                    // elide into its close.
                    if (busyUntil.Count > 0)
                    {
                        elideCandidates.RemoveAll(busyUntil.ContainsKey);
                        if (elideCandidates.Count == 0) elide = false;
                    }
                }

                // C203: a point whose voices enter at the middle of a bar. The voice that begins
                // over the cadence before is one with no part in that cadence, so that it can
                // rest before it; where there is none, the first voice enters in the bar after.
                bool atBarMiddle = exactPlaces && p > 0 && !fromBarStart
                    && (fromBarMiddle || LineEndingClosePlanner.Roll(seed, gFirst, 1, 0x203) < style.PointEntersAtBarMiddleShare);
                if (atBarMiddle && elide)
                {
                    var before = cadencePlans?.FirstOrDefault(c => c.Phrase == p - 1);
                    elideCandidates.RemoveAll(s => before?.Voices.Any(v => v.Slot == s && (v.Pins.Count > 0 || v.Shapes.Count > 0)) == true);
                    if (elideCandidates.Count == 0) elide = false;
                }

                // The given note at which a voice's own part of this section's cadence begins; a
                // voice with none, or one that only fills the chord, is free into the next section.
                int FreeUntil(int slot)
                {
                    if (ownCadence is null || !carries) return cadenceZoneStart;
                    if (PartInTheCadence(slot) <= 1) return gLastExt - 2;
                    var part = ownCadence.Voices.First(v => v.Slot == slot);
                    int first = gLast;
                    foreach (var pin in part.Pins) first = Math.Min(first, pin.GivenIndex);
                    foreach (var sh in part.Shapes) first = Math.Min(first, sh.GivenIndex);
                    return Math.Max(cadenceZoneStart, first);
                }

                var entries = new List<ImitationEntry>();
                // Ruling C108: how many voices state the soggetto in this
                // point, from the corpus; the voices past that number sing on
                // freely. With the retained cantus (Stage 1) the chant's own
                // statement is one of them.
                int voicesStating = options.CorpusEntryCount
                    // (C224 stage 2: of the voices engaged in the section.)
                    ? Math.Max(1, EntryCounts.Draw(seed, p, EngagedVoices.CountIn(freeSlots.Count, gFirst, Math.Min(gLast, gFirst + 3)) + (cantusSounds ? 1 : 0),
                          pointOrder.Count + (cantusSounds ? 1 : 0), style) - (cantusSounds ? 1 : 0))
                    : pointOrder.Count;
                // C109: the form drew the number with the point's length.
                if (layoutPoint >= 0 && layoutPoint < pointLayout!.VoicesStating.Count
                    && pointLayout.VoicesStating[layoutPoint] > 0)
                    voicesStating = Math.Min(pointOrder.Count, pointLayout.VoicesStating[layoutPoint]);
                // C224 stage 2: every voice that comes in with the section is among those that state.
                if (voicesComingIn > voicesStating) voicesStating = voicesComingIn;
                // C203 first amendment: every voice opens the piece with the soggetto, as in half of
                // Palestrina's 499 four-voice movements (a voice's first phrase is in imitation at
                // 69 in 100); the voices that make the section's cadence state it first, the
                // others through the cadence and after it.
                bool opensThePiece = exactPlaces && gFirst == 0 && plans.Count == 0 && style.StatementsAfterARestShare > 0;
                if (opensThePiece)
                {
                    voicesStating = pointOrder.Count;
                    var makeTheCadence = pointOrder.Where(s => PartInTheCadence(s) > 1).ToList();
                    pointOrder.RemoveAll(makeTheCadence.Contains);
                    pointOrder.InsertRange(0, makeTheCadence);
                    // C204 thirty-first amendment: the voice drawn to begin the piece alone is tried first; no
                    // more voices answer than come in later.
                    if (openingPlaces is not null)
                    {
                        if (pointOrder.Remove(openingPlaces.FirstVoice)) pointOrder.Insert(0, openingPlaces.FirstVoice);
                        voicesStating = Math.Min(pointOrder.Count, 1 + openingPlaces.Minims.Count);
                    }
                }
                // Ruling C195 (2026-12-20, his "use that voice, moving slowly, as a preparation
                // for something ... as other voices come in"; then "yes, build the opening that
                // way"): where bars stand empty before a given melody, the piece's first point
                // is an opening as Palestrina's are. Every generated voice states the soggetto,
                // the first alone, the second a fifth away after one bar or two, the third later
                // (never later than two bars before the melody, nor more than four bars after
                // the second); the melody's own entry follows them.
                int[]? openingBars = null;
                if (BarsBeforeTheGivenMelody >= LeastBarsOfAnOpening && gFirst == 0 && plans.Count == 0
                    && !cantusSounds && !elide)
                {
                    int lead = BarsBeforeTheGivenMelody;
                    // The bars a slow statement fills.
                    int statementBars = Math.Max(1, (headRhythm.Take(soggetto.Count).Sum() + 3) / 4);
                    voicesStating = pointOrder.Count;
                    // Which voice begins, and how far apart the entries stand, are tried in
                    // turn: the first order and distances at which every voice can state the
                    // whole soggetto, each of its tones consonant with the tones the voices
                    // before it state at the same time; where none can, the one that keeps the
                    // most tones. The orders: from the highest voice down, from the lowest up.
                    // The distances: the second voice one bar after the first, then two, then
                    // three; the last voice as late as still ends before the melody enters,
                    // then earlier, then later.
                    OpeningJudgesEveryTone = true;
                    var downward = pointOrder.ToList();
                    var upward = pointOrder.AsEnumerable().Reverse().ToList();
                    List<int>? bestOrder = null; int[]? bestBars = null; int bestTones = -1;
                    // Ruling C222 (2026-12-31): the last voice's statement runs no further than one
                    // measure into the melody. Measured on a melody that begins in crotchets, soggetti
                    // of 4 to 8 notes, 5 to 9 empty measures, 12 seeds each: with the last statement two
                    // measures or more into the melody 7 of 8 cases were never written at the first
                    // attempt (about a minute lost, then the first voice alone stated); with one measure
                    // or less all 9 were. Where no distances keep to that, they are tried without it.
                    foreach (bool lastStatementKeptOutOfTheMelody in ProbeOpeningStatementsMayRunIntoTheMelody ? new[] { false } : new[] { true, false })
                    {
                    if (bestOrder is not null) break;
                    foreach (var order in new[] { downward, upward })
                        for (int second = 1; second <= Math.Min(3, lead - 1); second++)
                        {
                            int latest = Math.Max(second + 1, lead - statementBars);
                            var thirds = new List<int> { latest };
                            for (int b = latest - 1; b > second; b--) thirds.Add(b);
                            for (int b = latest + 1; b < lead; b++) thirds.Add(b);
                            foreach (int third in order.Count > 2 ? thirds : new List<int> { second })
                            {
                                if (lastStatementKeptOutOfTheMelody
                                    && third + Math.Max(0, order.Count - 3) + statementBars > lead + 1) continue;
                                int[] bars = Enumerable.Range(0, order.Count)
                                    .Select(i => i == 0 ? 0 : i == 1 ? second : third + (i - 2)).ToArray();
                                var stated = new List<(long Start, long End, int Pitch)>();
                                int tones = 0;
                                for (int i = 0; i < order.Count; i++)
                                {
                                    var trial = BuildEntry(
                                        cf, freeSlots[order[i]].In(p), order[i], soggetto, headRhythm, soggettoScale, gFirst, gLastExt,
                                        gFirst + bars[i], leads: false, cantusSounds, stated,
                                        preferredInterval: i == 1 ? 7 : 0, cantusSideFree: cantusSideFree);
                                    if (trial is null) continue;
                                    tones += trial.Pins.Count;
                                    AddPinSpans(trial, cf, stated);
                                }
                                if (tones > bestTones) { bestTones = tones; bestOrder = order; bestBars = bars; }
                            }
                        }
                    }
                    if (bestOrder is not null)
                    {
                        pointOrder.Clear();
                        pointOrder.AddRange(bestOrder);
                        openingBars = bestBars;
                        Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"C195, the opening before the melody ({lead} measures): the voices enter in measures "
                            + string.Join(", ", bestBars!.Select(b => b + 1))
                            + $"; {bestTones} of {soggetto.Count * bestOrder.Count} soggetto notes can be stated together.");
                    }
                    else OpeningJudgesEveryTone = false;
                }
                // Stage 2 cross-entry verification: the spans of every tone the
                // ACCEPTED entries of this point have pinned so far, so a later
                // entry's strong tones can be checked against what will sound.
                var earlierPins = new List<(long Start, long End, int Pitch)>();
                int followerNumber = 1;
                int lastFollowerEntry = -1;
                // ISS-209 repair 1: the point is laid out once per eliding
                // candidate. A candidate that cannot carry the head hands the
                // elision to the next one and the layout starts over; when the
                // last one fails, the point is laid out with no elision at all
                // and the existing plain-entry path stands.
                int elideCandidate = 0;
                int? nextNoteBefore = null;
                bool restartPoint;
                do
                {
                restartPoint = false;
                entries.Clear();
                earlierPins.Clear();
                // C109: the statements carried in from the previous point
                // sound against this point's entries too.
                earlierPins.AddRange(carriedHere);
                followerNumber = 1;
                lastFollowerEntry = -1;
                int? lastFirstNote = null;
                int lastPlace = 0;   // C203: the last statement's place, in minims from the section's start
                int openingPlacesUsed = 0;
                int skippedStating = 0;
                bool elidesThisPass = elide && elideCandidate < elideCandidates.Count;
                if (elidesThisPass)
                {
                    int elidingSlot = elideCandidates[elideCandidate];
                    int at = pointOrder.IndexOf(elidingSlot);
                    if (at > 0)
                    {
                        pointOrder.RemoveAt(at);
                        pointOrder.Insert(0, elidingSlot);
                    }
                }
                for (int i = 0; i < pointOrder.Count; i++)
                {
                    // C108: the voices past the drawn number sing on freely.
                    if (i - skippedStating >= voicesStating) break;
                    // C203: a voice whose statement will run through the cadence is one that has no
                    // part in it, or the voice that only fills the chord.
                    if (ownCadence is not null && carries && i > 0 && !exactPlaces)
                    {
                        int next = gFirst + followerNumber * Math.Max(1, design.LagGivenNotes);
                        if (next + SoggettoImitationDesign.NotesNeeded(headRhythm, soggetto.Count) > cadenceZoneStart)
                        {
                            int free = Enumerable.Range(i, pointOrder.Count - i).OrderBy(k => PartInTheCadence(pointOrder[k])).ThenBy(k => k).First();
                            if (PartInTheCadence(pointOrder[free]) > 1) break;
                            int chosen = pointOrder[free];
                            pointOrder.RemoveAt(free);
                            pointOrder.Insert(i, chosen);
                        }
                    }
                    // C203: where the places of the entries are drawn to the half bar, the next
                    // statement is laid here: at the soggetto's own distance after the one before
                    // it, by the first voice that can state it there; failing that a little later
                    // or earlier. Where no voice can, the point has no more statements.
                    ImitationEntry? laid = null;
                    int? answered = i == 0 ? (carriedOn[p] is null ? null : lastNoteBefore) : lastFirstNote;
                    if (exactPlaces && i == 0 && !elidesThisPass && openingBars is null)
                    {
                        // The first statement: by the first voice in the order that can state the
                        // whole soggetto; of a soggetto carried on, at an interval drawn from the
                        // last statement of the section before.
                        // C204 nineteenth amendment: where none can at the section's start, up to four bars later.
                        for (int later = 0; later <= (triesDesigns ? 4 : 0) && laid is null; later++)
                        // C204 thirty-second amendment: a voice that begins the piece, on the degree drawn for it first.
                        foreach (int? interval in carriedOn[p] is not null && lastNoteBefore is not null
                            ? IntervalsInTurn(seed, gFirst, 0, style).Select(iv => (int?)iv).Append(null).ToArray() : new int?[] { null })
                            for (int k = 0; k < pointOrder.Count && laid is null; k++)
                            {
                                int voice = pointOrder[k];
                                if (busyUntil.TryGetValue(voice, out int statingTo) && (later == 0 || gFirst + later <= statingTo)) continue;
                                if (later > 0 && gFirst + later + SoggettoImitationDesign.BarsNeeded(headRhythm, soggetto.Count, atBarMiddle) > FreeUntil(voice)) continue;
                                ImitationEntry? Trial(int? firstPitchClass) => BuildEntry(
                                    cf, freeSlots[voice].In(p), voice, soggetto, headRhythm, soggettoScale, gFirst, gLastExt,
                                    gFirst + later, leads: false, cantusSounds, earlierPins,
                                    preferredInterval: design.EntryIntervalSemitones,
                                    cantusSideFree: cantusSideFree, atBarMiddle: atBarMiddle, sourceFirst: soggettoSource,
                                    answering: interval is null ? null : lastNoteBefore, interval: interval ?? 0, heldOver: held, firstPitchClass: firstPitchClass);
                                var trial = opensThePiece && openingPlaces?.FirstNotes?.Of(voice, begins: later == 0) is int sought ? Trial(sought) : null;
                                if (trial is null || trial.Pins.Count < soggetto.Count) trial = Trial(null);
                                if (trial is null || trial.Pins.Count < soggetto.Count) continue;
                                laid = trial;
                                pointOrder.RemoveAt(k);
                                pointOrder.Insert(0, voice);
                            }
                    }
                    else if (exactPlaces && i > 0 && openingBars is null)
                    {
                        // The answer's rhythm: at the style's share its first note alone is changed,
                        // a semibreve for the soggetto's minim or the reverse; what follows stands
                        // in the bar as it did.
                        bool changedFirst = headRhythm[0] is 2 or 4
                            && LineEndingClosePlanner.Roll(seed, gFirst, 16 + i, 0x203) < style.AnswerFirstNoteChangedShare;
                        IReadOnlyList<int> distances = style.EntryDistanceDrawnForEachAnswer && !opensThePiece
                            // With the first half of the designs the drawn distance is kept to.
                            ? DistancesInTurn(seed, gFirst, i, style).Take(2 * designTried < style.SoggettoDesignsTried - 1 ? 1 : int.MaxValue).ToArray()
                            // C204 thirty-first amendment: the answers of a piece drawn to open so, at the places drawn
                            // for it in turn, or as near them as a third of the time; a voice that can answer at none
                            // comes in without the soggetto.
                            : opensThePiece && openingPlaces is { } drawn
                                ? drawn.Minims.Skip(openingPlacesUsed).SelectMany(place => PlacesTried.Where(moved => 3 * Math.Abs(moved) <= place).Select(moved => place + moved - lastPlace))
                                    .Where(after => after > 0).Distinct().ToArray()
                            : (opensThePiece ? PlacesTriedAtTheOpening : PlacesTried).Select(moved => Math.Max(1, design.LagMinims) + moved).ToArray();
                        foreach (bool change in changedFirst ? ChangedThenNot : NotChanged)
                        {
                            int[] answerRhythm = change ? headRhythm.Select((q, n) => n > 0 ? q : 6 - q).ToArray() : headRhythm;
                            bool onlyOdd = change ? answerRhythm[0] == 2 : fromBarMiddle;
                            bool onlyEven = change ? answerRhythm[0] == 4 : fromBarStart;
                            // C205: from either place where its notes can be written there; with the
                            // first note changed, from the place the soggetto did not begin at.
                            if (held) (onlyOdd, onlyEven) = (change && !fromBarMiddle, change && fromBarMiddle);
                            foreach (int distance in distances)
                            // C204 thirty-second amendment: at each place, first by a voice that can begin on the degree drawn for it.
                            foreach (bool onItsDegree in opensThePiece && openingPlaces?.FirstNotes is not null ? OnItsDegreeThenNot : NotChanged)
                            foreach (int interval in IntervalsInTurn(seed, gFirst, i, style))
                            {
                                int at = lastPlace + distance;
                                bool middle = (at & 1) == 1;
                                if (at <= lastPlace || at < 0 || laid is not null || (onlyOdd && !middle) || (onlyEven && middle)) continue;
                                if (held && !CanBeWritten(answerRhythm, middle)) continue;
                                int bar = gFirst + (at >> 1);
                                int needed = held ? SoggettoImitationDesign.BarsNeeded(answerRhythm, soggetto.Count, middle) : middle
                                    ? 1 + SoggettoImitationDesign.NotesNeeded(answerRhythm.Skip(1).ToArray(), soggetto.Count - 1)
                                    : SoggettoImitationDesign.NotesNeeded(answerRhythm, soggetto.Count);
                                for (int k = i; k < pointOrder.Count && laid is null; k++)
                                {
                                    int voice = pointOrder[k];
                                    if (busyUntil.TryGetValue(voice, out int statingTo) && bar <= statingTo) continue;
                                    int freeUntil = FreeUntil(voice);
                                    if (bar + needed > freeUntil) continue;
                                    int? firstPitchClass = onItsDegree ? openingPlaces!.FirstNotes!.Of(voice, begins: false) : null;
                                    if (onItsDegree && firstPitchClass is null) continue;
                                    var trial = BuildEntry(
                                        cf, freeSlots[voice].In(p), voice, soggetto, answerRhythm, soggettoScale, gFirst, freeUntil + 2,
                                        bar, leads: false, cantusSounds,
                                        ownCadence is not null && bar + needed > cadenceZoneStart
                                            ? earlierPins.Concat(CadenceSpansOf(ownCadence, voice, cf, cadenceZoneStart, gLast)).ToList() : earlierPins,
                                        preferredInterval: design.EntryIntervalSemitones,
                                        cantusSideFree: cantusSideFree, atBarMiddle: middle, sourceFirst: soggettoSource,
                                        answering: lastFirstNote, interval: interval, heldOver: held, firstPitchClass: firstPitchClass);
                                    if (trial is null || trial.Pins.Count < soggetto.Count) continue;
                                    laid = trial;
                                    lastPlace = at;
                                    lastFirstNote = FirstNoteOf(trial);
                                    pointOrder.RemoveAt(k);
                                    pointOrder.Insert(i, voice);
                                    if (opensThePiece && openingPlaces is not null)
                                        openingPlacesUsed = 1 + Enumerable.Range(openingPlacesUsed, openingPlaces.Minims.Count - openingPlacesUsed)
                                            .OrderBy(n => Math.Abs(openingPlaces.Minims[n] - at)).First();
                                }
                            }
                        }
                        if (laid is null) break;
                    }
                    int slot = pointOrder[i];
                    int followerBefore = followerNumber, lastFollowerBefore = lastFollowerEntry;
                    bool leads = i == 0 && preImitate;
                    // C72: the point's first voice elides at an elided
                    // boundary — its head tone pins INTO the previous close.
                    bool elidesHere = i == 0 && elidesThisPass;
                    // Stage 1: only a pre-stating leader begins at the phrase
                    // start — every other voice answers the CHANT'S statement
                    // at a delay. Stage 2 (no chant statement): the leader
                    // makes the first statement at the phrase start itself.
                    int entryGiven;
                    // Ruling C195: before a given melody the voices come in one after another,
                    // the first alone, each at its own bar (OpeningEntryBars).
                    if (laid is not null) entryGiven = laid.EntryGivenIndex;
                    else if (openingBars is not null)
                    {
                        entryGiven = gFirst + openingBars[Math.Min(i, openingBars.Length - 1)];
                        lastFollowerEntry = entryGiven;
                    }
                    else if (leads || (i == 0 && !cantusSounds))
                        entryGiven = gFirst;
                    else
                    {
                        // C72: the followers space themselves at the soggetto's
                        // JOINTLY DRAWN lag (the fixed drawer value is
                        // superseded). A short point CLAMPS the lag so its
                        // first follower still clears the cadence zone — the
                        // soggetto's home lag is unchanged everywhere else
                        // (the C71 identity is per soggetto, the clamp per
                        // point).
                        int lag = Math.Min(Math.Max(1, design.LagGivenNotes),
                            Math.Max(1, cadenceZoneStart - gFirst - 1));
                        entryGiven = gFirst + followerNumber * lag
                            // C203: whole bars after the first voice, which entered over the cadence.
                            - (atBarMiddle && elidesThisPass ? 1 : 0);
                        // C110: the form drew each follower's own gap from the
                        // corpus — a short first gap, wider ones after.
                        if (layoutPoint >= 0 && pointLayout!.EntryGaps is { } allGaps
                            && layoutPoint < allGaps.Count && allGaps[layoutPoint] is { Count: > 0 } gaps)
                        {
                            int sum = 0;
                            for (int f = 0; f < followerNumber; f++)
                                sum += Math.Max(1, gaps[Math.Min(f, gaps.Count - 1)]);
                            entryGiven = gFirst + sum;
                        }
                        // ISS-133 repair 4 (C34 item 1): when the phrase has
                        // no room for a further staggered delay before the
                        // cadence zone, the voice enters PAIRED with the
                        // previous follower — the corpus's real economy for
                        // tight room — instead of the delay shrinking or the
                        // entry dying in the cadence-zone check.
                        // C108 retires the pairing by default: a follower with
                        // no room before the cadence zone does not enter, and
                        // neither do the ones after it — they sing on freely
                        // (the corpus: 2.5% of entries share a moment).
                        // C109: where the statement may carry past the
                        // point's close, a follower may BEGIN as late as the
                        // point's last note.
                        int entryLimit = carries ? gLast + 1 : cadenceZoneStart;
                        if (entryGiven >= entryLimit && lastFollowerEntry >= 0)
                        {
                            if (options.CorpusEntryCount) break;
                            entryGiven = lastFollowerEntry;
                        }
                        else
                            followerNumber++;
                        lastFollowerEntry = entryGiven;
                    }
                    // C109: a voice still stating the previous point's soggetto
                    // cannot enter before that statement ends; it gives up
                    // its place in the staggering and sings on.
                    if (busyUntil.TryGetValue(slot, out int stillStatingTo) && entryGiven <= stillStatingTo)
                    {
                        followerNumber = followerBefore;
                        lastFollowerEntry = lastFollowerBefore;
                        skippedStating++;
                        continue;
                    }
                    // C180 sixth amendment (an experiment, 0 as shipped): the eliding voice
                    // states its soggetto one bar earlier, its head sounding over the
                    // cadence's last bar but one. Where that statement cannot be laid
                    // (a tone dissonant with the cadence's own, too few legal tones), the
                    // entry is laid as before.
                    ImitationEntry? early = null;
                    // C205: the soggetto's own rhythm where it begins at the middle of a bar, then
                    // the one with a minim for its first note.
                    int[][] rhythmsOverTheCadence =
                        overTheCadence is null || overTheCadence[0] == headRhythm[0] ? new[] { headRhythm }
                        : atBarMiddle ? new[] { headRhythm, overTheCadence } : new[] { overTheCadence };
                    if (elidesHere && !cantusSounds && gFirst >= 3
                        && options.ElidingEntryBeginsBeforeTheArrivalShare > 0
                        && cadencePlans?.FirstOrDefault(c => c.Phrase == p - 1 && !c.LineEnding)
                            is { Grade: CadenceGrade.Full } cadenceBefore
                        && cadenceBefore.Voices.FirstOrDefault(v => v.Slot == slot)
                            is null or { Role: CadenceRole.Altizans }
                        && LineEndingClosePlanner.Roll(seed, gFirst, 0, 0x186) < options.ElidingEntryBeginsBeforeTheArrivalShare)
                    {
                        var cadenceSpans = CadenceSpansOf(cadenceBefore, slot, cf, gFirst - 2, gFirst - 1);
                        int? leadingTone = cadenceBefore.Voices
                            .Where(v => v.Role == CadenceRole.Cantizans)
                            .SelectMany(v => v.Pins).Where(pin => pin.GivenIndex == gFirst - 2)
                            .Select(pin => (int?)pin.Pitch).LastOrDefault();
                        foreach (int[] rhythm in rhythmsOverTheCadence)
                        {
                            early = BuildEntry(
                                cf, freeSlots[slot].In(p), slot, soggetto, rhythm, soggettoScale, gFirst, gLastExt,
                                entryGiven, leads,
                                cantusSounds, earlierPins.Concat(cadenceSpans).ToList(),
                                preferredInterval: design.EntryIntervalSemitones,
                                elide: true,
                                cantusSideFree: cantusSideFree,
                                barsEarly: 1, headAgainst: cadenceSpans, headNotOnPitchClassOf: leadingTone, heldOver: held);
                            if (early is not null && early.Pins.Any(pin => pin.GivenIndex == gFirst - 2)) break;
                            early = null;
                        }
                    }
                    ImitationEntry? EntryOf(int[] rhythm) => BuildEntry(
                        cf, freeSlots[slot].In(p), slot, soggetto, rhythm, soggettoScale, gFirst, gLastExt,
                        entryGiven, leads,
                        cantusSounds, ownCadence is not null && carries
                            ? earlierPins.Concat(CadenceSpansOf(ownCadence, slot, cf, cadenceZoneStart, gLast)).ToList() : earlierPins,
                        // C195: the opening's second voice answers at the fifth.
                        preferredInterval: openingBars is not null ? (i == 1 ? 7 : 0) : design.EntryIntervalSemitones,
                        elide: elidesHere,
                        elideAgainst: elidesHere
                            ? ClosePitchOf(cadencePlans?.FirstOrDefault(c => c.Phrase == p - 1), slot)
                              ?? cf[gFirst - 1].Pitch
                            : null,
                        cantusSideFree: cantusSideFree,
                        atBarMiddle: atBarMiddle && !elidesHere, sourceFirst: soggettoSource, heldOver: held);
                    var entry = laid ?? early;
                    if (entry is null)
                        foreach (int[] rhythm in elidesHere ? rhythmsOverTheCadence : new[] { headRhythm })
                        {
                            entry = EntryOf(rhythm);
                            if (entry is null || entry.Pins.Any(pin => pin.GivenIndex == gFirst - 1) && (!held || entry.Pins.Count == soggetto.Count)) break;
                        }
                    // C208: the opening stated by its first voice alone: the others are silent until
                    // their own bars, as before, and enter with notes of their own.
                    if (openingBars is not null && i > 0 && OpeningStatedByTheFirstVoiceAlone && entry is not null)
                        entry = entry with
                        {
                            BreathTones = Array.Empty<BreathTone>(),
                            Shapes = Array.Empty<PlannedShape>(),
                            Pins = Array.Empty<PlannedPitch>(),
                        };
                    // C205: over a cadence the whole soggetto is stated, by the first voice that can;
                    // where none can, the point begins after the cadence.
                    if ((held || triesDesigns) && elidesHere && entry is not null
                        && (entry.Pins.Count < soggetto.Count || !entry.Pins.Any(pin => pin.GivenIndex == gFirst - 1)))
                    {
                        elideCandidate++;
                        restartPoint = true;
                        break;
                    }
                    // ISS-209 repair 1: this candidate could not carry the
                    // head — hand the elision to the next eligible voice and
                    // lay the point out again. Only when every candidate has
                    // failed does the boundary lose its overlap.
                    if (elidesHere && entry is not null
                        && !entry.Pins.Any(pin => pin.GivenIndex == gFirst - 1)
                        && elideCandidate + 1 < elideCandidates.Count)
                    {
                        elideCandidate++;
                        restartPoint = true;
                        break;
                    }
                    // C72: when the ELIDED layout cannot carry the statement
                    // (the seam anchor consumes the pattern's first duration,
                    // and the shifted parity can put a soggetto leap on a weak
                    // minim), the leader retries as a PLAIN entry at the
                    // phrase start — the boundary still abuts, so the sound
                    // stays continuous; only the overlap is lost.
                    if (elidesHere && entry is not null
                        && !entry.Pins.Any(pin => pin.GivenIndex == gFirst - 1))
                    {
                        var plain = BuildEntry(
                            cf, freeSlots[slot].In(p), slot, soggetto, headRhythm, soggettoScale,
                            gFirst, gLast, entryGiven, leads: false,
                            cantusSounds, earlierPins,
                            preferredInterval: design.EntryIntervalSemitones,
                            cantusSideFree: cantusSideFree, atBarMiddle: held && atBarMiddle, heldOver: held);
                        if (plain is not null && plain.Pins.Count > entry.Pins.Count)
                            entry = plain;
                    }
                    // C203: the first voice's own place, from which the others are counted.
                    if (exactPlaces && i == 0 && entry is not null)
                    {
                        lastPlace = entry.Pins.Any(pin => pin.GivenIndex == gFirst - 1) ? -1
                            : (entry.EntryAtBarMiddle ? 1 : 0) + (triesDesigns ? 2 * Math.Max(0, entry.EntryGivenIndex - gFirst) : 0);
                        // C205: a first note made shorter over the cadence: counted from where the
                        // soggetto would begin with its own, so that the answer stands as it was tested.
                        if (lastPlace == -1 && held && headRhythm[0] == 4 && !entry.Pins.Any(pin => pin.GivenIndex == gFirst - 2)
                            && entry.Shapes.Any(sh => sh.GivenIndex == gFirst - 1 && sh.Shape == GivenNoteRhythm.TwoNotes))
                            lastPlace = -2;
                        lastFirstNote = FirstNoteOf(entry);
                    }
                    if (entry is not null)
                    {
                        // Ruling C107: a delayed voice sings through its delay
                        // and rests only before its own entry, the rest drawn
                        // from the corpus.
                        // C109: a voice that carried the previous soggetto in
                        // rests only after that statement ends.
                        int restFloor = busyUntil.TryGetValue(slot, out int carriedTo)
                            ? Math.Max(gFirst, carriedTo + 1) : gFirst;
                        if (options.SingThroughEntryDelay && entry.EntryGivenIndex > gFirst
                            && !(options.OpeningVoicesSilentUntilTheyEnter && plans.Count == 0 && gFirst == 0)
                            // C182: after a full stop the voices come in one after another,
                            // each silent until it enters, as at the piece's opening.
                            && !AfterAFullStop(gFirst))
                        {
                            int room = entry.EntryGivenIndex - restFloor;
                            int restMinims = EntryRests.Draw(seed, p, slot, room,
                                freeSlots.Count + (cantusSounds ? 1 : 0), style);
                            // C203: a rest that ends at the middle of the entry's bar is odd.
                            if (entry.EntryAtBarMiddle && restMinims % 2 == 0) restMinims--;
                            // C177 second amendment (an experiment, 0 as shipped): an odd
                            // rest ends at the middle of the entry's bar.
                            var atMiddle = entry.EntryAtBarMiddle ? entry
                                : options.EntryRestsOfWholeBars && restMinims % 2 == 1
                                && options.EntryRestEndsAtBarMiddleShare > 0
                                && LineEndingClosePlanner.Roll(seed, entry.EntryGivenIndex, slot, 0x187) < options.EntryRestEndsAtBarMiddleShare
                                ? AtBarMiddle(entry, cf) : null;
                            if (atMiddle is not null)
                                entry = atMiddle with { RestMinims = restMinims };
                            else
                            {
                                // C177: a whole number of semibreves, inside the delay.
                                if (options.EntryRestsOfWholeBars && restMinims % 2 == 1)
                                    restMinims = restMinims + 1 <= 2 * room ? restMinims + 1 : restMinims - 1;
                                entry = entry with { RestMinims = restMinims };
                            }
                        }
                        if (style.StatementsAfterARestShare > 0 && gFirst > 0 && !cantusSounds
                            && LineEndingClosePlanner.Roll(seed, gFirst, slot, 0x203C) < style.StatementsAfterARestShare)
                            entry = AfterARest(entry, p, cf, cadencePlans,
                                plans.Append(new ImitationPlanEntry(p, gFirst, entries)).ToList(), seed, freeSlots.Count, style,
                                silentFromTheBeginning: openingPlaces is null);
                        if (style.StatementsMovedToAnotherPitch && !cantusSounds && entry.BreathTones.Count == 0 && entry.Pins.Count >= 2)
                            entry = entry with
                            {
                                OtherPitches = OtherPitchesOf(entry, freeSlots[slot].Window, soggettoScale,
                                    answered, IntervalsInTurn(seed, gFirst, i, style)),
                            };
                        entries.Add(entry);
                        if (!cantusSounds) AddPinSpans(entry, cf, earlierPins);
                    }
                }
                nextNoteBefore = lastFirstNote;
                }
                while (restartPoint);
                if (triesDesigns && openingBars is null)
                {
                    int stating = Math.Min(voicesStating, entries.Count(e => e.Pins.Count >= soggetto.Count));
                    if (!designSettled && stating > mostStating) (mostStating, bestDesign) = (stating, designTried);
                    int next = designSettled ? designTried
                        : stating < voicesStating && designTried + 1 < style.SoggettoDesignsTried ? designTried + 1 : bestDesign;
                    designSettled |= next <= designTried;
                    if (next != designTried)
                    {
                        // The point is laid again, from what stood before it.
                        designTried = next;
                        carriedUntil.Clear();
                        foreach (var (carrier, until) in carriedUntilBefore) carriedUntil[carrier] = until;
                        carriedSpans.Clear();
                        carriedSpans.AddRange(carriedSpansBefore);
                        p--;
                        continue;
                    }
                    if (designTried > 0 && carriedOn[p] is null) designOf[KeyOf(soggetto)] = design;
                }
                (designTried, bestDesign, mostStating, designSettled) = (0, 0, -1, false);
                lastNoteBefore = nextNoteBefore;
                // C203 second amendment: at the style's share only, a section after the first is a point of
                // imitation. In the others the voices rest and enter where the point had them, each with
                // notes of its own: the entries stand, their statements do not (as the opening's of C208).
                if (style.SectionsWithAPointShare < 1 && !cantusSounds && gFirst > 0 && openingBars is null
                    && LineEndingClosePlanner.Roll(seed, gFirst, 2, 0x203) >= style.SectionsWithAPointShare)
                    for (int e = 0; e < entries.Count; e++)
                        entries[e] = entries[e] with
                        {
                            BreathTones = Array.Empty<BreathTone>(),
                            Shapes = entries[e].EntryAtBarMiddle
                                ? new[] { new PlannedShape(entries[e].EntryGivenIndex, GivenNoteRhythm.RestThenNote) }
                                : Array.Empty<PlannedShape>(),
                            Pins = Array.Empty<PlannedPitch>(),
                            OtherPitches = null,
                        };
                if (entries.Count > 0)
                    plans.Add(new ImitationPlanEntry(p, gFirst, entries));
                // C109: the statements this point's last entries carry past
                // its close, for the next point to lay its entries around.
                if (carries)
                    foreach (var e in entries)
                    {
                        int lastPin = e.Pins.Count > 0 ? e.Pins.Max(pin => pin.GivenIndex) : e.EntryGivenIndex;
                        if (lastPin <= gLast) continue;
                        carriedUntil[e.Slot] = lastPin;
                        AddPinSpans(e, cf, carriedSpans);
                    }
            }
            OwnRhythmInForce = false;
            OpeningJudgesEveryTone = false;
            return plans;
        }

        /// <summary>Ruling C177 second amendment (2026-12-09): the entry with its first
        /// tone at the middle of its bar, or null where it cannot be laid so. A statement
        /// whose first given note holds one tone a whole bar long has that bar made a
        /// minim of rest and the tone (<c>RestThenNote</c>, the tone the bar's one
        /// attack); an entry with no statement (the voice enters freely) is prescribed
        /// that rhythm at its first given note. A statement that begins with two minims
        /// stands as it is. Only a given note of one whole semibreve.</summary>
        internal static ImitationEntry? AtBarMiddle(ImitationEntry entry, IReadOnlyList<VoiceEvent> cf)
        {
            int at = entry.EntryGivenIndex;
            if (at < 0 || at >= cf.Count || cf[at].LengthChronons != Semibreve || entry.BreathTones.Count > 0)
                return null;
            if (entry.Shapes.Count == 0 && entry.Pins.Count == 0)
                return entry with
                {
                    Shapes = new[] { new PlannedShape(at, GivenNoteRhythm.RestThenNote) },
                    EntryAtBarMiddle = true,
                };
            var here = entry.Pins.Where(pin => pin.GivenIndex == at).ToList();
            if (here.Count != 1 || here[0].AttackOrdinal is not (0 or -1)) return null;
            if (entry.Shapes.Count(sh => sh.GivenIndex == at) != 1
                || entry.Shapes.First(sh => sh.GivenIndex == at).Shape != GivenNoteRhythm.SingleNote)
                return null;
            return entry with
            {
                Shapes = entry.Shapes.Select(sh => sh.GivenIndex == at
                    ? sh with { Shape = GivenNoteRhythm.RestThenNote } : sh).ToList(),
                Pins = entry.Pins.Select(pin => pin.GivenIndex == at
                    ? pin with { AttackOrdinal = 0 } : pin).ToList(),
                EntryAtBarMiddle = true,
            };
        }

        /// <summary>Ruling C203 first amendment: a statement is given a rest before it, so that it
        /// begins a phrase; until then the voice that entered first in a point mostly sang straight
        /// on into its statement, and the others rested no longer than their delay. The rest is
        /// drawn from the style's rests before entries, as long as there is room for: the bars
        /// before it that no cadence and no statement of the voice holds, down to the fourth
        /// after the voice's last rest, two other voices singing through each of them. A voice that
        /// sings in the cadence before keeps the arrival's note: a statement at a bar's middle has
        /// its minim of rest at that bar's start; before one that begins with its bar the
        /// arrival's note is left at the middle of its own.</summary>
        internal static ImitationEntry AfterARest(
            ImitationEntry entry, int phrase, IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<CadencePlanEntry>? cadencePlans, IReadOnlyList<ImitationPlanEntry> earlier,
            long seed, int voiceCount, ImitationProfile style, bool silentFromTheBeginning = true)
        {
            if (entry.PreStatement || entry.BreathTones.Count > 0 || entry.Pins.Count == 0) return entry;
            int first = entry.Pins.Min(pin => pin.GivenIndex);
            bool WholeBar(int g) => g >= 0 && g < cf.Count && cf[g].LengthChronons == Semibreve && cf[g].StartChronons % Semibreve == 0;
            bool Abuts(int g) => g >= 0 && g + 1 < cf.Count && cf[g].StartChronons + cf[g].LengthChronons == cf[g + 1].StartChronons;
            if (first < 2 || !WholeBar(first) || !Abuts(first - 1)) return entry;

            // The head at the bar's middle with a free note before it: that note becomes the rest.
            var rhythm = entry.Shapes.Where(sh => sh.GivenIndex == first).Select(sh => (GivenNoteRhythm?)sh.Shape).FirstOrDefault();
            var there = entry.Pins.Where(pin => pin.GivenIndex == first).ToList();
            bool middle = rhythm == GivenNoteRhythm.RestThenNote || entry.EntryAtBarMiddle && rhythm == GivenNoteRhythm.SuspensionAttack;
            bool noteBefore = rhythm is GivenNoteRhythm.TwoNotes or GivenNoteRhythm.TwoNotesTied && there.Count == 1 && there[0].AttackOrdinal == 1;
            var inCadence = (cadencePlans ?? Array.Empty<CadencePlanEntry>()).Where(c => !c.LineEnding)
                .SelectMany(c => c.Voices).Where(v => v.Slot == entry.Slot && !OnlyFillsTheChord(v)).ToList();
            bool InACadence(int g) => inCadence.Any(v => v.Pins.Any(pin => pin.GivenIndex == g) || v.Shapes.Any(sh => sh.GivenIndex == g)
                || v.RestGiven?.Contains(g) == true);
            if (noteBefore)
            {
                if (InACadence(first)) return entry;
                entry = entry with
                {
                    Shapes = entry.Shapes.Select(sh => sh.GivenIndex == first ? sh with { Shape = AfterAMinimOfRest(sh.Shape) } : sh).ToList(),
                    Pins = entry.Pins.Select(pin => pin.GivenIndex == first ? pin with { AttackOrdinal = 0 } : pin).ToList(),
                    EntryGivenIndex = first,
                    EntryAtBarMiddle = true,
                };
                middle = true;
            }

            // The bars before it the voice may rest through.
            int sungFrom = 0;
            var stated = new HashSet<int>();
            var resting = new Dictionary<int, int>();
            foreach (var point in earlier)
                foreach (var other in point.Entries)
                    if (other.Slot != entry.Slot)
                        for (int g = other.RestFromGivenIndex(point.FirstGivenIndex); g < other.EntryGivenIndex; g++)
                            resting[g] = resting.GetValueOrDefault(g) + 1;
            foreach (var other in earlier.SelectMany(point => point.Entries).Where(e => e.Slot == entry.Slot))
            {
                foreach (var pin in other.Pins) stated.Add(pin.GivenIndex);
                foreach (var sh in other.Shapes) stated.Add(sh.GivenIndex);
                if (other.RestMinims != 0 && other.EntryGivenIndex < first) sungFrom = Math.Max(sungFrom, other.EntryGivenIndex);
            }
            // A voice that has stated nothing yet and has no part in a cadence before is silent from
            // the piece's beginning: it enters with this statement. (Not in a piece whose opening is drawn,
            // C204 thirty-first amendment: there it is known when each voice comes in, PieceOpening.)
            if (silentFromTheBeginning && stated.Count == 0 && first <= MostBarsBeforeAStatement
                && Enumerable.Range(0, first).All(g => !InACadence(g) && resting.GetValueOrDefault(g) < voiceCount - 1))
                return entry with { RestMinims = 2 * first + (middle ? 1 : 0), RestReachesBeforeThePoint = true };
            bool Free(int g) => WholeBar(g) && Abuts(g) && !InACadence(g) && !stated.Contains(g)
                && voiceCount - 1 - resting.GetValueOrDefault(g) >= Math.Min(2, voiceCount - 1);
            int bars = 0;
            while (bars < MostBarsBeforeAStatement && first - 1 - bars >= sungFrom + 4 && Free(first - 1 - bars)) bars++;
            // The note before the rest: held through its bar, or, where the rest is one of an odd
            // number of minims before a statement that begins with its bar, left at its middle.
            int before = first - 1 - bars;
            bool leftAtTheMiddle = !middle && before > sungFrom && WholeBar(before) && Abuts(before)
                && (Free(before) || inCadence.Any(v => v.Pins.Count(pin => pin.GivenIndex == before) == 1
                    && v.Pins.First(pin => pin.GivenIndex == before).AttackOrdinal is 0 or -1
                    && v.Shapes.Any(sh => sh.GivenIndex == before && sh.Shape is GivenNoteRhythm.SingleNote or GivenNoteRhythm.TwoNotes)));
            int most = 2 * bars + (middle || leftAtTheMiddle ? 1 : 0);
            if (most <= Math.Max(0, entry.RestMinims)) return entry;
            // Drawn from all the style's rests; a longer one than there is room for is as long as
            // the room.
            int minims = Math.Min(most, EntryRests.DrawUpTo(seed, phrase, entry.Slot, int.MaxValue, voiceCount, style));
            if (middle && minims % 2 == 0) minims--;
            // A rest of whole bars before a statement that begins with its bar, where there is room.
            if (!middle && minims % 2 == 1 && minims < 2 * bars) minims++;
            return entry with { RestMinims = minims, RestReachesBeforeThePoint = true };
        }

        /// <summary>The bar in which a statement begins with the second minim, once the first is a rest:
        /// its note ends with the bar, or (ruling C205) is held over the bar line as before.</summary>
        internal static GivenNoteRhythm AfterAMinimOfRest(GivenNoteRhythm shape) =>
            shape == GivenNoteRhythm.TwoNotesTied ? GivenNoteRhythm.SuspensionAttack : GivenNoteRhythm.RestThenNote;

        /// <summary>Whether a voice is silent at the start of this bar of its statement: the bar the
        /// statement begins in, at its middle.</summary>
        internal static bool BeginsWithARest(ImitationEntry entry, PlannedShape bar) => bar.Shape == GivenNoteRhythm.RestThenNote
            || bar.Shape == GivenNoteRhythm.SuspensionAttack && entry.EntryAtBarMiddle && bar.GivenIndex == entry.EntryGivenIndex;

        /// <summary>Ruling C203 first amendment: two leaps one after the other the same way.</summary>
        internal static bool LeapsTwiceOneWay(IReadOnlyList<int> s) => Enumerable.Range(2, Math.Max(0, s.Count - 2)).Any(i =>
            Math.Abs(s[i] - s[i - 1]) > 2 && Math.Abs(s[i - 1] - s[i - 2]) > 2 && s[i] > s[i - 1] == s[i - 1] > s[i - 2]);

        /// <summary>Ruling C203 first amendment: another statement, sung by the voice <paramref name="slot"/>
        /// from the middle of the given bar: the same notes and rhythm, on the pitches of the
        /// other statement and their octaves that lie in the voice's range, a fourth, a fifth or an
        /// octave from it before other intervals. Null where the range holds none.</summary>
        internal static ImitationEntry? StatementFromTheMiddleOf(int bar, int slot, ImitationEntry source, Ambitus window)
        {
            if (!source.EntryAtBarMiddle || source.OtherPitches is not { } others) return null;
            int move = bar - source.EntryGivenIndex;
            var planned = source.Pins.Select(pin => pin.Pitch).ToArray();
            double middle = (window.Lowest + window.Highest) / 2.0;
            var pitches = others.Prepend(planned)
                .SelectMany(p => new[] { -24, -12, 0, 12, 24 }.Select(octaves => p.Select(x => x + octaves).ToArray()))
                .Where(p => p.All(x => x >= window.Lowest && x <= window.Highest))
                .DistinctBy(p => p[0])
                .OrderBy(p => Math.Abs(p[0] - planned[0]) % 12 is 0 or 5 or 7 ? 0 : 1)
                .ThenBy(p => Math.Abs(p.Average() - middle)).ThenBy(p => p[0]).ToList();
            if (pitches.Count == 0) return null;
            return source with
            {
                Slot = slot,
                EntryGivenIndex = bar,
                Shapes = source.Shapes.Select(sh => sh with { GivenIndex = sh.GivenIndex + move }).ToList(),
                Pins = source.Pins.Select((pin, i) => pin with { GivenIndex = pin.GivenIndex + move, Pitch = pitches[0][i] }).ToList(),
                RestMinims = 1,
                RestReachesBeforeThePoint = false,
                OtherPitches = pitches.Skip(1).ToList(),
            };
        }

        /// <summary>Whether a voice's part in a cadence is only to complete the chord: neither the
        /// rising voice's nor the lowest's nor the one that steps down.</summary>
        private static bool OnlyFillsTheChord(CadenceVoicePlan part) =>
            part.Role == CadenceRole.Altizans && !part.Binding && !part.LeadingNoteTritonePartner && part.RestGiven is null;

        /// <summary>Ruling C203 first amendment: the cadence plans without the parts of the voices
        /// that only fill the chord and rest there before their next statement
        /// (<see cref="AfterARest"/>).</summary>
        internal static IReadOnlyList<CadencePlanEntry> WithoutThePartsOfRestingVoices(
            IReadOnlyList<CadencePlanEntry> cadencePlans, IReadOnlyList<ImitationPlanEntry> points)
        {
            var silent = new HashSet<(int Slot, int Given)>();
            foreach (var point in points)
                foreach (var entry in point.Entries)
                {
                    if (!entry.RestReachesBeforeThePoint) continue;
                    for (int g = entry.RestFromGivenIndex(point.FirstGivenIndex); g < entry.EntryGivenIndex; g++) silent.Add((entry.Slot, g));
                    if (entry.EntryAtBarMiddle) silent.Add((entry.Slot, entry.EntryGivenIndex));
                    if (entry.HalfRestGivenIndex(point.FirstGivenIndex) is int half and >= 0) silent.Add((entry.Slot, half));
                }
            if (silent.Count == 0) return cadencePlans;
            return cadencePlans.Select(cadence => cadence.LineEnding ? cadence : cadence with
            {
                Voices = cadence.Voices.Where(part => !OnlyFillsTheChord(part)
                    || !part.Pins.Select(pin => pin.GivenIndex).Concat(part.Shapes.Select(sh => sh.GivenIndex))
                        .Any(g => silent.Contains((part.Slot, g)))).ToList(),
            }).ToList();
        }

        /// <summary>The most whole bars a voice rests before its statement.</summary>
        private const int MostBarsBeforeAStatement = 16;

        // ── One voice's entry ────────────────────────────────────────────────

        /// <param name="preferredInterval">C72: the soggetto's jointly drawn
        /// entry-interval class in semitones (0 = unison/octave, 5 = the
        /// fourth class, 7 = the fifth class) — it LEADS the transposition
        /// preference order; the remaining classes stay as fallbacks and the
        /// window fit still decides among realizable candidates.</param>
        /// <param name="elide">C72: this is the point's eliding first voice —
        /// its head tone pins at the SECOND minim of the previous point's
        /// closing semibreve (given note <paramref name="gFirst"/> − 1, one
        /// minim after the cadence arrival, the corpus's median entry lag
        /// after a cadence), and the body continues at the phrase start.</param>
        /// <param name="elideAgainst">The previous point's planned closing
        /// tone: the elided head tone must be consonant with it — it sounds
        /// against that held close.</param>
        private static ImitationEntry? BuildEntry(
            IReadOnlyList<VoiceEvent> cf, FreeVoiceSlotSpec spec, int slot,
            IReadOnlyList<int> soggetto, int[] headRhythm, int[] scale,
            int gFirst, int gLast, int entryGiven, bool leads,
            bool cantusSounds, IReadOnlyList<(long Start, long End, int Pitch)> earlierPins,
            int preferredInterval = 0,
            bool elide = false,
            int? elideAgainst = null,
            bool cantusSideFree = false,
            int barsEarly = 0,
            IReadOnlyList<(long Start, long End, int Pitch)>? headAgainst = null,
            int? headNotOnPitchClassOf = null,
            // C203: the statement begins at the middle of the entry's bar, a minim of rest before
            // it there; and the first given note the soggetto was taken from (-1 = this phrase's).
            bool atBarMiddle = false, int sourceFirst = -1,
            // C203: the first note of the statement this one answers, and the interval class the
            // answer stands from it (0, 5, 7, or -1 = any other but the tritone).
            int? answering = null, int interval = 0,
            // C205: the soggetto's notes are laid as they are, one of them over a bar line where its
            // rhythm has it so.
            bool heldOver = false,
            // C204 thirty-second amendment: the statement begins on this pitch class, or has no notes.
            int? firstPitchClass = null)
        {
            if (sourceFirst < 0) sourceFirst = gFirst;
            // The cadence plan owns the phrase's last three given notes; a
            // statement may not reach into them. An entry that cannot even
            // BEGIN before the zone has no entrance to keep.
            int cadenceStart = gLast - 2;
            if (entryGiven >= cadenceStart) return null;

            // ISS-133 repairs 2 + 3 (C34 item 1, 2026-08-09). Repair 3: a
            // statement below FOUR tones (or the whole soggetto, when the
            // soggetto itself is shorter) is not recognizable as a soggetto and
            // is not pinned. Repair 2: losing the statement no longer loses
            // the ENTRANCE — the entry survives with its entry column and no
            // pins, so the voice still rests through the delay and enters
            // freely (this is what the engine's own abandonment valve always
            // did; the planner's old `return null` paths instead silently
            // rejoined the voice to the opening block — the measured
            // simultaneous openings of ISS-133).
            int statementFloor = Math.Min(4, soggetto.Count);
            ImitationEntry EntranceOnly() =>
                new ImitationEntry(slot, PreStatement: false,
                    Array.Empty<BreathTone>(), entryGiven,
                    atBarMiddle ? new List<PlannedShape> { new(entryGiven, GivenNoteRhythm.RestThenNote) } : new List<PlannedShape>(),
                    new List<PlannedPitch>(), EntryAtBarMiddle: atBarMiddle);

            // C72: an eliding voice carries exactly ONE tone across the seam
            // (the soggetto's head, at the close's second minim); a Form B
            // leader pre-states up to three in the breath.
            int preCount = OwnRhythmInForce ? 0   // C194: the whole soggetto at its own bar
                : leads ? Math.Min(soggetto.Count - 1, 3)
                : elide || atBarMiddle ? 1
                : 0;
            // C71: the in-phrase body states the soggetto rhythm from its own
            // tone onward, re-anchored at the entry note's start (a leader's
            // pre-stated tones consumed the pattern's opening durations in
            // the breath's own compressed shapes — a named limit: the breath
            // is one semibreve and cannot carry the drawn rhythm; the elided
            // head tone is a minim the same way).
            var bodyRhythm = preCount == 0
                ? headRhythm
                : headRhythm.Skip(preCount).ToArray();
            // C180 sixth amendment: with barsEarly the eliding voice's head stands that
            // many bars before the previous close's last bar, and the body begins that
            // many bars before the phrase's first given note.
            int headGiven = atBarMiddle ? entryGiven : gFirst - 1 - barsEarly;
            // C205: the layout holds every tone of the statement, the first one too.
            var over = heldOver ? StatementLayout.BuildHeldOver(cf, headRhythm.Take(soggetto.Count).ToArray(),
                preCount > 0 ? headGiven : entryGiven, atBarMiddle: preCount > 0, noteBefore: elide) : null;
            if (heldOver && over is null) return EntranceOnly();
            int layoutFrom = heldOver ? 0 : preCount;
            var layout = over ?? StatementLayout.Build(
                soggetto.Count - preCount, atBarMiddle ? entryGiven + 1 : entryGiven - barsEarly, bodyRhythm);
            if (atBarMiddle || heldOver) headAgainst = headAgainst is null ? earlierPins : headAgainst.Concat(earlierPins).ToList();
            (long Start, long End)? headSpan = heldOver && preCount > 0 ? layout.SpanOf(0, cf)
                : (elide && barsEarly > 0 || atBarMiddle) && headGiven >= 0
                ? (cf[headGiven].StartChronons + cf[headGiven].LengthChronons / 2,
                   cf[headGiven].StartChronons + cf[headGiven].LengthChronons)
                : null;
            int keep = layoutFrom + layout.TonesBefore(cadenceStart);
            if (keep < statementFloor) return EntranceOnly();

            // The transposition: candidate degree offsets in preference order —
            // the octave and the fifth on the voice's own side (the corpus's
            // entry intervals; the fourth below admitted for a below voice
            // whose degree has no perfect fifth under it), each tried at
            // octave shifts to sit in the window. More legally realized tones
            // beat fewer; nearness to the window's center breaks ties. Pure
            // arithmetic — deterministic.
            int s = scale.Length;
            int baseDeg = DegreeOf(soggetto[0], scale);
            var offsets = new List<int>();
            void AddSemitoneOffset(int semitones)
            {
                for (int d = 1; d < 2 * s; d++)
                {
                    int cand = semitones > 0 ? d : -d;
                    if (PitchOfDegree(baseDeg + cand, scale) - soggetto[0] == semitones
                        && !offsets.Contains(cand))
                    { offsets.Add(cand); return; }
                }
            }
            // Stage 2 admits the PRIME on both sides: with the chant silent,
            // some voice should state the soggetto in the chant's own register
            // (window fit decides which one actually does). C72: the
            // soggetto's JOINTLY DRAWN interval class leads the preference
            // order — the feasibility the draw tested was at that class —
            // with the prime first when unison/octave IS the drawn class, and
            // the remaining classes as fallbacks.
            if (!cantusSounds && preferredInterval == 0) offsets.Add(0);
            int[] preference = spec.Above
                ? preferredInterval switch
                {
                    7 => new[] { 7, 19, 12 },
                    5 => new[] { 5, 12, 7, 19 },
                    _ => new[] { 12, 7, 19 },
                }
                : preferredInterval switch
                {
                    7 => new[] { -7, -19, -12, -5 },
                    5 => new[] { -5, -12, -7, -19 },
                    _ => new[] { -12, -7, -5, -19 },
                };
            foreach (int semitones in preference) AddSemitoneOffset(semitones);
            if (!cantusSounds && !offsets.Contains(0)) offsets.Add(0);
            if (answering is int answered)
            {
                offsets.Clear();
                for (int d = -3 * s; d <= 3 * s; d++)
                {
                    int first = PitchOfDegree(baseDeg + d, scale);
                    if (first < spec.Window.Lowest || first > spec.Window.Highest) continue;
                    int apart = Math.Abs(first - answered) % 12;
                    if (interval >= 0 ? apart == interval : apart is not (0 or 5 or 6 or 7)) offsets.Add(d);
                }
            }
            if (firstPitchClass is int soughtClass)
            {
                if (answering is null)
                {
                    offsets.Clear();
                    for (int d = -3 * s; d <= 3 * s; d++) offsets.Add(d);
                }
                offsets.RemoveAll(d => PitchOfDegree(baseDeg + d, scale) is var first
                    && (((first % 12) + 12) % 12 != soughtClass || first < spec.Window.Lowest || first > spec.Window.Highest));
            }
            if (offsets.Count == 0) return EntranceOnly();

            double center = (spec.Window.Lowest + spec.Window.Highest) / 2.0;
            (int Count, double Dist, int[] Tones)? best = null;
            foreach (int d0 in offsets)
                foreach (int shift in answering is null && firstPitchClass is null ? OctaveShifts : NoOctaveShift)
                {
                    int d = d0 + shift * s;
                    var tones = new int[keep];
                    for (int i = 0; i < keep; i++)
                        tones[i] = PitchOfDegree(DegreeOf(soggetto[i], scale) + d, scale);
                    int legal = LegalPrefix(tones, cf, spec, layout, preCount,
                        cantusSounds, earlierPins, elideAgainst, cantusSideFree,
                        headSpan, headAgainst, headNotOnPitchClassOf, layoutFrom);
                    if (legal < 2) continue;
                    double dist = Math.Abs(tones.Take(legal).Average() - center);
                    if (best is null || legal > best.Value.Count
                        || (legal == best.Value.Count && dist < best.Value.Dist))
                        best = (legal, dist, tones.Take(legal).ToArray());
                }
            if (best is null) return EntranceOnly();
            var realized = best.Value.Tones;
            // The statement floor (repair 3). This also keeps the old
            // leader guarantee — a pre-statement with no pinned arrival
            // would leave its last breath tone running to whatever attack
            // the chooser gave the phrase's first note — because the floor
            // always exceeds the breath-tone count.
            if (realized.Length < statementFloor) return EntranceOnly();

            // Emit: breath tones for the leader (an opening long, then
            // quarters — the pre-statement fills the silent semibreve), then
            // the body as prescribed shapes + pins.
            var breathTones = new List<BreathTone>();
            int preRealized = Math.Min(preCount, realized.Length);
            if (leads && preRealized > 0)
            {
                long breathStart = cf[entryGiven].StartChronons - Semibreve;
                var rhythm = preRealized switch
                {
                    1 => new (long Off, long Len)[] { (0, Semibreve) },
                    2 => new (long Off, long Len)[]
                        { (0, Semibreve / 2), (Semibreve / 2, Semibreve / 2) },
                    _ => new (long Off, long Len)[]
                        { (0, Semibreve / 2), (Semibreve / 2, Semibreve / 4),
                          (3 * Semibreve / 4, Semibreve / 4) },
                };
                for (int i = 0; i < preRealized; i++)
                    breathTones.Add(new BreathTone(
                        breathStart + rhythm[i].Off, rhythm[i].Len, realized[i], i == 0,
                        // D124 Stage C: breath tone i pre-states soggetto tone
                        // i, derived from the phrase head's given note.
                        SourceGiven: sourceFirst + i));
            }

            var shapes = new List<PlannedShape>();
            var pins = new List<PlannedPitch>();
            if (heldOver)
            {
                layout.Emit(realized.Length, realized, 0, shapes, pins, sourceGivenBase: sourceFirst);
                return new ImitationEntry(slot, false, breathTones, entryGiven, shapes, pins, EntryAtBarMiddle: atBarMiddle);
            }
            if (atBarMiddle && preRealized > 0)
            {
                shapes.Add(new PlannedShape(headGiven, GivenNoteRhythm.RestThenNote));
                pins.Add(new PlannedPitch(headGiven, 0, realized[0], SourceGiven: sourceFirst, StatementTone: true));
            }
            else if (elide && preRealized > 0)
            {
                // C72: the elided head tone — pinned at the SECOND minim of
                // the previous point's closing semibreve, one minim after the
                // cadence arrival (the corpus's median entry lag after a
                // cadence). The planner elides only a clean one-semibreve
                // close, so the TwoNotes second attack is an exact minim. The
                // tone derives from the phrase head's first given note
                // (D124 provenance) and is a statement tone.
                shapes.Add(new PlannedShape(headGiven, GivenNoteRhythm.TwoNotes));
                pins.Add(new PlannedPitch(headGiven, 1, realized[0],
                    SourceGiven: sourceFirst, StatementTone: true));
            }
            layout.Emit(realized.Length - preRealized, realized, preRealized, shapes, pins,
                sourceGivenBase: sourceFirst);

            return new ImitationEntry(slot, leads && breathTones.Count > 0,
                breathTones, entryGiven, shapes, pins, EntryAtBarMiddle: atBarMiddle);
        }

        /// <summary>How many of the realized tones are legal in order: inside
        /// the window, and reachable without a banned melodic move. With the
        /// cantus SOUNDING (Stage 1), each body tone must also stand on the
        /// voice's side of the chant tone it sounds against and be CONSONANT
        /// with it (every planned tone — a dissonant weak tone would be the
        /// treatment grammar's to judge, and a refused pin costs the whole
        /// entry to abandonment, so the plan stays inside what the engine
        /// accepts outright). With the cantus DISSOLVED (Stage 2) nothing
        /// sounds there — instead each STRONG body tone must be consonant with
        /// every earlier-planned pinned tone sounding at the same moment (the
        /// statements overlap at the entry delay); weak tones stay the
        /// grammar's, entered by step. Breath tones sound against silence and
        /// are judged melodically only.</summary>
        private static int LegalPrefix(
            int[] tones, IReadOnlyList<VoiceEvent> cf, FreeVoiceSlotSpec spec,
            StatementLayout layout, int preCount,
            bool cantusSounds, IReadOnlyList<(long Start, long End, int Pitch)> earlierPins,
            int? elideAgainst = null, bool cantusSideFree = false,
            (long Start, long End)? headSpan = null,
            IReadOnlyList<(long Start, long End, int Pitch)>? headAgainst = null,
            int? headNotOnPitchClassOf = null,
            int layoutFrom = -1)   // the tone the layout begins with; -1 = the first after the head
        {
            if (layoutFrom < 0) layoutFrom = preCount;
            for (int i = 0; i < tones.Length; i++)
            {
                int t = tones[i];
                if (t < spec.Window.Lowest || t > spec.Window.Highest) return i;
                if (i > 0 && FloridMelodicBan.Bans(t - tones[i - 1])) return i;
                // Ruling C187: nor two leaps in a row the same way that the style does not make.
                if (i > 1 && !JointVoiceSearch.LineRefusalRules.ProbeTwoLeapsOneWayAllowed
                    && FloridMelodicBan.BansTwoLeaps(tones[i - 1] - tones[i - 2], t - tones[i - 1])) return i;
                if (i < preCount)
                {
                    // C180 sixth amendment: a head that sounds over the cadence's last bar
                    // but one comes in from a rest; it must be consonant with every tone
                    // the cadence plans while it sounds, and is not the cadence's leading
                    // tone in another octave.
                    if (headSpan is { } head && headAgainst is not null)
                    {
                        if (headNotOnPitchClassOf is int lead && (t - lead) % 12 == 0) return i;
                        foreach (var (ps, pe, pp) in headAgainst)
                        {
                            if (ps >= head.End || pe <= head.Start) continue;
                            int headIv = Math.Abs(t - pp) % 12;
                            if (headIv is not (0 or 3 or 4 or 7 or 8 or 9)) return i;
                        }
                    }
                    // C72: an ELIDED head tone sounds against the previous
                    // point's held closing tone and must be consonant with
                    // it; a Form B breath tone still sounds against silence.
                    if (elideAgainst is int closeTone)
                    {
                        int seamIv = Math.Abs(t - closeTone) % 12;
                        if (seamIv is not (0 or 3 or 4 or 7 or 8 or 9)) return i;
                        // ISS-209 repair 1 (2026-08-30, his "pursue repair 1"):
                        // the head is ALSO reached melodically, from the voice's
                        // own re-struck close — the contiguous line runs across
                        // the seam. The measurement: 44 of the 72 melodic-ban
                        // entry deaths approach the head from a cadence pin, and
                        // the engine refuses that leap the moment the pinned
                        // tone enumerates. Judging it here lets the transposition
                        // search below prefer a reachable head, and hands an
                        // unreachable one to the next eligible eliding voice.
                        if (FloridMelodicBan.Bans(t - closeTone)) return i;
                    }
                    continue;
                }
                var pos = layout.PositionOf(i - layoutFrom);
                if (pos.Given >= cf.Count) return i;
                if (cantusSounds)
                {
                    int chant = cf[pos.Given].Pitch;
                    // The engine's side rule (C9-28), mirrored; lifted with it (C120).
                    if (!cantusSideFree && (spec.Above ? t <= chant : t >= chant)) return i;
                    if (cantusSideFree && ProbePlannedUnisonRefused && t == chant) return i;
                    int iv = Math.Abs(t - chant) % 12;
                    if (iv is not (0 or 3 or 4 or 7 or 8 or 9)) return i;
                }
                // C195: in an opening every tone is judged against the tones stated before it, not the strong ones alone.
                // C203: so where the soggetto's notes are kept clear.
                else if ((pos.Strong || OpeningJudgesEveryTone || EveryNoteJudged) && earlierPins.Count > 0)
                {
                    var (spanStart, spanEnd) = layout.SpanOf(i - layoutFrom, cf);
                    foreach (var (ps, pe, pp) in earlierPins)
                    {
                        if (ps >= spanEnd || pe <= spanStart) continue;
                        int iv = Math.Abs(t - pp) % 12;
                        if (iv is not (0 or 3 or 4 or 7 or 8 or 9)) return i;
                    }
                    if (EveryNoteJudged && i > 0 && t != tones[i - 1])
                        foreach (var (_, le, lp) in earlierPins)
                            if (le == spanStart)
                                foreach (var (ts, _, tp) in earlierPins)
                                    if (ts == spanStart && Math.Sign(tp - lp) == Math.Sign(t - tones[i - 1])
                                        && Math.Abs(tones[i - 1] - lp) % 12 is int apart && apart is 0 or 7
                                        && Math.Abs(t - tp) % 12 == apart) return i;
                }
                // A weak minim is reached by step in the florid grammar; a
                // planned leap onto one would be the grammar's to refuse and
                // the entry's to lose.
                // (C203: not where every note of the soggetto is judged consonant, and kept so:
                // the grammar refuses a leap onto a weak minim only where it is dissonant.)
                if (!pos.Strong && !EveryNoteJudged && i > 0 && Math.Abs(t - tones[i - 1]) > 2) return i;
                if (EveryNoteJudged && i > layoutFrom && Math.Abs(t - tones[i - 1]) > 2
                    && (layout.IsCrotchet(i - layoutFrom) || layout.IsCrotchet(i - layoutFrom - 1))) return i;
            }
            return tones.Length;
        }

        /// <summary>The chronon spans of an accepted entry's pinned tones —
        /// what the cross-entry verification of the NEXT entries sounds them
        /// against (Stage 2 only). Breath tones carry their own spans; a body
        /// pin's span comes from its given note and its prescribed shape.</summary>
        private static void AddPinSpans(
            ImitationEntry entry, IReadOnlyList<VoiceEvent> cf,
            List<(long Start, long End, int Pitch)> spans)
        {
            foreach (var b in entry.BreathTones)
                spans.Add((b.StartChronons, b.StartChronons + b.LengthChronons, b.Pitch));
            var shapeOf = new Dictionary<int, GivenNoteRhythm>();
            foreach (var s in entry.Shapes) shapeOf[s.GivenIndex] = s.Shape;
            foreach (var pin in entry.Pins)
            {
                if (pin.GivenIndex >= cf.Count) continue;
                var g = cf[pin.GivenIndex];
                // C205: a bar begun with a held note, or whose last note is held on.
                if (shapeOf.TryGetValue(pin.GivenIndex, out var holding) && HoldsANote(holding))
                {
                    if (TimeOf(pin, bar => shapeOf.TryGetValue(bar, out var there) ? there : null,
                            bar => bar < cf.Count ? (cf[bar].StartChronons, cf[bar].LengthChronons) : null) is (var from, var to))
                        spans.Add((from, to, pin.Pitch));
                }
                // C194: a tone of a statement in the melody's own rhythm, at its bar shape's note.
                else if (EveryNoteJudged && shapeOf.TryGetValue(pin.GivenIndex, out var halfBar) && halfBar == GivenNoteRhythm.RestThenNote)
                    spans.Add((g.StartChronons + g.LengthChronons / 2, g.StartChronons + g.LengthChronons, pin.Pitch));
                else if ((OwnRhythmInForce || EveryNoteJudged) && shapeOf.TryGetValue(pin.GivenIndex, out var own)
                    && own != GivenNoteRhythm.SingleNote && own != GivenNoteRhythm.TwoNotes
                    && QuartersOf(own) is { } q && pin.AttackOrdinal >= 0 && pin.AttackOrdinal < q.Length)
                    spans.Add((g.StartChronons + q[pin.AttackOrdinal].At * g.LengthChronons / 4,
                               g.StartChronons + (q[pin.AttackOrdinal].At + q[pin.AttackOrdinal].Length) * g.LengthChronons / 4,
                               pin.Pitch));
                else if (shapeOf.TryGetValue(pin.GivenIndex, out var shape)
                    && shape == GivenNoteRhythm.TwoNotes)
                {
                    long half = g.LengthChronons / 2;
                    spans.Add((g.StartChronons + pin.AttackOrdinal * half,
                               g.StartChronons + (pin.AttackOrdinal + 1) * half, pin.Pitch));
                }
                else
                    spans.Add((g.StartChronons, g.StartChronons + g.LengthChronons, pin.Pitch));
            }
        }

        /// <summary>Ruling C180 sixth amendment: the chronon spans of the tones a cadence
        /// plans, in the given notes <paramref name="from"/> to <paramref name="to"/>, for
        /// every voice but <paramref name="exceptSlot"/>: what a statement laid over the
        /// cadence's last two bars sounds against. A tone at the voice's last attack of a
        /// bar, or the one attack of a bar that begins held or silent, is taken to sound
        /// over the bar's second half; a tone of two minims over its own half; any other
        /// over the whole bar.</summary>
        private static List<(long Start, long End, int Pitch)> CadenceSpansOf(
            CadencePlanEntry cadence, int exceptSlot, IReadOnlyList<VoiceEvent> cf, int from, int to)
        {
            var spans = new List<(long Start, long End, int Pitch)>();
            foreach (var vp in cadence.Voices)
            {
                if (vp.Slot == exceptSlot) continue;
                var shapeOf = new Dictionary<int, GivenNoteRhythm>();
                foreach (var s in vp.Shapes) shapeOf[s.GivenIndex] = s.Shape;
                foreach (var pin in vp.Pins)
                {
                    if (pin.GivenIndex < from || pin.GivenIndex > to || pin.GivenIndex >= cf.Count) continue;
                    var g = cf[pin.GivenIndex];
                    long half = g.LengthChronons / 2, start = g.StartChronons, end = g.StartChronons + g.LengthChronons;
                    bool shaped = shapeOf.TryGetValue(pin.GivenIndex, out var shape);
                    if (pin.AttackOrdinal < 0
                        || (shaped && shape is GivenNoteRhythm.SuspensionAttack or GivenNoteRhythm.RestThenNote))
                        start += half;
                    else if (shaped && shape is GivenNoteRhythm.TwoNotes or GivenNoteRhythm.TwoNotesTied)
                    {
                        start += pin.AttackOrdinal * half;
                        end = start + half;
                    }
                    spans.Add((start, end, pin.Pitch));
                }
            }
            return spans;
        }

        internal static int DegreeOf(int pitch, int[] scale)
        {
            int pc = ((pitch % 12) + 12) % 12;
            int oct = (pitch - pc) / 12;
            return oct * scale.Length + Array.IndexOf(scale, pc);
        }

        internal static int PitchOfDegree(int degree, int[] scale)
        {
            int s = scale.Length;
            int oct = (int)Math.Floor(degree / (double)s);
            int idx = degree - oct * s;
            return oct * 12 + scale[idx];
        }

        /// <summary>The positional layout of a statement's body on the drawn
        /// soggetto rhythm (ruling C71): a semibreve tone takes its given note
        /// whole (SingleNote); minim tones go two per note (TwoNotes), a
        /// trailing odd minim pinning only the note's first half and leaving
        /// its second free. A semibreve falling mid-note — possible only in a
        /// leader's re-anchored suffix — is carried as a minim ([DESIGNER]:
        /// the prescribed shapes cannot hold a tone across a note boundary).
        /// Tones beyond the pattern's four take minims. With no pattern the
        /// pre-C71 fixed shape stands: an opening long, then halves. Every
        /// planned note carries a PRESCRIBED shape, so every pin attacks
        /// exactly at a note start or midpoint the plan chose — the chooser
        /// never moves an entry tone.</summary>
        /// <summary>Ruling C194 second part (2026-12-20, his "Yes" to "shall an entry state the
        /// subject in the melody's own rhythm"), per thread; false in every other case: the
        /// pattern handed to <see cref="StatementLayout.Build"/> is the melody's own note
        /// lengths in quarter notes, laid bar by bar on the bar shapes, and an entry states
        /// the soggetto from its first tone at its own bar (no tone ahead of it at a seam).</summary>
        [ThreadStatic] internal static bool OwnRhythmInForce;

        /// <summary>Ruling C194 second part, per thread; null in every other case: for each
        /// phrase of the plan's line, its soggetto's own note lengths in quarter notes (null
        /// where the phrase has none). Set by the technique that cuts the plan from a melody.</summary>
        [ThreadStatic] internal static IReadOnlyList<int[]?>? OwnSoggettoRhythms;

        /// <summary>Ruling C195, per thread; 0 in every other case: the whole bars that stand
        /// empty before the given melody's first note in the span the agent is applied over.
        /// At <see cref="LeastBarsOfAnOpening"/> or more the piece's first point is laid as an
        /// opening (see <see cref="Plan"/>).</summary>
        [ThreadStatic] internal static int BarsBeforeTheGivenMelody;

        /// <summary>MEASUREMENT SWITCH, per thread, normally false: in the opening before a given
        /// melody the last voice's statement may run any number of measures into the melody, as
        /// before ruling C222.</summary>
        [ThreadStatic] internal static bool ProbeOpeningStatementsMayRunIntoTheMelody;

        /// <summary>Ruling C208, per thread; false in every other case: in the opening before a
        /// given melody the first voice alone states the soggetto, and the others come in with
        /// notes of their own. Set where the piece could not be finished with a statement in
        /// every voice.</summary>
        [ThreadStatic] internal static bool OpeningStatedByTheFirstVoiceAlone;

        // C195: true while the piece's first point is laid as an opening.
        [ThreadStatic] private static bool OpeningJudgesEveryTone;
        /// <summary>Ruling C203: the same at every point, where the style keeps the soggetto's
        /// notes clear (<c>ImitationProfile.SoggettoNotesKeptClear</c>); parallel fifths, octaves
        /// and unisons between two statements are then refused too. Set for one run of the planner.</summary>
        [ThreadStatic] private static bool EveryNoteJudged;
        /// <summary>Ruling C203: where a statement cannot stand at the soggetto's own distance, how
        /// many minims later or earlier it is tried, in order.</summary>
        private static readonly int[] PlacesTried = { 0, 1, -1, 2, -2, 3, 4 };
        /// <summary>C203 first amendment: the same at the piece's opening, where Palestrina's voices
        /// come in up to six bars after one another and more.</summary>
        private static readonly int[] PlacesTriedAtTheOpening = { 0, 1, -1, 2, -2, 3, 4, 5, 6, 7, 8, 9, 10, 12 };
        private static readonly bool[] ChangedThenNot = { true, false };
        private static readonly bool[] NotChanged = { false };
        private static readonly bool[] OnItsDegreeThenNot = { true, false };
        private static readonly int[] OctaveShifts = { 0, -1, 1 };
        private static readonly int[] NoOctaveShift = { 0 };

        /// <summary>Ruling C203: the interval classes at which one answer is tried, the one drawn
        /// at the style's weights first, then the others from the weightiest down. -1 = any other
        /// interval than the octave, the fourth and the fifth.</summary>
        private static IReadOnlyList<int> IntervalsInTurn(long seed, int firstGiven, int entry, ImitationProfile style)
        {
            var weights = new (int Interval, int Weight)[]
            {
                (0, Math.Max(0, style.EntryOctaveWeight)), (7, Math.Max(0, style.EntryFifthWeight)),
                (-1, Math.Max(0, style.EntryOtherIntervalWeight)), (5, Math.Max(0, style.EntryFourthWeight)),
            };
            int total = weights.Sum(w => w.Weight);
            if (total == 0) return new[] { 0 };
            double pick = LineEndingClosePlanner.Roll(seed, firstGiven, entry, 0x203B) * total;
            int drawn = 0;
            foreach (var (interval, weight) in weights)
            {
                drawn = interval;
                pick -= weight;
                if (pick < 0) break;
            }
            return weights.Where(w => w.Weight > 0).OrderBy(w => w.Interval == drawn ? 0 : 1).ThenByDescending(w => w.Weight)
                .Select(w => w.Interval).ToArray();
        }

        /// <summary>Ruling C204 nineteenth amendment: the distances, in minims, at which one answer is
        /// tried, each drawn in its turn from those left at the style's weights.</summary>
        private static IReadOnlyList<int> DistancesInTurn(long seed, int firstGiven, int entry, ImitationProfile style)
        {
            var left = style.EntryLagWeights.Select((w, i) => (Minims: 2 * (i + 1), Weight: Math.Max(0, w)))
                .Concat(style.EntryHalfLagWeights.Select((w, i) => (Minims: 2 * i + 1, Weight: Math.Max(0, w))))
                .Where(d => d.Weight > 0).OrderBy(d => d.Minims).ToList();
            var inTurn = new List<int>();
            while (left.Count > 0)
            {
                double pick = LineEndingClosePlanner.Roll(seed, firstGiven, entry, 0x2040 + inTurn.Count) * left.Sum(d => (double)d.Weight);
                int k = 0;
                while (k < left.Count - 1 && (pick -= left[k].Weight) >= 0) k++;
                inTurn.Add(left[k].Minims);
                left.RemoveAt(k);
            }
            return inTurn;
        }

        /// <summary>Ruling C203 first amendment: a planned statement begun on every other note at
        /// which the whole of it lies in the voice's range and makes no leap the style's melody
        /// refuses: one pitch for each of its pins. First those at the intervals from
        /// <paramref name="answered"/> (the first note of the statement it answers) that
        /// <paramref name="intervals"/> names, in that order; of one interval, and where it answers
        /// nothing, the nearest to the planned notes first. Null where there are none.</summary>
        internal static IReadOnlyList<int[]>? OtherPitchesOf(
            ImitationEntry entry, Ambitus window, int[] scale, int? answered, IReadOnlyList<int> intervals)
        {
            var planned = entry.Pins.Select(pin => pin.Pitch).ToArray();
            foreach (int pitch in planned)
                if (Array.IndexOf(scale, ((pitch % 12) + 12) % 12) < 0) return null;
            var degrees = planned.Select(pitch => DegreeOf(pitch, scale)).ToArray();
            var found = new List<(int Turn, int Distance, int[] Pitches)>();
            for (int d = -2 * scale.Length; d <= 2 * scale.Length; d++)
            {
                if (d == 0) continue;
                var moved = degrees.Select(degree => PitchOfDegree(degree + d, scale)).ToArray();
                bool sung = true;
                for (int i = 0; i < moved.Length && sung; i++)
                    sung = moved[i] >= window.Lowest && moved[i] <= window.Highest
                        && (i == 0 || !FloridMelodicBan.Bans(moved[i] - moved[i - 1]))
                        && (i < 2 || !FloridMelodicBan.BansTwoLeaps(moved[i - 1] - moved[i - 2], moved[i] - moved[i - 1]));
                if (!sung) continue;
                int turn = 0;
                if (answered is int first)
                {
                    int apart = Math.Abs(moved[0] - first) % 12;
                    turn = intervals.Count;   // a tritone, or an interval the style does not answer at
                    for (int k = 0; k < intervals.Count; k++)
                        if (intervals[k] >= 0 ? apart == intervals[k] : apart is not (0 or 5 or 6 or 7)) { turn = k; break; }
                }
                found.Add((turn, Math.Abs(moved[0] - planned[0]), moved));
            }
            return found.Count == 0 ? null
                : found.OrderBy(f => f.Turn).ThenBy(f => f.Distance).ThenBy(f => f.Pitches[0]).Select(f => f.Pitches).ToArray();
        }

        /// <summary>Ruling C203 first amendment: the planned points with the notes their statements
        /// were sung on, where the search moved a statement to another pitch
        /// (<paramref name="sung"/>, null where it moved none).</summary>
        internal static IReadOnlyList<ImitationPlanEntry>? AsSung(
            IReadOnlyList<ImitationPlanEntry>? planned, IReadOnlyList<ImitationPlanEntry>? sung)
        {
            if (planned is null || sung is null) return planned;
            var of = new Dictionary<(int, int, int), ImitationEntry>();
            foreach (var point in sung)
                foreach (var entry in point.Entries) of[(point.Phrase, entry.Slot, entry.EntryGivenIndex)] = entry;
            return planned.Select(point => point with
            {
                Entries = point.Entries.Select(entry =>
                    of.TryGetValue((point.Phrase, entry.Slot, entry.EntryGivenIndex), out var moved) && moved.Pins.Count == entry.Pins.Count
                        ? entry with { Pins = moved.Pins } : entry).ToArray(),
            }).ToArray();
        }

        /// <summary>The first note a statement pins, or null where it pins none.</summary>
        private static int? FirstNoteOf(ImitationEntry entry)
            => entry.Pins.Count == 0 ? null
                : entry.Pins.OrderBy(pin => pin.GivenIndex).ThenBy(pin => pin.AttackOrdinal).First().Pitch;

        /// <summary>The fewest empty bars before a given melody that are laid as an opening.</summary>
        internal const int LeastBarsOfAnOpening = 3;
        /// <summary>Ruling C195 third amendment: the measures an opening needs beyond its slow statement.</summary>
        internal const int BarsOfAnOpeningBeyondItsStatement = 2;

        /// <summary>The measures an opening before a given melody needs for a slow statement of
        /// these note lengths (in quarter notes).</summary>
        internal static int BarsAnOpeningNeeds(int[] slowStatement)
            => (slowStatement.Sum() + 3) / 4 + BarsOfAnOpeningBeyondItsStatement;

        /// <summary>Ruling C195: the soggetto's SLOW form for an opening: its own note lengths (in
        /// quarter notes) multiplied by four, or else by two, where every note then still fits
        /// in a bar and the bars are ones a statement can be written in; the lengths as they
        /// are where neither does (a soggetto that already begins with a whole note stays).</summary>
        internal static int[] SlowFormOf(int[] quarters)
        {
            if (quarters.Length == 0 || quarters[0] >= 4) return quarters;
            foreach (int factor in new[] { 4, 2 })
            {
                var slow = quarters.Select(q => q * factor).ToArray();
                if (slow.Any(q => q <= 0 || q > 4)) continue;
                var inBar = new List<int>();
                int filled = 0;
                bool writable = true;
                foreach (int q in slow)
                {
                    if (filled + q > 4) { writable = false; break; }
                    inBar.Add(q);
                    filled += q;
                    if (filled < 4) continue;
                    if (BarShapeOf(inBar, whole: true) is null) { writable = false; break; }
                    inBar.Clear();
                    filled = 0;
                }
                if (writable && (inBar.Count == 0 || BarShapeOf(inBar, whole: false) is not null)) return slow;
            }
            return quarters;
        }

        // The bar shapes a statement in the melody's own rhythm is written with: each note's
        // start and length in quarters of a bar of four.
        private static readonly (GivenNoteRhythm Shape, (int At, int Length)[] Notes)[] BarShapes =
        {
            (GivenNoteRhythm.SingleNote, new[] { (0, 4) }),
            (GivenNoteRhythm.TwoNotes, new[] { (0, 2), (2, 2) }),
            (GivenNoteRhythm.TwoCrotchetsMinim, new[] { (0, 1), (1, 1), (2, 2) }),
            (GivenNoteRhythm.MinimTwoCrotchets, new[] { (0, 2), (2, 1), (3, 1) }),
            (GivenNoteRhythm.DottedMinimCrotchet, new[] { (0, 3), (3, 1) }),
            (GivenNoteRhythm.FourNotes, new[] { (0, 1), (1, 1), (2, 1), (3, 1) }),
        };

        internal static (int At, int Length)[]? QuartersOf(GivenNoteRhythm shape)
        {
            foreach (var (s, notes) in BarShapes)
                if (s == shape) return notes;
            return null;
        }

        /// <summary>The bar shape whose notes have these lengths: all of them
        /// (<paramref name="whole"/>) or its first ones; null where no shape has.</summary>
        private static GivenNoteRhythm? BarShapeOf(IReadOnlyList<int> quarters, bool whole)
        {
            foreach (var (shape, notes) in BarShapes)
            {
                if (whole ? notes.Length != quarters.Count : notes.Length <= quarters.Count) continue;
                bool same = true;
                for (int i = 0; i < quarters.Count && same; i++) same = notes[i].Length == quarters[i];
                if (same) return shape;
            }
            return null;
        }

        // ── Notes held over the bar line (ruling C205) ──

        // The bar rhythms a statement is written with where its notes may be held over: how many
        // quarters of the bar an earlier note is held (or a rest lasts), where its notes are struck,
        // and whether the last of them is held on into the next bar.
        private static readonly (GivenNoteRhythm Shape, int Held, int[] Struck, bool HeldOn)[] BarsWithHeldNotes =
        {
            (GivenNoteRhythm.SingleNote, 0, new[] { 0 }, false),
            (GivenNoteRhythm.SingleNoteTied, 0, new[] { 0 }, true),
            (GivenNoteRhythm.TwoNotes, 0, new[] { 0, 2 }, false),
            (GivenNoteRhythm.TwoNotesTied, 0, new[] { 0, 2 }, true),
            (GivenNoteRhythm.TwoCrotchetsMinim, 0, new[] { 0, 1, 2 }, false),
            (GivenNoteRhythm.TwoCrotchetsMinimTied, 0, new[] { 0, 1, 2 }, true),
            (GivenNoteRhythm.MinimTwoCrotchets, 0, new[] { 0, 2, 3 }, false),
            (GivenNoteRhythm.DottedMinimCrotchet, 0, new[] { 0, 3 }, false),
            (GivenNoteRhythm.FourNotes, 0, new[] { 0, 1, 2, 3 }, false),
            (GivenNoteRhythm.HeldThenNote, 2, new[] { 2 }, false),
            (GivenNoteRhythm.SuspensionAttack, 2, new[] { 2 }, true),
            (GivenNoteRhythm.HeldThenTwoCrotchets, 2, new[] { 2, 3 }, false),
            (GivenNoteRhythm.HeldCrotchetMinim, 1, new[] { 1, 2 }, false),
            (GivenNoteRhythm.HeldCrotchetMinimTied, 1, new[] { 1, 2 }, true),
            (GivenNoteRhythm.HeldThenThreeCrotchets, 1, new[] { 1, 2, 3 }, false),
        };

        /// <summary>Whether a bar rhythm begins with a note held in, or its last note is held on.</summary>
        internal static bool HoldsANote(GivenNoteRhythm shape) => shape == GivenNoteRhythm.HeldThenNote
            || VoiceRhythmGrid.ShapeTiesOver(shape) || VoiceRhythmGrid.NeedsHeldIn(shape);

        /// <summary>The bars of a statement of these note lengths (in quarters) begun with a bar or at
        /// its middle, each with its rhythm and its notes: the tones, each with its place among the
        /// bar's notes. Null where a bar has a rhythm that is not written, or where the last note
        /// would be held into a bar the statement has no note in. With <paramref name="noteBefore"/>
        /// a note of the voice's own stands before a statement begun at the bar's middle; else it is
        /// silent there.</summary>
        private static List<(GivenNoteRhythm Shape, int First, int Count, int OrdinalOfFirst)>? BarsOf(
            IReadOnlyList<int> quarters, bool atBarMiddle, bool noteBefore)
        {
            var bars = new List<(GivenNoteRhythm, int, int, int)>();
            int at = atBarMiddle ? 2 : 0, tone = 0;
            for (int bar = 0; tone < quarters.Count; bar++)
            {
                int first = tone, held = at - 4 * bar;
                if (held >= 4) return null;   // a note that fills a whole bar it was not struck in
                var struck = new List<int>();
                while (tone < quarters.Count && at < 4 * (bar + 1)) { struck.Add(at - 4 * bar); at += quarters[tone++]; }
                bool heldOn = at > 4 * (bar + 1), last = tone == quarters.Count;
                if (heldOn && last) return null;
                bool begins = bar == 0 && atBarMiddle;
                if (begins && noteBefore) { struck.Insert(0, 0); held = 0; }
                GivenNoteRhythm? found = null;
                foreach (var (shape, itsHeld, itsStruck, itsHeldOn) in BarsWithHeldNotes)
                {
                    if (itsHeld != held || itsHeldOn != heldOn) continue;
                    // The statement's last bar: the notes after its own are the voice's.
                    bool ends = last && at < 4 * (bar + 1);
                    if (ends ? itsStruck.Length <= struck.Count || itsStruck[struck.Count] != at - 4 * bar : itsStruck.Length != struck.Count) continue;
                    if (!struck.SequenceEqual(itsStruck.Take(struck.Count))) continue;
                    found = shape;
                    break;
                }
                if (found is not { } rhythm) return null;
                // After a rest: a note that ends with the bar, or one held on.
                if (begins && !noteBefore)
                {
                    if (rhythm == GivenNoteRhythm.HeldThenNote) rhythm = GivenNoteRhythm.RestThenNote;
                    else if (rhythm != GivenNoteRhythm.SuspensionAttack) return null;
                }
                bars.Add((rhythm, first, tone - first, begins && noteBefore ? 1 : 0));
            }
            return bars;
        }

        /// <summary>Ruling C205: whether a soggetto of these note lengths can be written from a bar's
        /// start, or from its middle.</summary>
        internal static bool CanBeWritten(IReadOnlyList<int> quarters, bool atBarMiddle) =>
            BarsOf(quarters, atBarMiddle, noteBefore: false) is not null;

        /// <summary>When a planned tone sounds, by the rhythm its plan prescribes for its bar and, where
        /// it is held on, for the next. Null where the bar has no note of that number.</summary>
        internal static (long Start, long End)? TimeOf(PlannedPitch pin, Func<int, GivenNoteRhythm?> rhythmOf, Func<int, (long Start, long Length)?> barAt)
        {
            if (rhythmOf(pin.GivenIndex) is not { } shape || barAt(pin.GivenIndex) is not { } bar) return null;
            var struck = VoiceRhythmGrid.AttacksOf(shape);
            int k = pin.AttackOrdinal < 0 ? struck.Length - 1 : pin.AttackOrdinal;
            if (k < 0 || k >= struck.Length) return null;
            long At((int Numerator, int Denominator, bool) note, (long Start, long Length) of) => of.Start + of.Length * note.Numerator / note.Denominator;
            long start = At(struck[k], bar), end = bar.Start + bar.Length;
            if (k + 1 < struck.Length) end = At(struck[k + 1], bar);
            else if (VoiceRhythmGrid.ShapeTiesOver(shape) && barAt(pin.GivenIndex + 1) is { } next && next.Start == end
                && rhythmOf(pin.GivenIndex + 1) is { } after && VoiceRhythmGrid.AttacksOf(after) is { Length: > 0 } then)
                end = At(then[0], next);
            return (start, end);
        }

        private sealed class StatementLayout
        {
            private readonly List<(int Given, GivenNoteRhythm Shape, int Tones)> _notes = new();

            // C205: every tone with its bar, its number among the bar's notes, its place and length in
            // quarters from the start of the layout's first bar; and the bars' rhythms.
            private List<(int Given, int Ordinal, int At, int Length)>? _held;
            private int _firstGiven;

            /// <summary>Ruling C205: the statement with its notes held over the bar line where its rhythm
            /// has them so. Null where its bars cannot be written, or are not bars of a semibreve
            /// following one another.</summary>
            public static StatementLayout? BuildHeldOver(
                IReadOnlyList<VoiceEvent> cf, int[] quarters, int firstGiven, bool atBarMiddle, bool noteBefore)
            {
                if (firstGiven < 0 || BarsOf(quarters, atBarMiddle, noteBefore) is not { } bars) return null;
                for (int b = 0; b < bars.Count; b++)
                {
                    int g = firstGiven + b;
                    if (g >= cf.Count || cf[g].LengthChronons != Semibreve
                        || b > 0 && cf[g - 1].StartChronons + Semibreve != cf[g].StartChronons) return null;
                }
                var layout = new StatementLayout { _held = new(), _firstGiven = firstGiven };
                int at = atBarMiddle ? 2 : 0;
                for (int b = 0; b < bars.Count; b++)
                {
                    var (shape, first, count, ordinal) = bars[b];
                    layout._notes.Add((firstGiven + b, shape, count));
                    for (int i = first; i < first + count; i++)
                    {
                        layout._held.Add((firstGiven + b, ordinal + i - first, at, quarters[i]));
                        at += quarters[i];
                    }
                }
                return layout;
            }

            public static StatementLayout Build(
                int toneCount, int entryGiven, int[]? patternQuarters = null)
            {
                var layout = new StatementLayout();
                if (toneCount <= 0) return layout;
                // Ruling C194 second part: the melody's own rhythm, bar by bar.
                if (patternQuarters is not null && (OwnRhythmInForce || SoggettoImitationDesign.HasCrotchets(patternQuarters)))
                {
                    int bar = entryGiven, filled = 0;
                    var inBar = new List<int>();
                    for (int i = 0; i < toneCount && i < patternQuarters.Length; i++)
                    {
                        int dur = patternQuarters[i];
                        // A tone held over the bar line is not written by any prescribed shape:
                        // the statement ends with the tone before it.
                        if (dur <= 0 || filled + dur > 4) break;
                        inBar.Add(dur);
                        filled += dur;
                        if (filled < 4) continue;
                        if (BarShapeOf(inBar, whole: true) is not { } full) { inBar.Clear(); break; }
                        layout._notes.Add((bar, full, inBar.Count));
                        bar++; filled = 0; inBar.Clear();
                    }
                    // The statement's last tones fill part of a bar: the rest of it is free.
                    if (inBar.Count > 0 && BarShapeOf(inBar, whole: false) is { } part)
                        layout._notes.Add((bar, part, inBar.Count));
                    return layout;
                }
                if (patternQuarters is null || patternQuarters.Length == 0)
                {
                    layout._notes.Add((entryGiven, GivenNoteRhythm.SingleNote, 1));
                    int remaining = toneCount - 1, given = entryGiven + 1;
                    while (remaining > 0)
                    {
                        int inThis = Math.Min(2, remaining);
                        layout._notes.Add((given, GivenNoteRhythm.TwoNotes, inThis));
                        remaining -= inThis;
                        given++;
                    }
                    return layout;
                }

                int g = entryGiven;
                int halfFilled = 0; // minim tones already in the open note (0 or 1)
                for (int i = 0; i < toneCount; i++)
                {
                    int dur = i < patternQuarters.Length ? patternQuarters[i] : 2;
                    if (dur >= 4 && halfFilled == 0)
                    {
                        layout._notes.Add((g, GivenNoteRhythm.SingleNote, 1));
                        g++;
                    }
                    else
                    {
                        halfFilled++;
                        if (halfFilled == 2)
                        {
                            layout._notes.Add((g, GivenNoteRhythm.TwoNotes, 2));
                            g++;
                            halfFilled = 0;
                        }
                    }
                }
                if (halfFilled == 1)
                    layout._notes.Add((g, GivenNoteRhythm.TwoNotes, 1));
                return layout;
            }

            /// <summary>Whether a tone is a crotchet of a bar shape (ruling C203).</summary>
            public bool IsCrotchet(int bodyToneIndex)
            {
                if (_held is { } tones) return bodyToneIndex >= 0 && bodyToneIndex < tones.Count && tones[bodyToneIndex].Length == 1;
                int i = bodyToneIndex;
                foreach (var n in _notes)
                {
                    if (i < n.Tones) return i >= 0 && QuartersOf(n.Shape) is { } q && i < q.Length && q[i].Length == 1;
                    i -= n.Tones;
                }
                return false;
            }

            public (int Given, int Ordinal, bool Strong) PositionOf(int bodyToneIndex)
            {
                if (_held is { } tones) return (tones[bodyToneIndex].Given, tones[bodyToneIndex].Ordinal, tones[bodyToneIndex].At % 4 == 0);
                int i = bodyToneIndex;
                foreach (var n in _notes)
                {
                    if (i < n.Tones) return (n.Given, i, i == 0);
                    i -= n.Tones;
                }
                throw new ArgumentOutOfRangeException(nameof(bodyToneIndex));
            }

            /// <summary>The chronon span a body tone sounds over: the whole
            /// given note for the entry's SingleNote, the tone's own half for
            /// a TwoNotes shape. The Stage 2 cross-entry verification overlaps
            /// these spans across entries.</summary>
            public (long Start, long End) SpanOf(int bodyToneIndex, IReadOnlyList<VoiceEvent> cf)
            {
                if (_held is { } tones)
                {
                    long start = cf[_firstGiven].StartChronons + tones[bodyToneIndex].At * Semibreve / 4;
                    return (start, start + tones[bodyToneIndex].Length * Semibreve / 4);
                }
                int i = bodyToneIndex;
                foreach (var n in _notes)
                {
                    if (i < n.Tones)
                    {
                        var g = cf[n.Given];
                        if (n.Shape == GivenNoteRhythm.SingleNote)
                            return (g.StartChronons, g.StartChronons + g.LengthChronons);
                        // C194: a bar shape's own note, in quarters of the bar.
                        if (QuartersOf(n.Shape) is { } q && i < q.Length)
                            return (g.StartChronons + q[i].At * g.LengthChronons / 4,
                                    g.StartChronons + (q[i].At + q[i].Length) * g.LengthChronons / 4);
                        long half = g.LengthChronons / 2;
                        return (g.StartChronons + i * half, g.StartChronons + (i + 1) * half);
                    }
                    i -= n.Tones;
                }
                throw new ArgumentOutOfRangeException(nameof(bodyToneIndex));
            }

            public int TonesBefore(int cadenceStartGiven)
            {
                if (_held is { } tones)
                    return tones.TakeWhile(n => _firstGiven + (n.At + n.Length - 1) / 4 < cadenceStartGiven).Count();
                int count = 0;
                foreach (var n in _notes)
                {
                    if (n.Given >= cadenceStartGiven) break;
                    count += n.Tones;
                }
                return count;
            }

            /// <param name="sourceGivenBase">D124 Stage C: the phrase head's
            /// first given note — realized tone k derives from given note
            /// sourceGivenBase + k, which each pin records as its
            /// SourceGiven (a statement tone, so the figure tag applies).</param>
            public void Emit(
                int bodyCount, int[] realized, int firstBodyIndex,
                List<PlannedShape> shapes, List<PlannedPitch> pins,
                int sourceGivenBase = -1)
            {
                if (_held is { } tones)
                {
                    int lastBar = _firstGiven + (tones[bodyCount - 1].At + tones[bodyCount - 1].Length - 1) / 4;
                    foreach (var n in _notes) if (n.Given <= lastBar) shapes.Add(new PlannedShape(n.Given, n.Shape));
                    for (int i = 0; i < bodyCount; i++)
                        pins.Add(new PlannedPitch(tones[i].Given, tones[i].Ordinal, realized[firstBodyIndex + i],
                            SourceGiven: sourceGivenBase < 0 ? -1 : sourceGivenBase + firstBodyIndex + i, StatementTone: sourceGivenBase >= 0));
                    return;
                }
                int emitted = 0;
                foreach (var n in _notes)
                {
                    if (emitted >= bodyCount) break;
                    int inThis = Math.Min(n.Tones, bodyCount - emitted);
                    shapes.Add(new PlannedShape(n.Given, n.Shape));
                    for (int o = 0; o < inThis; o++)
                    {
                        int toneIndex = firstBodyIndex + emitted + o;
                        pins.Add(new PlannedPitch(
                            n.Given, o, realized[toneIndex],
                            SourceGiven: sourceGivenBase < 0 ? -1 : sourceGivenBase + toneIndex,
                            StatementTone: sourceGivenBase >= 0));
                    }
                    emitted += inThis;
                }
            }
        }
    }

    /// <summary>Ruling C72: the RESTRUCK close. An ELIDING voice's cadence
    /// plan pinned its closing tone on a held SingleNote close; the eliding
    /// entry needs that note's second minim for the soggetto head. This
    /// post-pass opens the eliding voice's close — SingleNote → TwoNotes,
    /// the closing pin staying on the first attack — so the arrival still
    /// sounds and the soggetto takes over mid-note, exactly the practice's
    /// figure. A pure rewrite over the cadence plans; nothing else changes.
    /// The composer runs it after imitation planning, before the seam
    /// planner reads the cadence plans.</summary>
    public static class ElidedCloseRewriter
    {
        public static IReadOnlyList<CadencePlanEntry> OpenElidedCloses(
            IReadOnlyList<CadencePlanEntry> cadencePlans,
            IReadOnlyList<ImitationPlanEntry> imitationPlans,
            Func<int, int> firstGivenOfPhrase)
        {
            if (cadencePlans.Count == 0 || imitationPlans.Count == 0)
                return cadencePlans;

            var result = cadencePlans.ToList();
            foreach (var point in imitationPlans)
            {
                if (point.Phrase == 0) continue;
                int gFirst = firstGivenOfPhrase(point.Phrase);
                if (gFirst <= 0) continue;
                foreach (var entry in point.Entries)
                {
                    if (!entry.Pins.Any(pin => pin.GivenIndex == gFirst - 1)) continue;
                    int i = result.FindIndex(c => c.Phrase == point.Phrase - 1);
                    if (i < 0) break;
                    var cadence = result[i];
                    int v = -1;
                    for (int k = 0; k < cadence.Voices.Count; k++)
                        if (cadence.Voices[k].Slot == entry.Slot) v = k;
                    if (v < 0) break; // no closing role: nothing to open
                    var voice = cadence.Voices[v];
                    var opened = voice with
                    {
                        Shapes = voice.Shapes
                            .Select(sh => sh.GivenIndex == gFirst - 1
                                ? sh with { Shape = GivenNoteRhythm.TwoNotes }
                                : sh)
                            .ToList(),
                    };
                    var voices = cadence.Voices.ToList();
                    voices[v] = opened;
                    result[i] = cadence with { Voices = voices };
                    break; // one eliding voice per point
                }
            }
            return result;
        }
    }

    /// <summary>Ruling C109 (2026-11-03): a cadence INSIDE a point of
    /// imitation is made by the voices free to make it. In the corpus a
    /// four-voice point's last entry comes after at least one full cadence 84%
    /// of the time; at such a cadence the voice stating the soggetto sings on
    /// through it, and a voice resting before its entry rests through it (35%
    /// of the voices still to enter are silent at the arrival; three parts
    /// sound at 56% of these cadences, all four at 39%). Our cadence planner
    /// gives every voice a role, so this post-pass takes the role away from
    /// each voice busy in the cadence's zone (its last three given notes) —
    /// a planned statement tone there, its entry, or its rest before the
    /// entry. A cadence inside a point left with fewer than two voices is
    /// dropped: there is no close there, and every voice sings through it.
    /// A point's LAST cadence loses only the voices still stating its soggetto
    /// past it (the point's last entries carry their statements into the
    /// next point, as the corpus's points overlap); the piece's last cadence
    /// is never touched. A pure rewrite over the cadence plans; the composer
    /// runs it after imitation planning, before the elided-close rewrite and
    /// the seam planner, and hands the engine <c>singingThrough</c> — per
    /// phrase, the voices that sing straight through its close.</summary>
    public static class InteriorCadenceRelease
    {
        /// <summary>The counts the Inspector line reports.</summary>
        public readonly record struct Summary(
            int InteriorCadences, int Untouched, int Thinned, int Dropped,
            int PointEndsCrossed = 0);

        public static IReadOnlyList<CadencePlanEntry> Release(
            IReadOnlyList<CadencePlanEntry> cadencePlans,
            IReadOnlyList<ImitationPlanEntry> imitationPlans,
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            ImitationPointLayout layout,
            out Summary summary)
            => Release(cadencePlans, imitationPlans, cf, phrases, layout, 0, out summary, out _);

        public static IReadOnlyList<CadencePlanEntry> Release(
            IReadOnlyList<CadencePlanEntry> cadencePlans,
            IReadOnlyList<ImitationPlanEntry> imitationPlans,
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            ImitationPointLayout layout,
            int voiceCount,
            out Summary summary,
            out IReadOnlyList<IReadOnlyCollection<int>> singingThrough)
        {
            summary = default;
            var through = new List<IReadOnlyCollection<int>>();
            for (int q = 0; q < phrases.Count; q++) through.Add(Array.Empty<int>());
            singingThrough = through;
            if (cadencePlans.Count == 0) return cadencePlans;

            int phraseCount = phrases.Count;
            var firstOf = new int[phraseCount];
            var lastOf = new int[phraseCount];
            for (int p = 0; p < phraseCount; p++) { firstOf[p] = -1; lastOf[p] = -1; }
            for (int g = 0; g < cf.Count; g++)
            {
                int p = 0;
                for (int i = 0; i < phraseCount; i++)
                    if (phrases[i].Start <= (ulong)cf[g].StartChronons) p = i; else break;
                if (firstOf[p] < 0) firstOf[p] = g;
                lastOf[p] = g;
            }

            // Every given note each slot is busy on — its statement tones, its
            // entry, and the rest before it (C107) — with the first given
            // note of the point the entry belongs to: a cadence counts only
            // the entries of points begun by its zone's end, so the NEXT
            // point's eliding head, which strikes inside this close, never
            // takes this close's role away (C72 owns that voice's close).
            var busy = new List<(int Slot, int Given, int PointFirst)>();
            foreach (var point in imitationPlans)
                foreach (var entry in point.Entries)
                {
                    foreach (var pin in entry.Pins) busy.Add((entry.Slot, pin.GivenIndex, point.FirstGivenIndex));
                    busy.Add((entry.Slot, entry.EntryGivenIndex, point.FirstGivenIndex));
                    for (int g = entry.RestFromGivenIndex(point.FirstGivenIndex);
                         g < entry.EntryGivenIndex; g++)
                        busy.Add((entry.Slot, g, point.FirstGivenIndex));
                    int half = entry.HalfRestGivenIndex(point.FirstGivenIndex);
                    if (half >= 0) busy.Add((entry.Slot, half, point.FirstGivenIndex));
                }

            int interior = 0, untouched = 0, thinned = 0, dropped = 0, crossed = 0;
            var planned = new HashSet<int>(cadencePlans.Select(c => c.Phrase));
            var result = new List<CadencePlanEntry>(cadencePlans.Count);
            for (int q = 0; q < phraseCount; q++)
            {
                bool isInterior = q + 1 < layout.PointOfPhrase.Count
                    && layout.PointOfPhrase[q + 1] == layout.PointOfPhrase[q];
                // A close inside a point with no plan at all: every voice
                // sings through it.
                if (isInterior && !planned.Contains(q) && voiceCount > 0)
                    through[q] = Enumerable.Range(0, voiceCount).ToArray();
            }
            foreach (var cadence in cadencePlans)
            {
                int q = cadence.Phrase;
                bool inRange = q >= 0 && q < phraseCount && lastOf[q] >= 0;
                bool isInterior = inRange && q + 1 < layout.PointOfPhrase.Count
                    && layout.PointOfPhrase[q + 1] == layout.PointOfPhrase[q];
                bool isPointEnd = inRange && !isInterior && q < phraseCount - 1;
                if (!isInterior && !isPointEnd) { result.Add(cadence); continue; }
                int zoneFrom = Math.Max(firstOf[q], lastOf[q] - 2), zoneTo = lastOf[q];
                var busyHere = busy
                    .Where(b => b.PointFirst <= zoneTo && b.Given >= zoneFrom && b.Given <= zoneTo)
                    .Select(b => b.Slot).ToHashSet();
                var voices = cadence.Voices.Where(v => !busyHere.Contains(v.Slot)).ToList();
                if (isInterior)
                {
                    interior++;
                    bool keep = voices.Count >= 2;
                    if (voices.Count == cadence.Voices.Count) untouched++;
                    else if (keep) thinned++;
                    else dropped++;
                    if (keep) result.Add(voices.Count == cadence.Voices.Count ? cadence : cadence with { Voices = voices });
                    // Every voice without a role here sings through.
                    var roles = keep ? voices.Select(v => v.Slot).ToHashSet() : new HashSet<int>();
                    int count = Math.Max(voiceCount, cadence.Voices.Count == 0 ? 0 : cadence.Voices.Max(v => v.Slot) + 1);
                    through[q] = Enumerable.Range(0, count).Where(s => !roles.Contains(s)).ToArray();
                }
                else
                {
                    // A point's last close: only the voices still stating
                    // its soggetto past it sing through; the others close.
                    if (voices.Count == cadence.Voices.Count) { result.Add(cadence); continue; }
                    crossed++;
                    if (voices.Count >= 1) result.Add(cadence with { Voices = voices });
                    through[q] = cadence.Voices.Where(v => busyHere.Contains(v.Slot)).Select(v => v.Slot).ToArray();
                }
            }
            summary = new Summary(interior, untouched, thinned, dropped, crossed);
            return result;
        }
    }

    /// <summary>The florid vocabulary's banned melodic moves, SIGNED
    /// (ISS-132(a), 2026-08-04): the tritone, the sevenths, the major sixth in
    /// EITHER direction, the minor sixth DESCENDING, and anything beyond the
    /// octave. Practice permits the minor sixth ascending only; the direction
    /// blindness of the old absolute-value list is what let the m48–49
    /// descending sixth through. The engine's gate and the planner's own
    /// verification both call this one predicate.</summary>
    public static class FloridMelodicBan
    {
        public static bool Bans(int signedMove)
        {
            int size = Math.Abs(signedMove);
            if (size == 6 || size == 9 || size == 10 || size == 11) return true;
            if (size > 12) return true;
            return signedMove == -8; // the descending minor sixth
        }

        /// <summary>Ruling C187 (2026-12-13): two leaps in a row the SAME way (each more than a
        /// whole tone) that Palestrina does not make. In the 218,926 pairs of moves of his 499
        /// four-voice movements two leaps one way stand together at a tritone in 4, at a major
        /// seventh in 9, at more than an octave in 8, at two major thirds in none, and at an
        /// octave by way of a sixth (a major third and a minor sixth, in either order) in none.
        /// Both moves are signed.</summary>
        public static bool BansTwoLeaps(int first, int second)
        {
            if (Math.Abs(first) <= 2 || Math.Abs(second) <= 2 || (first > 0) != (second > 0)) return false;
            int together = Math.Abs(first + second);
            return together is 6 or 11 || together > 12
                || (Math.Abs(first) == 4 && Math.Abs(second) == 4)
                || (together == 12 && Math.Abs(first) is 4 or 8);
        }

        /// <summary>Two leaps in a row the same way (each more than a whole tone) that together
        /// make neither a fifth nor an octave. Both moves are signed.</summary>
        public static bool IsSecondLeapOutsideFifthAndOctave(int first, int second)
            => Math.Abs(first) > 2 && Math.Abs(second) > 2 && (first > 0) == (second > 0)
               && Math.Abs(first + second) is not (7 or 12);
    }
}
