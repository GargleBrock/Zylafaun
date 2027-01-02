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
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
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

    /// <summary>The thirty-fifth amendment, his three places against the beat (2027-01-01).</summary>
    [Fact]
    public void AFigureStandsAgainstTheBeat_AsItsPlacementSays()
    {
        // Three semiquavers and a last note of a dotted quaver: six semiquavers in all.
        var figure = new EnteredFigure("a", new[] { 1, 1, 1 }, new[] { 1, -1, -1 }, LastLength: 3);
        var endsBefore = figure with { Placement = FigurePlacement.LastNoteEndsImmediatelyBeforeABeat };
        var firstOn = figure with { Placement = FigurePlacement.FirstNoteStartsOnABeat };
        Assert.Equal((1, 2, 0), (figure.Offset, endsBefore.Offset, firstOn.Offset));

        // The last note on the beat: the move into it is the figure's. Before the beat: it is one of the notes, and any move may follow.
        Assert.Equal((3, -1), (figure.AsRunShape().Lengths.Length, figure.AsRunShape().LastMove));
        Assert.Equal(new[] { 1, 1, 1, 3 }, endsBefore.AsRunShape().Lengths);
        Assert.Equal(new[] { 1, 1, 1, 1 }, firstOn.AsRunShape().Lengths);   // up to the next beat
        foreach (var shape in new[] { endsBefore.AsRunShape(), firstOn.AsRunShape() })
        {
            Assert.Null(shape.LastMove);
            Assert.Equal(figure.Moves, shape.Moves);
        }
        Assert.Equal(new EnteredFigure("a", new[] { 2, 1, 1 }, Steps(3)).AsRunShape().Lengths,
            new EnteredFigure("a", new[] { 2, 1, 1 }, Steps(3), 4, FigurePlacement.FirstNoteStartsOnABeat).AsRunShape().Lengths);
        Assert.Equal((2, 2, 1), (figure.AsQuickFigure().Crotchets, endsBefore.AsQuickFigure().Crotchets, firstOn.AsQuickFigure().Crotchets));

        // Two crotchets at the most, up to the beat the ornament leads to.
        var two = new EnteredFigure("a", new[] { 2, 2, 2 }, Steps(3), 2, FigurePlacement.LastNoteEndsImmediatelyBeforeABeat);
        Assert.True(two.CanBeAnOrnament);
        Assert.False((two with { LastLength = 3 }).CanBeAnOrnament);
        Assert.True((two with { LastLength = 3, Placement = FigurePlacement.LastNoteFallsOnABeat }).CanBeAnOrnament);
    }

    // ── Writing one ──────────────────────────────────────────────────────────

    [Fact]
    public void AFigureWrittenOnTheStaff_IsReadFromItAgain()
    {
        foreach (var figure in new[]
        {
            Turn(), new EnteredFigure("Dotted", new[] { 6, 1, 1 }, new[] { 1, -1, -1 }), new EnteredFigure("Long", Ones(12), Steps(12)),
            new EnteredFigure("Tied", new[] { 5, 1, 1, 1, 7, 9, 2 }, new[] { -1, -1, 1, 7, -4, 0, 1 }),
            new EnteredFigure("Over bars", Enumerable.Repeat(12, 12).ToArray(), Steps(12)),
            new EnteredFigure("Before a beat", new[] { 2, 1, 1 }, new[] { 1, -1, -1 }, 5, FigurePlacement.LastNoteEndsImmediatelyBeforeABeat),
            new EnteredFigure("From a beat", new[] { 2, 1 , 3 }, new[] { 1, -1, -1 }, 2, FigurePlacement.FirstNoteStartsOnABeat),
        })
        {
            var piece = FigureOnStaff.PieceOf(figure);
            var (read, wrong) = FigureOnStaff.Read(piece, $" {figure.Name} ", figure.Placement);
            Assert.Null(wrong);
            Assert.Equal(figure.Name, read!.Name);
            Assert.Equal(figure.Lengths, read.Lengths);
            Assert.Equal(figure.Moves, read.Moves);
            Assert.Equal((figure.LastLength, figure.Placement), (read.LastLength, read.Placement));
            // The figure stands against the beat as its placement says, and no written note crosses a bar line.
            var notes = piece.Measures.SelectMany(m => m.GetChannelBar(FigureOnStaff.StaffOf(piece))!.Events.OfType<ZyNote>()).ToList();
            ulong onTheBeat = figure.Placement switch
            {
                FigurePlacement.FirstNoteStartsOnABeat => notes[0].AbsoluteStartTime,
                FigurePlacement.LastNoteEndsImmediatelyBeforeABeat => notes[^1].AbsoluteStartTime + notes[^1].MetricChronons!.Value,
                _ => notes[^1].AbsoluteStartTime,
            };
            Assert.Equal(0UL, onTheBeat % ChrononTime.CHRONONS_PER_QUARTER_NOTE);
            Assert.All(piece.Measures, m => Assert.All(m.GetChannelBar(FigureOnStaff.StaffOf(piece))!.Events.OfType<ZyNote>(),
                n => Assert.True(n.StartTime + n.MetricChronons <= m.Duration)));
        }
        var empty = FigureOnStaff.Read(FigureOnStaff.PieceOf(null), "Nothing");
        Assert.NotNull(EnteredFigure.WhatIsWrong(empty.Figure!.Lengths, empty.Figure.Moves));
    }

    /// <summary>Only the steps and the lengths are the figure's: where it stands says nothing, and a sharp or a flat counts as its step.</summary>
    [Fact]
    public void WhatIsNoFigure_IsRefusedInPlainWords_AndASharpCountsAsItsStep()
    {
        const ulong crotchet = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        (EnteredFigure? Figure, string? WhatIsWrong) Read(params (ulong Start, ulong Length, int Midi, Accidental Spelling)[] notes)
        {
            var piece = FigureOnStaff.PieceOf(null);
            foreach (var (start, length, midi, spelling) in notes)
            {
                var note = NotePlacement.PlaceNote(piece.Measures, piece.ChannelCount, start, midi, length, 90, FigureOnStaff.StaffOf(piece))!;
                note.Accidental = spelling;
            }
            return FigureOnStaff.Read(piece, "A");
        }
        var natural = Accidental.Natural;
        var plain = Read((crotchet, crotchet, 72, natural), (2 * crotchet, crotchet, 74, natural), (3 * crotchet, crotchet, 76, natural), (4 * crotchet, 4 * crotchet, 74, natural));
        Assert.Equal(new[] { 4, 4, 4 }, plain.Figure!.Lengths);
        Assert.Equal(new[] { 1, 1, -1 }, plain.Figure.Moves);
        var altered = Read((crotchet, crotchet, 73, Accidental.Sharp), (2 * crotchet, crotchet, 75, Accidental.Flat), (3 * crotchet, crotchet, 76, natural), (4 * crotchet, crotchet, 74, natural));
        Assert.Equal(new[] { 2, 0, -1 }, altered.Figure!.Moves);   // C sharp, E flat, E, D
        Assert.Contains("rests", Read((0, crotchet, 72, natural), (2 * crotchet, crotchet, 74, natural)).WhatIsWrong);
        Assert.Contains("triplets", Read((0, crotchet / 3, 72, natural), (crotchet / 3, crotchet / 3, 74, natural)).WhatIsWrong);

        var withAChord = FigureOnStaff.PieceOf(Turn());
        int staff = FigureOnStaff.StaffOf(withAChord);
        withAChord.Measures[2].GetChannelBar(staff)!.AddEvent(new ZyChord { StartTime = 0, MetricChronons = crotchet, Channel = staff }, withAChord);
        Assert.Contains("chord", FigureOnStaff.Read(withAChord, "A").WhatIsWrong);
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

            // The place against the beat and the last note's length stand in the file; a figure without them leads to a crotchet on a beat.
            var placed = Turn("Placed") with { LastLength = 3, Placement = FigurePlacement.LastNoteEndsImmediatelyBeforeABeat };
            Assert.Null(read.Save(placed));
            list.LoadFrom(file);
            Assert.Equal((3, placed.Placement), (list.Figures[1].LastLength, list.Figures[1].Placement));
            Assert.Contains("\"LastNoteEndsImmediatelyBeforeABeat\"", File.ReadAllText(file));
            File.WriteAllText(file, "{ \"Figures\": [ { \"Name\": \"Plain\", \"Lengths\": [1, 1, 1, 1], \"Moves\": [1, -1, -1, 1] } ] }");
            list.LoadFrom(file);
            Assert.Null(list.FileNotRead);
            Assert.Equal((4, FigurePlacement.LastNoteFallsOnABeat), (list.Figures[0].LastLength, list.Figures[0].Placement));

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
        string[] styles = { StyleLibrary.Palestrina, StyleLibrary.Lassus, StyleLibrary.Gesualdo };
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
        // C223: in no other style.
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

    /// <summary>How many times the voices of a piece sing the figure at its place against the beat, the last note at the length the figure says, if it says one.</summary>
    private static int SungAtItsPlace(IEnumerable<IReadOnlyList<VoiceEvent>> voices, EnteredFigure figure)
    {
        long semiquaver = (long)ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
        int[] letters = { 0, 0, 1, 2, 2, 3, 3, 4, 4, 5, 6, 6 };
        static long End(VoiceEvent e) => e.StartChronons + e.LengthChronons;
        int Degree(VoiceEvent e) => 7 * (e.Pitch / 12) + letters[e.Pitch % 12];
        int found = 0, last = figure.Lengths.Length;
        foreach (var notes in voices.Select(v => v.OrderBy(e => e.StartChronons).ToList()))
            for (int i = 0; i + last < notes.Count; i++)
            {
                if (!Enumerable.Range(0, last).All(k => notes[i + k].LengthChronons == figure.Lengths[k] * semiquaver && End(notes[i + k]) == notes[i + k + 1].StartChronons
                    && Degree(notes[i + k + 1]) - Degree(notes[i + k]) == figure.Moves[k])) continue;
                bool endsBefore = figure.Placement == FigurePlacement.LastNoteEndsImmediatelyBeforeABeat;
                long onTheBeat = endsBefore ? End(notes[i + last]) : notes[figure.Placement == FigurePlacement.FirstNoteStartsOnABeat ? i : i + last].StartChronons;
                if (onTheBeat % (4 * semiquaver) == 0 && (!endsBefore || notes[i + last].LengthChronons == figure.LastLength * semiquaver)) found++;
            }
        return found;
    }

    /// <summary>The thirty-fifth amendment in composed pieces: every ornament and every statement taken up from voice to voice stands against the beat as the
    /// figure's place says. ZY_PLACEMENTS names a file the counts of more pieces are written to.</summary>
    [Fact]
    public void InAPieceTheFigureStandsAgainstTheBeat_AsItsPlacementSays()
    {
        string? report = Environment.GetEnvironmentVariable("ZY_PLACEMENTS");
        static EnteredFigure Of(int[] lengths, int lastLength, params int[] moves) => new("Placed", lengths, moves, lastLength);
        var figures = new List<EnteredFigure> { Of(new[] { 2, 1, 1, 2 }, 1, 1, -1, -1, -1) };
        if (report is not null) figures.AddRange(new[] { Of(new[] { 1, 1, 1, 1 }, 2, 1, -1, -1, 1), Of(new[] { 2, 2, 2 }, 2, -1, -1, 1) });
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var pieces = SideBySide.Compose(
                from style in new[] { Environment.GetEnvironmentVariable("ZY_PLACEMENTS_STYLE") ?? StyleLibrary.Gesualdo }
                from figure in figures
                from place in EnteredFigure.Placements
                from ornament in new[] { true, false }
                from seed in new[] { int.Parse(Environment.GetEnvironmentVariable("ZY_PLACEMENTS_SEED") ?? "1") }
                select (Style: style, Figure: figure with { Placement = place.Placement }, Ornament: ornament, Seed: seed), p =>
            {
                int written = 0;
                using var inForce = StyleLibrary.Current.Figures.ComposeWith(new[] { p.Figure });
                using var values = StyleLibrary.Current.ComposeWithStoredValues(p.Style, new Dictionary<string, string>
                {
                    [Prefix + (p.Ornament ? "EnteredOrnamentsPerHundredCrotchets" : "EnteredVoiceToVoicePassagesPerHundredCrotchets")] = "4",
                    [(p.Ornament ? Ornament : VoiceToVoice) + p.Figure.Name] = "1",
                }, out int notRead);
                Assert.Equal(0, notRead);
                MultiVoiceComposer.ProbeOrnaments = o => written += o.Count;
                MultiVoiceComposer.ProbeEnteredFigures = s => written += s.Count;
                try
                {
                    var agent = CounterpointStyleAgentDefinition.CreateNew("Placement agent", new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) }) with
                    {
                        RealizationManner = "StyleApproximation", DissonanceMethodId = StyleSettingsPresets.For(p.Style)!.DissonanceMethodId, StyleLabel = p.Style, StyleYear = 1600,
                        UsesStylePresets = true, PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
                    };
                    var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(agent, p.Seed,
                        Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic), Commissioner: new GregorianCantusFirmusCommissioner(),
                        TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                    Assert.True(result.Success);
                    return (Piece: p, Written: written, Sung: SungAtItsPlace(result.Piece!.Voices.Select(v => (IReadOnlyList<VoiceEvent>)v.Events).Append(result.Piece.CantusFirmus), p.Figure));
                }
                finally { MultiVoiceComposer.ProbeOrnaments = null; MultiVoiceComposer.ProbeEnteredFigures = null; }
            });
            if (report is not null)
                File.WriteAllLines(report, pieces.GroupBy(p => (p.Piece.Style, Lengths: string.Join("", p.Piece.Figure.Lengths) + "+" + p.Piece.Figure.LastLength, p.Piece.Figure.Placement, p.Piece.Ornament))
                    .Select(g => $"{g.Key.Style} {g.Key.Lengths} {(g.Key.Ornament ? "ornament" : "voice to voice")} {g.Key.Placement}: written {g.Sum(p => p.Written)}, at its place in the piece {g.Sum(p => p.Sung)}; "
                        + string.Join(" ", g.Select(p => $"{p.Sung}/{p.Written}"))));
            Assert.All(pieces, p => Assert.True((p.Written > 0 || report is not null) && p.Sung >= p.Written, $"{p.Piece}: written {p.Written}, at its place in the piece {p.Sung}"));
        }
        finally { CounterpointPlanSettings.Current = planBefore; }
    }

    /// <summary>Ruling C204, thirty-seventh amendment (2027-01-01), his "raise the ceiling": where the sections with quavers have no more places
    /// for the user's figure, the other sections take it too. At a small number it stands in the sections with quavers alone.</summary>
    [Fact]
    public void WhereTheSectionsWithQuaversAreFull_TheFigureIsSungInTheOthersToo()
    {
        EnteredFigure fourQuavers = new("Four quavers", new[] { 2, 2, 2, 2 }, new[] { -1, 1, 1, 0 }), turn = Turn();
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var pieces = SideBySide.Compose(from figure in new[] { fourQuavers, turn } from number in new[] { 1, 12 } from seed in new[] { 1, 2 } select (Figure: figure, Ornament: figure == turn, Number: number, Seed: seed), p =>
            {
                var figure = p.Figure;
                IReadOnlyList<PacedSection> sections = Array.Empty<PacedSection>(); var written = new List<WrittenRun>();
                using var inForce = StyleLibrary.Current.Figures.ComposeWith(new[] { figure });
                using var values = StyleLibrary.Current.ComposeWithStoredValues(StyleLibrary.Gesualdo, new Dictionary<string, string>
                {
                    [Prefix + (p.Ornament ? "EnteredOrnamentsPerHundredCrotchets" : "EnteredVoiceToVoicePassagesPerHundredCrotchets")] = p.Number.ToString(),
                    [(p.Ornament ? Ornament : VoiceToVoice) + figure.Name] = "1",
                }, out int notRead);
                Assert.Equal(0, notRead);
                MultiVoiceComposer.ProbeSectionPaces = s => sections = s;
                MultiVoiceComposer.ProbeOrnaments = o => written.AddRange(o);
                MultiVoiceComposer.ProbeEnteredFigures = s => written.AddRange(s);
                try
                {
                    var agent = CounterpointStyleAgentDefinition.CreateNew("Full sections agent", new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) }) with
                    {
                        RealizationManner = "StyleApproximation", DissonanceMethodId = StyleSettingsPresets.For(StyleLibrary.Gesualdo)!.DissonanceMethodId, StyleLabel = StyleLibrary.Gesualdo, StyleYear = 1600,
                        UsesStylePresets = true, PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
                    };
                    var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(agent, p.Seed,
                        Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic), Commissioner: new GregorianCantusFirmusCommissioner(),
                        TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                    Assert.True(result.Success);
                    int others = written.Count(w => sections.First(s => w.Start < s.End).Pace != SectionPace.WithQuavers);
                    int sung = SungAtItsPlace(result.Piece!.Voices.Select(v => (IReadOnlyList<VoiceEvent>)v.Events).Append(result.Piece.CantusFirmus), figure);
                    return (Piece: p, Times: written.Select(w => w.Passing).Distinct().Count(), Written: written.Count, InOthers: others, Sung: sung);
                }
                finally { MultiVoiceComposer.ProbeSectionPaces = null; MultiVoiceComposer.ProbeOrnaments = null; MultiVoiceComposer.ProbeEnteredFigures = null; }
            });
            string told = string.Join("; ", pieces.Select(p => $"{p.Piece.Figure.Name}, {p.Piece.Number} asked, seed {p.Piece.Seed}: {p.Times} times, {p.Written} statements, {p.InOthers} outside the sections with quavers, {p.Sung} sung"));
            Assert.True(pieces.Where(p => p.Piece.Number == 1 && !p.Piece.Ornament).All(p => p.Written > 0 && p.InOthers == 0), told);
            Assert.True(pieces.Where(p => p.Piece.Number == 12).All(p => p.InOthers > 0 && p.Times > 8), told);
            Assert.True(pieces.All(p => p.Sung >= p.Written), told);
        }
        finally { CounterpointPlanSettings.Current = planBefore; }
    }

    /// <summary>A length no single note has, which the staff of the Figure window allows by a tie, is sung, and every note of the piece
    /// has a length that is written with one note.</summary>
    [Fact]
    public void AFigureWithATiedLength_IsSung_AndWrittenAsTiedNotes()
    {
        var library = StyleLibrary.Current;
        var agent = CounterpointStyleAgentDefinition.CreateNew("Tied figure agent", new List<TextureUnitEntry> { new("organum-a", 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 1) })
            with
        {
            StyleLabel = StyleLibrary.Palestrina, StyleYear = 1570, UsesStylePresets = true, RealizationManner = "StyleApproximation",
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };
        IReadOnlyList<WrittenRun>? ornaments = null;
        try
        {
            Assert.Null(library.Figures.Save(new EnteredFigure("Tied turn", new[] { 5, 1, 1, 1 }, new[] { -1, -1, 1, 1 })));
            Assert.Null(library.Change(StyleLibrary.Palestrina, Prefix + "EnteredOrnamentsPerHundredCrotchets", 8.0));
            Assert.Null(library.Change(StyleLibrary.Palestrina, Ornament + "Tied turn", 1.0));
            MultiVoiceComposer.ProbeOrnaments = o => ornaments = o;
            string notes = Compose(agent).Notes;
            Assert.NotEmpty(ornaments!);
            ulong semiquaver = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
            var lengths = notes.Split('\n').Select(n => ulong.Parse(n.Split(' ')[3])).ToList();
            Assert.Contains(semiquaver, lengths);
            Assert.All(lengths, l => Assert.Contains(l, new ulong[] { 1, 2, 3, 4, 6, 8, 12, 16, 24, 32 }.Select(k => k * semiquaver)));
        }
        finally
        {
            MultiVoiceComposer.ProbeOrnaments = null;
            library.RestoreDefaults(StyleLibrary.Palestrina);
            library.Figures.Delete("Tied turn");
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
