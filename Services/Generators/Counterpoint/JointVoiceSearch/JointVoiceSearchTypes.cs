using System;
using System.Linq;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // ─────────────────────────────────────────────────────────────────────────
    // The joint-voice-search engine's request/result shapes (RULINGS C9). The engine
    // composes every free voice against the FIXED voices plus every previously
    // composed voice (cumulative constraints, C9-4) with seam-bounded
    // intelligent backtracking (C9-6/10) — the engine MultiVoiceComposer's
    // header reserved the name for.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// A fixed (given) voice: primary constraint material (C9-1). The FIRST
    /// fixed voice is the rhythm-bearer — free voices write 1:1 against its
    /// onsets. <paramref name="JudgePairwise"/> is false for a placed drone
    /// (C9-27): it sounds in the whole-sonority measurement but is exempt from
    /// the pair-legality reference.
    /// <para><paramref name="Sounding"/> is false for the SILENT SCAFFOLD
    /// (rulings C17/C21 as amended by C23 — the structured-paraphrase
    /// treatment, where a composed voice in the chant's register sounds in
    /// the chant's place): the voice keeps every scaffold duty — the spans
    /// the free voices' rhythm grids are built on, the union columns, the
    /// phrase and cadence flags, the phrase-final tones, the note-end clamps
    /// — but it is heard by nothing: no pair judging, no sonority
    /// participation, no tessitura side gate, no register rank.</para>
    /// </summary>
    public sealed record FixedVoiceSpec(
        string Name,
        IReadOnlyList<VoiceEvent> Events,
        bool JudgePairwise,
        bool Sounding = true,
        // Ruling C124 second amendment (2026-11-08): the USER'S OWN NOTES standing in
        // a free voice's place where the user changed that voice by hand — heard
        // and judged like any given voice, but taking no register rank of its own
        // (the free voice it belongs to keeps its rank, so the soprano and the
        // bass stay the outer voices), and every attack of it is a column.
        bool UserNotes = false);

    /// <summary>One free voice to compose: identity, its register window, and
    /// the rhythm shape it writes against the given notes (C10-2/10). The
    /// defaults keep every caller that predates per-voice grids writing 1:1.
    /// <paramref name="FloridShapeChooser"/> is required only for
    /// <see cref="SpeciesLevel.Florid"/>, where ruling C10-11 makes the choice
    /// of chooser — Fux's named rules or the style's weight table — the
    /// difference between the two realization manners.</summary>
    public sealed record FreeVoiceSlotSpec(
        string Name,
        bool Above,
        int StackIndex,
        Ambitus Window,
        SpeciesLevel Species = SpeciesLevel.OneToOne,
        IFloridShapeChooser? FloridShapeChooser = null,
        // Ruling C207: how high the voice goes in each phrase of the piece (the top voice's
        // high points, TopVoiceHighPoints); null = no plan, its range alone.
        IReadOnlyList<int>? HighestByPhrase = null)
    {
        /// <summary>The highest pitch planned for the phrase; the range's own without a plan.</summary>
        public int HighestIn(int phrase) => HighestByPhrase is { } planned && phrase >= 0 && phrase < planned.Count
            ? Math.Min(planned[phrase], Window.Highest) : Window.Highest;

        /// <summary>The voice with its range ending at the phrase's planned height.</summary>
        public FreeVoiceSlotSpec In(int phrase) => HighestIn(phrase) == Window.Highest
            ? this : this with { Window = new Ambitus(Window.Lowest, HighestIn(phrase)) };
    }

    /// <summary>How the outer voices are constructed (rulings C10-3 and C10-12).</summary>
    public enum OuterVoiceConstruction
    {
        /// <summary>The soprano is written to the end, then the bass against
        /// it — the construction of ruling C9-3, and the only one before
        /// 2026-08-01. On failure the C9-31 rebuild ladder takes over.</summary>
        Linear,

        /// <summary>The user's own design (C10-3): the leader writes a window of
        /// three given notes, the follower fits its notes against that window,
        /// full success advances the leader, partial success makes the leader
        /// retract by the number of unsolved positions and re-propose. Used on
        /// its own — the measurement's other arm.</summary>
        WindowedNegotiation,

        /// <summary>RULING C10-12 as first ruled: linear first, the negotiation
        /// as the first fallback, the C9-31 interleaved rebuilds after it.
        /// PULLED FROM DEPLOYMENT by the C10-12 amendment (2026-08-02, "it was
        /// experimental. So, pull it out for the time being"): under florid
        /// material the negotiation rung consumed every step budget offered
        /// (0/20 solved at 250k, 1M and 4M steps) while the rebuilds behind it
        /// solved 20/20 in ~4,870 steps. Kept as an explicitly-requestable
        /// setting for the measurement tool and any future rework; nothing
        /// deploys it.</summary>
        LinearThenNegotiation,
    }

    /// <summary>What the leader varies when it re-proposes a failed window
    /// (ruling C10-8: NOT ruled — built as options, measured, winner becomes the
    /// default).</summary>
    public enum WindowReproposal
    {
        /// <summary>Vary the FIRST note of the window: the leader restarts the
        /// window, excluding the pitches it has already tried at that position.
        /// Classic chronological backtracking — it must exhaust the first note
        /// before it ever reconsiders a later one.</summary>
        VaryTheFirstNote,

        /// <summary>Vary the LAST note first: the leader resumes its search at
        /// the deepest note of the window and works backwards, keeping earlier
        /// notes while it can. Reaches a fix sooner when the fault was late in
        /// the window, at the cost of remembering what it has already
        /// proposed.</summary>
        VaryTheLastNoteFirst,
    }

    /// <summary>What happens when a window runs out of proposals (ruling C10-8:
    /// NOT ruled — an option to be measured).</summary>
    public enum WindowExhaustion
    {
        /// <summary>Fail the phrase and let the recovery ladder that already
        /// exists take over (interleaved rebuild, then a new seed per C9-14).
        /// Cheaper; may fail where the other option succeeds.</summary>
        FailThePhrase,

        /// <summary>Back the window up past its own start into material already
        /// accepted, bounded by the joint-rest floor (a seam every voice rests
        /// across is never crossed — ruling C30). More complete; more
        /// work.</summary>
        BackUpPastTheWindow,
    }

    /// <summary>Everything one engine run needs. Phrases are the form-leaf
    /// spans in time order — their boundaries are the SEAMS of C9-10.
    /// <para>The last three are the C10 windowed negotiation's settings; their
    /// defaults reproduce the pre-C10 engine exactly.</para></summary>
    public sealed record JointVoiceSearchRequest(
        IReadOnlyList<FixedVoiceSpec> FixedVoices,
        IReadOnlyList<FreeVoiceSlotSpec> FreeSlots,
        IReadOnlyList<(ulong Start, ulong End)> Phrases,
        ModeContext Mode,
        RuleWeights Weights,
        // The SeamBacktrackingLimit sat here (C9-10/24/29) until ruling C43's
        // first amendment (2026-08-12) removed the count: backtracking now
        // crosses CONTINUOUS phrase seams freely, stopped only by the
        // joint-rest floor (C30 — a seam every voice rests across is causally
        // sealed and never crossed).
        long Seed,
        // C10-12 AMENDED 2026-08-02: the negotiation rung is pulled from the
        // deployed ladder for the time being (florid measurement: the rung
        // solved 0/20 at every budget scale while consuming all of it; linear
        // with the C9-31 rebuilds behind it solved 20/20 at ~4,870 steps).
        // Linear still falls to the interleaved rebuilds on failure.
        OuterVoiceConstruction OuterConstruction = OuterVoiceConstruction.Linear,
        // MEASURED defaults (ruling C10-8, settled 2026-08-01 by
        // `Tools\CounterpointSweep policies`): cheapest of the four settings, on
        // the same solve set as every other — 40,626 steps against 44,091 /
        // 68,541 / 1,109,838, and fewer than half the linear construction's
        // oracle calls. Change these only by re-running that measurement.
        WindowReproposal Reproposal = WindowReproposal.VaryTheFirstNote,
        WindowExhaustion Exhaustion = WindowExhaustion.BackUpPastTheWindow,
        // Rulings C19/C20: the per-phrase cadence plans (pinned closing and
        // approach tones, prescribed cadential shapes, plan-owned ficta). Null
        // or empty = no planning — every pre-plan caller is byte-identical.
        IReadOnlyList<Cadences.CadencePlanEntry>? CadencePlans = null,
        // Ruling C20 (engine 8, Stage 1): the per-phrase points of imitation —
        // entry delays as removed opening slots, the soggetto head as pinned
        // tones on prescribed shapes, and under C20.5 the leader's
        // pre-statement in the phrase-breath measure. Null or empty = no
        // imitation — every pre-plan caller is byte-identical.
        IReadOnlyList<Imitation.ImitationPlanEntry>? ImitationPlans = null,
        // C25 Phase 2 (2026-08-06): the style's melodic-line profile, handed
        // to every CandidateContext so the ruleset and the treatment grammar
        // can price the bass's separate interval budget and ornament
        // scarcity. Null = no profile — byte-identical.
        MelodicProfile? MelodicProfile = null,
        // Ruling D109 (2026-08-06): the style's vertical-sonority profile.
        // The engine reads its three metric-class ceiling scales to gate the
        // stable-ceiling refusal by the attack's metric position (ISS-135(a)).
        // Null = no profile, and a profile whose scales are all 1.0 is the
        // flat ceiling exactly — both byte-identical.
        SonorityProfile? SonorityProfile = null,
        // Ruling C32 Phase B (2026-08-09): the piece's figure vocabulary. When
        // present, candidate ranking in the phrase BODY (after the entry zone,
        // before the cadence zone) discounts a florid candidate that continues
        // or completes a statement of a vocabulary figure — priced, never
        // forced: no gate is bypassed, only surviving candidates reorder.
        // Null = no vocabulary — every pre-C32 caller is byte-identical.
        Figures.FigureVocabulary? FigureVocabulary = null,
        // Ruling C34 item 1 (2026-08-09): the per-boundary seam plans —
        // planned cadence closes carried across the inter-phrase gap as
        // pinned bridge tones (the injected-gap-column machinery Form B
        // proved), and planned rests as removed opening slots in the
        // following phrase. Null or empty = no seam planning — every
        // pre-item-1 caller is byte-identical.
        IReadOnlyList<Texture.SeamPlanEntry>? SeamPlans = null,
        // Ruling C50 (2026-08-16): whether emission builds the full per-note
        // annotation record (NoteAnnotationRecord on each VoiceEvent). A
        // user-facing switch at the deployment seam; capture is emission-only
        // and changes no search decision, so both values solve identically —
        // false emits events whose Annotation is null, nothing else.
        bool CaptureAnnotations = true,
        // Ruling C204 thirtieth amendment (2026-12-31): the figures of a style's OWN cadence
        // formulas; null where the formulas are Palestrina's. Where it is given, the rules for the
        // chords of his formula cadences are not in force, and the notes held over an
        // arrival in the finished piece are held at the shares it names.
        Cadences.CadenceFormulaFitting? FormulaFitting = null,
        // Ruling C68 (2026-08-26): the fill-leap limit as a DIATONIC INTERVAL
        // ordinal (3 = a third, 5 = a fifth), measured on the request's mode
        // scale. Bounds the license a cadence pin grants an upper voice's
        // closing attack: within the limit the pinned arrival bypasses the
        // cadence-leap refusal (the C20.4 fill leap), beyond it the refusal
        // stands and the plan falls to the abandonment valve. The default is
        // the fifth C20.4 names.
        int FillLeapLimitInterval = 5,
        // Ruling C86 (2026-09-04, his choice among the ISS-220 remedies): the
        // plan/register reconciliation. Keys are phrase indices; each value is
        // a relieved FLOOR for the texture's DEEPEST below slot, applied to
        // that slot's candidate window throughout the phrase. Computed at
        // planning time, where the drawn closes and the derived windows first
        // meet: a close whose obligatory bottom tone (CloseOnFinal pins the
        // bottom voice to the close's own pitch class) sits edge-bound in the
        // bottom window gets downward approach room — never upward, which
        // would re-enter the paraphrase band the clearance shift vacated.
        // Null or empty = no reconciliation — byte-identical.
        IReadOnlyDictionary<int, int>? BottomFloorReliefByPhrase = null,
        // C85 Phase 3a (2026-09-04): the style's quick-motion run profile.
        // When present, three SOFT pitch costs engage at corpus-fitted
        // weights (his C85.3b) — a leap inside a run, a leap onto a run's
        // arrival tone, a direction change inside a run — priced from the
        // profile's shares, never gating. Null = no run pricing —
        // byte-identical.
        RunProfile? RunProfile = null,
        // Ruling C89 (2026-09-05): the plan's run-chain intents, mapped to
        // (slot, given note) where the plan and the texture met. Each is a
        // SOFT intent: the style chooser scales quick initiation there by
        // the profile's IntentInitiationScale times the intent's own Scale
        // (the D285 negotiation's strengthened retry raises Scale) — never
        // a hard constraint, and the background ladder runs unchanged
        // everywhere else (his 2c). Null or empty = no intents —
        // byte-identical.
        IReadOnlyList<RunIntentSpec>? RunIntents = null,
        // Ruling C94 (2026-10-26/27): the voices' mutable design goals,
        // priced in the candidate ranking, never pinned. Null or empty =
        // no designs — every pre-C94 caller is byte-identical.
        IReadOnlyList<Designs.VoiceDesignGoal>? VoiceDesigns = null,
        // Ruling C105 (2026-11-02): the planned suspension figures — the held
        // voice's rhythm prescribed (the sung preparation tied over, the
        // resolution on the weak half), the striker made to attack at the bar
        // line, the drawn dissonance and the step down required of the
        // pitches, each figure abandoned alone when its requirement keeps
        // failing. Null or empty = none — byte-identical.
        IReadOnlyList<Suspensions.SuspensionFigurePlan>? SuspensionFigures = null,
        // Ruling C109 (2026-11-03): per phrase, the voices that sing straight
        // through its close — at a close inside a point of imitation, every
        // voice without a role in its cadence plan (stating the soggetto, or
        // resting before its entry); at a point's last close, the voices still
        // stating its soggetto past it. For them the phrase-close rules — the
        // step arrival (C18.2), the close on the final (C14.2), the semitone
        // arrival, the cadential ficta, the close figures — do not apply.
        // Null = every phrase close binds every voice — byte-identical.
        IReadOnlyList<IReadOnlyCollection<int>>? VoicesSingingThroughClose = null,
        // Ruling C120 (2026-11-06, his "let's just scrap that rule" and "crossing
        // at Palestrina's rate is fine, desired"): true = a free voice may sound on
        // either side of the sounding cantus firmus, and in unison with it — the
        // side rule (C9-28) lifted, the crossed state priced by the voice's
        // position (SonorityProfile.CantusCrossingPrice*). Set where the voices
        // take their parts' compasses around a given chant (C119); false = the
        // side rule binds, as the windows stacked on the cantus assume.
        bool CantusSideFree = false,
        // Ruling C123 (2026-11-07, his "back up a measure or two, but I don't
        // want to have to restart the whole process"): the music kept from an
        // earlier run of the same piece — each kept voice's rhythm and pitches
        // before the given note named are written again exactly, and the search
        // works only after it. Null = nothing kept — byte-identical.
        KeptMusic? Kept = null,
        // Ruling C124 (2026-11-08, the amanuensis writes in stretches): the
        // given note the search STOPS at — every phase writes up to its first
        // column and no further; the result is a success whose voices end
        // there, for the user to approve before the search goes on. -1 =
        // the whole piece, as always.
        int WriteUntilGivenIndex = -1,
        // Ruling C124 second amendment (2026-11-08): per free slot, the given notes
        // where the USER'S OWN NOTES stand in its place (a FixedVoiceSpec with
        // UserNotes carries them): the slot rests there, whatever any plan or the
        // kept music says. Null or a null entry = none.
        IReadOnlyList<IReadOnlyCollection<int>?>? UserRestGiven = null,
        // Ruling C151 (2026-11-21, his "mark where a failure is, try new seeds until it
        // succeeds at that point"): the count of increments the seed has taken since the
        // piece's first writing, where an increment draws the notes anew and leaves the
        // plans as first drawn. It enters every weighed choice beside the seed, so an
        // incremented writing draws other notes while remaining a pure function of the
        // originating seed. 0 = the seed as given — byte-identical.
        int SeedIncrement = 0,
        // Ruling C156 fourth amendment (2026-11-25, an experiment on a switch): the
        // planned chordal blocks. Over a block's given notes every florid voice sings
        // the block's rhythm figure (prescribed, as a cadence shape is), and a tone
        // that keeps the sonority from being a complete major or minor triad pays
        // ChordalBlockTriadPrice in the candidate ranking. A block that meets a given
        // note another plan prescribes, pins or rests a voice at is dropped whole.
        // Null or empty = no blocks — byte-identical.
        IReadOnlyList<Texture.ChordalBlockPlan>? ChordalBlocks = null,
        double ChordalBlockTriadPrice = 0,
        // Ruling C169 (2026-12-04, an experiment on its own switch): how many of the
        // sounding given voices that stand as the user's notes (the melody standing in a
        // span of a score, the span's other staves) are counted among a block's voices
        // when its triad is judged complete. They are judged with every candidate, so
        // without the count a block's last generated voice is priced as if no voice were
        // still to come. 0 = not counted, as before — byte-identical.
        int ChordalBlockGivenVoices = 0,
        // 2026-11-28, an experiment on a switch (the style value "Written voices hold
        // through chant notes", Texture profile): on a given note shorter than a minim a
        // florid voice may hold the note it sounds there instead of striking a new one
        // (GivenNoteRhythm.HeldThrough), tried in the search's random order at Palestrina's
        // note lengths by place in the bar, and given up where the held note does not fit
        // the notes struck under it. False = never offered — byte-identical.
        bool HoldsThroughChantNotes = false,
        // Ruling C158 (2026-11-28): a note in parallel fifths, octaves or unisons is refused
        // outright (where the style's last-choice value is on), not put last; set under the
        // writing technique Note by note. False = the built policy, as before.
        bool ParallelPerfectRefusedOutright = false,
        // Ruling C158: in a piece of this many sounding voices or more, the two lowest voices'
        // parallel octaves and unisons are the last choice, not refused. 0 = never.
        int LowestTwoOctavesLicensedFromVoices = 0,
        // Ruling C160 (2026-11-30, an experiment on a switch: the style value "Outer voices
        // found together under note by note", Texture profile): under the writing technique
        // Note by note the two outer voices are written together from the first attempt, the
        // upper voice choosing first where both are due; before a phase of one or two voices
        // is written a table of completable notes is made for it (CompletableNoteTable), and
        // a voice is offered only the notes that leave the fewest crotchets where a voice of
        // the phase could have no note. False = neither — byte-identical.
        bool OuterVoicesFoundTogether = false,
        // Ruling C203: the voices generated first keep clear of every note of a soggetto another
        // voice is to state (ImitationProfile.SoggettoNotesKeptClear). False = as before.
        bool SoggettoNotesKeptClear = false,
        // C204 nineteenth amendment: the share of the statements that may begin at another interval than
        // a fourth, a fifth or an octave from the statement before (ImitationProfile.StatementsAtOtherIntervalsShare).
        double StatementsAtOtherIntervalsShare = 0.15,
        // C203 second amendment: a voice that cannot go on where nothing is planned for it rests until its
        // next statement after a few tries at the place (ImitationProfile.StuckVoiceRestsEarly). False = only
        // when the place has been tried as often as would have a statement given up.
        bool StuckVoiceRestsEarly = true,
        // Ruling C204 thirty-second amendment (2027-01-01): the pitch class each free voice's first note of the piece is to
        // stand on where it can be sung there, by slot; null (or a null for a voice) = none is sought.
        IReadOnlyList<int?>? FirstNotes = null);

    /// <summary>Ruling C123: one free voice's music as it stood at a dead end —
    /// its notes (the partial emission's, what the user saw) and the rhythm
    /// figure it took at each given note (null where it took none: a rest, or
    /// a given note it never reached).</summary>
    public sealed record KeptVoice(
        IReadOnlyList<VoiceEvent> Events,
        IReadOnlyList<GivenNoteRhythm?> Figures,
        // Ruling C124 first amendment (2026-11-08, his "any notes that are
        // altered by the user become fixed"): the starts of this voice's notes
        // the USER set by hand. Each is placed without judgment at its pitch
        // in Events, its given note's rhythm forced, wherever the continuation
        // starts — before or after the kept music's end. Null = none.
        IReadOnlyList<long>? FixedStarts = null,
        // Ruling C171 (2026-12-05): per given note, whether the voice wrote that bar NOTE BY
        // NOTE (the writing technique By length pitch together: each note's length chosen with
        // its pitch, no bar rhythm). Such a bar's Figures entry names no rhythm (it reads as
        // one note), so a continuation writes the bar note by note again, each kept note at
        // the length it has in Events. Null = no bar was so written — byte-identical.
        IReadOnlyList<bool>? NoteMode = null);

    /// <summary>Ruling C123: the music a run keeps — per free slot in the
    /// request's order, its kept voice (null = nothing kept for it) — at every
    /// given note before <see cref="BeforeGivenIndex"/> where the voice took a
    /// figure.</summary>
    public sealed record KeptMusic(
        IReadOnlyList<KeptVoice?> Voices,
        int BeforeGivenIndex,
        // Ruling C124 (2026-11-08): the kept music APPROVED by the user
        // stands whatever the plans drawn again or the relief steps would say
        // — a kept note there is placed without judgment, a kept rhythm wins
        // over an entry delay or a planned rest, a given note the kept voice
        // rested at stays a rest. Kept music after it (C123): every gate
        // still judges it, so a kept note the changed line no longer allows
        // ends the run where it stands. The approved music is everything
        // starting before this chronon (0 = nothing approved).
        long FixedBeforeChronons = 0);

    /// <summary>Ruling C123: what a caller hands back when the user accepts a
    /// change to the given line at a dead end — the dead end's kept voices, the
    /// start of the changed note (the composer backs up from there), and whether
    /// the run had already dropped its seam plans (the continuation stays on
    /// that relief step, or the kept music could not be written again).</summary>
    public sealed record ContinueAfterChange(
        IReadOnlyList<KeptVoice?> Voices,
        long ChangedNoteStart,
        bool SeamPlansDropped,
        // Ruling C124 (2026-11-08): how far past the changed note's bar the
        // search writes before it stops for the user's approval — the changed
        // bar and this many more. 0 = to the end of the piece (or the next hot
        // spot).
        int PreviewBars = 0,
        // C124: true = the C123 back-up ladder (start a bar before the changed
        // note, one more on a death near it). False = an APPROVAL: the music
        // before ChangedNoteStart is fixed, the search starts exactly there.
        bool BackUp = true,
        // C124: the start of the music the user has not approved yet — the back-up
        // ladder never reaches before it (0 = nothing approved). A change inside
        // approved music voids the approval from that note's bar.
        long ApprovedUntilChronons = 0,
        // Ruling C124 second amendment (2026-11-08): the composed voices the user
        // changed by hand — notes added in rests, notes removed, pitches or lengths
        // changed. Each given note a change touches is the user's for that voice:
        // the notes there stand as the user left them and the voice is written
        // around them. Null = none.
        IReadOnlyList<UserVoiceNotes>? UserNotes = null);

    /// <summary>Ruling C124 second amendment: one composed voice as the user left
    /// it in the score — its free slot, ALL its notes as the score shows them (ties
    /// merged), and the time spans the user changed (each note added, removed or
    /// altered, from its start to its end).</summary>
    /// <summary>Ruling C124 fourth amendment (2026-11-08): one note the user set by
    /// hand, judged against the style the piece is written in — the voice (the
    /// engine's name; "Cantus" for the given line), the note's start and pitch, and
    /// every rule of the style its pitch breaks there, by the search's own names
    /// (<see cref="FinishedScoreRuleCheck.Refusals"/>; empty = none broken).</summary>
    public sealed record UserNoteVerdict(string VoiceName, long Start, int Pitch, IReadOnlyList<string> Refusals);

    public sealed record UserVoiceNotes(
        int Slot,
        IReadOnlyList<VoiceEvent> ScoreEvents,
        IReadOnlyList<(long Start, long End)> ChangedSpans);

    /// <summary>Ruling C89: one planned run-chain segment as the engine
    /// receives it — the slot that should move quickly at the given note,
    /// with its chain identity for diagnostics and the annotation record.
    /// <see cref="Scale"/> multiplies the profile's IntentInitiationScale
    /// (1 = the plain intent; the D285 strengthened retry passes more).</summary>
    public sealed record RunIntentSpec(
        int Slot, int GivenIndex, int ChainId, int Ordinal, int ChainLength,
        double Scale = 1.0);

    /// <summary>
    /// Search bounds — COUNTS, never wall-clock (a timer would break seed
    /// determinism). Hitting any bound ends the run in a dead end at the same
    /// step for the same seed, never a hang.
    /// <para><see cref="MaxCandidatesPerDecision"/> is the FIRST-ARRIVAL list
    /// size; a decision point whose list has been exhausted enumerates a
    /// doubled list on each later arrival (C9-31 efficiency work, 2026-07-28)
    /// up to the full window, closing the truncation completeness hole.</para>
    /// <para><see cref="MaxPlacementsPerPhrase"/> is the real per-phrase work
    /// bound: the 2026-07-28 measurements showed 96–99% of a failing run's
    /// work lands inside its one failing phrase, so exceeding this count of
    /// placements within a single phrase fails the phase attempt early
    /// (PhraseWorkBudgetExhausted) instead of grinding to MaxSteps. The value
    /// sits above every placement count observed in the stored solved audits
    /// (largest measured ≈ 1,500 in one phrase).</para>
    /// <para><see cref="MaxOuterBuildAttempts"/> counts outer-voice
    /// constructions per run (C9-30/31): attempt 1 is the linear construction;
    /// each later attempt discards the outer voices and rebuilds them by
    /// interleaved construction under a varied jitter salt. An inner-phase
    /// failure also spends an attempt (automatic outer revision, C9-30).
    /// Ruling C10-12's windowed-negotiation rung sits BETWEEN the linear attempt
    /// and the rebuilds and is additional to this count, so a run that spends
    /// the whole ladder makes one more construction than this number.</para>
    /// </summary>
    /// <param name="MaxWindowProposals">How many times the leader may re-propose
    /// one window before the window is judged exhausted (C10-3/8). [DESIGNER] —
    /// a bound, not doctrine; the C10-8 sweep reports whether it ever binds.</param>
    public sealed record EngineLimits(
        int MaxCandidatesPerDecision = 12,
        int MaxVisitsPerDecisionPoint = 64,
        long MaxSteps = 250_000,
        int MaxPlacementsPerPhrase = 2_000,
        int MaxOuterBuildAttempts = 4,
        int MaxWindowProposals = 24,
        // C135 first amendment (2026-11-21, evening): MaxPlacementsPerPhrase is the
        // allowance of a phrase of up to this many bars; a longer phrase is allowed
        // that allowance times its length over this length (47 bars at 10: 4.7
        // times). The form planner draws phrase lengths from Palestrina's distances
        // between structural cadences (C112), whose tail reaches 62 semibreves, and
        // a flat allowance gave up every phrase over 30 bars (14 of 14 measured).
        // 0 = every phrase the same allowance (the state before the amendment).
        double PlacementsPerPhraseUpToBars = 10);

    /// <summary>What the search did — the Inspector line's raw material,
    /// including the span-cost accumulator ruling C9-16 defined whose budget
    /// value is not yet ruled (reported, not enforced).</summary>
    public sealed record SearchDiagnostics(
        long StepsUsed,
        long OracleCalls,
        int MaxSeamsCrossed,
        IReadOnlyList<double> PhraseCosts,
        IReadOnlyDictionary<string, long> RefusalCounts,
        // The per-phrase refusal census (ISS-220, his word 2026-09-04): the
        // same counts keyed by the phrase of the decision that provoked them,
        // so a report can say where the search LABORED rather than where its
        // backtracking exhausted. Null from any pre-census constructor.
        IReadOnlyDictionary<int, IReadOnlyDictionary<string, long>>? RefusalsByPhrase = null,
        // D508 tenth amendment (2026-12-22): for the piece's tree in the Navigator.
        VoicesAsComposed? Voices = null);

    /// <summary>How the search took the voices it generated (D508 tenth amendment,
    /// 2026-12-22): read by the record written on the piece's tree, and by nothing in the
    /// search.</summary>
    /// <param name="SlotsInTheOrderFinished">The free slots in the order the voices were
    /// finished, those found together in one group. A group thrown away and generated again
    /// stands only where it was last finished.</param>
    /// <param name="PlaceFromTheTopOfSlot">Each free slot's place among all the voices that
    /// sound, by the middle of its range: 0 is the top voice.</param>
    /// <param name="LowestPlace">The bottom voice's place.</param>
    public sealed record VoicesAsComposed(
        IReadOnlyList<IReadOnlyList<int>> SlotsInTheOrderFinished,
        IReadOnlyList<int> PlaceFromTheTopOfSlot,
        int LowestPlace);

    public abstract record JointVoiceSearchResult;

    /// <summary>One solved free voice, parallel to the request's FreeSlots.</summary>
    public sealed record SolvedVoice(
        FreeVoiceSlotSpec Slot,
        IReadOnlyList<VoiceEvent> Events,
        IReadOnlyList<RuleViolation> Violations);

    public sealed record JointVoiceSearchSuccess(
        IReadOnlyList<SolvedVoice> Voices,
        SearchDiagnostics Diagnostics,
        // Ruling C124 (2026-11-08): the voices with their rhythm figures, as a
        // dead end carries them (C123) — what a continuation after the user's
        // approval keeps. Null when the emission of them failed.
        IReadOnlyList<KeptVoice?>? KeptVoices = null,
        // C124: the given note the search stopped at (the request's
        // WriteUntilGivenIndex when it bound); -1 = the whole piece was written.
        int WrittenUntilGivenIndex = -1,
        // Ruling C203 first amendment: the request's points of imitation with the pitches their
        // statements were sung on, where the search moved one; null = all stand as planned.
        IReadOnlyList<Imitation.ImitationPlanEntry>? ImitationPlans = null) : JointVoiceSearchResult;

    public enum DeadEndCause
    {
        /// <summary>The phase unwound to its floor — the phase start or a
        /// joint-rest seam (C30: never crossed) — with no untried candidate
        /// left anywhere above it. Named SeamBacktrackingLimitExhausted until
        /// ruling C43's first amendment removed the count limit.</summary>
        SearchSpaceExhausted,
        StepBudgetExhausted,
        VisitCapExhausted,
        /// <summary>One phrase consumed more placements than
        /// EngineLimits.MaxPlacementsPerPhrase — the phase attempt is failed
        /// early so a rebuild can be tried (C9-31).</summary>
        PhraseWorkBudgetExhausted,
        /// <summary>The run's time allotment was spent and its owner declined
        /// to grant more (ruling C43 — the <see cref="SearchTimeGovernor"/>).
        /// The owner has already answered a question to reach this state, so
        /// no further choice dialog follows it.</summary>
        TimeAllotmentDeclined,
    }

    /// <summary>
    /// The search exhausted within its allowances (C9-14/26): where it died,
    /// for the message dialog. This is FINAL — the
    /// engine has already tried its automatic recoveries (interleaved outer
    /// rebuilds under varied jitter salts, C9-30/31) before returning it.
    /// <paramref name="RequiresOuterRevision"/> reports whether committed voices
    /// beyond the fixed ones existed when the last attempt died (diagnostic
    /// only; the C9-13 supervision gate was removed by C9-30).
    /// </summary>
    public sealed record JointVoiceSearchDeadEnd(
        string VoiceName,
        int SlotIndex,
        int OnsetIndex,
        long OnsetChronons,
        int PhraseIndex,
        bool RequiresOuterRevision,
        DeadEndCause Cause,
        SearchDiagnostics Diagnostics,
        // His ruling of 2026-08-30: what the LAST attempt had committed
        // when it died, so the deployment seam can assemble an incomplete
        // piece for him to look at. Voices the search never reached carry
        // no events - they appear as empty lanes, which is his ruling
        // too. Null when the failure came before the grid existed, or
        // when the emission itself failed; the dead ends own behaviour
        // never depends on it.
        IReadOnlyList<SolvedVoice>? PartialVoices = null,
        // ISS-220's message repair (his word 2026-09-04): OnsetIndex names
        // only where BACKTRACKING EXHAUSTED — it misled him once. These carry
        // the deepest onset any attempt ever placed, so the message can say
        // how far the search actually got. -1 = never tracked (a failure
        // before any placement).
        int DeepestOnsetReached = -1,
        int DeepestPhraseReached = -1,
        // The hot-spot advisor, stage S0 (2026-11-06, HOT_SPOT_ADVISOR_PLAN.md
        // §3.1-3.2): where the dying phase found NO placeable pitch most often,
        // and why. Null when the phase recorded no such arrival (a dead end by
        // the clock or the step budget before any).
        HotSpotAccount? HotSpot = null,
        // Ruling C123 (2026-11-07): the partial emission's voices with their
        // rhythm figures, per free slot — what a continuation keeps. Null when
        // the emission failed.
        IReadOnlyList<KeptVoice?>? KeptVoices = null,
        // Ruling C123: set by the composer — whether this run had dropped its
        // seam plans (the C34 relief step) when it died.
        bool SeamPlansDropped = false) : JointVoiceSearchResult;

    /// <summary>One refusal reason at the hot column, summed over every
    /// arrival there that found nothing to place: the gate, the voice whose
    /// tone it judged against (null = the voice's own line, a plan, or the
    /// whole sonority), whether that voice is FIXED (given material the engine
    /// may not change), how many pitch refusals it made, and which pitches.</summary>
    public sealed record HotSpotRefusal(
        string Reason, string? PartnerName, bool PartnerFixed, long Count,
        IReadOnlyList<int> Pitches);

    /// <summary>The hot-spot account (HOT_SPOT_ADVISOR_PLAN.md §3.1-3.2): the
    /// column where the dying phase's search arrived and found no placeable
    /// pitch most often — where it LABORED, which the dead end's own onset
    /// (where backtracking ran out) is not — with every refusal made there.
    /// The two other candidate places of the 2026-11-05 plan's §4.1 ride along
    /// for its Stage 0 measurement: the column whose decisions EXHAUSTED most
    /// often, and the deepest column any attempt placed.</summary>
    public sealed record HotSpotAccount(
        int Slot, string VoiceName, int Column, long StartChronons, long LengthChronons,
        int Phrase, int EmptyArrivals, int TotalEmptyArrivals,
        int ExhaustionPeakColumn, long ExhaustionPeakChronons, long DeepestChronons,
        IReadOnlyList<HotSpotRefusal> Refusals)
    {
        /// <summary>True when any refusal at the column was made against a
        /// fixed (given) voice's tone — the user's material, which the engine
        /// may not change (§3.4: such a hot spot is the user's).</summary>
        public bool InvolvesFixedVoice => Refusals.Any(r => r.PartnerFixed);

        /// <summary>The bar of the hot column, the app's 4/4 semibreve bars from 1.</summary>
        public long Bar => StartChronons / (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1;

        /// <summary>The crotchet beat of the hot column within its bar, from 1.</summary>
        public double Beat
        {
            get
            {
                long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                return (StartChronons % whole) / (double)(whole / 4) + 1;
            }
        }

        /// <summary>The note value at the hot column, in words ("a minim").</summary>
        public string ValueName => NoteValueName(LengthChronons);

        /// <summary>A refusal gate's key in plain words, for the advisor pane (the
        /// keys themselves are the engine's census names). Unknown keys come back
        /// as they are.</summary>
        public static string PlainReason(string key) => key switch
        {
            "pair-categorical" => "a dissonance against another voice that no device of the style licenses",
            "cantus-side" => "it would cross the cantus (a voice above it must stay above, a voice below must stay below)",
            "mode-ban" => "outside the mode",
            "melodic-ban" => "a forbidden melodic interval from the voice's own previous note",
            "sharpened-tone-leap" => "a leap to or from a sharpened note that the style does not use (only a third leads to one)",
            "two-leaps-one-way" => "two leaps in a row the same way that the style does not make",
            "chromatic-step" => "a chromatic semitone step in the voice's own line",
            "high-note-law" => "an upward leap from an accented crotchet",
            "piece-final" => "the bass must end on the final",
            "cadence-leap" => "an upper voice may not leap into its cadence note",
            "spanned-column" => "while it is held, the notes struck under it would clash with it",
            "sonority-unprepared" => "the chord it makes holds an unprepared dissonance",
            "sonority-unresolvable" => "the chord it makes holds a dissonance that cannot resolve",
            "sonority-fixed-unresolved" => "a dissonance against the given line would be left unresolved",
            "sonority-boundary" => "the chord it makes is not allowed at a phrase boundary",
            "tension-outlier" => "the chord it makes is far tenser than the style allows",
            "dissonance-overlong" => "it would stay dissonant longer than a minim",
            "strike-exit-unlicensed" => "a dissonance it makes could not be left properly",
            "heard-resolution-covered" => "a dissonance would be heard to resolve the wrong way, onto another voice arriving a step from it",
            "closing-on-held-tone" => "two voices would step from both sides onto the note a third voice is holding or striking again",
            "resolution-tone-sounding" => "it would sound the note a suspension resolves to while the suspension is still held",
            "major-minor-clash" => "it would make a note carry both its minor and its major third on a beat, or for longer than a crotchet",
            "suspension-figure" => "a planned suspension needs a different note here",
            "agent-on-resolution-tone" => "it would land in unison on a suspension's resolution",
            "obligation-restricted" => "an earlier dissonance obliges a particular note here",
            "future-pin-clash" => "it would clash with a note another voice is planned to sing (an imitation entry or a cadence)",
            "held-suspension" => "it would leave another voice's held suspension unresolvable",
            "no-rhythm-figure-fits" => "no rhythm the style allows fits here",
            "piece-end-unplanned-major-third" => "the plan gave this voice no major third in the last chord",
            _ => key,
        };

        /// <summary>The account in words, for the Inspector and the dead-end
        /// dialog. Bars are the app's 4/4 semibreve bars counted from the
        /// span's start; beats are crotchets.</summary>
        public string Describe(int maxReasons = 6)
        {
            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            long quarter = whole / 4;
            long bar = StartChronons / whole + 1;
            double beat = (StartChronons % whole) / (double)quarter + 1;
            var sb = new System.Text.StringBuilder();
            sb.Append($"{VoiceName} at bar {bar}, beat {beat:0.##} ({NoteValueName(LengthChronons)}), ")
              .Append($"phrase {Phrase + 1}: nothing could be placed there {EmptyArrivals} time")
              .Append(EmptyArrivals == 1 ? "" : "s")
              .Append($" (of {TotalEmptyArrivals} such arrivals in the phase).");
            // The mode ban is left out of the words: it refuses the pitches
            // outside the mode, which are never candidates anywhere (the
            // probes' phrase summaries leave it out for the same reason). It
            // stays in Refusals for the measurement.
            var shown = Refusals.Where(r => r.Reason != "mode-ban").ToList();
            if (shown.Count > 0)
            {
                sb.Append(" Refused there by: ");
                sb.Append(string.Join("; ", shown.Take(maxReasons).Select(r =>
                    $"{r.Reason}"
                    + (r.PartnerName is null ? "" : $" against {r.PartnerName}{(r.PartnerFixed ? " (given)" : "")}")
                    + $" {r.Count}× ({string.Join(" ", r.Pitches.Take(8).Select(PitchName))}"
                    + (r.Pitches.Count > 8 ? " …" : "") + ")")));
                if (shown.Count > maxReasons) sb.Append($"; and {shown.Count - maxReasons} more");
                sb.Append('.');
            }
            sb.Append(InvolvesFixedVoice
                ? " A given voice's tone is among the obstacles."
                : " No given voice's tone is among the obstacles: they are the engine's own voices and rules.");
            return sb.ToString();
        }

        private static readonly string[] Names =
            { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };

        /// <summary>A MIDI pitch by name and octave (60 = C4).</summary>
        public static string PitchName(int midi)
            => midi < 0 ? "-" : $"{Names[((midi % 12) + 12) % 12]}{midi / 12 - 1}";

        private static string NoteValueName(long chronons)
        {
            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            if (chronons == whole * 2) return "a breve";
            if (chronons == whole) return "a semibreve";
            if (chronons == whole * 3 / 2) return "a dotted semibreve";
            if (chronons == whole / 2) return "a minim";
            if (chronons == whole * 3 / 4) return "a dotted minim";
            if (chronons == whole / 4) return "a crotchet";
            if (chronons == whole / 8) return "a quaver";
            return $"{chronons * 4.0 / whole:0.##} crotchets";
        }
    }

    /// <summary>Carries a dead end up through the blackboard host to the
    /// deployment seam, where the reject (new seed, A2 pattern) and the ruled
    /// message dialog are produced.</summary>
    public sealed class CounterpointDeadEndException : Exception
    {
        public JointVoiceSearchDeadEnd DeadEnd { get; }
        /// <summary>His ruling of 2026-08-30: the incomplete piece the
        /// studio shows on a dead end, or null when none could be built.
        /// MultiVoicePiece lives in Composing, which this namespace does
        /// not reference, so it rides as object and the deployment seam
        /// casts it back.</summary>
        public object? PartialPiece { get; }

        /// <summary>The hot-spot advisor, step 1 of the Notation work
        /// (2026-11-06): the change to the given line the engine suggests at this
        /// dead end, put to the user AFTER the run (the Notation window's advisor
        /// pane) when no handler asked during it. Null when none was found or one
        /// was already declined.</summary>
        public CantusToneSuggestion? Suggestion { get; init; }

        public CounterpointDeadEndException(
            JointVoiceSearchDeadEnd deadEnd, object? partialPiece = null)
            : base(BuildMessage(deadEnd))
        {
            DeadEnd = deadEnd;
            PartialPiece = partialPiece;
        }

        /// <summary>ISS-220's message repair (his word 2026-09-04). The old
        /// message named only the onset where backtracking exhausted, which is
        /// usually onset 1 and misled him once. The message now separates the
        /// three facts: where backtracking exhausted, how deep any attempt
        /// actually reached, and which phrase the refusal census says the
        /// search labored at.</summary>
        private static string BuildMessage(JointVoiceSearchDeadEnd d)
        {
            string msg = $"Dead end ({d.Cause}): backtracking exhausted at "
                       + $"{d.VoiceName}, onset {d.OnsetIndex + 1} (phrase {d.PhraseIndex + 1}).";
            if (d.DeepestOnsetReached > d.OnsetIndex)
                msg += $" The search had reached onset {d.DeepestOnsetReached + 1} "
                     + $"(phrase {d.DeepestPhraseReached + 1}) before retreating.";
            var byPhrase = d.Diagnostics?.RefusalsByPhrase;
            if (byPhrase is { Count: > 0 })
            {
                long total = byPhrase.Sum(p => p.Value.Sum(r => r.Value));
                var hot = byPhrase.OrderByDescending(p => p.Value.Sum(r => r.Value)).First();
                long hotTotal = hot.Value.Sum(r => r.Value);
                if (total > 0 && hotTotal > 0)
                {
                    var top = hot.Value.OrderByDescending(r => r.Value).Take(2).ToList();
                    msg += $" Refusals concentrated at phrase {hot.Key + 1} "
                         + $"({100 * hotTotal / total}% — "
                         + string.Join(", ", top.Select(r => $"{r.Key} {r.Value:N0}")) + ").";
                }
            }
            return msg;
        }
    }
}
