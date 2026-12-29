using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// D592 third amendment (his "yes, add that button", 2026-12-29): where a style's mode stands in the
/// way of a section's, the counterpoint agent's box offers "Let the sections give the mode".
/// The style here sets C Ionian over the whole piece; section A is in D Dorian.
/// </summary>
public class StyleModeCollisionTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>Two voices, sections A (bars 1-4, D Dorian) and B (5-8, no key), a note in bar 1 and in bar 5.</summary>
    private static (Composition Score, FormSection A, FormSection B) Piece()
    {
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 8) { Title = "Eight bars" };
        var a = new FormSection { Label = "A" };
        var b = new FormSection { Label = "B" };
        score.SketchForm.Members.Add(a);
        score.SketchForm.Members.Add(b);
        for (int i = 0; i < 8; i++) score.Measures[i].SketchLeafId = (i < 4 ? a : b).Id;
        a.KeySignature = new() { TonicLetter = 1, Mode = "Dorian" };
        var style = score.Idioms[0];
        style.Name = "Modal";
        style.Idiom = IdiomDefaults.DefaultCMajorLike();
        style.Attributes.TryAdd(new ZyAttribute { Name = "Mode", PrimarySymbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Ionian" });

        int channel = score.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;
        foreach (int bar in new[] { 0, 4 })
        {
            var measure = score.Measures[bar];
            measure.GetChannelBar(channel)!.AddEvent(
                new ZyNote(0UL, W, 62, velocity: 90, channel: channel, sourceKind: EventSourceKind.User)
                {
                    AbsoluteStartTime = measure.StartTime, MetricChronons = W, MeasureNumber = measure.MeasureNumber,
                }, score);
        }
        return (score, a, b);
    }

    private static CounterpointAgentApplication.Preparation Prepare(Composition score, int firstBar = 1) =>
        CounterpointAgentApplication.Prepare(score, new ChrononSpan((ulong)(firstBar - 1) * W, 4 * W),
            CounterpointStyleAgentDefinition.CreateNew("t",
                new List<TextureUnitEntry> { new("organum-a", 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 0) }), seed: 1);

    private static ZyAttribute StylesMode(Composition score) => score.Idioms[0].Attributes["Mode"]!;
    private static bool TheSectionsGiveTheMode(Composition score) => StylesMode(score).Atoms.Any(a => a.Symbol == ZySymbol.OrganizingElement);

    private static void WithOwnHistory(Action body)
    {
        UndoRedoManager.Instance.Clear();
        EditHistory.Reset();
        try { body(); }
        finally { UndoRedoManager.Instance.Clear(); EditHistory.Reset(); }
    }

    [Fact]
    public void TheAgentSaysWhatCollides_AndAskingChangesNothing()
    {
        var (score, _, _) = Piece();
        var prepared = Prepare(score);
        Assert.Null(prepared.Request);
        Assert.Contains("OrganizingElement", prepared.Message);
        var collision = prepared.StyleModeCollision!;
        Assert.Equal("The style Modal sets C Ionian (authentic) over the whole piece, and the key signature of section 'A' gives D Dorian (authentic).",
            collision.Says);
        Assert.Contains("C Ionian (authentic) still stands wherever the sections give none.", collision.Question);
        Assert.Same(StylesMode(score), Assert.Single(collision.StyleModes));
        Assert.False(TheSectionsGiveTheMode(score));
    }

    [Fact]
    public void AnyOtherReasonForNoMode_OffersNoButton()
    {
        var (score, a, _) = Piece();
        a.KeySignature = new() { TonicLetter = 0, Mode = "Ionian" };   // the same mode said twice is no collision
        Assert.NotNull(Prepare(score).Request);

        var (none, first, _) = Piece();
        none.Idioms[0].Attributes.Clear();
        first.KeySignature = null;
        var prepared = Prepare(none);
        Assert.Null(prepared.Request);
        Assert.Null(prepared.StyleModeCollision);
    }

    [Fact]
    public void Let_TheSectionsModeIsWritten_TheStylesStandsWhereNoneIsGiven_AndOneUndoTakesItBack() => WithOwnHistory(() =>
    {
        var (score, _, _) = Piece();
        var stored = StylesMode(score);
        var before = score.ModifiedAt;
        int told = 0;
        Assert.Equal(1, Prepare(score).StyleModeCollision!.LetTheSectionsGiveTheMode(score, () => told++));

        Assert.True(TheSectionsGiveTheMode(score));
        Assert.Empty(stored.Atoms);                       // a stored style may hold the same attribute
        Assert.Equal("Ionian", StylesMode(score).Value);
        Assert.True(score.ModifiedAt > before);           // the piece has something unsaved
        Assert.Equal("D Dorian (authentic)", Prepare(score).Mode?.LaneName);
        Assert.NotNull(Prepare(score).Request);
        Assert.Equal(0, told);

        UndoRedoManager.Instance.Undo();
        Assert.Same(stored, StylesMode(score));
        Assert.NotNull(Prepare(score).StyleModeCollision);
        UndoRedoManager.Instance.Redo();
        Assert.True(TheSectionsGiveTheMode(score));
        Assert.Equal(2, told);
        Assert.False(UndoRedoManager.Instance.CanRedo);
    });

    [Fact]
    public void AModeOfTheStylesPlainlyStands_InASectionWithNoKeyOfItsOwn()
    {
        var (score, a, b) = Piece();
        a.KeySignature = null;
        b.KeySignature = new() { TonicLetter = 1, Mode = "Dorian" };
        WithOwnHistory(() => Prepare(score, firstBar: 5).StyleModeCollision!.LetTheSectionsGiveTheMode(score));
        Assert.Equal("C Ionian (authentic)", Prepare(score).Mode?.LaneName);
        Assert.Equal("D Dorian (authentic)", Prepare(score, firstBar: 5).Mode?.LaneName);
    }

    [Fact]
    public void TheStudio_AsksOnce_StopsAtCancel_AndPreparesAgainWhenTheSectionsGiveTheMode() =>
        TestApplication.RunOnApplicationThread(() => WithOwnHistory(() =>
        {
            var (score, _, _) = Piece();
            var before = ContrapuntalStylesWindow.AskAboutAStylesMode;
            var asked = new List<string>();
            bool answer = false;
            ContrapuntalStylesWindow.AskAboutAStylesMode = (collision, _) => { asked.Add(collision.Question); return answer; };
            var studio = new ContrapuntalStylesWindow();
            int changed = 0;
            studio.StylesModeChanged += (_, told) => { Assert.Same(score, told); changed++; };
            try
            {
                Assert.Null(studio.PrepareOverAStylesMode(score, () => Prepare(score)));
                Assert.False(TheSectionsGiveTheMode(score));
                Assert.False(UndoRedoManager.Instance.CanUndo);
                Assert.Equal((1, 0), (asked.Count, changed));

                answer = true;
                Assert.Equal("D Dorian (authentic)", studio.PrepareOverAStylesMode(score, () => Prepare(score))!.Mode?.LaneName);
                Assert.Equal((2, 1), (asked.Count, changed));
                Assert.NotNull(studio.PrepareOverAStylesMode(score, () => Prepare(score))!.Request);
                Assert.Equal((2, 1), (asked.Count, changed));   // never asked again

                UndoRedoManager.Instance.Undo();
                Assert.Equal(2, changed);
            }
            finally
            {
                ContrapuntalStylesWindow.AskAboutAStylesMode = before;
                studio.Close();
            }
        }));
}
