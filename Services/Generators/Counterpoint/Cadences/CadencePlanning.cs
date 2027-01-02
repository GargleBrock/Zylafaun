using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    // ─────────────────────────────────────────────────────────────────────────
    // The Cadence and Musica-Ficta Obligation Engine (rulings C19/C20; plan in
    // Design, etc/CADENCE_AND_FICTA_ENGINE_PLAN.md; corpus §IV Phase-1 engine 7).
    //
    // The measured failure it corrects: the search chose each voice's closing
    // tone independently by summed prices at its own last attack, so the
    // mutually dependent cadence roles were never planned together — the
    // cheapest legal close was a parallel-octave arrival, the final sonority
    // was bare octaves, the bass closed by unplanned leaps, and the suspension
    // shapes at penultimates produced rest-holes instead of ties.
    //
    // The corpus's model (II.14.D): a cadence is a DIRECTED TWO-VOICE CORE
    // expanding or contracting to a perfect consonance; supporting voices are
    // added without obscuring it; musica ficta creates the directed semitone —
    // as a LOCAL OBLIGATION (II.13.F.3), which is why ficta is planned here
    // and not licensed blanket-wise.
    //
    // The planner is a PURE function of (given voice, phrases, free slots,
    // mode, options, seed) — no search state, no UI (ruling D78). It emits
    // per-phrase plans; the engine realizes them as pinned tones and
    // prescribed rhythm shapes with a per-phrase abandonment fallback.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>How conclusively a phrase closes (corpus II.14.D.4/5). The
    /// piece final is Full; interior phrases are Weakened until the user rules
    /// on evasion (C20.2 — the grade question is not yet understood/ruled, so
    /// no Evaded grade exists yet).</summary>
    public enum CadenceGrade { Full, Weakened }

    /// <summary>Ruling C156 eleventh amendment (2026-11-27, his "Can we get any closer to
    /// Palestrina's numbers, where they're so far off?"): two experiments on their own
    /// switches of the style's Cadence profile, both off as shipped.
    /// <para><paramref name="SuspensionAtThePhrygianClose"/>: the cantizans suspension is
    /// staged where the chant comes down a SEMITONE onto its last note of the phrase (the
    /// voice above then rises a whole tone: the 7-6 suspension of the Phrygian close). In
    /// Palestrina's four-voice movements the stepping voice comes down a semitone in 16.8%
    /// of the suspension cadences that have one (1.04 a movement).</para>
    /// <para><paramref name="SuspensionCadencesOnOtherDegrees"/>: the suspension is staged
    /// at a close inside the piece where the chant's phrase ends on a degree other than the
    /// mode's final, and where it is staged the close takes the Full grade (so it is not
    /// evaded); every other such close stays Weakened as ruling C139 has it. In his
    /// movements 58.9% of the suspension cadences fall on a degree other than the final
    /// (4.45 a movement: the fifth 24.4%, the fourth 14.6%, the third 6.6%, the second
    /// 5.0%, the sixth 4.5%, the seventh 3.8%).</para>
    /// <para>Twelfth amendment (2026-11-28, his "yes, build it on its own switch and
    /// measure"), a third experiment, off as shipped:
    /// <paramref name="SuspensionCadencesBetweenTwoWrittenVoices"/>: at a close inside the
    /// piece where no suspension is staged against the chant as the stepping voice, two
    /// written voices make the suspension cadence while the chant holds another tone of it
    /// (<see cref="CadenceBetweenWrittenVoices"/>), at
    /// <paramref name="BetweenTwoWrittenVoicesShare"/> of the closes that fit. The planner
    /// reads with it the style's <paramref name="LeadingNoteTritoneShare"/> (the case in
    /// which the leading note stands a tritone from the chant's tone) and the style's
    /// cadence <paramref name="DegreeShares"/> (scale steps above the final, each with its
    /// share; null = every degree alike).</para>
    /// <para>Ruling C180 first amendment (2026-12-08, his finding "these pieces have no full
    /// cadence"), an experiment, off as shipped:
    /// <paramref name="RisingVoiceClosesInItsOwnRange"/>: where the frame is silent and the
    /// tone an octave above the frame's closing tone lies outside the range of the voice
    /// that would rise onto it, that voice closes on the highest tone of the same name its
    /// range holds, in place of taking no part at all (without it 39 in 100 of the planned
    /// cadences hold no rising voice, and so no suspension).
    /// The second experiment of that amendment, the lowest voice holding its tone under
    /// the suspension, is the rule since the eighth amendment (2026-12-29) and no value of
    /// the style: see <see cref="CadencePlanner.Plan"/>.</para></summary>
    public sealed record CadenceExperiments(
        bool SuspensionAtThePhrygianClose = false, bool SuspensionCadencesOnOtherDegrees = false,
        bool SuspensionCadencesBetweenTwoWrittenVoices = false,
        double BetweenTwoWrittenVoicesShare = 1.0,
        double LeadingNoteTritoneShare = 1.0,
        IReadOnlyList<(int Steps, double Share)>? DegreeShares = null,
        bool RisingVoiceClosesInItsOwnRange = false,
        // C180 second amendment: the share of the closes inside the piece that are carried
        // out as full cadences, by the degree the close stands on, where the frame is
        // silent. 1 = every one that the rules above make full (as before).
        double FullCadenceShareOnTheFinal = 1.0,
        double FullCadenceShareOnTheFifth = 1.0,
        double FullCadenceShareOnOtherDegrees = 1.0,
        // C204 twenty-third amendment: the share of the full stops inside the piece whose
        // cadence is made with a suspension, where the frame is silent; at the others the
        // rising voice comes to its closing tone with no held tone before it. 1 = every one
        // that admits a suspension (as before).
        double SuspensionAtAFullStopShare = 1.0,
        // C180 third amendment: the share of the full cadences inside the piece at which
        // the lowest voice comes to its closing tone by a whole-tone step from above (the
        // held tone a seventh over it, resolving to a sixth), in place of leaping from the
        // fifth above or the fourth below; where the frame is silent. 0 = never (as
        // before: the step only where neither leap fits).
        double LowestVoiceStepsDownUnderTheSuspensionShare = 0.0,
        // C200 first amendment: the share of the full cadences inside the piece at which, the
        // lowest voice coming from the fifth above, a voice between it and the rising voice
        // steps down onto the closing tone; where the frame is silent. 0 = not planned.
        double InnerVoiceStepsDownUnderTheSuspensionShare = 0.0,
        // Ruling C188 (2026-12-13), on a switch, 0 as shipped: the share of the cadences of
        // the first kind at which one formula is drawn for the three lower voices
        // (CadenceFormulaPlanner), the voice that rises being drawn there by its
        // place among the three upper voices; the share at which the formula's third is
        // raised to major where the scale's is minor; the style's libraries.
        double CadenceFormulaShare = 0.0,
        double CadenceFormulaThirdRaisedShare = 0.25,
        IReadOnlyList<CadenceFormulaLibrary>? CadenceFormulaLibraries = null,
        // C180 tenth amendment (2026-12-31): the share of the full cadences inside the piece at
        // which the highest voice steps down onto the closing tone and a voice under it holds
        // the note and rises (a second resolving to a third), the lowest voice leaping; where
        // the frame is silent. 0 = never (as before: the held note always above the step).
        double VoiceAboveStepsDownOverTheSuspensionShare = 0.0,
        // Ruling C222 (2026-12-31): false = that share is read as 0 in a piece written around
        // notes that stand on the page (a melody in the score); true = there too.
        bool VoiceAboveStepsDownAlsoAroundAGivenMelody = false,
        // C204 thirtieth amendment (2026-12-31, Gesualdo's; 0 elsewhere): the share of the cadences
        // at which an inner voice, not the highest, rises by step onto the goal, and of those the
        // share at which it is the lower of the inner voices; where the frame is silent.
        double InnerVoiceRisesToTheGoalShare = 0.0,
        double LowerInnerVoiceRisesShare = 0.0,
        // The same amendment: the figures the style's formulas are drawn and held by (null =
        // those fitted to Palestrina).
        CadenceFormulaFitting? CadenceFormulaFitting = null)
    {
        /// <summary>C204 thirtieth amendment: the formulas are the style's own, and not
        /// Palestrina's. What was fitted to his does not act on them: the rising voice stays the
        /// one the cadence's plan names, and the search's rules for the chords of his formula
        /// cadences are not in force.</summary>
        public bool OwnCadenceFormulas => CadenceFormulaLibraries is { } own
            && !ReferenceEquals(own, PalestrinaCadenceFormulas.Libraries);
    }

    /// <summary>The classical cadence role a planned voice carries.
    /// Values are persisted in the D124 note-role record (the counterpoint
    /// payload view encodes them): append-only, never renumber.</summary>
    public enum CadenceRole
    {
        /// <summary>The rising stepwise close onto the final's octave — the
        /// voice that carries the subsemitonium (and the suspension when the
        /// grade asks one).</summary>
        Cantizans = 0,
        /// <summary>The bass close: the fifth above the final falling to it
        /// (or the fourth below rising) — the licensed cadential leap.</summary>
        Basizans = 1,
        /// <summary>The completing voice: closes on the tone that completes
        /// the final sonority (normally the fifth); may leap to it under the
        /// plan (ruling C20.4).</summary>
        Altizans = 2,
        /// <summary>A plain stepwise close (the fallback role when a
        /// characteristic approach is unreachable).</summary>
        StepClose = 3,
    }

    /// <summary>The device a planned voice realizes at the close.
    /// Values are persisted in the D124 note-role record: append-only.</summary>
    public enum CadenceDevice { None = 0, Suspension = 1 }

    /// <summary>A rhythm shape the plan prescribes for one given note of one
    /// voice (overrides the florid chooser there).</summary>
    public readonly record struct PlannedShape(int GivenIndex, GivenNoteRhythm Shape);

    /// <summary>A pitch the plan pins at one attack of one voice.
    /// <paramref name="AttackOrdinal"/> is the 0-based attack within the given
    /// note; −1 means the voice's LAST attack in that given note (used where
    /// the shape is left to the chooser).
    /// <para>D124 Stage C derivation fields — set by the IMITATION planner
    /// only, defaults on every cadence pin: <paramref name="SourceGiven"/> is
    /// the given note this tone was derived from (−1 = derived from no given
    /// note), from which emission reads the frozen-source index and the
    /// Identical/Transposed relation; <paramref name="StatementTone"/> marks a
    /// soggetto-statement member (breath and body tones), which carries the
    /// phrase soggetto's figure tag — an interior adherence pin (C24) carries
    /// provenance but no figure.</para>
    /// <para><paramref name="ClosingTone"/> (his ruling 2026-08-21) marks the
    /// pin that is the tone the plan CLOSES ON, as against a pin performing
    /// the role's approach — the cantizans pins its rising subsemitonium and
    /// its closing tone, and the emitted annotation must not call the arrival
    /// by the approach's role name.</para>
    /// <para><paramref name="Fallbacks"/> (ruling C146 first amendment,
    /// 2026-11-19 night): where not null, the search, finding this tone refused
    /// past its limit, tries these tones here in turn and, when they are spent,
    /// leaves this place free — the voice's OTHER planned tones standing —
    /// instead of giving up the voice's whole plan for the phrase. Set only on
    /// the approach of the voice taking the major third of the piece's last
    /// sonority, and (ruling C181) on the approach to a sharpened note.</para>
    /// <para><paramref name="StepApproach"/> (ruling C181, 2026-12-11): the minim before a
    /// cadence's sharpened note, planned by <see cref="SharpenedNoteApproachPlanner"/>; the
    /// voices generated before it are judged against it, and against the sharpened note
    /// after it, for the half bar each sounds only.</para>
    /// <para><paramref name="ChromaticTurn"/> (ruling C204 first amendment, 2026-12-24): a tone
    /// of the second triad of a chromatic turn (<see cref="ChromaticTurnPlanner"/>); the voice
    /// may come to it by the chromatic semitone, which the search refuses everywhere else.</para></summary>
    public readonly record struct PlannedPitch(
        int GivenIndex, int AttackOrdinal, int Pitch,
        int SourceGiven = -1, bool StatementTone = false, bool ClosingTone = false,
        IReadOnlyList<int>? Fallbacks = null, bool StepApproach = false, bool ChromaticTurn = false);

    /// <summary>One free voice's part of a phrase's cadence plan.
    /// <para><paramref name="Binding"/> (ruling C150, 2026-11-21): the search does
    /// not give this voice's planned tones up at the count of refusals at which it
    /// gives up any other planned tone, but at a far higher one, so that it goes
    /// back over the notes before them first. Set only on the voice taking the
    /// major third of the piece's last sonority, under the procedure
    /// <see cref="LastCloseProcedure.MajorThirdFirst"/>.</para>
    /// <para><paramref name="RestGiven"/> and <paramref name="LeadingNoteTritonePartner"/>
    /// (ruling C156 eighth amendment, 2026-11-26): the given notes at which this voice
    /// is planned silent, and whether this voice holds the note that stands a tritone
    /// from the cadence's leading note. Both are set only by
    /// <see cref="CadencePlanner.PlanLeadingNoteTritones"/>.</para>
    /// <para><paramref name="Yielding"/> (ruling C188, 2026-12-14): the search gives this
    /// voice's planned tones up at a lower count of refusals than any other planned tone's
    /// (<c>JointVoiceSearchEngine.YieldingPinFailureLimit</c>). Set on a cadence formula's parts
    /// for the voices that are neither the rising voice nor the lowest.</para>
    /// <para><paramref name="RequiredTones"/> (ruling C188 seventh amendment, 2026-12-14): the
    /// tones this voice is to sound through stretches of time, in whatever rhythm the
    /// search writes (<see cref="RequiredTone"/>). A cadence formula's parts for the voices
    /// that are neither the rising voice nor the lowest are given so, and hold no pin and
    /// no rhythm of their own.</para></summary>
    public sealed record CadenceVoicePlan(
        int Slot,
        CadenceRole Role,
        CadenceDevice Device,
        IReadOnlyList<PlannedShape> Shapes,
        IReadOnlyList<PlannedPitch> Pins,
        bool Binding = false,
        IReadOnlyList<int>? RestGiven = null,
        bool LeadingNoteTritonePartner = false,
        bool Yielding = false,
        IReadOnlyList<RequiredTone>? RequiredTones = null);

    /// <summary>
    /// A tone a plan requires of one voice for a stretch of time (ruling C188 seventh
    /// amendment, 2026-12-14): every note of the voice that sounds at any moment from
    /// <paramref name="StartChronons"/> up to <paramref name="EndChronons"/> is on
    /// <paramref name="Pitch"/>. Nothing is said of the note's rhythm: it may begin before
    /// the stretch, be struck inside it, or be sung as several notes of that pitch. Where
    /// the search finds no such note it gives the voice's part up, as it gives up a pinned
    /// tone (<c>JointVoiceSearchEngine.RequiredToneFailureLimit</c>).
    /// <para><paramref name="HeldThroughChronons"/>: a moment inside the stretch at which the
    /// voice strikes no note: the note it sings there began before and sounds on through
    /// it (a formula's fourth held over the arrival, which struck again there would be an
    /// unprepared dissonance). -1 = none.</para>
    /// <para><paramref name="AnyOctave"/> (2026-12-14, his order to bring the chord under the
    /// sharpened note to Palestrina's rate): the tone is required by its NOTE NAME: the
    /// voice may sing it in any octave of its range that lies above
    /// <paramref name="Above"/> (the lowest voice's note there, so that the lowest voice
    /// stays the lowest); <paramref name="Pitch"/> is then the octave the planner would
    /// take, read by the voices generated before.</para>
    /// <para><paramref name="MayBeHeldInto"/> (ruling C188 tenth amendment, 2026-12-14): the
    /// voice's note from before the stretch may be HELD through it, to the stretch's end,
    /// in place of a note struck at its start: a formula's fourth held over the arrival
    /// for a minim (the stretch then names the note the voice sings where it does not
    /// hold: the third), or its fifth held on. The search prefers the held note and
    /// strikes the stretch's own tone where the held note is not permitted.</para>
    /// </summary>
    public readonly record struct RequiredTone(long StartChronons, long EndChronons, int Pitch, long HeldThroughChronons = -1,
        bool AnyOctave = false, int Above = int.MinValue, bool MayBeHeldInto = false);

    /// <summary>One phrase's cadence plan.
    /// <para><paramref name="BetweenWrittenVoices"/> (ruling C156 twelfth amendment,
    /// 2026-11-28): the cadence is made by two written voices while the chant holds
    /// another tone of it (<see cref="CadenceBetweenWrittenVoices"/>);
    /// <paramref name="ClosingTone"/> is then the arrival tone of those two voices, not
    /// the chant's last note.</para>
    /// <para><paramref name="LineEnding"/> (ruling C179, 2026-12-07): the close is planned at
    /// a voice's line ending, its last bar before a rest (<see cref="LineEndingClosePlanner"/>),
    /// not at the phrase's end: <paramref name="Phrase"/> is then the phrase the arrival's
    /// bar lies in, <paramref name="ClosingTone"/> the falling voice's arrival tone, and
    /// the search gives its two voices' tones up apart from the phrase's own plan.</para></summary>
    public sealed record CadencePlanEntry(
        int Phrase,
        CadenceGrade Grade,
        int ClosingTone,
        IReadOnlyList<CadenceVoicePlan> Voices,
        bool BetweenWrittenVoices = false,
        bool LineEnding = false);

    /// <summary>
    /// The planner's user-facing values — practice-supported defaults, all
    /// settable (ruling C20.6, the standing "musical playground, not
    /// enforcer" philosophy: values are data, never hardcoded theory). The
    /// interior-grade (evasion) knob is deliberately ABSENT until ruling
    /// C20.2 is answered.
    /// </summary>
    public sealed record CadencePlannerOptions(
        bool PlanCadences = true,
        // Corpus II.14.D.5: the strongest close belongs to the largest
        // division — the piece final takes the Full grade.
        bool PieceFinalIsFull = true,
        // A Full grade stages the cadential suspension when its preparation
        // and resolution are consonant where they must be (practice: the
        // syncope is the mature style's cadence motor).
        bool SuspensionsAtFullGrades = true,
        // Ruling C20.4, unit re-ruled by C68 (2026-08-26): the completing
        // voice may leap onto its PLANNED closing tone, bounded by this
        // DIATONIC INTERVAL ordinal (3 = a third, 5 = a fifth, 8 = an
        // octave), interpreted through the deployed idiom's scale. The
        // engine enforces it at the cadence-pinned closing attack: within
        // the limit the pin is licensed, beyond it the cadence-leap
        // refusal stands and the phrase's plan falls to the abandonment
        // valve. Default 5 — the fifth C20.4 names.
        int FillLeapLimitInterval = 5,
        // Ruling C139 (2026-11-17, his "only those where the chant lands on
        // the final"): a phrase end inside the piece takes the Full grade
        // where the chant's last note of the phrase is the mode's final (any
        // octave), and the Weakened grade everywhere else.
        bool FullWhereChantLandsOnFinal = true)
    {
        public static CadencePlannerOptions PracticeDefault { get; } = new();
    }

    /// <summary>Ruling C146 (2026-11-19): the ways the lowest voice comes to the
    /// piece's LAST sonority, as shares of Palestrina's four-voice movements of
    /// one mode: from the fifth above the final (falling a fifth or rising a
    /// fourth), from the fourth above it (rising a fifth or falling a fourth: the
    /// plagal close), and by step from the tone above (the mode's own second, a
    /// semitone in Phrygian). The rest of his movements come another way (from
    /// the tone below, the final itself, rarer leaps) and are not planned; the
    /// three shares are drawn among in their own proportions.
    /// <paramref name="FifthFalls"/> is the share of the closes from the fifth
    /// in which the lowest voice falls a fifth (the rest rise a fourth);
    /// <paramref name="FourthRisesAFifth"/> the share of the closes from the
    /// fourth in which it rises a fifth (the rest fall a fourth).
    /// <paramref name="ThirdFromTheFifth"/>, <paramref name="ThirdFromTheFourth"/> and
    /// <paramref name="ThirdByStep"/>: the share of the closes of each way whose last
    /// sonority holds a major third (the C143 draw, read by the way the lowest voice
    /// came).
    /// <para>First amendment (2026-11-19 night): <paramref name="ThirdAfterTheFifth"/>,
    /// <paramref name="ThirdAfterTheFourth"/> and <paramref name="ThirdAfterAStep"/> give,
    /// for each way, how his voice on the last major third reaches it; null = the
    /// approach is not planned for that way. <paramref name="WayOrder"/> and
    /// <paramref name="ThirdKept"/> are set by the composer only, when it writes the
    /// close again because the planned third was lost: the ways to try in that order
    /// (0 from the fifth, 1 from the fourth, 2 by step) in place of the drawn one, and
    /// the major third planned whatever the way's share.</para></summary>
    public sealed record LastBassWays(
        double FromTheFifth, double FromTheFourth, double ByStepFromAbove,
        double FifthFalls, double FourthRisesAFifth,
        double ThirdFromTheFifth, double ThirdFromTheFourth, double ThirdByStep,
        ThirdApproachShares? ThirdAfterTheFifth = null,
        ThirdApproachShares? ThirdAfterTheFourth = null,
        ThirdApproachShares? ThirdAfterAStep = null,
        IReadOnlyList<int>? WayOrder = null,
        bool ThirdKept = false)
    {
        /// <summary>The approach shares for the way whose approach lies
        /// <paramref name="semitonesAbove"/> above the final (7, 5, or 1 or 2).</summary>
        public ThirdApproachShares? ThirdApproachFor(int semitonesAbove) => semitonesAbove switch
        {
            7 => ThirdAfterTheFifth,
            5 => ThirdAfterTheFourth,
            1 or 2 => ThirdAfterAStep,
            _ => null,
        };
    }

    /// <summary>Ruling C146 first amendment (2026-11-19 night): how Palestrina's voice
    /// on the major third of the piece's last sonority reaches it, as shares among his
    /// voices that close on it after one way of the lowest voice: from the second above
    /// the final (a step up), from the fourth (a step down), from the fifth (a third
    /// down), or from the third itself (held over or struck again). Measured on his
    /// four-voice movements (<c>HarmonicFlowComparisonProbe.DumpFinalCloseVoices</c>).
    /// No other approach occurs in them.</summary>
    public sealed record ThirdApproachShares(
        double FromTheSecond, double FromTheFourth, double FromTheFifth, double Itself);

    /// <summary>The larger divisions of the given chant (ruling C139 first
    /// amendment, 2026-11-17): a group of phrases closed by a long rest in the
    /// chant. Told from the chant's own notes, like its phrases (C126 step 3),
    /// so nothing travels beside the melody: a rest of
    /// <see cref="DivisionRest"/> or more between two phrases ends a division;
    /// a shorter rest ends a phrase only.</summary>
    public static class ChantDivisions
    {
        /// <summary>[DESIGNER] Two semibreves (two bars of the even bar clock):
        /// the ordinary phrase breath is a minim to a semibreve, so twice the
        /// longest of those.</summary>
        public const long DivisionRest = 2 * (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        /// <summary>True when the rest between <paramref name="lastOfPhrase"/>
        /// (the last given note of a phrase) and <paramref name="firstOfNext"/>
        /// (the first of the next) ends a larger division.</summary>
        public static bool EndsDivision(VoiceEvent lastOfPhrase, VoiceEvent firstOfNext) =>
            firstOfNext.StartChronons - (lastOfPhrase.StartChronons + lastOfPhrase.LengthChronons) >= DivisionRest;

        /// <summary>Ruling C182 (2026-12-12, an experiment of the technique By length pitch
        /// together): true where the plan's line holds a FULL STOP between two phrases: the
        /// last note of the one is two semibreves long (every voice sings it as one breve)
        /// and exactly one semibreve of silence stands before the first note of the next.
        /// Told from the line itself, so nothing travels beside it; the planners read it
        /// only where the technique says full stops are planned.</summary>
        public static bool EndsWithAFullStop(VoiceEvent lastOfPhrase, VoiceEvent firstOfNext)
        {
            long semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            return lastOfPhrase.LengthChronons == 2 * semibreve
                && firstOfNext.StartChronons - (lastOfPhrase.StartChronons + lastOfPhrase.LengthChronons) == semibreve;
        }

        /// <summary>Ruling C182: the phrases of the line that end in a full stop
        /// (<see cref="EndsWithAFullStop"/>), by phrase index.</summary>
        public static IReadOnlySet<int> FullStopPhrases(IReadOnlyList<VoiceEvent> line, IReadOnlyList<(ulong Start, ulong End)> phrases)
        {
            var stops = new HashSet<int>();
            int PhraseOf(long start)
            {
                int p = 0;
                for (int i = 0; i < phrases.Count; i++)
                    if (phrases[i].Start <= (ulong)start) p = i; else break;
                return p;
            }
            for (int g = 0; g + 1 < line.Count; g++)
            {
                int p = PhraseOf(line[g].StartChronons);
                if (PhraseOf(line[g + 1].StartChronons) != p && EndsWithAFullStop(line[g], line[g + 1])) stops.Add(p);
            }
            return stops;
        }
    }

    /// <summary>Builds the per-phrase cadence plans (deterministic). The seed
    /// draws the completing voices' closing tones where the chant does not
    /// sound (ruling C97); every other decision is forced.</summary>
    public static class CadencePlanner
    {
        private const long Semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        /// <param name="cantusSounds">True for the retained cantus (the chant
        /// sounds; planned tones are verified against its penultimate). False
        /// for the DISSOLVED cantus (rulings C17/C21): the chant is a silent
        /// scaffold — the vs-chant side and consonance tests stand down, and
        /// the cantizans suspension's strike-dissonance test reads the PLANNED
        /// BASS APPROACH tone instead of the chant's penultimate (the bass
        /// role is planned first for exactly that).</param>
        public static IReadOnlyList<CadencePlanEntry> Plan(
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            ModeContext mode,
            CadencePlannerOptions options,
            long seed,
            bool cantusSounds = true,
            double? lastSonorityMajorThirdShare = null,
            LastBassWays? lastBassWays = null,
            LastCloseProcedure lastCloseProcedure = LastCloseProcedure.LowestVoiceFirst,
            ThirdVoiceShares? lastThirdVoice = null,
            CadenceExperiments? experiments = null,
            IReadOnlySet<int>? fullStopPhrases = null,
            // Ruling C202: the style's shares of the closing tones, and the lowest note of the
            // style's music (VoiceRangeProfile.LowestNote); null = Palestrina's.
            CadenceProfile? style = null, int? lowestNoteOfTheStyle = null)
        {
            if (cf is null) throw new ArgumentNullException(nameof(cf));
            if (phrases is null) throw new ArgumentNullException(nameof(phrases));
            if (freeSlots is null) throw new ArgumentNullException(nameof(freeSlots));
            if (!options.PlanCadences || cf.Count == 0 || freeSlots.Count == 0)
                return Array.Empty<CadencePlanEntry>();

            // Ruling C206: a style that hands in no cadence values keeps the top voice's closes.
            double onItsHighestNoteShare = style?.TopVoiceClosesOnItsHighestNoteShare ?? 1.0;
            style ??= PalestrinaCorpusProfiles.Cadence;
            int lowestNote = lowestNoteOfTheStyle ?? PalestrinaCorpusProfiles.VoiceRanges.LowestNote;
            int phraseCount = Math.Max(1, phrases.Count);

            // Phrase membership and the last three given notes of each phrase
            // (the same start-based arithmetic the engine's grid uses).
            int PhraseOf(long start)
            {
                int p = 0;
                for (int i = 0; i < phrases.Count; i++)
                    if (phrases[i].Start <= (ulong)start) p = i; else break;
                return p;
            }
            var phraseOf = new int[cf.Count];
            for (int g = 0; g < cf.Count; g++) phraseOf[g] = PhraseOf(cf[g].StartChronons);
            var lastOf = new int[phraseCount];
            for (int p = 0; p < phraseCount; p++) lastOf[p] = -1;
            for (int g = 0; g < cf.Count; g++) lastOf[phraseOf[g]] = g;

            // The voice roles by register: the bottommost free slot is the
            // bass; the topmost is the cantizans candidate; anything between
            // completes the sonority.
            var everyVoiceByCenter = Enumerable.Range(0, freeSlots.Count)
                .OrderByDescending(i => (freeSlots[i].Window.Lowest + freeSlots[i].Window.Highest) / 2.0)
                .ToList();

            // Ruling C97: the completing voices' closing tones are drawn
            // where the chant does not sound — a stream of its own off the
            // piece's seed, so no other seeded choice changes.
            var closeDraw = new Random(unchecked((int)(seed ^ (seed >> 32)) ^ 0x2C97));
            // 2026-11-05 (the top voice's close drawn from the corpus): its own
            // stream, so the C97 draws of the completing voices stay as they were.
            var topDraw = ProbeTopVoiceCloseDraw
                ? new Random(unchecked((int)(seed ^ (seed >> 32)) ^ 0x2116)) : null;
            // Ruling C143 (2026-11-19): whether the piece's last sonority holds a
            // major third, drawn once at Palestrina's share for the piece's mode
            // (the style's CadenceProfile, handed in by the composer) — a stream
            // of its own, so no other seeded choice changes. Null = the style
            // states none: the completing voices close as C97 draws them.
            double? pieceEndThirdShare = ProbeLastSonorityMajorThirdShare is double probed
                ? (probed < 0 ? null : probed)
                : lastSonorityMajorThirdShare;
            bool pieceEndRule = pieceEndThirdShare is not null;
            double pieceEndThirdRoll = new Random(unchecked((int)(seed ^ (seed >> 32)) ^ 0x3A1D)).NextDouble();
            bool pieceEndHoldsThird = pieceEndRule && pieceEndThirdRoll < pieceEndThirdShare!.Value;
            bool pieceEndThirdPlaced = false;
            // Ruling C146 (2026-11-19): the lowest voice's way into the piece's
            // last sonority, drawn at Palestrina's rates for the piece's mode (the
            // style's CadenceProfile, handed in by the composer) — a stream of its
            // own, so no other seeded choice changes. Null = the style states none:
            // the bass comes from the fifth, as before.
            var bassWays = ProbeLastBassWaysOff ? null : ProbeLastBassWays ?? lastBassWays;
            // Seeded through a mixing function, not by XOR with a constant like the
            // older streams: the first draws of two streams seeded s ^ A and s ^ B
            // move together from seed to seed, and the way and the major third were
            // found drawn together so (Dorian, seeds 101 to 172: the step closes,
            // drawn from the top of the way's range, took a third in 1 of 16 against
            // his 31%). The third at the piece's end is drawn from this same stream,
            // first, where the style states ways.
            var bassWayDraw = bassWays is null ? null : MixedStream(seed, 0x4B55);
            double wayThirdRoll = bassWayDraw?.NextDouble() ?? 0;
            // Ruling C150 (2026-11-21): the procedure the style's data names for the
            // piece's mode. Under MajorThirdFirst the last sonority always holds the
            // major third, the voice taking it is drawn at his shares for the mode —
            // a stream of its own, so no other seeded choice changes — and its two
            // tones are binding. It stands only where the chant does not sound (the
            // completing voices are planned only there, ruling C97) and the style
            // rules the last sonority.
            bool thirdFirst = lastCloseProcedure == LastCloseProcedure.MajorThirdFirst
                && pieceEndRule && !cantusSounds && !ProbeLastCloseLowestVoiceFirst;
            double thirdVoiceRoll = thirdFirst ? MixedStream(seed, 0x150C).NextDouble() : 0;

            var plans = new List<CadencePlanEntry>(phraseCount);
            // C224 stage 2: the piece's own cadence values, which a cadence of all its voices reads.
            var styleOfThePiece = style;
            var experimentsOfThePiece = experiments;
            for (int p = 0; p < phraseCount; p++)
            {
                int last = lastOf[p];
                if (last < 0) continue;
                int penult = last - 1 >= 0 && phraseOf[last - 1] == p ? last - 1 : -1;
                if (penult < 0) continue;   // a one-note phrase takes no plan
                int antepenult = penult - 1 >= 0 && phraseOf[penult - 1] == p ? penult - 1 : -1;
                // Ruling C224 stage 2: the cadence is made by the voices ENGAGED at it. A voice
                // held silent at the phrase's last two given notes has no part; the highest and
                // the lowest of the others are its top and its lowest voice. With no voice held
                // silent these are all the voices, as before.
                var byCenter = EngagedVoices.SilentGivens is null ? everyVoiceByCenter
                    : everyVoiceByCenter.Where(s => !EngagedVoices.IsSilentIn(s, penult, last)).ToList();
                if (byCenter.Count == 0) continue;
                int topSlot = byCenter[0];
                int bottomSlot = byCenter[^1];
                // And it is planned with the style's values for the number of voices engaged at it,
                // where the style holds figures for that number (EngagedVoices.CadenceProfileFor).
                if (EngagedVoices.SilentGivens is not null && EngagedVoices.CadenceProfileFor is { } valuesFor)
                {
                    var here = byCenter.Count == everyVoiceByCenter.Count ? null : valuesFor(EngagedVoices.CountAt(last));
                    style = here ?? styleOfThePiece;
                    experiments = here is null || experimentsOfThePiece is null ? experimentsOfThePiece : here.ExperimentSwitches();
                }

                int t = cf[last].Pitch;
                int chantPenult = cf[penult].Pitch;
                // The Phrygian close: the chant itself supplies the DESCENDING
                // semitone onto the final; the ascending voice approaches by
                // whole tone and no ficta exists (corpus II.13.F).
                bool phrygian = chantPenult == t + 1;

                // Ruling C139 (2026-11-17): inside the piece a phrase closes
                // fully where the chant lands on the mode's final, and nowhere
                // else; the piece's end as before.
                bool chantLandsOnFinal = options.FullWhereChantLandsOnFinal && !ProbeNoFullOnFinal
                    && (((t - mode.Finalis) % 12) + 12) % 12 == 0;
                // Ruling C182 (an experiment, off as shipped): a phrase that ends in a full
                // stop of the plan's line closes fully, whatever degree it stands on, and
                // the share drawn below does not weaken it.
                bool fullStop = fullStopPhrases is not null && fullStopPhrases.Contains(p);
                var grade = (p == phraseCount - 1 && options.PieceFinalIsFull) || chantLandsOnFinal || fullStop
                    ? CadenceGrade.Full
                    : CadenceGrade.Weakened;
                // C156 eleventh amendment (an experiment, off as shipped): at a close
                // inside the piece on another degree the suspension may be staged too;
                // the close is graded Full only where it IS staged (below), so every
                // other such close stays Weakened and may be evaded, as before.
                bool mayCloseOnAnotherDegree = experiments is { SuspensionCadencesOnOtherDegrees: true }
                    && grade == CadenceGrade.Weakened && p < phraseCount - 1
                    && options.FullWhereChantLandsOnFinal && !ProbeNoFullOnFinal;
                // C180 second amendment (2026-12-08): with the frame silent every section of
                // the drawn plan ends where a cadence may be full, which is more full
                // cadences than Palestrina's (9.76 in 100 semibreves against 5.84 with the
                // experiments above on). A close inside the piece is carried out as a full
                // cadence at the style's share for the degree it stands on; the others are
                // Weakened and take no suspension. At shares of 1 nothing changes.
                if (experiments is not null && !cantusSounds && p < phraseCount - 1 && !fullStop
                    && (grade == CadenceGrade.Full || mayCloseOnAnotherDegree))
                {
                    int over = (((t - mode.Finalis) % 12) + 12) % 12;
                    double share = over == 0 ? experiments.FullCadenceShareOnTheFinal
                        : over == 7 ? experiments.FullCadenceShareOnTheFifth
                        : experiments.FullCadenceShareOnOtherDegrees;
                    if (share < 1.0 && LineEndingClosePlanner.Roll(seed, p, 0, 0x180) >= share)
                    {
                        grade = CadenceGrade.Weakened;
                        mayCloseOnAnotherDegree = false;
                    }
                }
                // C204 twenty-third amendment (2026-12-29, Gesualdo's; 1 as shipped): the
                // shares above pass over the full stops, so every silence of all voices came
                // after a suspension cadence (85 of 100; in his madrigals 19). At a full stop
                // the suspension is staged at the style's share; the others stay full closes,
                // with every voice's closing tone planned and nothing evaded, and the rising
                // voice comes to its tone from the step below with no held tone before it.
                bool fullStopWithoutSuspension = fullStop && !cantusSounds && p < phraseCount - 1
                    && experiments is { SuspensionAtAFullStopShare: < 1.0 }
                    && LineEndingClosePlanner.Roll(seed, p, 0, 0x212) >= experiments.SuspensionAtAFullStopShare;

                // The bass role is computed FIRST (its plan depends on nothing
                // else): in the dissolved texture the cantizans suspension's
                // strike-dissonance test sounds against the planned bass
                // approach tone rather than the silent chant. The emitted
                // order below stays register order, as before.
                var bassSpec = freeSlots[bottomSlot];
                bool pieceEnd = p == phraseCount - 1;
                // C180 third amendment (an experiment, 0 as shipped): Palestrina's lowest
                // voice leaps into the arrival at the smaller part of his full cadences;
                // at the larger part it is the voice that steps down onto the arrival
                // under the held tone (a seventh resolving to a sixth). With the frame
                // silent, at the style's share of the full cadences inside the piece the
                // lowest voice comes by a whole-tone step from above; the draw is of the
                // place.
                // C180 tenth amendment (2026-12-31, 0 as shipped): at the style's share of the full
                // cadences inside the piece the HIGHEST voice is the one that steps down onto the
                // closing tone, a voice under it holds the note and rises (a second resolving to
                // a third; laid below, where the voices' ranges are known), and the lowest voice
                // leaps. Drawn first: the share of the lowest voice's step is read at the
                // cadences this one leaves. The draw is of the place.
                // C222: not in a piece written around notes that stand on the page, unless the
                // style says so (measured: such pieces took twice as long to write with it).
                bool voiceAboveSteps = experiments is { VoiceAboveStepsDownOverTheSuspensionShare: > 0 }
                    && (experiments.VoiceAboveStepsDownAlsoAroundAGivenMelody || NotesOnThePage is not { Count: > 0 })
                    && !cantusSounds && !pieceEnd && !fullStopWithoutSuspension
                    && (grade == CadenceGrade.Full || mayCloseOnAnotherDegree)
                    && mode.IsInMode(t + 2)
                    && LineEndingClosePlanner.Roll(seed, p, 0, 0x1810) < experiments.VoiceAboveStepsDownOverTheSuspensionShare;
                bool lowestStepsDown = experiments is { LowestVoiceStepsDownUnderTheSuspensionShare: > 0 }
                    && !cantusSounds && !pieceEnd && !voiceAboveSteps
                    && (grade == CadenceGrade.Full || mayCloseOnAnotherDegree)
                    && LineEndingClosePlanner.Roll(seed, p, 0, 0x183) < experiments.LowestVoiceStepsDownUnderTheSuspensionShare;
                var (bassPlan, bassApproach) = !bassSpec.Above
                    ? PlanBass(bassSpec, bottomSlot, t, chantPenult, penult, last,
                        bassSpec.Species == SpeciesLevel.Florid, cantusSounds,
                        mode, pieceEnd ? bassWays : null, bassWayDraw, lowestNote,
                        approachOnlyByAWay: thirdFirst && pieceEnd,
                        stepDownFromAbove: lowestStepsDown)
                    : (null, null);
                // C146: where the lowest voice comes from the fourth above the
                // final (the plagal close), no voice rises by step onto the final
                // (his: in 5 to 33% of those closes by mode, nearly all of them
                // reached before the lowest voice moved); the voice that would
                // have carried the cantizans keeps the final over the lowest
                // voice's fourth instead, and the others fall to the third and
                // the fifth as the completing voices' draws place them.
                int bassFrom = bassApproach is int fromTone ? ((fromTone - t) % 12 + 12) % 12 : -1;
                bool plagal = bassFrom == 5;
                // C146: at the piece's end the major third is drawn at his share for
                // the way the lowest voice came (the same draw as C143's, read against
                // that share): he holds it in every close from the fourth, in 75 to 85%
                // of those from the fifth, and in 31 to 47% of those by step from above
                // in Dorian, Mixolydian, Lydian and Aeolian (Phrygian and Ionian 100%).
                // A test switch naming the share stands in place of it, as before.
                if (pieceEnd && pieceEndRule && bassWays is not null && bassFrom >= 0
                    && ProbeLastSonorityMajorThirdShare is null)
                    pieceEndHoldsThird = wayThirdRoll < bassFrom switch
                    {
                        7 => bassWays.ThirdFromTheFifth,
                        5 => bassWays.ThirdFromTheFourth,
                        1 or 2 => bassWays.ThirdByStep,
                        _ => pieceEndThirdShare!.Value,
                    };
                // C146 first amendment: the composer's second writing of the close keeps
                // the third that the first writing planned and lost.
                if (pieceEnd && pieceEndRule && bassWays is { ThirdKept: true } && bassFrom >= 0)
                    pieceEndHoldsThird = true;
                // C150, MajorThirdFirst: the last sonority always holds the major third.
                if (pieceEnd && thirdFirst) pieceEndHoldsThird = true;
                // C146 first amendment: how the voice taking the major third comes to it,
                // drawn at his shares for the way the lowest voice came (null = not
                // planned: no shares stated, or the test switch for the form before).
                var thirdApproach = pieceEnd && pieceEndRule && bassWays is not null && bassFrom >= 0
                    && !ProbeLastThirdApproachAsBefore
                        ? bassWays.ThirdApproachFor(bassFrom) : null;
                // C150, MajorThirdFirst: the third's approach is planned whatever the
                // lowest voice does; where its way states no shares (it came another way,
                // or its approach is not planned), his shares after his commonest way.
                if (pieceEnd && thirdFirst && thirdApproach is null && bassWays is not null)
                    thirdApproach = new[]
                        {
                            (bassWays.FromTheFifth, bassWays.ThirdAfterTheFifth),
                            (bassWays.FromTheFourth, bassWays.ThirdAfterTheFourth),
                            (bassWays.ByStepFromAbove, bassWays.ThirdAfterAStep),
                        }
                        .Where(w => w.Item2 is not null).OrderByDescending(w => w.Item1)
                        .Select(w => w.Item2).FirstOrDefault();

                var voices = new List<CadenceVoicePlan>(freeSlots.Count);
                // Ruling C97: every pitch a voice of this cadence already
                // closes on, so a completing voice never strikes it with them.
                var closesTaken = new HashSet<int>();
                if (bassPlan is not null)
                    foreach (var pin in bassPlan.Pins)
                        if (pin.ClosingTone) closesTaken.Add(pin.Pitch);
                // 2026-11-05: with the draw on, the top voice may close on the
                // third, the fifth, the tenth or the twelfth instead of the
                // final's octave; the cantizans then passes to the highest
                // inner voice whose window holds it, or stays with the top
                // voice when no inner voice can take it.
                // C180 first amendment (an experiment, off as shipped): with the frame silent
                // the rising voice may close in its own range where the octave above the
                // frame's closing tone lies outside it.
                bool ownRange = experiments is { RisingVoiceClosesInItsOwnRange: true } && !cantusSounds;
                bool HoldsRisingClose(FreeVoiceSlotSpec candidate) =>
                    (t + 12 <= candidate.Window.Highest && t + 12 >= candidate.Window.Lowest)
                    || (ownRange && RisingVoiceClose(candidate, t) is not null);
                int cantizansSlot = topSlot;
                CadenceVoicePlan? topCompleting = null;
                if (topDraw is not null && freeSlots[topSlot].Above)
                {
                    var topSpec = freeSlots[topSlot];
                    topCompleting = PlanTopVoiceClose(topSpec, topSlot, t, last,
                        topSpec.Species == SpeciesLevel.Florid, mode, topDraw, closesTaken);
                    if (topCompleting is not null)
                    {
                        cantizansSlot = -1;
                        foreach (int s in byCenter)
                        {
                            if (s == topSlot || s == bottomSlot || !freeSlots[s].Above) continue;
                            if (HoldsRisingClose(freeSlots[s]))
                            { cantizansSlot = s; break; }
                        }
                        if (cantizansSlot < 0) { topCompleting = null; cantizansSlot = topSlot; }
                    }
                }
                // Ruling C150, MajorThirdFirst: the voice taking the major third is
                // planned before the others. It is drawn among the voices above the
                // lowest at his shares for the mode by its place from the top (in his
                // Phrygian movements the top voice in 15 of 35, the voice just above the
                // lowest in 19, the second from the top in 1); a voice whose range does
                // not hold the third gives place to the next by share. Its plan is
                // binding. Where the top voice takes the third, the close on the final's
                // octave passes to the highest voice under it whose range holds it, or to
                // none.
                int thirdSlot = -1;
                CadenceVoicePlan? thirdPlan = null;
                if (pieceEnd && thirdFirst && topCompleting is null)
                {
                    var candidates = byCenter
                        .Select((slot, place) => (Slot: slot, Share: Math.Max(0, lastThirdVoice?.At(place) ?? 1.0)))
                        .Where(c => c.Slot != bottomSlot && c.Share > 0).ToList();
                    double r = thirdVoiceRoll * candidates.Sum(c => c.Share);
                    int drawn = candidates.Count - 1;
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        r -= candidates[i].Share;
                        if (r < 0) { drawn = i; break; }
                    }
                    var order = new List<int>();
                    if (drawn >= 0) order.Add(candidates[drawn].Slot);
                    order.AddRange(candidates.Where((c, i) => i != drawn)
                        .OrderByDescending(c => c.Share).Select(c => c.Slot));
                    foreach (int slot in order)
                    {
                        var spec = freeSlots[slot];
                        var asked = PlanCompletingVoice(style, spec, slot, t, last, spec.Species == SpeciesLevel.Florid,
                            mode, closeDraw, closesTaken, pieceEndThird: 1,
                            thirdFromTheFourthAt: plagal ? penult : -1,
                            lowestApproach: bassApproach,
                            thirdApproachAt: thirdApproach is not null ? penult : -1,
                            thirdApproach: thirdApproach, approachDraw: bassWayDraw);
                        if (asked is null
                            || !asked.Pins.Any(pin => pin.ClosingTone && ((pin.Pitch - t) % 12 + 12) % 12 == 4))
                            continue;
                        thirdSlot = slot;
                        thirdPlan = asked with { Binding = !ProbeLastThirdNotBinding };
                        foreach (var pin in asked.Pins)
                            if (pin.ClosingTone) closesTaken.Add(pin.Pitch);
                        break;
                    }
                    if (thirdSlot == topSlot)
                    {
                        cantizansSlot = -1;
                        foreach (int s in byCenter)
                        {
                            if (s == topSlot || s == bottomSlot || !freeSlots[s].Above) continue;
                            if (HoldsRisingClose(freeSlots[s]))
                            { cantizansSlot = s; break; }
                        }
                    }
                    ProbeLastBassTrace?.Invoke(thirdSlot < 0
                        ? "major third first: no voice's range holds the third"
                        : $"major third first: slot {thirdSlot}, place {byCenter.IndexOf(thirdSlot)} from the top");
                }
                // C180 tenth amendment: the highest voice steps down over the held note. The
                // voice that holds it is the highest voice under the top voice whose range
                // holds a tone of the goal's name with the step below it; the top voice comes
                // to the goal an octave or more above that tone, in the octave nearest its
                // range's middle, from the whole tone above, which it strikes with the
                // dissonance and holds for the bar. Only where the lowest voice leaps to the
                // goal from the fifth above or the fourth below; where no voice's range holds
                // the figure, the cadence is planned as before.
                CadenceVoicePlan? topStep = null;
                int? heldUnderTheStep = null;
                if (voiceAboveSteps && topCompleting is null && thirdSlot < 0 && cantizansSlot == topSlot
                    && freeSlots[topSlot].Above && freeSlots[topSlot].Species == SpeciesLevel.Florid
                    && bassPlan is not null && bassFrom == 7)
                {
                    var top = freeSlots[topSlot];
                    double topMiddle = (top.Window.Lowest + top.Window.Highest) / 2.0;
                    // C222: against the notes that stand on the page, the top voice's tone before
                    // the arrival through its whole bar, and its closing tone where it is struck.
                    bool TopFitsThePage(int closesOn)
                        => ClearOnThePage(cf[penult].StartChronons, cf[penult].StartChronons + cf[penult].LengthChronons, closesOn + 2)
                            && ClearOnThePage(cf[last].StartChronons, cf[last].StartChronons + 1, closesOn);
                    foreach (int s in byCenter)
                    {
                        if (s == topSlot || s == bottomSlot || !freeSlots[s].Above || freeSlots[s].Species != SpeciesLevel.Florid) continue;
                        // The held tone: the highest tone of the goal's name in this voice's range,
                        // with the step below it, over which the top voice's range holds the
                        // goal and the whole tone above it (in the same octave where no higher
                        // one fits: the two voices then close in unison).
                        int held = -1;
                        int? goal = null;
                        for (int tone = freeSlots[s].Window.Highest; tone >= freeSlots[s].Window.Lowest + 2 && goal is null; tone--)
                        {
                            if (((tone - t) % 12 + 12) % 12 != 0 || closesTaken.Contains(tone)) continue;
                            for (int c = tone; c + 2 <= top.Window.Highest; c += 12)
                                if (c >= top.Window.Lowest && !closesTaken.Contains(c) && TopFitsThePage(c)
                                    && (goal is null || Math.Abs(c - topMiddle) < Math.Abs(goal.Value - topMiddle)))
                                    goal = c;
                            if (goal is not null) held = tone;
                        }
                        if (goal is not int stepsTo) continue;
                        cantizansSlot = s;
                        heldUnderTheStep = held;
                        topStep = new CadenceVoicePlan(topSlot, CadenceRole.StepClose, CadenceDevice.None,
                            new[] { new PlannedShape(penult, GivenNoteRhythm.SingleNote), new PlannedShape(last, GivenNoteRhythm.SingleNote) },
                            new[] { new PlannedPitch(penult, 0, stepsTo + 2), new PlannedPitch(last, 0, stepsTo, ClosingTone: true) });
                        closesTaken.Add(held);
                        closesTaken.Add(stepsTo);
                        break;
                    }
                }
                // Ruling C206: where the goal stands on the highest note of the top voice's
                // range, that voice closes there at the style's share only. Elsewhere it rises
                // to the goal an octave lower, or the highest inner voice whose range holds
                // the rising step takes it and the top voice completes the chord below its
                // highest note. The draws are of the place. Where neither fits, as before.
                int? risingTone = null;
                bool topVoiceCompletes = false;
                // Ruling C207: and wherever the goal stands above the height planned for the
                // top voice in this phrase.
                int topsHighest = freeSlots[topSlot].Window.Highest, topsHeight = freeSlots[topSlot].HighestIn(p);
                int topsGoal = RisingVoiceClose(freeSlots[topSlot], t) is int own ? ownRange ? own : -1 : t + 12;
                if (!cantusSounds && topCompleting is null
                    && cantizansSlot == topSlot && freeSlots[topSlot].Above && topsGoal <= topsHighest
                    && (topsGoal > topsHeight || (onItsHighestNoteShare < 1.0 && topsGoal == topsHighest
                        && LineEndingClosePlanner.Roll(seed, p, 0, 0x206) >= onItsHighestNoteShare)))
                {
                    bool holdsTheLower = topsGoal - 14 >= freeSlots[topSlot].Window.Lowest;
                    if (holdsTheLower && LineEndingClosePlanner.Roll(seed, p, 1, 0x206) < style.TopVoiceRisesToTheLowerOctaveShare)
                        risingTone = topsGoal - 12;
                    else
                        foreach (int s in byCenter)
                        {
                            if (s == topSlot || s == bottomSlot || s == thirdSlot || !freeSlots[s].Above) continue;
                            for (int tone = Math.Min(freeSlots[s].Window.Highest, topsGoal - 1); tone >= freeSlots[s].Window.Lowest + 2; tone--)
                                if (((tone - t) % 12 + 12) % 12 == 0) { risingTone = tone; break; }
                            if (risingTone is null) continue;
                            cantizansSlot = s;
                            topVoiceCompletes = true;
                            closesTaken.Add(risingTone.Value);
                            break;
                        }
                    if (risingTone is null && holdsTheLower) risingTone = topsGoal - 12;
                    ProbeTopVoiceYields?.Invoke(risingTone is null ? "no other voice" : topVoiceCompletes ? "an inner voice rises" : "an octave lower");
                }
                // C204 thirtieth amendment (2026-12-31, Gesualdo's; 0 as shipped): at the style's
                // share of the cadences an inner voice rises to the goal, in the octave nearest the
                // middle of its range, and the top voice completes the chord, on the goal, its third
                // or its fifth at the style's weights (those of ruling C206). Which inner voice is
                // drawn at the style's share of the lower one; where that one's range holds no such
                // tone another takes it. The draws are of the place. At the piece's end too, but not
                // in the plagal close, where no voice rises.
                if (experiments is { InnerVoiceRisesToTheGoalShare: > 0 } && !cantusSounds && !plagal
                    && topCompleting is null && topStep is null && !topVoiceCompletes
                    && cantizansSlot == topSlot && freeSlots[topSlot].Above
                    && LineEndingClosePlanner.Roll(seed, p, 0, 0x2041) < experiments.InnerVoiceRisesToTheGoalShare)
                {
                    var inner = byCenter.Where(s => s != topSlot && s != bottomSlot && s != thirdSlot && freeSlots[s].Above).ToList();
                    if (LineEndingClosePlanner.Roll(seed, p, 1, 0x2041) < experiments.LowerInnerVoiceRisesShare) inner.Reverse();
                    foreach (int s in inner)
                    {
                        double middle = (freeSlots[s].Window.Lowest + freeSlots[s].Window.Highest) / 2.0;
                        int? nearest = null;
                        for (int tone = freeSlots[s].Window.Lowest + 2; tone <= freeSlots[s].Window.Highest; tone++)
                            if (((tone - t) % 12 + 12) % 12 == 0 && !closesTaken.Contains(tone)
                                && (bassApproach is not int low || tone - 2 > low)
                                && (nearest is null || Math.Abs(tone - middle) < Math.Abs(nearest.Value - middle)))
                                nearest = tone;
                        if (nearest is not int rises) continue;
                        risingTone = rises;
                        cantizansSlot = s;
                        topVoiceCompletes = true;
                        closesTaken.Add(rises);
                        break;
                    }
                }
                // C200 first amendment (Lassus's; 0 as shipped): where the lowest voice
                // leaps in from the fifth, the voice that steps down onto the goal under the
                // held tone is one between it and the rising voice, the lowest of them first
                // (his soprano holds and his tenor steps down at 60 of 100 formal cadences,
                // Pfisterer p. 230). The draws are of the place.
                CadenceVoicePlan? innerStep = null;
                bool thirdBesideIt = false;
                if (experiments is { InnerVoiceStepsDownUnderTheSuspensionShare: > 0 } && !cantusSounds && !pieceEnd
                    && topStep is null
                    && (grade == CadenceGrade.Full || mayCloseOnAnotherDegree)
                    && bassFrom == 7 && cantizansSlot >= 0 && mode.IsInMode(t + 2)
                    && LineEndingClosePlanner.Roll(seed, p, 0, 0x187) < experiments.InnerVoiceStepsDownUnderTheSuspensionShare)
                {
                    int rising = byCenter.IndexOf(cantizansSlot);
                    var inner = Enumerable.Range(0, byCenter.Count).Where(i => byCenter[i] != bottomSlot && byCenter[i] != topSlot);
                    var places = inner.Where(i => i > rising).OrderByDescending(i => i)
                        .Concat(inner.Where(i => i < rising).OrderByDescending(i => i)).ToList();
                    for (int i = 0; i < places.Count && innerStep is null; i++)
                    {
                        if (i > 0 && LineEndingClosePlanner.Roll(seed, p, i, 0x187) >= style.HigherInnerVoiceStepsDownShare) break;
                        int slot = byCenter[places[i]];
                        bool descends = LineEndingClosePlanner.Roll(seed, p, 10 + i, 0x187) < style.InnerStepComesDownFromTheFourthShare;
                        innerStep = PlanInnerStep(freeSlots[slot], slot, t, mode, descends ? antepenult : -1, penult, last,
                            bassApproach!.Value, closesTaken);
                        // Where its range holds the goal only on the lowest voice's own closing
                        // pitch, the two meet in a unison, the lowest voice rising a fourth to
                        // it from below the other's step.
                        if (innerStep is null && bassPlan is not null && bassApproach is int from
                            && from - 7 is int low && closesTaken.Contains(low) && low - 5 >= bassSpec.Window.Lowest)
                        {
                            innerStep = PlanInnerStep(freeSlots[slot], slot, t, mode, descends ? antepenult : -1, penult, last,
                                low - 5, closesTaken.Where(c => c != low).ToHashSet(), onlyOn: low);
                            if (innerStep is not null)
                            {
                                bassApproach = low - 5;
                                bassPlan = bassPlan with
                                {
                                    Pins = bassPlan.Pins.Select(pin => pin.ClosingTone ? pin : pin with { Pitch = low - 5 }).ToList(),
                                };
                            }
                        }
                    }
                    if (innerStep is not null)
                    {
                        foreach (var pin in innerStep.Pins)
                            if (pin.ClosingTone) closesTaken.Add(pin.Pitch);
                        thirdBesideIt = LineEndingClosePlanner.Roll(seed, p, 20, 0x187) < style.ThirdBesideTheInnerStepShare;
                    }
                }
                foreach (int slot in byCenter)
                {
                    var spec = freeSlots[slot];
                    // A NON-florid (species) voice keeps its species rhythm
                    // untouched: the plan pins its approach and closing TONES
                    // (at each note's last attack) but prescribes no shapes
                    // and stages no suspension — the fixed species IS the
                    // voice's rhythm contract (C10-11), and the tie chain is
                    // the florid vocabulary's device.
                    bool florid = spec.Species == SpeciesLevel.Florid;
                    var plan = slot == thirdSlot && thirdPlan is not null
                        ? thirdPlan
                        : slot == bottomSlot && !spec.Above
                        ? bassPlan
                        : slot == innerStep?.Slot
                            ? innerStep
                        : slot == topSlot && topStep is not null
                            ? topStep
                        : slot == topSlot && topCompleting is not null
                            ? topCompleting
                        : slot == cantizansSlot && spec.Above && plagal
                            ? PlanHeldFinal(spec, slot, t, penult, last, florid, risingTone)
                        : slot == cantizansSlot && spec.Above
                            ? PlanCantizans(spec, slot, t, chantPenult, phrygian,
                                cf, antepenult, penult, last,
                                fullStopWithoutSuspension ? CadenceGrade.Weakened
                                    : mayCloseOnAnotherDegree ? CadenceGrade.Full : grade, options, florid,
                                cantusSounds, bassApproach,
                                thirdApproach: thirdPlan?.Pins.Where(pin => !pin.ClosingTone)
                                    .Select(pin => (int?)pin.Pitch).FirstOrDefault(),
                                phrygianSuspension: experiments is { SuspensionAtThePhrygianClose: true },
                                // Ruling C170: no raised leading tone to a tone the mode closes
                                // on by the semitone from above (D sharp to E).
                                wholeToneBelow: !JointVoiceSearch.LineRefusalRules.ProbeRaisedToneToASemitoneCloseAllowed
                                    && mode.TakesNoRaisedLeadingTone(t),
                                closeInItsOwnRange: heldUnderTheStep ?? risingTone ?? (ownRange ? RisingVoiceClose(spec, t) : null))
                            : cantusSounds
                                ? PlanAltizans(spec, slot, t, penult, last, florid)
                                : PlanCompletingVoice(style, spec, slot, t, last, florid, mode, closeDraw, closesTaken,
                                    pieceEndThird: !(pieceEndRule && p == phraseCount - 1) ? 0
                                        : thirdPlan is not null ? 2   // C150: the third is another voice's
                                        : pieceEndHoldsThird && !pieceEndThirdPlaced ? 1 : 2,
                                    thirdFromTheFourthAt: plagal && pieceEnd ? penult : -1,
                                    lowestApproach: bassApproach,
                                    thirdApproachAt: thirdApproach is not null ? penult : -1,
                                    thirdApproach: thirdApproach, approachDraw: bassWayDraw,
                                    finalIsTaken: innerStep is not null, thirdFirst: thirdBesideIt,
                                    topVoiceBelow: topVoiceCompletes && slot == topSlot ? Math.Min(topsHighest, topsHeight + 1) : null);
                    if (plan is not null)
                    {
                        if (pieceEndRule && p == phraseCount - 1 && plan.Role == CadenceRole.Altizans
                            && plan.Pins.Any(pin => pin.ClosingTone && ((pin.Pitch - t) % 12 + 12) % 12 == 4))
                            pieceEndThirdPlaced = true;
                        voices.Add(plan);
                        foreach (var pin in plan.Pins)
                            if (pin.ClosingTone) closesTaken.Add(pin.Pitch);
                    }
                }
                if (pieceEnd && ProbeLastBassTrace is { } lastTrace)
                    lastTrace($"last close over {t}, chant {chantPenult}, sounds {cantusSounds}: " + string.Join("; ",
                        voices.Select(v => $"slot {v.Slot} {v.Role} {v.Device} " + string.Join(",", v.Pins.Select(x => x.Pitch)))));
                // C180 first amendment, the rule since its eighth (2026-12-29, his "correct the
                // lowest voice's late note, so that it begins under the held note and the
                // suspension sounds" and "it shouldn't be on a switch"): with the frame silent
                // the staged suspension is struck against the lowest voice's tone before its
                // arrival. That tone was fixed as the voice's LAST note of the bar only, so
                // the voice could come to it at the bar's middle and leave the held tone no
                // dissonance (measured: of 339 planned and kept suspension cadences in 96
                // pieces 85 sounded as one; with the rule 277 of 309). It is fixed at the
                // bar's start and the bar is one note.
                if (!cantusSounds && !ProbeLowestVoiceNotHeldUnderTheSuspension
                    && bassPlan is not null && freeSlots[bottomSlot].Species == SpeciesLevel.Florid
                    && voices.Any(v => v.Role == CadenceRole.Cantizans && v.Device == CadenceDevice.Suspension)
                    && bassPlan.Pins.Any(pin => pin.GivenIndex == penult && !pin.ClosingTone))
                {
                    int lowestAt = voices.FindIndex(v => ReferenceEquals(v, bassPlan));
                    if (lowestAt >= 0)
                        voices[lowestAt] = bassPlan with
                        {
                            Shapes = bassPlan.Shapes.Where(shape => shape.GivenIndex != penult)
                                .Append(new PlannedShape(penult, GivenNoteRhythm.SingleNote))
                                .OrderBy(shape => shape.GivenIndex).ToList(),
                            Pins = bassPlan.Pins
                                .Select(pin => pin.GivenIndex == penult && !pin.ClosingTone ? pin with { AttackOrdinal = 0 } : pin)
                                .ToList(),
                        };
                }
                // C180 tenth amendment: where the highest voice steps down over the held note,
                // the note is prepared under the voices that are written before it, so they are
                // told where to stand at that moment. (Measured without this: the held voice's
                // part was given up at 64 of 100 such cadences, against 17 to 29 in the other
                // forms; the preparation was refused as a dissonance against the lowest voice,
                // already on its tone before the arrival, or against the highest, already on
                // the tone above the goal.) At the preparation the highest voice sings the
                // mode's third above its goal, from which it steps down twice, and the lowest
                // voice its own closing tone, from which it leaps to the tone before the
                // arrival and back.
                if (topStep is not null && antepenult >= 0
                    && voices.Any(v => v.Role == CadenceRole.Cantizans && v.Device == CadenceDevice.Suspension
                        && v.Pins.Any(pin => pin.GivenIndex == antepenult)))
                {
                    var preparation = voices.First(v => v.Role == CadenceRole.Cantizans && v.Device == CadenceDevice.Suspension)
                        .Pins.First(pin => pin.GivenIndex == antepenult);
                    bool wholeBar = preparation.AttackOrdinal == 0;
                    // The bar's rhythm is prescribed (two minims, the second the tone) or left to
                    // the voice, the tone then being its LAST note of the bar (measuring switch;
                    // prescribed, the three voices strike together through three bars and the
                    // time in one common rhythm rose from 32.9 to 36.8 of 100).
                    bool prescribed = ProbePreparationRhythmPrescribed;
                    var shape = new PlannedShape(antepenult, wholeBar ? GivenNoteRhythm.SingleNote : GivenNoteRhythm.TwoNotes);
                    int ordinal = !prescribed ? -1 : wholeBar ? 0 : 1;
                    int topAt = voices.FindIndex(v => ReferenceEquals(v, topStep));
                    int goalTone = topStep.Pins.First(pin => pin.ClosingTone).Pitch;
                    int third = goalTone + (mode.IsInMode(goalTone + 3) ? 3 : 4);
                    // C222: each of the two tones only where it agrees with the notes on the page at
                    // the bar's end.
                    long preparationEnds = cf[antepenult].StartChronons + cf[antepenult].LengthChronons;
                    if (topAt >= 0 && !ProbeOnlyTheLowestVoiceToldThePreparation
                        && mode.IsInMode(third) && third <= freeSlots[topSlot].Window.Highest
                        && ClearOnThePage(preparationEnds - 1, preparationEnds, third))
                        voices[topAt] = topStep with
                        {
                            Shapes = prescribed ? topStep.Shapes.Prepend(shape).ToList() : topStep.Shapes,
                            Pins = topStep.Pins.Prepend(new PlannedPitch(antepenult, ordinal, third)).ToList(),
                        };
                    int lowestAt = voices.FindIndex(v => v.Slot == bottomSlot && v.Role == CadenceRole.Basizans);
                    if (lowestAt >= 0 && voices[lowestAt].Pins.Any(pin => pin.ClosingTone)
                        && !voices[lowestAt].Shapes.Any(s => s.GivenIndex == antepenult)
                        && ClearOnThePage(preparationEnds - 1, preparationEnds, voices[lowestAt].Pins.First(pin => pin.ClosingTone).Pitch))
                    {
                        var lowest = voices[lowestAt];
                        voices[lowestAt] = lowest with
                        {
                            Shapes = prescribed ? lowest.Shapes.Prepend(shape).ToList() : lowest.Shapes,
                            Pins = lowest.Pins.Prepend(new PlannedPitch(antepenult, ordinal, lowest.Pins.First(pin => pin.ClosingTone).Pitch)).ToList(),
                        };
                    }
                }
                if (mayCloseOnAnotherDegree && voices.Any(v =>
                        v.Role == CadenceRole.Cantizans && v.Device == CadenceDevice.Suspension))
                    grade = CadenceGrade.Full;
                // C156 twelfth amendment (an experiment, off as shipped): at a close
                // inside the piece where no suspension is staged against the chant as the
                // stepping voice, two written voices make the suspension cadence while the
                // chant holds another tone of it. Their parts replace the phrase's plan,
                // and the close is then full and is not evaded.
                if (experiments is { SuspensionCadencesBetweenTwoWrittenVoices: true }
                    && cantusSounds && !pieceEnd && options.SuspensionsAtFullGrades
                    && !voices.Any(v => v.Role == CadenceRole.Cantizans && v.Device == CadenceDevice.Suspension)
                    && CadenceBetweenWrittenVoices.Plan(cf, antepenult, penult, last, freeSlots, mode, experiments, seed, p) is { } between)
                {
                    plans.Add(new CadencePlanEntry(p, CadenceGrade.Full, between.ArrivalTone, between.Voices,
                        BetweenWrittenVoices: true));
                    continue;
                }
                if (voices.Count > 0)
                    plans.Add(new CadencePlanEntry(p, grade, t, voices));
            }
            return plans;
        }

        // ── The roles ────────────────────────────────────────────────────────

        /// <summary>The bass close: the final's lower octave, approached from
        /// the fifth above it (falling fifth) or the fourth below (rising
        /// fourth); a stepwise approach when neither fits the window and the
        /// sounding frame. At the piece's last close with
        /// <paramref name="ways"/> given (ruling C146), the way is drawn at his
        /// rates for the mode — from the fifth, from the fourth, or by step from
        /// above — and a way that does not fit gives place to the others.</summary>
        private static (CadenceVoicePlan? Plan, int? Approach) PlanBass(
            FreeVoiceSlotSpec spec, int slot, int t, int chantPenult, int penult, int last,
            bool florid, bool cantusSounds, ModeContext mode, LastBassWays? ways, Random? wayDraw, int lowestNote,
            bool approachOnlyByAWay = false, bool stepDownFromAbove = false)
        {
            int close = t - 12;
            // Ruling C146, the register: at the piece's last close, with the
            // chant silent, the lowest voice closes on the final inside its own
            // range where the octave below lies under it. A low chant (Mixolydian
            // on G3, Lydian on F3) otherwise sent the lowest voice to G2 or F2, a
            // fourth or more under every other note it sang (its range 21
            // semitones against his 14 or 15), where no leap from below can
            // reach the close; he closes Mixolydian on G3 and Lydian on F3 in
            // about two pieces of three.
            bool closeInRange = ways is not null && !cantusSounds && !ProbeLastBassOctaveAsBefore
                && close < spec.Window.Lowest && t >= spec.Window.Lowest && t <= spec.Window.Highest;
            if (closeInRange) close = t;
            // Ruling C183 (2026-12-12): with the frame silent the plan's line sounds in
            // no voice, so its octave says nothing of the lowest voice's range; the
            // octave below it lay under that range by up to eleven semitones (and
            // above it by up to nine) in a third of the pieces measured, and the tone
            // was sung there, a fixed tone being exempt from the range. The closing
            // tone is taken in the lowest octave that lies inside the voice's range.
            bool closeMovedIntoRange = false;
            if (!cantusSounds && !ProbeCadenceTonesOutsideTheRange
                && (close < spec.Window.Lowest || close > spec.Window.Highest))
            {
                int moved = close;
                while (moved < spec.Window.Lowest) moved += 12;
                while (moved - 12 >= spec.Window.Lowest) moved -= 12;
                // A range narrower than an octave may hold no octave of the tone: then
                // the octave that lies least outside it.
                if (moved > spec.Window.Highest
                    && spec.Window.Lowest - (moved - 12) <= moved - spec.Window.Highest) moved -= 12;
                closeMovedIntoRange = moved != close;
                close = moved;
            }
            // The C14.1 cadential window extension guarantees the lower octave
            // at the last/penultimate columns; anything above the window's own
            // ceiling would be a mis-registered texture — leave it unplanned.
            // With the cantus dissolved there is no sounding chant to sit
            // under — only the closing tone itself bounds the register.
            if ((cantusSounds && close >= chantPenult)
                || (close >= t && !closeInRange && !closeMovedIntoRange)) return (null, null);

            int? approach = null;
            var role = CadenceRole.Basizans;
            int fifthAbove = close + 7;
            int fourthBelow = close - 5;
            if (ways is not null && wayDraw is not null
                && LastBassWay(spec, close, chantPenult, cantusSounds, mode, ways, wayDraw, lowestNote) is { } chosen)
            {
                approach = chosen.Approach;
                role = chosen.Role;
            }
            else if (approachOnlyByAWay && ways is not null)
            {
                // Ruling C150, MajorThirdFirst: where none of his ways for the mode
                // fits, the lowest voice's approach is left to the search and only its
                // closing tone is planned. The older fallback below would bring it from
                // the fifth, which he never does where this procedure stands (Phrygian),
                // and which sounds a seventh under the third's planned approach.
            }
            else if (stepDownFromAbove && !cantusSounds && ways is null
                && (mode.IsInMode(close + 2) || mode.IsInMode(close + 1))
                && close + 2 <= spec.Window.Highest)
            {
                // C180 third amendment: the step from above, the falling voice of the
                // close in the lowest voice: the mode's whole tone above the closing tone,
                // or its semitone where it has no whole tone there (a close on E or B among
                // the white keys: F falls to E under the held E, which then steps down a
                // whole tone to D and rises again, as he closes on E; the rising voice's
                // planner takes the whole tone below by itself, the raised tone being no
                // consonance over the F).
                role = CadenceRole.StepClose;
                approach = mode.IsInMode(close + 2) ? close + 2 : close + 1;
            }
            else if (fifthAbove <= spec.Window.Highest
                && (!cantusSounds
                    || (fifthAbove < chantPenult && ConsonantWithChant(fifthAbove, chantPenult)))
                && !DoublesTheChant(fifthAbove))
                approach = fifthAbove;
            // C183: with the frame silent and the closing tone inside the range, the tone
            // from below stays inside the range too.
            else if (fourthBelow >= spec.Window.Lowest
                    - (cantusSounds || ProbeCadenceTonesOutsideTheRange || close < spec.Window.Lowest ? 12 : 0)
                && (!cantusSounds || ConsonantWithChant(fourthBelow, chantPenult))
                && !DoublesTheChant(fourthBelow))
                approach = fourthBelow;
            else
            {
                role = CadenceRole.StepClose;
                int step = close + 2;
                if ((!cantusSounds || (step < chantPenult && ConsonantWithChant(step, chantPenult)))
                    && !DoublesTheChant(step))
                    approach = step;
            }

            // Ruling C157 (2026-11-28, ISS-264): an approach on the pitch class of the
            // sounding chant's own penultimate tone, moving the way the chant moves onto
            // its last tone, is the chant's motion in octaves (the chant falls a fifth
            // onto the final and the lowest voice falls the same fifth under it; the
            // chant steps down and the lowest voice steps down with it).
            bool DoublesTheChant(int a) => cantusSounds && chantPenult != t
                && ((a - chantPenult) % 12 + 12) % 12 == 0
                && Math.Sign(close - a) == Math.Sign(t - chantPenult);

            var pins = new List<PlannedPitch> { new(last, florid ? 0 : -1, close, ClosingTone: true) };
            if (approach is int a) pins.Insert(0, new PlannedPitch(penult, -1, a));
            var plan = new CadenceVoicePlan(slot, role, CadenceDevice.None,
                florid
                    ? new[] { new PlannedShape(last, GivenNoteRhythm.SingleNote) }
                    : Array.Empty<PlannedShape>(),
                pins);
            return (plan, approach);
        }

        /// <summary>Ruling C146: the lowest voice's approach to the piece's last
        /// sonority, the way drawn among his three at his shares for the mode,
        /// the direction of a leap drawn at his share for that way. Both draws are
        /// made first, so the stream's use never hangs on what fits. A way whose
        /// approach does not fit — outside the voice's window, or, with the chant
        /// sounding, not below it, not consonant with its penultimate tone, or on
        /// that tone's own pitch class (octaves into the close); the plagal close
        /// under a sounding chant whose penultimate tone is dissonant with the
        /// final — gives place to the other direction, then to the other ways by
        /// share. Null = none fits.</summary>
        private static (int Approach, CadenceRole Role)? LastBassWay(
            FreeVoiceSlotSpec spec, int close, int chantPenult, bool cantusSounds,
            ModeContext mode, LastBassWays ways, Random draw, int lowestNote)
        {
            double wayRoll = draw.NextDouble();
            double directionRoll = draw.NextDouble();
            var shares = new[]
            {
                (Way: 0, Share: Math.Max(0, ways.FromTheFifth)),
                (Way: 1, Share: Math.Max(0, ways.FromTheFourth)),
                (Way: 2, Share: Math.Max(0, ways.ByStepFromAbove)),
            };
            double sum = shares.Sum(s => s.Share);
            if (sum <= 0) return null;
            double r = wayRoll * sum;
            int drawn = -1;
            for (int i = 0; i < shares.Length; i++)
            {
                if (shares[i].Share <= 0) continue;
                drawn = i;
                r -= shares[i].Share;
                if (r < 0) break;
            }
            var order = new List<int> { shares[drawn].Way };
            order.AddRange(shares.Where(s => s.Way != shares[drawn].Way && s.Share > 0)
                .OrderByDescending(s => s.Share).Select(s => s.Way));
            // C146 first amendment: the composer's second writing of the close names
            // the ways left to try, in his order; the draws above are still made, so
            // the stream's later use is the same.
            if (ways.WayOrder is { } named) order = named.ToList();

            // An approach from below is taken only where the closing tone itself lies
            // inside the voice's range, so that there is room under it (his lowest
            // voice comes to the close from at or above the lowest note it sings:
            // quartiles 2 / 4 / 7 semitones above it, Phrygian 0 / 2 / 5; where his
            // close is the voice's lowest note, it came from above). Measured on the
            // Audit's path: with the floor an octave under the window, as the
            // falling-fifth close allowed its rising fourth, an agent whose chant
            // closes on D3, its bass closing on D2 under its range, was planned a
            // rising fifth from G1, and five of its 32 pieces were lost; with the
            // approach itself held inside the window, the Dorian bass of the probe
            // (its range from F2 to D3 up, closing on D3) lost the rising fifth from
            // G2 that is his commonest plagal close (77%).
            // Ruling C183: an approach from below may lie under the voice's range, as
            // above, but never under the lowest note of the style's music (Palestrina: three pieces
            // of 94 came to the last close from D2).
            bool Fits(int a) =>
                (a > close ? a <= spec.Window.Highest : close >= spec.Window.Lowest)
                && (cantusSounds || ProbeCadenceTonesOutsideTheRange || a >= lowestNote)
                && (!cantusSounds
                    || (a < chantPenult && ConsonantWithChant(a, chantPenult)
                        && ((a - chantPenult) % 12 + 12) % 12 != 0));
            // With the chant sounding, the plagal close is taken only where the final
            // kept above the lowest voice's fourth (PlanHeldFinal) is consonant with
            // the chant's penultimate tone: under a chant closing by step from above
            // (E to D) it would sound a seventh against it.
            bool PlagalFits() => !cantusSounds || ConsonantWithChant(close, chantPenult);

            ProbeLastBassTrace?.Invoke(
                $"drawn {shares[drawn].Way} dir {directionRoll:0.00} close {close} window {spec.Window.Lowest}-{spec.Window.Highest} chant {chantPenult} sounds {cantusSounds}");
            foreach (int way in order)
            {
                if (way == 1 && !PlagalFits()) continue;
                int[] candidates = way switch
                {
                    0 => directionRoll < ways.FifthFalls
                        ? new[] { close + 7, close - 5 } : new[] { close - 5, close + 7 },
                    1 => directionRoll < ways.FourthRisesAFifth
                        ? new[] { close - 7, close + 5 } : new[] { close + 5, close - 7 },
                    // The mode's own second above the final: a whole tone, or the
                    // semitone where the mode holds no whole tone there (Phrygian).
                    _ => new[] { mode.IsInMode(close + 2) ? close + 2 : close + 1 },
                };
                foreach (int a in candidates)
                    if (Fits(a))
                        return (a, way == 2 ? CadenceRole.StepClose : CadenceRole.Basizans);
            }
            return null;
        }

        /// <summary>Ruling C146: in the plagal close (the lowest voice from the
        /// fourth above the final) the voice that would carry the cantizans closes
        /// on the final's octave without rising onto it by step; how it comes
        /// there is the search's (his top voice keeps the final over the lowest
        /// voice's fourth in 54 to 75% of those closes by mode). A first form also pinned the
        /// final at the penultimate note: it held it in 91% of our Dorian plagal
        /// closes, and cost a stored agent a piece where its top voice could not
        /// reach it there. A completing plan: no suspension, no ficta.</summary>
        private static CadenceVoicePlan? PlanHeldFinal(
            FreeVoiceSlotSpec spec, int slot, int t, int penult, int last, bool florid, int? closeInItsOwnRange = null)
        {
            int close = closeInItsOwnRange ?? t + 12;
            if (close > spec.Window.Highest || close < spec.Window.Lowest) return null;
            return new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                florid
                    ? new[] { new PlannedShape(last, GivenNoteRhythm.SingleNote) }
                    : Array.Empty<PlannedShape>(),
                new[] { new PlannedPitch(last, florid ? 0 : -1, close, ClosingTone: true) });
        }

        /// <summary>C222: true where <paramref name="pitch"/> is consonant with every note on the
        /// page (<see cref="NotesOnThePage"/>) that sounds at <paramref name="from"/> or is struck
        /// before <paramref name="to"/>; true where nothing stands on the page.</summary>
        private static bool ClearOnThePage(long from, long to, int pitch)
        {
            if (NotesOnThePage is not { Count: > 0 } page) return true;
            foreach (var voice in page)
                foreach (var e in voice)
                {
                    long s = e.StartChronons, ends = s + e.LengthChronons;
                    if (((s <= from && from < ends) || (s > from && s < to)) && !ConsonantWithChant(pitch, e.Pitch))
                        return false;
                }
            return true;
        }

        /// <summary>The rising stepwise close onto the final's octave, with
        /// the subsemitonium as the planned ficta obligation, and — at a Full
        /// grade — the cadential suspension: the closing tone prepared at the
        /// antepenultimate's midpoint, tied over the barline to strike
        /// dissonant against the chant's penultimate, resolved down to the
        /// subsemitonium, closing on the final.</summary>

        /// <summary>C180 first amendment: the tone the rising voice closes on where the frame
        /// is silent. The octave above the frame's closing tone <paramref name="t"/> where
        /// the voice's range holds it (null: the caller's own rule stands, as before);
        /// otherwise the highest tone of the same name its range holds with room for the
        /// step below it; null where the range holds none.</summary>
        internal static int? RisingVoiceClose(FreeVoiceSlotSpec spec, int t)
        {
            if (t + 12 <= spec.Window.Highest && t + 12 >= spec.Window.Lowest) return null;
            for (int tone = spec.Window.Highest; tone >= spec.Window.Lowest + 2; tone--)
                if (((tone - t) % 12 + 12) % 12 == 0) return tone;
            return null;
        }

        private static CadenceVoicePlan? PlanCantizans(
            FreeVoiceSlotSpec spec, int slot, int t, int chantPenult, bool phrygian,
            IReadOnlyList<VoiceEvent> cf, int antepenult, int penult, int last,
            CadenceGrade grade, CadencePlannerOptions options, bool florid,
            bool cantusSounds, int? bassApproach, int? thirdApproach = null, bool phrygianSuspension = false,
            bool wholeToneBelow = false, int? closeInItsOwnRange = null)
        {
            // C180 first amendment: the tone handed in stands in place of the octave above the
            // frame's closing tone (the frame is silent; RisingVoiceClose found it).
            int close = closeInItsOwnRange ?? t + 12;
            if (close > spec.Window.Highest || (closeInItsOwnRange is null && close <= t)) return null;

            IReadOnlyList<PlannedShape> FinalShape() => florid
                ? new[] { new PlannedShape(last, GivenNoteRhythm.SingleNote) }
                : Array.Empty<PlannedShape>();
            int closeOrdinal = florid ? 0 : -1;

            // The approach tone: the local subsemitonium (the ficta
            // obligation, II.13.F.3) — Phrygian phrases take the whole tone
            // below instead, and a subsemitonium that clashes with the
            // chant's own penultimate tone is replaced by the whole tone or
            // left free (practice avoids the false relation, not the close).
            // With the cantus dissolved nothing sounds there to clash with —
            // the subsemitonium stands.
            // Ruling C170 (2026-12-04): and wherever the mode closes on the tone by the
            // semitone from above (E with F, B with C), whatever the chant's own approach:
            // the note a semitone below E never rises to E in his movements (0 in 361).
            int sub = phrygian || wholeToneBelow ? close - 2 : close - 1;
            if (cantusSounds && !ConsonantWithChant(sub, chantPenult))
            {
                sub = close - 2;
                if (!ConsonantWithChant(sub, chantPenult))
                    return new CadenceVoicePlan(slot, CadenceRole.Cantizans, CadenceDevice.None,
                        FinalShape(),
                        new[] { new PlannedPitch(last, closeOrdinal, close, ClosingTone: true) });
            }
            // Ruling C146: the approach tone stands over the lowest voice's planned
            // approach too. Under the Phrygian semitone from above (F to E) the
            // raised D sharp would sound a seventh against F; the whole tone below
            // takes its place (D to E, his close there), or the approach is left
            // free. Under the fifth or the tone above it is always consonant, so
            // no close planned before C146 is changed by this test.
            if (bassApproach is int under && !ConsonantWithChant(sub, under))
            {
                sub = close - 2;
                if (!ConsonantWithChant(sub, under))
                    return new CadenceVoicePlan(slot, CadenceRole.Cantizans, CadenceDevice.None,
                        FinalShape(),
                        new[] { new PlannedPitch(last, closeOrdinal, close, ClosingTone: true) });
            }
            // Ruling C150, MajorThirdFirst: the approach tone stands with the planned
            // approach of the voice taking the major third too (<paramref name="thirdApproach"/>,
            // null under LowestVoiceFirst). In Phrygian the raised D sharp would sound a
            // tritone against that voice's A; the whole tone below takes its place (D to
            // E, his close there), or the approach is left free. Between two upper voices
            // a fourth is no dissonance, so only seconds, sevenths and the tritone count.
            static bool ClashesAbove(int a, int b) => (Math.Abs(a - b) % 12) is 1 or 2 or 6 or 10 or 11;
            if (thirdApproach is int beside && ClashesAbove(sub, beside))
            {
                sub = close - 2;
                if (ClashesAbove(sub, beside))
                    return new CadenceVoicePlan(slot, CadenceRole.Cantizans, CadenceDevice.None,
                        FinalShape(),
                        new[] { new PlannedPitch(last, closeOrdinal, close, ClosingTone: true) });
            }

            // Ruling C157 (2026-11-28, ISS-264): where the sounding chant itself comes
            // onto its last note from the approach tone's own pitch class (it rises a
            // tone or a semitone onto it), this voice would sing the chant's step with
            // it in octaves. No approach is planned and no suspension is staged there;
            // the close alone stands, and how the voice comes to it is the search's.
            if (cantusSounds && chantPenult != t && ((sub - chantPenult) % 12 + 12) % 12 == 0)
                return new CadenceVoicePlan(slot, CadenceRole.Cantizans, CadenceDevice.None,
                    FinalShape(),
                    new[] { new PlannedPitch(last, closeOrdinal, close, ClosingTone: true) });

            // The suspension (ruling C20.3: ties build complete): FLORID
            // voices only (the tie chain is the florid vocabulary's device);
            // needs the antepenultimate in the same phrase, abutting the
            // penultimate through at most a word-breath articulation, a
            // CONSONANT preparation against the chant's antepenultimate tone,
            // and a DISSONANT strike against its penultimate (a consonant
            // strike is no suspension at all). With the cantus dissolved the
            // strike sounds against the PLANNED BASS APPROACH instead — the
            // classic 4-3/7-6 syncope over the bass's pre-close tone; no
            // planned bass approach, no staged suspension (the preparation
            // has nothing known to be judged against, so it is not tested).
            bool suspension = florid
                && grade == CadenceGrade.Full
                && options.SuspensionsAtFullGrades
                // C156 eleventh amendment (an experiment, off as shipped): the 7-6
                // suspension of the Phrygian close, the voice above rising a whole tone.
                && (!phrygian || phrygianSuspension)
                && antepenult >= 0
                && AbutsThroughBreath(cf[antepenult], cf[penult])
                && (cantusSounds
                    ? ConsonantWithChant(close, cf[antepenult].Pitch)
                      && !ConsonantWithChant(close, chantPenult)
                    : bassApproach is int strikeAgainst
                      && !ConsonantWithChant(close, strikeAgainst));
            // Ruling C139 third amendment (2026-11-18): the suspension's shapes
            // halve the chant's own two notes before the close, so under a
            // note shorter than a semibreve the figure comes out in crotchets
            // or quavers and the search dead-ends (the Audit fell from 29 of
            // 32 pieces to 9). It is staged only where both notes are a
            // semibreve or longer; elsewhere it is a figure that does not fit
            // (C140), counted for the report, and the close keeps its grade.
            // Ruling C156 ninth amendment (2026-11-27): where the chant's note before
            // its last was lengthened to a semibreve for the suspension
            // (ChantCloseLengthening, the style's "Chant lengthened for the
            // suspension"), the suspension is staged in Palestrina's form: the
            // dissonance at the start of that semibreve, the preparation held over the
            // whole of the chant's note before it where that note is an odd number of
            // minims (one minim, as his preparation is in 68.3% of his suspension
            // cadences), or over its second half where it is an even number, as before.
            bool lengthenedForIt = suspension
                && cf[penult].Provenance.Relation == Zylafaun.Models.SourceRelationKind.LengthenedForCadence
                && cf[penult].LengthChronons >= Semibreve
                && ChantCloseLengthening.PreparesForSuspension(cf[antepenult], cf[penult]);
            if (suspension && !lengthenedForIt)
            {
                long least = ProbeSuspensionMinGivenLength >= 0 ? ProbeSuspensionMinGivenLength : 0;
                if (ProbeSuspensionMinGivenLength == 0) least = Semibreve;
                if (cf[antepenult].LengthChronons < least || cf[penult].LengthChronons < least)
                {
                    suspension = false;
                    SuspensionsTooShort++;
                }
            }

            if (suspension)
            {
                bool wholeNotePreparation = lengthenedForIt
                    && (cf[antepenult].LengthChronons / (Semibreve / 2)) % 2 == 1;
                // C27 Phase 1 (2026-08-07): the preparation given note takes
                // the SUNG form — first minim free and in motion, second minim
                // the preparation, tied over — in place of the rest-then-strike
                // shape. Under C26 (silence breaks the line) the rest form made
                // every planned preparation an entry from silence, which had to
                // strike consonant against every sounding voice at once: the
                // measured plan-abandonment cascade of ISS-137. The preparation
                // pin moves to the shape's SECOND attack (ordinal 1); the first
                // minim is the search's to choose.
                return new CadenceVoicePlan(slot, CadenceRole.Cantizans, CadenceDevice.Suspension,
                    new[]
                    {
                        new PlannedShape(antepenult, wholeNotePreparation
                            ? GivenNoteRhythm.SingleNoteTied : GivenNoteRhythm.TwoNotesTied),
                        new PlannedShape(penult, GivenNoteRhythm.SuspensionAttack),
                        new PlannedShape(last, GivenNoteRhythm.SingleNote),
                    },
                    new[]
                    {
                        new PlannedPitch(antepenult, wholeNotePreparation ? 0 : 1, close), // the preparation, tied over
                        new PlannedPitch(penult, 0, sub),       // the resolution
                        new PlannedPitch(last, 0, close, ClosingTone: true),       // the close
                    });
            }

            return new CadenceVoicePlan(slot, CadenceRole.Cantizans, CadenceDevice.None,
                FinalShape(),
                new[]
                {
                    new PlannedPitch(penult, -1, sub),
                    new PlannedPitch(last, closeOrdinal, close, ClosingTone: true),
                });
        }

        /// <summary>The completing voice: closes on the tone that completes
        /// the final sonority — the fifth of the final in its own register.
        /// The plan itself licenses the arrival leap (ruling C20.4).</summary>
        private static CadenceVoicePlan? PlanAltizans(
            FreeVoiceSlotSpec spec, int slot, int t, int penult, int last, bool florid)
        {
            var candidates = spec.Above
                ? new[] { t + 7, t + 19 }
                : new[] { t - 5, t - 17 };
            foreach (int close in candidates)
            {
                if (close < spec.Window.Lowest || close > spec.Window.Highest) continue;
                if (spec.Above ? close <= t : close >= t) continue;
                return new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                    florid
                        ? new[] { new PlannedShape(last, GivenNoteRhythm.SingleNote) }
                        : Array.Empty<PlannedShape>(),
                    new[] { new PlannedPitch(last, florid ? 0 : -1, close, ClosingTone: true) });
            }
            return null;
        }

        /// <summary>C200 first amendment: a voice between the lowest and the highest that comes to
        /// the closing tone from the tone above it, which it strikes with the dissonance and holds
        /// for the bar, in the octave of its range nearest the range's middle: the tone above
        /// over the lowest voice's note, the closing tone on no pitch another voice of the
        /// cadence closes on. With <paramref name="descentAt"/> (a given note's index; -1 =
        /// none) it comes down to that tone from the fourth above the goal in two minims. Its
        /// tones are given up sooner than the other voices'. Null = no octave of its range
        /// holds them, or the voice keeps a fixed rhythm of its own.</summary>
        private static CadenceVoicePlan? PlanInnerStep(
            FreeVoiceSlotSpec spec, int slot, int t, ModeContext mode, int descentAt, int penult, int last,
            int lowestApproach, HashSet<int> taken, int? onlyOn = null)
        {
            if (spec.Species != SpeciesLevel.Florid) return null;
            double middle = (spec.Window.Lowest + spec.Window.Highest) / 2.0;
            int? close = null;
            for (int octave = -2; octave <= 2; octave++)
            {
                int c = t + 12 * octave;
                if (c < spec.Window.Lowest || c + 2 > spec.Window.Highest || c + 2 <= lowestApproach || taken.Contains(c)
                    || (onlyOn is int one && c != one)) continue;
                if (close is null || Math.Abs(c - middle) < Math.Abs(close.Value - middle)) close = c;
            }
            if (close is not int goal) return null;
            var shapes = new List<PlannedShape> { new(penult, GivenNoteRhythm.SingleNote), new(last, GivenNoteRhythm.SingleNote) };
            var pins = new List<PlannedPitch> { new(penult, 0, goal + 2), new(last, 0, goal, ClosingTone: true) };
            if (descentAt >= 0 && mode.IsInMode(goal + 5) && goal + 5 <= spec.Window.Highest)
            {
                shapes.Insert(0, new(descentAt, GivenNoteRhythm.TwoNotes));
                pins.InsertRange(0, new PlannedPitch[]
                    { new(descentAt, 0, goal + 5), new(descentAt, 1, goal + (mode.IsInMode(goal + 4) ? 4 : 3)) });
            }
            return new CadenceVoicePlan(slot, CadenceRole.StepClose, CadenceDevice.None, shapes, pins, Yielding: true);
        }

        /// <summary>The closing tones an internal voice's close is drawn among (ruling C97),
        /// with the style's weights (ruling C202: CadenceProfile.InnerVoiceClosesOn…Weight,
        /// where Palestrina's stand with their source): the final in some octave, its fifth,
        /// and −1 = the mode's own third.</summary>
        private static (int Semitones, double Weight)[] CompletingCloseShares(CadenceProfile style) => new[]
        {
            (0, Math.Max(0, style.InnerVoiceClosesOnTheGoalWeight)),
            (7, Math.Max(0, style.InnerVoiceClosesOnTheFifthWeight)),
            (-1, Math.Max(0, style.InnerVoiceClosesOnTheThirdWeight)),
        };

        /// <summary>Ruling C206: the same for the top voice where it does not close on its
        /// highest note, with the style's weights for it.</summary>
        private static (int Semitones, double Weight)[] TopVoiceBelowItsHighestNote(CadenceProfile style) => new[]
        {
            (0, Math.Max(0, style.TopVoiceClosesOnTheLowerGoalWeight)),
            (7, Math.Max(0, style.TopVoiceClosesOnTheFifthWeight)),
            (-1, Math.Max(0, style.TopVoiceClosesOnTheThirdWeight)),
        };

        /// <summary>The completing voice where the chant does not sound
        /// (ruling C97, 2026-10-30): its closing tone is drawn from
        /// Palestrina's internal voices' closes — the cadence's final in some
        /// octave, its fifth, or the mode's own third above it — in the
        /// in-window octave nearest the window's middle, never on a pitch
        /// another voice of the same cadence already closes on. A drawn class
        /// with no such pitch in the window gives way to the next class drawn;
        /// none at all leaves the voice unplanned, as before.</summary>
        private static CadenceVoicePlan? PlanCompletingVoice(
            CadenceProfile style, FreeVoiceSlotSpec spec, int slot, int t, int last, bool florid,
            ModeContext mode, Random draw, HashSet<int> taken, int pieceEndThird = 0,
            int thirdFromTheFourthAt = -1, int? lowestApproach = null,
            int thirdApproachAt = -1, ThirdApproachShares? thirdApproach = null, Random? approachDraw = null,
            bool finalIsTaken = false, bool thirdFirst = false, int? topVoiceBelow = null)
        {
            int finalPc = ((t % 12) + 12) % 12;
            // Ruling C143 (2026-11-19), at the piece's end only (pieceEndThird 1 or
            // 2): the third is the major third whether or not the mode holds it;
            // 1 = this voice takes the third if its window holds it, 2 = this
            // voice does not take the third.
            bool raisedThird = pieceEndThird != 0;
            int third = raisedThird || mode.IsInMode(t + 4) ? 4 : 3;
            // The classes in a drawn order: weighted, without replacement.
            var pool = (topVoiceBelow is null ? CompletingCloseShares(style) : TopVoiceBelowItsHighestNote(style))
                .Select(c => (Semitones: c.Semitones < 0 ? third : c.Semitones, c.Weight)).ToList();
            var order = new List<int>(pool.Count);
            while (pool.Count > 0)
            {
                double r = draw.NextDouble() * pool.Sum(c => c.Weight);
                int k = 0;
                for (; k < pool.Count - 1; k++)
                {
                    r -= pool[k].Weight;
                    if (r < 0) break;
                }
                order.Add(pool[k].Semitones);
                pool.RemoveAt(k);
            }
            if (pieceEndThird == 1) { order.Remove(third); order.Insert(0, third); }
            else if (pieceEndThird == 2) order.Remove(third);
            // C200 first amendment: three voices of the cadence close on the final already.
            if (finalIsTaken) order.Remove(0);
            if (thirdFirst) { order.Remove(third); order.Insert(0, third); }
            double middle = (spec.Window.Lowest + spec.Window.Highest) / 2.0;
            foreach (int semitones in order)
            {
                int pc = (finalPc + semitones) % 12;
                int? close = null;
                for (int pitch = spec.Window.Lowest; pitch <= (topVoiceBelow - 1 ?? spec.Window.Highest); pitch++)
                {
                    if (((pitch % 12) + 12) % 12 != pc || taken.Contains(pitch)
                        || (!mode.IsInMode(pitch) && !(raisedThird && semitones == 4))) continue;
                    // C146: the third reached down the semitone from the fourth never
                    // from the lowest voice's own approach tone (a unison there).
                    if (thirdFromTheFourthAt >= 0 && pieceEndThird == 1 && semitones == 4
                        && lowestApproach == pitch + 1) continue;
                    if (close is null || Math.Abs(pitch - middle) < Math.Abs(close.Value - middle)) close = pitch;
                }
                if (close is not int c) continue;
                var closePin = new PlannedPitch(last, florid ? 0 : -1, c, ClosingTone: true);
                // C200 first amendment: the third beside an inner voice's step, in whatever
                // rhythm the search writes from there, given up sooner than the other tones.
                if (thirdFirst && semitones == third)
                    return new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None, Array.Empty<PlannedShape>(),
                        new[] { closePin }, Yielding: true);
                var shapes = florid
                    ? new[] { new PlannedShape(last, GivenNoteRhythm.SingleNote) }
                    : Array.Empty<PlannedShape>();
                // C146 first amendment (2026-11-19 night): at the piece's last close the
                // voice taking the major third comes to it as his voices do after the
                // way the lowest voice came, drawn at his shares; the other approaches
                // he uses after that way follow as the search's fallbacks, most common
                // first, and when those are spent the search keeps the third and finds
                // the approach itself (PlannedPitch.Fallbacks).
                if (pieceEndThird == 1 && semitones == 4 && thirdApproachAt >= 0 && thirdApproach is not null
                    && !ProbeNoPlagalThirdApproach)
                {
                    var approachTones = ThirdApproachTones(c, spec, mode, thirdApproach, lowestApproach, approachDraw);
                    return new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None, shapes,
                        approachTones is null
                            ? new[] { closePin }
                            : new[]
                            {
                                new PlannedPitch(thirdApproachAt, -1, approachTones[0],
                                    Fallbacks: ProbeNoLastCloseFallbacks ? null : approachTones.Skip(1).ToArray()),
                                closePin,
                            });
                }
                // Ruling C146: in the plagal close the voice taking the major third
                // comes to it down the semitone from the fourth above the final, the
                // lowest voice's own tone there (his 4 to 3 in about nine plagal
                // closes of ten; in Phrygian A to G sharp in 91% of the voices on
                // the third).
                bool fromTheFourth = !ProbeNoPlagalThirdApproach && thirdFromTheFourthAt >= 0 && pieceEndThird == 1 && semitones == 4
                    && c + 1 <= spec.Window.Highest;
                return new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                    florid
                        ? new[] { new PlannedShape(last, GivenNoteRhythm.SingleNote) }
                        : Array.Empty<PlannedShape>(),
                    fromTheFourth
                        ? new[] { new PlannedPitch(thirdFromTheFourthAt, -1, c + 1), closePin }
                        : new[] { closePin });
            }
            return null;
        }

        /// <summary>C146 first amendment: the tones from which the voice closing on
        /// the major third <paramref name="third"/> may come to it at the piece's last
        /// close, in the order the search tries them: first one drawn at his shares
        /// (<paramref name="shares"/>, for the way the lowest voice came), then the
        /// others he uses after that way, most common first. A tone is left out where
        /// his share is nothing, outside the voice's window, outside the mode (the third
        /// itself excepted: it is raised where the mode's own third is minor), or on the
        /// lowest voice's own approach tone (a unison there). The draw is made first,
        /// so the stream's use never hangs on what fits. Null = no tone fits.</summary>
        private static List<int>? ThirdApproachTones(int third, FreeVoiceSlotSpec spec, ModeContext mode,
            ThirdApproachShares shares, int? lowestApproach, Random? draw)
        {
            double roll = draw?.NextDouble() ?? 0;
            var usable = new[]
                {
                    (Tone: third - 2, Share: shares.FromTheSecond),
                    (Tone: third + 1, Share: shares.FromTheFourth),
                    (Tone: third + 3, Share: shares.FromTheFifth),
                    (Tone: third, Share: shares.Itself),
                }
                .Where(k => k.Share > 0 && k.Tone >= spec.Window.Lowest && k.Tone <= spec.Window.Highest
                    && (k.Tone == third || mode.IsInMode(k.Tone)) && k.Tone != lowestApproach)
                .ToList();
            if (usable.Count == 0) return null;
            double r = roll * usable.Sum(k => k.Share);
            int first = usable.Count - 1;
            for (int i = 0; i < usable.Count; i++)
            {
                r -= usable[i].Share;
                if (r < 0) { first = i; break; }
            }
            var tones = new List<int> { usable[first].Tone };
            tones.AddRange(usable.Where((k, i) => i != first).OrderByDescending(k => k.Share).Select(k => k.Tone));
            return tones;
        }

        /// <summary>C146 first amendment: what the plan of the piece's last close
        /// (the entry for <paramref name="lastPhrase"/>) asks — the way the lowest
        /// voice comes (0 from the fifth, 1 from the fourth, 2 by step from above,
        /// -1 another or none) and whether a voice is planned to close on the major
        /// third over the final. Null = no plan for that phrase.</summary>
        public static (int Way, bool ThirdPlanned)? LastCloseAsked(
            IReadOnlyList<CadencePlanEntry>? plans, int lastPhrase)
        {
            var entry = plans?.FirstOrDefault(e => e.Phrase == lastPhrase);
            if (entry is null) return null;
            int finalPc = ((entry.ClosingTone % 12) + 12) % 12;
            bool third = entry.Voices.Any(v => v.Pins.Any(p => p.ClosingTone && ((p.Pitch - finalPc) % 12 + 12) % 12 == 4));
            int way = -1, lowestClose = int.MaxValue;
            foreach (var v in entry.Voices)
            {
                if (v.Role is not (CadenceRole.Basizans or CadenceRole.StepClose)) continue;
                var closing = v.Pins.Where(p => p.ClosingTone).Select(p => (int?)p.Pitch).FirstOrDefault();
                var approach = v.Pins.Where(p => !p.ClosingTone).Select(p => (int?)p.Pitch).LastOrDefault();
                if (closing is not int cl || cl >= lowestClose) continue;
                lowestClose = cl;
                int from = approach is int a ? ((a - cl) % 12 + 12) % 12 : -1;
                way = from switch { 7 => 0, 5 => 1, 1 or 2 => 2, _ => -1 };
            }
            return (way, third);
        }

        /// <summary>2026-11-05 (his order on the top voice's contour): the top
        /// voice's close at a cadence drawn from Palestrina's four-part top
        /// voices (cadence_close_by_voice.csv, 5,869 arrivals, the close against
        /// the reference tone): the final an octave above 34.1% and the top
        /// voice as the reference itself 20.9 — both the final at t+12 here, the
        /// cantizans as before — the tenth 13.6, the third 5.5, the fifth 5.5,
        /// the twelfth 2.3; the sixths, the unison and the double octave left
        /// out. Probe-only until measured; off = the cantizans always.</summary>
        internal static bool ProbeTopVoiceCloseDraw;
        /// <summary>Test tap (ruling C206), normally null: told what became of each cadence at
        /// which the top voice was not to close on its highest note.</summary>
        [ThreadStatic] internal static Action<string>? ProbeTopVoiceYields;
        /// <summary>Test switch (ruling C143): stands in place of the share the composer
        /// hands in (<c>CadenceProfile.LastSonorityMajorThirdShare</c>) — the share of
        /// pieces whose last sonority is planned with a major third (one completing
        /// voice takes it, raised by ficta where the mode's own third is minor; in the
        /// rest no completing voice takes a third). Null = the handed-in share; a
        /// negative value = no rule, the completing voices close as before C143.</summary>
        internal static double? ProbeLastSonorityMajorThirdShare;
        /// <summary>Test switch (ruling C146): stands in place of the lowest voice's ways
        /// into the last sonority the composer hands in
        /// (<c>CadenceProfile.LastBassWaysFor</c>). Null = the handed-in ways.</summary>
        internal static LastBassWays? ProbeLastBassWays;
        /// <summary>Test switch (ruling C146): true = no ways drawn, the lowest voice
        /// comes to the last sonority from the fifth as before the ruling.</summary>
        internal static bool ProbeLastBassWaysOff;
        /// <summary>Test hook (ruling C146): told the drawn way, the closing tone and the
        /// lowest voice's window at each piece-end plan. Null = silent.</summary>
        internal static Action<string>? ProbeLastBassTrace;
        /// <summary>Test switch (ruling C146): true = the lowest voice closes the piece an
        /// octave under the chant's final even where that lies under its range, as
        /// before the ruling (the ways are still drawn).</summary>
        internal static bool ProbeLastBassOctaveAsBefore;
        /// <summary>Test switch (ruling C183): true = with the frame silent the lowest voice's
        /// closing tone is the octave under the plan's line even where that lies outside the
        /// voice's range, as before the ruling. Per thread.</summary>
        [ThreadStatic] internal static bool ProbeCadenceTonesOutsideTheRange;
        /// <summary>Test switch (ruling C146): true = at the piece's last close the voice taking
        /// the major third is planned its closing tone only, its approach left to the search.</summary>
        internal static bool ProbeNoPlagalThirdApproach;
        /// <summary>Test switch (C146 first amendment): true = the fallbacks of the piece's
        /// last close are off — no fallback approach tones for the third's voice (the search
        /// gives up the voice's whole plan when its approach is refused, as before), and the
        /// composer does not write the close again with another way of the lowest voice.</summary>
        internal static bool ProbeNoLastCloseFallbacks;
        /// <summary>Test switch (C146 first amendment): true = the third's approach planned as
        /// before the amendment — from the fourth in the plagal close only, left to the search
        /// after the other ways.</summary>
        internal static bool ProbeLastThirdApproachAsBefore;
        /// <summary>Test switch (ruling C150): true = the piece's last close is written by
        /// LowestVoiceFirst whatever the style's table names for the mode (the before side
        /// of a measurement).</summary>
        internal static bool ProbeLastCloseLowestVoiceFirst;
        /// <summary>Test switch (ruling C150): true = under MajorThirdFirst the plan of the
        /// voice taking the major third is not binding (the search gives its tones up at the
        /// usual count of refusals).</summary>
        internal static bool ProbeLastThirdNotBinding;
        /// <summary>Test switch (C139 measurement): true = the grades as they stood before
        /// C139, Full at the piece's end only.</summary>
        internal static bool ProbeNoFullOnFinal;
        /// <summary>Test switch (C180 eighth amendment, for measuring only): true = the lowest
        /// voice's tone under a staged suspension is fixed as before that amendment, as the
        /// voice's last note of the bar.</summary>
        internal static bool ProbeLowestVoiceNotHeldUnderTheSuspension;
        /// <summary>Test switches (C180 tenth amendment, for measuring only, per thread; false in the
        /// app): where the highest voice steps down over the held note, the tones the highest and
        /// the lowest voice are told for the moment of its preparation are given with the bar's
        /// rhythm prescribed (two minims); and only the lowest voice is told one.</summary>
        /// <summary>Ruling C222 (2026-12-31), per thread; null or empty where nothing stands: the
        /// notes that stand on the page beside the voices being written (a melody in the score,
        /// other standing voices, the user's own notes), each voice's notes. The composer sets it
        /// before it plans a piece's cadences. Read only by the form of C180's tenth amendment
        /// (the highest voice steps down over the held note): the form is laid only where every
        /// tone it fixes is consonant with the notes that sound or are struck while it lasts;
        /// elsewhere the cadence is planned as before. (Measured without this: of four pieces
        /// around a melody in a score two were not written.)</summary>
        [ThreadStatic] internal static IReadOnlyList<IReadOnlyList<VoiceEvent>>? NotesOnThePage;

        [ThreadStatic] internal static bool ProbePreparationRhythmPrescribed;
        [ThreadStatic] internal static bool ProbeOnlyTheLowestVoiceToldThePreparation;

        /// <summary>Test switch (C139 third amendment): the least length, in chronons, of
        /// the chant's two notes before the close for a suspension to be staged. Zero =
        /// the ruling's semibreve; negative = no test, as before the amendment.</summary>
        internal static long ProbeSuspensionMinGivenLength;

        /// <summary>C139 third amendment: cadence suspensions not staged because the
        /// chant's notes before the close are shorter than a semibreve, counted over
        /// this thread's calls; the composer sets it to zero before planning.</summary>
        [ThreadStatic] internal static int SuspensionsTooShort;
        private static readonly (int Semitones, double Weight)[] TopVoiceCloseShares =
            { (12, 55.0), (-10, 13.6), (-3, 5.5), (7, 5.5), (19, 2.3) };   // −3 = the mode's third, −10 = the tenth

        /// <summary>The top voice's drawn close where it is NOT the final's
        /// octave: a completing plan on the drawn tone, or null where the draw
        /// said the octave or the drawn tone does not fit the window.</summary>
        private static CadenceVoicePlan? PlanTopVoiceClose(
            FreeVoiceSlotSpec spec, int slot, int t, int last, bool florid,
            ModeContext mode, Random draw, HashSet<int> taken)
        {
            int third = mode.IsInMode(t + 4) ? 4 : 3;
            double r = draw.NextDouble() * TopVoiceCloseShares.Sum(c => c.Weight);
            int semitones = 12;
            foreach (var c in TopVoiceCloseShares)
            {
                r -= c.Weight;
                if (r < 0) { semitones = c.Semitones; break; }
            }
            if (semitones == 12) return null;
            int close = t + (semitones == -3 ? third : semitones == -10 ? third + 12 : semitones);
            if (close > spec.Window.Highest || close < spec.Window.Lowest || close <= t
                || taken.Contains(close) || !mode.IsInMode(close))
                return null;
            return new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                florid
                    ? new[] { new PlannedShape(last, GivenNoteRhythm.SingleNote) }
                    : Array.Empty<PlannedShape>(),
                new[] { new PlannedPitch(last, florid ? 0 : -1, close, ClosingTone: true) });
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        /// <summary>A random stream of its own off the piece's seed, the seed mixed
        /// (SplitMix64) with <paramref name="salt"/>, so that the first draws of two
        /// streams do not move together from seed to seed (ruling C146).</summary>
        private static Random MixedStream(long seed, ulong salt)
        {
            unchecked
            {
                ulong z = (ulong)seed + salt * 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return new Random((int)(z & 0x7FFFFFFF));
            }
        }

        /// <summary>Consonant against the chant tone by the Renaissance
        /// vs-lowest classes (the fourth counts dissonant — the planner is
        /// conservative; the pair judge applies the full reference logic).
        /// The UNSIGNED compound-reduced interval is classified, so a fifth
        /// below the chant is a fifth, not its fourth inversion.</summary>
        internal static bool ConsonantWithChant(int pitch, int chant)
        {
            int iv = Math.Abs(pitch - chant) % 12;
            return iv is 0 or 3 or 4 or 7 or 8 or 9;
        }

        /// <summary>Two chant notes abut for tie purposes when nothing but a
        /// word-breath articulation separates them: the first note's length
        /// plus the gap completes exactly one semibreve (the C15 reading), or
        /// there is no gap at all.</summary>
        private static bool AbutsThroughBreath(VoiceEvent first, VoiceEvent second)
        {
            long gap = second.StartChronons - (first.StartChronons + first.LengthChronons);
            if (gap == 0) return true;
            return gap > 0 && first.LengthChronons + gap == Semibreve;
        }

        // ── The leading note's tritone at a close inside the piece (C156 8th amendment) ──

        /// <summary>Test switch, null in production: told, for every close
        /// <see cref="PlanLeadingNoteTritones"/> reads, "PLANNED" or why the close does
        /// not take the leading note's tritone.</summary>
        internal static Action<string>? ProbeLeadingNoteTritoneTrace;

        /// <summary>Ruling C156 eighth amendment (2026-11-26, his "our defaults must bring
        /// us to Palestrina's cadential use of the tritone"). In Palestrina's four-voice
        /// movements the leading note stands a tritone from another voice just before the
        /// arrival in 25.1% of the suspension cadences, and in 81.9% of those the lowest
        /// sounding voice is the one that steps down to the final (CadentialTritoneProbe).
        /// Here the voice that steps down is the sounding chant, so at
        /// <paramref name="share"/> of the closes that qualify the plan is rewritten:
        /// every free voice below the chant is silent through the chant's last two notes
        /// of the phrase (so the chant's step down a tone is the lowest voice's), and one
        /// voice above the chant other than the cantizans holds the fourth degree above
        /// the closing tone through the penultimate given note (the PARTNER: with the
        /// chant's note a third below it and the leading note, a diminished triad with its
        /// third lowest, from the weak minim on, for a minim), then goes to the third (or
        /// the fifth) of the close.
        /// <para>A close qualifies when: it is not the piece's last and not evaded; the
        /// chant sounds and steps down a tone onto its last note; the cantizans' leading
        /// note lies a semitone under its close and is struck on the weak minim for a
        /// minim (the suspension is staged, or the penultimate given note is a semibreve
        /// from the bar's start or a minim from the bar's middle); every free voice below
        /// the chant has a part in the plan; and a florid voice above the chant, not the
        /// cantizans and not stating a soggetto there, holds the fourth degree in its
        /// range.</para>
        /// <para>Deterministic: one stream a phrase from <paramref name="seed"/>. Returns
        /// <paramref name="plans"/> itself when nothing changes.</para></summary>
        public static IReadOnlyList<CadencePlanEntry> PlanLeadingNoteTritones(
            IReadOnlyList<CadencePlanEntry> plans,
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            ModeContext mode,
            double share,
            long seed,
            bool cantusSounds,
            int phraseCount,
            IReadOnlyCollection<int>? evadedPhrases = null,
            IReadOnlyList<IReadOnlyCollection<int>>? busySlotsByPhrase = null,
            CadenceProfile? style = null)
        {
            if (plans is null) throw new ArgumentNullException(nameof(plans));
            if (share <= 0 || !cantusSounds || plans.Count == 0) return plans;
            // Ruling C202: the style's share; null = Palestrina's.
            double partnerOnTheThirdShare = (style ?? PalestrinaCorpusProfiles.Cadence).TritonePartnerClosesOnTheThirdShare;
            List<CadencePlanEntry>? changed = null;
            for (int i = 0; i < plans.Count; i++)
            {
                int q = plans[i].Phrase;
                var busy = busySlotsByPhrase is not null && q >= 0 && q < busySlotsByPhrase.Count ? busySlotsByPhrase[q] : null;
                var rewritten = WithLeadingNoteTritone(plans[i], cf, freeSlots, mode, share,
                    partnerOnTheThirdShare, seed, phraseCount, evadedPhrases, busy);
                if (rewritten is null) continue;
                changed ??= plans.ToList();
                changed[i] = rewritten;
            }
            return changed ?? plans;
        }

        private static CadencePlanEntry? WithLeadingNoteTritone(
            CadencePlanEntry entry, IReadOnlyList<VoiceEvent> cf, IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            ModeContext mode, double share, double partnerOnTheThirdShare, long seed, int phraseCount, IReadOnlyCollection<int>? evadedPhrases,
            IReadOnlyCollection<int>? busySlots)
        {
            CadencePlanEntry? No(string why) { ProbeLeadingNoteTritoneTrace?.Invoke(why); return null; }
            if (entry.Phrase >= phraseCount - 1) return No("the piece's last close");   // it keeps its ways (C146)
            // C156 twelfth amendment: the chant is not the stepping voice of such a close.
            if (entry.BetweenWrittenVoices) return No("made by two written voices");
            if (evadedPhrases is not null && evadedPhrases.Contains(entry.Phrase)) return No("evaded");
            var cantizans = entry.Voices.FirstOrDefault(v => v.Role == CadenceRole.Cantizans);
            if (cantizans is null) return No("no voice rises onto the closing tone");
            bool suspended = cantizans.Device == CadenceDevice.Suspension;
            if (!suspended && freeSlots[cantizans.Slot].Species != SpeciesLevel.Florid) return No("the leading note's voice is not florid");
            if (!cantizans.Pins.Any(pin => pin.ClosingTone)) return No("no closing tone planned");
            var closing = cantizans.Pins.First(pin => pin.ClosingTone);
            int last = closing.GivenIndex, penult = last - 1;
            if (penult < 0 || last >= cf.Count) return No("no penultimate given note");
            if (!cantizans.Pins.Any(pin => pin.GivenIndex == penult)) return No("no leading note planned");
            var leading = cantizans.Pins.First(pin => pin.GivenIndex == penult);
            if (closing.Pitch - leading.Pitch != 1) return No("the leading note is not a semitone under the close");
            int t = entry.ClosingTone;
            if (cf[penult].Pitch != t + 2) return No("the chant does not step down a tone");
            // Where no suspension is staged, the leading note must still be struck on the
            // weak minim and last a minim, as the suspension's resolution does (Palestrina:
            // the cadence's tritone sounds more than a crotchet and a minim at most in
            // 75.6%, and his diminished triads begin on the weak minim in 65.7%). The
            // chant's note before its last is a semibreve from the bar's start (the
            // leading note's voice sings it as two minims) or a minim from the bar's
            // middle (it sings it as one note); any other, and the close is left as it is.
            GivenNoteRhythm? leadingShape = null;
            if (!suspended)
            {
                var given = cf[penult];
                if (given.LengthChronons == Semibreve && given.StartChronons % Semibreve == 0)
                    leadingShape = GivenNoteRhythm.TwoNotes;
                else if (given.LengthChronons == Semibreve / 2 && given.StartChronons % Semibreve == Semibreve / 2)
                    leadingShape = GivenNoteRhythm.SingleNote;
                else return No("the leading note would not be struck on the weak minim for a minim");
                if (cantizans.Shapes.Any(sh => sh.GivenIndex == penult)) return No("the leading note's voice has a rhythm prescribed there");
            }

            var stream = MixedStream(seed, 0x7C56UL + (ulong)entry.Phrase);
            double drawn = stream.NextDouble(), closeDraw = stream.NextDouble();
            if (drawn >= share) return No("not drawn");

            // Every free voice below the chant must hold a part here, to be planned silent.
            for (int s = 0; s < freeSlots.Count; s++)
                if (!freeSlots[s].Above && !entry.Voices.Any(v => v.Slot == s)) return No("a voice below the chant has no part in the close");

            // The partner: the fourth degree above the closing tone, above the chant's note.
            int partnerSlot = -1, partner = 0;
            for (int s = 0; s < freeSlots.Count && partnerSlot < 0; s++)
            {
                var spec = freeSlots[s];
                if (!spec.Above || s == cantizans.Slot || spec.Species != SpeciesLevel.Florid) continue;
                if (busySlots is not null && busySlots.Contains(s)) continue;         // it states a soggetto there
                foreach (int tone in new[] { t + 5, t + 17, t + 29 })
                    if (tone >= spec.Window.Lowest && tone <= spec.Window.Highest && mode.IsInMode(tone))
                    { partnerSlot = s; partner = tone; break; }
            }
            if (partnerSlot < 0) return No("no voice above the chant is free to hold the fourth degree");
            var partnerSpec = freeSlots[partnerSlot];
            int third = partner - (mode.IsInMode(t + 4) ? 1 : 2), fifth = partner + 2;
            bool Holds(int tone) => tone >= partnerSpec.Window.Lowest && tone <= partnerSpec.Window.Highest;
            int partnerClose = closeDraw < partnerOnTheThirdShare
                ? (Holds(third) ? third : fifth)
                : (Holds(fifth) ? fifth : third);
            if (!Holds(partnerClose)) return No("the partner's close lies outside its range");
            ProbeLeadingNoteTritoneTrace?.Invoke("PLANNED");

            var partnerPlan = new CadenceVoicePlan(partnerSlot, CadenceRole.Altizans, CadenceDevice.None,
                new[] { new PlannedShape(penult, GivenNoteRhythm.SingleNote), new PlannedShape(last, GivenNoteRhythm.SingleNote) },
                new[] { new PlannedPitch(penult, 0, partner), new PlannedPitch(last, 0, partnerClose, ClosingTone: true) },
                LeadingNoteTritonePartner: true);
            var voices = new List<CadenceVoicePlan>(entry.Voices.Count + 1);
            bool placed = false;
            foreach (var v in entry.Voices)
            {
                if (v.Slot == partnerSlot) { voices.Add(partnerPlan); placed = true; continue; }
                // Where no suspension is staged, the leading note's voice sings the
                // penultimate given note as two minims, so that the leading note (its last
                // attack there) is struck on the weak minim and lasts a minim, as the
                // suspension's resolution does.
                if (ReferenceEquals(v, cantizans) && leadingShape is { } shape)
                {
                    voices.Add(v with { Shapes = v.Shapes.Append(new PlannedShape(penult, shape)).OrderBy(sh => sh.GivenIndex).ToList() });
                    continue;
                }
                // A voice below the chant is silent through the chant's last two notes of
                // the phrase, so that the chant's step down a tone is the lowest voice's.
                voices.Add(freeSlots[v.Slot].Above ? v : v with
                {
                    Shapes = v.Shapes.Where(sh => sh.GivenIndex != penult && sh.GivenIndex != last).ToList(),
                    Pins = v.Pins.Where(pin => pin.GivenIndex != penult && pin.GivenIndex != last).ToList(),
                    RestGiven = new[] { penult, last },
                });
            }
            if (!placed) voices.Add(partnerPlan);
            return entry with { Voices = voices };
        }

        // ── The staged suspension against the notes that sound (C139 2nd amendment) ──

        /// <summary>Ruling C139 second amendment (2026-11-17, his "yes, build that
        /// test"): a staged cantizans suspension stands only where its three
        /// planned tones fit the notes that really sound beside it — the
        /// standing voices the planner itself never reads (the chant, when the
        /// plans are made on a silent frame; any other standing material). Where
        /// they do not fit, the voice takes its part from
        /// <paramref name="plainPlans"/> (the same plans made with no suspension
        /// staged): the close keeps its grade and loses only the suspension.
        /// <para>The fit: the preparation and the leading tone are each
        /// consonant with every standing note sounding when they are struck and
        /// with every standing note struck while they sound, and the closing
        /// tone with every standing note sounding at its strike. The half bar
        /// in which the held tone stands as the suspension is not tested — a
        /// dissonance there is the figure.</para>
        /// <para>Ruling C180 eighth amendment (2026-12-29): the lowest voice's tone
        /// that is held under the suspension from the bar's start is tested too. It
        /// stands where the suspension stands and the tone is consonant with every
        /// standing note sounding or struck in that bar; elsewhere the tone goes back
        /// to the place the plain plan gives it, the voice's last note of the bar.</para></summary>
        public static IReadOnlyList<CadencePlanEntry> FitSuspensionsToSoundingVoices(
            IReadOnlyList<CadencePlanEntry> plans,
            IReadOnlyList<CadencePlanEntry> plainPlans,
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<IReadOnlyList<VoiceEvent>> soundingVoices,
            out int kept, out int dropped)
        {
            kept = 0; dropped = 0;
            if (plans is null) throw new ArgumentNullException(nameof(plans));
            if (soundingVoices is null || soundingVoices.Count == 0) return plans;

            bool Clear(long from, long to, int pitch)
            {
                // Every standing note sounding at `from`, or struck inside
                // (from, to), is consonant with the pitch.
                foreach (var voice in soundingVoices)
                    foreach (var e in voice)
                    {
                        long s = e.StartChronons, en = s + e.LengthChronons;
                        bool soundsAtStrike = s <= from && from < en;
                        bool struckInside = s > from && s < to;
                        if ((soundsAtStrike || struckInside) && !ConsonantWithChant(pitch, e.Pitch))
                            return false;
                    }
                return true;
            }

            var result = new List<CadencePlanEntry>(plans.Count);
            foreach (var entry in plans)
            {
                List<CadenceVoicePlan>? voices = null;
                for (int i = 0; i < entry.Voices.Count; i++)
                {
                    var vp = entry.Voices[i];
                    if (vp.Device != CadenceDevice.Suspension || vp.Pins.Count < 3) continue;
                    var prep = vp.Pins[0]; var resolution = vp.Pins[1]; var close = vp.Pins[2];
                    if (prep.GivenIndex < 0 || close.GivenIndex >= cf.Count) continue;
                    var ante = cf[prep.GivenIndex]; var penult = cf[resolution.GivenIndex]; var last = cf[close.GivenIndex];
                    // C156 ninth amendment: a preparation held over the whole given note
                    // (one tied note) is struck at its start, not at its middle.
                    bool wholeNote = vp.Shapes.Any(sh => sh.GivenIndex == prep.GivenIndex
                        && sh.Shape == GivenNoteRhythm.SingleNoteTied);
                    long prepStart = wholeNote ? ante.StartChronons : ante.StartChronons + ante.LengthChronons / 2;
                    long resolutionStart = penult.StartChronons + penult.LengthChronons / 2;
                    bool fits = Clear(prepStart, penult.StartChronons, prep.Pitch)
                        && Clear(resolutionStart, penult.StartChronons + penult.LengthChronons, resolution.Pitch)
                        && Clear(last.StartChronons, last.StartChronons + 1, close.Pitch);
                    if (fits) { kept++; continue; }
                    var plain = plainPlans?.FirstOrDefault(e => e.Phrase == entry.Phrase)
                        ?.Voices.FirstOrDefault(v => v.Slot == vp.Slot);
                    if (plain is null || plain.Device == CadenceDevice.Suspension) continue;
                    voices ??= entry.Voices.ToList();
                    voices[i] = plain;
                    dropped++;
                }
                // C180 eighth amendment: the lowest voice's tone held under the suspension from
                // the bar's start stands only where the suspension still stands and the tone is
                // consonant, through the whole bar, with the notes that stand on the page.
                // Elsewhere it goes back to where the plain plan has it: the voice's last note
                // of the bar, the bar's rhythm left to the search (measured: around two given
                // melodies in eighth notes 4 of 256 seeds were finished with the tone held
                // everywhere, 16 before the amendment).
                var plainEntry = plainPlans?.FirstOrDefault(e => e.Phrase == entry.Phrase);
                var asFitted = (IReadOnlyList<CadenceVoicePlan>?)voices ?? entry.Voices;
                bool staged = asFitted.Any(v => v.Device == CadenceDevice.Suspension);
                for (int i = 0; plainEntry is not null && i < asFitted.Count; i++)
                {
                    var vp = asFitted[i];
                    var plain = plainEntry.Voices.FirstOrDefault(v => v.Slot == vp.Slot);
                    if (plain is null || vp.Device == CadenceDevice.Suspension) continue;
                    var held = vp.Pins.Where(pin => !pin.ClosingTone && pin.AttackOrdinal == 0
                            && pin.GivenIndex >= 0 && pin.GivenIndex < cf.Count
                            && vp.Shapes.Any(sh => sh.GivenIndex == pin.GivenIndex && sh.Shape == GivenNoteRhythm.SingleNote)
                            && plain.Pins.Any(was => was.GivenIndex == pin.GivenIndex && was.Pitch == pin.Pitch
                                && was.AttackOrdinal == -1 && !was.ClosingTone))
                        .ToList();
                    if (held.Count == 0) continue;
                    if (staged && held.All(pin => Clear(cf[pin.GivenIndex].StartChronons,
                            cf[pin.GivenIndex].StartChronons + cf[pin.GivenIndex].LengthChronons, pin.Pitch)))
                        continue;
                    var bars = held.Select(pin => pin.GivenIndex).ToHashSet();
                    voices ??= entry.Voices.ToList();
                    voices[i] = vp with
                    {
                        Shapes = vp.Shapes.Where(sh => !bars.Contains(sh.GivenIndex))
                            .Concat(plain.Shapes.Where(sh => bars.Contains(sh.GivenIndex)))
                            .OrderBy(sh => sh.GivenIndex).ToList(),
                        Pins = vp.Pins.Select(pin => held.Contains(pin) ? pin with { AttackOrdinal = -1 } : pin).ToList(),
                    };
                }
                result.Add(voices is null ? entry : entry with { Voices = voices });
            }
            return result;
        }

        // ── Evasion realization (C34 item 1 piece C) ─────────────────────────

        /// <summary>Realizes the seam plans' drawn cadence evasions as PIN
        /// rewrites — a pure post-pass over the planned entries; nothing else
        /// changes, and a phrase with no drawn evasion is returned untouched.
        /// The four kinds are the corpus analyzer's own categories (§2.7),
        /// realized on the plan's roles:
        /// <list type="bullet">
        /// <item>Deflected — the cantizans' CLOSE pin falls to the scale
        /// degree below the resolution tone instead of rising to the close
        /// (the treatises' standard evaded close, the 7→6 escape). Its role
        /// tag stands: the plan staged a cantizans that deflects.</item>
        /// <item>StepsUp — the basizans' approach pin moves to the scale
        /// degree below its close, so the arrival is entered by rising step
        /// instead of the licensed leap.</item>
        /// <item>Restruck — the basizans' approach pin takes the close's own
        /// pitch: the arrival is a re-strike, not a motion.</item>
        /// <item>RestsAtResolution — the basizans' CLOSE pin is removed (the
        /// approach stands, the arrival is unpinned). PARTIAL: the voice may
        /// still freely sound at the arrival — planned true silence there
        /// needs arrival-column removal, deferred to the free-fabric work
        /// (SEAM_TEXTURE_PLAN LIMITATION 3's realized-vs-drawn gap).</item>
        /// </list>
        /// A rewritten pin the engine's gates refuse falls to the standing
        /// abandonment valve — the close completes or the plan abandons,
        /// never a dead end.</summary>
        public static IReadOnlyList<CadencePlanEntry> ApplyEvasions(
            IReadOnlyList<CadencePlanEntry> plans,
            IReadOnlyList<Texture.SeamPlanEntry>? seamPlans,
            ModeContext mode)
        {
            if (plans is null) throw new ArgumentNullException(nameof(plans));
            if (seamPlans is not { Count: > 0 }) return plans;
            if (mode.PitchClasses.IsDefaultOrEmpty) return plans;
            int[] scale = mode.PitchClasses
                .Select(pc => ((pc % 12) + 12) % 12).Distinct().OrderBy(x => x).ToArray();
            if (scale.Length < 5) return plans;

            var evasionOf = new Dictionary<int, Texture.CadenceEvasion>();
            foreach (var seam in seamPlans)
                if (seam.Evasion is { } ev)
                    evasionOf[seam.Boundary] = ev;
            if (evasionOf.Count == 0) return plans;

            var result = new List<CadencePlanEntry>(plans.Count);
            foreach (var entry in plans)
            {
                if (!evasionOf.TryGetValue(entry.Phrase, out var evasion))
                {
                    result.Add(entry);
                    continue;
                }
                var voices = new List<CadenceVoicePlan>(entry.Voices.Count);
                foreach (var vp in entry.Voices)
                {
                    if (vp.Slot != evasion.Slot || vp.Pins.Count == 0)
                    {
                        voices.Add(vp);
                        continue;
                    }
                    var pins = vp.Pins.ToList();
                    switch (evasion.Kind)
                    {
                        case Texture.EvasionKind.Deflected:
                        {
                            // The close pin falls one scale degree below the
                            // RESOLUTION tone (7→6): from the close, two
                            // degrees down.
                            var close = pins[^1];
                            pins[^1] = close with
                            { Pitch = StepDegrees(close.Pitch, -2, scale) };
                            break;
                        }
                        case Texture.EvasionKind.StepsUp when pins.Count >= 2:
                        {
                            pins[^2] = pins[^2] with
                            { Pitch = StepDegrees(pins[^1].Pitch, -1, scale) };
                            break;
                        }
                        case Texture.EvasionKind.Restruck when pins.Count >= 2:
                        {
                            pins[^2] = pins[^2] with { Pitch = pins[^1].Pitch };
                            break;
                        }
                        case Texture.EvasionKind.RestsAtResolution:
                        {
                            pins.RemoveAt(pins.Count - 1);
                            break;
                        }
                        default:
                            voices.Add(vp);
                            continue;
                    }
                    voices.Add(vp with { Pins = pins });
                }
                result.Add(entry with { Voices = voices });
            }
            return result;
        }

        /// <summary>The pitch <paramref name="degrees"/> scale degrees away
        /// from <paramref name="pitch"/> on the mode's own scale (degree
        /// arithmetic — the imitation planner's discipline; no ficta).</summary>
        private static int StepDegrees(int pitch, int degrees, int[] scale)
        {
            int pc = ((pitch % 12) + 12) % 12;
            int idx = Array.IndexOf(scale, pc);
            if (idx < 0) return pitch + degrees; // off-scale pin: chromatic fallback
            int oct = (pitch - pc) / 12;
            int degree = oct * scale.Length + idx + degrees;
            int s = scale.Length;
            int newOct = (int)Math.Floor(degree / (double)s);
            return newOct * 12 + scale[degree - newOct * s];
        }
    }
}
