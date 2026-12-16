using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Navigation;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-071 Stage 2 — entry/target window enforcement
/// (<see cref="DefaultMelodicSegmentBehavior.EnforceContourWindows"/>). The phrase's
/// first word's opening note is nudged into the type's resolved entry window, the last
/// word's closing note into the target window — but only when the nudge keeps the
/// adjoining interval legal. Interior words and the off-by-default gate keep realization
/// byte-identical.
/// </summary>
public class PhraseContourEnforcementTests
{
    private static readonly ModalContract Mode1 = ModalContract.Get(1);

    private static PhraseRealizationContract Contract(PhraseTypeKind type, PhraseWordPosition pos)
        => PhraseRealizationContract.For(type, Mode1, pos)!;

    private static ImmutableArray<int> Run(
        PhraseRealizationContract c, params int[] degrees)
        => DefaultMelodicSegmentBehavior.EnforceContourWindows(c, [.. degrees], Mode1);

    [Fact]
    public void First_word_opening_above_entry_window_is_pulled_in()
    {
        // Exclamatory enters at the upper ambitus (6..8); a walk that opened on the tenor
        // (4) is below it. The opening is nudged up into the window, the next note (7) is
        // within a third of the nudge so the join stays legal.
        var c = Contract(PhraseTypeKind.Exclamatory, PhraseWordPosition.First);
        var result = Run(c, 4, 7, 5, 4);

        Assert.True(c.Entry.IsSatisfiedBy(result[0]));   // now inside 6..8
        Assert.Equal(new[] { 7, 5, 4 }, result.Skip(1)); // tail untouched
    }

    [Fact]
    public void Last_word_closing_outside_target_is_pulled_to_the_finalis_only_with_the_pull_on()
    {
        // A direct cadence targets the finalis (0); with the Walker's "Pull phrase end into
        // window" on, a walk that ended a step above (1) is nudged down onto it. D532: the pull
        // is off at start, and the walk keeps its last note.
        var c = Contract(PhraseTypeKind.DirectCadence, PhraseWordPosition.Last);
        using (Zylafaun.Services.Generators.GregorianChant.Stochastic.WalkerParameters.BeginScope(
            Zylafaun.Services.Generators.GregorianChant.Stochastic.WalkerParameters.Default with
            {
                WordEndings = new Zylafaun.Services.Generators.GregorianChant.Stochastic.WalkerWordEndingParameters { PullPhraseEndIntoWindow = true }
            }))
        {
            var pulled = Run(c, 4, 2, 1);
            Assert.Equal(0, pulled[^1]);
            Assert.Equal(new[] { 4, 2 }, pulled.Take(2)); // head untouched
        }

        var kept = Run(c, 4, 2, 1);
        Assert.Equal(new[] { 4, 2, 1 }, kept);
    }

    [Fact]
    public void An_unsafe_nudge_is_declined_leaving_the_note_as_realized()
    {
        // FinalisIntonation enters on the finalis (0). The opening realized on 5, with the
        // next note also 5 — clamping 5→0 would open a fifth against the neighbour, wider
        // than a third, so the nudge is declined and the note kept.
        var c = Contract(PhraseTypeKind.FinalisIntonation, PhraseWordPosition.First);
        var result = Run(c, 5, 5, 4);

        Assert.Equal(5, result[0]); // declined — would have created a leap
    }

    [Fact]
    public void Interior_word_is_never_touched()
    {
        var c = Contract(PhraseTypeKind.Exclamatory, PhraseWordPosition.Interior);
        var result = Run(c, 4, 7, 5, 4); // opening 4 is outside the 6..8 entry window

        Assert.Equal(new[] { 4, 7, 5, 4 }, result); // untouched — not a boundary word
    }

    [Fact]
    public void A_conformant_opening_is_left_alone()
    {
        // DeepIntonation enters at −1..1; opening on the finalis (0) is already inside, so
        // nothing changes (this is exactly why entry enforcement does NOT fix the deep
        // intonation — its entry was always conformant; the Ascent manner is Stage 3).
        var c = Contract(PhraseTypeKind.DeepIntonation, PhraseWordPosition.First);
        var result = Run(c, 0, 4);

        Assert.Equal(new[] { 0, 4 }, result);
    }
}
