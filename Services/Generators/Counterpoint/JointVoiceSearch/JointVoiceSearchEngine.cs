using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // ─────────────────────────────────────────────────────────────────────────
    // The joint-voice-search backtracking counterpoint engine (RULINGS C9, ISS-119
    // cause 1). NAMED MultiGivenEngine ("the multi-given engine") until
    // 2026-07-28 — the C9 records, ISSUES history, and older Inspector logs use
    // that name; renamed at the user's order for an explanatory one (C9-33). It
    // searches for all the free voices' notes JOINTLY, against any number of
    // GIVEN (fixed) voices. Replaces the Option B independent-voice runs for
    // multi-voice 1:1 textures: every note is judged against the fixed voices
    // plus every previously composed voice.
    //
    // Shape of the search (the ruled design):
    // - Slots by register: topmost = soprano, bottommost = bass, rest inner; a
    //   fixed voice occupies its slot (C9-9).
    // - Phases: soprano first (linear), then bass, then the inner voices
    //   together — column-synchronous, opportunistically interleaved
    //   (most-constrained-first, C9-5/8). A committed phase joins the given
    //   layer for the phases after it (cumulative constraints, C9-4). The
    //   outer voices are always COMPLETED before the inner phase starts
    //   (C9-32).
    // - Automatic outer revision (C9-30/31, 2026-07-28; the C9-13 supervision
    //   gate is REMOVED): when linear construction of an outer voice fails —
    //   or the inner phase fails against the committed outers — the outer
    //   voices are discarded and REBUILT BY INTERLEAVED CONSTRUCTION (the
    //   inner-phase process applied to the outer slots) under a varied jitter
    //   salt, up to MaxOuterBuildAttempts constructions per run. Salt 0 is the
    //   linear construction, so runs that never fail are byte-identical to the
    //   pre-C9-31 engine.
    // - Acceptance is two-tiered (C9-16): note-level categorical — a
    //   violation-class treatment charge on a vs-lowest pair refuses the
    //   candidate, and the whole-sonority tension test applies (C9-20/25);
    //   span-level numeric — a per-phrase cost accumulator against the
    //   style-supplied budget (value unruled; disabled and logged).
    // - Pair-role legality (C9-12): pairs involving the lowest-sounding JUDGED
    //   voice go through the Renaissance-table grammar (fourth dissonant);
    //   pairs between upper voices through the medieval-table grammar (fourth
    //   consonant). The device grammar itself is shared. The drone is exempt
    //   from pair judging (C9-27) — it sounds only in the sonority measurement.
    // - Backtracking is a decision trail bounded by the seam budget (C9-10):
    //   the floor is the first onset of phrase(highWater − budget), measured
    //   from the deepest onset the search has reached (monotone reading — the
    //   only form with a clean termination story). Exhaustion → a dead end the
    //   caller surfaces per C9-14/19/26.
    // - Deterministic: same request, same result. Tie-breaks use a pure hash
    //   (no Random stream, so revisits cannot change earlier outcomes).
    //
    // Pure: no UI, no blackboard, no asset I/O. The sonority oracle arrives as
    // plain delegates (SonorityPolicy) and must itself be pure.
    // ─────────────────────────────────────────────────────────────────────────

    public sealed partial class JointVoiceSearchEngine
    {
        // A treatment charge at or above this base penalty is violation-class
        // (the grammar's ViolationCost = 1.0; licenses cost 0.05–0.5) — the
        // note-level categorical refusal of ruling C9-16.
        private const double ViolationClassThreshold = DissonanceRefusalRules.ViolationClassThreshold;

        private readonly SonorityPolicy _sonority;
        // ISS-141 Phase 2 (2026-08-08): not readonly — Resume() raises MaxSteps
        // in place. A resumed run is still fully deterministic: the raised
        // value is recorded with the piece exactly as the seed is (C30/C31),
        // never taken from a clock or any other non-deterministic source.
        private EngineLimits _limits;
        private readonly GrammarParser _lowestParser;
        private readonly ModalRuleset _lowestRuleset;
        private readonly ModalRuleset _upperRuleset;
        // Search Replay: pure observation of the work points; a recorder never
        // feeds anything back, so it cannot change a decision (seed determinism).
        private readonly SearchTraceRecorder? _recorder;
        // Ruling C43: the run's wall-clock allotment. Consulted at the same
        // point the step budget is; null = no time governance (tests, sweeps).
        // It never alters a decision — it can only end the run — so seed
        // determinism holds for every run allowed to complete.
        private readonly SearchTimeGovernor? _timeGovernor;
        // ISS-141 Phase 2: the last phase's context, stashed ONLY when it hit
        // StepBudgetExhausted AND it was the deterministic TAIL of Solve()'s
        // phase sequence — nothing would have run after it on success, so
        // resuming it and having it succeed needs no restructuring of Solve()'s
        // own rebuild-ladder/relaxation orchestration (a full-orchestration
        // resume was considered and rejected as too large a change to make
        // safely — his ruling, "less likely to break things"). Null whenever
        // resume is not available for the last dead end returned.
        private (int PhaseIndex, List<int> PhaseVoices, bool PriorComposed, PhaseState State)?
            _resumableStepBudgetPhase;

        /// <summary>Whether the last dead end this engine instance returned can
        /// be continued via <see cref="Resume"/>. False after a successful
        /// solve, after any other dead-end cause, or after a dead end that was
        /// not the tail of the phase sequence.</summary>
        public bool CanResume => _resumableStepBudgetPhase is not null;

        /// <summary>Continue the last StepBudgetExhausted dead end's own
        /// phase from exactly where it stopped — its decision trail, phrase
        /// placement counts, and every committed voice before it, all standing
        /// — under a raised step ceiling. Throws if <see cref="CanResume"/> is
        /// false. Returns a fresh success or dead end exactly as
        /// <see cref="Solve"/> would have, including re-stashing a new
        /// resumable context if THIS attempt also exhausts its (raised)
        /// ceiling.</summary>
        public JointVoiceSearchResult Resume(long raisedMaxSteps)
        {
            if (_resumableStepBudgetPhase is not { } resumable)
                throw new InvalidOperationException(
                    "Resume() called with no resumable StepBudgetExhausted dead end standing.");
            _resumableStepBudgetPhase = null;
            _limits = _limits with { MaxSteps = raisedMaxSteps };
            var run = RunPhaseLoop(
                resumable.PhaseIndex, resumable.PhaseVoices, resumable.PriorComposed, resumable.State);
            if (run.Dead is not null)
                return Fail(StashIfResumableTail(
                    run.Dead, resumable.PhaseIndex, resumable.PhaseVoices, resumable.PriorComposed, run.State), run.State);
            CommitPhase(run.State, resumable.PhaseIndex);
            _recorder?.Record(new RunEndedTraceEvent(
                Solved: true, DeadEndVoiceName: null, DeadEndOnsetIndex: null, Cause: null));
            var voices = new List<SolvedVoice>(_req.FreeSlots.Count);
            var resumeCadenceTags = BuildCadenceTagMap();
            var resumeImitationTags = BuildImitationTagMap();
            var resumeEntryTags = BuildImitationEntryMap();
            var resumeCadenceTritone = BuildCadenceTritoneSet();
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                var events = new List<VoiceEvent>(_columns.Length);
                for (int o = 0; o < _columns.Length; o++)
                {
                    if (!_startsHere[v][o]) continue;
                    var (role, provenance, annotation) = EmittedIdentity(v, o, resumeCadenceTags, resumeImitationTags, resumeEntryTags, resumeCadenceTritone);
                    events.Add(new VoiceEvent(_columns[o].Start, SlotLength(v, o), _committed[v][o]!.Value,
                        role, provenance, annotation));
                }
                voices.Add(new SolvedVoice(_req.FreeSlots[v], events,
                    _committedViolations[v] ?? new List<RuleViolation>()));
            }
            return new JointVoiceSearchSuccess(NoteRoles.CadenceNoteReader.Complete(voices, _req), BuildDiagnostics());
        }

        /// <summary>Stashes a StepBudgetExhausted dead end for <see cref="Resume"/>
        /// exactly when it is the TAIL of Solve()'s phase sequence — nothing
        /// runs after this phase on success. Called at every RunPhase call site
        /// in <see cref="Solve"/> immediately after the call; a no-op (returns
        /// the SAME dead end unchanged) for every other cause or position, so
        /// every existing dead-end path is untouched.</summary>
        private JointVoiceSearchDeadEnd StashIfResumableTail(
            JointVoiceSearchDeadEnd dead, int phaseIndex, List<int> phaseVoices, bool priorComposed,
            PhaseState state, bool isTailPhase = true)
        {
            if (isTailPhase && dead.Cause == DeadEndCause.StepBudgetExhausted)
                _resumableStepBudgetPhase = (phaseIndex, phaseVoices, priorComposed, state);
            return dead;
        }

        public JointVoiceSearchEngine(
            SonorityPolicy sonority,
            EngineLimits? limits = null,
            GrammarParser? lowestPairParser = null,
            GrammarParser? upperPairParser = null,
            SearchTraceRecorder? recorder = null,
            SearchTimeGovernor? timeGovernor = null)
        {
            _sonority = sonority ?? throw new ArgumentNullException(nameof(sonority));
            _limits = limits ?? new EngineLimits();
            _lowestParser = lowestPairParser ?? new GrammarParser(IntervalTables.Renaissance);
            _lowestRuleset = new ModalRuleset(_lowestParser);
            _upperRuleset = new ModalRuleset(upperPairParser ?? new GrammarParser(IntervalTables.Medieval));
            _recorder = recorder;
            _timeGovernor = timeGovernor;
        }

        // ── Precomputed grid ─────────────────────────────────────────────────

        /// <summary>One onset of the UNION grid: a point in time where the
        /// rhythm-bearing given voice or some free voice begins a note. Every
        /// sonority test happens at a column (C9-23). Before per-voice grids
        /// (C10, 2026-08-01) a column WAS a given note; now it carries the index
        /// of the given note it sits in, and the phrase flags are that given
        /// note's — the cadence rules mean the penultimate GIVEN note, not the
        /// penultimate subdivision of one. <paramref name="Length"/> is the
        /// distance to the next column (the last runs to the end of the piece),
        /// which at 1:1 is exactly the given note's length.</summary>
        private sealed record Column(
            long Start, long Length, int Phrase,
            bool IsPhraseFirst, bool IsPhraseLast, bool IsPhrasePenultimate,
            int GivenIndex);

        private JointVoiceSearchRequest _req = null!;
        private Column[] _columns = null!;
        // The tone each phrase's final given note carries (ruling C14): the
        // cadential window extension and close-on-final both read it.
        private int?[] _phraseFinalPitch = null!;
        // Ruling C183: whether C14.1's floor (the octave under a phrase's closing tone,
        // for the voices below) stands: only under a frame that sounds.
        private bool _floorUnderThePhraseFinal;
        // Phase 1 of ruling C30 (ISS-141, 2026-08-08): per-phrase, whether the
        // boundary BEFORE that phrase is a joint rest — every voice silent
        // across it — built in BuildGrid, consumed by FloorOnset.
        private bool[] _jointRestBoundary = null!;
        // Ruling C32 Phase B (2026-08-09): the statement-pricing layer's grid
        // facts, built in BuildGrid. Null scale or empty per-phrase figure
        // lists = no pricing (no vocabulary, or a mode without degree
        // arithmetic) — byte-identical to the pre-Phase-B build.
        private int[]? _figureScale;
        private Figures.MelodicFigure[][] _figuresByPhrase = null!;
        private bool[] _bodyZoneColumn = null!;
        // The pricing values [DESIGNER — Phase B drafts, tuned against the
        // corpus §12 band at the gate]: a discount per already-matched
        // interval for CONTINUING a statement, and a further discount for
        // COMPLETING one. Discounts only reorder candidates that survived
        // every gate; nothing is bypassed.
        private const double FigureProgressDiscount = 10.0;
        private const double FigureCompletionDiscount = 40.0;

        /// <summary>A probe hook (the parallel-imperfect chain probe,
        /// 2026-10-26): true turns the C32 Phase B pitch statement discount
        /// off, so a measurement can test what the discount does to the lines
        /// without changing any production behavior. Every production caller
        /// leaves it false. InternalsVisibleTo gives Zylafaun.Tests access.</summary>
        internal static bool ProbeDisableFigureStatementPricing;

        /// <summary>A probe hook (the same probe): when set, every candidate
        /// pitch the enumeration ranks is reported with its base rank and the
        /// parts that made it — each judged pair's total with the rule ids it
        /// charged, and each engine-level term by name. Per THREAD, so pieces
        /// composed side by side keep their reports apart. Pure observation:
        /// the ranks are computed exactly as without it. Null in production.</summary>
        [ThreadStatic]
        internal static Action<int, int, int, double, List<(double Amount, string Rules)>>? ProbeCandidateScored;

        /// <summary>A probe hook (the same probe): the order the free voices
        /// are written in. 0 (production) = the soprano complete, then the
        /// bass complete, then the inner voices together (C9-5/8/32). 1 = the
        /// outer pair built interleaved from the first attempt (the C9-31
        /// rebuild's construction), then the inner voices. 2 = every free
        /// voice in one column-synchronous phase. 3 = the soprano complete,
        /// then every other free voice (the bass included) in one
        /// column-synchronous phase. Measurement only; nothing in production
        /// sets it.</summary>
        internal static int ProbePhaseShape;
        /// <summary>A probe hook (2026-11-07, the all-together diagnosis): with
        /// no outer voices to revise (shape 2), a failed phase is final after
        /// one try; the staged order gets the rebuild ladder's fresh tries.
        /// true = the all-together phase retries too, each try under a new
        /// jitter salt with the plans' abandonment reset, up to the same
        /// attempt count. Measurement only; nothing in production sets it.</summary>
        internal static bool ProbeJointRetries;
        /// <summary>A probe hook (the same diagnosis): the per-phrase placement
        /// budget multiplied by this (1 = production).</summary>
        internal static double ProbePhraseBudgetScale = 1.0;
        /// <summary>A probe hook (C135 first amendment, 2026-11-21): in place of
        /// <see cref="EngineLimits.PlacementsPerPhraseUpToBars"/> when set; 0 = every
        /// phrase the same work allowance, the state before the amendment. Null =
        /// production, the limits' own value.</summary>
        internal static double? ProbePlacementsPerPhraseUpToBars;

        /// <summary>C135 first amendment: the multiplier of one phrase's work
        /// allowance — 1 for a phrase of up to the limits' length, its length over
        /// that length for a longer one.</summary>
        private double PhraseLengthBudgetFactor(int phrase)
        {
            if (phrase < 0 || phrase >= _req.Phrases.Count) return 1.0;
            var (start, end) = _req.Phrases[phrase];
            return PhraseLengthAllowanceFactor(start, end,
                ProbePlacementsPerPhraseUpToBars ?? _limits.PlacementsPerPhraseUpToBars);
        }

        /// <summary>C135 first amendment: a phrase from <paramref name="start"/> to
        /// <paramref name="end"/> (chronons) is allowed its length in bars over
        /// <paramref name="upToBars"/> times the work of a phrase of that length,
        /// never less than once; <paramref name="upToBars"/> 0 or below = once.</summary>
        internal static double PhraseLengthAllowanceFactor(ulong start, ulong end, double upToBars)
        {
            if (upToBars <= 0 || end <= start) return 1.0;
            double bars = (double)(end - start) / Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            return Math.Max(1.0, bars / upToBars);
        }
        /// <summary>A probe hook (the same diagnosis): the attempt count when
        /// above 0 (0 = production, the larger of the limit and twice the
        /// free voices).</summary>
        internal static int ProbeMaxAttempts;

        /// <summary>AUDITION ONLY (2026-11-07, his "run it so I can check out
        /// where it is"): an app copy started with the environment variable
        /// ZYLAFAUN_ALL_VOICES_TOGETHER=1 writes every free voice together
        /// (shape 2) with 24 short fresh tries (half the per-phrase budget) —
        /// the probe's best measured setting. Without the variable nothing
        /// changes. To be removed or ruled on after his audition.
        /// ZYLAFAUN_SOPRANO_FIRST=1 (2026-11-07, his "yes" to hearing it): the
        /// soprano written whole, then every other free voice together (shape 3),
        /// and the inner voice above a sounding cantus firmus may take the
        /// cantus's pitch at an attack only where it is its only legal note, at
        /// 60% of its decisions (measured in Cantus Firmus mode: its unison with
        /// the cantus 7.9% → 4.5%, Palestrina 4.6%). The first variable wins
        /// when both are set.</summary>
        static JointVoiceSearchEngine()
        {
            if (Environment.GetEnvironmentVariable("ZYLAFAUN_ALL_VOICES_TOGETHER") == "1")
            {
                ProbePhaseShape = 2;
                ProbeJointRetries = true;
                ProbeMaxAttempts = 24;
                ProbePhraseBudgetScale = 0.5;
            }
            else if (Environment.GetEnvironmentVariable("ZYLAFAUN_SOPRANO_FIRST") == "1")
            {
                ProbePhaseShape = 3;
                ProbeInnerCantusUnisonRefused = true;
                ProbeInnerCantusUnisonOnlyIfForced = true;
                ProbeInnerCantusUnisonRefuseShare = 0.6;
            }
        }
        // The FIGURE-CHOICE half of the same pressure (added the same day the
        // first gate measured ~0% saturation with pitch pricing alone: a
        // statement needs its DURATIONS to align, and the rhythm decisions
        // knew nothing of the vocabulary — pitch discounts only fire after an
        // accidental rhythmic start). Per figure-rhythm tone a shape's
        // durations would realize, against the chooser's −log(u)/weight
        // draw ranks. [DESIGNER]
        private const double FigureShapeStatementDiscount = 7.5;
        /// <summary>Probe (2026-11-15, his "trace why they move mostly in crotchets"; test
        /// program only): another value for the discount above; null = the constant. Per
        /// thread; null in production.</summary>
        [ThreadStatic] internal static double? ProbeFigureShapeStatementDiscount;
        // ── C57 (2026-08-19): sonority-repetition pricing — the audit's
        // F-major/G-minor oscillation cure. Corpus grounding
        // (SONORITY_SEQUENCE_ANALYSIS.md, 1319 movements): period-2
        // alternation chains at 2 repetitions are common (2,312/24,648),
        // 3 rare (115), 4+ vanishing (13); a third consecutive statement
        // of one class marks 2.2% of entries; a voice restating its own
        // 3–5-tone figure exactly, at once, occurs ~0.1/1000 notes and a
        // THIRD statement occurs once in the corpus. The weights are
        // [DESIGNER] knobs. C57 FIRST AMENDMENT (2026-08-19, his revision
        // at the seed -8191508733498959015 audit): the statistics applied
        // blindly — ONE repetition (A–B–A) free, two priced, three priced
        // harder (the per-entry price escalating), FOUR REFUSED (the
        // corpus cliff: 10 four-repetition chains in 24,648). Context
        // conditioning is deliberately deferred (ISS-179).
        private const int FreeOscillationEntries = 3;        // A–B–A = 1 repetition, free
        private const double OscillationExcessPrice = 60.0;  // per entry beyond the free run
        private const int ForbiddenOscillationEntries = 8;   // 4 repetitions: refused outright
        private const int FreeSameClassStatements = 2;       // one class struck twice, free
        private const double SameClassExcessPrice = 15.0;    // per statement beyond
        private const double ExactRestatementPrice = 40.0;   // completing an immediate exact self-restatement
        private const double ExactTripleStatementPrice = 120.0; // completing a third consecutive statement
        // The lower pitch class of each chromatic (re-inflection) pair the
        // piece can sound (ruling C16/C18.4) — built in BuildGrid.
        private HashSet<int> _chromaticPairLows = new();
        /// <summary>Ruling C204 first amendment: the planned tones of the chromatic turns
        /// (free slot, given note, pitch); null where the plans hold none.</summary>
        private HashSet<(int Slot, int Given, int Pitch)>? _chromaticTurnTones;
        // ── The cadence plans (rulings C19/C20) ──
        // A pinned tone per (free slot, column) where a plan prescribes one;
        // which phrases carry a plan; which (voice, phrase) plans have been
        // ABANDONED (2026-08-04, the four-voice build: abandonment is PER
        // VOICE, like the imitation valve — dropping the whole phrase's plan
        // because one voice's pin stuck destroyed the coordination the other
        // roles depended on: the planned C# stood over a freely-wandering
        // bass, a compound tritone the inner voices cornered on); and the
        // per-decision failure counts that trigger abandonment.
        private int?[][] _pinnedPitch = null!;
        // Ruling C123: [slot][col] the kept music's pitch; null (the table or a
        // slot's row) = nothing kept there.
        private int?[]?[]? _keptPitch;
        // Ruling C124: the kept music is approved — its notes are placed without
        // judgment and its figures' tie extensions are not re-checked.
        private bool[]?[]? _keptFixedCol;       // [slot][col]: the kept note here is approved or the user's own
        private HashSet<int>?[] _userRest = Array.Empty<HashSet<int>?>();   // [slot]: given notes the user's notes take (C124 2nd)
        private bool[]?[]? _keptFigureForced;   // [slot][given]: the kept figure here is approved or holds a user's note
        // Ruling C171 (2026-12-05): the kept music's bars that were written note by note
        // (KeptVoice.NoteMode). Such a bar takes no bar rhythm; it is written note by note
        // again, and each kept note struck in it takes its own length and no other.
        private bool[]?[]? _keptNoteMode;       // [slot][given]: the kept music wrote this bar note by note
        private int[]?[]? _keptNoteCrotchets;   // [slot][col]: the kept note struck here in such a bar, in crotchets (0 = none)
        private readonly (int Crotchets, double Weight)[] _keptLengthAlone = new (int, double)[1];

        /// <summary>C124: whether the kept note of this voice at this column is fixed
        /// — approved music, or a note the user set by hand (first amendment).</summary>
        private bool KeptFixedAt(int slot, int col) => _keptFixedCol?[slot]?[col] == true;
        private bool[] _phrasePlanned = null!;
        // [slot][zone]: a zone is a phrase (the phrase's cadence plan) or, from the phrase
        // count on, one close planned at a line ending (ruling C179), given up apart.
        private bool[][] _planAbandoned = null!;
        private bool[][] _planBinding = null!;     // [slot][zone] — ruling C150: a plan given up only at the higher limit
        private bool[][] _planYielding = null!;    // [slot][zone] — ruling C188: a formula's part for another voice, given up at the lower limit
        // Ruling C179: [slot][given] the zone of the line-ending close that plans this
        // voice's tone or rhythm there, -1 where none; null = the request holds none.
        private int[]?[]? _lineCloseZoneAt;
        private Dictionary<Cadences.CadencePlanEntry, int>? _lineCloseZoneOf;

        /// <summary>Ruling C179: the plan zone a pinned tone of this voice at this column
        /// belongs to: its line-ending close's own, or the column's phrase.</summary>
        private int PlanZoneAt(int slot, int col)
        {
            if (_lineCloseZoneAt?[slot] is { } zones && _columns[col].GivenIndex is >= 0 and int g
                && g < zones.Length && zones[g] >= 0) return zones[g];
            return _columns[col].Phrase;
        }

        /// <summary>Ruling C179: the plan zone of a cadence plan: a line-ending close's own,
        /// or the plan's phrase.</summary>
        private int PlanZoneOf(Cadences.CadencePlanEntry entry)
            => entry.LineEnding && _lineCloseZoneOf is { } zones && zones.TryGetValue(entry, out int zone) ? zone : entry.Phrase;
        private byte[][] _deviceOf = null!;        // [slot][col] — D124 device tag of the last placement there
        private readonly Dictionary<(int Slot, int Col), int> _pinFailures = new();
        // Ruling C179: per (voice, column), the arrivals at a decision that a close planned
        // at a line ending left with no note.
        private readonly Dictionary<(int Slot, int Col), int> _lineCloseGateFailures = new();
        /// <summary>Ruling C179: a close planned at a line ending is given up after this many
        /// arrivals at one decision of another voice (or of its own voice, before a planned
        /// tone) that it left with no note. [DESIGNER] Half the limit of a planned tone's
        /// own refusals: the voices generated first are not to be held up by it.</summary>
        private const int LineCloseGateFailureLimit = 6;
        /// <summary>A pinned decision abandons its phrase's plan after this
        /// many refused arrivals ([DESIGNER] safety valve — prev-dependent
        /// refusals are normally resolved by backtracking well before it).</summary>
        private const int PinFailureLimit = 8;
        /// <summary>The same for a planned tone of a point of imitation: 0 = <see cref="PinFailureLimit"/>. Per thread.</summary>
        [ThreadStatic] internal static int ProbeEntryPinFailureLimit;
        /// <summary>Test tap, normally null: each entry of imitation given up, with the reason. Per thread.</summary>
        [ThreadStatic] internal static Action<string>? ProbeEntryLost;
        /// <summary>Test tap, normally null (the tracing of the lost imitation, 2026-12-29): each time
        /// the voices cannot get past a place, what the search did there: what|the place in
        /// crotchets|its phrase|the voice that was stuck|the statement given up, where one was (its
        /// voice and first place in crotchets). Per thread.</summary>
        [ThreadStatic] internal static Action<string>? ProbeRelief;
        /// <summary>Ruling C150 (2026-11-21): the count of refused arrivals at which a
        /// BINDING plan's tone is given up (<c>CadenceVoicePlan.Binding</c>: the voice
        /// taking the major third of the piece's last sonority under the procedure
        /// MajorThirdFirst). [DESIGNER] 64 times the usual limit; measured against the
        /// usual limit on Phrygian seeds 1 to 72, see the ruling.</summary>
        private const int BindingPinFailureLimit = 512;
        /// <summary>Test switch (ruling C150): stands in place of
        /// <see cref="BindingPinFailureLimit"/>. Zero = the built value.</summary>
        internal static int ProbeBindingPinFailureLimit;
        /// <summary>Ruling C188 (2026-12-14): the count of refused arrivals at which a tone of a
        /// YIELDING plan part is given up (<c>CadenceVoicePlan.Yielding</c>: a cadence formula's
        /// part for a voice that is neither the rising voice nor the lowest). [DESIGNER] A
        /// quarter of the usual limit. Since the seventh amendment such a part holds required
        /// tones and no fixed tone in the cadence's two bars, so this limit governs only a
        /// fixed tone the cadence's own plan gave the voice in an earlier bar.</summary>
        internal static int YieldingPinFailureLimit = 2;
        /// <summary>Ruling C188 seventh amendment: the count of arrivals at the note BEFORE a
        /// fixed tone of a cadence that holds a formula (the rising voice's, the lowest
        /// voice's) that found no note leading to it, at which that voice's part of the
        /// cadence is given up. [DESIGNER] 48, measured on sets of 96 pieces (formula
        /// cadences that keep every part / pieces written): 6: 46% / 94; 48: 51% / 94;
        /// 100: 56% / 83; 200: 69% / 72 (the higher counts cost the search its time).</summary>
        internal static int FormulaToneUnreachableLimit = 48;
        /// <summary>Test switch (ruling C188; not per thread): for a cadence that holds a
        /// formula the voices are generated as for any other cadence: the note before a
        /// fixed or required tone is not judged by whether that tone can follow it, and
        /// the voices generated first read the fixed tones bar by bar, not at their own
        /// times.</summary>
        internal static bool ProbeFormulaLookAheadOff;
        // Ruling C188 seventh amendment: the tones the cadence plans require of a voice for
        // a stretch of time (CadenceVoicePlan.RequiredTones), by voice, in order of their
        // start; Zone = the plan's phrase. Null where the request holds none.
        private (long Start, long End, int Pitch, int Zone, long HeldThrough, bool AnyOctave, int Above, bool HeldInto)[]?[]? _requiredTones;
        // [phrase]: the phrase's cadence plan requires tones of some voice (it holds a
        // cadence formula); null where the request holds none.
        private bool[]? _formulaPhrase;
        private readonly Dictionary<(int Slot, int Zone), int> _requiredToneFailures = new();
        /// <summary>Ruling C188 seventh amendment: the count of arrivals, at the decisions of
        /// one voice inside one cadence's required tones, that found no note, at which that
        /// voice's part is given up (its notes there free again, the other voices' parts of
        /// the cadence standing). [DESIGNER] 24, three times the limit of a pinned tone, the
        /// count being kept for the voice's whole part of the cadence and not for one
        /// place; measured with <see cref="FormulaToneUnreachableLimit"/> (8 with 6: 43% of
        /// the formula cadences keep every part; 24 with 48: 51%; 48 with 100: 56%, 83 of
        /// 96 pieces written; 100 with 200: 69%, 72 pieces).</summary>
        internal static int RequiredToneFailureLimit = 24;

        // Set by the enumeration where a required tone was itself refused: the plan's
        // zone (-1 = none since the caller cleared it), and what refused it, for the tap.
        private int _requiredRefusedZone = -1;
        private string _requiredRefusedWhy = "";

        /// <summary>The candidates of one decision: note by note in a bar written so, else
        /// under the bar's rhythm. Ruling C188 seventh amendment: a decision left with no note
        /// at all, at which a tone a cadence plan requires of the voice was refused, is
        /// counted against that voice's part of the cadence; at the limit the part is given
        /// up (the voice's notes there free again, the other voices' parts standing) and
        /// the decision is enumerated again without it.</summary>
        private List<(int Pitch, double Rank)> EnumerateDecision(
            PhaseState st, int local, int col, out bool obligationBlocked, out int offered,
            List<(int Pitch, double Rank)> own, List<RefusedPitch>? refusalDetail)
        {
            int slot = st.Voices[local];
            while (true)
            {
                _requiredRefusedZone = -1;
                var candidates = InNoteMode(slot, _columns[col].GivenIndex)
                    ? EnumerateNotes(st, local, col, out obligationBlocked, out offered, own, refusalDetail)
                    : Enumerate(st, local, col, out obligationBlocked, out offered, own, refusalDetail);
                // Test tap (2026-12-14): a decision left with no note while a voice holds a
                // planned note over the arrival of this bar, the bar before or the bar after.
                if (candidates.Count == 0 && ProbeHeldOverTheArrival is { } standTap)
                {
                    int deadBar = _columns[col].GivenIndex;
                    string Kind(int s) => _registerRank[s] == 0 ? "the top voice" : _registerRank[s] == MaxRegisterRank() ? "the lowest voice" : "an inner voice";
                    for (int ga = Math.Max(deadBar - 1, 1); ga <= Math.Min(deadBar + 1, _givenCount - 1); ga++)
                        for (int s = 0; s < _req.FreeSlots.Count; s++)
                        {
                            if (!_dyn[s] || HeldOverTheArrivalCrotchets(s, ga) <= 0) continue;
                            int first = _firstColumnOfGiven[ga];
                            int began = SoundingStartOf(s, first);
                            if (began < 0 || began >= first || began > col
                                || _columns[began].Start + SlotLength(s, began) <= _columns[first].Start) continue;
                            standTap($"WHILE A NOTE IS HELD over the arrival by {Kind(s)}: no note for {(s == slot ? "the same voice" : Kind(slot))}, {deadBar - ga} bars from the arrival's bar, crotchet place {CrotchetPlaceOf(col)}"
                                + (obligationBlocked ? " (it owes a resolution)" : "") + (_requiredRefusedZone >= 0 ? " (a required note refused)" : ""));
                        }
                }
                if (candidates.Count > 0 || _requiredRefusedZone < 0) return candidates;
                var key = (slot, _requiredRefusedZone);
                int fails = _requiredToneFailures.TryGetValue(key, out int before) ? before + 1 : 1;
                _requiredToneFailures[key] = fails;
                if (fails < RequiredToneFailureLimit) return candidates;
                _requiredToneFailures.Remove(key);
                _planAbandoned[slot][key.Item2] = true;
                Count("required-tone-part-given-up");
                ProbeFormulaPinRefusals?.Invoke(_requiredRefusedWhy);
                if (ProbeHeldOverTheArrival is { } gaveUpTap && _requiredTones?[slot] is { } gaveUpTones && gaveUpTones.Any(t => t.HeldInto && t.Zone == key.Item2))
                    gaveUpTap("A PART WITH A HELD NOTE GIVEN UP, the last cause: " + _requiredRefusedWhy);
            }
        }

        /// <summary>Whether <paramref name="pitch"/> is the tone a stretch requires: its
        /// pitch, or, required by its note name, any octave of it above its bound.</summary>
        private static bool ToneAllows(
            in (long Start, long End, int Pitch, int Zone, long HeldThrough, bool AnyOctave, int Above, bool HeldInto) rt, int pitch)
            => rt.AnyOctave ? pitch > rt.Above && pitch != int.MinValue && (pitch - rt.Pitch) % 12 == 0 : pitch == rt.Pitch;

        /// <summary>Ruling C188 seventh amendment: whether a note of this voice on
        /// <paramref name="pitch"/>, sounding from <paramref name="from"/> up to
        /// <paramref name="to"/>, would sound in a stretch through which a plan still
        /// standing requires another tone of the voice.</summary>
        private bool BreaksRequiredTone(int slot, int pitch, long from, long to)
        {
            if (_requiredTones?[slot] is not { } spans) return false;
            foreach (var rt in spans)
            {
                if (rt.Start >= to) break;
                if (rt.End <= from || _planAbandoned[slot][rt.Zone]) continue;
                if (!ToneAllows(rt, pitch)) return true;
            }
            return false;
        }

        /// <summary>For the test taps of ruling C188: a refused tone told in one line: where
        /// it stands, in which voice, what refused it and, <paramref name="brief"/> false,
        /// its place in the bar, its length, the move onto it and what each other voice
        /// sounds against it.</summary>
        private string DescribeRefusedTone(int slot, int col, int tone, long length, List<RefusedPitch>? detail,
            int? ownPrev, List<Other> others, bool brief)
        {
            var colInfo = _columns[col];
            var line = new System.Text.StringBuilder();
            line.Append(colInfo.IsPhraseLast ? "at the arrival" : colInfo.IsPhrasePenultimate ? "under the sharpened note" : "elsewhere");
            line.Append(_registerRank[slot] == 0 ? ", top voice" : _registerRank[slot] == MaxRegisterRank() ? ", lowest voice" : ", inner voice");
            if (!brief)
                line.Append($", crotchet place {CrotchetPlaceOf(col)}, {length / ((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4)} crotchets");
            line.Append(": ");
            // (tone = int.MinValue: a tone required by its note name; every octave tried is told.)
            line.Append(detail is null ? "?" : string.Join(", ", detail.Where(d => tone == int.MinValue || d.Pitch == tone).Select(d => d.Reason).Distinct().OrderBy(r => r)));
            if (brief || tone == int.MinValue) return line.ToString();
            line.Append(ownPrev is int cameFrom && ContiguousWithPrev(slot, col) ? $"; reached by {tone - cameFrom} semitones" : "; after a rest");
            foreach (var o in others.OrderBy(o => o.RegisterRank))
            {
                if (!o.Judge) continue;
                bool planned = o.IsFree && SoundingStartOf(o.FreeSlotOrFixed, col) is int at && at >= 0 && _pinnedPitch[o.FreeSlotOrFixed][at] is not null;
                line.Append($" | {(o.Pitch < tone ? "below" : "above")} it a voice {(o.AttacksHere ? "strikes" : "holds")} {Math.Abs(tone - o.Pitch) % 12}{(planned ? " (planned)" : "")}{(o.Next is int next ? $" then moves {next - o.Pitch}" : "")}");
            }
            return line.ToString();
        }

        /// <summary>Whether a note struck at this column could sound into one of this voice's
        /// required tones (a stretch that begins within four semibreves and has not ended):
        /// such a decision is not kept in the memo, its answer changing when the part is
        /// given up.</summary>
        private bool NearOwnRequiredTone(int slot, int col)
        {
            if (_requiredTones?[slot] is not { } spans) return false;
            long at = _columns[col].Start;
            long reach = 4 * (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            foreach (var rt in spans)
                if (rt.Start - reach <= at && at < rt.End) return true;
            return false;
        }

        /// <summary>The count of refused arrivals at which this voice's planned tone in
        /// this phrase is given up: the usual limit, the binding one (C150) or the yielding
        /// one (C188).</summary>
        /// <summary>Ruling C204 first amendment: how many times the second tone of a chromatic
        /// turn is refused before the voice sings its first tone again in its place.</summary>
        private const int ChromaticTurnToneFailureLimit = 2;
        /// <summary>Test hook, per thread; null in the app: told what refused a chromatic
        /// turn's tone each time one is given up.</summary>
        [ThreadStatic] internal static Action<string>? ProbeChromaticTurnToneGivenUp;
        private int PinFailureLimitOf(int slot, int phrase)
            => _planYielding[slot][phrase] && !_planBinding[slot][phrase] ? YieldingPinFailureLimit
            : _planBinding[slot][phrase]
                ? (ProbeBindingPinFailureLimit > 0 ? ProbeBindingPinFailureLimit : BindingPinFailureLimit)
                : PinFailureLimit;
        // ── The imitation plans (ruling C20, engine 8 Stage 1) ──
        // A pinned soggetto tone per (free slot, column); which (slot, phrase)
        // entries have ABANDONED their pins (a soggetto tone one of the gates
        // keeps refusing drops that voice's entry for that phrase — an entry
        // must never dead-end a piece; the removed opening slots stay removed,
        // so the voice still enters late, just freely). Same failure valve as
        // the cadence pins.
        private int?[][] _imitationPinnedPitch = null!;
        private bool[][] _entryAbandoned = null!;   // [slot][phrase]
        // ISS-209, the 2026-08-30 re-measurement: WHY each abandonment
        // happened, kept per (slot, phrase) so the FINAL loss can be
        // attributed at emission. Counting the running log's events cannot do
        // it since C74 made abandonment provisional — an entry killed in one
        // attempt and restored by the next rebuild is no loss at all, and the
        // log cannot tell the two apart.
        private string?[][] _entryAbandonWhy = null!;   // [slot][phrase]
        private readonly Dictionary<(int Slot, int Col), int> _entryPinFailures = new();
        // ── Ruling C74: cross-phase pin visibility ──
        // Every voice's planned imitation body tones as time spans at
        // GIVEN-NOTE resolution, readable while the pinned voice is not yet
        // committed. Strong = the pinned given's first attack. Since C74,
        // entry abandonment is PROVISIONAL: it resets when a fresh outer
        // build spends an attempt (the rebuilt phases see the pins), and a
        // relief abandons ONE entry, not every entry in two phrases.
        private (long Start, long End, int Pitch, bool Strong, int Phrase)[][] _futurePinSpans = null!;
        // C74 first amendment (2026-08-29, his "one, certainly"): the CADENCE
        // plans' pinned tones join the visibility map — the seed-12345 m4
        // chord showed free whole notes committed blind to a cadence pin two
        // beats later, and the assembled 30.8 vertical was only ever tested
        // under the spanned transitional allowance. Same span resolution,
        // same Strong rule (the pinned given's first attack), same price;
        // the kill-switch differs: a cadence span dies with _planAbandoned,
        // not _entryAbandoned.
        private (long Start, long End, int Pitch, bool Strong, int Phrase)[][] _futureCadencePinSpans = null!;
        /// <summary>Ruling C181: the spans above that are the planned approach to a cadence's
        /// sharpened note (slot, start, pitch); null where none is planned.</summary>
        private HashSet<(int Slot, long Start, int Pitch)>? _approachSpans;
        // Ruling C75 (2026-08-29): the corpus §4 dissonant-duration cap in
        // engine chronons (profile quarters × semibreve/4), long.MaxValue
        // when no SonorityProfile is attached (byte-identical). The C75
        // first amendment adds the tighter HELD cap: a stretch that begins
        // while the tone is held, off the semibreve onset (not the
        // suspension form), follows the holds' own discipline.
        private long _dissCapChronons = long.MaxValue;
        private long _dissHoldCapChronons = long.MaxValue;
        // Ruling C102: the amount a candidate's ranking cost falls when its
        // strike forms a held tone's licensed suspension (C101) — the style's
        // SonorityProfile.HeldSuspensionPreference; 0 = indifferent.
        private double _heldSuspensionPreference;
        // Ruling C153 first amendment (2026-11-22): which of the three rules of
        // the weak minim (the consonant fourth, the descending passing crotchet,
        // the ascending passing minim) the style's weights name. None = the
        // engine reads none of them and every older style is byte-identical.
        private WeakMinimRules _weakMinimRules;
        // Each rule's weight is the share of weak minims (0 to 1) at which its
        // device is withheld (the ascending passing minim: refused).
        private double _consonantFourthWithheldShare, _passingCrotchetWithheldShare, _ascendingMinimRefusedShare;

        /// <summary>Probe (C102's fitting): overrides the style's
        /// HeldSuspensionPreference; null (production) = the style's own.</summary>
        internal static double? ProbeHeldSuspensionPreference;

        // ── Ruling C113: the striking voice at a suspension's resolution ──
        // The style's SonorityProfile prices: the agent landing on the
        // resolution tone at an octave (the unison is refused outright), a
        // suspension formed whose agent attacks at the resolution, and the
        // agent's leap from its strike note at the resolution. 0 = none.
        private double _agentOctavePrice;
        private double _agentMovesPrice;
        private double _agentLeapPrice;
        private bool _agentAtResolutionOff;

        /// <summary>Probe (C113's measurement): true composes without the
        /// resolution gate, the three prices and the planned figures' striker
        /// motion — the before side. Per thread; false in production.</summary>
        [ThreadStatic]
        internal static bool ProbeAgentAtResolutionOff;

        /// <summary>Probe (C113's fitting): override the style's three C113
        /// prices (octave, moves, leap); null = the style's own.</summary>
        internal static double? ProbeAgentOctavePrice, ProbeAgentMovesPrice, ProbeAgentLeapPrice;

        // ── Ruling C114: the written striker's exit, judged where the hold is placed ──
        private bool _strikeExitOff;

        /// <summary>Probe (C114's measurement): true leaves the written
        /// striker's exit unjudged at the hold's placement — the before side.
        /// Per thread; false in production.</summary>
        [ThreadStatic]
        internal static bool ProbeStrikeExitOff;

        // ── Ruling C120: the side rule against the cantus firmus (C9-28) lifted
        // where the request says so, his 2026-11-06 "let's just scrap that rule";
        // the crossed state priced by the voice's position (top, inner, bottom) ──
        private bool _cantusSideOff;
        private readonly double[] _cantusCrossingPrice = new double[3];
        private readonly double[] _cantusUnisonPrice = new double[3];

        /// <summary>Probe (C120 first amendment's fitting): the three unison
        /// prices (top, inner, bottom); null = the style's own. Per thread.</summary>
        [ThreadStatic]
        internal static double[]? ProbeCantusUnisonPrice;
        /// <summary>Probe (2026-11-07): an inner voice above a sounding cantus
        /// firmus refuses the cantus's pitch at its attack. Measurement only.</summary>
        internal static bool ProbeInnerCantusUnisonRefused;
        /// <summary>Probe: with the refusal on, keep the unison where it is the
        /// decision's only surviving pitch.</summary>
        internal static bool ProbeInnerCantusUnisonOnlyIfForced;
        /// <summary>Probe: the share of the voice's decisions at which the
        /// refusal applies (keyed by voice and column); 1 = every one.</summary>
        internal static double ProbeInnerCantusUnisonRefuseShare = 1.0;

        /// <summary>Probe (C120's measurement): true = the side rule binds, false
        /// = lifted, whatever the request says; null = the request's own
        /// (<see cref="JointVoiceSearchRequest.CantusSideFree"/>). Per thread.</summary>
        [ThreadStatic]
        internal static bool? ProbeCantusSideRule;

        /// <summary>Probe (C120's fitting): the three crossing prices (top,
        /// inner, bottom); null = the style's own. Per thread.</summary>
        [ThreadStatic]
        internal static double[]? ProbeCantusCrossingPrice;

        // Ruling C103: the amount a candidate's ranking cost falls when it is
        // the step down after its voice's held-over note — top, inner, bottom
        // (the style's MelodicProfile.HeldStepDownPreference*); all 0 = none.
        private readonly double[] _heldStepDownPreference = new double[3];

        /// <summary>Probe (C103's fitting): overrides the style's three
        /// HeldStepDownPreference values (top, inner, bottom); null = the style's own.</summary>
        internal static double[]? ProbeHeldStepDownPreference;

        // ── Ruling C115: the crotchet run ──
        // The amount subtracted from a candidate's ranking cost when it
        // continues a crotchet run — its note a crotchet or shorter after a
        // crotchet or shorter entered by step, a step on in the same direction
        // (the style's MelodicProfile.CrotchetRunPreference); 0 = none.
        private double _crotchetRunPreference;

        /// <summary>Probe (C115's fitting): overrides the style's
        /// CrotchetRunPreference; null = the style's own.</summary>
        internal static double? ProbeCrotchetRunPreference;

        // ── 2026-11-05: the phrase's peak — its departure and its re-touches ──
        // His order on the top voice's contour against the corpus (the peak
        // left by step 71.7% of phrases against our 40; touched once 57.6%
        // against our 48). The amount subtracted from a candidate's ranking
        // cost when the voice's previous note is the phrase's maximum so far
        // and the candidate steps down from it (the style's
        // MelodicProfile.PeakDepartureStepPreference); and the amount added,
        // per earlier touch, when the candidate touches the phrase's maximum
        // again (MelodicProfile.PeakRetouchPrice). 0 = none.
        private double _peakDepartureStepPreference;
        private double _peakRetouchPrice;
        // ── 2026-11-05: the third-skip ──
        // Our voices move by a third twice as often as Palestrina's (the top
        // voice 19.2% of melodic intervals against his 9.9; the inner 17.4
        // against 11.0; the bottom 19.0 against 11.0). The florid grammar's
        // stepwise preference prices leaps of a fourth and more only (the
        // third "the line's ordinary small change"); this is the third's own
        // price (the style's MelodicProfile.ThirdSkipPrice), added to a
        // candidate a third from the voice's previous note. 0 = none.
        private double _thirdSkipPrice;
        /// <summary>Probe (the fitting): overrides the style's ThirdSkipPrice;
        /// null = the style's own.</summary>
        internal static double? ProbeThirdSkipPrice;
        // Ruling C121 first amendment (2026-11-07): the bass takes no shape
        // plan; a candidate of the bottom voice at or below its drawn floor pays
        // this times the voice's earlier attacks at or below it, so it touches its
        // floor about as often as Palestrina's bass (a median 3 times a movement).
        // The style's MelodicProfile.BassFloorRetouchPrice; 0 = none.
        private double _bassFloorRetouchPrice;
        /// <summary>Probe (the fitting): overrides the style's
        /// BassFloorRetouchPrice; null = the style's own.</summary>
        internal static double? ProbeBassFloorRetouchPrice;
        // The same price on the soprano's drawn ceiling (the free voice of
        // register rank 0): MelodicProfile.TopCeilingRetouchPrice; 0 = none.
        private double _topCeilingRetouchPrice;
        /// <summary>Probe (the fitting): overrides the style's
        /// TopCeilingRetouchPrice; null = the style's own.</summary>
        internal static double? ProbeTopCeilingRetouchPrice;

        /// <summary>Probe (the fitting): override the style's two peak values;
        /// null = the style's own.</summary>
        internal static double? ProbePeakDepartureStepPreference;
        internal static double? ProbePeakRetouchPrice;

        /// <summary>Probe (the departure diagnosis, 2026-11-05): at a decision
        /// whose previous note is the phrase's maximum so far, every surviving
        /// candidate with its rank and every refused pitch with its gate. Per
        /// thread; null in production.</summary>
        [ThreadStatic]
        internal static Action<PeakDepartureProbeEvent>? ProbePeakDeparture;

        /// <summary>Probe (2026-11-05, from the departure diagnosis): the
        /// future-pin gate PRICES instead of refusing a clash the pair gate
        /// would licence as a passing or neighbour dissonance when the pinned
        /// voice is written — the candidate entered by step, a minim or
        /// shorter, off the semibreve line. False in production.</summary>
        internal static bool ProbeFuturePinLicence;
        /// <summary>Probe (the step diagnosis, 2026-11-15): see where it is called. Per
        /// thread; null in production.</summary>
        [ThreadStatic]
        internal static Action<PeakDepartureProbeEvent>? ProbeMoveChoice;
        /// <summary>Test tap (ruling C146, the Harmonic Flow thread): told, where a voice's
        /// planned tone in the piece's LAST phrase is abandoned, the voice's register rank,
        /// the column, the pinned tone and the gates that refused it. Null = silent.</summary>
        internal static Action<string>? ProbeLastPhrasePinRefusals;
        /// <summary>Test tap (ruling C156 twelfth amendment, 2026-11-28): told, where a
        /// voice's planned tone is abandoned at a close two written voices make
        /// (<see cref="Cadences.CadencePlanEntry.BetweenWrittenVoices"/>), the voice's part
        /// in the cadence, which of the chant's notes the tone stands at, and the gates
        /// that refused it. Null = silent.</summary>
        internal static Action<string>? ProbeBetweenWrittenPinRefusals;

        /// <summary>Test tap (ruling C179, 2026-12-07): told each time the search gives up a
        /// planned tone of a close planned at a line ending: the voice, whether the tone
        /// stands before the arrival or at it, and the gates that refused it. Per thread;
        /// null = silent.</summary>
        [ThreadStatic] internal static Action<string>? ProbeLineClosePinRefusals;

        /// <summary>Test tap (2026-12-08), normally null: called at the end of a finished
        /// search once for each voice's part of each phrase's cadence plan, with whether the
        /// search gave that part up.</summary>
        [ThreadStatic] internal static Action<CadencePlanOutcome>? ProbeCadencePlanOutcome;

        /// <summary>Test tap (2026-12-26, the flat top), normally null: at the end of a
        /// finished search, each note of each voice generated by it: the voice's register rank,
        /// its place, its pitch, and what fixed it: a cadence's plan with the voice's part in
        /// it, a statement of a soggetto, or nothing.</summary>
        [ThreadStatic] internal static Action<int, long, int, string>? ProbeNoteSource;

        /// <summary>One voice's part of one phrase's cadence plan at the end of a finished
        /// search: the phrase and the count of phrases, the plan's grade, the part's role and
        /// device, how many tones it fixes, whether the voice was not generated by this
        /// search, whether the search gave the part up, the part itself and the tone the
        /// plan closes on.</summary>
        internal sealed record CadencePlanOutcome(int Phrase, int PhraseCount, Cadences.CadenceGrade Grade,
            Cadences.CadenceRole Role, Cadences.CadenceDevice Device, int FixedTones, bool VoiceNotGenerated, bool GivenUp,
            Cadences.CadenceVoicePlan Part, int ClosingTone, IReadOnlyList<int?>? ChordBeforeArrival = null, IReadOnlyList<int?>? ChordAtArrival = null);

        /// <summary>Probe (2026-11-19; test program only): see where it is read. Per
        /// thread; null in production.</summary>
        [ThreadStatic] internal static Action<string>? ProbeDecisionTrace;
        [ThreadStatic] internal static long ProbeDecisionTraceFrom, ProbeDecisionTraceTo;

        internal sealed record PeakDepartureProbeEvent(
            int Slot, int Col, int Peak,
            IReadOnlyList<(int Pitch, double Rank)> Ranked,
            IReadOnlyList<RefusedPitch> Refused,
            // The decision enumerates one planned tone only: a cadence plan's pin
            // or an imitation entry's; nothing else is ranked or refused there.
            bool CadencePin = false, bool ImitationPin = false);

        // ── Ruling C105: the planned suspension figures ──
        // Each accepted figure with its three columns: the held voice's
        // preparation (the weak half of the given note before), the strike
        // (the bar line), the held voice's resolution (the weak half after).
        // A (slot, column) names at most one figure's requirement; a striker
        // must attack at its given note's bar line. Abandonment is per figure,
        // after the cadence pins' failure count, and resets with theirs.
        private (Suspensions.SuspensionFigurePlan Plan, int PrepCol, int StrikeCol, int ResolutionCol)[] _figures
            = Array.Empty<(Suspensions.SuspensionFigurePlan, int, int, int)>();
        private bool[] _figureAbandoned = Array.Empty<bool>();
        private readonly Dictionary<(int Slot, int Col), int> _figureAt = new();
        private readonly Dictionary<(int Slot, int Given), int> _strikeAtGiven = new();
        // The held voice's first-choice figure at its two given notes.
        private readonly Dictionary<(int Slot, int Given), (GivenNoteRhythm Shape, int Figure)> _figurePreferred = new();
        private readonly Dictionary<int, int> _figureFailures = new();

        /// <summary>Probe (C105's measurement): at a solved search, the figures
        /// the request planned, those the engine accepted, those abandoned, and
        /// those written as planned (the held voice's two shapes, the drawn
        /// dissonance at the strike, the step down). Also called at the grid's
        /// build with −1 for the last two. Per thread; null in production.</summary>
        [ThreadStatic]
        internal static Action<int, int, int, int>? ProbeFiguresSettled;

        /// <summary>C105's measurement: the figures the finished voices wrote
        /// as planned, and per (held, striker) register-rank pair the figures
        /// planned / whose rhythm the held voice took / written as planned.</summary>
        internal static System.Collections.Concurrent.ConcurrentDictionary<string, int[]>? ProbeFigureBreakdown;

        private int FiguresWrittenAsPlanned()
        {
            int written = 0;
            for (int f = 0; f < _figures.Length; f++)
            {
                var (plan, prepCol, strikeCol, resolutionCol) = _figures[f];
                int g = plan.GivenIndex;
                var counts = ProbeFigureBreakdown?.GetOrAdd(
                    $"rank {_registerRank[plan.HeldSlot]} held, rank {_registerRank[plan.StrikerSlot]} strikes, {plan.Interval}",
                    _ => new int[3]);
                if (counts is not null) System.Threading.Interlocked.Increment(ref counts[0]);
                var shapes = _figureOf[plan.HeldSlot];
                if (shapes[g - 1] != GivenNoteRhythm.TwoNotesTied || shapes[g] != GivenNoteRhythm.SuspensionAttack) continue;
                if (counts is not null) System.Threading.Interlocked.Increment(ref counts[1]);
                if (!_startsHere[plan.StrikerSlot][strikeCol]) continue;
                if (_committed[plan.HeldSlot]?[prepCol] is not int held
                    || _committed[plan.HeldSlot]?[resolutionCol] is not int resolution
                    || _committed[plan.StrikerSlot]?[strikeCol] is not int strike) continue;
                if (FigureAllows(f, FigureRequirement.Strike, held, strike)
                    && FigureAllows(f, FigureRequirement.Resolution, held, resolution))
                {
                    written++;
                    if (counts is not null) System.Threading.Interlocked.Increment(ref counts[2]);
                }
                // C113: the striker's drawn motion at the resolution, among the
                // figures whose held voice took the rhythm and whose notes stand
                // — [0] those, [1] the striker took the drawn rhythm (attacks
                // there, or not), [2] and the drawn pitch too.
                if (ProbeFigureBreakdown?.GetOrAdd(
                        $"striker at the resolution drawn {plan.StrikerAtResolution}, figure {(_figureAbandoned[f] ? "given up" : "kept")}",
                        _ => new int[3]) is { } motion)
                {
                    System.Threading.Interlocked.Increment(ref motion[0]);
                    bool attacks = _startsHere[plan.StrikerSlot][resolutionCol];
                    bool hold = plan.StrikerAtResolution == Suspensions.StrikerMotion.Hold;
                    if (hold == attacks) continue;
                    System.Threading.Interlocked.Increment(ref motion[1]);
                    if (hold || (_committed[plan.StrikerSlot]?[resolutionCol] is int after
                                 && FigureAllows(f, FigureRequirement.StrikerResolution, strike, after)))
                        System.Threading.Interlocked.Increment(ref motion[2]);
                }
            }
            return written;
        }

        /// <summary>Probe (C105's diagnosis): 0 (production) = the whole figure;
        /// 1 = the held voice's rhythm only; 2 = the rhythm and the striker's
        /// bar-line attack, no pitch requirement.</summary>
        internal static int ProbeFigureMode;

        /// <summary>C105: empty arrivals at a figure's requirement before the
        /// figure is given up. Internal so a measurement can vary it.</summary>
        internal static int FigureFailureLimit = PinFailureLimit;
        private int[][] _plannedEntryTones = null!;  // [slot][phrase] — the plan's pin + breath count
        /// <summary>C74 weak-position price per overlapped clash with a
        /// not-yet-built voice's planned tone ([DESIGNER], unmeasured).</summary>
        private const double FuturePinClashPrice = 25.0;
        /// <summary>Ruling C203: the price of a note from which the voice's next note, the
        /// soggetto's, would be refused; above every other price, so that it comes last.</summary>
        private const double NoteBeforeTheSoggettoPrice = 1000.0;
        /// <summary>C74 relief order (his 2h: judge if possible, else
        /// cheapest). The 2026-08-28 A/B sweep JUDGED it: nearest-the-death
        /// beat cheapest on every axis (realized tones 316 vs 296, abandoned
        /// 172 vs 192, time 133s vs 160s over the 20-seed 4-voice sweep), so
        /// the winner is the default. Internal so a measurement probe can
        /// flip it.</summary>
        internal enum ImitationReliefOrder { Cheapest, NearestDeath }
        internal static ImitationReliefOrder ReliefOrder = ImitationReliefOrder.NearestDeath;
        private int?[][] _fixedPitch = null!;   // [fixed][onset] sounding pitch
        // The fixed voices' own note-to-note neighbours (NOT the previous and
        // next column): a given voice sustaining across a subdivided column
        // must report the pitch it actually moved from and moves to.
        private int?[][] _fixedPrevPitch = null!;
        private int?[][] _fixedNextPitch = null!;
        // C29.2: whether the fixed voice's sounding note BEGINS at this column
        // (false = the tone is sustained from an earlier column). The categorical
        // gate judges struck-against-sustained pairs whatever their register.
        private bool[][] _fixedAttacksHere = null!;
        // Per free voice, over the union grid: where it begins a note, where its
        // next/previous note begins, which of its notes is sounding, and that
        // note's metric weight. At 1:1 every voice starts at every column, so
        // _nextStart[v][u] == u + 1 and _soundingStart[v][u] == u.
        private bool[][] _startsHere = null!;
        private int[][] _nextStart = null!;
        private int[][] _soundingStart = null!;
        private int[][] _prevStart = null!;
        private bool[][] _slotIsStrong = null!;
        // The fourth-species tie: this slot is meant to sound on into the next
        // given note instead of stopping with its own.
        private bool[][] _slotRunsPast = null!;
        // The florid grammar's subdivision fields (2026-08-02): per voice per
        // column, which attack of its given note this slot is (0-based) and how
        // many attacks that given note carries; −1 where the voice starts none.
        private int[][] _slotSubdivIndex = null!;
        private int[][] _slotSubdivCount = null!;
        private bool[] _writesOneToOne = null!;
        private int[] _firstStart = null!;
        // ── The figure-decision state (ruling C27 Phase 2a) ──
        // A FLORID voice's unprescribed given notes stop carrying a
        // pre-drawn rhythm shape: the figure is a SEARCH DECISION, made when
        // the column tick first enters the given note. Species voices and
        // prescribed given notes keep statically forced figures and the exact
        // precomputed arrays above, so a texture with no florid voice takes
        // the identical columns and the identical answers.
        private bool[] _dyn = null!;                     // [freeSlot] Species == Florid
        private int _givenCount;
        private bool[] _givenIsPhraseLast = null!;       // [given]
        private double[] _givenPhrasePosition = null!;   // [given] 0..1 within its phrase (C85 2a)
        // [given] the phrase each given note belongs to. Ruling C109: a point
        // of imitation may span several phrases, so an entry's tones can lie
        // in a later phrase than its point's first, and abandonment is
        // recorded by the phrase the tone lies in.
        private int[] _phraseOfGiven = Array.Empty<int>();
        // [slot][phrase] Ruling C109: the voice sings straight through this
        // phrase's close — the close lies inside a point of imitation and the
        // voice has no role in its cadence — so no phrase-close rule binds it.
        private bool[][] _singsThroughClose = Array.Empty<bool[]>();

        private bool SingsThroughClose(int slot, int phrase) =>
            slot >= 0 && slot < _singsThroughClose.Length
            && phrase >= 0 && phrase < _singsThroughClose[slot].Length
            && _singsThroughClose[slot][phrase];
        // Ruling C89: the plan's run-chain intents by (slot, given) — the
        // intent's Scale, consumed by the style chooser as a quick-initiation
        // multiplier. Null when the request carries none (byte-identical).
        private Dictionary<(int Slot, int Given), double>? _runIntentScaleAt;
        private bool[] _givenIsPhrasePenult = null!;     // [given]
        private bool[] _givenAbuts = null!;              // [given] the next begins exactly at its end
        private GivenNoteRhythm?[][] _figureOf = null!;  // [slot][given]; null = free and undecided
        private bool[][] _figureForced = null!;          // [slot][given]; prescribed — never a decision
        private bool[][] _givenRemoved = null!;          // [slot][given]; the entry-delay removals
        // Ruling C107: where a voice stops sounding INSIDE a given note — the
        // half-bar rest before an imitative entry (the voice sings one note
        // over the first half and rests the second). Null for a voice with
        // none; long.MaxValue at a given note without one.
        private long[]?[] _voiceGivenEnd = null!;        // [slot][given]
        // Ruling C175: how many given notes before a rest were prescribed a single note.
        private int _lastNoteBeforeRestWhole;
        // Ruling C175: [slot][given] a free bar before the voice's rest, where a note that
        // is not the one note held from the bar's start to its end pays; null = none.
        private bool[]?[]? _exitBar;
        // Ruling C178: [slot][given] the bar before the voice's rest of whole bars, where
        // the note the voice ends on is priced (LastNoteBeforeRestPrice); null = none.
        private bool[]?[]? _lastBarBeforeRest;
        /// <summary>Ruling C175, the second writing: the price on a note that breaks the form
        /// of the bar before a voice's rest. Far over every other term of the ranking, so
        /// such a note is written only where the one held note is not admitted.</summary>
        internal const double LastNoteBeforeRestNotWholePrice = 30000;

        /// <summary>Ruling C175: whether a note of this length struck at <paramref name="col"/>
        /// breaks the form of the bar before the voice's rest: in that bar anything but one
        /// note from its start to its end; in the bar before it, a note carried over the
        /// line that is not held from that bar's start through the whole of the next.</summary>
        private bool BreaksTheLastBarBeforeARest(int slot, int col, int crotchets)
        {
            if (_exitBar?[slot] is not { } exits) return false;
            int g = _columns[col].GivenIndex, place = CrotchetPlaceOf(col);
            if (g < 0 || g >= exits.Length) return false;
            if (exits[g]) return !(place == 0 && crotchets == 4);
            if (place + crotchets > 4 && g + 1 < exits.Length && exits[g + 1])
                return !(place == 0 && crotchets == 8);
            return false;
        }
        /// <summary>One attack of one figure at one given note, on the union
        /// grid — the per-(given, figure) table the lattice supplies, shared
        /// by every dynamic voice so the marks can never disagree.</summary>
        private readonly record struct FigureAttack(int Col, bool IsStrong, bool RunsPast);
        private FigureAttack[]?[][] _figureTable = null!;   // [given][(int)shape] → attacks, or null
        // Ruling C54 (2026-08-18, ISS-152): each given note's sounding length,
        // handed to the shape chooser so division shapes are admitted by slot
        // value class.
        private long[] _givenLengthChronons = null!;        // [given]
        // Pins naming a FREE given note of a dynamic voice (the basizans and
        // step-close penult pins, ordinal −1): resolved to their column AT the
        // figure decision, not in BuildGrid.
        private List<(int Ordinal, int Pitch)>?[][] _pinsByGiven = null!;      // cadence [slot][given]
        private List<(int Ordinal, int Pitch)>?[][] _imitPinsByGiven = null!;  // imitation [slot][given]
        // Where each given note stops SOUNDING. The given voice is a chant
        // cantus firmus, so it carries rests: the next given note may begin
        // well after this one ends, and a free voice's note must stop with its
        // given note rather than run on through the rest.
        private long[] _givenEnd = null!;
        // The first union column of each given note, plus a tail entry equal to
        // the column count — the windowed negotiation (C10-6) counts in given
        // notes and needs to turn that count into a column range.
        private int[] _firstColumnOfGiven = null!;
        // Ruling C124 (2026-11-08): the column every phase stops at — the first
        // column of the request's WriteUntilGivenIndex, or the column count
        // (the whole piece). A phase is solved when every voice's frontier
        // has reached it.
        private int _stopColumn;
        private long _pieceEnd;
        private int?[][] _committed = null!;    // [freeSlot][onset]; null array = not composed yet
        private List<RuleViolation>[] _committedViolations = null!;
        // Per committed slot: its per-phrase sonority-cost contributions, so a
        // discard (C9-31 rebuild) can subtract them from _phraseCosts exactly.
        private double[]?[] _committedPhraseCosts = null!;
        private int[] _registerRank = null!;    // [freeSlot] rank among ALL voices, 0 = topmost
        // D508 tenth amendment: the groups of voices in the order they were finished.
        private readonly List<IReadOnlyList<int>> _finishedGroups = new();
        private int _phraseCount;
        // C9-31: 0 for the linear construction (byte-identical to the old
        // engine), then 1, 2, … for each interleaved rebuild attempt.
        private int _jitterSalt;

        // Diagnostics across all phases.
        private long _steps, _oracleCalls;
        private int _maxSeamsCrossed;
        private double[] _phraseCosts = null!;
        private readonly Dictionary<string, long> _refusals = new(StringComparer.Ordinal);
        // The per-phrase refusal census (ISS-220, on his word 2026-09-04): the
        // same counts keyed by the phrase of the decision being judged, so a
        // dead end can say WHERE the search labored, not only where its
        // backtracking exhausted. _censusPhrase is a cursor set at each
        // decision's entry; counts landing between decisions attribute to the
        // most recent one, which is the decision that provoked them.
        private readonly Dictionary<int, Dictionary<string, long>> _refusalsByPhrase = new();
        private int _censusPhrase = -1;
        // The deepest onset ANY attempt ever placed, across phases and
        // rebuilds — the dead-end message's honest reach report.
        private int _deepestOnsetEver = -1;

        public JointVoiceSearchResult Solve(JointVoiceSearchRequest request)
        {
            _req = request ?? throw new ArgumentNullException(nameof(request));
            if (request.FixedVoices.Count == 0 || request.FixedVoices[0].Events.Count == 0)
                throw new ArgumentException("the first fixed voice must carry the rhythm", nameof(request));

            BuildGrid();
            // Ruling C124: the search writes up to the named given note and stops
            // there; nothing past its first column is decided.
            _stopColumn = request.WriteUntilGivenIndex >= 0 && request.WriteUntilGivenIndex < _givenCount
                ? _firstColumnOfGiven[request.WriteUntilGivenIndex]
                : _columns.Length;
            var (outer, inner) = BuildVoiceGroups();
            PrepareDesigns();
            _completable = null;      // C160: no table from an earlier piece
            _outerPairTable = null;
            if (ProbePhaseShape == 2 && outer.Count > 0)
            {
                // Probe only: every free voice in ONE column-synchronous phase.
                inner = outer.Concat(inner).ToList();
                outer = new List<int>();
            }
            else if (ProbePhaseShape == 3 && outer.Count == 2)
            {
                // Probe only: the soprano complete first, then every other
                // free voice — the bass included — in one column-synchronous
                // phase.
                inner = new List<int> { outer[1] }.Concat(inner).ToList();
                outer = new List<int> { outer[0] };
            }

            // The replay strip draws what SOUNDS — a silent scaffold (C21)
            // would read as a voice the search never actually heard.
            _recorder?.Record(new SearchStartedTraceEvent(
                request.FixedVoices
                    .Where(f => f.Sounding)
                    .Select(f => new TracedFixedVoice(f.Name, f.Events, f.JudgePairwise))
                    .ToList()));

            _committed = new int?[request.FreeSlots.Count][];
            _committedViolations = new List<RuleViolation>[request.FreeSlots.Count];
            _committedPhraseCosts = new double[request.FreeSlots.Count][];
            _finishedGroups.Clear();
            _steps = 0; _oracleCalls = 0; _maxSeamsCrossed = 0;
            _phraseCosts = new double[Math.Max(1, _phraseCount)];
            _refusals.Clear();
            _refusalsByPhrase.Clear();
            _censusPhrase = -1;
            _deepestOnsetEver = -1;
            _jitterSalt = 0;
            _resumableStepBudgetPhase = null;
            int phaseIndex = 0;

            // The rebuild ladder's length scales with the number of composed
            // voices (2026-08-04, the four-voice build): each attempt is an
            // independently-jittered outer construction, and a four-voice
            // texture needs more of them than the two-voice value 4 was
            // measured for. Two composed voices and fewer keep exactly the
            // configured count — byte-identical to every earlier run.
            int maxAttempts = ProbeMaxAttempts > 0 ? ProbeMaxAttempts : Math.Max(
                _limits.MaxOuterBuildAttempts, 2 * _req.FreeSlots.Count);

            // Attempt 1 (salt 0): linear outer construction, exactly the
            // pre-C9-31 behavior — runs that never fail stay byte-identical.
            // Unless the request asks for the C10-3 windowed negotiation, which
            // constructs the two outer voices together instead.
            JointVoiceSearchDeadEnd? failure = null;
            bool outersBuilt = true, allBuilt = false;
            // C27 2a: the windowed negotiation (deployed by nothing since the
            // C10-12 amendment) predates figure decisions — an outer voice
            // whose figures are search state falls back to the linear
            // construction instead.
            bool canNegotiate = outer.Count == 2 && !outer.Any(HasFreeFigures);
            if (outer.Count == 2 && !canNegotiate
                && request.OuterConstruction != OuterVoiceConstruction.Linear)
                Count("windowed-fallback-linear");

            if (request.OuterConstruction == OuterVoiceConstruction.WindowedNegotiation
                && canNegotiate)
            {
                var negotiated = RunWindowedOuterPhase(phaseIndex++, outer,
                    priorComposed: _committed.Any(c => c is not null));
                if (negotiated.Dead is not null)
                {
                    failure = negotiated.Dead;
                    if (_limits.MaxOuterBuildAttempts <= 1) return Fail(failure, negotiated.State);
                    UnwindStanding(negotiated.State);
                    outersBuilt = false;
                }
            }
            else if ((ProbePhaseShape == 1 && outer.Count > 0)
                || (request.OuterVoicesFoundTogether && outer.Count == 2 && ProbeNoteLengths is not null))
            {
                // Probe only: skip the linear soprano-then-bass construction;
                // the attempt loop below builds the outer pair interleaved.
                // Ruling C160 (an experiment on a switch): the same under the request's
                // OuterVoicesFoundTogether, where the two outer voices write note by note.
                outersBuilt = false;
            }
            else if (_movable is not null && outer.Count > 0 && _limits.MaxOuterBuildAttempts > 1)
            {
                // Ruling C203 first amendment: the voices go through the piece together, a few bars at a time.
                var groups = outer.Select(v => new List<int> { v }).ToList();
                if (inner.Count > 0) groups.Add(inner);
                var (dead, standing) = RunGroupsGoingBack(groups, ref phaseIndex);
                if (dead is null) allBuilt = true;
                else if (dead.Cause is DeadEndCause.StepBudgetExhausted or DeadEndCause.TimeAllotmentDeclined) return Fail(dead, standing!);
                else { failure = dead; outersBuilt = false; }
            }
            else
            foreach (int v in outer)
            {
                var run = RunPhase(phaseIndex++, new List<int> { v },
                    priorComposed: _committed.Any(c => c is not null));
                if (run.Dead is not null)
                {
                    failure = StashIfResumableTail(run.Dead, phaseIndex - 1, new List<int> { v },
                        priorComposed: _committed.Any(c => c is not null), run.State,
                        isTailPhase: v == outer[^1] && inner.Count == 0);
                    // ISS-141 Phase 2: a resumable tail dead end stops HERE for
                    // the user's decision (resume/restart), instead of the
                    // automatic rebuild ladder below discarding the state we
                    // just preserved and trying a randomized alternative.
                    if (CanResume) return Fail(failure, run.State);
                    if (_limits.MaxOuterBuildAttempts <= 1) return Fail(failure, run.State);
                    // C20: relieve the dead phrase of its imitation entries
                    // before the rebuild ladder takes over.
                    AbandonImitationEntriesInPhrase(failure, "the first outer build");
                    UnwindStanding(run.State);
                    outersBuilt = false;
                    break;
                }
            }

            // RULING C10-12: the windowed negotiation as the first fallback when
            // the linear construction fails — before the C9-31 interleaved
            // rebuilds. AMENDED 2026-08-02: pulled from deployment (see the
            // enum's note) — this block now runs only for an explicit
            // LinearThenNegotiation request, which nothing deploys.
            if (!outersBuilt && canNegotiate
                && request.OuterConstruction == OuterVoiceConstruction.LinearThenNegotiation)
            {
                DiscardCommitted(outer);
                var negotiated = RunWindowedOuterPhase(phaseIndex++, outer, priorComposed: false);
                if (negotiated.Dead is null)
                {
                    outersBuilt = true;
                    failure = null;
                }
                else
                {
                    failure = negotiated.Dead;
                    UnwindStanding(negotiated.State);
                }
            }

            // Attempts 2…: interleaved outer rebuilds (C9-31) and the inner
            // phase, with automatic outer revision on inner failure (C9-30).
            bool relievedRetry = false;
            for (int attempt = 1; !allBuilt; attempt++)
            {
                if (!outersBuilt)
                {
                    DiscardCommitted(outer);
                    // A fresh outer construction gets a FRESH chance at the
                    // cadence plans (2026-08-04, the four-voice build): the
                    // abandonment valve fires per phrase after 8 refused
                    // arrivals, but in a thrashing zone those arrivals
                    // accumulate from the neighbors' instability, not the
                    // pin's own infeasibility — and a plan abandoned in
                    // attempt 1 poisoned every later attempt (measured: the
                    // bass plan died early, the outers then committed an
                    // uncoordinated cadence — the planned C# over a free G, a
                    // compound tritone — and the inner voices cornered on it
                    // forever). Attempts are finite, so the reset cannot
                    // loop. Ruling C74: the IMITATION abandonment state is
                    // now PROVISIONAL too — a fresh outer build sees the pins
                    // (the future-pin gate), so the abandoned entries get
                    // their chance back. Only a SPENT attempt resets; a
                    // relieved retry keeps its relief, which is the
                    // termination argument (per-attempt monotone relief × the
                    // finite attempt count).
                    foreach (var perPhrase in _planAbandoned)
                        Array.Clear(perPhrase, 0, perPhrase.Length);
                    ResetMovingApproaches();   // C146 first amendment: the planned approach again
                    // C105: the suspension figures get their fresh chance too.
                    Array.Clear(_figureAbandoned, 0, _figureAbandoned.Length);
                    _figureFailures.Clear();
                    if (!relievedRetry)
                    {
                        foreach (var perPhrase in _entryAbandoned)
                            Array.Clear(perPhrase, 0, perPhrase.Length);
                        foreach (var perPhrase in _entryAbandonWhy)
                            Array.Clear(perPhrase, 0, perPhrase.Length);
                    }
                    StatementsAsPlanned();
                    relievedRetry = false;
                    _pinFailures.Clear(); _parallelOnlyWayArrivals.Clear(); _lineCloseGateFailures.Clear(); _requiredToneFailures.Clear();
                    _entryPinFailures.Clear();
                    _jitterSalt = attempt;
                    var joint = RunPhase(phaseIndex++, outer.ToList(), priorComposed: false);
                    if (joint.Dead is not null)
                    {
                        failure = joint.Dead;
                        // C20: a death inside a phrase with pinned imitation
                        // entries drops those entries and retries WITHOUT
                        // spending an attempt — a plan must never dead-end a
                        // piece, and abandonment is monotone so this ends.
                        if (AbandonImitationEntriesInPhrase(failure, $"outer rebuild (attempt {attempt + 1})"))
                        {
                            UnwindStanding(joint.State);
                            relievedRetry = true; // C74: keep the relief on this retry
                            attempt--;
                            continue;
                        }
                        // The last attempt's standing work is kept for the
                        // dead-end replay (D39); earlier attempts dissolve.
                        if (attempt + 1 >= maxAttempts) return Fail(failure, joint.State);
                        UnwindStanding(joint.State);
                        continue;
                    }
                    outersBuilt = true;
                }

                if (inner.Count == 0) break; // solved
                var innerRun = RunPhase(phaseIndex++, inner,
                    priorComposed: _committed.Any(c => c is not null));
                if (innerRun.Dead is null) break; // solved
                failure = StashIfResumableTail(innerRun.Dead, phaseIndex - 1, inner,
                    priorComposed: _committed.Any(c => c is not null), innerRun.State, isTailPhase: true);
                // ISS-141 Phase 2: a resumable dead end stops HERE, before the
                // relief valve or the rebuild ladder below would discard the
                // state we just preserved — the user's decision (resume with a
                // raised ceiling, or restart) substitutes for both here.
                if (CanResume) return Fail(failure, innerRun.State);
                // C20: same relief on an inner-phase death, before the outer
                // revision is charged for it.
                bool relieved = AbandonImitationEntriesInPhrase(failure, $"the inner phase (attempt {attempt + 1})");
                // Probe only (ProbeJointRetries): the all-together phase gets the
                // ladder's fresh tries though there are no outer voices to revise.
                bool jointRetry = ProbeJointRetries && outer.Count == 0;
                // No outer free voices to revise, or attempts spent: final.
                if (!relieved && ((outer.Count == 0 && !jointRetry) || attempt + 1 >= maxAttempts))
                    return Fail(failure, innerRun.State);
                UnwindStanding(innerRun.State);
                if (relieved) { relievedRetry = true; attempt--; } // C74: keep the relief on this retry
                if (outer.Count > 0) outersBuilt = false; // C9-30: revise the outer voices and retry
                else if (jointRetry && !relieved)
                {
                    // A spent try: the same fresh chance an outer rebuild gives.
                    foreach (var perPhrase in _planAbandoned)
                        Array.Clear(perPhrase, 0, perPhrase.Length);
                    ResetMovingApproaches();   // C146 first amendment: the planned approach again
                    Array.Clear(_figureAbandoned, 0, _figureAbandoned.Length);
                    _figureFailures.Clear();
                    foreach (var perPhrase in _entryAbandoned)
                        Array.Clear(perPhrase, 0, perPhrase.Length);
                    foreach (var perPhrase in _entryAbandonWhy)
                        Array.Clear(perPhrase, 0, perPhrase.Length);
                    StatementsAsPlanned();
                    _pinFailures.Clear(); _parallelOnlyWayArrivals.Clear(); _lineCloseGateFailures.Clear(); _requiredToneFailures.Clear();
                    _entryPinFailures.Clear();
                    _jitterSalt = attempt + 1;
                }
            }

            _recorder?.Record(new RunEndedTraceEvent(
                Solved: true, DeadEndVoiceName: null, DeadEndOnsetIndex: null, Cause: null));

            ProbeFiguresSettled?.Invoke(_req.SuspensionFigures?.Count ?? 0, _figures.Length,
                _figureAbandoned.Count(a => a), ProbeFiguresSettled is null ? 0 : FiguresWrittenAsPlanned());
            if (ProbeShapeWritten is { } shapeWritten)
                for (int s = 0; s < _figureOf.Length; s++)
                    if (_figureOf[s] is { } shapesOfSlot)
                        for (int g = 0; g < shapesOfSlot.Length && g < _givenLengthChronons.Length; g++)
                            if (shapesOfSlot[g] is GivenNoteRhythm written)
                                shapeWritten(_givenLengthChronons[g], written);
            // Probe (2026-11-15, note by note): at a solved search, each sung bar of each
            // free voice, by how it was written — note by note, or the reason it was not.
            if (ProbeBarKind is { } barKind && _noteMode is not null)
                for (int s = 0; s < _figureOf.Length; s++)
                {
                    if (_figureOf[s] is null || _noteMode[s] is null) continue;
                    for (int g = 0; g < _givenCount; g++)
                    {
                        if (_givenRemoved[s][g]) continue;
                        bool closing = !SingsThroughClose(s, _phraseOfGiven[g]);
                        barKind(InNoteMode(s, g) ? "note by note"
                            : _givenLengthChronons[g] != (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE ? "not a whole bar"
                            : _figureForced[s][g] ? "a rhythm prescribed by a plan"
                            : _pinsByGiven[s][g] is not null || _imitPinsByGiven[s][g] is not null ? "a tone fixed by a plan"
                            : _figurePreferred.ContainsKey((s, g)) || _strikeAtGiven.ContainsKey((s, g)) ? "a planned suspension"
                            : _givenIsPhraseLast[g] && closing ? "the phrase's last bar, a tie held in"
                            : _givenIsPhrasePenult[g] && closing ? "the bar before the phrase's last, a tie held in"
                            : NoteModeBar(s, g) ? "free, but a tie from a bar rhythm is held in"
                            : "another cause");
                    }
                }
            // Ruling C188 eleventh amendment: notes struck at a cadence's arrival that could be held over
            // it are held, in the finished music. What a continuation keeps is the music before this.
            _req = _req with { ImitationPlans = PlansAsSung() };
            var keptBeforeHolding = _formulaPhrase is not null ? TryKeptVoices(EmitVoices()) : null;
            HoldNotesOverArrivals();
            var solved = EmitVoices();
            // Test tap (2026-12-08, his finding that the pieces hold no full cadence): what
            // became of each phrase's cadence plan in the finished search.
            if (ProbeCadencePlanOutcome is { } outcomeTap && _req.CadencePlans is { } plansAtEnd)
                foreach (var entry in plansAtEnd)
                {
                    if (entry.LineEnding) continue;
                    // 2026-12-14: what every generated voice sounds just before the arrival (the
                    // column before the bar of the rising voice's arrival), for the test program.
                    int?[]? chordBefore = null, chordAt = null;
                    foreach (var vp in entry.Voices)
                        foreach (var pin in vp.Pins)
                            if (chordBefore is null && vp.Role == Cadences.CadenceRole.Cantizans
                                && LineRefusalRules.IsSharpenedTone(_req.Mode, pin.Pitch)
                                && pin.GivenIndex >= 0 && pin.GivenIndex + 1 < _givenCount)
                            {
                                int before = _firstColumnOfGiven[pin.GivenIndex + 1] - 1;
                                // The generated voices in their order, then the voices given to the search.
                                int free = _req.FreeSlots.Count, all = free + _req.FixedVoices.Count;
                                chordBefore = new int?[all]; chordAt = new int?[all];
                                for (int v = 0; v < all; v++)
                                {
                                    chordBefore[v] = v < free ? SungAtTheEnd(v, before)
                                        : _req.FixedVoices[v - free].Sounding ? _fixedPitch[v - free][before] : null;
                                    chordAt[v] = v < free ? SungAtTheEnd(v, before + 1)
                                        : _req.FixedVoices[v - free].Sounding ? _fixedPitch[v - free][before + 1] : null;
                                }
                            }
                    foreach (var vp in entry.Voices)
                        outcomeTap(new CadencePlanOutcome(entry.Phrase, _phraseCount, entry.Grade, vp.Role, vp.Device,
                            vp.Pins.Count, _committed[vp.Slot] is null, _planAbandoned[vp.Slot][entry.Phrase], vp, entry.ClosingTone, chordBefore, chordAt));
                }
            // Test tap (2026-12-14, ruling C188 tenth amendment): for each note a formula lets
            // a voice hold over an arrival, whether the finished search holds it, and where it
            // does not, the last thing the search reported of the holding length there.
            if (ProbeHeldOverTheArrival is { } heldFinal && _requiredTones is { } allTones)
                for (int v = 0; v < allTones.Length; v++)
                {
                    if (allTones[v] is not { } tones || _committed[v] is null) continue;
                    foreach (var rt in tones)
                    {
                        if (!rt.HeldInto) continue;
                        int at = ColumnAt(rt.Start);
                        if (at < 0) continue;
                        int g = _columns[at].GivenIndex;
                        int began = SoundingStartOf(v, at);
                        bool held = began >= 0 && began < at && _committed[v]![began] is not null
                            && _columns[began].Start + SlotLength(v, began) > _columns[at].Start;
                        string kind = (rt.End - rt.Start) * 4 / (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE == 2 ? "a minim" : "the bar";
                        string sung = _committed[v]![began >= 0 ? began : at] is int sp ? (((sp - rt.Pitch) % 12 + 12) % 12).ToString() + " semitones above the planned note" : "a rest";
                        heldFinal($"IN THE FINISHED PIECE, planned held for {kind}: "
                            + (held ? (_committed[v]![began] == rt.Pitch || rt.AnyOctave ? "HELD" : "held, " + sung)
                                : _planAbandoned[v][rt.Zone] ? "not held, the part given up"
                                : "not held; last report: " + (_heldLastWhy is { } why && why.TryGetValue((v, g), out var last) ? last : "none") + " | " + (_heldLastWhy is { } why2 && why2.TryGetValue((v, g + 100000), out var lastAfter) ? lastAfter : "no dead end after the held note")));
                    }
                }
            if (ProbeNoteSource is { } sourceTap)
                for (int v = 0; v < _req.FreeSlots.Count; v++)
                    for (int c = 0; c < _columns.Length; c++)
                        if (_startsHere[v][c] && _committed[v] is { } sungHere && sungHere[c] is int sungPitch)
                            sourceTap(_registerRank[v], _columns[c].Start, sungPitch,
                                PinActive(v, c, out int fixedTone) && fixedTone == sungPitch
                                    ? "cadence " + (_req.CadencePlans?.Where(p => p.Phrase == PlanZoneAt(v, c)).SelectMany(p => p.Voices)
                                        .Where(p => p.Slot == v).Select(p => p.Role + (p.Pins.Any(pin => pin.ClosingTone && pin.Pitch == sungPitch) ? " closing" : " before")).FirstOrDefault() ?? "other plan")
                                : ImitationPinActive(v, c, out int soggettoTone) && soggettoTone == sungPitch ? "soggetto" : "free");
            // Ruling C124: a success carries its kept voices (as a dead end does,
            // C123) so the search can go on from an approved stretch exactly, and
            // names the given note it stopped at when a stretch bound it.
            return new JointVoiceSearchSuccess(solved, BuildDiagnostics(),
                KeptVoices: keptBeforeHolding ?? TryKeptVoices(solved),
                WrittenUntilGivenIndex: _stopColumn < _columns.Length ? _req.WriteUntilGivenIndex : -1,
                ImitationPlans: _movable is null || _movable.All(m => m.At == 0) ? null : _req.ImitationPlans);
        }

        /// <summary>Test tap's memory (2026-12-14): the last report of the holding length for
        /// each voice and arrival bar ("offered" reports left out).</summary>
        private Dictionary<(int Slot, int Bar), string>? _heldLastWhy;
        private void HeldTapAt(int slot, int bar, string message)
        {
            ProbeHeldOverTheArrival?.Invoke(message);
            if (message.StartsWith("AFTER")) { (_heldLastWhy ??= new Dictionary<(int, int), string>())[(slot, bar + 100000)] = message; return; }
            if (!message.EndsWith("OFFERED") && !message.EndsWith("offered there")) (_heldLastWhy ??= new Dictionary<(int, int), string>())[(slot, bar)] = message;
        }

        /// <summary>Test tap's reader (2026-12-14): the pitch a generated voice sounds at a
        /// column in the finished search, or null where it rests.</summary>
        private int? SungAtTheEnd(int v, int col)
        {
            if (_committed[v] is not { } line) return null;
            int s = SoundingStartOf(v, col);
            if (s < 0 || line[s] is null || _columns[s].Start + SlotLength(v, s) <= _columns[col].Start) return null;
            return line[s];
        }

        /// <summary>The committed layer as emitted voices. On the solved path
        /// every voice is whole; at a dead end (his ruling of 2026-08-30) the
        /// same walk yields the LAST attempt's partial state — the failing
        /// voice stops at the column it died on, and a voice the search never
        /// reached yields no events at all, which is the empty lane he asked
        /// to see.</summary>
        private List<SolvedVoice> EmitVoices()
        {
            var voices = new List<SolvedVoice>(_req.FreeSlots.Count);
            var cadenceTags = BuildCadenceTagMap();
            var imitationTags = BuildImitationTagMap();
            var entryTags = BuildImitationEntryMap();
            var cadenceTritone = BuildCadenceTritoneSet();
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                var events = new List<VoiceEvent>(_columns.Length);
                if (_committed[v] is not null)
                {
                    for (int o = 0; o < _columns.Length; o++)
                    {
                        if (!_startsHere[v][o] || _committed[v]![o] is null) continue;
                        var (role, provenance, annotation) =
                            EmittedIdentity(v, o, cadenceTags, imitationTags, entryTags, cadenceTritone);
                        events.Add(new VoiceEvent(_columns[o].Start, SlotLength(v, o),
                            _committed[v]![o]!.Value, role, provenance, annotation));
                    }
                }
                else if (_deadStanding is not { } dying || dying.Voices.IndexOf(v) < 0)
                {
                    // Ruling C124: a voice the dying attempt never reached still
                    // shows the music kept from the run before (what the user saw
                    // and approved) instead of an empty lane.
                    if (_req.Kept is { } keep && v < keep.Voices.Count && keep.Voices[v] is { } keptVoice)
                    {
                        long keepEnd = keep.BeforeGivenIndex >= 0 && keep.BeforeGivenIndex < _givenCount
                            ? _columns[_firstColumnOfGiven[keep.BeforeGivenIndex]].Start : long.MaxValue;
                        foreach (var e in keptVoice.Events)
                            if (e.StartChronons < keepEnd) events.Add(e);
                    }
                }
                else if (_deadStanding is { } standing
                    && standing.Voices.IndexOf(v) is int local && local >= 0)
                {
                    // The DYING phase's in-flight voice: its placed pitches
                    // live in the phase assignment (CommitPhase never ran),
                    // and its attack marks stand because the last attempt's
                    // trail is kept at a dead end. Identity walks are not run
                    // over uncommitted state - these notes carry no role,
                    // provenance, or annotation, a stated limitation of the
                    // partial emission.
                    // The hot-spot advisor (C118, his "Complete score must be
                    // shown"): after the exhausted backtracking the assignment is
                    // all but empty, so the voices are written as they stood at
                    // the hot column's latest empty arrival — the score the user
                    // must judge. The unwound assignment only where no picture
                    // was taken.
                    if (standing.HotSnapshot is { } picture && local < picture.Length)
                        events.AddRange(picture[local]);
                    else
                        for (int o = 0; o < _columns.Length; o++)
                        {
                            if (!_startsHere[v][o]) continue;
                            if (standing.Assignment[local][o] is not int pitch) continue;
                            events.Add(new VoiceEvent(_columns[o].Start, SlotLength(v, o), pitch));
                        }
                }
                voices.Add(new SolvedVoice(_req.FreeSlots[v], events,
                    _committedViolations[v] ?? new List<RuleViolation>()));
            }
            return NoteRoles.CadenceNoteReader.Complete(voices, _req);
        }

        /// <summary>The partial emission for a dead end, guarded: the failure
        /// may predate the grid, and a half-built state can defeat the tag
        /// walks. Nothing about the dead end's own behaviour may depend on
        /// this succeeding, so every fault yields null and is logged.</summary>
        private IReadOnlyList<SolvedVoice>? TryEmitPartialVoices()
        {
            try
            {
                if (_req is null || _columns is null || _committed is null) return null;
                _req = _req with { ImitationPlans = PlansAsSung() };
                return EmitVoices();
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("SearchFailure",
                    $"The incomplete piece could not be emitted at the dead end: {ex}");
                return null;
            }
        }

        // The dying phase's standing state, held only for the partial emission
        // below: the in-flight voices' placed pitches live in the phase
        // assignment, not in _committed (CommitPhase never ran for them), and
        // the last attempt's trail is deliberately kept at a dead end.
        private PhaseState? _deadStanding;

        private JointVoiceSearchDeadEnd Fail(
            JointVoiceSearchDeadEnd dead, PhaseState? standing = null)
        {
            _recorder?.Record(new RunEndedTraceEvent(
                Solved: false, dead.VoiceName, dead.OnsetIndex, dead.Cause.ToString()));
            // His ruling of 2026-08-30: the dead end carries what was composed,
            // so the deployment seam can put an incomplete piece in front of him.
            _deadStanding = standing;
            var partial = TryEmitPartialVoices();
            return dead with { PartialVoices = partial, KeptVoices = TryKeptVoices(partial) };
        }

        /// <summary>Ruling C123 (2026-11-07): the partial emission's voices with
        /// the rhythm figure each took at every given note — the committed
        /// voices' standing figures, the dying phase's as they stood at the
        /// hot-spot picture — so an accepted change to the given line can keep
        /// them. A voice with no notes, or one written to a fixed rhythm list
        /// (not florid), keeps nothing. Guarded like the emission.</summary>
        private IReadOnlyList<KeptVoice?>? TryKeptVoices(IReadOnlyList<SolvedVoice>? partial)
        {
            if (partial is null) return null;
            try
            {
                var kept = new KeptVoice?[partial.Count];
                for (int v = 0; v < partial.Count; v++)
                {
                    if (partial[v].Events.Count == 0 || !_dyn[v] || _figureOf[v] is not { } own) continue;
                    GivenNoteRhythm?[] figures = own;
                    // Ruling C171: which bars the voice wrote note by note, as the figures
                    // are taken: the standing state, or the hot-spot picture's.
                    bool[]? byNote = _noteMode?[v];
                    if (_committed[v] is null && _deadStanding is { } standing
                        && standing.Voices.IndexOf(v) is int local && local >= 0
                        && standing.HotSnapshot is not null
                        && standing.HotFigures is { } pictured && local < pictured.Length)
                    {
                        figures = pictured[local];
                        byNote = standing.HotNoteMode is { } picturedByNote && local < picturedByNote.Length
                            ? picturedByNote[local] : null;
                    }
                    var figuresKept = (GivenNoteRhythm?[])figures.Clone();
                    bool[]? byNoteKept = byNote is not null ? (bool[])byNote.Clone() : null;
                    // C171: a bar kept from the run before as written note by note, which
                    // this run did not open again (its voice was not reached, or the search
                    // backed out of it), is handed on as it was kept.
                    if (_keptNoteMode?[v] is { } keptBars && _req.Kept is { } had
                        && v < had.Voices.Count && had.Voices[v] is { } hadVoice)
                        for (int g = 0; g < keptBars.Length && g < figuresKept.Length && g < hadVoice.Figures.Count; g++)
                            if (keptBars[g] && figuresKept[g] is null)
                            {
                                figuresKept[g] = hadVoice.Figures[g];
                                (byNoteKept ??= new bool[figuresKept.Length])[g] = true;
                            }
                    kept[v] = new KeptVoice(partial[v].Events, figuresKept,
                        NoteMode: byNoteKept is not null && Array.IndexOf(byNoteKept, true) >= 0 ? byNoteKept : null);
                }
                return kept;
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("SearchFailure",
                    $"The kept music could not be recorded at the dead end: {ex.Message}");
                return null;
            }
        }

        /// <summary>Pop a failed phase attempt's whole standing trail (each pop
        /// records its retraction and restores the phrase costs), so the next
        /// attempt starts from a clean state and the replay stays balanced.</summary>
        private void UnwindStanding(PhaseState st)
        {
            while (st.Trail.Count > 0)
            {
                var d = st.Trail[^1];
                st.Trail.RemoveAt(st.Trail.Count - 1);
                Undo(st, d);
                ReturnDecision(d);
            }
        }

        /// <summary>Discard committed voices (C9-31 rebuild): retraction events
        /// for every note, phrase costs subtracted, slots reopened.</summary>
        private void DiscardCommitted(IReadOnlyList<int> slots)
        {
            _finishedGroups.RemoveAll(group => group.Any(slots.Contains));
            foreach (int slot in slots)
            {
                if (_committed[slot] is not int?[] notes) continue;
                for (int o = _columns.Length - 1; o >= 0; o--)
                {
                    if (notes[o] is not int pitch) continue;
                    _recorder?.Record(new NoteRetractedTraceEvent(
                        slot, _req.FreeSlots[slot].Name, o, _columns[o].Start, pitch));
                }
                if (_committedPhraseCosts[slot] is double[] costs)
                    for (int ph = 0; ph < costs.Length; ph++)
                        _phraseCosts[ph] -= costs[ph];
                _committed[slot] = null;
                _committedViolations[slot] = new List<RuleViolation>();
                _committedPhraseCosts[slot] = null;
                // C27 2a: a discarded dynamic voice's FREE figure decisions
                // dissolve with its notes — the rebuild decides afresh under
                // its new salt. Prescribed figures and their static pins
                // stand; the free given notes' dynamic pin writes are cleared
                // with their marks.
                if (_dyn[slot])
                    for (int g = 0; g < _givenCount; g++)
                    {
                        // ByLengthPitchTogether: the bar's marks are its notes' own, on any
                        // of its four crotchet places.
                        if (_noteMode?[slot] is { } noteBars && noteBars[g])
                        {
                            UnwriteFigure(slot, g, Enumerable.Range(_firstColumnOfGiven[g],
                                _firstColumnOfGiven[g + 1] - _firstColumnOfGiven[g]).ToArray());
                            noteBars[g] = false;
                            continue;
                        }
                        if (_figureForced[slot][g] || _figureOf[slot][g] is not GivenNoteRhythm f)
                            continue;
                        _recorder?.Record(new FigureRetractedTraceEvent(
                            slot, _req.FreeSlots[slot].Name, g, f.ToString()));
                        var attacks = _figureTable[g][(int)f]!;
                        var cols = new int[attacks.Length];
                        for (int a = 0; a < attacks.Length; a++)
                        {
                            cols[a] = attacks[a].Col;
                            _pinnedPitch[slot][attacks[a].Col] = null;
                            _imitationPinnedPitch[slot][attacks[a].Col] = null;
                        }
                        UnwriteFigure(slot, g, cols);
                    }
            }
        }

        private SearchDiagnostics BuildDiagnostics() => new(
            _steps, _oracleCalls, _maxSeamsCrossed,
            _phraseCosts.ToList(), new Dictionary<string, long>(_refusals),
            _refusalsByPhrase.ToDictionary(
                kv => kv.Key,
                kv => (IReadOnlyDictionary<string, long>)new Dictionary<string, long>(kv.Value)),
            new VoicesAsComposed(_finishedGroups.ToList(), _registerRank.ToArray(), MaxRegisterRank()));

        /// <summary>Ruling C15/C18.3 (2026-08-03): a given note whose sounding
        /// length plus its trailing rest complete EXACTLY ONE SEMIBREVE is a
        /// breath-articulated semibreve — the chant's word-level breath, an
        /// articulation of the note, not structural silence. This reading
        /// extends the note through its breath so the columns span the full
        /// semibreve: the free voices sound across the breath and no rule can
        /// see it. The piece's own cantus events keep the true shortened
        /// length — the bridge lives only in the engine's reading. The
        /// note-plus-gap-equals-semibreve test is deliberate: an arbitrary
        /// rest after a given note stays structural silence (the pinned
        /// no-swallowing contract), and only the normalizer's articulation
        /// shape is bridged.</summary>
        private static IReadOnlyList<VoiceEvent> ExtendThroughBreaths(
            IReadOnlyList<VoiceEvent> events)
        {
            long semibreve = checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);
            List<VoiceEvent>? extended = null;
            for (int i = 0; i + 1 < events.Count; i++)
            {
                var e = events[i];
                long gap = events[i + 1].StartChronons - (e.StartChronons + e.LengthChronons);
                if (gap > 0 && e.LengthChronons + gap == semibreve)
                {
                    extended ??= new List<VoiceEvent>(events);
                    extended[i] = e with { LengthChronons = semibreve };
                }
            }
            return extended ?? events;
        }

        /// <summary>Builds the given-note facts, each free voice's own slot list
        /// (C10-2/10), and the UNION grid over them.
        /// <para>PINNED CONSTRUCTION: the union takes the rhythm-bearing given
        /// voice's onsets plus every free voice's slot starts — NOT the other
        /// fixed voices' onsets. A placed drone changing pitch between two
        /// columns therefore contributes its sounding pitch but adds no column
        /// of its own, which is exactly what the engine did before per-voice
        /// grids; adding drone onsets would make free voices write notes at
        /// them.</para></summary>
        private void BuildGrid()
        {
            var cf = ExtendThroughBreaths(_req.FixedVoices[0].Events);
            _phraseCount = Math.Max(1, _req.Phrases.Count);
            _pieceEnd = cf[^1].StartChronons + cf[^1].LengthChronons;

            // Phrase of an onset: the last phrase starting at or before it.
            int PhraseOf(long start)
            {
                int p = 0;
                for (int i = 0; i < _req.Phrases.Count; i++)
                    if (_req.Phrases[i].Start <= (ulong)start) p = i; else break;
                return p;
            }

            // ── The given notes: phrase membership and the cadence flags ──
            var phraseOf = new int[cf.Count];
            for (int g = 0; g < cf.Count; g++) phraseOf[g] = PhraseOf(cf[g].StartChronons);
            _phraseOfGiven = phraseOf;
            var givenFirst = new bool[cf.Count];
            var givenLast = new bool[cf.Count];
            var givenPenult = new bool[cf.Count];
            for (int g = 0; g < cf.Count; g++)
            {
                givenFirst[g] = g == 0 || phraseOf[g - 1] != phraseOf[g];
                givenLast[g] = g == cf.Count - 1 || phraseOf[g + 1] != phraseOf[g];
                givenPenult[g] = g + 1 < cf.Count && phraseOf[g + 1] == phraseOf[g]
                                 && (g + 2 >= cf.Count || phraseOf[g + 2] != phraseOf[g]);
            }
            var givenSpans = new (long Start, long Length)[cf.Count];
            _givenEnd = new long[cf.Count];
            _givenLengthChronons = new long[cf.Count];
            for (int g = 0; g < cf.Count; g++)
            {
                givenSpans[g] = (cf[g].StartChronons, cf[g].LengthChronons);
                _givenEnd[g] = cf[g].StartChronons + cf[g].LengthChronons;
                _givenLengthChronons[g] = cf[g].LengthChronons;
            }
            // C27 Phase 2a: the figure decisions need the given-note facts at
            // search time, not only inside this method.
            _givenCount = cf.Count;
            _givenIsPhraseLast = givenLast;
            _givenIsPhrasePenult = givenPenult;
            _givenAbuts = new bool[cf.Count];
            for (int g = 0; g + 1 < cf.Count; g++)
                _givenAbuts[g] = _givenEnd[g] == cf[g + 1].StartChronons;
            // C85 Phase 2a: each given note's position within its phrase,
            // 0 (first) to 1 (last), for the run ladder's placement shares.
            _givenPhrasePosition = new double[cf.Count];
            for (int g = 0; g < cf.Count; g++)
            {
                int p0 = g, p1 = g;
                while (p0 > 0 && phraseOf[p0 - 1] == phraseOf[g]) p0--;
                while (p1 + 1 < cf.Count && phraseOf[p1 + 1] == phraseOf[g]) p1++;
                _givenPhrasePosition[g] = p1 == p0 ? 0.0 : (g - p0) / (double)(p1 - p0);
            }
            // Ruling C89: index the plan's run-chain intents for the figure
            // decisions. Out-of-range entries are dropped silently — the
            // detection of an unrealized intent is the COMPOSER's post-solve
            // check, which sees every planned intent whether or not the
            // engine could seat it.
            _runIntentScaleAt = null;
            if (_req.RunIntents is { Count: > 0 })
            {
                _runIntentScaleAt = new Dictionary<(int, int), double>();
                foreach (var spec in _req.RunIntents)
                    if (spec.GivenIndex >= 0 && spec.GivenIndex < cf.Count
                        && spec.Slot >= 0 && spec.Slot < _req.FreeSlots.Count)
                        _runIntentScaleAt[(spec.Slot, spec.GivenIndex)] = spec.Scale;
            }

            // The phrase-final given tone per phrase (ruling C14, 2026-08-03):
            // the cadential window extension and the close-on-final rule both
            // need the tone each phrase closes on.
            _phraseFinalPitch = new int?[_phraseCount];
            for (int g = 0; g < cf.Count; g++)
                if (givenLast[g]) _phraseFinalPitch[phraseOf[g]] = cf[g].Pitch;
            // Ruling C183 (2026-12-12): a silent frame sounds in no voice, so the octave
            // under its closing tone is no floor for the voices below; C14.1's floor
            // stands only under a frame that sounds.
            _floorUnderThePhraseFinal = _req.FixedVoices.Count > 0 && _req.FixedVoices[0].Sounding
                || Cadences.CadencePlanner.ProbeCadenceTonesOutsideTheRange;

            // Ruling C16/C18.4 (2026-08-03): the chromatic pairs this piece can
            // sound, each stored as the LOWER pitch class of its (pc, pc+1)
            // pair — the mode's own re-inflections (union-added tones: Bb
            // beside B) plus each phrase-final tone's ficta pair (C beside the
            // cadential C#). A direct melodic step inside a pair is refused;
            // the cross-relation between voices is priced. Built by the shared
            // line rules (C98), which a finished score's checker uses too.
            // Ruling C179: a close planned at a line ending raises its rising voice's note
            // before the arrival like a phrase's close, so its arrival tone is read here too.
            _chromaticPairLows = LineRefusalRules.ChromaticPairLowsOf(_req.Mode,
                _req.CadencePlans is { Count: > 0 } pairPlans && pairPlans.Any(e => e.LineEnding)
                    ? _phraseFinalPitch.Concat(pairPlans.Where(e => e.LineEnding).Select(e => (int?)e.ClosingTone))
                    : _phraseFinalPitch);

            // ── The cadence plans' shape prescriptions (rulings C19/C20) ──
            int voiceCount = _req.FreeSlots.Count;
            // Ruling C179: each close planned at a line ending is a plan zone of its own,
            // after the phrases', so that a tone of it the search gives up takes neither the
            // phrase's cadence plan with it nor another line's close.
            _lineCloseZoneAt = null;
            _lineCloseZoneOf = null;
            int lineCloseCount = 0;
            if (_req.CadencePlans is { Count: > 0 } zonePlans)
                foreach (var entry in zonePlans)
                {
                    if (!entry.LineEnding) continue;
                    int zone = _phraseCount + lineCloseCount++;
                    (_lineCloseZoneOf ??= new(ReferenceEqualityComparer.Instance))[entry] = zone;
                    _lineCloseZoneAt ??= new int[]?[voiceCount];
                    foreach (var vp in entry.Voices)
                    {
                        if (vp.Slot < 0 || vp.Slot >= voiceCount) continue;
                        var zones = _lineCloseZoneAt[vp.Slot] ??= Enumerable.Repeat(-1, cf.Count).ToArray();
                        foreach (var s in vp.Shapes) if (s.GivenIndex >= 0 && s.GivenIndex < cf.Count) zones[s.GivenIndex] = zone;
                        foreach (var pin in vp.Pins) if (pin.GivenIndex >= 0 && pin.GivenIndex < cf.Count) zones[pin.GivenIndex] = zone;
                    }
                }
            _phrasePlanned = new bool[_phraseCount];
            _planAbandoned = new bool[voiceCount][];
            for (int v = 0; v < voiceCount; v++) _planAbandoned[v] = new bool[_phraseCount + lineCloseCount];
            _planBinding = new bool[voiceCount][];
            for (int v = 0; v < voiceCount; v++) _planBinding[v] = new bool[_phraseCount + lineCloseCount];
            _planYielding = new bool[voiceCount][];
            for (int v = 0; v < voiceCount; v++) _planYielding[v] = new bool[_phraseCount + lineCloseCount];
            _pinFailures.Clear(); _parallelOnlyWayArrivals.Clear(); _lineCloseGateFailures.Clear(); _requiredToneFailures.Clear();
            var prescriptions = new Dictionary<int, GivenNoteRhythm>?[voiceCount];
            if (_req.CadencePlans is { Count: > 0 } plans)
                foreach (var entry in plans)
                {
                    if (entry.Phrase < 0 || entry.Phrase >= _phraseCount) continue;
                    // (A line ending's close is no plan of the phrase's own close.)
                    if (!entry.LineEnding) _phrasePlanned[entry.Phrase] = true;
                    foreach (var vp in entry.Voices)
                    {
                        if (vp.Slot < 0 || vp.Slot >= voiceCount) continue;
                        foreach (var s in vp.Shapes)
                            (prescriptions[vp.Slot] ??= new())[s.GivenIndex] = s.Shape;
                    }
                }

            // ── Ruling C109: the voices singing through a close inside a point ──
            _singsThroughClose = new bool[voiceCount][];
            for (int v = 0; v < voiceCount; v++) _singsThroughClose[v] = new bool[_phraseCount];
            if (_req.VoicesSingingThroughClose is { } through)
                for (int q = 0; q < _phraseCount && q < through.Count; q++)
                    foreach (int v in through[q])
                        if (v >= 0 && v < voiceCount) _singsThroughClose[v][q] = true;

            // ── The imitation plans' entry structure (ruling C20, engine 8) ──
            // Per voice: the statement's prescribed shapes (a cadence
            // prescription wins a collision — the planner keeps clear of the
            // cadence zone, so one can only arise from a hand-built plan), the
            // given notes REMOVED for the rest before the entry (C20: the whole
            // delay; C107: the drawn rest just before it), and the Form B
            // leader's pre-statement tone groups in the phrase breath.
            _entryAbandoned = new bool[voiceCount][];
            int entryKeys = LayEntryKeys(voiceCount);   // C203 first amendment
            for (int v = 0; v < voiceCount; v++) _entryAbandoned[v] = new bool[entryKeys];
            _entryAbandonWhy = new string?[voiceCount][];
            for (int v = 0; v < voiceCount; v++) _entryAbandonWhy[v] = new string?[entryKeys];
            _entryPinFailures.Clear();
            var removedGiven = new HashSet<int>?[voiceCount];
            var breathGroups = new List<IReadOnlyList<Imitation.BreathTone>>?[voiceCount];
            if (_req.ImitationPlans is { Count: > 0 } imitationPlans)
                foreach (var point in imitationPlans)
                    foreach (var entry in point.Entries)
                    {
                        if (entry.Slot < 0 || entry.Slot >= voiceCount) continue;
                        foreach (var sh in entry.Shapes)
                        {
                            var map = prescriptions[entry.Slot] ??= new();
                            if (!map.ContainsKey(sh.GivenIndex)) map[sh.GivenIndex] = sh.Shape;
                        }
                        // C107: only the rest before the entry is removed;
                        // the voice sings freely through the rest of its delay.
                        for (int g = entry.RestFromGivenIndex(point.FirstGivenIndex);
                             g < entry.EntryGivenIndex && g < cf.Count; g++)
                            (removedGiven[entry.Slot] ??= new()).Add(g);
                        if (entry.BreathTones.Count > 0)
                            (breathGroups[entry.Slot] ??= new()).Add(entry.BreathTones);
                    }

            // ── The seam plans' planned rests (C34 item 1) ──
            // A resting voice's opening given notes in the phrase AFTER the
            // boundary are removed — the same removal the imitation entry
            // delays use, so the rest is real planned silence.
            // Ruling C177 third amendment (2026-12-10, an experiment): a rest marked to
            // end at a bar's middle keeps its last given note; the voice is given a minim
            // of rest and a note there. Where another plan prescribes that given note's
            // rhythm, or the voice is not florid, the rest stands whole as before.
            List<(int Slot, int Given)>? seamRestsEndingAtBarMiddle = null;
            if (_req.SeamPlans is { Count: > 0 } seamRestPlans)
                foreach (var seam in seamRestPlans)
                    foreach (int slot in seam.RestingSlots)
                    {
                        if (slot < 0 || slot >= voiceCount) continue;
                        int restEnd = seam.RestEntryGivenIndex;
                        int lastRested = restEnd - 1;
                        if (seam.RestEndsAtBarMiddle && lastRested >= Math.Max(0, seam.RestFromGivenIndex) && lastRested < cf.Count
                            && _req.FreeSlots[slot].Species == SpeciesLevel.Florid
                            && prescriptions[slot]?.ContainsKey(lastRested) != true
                            && removedGiven[slot]?.Contains(lastRested) != true)
                        {
                            (prescriptions[slot] ??= new())[lastRested] = GivenNoteRhythm.RestThenNote;
                            (seamRestsEndingAtBarMiddle ??= new()).Add((slot, lastRested));
                            restEnd = lastRested;
                        }
                        for (int g = Math.Max(0, seam.RestFromGivenIndex);
                             g < restEnd && g < cf.Count; g++)
                            (removedGiven[slot] ??= new()).Add(g);
                    }

            // ── The cadence plans' planned silence (C156 eighth amendment) ──
            // A voice a cadence plan silences through a given note (the free
            // voices below the chant, under the leading note's tritone) loses that
            // given note by the same removal.
            if (_req.CadencePlans is { Count: > 0 } restingCadencePlans)
                foreach (var cadence in restingCadencePlans)
                    foreach (var voicePlan in cadence.Voices)
                    {
                        if (voicePlan.RestGiven is not { Count: > 0 } silent
                            || voicePlan.Slot < 0 || voicePlan.Slot >= voiceCount) continue;
                        foreach (int g in silent)
                            if (g >= 0 && g < cf.Count) (removedGiven[voicePlan.Slot] ??= new()).Add(g);
                    }

            // ── Ruling C124 second amendment: the user's own notes stand here ──
            // The slot rests at every given note where the user's notes stand in
            // its place (they sound as a given voice); the same removal the entry
            // delays use, so no plan writes the voice there.
            _userRest = new HashSet<int>?[voiceCount];
            if (_req.UserRestGiven is { } userRest)
                for (int slot = 0; slot < voiceCount && slot < userRest.Count; slot++)
                    if (userRest[slot] is { Count: > 0 } owned)
                        foreach (int g in owned)
                            if (g >= 0 && g < cf.Count)
                            {
                                (removedGiven[slot] ??= new()).Add(g);
                                (_userRest[slot] ??= new()).Add(g);
                            }

            // ── Ruling C107: the half-bar rests before imitative entries ──
            // An odd rest of minims takes the second half of the given note
            // before the removed ones: the voice's figure there is prescribed
            // a single note, and that note stops at the half (SlotLength reads
            // _voiceGivenEnd). Skipped where the given note is already removed
            // or prescribed (a hand-built plan; the planner keeps clear), or the
            // voice is not florid.
            _voiceGivenEnd = new long[]?[voiceCount];
            var halfRests = new List<(int Slot, int Given)>();
            if (_req.ImitationPlans is { Count: > 0 } halfRestPoints)
                foreach (var point in halfRestPoints)
                    foreach (var entry in point.Entries)
                    {
                        int h = entry.HalfRestGivenIndex(point.FirstGivenIndex);
                        int s = entry.Slot;
                        if (h < 0 || h >= cf.Count || s < 0 || s >= voiceCount) continue;
                        if (_req.FreeSlots[s].Species != SpeciesLevel.Florid) continue;
                        if (removedGiven[s]?.Contains(h) == true) continue;
                        // C203 first amendment: before a statement whose rest reaches back into
                        // the cadence, the arrival's one note is left at its bar's middle.
                        if (prescriptions[s]?.TryGetValue(h, out var held) == true
                            && !(entry.RestReachesBeforeThePoint && held is GivenNoteRhythm.SingleNote or GivenNoteRhythm.TwoNotes)) continue;
                        (prescriptions[s] ??= new())[h] = GivenNoteRhythm.SingleNote;
                        var ends = _voiceGivenEnd[s] ??= Enumerable.Repeat(long.MaxValue, cf.Count).ToArray();
                        ends[h] = givenSpans[h].Start + givenSpans[h].Length / 2;
                        halfRests.Add((s, h));
                    }

            // ── Ruling C175 (2026-12-06): a voice's last note before a rest ──
            // The given note before a voice's removed ones is prescribed a single note
            // (a semibreve where the given note is a bar), so that the voice ends on a
            // note held from the bar's start to the rest, as Palestrina's voices do in
            // 96.8% of their 13,664 exits. A plan's one tone at that given note (a
            // close's tone, pinned at its first or its last attack) is then the note
            // held. Skipped where a plan prescribes that given note's rhythm or pins
            // more than one tone in it (a cadence's own figure stands), where the rest
            // does not follow at once, and for a voice that is not florid.
            // Ruling C178 (2026-12-07): the same bars marked, whatever their rhythm, for the
            // price on the note the voice ends on there.
            // Ruling C177 second amendment (2026-12-09, an experiment): a rest before an
            // entry that ends at the middle of the entry's bar begins, where it is one
            // minim long, with that bar itself; the bar counts as a rested one here, so
            // that the bar before it is the voice's last before the rest. Without such an
            // entry the removed given notes stand as they are.
            // C177 third amendment: the same for a rest at a seam that ends at the middle
            // of its last bar.
            // C180 seventh amendment: the same for the minim of rest a voice of a full
            // cadence is given after the arrival's note (a plan entry at a line ending that
            // fixes no tone and prescribes that bar a minim of rest and a note).
            var restedForExit = removedGiven;
            bool entriesAtBarMiddle = _req.ImitationPlans is { Count: > 0 } middlePointsThere
                && middlePointsThere.Any(pt => pt.Entries.Any(e => e.EntryAtBarMiddle));
            List<(int Slot, int Given)>? restsAfterAnArrival = null;
            if (_req.CadencePlans is { Count: > 0 } breathPlans)
                foreach (var entry in breathPlans)
                {
                    if (!entry.LineEnding) continue;
                    foreach (var vp in entry.Voices)
                        if (vp.Pins.Count == 0 && vp.RestGiven is null && vp.Slot >= 0 && vp.Slot < voiceCount)
                            foreach (var sh in vp.Shapes)
                                if (sh.Shape == GivenNoteRhythm.RestThenNote && sh.GivenIndex >= 0 && sh.GivenIndex < cf.Count)
                                    (restsAfterAnArrival ??= new()).Add((vp.Slot, sh.GivenIndex));
                }
            if (entriesAtBarMiddle || seamRestsEndingAtBarMiddle is not null || restsAfterAnArrival is not null)
            {
                restedForExit = new HashSet<int>?[voiceCount];
                for (int s = 0; s < voiceCount; s++)
                    if (removedGiven[s] is { } gone) restedForExit[s] = new HashSet<int>(gone);
                if (entriesAtBarMiddle)
                    foreach (var point in _req.ImitationPlans!)
                        foreach (var entry in point.Entries)
                            if (entry.EntryAtBarMiddle && entry.Slot >= 0 && entry.Slot < voiceCount
                                && entry.EntryGivenIndex >= 0 && entry.EntryGivenIndex < cf.Count)
                                (restedForExit[entry.Slot] ??= new()).Add(entry.EntryGivenIndex);
                if (seamRestsEndingAtBarMiddle is not null)
                    foreach (var (slot, given) in seamRestsEndingAtBarMiddle)
                        (restedForExit[slot] ??= new()).Add(given);
                if (restsAfterAnArrival is not null)
                    foreach (var (slot, given) in restsAfterAnArrival)
                        (restedForExit[slot] ??= new()).Add(given);
            }
            _lastBarBeforeRest = null;
            if (ProbeLastNotePricePerBit > 0 && ProbeLastNoteTable is not null)
                for (int s = 0; s < voiceCount; s++)
                {
                    if (restedForExit[s] is not { Count: > 0 } resting) continue;
                    if (_req.FreeSlots[s].Species != SpeciesLevel.Florid) continue;
                    foreach (int rested in resting)
                    {
                        int g = rested - 1;
                        if (g < 0 || g >= cf.Count || resting.Contains(g)) continue;
                        if (givenSpans[g].Start + givenSpans[g].Length != givenSpans[rested].Start) continue;
                        _lastBarBeforeRest ??= new bool[voiceCount][];
                        (_lastBarBeforeRest[s] ??= new bool[cf.Count])[g] = true;
                    }
                }

            _lastNoteBeforeRestWhole = 0;
            _exitBar = null;
            if (ProbeLastNoteBeforeRestWhole)
            {
                // The second writing (MultiVoiceComposer): a free bar is not prescribed;
                // a note in it that is not the one note held from its start to its end
                // pays LastNoteBeforeRestNotWholePrice, so it is written only where no
                // such note is admitted.
                bool preferredOnly = ProbeLastNoteBeforeRestPreferredOnly;
                // (slot, given) → the one planned tone there, or int.MinValue where a
                // plan pins several tones or a tone at a later attack.
                var planTone = new Dictionary<(int Slot, int Given), int>();
                void Pinned(int slot, Cadences.PlannedPitch pin)
                {
                    var key = (slot, pin.GivenIndex);
                    bool oneAttack = pin.AttackOrdinal is 0 or -1;
                    if (!planTone.TryGetValue(key, out int standing))
                        planTone[key] = oneAttack ? pin.Pitch : int.MinValue;
                    else if (!oneAttack || standing != pin.Pitch)
                        planTone[key] = int.MinValue;
                }
                if (_req.CadencePlans is { Count: > 0 } exitCadences)
                    foreach (var entry in exitCadences)
                        foreach (var vp in entry.Voices)
                            foreach (var pin in vp.Pins) Pinned(vp.Slot, pin);
                if (_req.ImitationPlans is { Count: > 0 } exitPoints)
                    foreach (var point in exitPoints)
                        foreach (var entry in point.Entries)
                            foreach (var pin in entry.Pins) Pinned(entry.Slot, pin);
                for (int s = 0; s < voiceCount; s++)
                {
                    if (restedForExit[s] is not { Count: > 0 } gone) continue;
                    if (_req.FreeSlots[s].Species != SpeciesLevel.Florid) continue;
                    foreach (int rested in gone)
                    {
                        int g = rested - 1;
                        if (g < 0 || g >= cf.Count || gone.Contains(g)) continue;
                        if (givenSpans[g].Start + givenSpans[g].Length != givenSpans[rested].Start) continue;
                        if (planTone.TryGetValue((s, g), out int tone) && tone == int.MinValue) continue;
                        if (prescriptions[s]?.TryGetValue(g, out var planned) == true)
                        {
                            // A close opened at the bar's middle (two notes, the close's
                            // tone pinned on the first) is closed again: the voice rests
                            // next, so its closing tone is held.
                            if (planned == GivenNoteRhythm.TwoNotes && planTone.ContainsKey((s, g)))
                                prescriptions[s]![g] = GivenNoteRhythm.SingleNote;
                            else if (planned != GivenNoteRhythm.SingleNote) continue;
                        }
                        else if (preferredOnly && !planTone.ContainsKey((s, g)))
                        {
                            // The bar stays free; a note in it that is not the one note
                            // held from its start to its end pays (EnumerateNotes).
                            _exitBar ??= new bool[voiceCount][];
                            (_exitBar[s] ??= new bool[cf.Count])[g] = true;
                        }
                        else (prescriptions[s] ??= new())[g] = GivenNoteRhythm.SingleNote;
                        _lastNoteBeforeRestWhole++;
                    }
                }
            }

            // ── Ruling C105: the planned suspension figures' rhythm ──
            // The held voice's preparation given note takes the sung
            // preparation (the second minim tied over) and the strike's given
            // note the suspension shape (the held half, the resolution on the
            // weak half) — as the FIRST CHOICE of its figure decisions, not a
            // prescription: forced, a held voice composed after its striker
            // had no way out where the voices already written left the hold no
            // room (measured: 0 of 8 pieces solved, 2 of 8 with the rhythm
            // alone). A figure whose voices are not florid, or whose given
            // notes another plan already prescribes, removes or pins, is
            // dropped here (the planner keeps clear of them; a hand-built list
            // need not).
            _figureAt.Clear();
            _strikeAtGiven.Clear();
            _figurePreferred.Clear();
            _figureFailures.Clear();
            var acceptedFigures = new List<Suspensions.SuspensionFigurePlan>();
            if (_req.SuspensionFigures is { Count: > 0 } figurePlans)
            {
                var pinnedGiven = new HashSet<(int Slot, int Given)>();
                if (_req.CadencePlans is { Count: > 0 } pinPlans)
                    foreach (var entry in pinPlans)
                        foreach (var vp in entry.Voices)
                            foreach (var pin in vp.Pins) pinnedGiven.Add((vp.Slot, pin.GivenIndex));
                if (_req.ImitationPlans is { Count: > 0 } pinPoints)
                    foreach (var point in pinPoints)
                        foreach (var entry in point.Entries)
                            foreach (var pin in entry.Pins) pinnedGiven.Add((entry.Slot, pin.GivenIndex));
                var taken = new HashSet<(int Slot, int Given)>();
                bool Free(int slot, int g)
                    => _req.FreeSlots[slot].Species == SpeciesLevel.Florid
                       && removedGiven[slot]?.Contains(g) != true
                       && prescriptions[slot]?.ContainsKey(g) != true
                       && !pinnedGiven.Contains((slot, g))
                       && !taken.Contains((slot, g));
                foreach (var fig in figurePlans)
                {
                    int g = fig.GivenIndex, h = fig.HeldSlot, s = fig.StrikerSlot;
                    if (g < 1 || g >= cf.Count || h < 0 || h >= voiceCount || s < 0 || s >= voiceCount || h == s)
                        continue;
                    if (!Free(h, g - 1) || !Free(h, g) || !Free(s, g)) continue;
                    if (prescriptions[s]?.TryGetValue(g - 1, out var sPrev) == true && VoiceRhythmGrid.ShapeTiesOver(sPrev))
                        continue;
                    taken.Add((h, g - 1));
                    taken.Add((h, g));
                    taken.Add((s, g));
                    acceptedFigures.Add(fig);
                }
            }

            // ── Ruling C156 fourth amendment: the planned chordal blocks ──
            // (An experiment on a switch.) Over a block's given notes every
            // florid voice is prescribed the block's rhythm figure, so all the
            // voices strike together; the block's price on a tone that keeps the
            // sonority from being a complete triad is read in the candidate
            // ranking (BlockTriadPrice). A block is taken whole or not at all:
            // one that meets a given note where any voice is rested, prescribed,
            // pinned or part of an accepted suspension figure is dropped (the
            // planner keeps clear of them; a hand-built list need not).
            _blockGiven = new bool[cf.Count];
            _blockTriadPrice = Math.Max(0, _req.ChordalBlockTriadPrice);
            // C169: the sounding given voices that stand as the user's notes, where the
            // blocks are placed by the sounding melody (0 otherwise).
            _blockVoices = voiceCount + _req.FixedVoices.Count(f => f.Sounding && f.JudgePairwise && !f.UserNotes)
                + Math.Max(0, _req.ChordalBlockGivenVoices);
            if (_req.ChordalBlocks is { Count: > 0 } blockPlans)
            {
                var held = new HashSet<(int Slot, int Given)>();
                if (_req.CadencePlans is { Count: > 0 } blockCadences)
                    foreach (var entry in blockCadences)
                        foreach (var vp in entry.Voices)
                            foreach (var pin in vp.Pins) held.Add((vp.Slot, pin.GivenIndex));
                if (_req.ImitationPlans is { Count: > 0 } blockPoints)
                    foreach (var point in blockPoints)
                        foreach (var entry in point.Entries)
                            foreach (var pin in entry.Pins) held.Add((entry.Slot, pin.GivenIndex));
                foreach (var fig in acceptedFigures)
                {
                    held.Add((fig.HeldSlot, fig.GivenIndex - 1));
                    held.Add((fig.HeldSlot, fig.GivenIndex));
                    held.Add((fig.StrikerSlot, fig.GivenIndex));
                }
                foreach (var block in blockPlans)
                {
                    int first = block.FirstGivenIndex, end = block.EndGivenIndex;
                    // C169 first amendment: a block the user chose at the piece's opening phrase
                    // begins on the first given note (the planner's own never do).
                    if (first < 0 || end > cf.Count || block.Shapes.Count == 0) continue;
                    bool clear = true;
                    for (int s = 0; s < voiceCount && clear; s++)
                    {
                        if (_req.FreeSlots[s].Species != SpeciesLevel.Florid) { clear = false; break; }
                        // A figure tied over into the block's first given note
                        // cannot stand before a figure struck at its start.
                        if (prescriptions[s]?.TryGetValue(first - 1, out var before) == true && VoiceRhythmGrid.ShapeTiesOver(before))
                            clear = false;
                        for (int g = first; g < end && clear; g++)
                            if (removedGiven[s]?.Contains(g) == true || prescriptions[s]?.ContainsKey(g) == true
                                || held.Contains((s, g)) || _blockGiven[g])
                                clear = false;
                    }
                    if (!clear) continue;
                    for (int g = first; g < end; g++)
                    {
                        _blockGiven[g] = true;
                        for (int s = 0; s < voiceCount; s++)
                            (prescriptions[s] ??= new())[g] = block.Shapes[g - first];
                    }
                }
            }

            // ── Each free voice's own slot list (STATIC voices only, C27 2a) ──
            // A florid voice's figures are search decisions now: it builds no
            // pre-drawn slot list. Species voices keep the exact path they had.
            var slotLists = new IReadOnlyList<VoiceRhythmSlot>?[voiceCount];
            _writesOneToOne = new bool[voiceCount];
            _dyn = new bool[voiceCount];
            _figureOf = new GivenNoteRhythm?[voiceCount][];
            _noteMode = ProbeNoteLengths is not null ? new bool[voiceCount][] : null;
            _figureForced = new bool[voiceCount][];
            _givenRemoved = new bool[voiceCount][];
            // Ruling C124: approved kept music is placed without judgment.
            _keptFigureForced = _req.Kept is not null ? new bool[voiceCount][] : null;
            _keptNoteMode = null;
            _keptNoteCrotchets = null;
            for (int v = 0; v < voiceCount; v++)
            {
                _dyn[v] = _req.FreeSlots[v].Species == SpeciesLevel.Florid;
                _writesOneToOne[v] = _req.FreeSlots[v].Species == SpeciesLevel.OneToOne;
                if (_dyn[v])
                {
                    if (_req.FreeSlots[v].FloridShapeChooser is null)
                        throw new ArgumentNullException(nameof(_req.FreeSlots),
                            "the florid mixture needs a shape chooser (ruling C10-11)");
                    _figureOf[v] = new GivenNoteRhythm?[cf.Count];
                    if (_noteMode is not null) _noteMode[v] = new bool[cf.Count];
                    _figureForced[v] = new bool[cf.Count];
                    _givenRemoved[v] = new bool[cf.Count];
                    if (removedGiven[v] is { } removedSet)
                        foreach (int g in removedSet)
                            if (g >= 0 && g < cf.Count) _givenRemoved[v][g] = true;
                    if (prescriptions[v] is { } presc)
                        foreach (var (g, shape) in presc)
                            if (g >= 0 && g < cf.Count && !_givenRemoved[v][g])
                            { _figureOf[v][g] = shape; _figureForced[v][g] = true; }
                    // Ruling C123: the kept music's rhythm, before the given note
                    // the continuation starts at, wins over every plan's — the
                    // voice writes again exactly what it wrote. A given note it
                    // took no figure at, or one the plans now rest at, is left
                    // to the plans.
                    if (_req.Kept is { } keep && v < keep.Voices.Count && keep.Voices[v] is { } keptVoice)
                    {
                        if (_keptFigureForced is not null) _keptFigureForced[v] = new bool[cf.Count];
                        var userStarts = keptVoice.FixedStarts;
                        for (int g = 0; g < cf.Count && g < keptVoice.Figures.Count; g++)
                        {
                            // C124 first amendment: a given note holding a note
                            // the user set is fixed wherever it lies.
                            bool userFixedHere = userStarts is { Count: > 0 }
                                && userStarts.Any(s => s >= givenSpans[g].Start && s < givenSpans[g].Start + givenSpans[g].Length);
                            if (g >= keep.BeforeGivenIndex && !userFixedHere) continue;
                            // C124 second amendment: the user's notes stand here; the
                            // voice rests, whatever it wrote before.
                            if (_userRest[v]?.Contains(g) == true) continue;
                            bool approvedHere = givenSpans[g].Start < keep.FixedBeforeChronons || userFixedHere;
                            // Ruling C171: a bar the kept voice wrote note by note takes no
                            // bar rhythm, a plan's or its own Figures entry's (which names
                            // none): it is written note by note again (NoteModeBar), each
                            // kept note at its own length (EnumerateNotes).
                            if (_noteMode is not null && keptVoice.NoteMode is { } byNote && g < byNote.Count && byNote[g]
                                && keptVoice.Figures[g] is not null)
                            {
                                if (approvedHere) _givenRemoved[v][g] = false;
                                if (_givenRemoved[v][g]) continue;
                                _figureOf[v][g] = null;
                                _figureForced[v][g] = false;
                                ((_keptNoteMode ??= new bool[voiceCount][])[v] ??= new bool[cf.Count])[g] = true;
                                continue;
                            }
                            if (keptVoice.Figures[g] is GivenNoteRhythm keptShape)
                            {
                                // C124: approved music's rhythm wins over an entry
                                // delay or a planned rest drawn again.
                                if (approvedHere) _givenRemoved[v][g] = false;
                                if (_givenRemoved[v][g]) continue;
                                _figureOf[v][g] = keptShape;
                                _figureForced[v][g] = true;
                                if (approvedHere && _keptFigureForced is not null) _keptFigureForced[v][g] = true;
                            }
                            else if (approvedHere)
                            {
                                // C124: the approved voice rested at this given
                                // note; it rests there still.
                                _givenRemoved[v][g] = true;
                                _figureOf[v][g] = null;
                                _figureForced[v][g] = false;
                            }
                        }
                    }
                    continue;
                }
                // The grid seed is salted per voice: a florid chooser draws on
                // (seed, given note), and without the salt every florid voice
                // would write the SAME rhythm shapes — homorhythm by accident.
                // Pure arithmetic on the request seed, so determinism holds.
                long gridSeed = unchecked(_req.Seed + 0x51ED2701A4B1C963L * v);
                slotLists[v] = VoiceRhythmGrid.Build(
                    givenSpans, _req.FreeSlots[v].Species, phraseOf,
                    _req.FreeSlots[v].FloridShapeChooser, gridSeed,
                    prescriptions[v]);
                // The entry delay (C20): the removed opening slots ARE the
                // voice's rest — it enters at its planned given note.
                if (removedGiven[v] is { Count: > 0 } removed)
                    slotLists[v] = slotLists[v]!.Where(s => !removed.Contains(s.GivenIndex)).ToList();
            }

            // ── The union grid ──
            var starts = new SortedSet<long>();
            foreach (var span in givenSpans) starts.Add(span.Start);
            for (int v = 0; v < voiceCount; v++)
                if (slotLists[v] is { } list)
                    foreach (var s in list)
                        if (s.Start >= givenSpans[0].Start && s.Start < _pieceEnd) starts.Add(s.Start);

            // C27 Phase 2a: a dynamic voice contributes the SUPERSET lattice —
            // every attack point of every figure at its free given notes, and
            // the prescribed figure's own points at its prescribed ones. The
            // columns stay a fixed precomputed array; which points the voice
            // actually attacks is decided in the search.
            var allShapes = (GivenNoteRhythm[])Enum.GetValues(typeof(GivenNoteRhythm));
            for (int v = 0; v < voiceCount; v++)
            {
                if (!_dyn[v]) continue;
                for (int g = 0; g < cf.Count; g++)
                {
                    if (_givenRemoved[v][g]) continue;
                    if (_figureForced[v][g])
                    {
                        foreach (var (num, den, _) in VoiceRhythmGrid.AttacksOf(_figureOf[v][g]!.Value))
                        {
                            long s = givenSpans[g].Start + givenSpans[g].Length * num / den;
                            if (s >= givenSpans[0].Start && s < _pieceEnd) starts.Add(s);
                        }
                        continue;
                    }
                    foreach (var shape in allShapes)
                        foreach (var (num, den, _) in VoiceRhythmGrid.AttacksOf(shape))
                        {
                            long s = givenSpans[g].Start + givenSpans[g].Length * num / den;
                            if (s >= givenSpans[0].Start && s < _pieceEnd) starts.Add(s);
                        }
                }
            }
            for (int v = 0; v < voiceCount; v++)
                if (breathGroups[v] is { } groups)
                    foreach (var group in groups)
                        foreach (var b in group)
                            if (b.StartChronons >= givenSpans[0].Start && b.StartChronons < _pieceEnd)
                                starts.Add(b.StartChronons);
            // C107: a half-bar rest's own start is a column, so the other
            // voices are judged against its silence from exactly there.
            foreach (var (s, h) in halfRests)
                starts.Add(_voiceGivenEnd[s]![h]);
            // C124 second amendment: every attack and release of the user's own
            // notes is a column, so the voices around them are judged against
            // each of their notes.
            for (int f = 1; f < _req.FixedVoices.Count; f++)
                if (_req.FixedVoices[f].UserNotes)
                    foreach (var e in _req.FixedVoices[f].Events)
                    {
                        if (e.StartChronons >= givenSpans[0].Start && e.StartChronons < _pieceEnd) starts.Add(e.StartChronons);
                        long end = e.StartChronons + e.LengthChronons;
                        if (end >= givenSpans[0].Start && end < _pieceEnd) starts.Add(end);
                    }
            // Seam bridge tones (C34 item 1) start at the boundary gap's own
            // opening — an injected gap column exactly like a breath tone's
            // (it classifies to the upcoming given note). With no other
            // injected start in the gap the one column spans the whole gap;
            // a Form B pre-statement sharing the gap shortens it — either
            // way the seam carries sound.
            if (_req.SeamPlans is { Count: > 0 } seamStartPlans)
                foreach (var seam in seamStartPlans)
                {
                    if (seam.Bridges.Count == 0) continue;
                    if (seam.GapEndChronons > seam.GapStartChronons
                        && seam.GapStartChronons >= givenSpans[0].Start
                        && seam.GapStartChronons < _pieceEnd)
                        starts.Add(seam.GapStartChronons);
                }

            var startList = starts.ToArray();
            _columns = new Column[startList.Length];
            for (int u = 0; u < startList.Length; u++)
            {
                long start = startList[u];
                int g = GivenIndexAt(givenSpans, start);
                // A start inside the silence AFTER a given note is a
                // phrase-breath column (a Form B pre-statement, C20.5): it
                // belongs to the UPCOMING given note and its phrase, carries
                // none of the cadence flags (it stands before the phrase's
                // first cantus position), and its length runs to the next
                // start — there is no sounding given note to clamp against.
                bool inGap = start >= _givenEnd[g] && g + 1 < cf.Count;
                int gi = inGap ? g + 1 : g;
                long next = u + 1 < startList.Length ? startList[u + 1] : _pieceEnd;
                // Clamped to the given note's own end so a column never runs
                // through the rest that follows it (see _givenEnd).
                long length = (inGap ? next : Math.Min(next, _givenEnd[gi])) - start;
                _columns[u] = new Column(start, length, phraseOf[gi],
                    !inGap && givenFirst[gi], !inGap && givenLast[gi],
                    !inGap && givenPenult[gi], gi);
            }
            int n = _columns.Length;

            _firstColumnOfGiven = new int[cf.Count + 1];
            for (int g = cf.Count; g >= 0; g--) _firstColumnOfGiven[g] = n;
            for (int u = n - 1; u >= 0; u--) _firstColumnOfGiven[_columns[u].GivenIndex] = u;
            // A given note with no column of its own (possible only if a voice's
            // grid skipped it) inherits the next one's first column, so ranges
            // stay well ordered.
            for (int g = cf.Count - 1; g >= 0; g--)
                if (_firstColumnOfGiven[g] > _firstColumnOfGiven[g + 1])
                    _firstColumnOfGiven[g] = _firstColumnOfGiven[g + 1];

            // ── The fixed voices' sounding pitch and their own neighbours ──
            _fixedPitch = new int?[_req.FixedVoices.Count][];
            _fixedPrevPitch = new int?[_req.FixedVoices.Count][];
            _fixedNextPitch = new int?[_req.FixedVoices.Count][];
            _fixedAttacksHere = new bool[_req.FixedVoices.Count][];
            for (int f = 0; f < _req.FixedVoices.Count; f++)
            {
                var pitch = new int?[n];
                var prev = new int?[n];
                var next = new int?[n];
                var attacks = new bool[n];
                // The rhythm-bearing voice is read through its breath
                // articulations (C15): the tone governs across the breath.
                var events = f == 0 ? cf : _req.FixedVoices[f].Events;
                for (int u = 0; u < n; u++)
                {
                    long t = _columns[u].Start;
                    for (int e = 0; e < events.Count; e++)
                    {
                        var ev = events[e];
                        if (ev.StartChronons > t || t >= ev.StartChronons + ev.LengthChronons) continue;
                        pitch[u] = ev.Pitch;
                        prev[u] = e > 0 ? events[e - 1].Pitch : null;
                        next[u] = e + 1 < events.Count ? events[e + 1].Pitch : null;
                        attacks[u] = ev.StartChronons == t;
                        break;
                    }
                }
                _fixedPitch[f] = pitch;
                _fixedPrevPitch[f] = prev;
                _fixedNextPitch[f] = next;
                _fixedAttacksHere[f] = attacks;
            }

            // ── Per-voice start tables over the union grid ──
            _startsHere = new bool[voiceCount][]; _dynNext = new int[voiceCount][]; _dynSounding = new int[voiceCount][];
            _nextStart = new int[voiceCount][];
            _prevStart = new int[voiceCount][];
            _soundingStart = new int[voiceCount][];
            _slotIsStrong = new bool[voiceCount][];
            _firstStart = new int[voiceCount];
            var columnOf = new Dictionary<long, int>(n);
            for (int u = 0; u < n; u++) columnOf[_columns[u].Start] = u;

            // C27 Phase 2a: the per-(given, figure) attack table over the
            // union grid, from the SAME AttacksOf table the slot builder uses.
            // An entry is null where the lattice holds no column for one of
            // the figure's attacks — a prescribed given carries only its own
            // figure's points, and a texture with no dynamic voice carries
            // none of them; such an entry is simply never a candidate.
            int shapeKinds = allShapes.Length == 0 ? 0
                : allShapes.Max(s => (int)s) + 1;
            _figureTable = new FigureAttack[]?[cf.Count][];
            for (int g = 0; g < cf.Count; g++)
            {
                _figureTable[g] = new FigureAttack[]?[shapeKinds];
                foreach (var shape in allShapes)
                {
                    var pattern = VoiceRhythmGrid.AttacksOf(shape);
                    var attacks = new FigureAttack[pattern.Length];
                    bool complete = true;
                    for (int a = 0; a < pattern.Length && complete; a++)
                    {
                        var (num, den, strongAt) = pattern[a];
                        long s = givenSpans[g].Start + givenSpans[g].Length * num / den;
                        if (!columnOf.TryGetValue(s, out int u)) { complete = false; break; }
                        bool ties = a == pattern.Length - 1
                            && VoiceRhythmGrid.ShapeTiesOver(shape)
                            && _givenAbuts[g];
                        attacks[a] = new FigureAttack(u, strongAt, ties);
                    }
                    _figureTable[g][(int)shape] = complete ? attacks : null;
                }
            }

            // ── Ruling C105: the figures' columns ──
            {
                var resolved = new List<(Suspensions.SuspensionFigurePlan, int, int, int)>(acceptedFigures.Count);
                foreach (var fig in acceptedFigures)
                {
                    int g = fig.GivenIndex;
                    if (_figureTable[g - 1][(int)GivenNoteRhythm.TwoNotesTied] is not { Length: 2 } prep
                        || _figureTable[g][(int)GivenNoteRhythm.SuspensionAttack] is not { Length: 1 } held
                        || _firstColumnOfGiven[g] >= n)
                        continue;
                    int index = resolved.Count;
                    var cols = (PrepCol: prep[1].Col, StrikeCol: _firstColumnOfGiven[g], ResolutionCol: held[0].Col);
                    resolved.Add((fig, cols.PrepCol, cols.StrikeCol, cols.ResolutionCol));
                    _figureAt[(fig.HeldSlot, cols.PrepCol)] = index;
                    _figureAt[(fig.HeldSlot, cols.ResolutionCol)] = index;
                    _figureAt[(fig.StrikerSlot, cols.StrikeCol)] = index;
                    // C113: a striker drawn to move at the resolution has a
                    // pitch requirement there (a step or a leap from its
                    // strike note). The striker's (slot, given) is the
                    // figure's own, so no other figure's column stands here.
                    if (fig.StrikerAtResolution != Suspensions.StrikerMotion.Hold && !ProbeAgentAtResolutionOff)
                        _figureAt[(fig.StrikerSlot, cols.ResolutionCol)] = index;
                    _strikeAtGiven[(fig.StrikerSlot, g)] = index;
                    _figurePreferred[(fig.HeldSlot, g - 1)] = (GivenNoteRhythm.TwoNotesTied, index);
                    _figurePreferred[(fig.HeldSlot, g)] = (GivenNoteRhythm.SuspensionAttack, index);
                }
                _figures = resolved.ToArray();
                _figureAbandoned = new bool[_figures.Length];
                ProbeFiguresSettled?.Invoke(_req.SuspensionFigures?.Count ?? 0, _figures.Length, -1, -1);
            }

            // ── Ruling C123: the kept music's pitches ──
            // Each kept note before the continuation's given note is the only
            // pitch its decision enumerates; every gate still judges it, so a
            // kept note the changed line no longer allows ends the run where it
            // stands (the composer then backs up further).
            _keptPitch = null;
            _keptFixedCol = null;
            if (_req.Kept is { } keepPitches)
            {
                long keepEnd = keepPitches.BeforeGivenIndex < cf.Count
                    ? givenSpans[keepPitches.BeforeGivenIndex].Start : long.MaxValue;
                for (int v = 0; v < voiceCount && v < keepPitches.Voices.Count; v++)
                {
                    if (keepPitches.Voices[v] is not { } keptVoice) continue;
                    foreach (var e in keptVoice.Events)
                    {
                        // C124 first amendment: a note the user set is kept and
                        // fixed wherever it lies, kept music's end or not.
                        bool userFixed = keptVoice.FixedStarts is { Count: > 0 } userStarts && userStarts.Contains(e.StartChronons);
                        if ((e.StartChronons >= keepEnd && !userFixed) || !columnOf.TryGetValue(e.StartChronons, out int u)) continue;
                        _keptPitch ??= new int?[voiceCount][];
                        (_keptPitch[v] ??= new int?[n])[u] = e.Pitch;
                        // Ruling C171: a kept note struck in a bar written note by note
                        // keeps its length too (a whole number of crotchets, as every
                        // note so written has).
                        long crotchetLength = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
                        if (_keptNoteMode?[v] is { } keptByNote && keptByNote[_columns[u].GivenIndex]
                            && e.LengthChronons > 0 && e.LengthChronons % crotchetLength == 0)
                            ((_keptNoteCrotchets ??= new int[voiceCount][])[v] ??= new int[n])[u] = (int)(e.LengthChronons / crotchetLength);
                        // C124: approved music, and the user's own notes, are
                        // placed without judgment.
                        if (userFixed || e.StartChronons < keepPitches.FixedBeforeChronons)
                        {
                            _keptFixedCol ??= new bool[voiceCount][];
                            (_keptFixedCol[v] ??= new bool[n])[u] = true;
                        }
                    }
                }
            }

            _slotRunsPast = new bool[voiceCount][];
            _slotSubdivIndex = new int[voiceCount][];
            _slotSubdivCount = new int[voiceCount][];
            for (int v = 0; v < voiceCount; v++)
            {
                var here = new bool[n];
                var strong = new bool[n];
                var runsPast = new bool[n];
                // The florid grammar's subdivision fields (2026-08-02): which
                // of its given note's attacks this slot is, and how many that
                // given note has. −1 where this voice starts no note.
                var subIndex = new int[n];
                var subCount = new int[n];
                for (int u = 0; u < n; u++) { subIndex[u] = -1; subCount[u] = -1; }
                if (slotLists[v] is { } slotList)
                {
                    var perGiven = new Dictionary<int, int>();
                    foreach (var s in slotList)
                        perGiven[s.GivenIndex] = perGiven.TryGetValue(s.GivenIndex, out int c) ? c + 1 : 1;
                    var ordinal = new Dictionary<int, int>();
                    foreach (var s in slotList)
                        if (columnOf.TryGetValue(s.Start, out int u))
                        {
                            here[u] = true; strong[u] = s.IsStrong; runsPast[u] = s.RunsPastItsGivenNote;
                            int o = ordinal.TryGetValue(s.GivenIndex, out int prev0) ? prev0 : 0;
                            ordinal[s.GivenIndex] = o + 1;
                            subIndex[u] = o;
                            subCount[u] = perGiven[s.GivenIndex];
                        }
                }
                else
                {
                    // A dynamic voice (C27 2a): only its PRESCRIBED figures are
                    // marked here; its free given notes' marks are written and
                    // cleared by the figure decisions in the search.
                    for (int g = 0; g < cf.Count; g++)
                    {
                        if (!_figureForced[v][g]) continue;
                        var attacks = _figureTable[g][(int)_figureOf[v][g]!.Value];
                        if (attacks is null) continue;
                        for (int a = 0; a < attacks.Length; a++)
                        {
                            var at = attacks[a];
                            here[at.Col] = true; strong[at.Col] = at.IsStrong;
                            runsPast[at.Col] = at.RunsPast;
                            subIndex[at.Col] = a; subCount[at.Col] = attacks.Length;
                        }
                    }
                }
                // The Form B pre-statement attacks (C20.5): injected starts in
                // the phrase-breath columns. Each pre-statement is its own
                // subdivision group — it divides the silent semibreve, not a
                // given note.
                if (breathGroups[v] is { } preGroups)
                    foreach (var group in preGroups)
                        for (int b = 0; b < group.Count; b++)
                            if (columnOf.TryGetValue(group[b].StartChronons, out int u))
                            {
                                here[u] = true;
                                strong[u] = group[b].IsStrong;
                                subIndex[u] = b;
                                subCount[u] = group.Count;
                            }
                // Seam bridge attacks (C34 item 1): the injected gap column
                // is a real attack for the bridging voice — one strong tone,
                // its own subdivision group of one (the pre-statement
                // pattern; it divides the seam gap, not a given note).
                if (_req.SeamPlans is { Count: > 0 } seamMarkPlans)
                    foreach (var seam in seamMarkPlans)
                    {
                        if (seam.GapEndChronons <= seam.GapStartChronons) continue;
                        foreach (var bridge in seam.Bridges)
                        {
                            if (bridge.Slot != v) continue;
                            if (columnOf.TryGetValue(seam.GapStartChronons, out int u))
                            {
                                here[u] = true;
                                strong[u] = true;
                                subIndex[u] = 0;
                                subCount[u] = 1;
                            }
                        }
                    }

                _startsHere[v] = here; ResetStartBounds(v);
                _slotIsStrong[v] = strong;
                _slotRunsPast[v] = runsPast;
                _slotSubdivIndex[v] = subIndex;
                _slotSubdivCount[v] = subCount;

                if (_dyn[v])
                {
                    // The positional arrays cannot be precomputed for a voice
                    // whose attacks are search state — the accessors scan the
                    // marks instead. Left null so a missed direct read fails
                    // fast rather than answering stale.
                    _nextStart[v] = null!;
                    _prevStart[v] = null!;
                    _soundingStart[v] = null!;
                    _firstStart[v] = -1;
                    continue;
                }

                var next = new int[n];
                int running = n;
                for (int u = n - 1; u >= 0; u--) { next[u] = running; if (here[u]) running = u; }
                _firstStart[v] = running;

                var sounding = new int[n];
                var prev = new int[n];
                int last = -1, beforeLast = -1;
                for (int u = 0; u < n; u++)
                {
                    if (here[u]) { beforeLast = last; last = u; }
                    sounding[u] = last;
                    prev[u] = beforeLast;
                }

                _nextStart[v] = next;
                _prevStart[v] = prev;
                _soundingStart[v] = sounding;
            }

            // ── The cadence plans' pitch pins, resolved to columns ──
            // A pin names (given note, attack ordinal) — ordinal −1 means the
            // voice's LAST attack in that given note. Resolution needs the
            // slot lists and the column map, so it runs last. C27 2a: a pin
            // naming a dynamic voice's FREE given note cannot resolve yet —
            // the figure decision resolves it; it is stored by given note.
            _pinnedPitch = new int?[voiceCount][];
            for (int v = 0; v < voiceCount; v++) _pinnedPitch[v] = new int?[n];
            // D124 Stage B: the dissonance-device identity captured at each
            // successful placement (byte = NoteRoles.DissonanceRole). Written
            // by TryPlace, read at emission; a later placement at the same
            // column overwrites, so the value always belongs to the committed
            // pitch. Pure record — no search decision ever reads it.
            _deviceOf = new byte[voiceCount][];
            for (int v = 0; v < voiceCount; v++) _deviceOf[v] = new byte[n];
            _pinsByGiven = new List<(int, int)>?[voiceCount][];
            _imitPinsByGiven = new List<(int, int)>?[voiceCount][];
            for (int v = 0; v < voiceCount; v++)
            {
                _pinsByGiven[v] = new List<(int, int)>?[cf.Count];
                _imitPinsByGiven[v] = new List<(int, int)>?[cf.Count];
            }
            _movingApproach = new Dictionary<int, MovingApproach>?[voiceCount];
            _chromaticTurnTones = null;
            if (_req.CadencePlans is { Count: > 0 } planList)
                foreach (var entry in planList)
                    foreach (var vp in entry.Voices)
                    {
                        if (vp.Slot < 0 || vp.Slot >= voiceCount) continue;
                        // Ruling C150: a binding plan is given up only at the higher limit.
                        if (vp.Binding && entry.Phrase >= 0 && entry.Phrase < _phraseCount)
                            _planBinding[vp.Slot][entry.Phrase] = true;
                        // Ruling C188: a yielding part is given up at the lower limit.
                        if (vp.Yielding && !entry.LineEnding && entry.Phrase >= 0 && entry.Phrase < _phraseCount)
                            _planYielding[vp.Slot][entry.Phrase] = true;
                        foreach (var pin in vp.Pins)
                        {
                            if (pin.ChromaticTurn) (_chromaticTurnTones ??= new()).Add((vp.Slot, pin.GivenIndex, pin.Pitch));
                            // C146 first amendment: an approach pin that moves before it
                            // gives up (only the piece's last close plans one).
                            // C181: and the approach to a cadence's sharpened note.
                            if (pin.Fallbacks is { } fallbacks && !pin.ClosingTone)
                                (_movingApproach[vp.Slot] ??= new())[pin.GivenIndex] = new MovingApproach(pin.GivenIndex,
                                    new[] { pin.Pitch }.Concat(fallbacks).ToArray(), pin.StepApproach);
                            if (_dyn[vp.Slot])
                            {
                                ResolveOrStoreDynamicPin(vp.Slot, pin.GivenIndex,
                                    pin.AttackOrdinal, pin.Pitch, imitation: false);
                                continue;
                            }
                            int col = ResolveStaticPin(
                                slotLists[vp.Slot]!, columnOf, pin.GivenIndex, pin.AttackOrdinal);
                            if (col >= 0) _pinnedPitch[vp.Slot][col] = pin.Pitch;
                        }
                    }

            // ── The imitation pins, resolved the same way (C20, engine 8) ──
            // Breath tones pin at their own injected columns; body tones walk
            // the voice's slot list by (given note, attack ordinal). A cadence
            // pin owns its column outright — the imitation pin yields.
            _imitationPinnedPitch = new int?[voiceCount][];
            for (int v = 0; v < voiceCount; v++) _imitationPinnedPitch[v] = new int?[n];
            if (_req.ImitationPlans is { Count: > 0 } imitationList)
                foreach (var point in imitationList)
                    foreach (var entry in point.Entries)
                    {
                        if (entry.Slot < 0 || entry.Slot >= voiceCount) continue;
                        foreach (var b in entry.BreathTones)
                            if (columnOf.TryGetValue(b.StartChronons, out int u))
                                _imitationPinnedPitch[entry.Slot][u] = b.Pitch;
                        foreach (var pin in entry.Pins)
                        {
                            if (_dyn[entry.Slot])
                            {
                                ResolveOrStoreDynamicPin(entry.Slot, pin.GivenIndex,
                                    pin.AttackOrdinal, pin.Pitch, imitation: true);
                                continue;
                            }
                            int col = ResolveStaticPin(
                                slotLists[entry.Slot]!, columnOf, pin.GivenIndex, pin.AttackOrdinal);
                            if (col >= 0 && _pinnedPitch[entry.Slot][col] is null)
                                _imitationPinnedPitch[entry.Slot][col] = pin.Pitch;
                        }
                    }

            // ── Ruling C74: the future-pin visibility map ──
            // The planned imitation BODY tones of every voice, as spans of
            // their given notes — what an earlier phase can know before the
            // pinned voice's figures exist. Breath tones and bridges stay
            // outside (they sound in the breath measure and the boundary
            // gap); the per-(slot, phrase) plan tone counts feed the C74
            // cheapest-entry relief.
            _futurePinSpans = new (long, long, int, bool, int)[voiceCount][];
            _plannedEntryTones = new int[voiceCount][];
            for (int v = 0; v < voiceCount; v++)
                _plannedEntryTones[v] = new int[Math.Max(1, _phraseCount)];
            {
                var pinLists = new List<(long, long, int, bool, int)>[voiceCount];
                for (int v = 0; v < voiceCount; v++) pinLists[v] = new();
                if (_req.ImitationPlans is { Count: > 0 } futureList)
                    foreach (var point in futureList)
                        foreach (var entry in point.Entries)
                        {
                            if (entry.Slot < 0 || entry.Slot >= voiceCount) continue;
                            if (point.Phrase >= 0 && point.Phrase < _phraseCount)
                                _plannedEntryTones[entry.Slot][point.Phrase] +=
                                    entry.Pins.Count + entry.BreathTones.Count;
                            foreach (var pin in entry.Pins)
                            {
                                if (pin.GivenIndex < 0 || pin.GivenIndex >= cf.Count) continue;
                                long spanEnd = _givenEnd[pin.GivenIndex];
                                long spanStart = spanEnd - _givenLengthChronons[pin.GivenIndex];
                                // C109: a tone in a later phrase of its point
                                // is abandoned under that phrase.
                                // (C203 first amendment: under its statement's own number.)
                                int pinPhrase = _req.SoggettoNotesKeptClear ? _entryKeyOfGiven[entry.Slot][pin.GivenIndex]
                                    : Math.Max(point.Phrase, _phraseOfGiven[pin.GivenIndex]);
                                // C203: the soggetto's bars have a prescribed rhythm, so each
                                // note's own time is known.
                                if (_req.SoggettoNotesKeptClear)
                                {
                                    var shape = entry.Shapes.Where(sh => sh.GivenIndex == pin.GivenIndex)
                                        .Select(sh => (GivenNoteRhythm?)sh.Shape).FirstOrDefault();
                                    long half = (spanEnd - spanStart) / 2;
                                    // C205: a note held over the bar line, and one after it.
                                    if (shape is { } holding && Imitation.ImitationPlanner.HoldsANote(holding))
                                    {
                                        if (Imitation.ImitationPlanner.TimeOf(pin,
                                                bar => entry.Shapes.Where(sh => sh.GivenIndex == bar).Select(sh => (GivenNoteRhythm?)sh.Shape).FirstOrDefault(),
                                                bar => bar >= 0 && bar < cf.Count ? (_givenEnd[bar] - _givenLengthChronons[bar], _givenLengthChronons[bar]) : null)
                                            is (var itsStart, var itsEnd)) (spanStart, spanEnd) = (itsStart, itsEnd);
                                    }
                                    else if (shape == GivenNoteRhythm.TwoNotes)
                                        (spanStart, spanEnd) = pin.AttackOrdinal == 1 ? (spanStart + half, spanEnd) : (spanStart, spanEnd - half);
                                    else if (shape == GivenNoteRhythm.RestThenNote) spanStart += half;
                                    else if (shape is { } barShape && barShape != GivenNoteRhythm.SingleNote
                                        && Imitation.ImitationPlanner.QuartersOf(barShape) is { } places && pin.AttackOrdinal >= 0 && pin.AttackOrdinal < places.Length)
                                    {
                                        long bar = spanStart, quarter = (spanEnd - spanStart) / 4;
                                        spanStart = bar + places[pin.AttackOrdinal].At * quarter;
                                        spanEnd = spanStart + places[pin.AttackOrdinal].Length * quarter;
                                    }
                                }
                                pinLists[entry.Slot].Add(
                                    (spanStart, spanEnd, pin.Pitch, pin.AttackOrdinal == 0, pinPhrase));
                            }
                        }
                for (int v = 0; v < voiceCount; v++)
                    _futurePinSpans[v] = pinLists[v].OrderBy(x => x.Item1).ToArray();
            }

            // ── C74 first amendment: the cadence plans' pins join the map ──
            // Every voice's planned cadence tones (approach, close, suspension
            // chain) as the same given-note spans, so an earlier-built free
            // voice is judged against the pinned tones before they exist. The
            // spans read the plans AFTER evasion realization, so a deflected
            // close governs at its rewritten pitch.
            _futureCadencePinSpans = new (long, long, int, bool, int)[voiceCount][];
            _approachSpans = null;
            {
                var pinLists = new List<(long, long, int, bool, int)>[voiceCount];
                for (int v = 0; v < voiceCount; v++) pinLists[v] = new();
                if (_req.CadencePlans is { Count: > 0 } futureCadences)
                    foreach (var entry in futureCadences)
                        foreach (var vp in entry.Voices)
                        {
                            if (vp.Slot < 0 || vp.Slot >= voiceCount) continue;
                            foreach (var pin in vp.Pins)
                            {
                                if (pin.GivenIndex < 0 || pin.GivenIndex >= cf.Count) continue;
                                long spanEnd = _givenEnd[pin.GivenIndex];
                                long spanStart = spanEnd - _givenLengthChronons[pin.GivenIndex];
                                // Ruling C179: a close planned at a line ending prescribes the
                                // rhythm of every bar it plans a tone in, so each tone's own
                                // time is known and stands as that: a voice generated before
                                // is refused a second, a seventh or a tritone against it for
                                // exactly as long as it sounds (the tied preparation of a
                                // suspension through the half bar it is held over too). Its
                                // tones die with the close's own zone.
                                // Ruling C188 seventh amendment: the same for the fixed tones of
                                // a cadence that holds a formula, in the bars whose rhythm its
                                // plan prescribes (the rising voice's preparation, held note and
                                // sharpened note; the lowest voice's notes): the rising voice
                                // there is often an inner voice, generated after the outer ones.
                                bool formulaCadence = !entry.LineEnding && !ProbeFormulaLookAheadOff
                                    && entry.Voices.Any(v => v.RequiredTones is { Count: > 0 });
                                if (entry.LineEnding || (formulaCadence && vp.Shapes.Any(sh => sh.GivenIndex == pin.GivenIndex)))
                                {
                                    GivenNoteRhythm? planned = null;
                                    foreach (var sh in vp.Shapes) if (sh.GivenIndex == pin.GivenIndex) planned = sh.Shape;
                                    long middle = spanStart + (spanEnd - spanStart) / 2;
                                    long from = spanStart, to = spanEnd;
                                    if (planned == GivenNoteRhythm.TwoNotes) { if (pin.AttackOrdinal == 1) from = middle; else to = middle; }
                                    else if (planned == GivenNoteRhythm.SuspensionAttack) from = middle;
                                    else if (planned == GivenNoteRhythm.SingleNoteTied && formulaCadence)
                                    {
                                        // The whole bar is the preparation; the half bar after it the held note.
                                        if (pin.GivenIndex + 1 < cf.Count && _givenAbuts[pin.GivenIndex])
                                            pinLists[vp.Slot].Add((spanEnd, spanEnd + _givenLengthChronons[pin.GivenIndex + 1] / 2,
                                                pin.Pitch, false, PlanZoneOf(entry)));
                                    }
                                    else if (planned == GivenNoteRhythm.TwoNotesTied)
                                    {
                                        from = middle;
                                        // The half bar the preparation is held over: there the
                                        // tone is the suspension, which another voice may
                                        // strike a dissonance against (priced, not refused).
                                        if (pin.GivenIndex + 1 < cf.Count && _givenAbuts[pin.GivenIndex])
                                            pinLists[vp.Slot].Add((spanEnd, spanEnd + _givenLengthChronons[pin.GivenIndex + 1] / 2,
                                                pin.Pitch, false, PlanZoneOf(entry)));
                                    }
                                    pinLists[vp.Slot].Add((from, to, pin.Pitch, true, PlanZoneOf(entry)));
                                    continue;
                                }
                                // Ruling C181: a bar the sharpened-note pass planned as two minims
                                // (the approach, then the sharpened note): each tone is judged for
                                // the half bar it sounds, not the whole bar.
                                if (vp.Pins.Any(p => p.StepApproach && p.GivenIndex == pin.GivenIndex)
                                    && pin.AttackOrdinal is 0 or 1)
                                {
                                    long half = spanStart + (spanEnd - spanStart) / 2;
                                    pinLists[vp.Slot].Add(pin.AttackOrdinal == 0
                                        ? (spanStart, half, pin.Pitch, true, PlanZoneOf(entry))
                                        : (half, spanEnd, pin.Pitch, false, PlanZoneOf(entry)));
                                    if (pin.StepApproach) (_approachSpans ??= new()).Add((vp.Slot, spanStart, pin.Pitch));
                                    continue;
                                }
                                pinLists[vp.Slot].Add(
                                    (spanStart, spanEnd, pin.Pitch, pin.AttackOrdinal == 0, PlanZoneOf(entry)));
                            }
                        }
                // Ruling C188 seventh amendment: the tones a plan requires of a voice for a
                // stretch of time. Each stands in the map above too, for exactly its own
                // time, so that a voice generated before is refused a second, a seventh or a
                // tritone against it there.
                _requiredTones = null;
                _formulaPhrase = null;
                if (_req.CadencePlans is { Count: > 0 } requiringPlans)
                    foreach (var entry in requiringPlans)
                        foreach (var vp in entry.Voices)
                        {
                            if (vp.RequiredTones is not { Count: > 0 } tones || entry.LineEnding
                                || vp.Slot < 0 || vp.Slot >= voiceCount || entry.Phrase < 0 || entry.Phrase >= _phraseCount) continue;
                            (_formulaPhrase ??= new bool[_phraseCount])[entry.Phrase] = true;
                            _requiredTones ??= new (long, long, int, int, long, bool, int, bool)[]?[voiceCount];
                            _requiredTones[vp.Slot] = (_requiredTones[vp.Slot] ?? Array.Empty<(long, long, int, int, long, bool, int, bool)>())
                                .Concat(tones.Where(t => t.EndChronons > t.StartChronons)
                                    .Select(t => (t.StartChronons, t.EndChronons, t.Pitch, entry.Phrase, t.HeldThroughChronons, t.AnyOctave, t.Above, t.MayBeHeldInto)))
                                .OrderBy(t => t.Item1).ToArray();
                            foreach (var t in tones)
                                if (t.EndChronons > t.StartChronons)
                                    pinLists[vp.Slot].Add((t.StartChronons, t.EndChronons, t.Pitch, true, entry.Phrase));
                        }
                for (int v = 0; v < voiceCount; v++)
                    _futureCadencePinSpans[v] = pinLists[v].OrderBy(x => x.Item1).ToArray();
                ReadSharpenedCadenceTones(cf);
            }
            // ── Ruling C203 first amendment: the statements that may stand on another pitch ──
            PrepareMovableStatements();

            // ── Ruling C75: the dissonant-duration caps, resolved once ──
            _dissCapChronons = _req.SonorityProfile is SonorityProfile capProfile
                               && capProfile.DissonantVerticalCapQuarters > 0
                ? (long)(Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE
                         * capProfile.DissonantVerticalCapQuarters / 4.0)
                : long.MaxValue;
            _dissHoldCapChronons = _req.SonorityProfile is SonorityProfile holdProfile
                                   && holdProfile.DissonantHoldCapQuarters > 0
                ? (long)(Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE
                         * holdProfile.DissonantHoldCapQuarters / 4.0)
                : long.MaxValue;

            // ── Ruling C102: the preference for the held tone's suspension ──
            // Ruling C154: the ByLengthPitchTogether technique carries its own, mode by mode.
            _heldSuspensionPreference = ProbeHeldSuspensionPreference
                ?? Zylafaun.Services.Composing.ByLengthPitchTogetherWriting.InForce?.HeldSuspensionPreference
                ?? _req.SonorityProfile?.HeldSuspensionPreference ?? 0.0;
            // ── Ruling C153 first amendment: the rules of the weak minim ──
            _weakMinimRules = GrammarParser.WeakMinimRulesOf(_req.Weights);
            _consonantFourthWithheldShare = GrammarParser.WithheldShare(_req.Weights, ModalRuleKeys.ConsonantFourth);
            _passingCrotchetWithheldShare = GrammarParser.WithheldShare(_req.Weights, ModalRuleKeys.PassingCrotchetOnWeakMinim);
            _ascendingMinimRefusedShare = GrammarParser.WithheldShare(_req.Weights, ModalRuleKeys.AscendingPassingMinim);
            // ── Rulings C143 to C145: the last sonority, the lowest voice, the two forms ──
            _thirdInBassPrice = ProbeThirdInBassPrice ?? _req.SonorityProfile?.ThirdInLowestVoicePrice ?? 0.0;
            _formPricePerBit = ProbeFormPricePerBit ?? _req.SonorityProfile?.TwoFormDegreePricePerBit ?? 0.0;
            _formShares = _req.SonorityProfile ?? PalestrinaCorpusProfiles.Sonority;
            if (ProbeLastSonorityOtherTonesRefused is bool probedLastSonority)
            {
                // A test's word is the whole rule: true = refused, false = no rule at all.
                _lastSonorityRefuses = probedLastSonority;
                _lastSonorityOtherTonePrice = 0;
            }
            else
            {
                _lastSonorityRefuses = _req.SonorityProfile?.LastSonorityOtherTonesRefused ?? false;
                _lastSonorityOtherTonePrice = _req.SonorityProfile?.LastSonorityOtherTonePrice ?? 0.0;
            }
            _lastSonorityRuled = _lastSonorityRefuses || _lastSonorityOtherTonePrice > 0;
            _unplannedMajorThirdPrice = ProbeLastSonorityUnplannedMajorThirdPrice
                ?? _req.SonorityProfile?.LastSonorityUnplannedMajorThirdPrice ?? 0.0;
            // C147: only where the style rules the last sonority at all.
            _unplannedMajorThirdRefused = _lastSonorityRuled
                && (ProbeLastSonorityUnplannedMajorThirdRefused
                    ?? _req.SonorityProfile?.LastSonorityUnplannedMajorThirdRefused ?? false);
            // ── Ruling C113: the striking voice at the resolution ──
            _agentAtResolutionOff = ProbeAgentAtResolutionOff;
            _strikeExitOff = ProbeStrikeExitOff;
            _chantPassingRule = ProbeChantPassingRule;
            _cantusSideOff = ProbeCantusSideRule is bool sideRuleKept ? !sideRuleKept : _req.CantusSideFree;
            if (ProbeCantusCrossingPrice is { Length: 3 } crossingProbe)
                crossingProbe.CopyTo(_cantusCrossingPrice, 0);
            else
            {
                _cantusCrossingPrice[0] = _req.SonorityProfile?.CantusCrossingPriceTop ?? 0.0;
                _cantusCrossingPrice[1] = _req.SonorityProfile?.CantusCrossingPriceInner ?? 0.0;
                _cantusCrossingPrice[2] = _req.SonorityProfile?.CantusCrossingPriceBottom ?? 0.0;
            }
            if (ProbeCantusUnisonPrice is { Length: 3 } unisonProbe)
                unisonProbe.CopyTo(_cantusUnisonPrice, 0);
            else
            {
                _cantusUnisonPrice[0] = _req.SonorityProfile?.CantusUnisonPriceTop ?? 0.0;
                _cantusUnisonPrice[1] = _req.SonorityProfile?.CantusUnisonPriceInner ?? 0.0;
                _cantusUnisonPrice[2] = _req.SonorityProfile?.CantusUnisonPriceBottom ?? 0.0;
            }
            _agentOctavePrice = _agentAtResolutionOff ? 0.0
                : ProbeAgentOctavePrice ?? _req.SonorityProfile?.AgentOctaveAtResolutionPrice ?? 0.0;
            _agentMovesPrice = _agentAtResolutionOff ? 0.0
                : ProbeAgentMovesPrice ?? _req.SonorityProfile?.AgentMovesAtResolutionPrice ?? 0.0;
            _agentLeapPrice = _agentAtResolutionOff ? 0.0
                : ProbeAgentLeapPrice ?? _req.SonorityProfile?.AgentLeapAtResolutionPrice ?? 0.0;
            // ── Ruling C103: the step down after a held-over note ──
            if (ProbeHeldStepDownPreference is { Length: 3 } stepProbe)
                stepProbe.CopyTo(_heldStepDownPreference, 0);
            else if (_req.MelodicProfile is MelodicProfile mp)
            {
                _heldStepDownPreference[0] = mp.HeldStepDownPreferenceTop;
                _heldStepDownPreference[1] = mp.HeldStepDownPreferenceInner;
                _heldStepDownPreference[2] = mp.HeldStepDownPreferenceBottom;
            }
            // ── Ruling C115: the crotchet run ──
            _crotchetRunPreference = ProbeCrotchetRunPreference ?? _req.MelodicProfile?.CrotchetRunPreference ?? 0.0;
            // ── 2026-11-05: the phrase's peak, its departure and its re-touches ──
            _peakDepartureStepPreference = ProbePeakDepartureStepPreference
                ?? _req.MelodicProfile?.PeakDepartureStepPreference ?? 0.0;
            _peakRetouchPrice = ProbePeakRetouchPrice ?? _req.MelodicProfile?.PeakRetouchPrice ?? 0.0;
            _thirdSkipPrice = ProbeThirdSkipPrice ?? _req.MelodicProfile?.ThirdSkipPrice ?? 0.0;
            _bassFloorRetouchPrice = ProbeBassFloorRetouchPrice ?? _req.MelodicProfile?.BassFloorRetouchPrice ?? 0.0;
            // Ruling C206: read by the ByLengthPitchTogether technique. Under By rhythm figures
            // the shape plan alone gives the highest note seldom enough, and any price here too
            // seldom (struck once in 73% of 48 pieces, 44% without; Palestrina 24%).
            _topCeilingRetouchPrice = ProbeTopCeilingRetouchPrice
                ?? (Zylafaun.Services.Composing.ByLengthPitchTogetherWriting.InForce is null ? 0.0 : _req.MelodicProfile?.TopCeilingRetouchPrice ?? 0.0);
            // C207 third amendment: under that technique alone, too.
            _highestNoteWithoutAStepDownPrice = Zylafaun.Services.Composing.ByLengthPitchTogetherWriting.InForce is null ? 0.0
                : _req.MelodicProfile?.HighestNoteWithoutAStepDownPrice ?? 0.0;
            // Ruling C157: the style's "Parallel fifths and octaves only as the last choice".
            _parallelFifthsRefused = _parallelOctavesRefused =
                _req.SonorityProfile?.ParallelFifthsAndOctavesOnlyAsTheLastChoice ?? false;
            // Ruling C158: under Note by note the request asks for the refusal outright.
            _parallelPolicy = ProbeParallelPerfectPolicy
                ?? (_req.ParallelPerfectRefusedOutright ? ParallelPerfectPolicy.Refused : BuiltParallelPerfectPolicy);
            _lowestTwoOctavesFromVoices = Math.Max(0, _req.LowestTwoOctavesLicensedFromVoices);
            // 2026-11-28 experiment: written voices may hold through chant notes.
            _holdsOn = _req.HoldsThroughChantNotes;
            _parallelSendBacks = ProbeParallelPerfectSendBacks >= 0 ? ProbeParallelPerfectSendBacks : BuiltParallelPerfectSendBacks;
            _parallelCadencePinsRefused = ProbeParallelCadencePinsRefused ?? BuiltParallelCadencePinsRefused;
            _parallelEntryPinsRefused = ProbeParallelEntryPinsRefused ?? BuiltParallelEntryPinsRefused;
            // Ruling C156 fifth amendment: the diminished triad under his tritone rule.
            _diminishedAdmitted = _req.SonorityProfile?.DiminishedTriadsAdmitted ?? false;
            // Ruling C156 seventh amendment: the six values beside the switch.
            _tritoneOntoAFourth = _req.SonorityProfile?.TritoneLeftTogetherOntoAFourth ?? false;
            _diminishedOffStrongMinim = _req.SonorityProfile?.DiminishedTriadsOffTheStrongMinim ?? false;
            _diminishedAMinimAtMost = _req.SonorityProfile?.DiminishedTriadsAMinimAtMost ?? false;
            _diminishedRootRises = _req.SonorityProfile?.DiminishedRootRisesPreference ?? 0.0;
            _diminishedOverDescending = _req.SonorityProfile?.DiminishedOverDescendingLowestPreference ?? 0.0;
            _diminishedOverStanding = _req.SonorityProfile?.DiminishedOverStandingLowestPrice ?? 0.0;
            ReadOpeningAndForms();

            // ── The seam plans' bridge pins (C34 item 1) ──
            // A bridge carries a voice's planned cadence close across the
            // boundary gap, pinned at the gap's injected opening column —
            // the breath-tone mechanism exactly, riding the same array, the
            // same single-candidate enumeration, and the same relief valves
            // (a bridge the gates keep refusing is abandoned with the next
            // phrase's entries, never a dead end). Florid slots only.
            if (_req.SeamPlans is { Count: > 0 } seamPinPlans)
                foreach (var seam in seamPinPlans)
                {
                    if (seam.GapEndChronons <= seam.GapStartChronons) continue;
                    foreach (var bridge in seam.Bridges)
                    {
                        if (bridge.Slot < 0 || bridge.Slot >= voiceCount) continue;
                        if (!_dyn[bridge.Slot]) continue;
                        // C107: never over a planned imitation tone (a Form B
                        // pre-statement's first breath tone stands at this
                        // same column).
                        if (columnOf.TryGetValue(seam.GapStartChronons, out int u)
                            && _pinnedPitch[bridge.Slot][u] is null
                            && _imitationPinnedPitch[bridge.Slot][u] is null)
                            _imitationPinnedPitch[bridge.Slot][u] = bridge.Pitch;
                    }
                }

            // ── Phase 1 of ruling C30: classify every phrase boundary ──
            // The first column of each phrase (a phrase with no column of its
            // own — none observed, but kept safe the same way
            // _firstColumnOfGiven is — inherits the next phrase's), then
            // whether every voice rests across it.
            var phraseFirstColumn = new int[_phraseCount];
            for (int p = 0; p < _phraseCount; p++) phraseFirstColumn[p] = n;
            for (int u = n - 1; u >= 0; u--)
                if (phraseFirstColumn[_columns[u].Phrase] > u) phraseFirstColumn[_columns[u].Phrase] = u;
            for (int p = _phraseCount - 2; p >= 0; p--)
                if (phraseFirstColumn[p] > phraseFirstColumn[p + 1])
                    phraseFirstColumn[p] = phraseFirstColumn[p + 1];

            _jointRestBoundary = new bool[_phraseCount];
            for (int p = 1; p < _phraseCount; p++)
            {
                int boundaryCol = phraseFirstColumn[p];
                if (boundaryCol >= n) { _jointRestBoundary[p] = true; continue; }
                bool anyVoiceHasNoRest = false;
                for (int f = 0; f < _req.FixedVoices.Count && !anyVoiceHasNoRest; f++)
                    if (FixedVoiceHasNoRestAt(f, boundaryCol)) anyVoiceHasNoRest = true;
                for (int v = 0; v < voiceCount && !anyVoiceHasNoRest; v++)
                    if (FreeVoiceHasNoRestAt(v, boundaryCol)) anyVoiceHasNoRest = true;
                _jointRestBoundary[p] = !anyVoiceHasNoRest;
            }

            // ── Ruling C32 Phase B: the statement-pricing grid facts ──
            // Per phrase, the statable figures (the phrase's own + the head
            // figure); per column, whether it lies in the phrase BODY — after
            // the entry zone (the first 4 given notes, the imitation
            // planner's territory) and before the cadence zone (the last 2) —
            // the corpus §12 definition, adopted so the gate's measurement
            // and the pricing reward the same tones.
            _figureScale = _req.FigureVocabulary is null
                ? null
                : Figures.FigureStatementMatcher.ScaleOf(_req.Mode);
            _figuresByPhrase = new Figures.MelodicFigure[_phraseCount][];
            _bodyZoneColumn = new bool[n];
            if (_figureScale is not null && _req.FigureVocabulary!.Figures.Count > 0)
            {
                for (int p = 0; p < _phraseCount; p++)
                    _figuresByPhrase[p] = _req.FigureVocabulary.FiguresForPhrase(p).ToArray();
                var firstGiven = new int[_phraseCount];
                var lastGiven = new int[_phraseCount];
                for (int p = 0; p < _phraseCount; p++) { firstGiven[p] = int.MaxValue; lastGiven[p] = -1; }
                for (int c = 0; c < n; c++)
                {
                    int p = _columns[c].Phrase, g = _columns[c].GivenIndex;
                    if (g < firstGiven[p]) firstGiven[p] = g;
                    if (g > lastGiven[p]) lastGiven[p] = g;
                }
                for (int c = 0; c < n; c++)
                {
                    int p = _columns[c].Phrase, g = _columns[c].GivenIndex;
                    _bodyZoneColumn[c] = lastGiven[p] >= 0
                        && g >= firstGiven[p] + 4 && g <= lastGiven[p] - 2;
                }
            }
            else
            {
                for (int p = 0; p < _phraseCount; p++)
                    _figuresByPhrase[p] = Array.Empty<Figures.MelodicFigure>();
            }
        }

        /// <summary>Whether a fixed voice has NO REST at the exact instant
        /// <paramref name="col"/> begins — a note SOUNDING there, whether it
        /// was already sustained or attacks fresh exactly at that instant.
        /// (2026-08-08 fix: the first version required a single note to SPAN
        /// the column, excluding a fresh contiguous attack — treating the
        /// ordinary case of one note following directly after another, the
        /// normal shape of a cantus firmus, as if it were a rest. Caught by
        /// `PhraseWorkBudget_FailsTheAttemptEarly_WithTheNewCause` and
        /// `ExhaustedDecisionPoints_WidenTheirCandidateLists_OnLaterArrivals`,
        /// whose fixture cantus firmus has no rests anywhere yet still
        /// misclassified its one phrase boundary as a joint rest.) A silent
        /// scaffold (C17/C21) is excluded — it is judged nowhere
        /// (<see cref="SoundingOthers"/> skips it the same way), so it
        /// carries no obligation or continuity fact for the classification
        /// to protect.</summary>
        private bool FixedVoiceHasNoRestAt(int f, int col)
            => _req.FixedVoices[f].Sounding && _fixedPitch[f][col] is not null;

        /// <summary>The free-voice half of the same test, same fix. A STATIC
        /// voice's rhythm is fully known at grid-build time (only its
        /// pitches are a search decision), so the answer here is exact. A
        /// DYNAMIC (florid) voice's rhythm at its FREE given notes is itself
        /// a search decision (ruling C27 Phase 2a) — not yet knowable — so
        /// this reads conservatively: proven rest only, everything else
        /// answered as "may have no rest there" (Phase 1 Limitation #1: a
        /// plan-time estimate, never a guarantee that could wrongly free a
        /// seam the practice still binds).</summary>
        private bool FreeVoiceHasNoRestAt(int slot, int col)
        {
            if (_dyn[slot]) return DynamicVoiceProvenRestAcrossBoundary(slot, col) != true;
            return SoundingStartOf(slot, col) >= 0;
        }

        /// <summary>true = proven to rest across the boundary; false = proven
        /// to have no rest there; null = its rhythm there is a still-undecided
        /// search choice, so neither is provable at grid-build time. Proof
        /// comes from two KNOWN facts only: the voice has not yet entered
        /// (its opening given notes are the entry-delay removal, C20), or a
        /// cadence/imitation plan PRESCRIBES the figure at a given note
        /// (its exact attacks are fixed, not drawn). A note ending EXACTLY
        /// where the boundary starts is CONTIGUOUS, not a rest — strict `&lt;`
        /// only (the same fix as the fixed/static cases above: `&lt;=` would
        /// call an ordinary contiguous continuation a rest).</summary>
        private bool? DynamicVoiceProvenRestAcrossBoundary(int slot, int col)
        {
            int gi = _columns[col].GivenIndex;
            for (int g = gi; g >= 0; g--)
            {
                if (_givenRemoved[slot][g]) return true;
                if (!_figureForced[slot][g]) return null;
                var attacks = _figureTable[g][(int)_figureOf[slot][g]!.Value];
                if (attacks is { Length: > 0 })
                {
                    var last = attacks[^1];
                    return _columns[last.Col].Start + SlotLength(slot, last.Col) < _columns[col].Start;
                }
                // This forced figure carries no attack in the lattice —
                // keep walking back to an earlier given note's proof.
            }
            return true;   // nothing precedes the boundary: nothing has sounded.
        }

        /// <summary>The pre-2a pin resolution: walk the voice's slot list by
        /// (given note, attack ordinal); −1 keeps the last attack.</summary>
        private static int ResolveStaticPin(
            IReadOnlyList<VoiceRhythmSlot> slotList, Dictionary<long, int> columnOf,
            int givenIndex, int attackOrdinal)
        {
            int col = -1, ordinal = 0;
            foreach (var s in slotList)
            {
                if (s.GivenIndex != givenIndex) continue;
                if (!columnOf.TryGetValue(s.Start, out int u)) { ordinal++; continue; }
                if (attackOrdinal < 0) col = u;           // keep the last
                else if (ordinal == attackOrdinal) { col = u; break; }
                ordinal++;
            }
            return col;
        }

        /// <summary>C27 2a: a pin on a dynamic voice. A PRESCRIBED given note's
        /// figure is known, so the pin resolves to its column now, exactly as
        /// the static walk would have; a FREE given note's pin is stored and
        /// resolved by the figure decision. An ordinal the prescribed figure
        /// cannot host is dropped, as the static walk dropped it.</summary>
        private void ResolveOrStoreDynamicPin(
            int slot, int givenIndex, int attackOrdinal, int pitch, bool imitation)
        {
            if (givenIndex < 0 || givenIndex >= _givenCount) return;
            if (_givenRemoved[slot][givenIndex]) return;
            if (_figureForced[slot][givenIndex])
            {
                var attacks = _figureTable[givenIndex][(int)_figureOf[slot][givenIndex]!.Value];
                if (attacks is null) return;
                int at = attackOrdinal < 0 ? attacks.Length - 1 : attackOrdinal;
                if (at < 0 || at >= attacks.Length) return;   // at < 0: a figure with no attack (the hold)
                int col = attacks[at].Col;
                if (imitation)
                {
                    if (_pinnedPitch[slot][col] is null)
                        _imitationPinnedPitch[slot][col] = pitch;
                }
                else _pinnedPitch[slot][col] = pitch;
                return;
            }
            var store = imitation ? _imitPinsByGiven : _pinsByGiven;
            (store[slot][givenIndex] ??= new List<(int, int)>()).Add((attackOrdinal, pitch));
        }

        private static int GivenIndexAt(
            IReadOnlyList<(long Start, long Length)> given, long time)
        {
            int g = 0;
            for (int i = 0; i < given.Count; i++)
                if (given[i].Start <= time) g = i; else break;
            return g;
        }

        // ── The positional accessors (C27 Phase 2a) ─────────────────────────
        // A static voice answers from its precomputed arrays, exactly as
        // before; a dynamic voice's attacks are search state, so its answers
        // come from a scan of the maintained marks. Beyond the last decided
        // given note the scan finds nothing — the PROVISIONAL reading: a note
        // there ends with its given note until the next figure decision
        // extends it, and the figure decision answers for the extension.

        // Speed (2026-11-16, his "see if you can do anything to speed the process up"):
        // for a dynamic voice, each column's next attack after it and the attack
        // sounding at it, kept as the marks are set and cleared, so the three lookups
        // below are one array read each. (A profile of the search showed the scans
        // they replace taking over a third of its time; a write touches only the
        // columns between the attack before and the attack after.)
        private int[][] _dynNext = Array.Empty<int[]>(), _dynSounding = Array.Empty<int[]>();
        private int?[]? _fixedRankMemo;

        private void SetStart(int slot, int col, bool starts)
        {
            var here = _startsHere[slot];
            if (here[col] == starts) return;
            here[col] = starts;
            int[] next = _dynNext[slot], sounding = _dynSounding[slot];
            int before = col > 0 ? sounding[col - 1] : -1;   // the attack before this column
            int after = next[col];                            // the attack after it (the length when none)
            int toNext = starts ? col : after, toSounding = starts ? col : before;
            for (int u = Math.Max(before, 0); u < col; u++) next[u] = toNext;
            for (int u = col; u < after; u++) sounding[u] = toSounding;
        }

        private void ResetStartBounds(int slot)
        {
            var here = _startsHere[slot];
            int[] next = _dynNext[slot] = new int[here.Length], sounding = _dynSounding[slot] = new int[here.Length];
            int last = -1;
            for (int u = 0; u < here.Length; u++) { if (here[u]) last = u; sounding[u] = last; }
            int following = here.Length;
            for (int u = here.Length - 1; u >= 0; u--) { next[u] = following; if (here[u]) following = u; }
        }

        /// <summary>The first attack column strictly after <paramref name="col"/>
        /// (<paramref name="col"/> may be −1 for "from the beginning");
        /// _columns.Length when none is decided.</summary>
        private int NextStartOf(int slot, int col)
        {
            if (!_dyn[slot]) return col < 0 ? _firstStart[slot] : _nextStart[slot][col];
            if (col >= 0) return _dynNext[slot][col];
            return _startsHere[slot][0] ? 0 : _dynNext[slot][0];
        }

        /// <summary>The attack at or before <paramref name="col"/> whose note
        /// is the voice's latest begun there; −1 when none.</summary>
        private int SoundingStartOf(int slot, int col)
            => !_dyn[slot] ? _soundingStart[slot][col] : _dynSounding[slot][col];

        /// <summary>The attack BEFORE the one sounding at <paramref name="col"/>
        /// — the sounding note's own previous note; −1 when none. (At one of
        /// the voice's own attack columns this is simply its previous attack.)</summary>
        private int PrevStartOf(int slot, int col)
        {
            if (!_dyn[slot]) return _prevStart[slot][col];
            int s = _dynSounding[slot][col];
            return s <= 0 ? -1 : _dynSounding[slot][s - 1];
        }

        /// <summary>The length of the note a free voice begins at column
        /// <paramref name="col"/>: up to its own next note, but never past the
        /// end of the given note it sits in — the given voice's rests are the
        /// free voices' rests too. At 1:1 this is exactly the given note's
        /// length, which is what the engine wrote before per-voice grids.
        /// A tied note whose next given note is UNDECIDED (C27 2a) reads
        /// provisionally to its given note's end.</summary>
        private long SlotLength(int slot, int col)
        {
            int nx = NextStartOf(slot, col);
            long givenEnd = _givenEnd[_columns[col].GivenIndex];
            // C107: a half-bar rest before an imitative entry stops the note
            // at the half.
            if (_voiceGivenEnd?[slot] is { } voiceEnds)
                givenEnd = Math.Min(givenEnd, voiceEnds[_columns[col].GivenIndex]);
            // A fourth-species tie is the one slot allowed past its given note:
            // it runs to this voice's own next note, which is the suspension
            // sounding into the next given note.
            if (_slotRunsPast[slot][col] && nx < _columns.Length)
            {
                // Ruling C188 tenth amendment: a note held into a phrase's last bar, where the
                // voice closes, ends with that bar at the latest.
                int lastBar = _columns[col].GivenIndex + 1;
                if (lastBar < _givenCount && _noteMode is not null && ClosesPhraseAt(slot, lastBar) && _givenEnd[lastBar] < _columns[nx].Start)
                    return _givenEnd[lastBar] - _columns[col].Start;
                return _columns[nx].Start - _columns[col].Start;
            }
            if (_slotRunsPast[slot][col] && _noteMode is not null && _columns[col].GivenIndex + 1 is int closing && closing < _givenCount
                && ClosesPhraseAt(slot, closing) && InNoteMode(slot, closing))
                return _givenEnd[closing] - _columns[col].Start;
            // 2026-11-28 experiment: a note held through the given notes after its own
            // (HeldThrough, decided) sounds to the end of the last of them, or to the
            // voice's next attack if that comes first.
            if (_holdsOn && !_slotRunsPast[slot][col])
            {
                int g0 = _columns[col].GivenIndex, g = g0 + 1;
                while (g < _givenCount && _givenAbuts[g - 1] && _figureOf[slot][g] == GivenNoteRhythm.HeldThrough) g++;
                if (g > g0 + 1)
                {
                    long chainEnd = _givenEnd[g - 1];
                    if (_voiceGivenEnd?[slot] is { } ends) chainEnd = Math.Min(chainEnd, ends[g - 1]);
                    long heldEnd = nx < _columns.Length ? Math.Min(_columns[nx].Start, chainEnd) : chainEnd;
                    return heldEnd - _columns[col].Start;
                }
            }
            long end = nx < _columns.Length ? Math.Min(_columns[nx].Start, givenEnd) : givenEnd;
            return end - _columns[col].Start;
        }

        /// <summary>A voice's next WORK ITEM after <paramref name="col"/>
        /// (−1 = from the beginning): either its next decided attack (pitch
        /// work; FigGiven −1) or the figure decision of its next free
        /// undecided given note, whichever stands first. _columns.Length when
        /// the voice is done.</summary>
        private (int Col, int FigGiven) NextWork(int slot, int col)
        {
            int nx = NextStartOf(slot, col);
            if (!_dyn[slot]) return (nx, -1);
            int fromG = col < 0 ? 0 : _columns[col].GivenIndex;
            for (int g = fromG; g < _givenCount; g++)
            {
                if (_givenRemoved[slot][g] || _figureOf[slot][g] is not null) continue;
                int dc = _firstColumnOfGiven[g];
                if (dc <= col) continue;
                if (dc <= nx) return (dc, g);
                break;
            }
            return (nx, -1);
        }

        /// <summary>Voice groups per C9-3/9: register-rank every voice (fixed by
        /// its actual pitch center, free by its window center), topmost =
        /// soprano, bottommost = bass; a fixed voice occupies its slot. Returns
        /// the outer free slots in creation order (soprano first when both are
        /// free) and the inner free slots. Creation order across groups:
        /// the outer voices complete first (C9-32), then the inner voices.</summary>
        private (List<int> Outer, List<int> Inner) BuildVoiceGroups()
        {
            var centers = new List<(double Center, bool IsFree, int Index)>();
            for (int f = 0; f < _req.FixedVoices.Count; f++)
            {
                // A silent scaffold (C21) occupies no register slot: the ranks
                // run over the voices that SOUND, so the bottom-register free
                // voice is the texture's bass (piece-final refusal, cadence
                // roles, spacing allowances all key on that rank).
                if (!_req.FixedVoices[f].Sounding) continue;
                // C124 second amendment: the user's notes in a free voice's place
                // take no rank; the free voice keeps its own.
                if (_req.FixedVoices[f].UserNotes) continue;
                var events = _req.FixedVoices[f].Events;
                double c = events.Count == 0 ? double.MinValue : events.Average(e => e.Pitch);
                centers.Add((c, false, f));
            }
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                var w = _req.FreeSlots[v].Window;
                centers.Add(((w.Lowest + w.Highest) / 2.0, true, v));
            }
            var ordered = centers
                .OrderByDescending(x => x.Center)
                .ThenBy(x => x.IsFree ? 1 : 0)   // ties: the fixed voice outranks upward
                .ThenBy(x => x.Index)
                .ToList();

            _registerRank = new int[_req.FreeSlots.Count];
            for (int rank = 0; rank < ordered.Count; rank++)
                if (ordered[rank].IsFree) _registerRank[ordered[rank].Index] = rank;
            _rankedVoiceCount = ordered.Count;   // C158: the piece's sounding voices

            var outer = new List<int>();
            var inner = new List<int>();
            int? soprano = null, bass = null;
            for (int rank = 0; rank < ordered.Count; rank++)
            {
                if (!ordered[rank].IsFree) continue;
                int v = ordered[rank].Index;
                if (rank == 0) soprano = v;                       // topmost slot is free
                else if (rank == ordered.Count - 1) bass = v;    // bottommost slot is free
                else inner.Add(v);
            }
            if (soprano is int s) outer.Add(s);
            if (bass is int b) outer.Add(b);
            return (outer, inner);
        }

        // ── The phase search ─────────────────────────────────────────────────

        /// <summary>A resolve-down-by-step promise. Due at the struck voice's
        /// FIRST ATTACK after <paramref name="AfterCol"/> (C27 2a re-keying —
        /// the due column itself may sit in a not-yet-decided given note; for
        /// a static voice the binding column is exactly the old precomputed
        /// due onset).</summary>
        private sealed record Obligation(int FreeSlot, int AfterCol, int StruckPitch, int CreatorDepth);

        /// <summary>The obligation binding at (slot, col): one whose AfterCol
        /// lies in the gap since the slot's previous attack — col is then the
        /// slot's first attack after it.</summary>
        private Obligation? BindingObligation(PhaseState st, int slot, int col)
        {
            if (st.Obligations.Count == 0) return null;
            int prev = int.MinValue; bool prevKnown = false;
            foreach (var ob in st.Obligations.Values)
            {
                if (ob.FreeSlot != slot || ob.AfterCol >= col) continue;
                if (!prevKnown) { prev = PrevStartOf(slot, col); prevKnown = true; }
                if (prev <= ob.AfterCol) return ob;
            }
            return null;
        }

        private sealed class Decision
        {
            public int Voice;                    // free-slot index
            public int Onset;
            public List<(int Pitch, double Rank)> Candidates = null!;
            // How many of the candidates this arrival offers, from the front
            // (the adaptive K; 2026-11-06). The list is the enumeration's whole
            // ranked list — the memo's own where the memo answered — and the
            // offer is this count, where a copied prefix used to be made.
            public int CandidateLimit;
            // The record's own candidate list (2026-11-06): the enumeration
            // writes into it where the memo keeps no copy, and the pricing
            // passes write their priced lists into it; Candidates then names
            // it, or the memo's list where that stood unpriced.
            public List<(int Pitch, double Rank)>? OwnCandidates;
            public int ChoiceIdx;
            // The obligations this placement created: at most one per column
            // the note answers for — its own attack column plus every spanned
            // column it verified (the measure-52 hole, 2026-08-04).
            public List<Obligation>? CreatedObligations;
            public double CostDelta;
            public int Phrase;
            // The note's violation report: null until the phase commits, when
            // ReportInReverse writes it for every standing note; a figure
            // decision's is empty from the start.
            public List<RuleViolation>? Incurred;
            // ── C27 Phase 2a: the FIGURE decision form ──
            // FigureGiven ≥ 0 marks this trail entry as a figure decision for
            // that given note; Figures are its ranked candidates. On success
            // it records exactly what it wrote, for exact undo: the attack
            // marks and the pin columns it resolved.
            public int FigureGiven = -1;
            public List<(GivenNoteRhythm Shape, double Rank)>? Figures;
            public int[]? FigureAttackCols;
            public List<(int Col, bool Imitation)>? PinWrites;
            public bool IsFigureDecision => FigureGiven >= 0;
            public int CandidateCount => IsFigureDecision ? Figures!.Count : CandidateLimit;
            // ── ByLengthPitchTogether (2026-11-15, test program only) ──
            // A figure decision that only opens a bar for note-by-note writing; and,
            // on a placed note, the length chosen with its pitch (in crotchets; 0 =
            // the length comes from the bar's figure) and what placing it wrote.
            public bool NoteModeFigure;
            public int NoteCrotchets;
            public NoteMarks Note;
            // Ruling C203 first amendment: at a statement's first note, the statement, and the
            // pitch it was laid on before this note chose.
            public MovableStatement? Statement;
            public int StatementStoodAt;
        }

        /// <summary>What placing a note of a chosen length wrote beyond its pitch: the
        /// mark of the voice's next attack (−1 = none; the bar line ends the note), the
        /// bars it opened for note-by-note writing, and whether the note was marked as
        /// running past its bar.</summary>
        private readonly record struct NoteMarks(int MarkCol, int FigFrom, int FigTo, bool RanPast, bool MiddleWeakened = false);

        private sealed class PhaseState
        {
            public List<int> Voices = null!;                  // free-slot indices searched
            public int?[][] Assignment = null!;               // [localIdx][onset]
            public int[] Frontier = null!;                    // [localIdx]
            // C27 2a: the given note whose FIGURE this voice must decide at
            // its frontier column; −1 = the frontier is ordinary pitch work.
            public int[] PendingFigureGiven = null!;          // [localIdx]
            public int[][] FigVisits = null!;                 // [localIdx][given]
            public List<Decision> Trail = new();
            // Keyed (slot, AfterCol) since C27 2a: an obligation is due at the
            // slot's FIRST ATTACK after AfterCol — the due column itself may
            // sit in a not-yet-decided given note.
            public Dictionary<(int Slot, int AfterCol), Obligation> Obligations = new();
            public int[][] Visits = null!;
            public int HighWater;                             // deepest onset ever placed
            public bool FloorBlocked, VisitBlocked;
            // Adaptive candidate widening: how many times each decision point
            // has exhausted its whole candidate list; each exhaustion doubles
            // the list on the next arrival (12 → 24 → 48 → 96 → 192, then the
            // full window). Closes the K-truncation completeness hole.
            public int[][] Exhausts = null!;
            // Single-voice-phase memo caches (2026-07-28 efficiency work).
            // Sound because in a one-voice phase everything but the voice's own
            // previous pitches is static for the phase's whole search:
            //  - SonorityMemo: (onset, pitch) → the oracle's tension, and the
            //    attribution result once it was needed (CulpritIdx −2 = not yet
            //    computed).
            //  - EnumMemo: (onset, prev, prevPrev; int.MinValue = none) → the
            //    FULL ranked candidate list before truncation, plus the refusal
            //    detail when a recorder wants it. The 2026-07-28 measurements
            //    showed recomputation of these on re-arrival was the dominant
            //    cost of failing searches (up to 11,073 recomputes in one run).
            public Dictionary<(int Onset, int Pitch), (double Tension, int CulpritIdx, double MaxDrop)>? SonorityMemo;
            // The key gained the previous attack POSITIONS and the governing
            // FIGURES for dynamic voices (C27 2b); a static voice's extra
            // fields are zeros, so its entries are the pre-2a ones exactly.
            public Dictionary<(int Onset, int Prev, int PrevPrev, int Positions, int Figures),
                (List<(int Pitch, double Rank)> Ranked, bool ObligationBlocked, List<RefusedPitch>? Detail)>? EnumMemo;
            // ISS-141 Phase 2 (2026-08-08): per-phrase placement counts, moved
            // from a RunPhase-local array onto the state itself so a resumed
            // phase (RunPhaseLoop called again on a stashed StepBudgetExhausted
            // state) continues the SAME phrase-work-budget accounting rather
            // than restarting it at zero.
            public int[] PhrasePlacements = null!;
            // The hot-spot advisor, stage S0 (2026-11-06): how many times a
            // FRESH arrival at each (voice, column) found nothing it could
            // place, and every refusal made at those arrivals, summed by
            // (gate, partner free slot, partner fixed voice, pitch). Read only
            // by BuildDeadEnd; no decision reads them.
            public int[][] EmptyArrivals = null!;                 // [localIdx][onset]
            public Dictionary<(int Slot, int Col),
                Dictionary<(string Reason, int PartnerFree, int PartnerFixed, int Pitch), long>> HotRefusals = new();
            // Reused per decision: the enumeration's refusals and the
            // placement-time refusals of the decision now being tried.
            public List<RefusedPitch> ScratchDetail = new();
            public List<RefusedPitch> ScratchPlacement = new();
            // The hot-spot advisor, the Notation step's correction (his report
            // 2026-11-06: "Only the Cantus Firmus was shown. Complete score must
            // be shown while we're doing this"): the column with the most empty
            // arrivals so far, and the phase's voices AS THEY STOOD at its latest
            // empty arrival — the notes each had written then. At the dead end the
            // phase has backtracked through everything, so its own voices are
            // empty; the incomplete piece is emitted from this picture instead.
            public int HotBest;
            public int HotBestLocal = -1, HotBestCol = -1;
            public List<VoiceEvent>[]? HotSnapshot;
            // Ruling C123: the phase voices' rhythm figures at the same moment,
            // so a continuation can write the pictured notes again exactly.
            public GivenNoteRhythm?[][]? HotFigures;
            // Ruling C171: with the picture's figures, which bars each voice stood in note by note.
            public bool[]?[]? HotNoteMode;
        }

        private (JointVoiceSearchDeadEnd? Dead, PhaseState State) RunPhase(
            int phaseIndex, List<int> phaseVoices, bool priorComposed)
        {
            // Ruling C203 first amendment: the statements these voices are to sing, fitted to the
            // voices that stand now.
            FitStatementsOf(phaseVoices);
            int n = _columns.Length;
            var st = new PhaseState
            {
                Voices = phaseVoices,
                Assignment = phaseVoices.Select(_ => new int?[n]).ToArray(),
                // A voice's frontier is the next COLUMN AT WHICH IT WORKS —
                // its next attack, or (C27 2a) the figure decision of its next
                // free given note, whichever stands first.
                Frontier = new int[phaseVoices.Count],
                PendingFigureGiven = new int[phaseVoices.Count],
                FigVisits = phaseVoices.Select(_ => new int[Math.Max(1, _givenCount)]).ToArray(),
                Visits = phaseVoices.Select(_ => new int[n]).ToArray(),
                Exhausts = phaseVoices.Select(_ => new int[n]).ToArray(),
                EmptyArrivals = phaseVoices.Select(_ => new int[n]).ToArray(),
            };
            for (int i = 0; i < phaseVoices.Count; i++)
            {
                var (wCol, wFig) = NextWork(phaseVoices[i], -1);
                st.Frontier[i] = wCol;
                st.PendingFigureGiven[i] = wFig;
            }
            // C94 (reviewed 2026-10-27): with designs the enumeration's rank
            // reads the voice's own history in the phrase (the peak reached or
            // not), which the memo key does not carry — so no memo then.
            // The peak terms of 2026-11-05 read the same history (the phrase's
            // maximum so far and its touches), so they switch the memo off too.
            if (phaseVoices.Count == 1
                && ProbeNoteLengths is null   // note by note: the key does not carry the note's length
                && (_designBySlot is null || _designBySlot[phaseVoices[0]].Count == 0)
                && _peakDepartureStepPreference == 0 && _peakRetouchPrice == 0
                && _bassFloorRetouchPrice == 0 && _topCeilingRetouchPrice == 0)
            {
                st.SonorityMemo = new Dictionary<(int, int), (double, int, double)>();
                st.EnumMemo = new Dictionary<(int, int, int, int, int),
                    (List<(int, double)>, bool, List<RefusedPitch>?)>();
            }
            st.PhrasePlacements = new int[Math.Max(1, _phraseCount)];

            _recorder?.Record(new PhaseStartedTraceEvent(
                phaseIndex, phaseVoices.Select(v => _req.FreeSlots[v].Name).ToList()));

            PrepareCompletableTable(phaseVoices);
            PrepareCompleteTriadsAhead(phaseVoices);
            return RunPhaseLoop(phaseIndex, phaseVoices, priorComposed, st);
        }

        // ── The table of completable notes (ruling C160, 2026-11-30; an experiment on the
        // style value "Outer voices found together under note by note", off as shipped) ──
        // Before a phase of one or two voices that write note by note is begun, one
        // exhaustive pass finds, for every crotchet and every state of those voices, how few
        // crotchets must be left without a note from there to the piece's end, against the
        // given voices that sound and the voices already written (CompletableNoteTable).
        // EnumerateNotes then offers a voice only the notes that leave the fewest. The table
        // judges what FOLLOWS a note; the note itself is judged by the search alone, so a
        // passing note or a suspension the search licenses is never withheld for being
        // dissonant.

        private CompletableNoteTable? _completable;      // the table of the phase now running
        private int _completableUpperSlot = -1, _completableLowerSlot = -1;
        private CompletableNoteTable? _outerPairTable;   // kept for the outer pair's later attempts
        private (int Upper, int Lower) _outerPairTableSlots = (-1, -1);

        /// <summary>Test tap: each table made, with the names of its voices, the crotchets it
        /// must leave without a note from the piece's start, and the milliseconds the pass
        /// took. Per thread; null in production.</summary>
        [ThreadStatic] internal static Action<string, int, long>? ProbeCompletableTableMade;

        private void PrepareCompletableTable(List<int> phaseVoices)
        {
            _completable = null;
            if (!_req.OuterVoicesFoundTogether || ProbeNoteLengths is not { } noteLengths || _noteMode is null
                || phaseVoices.Count is not (1 or 2)) return;
            foreach (int v in phaseVoices) if (_noteMode[v] is null) return;
            int upper = phaseVoices[0], lower = phaseVoices.Count == 2 ? phaseVoices[1] : -1;
            if (lower >= 0 && _registerRank[lower] < _registerRank[upper]) (upper, lower) = (lower, upper);
            _completableUpperSlot = upper;
            _completableLowerSlot = lower;

            // The first phase's table (no written voice stands yet) serves every later
            // attempt at the same voices: what it is made from does not change.
            bool writtenVoiceStands = false;
            for (int s = 0; s < _committed.Length; s++)
                if (_committed[s] is not null && !phaseVoices.Contains(s)) writtenVoiceStands = true;
            if (!writtenVoiceStands && _outerPairTable is not null && _outerPairTableSlots == (upper, lower))
            {
                _completable = _outerPairTable;
                return;
            }

            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE, crotchet = whole / 4;
            long start = _columns[_firstColumnOfGiven[0]].Start, end = _givenEnd[_givenCount - 1];
            if (end <= start || (end - start) % crotchet != 0 || (end - start) / crotchet > 8192) return;
            int count = (int)((end - start) / crotchet);
            int[] slots = lower >= 0 ? new[] { upper, lower } : new[] { upper };
            var place = new int[count];
            Array.Fill(place, -1);
            var noHoldInto = new bool[count];
            var free = new bool[slots.Length][];
            for (int i = 0; i < slots.Length; i++) free[i] = new bool[count];
            for (int g = 0; g < _givenCount; g++)
            {
                long givenStart = _columns[_firstColumnOfGiven[g]].Start;
                if ((givenStart - start) % crotchet != 0) continue;
                int first = (int)((givenStart - start) / crotchet);
                if (first < count) noHoldInto[first] = g == 0 || !_givenAbuts[g - 1];
                if (_givenLengthChronons[g] != whole || first + 4 > count) continue;
                for (int c = 0; c < 4; c++) place[first + c] = c;
                for (int i = 0; i < slots.Length; i++)
                    if (NoteModeBar(slots[i], g) && !ClosesPhraseAt(slots[i], g))
                        for (int c = 0; c < 4; c++) free[i][first + c] = true;
            }
            var pitches = new int[slots.Length][];
            for (int i = 0; i < slots.Length; i++)
            {
                var window = _req.FreeSlots[slots[i]].Window;
                var inMode = new List<int>();
                for (int p = window.Lowest; p <= window.Highest; p++)
                    if (_req.Mode.IsInMode(p)) inMode.Add(p);
                pitches[i] = inMode.ToArray();
            }
            var lengths = new int[4][];
            for (int c = 0; c < 4; c++)
                lengths[c] = noteLengths(c).Where(x => x.Weight > 0 && x.Crotchets is >= 1 and <= 8)
                    .Select(x => x.Crotchets).Distinct().OrderBy(x => x).ToArray();

            var standing = VoicesStandingBeside(phaseVoices);

            var watch = System.Diagnostics.Stopwatch.StartNew();
            var table = CompletableNoteTable.Build(new CompletableNoteTable.Input
            {
                Start = start, Crotchet = crotchet, PlaceInBar = place, NoHoldInto = noHoldInto,
                Standing = standing, Pitches = pitches, Free = free, LengthsByPlace = lengths,
            });
            watch.Stop();
            _completable = table;
            if (!writtenVoiceStands)
            {
                _outerPairTable = table;
                _outerPairTableSlots = (upper, lower);
            }
            Tally("completable-tables-made");
            Tally(table.FewestFromTheStart == 0 ? "completable-tables-where-the-voices-can-be-completed" : "completable-tables-where-they-cannot");
            Tally("completable-table-milliseconds", watch.ElapsedMilliseconds);
            Tally("completable-crotchets-the-tables-leave-without-a-note", table.FewestFromTheStart == CompletableNoteTable.Cannot ? 0 : table.FewestFromTheStart);
            for (int i = 0; i < slots.Length; i++)
            {
                Tally("completable-crotchets-of-a-voice", count);
                Tally("completable-crotchets-of-a-voice-written-note-by-note", free[i].Count(x => x));
            }
            string names = string.Join(" and ", slots.Select(s => _req.FreeSlots[s].Name));
            int fewest = table.FewestFromTheStart;
            ProbeCompletableTableMade?.Invoke(names, fewest, watch.ElapsedMilliseconds);
            string where = "";
            if (fewest is > 0 and < CompletableNoteTable.Cannot)
                where = ": " + string.Join(", ", table.PlacesWithoutANote().Take(8).Select(x =>
                    $"{_req.FreeSlots[slots[x.Voice]].Name} bar {x.Crotchet / 4 + 1} crotchet {x.Crotchet % 4 + 1}"));
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"C160, completable notes: the table for {names} was made in {watch.ElapsedMilliseconds} ms; "
                + (fewest == 0 ? "the voices can be completed under its rules."
                    : fewest == CompletableNoteTable.Cannot ? "no continuation exists under its rules."
                    : $"{fewest} crotchet(s) must be left without a note{where}."));
        }

        /// <summary>Ruling C160: of the candidates of one note-by-note decision, those that
        /// leave more crotchets without a note than the best of them are withheld. A
        /// candidate the table cannot judge (a pitch or a length it does not hold, a place
        /// the voice or its partner does not write note by note) is never withheld.</summary>
        private void WithholdNotCompletable(PhaseState st, int local, int col, List<(int Pitch, double Rank)> own)
        {
            if (_completable is not { } table || own.Count < 2) return;
            if (ProbeCompletableTableNotesOnly
                && ReadTableStatesAt(st, local, col, out int tableVoice, out int tableCrotchet, out int ownBefore, out int otherAtStart))
            {
                // Test program only: only the table's own notes, the best of them.
                var allowed = _tablesNotesScratch;
                table.NotesTheTableAllows(tableCrotchet, tableVoice, ownBefore, otherAtStart, allowed);
                int least = int.MaxValue;
                foreach (var a in allowed) if (a.Fewest < least) least = a.Fewest;
                int keptHere = 0;
                for (int i = 0; i < own.Count; i++)
                {
                    int pitch = own[i].Pitch & 0xFF, crotchets = own[i].Pitch >> 8;
                    bool isTheTables = false;
                    foreach (var a in allowed)
                        if (a.Pitch == pitch && a.Crotchets == crotchets && a.Fewest == least) { isTheTables = true; break; }
                    if (isTheTables) own[keptHere++] = own[i];
                }
                if (keptHere > 0)
                {
                    own.RemoveRange(keptHere, own.Count - keptHere);
                    Tally("completable-decisions-kept-to-the-tables-own-notes");
                    return;
                }
                Tally("completable-decisions-where-none-of-the-tables-own-notes-was-offered");
            }
            int slot = st.Voices[local];
            int voice = slot == _completableUpperSlot ? 0 : slot == _completableLowerSlot ? 1 : -1;
            if (voice < 0) return;
            int k = table.CrotchetAt(_columns[col].Start);
            if (k < 0 || !table.IsFree(voice, k)) { Tally("completable-decisions-where-the-table-does-not-cover-the-voice"); return; }
            Tally("completable-decisions-put-to-the-table");

            // The partner's state: a note that sounds on through this crotchet, a note due
            // here and not yet chosen, or (for the table) nothing.
            int other = 1 - voice;
            int otherStateAfter = table.NoneState(other);
            bool otherDue = false;
            int otherPitchBefore = -1;
            if (table.Voices == 2 && table.IsFree(other, k))
            {
                int otherLocal = 1 - local, otherSlot = st.Voices[otherLocal];
                // Where the table expects the partner to write note by note and it does
                // not (or sounds nothing), the table is not asked.
                Tally("completable-decisions-where-the-partner-could-not-be-read");
                if (!InNoteMode(otherSlot, _columns[col].GivenIndex)) return;
                int sounding = SoundingStartOf(otherSlot, col);
                if (_startsHere[otherSlot][col] && st.Assignment[otherLocal][col] is null)
                {
                    otherDue = true;
                    int before = PrevStartOf(otherSlot, col);
                    if (before >= 0 && st.Assignment[otherLocal][before] is int pitchBefore
                        && _columns[before].Start + SlotLength(otherSlot, before) == _columns[col].Start)
                        otherPitchBefore = pitchBefore;
                }
                else if (sounding >= 0 && st.Assignment[otherLocal][sounding] is int otherPitch)
                {
                    long left = _columns[sounding].Start + SlotLength(otherSlot, sounding) - _columns[col].Start;
                    long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
                    if (left <= 0 || left % crotchet != 0) return;
                    otherStateAfter = table.StateOf(other, otherPitch, (int)(left / crotchet) - 1);
                    if (otherStateAfter < 0) return;
                }
                else return;
                Tally("completable-decisions-where-the-partner-could-not-be-read", -1);
            }

            // A candidate the table has no count for is not judged: a pitch or a length it
            // does not hold, or a note the table cannot continue at all (the search has
            // licensed something the table does not count, a suspension for one).
            var fewest = _completableScratch;
            fewest.Clear();
            int best = int.MaxValue;
            foreach (var (packed, _) in own)
            {
                int state = table.StateOf(voice, packed & 0xFF, (packed >> 8) - 1);
                int value = state < 0 ? -1
                    : otherDue ? table.FewestFromWithOtherDue(k, voice, state, otherPitchBefore)
                    : table.FewestFrom(k + 1, voice, state, otherStateAfter);
                if (value == CompletableNoteTable.Cannot) value = -1;
                fewest.Add(value);
                if (value >= 0 && value < best) best = value;
            }
            if (best == int.MaxValue) { Tally("completable-decisions-where-no-candidate-had-a-count"); return; }
            if (best > 0) Tally("completable-decisions-where-the-best-candidate-still-leaves-crotchets-without-a-note");
            int kept = 0, withheld = 0;
            for (int i = 0; i < own.Count; i++)
            {
                if (fewest[i] > best) { withheld++; continue; }
                own[kept++] = own[i];
            }
            if (withheld == 0) return;
            own.RemoveRange(kept, own.Count - kept);
            Tally("completable-decisions-with-notes-withheld");
            Tally("completable-notes-withheld", withheld);
        }

        private readonly List<int> _completableScratch = new(64);
        private readonly List<(int Crotchets, int From, int To)> _detailByLengthScratch = new(8);
        private readonly List<(int Pitch, int Crotchets, int Fewest)> _tablesNotesScratch = new(64);

        /// <summary>Test program only (C160's measurement, 2026-11-30): true = a given voice's
        /// notes that pass under a written voice's held note ask no resolution of the held
        /// voice (see <see cref="PairContext"/>). Set once for a run; false in the app.</summary>
        internal static bool ProbeGivenVoiceUnderAHoldOwesNoExit;

        /// <summary>Test program only (C160's measurement of what stops the search): true = in
        /// the bars the table covers a voice is offered ONLY the notes the table itself
        /// allows there (consonant at their strike and for as long as they sound), the best
        /// of them; so the written voices write no dissonance of their own in those bars.
        /// Set once for a run; false in the app.</summary>
        internal static bool ProbeCompletableTableNotesOnly;

        /// <summary>C160: the table's reading of a decision: the voice's place in the table,
        /// the crotchet, the voice's note before (-1 = none, or a rest between), and the
        /// partner's state at the crotchet's start. False where the table cannot be asked.</summary>
        private bool ReadTableStatesAt(PhaseState st, int local, int col,
            out int voice, out int k, out int ownBefore, out int otherState)
        {
            voice = -1; k = -1; ownBefore = -1; otherState = -1;
            if (_completable is not { } table) return false;
            int slot = st.Voices[local];
            voice = slot == _completableUpperSlot ? 0 : slot == _completableLowerSlot ? 1 : -1;
            k = voice < 0 ? -1 : table.CrotchetAt(_columns[col].Start);
            if (k < 0 || !table.IsFree(voice, k)) return false;
            long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
            int beforeCol = PrevStartOf(slot, col);
            if (beforeCol >= 0 && st.Assignment[local][beforeCol] is int ownPitchBefore
                && _columns[beforeCol].Start + SlotLength(slot, beforeCol) == _columns[col].Start)
                ownBefore = ownPitchBefore;
            int other = 1 - voice;
            otherState = table.NoneState(other);
            if (table.Voices == 2 && table.IsFree(other, k))
            {
                int otherLocal = 1 - local, otherSlot = st.Voices[otherLocal];
                int sounding = SoundingStartOf(otherSlot, col);
                if (_startsHere[otherSlot][col] && st.Assignment[otherLocal][col] is null)
                {
                    int before = PrevStartOf(otherSlot, col);
                    if (before >= 0 && st.Assignment[otherLocal][before] is int pitchBefore
                        && _columns[before].Start + SlotLength(otherSlot, before) == _columns[col].Start)
                        otherState = table.StateOf(other, pitchBefore, 0);
                }
                else if (sounding >= 0 && st.Assignment[otherLocal][sounding] is int otherPitch)
                {
                    long left = _columns[sounding].Start + SlotLength(otherSlot, sounding) - _columns[col].Start;
                    if (left <= 0 || left % crotchet != 0 || left / crotchet > 7) return false;
                    otherState = table.StateOf(other, otherPitch, (int)(left / crotchet));
                }
                else return false;
                if (otherState < 0) return false;
            }
            return true;
        }

        /// <summary>C160, the measuring program only: at a decision where the search found NO
        /// note, the notes the table itself allows there (the best of them) are read, and for
        /// each the search's own reason for refusing it is added to the run's totals. This
        /// names the rules of the search that refuse what the table counts on.</summary>
        private void TallyWhatRefusedTheTablesNotes(PhaseState st, int local, int col,
            List<RefusedPitch> detail, List<(int Crotchets, int From, int To)> byLength)
        {
            if (_completable is not { } table) return;
            if (!ReadTableStatesAt(st, local, col, out int voice, out int k, out int ownBefore, out int otherState)) return;
            var allowed = _tablesNotesScratch;
            table.NotesTheTableAllows(k, voice, ownBefore, otherState, allowed);
            if (allowed.Count == 0) { Tally("completable-no-note-found-and-the-table-allows-none-either"); return; }
            Tally("completable-no-note-found-where-the-table-allows-one");
            Tally(ownBefore >= 0 ? "completable-no-note-found-where-the-table-allows-one: the voice's note follows its note before"
                : "completable-no-note-found-where-the-table-allows-one: the voice's first note after a rest");
            int best = int.MaxValue;
            foreach (var a in allowed) if (a.Fewest < best) best = a.Fewest;
            foreach (var (pitch, crotchets, fewest) in allowed)
            {
                if (fewest != best) continue;
                int from = -1, to = -1;
                foreach (var segment in byLength)
                    if (segment.Crotchets == crotchets) { from = segment.From; to = segment.To; break; }
                if (from < 0) { Tally("completable-table-note-refused: its length is not offered here"); continue; }
                bool any = false;
                for (int i = from; i < to; i++)
                {
                    if (detail[i].Pitch != pitch) continue;
                    Tally("completable-table-note-refused: " + detail[i].Reason);
                    any = true;
                    // For the pair rule: which of its charges refuses, read by putting the
                    // note's length back and asking the rule again.
                    if (detail[i].Reason == "pair-categorical")
                    {
                        int ownSlot = st.Voices[local];
                        var marks = ApplyNoteLength(ownSlot, col, crotchets);
                        var others = RentOthers();
                        try
                        {
                            SoundingOthers(st, local, col, others);
                            if (PassesCategoricalGate(st, local, col, pitch, others, out var refuser))
                                Tally("completable-pair-rule-charge: the rule passes the note when asked again");
                            else
                            {
                                int low = pitch;
                                foreach (var o in others) if (o.Judge) low = Math.Min(low, o.Pitch);
                                var ctx = PairContextJudged(st, local, col, pitch, refuser);
                                bool fullScope = refuser.Pitch == low || pitch == low || !refuser.AttacksHere;
                                var charges = _lowestParser.AnalyzeCharges(in ctx,
                                    fullScope ? TreatmentAnalysisScope.Full : TreatmentAnalysisScope.ExitTreatment);
                                string rules = string.Join(" + ", charges
                                    .Where(c => c.BasePenalty >= DissonanceRefusalRules.ViolationClassThreshold
                                                || _req.Weights.Refused?.Contains(c.RuleId) == true)
                                    .Select(c => c.RuleId + " (" + System.Text.RegularExpressions.Regex.Replace(c.Detail, "[0-9]+", "n") + ")").Distinct());
                                int interval = Math.Abs(pitch - refuser.Pitch) % 12;
                                Tally($"completable-pair-rule-charge: {(rules.Length > 0 ? rules : "no charge named")}; against {(refuser.IsFree ? "a written voice" : "the chant")} that {(refuser.AttacksHere ? "strikes at the same moment" : "holds")}; the note is {(interval is 1 or 2 or 6 or 10 or 11 ? "dissonant" : interval == 5 ? "a fourth" : "consonant")} with it");
                                // What the rule read as the vertical before (2026-11-30).
                                if (!refuser.IsFree && ctx.PrevCfPitch is int readBefore && ctx.PrevFreePitch is int ownNoteBefore && col > 0)
                                {
                                    int before = Math.Abs(ownNoteBefore - readBefore) % 12;
                                    int ownOnset = PrevStartOf(ownSlot, col);
                                    int givenStart = refuser.AttacksHere ? FixedNoteStart(refuser.FreeSlotOrFixed, col - 1)
                                        : FixedNoteStart(refuser.FreeSlotOrFixed, col);
                                    long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                                    long into = givenStart >= 0 ? _columns[givenStart].Start % whole : -1;
                                    string place = into < 0 ? "not found" : into == 0 ? "on the bar's start" : into == whole / 2 ? "on the bar's middle" : "on a weak crotchet";
                                    string order = givenStart < 0 || ownOnset < 0 ? "?" : givenStart > ownOnset ? "struck under the voice's note before"
                                        : givenStart == ownOnset ? "struck together with the voice's note before" : "already sounding when the voice's note before was struck";
                                    int lowestThen = givenStart >= 0 ? LowestSoundingAt(st, Math.Max(givenStart, Math.Max(ownOnset, 0))) : int.MaxValue;
                                    Tally($"completable-vertical-before: {(before is 1 or 2 ? "a second" : before is 10 or 11 ? "a seventh" : before == 6 ? "a tritone" : before == 5 ? "a fourth" : "a consonance")}"
                                        + $"; the chant's note {order}, {place}; "
                                        + (Math.Min(ownNoteBefore, readBefore) <= lowestThen ? "the lower of the two was the lowest note sounding" : "a lower note sounded"));
                                    if (ownOnset >= 0)
                                    {
                                        bool planned = _pinnedPitch[ownSlot][ownOnset] is not null || _imitationPinnedPitch[ownSlot][ownOnset] is not null;
                                        bool byNote = InNoteMode(ownSlot, _columns[ownOnset].GivenIndex);
                                        long ownLength = _columns[col].Start - _columns[ownOnset].Start;
                                        Tally("completable-note-before: " + (planned ? "a tone a plan fixed" : byNote ? "written note by note" : "written in a bar with a bar rhythm")
                                            + $", {ownLength * 4 / whole} crotchet(s) before this note, read as sounding {SlotLength(ownSlot, ownOnset) * 4 / whole} crotchet(s)"
                                            + (_slotRunsPast[ownSlot][ownOnset] ? " (marked as tied on)" : "")
                                            + (_columns[ownOnset].GivenIndex + 1 < _givenCount && _givenRemoved[ownSlot][_columns[ownOnset].GivenIndex + 1] ? ", the voice resting in the next bar" : "")
                                            + $", struck on the bar's crotchet {(_columns[ownOnset].Start % whole) * 4 / whole + 1}"
                                            + $"; the chant's note {order}, {place}");
                                    }
                                }
                            }
                        }
                        finally
                        {
                            ReturnOthers(others);
                            RevertNoteLength(ownSlot, col, marks);
                        }
                    }
                    // For the pair rule: against whom, and at what interval.
                    if (detail[i].Reason == "pair-categorical")
                    {
                        int? partner = detail[i].PartnerFixedVoice >= 0 ? _fixedPitch[detail[i].PartnerFixedVoice][col]
                            : detail[i].PartnerFreeSlot >= 0 ? SoundingPitchAt(st, detail[i].PartnerFreeSlot, col) : null;
                        if (partner is int partnerPitch)
                        {
                            int lowestOther = LowestSoundingAt(st, col);
                            string whom = detail[i].PartnerFixedVoice >= 0
                                ? (_fixedAttacksHere[detail[i].PartnerFixedVoice][col] ? "the chant's note struck here" : "the chant's held note")
                                : "the other written voice";
                            Tally($"completable-pair-rule: {Math.Abs(pitch - partnerPitch) % 12} semitones {(pitch >= partnerPitch ? "above" : "below")} {whom}; "
                                + (Math.Min(pitch, partnerPitch) <= lowestOther ? "the lower of the two is the lowest note sounding" : "a lower note sounds")
                                + $"; the note is {crotchets} crotchet(s) on the bar's crotchet {CrotchetPlaceOf(col) + 1}"
                                + (ownBefore >= 0 ? $", reached by {Math.Abs(pitch - ownBefore)} semitone(s)" : ", after a rest"));
                        }
                    }
                    break;
                }
                if (!any) Tally("completable-table-note-refused: no reason recorded");
            }
        }

        /// <summary>C160: a count for the measuring program's totals alone
        /// (<see cref="ProbeRefusalTotals"/>); it is no refusal and enters no dead end's account.</summary>
        private static void Tally(string name, long amount = 1)
            => ProbeRefusalTotals?.AddOrUpdate(name, amount, (_, n) => n + amount);

        /// <summary>The phase's own search loop, split out from
        /// <see cref="RunPhase"/> (ISS-141 Phase 2, 2026-08-08) so a phase that
        /// stopped on <see cref="DeadEndCause.StepBudgetExhausted"/> can be
        /// RESUMED: called again on the SAME <paramref name="st"/> (its
        /// decision trail, assignments, and phrase-placement counts all
        /// standing exactly as the phase left them) with a raised
        /// <see cref="EngineLimits.MaxSteps"/>, rather than starting the phase
        /// over. <see cref="RunPhase"/> itself is unchanged in behavior — it
        /// builds a fresh <paramref name="st"/> and calls straight into this
        /// loop, so every existing caller is byte-identical.</summary>
        private (JointVoiceSearchDeadEnd? Dead, PhaseState State) RunPhaseLoop(
            int phaseIndex, List<int> phaseVoices, bool priorComposed, PhaseState st)
        {
            int n = _columns.Length;
            var phrasePlacements = st.PhrasePlacements;
            int deadVoice = phaseVoices[0], deadOnset = 0;
            while (true)
            {
                int col = st.Frontier.Min();
                // Phase solved: every voice past the end — or past the stop
                // column of a C124 stretch, where the phase ends the same way.
                if (col >= n || col >= _stopColumn || col >= _windowStop) break;

                Decision decision;
                int local;
                bool obligationBlocked = false;
                // The hot-spot advisor (S0): this decision is a FRESH arrival
                // until the search backs into an older one below; only a fresh
                // arrival that places nothing is summed into the account.
                bool freshArrival = true;
                List<RefusedPitch>? freshDetail = null;
                st.ScratchPlacement.Clear();

                // C27 2a: every figure decision at this tick happens BEFORE
                // any pitch is placed at it, so the sounding picture — a tied
                // preparation's extension included — is settled before any
                // co-voice judges a pitch here.
                int figLocal = PickFigureLocal(st, col);
                if (figLocal >= 0)
                {
                    local = figLocal;
                    int g = st.PendingFigureGiven[local];
                    decision = RentDecision();
                    decision.Voice = phaseVoices[local];
                    decision.Onset = col;
                    decision.Candidates = NoCandidates;
                    decision.FigureGiven = g;
                    decision.Phrase = _columns[col].Phrase;
                    // The ranked figures go into the record's own list. C32
                    // Phase B: the statement discount reorders the chooser's
                    // draw where a shape's durations would advance a
                    // vocabulary figure.
                    // ByLengthPitchTogether (test program only): a freely written bar with no
                    // note held into it takes no bar rhythm; the decision only opens
                    // the bar, and each note then chooses its own length.
                    decision.NoteModeFigure = NoteModeBar(phaseVoices[local], g)
                        && TieHolderInto(phaseVoices[local], g) < 0
                        && _figureTable[g][(int)GivenNoteRhythm.SingleNote] is not null;
                    if (decision.NoteModeFigure)
                    {
                        (decision.Figures ??= new(8)).Clear();
                        decision.Figures.Add((GivenNoteRhythm.SingleNote, 0.0));
                    }
                    else
                    {
                    EnumerateFigures(st, local, g, col, decision.Figures ??= new(8));
                    ApplyFigureShapeStatementPricing(st, local, g, col, decision.Figures);
                    ProbeFigureChoice?.Invoke(_givenLengthChronons[g], _weightedScratch, decision.Figures);
                    }
                }
                else
                {
                    local = PickVoice(st, col);
                    // The trace recorder keeps its own list; otherwise the
                    // phase's reused scratch list takes the refusals, for the
                    // hot-spot account only (S0). Nothing in the enumeration
                    // decides by whether a list was passed.
                    bool recorderDetail = _recorder is { WantsRefusalDetail: true };
                    List<RefusedPitch> refusalDetail;
                    if (recorderDetail) refusalDetail = new List<RefusedPitch>();
                    else { refusalDetail = st.ScratchDetail; refusalDetail.Clear(); }
                    freshDetail = refusalDetail;
                    decision = RentDecision();
                    int offered;
                    var candidates = EnumerateDecision(st, local, col, out obligationBlocked, out offered,
                        decision.OwnCandidates ??= new(32), refusalDetail);
                    if (_recorder is not null)
                    {
                        var c = _columns[col];
                        _recorder.RecordDecision(new DecisionPreparedTraceEvent(
                            phaseVoices[local], _req.FreeSlots[phaseVoices[local]].Name,
                            col, c.Start, c.Length, c.Phrase,
                            recorderDetail ? refusalDetail : (IReadOnlyList<RefusedPitch>)Array.Empty<RefusedPitch>(),
                            candidates.Take(offered).Select(x => x.Pitch & 0xFF).ToList()),
                            detailSkipped: !recorderDetail);
                    }
                    decision.Voice = phaseVoices[local];
                    decision.Onset = col;
                    decision.Candidates = candidates;
                    decision.CandidateLimit = offered;
                    decision.Phrase = _columns[col].Phrase;
                }
                int tryIdx = 0;

                while (true)
                {
                    bool placed = decision.IsFigureDecision
                        ? TryAssignFigure(st, local, decision, ref tryIdx)
                        : TryPlace(st, local, decision, ref tryIdx);
                    if (placed)
                    {
                        if (decision.IsFigureDecision) break; // no budget charge
                        if (_steps > _limits.MaxSteps)
                            return (BuildDeadEnd(st, decision.Voice, decision.Onset,
                                DeadEndCause.StepBudgetExhausted, priorComposed), st);
                        // Ruling C43: the time allotment, consulted where the
                        // step budget is. A declined grant latches, so every
                        // later rebuild attempt of this run stops here at once.
                        if (_timeGovernor is not null && !_timeGovernor.ShouldContinue())
                            return (BuildDeadEnd(st, decision.Voice, decision.Onset,
                                DeadEndCause.TimeAllotmentDeclined, priorComposed), st);
                        // The per-phrase work budget (2026-07-28): nearly all
                        // of a failing search's work lands inside its one
                        // failing phrase, so fail the attempt early there and
                        // let the C9-31 rebuild ladder take over. The bound
                        // was measured on ONE-voice phases (largest observed
                        // ≈1,500 placements); a phase composing more voices
                        // does proportionally more legitimate work in a
                        // phrase, so the budget scales by the phase's voice
                        // count (2026-08-04, the four-voice build — a run
                        // that never hits the budget is untouched), and by
                        // the phrase's length past the limits' length (C135
                        // first amendment, 2026-11-21).
                        if (++phrasePlacements[decision.Phrase]
                            > _limits.MaxPlacementsPerPhrase * st.Voices.Count * ProbePhraseBudgetScale
                              * PhraseLengthBudgetFactor(decision.Phrase))
                            return (BuildDeadEnd(st, decision.Voice, decision.Onset,
                                DeadEndCause.PhraseWorkBudgetExhausted, priorComposed), st);
                        break; // placed — back to the main loop
                    }

                    // Dead end at (voice, col): unwind. An obligation that
                    // emptied the list backjumps through its creating decision.
                    deadVoice = phaseVoices[local]; deadOnset = col;
                    if (freshArrival)
                        RecordEmptyArrival(st, local, col, decision.IsFigureDecision ? null : freshDetail);
                    freshArrival = false;
                    int backjumpDepth = obligationBlocked
                        && BindingObligation(st, phaseVoices[local], col) is { } ob
                        ? ob.CreatorDepth : -1;

                    // The failed record is not in the trail (a placed one is
                    // added there; a resumed one was popped): back to the pool.
                    ReturnDecision(decision);
                    // Ruling C203 first amendment: a statement's note was refused too often, or no
                    // note was found here too often: the voices go back.
                    if (_goesBack && (_stuckAtAStatement || st.EmptyArrivals[local][col] >= EmptyArrivalsBeforeGoingBack))
                    {
                        _stuckAtAStatement = false;
                        return (BuildDeadEnd(st, deadVoice, deadOnset, DeadEndCause.SearchSpaceExhausted, priorComposed), st);
                    }
                    Decision? resume = PopToResumable(st, backjumpDepth);
                    if (resume is null)
                    {
                        var cause = st.FloorBlocked ? DeadEndCause.SearchSpaceExhausted
                                  : st.VisitBlocked ? DeadEndCause.VisitCapExhausted
                                  : DeadEndCause.SearchSpaceExhausted;
                        return (BuildDeadEnd(st, deadVoice, deadOnset, cause, priorComposed), st);
                    }

                    local = st.Voices.IndexOf(resume.Voice);
                    col = resume.Onset;
                    decision = resume;
                    obligationBlocked = false;
                    tryIdx = resume.ChoiceIdx + 1;

                    int seams = _columns[st.HighWater].Phrase - _columns[col].Phrase;
                    if (seams > _maxSeamsCrossed) _maxSeamsCrossed = seams;
                }
            }

            CommitPhase(st, phaseIndex);
            return (null, st);
        }

        /// <summary>The hot-spot advisor, stage S0 (2026-11-06): one fresh
        /// arrival at (voice, column) found nothing it could place. Counts it
        /// and sums its refusals — the enumeration's (<paramref name="detail"/>,
        /// null for a figure decision) and the placement test's — by gate,
        /// partner and pitch. Read by <see cref="BuildDeadEnd"/> alone.</summary>
        private void RecordEmptyArrival(PhaseState st, int local, int col, List<RefusedPitch>? detail)
        {
            if (st.EmptyArrivals is null) return; // the windowed outer phase builds no counters
            int arrivals = ++st.EmptyArrivals[local][col];
            // The leading column's latest arrival: the picture of the phase's
            // voices is taken again (each arrival there passes the old best).
            if (arrivals > st.HotBest)
            {
                st.HotBest = arrivals;
                st.HotBestLocal = local;
                st.HotBestCol = col;
                st.HotSnapshot = SnapshotStanding(st);
                st.HotFigures = new GivenNoteRhythm?[st.Voices.Count][];
                for (int i = 0; i < st.Voices.Count; i++)
                    st.HotFigures[i] = _figureOf[st.Voices[i]] is { } figs
                        ? (GivenNoteRhythm?[])figs.Clone() : Array.Empty<GivenNoteRhythm?>();
                if (_noteMode is not null)
                {
                    st.HotNoteMode = new bool[]?[st.Voices.Count];
                    for (int i = 0; i < st.Voices.Count; i++)
                        st.HotNoteMode[i] = (bool[]?)_noteMode[st.Voices[i]]?.Clone();
                }
            }
            var key = (st.Voices[local], col);
            if (!st.HotRefusals.TryGetValue(key, out var agg))
                st.HotRefusals[key] = agg = new();
            static void Bump(Dictionary<(string, int, int, int), long> a, in RefusedPitch r)
            {
                var k = (r.Reason, r.PartnerFreeSlot, r.PartnerFixedVoice, r.Pitch);
                a[k] = a.TryGetValue(k, out long c) ? c + 1 : 1;
            }
            if (detail is null)
            {
                Bump(agg, new RefusedPitch(-1, "no-rhythm-figure-fits"));
                return;
            }
            foreach (var r in detail) Bump(agg, r);
            foreach (var r in st.ScratchPlacement) Bump(agg, r);
        }

        /// <summary>Every phase voice's placed notes as they stand now, as the
        /// partial emission writes them (attack, length, pitch; no role or
        /// annotation). For the hot-spot picture (<see cref="PhaseState.HotSnapshot"/>).</summary>
        private List<VoiceEvent>[] SnapshotStanding(PhaseState st)
        {
            var picture = new List<VoiceEvent>[st.Voices.Count];
            for (int i = 0; i < st.Voices.Count; i++)
            {
                int v = st.Voices[i];
                var events = new List<VoiceEvent>();
                for (int o = 0; o < _columns.Length; o++)
                {
                    if (!_startsHere[v][o]) continue;
                    if (st.Assignment[i][o] is not int pitch) continue;
                    events.Add(new VoiceEvent(_columns[o].Start, SlotLength(v, o), pitch));
                }
                picture[i] = events;
            }
            return picture;
        }

        /// <summary>The hot-spot account of a dying phase (S0): the (voice,
        /// column) with the most empty arrivals, ties to the earliest column;
        /// its refusals summed by gate and partner, largest first; the column
        /// whose decisions exhausted most often (summed over the phase's
        /// voices). Null when the phase recorded no empty arrival.</summary>
        private HotSpotAccount? BuildHotSpot(PhaseState st)
        {
            if (st.EmptyArrivals is null) return null; // the windowed outer phase builds no counters
            int bestLocal = -1, bestCol = -1, best = 0, total = 0;
            for (int i = 0; i < st.Voices.Count; i++)
                for (int c = 0; c < st.EmptyArrivals[i].Length; c++)
                {
                    int e = st.EmptyArrivals[i][c];
                    total += e;
                    if (e > best || (e == best && e > 0 && c < bestCol)) { best = e; bestLocal = i; bestCol = c; }
                }
            if (bestLocal < 0) return null;
            // The column tracked at the arrivals is the one the picture of the
            // voices belongs to (ties go to the first to reach the count there).
            if (st.HotBestLocal >= 0)
            {
                bestLocal = st.HotBestLocal;
                bestCol = st.HotBestCol;
                best = st.EmptyArrivals[bestLocal][bestCol];
            }
            int exCol = 0, exBest = -1;
            for (int c = 0; c < _columns.Length; c++)
            {
                int sum = 0;
                for (int i = 0; i < st.Voices.Count; i++) sum += st.Exhausts[i][c];
                if (sum > exBest) { exBest = sum; exCol = c; }
            }
            int slot = st.Voices[bestLocal];
            var refusals = new List<HotSpotRefusal>();
            if (st.HotRefusals.TryGetValue((slot, bestCol), out var agg))
            {
                foreach (var g in agg.GroupBy(kv => (kv.Key.Reason, kv.Key.PartnerFree, kv.Key.PartnerFixed)))
                {
                    string? partner = g.Key.PartnerFree >= 0 ? _req.FreeSlots[g.Key.PartnerFree].Name
                        : g.Key.PartnerFixed >= 0 ? _req.FixedVoices[g.Key.PartnerFixed].Name
                        : null;
                    refusals.Add(new HotSpotRefusal(g.Key.Reason, partner, g.Key.PartnerFixed >= 0,
                        g.Sum(kv => kv.Value),
                        g.Select(kv => kv.Key.Pitch).Where(p => p >= 0).Distinct().OrderBy(p => p).ToList()));
                }
                refusals.Sort((a, b) => b.Count.CompareTo(a.Count));
            }
            return new HotSpotAccount(slot, _req.FreeSlots[slot].Name, bestCol,
                _columns[bestCol].Start, SlotLength(slot, bestCol), _columns[bestCol].Phrase,
                best, total, exCol, _columns[exCol].Start,
                _deepestOnsetEver >= 0 ? _columns[_deepestOnsetEver].Start : -1, refusals);
        }

        /// <summary>Commit: assignments join the given layer; violations are
        /// kept, and each voice's per-phrase costs are stored so a later discard
        /// (C9-31 rebuild) can subtract them exactly. The violation report of
        /// every standing note is written here (<see cref="ReportInReverse"/>),
        /// not at each placement.</summary>
        private void CommitPhase(PhaseState st, int phaseIndex)
        {
            _finishedGroups.Add(st.Voices.ToList());
            for (int i = 0; i < st.Voices.Count; i++)
            {
                _committed[st.Voices[i]] = st.Assignment[i];
                _committedViolations[st.Voices[i]] = new List<RuleViolation>();
                _committedPhraseCosts[st.Voices[i]] = new double[Math.Max(1, _phraseCount)];
            }
            if (!_reportAtCommit) { _recorder?.Record(new PhaseCommittedTraceEvent(phaseIndex)); return; }
            ReportInReverse(st);
            foreach (var d in st.Trail)
            {
                int slot = d.Voice;
                _committedViolations[slot].AddRange(d.Incurred!);
                _committedPhraseCosts[slot]![d.Phrase] += d.CostDelta;
            }
            _recorder?.Record(new PhaseCommittedTraceEvent(phaseIndex));
        }

        /// <summary>C27 2a: the phase voice whose FIGURE DECISION stands at
        /// this column, if any — figure decisions run before pitch work at a
        /// tick. Ties broken by the pure hash.</summary>
        private int PickFigureLocal(PhaseState st, int col)
        {
            int best = -1; double bestKey = double.MaxValue;
            for (int i = 0; i < st.Voices.Count; i++)
            {
                if (st.Frontier[i] != col || st.PendingFigureGiven[i] < 0) continue;
                double key = Jitter(st.Voices[i], col, 8192 + st.PendingFigureGiven[i]);
                if (key < bestKey) { bestKey = key; best = i; }
            }
            return best;
        }

        /// <summary>C27 2a: the ranked figure candidates for one free given
        /// note. The chooser supplies WEIGHTED shapes; the order is a
        /// deterministic weighted draw (exponential clocks over the salted
        /// jitter), so the FIRST candidate is distributed exactly as the
        /// pre-2a chooser drew — the C25 surface statistics stand wherever
        /// the first choice solves — and the rebuild ladder's salt varies
        /// the draw. A figure that cannot host one of the given note's pins
        /// is excluded.</summary>
        private void EnumerateFigures(
            PhaseState st, int local, int g, int col,
            List<(GivenNoteRhythm Shape, double Rank)> ranked)
        {
            int slot = st.Voices[local];
            var chooser = _req.FreeSlots[slot].FloridShapeChooser!;
            _censusPhrase = _columns[col].Phrase;   // the census cursor, figure decisions too
            var (decidedShapes, decidedLengths) = DecidedShapesBefore(slot, g);
            // C85 Phase 4a: the handoff opportunity, read from the decided
            // lattice only when a run profile rides the request — without
            // one no chooser consumes it, and the pre-4a path stays exact.
            int? handoffGap = _req.RunProfile is null ? null : HandoffGapSlotsAt(slot, col);
            if (handoffGap is int hg)
                Count(hg == 0 ? "figure-handoff-seamless"
                    : hg == 1 ? "figure-handoff-one-slot" : "figure-handoff-two-slot");
            // C89: a planned run-chain intent at this (slot, given) rides the
            // same call; the chooser scales quick initiation by it.
            double? intentScale = null;
            if (_runIntentScaleAt is not null
                && _runIntentScaleAt.TryGetValue((slot, g), out double intentValue))
            {
                intentScale = intentValue;
                Count("figure-run-intent");
            }
            // C109: a voice singing through a close inside a point takes the
            // figures of the phrase's middle there.
            bool throughG = SingsThroughClose(slot, _phraseOfGiven[g]);
            var weighted = _weightedScratch;
            // C100: a tie that must be held — the voice's previous note ties into
            // this given note and opened its figure (TieMustBeHeld) — admits only
            // the figures whose first attack falls after the bar line, the held
            // half; and a figure whose own tie must be held is offered only where
            // the next given note can take such a figure.
            bool heldIn = TieHolderInto(slot, g) >= 0;
            // C130 first stage (test program only): on a whole-bar given note the
            // bar rhythms come from the probe's table, not from the chooser.
            if (BarRhythmsAt(g) is { } barRhythms)
            {
                weighted.Clear();
                weighted.AddRange(barRhythms(heldIn,
                    _givenIsPhraseLast[g] && !throughG, _givenIsPhrasePenult[g] && !throughG));
            }
            else
            chooser.WeightedShapesInto(weighted,
                g, _givenCount, _givenIsPhraseLast[g] && !throughG, _givenIsPhrasePenult[g] && !throughG,
                decidedShapes,
                _givenLengthChronons[g],
                decidedLengths, _givenPhrasePosition[g],
                handoffGap, intentScale);
            bool mustHoldIn = heldIn && _figureOf[slot][g - 1] is GivenNoteRhythm prevShape
                && TieMustBeHeld(slot, g - 1, prevShape);
            // C105: a planned figure's striker attacks at the bar line.
            bool mustStrike = MustStrikeAt(slot, g);
            // C113: the striker's drawn motion at the resolution — a hold
            // admits only the shapes with no attack at the resolution column,
            // a step or a leap only those with one.
            int motionFigure = mustStrike && !ProbeAgentAtResolutionOff
                && _strikeAtGiven.TryGetValue((slot, g), out int mf) ? mf : -1;
            bool shortNoteBefore = false;
            if (ProbeDissonanceBeforeRestRefused && col > 0 && SoundingStartOf(slot, col - 1) is int before && before >= 0)
            {
                long beforeLength = SlotLength(slot, before);
                shortNoteBefore = _columns[before].Start + beforeLength == _columns[col].Start
                    && beforeLength <= (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
            }
            // 2026-11-28 experiment: on a given note shorter than a minim, where the chooser
            // offers the single note alone, the hold stands beside it, drawn as often as
            // Palestrina's note struck where the held note was struck goes on sounding.
            int holderForHold = -1;
            if (_holdsOn && weighted.Count == 1 && weighted[0].Shape == GivenNoteRhythm.SingleNote
                && weighted[0].Weight > 0 && !mustHoldIn && !mustStrike && motionFigure < 0
                && MelodicValueClasses.ClassOf(_givenLengthChronons[g]) is MelodicValueClass.Fusa or MelodicValueClass.Semiminim
                && (holderForHold = HoldableInto(slot, g)) >= 0)
            {
                double share = Math.Min(HoldShare(holderForHold, g), 0.99);
                int holdWeight = (int)Math.Round(1000 * share / (1 - share));
                if (holdWeight > 0)
                {
                    weighted[0] = (GivenNoteRhythm.SingleNote, 1000);
                    weighted.Add((GivenNoteRhythm.HeldThrough, holdWeight));
                    Count("hold-offered");
                }
            }
            bool Admits(GivenNoteRhythm shape)
            {
                // 2026-11-28 experiment: the hold only where it was offered above.
                if (shape == GivenNoteRhythm.HeldThrough && holderForHold < 0) { _admitWhy = "hold-not-holdable"; return false; }
                var attacks = _figureTable[g][(int)shape];
                if (attacks is null) { _admitWhy = "no such rhythm in this bar"; return false; }
                if (!PinsHostable(slot, g, attacks.Length)) { Count("figure-pin-unhostable"); _admitWhy = "figure-pin-unhostable"; return false; }
                // C130 first stage: a shape written only after a note held in.
                if (!heldIn && VoiceRhythmGrid.NeedsHeldIn(shape)) { Count("figure-needs-held-in"); _admitWhy = "figure-needs-held-in"; return false; }
                // Ruling C192: two crotchets and a minim only after a crotchet or a shorter note.
                if (_crotchetPairBetweenMinimsRefused && shape == GivenNoteRhythm.TwoCrotchetsMinim && !AShortNoteLeadsInto(slot, col))
                { Count("figure-crotchet-pair-between-minims"); _admitWhy = "figure-crotchet-pair-between-minims"; return false; }
                // Probe (2026-11-15; test program only): a bar rhythm that begins with a
                // rest is not written straight after a note of a crotchet or less — no
                // voice of Palestrina's breaks off on a crotchet.
                if (ProbeDissonanceBeforeRestRefused && !heldIn && StartsLate(g, shape) && shortNoteBefore)
                { Count("figure-rest-after-crotchet"); _admitWhy = "figure-rest-after-crotchet"; return false; }
                // Ruling C184: a rest the search itself would begin a bar with (the bar's
                // rhythms are drawn by ByLengthPitchTogether) is refused where it would leave
                // fewer than five minims to sing between it and another rest of the voice.
                if (!heldIn && shape == GivenNoteRhythm.RestThenNote && BarRhythmsAt(g) is not null && RestStandsNear(slot, g))
                { Count("figure-rest-near-a-rest"); _admitWhy = "figure-rest-near-a-rest"; return false; }
                // Ruling C203 first amendment: the voices rest before their statements of a soggetto.
                if (!heldIn && shape == GivenNoteRhythm.RestThenNote && RestOfItsOwnWithheld(slot, g))
                { Count("figure-rest-withheld"); _admitWhy = "figure-rest-withheld"; return false; }
                if (mustHoldIn && !StartsLate(g, shape)) { Count("figure-tie-must-hold"); _admitWhy = "figure-tie-must-hold"; return false; }
                if (mustStrike && StartsLate(g, shape)) { Count("figure-must-strike"); _admitWhy = "figure-must-strike"; return false; }
                if (motionFigure >= 0)
                {
                    int resolutionCol = _figures[motionFigure].ResolutionCol;
                    bool attacksAtResolution = false;
                    foreach (var at in attacks) if (at.Col == resolutionCol) { attacksAtResolution = true; break; }
                    bool hold = _figures[motionFigure].Plan.StrikerAtResolution == Suspensions.StrikerMotion.Hold;
                    if (hold == attacksAtResolution) { Count("figure-striker-motion"); _admitWhy = "figure-striker-motion"; return false; }
                }
                if (_givenAbuts[g] && VoiceRhythmGrid.ShapeTiesOver(shape)
                    && (shape == GivenNoteRhythm.TwoNotesTied || !heldIn || BarRhythmsAt(g) is not null)
                    && !CanHoldInto(slot, g))
                {
                    Count("figure-tie-unholdable"); _admitWhy = "figure-tie-unholdable";
                    return false;
                }
                return true;
            }
            ranked.Clear();
            foreach (var (shape, weight) in weighted)
            {
                if (weight <= 0 || !Admits(shape)) continue;
                double u = Math.Max(Jitter(slot, col, 4096 + (int)shape), 1e-12);
                ranked.Add((shape, -Math.Log(u) / weight));
            }
            // C105: a planned figure's held voice takes its figure's shape
            // first; the chooser's own draw stands behind it, so a figure the
            // pitches cannot realize gives way here instead of dead-ending.
            if (_figurePreferred.Count > 0
                && _figurePreferred.TryGetValue((slot, g), out var preferred)
                && !_figureAbandoned[preferred.Figure])
            {
                int at = -1;   // a loop, not FindIndex: a lambda here put the method's locals on the heap
                for (int i = 0; i < ranked.Count; i++)
                    if (ranked[i].Shape == preferred.Shape) { at = i; break; }
                if (at >= 0) ranked.RemoveAt(at);
                if (at >= 0 || Admits(preferred.Shape))
                {
                    ranked.Insert(0, (preferred.Shape, double.NegativeInfinity));
                    Count("figure-planned-first");
                    if (ProbeFigureBreakdown?.GetOrAdd($"held rank {_registerRank[slot]} planned rhythm {preferred.Shape}: offered first", _ => new int[3]) is { } offeredFirst)
                        System.Threading.Interlocked.Increment(ref offeredFirst[0]);
                }
                else if (ProbeFigureBreakdown?.GetOrAdd($"held rank {_registerRank[slot]} planned rhythm {preferred.Shape}: not offered, {_admitWhy}", _ => new int[3]) is { } notOffered)
                    System.Threading.Interlocked.Increment(ref notOffered[0]);
            }
            if (mustHoldIn && ranked.Count == 0) Count("figure-tie-hold-impossible");
            if (ranked.Count == 0 && !mustHoldIn
                && _figureTable[g][(int)GivenNoteRhythm.SingleNote] is { } single
                && PinsHostable(slot, g, single.Length))
            {
                // The chooser offered nothing usable — the voice still has to
                // write the given note.
                ranked.Add((GivenNoteRhythm.SingleNote, 0.0));
                // C113: a striker drawn to move at the resolution writes a
                // hold instead; counted, not prevented.
                if (motionFigure >= 0 && _figures[motionFigure].Plan.StrikerAtResolution != Suspensions.StrikerMotion.Hold)
                    Count("figure-striker-motion-lapsed");
            }
            ranked.Sort((a, b) => a.Item2.CompareTo(b.Item2));
        }

        /// <summary>Probe (2026-11-15, the crotchet trace; test program only): at every
        /// rhythm decision, the given note's length, the chooser's weighted shapes, and
        /// the shapes admitted, in the order they will be tried (the statement discount
        /// applied). Per thread; null in production.</summary>
        [ThreadStatic] internal static Action<long, IReadOnlyList<(GivenNoteRhythm Shape, int Weight)>,
            IReadOnlyList<(GivenNoteRhythm Shape, double Rank)>>? ProbeFigureChoice;

        /// <summary>Probe (2026-11-15): at a solved search, each free voice's written shape
        /// at each given note, with the given note's length. Per thread; null in production.</summary>
        [ThreadStatic] internal static Action<long, GivenNoteRhythm>? ProbeShapeWritten;
        /// <summary>Probe (2026-11-15): at a solved search, how each sung bar of each free
        /// voice was written. Per thread; null in production.</summary>
        [ThreadStatic] internal static Action<string>? ProbeBarKind;
        /// <summary>Probe (2026-11-15): each refusal by the pair rule of a step on the bar's
        /// second or fourth crotchet that is dissonant with a held note — a summary key
        /// and the refusing charge's own text. Per thread; null in production.</summary>
        [ThreadStatic] internal static Action<string, string>? ProbePairRefusal;

        // ── ByLengthPitchTogether (2026-11-15, his "rhythm ... needs to be as plastic as the
        // choice of pitches. The two must work together"; TEST PROGRAM ONLY) ──────
        // In a freely written bar a voice chooses no bar rhythm. Each note is one
        // decision whose candidates are pairs of a LENGTH and a PITCH, ranked as a
        // whole: the pitch's own rank, plus a draw on Palestrina's rate for that
        // length at that place in the bar, less a preference where the length puts
        // the voice's next note on a weak crotchet that can pass. Placing the note
        // writes where the voice strikes next. A bar that is planned (a prescribed
        // rhythm, a pinned tone, a planned suspension, a phrase's last two bars) or
        // that a bar rhythm's tie is held into keeps its bar rhythm.

        /// <summary>Probe: the lengths (in crotchets) a note struck on a crotchet place
        /// of the bar (0 to 3) may take, with their weights. Set, it turns note-by-note
        /// writing on. Per thread; null in production.</summary>
        [ThreadStatic] internal static Func<int, IReadOnlyList<(int Crotchets, double Weight)>>? ProbeNoteLengths;
        /// <summary>Probe: how many ranking points one unit of the length draw is worth
        /// against the pitch ranks. Per thread.</summary>
        [ThreadStatic] internal static double ProbeNoteRhythmScale;
        /// <summary>Probe: the preference for a length that puts the voice's next note on
        /// the bar's second or fourth crotchet where a step from the candidate pitch
        /// would there be dissonant with a held note and could step on. Per thread.</summary>
        [ThreadStatic] internal static double ProbeNotePassingAhead;
        /// <summary>Probe: the price on such a length where no step could pass there. Per thread.</summary>
        [ThreadStatic] internal static double ProbeNoteNoPassPrice;

        private bool[][]? _noteMode;   // [slot][given] the bar is written note by note
        private readonly List<(int Pitch, double Rank)> _noteInnerScratch = new(64);

        // Test tap (C105 trace, 2026-11-17): why the last rhythm shape put to the
        // admission test was refused.
        private string _admitWhy = "";

        private bool InNoteMode(int slot, int g)
            => _noteMode is { } all && all[slot] is { } bars && g >= 0 && g < bars.Length && bars[g];

        /// <summary>Whether bar <paramref name="g"/> is one this voice may write note by
        /// note: a whole bar of four crotchet columns, sung, with nothing planned in it.</summary>
        private bool NoteModeBar(int slot, int g)
        {
            if (_noteMode is not { } all || all[slot] is null || g < 0 || g >= _givenCount) return false;
            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            if (_givenLengthChronons[g] != whole) return false;
            // Ruling C171: a bar the kept music wrote note by note is written so again,
            // whatever the plans drawn again say of it.
            if (_keptNoteMode?[slot] is { } keptByNote && keptByNote[g])
            {
                if (_givenRemoved[slot][g]) return false;
                for (int k = 0; k < 4; k++)
                    if (CrotchetColumn(g, k) < 0) return false;
                return true;
            }
            if (_givenRemoved[slot][g] || _figureForced[slot][g]) return false;
            if (_pinsByGiven[slot][g] is not null || _imitPinsByGiven[slot][g] is not null) return false;
            if (_figurePreferred.ContainsKey((slot, g)) || _strikeAtGiven.ContainsKey((slot, g))) return false;
            if (_voiceGivenEnd?[slot] is { } ends && ends[g] != long.MaxValue) return false;
            // (A phrase's last two bars are written note by note too where nothing is
            // planned in them — his "yes, do that", 2026-11-15; see ClosesPhraseAt.)
            for (int k = 0; k < 4; k++)
                if (CrotchetColumn(g, k) < 0) return false;
            for (int c = _firstColumnOfGiven[g]; c < _firstColumnOfGiven[g + 1]; c++)
                if (_pinnedPitch[slot][c] is not null || _imitationPinnedPitch[slot][c] is not null
                    || _keptPitch?[slot]?[c] is not null) return false;
            return true;
        }

        /// <summary>Test tap's words (2026-12-14): which of <see cref="NoteModeBar"/>'s
        /// conditions closes a bar to note-by-note generation.</summary>
        private string WhyNotANoteModeBar(int slot, int g)
        {
            if (_noteMode is not { } all || all[slot] is null) return "the voice is not generated note by note";
            if (_givenLengthChronons[g] != (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE) return "the bar is not a semibreve long";
            if (_givenRemoved[slot][g]) return "the voice rests through the bar";
            if (_figureForced[slot][g]) return "the bar's rhythm is fixed";
            if (_pinsByGiven[slot][g] is not null) return "a cadence plan fixes a note in the bar";
            if (_imitPinsByGiven[slot][g] is not null) return "an entry fixes a note in the bar";
            if (_figurePreferred.ContainsKey((slot, g))) return "a rhythm is preferred for the bar";
            if (_strikeAtGiven.ContainsKey((slot, g))) return "the voice's strike in the bar is fixed";
            if (_voiceGivenEnd?[slot] is { } ends && ends[g] != long.MaxValue) return "the voice ends early in the bar (a rest follows)";
            for (int k = 0; k < 4; k++) if (CrotchetColumn(g, k) < 0) return "the bar has no column on each crotchet";
            return "a note of the bar is fixed";
        }

        /// <summary>The column of a bar's crotchet place (0 to 3), or −1.</summary>
        private int CrotchetColumn(int g, int place)
            => ColumnAt(_columns[_firstColumnOfGiven[g]].Start
                + place * ((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4));

        /// <summary>The crotchet place (0 to 3) of a column in its bar; −1 off the crotchets.</summary>
        private int CrotchetPlaceOf(int col)
        {
            long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
            long into = _columns[col].Start - _columns[_firstColumnOfGiven[_columns[col].GivenIndex]].Start;
            return into % crotchet == 0 ? (int)(into / crotchet) : -1;
        }

        /// <summary>Whether a note of this length struck at <paramref name="col"/> can be
        /// written: one that crosses a bar line needs every bar it enters, up to the bar
        /// of the voice's next note, to follow with no rest and be free for note-by-note
        /// writing.</summary>
        private bool NoteLengthFits(int slot, int col, int crotchets)
        {
            int g = _columns[col].GivenIndex;
            int end = CrotchetPlaceOf(col) + crotchets;
            // A phrase's last bar, where the voice closes: one note, held to the bar's end.
            if (ClosesPhraseAt(slot, g)) return end == 4;
            if (end <= 4) return true;
            // Ruling C188 tenth amendment: the note a cadence formula requires the voice to
            // HOLD over the arrival may be held into the phrase's last bar, to the moment the
            // formula names: a minim into that bar (the note it falls or moves to is then the
            // closing note) or to that bar's end (the bar after decides its own).
            int heldCrotchets = HeldOverTheArrivalCrotchets(slot, g + 1);
            for (int b = g + 1; b <= g + end / 4; b++)
            {
                bool heldInto = b == g + 1 && heldCrotchets > 0 && end == 4 + heldCrotchets;
                if (!_givenAbuts[b - 1] || !NoteModeBar(slot, b) || _figureOf[slot][b] is not null
                    // The closing note is struck in the last bar, where the close's
                    // rules judge it; no other note is held into that bar.
                    || (ClosesPhraseAt(slot, b) && !heldInto)) return false;
                if (heldInto && heldCrotchets == 4 && ClosesPhraseAt(slot, b)) return true;
            }
            return true;
        }

        /// <summary>Ruling C188 tenth amendment: where a cadence plan still standing requires
        /// this voice to hold a note over the start of bar <paramref name="g"/> (a phrase's
        /// last bar where the voice closes): how many crotchets into that bar the held note
        /// sounds (2 or 4); 0 where nothing is required held.</summary>
        private int HeldOverTheArrivalCrotchets(int slot, int g)
        {
            if (!HeldOverTheArrivalAllowed || g >= _givenCount || _requiredTones?[slot] is not { } spans) return 0;
            long barStart = _columns[_firstColumnOfGiven[g]].Start;
            long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
            foreach (var rt in spans)
                if (((rt.HeldInto && rt.Start == barStart) || rt.HeldThrough == barStart) && !_planAbandoned[slot][rt.Zone])
                    return (int)((rt.End - barStart) / crotchet) is 2 or 4 ? (int)((rt.End - barStart) / crotchet) : 0;
            return 0;
        }
        /// <summary>Ruling C188 tenth amendment (not per thread; the test program's switch
        /// "nohold" turns it off): the note a formula requires held over the arrival may be
        /// held into the phrase's last bar.</summary>
        internal static bool HeldOverTheArrivalAllowed = true;
        /// <summary>What the length that holds such a note over the arrival is preferred by in
        /// the ranking (the lengths' own draws lie far below it, so it is tried first).</summary>
        internal static double HeldOverTheArrivalPreference = 100000;
        /// <summary>Ruling C188 tenth amendment: how many visits to a decision the holding
        /// length is offered alone before the other lengths are offered beside it (0 = it
        /// is never offered alone, as built: at 8 the four-mode set held 52 planned notes
        /// against 50 at 0, no gain). Not per thread; the test program's "holdalone=N".</summary>
        internal static int HeldOverTheArrivalTriedAloneTimes = 0;
        private Dictionary<(int Slot, int Col), int>? _heldAloneVisits;
        /// <summary>Test tap (per thread; null in production): see where it is read.</summary>
        [ThreadStatic] internal static Action<string>? ProbeHeldOverTheArrival;
        /// <summary>Test switch (not per thread): the note before a formula's tone is not judged
        /// by whether the exit rule licenses its move onto that tone (as before ruling C188
        /// tenth amendment).</summary>
        internal static bool ProbeFormulaExitLookAheadOff;

        /// <summary>Whether bar <paramref name="g"/> is the last of its phrase and the
        /// voice closes there (it does not sing through the close).</summary>
        private bool ClosesPhraseAt(int slot, int g)
            => _givenIsPhraseLast[g] && !SingsThroughClose(slot, _phraseOfGiven[g]);

        /// <summary>Writes the end of a note of this length struck at <paramref name="col"/>:
        /// the mark of the voice's next attack, and the bars the note enters opened for
        /// note-by-note writing. A note ending on the line of a bar that keeps a bar
        /// rhythm writes nothing — the bar line ends it and that bar decides its own.</summary>
        private NoteMarks ApplyNoteLength(int slot, int col, int crotchets)
        {
            int g = _columns[col].GivenIndex;
            int end = CrotchetPlaceOf(col) + crotchets;
            int gEnd = g + end / 4, endPlace = end % 4;
            // Probe (2026-11-16, his "Yes." to a dissonant passing crotchet on the bar's
            // middle; test program only): a CROTCHET struck on the bar's middle is judged
            // as a weak note, at this share of such places, for as long as it stands
            // (Palestrina's crotchets there are dissonant with a held note 11.1% of the
            // time; ours never were, the middle being judged strong whatever the length).
            bool middleWeakened = false;
            if (ProbeMiddleCrotchetWeakShare > 0 && crotchets == 1 && CrotchetPlaceOf(col) == 2 && _slotIsStrong[slot][col]
                && ((uint)(slot * 961748941 + col * 15485917 + 47) % 1000) < ProbeMiddleCrotchetWeakShare * 1000)
            {
                _slotIsStrong[slot][col] = false;
                middleWeakened = true;
            }
            if (end == 4 && !(g + 1 < _givenCount && _givenAbuts[g] && NoteModeBar(slot, g + 1)
                              && _figureOf[slot][g + 1] is null))
                return new NoteMarks(-1, 0, -1, false, middleWeakened);
            // Ruling C188 tenth amendment: a note held through the whole of a phrase's last bar
            // ends on that bar's line; the bar after decides its own, unless it is free for
            // note-by-note writing (then the voice's next note is marked there as usual).
            if (end == 8 && ClosesPhraseAt(slot, g + 1)
                && !(g + 2 < _givenCount && _givenAbuts[g + 1] && NoteModeBar(slot, g + 2) && _figureOf[slot][g + 2] is null))
            {
                _figureOf[slot][g + 1] = GivenNoteRhythm.SingleNote;
                _noteMode![slot][g + 1] = true;
                _slotRunsPast[slot][col] = true;
                return new NoteMarks(-1, g + 1, g + 1, true, middleWeakened);
            }
            for (int b = g + 1; b <= gEnd; b++)
            {
                _figureOf[slot][b] = GivenNoteRhythm.SingleNote;
                _noteMode![slot][b] = true;
            }
            int mark = CrotchetColumn(gEnd, endPlace);
            SetStart(slot, mark, true);
            _slotIsStrong[slot][mark] = endPlace is 0 or 2;
            _slotRunsPast[slot][mark] = false;
            _slotSubdivIndex[slot][mark] = endPlace;
            _slotSubdivCount[slot][mark] = 4;
            bool ranPast = end > 4;
            if (ranPast) _slotRunsPast[slot][col] = true;
            return new NoteMarks(mark, g + 1, gEnd, ranPast, middleWeakened);
        }

        private void RevertNoteLength(int slot, int col, NoteMarks m)
        {
            if (m.MiddleWeakened) _slotIsStrong[slot][col] = true;
            if (m.MarkCol < 0 && m.FigTo < m.FigFrom) return;
            if (m.MarkCol >= 0)
            {
                SetStart(slot, m.MarkCol, false);
                _slotIsStrong[slot][m.MarkCol] = false;
                _slotRunsPast[slot][m.MarkCol] = false;
                _slotSubdivIndex[slot][m.MarkCol] = -1;
                _slotSubdivCount[slot][m.MarkCol] = -1;
            }
            for (int b = m.FigFrom; b <= m.FigTo; b++)
            {
                _figureOf[slot][b] = null;
                _noteMode![slot][b] = false;
            }
            if (m.RanPast) _slotRunsPast[slot][col] = false;
        }

        /// <summary>Ruling C205: whether every other voice that sounds at <paramref name="time"/>
        /// begins a note there, as far as the voices are written, and at least two generated voices do
        /// (a given melody's notes alone do not make it so: with two given melodies the voices were
        /// left hardly a place to end a note). A voice not yet written so far is not counted, and
        /// neither is one that rests.</summary>
        private bool AllTheOthersStrikeAt(PhaseState st, int slot, long time)
        {
            int col = ColumnAt(time);
            if (col <= 0) return false;
            int striking = 0;
            for (int f = 0; f < _req.FixedVoices.Count; f++)
            {
                if (!_req.FixedVoices[f].Sounding || _fixedPitch[f][col] is null) continue;
                if (!_fixedAttacksHere[f][col]) return false;
            }
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                if (v == slot) continue;
                int at = SoundingStartOf(v, col);
                if (at < 0) continue;
                int written = at == col ? SoundingStartOf(v, col - 1) : at;
                int li = st.Voices.IndexOf(v);
                bool known = written >= 0 && (li >= 0 ? st.Assignment[li][written] : _committed[v]?[written]) is not null;
                if (at < col)
                {
                    if (known && _columns[at].Start + SlotLength(v, at) > time) return false;   // held through it
                    continue;
                }
                if (known) striking++;
            }
            return striking >= 2;
        }

        /// <summary>The candidates of one note-by-note decision: every pair of a length
        /// the probe's table allows at this place and a pitch the pitch enumeration
        /// passes under that length, the length carried above the pitch's eight bits.</summary>
        private List<(int Pitch, double Rank)> EnumerateNotes(
            PhaseState st, int local, int col, out bool obligationBlocked, out int offered,
            List<(int Pitch, double Rank)> own, List<RefusedPitch>? refusalDetail)
        {
            int slot = st.Voices[local];
            int placeHere = CrotchetPlaceOf(col);
            var lengths = ProbeNoteLengths!(placeHere);
            // Ruling C171: a kept note struck here in a bar written note by note takes its
            // own length and no other (its pitch is the only one enumerated, C123).
            int keptCrotchets = _keptNoteCrotchets?[slot] is { } keptLengths ? keptLengths[col] : 0;
            if (keptCrotchets > 0)
            {
                _keptLengthAlone[0] = (keptCrotchets, 1.0);
                lengths = _keptLengthAlone;
            }
            // Probe (2026-11-22, melody as source): a length that carries the note over
            // the bar line is weighted by voice, the lowest voice apart from the others.
            double crossingFactor = _registerRank[slot] == MaxRegisterRank()
                ? ProbeCrossingLengthFactorLowest : ProbeCrossingLengthFactorUpper;
            if (crossingFactor <= 0) crossingFactor = 1;
            // Probe (2026-11-22, melody as source): each length's weight by the voice's
            // place in the texture (top, inner, bottom). With one table for every voice
            // the totals met Palestrina's while the voices did not: the top voice wrote
            // 9.8% crotchets against his 21.8%, the inner voices 25.3% against 20.7%.
            double[]? voiceFactors = ProbeNoteLengthFactorByVoice?[
                _registerRank[slot] == 0 ? 0 : _registerRank[slot] == MaxRegisterRank() ? 2 : 1];
            // Ruling C178: the note that ends the bar before the voice's last bar before a
            // rest (the note before its last) is weighted by its length once more:
            // Palestrina's lines broaden there (that note is a semibreve or longer in 51%
            // of his endings, in 26% of the program's).
            double[]? beforeLast = null;
            if (ProbeLastNotePricePerBit > 0 && ProbeLastNoteTable?.NoteBeforeLastLengthFactors is { Length: 4 } broadening
                && _lastBarBeforeRest?[slot] is { } lastBars
                && _columns[col].GivenIndex is >= 0 and int barHere && barHere + 1 < lastBars.Length && lastBars[barHere + 1])
                beforeLast = broadening;
            // Ruling C205: a length is weighted once more where the note would end at a moment
            // when every other voice that sounds is known to strike.
            double allStrikeFactor = ProbeAllStrikeLengthFactor > 0 ? ProbeAllStrikeLengthFactor : 1;
            long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
            double Weighted(int crotchets, double tableWeight)
            {
                if (keptCrotchets > 0) return 1.0;   // C171: the kept length stands whatever the tables say
                double w = placeHere + crotchets > 4 ? tableWeight * crossingFactor : tableWeight;
                if (voiceFactors is { Length: 6 })
                    w *= crotchets switch { 1 => voiceFactors[0], 2 => voiceFactors[1], 3 => voiceFactors[2],
                        4 => voiceFactors[3], 6 => voiceFactors[4], 8 => voiceFactors[5], _ => 1.0 };
                if (beforeLast is not null && placeHere + crotchets == 4) w *= beforeLast[crotchets - 1];
                if (allStrikeFactor != 1 && AllTheOthersStrikeAt(st, slot, _columns[col].Start + crotchets * crotchet)) w *= allStrikeFactor;
                return w;
            }
            // Ruling C192: no minim after two crotchets with which the bar begins after a minim,
            // a longer note or a rest. A kept note keeps its length.
            bool minimRefused = keptCrotchets == 0 && MinimAfterALoneCrotchetPair(slot, col);
            // Ruling C195 first amendment: in the opening before a given melody a drawn note is a
            // whole note at the longest.
            bool longRefused = keptCrotchets == 0 && WholeNoteAtTheLongest(col);
            double total = 0;
            foreach (var (crotchets, tableWeight) in lengths)
            {
                if ((minimRefused && crotchets == 2) || (longRefused && crotchets > 4)) continue;
                double weight = Weighted(crotchets, tableWeight);
                if (weight > 0 && NoteLengthFits(slot, col, crotchets)) total += weight;
            }
            own.Clear();
            bool anyBlocked = false;
            // Test tap (ruling C188 tenth amendment): at a decision in the bar before one the
            // voice's note may be held into, what became of the length that would hold it.
            int heldTapLength = 0;
            var heldTapDetail = refusalDetail;
            if (ProbeHeldOverTheArrival is { } heldTap && _columns[col].GivenIndex + 1 is int tapBar && tapBar < _givenCount
                && HeldOverTheArrivalCrotchets(slot, tapBar) is int tapHeld && tapHeld > 0)
            {
                int need = 4 + tapHeld - placeHere;
                double tableWeightOfIt = 0;
                foreach (var (c, w) in lengths) if (c == need) tableWeightOfIt = Weighted(c, w);
                string voice = _registerRank[slot] == 0 ? "top voice" : _registerRank[slot] == MaxRegisterRank() ? "lowest voice" : "inner voice";
                string where = $"{voice}, crotchet place {placeHere}, {need} crotchets";
                if (tableWeightOfIt <= 0) HeldTapAt(slot, tapBar, $"{where}: no such length is offered there");
                else if (!NoteLengthFits(slot, col, need))
                    HeldTapAt(slot, tapBar, $"{where}: the length does not fit: " + (!_givenAbuts[tapBar - 1] ? "the bars do not abut"
                        : !NoteModeBar(slot, tapBar) ? "the bar of the arrival is not free: " + WhyNotANoteModeBar(slot, tapBar)
                        : _figureOf[slot][tapBar] is not null ? "the bar of the arrival already has a rhythm" : "another cause"));
                else { heldTapLength = need; heldTapDetail ??= new List<RefusedPitch>(); }
            }
            // The same tap: at the note after one held a minim into the arrival's bar, what
            // refused it where no note at all was found.
            bool afterHeldTap = ProbeHeldOverTheArrival is not null && placeHere == 2 && heldTapLength == 0
                && HeldOverTheArrivalCrotchets(slot, _columns[col].GivenIndex) == 2
                && col > 0 && SoundingStartOf(slot, col - 1) is int heldFrom && heldFrom >= 0
                && heldFrom < _firstColumnOfGiven[_columns[col].GivenIndex];
            if (afterHeldTap) heldTapDetail ??= new List<RefusedPitch>();
            int afterHeldFrom = heldTapDetail?.Count ?? 0;
            // C160, the measuring program only: which refusals belong to which length.
            var detailByLength = _completable is not null && ProbeRefusalTotals is not null && refusalDetail is not null
                ? _detailByLengthScratch : null;
            detailByLength?.Clear();
            foreach (var (crotchets, tableWeight) in lengths)
            {
                double weight = Weighted(crotchets, tableWeight);
                if (weight <= 0 || (minimRefused && crotchets == 2) || (longRefused && crotchets > 4) || !NoteLengthFits(slot, col, crotchets)) continue;
                var marks = ApplyNoteLength(slot, col, crotchets);
                int detailFrom = refusalDetail?.Count ?? 0;
                int tapFrom = heldTapDetail?.Count ?? 0;
                var inner = Enumerate(st, local, col, out bool blocked, out _, _noteInnerScratch, crotchets == heldTapLength || afterHeldTap ? heldTapDetail : refusalDetail);
                if (crotchets == heldTapLength && ProbeHeldOverTheArrival is not null)
                    HeldTapAt(slot, _columns[col].GivenIndex + 1, (_registerRank[slot] == 0 ? "top voice" : _registerRank[slot] == MaxRegisterRank() ? "lowest voice" : "inner voice")
                        + $", crotchet place {placeHere}, {crotchets} crotchets: " + (inner.Count > 0 ? "OFFERED"
                            : "no pitch: " + string.Join(", ", heldTapDetail!.Skip(tapFrom).Select(d => d.Reason).Distinct().OrderBy(r => r))));
                detailByLength?.Add((crotchets, detailFrom, refusalDetail!.Count));
                anyBlocked |= blocked;
                // The length's draw: an exponential clock on its share, so with the
                // pitch ranks level the lengths fall at the table's rates.
                double u = Math.Max(Jitter(slot, col, 16384 + crotchets), 1e-12);
                double lengthRank = ProbeNoteRhythmScale * -Math.Log(u) * total / weight;
                // Ruling C188 tenth amendment: the length that holds the note over a cadence's
                // arrival, where the voice's plan says it may be held, is tried first.
                if (placeHere + crotchets > 4 && _columns[col].GivenIndex + 1 is int barAfter && barAfter < _givenCount
                    && HeldOverTheArrivalCrotchets(slot, barAfter) is int heldFor && heldFor > 0 && placeHere + crotchets == 4 + heldFor)
                    lengthRank -= HeldOverTheArrivalPreference;
                // Ruling C175: the bar before the voice's rest is one note held to its end.
                if (keptCrotchets == 0 && BreaksTheLastBarBeforeARest(slot, col, crotchets))
                    lengthRank += LastNoteBeforeRestNotWholePrice;
                foreach (var (pitch, rank) in inner)
                {
                    double r = rank + lengthRank;
                    // The joint term: a length that puts the voice's next note on the bar's
                    // second or fourth crotchet is preferred where that note could pass,
                    // and pays where it could not.
                    if ((ProbeNotePassingAhead != 0 || ProbeNoteNoPassPrice != 0)
                        && marks.MarkCol >= 0 && CrotchetPlaceOf(marks.MarkCol) is 1 or 3)
                        r += PassingAhead(st, local, pitch, marks.MarkCol) ? -ProbeNotePassingAhead : ProbeNoteNoPassPrice;
                    own.Add((pitch | (crotchets << 8), r));
                }
                RevertNoteLength(slot, col, marks);
            }
            // Probe (2026-11-16; test program only): on the bar's start or middle, where a
            // note of a minim or longer survives, at this share of such places a crotchet
            // is not offered (Palestrina's notes there are crotchets 6.1% and 10.9% of the
            // time; ours ran higher whatever the weights, the crotchet being what was
            // left after the longer notes were backed out of).
            if (ProbeStrongCrotchetWithheldShare > 0 && CrotchetPlaceOf(col) is 0 or 2
                && ((uint)(slot * 67867967 + col * 982451653 + 11) % 1000) < ProbeStrongCrotchetWithheldShare * 1000)
            {
                bool longerSurvives = false;
                foreach (var c in own) if ((c.Pitch >> 8) >= 2) { longerSurvives = true; break; }
                if (longerSurvives) own.RemoveAll(c => (c.Pitch >> 8) == 1);
            }
            // Ruling C188 tenth amendment: for its first visits to this decision the search is
            // offered the holding length alone, where it has a pitch. Offered beside the other
            // lengths it was lost whenever the search came back to the decision for any later
            // cause (measured 2026-12-14: 29 of 118 planned held notes were placed and then
            // replaced so). After those visits every length is offered, the holding one first.
            if (HeldOverTheArrivalTriedAloneTimes > 0 && keptCrotchets == 0
                && _columns[col].GivenIndex + 1 is int heldBar && heldBar < _givenCount
                && HeldOverTheArrivalCrotchets(slot, heldBar) is int heldMore && heldMore > 0)
            {
                int holdLength = 4 + heldMore - placeHere;
                bool holdOffered = false;
                foreach (var c in own) if ((c.Pitch >> 8) == holdLength) { holdOffered = true; break; }
                if (holdOffered)
                {
                    _heldAloneVisits ??= new Dictionary<(int, int), int>();
                    int seen = _heldAloneVisits.TryGetValue((slot, col), out int visits) ? visits : 0;
                    if (seen < HeldOverTheArrivalTriedAloneTimes)
                    {
                        _heldAloneVisits[(slot, col)] = seen + 1;
                        own.RemoveAll(c => (c.Pitch >> 8) != holdLength);
                    }
                }
            }
            // Ruling C160 (an experiment on a switch): only the notes that leave the fewest
            // crotchets where a voice of the phase could have no note are offered.
            if (_completable is not null && keptCrotchets == 0) WithholdNotCompletable(st, local, col, own);
            if (afterHeldTap && own.Count == 0)
                HeldTapAt(slot, _columns[col].GivenIndex, "AFTER the note held a minim into the arrival's bar, no note was found: "
                    + string.Join(", ", heldTapDetail!.Skip(afterHeldFrom).Select(d => d.Reason).Distinct().OrderBy(r => r)));
            if (own.Count == 0 && detailByLength is not null)
                TallyWhatRefusedTheTablesNotes(st, local, col, refusalDetail!, detailByLength);
            own.Sort(RankThenPitch);
            obligationBlocked = own.Count == 0 && anyBlocked;
            offered = AdaptiveOffer(st, local, col, own.Count);
            return own;
        }

        /// <summary>Whether the voice's next note, at <paramref name="next"/>, falls on the
        /// bar's second or fourth crotchet and could there pass: a step of the mode from
        /// <paramref name="pitch"/> that is dissonant with a note another voice holds
        /// through that crotchet, with the step beyond it in the same direction not
        /// dissonant with any note held through the crotchet after.</summary>
        private bool PassingAhead(PhaseState st, int local, int pitch, int next)
        {
            if (next < 0 || CrotchetPlaceOf(next) is not (1 or 3)) return false;
            int beyond = ColumnAt(_columns[next].Start + (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);
            if (beyond < 0) return false;
            int slot = st.Voices[local];
            var window = _req.FreeSlots[slot].Window;
            var there = RentOthers();
            var after = RentOthers();
            try
            {
                SoundingOthers(st, local, next, there);
                SoundingOthers(st, local, beyond, after);
                static bool Clash(int a, int b) => (Math.Abs(a - b) % 12) is 1 or 2 or 6 or 10 or 11;
                foreach (int direction in stackalloc int[] { -1, 1 })
                {
                    int q = pitch + direction;
                    if (!_req.Mode.IsInMode(q)) q += direction;
                    int r = q + direction;
                    if (!_req.Mode.IsInMode(r)) r += direction;
                    if (!_req.Mode.IsInMode(q) || !_req.Mode.IsInMode(r)
                        || Math.Min(q, r) < window.Lowest || Math.Max(q, r) > window.Highest) continue;
                    bool againstHeld = false, struck = false;
                    foreach (var o in there)
                    {
                        if (!o.Judge || !Clash(q, o.Pitch)) continue;
                        if (o.AttacksHere) struck = true; else againstHeld = true;
                    }
                    if (!againstHeld || struck) continue;
                    bool lands = true;
                    foreach (var o in after)
                        if (o.Judge && !o.AttacksHere && Clash(r, o.Pitch)) { lands = false; break; }
                    if (lands) return true;
                }
                return false;
            }
            finally { ReturnOthers(after); ReturnOthers(there); }
        }

        /// <summary>C100: the voice's note tied INTO given note <paramref name="g"/>
        /// — the last attack before g's first column, standing in the given note
        /// before g, marked to run past it (its shape ties and the two given notes
        /// abut) — or −1. Read where no attack of the voice stands at g's first
        /// column: before g's figure is decided, or under a figure that starts
        /// after the bar line.</summary>
        private int TieHolderInto(int slot, int g)
        {
            if (g <= 0 || g >= _givenCount) return -1;
            int c0 = _firstColumnOfGiven[g];
            if (c0 <= 0 || c0 >= _columns.Length) return -1;
            var here = _startsHere[slot];
            for (int u = c0 - 1; u >= 0; u--)
                if (here[u])
                    return _columns[u].GivenIndex == g - 1 && _slotRunsPast[slot][u] ? u : -1;
            return -1;
        }

        /// <summary>C100: whether the tie a figure writes at given note
        /// <paramref name="g"/> must be held. The sung preparation always; the
        /// rest-entered suspension shape when its first half is silent — when it
        /// holds a tie from before, its own attack is that tie's resolution, and
        /// its tie onward stays free, or every suspension would run in a chain to
        /// the end of its phrase.</summary>
        private bool TieMustBeHeld(int slot, int g, GivenNoteRhythm shape)
            // C130 first stage (test program only): under the bar rhythms every tie
            // written is held; how long a chain of ties runs is the table's to say.
            => BarRhythmsAt(g) is not null ? VoiceRhythmGrid.ShapeTiesOver(shape)
               : shape == GivenNoteRhythm.TwoNotesTied
               // C156 ninth amendment: the cadence plan's preparation held over a whole
               // given note of an odd number of minims (one tied note) is held as the
               // sung preparation is.
               || (shape == GivenNoteRhythm.SingleNoteTied && _figureForced[slot] is { } forced && forced[g])
               || (shape == GivenNoteRhythm.SuspensionAttack && TieHolderInto(slot, g) < 0);

        /// <summary>Probe (ruling C130, first stage; test program only): the bar rhythms
        /// a voice may write on a given note that is one whole bar, with their weights —
        /// called with whether a note is held in from the bar before, and whether the bar
        /// ends its phrase or stands before the bar that does. Where set, it stands in
        /// place of the voice's shape chooser on every whole-bar given note. Per thread;
        /// null in production.</summary>
        [ThreadStatic] internal static Func<bool, bool, bool, IReadOnlyList<(GivenNoteRhythm Shape, int Weight)>>? ProbeBarRhythms;

        private Func<bool, bool, bool, IReadOnlyList<(GivenNoteRhythm Shape, int Weight)>>? BarRhythmsAt(int g)
            => ProbeBarRhythms is { } probe && g >= 0 && g < _givenCount
               && _givenLengthChronons[g] == (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE ? probe : null;

        /// <summary>Ruling C184: whether a minim of rest at the start of given note
        /// <paramref name="g"/> (a whole bar) would leave the voice fewer than five minims to
        /// sing between that rest and the one before it, the one after it, or the piece's
        /// end. The rests read are the planned ones and those the search has already
        /// written.</summary>
        private bool RestStandsNear(int slot, int g)
        {
            if (ProbeRestsNearRestsAllowed) return false;
            // After it: the voice would sing from the middle of this bar.
            for (int i = g + 1; i <= g + 2; i++)
            {
                if (i >= _givenCount) return true;
                if (_givenRemoved[slot][i]
                    || (_figureForced[slot][i] && (_figureOf[slot][i] == GivenNoteRhythm.RestThenNote
                        // C205: a statement's first note after a minim of rest, held over the bar line.
                        || _figureOf[slot][i] == GivenNoteRhythm.SuspensionAttack && TieHolderInto(slot, i) < 0))) return true;
            }
            // Before it: two whole bars are four minims; a rest that ends at the middle of
            // the third bar back leaves five.
            for (int i = g - 1; i >= Math.Max(0, g - 3); i--)
            {
                if (_givenRemoved[slot][i]) return i < g - 1;
                if (i >= g - 2 && _figureOf[slot][i] is GivenNoteRhythm.RestThenNote or GivenNoteRhythm.SuspensionAttack
                    && TieHolderInto(slot, i) < 0) return true;
            }
            return false;
        }

        /// <summary>Test switch (ruling C184), per thread; false in the app: the search may
        /// begin a bar with a rest wherever the bar's rhythms offer one.</summary>
        [ThreadStatic] internal static bool ProbeRestsNearRestsAllowed;

        /// <summary>C100: whether a figure's first attack at given note
        /// <paramref name="g"/> falls after the bar line — the figures that carry
        /// a tie from before (TryAssignFigure's extension).</summary>
        private bool StartsLate(int g, GivenNoteRhythm shape)
            => _figureTable[g][(int)shape] is { Length: > 0 } a && a[0].Col > _firstColumnOfGiven[g];

        /// <summary>C100: whether the given note after <paramref name="g"/> can
        /// hold a tie from g: it abuts, the voice sings there, and its figure —
        /// the prescribed one, or one the chooser offers with weight — starts
        /// after the bar line and can host that given note's pins.</summary>
        private bool CanHoldInto(int slot, int g)
        {
            int nx = g + 1;
            if (nx >= _givenCount || !_givenAbuts[g] || _givenRemoved[slot][nx]) return false;
            if (MustStrikeAt(slot, nx)) return false;   // C105: a planned strike takes the bar line
            // C105: a planned figure's first-choice shape there starts on the bar line.
            if (_figurePreferred.Count > 0 && _figurePreferred.TryGetValue((slot, nx), out var preferred)
                && !_figureAbandoned[preferred.Figure] && !StartsLate(nx, preferred.Shape))
                return false;
            if (_figureForced[slot][nx])
                return _figureOf[slot][nx] is GivenNoteRhythm forced && StartsLate(nx, forced);
            var chooser = _req.FreeSlots[slot].FloridShapeChooser!;
            bool throughNx = SingsThroughClose(slot, _phraseOfGiven[nx]);
            // Its own answer list: this runs while EnumerateFigures reads the other.
            var held = _holdWeightedScratch;
            if (BarRhythmsAt(nx) is { } barRhythms)
            {
                held.Clear();
                held.AddRange(barRhythms(true,
                    _givenIsPhraseLast[nx] && !throughNx, _givenIsPhrasePenult[nx] && !throughNx));
            }
            else
            chooser.WeightedShapesInto(held,
                nx, _givenCount, _givenIsPhraseLast[nx] && !throughNx, _givenIsPhrasePenult[nx] && !throughNx,
                Array.Empty<GivenNoteRhythm>(), _givenLengthChronons[nx]);
            foreach (var (shape, weight) in held)
                if (weight > 0 && StartsLate(nx, shape)
                    && PinsHostable(slot, nx, _figureTable[nx][(int)shape]!.Length))
                    return true;
            return false;
        }

        /// <summary>The voice's decided figures for the given notes before
        /// <paramref name="g"/>, in order — what the chooser rules read as
        /// "the previous shapes" — with each one's given-note length beside it
        /// (C85 Phase 2a: the run ladder needs the lengths to tell which
        /// decided shapes produced short notes).</summary>
        private (IReadOnlyList<GivenNoteRhythm> Shapes, IReadOnlyList<long?> Lengths)
            DecidedShapesBefore(int slot, int g)
        {
            // The engine's own two lists, refilled per call (2026-11-06): the
            // chooser reads them during the call only.
            var list = _decidedShapes; list.Clear();
            var lens = _decidedLengths; lens.Clear();
            for (int i = 0; i < g; i++)
                if (!_givenRemoved[slot][i] && _figureOf[slot][i] is GivenNoteRhythm s)
                { list.Add(s); lens.Add(_givenLengthChronons[i]); }
            return (list, lens);
        }

        private bool PinsHostable(int slot, int g, int attackCount)
        {
            // 2026-11-28 experiment: a figure with no attack (the hold) hosts no pin at all.
            if (attackCount == 0)
                return _pinsByGiven[slot][g] is not { Count: > 0 } && _imitPinsByGiven[slot][g] is not { Count: > 0 };
            if (_pinsByGiven[slot][g] is { } pins)
                foreach (var (ord, _) in pins)
                    if (ord >= attackCount) return false;
            if (_imitPinsByGiven[slot][g] is { } imitPins)
                foreach (var (ord, _) in imitPins)
                    if (ord >= attackCount) return false;
            return true;
        }

        /// <summary>C27 2a: try the figure candidates from
        /// <paramref name="tryIdx"/> on. Assigning a figure writes the given
        /// note's attack marks and resolves its stored pins; where the voice's
        /// previous note TIES OVER into this given note, the decided figure
        /// fixes the tie's true end, and the newly spanned columns are
        /// answered for here by the same checks a placed note runs — a
        /// candidate whose extension is refused is skipped.</summary>
        private bool TryAssignFigure(PhaseState st, int local, Decision decision, ref int tryIdx)
        {
            int slot = st.Voices[local];
            int g = decision.FigureGiven;

            for (; tryIdx < decision.Figures!.Count; tryIdx++)
            {
                var shape = decision.Figures[tryIdx].Shape;
                var attacks = _figureTable[g][(int)shape]!;
                // 2026-12-06: a figure that cannot host one of the given note's planned
                // tones is passed over here too. The enumeration tests the figures it
                // offers (EnumerateFigures), but a prescribed figure is not put to that
                // test, and one with fewer attacks than a planned tone's place ended the
                // whole piece below with an index error ("piece composition failed: Index
                // was outside the bounds of the array"; found on the tenor of the Credo of
                // Missa Illumina oculos meos, seed 12, in the build of 2026-12-05 as well).
                if (!PinsHostable(slot, g, attacks.Length)) { Count("figure-pin-unhostable"); continue; }

                // Write the marks first: the extension checks below must read
                // the tie's TRUE end and the holder's next attack.
                _figureOf[slot][g] = shape;
                // The record's own column array serves again when the shape has
                // as many attacks (2026-11-06); what it held was undone before
                // this decision was resumed or the record reused.
                var attackCols = decision.FigureAttackCols is { } priorCols && priorCols.Length == attacks.Length
                    ? priorCols : new int[attacks.Length];
                for (int a = 0; a < attacks.Length; a++)
                {
                    var at = attacks[a];
                    attackCols[a] = at.Col;
                    SetStart(slot, at.Col, true);
                    _slotIsStrong[slot][at.Col] = at.IsStrong;
                    _slotRunsPast[slot][at.Col] = at.RunsPast;
                    _slotSubdivIndex[slot][at.Col] = a;
                    _slotSubdivCount[slot][at.Col] = attacks.Length;
                }
                // ByLengthPitchTogether: the bar is open; its first note stands on the bar
                // line, read as the first of the bar's four crotchet places.
                if (decision.NoteModeFigure)
                {
                    _noteMode![slot][g] = true;
                    _slotSubdivCount[slot][attacks[0].Col] = 4;
                }

                // The tie extension: the voice's previous note runs past its
                // given note, and this figure's first attack stands after the
                // bar line — the hold now spans [decision col, first attack).
                List<Obligation>? created = null;
                bool accepted = true;
                // C100: the holder is the note sounding INTO the bar line. It was
                // read as PrevStartOf(Onset), which with no attack at Onset is the
                // note BEFORE the holder — so the held half was checked against the
                // wrong pitch, or, the earlier note not tying, never checked.
                // C124: an approved kept figure's extension was answered for
                // when it was written; it is not re-checked.
                bool keptFixedFigure = _keptFigureForced?[slot] is { } keptFlags && g < keptFlags.Length && keptFlags[g];
                if (attacks.Length == 0)
                {
                    // 2026-11-28 experiment, the hold: the note struck before sounds on over
                    // every column of this given note; it is judged there now, against the
                    // written voices that strike there and the chant notes struck under it,
                    // and given up at once where it does not fit.
                    int holder = HoldableInto(slot, g);
                    accepted = holder >= 0 && st.Assignment[local][holder] is not null;
                    if (accepted && !keptFixedFigure)
                    {
                        int heldTone = st.Assignment[local][holder]!.Value;
                        // Ruling C188 seventh amendment: not through a stretch of another tone.
                        accepted = !BreaksRequiredTone(slot, heldTone, _columns[decision.Onset].Start, _givenEnd[g]);
                        for (int u = decision.Onset; u < _columns.Length && _columns[u].GivenIndex == g && accepted; u++)
                            accepted = HoldAgainstGivenAccepts(heldTone, u)
                                && SpannedColumnAccepts(st, local, holder, u, heldTone, ref created);
                        if (accepted && HeldOnRefusal(st, local, holder, heldTone, _givenEnd[g]) is string heldOn) { Count(heldOn); accepted = false; }
                    }
                    if (accepted) Count("hold-taken"); else Count("hold-refused");
                }
                int holderCol = attacks.Length > 0 && attacks[0].Col > decision.Onset ? TieHolderInto(slot, g) : -1;
                // Ruling C188 seventh amendment: a rhythm that begins the bar with a rest (no
                // note is held into it) is not taken where a plan requires a tone of the
                // voice there: the tone is to sound.
                if (accepted && attacks.Length > 0 && attacks[0].Col > decision.Onset && holderCol < 0 && !keptFixedFigure
                    && BreaksRequiredTone(slot, int.MinValue, _columns[decision.Onset].Start, _columns[attacks[0].Col].Start))
                    accepted = false;
                if (holderCol >= 0 && !keptFixedFigure
                    && st.Assignment[local][holderCol] is int heldPitch)
                {
                    // Ruling C162 (2026-11-30): the chant-passing rule judges the given
                    // voice's notes struck under a held note. It was applied to a note inside
                    // its own bar only (ChantStrikeUnlicensed), so a note tied on into the
                    // next bars was held over whatever the chant struck there. It is applied
                    // here too, to every column the tie carries the note through.
                    // Ruling C188 seventh amendment: the tie may not carry the note into a
                    // stretch through which a plan requires another tone of the voice.
                    accepted = !BreaksRequiredTone(slot, heldPitch, _columns[decision.Onset].Start, _columns[attacks[0].Col].Start);
                    for (int u = decision.Onset; u < attacks[0].Col && accepted; u++)
                        accepted = !(_chantPassingRule && GivenStrikeUnlicensedUnderATie(st, holderCol, u, heldPitch))
                            && SpannedColumnAccepts(st, local, holderCol, u, heldPitch, ref created);
                    // Ruling C191: the note was judged at its own length; here it is held on.
                    if (accepted && HeldOnRefusal(st, local, holderCol, heldPitch, _columns[attacks[0].Col].Start) is string heldOn) { Count(heldOn); accepted = false; }
                }

                if (!accepted)
                {
                    // The pending obligations were never added to the standing
                    // set — dropping the list is the whole cleanup.
                    Count("figure-extension-refused");
                    UnwriteFigure(slot, g, attackCols);
                    continue;
                }

                // Resolve the given note's stored pins under this figure.
                var pinWrites = decision.PinWrites;   // the record's own list, emptied
                pinWrites?.Clear();
                if (_pinsByGiven[slot][g] is { } pins)
                    foreach (var (ord, pitch) in pins)
                    {
                        int at = ord < 0 ? attacks.Length - 1 : ord;
                        int c = attacks[at].Col;
                        _pinnedPitch[slot][c] = pitch;
                        (pinWrites ??= new List<(int, bool)>()).Add((c, false));
                    }
                if (_imitPinsByGiven[slot][g] is { } imitPins)
                    foreach (var (ord, pitch) in imitPins)
                    {
                        int at = ord < 0 ? attacks.Length - 1 : ord;
                        int c = attacks[at].Col;
                        if (_pinnedPitch[slot][c] is not null) continue; // the cadence pin owns it
                        _imitationPinnedPitch[slot][c] = pitch;
                        (pinWrites ??= new List<(int, bool)>()).Add((c, true));
                    }

                decision.ChoiceIdx = tryIdx;
                decision.FigureAttackCols = attackCols;
                decision.PinWrites = pinWrites;
                decision.CreatedObligations = created;
                decision.CostDelta = 0;
                decision.Incurred ??= new List<RuleViolation>();   // empty; the record keeps it
                if (created is not null)
                    foreach (var ob in created)
                        st.Obligations[(ob.FreeSlot, ob.AfterCol)] = ob;
                st.Trail.Add(decision);
                st.FigVisits[local][g]++;
                st.PendingFigureGiven[local] = -1;
                if (attacks.Length == 0)
                {
                    // 2026-11-28 experiment, the hold: nothing is struck here, so the
                    // voice's next work is the next given note's figure, or its next attack.
                    var (workCol, workFig) = NextWork(slot, decision.Onset);
                    st.Frontier[local] = workCol;
                    st.PendingFigureGiven[local] = workFig;
                }
                else
                st.Frontier[local] = _startsHere[slot][decision.Onset]
                    ? decision.Onset : NextStartOf(slot, decision.Onset);
                if (decision.Onset > st.HighWater) st.HighWater = decision.Onset;
                if (decision.Onset > _deepestOnsetEver) _deepestOnsetEver = decision.Onset;
                _recorder?.Record(new FigureDecidedTraceEvent(
                    slot, _req.FreeSlots[slot].Name, g, decision.Onset,
                    _columns[decision.Onset].Start, shape.ToString(),
                    decision.Figures.Select(f => f.Shape.ToString()).ToList(),
                    attackCols.Length > 0 ? attackCols[0] : decision.Onset,
                    attackCols.Length > 0 ? attackCols[^1] : decision.Onset));
                return true;
            }
            return false;
        }

        /// <summary>Clears one free given note's figure and its attack marks
        /// (prescribed marks and the static breath attacks are untouched —
        /// only the columns this figure wrote are cleared).</summary>
        private void UnwriteFigure(int slot, int g, int[] attackCols)
        {
            _figureOf[slot][g] = null;
            foreach (int c in attackCols)
            {
                SetStart(slot, c, false);
                _slotIsStrong[slot][c] = false;
                _slotRunsPast[slot][c] = false;
                _slotSubdivIndex[slot][c] = -1;
                _slotSubdivCount[slot][c] = -1;
            }
        }

        /// <summary>Opportunistic interleave (C9-8): among this column's
        /// unplaced voices, the most constrained advances next (fewest cheap
        /// survivors), ties broken by the pure hash.</summary>
        private int PickVoice(PhaseState st, int col)
        {
            // Ruling C160 (an experiment on a switch): where the two voices found together
            // are both due, the upper voice chooses first, and the lower voice takes what
            // lets the upper voice have its line.
            if (_completable is not null && st.Voices.Count == 2 && st.Frontier[0] == col && st.Frontier[1] == col)
                return _registerRank[st.Voices[0]] <= _registerRank[st.Voices[1]] ? 0 : 1;
            int best = -1; long bestKey = long.MaxValue;
            for (int i = 0; i < st.Voices.Count; i++)
            {
                if (st.Frontier[i] != col) continue;
                if (st.Voices.Count == 1) return i;
                // C105: a planned figure's held voice places first at its own
                // figure columns, so the voices beside it fit around the hold.
                if (_figureAt.Count > 0 && _figureAt.TryGetValue((st.Voices[i], col), out int pf)
                    && !_figureAbandoned[pf] && _figures[pf].Plan.HeldSlot == st.Voices[i])
                    return i;
                int survivors = CheapSurvivorCount(st, i, col);
                // Ruling C94 (probe): with designs drawn the register precedence
                // decides first, so a partner stands before its pair is priced.
                long key = ((_designHasPairs ? DesignDecisionKey(st, i, col) : survivors) << 32)
                    | (uint)(Jitter(st.Voices[i], col, 0) * int.MaxValue);
                if (key < bestKey) { bestKey = key; best = i; }
            }
            return best;
        }

        private int CheapSurvivorCount(PhaseState st, int local, int col)
        {
            var window = _req.FreeSlots[st.Voices[local]].Window;
            var others = RentOthers();
            SoundingOthers(st, local, col, others);
            int count = 0;
            for (int pitch = window.Lowest; pitch <= window.Highest; pitch++)
            {
                if (!ObligationAllows(st, st.Voices[local], col, pitch)) continue;
                if (PassesCategoricalGate(st, local, col, pitch, others)) count++;
            }
            ReturnOthers(others);
            return count;
        }

        private bool ObligationAllows(PhaseState st, int slot, int col, int pitch)
            => DissonanceRefusalRules.ObligationAllows(BindingObligation(st, slot, col)?.StruckPitch, pitch);

        // One sounding voice other than the candidate's: pitch context plus the
        // pair-role facts. RegisterRank orders ties; Judge marks C9-27 pair
        // participation (false = drone: sonority only). AttacksHere (C29.2):
        // whether this voice's sounding note BEGINS at the judged column —
        // false = a sustained tone, and the candidate striking against it forms
        // a judged pair whatever the registers.
        internal readonly record struct Other(
            int Pitch, int? Prev, int? Next, int RegisterRank, bool Judge, int FreeSlotOrFixed, bool IsFree,
            bool AttacksHere);

        // Partner lists are rented from this stack and returned when their
        // caller is done (2026-11-04): SoundingOthers runs at every candidate
        // and every placement, and its fresh list was the largest remaining
        // source of the search's garbage once the per-pitch copies went. The
        // list-returning form stays for the rare callers (annotation capture).
        private readonly Stack<List<Other>> _othersPool = new();

        private List<Other> RentOthers()
            => _othersPool.TryPop(out var list) ? list : new List<Other>(_req.FixedVoices.Count + _req.FreeSlots.Count);

        private void ReturnOthers(List<Other> list)
        {
            list.Clear();
            _othersPool.Push(list);
        }

        // The treatment grammar's charges for a placed note's device capture,
        // read for their rule and penalty alone (2026-11-04).
        private readonly List<TreatmentCharge> _chargeScratch = new(8);
        // The device capture's charge entries, read once per placed note for
        // the device byte alone (2026-11-06); the annotation path keeps its own.
        private readonly List<Models.NoteChargeEntry> _chargeEntriesScratch = new(8);

        // Scratch lists for the trailing-tone walks and the figure sequence
        // (2026-11-04), one per caller so none is shared across a nested call.
        private readonly List<(int Pitch, long Duration)> _figureTrail = new(6);
        private readonly List<(int Pitch, long Duration)> _figureSeq = new(7);
        private readonly List<(int Pitch, long Duration)> _chooserTrail = new(6);
        private readonly List<(int Pitch, long Duration)> _restatementTrail = new(11);

        // The lists a figure decision reads and writes while it is made
        // (2026-11-06): the decided shapes and their lengths handed to the
        // chooser, the chooser's weighted answer (one for the decision, one for
        // the tie-holding test that runs while the decision reads the first),
        // and the enumeration's ranked list before the one copy the memo or the
        // decision keeps. The chooser reads its arguments during the call only
        // (the interface asks for a pure function), so one list each serves.
        private readonly List<GivenNoteRhythm> _decidedShapes = new(64);
        private readonly List<long?> _decidedLengths = new(64);
        private readonly List<(GivenNoteRhythm Shape, int Weight)> _weightedScratch = new(8);
        private readonly List<(GivenNoteRhythm Shape, int Weight)> _holdWeightedScratch = new(8);
        private readonly List<(int Pitch, double Rank)> _rankedScratch = new(64);

        // The ranked list's order: by rank, then by pitch — the order a stable
        // sort by rank gives, since the list is filled in rising pitch order with
        // one entry per pitch (2026-11-06, in place of LINQ's OrderBy, which made
        // a key array, an index map and a comparison delegate per call).
        private static readonly Comparison<(int Pitch, double Rank)> RankThenPitch =
            static (a, b) =>
            {
                int c = a.Rank.CompareTo(b.Rank);
                return c != 0 ? c : a.Pitch.CompareTo(b.Pitch);
            };

        private static bool RisesByPitch(List<(int Pitch, double Rank)> list)
        {
            for (int i = 1; i < list.Count; i++)
                if (list[i].Pitch <= list[i - 1].Pitch) return false;
            return true;
        }

        // Decision records are pooled (2026-11-06): one is taken when a decision
        // is made and returned when the search drops it — popped from the trail
        // without being resumed, or failed before it was ever placed. A record
        // in a trail is never in the pool; a committed phase keeps its trail's
        // records. A figure decision's candidate list is the shared empty list
        // below, which nothing writes to.
        private readonly Stack<Decision> _decisionPool = new();
        private static readonly List<(int Pitch, double Rank)> NoCandidates = new();

        private Decision RentDecision()
            => _decisionPool.Count > 0 ? _decisionPool.Pop() : new Decision();

        private void ReturnDecision(Decision d)
        {
            d.Candidates = null!;
            d.CandidateLimit = 0;
            d.OwnCandidates?.Clear();
            d.ChoiceIdx = 0;
            d.CreatedObligations?.Clear();
            d.CostDelta = 0;
            d.Phrase = 0;
            // A figure decision's report list is empty and stays with the record
            // for its next figure decision; a pitch decision's is null until the
            // commit, and a committed record never comes here.
            if (d.Incurred is { Count: > 0 }) d.Incurred = null;
            d.FigureGiven = -1;
            d.Figures?.Clear();
            d.PinWrites?.Clear();
            d.NoteModeFigure = false;
            d.NoteCrotchets = 0;
            _decisionPool.Push(d);
        }

        private List<Other> SoundingOthers(PhaseState st, int local, int col)
        {
            var others = new List<Other>(_req.FixedVoices.Count + _req.FreeSlots.Count);
            SoundingOthers(st, local, col, others);
            return others;
        }

        /// <summary>The same, into <paramref name="others"/>, cleared first.</summary>
        private void SoundingOthers(PhaseState st, int local, int col, List<Other> others)
        {
            others.Clear();
            for (int f = 0; f < _req.FixedVoices.Count; f++)
            {
                // A silent scaffold (C17/C21) is heard by nothing: no pair
                // judging, no sonority participation.
                if (!_req.FixedVoices[f].Sounding) continue;
                if (_fixedPitch[f][col] is not int p) continue;
                others.Add(new Other(p, _fixedPrevPitch[f][col], _fixedNextPitch[f][col],
                    FixedRank(f), _req.FixedVoices[f].JudgePairwise, f, IsFree: false,
                    AttacksHere: _fixedAttacksHere[f][col]));
            }
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                if (v == st.Voices[local]) continue;
                int li = st.Voices.IndexOf(v);
                // The note SOUNDING at this column — with per-voice grids the
                // other voice may have begun it at an earlier column and be
                // holding it here. Its neighbours are its own previous and next
                // notes, not the neighbouring columns'.
                int at = SoundingStartOf(v, col);
                if (at < 0) continue;
                // …and that note must still SOUND here (2026-08-07, the
                // measure-49 diagnosis, ISS-136): with per-voice grids a voice
                // RESTS — the syncope shape's opening half, an imitation
                // entry's removed given notes — and its last-started note ends
                // with its own span, not at the next column. Without this
                // check a lapsed tone was judged and measured as if it still
                // sounded. At 1:1 every note reaches the next column, so every
                // 1:1 run is byte-identical.
                if (_columns[at].Start + SlotLength(v, at) <= _columns[col].Start) continue;
                int? p = li >= 0 ? st.Assignment[li][at] : _committed[v]?[at];
                if (p is not int pitch) continue;
                int before = PrevStartOf(v, col);
                int after = NextStartOf(v, col);
                int? prev = before >= 0
                    ? (li >= 0 ? st.Assignment[li][before] : _committed[v]?[before]) : null;
                int? next = after < _columns.Length
                    ? (li >= 0 ? st.Assignment[li][after] : _committed[v]?[after]) : null;
                others.Add(new Other(pitch, prev, next, _registerRank[v], Judge: true, v, IsFree: true,
                    AttacksHere: at == col));
            }

            int FixedRank(int f)
            {
                // Fixed voices were rank-ordered in BuildPhases with the same
                // centers; recompute cheaply: rank by average pitch among all.
                var events = _req.FixedVoices[f].Events;
                // Speed (2026-11-16): the fixed voice's average pitch does not change during a search; kept once.
                if ((_fixedRankMemo ??= new int?[_req.FixedVoices.Count])[f] is int known) return known;
                double c = events.Count == 0 ? double.MinValue : events.Average(e => e.Pitch);
                int rank = 0;
                for (int v = 0; v < _req.FreeSlots.Count; v++)
                {
                    var w = _req.FreeSlots[v].Window;
                    if ((w.Lowest + w.Highest) / 2.0 > c) rank++;
                }
                _fixedRankMemo[f] = rank;
                return rank;
            }
        }

        /// <summary>MEASUREMENT SWITCH, normally false: turns the C127 refusal off so a
        /// probe can count what it changes.</summary>
        internal static bool ProbeHeardResolutionOff;

        /// <summary>
        /// Ruling C127 (2026-11-11, his "Heard resolution … Yes, very good"): a dissonant tone
        /// is refused its way out when, as it leaves by step, another voice ARRIVES in the same
        /// register on the note a step the other way — the ear takes the dissonance to that
        /// note, whatever the staves say (his case: seed 123456, bar 14, the tenor's B3 against
        /// the bass's C3 stepping down to A3 while the alto leaps an octave down onto C4: heard
        /// B up to C, in parallel sixths with the soprano). Judged from either side, whichever
        /// of the two voices is written second:
        /// the candidate ARRIVES (from more than a third away, or as its first note) a step
        /// above or below a tone another voice is leaving the other way; or the candidate
        /// LEAVES its own dissonant tone by step while another voice arrives so. A tone is
        /// dissonant here when it stood a second, a seventh, a ninth or a tritone (any octave)
        /// from a tone sounding with it at its end. Stepwise arrivals are never refused:
        /// two voices moving in parallel thirds or sixths meet this shape at every step.
        /// </summary>
        internal static bool HeardResolutionCovered(int pitch, int? ownPrev, List<Other> others)
        {
            static bool Step(int from, int to) => Math.Abs(to - from) is 1 or 2;
            static bool FromAfar(int? prev, int to) => prev is not int p || Math.Abs(to - p) > 4;
            static bool Clash(int a, int b) => (Math.Abs(a - b) % 12) is 1 or 2 or 6 or 10 or 11;

            // What sounded with a leaving tone at its end: each other voice's previous tone
            // where that voice attacks here, the tone it is holding where it does not.
            bool WasDissonant(int tone, int exceptIndex, bool withOwn)
            {
                if (withOwn && ownPrev is int own && Clash(tone, own)) return true;
                for (int i = 0; i < others.Count; i++)
                {
                    if (i == exceptIndex) continue;
                    var q = others[i];
                    int? then = q.AttacksHere ? q.Prev : q.Pitch;
                    if (then is int t && Clash(tone, t)) return true;
                }
                return false;
            }

            // The candidate arrives; another voice leaves.
            if (FromAfar(ownPrev, pitch))
                for (int i = 0; i < others.Count; i++)
                {
                    var o = others[i];
                    if (!o.AttacksHere || o.Prev is not int left || !Step(left, o.Pitch)) continue;
                    if (!Step(left, pitch) || Math.Sign(pitch - left) == Math.Sign(o.Pitch - left)) continue;
                    if (WasDissonant(left, i, withOwn: true)) return true;
                }

            // The candidate leaves its own tone by step; another voice arrives.
            if (ownPrev is int mine && Step(mine, pitch))
                for (int i = 0; i < others.Count; i++)
                {
                    var o = others[i];
                    if (!o.AttacksHere || !FromAfar(o.Prev, o.Pitch)) continue;
                    if (!Step(mine, o.Pitch) || Math.Sign(o.Pitch - mine) == Math.Sign(pitch - mine)) continue;
                    if (WasDissonant(mine, -1, withOwn: false)) return true;
                }
            return false;
        }

        /// <summary>MEASUREMENT SWITCH, normally false: turns the C128 refusal off so a
        /// probe can count what it changes.</summary>
        internal static bool ProbeResolutionToneOff;

        /// <summary>
        /// Ruling C128 (2026-11-12, his report of the cluster C4 D4 E4 at bar 8 of the Span
        /// Test run: "There's a tone cluster there … This can't be right"): the note a
        /// suspension resolves to may not sound in another voice while the suspension is
        /// held, except in the lowest voice an octave or more below it (the 9-8). Measured:
        /// Palestrina sounds it against 9.4% of his suspensions (4.2% the 9-8 in the lowest
        /// voice, 2.6% at the very pitch, 1.7% an octave below in a voice not the lowest,
        /// 0.8% above); the generator did against 26.4% (8.2, 5.0, 8.8, 4.4).
        /// This is the STRIKING side, judged at a semibreve onset: the candidate attacks
        /// while another voice holds a tone a step above the candidate's pitch class, and
        /// that held tone is not written to go anywhere but down by step.
        /// </summary>
        internal static bool ResolutionToneSounds(int pitch, List<Other> others)
        {
            int lowest = pitch;
            for (int i = 0; i < others.Count; i++) if (others[i].Pitch < lowest) lowest = others[i].Pitch;
            for (int i = 0; i < others.Count; i++)
            {
                var o = others[i];
                if (o.AttacksHere) continue;
                int below = ((o.Pitch - pitch) % 12 + 12) % 12;
                if (below is not (1 or 2)) continue;
                if (o.Next is int next && o.Pitch - next is not (1 or 2)) continue;   // written to go elsewhere: no suspension
                if (pitch == lowest && o.Pitch - pitch >= 12) continue;                // the 9-8 over the lowest voice
                return true;
            }
            return false;
        }

        /// <summary>C128, the HELD side, judged at the preparation: the candidate will be
        /// held over the next semibreve line as a suspension (C102's held side) resolving to
        /// <paramref name="resolutionPitch"/>, and a voice already written sounds that note
        /// at the line, in any octave, other than as the lowest voice an octave or more
        /// below.</summary>
        private bool ResolutionToneWrittenAtTheLine(PhaseState st, int local, int col, int resolutionPitch)
        {
            int slot = st.Voices[local];
            int g = _columns[col].GivenIndex;
            if (resolutionPitch < 0 || g + 1 >= _givenCount) return false;
            int line = _firstColumnOfGiven[g + 1];
            if (line >= _columns.Length) return false;
            int lowest = resolutionPitch;
            bool found = false, foundAllowed = false;
            void See(int p)
            {
                if (p < lowest) lowest = p;
            }
            for (int f = 0; f < _req.FixedVoices.Count; f++)
                if (_req.FixedVoices[f].Sounding && _fixedPitch[f][line] is int p) See(p);
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                if (v != slot && _committed[v] is not null && SoundingPitchAt(st, v, line) is int p) See(p);
            void Judge(int p)
            {
                if (((resolutionPitch - p) % 12 + 12) % 12 != 0) return;
                if (p == lowest && resolutionPitch - p >= 12) foundAllowed = true; else found = true;
            }
            for (int f = 0; f < _req.FixedVoices.Count; f++)
                if (_req.FixedVoices[f].Sounding && _fixedPitch[f][line] is int p) Judge(p);
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                if (v != slot && _committed[v] is not null && SoundingPitchAt(st, v, line) is int p) Judge(p);
            _ = foundAllowed;
            return found;
        }

        /// <summary>MEASUREMENT SWITCH, normally false: turns the C129 refusal off so a
        /// probe can count what it changes.</summary>
        internal static bool ProbeMajorMinorClashOff;

        /// <summary>Whether, among the pitch classes of <paramref name="mask"/> (bit n = pitch
        /// class n), some tone carries both its minor and its major third.</summary>
        internal static bool CarriesBothThirds(int mask)
        {
            for (int r = 0; r < 12; r++)
                if ((mask & (1 << r)) != 0 && (mask & (1 << ((r + 3) % 12))) != 0 && (mask & (1 << ((r + 4) % 12))) != 0)
                    return true;
            return false;
        }

        /// <summary>
        /// Ruling C129 (2026-11-12, his report of bar 7 of a Span Test run, C sharp, E and F
        /// sounding together for a minim on the downbeat: "another level of tension: the clash
        /// between simultaneous major and minor sonorities"): a note that would make some
        /// sounding tone carry BOTH its minor and its major third is refused where that clash
        /// begins on a minim beat or would last longer than a crotchet. Measured: Palestrina
        /// has 78 such moments in 120,168 semibreves, 94% a crotchet or less, 82% begun on a
        /// weak crotchet or between crotchets — the raised leading note as a short lower
        /// neighbour (D, C sharp, D) under a held F while another voice passes through E. That
        /// brief weak crossing stays, judged by the dissonance grammar as before.
        /// Judged over the whole of the candidate's note against every voice already written
        /// and sounding with it; only a clash the candidate itself completes is refused.
        /// </summary>
        private bool MajorMinorClashRefused(PhaseState st, int local, int col, int pitch)
        {
            int slot = st.Voices[local];
            long half = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2;
            long crotchet = half / 2;
            long endStart = _columns[col].Start + SlotLength(slot, col);
            int own = 1 << (((pitch % 12) + 12) % 12);
            long stretchStart = -1;
            for (int sc = col; sc < _columns.Length && _columns[sc].Start < endStart; sc++)
            {
                int mask = 0;
                for (int f = 0; f < _req.FixedVoices.Count; f++)
                    if (_req.FixedVoices[f].Sounding && _fixedPitch[f][sc] is int fixedPitch)
                        mask |= 1 << (((fixedPitch % 12) + 12) % 12);
                for (int v = 0; v < _req.FreeSlots.Count; v++)
                    if (v != slot && SoundingPitchAt(st, v, sc) is int freePitch)
                        mask |= 1 << (((freePitch % 12) + 12) % 12);
                if (CarriesBothThirds(mask | own) && !CarriesBothThirds(mask))
                {
                    if (stretchStart < 0)
                    {
                        stretchStart = _columns[sc].Start;
                        if (stretchStart % half == 0) return true;
                    }
                    long until = sc + 1 < _columns.Length ? Math.Min(_columns[sc + 1].Start, endStart) : endStart;
                    if (until - stretchStart > crotchet) return true;
                }
                else stretchStart = -1;
            }
            return false;
        }

        /// <summary>Ruling C203: whether a note leads onto the soggetto's note that follows it
        /// in the same voice: the line's own rules allow the step or leap, the note sounds no
        /// second, seventh, tritone or fourth with a note standing now (it would owe a
        /// resolution, and the next note is chosen already), and the move makes no fifths,
        /// octaves or unisons in a row with another voice's.</summary>
        private bool LeadsOntoTheSoggetto(PhaseState st, int slot, int col, int nextCol, int pitch, int soggetto, in LineNoteFacts onward, List<Other> others)
        {
            if (LineRefusalRules.RefusesMelodicInterval(onward, soggetto)
                || LineRefusalRules.RefusesSharpenedToneLeap(onward, soggetto)
                || LineRefusalRules.RefusesTwoLeapsOneWay(onward, soggetto)
                || LineRefusalRules.RefusesHighNoteLaw(onward, soggetto)
                || LineRefusalRules.RefusesChromaticStep(onward, soggetto)) return false;
            foreach (var o in others)
            {
                if (!o.Judge) continue;
                int apart = Math.Abs(pitch - o.Pitch) % 12;
                if (apart is 1 or 2 or 5 or 6 or 10 or 11) return false;
                if (apart is 0 or 7 && soggetto != pitch && o.IsFree && o.Next is int theirNext && theirNext != o.Pitch
                    && NextStartOf(o.FreeSlotOrFixed, col) == nextCol
                    && Math.Sign(soggetto - pitch) == Math.Sign(theirNext - o.Pitch)
                    && Math.Abs(soggetto - theirNext) % 12 == apart) return false;
            }
            // What stands against the note when it ends, where another voice moved under it.
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                if (v != slot && SoundingStartOf(v, nextCol - 1) is int at && at > col && StandingPitch(st, v, at) is int standing
                    && Math.Abs(pitch - standing) % 12 is 1 or 2 or 5 or 6 or 10 or 11) return false;
            return true;
        }

        /// <summary>For the test tap <see cref="ProbeEntryLost"/>: the pair rules that refuse a pitch, each with the voice (its rank from the top) it is judged against.</summary>
        private string PairRulesRefusing(PhaseState st, int local, int col, int pitch, List<Other> others)
        {
            int low = pitch;
            foreach (var o in others) if (o.Judge) low = Math.Min(low, o.Pitch);
            var found = new List<string>();
            foreach (var o in others)
            {
                if (!o.Judge) continue;
                var ctx = PairContextJudged(st, local, col, pitch, o);
                bool full = o.Pitch == low || pitch == low || !o.AttacksHere;
                foreach (var c in _lowestParser.AnalyzeCharges(in ctx, full ? TreatmentAnalysisScope.Full : TreatmentAnalysisScope.ExitTreatment))
                    if (c.BasePenalty >= DissonanceRefusalRules.ViolationClassThreshold || _req.Weights.Refused?.Contains(c.RuleId) == true)
                        found.Add($"{c.RuleId}~{o.RegisterRank}~{ctx.PrevFreePitch}/{ctx.PrevCfPitch}~{c.Detail}~{(PrevStartOf(st.Voices[local], col) is not (>= 0 and int own) ? 'x' : _imitationPinnedPitch[st.Voices[local]][own] is not null ? 'i' : _pinnedPitch[st.Voices[local]][own] is not null ? 'c' : 'f')}");
            }
            return string.Join(" ; ", found);
        }

        private bool PassesCategoricalGate(PhaseState st, int local, int col, int pitch, List<Other> others)
            => PassesCategoricalGate(st, local, col, pitch, others, out _);

        /// <summary>The pair gate, naming the first partner that refused
        /// (<paramref name="refuser"/>; default when it passes) for the hot-spot
        /// account (S0). The judgment itself is unchanged.</summary>
        private bool PassesCategoricalGate(PhaseState st, int local, int col, int pitch, List<Other> others,
            out Other refuser)
        {
            refuser = default;
            // The judged partners are read straight off the list, in its order
            // (2026-11-04): this runs once per candidate pitch, and the filtered
            // copy it used to make was the search's largest source of garbage.
            int lowest = pitch;
            bool anyJudged = false;
            foreach (var o in others)
            {
                if (!o.Judge) continue;
                anyJudged = true;
                lowest = Math.Min(lowest, o.Pitch);
            }
            if (!anyJudged) return true;

            foreach (var u in others)
            {
                if (!u.Judge) continue;
                // C29.2 (2026-08-07): three pair scopes. A pair containing the
                // lowest tone keeps the full judgment (C9-16). The candidate
                // striking against a SUSTAINED tone is fully judged whatever
                // the registers — entry at this onset, exit at its next. An
                // upper CO-ATTACK pair's strike stays the sonority judge's
                // domain (C9-12), but the exit owed by its previous dissonance
                // is judged (ExitTreatment: part A alone; a consonant previous
                // pair charges nothing). At 1:1 every tone attacks at every
                // column, so no sustained pair exists and part A is skipped
                // for first species — every 1:1 output is byte-identical.
                bool vsLowest = u.Pitch == lowest || pitch == lowest;
                var ctx = PairContextJudged(st, local, col, pitch, u);
                bool strikeLeftToTheCeiling = u.AttacksHere;
                // Ruling C188 tenth amendment: a fourth between a note held over a cadence's
                // arrival and a note struck there, both above the lowest note, is the chord
                // test's business; the exit the striking voice owes is judged as ever.
                if (!vsLowest && !u.AttacksHere && u.IsFree
                    && FourthAboveTheLowestAtAHeldArrival(u.FreeSlotOrFixed, col, u.Pitch, pitch, lowest))
                    strikeLeftToTheCeiling = true;
                if (_diminishedAdmitted)
                {
                    // Ruling C156 fifth amendment: a tritone between two notes that both
                    // stand above the lowest note is not a dissonance. Its strike is the
                    // ceiling's business even against a sustained note, and it owes no
                    // exit here: his rule (TritoneLeftBadly) is its exit.
                    if (!vsLowest && Math.Abs(pitch - u.Pitch) % 12 == 6) strikeLeftToTheCeiling = true;
                    if (ctx.PrevCfPitch is int partnerBefore && ctx.PrevFreePitch is int ownBefore
                        && Math.Abs(ownBefore - partnerBefore) % 12 == 6
                        && BothStoodAboveTheLowest(st, local, col, ownBefore, partnerBefore))
                        ctx = ctx with { PrevCfPitch = null };
                }
                if (DissonanceRefusalRules.PairRefuses(_lowestParser, in ctx, vsLowest, strikeLeftToTheCeiling, _req.Weights.Refused))
                {
                    refuser = u;
                    return false;
                }
            }
            return true;
        }

        /// <summary>Ruling C188 tenth amendment: whether the pair of a note HELD over a
        /// cadence's arrival (the voice <paramref name="holderSlot"/>, by a formula's plan)
        /// and a note struck at that arrival is a perfect fourth both of whose notes stand
        /// above the lowest note sounding there. Such a fourth is no dissonance: the lowest
        /// voice's goal below makes the chord (the goal, its fifth held, the goal above).
        /// The pair test leaves it to the chord's own test, as it leaves a tritone between
        /// two upper notes (ruling C156 fifth amendment). Only in a phrase a formula governs
        /// (the Style Library's "Cadence formula share" above 0).</summary>
        private bool FourthAboveTheLowestAtAHeldArrival(int holderSlot, int col, int heldPitch, int strikePitch, int lowest)
        {
            if (!HeldOverTheArrivalAllowed || ProbeHeldFourthAboveOff || _formulaPhrase is null) return false;
            if (Math.Abs(heldPitch - strikePitch) % 12 != 5 || heldPitch == lowest || strikePitch == lowest) return false;
            int g = _columns[col].GivenIndex;
            return g >= 0 && _firstColumnOfGiven[g] == col && HeldOverTheArrivalCrotchets(holderSlot, g) > 0;
        }
        /// <summary>Test switch (not per thread): that fourth is judged as before ruling C188
        /// tenth amendment.</summary>
        internal static bool ProbeHeldFourthAboveOff;

        /// <summary>Ruling C188 tenth amendment: whether the note this voice holds at
        /// <paramref name="col"/> is one a cadence formula holds a minim into the phrase's
        /// last bar, <paramref name="col"/> that bar's start. Its fall is struck inside the
        /// bar, so the dissonance a voice strikes against it there can resolve.</summary>
        private bool HeldNoteFallsInsideTheLastBar(int slot, int col)
            => HeldOverTheArrivalAllowed && _formulaPhrase is not null
                && _columns[col].GivenIndex is >= 0 and int lastBar && _firstColumnOfGiven[lastBar] == col
                && HeldOverTheArrivalCrotchets(slot, lastBar) == 2;

        /// <summary>C101: whether a column is a semibreve onset — the strong
        /// place where a held tone made dissonant is a suspension.</summary>
        private bool OnSemibreveOnset(int col)
            => _columns[col].Start % (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE == 0;

        /// <summary>C101: the pitch a voice sounds at a column — its note begun
        /// there or before and still sounding — or null.</summary>
        private int? SoundingPitchAt(PhaseState st, int slot, int col)
        {
            int s = SoundingStartOf(slot, col);
            if (s < 0 || _columns[s].Start + SlotLength(slot, s) <= _columns[col].Start) return null;
            return StandingPitch(st, slot, s);
        }

        /// <summary>C101: the column where the fixed voice's note sounding at
        /// <paramref name="col"/> began, or −1.</summary>
        private int FixedNoteStart(int f, int col)
        {
            for (int c = col; c >= 0; c--)
            {
                if (_fixedPitch[f][c] is null) return -1;
                if (_fixedAttacksHere[f][c]) return c;
            }
            return -1;
        }

        /// <summary>C101: whether a strike at <paramref name="col"/> against a
        /// tone held from <paramref name="heldStartCol"/> is that tone's
        /// suspension (<see cref="DissonanceRefusalRules.HeldToneSuspensionLicensed"/>):
        /// on a semibreve onset, the held tone consonant against the striking
        /// voice when it was struck (or the striker silent then), in the
        /// vocabulary, and resolving down by step — the written next note, or,
        /// <paramref name="resolutionWritten"/> false, a step the caller binds
        /// the held voice to.</summary>
        private bool HeldSuspensionAt(PhaseState st, int col, int heldPitch, int heldStartCol,
            int? resolutionPitch, bool resolutionWritten, int strikerSlot, int strikePitch)
        {
            if (heldStartCol < 0 || heldStartCol >= col) return false;
            return HeldSuspensionAt(col, heldPitch, heldStartCol, resolutionPitch, resolutionWritten,
                SoundingPitchAt(st, strikerSlot, heldStartCol), strikePitch);
        }

        /// <summary>C101/C102: the same test with the striking voice's tone at
        /// the held note's attack given (null = silent then) — the form a FIXED
        /// striker takes.</summary>
        private bool HeldSuspensionAt(int col, int heldPitch, int heldStartCol,
            int? resolutionPitch, bool resolutionWritten, int? strikerPitchAtHeldStart, int strikePitch)
        {
            if (heldStartCol < 0 || heldStartCol >= col || !OnSemibreveOnset(col)) return false;
            if (_lowestParser.ClassifyVertical(Math.Abs(heldPitch - strikePitch)) != ConsonanceClass.Dissonance)
                return false;
            bool prepared = strikerPitchAtHeldStart is not int prep
                || _lowestParser.ClassifyVertical(Math.Abs(heldPitch - prep)) != ConsonanceClass.Dissonance;
            return DissonanceRefusalRules.HeldToneSuspensionLicensed(_lowestParser, heldPitch, strikePitch,
                prepared, resolutionPitch, resolutionWritten);
        }

        /// <summary>C101: <see cref="PairContext"/> with the fact the treatment
        /// grammar cannot see for itself — whether the candidate's strike is the
        /// partner's held-tone suspension — so the gate, the ranking and the
        /// recorded device all judge the pair the same way.</summary>
        private CandidateContext PairContextJudged(PhaseState st, int local, int col, int pitch, Other u)
        {
            var ctx = PairContext(st, local, col, pitch, u);
            if (!HeldSuspensionOf(st, local, col, pitch, u)) return ctx;
            // Ruling C188 tenth amendment: against a note a formula holds a minim into the
            // phrase's last bar the strike is not at a phrase's end, for the held note falls
            // inside the bar.
            return u.IsFree && HeldNoteFallsInsideTheLastBar(u.FreeSlotOrFixed, col)
                ? ctx with { PartnerHeldSuspension = true, IsLast = false }
                : ctx with { PartnerHeldSuspension = true };
        }

        /// <summary>C101: the placing voice's candidate against a SUSTAINED
        /// partner — whether the strike is the partner's held-tone suspension.
        /// The partner's resolution is written for a fixed or committed voice,
        /// and for a voice of this phase whose next note stands already.</summary>
        private bool HeldSuspensionOf(PhaseState st, int local, int col, int pitch, Other u)
        {
            if (u.AttacksHere || !u.Judge || !OnSemibreveOnset(col)
                || _lowestParser.ClassifyVertical(Math.Abs(u.Pitch - pitch)) != ConsonanceClass.Dissonance)
                return false;
            int heldStart = u.IsFree ? SoundingStartOf(u.FreeSlotOrFixed, col) : FixedNoteStart(u.FreeSlotOrFixed, col);
            bool written = !(u.IsFree && st.Voices.IndexOf(u.FreeSlotOrFixed) >= 0 && u.Next is null);
            return HeldSuspensionAt(st, col, u.Pitch, heldStart, u.Next, written, st.Voices[local], pitch);
        }

        /// <summary>C103: the pitch of the voice's previous note where it was
        /// HELD OVER a semibreve line into the attack at <paramref name="col"/>
        /// — struck off a semibreve onset, sounding across one, and abutting
        /// this attack (the corpus probe's own reading) — else null.</summary>
        private int? HeldOverInto(PhaseState st, int local, int col)
        {
            int slot = st.Voices[local];
            int prev = PrevStartOf(slot, col);
            if (prev < 0 || !ContiguousWithPrev(slot, col)) return null;
            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            long s = _columns[prev].Start, e = _columns[col].Start;
            if (s % whole == 0 || s / whole == (e - 1) / whole) return null;
            return st.Assignment[local][prev];
        }

        /// <summary>C102: whether a candidate whose note must be held over the
        /// next semibreve line (its figure's tie must be held, C100) will there
        /// be the suspension of a strike already written — a fixed voice, or a
        /// committed one, attacking at that line: prepared against that voice's
        /// tone sounding now, in the vocabulary, a step below it consonant
        /// against the strike. The held side of the C102 preference.</summary>
        /// <param name="strikerMoves">C113: whether the written striker found
        /// attacks at the held voice's coming resolution column — the midpoint
        /// of the next given note, where the suspension shape resolves.</param>
        /// <param name="strikerAtResolution">C113: the written striker's note
        /// at that column where it attacks there, else null.</param>
        /// <param name="strikeNote">C113: the written striker's note at the line.</param>
        private bool WillSuspendOverTheLine(PhaseState st, int local, int col, int pitch,
            out bool strikerMoves, out int? strikerAtResolution, out int strikeNote)
        {
            strikerMoves = false;
            strikerAtResolution = null;
            strikeNote = 0;
            int slot = st.Voices[local];
            if (!_dyn[slot] || !_slotRunsPast[slot][col]) return false;
            int g = _columns[col].GivenIndex;
            if (g + 1 >= _givenCount) return false;
            // Probe (2026-11-22, melody as source; test program only): in note-by-note
            // writing a note carried over the bar line to the next bar's middle is read
            // here as a tie that must be held. (Without it no bar written note by note
            // was ever seen from the held side, so the C102 preference and the
            // held-side suspender test never acted there.)
            // Not the bottom voice: Palestrina's lowest voice is the suspended one in 4% of
            // his suspensions, and with it read here too the pieces wrote 60% more than he.
            bool noteModeHold = ProbeNoteModeHeldSideSuspends && InNoteMode(slot, g)
                && _registerRank[slot] != MaxRegisterRank()
                && _columns[col].Start + SlotLength(slot, col)
                    == _columns[_firstColumnOfGiven[g + 1]].Start + (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2;
            if (!noteModeHold && (_figureOf[slot][g] is not GivenNoteRhythm shape
                || !TieMustBeHeld(slot, g, shape))) return false;
            int line = _firstColumnOfGiven[g + 1];
            if (line >= _columns.Length || !OnSemibreveOnset(line)) return false;
            int resolution = _figureTable[g + 1][(int)GivenNoteRhythm.SuspensionAttack] is { Length: 1 } held
                ? held[0].Col : -1;
            for (int f = 0; f < _req.FixedVoices.Count; f++)
            {
                if (!_req.FixedVoices[f].Sounding || !_req.FixedVoices[f].JudgePairwise
                    || !_fixedAttacksHere[f][line] || _fixedPitch[f][line] is not int strike) continue;
                bool prepared = _fixedPitch[f][col] is not int now
                    || _lowestParser.ClassifyVertical(Math.Abs(pitch - now)) != ConsonanceClass.Dissonance;
                if (DissonanceRefusalRules.HeldToneSuspensionLicensed(_lowestParser, pitch, strike,
                        prepared, null, resolutionWritten: false))
                {
                    strikerMoves = resolution >= 0 && _fixedAttacksHere[f][resolution];
                    strikerAtResolution = strikerMoves ? _fixedPitch[f][resolution] : null;
                    strikeNote = strike;
                    return true;
                }
            }
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                if (v == slot || _committed[v] is not { } written || !_startsHere[v][line]
                    || written[line] is not int strike) continue;
                bool prepared = SoundingPitchAt(st, v, col) is not int now
                    || _lowestParser.ClassifyVertical(Math.Abs(pitch - now)) != ConsonanceClass.Dissonance;
                if (DissonanceRefusalRules.HeldToneSuspensionLicensed(_lowestParser, pitch, strike,
                        prepared, null, resolutionWritten: false))
                {
                    strikerMoves = resolution >= 0 && _startsHere[v][resolution];
                    strikerAtResolution = strikerMoves ? written[resolution] : null;
                    strikeNote = strike;
                    return true;
                }
            }
            return false;
        }

        /// <summary>C113: whether a candidate note at <paramref name="col"/>,
        /// sounding to its voice's next attack inside its given note, would be
        /// struck dissonant (the corpus analyzer's reading) by a WRITTEN
        /// voice's attack while it sounds — the suspension struck off the
        /// line, whose resolution is the candidate's end. The written
        /// striker's attack at that end (<paramref name="strikerMoves"/>), its
        /// note there and its strike note come back for the prices. The
        /// tied-over form is <see cref="WillSuspendOverTheLine"/>'s.</summary>
        /// <param name="exitLicence">C114: where the striker attacks at the
        /// candidate's end, the licence its exit from the dissonance earns
        /// (<see cref="GrammarParser.ExitLicence"/>), or null.</param>
        /// <param name="exitUnlicensed">C114: true where it attacks there and
        /// no device licenses that exit.</param>
        private bool HeldThroughWrittenStrike(PhaseState st, int local, int col, int pitch,
            out bool strikerMoves, out int? strikerAtEnd, out int strikeNote,
            out TreatmentCharge? exitLicence, out bool exitUnlicensed)
        {
            strikerMoves = false;
            strikerAtEnd = null;
            strikeNote = 0;
            exitLicence = null;
            exitUnlicensed = false;
            int slot = st.Voices[local];
            if (_writesOneToOne[slot] || _slotRunsPast[slot][col]) return false;
            long endStart = _columns[col].Start + SlotLength(slot, col);
            int end = NextStartOf(slot, col);
            if (end >= _columns.Length || _columns[end].Start != endStart)
            {
                // A static species voice's attacks are all precomputed: no
                // attack at the note's end means none. A dynamic voice's note
                // ends with its given note, the next given note's figure not
                // yet decided: it attacks at that note's first column unless
                // it rests there.
                if (!_dyn[slot]) return false;
                int g = _columns[col].GivenIndex;
                if (g + 1 >= _givenCount || _givenRemoved[slot][g + 1]) return false;
                end = _firstColumnOfGiven[g + 1];
                if (end >= _columns.Length || _columns[end].Start != endStart) return false;
            }
            if (end <= col + 1) return false;
            for (int sc = col + 1; sc < end; sc++)
            {
                int lowest = Math.Min(pitch, LowestSoundingAt(st, sc));
                for (int f = 0; f < _req.FixedVoices.Count; f++)
                {
                    if (!_req.FixedVoices[f].Sounding || !_req.FixedVoices[f].JudgePairwise
                        || !_fixedAttacksHere[f][sc] || _fixedPitch[f][sc] is not int strike
                        || !AnalyzerDissonant(pitch, strike, lowest)) continue;
                    strikeNote = strike;
                    // The fixed voice's next attack is the strike's exit only
                    // where it falls at the candidate's end.
                    int fixedNext = FixedNextAttack(f, sc);
                    strikerMoves = fixedNext == end && _fixedAttacksHere[f][end];
                    strikerAtEnd = strikerMoves ? _fixedPitch[f][end] : null;
                    if (strikerMoves && strikerAtEnd is int fixedAfter)
                    {
                        int? fixedEntry = _fixedPrevPitch[f][sc] is int fp ? strike - fp : null;
                        GrammarParser.JudgedStrikePlace = CrotchetPlaceOf(sc); exitLicence = GrammarParser.ExitLicence(fixedEntry, fixedAfter - strike,
                            _columns[end].Start - _columns[sc].Start, bottomRegister: false, _req.MelodicProfile,
                            strikePlace: PlaceInSemibreve(sc), weakMinimRules: _weakMinimRules);
                        // C115: a licence the style refuses outright is no licence here either.
                        exitUnlicensed = exitLicence is null || _req.Weights.Refuses(exitLicence.Value.RuleId);
                    }
                    return true;
                }
                for (int v = 0; v < _req.FreeSlots.Count; v++)
                {
                    if (v == slot || _committed[v] is not { } written || !_startsHere[v][sc]
                        || written[sc] is not int strike || !AnalyzerDissonant(pitch, strike, lowest)) continue;
                    strikeNote = strike;
                    strikerMoves = NextStartOf(v, sc) == end && _startsHere[v][end];
                    strikerAtEnd = strikerMoves ? written[end] : null;
                    if (strikerMoves && strikerAtEnd is int after)
                    {
                        int prev = PrevStartOf(v, sc);
                        int? entry = prev >= 0 && _columns[prev].Start + SlotLength(v, prev) == _columns[sc].Start
                                     && written[prev] is int before
                            ? strike - before : null;
                        GrammarParser.JudgedStrikePlace = CrotchetPlaceOf(sc); exitLicence = GrammarParser.ExitLicence(entry, after - strike,
                            SlotLength(v, sc), _registerRank[v] == MaxRegisterRank(), _req.MelodicProfile,
                            strikePlace: PlaceInSemibreve(sc), weakMinimRules: _weakMinimRules,
                            weakMinimWithheld: WithheldAtWeakMinim(v, sc));
                        // C115: a licence the style refuses outright is no licence here either.
                        exitUnlicensed = exitLicence is null || _req.Weights.Refuses(exitLicence.Value.RuleId);
                    }
                    return true;
                }
            }
            return false;
        }

        /// <summary>Probe (2026-11-14, his "yes" to the chant-passing rule; test
        /// program only): true judges every note of the user's standing material
        /// struck under a held candidate by the corpus's figures — a dissonant
        /// one must be a crotchet or shorter, off the bar's start and middle, and
        /// reached and left by step as a passing note or a lower neighbour; any
        /// other refuses the hold. Per thread; false in production.</summary>
        [ThreadStatic]
        internal static bool ProbeChantPassingRule;
        private bool _chantPassingRule;
        /// <summary>Probe: each refusal of the chant-passing rule — the hold's start,
        /// length and pitch, the chant strike's start, length, pitch, entry and exit.</summary>
        [ThreadStatic]
        internal static Action<long, long, int, long, long, int, int, int>? ProbeChantStrikeRefused;

        /// <summary>Ruling C162: whether the given voice's note struck at column
        /// <paramref name="sc"/> is one the chant-passing rule licenses under a held note:
        /// a crotchet or shorter, off the bar's start and middle, reached from the note
        /// before and left to the note after by step, as a passing note or a lower
        /// neighbour; or, by ruling C162's first amendment, a step figure on the bar's
        /// middle (<see cref="MiddleStepFigure"/>). The same test
        /// <see cref="ChantStrikeUnlicensed"/> makes; the two must stay alike.</summary>
        private bool GivenStrikeLicensedAsPassing(int f, int sc, int strike)
        {
            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            long start = _columns[sc].Start;
            long end = FixedNoteEnd(f, sc);
            bool quick = end != long.MaxValue && end - start <= whole / 4;
            bool weak = start % (whole / 2) != 0;
            bool afterRest = sc == 0 || _fixedPitch[f][sc - 1] is null;
            int entry = !afterRest && _fixedPrevPitch[f][sc] is int before ? strike - before : 0;
            int exit = _fixedNextPitch[f][sc] is int after ? after - strike : 0;
            bool steps = Math.Abs(entry) is 1 or 2 && Math.Abs(exit) is 1 or 2;
            bool passing = steps && Math.Sign(entry) == Math.Sign(exit);
            bool lowerNeighbour = steps && entry < 0 && exit > 0;
            return (quick && weak && (passing || lowerNeighbour))
                || (!ProbeChantMiddleStepFiguresRefused && MiddleStepFigure(start, end, whole, entry, exit));
        }

        /// <summary>Probe (2026-11-30, later evening; test program only): true = the chant's
        /// step figures on the bar's middle are refused under a held note again, as before
        /// ruling C162's first amendment, so the amendment's effect can be measured from
        /// one build. Set once for a run; false in the app.</summary>
        internal static bool ProbeChantMiddleStepFiguresRefused;

        /// <summary>Ruling C162 first amendment (2026-11-30, later evening; his "yes, build it
        /// on the switch and measure"): whether a given voice's note struck on the bar's
        /// MIDDLE (the semibreve's second minim) is one of the figures that Palestrina's
        /// moving voices strike there under a held note. Each is reached and left by step:
        /// a minim passing note or neighbour, a note shorter than a minim passing downward,
        /// or a note longer than a minim. Such a note may sound under a held note, and the
        /// held voice owes it nothing afterwards. (HeldNoteLeftProbe, 3,486 held notes: these
        /// figures are 94% of the dissonances struck there; his held voice then steps down
        /// 47-57% of the time after the minims and the crotchet, 24.7% after the longer note,
        /// against 39.4% where nothing dissonant was struck.) Not licensed, as before: a note
        /// reached or left by leap or after a rest, and a note shorter than a minim passing
        /// upward or turning back (together 5.7% of his cases).</summary>
        internal static bool MiddleStepFigure(long start, long end, long whole, int entry, int exit)
        {
            if (start % whole != whole / 2) return false;
            if (Math.Abs(entry) is not (1 or 2) || Math.Abs(exit) is not (1 or 2)) return false;
            long length = end == long.MaxValue ? long.MaxValue : end - start;
            if (length >= whole / 2) return true;
            return entry < 0 && exit < 0;
        }

        /// <summary>Ruling C162: the chant-passing rule at one column a tie carries a held
        /// note through. True where a given voice (the user's notes) strikes there a note
        /// dissonant with the held note that is neither a passing note or lower neighbour
        /// the rule licenses nor, on the bar's start, a strike that makes the held note a
        /// suspension (its voice then steps down, as the pair rule requires at its next
        /// note).</summary>
        private bool GivenStrikeUnlicensedUnderATie(PhaseState st, int holderCol, int u, int heldPitch)
        {
            int lowest = Math.Min(heldPitch, LowestSoundingAt(st, u));
            for (int f = 0; f < _req.FixedVoices.Count; f++)
            {
                var given = _req.FixedVoices[f];
                if (!given.Sounding || !given.JudgePairwise || !given.UserNotes
                    || !_fixedAttacksHere[f][u] || _fixedPitch[f][u] is not int strike
                    || !AnalyzerDissonant(heldPitch, strike, lowest)) continue;
                if (GivenStrikeLicensedAsPassing(f, u, strike)) continue;
                if (HeldSuspensionAt(u, heldPitch, holderCol, null, false, _fixedPitch[f][holderCol], strike)) continue;
                return true;
            }
            return false;
        }

        /// <summary>The chant-passing rule's test (see <see cref="ProbeChantPassingRule"/>):
        /// true where some user-note strike under the candidate's hold is
        /// dissonant with it and not a licensed passing note or lower neighbour.</summary>
        private bool ChantStrikeUnlicensed(PhaseState st, int local, int col, int pitch)
        {
            int slot = st.Voices[local];
            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            long endStart = _columns[col].Start + SlotLength(slot, col);
            // A note tied past its given note reads to the voice's next KNOWN
            // note, which may be bars away while the next figure is undecided:
            // only the part inside its own given note is judged here.
            // (ByLengthPitchTogether the end is the note's own and is judged whole.)
            if (_slotRunsPast[slot][col] && !InNoteMode(slot, _columns[col].GivenIndex))
                endStart = Math.Min(endStart, _givenEnd[_columns[col].GivenIndex]);
            for (int sc = col + 1; sc < _columns.Length && _columns[sc].Start < endStart; sc++)
            {
                int lowest = Math.Min(pitch, LowestSoundingAt(st, sc));
                for (int f = 0; f < _req.FixedVoices.Count; f++)
                {
                    var fixedVoice = _req.FixedVoices[f];
                    if (!fixedVoice.Sounding || !fixedVoice.JudgePairwise || !fixedVoice.UserNotes
                        || !_fixedAttacksHere[f][sc] || _fixedPitch[f][sc] is not int strike
                        || !AnalyzerDissonant(pitch, strike, lowest)) continue;
                    long start = _columns[sc].Start;
                    long end = FixedNoteEnd(f, sc);
                    bool quick = end != long.MaxValue && end - start <= whole / 4;
                    bool weak = start % (whole / 2) != 0;
                    // A note struck after a rest is reached by no step (his report
                    // 2026-11-14, bar 32 of the first test piece: the chant's E4 after
                    // a rest, licensed as "passing" from the D4 before the rest).
                    bool afterRest = sc == 0 || _fixedPitch[f][sc - 1] is null;
                    int entry = !afterRest && _fixedPrevPitch[f][sc] is int before ? strike - before : 0;
                    int exit = _fixedNextPitch[f][sc] is int after ? after - strike : 0;
                    bool steps = Math.Abs(entry) is 1 or 2 && Math.Abs(exit) is 1 or 2;
                    bool passing = steps && Math.Sign(entry) == Math.Sign(exit);
                    bool lowerNeighbour = steps && entry < 0 && exit > 0;
                    // The corpus's other licence: the strike makes the held note a
                    // suspension (C101/C102 bind the holder to step down).
                    if (HeldSuspensionAt(sc, pitch, col, null, false, _fixedPitch[f][col], strike)) continue;
                    // Probe (2026-11-15, why the search gives up under this rule; test
                    // program only): two more of the corpus's figures, each behind its own
                    // switch — a passing MINIM on the bar's middle, and a descending passing
                    // crotchet on the bar's middle.
                    bool onMiddle = start % whole == whole / 2;
                    bool minimPassing = ProbeChantPassingMinimAllowed && onMiddle && passing
                        && end != long.MaxValue && end - start == whole / 2;
                    bool middlePassing = ProbeChantPassingMiddleCrotchetAllowed && onMiddle && quick && passing && exit < 0;
                    // Ruling C162 first amendment: the step figures of the bar's middle.
                    bool middleFigure = !ProbeChantMiddleStepFiguresRefused && MiddleStepFigure(start, end, whole, entry, exit);
                    if (!((quick && weak && (passing || lowerNeighbour)) || minimPassing || middlePassing || middleFigure))
                    {
                        ProbeChantStrikeRefused?.Invoke(_columns[col].Start, endStart - _columns[col].Start, pitch,
                            start, end == long.MaxValue ? -1 : end - start, strike, entry, exit);
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>C114: the facts of this voice's own strike where its
        /// attack at <paramref name="col"/> is the exit from it.</summary>
        private readonly record struct StrikeExitFacts(int? Entry, int Strike, long StrikeChronons, bool HolderStands);

        /// <summary>Ruling C114, the striker's side: at <paramref name="col"/>,
        /// whether this voice's previous note (abutting this attack) struck a
        /// dissonance — the corpus analyzer's reading — against another voice's
        /// note held from before that strike and ending exactly here, so that
        /// this attack is the exit the grammar would judge had the holder's new
        /// note been standing. Null = no such strike.</summary>
        private StrikeExitFacts? StrikeExitFactsAt(PhaseState st, int local, int col, List<Other> others)
        {
            int slot = st.Voices[local];
            if (_writesOneToOne[slot]) return null;
            int sc = PrevStartOf(slot, col);
            if (sc < 0 || !ContiguousWithPrev(slot, col) || st.Assignment[local][sc] is not int strike) return null;
            long colStart = _columns[col].Start;
            int lowest = LowestSoundingAt(st, sc);
            int before = PrevStartOf(slot, sc);
            int? entry = before >= 0 && _columns[before].Start + SlotLength(slot, before) == _columns[sc].Start
                         && st.Assignment[local][before] is int b
                ? strike - b : null;
            // Free voices: committed, of this phase and placed, or of this
            // phase and not yet placed here — their note sounding at sc.
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                if (v == slot) continue;
                int hs = SoundingStartOf(v, sc);
                if (hs < 0 || hs >= sc || StandingPitch(st, v, hs) is not int held) continue;
                if (_columns[hs].Start + SlotLength(v, hs) != colStart) continue;
                if (!AnalyzerDissonant(held, strike, lowest)) continue;
                bool stands = StandingPitch(st, v, col) is not null;
                return new StrikeExitFacts(entry, strike, SlotLength(slot, sc), stands);
            }
            for (int f = 0; f < _req.FixedVoices.Count; f++)
            {
                if (!_req.FixedVoices[f].Sounding || !_req.FixedVoices[f].JudgePairwise) continue;
                int hs = FixedNoteStart(f, sc);
                if (hs < 0 || hs >= sc || _fixedPitch[f][sc] is not int held) continue;
                int next = FixedNextAttack(f, sc);
                bool endsHere = next == col || (_fixedPitch[f][col] is null && (next < 0 || next > col));
                if (!endsHere || !AnalyzerDissonant(held, strike, lowest)) continue;
                return new StrikeExitFacts(entry, strike, SlotLength(slot, sc), _fixedPitch[f][col] is not null);
            }
            return null;
        }

        /// <summary>C113: whether <paramref name="slot"/>, striking at
        /// <paramref name="col"/> against the held tone of <paramref name="u"/>,
        /// attacks again at u's next attack — the suspension's resolution.
        /// The striker's own figure for this given note is decided before its
        /// pitches, so the answer is known; a resolution in a later given note
        /// the striker has not decided reads as a hold.</summary>
        private bool AttacksAtResolutionOf(PhaseState st, int slot, int col, Other u)
        {
            int resolution = u.IsFree ? NextStartOf(u.FreeSlotOrFixed, col) : FixedNextAttack(u.FreeSlotOrFixed, col);
            return resolution >= 0 && resolution < _columns.Length && _startsHere[slot][resolution];
        }

        /// <summary>C113: the fixed voice's next attack column after
        /// <paramref name="col"/>, or −1.</summary>
        private int FixedNextAttack(int f, int col)
        {
            for (int c = col + 1; c < _columns.Length; c++)
                if (_fixedAttacksHere[f][c]) return c;
            return -1;
        }

        /// <summary>C115: where the fixed voice's note sounding at
        /// <paramref name="col"/> ends — the start of the first later column
        /// where it attacks again or falls silent; the last column's end where
        /// it sounds to the end.</summary>
        private long FixedNoteEnd(int f, int col)
        {
            for (int c = col + 1; c < _columns.Length; c++)
                if (_fixedAttacksHere[f][c] || _fixedPitch[f][c] is null) return _columns[c].Start;
            return long.MaxValue;
        }

        /// <summary>Ruling C113: the facts at <paramref name="col"/> for the
        /// gate and the prices on the striking voice at a suspension's
        /// resolution. A suspension is read as the corpus analyzer reads it
        /// (the measurement's reading, wider than the C101 licence): a note
        /// held through a column where another voice attacks a second,
        /// seventh or ninth against it, or a fourth or tritone whose lower
        /// tone is the lowest sounding, and that then steps down. Two sides,
        /// so the order the voices are composed in does not matter: (a) this
        /// voice is the HELD voice — <see cref="ResolutionFacts.HeldSidePartners"/>
        /// are the strikers' standing notes here, binding only for a
        /// candidate a step below <see cref="ResolutionFacts.HeldPitch"/>;
        /// (b) this voice struck a held note that resolves here by step —
        /// <see cref="ResolutionFacts.AgentSidePartners"/> are the standing
        /// resolutions, and <see cref="ResolutionFacts.OwnStrike"/> this
        /// voice's strike note (also set where the held voice of this phase
        /// has not yet written its resolution but is bound to step down).
        /// Both sides read a striker that ATTACKS at the resolution. The
        /// striker that holds its note through the resolution was outside
        /// both until 2026-11-05 (bar 51 of seed 5433: the Alto struck D a
        /// second below the Tenor's held E and held it while the E resolved
        /// onto it — 19 such unisons in 249 strikers over 40 pieces): (a′)
        /// <see cref="ResolutionFacts.HeldThroughStrikers"/> are the
        /// strikers' notes still SOUNDING here, attacked earlier, when this
        /// voice is the held voice resolving; (c) <see cref="ResolutionFacts.HeldThroughResolutions"/>
        /// are the written resolution tones of held notes this candidate
        /// strikes while its own note runs on through their resolution. Both
        /// feed the unison refusal (C113 first amendment): Palestrina holds a
        /// striker through in unison with the resolution tone in 1.97% of his
        /// strikers (675 of 34,238; the attacked unison 0.12%), half of them
        /// resolved a crotchet after the strike, a form the engine's
        /// suspension shapes do not write; ours unpriced 7.6%, refused 0 at no
        /// cost in solves, and a price (100/300/1000) stalled at 5.4/4.8/4.0%
        /// — the remaining cases had no other candidate, so only the refusal,
        /// which backtracks, removes them. The octave price stays with the
        /// strikers that attack at the resolution, the case it was fitted to
        /// (held through at an octave: his 5.7%, ours 9.6%, unpriced).</summary>
        private readonly record struct ResolutionFacts(
            List<int>? HeldSidePartners, int HeldPitch, List<int>? AgentSidePartners, int? OwnStrike,
            List<int>? HeldThroughStrikers = null, List<int>? HeldThroughResolutions = null)
        {
            public bool Unison(int pitch)
                => (AgentSidePartners?.Contains(pitch) ?? false)
                   || (HeldThroughResolutions?.Contains(pitch) ?? false)
                   || ((HeldPitch - pitch) is 1 or 2
                       && ((HeldSidePartners?.Contains(pitch) ?? false)
                           || (HeldThroughStrikers?.Contains(pitch) ?? false)));

            public int Octaves(int pitch)
            {
                int n = 0;
                if (AgentSidePartners is not null)
                    foreach (int q in AgentSidePartners) if (q != pitch && (q - pitch) % 12 == 0) n++;
                if (HeldSidePartners is not null && (HeldPitch - pitch) is 1 or 2)
                    foreach (int q in HeldSidePartners) if (q != pitch && (q - pitch) % 12 == 0) n++;
                return n;
            }
        }

        /// <summary>The corpus analyzer's dissonance between two sounding
        /// tones: a second, seventh or ninth; or a fourth or tritone whose
        /// lower tone is the lowest tone sounding.</summary>
        private static bool AnalyzerDissonant(int a, int b, int lowest)
        {
            int ic = Math.Abs(a - b) % 12;
            if (ic is 1 or 2 or 10 or 11) return true;
            return ic is 5 or 6 && Math.Min(a, b) == lowest;
        }

        /// <summary>The lowest tone sounding at <paramref name="col"/> over
        /// every sounding voice, fixed and free, with standing pitches.</summary>
        /// <summary>Probe (2026-11-19, his "Top range test seed 4, measure 78": a B flat
        /// struck a minor ninth over the lowest voice's held A, gone up after a crotchet;
        /// test program only): the price a note pays for NOT stepping down from the
        /// voice's note before, where that note was struck on the bar's start or middle
        /// a dissonance above the lowest sounding note, itself held from before. Indexed
        /// by the struck interval in semitones within the octave (1, 2, 5, 6, 10, 11).
        /// Palestrina's four-voice movements step down from there 79.1% (semitone),
        /// 58.8% (whole tone), 79.6% (fourth), 98.2% (tritone), 95.3% (minor seventh),
        /// 98.1% (major seventh); the test pieces 38%, 38%, 32%. Per thread; null in
        /// production.</summary>
        [ThreadStatic] internal static double[]? ProbeStruckOverHeldNotDownPrice;

        /// <summary>The interval (semitones within the octave: 1, 2, 5, 6, 10 or 11) this
        /// voice's note before <paramref name="col"/> struck above the lowest sounding
        /// note, where that note abuts this attack, was struck on the bar's start or
        /// middle, and the lowest note was held from before the strike; 0 otherwise.</summary>
        private int StruckOverHeldLowestBefore(PhaseState st, int local, int col)
        {
            int slot = st.Voices[local];
            int sc = PrevStartOf(slot, col);
            if (sc < 0 || !ContiguousWithPrev(slot, col) || st.Assignment[local][sc] is not int strike) return 0;
            return StruckOverHeldLowest(st, slot, sc, strike, out _);
        }

        /// <summary>The same reading for a note <paramref name="strike"/> of voice
        /// <paramref name="slot"/> struck at <paramref name="sc"/>; <paramref name="heldEnd"/>
        /// is where the held lowest note ends.</summary>
        private int StruckOverHeldLowest(PhaseState st, int slot, int sc, int strike, out long heldEnd)
        {
            heldEnd = 0;
            long minim = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2;
            if (_columns[sc].Start % minim != 0) return 0;
            int lowest = int.MaxValue; bool held = false;
            for (int f = 0; f < _req.FixedVoices.Count; f++)
            {
                if (!_req.FixedVoices[f].Sounding || _fixedPitch[f][sc] is not int p) continue;
                bool heldHere = !_fixedAttacksHere[f][sc];
                if (p < lowest) { lowest = p; held = heldHere; heldEnd = FixedNoteEnd(f, sc); }
                else if (p == lowest && heldHere) held = true;
            }
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                if (v == slot) continue;
                int hs = SoundingStartOf(v, sc);
                if (hs < 0 || StandingPitch(st, v, hs) is not int p) continue;
                if (_columns[hs].Start + SlotLength(v, hs) <= _columns[sc].Start) continue;
                if (p < lowest) { lowest = p; held = hs < sc; heldEnd = _columns[hs].Start + SlotLength(v, hs); }
                else if (p == lowest && hs < sc) held = true;
            }
            if (!held || lowest >= strike) return 0;
            int above = (strike - lowest) % 12;
            return above is 1 or 2 or 5 or 6 or 10 or 11 ? above : 0;
        }

        /// <summary>The same price from the HELD note's side (the voices are written one
        /// after another: in seed 4 the top voice's B flat and its C stood before the
        /// lowest voice chose to hold its A under them): a candidate that would be the
        /// lowest sounding note, held over a bar's start or middle where a standing voice
        /// strikes a dissonance above it and is already written to leave that note other
        /// than by the step down, pays that interval's price for each such strike.</summary>
        private double HeldUnderStrikeNotLeftDownPrice(PhaseState st, int local, int col, int pitch)
        {
            double[] prices = ProbeStruckOverHeldNotDownPrice!;
            int slot = st.Voices[local];
            long minim = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2;
            long end = _columns[col].Start + SlotLength(slot, col);
            // A note tied over the bar line whose next bar is not yet decided reads to
            // its own bar's end: the line itself is looked at too.
            int line = -1;
            if (_dyn[slot] && _slotRunsPast[slot][col] && _columns[col].GivenIndex + 1 < _givenCount)
                line = _firstColumnOfGiven[_columns[col].GivenIndex + 1];
            double total = 0;
            for (int sc = col + 1; sc < _columns.Length; sc++)
            {
                long at = _columns[sc].Start;
                if (at >= end && sc != line) { if (sc > line) break; continue; }
                if (at % minim != 0 || pitch > LowestSoundingAt(st, sc)) continue;
                for (int f = 0; f < _req.FixedVoices.Count; f++)
                {
                    if (!_req.FixedVoices[f].Sounding || !_fixedAttacksHere[f][sc]
                        || _fixedPitch[f][sc] is not int strike || strike <= pitch) continue;
                    double price = prices[(strike - pitch) % 12];
                    if (price == 0) continue;
                    int nx = FixedNextAttack(f, sc);
                    if (nx < 0 || FixedNoteEnd(f, sc) != _columns[nx].Start || _fixedPitch[f][nx] is not int after) continue;
                    if (!(strike - after is 1 or 2)) total += price;
                }
                for (int v = 0; v < _req.FreeSlots.Count; v++)
                {
                    if (v == slot || !_startsHere[v][sc] || StandingPitch(st, v, sc) is not int strike || strike <= pitch) continue;
                    double price = prices[(strike - pitch) % 12];
                    if (price == 0) continue;
                    int nx = NextStartOf(v, sc);
                    if (nx >= _columns.Length || _columns[nx].Start != _columns[sc].Start + SlotLength(v, sc)
                        || StandingPitch(st, v, nx) is not int after) continue;
                    if (!(strike - after is 1 or 2)) total += price;
                }
            }
            return total;
        }

        /// <summary>Probe (2026-11-22, melody as source): whether a candidate note would be
        /// held over a bar's start (or, <paramref name="middle"/>, a bar's middle) where a
        /// voice already written strikes a note dissonant with it. With
        /// <paramref name="lowestOnly"/>: only where the candidate is the lowest sounding
        /// note there and the strike stands a second, fourth, tritone or seventh above it;
        /// without: the strike is a minim, a second, tritone or seventh from the candidate, or a
        /// fourth above it where the candidate is the lowest note.</summary>
        private bool HeldUnderStandingStrike(PhaseState st, int local, int col, int pitch, bool middle, bool lowestOnly)
        {
            int slot = st.Voices[local];
            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            long end = _columns[col].Start + SlotLength(slot, col);
            // A note tied over the bar line whose next bar is not yet decided reads to
            // its own bar's end: the line itself is looked at too.
            int line = -1;
            if (_dyn[slot] && _slotRunsPast[slot][col] && _columns[col].GivenIndex + 1 < _givenCount)
                line = _firstColumnOfGiven[_columns[col].GivenIndex + 1];
            for (int sc = col + 1; sc < _columns.Length; sc++)
            {
                long at = _columns[sc].Start;
                if (at >= end && sc != line) { if (sc > line) break; continue; }
                if (at % whole != (middle ? whole / 2 : 0)) continue;
                if (lowestOnly && pitch > LowestSoundingAt(st, sc)) continue;
                for (int v = 0; v < _req.FreeSlots.Count; v++)
                {
                    if (v == slot || !_startsHere[v][sc] || StandingPitch(st, v, sc) is not int strike) continue;
                    if (lowestOnly)
                    {
                        if (strike > pitch && ((strike - pitch) % 12) is 1 or 2 or 5 or 6 or 10 or 11) return true;
                    }
                    else if (SlotLength(v, sc) == whole / 2
                             && ((Math.Abs(strike - pitch) % 12) is 1 or 2 or 6 or 10 or 11
                                 // a fourth above the candidate where it is the lowest note
                                 || (strike > pitch && (strike - pitch) % 12 == 5 && pitch <= LowestSoundingAt(st, sc))))
                        return true;
                }
            }
            return false;
        }

        private int LowestSoundingAt(PhaseState st, int col)
        {
            int lowest = int.MaxValue;
            for (int f = 0; f < _req.FixedVoices.Count; f++)
                if (_req.FixedVoices[f].Sounding && _fixedPitch[f][col] is int p && p < lowest) lowest = p;
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                if (SoundingPitchAt(st, v, col) is int p && p < lowest) lowest = p;
            return lowest;
        }

        private ResolutionFacts ResolutionPartnersAt(PhaseState st, int local, int col, List<Other> others)
        {
            if (_agentAtResolutionOff) return default;
            int slot = st.Voices[local];
            List<int>? heldSide = null, agentSide = null, heldThroughStrikers = null, heldThroughResolutions = null;
            int heldPitchOut = 0;
            int? ownStrike = null;

            // (a) the held voice resolving: its held note abuts this attack
            // and sounded through a column where a voice struck it dissonant.
            int hs = PrevStartOf(slot, col);
            if (hs >= 0 && ContiguousWithPrev(slot, col) && st.Assignment[local][hs] is int heldPitch)
            {
                heldPitchOut = heldPitch;
                for (int sc = hs + 1; sc < col; sc++)
                {
                    int lowest = LowestSoundingAt(st, sc);
                    for (int v = 0; v < _req.FreeSlots.Count; v++)
                    {
                        if (v == slot || !_startsHere[v][sc] || StandingPitch(st, v, sc) is not int strike) continue;
                        if (!AnalyzerDissonant(heldPitch, strike, lowest)) continue;
                        if (_startsHere[v][col]) { if (StandingPitch(st, v, col) is int q) (heldSide ??= new List<int>(2)).Add(q); }
                        // (a′) the striker not attacking here: its note still
                        // sounding here — the strike note held through, or a
                        // later note of its own — is its note at the resolution.
                        else if (SoundingPitchAt(st, v, col) is int hq) (heldThroughStrikers ??= new List<int>(2)).Add(hq);
                    }
                    for (int f = 0; f < _req.FixedVoices.Count; f++)
                    {
                        if (!_req.FixedVoices[f].Sounding || !_req.FixedVoices[f].JudgePairwise
                            || !_fixedAttacksHere[f][sc] || _fixedPitch[f][sc] is not int strike) continue;
                        if (!AnalyzerDissonant(heldPitch, strike, lowest)) continue;
                        if (_fixedAttacksHere[f][col]) { if (_fixedPitch[f][col] is int q) (heldSide ??= new List<int>(2)).Add(q); }
                        else if (_fixedPitch[f][col] is int hq) (heldThroughStrikers ??= new List<int>(2)).Add(hq);
                    }
                }
            }

            // (b) the agent: a voice attacking here whose previous note, held
            // over a column where THIS voice struck it dissonant, steps down
            // onto its note here.
            foreach (var u in others)
            {
                if (!u.Judge || !u.AttacksHere || u.Prev is not int uHeld || (uHeld - u.Pitch) is not (1 or 2)) continue;
                int uhs;
                if (u.IsFree)
                {
                    uhs = PrevStartOf(u.FreeSlotOrFixed, col);
                    if (uhs < 0 || _columns[uhs].Start + SlotLength(u.FreeSlotOrFixed, uhs) != _columns[col].Start) continue;
                }
                else
                {
                    uhs = col > 0 ? FixedNoteStart(u.FreeSlotOrFixed, col - 1) : -1;
                    if (uhs < 0 || _fixedPitch[u.FreeSlotOrFixed][col - 1] != uHeld) continue;
                }
                if (OwnStrikeAgainst(uhs, uHeld) is int strikeNote)
                {
                    (agentSide ??= new List<int>(2)).Add(u.Pitch);
                    ownStrike = strikeNote;
                }
            }
            // A held voice of this phase whose resolution here is not yet
            // written but which is bound to step down (an obligation): no
            // partner to avoid, but the strike note for the leap price.
            for (int li = 0; li < st.Voices.Count; li++)
            {
                int v = st.Voices[li];
                if (v == slot || !_startsHere[v][col] || st.Assignment[li][col] is not null) continue;
                int uhs = PrevStartOf(v, col);
                if (uhs < 0 || st.Assignment[li][uhs] is not int uHeld
                    || _columns[uhs].Start + SlotLength(v, uhs) != _columns[col].Start
                    || BindingObligation(st, v, col) is null) continue;
                if (OwnStrikeAgainst(uhs, uHeld) is int strikeNote) ownStrike ??= strikeNote;
            }

            // (c) the striker holding through (2026-11-05, bar 51 of seed
            // 5433): this candidate attacks here against a note another voice
            // holds from before this column; that voice's next attack is
            // already written a step below its held pitch — the resolution —
            // its held note runs to that attack, and this voice's note begun
            // here still sounds there. Its standing note there IS the
            // striking voice's note at the resolution, which (b) sees only
            // when the striker attacks there and (a′) only when the held
            // voice is placed after the striker. A candidate on the
            // resolution tone strikes the held note a second below it, and
            // one at an octave of it a seventh or ninth, so both are
            // dissonant by the analyzer's reading without a further test.
            long ownEnd = _columns[col].Start + SlotLength(slot, col);
            foreach (var u in others)
            {
                if (!u.Judge || u.AttacksHere) continue;
                // The resolution tone: the held voice's written next note a
                // step below, or — a voice of this phase whose next note is
                // not yet written — the in-mode step below its held pitch,
                // which the C101 obligation its suspension takes will bind it
                // to (the price cannot wait for that placement: the held
                // voice's resolution has no other candidate, so a unison
                // priced there is paid, not avoided — measured 2026-11-05,
                // the price flat at 4% against the corpus's 2%).
                int tone;
                if (u.Next is int written) tone = written;
                else if (u.IsFree && st.Voices.IndexOf(u.FreeSlotOrFixed) >= 0)
                    tone = _req.Mode.IsInMode(u.Pitch - 1) ? u.Pitch - 1 : u.Pitch - 2;
                else continue;
                if ((u.Pitch - tone) is not (1 or 2)) continue;
                int r = u.IsFree ? NextStartOf(u.FreeSlotOrFixed, col) : FixedNextAttack(u.FreeSlotOrFixed, col);
                if (r < 0 || r >= _columns.Length || ownEnd <= _columns[r].Start) continue;
                long heldEnd;
                if (u.IsFree)
                {
                    int at = SoundingStartOf(u.FreeSlotOrFixed, col);
                    heldEnd = at < 0 ? -1 : _columns[at].Start + SlotLength(u.FreeSlotOrFixed, at);
                }
                else heldEnd = FixedNoteEnd(u.FreeSlotOrFixed, col);
                if (heldEnd != _columns[r].Start) continue;
                (heldThroughResolutions ??= new List<int>(2)).Add(tone);
            }
            return new ResolutionFacts(heldSide, heldPitchOut, agentSide, ownStrike, heldThroughStrikers, heldThroughResolutions);

            // This voice's strike note at a column inside the held note
            // (heldStart, col) where it struck the held tone dissonant, or null.
            int? OwnStrikeAgainst(int heldStart, int heldPitch2)
            {
                for (int sc = heldStart + 1; sc < col; sc++)
                {
                    if (!_startsHere[slot][sc] || st.Assignment[local][sc] is not int strike) continue;
                    if (AnalyzerDissonant(heldPitch2, strike, LowestSoundingAt(st, sc))) return strike;
                }
                return null;
            }
        }

        /// <summary>C101: a placed strike licensed as a held voice's suspension
        /// binds that voice — one of this phase whose next note is not yet
        /// written — to resolve down by step at its next attack. False = an
        /// obligation could not be taken (a phrase seam, a conflicting one).</summary>
        private bool HeldSuspensionObligations(PhaseState st, int local, int col, int pitch,
            ref List<Obligation>? created, out string? refusalReason)
        {
            refusalReason = null;
            var others = RentOthers();
            SoundingOthers(st, local, col, others);
            try
            {
                foreach (var u in others)
                {
                    if (!u.IsFree || u.Next is not null || st.Voices.IndexOf(u.FreeSlotOrFixed) < 0) continue;
                    if (!HeldSuspensionOf(st, local, col, pitch, u)) continue;
                    Obligation? ob = null;
                    if (!TakeObligation(st, u.FreeSlotOrFixed, col, u.Pitch, ref ob, out refusalReason)) return false;
                    if (ob is not null) (created ??= new List<Obligation>()).Add(ob);
                    Count("held-suspension-obligation");
                }
                return true;
            }
            finally { ReturnOthers(others); }
        }

        /// <summary>D124 Stage B: the device charges one analysis of the pair
        /// judgments at a column maps to, as a
        /// <see cref="NoteRoles.DissonanceRole"/> byte. The grammar's part B
        /// (this column's own strike: suspension subtypes, unlicensed strikes)
        /// names the note AT the column; its part A (the exit reveals the
        /// device: passing, neighbor, escape, cambiata, anticipation) names
        /// the note at the voice's PREVIOUS attack — so a caller wanting one
        /// note's whole identity asks EntryTreatment at the note itself and
        /// ExitTreatment at its next attack (<see cref="EmittedDeviceRole"/>).
        /// The pair domain mirrors the acceptance gate (C29.2): an upper
        /// co-attack pair's strike is the sonority judge's domain and is
        /// skipped except under ExitTreatment, where the gate judged it too.
        /// Maps the first device charge; an unlicensed-dissonance charge
        /// anywhere wins outright (the concession is the record's point).
        /// Pure: reads state, changes nothing, so search decisions are
        /// byte-identical with or without it.</summary>
        private byte CaptureDeviceRole(PhaseState st, int local, int col, int pitch,
            TreatmentAnalysisScope scope = TreatmentAnalysisScope.Full)
            => DeviceIn(CollectCharges(st, local, col, pitch, scope, _chargeEntriesScratch), out _);

        /// <summary>The treatment grammar's charges at one column, over the
        /// SAME pair domain the acceptance gate judged (C29.2): every pair
        /// containing the lowest tone, every strike against a sustained tone,
        /// and — under ExitTreatment alone — the upper co-attack pairs too.
        /// The one pair-walk implementation; the device capture and the C50
        /// annotation record both read it.</summary>
        private List<Models.NoteChargeEntry> CollectCharges(
            PhaseState st, int local, int col, int pitch, TreatmentAnalysisScope scope,
            List<Models.NoteChargeEntry> into, bool restruckPartnerIsSuspension = false, int exitOf = -1)
        {
            var list = into;   // the caller's list, emptied (2026-11-06)
            list.Clear();
            var others = RentOthers();
            SoundingOthers(st, local, col, others);
            int lowest = pitch;
            foreach (var o in others) if (o.Judge && o.Pitch < lowest) lowest = o.Pitch;
            foreach (var u in others)
            {
                if (!u.Judge) continue;
                bool vsLowest = u.Pitch == lowest || pitch == lowest;
                if (!vsLowest && u.AttacksHere
                    && scope != TreatmentAnalysisScope.ExitTreatment) continue;
                var ctx = PairContextJudged(st, local, col, pitch, u);
                // Ruling C117 (emission only): a partner attacking HERE at the
                // pitch it just had, contiguous, on the semibreve onset,
                // dissonant against this note and stepping down to a
                // consonance against it, is the suspension struck again at
                // its pitch — the grammar's own reading of such a note from
                // its own side. Read from this side too, the strike is that
                // partner's suspension, not an unprepared dissonance of this
                // note's. The search never sees this flag (byte-identical).
                if (restruckPartnerIsSuspension && !ctx.PartnerHeldSuspension && u.AttacksHere && u.IsFree
                    && u.Prev is int up && up == u.Pitch && OnSemibreveOnset(col)
                    && ContiguousWithPrev(u.FreeSlotOrFixed, col)
                    && u.Next is int un && (u.Pitch - un) is 1 or 2
                    && _lowestParser.ClassifyVertical(Math.Abs(u.Pitch - pitch)) == ConsonanceClass.Dissonance
                    && _lowestParser.ClassifyVertical(Math.Abs(un - pitch)) != ConsonanceClass.Dissonance
                    && GrammarParser.HeldSuspensionSubtype(u.Pitch, pitch) is not null)
                    ctx = ctx with { PartnerHeldSuspension = true };
                // Ruling C117: a suspension charge levied on this note's strike
                // against the partner's held (or re-struck) tone is that tone's
                // suspension — marked so, it confers no device on this note.
                bool heldSelf = ctx.PrevIsContiguous && ctx.PrevFreePitch is int pf && pf == pitch;
                bool againstHeld = ctx.PartnerHeldSuspension && !heldSelf;
                // C117 first amendment (2026-12-15; emission only): the charges read at the
                // note after name the note itself, attacked at column exitOf. Where the
                // partner's note there was held over and is the suspension of that moment,
                // the clash is that note's, and the charge is marked so.
                bool leavesASuspension = exitOf >= 0 && u.IsFree && SuspendedAt(u.FreeSlotOrFixed, exitOf);
                // The entries read the rule and the penalty alone (2026-11-04).
                foreach (var charge in _lowestParser.AnalyzeCharges(in ctx, _chargeScratch, details: false, scope))
                {
                    bool suspension = againstHeld && NoteRoles.DissonanceRoleMap.FromRuleId(charge.RuleId)
                        is NoteRoles.DissonanceRole.Suspension76 or NoteRoles.DissonanceRole.Suspension43
                        or NoteRoles.DissonanceRole.Suspension23 or NoteRoles.DissonanceRole.Suspension98;
                    list.Add(new Models.NoteChargeEntry(charge.RuleId, charge.BasePenalty,
                        AgainstHeldTone: suspension || (leavesASuspension
                            && NoteRoles.DissonanceRoleMap.FromRuleId(charge.RuleId) != NoteRoles.DissonanceRole.None)));
                }
            }
            ReturnOthers(others);
            return list;
        }

        /// <summary>Ruling C117: the suspension a committed note IS, read from
        /// the strikes against it while it sounds — the same C101 predicate
        /// that licensed each striker's charge, asked from the held side so the
        /// two cannot disagree. The first strike on a semibreve onset inside the
        /// note that is its licensed suspension names the figure (7-6, 4-3,
        /// 9-8, 2-3); 0 when none. Pure: reads the committed texture only.</summary>
        private byte HeldSideDevice(int v, int o, int pitch, int onlyAt = -1)
        {
            long end = _columns[o].Start + SlotLength(v, o);
            int next = NextStartOf(v, o);
            int? resolution = next < _columns.Length ? _committed[v]?[next] : null;
            var view = CommittedView(v);
            for (int c = o + 1; c < _columns.Length && _columns[c].Start < end; c++)
            {
                if (!OnSemibreveOnset(c) || (onlyAt >= 0 && c != onlyAt)) continue;
                for (int w = 0; w < _req.FreeSlots.Count; w++)
                {
                    if (w == v || !_startsHere[w][c] || _committed[w]?[c] is not int q) continue;
                    if (HeldSuspensionAt(view, c, pitch, o, resolution, true, w, q)
                        && GrammarParser.HeldSuspensionSubtype(pitch, q) is string rule)
                        return (byte)NoteRoles.DissonanceRoleMap.FromRuleId(rule);
                }
                for (int f = 0; f < _req.FixedVoices.Count; f++)
                {
                    if (!_req.FixedVoices[f].Sounding || !_req.FixedVoices[f].JudgePairwise
                        || !_fixedAttacksHere[f][c] || _fixedPitch[f][c] is not int q) continue;
                    if (HeldSuspensionAt(c, pitch, o, resolution, true, _fixedPitch[f][o], q)
                        && GrammarParser.HeldSuspensionSubtype(pitch, q) is string rule)
                        return (byte)NoteRoles.DissonanceRoleMap.FromRuleId(rule);
                }
            }
            return 0;
        }

        /// <summary>C117 first amendment (2026-12-15, his "correct the passing tone label on the
        /// arrival note"; emission only): whether a note was dissonant when it was struck. The
        /// charges read at the note after it compare it with the LAST note each voice sang under
        /// it, so another voice's passing note sung under a held note named that held note a
        /// passing tone. Not counted here: a note held over as a suspension (the clash is that
        /// note's, C117), and a fourth between two voices neither of which is the lowest.</summary>
        private bool DissonantWhenStruck(PhaseState view, int o, int pitch)
        {
            var others = SoundingOthers(view, 0, o);
            int lowest = pitch;
            foreach (var u in others) if (u.Pitch < lowest) lowest = u.Pitch;
            foreach (var u in others)
            {
                int apart = Math.Abs(u.Pitch - pitch);
                if (_lowestParser.ClassifyVertical(apart) != ConsonanceClass.Dissonance) continue;
                if (apart % 12 == 5 && Math.Min(u.Pitch, pitch) != lowest) continue;
                if (u.IsFree && SuspendedAt(u.FreeSlotOrFixed, o)) continue;
                return true;
            }
            return false;
        }

        /// <summary>Whether the note a generated voice sounds at a column was struck before it
        /// and is a suspension there (<see cref="HeldSideDevice"/> at that column).</summary>
        private bool SuspendedAt(int v, int col)
        {
            if (_committed[v] is not { } line) return false;
            int began = SoundingStartOf(v, col);
            return began >= 0 && began < col && line[began] is int held && HeldSideDevice(v, began, held, onlyAt: col) != 0;
        }

        /// <summary>The first device identity among <paramref name="charges"/>
        /// (iteration order = the pair walk's), with an unlicensed-dissonance
        /// charge anywhere winning outright — the concession is the record's
        /// point. Charges that are obligations, prices, or modifiers rather
        /// than device identities map to none and are passed over.</summary>
        private static byte DeviceIn(List<Models.NoteChargeEntry> charges, out bool unlicensed)
        {
            byte device = 0;
            unlicensed = false;
            foreach (var c in charges)
            {
                // C117: a charge on this note's strike against another voice's
                // held tone names THAT tone's suspension — no device here.
                if (c.AgainstHeldTone) continue;
                var role = NoteRoles.DissonanceRoleMap.FromRuleId(c.RuleId);
                if (role == NoteRoles.DissonanceRole.Unlicensed)
                {
                    unlicensed = true;
                    return (byte)role;
                }
                if (role != NoteRoles.DissonanceRole.None && device == 0)
                    device = (byte)role;
            }
            return device;
        }

        /// <summary>The committed layers seen as a one-voice phase state for
        /// <paramref name="slot"/>: <see cref="SoundingOthers"/> reads every
        /// OTHER voice from the committed layer (its index is not in
        /// <see cref="PhaseState.Voices"/>), and the voice's own previous
        /// tones come from its committed notes. Built at emission, after every
        /// phase has committed — the fields a live search needs stay unset and
        /// unread on this path.</summary>
        private PhaseState CommittedView(int slot) => new()
        {
            Voices = new List<int> { slot },
            Assignment = new[] { _committed[slot] },
        };

        /// <summary>Ruling C156 eighth amendment (2026-11-26, his "make sure it's in the
        /// annotation data on the notes of the tritone in the cadence"): the notes of
        /// every cadence's tritone, as (slot, attack column). For each cantizans whose
        /// plan stands and whose leading note and closing tone were written as planned
        /// (the leading note a step under the closing tone): the leading note, and
        /// every note of another written voice that sounds while the leading note
        /// sounds and lies a tritone from it in any octave. The given voice's notes are
        /// not written here, so a tritone note in the given voice is not in the set.
        /// Built once per emission.</summary>
        private HashSet<(int Slot, int Col)> BuildCadenceTritoneSet()
        {
            var set = new HashSet<(int, int)>();
            if (_req.CadencePlans is not { Count: > 0 } plans) return set;
            foreach (var entry in plans)
                foreach (var vp in entry.Voices)
                {
                    if (vp.Role != Cadences.CadenceRole.Cantizans) continue;
                    if (vp.Slot < 0 || vp.Slot >= _req.FreeSlots.Count) continue;
                    if (entry.Phrase < 0 || entry.Phrase >= _phraseCount) continue;
                    if (_committed[vp.Slot] is null || _planAbandoned[vp.Slot][PlanZoneOf(entry)]) continue;
                    int closeAt = -1;
                    for (int i = 0; i < vp.Pins.Count; i++) if (vp.Pins[i].ClosingTone) closeAt = i;
                    if (closeAt < 1) continue;
                    var closing = vp.Pins[closeAt];
                    var leading = vp.Pins[closeAt - 1];
                    if (closing.Pitch - leading.Pitch is not (1 or 2)) continue;
                    int leadCol = CommittedPinColumn(vp.Slot, leading.GivenIndex, leading.AttackOrdinal, leading.Pitch);
                    if (leadCol < 0
                        || CommittedPinColumn(vp.Slot, closing.GivenIndex, closing.AttackOrdinal, closing.Pitch) < 0) continue;
                    long leadStart = _columns[leadCol].Start, leadEnd = leadStart + SlotLength(vp.Slot, leadCol);
                    // C156 twelfth amendment (2026-11-28): where the other note of the
                    // tritone is the given voice's (the cadence two written voices make
                    // while the chant holds the fourth above the arrival tone), the leading
                    // note is in the set; the given voice's own note is not written here.
                    for (int f = 0; f < _req.FixedVoices.Count; f++)
                    {
                        if (!_req.FixedVoices[f].Sounding) continue;
                        for (int c = leadCol; c < _columns.Length && _columns[c].Start < leadEnd; c++)
                            if (_fixedPitch[f][c] is int given && Math.Abs(given - leading.Pitch) % 12 == 6)
                            {
                                set.Add((vp.Slot, leadCol));
                                break;
                            }
                    }
                    for (int u = 0; u < _req.FreeSlots.Count; u++)
                    {
                        if (u == vp.Slot || _committed[u] is null) continue;
                        int c = SoundingStartOf(u, leadCol);
                        if (c < 0) c = NextStartOf(u, leadCol);
                        for (; c >= 0 && c < _columns.Length && _columns[c].Start < leadEnd; c = NextStartOf(u, c))
                        {
                            if (_committed[u][c] is not int other) continue;
                            if (_columns[c].Start + SlotLength(u, c) <= leadStart) continue;
                            if (Math.Abs(other - leading.Pitch) % 12 != 6) continue;
                            set.Add((u, c));
                            set.Add((vp.Slot, leadCol));
                        }
                    }
                }
            return set;
        }

        /// <summary>D124 Stage B, emission side: the cadence-role tags of every
        /// realized cadence pin — (slot, column) → (role, device) for pins
        /// whose plan was NOT abandoned and whose committed pitch IS the pinned
        /// pitch (intent realized; an abandoned or overridden pin tags
        /// nothing). Built once per emission.</summary>
        private Dictionary<(int Slot, int Col), (Cadences.CadenceRole Role, Cadences.CadenceDevice Device, bool Closes)>
            BuildCadenceTagMap()
        {
            var map = new Dictionary<(int, int), (Cadences.CadenceRole, Cadences.CadenceDevice, bool)>();
            int pinsPlanned = 0, skippedAbandoned = 0, skippedUnrealized = 0;
            if (_req.CadencePlans is { Count: > 0 } plans)
                foreach (var entry in plans)
                    foreach (var vp in entry.Voices)
                    {
                        if (vp.Slot < 0 || vp.Slot >= _req.FreeSlots.Count) continue;
                        if (entry.Phrase < 0 || entry.Phrase >= _phraseCount) continue;
                        // Partial emission (2026-08-30): a voice the search never
                        // committed has no layer to resolve against - its planned
                        // tones tag nothing, exactly like an unrealized pin.
                        if (_committed[vp.Slot] is null)
                        {
                            pinsPlanned += vp.Pins.Count;
                            skippedUnrealized += vp.Pins.Count;
                            continue;
                        }
                        if (_planAbandoned[vp.Slot][PlanZoneOf(entry)])
                        {
                            skippedAbandoned += vp.Pins.Count;
                            continue;
                        }
                        foreach (var pin in vp.Pins)
                        {
                            pinsPlanned++;
                            int col = CommittedPinColumn(vp.Slot, pin.GivenIndex, pin.AttackOrdinal, pin.Pitch);
                            if (col >= 0) map[(vp.Slot, col)] = (vp.Role, vp.Device, pin.ClosingTone);
                            else skippedUnrealized++;
                        }
                    }
            // Emission transparency (2026-08-16, the seed-666 annotation
            // diagnosis): the cadence-tag counterpart of the statement-tag
            // line below.
            if (_req.CadencePlans is { Count: > 0 })
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"D124 cadence tags: {map.Count} of {pinsPlanned} planned cadence tone(s) tagged"
                    + (skippedAbandoned > 0 ? $"; {skippedAbandoned} in abandoned plans" : "")
                    + (skippedUnrealized > 0 ? $"; {skippedUnrealized} not realized as planned" : "")
                    + ".");
            return map;
        }

        /// <summary>D124 Stage C, emission side: the derivation tags of every
        /// realized imitation tone — (slot, column) → (the given note the tone
        /// was derived from, the phrase soggetto's figure-vocabulary index or
        /// −1). Mirrors <see cref="BuildCadenceTagMap"/>: resolved against the
        /// COMMITTED layer, so an abandoned entry, a truncated statement, or a
        /// column whose committed pitch is not the planned one tags nothing.
        /// Breath tones resolve by their own injected column's start time;
        /// body and interior pins by the same final-attack walk cadence pins
        /// use. Interior adherence pins (StatementTone false) carry the
        /// derivation without a figure. Built once per emission; no search
        /// decision ever reads it.</summary>
        private Dictionary<(int Slot, int Col), (int SourceGiven, int FigureIndex)>
            BuildImitationTagMap()
        {
            var map = new Dictionary<(int, int), (int, int)>();
            if (_req.ImitationPlans is not { Count: > 0 } plans) return map;
            int pinsPlanned = 0, skippedAbandoned = 0, skippedSourceless = 0, skippedUnrealized = 0;
            // ISS-209 re-measurement: the FINAL loss ledger — one item per
            // entry still abandoned when the piece is emitted, carrying the
            // reason recorded at the abandonment that stuck.
            var losses = new List<string>();
            foreach (var point in plans)
            {
                int figureIndex = PhraseSoggettoIndex(point.Phrase);
                foreach (var entry in point.Entries)
                {
                    if (entry.Slot < 0 || entry.Slot >= _req.FreeSlots.Count) continue;
                    // Partial emission (2026-08-30): a voice the search never
                    // committed has no layer to resolve against - its planned
                    // tones tag nothing, exactly like an unrealized pin.
                    if (_committed[entry.Slot] is null)
                    {
                        pinsPlanned += entry.BreathTones.Count + entry.Pins.Count;
                        skippedUnrealized += entry.BreathTones.Count + entry.Pins.Count;
                        continue;
                    }
                    if (AbandonedPhraseOf(point, entry) is int lostPhrase)
                    {
                        int lostTones = entry.BreathTones.Count + entry.Pins.Count;
                        skippedAbandoned += lostTones;
                        losses.Add($"{_req.FreeSlots[entry.Slot].Name}/phrase {(_req.SoggettoNotesKeptClear ? point.Phrase : lostPhrase) + 1}"
                            + $" {lostTones} tone(s) {_entryAbandonWhy[entry.Slot][lostPhrase] ?? "unrecorded"}");
                        ProbeEntryLost?.Invoke(losses[^1]);
                        continue;
                    }
                    foreach (var b in entry.BreathTones)
                    {
                        pinsPlanned++;
                        if (b.SourceGiven < 0) { skippedSourceless++; continue; }
                        int col = ColumnAt(b.StartChronons);
                        if (col < 0 || !_startsHere[entry.Slot][col]
                            || _committed[entry.Slot][col] != b.Pitch)
                        {
                            skippedUnrealized++;
                            continue;
                        }
                        map[(entry.Slot, col)] = (b.SourceGiven, figureIndex);
                    }
                    foreach (var pin in entry.Pins)
                    {
                        pinsPlanned++;
                        if (pin.SourceGiven < 0) { skippedSourceless++; continue; }
                        // A dynamic (florid) slot resolves by the figure
                        // table — the same reading the pin resolution made.
                        // CommittedPinColumn's attack walk would also count
                        // the injected phrase-breath columns (they classify
                        // to the UPCOMING given note), shifting the entry
                        // arrival's ordinal where a pre-statement stands.
                        int col = _dyn[entry.Slot]
                            ? CommittedDynamicPinColumn(
                                entry.Slot, pin.GivenIndex, pin.AttackOrdinal, pin.Pitch)
                            : CommittedPinColumn(
                                entry.Slot, pin.GivenIndex, pin.AttackOrdinal, pin.Pitch);
                        if (col < 0) { skippedUnrealized++; continue; }
                        map[(entry.Slot, col)] =
                            (pin.SourceGiven, pin.StatementTone ? figureIndex : -1);
                    }
                }
            }
            // Emission transparency (2026-08-16, the seed-666 annotation
            // diagnosis): how many planned imitation tones reached a tag, and
            // why the rest did not — visible in the Inspector so a sparse
            // Data-tab theme count can be told apart from a tagging failure.
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"D124 statement tags: {map.Count} of {pinsPlanned} planned imitation tone(s) tagged"
                + (skippedAbandoned > 0 ? $"; {skippedAbandoned} in abandoned entries" : "")
                + (skippedUnrealized > 0 ? $"; {skippedUnrealized} not realized as planned" : "")
                + (skippedSourceless > 0 ? $"; {skippedSourceless} without a source tone" : "")
                + ".");
            // ISS-209 (2026-08-30): the abandonment ledger, one line, only
            // when something was actually lost — which entries died and at
            // which gate or death cause. The running "Imitation relief" and
            // "abandoned at its own pin" lines report every attempt's kills,
            // including the ones a later rebuild undid; this line reports
            // only what the emitted piece is missing.
            if (losses.Count > 0)
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Imitation entry losses: {losses.Count} entry/entries, {skippedAbandoned}"
                    + $" planned tone(s) — {string.Join(" · ", losses)}.");
            return map;
        }

        /// <summary>The committed column a DYNAMIC voice's (given, attack
        /// ordinal) pin landed on — read through the given note's decided
        /// figure and the figure table, exactly as
        /// <see cref="ResolveOrStoreDynamicPin"/> resolved it — or −1 when the
        /// given is removed, no figure was decided there, the ordinal does not
        /// exist in the figure, or the committed pitch is not the pinned one.
        /// Unlike <see cref="CommittedPinColumn"/>'s attack walk, the figure
        /// table never counts the phrase-breath columns that classify to the
        /// upcoming given note.</summary>
        private int CommittedDynamicPinColumn(int slot, int given, int ordinal, int pitch)
        {
            if (given < 0 || given >= _givenCount) return -1;
            if (_givenRemoved[slot] is { } removed && removed[given]) return -1;
            if (_figureOf[slot] is not { } figures || figures[given] is not { } figure)
                return -1;
            var attacks = _figureTable[given][(int)figure];
            if (attacks is null) return -1;
            int at = ordinal < 0 ? attacks.Length - 1 : ordinal;
            if (at < 0 || at >= attacks.Length) return -1;
            int col = attacks[at].Col;
            return _committed[slot][col] is int p && p == pitch ? col : -1;
        }

        /// <summary>The figure-vocabulary index of <paramref name="phrase"/>'s
        /// own soggetto, or −1 with no vocabulary or none admitted for the
        /// phrase (a statement then carries provenance but no figure tag). The
        /// statement states the PHRASE'S soggetto — the piece head figure is a
        /// different object and never substituted here.</summary>
        /// <summary>Ruling C106 first amendment, emission side: the identity of
        /// the point of imitation each emitted note belongs to — (slot, column)
        /// → the point, the entry's ordinal and count, its distance after the
        /// point's start, what became of the statement, whether it is the
        /// soggetto's first appearance in the piece, and the refusal that
        /// abandoned it. Every attack of the voice inside the entry's span of
        /// given notes is covered (the breath tones included), and the state is
        /// the entry's: Realized when every planned tone was committed at its
        /// planned pitch, Unrealized when the entry stands but some tone was
        /// not, Abandoned with the recorded reason. The soggetto's first
        /// appearance is the earliest-starting entry among every entry stating
        /// the same soggetto (the same soggetto contour; each point its own
        /// soggetto without a vocabulary), unless the given voice itself states
        /// that soggetto first (its given notes carry the soggetto tag). Built
        /// once per emission; no search decision reads it.</summary>
        private Dictionary<(int Slot, int Col), NoteRoles.ImitationEntryTag> BuildImitationEntryMap()
        {
            var map = new Dictionary<(int, int), NoteRoles.ImitationEntryTag>();
            if (_req.ImitationPlans is not { Count: > 0 } plans) return map;

            string SoggettoKey(int phrase)
            {
                int index = PhraseSoggettoIndex(phrase);
                return index >= 0 && _req.FigureVocabulary is { } vocabulary
                    ? "contour " + vocabulary.Figures[index].ContourText
                    : $"phrase {phrase}";
            }

            long EntryStart(Imitation.ImitationEntry entry)
            {
                long start = long.MaxValue;
                foreach (var b in entry.BreathTones) start = Math.Min(start, b.StartChronons);
                if (entry.EntryGivenIndex >= 0 && entry.EntryGivenIndex < _firstColumnOfGiven.Length)
                {
                    int col = _firstColumnOfGiven[entry.EntryGivenIndex];
                    if (col >= 0) start = Math.Min(start, _columns[col].Start);
                }
                return start == long.MaxValue ? -1 : start;
            }

            // The given voice states a soggetto first when its given notes at the
            // point's head carry the soggetto tag (the composer's leader tagging).
            bool GivenStatesFirst(Imitation.ImitationPlanEntry point)
            {
                var given = _req.FixedVoices.Count > 0 ? _req.FixedVoices[0].Events : null;
                if (given is null) return false;
                for (int g = point.FirstGivenIndex; g < given.Count && g < point.FirstGivenIndex + 2; g++)
                    if (g >= 0 && NoteRoles.CounterpointNoteRole.Read(given[g].Role) is { Figure: Figures.FigureKind.Soggetto })
                        return true;
                return false;
            }

            var firstOf = new Dictionary<string, (int Phrase, int Slot, long Start)>(StringComparer.Ordinal);
            foreach (var point in plans)
            {
                if (GivenStatesFirst(point)) continue;
                string key = SoggettoKey(point.Phrase);
                foreach (var entry in point.Entries)
                {
                    if (entry.Slot < 0 || entry.Slot >= _req.FreeSlots.Count) continue;
                    long start = EntryStart(entry);
                    if (start < 0) continue;
                    if (!firstOf.TryGetValue(key, out var held) || start < held.Start)
                        firstOf[key] = (point.Phrase, entry.Slot, start);
                }
            }

            foreach (var point in plans)
            {
                string key = SoggettoKey(point.Phrase);
                for (int ordinal = 0; ordinal < point.Entries.Count; ordinal++)
                {
                    var entry = point.Entries[ordinal];
                    int slot = entry.Slot;
                    if (slot < 0 || slot >= _req.FreeSlots.Count || _committed[slot] is null) continue;
                    int? abandonedIn = AbandonedPhraseOf(point, entry);
                    bool abandoned = abandonedIn is not null;
                    var refusal = abandonedIn is int lost
                        ? NoteRoles.RefusalCodes.FromAbandonReason(_entryAbandonWhy[slot][lost])
                        : NoteRoles.RefusalCode.None;
                    bool first = firstOf.TryGetValue(key, out var f)
                        && f.Phrase == point.Phrase && f.Slot == slot;
                    int distance = Math.Max(0, entry.EntryGivenIndex - point.FirstGivenIndex);

                    int lastGiven = entry.EntryGivenIndex;
                    foreach (var pin in entry.Pins)
                        if (pin.StatementTone || !entry.Pins.Any(p => p.StatementTone))
                            lastGiven = Math.Max(lastGiven, pin.GivenIndex);

                    // The state is the ENTRY's: realized when every planned tone
                    // (breath tones and pins alike) resolves to a committed column
                    // at its planned pitch — the same resolution the figure tags
                    // use — otherwise standing but not as planned.
                    var entryState = NoteRoles.ImitationEntryState.Realized;
                    if (abandoned) entryState = NoteRoles.ImitationEntryState.Abandoned;
                    else
                    {
                        foreach (var b in entry.BreathTones)
                        {
                            int bc = ColumnAt(b.StartChronons);
                            if (bc < 0 || !_startsHere[slot][bc] || _committed[slot][bc] != b.Pitch)
                            { entryState = NoteRoles.ImitationEntryState.Unrealized; break; }
                        }
                        if (entryState == NoteRoles.ImitationEntryState.Realized)
                            foreach (var pin in entry.Pins)
                            {
                                int pc = _dyn[slot]
                                    ? CommittedDynamicPinColumn(slot, pin.GivenIndex, pin.AttackOrdinal, pin.Pitch)
                                    : CommittedPinColumn(slot, pin.GivenIndex, pin.AttackOrdinal, pin.Pitch);
                                if (pc < 0) { entryState = NoteRoles.ImitationEntryState.Unrealized; break; }
                            }
                    }

                    for (int o = 0; o < _columns.Length; o++)
                    {
                        if (!_startsHere[slot][o] || _committed[slot][o] is null) continue;
                        int g = _columns[o].GivenIndex;
                        bool inSpan = g >= entry.EntryGivenIndex && g <= lastGiven;
                        if (!inSpan)
                        {
                            // A breath tone's injected column classifies to the
                            // upcoming given note already; a breath tone placed
                            // elsewhere is matched by its own start time.
                            bool breath = false;
                            foreach (var b in entry.BreathTones)
                                if (b.StartChronons == _columns[o].Start) { breath = true; break; }
                            if (!breath) continue;
                        }
                        map[(slot, o)] = new NoteRoles.ImitationEntryTag(
                            Point: point.Phrase + 1, Ordinal: ordinal, Count: point.Entries.Count,
                            Distance: distance, State: entryState, FirstAppearance: first,
                            PreStatement: entry.PreStatement, Refusal: refusal);
                    }
                }
            }
            return map;
        }

        /// <summary>The phrase an entry stands abandoned under, or null: its
        /// point's first phrase, or — ruling C109, a point spanning several
        /// phrases — the phrase its entry note lies in.</summary>
        private int? AbandonedPhraseOf(Imitation.ImitationPlanEntry point, Imitation.ImitationEntry entry)
        {
            if (entry.Slot < 0 || entry.Slot >= _entryAbandoned.Length) return null;
            // C203 first amendment: a statement's own number, where it has one.
            if (_req.SoggettoNotesKeptClear)
                return entry.EntryGivenIndex >= 0 && entry.EntryGivenIndex < _phraseOfGiven.Length
                    && _entryKeyOfGiven[entry.Slot][entry.EntryGivenIndex] is int number && EntryGivenUp(entry.Slot, number) ? number : null;
            if (point.Phrase >= 0 && point.Phrase < _phraseCount
                && _entryAbandoned[entry.Slot][point.Phrase])
                return point.Phrase;
            int own = entry.EntryGivenIndex >= 0 && entry.EntryGivenIndex < _phraseOfGiven.Length
                ? _phraseOfGiven[entry.EntryGivenIndex] : -1;
            if (own > point.Phrase && own < _phraseCount && _entryAbandoned[entry.Slot][own])
                return own;
            return null;
        }

        private int PhraseSoggettoIndex(int phrase)
        {
            if (_req.FigureVocabulary is not { } vocabulary) return -1;
            for (int i = 0; i < vocabulary.Figures.Count; i++)
                if (vocabulary.Figures[i].Kind == Figures.FigureKind.Soggetto
                    && vocabulary.Figures[i].Phrase == phrase)
                    return i;
            return -1;
        }

        /// <summary>The column starting exactly at <paramref name="start"/>,
        /// or −1 — binary search over the time-ordered column array (used at
        /// emission for breath tones, whose pins were laid at injected columns
        /// by start time).</summary>
        private int ColumnAt(long start)
        {
            int lo = 0, hi = _columns.Length - 1;
            while (lo <= hi)
            {
                int mid = lo + (hi - lo) / 2;
                long s = _columns[mid].Start;
                if (s == start) return mid;
                if (s < start) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
        }

        /// <summary>The committed column a (given, attack-ordinal) pin landed
        /// on — walking THIS voice's final attacks inside the given note, the
        /// same reading the pin resolution made — or −1 when the given is
        /// removed, the voice never attacks there, or the committed pitch is
        /// not the pinned one.</summary>
        private int CommittedPinColumn(int slot, int given, int ordinal, int pitch)
        {
            if (given < 0 || given >= _givenCount) return -1;
            // _givenRemoved is allocated for DYNAMIC (florid) slots only; a
            // static species voice has no removals and reads null here.
            if (_givenRemoved[slot] is { } removed && removed[given]) return -1;
            int first = _firstColumnOfGiven[given];
            int last = -1, seen = 0, hit = -1;
            for (int u = NextStartOf(slot, first - 1);
                 u < _columns.Length && _columns[u].GivenIndex == given;
                 u = NextStartOf(slot, u))
            {
                if (ordinal >= 0 && seen == ordinal) hit = u;
                last = u; seen++;
            }
            int col = ordinal < 0 ? last : hit;
            if (col < 0) return -1;
            return _committed[slot][col] is int p && p == pitch ? col : -1;
        }

        /// <summary>The emitted D124 identity of one committed note: the role
        /// record (captured device identity, realized cadence tag, and — Stage
        /// C — the figure tag of a realized statement tone) plus the
        /// provenance pair. Every engine-emitted note carries the Counterpoint
        /// vocabulary — an all-none payload still says "generator-written,
        /// judged consonant", which is a different fact from a user-drawn
        /// note's untagged state (the fourth amendment's writer classes).
        /// <para>Provenance (Stage C): a tone the imitation plan derived from
        /// given note g takes that given's OWN frozen-source index, with
        /// relation Identical at the chant's pitch and Transposed otherwise. A
        /// given voice carrying no source layer (a hand-shaped cantus) yields
        /// no provenance — there is no index space to point into.</para></summary>
        private (Models.NoteRoleRecord Role, Models.NoteProvenance Provenance,
                 Models.NoteAnnotationRecord? Annotation) EmittedIdentity(
            int v, int o,
            Dictionary<(int Slot, int Col), (Cadences.CadenceRole Role, Cadences.CadenceDevice Device, bool Closes)> cadenceTags,
            Dictionary<(int Slot, int Col), (int SourceGiven, int FigureIndex)> imitationTags,
            Dictionary<(int Slot, int Col), NoteRoles.ImitationEntryTag> entryTags,
            HashSet<(int Slot, int Col)> cadenceTritone)
        {
            NoteRoles.ImitationEntryTag? entryTag =
                entryTags.TryGetValue((v, o), out var foundEntry) ? foundEntry : null;
            Cadences.CadenceRole? cadence = null;
            var device = Cadences.CadenceDevice.None;
            bool closesTheCadence = false;
            if (cadenceTags.TryGetValue((v, o), out var tag))
            {
                cadence = tag.Role;
                device = tag.Device;
                closesTheCadence = tag.Closes;
            }

            Figures.FigureKind? figure = null;
            int figureIndex = 0;
            var provenance = Models.NoteProvenance.None;
            if (imitationTags.TryGetValue((v, o), out var imit))
            {
                if (imit.FigureIndex >= 0)
                {
                    figure = Figures.FigureKind.Soggetto;
                    figureIndex = imit.FigureIndex;
                }
                var givenEvents = _req.FixedVoices[0].Events;
                if (imit.SourceGiven >= 0 && imit.SourceGiven < givenEvents.Count)
                {
                    var given = givenEvents[imit.SourceGiven];
                    if (given.Provenance.HasSource)
                        provenance = new Models.NoteProvenance(
                            given.Provenance.SourceIndex,
                            _committed[v][o] == given.Pitch
                                ? Models.SourceRelationKind.Identical
                                : Models.SourceRelationKind.Transposed);
                }
            }

            // The device identity is re-derived HERE, against the COMMITTED
            // texture (2026-08-16, the seed-666 annotation diagnosis). The
            // placement-time capture in _deviceOf had two attribution faults:
            // it judged whatever subset of voices stood when THIS note was
            // placed, and it seated part-A charges — which name the PREVIOUS
            // note's device — on the note being analyzed, so passing tones
            // read "consonant" and their successors read "passing tone". The
            // grammar is re-asked here with the whole committed texture and
            // the correct attribution split: the note's own strike charges at
            // the note (EntryTreatment), the exit-revealed charges at its
            // next attack (ExitTreatment), written back to the note they
            // describe. _deviceOf still feeds the placement trace event and
            // nothing else.
            byte dissonance = 0;
            Models.NoteAnnotationRecord? annotation = null;
            if (_committed[v][o] is int pitch)
            {
                var view = CommittedView(v);
                var charges = CollectCharges(view, 0, o, pitch,
                    TreatmentAnalysisScope.EntryTreatment, new List<Models.NoteChargeEntry>(),
                    restruckPartnerIsSuspension: true);
                dissonance = DeviceIn(charges, out bool unlicensed);
                // C117 first amendment: no figure is named on a note that was consonant when it
                // was struck; the charges themselves stay in the record as the search made them.
                bool struckDissonant = DissonantWhenStruck(view, o, pitch);
                if (!struckDissonant) { dissonance = 0; unlicensed = false; }
                int next = NextStartOf(v, o);
                if (next < _columns.Length && _committed[v][next] is int nextPitch)
                {
                    var exitCharges = CollectCharges(view, 0, next, nextPitch,
                        TreatmentAnalysisScope.ExitTreatment, new List<Models.NoteChargeEntry>(), exitOf: o);
                    byte exitDevice = DeviceIn(exitCharges, out bool exitUnlicensed);
                    if (!struckDissonant) { exitDevice = 0; exitUnlicensed = false; }
                    if (exitUnlicensed) dissonance = exitDevice;
                    else if (!unlicensed && dissonance == 0) dissonance = exitDevice;
                    charges.AddRange(exitCharges);
                }
                // Ruling C117 (2026-11-05, bars 51-52 of seed 5433): the
                // suspension is written on the HELD note. Until now the device
                // went to the note being placed when the clash was judged —
                // the striker — and the suspended tone read "consonant".
                if (dissonance == 0 && !unlicensed)
                    dissonance = HeldSideDevice(v, o, pitch);
                // Ruling C156 eighth amendment: a note of the cadence's tritone says
                // so. The treatment grammar reads the tritone itself as a passing or
                // a neighbor tone (or as unlicensed), so the cadence's tritone stands
                // in place of those; a suspension or a consonant fourth the note
                // carries besides keeps its own name.
                if (cadenceTritone.Contains((v, o))
                    && (NoteRoles.DissonanceRole)dissonance is not (NoteRoles.DissonanceRole.Suspension76
                        or NoteRoles.DissonanceRole.Suspension43 or NoteRoles.DissonanceRole.Suspension23
                        or NoteRoles.DissonanceRole.Suspension98 or NoteRoles.DissonanceRole.ConsonantFourth))
                    dissonance = (byte)NoteRoles.DissonanceRole.CadentialTritone;

                // Ruling C50: the full annotation record — the whole decision
                // context, captured once at emission, never rewritten (third
                // amendment: asset-mode edits are transient; ISS-168 holds
                // the deployed-composition case).
                if (_req.CaptureAnnotations)
                {
                    var others = SoundingOthers(view, 0, o);
                    var vertical = new int[others.Count + 1];
                    vertical[0] = pitch;
                    for (int i = 0; i < others.Count; i++) vertical[i + 1] = others[i].Pitch;
                    int given = _columns[o].GivenIndex;
                    byte shape = given >= 0
                        && _figureOf[v] is { } figures
                        && given < figures.Length
                        && figures[given] is { } drawn
                            ? (byte)drawn : (byte)255;
                    annotation = new Models.NoteAnnotationRecord(
                        GeneratedPitch: pitch,
                        GeneratedStartChronons: _columns[o].Start,
                        GeneratedLengthChronons: SlotLength(v, o),
                        Binding: BindingOf(v, o, pitch),
                        ShapeDrawn: shape,
                        WrittenAgainstGiven: given,
                        TensionAtAdmission: _sonority.Tension(vertical),
                        TensionCeiling: _sonority.Limit,
                        Charges: charges);
                }
            }

            return (NoteRoles.CounterpointNoteRole.Make(
                        (NoteRoles.DissonanceRole)dissonance, cadence, device,
                        figure, figureIndex, closesTheCadence, entryTag),
                    provenance, annotation);
        }

        /// <summary>What fixed an emitted note's pitch. C50 fifth amendment (2026-12-15): only
        /// a plan that still STANDS at the end of the search is named. Until then every place a
        /// plan had once held a tone at read as fixed by it, the plans the search had given up
        /// included, so a note could read "pinned by the cadence plan" and take no part in any
        /// cadence. A note of a formula (C188) is named too; it read as chosen freely.</summary>
        private Models.NoteBindingKind BindingOf(int v, int o, int pitch)
        {
            if (PinActive(v, o, out int planned) && planned == pitch) return Models.NoteBindingKind.CadencePin;
            if (_requiredTones?[v] is { } spans)
            {
                long from = _columns[o].Start, to = from + SlotLength(v, o);
                foreach (var rt in spans)
                    if (rt.Start < to && rt.End > from && !_planAbandoned[v][rt.Zone] && ToneAllows(rt, pitch))
                        return Models.NoteBindingKind.CadenceFormula;
            }
            return ImitationPinActive(v, o, out int soggetto) && soggetto == pitch
                ? Models.NoteBindingKind.ImitationPin : Models.NoteBindingKind.FreeDraw;
        }

        /// <summary>The candidate's own-line facts at one decision (ruling
        /// C93, 2026-10-26): what the line rules read of THIS voice, with no
        /// partner. <see cref="PairContext"/> takes the voice's side of the
        /// pair from here, so the two readings cannot drift apart.</summary>
        private LineContext LineContextAt(PhaseState st, int local, int col, int pitch,
            bool dissonantWithASoundingVoice)
        {
            int slot = st.Voices[local];
            var (prevFree, prevPrev) = OwnPrevious(st, local, col);
            var c = _columns[col];
            int prevCol = PrevStartOf(slot, col);
            return new LineContext(
                CandidatePitch: pitch,
                PrevPitch: prevFree,
                PrevPrevPitch: prevPrev,
                Mode: _req.Mode,
                // C109: a voice singing through a close inside a point is
                // judged as in the middle of a phrase there.
                IsLast: c.IsPhraseLast && !SingsThroughClose(slot, c.Phrase),
                IsPenultimate: c.IsPhrasePenultimate && !SingsThroughClose(slot, c.Phrase),
                // The metric weight of THIS voice's slot (C10-2). At 1:1 every
                // slot is strong, which is the value passed unconditionally
                // before per-voice grids existed.
                IsStrongPosition: _slotIsStrong[slot][col],
                // Ruling D70 (ISS-127 fix (a)) refuses every dissonance license
                // in GENUINE first species — all its verticals are consonant.
                // It is asked of the candidate's own voice, so a voice writing a
                // finer species is judged by the ordinary grammar.
                IsFirstSpecies: _writesOneToOne[slot],
                // The florid grammar fields (2026-08-02): grid-supplied, so the
                // Jeppesen conditions (chains, preparation-vs-strike duration)
                // can fire; every caller without a grid leaves them null and is
                // byte-identical by construction.
                SubdivisionCount: _slotSubdivCount[slot][col] > 0 ? _slotSubdivCount[slot][col] : null,
                CandidateDurationChronons: SlotLength(slot, col),
                PrevOwnDurationChronons: prevCol >= 0 ? SlotLength(slot, prevCol) : null,
                // Cadence-role fields (C18.1/C18.2): the texture-wide bottom
                // register (not the pair-relative FreeIsUpper) and the tone
                // this phrase closes on.
                IsBottomRegister: _registerRank[slot] == MaxRegisterRank(),
                PhraseFinalPitch: _phraseFinalPitch[c.Phrase],
                // C19/C20: a plan-pinned tone — the ruleset's arrival charges
                // stand down where the plan takes responsibility for the close.
                CadencePlanned: PinActive(slot, col, out _),
                // C25 Phase 2: the style's melodic profile rides along so the
                // ruleset can price the bottom register's own interval budget.
                MelodicStyle: _req.MelodicProfile,
                DissonantWithASoundingVoice: dissonantWithASoundingVoice);
        }

        /// <summary>Probe (the C114 cost measurement, SOLO_PROBE_PREVREF=off):
        /// true = PairContext hands the grammar the partner's previous NOTE as
        /// the previous reference, as before C114 — the misread side. Per
        /// thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbePrevReferenceOff;

        /// <summary>Probe (C115's cost measurement, SOLO_PROBE_NEXTREF=off):
        /// true = PairContext hands the suspension lookahead the partner's
        /// next NOTE as the next reference, as before C115. Per thread; false
        /// in production.</summary>
        [ThreadStatic] internal static bool ProbeNextReferenceOff;

        /// <summary>Ruling C115: whether the candidate continues a crotchet
        /// run — its own note a crotchet or shorter abutting a previous note a
        /// crotchet or shorter that was itself entered by step from an abutting
        /// note, and the candidate a step on in that direction. The corpus
        /// probe's own reading (OffLineStrikeProbe, the continuation lines).</summary>
        /// <summary>Probe (2026-11-15; test program only): the amount subtracted from a
        /// candidate's ranking cost when it is a passing crotchet — see where it is read.
        /// Per thread; null in production.</summary>
        [ThreadStatic] internal static double? ProbeOffCrotchetPassingPreference;

        /// <summary>Probe (2026-11-15; test program only): true = a passing crotchet is not
        /// put to the whole-chord test at its placement. Per thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbePassingCrotchetPassesChordTest;

        /// <summary>A passing crotchet: a crotchet on the bar's second or fourth crotchet,
        /// a step from the voice's note before, dissonant with a note another voice HOLDS
        /// and with no note another voice strikes at the same moment.</summary>
        private bool IsPassingCrotchetCandidate(PhaseState st, int local, int col, int pitch)
        {
            int slot = st.Voices[local];
            if (!IsOffCrotchetStep(slot, col)) return false;
            int prevCol = PrevStartOf(slot, col);
            if (prevCol < 0 || st.Assignment[local][prevCol] is not int from || Math.Abs(pitch - from) is not (1 or 2))
                return false;
            var sounding = RentOthers();
            SoundingOthers(st, local, col, sounding);
            try
            {
                bool againstHeld = false;
                foreach (var o in sounding)
                {
                    if (!o.Judge || (Math.Abs(pitch - o.Pitch) % 12) is not (1 or 2 or 6 or 10 or 11)) continue;
                    if (o.AttacksHere) return false;
                    againstHeld = true;
                }
                return againstHeld;
            }
            finally { ReturnOthers(sounding); }
        }

        /// <summary>Probe (2026-11-15; test program only): the fate of each step at an
        /// off-crotchet decision — see where it is called. Per thread; null in production.</summary>
        [ThreadStatic] internal static Action<string>? ProbeOffCrotchetStep;

        /// <summary>The voice's note at this column is a crotchet or shorter, follows its
        /// note before with no rest between, and is struck on the second or fourth
        /// crotchet of the semibreve bar.</summary>
        private bool IsOffCrotchetStep(int slot, int col)
        {
            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            return SlotLength(slot, col) <= whole / 4 && ContiguousWithPrev(slot, col)
                && _columns[col].Start % (whole / 2) == whole / 4;
        }

        private bool ContinuesCrotchetRun(PhaseState st, int local, int col, int pitch)
        {
            int slot = st.Voices[local];
            long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
            if (SlotLength(slot, col) > crotchet || !ContiguousWithPrev(slot, col)) return false;
            int prev = PrevStartOf(slot, col);
            if (prev < 0 || SlotLength(slot, prev) > crotchet || !ContiguousWithPrev(slot, prev)) return false;
            int prevPrev = PrevStartOf(slot, prev);
            if (prevPrev < 0) return false;
            if (st.Assignment[local][prev] is not int p1 || st.Assignment[local][prevPrev] is not int p0) return false;
            int entry = p1 - p0, exit = pitch - p1;
            return Math.Abs(entry) is 1 or 2 && Math.Abs(exit) is 1 or 2 && Math.Sign(exit) == Math.Sign(entry);
        }

        /// <summary>Probe (2026-11-15; test program only): true = only a voice's FIRST note
        /// in a phrase's first given note is the phrase's opening for the pair rule; a
        /// note that follows another note of the voice inside that given note is not.
        /// (Every column of the first given note is the opening otherwise — under the
        /// bar clock, the phrase's whole first bar.) Per thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbeOpeningIsFirstNoteOnly;
        /// <summary>Probe (2026-11-15; test program only): see where it is read in
        /// PairContext. Per thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbePrevReferenceAtNoteEnd;

        /// <summary>Probe (2026-11-15; test program only): the price on the upper
        /// neighbour's return — see where it is read. Per thread; 0 in production.</summary>
        [ThreadStatic] internal static double ProbeUpperNeighbourPrice;
        /// <summary>Probe: the same price for the lower neighbour's return. Per thread.</summary>
        [ThreadStatic] internal static double ProbeLowerNeighbourPrice;
        /// <summary>Probe (2026-11-15; test program only): prices by kind of move — see
        /// where it is read. Per thread; null in production.</summary>
        [ThreadStatic] internal static (double Same, double Step, double Third, double Leap, double TurnBack)? ProbeMovePrices;
        /// <summary>Probe: the price of leaving a crotchet by the same note again or by a leap. Per thread.</summary>
        [ThreadStatic] internal static double ProbeLeaveCrotchetNotByStepPrice;
        /// <summary>Probe: the share of places with a surviving step where thirds and leaps are not offered. Per thread.</summary>
        [ThreadStatic] internal static double ProbeStepsOnlyShare;
        /// <summary>Probe (2026-11-19): see where it is read in the steps-only test. Per thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbeStepsOnlyConsonantOverHeld;
        /// <summary>Probe: the share of notes after a note held over a bar line where only the step down is offered. Per thread.</summary>
        [ThreadStatic] internal static double ProbeHeldStepDownOnlyShare;
        /// <summary>Probe: the share of bar starts with a surviving suspension-making pitch where only such are offered. Per thread.</summary>
        [ThreadStatic] internal static double ProbeSuspenderOnlyShare;
        private readonly HashSet<int> _suspenderScratch = new();
        /// <summary>Probe (2026-11-22, melody as source): the steps-down-only share of
        /// <see cref="ProbeHeldStepDownOnlyShare"/> for the LOWEST voice alone; null =
        /// the same share as the other voices. (Palestrina's lowest voice steps down from a
        /// note held over the bar's start 35% of the time, his upper voices 59%.) Per thread.</summary>
        [ThreadStatic] internal static double? ProbeHeldStepDownOnlyShareLowest;
        /// <summary>Probe (2026-11-22, melody as source): the share of bar starts, and of bar
        /// middles, where a note judged strong whose pitch is dissonant over the HELD lowest
        /// note is not offered while another pitch remains. (Palestrina's four-voice
        /// movements strike such a note 2.3 times per 1,000 notes on the bar's start and 2.7
        /// on its middle, crotchets apart; the melody-as-source pieces 11.1 and 10.8.) Per thread.</summary>
        [ThreadStatic] internal static double ProbeOverHeldLowestWithheldStart;
        [ThreadStatic] internal static double ProbeOverHeldLowestWithheldMiddle;
        /// <summary>Probe (2026-11-22, melody as source): the share of bar middles where a
        /// note judged strong whose pitch makes another voice's held note a suspension is
        /// not offered while another pitch remains. (A minim struck on the bar's middle is
        /// dissonant with a held note 4.9% of the time in Palestrina; the melody-as-source
        /// pieces 12.8%.) Per thread.</summary>
        [ThreadStatic] internal static double ProbeMiddleSuspenderWithheldShare;
        private readonly HashSet<int> _middleSuspenderScratch = new();
        /// <summary>Probe (2026-11-22, melody as source): the share of places with a surviving
        /// pitch that would be held over a line as a suspension against a voice already
        /// written, where only such pitches are offered — the suspender-only test of
        /// <see cref="ProbeSuspenderOnlyShare"/> from the held voice's side. Per thread.</summary>
        [ThreadStatic] internal static double ProbeHeldSuspenderOnlyShare;
        /// <summary>Probe (2026-11-22, melody as source): see where it is read in
        /// WillSuspendOverTheLine. Per thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbeNoteModeHeldSideSuspends;
        private readonly HashSet<int> _heldSuspenderScratch = new();
        /// <summary>Probe (2026-11-22, melody as source): the suspender-only share of
        /// <see cref="ProbeSuspenderOnlyShare"/> for a note of exactly a minim; null =
        /// the same share as longer notes. (Palestrina's minims on the bar's start are
        /// dissonant with a held note 14.4% of the time, his longer notes 34.3%.) Per thread.</summary>
        [ThreadStatic] internal static double? ProbeSuspenderOnlyMinimShare;
        /// <summary>Probe (2026-11-22, melody as source): in note-by-note writing, the
        /// factor on the weight of a length that carries the note over the bar line, for the
        /// lowest voice and for the other voices; 0 = 1. (Per 1,000 notes Palestrina's upper
        /// voices hold 122 notes over the bar's start and his lowest voice 34; the
        /// melody-as-source pieces 98 and 49.) Per thread.</summary>
        /// <summary>Probe (2026-11-22, melody as source): see where it is read. Per thread;
        /// false in production.</summary>
        [ThreadStatic] internal static bool ProbeInflectedReturnRefused;
        /// <summary>Probe (2026-11-22, melody as source): see where it is read. Per thread;
        /// 0 in production.</summary>
        [ThreadStatic] internal static double ProbeMiddleLongDissonantWithheldShare;
        /// <summary>Probe (2026-11-22, melody as source): see where they are read. Per thread;
        /// 0 in production.</summary>
        [ThreadStatic] internal static double ProbeStruckOverHeldStepDownOnlyShare;
        [ThreadStatic] internal static double ProbeHeldUnderStrikeNotDownWithheldShare;
        [ThreadStatic] internal static double ProbeHeldLowestUnderStrikeWithheldShare;
        [ThreadStatic] internal static double ProbeHeldThroughMiddleStrikeWithheldShare;
        /// <summary>Probe (2026-11-22, melody as source): in note-by-note writing, the factor
        /// on each length's weight by the voice's place in the texture — [top, inner,
        /// bottom], each six factors for the lengths of 1, 2, 3, 4, 6 and 8 crotchets; null
        /// = one table for every voice. Per thread.</summary>
        [ThreadStatic] internal static double[][]? ProbeNoteLengthFactorByVoice;
        /// <summary>Probe (2026-11-22, melody as source): added to the move prices of
        /// <see cref="ProbeMovePrices"/> by the voice's place in the texture — [top, inner,
        /// bottom], each four prices for the same note, a step, a third, a larger leap; null
        /// = the same prices for every voice. (Palestrina's bottom voice leaps 19.8% of the
        /// time and his top voice 5.8%.) Per thread.</summary>
        [ThreadStatic] internal static double[][]? ProbeMovePriceByVoice;
        [ThreadStatic] internal static double ProbeCrossingLengthFactorLowest;
        [ThreadStatic] internal static double ProbeCrossingLengthFactorUpper;
        /// <summary>Ruling C205: the factor on the weight of a length whose note would end where
        /// every other sounding voice strikes; 0 and 1 = none. Per thread.</summary>
        [ThreadStatic] internal static double ProbeAllStrikeLengthFactor;
        /// <summary>Probe (2026-11-19): see where it is read beside the suspender-only test. Per thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbeSuspenderUpperOnly;
        /// <summary>Probe: the share of crotchets on the bar's middle judged as weak notes (a dissonant one must pass). Per thread.</summary>
        [ThreadStatic] internal static double ProbeMiddleCrotchetWeakShare;
        /// <summary>Probe: the price the highest written voice pays for a pitch below a sounding given melody's note, and for that note itself. Per thread.</summary>
        [ThreadStatic] internal static double ProbeTopUnderGivenPrice;
        [ThreadStatic] internal static double ProbeTopOnGivenPrice;
        /// <summary>Probe: 0 = that price is charged where the note is struck; 1 = over the note's whole length, by share of its time; 2 = in full if at any time in it. Per thread.</summary>
        [ThreadStatic] internal static int ProbeTopGivenWholeNote;
        /// <summary>Probe: the share of places with no surviving step where a leap larger than a third is not offered. Per thread.</summary>
        [ThreadStatic] internal static double ProbeLeapWithheldShare;
        /// <summary>Probe: the share of places where the fourth note of a two-pitch rocking is not offered. Per thread.</summary>
        [ThreadStatic] internal static double ProbeRockingWithheldShare;
        /// <summary>Probe: the share of weak-crotchet places where only candidates with a consonant step onward are offered. Per thread.</summary>
        [ThreadStatic] internal static double ProbeOnwardOnlyShare;
        /// <summary>Probe: the share of weak-crotchet places with no passing crotchet where a dissonant step that could only turn back is not offered. Per thread.</summary>
        [ThreadStatic] internal static double ProbeNeighbourWithheldShare;
        /// <summary>Probe: the share of strong places with a longer note surviving where a crotchet is not offered. Per thread.</summary>
        [ThreadStatic] internal static double ProbeStrongCrotchetWithheldShare;
        /// <summary>Probe: the share of weak-crotchet places with a surviving passing crotchet where only such are offered. Per thread.</summary>
        [ThreadStatic] internal static double ProbePassingOnlyShare;
        /// <summary>Probe: of those places, the share where the same note again is not offered either. Per thread.</summary>
        [ThreadStatic] internal static double ProbeStepsOnlySameShare;
        /// <summary>Probe: the price of a weak crotchet with no consonant step onward. Per thread.</summary>
        [ThreadStatic] internal static double ProbeCrotchetNoOnwardStepPrice;
        /// <summary>Probe (2026-11-15; test program only): true = a short dissonant note
        /// followed by a rest in its own voice is refused. Per thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbeDissonanceBeforeRestRefused;

        /// <summary>Ruling C174 (2026-12-06, his audit of "Aeolian seed 1", bar 21: "a tone
        /// cluster of C, D, E. The C and E resolve stepwise to the D ... I think that's not
        /// right"): true = two voices do not step at one moment, one up and one down, onto
        /// the pitch name a third voice is holding. Palestrina: with the three tones inside
        /// one third, 1 in his 499 four-voice movements; an octave between them or not, 33
        /// (the program: 158 and 793 in 1,136 pieces). Per thread; false outside the
        /// technique that sets it.</summary>
        [ThreadStatic] internal static bool ProbeClosingOnHeldToneRefused;

        /// <summary>Ruling C175 (2026-12-06, his audit of "Ionian seed 1", bars 50 and 51:
        /// "The voices seem cut off rather than having finished"): true = the bar before a
        /// rest of whole bars is one note held to its end. Palestrina: before a rest of a
        /// minim or longer a voice's last note is a semibreve or longer in 96.8% of 13,664
        /// cases and never shorter than a minim (the program: a semibreve or longer in 17 to
        /// 23%, a crotchet in 2 to 4%). Per thread; false outside the technique that sets
        /// it.</summary>
        [ThreadStatic] internal static bool ProbeLastNoteBeforeRestWhole;

        /// <summary>Ruling C175, the second writing of a piece the search could not finish
        /// with the bar before each rest fixed as one note (set by the composer round that
        /// writing only): true = in a free bar the one held note is only preferred, at
        /// <see cref="LastNoteBeforeRestNotWholePrice"/>. Per thread.</summary>
        [ThreadStatic] internal static bool ProbeLastNoteBeforeRestPreferredOnly;

        /// <summary>Ruling C176 (2026-12-06, his audit of "Aeolian seed 1": "numerous slow
        /// passages where the harmonies are thin or absent"; an experiment on a switch):
        /// the price on a note that leaves three or more voices short of a complete triad
        /// (0 = off). Palestrina's four-voice movements sound a complete triad 50% of the
        /// time, the program's pieces 31%. Per thread.</summary>
        [ThreadStatic] internal static double ProbeIncompleteTriadPrice;

        /// <summary>The free voices that have no note yet at <paramref name="col"/> and do
        /// not rest there by plan: the voices still to take a tone at this moment.</summary>
        private int VoicesStillToSoundAt(PhaseState st, int local, int col)
        {
            int n = 0, g = _columns[col].GivenIndex;
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                if (v == st.Voices[local]) continue;
                int li = st.Voices.IndexOf(v);
                bool written = li >= 0
                    ? SoundingStartOf(v, col) is int at && at >= 0 && st.Assignment[li][at] is not null
                    : _committed[v] is not null;
                if (written) continue;
                if (_givenRemoved[v] is { } removed && g >= 0 && g < removed.Length && removed[g]) continue;
                n++;
            }
            return n;
        }

        /// <summary>Ruling C176: the price on a candidate whose tone, with the tones standing
        /// at this moment, belongs to one major or minor triad and leaves it incomplete:
        /// the whole price where the voices still to take a tone are fewer than the tones
        /// the triad lacks (three or more voices would sound fewer than three pitch names);
        /// half where three or more voices have their tones and the candidate adds no new
        /// one. Nothing where only two voices sound, and nothing for a dissonance (the
        /// treatment grammar's).</summary>
        private double IncompleteTriadPrice(PhaseState st, int local, int col, int pitch, List<Other> judged)
        {
            double price = ProbeIncompleteTriadPrice;
            if (price <= 0) return 0;
            int standing = 0, voices = 1;
            foreach (var o in judged)
            {
                standing |= 1 << (((o.Pitch % 12) + 12) % 12);
                voices++;
            }
            int own = 1 << (((pitch % 12) + 12) % 12);
            int all = standing | own;
            if (!Texture.ChordalBlockSonority.FitsOneTriad(all)) return 0;
            int lacking = 3 - System.Numerics.BitOperations.PopCount((uint)all);
            if (lacking <= 0) return 0;
            int toCome = VoicesStillToSoundAt(st, local, col);
            if (voices + toCome < 3) return 0;
            if (lacking > toCome) return price;
            return voices >= 3 && (standing & own) != 0 ? price / 2 : 0;
        }

        /// <summary>Ruling C178 (2026-12-07, his "the last notes of lines before a rest don't
        /// always sound like musically cogent places for the melody to stop"; an experiment
        /// on a switch): the price of one bit on the note a voice ends on before a rest of
        /// whole bars (0 = off). The bits are the table's (<see cref="ProbeLastNoteTable"/>).
        /// Per thread.</summary>
        [ThreadStatic] internal static double ProbeLastNotePricePerBit;

        /// <summary>Ruling C178: the bits charged on a voice's last note before a rest, fitted
        /// to Palestrina's four-voice movements of the piece's mode. Per thread; null = no
        /// price.</summary>
        [ThreadStatic] internal static LastNoteBeforeRestTable? ProbeLastNoteTable;

        /// <summary>Ruling C178: whether the note <paramref name="slot"/> strikes at
        /// <paramref name="col"/> is its last before a rest of whole bars: the voice's last
        /// attack in the bar before its removed given notes.</summary>
        private bool IsLastNoteBeforeRest(int slot, int col)
        {
            if (_lastBarBeforeRest?[slot] is not { } bars) return false;
            int g = _columns[col].GivenIndex;
            if (g < 0 || g >= bars.Length || !bars[g]) return false;
            int next = NextStartOf(slot, col);
            return !(next < _columns.Length && _columns[next].GivenIndex == g);
        }

        /// <summary>Ruling C178: the price on a candidate that is the voice's last note before
        /// a rest of whole bars, in bits of the table times the price of one bit: by its
        /// degree over the mode's final, by the move that reaches it, for standing a sixth
        /// over the lowest note sounding, and (a preference) for making a close with
        /// another voice, the two coming by step from opposite sides onto one pitch name.
        /// A candidate of ANOTHER voice pays, or is preferred, in the same two ways for
        /// what it makes of a voice's last note that begins at this moment: the sixth
        /// where the candidate goes under it as the lowest note, and the close.</summary>
        private double LastNoteBeforeRestPrice(
            int slot, int col, int pitch, int? ownPrev, List<Other> judged, PhaseState? st = null, int local = -1)
        {
            double perBit = ProbeLastNotePricePerBit;
            if (perBit <= 0 || _lastBarBeforeRest is null || ProbeLastNoteTable is not { } table) return 0;
            double bits = 0;
            if (IsLastNoteBeforeRest(slot, col))
            {
                int position = _registerRank[slot] == 0 ? 0 : _registerRank[slot] == MaxRegisterRank() ? 2 : 1;
                bits += OwnLastNoteBits(table, position, _req.Mode.Finalis, pitch, ownPrev, judged);
            }
            foreach (var o in judged)
                if (o.IsFree && o.AttacksHere && o.FreeSlotOrFixed != slot && IsLastNoteBeforeRest(o.FreeSlotOrFixed, col))
                    bits += BitsOnAnothersLastNote(table, pitch, ownPrev, o, judged);
            // The close offered: a voice not yet written ends its line at this moment (its
            // last bar before a rest begins here). A candidate that comes here by step can
            // be closed with when that voice is written: half the close's bits.
            if (table.CloseBits != 0 && st is not null && ownPrev is int cameFrom
                && pitch - cameFrom is 1 or 2 or -1 or -2
                && _columns[col].GivenIndex is >= 0 and int barOfThis && CrotchetPlaceOf(col) == 0)
                for (int v = 0; v < _lastBarBeforeRest.Length; v++)
                {
                    if (v == slot || _lastBarBeforeRest[v] is not { } theirs || barOfThis >= theirs.Length || !theirs[barOfThis]) continue;
                    if (_committed[v] is not null || st.Voices.IndexOf(v) >= 0) continue;
                    bits += table.CloseBits / 2;
                    break;
                }
            int ownNext = NextStartOf(slot, col);
            if (ownNext >= _columns.Length) return perBit * bits;
            // The sixth under a held note: a voice already written begins its last note
            // before a rest while this note still sounds. Where this note lies under
            // every note sounding and that last note would stand a sixth over it, the
            // sixth's bits, as if the two began together.
            if (table.SixthOverLowestBits != 0)
            {
                bool underAll = true;
                foreach (var o in judged)
                    if (o.Pitch <= pitch) { underAll = false; break; }
                if (underAll)
                    foreach (var o in judged)
                    {
                        if (!o.IsFree || o.FreeSlotOrFixed == slot || o.Next is not int ending) continue;
                        if (ending <= pitch || (ending - pitch) % 12 is not (8 or 9)) continue;
                        int theirNext = NextStartOf(o.FreeSlotOrFixed, col);
                        if (theirNext >= ownNext || !IsLastNoteBeforeRest(o.FreeSlotOrFixed, theirNext)) continue;
                        bits += table.SixthOverLowestBits;
                        break;
                    }
            }
            // The last note prepared: this note is the voice's last but one before the
            // rest. It pays the bits of the best last note it can go on to among those the
            // voices already written leave it (its degree, the move from here, the sixth,
            // a close with one of them), so that it stands where a good ending can follow.
            bool ownLastNext = IsLastNoteBeforeRest(slot, ownNext);
            bool lookedAhead = false;
            if (ownLastNext)
            {
                int position = _registerRank[slot] == 0 ? 0 : _registerRank[slot] == MaxRegisterRank() ? 2 : 1;
                lookedAhead = st is not null && local >= 0;
                bits += lookedAhead
                    ? BestAdmittedLastNoteBitsFrom(st!, local, table, position, pitch, ownNext)
                    : BestLastNoteBitsFrom(table, position, _req.Mode, pitch);
            }
            // The close prepared: this note ends where a voice's last note before a rest
            // begins, and a voice already written steps onto its note at that moment. A
            // candidate a step from that note's pitch name on the other side can close
            // with it. (This voice's own ending is counted above where the search state
            // is known.)
            if (table.CloseBits != 0 && !lookedAhead)
                foreach (var o in judged)
                {
                    if (!o.IsFree || o.FreeSlotOrFixed == slot || o.Next is not int arrival) continue;
                    if (NextStartOf(o.FreeSlotOrFixed, col) != ownNext) continue;
                    if (!ownLastNext && !IsLastNoteBeforeRest(o.FreeSlotOrFixed, ownNext)) continue;
                    if (ReadyToClose(pitch, o.Pitch, arrival))
                    {
                        bits += table.CloseBits;
                        break;
                    }
                }
            return perBit * bits;
        }

        /// <summary>Ruling C178: the fewest bits of a last note the voice can go on to from
        /// <paramref name="pitch"/> at column <paramref name="next"/>, among the tones of the
        /// mode in the voice's range that sound no dissonance (a second, a seventh, a
        /// tritone, a fourth over the lowest note) against the notes the voices already
        /// written sound at that bar's start and at its middle. Each such tone is charged
        /// as the last note itself would be (<see cref="OwnLastNoteBits"/>). Where the
        /// voices written leave no such tone, every tone of the mode is counted
        /// (<see cref="BestLastNoteBitsFrom"/>).</summary>
        private double BestAdmittedLastNoteBitsFrom(
            PhaseState st, int local, LastNoteBeforeRestTable table, int position, int pitch, int next)
        {
            int slot = st.Voices[local];
            var window = _req.FreeSlots[slot].Window;
            int middle = ColumnAt(_columns[next].Start + (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2);
            var there = RentOthers();
            var after = RentOthers();
            var judgedThere = RentOthers();
            try
            {
                SoundingOthers(st, local, next, there);
                if (middle >= 0) SoundingOthers(st, local, middle, after);
                int lowestOther = int.MaxValue;
                foreach (var o in there)
                    if (o.Judge) { judgedThere.Add(o); lowestOther = Math.Min(lowestOther, o.Pitch); }
                static bool Clash(int a, int b) => (Math.Abs(a - b) % 12) is 1 or 2 or 6 or 10 or 11;
                double best = double.MaxValue;
                for (int move = -12; move <= 12; move++)
                {
                    int to = pitch + move;
                    if (!_req.Mode.IsInMode(to) || to < window.Lowest || to > window.Highest) continue;
                    bool refused = false;
                    foreach (var o in judgedThere)
                    {
                        if (Clash(to, o.Pitch)) { refused = true; break; }
                        // A fourth is a dissonance over the lowest note sounding.
                        int low = Math.Min(to, o.Pitch), high = Math.Max(to, o.Pitch);
                        if ((high - low) % 12 == 5 && low <= Math.Min(to, lowestOther)) { refused = true; break; }
                    }
                    if (!refused)
                        foreach (var o in after)
                            if (o.Judge && Clash(to, o.Pitch)) { refused = true; break; }
                    if (refused) continue;
                    double bits = OwnLastNoteBits(table, position, _req.Mode.Finalis, to, pitch, judgedThere);
                    if (bits < best) best = bits;
                }
                return best == double.MaxValue ? BestLastNoteBitsFrom(table, position, _req.Mode, pitch) : best;
            }
            finally { ReturnOthers(judgedThere); ReturnOthers(after); ReturnOthers(there); }
        }

        /// <summary>Ruling C178: the fewest bits a last note can cost that the voice goes on to
        /// from <paramref name="pitch"/>: over every tone of the mode within an octave, its
        /// degree's bits and the bits of the move from here. Charged on the voice's last
        /// note but one, so that the search places it where a good ending can follow.</summary>
        internal static double BestLastNoteBitsFrom(LastNoteBeforeRestTable table, int position, ModeContext mode, int pitch)
        {
            double best = double.MaxValue;
            for (int move = -12; move <= 12; move++)
            {
                int to = pitch + move;
                if (!mode.IsInMode(to)) continue;
                double bits = table.DegreeBits[LastNoteBeforeRestTable.DegreeIndex(to - mode.Finalis)]
                    + table.ApproachBits[position][LastNoteBeforeRestTable.MoveIndex(move)];
                if (bits < best) best = bits;
            }
            return best == double.MaxValue ? 0 : best;
        }

        /// <summary>Ruling C178: whether a voice on <paramref name="pitch"/> can close with a
        /// voice that steps from <paramref name="otherFrom"/> onto <paramref name="otherTo"/>:
        /// it stands a step from that note's pitch name on the other side, so that a step
        /// the opposite way brings it onto the same pitch name.</summary>
        internal static bool ReadyToClose(int pitch, int otherFrom, int otherTo)
        {
            int move = otherTo - otherFrom;
            if (move is not (1 or 2 or -1 or -2)) return false;
            // The other voice falls: this one must rise a step onto the pitch name; and the reverse.
            int gap = move < 0 ? ((otherTo - pitch) % 12 + 12) % 12 : ((pitch - otherTo) % 12 + 12) % 12;
            return gap is 1 or 2;
        }

        /// <summary>Ruling C178: whether two voices come onto one pitch name at one moment by
        /// step from opposite sides (the two-voice close): <paramref name="pitch"/> from
        /// <paramref name="prev"/>, and the other voice striking its note there.</summary>
        internal static bool MakeAClose(int pitch, int? prev, Other other)
        {
            static bool Step(int d) => d is 1 or 2 or -1 or -2;
            return prev is int from && other.AttacksHere && other.Prev is int oFrom
                && Step(pitch - from) && Step(other.Pitch - oFrom)
                && Math.Sign(pitch - from) != Math.Sign(other.Pitch - oFrom)
                && ((other.Pitch - pitch) % 12 + 12) % 12 == 0;
        }

        /// <summary>Ruling C178: the table's bits on a candidate that is its own voice's last
        /// note before a rest: its degree over the final, the move that reaches it (none
        /// where the voice has no note before), a sixth over the lowest note sounding, and
        /// the close it makes with another voice. <paramref name="position"/>: 0 the top
        /// voice, 1 an inner voice, 2 the lowest.</summary>
        internal static double OwnLastNoteBits(
            LastNoteBeforeRestTable table, int position, int final, int pitch, int? ownPrev, List<Other> judged)
        {
            double bits = table.DegreeBits[LastNoteBeforeRestTable.DegreeIndex(pitch - final)];
            if (ownPrev is int from)
                bits += table.ApproachBits[position][LastNoteBeforeRestTable.MoveIndex(pitch - from)];
            int lowest = pitch;
            foreach (var o in judged)
                if (o.Pitch < lowest) lowest = o.Pitch;
            if ((pitch - lowest) % 12 is 8 or 9) bits += table.SixthOverLowestBits;
            foreach (var o in judged)
                if (MakeAClose(pitch, ownPrev, o))
                {
                    bits += table.CloseBits;
                    break;
                }
            return bits;
        }

        /// <summary>Ruling C178: the table's bits on a candidate of another voice for what it
        /// makes of <paramref name="last"/>, a voice's last note before a rest that begins
        /// at this moment: the sixth, where the candidate goes under every note sounding
        /// and that last note then stands a sixth over it; and the close.</summary>
        internal static double BitsOnAnothersLastNote(
            LastNoteBeforeRestTable table, int pitch, int? ownPrev, Other last, List<Other> judged)
        {
            double bits = 0;
            bool lowest = true;
            foreach (var o in judged)
                if (o.Pitch <= pitch) { lowest = false; break; }
            if (lowest && (last.Pitch - pitch) % 12 is 8 or 9) bits += table.SixthOverLowestBits;
            if (MakeAClose(pitch, ownPrev, last)) bits += table.CloseBits;
            return bits;
        }

        /// <summary>Ruling C174, judged where the candidate ARRIVES: it comes by step from its
        /// own previous note, another voice arrives at this moment by step the other way on
        /// the same pitch name, and a third voice holds that pitch name through, or strikes
        /// the note it already had once more (first amendment).</summary>
        internal static bool ClosesOnAHeldTone(int pitch, int? ownPrev, List<Other> others)
        {
            if (ownPrev is not int from) return false;
            int d = pitch - from;
            if (d is not (1 or 2 or -1 or -2)) return false;
            bool held = false, partner = false;
            foreach (var o in others)
            {
                if (((o.Pitch - pitch) % 12 + 12) % 12 != 0) continue;
                if (!o.AttacksHere) { held = true; continue; }
                if (o.Prev is not int oFrom) continue;
                int od = o.Pitch - oFrom;
                if (od == 0) held = true;
                else if (od is 1 or 2 or -1 or -2 && Math.Sign(od) != Math.Sign(d)) partner = true;
            }
            return held && partner;
        }

        /// <summary>Ruling C174 first amendment, judged where the candidate is the tone
        /// STRUCK AGAIN: it repeats its own previous note, and at this moment two other
        /// voices arrive on its pitch name by step, one from below and one from above.</summary>
        internal static bool StrikesAgainWhereTwoClose(int pitch, int? ownPrev, List<Other> others)
        {
            if (ownPrev != pitch) return false;
            bool up = false, down = false;
            foreach (var o in others)
            {
                if (!o.AttacksHere || o.Prev is not int from) continue;
                if (((o.Pitch - pitch) % 12 + 12) % 12 != 0) continue;
                int d = o.Pitch - from;
                if (d is 1 or 2) up = true;
                else if (d is -1 or -2) down = true;
            }
            return up && down;
        }

        /// <summary>Ruling C174, judged where the candidate is the tone HELD: the pitch names
        /// (one bit each) onto which two other voices, already written, step from both sides
        /// at one moment after the start and before the end of the note this voice strikes
        /// at <paramref name="col"/>.</summary>
        private int ClosedUponInside(PhaseState st, int local, int col)
        {
            int slot = st.Voices[local];
            long end = _columns[col].Start + SlotLength(slot, col);
            int mask = 0;
            List<Other>? scratch = null;
            for (int c = col + 1; c < _columns.Length && _columns[c].Start < end; c++)
            {
                scratch ??= RentOthers();
                SoundingOthers(st, local, c, scratch);
                int up = 0, down = 0;
                foreach (var o in scratch)
                {
                    if (!o.AttacksHere || o.Prev is not int from) continue;
                    int d = o.Pitch - from;
                    int bit = 1 << (((o.Pitch % 12) + 12) % 12);
                    if (d is 1 or 2) up |= bit;
                    else if (d is -1 or -2) down |= bit;
                }
                mask |= up & down;
            }
            if (scratch is not null) ReturnOthers(scratch);
            return mask;
        }

        /// <summary>Whether the voice's note at <paramref name="col"/> is followed by a
        /// rest: no attack of the voice stands at its end, and the next given note does
        /// not follow at once or is one the voice does not sing.</summary>
        private bool RestFollows(int slot, int col)
        {
            long end = _columns[col].Start + SlotLength(slot, col);
            int next = NextStartOf(slot, col);
            if (next < _columns.Length && _columns[next].Start == end) return false;
            int g = _columns[col].GivenIndex;
            if (end < _givenEnd[g]) return true;          // stops inside its given note
            if (g + 1 >= _givenCount || !_givenAbuts[g]) return true;
            return _dyn[slot] && _givenRemoved[slot][g + 1];
        }

        /// <summary>Whether the step of the mode on from <paramref name="pitch"/> in
        /// <paramref name="direction"/>, at the crotchet after <paramref name="col"/>, lies
        /// in the voice's window and is not dissonant with any note another voice holds
        /// through that crotchet (what is not yet written there is not judged).</summary>
        private bool OnwardStepLands(PhaseState st, int local, int col, int pitch, int direction, bool judgeStrikes = false)
        {
            if (direction == 0) return false;
            int beyond = ColumnAt(_columns[col].Start + (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);
            if (beyond < 0) return false;
            int r = pitch + direction;
            if (!_req.Mode.IsInMode(r)) r += direction;
            var window = _req.FreeSlots[st.Voices[local]].Window;
            if (!_req.Mode.IsInMode(r) || r < window.Lowest || r > window.Highest) return false;
            var after = RentOthers();
            try
            {
                SoundingOthers(st, local, beyond, after);
                foreach (var o in after)
                    if (o.Judge && (judgeStrikes || !o.AttacksHere) && (Math.Abs(r - o.Pitch) % 12) is 1 or 2 or 6 or 10 or 11) return false;
                return true;
            }
            finally { ReturnOthers(after); }
        }

        /// <summary>Probe (2026-11-15; test program only): see where it is read. Per
        /// thread; 0 in production.</summary>
        [ThreadStatic] internal static double ProbeHeldPassingPreference;
        /// <summary>Probe (2026-11-15; test program only): the price on a fourth note that
        /// continues a rocking between two pitches (A B A B). Read inside the move prices.</summary>
        [ThreadStatic] internal static double ProbeRockingPrice;
        /// <summary>Probe: the holder's price for making a written lower neighbour dissonant.</summary>
        [ThreadStatic] internal static double ProbeHeldLowerNeighbourPrice;
        /// <summary>Probe (2026-11-15; test program only): prices on reaching a crotchet on
        /// the bar's second or fourth crotchet by the same note again, or by a leap (a
        /// third or more). Read inside the move prices. Per thread; null in production.</summary>
        [ThreadStatic] internal static (double Same, double Leap)? ProbeWeakCrotchetMovePrices;

        /// <summary>How many crotchets already written by other voices — struck on the
        /// bar's second or fourth crotchet while the candidate note at <paramref name="col"/>
        /// sounds, reached by step and left by step in the same direction — are dissonant
        /// with <paramref name="pitch"/>.</summary>
        private int WrittenPassingCrotchetsAgainst(PhaseState st, int local, int col, int pitch)
        {
            int slot = st.Voices[local];
            long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
            long end = _columns[col].Start + SlotLength(slot, col);
            int count = 0;
            for (int u = col + 1; u < _columns.Length && _columns[u].Start < end; u++)
                count += WrittenPassingCrotchetsAt(st, slot, u, pitch);
            return count;
        }

        /// <summary>The same count at one column.</summary>
        private int WrittenPassingCrotchetsAt(PhaseState st, int slot, int u, int pitch, bool lowerNeighbour = false)
        {
            long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
            int count = 0;
            {
                if (_columns[u].Start % (2 * crotchet) != crotchet) return 0;
                for (int f = 0; f < _req.FixedVoices.Count; f++)
                {
                    var fixedVoice = _req.FixedVoices[f];
                    if (!fixedVoice.Sounding || !fixedVoice.JudgePairwise || !_fixedAttacksHere[f][u]
                        || _fixedPitch[f][u] is not int struck) continue;
                    long fixedEnd = FixedNoteEnd(f, u);
                    if (fixedEnd == long.MaxValue || fixedEnd - _columns[u].Start > crotchet) continue;
                    if (u == 0 || _fixedPitch[f][u - 1] is null) continue;
                    if (_fixedPrevPitch[f][u] is not int before || _fixedNextPitch[f][u] is not int after) continue;
                    if (Shape(before, struck, after) && Clashes(pitch, struck)) count++;
                }
                for (int v = 0; v < _req.FreeSlots.Count; v++)
                {
                    if (v == slot || !_startsHere[v][u] || StandingPitch(st, v, u) is not int struck) continue;
                    if (SlotLength(v, u) > crotchet || !ContiguousWithPrev(v, u)) continue;
                    int prev = PrevStartOf(v, u), next = NextStartOf(v, u);
                    if (prev < 0 || next >= _columns.Length || _columns[next].Start != _columns[u].Start + crotchet) continue;
                    if (StandingPitch(st, v, prev) is not int before || StandingPitch(st, v, next) is not int after) continue;
                    if (Shape(before, struck, after) && Clashes(pitch, struck)) count++;
                }
            }
            return count;

            bool Shape(int before, int struck, int after)
                => lowerNeighbour
                    ? (before - struck) is 1 or 2 && (after - struck) is 1 or 2
                    : PassesThrough(before, struck, after);
            static bool PassesThrough(int before, int struck, int after)
                => Math.Abs(struck - before) is 1 or 2 && Math.Abs(after - struck) is 1 or 2
                   && Math.Sign(struck - before) == Math.Sign(after - struck);
            static bool Clashes(int a, int b) => (Math.Abs(a - b) % 12) is 1 or 2 or 6 or 10 or 11;
        }

        /// <summary>Ruling C131 (test switch): true = a tone sounding against its other form
        /// in another voice is refused. Per thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbeInflectionClashRefused;

        /// <summary>Ruling C181 (2026-12-11), an experiment, 0 as shipped: the share of the
        /// decisions at which a written note is refused where it is the natural form of a
        /// sharpened note that another voice strikes while it sounds or within a semibreve
        /// after it ends (an F against an F sharp struck within the semibreve after it) —
        /// a sharpened note written already, a planned tone of a cadence not yet written, or
        /// a note of the given melody. A planned tone is never refused so. Palestrina: the
        /// natural form sounds in another voice within the semibreve before 5.8% of his
        /// sharpened notes, the program's 17.9%. Per thread; set by the technique.</summary>
        [ThreadStatic] internal static double ProbeNaturalBeforeSharpenedWithheldShare;

        /// <summary>Test tap (C181): a moving approach that was refused and moved on —
        /// (whether it is the approach to a sharpened note, whether its place is now left
        /// free, the refusals of the tone given up).</summary>
        [ThreadStatic] internal static Action<bool, bool, string>? ProbeSharpenedApproachMoved;
        /// <summary>Test tap (ruling C188): a yielding plan part (a cadence formula's) given up:
        /// where, in which voice, and what refused its note. Per thread.</summary>
        [ThreadStatic] internal static Action<string>? ProbeFormulaPinRefusals;
        /// <summary>Test tap (ruling C188): every refused arrival at a note of a cadence
        /// formula, described (place in the bar, length, the move onto it, the other
        /// voices' notes against it).</summary>
        [ThreadStatic] internal static Action<string>? ProbeFormulaPinDetail;

        /// <summary>Ruling C181: the refusal's name where <paramref name="pitch"/>, written at
        /// <paramref name="col"/> for <paramref name="length"/>, is the natural form of a
        /// sharpened note another voice strikes from the note's start to a semibreve after
        /// its end; null where none is.</summary>
        private string? NaturalBeforeSharpened(PhaseState st, int local, int col, int pitch, long length)
        {
            int slot = st.Voices[local];
            int pc = ((pitch % 12) + 12) % 12;
            int sharpPc = (pc + 1) % 12;
            // The candidate a natural form, the tone above it a raised form this piece sounds.
            if (!_chromaticPairLows.Contains(pc) || !_req.Mode.IsInMode(pitch) || _req.Mode.IsInMode(pitch + 1))
                return null;
            if (((uint)(slot * 15485863 + col * 32452843 + 181) % 1000) >= ProbeNaturalBeforeSharpenedWithheldShare * 1000)
                return null;
            const long semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            long from = _columns[col].Start;
            long until = from + length + semibreve;
            static int Pc(int p) => ((p % 12) + 12) % 12;
            // Written notes: the given melody's, the voices written before, this phase's
            // voices as far as they are written.
            for (int u = col; u < _columns.Length && _columns[u].Start < until; u++)
            {
                for (int f = 0; f < _req.FixedVoices.Count; f++)
                    if (_req.FixedVoices[f].Sounding && _fixedAttacksHere[f][u]
                        && _fixedPitch[f][u] is int fp && Pc(fp) == sharpPc)
                        return "natural-before-sharpened";
                for (int v = 0; v < _req.FreeSlots.Count; v++)
                {
                    if (v == slot) continue;
                    int li = st.Voices.IndexOf(v);
                    if (li >= 0 ? st.Frontier[li] <= u : _committed[v] is null) continue;
                    if (SoundingStartOf(v, u) != u) continue;
                    int? p = li >= 0 ? st.Assignment[li][u] : _committed[v]![u];
                    if (p is int sp && Pc(sp) == sharpPc && !_req.Mode.IsInMode(sp))
                        return "natural-before-sharpened";
                }
            }
            // Planned tones of cadences not written yet (their own half bar where known, else
            // their bar).
            for (int fv = 0; fv < _req.FreeSlots.Count; fv++)
            {
                if (fv == slot || _committed[fv] is not null) continue;
                var spans = _futureCadencePinSpans[fv];
                for (int s = 0; s < spans.Length; s++)
                {
                    var sp = spans[s];
                    if (sp.Start >= until) break;
                    if (sp.End <= from || Pc(sp.Pitch) != sharpPc || _req.Mode.IsInMode(sp.Pitch)) continue;
                    if (sp.Phrase >= 0 && sp.Phrase < _planAbandoned[fv].Length && _planAbandoned[fv][sp.Phrase]) continue;
                    return "natural-before-sharpened";
                }
            }
            return null;
        }
        /// <summary>Ruling C132 (test switch): true = the two lowest notes sounding may not
        /// stand a second (one or two semitones) or a tritone (in any octave) apart. Per
        /// thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbeLowPairRefused;

        /// <summary>Ruling C141 (test switch): true = the augmented fifth between voices is
        /// not refused, as before the ruling. False in production.</summary>
        internal static bool ProbeAugmentedFifthAllowed;

        /// <summary>Ruling C141 (2026-11-18): <paramref name="raised"/> is a sharpened tone
        /// outside the mode (C sharp, F sharp, G sharp: the raised leading tones) and
        /// <paramref name="other"/>, a tone of the mode, lies an augmented fifth below it
        /// or a diminished fourth above it in any octave (C sharp with F, F sharp with
        /// B flat, G sharp with C). By semitones the pair reads as a minor sixth or a
        /// major third; by spelling it is neither, and with the third between them it
        /// makes the augmented triad.</summary>
        /// <remarks>Ruling C141 first amendment (2026-12-03): with <paramref name="below"/>
        /// 3 the same is asked of the tone an augmented SECOND below the raised tone (a
        /// diminished seventh above it): C sharp with B flat, F sharp with E flat, G sharp
        /// with F. By semitones that pair reads as a minor third or a major sixth. In
        /// Palestrina's four-voice movements on the untransposed finals 3 of 3,099 raised
        /// notes sound with it (25 with the augmented fifth).</remarks>
        private bool RaisedOver(int raised, int other, int below = 8)
        {
            int rpc = ((raised % 12) + 12) % 12;
            if (rpc is not (1 or 6 or 8)) return false;
            if ((((rpc - other) % 12) + 12) % 12 != below) return false;
            return !_req.Mode.IsInMode(raised) && _req.Mode.IsInMode(other);
        }

        /// <summary>Ruling C141 first amendment (test switch): true = the augmented second
        /// between voices is not refused, as before the amendment. False in production.</summary>
        internal static bool ProbeAugmentedSecondAllowed;

        // ── Ruling C157 (2026-11-28, ISS-264): parallel octaves, unisons and fifths refused ──

        /// <summary>The style's "Parallel fifths and octaves only as the last choice"
        /// (SonorityProfile): a note that would move with another voice's note in parallel
        /// fifths, octaves or unisons is treated by <see cref="ParallelPerfectPolicy"/>.
        /// False = such motion is a price in the ranking only (<see cref="ModalRuleset"/>),
        /// as before the ruling. The two are set together; they are two so that the test
        /// program can measure one kind without the other.</summary>
        private bool _parallelFifthsRefused, _parallelOctavesRefused;

        /// <summary>The refusal's name in the search's counts and reports.</summary>
        internal const string ParallelPerfectRefusal = "parallel-perfect";

        /// <summary>Counted once for each decision where notes in parallel perfect motion
        /// were the only notes that passed every other rule, and so were its candidates.</summary>
        internal const string ParallelPerfectTakenAsTheOnlyWay = "parallel-perfect-only-way";

        /// <summary>How a note in parallel perfect motion is treated where the style
        /// refuses the rule. Measured 2026-11-28 (first writing technique, 60 seconds a
        /// piece): Refused, 6 pieces of 240 are written; OnlyWhereNothingElseSurvives, 5 of
        /// 80; LastInTheRanking, 71 of 80 (88 in 100, as before the ruling). The cause: the
        /// written voices move in crotchets with the chant, a voice has one note to choose
        /// from at nearly half of its decisions and four at most at nearly all, and where
        /// such a note is no candidate the search finds no way through.</summary>
        internal enum ParallelPerfectPolicy
        {
            /// <summary>Refused where any other note passes every other rule; the
            /// decision's candidates where none does.</summary>
            OnlyWhereNothingElseSurvives,
            /// <summary>A candidate, ranked behind every note that is not in such motion.</summary>
            LastInTheRanking,
            /// <summary>Never a candidate.</summary>
            Refused,
        }

        /// <summary>The policy in force.</summary>
        internal const ParallelPerfectPolicy BuiltParallelPerfectPolicy = ParallelPerfectPolicy.LastInTheRanking;

        /// <summary>Test switch (the measuring program only): another policy than the
        /// built one. Null in production.</summary>
        internal static ParallelPerfectPolicy? ProbeParallelPerfectPolicy;

        private ParallelPerfectPolicy _parallelPolicy = BuiltParallelPerfectPolicy;

        /// <summary>Under LastInTheRanking, added to the rank of a note in parallel perfect
        /// motion: more than every other charge together can reach.</summary>
        private const double ParallelPerfectLastPrice = 1e6;

        /// <summary>The notes of one decision set aside for parallel perfect motion.</summary>
        private readonly List<(int Pitch, double Rank)> _parallelHeldScratch = new();

        /// <summary>Under OnlyWhereNothingElseSurvives: how many times a place (voice,
        /// column) at which only notes in parallel perfect motion survive is first
        /// treated as a dead end, so that the search goes back and writes the notes
        /// before it another way, before such a note is taken there. 0 = taken at once.</summary>
        internal const int BuiltParallelPerfectSendBacks = 0;

        /// <summary>Test switch (the measuring program only): another count than the
        /// built one. Negative = the built one.</summary>
        internal static int ProbeParallelPerfectSendBacks = -1;

        private int _parallelSendBacks = BuiltParallelPerfectSendBacks;

        /// <summary>Whether a tone that a cadence plan fixes, and a tone that an imitation
        /// entry fixes, is refused when it stands in parallel perfect motion (the plan or
        /// the entry is then given up after its failures, as for any refused planned tone).
        /// False = such a tone is taken, being its decision's only candidate.</summary>
        internal const bool BuiltParallelCadencePinsRefused = true, BuiltParallelEntryPinsRefused = true;

        /// <summary>Test switches (the measuring program only). Null = the built values.</summary>
        internal static bool? ProbeParallelCadencePinsRefused, ProbeParallelEntryPinsRefused;

        private bool _parallelCadencePinsRefused = BuiltParallelCadencePinsRefused,
            _parallelEntryPinsRefused = BuiltParallelEntryPinsRefused;

        /// <summary>Arrivals at each place where only notes in parallel perfect motion
        /// survived; cleared with the pin failures.</summary>
        private readonly Dictionary<(int Slot, int Col), int> _parallelOnlyWayArrivals = new();

        /// <summary>Counted for each arrival sent back.</summary>
        internal const string ParallelPerfectSentBack = "parallel-perfect-sent-back";

        /// <summary>Counted, beside the refusal itself, where the refused note was a
        /// cadence plan's tone / an imitation entry's tone.</summary>
        internal const string ParallelPerfectCadencePinRefused = "parallel-perfect-cadence-tone",
            ParallelPerfectEntryPinRefused = "parallel-perfect-entry-tone";

        /// <summary>Counted where a planned tone in such motion was taken (the test
        /// switches that let planned tones through).</summary>
        internal const string ParallelPerfectPlannedToneTaken = "parallel-perfect-planned-tone-taken";

        /// <summary>Ruling C157: the index in <paramref name="others"/> of a voice the
        /// candidate would move with in parallel perfect intervals, or -1. Both notes are
        /// struck at this column, each voice comes from another pitch that sounded up to
        /// this column, both move in the same direction, and the two voices stand a perfect
        /// fifth apart before and after (where the style refuses parallel fifths), or an
        /// octave or a unison apart before and after (where it refuses parallel octaves).
        /// <paramref name="movedFrom"/> is the candidate voice's previous note, which the
        /// caller has found contiguous. A voice not yet written here is not judged: its own
        /// decision judges the pair when it comes.</summary>
        private int ParallelPerfectPartner(int slot, int col, int pitch, int movedFrom, List<Other> others, out bool licensedOnly)
        {
            licensedOnly = false;
            if (pitch == movedFrom) return -1;
            int direction = Math.Sign(pitch - movedFrom);
            for (int i = 0; i < others.Count; i++)
            {
                var u = others[i];
                if (!u.AttacksHere || u.Prev is not int partnerFrom || partnerFrom == u.Pitch) continue;
                if (Math.Sign(u.Pitch - partnerFrom) != direction) continue;
                int before = Math.Abs(movedFrom - partnerFrom) % 12, after = Math.Abs(pitch - u.Pitch) % 12;
                if (before != after) continue;
                if (!((before == 0 && _parallelOctavesRefused) || (before == 7 && _parallelFifthsRefused))) continue;
                bool partnerContiguous = u.IsFree
                    ? ContiguousWithPrev(u.FreeSlotOrFixed, col)
                    : col > 0 && _fixedPitch[u.FreeSlotOrFixed][col - 1] is not null;
                if (!partnerContiguous) continue;
                // Ruling C158: in a piece of enough voices the two lowest voices' octaves and
                // unisons are licensed (the last choice); the caller is told, and goes on
                // looking for a partner that is not.
                if (before == 0 && LowestTwoOctavesLicensed(slot, u)) { licensedOnly = true; continue; }
                return i;
            }
            return -1;
        }

        // ── Ruling C158 (2026-11-28): the two lowest voices' octaves in large textures ──

        /// <summary>The style's "Lowest two voices may move in octaves from voices"; 0 = never.</summary>
        private int _lowestTwoOctavesFromVoices;

        /// <summary>The number of voices ranked by register (every free voice and every
        /// sounding given voice).</summary>
        private int _rankedVoiceCount;

        /// <summary>Whether the voice <paramref name="slot"/> and <paramref name="partner"/>
        /// are the piece's two lowest voices by register, in a piece of at least the style's
        /// number of voices.</summary>
        private bool LowestTwoOctavesLicensed(int slot, Other partner)
        {
            if (_lowestTwoOctavesFromVoices <= 0 || _rankedVoiceCount < _lowestTwoOctavesFromVoices) return false;
            int lowest = _rankedVoiceCount - 1, next = _rankedVoiceCount - 2;
            int a = _registerRank[slot], b = partner.RegisterRank;
            return (a == lowest && b == next) || (a == next && b == lowest);
        }

        // ── 2026-11-28, an experiment on a switch: written voices hold through chant notes ──

        /// <summary>The request's HoldsThroughChantNotes: the figure HeldThrough is offered.</summary>
        private bool _holdsOn;

        /// <summary>Palestrina's note lengths by the place in the semibreve bar where the note
        /// is struck, his four-voice movements (BarRhythmCensusProbe.NoteLengthByPlace, the
        /// table SilentFrameProbe carries; percent; lengths in crotchets, 8 = a breve or
        /// longer). Only the bar's start and middle: a note he strikes on the second or
        /// fourth crotchet is a crotchet, so it is never held.</summary>
        private static readonly (int Crotchets, double Share)[] HoldLengthsFromBarStart =
            { (1, 6.1), (2, 35.0), (3, 8.5), (4, 37.8), (6, 3.7), (8, 8.8) };
        private static readonly (int Crotchets, double Share)[] HoldLengthsFromBarMiddle =
            { (1, 10.9), (2, 63.1), (3, 7.8), (4, 18.0) };

        /// <summary>The voice's note that a HeldThrough figure at given note
        /// <paramref name="g"/> would hold, or −1: the last attack before g's first column,
        /// not itself a tie, standing in an earlier given note from which every given note up
        /// to g abuts the next and every one between holds (HeldThrough); the voice sings in
        /// all of them to their ends (no rest of C107 inside them), and g is not its phrase's
        /// last given note, the piece's first, or a given note the voice rests at.</summary>
        private int HoldableInto(int slot, int g)
        {
            if (g <= 0 || g >= _givenCount || _givenRemoved[slot][g] || _givenIsPhraseLast[g]) return -1;
            int c0 = _firstColumnOfGiven[g];
            if (c0 <= 0 || c0 >= _columns.Length) return -1;
            int u = SoundingStartOf(slot, c0 - 1);
            if (u < 0 || !_startsHere[slot][u] || _slotRunsPast[slot][u]) return -1;
            int gu = _columns[u].GivenIndex;
            if (gu >= g) return -1;
            var voiceEnds = _voiceGivenEnd?[slot];
            for (int k = gu; k < g; k++)
            {
                if (!_givenAbuts[k] || _givenRemoved[slot][k + 1]) return -1;
                if (k > gu && _figureOf[slot][k] != GivenNoteRhythm.HeldThrough) return -1;
                if (voiceEnds is not null && voiceEnds[k] < _givenEnd[k]) return -1;
            }
            if (voiceEnds is not null && voiceEnds[g] < _givenEnd[g]) return -1;
            return u;
        }

        /// <summary>How often the note struck at <paramref name="holderCol"/> goes on sounding
        /// past the start of given note <paramref name="g"/>, by Palestrina's lengths for the
        /// place in the bar it was struck at: the share of his notes struck there that last
        /// longer than this note has sounded so far, among those that last at least as long.
        /// 0 for a note struck off the bar's start and middle.</summary>
        private double HoldShare(int holderCol, int g)
        {
            int place = PlaceInSemibreve(holderCol);
            var table = place == 0 ? HoldLengthsFromBarStart : place == 2 ? HoldLengthsFromBarMiddle : null;
            if (table is null) return 0;
            long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
            double sounded = (_columns[_firstColumnOfGiven[g]].Start - _columns[holderCol].Start) / (double)crotchet;
            double atLeast = 0, longer = 0;
            foreach (var (len, share) in table)
            {
                if (len >= sounded - 1e-9) atLeast += share;
                if (len > sounded + 1e-9) longer += share;
            }
            return atLeast <= 0 ? 0 : longer / atLeast;
        }

        /// <summary>A held pitch against the chant (and any other sounding given voice judged
        /// pair by pair) where that voice strikes at <paramref name="u"/>: consonant (the
        /// fourth counted dissonant, as the lowest voice is not yet known), or the given
        /// voice's note a crotchet or shorter on the second or fourth crotchet of the bar,
        /// reached and left by step (passing or turning).</summary>
        private bool HoldAgainstGivenAccepts(int heldPitch, int u)
        {
            long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
            for (int f = 0; f < _req.FixedVoices.Count; f++)
            {
                if (!_req.FixedVoices[f].Sounding || !_req.FixedVoices[f].JudgePairwise) continue;
                if (!_fixedAttacksHere[f][u] || _fixedPitch[f][u] is not int p) continue;
                int iv = Math.Abs(heldPitch - p) % 12;
                if (iv is 0 or 3 or 4 or 7 or 8 or 9) continue;
                int place = PlaceInSemibreve(u);
                if (place is not (1 or 3)) return false;
                if (_fixedPrevPitch[f][u] is not int before || _fixedNextPitch[f][u] is not int after) return false;
                int inStep = Math.Abs(p - before), outStep = Math.Abs(after - p);
                if (inStep is < 1 or > 2 || outStep is < 1 or > 2) return false;
                // The given note's length: to the column where it next strikes or falls silent.
                int w = u + 1;
                while (w < _columns.Length && _fixedPitch[f][w] == p && !_fixedAttacksHere[f][w]) w++;
                long end = w < _columns.Length ? _columns[w].Start : _givenEnd[_givenCount - 1];
                if (end - _columns[u].Start > crotchet) return false;
            }
            return true;
        }

        // ── Ruling C156 fifth amendment (2026-11-25): the diminished triad under his rule ──

        /// <summary>The style's switch "Diminished triads admitted" (SonorityProfile).</summary>
        private bool _diminishedAdmitted;

        // Ruling C156 seventh amendment (2026-11-26): the style's six values beside the
        // switch (SonorityProfile), read only while it is on.
        /// <summary>"Tritone left together onto a fourth": two notes that leave a tritone
        /// together in the same direction are refused only where they do not arrive a fourth
        /// apart. Palestrina's four-voice movements leave a tritone together in the same
        /// direction at 45.6% where the F lies below the B (F to G with B to C: a fourth)
        /// and at 3.2% where the B lies below the F (a fifth).</summary>
        private bool _tritoneOntoAFourth;
        /// <summary>"Diminished triads off the strong minim" and "Diminished triads a minim
        /// at most": the two refusals of <see cref="DiminishedFormedRefusal"/>.</summary>
        private bool _diminishedOffStrongMinim, _diminishedAMinimAtMost;
        /// <summary>"Diminished root rises preference", "Diminished over descending lowest
        /// preference" and "Diminished over standing lowest price": the ranking's amounts.</summary>
        private double _diminishedRootRises, _diminishedOverDescending, _diminishedOverStanding;

        /// <summary>Whether the pitches hold exactly a diminished triad whose third is the
        /// lowest note (D below F and B, in any spacing and doubling).</summary>
        internal static bool ThirdLowestDiminished(ReadOnlySpan<int> pitches)
        {
            int mask = 0, lowest = int.MaxValue;
            foreach (int p in pitches)
            {
                mask |= 1 << (((p % 12) + 12) % 12);
                if (p < lowest) lowest = p;
            }
            if (lowest == int.MaxValue) return false;
            int third = ((lowest % 12) + 12) % 12;
            return mask == (1 << third | 1 << ((third + 3) % 12) | 1 << ((third + 9) % 12));
        }

        /// <summary>Whether, when this voice's previous note began, neither it nor the
        /// partner's note was the lowest note sounding.</summary>
        private bool BothStoodAboveTheLowest(PhaseState st, int local, int col, int ownBefore, int partnerBefore)
        {
            int before = PrevStartOf(st.Voices[local], col);
            if (before < 0) return false;
            var then = RentOthers();
            try
            {
                SoundingOthers(st, local, before, then);
                int lowest = Math.Min(ownBefore, partnerBefore);
                foreach (var o in then) if (o.Judge && o.Pitch < lowest) lowest = o.Pitch;
                return ownBefore != lowest && partnerBefore != lowest;
            }
            finally { ReturnOthers(then); }
        }

        /// <summary>His rule (ruling C156 fifth amendment): "neither member of the tritone
        /// may leave the tritone by leap. Neither may they move in parallel." A tritone = two
        /// voices sounding notes six semitones apart in any octave; it ends when the first of
        /// the two notes ends. The refusal's name where the candidate breaks the rule against
        /// what is written, null where it does not:
        /// (a) this voice's previous note stood in a tritone to its end, and the candidate
        /// leaves it by more than a tone, or the other voice leaves it there by more than a
        /// tone, or both move there in the same direction;
        /// (b) the candidate stands a tritone from a note already written whose voice leaves
        /// it, before the candidate's end or at it, by more than a tone.
        /// A voice whose next note is not yet written is judged from its own side when that
        /// note is placed.</summary>
        private string? TritoneLeftBadly(PhaseState st, int local, int col, int pitch, long length)
        {
            int slot = st.Voices[local];
            var before = RentOthers();
            var here = RentOthers();
            try
            {
                if (col > 0 && ContiguousWithPrev(slot, col) && OwnPrevious(st, local, col).Prev is int from)
                {
                    int move = pitch - from;
                    SoundingOthers(st, local, col - 1, before);
                    bool hereRead = false;
                    foreach (var o in before)
                    {
                        if (from == o.Pitch || Math.Abs(from - o.Pitch) % 12 != 6) continue;
                        if (Math.Abs(move) > 2) return "tritone-left-by-leap";
                        if (!hereRead) { SoundingOthers(st, local, col, here); hereRead = true; }
                        int otherMove = MoveOf(o, here);
                        if (Math.Abs(otherMove) > 2) return "tritone-left-by-leap";
                        if (move != 0 && otherMove != 0 && Math.Sign(move) == Math.Sign(otherMove)
                            && !ArriveAFourthApartAllowed(pitch, o.Pitch + otherMove))
                            return "tritone-left-in-parallel";
                    }
                }
                long end = _columns[col].Start + length;
                for (int u = col + 1; u < _columns.Length && _columns[u].Start <= end; u++)
                {
                    SoundingOthers(st, local, u - 1, before);
                    bool hereRead = false;
                    foreach (var o in before)
                    {
                        if (pitch == o.Pitch || Math.Abs(pitch - o.Pitch) % 12 != 6) continue;
                        if (!hereRead) { SoundingOthers(st, local, u, here); hereRead = true; }
                        if (Math.Abs(MoveOf(o, here)) > 2) return "tritone-left-by-leap";
                    }
                }
                return null;
            }
            finally { ReturnOthers(before); ReturnOthers(here); }

            // The semitones the voice of `was` moves by where `now` lists it striking a new
            // note; 0 where its note sounds on, where it rests, and where its next note is
            // not yet written.
            static int MoveOf(Other was, List<Other> now)
            {
                foreach (var o in now)
                    if (o.IsFree == was.IsFree && o.FreeSlotOrFixed == was.FreeSlotOrFixed)
                        return o.AttacksHere ? o.Pitch - was.Pitch : 0;
                return 0;
            }

            bool ArriveAFourthApartAllowed(int a, int b)
                => _tritoneOntoAFourth && (Math.Max(a, b) - Math.Min(a, b)) % 12 == 5;
        }

        // ── Ruling C156 sixth amendment (2026-11-25): the diminished triad's root is bound ──

        /// <summary>Test switch (measurement only, not in the app): true = the root of a
        /// diminished triad is not bound, as the fifth amendment stood alone.</summary>
        internal static bool ProbeDiminishedRootUnbound;

        /// <summary>The root's pitch class where the pitch classes in <paramref name="mask"/>
        /// are exactly a diminished triad's (B, D and F: 11); −1 otherwise.</summary>
        internal static int DiminishedRoot(int mask)
        {
            if (System.Numerics.BitOperations.PopCount((uint)mask) != 3) return -1;
            for (int r = 0; r < 12; r++)
                if (mask == (1 << r | 1 << ((r + 3) % 12) | 1 << ((r + 6) % 12))) return r;
            return -1;
        }

        /// <summary>His "yes, bind the B" (ruling C156 sixth amendment), the second condition
        /// on the style's switch "Diminished triads admitted". Where the notes sounding are
        /// exactly a diminished triad (B, D and F in any position, spacing and doubling), the
        /// voice that holds its root is bound: (1) the note it strikes next lies a semitone
        /// above the root or a tone below it; (2) while its root note sounds on, no voice
        /// strikes a note outside the triad, so the triad is left only at the moment its
        /// root moves. A root followed by a rest is not bound. Palestrina's four-voice
        /// movements: the root goes up a semitone in 78.5%, down a tone in 16.2%, and is
        /// still sounding in the next consonant sonority in 2.2%.
        /// The refusal's name where the candidate, with what is written, breaks this at the
        /// moment it is struck or at any moment up to its end; null where it does not. A
        /// voice whose note at such a moment is not yet written is judged when it is.</summary>
        private string? DiminishedRootLeftBadly(PhaseState st, int local, int col, int pitch, long length)
        {
            static int Pc(int p) => ((p % 12) + 12) % 12;
            int slot = st.Voices[local];
            var before = RentOthers();
            var here = RentOthers();
            try
            {
                long end = _columns[col].Start + length;
                int? ownPrevious = col > 0 && ContiguousWithPrev(slot, col) ? OwnPrevious(st, local, col).Prev : null;
                for (int u = Math.Max(col, 1); u < _columns.Length && _columns[u].Start <= end; u++)
                {
                    bool ownAttack = u == col;                    // the candidate is struck here
                    bool ownEnd = _columns[u].Start == end;       // this voice's next note is not yet written
                    int? ownBefore = ownAttack ? ownPrevious : pitch;
                    SoundingOthers(st, local, u - 1, before);
                    int mask = ownBefore is int sounding ? 1 << Pc(sounding) : 0;
                    foreach (var o in before) mask |= 1 << Pc(o.Pitch);
                    int root = DiminishedRoot(mask);
                    if (root < 0) continue;

                    SoundingOthers(st, local, u, here);
                    // Does a voice strike here a note outside the triad?
                    bool left = ownAttack && (mask >> Pc(pitch) & 1) == 0;
                    foreach (var h in here)
                        if (h.AttacksHere && (mask >> Pc(h.Pitch) & 1) == 0) { left = true; break; }

                    if (ownBefore is int mine && Pc(mine) == root)
                    {
                        if (ownAttack) { if (pitch - mine is not (1 or -2)) return "diminished-root-not-resolved"; }
                        else if (!ownEnd && left) return "diminished-root-held";
                    }
                    foreach (var o in before)
                    {
                        if (Pc(o.Pitch) != root) continue;
                        foreach (var h in here)
                        {
                            if (h.IsFree != o.IsFree || h.FreeSlotOrFixed != o.FreeSlotOrFixed) continue;
                            if (h.AttacksHere) { if (h.Pitch - o.Pitch is not (1 or -2)) return "diminished-root-not-resolved"; }
                            else if (left) return "diminished-root-held";
                            break;
                        }
                    }
                }
                return null;
            }
            finally { ReturnOthers(before); ReturnOthers(here); }
        }

        // ── Ruling C156 seventh amendment (2026-11-26, his "the rule I proposed was strictly
        // an experiment ... go through what we have in terms of preference-weights and
        // algorithms (rules, that is), and figure out the best way to get close to Palestrina
        // in our defaults"): the diminished triad fitted to Palestrina's ──
        //
        // Two rules and three amounts beside the fifth and sixth amendments' rules, each a
        // value of the style (SonorityProfile), measured over 480 seeds in eight modes and
        // both writing techniques (Design, etc\DIMINISHED_TRIAD_FIT_2026-11-26.md):
        // no diminished triad begins on a strong minim; none stands longer than a minim; a
        // note that completes one is preferred where the lowest note is already written to
        // step down a tone no later than that note's end, and pays where the lowest note is
        // written to do anything else; the root's rise by a semitone is preferred. All of it
        // judges a triad with its third lowest, the one form the ceiling lets through.

        /// <summary>Whether this voice's note before <paramref name="col"/>, sounding up to
        /// it, was the root of a diminished triad the voices sounded together just before
        /// <paramref name="col"/> (B, D and F in any position, spacing and doubling).</summary>
        private bool LeavesDiminishedRoot(PhaseState st, int local, int col, int? ownPrev)
        {
            static int Pc(int p) => ((p % 12) + 12) % 12;
            if (col <= 0 || ownPrev is not int from || !ContiguousWithPrev(st.Voices[local], col)) return false;
            var before = RentOthers();
            try
            {
                SoundingOthers(st, local, col - 1, before);
                int mask = 1 << Pc(from);
                foreach (var o in before) mask |= 1 << Pc(o.Pitch);
                return DiminishedRoot(mask) == Pc(from);
            }
            finally { ReturnOthers(before); }
        }

        // What the other voices sound at each moment of the candidate's note (the decision's
        // own, read once for all its pitches): their pitch classes, their lowest note, and
        // whether that note's voice is written to step down a tone no later than the
        // candidate's end.
        private readonly List<(int Col, int Mask, int LowestPitch, bool LowestStepsDown)> _diminishedSpan = new(8);

        private void ReadDiminishedSpan(PhaseState st, int local, int col, long candEnd)
        {
            static int Pc(int p) => ((p % 12) + 12) % 12;
            _diminishedSpan.Clear();
            var at = RentOthers();
            try
            {
                for (int u = col; u < _columns.Length && _columns[u].Start < candEnd; u++)
                {
                    SoundingOthers(st, local, u, at);
                    int mask = 0, lowest = int.MaxValue;
                    Other low = default;
                    foreach (var o in at)
                    {
                        mask |= 1 << Pc(o.Pitch);
                        if (o.Pitch < lowest) { lowest = o.Pitch; low = o; }
                    }
                    bool stepsDown = false;
                    if (lowest != int.MaxValue && low.Next is int next && next - low.Pitch == -2)
                    {
                        long lowEnd;
                        if (low.IsFree)
                        {
                            int from = SoundingStartOf(low.FreeSlotOrFixed, u);
                            lowEnd = from < 0 ? long.MaxValue : _columns[from].Start + SlotLength(low.FreeSlotOrFixed, from);
                        }
                        else lowEnd = FixedNoteEnd(low.FreeSlotOrFixed, u);
                        stepsDown = lowEnd <= candEnd;
                    }
                    _diminishedSpan.Add((u, mask, lowest, stepsDown));
                }
            }
            finally { ReturnOthers(at); }
        }

        /// <summary>The ranking's amount for a candidate that COMPLETES a diminished triad
        /// with its third lowest: at its attack (the voices sounding with it hold the other
        /// two pitch classes and not its own), or while it is held, at a moment another
        /// voice strikes the note that completes it. Where the lowest note's voice is
        /// already written to step down a tone no later than the candidate's end, the
        /// style's "Diminished over descending lowest preference" is taken off; where it
        /// is written to do anything else, "Diminished over standing lowest price" is
        /// added; neither where the candidate is itself the lowest note, its own next note
        /// not being written. Reads <see cref="_diminishedSpan"/>.
        /// <paramref name="formed"/> = it completes one.</summary>
        private double DiminishedFormedTerm(int pitch, out bool formed)
        {
            formed = false;
            static int Pc(int p) => ((p % 12) + 12) % 12;
            int bit = 1 << Pc(pitch);
            double term = 0;
            bool stood = false;
            for (int i = 0; i < _diminishedSpan.Count; i++)
            {
                var at = _diminishedSpan[i];
                int root = DiminishedRoot(at.Mask | bit);
                int lowest = Math.Min(pitch, at.LowestPitch);
                bool stands = root >= 0 && Pc(lowest) == (root + 3) % 12;
                bool newly = stands && (i == 0 ? (at.Mask & bit) == 0 : !stood);
                stood = stands;
                if (!newly) continue;
                formed = true;
                if (pitch < at.LowestPitch) continue;
                term += at.LowestStepsDown ? -_diminishedOverDescending : _diminishedOverStanding;
            }
            return term;
        }

        /// <summary>The style's two rules on where a diminished triad may stand: the
        /// refusal's name where, with the candidate, a diminished triad with its third
        /// lowest would BEGIN on a strong minim (the bar's start, the bar a semibreve), or
        /// would stand longer than a minim; null where neither. Reads
        /// <see cref="_diminishedSpan"/>. A triad that already stood before the candidate's
        /// attack is followed back to where it began, through this voice's two notes
        /// before and no further (what the enumeration's memo is keyed on).</summary>
        private string? DiminishedFormedRefusal(PhaseState st, int local, int col, int pitch, long candEnd)
        {
            if (!(_diminishedOffStrongMinim || _diminishedAMinimAtMost)) return null;
            static int Pc(int p) => ((p % 12) + 12) % 12;
            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            int slot = st.Voices[local];
            int bit = 1 << Pc(pitch);
            bool stood = false;
            long runStart = 0;
            for (int i = 0; i < _diminishedSpan.Count; i++)
            {
                var at = _diminishedSpan[i];
                int root = DiminishedRoot(at.Mask | bit);
                bool stands = root >= 0 && Pc(Math.Min(pitch, at.LowestPitch)) == (root + 3) % 12;
                if (stands && !stood)
                {
                    runStart = _columns[at.Col].Start;
                    if (i == 0)
                    {
                        // Did the same triad stand before the candidate's attack?
                        int noteBefore = PrevStartOf(slot, col);
                        int firstRead = noteBefore >= 0 && PrevStartOf(slot, noteBefore) is int earlier && earlier >= 0
                            ? earlier : noteBefore;
                        var before = RentOthers();
                        try
                        {
                            for (int u = col - 1; u >= 0 && u >= firstRead; u--)
                            {
                                int own = SoundingStartOf(slot, u);
                                if (own < 0 || _columns[own].Start + SlotLength(slot, own) <= _columns[u].Start
                                    || st.Assignment[local][own] is not int sung) break;
                                SoundingOthers(st, local, u, before);
                                int mask = 1 << Pc(sung), lowest = sung;
                                foreach (var o in before) { mask |= 1 << Pc(o.Pitch); if (o.Pitch < lowest) lowest = o.Pitch; }
                                if (DiminishedRoot(mask) != root || Pc(lowest) != (root + 3) % 12) break;
                                runStart = _columns[u].Start;
                            }
                        }
                        finally { ReturnOthers(before); }
                    }
                    if (_diminishedOffStrongMinim && runStart == _columns[at.Col].Start && runStart % whole == 0)
                        return "diminished-triad-on-strong-minim";
                }
                if (stands && _diminishedAMinimAtMost)
                {
                    long end = i + 1 < _diminishedSpan.Count ? _columns[_diminishedSpan[i + 1].Col].Start : candEnd;
                    if (end - runStart > whole / 2) return "diminished-triad-longer-than-a-minim";
                }
                stood = stands;
            }
            return null;
        }

        /// <summary>The refusal's name where a note of <paramref name="length"/> at
        /// <paramref name="col"/> would, at some moment it sounds, break ruling C131,
        /// C132 or C141 against what is written; null where it breaks none.</summary>
        private string? SoundsForbidden(PhaseState st, int local, int col, int pitch, long length)
        {
            long end = _columns[col].Start + length;
            int pc = ((pitch % 12) + 12) % 12;
            bool inMode = _req.Mode.IsInMode(pitch);
            var sounding = RentOthers();
            try
            {
                for (int u = col; u < _columns.Length && _columns[u].Start < end; u++)
                {
                    SoundingOthers(st, local, u, sounding);
                    int lowest = pitch, second = int.MaxValue;
                    foreach (var o in sounding)
                    {
                        // Ruling C141: no raised tone against the tone an augmented
                        // fifth below it (a diminished fourth above it), in any octave.
                        if (!ProbeAugmentedFifthAllowed
                            && (RaisedOver(pitch, o.Pitch) || RaisedOver(o.Pitch, pitch)))
                            return "augmented-fifth";
                        // Ruling C141 first amendment: nor against the tone an augmented
                        // second below it (a diminished seventh above it), in any octave.
                        if (!ProbeAugmentedSecondAllowed
                            && (RaisedOver(pitch, o.Pitch, below: 3) || RaisedOver(o.Pitch, pitch, below: 3)))
                            return "augmented-second";
                        if (ProbeInflectionClashRefused)
                        {
                            int opc = ((o.Pitch % 12) + 12) % 12;
                            bool neighbours = opc == (pc + 1) % 12 || pc == (opc + 1) % 12;
                            if (neighbours && (inMode != _req.Mode.IsInMode(o.Pitch)
                                    || _chromaticPairLows.Contains(Math.Min(pc, opc) == 0 && Math.Max(pc, opc) == 11 ? 11 : Math.Min(pc, opc))))
                                return "inflection-clash";
                        }
                        if (o.Pitch < lowest) { second = lowest; lowest = o.Pitch; }
                        else if (o.Pitch < second) second = o.Pitch;
                    }
                    if (ProbeLowPairRefused && second != int.MaxValue && (lowest == pitch || second == pitch))
                    {
                        // The other of the two lowest (the candidate is one of them).
                        int otherPitch = lowest == pitch ? second : lowest;
                        Other other = default; bool found = false;
                        foreach (var o in sounding) if (o.Pitch == otherPitch) { other = o; found = true; break; }
                        int apart = second - lowest;
                        // Past the candidate's own attack, only a note STRUCK here makes a
                        // new pair; a pair that merely goes on sounding was judged where it began.
                        bool newPair = u == col || (found && other.AttacksHere);
                        if (found && newPair)
                        {
                            if (apart > 0 && apart % 12 == 6) return "low-pair-tritone";
                            if (apart is 1 or 2)
                            {
                                // C132 first amendment: a second is allowed where one of the
                                // two is a passing or neighbour note against the other, HELD.
                                bool allowed;
                                if (u == col)
                                    allowed = !other.AttacksHere
                                        && OwnPrevious(st, local, col).Prev is int from
                                        && Math.Abs(pitch - from) is 1 or 2
                                        && ContiguousWithPrev(st.Voices[local], col);
                                else
                                    allowed = other.Prev is int before && Math.Abs(other.Pitch - before) is 1 or 2
                                        && (other.Next is not int after || Math.Abs(after - other.Pitch) is 1 or 2);
                                if (!allowed) return "low-pair-second";
                            }
                        }
                    }
                }
                return null;
            }
            finally { ReturnOthers(sounding); }
        }

        /// <summary>Probes (2026-11-15; test program only): see ChantStrikeUnlicensed. Per
        /// thread; false in production.</summary>
        [ThreadStatic] internal static bool ProbeChantPassingMinimAllowed;
        [ThreadStatic] internal static bool ProbeChantPassingMiddleCrotchetAllowed;

        private bool IsOpeningAt(int slot, int col)
        {
            if (!_columns[col].IsPhraseFirst) return false;
            if (!ProbeOpeningIsFirstNoteOnly) return true;
            int prev = PrevStartOf(slot, col);
            return !(prev >= 0 && _columns[prev].GivenIndex == _columns[col].GivenIndex && ContiguousWithPrev(slot, col));
        }

        private CandidateContext PairContext(PhaseState st, int local, int col, int pitch, Other u)
        {
            int slot = st.Voices[local];
            var line = LineContextAt(st, local, col, pitch, dissonantWithASoundingVoice: false);
            var c = _columns[col];
            bool freeIsUpper = pitch != u.Pitch
                ? pitch > u.Pitch
                : _registerRank[slot] < u.RegisterRank;
            // C114 (2026-11-04): the grammar's PrevCfPitch is the partner's pitch
            // AT THIS VOICE'S PREVIOUS ONSET (CandidateContext's own definition).
            // Where the partner's sounding note began at or before that onset —
            // a crotchet struck and left inside a held cantus or bass note — that
            // pitch is the held note itself, not the partner's note before it
            // (Other.Prev, which is right only where the partner attacks here or
            // began this note after that onset). With the note before it, part A
            // judged a vertical that never sounded and the exit of the real
            // dissonance went unjudged: a leap out passed clean. At 1:1 every
            // note attacks at every column, so nothing changes there.
            int prevOnset = PrevStartOf(slot, col);
            int partnerStart = u.IsFree ? SoundingStartOf(u.FreeSlotOrFixed, col) : FixedNoteStart(u.FreeSlotOrFixed, col);
            int? prevReference = !ProbePrevReferenceOff && prevOnset >= 0 && partnerStart >= 0 && partnerStart <= prevOnset
                ? u.Pitch : u.Prev;
            // Probe (2026-11-15, the pair-rule trace; test program only): where the
            // partner changed note WHILE this voice's previous note sounded and holds
            // now, the vertical that stood when this voice's previous note ended is
            // that note against the partner's present note — not against the note the
            // partner had left. Read the old way, a long note that was dissonant only
            // until the partner moved off it is still counted dissonant, and a passing
            // crotchet after it is refused as a second dissonance in a row.
            if (ProbePrevReferenceAtNoteEnd && prevOnset >= 0 && partnerStart > prevOnset && !u.AttacksHere)
                prevReference = u.Pitch;
            // Probe (2026-11-30, ruling C160's measurement of what stops the search with the
            // chant sounding; test program only): where a GIVEN voice changed note more than
            // once while this voice's previous note sounded and strikes again now, the note
            // read above is the given voice's LAST note under the hold. Where the held note
            // was consonant with the given voice's note at its own strike and is dissonant
            // only with that last note (a note of the given line passing under the hold,
            // licensed there by the chant-passing rule), the held voice is then asked for a
            // resolution it does not owe. With this on, the given voice's note at this
            // voice's previous strike is read instead: the grammar's own definition of
            // PrevCfPitch.
            if (ProbeGivenVoiceUnderAHoldOwesNoExit && !u.IsFree && u.AttacksHere && prevOnset >= 0 && partnerStart > prevOnset
                && line.PrevPitch is int heldBefore && prevReference is int lastUnderTheHold
                && _fixedPitch[u.FreeSlotOrFixed][prevOnset] is int atTheHoldsStrike
                && _lowestParser.ClassifyVertical(Math.Abs(heldBefore - lastUnderTheHold)) == ConsonanceClass.Dissonance
                && _lowestParser.ClassifyVertical(Math.Abs(heldBefore - atTheHoldsStrike)) != ConsonanceClass.Dissonance)
                prevReference = atTheHoldsStrike;
            // Ruling C162 (2026-11-30, his "yes, that's the rule I want"; in force wherever
            // the chant-passing rule is, that is under ruling C159's experiment): where the
            // given voice's note read above was struck UNDER this voice's previous note, is
            // dissonant with it, and is a passing note or a lower neighbour the chant-passing
            // rule licenses there, THE HELD VOICE OWES NOTHING. No vertical before is read
            // for the pair, so the grammar asks no resolution of the held voice, and it goes
            // wherever its own line allows. (Palestrina, HeldNoteLeftProbe: after such notes
            // alone under a held note his voice steps down 30.1% of the time, against 39.4%
            // where nothing dissonant was struck under it.) A dissonance the given voice
            // strikes under a held note on the bar's start stays a suspension, as before: the
            // held voice steps down (his voice: 99.0%). By the rule's first amendment (the
            // same evening) the given voice's step figures on the bar's MIDDLE are licensed
            // too (GivenStrikeLicensedAsPassing reads MiddleStepFigure), and the held voice
            // owes them nothing either (his voice steps down 48.6% of the time there).
            // Ruling C26 (silence breaks the line), applied where the chant sounds (found by
            // ruling C162's measurement, 2026-11-30; in force with the chant-passing rule):
            // a voice's first note after a rest has no vertical before. Without this the
            // pair was read as the voice's last note BEFORE its rest against the given
            // voice's note just before the entry, two notes that never sounded together;
            // against a chant that had moved on during the rest that pair was often a
            // dissonance, and every entry that did not "resolve" it was refused.
            // C203 found the same against every voice, and corrected it where the soggetto's
            // notes are kept clear; by its first amendment it is so everywhere, in every style.
            if (prevOnset >= 0 && !ContiguousWithPrev(slot, col))
                prevReference = null;
            if (_chantPassingRule && !u.IsFree && u.AttacksHere && prevOnset >= 0 && col > 0
                && _req.FixedVoices[u.FreeSlotOrFixed].UserNotes
                && line.PrevPitch is int heldPitch && prevReference is int lastUnderIt
                && (Math.Abs(heldPitch - lastUnderIt) % 12) is 1 or 2 or 5 or 6 or 10 or 11
                && FixedNoteStart(u.FreeSlotOrFixed, col - 1) is int struckAt && struckAt > prevOnset
                && _fixedPitch[u.FreeSlotOrFixed][struckAt] == lastUnderIt
                && GivenStrikeLicensedAsPassing(u.FreeSlotOrFixed, struckAt, lastUnderIt))
                prevReference = null;
            // C115 (2026-11-04): the grammar's NextCfPitch — the suspension
            // lookahead's "given-voice pitch at the NEXT onset" — is likewise
            // the partner's pitch at this voice's next onset (this note's end,
            // where the line is contiguous): the held note itself where the
            // partner's sounding note ends after that, else the partner's next
            // note as before.
            long candidateEnd = _columns[col].Start + SlotLength(slot, col);
            long partnerEnd = partnerStart < 0 ? long.MinValue
                : u.IsFree ? _columns[partnerStart].Start + SlotLength(u.FreeSlotOrFixed, partnerStart)
                : FixedNoteEnd(u.FreeSlotOrFixed, col);
            int? nextReference = !ProbeNextReferenceOff && partnerEnd > candidateEnd ? u.Pitch : u.Next;
            // Ruling C153 first amendment: the facts the rules of the weak minim
            // read, filled only where the style names one of them. The lowest
            // sounding voice is asked for only where the consonant fourth's
            // shape is otherwise met (it reads every voice).
            int? strikePlace = null, prevStrikePlace = null;
            bool partnerHeld = false, partnerIsLowest = false, partnerHoldsPastTheLine = false;
            var withheldHere = WeakMinimRules.None; var withheldBefore = WeakMinimRules.None;
            if (_weakMinimRules != WeakMinimRules.None)
            {
                int place = PlaceInSemibreve(col);
                if (place >= 0) strikePlace = place;
                if (prevOnset >= 0 && PlaceInSemibreve(prevOnset) is int prevPlace && prevPlace >= 0)
                    prevStrikePlace = prevPlace;
                // Where each rule withholds its device: at this attack and at
                // this voice's previous attack, each on the weak minim.
                if (place == GrammarParser.WeakMinimPlace) withheldHere = WeakMinimWithheldAt(slot, col);
                if (prevStrikePlace == GrammarParser.WeakMinimPlace) withheldBefore = WeakMinimWithheldAt(slot, prevOnset);
                partnerHeld = !u.AttacksHere;
                partnerIsLowest = partnerHeld && place == GrammarParser.WeakMinimPlace
                    && pitch > u.Pitch && (pitch - u.Pitch) % 12 == 5
                    && u.Pitch <= LowestSoundingAt(st, col);
                // The lowest voice's note goes on past the next semibreve line.
                partnerHoldsPastTheLine = partnerIsLowest && partnerEnd > NextSemibreveLine(col);
            }
            return new CandidateContext(
                CfPitch: u.Pitch,
                CandidatePitch: pitch,
                PrevCfPitch: prevReference,
                PrevFreePitch: line.PrevPitch,
                FreeIsUpper: freeIsUpper,
                IsFirst: IsOpeningAt(slot, col),
                IsLast: line.IsLast,
                IsPenultimate: line.IsPenultimate,
                Mode: _req.Mode,
                IsStrongPosition: line.IsStrongPosition,
                PrevPrevFreePitch: line.PrevPrevPitch,
                NextCfPitch: nextReference,
                IsFirstSpecies: line.IsFirstSpecies,
                SubdivisionCount: line.SubdivisionCount,
                SubdivisionIndex: _slotSubdivIndex[slot][col] >= 0 ? _slotSubdivIndex[slot][col] : null,
                CandidateDurationChronons: line.CandidateDurationChronons,
                PrevOwnDurationChronons: line.PrevOwnDurationChronons,
                FreeIsBottomRegister: line.IsBottomRegister,
                PhraseFinalPitch: line.PhraseFinalPitch,
                MelodicStyle: line.MelodicStyle,
                CadencePlanned: line.CadencePlanned,
                // Ruling C26: silence breaks the line — the grammar reads no
                // entry relation and no preparation across this voice's rests.
                PrevIsContiguous: ContiguousWithPrev(slot, col),
                PrevPrevIsContiguous: PrevStartOf(slot, col) < 0
                    || ContiguousWithPrev(slot, PrevStartOf(slot, col)),
                StrikePlace: strikePlace,
                PrevStrikePlace: prevStrikePlace,
                PartnerHeld: partnerHeld,
                PartnerIsLowest: partnerIsLowest,
                PartnerHoldsPastTheLine: partnerHoldsPastTheLine,
                CandidateTiedOver: _weakMinimRules != WeakMinimRules.None && _slotRunsPast[slot][col],
                WeakMinimRules: _weakMinimRules,
                WeakMinimWithheld: withheldHere,
                PrevWeakMinimWithheld: withheldBefore);
        }

        /// <summary>Ruling C153 first amendment (2026-11-22): whether the
        /// candidate's strike at <paramref name="col"/> is a device of the weak
        /// minim by the treatment grammar's own reading
        /// (<see cref="GrammarParser.IsConsonantFourthStrike"/>,
        /// <see cref="GrammarParser.IsPassingCrotchetOnWeakMinimStrike"/>),
        /// asked of each held partner as the pair gate asks it: the consonant
        /// fourth against the held lowest voice
        /// (<paramref name="consonantFourth"/>), or the descending passing
        /// crotchet against a held note it is dissonant with. False where the
        /// style names neither rule, so every older style is untouched.</summary>
        private bool WeakMinimDeviceStrike(PhaseState st, int local, int col, int pitch, out bool consonantFourth)
        {
            consonantFourth = false;
            if ((_weakMinimRules & (WeakMinimRules.ConsonantFourth | WeakMinimRules.PassingCrotchet)) == 0
                || PlaceInSemibreve(col) != GrammarParser.WeakMinimPlace
                || !_startsHere[st.Voices[local]][col])
                return false;
            var others = RentOthers();
            SoundingOthers(st, local, col, others);
            try
            {
                bool passingCrotchet = false;
                foreach (var u in others)
                {
                    if (!u.Judge || u.AttacksHere) continue;
                    var ctx = PairContext(st, local, col, pitch, u);
                    if (GrammarParser.IsConsonantFourthStrike(in ctx)) { consonantFourth = true; return true; }
                    if (GrammarParser.IsPassingCrotchetOnWeakMinimStrike(in ctx)
                        && _lowestParser.ClassifyVertical(Math.Abs(pitch - u.Pitch)) == ConsonanceClass.Dissonance)
                        passingCrotchet = true;
                }
                return passingCrotchet;
            }
            finally { ReturnOthers(others); }
        }

        /// <summary>Ruling C153 first amendment: which rules of the weak minim
        /// withhold their device from the voice <paramref name="slot"/> at the
        /// column <paramref name="col"/> — each at the share of places its
        /// weight gives, drawn from the request's seed by the voice and the
        /// column, so the same place answers alike from the striking voice's
        /// side, from a holding voice's side, and at the note's exit.</summary>
        private WeakMinimRules WeakMinimWithheldAt(int slot, int col)
        {
            var withheld = WeakMinimRules.None;
            if ((_weakMinimRules & WeakMinimRules.ConsonantFourth) != 0
                && PlaceDraw(slot, col, 1) < _consonantFourthWithheldShare)
                withheld |= WeakMinimRules.ConsonantFourth;
            if ((_weakMinimRules & WeakMinimRules.PassingCrotchet) != 0
                && PlaceDraw(slot, col, 2) < _passingCrotchetWithheldShare)
                withheld |= WeakMinimRules.PassingCrotchet;
            if ((_weakMinimRules & WeakMinimRules.AscendingPassingMinim) != 0
                && PlaceDraw(slot, col, 3) < _ascendingMinimRefusedShare)
                withheld |= WeakMinimRules.AscendingPassingMinim;
            return withheld;
        }

        /// <summary><see cref="WeakMinimWithheldAt"/> where the column stands on
        /// the weak minim; nothing withheld anywhere else.</summary>
        private WeakMinimRules WithheldAtWeakMinim(int slot, int col)
            => _weakMinimRules != WeakMinimRules.None && PlaceInSemibreve(col) == GrammarParser.WeakMinimPlace
                ? WeakMinimWithheldAt(slot, col) : WeakMinimRules.None;

        /// <summary>A number from 0 to 1 that depends on the request's seed, the
        /// voice, the column's START and <paramref name="rule"/> alone — not on
        /// the rebuild attempt nor on the seed's increments (unlike
        /// <see cref="Jitter"/>), so a place answers alike however many times the
        /// piece is rebuilt around it.</summary>
        private double PlaceDraw(int slot, int col, int rule)
        {
            unchecked
            {
                ulong z = (ulong)_req.Seed
                    + 0x9E3779B97F4A7C15UL * (ulong)(slot + 1)
                    + 0xBF58476D1CE4E5B9UL * (ulong)(_columns[col].Start + 1)
                    + 0x94D049BB133111EBUL * (ulong)(rule + 0x5153);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (z >> 11) * (1.0 / (1UL << 53));
            }
        }

        /// <summary>Ruling C153 first amendment: the start of the semibreve line
        /// that follows a column (the next strong minim after it).</summary>
        private long NextSemibreveLine(int col)
        {
            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            return (_columns[col].Start / whole + 1) * whole;
        }

        /// <summary>Ruling C153 first amendment: the crotchet place (0 to 3) of
        /// a column in its semibreve — 0 the strong minim, 2 the weak minim —
        /// or −1 off the crotchets. Read from the column's own start, as
        /// <see cref="OnSemibreveOnset"/> reads the strong minim.</summary>
        private int PlaceInSemibreve(int col)
        {
            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            long into = _columns[col].Start % whole;
            return into % (whole / 4) == 0 ? (int)(into / (whole / 4)) : -1;
        }

        /// <summary>Whether a voice's attack at <paramref name="col"/> begins
        /// exactly where its own previous note ended (ruling C26: silence
        /// breaks the line). False at a voice's first note and across every
        /// rest — the syncope shape's opening half, an imitation entry's
        /// removed given notes. At 1:1 every note abuts the next.</summary>
        private bool ContiguousWithPrev(int slot, int col)
        {
            int p = PrevStartOf(slot, col);
            return p >= 0
                && _columns[p].Start + SlotLength(slot, p) == _columns[col].Start;
        }

        /// <summary>A standing voice's pitch at a column: from the phase
        /// assignment when it is being searched in this phase, from the
        /// committed layer otherwise (the same reading SoundingOthers makes).</summary>
        private int? StandingPitch(PhaseState st, int slot, int col)
        {
            int li = st.Voices.IndexOf(slot);
            return li >= 0 ? st.Assignment[li][col] : _committed[slot]?[col];
        }

        /// <summary>The struck-against-sustained pair gate (2026-08-07, his
        /// measure-49 report — ISS-136). The phases compose in register order,
        /// so when a LATER voice holds a tone through a column where an
        /// already-standing free voice ATTACKS, that pair was never judged
        /// anywhere: the attacker was placed before the holder existed, and a
        /// holder answers only at its own attack columns. A voice placed later
        /// at that column forms only the pairs containing ITS candidate — never
        /// the pair between the standing attack and this held tone — so this
        /// check cannot wait for the column to complete. The measured product
        /// of the hole: a bass syncope striking A3 under a held B-flat one
        /// semitone above, entered from a rest by an upward major seventh (the
        /// last notes of measure 49, seed −656505756909656960). The judgment
        /// applied is exactly the one the attacker would have received had the
        /// holder been standing when it was placed: the categorical gate of
        /// ruling C9-16 as extended by C29.2, violation-class charges refuse.
        /// Licensed devices (a stepwise passing or neighbor strike against the
        /// held tone) pass here and keep their small prices unpriced, mirroring
        /// the sonority tier's refusal-only reading of spanned columns. FIXED
        /// voices are deliberately excluded: a fixed attack under a held free
        /// tone keeps today's judgment paths (the holder's own next attack
        /// judges the exit), so no pre-fix suspension against the cantus moves.
        /// <para>C29.2 (2026-08-07, his ruling — the tritone-exit discussion):
        /// the reconstruction covers EVERY free attacker against the held tone,
        /// not only vs-lowest pairs, and runs the FULL analysis — the
        /// attacker's entry at this column AND the exit it owed from its
        /// previous dissonance against this holder's tone. The pre-C29
        /// boundary (EntryTreatment only, vs-lowest only) was a measured
        /// solvability limit on the PRE-2a engine, where every figure was
        /// drawn before the pitch search and a refusal dead-ended; under the
        /// C27 joint figure-and-pitch search a refused figure reroutes, and
        /// the C29 gate sweep re-measures solvability. At 1:1 no note spans a
        /// column, so every 1:1 output is byte-identical.</para></summary>
        private bool SpannedPairsAccept(
            PhaseState st, int local, int holderCol, int col, int heldPitch,
            ref List<Obligation>? created)
        {
            // The partner list is rented for the test and returned after it
            // (2026-11-04); SpannedPairsAcceptCore is the test itself.
            var others = RentOthers();
            SoundingOthers(st, local, col, others);
            try { return SpannedPairsAcceptCore(st, local, holderCol, col, heldPitch, ref created, others); }
            finally { ReturnOthers(others); }
        }

        private bool SpannedPairsAcceptCore(
            PhaseState st, int local, int holderCol, int col, int heldPitch,
            ref List<Obligation>? created, List<Other> others)
        {
            int holderSlot = st.Voices[local];
            foreach (var o in others)
            {
                if (!o.Judge) continue;
                if (!o.IsFree)
                {
                    // C102: a FIXED voice's strike keeps today's judgment paths,
                    // but where it is the held tone's licensed suspension the
                    // holder is bound to resolve down by step — nothing else
                    // binds it when the chord stays under the ceiling.
                    if (o.AttacksHere
                        && HeldSuspensionAt(col, heldPitch, holderCol, null, false,
                            _fixedPitch[o.FreeSlotOrFixed][holderCol], o.Pitch))
                    {
                        Obligation? fixedOb = null;
                        if (!TakeObligation(st, holderSlot, col, heldPitch, ref fixedOb, out _))
                        { Count("pair-spanned"); return false; }
                        if (fixedOb is not null) (created ??= new List<Obligation>()).Add(fixedOb);
                        Count("held-suspension-obligation");
                    }
                    continue;
                }
                int attacker = o.FreeSlotOrFixed;
                // A voice HOLDING through this column was judged at its own
                // attack; only a voice ATTACKING here forms the missed pair.
                if (!_startsHere[attacker][col]) continue;
                // Ruling C156 fifth amendment: a tritone between two notes that both stand
                // above the lowest note is not a dissonance (see PassesCategoricalGate).
                if (_diminishedAdmitted && Math.Abs(o.Pitch - heldPitch) % 12 == 6)
                {
                    int lowestHere = heldPitch;
                    foreach (var other in others) if (other.Judge && other.Pitch < lowestHere) lowestHere = other.Pitch;
                    if (heldPitch != lowestHere && o.Pitch != lowestHere) continue;
                }
                // Ruling C188 tenth amendment: the same for a fourth above the lowest note
                // where this note is held over a cadence's arrival; the exit the striking
                // voice owes from its note before is judged as ever.
                {
                    int lowestAtArrival = heldPitch;
                    foreach (var other in others) if (other.Judge && other.Pitch < lowestAtArrival) lowestAtArrival = other.Pitch;
                    if (FourthAboveTheLowestAtAHeldArrival(holderSlot, col, heldPitch, o.Pitch, lowestAtArrival))
                    {
                        var fourthCtx = SpannedAttackerContext(st, holderSlot, heldPitch, holderCol, attacker, col, o.Pitch);
                        GrammarParser.JudgedStrikePlace = PrevStartOf(attacker, col) is int sp0 && sp0 >= 0 ? CrotchetPlaceOf(sp0) : -1;
                        if (SpannedPairRefuses(in fourthCtx, pairHoldsTheLowestTone: false, partnerAttacksHere: true))
                        { if (ProbeHeldOverTheArrival is not null) _spanPairWhy = "a fourth above the lowest note, but the striking voice's note before owes an exit it does not make"; Count("pair-spanned"); return false; }
                        continue;
                    }
                }
                var ctx = SpannedAttackerContext(
                    st, holderSlot, heldPitch, holderCol, attacker, col, o.Pitch);
                // C101: the attack is the HELD tone's suspension — judged from
                // the holder's side (the attacker's strike charged the
                // suspension's price, its owed exit judged as ever), and the
                // holder, whose next note is not yet written, is bound to
                // resolve down by step.
                if (HeldSuspensionAt(st, col, heldPitch, holderCol, null, false, attacker, o.Pitch))
                {
                    ctx = HeldNoteFallsInsideTheLastBar(holderSlot, col) ? ctx with { PartnerHeldSuspension = true, IsLast = false } : ctx with { PartnerHeldSuspension = true };
                    GrammarParser.JudgedStrikePlace = PrevStartOf(attacker, col) is int sp1 && sp1 >= 0 ? CrotchetPlaceOf(sp1) : -1; if (SpannedPairRefuses(in ctx,
                            pairHoldsTheLowestTone: true, partnerAttacksHere: false))
                    { if (ProbeHeldOverTheArrival is not null) _spanPairWhy = string.Join(" + ", _lowestParser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.Full).Where(c => c.BasePenalty >= DissonanceRefusalRules.ViolationClassThreshold || _req.Weights.Refused?.Contains(c.RuleId) == true).Select(c => c.RuleId + " (" + System.Text.RegularExpressions.Regex.Replace(c.Detail, "[0-9]+", "n") + ")").Distinct()) + $"; the striker {Math.Abs(o.Pitch - heldPitch) % 12} semitones {(o.Pitch > heldPitch ? "above" : "below")} the held note [judged as the held note's suspension]"; Count("pair-spanned"); return false; }
                    Obligation? ob = null;
                    if (!TakeObligation(st, holderSlot, col, heldPitch, ref ob, out _))
                    { if (ProbeHeldOverTheArrival is not null) _spanPairWhy = "the held note's suspension, but its voice cannot be bound to fall by step"; Count("pair-spanned"); return false; }
                    if (ob is not null) (created ??= new List<Obligation>()).Add(ob);
                    Count("held-suspension-obligation");
                    continue;
                }
                // C98: the full judgment, through the shared pair rule.
                GrammarParser.JudgedStrikePlace = PrevStartOf(attacker, col) is int sp2 && sp2 >= 0 ? CrotchetPlaceOf(sp2) : -1; if (SpannedPairRefuses(in ctx,
                        pairHoldsTheLowestTone: true, partnerAttacksHere: false))
                { if (ProbeHeldOverTheArrival is not null) _spanPairWhy = string.Join(" + ", _lowestParser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.Full).Where(c => c.BasePenalty >= DissonanceRefusalRules.ViolationClassThreshold || _req.Weights.Refused?.Contains(c.RuleId) == true).Select(c => c.RuleId + " (" + System.Text.RegularExpressions.Regex.Replace(c.Detail, "[0-9]+", "n") + ")").Distinct()) + $"; the striker {Math.Abs(o.Pitch - heldPitch) % 12} semitones {(o.Pitch > heldPitch ? "above" : "below")} the held note [not its suspension: on a semibreve's start {OnSemibreveOnset(col)}, the striker's note when the held note began {(SoundingPitchAt(st, attacker, holderCol) is int was ? ((was - heldPitch) % 12 + 12) % 12 + " semitones above it" : "silent")}]"; Count("pair-spanned"); return false; }
            }
            return true;
        }

        /// <summary>The pair rule for a note ALREADY WRITTEN, judged against a tone a
        /// later voice would hold — marked so the grammar's probe can tell it from a
        /// candidate judging its own line.</summary>
        private bool SpannedPairRefuses(in CandidateContext ctx, bool pairHoldsTheLowestTone, bool partnerAttacksHere)
        {
            GrammarParser.JudgingWrittenStriker = true;
            try
            {
                return DissonanceRefusalRules.PairRefuses(_lowestParser, in ctx,
                    pairHoldsTheLowestTone, partnerAttacksHere, _req.Weights.Refused);
            }
            finally { GrammarParser.JudgingWrittenStriker = false; }
        }

        /// <summary>The attacker-perspective context for the spanned pair gate:
        /// the judgment the standing voice's attack at <paramref name="col"/>
        /// would have received against the holder's tone, had the holder been
        /// standing when it was placed. <see cref="PairContext"/> with the
        /// roles turned around — the ATTACKER is the grammar's candidate, the
        /// holder's sustained tone its reference.</summary>
        private CandidateContext SpannedAttackerContext(
            PhaseState st, int holderSlot, int holderPitch, int holderCol,
            int attackerSlot, int col, int attackerPitch)
        {
            var c = _columns[col];
            int prevAttack = PrevStartOf(attackerSlot, col);
            int? attackerPrev = prevAttack >= 0
                ? StandingPitch(st, attackerSlot, prevAttack) : null;
            int prevPrevAttack = prevAttack >= 0 ? PrevStartOf(attackerSlot, prevAttack) : -1;
            int? attackerPrevPrev = prevPrevAttack >= 0
                ? StandingPitch(st, attackerSlot, prevPrevAttack) : null;

            // The holder's tone at the attacker's previous onset: the held
            // note itself where that onset falls inside it, the holder's own
            // earlier note where one still sounded there, nothing across a rest.
            int? prevReference = null;
            if (prevAttack >= holderCol) prevReference = holderPitch;
            else if (prevAttack >= 0)
            {
                int mine = SoundingStartOf(holderSlot, prevAttack);
                if (mine >= 0 && _columns[mine].Start + SlotLength(holderSlot, mine)
                        > _columns[prevAttack].Start)
                    prevReference = StandingPitch(st, holderSlot, mine);
                // Probe: the same reading as in PairContext — the holder began its
                // note while the attacker's previous note sounded.
                if (ProbePrevReferenceAtNoteEnd) prevReference = holderPitch;
            }
            // C203 first amendment: a voice's first note after a rest has no vertical before.
            if (!ContiguousWithPrev(attackerSlot, col)) prevReference = null;

            // The suspension lookahead's reference (ISS-119): the held tone is
            // the KNOWN next reference where it still sounds at the attacker's
            // next onset; where it ends first, the next reference is unknown.
            long holderEnd = _columns[holderCol].Start + SlotLength(holderSlot, holderCol);
            int nextAttack = NextStartOf(attackerSlot, col);
            int? nextReference =
                nextAttack < _columns.Length && _columns[nextAttack].Start < holderEnd
                    ? holderPitch : null;

            bool freeIsUpper = attackerPitch != holderPitch
                ? attackerPitch > holderPitch
                : _registerRank[attackerSlot] < _registerRank[holderSlot];
            return new CandidateContext(
                CfPitch: holderPitch,
                CandidatePitch: attackerPitch,
                PrevCfPitch: prevReference,
                PrevFreePitch: attackerPrev,
                FreeIsUpper: freeIsUpper,
                IsFirst: IsOpeningAt(attackerSlot, col),
                // C109: a pair with a voice singing through a close inside a
                // point is not a closing pair there.
                IsLast: c.IsPhraseLast && !SingsThroughClose(attackerSlot, c.Phrase)
                    && !SingsThroughClose(holderSlot, c.Phrase),
                IsPenultimate: c.IsPhrasePenultimate && !SingsThroughClose(attackerSlot, c.Phrase)
                    && !SingsThroughClose(holderSlot, c.Phrase),
                Mode: _req.Mode,
                IsStrongPosition: _slotIsStrong[attackerSlot][col],
                PrevPrevFreePitch: attackerPrevPrev,
                NextCfPitch: nextReference,
                IsFirstSpecies: _writesOneToOne[attackerSlot],
                SubdivisionCount: _slotSubdivCount[attackerSlot][col] > 0
                    ? _slotSubdivCount[attackerSlot][col] : null,
                SubdivisionIndex: _slotSubdivIndex[attackerSlot][col] >= 0
                    ? _slotSubdivIndex[attackerSlot][col] : null,
                CandidateDurationChronons: SlotLength(attackerSlot, col),
                PrevOwnDurationChronons: prevAttack >= 0
                    ? SlotLength(attackerSlot, prevAttack) : null,
                FreeIsBottomRegister: _registerRank[attackerSlot] == MaxRegisterRank(),
                PhraseFinalPitch: _phraseFinalPitch[c.Phrase],
                MelodicStyle: _req.MelodicProfile,
                CadencePlanned: PinActive(attackerSlot, col, out _),
                // Ruling C26: the attacker's own rests break its line too.
                PrevIsContiguous: ContiguousWithPrev(attackerSlot, col),
                PrevPrevIsContiguous: prevAttack < 0
                    || ContiguousWithPrev(attackerSlot, prevAttack),
                // Ruling C153 first amendment: the rules of the weak minim, read
                // from the written attacker's side — the holder's tone is held
                // here by construction, and is the lowest where nothing sounding
                // lies below it.
                StrikePlace: _weakMinimRules != WeakMinimRules.None && PlaceInSemibreve(col) is int here && here >= 0
                    ? here : null,
                PrevStrikePlace: _weakMinimRules != WeakMinimRules.None && prevAttack >= 0
                    && PlaceInSemibreve(prevAttack) is int before && before >= 0 ? before : null,
                PartnerHeld: _weakMinimRules != WeakMinimRules.None,
                PartnerIsLowest: (_weakMinimRules & WeakMinimRules.ConsonantFourth) != 0
                    && PlaceInSemibreve(col) == GrammarParser.WeakMinimPlace
                    && attackerPitch > holderPitch && (attackerPitch - holderPitch) % 12 == 5
                    && holderPitch <= LowestSoundingAt(st, col),
                PartnerHoldsPastTheLine: (_weakMinimRules & WeakMinimRules.ConsonantFourth) != 0
                    && holderEnd > NextSemibreveLine(col),
                CandidateTiedOver: _weakMinimRules != WeakMinimRules.None && _slotRunsPast[attackerSlot][col],
                WeakMinimRules: _weakMinimRules,
                WeakMinimWithheld: _weakMinimRules != WeakMinimRules.None
                    && PlaceInSemibreve(col) == GrammarParser.WeakMinimPlace
                    ? WeakMinimWithheldAt(attackerSlot, col) : WeakMinimRules.None,
                PrevWeakMinimWithheld: _weakMinimRules != WeakMinimRules.None && prevAttack >= 0
                    && PlaceInSemibreve(prevAttack) == GrammarParser.WeakMinimPlace
                    ? WeakMinimWithheldAt(attackerSlot, prevAttack) : WeakMinimRules.None);
        }

        /// <summary>The classic modal spacing rule (2026-08-02, florid voices
        /// only — 1:1 keeps ModalRuleset's pair-blind charge). Among the
        /// candidate and the judged sounding voices, each REGISTRALLY ADJACENT
        /// pair the candidate forms should stay within a tenth (16 semitones) —
        /// except a pair containing the LOWEST sounding voice, where width is
        /// the style's norm: the upper voices lie close, the room is toward the
        /// bass. Charged progressively past the limit under the SpacingLimit
        /// slider at the pair-blind form's own scale, so the slider keeps its
        /// meaning. The pair-blind form cannot tell a wide-but-filled gap from
        /// an empty one and charged the outer pair even with a voice standing
        /// between (his 2026-08-02 report: "the current one is just plain
        /// wrong") — this form reads the whole sonority.</summary>
        /// <summary>The bottom-most register rank in the whole texture (ranks
        /// are dense over the voices that SOUND — free + sounding fixed, 0 =
        /// topmost; a silent scaffold occupies no rank).</summary>
        private int MaxRegisterRank()
        {
            int soundingFixed = 0;
            for (int f = 0; f < _req.FixedVoices.Count; f++)
                if (_req.FixedVoices[f].Sounding && !_req.FixedVoices[f].UserNotes) soundingFixed++;
            return _req.FreeSlots.Count + soundingFixed - 1;
        }

        /// <summary>What a planned figure requires of a decision. C113 adds
        /// <see cref="StrikerResolution"/>: the striker's note at the held
        /// voice's resolution column, a step or a leap from its strike note
        /// as the figure drew.</summary>
        private enum FigureRequirement { None, Preparation, Strike, Resolution, StrikeLeavesRoom, StrikerResolution }

        /// <summary>Ruling C105: a strike written before its held voice leaves
        /// that voice room — some pitch of the held voice's window, in the
        /// mode, at the planned dissonance against the strike, consonant
        /// against every other voice already written at the preparation (the
        /// striker's own note then included) and at the strike, with a step
        /// down below it, in the mode, consonant against every voice written at
        /// the resolution and against the strike. Consonance here is the
        /// planner's conservative reading (unison, thirds, fifth, sixths,
        /// octaves).</summary>
        private bool FigureLeavesRoom(PhaseState st, int f, int strike, bool drawnOnly = false)
        {
            var (plan, prepCol, strikeCol, resolutionCol) = _figures[f];
            var atPrep = new List<int>(4);
            var atStrike = new List<int>(4);
            var atResolution = new List<int>(4);
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                if (v == plan.HeldSlot) continue;
                if (SoundingPitchAt(st, v, prepCol) is int a) atPrep.Add(a);
                if (v == plan.StrikerSlot) continue;
                if (SoundingPitchAt(st, v, strikeCol) is int b) atStrike.Add(b);
                if (SoundingPitchAt(st, v, resolutionCol) is int c) atResolution.Add(c);
            }
            for (int fx = 0; fx < _req.FixedVoices.Count; fx++)
            {
                if (!_req.FixedVoices[fx].Sounding || !_req.FixedVoices[fx].JudgePairwise) continue;
                if (_fixedPitch[fx][prepCol] is int a) atPrep.Add(a);
                if (_fixedPitch[fx][strikeCol] is int b) atStrike.Add(b);
                if (_fixedPitch[fx][resolutionCol] is int c) atResolution.Add(c);
            }
            static bool Consonant(int x, int y) => (Math.Abs(x - y) % 12) is 0 or 3 or 4 or 7 or 8 or 9;
            var window = _req.FreeSlots[plan.HeldSlot].Window;
            for (int p = window.Lowest; p <= window.Highest; p++)
            {
                if (!_req.Mode.IsInMode(p) || !FigureAllows(f, FigureRequirement.Preparation, strike, p, drawnOnly)) continue;
                if (!atPrep.TrueForAll(x => Consonant(p, x)) || !atStrike.TrueForAll(x => Consonant(p, x))) continue;
                for (int r = p - 2; r <= p - 1; r++)
                    if (_req.Mode.IsInMode(r) && Consonant(r, strike) && atResolution.TrueForAll(x => Consonant(r, x)))
                        return true;
            }
            return false;
        }

        /// <summary>Ruling C105: the planned suspension figure whose requirement
        /// stands at (<paramref name="slot"/>, <paramref name="col"/>), or −1 —
        /// the held voice's preparation, where the striker's strike is already
        /// written (<paramref name="partner"/> = the strike); the striker's
        /// strike, where the held note is (= the held pitch); the held voice's
        /// resolution (= its preparation). A requirement whose partner is not
        /// yet written stands down; the later of the two notes carries it.</summary>
        private int FigureRequirementAt(PhaseState st, int slot, int col,
            out FigureRequirement kind, out int partner)
        {
            kind = FigureRequirement.None;
            partner = 0;
            if (ProbeFigureMode != 0) return -1;
            if (_figureAt.Count == 0 || !_figureAt.TryGetValue((slot, col), out int f) || _figureAbandoned[f])
                return -1;
            var (plan, prepCol, strikeCol, resolutionCol) = _figures[f];
            // C113: the striker's own note at the resolution column, a step
            // or a leap from its strike note as drawn — its own two notes,
            // so it stands whether or not the held voice is written yet.
            if (slot == plan.StrikerSlot && col == resolutionCol
                && plan.StrikerAtResolution != Suspensions.StrikerMotion.Hold)
            {
                if (!_startsHere[slot][strikeCol] || StandingPitch(st, slot, strikeCol) is not int strikeNote) return -1;
                kind = FigureRequirement.StrikerResolution;
                partner = strikeNote;
                return f;
            }
            // The striker written BEFORE the held voice (an earlier phase):
            // its strike must leave the held voice a note to hold.
            if (_committed[plan.HeldSlot] is null && st.Voices.IndexOf(plan.HeldSlot) < 0)
            {
                if (slot != plan.StrikerSlot || col != strikeCol) return -1;
                kind = FigureRequirement.StrikeLeavesRoom;
                return f;
            }
            // The figure stands only where the held voice took its shapes:
            // the sung preparation, then (for the strike and the resolution)
            // the suspension shape. Elsewhere the search let it go.
            int g = plan.GivenIndex;
            var held = _figureOf[plan.HeldSlot];
            if (held[g - 1] != GivenNoteRhythm.TwoNotesTied) return -1;
            if (col != prepCol && held[g] != GivenNoteRhythm.SuspensionAttack) return -1;
            if (slot == plan.HeldSlot && col == prepCol)
            {
                if (!_startsHere[plan.StrikerSlot][strikeCol]
                    || StandingPitch(st, plan.StrikerSlot, strikeCol) is not int strike) return -1;
                kind = FigureRequirement.Preparation;
                partner = strike;
                return f;
            }
            if (slot == plan.StrikerSlot && col == strikeCol)
            {
                if (StandingPitch(st, plan.HeldSlot, prepCol) is not int heldPitch) return -1;
                kind = FigureRequirement.Strike;
                partner = heldPitch;
                return f;
            }
            if (slot == plan.HeldSlot && col == resolutionCol)
            {
                if (StandingPitch(st, slot, prepCol) is not int prep) return -1;
                kind = FigureRequirement.Resolution;
                partner = prep;
                return f;
            }
            return -1;
        }

        /// <summary>Ruling C105: whether a candidate meets its figure's
        /// requirement — the resolution a semitone or a whole tone below the
        /// held note; the held note and the strike on the planned sides of
        /// each other at the planned dissonance (compound intervals reduced;
        /// the seventh and the second take either size, the mode deciding).</summary>
        private bool FigureAllows(int f, FigureRequirement kind, int partner, int pitch, bool drawnOnly = false)
        {
            if (kind == FigureRequirement.Resolution) return (partner - pitch) is 1 or 2;
            var plan = _figures[f].Plan;
            // C113: the striker at the resolution, from its strike note.
            if (kind == FigureRequirement.StrikerResolution)
                return plan.StrikerAtResolution == Suspensions.StrikerMotion.Step
                    ? Math.Abs(pitch - partner) <= 2
                    : Math.Abs(pitch - partner) > 2;
            int held = kind == FigureRequirement.Preparation ? pitch : partner;
            int strike = kind == FigureRequirement.Preparation ? partner : pitch;
            int d = held - strike;
            if (plan.HeldAbove ? d <= 0 : d >= 0) return false;
            int ic = Math.Abs(d) % 12;
            bool drawn = plan.Interval switch
            {
                Suspensions.SuspensionInterval.Fourth => ic == 5,
                Suspensions.SuspensionInterval.Seventh => ic is 10 or 11,
                Suspensions.SuspensionInterval.SecondOrNinth => ic is 1 or 2,
                Suspensions.SuspensionInterval.Tritone => ic == 6,
                _ => false,
            };
            if (drawn || drawnOnly) return drawn;
            // Any dissonance of the suspension vocabulary on the planned side:
            // held above, the fourth, the tritone, the seventh or the major
            // ninth; held below, the second or ninth.
            return plan.HeldAbove ? ic is 5 or 6 or 10 or 11 or 2 : ic is 1 or 2;
        }

        /// <summary>C105: how much cheaper a candidate ranks when it makes the
        /// figure's DRAWN dissonance rather than another of the vocabulary.</summary>
        private const double FigureDrawnIntervalPreference = 30.0;

        /// <summary>Ruling C105: whether a planned figure's striker must attack
        /// at the bar line of given note <paramref name="g"/>.</summary>
        private bool MustStrikeAt(int slot, int g)
            => _strikeAtGiven.Count > 0 && ProbeFigureMode != 1
               && _strikeAtGiven.TryGetValue((slot, g), out int f) && !_figureAbandoned[f];

        /// <summary>The plan's pinned tone at this decision, when THIS VOICE'S
        /// plan for the phrase is still active (rulings C19/C20; abandonment
        /// is per voice since 2026-08-04 — one voice's stuck pin no longer
        /// drops the other roles' coordination).</summary>
        private bool PinActive(int slot, int col, out int pitch)
        {
            pitch = 0;
            if (_pinnedPitch[slot][col] is not int p) return false;
            if (_planAbandoned[slot][PlanZoneAt(slot, col)]) return false;
            // C146 first amendment: the moving approach stands at the first of
            // its tones not yet given up, or nowhere once all are given up.
            if (MovingApproachAt(slot, _columns[col].GivenIndex) is { GivenUp: > 0 } moving
                && p == moving.Tones[0])
            {
                if (moving.GivenUp >= moving.Tones.Length) return false;
                p = moving.Tones[moving.GivenUp];
            }
            pitch = p;
            return true;
        }

        /// <summary>C146 first amendment (2026-11-19 night): the approach pin of the
        /// voice taking the piece's last major third. Refused past the limit, it moves
        /// to its next tone (the tones in order, the planned one first) and, when all
        /// are given up, leaves its place free while the voice's closing tone stays
        /// planned. Given is the given note it stands in. Ruling C181 (2026-12-11): the
        /// approach to a cadence's sharpened note moves the same way (<see cref="Sharpened"/>);
        /// so one per given note of a free slot, no longer one per slot.</summary>
        private sealed class MovingApproach(int given, int[] tones, bool sharpened)
        {
            public int Given { get; } = given;
            public int[] Tones { get; } = tones;
            /// <summary>Ruling C181: the approach to a cadence's sharpened note (else C146's
            /// approach to the piece's last major third).</summary>
            public bool Sharpened { get; } = sharpened;
            /// <summary>How many of the tones have been given up so far.</summary>
            public int GivenUp { get; set; }
        }
        private Dictionary<int, MovingApproach>?[] _movingApproach = Array.Empty<Dictionary<int, MovingApproach>?>();

        /// <summary>The moving approach of this slot standing in this given note; null where none.</summary>
        private MovingApproach? MovingApproachAt(int slot, int given)
            => slot >= 0 && slot < _movingApproach.Length && _movingApproach[slot] is { } bySlot
               && bySlot.TryGetValue(given, out var moving) ? moving : null;

        /// <summary>Whether the pin at this place is a moving approach whose tones are
        /// all given up (the place free, the voice's other planned tones standing).</summary>
        private bool ApproachLeftFree(int slot, int col)
            => MovingApproachAt(slot, _columns[col].GivenIndex) is { } moving
               && moving.GivenUp >= moving.Tones.Length
               && _pinnedPitch[slot][col] == moving.Tones[0];

        private void ResetMovingApproaches()
        {
            foreach (var bySlot in _movingApproach)
                if (bySlot is not null)
                    foreach (var moving in bySlot.Values) moving.GivenUp = 0;
        }

        /// <summary>Whether ANY voice's plan for the phrase still stands — the
        /// phrase-level readers (the ficta license, the semitone-arrival
        /// price) stand down while any part of the constructed close remains.</summary>
        private bool PhraseHasActivePlan(int phrase)
        {
            if (!_phrasePlanned[phrase]) return false;
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                if (!_planAbandoned[v][phrase]) return true;
            return false;
        }

        /// <summary>The imitation plan's pinned soggetto tone at this decision,
        /// when this voice's entry for the phrase is still active (C20,
        /// engine 8 Stage 1).</summary>
        private bool ImitationPinActive(int slot, int col, out int pitch)
        {
            pitch = 0;
            if (_imitationPinnedPitch[slot][col] is not int p) return false;
            if (_entryAbandoned[slot][EntryKeyAt(slot, col)]) return false;
            pitch = p;
            return true;
        }

        /// <summary>C20 (engine 8): a phase attempt DIED inside this phrase.
        /// A pinned entry can corner the search without its own enumeration
        /// ever emptying (its one candidate places fine and the failure lands
        /// downstream — with a seam limit of 0 the attempt floor-blocks in a
        /// handful of pops), so the empty-enumeration valve alone cannot keep
        /// the promise that a plan never dead-ends a piece. This one does:
        /// every imitation entry pinned in the dead phrase — AND in the phrase
        /// after it — is abandoned, and the caller retries WITHOUT spending an
        /// attempt. The successor is included because a death at a phrase's
        /// closing columns is recorded in THAT phrase while the binding pins
        /// stand just past the seam: the next phrase's entries (measured
        /// 2026-08-04, the four-voice build — the search thrashed a cadence
        /// zone for hundreds of arrivals against the successor's pinned
        /// opening, and relieving only the recorded phrase never touched
        /// them). Abandonment is monotone, so the retries terminate.</summary>
        /// <summary>Ruling C74: whether this decision's note overlaps any
        /// OTHER not-yet-committed voice's planned imitation tone — such a
        /// column is never memoized (mid-phase entry abandonment changes the
        /// future-pin gate's answer, and the memo key does not carry that
        /// state).</summary>
        private bool OverlapsForeignFuturePin(int slot, int col)
        {
            long s = _columns[col].Start;
            long e = s + SlotLength(slot, col);
            for (int fv = 0; fv < _req.FreeSlots.Count; fv++)
            {
                if (fv == slot || _committed[fv] is not null) continue;
                var spans = _futurePinSpans[fv];
                for (int i = 0; i < spans.Length; i++)
                {
                    if (spans[i].Start >= e) break;
                    if (spans[i].End > s) return true;
                }
                // C74 first amendment: cadence spans un-memoize the same way
                // (mid-run plan abandonment changes the gate's answer).
                var cadSpans = _futureCadencePinSpans[fv];
                for (int i = 0; i < cadSpans.Length; i++)
                {
                    if (cadSpans[i].Start >= e) break;
                    if (cadSpans[i].End > s) return true;
                }
            }
            return false;
        }

        /// <summary>Ruling C75: the corpus §4 dissonance predicate, judged
        /// against the sounding committed texture at one column — interval
        /// class 1 or 2 against any sounding voice, or a fourth/tritone above
        /// the lowest. Integer tests only; never the tension scalar (whose
        /// pair-sum grows with voice count, ISS-126).</summary>
        private bool IntervalDissonantAt(PhaseState st, int local, int u, int pitch)
        {
            int lowest = pitch; bool any = false;
            var others = RentOthers();
            SoundingOthers(st, local, u, others);
            try
            {
                foreach (var o in others)
                {
                    any = true;
                    int m = ((pitch - o.Pitch) % 12 + 12) % 12;
                    int ic = Math.Min(m, 12 - m);
                    if (ic is 1 or 2) return true;
                    if (o.Pitch < lowest) lowest = o.Pitch;
                }
            }
            finally { ReturnOthers(others); }
            if (!any) return false;
            return pitch > lowest && ((pitch - lowest) % 12) is 5 or 6;
        }

        /// <summary>C20 as amended by C74: a phase attempt DIED inside this
        /// phrase, and ONE pinned entry is abandoned to relieve it — the
        /// cheapest (fewest planned tones) among the dead phrase's and its
        /// successor's entries (his 2h rule), or the nearest to the death
        /// when the measured relief order says so. The successor is included
        /// because a death at a phrase's closing columns is recorded in THAT
        /// phrase while the binding pins stand just past the seam (measured
        /// 2026-08-04). The caller retries WITHOUT spending an attempt;
        /// termination: relief is monotone within an attempt (the C74 reset
        /// fires only when a fresh outer build SPENDS an attempt), and
        /// attempts are finite.</summary>
        private bool AbandonImitationEntriesInPhrase(JointVoiceSearchDeadEnd deadEnd, string site)
        {
            int bestSlot = -1, bestPhrase = -1, bestEntry = -1;
            long bestKey = long.MaxValue;
            for (int q = deadEnd.PhraseIndex; q <= deadEnd.PhraseIndex + 1; q++)
            {
                if (q < 0 || q >= _phraseCount) continue;
                for (int v = 0; v < _req.FreeSlots.Count; v++)
                {
                    if (!_req.SoggettoNotesKeptClear && _entryAbandoned[v][q]) continue;
                    int pinned = 0, itsKey = q;
                    long firstPinStart = long.MaxValue;
                    for (int u = 0; u < _columns.Length; u++)
                        if (_columns[u].Phrase == q && _imitationPinnedPitch[v][u] is not null && !_entryAbandoned[v][EntryKeyAt(v, u)])
                        {
                            pinned++;
                            if (_columns[u].Start < firstPinStart) { firstPinStart = _columns[u].Start; itsKey = EntryKeyAt(v, u); }
                        }
                    if (pinned == 0) continue;
                    int cost = !_req.SoggettoNotesKeptClear && _plannedEntryTones[v][q] > 0 ? _plannedEntryTones[v][q] : pinned;
                    // One comparable key per order: cost, or distance to the
                    // death; phrase then slot break ties deterministically.
                    long key = ReliefOrder == ImitationReliefOrder.Cheapest
                        ? cost
                        : Math.Abs(firstPinStart - deadEnd.OnsetChronons);
                    if (key < bestKey
                        || (key == bestKey && (q < bestPhrase || (q == bestPhrase && v < bestSlot))))
                    { bestKey = key; bestSlot = v; bestPhrase = q; bestEntry = itsKey; }
                }
            }
            if (bestSlot < 0) return false;
            _entryAbandoned[bestSlot][bestEntry] = true;
            _entryAbandonWhy[bestSlot][bestEntry] =
                $"relief[{deadEnd.Cause}, {(bestPhrase == deadEnd.PhraseIndex ? "own" : "successor")}]";
            Count("imitation-entry-abandoned");
            ProbeRelief?.Invoke(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"a statement given up (a whole attempt had ended)|{deadEnd.OnsetChronons / (Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4.0):0.##}|{deadEnd.PhraseIndex}|{deadEnd.VoiceName}|{_req.FreeSlots[bestSlot].Name}|"));
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Imitation relief: abandoned {_req.FreeSlots[bestSlot].Name}/phrase {bestPhrase + 1}"
                + $" ({_plannedEntryTones[bestSlot][bestPhrase]} planned tone(s)"
                + (bestPhrase == deadEnd.PhraseIndex ? ")" : ", successor)")
                + $" — {deadEnd.Cause} death at {deadEnd.VoiceName},"
                + $" phrase {deadEnd.PhraseIndex + 1}, {site}.");
            return true;
        }

        /// <summary>
        /// Ruling C14.2 (2026-08-03): the phrase CLOSES ON THE FINAL. At a
        /// voice's LAST attack inside the phrase-final given note, its tone
        /// answers for its pitch class — the phrase-final tone's class, or the
        /// fifth above it; the texture's bottom-register voice answers for the
        /// final's class itself. The measured defect was G-rooted closes under
        /// D finals: every pair perfect, the root wrong. Style-valued — charges
        /// only when the bag names <c>close-on-final</c>.
        /// </summary>
        private double CloseOnFinal(int slot, int pitch, int col,
            List<RuleViolation>? violations)
        {
            if (!_req.Weights.HasExplicitWeight(ModalRuleKeys.CloseOnFinal)) return 0;
            var c = _columns[col];
            if (!c.IsPhraseLast) return 0;
            if (SingsThroughClose(slot, c.Phrase)) return 0; // C109
            // Only the voice's last attack inside the final given note closes.
            int next = NextStartOf(slot, col);
            if (next < _columns.Length && _columns[next].GivenIndex == c.GivenIndex) return 0;
            if (_phraseFinalPitch[c.Phrase] is not int phraseFinal) return 0;

            int pc = ((pitch % 12) + 12) % 12;
            int finalPc = ((phraseFinal % 12) + 12) % 12;
            bool bottom = _registerRank[slot] == MaxRegisterRank();
            bool allowed = pc == finalPc || (!bottom && pc == (finalPc + 7) % 12);
            if (allowed) return 0;

            double weighted = _req.Weights.WeightFor(ModalRuleKeys.CloseOnFinal);
            if (weighted > 0)
                violations?.Add(new RuleViolation(ModalRuleKeys.CloseOnFinal, 0,
                    bottom
                        ? $"bottom voice closes the phrase off the final (pc {pc}, final pc {finalPc})"
                        : $"phrase close on neither the final nor its fifth (pc {pc}, final pc {finalPc})"));
            return weighted;
        }

        /// <summary>
        /// Ruling C18.2's priced companion (style-valued
        /// <c>cadence-semitone-arrival</c>): a phrase close should contain, in
        /// SOME voice, the rising-semitone arrival onto the closing tone — the
        /// role that makes the close sound intended rather than coincidental.
        /// Judged once per phrase, at the closing attack of the voice that
        /// COMPLETES the final sonority; a voice placed while others are still
        /// unwritten is never charged (the sonority is open, a later voice may
        /// supply the arrival).
        /// </summary>
        private double CadenceSemitoneArrival(
            int slot, int pitch, int col, List<Other> others, int? ownPrev,
            List<RuleViolation>? violations)
        {
            if (!_req.Weights.HasExplicitWeight(ModalRuleKeys.CadenceSemitoneArrival)) return 0;
            var c = _columns[col];
            if (!c.IsPhraseLast) return 0;
            if (SingsThroughClose(slot, c.Phrase)) return 0; // C109
            // A planned phrase's close is constructed, not judged for its
            // semitone supply (the Phrygian close legitimately has none).
            if (PhraseHasActivePlan(c.Phrase)) return 0;
            int next = NextStartOf(slot, col);
            if (next < _columns.Length && _columns[next].GivenIndex == c.GivenIndex) return 0;
            if (_phraseFinalPitch[c.Phrase] is not int phraseFinal) return 0;
            int freeOthers = 0;
            foreach (var o in others) if (o.IsFree) freeOthers++;
            if (freeOthers < _req.FreeSlots.Count - 1) return 0;

            int finalPc = ((phraseFinal % 12) + 12) % 12;
            bool Supplies(int tone, int? from)
                => from is int f && tone - f == 1 && ((tone % 12) + 12) % 12 == finalPc;
            bool supplied = Supplies(pitch, ownPrev);
            if (!supplied)
                foreach (var o in others)
                    if (Supplies(o.Pitch, o.Prev)) { supplied = true; break; }
            if (supplied) return 0;

            double weighted = _req.Weights.WeightFor(ModalRuleKeys.CadenceSemitoneArrival);
            if (weighted > 0)
                violations?.Add(new RuleViolation(ModalRuleKeys.CadenceSemitoneArrival, 0,
                    $"phrase closes with no voice arriving on the final by ascending semitone (final pc {finalPc})"));
            return weighted;
        }

        /// <summary>
        /// Ruling C16/C18.4's charged half (style-valued <c>cross-relation</c>):
        /// one form of a re-inflected tone sounding AGAINST the other form in
        /// another voice, or entering just after another voice leaves it. A
        /// price, not a wall — the sources avoid it strictly but instances
        /// exist; the same-voice chromatic step is the engine's refusal.
        /// </summary>
        private double CrossRelation(int pitch, List<Other> others, List<RuleViolation>? violations)
        {
            if (_chromaticPairLows.Count == 0) return 0;
            if (!_req.Weights.HasExplicitWeight(ModalRuleKeys.CrossRelation)) return 0;

            bool Pair(int a, int b)
                => (b == (a + 1) % 12 && _chromaticPairLows.Contains(a))
                || (a == (b + 1) % 12 && _chromaticPairLows.Contains(b));

            double total = 0;
            int pa = ((pitch % 12) + 12) % 12;
            foreach (var o in others)
            {
                int pb = ((o.Pitch % 12) + 12) % 12;
                if (Pair(pa, pb))
                {
                    double w = _req.Weights.WeightFor(ModalRuleKeys.CrossRelation);
                    total += w;
                    if (w > 0)
                        violations?.Add(new RuleViolation(ModalRuleKeys.CrossRelation, 0,
                            $"cross-relation: pitch class {pa} sounds against {pb}"));
                    continue;
                }
                if (o.Prev is int op && Pair(pa, ((op % 12) + 12) % 12))
                {
                    double w = _req.Weights.WeightFor(ModalRuleKeys.CrossRelation);
                    total += w;
                    if (w > 0)
                        violations?.Add(new RuleViolation(ModalRuleKeys.CrossRelation, 0,
                            $"cross-relation: pitch class {pa} enters just after {((op % 12) + 12) % 12} in another voice"));
                }
            }
            return total;
        }

        private double AdjacencySpacing(int slot, int pitch, List<Other> judged,
            List<RuleViolation>? violations, int col)
        {
            if (_writesOneToOne[slot] || judged.Count == 0) return 0;

            Other? above = null, below = null;
            foreach (var o in judged)
            {
                if (o.Pitch >= pitch) { if (above is null || o.Pitch < above.Value.Pitch) above = o; }
                else if (below is null || o.Pitch > below.Value.Pitch) below = o;
            }

            // The bass allowance keys on the texture's BOTTOM-MOST REGISTER,
            // not on who happens to sound lowest mid-construction — during the
            // soprano phase the cantus is momentarily the lowest sounding
            // voice, and reading it as "the bass" handed the soprano–cantus
            // pair the bass-side room it must not have.
            int bottomRank = MaxRegisterRank();
            bool candidateIsBottom = _registerRank[slot] == bottomRank;

            double total = 0;
            // 3.0 per semitone past the limit [DESIGNER]: the preset bags run
            // a 0–100 weight domain, so charges competing with them need this
            // magnitude — the pair-blind form's 0.3 was noise beside a
            // bagged rule's 10+. Florid-only, so no stored output moves.
            // Upper-adjacent pairs answer to the tenth (16); the pair touching
            // the BOTTOM voice gets the style's room toward the bass but not
            // unbounded room — a twelfth (19) [DESIGNER], past which the bass
            // has left the texture rather than grounded it.
            double weight = _req.Weights.WeightFor(ModalRuleKeys.SpacingLimit);
            if (above is Other up)
            {
                int limit = candidateIsBottom ? 19 : 16;
                if (up.Pitch - pitch > limit)
                {
                    total += weight * 3.0 * (up.Pitch - pitch - limit);
                    violations?.Add(new RuleViolation(ModalRuleKeys.SpacingLimit, col,
                        $"gap of {up.Pitch - pitch} semitones to the adjacent voice above (limit {limit})"));
                }
            }
            if (below is Other dn)
            {
                int limit = dn.RegisterRank == bottomRank ? 19 : 16;
                if (pitch - dn.Pitch > limit)
                {
                    total += weight * 3.0 * (pitch - dn.Pitch - limit);
                    violations?.Add(new RuleViolation(ModalRuleKeys.SpacingLimit, col,
                        $"gap of {pitch - dn.Pitch} semitones to the adjacent voice below (limit {limit})"));
                }
            }
            return total;
        }

        /// <summary>Ruling C96 (2026-10-30): the price on a unison — once per
        /// judged voice sounding the candidate's own pitch at its attack,
        /// whether that voice attacks with it or holds the tone. Palestrina's
        /// adjacent voices share a pitch 5.46% of their time together and the
        /// others 2.12% (PALESTRINA_ANALYSIS.md §3); before this price the
        /// search charged nothing for a unison and its adjacent voices shared
        /// a pitch 18% of the time. Florid voices only, like the spacing
        /// price, so every 1:1 output stays as it was. 300 is where the
        /// measured effect stops growing (plan §3.11: with the C97 closes,
        /// adjacent pairs 9.6%, the others 2.2–2.4%; 1000 gave the same);
        /// the session's choice, his to change.</summary>
        internal static double UnisonPricePerVoice = 300.0;

        private double UnisonPrice(int slot, int pitch, List<Other> judged)
        {
            if (_writesOneToOne[slot] || UnisonPricePerVoice <= 0) return 0;
            int sharing = 0;
            foreach (var o in judged)
                if (o.Pitch == pitch) sharing++;
            return sharing * UnisonPricePerVoice;
        }

        // ── Ruling C187 (2026-12-13, his Audit's approach to the cadence of measure 9: "ugly").

        /// <summary>Ruling C187: the price on a second leap in a row the same way (0 = none).
        /// Palestrina's voices make one in 0.48 of 100 pairs of moves, the program's made one in
        /// 2.3 to 2.5. Asked twice over where the two leaps together make neither a fifth nor an
        /// octave, the intervals most of Palestrina's make together.</summary>
        internal static double SecondLeapOneWayPrice = 800;

        /// <summary>Ruling C187 first amendment: the share of the places at which a second leap
        /// in a row the same way is refused, where the two together make neither a fifth nor an
        /// octave (0 = at none). Fitted: Palestrina's voices make such a pair in 0.148 of 100
        /// pairs of moves, the program's made it in 0.68 with the price alone and make it in
        /// 0.152 at this share.</summary>
        internal static double SecondLeapRefusedShare = 0.78;

        /// <summary>Ruling C187 first amendment: the same share where the two leaps together make
        /// a fifth (the triad's two thirds) or an octave (a fourth and a fifth). Fitted:
        /// Palestrina 0.332 in 100 pairs of moves, the program 0.47 with the price alone and
        /// 0.309 at this share.</summary>
        internal static double SecondLeapToFifthOrOctaveRefusedShare = 0.4;

        /// <summary>Ruling C187: the price on a note that puts a third voice on one and the same
        /// pitch (0 = none), beside the price on each unison. Palestrina's movements hold three
        /// voices on one pitch for a minim or more 1.6 times in 1,000 semibreves, the program's
        /// pieces held them there 8 to 12 times.</summary>
        internal static double ThirdVoiceOnOnePitchPrice = 1500;

        /// <summary>Ruling C187: the price on a note that leaves the chord under a cadence's
        /// sharpened note with two note names only where four voices sound, or that puts a third
        /// voice on one pitch there (0 = none). Of 2,014 such chords in Palestrina's movements 19
        /// hold two names only and none has the other three voices on one pitch; of the program's
        /// 13 to 35 in 100 and 5 to 15 in 100.</summary>
        internal static double CadenceChordTwoNamesPrice = 4000;

        private double SecondLeapPrice(in LineNoteFacts f, int pitch)
            => f.Florid && f.ContiguousWithPrevious && f.PreviousPitch is int prev && f.PitchBeforePrevious is int before
                ? SecondLeapPriceOf(prev - before, pitch - prev, SecondLeapOneWayPrice) : 0;

        /// <summary>Ruling C187: the price on the second of two moves (signed, in semitones)
        /// where both are leaps the same way: once where together they make a fifth or an
        /// octave, twice over elsewhere.</summary>
        internal static double SecondLeapPriceOf(int first, int second, double price)
        {
            if (price <= 0 || Math.Abs(first) <= 2 || Math.Abs(second) <= 2 || (first > 0) != (second > 0)) return 0;
            return Math.Abs(first + second) is 7 or 12 ? price : 2 * price;
        }

        private double ThirdVoiceOnOnePitch(int slot, int pitch, List<Other> judged)
        {
            if (_writesOneToOne[slot] || ThirdVoiceOnOnePitchPrice <= 0) return 0;
            int sharing = 0;
            foreach (var o in judged)
                if (o.Pitch == pitch) sharing++;
            return sharing >= 2 ? ThirdVoiceOnOnePitchPrice : 0;
        }

        /// <summary>Ruling C187: a sharpened note the piece's cadence plans hold (C sharp, F sharp
        /// or G sharp outside the mode), with the bar it is planned in: the voice that sings it,
        /// the bar's start and end, the pitch, and the plan's zone.</summary>
        private List<(int Slot, long Start, long End, int Pitch, int Zone)>? _sharpenedCadenceTones;

        private void ReadSharpenedCadenceTones(IReadOnlyList<VoiceEvent> cf)
        {
            _sharpenedCadenceTones = null;
            if (_req.CadencePlans is not { Count: > 0 } plans) return;
            foreach (var entry in plans)
                foreach (var vp in entry.Voices)
                {
                    if (vp.Slot < 0 || vp.Slot >= _req.FreeSlots.Count) continue;
                    foreach (var pin in vp.Pins)
                    {
                        if (pin.GivenIndex < 0 || pin.GivenIndex >= cf.Count) continue;
                        if (!LineRefusalRules.IsSharpenedTone(_req.Mode, pin.Pitch)) continue;
                        long end = _givenEnd[pin.GivenIndex];
                        (_sharpenedCadenceTones ??= new()).Add(
                            (vp.Slot, end - _givenLengthChronons[pin.GivenIndex], end, pin.Pitch, PlanZoneOf(entry)));
                    }
                }
        }

        /// <summary>Ruling C187: what the chord under a sharpened note makes of a candidate.
        /// <paramref name="thirdOnOnePitch"/> = it would be the third voice on one and the same
        /// pitch while the sharpened note sounds; <paramref name="twoNames"/> = with it, four
        /// voices would sound two note names only there and no voice is left to bring a third;
        /// <paramref name="doubles"/> = it adds no new name to a chord that still lacks one.
        /// <para>The chord is read at the moment the sharpened note sounds with the candidate.
        /// A sharpened note already written is read where the candidate strikes, or at the
        /// note's own start inside the candidate's length. One a cadence plan holds and its
        /// voice has not written yet is read in the middle of the bar it is planned in, the
        /// place the suspension resolves and the approach moves to it. A voice not yet written
        /// counts with the tone its own cadence plan gives it there, and as a voice still to
        /// come where the plan gives it none.</para></summary>
        private void CadenceChordVerdict(PhaseState st, int slot, int col, int pitch, long candStart, long candEnd,
            List<Other> others, out bool thirdOnOnePitch, out bool twoNames, out bool doubles)
        {
            thirdOnOnePitch = false; twoNames = false; doubles = false;
            _chordSecondDoubled = false; _chordNotOfTheChord = false;
            _chordSecondOverLowest = false;
            if (_writesOneToOne[slot] || LineRefusalRules.IsSharpenedTone(_req.Mode, pitch)) return;
            // A sharpened note sounding where the candidate strikes, planned or not.
            foreach (var o in others)
                if (o.IsFree && LineRefusalRules.IsSharpenedTone(_req.Mode, o.Pitch))
                    ReadCadenceChord(st, slot, o.FreeSlotOrFixed, o.Pitch, col, pitch, ref thirdOnOnePitch, ref twoNames, ref doubles);
            if (_sharpenedCadenceTones is null) return;
            foreach (var tone in _sharpenedCadenceTones)
            {
                if (tone.Start >= candEnd) continue;
                if (tone.End <= candStart || tone.Slot == slot) continue;
                int at = -1;
                bool planned = false;
                for (int u = ColumnAtOrAfter(tone.Start); u < _columns.Length && _columns[u].Start < tone.End; u++)
                    if (WrittenPitchAt(st, tone.Slot, u) == tone.Pitch) { at = u; break; }
                if (at < 0)
                {
                    if (IsWrittenAt(st, tone.Slot, tone.Start + (tone.End - tone.Start) / 2)) continue;
                    if (tone.Zone >= 0 && tone.Zone < _planAbandoned[tone.Slot].Length && _planAbandoned[tone.Slot][tone.Zone]) continue;
                    at = ColumnAtOrAfter(tone.Start + (tone.End - tone.Start) / 2);
                    planned = true;
                }
                if (at >= _columns.Length) continue;
                long moment = Math.Max(_columns[at].Start, candStart);
                if (moment >= candEnd || moment >= tone.End) continue;
                int when = ColumnAtOrAfter(moment);
                if (when >= _columns.Length || _columns[when].Start >= candEnd) continue;
                if (!planned && WrittenPitchAt(st, tone.Slot, when) != tone.Pitch) continue;
                if (!planned && when == col) continue; // read above, among the notes sounding
                ReadCadenceChord(st, slot, tone.Slot, tone.Pitch, when, pitch, ref thirdOnOnePitch, ref twoNames, ref doubles);
            }
        }

        private void ReadCadenceChord(PhaseState st, int slot, int sharpenedSlot, int sharpened, int when, int pitch,
            ref bool thirdOnOnePitch, ref bool twoNames, ref bool doubles)
        {
            static int Pc(int p) => ((p % 12) + 12) % 12;
            int names = 1 << Pc(sharpened), voices = 2, toCome = 0, samePitch = 0;
            int g = _columns[when].GivenIndex;
            int second = Pc(sharpened + 3);
            bool secondInUpper = false, secondInLowest = false;
            int lowestName = -1;   // the lowest voice's note name there, where it is known
            for (int f = 0; f < _req.FixedVoices.Count; f++)
                if (_req.FixedVoices[f].Sounding && _fixedPitch[f][when] is int fixedTone)
                { names |= 1 << Pc(fixedTone); voices++; if (fixedTone == pitch) samePitch++; if (Pc(fixedTone) == second) secondInUpper = true; }
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                if (v == slot || v == sharpenedSlot) continue;
                int? there = WrittenPitchAt(st, v, when);
                if (there is null && !IsWrittenAt(st, v, _columns[when].Start))
                {
                    there = PlannedCadenceToneAt(v, _columns[when].Start);
                    if (there is null)
                    {
                        if (_givenRemoved[v] is { } removed && g >= 0 && g < removed.Length && removed[g]) continue;
                        toCome++; voices++;
                        continue;
                    }
                }
                if (there is not int tonePitch) continue;
                names |= 1 << Pc(tonePitch); voices++;
                if (Pc(tonePitch) == second) { if (_registerRank[v] == MaxRegisterRank()) secondInLowest = true; else secondInUpper = true; }
                if (_registerRank[v] == MaxRegisterRank()) lowestName = Pc(tonePitch);
                if (tonePitch == pitch) samePitch++;
            }
            var (third, two, doubling) = CadenceChordOf(names, voices, toCome, samePitch, pitch);
            thirdOnOnePitch |= third; twoNames |= two; doubles |= doubling;
            // 2026-12-14: the candidate would be a second voice on the SECOND above the goal's
            // note (three semitones above the sharpened note) while another voice has it
            // there. Two cases, each drawn once for the bar, the same for every voice: the
            // other voice is one above the lowest (the chord "lowest on the fifth, the two
            // others on the second": Palestrina 2.8%), or it is the lowest voice itself
            // ("lowest on the second, the others on the second and the fourth": his 7.0%,
            // beside 24.2% with both others on the fourth). The lowest voice's own
            // candidate is not judged.
            if (Pc(pitch) == second && _registerRank[slot] != MaxRegisterRank())
            {
                if (secondInUpper && CadenceRoll(_req.Seed, g) < SecondDoubledUnderSharpenedNoteRefusedShare)
                    _chordSecondDoubled = true;
                else if (!secondInUpper && secondInLowest
                    && CadenceRoll(_req.Seed, g + 100003) < SecondOverTheLowestVoicesSecondRefusedShare)
                    _chordSecondDoubled = true;
                if (!secondInUpper && secondInLowest
                    && CadenceRoll(_req.Seed, g + 400009) < SecondOverTheLowestVoicesSecondPricedShare)
                    _chordSecondOverLowest = true;
            }
            // 2026-12-14: with the lowest voice on the fifth, a note name that is neither the
            // second nor the fifth.
            int fifth = Pc(sharpened + 8);
            if (_registerRank[slot] != MaxRegisterRank() && lowestName == fifth && Pc(pitch) != second && Pc(pitch) != fifth
                && CadenceRoll(_req.Seed, g + 200003) < OtherNamesOverTheFifthRefusedShare)
            {
                _chordNotOfTheChord = true;
            }
        }

        /// <summary>Ruling C187, the judgment itself. <paramref name="names"/> = the note names
        /// (a bit for each pitch class) of the sharpened note and of the other voices' tones
        /// known there; <paramref name="voices"/> = the voices that sound there, the candidate
        /// and the voices still to come counted; <paramref name="toCome"/> = the voices whose
        /// tone there is not known yet; <paramref name="samePitch"/> = the voices already on
        /// the candidate's own pitch. Nothing is said where fewer than four voices sound.</summary>
        internal static (bool ThirdOnOnePitch, bool TwoNames, bool Doubles) CadenceChordOf(
            int names, int voices, int toCome, int samePitch, int pitch)
        {
            if (voices < 4) return (false, false, false);
            int own = 1 << (((pitch % 12) + 12) % 12);
            int lacking = 3 - System.Numerics.BitOperations.PopCount((uint)(names | own));
            bool two = lacking > toCome;
            return (samePitch >= 2, two, !two && lacking > 0 && (names & own) != 0);
        }

        /// <summary>Ruling C187: what <see cref="CadenceChordTwoNamesPrice"/> says.</summary>
        private double CadenceChordPrice(PhaseState st, int slot, int col, int pitch, long candStart, long candEnd, List<Other> others)
        {
            if (CadenceChordTwoNamesPrice <= 0) return 0;
            CadenceChordVerdict(st, slot, col, pitch, candStart, candEnd, others, out bool third, out bool two, out bool doubles);
            return (third ? CadenceChordTwoNamesPrice : 0)
                 + (two ? CadenceChordTwoNamesPrice : doubles ? CadenceChordTwoNamesPrice / 2 : 0)
                 + (_chordSecondOverLowest && _formulaPhrase is not null && !ProbeFormulaChordRulesOff ? SecondOverTheLowestVoicesSecondPrice : 0);
        }

        /// <summary>Ruling C187, test switches for its measurement: a third voice on one pitch
        /// under a sharpened note is refused; four voices on two note names there are
        /// refused.</summary>
        internal static bool ThirdVoiceUnderSharpenedNoteRefused, TwoNamesUnderSharpenedNoteRefused;
        /// <summary>2026-12-14 (his order to bring the chord under the sharpened note to
        /// Palestrina's rate), in force with the two rules above in a piece whose cadences
        /// hold formulas: the share of the bars with a sharpened note in which a voice no
        /// formula governs is refused the SECOND above the goal's note where another voice
        /// has it there. Palestrina doubles that note at about 10 in 100 of his cadences
        /// (the formulas that do so hold that share); the program's free voices doubled it
        /// at 30 in 100. [DESIGNER] fitted, see ruling C188 eighth amendment (0.85) and ninth
        /// amendment (0.93: with the rules of the arrival in force 0.85 left 4.0 in 100).</summary>
        internal static double SecondDoubledUnderSharpenedNoteRefusedShare = 0.93;
        /// <summary>The same where the voice that has the second is the LOWEST voice (a voice
        /// above it would double the lowest voice's note). [DESIGNER] fitted with the share
        /// above.</summary>
        internal static double SecondOverTheLowestVoicesSecondRefusedShare = 0.0;
        /// <summary>In force with them: where the LOWEST voice is on the fifth under the sharpened
        /// note (a fourth below the goal, or a fifth above it), the share of those bars in which
        /// a voice no formula governs is refused every note name but the second and the fifth
        /// (Palestrina: 91 in 100 of his cadences with the lowest voice on the fifth have the
        /// two others on the second and the fifth; the program 70). [DESIGNER] fitted.</summary>
        internal static double OtherNamesOverTheFifthRefusedShare = 0.9;
        /// <summary>In force with them: the share of the bars at which four voices on two note
        /// names are refused (Palestrina keeps 0.8 in 100; refused always, the program kept
        /// 0.3, never refused 16.3). [DESIGNER] fitted.</summary>
        internal static double TwoNamesUnderSharpenedNoteRefusedShare = 0.97;
        // Set by ReadCadenceChord for the candidate being judged; cleared by CadenceChordVerdict.
        private bool _chordSecondDoubled, _chordNotOfTheChord, _chordSecondOverLowest;
        /// <summary>2026-12-14, afternoon (his order "make as many corrections as you can"):
        /// where the LOWEST voice has the second above the goal's note under the sharpened
        /// note, the share of those bars in which a voice no formula governs pays
        /// <see cref="SecondOverTheLowestVoicesSecondPrice"/> for that note name, so that it
        /// takes the fourth where the fourth can be sung (Palestrina: both others on the
        /// fourth at 24.2 in 100 of his cadences, the second and the fourth at 7.0; the
        /// program 11.6 and 23.7). A price and not a refusal: refused, those voices were left
        /// almost no note (see <see cref="SecondOverTheLowestVoicesSecondRefusedShare"/>).
        /// [DESIGNER] fitted, see ruling C188 ninth amendment.</summary>
        internal static double SecondOverTheLowestVoicesSecondPricedShare = 1.0;
        internal static double SecondOverTheLowestVoicesSecondPrice = 4000;
        /// <summary>The same afternoon: AT THE ARRIVAL of a cadence whose rising voice comes
        /// from a sharpened note and whose lowest voice arrives on the goal's note, four
        /// shares of the cadences at which a voice no formula governs is refused a note,
        /// each drawn once for the bar of the arrival. Degrees are counted from the goal's
        /// note; "the other voice" is the fourth voice, neither the rising nor the lowest.
        /// [DESIGNER] fitted, see ruling C188 ninth amendment.
        /// <para>The SIXTH (Palestrina: a sixth sounds there at about 5 in 100 of his
        /// cadences, the program 19).</para></summary>
        internal static double SixthAtTheCadenceArrivalRefusedShare = 0.7;
        /// <summary>The THIRD where the other voice has, or is asked, the third there (his two
        /// others both on the third: 1.5 in 100, the program 18).</summary>
        internal static double ThirdDoubledAtTheCadenceArrivalRefusedShare = 0.95;
        /// <summary>The FIFTH where the other voice has the fifth there (his: 0.3 in 100, the
        /// program 3.5).</summary>
        internal static double FifthDoubledAtTheCadenceArrivalRefusedShare = 0.9;
        /// <summary>The goal's own note where the other voice has the third or the goal's note, and the third
        /// where the other voice has the goal's note: the chord then has no fifth (his: 12.5
        /// in 100, the program 24).</summary>
        internal static double NoFifthAtTheCadenceArrivalRefusedShare = 0.4;

        /// <summary>Ruling C188 twelfth amendment (2026-12-16, his "both of these need to be
        /// brought within tolerance"): the lowest voice standing on the fifth, the share of the
        /// cadences at which a voice no formula governs is refused two moves Palestrina's voices
        /// all but never make there: from the FIFTH to the fifth in another octave (he: none; the
        /// program 4.7 in 100 cadences), and from the SECOND to the fifth where the other voice
        /// stood on the fifth, so that the two change places. Every move away from the fifth
        /// refused at 0.8 left 66 of 96 pieces; a price in the ranking changed nothing.
        /// [DESIGNER] fitted.</summary>
        internal static double PlacesChangedAtTheCadenceArrivalRefusedShare = 1.0;

        /// <summary>The judgment itself: degrees in semitones above the goal's note.</summary>
        internal static bool ChangesPlacesAtTheArrival(int before, int semitonesMoved, int at, int? otherBefore)
            => before == 7 ? at == 7 && semitonesMoved != 0 : before == 2 && at == 7 && otherBefore == 7;

        /// <summary>What the arrival of a cadence makes of a candidate that sounds at it: the
        /// name of the rule that refuses it (see
        /// <see cref="SixthAtTheCadenceArrivalRefusedShare"/> and the three after it), or
        /// null.</summary>
        private string? CadenceArrivalRefusal(PhaseState st, int slot, int pitch, long candStart, long candEnd)
        {
            if (_sharpenedCadenceTones is null || _writesOneToOne[slot] || _registerRank[slot] == MaxRegisterRank()) return null;
            static int Pc(int p) => ((p % 12) + 12) % 12;
            foreach (var tone in _sharpenedCadenceTones)
            {
                if (tone.Slot == slot || tone.End < candStart || tone.End >= candEnd) continue;
                if (tone.Zone >= 0 && tone.Zone < _planAbandoned[tone.Slot].Length && _planAbandoned[tone.Slot][tone.Zone]) continue;
                int when = ColumnAtOrAfter(tone.End);
                if (when >= _columns.Length || _columns[when].Start != tone.End) continue;
                int goal = Pc(tone.Pitch + 1);
                if (WrittenPitchAt(st, tone.Slot, when) is int risen && Pc(risen) != goal) continue;
                if (PlacesChangedAtTheCadenceArrivalRefusedShare > 0 && candStart == tone.End && when > 0 && Pc(pitch - goal) == 7
                    && WrittenPitchAt(st, slot, when - 1) is int ownBefore && Pc(ownBefore - goal) is 2 or 7
                    && CadenceRoll(_req.Seed, _columns[when].GivenIndex + 900007) < PlacesChangedAtTheCadenceArrivalRefusedShare)
                {
                    int? lowestBefore = null, otherBefore = null;
                    for (int v = 0; v < _req.FreeSlots.Count; v++)
                    {
                        if (v == slot || v == tone.Slot) continue;
                        int? degreeBefore = (WrittenPitchAt(st, v, when - 1)
                            ?? (IsWrittenAt(st, v, _columns[when - 1].Start) ? null : PlannedCadenceToneAt(v, tone.End - 1))) is int theirsBefore
                            ? Pc(theirsBefore - goal) : null;
                        if (_registerRank[v] == MaxRegisterRank()) { lowestBefore = degreeBefore; continue; }
                        otherBefore = degreeBefore;
                    }
                    if (lowestBefore == 7 && ChangesPlacesAtTheArrival(Pc(ownBefore - goal), pitch - ownBefore, Pc(pitch - goal), otherBefore))
                        return "places-changed-at-the-cadence-arrival";
                }
                int degree = Pc(pitch - goal);
                bool third = degree is 3 or 4, sixth = degree is 8 or 9;
                if (!third && !sixth && degree != 0 && degree != 7) continue;
                int? ToneThere(int v) => WrittenPitchAt(st, v, when)
                    ?? (IsWrittenAt(st, v, tone.End) ? null : PlannedCadenceToneAt(v, tone.End));
                bool lowestOnTheGoal = false, thirdThere = false, fifthThere = false, goalThere = false;
                for (int v = 0; v < _req.FreeSlots.Count; v++)
                {
                    if (v == slot || v == tone.Slot || ToneThere(v) is not int there) continue;
                    int theirs = Pc(there - goal);
                    if (_registerRank[v] == MaxRegisterRank()) lowestOnTheGoal = theirs == 0;
                    else if (theirs is 3 or 4) thirdThere = true;
                    else if (theirs == 7) fifthThere = true;
                    else if (theirs == 0) goalThere = true;
                }
                if (!lowestOnTheGoal) continue;
                int g = _columns[when].GivenIndex;
                string? rule = CadenceArrivalRuleOf(degree, thirdThere, fifthThere, goalThere);
                double share = rule switch
                {
                    "sixth-at-the-cadence-arrival" => SixthAtTheCadenceArrivalRefusedShare,
                    "third-doubled-at-the-cadence-arrival" => ThirdDoubledAtTheCadenceArrivalRefusedShare,
                    "fifth-doubled-at-the-cadence-arrival" => FifthDoubledAtTheCadenceArrivalRefusedShare,
                    "no-fifth-at-the-cadence-arrival" => NoFifthAtTheCadenceArrivalRefusedShare,
                    _ => 0,
                };
                int draw = rule switch
                {
                    "sixth-at-the-cadence-arrival" => 500009,
                    "third-doubled-at-the-cadence-arrival" => 600011,
                    "fifth-doubled-at-the-cadence-arrival" => 700001,
                    _ => 800011,
                };
                if (rule is not null && CadenceRoll(_req.Seed, g + draw) < share) return rule;
            }
            return null;
        }

        /// <summary>Ruling C188 ninth amendment, the judgment itself: the rule of the arrival
        /// that a note on <paramref name="degree"/> (semitones above the goal's note, 0 to
        /// 11) would break, given what the other voice (neither the rising nor the lowest)
        /// has there; null where none. The sixth; the third beside a third; the fifth
        /// beside a fifth; and a chord left without a fifth: the goal's note beside the
        /// third or beside the goal's note, or the third beside the goal's note.</summary>
        internal static string? CadenceArrivalRuleOf(int degree, bool thirdThere, bool fifthThere, bool goalThere)
        {
            bool third = degree is 3 or 4;
            if (degree is 8 or 9) return "sixth-at-the-cadence-arrival";
            if (third && thirdThere) return "third-doubled-at-the-cadence-arrival";
            if (degree == 7 && fifthThere) return "fifth-doubled-at-the-cadence-arrival";
            if ((degree == 0 && (thirdThere || goalThere)) || (third && goalThere)) return "no-fifth-at-the-cadence-arrival";
            return null;
        }

        /// <summary>A draw in [0, 1) that depends on the request's seed and a bar only, the
        /// same in every run and for every voice.</summary>
        private static double CadenceRoll(long seed, int bar)
        {
            ulong x = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL ^ (ulong)(bar + 1) * 0xC2B2AE3D27D4EB4FUL);
            x ^= x >> 29; x *= 0xBF58476D1CE4E5B9UL; x ^= x >> 32; x *= 0x94D049BB133111EBUL; x ^= x >> 29;
            return (x >> 11) / (double)(1UL << 53);
        }
        /// <summary>Test switch (not per thread): the two rules are not put in force by a
        /// piece's cadence formulas.</summary>
        internal static bool ProbeFormulaChordRulesOff;

        /// <summary>The first column that starts at or after <paramref name="chronons"/>.</summary>
        private int ColumnAtOrAfter(long chronons)
        {
            int lo = 0, hi = _columns.Length;
            while (lo < hi) { int mid = (lo + hi) / 2; if (_columns[mid].Start < chronons) lo = mid + 1; else hi = mid; }
            return lo;
        }

        /// <summary>The pitch a free voice's written note sounds at a column; null where it
        /// rests or is not written there yet.</summary>
        private int? WrittenPitchAt(PhaseState st, int v, int col)
        {
            int at = SoundingStartOf(v, col);
            if (at < 0 || _columns[at].Start + SlotLength(v, at) <= _columns[col].Start) return null;
            int li = st.Voices.IndexOf(v);
            return li >= 0 ? st.Assignment[li][at] : _committed[v]?[at];
        }

        /// <summary>Whether a free voice is written up to and over the moment (its note there,
        /// or its rest there, is known).</summary>
        private bool IsWrittenAt(PhaseState st, int v, long moment)
        {
            if (_committed[v] is not null) return true;
            int li = st.Voices.IndexOf(v);
            if (li < 0) return false;
            int col = ColumnAtOrAfter(moment);
            if (col >= _columns.Length) return false;
            int at = SoundingStartOf(v, col);
            return at >= 0 && st.Assignment[li][at] is not null;
        }

        /// <summary>The tone a voice's cadence plan gives it at the moment, where the plan still
        /// stands; null where it gives none, or more than one.</summary>
        private int? PlannedCadenceToneAt(int v, long moment)
        {
            int? tone = null;
            foreach (var sp in _futureCadencePinSpans[v])
            {
                if (sp.Start > moment) break;
                if (sp.End <= moment) continue;
                if (sp.Phrase >= 0 && sp.Phrase < _planAbandoned[v].Length && _planAbandoned[v][sp.Phrase]) continue;
                if (tone is int known && known != sp.Pitch) return null;
                tone = sp.Pitch;
            }
            return tone;
        }

        // ── Rulings C143 to C145 (2026-11-19, the Harmonic Flow thread), under C142:
        // his "for the classical polyphony idiom style, we want everything tuned to
        // weights and heuristics that meet that end" — that the agent's measured
        // figure meets Palestrina's, mode by mode. The values are the style's
        // SonorityProfile's; a style with no profile composes as before. What each
        // answers is measured in Design, etc\HARMONIC_FLOW_OURS_AGAINST_PALESTRINA.md
        // by Tests\Zylafaun.Tests\HarmonicFlowComparisonProbe.cs. Each Probe field,
        // when a test sets it, stands in place of the profile's value (0 = off).

        /// <summary>Probe: stands in place of the style's
        /// <see cref="SonorityProfile.ThirdInLowestVoicePrice"/> (ruling C144).</summary>
        internal static double? ProbeThirdInBassPrice;
        /// <summary>Probe: stands in place of the style's
        /// <see cref="SonorityProfile.TwoFormDegreePricePerBit"/> (ruling C145).</summary>
        internal static double? ProbeFormPricePerBit;
        /// <summary>Probe: stands in place of the style's
        /// <see cref="SonorityProfile.LastSonorityOtherTonesRefused"/> (ruling C143).</summary>
        internal static bool? ProbeLastSonorityOtherTonesRefused;
        /// <summary>Probe: stands in place of the style's
        /// <see cref="SonorityProfile.LastSonorityUnplannedMajorThirdPrice"/> (ruling C143).</summary>
        internal static double? ProbeLastSonorityUnplannedMajorThirdPrice;
        /// <summary>Probe: stands in place of the style's
        /// <see cref="SonorityProfile.LastSonorityUnplannedMajorThirdRefused"/> (ruling C147).</summary>
        internal static bool? ProbeLastSonorityUnplannedMajorThirdRefused;
        /// <summary>Test switch (C74 second amendment, 2026-11-20): true = the future-pin gate
        /// reads its interval as it did before the correction, the candidate minus the planned
        /// tone by pitch class, so that a candidate BELOW the planned tone has its fourths and
        /// fifths swapped. For the before side of a measurement only.</summary>
        internal static bool ProbeFuturePinAsBefore;
        /// <summary>Test switch (C74 third amendment, 2026-11-20): true = a fourth between the
        /// candidate and a planned tone standing at its given note's first attack is REFUSED,
        /// as it was before that amendment. For the before side of a measurement only.</summary>
        internal static bool ProbeFuturePinFourthRefused;

        /// <summary>What the future-pin gate makes of a free candidate against another voice's
        /// planned tone its note overlaps.</summary>
        internal enum FuturePinClash { None, Priced, Refused }

        /// <summary>The future-pin gate's judgment (C74, its first amendment for the cadence
        /// pins). No clash where the interval is a unison or octave, a third, a fifth or a
        /// sixth. A second, a seventh or a tritone is REFUSED where the planned tone stands at
        /// its given note's first attack (<paramref name="strong"/>) and the candidate could
        /// not be licensed when that voice is written (<paramref name="licensable"/>), and
        /// priced elsewhere. C74 third amendment (2026-11-20, his "yes" to the question put
        /// with the figures): a FOURTH is always priced, never refused. A fourth between two
        /// voices is a dissonance only where its lower tone is the lowest sounding, which the
        /// gate cannot know of a voice not yet written; the pair gate judges it when both
        /// voices stand. Refused, it cost the Phrygian close its major third (81% of 150
        /// pieces against 89 priced; Palestrina 100).</summary>
        internal static FuturePinClash FuturePinClashOf(int pitch, int planned, bool strong, bool licensable,
            bool lowerToneInLowestVoice = false)
        {
            int interval = FuturePinInterval(pitch, planned);
            if (interval is 0 or 3 or 4 or 7 or 8 or 9) return FuturePinClash.None;
            if (interval == 5 && !ProbeFuturePinFourthRefused && !ProbeFuturePinAsBefore
                && !(ProbeFuturePinFourthByVoice && lowerToneInLowestVoice)) return FuturePinClash.Priced;
            return strong && !licensable ? FuturePinClash.Refused : FuturePinClash.Priced;
        }

        /// <summary>Probe (2026-11-20, after the third amendment cost his stored agents a few
        /// seeds; test program only): a fourth is priced only between two voices neither of
        /// which is the lowest of all; where the fourth's LOWER tone belongs to the lowest
        /// voice (a fourth over the bass, a true dissonance) it is judged as the seconds and
        /// sevenths are, refused at a strong planned tone.</summary>
        internal static bool ProbeFuturePinFourthByVoice;

        /// <summary>C74 second amendment (2026-11-20, his "yes, correct it"): the future-pin
        /// gate's interval between a free candidate and another voice's planned tone is the
        /// UNSIGNED interval reduced to the octave, from the lower of the two tones to the
        /// higher, as <c>CadencePlanner.ConsonantWithChant</c> and the cadence planner's own
        /// test read theirs. Before, it was the candidate minus the planned tone by pitch
        /// class, which swapped fourths and fifths for a candidate BELOW the planned tone: D2
        /// or D3 under a planned A3 (a twelfth, a fifth) was refused as a fourth, and E3 under
        /// it (a fourth) admitted as a fifth. Thirds, sixths, seconds, sevenths and the tritone
        /// came out the same either way. Found where "Friday the 13th, #1" (the chant sounding)
        /// closed 3 of 32 pieces on a minor third: the final refused to the lowest voice under
        /// the inner voice's planned fifth.</summary>
        internal static int FuturePinInterval(int pitch, int planned)
            => ProbeFuturePinAsBefore
                ? ((pitch - planned) % 12 + 12) % 12
                : Math.Abs(pitch - planned) % 12;

        private double _thirdInBassPrice;
        private double _formPricePerBit;
        private SonorityProfile _formShares = new();   // set from the style when the search begins
        private bool _lastSonorityRuled;      // the style rules the last sonority, refusing or pricing
        private bool _lastSonorityRefuses;    // other tones refused there (else priced)
        private double _lastSonorityOtherTonePrice;
        private double _unplannedMajorThirdPrice;
        private bool _unplannedMajorThirdRefused;

        /// <summary>Ruling C147: whether the cadence plan gave THIS voice the tone
        /// <paramref name="pitch"/> (any octave) anywhere in the given note the column
        /// stands in (a closing attack may fall on a later column of that note than the
        /// plan's pin). The plan's own map is read, not whether its pin is still live: a
        /// voice the plan gave the major third keeps it open even where the search has
        /// given up the rest of its close.</summary>
        private bool PlanGaveThisVoice(int slot, int col, int pitch)
        {
            int given = _columns[col].GivenIndex;
            int first = col, last = col;
            while (first > 0 && _columns[first - 1].GivenIndex == given) first--;
            while (last + 1 < _columns.Length && _columns[last + 1].GivenIndex == given) last++;
            for (int c = first; c <= last; c++)
                if (_pinnedPitch[slot][c] is int planned && ((planned - pitch) % 12 + 12) % 12 == 0)
                    return true;
            return false;
        }

        /// <summary>Ruling C143, the second writing of a piece that could not be closed: with
        /// the refusal lifted, a voice closing the piece on a tone other than the closing
        /// tone, its fifth or its major third (the minor third among them) pays this price,
        /// so that such a close is tried last.</summary>
        private double LastSonorityOtherTonePrice(in LineNoteFacts lineFacts, int pitch)
            => _lastSonorityRuled && !_lastSonorityRefuses && LineRefusalRules.RefusesPieceEndOtherTone(lineFacts, pitch)
                ? _lastSonorityOtherTonePrice : 0;

        /// <summary>Ruling C143: the price on a voice closing the piece on the major third
        /// where the cadence plan did not put it there — so that the final and the fifth
        /// are tried first and the plan's draw (Palestrina's share of last sonorities with
        /// a major third, for the mode) still governs how often the third is heard.</summary>
        private double UnplannedMajorThirdPrice(in LineNoteFacts lineFacts, int pitch, bool pinnedHere)
            => _lastSonorityRuled && !pinnedHere && LineRefusalRules.IsPieceEndMajorThird(lineFacts, pitch)
                ? _unplannedMajorThirdPrice : 0;

        private bool[] _blockGiven = Array.Empty<bool>();   // [given]: inside a planned chordal block
        private double _blockTriadPrice;
        private int _blockVoices;                            // the voices the texture holds, free and sounding given

        /// <summary>Ruling C156 fourth amendment (an experiment on a switch): inside a
        /// planned chordal block, the price on a tone that keeps the sonority from being
        /// a complete major or minor triad (<see cref="Texture.ChordalBlockSonority.PriceShare"/>:
        /// the whole price where the tones standing cannot belong to one triad, or
        /// where every voice has its tone and fewer than three pitch classes stand; half
        /// where a third or later voice adds no new pitch class). It reads the column's
        /// given note and the voices judged with the candidate, nothing further back.</summary>
        private double BlockTriadPrice(int col, int pitch, List<Other> judged)
        {
            if (_blockTriadPrice <= 0) return 0;
            int given = _columns[col].GivenIndex;
            if (given < 0 || given >= _blockGiven.Length || !_blockGiven[given]) return 0;
            return _blockTriadPrice * Texture.ChordalBlockSonority.PriceShare(judged.Select(o => o.Pitch), pitch, _blockVoices);
        }

        /// <summary>Ruling C144: the price on a candidate that puts the THIRD of the
        /// sonority in the lowest sounding voice — the sonority, as far as it stands at
        /// the candidate's attack, holds a sixth over its lowest tone and no fifth over
        /// it, and the candidate is that lowest tone or that sixth. Florid voices only.</summary>
        private double ThirdInBassPrice(int slot, int pitch, List<Other> judged)
        {
            if (_thirdInBassPrice <= 0 || _writesOneToOne[slot] || judged.Count == 0) return 0;
            int lowest = pitch;
            foreach (var o in judged)
                if (o.Pitch < lowest) lowest = o.Pitch;
            int own = (pitch - lowest) % 12;
            bool sixth = own is 8 or 9, fifth = own == 7;
            foreach (var o in judged)
            {
                int iv = (o.Pitch - lowest) % 12;
                if (iv is 8 or 9) sixth = true; else if (iv == 7) fifth = true;
            }
            if (!sixth || fifth) return 0;
            return pitch == lowest || own is 8 or 9 ? _thirdInBassPrice : 0;
        }

        /// <summary>Ruling C145: the price, per bit, on EITHER form of a degree the mode
        /// holds in two forms (B flat beside B natural, or their transposed equals), by
        /// how rare that form is among the two in Palestrina's four-voice movements of
        /// the piece's mode (<see cref="SonorityProfile.TwoFormFlatShare"/>, the mode told
        /// by where the flat form stands above the final). A form is charged the bits of
        /// its share (minus log2), so the commoner form costs little and the rarer much.
        /// The gates that forbid a form where it would make a tritone stand untouched.
        /// Florid voices only.</summary>
        private double FormPrice(int slot, int pitch)
        {
            if (_formPricePerBit <= 0 || _writesOneToOne[slot]) return 0;
            var lows = _req.Mode.InflectionPairLows;
            if (lows.IsDefaultOrEmpty) return 0;
            int pc = ((pitch % 12) + 12) % 12;
            int low = lows.Contains(pc) ? pc : lows.Contains((pc + 11) % 12) ? (pc + 11) % 12 : -1;
            if (low < 0 || !_req.Mode.PitchClasses.Contains((low + 1) % 12)) return 0;
            double flatShare = _formShares.TwoFormFlatShare((((low - _req.Mode.Finalis) % 12) + 12) % 12);
            if (double.IsNaN(flatShare)) return 0;
            return _formPricePerBit * -Math.Log2(pc == low ? flatShare : 1 - flatShare);
        }

        /// <summary>Probe: the price, per bit, on how the ROOT moves from the sonority
        /// standing just before the candidate's attack to the sonority the candidate
        /// makes with the voices sounding beside it. The bits are how much rarer than a
        /// held root each kind of move is in Palestrina's four-voice Dorian movements
        /// (<see cref="RootMoveBits"/>): his roots move by a third in 18.0% of moves and
        /// by a fifth or fourth in 32.8%, ours 32.2% and 25.8%. Both sonorities are read
        /// as far as they stand when the candidate is weighed; a sonority of one pitch
        /// class has no root and takes no price. Florid voices only.</summary>
        internal static double ProbeRootMovePricePerBit;

        /// <summary>Bits by which each root move, folded to -5..+6 semitones (index
        /// move + 5), is rarer than a held root in his four-voice Dorian movements:
        /// held 23.6%, down a fifth 18.0, up a step 15.4, up a fifth 14.8, down a third
        /// 9.2, up a third 8.8, down a step 8.4, a tritone 1.9 — each kind's share
        /// taken whole for both of its semitone sizes.</summary>
        private static readonly double[] RootMoveBits =
        {
            0.68,        // -5: up a fifth (down a fourth)
            1.36, 1.36,  // -4, -3: down a third
            1.49, 1.49,  // -2, -1: down a step
            0.0,         //  0: the root stays
            0.62, 0.62,  // +1, +2: up a step
            1.43, 1.43,  // +3, +4: up a third
            0.39,        // +5: down a fifth (up a fourth)
            3.63,        // +6: a tritone
        };

        /// <summary>The root of the pitch classes in <paramref name="mask"/> (bit n =
        /// pitch class n) over the bass pitch class, read as the Harmonic Flow analyzer
        /// reads the plain cases: the lower tone of a fifth, nearest above the bass
        /// first; with no fifth, the lower tone of a third. -1 = no root (one pitch
        /// class, or only seconds and tritones).</summary>
        internal static int RootOfMask(int mask, int bassPc)
        {
            for (int k = 0; k < 12; k++)
            {
                int x = (bassPc + k) % 12;
                if ((mask >> x & 1) != 0 && (mask >> ((x + 7) % 12) & 1) != 0) return x;
            }
            for (int k = 0; k < 12; k++)
            {
                int x = (bassPc + k) % 12;
                if ((mask >> x & 1) != 0
                    && ((mask >> ((x + 4) % 12) & 1) != 0 || (mask >> ((x + 3) % 12) & 1) != 0)) return x;
            }
            return -1;
        }

        /// <summary>The root of the sonority standing in the column before
        /// <paramref name="col"/>, over every sounding voice; -1 = none.</summary>
        private int RootStandingBefore(PhaseState st, int col)
        {
            if (col <= 0) return -1;
            int mask = 0, lowest = int.MaxValue;
            for (int f = 0; f < _req.FixedVoices.Count; f++)
                if (_req.FixedVoices[f].Sounding && _fixedPitch[f][col - 1] is int p)
                { mask |= 1 << (((p % 12) + 12) % 12); if (p < lowest) lowest = p; }
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                if (SoundingPitchAt(st, v, col - 1) is int p)
                { mask |= 1 << (((p % 12) + 12) % 12); if (p < lowest) lowest = p; }
            return lowest == int.MaxValue ? -1 : RootOfMask(mask, ((lowest % 12) + 12) % 12);
        }

        /// <summary>Probe: in place of <see cref="RootMoveBits"/>'s eight kinds of move,
        /// the surprisal in bits of the candidate's root DEGREE after the two root
        /// degrees before it (the one before the last change of root, or -1 where there
        /// was none; the one standing; the candidate's) — set by a test to the Harmonic
        /// Flow window's own corpus tables for the piece's mode, so the search weighs a
        /// root by what Palestrina's ear would expect there. Priced at
        /// <see cref="ProbeRootMovePricePerBit"/> per bit. Null = the eight kinds.
        /// NOTE: the window's Prospect curve measures this same expectation, so with
        /// this set that curve is no longer an independent witness.</summary>
        internal static Func<int, int, int, double>? ProbeRootSurprisalBits;

        /// <summary>The root that stood before the last change of root at or before the
        /// column before <paramref name="col"/>, looking back at most 16 columns; -1 =
        /// none found.</summary>
        private int RootBeforeTheLastChange(PhaseState st, int col, int rootBefore)
        {
            for (int c = col - 1; c > 0 && c > col - 17; c--)
            {
                int r = RootStandingBefore(st, c);
                if (r >= 0 && r != rootBefore) return r;
            }
            return -1;
        }

        private double RootMovePrice(int slot, int pitch, List<Other> judged, int rootBefore, int rootBeforeThat = -1)
        {
            if (ProbeRootMovePricePerBit <= 0 || rootBefore < 0 || _writesOneToOne[slot] || judged.Count == 0) return 0;
            if (ProbeRootSurprisalBits is { } surprisal)
            {
                int m = 1 << (((pitch % 12) + 12) % 12), low = pitch;
                foreach (var o in judged)
                {
                    m |= 1 << (((o.Pitch % 12) + 12) % 12);
                    if (o.Pitch < low) low = o.Pitch;
                }
                int r = RootOfMask(m, ((low % 12) + 12) % 12);
                if (r < 0) return 0;
                int finalPc = ((_req.Mode.Finalis % 12) + 12) % 12;
                return ProbeRootMovePricePerBit * surprisal(
                    rootBeforeThat < 0 ? -1 : ((rootBeforeThat - finalPc) % 12 + 12) % 12,
                    ((rootBefore - finalPc) % 12 + 12) % 12,
                    ((r - finalPc) % 12 + 12) % 12);
            }
            int mask = 1 << (((pitch % 12) + 12) % 12), lowest = pitch;
            foreach (var o in judged)
            {
                mask |= 1 << (((o.Pitch % 12) + 12) % 12);
                if (o.Pitch < lowest) lowest = o.Pitch;
            }
            int root = RootOfMask(mask, ((lowest % 12) + 12) % 12);
            if (root < 0) return 0;
            int move = ((root - rootBefore) % 12 + 12) % 12;
            if (move > 6) move -= 12;
            return ProbeRootMovePricePerBit * RootMoveBits[move + 5];
        }

        /// <summary>The memo key's 4-bit code for the figure governing the
        /// given note a column sits in (C27 2b): 0 = none decided (cannot
        /// arise at an enumerated attack, kept as a safe default), else the
        /// shape's ordinal plus one.</summary>
        private int FigCode(int slot, int col)
            => _figureOf[slot][_columns[col].GivenIndex] is GivenNoteRhythm f
                ? (int)f + 1 : 0;

        /// <summary>This voice's own previous two notes — the notes it wrote,
        /// not the pitches standing at the previous two columns (with per-voice
        /// grids the two differ).</summary>
        /// <summary>The diatonic interval ordinal between two pitches on the
        /// request's mode scale (ruling C68): 1 = a unison, 2 = a second,
        /// 5 = a fifth, 8 = an octave. Counted as one plus the number of
        /// scale tones lying above the lower pitch up to and including the
        /// higher. A non-scale tone (plan-owned ficta, the raised cadential
        /// tone) is thereby counted as the scale degree it inflects, so a
        /// raised approach reads as its plain degree's ordinal.</summary>
        private (int? Prev, int? PrevPrev) OwnPrevious(PhaseState st, int local, int col)
        {
            int slot = st.Voices[local];
            int p1 = PrevStartOf(slot, col);
            if (p1 < 0) return (null, null);
            int? prev = st.Assignment[local][p1];
            int p2 = PrevStartOf(slot, p1);
            int? prevPrev = p2 >= 0 ? st.Assignment[local][p2] : null;
            return (prev, prevPrev);
        }

        // ── C85 Phase 3a: the run disciplines (2026-09-04) ───────────────────

        /// <summary>Whether this voice's attack at the column is a SHORT note
        /// — semiminim class or below, the engine counterpart of C84's "at
        /// most half the walking value" with the corpus's minim walking value
        /// (the same reading the 2a ladder uses).</summary>
        private bool AttackIsShort(int slot, int col)
            => MelodicValueClasses.ClassOf(SlotLength(slot, col))
                is MelodicValueClass.Fusa or MelodicValueClass.Semiminim;

        /// <summary>The run facts at one decision, pitch-independent (decided
        /// figures fix the attack lattice before pitch work, C27 2a): whether
        /// the attack sits INSIDE a run — a chain of three or more short
        /// attacks — and whether it is the ARRIVAL directly after one.
        /// Chaining reads attack adjacency in the lattice; a rest between
        /// attacks is not separately detected, an approximation stated in the
        /// C85 plan (runs of short notes rarely span one).</summary>
        private (bool InRun, bool IsArrival) RunContextAt(int slot, int col)
        {
            int back = 0;
            for (int c = PrevStartOf(slot, col); c >= 0; c = PrevStartOf(slot, c))
            {
                if (!AttackIsShort(slot, c)) break;
                back++;
                if (back >= 8) break;   // the census needs "3 or more", not the exact count
            }
            if (!AttackIsShort(slot, col))
                return (false, back >= 3);
            int forward = 0;
            for (int c = NextStartOf(slot, col); c < _columns.Length; c = NextStartOf(slot, c))
            {
                if (!AttackIsShort(slot, c)) break;
                forward++;
                if (forward >= 8) break;
            }
            return (back + 1 + forward >= 3, false);
        }

        /// <summary>C85 Phase 4a: the nearest DECIDED run end in ANOTHER voice
        /// within two of its own short-note slots before this column's start —
        /// the handoff opportunity (C84.2's two tranches) the style chooser
        /// scales quick initiation by. Returns the gap in the ending run's
        /// short-note slots: 0 = seamless, 1 or 2 = delayed; null = no such
        /// run end stands decided within reach. Reads only decided attacks,
        /// like every run reading here — a run end a later figure decision
        /// creates is not seen, so the detection undercounts and never
        /// invents. NO PITCH IS READ: the seam carries momentum, not the
        /// line (C84's measured finding), so nothing couples the seam's
        /// pitch interval. Static species voices' lattices are complete from
        /// the start and read the same way.</summary>
        private int? HandoffGapSlotsAt(int slot, int col)
        {
            long t0 = _columns[col].Start;
            int? best = null;
            for (int v = 0; v < _startsHere.Length; v++)
            {
                if (v == slot) continue;
                // the voice's last attack begun strictly before this column
                int c = SoundingStartOf(v, col);
                if (c >= 0 && _columns[c].Start >= t0) c = PrevStartOf(v, c);
                // walk back over non-short notes (an arrival tone after the
                // run): the run, if any, ended earlier. One long note already
                // spans two short slots, so the walk is short by geometry.
                for (int guard = 0; c >= 0 && !AttackIsShort(v, c) && guard < 4; guard++)
                    c = PrevStartOf(v, c);
                if (c < 0 || !AttackIsShort(v, c)) continue;
                long shortDur = SlotLength(v, c);
                if (shortDur <= 0) continue;
                long runEnd = _columns[c].Start + shortDur;
                if (runEnd > t0) continue;              // still sounding across us
                long gap = t0 - runEnd;
                int cls = gap == 0 ? 0
                    : gap <= shortDur ? 1
                    : gap <= 2 * shortDur ? 2 : -1;
                if (cls < 0) continue;
                // a run is three or more chained short attacks (C84.1)
                int k = 1;
                for (int p = PrevStartOf(v, c); p >= 0 && AttackIsShort(v, p) && k < 3;
                     p = PrevStartOf(v, p)) k++;
                if (k < 3) continue;
                // ...and it must have ENDED: the voice does not go on short
                // directly at the run's end...
                int nx = NextStartOf(v, c);
                if (nx < _columns.Length && AttackIsShort(v, nx)
                    && _columns[nx].Start == runEnd) continue;
                // ...nor stand undecided there — a dynamic voice whose figure
                // at the run-end given note is still open may yet continue
                // the run, so no opportunity is claimed from it.
                if (_dyn[v])
                {
                    int ge = _columns[c].GivenIndex;
                    while (ge < _givenCount && _givenEnd[ge] <= runEnd) ge++;
                    if (ge < _givenCount && !_givenRemoved[v][ge]
                        && _figureOf[v][ge] is null) continue;
                }
                if (best is not int b || cls < b) best = cls;
            }
            return best;
        }

        /// <summary>The three run disciplines, SOFT costs at corpus-fitted
        /// weights (his C85.3b): a leap inside a run, a direction change
        /// inside a run, a leap onto the run's arrival tone. Each charges
        /// ln(p/(1-p)) x the profile's DisciplineCostScale, where p is the
        /// profile's fitted majority share — the share drives the cost, the
        /// scale is the hand-set translation. Nothing here gates: a charged
        /// candidate still competes.</summary>
        private double RunDiscipline(int slot, int pitch, int col,
            (bool InRun, bool IsArrival) runCtx, int? ownPrev, int? ownPrevPrev,
            List<RuleViolation>? violations)
        {
            if (_req.RunProfile is not RunProfile rp) return 0;
            if (ownPrev is not int prev) return 0;
            if (!runCtx.InRun && !runCtx.IsArrival) return 0;
            double Fitted(double share) =>
                Math.Log(Math.Clamp(share, 0.5, 0.999) / (1 - Math.Clamp(share, 0.5, 0.999)))
                * rp.DisciplineCostScale;
            int iv = pitch - prev;
            if (runCtx.InRun)
            {
                if (Math.Abs(iv) > 2)
                {
                    double w = Fitted(rp.IntraRunStepShare);
                    violations?.Add(new RuleViolation(ModalRuleKeys.RunLeap, col,
                        $"leap of {iv} semitones inside a run (steps carry {rp.IntraRunStepShare:P1} of intra-run intervals)"));
                    return w;
                }
                if (ownPrevPrev is int pp)
                {
                    int s1 = Math.Sign(prev - pp), s2 = Math.Sign(iv);
                    if (s1 != 0 && s2 != 0 && s1 != s2)
                    {
                        double w = Fitted(1 - rp.TurnPerIntervalShare);
                        violations?.Add(new RuleViolation(ModalRuleKeys.RunTurn, col,
                            $"direction change inside a run ({rp.TurnPerIntervalShare:P1} of intra-run intervals turn)"));
                        return w;
                    }
                }
                return 0;
            }
            // the arrival directly after a run
            if (Math.Abs(iv) > 2)
            {
                double w = Fitted(rp.ArrivalByStepShare);
                violations?.Add(new RuleViolation(ModalRuleKeys.RunArrivalLeap, col,
                    $"leap of {iv} semitones onto a run's arrival ({rp.ArrivalByStepShare:P1} arrive by step)"));
                return w;
            }
            return 0;
        }

        /// <summary>Tier 0 + tier 1: window and obligation filter, categorical
        /// gate, penalty rank over every judged pair, truncation to the current
        /// adaptive K. <paramref name="refusalDetail"/> (Search Replay) collects
        /// one entry per rejected pitch when non-null; it observes only.
        /// In a single-voice phase the full ranked list is memoized on
        /// (onset, prev, prevPrev) — everything else it reads is static for the
        /// phase — so re-arrivals after backtracking stop recomputing it.</summary>
        // Returns the whole ranked list; <paramref name="offered"/> is how many of
        // its front entries this arrival offers (the adaptive K; 2026-11-06, where
        // a copied prefix used to be returned per decision).
        // <paramref name="own"/> is the decision's own list: the returned list
        // is it, filled here, or the memo's list where that stood unpriced.
        private List<(int Pitch, double Rank)> Enumerate(
            PhaseState st, int local, int col, out bool obligationBlocked, out int offered,
            List<(int Pitch, double Rank)> own, List<RefusedPitch>? refusalDetail = null)
        {
            // The partner lists are rented for the enumeration and returned
            // after it (2026-11-04); EnumerateCore is the enumeration itself.
            var others = RentOthers();
            var judged = RentOthers();
            try { return EnumerateCore(st, local, col, out obligationBlocked, out offered, own, refusalDetail, others, judged); }
            finally { ReturnOthers(judged); ReturnOthers(others); }
        }

        private List<(int Pitch, double Rank)> EnumerateCore(
            PhaseState st, int local, int col, out bool obligationBlocked, out int offered,
            List<(int Pitch, double Rank)> own,
            List<RefusedPitch>? refusalDetail, List<Other> others, List<Other> judged)
        {
            int slot = st.Voices[local];

            // Ruling C124: an APPROVED kept note is the decision's one candidate
            // and no gate judges it — the user approved it as it stood.
            if (KeptFixedAt(slot, col) && _keptPitch?[slot]?[col] is int fixedTone)
            {
                obligationBlocked = false;
                own.Clear();
                own.Add((fixedTone, 0.0));
                offered = 1;
                return own;
            }

            // A plan-pinned column is never memoized: abandonment (C19/C20)
            // changes its result and the key does not carry that state.
            // C27 2b: a DYNAMIC voice memoizes too — the key carries, beyond
            // the previous pitches, the previous two attack POSITIONS and the
            // FIGURES governing this column's given note and theirs, which
            // together determine everything figure-dependent the enumeration
            // reads (metric class, durations, contiguity, the closing-attack
            // tests, and — through the previous pitch and position — the
            // obligation standing here). A static voice's positions are
            // constant per column, so its key carries zeros and its entries
            // are exactly the pre-2a ones.
            bool memoUsable = st.EnumMemo is not null
                && ProbeRootSurprisalBits is null   // probe 2026-11-19: that price reads further back than the key carries
                && _pinnedPitch[slot][col] is null
                && _keptPitch?[slot]?[col] is null   // C123: a kept note enumerates itself alone
                && _imitationPinnedPitch[slot][col] is null
                // Ruling C105: a planned figure's column — its requirement
                // reads the partner's pitch and the figure's abandonment.
                && !_figureAt.ContainsKey((slot, col))
                // Ruling C74: a column whose note overlaps another voice's
                // planned tone is never memoized either — mid-phase entry
                // abandonment changes the future-pin gate's answer, and the
                // key does not carry that state.
                && !OverlapsForeignFuturePin(slot, col)
                // C207 third amendment: nor one of the top voice's, or of a voice under its highest
                // note, where the way down from that note is looked for in what the others sing next.
                && !(LooksAheadFromTheHighestNote && (_registerRank[slot] == 0 || TopNoteToGoOnFrom(st, slot, col) is not null))
                // Ruling C179: nor a column whose note is followed by the voice's own tone
                // of a close planned at a line ending (the look ahead reads whether that
                // close still stands).
                && !(_lineCloseZoneAt is not null && NextStartOf(slot, col) is int memoNext && memoNext < _columns.Length
                     && _pinnedPitch[slot][memoNext] is not null && PlanZoneAt(slot, memoNext) >= _phraseCount)
                // Ruling C188: nor one followed by the voice's own tone of a cadence formula,
                // nor one whose note could sound into a tone a plan requires of the voice.
                && !(NextStartOf(slot, col) is int memoNextTone && memoNextTone < _columns.Length
                     && _pinnedPitch[slot][memoNextTone] is not null && PlanZoneAt(slot, memoNextTone) is int memoZone
                     && memoZone < _phraseCount && (_planYielding[slot][memoZone] || _formulaPhrase?[memoZone] == true))
                && !NearOwnRequiredTone(slot, col)
                // Ruling C203: nor one followed by the voice's own note of a soggetto.
                && !(_req.SoggettoNotesKeptClear && NextStartOf(slot, col) is int memoSoggetto && memoSoggetto < _columns.Length
                     && _imitationPinnedPitch[slot][memoSoggetto] is not null);
            (int Onset, int Prev, int PrevPrev, int Positions, int Figures) memoKey = default;
            if (memoUsable)
            {
                var (prevPitch, prevPrevPitch) = OwnPrevious(st, local, col);
                int positions = 0, figures = 0;
                if (_dyn[slot])
                {
                    int p1 = PrevStartOf(slot, col);
                    int p2 = p1 >= 0 ? PrevStartOf(slot, p1) : -1;
                    positions = ((p1 + 1) << 16) | (p2 + 1);
                    figures = FigCode(slot, col)
                        | (p1 >= 0 ? FigCode(slot, p1) << 4 : 0)
                        | (p2 >= 0 ? FigCode(slot, p2) << 8 : 0);
                }
                memoKey = (col, prevPitch ?? int.MinValue, prevPrevPitch ?? int.MinValue,
                    positions, figures);
                if (st.EnumMemo!.TryGetValue(memoKey, out var hit))
                {
                    obligationBlocked = hit.ObligationBlocked;
                    if (refusalDetail is not null && hit.Detail is not null)
                        refusalDetail.AddRange(hit.Detail);
                    // C32 Phase B: the statement discount reads deeper trailing
                    // context than the memo key carries, so it applies OUTSIDE
                    // the memo — the memo stays a sound cache of the BASE
                    // ranking, and its hit rate is untouched. C57's repetition
                    // surcharges read deeper still and apply here too.
                    var hitPriced = ApplyRepetitionPricing(st, local, col,
                        ApplyFigureStatementPricing(st, local, col, hit.Ranked, own), own);
                    offered = AdaptiveOffer(st, local, col, hitPriced.Count);
                    return hitPriced;
                }
            }

            var window = _req.FreeSlots[slot].Window;
            SoundingOthers(st, local, col, others);
            int judgedLowest = int.MaxValue;
            foreach (var o in others)
                if (o.Judge) { judged.Add(o); judgedLowest = Math.Min(judgedLowest, o.Pitch); }
            // Probe (2026-11-19): the root standing just before this attack, read once
            // for the root-move price; -1 where the probe is off or no root stands.
            int probeRootBefore = ProbeRootMovePrices is not null ? StyleRootBefore(st, col)
                : ProbeRootMovePricePerBit > 0 ? RootStandingBefore(st, col) : -1;
            int probeRootBeforeThat = probeRootBefore >= 0 && ProbeRootSurprisalBits is not null
                ? RootBeforeTheLastChange(st, col, probeRootBefore) : -1;

            // Ruling C14.1 (2026-08-03): at a phrase's last or penultimate given
            // note a BELOW voice's floor reaches the phrase-final tone's lower
            // octave. The C11 florid window put its floor at a sixth under the
            // cantus's lowest tone — one semitone ABOVE the D an octave under
            // this cantus's D finals — so D-final phrases could never close on
            // D in the bass (measured: 0 of 12). A 1:1 window's floor already
            // contains the octave, so 1:1 output is unchanged by arithmetic.
            int windowLow = window.Lowest;
            {
                var cc = _columns[col];
                if (!_req.FreeSlots[slot].Above && _floorUnderThePhraseFinal
                    && (cc.IsPhraseLast || cc.IsPhrasePenultimate)
                    && _phraseFinalPitch[cc.Phrase] is int phraseFinal)
                    windowLow = Math.Min(windowLow, phraseFinal - 12);
                // Ruling C86: the plan/register reconciliation's relieved
                // floor — the deepest below slot only, throughout a phrase
                // the reconciliation flagged as edge-bound at its close.
                if (_req.BottomFloorReliefByPhrase is { } relief
                    && !_req.FreeSlots[slot].Above
                    && _registerRank[slot] == MaxRegisterRank()
                    && relief.TryGetValue(cc.Phrase, out int relievedFloor))
                    windowLow = Math.Min(windowLow, relievedFloor);
            }

            // Per-decision facts the C18 gates read (constant across the
            // candidate loop): the column, whether this voice is the texture's
            // bottom register, whether this attack is the voice's CLOSING
            // attack in a phrase-final given note, and its own previous tone.
            var colInfo = _columns[col];
            _censusPhrase = colInfo.Phrase;   // the per-phrase refusal census's cursor
            int lowestRank = MaxRegisterRank();
            bool bottomSlot = _registerRank[slot] == lowestRank;
            int nextAttack = NextStartOf(slot, col);
            // C109: a voice singing through a close inside a point is not
            // closing there.
            bool throughClose = SingsThroughClose(slot, colInfo.Phrase);
            bool closingAttack = colInfo.IsPhraseLast && !throughClose
                && !(nextAttack < _columns.Length
                     && _columns[nextAttack].GivenIndex == colInfo.GivenIndex);
            var (ownPrev, ownPrevPrev) = OwnPrevious(st, local, col);
            // C103: the voice's previous note where it was held over a
            // semibreve line into this attack, and the voice's position.
            int? heldOverPitch = HeldOverInto(st, local, col);
            int positionOfSlot = _registerRank[slot] == 0 ? 0 : bottomSlot ? 2 : 1;
            // 2026-11-05 (the peak terms): the phrase's maximum so far in this
            // voice, how many of its attacks touched it, and whether the voice's
            // previous note IS it — once per decision, only when a term is on.
            int? phraseMaxSoFar = null;
            int phraseMaxTouches = 0;
            bool prevIsPhraseMax = false;
            if ((_peakDepartureStepPreference != 0 || _peakRetouchPrice != 0)
                && colInfo.Phrase >= 0 && colInfo.Phrase < _phraseFirstCol.Length)
            {
                int phraseFirst = _phraseFirstCol[colInfo.Phrase];
                for (int c = phraseFirst; c < col; c++)
                {
                    if (!_startsHere[slot][c] || st.Assignment[local][c] is not int sung) continue;
                    if (phraseMaxSoFar is null || sung > phraseMaxSoFar) { phraseMaxSoFar = sung; phraseMaxTouches = 1; }
                    else if (sung == phraseMaxSoFar) phraseMaxTouches++;
                }
                prevIsPhraseMax = phraseMaxSoFar is int soFar && ownPrev == soFar
                    && PrevStartOf(slot, col) >= phraseFirst;
            }
            // C121 first amendment: the bottom voice's earlier attacks at or
            // below its drawn floor, over the whole piece so far — once per
            // decision, only when the price is on.
            int floorTouches = 0;
            int drawnFloor = _req.FreeSlots[slot].Window.Lowest;
            if (_bassFloorRetouchPrice != 0 && bottomSlot)
                for (int c = 0; c < col; c++)
                    if (_startsHere[slot][c] && st.Assignment[local][c] is int sung && sung <= drawnFloor)
                        floorTouches++;
            // The same count for the soprano's drawn ceiling.
            int ceilingTouches = 0;
            int drawnCeiling = _req.FreeSlots[slot].Window.Highest;
            // Ruling C206: with the notes there that its soggetti and cadences still bring.
            if (_topCeilingRetouchPrice != 0 && _registerRank[slot] == 0)
            {
                // Ruling C207: in a phrase planned to reach it, the notes of that phrase alone.
                bool here = ReachesItsHighestNote(slot, colInfo.Phrase);
                long until = here ? _columns[_phraseLastCol[colInfo.Phrase]].Start : long.MaxValue;
                for (int c = here ? _phraseFirstCol[colInfo.Phrase] : 0; c < col; c++)
                    if (_startsHere[slot][c] && st.Assignment[local][c] is int sung && sung >= drawnCeiling)
                        ceilingTouches++;
                foreach (var planned in _futurePinSpans[slot])
                    if (planned.Start > colInfo.Start && planned.Start <= until && planned.Pitch >= drawnCeiling && !EntryGivenUp(slot, planned.Phrase))
                        ceilingTouches++;
                foreach (var planned in _futureCadencePinSpans[slot])
                    if (planned.Start > colInfo.Start && planned.Start <= until && planned.Pitch >= drawnCeiling
                        && !(planned.Phrase >= 0 && planned.Phrase < _planAbandoned[slot].Length && _planAbandoned[slot][planned.Phrase]))
                        ceilingTouches++;
            }
            // C85 Phase 3a: pitch-independent run facts, once per decision.
            var runCtx = _req.RunProfile is null
                ? default : RunContextAt(slot, col);
            // C19/C20: a plan-pinned decision enumerates the planned tone and
            // nothing else. The pin bypasses the mode ban (the plan owns its
            // ficta) and the upper-voice cadence-leap refusal (the approved
            // fill leap, C20.4); every prev-dependent gate still judges it,
            // and a pin that keeps failing abandons its phrase's plan below.
            bool pinActive = PinActive(slot, col, out int pinnedTone);
            // C20 (engine 8): an imitation-pinned decision also enumerates one
            // tone — but unlike a cadence pin it bypasses NOTHING: the soggetto
            // tone is diatonic by construction and every gate keeps the last
            // word (the planner's own verification makes refusal rare). A
            // cadence pin on the same column took precedence in BuildGrid.
            int imitationTone = 0;
            bool imitationPin = !pinActive && ImitationPinActive(slot, col, out imitationTone);
            // Engine-abandonment diagnosis (2026-08-28): when an imitation pin
            // is active its sole candidate's refusals are always collected, so
            // the abandonment valve below can name the refusing gate in its
            // Inspector line. The caller's list is used when it asked for one;
            // the memo write further down still stores only the caller's list.
            var detail = refusalDetail
                ?? (imitationPin || (prevIsPhraseMax && ProbePeakDeparture is not null) || ProbeMoveChoice is not null || ProbeDecisionTrace is not null
                    || (pinActive && ProbeLastPhrasePinRefusals is not null && colInfo.Phrase == _phraseCount - 1)
                    || (pinActive && ProbeBetweenWrittenPinRefusals is not null)
                    || (pinActive && ProbeLineClosePinRefusals is not null)
                    || (pinActive && ProbeSharpenedApproachMoved is not null)
                    || (pinActive && (ProbeFormulaPinRefusals is not null || ProbeFormulaPinDetail is not null))
                    ? new List<RefusedPitch>() : null);
            // Ruling C74: the candidate note's own time span, for the
            // future-pin gate below (span-constant across the pitch loop).
            long candStart = colInfo.Start;
            long candEnd = candStart + SlotLength(slot, col);
            // Ruling C188 seventh amendment: the tone a cadence plan requires of this voice
            // through a stretch of time this note would sound in. The decision then
            // enumerates that tone and nothing else, as a planned tone's does (and bypasses
            // what a planned tone bypasses); a note long enough to sound in two stretches
            // of different tones is no candidate at all.
            // (A tone required by its note name, AnyOctave: every pitch of that name above
            // its bound is a candidate; the note must be a tone of every stretch it sounds in.)
            int requiredTone = int.MinValue, requiredZone = -1, requiredCount = 0;
            bool requiredClash = false, requiredFromItsStart = false;
            long requiredFrom = long.MaxValue;   // where the first such stretch begins
            (long Start, long End, int Pitch, int Zone, long HeldThrough, bool AnyOctave, int Above, bool HeldInto) requiredA = default, requiredB = default;
            if (_requiredTones?[slot] is { } requiredSpans && !pinActive && !imitationPin && _keptPitch?[slot]?[col] is null)
                foreach (var rt in requiredSpans)
                {
                    if (rt.Start >= candEnd) break;
                    if (rt.End <= candStart || _planAbandoned[slot][rt.Zone]) continue;
                    // Ruling C188 tenth amendment: a stretch the voice's note from before may be
                    // HELD INTO asks nothing of a note struck before the stretch that ends where
                    // the stretch ends (the stretch before it has already named that note).
                    if (rt.HeldInto && HeldOverTheArrivalAllowed && rt.Start > candStart && rt.End == candEnd) continue;
                    if (requiredCount == 0) { requiredA = rt; requiredTone = rt.Pitch; }
                    else if (requiredCount == 1) requiredB = rt;
                    else requiredClash = true;
                    requiredCount++;
                    requiredZone = rt.Zone;
                    requiredFrom = Math.Min(requiredFrom, rt.Start);
                    if (rt.Start >= candStart) requiredFromItsStart = true;
                    // A note may not be struck at the moment the tone is to be held through
                    // (a note of this length is then no candidate; the length before it changes).
                    if (rt.HeldThrough == candStart) requiredClash = true;
                }
            bool requiredHere = requiredCount > 0;
            bool RequiredAllows(int p) => (requiredCount < 1 || ToneAllows(requiredA, p)) && (requiredCount < 2 || ToneAllows(requiredB, p));
            if (requiredHere && !requiredClash)
            {
                // No pitch of the voice's range is a tone of every stretch: no note of this length.
                bool anyTone = false;
                for (int p = windowLow; p <= window.Highest && !anyTone; p++) anyTone = RequiredAllows(p);
                if (!anyTone) requiredClash = true;
            }
            if (requiredHere && detail is null && (ProbeFormulaPinRefusals is not null || ProbeFormulaPinDetail is not null))
                detail = new List<RefusedPitch>();
            // Ruling C98: the line refusals' facts at this decision, passed to
            // the shared rules a finished score's checker runs too. The
            // previous note's value and metric class are read only when the
            // voice has a previous note.
            int linePrevCol = PrevStartOf(slot, col);
            var lineFacts = new LineNoteFacts(
                Mode: _req.Mode,
                Florid: !_writesOneToOne[slot],
                PreviousPitch: ownPrev,
                ContiguousWithPrevious: linePrevCol >= 0 && ContiguousWithPrev(slot, col),
                PreviousValueClass: linePrevCol >= 0
                    ? MelodicValueClasses.ClassOf(SlotLength(slot, linePrevCol)) : default,
                PreviousOnMinimGrid: linePrevCol >= 0
                    && MetricClassOf(slot, linePrevCol) is AttackMetricClass.StrongMinim or AttackMetricClass.WeakMinim,
                AtPhraseLastOrPenultimate: !throughClose && (colInfo.IsPhraseLast || colInfo.IsPhrasePenultimate),
                IsClosingAttack: closingAttack,
                IsBottomVoice: bottomSlot,
                InLastPhrase: colInfo.Phrase == _phraseCount - 1,
                PhraseFinalPitch: _phraseFinalPitch[colInfo.Phrase],
                PhraseHasActivePlan: PhraseHasActivePlan(colInfo.Phrase),
                ChromaticPairLows: _chromaticPairLows,
                PitchBeforePrevious: linePrevCol >= 0 && ContiguousWithPrev(slot, linePrevCol) ? ownPrevPrev : null);
            // Ruling C179: the voice's NEXT note is a tone of a close planned at a line
            // ending, struck where this note ends. A candidate from which the line rules
            // refuse that tone (a banned leap, an upward leap from an accented crotchet, a
            // chromatic step) is refused here, where another note can be chosen, and not at
            // the planned tone, which has no other.
            int? plannedNextTone = null;
            int plannedNextCol = nextAttack;
            // Where the tone that follows is one a plan REQUIRES of the voice (below): its zone.
            int requiredAheadZone = -1;
            (long Start, long End, int Pitch, int Zone, long HeldThrough, bool AnyOctave, int Above, bool HeldInto) requiredAhead = default;
            bool formulaToneAhead = false;
            bool requiredAheadRefused = false;
            LineNoteFacts factsOfNextNote = default;
            // Ruling C188: the same where the voice's next note is a fixed tone of a
            // cadence that has a formula (the rising voice's, the lowest voice's); that
            // tone stands in the phrase's last bars, and is judged there as such.
            if (nextAttack < _columns.Length && candEnd == _columns[nextAttack].Start
                && _pinnedPitch[slot][nextAttack] is int nextTone
                && PlanZoneAt(slot, nextAttack) is int nextZone && !_planAbandoned[slot][nextZone]
                && (nextZone >= _phraseCount ? _lineCloseZoneAt is not null
                    : (_planYielding[slot][nextZone] || _formulaPhrase?[nextZone] == true) && !ProbeFormulaLookAheadOff))
            {
                plannedNextTone = nextTone;
                bool formulaTone = nextZone < _phraseCount;
                formulaToneAhead = formulaTone;
                factsOfNextNote = lineFacts with
                {
                    PitchBeforePrevious = lineFacts.ContiguousWithPrevious ? ownPrev : null,
                    ContiguousWithPrevious = true,
                    PreviousValueClass = MelodicValueClasses.ClassOf(SlotLength(slot, col)),
                    PreviousOnMinimGrid = MetricClassOf(slot, col) is AttackMetricClass.StrongMinim or AttackMetricClass.WeakMinim,
                    AtPhraseLastOrPenultimate = formulaTone && !throughClose
                        && (_columns[nextAttack].IsPhraseLast || _columns[nextAttack].IsPhrasePenultimate),
                    IsClosingAttack = false,
                };
            }
            // Ruling C188 seventh amendment: and where this note ends at the start of a
            // stretch through which a plan requires another tone of the voice: its next
            // note is that tone.
            else if (!requiredHere && !pinActive && !imitationPin && !ProbeFormulaLookAheadOff
                && _requiredTones?[slot] is { } stretchesAhead)
                foreach (var rt in stretchesAhead)
                {
                    if (rt.Start > candEnd) break;
                    if (rt.Start != candEnd || _planAbandoned[slot][rt.Zone]) continue;
                    plannedNextTone = rt.Pitch;
                    requiredAhead = rt;
                    requiredAheadZone = rt.Zone;
                    formulaToneAhead = true;
                    plannedNextCol = ColumnAtOrAfter(candEnd);
                    factsOfNextNote = lineFacts with
                    {
                        PitchBeforePrevious = lineFacts.ContiguousWithPrevious ? ownPrev : null,
                        ContiguousWithPrevious = true,
                        PreviousValueClass = MelodicValueClasses.ClassOf(SlotLength(slot, col)),
                        PreviousOnMinimGrid = MetricClassOf(slot, col) is AttackMetricClass.StrongMinim or AttackMetricClass.WeakMinim,
                        AtPhraseLastOrPenultimate = !throughClose && plannedNextCol < _columns.Length
                            && (_columns[plannedNextCol].IsPhraseLast || _columns[plannedNextCol].IsPhrasePenultimate),
                        IsClosingAttack = false,
                    };
                    break;
                }

            // Ruling C203: and where the voice's next note is the soggetto's, the pitch of
            // which is chosen already: a candidate that does not lead onto it comes last. It
            // is not refused, so the note before a soggetto never leaves the search without one.
            int? soggettoNoteNext = null;
            if (_req.SoggettoNotesKeptClear && plannedNextTone is null && !pinActive && !imitationPin && !requiredHere
                && nextAttack < _columns.Length && candEnd == _columns[nextAttack].Start
                && ImitationPinActive(slot, nextAttack, out int soggettoTone))
            {
                soggettoNoteNext = soggettoTone;
                factsOfNextNote = lineFacts with
                {
                    PitchBeforePrevious = lineFacts.ContiguousWithPrevious ? ownPrev : null,
                    ContiguousWithPrevious = true,
                    PreviousValueClass = MelodicValueClasses.ClassOf(SlotLength(slot, col)),
                    PreviousOnMinimGrid = MetricClassOf(slot, col) is AttackMetricClass.StrongMinim or AttackMetricClass.WeakMinim,
                    IsClosingAttack = false,
                };
            }

            // Ruling C105: a planned suspension figure's requirement here, where
            // the partner's pitch it reads is already written.
            int figure = FigureRequirementAt(st, slot, col, out var figureKind, out int figurePartner);
            // Ruling C113: at a suspension's resolution, the partner's note
            // this voice may not take in unison (and pays for at an octave),
            // and — where this voice struck the suspension — its own strike
            // note, for the leap price.
            var resolution = ResolutionPartnersAt(st, local, col, others);
            // Ruling C114, the striker's side: whether this voice's previous
            // note struck a dissonance against another voice's held note that
            // ends at this column — its entry, the strike note and length.
            var ownStrikeFacts = _strikeExitOff ? null : StrikeExitFactsAt(st, local, col, others);
            int struckOverHeld = ProbeStruckOverHeldNotDownPrice is null ? 0 : StruckOverHeldLowestBefore(st, local, col);
            // Ruling C156 seventh amendment: whether this voice leaves the root of a
            // diminished triad here, and what the other voices sound through the
            // candidate's note, once per decision.
            bool leavesDiminishedRoot = _diminishedAdmitted && _diminishedRootRises != 0
                && LeavesDiminishedRoot(st, local, col, ownPrev);
            if (_diminishedAdmitted) ReadDiminishedSpan(st, local, col, candEnd);

            // Where the memo will keep the list, it is built in the scratch and
            // copied once; elsewhere it is built in the decision's own list and
            // kept as it stands (2026-11-06).
            var ranked = memoUsable ? _rankedScratch : own;
            _parallelHeldScratch.Clear();
            _suspenderScratch.Clear();
            _middleSuspenderScratch.Clear();
            _heldSuspenderScratch.Clear();
            ranked.Clear();
            // Probe (2026-11-07): the inner voice's unison with the cantus held
            // aside, kept only where nothing else survives (the forced case).
            (int Pitch, double Rank)? heldInnerUnison = null;
            bool anyInWindowAfterObligation = false;
            int loopLow = pinActive ? pinnedTone : imitationPin ? imitationTone : windowLow;
            int loopHigh = pinActive ? pinnedTone : imitationPin ? imitationTone : window.Highest;
            // Ruling C203 first amendment: at a statement's first note, each pitch it may stand on.
            var statementHere = imitationPin ? StatementBeginningAt(slot, col) : null;
            int statementStoodAt = statementHere?.At ?? 0;
            if (statementHere is not null)
            {
                loopLow = statementHere.Pitches.Min(p => p[0]);
                loopHigh = statementHere.Pitches.Max(p => p[0]);
            }
            // C174: read once for the decision, at the first candidate that asks.
            int? closedUponInside = null;
            // Ruling C179: the zone of the close planned at a line ending that refused a
            // candidate of this decision (-1 = none did).
            int lineCloseGateZone = -1;
            string lineCloseGate = "";
            // Ruling C123: a kept note is the decision's one pitch, over any plan's.
            if (_keptPitch?[slot]?[col] is int keptTone) { loopLow = keptTone; loopHigh = keptTone; }
            // Ruling C188 seventh amendment: a required tone is the decision's one pitch.
            if (requiredHere && requiredClash) { loopLow = 1; loopHigh = 0; }
            var triadsAhead = ReadTriadsAhead(st, local, col, candEnd);   // ruling C199
            for (int pitch = loopLow; pitch <= loopHigh; pitch++)
            {
                if (statementHere is not null)
                {
                    int onPitch = statementHere.BeginningOn(pitch);
                    if (onPitch < 0) continue;
                    PutOn(statementHere, onPitch);
                    imitationTone = pitch;
                }
                if (requiredHere && !RequiredAllows(pitch)) continue;
                if (!ObligationAllows(st, slot, col, pitch))
                { detail?.Add(new RefusedPitch(pitch, ProbeHeldOverTheArrival is null ? "obligation-restricted" : $"obligation-restricted (this note {(BindingObligation(st, slot, col)?.StruckPitch is int owed ? owed - pitch : 0)} semitones below the note the voice must fall a step from; that note struck or held at crotchet place {(BindingObligation(st, slot, col) is { } bo ? CrotchetPlaceOf(bo.AfterCol) : -1)}, {(BindingObligation(st, slot, col) is { } bo2 ? col - bo2.AfterCol : 0)} columns before)")); continue; }
                anyInWindowAfterObligation = true;
                // Ruling C179: the planned tone that follows must be reachable from here.
                if (plannedNextTone is int toPlanned && !pinActive && !imitationPin && !requiredHere
                    // (A note already on the required tone may be struck again there; that
                    // is the note's length to judge, not its pitch.)
                    && !(requiredAheadZone >= 0 && ToneAllows(requiredAhead, pitch)))
                {
                    var onward = factsOfNextNote with { PreviousPitch = pitch };
                    static bool LineRefuses(in LineNoteFacts from, int tone) => LineRefusalRules.RefusesMelodicInterval(from, tone)
                        || LineRefusalRules.RefusesSharpenedToneLeap(from, tone)
                        || LineRefusalRules.RefusesTwoLeapsOneWay(from, tone)
                        || LineRefusalRules.RefusesHighNoteLaw(from, tone)
                        || LineRefusalRules.RefusesChromaticStep(from, tone);
                    // Ruling C188 tenth amendment: before a tone of a cadence formula, the
                    // candidate may STRIKE a dissonance against a note another voice holds
                    // from before and ends where that tone begins (ruling C114's own reading
                    // of a strike) only where the exit rule licenses the move from it onto
                    // the tone. (Until then such a candidate was written, the tone that had
                    // to follow was refused, and after a few such dead ends the voice's
                    // part of the formula was given up.)
                    bool owesExit = false;
                    if (formulaToneAhead && !_strikeExitOff && !ProbeFormulaExitLookAheadOff && plannedNextCol < _columns.Length)
                    {
                        int lowestNow = pitch;
                        foreach (var o in others) if (o.Judge && o.Pitch < lowestNow) lowestNow = o.Pitch;
                        long toneStart = _columns[plannedNextCol].Start;
                        for (int v = 0; v < _req.FreeSlots.Count && !owesExit; v++)
                        {
                            if (v == slot) continue;
                            int heldSince = SoundingStartOf(v, col);
                            if (heldSince < 0 || heldSince >= col || StandingPitch(st, v, heldSince) is not int toneHeldThere) continue;
                            if (_columns[heldSince].Start + SlotLength(v, heldSince) != toneStart) continue;
                            owesExit = AnalyzerDissonant(toneHeldThere, pitch, lowestNow);
                        }
                    }
                    bool ExitLicensed(int tone)
                    {
                        if (!owesExit) return true;
                        var licence = GrammarParser.ExitLicence(
                            ownPrev is int exitCameFrom && lineFacts.ContiguousWithPrevious ? pitch - exitCameFrom : null,
                            tone - pitch, candEnd - candStart, bottomSlot, _req.MelodicProfile,
                            strikePlace: PlaceInSemibreve(col), weakMinimRules: _weakMinimRules,
                            weakMinimWithheld: WithheldAtWeakMinim(slot, col));
                        return licence is not null && !_req.Weights.Refuses(licence.Value.RuleId);
                    }
                    // Ruling C188 tenth amendment: where the required note ahead is one the
                    // voice holds over the arrival and then falls from (the fourth, falling
                    // to the third), the note before it is not the fall's own note in its
                    // other form: F natural, G held, F sharp is the turn the rule of the
                    // inflected return refuses, and it was found only when the fall was
                    // struck, the held note standing (measured 2026-12-14: the commonest
                    // dead end after a held note).
                    int fallNameAhead = -1;
                    if (requiredAheadZone >= 0 && ProbeInflectedReturnRefused && HeldOverTheArrivalAllowed
                        && _requiredTones?[slot] is { } aheadStretches)
                        foreach (var after in aheadStretches)
                            if (after.Zone == requiredAheadZone && after.HeldInto && after.Start == requiredAhead.End
                                && (after.Pitch - requiredAhead.Pitch) % 12 != 0)
                                fallNameAhead = (after.Pitch % 12 + 12) % 12;
                    bool TurnsOntoTheFallsOtherForm(int held)
                    {
                        if (fallNameAhead < 0 || Math.Abs(held - pitch) is not (1 or 2)) return false;
                        int fall = ((held - 1) % 12 + 12) % 12 == fallNameAhead ? held - 1
                            : ((held - 2) % 12 + 12) % 12 == fallNameAhead ? held - 2 : int.MinValue;
                        return fall != int.MinValue && Math.Abs(fall - pitch) == 1;
                    }
                    bool unreachable;
                    if (requiredAheadZone >= 0 && requiredAhead.AnyOctave)
                    {
                        // A tone required by its note name: some octave of it must follow.
                        unreachable = true;
                        for (int q = windowLow; q <= window.Highest && unreachable; q++)
                            if (ToneAllows(requiredAhead, q) && !LineRefuses(onward, q) && ExitLicensed(q) && !TurnsOntoTheFallsOtherForm(q)) { unreachable = false; toPlanned = q; }
                    }
                    else unreachable = LineRefuses(onward, toPlanned) || !ExitLicensed(toPlanned);
                    // A note struck dissonant here owes its own way onward, and the note
                    // that follows is fixed: the candidate may sound no second, seventh,
                    // tritone or fourth against a note sounding now. (Measured on the first
                    // builds: a step onto the planned tone was refused there too, the
                    // dissonance having been entered by a leap or on a strong place.)
                    // Ruling C188 seventh amendment: not so before a tone of a cadence formula.
                    // (Measured: with it the note before such a tone was left with no note so
                    // often that 47% of the formula cadences kept every part, without it 51%.)
                    if (!unreachable && !formulaToneAhead)
                        foreach (var o in others)
                        {
                            if (!o.Judge) continue;
                            int apartHere = Math.Abs(pitch - o.Pitch) % 12;
                            if (apartHere is 1 or 2 or 6 or 10 or 11) { unreachable = true; break; }
                            // A fourth, where its lower tone is the lowest note sounding.
                            if (apartHere == 5)
                            {
                                int lowerOfTheFourth = Math.Min(pitch, o.Pitch);
                                bool fourthOverLowest = true;
                                foreach (var under in others)
                                    if (under.Judge && under.Pitch < lowerOfTheFourth) { fourthOverLowest = false; break; }
                                if (fourthOverLowest) { unreachable = true; break; }
                            }
                        }
                    // The move onto the planned tone beside a written voice that moves at
                    // the same moment: not the same way with a fifth or an octave (or
                    // unison) between the two before and after.
                    if (!unreachable && toPlanned != pitch)
                        foreach (var o in others)
                        {
                            if (!o.Judge || !o.IsFree || o.Next is not int theirNext || theirNext == o.Pitch) continue;
                            if (NextStartOf(o.FreeSlotOrFixed, col) != plannedNextCol) continue;
                            if (Math.Sign(toPlanned - pitch) != Math.Sign(theirNext - o.Pitch)) continue;
                            int apartNow = Math.Abs(pitch - o.Pitch) % 12;
                            if (apartNow is 0 or 7 && Math.Abs(toPlanned - theirNext) % 12 == apartNow) { unreachable = true; break; }
                        }
                    if (unreachable && requiredAheadZone >= 0)
                    { requiredAheadRefused = true; Count("required-tone-unreachable"); detail?.Add(new RefusedPitch(pitch, "required-tone-unreachable")); continue; }
                    if (unreachable)
                    { lineCloseGateZone = PlanZoneAt(slot, nextAttack); lineCloseGate = "its own planned tone could not be reached"; Count("line-close-tone-unreachable"); detail?.Add(new RefusedPitch(pitch, "line-close-tone-unreachable")); continue; }
                }
                if (figure >= 0 && !(figureKind == FigureRequirement.StrikeLeavesRoom
                        ? FigureLeavesRoom(st, figure, pitch)
                        : FigureAllows(figure, figureKind, figurePartner, pitch)))
                { Count("suspension-figure"); detail?.Add(new RefusedPitch(pitch, "suspension-figure")); continue; }
                // Ruling C113: the striking voice may not take the resolution
                // tone in unison at the resolution (Palestrina: 41 of 26,964),
                // judged from either side — the held voice resolving onto the
                // striker's written note, or the striker onto the written
                // resolution.
                if (resolution.Unison(pitch))
                { Count("agent-on-resolution-tone"); detail?.Add(new RefusedPitch(pitch, "agent-on-resolution-tone")); continue; }
                // C113, judged at the PREPARATION from the held side: where the
                // candidate will be held over a line a WRITTEN voice strikes
                // (C102's held side), that striker's notes are all known — at
                // the line, and at the held voice's coming resolution column.
                // The voices are composed in phases, so the striker is usually
                // written first and this is the one place the whole figure is
                // seen before the hold is committed: the striker standing on
                // the resolution tone refuses the preparation here, rather
                // than at the resolution where the obligation leaves one tone.
                bool heldSideSuspends = false, strikerMoves = false;
                int? strikerAfter = null;
                int strikerNote = 0, expectedResolution = -1;
                if (_heldSuspensionPreference != 0 || !_agentAtResolutionOff)
                {
                    heldSideSuspends = WillSuspendOverTheLine(st, local, col, pitch, out strikerMoves, out strikerAfter, out strikerNote);
                    if (heldSideSuspends)
                        expectedResolution = _req.Mode.IsInMode(pitch - 1) ? pitch - 1
                            : _req.Mode.IsInMode(pitch - 2) ? pitch - 2 : -1;
                }
                if (heldSideSuspends && !_agentAtResolutionOff && strikerAfter is int onTone && onTone == expectedResolution)
                { Count("agent-on-resolution-tone"); detail?.Add(new RefusedPitch(pitch, "agent-on-resolution-tone")); continue; }
                // C113, the same judgment for a note held INSIDE its given note
                // through a written voice's dissonant attack (the corpus's
                // suspensions struck off the line, 28% of them): the striker's
                // note at the candidate's end is known. Priced, never refused —
                // whether the candidate then steps down is its own later
                // choice (the tied-over form above is bound to).
                bool heldThrough = false, throughMoves = false;
                int? throughAfter = null;
                int throughStrike = 0, throughResolution = -1;
                TreatmentCharge? strikeExit = null;
                bool strikeExitUnlicensed = false;
                if (!heldSideSuspends && (!_agentAtResolutionOff || !_strikeExitOff)
                    && HeldThroughWrittenStrike(st, local, col, pitch, out throughMoves, out throughAfter, out throughStrike,
                        out strikeExit, out strikeExitUnlicensed))
                {
                    heldThrough = !_agentAtResolutionOff;
                    throughResolution = _req.Mode.IsInMode(pitch - 1) ? pitch - 1
                        : _req.Mode.IsInMode(pitch - 2) ? pitch - 2 : -1;
                }
                // Ruling C114: the written striker's exit from the dissonance
                // this hold makes, where that exit falls at the hold's end —
                // never judged before, from either side (the grammar judges an
                // exit at the striker's next attack against the partner's tone
                // there, and the partner's tone changes at that moment). The
                // grammar's own exit rule: a step licensed, the cambiata's third
                // at its cost, any other leap an unlicensed dissonance that
                // refuses the hold, as every unlicensed dissonance is refused.
                // The chant-passing rule (probe, 2026-11-14): every note of the
                // user's material struck dissonant under this hold must be a
                // licensed passing note or lower neighbour.
                if (_chantPassingRule && ChantStrikeUnlicensed(st, local, col, pitch))
                { Count("chant-strike-unlicensed"); detail?.Add(new RefusedPitch(pitch, "chant-strike-unlicensed")); continue; }
                if (!_strikeExitOff && strikeExitUnlicensed)
                { if (pinActive && PlanZoneAt(slot, col) >= _phraseCount) ProbeLineClosePinRefusals?.Invoke($"EXIT a written voice strikes a dissonance against the planned tone while it is held and leaves it by a move no rule licenses; the planned tone {SlotLength(slot, col) / ((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4)} crotchets long on crotchet place {CrotchetPlaceOf(col)}, {(_registerRank[slot] == 0 ? "top" : _registerRank[slot] == MaxRegisterRank() ? "lowest" : "inner")} voice"); Count("strike-exit-unlicensed"); detail?.Add(new RefusedPitch(pitch, ProbeHeldOverTheArrival is null ? "strike-exit-unlicensed" : $"strike-exit-unlicensed (a written voice strikes {((throughStrike - pitch) % 12 + 12) % 12} semitones above this note while it is held and moves {(throughAfter is int ta ? ta - throughStrike : 0)} semitones at its end)")); continue; }
                // C114 from the striker's own side: this attack is the exit from
                // a dissonance the voice struck against another voice's held
                // note that ENDS here. The grammar judges that exit only where
                // the holder's new note already stands; where the holder is of
                // this phase and resolves after this voice places, or rests,
                // nothing judged it. The same exit rule, on the voice's own two
                // notes.
                TreatmentCharge? ownExit = null;
                if (!_strikeExitOff && ownStrikeFacts is { } facts)
                {
                    ownExit = GrammarParser.ExitLicence(facts.Entry, pitch - facts.Strike,
                        facts.StrikeChronons, bottomSlot, _req.MelodicProfile,
                        // C153 first amendment: the strike is this voice's previous note.
                        strikePlace: PrevStartOf(slot, col) is int ownStrikeCol && ownStrikeCol >= 0
                            ? PlaceInSemibreve(ownStrikeCol) : -1,
                        weakMinimRules: _weakMinimRules,
                        weakMinimWithheld: PrevStartOf(slot, col) is int ownWithheldCol && ownWithheldCol >= 0
                            ? WithheldAtWeakMinim(slot, ownWithheldCol) : WeakMinimRules.None);
                    // C115: a licence the style refuses outright is no licence here either.
                    if (ownExit is null || _req.Weights.Refuses(ownExit.Value.RuleId))
                    { if (pinActive && PlanZoneAt(slot, col) >= _phraseCount) ProbeLineClosePinRefusals?.Invoke($"EXIT the voice's own note before the planned tone struck a dissonance against a held note, and the planned tone leaves it by a move no rule licenses ({pitch - facts.Strike} semitones); on crotchet place {CrotchetPlaceOf(col)}, {(_registerRank[slot] == 0 ? "top" : _registerRank[slot] == MaxRegisterRank() ? "lowest" : "inner")} voice"); Count("strike-exit-unlicensed"); detail?.Add(new RefusedPitch(pitch, ProbeHeldOverTheArrival is null ? "strike-exit-unlicensed" : $"strike-exit-unlicensed (this voice's note before struck a dissonance against a held note and leaves it by {pitch - facts.Strike} semitones)")); continue; }
                }
                // The tessitura designation is binding (C9-28): a voice the
                // texture places above the cantus firmus sounds strictly above
                // it at every onset, a below voice strictly below — unison with
                // the cantus is on neither side. Judged against the FIRST fixed
                // voice only (the rhythm-bearing cantus), never the drone. A
                // SILENT scaffold (C17/C21) has no side — the windows alone
                // place the registers, and voices may sound in the chant's own
                // register (the dissolved texture wants exactly that).
                if (!_cantusSideOff && _req.FixedVoices[0].Sounding
                    && _fixedPitch[0][col] is int cantus
                    && (_req.FreeSlots[slot].Above ? pitch <= cantus : pitch >= cantus))
                { Count("cantus-side"); detail?.Add(new RefusedPitch(pitch, "cantus-side", PartnerFixedVoice: 0)); continue; }
                // Ruling C127 (2026-11-11): the resolution as HEARD.
                if (!ProbeHeardResolutionOff && HeardResolutionCovered(pitch, ownPrev, others))
                { Count("heard-resolution-covered"); detail?.Add(new RefusedPitch(pitch, "heard-resolution-covered")); continue; }
                // Ruling C174 (2026-12-06): two voices do not close by step from both
                // sides onto the pitch name a third voice holds. Judged where this voice
                // arrives (it is one of the two), and where it strikes the tone that will
                // be held while two voices already written close on it. First amendment:
                // the same where the third voice strikes its note again instead of
                // holding it.
                if (ProbeClosingOnHeldToneRefused && !pinActive
                    && ((ContiguousWithPrev(slot, col)
                            && (ClosesOnAHeldTone(pitch, ownPrev, others) || StrikesAgainWhereTwoClose(pitch, ownPrev, others)))
                        || ((closedUponInside ??= ClosedUponInside(st, local, col)) >> (((pitch % 12) + 12) % 12) & 1) != 0))
                { Count("closing-on-held-tone"); detail?.Add(new RefusedPitch(pitch, "closing-on-held-tone")); continue; }
                // Ruling C128 (2026-11-12): a suspension's note of resolution may not
                // sound against it, but for the 9-8 over the lowest voice. From the
                // striking side at a semibreve onset, and from the held side at the
                // preparation.
                if (!ProbeResolutionToneOff && !pinActive
                    && ((OnSemibreveOnset(col) && ResolutionToneSounds(pitch, others))
                        || (heldSideSuspends && ResolutionToneWrittenAtTheLine(st, local, col, expectedResolution))))
                { Count("resolution-tone-sounding"); detail?.Add(new RefusedPitch(pitch, "resolution-tone-sounding")); continue; }
                // Ruling C129 (2026-11-12): a tone may not carry both its minor and its
                // major third on a minim beat, or for longer than a crotchet.
                // A planned tone (a cadence's raised note, a soggetto's) is judged too: a plan
                // that can only be kept through the clash is given up, as any refused pin is.
                if (!ProbeMajorMinorClashOff && MajorMinorClashRefused(st, local, col, pitch))
                { Count("major-minor-clash"); detail?.Add(new RefusedPitch(pitch, "major-minor-clash")); continue; }
                // Ruling C14.6 (2026-08-03): a candidate outside the mode is
                // REFUSED, not priced. The measured product of pricing was 127
                // accidentals BOUGHT at weight 90 where the hard gates had
                // cornered the search — Eb/G# noodling with no obligations, C#
                // resolving to D 5 times of 13. The one exception is the
                // cadential ficta — since C18.1 the leading tone to the
                // PHRASE'S OWN closing tone, approach positions only, never
                // the bottom voice. An unconstrained mode (empty collection)
                // refuses nothing.
                // Ruling C143 adds one more exception where the style rules the last
                // sonority: the major third over the tone the piece closes on, at a
                // voice's closing attack there, raised where the mode's own is minor.
                if (!pinActive && !requiredHere && LineRefusalRules.RefusesOutOfMode(lineFacts, pitch)
                    && !(_lastSonorityRuled && LineRefusalRules.IsPieceEndMajorThird(lineFacts, pitch)))
                { Count("mode-ban"); detail?.Add(new RefusedPitch(pitch, "mode-ban")); continue; }
                // The banned melodic intervals of the florid vocabulary
                // (2026-08-02, made SIGNED 2026-08-04 by ISS-132(a)): a
                // tritone, a major sixth, a seventh, a DESCENDING minor sixth,
                // or anything beyond the octave from the voice's own previous
                // note is REFUSED, not priced — "banned" must mean banned, and
                // the old absolute-value list was direction-blind (his m48–49
                // verdict: the held A5 dropping a minor sixth onto the
                // cadential C♯). The ban judges the voice's CONTIGUOUS line
                // only: across its own rest the line is re-begun and practice
                // enters freely — an imitation entry leaps to its soggetto tone
                // over the silence (the chromatic-step refusal below still
                // judges across the rest). Florid voices only; 1:1 keeps its
                // soft max-leap.
                if (!_writesOneToOne[slot] && ownPrev is int floridPrev
                    && ContiguousWithPrev(slot, col))
                {
                    if (LineRefusalRules.RefusesMelodicInterval(lineFacts, pitch))
                    {
                        Count("melodic-ban");
                        // ISS-209 4e localization: at an imitation pin the sole
                        // candidate's refusal names the approach — the banned
                        // interval and what the voice's previous attack was
                        // (its own imitation pin, a cadence pin, or free
                        // material). Free draws keep the plain reason.
                        string mbReason = "melodic-ban";
                        if (imitationPin)
                        {
                            int mbPrevCol = PrevStartOf(slot, col);
                            // A pin in the map is the PLAN's, and a plan
                            // outlives its abandonment: an abandoned entry (or
                            // plan) leaves its pins standing while the engine
                            // commits FREE material at those columns. Reading
                            // the map alone therefore reports a free approach
                            // as pin-to-pin — which is exactly what it did on
                            // 2026-08-30 until the sung pitch was printed
                            // beside the planned one. A pin counts only when it
                            // is live AND the voice actually sang it.
                            int mbPrevPhrase = mbPrevCol < 0 ? -1 : _columns[mbPrevCol].Phrase;
                            bool phraseInRange = mbPrevPhrase >= 0 && mbPrevPhrase < _phraseCount;
                            bool imitLive = mbPrevCol >= 0
                                && _imitationPinnedPitch[slot][mbPrevCol] == floridPrev
                                && (!phraseInRange || !_entryAbandoned[slot][EntryKeyAt(slot, mbPrevCol)]);
                            bool cadenceLive = mbPrevCol >= 0
                                && _pinnedPitch[slot][mbPrevCol] == floridPrev
                                && (!phraseInRange || !_planAbandoned[slot][PlanZoneAt(slot, mbPrevCol)]);
                            bool staleMap = mbPrevCol >= 0 && !imitLive && !cadenceLive
                                && (_imitationPinnedPitch[slot][mbPrevCol] is not null
                                    || _pinnedPitch[slot][mbPrevCol] is not null);
                            string prevKind = mbPrevCol < 0 ? "none"
                                : imitLive ? "imit-pin"
                                : cadenceLive ? "cadence-pin"
                                : staleMap ? "free-stale-pin"
                                : "free";
                            // ISS-209 (d) remainder, 2026-08-30: the pin-to-pin
                            // pairs (8 of 38 at the first localization) were
                            // never told apart. A pin-to-pin pair inside ONE
                            // phrase is one entry's own consecutive tones,
                            // which LegalPrefix is supposed to have checked;
                            // a pair ACROSS phrases is two plans meeting at a
                            // seam, which nothing checks. Name which.
                            if (prevKind == "imit-pin")
                            {
                                // ISS-209, 2026-08-30: phrase numbers alone did
                                // not say WHERE the pair sits, so the delay his
                                // ruling calls for had no located target. The
                                // given-note index and its phrase position do
                                // say: a previous pin on its phrase's LAST given
                                // note is an elided head or a statement running
                                // to the boundary; a current pin on the FIRST is
                                // the next entry's head.
                                string Pos(int c) =>
                                    (_columns[c].IsPhraseFirst ? "F" : "")
                                    + (_columns[c].IsPhraseLast ? "L" : "");
                                // The pin map is the PLAN's, not what sounded:
                                // an abandoned entry leaves its pins standing
                                // while the engine commits freely there. Print
                                // the planned pin beside the pitch actually
                                // sung, so a genuine pin-to-pin pair can be told
                                // from a free approach wearing a stale pin.
                                prevKind += _columns[mbPrevCol].Phrase == colInfo.Phrase
                                    ? "-same-phrase"
                                    : $"-across-seam(g{_columns[mbPrevCol].GivenIndex}"
                                      + $"{Pos(mbPrevCol)}->g{colInfo.GivenIndex}{Pos(col)}"
                                      + $", gap {colInfo.GivenIndex - _columns[mbPrevCol].GivenIndex})";
                            }
                            mbReason = $"melodic-ban[i{pitch - floridPrev}, prev={prevKind}]";
                        }
                        detail?.Add(new RefusedPitch(pitch, mbReason)); continue;
                    }
                    // Ruling C185 (2026-12-13): a sharpened tone is leapt to only by a third,
                    // and not left by an augmented second or a diminished fourth. The melodic
                    // ban counts semitones and cannot tell C up to G sharp from a minor sixth.
                    if (LineRefusalRules.RefusesSharpenedToneLeap(lineFacts, pitch))
                    { Count(LineRefusalRules.SharpenedToneLeap); detail?.Add(new RefusedPitch(pitch, LineRefusalRules.SharpenedToneLeap)); continue; }
                    // Ruling C187 (2026-12-13): two leaps in a row the same way that together
                    // make a tritone, a major seventh or more than an octave (and the like).
                    if (LineRefusalRules.RefusesTwoLeapsOneWay(lineFacts, pitch))
                    { Count(LineRefusalRules.TwoLeapsOneWay); detail?.Add(new RefusedPitch(pitch, LineRefusalRules.TwoLeapsOneWay)); continue; }
                    // Ruling C187 first amendment: a second leap the same way is refused at a
                    // share of the places (drawn place by place from the seed), which brings
                    // the rate to Palestrina's; a price only orders the notes that survive. A
                    // note a plan fixes is judged too: left out, the plans' own notes alone
                    // made twice as many of the rarer kinds as his movements hold.
                    // C203 first amendment: not where both leaps are the soggetto's own: the
                    // planner has decided for the soggetto, and a statement refused here at one
                    // of its places is lost at them all.
                    if ((SecondLeapRefusedShare > 0 || SecondLeapToFifthOrOctaveRefusedShare > 0)
                        && lineFacts.PitchBeforePrevious is int leaptFrom && !(imitationPin && NoteOfAStatement(slot, col) >= 2))
                    {
                        int firstLeap = floridPrev - leaptFrom, secondLeap = pitch - floridPrev;
                        if (Math.Abs(firstLeap) > 2 && Math.Abs(secondLeap) > 2 && (firstLeap > 0) == (secondLeap > 0))
                        {
                            bool fifthOrOctave = !Imitation.FloridMelodicBan.IsSecondLeapOutsideFifthAndOctave(firstLeap, secondLeap);
                            double share = fifthOrOctave ? SecondLeapToFifthOrOctaveRefusedShare : SecondLeapRefusedShare;
                            if (share > 0 && (share >= 1 || Jitter(slot, col, fifthOrOctave ? -188 : -187) < share))
                            { Count(LineRefusalRules.TwoLeapsOneWay); detail?.Add(new RefusedPitch(pitch, LineRefusalRules.TwoLeapsOneWay)); continue; }
                        }
                    }
                    // Ruling C58 (2026-08-19): the high-note law, measured on
                    // the corpus (M10, the palestrina tree's melodic-figure
                    // analysis): an upward leap departing an ACCENTED crotchet
                    // — a semiminim-class note attacked on the minim grid — is
                    // REFUSED, not priced (34 of 46,374 accented crotchets,
                    // 37:1 against the unaccented rate; the downward control
                    // barely moves). Same contiguous-line scope as the melodic
                    // ban; the memo key already carries the previous attack's
                    // position and figure, so the memo stays sound.
                    if (LineRefusalRules.RefusesHighNoteLaw(lineFacts, pitch))
                    { Count("high-note-law"); detail?.Add(new RefusedPitch(pitch, "high-note-law")); continue; }
                }
                // Ruling C18.1 (2026-08-03): the piece's final phrase closes ON
                // the final — the bottom-register voice's closing tone must be
                // the final's pitch class, REFUSED not priced (practice: the
                // last sonority stands on the mode's final; interior phrases
                // keep the close-on-final price).
                if (LineRefusalRules.RefusesPieceFinal(lineFacts, pitch))
                { Count("piece-final"); detail?.Add(new RefusedPitch(pitch, "piece-final")); continue; }
                // Ruling C143 (2026-11-19, the Harmonic Flow thread): where the style
                // rules the last sonority, a voice's closing tone at the piece's end is
                // the tone the piece closes on, its fifth or its MAJOR third — the minor
                // third and every other tone are refused — and the major third there is
                // reached only as Palestrina reaches it: from the second, the fourth or
                // the fifth above the closing tone, or held; never from the minor third
                // (a chromatic step).
                if (_lastSonorityRuled)
                {
                    // (In the second writing of a piece that could not be closed, the other
                    // tones are priced in the ranking below and not refused.)
                    if (_lastSonorityRefuses && LineRefusalRules.RefusesPieceEndOtherTone(lineFacts, pitch))
                    { Count(LineRefusalRules.PieceEndOtherTone); detail?.Add(new RefusedPitch(pitch, LineRefusalRules.PieceEndOtherTone)); continue; }
                    if (LineRefusalRules.RefusesPieceEndMajorThirdApproach(lineFacts, pitch))
                    { Count(LineRefusalRules.PieceEndMajorThirdApproach); detail?.Add(new RefusedPitch(pitch, LineRefusalRules.PieceEndMajorThirdApproach)); continue; }
                    // Ruling C147 (2026-11-20): a voice the cadence plan did not give the
                    // major third may not close the piece on it. (In the second writing of a
                    // piece that could not be closed, it is priced below and not refused.)
                    if (_unplannedMajorThirdRefused && LineRefusalRules.IsPieceEndMajorThird(lineFacts, pitch)
                        && !PlanGaveThisVoice(slot, col, pitch))
                    { Count(LineRefusalRules.PieceEndUnplannedMajorThird); detail?.Add(new RefusedPitch(pitch, LineRefusalRules.PieceEndUnplannedMajorThird)); continue; }
                }
                // Probe (2026-11-15; test program only): a note of a crotchet or less that
                // is dissonant with a sounding voice and is followed by a rest in its own
                // voice can never be left by step — refused. (5 to 9% of our dissonant
                // crotchets stood so; none of Palestrina's.)
                // Probe (the 10% target): a weak-crotchet move price of a million or more
                // is a refusal — the crotchet on the bar's second or fourth crotchet is
                // not reached by the same note again, or not by a leap.
                if (ProbeWeakCrotchetMovePrices is { } weakRefusal && ownPrev is int weakFrom
                    && _pinnedPitch[slot][col] is null && _imitationPinnedPitch[slot][col] is null
                    && ((pitch == weakFrom && weakRefusal.Same >= 1e6) || (Math.Abs(pitch - weakFrom) > 2 && weakRefusal.Leap >= 1e6))
                    && IsOffCrotchetStep(slot, col))
                { Count("weak-crotchet-not-by-step"); detail?.Add(new RefusedPitch(pitch, "weak-crotchet-not-by-step")); continue; }
                if (ProbeDissonanceBeforeRestRefused
                    && SlotLength(slot, col) <= (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4
                    && RestFollows(slot, col))
                {
                    bool clashes = false;
                    int lowestHere = Math.Min(pitch, judgedLowest);
                    foreach (var o in others)
                    {
                        if (!o.Judge) continue;
                        int iv = Math.Abs(pitch - o.Pitch) % 12;
                        if (iv is 1 or 2 or 6 or 10 or 11 || (iv == 5 && Math.Min(pitch, o.Pitch) == lowestHere))
                        { clashes = true; break; }
                    }
                    if (clashes)
                    { Count("dissonance-before-rest"); detail?.Add(new RefusedPitch(pitch, "dissonance-before-rest")); continue; }
                }
                // Ruling C18.2 (2026-08-03): a voice ABOVE the bottom register
                // arrives at its phrase close by step or by repetition, never
                // by leap — the cadential leap belongs to the bass role alone.
                // Refused at the closing attack only; repetition stays a price.
                // Ruling C68 (2026-08-26): a cadence PIN's license is bounded —
                // the approved fill leap (C20.4) reaches at most the request's
                // FillLeapLimitInterval, measured as a diatonic ordinal on the
                // mode scale. Within the limit the pin bypasses this refusal
                // as before; beyond it the refusal stands, the pin fails, and
                // the phrase's plan falls to the standing abandonment valve.
                // Ruling C203: a soggetto's first note in the last bar of the cadence before it
                // is not that cadence's closing note, which the voice has sung already.
                if (!(imitationPin && _req.SoggettoNotesKeptClear) && LineRefusalRules.RefusesCadenceLeap(lineFacts, pitch,
                        pinActive || requiredHere ? _req.FillLeapLimitInterval : null))
                { Count("cadence-leap"); detail?.Add(new RefusedPitch(pitch, "cadence-leap")); continue; }
                // Ruling C16/C18.4 (2026-08-03): a direct melodic step between
                // a collection tone and its re-inflection (B against B-flat;
                // C against the cadential C#) is the chromatic semitone —
                // absent from the style's melody, REFUSED in every species.
                // Ruling C204 first amendment: but the planned tone of a chromatic turn
                // (Gesualdo's; no other style plans one).
                if (LineRefusalRules.RefusesChromaticStep(lineFacts, pitch)
                    && !(pinActive && _chromaticTurnTones is { } turnTones && turnTones.Contains((slot, _columns[col].GivenIndex, pitch))))
                { Count("chromatic-step"); detail?.Add(new RefusedPitch(pitch, "chromatic-step")); continue; }
                if (!PassesCategoricalGate(st, local, col, pitch, others, out var pairRefuser))
                {
                    // Probe (2026-11-15, his "trace why that rule refuses those passing
                    // crotchets"; test program only): where the refused pitch is a step
                    // on the bar's second or fourth crotchet, dissonant with a held note —
                    // which charge of the pair's judgment refused it, and against whom.
                    if (ProbePairRefusal is { } pairProbe && ownPrev is int pairFrom
                        && Math.Abs(pitch - pairFrom) is 1 or 2 && IsOffCrotchetStep(slot, col))
                    {
                        bool againstHeld = false;
                        foreach (var o in others)
                            if (o.Judge && !o.AttacksHere && (Math.Abs(pitch - o.Pitch) % 12) is 1 or 2 or 6 or 10 or 11)
                            { againstHeld = true; break; }
                        if (againstHeld)
                        {
                            int low = pitch;
                            foreach (var o in others) if (o.Judge) low = Math.Min(low, o.Pitch);
                            var ctx = PairContextJudged(st, local, col, pitch, pairRefuser);
                            bool fullScope = pairRefuser.Pitch == low || pitch == low || !pairRefuser.AttacksHere;
                            var charges = _lowestParser.AnalyzeCharges(in ctx,
                                fullScope ? TreatmentAnalysisScope.Full : TreatmentAnalysisScope.ExitTreatment);
                            string rules = string.Join(" + ", charges
                                .Where(c => c.BasePenalty >= DissonanceRefusalRules.ViolationClassThreshold
                                            || _req.Weights.Refused?.Contains(c.RuleId) == true)
                                .Select(c => c.RuleId + " (" + System.Text.RegularExpressions.Regex.Replace(c.Detail, "[0-9]+", "n") + ")").Distinct());
                            bool clash = (Math.Abs(pitch - pairRefuser.Pitch) % 12) is 1 or 2 or 6 or 10 or 11;
                            int interval = Math.Abs(pitch - pairRefuser.Pitch) % 12;
                            pairProbe($"{rules}; the refusing voice {(pairRefuser.AttacksHere ? "strikes at the same moment" : "holds")}"
                                + $"; the step is {(clash ? "dissonant" : interval == 5 ? "a fourth" : "consonant")} with it"
                                + $"; the voice's note before: struck on crotchet place {CrotchetPlaceOf(PrevStartOf(slot, col))}, {SlotLength(slot, PrevStartOf(slot, col)) / ((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4)} crotchets"
                                + $"; first note of its phrase for the rule: {ctx.IsFirst}; last: {ctx.IsLast}",
                                charges.Where(c => c.BasePenalty >= DissonanceRefusalRules.ViolationClassThreshold).Select(c => c.Detail).FirstOrDefault() ?? "");
                        }
                    }
                    // Probe (2026-11-16, the strong-beat step trace; test program only): the
                    // same reading where the refused pitch is a step onto the bar's start or
                    // middle.
                    if (ProbePairRefusal is { } strongPairProbe && ownPrev is int strongPairFrom
                        && Math.Abs(pitch - strongPairFrom) is 1 or 2 && ContiguousWithPrev(slot, col)
                        && _columns[col].Start % ((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2) == 0)
                    {
                        int low = pitch;
                        foreach (var o in others) if (o.Judge) low = Math.Min(low, o.Pitch);
                        var ctx = PairContextJudged(st, local, col, pitch, pairRefuser);
                        bool fullScope = pairRefuser.Pitch == low || pitch == low || !pairRefuser.AttacksHere;
                        var charges = _lowestParser.AnalyzeCharges(in ctx,
                            fullScope ? TreatmentAnalysisScope.Full : TreatmentAnalysisScope.ExitTreatment);
                        string rules = string.Join(" + ", charges
                            .Where(c => c.BasePenalty >= DissonanceRefusalRules.ViolationClassThreshold
                                        || _req.Weights.Refused?.Contains(c.RuleId) == true)
                            .Select(c => c.RuleId + " (" + System.Text.RegularExpressions.Regex.Replace(c.Detail, "[0-9]+", "n") + ")").Distinct());
                        int interval = Math.Abs(pitch - pairRefuser.Pitch) % 12;
                        bool clash = interval is 1 or 2 or 6 or 10 or 11;
                        strongPairProbe($"STRONG {rules}; the refusing voice {(pairRefuser.IsFree ? "(written)" : "(the chant)")} {(pairRefuser.AttacksHere ? "strikes at the same moment" : "holds")}"
                            + $"; the step is {(clash ? "dissonant" : interval == 5 ? "a fourth" : "consonant")} with it", "");
                    }
                    // Probe (2026-11-16, the suspension trace; test program only): the same
                    // reading where the refused pitch is a note longer than a minim on the
                    // bar's start, dissonant with a note the refusing voice holds.
                    if (ProbePairRefusal is { } longPairProbe && CrotchetPlaceOf(col) == 0 && !pairRefuser.AttacksHere
                        && SlotLength(slot, col) > (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2
                        && (Math.Abs(pitch - pairRefuser.Pitch) % 12) is 1 or 2 or 5 or 6 or 10 or 11)
                    {
                        var ctx = PairContextJudged(st, local, col, pitch, pairRefuser);
                        var charges = _lowestParser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.Full);
                        string rules = string.Join(" + ", charges
                            .Where(c => c.BasePenalty >= DissonanceRefusalRules.ViolationClassThreshold
                                        || _req.Weights.Refused?.Contains(c.RuleId) == true)
                            .Select(c => c.RuleId + " (" + System.Text.RegularExpressions.Regex.Replace(c.Detail, "[0-9]+", "n") + ")").Distinct());
                        int iv = Math.Abs(pitch - pairRefuser.Pitch) % 12;
                        string kind = iv is 1 or 2 ? "a second or ninth" : iv is 10 or 11 ? "a seventh" : iv == 5 ? "a fourth" : "a tritone";
                        string above = pairRefuser.Pitch > pitch ? "the held note above" : "the held note below";
                        string next = pairRefuser.Next is not int nx ? "its next note not written"
                            : pairRefuser.Pitch - nx is 1 or 2 ? "it steps down next" : nx == pairRefuser.Pitch ? "it repeats next"
                            : nx - pairRefuser.Pitch is 1 or 2 ? "it steps up next" : "it leaps next";
                        longPairProbe($"LONG {rules}; held by {(pairRefuser.IsFree ? "a written voice" : "the chant")}; {kind}, {above}; {next}", "");
                    }
                    // Test tap (ruling C179): which charge of the pair's judgment refused a
                    // planned tone of a close at a line ending, and against which voice.
                    if (ProbeLineClosePinRefusals is { } closePairTap && pinActive && PlanZoneAt(slot, col) >= _phraseCount)
                    {
                        int low = pitch;
                        foreach (var o in others) if (o.Judge) low = Math.Min(low, o.Pitch);
                        var ctx = PairContextJudged(st, local, col, pitch, pairRefuser);
                        bool fullScope = pairRefuser.Pitch == low || pitch == low || !pairRefuser.AttacksHere;
                        var charges = _lowestParser.AnalyzeCharges(in ctx,
                            fullScope ? TreatmentAnalysisScope.Full : TreatmentAnalysisScope.ExitTreatment);
                        string rules = string.Join(" + ", charges
                            .Where(c => c.BasePenalty >= DissonanceRefusalRules.ViolationClassThreshold
                                        || _req.Weights.Refused?.Contains(c.RuleId) == true)
                            .Select(c => c.RuleId + " (" + System.Text.RegularExpressions.Regex.Replace(c.Detail, "[0-9]+", "n") + ")").Distinct());
                        int refuserSlot = pairRefuser.IsFree ? pairRefuser.FreeSlotOrFixed : -1;
                        string refuser = refuserSlot < 0 ? "a given voice"
                            : (_registerRank[refuserSlot] == 0 ? "the top voice" : _registerRank[refuserSlot] == MaxRegisterRank() ? "the lowest voice" : "an inner voice")
                              + (_lineCloseZoneAt?[refuserSlot] is { } rz && colInfo.GivenIndex >= 0 && colInfo.GivenIndex < rz.Length && rz[colInfo.GivenIndex] == PlanZoneAt(slot, col)
                                  ? " (the close's other voice)" : rz2(refuserSlot) ? " (a planned tone of another plan)" : "");
                        bool rz2(int v) => SoundingStartOf(v, col) is int at && at >= 0 && _pinnedPitch[v][at] is not null;
                        closePairTap($"PAIR {rules}; against {refuser}, which {(pairRefuser.AttacksHere ? "strikes at the same moment" : "holds")}; "
                            + $"{Math.Abs(pitch - pairRefuser.Pitch) % 12} semitones apart; the planned tone {SlotLength(slot, col) / ((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4)} crotchets long on crotchet place {CrotchetPlaceOf(col)}");
                    }
                    // Test tap (ruling C188): the same reading for a fixed note of a cadence
                    // that holds a formula.
                    if (ProbeFormulaPinDetail is { } formulaPairTap
                        && ((pinActive && PlanZoneAt(slot, col) is int pairZone && pairZone < _phraseCount && _formulaPhrase?[pairZone] == true)
                            || (requiredHere && requiredA.HeldThrough >= 0 && RequiredAllows(pitch))))
                    {
                        int low = pitch;
                        foreach (var o in others) if (o.Judge) low = Math.Min(low, o.Pitch);
                        var ctx = PairContextJudged(st, local, col, pitch, pairRefuser);
                        bool fullScope = pairRefuser.Pitch == low || pitch == low || !pairRefuser.AttacksHere;
                        var charges = _lowestParser.AnalyzeCharges(in ctx,
                            fullScope ? TreatmentAnalysisScope.Full : TreatmentAnalysisScope.ExitTreatment);
                        string rules = string.Join(" + ", charges
                            .Where(c => c.BasePenalty >= DissonanceRefusalRules.ViolationClassThreshold
                                        || _req.Weights.Refused?.Contains(c.RuleId) == true)
                            .Select(c => c.RuleId + " (" + System.Text.RegularExpressions.Regex.Replace(c.Detail, "[0-9]+", "n") + ")").Distinct());
                        int refuserSlot = pairRefuser.IsFree ? pairRefuser.FreeSlotOrFixed : -1;
                        string refuser = refuserSlot < 0 ? "a given voice"
                            : (_registerRank[refuserSlot] == 0 ? "the top voice" : _registerRank[refuserSlot] == MaxRegisterRank() ? "the lowest voice" : "an inner voice");
                        formulaPairTap($"PAIR{(requiredHere ? " HELD required note" : "")}, {(_registerRank[slot] == 0 ? "top" : _registerRank[slot] == MaxRegisterRank() ? "lowest" : "inner")} voice's fixed note "
                            + $"{(colInfo.IsPhraseLast ? "at the arrival" : colInfo.IsPhrasePenultimate ? "under the sharpened note" : "before those two bars")}: {rules}; against {refuser}, which {(pairRefuser.AttacksHere ? "strikes at the same moment" : "holds")}; "
                            + $"{Math.Abs(pitch - pairRefuser.Pitch) % 12} semitones apart, the fixed note {(pitch > pairRefuser.Pitch ? "above" : "below")}; {SlotLength(slot, col) / ((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4)} crotchets long on crotchet place {CrotchetPlaceOf(col)}");
                    }
                    Count("pair-categorical");
                    detail?.Add(new RefusedPitch(pitch, "pair-categorical",
                        PartnerFreeSlot: pairRefuser.IsFree ? pairRefuser.FreeSlotOrFixed : -1,
                        PartnerFixedVoice: pairRefuser.IsFree ? -1 : pairRefuser.FreeSlotOrFixed));
                    continue;
                }
                // Ruling C157 (2026-11-28, ISS-264): where the style refuses the rules
                // against parallel perfect intervals outright, a note that would move
                // with another voice's note in parallel fifths, octaves or unisons is no
                // candidate. A planned tone is judged like any other: a plan that asks
                // for such motion fails here and falls to the abandonment valve.
                bool parallelPerfect = false, parallelLicensed = false;
                int parallelWith = -1;
                if ((_parallelFifthsRefused || _parallelOctavesRefused)
                    && ownPrev is int parallelFrom && lineFacts.ContiguousWithPrevious)
                {
                    parallelWith = ParallelPerfectPartner(slot, col, pitch, parallelFrom, others, out bool licensedOnly);
                    // Ruling C158: only the two lowest voices' licensed octaves: the last choice.
                    if (parallelWith < 0 && licensedOnly)
                    {
                        Count("parallel-perfect-lowest-two-licensed");
                        parallelPerfect = parallelLicensed = true;
                    }
                }
                if (parallelWith >= 0)
                {
                    // A planned tone is refused outright; so is every such note under
                    // the policy Refused. Otherwise the note goes on through the other
                    // gates and is set aside below.
                    if ((pinActive && _parallelCadencePinsRefused) || (imitationPin && _parallelEntryPinsRefused)
                        || _parallelPolicy == ParallelPerfectPolicy.Refused)
                    {
                        var mover = others[parallelWith];
                        Count(ParallelPerfectRefusal);
                        if (pinActive) Count(ParallelPerfectCadencePinRefused);
                        else if (imitationPin) Count(ParallelPerfectEntryPinRefused);
                        detail?.Add(new RefusedPitch(pitch, ParallelPerfectRefusal,
                            PartnerFreeSlot: mover.IsFree ? mover.FreeSlotOrFixed : -1,
                            PartnerFixedVoice: mover.IsFree ? -1 : mover.FreeSlotOrFixed));
                        continue;
                    }
                    parallelPerfect = true;
                }
                // Ruling C74: the future-pin gate — the candidate judged
                // against every not-yet-committed voice's planned imitation
                // tones its note overlaps, at given-note resolution. FREE
                // candidates only: a pin-enumerated tone's fit against other
                // pins is the planner's verified business, and over-refusing
                // a pin is the disease this gate cures. Hard where the
                // planned tone sits at its given's first attack; priced for
                // its later tones. An abandoned entry's tones judge nothing.
                // C74 second and third amendments (2026-11-20): the interval is
                // read from the lower tone to the higher, and a fourth is priced,
                // never refused (FuturePinClashOf).
                int weakPinClashes = 0;
                // Ruling C188 seventh amendment: a note on a tone a plan requires of the
                // voice is judged so for the time BEFORE its stretch only (inside it the
                // formula answers for the chord, as a plan answers for its fixed tones).
                long judgedUntil = requiredHere ? Math.Min(candEnd, requiredFrom) : candEnd;
                if (!pinActive && !imitationPin && judgedUntil > candStart)
                {
                    bool hardPinClash = false;
                    int pinOwner = -1; // the hot-spot account (S0): whose planned tone refused
                    // Probe (2026-11-05): a clash the pair gate would licence
                    // when the pinned voice is written — entered by step, a
                    // minim or shorter, off the semibreve line — is priced
                    // here, not refused; its exit is judged then, as ever.
                    bool clashLicensable = ProbeFuturePinLicence
                        && ownPrev is int fpPrev && Math.Abs(pitch - fpPrev) <= 2
                        && candEnd - candStart <= (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2
                        && candStart % (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE != 0;
                    for (int fv = 0; fv < _req.FreeSlots.Count && !hardPinClash; fv++)
                    {
                        if (fv == slot || _committed[fv] is not null) continue;
                        var spans = _futurePinSpans[fv];
                        for (int s = 0; s < spans.Length; s++)
                        {
                            var sp = spans[s];
                            if (sp.Start >= judgedUntil) break;
                            if (sp.End <= candStart) continue;
                            if (EntryGivenUp(fv, sp.Phrase)) continue;
                            var clash = FuturePinClashOf(pitch, sp.Pitch, sp.Strong, clashLicensable,
                                lowerToneInLowestVoice: pitch < sp.Pitch ? bottomSlot : _registerRank[fv] == lowestRank);
                            if (_req.SoggettoNotesKeptClear && clash != FuturePinClash.None)
                            {
                                // C203: refused against every note of the soggetto while it sounds, the
                                // fourth with the rest: the pair test asks a resolution of it wherever
                                // it stands, and the soggetto's next note is already chosen. A quarter
                                // note or shorter entered by step, begun and ended inside the soggetto's
                                // note, is a passing note and only made less likely.
                                bool passing = candStart > sp.Start && candEnd < sp.End
                                    && ownPrev is int cameBy && Math.Abs(pitch - cameBy) <= 2
                                    && candEnd - candStart <= (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
                                clash = passing ? FuturePinClash.Priced : FuturePinClash.Refused;
                            }
                            if (clash == FuturePinClash.None) continue;
                            if (clash == FuturePinClash.Refused) { hardPinClash = true; pinOwner = fv; break; }
                            weakPinClashes++;
                        }
                        // C203: nor may the candidate move in fifths or octaves with a step of the
                        // soggetto's from one of its notes to the next.
                        if (!hardPinClash && _req.SoggettoNotesKeptClear && ownPrev is int leftNote && leftNote != pitch
                            && lineFacts.ContiguousWithPrevious)
                        {
                            int from = int.MinValue, to = int.MinValue;
                            for (int s = 0; s < spans.Length; s++)
                            {
                                var sp = spans[s];
                                if (sp.Start > candStart) break;
                                if (EntryGivenUp(fv, sp.Phrase)) continue;
                                if (sp.End == candStart) from = sp.Pitch;
                                else if (sp.Start == candStart) to = sp.Pitch;
                            }
                            if (from != int.MinValue && to != int.MinValue && to != from
                                && Math.Sign(pitch - leftNote) == Math.Sign(to - from)
                                && Math.Abs(leftNote - from) % 12 is int apart && apart is 0 or 7
                                && Math.Abs(pitch - to) % 12 == apart)
                            { hardPinClash = true; pinOwner = fv; }
                        }
                        // C74 first amendment: the cadence plans' pins govern
                        // the same way — an abandoned PLAN (not entry) is the
                        // kill-switch for these spans.
                        if (hardPinClash) break;
                        var cadSpans = _futureCadencePinSpans[fv];
                        for (int s = 0; s < cadSpans.Length; s++)
                        {
                            var sp = cadSpans[s];
                            if (sp.Start >= judgedUntil) break;
                            if (sp.End <= candStart) continue;
                            if (sp.Phrase >= 0 && sp.Phrase < _planAbandoned[fv].Length
                                && _planAbandoned[fv][sp.Phrase]) continue;
                            var clash = FuturePinClashOf(pitch, sp.Pitch, sp.Strong, clashLicensable,
                                lowerToneInLowestVoice: pitch < sp.Pitch ? bottomSlot : _registerRank[fv] == lowestRank);
                            // Ruling C179: against a tone of a close planned at a line ending,
                            // whose own time is known, a fourth is refused like a second: which
                            // of the two will be the lowest note sounding is not known yet, and
                            // the planned tone, struck a fourth from a note standing there, was
                            // refused as an unprepared dissonance when its voice was generated.
                            // Ruling C181: and against the planned approach to a cadence's
                            // sharpened note, struck at the bar's start (a fourth under it from
                            // the lowest voice gives up the approach when its voice is written).
                            // Ruling C188 seventh amendment: and against the fixed and required tones
                            // of a cadence that holds a formula, whose times are known too (the
                            // lowest voice, on its note early, stood a fourth under the rising
                            // voice's preparation, which was then refused).
                            if (clash == FuturePinClash.Priced && sp.Strong
                                && (sp.Phrase >= _phraseCount || _approachSpans?.Contains((fv, sp.Start, sp.Pitch)) == true
                                    || (sp.Phrase >= 0 && _formulaPhrase?[sp.Phrase] == true && !ProbeFormulaLookAheadOff))
                                && FuturePinInterval(pitch, sp.Pitch) == 5
                                // (Only where the fourth's lower tone is the lowest voice's: between two
                                // voices over a lower one it is no dissonance. Refused everywhere, it
                                // left the voices generated first without a note 430 times in 48 pieces.)
                                && (pitch < sp.Pitch ? bottomSlot : _registerRank[fv] == lowestRank))
                                clash = FuturePinClash.Refused;
                            // Ruling C188 seventh amendment: a note still sounding when such a tone
                            // of a formula cadence is struck may not stand a fourth from it,
                            // whichever is the lower: the tone, struck against a held fourth, is
                            // judged in full and refused (the top voice held the fourth above the
                            // inner rising voice's preparation at 442 of its 575 refusals).
                            if (clash == FuturePinClash.Priced && sp.Strong && sp.Phrase >= 0 && sp.Phrase < _phraseCount
                                && _formulaPhrase?[sp.Phrase] == true && !ProbeFormulaLookAheadOff
                                && FuturePinInterval(pitch, sp.Pitch) == 5 && candStart < sp.Start)
                                clash = FuturePinClash.Refused;
                            if (clash == FuturePinClash.None) continue;
                            if (clash == FuturePinClash.Refused) { hardPinClash = true; pinOwner = fv; if (sp.Phrase >= _phraseCount) { lineCloseGateZone = sp.Phrase; lineCloseGate = FuturePinInterval(pitch, sp.Pitch) == 5 ? "a fourth from a planned tone" : "a second, seventh or tritone from a planned tone"; } break; }
                            weakPinClashes++;
                        }
                        // Ruling C179: the planned step of a close at a line ending, from its
                        // note before the arrival to its arrival tone at this moment. A
                        // candidate that moves with it the same way, a fifth or an octave
                        // (or unison) from it before and after, would stand in parallel with
                        // it when that voice is generated; it is refused here.
                        if (!hardPinClash && _lineCloseZoneAt is not null && ownPrev is int cameFromTone && cameFromTone != pitch
                            && lineFacts.ContiguousWithPrevious)
                        {
                            int stepFrom = int.MinValue, stepTo = int.MinValue, stepZone = -1;
                            for (int s = 0; s < cadSpans.Length; s++)
                            {
                                var sp = cadSpans[s];
                                if (sp.Start > candStart) break;
                                if (sp.Phrase < _phraseCount || _planAbandoned[fv][sp.Phrase]) continue;
                                if (sp.End == candStart) { stepFrom = sp.Pitch; stepZone = sp.Phrase; }
                                else if (sp.Start == candStart && sp.Phrase == stepZone) stepTo = sp.Pitch;
                            }
                            if (stepFrom != int.MinValue && stepTo != int.MinValue && stepTo != stepFrom
                                && Math.Sign(pitch - cameFromTone) == Math.Sign(stepTo - stepFrom)
                                && Math.Abs(cameFromTone - stepFrom) % 12 is int apartBefore && apartBefore is 0 or 7
                                && Math.Abs(pitch - stepTo) % 12 == apartBefore)
                            {
                                Count("line-close-parallel"); lineCloseGateZone = stepZone; lineCloseGate = "in parallel with a planned step";
                                detail?.Add(new RefusedPitch(pitch, "line-close-parallel", PartnerFreeSlot: fv));
                                hardPinClash = true; pinOwner = -2;
                            }
                        }
                    }
                    if (hardPinClash && pinOwner == -2) continue;
                    if (hardPinClash)
                    { Count("future-pin-clash"); detail?.Add(new RefusedPitch(pitch, "future-pin-clash", PartnerFreeSlot: pinOwner)); continue; }
                }

                // Probe (2026-11-07, his question on the soprano-first order): an
                // inner voice above a sounding cantus firmus REFUSED the cantus's
                // pitch at its attack. Measured first: every such unison was a later
                // choice after backtracking (69%) or the only legal note (30%),
                // never the first choice, so the C120 price can only order it last.
                // ProbeInnerCantusUnisonOnlyIfForced: the unison is held aside and
                // kept only when it is the decision's only surviving pitch.
                bool innerUnisonDeferred = false;
                if (ProbeInnerCantusUnisonRefused && _cantusSideOff && positionOfSlot == 1
                    && _req.FreeSlots[slot].Above && _req.FixedVoices.Count > 0
                    && _req.FixedVoices[0].Sounding && _fixedPitch[0][col] is int cantusNow && pitch == cantusNow
                    && (ProbeInnerCantusUnisonRefuseShare >= 1.0 || Jitter(slot, col, -2) < ProbeInnerCantusUnisonRefuseShare))
                {
                    if (ProbeInnerCantusUnisonOnlyIfForced) innerUnisonDeferred = true;
                    else { Count("inner-cantus-unison"); detail?.Add(new RefusedPitch(pitch, "inner-cantus-unison")); continue; }
                }

                // Probe (2026-11-22, melody as source; test program only): the voice's note
                // before last in its other form — B natural, C, B flat; B flat, A, B natural
                // — is refused: a step out and a step back that lands a semitone off where
                // the voice started. (Nearly every "upper neighbour" among the dissonant
                // weak crotchets of the melody-as-source pieces was this figure; Palestrina's
                // are 0.5% of his dissonant crotchets.)
                if (ProbeInflectedReturnRefused && !pinActive && !imitationPin
                    && ownPrev is int turnNote && ownPrevPrev is int turnFrom
                    && Math.Abs(pitch - turnFrom) == 1
                    && Math.Abs(turnNote - turnFrom) is 1 or 2 && Math.Abs(pitch - turnNote) is 1 or 2)
                { Count("inflected-return"); detail?.Add(new RefusedPitch(pitch, "inflected-return")); continue; }

                // Ruling C156 seventh amendment: no diminished triad begins on a strong
                // minim, and none stands longer than a minim. A note a plan fixes is not
                // judged.
                if (_diminishedAdmitted && !pinActive && !imitationPin && !requiredHere
                    && DiminishedFormedRefusal(st, local, col, pitch, candEnd) is string formedRefusal)
                { Count(formedRefusal); detail?.Add(new RefusedPitch(pitch, formedRefusal)); continue; }

                // Ruling C187, an experiment on two switches (off as shipped): under a sharpened
                // note no third voice goes onto one and the same pitch, and four voices do not
                // stand on two note names. A note a plan fixes is not judged.
                // 2026-12-14 (his order: the three lower voices stood on one note name under
                // the sharpened note at 11.1% of the cadences, Palestrina's 0.8%): both rules
                // are in force in a piece whose cadences hold formulas (the Style Library's
                // "Cadence formula share" above 0), for every voice a formula does not govern.
                bool formulaChordRules = _formulaPhrase is not null && !ProbeFormulaChordRulesOff;
                if ((ThirdVoiceUnderSharpenedNoteRefused || TwoNamesUnderSharpenedNoteRefused || formulaChordRules)
                    && !pinActive && !imitationPin && !requiredHere)
                {
                    CadenceChordVerdict(st, slot, col, pitch, candStart, candEnd, others, out bool thirdThere, out bool twoThere, out _);
                    if (thirdThere && (ThirdVoiceUnderSharpenedNoteRefused || formulaChordRules))
                    { Count("third-voice-on-one-pitch"); detail?.Add(new RefusedPitch(pitch, "third-voice-on-one-pitch")); continue; }
                    if (twoThere && (TwoNamesUnderSharpenedNoteRefused
                            || (formulaChordRules && CadenceRoll(_req.Seed, colInfo.GivenIndex + 300007) < TwoNamesUnderSharpenedNoteRefusedShare)))
                    { Count("two-names-under-sharpened-note"); detail?.Add(new RefusedPitch(pitch, "two-names-under-sharpened-note")); continue; }
                    if (_chordNotOfTheChord && formulaChordRules)
                    { Count("not-a-note-of-the-cadence-chord"); detail?.Add(new RefusedPitch(pitch, "not-a-note-of-the-cadence-chord")); continue; }
                    if (_chordSecondDoubled && formulaChordRules)
                    { Count("second-doubled-under-sharpened-note"); detail?.Add(new RefusedPitch(pitch, "second-doubled-under-sharpened-note")); continue; }
                    if (formulaChordRules && (PlacesChangedAtTheCadenceArrivalRefusedShare > 0 || SixthAtTheCadenceArrivalRefusedShare > 0 || ThirdDoubledAtTheCadenceArrivalRefusedShare > 0
                            || FifthDoubledAtTheCadenceArrivalRefusedShare > 0 || NoFifthAtTheCadenceArrivalRefusedShare > 0)
                        && CadenceArrivalRefusal(st, slot, pitch, candStart, candEnd) is string arrivalRefusal)
                    { Count(arrivalRefusal); detail?.Add(new RefusedPitch(pitch, arrivalRefusal)); continue; }
                }

                double rank = Jitter(slot, col, pitch) * 1e-6;
                if (weakPinClashes > 0) rank += weakPinClashes * FuturePinClashPrice;
                if (soggettoNoteNext is int soggettoNext
                    && !LeadsOntoTheSoggetto(st, slot, col, nextAttack, pitch, soggettoNext, factsOfNextNote with { PreviousPitch = pitch }, others))
                    rank += NoteBeforeTheSoggettoPrice;
                var probe = ProbeCandidateScored;
                var parts = probe is null ? null : new List<(double Amount, string Rules)>();
                if (parts is not null && weakPinClashes > 0)
                    parts.Add((weakPinClashes * FuturePinClashPrice, "future-pin-clash (priced)"));
                int lowest = judged.Count == 0 ? pitch : Math.Min(pitch, judgedLowest);
                // Ruling C93 (2026-10-26): the PAIR rules once per sounding
                // partner; the LINE rules once per note, below, whether or not
                // any partner sounds. Before C93 the line rules rode inside
                // the pair judgment — unpriced against no partner, charged
                // three times against three.
                bool dissonantWithASoundingVoice = false;
                bool formsHeldSuspension = false;
                // C113: the suspension formed would have its agent (this voice,
                // from the striker's side; the written striker, from the held
                // side) attack at the held voice's resolution.
                bool agentMoves = false;
                // C153 first amendment: this strike is the consonant fourth.
                bool consonantFourthCandidate = false;
                foreach (var u in judged)
                {
                    var ctx = PairContextJudged(st, local, col, pitch, u);
                    if (ctx.PartnerHeldSuspension)
                    {
                        formsHeldSuspension = true;
                        if (_agentMovesPrice != 0 && AttacksAtResolutionOf(st, slot, col, u)) agentMoves = true;
                    }
                    if (GrammarParser.IsConsonantFourthStrike(in ctx)) consonantFourthCandidate = true;
                    bool vsLowest = u.Pitch == lowest || pitch == lowest;
                    var ruleset = vsLowest ? _lowestRuleset : _upperRuleset;
                    // The rank reads the total alone; the violations and their
                    // text are built only for the candidate probe (2026-11-04).
                    ConsonanceClass vertical;
                    if (parts is null)
                    {
                        rank += ruleset.ScorePairPenalty(in ctx, _req.Weights, out vertical);
                    }
                    else
                    {
                        var assessment = ruleset.ScorePair(in ctx, _req.Weights, out vertical);
                        rank += assessment.TotalPenalty;
                        if (assessment.TotalPenalty > 0)
                            parts.Add((assessment.TotalPenalty,
                                string.Join("+", assessment.Violations.Select(v => v.RuleId).Distinct())));
                    }
                    if (vertical == ConsonanceClass.Dissonance) dissonantWithASoundingVoice = true;
                }
                var lineCtx = LineContextAt(st, local, col, pitch, dissonantWithASoundingVoice);
                if (parts is null)
                {
                    rank += _lowestRuleset.ScoreLinePenalty(in lineCtx, _req.Weights);
                }
                else
                {
                    var lineAssessment = _lowestRuleset.ScoreLine(in lineCtx, _req.Weights);
                    rank += lineAssessment.TotalPenalty;
                    if (lineAssessment.TotalPenalty > 0)
                        parts.Add((lineAssessment.TotalPenalty,
                            string.Join("+", lineAssessment.Violations.Select(v => v.RuleId).Distinct())));
                }
                // Ruling C102: the style prefers the held tone's suspension —
                // once per candidate, however many held tones it suspends; from
                // the striker's side, or from the held side, where the candidate
                // will be held over a line a written voice strikes.
                bool heldSide = false;
                if (heldSideSuspends && !formsHeldSuspension) heldSide = formsHeldSuspension = true;
                if (heldSideSuspends && strikerMoves) agentMoves = true;
                // Probe (2026-11-19): with the upper-only switch, a pitch that is dissonant
                // over the held LOWEST note is not counted as suspension-making here (about
                // 3% of Palestrina's bar-start strikes against a held note stand above the
                // held lowest voice; about a quarter of ours did).
                if (formsHeldSuspension && !heldSide && ProbeSuspenderOnlyShare > 0
                    && !(ProbeSuspenderUpperOnly && StruckOverHeldLowest(st, slot, col, pitch, out _) != 0))
                    _suspenderScratch.Add(pitch);
                // Probe (2026-11-22): the pitches that make a held note a suspension from
                // the striker's side, for the bar's-middle test below.
                if (formsHeldSuspension && !heldSide && ProbeMiddleSuspenderWithheldShare > 0)
                    _middleSuspenderScratch.Add(pitch);
                // Probe (2026-11-22): the pitches that will BE the suspension — held over a
                // line where a voice already written strikes against them — for the
                // held-side test below. Not where the candidate would be the lowest note
                // (Palestrina's lowest voice is the suspended one in 4% of his suspensions).
                if (heldSide && ProbeHeldSuspenderOnlyShare > 0 && !bottomSlot)
                    _heldSuspenderScratch.Add(pitch);
                if (formsHeldSuspension && _heldSuspensionPreference != 0)
                {
                    rank -= _heldSuspensionPreference;
                    parts?.Add((-_heldSuspensionPreference, heldSide
                        ? "held-suspension preference, held side" : "held-suspension preference, striker side"));
                }
                // Ruling C153 first amendment: the consonant fourth IS the 4-3
                // suspension from the strong minim it is held across, against the
                // lowest voice still holding — a note that "will be held over a
                // line and become one there" (C102), with no new strike needed. It
                // takes the style's same preference, once per candidate. (Measured
                // 2026-11-22, composing as the app composes: licensed but not
                // preferred, the figure was written 0.00 to 0.08 times per 100
                // semibreves against Palestrina's 0.46 to 0.85.)
                else if (consonantFourthCandidate && _heldSuspensionPreference != 0)
                {
                    rank -= _heldSuspensionPreference;
                    parts?.Add((-_heldSuspensionPreference, "held-suspension preference, the consonant fourth"));
                }
                // Ruling C113: a suspension whose agent attacks at the
                // resolution is dearer — Palestrina's agent holds through it
                // 64.8% of the time.
                if (formsHeldSuspension && agentMoves && _agentMovesPrice != 0)
                {
                    rank += _agentMovesPrice;
                    parts?.Add((_agentMovesPrice, "agent moves at the resolution"));
                }
                // Ruling C113: the agent landing on the resolution tone at an
                // octave (0.66% of his agents) — at the resolution, once per
                // such partner; and at the preparation, where the written
                // striker's note at the resolution column is an octave from
                // the resolution the candidate will step down to.
                int octaves = _agentOctavePrice != 0 ? resolution.Octaves(pitch) : 0;
                if (heldSideSuspends && _agentOctavePrice != 0 && strikerAfter is int afterTone && expectedResolution >= 0
                    && afterTone != expectedResolution && (afterTone - expectedResolution) % 12 == 0)
                    octaves++;
                // The note held inside its given note: the striker's note at
                // its end an octave from — or, priced alike, the same as — the
                // tone it would step down to.
                if (heldThrough && _agentOctavePrice != 0 && throughAfter is int throughTone && throughResolution >= 0
                    && (throughTone - throughResolution) % 12 == 0)
                    octaves++;
                if (octaves > 0)
                {
                    rank += octaves * _agentOctavePrice;
                    parts?.Add((octaves * _agentOctavePrice, "agent at an octave of the resolution tone"));
                }
                // Ruling C113: the agent leaping from its strike note at the
                // resolution (5.2% of his agents; 30.0% move by step) — this
                // voice as the agent at the resolution, or the written striker
                // judged where the held note is placed.
                bool agentLeaps = resolution.OwnStrike is int strikeNote && Math.Abs(pitch - strikeNote) > 2
                    || heldSideSuspends && strikerAfter is int leapTone && Math.Abs(leapTone - strikerNote) > 2
                    || heldThrough && throughAfter is int throughLeap && Math.Abs(throughLeap - throughStrike) > 2;
                if (agentLeaps && _agentLeapPrice != 0)
                {
                    rank += _agentLeapPrice;
                    parts?.Add((_agentLeapPrice, "agent leaps at the resolution"));
                }
                // Ruling C114: the written striker's licensed exit, at the
                // licence's own cost of use — what the grammar would have
                // charged the striker had its next attack been judged.
                if (!_strikeExitOff && strikeExit is TreatmentCharge exitCharge)
                {
                    double exitPrice = exitCharge.BasePenalty * _req.Weights.WeightFor(exitCharge.RuleId);
                    if (exitPrice > 0)
                    {
                        rank += exitPrice;
                        parts?.Add((exitPrice, "the written striker's exit: " + exitCharge.RuleId));
                    }
                }
                if (!_strikeExitOff && ownExit is TreatmentCharge ownCharge && ownStrikeFacts is { HolderStands: false })
                {
                    // Priced here only where the grammar's own pair judgment
                    // did not (the holder's new note not standing); where it
                    // stands, the pair rules charged the licence already.
                    double exitPrice = ownCharge.BasePenalty * _req.Weights.WeightFor(ownCharge.RuleId);
                    if (exitPrice > 0)
                    {
                        rank += exitPrice;
                        parts?.Add((exitPrice, "own exit from the struck dissonance: " + ownCharge.RuleId));
                    }
                }
                // Ruling C103: the note after the voice's held-over note
                // prefers the step down, by the voice's position.
                if (heldOverPitch is int heldTone && (heldTone - pitch) is 1 or 2)
                {
                    double stepDown = _heldStepDownPreference[positionOfSlot];
                    if (stepDown != 0)
                    {
                        rank -= stepDown;
                        parts?.Add((-stepDown, "held-note step-down preference"));
                    }
                }
                // Ruling C115: a crotchet continuing a crotchet run — a step on
                // in the direction of the step before it — is preferred; not
                // where the candidate is a suspension's agent attacking at the
                // resolution, whose hold C113 prices (measured: at 300 the
                // preference overrode the move price and the on-the-line hold
                // fell 80% → 67%).
                if (_crotchetRunPreference != 0 && !(formsHeldSuspension && agentMoves)
                    && ContinuesCrotchetRun(st, local, col, pitch))
                {
                    rank -= _crotchetRunPreference;
                    parts?.Add((-_crotchetRunPreference, "crotchet run preference"));
                }
                // Probe (2026-11-15, his "measure it and fit that price to his figure"; test
                // program only): a crotchet struck on the bar's second or fourth crotchet,
                // reached by step, that is DISSONANT with a note another voice holds — the
                // passing crotchet, which is three in four of Palestrina's crotchets there
                // and one in four of ours — is preferred by this amount.
                if (ProbeOffCrotchetPassingPreference is double passingPreference && passingPreference != 0
                    && ownPrev is int steppedFrom && Math.Abs(pitch - steppedFrom) is 1 or 2
                    && IsOffCrotchetStep(slot, col))
                {
                    bool againstHeld = false;
                    foreach (var o in others)
                        if (o.Judge && !o.AttacksHere && (Math.Abs(pitch - o.Pitch) % 12) is 1 or 2 or 6 or 10 or 11)
                        { againstHeld = true; break; }
                    // Probe (2026-11-15, the 10% target): where neighbour prices are set,
                    // the preference is given only where the step ON in the same direction
                    // would not be dissonant with a note held through the next crotchet —
                    // the crotchet can pass. Where it could only turn back, it pays the
                    // neighbour's price now, while another pitch can still be chosen.
                    bool neighbourPricing = ProbeUpperNeighbourPrice != 0 || ProbeLowerNeighbourPrice != 0;
                    if (againstHeld && (!neighbourPricing || OnwardStepLands(st, local, col, pitch, Math.Sign(pitch - steppedFrom))))
                    {
                        rank -= passingPreference;
                        parts?.Add((-passingPreference, "off-crotchet passing preference"));
                    }
                    else if (againstHeld)
                    {
                        double turnPrice = pitch > steppedFrom ? ProbeUpperNeighbourPrice : ProbeLowerNeighbourPrice;
                        rank += turnPrice;
                        parts?.Add((turnPrice, "dissonant crotchet that cannot pass on"));
                    }
                }
                // Probe (2026-11-16; test program only): a crotchet on the bar's second or
                // fourth crotchet from which no step of the mode, up or down, lands without
                // dissonance against a note held through the next crotchet pays this price
                // (Palestrina leaves a crotchet onto the bar's start or middle by step 85.5%).
                if (ProbeCrotchetNoOnwardStepPrice != 0 && IsOffCrotchetStep(slot, col)
                    && !OnwardStepLands(st, local, col, pitch, 1, true) && !OnwardStepLands(st, local, col, pitch, -1, true))
                {
                    rank += ProbeCrotchetNoOnwardStepPrice;
                    parts?.Add((ProbeCrotchetNoOnwardStepPrice, "crotchet with no step onward"));
                }
                // Probe (2026-11-15, his "deltas ... held within 10%"; test program only):
                // returning down to the note the voice stepped UP from, where the note
                // between was a minim or less and dissonant with what another voice
                // sounded — the upper neighbour, 0.5% of Palestrina's dissonant crotchets
                // and a fifth of ours — pays this price.
                // Probe (2026-11-15, the 10% target; test program only): the holder's side
                // of the passing crotchet — a note held through a crotchet another voice
                // has ALREADY written on the bar's second or fourth crotchet, stepping
                // through in one direction, is preferred where it is dissonant with that
                // crotchet, by this amount for each such crotchet.
                if (ProbeHeldPassingPreference != 0)
                {
                    int passed = WrittenPassingCrotchetsAgainst(st, local, col, pitch);
                    if (passed > 0)
                    {
                        rank -= ProbeHeldPassingPreference * passed;
                        parts?.Add((-ProbeHeldPassingPreference * passed, "held against a written passing crotchet"));
                    }
                    // ... and pays where it makes a written step down and back up a
                    // dissonant lower neighbour (ours were near twice Palestrina's share).
                    if (ProbeHeldLowerNeighbourPrice != 0)
                    {
                        long noteEnd = _columns[col].Start + SlotLength(slot, col);
                        int neighbours = 0;
                        for (int u = col + 1; u < _columns.Length && _columns[u].Start < noteEnd; u++)
                            neighbours += WrittenPassingCrotchetsAt(st, slot, u, pitch, lowerNeighbour: true);
                        if (neighbours > 0)
                        {
                            rank += ProbeHeldLowerNeighbourPrice * neighbours;
                            parts?.Add((ProbeHeldLowerNeighbourPrice * neighbours, "held against a written lower neighbour"));
                        }
                    }
                }
                // Probe (2026-11-15, the 10% target; test program only): a price on each
                // kind of move from the voice's note before — the same note, a step, a
                // third, a larger leap — and on a move that turns back on the move before
                // it, to fit the written shares to Palestrina's.
                if (ProbeMovePrices is { } movePrices && ownPrev is int moveFrom)
                {
                    int by = Math.Abs(pitch - moveFrom);
                    double movePrice = by == 0 ? movePrices.Same : by <= 2 ? movePrices.Step
                        : by <= 4 ? movePrices.Third : movePrices.Leap;
                    // By the voice's place in the texture (2026-11-22, melody as source).
                    if (ProbeMovePriceByVoice?[positionOfSlot] is { Length: 4 } voiceMove)
                        movePrice += by == 0 ? voiceMove[0] : by <= 2 ? voiceMove[1] : by <= 4 ? voiceMove[2] : voiceMove[3];
                    if (by != 0 && ownPrevPrev is int moveFrom2 && moveFrom2 != moveFrom
                        && Math.Sign(pitch - moveFrom) != Math.Sign(moveFrom - moveFrom2))
                        movePrice += movePrices.TurnBack;
                    // A crotchet on the bar's second or fourth crotchet that follows the
                    // voice's note before: reached by the same note again, or by a leap.
                    if (ProbeWeakCrotchetMovePrices is { } weakPrices && by is 0 or > 2 && IsOffCrotchetStep(slot, col))
                        movePrice += by == 0 ? weakPrices.Same : weakPrices.Leap;
                    // Probe (2026-11-16): leaving a crotchet (or shorter note) that this note
                    // follows at once by the same note again or by a leap; Palestrina leaves
                    // a crotchet onto the bar's start or middle by step 85.5% of the time.
                    if (ProbeLeaveCrotchetNotByStepPrice != 0 && by is 0 or > 2 && ContiguousWithPrev(slot, col)
                        && PrevStartOf(slot, col) is int leftCol && leftCol >= 0
                        && SlotLength(slot, leftCol) <= (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4)
                        movePrice += ProbeLeaveCrotchetNotByStepPrice;
                    // Rocking between two pitches: A B A, and the candidate is B again.
                    if (ProbeRockingPrice != 0 && by != 0 && ownPrevPrev == pitch
                        && PrevStartOf(slot, col) is int r1 && r1 >= 0 && PrevStartOf(slot, r1) is int r2 && r2 >= 0
                        && PrevStartOf(slot, r2) is int r3 && r3 >= 0 && st.Assignment[local][r3] == moveFrom)
                        movePrice += ProbeRockingPrice;
                    if (movePrice != 0) { rank += movePrice; parts?.Add((movePrice, "move price")); }
                }
                double neighbourPrice = ownPrev is int nbNote && ownPrevPrev is int nbOrigin && pitch == nbOrigin
                    ? ((nbNote - nbOrigin) is 1 or 2 ? ProbeUpperNeighbourPrice
                        : (nbNote - nbOrigin) is -1 or -2 ? ProbeLowerNeighbourPrice : 0) : 0;
                if (neighbourPrice != 0 && ownPrev is int neighbour
                    && ContiguousWithPrev(slot, col)
                    && SlotLength(slot, PrevStartOf(slot, col)) <= (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2)
                {
                    foreach (var o in others)
                    {
                        if (!o.Judge) continue;
                        var neighbourCtx = PairContextJudged(st, local, col, pitch, o);
                        if (neighbourCtx.PrevCfPitch is int against
                            && (Math.Abs(neighbour - against) % 12) is 1 or 2 or 6 or 10 or 11)
                        {
                            rank += neighbourPrice;
                            parts?.Add((neighbourPrice, "neighbour note price"));
                            break;
                        }
                    }
                }
                // 2026-11-05 (his order on the top voice's contour): leaving
                // the phrase's maximum by step is preferred; touching the
                // phrase's maximum again pays, more at each touch.
                if (_peakDepartureStepPreference != 0 && prevIsPhraseMax
                    && ownPrev is int peakLeft && (peakLeft - pitch) is 1 or 2)
                {
                    rank -= _peakDepartureStepPreference;
                    parts?.Add((-_peakDepartureStepPreference, "peak departure step preference"));
                }
                if (_peakRetouchPrice != 0 && phraseMaxSoFar is int peakSoFar && pitch == peakSoFar)
                {
                    double retouch = _peakRetouchPrice * phraseMaxTouches;
                    rank += retouch;
                    parts?.Add((retouch, "peak retouch price"));
                }
                // C121 first amendment: the bass touching its drawn floor again
                // pays, more at each touch (see the field).
                if (floorTouches > 0 && pitch <= drawnFloor)
                {
                    double floorRetouch = _bassFloorRetouchPrice * floorTouches;
                    rank += floorRetouch;
                    parts?.Add((floorRetouch, "bass floor retouch price"));
                }
                if (ceilingTouches > 0 && pitch >= drawnCeiling)
                {
                    double ceilingRetouch = _topCeilingRetouchPrice * ceilingTouches;
                    rank += ceilingRetouch;
                    parts?.Add((ceilingRetouch, "soprano ceiling retouch price"));
                }
                // 2026-11-05: the third-skip's own price (see the field).
                if (_thirdSkipPrice != 0 && ownPrev is int thirdFrom && Math.Abs(pitch - thirdFrom) is 3 or 4)
                {
                    rank += _thirdSkipPrice;
                    parts?.Add((_thirdSkipPrice, "third-skip price"));
                }
                // Ruling C120: where the side rule is lifted, a candidate on the
                // other side of the sounding cantus firmus from its voice's place
                // pays its position's crossing price, and (the first amendment) a
                // candidate in unison with it its position's unison price.
                if (_cantusSideOff && _req.FixedVoices.Count > 0 && _req.FixedVoices[0].Sounding
                    && _fixedPitch[0][col] is int cantusHere)
                {
                    if (pitch == cantusHere)
                    {
                        double unisonPrice = _cantusUnisonPrice[positionOfSlot];
                        if (unisonPrice != 0)
                        {
                            rank += unisonPrice;
                            parts?.Add((unisonPrice, "cantus unison price"));
                        }
                    }
                    else if (_req.FreeSlots[slot].Above ? pitch < cantusHere : pitch > cantusHere)
                    {
                        double crossPrice = _cantusCrossingPrice[positionOfSlot];
                        if (crossPrice != 0)
                        {
                            rank += crossPrice;
                            parts?.Add((crossPrice, "cantus crossing price"));
                        }
                    }
                }
                // Probe (2026-11-18, his listening to the "Rests test" pieces: the
                // given melody heard as the top line): the highest written voice
                // pays for a pitch below a sounding given melody's note, and for
                // that melody's own note.
                if ((ProbeTopUnderGivenPrice != 0 || ProbeTopOnGivenPrice != 0) && positionOfSlot == 0)
                    for (int f = 1; f < _req.FixedVoices.Count; f++)
                    {
                        if (!_req.FixedVoices[f].UserNotes || !_req.FixedVoices[f].Sounding) continue;
                        double givenPrice;
                        if (ProbeTopGivenWholeNote == 0)
                        {
                            if (_fixedPitch[f][col] is not int givenHere) continue;
                            givenPrice = pitch < givenHere ? ProbeTopUnderGivenPrice : pitch == givenHere ? ProbeTopOnGivenPrice : 0;
                        }
                        else
                        {
                            // Over the candidate's whole length: 1 = by the share of its
                            // time spent under (on) the melody; 2 = in full if at any time.
                            long underTime = 0, onTime = 0, noteTime = 0;
                            for (int c = col; c < nextAttack && c < _columns.Length; c++)
                            {
                                long len = _columns[c].Length;
                                noteTime += len;
                                if (_fixedPitch[f][c] is not int givenThere) continue;
                                if (pitch < givenThere) underTime += len; else if (pitch == givenThere) onTime += len;
                            }
                            if (noteTime == 0) continue;
                            givenPrice = ProbeTopGivenWholeNote == 1
                                ? (ProbeTopUnderGivenPrice * underTime + ProbeTopOnGivenPrice * onTime) / noteTime
                                : (underTime > 0 ? ProbeTopUnderGivenPrice : 0) + (onTime > 0 ? ProbeTopOnGivenPrice : 0);
                        }
                        if (givenPrice == 0) continue;
                        rank += givenPrice;
                        parts?.Add((givenPrice, "top voice under or on the given melody"));
                    }
                // Probe (2026-11-19; see the field): leaving a dissonance struck over the
                // held lowest note on the bar's start or middle other than by the step down.
                if (struckOverHeld != 0 && ownPrev is int struckNote && !(struckNote - pitch is 1 or 2)
                    && ProbeStruckOverHeldNotDownPrice![struckOverHeld] is double notDownPrice && notDownPrice != 0)
                {
                    rank += notDownPrice;
                    parts?.Add((notDownPrice, "a dissonance struck over the held lowest note not left by the step down"));
                }
                // The same at the strike itself: a note stepped UP into, dissonant over the
                // held lowest note on the bar's start or middle and ending while that note
                // still holds, can only go on up (a dissonance entered by step leaves in the
                // same direction, the upper neighbour being refused): it cannot step down.
                if (ProbeStruckOverHeldNotDownPrice is { } strikePrices && ownPrev is int steppedUpFrom
                    && pitch - steppedUpFrom is 1 or 2 && ContiguousWithPrev(slot, col)
                    && StruckOverHeldLowest(st, slot, col, pitch, out long lowEnd) is int strikeKind && strikeKind != 0
                    && _columns[col].Start + SlotLength(slot, col) <= lowEnd && strikePrices[strikeKind] != 0)
                {
                    rank += strikePrices[strikeKind];
                    parts?.Add((strikePrices[strikeKind], "a dissonance struck over the held lowest note that cannot step down"));
                }
                if (ProbeStruckOverHeldNotDownPrice is not null
                    && HeldUnderStrikeNotLeftDownPrice(st, local, col, pitch) is double heldUnderPrice && heldUnderPrice != 0)
                {
                    rank += heldUnderPrice;
                    parts?.Add((heldUnderPrice, "held as the lowest note under a struck dissonance not left by the step down"));
                }
                // Ruling C105: among the vocabulary's dissonances, the figure's
                // drawn one is preferred.
                if (figure >= 0
                    && (figureKind == FigureRequirement.StrikeLeavesRoom
                        ? FigureLeavesRoom(st, figure, pitch, drawnOnly: true)
                        : figureKind is not (FigureRequirement.Resolution or FigureRequirement.StrikerResolution)
                          && FigureAllows(figure, figureKind, figurePartner, pitch, drawnOnly: true)))
                {
                    rank -= FigureDrawnIntervalPreference;
                    parts?.Add((-FigureDrawnIntervalPreference, "suspension figure: the drawn dissonance"));
                }
                // Ruling C94: the voice's mutable design, priced (probe-drawn).
                if (_designBySlot is not null)
                {
                    double designPrice = DesignPrice(st, local, col, pitch, ownPrev, others);
                    rank += designPrice;
                    if (parts is not null && designPrice > 0) parts.Add((designPrice, "design"));
                }
                // C207 third amendment: the way down from the top voice's highest note.
                if (LooksAheadFromTheHighestNote && !pinActive && !imitationPin && !requiredHere)
                {
                    double wayDown = WayDownPrice(st, slot, col, pitch, ownPrev);
                    rank += wayDown;
                    if (parts is not null && wayDown > 0) parts.Add((wayDown, "the way down from the highest note"));
                }
                // Ruling C156 seventh amendment: the root of a diminished triad rising a
                // semitone is preferred; a note that completes a diminished triad is
                // preferred over a lowest note written to step down a tone and pays over one
                // written to do anything else, and does not pay the price on the third in
                // the lowest voice (C144), that being this triad's own position.
                if (_diminishedAdmitted)
                {
                    if (leavesDiminishedRoot && ownPrev is int rootLeft && pitch - rootLeft == 1)
                    {
                        rank -= _diminishedRootRises;
                        parts?.Add((-_diminishedRootRises, "style: the diminished triad's root rises a semitone"));
                    }
                    double formedTerm = DiminishedFormedTerm(pitch, out bool formedDiminished);
                    if (formedDiminished) formedTerm -= ThirdInBassPrice(slot, pitch, judged);
                    if (formedTerm != 0)
                    {
                        rank += formedTerm;
                        parts?.Add((formedTerm, "style: a diminished triad completed"));
                    }
                }
                if (parts is null)
                {
                    rank += AdjacencySpacing(slot, pitch, judged, violations: null, col);
                    rank += UnisonPrice(slot, pitch, judged);
                    rank += ThirdVoiceOnOnePitch(slot, pitch, judged);
                    rank += SecondLeapPrice(lineFacts, pitch);
                    rank += CadenceChordPrice(st, slot, col, pitch, candStart, candEnd, others);
                    rank += ThirdInBassPrice(slot, pitch, judged);
                    rank += BlockTriadPrice(col, pitch, judged);
                    rank += IncompleteTriadPrice(st, local, col, pitch, judged);
                    rank += CompleteTriadsAheadPrice(triadsAhead, pitch);
                    rank += VoiceCrossingPrice(slot, pitch, judged);
                    rank += MinorTriadPrice(pitch, judged);
                    rank += StyleRootMovePrice(slot, pitch, judged, probeRootBefore);
                    rank += LastNoteBeforeRestPrice(slot, col, pitch, ownPrev, judged, st, local);
                    rank += FormPrice(slot, pitch);
                    rank += UnplannedMajorThirdPrice(lineFacts, pitch, pinActive && pinnedTone == pitch);
                    rank += LastSonorityOtherTonePrice(lineFacts, pitch);
                    rank += RootMovePrice(slot, pitch, judged, probeRootBefore, probeRootBeforeThat);
                    rank += CloseOnFinal(slot, pitch, col, violations: null);
                    rank += CadenceSemitoneArrival(slot, pitch, col, others, ownPrev, violations: null);
                    rank += CrossRelation(pitch, others, violations: null);
                    rank += OpeningLowestVoicePrice(st, slot, col, pitch);
                    rank += RunDiscipline(slot, pitch, col, runCtx, ownPrev, ownPrevPrev, violations: null);
                }
                else
                {
                    void Term(double amount, string name) { rank += amount; if (amount > 0) parts.Add((amount, name)); }
                    Term(AdjacencySpacing(slot, pitch, judged, violations: null, col), "engine: adjacency-spacing");
                    Term(UnisonPrice(slot, pitch, judged), "engine: unison");
                    Term(ThirdVoiceOnOnePitch(slot, pitch, judged), "engine: a third voice on one and the same pitch");
                    Term(SecondLeapPrice(lineFacts, pitch), "engine: a second leap in a row the same way");
                    Term(CadenceChordPrice(st, slot, col, pitch, candStart, candEnd, others), "engine: the chord under a cadence's sharpened note");
                    Term(ThirdInBassPrice(slot, pitch, judged), "style: third in the lowest voice");
                    Term(BlockTriadPrice(col, pitch, judged), "style: a chordal block's sonority is not a complete triad");
                    Term(IncompleteTriadPrice(st, local, col, pitch, judged), "style: three or more voices leave the triad incomplete");
                    Term(CompleteTriadsAheadPrice(triadsAhead, pitch), "style: incomplete triads ahead");
                    Term(VoiceCrossingPrice(slot, pitch, judged), "style: voices crossed");
                    Term(MinorTriadPrice(pitch, judged), "style: a minor triad");
                    Term(StyleRootMovePrice(slot, pitch, judged, probeRootBefore), "style: how the root moves");
                    Term(LastNoteBeforeRestPrice(slot, col, pitch, ownPrev, judged, st, local), "style: a voice's last note before a rest");
                    Term(FormPrice(slot, pitch), "style: form of a two-form degree");
                    Term(UnplannedMajorThirdPrice(lineFacts, pitch, pinActive && pinnedTone == pitch), "style: a major third the plan did not put in the last sonority");
                    Term(LastSonorityOtherTonePrice(lineFacts, pitch), "style: the last sonority holds another tone");
                    Term(RootMovePrice(slot, pitch, judged, probeRootBefore, probeRootBeforeThat), "probe: root move");
                    Term(CloseOnFinal(slot, pitch, col, violations: null), "engine: close-on-final");
                    Term(CadenceSemitoneArrival(slot, pitch, col, others, ownPrev, violations: null), "engine: cadence-semitone-arrival");
                    Term(CrossRelation(pitch, others, violations: null), "engine: cross-relation");
                    Term(OpeningLowestVoicePrice(st, slot, col, pitch), "style: the lowest voice begins on another degree");
                    Term(RunDiscipline(slot, pitch, col, runCtx, ownPrev, ownPrevPrev, violations: null), "engine: run-discipline");
                    parts.Add((0, $"#judged-pairs={judged.Count}"));
                    if (PairProbeLabel(slot, col, pitch, others) is string pairLabel)
                        parts.Add((0, pairLabel));
                    probe!(slot, col, pitch, rank, parts);
                }
                if (innerUnisonDeferred) heldInnerUnison = (pitch, rank);
                // Ruling C157: a note in parallel perfect motion that passed every other
                // gate. Under LastInTheRanking it stands behind every other note; under
                // OnlyWhereNothingElseSurvives it is set aside until the list is known.
                else if (parallelPerfect && (_parallelPolicy == ParallelPerfectPolicy.LastInTheRanking || parallelLicensed))
                    ranked.Add((pitch, rank + ParallelPerfectLastPrice));
                else if (parallelPerfect) _parallelHeldScratch.Add((pitch, rank));
                else ranked.Add((pitch, rank));
            }
            if (heldInnerUnison is { } innerUnison)
            {
                if (ranked.Count == 0) ranked.Add(innerUnison);
                else { Count("inner-cantus-unison"); detail?.Add(new RefusedPitch(innerUnison.Pitch, "inner-cantus-unison")); }
            }
            // Ruling C157: the notes set aside for parallel perfect motion are refused
            // where any other note survived; where none did they are the decision's
            // candidates, so that the rule never leaves a voice with no note to sing.
            if (_parallelHeldScratch.Count > 0)
            {
                if (ranked.Count == 0)
                {
                    bool sentBack = false;
                    if (_parallelSendBacks > 0)
                    {
                        // The answer here depends on how often the search has come to
                        // this place, which the memo's key does not carry.
                        memoUsable = false;
                        var place = (slot, col);
                        int timesHere = _parallelOnlyWayArrivals.TryGetValue(place, out int arrivedBefore) ? arrivedBefore + 1 : 1;
                        _parallelOnlyWayArrivals[place] = timesHere;
                        sentBack = timesHere <= _parallelSendBacks;
                    }
                    if (sentBack) Count(ParallelPerfectSentBack);
                    else
                    {
                        ranked.AddRange(_parallelHeldScratch);
                        Count(pinActive || imitationPin ? ParallelPerfectPlannedToneTaken : ParallelPerfectTakenAsTheOnlyWay);
                    }
                }
                else
                    foreach (var held in _parallelHeldScratch)
                    { Count(ParallelPerfectRefusal); detail?.Add(new RefusedPitch(held.Pitch, ParallelPerfectRefusal)); }
                _parallelHeldScratch.Clear();
            }

            // 2026-11-05 (the departure diagnosis, probe only): where the voice's
            // previous note is the phrase's maximum so far, the probe sees every
            // surviving candidate with its rank and every refused pitch with its
            // gate. Nothing in production sets the hook.
            if (prevIsPhraseMax && ProbePeakDeparture is { } departureProbe && ownPrev is int departedPeak)
                departureProbe(new PeakDepartureProbeEvent(slot, col, departedPeak,
                    ranked.Select(r => (r.Item1, r.Item2)).ToList(),
                    detail is null ? Array.Empty<RefusedPitch>() : detail.ToList(),
                    CadencePin: pinActive, ImitationPin: imitationPin));
            // 2026-11-15 (his "trace why the voices move by step so seldom", probe only):
            // at every decision whose voice has a note before, that note (in Peak's
            // place), every surviving candidate with its rank and every refused pitch
            // with its gate. Nothing in production sets the hook.
            // 2026-11-15 (probe only): at a freely chosen crotchet on the bar's second or
            // fourth crotchet that follows the voice's note before, what became of each
            // pitch of the mode a step away: dissonant with a held note or not, and
            // either surviving or refused, with the gate.
            // Probe (2026-11-22, melody as source; test program only): on the bar's start
            // or middle, a note judged strong whose pitch is dissonant over the HELD lowest
            // note — at this share of such places it is not offered while another pitch
            // remains. It stands before the tests below, so they choose among what is left.
            if ((ProbeOverHeldLowestWithheldStart > 0 || ProbeOverHeldLowestWithheldMiddle > 0)
                && !pinActive && !imitationPin && _slotIsStrong[slot][col])
            {
                long intoBar = colInfo.Start % (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                double overShare = intoBar == 0 ? ProbeOverHeldLowestWithheldStart
                    : intoBar == (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2 ? ProbeOverHeldLowestWithheldMiddle : 0;
                if (overShare > 0 && ((uint)(slot * 198491317 + col * 6542989 + 61) % 1000) < overShare * 1000)
                {
                    bool otherRemains = false;
                    foreach (var r in ranked)
                        if (StruckOverHeldLowest(st, slot, col, r.Item1, out _) == 0) { otherRemains = true; break; }
                    if (otherRemains) ranked.RemoveAll(r => StruckOverHeldLowest(st, slot, col, r.Item1, out _) != 0);
                }
            }
            // Probe (2026-11-22, melody as source; test program only): the suspender-only
            // test from the held voice's side — where a pitch survives that would be held
            // over a line as a suspension against a voice already written, at this share
            // of such places only such pitches are offered. (When one of Palestrina's upper
            // voices holds a note over the bar's start and then steps down, another voice
            // strikes a dissonance against it 56% of the time; the melody-as-source pieces
            // 47%, the test above reaching only the voice that strikes.)
            if (ProbeHeldSuspenderOnlyShare > 0 && _heldSuspenderScratch.Count > 0 && !pinActive && !imitationPin
                && ((uint)(slot * 39916801 + col * 87178291 + 97) % 1000) < ProbeHeldSuspenderOnlyShare * 1000)
            {
                bool anyHeld = false;
                foreach (var r in ranked) if (_heldSuspenderScratch.Contains(r.Item1)) { anyHeld = true; break; }
                if (anyHeld) ranked.RemoveAll(r => !_heldSuspenderScratch.Contains(r.Item1));
            }
            // Probe (2026-11-22, melody as source; test program only): the note after a
            // dissonance struck over the held lowest note on the bar's start or middle —
            // where the step down from it survives, at this share of such places only the
            // step down is offered. (Palestrina's four-voice movements leave such a note by
            // the step down 77.0% of the time; the prices of ProbeStruckOverHeldNotDownPrice
            // brought the melody-as-source pieces to 54%.)
            if (ProbeStruckOverHeldStepDownOnlyShare > 0 && ownPrev is int leftDissonance && !pinActive && !imitationPin
                && StruckOverHeldLowestBefore(st, local, col) != 0
                && ((uint)(slot * 433494437 + col * 28657 + 83) % 1000) < ProbeStruckOverHeldStepDownOnlyShare * 1000)
            {
                bool downSurvives = false;
                foreach (var r in ranked) if (leftDissonance - r.Item1 is 1 or 2) { downSurvives = true; break; }
                if (downSurvives) ranked.RemoveAll(r => !(leftDissonance - r.Item1 is 1 or 2));
            }
            // Probe (2026-11-22, melody as source; test program only): the same from the
            // held note's side — a candidate that would be the lowest note, held under a
            // dissonance a voice already written strikes on the bar's start or middle and
            // does not leave by the step down, is not offered at this share of places
            // while another pitch remains. (Needs ProbeStruckOverHeldNotDownPrice set: it
            // reads that test's own account of such strikes.)
            if (ProbeHeldUnderStrikeNotDownWithheldShare > 0 && ProbeStruckOverHeldNotDownPrice is not null
                && !pinActive && !imitationPin
                && ((uint)(slot * 1000003 + col * 7368787 + 89) % 1000) < ProbeHeldUnderStrikeNotDownWithheldShare * 1000)
            {
                bool otherRemains = false;
                foreach (var r in ranked)
                    if (HeldUnderStrikeNotLeftDownPrice(st, local, col, r.Item1) == 0) { otherRemains = true; break; }
                if (otherRemains) ranked.RemoveAll(r => HeldUnderStrikeNotLeftDownPrice(st, local, col, r.Item1) != 0);
            }
            // Probe (2026-11-22, melody as source; test program only): the same two faults
            // from the HELD note's side, where the striking voice was written first. A
            // candidate that would be the lowest note, held over a bar's start where a voice
            // already written strikes a dissonance above it; and a candidate that would be
            // held through a bar's middle where a voice already written strikes a minim
            // dissonant with it — each not offered, at its share of places, while another
            // pitch remains.
            if (ProbeHeldLowestUnderStrikeWithheldShare > 0 && !pinActive && !imitationPin
                && ((uint)(slot * 715827883 + col * 39916801 + 73) % 1000) < ProbeHeldLowestUnderStrikeWithheldShare * 1000)
            {
                bool otherRemains = false;
                foreach (var r in ranked)
                    if (!HeldUnderStandingStrike(st, local, col, r.Item1, middle: false, lowestOnly: true)) { otherRemains = true; break; }
                if (otherRemains) ranked.RemoveAll(r => HeldUnderStandingStrike(st, local, col, r.Item1, middle: false, lowestOnly: true));
            }
            if (ProbeHeldThroughMiddleStrikeWithheldShare > 0 && !pinActive && !imitationPin
                && ((uint)(slot * 87178291 + col * 479001599 + 79) % 1000) < ProbeHeldThroughMiddleStrikeWithheldShare * 1000)
            {
                bool otherRemains = false;
                foreach (var r in ranked)
                    if (!HeldUnderStandingStrike(st, local, col, r.Item1, middle: true, lowestOnly: false)) { otherRemains = true; break; }
                if (otherRemains) ranked.RemoveAll(r => HeldUnderStandingStrike(st, local, col, r.Item1, middle: true, lowestOnly: false));
            }
            // Probe (2026-11-22, melody as source; test program only): on the bar's middle, a
            // note of a minim or longer, judged strong or weak, whose pitch is a second, a
            // tritone or a seventh from a note another voice holds there — at this share of
            // such places it is not offered while another pitch remains. (Palestrina's
            // minims on the bar's middle are dissonant with a held note 4.9% of the time;
            // the melody-as-source pieces 9% to 13%, most of them passing minims in bars
            // whose rhythm a plan prescribes.)
            if (ProbeMiddleLongDissonantWithheldShare > 0 && !pinActive && !imitationPin && CrotchetPlaceOf(col) == 2
                && SlotLength(slot, col) == (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2
                && ((uint)(slot * 512927357 + col * 334214459 + 71) % 1000) < ProbeMiddleLongDissonantWithheldShare * 1000)
            {
                bool DissonantWithHeld(int p)
                {
                    foreach (var o in others)
                        if (o.Judge && !o.AttacksHere && (Math.Abs(p - o.Pitch) % 12) is 1 or 2 or 6 or 10 or 11) return true;
                    // A fourth above the held LOWEST note is a dissonance too (Palestrina's
                    // minims there: 0.57 per 1,000 notes; the melody-as-source pieces 4.2).
                    return StruckOverHeldLowest(st, slot, col, p, out _) == 5;
                }
                bool otherRemains = false;
                foreach (var r in ranked) if (!DissonantWithHeld(r.Item1)) { otherRemains = true; break; }
                if (otherRemains) ranked.RemoveAll(r => DissonantWithHeld(r.Item1));
            }
            // Probe (2026-11-22, melody as source; test program only): on the bar's middle,
            // a note judged strong whose pitch makes another voice's held note a suspension
            // — at this share of such places it is not offered while another pitch remains.
            if (ProbeMiddleSuspenderWithheldShare > 0 && _middleSuspenderScratch.Count > 0
                && !pinActive && !imitationPin && _slotIsStrong[slot][col] && CrotchetPlaceOf(col) == 2
                && ((uint)(slot * 314606869 + col * 252097800 + 67) % 1000) < ProbeMiddleSuspenderWithheldShare * 1000)
            {
                bool otherRemains = false;
                foreach (var r in ranked) if (!_middleSuspenderScratch.Contains(r.Item1)) { otherRemains = true; break; }
                if (otherRemains) ranked.RemoveAll(r => _middleSuspenderScratch.Contains(r.Item1));
            }
            // Probe (2026-11-16; test program only): where a step from the voice's note
            // before survives, at this share of such places the thirds and leaps are not
            // offered at all — so a search that backs up to this note takes the other
            // step or the same note, or backs up further, and does not fall to a leap.
            // (At first arrival a step stands first 59% of the time on the bar's start
            // and middle, Palestrina's own rate; the loss came after backing up.)
            if (ProbeStepsOnlyShare > 0 && ownPrev is int stepsFrom && !pinActive && !imitationPin
                && ContiguousWithPrev(slot, col)
                && ((uint)(slot * 7919 + col * 104729 + 13) % 1000) < ProbeStepsOnlyShare * 1000)
            {
                // Probe (2026-11-19, the seed 4 measure 78 trace): on the bar's start, a step
                // that lands on a dissonance over the held lowest note does not count as a
                // surviving step, so where only such steps are left the leaps and the same
                // note stay on offer. (Palestrina's four-voice movements: a step up there
                // lands on a dissonance 6.5% of the time, ours 20.3%; 37% of his strikes
                // there are leaps or the same note again.)
                bool heldLowestTest = ProbeStepsOnlyConsonantOverHeld
                    && colInfo.Start % (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE == 0;
                bool stepSurvives = false;
                foreach (var r in ranked)
                    if (Math.Abs(r.Item1 - stepsFrom) is 1 or 2
                        && !(heldLowestTest && StruckOverHeldLowest(st, slot, col, r.Item1, out _) != 0)) { stepSurvives = true; break; }
                bool sameToo = ((uint)(slot * 15485863 + col * 32452843 + 5) % 1000) < ProbeStepsOnlySameShare * 1000;
                if (stepSurvives) ranked.RemoveAll(r => Math.Abs(r.Item1 - stepsFrom) > 2 || (sameToo && r.Item1 == stepsFrom));
                // Where no step survives: at this share of such places a leap larger than a
                // third is not offered either, even if nothing then remains — the search
                // backs up to the note before, where another choice may leave a step open.
                else if (ProbeLeapWithheldShare > 0
                    && ((uint)(slot * 2038074743 + col * 122949829 + 43) % 1000) < ProbeLeapWithheldShare * 1000)
                    ranked.RemoveAll(r => Math.Abs(r.Item1 - stepsFrom) > 4);
            }
            // Probe (2026-11-16; test program only): on the bar's second or fourth crotchet,
            // where a crotchet that can PASS survives (a step from the note before,
            // dissonant with a note another voice holds, and the step on in the same
            // direction lands without dissonance against what is held there), at this
            // share of such places only such crotchets are offered. Palestrina's
            // crotchets there are dissonant with a held note 74.6% of the time, and 83.3%
            // of the dissonant ones pass.
            if (ProbePassingOnlyShare > 0 && ownPrev is int passFrom && !pinActive && !imitationPin
                && IsOffCrotchetStep(slot, col)
                && ((uint)(slot * 49979687 + col * 86028121 + 3) % 1000) < ProbePassingOnlyShare * 1000)
            {
                bool CanPass(int p)
                {
                    if (Math.Abs(p - passFrom) is not (1 or 2)) return false;
                    bool againstHeld = false;
                    foreach (var o in others)
                        if (o.Judge && !o.AttacksHere && (Math.Abs(p - o.Pitch) % 12) is 1 or 2 or 6 or 10 or 11) { againstHeld = true; break; }
                    return againstHeld && OnwardStepLands(st, local, col, p, Math.Sign(p - passFrom));
                }
                bool anyCanPass = false;
                foreach (var r in ranked) if (CanPass(r.Item1)) { anyCanPass = true; break; }
                if (anyCanPass) ranked.RemoveAll(r => !CanPass(r.Item1));
                // Where none can pass: a step that is dissonant with a held note and cannot
                // pass on could only turn back (a neighbour note) — at this share of such
                // places it is not offered while another pitch remains (Palestrina's
                // dissonant crotchets are lower neighbours 13.1%, upper neighbours 0.5%).
                else if (ProbeNeighbourWithheldShare > 0
                    && ((uint)(slot * 15487469 + col * 179424673 + 29) % 1000) < ProbeNeighbourWithheldShare * 1000)
                {
                    bool Neighbour(int p)
                    {
                        if (Math.Abs(p - passFrom) is not (1 or 2)) return false;
                        foreach (var o in others)
                            if (o.Judge && !o.AttacksHere && (Math.Abs(p - o.Pitch) % 12) is 1 or 2 or 6 or 10 or 11) return true;
                        return false;
                    }
                    bool otherRemains = false;
                    foreach (var r in ranked) if (!Neighbour(r.Item1)) { otherRemains = true; break; }
                    if (otherRemains) ranked.RemoveAll(r => Neighbour(r.Item1));
                }
            }
            // Probe (2026-11-16; test program only): on the bar's second or fourth crotchet,
            // where some candidate has a step of the mode onward (up or down) that lands
            // without dissonance against everything known to sound on the next crotchet,
            // at this share of such places only such candidates are offered (Palestrina
            // leaves a crotchet onto the bar's start or middle by step 85.5%; ours 65%).
            if (ProbeOnwardOnlyShare > 0 && ownPrev is not null && !pinActive && !imitationPin
                && IsOffCrotchetStep(slot, col)
                && ((uint)(slot * 32452867 + col * 49979693 + 37) % 1000) < ProbeOnwardOnlyShare * 1000)
            {
                bool Onward(int p) => OnwardStepLands(st, local, col, p, 1, true) || OnwardStepLands(st, local, col, p, -1, true);
                bool anyOnward = false;
                foreach (var r in ranked) if (Onward(r.Item1)) { anyOnward = true; break; }
                if (anyOnward) ranked.RemoveAll(r => !Onward(r.Item1));
            }
            // Probe (2026-11-16; test program only): the fourth note of a rocking between
            // two pitches (A B A, and the candidate is B again) is not offered, at this
            // share of such places, while another pitch remains (Palestrina's notes
            // inside such rocking: 7.7%; with thirds and leaps withheld ours ran to 9%).
            if (ProbeRockingWithheldShare > 0 && ownPrev is int rockA && ownPrevPrev is int rockB && rockA != rockB
                && !pinActive && !imitationPin
                && PrevStartOf(slot, col) is int rk1 && rk1 >= 0 && PrevStartOf(slot, rk1) is int rk2 && rk2 >= 0
                && PrevStartOf(slot, rk2) is int rk3 && rk3 >= 0 && st.Assignment[local][rk3] == rockA
                && ((uint)(slot * 86028157 + col * 15485867 + 41) % 1000) < ProbeRockingWithheldShare * 1000)
            {
                bool otherPitch = false;
                foreach (var r in ranked) if (r.Item1 != rockB) { otherPitch = true; break; }
                if (otherPitch) ranked.RemoveAll(r => r.Item1 == rockB);
            }
            // Probe (2026-11-16; test program only): a crotchet on the bar's middle judged as
            // a weak note (see ApplyNoteLength) may be dissonant with a held note only as a
            // passing note — reached by step, with the step on in the same direction
            // landing without dissonance against what is held there.
            if (ProbeMiddleCrotchetWeakShare > 0 && CrotchetPlaceOf(col) == 2 && !_slotIsStrong[slot][col]
                && !pinActive && !imitationPin)
            {
                bool MiddleFault(int p)
                {
                    bool againstHeld = false;
                    foreach (var o in others)
                        if (o.Judge && !o.AttacksHere && (Math.Abs(p - o.Pitch) % 12) is 1 or 2 or 6 or 10 or 11) { againstHeld = true; break; }
                    if (!againstHeld) return false;
                    return !(ownPrev is int from && Math.Abs(p - from) is 1 or 2 && ContiguousWithPrev(slot, col)
                             && OnwardStepLands(st, local, col, p, Math.Sign(p - from)));
                }
                ranked.RemoveAll(r => MiddleFault(r.Item1));
            }
            // The exit of that crotchet: where the voice's note before is a crotchet on the
            // bar's middle judged weak, reached by step and dissonant with a note held
            // there, this note continues by step in the same direction (it passes; it is
            // not a neighbour note).
            if (ProbeMiddleCrotchetWeakShare > 0 && ownPrev is int midNote && ownPrevPrev is int midFrom
                && Math.Abs(midNote - midFrom) is 1 or 2 && !pinActive && !imitationPin && ContiguousWithPrev(slot, col)
                && PrevStartOf(slot, col) is int midCol && midCol >= 0 && CrotchetPlaceOf(midCol) == 2
                && !_slotIsStrong[slot][midCol]
                && SlotLength(slot, midCol) <= (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4)
            {
                bool dissonantThere = false;
                var there = RentOthers();
                try
                {
                    SoundingOthers(st, local, midCol, there);
                    foreach (var o in there)
                        if (o.Judge && !o.AttacksHere && (Math.Abs(midNote - o.Pitch) % 12) is 1 or 2 or 6 or 10 or 11) { dissonantThere = true; break; }
                }
                finally { ReturnOthers(there); }
                if (dissonantThere)
                    ranked.RemoveAll(r => !(Math.Abs(r.Item1 - midNote) is 1 or 2 && Math.Sign(r.Item1 - midNote) == Math.Sign(midNote - midFrom)));
            }
            // Probe (2026-11-16, his "yes, work on that next"; test program only): on the
            // bar's start, a note of a minim or longer whose pitch makes another voice's
            // held note a licensed suspension — where such a pitch survives, at this share
            // of such places only such pitches are offered. (A note longer than a minim
            // struck on the bar's start is dissonant with a held note 34.3% of the time in
            // Palestrina; ours 12.5%, the suspension being only one choice among many.)
            if (ProbeSuspenderOnlyShare > 0 && _suspenderScratch.Count > 0 && !pinActive && !imitationPin
                && CrotchetPlaceOf(col) == 0
                && SlotLength(slot, col) >= (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2
                && ((uint)(slot * 472882049 + col * 533000401 + 53) % 1000)
                    < (ProbeSuspenderOnlyMinimShare is double minimShare
                       && SlotLength(slot, col) == (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2
                        ? minimShare : ProbeSuspenderOnlyShare) * 1000)
            {
                bool anySuspender = false;
                foreach (var r in ranked) if (_suspenderScratch.Contains(r.Item1)) { anySuspender = true; break; }
                if (anySuspender) ranked.RemoveAll(r => !_suspenderScratch.Contains(r.Item1));
            }
            // Probe (2026-11-16; test program only): the note after a note held over a bar
            // line — where a step DOWN from the held note survives, at this share of such
            // places only it is offered (Palestrina: 82% / 76% / 65% step down, top / inner /
            // bottom; C103 priced it). A voice written later can then strike against the
            // held note and have it resolve as a suspension.
            if (ProbeHeldStepDownOnlyShare > 0 && ownPrev is int heldNote && !pinActive && !imitationPin
                && ContiguousWithPrev(slot, col) && CrotchetPlaceOf(col) is 1 or 2 or 3
                && PrevStartOf(slot, col) is int heldCol && heldCol >= 0
                && _columns[heldCol].GivenIndex < _columns[col].GivenIndex
                && ((uint)(slot * 613651349 + col * 715225739 + 59) % 1000)
                    < (bottomSlot && ProbeHeldStepDownOnlyShareLowest is double lowestShare
                        ? lowestShare : ProbeHeldStepDownOnlyShare) * 1000)
            {
                bool downSurvives = false;
                foreach (var r in ranked) if (heldNote - r.Item1 is 1 or 2) { downSurvives = true; break; }
                if (downSurvives) ranked.RemoveAll(r => !(heldNote - r.Item1 is 1 or 2));
            }
            if (ProbeOffCrotchetStep is { } decisionProbe && ownPrev is int decisionFrom && !pinActive && !imitationPin
                && IsOffCrotchetStep(slot, col))
            {
                bool PassingHere(int p)
                {
                    if (Math.Abs(p - decisionFrom) is not (1 or 2)) return false;
                    foreach (var o in others)
                        if (o.Judge && !o.AttacksHere && (Math.Abs(p - o.Pitch) % 12) is 1 or 2 or 6 or 10 or 11) return true;
                    return false;
                }
                bool anyPassing = false; int bestPitch = int.MinValue; double bestRank = double.MaxValue;
                foreach (var r in ranked)
                {
                    if (PassingHere(r.Item1)) anyPassing = true;
                    if (r.Item2 < bestRank) { bestRank = r.Item2; bestPitch = r.Item1; }
                }
                decisionProbe(ranked.Count == 0 ? "decision: nothing survives"
                    : !anyPassing ? "decision: no passing crotchet survives"
                    : PassingHere(bestPitch) ? "decision: a passing crotchet survives and stands first"
                    : "decision: a passing crotchet survives but another pitch stands first");
            }
            if (ProbeOffCrotchetStep is { } offProbe && ownPrev is int offFrom && !pinActive && !imitationPin
                && IsOffCrotchetStep(slot, col))
                foreach (int by in stackalloc int[] { -2, -1, 1, 2 })
                {
                    int p = offFrom + by;
                    if (!_req.Mode.IsInMode(p)) continue;
                    bool againstHeld = false;
                    foreach (var o in others)
                        if (o.Judge && !o.AttacksHere && (Math.Abs(p - o.Pitch) % 12) is 1 or 2 or 6 or 10 or 11)
                        { againstHeld = true; break; }
                    string fate = "not offered";
                    foreach (var r in ranked) if (r.Item1 == p) { fate = "survives"; break; }
                    if (fate != "survives" && detail is not null)
                        foreach (var r in detail) if (r.Pitch == p) { fate = "refused by " + r.Reason; break; }
                    offProbe((againstHeld ? "dissonant with a held note" : "consonant with what is held") + ": " + fate);
                }
            // Probe (2026-11-16, his "yes, trace which rules remove the steps there"; test
            // program only): at a freely chosen note on the bar's start or middle that
            // follows the voice's note before at once, what became of each pitch of the
            // mode a step away, and, where no step survives, the rules that removed them.
            if (ProbeOffCrotchetStep is { } strongProbe && ownPrev is int strongFrom && !pinActive && !imitationPin
                && _columns[col].Start % ((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2) == 0
                && ContiguousWithPrev(slot, col))
            {
                int leftCol = PrevStartOf(slot, col);
                string left = leftCol >= 0 && SlotLength(slot, leftCol) <= (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4
                    ? "from a crotchet" : "from a longer note";
                bool anyStep = false;
                var reasons = new SortedSet<string>();
                foreach (int by in stackalloc int[] { -2, -1, 1, 2 })
                {
                    int p = strongFrom + by;
                    if (!_req.Mode.IsInMode(p)) continue;
                    string fate = "not offered";
                    foreach (var r in ranked) if (r.Item1 == p) { fate = "survives"; break; }
                    if (fate != "survives" && detail is not null)
                        foreach (var r in detail) if (r.Pitch == p) { fate = "refused by " + r.Reason; break; }
                    if (fate == "survives") anyStep = true; else reasons.Add(fate);
                    strongProbe($"strong step {left}, each step of the mode: {fate}");
                }
                strongProbe(anyStep ? $"strong place {left}: a step survives"
                    : $"strong place {left}: no step survives ({string.Join(" + ", reasons)})");
            }
            // Probe (2026-11-16, the suspension trace; test program only): on the bar's start,
            // a note longer than a minim struck while another voice holds a note from before
            // — what became of each pitch of the mode in the voice's window that is dissonant
            // with a held note.
            if (ProbeOffCrotchetStep is { } longProbe && !pinActive && !imitationPin && CrotchetPlaceOf(col) == 0
                && SlotLength(slot, col) > (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2)
            {
                bool anyHeld = false;
                foreach (var o in others) if (o.Judge && !o.AttacksHere) { anyHeld = true; break; }
                if (anyHeld)
                {
                    var longWindow = _req.FreeSlots[slot].Window;
                    bool anyDissonantSurvives = false, anyConsonantSurvives = false;
                    for (int p = longWindow.Lowest; p <= longWindow.Highest; p++)
                    {
                        if (!_req.Mode.IsInMode(p)) continue;
                        bool againstHeld = false;
                        string holder = "";
                        foreach (var o in others)
                            if (o.Judge && !o.AttacksHere && (Math.Abs(p - o.Pitch) % 12) is 1 or 2 or 6 or 10 or 11)
                            {
                                againstHeld = true;
                                // 2026-11-17: who holds, and what the holder does next where that is known.
                                holder = (o.IsFree ? "a composed voice holds" : "the chant holds")
                                    + (o.Next is int nextOfHolder
                                        ? (o.Pitch - nextOfHolder is 1 or 2 ? ", next a step down" : o.Pitch == nextOfHolder ? ", next the same note" : ", next elsewhere")
                                        : ", next not yet written");
                                break;
                            }
                        bool survives = false;
                        foreach (var r in ranked) if (r.Item1 == p) { survives = true; break; }
                        if (!againstHeld) { if (survives) anyConsonantSurvives = true; continue; }
                        string fate = survives ? "survives" : "not offered";
                        if (!survives && detail is not null)
                            foreach (var r in detail) if (r.Pitch == p) { fate = "refused by " + r.Reason; break; }
                        if (survives) anyDissonantSurvives = true;
                        longProbe("long strike under a held note, each dissonant pitch: " + fate);
                        longProbe($"long strike, dissonant pitch where {holder}: " + fate);
                    }
                    longProbe("long strike under a held note, the place: " + (anyDissonantSurvives ? "a dissonant pitch survives" : "no dissonant pitch survives")
                        + (anyConsonantSurvives ? ", a consonant one survives" : ", no consonant one survives"));
                }
            }
            // Probe (2026-11-19, the seed 4 measure 78 trace; test program only): every
            // decision whose note starts inside the traced stretch, as one line: the
            // voice, the place, the note's length, the voice's note before, what sounds
            // in the other voices, each surviving pitch with its rank (best first) and
            // each refused pitch with its gate.
            if (ProbeDecisionTrace is { } traceSink && colInfo.Start >= ProbeDecisionTraceFrom && colInfo.Start < ProbeDecisionTraceTo)
            {
                long traceCrotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
                static string TraceName(int p) => new[] { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" }[((p % 12) + 12) % 12] + (p / 12 - 1);
                var traceLine = new System.Text.StringBuilder();
                traceLine.Append($"voice {slot} ({(_req.FreeSlots[slot].Above ? "above" : "below")}) bar {colInfo.Start / (4 * traceCrotchet) + 1} crotchet {colInfo.Start % (4 * traceCrotchet) / traceCrotchet + 1}, length {SlotLength(slot, col) / (double)traceCrotchet:0.##}, after {(ownPrev is int tracePrev ? TraceName(tracePrev) : "nothing")}{(pinActive ? ", PLANNED cadence note" : imitationPin ? ", PLANNED entry note" : "")} | sounding:");
                foreach (var o in others) traceLine.Append($" {TraceName(o.Pitch)}{(o.AttacksHere ? "*" : "")}{(o.IsFree ? "" : "(given)")}");
                traceLine.Append(" | survive:");
                foreach (var r in ranked.OrderBy(r => r.Item2)) traceLine.Append($" {TraceName(r.Item1)}={r.Item2:0}");
                traceLine.Append(" | refused:");
                if (detail is not null) foreach (var r in detail) traceLine.Append($" {TraceName(r.Pitch)}:{r.Reason}");
                traceSink(traceLine.ToString());
            }
            if (ProbeMoveChoice is { } moveProbe && ownPrev is int movedFrom)
                moveProbe(new PeakDepartureProbeEvent(slot, col, movedFrom,
                    ranked.Select(r => (r.Item1, r.Item2)).ToList(),
                    detail is null ? Array.Empty<RefusedPitch>() : detail.ToList(),
                    CadencePin: pinActive, ImitationPin: imitationPin));

            // The obligation backjump fires whenever an obligation stands at
            // this decision and NOTHING survived — not only when the
            // obligation alone emptied the window (2026-08-04, the four-voice
            // build): an obligation narrows the list to two resolution
            // pitches, the other gates kill both, and the old narrow test
            // read that as an ordinary failure — popping chronologically
            // through the co-voice's alternatives for hundreds of arrivals
            // instead of unwinding the obligation's creator.
            obligationBlocked = ranked.Count == 0
                && BindingObligation(st, slot, col) is not null;
            if (obligationBlocked) Count("obligation-unmeetable");
            if (ranked.Count == 0 && anyInWindowAfterObligation && judged.Count > 0)
            { /* every candidate fell to the categorical gate — already counted */ }

            // C19/C20 fallback: a pinned decision whose tone keeps being
            // refused abandons THIS VOICE'S plan for the phrase — per voice
            // since 2026-08-04, so the other roles' coordination stands (the
            // whole-phrase drop left a planned C# over a freely-wandering
            // bass). Backtracking normally resolves prev-dependent refusals
            // first, so this valve fires only when the pin is genuinely
            // unrealizable there. The re-entry enumerates freely (the C14/C18
            // cadence rules resume judging for this voice).
            // Ruling C179: a decision left with no note, some candidate of which a close planned
            // at a line ending refused (its planned tone clashing, its step paralleled, or
            // the voice's own planned tone not reachable from here). After a few such
            // arrivals that close is given up, for every voice, and the decision is
            // enumerated again without it: a planned close is never the reason a piece is
            // not finished.
            if (!pinActive && ranked.Count == 0 && lineCloseGateZone >= _phraseCount)
            {
                var gateKey = (slot, col);
                int gateFails = _lineCloseGateFailures.TryGetValue(gateKey, out int gf) ? gf + 1 : 1;
                _lineCloseGateFailures[gateKey] = gateFails;
                if (gateFails >= LineCloseGateFailureLimit)
                {
                    _lineCloseGateFailures.Remove(gateKey);
                    for (int v = 0; v < _req.FreeSlots.Count; v++) _planAbandoned[v][lineCloseGateZone] = true;
                    Count("line-ending-close-given-up-for-another-voice");
                    ProbeLineClosePinRefusals?.Invoke($"GIVEN UP for the {(_registerRank[slot] == 0 ? "top" : _registerRank[slot] == MaxRegisterRank() ? "lowest" : "inner")} voice, which found no note; the last one refused: {lineCloseGate}");
                    return Enumerate(st, local, col, out obligationBlocked, out offered, own, refusalDetail);
                }
            }
            // Ruling C188 seventh amendment: the tone a cadence plan requires of this voice
            // was refused here (the note of this length has no other). Told to the caller,
            // which counts the decisions left with no note at all and gives the voice's
            // part up at the limit (EnumerateDecision).
            if (requiredAheadRefused && ranked.Count == 0)
            {
                // The note before the stretch found no note that leads to the tone.
                _requiredRefusedZone = requiredAheadZone;
                if (ProbeFormulaPinRefusals is not null)
                    _requiredRefusedWhy = "before a required note, " + (_registerRank[slot] == 0 ? "top" : _registerRank[slot] == MaxRegisterRank() ? "lowest" : "inner")
                        + " voice: no note leads to it";
            }
            if (requiredHere && !requiredClash && ranked.Count == 0)
            {
                // Counted against the voice's part only where this note would be the one
                // that first sounds the tone (it begins at or before the stretch's start,
                // and the voice is not on the tone already): a note struck later inside the
                // stretch, or struck again on the tone, has only that tone, and a dead end
                // there is the earlier note's length to change, not the tone's.
                int toldTone = requiredCount == 1 && !requiredA.AnyOctave ? requiredTone : int.MinValue;
                // (For the taps: only what refused the pitches that are the required tone.)
                var toneDetail = detail?.Where(d => RequiredAllows(d.Pitch)).ToList();
                if (requiredFromItsStart && !(ownPrev is int onItAlready && RequiredAllows(onItAlready) && ContiguousWithPrev(slot, col)))
                {
                    _requiredRefusedZone = requiredZone;
                    if (ProbeFormulaPinRefusals is not null)
                        _requiredRefusedWhy = (requiredA.HeldThrough >= 0 ? "a required HELD note " : "a required note ") + DescribeRefusedTone(slot, col, toldTone, candEnd - candStart, toneDetail, ownPrev, others, brief: true);
                }
                ProbeFormulaPinDetail?.Invoke((requiredA.HeldThrough >= 0 ? "HELD " : "") + (requiredFromItsStart ? "" : "(inside the stretch) ")
                    + DescribeRefusedTone(slot, col, toldTone, candEnd - candStart, toneDetail, ownPrev, others, brief: false));
            }
            // Ruling C188: the same where the note before a tone of a cadence formula finds
            // no note that leads to it: after a few such arrivals that voice's part of the
            // formula is given up, the other voices' parts of the cadence standing.
            if (!pinActive && ranked.Count == 0 && lineCloseGateZone >= 0 && lineCloseGateZone < _phraseCount)
            {
                var gateKey = (slot, col);
                int gateFails = _lineCloseGateFailures.TryGetValue(gateKey, out int gf) ? gf + 1 : 1;
                _lineCloseGateFailures[gateKey] = gateFails;
                if (gateFails >= FormulaToneUnreachableLimit)
                {
                    _lineCloseGateFailures.Remove(gateKey);
                    _planAbandoned[slot][lineCloseGateZone] = true;
                    Count("formula-tone-unreachable-part-given-up");
                    ProbeFormulaPinRefusals?.Invoke("before its note, "
                        + (_registerRank[slot] == 0 ? "top" : _registerRank[slot] == MaxRegisterRank() ? "lowest" : "inner")
                        + " voice: no note leads to it");
                    return Enumerate(st, local, col, out obligationBlocked, out offered, own, refusalDetail);
                }
            }
            if (pinActive && ranked.Count == 0)
            {
                var key = (slot, col);
                int fails = _pinFailures.TryGetValue(key, out int f) ? f + 1 : 1;
                _pinFailures[key] = fails;
                // C146 first amendment (2026-11-19 night): the approach of the voice
                // taking the piece's last major third does not take the voice's whole
                // plan down with it — it moves to the next tone his voices use after
                // the lowest voice's way, most common first, and when those are spent
                // leaves this place to the search, the closing third still planned.
                // Ruling C179: a tone of a close planned at a line ending is given up in that
                // close's own zone, the phrase's cadence plan and the voice's other closes
                // standing.
                int planZone = PlanZoneAt(slot, col);
                // Ruling C204 first amendment: the second tone of a chromatic turn is given up
                // after two refusals, for the voice's first tone sung again; the turn is an
                // addition to the full stop and must never keep a piece from being finished.
                bool turnTone = _chromaticTurnTones is { } turnPins && turnPins.Contains((slot, colInfo.GivenIndex, pinnedTone));
                int failureLimit = turnTone ? ChromaticTurnToneFailureLimit : PinFailureLimitOf(slot, planZone);
                if (fails >= failureLimit && MovingApproachAt(slot, colInfo.GivenIndex) is { } moving
                    && moving.GivenUp < moving.Tones.Length
                    && pinnedTone == moving.Tones[moving.GivenUp])
                {
                    moving.GivenUp++;
                    _pinFailures.Remove(key);
                    bool leftFree = moving.GivenUp >= moving.Tones.Length;
                    // C181: the approach to a cadence's sharpened note, counted apart.
                    if (turnTone)
                    {
                        Count("chromatic-turn-tone-given-up");
                        ProbeChromaticTurnToneGivenUp?.Invoke(
                            detail is null ? "?" : string.Join(", ", detail.Where(d => d.Pitch == pinnedTone).Select(d => d.Reason).Distinct().OrderBy(r => r)));
                        return Enumerate(st, local, col, out obligationBlocked, out offered, own, refusalDetail);
                    }
                    Count(moving.Sharpened
                        ? (leftFree ? "sharpened-note-approach-left-free" : "sharpened-note-approach-next-tone")
                        : (leftFree ? "last-close-approach-left-free" : "last-close-approach-next-tone"));
                    if (!moving.Sharpened)
                        ProbeLastPhrasePinRefusals?.Invoke(
                            $"rank {_registerRank[slot]} of {MaxRegisterRank()} approach to the third {pinnedTone} refused ("
                            + (detail is null ? "?" : string.Join(", ", detail.Where(d => d.Pitch == pinnedTone).Select(d => d.Reason).Distinct()))
                            + (leftFree ? "): the place left free" : $"): next {moving.Tones[moving.GivenUp]}"));
                    ProbeSharpenedApproachMoved?.Invoke(moving.Sharpened, leftFree,
                        detail is null ? "?" : string.Join(", ", detail.Where(d => d.Pitch == pinnedTone).Select(d => d.Reason).Distinct().OrderBy(r => r)));
                    return Enumerate(st, local, col, out obligationBlocked, out offered, own, refusalDetail);
                }
                if (fails >= failureLimit && planZone >= _phraseCount)
                {
                    _planAbandoned[slot][planZone] = true;
                    ProbeLineClosePinRefusals?.Invoke(
                        $"{(_registerRank[slot] == 0 ? "top" : _registerRank[slot] == MaxRegisterRank() ? "lowest" : "inner")} voice, "
                        + $"{(colInfo.GivenIndex >= 0 && _lineCloseZoneAt?[slot] is { } zs && colInfo.GivenIndex + 1 < zs.Length && zs[colInfo.GivenIndex + 1] == planZone ? "before the arrival" : "at the arrival")}: "
                        + (detail is null ? "?" : string.Join(", ", detail.Where(d => d.Pitch == pinnedTone).Select(d => d.Reason).Distinct().OrderBy(r => r))));
                    Count("line-ending-close-abandoned");
                    return Enumerate(st, local, col, out obligationBlocked, out offered, own, refusalDetail);
                }
                if (fails >= failureLimit)
                {
                    _planAbandoned[slot][colInfo.Phrase] = true;
                    // Test tap (C188): what refused a fixed note of a cadence that has a
                    // formula (the rising voice's or the lowest voice's), and where.
                    if (ProbeFormulaPinRefusals is { } formulaTap
                        && _req.CadencePlans?.FirstOrDefault(e => e.Phrase == colInfo.Phrase && !e.LineEnding
                            && e.Voices.Any(v => v.RequiredTones is { Count: > 0 })) is { } formulaEntry)
                    {
                        var role = formulaEntry.Voices.FirstOrDefault(v => v.Slot == slot && v.Pins.Count > 0)?.Role;
                        formulaTap((role == Cadences.CadenceRole.Cantizans ? "a fixed note of the rising voice " : "a fixed note of the lowest voice ")
                            + DescribeRefusedTone(slot, col, pinnedTone, SlotLength(slot, col), detail, ownPrev, others, brief: false));
                    }
                    // Test tap (C146): what refused a planned tone of the piece's last close.
                    if (ProbeLastPhrasePinRefusals is { } lastTap && colInfo.Phrase == _phraseCount - 1)
                        lastTap($"rank {_registerRank[slot]} of {MaxRegisterRank()} {(colInfo.IsPhraseLast ? "last" : colInfo.IsPhrasePenultimate ? "penult" : "earlier")} pin {pinnedTone}: "
                            + (detail is null ? "?" : string.Join(", ", detail.Where(d => d.Pitch == pinnedTone).Select(d => d.Reason).Distinct())));
                    // Test tap (C156 twelfth amendment): what refused a planned tone of a
                    // close two written voices make.
                    if (ProbeBetweenWrittenPinRefusals is { } betweenTap
                        && _req.CadencePlans?.FirstOrDefault(e => e.Phrase == colInfo.Phrase) is { BetweenWrittenVoices: true } betweenEntry)
                    {
                        var part = betweenEntry.Voices.FirstOrDefault(v => v.Slot == slot);
                        string partName = part is null ? "no part"
                            : part.Role == Cadences.CadenceRole.Cantizans ? "the voice with the leading note"
                            : part.Role == Cadences.CadenceRole.StepClose ? "the stepping voice" : "the lowest voice from the fifth";
                        string voicesPlanned = betweenEntry.Voices.Any(v => v.Role == Cadences.CadenceRole.Basizans && v.Pins.Count > 0)
                            ? "three voices planned" : betweenEntry.Voices.Any(v => v.RestGiven is { Count: > 0 }) ? "the voice below silent" : "two voices planned";
                        string where = colInfo.IsPhraseLast ? "at the arrival" : colInfo.IsPhrasePenultimate ? "at the chant's held note" : "at the preparation";
                        string against = "";
                        var pairRefusal = detail?.FirstOrDefault(d => d.Pitch == pinnedTone && d.Reason == "pair-categorical") ?? default;
                        if (pairRefusal.Reason == "pair-categorical")
                        {
                            int? partner = pairRefusal.PartnerFixedVoice >= 0 ? _fixedPitch[pairRefusal.PartnerFixedVoice][col]
                                : pairRefusal.PartnerFreeSlot >= 0 ? SoundingPitchAt(st, pairRefusal.PartnerFreeSlot, col) : null;
                            against = $" [against {(pairRefusal.PartnerFixedVoice >= 0 ? "the chant" : "a written voice")}"
                                + (partner is int p ? $", {((pinnedTone - p) % 12 + 12) % 12} semitones above it" : "") + "]";
                        }
                        betweenTap($"{partName} ({(_req.FreeSlots[slot].Above ? "above" : "below")} the chant, {voicesPlanned}) {where}: "
                            + (detail is null ? "?" : string.Join(", ", detail.Where(d => d.Pitch == pinnedTone).Select(d => d.Reason).Distinct().OrderBy(r => r)))
                            + against);
                    }
                    Count("cadence-plan-abandoned");
                    return Enumerate(st, local, col, out obligationBlocked, out offered, own, refusalDetail);
                }
            }

            // Ruling C105 fallback: a figure whose requirement keeps emptying
            // the list is abandoned — that figure alone; the held voice keeps
            // its prescribed rhythm, now with its pitches free, and the
            // striker its free choice of figure.
            // Test tap (C105 trace, 2026-11-17): arrivals at each figure requirement,
            // those left with no pitch, and those where the figure's own test alone
            // emptied the list (some pitch passed every other rule).
            if (figure >= 0 && ProbeFigureBreakdown?.GetOrAdd(
                    $"requirement {figureKind}, voice rank {_registerRank[slot]}: arrivals / left with no pitch", _ => new int[3]) is { } arrivals)
            {
                System.Threading.Interlocked.Increment(ref arrivals[0]);
                if (ranked.Count == 0) System.Threading.Interlocked.Increment(ref arrivals[1]);
            }
            if (figure >= 0 && ranked.Count == 0)
            {
                int fails = _figureFailures.TryGetValue(figure, out int ff) ? ff + 1 : 1;
                _figureFailures[figure] = fails;
                if (fails >= FigureFailureLimit)
                {
                    _figureAbandoned[figure] = true;
                    Count("suspension-figure-abandoned");
                    Count($"suspension-figure-abandoned-{figureKind}");
                    if (ProbeFigureBreakdown?.GetOrAdd(
                            $"abandonment events at the {figureKind} requirement, held rank {_registerRank[_figures[figure].Plan.HeldSlot]}",
                            _ => new int[3]) is { } ab)
                        System.Threading.Interlocked.Increment(ref ab[0]);
                    return Enumerate(st, local, col, out obligationBlocked, out offered, own, refusalDetail);
                }
            }

            if (statementHere is not null)
            {
                PutOn(statementHere, statementStoodAt);
                imitationTone = statementHere.Now[0];
                if (!MayStandAtAnyInterval(statementHere) && ranked.RemoveAll(r => !AnswersAtAPerfectInterval(statementHere, r.Pitch)) > 0)
                    Count("statement-at-another-interval");
                if (ranked.Count > 1)
                {
                    var inTurn = PitchesInTurn(statementHere, NotesBeside(st, statementHere));
                    for (int i = 0; i < ranked.Count; i++)
                    {
                        double cost = inTurn.First(t => statementHere.Pitches[t.At][0] == ranked[i].Pitch).Cost;
                        ranked[i] = (ranked[i].Pitch, cost);
                    }
                }
            }

            // C20 fallback (engine 8): a refused soggetto tone abandons THIS
            // VOICE'S entry for this phrase only — the other entries and the
            // phrase's cadence plan stand. The removed opening slots stay
            // removed: the voice still enters late, now freely.
            if (imitationPin && ranked.Count == 0)
            {
                var key = (slot, col);
                int fails = _entryPinFailures.TryGetValue(key, out int f) ? f + 1 : 1;
                _entryPinFailures[key] = fails;
                bool refusedOften = fails >= (ProbeEntryPinFailureLimit > 0 ? ProbeEntryPinFailureLimit : PinFailureLimit)
                    * (statementHere is null ? PitchesOfTheStatementAt(slot, col) : 1);
                // Ruling C203 first amendment: the voices go back before a statement is given up.
                if (refusedOften && _goesBack) _stuckAtAStatement = true;
                else if (refusedOften)
                {
                    int entryKey = EntryKeyAt(slot, col);
                    _entryAbandoned[slot][entryKey] = true;
                    Count("imitation-entry-abandoned");
                    // Engine-abandonment diagnosis (2026-08-28): this valve
                    // fires only when the pinned tone itself is refused — name
                    // the refusing gate so a genuinely infeasible pin can be
                    // told from a relief sweep's collateral.
                    string lastRefusal = "no gate recorded";
                    for (int r = (detail?.Count ?? 0) - 1; r >= 0; r--)
                        if (detail![r].Pitch == imitationTone)
                        { lastRefusal = detail[r].Reason; break; }
                    _entryAbandonWhy[slot][entryKey] = $"own-pin[{lastRefusal}]";
                    if (ProbeEntryLost is not null)
                    {
                        long probeCrotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
                        ProbeEntryLost($"AT {(ownPrev is int ownWas ? ownWas - imitationTone : 99)} {(PrevStartOf(slot, col) is not (>= 0 and int ownAt) ? 'x' : _imitationPinnedPitch[slot][ownAt] is not null ? 'i' : _pinnedPitch[slot][ownAt] is not null ? 'c' : 'f')} {(colInfo.IsPhraseLast ? "last" : colInfo.IsPhrasePenultimate ? "penult" : "in")} {(col > 0 && _columns[col - 1].IsPhraseLast ? "afterlast" : "-")} {(ContiguousWithPrev(slot, col) ? "on" : "rest")}|{_registerRank[slot]}|{colInfo.Start / probeCrotchet}|{imitationTone}|{lastRefusal}|" + string.Join(' ', others.Select(o =>
                        {
                            int at = o.IsFree ? SoundingStartOf(o.FreeSlotOrFixed, col) : -1;
                            return $"{o.RegisterRank}:{o.Pitch}:{(at < 0 ? -1 : (colInfo.Start - _columns[at].Start) / probeCrotchet)}:{(at < 0 ? 'x' : _pinnedPitch[o.FreeSlotOrFixed][at] is not null ? 'c' : _imitationPinnedPitch[o.FreeSlotOrFixed][at] is not null ? 'i' : 'f')}{(o.IsFree && _committed[o.FreeSlotOrFixed] is not null ? 'C' : 'n')}";
                        })) + (lastRefusal == "pair-categorical" ? "|" + PairRulesRefusing(st, local, col, imitationTone, others) : ""));
                    }
                    int entryTones = 0;
                    for (int u = 0; u < _columns.Length; u++)
                        if (_columns[u].Phrase == colInfo.Phrase
                            && _imitationPinnedPitch[slot][u] is not null)
                            entryTones++;
                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                        $"Imitation entry abandoned at its own pin: {_req.FreeSlots[slot].Name},"
                        + $" phrase {colInfo.Phrase + 1} ({entryTones} grid tone{(entryTones == 1 ? "" : "s")})"
                        + $" — pinned tone {imitationTone} refused"
                        + $" {PinFailureLimit}× (last: {lastRefusal}).");
                    return Enumerate(st, local, col, out obligationBlocked, out offered, own, refusalDetail);
                }
            }

            // By rank, then pitch: the order the stable LINQ sort gave, without
            // its per-call key array, index map and comparison delegate; the
            // copy is the one list the memo or the decision keeps (2026-11-06).
            System.Diagnostics.Debug.Assert(RisesByPitch(ranked), "the ranked list is filled in rising pitch order");
            ranked.Sort(RankThenPitch);
            var full = ranked;
            if (memoUsable)
            {
                full = new List<(int Pitch, double Rank)>(ranked);
                st.EnumMemo!.Add(memoKey, (full, obligationBlocked, refusalDetail?.ToList()));
            }
            var priced = ApplyRepetitionPricing(st, local, col,
                ApplyFigureStatementPricing(st, local, col, full, own), own);
            offered = AdaptiveOffer(st, local, col, priced.Count);
            return priced;
        }

        /// <summary>Ruling C32 Phase B: discount candidates that continue or
        /// complete a statement of a vocabulary figure — florid voices, BODY
        /// columns only. Reads the voice's own contiguous trailing tones
        /// (pitch + duration, deeper than the memo key's two), so it runs
        /// after the memo on every arrival. Never mutates the given list
        /// (memoized instances must keep their base ranks); returns it
        /// unchanged when no candidate earns a discount, so every no-op path
        /// costs one scan and no allocation.</summary>
        /// <summary>The voice's own contiguous trailing tones (pitch +
        /// duration), chronological, ending just before <paramref name="col"/>.
        /// A rest breaks the line (C26): the walk stops at the first
        /// non-abutment. Longest figure is 6 tones, so at most 5 back.</summary>
        private List<(int Pitch, long Duration)> ContiguousTrail(PhaseState st, int local, int col,
            List<(int Pitch, long Duration)> trail)
        {
            int slot = st.Voices[local];
            trail.Clear();
            int cur = col;
            while (trail.Count < 5)
            {
                int prev = PrevStartOf(slot, cur);
                if (prev < 0) break;
                if (_columns[prev].Start + SlotLength(slot, prev) != _columns[cur].Start) break;
                int? p = st.Assignment[local][prev];
                if (p is null) break;
                trail.Add((p.Value, SlotLength(slot, prev)));
                cur = prev;
            }
            trail.Reverse();
            return trail;
        }

        private List<(int Pitch, double Rank)> ApplyFigureStatementPricing(
            PhaseState st, int local, int col, List<(int Pitch, double Rank)> baseRanked,
            List<(int Pitch, double Rank)> own)
        {
            if (_figureScale is null || baseRanked.Count <= 1) return baseRanked;
            if (ProbeDisableFigureStatementPricing) return baseRanked;
            if (!_bodyZoneColumn[col]) return baseRanked;
            int slot = st.Voices[local];
            if (_req.FreeSlots[slot].Species != SpeciesLevel.Florid) return baseRanked;
            var figures = _figuresByPhrase[_columns[col].Phrase];
            if (figures.Length == 0) return baseRanked;

            var trail = ContiguousTrail(st, local, col, _figureTrail);
            if (trail.Count == 0) return baseRanked;
            long candidateDuration = SlotLength(slot, col);

            List<(int Pitch, double Rank)>? adjusted = null;
            var seq = _figureSeq;
            for (int i = 0; i < baseRanked.Count; i++)
            {
                seq.Clear();
                seq.AddRange(trail);
                seq.Add((baseRanked[i].Pitch, candidateDuration));

                double discount = 0;
                foreach (var fig in figures)
                {
                    int j = Figures.FigureStatementMatcher.MatchedPrefixEndingAtLast(
                        seq, fig, _figureScale);
                    if (j < 2) continue;
                    double d = FigureProgressDiscount * (j - 1)
                        + (j == fig.ToneCount ? FigureCompletionDiscount : 0.0);
                    if (d > discount) discount = d;
                }
                if (discount <= 0) continue;

                if (adjusted is null)
                {
                    // The decision's own list takes the discounted ranks
                    // (2026-11-06): in place when the base list is already it,
                    // else as a copy of the base, which stays as it was.
                    adjusted = own;
                    if (!ReferenceEquals(own, baseRanked)) { own.Clear(); own.AddRange(baseRanked); }
                }
                adjusted[i] = (baseRanked[i].Pitch, baseRanked[i].Rank - discount);
            }
            if (adjusted is null) return baseRanked;
            adjusted.Sort((a, b) => a.Rank.CompareTo(b.Rank));
            return adjusted;
        }

        /// <summary>The 12-bit pitch-class mask of every voice SOUNDING at
        /// <paramref name="col"/> — sounding fixed voices, committed voices,
        /// and the phase's own assignments alike (the caller's own voice
        /// included wherever it holds an assignment). 0 = nothing sounds.
        /// The RAW sounding set, deliberately: the engine has no
        /// dissonance-reduced skeleton (C57 limitation (a)) — an ornament
        /// tone counts toward the class, so a run the corpus method would
        /// join can be split here, never the reverse.</summary>
        private int SonorityPcsAt(PhaseState st, int col)
        {
            int pcs = 0;
            for (int f = 0; f < _req.FixedVoices.Count; f++)
            {
                if (!_req.FixedVoices[f].Sounding) continue;
                if (_fixedPitch[f][col] is int p) pcs |= 1 << ((p % 12 + 12) % 12);
            }
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                int at = SoundingStartOf(v, col);
                if (at < 0) continue;
                if (_columns[at].Start + SlotLength(v, at) <= _columns[col].Start) continue;
                int li = st.Voices.IndexOf(v);
                int? p = li >= 0 ? st.Assignment[li][at] : _committed[v]?[at];
                if (p is int pitch) pcs |= 1 << ((pitch % 12 + 12) % 12);
            }
            return pcs;
        }

        /// <summary>Ruling C57 (as amended 2026-08-19): the sonority-
        /// repetition layer — the 2026-08-18 audit's F-major/G-minor
        /// oscillation cure, thresholds from the corpus (constants above).
        /// Three terms:
        ///  1. period-2 — the candidate's full sounding class would extend
        ///     an A–B alternation beyond <see cref="FreeOscillationEntries"/>
        ///     entries: priced per excess entry, and REFUSED outright at
        ///     <see cref="ForbiddenOscillationEntries"/> entries (the first
        ///     amendment's blind-statistics rule — four repetitions is the
        ///     corpus cliff);
        ///  2. period-1 — the candidate re-strikes the standing class beyond
        ///     <see cref="FreeSameClassStatements"/> consecutive columns;
        ///  3. own-figure — the candidate completes an immediate exact
        ///     restatement (pitch AND duration) of the voice's preceding
        ///     3–5-tone group, priced harder again at a third statement.
        /// Reads deeper history than the memo key carries, so it runs
        /// OUTSIDE the memo at both Enumerate exits, exactly like the C32
        /// statement pricing. Never mutates the given list; every no-price
        /// path returns it unchanged. The period-2 refusal is the one term
        /// that can REMOVE candidates — an emptied list surfaces as the
        /// column's dead end and backtracking answers it, per his gate
        /// ruling of 2026-08-19.</summary>
        private List<(int Pitch, double Rank)> ApplyRepetitionPricing(
            PhaseState st, int local, int col, List<(int Pitch, double Rank)> baseRanked,
            List<(int Pitch, double Rank)> own)
        {
            // Count 1 is NOT skipped (it was, pre-amendment, as pointless to
            // reorder): the period-2 refusal must reach a lone candidate too.
            if (baseRanked.Count == 0 || col == 0) return baseRanked;

            // Recent class history: consecutive same-class columns collapsed
            // into entries, most recent first; a silent column (a pause) ends
            // the walk — corpus runs never cross a general pause. Column scan
            // is capped so a long held passage cannot make this walk long.
            Span<int> entryPcs = stackalloc int[12];
            int entryCount = 0;
            int firstEntryCols = 0;
            for (int c = col - 1, scanned = 0; c >= 0 && entryCount < 12 && scanned < 64; c--, scanned++)
            {
                int pcs = SonorityPcsAt(st, c);
                if (pcs == 0) break;
                if (entryCount > 0 && pcs == entryPcs[entryCount - 1])
                {
                    if (entryCount == 1) firstEntryCols++;
                    continue;
                }
                entryPcs[entryCount++] = pcs;
                if (entryCount == 1) firstEntryCols = 1;
            }
            if (entryCount == 0) return baseRanked;

            // Own voice has no assignment at col yet, so this is the mask of
            // everything else sounding under the candidate.
            int othersPcs = SonorityPcsAt(st, col);
            var trail = RestatementTrail(st, local, col);
            long candDuration = SlotLength(st.Voices[local], col);

            // The priced list is the decision's own, begun only when a price or
            // a refusal first arises (2026-11-04; the decision's own list since
            // 2026-11-06): until then it would equal the base list's prefix.
            // Where the base list IS the decision's own, the priced entries are
            // written back over it from the front — the write index never
            // passes the read index — and the tail is cut at the end.
            List<(int Pitch, double Rank)>? result = null;
            int write = -1;   // ≥ 0: writing over the base list in place
            void Begin(int upTo)
            {
                if (result is not null) return;
                result = own;
                if (ReferenceEquals(own, baseRanked)) write = upTo;
                else { own.Clear(); for (int j = 0; j < upTo; j++) own.Add(baseRanked[j]); }
            }
            for (int i = 0; i < baseRanked.Count; i++)
            {
                int candPcs = othersPcs | (1 << ((baseRanked[i].Pitch % 12 + 12) % 12));
                double price = 0;

                if (candPcs == entryPcs[0])
                {
                    // Period-1: another strike of the standing class. Each
                    // column is an onset of something, so consecutive
                    // same-class columns approximate the corpus's statements.
                    int statements = firstEntryCols + 1;
                    if (statements > FreeSameClassStatements)
                        price += SameClassExcessPrice * (statements - FreeSameClassStatements);
                }
                else if (entryCount >= 2 && entryPcs[1] == candPcs)
                {
                    // Period-2: …A–B + candidate A. Count the alternation the
                    // candidate would stand at the end of, in entries.
                    int len = 1;
                    for (int e = 0; e < entryCount; e++)
                    {
                        int expect = (e % 2 == 0) ? entryPcs[0] : candPcs;
                        if (entryPcs[e] != expect) break;
                        len++;
                    }
                    // C57 first amendment: a fourth repetition is refused, not
                    // priced — the corpus cliff (10 chains of 24,648 reach it).
                    if (len >= ForbiddenOscillationEntries)
                    { Count("oscillation-forbidden"); Begin(i); continue; }
                    if (len > FreeOscillationEntries)
                        price += OscillationExcessPrice * (len - FreeOscillationEntries);
                }

                price += RestatementPrice(trail, baseRanked[i].Pitch, candDuration);

                if (price > 0) Begin(i);
                if (result is null) continue;
                var entry = (baseRanked[i].Pitch, baseRanked[i].Rank + price);
                if (write >= 0) result[write++] = entry; else result.Add(entry);
            }
            if (result is null) return baseRanked;
            if (write >= 0) result.RemoveRange(write, result.Count - write);
            result.Sort((a, b) => a.Rank.CompareTo(b.Rank));
            return result;
        }

        /// <summary>The voice's contiguous trailing tones for the C57
        /// exact-restatement price — the ContiguousTrail walk, 11 deep
        /// instead of 5, so a third 3-tone statement is visible.
        /// Chronological; a rest (non-abutment) breaks it.</summary>
        private List<(int Pitch, long Duration)> RestatementTrail(PhaseState st, int local, int col)
        {
            int slot = st.Voices[local];
            var trail = _restatementTrail;
            trail.Clear();
            int cur = col;
            while (trail.Count < 11)
            {
                int prev = PrevStartOf(slot, cur);
                if (prev < 0) break;
                if (_columns[prev].Start + SlotLength(slot, prev) != _columns[cur].Start) break;
                int? p = st.Assignment[local][prev];
                if (p is null) break;
                trail.Add((p.Value, SlotLength(slot, prev)));
                cur = prev;
            }
            trail.Reverse();
            return trail;
        }

        /// <summary>The C57 own-figure surcharge: the candidate would be the
        /// LAST tone of an immediate exact restatement (same pitches with
        /// octave, same durations) of the voice's preceding group of
        /// k = 3–5 tones; harder again when it completes a THIRD consecutive
        /// statement (k = 3 or 4 — a third 5-tone statement outruns the
        /// trail and earns the two-statement price).</summary>
        private double RestatementPrice(
            List<(int Pitch, long Duration)> trail, int pitch, long duration)
        {
            double price = 0;
            for (int k = 3; k <= 5; k++)
            {
                if (trail.Count < 2 * k - 1) break;
                bool second = true;
                for (int i = 0; i < k && second; i++)
                {
                    var a = i == k - 1 ? (pitch, duration)
                        : trail[trail.Count - (k - 1) + i];
                    var b = trail[trail.Count - (2 * k - 1) + i];
                    if (a.Item1 != b.Pitch || a.Item2 != b.Duration) second = false;
                }
                if (!second) continue;
                price = Math.Max(price, ExactRestatementPrice);
                if (trail.Count >= 3 * k - 1)
                {
                    bool third = true;
                    for (int i = 0; i < k && third; i++)
                    {
                        var b = trail[trail.Count - (2 * k - 1) + i];
                        var c0 = trail[trail.Count - (3 * k - 1) + i];
                        if (b.Pitch != c0.Pitch || b.Duration != c0.Duration) third = false;
                    }
                    if (third)
                        price = Math.Max(price, ExactRestatementPrice + ExactTripleStatementPrice);
                }
            }
            return price;
        }

        /// <summary>The figure-choice half of the C32 statement pressure: a
        /// shape whose attack durations would REALIZE part of a vocabulary
        /// figure's rhythm — continuing what the trailing tones already state,
        /// or beginning a statement fresh — is discounted, so the rhythm
        /// decisions cooperate with the pitch pricing instead of leaving
        /// alignment to chance. Durations are the shape's NOMINAL ones (a
        /// RunsPast tie's true end is unknowable here; a tied statement simply
        /// earns nothing later at the pitch matcher). Same posture as the
        /// pitch half: body columns, florid voices, discounts only —
        /// nothing bypassed, no-op without a vocabulary.</summary>
        private void ApplyFigureShapeStatementPricing(
            PhaseState st, int local, int g, int col,
            List<(GivenNoteRhythm Shape, double Rank)> baseRanked)
        {
            // In place since 2026-11-06: the list is the decision's own and is
            // never memoized, so the discounted copy that used to be made is
            // not needed; the sort sees the same entries in the same order.
            if (_figureScale is null || baseRanked.Count <= 1) return;
            if (!_bodyZoneColumn[col]) return;
            int slot = st.Voices[local];
            if (_req.FreeSlots[slot].Species != SpeciesLevel.Florid) return;
            var figures = _figuresByPhrase[_columns[col].Phrase];
            if (figures.Length == 0) return;

            var trail = ContiguousTrail(st, local, col, _chooserTrail);
            var scale = _figureScale;

            // Whether the trail's last j0 tones state figure fig's first j0
            // tones at rhythm factor f (contour + rhythm; j0 == 0 is the
            // fresh-start case and always holds).
            bool TrailMatches(Figures.MelodicFigure fig, int j0, long f)
            {
                if (j0 == 0) return true;
                if (j0 > trail.Count) return false;
                int b = trail.Count - j0;
                for (int i = 0; i < j0; i++)
                {
                    if (!Figures.FigureStatementMatcher.InScale(trail[b + i].Pitch, scale)) return false;
                    if (trail[b + i].Duration != fig.CanonicalDurations[i] * f) return false;
                    if (i > 0 && Figures.FigureStatementMatcher.DegreeOf(trail[b + i].Pitch, scale)
                            - Figures.FigureStatementMatcher.DegreeOf(trail[b + i - 1].Pitch, scale)
                        != fig.DegreeContour[i - 1]) return false;
                }
                return true;
            }

            bool adjusted = false;
            for (int i = 0; i < baseRanked.Count; i++)
            {
                var attacks = _figureTable[g][(int)baseRanked[i].Shape];
                if (attacks is null || attacks.Length == 0) continue;
                Span<long> durations = stackalloc long[attacks.Length];
                for (int a = 0; a < attacks.Length; a++)
                {
                    long start = _columns[attacks[a].Col].Start;
                    long end = a + 1 < attacks.Length
                        ? _columns[attacks[a + 1].Col].Start : _givenEnd[g];
                    durations[a] = end - start;
                }

                int bestAdvance = 0;
                foreach (var fig in figures)
                    foreach (long f in stackalloc long[] { 1, 2 })
                        for (int j0 = Math.Min(trail.Count, fig.ToneCount - 1); j0 >= 0; j0--)
                        {
                            if (!TrailMatches(fig, j0, f)) continue;
                            int advance = 0;
                            for (int a = 0; a < durations.Length && j0 + a < fig.ToneCount; a++)
                            {
                                if (durations[a] != fig.CanonicalDurations[j0 + a] * f) break;
                                advance++;
                            }
                            // A fresh start must realize at least TWO of the
                            // figure's tones to mean anything; a continuation
                            // counts from one.
                            if (j0 == 0 && advance < 2) continue;
                            if (advance > bestAdvance) bestAdvance = advance;
                        }
                if (bestAdvance == 0) continue;

                baseRanked[i] = (baseRanked[i].Shape,
                    baseRanked[i].Rank - (ProbeFigureShapeStatementDiscount ?? FigureShapeStatementDiscount) * bestAdvance);
                adjusted = true;
            }
            if (!adjusted) return;
            baseRanked.Sort((a, b) => a.Rank.CompareTo(b.Rank));
        }

        /// <summary>First arrival offers the best MaxCandidatesPerDecision;
        /// each exhaustion of the point's list doubles the offer on the next
        /// arrival, up to the full window (closes the truncation hole).</summary>
        private int AdaptiveOffer(PhaseState st, int local, int col, int count)
        {
            // The offer is a COUNT over the whole ranked list since 2026-11-06;
            // the decision reads that many from its front (CandidateLimit).
            int k = _limits.MaxCandidatesPerDecision << Math.Min(4, st.Exhausts[local][col]);
            return Math.Min(count, k);
        }

        /// <summary>Try candidates from <paramref name="tryIdx"/> on; the first
        /// that survives the column's sonority test is placed and pushed.</summary>
        private bool TryPlace(PhaseState st, int local, Decision decision, ref int tryIdx)
        {
            int slot = st.Voices[local];
            int col = decision.Onset;
            // Probe (2026-11-15; test program only): what became, at this placement, of
            // each candidate that is a passing crotchet (a step, on the bar's second or
            // fourth crotchet, dissonant with a note another voice holds).
            int scratchStart = st.ScratchPlacement.Count;
            void ProbePlacement(int placed)
            {
                if (ProbeOffCrotchetStep is not { } probe || !IsOffCrotchetStep(slot, col)) return;
                int prevCol = PrevStartOf(slot, col);
                if (prevCol < 0 || st.Assignment[local][prevCol] is not int from) return;
                var sounding = RentOthers();
                SoundingOthers(st, local, col, sounding);
                try
                {
                    bool Passing(int p)
                    {
                        if (Math.Abs(p - from) is not (1 or 2)) return false;
                        foreach (var o in sounding)
                            if (o.Judge && !o.AttacksHere && (Math.Abs(p - o.Pitch) % 12) is 1 or 2 or 6 or 10 or 11) return true;
                        return false;
                    }
                    for (int k = scratchStart; k < st.ScratchPlacement.Count; k++)
                        if (Passing(st.ScratchPlacement[k].Pitch))
                            probe("at placement, a passing crotchet: refused by " + st.ScratchPlacement[k].Reason);
                    if (placed != int.MinValue)
                        probe(Passing(placed) ? "at placement, a passing crotchet: written" : "at placement, another note written");
                }
                finally { ReturnOthers(sounding); }
            }

            // Probe (2026-11-16; test program only): a note on the bar's start or middle
            // that follows the voice's note before at once — whether a step was written,
            // and where not, what became of the steps among the candidates.
            int strongFirstTry = tryIdx;
            void ProbeStrongMove(int placed)
            {
                if (ProbeOffCrotchetStep is not { } probe) return;
                long half = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2;
                if (_columns[col].Start % half != 0 || !ContiguousWithPrev(slot, col)) return;
                int prevCol = PrevStartOf(slot, col);
                if (prevCol < 0 || st.Assignment[local][prevCol] is not int from) return;
                string arrival = strongFirstTry == 0 ? "first arrival" : "after backing up";
                bool IsStep(int p) => Math.Abs(p - from) is 1 or 2;
                if (placed != int.MinValue && IsStep(placed)) { probe($"strong move, {arrival}: a step written"); return; }
                string what = placed == int.MinValue ? "nothing written" : "another note written";
                bool stepAmong = false, stepTriedBefore = false;
                for (int k = 0; k < decision.CandidateLimit; k++)
                    if (IsStep(decision.Candidates[k].Pitch & 0xFF)) { stepAmong = true; if (k < strongFirstTry) stepTriedBefore = true; }
                var reasons = new HashSet<string>();
                for (int k = scratchStart; k < st.ScratchPlacement.Count; k++)
                    if (IsStep(st.ScratchPlacement[k].Pitch)) reasons.Add(st.ScratchPlacement[k].Reason);
                if (reasons.Count > 0)
                    foreach (string r in reasons) probe($"strong move, {arrival}: {what}, a step refused at placement by {r}");
                else if (stepTriedBefore) probe($"strong move, {arrival}: {what}, the steps were written before and backed out of");
                else if (!stepAmong) probe($"strong move, {arrival}: {what}, no step among the candidates");
                else probe($"strong move, {arrival}: {what}, a step stood later in the list");
            }

            var statement = ImitationPinActive(slot, col, out _) && !PinActive(slot, col, out _) ? StatementBeginningAt(slot, col) : null;
            int statementStood = statement?.At ?? 0;
            for (; tryIdx < decision.CandidateLimit; tryIdx++)
            {
                if (statement?.BeginningOn(decision.Candidates[tryIdx].Pitch & 0xFF) is >= 0 and int onPitch)
                    PutOn(statement, onPitch);
                // ByLengthPitchTogether (test program only): the candidate carries its length
                // above its pitch; the note's end is written before the tests, which
                // read it, and taken back where a test refuses the note.
                int pitch = decision.Candidates[tryIdx].Pitch & 0xFF;
                int noteCrotchets = decision.Candidates[tryIdx].Pitch >> 8;
                NoteMarks noteMarks = noteCrotchets > 0 ? ApplyNoteLength(slot, col, noteCrotchets) : default;
                // Test tap (ruling C188 tenth amendment): what placement makes of the length that holds a note over the arrival.
                bool holdTapHere = ProbeHeldOverTheArrival is not null && noteCrotchets > 0 && _columns[col].GivenIndex + 1 < _givenCount
                    && HeldOverTheArrivalCrotchets(slot, _columns[col].GivenIndex + 1) is int tapHeldFor && tapHeldFor > 0
                    && CrotchetPlaceOf(col) + noteCrotchets == 4 + tapHeldFor;
                string holdTapWho = !holdTapHere ? "" : (_registerRank[slot] == 0 ? "top voice" : _registerRank[slot] == MaxRegisterRank() ? "lowest voice" : "inner voice") + $", crotchet place {CrotchetPlaceOf(col)}, {noteCrotchets} crotchets: ";
                // Ruling C124: an approved kept note takes no placement test —
                // the sonority, the held-suspension binding, the spanned columns
                // and the dissonance cap were all answered when it was written.
                bool fixedKept = KeptFixedAt(slot, col) && _keptPitch?[slot]?[col] == pitch;

                bool columnComplete = true;
                for (int i = 0; i < st.Voices.Count && columnComplete; i++)
                    if (i != local && st.Frontier[i] <= col) columnComplete = false;

                // The record's own obligation list, emptied, serves each try
                // (2026-11-06); it is registered only when the try places.
                List<Obligation>? created = decision.CreatedObligations ??= new List<Obligation>(2);
                created.Clear();
                double costDelta = 0;
                // Probe (2026-11-15, his "let the chord test pass a passing crotchet"; test
                // program only): a passing crotchet is not put to the whole-chord test,
                // which reads it as an unprepared dissonant chord. The pair rules, and the
                // rule that the dissonance be left by step, still judge it.
                bool passingExempt = ProbePassingCrotchetPassesChordTest && !fixedKept
                    && IsPassingCrotchetCandidate(st, local, col, pitch);
                // Ruling C153 first amendment (2026-11-22): whether this strike is
                // a device of the weak minim by the treatment grammar's own reading
                // (the consonant fourth; the descending passing crotchet). Such a
                // strike is bound to leave by the step down, and the whole-chord
                // test admits it where it alone carries the dissonance.
                bool consonantFourthStrike = false;
                bool weakMinimDevice = !fixedKept
                    && WeakMinimDeviceStrike(st, local, col, pitch, out consonantFourthStrike);
                if (columnComplete && !fixedKept && !passingExempt)
                {
                    // D109: the metric gate reads THIS voice's own attack. The
                    // spanned check below stays ungated — it governs a HOLD,
                    // not a strike, and already has its own transitional
                    // allowance, so every spanned decision is byte-identical.
                    if (!SonorityAccepts(st, local, col, pitch, out Obligation? mainOb,
                            out costDelta, out string? refusalReason,
                            metric: MetricClassOf(slot, col),
                            candidateIsWeakMinimDevice: weakMinimDevice))
                    {
                        _recorder?.Record(new CandidateRefusedTraceEvent(
                            slot, _req.FreeSlots[slot].Name, col, pitch,
                            refusalReason ?? "sonority"));
                        st.ScratchPlacement.Add(new RefusedPitch(pitch, refusalReason ?? "sonority"));
                        if (holdTapHere) HeldTapAt(slot, _columns[col].GivenIndex + 1, holdTapWho + "at placement, refused by " + st.ScratchPlacement[^1].Reason);
                        if (noteCrotchets > 0) RevertNoteLength(slot, col, noteMarks);
                        continue;
                    }
                    if (mainOb is not null) (created ??= new List<Obligation>()).Add(mainOb);
                }
                // C153 first amendment: a device of the weak minim owes the step
                // down whether or not the chord stood over the ceiling. Where the
                // step cannot be promised (a phrase's end, another promise on the
                // same note) the strike is not written.
                if (weakMinimDevice && !created.Exists(o => o.FreeSlot == slot && o.AfterCol == col))
                {
                    Obligation? deviceOb = null;
                    if (!TakeObligation(st, slot, col, pitch, ref deviceOb, out string? deviceReason))
                    {
                        _recorder?.Record(new CandidateRefusedTraceEvent(
                            slot, _req.FreeSlots[slot].Name, col, pitch, deviceReason ?? "weak-minim-device"));
                        st.ScratchPlacement.Add(new RefusedPitch(pitch, deviceReason ?? "weak-minim-device"));
                        if (holdTapHere) HeldTapAt(slot, _columns[col].GivenIndex + 1, holdTapWho + "at placement, refused by " + st.ScratchPlacement[^1].Reason);
                        if (noteCrotchets > 0) RevertNoteLength(slot, col, noteMarks);
                        continue;
                    }
                    if (deviceOb is not null) created.Add(deviceOb);
                }

                // C101: a strike the pair gate licensed as another voice's
                // held-tone suspension binds that voice to resolve.
                if (!fixedKept && !HeldSuspensionObligations(st, local, col, pitch, ref created, out string? heldReason))
                {
                    _recorder?.Record(new CandidateRefusedTraceEvent(
                        slot, _req.FreeSlots[slot].Name, col, pitch, heldReason ?? "held-suspension"));
                    st.ScratchPlacement.Add(new RefusedPitch(pitch, heldReason ?? "held-suspension"));
                    if (holdTapHere) HeldTapAt(slot, _columns[col].GivenIndex + 1, holdTapWho + "at placement, refused by " + st.ScratchPlacement[^1].Reason);
                    if (noteCrotchets > 0) RevertNoteLength(slot, col, noteMarks);
                    continue;
                }

                // The SPANNED columns (2026-08-04, the measure-52 hole): a
                // placed note answers for the aggregate at EVERY column it
                // sounds through, not only at its own attack. The phases run
                // in order, so when a later-phase voice HOLDS across a column
                // where the committed voices attack, nobody ever measured
                // that aggregate — measured: a held D over a bass moving to C
                // under a soprano moving to E stood at total tension 21, an
                // open dissonant set the whole-sonority arbiter never saw.
                // At pure 1:1 every voice attacks at every column, so no note
                // spans one and every earlier run is byte-identical. The
                // suspension formula survives by the same acceptance
                // predicate: its dissonant strike takes an obligation and
                // resolves at the holder's own next attack. (The per-column
                // body is shared with the C27 2a figure decision, which
                // answers the same way for a tie's extension.)
                bool spansAccepted = true;
                long placedLen = SlotLength(slot, col);
                for (int u = col + 1;
                     !fixedKept && u < _columns.Length && _columns[u].Start < _columns[col].Start + placedLen;
                     u++)
                {
                    if (!SpannedColumnAccepts(st, local, col, u, pitch, ref created))
                    {
                        spansAccepted = false;
                        break;
                    }
                }
                if (!spansAccepted)
                {
                    st.ScratchPlacement.Add(new RefusedPitch(pitch, "spanned-column"));
                    if (holdTapHere) HeldTapAt(slot, _columns[col].GivenIndex + 1, holdTapWho + "at placement, refused by " + st.ScratchPlacement[^1].Reason + ": " + _spanRefusalWhy);
                    if (noteCrotchets > 0) RevertNoteLength(slot, col, noteMarks);
                    continue;
                }

                // Ruling C75 (2026-08-29): the corpus §4 duration cap on a
                // tone's dissonant stretch, consumed at last. The measured
                // rule: a tone stands interval-class dissonant for at most
                // DissonantVerticalCapQuarters (2.0 corpus quarters = one
                // engine minim; 99.1% of 223,184 corpus dissonant tone
                // events fit it, held tones p90 at half of it). The
                // predicate is the corpus battery's own — ic 1/2 against
                // any sounding voice, or a fourth/tritone above the lowest
                // — never the tension scalar, whose pair-sum grows with
                // voice count (ISS-126, quantified in the factors table
                // 3c). Judged against the committed texture, like every
                // phase judgment; a null SonorityProfile keeps everything
                // byte-identical. A contiguous run strictly over the cap
                // refuses the candidate; the suspension's exact-minim
                // stretch sits AT the cap and passes.
                // Rulings C131 and C132 (2026-11-15; test program only for now): no tone
                // sounds against its other form in another voice (B natural against B
                // flat), and the two lowest notes sounding stand neither a second nor a
                // tritone apart — at the note's own attack and at every moment it sounds.
                // Ruling C141 (2026-11-18, in the app): no raised tone against the tone an
                // augmented fifth below it.
                if (!fixedKept && (!ProbeAugmentedFifthAllowed || !ProbeAugmentedSecondAllowed || ProbeInflectionClashRefused || ProbeLowPairRefused)
                    && SoundsForbidden(st, local, col, pitch, placedLen) is string forbidden)
                {
                    Count(forbidden);
                    st.ScratchPlacement.Add(new RefusedPitch(pitch, forbidden));
                    if (holdTapHere) HeldTapAt(slot, _columns[col].GivenIndex + 1, holdTapWho + "at placement, refused by " + st.ScratchPlacement[^1].Reason);
                    if (noteCrotchets > 0) RevertNoteLength(slot, col, noteMarks);
                    continue;
                }
                // Ruling C156 fifth amendment: his rule on how a tritone is left.
                if (!fixedKept && _diminishedAdmitted
                    && TritoneLeftBadly(st, local, col, pitch, placedLen) is string tritoneRefusal)
                {
                    Count(tritoneRefusal);
                    st.ScratchPlacement.Add(new RefusedPitch(pitch, tritoneRefusal));
                    if (holdTapHere) HeldTapAt(slot, _columns[col].GivenIndex + 1, holdTapWho + "at placement, refused by " + st.ScratchPlacement[^1].Reason);
                    if (noteCrotchets > 0) RevertNoteLength(slot, col, noteMarks);
                    continue;
                }
                // Ruling C156 sixth amendment: the diminished triad's root is bound.
                if (!fixedKept && _diminishedAdmitted && !ProbeDiminishedRootUnbound
                    && DiminishedRootLeftBadly(st, local, col, pitch, placedLen) is string rootRefusal)
                {
                    Count(rootRefusal);
                    st.ScratchPlacement.Add(new RefusedPitch(pitch, rootRefusal));
                    if (holdTapHere) HeldTapAt(slot, _columns[col].GivenIndex + 1, holdTapWho + "at placement, refused by " + st.ScratchPlacement[^1].Reason);
                    if (noteCrotchets > 0) RevertNoteLength(slot, col, noteMarks);
                    continue;
                }
                // Ruling C190 (2026-12-16): the other form straight after, the fifth of a
                // diminished triad falling silent, the weak opening. Ruling C191 (2026-12-19):
                // what stands around a held dissonance, and every voice on one note name. Ruling C192:
                // no return to a pitch another voice holds. Ruling C193: four pitches step by step. Ruling C198: octaves heard through a crossing.
                bool placedIsPlanned = !fixedKept && ((PinActive(slot, col, out int plannedTone) && plannedTone == pitch)
                    || (ImitationPinActive(slot, col, out int soggettoTone) && soggettoTone == pitch));
                if (!fixedKept
                    && (OpeningAndFormsRefusal(st, local, col, pitch, placedLen, placedIsPlanned)
                        ?? HeldDissonanceRefusal(st, local, col, pitch, placedLen, placedIsPlanned)
                        ?? ReturnToAHeldPitchRefusal(st, local, col, pitch, placedLen, placedIsPlanned)
                        ?? FourCloseRefusal(st, local, col, pitch, placedLen, placedIsPlanned)
                        ?? TriadByStepRefusal(st, local, col, pitch, placedIsPlanned)
                        ?? EveryVoiceMovesAtOnceRefusal(st, local, col, pitch, placedIsPlanned)
                        ?? OctavesThroughACrossingRefusal(st, local, col, pitch, placedLen, placedIsPlanned)) is string openingRefusal)
                {
                    Count(openingRefusal);
                    st.ScratchPlacement.Add(new RefusedPitch(pitch, openingRefusal));
                    if (holdTapHere) HeldTapAt(slot, _columns[col].GivenIndex + 1, holdTapWho + "at placement, refused by " + st.ScratchPlacement[^1].Reason);
                    if (noteCrotchets > 0) RevertNoteLength(slot, col, noteMarks);
                    continue;
                }
                // Ruling C181 (an experiment, 0 as shipped): the natural form kept from the
                // semibreve before a sharpened note in another voice. A planned tone is not
                // refused so.
                if (!fixedKept && ProbeNaturalBeforeSharpenedWithheldShare > 0
                    && !(PinActive(slot, col, out int plannedHere) && plannedHere == pitch)
                    && !(ImitationPinActive(slot, col, out int soggettoHere) && soggettoHere == pitch)
                    && NaturalBeforeSharpened(st, local, col, pitch, placedLen) is string naturalRefusal)
                {
                    Count(naturalRefusal);
                    st.ScratchPlacement.Add(new RefusedPitch(pitch, naturalRefusal));
                    if (holdTapHere) HeldTapAt(slot, _columns[col].GivenIndex + 1, holdTapWho + "at placement, refused by " + st.ScratchPlacement[^1].Reason);
                    if (noteCrotchets > 0) RevertNoteLength(slot, col, noteMarks);
                    continue;
                }
                if (!fixedKept && _dissCapChronons != long.MaxValue)
                {
                    // C75 first amendment (2026-08-29, his order): each
                    // contiguous dissonant run takes the cap of its SHAPE —
                    // struck at the tone's own attack, or beginning on a
                    // semibreve onset while held (the suspension form), the
                    // full cap; beginning mid-hold off the semibreve onset,
                    // the tighter held-tone cap (corpus holds p90 = 1
                    // quarter). The metric test is the given lattice itself:
                    // the C12 normalizer aligns given onsets to whole-note
                    // multiples.
                    long run = 0; bool overlong = false;
                    long runCap = _dissCapChronons;
                    long noteEnd = _columns[col].Start + placedLen;
                    // C153 first amendment: the consonant fourth's entry on the
                    // weak minim is taken as consonant (C99); its dissonant
                    // stretch is counted from the strong minim it is held across,
                    // where it is the suspension and takes the suspension's cap.
                    long wholeNote = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                    long countedFrom = consonantFourthStrike
                        ? (_columns[col].Start / wholeNote + 1) * wholeNote : long.MinValue;
                    for (int u = col; u < _columns.Length && _columns[u].Start < noteEnd; u++)
                    {
                        if (_columns[u].Start < countedFrom) continue;
                        long colEnd = u + 1 < _columns.Length
                            ? Math.Min(_columns[u + 1].Start, noteEnd) : noteEnd;
                        if (IntervalDissonantAt(st, local, u, pitch))
                        {
                            if (run == 0)
                                runCap = u == col
                                         || _columns[u].Start
                                            % (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE == 0
                                    ? _dissCapChronons
                                    : Math.Min(_dissCapChronons, _dissHoldCapChronons);
                            run += colEnd - _columns[u].Start;
                            if (run > runCap) { overlong = true; break; }
                        }
                        else run = 0;
                    }
                    if (overlong)
                    {
                        Count("dissonance-overlong");
                        _recorder?.Record(new CandidateRefusedTraceEvent(
                            slot, _req.FreeSlots[slot].Name, col, pitch, "dissonance-overlong"));
                        st.ScratchPlacement.Add(new RefusedPitch(pitch, "dissonance-overlong"));
                        if (holdTapHere) HeldTapAt(slot, _columns[col].GivenIndex + 1, holdTapWho + "at placement, refused by " + st.ScratchPlacement[^1].Reason);
                        if (noteCrotchets > 0) RevertNoteLength(slot, col, noteMarks);
                        continue;
                    }
                }

                if (holdTapHere) HeldTapAt(slot, _columns[col].GivenIndex + 1, holdTapWho + "at placement, PLACED");
                // Place. The note's violation report is written at the phase's
                // commit, for the notes that stand (ReportInReverse), not here.
                st.Assignment[local][col] = pitch;
                var (workCol, workFig) = NextWork(slot, col);
                st.Frontier[local] = workCol;
                st.PendingFigureGiven[local] = workFig;
                if (col > st.HighWater) st.HighWater = col;
                if (col > _deepestOnsetEver) _deepestOnsetEver = col;
                decision.ChoiceIdx = tryIdx;
                decision.NoteCrotchets = noteCrotchets;
                decision.Note = noteMarks;
                decision.CreatedObligations = created;
                decision.CostDelta = costDelta;
                decision.Statement = statement;
                decision.StatementStoodAt = statementStood;
                decision.Incurred = null;
                if (created is not null)
                    foreach (var ob in created)
                        st.Obligations[(ob.FreeSlot, ob.AfterCol)] = ob;
                _phraseCosts[decision.Phrase] += costDelta;
                st.Trail.Add(decision);
                st.Visits[local][col]++;
                _steps++;
                // D124 Stage B: record the winning candidate's device identity
                // — the same judgment the scorer just priced, re-asked once per
                // PLACED note (not per candidate) so the hot path is untouched
                // and every decision is byte-identical.
                _deviceOf[slot][col] = CaptureDeviceRole(st, local, col, pitch);
                _recorder?.Record(new NotePlacedTraceEvent(
                    slot, _req.FreeSlots[slot].Name, col,
                    _columns[col].Start, SlotLength(slot, col), pitch,
                    costDelta, decision.Phrase, _deviceOf[slot][col]));
                ProbePlacement(pitch); ProbeStrongMove(pitch);
                return true;
            }
            ProbePlacement(int.MinValue); ProbeStrongMove(int.MinValue);
            if (statement is not null) PutOn(statement, statementStood);
            return false;
        }

        /// <summary>One spanned column's whole acceptance test, shared by
        /// TryPlace (a note holding past its attack) and the C27 2a figure
        /// decision (a tie whose true end the decided figure just fixed):
        /// the ISS-136 struck-against-sustained pair gate, then — where the
        /// column is complete and another standing voice attacks — the
        /// whole-sonority test under the transitional allowance. Obligations
        /// the tests create are appended to <paramref name="created"/>; the
        /// caller adds them to the standing set only on full acceptance.</summary>
// Test tap (ruling C188 tenth amendment): why the last spanned column refused.
        private string _spanRefusalWhy = "";
        private string _spanPairWhy = "";
        /// <summary>For the test tap: the other voices at column <paramref name="u"/>, each as the
        /// interval in semitones (mod 12) between it and the held pitch, with whether it strikes.</summary>
        private string DescribeSpanStrikers(PhaseState st, int slot, int u, int pitch)
        {
            var parts = new List<string>();
            for (int v = 0; v < _req.FreeSlots.Count; v++)
            {
                if (v == slot || WrittenPitchAt(st, v, u) is not int there) continue;
                parts.Add($"{(_startsHere[v][u] ? "strikes" : "holds")} {(there < pitch ? "below" : "above")} at {Math.Abs(there - pitch) % 12}");
            }
            parts.Sort(StringComparer.Ordinal);
            return string.Join("; ", parts);
        }

                private bool SpannedColumnAccepts(
            PhaseState st, int local, int holderCol, int u, int pitch,
            ref List<Obligation>? created)
        {
            int slot = st.Voices[local];
            // The struck-against-sustained pair gate (ISS-136, see the
            // method): a standing FREE voice attacking at a column this
            // note holds through is judged against the held tone NOW —
            // not gated on the column being complete, because no later
            // placement ever forms that pair.
            if (!SpannedPairsAccept(st, local, holderCol, u, pitch, ref created))
            {
                if (ProbeHeldOverTheArrival is not null)
                    _spanRefusalWhy = $"the pair gate, where a voice strikes on crotchet place {CrotchetPlaceOf(u)} of the {(_columns[u].GivenIndex == _columns[holderCol].GivenIndex ? "same" : "next")} bar: " + _spanPairWhy;
                _recorder?.Record(new CandidateRefusedTraceEvent(
                    slot, _req.FreeSlots[slot].Name, u, pitch, "pair-spanned"));
                return false;
            }
            // A spanned column is sonority-checked only when every other
            // phase voice's frontier is past it (otherwise that voice's
            // own later placement covers it, our held tone included).
            bool spanComplete = true;
            for (int i = 0; i < st.Voices.Count && spanComplete; i++)
                if (i != local && st.Frontier[i] <= u) spanComplete = false;
            if (!spanComplete) return true;
            // Only a column where another STANDING voice actually
            // ATTACKS needs the check: a hold-only column carries an
            // aggregate some earlier attack already verified, and
            // re-testing it only bred redundant obligations (measured:
            // the obligation flood was the four-voice collapse).
            bool anotherAttacks = false;
            for (int v = 0; v < _req.FreeSlots.Count && !anotherAttacks; v++)
            {
                if (v == slot || !_startsHere[v][u]) continue;
                int li = st.Voices.IndexOf(v);
                anotherAttacks = li >= 0
                    ? st.Assignment[li][u] is not null
                    : _committed[v]?[u] is not null;
            }
            if (!anotherAttacks && _req.FixedVoices[0].Sounding
                && _firstColumnOfGiven[_columns[u].GivenIndex] == u)
                anotherAttacks = true;
            if (!anotherAttacks) return true;
            // Probe (2026-11-15, the 10% target; test program only): the holder's side
            // of "the chord test passes a passing crotchet" — where a crotchet already
            // written here steps through and is dissonant with the held tone, the whole
            // chord is not tested (the pair rules above have judged it).
            if (ProbePassingCrotchetPassesChordTest && ProbeHeldPassingPreference != 0
                && WrittenPassingCrotchetsAt(st, slot, u, pitch) > 0)
                return true;
            if (!SonorityAccepts(st, local, u, pitch, out Obligation? spanOb,
                    out _, out string? spanReason,
                    allowSelfResolutionFallback: true,
                    limitScale: TransitionalLimitScale))
            {
                if (ProbeHeldOverTheArrival is not null)
                    _spanRefusalWhy = $"the chord test ({spanReason ?? "sonority"}), on crotchet place {CrotchetPlaceOf(u)} of the {(_columns[u].GivenIndex == _columns[holderCol].GivenIndex ? "same" : "next")} bar: " + DescribeSpanStrikers(st, slot, u, pitch);
                _recorder?.Record(new CandidateRefusedTraceEvent(
                    slot, _req.FreeSlots[slot].Name, u, pitch,
                    (spanReason ?? "sonority") + "-spanned"));
                return false;
            }
            if (spanOb is not null) (created ??= new List<Obligation>()).Add(spanOb);
            return true;
        }

        /// <summary>
        /// Writes the violation report of every note standing at a phase's commit (his
        /// order 2026-11-05, "Build the reverse-order violation report for good", on the
        /// measurement recorded on the NOTE LENGTH LOOKUP card). Until then each note's
        /// report was written as it was placed, though most placements are later taken
        /// back; the report feeds only the count of strains shown with the piece, never
        /// the choice of notes, so writing it once per standing note changes no note.
        ///
        /// <para>Each note must still be judged against what stood WHEN it was placed:
        /// judged against the finished phase, a pair of voices is judged from both sides
        /// and the report grows by about one entry in eight. So the trail is walked
        /// BACKWARDS — each note judged, then lifted (its pitch, and the obligations it
        /// created), each figure decision lifted (its figure and attack marks) — so the
        /// note before it sees exactly the state it was placed in; then everything is
        /// put back in trail order. Measured 2026-11-05: the report byte-identical to the
        /// one written at placement on every solved piece (32 seeds at texture 1+2, 16
        /// each at 1+1, 2+1 and 2+2), a quarter less allocated, about 6% faster one
        /// search at a time.</para>
        /// </summary>
        private void ReportInReverse(PhaseState st)
        {
            var lifted = new Stack<(GivenNoteRhythm? Figure, LiftedMarks Marks)>();
            for (int t = st.Trail.Count - 1; t >= 0; t--)
            {
                var d = st.Trail[t];
                if (d.CreatedObligations is { } obs)
                    foreach (var ob in obs) st.Obligations.Remove((ob.FreeSlot, ob.AfterCol));
                if (d.IsFigureDecision)
                {
                    lifted.Push((_figureOf[d.Voice][d.FigureGiven], LiftMarks(d.Voice, d.FigureAttackCols!)));
                    UnwriteFigure(d.Voice, d.FigureGiven, d.FigureAttackCols!);
                    continue;
                }
                int local = st.Voices.IndexOf(d.Voice);
                d.Incurred = WinnerViolations(st, local, d.Onset, d.Candidates[d.ChoiceIdx].Pitch & 0xFF);
                st.Assignment[local][d.Onset] = null;
            }
            foreach (var d in st.Trail)
            {
                if (d.IsFigureDecision)
                {
                    var (figure, marks) = lifted.Pop();
                    _figureOf[d.Voice][d.FigureGiven] = figure;
                    PutBackMarks(d.Voice, d.FigureAttackCols!, marks);
                }
                else
                    st.Assignment[st.Voices.IndexOf(d.Voice)][d.Onset] = d.Candidates[d.ChoiceIdx].Pitch & 0xFF;
                if (d.CreatedObligations is { } obs)
                    foreach (var ob in obs) st.Obligations[(ob.FreeSlot, ob.AfterCol)] = ob;
            }
        }

        /// <summary>A figure decision's attack marks, as they stood, for <see cref="ReportInReverse"/>.</summary>
        private readonly record struct LiftedMarks(
            bool[] StartsHere, bool[] IsStrong, bool[] RunsPast, int[] SubdivIndex, int[] SubdivCount);

        private LiftedMarks LiftMarks(int slot, int[] cols)
        {
            var m = new LiftedMarks(new bool[cols.Length], new bool[cols.Length], new bool[cols.Length],
                new int[cols.Length], new int[cols.Length]);
            for (int a = 0; a < cols.Length; a++)
            {
                int c = cols[a];
                m.StartsHere[a] = _startsHere[slot][c];
                m.IsStrong[a] = _slotIsStrong[slot][c];
                m.RunsPast[a] = _slotRunsPast[slot][c];
                m.SubdivIndex[a] = _slotSubdivIndex[slot][c];
                m.SubdivCount[a] = _slotSubdivCount[slot][c];
            }
            return m;
        }

        private void PutBackMarks(int slot, int[] cols, LiftedMarks m)
        {
            for (int a = 0; a < cols.Length; a++)
            {
                int c = cols[a];
                SetStart(slot, c, m.StartsHere[a]);
                _slotIsStrong[slot][c] = m.IsStrong[a];
                _slotRunsPast[slot][c] = m.RunsPast[a];
                _slotSubdivIndex[slot][c] = m.SubdivIndex[a];
                _slotSubdivCount[slot][c] = m.SubdivCount[a];
            }
        }

        private List<RuleViolation> WinnerViolations(PhaseState st, int local, int col, int pitch)
        {
            var result = new List<RuleViolation>();
            var others = RentOthers();
            SoundingOthers(st, local, col, others);
            var judged = RentOthers();
            int lowest = pitch;
            foreach (var o in others)
                if (o.Judge) { judged.Add(o); lowest = Math.Min(lowest, o.Pitch); }
            bool dissonantWithASoundingVoice = false;
            if (judged.Count > 0)
            {
                foreach (var u in judged)
                {
                    var ctx = PairContextJudged(st, local, col, pitch, u);
                    var ruleset = u.Pitch == lowest || pitch == lowest ? _lowestRuleset : _upperRuleset;
                    var assessment = ruleset.ScorePair(in ctx, _req.Weights, out var vertical);
                    if (vertical == ConsonanceClass.Dissonance) dissonantWithASoundingVoice = true;
                    foreach (var v in assessment.Violations)
                        result.Add(v with { AtIndex = col });
                }
            }
            // C93: the line's own violations once, partners or none — the same
            // reading the rank made.
            var lineAssessment = _lowestRuleset.ScoreLine(
                LineContextAt(st, local, col, pitch, dissonantWithASoundingVoice), _req.Weights);
            foreach (var v in lineAssessment.Violations)
                result.Add(v with { AtIndex = col });
            AdjacencySpacing(st.Voices[local], pitch, judged, result, col);
            CloseOnFinal(st.Voices[local], pitch, col, result);
            var (wPrev, wPrevPrev) = OwnPrevious(st, local, col);
            CadenceSemitoneArrival(st.Voices[local], pitch, col, others,
                wPrev, result);
            CrossRelation(pitch, others, result);
            if (_req.RunProfile is not null)
                RunDiscipline(st.Voices[local], pitch, col,
                    RunContextAt(st.Voices[local], col), wPrev, wPrevPrev, result);
            ReturnOthers(judged);
            ReturnOthers(others);
            return result;
        }

        /// <summary>The whole-sonority test (C9-16/20/25): the complete set of
        /// sounding pitches at the completed column. Over the stable limit, one
        /// tone must carry the excess AND be able to resolve down by step at
        /// the next onset — known voices are checked now, a searched voice
        /// takes an obligation, a drone or boundary refuses.</summary>
        /// <summary>The transitional allowance at SPANNED columns ([DESIGNER],
        /// 2026-08-04): an aggregate arising mid-hold may pass up to this many
        /// times the stable ceiling before it is refused — the struck limit
        /// governs struck sonorities; a transitional clash under a held tone
        /// is the style's passing life. The measure-52 report (total tension
        /// over 21 against a ceiling of 11.5) stays refused at 1.5×.</summary>
        private const double TransitionalLimitScale = DissonanceRefusalRules.TransitionalLimitScale;

        /// <summary>The metric class of one attack, in the three-way form the
        /// corpus's grid takes (ruling D109, ISS-135(a)). Read from the same
        /// grid-supplied fields the C25.5 weak-minim row uses, because the
        /// binary <c>IsStrongPosition</c> cannot express a three-way grid —
        /// the Phase 2a finding, and the same wall every further metric rule
        /// meets. Units: the corpus transcription's QUARTER is the engine's
        /// MINIM, so "off the quarter grid" is "off the minim grid" here.</summary>
        private enum AttackMetricClass
        {
            /// <summary>The voice starts no note at this column, so it has no
            /// metric position of its own — the flat ceiling stands. This is
            /// what the SPANNED check passes, and it is the parameter default,
            /// so any caller that does not classify keeps the flat behavior.</summary>
            Ungridded,
            /// <summary>The given note's own first attack: the strong minim.
            /// At <see cref="SpeciesLevel.OneToOne"/> every attack is this —
            /// the single attack filling its given note — so a style leaving
            /// <c>StrongMinimCeilingScale</c> at 1.0 keeps all 1:1 writing
            /// byte-identical, which the Palestrina profile does.</summary>
            StrongMinim,
            /// <summary>The mid-given-note minim — the two-minim shape's second
            /// attack, the four-crotchet shape's third (which
            /// <c>IsStrongPosition</c> calls strong at the crotchet level while
            /// at the MINIM level it is weak), and the suspension shape's single
            /// mid-note strike.</summary>
            WeakMinim,
            /// <summary>Between minims: the four-crotchet shape's second and
            /// fourth attacks and the triple division's second and third.</summary>
            OffTheMinimGrid,
        }

        // Ruling C98: the classing is the shared rule's (the enums list the
        // same classes in the same order).
        private AttackMetricClass MetricClassOf(int slot, int col)
            => (AttackMetricClass)DissonanceRefusalRules.MetricClassOf(
                _slotSubdivCount[slot][col], _slotSubdivIndex[slot][col], _slotIsStrong[slot][col]);

        /// <summary>Ruling D109: the stable ceiling stays a refusal, gated by
        /// metric position. The style's SonorityProfile supplies one scale per
        /// class; no profile, or a scale of 1.0, is the flat ceiling exactly.</summary>
        private double MetricCeilingScale(AttackMetricClass metric)
            => DissonanceRefusalRules.MetricCeilingScale(_req.SonorityProfile, (NoteMetricClass)metric);

        private bool SonorityAccepts(
            PhaseState st, int local, int col, int candidatePitch,
            out Obligation? created, out double costDelta, out string? refusalReason,
            bool allowSelfResolutionFallback = false,
            double limitScale = 1.0,
            AttackMetricClass metric = AttackMetricClass.Ungridded,
            bool candidateIsWeakMinimDevice = false)
        {
            // The sounding partners are rented for the test and returned after
            // it (2026-11-04); SonorityAcceptsCore is the test itself. The
            // vertical's elements are the partners in list order, then the
            // candidate (the element list that stood here was built per call).
            var sounding = RentOthers();
            SoundingOthers(st, local, col, sounding);
            try
            {
                return SonorityAcceptsCore(st, local, col, candidatePitch, sounding,
                    out created, out costDelta, out refusalReason,
                    allowSelfResolutionFallback, limitScale, metric, candidateIsWeakMinimDevice);
            }
            finally { ReturnOthers(sounding); }
        }

        private bool SonorityAcceptsCore(
            PhaseState st, int local, int col, int candidatePitch, List<Other> sounding,
            out Obligation? created, out double costDelta, out string? refusalReason,
            bool allowSelfResolutionFallback, double limitScale, AttackMetricClass metric,
            bool candidateIsWeakMinimDevice = false)
        {
            created = null;
            costDelta = 0;
            refusalReason = null;

            // The pitch set the oracle reads lives on the stack and is filled
            // only when it is needed (2026-11-04; on the stack since 2026-11-06,
            // the policy's delegates taking spans): a memo hit under the
            // ceiling, the common case, fills nothing.
            Span<int> pitchBuf = stackalloc int[sounding.Count + 1];
            bool pitchesFilled = false;
            Span<int> Pitches(Span<int> buf)
            {
                if (!pitchesFilled)
                {
                    for (int i = 0; i < sounding.Count; i++) buf[i] = sounding[i].Pitch;
                    buf[sounding.Count] = candidatePitch;
                    pitchesFilled = true;
                }
                return buf;
            }
            // The stable ceiling's VALUE is flat (C9-25 / D50.1) — the
            // per-tone-count form that stood here from 2026-08-04 was removed
            // 2026-08-06 because it could never differ from it (ISS-134).
            // Where the ceiling REFUSES is gated by metric position (D109,
            // answering ISS-135(a)): the style may relax it off the minim
            // grid, where the corpus is above the flat ceiling 58.4% of the
            // time, while the on-grid classes keep it. No SonorityProfile, or
            // every scale at 1.0, is the flat behavior exactly.
            double stableLimit = DissonanceRefusalRules.StableLimit(_sonority, limitScale, MetricCeilingScale(metric));

            // Single-voice-phase memo: the sounding set at a column is static
            // for the phase, so the oracle's answers are keyed (onset, pitch).
            var memoKey = (col, candidatePitch);
            double t;
            int culprit = -2; double maxDrop = 0; // −2 = attribution not yet computed
            if (st.SonorityMemo is not null && st.SonorityMemo.TryGetValue(memoKey, out var memo))
            {
                t = memo.Tension; culprit = memo.CulpritIdx; maxDrop = memo.MaxDrop;
            }
            else
            {
                t = _sonority.Tension(Pitches(pitchBuf));
                _oracleCalls++;
                st.SonorityMemo?.Add(memoKey, (t, -2, 0));
            }
            costDelta = t;

            if (t <= stableLimit) return true;

            // Ruling C156 fifth amendment (an experiment on the style's switch "Diminished
            // triads admitted"): a complete diminished triad with its third lowest stands
            // over the ceiling by its tension, and is let through; his tritone rule
            // (TritoneLeftBadly) binds how it is left.
            if (_diminishedAdmitted && ThirdLowestDiminished(Pitches(pitchBuf)))
            { Count("diminished-triad-admitted"); return true; }

            // Ruling C153 first amendment (2026-11-22): the candidate's strike
            // is a device of the weak minim — the consonant fourth, or the
            // descending passing crotchet — which the treatment grammar has
            // licensed and which owes the step down. Where the vertical WITHOUT
            // the candidate stands under the ceiling, the candidate alone
            // carries the dissonance: it is admitted, bound to that step, in
            // place of the refusal an unprepared struck tone takes below. A
            // vertical that is over the ceiling without it is judged as ever.
            if (candidateIsWeakMinimDevice)
            {
                var withDevice = Pitches(pitchBuf);
                double withoutDevice = _sonority.TensionWithout(withDevice, withDevice.Length - 1);
                _oracleCalls++;
                if (withoutDevice <= stableLimit)
                {
                    Count("sonority-weak-minim-device");
                    return TakeObligation(st, st.Voices[local], col, candidatePitch, ref created, out refusalReason);
                }
            }

            // Ruling C69 (2026-08-27): the tension analysis is a general
            // fault detector. A vertical whose tension is OUTLYING — above
            // the class-scaled ceiling by more than the profile's
            // OutlierTensionScale — is refused outright: no preparation, no
            // resolution obligation, no door below opens. Backtracking then
            // rewrites the approach with other tones. The filed case is the
            // seed-12345 m4 chord (a struck C natural against a plan-pinned
            // C#, tension 25.7 over the strong-minim 11.5), which the
            // obligation door below admitted.
            //
            // C69 first amendment (2026-08-29, his "Repair"): the outlier
            // line multiplies the CLASS-scaled ceiling only — never the
            // spanned transitional allowance (limitScale). The 1.5 was
            // designed for the DOOR threshold (what preparation may admit);
            // C69's factor rode on top of it by accident, and the product
            // (34.5 at spanned columns) admitted the 2026-08-29 m4 chord at
            // 30.8. Whether a vertical is a fault cannot depend on which
            // voice was built last; the door threshold below keeps the
            // allowance.
            if (DissonanceRefusalRules.IsOutlier(_sonority, _req.SonorityProfile, t, MetricCeilingScale(metric)))
            { Count("tension-outlier"); refusalReason = "tension-outlier"; return false; }

            // Attribution: the tone whose removal drops the most tension.
            if (culprit == -2)
            {
                var ps = Pitches(pitchBuf);
                (culprit, maxDrop) = DissonanceRefusalRules.Culprit(_sonority, ps, t);
                _oracleCalls += ps.Length;
                if (st.SonorityMemo is not null) st.SonorityMemo[memoKey] = (t, culprit, maxDrop);
            }
            if (DissonanceRefusalRules.IsUnresolvable(t, maxDrop, stableLimit))
            { Count("sonority-unresolvable"); refusalReason = "sonority-unresolvable"; return false; }

            Other? elVoice = culprit < sounding.Count ? sounding[culprit] : (Other?)null;
            int struck = culprit < sounding.Count ? sounding[culprit].Pitch : candidatePitch;

            // Ruling C60 (2026-08-20, his "yes, your fix sounds good" to the
            // measure-71/72 report): the over-ceiling escape requires
            // PREPARATION. A suspension's dissonant tone is sounded first and
            // held — never struck fresh — so the culprit tone must CONTINUE
            // the same voice's previous note: either it does not attack at
            // this column (a genuine hold), or its attack re-strikes the
            // pitch its own previous note carried (the 1:1 syncope form; for
            // the placing voice the previous note must also abut, no rest
            // between). An unprepared culprit refuses the candidate outright
            // — "sonority-unprepared" — and backtracking rewrites the
            // approach. The resolution promise below is unchanged; it is now
            // the SECOND of the suspension's requirements, not the only one.
            int slotOfLocal = st.Voices[local];
            bool candidatePrepared;
            if (!_startsHere[slotOfLocal][col])
            {
                candidatePrepared = true; // held through this column
            }
            else
            {
                int pp = PrevStartOf(slotOfLocal, col);
                candidatePrepared = DissonanceRefusalRules.IsPrepared(
                    attacksHere: true,
                    previousPitch: pp >= 0 ? st.Assignment[local][pp] : null,
                    previousAbuts: pp >= 0 && ContiguousWithPrev(slotOfLocal, col),
                    candidatePitch);
            }

            if (elVoice is Other u)
            {
                if (!u.Judge)
                { Count("sonority-drone-culprit"); refusalReason = "sonority-drone-culprit"; return false; }
                // C60 first amendment (2026-11-13, his report of bar 31 of "Friday the
                // 13th, number one": the alto entering after two bars of rest on a D4
                // a second under the soprano, "the voice beginning with a strike there
                // doesn't sound right"): the other voice's previous note must ABUT its
                // attack, as the placing voice's must. Before, a voice whose last note
                // before a rest had the same pitch counted as prepared across the rest.
                bool uAbuts = u.IsFree
                    ? ContiguousWithPrev(u.FreeSlotOrFixed, col)
                    : col > 0 && _fixedPitch[u.FreeSlotOrFixed][col - 1] is not null;
                bool uPrepared = DissonanceRefusalRules.IsPrepared(u.AttacksHere, u.Prev, uAbuts, u.Pitch);
                if (!u.IsFree || st.Voices.IndexOf(u.FreeSlotOrFixed) < 0)
                {
                    // A fixed or committed voice: its next step is already
                    // written — the promise is checkable now. C60: only a
                    // PREPARED culprit may make it.
                    if (uPrepared && DissonanceRefusalRules.ResolvesDownByStep(struck, u.Next)) return true;
                    // At a SPANNED column (2026-08-04, the measure-52 build)
                    // the committed culprit cannot retroactively resolve — but
                    // the PLACING voice's own held tone can, the suspension
                    // shape: when dropping the candidate alone lands the
                    // aggregate under the limit, the placing voice takes the
                    // obligation itself. Attack columns keep the old
                    // winner-take-all reading exactly (every pre-span run is
                    // untouched); measured without this escape the spanned
                    // checks walled four-voice textures off entirely
                    // (sonority-fixed-unresolved 5k → 31k, zero seeds solved).
                    // C60: the tone taking the suspension role here is the
                    // placing voice's own — held at a spanned column, so
                    // prepared by construction — but the test is stated, not
                    // assumed.
                    if (allowSelfResolutionFallback && candidatePrepared)
                    {
                        var self = Pitches(pitchBuf);
                        double selfDrop = t - _sonority.TensionWithout(self, self.Length - 1);
                        _oracleCalls++;
                        if (t - selfDrop <= stableLimit)
                            return TakeObligation(st, st.Voices[local], col, candidatePitch,
                                ref created, out refusalReason);
                    }
                    if (!uPrepared && HeldToneTakesSuspension(st, local, col, candidatePitch, sounding, Pitches(pitchBuf),
                            stableLimit, culprit, ref created, out refusalReason))
                        return true;
                    if (!uPrepared)
                    { Count("sonority-unprepared"); refusalReason = "sonority-unprepared"; return false; }
                    Count("sonority-fixed-unresolved"); refusalReason = "sonority-fixed-unresolved"; return false;
                }
                if (!uPrepared && HeldToneTakesSuspension(st, local, col, candidatePitch, sounding, Pitches(pitchBuf),
                        stableLimit, culprit, ref created, out refusalReason))
                    return true;
                if (!uPrepared)
                { Count("sonority-unprepared"); refusalReason = "sonority-unprepared"; return false; }
                return TakeObligation(st, u.FreeSlotOrFixed, col, struck, ref created, out refusalReason);
            }
            if (!candidatePrepared && HeldToneTakesSuspension(st, local, col, candidatePitch, sounding, Pitches(pitchBuf),
                    stableLimit, culprit, ref created, out refusalReason))
                return true;
            if (!candidatePrepared)
            { Count("sonority-unprepared"); refusalReason = "sonority-unprepared"; return false; }
            return TakeObligation(st, st.Voices[local], col, struck, ref created, out refusalReason);
        }

        /// <summary>C101: at a semibreve onset, where the tone the attribution
        /// names was struck fresh and so cannot be a suspension, a HELD tone
        /// whose removal alone brings the vertical to the ceiling carries the
        /// dissonance as its suspension instead: the placing voice's own held
        /// tone or a held voice of this phase with its next note unwritten —
        /// bound to resolve down by step — or a voice whose next note is
        /// written and resolves so. True = accepted that way.</summary>
        private bool HeldToneTakesSuspension(PhaseState st, int local, int col, int candidatePitch,
            List<Other> sounding, ReadOnlySpan<int> pitches, double stableLimit, int culprit,
            ref Obligation? created, out string? refusalReason)
        {
            refusalReason = null;
            if (!OnSemibreveOnset(col)) return false;
            int slotOfLocal = st.Voices[local];
            // The vertical's elements: the partners in list order, then the
            // candidate at index sounding.Count (2026-11-04). The held mask
            // lives on the stack (2026-11-06).
            Span<bool> held = stackalloc bool[sounding.Count + 1];
            for (int k = 0; k <= sounding.Count; k++)
                held[k] = k < sounding.Count
                    ? sounding[k].Judge && !sounding[k].AttacksHere
                    : !_startsHere[slotOfLocal][col];
            while (true)
            {
                int k = DissonanceRefusalRules.HeldToneUnderCeiling(_sonority, pitches, held, stableLimit, culprit);
                _oracleCalls++;
                if (k < 0) return false;
                held[k] = false;
                bool accepted;
                if (k == sounding.Count)
                    accepted = TakeObligation(st, slotOfLocal, col, candidatePitch, ref created, out refusalReason);
                else
                {
                    var u = sounding[k];
                    if (u.IsFree && u.Next is null && st.Voices.IndexOf(u.FreeSlotOrFixed) >= 0)
                        accepted = TakeObligation(st, u.FreeSlotOrFixed, col, u.Pitch, ref created, out refusalReason);
                    else
                        accepted = DissonanceRefusalRules.ResolvesDownByStep(u.Pitch, u.Next);
                }
                if (accepted) { Count("sonority-held-suspension"); return true; }
            }
        }

        private bool TakeObligation(
            PhaseState st, int slot, int col, int struck,
            ref Obligation? created, out string? refusalReason)
        {
            refusalReason = null;
            // The resolution falls at the struck voice's OWN next note, and may
            // not cross a phrase seam (the given note ending a phrase is its
            // cadence). At 1:1 the next note is the next column, so testing
            // IsPhraseLast enforced that exactly; with per-voice grids and
            // entry rests a voice's next attack can stand in the NEXT phrase
            // even from a non-final column — an "obligation" resolving across
            // the general pause into an imitation entry, which restricted the
            // entry to two resolution pitches and cornered the search behind
            // it (measured 2026-08-04, the four-voice build). The due
            // column's own phrase is the correct test. C27 2a: for a dynamic
            // voice the due attack may sit in a not-yet-decided given note —
            // WHICH given it sits in is still determined (the next written
            // one), so its phrase is testable without the figure.
            // Ruling C188 tenth amendment: a note a cadence formula holds a minim into the
            // phrase's last bar falls inside that bar, at the voice's own next note; no
            // seam lies between the two, so the voice can be bound to it.
            bool resolvesInsideTheLastBar = HeldNoteFallsInsideTheLastBar(slot, col);
            if (!resolvesInsideTheLastBar && _columns[col].IsPhraseLast)
            { Count("sonority-boundary"); refusalReason = "sonority-boundary"; return false; }
            int due = NextStartOf(slot, col);
            if (resolvesInsideTheLastBar) { }
            else if (due < _columns.Length)
            {
                if (_columns[due].Phrase != _columns[col].Phrase)
                { Count("sonority-boundary"); refusalReason = "sonority-boundary"; return false; }
            }
            else if (!_dyn[slot])
            {
                // A static voice with no later attack: nothing can resolve.
                Count("sonority-boundary"); refusalReason = "sonority-boundary"; return false;
            }
            else
            {
                int nextWritten = -1;
                for (int g = _columns[col].GivenIndex + 1; g < _givenCount; g++)
                    if (!_givenRemoved[slot][g]) { nextWritten = g; break; }
                if (nextWritten < 0
                    || _firstColumnOfGiven[nextWritten] >= _columns.Length
                    || _columns[_firstColumnOfGiven[nextWritten]].Phrase != _columns[col].Phrase)
                { Count("sonority-boundary"); refusalReason = "sonority-boundary"; return false; }
            }
            // Conflict: an obligation already standing on this voice that
            // falls due at the SAME next attack (its AfterCol lies in the same
            // inter-attack gap) with a different struck pitch.
            foreach (var existing in st.Obligations.Values)
            {
                if (existing.FreeSlot != slot || existing.StruckPitch == struck) continue;
                int lo = Math.Min(existing.AfterCol, col), hi = Math.Max(existing.AfterCol, col);
                if (lo == hi || NextStartOf(slot, lo) > hi)
                { Count("obligation-conflict"); refusalReason = "obligation-conflict"; return false; }
            }
            created = new Obligation(slot, col, struck, st.Trail.Count);
            return true;
        }

        /// <summary>Pop the trail to the next decision that may be resumed:
        /// above the seam floor, under its visit cap, with untried candidates.
        /// A backjump target (an obligation's creator) pops straight through
        /// everything above it. Returns null when the phase is exhausted.</summary>
        private Decision? PopToResumable(PhaseState st, int backjumpDepth)
        {
            int floor = FloorOnset(st);
            while (st.Trail.Count > 0)
            {
                int depth = st.Trail.Count - 1;
                var d = st.Trail[depth];
                st.Trail.RemoveAt(depth);
                Undo(st, d);

                // A popped record that is not resumed goes back to the pool (2026-11-06).
                if (backjumpDepth >= 0 && depth > backjumpDepth) { ReturnDecision(d); continue; }
                backjumpDepth = -1;

                int local = st.Voices.IndexOf(d.Voice);
                // A popped decision with no untried candidates has EXHAUSTED
                // its list — the next arrival at this point enumerates a
                // doubled list (adaptive K; pitch decisions only — a figure
                // list is complete from the start).
                if (!d.IsFigureDecision && d.ChoiceIdx + 1 >= d.CandidateLimit)
                    st.Exhausts[local][d.Onset]++;
                if (d.Onset < floor) { st.FloorBlocked = true; ReturnDecision(d); continue; }
                int visits = d.IsFigureDecision
                    ? st.FigVisits[local][d.FigureGiven]
                    : st.Visits[local][d.Onset];
                if (visits >= _limits.MaxVisitsPerDecisionPoint)
                { st.VisitBlocked = true; ReturnDecision(d); continue; }
                if (d.ChoiceIdx + 1 < d.CandidateCount) return d;
                ReturnDecision(d);
            }
            return null;
        }

        private void Undo(PhaseState st, Decision d)
        {
            int local = st.Voices.IndexOf(d.Voice);
            if (d.CreatedObligations is { } obs)
                foreach (var ob in obs)
                    st.Obligations.Remove((ob.FreeSlot, ob.AfterCol));
            _phraseCosts[d.Phrase] -= d.CostDelta;

            if (d.IsFigureDecision)
            {
                // C27 2a: a figure decision undoes its marks, its resolved
                // pins, and re-opens the given note for deciding. No note was
                // placed, so the replay strip has nothing to retract; the
                // figure-context event keeps the model's stamps true (2b).
                _recorder?.Record(new FigureRetractedTraceEvent(
                    d.Voice, _req.FreeSlots[d.Voice].Name, d.FigureGiven,
                    d.Figures![d.ChoiceIdx].Shape.ToString()));
                UnwriteFigure(d.Voice, d.FigureGiven, d.FigureAttackCols!);
                if (d.NoteModeFigure) _noteMode![d.Voice][d.FigureGiven] = false;
                if (d.PinWrites is { } writes)
                    foreach (var (c, imitation) in writes)
                    {
                        if (imitation) _imitationPinnedPitch[d.Voice][c] = null;
                        else _pinnedPitch[d.Voice][c] = null;
                    }
                st.Frontier[local] = d.Onset;
                st.PendingFigureGiven[local] = d.FigureGiven;
                return;
            }

            if (d.Statement is { } moved) { PutOn(moved, d.StatementStoodAt); d.Statement = null; }
            st.Assignment[local][d.Onset] = null;
            st.Frontier[local] = d.Onset;
            st.PendingFigureGiven[local] = -1;
            if (d.NoteCrotchets > 0)
            {
                RevertNoteLength(d.Voice, d.Onset, d.Note);
                d.NoteCrotchets = 0;
            }
            _recorder?.Record(new NoteRetractedTraceEvent(
                d.Voice, _req.FreeSlots[d.Voice].Name, d.Onset,
                _columns[d.Onset].Start, d.Candidates[d.ChoiceIdx].Pitch & 0xFF));
        }

        /// <summary>The joint-rest floor (ruling C30, 2026-08-08; ruling C43
        /// first amendment, 2026-08-12, removed the count that used to bound
        /// this further): unwinding crosses CONTINUOUS seams freely, but a
        /// JOINT-REST seam (every voice rests across it — see the
        /// classification built in BuildGrid) is a hard stop: it is never
        /// crossed, because nothing behind it can be affected by, or affect,
        /// anything ahead of it (the verified logic behind C30). First onset
        /// of the nearest joint-rest-bounded phrase at or below the high
        /// water.</summary>
        private int FloorOnset(PhaseState st)
        {
            int phrase = _columns[st.HighWater].Phrase;
            while (phrase > 0 && !_jointRestBoundary[phrase])
                phrase--;
            for (int o = 0; o < _columns.Length; o++)
                if (_columns[o].Phrase >= phrase) return o;
            return 0;
        }

        /// <summary>Probe (2026-11-14, the silent frame's chant-passing rule):
        /// called with every dead end the search builds, its refusal counts
        /// and hot spot inside. Per thread; null in production.</summary>
        [ThreadStatic]
        internal static Action<JointVoiceSearchDeadEnd>? ProbeDeadEnd;

        private JointVoiceSearchDeadEnd BuildDeadEnd(
            PhaseState st, int slot, int onset, DeadEndCause cause, bool priorComposed)
        {
            var dead = new JointVoiceSearchDeadEnd(
                _req.FreeSlots[slot].Name, slot, onset, _columns[onset].Start,
                _columns[onset].Phrase,
                RequiresOuterRevision: priorComposed, cause, BuildDiagnostics(),
                DeepestOnsetReached: _deepestOnsetEver,
                DeepestPhraseReached: _deepestOnsetEver >= 0
                    ? _columns[_deepestOnsetEver].Phrase : -1,
                HotSpot: BuildHotSpot(st));
            ProbeDeadEnd?.Invoke(dead);
            return dead;
        }

        /// <summary>Test tap (the measuring program only, 2026-11-28): totals, over every
        /// search of a run, of the counts whose names begin "parallel-" or "hold-" (2026-11-28 experiment) or end
        /// "-abandoned". Null in production.</summary>
        internal static System.Collections.Concurrent.ConcurrentDictionary<string, long>? ProbeRefusalTotals;

        private void Count(string reason)
        {
            if (ProbeRefusalTotals is { } totals
                && (reason.StartsWith("parallel-", StringComparison.Ordinal) || reason.StartsWith("hold-", StringComparison.Ordinal)
                    || reason.EndsWith("-abandoned", StringComparison.Ordinal)))
                totals.AddOrUpdate(reason, 1, static (_, n) => n + 1);
            _refusals[reason] = _refusals.TryGetValue(reason, out var c) ? c + 1 : 1;
            if (_censusPhrase < 0) return;
            if (!_refusalsByPhrase.TryGetValue(_censusPhrase, out var byReason))
                _refusalsByPhrase[_censusPhrase] = byReason = new Dictionary<string, long>(StringComparer.Ordinal);
            byReason[reason] = byReason.TryGetValue(reason, out var pc) ? pc + 1 : 1;
        }

        /// <summary>C27 2a: whether a voice carries any figure decision — a
        /// written given note that is neither prescribed nor removed.</summary>
        private bool HasFreeFigures(int slot)
        {
            if (!_dyn[slot]) return false;
            for (int g = 0; g < _givenCount; g++)
                if (!_givenRemoved[slot][g] && !_figureForced[slot][g]) return true;
            return false;
        }

        /// <summary>SplitMix64 over (seed, salt, slot, onset, pitch) → [0,1).
        /// Pure and visit-history-free: the same tuple always jitters
        /// identically, so revisits cannot disturb earlier outcomes (seed
        /// determinism). The salt is 0 for the linear construction — identical
        /// to the pre-C9-31 jitter — and the attempt number for each
        /// interleaved rebuild, so every rebuild explores differently while
        /// staying a pure function of the request's seed.</summary>
        private double Jitter(int slot, int onset, int pitch)
        {
            unchecked
            {
                ulong z = (ulong)_req.Seed
                    + 0xD6E8FEB86659FD93UL * (ulong)_jitterSalt
                    // Ruling C151: the seed's increments since the first writing (0 = none).
                    + 0xA0761D6478BD642FUL * (ulong)_req.SeedIncrement
                    + 0x9E3779B97F4A7C15UL * (ulong)(slot + 1)
                    + 0xBF58476D1CE4E5B9UL * (ulong)(onset + 1)
                    + 0x94D049BB133111EBUL * (ulong)(pitch + 1);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (z >> 11) * (1.0 / (1UL << 53));
            }
        }
    }
}
