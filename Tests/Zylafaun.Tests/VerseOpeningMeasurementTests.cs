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
    /// The HighOpening measurement (D294 fifty-seventh to fifty-ninth amendments). The
    /// folder test skips when the corpus folder is absent. Setting
    /// ZYLAFAUN_VERSE_OPENING_REPORT to a file path makes it write the rendered report there.
    /// </summary>
    public class VerseOpeningMeasurementTests
    {
        private static CantusChantRecord Record(string id, string genre, string modeMark, string volpiano, string source = "S-1")
        {
            int mode = CantusModeMark.ModeOf(modeMark);
            bool transposed = CantusModeMark.IsTransposed(modeMark);
            return new CantusChantRecord(id, "CD", "", source, "001r", null, "Feast", "MI", genre, "", modeMark, mode, transposed, "", "",
                "", "", "", volpiano, CantusChantDegrees.Compute(id, mode, transposed, genre, volpiano));
        }

        // Mode 1: final D (d), tenor A (h). A filler word without the tenor and a last word.
        private const string Filler = "---f--g--f--e--f--g--f--e--f--g--f--e---g--f--e--f--g--f---e--d---3"; // 20 notes

        [Fact]
        public void Measure_AppliesTheInitiumRuleToTheVerse()
        {
            var records = ImmutableArray.Create(
                Record("contact", "GrV", "1", "1---d--f---g--h--g" + Filler),        // through the word holding the first A
                Record("tenor", "GrV", "1", "1---d--f---h--h--h--g" + Filler),       // that word is a Tenor unit: stop before it
                Record("noaxis", "GrV", "1", "1---d--f---g--f" + Filler),            // never on A: the first word alone
                Record("alleluia", "Al", "1", "1---d--f--e--d---4---d--f---g--h--g" + Filler),
                Record("trans", "GrV", "1T", "1---d--f---g--h--g" + Filler),
                Record("nomode", "AlV", "*", "1---d--f---g--h--g" + Filler));

            var report = VerseOpeningMeasurementService.Measure(new CantusChantCorpus("test", "CC", records));

            Assert.Contains(report.UnitsByGenre, b => b.Label == "GrV" && b.Count == 3);
            Assert.Contains(report.UnitsByGenre, b => b.Label == VerseOpeningMeasurementService.AlleluiaVerseLabel && b.Count == 1);
            Assert.Contains(report.ExcludedTransposed, b => b.Label == "GrV" && b.Count == 1);
            Assert.Contains(report.ExcludedModeUnknown, b => b.Label == "AlV" && b.Count == 1);

            var contact = report.Units.Single(u => u.Record.ChantId == "contact");
            Assert.Equal(VerseOpeningEnd.AxisContact, contact.End);
            Assert.Equal(2, contact.Words);
            Assert.Equal(5, contact.NoteIndices.Length);

            var tenor = report.Units.Single(u => u.Record.ChantId == "tenor");
            Assert.Equal(VerseOpeningEnd.BeforeTenor, tenor.End);
            Assert.Equal(1, tenor.Words);

            var noaxis = report.Units.Single(u => u.Record.ChantId == "noaxis");
            Assert.Equal(VerseOpeningEnd.FirstWordNoAxis, noaxis.End);
            Assert.Equal(2, noaxis.NoteIndices.Length);

            // The Alleluia's verse begins after the section bar: its unit's first note is the
            // record's fifth note.
            var alleluia = report.Units.Single(u => u.Record.ChantId == "alleluia");
            Assert.Equal(4, alleluia.NoteIndices[0]);
            Assert.Equal(VerseOpeningEnd.AxisContact, alleluia.End);

            var global = report.Rows.Single(r => r.Scope == "global");
            Assert.Equal("final", global.EntryAnchorName);
            Assert.Equal(0.0, global.EntryMedian); // every verse begins on D

            // Every verse starts D F: [0,2,…]; three of four start D F G.
            var table = report.Figures.Single(f => f.Scope == "global");
            var top = Assert.Single(table.Recurring);
            Assert.Equal("0,2,3", top.Figure);
            Assert.Equal(3, top.Verses);
            Assert.False(report.Figures.Single(f => f.Scope == "mode 1").OwnTable); // 4 verses, under the floor

            var markdown = VerseOpeningMeasurementService.RenderMarkdown(report);
            Assert.Contains("## HighOpening", markdown);
        }

        [Fact]
        public void Measure_IsDeterministic_AndWritesTheReportWhenAsked()
        {
            var corpus = CantusDatabaseCorpusFolder.TryLoad();
            if (corpus == null) return; // the corpus folder is not on this machine

            var a = VerseOpeningMeasurementService.Measure(corpus);
            string ma = VerseOpeningMeasurementService.RenderMarkdown(a);
            Assert.Equal(ma, VerseOpeningMeasurementService.RenderMarkdown(VerseOpeningMeasurementService.Measure(corpus)));
            Assert.True(a.Units.Length > 150);

            var path = Environment.GetEnvironmentVariable("ZYLAFAUN_VERSE_OPENING_REPORT");
            if (!string.IsNullOrEmpty(path))
                File.WriteAllText(path, ma);
        }
    }
}
