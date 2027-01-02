using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using FullStopLengths = Zylafaun.Services.Generators.Counterpoint.Figures.FullStopLengths;
using QuickFigures = Zylafaun.Services.Generators.Counterpoint.Figures.QuickFigures;
using SectionPace = Zylafaun.Services.Generators.Counterpoint.Figures.SectionPace;
using SectionPaces = Zylafaun.Services.Generators.Counterpoint.Figures.SectionPaces;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// The settings of the ByLengthPitchTogether writing technique (ruling C154, 2026-11-23; a writing
    /// technique carries its own settings, ruling C122). Every value here was fitted in the
    /// melody-as-source test program (2026-11-15 to 2026-11-22, rulings C130 to C153) against
    /// Palestrina's movements, each mode against his movements of that mode and ambitus (ruling
    /// C152); <see cref="For"/> gives a mode's own set. The values common to every mode are
    /// the defaults of the properties; a mode's table entry holds the values fitted mode by
    /// mode. The comment on each property names the test program's switch it was fitted under
    /// (SILENT_FRAME_ and the name), so a later fit in the test program can be carried here
    /// value for value.
    /// <para>A SHARE is a number from 0 to 1: at that share of the places named, drawn from the
    /// seed, the thing named is not offered (or is the only thing offered). A PRICE is added
    /// to a candidate's ranking cost (a negative price is a preference). A WEIGHT of the
    /// rules of the weak minim is a share in percent (ruling C153 first amendment).</para>
    /// </summary>
    public sealed record ByLengthPitchTogetherWritingSettings
    {
        // ── The given melody ─────────────────────────────────────────────────────────

        /// <summary>The melody's shortest note is read as a crotchet: every note is
        /// lengthened by the smallest whole-number factor that makes it so (SHORTEST).</summary>
        public bool ShortestMelodyNoteReadAsCrotchet { get; init; } = true;

        /// <summary>Each run of repeated melody notes with no rest between is read as one
        /// longer note (JOIN).</summary>
        public bool RepeatedMelodyNotesJoined { get; init; } = true;

        // ── The plan ─────────────────────────────────────────────────────────────────

        /// <summary>A section of the plan ends only on a note the mode closes on (its final,
        /// fifth or third) reached by step (PLAN=strict); false = any note of the chord on
        /// one of those degrees. FALSE AS SHIPPED since ruling C222 (2026-12-31): with the
        /// strict test a cadence on the mode's fifth could be drawn only where the melody's
        /// note is the fifth itself, 21 of 100 section ends (traced 2026-12-30). Lassus and
        /// Gesualdo keep the strict test.</summary>
        public bool StrictCadenceTest { get; init; }

        /// <summary>Ruling C202 (2026-12-24): the length, in whole measures, a section of the
        /// plan aims at: of the melody's notes a section may end on, the one nearest to it is
        /// tried first. It stood in the plan's code before (7).</summary>
        public int SectionLengthAimedAtMeasures { get; init; } = 7;

        /// <summary>Ruling C202: the shortest length of a section, in whole measures; a section
        /// is also not ended where less than this is left of the melody (4 before, in the
        /// code).</summary>
        public int ShortestSectionMeasures { get; init; } = 4;

        /// <summary>Ruling C202: the longest length of a section, in whole measures (12 before,
        /// in the code). A section goes beyond it only where the melody has no note a section
        /// can end on.</summary>
        public int LongestSectionMeasures { get; init; } = 12;

        /// <summary>Ruling C208 first amendment (2026-12-31, his "the plan should lengthen the
        /// sections to fit"): the three lengths above are for a soggetto of five notes; a
        /// section whose soggetto has more is cut this many measures longer for each note
        /// beyond five (the sum rounded to whole measures). 0 = every section as before.
        /// 2 as shipped, in every style. Measured in Palestrina's style (96 pieces a set, soggetti
        /// of 7 notes; phrases that open in imitation, Palestrina 66.2 of 100): 0 measures more
        /// 42.9, 1 measure 60.0, 2 measures 70.4 with the measuring order of the cadences, 66.1
        /// with the program's own. With a soggetto of five notes nothing changes.</summary>
        public double SectionMeasuresMoreForEachSoggettoTone { get; init; } = 2;

        /// <summary>Ruling C222 (2026-12-31): the same number where the given melody stands in a
        /// span of a score. 1 as shipped for Palestrina. Measured there (four melodies, with none
        /// and with six empty measures before them, 24 seeds, 192 pieces, a new agent; pieces
        /// written): 0 measures more 165, 0.5: 189, 1: 191, 1.5: 186, 2: 182. With 2, "Set by the
        /// program" drew nine notes for a melody of 17 measures, whose one section was then the
        /// whole melody (20 of 24 written, 18 s each; with 1: 24 of 24); with 0, a melody of nine
        /// measures was never written. Lassus's and Gesualdo's styles keep 2.</summary>
        public double SectionMeasuresMoreForEachSoggettoToneAroundAGivenMelody { get; init; } = 1;

        /// <summary>C208 first amendment: where the agent's "Soggetto tones" is "Set by the
        /// program", each section draws its soggetto's number of notes by these weights: of 4,
        /// 5, 6, 7, 8 and 9 notes. The draw is of the melody and the section, never of the
        /// section before. As shipped: Palestrina's soggetti in his 448 movements for four voices
        /// in duple metre (2,442 soggetti, the study of 2026-12-26): 41 of 4 notes, 393 of 5,
        /// 440 of 6, 416 of 7, 393 of 8, 243 of 9. Lassus's and Gesualdo's styles have 5 notes
        /// alone until their own soggetti are counted (<see cref="FiveNotesAlone"/>).</summary>
        public double[] SoggettoToneWeightsWhereTheProgramSets { get; init; } = { 41, 393, 440, 416, 393, 243 };

        /// <summary>The weights of a style whose soggetti are not counted yet: every section's
        /// soggetto has five notes, as before C208's first amendment.</summary>
        internal static double[] FiveNotesAlone => new double[] { 0, 1, 0, 0, 0, 0 };

        /// <summary>The three lengths together, as the plan reads them.</summary>
        internal ChantLedPlanBuilder.SectionLengths SectionLengths =>
            new(SectionLengthAimedAtMeasures, ShortestSectionMeasures, LongestSectionMeasures, SectionMeasuresMoreForEachSoggettoTone);

        /// <summary>C208 first amendment: how many notes each section's soggetto has, under an
        /// agent's settings of imitation.</summary>
        /// <summary>The three lengths together where the given melody stands in a span of a score
        /// (<paramref name="aMelodyInTheScore"/>), and where it does not.</summary>
        internal ChantLedPlanBuilder.SectionLengths SectionLengthsAround(bool aMelodyInTheScore) => aMelodyInTheScore
            ? SectionLengths with { MeasuresMoreForEachSoggettoTone = SectionMeasuresMoreForEachSoggettoToneAroundAGivenMelody }
            : SectionLengths with { QuickFactor = QuickSectionLengthFactor, QuickShare = QuickSectionsShare };

        /// <summary>The part of a piece's time "Section pace weights" asks for in crotchets and with quavers.</summary>
        private double QuickSectionsShare
        {
            get
            {
                double Of(int pace) => SectionPaceWeights.TryGetValue(SectionPaces.Names[pace], out double weight) ? Math.Max(0, weight) : 0;
                double quick = Of((int)SectionPace.InCrotchets) + Of((int)SectionPace.WithQuavers), all = quick + Of((int)SectionPace.Slow);
                return all > 0 ? quick / all : 0;
            }
        }

        internal ChantLedPlanBuilder.SoggettoLengths SoggettoLengthsUnder(Generators.Counterpoint.Imitation.ImitationPlannerOptions imitation) =>
            new(imitation.SoggettoToneCount, imitation.SoggettoTonesSetByTheProgram ? SoggettoToneWeightsWhereTheProgramSets : null);

        /// <summary>A voice whose entry in a section is delayed rests until it enters
        /// (ENTRY_REST; the agent's SingThroughEntryDelay off). Ruling C177 (2026-12-06):
        /// false as shipped (it was true): the voice sings through its delay and rests
        /// only before its entry, for a length drawn from Palestrina's rests before
        /// entries, so that two voices are seldom out together. With true the pieces
        /// sounded two voices 22.8% of the time against his 10.0%, three voices 18.8%
        /// against his 37.5%.</summary>
        public bool VoicesRestUntilTheirEntry { get; init; }

        /// <summary>Ruling C177 (2026-12-06): where a voice sings through its delay and
        /// rests only before its entry (<see cref="VoicesRestUntilTheirEntry"/> off), that
        /// rest is a whole number of bars, so that it begins on a bar's start
        /// (ENTRY_REST_WHOLE). Not read while the voices rest until their entry.</summary>
        public bool EntryRestsOfWholeBars { get; init; } = true;

        /// <summary>Ruling C177 (2026-12-06): at the piece's first section a voice whose
        /// entry is delayed is silent until it enters, whatever
        /// <see cref="VoicesRestUntilTheirEntry"/> says of the later sections, so that the
        /// piece opens with one voice and the others come in one after another
        /// (OPENING_SILENT).</summary>
        public bool OpeningVoicesSilentUntilTheyEnter { get; init; } = true;

        /// <summary>The share of closes (every close but the piece's last) at which a voice
        /// that is neither the close's cantizans nor its basizans sings through
        /// (CLOSE_THROUGH).</summary>
        public double CloseSingThroughShare { get; init; } = 1;

        /// <summary>A voice keeping its part in a close may leave its closing tone at the
        /// bar's middle (CLOSE_OPEN).</summary>
        public bool CloseOpensAtBarMiddle { get; init; } = true;

        /// <summary>The planned suspension figures of ruling C105 are drawn (false:
        /// NO_FIGURES=on; the suspensions come from the settings below).</summary>
        public bool SuspensionFiguresPlanned { get; init; }

        /// <summary>The share of seams between sections at which a voice rests, and how many
        /// notes of the plan's line the rest may be extended by (SEAM_REST). Ruling C177
        /// (2026-12-06): 1 and 8 as shipped (they were 0.9 and 6, fitted while the voices
        /// rested until their entry): with the entry rests short, the rest at the seam
        /// carries more of a line's resting time.</summary>
        public double SeamRestRate { get; init; } = 1;
        public int SeamRestExtensionGivenNotes { get; init; } = 8;

        /// <summary>Ruling C177 third amendment (2026-12-10), an experiment: 0 as shipped.
        /// The share of the rests at a seam that end at the middle of their last bar: the
        /// voice is given a minim of rest and a note there, so the rest is a minim shorter
        /// (an odd count of minims) and the voice enters at a bar's middle. Measured: of the
        /// program's 1,321 planned rests that ended on a bar's start (96 pieces), 953 were
        /// rests at a seam, of 6 minims and more for the most part; Palestrina's rests of a
        /// semibreve or more inside a voice end at a bar's middle at 61.5%.</summary>
        public double SeamRestEndsAtBarMiddleShare { get; init; }

        // ── Note lengths ─────────────────────────────────────────────────────────────

        /// <summary>The weight of each note length (in crotchets) by the crotchet of the bar
        /// where the note is struck (the first, second, third, fourth), fitted place by
        /// place to Palestrina's table (NOTES, NOTE_WEIGHTS). Fitted again in ruling C203's first
        /// amendment: a third of the notes are now the soggetti's, planned mostly in minims, and
        /// the free notes between them make up for it; and once more in ruling C205, with the
        /// factors on a note held over the bar line, so that the voices move apart. Quavers are not on the
        /// technique's lattice, so a note struck on the second or fourth crotchet is a
        /// crotchet. Ruling C222 (2026-12-31): the crotchet at the bar's start 11 (8 before) and
        /// at its middle 25 (18), fitted with "Crotchet after crotchet factor".</summary>
        public IReadOnlyList<IReadOnlyList<(int Crotchets, double Weight)>> NoteLengthWeightsByPlace { get; init; }
            = new (int, double)[][]
            {
                new[] { (1, 11.0), (2, 1.0), (3, 80.0), (4, 700.0), (6, 100.0), (8, 600.0) },
                new[] { (1, 100.0) },
                new[] { (1, 25.0), (2, 26.0), (3, 250.0), (4, 450.0) },
                new[] { (1, 100.0) },
            };

        /// <summary>The factor on each length's weight by the voice's place in the texture:
        /// the top voice, the inner voices, the bottom voice, each six factors for the
        /// lengths of 1, 2, 3, 4, 6 and 8 crotchets (VOICE_LENGTHS).</summary>
        public double[][] NoteLengthFactorsByVoice { get; init; } = Voices(
            new[] { 3.59, 0.75, 1.65, 0.77, 0.41, 0.41 },
            new[] { 0.61, 1.40, 0.74, 0.85, 0.55, 0.55 },
            new[] { 0.69, 0.75, 0.96, 1.27, 2.52, 2.52 });

        /// <summary>Ranking points per unit of the length draw (NOTE_SCALE).</summary>
        public double NoteLengthScale { get; init; } = 100;

        /// <summary>The preference for a length whose next note can pass, and the price of a
        /// length whose next note cannot (NOTE_AHEAD, NOTE_NOPASS).</summary>
        public double LengthWithPassingNoteAheadPreference { get; init; } = 300;
        public double LengthWithNoPassingNoteAheadPrice { get; init; } = 100;

        /// <summary>The factor on the weight of a length that carries the note over the bar
        /// line, for the lowest voice and for the other voices (CROSSING). Ruling C205: 5 and
        /// 14 (0.4 and 2 before): a voice that sounds at a bar's start strikes there 76% of the
        /// time in Palestrina, 86% in the program before, 76% with these.</summary>
        public double LengthOverBarLineFactorLowest { get; init; } = 5.0;
        public double LengthOverBarLineFactorUpper { get; init; } = 14.0;

        /// <summary>The factor on the weight of a length whose note would end where every other
        /// sounding voice begins a note, two of them at the least (ruling C205). 1 = none.
        /// Of 100 moments at which a voice strikes while three or four sound, all four strike
        /// at 10 in Palestrina; at 16 in the program before, 12 with this value.</summary>
        public double LengthEndingWhereAllVoicesStrikeFactor { get; init; } = 0.01;

        /// <summary>The factor on the weight of a crotchet where the voice's note before it is a
        /// crotchet that ends there (ruling C205 first amendment). 1 = none. Palestrina's crotchets
        /// stand in runs: of his crotchets 27 in 100 semibreves stand in runs of five or more, of
        /// the program's 6 before this value. 28 AS SHIPPED since ruling C222 (2026-12-31; three
        /// samples with the crotchet weights 11 and 25: 25.6 in runs of five or more, crotchets
        /// 113.5 in 100 semibreves against his 105.8); Lassus and Gesualdo 1.</summary>
        public double CrotchetAfterCrotchetFactor { get; init; } = 28;

        /// <summary>Ruling C222 (2026-12-31): No = the factor above is read as 1 in a piece written
        /// around a melody that stands in the score (or any notes on the page); Yes = there too. No
        /// as shipped: measured on 96 such pieces, the typical time to write one was 4.6 seconds
        /// with the factor and 2.3 without it.</summary>
        public bool CrotchetRunsAlsoAroundAGivenMelody { get; init; }

        /// <summary>The discount on a rhythm that states part of a soggetto's rhythm
        /// (SHAPE_DISCOUNT; 7.5 a tone in the first technique).</summary>
        public double SoggettoRhythmStatementDiscount { get; init; }

        // ── Moves from note to note ──────────────────────────────────────────────────

        /// <summary>Prices by kind of move: the same note again, a step, a third, a larger
        /// leap, and a second that turns back (MOVE).</summary>
        public (double Same, double Step, double Third, double Leap, double TurnBack) MovePrices { get; init; }
            = (-180, -200, -55, 350, -35);

        /// <summary>Added to <see cref="MovePrices"/> by the voice's place in the texture:
        /// the top voice, the inner voices, the bottom voice, each four prices for the same
        /// note, a step, a third, a larger leap (VOICE_MOVES).</summary>
        public double[][] MovePricesByVoice { get; init; } = Voices(
            new double[] { -50, 0, -60, -150 },
            new double[] { -30, 0, 15, 150 },
            new double[] { 43, 20, 0, -115 });

        /// <summary>Prices on reaching a crotchet on the bar's second or fourth crotchet by
        /// the same note again, and by a third or a larger leap (WEAK_MOVE).</summary>
        public (double Same, double Leap) WeakCrotchetMovePrices { get; init; } = (1_000_000, 1_000_000);

        /// <summary>The price on a fourth note that continues a rocking between two pitches
        /// (ROCKING), and the share of places where that fourth note is not offered
        /// (ROCKING_WITHHELD).</summary>
        public double RockingPrice { get; init; } = 600;
        public double RockingFourthNoteWithheldShare { get; init; } = 0.3;

        /// <summary>The share of places with a surviving step where thirds and leaps are not
        /// offered (STEPS_ONLY), and of those places the share where the same note again is
        /// not offered either (STEPS_SAME).</summary>
        public double StepsOnlyShare { get; init; } = 0.2;
        public double StepsOnlySameNoteWithheldShare { get; init; }

        /// <summary>In the steps-only test, on the bar's start, a step onto a dissonance over
        /// the held lowest note is no surviving step (STEPS_CONSONANT).</summary>
        public bool StepsOnlyCountsConsonantStepsOverHeldLowest { get; init; } = true;

        /// <summary>A step out and a step back a semitone off where the voice started
        /// (B natural, C, B flat in one voice) is not written (INFLECTED_RETURN).</summary>
        public bool InflectedReturnRefused { get; init; } = true;

        // ── Crotchets and their dissonances ──────────────────────────────────────────

        /// <summary>The preference for the passing crotchet (PASSING_PREF), and for a held
        /// note under which a written crotchet passes (HELD_PASSING).</summary>
        public double PassingCrotchetPreference { get; init; } = 400;
        public double HeldUnderPassingCrotchetPreference { get; init; } = 400;

        /// <summary>A passing crotchet is not put to the whole-chord test (PASSING_CHORD).</summary>
        public bool PassingCrotchetSkipsChordTest { get; init; } = true;

        /// <summary>The share of weak-crotchet places with a surviving passing crotchet where
        /// only passing crotchets are offered (PASSING_ONLY).</summary>
        public double PassingOnlyShare { get; init; } = 1;

        /// <summary>The share of weak-crotchet places with no passing crotchet where a
        /// dissonant step that could only turn back is not offered (NEIGHBOUR_WITHHELD).</summary>
        public double TurningStepWithheldShare { get; init; } = 0.4;

        /// <summary>Ruling C221 (2026-12-31, the two repairs to the lowest voice's passing
        /// crotchets). The share of the lowest voice's passing crotchets that step DOWN on the
        /// semibreve's second crotchet and are already dissonant with the highest voice and one
        /// voice between, at which the other voice between is not given a note dissonant with it
        /// too (a fourth above it counts), while another note remains. The voices between are
        /// written after the lowest, so the rule acts on their notes. Palestrina's falling
        /// passing crotchets on the second crotchet are dissonant with all three voices at 12.2
        /// of 100, the program's were at 26.3. 0 = no note withheld.</summary>
        /// <remarks>All four shares of C221 are 1 AS SHIPPED since ruling C222 (2026-12-31); Lassus
        /// and Gesualdo 0.</remarks>
        public double LowestFallingCrotchetDissonantWithAllOnTheSecondWithheldShare { get; init; } = 1;

        /// <summary>C221: the same on the semibreve's fourth crotchet (Palestrina 8.4 of 100, the
        /// program 20.5).</summary>
        public double LowestFallingCrotchetDissonantWithAllOnTheFourthWithheldShare { get; init; } = 1;

        /// <summary>C221: the share of the lowest voice's passing crotchets that step UP on the
        /// semibreve's second crotchet, at which a voice between the lowest and the highest is
        /// not given the note the lowest voice steps up to next where it would still be holding
        /// it then (the two would meet in unison), while another note remains. Palestrina's
        /// rising passing crotchets on the second crotchet go on into a unison at 17.9 of 100,
        /// the program's did at 25.3. 0 = no note withheld.</summary>
        public double LowestStepIntoUnisonAfterTheSecondCrotchetWithheldShare { get; init; } = 1;

        /// <summary>C221: the same after the semibreve's fourth crotchet (Palestrina 5.5 of 100,
        /// the program 15.8).</summary>
        public double LowestStepIntoUnisonAfterTheFourthCrotchetWithheldShare { get; init; } = 1;

        /// <summary>The share of crotchets on the bar's middle judged as weak notes, where a
        /// dissonant one must pass (MIDDLE_CROTCHET).</summary>
        public double MiddleCrotchetJudgedWeakShare { get; init; } = 0.6;

        /// <summary>The share of strong places with a longer note surviving where a crotchet
        /// is not offered (NO_STRONG_CROTCHET).</summary>
        public double StrongCrotchetWithheldShare { get; init; }

        /// <summary>A short dissonant upper neighbour has no licence, struck or under a held
        /// note (UPPER_NEIGHBOUR, UPPER_NEIGHBOUR_HELD).</summary>
        public bool UpperNeighbourRefused { get; init; } = true;
        public bool UpperNeighbourUnderHeldNoteRefused { get; init; } = true;

        /// <summary>The price on the lower neighbour's return (LOWER_NEIGHBOUR); under a held
        /// note the lower neighbour is licensed over a fourth only (LOWER_NEIGHBOUR_HELD=fourth),
        /// and the holder pays this price for making a written one dissonant (HELD_LOWER).</summary>
        public double LowerNeighbourPrice { get; init; } = 2500;
        public bool LowerNeighbourUnderHeldNoteOverFourthOnly { get; init; } = true;
        public double HeldOverLowerNeighbourPrice { get; init; } = 5000;

        /// <summary>A short dissonant note followed by a rest in its own voice is refused
        /// (REST_DISSONANCE).</summary>
        public bool DissonanceBeforeRestRefused { get; init; } = true;

        /// <summary>Ruling C174 (2026-12-06): two voices do not step at one moment, one up
        /// and one down, onto the pitch name a third voice is holding (CLOSING_ON_HELD).
        /// Palestrina: 33 such moments in his 499 four-voice movements, one of them with
        /// the three tones inside one third. First amendment: the same where the third
        /// voice strikes its note again instead of holding it (Palestrina: 2).</summary>
        public bool ClosingOnAHeldToneRefused { get; init; } = true;

        /// <summary>Ruling C175 (2026-12-06): the bar before a voice's rest of whole bars is
        /// one note held to the bar's end (LAST_NOTE_WHOLE). Palestrina: a voice's last
        /// note before a rest of a minim or longer is a semibreve or longer in 96.8% of
        /// 13,664 cases.</summary>
        public bool LastNoteBeforeARestHeldTheWholeBar { get; init; } = true;

        /// <summary>Ruling C205 second amendment (2026-12-30): of the entering voices whose first note is a
        /// minim struck with a bar, after a rest of a semibreve or more, the share that begin a minim
        /// earlier, the note a semibreve held over the bar line; and the same for those whose minim is struck
        /// at a bar's middle, the note then a semibreve begun with the bar. Only where the longer note
        /// agrees with the other voices. 0 = none. Palestrina's entering voices begin with a semibreve
        /// or longer in 49.5 of 100 entries, the program's in 13 before these values. 1 and 0.4 AS
        /// SHIPPED since ruling C222 (2026-12-31); Lassus and Gesualdo 0.</summary>
        public double EntryOnAMinimAtBarStartBeginsAMinimEarlierShare { get; init; } = 1;
        public double EntryOnAMinimAtBarMiddleBeginsAMinimEarlierShare { get; init; } = 0.4;

        /// <summary>Ruling C205 second amendment: of the voices whose last note before a rest of three
        /// minims or more is a minim or shorter and ends with its bar, the share that hold it one bar
        /// longer. Only where the held note agrees with the other voices. 0 = none. Palestrina's
        /// last note before a rest is longer than a semibreve in 22.5 of 100 endings and a minim or
        /// shorter in 2.6; the program's in 0 and 27.7 before this value. 1 AS SHIPPED since ruling
        /// C222 (2026-12-31); Lassus and Gesualdo 0.</summary>
        public double ShortLastNoteBeforeARestHeldABarLongerShare { get; init; } = 1;

        /// <summary>Ruling C176 (2026-12-06, an experiment): the price on a note that leaves
        /// three or more voices short of a complete major or minor triad (INCOMPLETE_TRIAD);
        /// half of it on a third or fourth voice that only doubles. 0 = no price.
        /// Palestrina's four-voice movements sound a complete triad 50% of the time; at
        /// 0 the pieces did 32%, at 800 (as shipped) 46%, and a higher price adds nothing.</summary>
        public double IncompleteTriadPrice { get; init; } = 800;

        /// <summary>Ruling C199 (2026-12-23): how strongly a voice generated after the others
        /// works to complete the triad (COMPLETE_TRIAD_STRENGTH): the price of one crotchet in
        /// which three or more voices would sound without a complete triad, counted ahead
        /// from the note to the end of the piece. 0 = the voice does not look ahead, as
        /// Palestrina shipped until ruling C203's first amendment: with the soggetti planned
        /// over so much of the piece the complete triads fell from 48% of the time to 42%;
        /// 1000 brings back 45 (Palestrina 60).</summary>
        public double CompleteTriadStrength { get; init; } = 1000;

        /// <summary>Ruling C200 (2026-12-23): the price on a note for each other voice it is
        /// crossed with, that is, stands above though its own place is below, or below though
        /// its own place is above (VOICE_CROSSING). Where the voices look ahead for complete
        /// triads (<see cref="CompleteTriadStrength"/>) it is counted there too, for each
        /// crotchet. 0 = crossing costs nothing, as Palestrina ships.</summary>
        public double VoiceCrossingPrice { get; init; }

        /// <summary>Ruling C200: the price on a note that completes a minor triad (MINOR_TRIAD),
        /// counted in the look ahead too. 0 = none, as Palestrina ships.</summary>
        public double MinorTriadPrice { get; init; }

        /// <summary>Ruling C200: the price on how the root moves from the sonority sounding just
        /// before a note to the one the note makes (ROOT_MOVES); a root that stays costs nothing. All 0 = the root's move is
        /// not weighed, as Palestrina ships.</summary>
        public (double FallsAFifth, double RisesAFifth, double FallsAThird, double RisesAThird,
            double FallsAStep, double RisesAStep, double MovesATritone) RootMovePrices { get; init; }

        /// <summary>Ruling C178 (2026-12-07, an experiment, off as shipped): the price of one
        /// bit on the note a voice ends on before a rest of whole bars (LAST_NOTE_PRICE);
        /// 0 = no price. The bits are fitted to Palestrina's four-voice movements of the
        /// mode (<see cref="LastNoteBeforeRestFit"/>): by the note's degree over the final,
        /// by the move that reaches it, for a sixth over the lowest note, and a preference
        /// for a close made with another voice.</summary>
        public double LastNoteBeforeARestPricePerBit { get; init; }

        /// <summary>Ruling C179 (2026-12-07, an experiment, off as shipped; his "Yes, implement
        /// that"): the share of the voices' line endings (a voice's last bar before a rest of
        /// whole bars) at which a close is PLANNED: a second voice is given the opposite
        /// step onto the same pitch name, and the search is handed both voices' tones before
        /// it generates either. 0 = none planned. Palestrina: the ending
        /// voice is one of a close's two stepping voices in 40.4% of his 7,494 line endings
        /// (the pieces: 14.0%, and 22.0% with the price of ruling C178).</summary>
        public double ClosePlannedAtALineEndingShare { get; init; }

        /// <summary>Ruling C179: the share of the closes planned at a line ending in which the
        /// rising voice is suspended: its arrival tone prepared two bars before, held over
        /// the falling voice's note, resolved down a step, then the arrival.
        /// Palestrina: 58.3% of his closes at a line's ending.</summary>
        public double ClosePlannedAtALineEndingSuspendedShare { get; init; } = 0.583;

        /// <summary>Ruling C180 second amendment (2026-12-08, his finding "there's no sense
        /// of cadential structure little or no phrase structure. They just go on and on and
        /// on"), an experiment: 0 as shipped. The share of the full cadences inside a piece
        /// at which the voice whose entry begins the next point of imitation rests through
        /// the last bar before its entry (or the last two), so that it enters on a fresh
        /// phrase on the cadence's arrival or in the bar after it
        /// (<see cref="Zylafaun.Services.Generators.Counterpoint.Cadences.EntryAfterCadencePlanner"/>).
        /// Palestrina: a voice begins a phrase in the two semibreves from the arrival on at
        /// 59.2% of his full cadences; the program as shipped at 2.5%.</summary>
        public double LeadingEntryRestsThroughTheCadenceShare { get; init; }

        /// <summary>Ruling C180 fifth amendment (2026-12-08), an experiment: 0 as shipped;
        /// read only while <see cref="LeadingEntryRestsThroughTheCadenceShare"/> is above 0.
        /// The share of those leading entries that begin at the middle of a bar: where the
        /// entry's first tone stands on the second minim of the arrival's bar, the voice is
        /// silent at the arrival (a minim of rest, then the tone); where the entry begins the
        /// bar after the arrival with a tone a whole bar long, the voice sings the arrival's
        /// bar as one note, rests a minim and enters, the tone a minim long. Palestrina, at
        /// his full cadences inside a movement: a voice begins a phrase on the arrival at 5
        /// in 100, half a semibreve after it at 36, a semibreve and a half after it at 43;
        /// the program on the arrival at 47, a semibreve after it at 11.</summary>
        public double LeadingEntryBeginsAtBarMiddleShare { get; init; }

        /// <summary>Ruling C180 sixth amendment (2026-12-08), an experiment: 0 as shipped.
        /// The share of the full cadences inside a piece at which the voice that begins the
        /// next point of imitation states its soggetto one bar earlier: its first tone on
        /// the second minim of the bar BEFORE the arrival, its next tone on the arrival, so
        /// that the new soggetto is heard over the cadence. Only a voice that is neither of
        /// the cadence's two voices, and only where those two tones are consonant with the
        /// cadence's own; elsewhere the entry is laid as before. The voice rests before it
        /// (as under <see cref="LeadingEntryRestsThroughTheCadenceShare"/>, here at every
        /// such entry). Palestrina: a voice begins a phrase in the two semibreves before
        /// the arrival at 33.9% of his full cadences inside a movement, the program at
        /// 2%.</summary>
        public double LeadingEntryBeginsBeforeTheArrivalShare { get; init; }

        /// <summary>Ruling C180 seventh amendment (2026-12-10): 0.3 as shipped since ruling C203,
        /// first amendment (the user's own value), 0 for Lassus.
        /// The share of the voices to which a full cadence inside a piece gives the
        /// arrival's tone that hold it the whole bar, take a minim of rest at the start of
        /// the next bar and begin again at its middle
        /// (<see cref="Zylafaun.Services.Generators.Counterpoint.Cadences.EntryAfterCadencePlanner"/>):
        /// where no plan holds that bar the search generates the next note there; where the
        /// voice's own entry of the next point begins that bar with a tone a whole bar long,
        /// the tone is struck at the bar's middle, a minim long. A voice that rests in that
        /// bar or the two after it is left as it is. Palestrina, at 100 of his full cadences
        /// inside a movement: a voice begins a phrase a semibreve and a half after the
        /// arrival at 43 (the program at 5; with this value at 0.3 and
        /// <see cref="SeamRestEndsAtBarMiddleShare"/> at 0.6, at 40); two or more voices end
        /// their phrase on the arrival's note at 40 (the program at 14; at 0.3, 35).</summary>
        public double CadenceVoiceRestsAMinimAfterTheArrivalShare { get; init; } = 0.3;

        /// <summary>Ruling C181 (2026-12-11), an experiment: 0 as shipped. His finding of
        /// 2026-12-10 ("Mixolydian seed 2", measure 18: an F sharp out of a rest, "without any
        /// preparation"). The share of the cadences whose rising voice sings a sharpened note
        /// before the arrival with no suspension at which the bar of that note is planned as
        /// two minims: the note before it, then the sharpened note
        /// (<see cref="Zylafaun.Services.Generators.Counterpoint.Cadences.SharpenedNoteApproachPlanner"/>).
        /// The note before it is the note a semitone above or the whole tone below; where the
        /// search can write neither there, it writes a note of its own choosing, the cadence
        /// still planned. Palestrina, before 100 of his sharpened notes: the note a semitone
        /// above at 75, the whole tone below at 21, a leap at 2.5, a rest at 0.6; the program
        /// at 75, 4, 19 and 2.</summary>
        public double SharpenedNoteApproachedByStepShare { get; init; }

        /// <summary>Ruling C181: read only while <see cref="SharpenedNoteApproachedByStepShare"/>
        /// is above 0. The share of those planned approaches at which the whole tone below is
        /// tried first (the note a semitone above otherwise). 1 as fitted: the cadences with a
        /// suspension all come to the sharpened note from the note above, and with every
        /// other one trying the whole tone below first the program's shares stand at 81 from
        /// above and 16 from below (at 0.5: 85 and 8).</summary>
        public double SharpenedNoteFromTheToneBelowShare { get; init; } = 1.0;

        /// <summary>Ruling C181 first amendment (2026-12-11, night), an experiment: 0 as
        /// shipped; read only while <see cref="SharpenedNoteApproachedByStepShare"/> is above
        /// 0. The share of those planned approaches at which the sharpened note is one note
        /// the whole bar long, struck at the bar's start, the note before it the voice's last
        /// note of the bar before; the cadence's other planned tones of that bar are held the
        /// whole bar with it. Where a plan holds the bar before, the bar is two minims as
        /// under C181. Palestrina, in 100 of the figures his voices sing from a sharpened
        /// note: a rising sharpened note with no suspension is a semibreve from the bar's
        /// start, come to by step, at 4.8, and a minim at the bar's middle whose note before
        /// is struck in that bar, at 14.4; the program at 0 and 29.</summary>
        public double SharpenedNoteFillsTheBarShare { get; init; }

        /// <summary>Ruling C181, an experiment: 0 as shipped. The share of the generated notes
        /// that are refused where they are the natural form of a sharpened note another voice
        /// strikes while they sound or within a semibreve after they end (an F before an F
        /// sharp). A planned tone is not refused so. Palestrina: the natural form sounds in
        /// another voice within the semibreve before 5.8% of his sharpened notes, the
        /// program's 17.9%.</summary>
        public double NaturalFormBeforeASharpenedNoteWithheldShare { get; init; }

        /// <summary>Ruling C182 (2026-12-12, his "yes, build it on a switch"), an experiment:
        /// 0 as shipped. The share of the section ends inside the piece that are a FULL STOP:
        /// the section's cadence is carried out as a full cadence, every voice comes to the
        /// arrival's sonority as one note two bars long (a breve) and all end together, every
        /// voice rests one bar, and the next section begins with its own entries (a voice
        /// that enters later is silent until it does). Only at a section of five bars or more
        /// followed by one of six or more, whose cadence stands on the mode's final, its
        /// fifth or its fourth, and never at two section ends in a row. Palestrina (1,319
        /// movements): every voice holds one sonority a breve or longer and all end together
        /// inside a movement 394 times, 0.33 in 100 semibreves (in a Kyrie 0.98: Kyrie,
        /// Christe, Kyrie); the program once in 94 pieces. His files write no rest after it;
        /// the rest is his word ("If there's not a rest between these, there should be").</summary>
        public double FullStopAtSectionEndShare { get; init; }

        /// <summary>Ruling C204 first amendment (2026-12-24), Gesualdo's; 0 for Palestrina and
        /// Lassus. Read only where <see cref="FullStopAtSectionEndShare"/> is above 0. The
        /// share of the full stops, of those that admit it, given the CHROMATIC TURN: the two
        /// measures of the held triad are sung as two triads, the arrival's for one measure
        /// and the major triad a major third below it for the other (A major, then F major);
        /// the voice on the major third falls a chromatic semitone, the voice on the fifth
        /// rises a semitone, the lowest voice falls to the second triad's root. A full stop
        /// admits it where the chant's note is the arrival tone, a voice is planned on the
        /// major third, and the arrival stands on G, D, A, E or B
        /// (<c>ChromaticTurnPlanner</c>). His madrigals: 3.1 in 100 successions of triads
        /// join two a third apart with one note in common; Lassus 0.1, Palestrina 0.</summary>
        public double ChromaticTurnAtFullStopShare { get; init; }

        /// <summary>Ruling C204 sixteenth amendment (2026-12-27), Gesualdo's; a breve for Palestrina and Lassus. Read only
        /// where <see cref="FullStopAtSectionEndShare"/> is above 0. How long every voice holds the chord of a
        /// full stop: a weight for each length (<c>FullStopLengths</c>). A chord that changes while it is held (the
        /// chromatic turn) lasts a semibreve at the least. Gesualdo's Books V and VI, before a silence
        /// of every voice: a minim in 76 of 100, a semibreve in 10, a breve never; the semibreve is his
        /// word.</summary>
        public IReadOnlyDictionary<string, double> FullStopLengthWeights { get; init; } = FullStopLengths.ChordAsComposed;

        /// <summary>Ruling C204 sixteenth amendment. How long every voice rests after that chord: a weight for each length.
        /// Gesualdo's Books V and VI: a minim in 56 of 100, a crotchet in 40.</summary>
        public IReadOnlyDictionary<string, double> RestAfterFullStopWeights { get; init; } = FullStopLengths.RestAsComposed;

        /// <summary>Ruling C204 sixteenth amendment. The tempo a finished piece is given, in crotchets a minute; 132 as
        /// shipped (ruling C44), 90 for Gesualdo, his word. A piece written into an open score keeps that score's
        /// tempo.</summary>
        public int Tempo { get; init; } = PieceAssembler.Tempo;

        /// <summary>Ruling C204 fifteenth amendment (2026-12-27), Gesualdo's; the piece as composed ("Slow" alone) for
        /// Palestrina and Lassus. How the piece's time is divided among slow music (as composed), music in
        /// crotchets (at half the note values, the passing notes joined), and music with quavers (at half the
        /// note values, quick notes written into it): three weights, read against one another
        /// (<c>SectionPaces</c>). Only a section with quavers has quavers written, at the five shares of the
        /// quavers. His Books V and VI, bar by bar: 35, 29 and 36.</summary>
        public IReadOnlyDictionary<string, double> SectionPaceWeights { get; init; } = SectionPaces.AsComposed;

        /// <summary>Ruling C204 fifteenth amendment. Of the places where one section ends and the next begins,
        /// the share at which the pace changes.</summary>
        public double PaceChangeShare { get; init; }

        /// <summary>Ruling C204 fifteenth amendment. The share of the pieces whose first section is slow. His Books
        /// V and VI: 0.61.</summary>
        public double PieceBeginsSlowShare { get; init; }

        /// <summary>Ruling C204 fifteenth amendment. The last measures of the piece, all of them slow.</summary>
        public int SlowMeasuresAtTheEnd { get; init; }

        /// <summary>Ruling C204 thirty-seventh amendment (2027-01-01), his "the cadences [come fast and furious]. The
        /// phrases seem too short". A section in crotchets or with quavers is sung at half the note values: planned at
        /// the lengths of every section, it sounds half as long, its cadence with it. This many times those lengths are
        /// planned for such sections. 1 as shipped in every style: no section is told from another. 2: they sound as long as the
        /// slow ones. Read only where "Section pace weights" asks for such sections, and not around a given melody.</summary>
        public double QuickSectionLengthFactor { get; init; } = 1;

        /// <summary>Ruling C204 second amendment. In a quick section, where a voice goes from
        /// a minim or a longer note to its next note, the share of the places at which the
        /// first note's last quaver is sung as a note of its own (a minim becomes a dotted
        /// crotchet and a quaver): the scale's note between a third, the note beside a note
        /// sung again, or, before a step, the second note a quaver early. His groups of
        /// quick notes are one note in 26 of 100.</summary>
        public double OneQuaverShare { get; init; }

        /// <summary>Ruling C204 second amendment. In a quick section, the share of the places
        /// at which a voice sings two quavers before its next note: a crotchet as two
        /// quavers, the second leading to the next note; or the last crotchet of a longer
        /// note as two quavers that lead to it by step. His groups are two notes in 38 of
        /// 100.</summary>
        public double TwoQuaversShare { get; init; }

        /// <summary>Ruling C204 second amendment. In a quick section, the share of the places
        /// at which the last minim of a note is sung as four quavers that lead by step to
        /// the next note. His groups are four notes in 16 of 100. It has no effect
        /// where runs are written (fourth amendment): four quavers are then a run.</summary>
        public double FourQuaversShare { get; init; }

        /// <summary>Ruling C204 second amendment. In a quick section, the share of the
        /// crotchet places at which every voice that strikes a crotchet there, and takes no
        /// other quavers, sings it as two quavers on its own pitch; the draw is made for the
        /// place, so the voices are divided together. His groups of two or more quick notes
        /// are one note repeated in 23 of 100.</summary>
        public double RepeatedQuaverShare { get; init; }

        /// <summary>Ruling C204 second amendment. Of the groups of quavers that hold a quaver
        /// dissonant with a note another voice holds, the share written; the groups that
        /// agree with every sounding voice are all written. His quick notes off the beat are
        /// dissonant with a sounding voice in 35 of 100.</summary>
        public double DissonantQuaverShare { get; init; }

        /// <summary>Ruling C204 third amendment. In a section with quavers sung at half the note
        /// values, the part of "One quaver share", "Two quavers share" and "Four quavers
        /// share" at which their groups are written; they sound there as SEMIQUAVERS. No
        /// crotchet is divided on its own pitch there. His madrigals: 4 in 100 notes are
        /// shorter than a quaver.</summary>
        public double SemiquaverShare { get; init; }

        /// <summary>Ruling C204 fourth amendment (2026-12-25), Gesualdo's; 0 for Palestrina and
        /// Lassus. The RUNS (three or more notes shorter than a crotchet in one voice, no rest
        /// between them) in 100 crotchets of the piece as it sounds, all voices together, those
        /// the piece was composed with counted. They are written into the quick sections and the
        /// halved ones (<c>QuaverRunWriting</c>), in the shapes of <see cref="QuaverRunShapeWeights"/>;
        /// a run takes the place of the composed notes it covers. Above 0, the smaller groups of
        /// quavers join into no run of their own. His madrigals: 8.6 (five voices).</summary>
        public double QuaverRunsPerHundredCrotchets { get; init; }

        /// <summary>Ruling C204 fourth amendment. Of the runs, the share whose shape another voice
        /// sings too, begun within eight crotchets. His madrigals: 0.51.</summary>
        public double AnsweredRunShare { get; init; }

        /// <summary>Ruling C204 fourth amendment. Of the answers to a run, how often a place is
        /// first looked for that is struck together with the statement before it, a third apart
        /// where that can be. At 0.6 a quarter are; his madrigals: 0.30.</summary>
        public double RunAnswersTogetherShare { get; init; }

        /// <summary>Ruling C204 fourth amendment. How many answers a run is to have: the weights of
        /// one, two, three, four, five and six.</summary>
        public double[] RunAnswerCountWeights { get; init; } = new double[6];

        /// <summary>Ruling C204 fourth amendment. How long after a statement the next one begins:
        /// the weights of one crotchet, two, and so on to eight.</summary>
        public double[] RunAnswerDelayWeights { get; init; } = new double[8];

        /// <summary>Ruling C204 sixth amendment (2026-12-25). How a place for a run is weighed where the run
        /// makes four notes back and forth between two pitches (G, A, G, A) together with the
        /// longer notes straight before it or after it, against a place where it does not: 1 alike,
        /// 0 refused. The figure inside a run is set by the weights of the shapes that hold it.</summary>
        public double BackAndForthBesideRunWeight { get; init; }

        /// <summary>Ruling C204 fourth amendment. The shapes the runs are drawn from, each with its
        /// weight; a shape at 0 is not sung.</summary>
        public IReadOnlyDictionary<string, double> QuaverRunShapeWeights { get; init; } = QuaverRunShapes.NoneCounted;

        /// <summary>Ruling C204 twentieth amendment (2026-12-29), Gesualdo's; 0 for Palestrina and Lassus. The POINTS OF IMITATION ON A
        /// QUICK FIGURE in 100 crotchets of the piece as it sounds (<c>QuickFigureWriting</c>): in a section with quavers a passage is composed
        /// anew, in which the voices sing one figure with quick notes one after another. 0: none.</summary>
        public double QuickFigurePointsPerHundredCrotchets { get; init; }

        /// <summary>Ruling C204 twentieth amendment. How many times a point's figure is sung: the weights of two times, three, and so on to eight.</summary>
        public double[] QuickFigureStatementCountWeights { get; init; } = new double[7];

        /// <summary>Ruling C204 twentieth amendment. How long after one statement the next begins: the weights of one crotchet to eight.</summary>
        public double[] QuickFigureDelayWeights { get; init; } = new double[8];

        /// <summary>Ruling C204 twentieth amendment. Of the statements, the share that a second voice sings along with, a third, a sixth or a tenth away.</summary>
        public double QuickFigureTogetherShare { get; init; }

        /// <summary>Ruling C204 twentieth amendment. Of the statements, the share before which the voice rests for a crotchet or two.</summary>
        public double QuickFigureAfterRestShare { get; init; }

        /// <summary>Ruling C204 twentieth amendment. Of the points after the piece's first, the share that take the figure of the point written before.</summary>
        public double QuickFigureReturnShare { get; init; }

        /// <summary>Ruling C204 twentieth amendment. The kinds of rhythm the figures have, each with its weight (<c>QuickFigures.Rhythms</c>).</summary>
        public IReadOnlyDictionary<string, double> QuickFigureRhythmWeights { get; init; } = QuickFigures.Table(QuickFigures.Rhythms, 0, 0, 0, 0);

        /// <summary>Ruling C204 twentieth amendment. How many notes a figure has: a factor for four notes, five, and so on to nine, on the number
        /// of his figures of that length. All alike: drawn as often as he has them.</summary>
        public double[] QuickFigureNoteCountWeights { get; init; } = new double[6];

        /// <summary>Ruling C204 twentieth amendment. The kinds of melody the figures have, each with its weight (<c>QuickFigures.Melodies</c>).</summary>
        public IReadOnlyDictionary<string, double> QuickFigureMelodyWeights { get; init; } = QuickFigures.Table(QuickFigures.Melodies, 0, 0, 0, 0, 0, 0);

        /// <summary>Ruling C204 twentieth amendment. The distance in pitch between a statement and the one before it, each kind with its weight
        /// (<c>QuickFigures.Intervals</c>).</summary>
        public IReadOnlyDictionary<string, double> QuickFigureEntryIntervalWeights { get; init; } = QuickFigures.Table(QuickFigures.Intervals, 0, 0, 0, 0);

        /// <summary>Ruling C204 twenty-second amendment (2026-12-30). How many of the user's own figures are written as ornaments, each in one voice, in 100
        /// crotchets of the piece as it sounds (<c>QuaverRunWriting.WriteOrnaments</c>). None while every weight in <see cref="EnteredOrnamentWeights"/> is 0. 0 but in Gesualdo's style (twenty-fifth amendment, his word).</summary>
        public double EnteredOrnamentsPerHundredCrotchets { get; init; }

        /// <summary>Ruling C204 twenty-second amendment. How many points of imitation take one of the user's own figures, in 100 crotchets of the piece as
        /// it sounds (<c>QuickFigureWriting</c>). None while every weight in <see cref="EnteredVoiceToVoiceWeights"/> is 0. 0 but in Gesualdo's style.</summary>
        public double EnteredVoiceToVoicePassagesPerHundredCrotchets { get; init; }

        /// <summary>Ruling C204 twenty-second amendment. The weight of each of the user's own figures as an ornament in one voice, by its name. The program
        /// ships none: a figure that is not named stands at 0. The Style Library holds a row for every figure of the list.</summary>
        public IReadOnlyDictionary<string, double> EnteredOrnamentWeights { get; init; } = new Dictionary<string, double>(StringComparer.Ordinal);

        /// <summary>Ruling C204 twenty-second amendment. The weight of each of the user's own figures taken up from voice to voice, by its name.</summary>
        public IReadOnlyDictionary<string, double> EnteredVoiceToVoiceWeights { get; init; } = new Dictionary<string, double>(StringComparer.Ordinal);

        /// <summary>Ruling C204 ninth amendment (2026-12-25), Gesualdo's; 0 for Palestrina and Lassus. The
        /// chromatic successions in 100 crotchets of the piece as it sounds: two major or minor triads one
        /// after the other whose tones no one diatonic scale holds (C major, E major; D minor, D major).
        /// Those the piece was composed with count. The others are made in the finished piece by raising
        /// or lowering one tone of a triad, or two (<c>ChromaticTriadWriting</c>). His Books V and VI:
        /// 7.0.</summary>
        public double ChromaticSuccessionsPerHundredCrotchets { get; init; }

        /// <summary>Ruling C204 ninth amendment. The kinds of chromatic succession, each with its weight; a
        /// kind at 0 is not made.</summary>
        public IReadOnlyDictionary<string, double> ChromaticSuccessionWeights { get; init; } = ChromaticSuccessions.NoneCounted;

        /// <summary>Ruling C204 fifteenth amendment (2026-12-27). The triads outside the signature that the chromatic
        /// writing makes, named as where nothing is in the signature, each with how many 100 crotchets are to
        /// hold at seven chromatic successions; a triad at 0 is not made.</summary>
        public IReadOnlyDictionary<string, double> AlteredTriadWeights { get; init; } = AlteredTriads.NoneCounted;

        /// <summary>Ruling C204 fifteenth amendment. How long the first triad of a chromatic succession lasts, and the
        /// second: a weight for each length; a length at 0 is not made.</summary>
        public IReadOnlyDictionary<string, double> FirstTriadLengthWeights { get; init; } = AlteredTriads.LengthsAlike;
        public IReadOnlyDictionary<string, double> SecondTriadLengthWeights { get; init; } = AlteredTriads.LengthsAlike;

        /// <summary>Ruling C204 fifteenth amendment. How readily a triad is altered in slow, moderate and quick music:
        /// a weight for each; at 0 none is altered there.</summary>
        public IReadOnlyDictionary<string, double> ChromaticWritingByPaceWeights { get; init; } = AlteredTriads.PacesAlike;

        /// <summary>Ruling C204 eighteenth amendment (2026-12-28). The share of the cadences at which triads may be altered in
        /// the second measure before the cadence's chord, in the measure before it, at the chord and in the measure
        /// after it. 1: at every cadence, as elsewhere; 0: at none.</summary>
        public IReadOnlyDictionary<string, double> ChromaticWritingNearCadenceShares { get; init; } = AlteredTriads.NearCadencesAsElsewhere;

        /// <summary>Ruling C204 seventeenth amendment (2026-12-27). How often, in 100 crotchets, two voices slide a semitone
        /// together into a triad outside the mode, one of them staying in the mode. 0: they are neither sought nor avoided.
        /// Gesualdo's Books V and VI: 0.8 into the triads named in <see cref="HalfStepSlideWeights"/>.</summary>
        public double HalfStepSlidesPerHundredCrotchets { get; init; }

        /// <summary>Ruling C204 seventeenth amendment. The triads those voices slide into, each with its weight.</summary>
        public IReadOnlyDictionary<string, double> HalfStepSlideWeights { get; init; } = AlteredTriads.NoSlides;

        /// <summary>Ruling C204 twenty-eighth amendment (2026-12-31, his "yes, let voices leap into dissonances as often as Gesualdo
        /// does"). The struck dissonances that a voice reaches by a leap, in 100 notes of the finished piece; 0 but in Gesualdo's style. Those the piece was
        /// composed with count, the others are written into it last of all (<c>LeaptDissonanceWriting</c>). His Books V and VI: 0.77.</summary>
        public double LeapsIntoDissonancePerHundredNotes { get; init; }

        /// <summary>Ruling C204 twenty-eighth amendment. The same for a dissonance struck after a rest. His Books V and VI: 0.34.</summary>
        public double DissonancesAfterARestPerHundredNotes { get; init; }

        /// <summary>Ruling C204 twenty-eighth amendment. The leaps into a dissonance, each with its weight.</summary>
        public IReadOnlyDictionary<string, double> LeapIntoDissonanceWeights { get; init; } = LeaptDissonances.None(LeaptDissonances.Leaps);

        /// <summary>Ruling C204 twenty-eighth amendment. How such a dissonance is left, after a leap and after a rest alike.</summary>
        public IReadOnlyDictionary<string, double> LeaptDissonanceWayOutWeights { get; init; } = LeaptDissonances.None(LeaptDissonances.WaysOut);

        /// <summary>Ruling C204 twenty-eighth amendment. How long it lasts.</summary>
        public IReadOnlyDictionary<string, double> LeaptDissonanceLengthWeights { get; init; } = LeaptDissonances.None(LeaptDissonances.Lengths);

        /// <summary>Ruling C204 twenty-eighth amendment. The chord it is struck in.</summary>
        public IReadOnlyDictionary<string, double> LeaptDissonanceChordWeights { get; init; } = LeaptDissonances.None(LeaptDissonances.Chords);

        /// <summary>Ruling C177 second amendment (2026-12-09), an experiment: 0 as shipped;
        /// read only while <see cref="EntryRestsOfWholeBars"/> is yes and
        /// <see cref="VoicesRestUntilTheirEntry"/> is no. The share of a voice's rests
        /// before its entry in a point of imitation, among those drawn an odd count of
        /// minims, that keep that length: the rest begins on a bar's start and ends at the
        /// middle of the entry's bar, where the soggetto's first tone, a whole bar long in
        /// the plan, is struck a minim long (a voice with no statement enters freely
        /// there). The bar before the rest is the voice's last note, held whole (C175).
        /// The others take one minim more, as C177 built it. Palestrina's rests inside a
        /// voice (13,653 in his four-voice movements) begin on the bar's start at 98.6% and
        /// end at its middle at 78.1%; the program's ended there at 9.1%.
        /// <para>Ruling C180 ninth amendment (2026-12-29, his "ship the two values now"): 1 as
        /// shipped for Palestrina, the value his own Style Library had held since
        /// 2026-12-10. Measured on 96 pieces: rests inside a voice that end at the middle of
        /// a bar 78 of 100 with it, 69 without (Palestrina 79). Lassus and Gesualdo keep 0,
        /// the value they were fitted with.</para></summary>
        public double EntryRestEndsAtBarMiddleShare { get; init; } = 1;

        /// <summary>Ruling C180 fourth amendment (2026-12-08, his "yes, build it on a
        /// switch"), an experiment: off as shipped. Off = a section's cadence stands on the
        /// melody's own note at the section's end (the mode's final, fifth or third). On =
        /// the sections end where they did, and each cadence inside the piece stands on a
        /// tone drawn among those whose chord holds the melody's note there (the note, the
        /// tone a third below it, the tone a fifth below it), so that the degrees of the
        /// piece's cadences come as near as the melody allows to Palestrina's shares for
        /// the piece's mode (<see cref="CadenceDegreeDraw"/>). The piece's last cadence
        /// stays on the melody's last note.</summary>
        /// <remarks>ON AS SHIPPED since ruling C222 (2026-12-31); off before.</remarks>
        public bool CadenceDegreeDrawnByMode { get; init; } = true;

        /// <summary>The mode these values are fitted for, by its name among the
        /// <see cref="FittedModes"/>; empty on the common values. Not a value of the style
        /// library: it names the table, it is not read as a setting.</summary>
        internal string FittedMode { get; init; } = "";

        /// <summary>The style whose table these values stand in (C155 tenth amendment):
        /// Palestrina (his styles for five and six voices among them), Lassus or Gesualdo. Not a value of the style library, as
        /// <see cref="FittedMode"/> is none.</summary>
        internal string FittedStyle { get; init; } = Styles.StyleLibrary.Palestrina;

        // ── The rules between two voices ─────────────────────────────────────────────

        /// <summary>Only a voice's first note in a section's first bar is the section's
        /// opening for the pair rule (OPENING=note).</summary>
        public bool OpeningIsFirstNoteOnly { get; init; } = true;

        /// <summary>A voice's previous note is judged against what its partner sounded when
        /// that note ended (PREVREF=end).</summary>
        public bool PreviousNoteJudgedAtItsEnd { get; init; } = true;

        /// <summary>Rulings C131 and C132 (INFLECTION_CLASH, LOW_PAIR).</summary>
        public bool InflectionClashRefused { get; init; } = true;
        public bool LowPairRefused { get; init; } = true;

        // ── Held notes, suspensions, dissonance over the held lowest note ────────────

        /// <summary>The preference for a pitch that makes a held note a suspension (ruling
        /// C102; SUSPENSION_PREF; 30 in the first technique).</summary>
        public double HeldSuspensionPreference { get; init; } = 600;

        /// <summary>In note-by-note writing a note held over the bar line is seen from the
        /// held side as a coming suspension, not in the bottom voice (NOTE_HELD_SIDE).</summary>
        public bool HeldSideSeesComingSuspension { get; init; } = true;

        /// <summary>The share of notes after a note held over a bar line where, a step down
        /// surviving the rules, only the step down is offered (HELD_DOWN_ONLY); the same
        /// share for the lowest voice alone (HELD_DOWN_ONLY_LOWEST).</summary>
        public double HeldStepDownOnlyShare { get; init; } = 0.9;
        public double HeldStepDownOnlyShareLowest { get; init; }

        /// <summary>The share of bar starts with a surviving pitch that makes a held note a
        /// suspension where only such pitches are offered (SUSPENDER_ONLY); the same share
        /// for a note of exactly a minim (SUSPENDER_ONLY_MINIM); and whether only a note
        /// that makes a held UPPER voice the suspension counts (SUSPENDER_UPPER).</summary>
        public double SuspenderOnlyShare { get; init; } = 1;
        public double SuspenderOnlyMinimShare { get; init; } = 0.5;
        public bool SuspenderCountsHeldUpperVoiceOnly { get; init; } = true;

        /// <summary>The shares of bar starts and of bar middles where a strong note dissonant
        /// over the held lowest note is not offered (OVER_LOW_WITHHELD).</summary>
        public double DissonantOverHeldLowestWithheldAtBarStart { get; init; } = 0.85;
        public double DissonantOverHeldLowestWithheldAtBarMiddle { get; init; } = 0.93;

        /// <summary>The share of bar middles where a note of a minim or longer that is
        /// dissonant with a held note is not offered (MIDDLE_DISSONANT_WITHHELD).</summary>
        public double LongDissonantAtBarMiddleWithheldShare { get; init; } = 0.92;

        /// <summary>The same two from the held note's side: a note that would be the lowest,
        /// held over a bar's start under a dissonance already written (HELD_LOW_WITHHELD),
        /// and a note that would be held through a bar's middle against a dissonant minim
        /// already written (HELD_MIDDLE_WITHHELD).</summary>
        public double HeldLowestUnderDissonanceWithheldShare { get; init; } = 0.85;
        public double HeldThroughBarMiddleUnderDissonanceWithheldShare { get; init; } = 0.9;

        /// <summary>The price for leaving a dissonance struck over the held lowest note, on
        /// the bar's start or middle, other than by the step down, by the dissonance: a
        /// semitone, a whole tone, a fourth, a tritone, a minor seventh, a major seventh
        /// (STRUCK_DOWN).</summary>
        public IReadOnlyList<double> StruckOverHeldLowestNotLeftDownPrices { get; init; }
            = new double[] { 1800, 900, 1800, 3600, 3600, 3600 };

        /// <summary>After such a dissonance, the share of places where only the step down is
        /// offered where it survives (STRUCK_DOWN_ONLY); and from the held note's side, the
        /// share of places where a lowest note held under a written dissonance that does
        /// not leave by the step down is not offered (HELD_NOT_DOWN_WITHHELD).</summary>
        public double StruckOverHeldLowestStepDownOnlyShare { get; init; } = 1;
        public double HeldUnderDissonanceNotLeftDownWithheldShare { get; init; } = 1;

        // ── The three rules of the weak minim (ruling C153 first amendment) ──────────

        /// <summary>The technique's own weights for the three rules of the weak minim in the
        /// style's dissonance grammar, fitted mode by mode in the test program
        /// (RULE_WEIGHTS). They take the place of the agent's weights for these three rows
        /// while the technique writes (the first technique's values were fitted on its own
        /// pieces and are not these).</summary>
        public double ConsonantFourthWeight { get; init; }
        public double PassingCrotchetOnWeakMinimWeight { get; init; }
        public double AscendingPassingMinimWeight { get; init; }

        // ── Palestrina's bar rhythms (ruling C130, first stage) ──────────────────────

        /// <summary>
        /// The rhythm of a bar that is not written note by note (a bar with a planned note:
        /// a soggetto's entry, a close), at the rates of Palestrina's bars (the census's
        /// counts, in hundreds of bars), apart for a bar that begins with a note held in
        /// from the bar before and a bar that does not. A section's last bar keeps the
        /// close's own choices; the bar before it takes no four-crotchet bar.
        /// </summary>
        public static IReadOnlyList<(GivenNoteRhythm Shape, int Weight)> BarRhythms(
            bool heldIn, bool sectionLast, bool sectionBeforeLast)
            => sectionLast ? (heldIn ? LastBarHeld : LastBarNotHeld)
                : heldIn ? BarsHeld
                : sectionBeforeLast ? BeforeLastNotHeld : BarsNotHeld;

        private static readonly (GivenNoteRhythm Shape, int Weight)[] BarsNotHeld =
        {
            (GivenNoteRhythm.SingleNote, 1257), (GivenNoteRhythm.TwoNotes, 795), (GivenNoteRhythm.SingleNoteTied, 416),
            (GivenNoteRhythm.TwoNotesTied, 312), (GivenNoteRhythm.DottedMinimCrotchet, 258), (GivenNoteRhythm.RestThenNote, 175),
            (GivenNoteRhythm.SuspensionAttack, 131), (GivenNoteRhythm.FourNotes, 94), (GivenNoteRhythm.TwoCrotchetsMinimTied, 63),
            (GivenNoteRhythm.MinimTwoCrotchets, 52), (GivenNoteRhythm.TwoCrotchetsMinim, 38),
        };
        private static readonly (GivenNoteRhythm Shape, int Weight)[] BarsHeld =
        {
            (GivenNoteRhythm.RestThenNote, 433), (GivenNoteRhythm.HeldCrotchetMinim, 66), (GivenNoteRhythm.HeldThenTwoCrotchets, 63),
            (GivenNoteRhythm.HeldCrotchetMinimTied, 63), (GivenNoteRhythm.SuspensionAttack, 54), (GivenNoteRhythm.HeldThenThreeCrotchets, 42),
        };
        private static readonly (GivenNoteRhythm Shape, int Weight)[] LastBarNotHeld =
        {
            (GivenNoteRhythm.SingleNote, 70), (GivenNoteRhythm.TwoNotes, 19), (GivenNoteRhythm.RestThenNote, 11),
        };
        private static readonly (GivenNoteRhythm Shape, int Weight)[] LastBarHeld =
        {
            (GivenNoteRhythm.RestThenNote, 87), (GivenNoteRhythm.HeldCrotchetMinim, 13),
        };
        private static readonly (GivenNoteRhythm Shape, int Weight)[] BeforeLastNotHeld =
            Array.FindAll(BarsNotHeld, x => x.Shape != GivenNoteRhythm.FourNotes);

        /// <summary>The bar rhythms of the style <paramref name="style"/> (C155 tenth
        /// amendment): Lassus's own table, or Palestrina's.</summary>
        internal static Func<bool, bool, bool, IReadOnlyList<(GivenNoteRhythm Shape, int Weight)>> BarRhythmsOf(string style)
            => style == Styles.StyleLibrary.Lassus ? LassusBarRhythms
                : style == Styles.StyleLibrary.Gesualdo ? GesualdoBarRhythms
                : PalestrinaValueReads.Of<Func<bool, bool, bool, IReadOnlyList<(GivenNoteRhythm Shape, int Weight)>>>(BarRhythms, "bar rhythms");

        // Lassus's bar rhythms: copies of Palestrina's until Lassus's own are measured.
        private static readonly (GivenNoteRhythm Shape, int Weight)[] LassusBarsNotHeld = BarsNotHeld.ToArray();
        private static readonly (GivenNoteRhythm Shape, int Weight)[] LassusBarsHeld = BarsHeld.ToArray();
        private static readonly (GivenNoteRhythm Shape, int Weight)[] LassusLastBarNotHeld = LastBarNotHeld.ToArray();
        private static readonly (GivenNoteRhythm Shape, int Weight)[] LassusLastBarHeld = LastBarHeld.ToArray();
        private static readonly (GivenNoteRhythm Shape, int Weight)[] LassusBeforeLastNotHeld =
            Array.FindAll(LassusBarsNotHeld, x => x.Shape != GivenNoteRhythm.FourNotes);

        private static IReadOnlyList<(GivenNoteRhythm Shape, int Weight)> LassusBarRhythms(
            bool heldIn, bool sectionLast, bool sectionBeforeLast)
            => sectionLast ? (heldIn ? LassusLastBarHeld : LassusLastBarNotHeld)
                : heldIn ? LassusBarsHeld
                : sectionBeforeLast ? LassusBeforeLastNotHeld : LassusBarsNotHeld;

        // Gesualdo's bar rhythms, counted in his 107 madrigals with lengths doubled (ruling C204 twenty-ninth
        // amendment, 2026-12-31), in tens of bars; until then copies of Lassus's, which are Palestrina's.
        private static readonly (GivenNoteRhythm Shape, int Weight)[] GesualdoBarsNotHeld =
        {
            (GivenNoteRhythm.SingleNote, 1508), (GivenNoteRhythm.TwoNotes, 721), (GivenNoteRhythm.SingleNoteTied, 764),
            (GivenNoteRhythm.TwoNotesTied, 142), (GivenNoteRhythm.DottedMinimCrotchet, 110), (GivenNoteRhythm.RestThenNote, 278),
            (GivenNoteRhythm.SuspensionAttack, 75), (GivenNoteRhythm.FourNotes, 114), (GivenNoteRhythm.TwoCrotchetsMinimTied, 58),
            (GivenNoteRhythm.MinimTwoCrotchets, 119), (GivenNoteRhythm.TwoCrotchetsMinim, 37),
        };
        private static readonly (GivenNoteRhythm Shape, int Weight)[] GesualdoBarsHeld =
        {
            (GivenNoteRhythm.RestThenNote, 311), (GivenNoteRhythm.HeldCrotchetMinim, 43), (GivenNoteRhythm.HeldThenTwoCrotchets, 82),
            (GivenNoteRhythm.HeldCrotchetMinimTied, 12), (GivenNoteRhythm.SuspensionAttack, 50), (GivenNoteRhythm.HeldThenThreeCrotchets, 15),
        };
        private static readonly (GivenNoteRhythm Shape, int Weight)[] GesualdoLastBarNotHeld =
        {
            (GivenNoteRhythm.SingleNote, 87), (GivenNoteRhythm.TwoNotes, 11), (GivenNoteRhythm.RestThenNote, 1),
        };
        private static readonly (GivenNoteRhythm Shape, int Weight)[] GesualdoLastBarHeld =
        {
            (GivenNoteRhythm.RestThenNote, 96), (GivenNoteRhythm.HeldCrotchetMinim, 4),
        };
        private static readonly (GivenNoteRhythm Shape, int Weight)[] GesualdoBeforeLastNotHeld =
            Array.FindAll(GesualdoBarsNotHeld, x => x.Shape != GivenNoteRhythm.FourNotes);

        private static IReadOnlyList<(GivenNoteRhythm Shape, int Weight)> GesualdoBarRhythms(
            bool heldIn, bool sectionLast, bool sectionBeforeLast)
            => sectionLast ? (heldIn ? GesualdoLastBarHeld : GesualdoLastBarNotHeld)
                : heldIn ? GesualdoBarsHeld
                : sectionBeforeLast ? GesualdoBeforeLastNotHeld : GesualdoBarsNotHeld;

        // ── The settings mode by mode ────────────────────────────────────────────────

        /// <summary>The values common to every mode (the defaults above).</summary>
        public static ByLengthPitchTogetherWritingSettings Common { get; } = new();

        /// <summary>
        /// The settings fitted for <paramref name="mode"/> in its authentic or plagal ambitus
        /// (ruling C152: each mode against Palestrina's movements of that mode and ambitus;
        /// his authentic and plagal movements are told apart by the tenor's lowest note
        /// against the final, the session's reading of 2026-11-22, his to rule).
        /// <para>Ruling C155 (2026-11-24, the style library): the settings given hold the
        /// values IN FORCE, the shipped values with the values he changed in the style
        /// library put in their places; where he changed none they are the shipped
        /// settings themselves (<see cref="ShippedFor"/>).</para>
        /// <para><paramref name="style"/> is the style the agent writes in; null reads
        /// Palestrina's. A style with a table of its own reads that (C155 tenth amendment); any
        /// other style written by this technique reads Palestrina's figures AS SHIPPED: what he
        /// changes in Palestrina is Palestrina's alone (ruling C223).</para>
        /// </summary>
        /// <remarks>Ruling C224 (2027-01-01, one style for every number of voices):
        /// <paramref name="voices"/> is the number of voices of the passage. Where the style holds
        /// figures for that number, they stand in the places of the figures read for every
        /// number; 0 reads those alone.</remarks>
        public static ByLengthPitchTogetherWritingSettings For(PolyphonyMode mode, ModeAmbitus ambitus, string? style = null, int voices = 0)
        {
            string name = ModeName(mode, ambitus);
            if (!ByMode.ContainsKey(name)) name = "Dorian";
            string? owner = style is null ? Styles.StyleLibrary.Palestrina : Styles.StyleLibrary.Current.SettingsOwnerOf(style);
            return owner is not null && HasATableOf(owner)
                ? Styles.StyleLibrary.Current.Effective(name, ShippedFor(name, owner, voices), owner, HasFiguresFor(owner, voices) ? voices : 0)
                : ShippedFor(name);
        }

        /// <summary>True for a style with a table of its own: Palestrina, Lassus and Gesualdo.
        /// Every other style written by this technique reads Palestrina's as shipped.</summary>
        internal static bool HasATableOf(string style) => ByStyle.ContainsKey(style);

        /// <summary>True where that style holds figures of this technique for that number of
        /// voices (ruling C224): Palestrina's for five and for six.</summary>
        internal static bool HasFiguresFor(string style, int voices) => ByStyleAndVoices.ContainsKey((style, voices));

        /// <summary>The same for one of the chant idiom's four modes.</summary>
        public static ByLengthPitchTogetherWritingSettings For(ChantMode mode, ModeAmbitus ambitus)
            => For(PolyphonyModeSignature.Of(mode), ambitus);

        /// <summary>The settings of one of the <see cref="FittedModes"/> as the program
        /// ships them, whatever he changed in the style library: the library's defaults.
        /// Those of <paramref name="style"/> where it has a table of its own, otherwise Palestrina's;
        /// with the style's figures for <paramref name="voices"/> voices where it holds some (ruling C224).</summary>
        public static ByLengthPitchTogetherWritingSettings ShippedFor(string modeName, string? style = null, int voices = 0)
            => style is not null && ByStyleAndVoices.TryGetValue((style, voices), out var figures)
                ? PalestrinaValueReads.Of(figures[modeName], "writing technique's settings")
            : style is not null and not Styles.StyleLibrary.Palestrina && ByStyle.TryGetValue(style, out var table) ? table[modeName]
                : PalestrinaValueReads.Of(ByMode[modeName], "writing technique's settings");

        /// <summary>The mode's name as the mode symbols spell it (D477 first amendment): the
        /// authentic mode by its bare name, its plagal mode under the Hypo- prefix.</summary>
        public static string ModeName(PolyphonyMode mode, ModeAmbitus ambitus)
            => PolyphonyModeSignature.NameOf(mode, ambitus);

        /// <summary>The same for one of the chant idiom's four modes.</summary>
        public static string ModeName(ChantMode mode, ModeAmbitus ambitus)
            => ModeName(PolyphonyModeSignature.Of(mode), ambitus);

        /// <summary>The modes the table holds: the eight church modes in their order, then
        /// (ruling C170, 2026-12-04) Aeolian, Hypoaeolian, Ionian and Hypoionian.</summary>
        public static IReadOnlyList<string> FittedModes { get; } = new[]
        {
            "Dorian", "Hypodorian", "Phrygian", "Hypophrygian", "Lydian", "Hypolydian", "Mixolydian", "Hypomixolydian",
            "Aeolian", "Hypoaeolian", "Ionian", "Hypoionian",
        };

        /// <summary>Of the <see cref="FittedModes"/>, those whose values are not yet fitted to
        /// Palestrina's movements of the mode and stand at another mode's fitted values
        /// meanwhile, each with the mode it borrows from. Empty: the four modes of ruling
        /// C170 stood so for some hours of 2026-12-04 (Aeolian at Dorian's values, Ionian at
        /// Lydian's, plagal at plagal) and were fitted the same day. Kept for a mode added
        /// later.</summary>
        public static IReadOnlyDictionary<string, string> StandInValuesFrom { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        private static double[][] Voices(double[] top, double[] inner, double[] bottom) => new[] { top, inner, bottom };

        private static readonly IReadOnlyDictionary<string, ByLengthPitchTogetherWritingSettings> ByMode
            = WithStandIns(Named(TheFitted()));

        /// <summary>Lassus's table (C155 tenth amendment, 2026-12-22): each mode's values are
        /// Palestrina's, those of <see cref="FittedToLassus"/> excepted.</summary>
        private static readonly IReadOnlyDictionary<string, ByLengthPitchTogetherWritingSettings> LassusByMode
            = ByMode.ToDictionary(m => m.Key, m => FittedToLassus(m.Value), StringComparer.Ordinal);

        /// <summary>
        /// PROVISIONAL (C155 tenth amendment, first amendment, 2026-12-22).
        /// One mode's values for Lassus: Palestrina's values of the mode, with the values
        /// below fitted to 30 movements of six of Lassus's Masses. Six
        /// Masses do not show his habits mode by mode, so Palestrina's table of each mode is
        /// kept and shifted by the same amount in every mode.
        ///
        /// The test was the range from Lassus's lowest Mass to his highest, on pieces the
        /// app's own path composed (144 pieces, 12 seeds in each of the twelve modes, 6 of
        /// the 12 not used in the fitting). In brackets: the program's pieces with
        /// Palestrina's values → with these; then Lassus's middle Mass and his range.
        ///   repeated notes, % of moves          (12.6 → 23.1;  23.5, 15.5 to 30.7)
        ///   steps, % of moves                   (59.4 → 48.5;  50.1, 40.6 to 56.4)
        ///   fourths; fifths, % of moves         (7.7 → 8.1;  8.0, 7.0 to 9.8) (5.9 → 6.5;  5.5, 5.0 to 8.4)
        ///   dissonances per 100 notes           (30.3 → 18.8;  20.3, 4.2 to 24.4)
        ///   passing dissonances per 100 notes   (5.9 → 3.3;  3.3, 0.4 to 3.7)
        ///   suspensions per 100 notes           (3.2 → 2.6;  2.6, 0.1 to 3.1)
        ///   weak crotchets that repeat a note, %  (0 → 47;  37, 10 to 59; Palestrina 0.4 to 9)
        /// Complete triads were reached by no value; ruling C199 (2026-12-23) gave the
        /// composing code the look ahead of <see cref="CompleteTriadStrength"/>. The same
        /// 144 pieces, before it → with it; then his four-voice Masses and motets:
        ///   complete triads while four voices sound, % of the time  (59 → 72;  74 to 84)
        ///   complete triads over all, % of the time  (49 → 62;  71 to 91)
        /// Ruling C200 (the same day) brought the four voices to sound together 75% of the
        /// time (59 before), and with that the first of the two shares from 72 to 65; over all
        /// it is 63. All the melodic and rhythmic traits above lie inside his range.
        /// The measurements: "Lassus measured beside Palestrina.md", in the research folder.
        /// </summary>
        private static ByLengthPitchTogetherWritingSettings FittedToLassus(ByLengthPitchTogetherWritingSettings palestrinas)
        {
            double[][] move = palestrinas.MovePricesByVoice;
            return palestrinas with
            {
                FittedStyle = Styles.StyleLibrary.Lassus,

                // Ruling C208 first amendment (2026-12-31): his soggetti are not counted yet; where
                // the program sets the number, every section's soggetto has five notes, as before.
                // Gesualdo's table, made from this one, has the same.
                SoggettoToneWeightsWhereTheProgramSets = FiveNotesAlone,

                // Ruling C222 (2026-12-31) made these the shipped values of Palestrina's style in
                // the fitting of all his values together; Lassus keeps what they were, and so
                // does Gesualdo's table, made from this one.
                StrictCadenceTest = true,
                CrotchetAfterCrotchetFactor = 1,
                SectionMeasuresMoreForEachSoggettoToneAroundAGivenMelody = 2,
                EntryOnAMinimAtBarStartBeginsAMinimEarlierShare = 0,
                EntryOnAMinimAtBarMiddleBeginsAMinimEarlierShare = 0,
                ShortLastNoteBeforeARestHeldABarLongerShare = 0,
                LowestFallingCrotchetDissonantWithAllOnTheSecondWithheldShare = 0,
                LowestFallingCrotchetDissonantWithAllOnTheFourthWithheldShare = 0,
                LowestStepIntoUnisonAfterTheSecondCrotchetWithheldShare = 0,
                LowestStepIntoUnisonAfterTheFourthCrotchetWithheldShare = 0,

                // Ruling C205 fitted these three again to Palestrina; Lassus keeps the values he
                // was fitted with (as do his notes of six and eight crotchets, below).
                LengthOverBarLineFactorLowest = 0.4,
                LengthOverBarLineFactorUpper = 2.0,
                LengthEndingWhereAllVoicesStrikeFactor = 1.0,

                // Ruling C180 ninth amendment (2026-12-29) made this 1 for Palestrina; Lassus keeps
                // the value he was fitted with, and Gesualdo after him.
                EntryRestEndsAtBarMiddleShare = 0,

                // Ruling C203: the voice that begins the next point rests before it at every full
                // cadence where the cadence leaves it free, and enters at the bar's middle.
                LeadingEntryRestsThroughTheCadenceShare = 1,
                LeadingEntryBeginsAtBarMiddleShare = 1,
                CadenceVoiceRestsAMinimAfterTheArrivalShare = 0,

                // He repeats a note twice as often as Palestrina does, most of all in the
                // inner voices, and his lowest voice leaps by a fourth and a fifth.
                // The four prices: the same note, a step, a third, a larger leap. (The leaps
                // of the inner and the lowest voice are dearer by 100 and 90 since ruling C200:
                // the prices on the root's moves, below, make both leap more.)
                MovePricesByVoice = Voices(
                    new[] { move[0][0] - 25, move[0][1], move[0][2], move[0][3] },
                    new[] { move[1][0] - 70, move[1][1], move[1][2], move[1][3] + 160 },
                    new[] { move[2][0] - 70, move[2][1], move[2][2], move[2][3] + 20 }),

                // He repeats a note on the weak crotchet, which Palestrina all but never does
                // (Palestrina's price of 1,000,000 forbids it).
                WeakCrotchetMovePrices = (-220, palestrinas.WeakCrotchetMovePrices.Leap),

                // He writes fewer passing crotchets.
                PassingOnlyShare = 0.15,
                PassingCrotchetPreference = 150,
                HeldUnderPassingCrotchetPreference = 150,

                // He writes fewer suspensions.
                SuspenderOnlyShare = 0,
                SuspenderOnlyMinimShare = 0,
                HeldSuspensionPreference = Math.Round(0.4 * palestrinas.HeldSuspensionPreference),

                // With the notes repeated on weak crotchets the crotchets grew too many and
                // the minims too few; the weights of the two bring both back into his range. (The other
                // weights, the preference below and the prices of a repeated note and a leap are
                // those he was fitted with; Palestrina's were fitted again on 2026-12-25.)
                LengthWithPassingNoteAheadPreference = 80,
                MovePrices = (-130, -200, -55, 60, palestrinas.MovePrices.TurnBack),
                NoteLengthWeightsByPlace = new[]
                {
                    WithWeights(palestrinas.NoteLengthWeightsByPlace[0], 9, 43, 52, 166, 31, 142),
                    palestrinas.NoteLengthWeightsByPlace[1],
                    WithWeights(palestrinas.NoteLengthWeightsByPlace[2], 11, 52, 84, 120),
                    palestrinas.NoteLengthWeightsByPlace[3],
                },

                // Ruling C199: with four voices sounding he has a complete triad far more often
                // than Palestrina, so the voices generated last look ahead for one.
                CompleteTriadStrength = 3000,

                // ── Ruling C200 (2026-12-23): the techniques the scholars name ──
                // The voices cross only now and then in his four voices: the middle two 4.8% of
                // their time (Palestrina 12.5; the program before 20, now 6.4).
                VoiceCrossingPrice = 1500,

                // His triads are major more often than Palestrina's: 69% of the time of his
                // triads (59; before 53, now 56).
                MinorTriadPrice = 700,

                // His harmony falls by fifths: 27.5% of his root moves (19.5; before 15, now 22),
                // and in chains of three or more. By a third 27% (29; before 39, now 34).
                RootMovePrices = (-150, 0, 300, 450, 200, 150, 1000),

                // His four voices sound together 76% of the time (42.5; before 59, now 75).
                SeamRestRate = 0.2,

                // His cadences inside a piece stand on other degrees than the final more than
                // half of the time, as Palestrina's do: 54% (54; before 11, now 45). The
                // table of his degrees: CadenceDegreeDraw.Lassus.
                CadenceDegreeDrawnByMode = true,
            };

            static IReadOnlyList<(int Crotchets, double Weight)> WithWeights(
                IReadOnlyList<(int Crotchets, double Weight)> place, double crotchet, double minim, double dottedMinim, double semibreve,
                double dottedSemibreve = 0, double breve = 0)
                => place.Select(l => l.Crotchets switch
                {
                    1 => (1, crotchet), 2 => (2, minim), 3 => (3, dottedMinim), 4 => (4, semibreve),
                    6 => (6, dottedSemibreve), 8 => (8, breve), _ => l,
                }).ToArray();
        }

        /// <summary>Gesualdo's table (ruling C204, 2026-12-24): each mode's values are
        /// Lassus's, those of <see cref="FittedToGesualdo"/> excepted.</summary>
        private static readonly IReadOnlyDictionary<string, ByLengthPitchTogetherWritingSettings> GesualdoByMode
            = LassusByMode.ToDictionary(m => m.Key, m => FittedToGesualdo(m.Value), StringComparer.Ordinal);

        /// <summary>The styles that have a table of their own, each with it.</summary>
        private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, ByLengthPitchTogetherWritingSettings>> ByStyle
            = new Dictionary<string, IReadOnlyDictionary<string, ByLengthPitchTogetherWritingSettings>>(StringComparer.Ordinal)
            {
                [Styles.StyleLibrary.Palestrina] = ByMode,
                [Styles.StyleLibrary.Lassus] = LassusByMode,
                [Styles.StyleLibrary.Gesualdo] = GesualdoByMode,
            };

        /// <summary>Ruling C224 (2027-01-01, one style for every number of voices): the tables of
        /// a style as they are read for a number of voices for which it holds figures of its own.
        /// A value that holds one figure stands in them as it stands in the style's own table.</summary>
        private static readonly IReadOnlyDictionary<(string Style, int Voices), IReadOnlyDictionary<string, ByLengthPitchTogetherWritingSettings>> ByStyleAndVoices
            = new Dictionary<(string, int), IReadOnlyDictionary<string, ByLengthPitchTogetherWritingSettings>>
            {
                [(Styles.StyleLibrary.Palestrina, 5)] = ByMode.ToDictionary(m => m.Key, m => FittedToFiveVoices(m.Value), StringComparer.Ordinal),
                [(Styles.StyleLibrary.Palestrina, 6)] = ByMode.ToDictionary(m => m.Key, m => FittedToSixVoices(m.Value), StringComparer.Ordinal),
            };

        /// <summary>One mode's values for a passage of five voices in Palestrina's style: his
        /// values of the mode, with the figures fitted to his 477 movements for five voices in
        /// their places. None is fitted yet.</summary>
        private static ByLengthPitchTogetherWritingSettings FittedToFiveVoices(ByLengthPitchTogetherWritingSettings palestrinas)
            => BeforeTheFittingForFourVoices(palestrinas);

        /// <summary>The same for six voices, his 215 movements for six. None is fitted yet.</summary>
        private static ByLengthPitchTogetherWritingSettings FittedToSixVoices(ByLengthPitchTogetherWritingSettings palestrinas)
            => BeforeTheFittingForFourVoices(palestrinas);

        /// <summary>The values that C208's first amendment, C180's tenth, C221 and C222 (2026-12-31)
        /// made or fitted again for Palestrina's four voices, as they stood for five and for six
        /// voices before: their figures for five and for six voices until those are fitted
        /// themselves.</summary>
        private static ByLengthPitchTogetherWritingSettings BeforeTheFittingForFourVoices(ByLengthPitchTogetherWritingSettings palestrinas)
            => palestrinas with
            {
                SoggettoToneWeightsWhereTheProgramSets = FiveNotesAlone,
                SectionMeasuresMoreForEachSoggettoToneAroundAGivenMelody = 2,
                StrictCadenceTest = true,
                CadenceDegreeDrawnByMode = false,
                CrotchetAfterCrotchetFactor = 1,
                EntryOnAMinimAtBarStartBeginsAMinimEarlierShare = 0,
                EntryOnAMinimAtBarMiddleBeginsAMinimEarlierShare = 0,
                ShortLastNoteBeforeARestHeldABarLongerShare = 0,
                LowestFallingCrotchetDissonantWithAllOnTheSecondWithheldShare = 0,
                LowestFallingCrotchetDissonantWithAllOnTheFourthWithheldShare = 0,
                LowestStepIntoUnisonAfterTheSecondCrotchetWithheldShare = 0,
                LowestStepIntoUnisonAfterTheFourthCrotchetWithheldShare = 0,
                // The crotchet's weight at the bar's start 8 and at its middle 18.
                NoteLengthWeightsByPlace = palestrinas.NoteLengthWeightsByPlace
                    .Select((place, at) => at is 0 or 2
                        ? (IReadOnlyList<(int Crotchets, double Weight)>)place.Select(l => l.Crotchets == 1 ? (1, at == 0 ? 8.0 : 18.0) : l).ToArray()
                        : place)
                    .ToArray(),
            };

        /// <summary>
        /// PROVISIONAL (ruling C204, 2026-12-24). One mode's values for Gesualdo, counted in 107
        /// of his five-voice madrigals or fitted to what was counted there. A value not named
        /// below stands as Lassus's was when this table was made; C204 twenty-ninth amendment
        /// (2026-12-31) says which of those were found to agree with him, which show in no
        /// piece and which could not be counted. Unless a comment says otherwise, its figures are
        /// his, then Lassus's and Palestrina's (30 Mass movements each), counted one way by the tool
        /// GesualdoMeasure; the cadence and crossing figures by Lassus's tool TechMeasure on the
        /// madrigals with every length doubled. The program writes four voices; his figures are of five.
        /// The measurements: "Gesualdo measured beside Lassus and Palestrina.md", in the
        /// research folder.
        /// </summary>
        private static ByLengthPitchTogetherWritingSettings FittedToGesualdo(ByLengthPitchTogetherWritingSettings lassuss)
        {
            double[][] move = lassuss.MovePricesByVoice;
            return lassuss with
            {
                FittedStyle = Styles.StyleLibrary.Gesualdo,

                // C204 twenty-ninth amendment (2026-12-31): the values of this block were Lassus's until then. They
                // are weights and prices, which cannot be counted; they were fitted to what is counted in the 107
                // madrigals, in rounds of trial pieces (2,800 pieces; 204 figures). First stands his figure, in brackets
                // the program's before and after, counted in 96 other pieces.
                //
                // His moves. A note repeated: 20 in 100 of the top voice's moves (15, 19), 21 of the inner
                // voices' (15, 17), 21 of the lowest's (14, 19). A larger leap of the lowest: 20 (25, 19). The
                // four prices: the same note, a step, a third, a larger leap.
                MovePricesByVoice = Voices(
                    new[] { move[0][0] - 105, move[0][1], move[0][2] - 85, move[0][3] - 70 },
                    new[] { move[1][0] - 785, move[1][1], move[1][2] - 40, move[1][3] },
                    new[] { move[2][0] - 335, move[2][1], move[2][2] - 190, move[2][3] + 250 }),
                WeakCrotchetMovePrices = (0, 0),
                // His dotted minims: 2.8 in 100 notes (1.1, 1.5). The factors for the lengths of 1, 2, 3, 4, 6 and 8
                // crotchets, for the highest, the inner and the lowest voice.
                NoteLengthFactorsByVoice = Voices(
                    Times(lassuss.NoteLengthFactorsByVoice[0], 1, 1, 1.8, 1, 0.8, 0.8),
                    Times(lassuss.NoteLengthFactorsByVoice[1], 1, 1, 1.8, 1.2, 1, 1),
                    Times(lassuss.NoteLengthFactorsByVoice[2], 1, 1, 1.8, 1.15, 1, 1)),
                LengthOverBarLineFactorLowest = 8,
                LengthOverBarLineFactorUpper = 20,
                LengthEndingWhereAllVoicesStrikeFactor = 0.3,
                // The note held over a bar's start goes down a step at 43 in 100 in the top voice (67, 58), at 45
                // in the inner voices (36, 32), at 33 in the lowest (23, 21): the others go on otherwise.
                HeldStepDownOnlyShare = 0.5,
                // Dissonances at a bar's start against a held note, in 100 bars: a note struck against the
                // lowest voice held 4.8 (0.6, 0.8).
                SuspenderOnlyShare = 1,
                HeldSuspensionPreference = lassuss.HeldSuspensionPreference + 600,
                HeldLowestUnderDissonanceWithheldShare = Math.Round(0.3 * lassuss.HeldLowestUnderDissonanceWithheldShare, 4),
                DissonantOverHeldLowestWithheldAtBarStart = Math.Round(0.3 * lassuss.DissonantOverHeldLowestWithheldAtBarStart, 4),
                // His triads are complete 76 in 100 of the time three voices or more sound, in five voices; 64
                // would be the like in four (61, 59).
                IncompleteTriadPrice = 4000,
                CompleteTriadStrength = 6000,
                // A section may end on another note than the final, the fifth and the third: his cadences on the second
                // degree are 9 in 100 (0, 6), on the seventh 11 (0, 8).
                StrictCadenceTest = false,
                // A voice begins again a semibreve and a half after an arrival at 34 in 100 cadences (9, 14).
                CadenceVoiceRestsAMinimAfterTheArrivalShare = 0.6,

                // His voices sing short runs: 11 crotchets between rests of a crotchet or more
                // (Lassus 30, Palestrina 36), and about twice as many phrases begin in a given
                // span. Sections of five to nine measures, aimed at six, in place of four to
                // twelve aimed at seven; a full stop needs five and six.
                SectionLengthAimedAtMeasures = 6,
                ShortestSectionMeasures = 5,
                LongestSectionMeasures = 9,

                // All his voices rest together 1.7 times in 100 crotchets, about four times a
                // madrigal; Lassus's and Palestrina's never. The full stop of ruling C182: every
                // voice holds the arrival, all rest a bar, the next section begins anew.
                FullStopAtSectionEndShare = 0.8,

                // Ruling C204 sixteenth amendment: his held chord before a rest is a minim, never a breve; at the
                // user's word a semibreve, then a minim's rest, at a tempo of 90.
                FullStopLengthWeights = FullStopLengths.Chord(minim: 0, semibreve: 1, breve: 0),
                RestAfterFullStopWeights = FullStopLengths.Rest(minim: 1, semibreve: 0),
                Tempo = 90,

                // Ruling C204 first amendment: the chromatic turn at six in ten of the full
                // stops that admit it. Two triads a third apart with one note in common, one
                // voice moving by a chromatic semitone: 3.1 in 100 of his successions of triads.
                ChromaticTurnAtFullStopShare = 0.6,

                // Ruling C204 fifteenth amendment: his three paces in Books V and VI, bar by bar. The other
                // three are set so that the first bar is slow as often as his (61 in 100) and the slow close as long.
                SectionPaceWeights = SectionPaces.Table(35, 29, 36),
                PaceChangeShare = 0.6,
                PieceBeginsSlowShare = 0.8,
                SlowMeasuresAtTheEnd = 4,

                // Ruling C204 second amendment: quavers written into the quick sections. A quarter of his
                // notes are quavers or shorter; his groups of quick notes are two notes in 38 of 100,
                // one in 26, four in 16; 35 in 100 of his quick notes off the beat are dissonant with a
                // sounding voice. Groups of four are runs since the fourth amendment, below, and are
                // written there. One and Repeated were raised with the fifteenth amendment, whose
                // sections with quavers are fewer: with all of these values 25 in 100 of the program's
                // notes are quavers or shorter (his 26); its groups are 20 in 100 crotchets (his 24),
                // two notes in 36, one in 21; 38 in 100 off the beat are dissonant. The groups of two were 1.0 and
                // the repeated notes 0.6 until the twentieth amendment, whose figures bring such groups with them.
                OneQuaverShare = 1.0,
                TwoQuaversShare = 0.3,
                FourQuaversShare = 0,
                RepeatedQuaverShare = 0.3,
                DissonantQuaverShare = 0.15,

                // Ruling C204 third amendment: in a section with quavers sung at half the note values
                // semiquavers are written at half the shares of the quavers; 0.3 since the twentieth amendment.
                SemiquaverShare = 0.3,

                // Ruling C204 fourth amendment: his runs of quick notes, in his own shapes and
                // answered. 8.6 runs in 100 crotchets, 51 in 100 of them answered; an answer
                // follows the statement before it by two crotchets most often; a run that
                // is answered has one answer in 172 of 392 cases, two in 73, three in 59, four in
                // 28, five in 27, six or more in 33. Three values are not his figures but were fitted
                // to reach them: the share struck together is tried at 0.6 and found at 0.25 (his
                // 0.30); the weights of the shapes (QuaverRunShapes); and the weight of G, A, G, A made
                // with a note beside the run, which at 0.2 stands in 8.6 of 100 runs (his 8.6).
                // Twentieth amendment (2026-12-29): 10 asked for. The runs inside the quick figures count among them, and
                // the finished pieces have about as many as his Books V and VI, 11.9; but nearly nine in ten are answered (his: about half).
                QuaverRunsPerHundredCrotchets = 10,
                AnsweredRunShare = 0.51,
                RunAnswersTogetherShare = 0.6,
                RunAnswerCountWeights = new double[] { 172, 73, 59, 28, 27, 33 },
                RunAnswerDelayWeights = new double[] { 11, 33, 4, 9, 3, 4, 2, 3 },
                BackAndForthBesideRunWeight = 0.2,
                QuaverRunShapeWeights = QuaverRunShapes.Gesualdos,

                // Ruling C204 twentieth amendment (2026-12-29): the figures with quick notes his voices take from one another (QuickFigures).
                // Ten points are asked for, and about four find room; long figures, leaping ones and many statements find room least
                // often, so their weights stand above his counts, until the finished pieces had them nearly as often as his Books V and VI.
                QuickFigurePointsPerHundredCrotchets = 10,
                QuickFigureStatementCountWeights = new double[] { 20, 40, 60, 60, 60, 60, 60 },
                QuickFigureDelayWeights = new double[] { 12, 19, 7, 10, 4, 7, 2, 5 },
                QuickFigureTogetherShare = 0.6,   // a quarter are found; his 30 in 100
                QuickFigureAfterRestShare = 0.33,
                QuickFigureReturnShare = 0.5,
                QuickFigureRhythmWeights = QuickFigures.Table(QuickFigures.Rhythms, 36, 30, 32, 6),
                QuickFigureNoteCountWeights = new double[] { 0.3, 0.5, 1, 4, 12, 25 },
                QuickFigureMelodyWeights = QuickFigures.Table(QuickFigures.Melodies, 13, 11, 17, 30, 45, 20),
                QuickFigureEntryIntervalWeights = QuickFigures.Table(QuickFigures.Intervals, 18, 31, 29, 22),

                // Ruling C204 twenty-fifth amendment (2026-12-30): how often the user's own figures are written, once one has a weight. A starting
                // value, not a count. 0 for Palestrina and Lassus: their form is not to suggest that they have such figures.
                EnteredOrnamentsPerHundredCrotchets = 3,
                EnteredVoiceToVoicePassagesPerHundredCrotchets = 3,

                // Ruling C204 ninth amendment: the chromatic writing of his Books V and VI, 7.0 chromatic
                // successions of triads in 100 crotchets, each kind as often as it was counted
                // (ChromaticSuccessions). C204 nineteenth amendment (2026-12-29): 9.5 is asked for, for
                // with his imitation the voices enter one by one, and at 7.0 a tenth fewer stand in the
                // finished pieces than in his; at 9.5 as many as in his. Twentieth amendment: 16, for no note of a quick
                // figure's statement is altered; the pieces then have nine tenths of his.
                ChromaticSuccessionsPerHundredCrotchets = 16,
                ChromaticSuccessionWeights = ChromaticSuccessions.Gesualdos,
                AlteredTriadWeights = AlteredTriads.Gesualdos,
                HalfStepSlidesPerHundredCrotchets = 0.8,
                HalfStepSlideWeights = AlteredTriads.GesualdosSlides,
                FirstTriadLengthWeights = AlteredTriads.GesualdosFirstLengths,
                SecondTriadLengthWeights = AlteredTriads.GesualdosSecondLengths,
                ChromaticWritingByPaceWeights = AlteredTriads.GesualdosByPace,
                ChromaticWritingNearCadenceShares = AlteredTriads.GesualdosNearCadences,

                // Ruling C204 twenty-eighth amendment (2026-12-31): the dissonances of his Books V and VI that a voice reaches by a leap or
                // strikes after a rest, and of which kinds (LeaptDissonances).
                LeapsIntoDissonancePerHundredNotes = 0.77,
                DissonancesAfterARestPerHundredNotes = 0.34,
                LeapIntoDissonanceWeights = LeaptDissonances.GesualdosLeaps,
                LeaptDissonanceWayOutWeights = LeaptDissonances.GesualdosWaysOut,
                LeaptDissonanceLengthWeights = LeaptDissonances.GesualdosLengths,
                LeaptDissonanceChordWeights = LeaptDissonances.GesualdosChords,

                // His voices rest at the joins as Palestrina's do: all five sound 42% of the
                // time (Lassus's five 45, Palestrina's 27). Lassus's four-voice value was 0.2.
                SeamRestRate = 0.6,

                // His inner voices cross far more than Lassus's: the middle two 15.5% of their
                // time (Lassus's five voices 6.1, Palestrina's 11.1). Lassus's price was 1500.
                VoiceCrossingPrice = 300,

                // His triads are major 63 in 100 of their time (57, 58).
                MinorTriadPrice = 2500,

                // The prices on the root's moves stay Lassus's. His roots move by a fifth or
                // fourth in 46 of 100 successions and by a third with two notes in common in 30;
                // the program's pieces with Lassus's prices 43 and 39, with softer prices
                // (-50, 0, 100, 150, ...) 35 and 45, further from him.

                // A step out and a step back a semitone off (B, C, B flat in one voice) is
                // his manner; the composing code still refuses the bare chromatic semitone.
                InflectedReturnRefused = false,
            };

            static double[] Times(double[] factors, params double[] by) => factors.Zip(by, (f, b) => Math.Round(f * b, 4)).ToArray();
        }

        /// <summary>Each mode's values told the mode they are fitted for.</summary>
        private static Dictionary<string, ByLengthPitchTogetherWritingSettings> Named(
            Dictionary<string, ByLengthPitchTogetherWritingSettings> fitted)
        {
            foreach (string mode in fitted.Keys.ToList())
                fitted[mode] = fitted[mode] with { FittedMode = mode };
            return fitted;
        }

        /// <summary>A mode named in <see cref="StandInValuesFrom"/> and not in the table takes
        /// the fitted values of the mode it borrows from.</summary>
        private static IReadOnlyDictionary<string, ByLengthPitchTogetherWritingSettings> WithStandIns(
            Dictionary<string, ByLengthPitchTogetherWritingSettings> fitted)
        {
            foreach (var (mode, from) in StandInValuesFrom)
                if (!fitted.ContainsKey(mode)) fitted[mode] = fitted[from];
            return fitted;
        }

        // The eight church modes: carried value for value from the test program's settings
        // files of 2026-11-22 (obj\melody-measure\mas-fit-<mode>.ps1, written by its fitting
        // rounds; checked on 192 pieces a mode: 38 to 49 of the 55 measured values within a
        // tenth of his).
        // Aeolian, Hypoaeolian, Ionian and Hypoionian (ruling C170, 2026-12-04): fitted the
        // same way, by the same steps and against his movements of each mode and ambitus,
        // but on the pieces THE APP'S OWN PATH generates (the values set through the Style
        // Library for each round), ten rounds of 96 seeds a mode, each mode started from the
        // values of Dorian, Hypodorian, Lydian or Hypolydian; the round kept is the one with
        // the most of the 55 values within a tenth of his: 44, 41, 34 and 42 (the eight score
        // 34 to 41 by the same measure on the same day).
        // 2026-12-06 (ruling C177 first amendment): the NOTE LENGTH FACTORS BY VOICE of all
        // twelve modes fitted again, the other values left as they were. Rulings C175 and
        // C177 changed how the voices rest (a whole-bar note before every rest, short rests
        // before entries), and semibreves stood 13 to 21% over his share in every mode, the
        // 55 values within a tenth of his 349 of 660 in all (444 the day before). Each
        // factor was multiplied by (his share / the program's) to the power 0.8, two rounds
        // of 48 seeds a mode on the app's own path: 393 of 660, semibreves 5 to 11% over. A
        // third round gave 403 but finished 550 of 576 pieces against 560, and was not
        // kept. The moves and the dissonances were fitted under the old rests and wait for
        // the full fit of ten rounds.
        private static Dictionary<string, ByLengthPitchTogetherWritingSettings> TheFitted()
            => new(StringComparer.Ordinal)
        {
            ["Dorian"] = Common with
            {
                MovePrices = (-180, -200, -55, 350, 0),
                MovePricesByVoice = Voices(new double[] { -71, 0, -116, -216 }, new double[] { 3, 0, 57, 176 }, new double[] { 66, 20, -4, -132 }),
                NoteLengthFactorsByVoice = Voices(new double[] { 2.96, 0.85, 1.47, 0.60, 0.38, 0.38 }, new double[] { 0.55, 1.55, 0.70, 0.57, 0.43, 0.43 }, new double[] { 0.50, 0.85, 0.96, 1.11, 2.98, 2.98 }),
                RockingFourthNoteWithheldShare = 0.119,
                TurningStepWithheldShare = 0.664,
                MiddleCrotchetJudgedWeakShare = 0,
                HeldSuspensionPreference = 783,
                DissonantOverHeldLowestWithheldAtBarStart = 0.946,
                DissonantOverHeldLowestWithheldAtBarMiddle = 0,
                LongDissonantAtBarMiddleWithheldShare = 0.949,
                HeldLowestUnderDissonanceWithheldShare = 0.93,
                HeldThroughBarMiddleUnderDissonanceWithheldShare = 0.924,
                ConsonantFourthWeight = 13,
                PassingCrotchetOnWeakMinimWeight = 73,
                AscendingPassingMinimWeight = 74,
            },
            ["Hypodorian"] = Common with
            {
                MovePrices = (-180, -200, -55, 350, 1),
                MovePricesByVoice = Voices(new double[] { -30, 0, -71, -195 }, new double[] { 12, 0, 102, 164 }, new double[] { 115, 20, 41, -85 }),
                NoteLengthFactorsByVoice = Voices(new double[] { 4.00, 0.79, 1.43, 0.50, 0.31, 0.31 }, new double[] { 0.65, 1.37, 0.82, 0.60, 0.33, 0.33 }, new double[] { 1.14, 0.84, 0.83, 0.81, 1.81, 1.81 }),
                RockingFourthNoteWithheldShare = 0.21,
                TurningStepWithheldShare = 0.668,
                MiddleCrotchetJudgedWeakShare = 0,
                HeldSuspensionPreference = 887,
                DissonantOverHeldLowestWithheldAtBarStart = 0.786,
                DissonantOverHeldLowestWithheldAtBarMiddle = 0,
                LongDissonantAtBarMiddleWithheldShare = 0.958,
                HeldLowestUnderDissonanceWithheldShare = 0.81,
                HeldThroughBarMiddleUnderDissonanceWithheldShare = 0.876,
                ConsonantFourthWeight = 4,
                PassingCrotchetOnWeakMinimWeight = 64,
                AscendingPassingMinimWeight = 49,
            },
            ["Phrygian"] = Common with
            {
                MovePrices = (-180, -200, -55, 350, 0),
                MovePricesByVoice = Voices(new double[] { -40, 0, -85, -201 }, new double[] { 152, 0, 116, 288 }, new double[] { 28, 20, -27, -156 }),
                NoteLengthFactorsByVoice = Voices(new double[] { 2.23, 1.70, 0.76, 0.48, 0.20, 0.20 }, new double[] { 0.38, 1.79, 0.54, 0.65, 0.56, 0.56 }, new double[] { 0.35, 1.35, 0.57, 0.96, 1.65, 1.65 }),
                RockingFourthNoteWithheldShare = 0.26,
                TurningStepWithheldShare = 0.686,
                MiddleCrotchetJudgedWeakShare = 0,
                HeldSuspensionPreference = 7,
                DissonantOverHeldLowestWithheldAtBarStart = 0.622,
                DissonantOverHeldLowestWithheldAtBarMiddle = 0,
                LongDissonantAtBarMiddleWithheldShare = 0.737,
                HeldLowestUnderDissonanceWithheldShare = 0.706,
                HeldThroughBarMiddleUnderDissonanceWithheldShare = 0.877,
                ConsonantFourthWeight = 45,
                PassingCrotchetOnWeakMinimWeight = 41,
                AscendingPassingMinimWeight = 74,
            },
            ["Hypophrygian"] = Common with
            {
                MovePrices = (-180, -200, -55, 350, -3),
                MovePricesByVoice = Voices(new double[] { -61, 0, -108, -219 }, new double[] { 129, 0, 89, 162 }, new double[] { 44, 20, -33, -152 }),
                NoteLengthFactorsByVoice = Voices(new double[] { 2.36, 1.09, 1.05, 0.62, 0.37, 0.37 }, new double[] { 0.39, 1.69, 0.67, 0.68, 0.56, 0.56 }, new double[] { 0.41, 0.89, 0.86, 1.09, 2.44, 2.44 }),
                RockingFourthNoteWithheldShare = 0.172,
                TurningStepWithheldShare = 0.443,
                MiddleCrotchetJudgedWeakShare = 0,
                HeldSuspensionPreference = 53,
                DissonantOverHeldLowestWithheldAtBarStart = 0.929,
                DissonantOverHeldLowestWithheldAtBarMiddle = 0,
                LongDissonantAtBarMiddleWithheldShare = 0.795,
                HeldLowestUnderDissonanceWithheldShare = 0.868,
                HeldThroughBarMiddleUnderDissonanceWithheldShare = 0.892,
                ConsonantFourthWeight = 52,
                PassingCrotchetOnWeakMinimWeight = 59,
                AscendingPassingMinimWeight = 84,
            },
            ["Lydian"] = Common with
            {
                MovePrices = (-180, -200, -55, 350, -2),
                MovePricesByVoice = Voices(new double[] { -40, 0, -96, -207 }, new double[] { 89, 0, 61, 141 }, new double[] { 95, 20, -5, -85 }),
                NoteLengthFactorsByVoice = Voices(new double[] { 4.15, 0.48, 1.92, 0.83, 0.76, 0.76 }, new double[] { 0.74, 1.15, 0.84, 0.74, 0.72, 0.72 }, new double[] { 0.68, 0.74, 0.82, 1.15, 3.77, 3.77 }),
                RockingFourthNoteWithheldShare = 0,
                TurningStepWithheldShare = 0.301,
                MiddleCrotchetJudgedWeakShare = 0,
                HeldSuspensionPreference = 268,
                DissonantOverHeldLowestWithheldAtBarStart = 0.88,
                DissonantOverHeldLowestWithheldAtBarMiddle = 0,
                LongDissonantAtBarMiddleWithheldShare = 0.953,
                HeldLowestUnderDissonanceWithheldShare = 0.871,
                HeldThroughBarMiddleUnderDissonanceWithheldShare = 0.908,
                ConsonantFourthWeight = 93,
                PassingCrotchetOnWeakMinimWeight = 54,
                AscendingPassingMinimWeight = 75,
            },
            ["Hypolydian"] = Common with
            {
                MovePrices = (-180, -200, -55, 350, 4),
                MovePricesByVoice = Voices(new double[] { -39, 0, -95, -203 }, new double[] { -6, 0, 50, 150 }, new double[] { 79, 20, -11, -132 }),
                NoteLengthFactorsByVoice = Voices(new double[] { 4.06, 0.77, 1.53, 0.63, 0.41, 0.41 }, new double[] { 0.67, 1.38, 0.72, 0.64, 0.49, 0.49 }, new double[] { 0.81, 0.77, 0.79, 1.09, 2.77, 2.77 }),
                RockingFourthNoteWithheldShare = 0.056,
                TurningStepWithheldShare = 0.457,
                MiddleCrotchetJudgedWeakShare = 0,
                HeldSuspensionPreference = 813,
                DissonantOverHeldLowestWithheldAtBarStart = 0.581,
                DissonantOverHeldLowestWithheldAtBarMiddle = 0,
                LongDissonantAtBarMiddleWithheldShare = 0.948,
                HeldLowestUnderDissonanceWithheldShare = 0.793,
                HeldThroughBarMiddleUnderDissonanceWithheldShare = 0.858,
                ConsonantFourthWeight = 19,
                PassingCrotchetOnWeakMinimWeight = 70,
                AscendingPassingMinimWeight = 63,
            },
            ["Mixolydian"] = Common with
            {
                MovePrices = (-180, -200, -55, 350, -12),
                MovePricesByVoice = Voices(new double[] { -42, 0, -91, -195 }, new double[] { -30, 0, 67, 207 }, new double[] { 76, 20, -7, -114 }),
                NoteLengthFactorsByVoice = Voices(new double[] { 4.05, 0.44, 2.08, 0.78, 0.81, 0.81 }, new double[] { 0.58, 1.00, 0.90, 0.85, 0.93, 0.93 }, new double[] { 0.81, 0.63, 0.90, 1.19, 3.63, 3.63 }),
                RockingFourthNoteWithheldShare = 0.111,
                TurningStepWithheldShare = 0.451,
                MiddleCrotchetJudgedWeakShare = 0,
                HeldSuspensionPreference = 665,
                DissonantOverHeldLowestWithheldAtBarStart = 0.772,
                DissonantOverHeldLowestWithheldAtBarMiddle = 0,
                LongDissonantAtBarMiddleWithheldShare = 0.904,
                HeldLowestUnderDissonanceWithheldShare = 0.786,
                HeldThroughBarMiddleUnderDissonanceWithheldShare = 0.892,
                ConsonantFourthWeight = 87,
                PassingCrotchetOnWeakMinimWeight = 61,
                AscendingPassingMinimWeight = 46,
            },
            ["Hypomixolydian"] = Common with
            {
                MovePrices = (-180, -200, -55, 350, 0),
                MovePricesByVoice = Voices(new double[] { -71, 0, -119, -203 }, new double[] { -17, 0, 47, 190 }, new double[] { 51, 20, -19, -137 }),
                NoteLengthFactorsByVoice = Voices(new double[] { 3.25, 1.16, 1.01, 0.46, 0.34, 0.34 }, new double[] { 0.69, 1.40, 0.68, 0.64, 0.53, 0.53 }, new double[] { 0.98, 1.02, 0.77, 0.75, 1.56, 1.56 }),
                RockingFourthNoteWithheldShare = 0.255,
                TurningStepWithheldShare = 0.082,
                MiddleCrotchetJudgedWeakShare = 0,
                HeldSuspensionPreference = 212,
                DissonantOverHeldLowestWithheldAtBarStart = 0.717,
                DissonantOverHeldLowestWithheldAtBarMiddle = 0,
                LongDissonantAtBarMiddleWithheldShare = 0.837,
                HeldLowestUnderDissonanceWithheldShare = 0.795,
                HeldThroughBarMiddleUnderDissonanceWithheldShare = 0.899,
                ConsonantFourthWeight = 80,
                PassingCrotchetOnWeakMinimWeight = 73,
                AscendingPassingMinimWeight = 59,
            },
            // Fitted 2026-12-04 (ruling C170), round f7 of the fit on the app's own pieces.
            ["Aeolian"] = Common with
            {
                MovePrices = (-180, -200, -55, 350, -3),
                MovePricesByVoice = Voices(new double[] { -53, 0, -95, -167 }, new double[] { 79, 0, 180, 320 }, new double[] { 83, 20, 13, -113 }),
                NoteLengthFactorsByVoice = Voices(new double[] { 3.12, 0.83, 1.49, 0.55, 0.42, 0.42 }, new double[] { 0.65, 1.18, 0.85, 0.69, 0.34, 0.34 }, new double[] { 0.82, 0.86, 0.90, 0.96, 2.58, 2.58 }),
                RockingFourthNoteWithheldShare = 0,
                TurningStepWithheldShare = 0.698,
                MiddleCrotchetJudgedWeakShare = 0,
                HeldSuspensionPreference = 1372,
                DissonantOverHeldLowestWithheldAtBarStart = 0.809,
                DissonantOverHeldLowestWithheldAtBarMiddle = 0,
                LongDissonantAtBarMiddleWithheldShare = 0.877,
                HeldLowestUnderDissonanceWithheldShare = 0.751,
                HeldThroughBarMiddleUnderDissonanceWithheldShare = 0.905,
                ConsonantFourthWeight = 61,
                PassingCrotchetOnWeakMinimWeight = 71,
                AscendingPassingMinimWeight = 62,
            },
            // Fitted 2026-12-04 (ruling C170), round f7 of the fit on the app's own pieces.
            ["Hypoaeolian"] = Common with
            {
                MovePrices = (-180, -200, -55, 350, 0),
                MovePricesByVoice = Voices(new double[] { -36, 0, -81, -173 }, new double[] { 95, 0, 194, 308 }, new double[] { 124, 20, 58, -61 }),
                NoteLengthFactorsByVoice = Voices(new double[] { 3.16, 0.71, 1.31, 0.56, 0.42, 0.42 }, new double[] { 0.59, 1.20, 0.96, 0.63, 0.32, 0.32 }, new double[] { 0.62, 0.89, 0.82, 0.85, 1.67, 1.67 }),
                RockingFourthNoteWithheldShare = 0.134,
                TurningStepWithheldShare = 0.798,
                MiddleCrotchetJudgedWeakShare = 0,
                HeldSuspensionPreference = 1233,
                DissonantOverHeldLowestWithheldAtBarStart = 0.802,
                DissonantOverHeldLowestWithheldAtBarMiddle = 0,
                LongDissonantAtBarMiddleWithheldShare = 0.945,
                HeldLowestUnderDissonanceWithheldShare = 0.826,
                HeldThroughBarMiddleUnderDissonanceWithheldShare = 0.841,
                ConsonantFourthWeight = 41,
                PassingCrotchetOnWeakMinimWeight = 58,
                AscendingPassingMinimWeight = 94,
            },
            // Fitted 2026-12-04 (ruling C170), round f10 of the fit on the app's own pieces.
            ["Ionian"] = Common with
            {
                MovePrices = (-180, -200, -55, 350, 0),
                MovePricesByVoice = Voices(new double[] { -43, 0, -104, -178 }, new double[] { 290, 0, 267, 357 }, new double[] { 216, 20, 92, 96 }),
                NoteLengthFactorsByVoice = Voices(new double[] { 5.12, 0.45, 2.17, 0.65, 0.51, 0.51 }, new double[] { 0.88, 1.15, 0.91, 0.50, 0.18, 0.18 }, new double[] { 1.14, 0.72, 0.86, 0.95, 2.08, 2.08 }),
                RockingFourthNoteWithheldShare = 0,
                TurningStepWithheldShare = 0,
                MiddleCrotchetJudgedWeakShare = 0,
                HeldSuspensionPreference = 1705,
                DissonantOverHeldLowestWithheldAtBarStart = 0.937,
                DissonantOverHeldLowestWithheldAtBarMiddle = 0,
                LongDissonantAtBarMiddleWithheldShare = 0.938,
                HeldLowestUnderDissonanceWithheldShare = 0.932,
                HeldThroughBarMiddleUnderDissonanceWithheldShare = 0.956,
                ConsonantFourthWeight = 98,
                PassingCrotchetOnWeakMinimWeight = 36,
                AscendingPassingMinimWeight = 86,
            },
            // Fitted 2026-12-04 (ruling C170), round f5 of the fit on the app's own pieces.
            ["Hypoionian"] = Common with
            {
                MovePrices = (-180, -200, -55, 350, 4),
                MovePricesByVoice = Voices(new double[] { -48, 0, -98, -193 }, new double[] { 35, 0, 101, 246 }, new double[] { 78, 20, 7, -118 }),
                NoteLengthFactorsByVoice = Voices(new double[] { 4.15, 0.64, 1.80, 0.60, 0.45, 0.45 }, new double[] { 0.63, 1.33, 0.69, 0.64, 0.55, 0.55 }, new double[] { 0.81, 0.74, 0.99, 0.90, 3.43, 3.43 }),
                RockingFourthNoteWithheldShare = 0.03,
                TurningStepWithheldShare = 0.345,
                MiddleCrotchetJudgedWeakShare = 0,
                HeldSuspensionPreference = 813,
                DissonantOverHeldLowestWithheldAtBarStart = 0.804,
                DissonantOverHeldLowestWithheldAtBarMiddle = 0,
                LongDissonantAtBarMiddleWithheldShare = 0.867,
                HeldLowestUnderDissonanceWithheldShare = 0.903,
                HeldThroughBarMiddleUnderDissonanceWithheldShare = 0.899,
                ConsonantFourthWeight = 78,
                PassingCrotchetOnWeakMinimWeight = 69,
                AscendingPassingMinimWeight = 47,
            },
        };
    }
}
