using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The pure counterpoint engine: a weighted constraint solver driven by a
    // swappable IIdiomRuleset.
    //
    // PURITY INVARIANT (MANDATORY_READING §7, design §4.3):
    //   • No UI references, no blackboard references.
    //   • Chronons only for timing. Ticks/480/PPQ never enter here.
    //   • Deterministic given a seed.
    //   • Unit-testable in isolation.
    //
    // The engine's note currency is VoiceEvent — a tiny pure record (option A),
    // deliberately decoupled from ZyNote / the node pool / measures. Mapping
    // to and from MelodyAsset / ZyNote is the blackboard host's job (Stage 2),
    // not the engine's.
    //
    // STAGE 1 BEHAVIOUR: a deterministic, weighted note-against-note (1:1) solver
    // for the two-voice case (one Given + one Free). For each onset it scores
    // every candidate free-voice pitch within ambitus by summing the idiom's
    // graded penalties (vertical consonance, motion vs. the previous pair,
    // melodic step, mode-membership) and picks the lowest; ties broken
    // deterministically by a seeded RNG. Boundary/cadence rules are forced at the
    // first/last onsets. Every non-zero penalty incurred is recorded as a
    // RuleViolation. Still pure: no UI, no blackboard, no asset I/O, chronons only.
    // Species beyond 1:1, extra voices, and Case 2 remain out of scope (Stage 5).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// A single note in the engine's pure domain. Timing is in CHRONONS
    /// (composition mode); <see cref="Pitch"/> is a MIDI pitch number. This type
    /// is intentionally independent of ZyNote so the engine stays pure and
    /// unit-testable; conversion to/from ZyNote happens at the blackboard host.
    /// <para>Since D124 the event also CARRIES the note's role record and
    /// provenance pair from the process that wrote it to the assembler, which
    /// copies them onto the ZyNote. Both default to their none states, so every
    /// existing three-argument construction is unchanged — an untagged event —
    /// and value equality over untagged events is what it always was.</para>
    /// </summary>
    public readonly record struct VoiceEvent(
        long StartChronons, long LengthChronons, int Pitch,
        Zylafaun.Models.NoteRoleRecord Role = default,
        Zylafaun.Models.NoteProvenance Provenance = default,
        // C50 (2026-08-16): the full annotation record rides the event from
        // the engine to the assembler like the role pair above. Null — the
        // default, so every existing construction is unchanged — means no
        // record (capture off, or a process that writes none).
        Zylafaun.Models.NoteAnnotationRecord? Annotation = null);

    /// <summary>
    /// The given (pinned) voice handed to the engine: its notes, in chronons,
    /// already read from an asset by the host. The engine never reads the asset.
    /// </summary>
    public record GivenVoice(IReadOnlyList<VoiceEvent> Notes);

    /// <summary>
    /// Per-rule slider values (decision #5). A high weight makes a rule
    /// effectively hard; a low weight relaxes it. The keys are the rule ids in
    /// <see cref="ModalRuleKeys"/>. A rule whose key is absent uses
    /// <see cref="DefaultWeight"/>; <see cref="WeightFor"/> centralises the lookup
    /// so the ruleset and the engine read weights identically.
    /// </summary>
    public record RuleWeights(IReadOnlyDictionary<string, double> Weights, IReadOnlySet<string>? Refused = null)
    {
        /// <summary>Weight applied when a rule id is not present in the bag.</summary>
        public const double DefaultWeight = 1.0;

        /// <summary>Ruling C115 (2026-11-04): whether the style REFUSES this
        /// licence outright — the device is not for sale at any price. A
        /// licence's price has a ceiling (the treatment grammar refuses any
        /// charge whose base reaches 1.0 before the slider is applied), so a
        /// style whose share of a device lies below what the dearest price
        /// reaches names the device here instead; the set comes from the
        /// style preset (<c>StyleSettingsPreset.RefusedDevices</c>), never
        /// from the shared baseline bag. Null or empty = nothing refused.</summary>
        public bool Refuses(string ruleId) => Refused is not null && Refused.Contains(ruleId);

        /// <summary>An empty bag — every rule falls back to <see cref="DefaultWeight"/>.</summary>
        public static RuleWeights None { get; } =
            new(new Dictionary<string, double>());

        /// <summary>
        /// "All rules hard" — every key in the modal catalogue set to a high
        /// weight. Used by the §6 max-hardness test cases.
        /// </summary>
        public static RuleWeights AllMax(double weight = 100.0) =>
            new(ModalRuleKeys.All.ToDictionary(k => k, _ => weight));

        /// <summary>Weight for a rule id, or <see cref="DefaultWeight"/> if unset.</summary>
        public double WeightFor(string ruleId) =>
            Weights.TryGetValue(ruleId, out var w) ? w : DefaultWeight;

        /// <summary>Whether the bag names this rule id explicitly. The
        /// style-valued rules (<see cref="ModalRuleKeys.ExplicitlyValuedOnly"/>)
        /// charge only when this is true, so bags that predate them — every
        /// saved agent and stored audit — keep their exact output.</summary>
        public bool HasExplicitWeight(string ruleId) => Weights.ContainsKey(ruleId);

        /// <summary>Returns a copy with one rule id overridden to <paramref name="weight"/>.</summary>
        public RuleWeights With(string ruleId, double weight)
        {
            var next = new Dictionary<string, double>(Weights) { [ruleId] = weight };
            return new RuleWeights(next, Refused);
        }
    }

    /// <summary>
    /// The single, already-resolved mode context the engine receives (§6B). The
    /// blackboard resolves (a) given-voice identity vs (b) contextual fit and
    /// publishes the winner; the engine never reads the asset or the board.
    /// </summary>
    /// <param name="Finalis">The modal final, as a MIDI pitch number.</param>
    /// <param name="PitchClasses">
    /// Pitch classes (0..11) that belong to the mode. A candidate pitch outside
    /// this set is "out of mode" (penalised unless ficta is allowed). Empty means
    /// "unconstrained" — every pitch class is in the mode.
    /// </param>
    /// <param name="AllowFicta">
    /// When true, the leading tone / accidental at a cadence is not penalised as
    /// out-of-mode (musica ficta). When false, strict diatonic membership applies.
    /// </param>
    public readonly record struct ModeContext(
        int Finalis,
        System.Collections.Immutable.ImmutableArray<int> PitchClasses,
        bool AllowFicta = true,
        // Ruling C16/C18.4 (2026-08-03): the mode's re-inflected tone pairs —
        // two admitted forms of ONE letter (B-flat beside B) — each stored as
        // the LOWER pitch class of its (pc, pc+1) pair. The engine refuses a
        // direct melodic step inside a pair and prices the cross-relation.
        // Default (empty) declares no pairs — every older construction is
        // byte-identical.
        System.Collections.Immutable.ImmutableArray<int> InflectionPairLows = default)
    {
        /// <summary>True when <paramref name="midiPitch"/>'s pitch class is in the mode (or the mode is unconstrained).</summary>
        public bool IsInMode(int midiPitch)
        {
            if (PitchClasses.IsDefaultOrEmpty) return true;
            int pc = ((midiPitch % 12) + 12) % 12;
            return PitchClasses.Contains(pc);
        }

        /// <summary>
        /// Ruling C170 (2026-12-04; measured the same day in Palestrina's 361 four-voice
        /// movements on the untransposed finals, the six modes: the note a semitone below E
        /// never rises to E, 0 times; where it sounds at all it is an E flat). True where
        /// the mode holds a tone of its own a semitone ABOVE <paramref name="closingPitch"/>
        /// and none a semitone below it (E with F, B with C where the collection is the
        /// white keys): a close on such a tone is made by the semitone from above, and the
        /// voice coming from below sings the whole tone (D to E), never a raised leading
        /// tone (D sharp). A tone that is only the flat form of a degree held in two forms
        /// (B flat beside B) does not count as the tone above, so A keeps its G sharp.
        /// False for an unconstrained mode.
        /// </summary>
        public bool TakesNoRaisedLeadingTone(int closingPitch)
        {
            if (PitchClasses.IsDefaultOrEmpty) return false;
            int above = (((closingPitch + 1) % 12) + 12) % 12, below = (((closingPitch - 1) % 12) + 12) % 12;
            if (!PitchClasses.Contains(above) || PitchClasses.Contains(below)) return false;
            return InflectionPairLows.IsDefaultOrEmpty || !InflectionPairLows.Contains(above);
        }
    }

    /// <summary>
    /// One entry in the per-rule violation report (§6 / §6A). Stage 0 never emits
    /// any; the type exists so the call shape and tests are stable.
    /// </summary>
    public readonly record struct RuleViolation(string RuleId, int AtIndex, string Detail);

    /// <summary>
    /// The engine's result: the solved free-voice notes (chronons) plus a
    /// per-rule violation report so tests can assert on counts and the UI can
    /// later surface "why."
    /// </summary>
    public record GenerationOutcome(
        IReadOnlyList<VoiceEvent> FreeVoice,
        IReadOnlyList<RuleViolation> Violations);

    /// <summary>
    /// The pure contrapuntal engine: a deterministic, weighted note-against-note
    /// solver. Stage 1 solves a single free voice 1:1 against a given cantus
    /// firmus under a modal idiom.
    /// </summary>
    public sealed class ContrapuntalEngine
    {
        /// <summary>
        /// Solve for the free voice against the given voice under an idiom and
        /// per-rule hardness, deterministically for a fixed <paramref name="seed"/>.
        /// </summary>
        /// <remarks>
        /// STAGE 1: two-voice, 1:1. Picks each free-voice pitch by minimising the
        /// idiom's summed graded penalties within the free voice's ambitus; ties
        /// are broken deterministically using <paramref name="seed"/>. Boundary
        /// and cadence rules are forced at the first and last onsets. Every
        /// non-zero penalty incurred is reported as a <see cref="RuleViolation"/>.
        /// </remarks>
        public GenerationOutcome Solve(
            GivenVoice given,
            TextureTopology topology,
            IIdiomRuleset idiom,
            RuleWeights hardness,
            ModeContext mode,
            long seed)
        {
            var violations = new List<RuleViolation>();
            var cf = given.Notes;
            if (cf.Count == 0)
                return new GenerationOutcome(new List<VoiceEvent>(), violations);

            // Locate the single Free voice and its ambitus. Stage 1 is two-voice
            // (one Given + one Free); the rest of the topology is for later stages.
            var freeNode = topology.Voices.FirstOrDefault(v => v.Kind == VoiceKind.Free);
            // FirstOrDefault on a record returns null when absent; fall back to a
            // wide ambitus from the idiom so the engine is still usable bare.
            Ambitus ambitus = freeNode is not null
                ? freeNode.Range
                : idiom.AmbitusFor(VoiceKind.Free, mode);

            // Is the free voice above or below the given line? Decide once from the
            // first CF note vs. the ambitus centre, so motion judgements get a
            // consistent lower/upper ordering.
            int ambitusCentre = (ambitus.Lowest + ambitus.Highest) / 2;
            bool freeIsUpper = ambitusCentre >= cf[0].Pitch;

            var rng = new System.Random(unchecked((int)seed));
            var result = new List<VoiceEvent>(cf.Count);
            int? prevFreePitch = null;
            int? prevPrevFreePitch = null; // treatment grammar: device identification looks two back

            int? prevCfPitch = null;
            for (int i = 0; i < cf.Count; i++)
            {
                var cfNote = cf[i];
                var baseCtx = new CandidateContext(
                    CfPitch: cfNote.Pitch,
                    CandidatePitch: 0, // filled per candidate below
                    PrevCfPitch: prevCfPitch,
                    PrevFreePitch: prevFreePitch,
                    FreeIsUpper: freeIsUpper,
                    IsFirst: i == 0,
                    IsLast: i == cf.Count - 1,
                    IsPenultimate: i == cf.Count - 2,
                    Mode: mode,
                    // 1:1 note-against-note: every onset is metrically strong,
                    // and every dissonance license is refused — first species
                    // has all verticals consonant (ISS-127 fix (a), D70).
                    IsStrongPosition: true,
                    PrevPrevFreePitch: prevPrevFreePitch,
                    NextCfPitch: i + 1 < cf.Count ? cf[i + 1].Pitch : null,
                    IsFirstSpecies: true,
                    // Cadence-role fields (C18.1/C18.2): two-voice writing, so
                    // the free voice is the bottom register exactly when it
                    // sits below the given line; the span is one phrase whose
                    // closing tone is the given voice's last note.
                    FreeIsBottomRegister: !freeIsUpper,
                    PhraseFinalPitch: cf[^1].Pitch);

                int bestPitch = ChooseFreePitch(
                    baseCtx, ambitus, idiom, hardness, rng,
                    out var incurred, atIndex: i);

                violations.AddRange(incurred);
                // Ruling C15/C18.3: a given note whose length plus trailing
                // rest complete exactly one semibreve is a breath-articulated
                // semibreve — the free voice sounds through the breath. Any
                // other rest stays structural silence the free voice must not
                // swallow.
                long freeLength = cfNote.LengthChronons;
                if (i + 1 < cf.Count)
                {
                    long gap = cf[i + 1].StartChronons
                        - (cfNote.StartChronons + cfNote.LengthChronons);
                    long semibreve = checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                    if (gap > 0 && cfNote.LengthChronons + gap == semibreve)
                        freeLength = semibreve;
                }
                result.Add(new VoiceEvent(cfNote.StartChronons, freeLength, bestPitch));
                prevPrevFreePitch = prevFreePitch;
                prevFreePitch = bestPitch;
                prevCfPitch = cfNote.Pitch;
            }

            return new GenerationOutcome(result, violations);
        }

        /// <summary>
        /// Ask the idiom to score every candidate pitch in the ambitus and return
        /// the lowest-penalty one. The violations the idiom attributed to the
        /// winner are returned via <paramref name="incurred"/>, with their onset
        /// index stamped in.
        /// </summary>
        private static int ChooseFreePitch(
            CandidateContext baseCtx, Ambitus ambitus,
            IIdiomRuleset idiom, RuleWeights weights,
            System.Random rng, out List<RuleViolation> incurred, int atIndex)
        {
            double bestScore = double.PositiveInfinity;
            int bestPitch = ambitus.Lowest;
            IReadOnlyList<RuleViolation> bestViolations = System.Array.Empty<RuleViolation>();
            // Tiny deterministic jitter so equal-score candidates resolve the same
            // way for a given seed without biasing toward the lowest pitch.
            const double tieBreak = 1e-6;

            for (int candidate = ambitus.Lowest; candidate <= ambitus.Highest; candidate++)
            {
                var ctx = baseCtx with { CandidatePitch = candidate };
                var assessment = idiom.Score(in ctx, weights);

                double jittered = assessment.TotalPenalty + rng.NextDouble() * tieBreak;
                if (jittered < bestScore)
                {
                    bestScore = jittered;
                    bestPitch = candidate;
                    bestViolations = assessment.Violations;
                }
            }

            // Stamp the onset index onto each violation (the idiom doesn't know it).
            incurred = new List<RuleViolation>(bestViolations.Count);
            foreach (var v in bestViolations)
                incurred.Add(v with { AtIndex = atIndex });
            return bestPitch;
        }
    }
}
