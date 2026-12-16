using System;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Tests;

public class ModalContractTests
{
    // ═══════════════════════════════════════════════════════════════
    // ModalContract.Get — basic lookup
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(1, 4, ModeClass.Authentic)]
    [InlineData(2, 2, ModeClass.Plagal)]
    [InlineData(3, 5, ModeClass.Authentic)]
    [InlineData(4, 3, ModeClass.Plagal)]
    [InlineData(5, 4, ModeClass.Authentic)]
    [InlineData(6, 2, ModeClass.Plagal)]
    [InlineData(7, 4, ModeClass.Authentic)]
    [InlineData(8, 3, ModeClass.Plagal)]
    [InlineData(9, 4, ModeClass.Authentic)] // Aeolian: tenor E, 4th step above A
    public void Get_ReturnsCorrectTenorAndModeClass(
        int mode, int expectedTenor, ModeClass expectedClass)
    {
        var contract = ModalContract.Get(mode);

        Assert.Equal(mode, contract.Mode);
        Assert.Equal(expectedTenor, contract.TenorDegree);
        Assert.Equal(expectedClass, contract.ModeClass);
        Assert.Equal(0, contract.FinalisDegree);
    }

    [Theory]
    [InlineData(1, 7, -1)]
    [InlineData(2, 4, -3)]
    [InlineData(3, 7, -1)]
    [InlineData(4, 4, -3)]
    [InlineData(5, 7, 0)]
    [InlineData(6, 4, -3)]
    [InlineData(7, 7, -1)]
    [InlineData(8, 4, -3)]
    [InlineData(9, 7, -1)] // Aeolian: authentic octave with subfinal G
    public void Get_ReturnsCorrectAmbitusBounds(int mode, int expectedCeiling, int expectedFloor)
    {
        var contract = ModalContract.Get(mode);

        Assert.Equal(expectedCeiling, contract.Ambitusceiling);
        Assert.Equal(expectedFloor, contract.AmbitusFloor);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, false)] // Lydian: F is absolute floor
    [InlineData(6, false)] // Hypolydian: shares Lydian constraint
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(9, true)] // Aeolian: subtonium G permitted
    public void Get_ReturnsCorrectSubfinalPermission(int mode, bool expected)
    {
        Assert.Equal(expected, ModalContract.Get(mode).SubfinalPermitted);
    }

    [Theory]
    [InlineData(1, 2)]  // F (3rd note of D scale)
    [InlineData(2, 2)]  // F
    [InlineData(3, 2)]  // G (3rd note of E scale)
    [InlineData(4, 2)]  // G
    [InlineData(5, 2)]  // A (3rd note of F scale)
    [InlineData(6, 2)]  // A
    [InlineData(7, 2)]  // B♭ (3rd note of G scale)
    [InlineData(8, 2)]  // B♭
    [InlineData(9, 2)]  // C (3rd note of A scale)
    public void Get_ReturnsCorrectMediantDegree(int mode, int expectedMediant)
    {
        Assert.Equal(expectedMediant, ModalContract.Get(mode).MediantDegree);
    }

    // ═══════════════════════════════════════════════════════════════
    // Boundary: invalid mode numbers
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(-1)]
    [InlineData(100)]
    public void Get_InvalidMode_Throws(int mode)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ModalContract.Get(mode));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(8, true)]
    [InlineData(9, true)]  // Aeolian (post-Gregorian extension)
    [InlineData(10, false)]
    public void IsValidMode_ReturnsExpected(int mode, bool expected)
    {
        Assert.Equal(expected, ModalContract.IsValidMode(mode));
    }

    // ═══════════════════════════════════════════════════════════════
    // Structural invariants across all modes
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public void AllModes_TenorWithinAmbitus(int mode)
    {
        var c = ModalContract.Get(mode);
        Assert.InRange(c.TenorDegree, c.AmbitusFloor, c.Ambitusceiling);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public void AllModes_MediantWithinAmbitus(int mode)
    {
        var c = ModalContract.Get(mode);
        Assert.InRange(c.MediantDegree, c.AmbitusFloor, c.Ambitusceiling);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public void AllModes_FinalisWithinAmbitus(int mode)
    {
        var c = ModalContract.Get(mode);
        Assert.InRange(c.FinalisDegree, c.AmbitusFloor, c.Ambitusceiling);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public void AllModes_CeilingAboveFloor(int mode)
    {
        var c = ModalContract.Get(mode);
        Assert.True(c.Ambitusceiling > c.AmbitusFloor,
            $"Mode {mode}: ceiling {c.Ambitusceiling} must exceed floor {c.AmbitusFloor}");
    }

    // ═══════════════════════════════════════════════════════════════
    // ScaleIntervals correctness
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public void AllModes_ScaleIntervalsSum12(int mode)
    {
        var c = ModalContract.Get(mode);
        Assert.Equal(7, c.ScaleIntervals.Length);
        int sum = 0;
        foreach (int i in c.ScaleIntervals)
            sum += i;
        Assert.Equal(12, sum);
    }

    // ═══════════════════════════════════════════════════════════════
    // DegreeToSemitone conversion
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void DegreeToSemitone_Mode1_CorrectValues()
    {
        // D Dorian: D=0, E=2, F=3, G=5, A=7, B♭=8, C=10, D'=12
        var c = ModalContract.Get(1);
        Assert.Equal(0, c.DegreeToSemitone(0));   // D
        Assert.Equal(2, c.DegreeToSemitone(1));   // E
        Assert.Equal(3, c.DegreeToSemitone(2));   // F
        Assert.Equal(5, c.DegreeToSemitone(3));   // G
        Assert.Equal(7, c.DegreeToSemitone(4));   // A
        Assert.Equal(8, c.DegreeToSemitone(5));   // B♭
        Assert.Equal(10, c.DegreeToSemitone(6));  // C
        Assert.Equal(12, c.DegreeToSemitone(7));  // D'
    }

    [Fact]
    public void DegreeToSemitone_NegativeDegree()
    {
        var c = ModalContract.Get(1);
        Assert.Equal(-2, c.DegreeToSemitone(-1));  // C below D (whole tone)
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void DegreeToSemitone_Modes1And2_TheBBelowTheFinalIsNatural(int mode)
    {
        // D236 third amendment: A B♮ C D below the final, B♭ above it.
        var c = ModalContract.Get(mode);
        Assert.Equal(-5, c.DegreeToSemitone(-3));  // A
        Assert.Equal(-3, c.DegreeToSemitone(-2));  // B♮, a semitone below C
        Assert.Equal(-2, c.DegreeToSemitone(-1));  // C
        Assert.Equal(8, c.DegreeToSemitone(5));    // B♭ above the final
        Assert.Equal(-15, c.DegreeToSemitone(-9)); // B♮ an octave lower
    }

    [Fact]
    public void DegreeToSemitone_TheOtherModes_Unchanged()
    {
        // Mode 5's B below the final F is still B-flat (degree -4: B♭ a fifth below F).
        Assert.Equal(-7, ModalContract.Get(5).DegreeToSemitone(-4));
        Assert.Equal(-5, ModalContract.Get(5).DegreeToSemitone(-3)); // C
    }

    [Fact]
    public void DegreeToSemitone_Mode9_Aeolian_CorrectValues()
    {
        // A Aeolian: A=0, B=2, C=3, D=5, E=7, F=8, G=10, A'=12; subfinal G = -2
        var c = ModalContract.Get(9);
        Assert.Equal(0, c.DegreeToSemitone(0));   // A
        Assert.Equal(2, c.DegreeToSemitone(1));   // B
        Assert.Equal(3, c.DegreeToSemitone(2));   // C
        Assert.Equal(5, c.DegreeToSemitone(3));   // D
        Assert.Equal(7, c.DegreeToSemitone(4));   // E
        Assert.Equal(8, c.DegreeToSemitone(5));   // F
        Assert.Equal(10, c.DegreeToSemitone(6));  // G
        Assert.Equal(12, c.DegreeToSemitone(7));  // A'
        Assert.Equal(-2, c.DegreeToSemitone(-1)); // G below A (whole tone)
    }

    // ═══════════════════════════════════════════════════════════════
    // IsTritone
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void IsTritone_Mode5_FToBFlat_IsAFourth_NotATritone()
    {
        // Mode 5 (F Lydian) defaults to B♭ ("una nota super la semper est canendum fa"),
        // so F↔B-step (degrees 0↔3) is a perfect fourth, not a tritone. Contextual B♮
        // is offered by AccidentalInflectionPass when warranted, not by the contract.
        var c = ModalContract.Get(5);
        Assert.False(c.IsTritone(0, 3));
        Assert.False(c.IsTritone(3, 0));
    }

    [Fact]
    public void IsTritone_Mode6_FToBFlat_IsAFourth_NotATritone()
    {
        // Mode 6 (F Hypolydian) shares the Lydian B♭ default.
        var c = ModalContract.Get(6);
        Assert.False(c.IsTritone(0, 3));
    }

    [Fact]
    public void IsTritone_Mode1_FourthAndFifth_AreNotTritones()
    {
        // Mode 1 (D Dorian, B♭ scale): D↔G (0,3) and F↔B♭ (2,5) are clean.
        var c = ModalContract.Get(1);
        Assert.False(c.IsTritone(0, 3));
        Assert.False(c.IsTritone(2, 5));
    }

    // ── ISS-045: the E–B♭ diabolus, measured by semitones not degree names ──

    [Fact]
    public void IsTritone_BFlatModes_EToBFlat_IsATritone()
    {
        // Substituting B♭ for B♮ removes the F–B tritone but CREATES E–B♭
        // (6 semitones) — the leap the degree-pair table called "a fifth" and
        // passed (melody-4 mm. 12–13: B♭4→E4 inside a Termination word).
        Assert.True(ModalContract.Get(1).IsTritone(1, 5));   // Protus: E↔B♭
        Assert.True(ModalContract.Get(1).IsTritone(5, 1));   // descending form
        // Hypodorian low range (D236 third amendment): the B below the final is B♮, so
        // B♮3↔E4 is a fourth and the diabolus there is B♮3↔F4.
        Assert.False(ModalContract.Get(2).IsTritone(-2, 1));
        Assert.True(ModalContract.Get(2).IsTritone(-2, 2));
        Assert.True(ModalContract.Get(2).IsTritone(2, -2));
        Assert.True(ModalContract.Get(5).IsTritone(3, 6));   // Tritus: B♭↔E
        // Tetrardus bakes B♮ since D236: E↔B is a fifth again, and the
        // diabolus is F↔B♮ (degrees 6↔2 an octave apart → 2↔−1 adjacent).
        Assert.False(ModalContract.Get(7).IsTritone(2, 5));
        Assert.True(ModalContract.Get(7).IsTritone(-1, 2));  // Tetrardus: F↔B♮
    }

    [Fact]
    public void IsTritone_Deuterus_FToBNatural_StillATritone()
    {
        // Modes 3/4 keep B♮: F↔B♮ (degrees 1↔4) remains the diabolus, including
        // octave-displaced (B♮↔F', degrees 4↔8).
        Assert.True(ModalContract.Get(3).IsTritone(1, 4));
        Assert.True(ModalContract.Get(4).IsTritone(1, 4));
        Assert.True(ModalContract.Get(3).IsTritone(4, 8));
    }

    // ── ISS-051: foreign-triad outline (the "angular chord") ──

    [Fact]
    public void OutlinesForeignTriad_FAC_InModeOne_IsForeign()
    {
        // {F,A,C} = degrees {2,4,6} — a tertian triad on the mediant, off the
        // modal triad {D,F,A}={0,2,4}. Flagged in any contour / inversion.
        var c = ModalContract.Get(1);
        Assert.True(c.OutlinesForeignTriad(4, 6, 2));   // A C F (melody-8 m6)
        Assert.True(c.OutlinesForeignTriad(2, 4, 6));   // F A C ascending
        Assert.True(c.OutlinesForeignTriad(6, 2, 4));   // C F A
    }

    [Fact]
    public void OutlinesForeignTriad_ModalTriad_IsExempt()
    {
        // {D,F,A}={0,2,4} is the mode-1 modal triad — the licensed intonation.
        var c = ModalContract.Get(1);
        Assert.False(c.OutlinesForeignTriad(0, 2, 4));
        Assert.False(c.OutlinesForeignTriad(4, 0, 2));  // any contour
        Assert.False(c.OutlinesForeignTriad(0, 4, 2));  // D A F (the m6 shape, but modal)
    }

    [Fact]
    public void OutlinesForeignTriad_NonTertianOrRepeated_IsFalse()
    {
        var c = ModalContract.Get(1);
        Assert.False(c.OutlinesForeignTriad(4, 6, 7));   // A C D — {2,4,6}? no: {4,6,0} gaps 2,1,4 not tertian
        Assert.False(c.OutlinesForeignTriad(4, 6, 4));   // only two distinct classes
        Assert.False(c.OutlinesForeignTriad(0, 1, 2));   // a cluster, not stacked thirds
    }

    [Fact]
    public void OutlinesForeignTriad_PlagalShift()
    {
        // Mode 2 tenor = F (degree 2), so the modal triad is {D,F}={0,2} (mediant
        // coincides). {D,F,A}={0,2,4} now includes A=4 which is NOT a triad degree,
        // so the D-F-A stack reads foreign in the plagal mode — consistent with
        // LEAP-CONSEC-04's plagal handling.
        Assert.True(ModalContract.Get(2).OutlinesForeignTriad(0, 2, 4));
    }

    [Fact]
    public void IsAngularChordOutline_FlagsTheMediantLanding_ExemptsStructuralLanding()
    {
        var c = ModalContract.Get(1);
        // A-C-F lands on the mediant (F=2) — a bare chord outline → flagged.
        Assert.True(c.IsAngularChordOutline(4, 6, 2));
        // C-E-A resolves onto the tenor (A=4) → structural ascent, exempt.
        Assert.False(c.IsAngularChordOutline(-1, 1, 4));
        // B♭-G-D outlines G minor {G,B♭,D} but resolves onto the final (D=0) — exempt.
        Assert.False(c.IsAngularChordOutline(5, 3, 0));
        // A third then a step is not an arpeggio.
        Assert.False(c.IsAngularChordOutline(4, 6, 7));
    }

    [Fact]
    public void IsSubfinalOvershoot_FlagsLeapDrivenDipBelowTheFinal_ExemptsCleanCadence()
    {
        var c = ModalContract.Get(1); // authentic
        // The specimen window G-D-C (3,0,-1): the G→D fourth lands on the final,
        // then a step overshoots to the subfinal → flagged.
        Assert.True(c.IsSubfinalOvershoot(3, 0, -1));
        // Direct cross: a fourth+ down that lands below the final (…,2,-1 over a
        // fifth) → flagged on the b→c clause.
        Assert.True(c.IsSubfinalOvershoot(2, 3, -1));
        // A stepwise cadential descent through the subfinal (E-D-C = 1,0,-1, no
        // leap) is idiomatic, NOT an overshoot.
        Assert.False(c.IsSubfinalOvershoot(1, 0, -1));
        // Nothing below the final → not an overshoot.
        Assert.False(c.IsSubfinalOvershoot(4, 3, 0));
    }

    [Fact]
    public void IsSubfinalOvershoot_SelfDisables_InThePlagalModes()
    {
        // The plagal modes seat the final mid-ambitus; below-final motion is native,
        // so the recitation floor must not fire there.
        foreach (int mode in new[] { 2, 4, 6, 8 })
            Assert.False(ModalContract.Get(mode).IsSubfinalOvershoot(3, 0, -1),
                $"Mode {mode}: the sub-final floor must self-disable in the plagal modes.");
    }
}
