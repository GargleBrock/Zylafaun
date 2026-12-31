using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C204, twenty-second amendment (2026-12-30): the figures the user writes. One list for all styles; in each style two
/// weights for each figure, 0 until raised; twelve notes at the most before the last one, eight in an ornament, and an ornament
/// two crotchets long at the most.
/// </summary>
public class EnteredFiguresTests
{
    private const string Prefix = "ByLengthPitchTogether/AllModes/";
    private const string Ornament = Prefix + "EnteredOrnamentWeights/", VoiceToVoice = Prefix + "EnteredVoiceToVoiceWeights/";

    private static EnteredFigure Turn(string name = "Turn") => new(name, new[] { 1, 1, 1, 1 }, new[] { 1, -1, -1, 1 });

    private static int[] Ones(int count, int each = 1) => Enumerable.Repeat(each, count).ToArray();
    private static int[] Steps(int count) => Enumerable.Range(0, count).Select(i => i % 4 < 2 ? 1 : -1).ToArray();

    // ── What a figure can be ─────────────────────────────────────────────────

    [Fact]
    public void AFigureHasThreeToTwelveNotesBeforeItsLast_AndNoLeapThatNoVoiceSings()
    {
        Assert.Null(EnteredFigure.WhatIsWrong(Ones(3), Steps(3)));
        Assert.Null(EnteredFigure.WhatIsWrong(Ones(12), Steps(12)));
        Assert.Contains("three", EnteredFigure.WhatIsWrong(Ones(2), Steps(2)));
        Assert.Contains("twelve", EnteredFigure.WhatIsWrong(Ones(13), Steps(13)));
        Assert.Contains("seventh", EnteredFigure.WhatIsWrong(Ones(3), new[] { 1, 6, 1 }));
        Assert.Contains("seventh", EnteredFigure.WhatIsWrong(Ones(3), new[] { 1, 1, -6 }));
        Assert.Contains("sixth down", EnteredFigure.WhatIsWrong(Ones(3), new[] { -5, 1, 1 }));
        Assert.Null(EnteredFigure.WhatIsWrong(Ones(3), new[] { 5, 7, -7 }));
        Assert.Contains("octave", EnteredFigure.WhatIsWrong(Ones(3), new[] { 1, 8, 1 }));
        Assert.NotNull(EnteredFigure.WhatIsWrong(new[] { 1, 0, 1 }, Steps(3)));
    }

    /// <summary>His limits, 2026-12-30: "The ornaments can be restricted to eight", "Ornaments must be limited to two crochets max."</summary>
    [Fact]
    public void AnOrnamentHasEightNotesAtTheMost_AndIsTwoCrotchetsLongAtTheMost()
    {
        Assert.True(new EnteredFigure("a", Ones(8), Steps(8)).CanBeAnOrnament);
        Assert.True(new EnteredFigure("a", Ones(4, each: 2), Steps(4)).CanBeAnOrnament);
        Assert.False(new EnteredFigure("a", Ones(5, each: 2), Steps(5)).CanBeAnOrnament);
        Assert.False(new EnteredFigure("a", Ones(9), Steps(9)).CanBeAnOrnament);
        Assert.False(new EnteredFigure("a", new[] { 4, 2, 2, 1 }, Steps(4)).CanBeAnOrnament);
    }

    // ── Writing one ──────────────────────────────────────────────────────────

    [Fact]
    public void TheNotesWritten_MakeTheFigure_WhereverTheyStandOnTheStaff()
    {
        var entry = new FigureEntry();
        foreach (int place in new[] { 4, 5, 4, 3 }) Assert.True(entry.Write(entry.Notes.Count, place));
        entry.SetLength(4);
        entry.Write(entry.Notes.Count, 4);
        var figure = entry.ToFigure(" Turn ");
        Assert.Equal("Turn", figure.Name);
        Assert.Equal(new[] { 1, 1, 1, 1 }, figure.Lengths);   // the last note's length is left out
        Assert.Equal(new[] { 1, -1, -1, 1 }, figure.Moves);

        // Opened again it is the same figure, about the middle of the staff.
        var again = FigureEntry.Of(figure);
        Assert.Equal(figure.Moves, again.ToFigure("Turn").Moves);
        Assert.Equal(new[] { 4, 5, 4, 3, 4 }, again.Notes.Select(n => n.Place));

        // Put between two notes, and taken out again.
        again.SetLength(2);
        again.Write(1, 7);
        Assert.Equal(new[] { 4, 7, 5, 4, 3, 4 }, again.Notes.Select(n => n.Place));
        Assert.Equal(2, again.Notes[1].Semiquavers);
        again.Undo();
        Assert.Equal(5, again.Notes.Count);
        again.Redo();
        Assert.Equal(6, again.Notes.Count);
    }

    [Fact]
    public void AHighlightedNote_TakesTheKeysAndTheKeypad_AndWithNoneHighlightedTheKeypadIsForTheNextNote()
    {
        var entry = FigureEntry.Of(Turn());
        Assert.False(entry.Step(1));
        Assert.False(entry.Delete());
        entry.SetLength(2);
        Assert.All(entry.Notes.Take(4), n => Assert.Equal(1, n.Semiquavers));
        entry.ToggleDot();
        Assert.Equal(3, entry.NextLength);

        entry.Highlight(1);
        Assert.Equal(1, entry.LengthWithoutDot);
        entry.ToggleDot();   // a semiquaver takes no dot
        Assert.Equal(1, entry.Notes[1].Semiquavers);
        entry.SetLength(4);
        entry.ToggleDot();
        Assert.Equal(6, entry.Notes[1].Semiquavers);
        Assert.True(entry.Dotted);
        Assert.True(entry.Step(-3));
        Assert.Equal(2, entry.Notes[1].Place);
        Assert.True(entry.Delete());
        Assert.Equal(4, entry.Notes.Count);
        Assert.Equal(1, entry.Highlighted);

        // A drag is one step back, however many places it passed.
        entry.MoveTo(0, 6);
        entry.MoveTo(0, 8);
        entry.EndMove();
        Assert.Equal(8, entry.Notes[0].Place);
        entry.Undo();
        Assert.Equal(4, entry.Notes[0].Place);
        entry.MoveTo(0, 99);
        Assert.Equal(FigureEntry.HighestPlace, entry.Notes[0].Place);
    }

    // ── The list and its file ────────────────────────────────────────────────

    [Fact]
    public void TheListIsKeptInItsFile_AndAFileThatCannotBeReadIsNotWritten()
    {
        string folder = Path.Combine(Path.GetTempPath(), "zy-figures-" + Guid.NewGuid().ToString("N"));
        string file = Path.Combine(folder, "EnteredFigures.json");
        try
        {
            var list = new EnteredFigureLibrary();
            list.LoadFrom(file);
            Assert.Empty(list.Figures);
            Assert.Null(list.Save(Turn()));
            Assert.Null(list.Save(new EnteredFigure("Long", Ones(12), Steps(12))));
            Assert.Contains("already", list.Save(Turn("TURN")));
            Assert.Contains("no name", list.Save(Turn(" ")));
            Assert.NotNull(list.Save(Turn("a/b")));
            Assert.NotNull(list.Save(new EnteredFigure("Short", Ones(2), Steps(2))));

            var read = new EnteredFigureLibrary();
            read.LoadFrom(file);
            Assert.Equal(new[] { "Turn", "Long" }, read.Figures.Select(f => f.Name));
            Assert.Equal(new[] { 1, -1, -1, 1 }, read.Figures[0].Moves);
            Assert.Null(read.Save(Turn("Turned") with { Moves = new[] { -1, 1, 1, -1 } }, inPlaceOf: "Turn"));
            Assert.Equal(new[] { "Turned", "Long" }, read.Figures.Select(f => f.Name));
            Assert.True(read.Delete("Long"));
            Assert.False(read.Delete("Long"));
            list.LoadFrom(file);
            Assert.Equal(new[] { "Turned" }, list.Figures.Select(f => f.Name));

            File.WriteAllText(file, "{ not a list");
            list.LoadFrom(file);
            Assert.NotNull(list.FileNotRead);
            Assert.NotNull(list.Save(Turn()));
            Assert.Equal("{ not a list", File.ReadAllText(file));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    // ── The weights in the styles ────────────────────────────────────────────

    [Fact]
    public void EveryStyleHasItsOwnWeights_Zero_AndOneRaisedInPalestrinaIsNotRaisedInTheOthers()
    {
        var figures = new EnteredFigureLibrary();
        var library = new StyleLibrary(figures);
        int before = library.ValueCount(StyleLibrary.Palestrina);
        Assert.Null(figures.Save(Turn()));
        Assert.Null(figures.Save(new EnteredFigure("Long", Ones(12), Steps(12))));
        // Two weights for the turn, one for the figure too long for an ornament.
        Assert.Equal(before + 3, library.ValueCount(StyleLibrary.Palestrina));
        double Now(string style, string path) => (double)library.ValuesOf(style).Single(v => v.Path == path).Current;
        string[] styles = { StyleLibrary.Palestrina, StyleLibrary.Lassus, StyleLibrary.Gesualdo, StyleLibrary.PalestrinaFiveVoices };
        foreach (string style in styles)
        {
            Assert.Equal(0, Now(style, Ornament + "Turn"));
            Assert.Equal(0, Now(style, VoiceToVoice + "Long"));
            Assert.DoesNotContain(library.ValuesOf(style), v => v.Path == Ornament + "Long");
            Assert.Empty(library.FiguresUsedBy(style));
            // The two numbers above the list: none but in Gesualdo's style.
            foreach (string number in new[] { "EnteredOrnamentsPerHundredCrotchets", "EnteredVoiceToVoicePassagesPerHundredCrotchets" })
                Assert.Equal(style == StyleLibrary.Gesualdo ? 3 : 0, Now(style, Prefix + number));
        }

        Assert.Null(library.Change(StyleLibrary.Palestrina, Ornament + "Turn", 2.0));
        Assert.Null(library.Change(StyleLibrary.Palestrina, Prefix + "EnteredOrnamentsPerHundredCrotchets", 9.0));
        Assert.Equal(2, Now(StyleLibrary.Palestrina, Ornament + "Turn"));
        Assert.Equal(2, Now(StyleLibrary.PalestrinaFiveVoices, Ornament + "Turn"));   // the same style, for five voices
        foreach (string other in new[] { StyleLibrary.Lassus, StyleLibrary.Gesualdo })
        {
            Assert.Equal(0, Now(other, Ornament + "Turn"));
            Assert.Equal(other == StyleLibrary.Gesualdo ? 3 : 0, Now(other, Prefix + "EnteredOrnamentsPerHundredCrotchets"));
        }
        Assert.Equal(new[] { "Turn" }, library.FiguresUsedBy(StyleLibrary.Palestrina).Select(f => f.Name));
        Assert.Contains("below 0", library.Change(StyleLibrary.Palestrina, Ornament + "Turn", -1.0));

        // Restored, both are the shipped values again.
        library.RestoreDefaults(StyleLibrary.Palestrina);
        Assert.Equal(0, Now(StyleLibrary.Palestrina, Ornament + "Turn"));
    }

    [Fact]
    public void ARenamedFigureKeepsItsWeights_ADeletedOneTakesThemWithIt_AndOneMadeTooLongIsNoOrnament()
    {
        var figures = new EnteredFigureLibrary();
        var library = new StyleLibrary(figures);
        Assert.Null(figures.Save(Turn()));
        Assert.Null(library.Change(StyleLibrary.Lassus, Ornament + "Turn", 2.0));
        Assert.Null(library.Change(StyleLibrary.Lassus, VoiceToVoice + "Turn", 5.0));
        object Now(string path) => library.ValuesOf(StyleLibrary.Lassus).Single(v => v.Path == path).Current;

        Assert.Null(figures.Save(Turn("Gruppo"), inPlaceOf: "Turn"));
        Assert.Equal(2.0, Now(Ornament + "Gruppo"));
        Assert.Equal(5.0, Now(VoiceToVoice + "Gruppo"));
        Assert.DoesNotContain(library.ValuesOf(StyleLibrary.Lassus), v => v.Path.EndsWith("/Turn", StringComparison.Ordinal));

        Assert.Null(figures.Save(new EnteredFigure("Gruppo", Ones(9), Steps(9)), inPlaceOf: "Gruppo"));
        Assert.DoesNotContain(library.ValuesOf(StyleLibrary.Lassus), v => v.Path == Ornament + "Gruppo");
        Assert.Equal(5.0, Now(VoiceToVoice + "Gruppo"));
        Assert.Equal(1, library.ChangedCount(StyleLibrary.Lassus));

        Assert.True(figures.Delete("Gruppo"));
        Assert.Equal(0, library.ChangedCount(StyleLibrary.Lassus));
    }

    // ── In a piece ───────────────────────────────────────────────────────────

    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static (string Notes, GeneratorRecord Record) Compose(CounterpointStyleAgentDefinition agent)
    {
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 18);
        var record = score.Idioms[0];
        record.Name = "Modal";
        record.Idiom = IdiomDefaults.DefaultCMajorLike();
        record.StyleName = StyleLibrary.Palestrina;
        var mode = new ZyAttribute { Name = "Mode", AttributeType = AttributeType.Idiomatic };
        mode.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Dorian" });
        mode.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = "62" });
        record.Attributes.TryAdd(mode);
        int staff = score.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;
        int[] pitches = { 62, 65, 64, 62, 65, 67, 69, 67, 65, 64, 65, 67, 64, 62 };
        for (int i = 0; i < pitches.Length; i++)
        {
            var measure = score.GetMeasure(3 + i)!;
            measure.GetChannelBar(staff)!.AddEvent(new ZyNote(0UL, W, pitches[i], velocity: 90, channel: staff, sourceKind: EventSourceKind.User)
            {
                AbsoluteStartTime = measure.StartTime, MetricChronons = W, MeasureNumber = measure.MeasureNumber,
            }, score);
        }
        GrammarParser.JudgedStrikePlace = 0;   // what the piece before leaves here changes the next one (ISS-281)
        var outcome = CounterpointAgentApplication.Apply(score, new ChrononSpan(2 * W, 14 * W), agent, seed: 7);
        Assert.True(outcome.Success, outcome.Message);
        string notes = string.Join("\n", score.Measures.SelectMany(m => score.GetSurfaceChannelsByScoreOrder()
            .SelectMany(c => (m.GetChannelBar(c.ChannelIndex)?.Events ?? (IReadOnlyList<ChannelEvent>)Array.Empty<ChannelEvent>()).OfType<ZyNote>()
                .Select(n => $"{c.ChannelIndex} {n.AbsoluteStartTime} {n.MidiNoteNum} {n.MetricChronons}"))));
        return (notes, score.GenerativeTree!.Generator!);
    }

    /// <summary>With every weight at 0 a piece is the piece it was; with one raised the figure is sung; the piece holds the figure and is
    /// composed again note for note after it is gone from the list.</summary>
    [Fact]
    public void APieceIsUnchangedWhileTheWeightsAreZero_AndHoldsTheFiguresItWasComposedWith()
    {
        var library = StyleLibrary.Current;
        var agent = CounterpointStyleAgentDefinition.CreateNew("Entered figures agent", new List<TextureUnitEntry> { new("organum-a", 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 1) })
            with
        {
            StyleLabel = StyleLibrary.Palestrina, StyleYear = 1570, UsesStylePresets = true, RealizationManner = "StyleApproximation",
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };
        Assert.Empty(library.Figures.Figures);
        var without = Compose(agent);
        Assert.Equal(without.Notes, Compose(agent).Notes);   // the same seed, the same piece
        IReadOnlyList<WrittenRun>? ornaments = null, passages = null;
        try
        {
            Assert.Null(library.Figures.Save(Turn()));
            var atZero = Compose(agent);
            Assert.Equal(without.Notes, atZero.Notes);
            Assert.Null(atZero.Record.EnteredFigures);
            Assert.DoesNotContain(atZero.Record.StyleValues!.Keys, k => k.EndsWith("/Turn", StringComparison.Ordinal));

            Assert.Null(library.Change(StyleLibrary.Palestrina, Prefix + "EnteredOrnamentsPerHundredCrotchets", 8.0));
            Assert.Null(library.Change(StyleLibrary.Palestrina, Ornament + "Turn", 1.0));
            MultiVoiceComposer.ProbeOrnaments = o => ornaments = o;
            var ornamented = Compose(agent);
            Assert.NotEqual(without.Notes, ornamented.Notes);
            Assert.Equal(new[] { "Turn" }, ornamented.Record.EnteredFigures!.Select(f => f.Name));
            Assert.NotEmpty(ornaments!); Assert.All(ornaments!, o => Assert.Equal("Turn", o.Shape.Name));

            // Gone from the list, the piece's own copy composes it again.
            var held = StoredStyleValues.AgentOf(ornamented.Record)!;
            Assert.True(library.Figures.Delete("Turn"));
            Assert.Equal(without.Notes, Compose(agent).Notes);
            var again = Compose(held);
            Assert.Equal(ornamented.Notes, again.Notes);
            Assert.Equal(new[] { "Turn" }, again.Record.EnteredFigures!.Select(f => f.Name));

            // Taken up from voice to voice.
            Assert.Null(library.Figures.Save(Turn()));
            Assert.Null(library.Change(StyleLibrary.Palestrina, Prefix + "EnteredVoiceToVoicePassagesPerHundredCrotchets", 8.0));
            Assert.Null(library.Change(StyleLibrary.Palestrina, VoiceToVoice + "Turn", 1.0));
            MultiVoiceComposer.ProbeEnteredFigures = p => passages = p;
            Assert.NotEqual(without.Notes, Compose(agent).Notes);
            Assert.NotEmpty(passages!); Assert.All(passages!.GroupBy(p => p.Passing), g => Assert.True(g.Count() > 1));
        }
        finally
        {
            MultiVoiceComposer.ProbeOrnaments = null;
            MultiVoiceComposer.ProbeEnteredFigures = null;
            library.RestoreDefaults(StyleLibrary.Palestrina);
            library.Figures.Delete("Turn");
        }
    }

    /// <summary>Two weights and a style that keeps its own: the shares the composing code reads name the figures above 0 only, and no
    /// ornament that is too long.</summary>
    [Fact]
    public void TheComposingCodeReadsTheFiguresAboveZero_AndNoOrnamentThatIsTooLong()
    {
        var figures = new[] { Turn(), new EnteredFigure("Long", Ones(12), Steps(12)), Turn("Unused") };
        var settings = ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian", StyleLibrary.Palestrina) with
        {
            EnteredOrnamentWeights = new Dictionary<string, double> { ["Turn"] = 1, ["Long"] = 1, ["Unused"] = 0 },
            EnteredVoiceToVoiceWeights = new Dictionary<string, double> { ["Long"] = 2 },
            EnteredOrnamentsPerHundredCrotchets = 3, EnteredVoiceToVoicePassagesPerHundredCrotchets = 3,   // 0 as shipped
        };
        var shares = ByLengthPitchTogetherWriting.EnteredFiguresOf(settings, figures);
        Assert.Equal(new[] { "Turn" }, shares.Ornaments.Select(f => f.Figure.Name));
        Assert.Equal(new[] { ("Long", 2.0) }, shares.TakenUp.Select(f => (f.Figure.Name, f.Weight)));
        Assert.True(shares.Any);
        Assert.False((shares with { OrnamentsPer100Crotchets = 0, PointsPer100Crotchets = 0 }).Any);
    }
}
