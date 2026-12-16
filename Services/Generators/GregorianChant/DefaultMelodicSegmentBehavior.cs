using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Default executable behavior covering the centonize → corpus-word-query →
/// stochastic fallback chain. This mirrors the legacy
/// <c>ChantWordProjector.TryRealize</c> control flow exactly so that routing
/// every <see cref="MelodicSegmentKind"/> through the dispatcher is
/// byte-identical to the pre-refactor projector path.
///
/// Per-kind variation is already fully expressed through
/// <see cref="MelodicSegmentBehavior"/> metadata (closure policy, cadence
/// flags, ascent bias, functional kind, etc.), which this behavior reads
/// through <see cref="MelodicSegmentRequest.Behavior"/>. Kinds that need a
/// genuinely divergent realization path can register a specialized
/// <see cref="IMelodicSegmentBehavior"/> with the dispatcher; today none do.
/// </summary>
public class DefaultMelodicSegmentBehavior : IMelodicSegmentBehavior
{
    public DefaultMelodicSegmentBehavior(MelodicSegmentKind kind)
    {
        Kind = kind;
    }

    public MelodicSegmentKind Kind { get; }

    public virtual MelodicSegmentResult Generate(MelodicSegmentRequest request)
    {
        // ── Formula memory hit path ─────────────────────────────────────
        // For recurring kinds (opening cells, respond formulae, strophic
        // modules, melodic rhymes, thematic terminations, differentiae) the
        // first realization of a (kind, mode, role) tuple is captured and
        // every subsequent occurrence within the same run reuses the stored
        // degree shape. Non-recurring kinds, or requests without a memory /
        // role id, fall through to the normal realization chain unchanged.
        var memoryKey = TryBuildMemoryKey(request);

        if (memoryKey is { } hitKey
            && request.FormulaMemory is { } memory
            && memory.TryGet(hitKey, out var cached))
        {
            return new MelodicSegmentResult
            {
                Degrees = cached.Degrees,
                RepercussionCounts = cached.RepercussionCounts,
                CentoReference = cached.CentoReference ?? request.CentoReference,
                ClosurePolicy = cached.ClosurePolicy,
                WasFormulaMemoryHit = true,
                Route = NoteRoles.ChantNoteOrigin.FormulaMemoryReplay
            };
        }

        var realized = Realize(request);
        var degrees = realized.Degrees;
        var flatClasses = realized.FlatClasses;
        var route = realized.Route;
        // The degrees as born from realization: every transform below is either
        // note-count-neutral value editing (opening clamp, tenor decoration,
        // contour-window nudges) or a whole-word replacement that clears the
        // color explicitly, so ONE positional value-diff against this snapshot
        // at the end maintains the stored color exactly — a changed note is no
        // longer the corpus note and drops to None.
        var bornDegrees = degrees;
        var closurePolicy = request.Behavior.ClosurePolicy;

        // Wide-leap clamp at the word boundary.
        //
        // When the prior word ended at or below the finalis (a typical soft
        // cadence landing) and the realized opening note leaps a fifth or
        // more above that tail, the join sounds like an unmotivated re-anchor
        // rather than a continuation. The realization chain (centonization /
        // corpus / stochastic) already considers the previous tail as a soft
        // ranking signal, but it can still produce wide openings — especially
        // when the centonization picker falls through to length-only choice
        // or the stochastic generator selects a high opening pitch unaware of
        // the join.
        //
        // We clamp the opening note to within a diatonic fourth (3 scale
        // steps) of the previous tail, preserving the original direction.
        // The remainder of the word is left intact so internal motion and
        // closure shape are unchanged. Degree count is preserved so the
        // downstream NoteFlags / AccentWeights / SemitoneAdjustments arrays
        // remain length-aligned.
        //
        // Gated on PreviousTailDegree <= 0 (at or below finalis): the issue
        // is the leap UP from a finalis-adjacent landing. Mid-ambitus joins
        // are not clamped because they don't exhibit the same re-anchor
        // artifact. Additionally (2026-06-10), when the previous tail ARRIVED
        // BY A LEAP still pending compensation, the join is clamped much
        // tighter regardless of register — see the helper.
        degrees = ClampOpeningLeapAfterFinalisLanding(
            request.PreviousTailDegree, request.PreviousTailLeapDebt, degrees,
            ModalContract.Get(request.Mode));

        // ── Gesture-shape gate (CONTOUR-SYM-02 + CONTOUR-CIRC-01) ──
        // The walker polices its shapes note-by-note, but the centonization /
        // corpus paths can assemble a whole word that is a near-mirror palindrome
        // (melody-5 mm. 35–36: Cauda F-A-G-F-E-G-A-F — at conjunct dial 1 the
        // walker provably cannot emit that figure, so it arrived via a fragment)
        // or an off-tenor circling figure (the melody-7 D-C-D-E-D class, ISS-050).
        // Single-authority discipline (grammar settlement §4 — no grandfathering):
        // whatever path realized a forbidden gesture, re-walk the word
        // stochastically (the chain's existing terminal fallback) and keep the
        // re-walk when it is clean; otherwise fall through unchanged, surfaced in
        // the Inspector. The gate runs BEFORE the formula-memory store so a
        // recurring role never memorizes the shape.
        var centoReference = request.CentoReference;
        var gateContract = ModalContract.Get(request.Mode);
        bool isRecitation = request.SegmentKind.GetCategory() == MelodicSegmentCategory.Sustained;
        bool isCadential = request.Behavior.RequiresCadence;

        // ── Tenor decoration (the generalised flex) ─────────────────────
        // Turn some plateau (reciting-tone) notes into modally-licit neighbour
        // figures, with the density defaulted by the inherited/overrideable
        // texture. Recitation words only; note-count-neutral so the downstream
        // NoteFlags / AccentWeights / budget arrays stay length-aligned. Runs
        // BEFORE the gesture-gate below so the decorated shape still answers to the
        // grammar (tenor-centred circling is licit by construction), and BEFORE the
        // formula-memory store so a recurring tenor role memorizes its decorated
        // shape.
        //
        // Density comes from the unit's tenor pitch-ornamentation slider, set
        // ambiently for the unit's generation (TenorOrnamentationParameters) — NOT
        // from the texture, which is now a separate (general-ornamentation) axis.
        //
        // The decoration draws from a LOCAL rng seeded deterministically from the
        // realized degrees — NOT request.Rng. The word's rng stream is shared with
        // the rest of the phrase, so consuming from it here would shift every
        // following word's walk (e.g. breaking a downstream medial-landing snap).
        // Seeding off the degree content keeps decoration reproducible while leaving
        // the shared stream — and thus every other word — byte-identical.
        double tenorPitchDensity = Stochastic.TenorOrnamentationParameters.PitchDensity;
        if (isRecitation && !degrees.IsDefaultOrEmpty && tenorPitchDensity > 0.0)
        {
            var decorationRng = new Random(
                TenorDecorationGrammar.DeriveSeed(degrees, request.Mode));
            degrees = TenorDecorationGrammar.Decorate(
                degrees, tenorPitchDensity, gateContract, decorationRng);
        }

        // Triad-outline suppression (ISS-061): an opening HEAD or a cadence TAIL that
        // arpeggiates the tonic triad (final+third+fifth) reads as tonal, not modal. The
        // active position strength is a DIRECTIONAL GRADIENT (0 none → 0.5 descending cells
        // only → 1.0 all directions): a DESCENDING spell to the final like A-F-E-D is
        // suppressed from 0.5, while an ASCENDING rise to the tenor like the D-F-G-a
        // intonation is spared until the strength climbs past 0.5. Opening uses the head
        // window, a cadence the tail window. We decide ONLY when an outline is actually
        // present, and draw the probability only when it is partial — so a word with no
        // outline (and a certain/none probability) consumes no RNG and stays byte-identical.
        bool isOpeningWord = request.SegmentKind.GetCategory() == MelodicSegmentCategory.Opening;
        double triadStrength = isCadential
            ? TriadOutlineParameters.ActiveCadenceStrength
            : isOpeningWord ? TriadOutlineParameters.ActiveOpeningStrength : 0.0;
        bool triadAtStart = isOpeningWord && !isCadential;
        bool suppressTriad = false;
        if (triadStrength > 0.0
            && MelodicGrammarAnalyzer.ContainsTonicTriadOutline(degrees, TriadOutlineParameters.WindowSize, triadAtStart))
        {
            int triadCount = System.Math.Min(TriadOutlineParameters.WindowSize, degrees.Length);
            int triadLo = triadAtStart ? 0 : degrees.Length - triadCount;
            bool descending = degrees[triadLo] > degrees[triadLo + triadCount - 1];
            double p = TriadOutlineParameters.SuppressionProbability(triadStrength, descending);
            suppressTriad = p > 0.0 && (p >= 1.0 || request.Rng.NextDouble() < p);
        }

        bool Offends(ImmutableArray<int> seq, ImmutableArray<StoredFlatClass> seqColor) =>
            MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(seq)
            || MelodicGrammarAnalyzer.ContainsUnlicensedCircling(seq, gateContract)
            // Framed tritone (ISS-057): an arch apex a tritone above the valley that
            // launched it — INTRA-word here (an authored cento/corpus word carrying
            // the frame); the re-walk via TryStochastic threads PreviousContourLowDegree,
            // so it also heals the cross-word frame when the re-walk inherits a valley.
            // D239 (his "option 2"): the frame is measured on the notes as they
            // will SOUND — the gate consults the modal-color pass (with the
            // word's stored corpus color as evidence), so a figure whose B the
            // pass sings flat is not rejected for a tritone that never sounds.
            || MelodicGrammarAnalyzer.ContainsFramedTritone(seq, gateContract,
                    ModalColorPass.GateSoundingAdjustments(request.Mode, seq, seqColor))
            // Double-fifth bounce (ISS-058): a fifth answered by a contrary fifth that
            // does not then descend ≥4 strictly (terminal-cadence-exempt) is unsettled;
            // re-walk into a settled cadence (the walker never emits a bounce itself).
            || MelodicGrammarAnalyzer.ContainsUnresolvedFifthBounce(seq, gateContract, isCadential)
            // Sub-final overshoot (ISS-053) is a recitation-register fault — idiomatic
            // outside a Sustained word, so scoped to one here. The re-walk fallback
            // applies the walker's own recitation floor, so it comes back clean.
            || (isRecitation && MelodicGrammarAnalyzer.ContainsSubfinalOvershoot(seq, gateContract))
            // Tonic-triad outline (ISS-061): forbidden in the opening head / final cadence
            // tail, softly suppressed at medial cadences. Re-walk away from the arpeggio.
            || (suppressTriad && MelodicGrammarAnalyzer.ContainsTonicTriadOutline(
                    seq, TriadOutlineParameters.WindowSize, triadAtStart))
            // Cross-word seam arpeggio (ISS-061): the previous word's tail + this word's
            // first two notes spell a FOREIGN triad across the join (asset "1" mm. 32–33,
            // the recitation-tail C into the Termination's F-A = the F-major C-F-A rising to
            // the tenor). Each word is clean alone and the within-word gate can't see the
            // seam; catch it here and re-walk the head away from the arpeggio. Foreign-only,
            // so the modal intonation D-F-A is spared.
            || MelodicGrammarAnalyzer.SeamOutlinesForeignTriad(
                    request.PreviousTailDegree, seq, gateContract);

        if (Offends(degrees, flatClasses.MaintainedAcross(bornDegrees, degrees)))
        {
            var rewalked = ClampOpeningLeapAfterFinalisLanding(
                request.PreviousTailDegree, request.PreviousTailLeapDebt,
                TryStochastic(request), gateContract);

            if (!rewalked.IsDefaultOrEmpty
                && !Offends(rewalked, ImmutableArray<StoredFlatClass>.Empty))
            {
                degrees = rewalked;
                centoReference = null; // provenance honesty: no longer the fragment
                route = NoteRoles.ChantNoteOrigin.StochasticWalker; // same honesty for the origin
                // Whole-word replacement: the stored corpus color died with the
                // fragment (a coincidentally equal-length re-walk must not
                // inherit it through the positional diff).
                flatClasses = ImmutableArray<StoredFlatClass>.Empty;
            }
            else
            {
                TraceLogger.LogInspectorEvent(
                    "GrammarCheck",
                    $"CONTOUR gesture-gate fall-through: {request.SegmentKind} word " +
                    $"[{string.Join(",", degrees)}] kept — re-walk unavailable or also offends.");
            }
        }

        // ── ISS-071 Stage 2 — entry/target window enforcement (always on since D463) ──
        // The fine phrase type declares WHERE its phrase opens (entry window) and lands
        // (target window); the coarse segment realization ignores both. Nudge the bound
        // word's boundary note into its window when that can be done without introducing
        // an illegal interval. (The Fine contour box that gated it was removed by D463.)
        // Runs BEFORE the formula-memory store so a recurring role memorizes the corrected
        // shape, not the off-contract one. (The Ascent/Descent MANNER is Stage 3, not here.)
        if (request.PhraseContract is { } phraseContract
            && !degrees.IsDefaultOrEmpty)
        {
            // D525 (2026-11-18): an ordinary (Body) word the walker made to open a phrase keeps
            // the first note it drew from the corpus's phrase openings; the entry window does not
            // move it (the plan makes every inner phrase Progressive, whose window is the reciting
            // tone). Its target window, when it is also the phrase's last word, still binds.
            if (phraseContract.BindsEntry
                && request.SegmentKind == MelodicSegmentKind.Body
                && route == NoteRoles.ChantNoteOrigin.StochasticWalker
                && Stochastic.WalkerParameters.Current.OrdinaryWords.OpeningNoteFromCorpus)
                phraseContract = phraseContract with
                {
                    WordPosition = phraseContract.BindsTarget
                        ? Modal.PhraseWordPosition.Last
                        : Modal.PhraseWordPosition.Interior
                };
            degrees = EnforceContourWindows(phraseContract, degrees, gateContract);
        }

        // ── Recitation-dial unification (ISS-078 Stream B) ──
        // A STOCHASTIC recitation forces repeated reciting-tone soundings (the repercussion
        // dial's forcing path). Collapse those runs into a clean, unison-free SKELETON +
        // per-note counts, so the schematic, shape-memory and conformance see one tenor note
        // "×N" rather than N repeats; realization re-expands to the SAME N soundings (identical
        // pitches and durations, plus the strophic accent lift). Scoped to a free WALK
        // (Hint == Stochastic) only — the centonization path fills a recitation with authentic
        // corpus fragments whose repeats are the authenticity (ISS-078 B5: cento path
        // unchanged), so those are never collapsed. No repeats ⇒ empty counts ⇒ byte-identical.
        // Runs BEFORE the formula-memory store so a recurring recitation role memorizes the
        // clean skeleton.
        var repercussionCounts = ImmutableArray<int>.Empty;
        if (isRecitation && request.Hint == RealizationHint.Stochastic && !degrees.IsDefaultOrEmpty)
        {
            var (skeleton, counts) = Structure.RepercussionExpansion.Collapse(degrees);
            if (!counts.IsDefaultOrEmpty)
            {
                degrees = skeleton;
                repercussionCounts = counts;
            }
        }

        if (memoryKey is { } storeKey
            && request.FormulaMemory is { } store
            && !degrees.IsDefaultOrEmpty)
        {
            store.Store(storeKey, new FormulaMotive
            {
                Kind = request.SegmentKind,
                Mode = request.Mode,
                Degrees = degrees,
                RepercussionCounts = repercussionCounts,
                ClosurePolicy = closurePolicy,
                CentoReference = centoReference,
                Provenance = ProvenanceFor(request)
            });
        }

        return new MelodicSegmentResult
        {
            Degrees = degrees,
            RepercussionCounts = repercussionCounts,
            FlatClasses = flatClasses.MaintainedAcross(bornDegrees, degrees),
            CentoReference = centoReference,
            ClosurePolicy = closurePolicy,
            Route = route
        };
    }

    // ── ISS-071 Stage 2 — entry/target window enforcement ──
    // The phrase's FIRST word opens the phrase, its LAST word closes it (BindsEntry /
    // BindsTarget on the contract). Nudge that boundary note into the type's resolved
    // window when the move keeps the adjoining interval legal (no leap past a third, no
    // tritone) — conservative on purpose, so we never trade an off-window opening for an
    // angular one. When the safe nudge is unavailable the note is left as realized and the
    // conformance analyzer still surfaces it. Internal for direct testing.
    internal static ImmutableArray<int> EnforceContourWindows(
        PhraseRealizationContract contract, ImmutableArray<int> degrees, ModalContract modal)
    {
        if (degrees.IsDefaultOrEmpty)
            return degrees;

        if (contract.BindsEntry && !contract.Entry.IsSatisfiedBy(degrees[0]))
        {
            int nudged = Math.Clamp(degrees[0], contract.Entry.MinPitch, contract.Entry.MaxPitch);
            if (nudged != degrees[0]
                && (degrees.Length == 1 || IsLegalBoundaryInterval(nudged, degrees[1], modal)))
                degrees = degrees.SetItem(0, nudged);
        }

        // D532: the phrase's last note is no longer nudged into the type's target window unless
        // the Walker's "Pull a phrase's last note into its window" is on (off at start).
        if (contract.BindsTarget && !contract.Target.IsSatisfiedBy(degrees[^1])
            && Stochastic.WalkerParameters.Current.WordEndings.PullPhraseEndIntoWindow)
        {
            int last = degrees.Length - 1;
            int nudged = Math.Clamp(degrees[last], contract.Target.MinPitch, contract.Target.MaxPitch);
            if (nudged != degrees[last]
                && (degrees.Length == 1 || IsLegalBoundaryInterval(degrees[last - 1], nudged, modal)))
                degrees = degrees.SetItem(last, nudged);
        }

        return degrees;
    }

    // A boundary nudge is allowed only when the new interval against the adjacent note is
    // at most a third (degree distance ≤ 2) and not a tritone — the same conservatism the
    // opening-leap clamp uses, so enforcement never introduces an angular join.
    private static bool IsLegalBoundaryInterval(int a, int b, ModalContract modal)
        => Math.Abs(b - a) <= 2 && !modal.IsTritone(a, b);

    private static FormulaMemoryKey? TryBuildMemoryKey(MelodicSegmentRequest request)
    {
        if (request.FormulaMemory is null)
            return null;
        if (!FormulaMemory.RecurringKinds.Contains(request.SegmentKind))
            return null;
        if (string.IsNullOrEmpty(request.FormulaRoleId))
            return null;

        return new FormulaMemoryKey(request.SegmentKind, request.Mode, request.FormulaRoleId);
    }

    private static FormulaMotiveProvenance ProvenanceFor(MelodicSegmentRequest request)
    {
        if (request.SegmentKind == MelodicSegmentKind.ConjunctiveClosure)
            return FormulaMotiveProvenance.Differentia;

        return request.Hint switch
        {
            RealizationHint.Centonize => FormulaMotiveProvenance.Centonized,
            RealizationHint.CorpusWordQuery => FormulaMotiveProvenance.Corpus,
            RealizationHint.Stochastic => FormulaMotiveProvenance.Stochastic,
            _ => FormulaMotiveProvenance.Unknown,
        };
    }

    /// <summary>
    /// A realized degree line together with its per-note stored modal color
    /// (D235(1)): corpus-copied material carries the source melody's flat
    /// classes, length-aligned with the degrees; walker output and everything
    /// else carries an empty array. The color never changes the degrees — the
    /// modal-color pass weighs it at realization (D236(4)).
    /// </summary>
    private readonly record struct ColoredLine(
        ImmutableArray<int> Degrees,
        ImmutableArray<StoredFlatClass> FlatClasses)
    {
        public static ColoredLine Uncolored(ImmutableArray<int> degrees)
            => new(degrees, ImmutableArray<StoredFlatClass>.Empty);
        public bool IsDefaultOrEmpty => Degrees.IsDefaultOrEmpty;

        /// <summary>The supply route that produced these degrees (the chant
        /// role-record origin) — threaded out to the segment result.</summary>
        public NoteRoles.ChantNoteOrigin Route { get; init; }
    }

    private static ColoredLine Realize(MelodicSegmentRequest request)
    {
        // D288: with quotation disabled (the standing default), the verbatim
        // corpus routes are never consulted — every hint that would reach them
        // resolves to the stochastic walker instead.
        bool quotation = CorpusQuotationPolicy.QuotationEnabled;

        // Explicit cento reference always tried first.
        if (quotation && request.CentoReference is not null && request.FragmentPicker is not null)
        {
            var fragment = PickFragment(request);

            if (fragment is not null
                && AcceptAuthored(request, fragment.Degrees, FragmentClasses(fragment)))
                return new ColoredLine(fragment.Degrees, FragmentClasses(fragment))
                    { Route = NoteRoles.ChantNoteOrigin.CorpusFragment };
        }

        return request.Hint switch
        {
            RealizationHint.Centonize when !quotation => ColoredLine.Uncolored(TryStochastic(request))
                with { Route = NoteRoles.ChantNoteOrigin.StochasticWalker },
            RealizationHint.CorpusWordQuery when !quotation
                => ColoredLine.Uncolored(TryStochastic(request))
                    with { Route = NoteRoles.ChantNoteOrigin.StochasticWalker },
            RealizationHint.Centonize => CentonizeOrFallback(request),
            // The corpus-word-query path draws from the DataAnalytics hydrator,
            // whose candidates carry no source-melody reference — stored color
            // is unavailable there (stated D236 limitation); the modal-color
            // pass still colors those words by its rules in situ.
            RealizationHint.CorpusWordQuery => ColoredLine.Uncolored(TryCorpusWordQuery(request))
                with { Route = NoteRoles.ChantNoteOrigin.CorpusWordQuery },
            RealizationHint.Stochastic => ColoredLine.Uncolored(TryStochastic(request))
                with { Route = NoteRoles.ChantNoteOrigin.StochasticWalker },
            RealizationHint.Any => TryAnyAvailable(request),
            _ => ColoredLine.Uncolored(ImmutableArray<int>.Empty)
        };
    }

    /// <summary>
    /// A fragment's stored color, defensively length-checked against its
    /// degrees: misaligned evidence is absent evidence.
    /// </summary>
    private static ImmutableArray<StoredFlatClass> FragmentClasses(CentoFragment fragment)
        => !fragment.FlatClasses.IsDefaultOrEmpty
           && fragment.FlatClasses.Length == fragment.Degrees.Length
            ? fragment.FlatClasses
            : ImmutableArray<StoredFlatClass>.Empty;

    private static ColoredLine CentonizeOrFallback(MelodicSegmentRequest request)
    {
        // TRIAL: 2025-12-09 syllabic-centonization-routing
        // When the request opts in and a SyllabicCentonizer is supplied, route
        // through the new syllable-driven path. Exhaustion (visible flag) is
        // logged and degrades to the legacy chain so the user can compare both
        // outputs without losing realizations during the trial period.
        if (request.UseSyllabicCentonization && request.SyllabicCentonizer is not null)
        {
            var syllabic = TrySyllabicCentonize(request);
            if (!syllabic.IsDefaultOrEmpty)
                return syllabic with { Route = NoteRoles.ChantNoteOrigin.CorpusFragment };
        }

        var result = TryCentonize(request);
        if (!result.IsDefaultOrEmpty)
            return result with { Route = NoteRoles.ChantNoteOrigin.CorpusFragment };

        return ColoredLine.Uncolored(TryStochastic(request))
            with { Route = NoteRoles.ChantNoteOrigin.StochasticWalker };
    }

    private static ColoredLine TrySyllabicCentonize(MelodicSegmentRequest request)
    {
        var centonizer = request.SyllabicCentonizer;
        if (centonizer is null) return ColoredLine.Uncolored(ImmutableArray<int>.Empty);

        // Provisional head/tail wiring:
        //   head ← PreviousTailDegree (so this word starts where the prior word ended)
        //   tail ← EndAnchorDegree ?? NextWordOpeningHint
        // For an absolute first word with neither end known, callers will have
        // to seed PreviousTailDegree with an InitialNoteHeuristic pick before
        // reaching the dispatcher; that wiring lives upstream and is not
        // material to the routing decision here.
        int? head = request.PreviousTailDegree;
        int? tail = request.EndAnchorDegree ?? request.NextWordOpeningHint;

        if (head is null && tail is null)
            return ColoredLine.Uncolored(ImmutableArray<int>.Empty);

        const int MinSyllableLength = 2;
        const int MaxSyllableLength = 8;
        const int JoinTolerance = 1;
        const int MaxSyllables = 8;

        try
        {
            var word = centonizer.BuildWord(
                new Centonization.Syllabic.WordRequest(
                    Mode: request.Mode,
                    HeadDegree: head,
                    TailDegree: tail,
                    MinSyllableLength: MinSyllableLength,
                    MaxSyllableLength: MaxSyllableLength,
                    JoinTolerance: JoinTolerance,
                    MaxSyllables: MaxSyllables),
                request.Rng);

            var builder = ImmutableArray.CreateBuilder<int>();
            var classBuilder = ImmutableArray.CreateBuilder<StoredFlatClass>();
            for (int i = 0; i < word.Syllables.Length; i++)
            {
                var slice = word.Syllables[i];
                builder.AddRange(slice.Degrees);
                // D235(1): each slice back-references its source melody and note
                // range, so its stored color derives at the point of copy from
                // the WHOLE melody's class array (the inference window crosses
                // slice boundaries). Misaligned → None-filled for this slice.
                classBuilder.AddRange(SliceClasses(slice));
            }

            var degrees = builder.ToImmutable();
            var classes = classBuilder.ToImmutable();
            return AcceptAuthored(request, degrees, classes)
                ? new ColoredLine(degrees, classes)
                : ColoredLine.Uncolored(ImmutableArray<int>.Empty);
        }
        catch (Centonization.Syllabic.CentonizationExhaustedException ex)
        {
            TraceLogger.LogInspectorEvent(
                "SyllabicCentonization",
                $"Exhausted: {ex.Message}");
            return ColoredLine.Uncolored(ImmutableArray<int>.Empty);
        }
    }

    /// <summary>
    /// A syllable slice's stored color (D235(1)), derived from its source
    /// melody's cached class array by the slice's own note range. None-filled
    /// (length-aligned) when the class array is misaligned with the source's
    /// stored degrees or the range is out of bounds.
    /// </summary>
    private static ImmutableArray<StoredFlatClass> SliceClasses(Centonization.Syllabic.SyllableSlice slice)
    {
        var source = slice.SourceMelody;
        int start = slice.PitchStartIndex, end = slice.PitchEndIndex;
        if (source is not null
            && start >= 0 && end <= source.RelativeSteps.Length && end - start == slice.Degrees.Length)
        {
            var classes = VolpianoFlatMapService.Instance.GetFlatClasses(source);
            if (classes.Length == source.RelativeSteps.Length)
                return ImmutableArray.CreateRange(classes.Skip(start).Take(end - start));
        }
        return ImmutableArray.Create(new StoredFlatClass[slice.Degrees.Length]);
    }

    private static ColoredLine TryCentonize(MelodicSegmentRequest request)
    {
        if (request.FragmentPicker is null)
            return ColoredLine.Uncolored(ImmutableArray<int>.Empty);

        var fragment = PickFragment(request);

        if (fragment is null)
            return ColoredLine.Uncolored(ImmutableArray<int>.Empty);

        // Recitation concatenation (2026-06-18): the cento in its literal sense. When a
        // single authentic fragment can't cover a LONG recitation slot (or sits far from
        // the dial's tenor-fraction), assemble several fragments — spending the dial's
        // tenor-note budget across the pieces while threading seams — rather than stretch
        // one fragment or fall back to the synthetic walker. Gated to Sustained words with
        // a real length target, and only when the single pick is inadequate, so short
        // words and every non-recitation slot keep the existing single-fragment path.
        if (request.SegmentKind.GetCategory() == MelodicSegmentCategory.Sustained
            && RecitationPickInadequate(request, fragment.Degrees))
        {
            var assembled = TryCentonizeConcatenated(request, fragment);
            if (!assembled.IsDefaultOrEmpty
                && AcceptAuthored(request, assembled.Degrees, assembled.FlatClasses))
                return assembled;
            // else: fall through to the single fragment below (or its rejection).
        }

        return AcceptAuthored(request, fragment.Degrees, FragmentClasses(fragment))
            ? new ColoredLine(fragment.Degrees, FragmentClasses(fragment))
            : ColoredLine.Uncolored(ImmutableArray<int>.Empty);
    }

    /// <summary>
    /// A recitation's single best fragment is "inadequate" — worth trying a concatenated
    /// cento for — when the slot has a real, non-trivial length target and the fragment
    /// either falls materially short of it or sits beyond <see cref="ConcatShareTolerance"/>
    /// from the requested tenor fraction. The <see cref="ConcatMinTarget"/> floor keeps the
    /// common (short) recitation on the single-fragment path; concatenation is reserved for
    /// long recitations no single chunk covers.
    /// </summary>
    private static bool RecitationPickInadequate(MelodicSegmentRequest request, ImmutableArray<int> degrees)
    {
        int target = request.TargetDegreeCount;
        if (target < ConcatMinTarget || degrees.IsDefaultOrEmpty)
            return false;

        if (degrees.Length < target * ConcatLengthShortfallFactor)
            return true;

        double share = TenorShareOf(degrees, request.Mode);
        return Math.Abs(share - RepercussionParameters.Dial) > ConcatShareTolerance;
    }

    /// <summary>
    /// Assembles a recitation word from multiple cento fragments, starting with the
    /// already-picked <paramref name="seed"/> and appending further fragments until the
    /// length target is met (or the fragment cap is hit). Each subsequent pick threads the
    /// running tail for seam smoothness and aims its tenor share at the REMAINING dial
    /// budget — <c>dial·target − tenorNotesSoFar</c> over the notes still owed — so the
    /// assembled whole lands near the dial even when no single fragment does. Returns empty
    /// when nothing could be appended (caller falls back to the single fragment).
    /// </summary>
    private static ColoredLine TryCentonizeConcatenated(MelodicSegmentRequest request, CentoFragment seed)
    {
        var picker = request.FragmentPicker!;
        int target = request.TargetDegreeCount;
        double dial = RepercussionParameters.Dial;
        int mode = request.Mode;
        int tenor = ModalContract.IsValidMode(mode) ? ModalContract.Get(mode).TenorDegree : int.MinValue;

        var acc = ImmutableArray.CreateBuilder<int>();
        var accClasses = ImmutableArray.CreateBuilder<StoredFlatClass>();
        acc.AddRange(seed.Degrees);
        accClasses.AddRange(FragmentClassesOrNone(seed));

        int tenorSoFar = CountTenor(seed.Degrees, tenor);

        for (int piece = 1; piece < ConcatMaxFragments && acc.Count < target; piece++)
        {
            int remaining = target - acc.Count;

            // Tenor notes still owed to land the whole near the dial, spread over the
            // notes still owed → the next piece's desired share. Clamped to [0,1].
            double remainingBudget = dial * target - tenorSoFar;
            double nextShare = remaining > 0 ? remainingBudget / remaining : dial;
            nextShare = Math.Clamp(nextShare, 0.0, 1.0);

            var ctx = new CentoSelectionContext(
                TargetLength: remaining,
                PreviousTailDegree: acc[^1],
                DesiredTenorShare: nextShare);

            var next = picker.Pick(mode, request.Behavior.FunctionalKind, ctx, request.Rng);
            if (next is null || next.Degrees.IsDefaultOrEmpty)
                break;

            acc.AddRange(next.Degrees);
            accClasses.AddRange(FragmentClassesOrNone(next));
            tenorSoFar += CountTenor(next.Degrees, tenor);
        }

        // Only honor the assembly if it actually grew beyond the seed; otherwise the
        // caller's single-fragment path is the better (unchanged) answer.
        return acc.Count > seed.Degrees.Length
            ? new ColoredLine(acc.ToImmutable(), accClasses.ToImmutable())
            : ColoredLine.Uncolored(ImmutableArray<int>.Empty);
    }

    /// <summary>
    /// A fragment's stored color for concatenation: the aligned classes, or a
    /// None-filled array of the fragment's length so the assembled parallel
    /// never desyncs when one piece carries no color.
    /// </summary>
    private static ImmutableArray<StoredFlatClass> FragmentClassesOrNone(CentoFragment fragment)
    {
        var aligned = FragmentClasses(fragment);
        return aligned.IsDefaultOrEmpty
            ? ImmutableArray.Create(new StoredFlatClass[fragment.Degrees.Length])
            : aligned;
    }

    /// <summary>Fraction of <paramref name="degrees"/> on the mode's reciting tone, or 0 for an empty/invalid input.</summary>
    private static double TenorShareOf(ImmutableArray<int> degrees, int mode)
    {
        if (degrees.IsDefaultOrEmpty || !ModalContract.IsValidMode(mode))
            return 0.0;
        int tenor = ModalContract.Get(mode).TenorDegree;
        return (double)CountTenor(degrees, tenor) / degrees.Length;
    }

    private static int CountTenor(ImmutableArray<int> degrees, int tenor)
    {
        if (degrees.IsDefaultOrEmpty) return 0;
        int n = 0;
        for (int i = 0; i < degrees.Length; i++)
            if (degrees[i] == tenor) n++;
        return n;
    }

    // ── Recitation-concatenation tuning ─────────────────────────────────────
    // Concatenation only engages for recitations at least this long (notes); shorter
    // recitations stay on the single-fragment path.
    private const int ConcatMinTarget = 8;
    // The single pick counts as "short" below this fraction of the target length.
    private const double ConcatLengthShortfallFactor = 0.75;
    // Tenor-share distance from the dial beyond which the single pick is "off-share."
    private const double ConcatShareTolerance = 0.20;
    // Hard cap on fragments assembled into one recitation word (bounds the loop).
    private const int ConcatMaxFragments = 6;

    /// <summary>
    /// Single picker entry point for both the explicit-CentoReference branch and
    /// the centonize-pathway branch. Routes to the descriptor-aware overload only
    /// when at least one contextual signal is set — currently
    /// <see cref="MelodicSegmentRequest.PreviousTailDegree"/>,
    /// <see cref="MelodicSegmentRequest.NextWordOpeningHint"/>, or a resolved
    /// closing anchor for word i (per-call <see cref="MelodicSegmentRequest.EndAnchorDegree"/>
    /// override or <see cref="MelodicSegmentBehavior.PreferredClosingAnchor"/>).
    /// The production path with no context remains byte-identical to the legacy
    /// length-only behavior.
    ///
    /// <para>
    /// Resolution rule for <see cref="CentoSelectionContext.DesiredClosingDegree"/>,
    /// in priority order:
    ///   (1) word i's own per-call <see cref="MelodicSegmentRequest.EndAnchorDegree"/>;
    ///   (2) word i's kind-level <see cref="MelodicSegmentBehavior.PreferredClosingAnchor"/>
    ///       resolved against the modal contract;
    ///   (3) <see cref="MelodicSegmentRequest.NextWordOpeningHint"/> (forward lookahead);
    ///   (4) leave unset.
    /// The opening-degree signal is deliberately left unset — see the picker's
    /// XML doc for the rationale.
    /// </para>
    /// </summary>
    private static CentoFragment? PickFragment(MelodicSegmentRequest request)
    {
        var picker = request.FragmentPicker!;

        // Preparatio gating: when a forward lookahead is available, narrow the
        // candidate set to fragments whose tail genuinely *prepares* the next
        // word — terminal within a third of the next word's first note, and
        // penultimate moving in the direction of that next note. This is a
        // hard musical constraint (the word's job is to lead in), not a soft
        // ranking signal, so it is expressed as a filter on the bucket
        // *before* the length-only ranker rather than as a closing-anchor
        // pin (which would force a single degree and lose the directionality
        // requirement). Falls through to the unconstrained length-only path
        // when no fragment passes — better an under-constrained Preparatio
        // than an empty word.
        if (request.SegmentKind == MelodicSegmentKind.Preparatio
            && request.NextWordOpeningHint is int prepHint)
        {
            const int ThirdInDegrees = 2; // diatonic third = 2 scale steps
            var filtered = picker.Pick(
                request.Mode,
                request.Behavior.FunctionalKind,
                request.TargetDegreeCount,
                d =>
                {
                    if (d.Length < 2) return false;
                    if (Math.Abs(d.ClosingDegree - prepHint) > ThirdInDegrees) return false;

                    // Penultimate = closing - closingInterval. We need the
                    // motion penultimate→closing to head toward prepHint
                    // relative to penultimate; equivalently the signs of
                    // closingInterval and (prepHint - penultimate) must
                    // agree, and the motion must be non-zero (the
                    // penultimate must actually be moving).
                    int penultimate = d.ClosingDegree - d.ClosingInterval;
                    int hintDelta = prepHint - penultimate;
                    if (d.ClosingInterval == 0) return false;
                    if (hintDelta == 0) return true; // already aligned, any motion OK
                    return Math.Sign(d.ClosingInterval) == Math.Sign(hintDelta);
                },
                request.Rng);

            if (filtered is not null)
                return filtered;
            // else: no fragment satisfies the gate — fall through to the
            // standard chain so the word still realizes.
        }

        // Medial-landing gate (2026-07-11, ISS-106): the orchestrator's
        // medial-closure fallback is a LANDING contract, but the
        // DesiredClosingDegree below only RANKS candidates — an authored
        // fragment closing off the licit medial degrees could still win, and
        // authored endings are never post-snapped. Gate the bucket hard:
        // fragments closing ON the anchor first, then on the other licit
        // medial degree. When neither exists, fall through — AcceptAuthored
        // rejects an off-contract pick, so the slot ends at the enforcing
        // walker rather than shipping an escape.
        if (request.EndAnchorIsMedialLanding && request.EndAnchorDegree is int medialAnchor)
        {
            var medialContract = ModalContract.Get(request.Mode);
            var (anchorDegree, otherLicit) = LicitLandingDegrees(medialAnchor, medialContract);

            var landed = picker.Pick(
                    request.Mode, request.Behavior.FunctionalKind, request.TargetDegreeCount,
                    d => d.ClosingDegree == anchorDegree, request.Rng)
                ?? (otherLicit is int other
                    ? picker.Pick(
                        request.Mode, request.Behavior.FunctionalKind, request.TargetDegreeCount,
                        d => d.ClosingDegree == other, request.Rng)
                    : null);
            if (landed is not null)
                return landed;
        }

        int? closingDegree = ResolveClosingDegree(request);

        // Recitation tenor-fraction (2026-06-18): for Sustained words the repercussion
        // dial becomes a SELECTION criterion, biasing the pick toward authentic fragments
        // whose reciting-tone share matches the dial — so the dial "holds" on the cento
        // path, not just the walker. Non-recitation words leave it null, so their
        // selection stays byte-identical to the legacy length-only behavior.
        double? desiredTenorShare =
            request.SegmentKind.GetCategory() == MelodicSegmentCategory.Sustained
                ? RepercussionParameters.Dial
                : null;

        if (request.PreviousTailDegree is null && closingDegree is null && desiredTenorShare is null)
        {
            return picker.Pick(
                request.Mode,
                request.Behavior.FunctionalKind,
                request.TargetDegreeCount,
                request.Rng);
        }

        var ctx = new CentoSelectionContext(
            TargetLength: request.TargetDegreeCount > 0 ? request.TargetDegreeCount : null,
            DesiredClosingDegree: closingDegree,
            PreviousTailDegree: request.PreviousTailDegree,
            DesiredTenorShare: desiredTenorShare);

        return picker.Pick(
            request.Mode,
            request.Behavior.FunctionalKind,
            ctx,
            request.Rng);
    }

    /// <summary>
    /// Applies the four-step priority chain that turns the various end-anchor
    /// sources into a single <see cref="CentoSelectionContext.DesiredClosingDegree"/>
    /// value. See <see cref="PickFragment"/> for the rationale and ordering.
    /// </summary>
    private static int? ResolveClosingDegree(MelodicSegmentRequest request)
    {
        if (request.EndAnchorDegree is int explicitEnd)
            return explicitEnd;

        if (request.Behavior.PreferredClosingAnchor != MelodicAnchor.None)
        {
            var contract = ModalContract.Get(request.Mode);
            var resolved = MelodicAnchorResolver.Resolve(
                request.Behavior.PreferredClosingAnchor,
                contract,
                request.PreviousTailDegree);
            if (resolved is int kindEnd)
                return kindEnd;
        }

        return request.NextWordOpeningHint;
    }

    /// <summary>
    /// D374, D375: draws one whole word from the WORD STORE for a word at the slider's
    /// Centonization end. Keys: the word's store position and mode. Fit (session's
    /// constructions, his to change): a sized word (TargetDegreeCount set) takes a stored
    /// word of two notes fewer to three more, as the old corpus word query did; a Cadence word
    /// ends on the final; a medial-landing word ends on a licit degree; inside a phrase (the
    /// phrase pipeline, D512) the join move from the previous note is drawn from the corpus's
    /// join table by the move into that note, within a fifth and not by a tritone, and the word
    /// drawn among those making it; outside it, when the previous note is known the word enters
    /// within a step of it where any fits, else within a fifth and not by a tritone. Among fitting words
    /// the pick is weighted by the stored count (D374 item 1), and the word must pass the
    /// same gates as authored material (the obligation scorer, the never-acceptable grammar,
    /// the medial landing). Empty when nothing fits: the caller then makes the word as at the
    /// Stochastic end.
    /// </summary>
    internal static ImmutableArray<int> DrawFromWordStore(
        MelodicSegmentRequest request,
        Words.WordStorePosition position,
        int? entryReference,
        Words.WordStore store)
        => DrawWordStoreEntry(request, position, entryReference, store, out _)?.Degrees
           ?? ImmutableArray<int>.Empty;

    /// <summary>
    /// The draw of <see cref="DrawFromWordStore"/>, handing back the stored word itself and,
    /// in <paramref name="fitting"/>, how many stored words fitted the slot it was drawn from
    /// (D483: the note annotations say which word it was and how it was chosen). Null when
    /// nothing fits. The same draw, the same random numbers.
    /// </summary>
    internal static Words.WordStoreEntry? DrawWordStoreEntry(
        MelodicSegmentRequest request,
        Words.WordStorePosition position,
        int? entryReference,
        Words.WordStore store,
        out int fitting)
    {
        fitting = 0;
        var pool = store.Lookup(position, request.Mode);
        if (pool.Count == 0) return null;

        // D294 thirtieth amendment: where the mode's store is thin in closing words, the
        // store end falls to the cadence cells (source 2) and the walker.
        if (position is Words.WordStorePosition.Cadence or Words.WordStorePosition.Mediation
            && pool.Count < Words.WordStore.MinDistinctClosingWords)
            return null;

        IEnumerable<Words.WordStoreEntry> fit = pool;

        // D288 second amendment item 1: the Internal label covers Body, Tenor and
        // internal-melisma words; the finer kind is worked out from the word's own notes at
        // use, by the classifier's own thresholds: a Tenor word recites (60% or more of its
        // notes on the reciting tone), a Flexa recites and ends a step below it, an
        // InternalMelisma word has a syllable of six notes or more, a Body word does not recite.
        if (position == Words.WordStorePosition.Internal)
        {
            var opts = Structure.Morphology.WordMeasurement.WordMorphologyMeasurementOptions.Default;
            int tenor = ModalContract.Get(request.Mode).TenorDegree;
            bool RecitesOn(Words.WordStoreEntry e, int tone)
                => (double)e.Degrees.Count(d => d == tone) / e.Degrees.Length >= opts.TenorMorphemeAxisShare;
            bool Recites(Words.WordStoreEntry e) => RecitesOn(e, tenor);
            // D489: a recitation word recites on the reciting tone, or on a participating tone
            // the mode declares (none at start); the flex dips a step below the tone recited.
            var participating = request.ParticipatingTones ?? ModeParticipatingTones.For(request.Mode);
            int? ToneRecited(Words.WordStoreEntry e)
            {
                if (Recites(e)) return tenor;
                foreach (int p in participating)
                    if (RecitesOn(e, p)) return p;
                return null;
            }
            // D488: a stored recitation word whose ornaments leave the recited pitch by more
            // than a step is not drawn.
            fit = request.SegmentKind switch
            {
                MelodicSegmentKind.Tenor => fit.Where(e => ToneRecited(e) is not null && !Grammar.RecitationOrnament.Breaks(e.Degrees, tenor)),
                MelodicSegmentKind.Flexa => fit.Where(e => ToneRecited(e) is int r && e.Degrees[^1] == r - 1
                    && !Grammar.RecitationOrnament.Breaks(e.Degrees, tenor)),
                MelodicSegmentKind.InternalMelisma => fit.Where(e => e.Syllables.Any(s => s >= opts.InternalMelismaMinSyllableNotes)),
                _ => fit.Where(e => !Recites(e)),
            };
        }

        if (request.TargetDegreeCount > 0)
        {
            int t = request.TargetDegreeCount;
            int min = Math.Max(1, t - 2), max = t + 3;
            fit = fit.Where(e => e.Degrees.Length >= min && e.Degrees.Length <= max);
        }
        if (position == Words.WordStorePosition.Cadence)
            fit = fit.Where(e => e.Degrees[^1] == 0);
        var list = fit.Where(e => HonorsMedialLanding(request, e.Degrees)).ToList();

        // D512: inside a phrase the join move is drawn first from the corpus's join table, by the
        // move into the previous note, among the moves the fitting stored words make (within a
        // fifth, no tritone); then a word making that move, by its stored count. A move whose
        // words all fail the gates is set aside and another drawn.
        if (request.JoinFromCorpus && entryReference is int joinFrom && list.Count > 0)
        {
            var contract = ModalContract.Get(request.Mode);
            var reachable = list.Where(e => Math.Abs(e.Degrees[0] - joinFrom) <= Grammar.WordJoinMoves.MaxMove
                && !contract.IsTritone(joinFrom, e.Degrees[0])).ToList();
            var moves = reachable.Select(e => e.Degrees[0] - joinFrom).Distinct().ToList();
            while (moves.Count > 0)
            {
                if (Grammar.WordJoinMoves.Draw(moves, request.PreviousTailMove, request.Rng) is not int move)
                    break;
                moves.Remove(move);
                var group = reachable.Where(e => e.Degrees[0] - joinFrom == move).ToList();
                if (DrawByCount(request, group) is { } chosen)
                {
                    fitting = group.Count;
                    return chosen;
                }
            }
            return null;
        }

        if (entryReference is int previous && list.Count > 0)
        {
            var near = list.Where(e => Math.Abs(e.Degrees[0] - previous) <= 1).ToList();
            if (near.Count == 0)
            {
                var contract = ModalContract.Get(request.Mode);
                near = list.Where(e => Math.Abs(e.Degrees[0] - previous) <= 4
                    && !contract.IsTritone(previous, e.Degrees[0])).ToList();
            }
            list = near;
        }
        if (list.Count == 0) return null;

        fitting = list.Count;
        return DrawByCount(request, list);
    }

    /// <summary>One stored word of <paramref name="list"/>, drawn in proportion to its stored
    /// count, that passes the gates authored material passes; up to 32 draws; null when none does.</summary>
    private static Words.WordStoreEntry? DrawByCount(MelodicSegmentRequest request, List<Words.WordStoreEntry> list)
    {
        if (list.Count == 0) return null;
        long total = 0;
        foreach (var e in list) total += e.Count;
        for (int attempt = Math.Min(list.Count, 32); attempt > 0; attempt--)
        {
            long roll = (long)(request.Rng.NextDouble() * total);
            Words.WordStoreEntry pick = list[^1];
            foreach (var e in list)
            {
                if (roll < e.Count) { pick = e; break; }
                roll -= e.Count;
            }
            if (AcceptAuthored(request, pick.Degrees))
                return pick;
        }
        return null;
    }

    private static ImmutableArray<int> TryCorpusWordQuery(MelodicSegmentRequest request)
    {
        bool? requireCadence = request.Behavior.RequiresCadence ? true : null;

        int targetCount = request.TargetDegreeCount > 0 ? request.TargetDegreeCount : 4;
        int minNotes = Math.Max(1, targetCount - 2);
        int maxNotes = targetCount + 3;

        var candidates = ChantCorpusHydrator.QueryCorpusWords(
            request.Mode,
            contour: null,
            minNotes: minNotes,
            maxNotes: maxNotes,
            requireCadence: requireCadence);

        if (candidates.Count == 0)
            return ImmutableArray<int>.Empty;

        // Medial-landing pre-filter (2026-07-11, ISS-106): under the landing
        // contract only corpus words already closing on a licit medial degree
        // are eligible — authored endings are never post-snapped, and the
        // relaxed retry below skips AcceptAuthored, so filtering the pool is
        // the one gate that covers both loops. No licit-closing candidate →
        // the enforcing walker takes the slot.
        if (request.EndAnchorIsMedialLanding)
        {
            var medialContract = ModalContract.Get(request.Mode);
            candidates = candidates
                .Where(c =>
                {
                    if (c.Degrees.IsDefaultOrEmpty) return false;
                    if (request.EndAnchorDegree is int anchor)
                    {
                        var (primary, secondary) = LicitLandingDegrees(anchor, medialContract);
                        return c.Degrees[^1] == primary || c.Degrees[^1] == secondary;
                    }
                    return c.Degrees[^1] == medialContract.TenorDegree
                        || c.Degrees[^1] == medialContract.MediantDegree;
                })
                .ToList();
            if (candidates.Count == 0)
                return TryStochastic(request);
        }

        // Phase 5 (RANK): sample the corpus with the shared generation RNG exactly as the
        // legacy path did — so reseeding THIS word still re-rolls it (seed sensitivity,
        // the seed-exploration UX, is preserved: a different seed draws a different sample
        // and so can land a different word). But instead of returning the FIRST gate-
        // passer, score the whole sampled set and PREFER the MOST WALKER-LIKE — the lowest
        // mean walker-surprisal, scored in the density-off regime the gate uses and the
        // corpus-vs-walker calibration was measured in (WalkerRankingCalibrationTests).
        // Surprisal only RANKS gate-passers; it never rejects, so the corpus's authentic-
        // but-unusual tail stays selectable (calibration: corpus median surprisal ~1.56 ≈
        // the walker's own ~1.50, but a fat tail to ~6.3 forbids any surprisal floor).
        // Deterministic: one seed draws the same sample and ties keep the earliest draw,
        // so a given seed yields exactly one output.
        ImmutableArray<int> best = default;
        double bestSurprisal = double.PositiveInfinity;
        for (int attempts = Math.Min(candidates.Count, 32); attempts > 0; attempts--)
        {
            int idx = request.Rng.Next(candidates.Count);
            var degrees = candidates[idx].Degrees;

            if (degrees.IsDefaultOrEmpty || !AcceptAuthored(request, degrees))
                continue;

            double surprisal = WalkerLikelihoodSurprisal(request, degrees);
            if (surprisal < bestSurprisal)
            {
                bestSurprisal = surprisal;
                best = degrees;
            }
        }
        if (!best.IsDefaultOrEmpty)
            return best;

        // Relaxed retry: no candidate passed the FULL gate (scorer + hard grammar)
        // in the sampled tries. The soft scorer may be waived to keep corpus
        // fidelity, but the HARD grammar is never negotiable — a tritone or angular
        // chord outline is one of the two NEVER-acceptable shapes (ISS-051). Prefer
        // any grammar-clean corpus candidate, scorer waived.
        //
        // ISS-055: this last resort previously returned an ARBITRARY corpus word,
        // skipping even the hard-grammar veto. That leaked an A-C-B♭-E-D Termination
        // carrying a B♭→E tritone (melody-2 m5); because Termination is a recurring
        // kind, FormulaMemory then memorized it and replayed it verbatim (m7). The
        // diabolus reached the synth ("tritone beeps") because this was the unique
        // ungated authored return in the whole Realize chain.
        for (int attempts = Math.Min(candidates.Count, 32); attempts > 0; attempts--)
        {
            var degrees = candidates[request.Rng.Next(candidates.Count)].Degrees;
            if (!ViolatesHardCentoGrammar(request, degrees))
                return degrees;
        }

        // No grammar-clean corpus candidate found — fall through to the grammar-clean
        // walker rather than emit a hard-grammar violation, exactly as the cento path
        // does. A clean walker word beats both an empty realization and a diabolus.
        return TryStochastic(request);
    }

    // Bounded re-walk budget for a medial-landing word whose walk (even after
    // the snap) closed off the licit degrees. Each re-walk draws from the same
    // seeded stream, so enforcement stays deterministic per seed.
    private const int MedialLandingRewalks = 3;

    private static ImmutableArray<int> TryStochastic(MelodicSegmentRequest request)
    {
        var degrees = WalkAndSnap(request);

        // Medial-landing enforcement (2026-07-11, ISS-106): the snap alone is
        // best-effort — a walk that ended far from the anchor, or whose snap
        // would forge a leap or a tritone, previously shipped its own ending
        // (the "escape leak": cadence-less phrase endings on non-cadence
        // degrees). Under the landing contract, re-walk the word until an
        // attempt closes licitly; otherwise keep the attempt closest to a
        // licit degree. The orchestrator logs any residual escape.
        if (!request.EndAnchorIsMedialLanding)
            return degrees;

        int bestDistance = MedialDistance(request, degrees);
        for (int rewalk = 0; rewalk < MedialLandingRewalks && bestDistance > 0; rewalk++)
        {
            var attempt = WalkAndSnap(request);
            int distance = MedialDistance(request, attempt);
            if (distance < bestDistance)
            {
                degrees = attempt;
                bestDistance = distance;
            }
        }
        return degrees;
    }

    /// <summary>
    /// The licit landing degrees under a landing contract, derived from the
    /// anchor. A tenor or mediant anchor (the medial-closure fallback) admits
    /// the OTHER medial degree as its secondary — the Mediatio contract's
    /// "lands on the tenor or the mediant". Any other anchor — the finalis for
    /// a unit-final Cauda (D277) — admits only itself: there is no alternate
    /// licit degree for a closure that must reach the final.
    /// </summary>
    internal static (int Primary, int? Secondary) LicitLandingDegrees(int anchor, ModalContract contract)
    {
        if (anchor == contract.TenorDegree) return (anchor, contract.MediantDegree);
        if (anchor == contract.MediantDegree) return (anchor, contract.TenorDegree);
        return (anchor, null);
    }

    /// <summary>Scale-step distance from the word's closing note to the nearest
    /// licit landing degree under the request's anchor; 0 = licit landing. Empty
    /// output counts as licit — there is no landing to judge.</summary>
    private static int MedialDistance(MelodicSegmentRequest request, ImmutableArray<int> degrees)
    {
        if (degrees.IsDefaultOrEmpty) return 0;
        var contract = ModalContract.Get(request.Mode);
        if (request.EndAnchorDegree is int anchor)
        {
            var (primary, secondary) = LicitLandingDegrees(anchor, contract);
            int d = Math.Abs(degrees[^1] - primary);
            return secondary is int s ? Math.Min(d, Math.Abs(degrees[^1] - s)) : d;
        }
        return Math.Min(
            Math.Abs(degrees[^1] - contract.TenorDegree),
            Math.Abs(degrees[^1] - contract.MediantDegree));
    }

    private static ImmutableArray<int> WalkAndSnap(MelodicSegmentRequest request)
    {
        var degrees = StochasticWordGenerator.Generate(
            request.Mode,
            request.SegmentKind,
            request.Texture,
            request.ObligationState,
            request.TargetDegreeCount,
            request.Rng,
            request.EndAnchorDegree,
            request.PreviousTailDegree,
            request.PreviousTailLeapDebt,
            request.RegisterCeilingDegree,
            request.PreviousContourLowDegree,
            // ISS-071 Stage 3a — the fine phrase type's behavior drives the walk's
            // directional bias (always, since D463 removed the Fine contour gate).
            request.PhraseContract,
            // ISS-070 Stage 6 — the registral breath; a neutral breath is a no-op, so an
            // unauthored arsis/thesis dial leaves the walk untouched.
            request.RegistralBreath,
            // D512: inside a phrase the join move is drawn from the corpus's join table.
            previousTailMove: request.PreviousTailMove,
            joinFromCorpus: request.JoinFromCorpus,
            // D532: an ordinary word's last note is drawn by the kind of the word after it.
            nextWordKind: request.NextWordKind,
            // D529 first amendment: a closing word's walk starts on its corpus-drawn first note.
            startDegree: request.StartDegree);

        return SnapMedialLanding(request, degrees);
    }

    /// <summary>
    /// Medial-landing snap (2026-06-10, asset "Analysis 03"). The
    /// orchestrator's medial-closure fallback anchors a cadence-less phrase's
    /// last word ON a licit closure degree — but the walker treats
    /// <see cref="MelodicSegmentRequest.EndAnchorDegree"/> as a JOIN target
    /// (the note FOLLOWING the word), so it reliably lands ADJACENT to the
    /// anchor instead of on it (observed: anchored Caudas ending a step below
    /// the tenor). When the anchor is a landing contract, snap the walked last
    /// note onto it — bounded and legality-checked: only from within a third
    /// of the walked landing, never creating a leap beyond a fifth or a
    /// tritone against the penultimate.
    /// When the primary snap is refused (2026-07-11, ISS-106 — the "escape
    /// leak"), the OTHER licit medial degree may still close the phrase within
    /// the same Mediatio contract ("lands on the tenor or the mediant"): it is
    /// tried under identical legality bounds. A walk that ended beyond both
    /// keeps its ending — <see cref="TryStochastic"/> then re-walks, and the
    /// orchestrator logs any residual escape to the Inspector.
    /// Scoped to free WALKS: authored material (picker fragments, corpus
    /// words, cells) never passes through here.
    /// </summary>
    internal static ImmutableArray<int> SnapMedialLanding(
        MelodicSegmentRequest request, ImmutableArray<int> degrees)
    {
        const int MaxSnapDistance = 2;
        const int MaxLeap = 4;

        if (!request.EndAnchorIsMedialLanding
            || request.EndAnchorDegree is not int target
            || degrees.IsDefaultOrEmpty
            || degrees.Length < 2
            || degrees[^1] == target)
        {
            return degrees;
        }

        var contract = ModalContract.Get(request.Mode);
        var (primary, secondaryOpt) = LicitLandingDegrees(target, contract);

        foreach (int candidate in secondaryOpt is int secondary
                     ? new[] { primary, secondary }
                     : new[] { primary })
        {
            if (degrees[^1] == candidate)
                return degrees; // already on a licit degree — nothing to move
            if (Math.Abs(candidate - degrees[^1]) > MaxSnapDistance
                || Math.Abs(candidate - degrees[^2]) > MaxLeap
                || contract.IsTritone(degrees[^2], candidate))
            {
                continue;
            }

            var builder = degrees.ToBuilder();
            builder[^1] = candidate;
            return builder.ToImmutable();
        }

        return degrees;
    }

    /// <summary>
    /// Heals the first note of a realized word against the previous word's tail so the
    /// word→word SEAM honours the hard grammar the within-word gate can't see (cento /
    /// corpus / cell openings don't start from the tail, so the join obligation must be
    /// enforced on the realized opening). Direction is preserved so the gesture's intended
    /// trajectory survives. No-op with no previous tail or empty degrees.
    /// Internal for direct unit testing (InternalsVisibleTo Zylafaun.Tests).
    ///
    /// <para>Three width regimes, strictest first:</para>
    /// <para><b>Leap-arrival</b> (<paramref name="previousTailLeapDebt"/> ≠ 0, user obs
    /// "improper angularity" A↓D↑G): the tail carries outstanding leap debt, so the join
    /// may not be another leap (zigzag) nor same-direction disjunct motion — clamped to a
    /// third on the CONTRARY side or a step on the leap's own side, at any register.</para>
    /// <para><b>Re-anchor</b> (tail at/below the finalis): an opening more than a fourth
    /// away is pulled to within a fourth — the "unmotivated re-anchor" guard.</para>
    /// <para><b>General seam cap</b> (ISS-077 #2; tail above the finalis, no debt): an
    /// opening more than a FIFTH away is pulled to within a fifth — the seam-leap-max fault
    /// (asset 1-2 m20's descending sixth) that no other regime caught.</para>
    /// <para>Finally, when a <paramref name="contract"/> is supplied, a tail→opening
    /// tritone surviving the width regimes is broken by nudging the opening one step toward
    /// the tail.</para>
    /// </summary>
    internal static ImmutableArray<int> ClampOpeningLeapAfterFinalisLanding(
        int? previousTailDegree,
        int previousTailLeapDebt,
        ImmutableArray<int> degrees,
        ModalContract? contract = null)
    {
        if (degrees.IsDefaultOrEmpty) return degrees;
        if (previousTailDegree is not int tail) return degrees;

        int opening = degrees[0];
        int delta = opening - tail;
        if (delta == 0) return degrees;

        int dir = Math.Sign(delta);
        int? clampedOpening = null;

        if (previousTailLeapDebt != 0)
        {
            // Contrary side may carry up to a third (compensation); the leap's own
            // side at most a step (continuing disjunctly is the pending violation).
            int maxSpan = dir == -Math.Sign(previousTailLeapDebt) ? 2 : 1;
            if (Math.Abs(delta) > maxSpan)
                clampedOpening = tail + dir * maxSpan;
        }
        else if (tail <= 0)
        {
            const int MaxDiatonicLeap = 3; // diatonic fourth = 3 scale steps
            if (Math.Abs(delta) > MaxDiatonicLeap)
                clampedOpening = tail + dir * MaxDiatonicLeap;
        }
        else
        {
            // General seam-width cap (ISS-077 #2): a join wider than a FIFTH is a hard
            // seam-leap fault (LEAP-MAX-01) the within-word gate never sees — an authored
            // word can open far from the previous word's tail with no register cue (asset
            // 1-2 m20: recitation tail A → mediation opening C, a descending sixth). Pull
            // the opening to within a fifth of the tail, preserving direction (the A→C
            // sixth becomes the idiomatic A→D fifth). Looser than the re-anchor fourth
            // because a mid-register fifth is licit; this only forbids the sixth-and-wider.
            const int MaxSeamLeap = 4; // diatonic fifth = 4 scale steps
            if (Math.Abs(delta) > MaxSeamLeap)
                clampedOpening = tail + dir * MaxSeamLeap;
        }

        // Seam-tritone avoidance (ISS-077 #2): the width regimes above can leave a
        // tail→opening tritone (e.g. E↔B♭, a 4-step span that passes the fifth cap), itself
        // never acceptable. When a contract is supplied, nudge the opening one step TOWARD
        // the tail to break it — a move that can only narrow the leap, never widen it past
        // the cap just enforced.
        int resolvedOpening = clampedOpening ?? opening;
        if (contract is { } c && c.IsTritone(tail, resolvedOpening))
        {
            int nudged = resolvedOpening - dir; // one step back toward the tail
            if (!c.IsTritone(tail, nudged))
                clampedOpening = nudged;
        }

        if (clampedOpening is not int newOpening) return degrees;

        var builder = ImmutableArray.CreateBuilder<int>(degrees.Length);
        builder.Add(newOpening);
        for (int i = 1; i < degrees.Length; i++)
            builder.Add(degrees[i]);
        return builder.MoveToImmutable();
    }

    private static ColoredLine TryAnyAvailable(MelodicSegmentRequest request)
    {
        // D288: both verbatim attempts are gated; with quotation disabled the
        // walker is the only supplier this method reaches.
        if (CorpusQuotationPolicy.QuotationEnabled)
        {
            var result = TryCentonize(request);
            if (!result.IsDefaultOrEmpty)
                return result with { Route = NoteRoles.ChantNoteOrigin.CorpusFragment };

            var corpusWord = TryCorpusWordQuery(request);
            if (!corpusWord.IsDefaultOrEmpty)
                return ColoredLine.Uncolored(corpusWord)
                    with { Route = NoteRoles.ChantNoteOrigin.CorpusWordQuery };
        }

        return ColoredLine.Uncolored(TryStochastic(request))
            with { Route = NoteRoles.ChantNoteOrigin.StochasticWalker };
    }

    private static bool ValidateAgainstScorer(MelodicSegmentRequest request, ImmutableArray<int> degrees)
    {
        if (request.ObligationState is null || degrees.IsDefaultOrEmpty)
            return true;

        var snapshot = request.ObligationState.Snapshot();
        var score = ObligationScorer.Evaluate(snapshot, degrees);
        return score.IsValid;
    }

    /// <summary>
    /// Hard-grammar gate for AUTHORED material on the cento/corpus paths (ISS-051;
    /// the "no grandfathering" settlement, spec §4). The walker enforces the full
    /// grammar note-by-note, but a picked fragment, syllabic word, or corpus word
    /// was previously accepted on the thin ObligationScorer alone — so a fragment
    /// carrying a tritone (melody-8 mm. 19/40/61, the B♭→E recurring Termination)
    /// or an angular chord outline (melody-8 m6, A-C-F arpeggiating F major) or an
    /// interval wider than a fifth (melody-9 m17, a descending sixth) reached the
    /// surface unchecked. This rejects exactly those NEVER-acceptable shapes, so the
    /// realization chain falls through to the grammar-clean walker;
    /// it deliberately does NOT police the dial-governed conjunct density or the
    /// softer review rules (kept minimal to avoid disturbing clean authored material).
    /// Returns true when the sequence is unfit for an authored path.
    /// </summary>
    // Internal for direct unit testing (InternalsVisibleTo Zylafaun.Tests).
    internal static bool ViolatesHardCentoGrammar(
        MelodicSegmentRequest request, ImmutableArray<int> degrees,
        ImmutableArray<StoredFlatClass> storedColor = default)
    {
        if (degrees.IsDefaultOrEmpty) return false;

        // D279 second amendment (2026-09-04): the corpus's recitation cycling
        // ceiling binds ASSEMBLED corpus material too, not only walker candidates.
        // Seed 666's depth-9 A-G oscillation (word ab605a7e) was a concatenated
        // cento supply — each slice authentic, the slice-join cycling two pitches
        // past anything a single corpus word does (tenor-scope alternations: depth
        // 6 never, 413 segments). This is an assembly artifact, not authentic
        // usage, so rejecting it does not "enforce a walker heuristic on authored
        // material". Recitation (Sustained) words only — cell words carry D280's
        // own gate cap. Cap 0 (every pre-knob recipe) disables the check, so
        // stored assets keep reproducing.
        if (request.SegmentKind.GetCategory() == MelodicSegmentCategory.Sustained)
        {
            int altCap = Stochastic.WalkerParameters.Current.Recitation.OrnamentAlternationDepthCap;
            if (altCap > 0
                && StochasticWordGenerator.DeepestCollapsedTwoPitchAlternation(degrees) > altCap)
                return true;
        }

        // Single authority (ISS-051 "no grandfathering", now literal): judge the authored
        // word by the SAME per-step hard filters the walker generates with — the shared
        // WalkStepEvaluator, via ScoreLikelihood — instead of a hand-rolled subset. This is
        // what finally rejects the shapes the subset missed: consecutive leaps (D-G-C), the
        // leap-heal angularity (F-A-E-G), leap debt, framed tritones, stacked foreign thirds —
        // alongside the tritone / over-a-fifth / fifth-onto-passing-tone it already caught.
        // A rejected word falls through to the grammar-clean walker.
        //
        // It rejects ONLY the NEVER-ACCEPTABLE failures (IsNeverAcceptable) — grammar truths —
        // and NOT the walker's generation heuristics (repeated notes, repeated motifs,
        // neighbour/turn figures, an out-of-ambitus note). Those are stylistic choices the
        // walker makes to keep its OWN output fresh, but authentic chant uses them
        // legitimately; a corpus sweep showed they are the bulk of corpus "failures", so
        // enforcing them would needlessly re-walk authentic material. Conjunct-DOMINANCE
        // (the density dial) is likewise left off (it isn't never-acceptable anyway).
        var likelihood = StochasticWordGenerator.ScoreLikelihood(
            request.Mode, request.SegmentKind, request.Texture, degrees,
            conjunctWindow: 0, conjunctBudget: -1);

        // D239 (his "option 2"): the tritone-class judgments are re-measured on
        // the notes as they will SOUND — the modal-color pass's reading, with
        // the word's stored corpus color as evidence. A failure the color cures
        // (the condemned figure does not sound) is not a violation. Every other
        // rule, and everything when the GateHearsColor knob is off, stands.
        var gateAdjustments = ModalColorPass.GateSoundingAdjustments(
            request.Mode, degrees, storedColor);
        var contract = ModalContract.IsValidMode(request.Mode)
            ? ModalContract.Get(request.Mode) : null;

        foreach (var n in likelihood.Notes)
        {
            if (n.Legal || n.FailedRule is not { } rule
                || !StochasticWordGenerator.IsNeverAcceptable(rule))
                continue;
            if (contract is not null && ModalColorPass.CuresNeverAcceptableFailure(
                    rule, n.Index, degrees, contract, gateAdjustments))
                continue;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Whether an authored degree sequence may be accepted on a cento/corpus path:
    /// it must pass the obligation scorer AND carry no hard-grammar violation
    /// (<see cref="ViolatesHardCentoGrammar"/>). Single gate so every acceptance
    /// site stays in lockstep.
    /// </summary>
    private static bool AcceptAuthored(
        MelodicSegmentRequest request, ImmutableArray<int> degrees,
        ImmutableArray<StoredFlatClass> storedColor = default)
        => ValidateAgainstScorer(request, degrees)
           && !ViolatesHardCentoGrammar(request, degrees, storedColor)
           && HonorsMedialLanding(request, degrees);

    /// <summary>
    /// Medial-landing acceptance for AUTHORED material (2026-07-11, ISS-106).
    /// Authored words are never post-snapped (deforming a fragment's closing
    /// note would falsify its provenance), so under the medial-landing
    /// contract a word closing off the licit degrees must be REJECTED — the
    /// realization chain then falls through to the walker, which enforces the
    /// landing legally.
    /// </summary>
    private static bool HonorsMedialLanding(MelodicSegmentRequest request, ImmutableArray<int> degrees)
    {
        if (!request.EndAnchorIsMedialLanding || degrees.IsDefaultOrEmpty)
            return true;
        var contract = ModalContract.Get(request.Mode);
        if (request.EndAnchorDegree is int anchor)
        {
            var (primary, secondary) = LicitLandingDegrees(anchor, contract);
            return degrees[^1] == primary || degrees[^1] == secondary;
        }
        return degrees[^1] == contract.TenorDegree
            || degrees[^1] == contract.MediantDegree;
    }

    /// <summary>
    /// Phase 5 ranking key: the authored word's mean walker-surprisal — its
    /// distance from the walker's own typical output, lower being more walker-like.
    /// Scored in the SAME density-off regime as <see cref="ViolatesHardCentoGrammar"/>
    /// (so legality is judged identically) and as the corpus-vs-walker calibration
    /// (<c>WalkerRankingCalibrationTests</c>; corpus gate-passers median ≈ 1.56 ≈
    /// the walker's own ≈ 1.50). Used ONLY to PREFER among already-gate-passing
    /// candidates — never to reject: the calibrated warrant is that surprisal stays a
    /// tiebreaker strictly BEHIND the hard gate, because the corpus's authentic tail
    /// can score high (to ≈ 6.3) and must remain selectable. A word with no finite
    /// mean (degenerate) sorts last.
    /// </summary>
    private static double WalkerLikelihoodSurprisal(
        MelodicSegmentRequest request, ImmutableArray<int> degrees)
    {
        var likelihood = StochasticWordGenerator.ScoreLikelihood(
            request.Mode, request.SegmentKind, request.Texture, degrees,
            conjunctWindow: 0, conjunctBudget: -1);

        return double.IsFinite(likelihood.MeanSurprisal)
            ? likelihood.MeanSurprisal
            : double.PositiveInfinity;
    }
}
