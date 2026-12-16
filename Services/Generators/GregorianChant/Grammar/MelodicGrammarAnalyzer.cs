using System.Collections.Generic;
using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// Severity of a detected grammar finding.
/// </summary>
public enum GrammarSeverity
{
    /// <summary>An unambiguous hard-rule violation (e.g. a sixth, a tritone, an ambitus breach).</summary>
    Hard,

    /// <summary>
    /// A construct that is only legal under context the local analyzer does not yet have
    /// (e.g. a bare fifth, legal only between structural modal degrees under LEAP-STRUCT-02).
    /// Surfaced for review rather than asserted illegal.
    /// </summary>
    Review,
}

/// <summary>
/// One grammar finding against a degree sequence.
/// </summary>
/// <param name="RuleId">The grammar rule id (e.g. <c>LEAP-MAX-01</c>) from ZylafaunMelodicGrammar_Final.md.</param>
/// <param name="Severity">Hard violation vs. needs-review.</param>
/// <param name="Index">
/// Index into the analyzed degree sequence the finding attaches to. For an interval rule
/// this is the index of the SECOND degree of the offending adjacency; for a single-note
/// rule (ambitus, exposed B-step) it is that note's index.
/// </param>
/// <param name="Reason">Short human-readable description, suitable for a trace/inspector log.</param>
public sealed record GrammarViolation(
    string RuleId,
    GrammarSeverity Severity,
    int Index,
    string Reason);

/// <summary>
/// Stateless analyzer for the LOCAL hard rules of the chant melodic grammar
/// (ZylafaunMelodicGrammar_Final.md). It walks a degree sequence (scale degrees relative
/// to the modal finalis) and reports every adjacency / note that breaches a rule it can
/// decide without obligation state, scoring, or structural-pair context.
///
/// <para><b>Scope (Phase 1a).</b> This is the shared legality core that both the
/// detect-only backstop and later enforcement build on. It currently covers the rules
/// that are decidable from degrees + mode alone:</para>
/// <list type="bullet">
///   <item><c>LEAP-MAX-01</c> — interval size &gt; a fifth is rejected (sixth, seventh,
///     ninth, …). The fifth itself is surfaced as <see cref="GrammarSeverity.Review"/>
///     because its legality is gated (LEAP-STRUCT-02) and needs structural-pair context
///     this analyzer does not yet have.</item>
///   <item><c>LEAP-HEAL-03</c> — a leap of a fourth or larger that is not resolved by
///     contrary stepwise motion within two notes and does not land on the final or tenor
///     (the "uncompensated leap" detector; the cadence-target exception arrives with
///     enforcement).</item>
///   <item><c>LEAP-CONSEC-04</c> — consecutive-interval discipline: two adjacent
///     intervals each ≥ a fourth (compounding or zigzag), and same-direction stacked
///     thirds that do not outline the modal triad (final/mediant/tenor — the authentic
///     intonation arpeggiation is the only licensed third-chain).</item>
///   <item><c>CONTOUR-SYM-01</c> — a strictly-moving 5-note mirror palindrome
///     (X-Y-Z-Y-X, all intervals sounding) that is NOT final-anchored: the turn at
///     dead center reads as a static ornament rather than a directed gesture, and the
///     unanchored form suspends a tertian dyad. Final-anchored mirrors (D-E-F-E-D)
///     are idiomatic and exempt. Review, not Hard.</item>
///   <item><c>MOD-TRITONE-02</c> — a melodic tritone between adjacent degrees (degree
///     layer; the inflection-layer rendered-pitch check is applied later at emission).</item>
///   <item><c>MOD-AMBITUS-01</c> — a degree more than one step beyond the mode's ambitus
///     band (edge dwelling is soft and not reported here).</item>
///   <item><c>MOD-BSTEP-03</c> — the mutable B-step standing in a structurally exposed
///     position (the sequence's opening or closing note).</item>
/// </list>
///
/// <para>Because it validates EVERY adjacency, passing a concatenated cross-word /
/// cross-phrase / cross-unit degree sequence makes it cover those joins (JOIN-ALL-01).
/// Rules that need obligation carry, soft scoring, leap healing, function context, or
/// structural-pair data are deliberately not here yet — see ISSUES.md ISS-040.</para>
/// </summary>
public static class MelodicGrammarAnalyzer
{
    // Interval sizes are UNREDUCED scale-degree distances (a ninth must not collapse to a
    // second): size = abs(next - prev). 1 step, 2 third, 3 fourth, 4 fifth, 5 sixth, …
    private const int OrdinaryLeapMax = 3; // fourth — ordinary leap ceiling
    private const int StructuralLeapMax = 4; // fifth — gated (LEAP-STRUCT-02)
    private const int AmbitusHardOvershoot = 1; // MOD-AMBITUS-01 HardOvershoot
    private const int HealThreshold = 3; // a fourth or larger sets the heal obligation (LEAP-HEAL-03)
    private const int HealWindow = 2;    // contrary-step recovery must arrive within this many intervals

    /// <summary>
    /// Analyzes a degree sequence for the given mode. Returns an empty list when the
    /// sequence is fully well-formed under the implemented rules.
    /// </summary>
    public static ImmutableArray<GrammarViolation> Analyze(IReadOnlyList<int> degrees, int mode)
        => Analyze(degrees, ModalContract.Get(mode));

    /// <summary>
    /// Analyzes a degree sequence against an explicit modal contract.
    /// </summary>
    public static ImmutableArray<GrammarViolation> Analyze(IReadOnlyList<int> degrees, ModalContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (degrees is null || degrees.Count == 0)
            return ImmutableArray<GrammarViolation>.Empty;

        var findings = ImmutableArray.CreateBuilder<GrammarViolation>();

        // ── Interval / leap rules over every adjacency (covers joins) ──
        for (int i = 1; i < degrees.Count; i++)
        {
            int prev = degrees[i - 1];
            int cur = degrees[i];
            int size = System.Math.Abs(cur - prev);

            // MOD-TRITONE-02 — melodic tritone (degree layer).
            if (contract.IsTritone(prev, cur))
            {
                findings.Add(new GrammarViolation(
                    "MOD-TRITONE-02", GrammarSeverity.Hard, i,
                    $"Tritone leap between degrees {prev} and {cur}."));
            }

            // LEAP-MAX-01 / LEAP-STRUCT-02 — interval ceiling.
            if (size > StructuralLeapMax)
            {
                findings.Add(new GrammarViolation(
                    "LEAP-MAX-01", GrammarSeverity.Hard, i,
                    $"Interval size {size} ({IntervalName(size)}) exceeds the fifth ceiling, " +
                    $"{prev}->{cur}."));
            }
            else if (size == StructuralLeapMax)
            {
                // A fifth is legal only between structural modal degrees and only when
                // stabilized (LEAP-STRUCT-02); the local analyzer cannot decide the
                // structural-pair part yet (needs ModeProfile).
                findings.Add(new GrammarViolation(
                    "LEAP-STRUCT-02", GrammarSeverity.Review, i,
                    $"Fifth {prev}->{cur}: legal only as a gated structural leap; verify pair + stabilization."));
            }

            // LEAP-HEAL-03 — a leap (fourth or larger) must be resolved by contrary
            // stepwise motion within HealWindow, UNLESS it lands on a stabilizing
            // structural tone (final/tenor) or is discharged by repetition. The
            // cadence-target and full structural-pair exceptions need ModeProfile and
            // arrive with enforcement; this is the "uncompensated leap" detector.
            if (size >= HealThreshold && !IsLeapHealed(degrees, i, contract))
            {
                findings.Add(new GrammarViolation(
                    "LEAP-HEAL-03", GrammarSeverity.Hard, i,
                    $"Uncompensated leap {prev}->{cur} ({IntervalName(size)}): no contrary " +
                    $"stepwise recovery within {HealWindow} notes, and it does not land on the final or tenor."));
            }

            // LEAP-CONSEC-04 — consecutive-interval discipline (ISS-048). Two locally
            // decidable clauses: (a) two adjacent intervals each ≥ a fourth are
            // rejected whether they compound or zigzag (parity with the walker's
            // 2026-06-10 filter); (b) a chain of two same-direction thirds is the
            // triad arpeggiation and is licensed ONLY when it outlines the modal
            // triad (final/mediant/tenor, any octave — the authentic intonation);
            // any other tertian chain projects a harmonic, not modal, skeleton.
            if (i >= 2)
            {
                int prevInterval = degrees[i - 1] - degrees[i - 2];
                int prevSize = System.Math.Abs(prevInterval);

                if (prevSize >= HealThreshold && size >= HealThreshold)
                {
                    findings.Add(new GrammarViolation(
                        "LEAP-CONSEC-04", GrammarSeverity.Hard, i,
                        $"Consecutive leaps {degrees[i - 2]}->{prev}->{cur}: two adjacent " +
                        $"intervals each a fourth or larger."));
                }
                // ANGULAR CHORD OUTLINE (ISS-048 stacked thirds + ISS-051 mixed
                // contour, unified): two disjunct intervals arpeggiating a tertian
                // triad off the modal triad and NOT resolving on the final or tenor.
                // Covers both the same-direction third chain (2-4-6) and the mixed
                // third-up/fifth-down shape (melody-8 m6 A-C-F = 4-6-2), while a
                // structural-landing arpeggio (a triadic ascent onto the tenor) is
                // a licensed intonation gesture and exempt.
                else if (contract.IsAngularChordOutline(degrees[i - 2], prev, cur))
                {
                    findings.Add(new GrammarViolation(
                        "LEAP-CONSEC-04", GrammarSeverity.Hard, i,
                        $"Angular chord outline {degrees[i - 2]}->{prev}->{cur}: two disjunct " +
                        $"intervals arpeggiate a tertian triad off the modal triad without " +
                        $"resolving on the final or tenor."));
                }
            }
        }

        // ── Contour symmetry (CONTOUR-SYM-01, ISS-048) ──
        // A strictly-moving 5-note mirror palindrome (X-Y-Z-Y-X with every interval
        // sounding) turns at dead center: formally symmetric — a static ornament,
        // not a directed gesture (the hard extreme of SCORE-CONTOUR-03's
        // over-regular arch). LICENSED when final-anchored (an endpoint or the
        // center on the final, any octave — D-E-F-E-D asserts the final); flagged
        // otherwise (A-G-F-G-A suspends the mediant–tenor third with the final
        // absent). Span 5 suffices: any longer odd mirror contains one. Interior
        // repetition (pressus, recitation) exempts. Review: authored cells/corpus
        // may carry a licensed arch worth seeing, not asserting illegal.
        for (int i = 4; i < degrees.Count; i++)
        {
            // The window must be a complete FIGURE: its X a contour extremum (or
            // the sequence start), not a passing tone — the interior windows of a
            // longer stepwise arch (D-E-F-G-F-E-D) open mid-climb and are exempt.
            bool figureStart = i - 5 < 0
                || System.Math.Sign(degrees[i - 4] - degrees[i - 5])
                    != System.Math.Sign(degrees[i - 3] - degrees[i - 4]);

            if (figureStart
                && degrees[i] == degrees[i - 4] && degrees[i - 1] == degrees[i - 3]
                && degrees[i - 3] != degrees[i - 4]
                && degrees[i - 2] != degrees[i - 3]
                && degrees[i] != degrees[i - 1]
                && Mod7(degrees[i]) != 0
                && Mod7(degrees[i - 2]) != 0)
            {
                findings.Add(new GrammarViolation(
                    "CONTOUR-SYM-01", GrammarSeverity.Review, i,
                    $"Mirror-symmetric figure {degrees[i - 4]}-{degrees[i - 3]}-{degrees[i - 2]}" +
                    $"-{degrees[i - 1]}-{degrees[i]} off the final: contour turns at dead center " +
                    $"— static ornament rather than directed gesture."));
            }
        }

        // ── Circling (CONTOUR-CIRC-01, ISS-050) ──
        // A five-note double turn — the same tone struck at window positions 1, 3
        // and 5 with conjunct interjections on OPPOSITE sides (D-C-D-E-D, the
        // melody-7 mm. 24–25 specimen) — re-strikes its centre the way recitation
        // re-strikes the tenor. Licensed ON the reciting tone only; anywhere else
        // it is a turn ORNAMENT (figuration, not prose), and centred on the final
        // it spends the cadence: each strike is a micro-arrival on the tone of
        // repose. Same-side interjections are the period-2 wobble (separately
        // banned); repetition inside the window exempts (recitation shapes).
        for (int i = 4; i < degrees.Count; i++)
        {
            int x = degrees[i];
            if (degrees[i - 2] != x || degrees[i - 4] != x) continue;
            int below = degrees[i - 3] - x;
            int above = degrees[i - 1] - x;
            if (below == 0 || above == 0) continue;
            if (System.Math.Abs(below) > 2 || System.Math.Abs(above) > 2) continue;
            if (System.Math.Sign(below) == System.Math.Sign(above)) continue;
            if (x == contract.TenorDegree) continue; // recitation licence

            findings.Add(new GrammarViolation(
                "CONTOUR-CIRC-01", GrammarSeverity.Review, i,
                $"Circling: degree {x} struck three times in five notes " +
                $"({degrees[i - 4]}-{degrees[i - 3]}-{degrees[i - 2]}-{degrees[i - 1]}-{degrees[i]}) " +
                $"off the reciting tone — a turn ornament" +
                (Mod7(x) == 0 ? ", and on the FINAL it spends the cadence mid-line" : "") + "."));
        }

        // ── Per-note modal rules ──
        int? bStepMod7 = MutableBStepMod7(contract.Mode);
        for (int i = 0; i < degrees.Count; i++)
        {
            int degree = degrees[i];

            // MOD-AMBITUS-01 — more than one step beyond the band.
            if (degree > contract.Ambitusceiling + AmbitusHardOvershoot)
            {
                findings.Add(new GrammarViolation(
                    "MOD-AMBITUS-01", GrammarSeverity.Hard, i,
                    $"Degree {degree} exceeds ceiling {contract.Ambitusceiling} by more than {AmbitusHardOvershoot}."));
            }
            else if (degree < contract.AmbitusFloor - AmbitusHardOvershoot)
            {
                findings.Add(new GrammarViolation(
                    "MOD-AMBITUS-01", GrammarSeverity.Hard, i,
                    $"Degree {degree} below floor {contract.AmbitusFloor} by more than {AmbitusHardOvershoot}."));
            }

            // MOD-BSTEP-03 — mutable B-step in a structurally exposed position.
            // Exposed positions decidable locally: the sequence opening (i == 0) and
            // closing (i == last). Cadence-anchor / tenor-substitute exposure needs
            // function context and is added in a later phase.
            if (bStepMod7 is int bs && Mod7(degree) == bs)
            {
                bool isOpening = i == 0;
                bool isClosing = i == degrees.Count - 1;
                if (isOpening || isClosing)
                {
                    string where = isOpening ? "opening" : "closing";
                    findings.Add(new GrammarViolation(
                        "MOD-BSTEP-03", GrammarSeverity.Hard, i,
                        $"Mutable B-step (degree {degree}) in structurally exposed {where} position."));
                }
            }
        }

        return findings.ToImmutable();
    }

    /// <summary>
    /// Whether a realized WORD contains a gesture-scale near-mirror —
    /// CONTOUR-SYM-02 (ISS-048 follow-up; melody-5 mm. 35–36: the Cauda
    /// F-A-G-F-E-G-A-F; melody-6 mm. 11–12: A-G-E-F-G-A opening a 9-note word).
    /// The word is segmented into maximal strictly-moving RUNS — a repetition
    /// (pressus, recitation) is an ARTICULATION that bounds a gesture, not a
    /// solvent that dissolves the test (the original whole-word form exempted
    /// melody-6's mirror because of the repercussion tail AFTER it). A run is an
    /// offending gesture when it is (a) at least six notes, (b) mirror-symmetric:
    /// every pair d[i]/d[m-1-i] matches exactly, EXCEPT that an even-length run's
    /// centre pair may differ by a single step (the palindrome's doubled centre
    /// elided into a passing tone — the melody-5/6 form), and (c) NOT
    /// final-anchored: neither the shared endpoints nor a centre note sounds the
    /// final (any octave). Such a gesture retraces its own pitch path around a
    /// turn at dead centre — the ear catches the rhyme and hears a designed
    /// motive (verse), where chant is musical prose. Five-note strict mirrors
    /// belong to CONTOUR-SYM-01's window rule; runs start at six, so the two do
    /// not overlap. Shared single-authority definition: consumed by the walker's
    /// per-note filter, the all-paths gate in <c>DefaultMelodicSegmentBehavior</c>
    /// (the cento/corpus choke point), and <c>FunctionalConformanceAnalyzer</c>
    /// detection.
    /// </summary>
    public static bool IsUnanchoredMirrorGesture(IReadOnlyList<int> degrees)
    {
        if (degrees is null || degrees.Count < 6) return false;
        int n = degrees.Count;

        int start = 0;
        for (int i = 1; i <= n; i++)
        {
            // A run ends at the sequence end or where a repetition articulates.
            if (i < n && degrees[i] != degrees[i - 1]) continue;
            if (IsUnanchoredMirrorRun(degrees, start, i - 1)) return true;
            start = i;
        }
        return false;
    }

    /// <summary>
    /// Whether the sequence contains an unlicensed CIRCLING figure
    /// (CONTOUR-CIRC-01, ISS-050): the same tone struck three times in five notes
    /// with conjunct opposite-side interjections, centred anywhere but the
    /// reciting tone. List-level twin of the windowed scan in
    /// <see cref="Analyze(System.Collections.Generic.IReadOnlyList{int}, ModalContract)"/>,
    /// consumed by the all-paths gate in <c>DefaultMelodicSegmentBehavior</c> so
    /// the cento/corpus paths answer to the rule, not only the walker.
    /// </summary>
    public static bool ContainsUnlicensedCircling(IReadOnlyList<int> degrees, ModalContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (degrees is null || degrees.Count < 5) return false;

        for (int i = 4; i < degrees.Count; i++)
        {
            int x = degrees[i];
            if (degrees[i - 2] != x || degrees[i - 4] != x) continue;
            int below = degrees[i - 3] - x;
            int above = degrees[i - 1] - x;
            if (below == 0 || above == 0) continue;
            if (System.Math.Abs(below) > 2 || System.Math.Abs(above) > 2) continue;
            if (System.Math.Sign(below) == System.Math.Sign(above)) continue;
            if (x == contract.TenorDegree) continue;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Whether the sequence contains a SUB-FINAL OVERSHOOT (CONTOUR/FUNC-FLOOR,
    /// ISS-053; melody-2 mm. 35–36: A-G-D-C = 4,3,0,-1) — a descent below the
    /// finalis reached by a descending leap (a fourth or wider), via the shared
    /// <see cref="ModalContract.IsSubfinalOvershoot"/> (authentic-only, leap-gated).
    /// List-level twin of the walker's per-note filter, consumed by the recitation
    /// gesture gate and the cento/corpus authored-material gate in
    /// <c>DefaultMelodicSegmentBehavior</c> so those paths answer to the rule, not
    /// only the walker. Recitation-scoping (this is a register fault, idiomatic
    /// outside a Sustained word) is the CALLER's — both call sites gate on the
    /// Sustained category; the predicate itself is shape-only.
    /// </summary>
    public static bool ContainsSubfinalOvershoot(IReadOnlyList<int> degrees, ModalContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (degrees is null || degrees.Count < 2) return false;

        for (int i = 1; i < degrees.Count; i++)
        {
            int a = i >= 2 ? degrees[i - 2] : degrees[i - 1];
            if (contract.IsSubfinalOvershoot(a, degrees[i - 1], degrees[i]))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Whether the sequence contains a FRAMED (outlined) TRITONE (ISS-057;
    /// melody-2 asset "2-4" mm. 11–12: a contour valley on E and the next arch's
    /// apex on B♭ a tritone above it). UNLIKE the adjacent melodic tritone
    /// (MOD-TRITONE-02) the two notes are NON-adjacent and every step between them
    /// is conformant — the diabolus is in the contour FRAME, a local MINIMUM and
    /// the NEXT local MAXIMUM that rises out of it, measured by the shared
    /// semitone-based <see cref="ModalContract.IsTritone"/> (E–B♭-aware). Scans the
    /// RISING frames only (valley → next peak), per the user obs; the symmetric
    /// peak → next-valley case is a possible follow-up.
    ///
    /// <para>This is the INTRA-word twin of the walker's running-minimum filter.
    /// The walker SEEDS its running minimum with the prior word's inherited valley,
    /// so it can judge an apex against a valley a whole word back — the cross-word
    /// frame, which a single-word list scan cannot see. This predicate therefore
    /// catches only the within-word case; it is consumed by the all-paths gate in
    /// <c>DefaultMelodicSegmentBehavior</c> so an intra-word framed tritone in a
    /// cento/corpus word is re-walked, while the cross-word elimination is the
    /// walker threading's job (ISS-057 #2/#3). A plateau preserves the ascent
    /// direction, so A-B♭-B♭-A still turns at the B♭ apex.</para>
    /// </summary>
    public static bool ContainsFramedTritone(IReadOnlyList<int> degrees, ModalContract contract)
        => ContainsFramedTritone(degrees, contract, default);

    /// <summary>
    /// D239 overload: measures the frame on the notes as they will SOUND. When
    /// <paramref name="semitoneAdjustments"/> is length-aligned with
    /// <paramref name="degrees"/> (the modal-color pass's per-note output),
    /// each note's semitone is the scale reading plus its adjustment — so a
    /// valley-F-to-apex-B arch whose B the pass sings flat spans a fifth, not
    /// the diabolus, and is not flagged. Default/empty reads the plain scale,
    /// exactly as the one-argument form always has.
    /// </summary>
    public static bool ContainsFramedTritone(
        IReadOnlyList<int> degrees, ModalContract contract,
        System.Collections.Immutable.ImmutableArray<int> semitoneAdjustments)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (degrees is null || degrees.Count < 2) return false;

        bool colored = !semitoneAdjustments.IsDefaultOrEmpty
            && semitoneAdjustments.Length == degrees.Count;
        int SoundingSemis(int index) => contract.DegreeToSemitone(degrees[index])
            + (colored ? semitoneAdjustments[index] : 0);

        int runningMinIndex = 0; // lowest degree since the last confirmed peak
        int lastDir = 0;         // sign of the last NONZERO interval (a plateau defers)

        for (int i = 1; i < degrees.Count; i++)
        {
            int interval = degrees[i] - degrees[i - 1];

            // A strict descent after a rise confirms degrees[i-1] as a local
            // maximum — the apex of the arch launched from the running minimum.
            bool turnedDown = interval < 0 && lastDir > 0;
            if (turnedDown
                && System.Math.Abs(SoundingSemis(runningMinIndex) - SoundingSemis(i - 1)) == 6)
                return true;

            // Reset the valley search at each confirmed peak; otherwise deepen it.
            if (turnedDown || degrees[i] < degrees[runningMinIndex])
                runningMinIndex = i;

            if (interval != 0)
                lastDir = System.Math.Sign(interval);
        }
        return false;
    }

    /// <summary>
    /// Whether the sequence contains an UNRESOLVED double-fifth BOUNCE (ISS-058;
    /// asset "2-7" mm. 42–43: A D A G F G E E D — A→D→A, a descending fifth answered
    /// by an ascending fifth back to the tenor). A fifth (±4 scale degrees)
    /// immediately answered by a CONTRARY fifth leaves the line maximally unsettled
    /// — it has spent two structural leaps and arrived nowhere it can rest — so the
    /// user's rule (2026-06-14) is that the bounce must then DESCEND, strictly (no
    /// upward reversal; a repeated/held note is allowed; a downward LEAP does not
    /// count — that is more leaping, not settling), by at least four scale degrees
    /// before any reversal. From the tenor that is a committed return to the final.
    /// The 3-degree leap-debt model is too weak here precisely because repetition
    /// AND same-direction steps DEFER under it, which lets the descent bounce back
    /// up mid-fall (the F→G the user flagged).
    ///
    /// <para>EXEMPT when the second (contrary) fifth lands on a cadential TERMINAL —
    /// the final (mod-7 == 0, any octave), or, in a cadential word
    /// (<paramref name="wordIsCadential"/>), the word's own closing note (the
    /// Mediatio / Terminatio arrival): there the leap IS the repose and no further
    /// descent is owed (e.g. <c>D A D</c> cadencing on the final).</para>
    ///
    /// <para>The walker cannot produce a bounce at all (it bans back-to-back leaps),
    /// so this governs AUTHORED material — consumed by the cento/corpus gate
    /// (<c>ViolatesHardCentoGrammar</c>) and the all-paths gate in
    /// <c>DefaultMelodicSegmentBehavior</c>, which re-walk an offending word into a
    /// settled cadence. Within-word only: a descent that completes in the NEXT word
    /// is a cross-word residual (ISS-058).</para>
    /// </summary>
    public static bool ContainsUnresolvedFifthBounce(
        IReadOnlyList<int> degrees, ModalContract contract, bool wordIsCadential)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (degrees is null || degrees.Count < 3) return false;

        const int Fifth = 4;           // a perfect fifth = 4 scale degrees
        const int RequiredDescent = 4; // scale degrees of committed descent owed
        const int DownLeap = 3;        // a fourth or wider, descending — not "settling"

        for (int i = 1; i + 1 < degrees.Count; i++)
        {
            int first = degrees[i] - degrees[i - 1];
            int second = degrees[i + 1] - degrees[i];

            // A fifth answered by a CONTRARY fifth (the bounce); the second fifth
            // lands at index i+1.
            if (System.Math.Abs(first) != Fifth || System.Math.Abs(second) != Fifth) continue;
            if (System.Math.Sign(first) == System.Math.Sign(second)) continue;

            int landIdx = i + 1;
            int landing = degrees[landIdx];

            // Terminal-cadence exemption: the second fifth IS the repose.
            if (Mod7(landing) == 0) continue;                              // lands on the final
            if (wordIsCadential && landIdx == degrees.Count - 1) continue; // the word's cadential close

            // Resolution: a strictly downward run (repetition allowed, no upward
            // step, no downward leap) that descends at least RequiredDescent degrees
            // before any reversal.
            bool resolved = false;
            for (int k = landIdx + 1; k < degrees.Count; k++)
            {
                int step = degrees[k] - degrees[k - 1];
                if (step > 0) break;            // upward reversal — the bounce-up the user flagged
                if (-step >= DownLeap) break;   // a downward leap is more leaping, not settling
                if (landing - degrees[k] >= RequiredDescent) { resolved = true; break; }
            }
            if (!resolved) return true;
        }
        return false;
    }

    /// <summary>
    /// Whether a window at the start or end of <paramref name="degrees"/> outlines the
    /// tonic triad — final + third + fifth, i.e. scale-degree classes 0, 2, 4 (mod 7) —
    /// or a "proximate" outline: all three triad classes present within the window with at
    /// most ONE non-triad connective tone. The mode-1 cadence A-F-E-D (degrees
    /// <c>[4,2,1,0]</c>) is the canonical case: classes 4, 2, 0 are all present and E (1)
    /// is the lone passing tone. A purely stepwise cadence such as F-E-D (<c>[2,1,0]</c>)
    /// is NOT flagged — the fifth (class 4) is absent. ISS-061.
    /// </summary>
    /// <param name="windowSize">How many edge notes to inspect (the spec pins this at four).</param>
    /// <param name="atStart">
    /// True to inspect the FIRST <paramref name="windowSize"/> notes (an opening head);
    /// false to inspect the LAST (a cadence tail).
    /// </param>
    public static bool ContainsTonicTriadOutline(IReadOnlyList<int> degrees, int windowSize, bool atStart)
    {
        if (degrees is null) return false;
        int n = degrees.Count;
        // Need at least three notes to carry all three triad members.
        if (n < 3 || windowSize < 3) return false;

        int count = System.Math.Min(windowSize, n);
        int lo = atStart ? 0 : n - count;
        int hi = lo + count; // exclusive

        bool hasRoot = false, hasThird = false, hasFifth = false;
        int nonTriad = 0;
        for (int i = lo; i < hi; i++)
        {
            switch (Mod7(degrees[i]))
            {
                case 0: hasRoot = true; break;
                case 2: hasThird = true; break;
                case 4: hasFifth = true; break;
                default: nonTriad++; break;
            }
        }

        return hasRoot && hasThird && hasFifth && nonTriad <= 1;
    }

    /// <summary>
    /// Whether the previous word's tail and the first two notes of <paramref name="degrees"/>
    /// spell a FOREIGN tertian triad straddling the word seam (ISS-061; asset "1" mm. 32–33:
    /// a Tenor tail C into a Termination head F-A = the F-major arpeggio C-F-A rising to the
    /// tenor). Each word is individually clean — the Tenor word merely ends on C, the
    /// Termination word merely opens F-A-G — so the within-word angular-outline gate never
    /// sees the arpeggio, and would in any case exempt one landing on the tenor. The triad
    /// emerges only at the join, where the modern ear reads it as tonal rather than modal.
    ///
    /// <para>Foreign-triad-only by construction (<see cref="ModalContract.OutlinesForeignTriad"/>):
    /// the legitimate modal intonation D-F-A is the mode's OWN triad, never "foreign", so it
    /// is spared. Both seam intervals must be disjunct leaps (a third or wider) — a step
    /// cannot be a member of a tertian stack — so an ordinary stepwise join never flags.</para>
    /// </summary>
    public static bool SeamOutlinesForeignTriad(
        int? previousTailDegree, IReadOnlyList<int> degrees, ModalContract contract)
    {
        if (previousTailDegree is not int tail) return false;            // first word of a phrase
        if (contract is null || degrees is null || degrees.Count < 2) return false;
        int a = tail, b = degrees[0], c = degrees[1];
        if (System.Math.Abs(b - a) < 2 || System.Math.Abs(c - b) < 2) return false; // both disjunct
        return contract.OutlinesForeignTriad(a, b, c);
    }

    private static bool IsUnanchoredMirrorRun(IReadOnlyList<int> degrees, int lo, int hi)
    {
        int m = hi - lo + 1;
        if (m < 6) return false;

        for (int a = 0; a < m / 2; a++)
        {
            int diff = degrees[lo + a] - degrees[lo + m - 1 - a];
            bool centrePair = m % 2 == 0 && a == m / 2 - 1;
            if (centrePair ? System.Math.Abs(diff) > 1 : diff != 0)
                return false;
        }

        // Final anchoring exempts: the gesture asserts the final at its endpoints
        // or at its turning centre.
        return Mod7(degrees[lo]) != 0
            && Mod7(degrees[lo + (m - 1) / 2]) != 0
            && Mod7(degrees[lo + m / 2]) != 0;
    }

    /// <summary>
    /// Whether the leap ending at interval index <paramref name="i"/> is resolved.
    /// Healed when it lands on a stabilizing structural tone (the final, mod-7 == 0, or
    /// the tenor), is followed within <see cref="HealWindow"/> by a contrary-direction
    /// step, or is discharged by an immediate repetition of the landing pitch. The
    /// landing-on-cadence-target and full structural-pair exceptions need ModeProfile and
    /// are added with enforcement.
    /// </summary>
    private static bool IsLeapHealed(IReadOnlyList<int> degrees, int i, ModalContract contract)
    {
        int prev = degrees[i - 1];
        int cur = degrees[i];

        // Discharge by landing on a stabilizing structural tone.
        if (Mod7(cur) == 0) return true;              // lands on the final (any octave)
        if (cur == contract.TenorDegree) return true; // lands on the tenor/reciting tone

        int leapDir = System.Math.Sign(cur - prev);
        for (int w = 1; w <= HealWindow; w++)
        {
            int j = i + w; // the interval degrees[j-1] -> degrees[j]
            if (j >= degrees.Count) break;
            int step = degrees[j] - degrees[j - 1];
            int sz = System.Math.Abs(step);
            if (sz == 0) return true;                                   // repetition stabilizes
            if (sz == 1 && System.Math.Sign(step) == -leapDir) return true; // contrary step heals
        }
        return false;
    }

    /// <summary>
    /// The mod-7 position of the mode's MUTABLE B-step, or null for modes whose B is fixed
    /// natural (Deuterus, modes 3/4). Mirrors the layout in
    /// the retired AccidentalInflectionPass (now ModalColorPass) and extends it to the Tritus modes (5/6),
    /// whose B is flat by default.
    /// </summary>
    private static int? MutableBStepMod7(int mode) => mode switch
    {
        1 or 2 => 5, // D finalis: D=0 E=1 F=2 G=3 A=4 B=5 C=6
        5 or 6 => 3, // F finalis: F=0 G=1 A=2 B=3 C=4 D=5 E=6
        7 or 8 => 2, // G finalis: G=0 A=1 B=2 C=3 D=4 E=5 F=6
        _ => null,   // Deuterus (3/4): B is natively B-natural — not mutable
    };

    private static int Mod7(int degree)
    {
        int r = degree % 7;
        return r < 0 ? r + 7 : r;
    }

    private static string IntervalName(int size) => size switch
    {
        0 => "unison",
        1 => "step",
        2 => "third",
        3 => "fourth",
        4 => "fifth",
        5 => "sixth",
        6 => "seventh",
        7 => "octave",
        _ => $"{size + 1}th",
    };
}
