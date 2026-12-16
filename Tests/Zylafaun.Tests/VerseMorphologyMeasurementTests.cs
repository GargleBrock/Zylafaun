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
    /// The WideBody measurement over the Cantus Database corpus folder (D294
    /// forty-sixth and forty-seventh amendments). The folder test skips when the
    /// folder is absent. Setting ZYLAFAUN_VERSE_MORPHOLOGY_REPORT to a file path
    /// makes it write the rendered report there — the way the rows reach his review.
    /// </summary>
    public class VerseMorphologyMeasurementTests
    {
        private static CantusChantRecord Record(string id, string genre, string modeMark, string volpiano, string source = "S-1", int? sequence = null)
        {
            int mode = CantusModeMark.ModeOf(modeMark);
            bool transposed = CantusModeMark.IsTransposed(modeMark);
            return new CantusChantRecord(id, "CD", "", source, "001r", sequence, "Feast", "MI", genre, "", modeMark, mode, transposed, "", "",
                "", "", "", volpiano, CantusChantDegrees.Compute(id, mode, transposed, genre, volpiano));
        }

        [Fact]
        public void AlleluiaVerseRange_IsTheNotesAfterTheFirstSectionBar()
        {
            // respond: c d f e (4 notes) | verse: f e d c d (5 notes) | jubilus repeat: e f
            var al = Record("1", "Al", "5", "1---c--df--e---4---f--ed--c--d---4---e--f---3");
            Assert.Equal(11, al.DegreesFromFinal.Length);
            var range = VerseMorphologyMeasurementService.AlleluiaVerseRange(al);
            Assert.NotNull(range);
            Assert.Equal((4, 9), range!.Value);

            var respondOnly = Record("2", "Al", "5", "1---c--df--e---3");
            Assert.Null(VerseMorphologyMeasurementService.AlleluiaVerseRange(respondOnly));
        }

        [Fact]
        public void FindRespond_LooksBackInTheSameSourceOnly()
        {
            var records = ImmutableArray.Create(
                Record("a", "Gr", "5", "1---f--g--a---3", "S-1"),
                Record("b", "GrV", "5", "1---a--g--f---3", "S-1"),
                Record("c", "Of", "1", "1---d--f--e---3", "S-2"),
                Record("d", "OfV", "1", "1---f--e--d---3", "S-2"),
                Record("e", "TcV", "2", "1---d--f--e---3", "S-3"));

            Assert.Equal("a", VerseMorphologyMeasurementService.FindRespond(records, 1, "Gr")!.ChantId);
            Assert.Equal("c", VerseMorphologyMeasurementService.FindRespond(records, 3, "Of")!.ChantId);
            Assert.Null(VerseMorphologyMeasurementService.FindRespond(records, 4, "Tc"));
        }

        [Fact]
        public void Measure_BuildsUnitsExclusionsAndRows()
        {
            // Volpiano letters: d e f g = D E F G, h = A, j = B, k = C above them.
            string twentyFour = "1---f--g--h--g--f--g--h--k--h--g--f--e--f--g--h--g--f--e--d--e--f--g--h--f---3"; // 24 notes, mode 5, D to C
            var records = ImmutableArray.Create(
                Record("gr", "Gr", "5", "1---f--g--h--k--h--g--f---3", "S-1"),
                Record("grv", "GrV", "5", twentyFour, "S-1"),
                Record("short", "GrV", "5", "1---f--g--a---3", "S-1"),
                Record("gapped", "TcV", "2", "1---d--f--e--d--f--e--d--f--e--d---6------6---d--f--e--d--f--e--d--f--e--d---3", "S-1"),
                Record("unknown", "OfV", "*", twentyFour, "S-1"),
                Record("v", "V", "1S", "1---d--f--g--a--g--f--e--d--f--g--a--g--f--e--d--f--g--a--g--f--e--d--f---3", "S-1"),
                Record("alone", "Al", "7", "1---g--a--c--d--c--a--g---3", "S-1"),
                // a responsory in mode 1 and its formula verse (mark "r", no digit): the verse takes the responsory's mode
                Record("resp", "R", "1", "1---d--f--g--h--g--f--e--d--f--g--h--g--f--e--d--f--g--h--g--f--e--d--f--d---3", "S-1"),
                Record("vr", "V", "r", "1---h--h--h--h--g--h--h--h--h--h--g--f--h--h--h--h--h--h--g--h--g--f--e--f---3", "S-1"));

            var report = VerseMorphologyMeasurementService.Measure(new CantusChantCorpus("test", "CC", records));

            Assert.Equal(1, report.AlleluiasWithoutSectionBar);
            Assert.Contains(report.ExcludedUnderTwentyNotes, b => b.Label == "GrV" && b.Count == 1);
            Assert.Contains(report.ExcludedMissingMusic, b => b.Label == "TcV" && b.Count == 1);
            Assert.Contains(report.ExcludedModeUnknown, b => b.Label == "OfV" && b.Count == 1);
            Assert.Contains(report.UnitsByGenre, b => b.Label == "GrV" && b.Count == 1);

            var wide = report.Rows.Single(r => r.Kind == VerseMorphologyMeasurementService.WideBodyKind && r.Scope == "global");
            Assert.Equal(1, wide.UnitCount);
            Assert.Equal(24, wide.NotesMedian);
            Assert.Equal("final", wide.EntryAnchorName);
            Assert.Equal(0.0, wide.EntryMedian); // starts on the final F
            Assert.Equal(0.0, wide.ExitMedian);  // ends on F

            var wideExtras = report.Extras.Single(e => e.Kind == VerseMorphologyMeasurementService.WideBodyKind && e.Scope == "global");
            Assert.Equal(1, wideExtras.UnitsWithRespond);
            Assert.Equal(24, wideExtras.SyllablesMedian); // every syllable one note here
            Assert.Equal(1, wideExtras.NotesPerSyllableMax);
            // verse ambitus (D to C = 6) minus the respond's (F to C = 4) = 2: a third wider
            Assert.Equal(2, wideExtras.AmbitusMinusRespondMedian);
            Assert.Equal(1, wideExtras.UnitsAThirdOrMoreWider);

            var office = report.Rows.Single(r => r.Kind == VerseMorphologyMeasurementService.OfficeVerseKind && r.Scope == "special (S)");
            Assert.Equal(1, office.UnitCount);
            // the special verse by its own digit, the formula verse by its responsory's mode: two in mode 1
            Assert.Contains(report.Rows, r => r.Kind == VerseMorphologyMeasurementService.OfficeVerseKind && r.Scope == "mode 1" && r.UnitCount == 2);
            var formula = report.Rows.Single(r => r.Kind == VerseMorphologyMeasurementService.OfficeVerseKind && r.Scope == "formula (r)");
            Assert.Equal(1, formula.UnitCount);
            Assert.Equal(4.0, formula.EntryMedian); // the formula verse recites on A, the fourth above D
            Assert.Equal(2.0, formula.ExitMedian);  // and closes on F
            Assert.Contains(report.UnitsByGenre, b => b.Label == "V" && b.Count == 2);

            var markdown = VerseMorphologyMeasurementService.RenderMarkdown(report);
            Assert.Contains("## WideBody", markdown);
            Assert.Contains("## OfficeVerse", markdown);
        }

        [Fact]
        public void SyllableIndexPerNote_SplitsOnTwoDashesAndDivisionMarks()
        {
            // c | df | e || f | ed | c | d || e | f — nine syllables, eleven notes
            var idx = CantusMelodyParser.SyllableIndexPerNote("1---c--df--e---4---f--ed--c--d---4---e--f---3");
            Assert.Equal(new[] { 0, 1, 1, 2, 3, 4, 4, 5, 6, 7, 8 }, idx);

            // a flat sign between the dashes and its note does not break the syllable count
            Assert.Equal(new[] { 0, 1, 2, 2 }, CantusMelodyParser.SyllableIndexPerNote("1---d--f--ijh---3"));

            // neumes joined by one dash stay in one syllable: f g f j h g | h
            Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 1 }, CantusMelodyParser.SyllableIndexPerNote("fgf-jhg--h"));

            Assert.Empty(CantusMelodyParser.SyllableIndexPerNote(""));
        }

        [Fact]
        public void Measure_IsDeterministic_AndWritesTheReportWhenAsked()
        {
            var corpus = CantusDatabaseCorpusFolder.TryLoad();
            if (corpus == null) return; // the corpus folder is not on this machine

            var a = VerseMorphologyMeasurementService.Measure(corpus);
            var b = VerseMorphologyMeasurementService.Measure(corpus);
            string ma = VerseMorphologyMeasurementService.RenderMarkdown(a);
            string mb = VerseMorphologyMeasurementService.RenderMarkdown(b);
            Assert.Equal(ma, mb);

            Assert.Contains(a.UnitsByGenre, u => u.Label == "GrV" && u.Count > 100);
            Assert.Contains(a.UnitsByGenre, u => u.Label == "V" && u.Count > 5000);
            Assert.Contains(a.UnitsByGenre, u => u.Label == VerseMorphologyMeasurementService.AlleluiaVerseGenre && u.Count > 50);

            var path = Environment.GetEnvironmentVariable("ZYLAFAUN_VERSE_MORPHOLOGY_REPORT");
            if (!string.IsNullOrEmpty(path))
                File.WriteAllText(path, ma);
        }
    }
}
