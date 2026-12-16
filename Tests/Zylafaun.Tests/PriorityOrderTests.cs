using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// The priority list for a figure that does not fit (ruling C140 first amendment; since
/// the fifth amendment ordered with the up and down arrows, every checked item numbered):
/// its whole behaviour with no window, and its keeping with the agent's plan values.
/// </summary>
public class PriorityOrderTests
{
    private static PriorityOrder Five() => PriorityOrder.Fresh(new[] { "a", "b", "c", "d", "e" });

    private static string Shown(PriorityOrder order) =>
        string.Join(" ", order.Items.Select(i =>
            (order.NumberOf(i.Key)?.ToString() ?? "x") + i.Key));

    [Fact]
    public void AFreshListNumbersEveryItemInItsOriginalOrder()
    {
        Assert.Equal("1a 2b 3c 4d 5e", Shown(Five()));
        Assert.Equal(new[] { "a", "b", "c", "d", "e" }, Five().UsedInOrder);
    }

    [Fact]
    public void AnUncheckedItemLosesItsNumberAndSitsAtTheBottom_CheckedAgainItTakesTheNextNumber()
    {
        var order = Five().SetUsed("b", false);
        Assert.Equal("1a 2c 3d 4e xb", Shown(order));
        // Not-used items keep the original order among themselves.
        Assert.Equal("1c 2d 3e xa xb", Shown(order.SetUsed("a", false)));
        // Checked again: the next number, at the bottom of the checked items.
        Assert.Equal("1a 2c 3d 4e 5b", Shown(order.SetUsed("b", true)));
        Assert.Equal(new[] { "a", "c", "d", "e" }, order.UsedInOrder);
    }

    [Fact]
    public void ACheckedItemMovesUpOrDownAndExchangesNumbers_AnUncheckedOneDoesNotMove()
    {
        var order = Five().SetUsed("e", false);
        Assert.Equal("1a 2c 3b 4d xe", Shown(order.Move("c", -1)));
        Assert.Equal("1b 2a 3c 4d xe", Shown(order.Move("a", +1)));
        // At the top, or at the bottom of the checked items, nothing moves.
        Assert.Equal(Shown(order), Shown(order.Move("a", -1)));
        Assert.Equal(Shown(order), Shown(order.Move("d", +1)));
        // An unchecked item does not move.
        Assert.Equal(Shown(order), Shown(order.Move("e", -1)));
    }

    [Fact]
    public void TheAgentsListIsStoredWithItsPlanValuesAndComesBackAsItWasSaved()
    {
        var order = FigureMisfitPriority.Fresh
            .Move(FigureMisfitOption.OtherVoicePair.ToString(), -1)
            .Move(FigureMisfitOption.OtherVoicePair.ToString(), -1)
            .SetUsed(FigureMisfitOption.SubstituteFigure.ToString(), false);
        var values = CounterpointPlanSettings.Values.PracticeDefault with { FigureMisfit = order };

        string json = System.Text.Json.JsonSerializer.Serialize(CounterpointPlanSettingsDto.FromValues(values));
        var back = System.Text.Json.JsonSerializer.Deserialize<CounterpointPlanSettingsDto>(json)!.ToValues();

        Assert.Equal(order, back.FigureMisfit);
        Assert.Equal(
            new[] { FigureMisfitOption.OtherVoicePair, FigureMisfitOption.ForgoFigure, FigureMisfitOption.MoveFigure,
                    FigureMisfitOption.ShortenStrikingNote, FigureMisfitOption.AskInAmanuensisMode },
            FigureMisfitPriority.InOrder(back.FigureMisfit!));
    }

    [Fact]
    public void AListSavedBeforeTheFifthAmendmentKeepsItsOrder_AndGainsTheAmanuensisRowLast()
    {
        // Stored under the first amendment: two numbered, two checked with no number, one unchecked.
        var stored = new[]
        {
            new PriorityItem("ShortenStrikingNote", true, true),
            new PriorityItem("ForgoFigure", true, true),
            new PriorityItem("MoveFigure", true, false),
            new PriorityItem("OtherVoicePair", true, false),
            new PriorityItem("SubstituteFigure", false, false),
        };
        var order = PriorityOrder.Restore(FigureMisfitPriority.Keys, stored);
        Assert.Equal("1ShortenStrikingNote 2ForgoFigure 3MoveFigure 4OtherVoicePair 5AskInAmanuensisMode xSubstituteFigure",
            Shown(order));
    }

    [Fact]
    public void AnAgentSavedBeforeTheListExistedLoadsWithNone()
    {
        var old = CounterpointPlanSettingsDto.FromValues(CounterpointPlanSettings.Values.PracticeDefault)
            with { FigureMisfit = null, FigureMisfitDone = null };
        Assert.Null(old.ToValues().FigureMisfit);
    }
}
