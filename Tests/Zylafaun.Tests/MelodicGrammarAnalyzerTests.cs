using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Tests;

/// <summary>
/// Phase 1a of the chant melodic grammar (ZylafaunMelodicGrammar_Final.md, ISS-040):
/// the stateless local-rule analyzer. Covers the rules decidable from degrees + mode —
/// interval ceiling (LEAP-MAX-01 / LEAP-STRUCT-02), tritone (MOD-TRITONE-02), ambitus
/// (MOD-AMBITUS-01), and the structurally-exposed mutable B-step (MOD-BSTEP-03).
/// </summary>
public class MelodicGrammarAnalyzerTests
{
    private static bool Has(System.Collections.Generic.IEnumerable<GrammarViolation> v, string ruleId)
        => v.Any(x => x.RuleId == ruleId);

    [Fact]
    public void AscendingSixthInsideWord_IsHardLeapViolation()
    {
        // 1 -> 6 is a sixth (size 5), above the fifth ceiling.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 1, 6 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "LEAP-MAX-01" && x.Severity == GrammarSeverity.Hard);
    }

    [Fact]
    public void DescendingNinth_IsHardLeapViolation()
    {
        // 4 -> -4 is a ninth (size 8); LEAP-MAX-01 must fire (ambitus may also).
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 4, -4 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "LEAP-MAX-01" && x.Severity == GrammarSeverity.Hard);
    }

    [Fact]
    public void BareFifth_IsSurfacedAsReview_NotHardReject()
    {
        // 0 -> 4 (D->A in mode 1) is a perfect fifth: gated, not outright illegal.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 0, 4 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "LEAP-STRUCT-02" && x.Severity == GrammarSeverity.Review);
        Assert.DoesNotContain(v, x => x.RuleId == "LEAP-MAX-01");
    }

    [Fact]
    public void FourthAndSmaller_AreOrdinaryLeaps_NoIntervalFinding()
    {
        // steps, third, fourth — all ordinary.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 0, 1, 3, 0 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId is "LEAP-MAX-01" or "LEAP-STRUCT-02");
    }

    [Fact]
    public void Tritone_BetweenAdjacentDegrees_IsHardViolation()
    {
        // Mode 3 (Deuterus) carries B-natural structurally, so it has a live F-B tritone
        // (modes 1/2 default B to flat, so they define no tritone). Find the pair the
        // contract itself recognizes (robust to the exact pin), then assert it's flagged.
        var contract = ModalContract.Get(3);
        (int a, int b)? pair = null;
        for (int a = -7; a <= 7 && pair is null; a++)
            for (int b = -7; b <= 7; b++)
                if (a != b && contract.IsTritone(a, b)) { pair = (a, b); break; }

        Assert.NotNull(pair); // mode 3 has a modal tritone
        var v = MelodicGrammarAnalyzer.Analyze(new[] { pair!.Value.a, pair.Value.b }, contract);
        Assert.Contains(v, x => x.RuleId == "MOD-TRITONE-02" && x.Severity == GrammarSeverity.Hard);
    }

    [Fact]
    public void EToBFlat_InABFlatMode_IsHardTritone()
    {
        // ISS-045 (melody-4 mm. 12–13: B♭4→E4): mode 1's standard scale carries
        // B♭, so degrees 5↔1 span six semitones — the diabolus the degree-pair
        // table called "a fifth". Semitone-based IsTritone flags it.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 5, 1 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "MOD-TRITONE-02" && x.Severity == GrammarSeverity.Hard);
    }

    [Fact]
    public void AmbitusBreach_BeyondOneStepOverCeiling_IsHard()
    {
        var contract = ModalContract.Get(1);
        int over = contract.Ambitusceiling + 2;
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 0, over }, contract);
        Assert.Contains(v, x => x.RuleId == "MOD-AMBITUS-01" && x.Severity == GrammarSeverity.Hard);
    }

    [Fact]
    public void OneStepOverCeiling_IsEdgeDwelling_NotHardAmbitus()
    {
        var contract = ModalContract.Get(1);
        int edge = contract.Ambitusceiling + 1; // within HardOvershoot=1
        // Reach the edge by step-ish motion that itself stays legal is hard to guarantee
        // for arbitrary ceilings, so analyze the single edge note in isolation.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { edge }, contract);
        Assert.DoesNotContain(v, x => x.RuleId == "MOD-AMBITUS-01");
    }

    [Fact]
    public void MutableBStep_AsPhraseOpening_IsHardViolation()
    {
        // Mode 1: B-step is degree 5 (mod 7). Opening on it is structurally exposed.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 5, 4, 3, 0 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "MOD-BSTEP-03" && x.Index == 0);
    }

    [Fact]
    public void MutableBStep_AsPhraseClosing_IsHardViolation()
    {
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 0, 3, 5 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "MOD-BSTEP-03" && x.Index == 2);
    }

    [Fact]
    public void MutableBStep_AsInteriorPassingNote_IsAllowed()
    {
        // 4 -> 5 -> 4: the B-step (5) is interior, reached and left by step.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 4, 5, 4 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId == "MOD-BSTEP-03");
    }

    [Fact]
    public void Deuterus_HasNoMutableBStep_OpeningOnBIsAllowed()
    {
        // Mode 3 (E finalis): B = degree 4 is natively B-natural, not mutable.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 4, 3, 0 }, mode: 3);
        Assert.DoesNotContain(v, x => x.RuleId == "MOD-BSTEP-03");
    }

    // ── LEAP-HEAL-03: compensation / healing (mode 1: final 0, tenor 4) ──

    [Fact]
    public void UncompensatedFifth_ToNonStructuralTone_IsFlagged()
    {
        // -1 -> 3 is a fifth landing on G (degree 3, not final or tenor); 3 -> 4 continues
        // upward, so there is no contrary-step recovery.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { -1, 3, 4 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "LEAP-HEAL-03" && x.Severity == GrammarSeverity.Hard);
    }

    [Fact]
    public void Fifth_LandingOnTenor_IsTreatedAsHealed()
    {
        // 0 -> 4 is the final->tenor fifth (D->A in mode 1): a stabilizing structural
        // landing, so it is not an uncompensated leap (still a LEAP-STRUCT-02 review).
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 0, 4, 5 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId == "LEAP-HEAL-03");
        Assert.Contains(v, x => x.RuleId == "LEAP-STRUCT-02");
    }

    [Fact]
    public void Fifth_ResolvedByContraryStep_IsHealed()
    {
        // -1 -> 3 fifth (to non-structural G), then 3 -> 2 contrary step heals it.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { -1, 3, 2 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId == "LEAP-HEAL-03");
    }

    [Fact]
    public void UncompensatedFourth_ToNonStructuralTone_IsFlagged()
    {
        // 0 -> 3 fourth to G (non-structural), then 3 -> 4 up: no contrary recovery.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 0, 3, 4 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "LEAP-HEAL-03");
    }

    [Fact]
    public void Thirds_DoNotRequireHealing()
    {
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 0, 2, 3 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId == "LEAP-HEAL-03");
    }

    [Fact]
    public void LeapAtSequenceEnd_ToNonStructuralTone_IsUnhealed()
    {
        // 2 -> 5 is a fourth landing on B (non-structural) with nothing after it.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 2, 5 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "LEAP-HEAL-03");
    }

    [Fact]
    public void FourthLandingOnFinal_IsHealedByStructuralLanding()
    {
        // 3 -> 0 is a fourth landing on the final: discharged.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 3, 0 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId == "LEAP-HEAL-03");
    }

    [Fact]
    public void CleanStepwiseLine_ProducesNoFindings()
    {
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 0, 1, 2, 1, 0 }, mode: 1);
        Assert.Empty(v);
    }

    [Fact]
    public void EmptyAndSingleNote_ProduceNoFindings()
    {
        Assert.Empty(MelodicGrammarAnalyzer.Analyze(System.Array.Empty<int>(), mode: 1));
        Assert.Empty(MelodicGrammarAnalyzer.Analyze(new[] { 0 }, mode: 1));
    }

    // ── LEAP-CONSEC-04 / CONTOUR-SYM-01 (ISS-048; mode 1: final 0, mediant 2, tenor 4) ──

    [Fact]
    public void Specimen_Melody2_Mm4to5_IsFlaggedForSymmetryAndTertianChain()
    {
        // The user's specimen (melody-2 mm. 4–5, mode 1): A G F G A D' D' C A F E
        // = degrees 4 3 2 3 4 7 7 6 4 2 1. The two ISS-048 findings: the unanchored
        // mirror A-G-F-G-A (turns at dead center, suspends the mediant–tenor third,
        // final absent) and the descending tertian chain C->A->F (6->4->2 — degree 6
        // is off the modal triad: the F–A–C harmonic skeleton).
        var v = MelodicGrammarAnalyzer.Analyze(
            new[] { 4, 3, 2, 3, 4, 7, 7, 6, 4, 2, 1 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "CONTOUR-SYM-01"
            && x.Severity == GrammarSeverity.Review && x.Index == 4);
        Assert.Contains(v, x => x.RuleId == "LEAP-CONSEC-04"
            && x.Severity == GrammarSeverity.Hard && x.Index == 9);
    }

    [Fact]
    public void ModalTriadArpeggiation_IsTheLicensedThirdChain()
    {
        // 0 -> 2 -> 4 (D-F-A in mode 1): the authentic intonation arpeggiation —
        // LEAP-CONSEC-04's StackedThirdsAllowed clause.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 0, 2, 4 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId == "LEAP-CONSEC-04");
    }

    [Fact]
    public void StackedThirdsOffTheTriad_AreFlagged()
    {
        // 2 -> 4 -> 6 (F-A-C in mode 1): degree 6 is off the modal triad, so the
        // chain projects a tertian (harmonic) skeleton even though F and A belong.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 2, 4, 6 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "LEAP-CONSEC-04" && x.Severity == GrammarSeverity.Hard);
    }

    [Fact]
    public void Specimen_Melody8_M6_AngularChordOutline_IsFlagged()
    {
        // A C F (mode 1 degrees 4 6 2): a third UP then a fifth DOWN, the three
        // pitches {F,A,C} arpeggiating F major — a tertian triad off the modal
        // triad. The same-direction stacked-thirds clause missed it (mixed
        // contour); the angular-outline clause catches it (ISS-051).
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 4, 6, 2 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "LEAP-CONSEC-04"
            && x.Severity == GrammarSeverity.Hard && x.Index == 2);
    }

    [Fact]
    public void AngularOutline_OfTheModalTriad_IsLicensed()
    {
        // D A F (mode 1 degrees 0 4 2): a fifth up then a third down, but {D,F,A}
        // IS the modal triad — the authentic intonation, in any contour.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 0, 4, 2 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId == "LEAP-CONSEC-04");
    }

    [Fact]
    public void ThirdThenStep_IsNotAnArpeggio()
    {
        // A C D (4 6 7): only the first interval is disjunct — a third then a
        // step is ordinary, not a chord outline.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 4, 6, 7 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId == "LEAP-CONSEC-04");
    }

    [Fact]
    public void AngularOutline_ResolvingOnTheTenor_IsLicensed()
    {
        // C E A (degrees -1 1 4): a third up then a fourth up, arpeggiating A minor
        // {A,C,E} — a foreign triad — but it ARRIVES on the tenor (A). A triadic
        // ascent onto a structural tone is an extended intonation gesture, exempt;
        // only an outline that lands off the final/tenor (A-C-F → mediant) grates.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { -1, 1, 4 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId == "LEAP-CONSEC-04");
    }

    [Fact]
    public void PlagalMode_AuthenticShapeArpeggiation_IsNotLicensed()
    {
        // Mode 2 (plagal): tenor is F (degree 2), so degree 4 is not a triad degree —
        // the authentic-shape 0->2->4 chain reads tertian there.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 0, 2, 4 }, mode: 2);
        Assert.Contains(v, x => x.RuleId == "LEAP-CONSEC-04");
    }

    [Fact]
    public void ContraryThirds_AreNotAChain()
    {
        // 2 -> 4 -> 2: zigzag thirds reverse direction — no same-direction chain.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 2, 4, 2 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId == "LEAP-CONSEC-04");
    }

    [Fact]
    public void ConsecutiveLeaps_CompoundingOrZigzag_AreFlagged()
    {
        // 0->3->6: two fourths compounding; 4->0->3: fourth down answered by a
        // fourth up (the m20 angularity class). Both breach the leap clause.
        Assert.Contains(MelodicGrammarAnalyzer.Analyze(new[] { 0, 3, 6 }, mode: 1),
            x => x.RuleId == "LEAP-CONSEC-04" && x.Severity == GrammarSeverity.Hard);
        Assert.Contains(MelodicGrammarAnalyzer.Analyze(new[] { 4, 0, 3 }, mode: 1),
            x => x.RuleId == "LEAP-CONSEC-04" && x.Severity == GrammarSeverity.Hard);
    }

    [Fact]
    public void FinalAnchoredMirrors_AreExempt()
    {
        // 0-1-2-1-0 (D-E-F-E-D): endpoints on the final; 2-1-0-1-2 (F-E-D-E-F):
        // center on the final. Both assert the final — idiomatic, not flagged.
        Assert.DoesNotContain(
            MelodicGrammarAnalyzer.Analyze(new[] { 0, 1, 2, 1, 0 }, mode: 1),
            x => x.RuleId == "CONTOUR-SYM-01");
        Assert.DoesNotContain(
            MelodicGrammarAnalyzer.Analyze(new[] { 2, 1, 0, 1, 2 }, mode: 1),
            x => x.RuleId == "CONTOUR-SYM-01");
    }

    [Fact]
    public void MirrorWithInteriorRepetition_IsExempt()
    {
        // 4-4-3-4-4: recitation around a lower neighbor — repetition articulates,
        // not a strictly-moving mirror.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 4, 4, 3, 4, 4 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId == "CONTOUR-SYM-01");
    }

    // ── CONTOUR-SYM-02: gesture-scale near-mirror (ISS-048 follow-up) ──

    [Fact]
    public void Specimen_Melody5_Mm35to36_IsAnUnanchoredMirrorGesture()
    {
        // F A G F E G A F (mode 1 degrees 2 4 3 2 1 3 4 2): outer pairs mirror
        // exactly — the last three notes are the first three in retrograde — and
        // the centre pair (F,E) is the palindrome's doubled centre elided into a
        // passing step. Nothing touches the final.
        Assert.True(MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(
            new[] { 2, 4, 3, 2, 1, 3, 4, 2 }));
    }

    [Fact]
    public void MirrorGesture_FinalAnchored_IsExempt()
    {
        // D-E-F-G-F-E-D: endpoints on the final. A-B♭-C-D'-C-B♭-A: turning centre
        // on the final's octave. Both assert the final — idiomatic, exempt.
        Assert.False(MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(
            new[] { 0, 1, 2, 3, 2, 1, 0 }));
        Assert.False(MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(
            new[] { 4, 5, 6, 7, 6, 5, 4 }));
    }

    [Fact]
    public void MirrorGesture_OddLength_Unanchored_IsFlagged()
    {
        // G-A-B♭-C-B♭-A-G (3 4 5 6 5 4 3): exact 7-note palindrome, no final.
        Assert.True(MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(
            new[] { 3, 4, 5, 6, 5, 4, 3 }));
    }

    [Fact]
    public void MirrorGesture_RepetitionExempts()
    {
        // Same outer mirror with a doubled centre (a pressus): the repetition
        // articulates the figure — recitation shapes must stay legal.
        Assert.False(MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(
            new[] { 2, 4, 3, 3, 4, 2 }));
    }

    [Fact]
    public void MirrorGesture_RequiresTheOuterPairsToMatch()
    {
        // Last ≠ first; and an off-mirror interior pair. Neither is a mirror.
        Assert.False(MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(
            new[] { 2, 4, 3, 2, 1, 3, 4, 3 }));
        Assert.False(MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(
            new[] { 2, 4, 3, 2, 1, 5, 4, 2 }));
    }

    [Fact]
    public void MirrorGesture_CentreLeap_IsNotAnElision()
    {
        // The even-length tolerance exists for a passing STEP at the centre; a
        // centre leap is no elided palindrome (2 4 5 3 4 2 — centre gap a third).
        Assert.False(MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(
            new[] { 2, 4, 5, 3, 4, 2 }));
    }

    [Fact]
    public void MirrorGesture_FiveNotes_BelongToTheWindowRule()
    {
        // A-G-F-G-A is CONTOUR-SYM-01's strict 5-window; the gesture predicate
        // starts at six so the two rules do not overlap.
        Assert.False(MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(
            new[] { 4, 3, 2, 3, 4 }));
    }

    // ── CONTOUR-CIRC-01: circling off the reciting tone (ISS-050) ──

    [Fact]
    public void Specimen_Melody7_Mm24to25_CirclingTheFinal_IsFlagged()
    {
        // A G F D C D E D F G (mode 1 degrees 4 3 2 0 -1 0 1 0 2 3): mid-word
        // D-C-D-E-D strikes the FINAL three times in five notes with opposite-side
        // neighbors — a turn ornament that spends the cadence. Flagged at the
        // third strike (index 7), where the user's manual fix (lift to E or F)
        // applies.
        var v = MelodicGrammarAnalyzer.Analyze(
            new[] { 4, 3, 2, 0, -1, 0, 1, 0, 2, 3 }, mode: 1);
        Assert.Contains(v, x => x.RuleId == "CONTOUR-CIRC-01"
            && x.Severity == GrammarSeverity.Review && x.Index == 7);
    }

    [Fact]
    public void Specimen_Melody7_WithTheUsersCorrection_IsClean()
    {
        // The user's fix verbatim: the third D lifted to E (or F) — no circling.
        Assert.DoesNotContain(
            MelodicGrammarAnalyzer.Analyze(new[] { 4, 3, 2, 0, -1, 0, 1, 1, 2, 3 }, mode: 1),
            x => x.RuleId == "CONTOUR-CIRC-01");
        Assert.DoesNotContain(
            MelodicGrammarAnalyzer.Analyze(new[] { 4, 3, 2, 0, -1, 0, 1, 2, 2, 3 }, mode: 1),
            x => x.RuleId == "CONTOUR-CIRC-01");
    }

    [Fact]
    public void Circling_OnTheRecitingTone_IsLicensedRecitation()
    {
        // A-G-A-B♭-A centred on mode 1's tenor: the hover idiom, not an ornament.
        // The SAME shape centred on F is licensed in mode 2 (where F IS the tenor)
        // and flagged in mode 1 (where it is not).
        Assert.DoesNotContain(
            MelodicGrammarAnalyzer.Analyze(new[] { 4, 3, 4, 5, 4 }, mode: 1),
            x => x.RuleId == "CONTOUR-CIRC-01");
        Assert.DoesNotContain(
            MelodicGrammarAnalyzer.Analyze(new[] { 2, 1, 2, 3, 2 }, mode: 2),
            x => x.RuleId == "CONTOUR-CIRC-01");
        Assert.Contains(
            MelodicGrammarAnalyzer.Analyze(new[] { 2, 1, 2, 3, 2 }, mode: 1),
            x => x.RuleId == "CONTOUR-CIRC-01");
    }

    [Fact]
    public void SameSideDoubleVisit_IsNotCircling()
    {
        // G-F-G-F-G is the period-2 wobble (the anti-oscillation rules' business),
        // not opposite-side circling — CIRC must not double-report it.
        var v = MelodicGrammarAnalyzer.Analyze(new[] { 3, 2, 3, 2, 3 }, mode: 1);
        Assert.DoesNotContain(v, x => x.RuleId == "CONTOUR-CIRC-01");
    }

    [Fact]
    public void Specimen_Melody6_Mm11to12_MirrorRunBeforeARepercussionTail_IsFlagged()
    {
        // A G E F G A | A G A (mode 1 degrees 4 3 1 2 3 4 4 3 4): the word's first
        // six notes are a complete near-mirror gesture, ARTICULATED by the
        // repetition that follows. The whole-word form of the predicate missed it
        // (the repercussion tail disarmed strict motion); the run-segmented form
        // tests each strictly-moving span on its own.
        Assert.True(MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(
            new[] { 4, 3, 1, 2, 3, 4, 4, 3, 4 }));
    }

    [Fact]
    public void MirrorRun_AnchoredOrShort_StaysExemptUnderSegmentation()
    {
        // Run segmentation must not over-reach: a final-anchored mirror run
        // followed by recitation stays legal, and short runs around a pressus
        // (the doubled-centre shape) remain below the six-note floor.
        Assert.False(MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(
            new[] { 0, 1, 2, 3, 2, 1, 0, 0, 1, 0 }));
        Assert.False(MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture(
            new[] { 2, 4, 3, 3, 4, 2, 2, 4 }));
    }

    // ── ISS-057: framed (outlined) tritone between a valley and the next apex ──

    [Fact]
    public void Specimen_Melody2_Mm11to12_ValleyEtoApexBflat_IsAFramedTritone()
    {
        // asset "2-4" mm. 11–12 as one contour (mode 1, D-final degrees):
        // E F A B♭ A G A F E D = 1 2 4 5 4 3 4 2 1 0. The arch launched from the
        // valley E (degree 1) peaks on B♭ (degree 5) a tritone above — non-adjacent,
        // every step between them conformant. semitone(1)=2, semitone(5)=8, Δ=6.
        Assert.True(MelodicGrammarAnalyzer.ContainsFramedTritone(
            new[] { 1, 2, 4, 5, 4, 3, 4, 2, 1, 0 }, ModalContract.Get(1)));
    }

    [Fact]
    public void FramedTritone_ApexPushedUpToC_BflatBecomesAPassingTone_IsClean()
    {
        // The fix's resolved shape: the apex moves up one to C (degree 6), so B♭ is
        // a passing tone and the frame E→C is a minor sixth (semitone 2→10, Δ=8).
        Assert.False(MelodicGrammarAnalyzer.ContainsFramedTritone(
            new[] { 1, 2, 4, 5, 6, 4, 3, 0 }, ModalContract.Get(1)));
    }

    [Fact]
    public void FramedTritone_PlateauApex_StillTurnsAtThePeak()
    {
        // A doubled apex (a pressus on B♭) preserves the ascent direction, so the
        // turn is still read at B♭: E F A B♭ B♭ A = 1 2 4 5 5 4.
        Assert.True(MelodicGrammarAnalyzer.ContainsFramedTritone(
            new[] { 1, 2, 4, 5, 5, 4 }, ModalContract.Get(1)));
    }

    [Fact]
    public void FramedTritone_AdjacentTritoneLeap_IsNotAFrame()
    {
        // A direct B♭→E leap (degrees 5→1) is the ADJACENT melodic tritone
        // (MOD-TRITONE-02's job), not a contour frame — no arch rises between them.
        Assert.False(MelodicGrammarAnalyzer.ContainsFramedTritone(
            new[] { 5, 1 }, ModalContract.Get(1)));
    }

    [Fact]
    public void FramedTritone_NonTritoneArch_IsClean()
    {
        // D F A F D = 0 2 4 2 0: valley D, apex A — a perfect fifth (Δ=7), not a
        // tritone. A clean arch must not be flagged.
        Assert.False(MelodicGrammarAnalyzer.ContainsFramedTritone(
            new[] { 0, 2, 4, 2, 0 }, ModalContract.Get(1)));
    }

    [Fact]
    public void FramedTritone_Mode7_ValleyFToApexB_IsFlagged()
    {
        // Mode 7 bakes B♮ since D236, so its diabolus is F↔B♮: the subfinal
        // F (degree −1) is the LOW member and B (degree 2) the high. A B
        // framed against the F below it spans a tritone (semitone −2→4, Δ=6);
        // the old E↔B♭ form (3 2 3 5 3) is a plain fifth now.
        Assert.True(MelodicGrammarAnalyzer.ContainsFramedTritone(
            new[] { 0, -1, 0, 2, 0 }, ModalContract.Get(7)));
        Assert.False(MelodicGrammarAnalyzer.ContainsFramedTritone(
            new[] { 3, 2, 3, 5, 3 }, ModalContract.Get(7)));
    }

    // ── ISS-058: double-fifth bounce must resolve by a committed descent ──

    [Fact]
    public void Specimen_Melody2_7_Mm42to43_ADAbounce_IsUnresolved()
    {
        // A D A G F G E E D (mode 1 degrees 4 0 4 3 2 3 1 1 0): the A→D→A bounce
        // (a descending fifth answered by an ascending fifth back to the tenor)
        // then descends only A→G→F before bouncing UP at F→G — fewer than 4
        // committed degrees, so it is unresolved even as a cadential word.
        Assert.True(MelodicGrammarAnalyzer.ContainsUnresolvedFifthBounce(
            new[] { 4, 0, 4, 3, 2, 3, 1, 1, 0 }, ModalContract.Get(1), wordIsCadential: true));
    }

    [Fact]
    public void FifthBounce_FullStepwiseDescentToFinal_IsResolved()
    {
        // A D A G F E D (4 0 4 3 2 1 0): the bounce resolves by a clean 4-step
        // descent from the tenor straight to the final — no reversal.
        Assert.False(MelodicGrammarAnalyzer.ContainsUnresolvedFifthBounce(
            new[] { 4, 0, 4, 3, 2, 1, 0 }, ModalContract.Get(1), wordIsCadential: true));
    }

    [Fact]
    public void FifthBounce_DescentMayIncludeAThird_IsResolved()
    {
        // A D A G E D (4 0 4 3 1 0): the settling descent may pass through a third
        // (G→E) — only an upward reversal or a downward LEAP disqualifies it.
        Assert.False(MelodicGrammarAnalyzer.ContainsUnresolvedFifthBounce(
            new[] { 4, 0, 4, 3, 1, 0 }, ModalContract.Get(1), wordIsCadential: true));
    }

    [Fact]
    public void FifthBounce_SecondFifthLandsOnTheFinal_IsExempt()
    {
        // D A D (0 4 0): the contrary fifth cadences on the final — the leap IS the
        // repose, so no descent is owed (the user's terminal exemption).
        Assert.False(MelodicGrammarAnalyzer.ContainsUnresolvedFifthBounce(
            new[] { 0, 4, 0 }, ModalContract.Get(1), wordIsCadential: true));
    }

    [Fact]
    public void FifthBounce_ThreeFifthsInARow_IsUnresolved()
    {
        // A D A D (4 0 4 0): the "descent" after the A-D-A bounce is itself another
        // fifth — a downward LEAP does not count as settling, so it stays unresolved.
        Assert.True(MelodicGrammarAnalyzer.ContainsUnresolvedFifthBounce(
            new[] { 4, 0, 4, 0 }, ModalContract.Get(1), wordIsCadential: false));
    }

    [Fact]
    public void FifthBounce_MediatioCloseExemptOnlyWhenCadential()
    {
        // G A D A (3 4 0 4): the bounce's contrary fifth lands on the tenor A as the
        // word's LAST note. In a cadential word that is the Mediatio arrival (exempt);
        // in a non-cadential word the tenor is no terminal and the bounce is unresolved.
        var contract = ModalContract.Get(1);
        Assert.False(MelodicGrammarAnalyzer.ContainsUnresolvedFifthBounce(
            new[] { 3, 4, 0, 4 }, contract, wordIsCadential: true));
        Assert.True(MelodicGrammarAnalyzer.ContainsUnresolvedFifthBounce(
            new[] { 3, 4, 0, 4 }, contract, wordIsCadential: false));
    }

    [Fact]
    public void SingleFifth_NoContraryAnswer_IsNotABounce()
    {
        // D A G F E (0 4 3 2 1): one fifth, then a stepwise descent — no contrary
        // fifth answers it, so the bounce rule does not engage at all.
        Assert.False(MelodicGrammarAnalyzer.ContainsUnresolvedFifthBounce(
            new[] { 0, 4, 3, 2, 1 }, ModalContract.Get(1), wordIsCadential: false));
    }
}
