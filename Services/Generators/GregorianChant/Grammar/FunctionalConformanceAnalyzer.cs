using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// Detect-only FUNCTIONAL-conformance analyzer (ISS-040, 2026-06-10; user obs
/// melody-1 m1: "it's not clear that the words are actually implementing their
/// semantics"). Where <see cref="MelodicGrammarAnalyzer"/> judges interval
/// legality, this judges whether a realized word DID ITS JOB: an Opening
/// establishes the reciting tone, a recitation recites on it, a preparation does
/// not steal the termination's cadence. The contracts echo the morphology dimensions
/// (notably RecitationDependence) at the word level.
///
/// <para>All findings are <see cref="GrammarSeverity.Review"/> — this layer is
/// pure visibility (the Phase-1b playbook): it surfaces functional failures in
/// the Inspector across seeds so enforcement (Phase 2 FUNC-MIN-01 budgets and
/// walker constraints) can be sized from data rather than anecdote. It alters
/// nothing and consumes no RNG.</para>
/// </summary>
public static class FunctionalConformanceAnalyzer
{
    /// <summary>
    /// Minimum fraction of a recitation word's notes that must sound the tenor
    /// before FUNC-TEN-01 stays silent. Initial detection threshold — tune from
    /// Inspector data, then tie to the unit's RecitationDependence dimension.
    /// </summary>
    private const double RecitationShareFloor = 0.30;

    /// <summary>
    /// Analyzes one realized word against its functional contract. Returns an
    /// empty list when the word conforms (or no contract applies to its kind).
    /// </summary>
    public static ImmutableArray<GrammarViolation> Analyze(
        ImmutableArray<int> degrees, MelodicSegmentKind kind, ModalContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (degrees.IsDefaultOrEmpty)
            return ImmutableArray<GrammarViolation>.Empty;

        var findings = ImmutableArray.CreateBuilder<GrammarViolation>();
        int tenor = contract.TenorDegree;
        var category = kind.GetCategory();

        // FUNC-OPEN-01 — an Opening exists to establish the reciting tone: it
        // should sound the tenor, or at least hand off within a step of it.
        if (category == MelodicSegmentCategory.Opening)
        {
            bool soundsTenor = degrees.Contains(tenor);
            bool endsNearTenor = Math.Abs(degrees[^1] - tenor) <= 1;
            if (!soundsTenor && !endsNearTenor)
            {
                findings.Add(new GrammarViolation(
                    "FUNC-OPEN-01", GrammarSeverity.Review, degrees.Length - 1,
                    $"Opening never sounds the tenor ({tenor}) and ends on {degrees[^1]} — " +
                    "the reciting tone is not established."));
            }
        }

        // FUNC-TEN-01 — a recitation must recite: a Sustained word whose notes
        // rarely sound the tenor is travel, not recitation.
        if (category == MelodicSegmentCategory.Sustained)
        {
            int onTenor = 0;
            foreach (int d in degrees)
                if (d == tenor) onTenor++;

            double share = (double)onTenor / degrees.Length;
            if (share < RecitationShareFloor)
            {
                findings.Add(new GrammarViolation(
                    "FUNC-TEN-01", GrammarSeverity.Review, 0,
                    $"Recitation sounds the tenor ({tenor}) in only {onTenor}/{degrees.Length} " +
                    $"notes ({share:P0}; floor {RecitationShareFloor:P0}) — travel, not recitation."));
            }

            // FUNC-FLOOR-01 — recitation must not OVERSHOOT below the final
            // (ISS-053; melody-2 mm. 35–36: A-G-D-C, the G→D fourth landing on the
            // final then a step dropping to the subfinal). A Sustained word hovers
            // at/above the tenor, so a LEAP-driven descent below the final is out of
            // register. The shared predicate is authentic-only and leap-gated, so a
            // stepwise cadential dip to the subfinal is not flagged; the walker and
            // the cento gate enforce this at source, so a finding here means a word
            // reached the surface by a route that bypassed them.
            for (int i = 1; i < degrees.Length; i++)
            {
                int a = i >= 2 ? degrees[i - 2] : degrees[i - 1];
                if (contract.IsSubfinalOvershoot(a, degrees[i - 1], degrees[i]))
                {
                    findings.Add(new GrammarViolation(
                        "FUNC-FLOOR-01", GrammarSeverity.Review, i,
                        $"Recitation overshoots below the final: " +
                        $"{a}->{degrees[i - 1]}->{degrees[i]} drops to the subfinal by way of a " +
                        "leap — out of the recitation register (the gesture sits a degree too low)."));
                    break;
                }
            }
        }

        // FUNC-PREP-01 — a preparation must not steal the cadence: a Preparatio
        // landing on a final-class degree is a premature cadence that belongs to
        // the termination (cf. the melody-2 m20 side observation).
        if (kind == MelodicSegmentKind.Preparatio && Mod7(degrees[^1]) == 0)
        {
            findings.Add(new GrammarViolation(
                "FUNC-PREP-01", GrammarSeverity.Review, degrees.Length - 1,
                "Preparatio ends on the final — a premature cadence that belongs to the termination."));
        }

        // CONTOUR-SYM-02 — gesture-scale near-mirror (ISS-048 follow-up; melody-5
        // mm. 35–36: a Cauda F-A-G-F-E-G-A-F from the cento path). Shape, not
        // function — but the gesture is a property of the WHOLE word, and this is
        // the word-scoped detection channel. The definition lives in
        // MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture; the generation-side
        // gate in DefaultMelodicSegmentBehavior consults the same predicate, so
        // a finding here means the re-walk fallback also failed (or the word
        // arrived by a route that bypasses the dispatcher).
        if (MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(degrees))
        {
            findings.Add(new GrammarViolation(
                "CONTOUR-SYM-02", GrammarSeverity.Review, 0,
                $"Word [{string.Join(",", degrees)}] is a near-mirror gesture off the final — " +
                "it retraces its own pitch path around a dead-centre turn (a noticed motive, not prose)."));
        }

        return findings.ToImmutable();
    }

    /// <summary>
    /// FUNC-PREP-02 — an "unresolved preparation". A Preparatio prepares a cadence,
    /// so one with no <see cref="MelodicSegmentExtensions.IsCadentialClosure">closure
    /// word</see> after it in its phrase has nothing to prepare — a stranded
    /// pre-cadential descent that should have been a Mediatio (the medial cadence).
    /// Unlike <see cref="Analyze"/>'s word-scoped contracts, this is SEQUENCE-scoped:
    /// it reads the phrase's ordered word kinds. The generation-time
    /// <c>PreparationRoleResolver</c> reclassifies these on the projector pipeline;
    /// this detection is the visibility safety net for words that reach the surface
    /// by another route (corpus / legacy units that bypass the orchestrator).
    ///
    /// <para>Returns the phrase-relative indices of stranded Preparatios, in order.
    /// Empty when every Preparatio is followed by a closure (or there are none).</para>
    /// </summary>
    public static ImmutableArray<int> FindUnresolvedPreparations(
        IReadOnlyList<MelodicSegmentKind> phraseKinds)
    {
        ArgumentNullException.ThrowIfNull(phraseKinds);
        if (phraseKinds.Count == 0)
            return ImmutableArray<int>.Empty;

        var findings = ImmutableArray.CreateBuilder<int>();
        for (int i = 0; i < phraseKinds.Count; i++)
        {
            if (phraseKinds[i] != MelodicSegmentKind.Preparatio)
                continue;

            bool closureFollows = false;
            for (int j = i + 1; j < phraseKinds.Count; j++)
            {
                if (phraseKinds[j].IsCadentialClosure())
                {
                    closureFollows = true;
                    break;
                }
            }
            if (!closureFollows)
                findings.Add(i);
        }

        return findings.ToImmutable();
    }

    private static int Mod7(int degree)
    {
        int r = degree % 7;
        return r < 0 ? r + 7 : r;
    }
}
