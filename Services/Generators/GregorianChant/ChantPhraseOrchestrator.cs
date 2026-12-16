using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Outcome of a single <see cref="ChantPhraseOrchestrator.ProjectPhrase"/> call.
/// Carries the number of words that produced output plus the post-phrase
/// scalar obligation state (continuity_and_obligation_model.md §0) accumulated
/// across the phrase's words. The obligation state uses the
/// <see cref="Obligation.ObligationState"/> apparatus — distinct from the
/// degree-rule <see cref="Modal.ObligationState"/> threaded into the picker.
/// </summary>
public readonly record struct PhraseProjectionResult(
    int Produced,
    Obligation.ObligationState FinalObligation,
    int FinalLeapDebt = 0);

/// <summary>
/// Orchestrates word-level projection across a phrase, managing the lifecycle
/// of <see cref="ObligationState"/> so that each <see cref="ChantWordProjector"/>
/// receives cumulative phrase context during generation.
///
/// <para><b>Usage pattern:</b> The projection layer collects the word-level
/// <see cref="ChantWordProjector"/> nodes for a phrase, then calls
/// <see cref="ProjectPhrase"/>. The orchestrator creates a phrase-scoped
/// <see cref="ObligationState"/>, wires it into each projector, calls
/// <see cref="Projector.Project"/>, and advances the state with the
/// accepted degrees.</para>
///
/// <para>When a <see cref="ChantSectionObligationState"/> is provided, it receives the
/// completed phrase's state via <see cref="ChantSectionObligationState.CompletePhrase"/>
/// for cross-phrase obligation tracking.</para>
/// </summary>
public static class ChantPhraseOrchestrator
{
    // Per-run dedup for the "missing cell coverage" diagnostic. The same modal
    // coverage gap (e.g. "Mode 1, Preparatio→Tenor") recurs in every phrase, so
    // each distinct reason is logged once per generation run rather than once per
    // phrase. ChantMelodyGenerator calls ResetCellGapLog at the start of each run.
    [ThreadStatic]
    private static HashSet<string>? _loggedCellGaps;

    /// <summary>
    /// Clears the per-run "missing cell" dedup set so each distinct coverage gap
    /// is surfaced once. Call at the start of a generation run.
    /// </summary>
    public static void ResetCellGapLog() => _loggedCellGaps = null;

    /// <summary>
    /// Projects all word-level projectors in a phrase, threading obligation
    /// state through each word sequentially.
    /// </summary>
    /// <param name="words">
    /// The word-level projectors in phrase order. Each must have its configuration
    /// properties (Mode, SegmentKind, Texture, etc.) already set.
    /// </param>
    /// <param name="mode">Chant mode (1–8) for the phrase.</param>
    /// <param name="chantSectionState">
    /// Optional chant-section-level state for cross-phrase obligation tracking.
    /// When provided, the phrase state is linked to it and the chant section is
    /// advanced after phrase completion.
    /// </param>
    /// <param name="cancellationToken">Cancellation token for long-running operations.</param>
    /// <param name="cellPlanner">
    /// Optional planner for the cell layer. Defaults to a fresh
    /// <see cref="CellPlacementPlanner"/> bound to
    /// <see cref="CellCatalogProvider.Default"/>. Tests pass an explicit instance
    /// constructed against a controlled <see cref="CellResolver"/>.
    /// </param>
    /// <param name="cellRng">
    /// Optional <see cref="Random"/> for deterministic cell selection. Defaults to a
    /// fresh, time-seeded instance. Per-phrase locality: this rng drives only the
    /// cell-resolver pre-pass; word-internal generators use their own
    /// <see cref="ChantWordProjector.Rng"/>.
    /// </param>
    /// <param name="initialObligation">
    /// Optional starting <see cref="Obligation.ObligationState"/> for the phrase
    /// (continuity_and_obligation_model.md §0 — the scalar close/link pressure
    /// model). Used to thread obligation across phrase boundaries; defaults to
    /// <see cref="Obligation.ObligationState.Zero"/>. The returned
    /// <see cref="PhraseProjectionResult.FinalObligation"/> can be passed to the
    /// next phrase to model continuity across the boundary. Distinct from
    /// <see cref="Modal.ObligationState"/> threaded into the picker.
    /// </param>
    /// <param name="isUnitFinalPhrase">
    /// True when this phrase is the last phrase of its chant unit. D277: a
    /// cadence-less unit-final Cauda then closes ON the finalis (its declared
    /// exit in both phrase-type registries) instead of taking the medial
    /// tenor/mediant landing.
    /// </param>
    /// <returns>
    /// A <see cref="PhraseProjectionResult"/> carrying the number of words that
    /// produced output and the post-phrase scalar obligation state.
    /// </returns>
    public static PhraseProjectionResult ProjectPhrase(
        IReadOnlyList<ChantWordProjector> words,
        int mode,
        ChantSectionObligationState? chantSectionState = null,
        CancellationToken cancellationToken = default,
        CellPlacementPlanner? cellPlanner = null,
        Random? cellRng = null,
        Obligation.ObligationState? initialObligation = null,
        int initialLeapDebt = 0,
        bool isUnitFinalPhrase = false,
        MelodicSegmentKind? nextPhraseFirstKind = null)
    {
        if (words.Count == 0)
            return new PhraseProjectionResult(
                0, initialObligation ?? Obligation.ObligationState.Zero, initialLeapDebt);

        var contract = ModalContract.Get(mode);
        var phraseState = new Modal.ObligationState(contract, words.Count, chantSectionState);

        // Scalar obligation tracking (continuity_and_obligation_model.md §0).
        // Accumulates close/link pressure across the phrase's words by applying
        // each word's PhraseComponentDefinition (gen/dis vector) after the
        // word projects. Threaded into each ChantWordProjector so the engine
        // can use it as a soft bias signal (Tier 2). The final value is
        // returned so the caller can thread it across phrase boundaries.
        var obligationState = initialObligation ?? Obligation.ObligationState.Zero;

        // ── Preparatio role correctness (FUNC-PREP-02 / ISS-074) ────────────
        // A Preparatio leads INTO a cadence; one with no closure word after it in
        // the phrase has nothing to prepare. Reclassify it to Mediatio so it
        // cadences medially instead of dangling as a stranded pre-cadential
        // descent. MUST run before the Mediatio promotion pass below so the
        // flipped word competes there as the strong medial candidate it now is.
        PreparationRoleResolver.ResolveStrandedPreparations(words);

        // ── Mediatio promotion pass ─────────────────────────────────────────
        // Per the cadential-event spec, a phrase contains 0..n
        // InternalCadentialEvents but at most ONE Mediatio (the principal
        // medial articulation) and at most ONE Terminatio (the final
        // resolution). The promotion service scans every cadence-shaped word
        // in this phrase, selects the strongest medial candidate, and demotes
        // the rest to InternalCadentialEvent. Running BEFORE the cell pre-pass
        // is critical: the cell layer gates on CadentialRole so only the
        // promoted Mediatio / Terminatio receive cells; demoted candidates
        // stay on the normal realization pathway with softer behavior.
        var mediatioPromoter = new MediatioPromotionService();
        mediatioPromoter.PromoteMediatio(words);

        // ── Cell-layer pre-pass ─────────────────────────────────────────────
        // Cells are the source of truth for the slots they cover. Plan them
        // BEFORE generating any upstream material so the projector for each
        // cell-bearing word can short-circuit to the authored cell, and so
        // the immediately-preceding word can be anchored to the cell's join
        // pitch (Convention A — abutting handoff). Missing slots are logged
        // here for now; Step 5 will materialize them as ZyAMArtifacts.
        //
        // Role gate: only structural cadential roles (Mediatio, Terminatio)
        // receive cells. Demoted InternalCadentialEvent words — including a
        // second Mediatio in the same phrase that lost the promotion contest
        // — fall through to their normal centonize / corpus / stochastic
        // pathway. Without this gate the planner would resolve a cell for
        // every Mediatio-kind word and violate the at-most-one-Mediatio
        // spec invariant.
        var planner = cellPlanner ?? new CellPlacementPlanner();
        // Never fall back to an UNSEEDED Random: that silently breaks generation
        // determinism (the cadential-cell variant would be chosen differently each
        // process — the β=1.0 intermittent-tritone bug). Production callers always pass
        // a seeded cellRng; the mode-keyed fallback keeps the rare cellRng-less caller
        // (some unit tests) deterministic as well.
        var rng = cellRng ?? new Random(mode);
        var placements = new CellPlacement?[words.Count];
        for (int i = 0; i < words.Count; i++)
        {
            if (words[i].CadentialRole != CadentialEventRole.Mediatio
                && words[i].CadentialRole != CadentialEventRole.Terminatio)
                continue;

            // Role-aware mapping (2026-06-10, asset "Analysis 03"): the promoted
            // role outranks the kind, so a Preparatio that won the Mediatio
            // promotion requests the covered (Mediatio, Tenor) slot instead of
            // the catalog-empty (Preparatio, Tenor) one — without this, the
            // phrase's principal medial articulation had no cell, no anchor,
            // and free-walked into the E–D–E oscillation the user flagged.
            var slot = MelodicSegmentToCellSlot.TryMap(
                words[i].SegmentKind, mode, words[i].CadentialRole);
            if (slot is null)
                continue;

            var placement = planner.Plan(slot, rng);
            placements[i] = placement;

            if (placement.Outcome == CellPlacementOutcome.Missing)
            {
                // Step 4-a contract: surface the missing slot as a diagnostic
                // event only. The projector still runs its normal realization
                // pathway so the phrase remains musically complete; Step 5 will
                // attach a ZyAMArtifact to the surface event stream. The same gap
                // recurs every phrase, so log each distinct reason once per run.
                var reason = placement.MissingReason ?? "(unspecified)";
                var seen = _loggedCellGaps ??= new HashSet<string>(StringComparer.Ordinal);
                if (seen.Add(reason))
                {
                    TraceLogger.LogInspectorEvent(
                        "CellPlanner",
                        $"Missing cell coverage: {reason} (further occurrences this run suppressed).");
                }
            }
        }

        // Does this phrase carry ANY structural cadential role after promotion?
        // When it does, the cell layer (and its join anchoring) owns closure.
        // When it does not — e.g. a [Tenor, Cauda] phrase has no cadence-shaped
        // word at all — nothing anywhere constrains where the phrase lands, and
        // its last word free-walks onto arbitrary degrees (asset "Analysis 03":
        // phrase-final Caudas landing on degree 1). See the medial-closure
        // fallback in the loop below.
        bool phraseHasCadentialRole = false;
        for (int i = 0; i < words.Count; i++)
        {
            if (words[i].CadentialRole is CadentialEventRole.Mediatio
                or CadentialEventRole.Terminatio)
            {
                phraseHasCadentialRole = true;
                break;
            }
        }

        int produced = 0;

        // Phrase-scoped: the previous-tail signal is cleared at every phrase
        // boundary by virtue of being a local. Across phrases the orchestrator
        // is the authority that decides nothing carries over; across words
        // within a phrase it threads the immediately-previous word's last
        // degree so the centonization picker can score join smoothness.
        // Words that produce no output do not advance the tail (no signal is
        // better than a stale one).
        int? previousTailDegree = null;

        // Companion to previousTailDegree: the signed leap DEBT outstanding at the
        // previous word's tail (sign = direction, magnitude = contrary conjunct
        // degrees still owed; fifth → 3, fourth → 1). Threading it lets the next
        // word's walker refuse to continue an under-compensated leap with
        // same-direction disjunct motion or another leap across the join (e.g. a
        // final→tenor fifth answered by a rising third — or a second fifth — in the
        // following word). SEEDED with debt carried in from the PREVIOUS phrase
        // (ISS-060): a leap landing on a phrase's last note was formerly never
        // answered, because the debt reset at every phrase boundary (the
        // orchestrator is per-phrase). The caller threads FinalLeapDebt across the
        // unit's phrases, so a phrase-final fifth is now compensated at the next
        // phrase's opening (m23 / m34–35). Resets per unit (a fresh chant).
        int previousTailLeapDebt = initialLeapDebt;

        // Companion to previousTailDegree, same phrase-scoped lifecycle: the
        // lowest degree (the contour VALLEY) of the previous word's output.
        // Threading it lets the next word's walker refuse a FRAMED tritone
        // (ISS-057) — an arch apex a tritone above the valley that launched its
        // ascent — when that valley lies in the prior word (asset "2-4" mm. 11–12:
        // a valley E in the Tenor word, the next Termination word peaking on B♭).
        // The whole prior-word minimum is the simplest "recent low" proxy; reset
        // per phrase by virtue of being a local. No-output words do not advance it.
        int? previousContourLowDegree = null;

        // D502: every note the phrase has sounded so far, in order (phrase-scoped: a new
        // phrase starts an oscillation's count again).
        var soundedInPhrase = new List<int>();

        for (int i = 0; i < words.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var cwd = words[i];
            cwd.ObligationState = phraseState;
            cwd.PreviousTailDegree = previousTailDegree;
            cwd.PreviousTailLeapDebt = previousTailLeapDebt;
            cwd.PreviousContourLowDegree = previousContourLowDegree;
            cwd.ScalarObligationAtStart = obligationState;

            // Hand the projector its pre-planned cell, if any. ChantWordProjector
            // honors a Resolved placement by short-circuiting its centonize /
            // corpus / stochastic pathway and emitting the cell's authored
            // pitches verbatim (Convention A). Missing placements are passed
            // through unchanged: the projector ignores them and runs its
            // normal pathway, while the diagnostic was already logged above.
            cwd.PlannedCellPlacement = placements[i];

            // Forward lookahead: peek at words[i+1]'s per-kind preferred
            // opening anchor and resolve it to a concrete degree against the
            // modal contract. The picker uses this as a soft target for word
            // i's closing degree when no stronger end anchor is set.
            //
            // Phrase-locality: the orchestrator is the authority on scope.
            // The hint is left null for the last word of the phrase and is
            // never carried across phrase boundaries (each ProjectPhrase call
            // resets the local previousTailDegree, and the lookahead simply
            // does not exist past words.Count - 1). The next word's anchor
            // is derived from per-kind metadata only — never from a
            // speculative projection of the next word, and never from
            // CantusFunctionalKind labels (which are unreliable per stage 6).
            int? nextWordOpeningHint = null;
            if (i + 1 < words.Count)
            {
                var nextBehavior = MelodicSegmentBehaviorRegistry.ForKind(words[i + 1].SegmentKind);
                nextWordOpeningHint = MelodicAnchorResolver.Resolve(
                    nextBehavior.PreferredOpeningAnchor,
                    contract,
                    previousTailDegree);

                // Preparatio lead-in (ISS-074 follow-up): a Preparatio's whole job is
                // to lead into whatever comes next, so it gets a KIND-aware target
                // even when the next kind publishes no opening anchor. This closes the
                // Termination blind spot — terminal kinds resolve to null above, so a
                // Preparatio before a Termination (the canonical pairing) previously
                // had no lead-in signal and free-walked. Scoped to Preparatio; every
                // other kind keeps the per-kind opening hint untouched.
                if (cwd.SegmentKind == MelodicSegmentKind.Preparatio
                    && PreparationLeadInResolver.Resolve(words[i + 1].SegmentKind, contract) is int leadIn)
                {
                    nextWordOpeningHint = leadIn;
                }
            }
            cwd.NextWordOpeningHint = nextWordOpeningHint;

            // Cell-layer anchor override: when the next word is a Resolved
            // cell, its first authored pitch is the soft adjacency target the
            // upstream phrase must land near. Cells outrank the per-kind
            // PreferredOpeningAnchor heuristic, so we set EndAnchorDegree
            // explicitly here. When the next word's placement is Missing or
            // null, leave whatever the caller (or default) configured on
            // EndAnchorDegree intact.
            //
            // D532 (2026-11-19): a WALKED word is no longer steered so — it ends on its own
            // drawn last note, and the cadence word's walked notes (or the seam rule) make the
            // join; the Walker's "Steer to the cadence figure" brings the steering back. A word
            // the word-morphology profile makes is steered as before (not measured without it).
            if (i + 1 < words.Count
                && (Stochastic.WalkerParameters.Current.WordEndings.SteerToCadenceFigure
                    || cwd.ProfileRequestFor is not null)
                && placements[i + 1] is { Outcome: CellPlacementOutcome.Resolved, JoinFinalRelative: int joinDegree })
            {
                cwd.EndAnchorDegree = joinDegree;
            }

            // D532: the kind of the word after this one, for its last-note draw — the next word
            // of the phrase, or for the phrase's last word the next phrase's first word.
            cwd.NextWordKind = i + 1 < words.Count ? words[i + 1].SegmentKind : nextPhraseFirstKind;

            // Walker parity for the Preparatio lead-in (ISS-074 follow-up): the cento
            // path reads NextWordOpeningHint above, but the stochastic walker leads
            // toward EndAnchorDegree (a JOIN target it lands ADJACENT to — exactly a
            // Preparatio's "hand off poised, don't land" semantics). Mirror the lead-in
            // onto EndAnchorDegree when no stronger anchor (a resolved cell, a caller
            // override) already claims it, so a walker-realized Preparatio leads to the
            // same target as a cento-realized one. NOT a medial landing — leaving
            // EndAnchorIsMedialLanding false keeps the walker from snapping ONTO it.
            if (cwd.SegmentKind == MelodicSegmentKind.Preparatio
                && cwd.EndAnchorDegree is null
                && nextWordOpeningHint is int prepTarget)
            {
                cwd.EndAnchorDegree = prepTarget;
            }

            // D532 (2026-11-19): the medial-closure fallback of 2026-06-10 — which landed the
            // last word of a phrase with no cadential role on the tenor or the mediant — is
            // RETIRED. Phrases now end on an ordinary word as the corpus's mostly do (on the
            // final 29.4% of the time, the reciting tone 16.1%), and that word keeps its own
            // drawn last note. What stays of the block is D277:
            // D277 (2026-09-03): a unit-final Cauda closes ON the finalis. Both phrase-type
            // registries declare the Cauda's exit as Finalis. The finalis anchor flows through
            // the whole landing-contract chain (picker gate, corpus filter, walker re-walks,
            // snap) via LicitLandingDegrees. Landing contract, not a join target: the engine
            // snaps the realized last note onto it when locally legal.
            if (i == words.Count - 1
                && isUnitFinalPhrase && cwd.SegmentKind == MelodicSegmentKind.Cauda
                && !phraseHasCadentialRole
                && cwd.EndAnchorDegree is null
                && MelodicSegmentBehaviorRegistry.ForKind(cwd.SegmentKind).PreferredClosingAnchor
                    == MelodicAnchor.None)
            {
                cwd.EndAnchorDegree = contract.FinalisDegree;
                cwd.EndAnchorIsMedialLanding = true;
            }

            // D502: the notes this phrase has sounded so far, for the oscillation limit.
            cwd.PrecedingSoundedDegrees = soundedInPhrase.ToArray();
            cwd.Project(cancellationToken);
            if (cwd.Output is { } sounded && !sounded.Degrees.IsDefaultOrEmpty)
                soundedInPhrase.AddRange(Grammar.AlternationLimit.Sounding(sounded.Degrees, sounded.RepercussionCounts));

            // Advance phrase state with the accepted degrees.
            // Scalar-obligation update: when the word produced output, apply
            // its PhraseComponentDefinition (derived from MelodicSegmentKind via
            // the existing mapper) to evolve the close/link pressure for the
            // next word. No-output words leave obligation unchanged — same
            // policy as the previousTailDegree update.
            if (cwd.Output is { } output && !output.Degrees.IsDefaultOrEmpty)
            {
                // Residual medial-landing escape (2026-07-11, ISS-106): every
                // realization path now enforces the landing contract (picker
                // gate, authored acceptance, walker re-walks) — but a
                // formula-memory replay bypasses realization, and the walker's
                // enforcement is bounded. Surface whatever still slips through;
                // never deform output here.
                if (cwd.EndAnchorIsMedialLanding && cwd.EndAnchorDegree is int landingAnchor)
                {
                    var (licitPrimary, licitSecondary) =
                        DefaultMelodicSegmentBehavior.LicitLandingDegrees(landingAnchor, contract);
                    if (output.Degrees[^1] != licitPrimary && output.Degrees[^1] != licitSecondary)
                    {
                        TraceLogger.LogInspectorEvent(
                            "MedialClosure",
                            $"Escape kept: {cwd.SegmentKind} closes on degree {output.Degrees[^1]} " +
                            $"(licit: {licitPrimary}{(licitSecondary is int s ? $" / {s}" : "")}, mode {mode}).");
                    }
                }

                phraseState.Advance(output.Degrees);
                previousTailDegree = output.Degrees[^1];
                // Seed the replay with the debt carried INTO this word so
                // multi-word chains stay coherent (a word that merely defers an
                // inherited obligation passes it on rather than resetting it).
                previousTailLeapDebt = Stochastic.StochasticWordGenerator
                    .PendingLeapDebt(output.Degrees, contract.TenorDegree, previousTailLeapDebt);
                // Carry the prior word's contour valley so the next word's walker
                // can judge its first apex against it (ISS-057, cross-word frame).
                previousContourLowDegree = output.Degrees.Min();
                produced++;

                var phraseComponent = MelodicSegmentToPhraseComponent.Map(cwd.SegmentKind);
                obligationState = PhraseComponentDefinition.ForKind(phraseComponent).Apply(obligationState);
            }
        }

        // Merge phrase results into chant-section state
        chantSectionState?.CompletePhrase(phraseState);

        // Return the leap-debt outstanding at the phrase's tail so the caller can
        // carry it into the next phrase (ISS-060): a leap on the last word is no
        // longer dropped at the boundary, it is answered by the next phrase opening.
        return new PhraseProjectionResult(produced, obligationState, previousTailLeapDebt);
    }
}
