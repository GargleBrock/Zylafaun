using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Attributes;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// What a composition puts on the blackboard (D534), and the first process that recognizes it:
/// the mode the counterpoint agent writes in over a span (D589).
/// </summary>
public class CompositionAttributePassTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static Composition Bars(int bars) => new(surfaceChannelCount: 1, initialMeasureCount: bars);

    /// <summary>Eight bars of 4/4: division "One" holding sections A (bars 1-2) and B (3-4), then section C (5-8).</summary>
    private static (Composition Score, FormDivision One, FormSection A, FormSection B, FormSection C) Sketched()
    {
        var score = Bars(8);
        var a = new FormSection { Label = "A" };
        var b = new FormSection { Label = "B" };
        var c = new FormSection { Label = "C" };
        var one = new FormDivision { Label = "One", Sections = { a, b } };
        score.SketchForm.Members.Add(one);
        score.SketchForm.Members.Add(c);
        var leaves = new[] { a, a, b, b, c, c, c, c };
        for (int i = 0; i < leaves.Length; i++) score.Measures[i].SketchLeafId = leaves[i].Id;
        return (score, one, a, b, c);
    }

    private static SketchKeySignature Key(int letter, string mode, int alteration = 0, bool plagal = false) =>
        new() { TonicLetter = letter, TonicAlteration = alteration, Mode = mode, Plagal = plagal };

    private static ZyAttribute ModeValued(string mode, string name = "Mode") =>
        new() { Name = name, PrimarySymbol = ZySymbol.Mode, ValueType = "Symbol", Value = mode };

    private static void IdiomMode(Composition score, string mode)
    {
        var record = score.Idioms[0];
        record.Name = "Modal";
        record.Idiom = IdiomDefaults.DefaultCMajorLike();
        record.Attributes.TryAdd(ModeValued(mode));
    }

    private static string? Over(Composition score, ulong firstBar, ulong bars, out string why) =>
        CounterpointModeReader.ModeOver(score, new ChrononSpan((firstBar - 1) * W, bars * W), out why)?.LaneName;

    // ---------------------------------------------------------------- filling the store

    [Fact]
    public void NoCompositionOrNoAttributes_PublishesNothing()
    {
        Assert.Null(CompositionAttributePass.PublishFrom(null));
        Assert.Null(CompositionAttributePass.PublishFrom(Bars(1)));
        Assert.Null(CompositionAttributePass.Report(null));
    }

    [Fact]
    public void EveryPlaceIsPublished_WithItsSpan()
    {
        var (score, one, a, _, c) = Sketched();
        IdiomMode(score, "Dorian");
        score.Attributes.TryAdd(new ZyAttribute { Name = "Global" });
        score.SketchForm.TimelineAttributes.Add(new ZyAttribute { Name = "Root" });
        one.TimelineAttributes.Add(new ZyAttribute { Name = "Same" });
        a.TimelineAttributes.Add(new ZyAttribute { Name = "Same" });
        c.KeySignature = Key(1, "Dorian");

        var store = CompositionAttributePass.PublishFrom(score)!;
        Assert.Equal(new (string, ChrononSpan?)[]
        {
            ("'Mode' on the idiom 'Modal' (α)", null),
            ("'Global' on the composition", null),
            ("'Root' on the composition", null),
            ("'Same' on division 'One'", new ChrononSpan(0, 4 * W)),
            ("'Same' on section 'A'", new ChrononSpan(0, 2 * W)),
            ("D Dorian, the key signature of section 'C'", new ChrononSpan(4 * W, 4 * W)),
        }, store.All.Select(e => (e.InWords, e.Span)));
    }

    [Fact]
    public void AMemberHoldingNoBar_IsNotPublished_AndIsNamed()
    {
        var (score, _, _, _, _) = Sketched();
        score.SketchForm.Members.Add(new FormSection { Label = "D", KeySignature = Key(1, "Dorian") });
        var store = CompositionAttributePass.Fill(score, out var withoutBars);
        Assert.Empty(store.All);
        Assert.Equal("section 'D'", Assert.Single(withoutBars));
    }

    [Fact]
    public void AttributesNoProcessRecognizes_AreReportedUnused()
    {
        var score = Bars(1);
        score.Attributes.TryAdd(new ZyAttribute { Name = "A" });
        score.Attributes.TryAdd(new ZyAttribute { Name = "B" });
        var report = CompositionAttributePass.Report(CompositionAttributePass.PublishFrom(score))!;
        Assert.Equal(new[] { "A", "B" }, report.Unused.Select(u => u.Entry.Attribute.Name));
    }

    // ---------------------------------------------------------------- the mode over a span

    [Fact]
    public void EachSectionsKeySignature_GivesItsOwnMode()
    {
        var (score, _, a, _, c) = Sketched();
        a.KeySignature = Key(1, "Dorian");
        c.KeySignature = Key(2, "Phrygian", plagal: true);
        Assert.Equal("D Dorian (authentic)", Over(score, 1, 2, out _));
        Assert.Equal("E Hypophrygian (plagal)", Over(score, 5, 4, out _));
    }

    [Fact]
    public void TheTonicKeepsItsSpelling()
    {
        var score = Bars(2);
        score.SketchForm.KeySignature = Key(3, "Dorian", alteration: 1);
        Assert.Equal("F♯ Dorian (authentic)", Over(score, 1, 2, out _));
    }

    [Fact]
    public void TheSymbolModeWithAValue_OrWithAModeAtom_IsRecognized_AndAModesOwnSymbolIsNot()
    {
        // D592: one sememe, Mode. A mode's own symbol as the sememe says no mode to the agent.
        var bare = Bars(1);
        bare.SketchForm.TimelineAttributes.Add(new ZyAttribute { Name = "x", PrimarySymbol = ZySymbol.Hypodorian });
        Assert.Null(Over(bare, 1, 1, out string why));
        Assert.Contains("No mode is given", why);

        var valued = Bars(1);
        valued.SketchForm.TimelineAttributes.Add(ModeValued("Lydian"));
        Assert.Equal("F Lydian (authentic)", Over(valued, 1, 1, out _));

        var atoms = Bars(1);
        var attribute = new ZyAttribute { Name = "x", PrimarySymbol = ZySymbol.Mode };
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Dorian" });
        attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = "67" });
        atoms.SketchForm.TimelineAttributes.Add(attribute);
        Assert.Equal("G Dorian (authentic)", Over(atoms, 1, 1, out _));
    }

    [Fact]
    public void TheNearestToTheSurfaceGoverns_FromTheSectionToTheIdiom_WhenTheIdiomsModeIsAnOrganizingElement()
    {
        var (score, one, a, _, _) = Sketched();
        IdiomMode(score, "Ionian");
        score.Idioms[0].Attributes.First(x => x.Name == "Mode").Atoms.Add(new Atom { Symbol = ZySymbol.OrganizingElement });
        Assert.Equal("C Ionian (authentic)", Over(score, 1, 2, out _));     // the form gives none: the idiom's value stands
        score.SketchForm.KeySignature = Key(5, "Aeolian");
        Assert.Equal("A Aeolian (authentic)", Over(score, 1, 2, out _));
        one.TimelineAttributes.Add(ModeValued("Lydian"));
        Assert.Equal("F Lydian (authentic)", Over(score, 1, 2, out _));
        a.KeySignature = Key(1, "Dorian");
        Assert.Equal("D Dorian (authentic)", Over(score, 1, 2, out _));
        Assert.Equal("F Lydian (authentic)", Over(score, 3, 2, out _));      // section B keeps the division's

        var store = CompositionAttributePass.Fill(score, out _);
        CounterpointModeReader.Read(store, new ChrononSpan(0, 2 * W), out _);
        var idiom = store.EndOfPassReport().Accounts.Single(x => x.Entry.Place.Level == AttributePlace.IdiomLevel);
        Assert.Equal("an organizing element: the form gives the mode", Assert.Single(idiom.Declines).Reason);
    }

    [Fact]
    public void AnIdiomsModeWithoutTheAtom_CoversTheWholePiece_AndAnotherModePlacedInItIsACollision()
    {
        var (score, _, a, _, _) = Sketched();
        IdiomMode(score, "Ionian");
        a.KeySignature = Key(1, "Dorian");
        Assert.Null(Over(score, 1, 2, out string why));
        Assert.Contains("over the whole piece", why);
        Assert.Contains("D Dorian", why);
        Assert.Contains("OrganizingElement", why);

        a.KeySignature = Key(0, "Ionian");          // the same mode said twice is no collision
        Assert.Equal("C Ionian (authentic)", Over(score, 1, 2, out _));
    }

    [Fact]
    public void OnOneSection_TheKeySignatureIsTheModeAttribute_AndASecondOfThatSememeIsRefused()
    {
        // D592: two attributes of one sememe cannot stand at one place; the key signature, published
        // first, stands, and the store says what it refused.
        var (score, _, a, _, _) = Sketched();
        a.TimelineAttributes.Add(ModeValued("Lydian"));
        a.KeySignature = Key(1, "Dorian");
        var store = CompositionAttributePass.Fill(score, out _);
        Assert.Equal("D Dorian (authentic)",
            CounterpointModeReader.Read(store, new ChrononSpan(0, 2 * W), out _)!.LaneName);

        Assert.Single(store.All);
        var refusal = Assert.Single(store.Refusals);
        Assert.Contains("'Mode' on section 'A' is not on the blackboard", refusal);
        Assert.Contains("D Dorian, the key signature of section 'A' has the same sememe (Mode)", refusal);
        Assert.True(Assert.Single(store.EndOfPassReport().Accounts).IsUsed);
    }

    [Theory]
    [InlineData("Major")]
    [InlineData("Minor")]
    [InlineData("Locrian")]
    public void AModeTheAgentDoesNotWrite_StopsIt_AndDoesNotPassOnTowardTheRoot(string mode)
    {
        var (score, _, a, _, _) = Sketched();
        IdiomMode(score, "Dorian");
        a.KeySignature = Key(6, mode);
        Assert.Null(Over(score, 1, 2, out string why));
        Assert.Contains(mode, why);
        Assert.Contains("section 'A'", why);
    }

    [Fact]
    public void AnAttributeNamingNoMode_IsDeclined_AndTheNextGoverns()
    {
        var (score, _, a, _, _) = Sketched();
        IdiomMode(score, "Dorian");
        a.TimelineAttributes.Add(new ZyAttribute { Name = "Empty", PrimarySymbol = ZySymbol.Mode });
        Assert.Equal("D Dorian (authentic)", Over(score, 1, 2, out _));
    }

    [Fact]
    public void ASpanAcrossTwoModes_IsRefused_NamingBoth_AndAcrossOneModeIsNot()
    {
        var (score, _, a, b, _) = Sketched();
        a.KeySignature = Key(1, "Dorian");
        b.KeySignature = Key(2, "Phrygian");
        Assert.Null(Over(score, 1, 4, out string why));
        Assert.Contains("D Dorian", why);
        Assert.Contains("E Phrygian", why);

        b.KeySignature = Key(1, "Dorian");
        Assert.Equal("D Dorian (authentic)", Over(score, 1, 4, out _));
    }

    [Fact]
    public void ASpanWithAModeOverOnlyPartOfIt_IsRefused()
    {
        var (score, _, a, _, _) = Sketched();
        a.KeySignature = Key(1, "Dorian");
        Assert.Null(Over(score, 1, 4, out string why));
        Assert.Contains("Part of the span has no mode", why);
    }

    [Fact]
    public void PreparingTheAgent_PutsTheStoreOnTheBlackboard_AndTheSectionsModeInTheRequest()
    {
        var (score, _, _, _, c) = Sketched();
        c.KeySignature = Key(2, "Phrygian");
        int channel = score.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;
        var measure = score.Measures[4];
        measure.GetChannelBar(channel)!.AddEvent(
            new ZyNote(0UL, W, 64, velocity: 90, channel: channel, sourceKind: EventSourceKind.User)
            {
                AbsoluteStartTime = measure.StartTime, MetricChronons = W, MeasureNumber = measure.MeasureNumber,
            }, score);
        var agent = CounterpointStyleAgentDefinition.CreateNew("t",
            new System.Collections.Generic.List<TextureUnitEntry> { new("organum-a", 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 0) });

        var board = new InMemoryBlackboard();
        var prepared = CounterpointAgentApplication.Prepare(
            score, new ChrononSpan(4 * W, 4 * W), agent, seed: 1, board: board);
        Assert.Equal("E Phrygian (authentic)", prepared.Mode?.LaneName);
        Assert.Equal(prepared.Mode, prepared.Request?.Mode);
        Assert.Equal(new[] { CounterpointModeReader.ProcessName },
            Assert.Single(board.AttributeStore.EndOfPassReport().Accounts).Users);
    }

    // ---------------------------------------------------------------- key signatures in the score (D589 first amendment)

    private static int Voice(Composition score, int nth = 0) =>
        score.GetSurfaceChannelsByScoreOrder().ElementAt(nth).ChannelIndex;

    private static void KeyInScore(Composition score, int channel, ulong atBar, int letter, string mode, bool plagal = false)
    {
        var key = new KeySignature(letter, 0, mode);
        var marker = new ZyKeySignature(IdiomSignature.FromKey(key, plagal ? ModeAmbitus.Plagal : ModeAmbitus.Authentic));
        // The root's bar is created on demand, by the composition alone.
        Assert.NotNull(channel == score.GetFoundationChannel()?.ChannelIndex
            ? score.PlaceRootMarker((atBar - 1) * W, marker)
            : MarkerPlacement.PlaceMarker(score.Measures, (atBar - 1) * W, marker, channel));
    }

    [Fact]
    public void AKeySignatureInTheScore_GovernsOverTheSketch_AndRunsToTheNextOrTheEnd()
    {
        var (score, _, a, _, _) = Sketched();
        a.KeySignature = Key(1, "Dorian");                       // section A, bars 1-2
        KeyInScore(score, Voice(score), atBar: 2, 2, "Phrygian"); // on the voice, from bar 2

        Assert.Equal("D Dorian (authentic)", Over(score, 1, 1, out _));
        Assert.Equal("E Phrygian (authentic)", Over(score, 2, 1, out _));
        Assert.Equal("E Phrygian (authentic)", Over(score, 5, 4, out _));  // past the Sketch's sections
        Assert.Null(Over(score, 1, 2, out string why));
        Assert.Contains("D Dorian", why);
        Assert.Contains("E Phrygian", why);

        var store = CompositionAttributePass.Fill(score, out _);
        var entry = Assert.Single(store.All, e => e.Place.Level == AttributePlace.ScoreLevel);
        Assert.Equal("E Phrygian, the key signature of the score at measure 2", entry.InWords);
        Assert.Equal(new ChrononSpan(W, 7 * W), entry.Span);

        CounterpointModeReader.Read(store, new ChrononSpan(W, W), out _);
        var sketch = store.EndOfPassReport().Accounts.Single(x => x.Entry.Place.Level != AttributePlace.ScoreLevel);
        Assert.Equal("E Phrygian, the key signature of the score at measure 2 is nearer the surface",
            Assert.Single(sketch.Declines).Reason);
    }

    [Fact]
    public void AKeySignatureOnTheRoot_GovernsTheVoicesWithoutTheirOwn_AndMarkersAgreeingAreOneEntry()
    {
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
        int root = score.GetFoundationChannel()!.ChannelIndex;
        KeyInScore(score, root, atBar: 1, 1, "Dorian");
        KeyInScore(score, Voice(score, 1), atBar: 3, 1, "Dorian");   // the second voice says the same from bar 3

        var store = CompositionAttributePass.Fill(score, out _);
        var entry = Assert.Single(store.All);
        Assert.Equal("D Dorian, the key signature of the score at measure 1", entry.InWords);
        Assert.Equal(new ChrononSpan(0, 4 * W), entry.Span);
        Assert.Equal("D Dorian (authentic)", Over(score, 1, 4, out _));
    }

    [Fact]
    public void VoicesAgreeingAgainstTheRoot_GiveTheirMode()
    {
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
        KeyInScore(score, score.GetFoundationChannel()!.ChannelIndex, atBar: 1, 0, "Major");
        KeyInScore(score, Voice(score, 0), atBar: 1, 2, "Phrygian");
        KeyInScore(score, Voice(score, 1), atBar: 1, 2, "Phrygian");
        Assert.Equal("E Phrygian (authentic)", Over(score, 1, 4, out _));
    }

    [Fact]
    public void VoicesDisagreeing_RefuseTheSpan_NamingEachVoice()
    {
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
        KeyInScore(score, Voice(score, 0), atBar: 1, 1, "Dorian");
        KeyInScore(score, Voice(score, 1), atBar: 3, 4, "Dorian");   // G Dorian from bar 3 in the second voice only

        Assert.Equal("D Dorian (authentic)", Over(score, 1, 2, out _));
        Assert.Null(Over(score, 3, 2, out string why));
        Assert.Contains("do not agree", why);
        Assert.Contains("D Dorian, the key signature of voice", why);
        Assert.Contains("G Dorian, the key signature of voice", why);
        Assert.Contains("at measure 3", why);
    }

    [Fact]
    public void ATonalKeyInTheScore_AndTheAtonalMarker_NameNoModeAndArePassedOver()
    {
        // The score stands in C major before the agent is applied: the Sketch (or the idiom) still
        // gives the mode, and the agent sets its mode letter at the span's start (D484 seventh amendment).
        var (score, _, a, _, _) = Sketched();
        a.KeySignature = Key(1, "Dorian");
        KeyInScore(score, Voice(score), atBar: 1, 0, "Major");
        Assert.Equal("D Dorian (authentic)", Over(score, 1, 2, out _));
        Assert.DoesNotContain(CompositionAttributePass.Fill(score, out _).All, e => e.Place.Level == AttributePlace.ScoreLevel);

        var atonal = Bars(2);
        atonal.SketchForm.KeySignature = Key(1, "Dorian");
        Assert.NotNull(MarkerPlacement.PlaceMarker(atonal.Measures, 0, new ZyKeySignature(new AtonalSignature()), Voice(atonal)));
        Assert.Equal("D Dorian (authentic)", Over(atonal, 1, 2, out _));
    }
}
