using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-061 cross-word seam arpeggio: <see cref="MelodicGrammarAnalyzer.SeamOutlinesForeignTriad"/>.
/// The previous word's tail plus this word's first two notes can spell a FOREIGN tertian
/// triad across the join even when each word is individually clean — asset "1" mm. 32–33,
/// a Tenor tail C into a Termination head F-A = the F-major arpeggio C-F-A rising to the
/// mode-1 tenor A. The within-word gate can't see it; this predicate catches it.
/// </summary>
public class SeamForeignTriadTests
{
    // Mode 1 (D-final, tenor A). Degrees are modal: D=0, E=1, F=2, G=3, A=4, B=5, C(below)=-1.
    private static readonly ModalContract Mode1 = ModalContract.Get(1);

    [Fact]
    public void The_asset1_seam_CFA_is_flagged()
    {
        // Tenor tail C (-1) → Termination head F(2) A(4): the F-major arpeggio C-F-A,
        // both intervals leaps (a fourth then a third), landing on the tenor.
        Assert.True(MelodicGrammarAnalyzer.SeamOutlinesForeignTriad(
            previousTailDegree: -1, degrees: new[] { 2, 4, 3, 2, 1, 0 }, Mode1));
    }

    [Fact]
    public void The_modal_intonation_DFA_is_spared()
    {
        // D(0) → F(2) A(4) is the mode's OWN triad — its legitimate intonation, never
        // "foreign", so it must NOT be flagged even though it is a leapt arpeggio.
        Assert.False(MelodicGrammarAnalyzer.SeamOutlinesForeignTriad(
            previousTailDegree: 0, degrees: new[] { 2, 4 }, Mode1));
    }

    [Fact]
    public void A_stepwise_seam_is_not_flagged()
    {
        // E(1) → F(2) G(3): ordinary conjunct motion, no leap, no arpeggio.
        Assert.False(MelodicGrammarAnalyzer.SeamOutlinesForeignTriad(
            previousTailDegree: 1, degrees: new[] { 2, 3, 4 }, Mode1));
    }

    [Fact]
    public void A_leap_then_step_seam_is_not_flagged()
    {
        // C(-1) → F(2) is a leap, but F(2) → G(3) is a step: the three notes cannot
        // stack in thirds, so it is not a triad outline.
        Assert.False(MelodicGrammarAnalyzer.SeamOutlinesForeignTriad(
            previousTailDegree: -1, degrees: new[] { 2, 3 }, Mode1));
    }

    [Fact]
    public void First_word_of_a_phrase_no_tail_is_not_flagged()
    {
        // PreviousTailDegree is null at a phrase head — nothing to straddle.
        Assert.False(MelodicGrammarAnalyzer.SeamOutlinesForeignTriad(
            previousTailDegree: null, degrees: new[] { 2, 4 }, Mode1));
    }

    [Fact]
    public void A_single_note_word_is_not_flagged()
    {
        Assert.False(MelodicGrammarAnalyzer.SeamOutlinesForeignTriad(
            previousTailDegree: -1, degrees: new[] { 2 }, Mode1));
    }
}
