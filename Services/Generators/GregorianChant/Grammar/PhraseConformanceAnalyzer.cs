using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// Detect-only PHRASE-conformance analyzer (ISS-044 step 1, 2026-06-11). Where
/// <see cref="FunctionalConformanceAnalyzer"/> judges whether a WORD did its job,
/// this judges whether a realized PHRASE honored the tripartite contract its
/// <see cref="PhraseTypeKind"/> declares in <see cref="PhraseTypeRegistry"/>:
/// entry window / internal behavior / exit window (e.g. DeepIntonation = open
/// from −1..1, Ascent, exit on the tenor). That contract renders in the UI and
/// — before this layer — was consumed nowhere in realization except the binary
/// register ceiling, so a DeepIntonation could open on the mediant, peak above
/// the licensed register, and cadence off the declared exit with nothing
/// noticing (the melody-4 specimen).
///
/// <para>All findings are <see cref="GrammarSeverity.Review"/> — pure
/// visibility per the Phase-1b playbook: surface phrase-contract failures in
/// the Inspector across seeds so enforcement (entry-window start draws, exit
/// anchoring, behavior→contour bias) can be sized from data. Alters nothing,
/// consumes no RNG. Windows are resolved per mode through
/// <see cref="PhrasePitchWindowResolver"/>; any later generation-side
/// enforcement must resolve through the same path so detection and generation
/// stay in parity.</para>
/// </summary>
public static class PhraseConformanceAnalyzer
{
    /// <summary>
    /// Minimum fraction of a Recitation-behavior phrase's notes that must sound
    /// the tenor before FUNC-PHR-REC-01 stays silent. Lower than the per-word
    /// FUNC-TEN-01 floor (0.30) because a phrase legitimately spends notes on
    /// its opening ascent and its cadence. Initial detection threshold — tune
    /// from Inspector data.
    /// </summary>
    private const double PhraseRecitationShareFloor = 0.20;

    /// <summary>
    /// Degrees of latitude a Descent-behavior phrase may climb above its
    /// opening note before FUNC-PHR-DESC-01 fires (an upper-neighbor inflection
    /// is not a contour violation).
    /// </summary>
    private const int DescentClimbLatitude = 1;

    /// <summary>
    /// Analyzes one realized phrase (its words' degrees concatenated in order)
    /// against the declared <see cref="PhrasePitchProfile"/> of its phrase type.
    /// Returns an empty list when the phrase conforms or no check applies.
    /// Finding indices are positions in <paramref name="degrees"/> (phrase-relative).
    /// </summary>
    public static ImmutableArray<GrammarViolation> Analyze(
        ImmutableArray<int> degrees, PhraseTypeKind phraseType, ModalContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (degrees.IsDefaultOrEmpty)
            return ImmutableArray<GrammarViolation>.Empty;

        var profile = PhraseTypeRegistry.GetPitchProfile(phraseType);
        var findings = ImmutableArray.CreateBuilder<GrammarViolation>();

        // FUNC-PHR-ENTRY-01 — the phrase must open inside its declared entry
        // window. Skipped for ModalAmbitus entries (no meaningful constraint;
        // ambitus breaches are MOD-AMBITUS territory).
        if (profile.HasEntryConstraint)
        {
            var entry = PhrasePitchWindowResolver.Resolve(profile.EntryConstraint, contract);
            if (!entry.IsSatisfiedBy(degrees[0]))
            {
                findings.Add(new GrammarViolation(
                    "FUNC-PHR-ENTRY-01", GrammarSeverity.Review, 0,
                    $"{phraseType} opens on {degrees[0]}, outside its declared entry window {entry} — " +
                    "the phrase's entry identity is not realized."));
            }
        }

        // FUNC-PHR-EXIT-01 — the phrase must land inside its declared exit window.
        if (profile.HasExitConstraint)
        {
            var exit = PhrasePitchWindowResolver.Resolve(profile.ExitConstraint, contract);
            if (!exit.IsSatisfiedBy(degrees[^1]))
            {
                findings.Add(new GrammarViolation(
                    "FUNC-PHR-EXIT-01", GrammarSeverity.Review, degrees.Length - 1,
                    $"{phraseType} closes on {degrees[^1]}, outside its declared exit window {exit} — " +
                    "the phrase's exit identity is not realized."));
            }
        }

        // FUNC-PHR-APEX-01 — register licensing: a phrase type that does not own
        // the high register should peak at or below the soft ceiling (tenor+1).
        // Mirrors the generation-side PhraseTypeRegisterPolicy exactly so the
        // detector sees what the walker's decay was supposed to discourage (the
        // ceiling is soft by design — this measures how often it is trespassed).
        if (PhraseTypeRegisterPolicy.CeilingFor(phraseType, contract.Mode) is int ceiling)
        {
            int apex = degrees[0], apexIndex = 0;
            for (int i = 1; i < degrees.Length; i++)
            {
                if (degrees[i] > apex) { apex = degrees[i]; apexIndex = i; }
            }
            if (apex > ceiling)
            {
                findings.Add(new GrammarViolation(
                    "FUNC-PHR-APEX-01", GrammarSeverity.Review, apexIndex,
                    $"{phraseType} peaks on {apex}, above the register ceiling {ceiling} " +
                    "licensed for its phrase type."));
            }
        }

        // Behavior conformance — only the behaviors with a defensible
        // phrase-level pitch claim; the rest (Melismatic, Formulaic, Metric,
        // Progressive, Iterative, Virtuosic) carry density/derivation semantics
        // this layer cannot measure from degrees alone.
        switch (profile.Behavior)
        {
            case PhraseBehavior.Ascent:
                // The climb must arrive: an ascent phrase that never sounds the
                // reciting tone failed its journey (cf. FUNC-OPEN-01, word-scoped).
                if (!degrees.Contains(contract.TenorDegree))
                {
                    findings.Add(new GrammarViolation(
                        "FUNC-PHR-ASC-01", GrammarSeverity.Review, degrees.Length - 1,
                        $"{phraseType} declares Ascent but never sounds the tenor ({contract.TenorDegree}) — " +
                        "the climb never arrives."));
                }
                break;

            case PhraseBehavior.Recitation:
                int onTenor = 0;
                foreach (int d in degrees)
                    if (d == contract.TenorDegree) onTenor++;
                double share = (double)onTenor / degrees.Length;
                if (share < PhraseRecitationShareFloor)
                {
                    findings.Add(new GrammarViolation(
                        "FUNC-PHR-REC-01", GrammarSeverity.Review, 0,
                        $"{phraseType} declares Recitation but sounds the tenor ({contract.TenorDegree}) in only " +
                        $"{onTenor}/{degrees.Length} notes ({share:P0}; floor {PhraseRecitationShareFloor:P0})."));
                }
                break;

            case PhraseBehavior.Descent:
                int max = degrees[0], maxIndex = 0;
                for (int i = 1; i < degrees.Length; i++)
                {
                    if (degrees[i] > max) { max = degrees[i]; maxIndex = i; }
                }
                if (max > degrees[0] + DescentClimbLatitude)
                {
                    findings.Add(new GrammarViolation(
                        "FUNC-PHR-DESC-01", GrammarSeverity.Review, maxIndex,
                        $"{phraseType} declares Descent but climbs to {max} from its opening {degrees[0]} — " +
                        "the contour rises instead of falling."));
                }
                break;
        }

        return findings.ToImmutable();
    }
}
