using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Contrafactum;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Pure-function core of chant word projection.
/// Takes a frozen <see cref="ChantWordProjectionRequest"/> and returns a
/// <see cref="ChantSchematic"/>, or <c>null</c> when the realization pathway
/// produces no output.  Contains no mutable state.
/// </summary>
public static class ChantWordProjectionEngine
{
    /// <summary>
    /// Projects one word's pitch-degree schematic from the given request.
    /// Returns <c>null</c> when no degrees are produced (e.g. empty fragment picker).
    /// </summary>
    public static ChantSchematic? Project(ChantWordProjectionRequest req)
    {
        var made = ProjectWord(req);
        // D462 fourth amendment: with the suite's words made with their syllables, a word whose
        // notes were fixed before any syllable is given its marks, laid on its finished notes.
        if (made is { Degrees.IsDefaultOrEmpty: false } && req.Syllables is { } model)
            made = WithSyllablesLaidOn(made, req, model, null);
        // D294 hundredth amendment: inside an antiphon whose range was drawn, every word made
        // counts toward how often its highest note has been sounded.
        if (made is { Degrees.IsDefault: false })
            Structure.Morphology.Profile.AntiphonRangeScope.Current?.Count(made.Degrees);
        return made;
    }

    /// <summary>
    /// D462 fourth amendment: <paramref name="made"/> with its syllable marks and accent laid on
    /// its notes by the syllable model (<see cref="Structure.Morphology.Profile.SyllabicWordFill.LayOn"/>),
    /// when none of its notes is yet marked as beginning a syllable — a word the profile made
    /// with its syllables, or a stored word already laid, is returned as it is. The plans are
    /// those of the word's kind and note count; a stored word keeps the syllables it is stored
    /// with (<paramref name="syllableSizes"/>) and draws its accent only. A word no plan can lie
    /// on keeps its marks.
    /// </summary>
    private static ChantSchematic WithSyllablesLaidOn(ChantSchematic made, ChantWordProjectionRequest req,
        Structure.Morphology.Profile.WordSyllableModel model, ImmutableArray<int>? syllableSizes)
    {
        var flags = made.NoteFlags;
        if (flags.IsDefaultOrEmpty || flags.Length != made.Degrees.Length
            || flags.Any(f => (f & ChantNoteFlags.StartOfSyllable) != 0))
            return made;
        string row = req.SegmentKind.ToString();
        var plans = syllableSizes is { IsDefaultOrEmpty: false } sizes
            ? model.AccentsFor(row, sizes.Length)
            : model.PlansFor(row, made.Degrees.Length, req.Rng);
        var laid = Structure.Morphology.Profile.SyllabicWordFill.LayOn(
            made.Degrees, model, plans, req.Rng, syllableSizes is { IsDefaultOrEmpty: false } s ? s : null);
        return laid is { } l ? made with { NoteFlags = WithSyllables(flags, l.Fill.Begins, l.Plan) } : made;
    }

    private static ChantSchematic? ProjectWord(ChantWordProjectionRequest req)
    {
        // D374, D375: a word the Realization Vector sends to the Centonization end is drawn
        // whole from the word store, ahead of the profile and the cell layer. When no stored
        // word fits (or the kind has no stored counterpart) the word is made as at the
        // Stochastic end — by the profile or the walker, as the Profile / Walker button says.
        // With the retired quotation switch on (D288; only older tests turn it on) the old
        // centonization machinery keeps the Centonize hint, as before.
        if (req.Hint == RealizationHint.Centonize && !CorpusQuotationPolicy.QuotationEnabled)
        {
            var stored = TryDrawFromWordStore(req);
            if (stored is not null)
                return stored;
            req = req with { Hint = RealizationHint.Stochastic };
        }

        // D294 ninety-fifth amendment: a word the suite's profile makes is made from it
        // first — its cadence figure, its shape and its fill are the profile's, so the cell
        // layer and the walker below do not act on it. A word the profile cannot make
        // falls through to them, and the fall is logged.
        if (req.Profile is { } profileRequest)
        {
            var word = Structure.Morphology.Profile.ProfileWordGenerator.Generate(
                profileRequest with
                {
                    PreviousNote = req.PreviousTailDegree ?? req.ProfileEntryPreviousNote,
                    MoveBefore = req.PreviousTailMove,
                    // D512 first amendment: a word opening a phrase is joined to the note before it
                    // by the word-to-word table too (the phrase's first word is the one handed the
                    // previous phrase's last note; the antiphon's first word has none).
                    JoinFromCorpus = req.JoinFromCorpus
                        || (Structure.Morphology.Profile.WordRegisterOptions.Current.JoinAcrossPhraseStarts
                            && req.PreviousTailDegree is null && req.ProfileEntryPreviousNote is not null),
                    NextWordKind = req.NextWordKind,
                    // D512 second amendment: a word opening a phrase knows the kind of the word
                    // before it, so it is joined as the antiphons join after that kind of cadence.
                    OpensPhraseAfter = Structure.Morphology.Profile.WordRegisterOptions.Current.JoinAfterCadenceWords
                        && req.PreviousTailDegree is null && req.ProfileEntryPreviousNote is not null
                            ? req.ProfileEntryPreviousKind : null,
                },
                req.Rng);
            if (word is not null)
                return ProjectFromProfile(word, req);
            Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("WordProfile",
                $"{profileRequest.Tables.Kind} in mode {req.Mode} could not be made from the profile; the walker made it.");
        }

        // Cell-layer: when the orchestrator pre-planned a resolved cell, the
        // authored cell pitches are the terminal notes, but they act as a
        // landing target — the approach from the tenor must still be generated
        // and concatenated in front of them.
        //
        // TargetDegreeCount interpretation: when the caller explicitly sized
        // the word (TargetDegreeCount > cellLength), the approach uses the
        // remainder. When TargetDegreeCount is auto/unset (the studio's
        // production path passes 0) or smaller than the cell, fall back to a
        // sensible default approach length so the cadence has audible
        // approach material rather than just the cell pitches alone. Without
        // this fallback the studio's words were emitting only the cell, which
        // is the bug the cell-approach work was meant to fix.
        const int DefaultCellApproachDegreeCount = 3;
        if (req.PlannedCellPlacement is { Outcome: CellPlacementOutcome.Resolved } placement
            && !placement.FinalRelativePitches.IsDefaultOrEmpty)
        {
            int cellLength = placement.FinalRelativePitches.Length;
            int approachCount = req.TargetDegreeCount > cellLength
                ? req.TargetDegreeCount - cellLength
                : DefaultCellApproachDegreeCount;

            // D529 (2026-11-19): a closing word (Termination) takes its WHOLE note count from
            // the corpus's closing words of its mode and place (Grammar.ClosingWordNoteCounts),
            // where it had a three-note approach in front of every cell (5.69 notes on
            // average against the corpus's 4.09, none of one or two notes against a third).
            // The cell is the set's longest variant that fits the drawn count; the approach
            // takes what is left, and none is walked when nothing is left. A draw of one note
            // is the cell's last note alone (the final).
            // D530 (2026-11-19): a medial cadence word (Mediatio) is made the same way from the
            // corpus's medial cadence words of its mode (Grammar.MedialCadenceWordNoteCounts);
            // a draw of one note is the cell's last note alone (the reciting tone).
            var walkerNow = Stochastic.WalkerParameters.Current;

            // D529 FIRST AMENDMENT (2026-11-21): the closing word is drawn from the corpus's
            // closing words of its mode and place that follow the note the word before ends on
            // (Grammar.ClosingWordsByNoteBefore). A word of one to three notes is the corpus's
            // word as written (the cadence figure is not used, and no ornament is inserted),
            // unless the seam rule or the hard grammar would refuse it; a longer word gives the
            // note count and the first note: the walk starts on that note and the cadence figure
            // follows, as D529 makes the word. Where the corpus has fewer than twenty such words,
            // or the word would be refused, the word is made as D529 makes it.
            int? drawnFirstNote = null;
            int? drawnByNoteBefore = null;
            if (req.SegmentKind == MelodicSegmentKind.Termination
                && walkerNow.ClosingWords.NoteCountFromCorpus && walkerNow.ClosingWords.DrawnByTheNoteBefore
                && Grammar.ClosingWordsByNoteBefore.Draw(req.Mode, req.EndsUnit,
                    req.PreviousTailDegree ?? req.ProfileEntryPreviousNote, req.Rng) is { } corpusWord)
            {
                if (corpusWord.WrittenNotes is { } written)
                {
                    ImmutableArray<int> asWritten = [.. written];
                    var afterSeamRule = DefaultMelodicSegmentBehavior.ClampOpeningLeapAfterFinalisLanding(
                        req.PreviousTailDegree, req.PreviousTailLeapDebt, asWritten, ModalContract.Get(req.Mode));
                    if (afterSeamRule.SequenceEqual(asWritten) && !CellWordViolatesHardGrammar(req, asWritten))
                        return ProjectCorpusClosingWord(asWritten, req);
                }
                else
                {
                    drawnByNoteBefore = corpusWord.NoteCount;
                    drawnFirstNote = corpusWord.FirstNote;
                }
            }

            int? drawnCount =
                drawnByNoteBefore is int byNoteBefore ? byNoteBefore
                : req.SegmentKind == MelodicSegmentKind.Termination && walkerNow.ClosingWords.NoteCountFromCorpus
                    ? Grammar.ClosingWordNoteCounts.Draw(req.Mode, req.EndsUnit, req.Rng)
                : req.SegmentKind == MelodicSegmentKind.Mediatio && walkerNow.MedialCadenceWords.NoteCountFromCorpus
                    ? Grammar.MedialCadenceWordNoteCounts.Draw(req.Mode, req.Rng)
                : null;
            if (drawnCount is int drawnTotal)
            {
                if (cellLength > drawnTotal && !placement.SetVariants.IsDefaultOrEmpty)
                {
                    SyllableCell? best = null;
                    foreach (var variant in placement.SetVariants)
                    {
                        if (variant is null || variant.FinalRelative.IsDefaultOrEmpty) continue;
                        int variantLength = variant.FinalRelative.Length;
                        if (best is null) { best = variant; continue; }
                        int bestLength = best.FinalRelative.Length;
                        bool better = variantLength <= drawnTotal
                            ? bestLength > drawnTotal || variantLength > bestLength
                            : bestLength > drawnTotal && variantLength < bestLength;
                        if (better) best = variant;
                    }
                    if (best is not null && best.FinalRelative.Length < cellLength)
                        placement = CellPlacement.FromResolved(placement.Request, best, placement.SetVariants);
                }
                cellLength = placement.FinalRelativePitches.Length;
                if (drawnTotal == 1 && cellLength > 1)
                {
                    // The one note must be the cell's last note where it stands. When the
                    // previous word ended too far from it (more than a fifth, or a tritone),
                    // the seam rule would move it — so the word is the shortest cell instead,
                    // whose FIRST note takes the move and whose last note stays.
                    ImmutableArray<int> lastNoteAlone = [placement.FinalRelativePitches[^1]];
                    var afterSeamRule = DefaultMelodicSegmentBehavior.ClampOpeningLeapAfterFinalisLanding(
                        req.PreviousTailDegree, req.PreviousTailLeapDebt, lastNoteAlone,
                        ModalContract.Get(req.Mode));
                    if (afterSeamRule.Length == 1 && afterSeamRule[0] == lastNoteAlone[0])
                    {
                        placement = placement with
                        {
                            FinalRelativePitches = lastNoteAlone,
                            FinalRelativeRepercussions = ImmutableArray<int>.Empty
                        };
                        return ProjectFromCell(placement, req);
                    }
                }
                if (drawnTotal <= cellLength) return ProjectFromCell(placement, req);
                approachCount = drawnTotal - cellLength;
            }

            var approachBehavior = MelodicSegmentBehaviorRegistry.ForRoleAdjusted(req.SegmentKind, req.CadentialRole);
            var approachSegReq = new MelodicSegmentRequest
            {
                SegmentKind       = req.SegmentKind,
                Behavior          = approachBehavior,
                Mode              = req.Mode,
                FinalisMidi       = req.FinalisMidi,
                Texture           = req.Texture,
                Hint              = req.Hint,
                TargetDegreeCount = approachCount,
                Rng               = req.Rng,
                CentoReference    = req.CentoReference,
                FragmentPicker    = req.FragmentPicker,
                ObligationState   = req.ObligationState,
                // D529 first amendment: with its first note drawn from the corpus the approach is
                // walked from that note, never replayed from the formula memory (a replay takes no
                // account of the note before).
                FormulaMemory     = drawnFirstNote is null ? req.FormulaMemory : null,
                FormulaRoleId     = req.FormulaRoleId,
                PreviousTailDegree   = req.PreviousTailDegree,
                PreviousTailLeapDebt = req.PreviousTailLeapDebt,
                PreviousTailMove     = req.PreviousTailMove,
                JoinFromCorpus       = req.JoinFromCorpus,
                PreviousContourLowDegree = req.PreviousContourLowDegree,
                NextWordOpeningHint  = req.NextWordOpeningHint,
                EndAnchorDegree      = placement.JoinFinalRelative,
                StartDegree          = drawnFirstNote
            };

            // Generate the approach and splice it before the cell — but NEVER ship a
            // hard-grammar-dirty cadence. The cell path historically bypassed the
            // authored-word gate: a B♭ approach landing before an E-opening cell shipped a
            // B♭→E tritone at the splice (asset 1-4 m46), and a leaping approach shipped a
            // non-structural fifth INSIDE the approach that the seam check alone can't see
            // (asset 1-4 m39-40). The approach is stochastic, so on a dirty result we first
            // re-resolve the seam cheaply — prefer a sibling cell (catalog order, preserves
            // the cadential landing — the ISS-039 mechanism), else snap the approach landing
            // adjacent to the cell opening (ISS-040) — then REGENERATE the approach a bounded
            // number of times, validating the WHOLE assembled word against the single-
            // authority hard gate each round. If nothing comes back clean we emit the cell
            // ALONE — authentic, grammar-clean cadence material — rather than a dirty splice.
            // Byte-identical to the legacy path whenever the first approach is already clean.
            const int MaxApproachAttempts = 8;
            var joinContract = ModalContract.Get(req.Mode);
            ImmutableArray<int> approachDegrees = default;
            ImmutableArray<int> cellPitches = default;
            ImmutableArray<int> cellReps = default; // authored strophic counts paralleling cellPitches
            var approachRoute = NoteRoles.ChantNoteOrigin.Unknown; // the approach region's supply route

            // D527 (2026-11-18): the fixed conjunct descent from the tenor into a closing
            // (PhraseFinal / ModeFinal) cell — ISS-077 #3's "Direct Cadence", which opened
            // 77.4% of generated Terminations on the tenor against the corpus's 14.6% — is
            // RETIRED, as the D294 twenty-seventh amendment foresaw. Every cell's approach,
            // the closing cell's included, is walked from the previous word's end below. The
            // six-note cadence-approach region of that amendment is still to be built.
            for (int attempt = 0; attempt < MaxApproachAttempts; attempt++)
            {
                var approachResult = MelodicSegmentBehaviorDispatcher.Resolve(req.SegmentKind)
                                                                     .Generate(approachSegReq);
                if (approachResult.Degrees.IsDefaultOrEmpty)
                    break; // no approach material — fall back to the cell alone below

                var ad = approachResult.Degrees;
                var cp = placement.FinalRelativePitches;
                var cpReps = placement.FinalRelativeRepercussions;

                if (!IsSpliceSeamClean(ad, cp, joinContract))
                {
                    bool resolved = false;
                    if (!placement.SetVariants.IsDefaultOrEmpty)
                    {
                        foreach (var sibling in placement.SetVariants)
                        {
                            if (sibling is null || sibling.FinalRelative.IsDefaultOrEmpty) continue;
                            if (IsSpliceSeamClean(ad, sibling.FinalRelative, joinContract))
                            {
                                cp = sibling.FinalRelative;
                                cpReps = sibling.RepercussionCounts; // keep counts aligned to the pitches used
                                resolved = true;
                                break;
                            }
                        }
                    }

                    if (!resolved
                        && TryRepairApproachLanding(ad, cp, joinContract) is { } repairedApproach)
                    {
                        ad = repairedApproach;
                    }
                }

                // Whole-word hard gate (the same evaluator AcceptAuthored uses): the seam
                // check guards the JOIN, but a never-acceptable failure can still sit INSIDE
                // the approach. Accept only when the seam is clean AND the assembled word
                // carries no never-acceptable failure; otherwise draw a fresh approach.
                ImmutableArray<int> assembled = [.. ad, .. cp];
                if (IsSpliceSeamClean(ad, cp, joinContract)
                    && !CellWordViolatesHardGrammar(req, assembled))
                {
                    approachDegrees = ad;
                    cellPitches = cp;
                    cellReps = cpReps;
                    approachRoute = approachResult.Route;
                    break;
                }
            }

            if (approachDegrees.IsDefaultOrEmpty || cellPitches.IsDefaultOrEmpty)
                return ProjectFromCell(placement, req); // guaranteed-clean cadence fallback

            // Cell elaboration (suite dials): ornament the settled cell's interior.
            // Inert at share 0 (no rng drawn); an elaboration that cannot come back
            // grammar-clean is dropped and the plain cell ships, so the cadence is
            // never dirtied by the feature.
            ImmutableArray<bool> cellInserted;
            bool cellQuickDelivery;
            (cellPitches, cellReps, cellInserted, cellQuickDelivery) = TryElaborateCell(
                req, approachDegrees, cellPitches, cellReps, joinContract);

            // Splice: approach degrees followed by the authored cell pitches.
            // The cell's last pitch (e.g. degree 0 for a Termination) becomes the
            // word's final note, so BuildNoteFlags lands CadenceFinal there.
            ImmutableArray<int> combinedDegrees = [.. approachDegrees, .. cellPitches];

            // Repercussion (strophic) counts parallel to combinedDegrees. The approach notes
            // sound once (D527: the Direct Cadence's opening-tenor strophicus went with the
            // descent); cell notes take their authored counts. Empty when nothing repercusses.
            var combinedRepercussions = BuildRepercussionCounts(
                combinedDegrees.Length, approachDegrees.Length, cellReps, 1, req.Rng);

            var combinedAccentWeights = BuildAccentWeights(combinedDegrees.Length, req);
            var combinedBaseFlags     = BuildNoteFlags(combinedDegrees, req);
            var combinedNoteFlags     = ContrafactumRhythmBorrower.ApplyToFlags(
                combinedDegrees, combinedBaseFlags, req.Mode, req.ContrafactumIntraUnit, req.Rng);
            // The borrower returns the same array (by reference) when nothing was
            // imported; an inequality means the contrafactum pass actually fired.
            bool combinedContrafactum = !combinedNoteFlags.Equals(combinedBaseFlags);
            var combinedChronons      = EstimateChronons(combinedDegrees, combinedNoteFlags, req, combinedRepercussions);

            var combinedInflectionPolicy = req.InflectionPolicy
                ?? ModalColorPass.DefaultPolicyForMode(req.Mode);
            var combinedSemitoneAdjustments = ModalColorPass.ComputeSemitoneAdjustments(
                combinedDegrees, combinedNoteFlags, ModalContract.Get(req.Mode), combinedInflectionPolicy);

            var slotReq = placement.Request;
            return new ChantSchematic
            {
                Degrees             = combinedDegrees,
                AccentWeights       = combinedAccentWeights,
                NoteFlags           = combinedNoteFlags,
                Mode                = req.Mode,
                FinalisMidi         = req.FinalisMidi,
                Texture             = req.Texture,
                SegmentKind         = req.SegmentKind,
                ClosurePolicy       = MelodicClosurePolicy.PreserveGeneratedEnding,
                CentoReference      = $"cell:{slotReq.Function}/{slotReq.TargetRole}@m{slotReq.Mode}",
                EstimatedChronons   = combinedChronons,
                SemitoneAdjustments = combinedSemitoneAdjustments,
                RepercussionCounts  = combinedRepercussions,
                // Authored cell placement: never a formula-memory Repeat. The only
                // non-Generated origin available here is borrowed contrafactum rhythm.
                Provenance          = combinedContrafactum
                    ? WordProvenance.Contrafactum
                    : WordProvenance.Generated,
                // Chant role record (D124 chant half): the approach region's route,
                // the authored-formula region boundary, and the word's cadential
                // standing — the processor derives per-note origins from these.
                SupplyRoute         = approachRoute,
                CellRegionStart     = approachDegrees.Length,
                CadentialRole       = req.CadentialRole,
                // D282: per-note origins when elaboration inserted ornament tones
                // — inserted tones read ElaborationInserted, authored cell tones
                // AuthoredCell, approach notes their route. Empty when the cell
                // shipped plain (the two-region derivation is then exact).
                NoteOrigins         = BuildCellWordOrigins(
                    approachRoute, approachDegrees.Length, cellPitches.Length, cellInserted),
                // D280 second amendment: quick-delivered figures mark their inserted
                // tones so the rhythm pass keeps them short, handing surplus time
                // to the tone they decorate. Empty = every duration untouched.
                OrnamentQuickDelivery = BuildQuickDeliveryMask(
                    cellQuickDelivery, approachDegrees.Length, cellPitches.Length, cellInserted)
            };
        }

        var segRequest = SegmentRequestFor(req);

        var executor = MelodicSegmentBehaviorDispatcher.Resolve(req.SegmentKind);
        var result = executor.Generate(segRequest);

        ImmutableArray<int> degrees = result.Degrees;
        if (degrees.IsDefaultOrEmpty)
            return null;

        // ── Conjunctive-closure hard-landing safety net ───────────────────
        // Scoped narrowly to MelodicSegmentKind.ConjunctiveClosure: when an explicit
        // EndAnchorDegree is set, force the last note onto the target so the
        // psalm-tone tail conjoins cleanly with the antiphon opening even on
        // realization paths the picker does not control (stochastic / corpus
        // word query). For all other kinds the EndAnchorDegree remains a
        // soft bias only — the picker's anchor pathway is the entire story.
        if (req.SegmentKind == MelodicSegmentKind.ConjunctiveClosure
            && req.EndAnchorDegree is { } target
            && degrees[^1] != target)
        {
            var builder = degrees.ToBuilder();
            builder[^1] = target;
            degrees = builder.ToImmutable();
        }

        // (Medial-landing snap for fallback-anchored words lives in
        // DefaultMelodicSegmentBehavior.TryStochastic — it applies to free
        // WALKS only. Authored material — picker fragments, corpus words,
        // cells — keeps its authored landing; the anchor only biases the
        // choice. Provenance is unambiguous at the realization site, not
        // here: picker fragments don't stamp CentoReference.)

        // Repercussion (strophic) counts threaded from the segment behavior — set when a
        // stochastic recitation's repeated soundings were collapsed to a skeleton + counts.
        // Defensive length-align: drop them if a degree post-process desynced the parallel.
        var wordRepercussions =
            result.RepercussionCounts.IsDefaultOrEmpty || result.RepercussionCounts.Length == degrees.Length
                ? result.RepercussionCounts
                : ImmutableArray<int>.Empty;

        var accentWeights    = BuildAccentWeights(degrees.Length, req);
        var baseFlags        = BuildNoteFlags(degrees, req);
        var noteFlags        = ContrafactumRhythmBorrower.ApplyToFlags(
            degrees, baseFlags, req.Mode, req.ContrafactumIntraUnit, req.Rng);
        bool contrafactumApplied = !noteFlags.Equals(baseFlags);
        var estimatedChronons = EstimateChronons(degrees, noteFlags, req, wordRepercussions, result.ClosurePolicy);

        // Origin classification. Repeat means the formula-memory pitch shape was
        // replayed VERBATIM — same pitches, same rhythm. The moment the
        // contrafactum pass re-rhythms those pitches it is, by definition, no
        // longer a repeat but a contrafactum (same pitches, new rhythm). So the
        // contrafactum test comes first and there is no overlap to arbitrate.
        WordProvenance provenance = contrafactumApplied
            ? WordProvenance.Contrafactum
            : result.WasFormulaMemoryHit
                ? WordProvenance.Repeat
                : WordProvenance.Generated;

        var inflectionPolicy = req.InflectionPolicy
            ?? ModalColorPass.DefaultPolicyForMode(req.Mode);
        // D235(1)/D236(4): the realization's stored corpus color, maintained
        // across the conjunctive-closure snap above (a snapped last note is no
        // longer the corpus note) and length-checked, then handed to the pass
        // as Strong-tier evidence.
        var storedColor = result.FlatClasses.MaintainedAcross(result.Degrees, degrees);
        var semitoneAdjustments = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, noteFlags, ModalContract.Get(req.Mode), inflectionPolicy, storedColor);

        return new ChantSchematic
        {
            Degrees              = degrees,
            AccentWeights        = accentWeights,
            NoteFlags            = noteFlags,
            Mode                 = req.Mode,
            FinalisMidi          = req.FinalisMidi,
            Texture              = req.Texture,
            SegmentKind          = req.SegmentKind,
            ClosurePolicy        = result.ClosurePolicy,
            CentoReference       = result.CentoReference,
            EstimatedChronons    = estimatedChronons,
            SemitoneAdjustments  = semitoneAdjustments,
            RepercussionCounts   = wordRepercussions,
            Provenance           = provenance,
            // Chant role record (D124 chant half): the realization's actual
            // supply route and the word's cadential standing.
            SupplyRoute          = result.Route,
            CadentialRole        = req.CadentialRole
        };
    }

    // ──────────── Private helpers (pure functions over the request) ────────────

    // Seam-guard constants — mirror MelodicGrammarAnalyzer (intervals are unreduced
    // scale-degree distances: 1 step, 2 third, 3 fourth, 4 fifth, …).
    private const int SeamLeapMax = 4;        // LEAP-MAX-01: > a fifth is Hard
    private const int SeamHealThreshold = 3;  // LEAP-HEAL-03: a fourth+ needs compensation
    private const int SeamHealWindow = 2;     // recovery must arrive within 2 intervals

    /// <summary>
    /// Whether splicing <paramref name="cell"/> after <paramref name="approach"/> is
    /// clean under the local grammar at the seam: no tritone (MOD-TRITONE-02), no
    /// interval wider than a fifth (LEAP-MAX-01), no uncompensated leap
    /// (LEAP-HEAL-03 — compensation may come from inside the cell), no off-triad
    /// stacked-thirds chain straddling the seam (LEAP-CONSEC-04), no mirror
    /// palindrome straddling the seam (CONTOUR-SYM-01), and no period-2/3
    /// figure rotation straddling the splice (the walker's anti-oscillation rule).
    /// Figures wholly inside the authored cell are the catalog's business; figures
    /// wholly inside the approach are already walker-clean.
    /// Internal for direct unit testing (InternalsVisibleTo Zylafaun.Tests).
    /// </summary>
    internal static bool IsSpliceSeamClean(
        ImmutableArray<int> approach, ImmutableArray<int> cell, ModalContract contract)
    {
        if (approach.IsDefaultOrEmpty || cell.IsDefaultOrEmpty)
            return true;

        int landing = approach[^1];
        int opening = cell[0];
        int size = Math.Abs(opening - landing);

        if (contract.IsTritone(landing, opening)) return false;
        if (size > SeamLeapMax) return false;
        if (size >= SeamHealThreshold && !IsSeamLeapHealed(landing, opening, cell, contract))
            return false;

        // Leap-debt backstop (2026-06-10, melody-3 m44: approach `3,-1,0` into cell
        // `[4,3,4]` — the interior fifth down was repaid by only one step, then the
        // seam leapt a fifth back up). While the approach carries outstanding leap
        // debt, the seam may not be another leap nor same-direction disjunct motion —
        // the seam-side mirror of the walker's leap-debt filter (which also refuses
        // to GENERATE such approaches when anchored; this catches non-walker paths).
        int seamDebt = Stochastic.StochasticWordGenerator
            .PendingLeapDebt(approach, contract.TenorDegree);
        if (seamDebt != 0
            && (size >= SeamHealThreshold
                || (size >= 2 && Math.Sign(opening - landing) == Math.Sign(seamDebt))))
            return false;

        // Stacked-thirds discipline straddling the seam (LEAP-CONSEC-04; ISS-048):
        // two same-direction thirds chain a triad arpeggiation, licensed only when
        // the chain outlines the modal triad (final/mediant/tenor — the authentic
        // intonation); any other tertian chain projects a harmonic skeleton. The
        // walker enforces this inside the approach and the catalog owns the cell's
        // interior; this covers chains the splice itself creates.
        if (SpliceStacksForeignThirds(approach, cell, contract)) return false;

        // Mirror symmetry straddling the seam (CONTOUR-SYM-01; ISS-048): a
        // strictly-moving 5-note palindrome assembled across the splice reads as a
        // static ornament, exactly like the walker's intra-word case.
        if (SpliceCreatesMirror(approach, cell)) return false;

        // Circling straddling the seam (CONTOUR-CIRC-01; ISS-050): the same tone
        // struck three times in five notes with opposite-side conjunct
        // interjections, assembled across the splice — licensed on the reciting
        // tone only (the melody-7 D-C-D-E-D class).
        if (SpliceCreatesCircling(approach, cell, contract)) return false;

        return !SpliceCreatesRepeatedCell(approach, cell);
    }

    /// <summary>
    /// LEAP-HEAL-03 at the seam (mirrors <c>MelodicGrammarAnalyzer.IsLeapHealed</c>):
    /// the seam leap is discharged when it lands on a stabilizing structural tone
    /// (the final, mod-7 == 0, or the tenor), or when within <see cref="SeamHealWindow"/>
    /// intervals inside the cell it is resolved by a repetition or a contrary-direction step.
    /// </summary>
    private static bool IsSeamLeapHealed(
        int landing, int opening, ImmutableArray<int> cell, ModalContract contract)
    {
        if (Mod7(opening) == 0) return true;              // lands on the final (any octave)
        if (opening == contract.TenorDegree) return true; // lands on the tenor

        int leapDir = Math.Sign(opening - landing);
        for (int w = 1; w <= SeamHealWindow && w < cell.Length; w++)
        {
            int step = cell[w] - cell[w - 1];
            int sz = Math.Abs(step);
            if (sz == 0) return true;                                  // repetition stabilizes
            if (sz == 1 && Math.Sign(step) == -leapDir) return true;   // contrary step heals
        }
        return false;
    }

    /// <summary>
    /// Whether the splice creates an unlicensed CIRCLING figure in a window that
    /// STRADDLES the seam (CONTOUR-CIRC-01, ISS-050): the same tone struck at
    /// window positions 1, 3 and 5 with conjunct opposite-side interjections,
    /// centred anywhere but the reciting tone. Mirrors the walker's filter and
    /// <c>MelodicGrammarAnalyzer.ContainsUnlicensedCircling</c>.
    /// </summary>
    private static bool SpliceCreatesCircling(
        ImmutableArray<int> approach, ImmutableArray<int> cell, ModalContract contract)
    {
        int aLen = approach.Length;
        int total = aLen + cell.Length;

        for (int i = aLen; i <= Math.Min(total - 1, aLen + 3); i++)
        {
            if (i < 4) continue;
            int x = SplicedAt(approach, cell, i);
            if (SplicedAt(approach, cell, i - 2) != x) continue;
            if (SplicedAt(approach, cell, i - 4) != x) continue;
            int below = SplicedAt(approach, cell, i - 3) - x;
            int above = SplicedAt(approach, cell, i - 1) - x;
            if (below == 0 || above == 0) continue;
            if (Math.Abs(below) > 2 || Math.Abs(above) > 2) continue;
            if (Math.Sign(below) == Math.Sign(above)) continue;
            if (x == contract.TenorDegree) continue;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Whether the spliced sequence contains a period-2/3/4 figure rotation
    /// (A-B-A-B / A-B-C-A-B-C / the four-note washing machine) in a window that
    /// STRADDLES the seam — e.g. an approach ending on 3 before a [4,3,4] cell
    /// yields 3,4,3,4. Mirrors the walker's <c>WouldRepeatCell</c> semantics: a
    /// lone neighbour turn (A-B-A) stays legal. Period 4 added 2026-06-12
    /// (melody-6 v2 mm. 14–15).
    /// </summary>
    private static bool SpliceCreatesRepeatedCell(ImmutableArray<int> approach, ImmutableArray<int> cell)
    {
        int aLen = approach.Length;
        int total = aLen + cell.Length;

        for (int k = 2; k <= 4; k++)
        {
            // Windows ending at i cover [i-2k+1, i]; require the window to include
            // at least one approach note (i-2k+1 < aLen) and one cell note (i >= aLen).
            int maxEnd = Math.Min(total - 1, aLen + 2 * k - 2);
            for (int i = aLen; i <= maxEnd; i++)
            {
                if (i - 2 * k + 1 < 0) continue;
                bool repeat = true;
                for (int j = 0; j < k && repeat; j++)
                {
                    if (SplicedAt(approach, cell, i - k + 1 + j) != SplicedAt(approach, cell, i - 2 * k + 1 + j))
                        repeat = false;
                }
                if (repeat) return true;
            }
        }
        return false;
    }

    private static int SplicedAt(ImmutableArray<int> approach, ImmutableArray<int> cell, int index)
        => index < approach.Length ? approach[index] : cell[index - approach.Length];

    /// <summary>
    /// Whether the splice creates a FOREIGN-triad arpeggiation that STRADDLES the
    /// seam (LEAP-CONSEC-04, ISS-048/ISS-051). The two candidate triples are
    /// (approach[^2], landing, opening) and (landing, opening, cell[1]): two
    /// disjunct intervals outlining a tertian triad off the modal triad. Via
    /// <see cref="ModalContract.OutlinesForeignTriad"/> this covers both the
    /// same-direction stacked thirds (ISS-048) and the mixed third+fifth angular
    /// chord outline (ISS-051, melody-8 m6 A-C-F).
    /// </summary>
    private static bool SpliceStacksForeignThirds(
        ImmutableArray<int> approach, ImmutableArray<int> cell, ModalContract contract)
    {
        int aLen = approach.Length;
        int total = aLen + cell.Length;

        for (int i = aLen; i <= Math.Min(total - 1, aLen + 1); i++)
        {
            if (i < 2) continue;
            int a = SplicedAt(approach, cell, i - 2);
            int b = SplicedAt(approach, cell, i - 1);
            int c = SplicedAt(approach, cell, i);
            if (contract.IsAngularChordOutline(a, b, c))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Whether the splice creates a strictly-moving, NON-final-anchored 5-note mirror
    /// palindrome (X-Y-Z-Y-X, all intervals sounding, neither endpoint nor center on
    /// the final) in a window that STRADDLES the seam (CONTOUR-SYM-01, ISS-048).
    /// Mirrors the walker's intra-word filter; figures wholly inside the cell are the
    /// catalog's business, wholly inside the approach already walker-clean.
    /// </summary>
    private static bool SpliceCreatesMirror(ImmutableArray<int> approach, ImmutableArray<int> cell)
    {
        int aLen = approach.Length;
        int total = aLen + cell.Length;

        for (int i = aLen; i <= Math.Min(total - 1, aLen + 3); i++)
        {
            if (i < 4) continue;
            int d0 = SplicedAt(approach, cell, i - 4);
            int d1 = SplicedAt(approach, cell, i - 3);
            int d2 = SplicedAt(approach, cell, i - 2);
            int d3 = SplicedAt(approach, cell, i - 1);
            int d4 = SplicedAt(approach, cell, i);

            // The window must be a complete FIGURE: its first note a contour
            // extremum (or the spliced sequence's start), not a passing tone —
            // interior windows of a longer stepwise arch are exempt.
            bool figureStart = i - 5 < 0
                || Math.Sign(d0 - SplicedAt(approach, cell, i - 5)) != Math.Sign(d1 - d0);

            if (figureStart && d4 == d0 && d3 == d1 && d1 != d0 && d2 != d1 && d4 != d3
                && Mod7(d4) != 0 && Mod7(d2) != 0)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Last-resort seam repair: re-converge the approach onto the cell opening by
    /// snapping its LANDING (last degree) to the candidate nearest the generated
    /// landing that (a) keeps the approach's own tail interval legal (no tritone,
    /// ≤ a fifth, any fourth+ healed by the cell continuation) and (b) makes the
    /// seam clean. Returns null when no candidate works. Deterministic — candidates
    /// are ordered by distance from the generated landing, then from the opening.
    /// Internal for direct unit testing (InternalsVisibleTo Zylafaun.Tests).
    /// </summary>
    internal static ImmutableArray<int>? TryRepairApproachLanding(
        ImmutableArray<int> approach, ImmutableArray<int> cell, ModalContract contract)
    {
        if (approach.IsDefaultOrEmpty || cell.IsDefaultOrEmpty)
            return null;

        int landing = approach[^1];
        int opening = cell[0];

        // Step / third neighbours of the opening, plus the opening itself (a seam
        // repetition is idiomatic and always heal-clean), nearest the generated
        // landing first so the repair alters the realized line minimally.
        var candidates = new[] { opening - 1, opening + 1, opening - 2, opening + 2, opening };
        Array.Sort(candidates, (x, y) =>
        {
            int byLanding = Math.Abs(x - landing).CompareTo(Math.Abs(y - landing));
            if (byLanding != 0) return byLanding;
            int byOpening = Math.Abs(x - opening).CompareTo(Math.Abs(y - opening));
            if (byOpening != 0) return byOpening;
            return x.CompareTo(y);
        });

        foreach (int candidate in candidates)
        {
            if (candidate == landing) continue; // the dirty seam we are repairing

            // The approach's own tail interval must stay legal after the snap.
            if (approach.Length >= 2)
            {
                int penult = approach[^2];
                int tailSize = Math.Abs(candidate - penult);
                if (contract.IsTritone(penult, candidate)) continue;
                if (tailSize > SeamLeapMax) continue;
                if (tailSize >= SeamHealThreshold
                    && !IsSeamLeapHealed(penult, candidate,
                        // The continuation after the snapped landing is the cell itself,
                        // with the landing prepended so heal intervals are computed
                        // from landing → opening → cell[1].
                        [candidate, .. cell], contract))
                    continue;
            }

            var repaired = approach.SetItem(approach.Length - 1, candidate);
            if (IsSpliceSeamClean(repaired, cell, contract))
                return repaired;
        }

        return null;
    }

    private static int Mod7(int degree)
    {
        int r = degree % 7;
        return r < 0 ? r + 7 : r;
    }

    /// <summary>
    /// The single governance choke point for repercussion (strophic) articulation. Builds a
    /// word's per-note sounding counts parallel to its degrees: approach notes sound once,
    /// except an optional strophicus on the approach's OPENING note
    /// (<paramref name="cadentialTenorCount"/>; the retired Direct Cadence used it, D527
    /// passes 1); the cell notes take their authored
    /// counts (<paramref name="cellReps"/>, aligned to the trailing cell slots). Everything is
    /// gated by <see cref="RepercussionArticulationParameters.Current"/> (disabled ⇒ all 1)
    /// and clamped to <c>MaxRun</c>. Returns empty when nothing repercusses, so an ordinary
    /// word stays byte-identical (empty counts ⇒ no expansion downstream).
    /// </summary>
    // Internal for direct unit testing (InternalsVisibleTo Zylafaun.Tests).
    internal static ImmutableArray<int> BuildRepercussionCounts(
        int totalLength, int approachLength, ImmutableArray<int> cellReps, int cadentialTenorCount,
        Random? rng = null)
    {
        if (totalLength <= 0) return [];

        var p = RepercussionArticulationParameters.Current;
        if (!p.Enabled) return [];

        var counts = new int[totalLength];
        Array.Fill(counts, 1);

        // The Direct Cadence's opening tenor strophicus (retired to count 1 on the
        // fresh Default since 2026-09-04 — the sampled model below covers openings
        // at the corpus rate; old recipes rehydrate their stored count and keep it).
        if (cadentialTenorCount > 1 && approachLength > 0)
            counts[0] = Math.Min(cadentialTenorCount, Math.Max(1, p.MaxRun));

        // Authored cell counts, aligned to the trailing cell slots.
        if (!cellReps.IsDefaultOrEmpty)
        {
            for (int i = 0; i < cellReps.Length; i++)
            {
                int slot = approachLength + i;
                if (slot < 0 || slot >= totalLength) continue;
                int c = cellReps[i];
                if (c < 1) c = 1;
                if (p.MaxRun > 0 && c > p.MaxRun) c = p.MaxRun;
                if (c > counts[slot]) counts[slot] = c;
            }
        }

        // Corpus-shaped sampled repercussion (his order 2026-09-04): one cadential
        // word in ten draws a run — usually a bistropha, a tristropha in ~10% of
        // draws — sited interior-heavy (opening 12%, close 2%) on whatever degree
        // sits there. Probability 0 (the INIT default every stored recipe
        // rehydrates to) draws NO rng, so old recipes stay byte-identical.
        // D530 (2026-11-19): a cadence word of ONE note (D529 / D530, the final or the reciting
        // tone alone) takes no sampled run: the corpus counts it as one sounding, and a run there
        // would sound the cadence note twice or three times (written as one note twice as long).
        if (rng is not null && totalLength > 1 && p.CadentialWordRunProbability > 0
            && rng.NextDouble() < p.CadentialWordRunProbability)
        {
            int count = rng.NextDouble() < p.CadentialRunTristrophaShare ? 3 : 2;
            if (p.MaxRun > 0 && count > p.MaxRun) count = p.MaxRun;

            int site;
            double u = rng.NextDouble();
            if (u < p.CadentialRunOpeningShare || totalLength <= 2)
                site = 0;
            else if (u < p.CadentialRunOpeningShare + p.CadentialRunCloseShare)
                site = totalLength - 1;
            else
                site = 1 + rng.Next(totalLength - 2);

            if (count > counts[site]) counts[site] = count;
        }

        foreach (int c in counts)
            if (c > 1) return [.. counts];
        return [];
    }

    /// <summary>
    /// Whether an assembled cell-cadence word carries a NEVER-ACCEPTABLE hard-grammar
    /// failure, judged by the SAME single-authority evaluator the authored-word gate uses
    /// (<see cref="Stochastic.StochasticWordGenerator.ScoreLikelihood"/> +
    /// <see cref="Stochastic.StochasticWordGenerator.IsNeverAcceptable"/>, conjunct density
    /// OFF — exactly as <c>DefaultMelodicSegmentBehavior.ViolatesHardCentoGrammar</c>). The
    /// cell path assembles an approach + an authored cell and historically bypassed that
    /// gate, so a tritone at the splice or a non-structural fifth inside the approach could
    /// reach the surface; this closes the bypass. Density is left off so a legitimately
    /// dense authentic cadence is not re-walked — only true grammar faults are rejected.
    /// </summary>
    /// <summary>
    /// Corpus ceiling on two-pitch cycling inside one assembled cell word (audit
    /// 2001-2, his order 2026-09-04): on the repetition-collapsed stream a
    /// two-pitch alternation X-Y-X-Y-X (5 collapsed soundings — the figure twice
    /// plus its closing return) is the deepest the corpus ever goes (413
    /// tenor-scope cases, depth 6+ in none); an assembled or elaborated word
    /// exceeding it is rejected and redrawn, the plain cell as the fallback.
    /// Knob candidate if he ever wants it adjustable.
    /// </summary>
    private const int MaxTwoPitchAlternationDepth = 5;

    /// <summary>Whether the word's repetition-collapsed stream cycles two pitches
    /// deeper than <see cref="MaxTwoPitchAlternationDepth"/>.</summary>
    private static bool ExceedsAlternationDepthCap(ImmutableArray<int> degrees)
    {
        if (degrees.IsDefaultOrEmpty || degrees.Length < MaxTwoPitchAlternationDepth + 1)
            return false;

        Span<int> c = stackalloc int[degrees.Length];
        int n = 0;
        foreach (int d in degrees)
            if (n == 0 || c[n - 1] != d)
                c[n++] = d;

        int i = 0;
        while (i + 2 < n)
        {
            if (c[i + 2] != c[i] || c[i + 1] == c[i]) { i++; continue; }
            int x = c[i], y = c[i + 1];
            int j = i + 2;
            while (j + 1 < n && c[j + 1] == (c[j] == x ? y : x))
                j++;
            if (j - i + 1 > MaxTwoPitchAlternationDepth) return true;
            i = j;
        }
        return false;
    }

    private static bool CellWordViolatesHardGrammar(
        ChantWordProjectionRequest req, ImmutableArray<int> degrees)
    {
        if (degrees.IsDefaultOrEmpty) return false;

        if (ExceedsAlternationDepthCap(degrees)) return true;

        var likelihood = Stochastic.StochasticWordGenerator.ScoreLikelihood(
            req.Mode, req.SegmentKind, req.Texture, degrees,
            conjunctWindow: 0, conjunctBudget: -1);

        // D239: same sounding-surface cure as the behavior's authored gate —
        // rules-only here (assembled cell words carry no stored corpus color).
        var gateAdjustments = ModalColorPass.GateSoundingAdjustments(req.Mode, degrees);
        var contract = ModalContract.IsValidMode(req.Mode)
            ? ModalContract.Get(req.Mode) : null;

        foreach (var n in likelihood.Notes)
        {
            if (n.Legal || n.FailedRule is not { } rule
                || !Stochastic.StochasticWordGenerator.IsNeverAcceptable(rule))
                continue;
            if (contract is not null && ModalColorPass.CuresNeverAcceptableFailure(
                    rule, n.Index, degrees, contract, gateAdjustments))
                continue;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Applies the cell-elaboration dials (<see cref="CellElaborationParameters"/>) to a
    /// settled cell, gated by the SAME cleanliness authorities the splice itself uses:
    /// the seam check against the approach (elaboration keeps the cell's opening, but a
    /// straddling-window figure can still reach the inserted interior) and the
    /// single-authority hard-grammar gate over the whole assembled word. A dirty
    /// elaboration is re-drawn a bounded number of times; if nothing comes back clean
    /// the PLAIN cell ships. At share 0 this returns immediately without drawing rng.
    ///
    /// <para>D280 second amendment: the dial names the TARGET SHARE of cell words
    /// carrying a neighbor figure. A word whose plain assembly already carries one
    /// counts toward the share by itself and is never elaborated; an unfigured word
    /// fires with probability (share − floor)/(1 − floor) against the authored floor
    /// (<see cref="CellElaborationParameters.AuthoredFigureFloor"/>). A fired word
    /// gains exactly ONE figure, its site drawn from the corpus's figure-position
    /// distribution and its length from the corpus's figure-size distribution. The
    /// returned QuickDelivery is true when the figure drew the quick delivery
    /// (<see cref="CellElaborationParameters.QuickDeliveryShare"/>): its inserted
    /// tones keep the short value in the rhythm pass, handing surplus time to the
    /// tone they decorate.</para>
    /// </summary>
    private static (ImmutableArray<int> Pitches, ImmutableArray<int> Repercussions, ImmutableArray<bool> Inserted, bool QuickDelivery) TryElaborateCell(
        ChantWordProjectionRequest req,
        ImmutableArray<int> approach,
        ImmutableArray<int> cell,
        ImmutableArray<int> cellReps,
        ModalContract contract)
    {
        double share = CellElaborationParameters.TargetFigureShare;
        if (share <= 0.0 || cell.IsDefaultOrEmpty || cell.Length < 2)
            return (cell, cellReps, ImmutableArray<bool>.Empty, false);

        // A word already carrying a figure counts toward the target share by
        // itself — the corpus measure counts words, not insertions.
        ImmutableArray<int> plainAssembled = approach.IsDefaultOrEmpty
            ? cell
            : [.. approach, .. cell];
        if (Stochastic.StochasticWordGenerator.DeepestCollapsedTwoPitchAlternation(plainAssembled) >= 3)
            return (cell, cellReps, ImmutableArray<bool>.Empty, false);

        // Per-word firing probability solved from the target share against the
        // authored floor. Below the floor the dial cannot lower the share
        // (authored figures are never removed) and nothing fires.
        double p = (share - CellElaborationParameters.AuthoredFigureFloor)
                 / (1.0 - CellElaborationParameters.AuthoredFigureFloor);
        if (p <= 0.0)
            return (cell, cellReps, ImmutableArray<bool>.Empty, false);
        if (p < 1.0 && req.Rng.NextDouble() >= p)
            return (cell, cellReps, ImmutableArray<bool>.Empty, false);

        const int MaxElaborationAttempts = 4;
        for (int attempt = 0; attempt < MaxElaborationAttempts; attempt++)
        {
            int site = CellElaborator.DrawInsertionSite(cell, req.Rng);
            int figureLength = CellElaborator.DrawFigureLength(
                req.Rng, CellElaborationParameters.Extent);
            var (elaborated, elaboratedReps, elaboratedInserted) = CellElaborator.ElaborateAtSite(
                cell, cellReps, req.Rng, site, figureLength,
                CellElaborationParameters.Degree,
                CellElaborationParameters.LowerNeighborPreference);

            if (elaborated.Length == cell.Length)
                return (cell, cellReps, ImmutableArray<bool>.Empty, false); // defensive: no site available

            ImmutableArray<int> assembled = approach.IsDefaultOrEmpty
                ? elaborated
                : [.. approach, .. elaborated];
            if (IsSpliceSeamClean(approach, elaborated, contract)
                && !CellWordViolatesHardGrammar(req, assembled))
            {
                bool quick = req.Rng.NextDouble() < CellElaborationParameters.QuickDeliveryShare;
                return (elaborated, elaboratedReps, elaboratedInserted, quick);
            }
        }

        return (cell, cellReps, ImmutableArray<bool>.Empty, false);
    }

    /// <summary>
    /// Per-note quick-delivery mask for a cell word whose figure drew the quick
    /// delivery: true on every elaboration-inserted tone, false elsewhere. Empty
    /// when the word shipped plain or the figure is syllable-paced — the rhythm
    /// pass then leaves every duration alone.
    /// </summary>
    private static ImmutableArray<bool> BuildQuickDeliveryMask(
        bool quickDelivery,
        int approachLength,
        int cellLength,
        ImmutableArray<bool> cellInserted)
    {
        if (!quickDelivery || cellInserted.IsDefaultOrEmpty)
            return ImmutableArray<bool>.Empty;

        var mask = ImmutableArray.CreateBuilder<bool>(approachLength + cellLength);
        for (int i = 0; i < approachLength; i++)
            mask.Add(false);
        for (int i = 0; i < cellLength; i++)
            mask.Add(i < cellInserted.Length && cellInserted[i]);
        return mask.ToImmutable();
    }

    /// <summary>
    /// Per-note origin overlay for a cell word (D282): approach notes carry the
    /// approach's route, authored cell tones AuthoredCell, and elaboration-inserted
    /// ornament tones ElaborationInserted. Empty when the cell shipped plain — the
    /// schematic's two-region derivation (SupplyRoute + CellRegionStart) is then
    /// exact and no overlay is needed.
    /// </summary>
    private static ImmutableArray<NoteRoles.ChantNoteOrigin> BuildCellWordOrigins(
        NoteRoles.ChantNoteOrigin approachRoute,
        int approachLength,
        int cellLength,
        ImmutableArray<bool> cellInserted)
    {
        if (cellInserted.IsDefaultOrEmpty)
            return ImmutableArray<NoteRoles.ChantNoteOrigin>.Empty;

        var origins = ImmutableArray.CreateBuilder<NoteRoles.ChantNoteOrigin>(
            approachLength + cellLength);
        for (int i = 0; i < approachLength; i++)
            origins.Add(approachRoute);
        for (int i = 0; i < cellLength; i++)
            origins.Add(i < cellInserted.Length && cellInserted[i]
                ? NoteRoles.ChantNoteOrigin.ElaborationInserted
                : NoteRoles.ChantNoteOrigin.AuthoredCell);
        return origins.ToImmutable();
    }

    /// <summary>
    /// The schematic of a word the profile made (D294 ninety-fifth amendment): its notes as
    /// drawn, then the same accent, flag, rhythm-estimate and modal-colour passes every
    /// generated word takes. The profile's word carries no repercussion counts; its supply
    /// route is <see cref="NoteRoles.ChantNoteOrigin.WordProfile"/>.
    /// </summary>
    /// <summary>The walker's segment request for this word (also what the word-store draw's gates judge).</summary>
    private static MelodicSegmentRequest SegmentRequestFor(ChantWordProjectionRequest req) => new()
    {
        SegmentKind       = req.SegmentKind,
        Behavior          = MelodicSegmentBehaviorRegistry.ForRoleAdjusted(req.SegmentKind, req.CadentialRole),
        Mode              = req.Mode,
        FinalisMidi       = req.FinalisMidi,
        Texture           = req.Texture,
        Hint              = req.Hint,
        TargetDegreeCount = req.TargetDegreeCount,
        Rng               = req.Rng,
        CentoReference    = req.CentoReference,
        FragmentPicker    = req.FragmentPicker,
        ObligationState   = req.ObligationState,
        FormulaMemory     = req.FormulaMemory,
        FormulaRoleId     = req.FormulaRoleId,
        PreviousTailDegree   = req.PreviousTailDegree,
        PreviousTailLeapDebt = req.PreviousTailLeapDebt,
        PreviousTailMove     = req.PreviousTailMove,
        JoinFromCorpus       = req.JoinFromCorpus,
        PreviousContourLowDegree = req.PreviousContourLowDegree,
        NextWordOpeningHint  = req.NextWordOpeningHint,
        NextWordKind         = req.NextWordKind,
        EndAnchorDegree      = req.EndAnchorDegree,
        EndAnchorIsMedialLanding = req.EndAnchorIsMedialLanding,
        RegisterCeilingDegree = req.RegisterCeilingDegree,
        PhraseContract = req.PhraseContract,
        RegistralBreath = req.RegistralBreath,
        ParticipatingTones = req.ParticipatingTones
    };

    /// <summary>
    /// D374, D375: draws the word whole from the word store at its store position, or null
    /// when the kind has no stored counterpart, no store is shipped, or no stored word fits
    /// (logged to the Inspector).
    /// </summary>
    private static ChantSchematic? TryDrawFromWordStore(ChantWordProjectionRequest req)
    {
        if (Words.WordStore.PositionOf(req.SegmentKind, req.EndsUnit) is not { } position)
            return null;
        var store = req.WordStore ?? Words.WordStore.Shipped;
        if (store is null)
            return null;

        var pick = DefaultMelodicSegmentBehavior.DrawWordStoreEntry(
            SegmentRequestFor(req), position,
            req.PreviousTailDegree ?? req.ProfileEntryPreviousNote, store, out int fitting);
        if (pick is null || pick.Degrees.IsDefaultOrEmpty)
        {
            Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("WordStore",
                $"no stored {position} word in mode {req.Mode} fits this {req.SegmentKind}; it was made as at the Stochastic end.");
            return null;
        }
        var stored = ProjectFromStore(pick.Degrees, req, WordStoreTag(pick, fitting));
        // D462 fourth amendment: a stored word keeps the syllables it is stored with; its accent,
        // and which of its other notes begin a neume, are drawn by the syllable model.
        return req.Syllables is { } model ? WithSyllablesLaidOn(stored, req, model, pick.Syllables) : stored;
    }

    /// <summary>
    /// D483: the source tag a stored word's notes carry —
    /// <c>word store:{position}|m{mode}|{occurrences}|{chants}|{fitting}</c>, read back by
    /// <see cref="NoteRoles.ChantNoteExplanation"/>. Starts "word store" as before.
    /// </summary>
    internal static string WordStoreTag(Words.WordStoreEntry pick, int fitting)
        => $"word store:{pick.Position}|m{pick.Mode}|{pick.Count}|{pick.Chants}|{fitting}";

    /// <summary>A stored word's schematic: its notes as stored, timed by the rhythm style (D374 first amendment).</summary>
    private static ChantSchematic ProjectFromStore(ImmutableArray<int> degrees, ChantWordProjectionRequest req,
        string sourceTag = "word store")
    {
        var accentWeights = BuildAccentWeights(degrees.Length, req);
        var baseFlags = BuildNoteFlags(degrees, req);
        var noteFlags = ContrafactumRhythmBorrower.ApplyToFlags(
            degrees, baseFlags, req.Mode, req.ContrafactumIntraUnit, req.Rng);
        bool contrafactumApplied = !noteFlags.Equals(baseFlags);
        var estimatedChronons = EstimateChronons(degrees, noteFlags, req, ImmutableArray<int>.Empty);
        var inflectionPolicy = req.InflectionPolicy ?? ModalColorPass.DefaultPolicyForMode(req.Mode);
        var semitoneAdjustments = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, noteFlags, ModalContract.Get(req.Mode), inflectionPolicy);

        return new ChantSchematic
        {
            Degrees             = degrees,
            AccentWeights       = accentWeights,
            NoteFlags           = noteFlags,
            Mode                = req.Mode,
            FinalisMidi         = req.FinalisMidi,
            Texture             = req.Texture,
            SegmentKind         = req.SegmentKind,
            ClosurePolicy       = MelodicClosurePolicy.PreserveGeneratedEnding,
            CentoReference      = sourceTag,
            EstimatedChronons   = estimatedChronons,
            SemitoneAdjustments = semitoneAdjustments,
            Provenance          = contrafactumApplied ? WordProvenance.Contrafactum : WordProvenance.Generated,
            SupplyRoute         = NoteRoles.ChantNoteOrigin.CorpusWordQuery,
            CadentialRole       = req.CadentialRole
        };
    }

    private static ChantSchematic ProjectFromProfile(
        Structure.Morphology.Profile.ProfileWord word, ChantWordProjectionRequest req)
    {
        var degrees = word.Degrees;
        var accentWeights = BuildAccentWeights(degrees.Length, req);
        var baseFlags = WithSyllables(BuildNoteFlags(degrees, req), word.Begins, word.Syllables);
        var noteFlags = ContrafactumRhythmBorrower.ApplyToFlags(
            degrees, baseFlags, req.Mode, req.ContrafactumIntraUnit, req.Rng);
        bool contrafactumApplied = !noteFlags.Equals(baseFlags);
        var estimatedChronons = EstimateChronons(degrees, noteFlags, req, ImmutableArray<int>.Empty);
        var inflectionPolicy = req.InflectionPolicy ?? ModalColorPass.DefaultPolicyForMode(req.Mode);
        var semitoneAdjustments = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, noteFlags, ModalContract.Get(req.Mode), inflectionPolicy);

        return new ChantSchematic
        {
            Degrees             = degrees,
            AccentWeights       = accentWeights,
            NoteFlags           = noteFlags,
            Mode                = req.Mode,
            FinalisMidi         = req.FinalisMidi,
            Texture             = req.Texture,
            SegmentKind         = req.SegmentKind,
            ClosurePolicy       = MelodicClosurePolicy.PreserveGeneratedEnding,
            CentoReference      = word.ClosingFigure.IsDefaultOrEmpty
                ? "profile"
                : word.FigureFromUserCells ? "profile:user cell" : "profile:Gregorian figure",
            EstimatedChronons   = estimatedChronons,
            SemitoneAdjustments = semitoneAdjustments,
            Provenance          = contrafactumApplied ? WordProvenance.Contrafactum : WordProvenance.Generated,
            SupplyRoute         = NoteRoles.ChantNoteOrigin.WordProfile,
            // D483: the closing figure is the word's last notes (all of it, or for a word
            // shorter than the figure the figure's last notes); marking where it starts lets
            // each of its notes say "note k of the closing figure". Annotation only.
            CellRegionStart     = word.ClosingFigure.IsDefaultOrEmpty
                ? -1
                : Math.Max(0, degrees.Length - word.ClosingFigure.Length),
            CadentialRole       = req.CadentialRole
        };
    }

    /// <summary>
    /// D529 first amendment: a closing word of one to three notes taken as the corpus wrote it
    /// (<see cref="Grammar.ClosingWordsByNoteBefore"/>), the caller having checked it against the
    /// seam rule and the hard grammar. Not a cadence figure: no ornament is inserted, and its notes
    /// read as a corpus closing word, not as an authored cell.
    /// </summary>
    private static ChantSchematic ProjectCorpusClosingWord(ImmutableArray<int> degrees, ChantWordProjectionRequest req)
    {
        var accentWeights = BuildAccentWeights(degrees.Length, req);
        var baseFlags     = BuildNoteFlags(degrees, req);
        var noteFlags     = ContrafactumRhythmBorrower.ApplyToFlags(
            degrees, baseFlags, req.Mode, req.ContrafactumIntraUnit, req.Rng);
        bool contrafactumApplied = !noteFlags.Equals(baseFlags);
        var repercussions = BuildRepercussionCounts(
            degrees.Length, approachLength: 0, ImmutableArray<int>.Empty, cadentialTenorCount: 1, req.Rng);
        var estimatedChronons = EstimateChronons(degrees, noteFlags, req, repercussions);
        var inflectionPolicy = req.InflectionPolicy ?? ModalColorPass.DefaultPolicyForMode(req.Mode);
        var semitoneAdjustments = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, noteFlags, ModalContract.Get(req.Mode), inflectionPolicy);

        return new ChantSchematic
        {
            Degrees             = degrees,
            AccentWeights       = accentWeights,
            NoteFlags           = noteFlags,
            Mode                = req.Mode,
            FinalisMidi         = req.FinalisMidi,
            Texture             = req.Texture,
            SegmentKind         = req.SegmentKind,
            ClosurePolicy       = MelodicClosurePolicy.PreserveGeneratedEnding,
            CentoReference      = $"corpus closing word@m{req.Mode}",
            EstimatedChronons   = estimatedChronons,
            SemitoneAdjustments = semitoneAdjustments,
            RepercussionCounts  = repercussions,
            Provenance          = contrafactumApplied
                ? WordProvenance.Contrafactum
                : WordProvenance.Generated,
            // Chant role record (D124 chant half): every note is the corpus word's; there is
            // no authored-cell region.
            SupplyRoute         = NoteRoles.ChantNoteOrigin.CorpusClosingWord,
            CellRegionStart     = -1,
            CadentialRole       = req.CadentialRole,
        };
    }

    private static ChantSchematic ProjectFromCell(CellPlacement placement, ChantWordProjectionRequest req)
    {
        // Seam heal (ISS-077 #2): cell-only emission (the no-clean-approach fallback) has
        // no approach to bridge the previous word's tail, so the bare cell opens wherever
        // the catalog put it — a high recitation tail into a low cadence cell can leave a
        // hard seam leap (asset 1-4: Tenor tail D5 → cell E, a seventh). Clamp the cell's
        // opening against the tail to within a fifth (and off any tritone), exactly as the
        // non-cell path does on every realized word. The approach+cell path already clamps
        // via its approach generation, so only this bare-cell fallback needs it here.
        var degrees           = DefaultMelodicSegmentBehavior.ClampOpeningLeapAfterFinalisLanding(
            req.PreviousTailDegree, req.PreviousTailLeapDebt, placement.FinalRelativePitches,
            ModalContract.Get(req.Mode));

        // Cell elaboration (suite dials) on the bare-cell fallback too, AFTER the
        // opening clamp so the elaborated interior decorates the tones actually
        // shipping. Same gate + plain-cell fallback as the splice path, so this
        // path's clean-cadence guarantee is preserved.
        var cellReps          = placement.FinalRelativeRepercussions;
        ImmutableArray<bool> cellInserted;
        bool cellQuickDelivery;
        (degrees, cellReps, cellInserted, cellQuickDelivery) = TryElaborateCell(
            req, ImmutableArray<int>.Empty, degrees, cellReps, ModalContract.Get(req.Mode));

        var accentWeights     = BuildAccentWeights(degrees.Length, req);
        var baseFlags         = BuildNoteFlags(degrees, req);
        var noteFlags         = ContrafactumRhythmBorrower.ApplyToFlags(
            degrees, baseFlags, req.Mode, req.ContrafactumIntraUnit, req.Rng);
        bool contrafactumApplied = !noteFlags.Equals(baseFlags);

        // The bare cell carries only its OWN authored strophic counts (no approach, so no
        // cadential tenor strophicus here). The opening clamp only changes degrees[0]'s
        // value, never the length; elaboration can lengthen the word but returns counts
        // kept parallel (inserted ornaments sound once), so alignment holds either way.
        var repercussions = BuildRepercussionCounts(
            degrees.Length, approachLength: 0, cellReps, cadentialTenorCount: 1, req.Rng);
        var estimatedChronons = EstimateChronons(degrees, noteFlags, req, repercussions);

        var inflectionPolicy = req.InflectionPolicy
            ?? ModalColorPass.DefaultPolicyForMode(req.Mode);
        var semitoneAdjustments = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, noteFlags, ModalContract.Get(req.Mode), inflectionPolicy);

        var cellReq = placement.Request;
        var centoReference = $"cell:{cellReq.Function}/{cellReq.TargetRole}@m{cellReq.Mode}";

        return new ChantSchematic
        {
            Degrees             = degrees,
            AccentWeights       = accentWeights,
            NoteFlags           = noteFlags,
            Mode                = req.Mode,
            FinalisMidi         = req.FinalisMidi,
            Texture             = req.Texture,
            SegmentKind         = req.SegmentKind,
            ClosurePolicy       = MelodicClosurePolicy.PreserveGeneratedEnding,
            CentoReference      = centoReference,
            EstimatedChronons   = estimatedChronons,
            SemitoneAdjustments = semitoneAdjustments,
            RepercussionCounts  = repercussions,
            Provenance          = contrafactumApplied
                ? WordProvenance.Contrafactum
                : WordProvenance.Generated,
            // Chant role record (D124 chant half): the whole word is the
            // authored cell, so the formula region starts at 0.
            SupplyRoute         = NoteRoles.ChantNoteOrigin.AuthoredCell,
            CellRegionStart     = 0,
            CadentialRole       = req.CadentialRole,
            // D282: inserted ornament tones read ElaborationInserted (empty when
            // the cell shipped plain — the region derivation is then exact).
            NoteOrigins         = BuildCellWordOrigins(
                NoteRoles.ChantNoteOrigin.AuthoredCell, 0, degrees.Length, cellInserted),
            // D280 second amendment: see the splice path — same quick-delivery mark.
            OrnamentQuickDelivery = BuildQuickDeliveryMask(
                cellQuickDelivery, 0, degrees.Length, cellInserted)
        };
    }

    private static ImmutableArray<double> BuildAccentWeights(int count, ChantWordProjectionRequest req)
    {
        if (count <= 0)
            return [];

        var weights = new double[count];
        Array.Fill(weights, 0.5);

        var behavior = MelodicSegmentBehaviorRegistry.ForRoleAdjusted(req.SegmentKind, req.CadentialRole);

        if (behavior.FirstAccentWeight is { } firstAccentWeight && count > 0)
            weights[0] = firstAccentWeight;

        if (behavior.FinalAccentWeight is { } finalAccentWeight && count > 0)
            weights[count - 1] = finalAccentWeight;

        // Tier-2 obligation bias (continuity_and_obligation_model.md §5).
        // Modulates the cadential / opening accent based on accumulated scalar
        // pressure. Three guards together keep this safe: (1) a non-null,
        // non-Zero ScalarObligationAtStart (so isolated tests see no change);
        // (2) the master Enabled flag on ObligationBiasParameters.Current
        // (runtime A/B toggle); (3) hard-clamping each final weight to [0,1].
        if (req.ScalarObligationAtStart is { } obligation
            && (obligation.Close > 0 || obligation.Link > 0)
            && ObligationBiasParameters.Current.Enabled)
        {
            var biasParams = ObligationBiasParameters.Current;

            // Closure pressure → boost the final accent on cadential words.
            // Spec §5.1: close_gain = min(O_close, dis_close) / (1 + O_close).
            // We apply a softer version: small additive nudge proportional to
            // accumulated O_close, capped per ObligationBiasParameters.
            if (behavior.FinalCadence && count > 0 && obligation.Close > 0)
            {
                double nudge = Math.Min(
                    biasParams.FinalAccentNudgeCap,
                    obligation.Close * biasParams.FinalAccentNudgeScale);
                weights[count - 1] = Math.Clamp(weights[count - 1] + nudge, 0.0, 1.0);
            }

            // Link pressure → small boost on the opening note for words that
            // start a directed gesture (AccentWordOnFirstNote — currently only
            // Opening category). Smaller cap since link pressure is the weaker
            // of the two and the picker's anchor pathway already shoulders
            // most of the continuity work.
            if (behavior.AccentWordOnFirstNote && count > 0 && obligation.Link > 0)
            {
                double nudge = Math.Min(
                    biasParams.OpeningAccentNudgeCap,
                    obligation.Link * biasParams.OpeningAccentNudgeScale);
                weights[0] = Math.Clamp(weights[0] + nudge, 0.0, 1.0);
            }
        }

        return [.. weights];
    }

    /// <summary>
    /// D462 third and fourth amendments: a word the Profile made with its syllables is marked with
    /// what each note begins — a syllable's first note <see cref="ChantNoteFlags.StartOfSyllable"/>
    /// and <see cref="ChantNoteFlags.StartOfNeume"/>, a neume's first inside a syllable
    /// <see cref="ChantNoteFlags.StartOfNeume"/>, a note inside a neume neither — and its word accent
    /// (<see cref="ChantNoteFlags.AccentWord"/>) on the first note of its accented syllable, in place
    /// of the marks <see cref="BuildNoteFlags"/> gives every word (every note a neume start, the
    /// accent on an opening word's first note). Any other word keeps those marks.
    /// </summary>
    internal static ImmutableArray<ChantNoteFlags> WithSyllables(
        ImmutableArray<ChantNoteFlags> flags, ImmutableArray<int> begins, Structure.Morphology.Profile.SyllablePlan? plan)
    {
        if (begins.IsDefaultOrEmpty || begins.Length != flags.Length) return flags;
        var f = flags.ToArray();
        int syllable = -1;
        for (int i = 0; i < f.Length; i++)
        {
            f[i] &= ~(ChantNoteFlags.StartOfNeume | ChantNoteFlags.StartOfSyllable | ChantNoteFlags.AccentWord);
            if (begins[i] == Structure.Morphology.Profile.NeumeContext.BeginsSyllable)
            {
                syllable++;
                f[i] |= ChantNoteFlags.StartOfSyllable | ChantNoteFlags.StartOfNeume;
                if (plan is not null && syllable < plan.Syllables)
                {
                    if (plan.IsAccented(syllable)) f[i] |= ChantNoteFlags.AccentWord;
                    // a later text word of the unit (an opening or a recitation holds several)
                    if (syllable > 0 && plan.BeginsWord(syllable)) f[i] |= ChantNoteFlags.StartOfWord;
                }
            }
            else if (begins[i] == Structure.Morphology.Profile.NeumeContext.BeginsNeume)
                f[i] |= ChantNoteFlags.StartOfNeume;
        }
        return [.. f];
    }

    private static ImmutableArray<ChantNoteFlags> BuildNoteFlags(ImmutableArray<int> degrees, ChantWordProjectionRequest req)
    {
        int count = degrees.Length;
        if (count <= 0)
            return [];

        var flags = new ChantNoteFlags[count];

        flags[0] |= ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume;

        for (int i = 1; i < count; i++)
            flags[i] |= ChantNoteFlags.StartOfNeume;

        var behavior = MelodicSegmentBehaviorRegistry.ForRoleAdjusted(req.SegmentKind, req.CadentialRole);

        if (behavior.AccentWordOnFirstNote)
            flags[0] |= ChantNoteFlags.AccentWord;

        if (behavior.FinalCadence)
        {
            flags[count - 1] |= ChantNoteFlags.CadenceFinal;
        }
        else if (behavior.InternalCadence)
        {
            flags[count - 1] |= ChantNoteFlags.CadenceInternal;
        }
        else if (degrees[count - 1] == 0)
        {
            // A word-final landing ON THE FINAL always reads as cadential —
            // deterministic, not the former 0.80 coin flip (2026-06-10, user obs:
            // the 20% unflagged case left a pseudo-metric "cadence" on the final
            // a bare eighth note long). Removing the rng draw also stops burning a
            // stream value on a flag decision.
            flags[count - 1] |= ChantNoteFlags.CadenceConfinal;
        }

        // Tenor-cadence refinement (imperfect cadence on the modal tuba).
        // When the word realizes a resolved cell whose slot targets
        // CellTargetRole.Tenor, and the realized tail actually equals the
        // cell's authored final pitch, promote the cadence flag pattern
        // to CadenceConfinal | CadenceTenor. This mirrors the corpus
        // parser's PromotePitchSignificantCadences (see ChantCorpus.cs):
        //   - CadenceTenor (Priority 2 in PseudoMetricRhythmAllocator) gives
        //     the imperfect-cadence multiplier (1.75×) instead of the
        //     structural phrase-end multiplier (2.0× via Confinal).
        //   - CadenceConfinal carries structural significance for consumers
        //     like SchematicProcessor's cadence mask, which does not include
        //     CadenceTenor in its flag-migration logic.
        // Strict-musicology note: "Confinal" here is used in the loose
        // cadential-practice sense (phrase-end medial cadence), not the
        // strict affinity-doctrine sense. CadenceTenor is the pitch-specific
        // refinement that captures the tuba landing.
        if (req.PlannedCellPlacement is { Outcome: CellPlacementOutcome.Resolved } tenorCell
            && tenorCell.Request.TargetRole == CellTargetRole.Tenor
            && !tenorCell.FinalRelativePitches.IsDefaultOrEmpty
            && degrees[count - 1] == tenorCell.FinalRelativePitches[^1])
        {
            var f = flags[count - 1];
            if ((f & ChantNoteFlags.CadenceInternal) != 0)
            {
                f = (f & ~ChantNoteFlags.CadenceInternal) | ChantNoteFlags.CadenceConfinal;
            }
            flags[count - 1] = f | ChantNoteFlags.CadenceTenor;
        }

        return [.. flags];
    }

    private static ulong EstimateChronons(
        ImmutableArray<int> degrees,
        ImmutableArray<ChantNoteFlags> noteFlags,
        ChantWordProjectionRequest req,
        ImmutableArray<int> repercussionCounts = default,
        MelodicClosurePolicy closurePolicy = MelodicClosurePolicy.PreserveGeneratedEnding)
    {
        int noteCount = degrees.Length;
        if (noteCount <= 0)
            return 0;

        // Repercussion (strophic) expansion: a count-N degree is SOUNDED N times, each
        // ~a full note-value (the MULTIPLY model), so the estimate — and through it the
        // word's proportional budget share — must count the extra soundings. Expand the
        // degrees/flags with the SAME helper SchematicProcessor uses, so the estimate
        // equals the post-expansion allocation footprint (no estimate/emission drift).
        // D278 as amended: the realization ADDS FinalSoundingExtensionChronons to the
        // last sounding of every repercussion run of FinalSoundingExtensionMinimumCount
        // or more. The increment is absolute, so the mirror here is EXACT in both
        // branches: per extended run, the estimate grows by exactly the added chronons.
        // Increment 0 (pre-D278 recipes) adds nothing.
        var repExtParams = Structure.RepercussionArticulationParameters.Current;
        int extendedRuns = repExtParams.FinalSoundingExtensionChronons > 0
            ? Structure.RepercussionExpansion.CountExtendedRuns(
                repercussionCounts, repExtParams.FinalSoundingExtensionMinimumCount)
            : 0;

        if (Structure.RepercussionExpansion.HasExpansion(repercussionCounts))
        {
            var (sIdx, subIdx) = Structure.RepercussionExpansion.BuildIndexMaps(repercussionCounts, noteCount);
            degrees = [.. Structure.RepercussionExpansion.ExpandValues(degrees, sIdx)];
            if (!noteFlags.IsDefaultOrEmpty)
                noteFlags = [.. Structure.RepercussionExpansion.ExpandFlags(noteFlags, sIdx, subIdx)];
            noteCount = degrees.Length;
        }

        // The bridge notes a word ending away from the final is given — only under
        // ForceFinalis (SchematicProcessor.ApplyClosurePolicy); a word whose ending is kept as
        // made gets none. D481: counting them for every word made a one-note recitation word
        // ending two steps above the final an estimate of three eighths, all of them its one
        // note's under Solesmes and Semiological, and stretched every such word there.
        int bridgeNoteCount = closurePolicy == MelodicClosurePolicy.ForceFinalis && degrees[^1] != 0
            ? Math.Abs(degrees[^1])
            : 0;

        if (PseudoMetricRhythmAllocator.Parameters.PseudoMetric
            && !noteFlags.IsDefaultOrEmpty)
        {
            // Pass `degrees` through so the estimator's mirror of
            // EnforceLeapFulfillmentAgogic sees the same intervals the
            // allocator will see — without it the estimator can't predict
            // post-leap lengthening on cadence terminals.
            ulong baseDuration = PseudoMetricRhythmAllocator.EstimatePseudoMetricChronons(
                noteFlags, noteCount, req.Texture, degrees, req.Mode);
            baseDuration += (ulong)bridgeNoteCount * ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
            if (extendedRuns > 0)
                baseDuration += (ulong)extendedRuns * repExtParams.FinalSoundingExtensionChronons;
            return baseDuration;
        }

        int neumeCount = 0;
        if (!noteFlags.IsDefaultOrEmpty)
        {
            for (int i = 0; i < noteFlags.Length; i++)
            {
                if ((noteFlags[i] & ChantNoteFlags.StartOfNeume) != 0)
                    neumeCount++;
            }
        }

        if (neumeCount == 0)
            neumeCount = noteCount;

        ulong basePerNeume = req.Texture switch
        {
            TextureState.Recitative => ChrononTime.CHRONONS_PER_EIGHTH_NOTE,
            TextureState.SemiOrnate => ChrononTime.CHRONONS_PER_EIGHTH_NOTE * 3 / 2,
            TextureState.Ornate     => ChrononTime.CHRONONS_PER_QUARTER_NOTE,
            _                       => ChrononTime.CHRONONS_PER_EIGHTH_NOTE * 3 / 2
        };

        ulong total = (ulong)(neumeCount + bridgeNoteCount) * basePerNeume;

        // D278 mirror for the proportional branch (see the strict branch above).
        if (extendedRuns > 0)
            total += (ulong)extendedRuns * repExtParams.FinalSoundingExtensionChronons;

        var behavior = MelodicSegmentBehaviorRegistry.ForRoleAdjusted(req.SegmentKind, req.CadentialRole);
        if (behavior.CadentialChrononMultiplier > 0)
            total += (ulong)(basePerNeume * behavior.CadentialChrononMultiplier);

        // D481: a one-note word keeps an ordinary note's estimate; the quarter floor is for words
        // of several notes.
        return noteCount == 1 ? total : Math.Max(total, ChrononTime.CHRONONS_PER_QUARTER_NOTE);
    }
}
