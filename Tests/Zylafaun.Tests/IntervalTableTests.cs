using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C149 and its amendments (2026-11-20): the interval table is a value
/// of the style, read by the style's dissonance method (the SimpleLookup or the
/// GrammarParser), which knows no interval by name. These tests pin the four
/// tables value for value against the four classes they replaced, the one name
/// each method and table has everywhere, and the table of every style.
/// </summary>
public class IntervalTableTests
{
    private const ConsonanceClass P = ConsonanceClass.PerfectConsonance;
    private const ConsonanceClass I = ConsonanceClass.ImperfectConsonance;
    private const ConsonanceClass D = ConsonanceClass.Dissonance;

    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static CandidateContext Ctx(int cf, int candidate) => new(
        CfPitch: cf, CandidatePitch: candidate,
        PrevCfPitch: null, PrevFreePitch: null,
        FreeIsUpper: true, IsFirst: false, IsLast: false, IsPenultimate: false,
        Mode: new ModeContext(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true));

    // ── The four tables, interval by interval ────────────────────────────────
    //                                              unis m2 M2 m3 M3 P4 tt P5 m6 M6 m7 M7
    public static IEnumerable<object[]> Tables() => new[]
    {
        new object[] { "renaissance", new[] { P, D, D, I, I, D, D, P, I, I, D, D } },
        new object[] { "medieval",    new[] { P, D, D, I, I, P, D, P, I, I, D, D } },
        new object[] { "franconian",  new[] { P, D, D, I, I, P, D, P, D, D, D, D } },
        new object[] { "enchiriadis", new[] { P, D, D, D, D, P, D, P, D, D, D, D } },
    };

    [Theory]
    [MemberData(nameof(Tables))]
    public void EachTable_SortsTheTwelveIntervalsAsItsClassDidBeforeTheRuling(string id, ConsonanceClass[] expected)
    {
        var table = IntervalTables.ById(id);
        Assert.NotNull(table);
        Assert.Equal(12, table!.ClassOfInterval.Count);
        for (int semitones = 0; semitones < 12; semitones++)
            Assert.Equal(expected[semitones], table.Classify(semitones));
    }

    [Fact]
    public void Classify_ReducesAnIntervalOfAnySizeToWithinTheOctave()
    {
        Assert.Equal(P, IntervalTables.Renaissance.Classify(12));   // octave
        Assert.Equal(P, IntervalTables.Renaissance.Classify(19));   // twelfth
        Assert.Equal(I, IntervalTables.Renaissance.Classify(16));   // tenth
        Assert.Equal(D, IntervalTables.Renaissance.Classify(17));   // eleventh
        Assert.Equal(P, IntervalTables.Medieval.Classify(17));      // eleventh, the fourth consonant
        Assert.Equal(I, IntervalTables.Renaissance.Classify(-3));   // a third counted downward
    }

    [Fact]
    public void Tables_AreFour_NamedUniquely_AndTheDefaultIsTheRenaissanceTable()
    {
        Assert.Equal(4, IntervalTables.All.Count);
        Assert.Equal(4, IntervalTables.All.Select(t => t.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(4, IntervalTables.All.Select(t => t.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.Same(IntervalTables.Renaissance, IntervalTables.Default);
        Assert.Null(IntervalTables.ById(null));
        Assert.Null(IntervalTables.ById("no-such-table"));
    }

    [Fact]
    public void ATable_NeedsTwelveEntries()
        => Assert.Throws<ArgumentException>(() => new IntervalTable("short", "Short", new[] { P, D, D }));

    // ── One name everywhere (his rule, 2026-11-20) ───────────────────────────

    [Fact]
    public void AMethodAndATable_HaveOneNameInTheCodeOnScreenAndInAFile()
    {
        // The name in a file is the name on screen in lower case with a hyphen:
        // no second, hidden name stands behind either.
        Assert.Equal("simple-lookup", SimpleLookup.Id);
        Assert.Equal("grammar-parser", GrammarParser.Id);
        Assert.Equal("experimental", ExperimentalDissonanceMethod.Id);
        Assert.Equal(new[] { "SimpleLookup", "GrammarParser", "Experimental" },
            DissonanceMethods.All.Select(m => m.Name).ToArray());
        Assert.Equal(new[] { "simple-lookup", "grammar-parser", "experimental" },
            DissonanceMethods.All.Select(m => m.MethodId).ToArray());
        Assert.Equal(new[] { "Renaissance", "Medieval", "Franconian", "Enchiriadis" },
            IntervalTables.All.Select(t => t.Name).ToArray());
        Assert.Equal(new[] { "renaissance", "medieval", "franconian", "enchiriadis" },
            IntervalTables.All.Select(t => t.Id).ToArray());
    }

    [Theory]
    [InlineData("simple-lookup", "renaissance", typeof(SimpleLookup), "renaissance")]
    [InlineData("simple-lookup", "medieval", typeof(SimpleLookup), "medieval")]
    [InlineData("grammar-parser", "renaissance", typeof(GrammarParser), "renaissance")]
    [InlineData("grammar-parser", "medieval", typeof(GrammarParser), "medieval")]
    [InlineData("grammar-parser", "franconian", typeof(GrammarParser), "franconian")]
    [InlineData("grammar-parser", "enchiriadis", typeof(GrammarParser), "enchiriadis")]
    [InlineData("experimental", "franconian", typeof(ExperimentalDissonanceMethod), "franconian")]
    // A name this build does not know, or none at all: the default method, the default table.
    [InlineData("a-method-from-a-newer-build", "renaissance", typeof(SimpleLookup), "renaissance")]
    [InlineData("grammar-parser", "a-table-from-a-newer-build", typeof(GrammarParser), "renaissance")]
    [InlineData(null, null, typeof(SimpleLookup), "renaissance")]
    // The names files held before the ruling are not names any more: no mapping stands behind them.
    [InlineData("treatment-grammar", "renaissance", typeof(SimpleLookup), "renaissance")]
    [InlineData("treatment-grammar-medieval", null, typeof(SimpleLookup), "renaissance")]
    [InlineData("species-table", null, typeof(SimpleLookup), "renaissance")]
    public void AMethodNameAndATableName_GiveThatMethodReadingThatTable(
        string? methodId, string? tableId, Type expectedMethod, string expectedTable)
    {
        var method = DissonanceMethods.Resolve(methodId, tableId);
        Assert.IsType(expectedMethod, method);
        IntervalTable read = method switch
        {
            SimpleLookup s => s.Table,
            GrammarParser g => g.Table,
            ExperimentalDissonanceMethod e => e.Table,
            _ => throw new InvalidOperationException("a method this test does not know"),
        };
        Assert.Equal(expectedTable, read.Id);
    }

    [Fact]
    public void ById_KnowsTodaysNamesOnly()
    {
        Assert.IsType<SimpleLookup>(DissonanceMethods.ById("simple-lookup"));
        Assert.IsType<GrammarParser>(DissonanceMethods.ById("grammar-parser"));
        Assert.Null(DissonanceMethods.ById("treatment-grammar"));
        Assert.Null(DissonanceMethods.ById("species-table"));
        Assert.Null(DissonanceMethods.ById(null));
    }

    // ── Either method reads whichever table the style names ──────────────────

    [Fact]
    public void TheSimpleLookup_ReadsTheStylesTable()
    {
        var fourth = Ctx(cf: 62, candidate: 67);
        Assert.Equal(D, new SimpleLookup(IntervalTables.Renaissance).Classify(in fourth));
        Assert.Equal(P, new SimpleLookup(IntervalTables.Medieval).Classify(in fourth));

        var sixth = Ctx(cf: 62, candidate: 71);
        Assert.Equal(I, new SimpleLookup(IntervalTables.Medieval).Classify(in sixth));
        Assert.Equal(D, new SimpleLookup(IntervalTables.Franconian).Classify(in sixth));
        Assert.Equal(D, new SimpleLookup(IntervalTables.Enchiriadis).Classify(in sixth));
    }

    [Fact]
    public void TheGrammarParser_ReadsTheStylesTable()
    {
        var fourth = Ctx(cf: 62, candidate: 67);
        Assert.Equal(D, new GrammarParser(IntervalTables.Renaissance).Classify(in fourth));
        Assert.Equal(P, new GrammarParser(IntervalTables.Medieval).Classify(in fourth));
        Assert.Equal(D, new GrammarParser(IntervalTables.Renaissance).ClassifyVertical(5));
        Assert.Equal(P, new GrammarParser(IntervalTables.Franconian).ClassifyVertical(5));
    }

    // ── Every style names its method and its table ───────────────────────────

    [Theory]
    [InlineData("Drone (contended)", null, "enchiriadis")]
    [InlineData("Early organum", null, "enchiriadis")]
    [InlineData("Aquitanian polyphony", null, "medieval")]
    [InlineData("Notre Dame polyphony", null, "medieval")]
    [InlineData("Ars antiqua", null, "franconian")]
    [InlineData("Ars nova", null, "renaissance")]
    [InlineData("Trecento polyphony", null, "medieval")]
    [InlineData("Contenance angloise", null, "renaissance")]
    [InlineData("Burgundian (Du Fay)", null, "renaissance")]
    [InlineData("Franco-Flemish polyphony", 1470, "renaissance")]
    [InlineData("Franco-Flemish polyphony", 1500, "renaissance")]
    [InlineData("Franco-Flemish polyphony", 1540, "renaissance")]
    [InlineData("Palestrina", null, "renaissance")]
    [InlineData("Roman school", null, "renaissance")]
    public void EveryStyle_NamesTheGrammarParserAndItsOwnTable(string styleLabel, int? year, string expectedTable)
    {
        var preset = StyleSettingsPresets.For(styleLabel, year);
        Assert.NotNull(preset);
        Assert.Equal(GrammarParser.Id, preset!.DissonanceMethodId);
        Assert.Equal(expectedTable, preset.IntervalTableId);
        Assert.NotNull(IntervalTables.ById(preset.IntervalTableId));
    }

    // ── The agent and its file ───────────────────────────────────────────────

    [Fact]
    public void AnAgentFile_HoldsTheNamesTheCodeAndTheScreenUse()
    {
        var agent = CounterpointStyleAgentDefinition.CreateNew("a new agent", new List<TextureUnitEntry>()) with
        {
            DissonanceMethodId = GrammarParser.Id,
            IntervalTableId = IntervalTables.Franconian.Id,
        };
        string json = JsonSerializer.Serialize(CounterpointStyleAgentDto.FromDefinition(agent));
        Assert.Contains("\"DissonanceMethodId\":\"grammar-parser\"", json);
        Assert.Contains("\"IntervalTableId\":\"franconian\"", json);
        Assert.DoesNotContain("Judge", json);

        var back = JsonSerializer.Deserialize<CounterpointStyleAgentDto>(json)!.ToDefinition();
        Assert.Equal(GrammarParser.Id, back.DissonanceMethodId);
        Assert.Equal("franconian", back.IntervalTableId);
        Assert.Same(IntervalTables.Franconian,
            Assert.IsType<GrammarParser>(back.ResolveDissonanceMethod()).Table);
    }

    [Fact]
    public void ANewAgent_ReadsTheSimpleLookupAndTheRenaissanceTable()
    {
        var agent = CounterpointStyleAgentDefinition.CreateNew("fresh", new List<TextureUnitEntry>());
        Assert.Equal(SimpleLookup.Id, agent.DissonanceMethodId);
        Assert.Equal(IntervalTables.Renaissance.Id, agent.IntervalTableId);
        Assert.Same(IntervalTables.Renaissance,
            Assert.IsType<SimpleLookup>(agent.ResolveDissonanceMethod()).Table);
    }

    [Fact]
    public void ATextureUnitMayNameItsOwnMethod_TheTableIsTheAgents()
    {
        var ownMethod = new TextureUnitEntry("cf-free-above-below", 1.0, DissonanceMethodId: SimpleLookup.Id);
        var inherits = new TextureUnitEntry("cf-free-above-below", 1.0);
        var agent = CounterpointStyleAgentDefinition.CreateNew("units", new List<TextureUnitEntry> { ownMethod, inherits }) with
        {
            DissonanceMethodId = GrammarParser.Id,
            IntervalTableId = IntervalTables.Medieval.Id,
        };
        Assert.Same(IntervalTables.Medieval,
            Assert.IsType<SimpleLookup>(agent.ResolveDissonanceMethodFor(ownMethod)).Table);
        Assert.Same(IntervalTables.Medieval,
            Assert.IsType<GrammarParser>(agent.ResolveDissonanceMethodFor(inherits)).Table);
    }
}
