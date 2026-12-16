using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.NoteRoles;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D529 first amendment: a closing word (Termination) is drawn from the corpus's closing
/// words of its mode and place that follow the note the word before ends on; one to three notes
/// as written, a longer word its note count and first note.</summary>
public class ClosingWordsByNoteBeforeTests
{
    private static readonly int[] FinalisMidiByMode = { 0, 62, 62, 64, 64, 65, 65, 67, 67 };

    private static readonly WalkerParameters Off = WalkerParameters.Default with
    {
        ClosingWords = new WalkerClosingWordParameters { NoteCountFromCorpus = true, DrawnByTheNoteBefore = false }
    };

    private static long WordsAt(int mode, bool last, int before) =>
        ClosingWordsByNoteBefore.Table.Where(l => l.Mode == mode && l.LastWordOfTheMelody == last && l.NoteBefore == before)
            .Sum(l => l.Words);

    /// <summary>Every closing (PhraseFinal) cell set of modes 1-8, each projected over
    /// <paramref name="seeds"/> seeds after a word ending on <paramref name="noteBefore"/>
    /// (null: the mode's reciting tone).</summary>
    private static List<ChantSchematic> ClosingWords(WalkerParameters parameters, bool endsUnit, int seeds, int? noteBefore = null)
    {
        var made = new List<ChantSchematic>();
        using var scope = WalkerParameters.BeginScope(parameters);
        foreach (var set in CellCatalogProvider.Default.Catalog)
        {
            if (set.Mode is < 1 or > 8 || set.Cells.IsDefaultOrEmpty || set.Function != CellFunction.PhraseFinal) continue;
            var contract = ModalContract.Get(set.Mode);
            var cell = set.Cells.First(c => !c.FinalRelative.IsDefaultOrEmpty);
            for (int seed = 0; seed < seeds; seed++)
            {
                var placement = CellPlacement.FromResolved(
                    new CellSlotRequest(set.Mode, set.Function, set.TargetRole), cell, set.Cells);
                var request = new ChantWordProjectionRequest(
                    SegmentKind: MelodicSegmentKind.Termination,
                    CadentialRole: CadentialEventRole.Terminatio,
                    InternalCadentialKind: InternalCadentialKind.Unspecified,
                    Texture: TextureState.SemiOrnate,
                    Hint: RealizationHint.Stochastic,
                    CentoReference: null,
                    Mode: set.Mode,
                    FinalisMidi: FinalisMidiByMode[set.Mode],
                    TargetDegreeCount: 0,
                    EndAnchorDegree: null,
                    FragmentPicker: null,
                    Rng: new Random(seed * 31 + set.Mode),
                    ObligationState: null,
                    FormulaMemory: null,
                    FormulaRoleId: null,
                    PreviousTailDegree: noteBefore ?? contract.TenorDegree,
                    NextWordOpeningHint: null,
                    InflectionPolicy: null,
                    PlannedCellPlacement: placement,
                    EndsUnit: endsUnit,
                    JoinFromCorpus: true);
                if (ChantWordProjectionEngine.Project(request) is { } schematic && !schematic.Degrees.IsDefaultOrEmpty)
                    made.Add(schematic);
            }
        }
        return made;
    }

    private static bool IsCorpusWord(ChantSchematic s) =>
        s.CentoReference is string r && r.StartsWith("corpus closing word", StringComparison.Ordinal);

    [Fact]
    public void The_table_is_well_formed()
    {
        var keys = new HashSet<(int, bool, int)>();
        long words = 0;
        foreach (var line in ClosingWordsByNoteBefore.Table)
        {
            Assert.InRange(line.Mode, 1, 8);
            Assert.True(keys.Add((line.Mode, line.LastWordOfTheMelody, line.NoteBefore)), $"line {line.Mode}/{line.LastWordOfTheMelody}/{line.NoteBefore} twice");
            Assert.NotEmpty(line.Entries);
            foreach (var e in line.Entries)
            {
                Assert.True(e.Count > 0);
                if (e.IsWritten)
                {
                    Assert.InRange(e.Notes.Length, 1, ClosingWordsByNoteBefore.MaxWrittenNotes);
                    Assert.Equal(0, e.Notes[^1]);
                    Assert.Equal(e.Notes.Length, e.NoteCount);
                    Assert.Equal(e.Notes[0], e.FirstNote);
                }
                else
                    Assert.InRange(e.NoteCount, ClosingWordsByNoteBefore.MaxWrittenNotes + 1, ClosingWordNoteCounts.MaxNotes);
                words += e.Count;
            }
        }
        Assert.Equal(24912, words); // 22,030 before D517's second amendment (2026-12-01); 22,563 before D295's first (2026-11-30)
    }

    [Fact]
    public void No_note_before_or_a_thin_line_draws_nothing()
    {
        Assert.Null(ClosingWordsByNoteBefore.Draw(1, false, null, new Random(1)));
        Assert.Null(ClosingWordsByNoteBefore.Draw(9, false, 0, new Random(1)));
        int thin = 0;
        for (int mode = 1; mode <= 8; mode++)
            for (int before = -6; before <= 10; before++)
                if (WordsAt(mode, false, before) + WordsAt(mode, true, before) < ClosingWordsByNoteBefore.MinWords)
                {
                    thin++;
                    Assert.Null(ClosingWordsByNoteBefore.Draw(mode, false, before, new Random(before + 50)));
                    Assert.Null(ClosingWordsByNoteBefore.Draw(mode, true, before, new Random(before + 50)));
                }
        Assert.True(thin > 0);
    }

    [Fact]
    public void A_thin_line_of_its_place_draws_from_both_places()
    {
        int seen = 0;
        foreach (var line in ClosingWordsByNoteBefore.Table)
        {
            long own = line.Words, other = WordsAt(line.Mode, !line.LastWordOfTheMelody, line.NoteBefore);
            if (own >= ClosingWordsByNoteBefore.MinWords || own + other < ClosingWordsByNoteBefore.MinWords) continue;
            seen++;
            var rng = new Random(line.Mode * 100 + line.NoteBefore);
            for (int i = 0; i < 50; i++)
                Assert.NotNull(ClosingWordsByNoteBefore.Draw(line.Mode, line.LastWordOfTheMelody, line.NoteBefore, rng));
        }
        Assert.True(seen > 0, "no line is thin in its own place and full with both");
    }

    [Fact]
    public void A_draw_follows_the_corpus_counts()
    {
        var line = ClosingWordsByNoteBefore.Table.OrderByDescending(l => l.Words).First();
        var top = line.Entries.OrderByDescending(e => e.Count).First();
        double expected = (double)top.Count / line.Words;
        var rng = new Random(7);
        int hits = 0;
        const int Draws = 20000;
        for (int i = 0; i < Draws; i++)
        {
            var d = ClosingWordsByNoteBefore.Draw(line.Mode, line.LastWordOfTheMelody, line.NoteBefore, rng)!.Value;
            bool same = top.IsWritten
                ? d.WrittenNotes is { } w && w.SequenceEqual(top.Notes)
                : d.WrittenNotes is null && d.NoteCount == top.NoteCount && d.FirstNote == top.FirstNote;
            if (same) hits++;
        }
        Assert.InRange((double)hits / Draws, expected - 0.02, expected + 0.02);
    }

    /// <summary>After a word ending a step above the final the corpus's closing word mostly
    /// begins on the final (the step down comes at the join); the cadence figure cut to fit
    /// mostly began a step above it. The corpus: inside the antiphon 43.6% of such closing words
    /// begin on the final, as its last word 67.3% (counted again for D295's first amendment,
    /// 2026-11-30, when a staff-line end stopped cutting words in two; before 46.9% and 68.6%).</summary>
    [Fact]
    public void After_a_step_above_the_final_the_closing_word_mostly_begins_on_the_final()
    {
        foreach (bool last in new[] { false, true })
        {
            var on = ClosingWords(WalkerParameters.Default, last, seeds: 80, noteBefore: 1);
            var off = ClosingWords(Off, last, seeds: 80, noteBefore: 1);
            double onFinal = on.Count(s => s.Degrees[0] == 0) / (double)on.Count;
            double offFinal = off.Count(s => s.Degrees[0] == 0) / (double)off.Count;
            Assert.True(onFinal > 0.40 && onFinal > offFinal + 0.15,
                $"{(last ? "last word" : "inside")}: begins on the final {onFinal:0.000} with the amendment, {offFinal:0.000} without");
        }
    }

    [Fact]
    public void A_written_closing_word_reads_as_a_corpus_closing_word()
    {
        var corpusWords = ClosingWords(WalkerParameters.Default, false, seeds: 40, noteBefore: 1).Where(IsCorpusWord).ToList();
        Assert.NotEmpty(corpusWords);
        foreach (var s in corpusWords)
        {
            Assert.InRange(s.Degrees.Length, 1, ClosingWordsByNoteBefore.MaxWrittenNotes);
            Assert.Equal(0, s.Degrees[^1]);
            Assert.Equal(ChantNoteOrigin.CorpusClosingWord, s.SupplyRoute);
            Assert.Equal(-1, s.CellRegionStart);
            Assert.True(s.NoteOrigins.IsDefaultOrEmpty);
        }
    }

    [Fact]
    public void At_zero_no_closing_word_is_drawn_by_the_note_before()
    {
        foreach (bool last in new[] { false, true })
            Assert.DoesNotContain(ClosingWords(Off, last, seeds: 40, noteBefore: 1), IsCorpusWord);
    }

    [Fact]
    public void Every_closing_word_ends_on_the_final_whatever_the_note_before()
    {
        foreach (int before in new[] { -2, -1, 0, 1, 2, 3, 4 })
            foreach (var s in ClosingWords(WalkerParameters.Default, before % 2 == 0, seeds: 15, noteBefore: before))
                Assert.True(s.Degrees[^1] == 0, $"mode {s.Mode} after {before}: [{string.Join(",", s.Degrees)}]");
    }

    /// <summary>The walk starts on the drawn first note when the join to it is allowed, and
    /// draws its join as usual when it is not (here a sixth, wider than the widest leap).</summary>
    [Fact]
    public void The_walk_starts_on_the_drawn_first_note_when_the_join_allows()
    {
        int started = 0, wide = 0;
        const int Seeds = 200;
        for (int seed = 0; seed < Seeds; seed++)
        {
            var allowed = StochasticWordGenerator.Generate(1, MelodicSegmentKind.Termination, TextureState.SemiOrnate,
                null, 4, new Random(seed), previousTailDegree: 2, joinFromCorpus: true, startDegree: 0);
            if (!allowed.IsDefaultOrEmpty && allowed[0] == 0) started++;
            var tooWide = StochasticWordGenerator.Generate(1, MelodicSegmentKind.Termination, TextureState.SemiOrnate,
                null, 4, new Random(seed), previousTailDegree: 0, joinFromCorpus: true, startDegree: 5);
            if (!tooWide.IsDefaultOrEmpty && tooWide[0] == 5) wide++;
        }
        Assert.True(started >= Seeds * 0.95, $"started on the drawn note {started} of {Seeds}");
        Assert.Equal(0, wide);
    }

    /// <summary>The shipped table is the corpus's, measured again from the Cantus Database folder
    /// (skipped when it is absent).</summary>
    [Fact]
    public void The_shipped_table_matches_the_corpus()
    {
        var corpus = CantusDatabaseCorpusFolder.TryLoad();
        if (corpus is null) return;
        var opt = WordMorphologyMeasurementOptions.Default;
        var segOptions = CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();
        var measured = new Dictionary<string, long>();
        foreach (var r in corpus.Records)
        {
            if (r.Genre != "A" || !r.HasMelody || !r.IsFullMelody() || r.HasMissingMusicMarker()
                || r.Mode is < 1 or > 8 || r.Transposed) continue;
            if (ConjunctiveClosureMeasurementService.WithoutEuouae(r) is not { } melody) continue;
            var degrees = melody.DegreesFromFinal;
            if (degrees.Length < 3 || degrees[^1] != 0) continue;
            var c = CorpusMorphemeKindClassifier.Classify(melody, opt, segOptions, cadenceTable);
            if (!c.PositionallyClassified) continue;
            var words = c.Units.Where(u => u.ChainPosition is null).OrderBy(u => u.NoteIndices[0]).ToList();
            for (int i = 1; i < words.Count; i++)
            {
                if (words[i].Kind != MelodicSegmentKind.Termination) continue;
                var d = words[i].NoteIndices.Select(n => degrees[n]).ToArray();
                if (d.Length > ClosingWordNoteCounts.MaxNotes) continue;
                int before = degrees[words[i - 1].NoteIndices[^1]];
                string word = d.Length <= ClosingWordsByNoteBefore.MaxWrittenNotes ? "W " + string.Join(" ", d) : $"N {d.Length} {d[0]}";
                string key = $"{r.Mode}|{i == words.Count - 1}|{before}|{word}";
                measured[key] = measured.GetValueOrDefault(key) + 1;
            }
        }
        var shipped = new Dictionary<string, long>();
        foreach (var line in ClosingWordsByNoteBefore.Table)
            foreach (var e in line.Entries)
            {
                string word = e.IsWritten ? "W " + string.Join(" ", e.Notes) : $"N {e.NoteCount} {e.FirstNote}";
                shipped[$"{line.Mode}|{line.LastWordOfTheMelody}|{line.NoteBefore}|{word}"] = e.Count;
            }
        var differ = measured.Keys.Union(shipped.Keys)
            .Where(k => measured.GetValueOrDefault(k) != shipped.GetValueOrDefault(k))
            .Take(20).Select(k => $"{k}: corpus {measured.GetValueOrDefault(k)}, shipped {shipped.GetValueOrDefault(k)}").ToList();
        Assert.True(differ.Count == 0, "differ:\n" + string.Join("\n", differ) + "\nMEASURED:\n" + AsSource(measured));
    }

    /// <summary>The measured table written as the source file writes it (D295 first amendment,
    /// 2026-11-30: the table is counted again whenever the corpus reading changes): lines by mode,
    /// "In" before "Last", note before ascending; in a line the longer words first by note count
    /// and first note, then the written words; notes ordered 0, 1, 2 ... then -1, -2 ...;
    /// wrapped at 100 columns.</summary>
    private static string AsSource(Dictionary<string, long> measured)
    {
        static (int, int) Key(int x) => (x < 0 ? 1 : 0, Math.Abs(x));
        static int CompareNotes(int[] a, int[] b)
        {
            for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
            {
                int c = Key(a[i]).CompareTo(Key(b[i]));
                if (c != 0) return c;
            }
            return a.Length.CompareTo(b.Length);
        }
        var lines = measured
            .Select(kv =>
            {
                var p = kv.Key.Split('|');
                var w = p[3].Split(' ');
                return (Mode: int.Parse(p[0]), Last: bool.Parse(p[1]), Before: int.Parse(p[2]),
                    Written: w[0] == "W", Notes: w[0] == "W" ? w.Skip(1).Select(int.Parse).ToArray() : [],
                    NoteCount: w[0] == "N" ? int.Parse(w[1]) : 0, First: w[0] == "N" ? int.Parse(w[2]) : 0, Count: kv.Value);
            })
            .GroupBy(e => (e.Mode, e.Last, e.Before))
            .OrderBy(g => g.Key.Mode).ThenBy(g => g.Key.Last).ThenBy(g => g.Key.Before);
        var sb = new System.Text.StringBuilder();
        foreach (var g in lines)
        {
            var entries = g.Where(e => !e.Written).OrderBy(e => e.NoteCount).ThenBy(e => Key(e.First))
                .Select(e => $"N({e.Count}, {e.NoteCount}, {e.First})").ToList();
            var written = g.Where(e => e.Written).ToList();
            written.Sort((a, b) => CompareNotes(a.Notes, b.Notes));
            entries.AddRange(written.Select(e => $"W({e.Count}, {string.Join(", ", e.Notes)})"));
            string line = $"        {(g.Key.Last ? "Last" : "In")}({g.Key.Mode}, {g.Key.Before}";
            for (int i = 0; i < entries.Count; i++)
            {
                string piece = ", " + entries[i] + (i == entries.Count - 1 ? ")," : "");
                if (line.Length + piece.Length > 100 && !line.EndsWith('(') )
                {
                    sb.AppendLine(line + ",");
                    line = "            " + piece[2..];
                }
                else line += piece;
            }
            sb.AppendLine(line);
        }
        return sb.ToString();
    }
}
