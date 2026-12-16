using System.Collections.Frozen;
using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// Immutable record describing the structural commitments of a single Modal mode (1–9).
/// Modes 1–8 are the Gregorian octoechos; mode 9 is Aeolian (Glarean's Mode IX, final A) —
/// a post-Gregorian modal extension with no chant corpus behind it (stochastic-only).
/// All pitch values are expressed as <b>scale degrees</b> (diatonic step positions relative
/// to the Finalis): finalis = 0, each ascending scale step = +1, octave = +7.
///
/// <para>Scale degrees are the native coordinate system for all chant generation, obligation
/// scoring, and pattern matching. Semitone conversion is deferred to two boundaries:
/// (a) <see cref="SchematicProcessor"/> → MIDI, and (b) cross-modal transposition
/// (centonization β pathway). Use <see cref="DegreeToSemitone"/> for these conversions.</para>
///
/// <para>The ModalContract encodes the data from §2 of the Obligations specification:
/// Finalis, Tenor, Mediant, Ambitus bounds, Subfinal permission, and mode-class.
/// It does NOT encode Repercussio (which is a usage-probability modifier, not a
/// structural pitch) or Differentiae (which require a keyed lookup by antiphon incipit).</para>
///
/// <para>Retrieve via <see cref="ModalContract.Get"/>.</para>
/// </summary>
public sealed record ModalContract
{
    /// <summary>Mode number (1–9; 9 = Aeolian).</summary>
    public required int Mode { get; init; }

    /// <summary>
    /// Human-readable name (e.g., "Dorian (authentic)").
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Authentic or Plagal. Drives centripetal bias direction weighting.
    /// </summary>
    public required ModeClass ModeClass { get; init; }

    /// <summary>
    /// The Finalis degree — always 0 by definition.
    /// Present explicitly for clarity and self-documenting API.
    /// </summary>
    public int FinalisDegree => 0;

    /// <summary>
    /// The Tenor (reciting tone / cofinal) as a scale degree position above the Finalis.
    /// Enumerated per mode per §2.2 of the Obligations specification.
    /// </summary>
    public required int TenorDegree { get; init; }

    /// <summary>
    /// The Mediant degree (scale position above Finalis). The obligatory intermediate
    /// structural cadence point between Tenor-dominated recitation and terminal
    /// convergence on the Finalis.
    /// </summary>
    public required int MediantDegree { get; init; }

    /// <summary>
    /// All cadence-eligible degrees for this mode (final, tenor, mediant, co-dominants).
    /// This list is user-editable via the mode/framework tab and should be referenced
    /// by cadence/segmentation logic for determining valid cadence targets.
    /// </summary>
    public ImmutableArray<int> CadenceEligibleDegrees { get; init; } = ImmutableArray<int>.Empty;

    /// <summary>
    /// Upper boundary of the permitted pitch range, in scale degrees above the Finalis.
    /// Authentic modes: octave above = 7.
    /// Plagal modes: typically a fourth/fifth above = 4.
    /// </summary>
    public required int Ambitusceiling { get; init; }

    /// <summary>
    /// Lower boundary of the permitted pitch range, in scale degrees relative to the Finalis
    /// (0 or negative). Authentic modes: -1 (one subfinal step).
    /// Plagal modes: -3 (a fourth below Finalis).
    /// </summary>
    public required int AmbitusFloor { get; init; }

    /// <summary>
    /// Whether the Subfinal (one step below the Finalis) is permitted.
    /// True for modes 1, 2, 3, 4, 7, 8. False for mode 5 (Lydian: F is the
    /// absolute floor) and mode 6 (Hypolydian: shares the Lydian constraint).
    /// </summary>
    public required bool SubfinalPermitted { get; init; }

    /// <summary>
    /// The scale degree of the step below the Finalis (when permitted).
    /// Always -1 in scale degree space (one step down). 0 when not applicable.
    /// </summary>
    public required int SubfinalDegree { get; init; }

    /// <summary>
    /// Semitone intervals between consecutive scale degrees within one octave.
    /// Index 0 = finalis→degree 1, index 1 = degree 1→degree 2, etc.
    /// Length is always 7 (one octave of the diatonic modal scale).
    /// Used by <see cref="DegreeToSemitone"/> for boundary conversion to MIDI.
    /// </summary>
    public required ImmutableArray<int> ScaleIntervals { get; init; }

    /// <summary>
    /// The mod-7 remainder of the mutable B-step in this mode's degree space —
    /// the degree chant treats as an INFLECTION (B♭/B♮ mutability), not a
    /// thoroughfare. Null for Deuterus (modes 3/4), where B is natively
    /// B-natural and fully diatonic. Mirrors the analyzer's MOD-BSTEP-03
    /// mapping; consumed by the walker's mutable-degree scarcity weighting
    /// (2026-06-11, tessitura/centricity work).
    /// </summary>
    public int? MutableStepMod7 => Mode switch
    {
        1 or 2 => 5, // D finalis: D=0 E=1 F=2 G=3 A=4 B=5 C=6
        5 or 6 => 3, // F finalis: F=0 G=1 A=2 B=3 C=4 D=5 E=6
        7 or 8 => 2, // G finalis: G=0 A=1 B=2 C=3 D=4 E=5 F=6
        _ => null,   // Deuterus (3/4) and Aeolian (9): B is natively B-natural — not mutable
    };

    // ════════════════════════════════════════════════════════════════
    // Conversion
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Converts a scale degree to semitones above the finalis using this mode's
    /// <see cref="ScaleIntervals"/>. Handles negative degrees and multi-octave spans.
    /// In modes 1 and 2 a B below the final reads B natural (D236 third amendment,
    /// <see cref="ModalColorOptions.LowBNaturalInScale"/>).
    /// This is a boundary conversion — use only at the SchematicProcessor → MIDI
    /// boundary or for cross-modal transposition.
    /// </summary>
    public int DegreeToSemitone(int scaleDegree)
    {
        if (scaleDegree == 0)
            return 0;

        int octaves = Math.DivRem(scaleDegree, 7, out int remainder);

        // Normalize negative remainder
        if (remainder < 0)
        {
            remainder += 7;
            octaves--;
        }

        int semitones = 0;
        for (int i = 0; i < remainder; i++)
            semitones += ScaleIntervals[i];

        // D236 third amendment (2026-11-25): in modes 1 and 2 a B below the final is B natural
        // in the scale itself (the gamut has no B-flat in the low octave; the antiphons never mark
        // it flat, 0 of 86); the B above the final stays B-flat. Switch:
        // ModalColorOptions.LowBNaturalInScale.
        if (scaleDegree < 0 && remainder == 5 && Mode is 1 or 2
            && ModalColorOptions.Current.LowBNaturalInScale)
            semitones += 1;

        return octaves * 12 + semitones;
    }

    /// <summary>
    /// Returns true if the direct interval between two scale degrees forms a
    /// tritone (six semitones) in this mode's standard scale. Measured by
    /// SEMITONE COUNT via <see cref="DegreeToSemitone"/>, never by a named
    /// degree pair (ISS-045, user directive 2026-06-12: "look for tritones by
    /// half step counts"). The old (F,B♮) pair table declared the B♭ modes
    /// tritone-free — true for F–B, but substituting B♭ CREATES the E–B♭
    /// diabolus, which passed unseen (melody-2 m32→m33; melody-4 mm. 12–13,
    /// B♭4→E4 inside a Termination word). One semitone rule catches F–B♮ in
    /// Deuterus and E–B♭ in every B♭ mode, at any octave displacement.
    /// </summary>
    public bool IsTritone(int degreeA, int degreeB)
        => Math.Abs(DegreeToSemitone(degreeA) - DegreeToSemitone(degreeB)) == 6;

    /// <summary>
    /// Whether <paramref name="degree"/> is one of the mode's triad degrees — the
    /// final, mediant, or tenor, at any octave. These are the only tones a chain of
    /// same-direction thirds may outline under LEAP-CONSEC-04 (the authentic
    /// intonation arpeggiation, 0→2→4 in the authentic modes); in the plagal modes
    /// the tenor sits low, so the authentic-shape chain is correctly not licensed
    /// there. Consumed in parity by the stochastic walker, the cell-splice seam
    /// guard, and <c>MelodicGrammarAnalyzer</c> (ISS-048).
    /// </summary>
    public bool IsTriadDegree(int degree)
    {
        int rem = ((degree % 7) + 7) % 7;
        return rem == 0
            || rem == ((MediantDegree % 7) + 7) % 7
            || rem == ((TenorDegree % 7) + 7) % 7;
    }

    /// <summary>
    /// Whether <paramref name="degree"/> is a STRUCTURAL TONE that a leap may land
    /// on — the final or the tenor (reciting tone / repercussa), at any octave
    /// (ISS-056). These are the tones of modal repose: a wide leap that arrives on
    /// one is structurally motivated, whereas a fifth onto an ordinary passing tone
    /// is the objectionable angular leap (the user's rule, 2026-06-14: "a fifth must
    /// end on a structural tone … final, tenor, plus the participating tone, if any").
    ///
    /// <para>The user's structural set also includes any <i>participating tones</i> the
    /// mode declares in the Mode Framework. Those live on <c>ModeProfile</c> and are
    /// NOT yet bridged into the contract (and ship empty by default — user opt-in), so
    /// today this resolves to final + tenor. When the ModeProfile→ModalContract bridge
    /// exists, OR-in the participating-tone classes here and every consumer inherits
    /// it. Distinct from <see cref="IsTriadDegree"/>, which also admits the mediant
    /// (for the triad-arpeggiation rules); the mediant is NOT a leap-repose target
    /// unless a mode names it a participating tone.</para>
    /// </summary>
    public bool IsStructuralLeapTarget(int degree)
    {
        int rem = ((degree % 7) + 7) % 7;
        return rem == 0
            || rem == ((TenorDegree % 7) + 7) % 7;
    }

    /// <summary>
    /// Whether three degrees outline a FOREIGN tertian triad (ISS-051; melody-8
    /// m6 A-C-F = degrees 4,6,2). True when their three distinct pitch classes
    /// (mod 7) stack in thirds — gaps {2,2,3} around the 7-degree circle, the
    /// shape of any triad — AND they are NOT all members of the mode's own triad
    /// (final/mediant/tenor). The modal triad arpeggiation (0-2-4, the authentic
    /// intonation) is therefore exempt, but a chord on any other root — F-A-C in
    /// the D modes — is an "angular outline of a chord": a harmonic, not modal,
    /// skeleton. Direction- and inversion-independent: it tests the pitch SET, so
    /// it catches the arpeggio however the contour traverses it (third up then
    /// fifth down, etc.). Consumed in parity by <c>MelodicGrammarAnalyzer</c>
    /// (LEAP-CONSEC-04) and the cento-path grammar gate.
    /// </summary>
    public bool OutlinesForeignTriad(int a, int b, int c)
    {
        int pa = ((a % 7) + 7) % 7;
        int pb = ((b % 7) + 7) % 7;
        int pc = ((c % 7) + 7) % 7;
        if (pa == pb || pb == pc || pa == pc) return false; // need three distinct classes

        Span<int> pcs = [pa, pb, pc];
        pcs.Sort();
        int g0 = pcs[1] - pcs[0];
        int g1 = pcs[2] - pcs[1];
        int g2 = 7 - pcs[2] + pcs[0];
        // A tertian triad's circular gaps are a permutation of {2,2,3}.
        bool tertian = (g0 == 2 && g1 == 2 && g2 == 3)
            || (g0 == 2 && g1 == 3 && g2 == 2)
            || (g0 == 3 && g1 == 2 && g2 == 2);
        if (!tertian) return false;

        // Exempt the mode's own triad (the licensed intonation arpeggiation).
        return !(IsTriadDegree(a) && IsTriadDegree(b) && IsTriadDegree(c));
    }

    /// <summary>
    /// Whether three consecutive degrees form an objectionable ANGULAR CHORD
    /// OUTLINE (ISS-051; melody-8 m6 A-C-F = 4,6,2). True when both intervals are
    /// disjunct (a third or larger), the three pitches <see cref="OutlinesForeignTriad"/>
    /// (a tertian triad off the modal triad), AND the arpeggio does NOT resolve onto
    /// a structural tone — its landing is neither the final nor the tenor. The
    /// structural-landing exemption is the key discriminator: A-C-F lands on the
    /// MEDIANT (F, degree 2) and grates as a bare chord; a triadic ascent that
    /// arrives on the tenor or final (C-E-A → the tenor) is a structural gesture, an
    /// extended intonation, and is licensed. The single shared rule for the analyzer,
    /// the cell-splice seam guard, and the cento/corpus authored-material gate.
    /// </summary>
    public bool IsAngularChordOutline(int a, int b, int c)
    {
        if (Math.Abs(b - a) < 2 || Math.Abs(c - b) < 2) return false; // both disjunct
        if (!OutlinesForeignTriad(a, b, c)) return false;

        int landing = ((c % 7) + 7) % 7;
        if (landing == 0) return false;                              // resolves on the final
        if (landing == ((TenorDegree % 7) + 7) % 7) return false;    // resolves on the tenor
        return true;
    }

    /// <summary>
    /// Whether three consecutive degrees form a SUB-FINAL OVERSHOOT (ISS-053;
    /// melody-2 mm. 35–36: A-G-D-C = 4,3,0,-1). True when the line descends BELOW
    /// the finalis (<paramref name="c"/> &lt; 0) by way of a descending LEAP — a
    /// fourth or wider — in either of the last two intervals: the leap itself
    /// crosses below the final (<c>b→c</c>), or a leap landed on/near the final and
    /// a further step OVERSHOOTS past it to the subfinal (<c>a→b</c> the fourth, then
    /// <c>b→c</c> below — the specimen's G→D fourth onto the final, then D→C). The
    /// musical fault is register, not the subfinal per se: a recitation hovers at or
    /// above the tenor, so plunging below the final by a leap is out of register.
    ///
    /// <para><b>Authentic modes only.</b> There the finalis sits at the bottom of the
    /// ambitus (floor = the subfinal), so a leap below it is a genuine overshoot; in
    /// the PLAGAL modes the finalis sits mid-ambitus (floor a fourth below) and
    /// below-final motion is native, so the rule self-disables. <b>Leap-gated</b>: a
    /// purely stepwise cadential descent through the subfinal (…1→0→-1, no leap) is
    /// NOT an overshoot — the leap is what distinguishes the artifact from the
    /// idiomatic cadence, which is why this stays clear of the cadence path. The
    /// single shared definition consumed in parity by the stochastic walker (a
    /// per-note filter, recitation words), the recitation gesture gate and the
    /// cento/corpus authored-material gate in <c>DefaultMelodicSegmentBehavior</c>,
    /// and <c>FunctionalConformanceAnalyzer</c> (FUNC-FLOOR-01).
    /// </summary>
    public bool IsSubfinalOvershoot(int a, int b, int c)
    {
        if (ModeClass != ModeClass.Authentic) return false; // plagal: finalis sits mid-ambitus
        if (c >= FinalisDegree) return false;                // not below the finalis
        const int DescendingLeap = -3;                       // a fourth or wider, descending
        return (b - a) <= DescendingLeap || (c - b) <= DescendingLeap;
    }

    // ════════════════════════════════════════════════════════════════
    // Static lookup
    // ════════════════════════════════════════════════════════════════

    private static readonly FrozenDictionary<int, ModalContract> s_contracts =
        BuildContracts().ToFrozenDictionary(c => c.Mode);

    /// <summary>
    /// Returns the <see cref="ModalContract"/> for the given mode (1–9).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Mode is outside 1–9.</exception>
    public static ModalContract Get(int mode)
    {
        if (s_contracts.TryGetValue(mode, out var contract))
            return contract;

        throw new ArgumentOutOfRangeException(nameof(mode), mode,
            "Chant mode must be 1–9.");
    }

    /// <summary>
    /// Returns true if the given mode number (1–9) is valid.
    /// </summary>
    public static bool IsValidMode(int mode) => mode >= 1 && mode <= 9;

    // ════════════════════════════════════════════════════════════════
    // Data
    // ════════════════════════════════════════════════════════════════
    //
    // All degree values are diatonic scale positions relative to the Finalis:
    //   finalis = 0, each ascending scale step = +1, octave = +7.
    //
    // Tenor degrees (scale steps above finalis) per §2.2:
    //   Mode 1: D→A = 4 steps    Mode 2: D→F = 2 steps
    //   Mode 3: E→C = 5 steps    Mode 4: E→A = 3 steps
    //   Mode 5: F→C = 4 steps    Mode 6: F→A = 2 steps
    //   Mode 7: G→D = 4 steps    Mode 8: G→C = 3 steps
    //
    // Mediant degrees (the third of the modal scale, obligatory intermediate visit):
    //   All modes: 2 (the 3rd note of the scale, counting from 0).
    //
    // ScaleIntervals: semitone gaps between consecutive scale degrees (one octave).
    //   Protus  (D, B♭): [2,1,2,2,1,2,2]  — D E F G A B♭ C D
    //                    (D236 third amendment: the B BELOW the final is B♮ — A B♮ C D;
    //                     DegreeToSemitone adds the semitone, ModalColorOptions.LowBNaturalInScale.)
    //   Deuterus (E, B♮): [1,2,2,2,1,2,2]  — E F G A B♮ C D E
    //   Tritus  (F, B♭): [2,2,1,2,2,2,1]  — F G A B♭ C D E F
    //                    (B♭ is the standard "fa super la" practice; the historical
    //                     Lydian B♮ is offered contextually via ModalColorPass.)
    //   Tetrardus(G, B♮): [2,2,1,2,2,1,2]  — G A B♮ C D E F G
    //                    (D236 flipped Tetrardus from baked B♭ to B♮ — Mixolydian
    //                     proper, matching the corpus lean; contextual B♭ is
    //                     offered per-note via ModalColorPass, retiring the old
    //                     baked-B♭-plus-compensating-raise arrangement.)
    //
    // Tritone detection is by SEMITONE COUNT over ScaleIntervals (IsTritone, ISS-045):
    //   Deuterus (E, B♮): F↔B♮ (degrees 1↔4, 6 semitones)
    //   Tetrardus (G, B♮): F↔B♮ (6 semitones, since D236)
    //   The B♭ modes (1/2, 5/6): E↔B♭ (6 semitones — the diabolus that
    //   substituting B♭ creates; the old per-mode degree-pair table missed it).
    //   Modes 1/2 below the final (D236 third amendment): B♮↔F, as in Deuterus.

    private static ModalContract[] BuildContracts() =>
    [
        new()
        {
            Mode = 1,
            Name = "Dorian (authentic)",
            ModeClass = ModeClass.Authentic,
            TenorDegree = 4,    // A (4th scale step above D)
            MediantDegree = 2,  // F (3rd note of D scale)
            Ambitusceiling = 7, // d' (octave above D)
            AmbitusFloor = -1,   // C (subfinal, one step below D)
            SubfinalPermitted = true,
            SubfinalDegree = -1,
            ScaleIntervals = [2, 1, 2, 2, 1, 2, 2],
            CadenceEligibleDegrees = ImmutableArray.Create(0, 2, 3, 4) // D (final), F (mediant/co-dominant), G (co-dominant), A (tenor)
        },
        new()
        {
            Mode = 2,
            Name = "Hypodorian (plagal)",
            ModeClass = ModeClass.Plagal,
            TenorDegree = 2,    // F (2nd scale step above D)
            MediantDegree = 2,  // F (coincides with Tenor in this mode)
            Ambitusceiling = 4, // A (4th above D)
            AmbitusFloor = -3,   // A (3rd below D)
            SubfinalPermitted = true,
            SubfinalDegree = -1,
            ScaleIntervals = [2, 1, 2, 2, 1, 2, 2]
        },
        new()
        {
            Mode = 3,
            Name = "Phrygian (authentic)",
            ModeClass = ModeClass.Authentic,
            TenorDegree = 5,    // C (5th step above E; B♮ at degree 4 avoided)
            MediantDegree = 2,  // G (3rd note of E scale)
            AmbitusFloor = -1,   // D (subfinal, one step below E)
            Ambitusceiling = 7, // e' (octave above E)
            SubfinalPermitted = true,
            SubfinalDegree = -1,
            ScaleIntervals = [1, 2, 2, 2, 1, 2, 2]
        },
        new()
        {
            Mode = 4,
            Name = "Hypophrygian (plagal)",
            ModeClass = ModeClass.Plagal,
            TenorDegree = 3,    // A (3rd step above E)
            MediantDegree = 2,  // G (3rd note of E scale)
            AmbitusFloor = -3,   // B (3rd below E)
            Ambitusceiling = 4, // b (4th above E)
            SubfinalPermitted = true,
            SubfinalDegree = -1,
            ScaleIntervals = [1, 2, 2, 2, 1, 2, 2]
        },
        new()
        {
            Mode = 5,
            Name = "Lydian (authentic)",
            ModeClass = ModeClass.Authentic,
            TenorDegree = 4,    // C (4th step above F)
            MediantDegree = 2,  // A (3rd note of F scale)
            AmbitusFloor = 0,    // F is the absolute floor (no subfinal)
            Ambitusceiling = 7, // f' (octave above F)
            SubfinalPermitted = false,
            SubfinalDegree = 0,
            // B♭ default ("una nota super la semper est canendum fa"): F G A B♭ C D E F.
            // The historical Lydian B♮ is offered as a contextual inflection via
            // ModalColorPass when the surrounding context warrants it.
            ScaleIntervals = [2, 2, 1, 2, 2, 2, 1]
        },
        new()
        {
            Mode = 6,
            Name = "Hypolydian (plagal)",
            ModeClass = ModeClass.Plagal,
            TenorDegree = 2,    // A (2nd step above F)
            MediantDegree = 2,  // A (coincides with Tenor)
            AmbitusFloor = -3,   // C (3rd below F)
            Ambitusceiling = 4, // c (4th above F)
            SubfinalPermitted = false,
            SubfinalDegree = 0,
            // B♭ default (shares Lydian's "fa super la" practice): F G A B♭ C D E F.
            ScaleIntervals = [2, 2, 1, 2, 2, 2, 1]
        },
        new()
        {
            Mode = 7,
            Name = "Mixolydian (authentic)",
            ModeClass = ModeClass.Authentic,
            TenorDegree = 4,    // D (4th step above G)
            MediantDegree = 2,  // B♮ (3rd note of G scale; B♮ baked since D236)
            AmbitusFloor = -1,   // F (subfinal, one step below G)
            Ambitusceiling = 7, // g' (octave above G)
            SubfinalPermitted = true,
            SubfinalDegree = -1,
            // D236: Mixolydian proper — B♮ baked, matching the corpus lean for
            // Tetrardus; contextual B♭ comes per-note from ModalColorPass.
            ScaleIntervals = [2, 2, 1, 2, 2, 1, 2]
        },
        new()
        {
            Mode = 8,
            Name = "Hypomixolydian (plagal)",
            ModeClass = ModeClass.Plagal,
            TenorDegree = 3,    // C (3rd step above G)
            MediantDegree = 2,  // B♮ (3rd note of G scale; B♮ baked since D236)
            AmbitusFloor = -3,   // D (3rd below G)
            Ambitusceiling = 4, // d (4th above G)
            SubfinalPermitted = true,
            SubfinalDegree = -1,
            // D236: Mixolydian proper — see mode 7.
            ScaleIntervals = [2, 2, 1, 2, 2, 1, 2]
        },
        new()
        {
            // Mode 9 = Aeolian (Glarean's Mode IX, final A). Post-Gregorian modal
            // extension: no chant corpus exists for it, so it is served by the
            // stochastic path only. Structural commitments follow the authentic
            // pattern (tenor a fifth above the final, mediant the modal third,
            // subfinal permitted); cadential behavior is inherited from the same
            // degree patterns the octoechos uses. The A-scale interval row equals
            // the Protus (B♭) row — Aeolian is that collection with final A — and
            // B (degree 1) is natively B-natural, so MutableStepMod7 is null.
            Mode = 9,
            Name = "Aeolian (authentic)",
            ModeClass = ModeClass.Authentic,
            TenorDegree = 4,    // E (4th scale step above A)
            MediantDegree = 2,  // C (3rd note of A scale)
            Ambitusceiling = 7, // a' (octave above A)
            AmbitusFloor = -1,   // G (subfinal, one step below A)
            SubfinalPermitted = true,
            SubfinalDegree = -1,
            ScaleIntervals = [2, 1, 2, 2, 1, 2, 2], // A B C D E F G A
            CadenceEligibleDegrees = ImmutableArray.Create(0, 2, 3, 4) // A (final), C (mediant), D (co-dominant), E (tenor)
        }
    ];
}
