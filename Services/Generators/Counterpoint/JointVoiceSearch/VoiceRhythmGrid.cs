using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // ─────────────────────────────────────────────────────────────────────────
    // Per-voice rhythm grids (RULINGS C10-2/6/10/11, stages 1–2 of the D61 build).
    //
    // Until 2026-08-01 the joint voice search engine had ONE grid — the
    // rhythm-bearing given voice's onsets — and every free voice wrote exactly
    // one note per given note. Style-appropriate realization means a free voice
    // writes two, four, or a mixture of note values per given note, so each free
    // voice needs its own list of note-slots and the engine needs a union grid
    // over all of them.
    //
    // This file builds ONE free voice's slot list. The engine unions the results
    // (see JointVoiceSearchEngine.BuildGrid).
    //
    // The slot list is a pure function of the given notes, the species level and
    // the seed: no search state. That keeps the grid outside the determinism
    // question — the same request always produces the same grid.
    //
    // WHO CHOOSES THE SHAPE (ruling C10-11). The machinery below turns a shape
    // into notes and is shared. What picks the shape differs:
    //   - species one to four: nothing chooses; the species IS the shape at
    //     every given note.
    //   - the florid mixture: an IFloridShapeChooser. Two exist —
    //     FuxFloridShapeChooser (named rules that exclude shapes; the seed picks
    //     among the survivors) and StyleFloridShapeChooser (a per-style weight
    //     table). They produce different music, deliberately.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// What a voice writes against ONE given note. These are the classical
    /// species divisions; nothing here is invented.
    /// </summary>
    public enum GivenNoteRhythm
    {
        /// <summary>One note filling the given note (first species).</summary>
        SingleNote,

        /// <summary>Two equal notes (second species).</summary>
        TwoNotes,

        /// <summary>Three equal notes — the triple division of third species.</summary>
        ThreeNotes,

        /// <summary>Four equal notes (third species).</summary>
        FourNotes,

        /// <summary>Fourth species: ONE attack, at the midpoint of the given
        /// note, held across into the next given note where it stands as the
        /// suspension. The held pitch is what the dissonance grammar judges at
        /// the next column — it already licenses a held pitch struck dissonant,
        /// so the suspension needs no new rule.</summary>
        SuspensionAttack,

        /// <summary>The sung suspension preparation (ruling C27 Phase 1,
        /// 2026-08-07): two minims, the FIRST sung in motion, the SECOND tied
        /// over into the next given note — the treatises' own form of the
        /// figure. It exists because <see cref="SuspensionAttack"/> opens with
        /// a REST, and under ruling C26 (silence breaks the line) a planned
        /// preparation entered from silence must strike consonant against
        /// everything sounding — the measured plan-abandonment cascade of
        /// ISS-137. Prescribed by the cadence planner. Since ruling C33
        /// (2026-08-09, ISS-139 option 2, [DESIGNER] TEMPORARY) the STYLE
        /// chooser also draws it freely, mirroring SuspensionAttack's own
        /// weight until the corpus is measured for it (ISS-139 option 1) — the
        /// Fux pedagogical chooser still does not draw it.</summary>
        TwoNotesTied,

        /// <summary>The close-arrival re-entry (ruling C48, 2026-08-13): a
        /// rest for the first half of the given note, then ONE note held to
        /// its end. Drawn by the style chooser ONLY at a phrase-final given
        /// note, where it renders the corpus's rest-at-the-resolution-moment
        /// device (PALESTRINA_CORPUS_HEURISTICS.md §2.5/§2.7): the voice is
        /// silent at the arrival and completes the sonority late. Same attack
        /// geometry as <see cref="SuspensionAttack"/>, but it NEVER ties —
        /// nothing follows a close for it to stand suspended into.</summary>
        RestThenNote,

        // ── Ruling C130, first stage (2026-11-15), TEST PROGRAM ONLY ──────────
        // The bar rhythms of the Palestrina census (BarRhythmCensusProbe) that the
        // shapes above cannot write, for a given note that is one whole bar of an
        // even bar clock. No chooser of the app offers them; they are drawn only
        // where JointVoiceSearchEngine.ProbeBarRhythms is set. They stand at the
        // end so every shape above keeps its number.

        /// <summary>One note on the bar line, held on into the next bar.</summary>
        SingleNoteTied,
        /// <summary>A dotted minim, then a crotchet.</summary>
        DottedMinimCrotchet,
        /// <summary>Two crotchets, then a minim.</summary>
        TwoCrotchetsMinim,
        /// <summary>Two crotchets, then a minim held on into the next bar.</summary>
        TwoCrotchetsMinimTied,
        /// <summary>A minim, then two crotchets.</summary>
        MinimTwoCrotchets,
        /// <summary>After a note held in from the bar before for a crotchet: a
        /// crotchet, then a minim.</summary>
        HeldCrotchetMinim,
        /// <summary>The same, the minim held on into the next bar.</summary>
        HeldCrotchetMinimTied,
        /// <summary>After a note held in for a minim: two crotchets.</summary>
        HeldThenTwoCrotchets,
        /// <summary>After a note held in for a crotchet: three crotchets.</summary>
        HeldThenThreeCrotchets,

        /// <summary>2026-11-28, an experiment on a switch (the style value "Written voices
        /// hold through chant notes", Texture profile; his "try them at random points and
        /// retract them if they did not work"): NO attack in this given note. The voice's
        /// note sounding at the given note's start, struck in an earlier given note, sounds
        /// on to its end. Offered by the search alone (never by a chooser), on a given note
        /// shorter than a minim, where that note can be held; tried in the search's random
        /// order beside the single note, and given up there when it does not fit.</summary>
        HeldThrough,

        /// <summary>After a note held in for a minim: one minim, which ends with the bar. Written
        /// where a plan prescribes it (a statement of a soggetto whose note is held over the bar
        /// line); after a rest the same bar is <see cref="RestThenNote"/>.</summary>
        HeldThenNote,
    }

    /// <summary>
    /// One note-slot a free voice writes: where it begins, which given note it
    /// sits in, and its metric weight within that given note.
    /// <para><see cref="IsStrong"/> is the metric position the dissonance
    /// grammar reads (<c>CandidateContext.IsStrongPosition</c>). At
    /// <see cref="SpeciesLevel.OneToOne"/> every slot is strong, which is the
    /// value the engine passed unconditionally before per-voice grids existed.</para>
    /// <para><see cref="RunsPastItsGivenNote"/> marks the fourth-species tie: the
    /// note is meant to sound on into the next given note rather than stop with
    /// its own. It is honoured only where the next given note begins exactly
    /// where this one ends — the given voice is a chant cantus firmus and
    /// carries rests, and a tie across a rest is not a tie.</para>
    /// </summary>
    public sealed record VoiceRhythmSlot(
        long Start, int GivenIndex, bool IsStrong, bool RunsPastItsGivenNote = false);

    /// <summary>Picks the rhythm shape for each given note of a florid voice
    /// (ruling C10-11). Implementations must be PURE functions of their inputs —
    /// the grid is part of the seed-determinism contract.</summary>
    public interface IFloridShapeChooser
    {
        /// <summary>The shape for one given note — the pre-C27 form, where the
        /// chooser DECIDES. Still the deciding form for the organum callers'
        /// grids; the joint engine now asks <see cref="WeightedShapes"/>
        /// instead and decides in the search (ruling C27 Phase 2a).</summary>
        /// <param name="givenIndex">Which given note, 0-based.</param>
        /// <param name="givenCount">How many given notes in all.</param>
        /// <param name="isPhraseLast">Whether this given note ends its phrase —
        /// the cadence position.</param>
        /// <param name="isPhrasePenultimate">Whether the next given note ends
        /// the phrase.</param>
        /// <param name="previous">The shapes already chosen for the given notes
        /// before this one, in order.</param>
        /// <param name="seed">The piece's seed; the same inputs must always give
        /// the same shape.</param>
        /// <param name="givenLengthChronons">Ruling C54 (2026-08-18, ISS-152):
        /// the given note's SOUNDING length, so a chooser can admit division
        /// shapes by slot value class. Null — the default — means unknown, and
        /// a chooser filters nothing, so every older caller keeps its exact
        /// output.</param>
        /// <param name="previousLengthChronons">C85 Phase 2a: the sounding
        /// lengths of the given notes behind <paramref name="previous"/>, one
        /// per entry in the same order, so the run ladder can tell which of
        /// the shapes already chosen produced SHORT notes. Null — the default
        /// — disables the ladder and keeps every older caller's exact
        /// output.</param>
        /// <param name="phrasePosition">C85 Phase 2a: this given note's
        /// position within its phrase's given notes, 0 (first) to 1 (last),
        /// so the ladder can place run starts by the measured segment-third
        /// shares. Null — the default — applies no placement scaling.</param>
        /// <param name="handoffGapSlots">C85 Phase 4a: the gap between
        /// ANOTHER voice's decided run end and this given note's start,
        /// measured in that run's own short-note slots — 0 is the seamless
        /// tranche, 1 or 2 the delayed tranche (C84.2: at most twice the
        /// run's note duration). Null — the default — means no decided run
        /// end stands within reach, and no handoff scaling applies; a
        /// per-voice caller with no cross-voice sight (the organum grids)
        /// passes nothing and keeps its exact output.</param>
        /// <param name="runIntentScale">Ruling C89: non-null when the plan's
        /// run-chain intent names this given note in this voice — the style
        /// chooser scales quick INITIATION by its profile's
        /// IntentInitiationScale times this value (1 = the plain intent; the
        /// D285 strengthened retry passes more). Null — the default — means
        /// no intent here, and every pre-C89 caller is byte-identical.</param>
        GivenNoteRhythm Choose(
            int givenIndex, int givenCount, bool isPhraseLast, bool isPhrasePenultimate,
            IReadOnlyList<GivenNoteRhythm> previous, long seed,
            long? givenLengthChronons = null,
            IReadOnlyList<long?>? previousLengthChronons = null,
            double? phrasePosition = null,
            int? handoffGapSlots = null,
            double? runIntentScale = null);

        /// <summary>Ruling C27 Phase 2a: the WEIGHTED shape candidates at one
        /// given note — the chooser stops deciding and starts pricing. The
        /// joint engine orders these by a deterministic weighted draw (its own
        /// salted jitter), so the FIRST candidate is distributed exactly as
        /// <see cref="Choose"/> drew, and a first choice the pitch search
        /// refuses falls to the next instead of dead-ending the run. A shape
        /// absent from the list, or carrying weight 0, is excluded. Must be a
        /// PURE function of its inputs.</summary>
        IReadOnlyList<(GivenNoteRhythm Shape, int Weight)> WeightedShapes(
            int givenIndex, int givenCount, bool isPhraseLast, bool isPhrasePenultimate,
            IReadOnlyList<GivenNoteRhythm> previous,
            long? givenLengthChronons = null,
            IReadOnlyList<long?>? previousLengthChronons = null,
            double? phrasePosition = null,
            int? handoffGapSlots = null,
            double? runIntentScale = null);

        /// <summary>The same answer as <see cref="WeightedShapes"/>, written into
        /// <paramref name="into"/> (emptied first) instead of a new list: the
        /// joint engine asks at every figure decision and keeps one list for the
        /// answer (2026-11-06). A chooser that does not override this builds its
        /// list as before and copies it.</summary>
        void WeightedShapesInto(
            List<(GivenNoteRhythm Shape, int Weight)> into,
            int givenIndex, int givenCount, bool isPhraseLast, bool isPhrasePenultimate,
            IReadOnlyList<GivenNoteRhythm> previous,
            long? givenLengthChronons = null,
            IReadOnlyList<long?>? previousLengthChronons = null,
            double? phrasePosition = null,
            int? handoffGapSlots = null,
            double? runIntentScale = null)
        {
            into.Clear();
            into.AddRange(WeightedShapes(
                givenIndex, givenCount, isPhraseLast, isPhrasePenultimate, previous,
                givenLengthChronons, previousLengthChronons, phrasePosition,
                handoffGapSlots, runIntentScale));
        }
    }

    public static class VoiceRhythmGrid
    {
        /// <summary>The attack offsets of one shape, as fractions of the given
        /// note's SOUNDING length (its rest is not divided), with the metric
        /// weight of each. In the four-note division the first and third
        /// attacks are the strong ones, as classical practice has it.
        /// PUBLIC since C27 Phase 2a: the joint engine builds its superset
        /// attack lattice and its per-(given, figure) tables from this same
        /// table, so the two can never disagree about where a shape attacks.</summary>
        public static (int Numerator, int Denominator, bool IsStrong)[] AttacksOf(GivenNoteRhythm shape)
            => shape switch
            {
                GivenNoteRhythm.SingleNote => SingleNoteAttacks,
                GivenNoteRhythm.TwoNotes => TwoNotesAttacks,
                GivenNoteRhythm.ThreeNotes => ThreeNotesAttacks,
                GivenNoteRhythm.FourNotes => FourNotesAttacks,
                // The attack itself falls on the weak half; the strong position
                // it creates is the HELD pitch at the next given note's column.
                GivenNoteRhythm.SuspensionAttack => WeakHalfAttack,
                // The sung preparation (C27 Phase 1): metrically the two-minim
                // division; the tie of its second attack comes from the
                // ties-over rule below, exactly as the fourth-species shape's.
                GivenNoteRhythm.TwoNotesTied => TwoNotesAttacks,
                // The close re-entry (C48): the fourth-species attack geometry
                // — silent first half, weak-half attack — with no tie; the
                // tone holds to its given note's end and stops.
                GivenNoteRhythm.RestThenNote => WeakHalfAttack,
                // C130 first stage (test program only): the census's bar rhythms.
                GivenNoteRhythm.SingleNoteTied => SingleNoteAttacks,
                GivenNoteRhythm.DottedMinimCrotchet => DottedMinimCrotchetAttacks,
                GivenNoteRhythm.TwoCrotchetsMinim => TwoCrotchetsMinimAttacks,
                GivenNoteRhythm.TwoCrotchetsMinimTied => TwoCrotchetsMinimAttacks,
                GivenNoteRhythm.MinimTwoCrotchets => MinimTwoCrotchetsAttacks,
                GivenNoteRhythm.HeldCrotchetMinim => HeldCrotchetMinimAttacks,
                GivenNoteRhythm.HeldCrotchetMinimTied => HeldCrotchetMinimAttacks,
                GivenNoteRhythm.HeldThenTwoCrotchets => HeldThenTwoCrotchetsAttacks,
                GivenNoteRhythm.HeldThenThreeCrotchets => HeldThenThreeCrotchetsAttacks,
                // 2026-11-28 experiment: the note before sounds on; nothing is struck.
                GivenNoteRhythm.HeldThrough => NoAttacks,
                GivenNoteRhythm.HeldThenNote => WeakHalfAttack,
                _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, "unknown rhythm shape"),
            };

        // One table per shape, made once (2026-11-05: each call made a new array, and the
        // engine asks for every shape's attacks at every given note of every voice). Every
        // reader walks or indexes the table; none writes into it.
        private static readonly (int, int, bool)[] SingleNoteAttacks = { (0, 1, true) };
        private static readonly (int, int, bool)[] TwoNotesAttacks = { (0, 2, true), (1, 2, false) };
        private static readonly (int, int, bool)[] ThreeNotesAttacks = { (0, 3, true), (1, 3, false), (2, 3, false) };
        private static readonly (int, int, bool)[] FourNotesAttacks = { (0, 4, true), (1, 4, false), (2, 4, true), (3, 4, false) };
        private static readonly (int, int, bool)[] WeakHalfAttack = { (1, 2, false) };
        // C130 first stage (test program only). Every place is a crotchet place of the
        // bar, which the four-note division already puts on the lattice, so these add no
        // column. Strong and weak as in the four-note division: the bar's start and
        // middle strong, the second and fourth crotchets weak.
        private static readonly (int, int, bool)[] DottedMinimCrotchetAttacks = { (0, 4, true), (3, 4, false) };
        private static readonly (int, int, bool)[] TwoCrotchetsMinimAttacks = { (0, 4, true), (1, 4, false), (2, 4, true) };
        private static readonly (int, int, bool)[] MinimTwoCrotchetsAttacks = { (0, 4, true), (2, 4, true), (3, 4, false) };
        private static readonly (int, int, bool)[] HeldCrotchetMinimAttacks = { (1, 4, false), (2, 4, true) };
        private static readonly (int, int, bool)[] HeldThenTwoCrotchetsAttacks = { (2, 4, true), (3, 4, false) };
        private static readonly (int, int, bool)[] HeldThenThreeCrotchetsAttacks = { (1, 4, false), (2, 4, true), (3, 4, false) };
        private static readonly (int, int, bool)[] NoAttacks = Array.Empty<(int, int, bool)>();

        /// <summary>Whether a shape's LAST attack is meant to tie over into the
        /// next given note (honoured only where the two abut — a tie across a
        /// rest is not a tie). The same predicate the slot builder below
        /// applies; public since C27 Phase 2a for the engine's figure tables.</summary>
        public static bool ShapeTiesOver(GivenNoteRhythm shape)
            => shape is GivenNoteRhythm.SuspensionAttack or GivenNoteRhythm.TwoNotesTied
                or GivenNoteRhythm.SingleNoteTied or GivenNoteRhythm.TwoCrotchetsMinimTied
                or GivenNoteRhythm.HeldCrotchetMinimTied;

        /// <summary>C130 first stage (test program only): the shapes that begin after
        /// the bar line and are written only where a note is held in from the bar
        /// before; with nothing held in they would begin with a crotchet rest, which
        /// Palestrina's bars all but never do.</summary>
        public static bool NeedsHeldIn(GivenNoteRhythm shape)
            => shape is GivenNoteRhythm.HeldCrotchetMinim or GivenNoteRhythm.HeldCrotchetMinimTied
                or GivenNoteRhythm.HeldThenTwoCrotchets or GivenNoteRhythm.HeldThenThreeCrotchets
                or GivenNoteRhythm.HeldThenNote;

        /// <summary>The fixed shape of the species that have one, or null for the
        /// florid mixture, which needs a chooser.</summary>
        public static GivenNoteRhythm? FixedShapeOf(SpeciesLevel species)
            => species switch
            {
                SpeciesLevel.OneToOne => GivenNoteRhythm.SingleNote,
                SpeciesLevel.TwoToOne => GivenNoteRhythm.TwoNotes,
                SpeciesLevel.ThreeToOne => GivenNoteRhythm.ThreeNotes,
                SpeciesLevel.FourToOne => GivenNoteRhythm.FourNotes,
                SpeciesLevel.Syncopated => GivenNoteRhythm.SuspensionAttack,
                SpeciesLevel.Florid => null,
                _ => throw new ArgumentOutOfRangeException(nameof(species), species, "unknown species"),
            };

        /// <summary>
        /// The slot list one free voice writes against the given notes.
        /// <paramref name="given"/> is the rhythm-bearing given voice's notes in
        /// time order; <paramref name="phraseOfGiven"/> gives each one's phrase,
        /// which the florid choosers read for the cadence rules.
        /// </summary>
        /// <param name="chooser">Required for <see cref="SpeciesLevel.Florid"/>,
        /// ignored otherwise (ruling C10-11: the fixed species have no chooser).</param>
        /// <param name="prescribedShapes">Shapes a cadence plan prescribes for
        /// named given notes (rulings C19/C20) — consulted before the species
        /// shape and the chooser alike, so a planned suspension's tie chain
        /// (SuspensionAttack, SuspensionAttack, SingleNote) is emitted exactly.
        /// Null or missing entries change nothing.</param>
        public static IReadOnlyList<VoiceRhythmSlot> Build(
            IReadOnlyList<(long Start, long Length)> given,
            SpeciesLevel species,
            IReadOnlyList<int>? phraseOfGiven = null,
            IFloridShapeChooser? chooser = null,
            long seed = 0,
            IReadOnlyDictionary<int, GivenNoteRhythm>? prescribedShapes = null)
        {
            if (given is null) throw new ArgumentNullException(nameof(given));

            var fixedShape = FixedShapeOf(species);
            if (fixedShape is null && chooser is null)
                throw new ArgumentNullException(nameof(chooser),
                    "the florid mixture needs a shape chooser (ruling C10-11)");

            var shapes = new List<GivenNoteRhythm>(given.Count);
            var shapeLengths = new List<long?>(given.Count);  // aligned with shapes (C85 2a)
            for (int g = 0; g < given.Count; g++)
            {
                if (prescribedShapes is not null
                    && prescribedShapes.TryGetValue(g, out var prescribed))
                { shapes.Add(prescribed); shapeLengths.Add(given[g].Length); continue; }
                if (fixedShape is GivenNoteRhythm only)
                { shapes.Add(only); shapeLengths.Add(given[g].Length); continue; }

                bool last = phraseOfGiven is null
                    ? g == given.Count - 1
                    : g == given.Count - 1 || phraseOfGiven[g + 1] != phraseOfGiven[g];
                bool penult = g + 1 < given.Count
                    && (phraseOfGiven is null
                        ? g + 2 >= given.Count
                        : phraseOfGiven[g + 1] == phraseOfGiven[g]
                          && (g + 2 >= given.Count || phraseOfGiven[g + 2] != phraseOfGiven[g]));
                // C85 2a: the given note's place within its phrase, 0..1 over
                // that phrase's given notes, for the ladder's placement shares.
                double? phrasePos = null;
                if (phraseOfGiven is not null)
                {
                    int p0 = g, p1 = g;
                    while (p0 > 0 && phraseOfGiven[p0 - 1] == phraseOfGiven[g]) p0--;
                    while (p1 + 1 < given.Count && phraseOfGiven[p1 + 1] == phraseOfGiven[g]) p1++;
                    phrasePos = p1 == p0 ? 0.0 : (g - p0) / (double)(p1 - p0);
                }
                shapes.Add(chooser!.Choose(g, given.Count, last, penult, shapes, seed,
                    given[g].Length, shapeLengths, phrasePos));
                shapeLengths.Add(given[g].Length);
            }

            var slots = new List<VoiceRhythmSlot>(given.Count);
            for (int g = 0; g < given.Count; g++)
            {
                var attacks = AttacksOf(shapes[g]);
                // A tie is honoured only where the next given note begins
                // exactly where this one ends; over a rest the note simply
                // stops, because the free voices breathe with the given voice.
                bool abuts = g + 1 < given.Count
                    && given[g].Start + given[g].Length == given[g + 1].Start;
                for (int a = 0; a < attacks.Length; a++)
                {
                    var (num, den, strong) = attacks[a];
                    long start = given[g].Start + given[g].Length * num / den;
                    bool tiesOver = a == attacks.Length - 1
                        && ShapeTiesOver(shapes[g])
                        && abuts;
                    slots.Add(new VoiceRhythmSlot(start, g, strong, tiesOver));
                }
            }
            return slots;
        }
    }
}
