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
    /// The psalm-tone ending measurement (D294 fifty-fourth to fifty-sixth amendments).
    /// The folder test skips when the corpus folder is absent. Setting
    /// ZYLAFAUN_CONJUNCTIVE_CLOSURE_REPORT to a file path makes it write the rendered report there.
    /// </summary>
    public class ConjunctiveClosureMeasurementTests
    {
        private static CantusChantRecord Antiphon(string id, string modeMark, string volpiano, string text = "Dominus | euouae", string source = "S-1", string code = "G")
        {
            int mode = CantusModeMark.ModeOf(modeMark);
            bool transposed = CantusModeMark.IsTransposed(modeMark);
            return new CantusChantRecord(id, "CD", "", source, "001r", null, "Feast", "V", "A", "", modeMark, mode, transposed, "", code,
                text, text, "", volpiano, CantusChantDegrees.Compute(id, mode, transposed, "A", volpiano));
        }

        // Mode 8: final G (g), tenor C (k). An antiphon of 19 notes from G, then the
        // differentia C C B C A G — under a quarter of the record's 25 notes.
        private const string Mode8 = "1---g--h--k--h--g--h--g--h--k--h--g--h--g--h--k--h--g--h--g---4---k--k--j--k--h--g---3";

        [Fact]
        public void StartAfterLastSectionBar_IsTheFirstNoteAfterTheLastBar()
        {
            var r = Antiphon("a", "8", Mode8);
            Assert.Equal(19, ConjunctiveClosureMeasurementService.StartAfterLastSectionBar(r));
            Assert.Null(ConjunctiveClosureMeasurementService.StartAfterLastSectionBar(Antiphon("b", "8", "1---g--h--k--h--g---3")));
        }

        [Fact]
        public void Measure_TakesTheDifferentia_CountedFromTheTenorAndTheAntiphonsOpening()
        {
            var records = ImmutableArray.Create(
                Antiphon("a1", "8", Mode8, source: "S-1"),
                Antiphon("a2", "8", Mode8, source: "S-2", code: "G2"),
                Antiphon("short", "8", "1---g--h---4---k--j--h--g---3"),          // ending a quarter or more of its record: left out of the table
                Antiphon("notext", "8", Mode8, text: "Dominus"),
                Antiphon("nobar", "8", "1---g--h--k--h--g---3"),
                Antiphon("two", "8", "1---g--h--k--h--g---4---h--g---3"),
                Antiphon("trans", "8T", Mode8),
                Antiphon("nomode", "*", Mode8));

            var report = ConjunctiveClosureMeasurementService.Measure(new CantusChantCorpus("test", "CC", records));

            Assert.Equal(8, report.AntiphonsWithMelody);
            Assert.Equal(7, report.WithEuouaeText);
            Assert.Equal(1, report.ExcludedNoSectionBar);
            Assert.Equal(1, report.ExcludedUnderMinNotes);
            Assert.Equal(1, report.ExcludedTransposed);
            Assert.Equal(1, report.ExcludedModeUnknown);
            Assert.Equal(3, report.Units.Length);

            var u = report.Units.Single(x => x.Record.ChantId == "a1");
            Assert.Equal(new[] { 3, 3, 2, 3, 1, 0 }, u.Degrees);
            Assert.Equal(3, u.Tenor);
            Assert.Equal(0, u.AntiphonOpening);

            var row = report.Rows.Single(r => r.Scope == "mode 8");
            Assert.Equal("psalm-tone tenor", row.EntryAnchorName);
            Assert.Equal(0.0, row.EntryMedian); // every differentia here starts on the tenor C
            Assert.Equal(0.0, row.ExitMedian);  // and ends on G, the antiphon's opening note

            var table = report.Tables.Single(t => t.Mode == 8);
            Assert.Equal(1, table.EndingsLeftOutByQuarterRule);
            var ending = Assert.Single(table.Endings);
            Assert.Equal("3,3,2,3,1,0", ending.Ending);
            Assert.Equal(2, ending.Units);
            Assert.Equal(2, ending.Codes.Length);

            var markdown = ConjunctiveClosureMeasurementService.RenderMarkdown(report);
            Assert.Contains("## The ending tables", markdown);
        }

        [Fact]
        public void Measure_IsDeterministic_AndWritesTheReportWhenAsked()
        {
            var corpus = CantusDatabaseCorpusFolder.TryLoad();
            if (corpus == null) return; // the corpus folder is not on this machine

            var a = ConjunctiveClosureMeasurementService.Measure(corpus);
            string ma = ConjunctiveClosureMeasurementService.RenderMarkdown(a);
            Assert.Equal(ma, ConjunctiveClosureMeasurementService.RenderMarkdown(ConjunctiveClosureMeasurementService.Measure(corpus)));
            Assert.True(a.Units.Length > 7000);
            Assert.All(a.Tables, t => Assert.All(t.Endings, e => Assert.True(e.Notes <= ConjunctiveClosureMeasurementService.MaxStoredNotes)));

            var path = Environment.GetEnvironmentVariable("ZYLAFAUN_CONJUNCTIVE_CLOSURE_REPORT");
            if (!string.IsNullOrEmpty(path))
                File.WriteAllText(path, ma);
        }
    }
}
