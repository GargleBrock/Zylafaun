using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The two verse-closing kinds (D294 sixtieth to sixty-sixth amendments). The folder
    /// test skips when the corpus folder is absent. Setting ZYLAFAUN_VERSE_CLOSING_REPORT
    /// to a file path makes it write the rendered report there.
    /// </summary>
    public class VerseClosingMeasurementTests
    {
        private static CantusChantRecord Record(string id, string genre, string modeMark, string volpiano, string source = "S-1")
        {
            int mode = CantusModeMark.ModeOf(modeMark);
            bool transposed = CantusModeMark.IsTransposed(modeMark);
            return new CantusChantRecord(id, "CD", "", source, "001r", null, "Feast", "MI", genre, "", modeMark, mode, transposed, "", "",
                "", "", "", volpiano, CantusChantDegrees.Compute(id, mode, transposed, genre, volpiano));
        }

        // Volpiano: d e f g h j k = D E F G A B C. Eighteen notes as one word, then the last word.
        private const string Body = "1---d--f--g--h--g--f--e--d--f--g--h--g--f--e--d--f--g--h";

        [Fact]
        public void Measure_TakesTheLastWord_InTheTerminationFrame()
        {
            var records = ImmutableArray.Create(
                Record("grv", "GrV", "1", Body + "---g--fe--e--d---3"),            // mode 1 on D: last word G F E E D
                Record("open", "GrV", "1", Body + "---h--g--f---3"),                // ends on F, an open ending: kept
                Record("trans", "GrV", "1T", Body + "---g--fe--e--d---3"),          // transposed: shape rows only
                Record("tc", "Tc", "2", Body + "---f--e--d--e--e--d---3"),          // mode 2 on D
                Record("tcoff", "TcV", "8", Body + "---h--g--f---3"),               // mode 8 on G, ends on F: off the final, out
                Record("short", "GrV", "1", "1---d--f--e--d---3"),
                Record("nomode", "TcV", "*", Body + "---e--d---3"));

            var report = VerseClosingMeasurementService.Measure(new CantusChantCorpus("test", "CC", records));

            Assert.Contains(report.UnitsByGenre, b => b.Label == "GrV" && b.Count == 3);
            Assert.Contains(report.UnitsByGenre, b => b.Label == "Tc" && b.Count == 1);
            Assert.Contains(report.ExcludedOffFinal, b => b.Label == "TcV" && b.Count == 1);
            Assert.Contains(report.ExcludedUnderTwentyNotes, b => b.Label == "GrV" && b.Count == 1);
            Assert.Contains(report.ExcludedModeUnknown, b => b.Label == "TcV" && b.Count == 1);

            var grv = report.Units.Single(u => u.Record.ChantId == "grv");
            Assert.Equal(5, grv.LastWordIndices.Length);
            Assert.Equal(new[] { 1, 1, 0 }, grv.TailFromLanding(3)!.Value); // E E D from the landing D

            var soft = report.Rows.Single(r => r.Kind == VerseClosingMeasurementService.SoftDescentKind && r.Scope == "global");
            Assert.Equal(3, soft.UnitCount);
            Assert.Equal("own landing", soft.EntryAnchorName);
            Assert.Equal("final", soft.ExitAnchorName);
            // exits counted: grv (0) and open (2); the transposed verse's is not
            Assert.Equal(2, soft.ExitHistogram.Sum(b => b.Count));

            var tract = report.Rows.Single(r => r.Kind == VerseClosingMeasurementService.FinalisLandingKind && r.Scope == "global");
            Assert.Equal(1, tract.UnitCount);
            Assert.Equal(2.0, tract.EntryMedian); // the last word starts on F, a third above its landing D

            var markdown = VerseClosingMeasurementService.RenderMarkdown(report);
            Assert.Contains("## SoftDescentClosure", markdown);
            Assert.Contains("## FinalisLandingClosure", markdown);
        }

        [Fact]
        public void ClosingFigures_ListOnlyFiguresRecurringInThreeVerses()
        {
            var records = ImmutableArray.Create(
                Record("a", "GrV", "1", Body + "---g--fe--e--d---3", "S-1"),
                Record("b", "GrV", "1", Body + "---h--fe--e--d---3", "S-2"),
                Record("c", "GrV", "1", Body + "---f--e--e--d---3", "S-3"),
                Record("d", "GrV", "1", Body + "---f--e--f--d---3", "S-1"));

            var report = VerseClosingMeasurementService.Measure(new CantusChantCorpus("test", "CC", records));
            var table = report.Figures.Single(f => f.Kind == VerseClosingMeasurementService.SoftDescentKind && f.Scope == "global");

            Assert.Equal(3, table.FigureNotes);
            Assert.Equal(4, table.Verses);
            var only = Assert.Single(table.Recurring);
            Assert.Equal("1,1,0", only.Figure);
            Assert.Equal(3, only.Verses);
            Assert.Equal(3, only.Sources);
            Assert.Equal(3, table.VersesCovered);
        }

        [Fact]
        public void Measure_IsDeterministic_AndWritesTheReportWhenAsked()
        {
            var corpus = CantusDatabaseCorpusFolder.TryLoad();
            if (corpus == null) return; // the corpus folder is not on this machine

            var a = VerseClosingMeasurementService.Measure(corpus);
            string ma = VerseClosingMeasurementService.RenderMarkdown(a);
            Assert.Equal(ma, VerseClosingMeasurementService.RenderMarkdown(VerseClosingMeasurementService.Measure(corpus)));

            Assert.Contains(a.UnitsByGenre, u => u.Label == "GrV" && u.Count > 100);
            Assert.Contains(a.UnitsByGenre, u => u.Label == "TcV" && u.Count > 50);
            Assert.All(a.Units.Where(u => u.Kind == VerseClosingMeasurementService.FinalisLandingKind), u => Assert.Equal(0, u.Landing));

            var path = Environment.GetEnvironmentVariable("ZYLAFAUN_VERSE_CLOSING_REPORT");
            if (!string.IsNullOrEmpty(path))
                File.WriteAllText(path, ma);
        }
    }
}
