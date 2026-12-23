using System;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Table = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.CompleteTriadsAheadTable;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C199 (2026-12-23): the look ahead for complete triads. Each test makes a table for a
/// small case whose answer can be worked out by hand. The standing voices are the outer two, a
/// semibreve a bar; the voice or voices of the table stand between them.
/// </summary>
public class CompleteTriadsAheadTableTests
{
    private static readonly int[] WhiteKeys = { 55, 57, 59, 60, 62, 64, 65, 67, 69, 71, 72 };   // G3 to C5

    /// <summary>One pair of standing notes a bar, lowest and highest.</summary>
    private static Table.Input Input((int Low, int High)[] bars, params int[][] voices)
    {
        int count = bars.Length * 4;
        return new Table.Input
        {
            PlaceInBar = Enumerable.Range(0, count).Select(k => k % 4).ToArray(),
            StandingAt = Enumerable.Range(0, count).Select(k =>
            {
                var (low, high) = bars[k / 4];
                var before = k >= 4 ? bars[k / 4 - 1] : (Low: -1, High: -1);
                return new[]
                {
                    new Table.Standing(low, k % 4 == 0, k % 4 == 0 ? before.Low : -1, false, false),
                    new Table.Standing(high, k % 4 == 0, k % 4 == 0 ? before.High : -1, false, false),
                };
            }).ToArray(),
            Pitches = voices,
            Planned = voices.Select(_ => Enumerable.Repeat(Table.Free, count).ToArray()).ToArray(),
        };
    }

    [Fact]
    public void WhereTheTriadCanBeCompletedThroughout_NothingIsPaidButTheMove()
    {
        // C3 with G4, then F3 with A4: E4 completes the first, C4 the second, a third apart.
        var table = Table.Build(Input(new[] { (48, 67), (53, 69) }, new[] { 60, 64 }));
        Assert.Equal(new Table.Costs().Third, table.From(0, 0, table.Silence(0), 0), 3);
    }

    [Fact]
    public void ANoteIsWeighedByWhereItLeads_NotOnlyByItsOwnMoment()
    {
        // C3 with C4: E4 and G4 both leave the triad short by one tone, alike at that moment.
        // F3 with C4 then needs A4, a step from G4 and a fourth from E4.
        var table = Table.Build(Input(new[] { (48, 60), (53, 60) }, new[] { 64, 67, 69 }));
        int e = table.IndexOf(0, 64), g = table.IndexOf(0, 67), none = table.Silence(0);
        double viaE = table.Weigh(0, 0, e, 4, none, 0, default), viaG = table.Weigh(0, 0, g, 4, none, 0, default);
        Assert.Equal(new Table.Costs().Leap - new Table.Costs().Step, viaE - viaG, 3);
    }

    [Fact]
    public void AnIncompleteTriadCostsOneForEveryCrotchet()
    {
        // The one pitch of the voice doubles the lowest voice's C: C C G has no third.
        var table = Table.Build(Input(new[] { (48, 67) }, new[] { 60 }));
        Assert.Equal(4, table.From(0, 0, table.Silence(0), 0), 3);
        Assert.Equal(4, table.Weigh(0, 0, 0, 4, table.Silence(0), 0, default), 3);
    }

    [Fact]
    public void TwoVoicesCompleteTheTriadBetweenThem_AndThePartnersNotesCount()
    {
        // C3 with C5: two voices complete C E G between them.
        var table = Table.Build(Input(new[] { (48, 72) }, WhiteKeys, WhiteKeys));
        int none = table.Silence(0), e = table.IndexOf(0, 64), g = table.IndexOf(1, 67), c = table.IndexOf(1, 60);
        Assert.Equal(0, table.From(0, 0, none, none), 3);
        // The partner's G is written for the bar: E completes the triad. Its C is written: E does not.
        Assert.Equal(0, table.Weigh(0, 0, e, 4, none, none, new[] { g, g, g, g }), 3);
        Assert.Equal(4, table.Weigh(0, 0, e, 4, none, none, new[] { c, c, c, c }), 3);
    }

    [Fact]
    public void ATriadWithItsThirdLowest_OrItsRootNotDoubled_CostsALittle()
    {
        var costs = new Table.Costs();
        // E3 with C5: G4 completes C E G, its third lowest; three voices, so nothing is doubled.
        var sixth = Table.Build(Input(new[] { (52, 72) }, new[] { 67 }));
        Assert.Equal(4 * costs.ThirdLowest, sixth.From(0, 0, sixth.Silence(0), 0), 3);
        // C3 with G4, the voices on E4 and G3: the fifth is doubled.
        var fifth = Table.Build(Input(new[] { (48, 67) }, new[] { 64 }, new[] { 55 }));
        Assert.Equal(4 * costs.FifthDoubled, fifth.From(0, 0, 1, 1), 3);
    }

    [Fact]
    public void APlannedToneIsStoodOn_AndAPlannedRestIsSilent()
    {
        var input = Input(new[] { (48, 67), (48, 67) }, new[] { 60, 64 });
        input.Planned[0][4] = 0;                                                      // C4 at the second bar
        for (int k = 0; k < 4; k++) input.Planned[0][k] = Table.Rests;
        var table = Table.Build(input);
        // The first bar has two voices only and costs nothing; C4 costs one crotchet (its triad has
        // no third), and the step to E4 may come at the bar's middle, not on the second crotchet.
        Assert.Equal(2 + new Table.Costs().Third, table.From(0, 0, table.Silence(0), 0), 3);
    }

    [Fact]
    public void AMoveOntoADissonance_IsDear_AndANoteHeldIntoOneIsNot()
    {
        // The voice has E4 alone. Struck against F3 with C5 it is a dissonance it may not strike;
        // held from the bar before, where it completes C E G, it is a suspension.
        var costs = new Table.Costs();
        var struck = Table.Build(Input(new[] { (53, 72) }, new[] { 64 }));
        Assert.Equal(costs.DissonantStrike + 4 * costs.Dissonant, struck.From(0, 0, struck.Silence(0), 0), 3);
        var held = Table.Build(Input(new[] { (48, 67), (53, 72) }, new[] { 64 }));
        Assert.Equal(4 * costs.Dissonant, held.From(0, 0, held.Silence(0), 0), 3);
    }

    // ── Ruling C200 (2026-12-23) ──

    [Fact]
    public void AMinorTriad_CostsWhatTheStyleSaysBesides()
    {
        // A2 with E4: C4 completes A C E, C sharp A major.
        var input = Input(new[] { (45, 64) }, new[] { 60, 61 });
        input.Costs = new Table.Costs { MinorTriad = 0.5 };
        var table = Table.Build(input);
        Assert.Equal(4 * 0.5, table.Weigh(0, 0, table.IndexOf(0, 60), 4, table.Silence(0), 0, default), 3);
        Assert.Equal(0, table.Weigh(0, 0, table.IndexOf(0, 61), 4, table.Silence(0), 0, default), 3);
    }

    [Fact]
    public void AVoiceAcrossAnother_CostsForEveryCrotchet()
    {
        // C3 with G4, the voice's own place between them: C5 stands above the highest voice.
        var input = Input(new[] { (48, 67) }, new[] { 64, 76 });
        foreach (var at in input.StandingAt) { at[0] = at[0] with { Rank = 2 }; at[1] = at[1] with { Rank = 0 }; }
        input.Ranks = new[] { 1 };
        double Between(Table t) => t.Weigh(0, 0, t.IndexOf(0, 64), 4, t.Silence(0), 0, default);
        double Above(Table t) => t.Weigh(0, 0, t.IndexOf(0, 76), 4, t.Silence(0), 0, default);
        var free = Table.Build(input);
        Assert.Equal(Between(free), Above(free), 3);
        input.Costs = new Table.Costs { Crossed = 0.5 };
        var priced = Table.Build(input);
        Assert.Equal(Between(free), Between(priced), 3);
        Assert.Equal(Above(free) + 4 * 0.5, Above(priced), 3);
    }

    [Fact]
    public void TheRootsMove_IsPaidOnce_WhereItMoves()
    {
        // C E G, then F A C: the root falls a fifth (rises five semitones).
        var input = Input(new[] { (48, 67), (53, 72) }, new[] { 64, 69 });
        double before = Table.Build(input) is var plain ? plain.From(0, 0, plain.Silence(0), 0) : 0;
        var moves = new double[12];
        moves[5] = 0.7;
        input.Costs = new Table.Costs { RootMoves = moves };
        var table = Table.Build(input);
        Assert.Equal(before + 0.7, table.From(0, 0, table.Silence(0), 0), 3);
    }

    [Fact]
    public void OnlyOneOrTwoVoicesHaveATable()
    {
        Assert.Throws<ArgumentException>(() => Table.Build(Input(new[] { (48, 67) }, WhiteKeys, WhiteKeys, WhiteKeys)));
    }
}
