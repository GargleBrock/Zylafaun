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
    /// The Amen word kind's measurement (D294 sixty-seventh to sixty-ninth amendments)
    /// and the two ISS-247 remedies. The folder test skips when the corpus folder is
    /// absent. Setting ZYLAFAUN_AMEN_MORPHOLOGY_REPORT to a file path makes it write the
    /// rendered report there.
    /// </summary>
    public class AmenMorphologyMeasurementTests
    {
        private static CantusChantRecord Record(string id, string genre, string modeMark, string volpiano, string text, string source = "S-1")
        {
            int mode = CantusModeMark.ModeOf(modeMark);
            bool transposed = CantusModeMark.IsTransposed(modeMark);
            return new CantusChantRecord(id, "CD", "", source, "001r", null, "Feast", "V", genre, "", modeMark, mode, transposed, "", "",
                text, text, "", volpiano, CantusChantDegrees.Compute(id, mode, transposed, genre, volpiano));
        }

        [Fact]
        public void SourceBalancing_CollapsesRepeatsWithinAManuscript_ThenGivesEachManuscriptOneWeight()
        {
            var units = new[] { ("A", "x"), ("A", "x"), ("A", "y"), ("B", "x") };

            var both = SourceBalancing.Balance(units, u => u.Item1, u => u.Item2, collapseRepeatsWithinSource: true, weightBySource: true);
            Assert.Equal(3, both.Length);
            Assert.Equal(2, both[0].Repeats);            // A's two x count once
            Assert.Equal(0.5, both[0].Weight);           // A keeps x and y, each half of A's weight
            Assert.Equal(0.5, both[1].Weight);
            Assert.Equal(1.0, both[2].Weight);           // B's one Amen carries B's whole weight
            Assert.Equal(1.0, both.Where(b => b.Unit.Item1 == "A").Sum(b => b.Weight), 9);

            var collapseOnly = SourceBalancing.Balance(units, u => u.Item1, u => u.Item2, true, false);
            Assert.Equal(3, collapseOnly.Length);
            Assert.All(collapseOnly, b => Assert.Equal(1.0, b.Weight));

            var weightOnly = SourceBalancing.Balance(units, u => u.Item1, u => u.Item2, false, true);
            Assert.Equal(4, weightOnly.Length);
            Assert.Equal(1.0 / 3, weightOnly[0].Weight, 9);
            Assert.Equal(1.0, weightOnly[3].Weight);

            var neither = SourceBalancing.Balance(units, u => u.Item1, u => u.Item2, false, false);
            Assert.Equal(4, neither.Length);
            Assert.All(neither, b => Assert.Equal(1, b.Repeats));
        }

        [Fact]
        public void Measure_TakesTheClosingTwoSyllableAmenOfHymns_AndLeavesTheOthersOut()
        {
            // Mode 1, final D (Volpiano d). Eighteen one-note syllables, then the Amen "fe--ed": A on F E, men on E D.
            string body = "1---d--f--g--h--g--f--e--d--f--g--h--g--f--e--d--f--g--h";
            string hymn = body + "---fe--ed---3";                  // 22 notes, ends on D
            string oneSyllableEnd = body + "---fed---3";           // the last word one syllable
            string offFinal = body + "---fe--ef---3";              // ends on F, the third above the final
            var records = ImmutableArray.Create(
                Record("h1", "H", "1", hymn, "Deo patri sit gloria Amen", "S-1"),
                Record("h2", "H", "1", hymn, "Laus tibi Christe Amen", "S-1"),        // the same Amen again in S-1: collapsed
                Record("hv", "HV", "", hymn, "Per omnia secula Amen", "S-2"),         // no mode digit: no landing from the final
                Record("ant", "A", "1", hymn, "Dominus | ~Laudate | amen", "S-1"),    // the differentia's word: not this kind
                Record("one", "H", "1", oneSyllableEnd, "Gloria tibi Amen", "S-1"),
                Record("off", "H", "1", offFinal, "Gloria tibi Amen", "S-3"),
                Record("short", "H", "1", "1---d--f--e--fe--ed---3", "Amen", "S-1"),
                Record("noamen", "H", "1", hymn, "Gloria tibi Domine", "S-1"));

            var report = AmenMorphologyMeasurementService.Measure(new CantusChantCorpus("test", "CC", records));

            Assert.Contains(report.NotThisKindByGenre, b => b.Label == "A" && b.Count == 1);
            Assert.Equal(1, report.ExcludedLastWordNotTwoSyllables);
            Assert.Equal(1, report.ExcludedOffFinal);
            Assert.Equal(1, report.ExcludedUnderTwentyNotes);
            Assert.Equal(3, report.Units.Length);

            var first = report.Units[0];
            Assert.Equal(new[] { 2, 1, 1, 0 }, first.FromLanding);
            Assert.Equal(0, first.LandingFromFinal);
            Assert.Equal(2, first.NotesOnA);
            Assert.Equal(2, first.NotesOnMen);
            Assert.Null(report.Units.Single(x => x.Record.ChantId == "hv").LandingFromFinal);

            // Balanced: S-1's two identical Amens count once, and S-1 and S-2 weigh the same.
            Assert.Equal(2, report.Balanced.Units);
            Assert.Equal(3, report.Unweighted.Units);
            var s1 = report.Sources.Single(s => s.Source == "S-1");
            Assert.Equal(2, s1.Units);
            Assert.Equal(1, s1.Kept);
            Assert.Equal(0.5, s1.BalancedShare, 9);
            Assert.Equal(2.0 / 3, s1.UnweightedShare, 9);

            Assert.Equal("1,0", report.Balanced.LastTwo.Single().Figure);
            Assert.Equal(1.0, report.Balanced.LastTwo.Single().Share, 9);

            var markdown = AmenMorphologyMeasurementService.RenderMarkdown(report);
            Assert.Contains("## Manuscripts", markdown);
            Assert.Contains("[2,1,1,0]", markdown);
        }

        [Fact]
        public void WordIndexPerNote_SplitsOnThreeDashesAndDivisionMarks()
        {
            // c | df e || f ed c d || e f — three words: c d f e / f e d c d / e f
            // (the 7, a staff-line end, splits here only by the dashes around it: D295 first
            // amendment, StaffLineEndTests)
            var idx = CantusMelodyParser.WordIndexPerNote("1---c--df--e---4---f--ed--c--d---7--e--f---3");
            Assert.Equal(new[] { 0, 0, 0, 0, 1, 1, 1, 1, 1, 2, 2 }, idx);
            Assert.Empty(CantusMelodyParser.WordIndexPerNote(""));
        }

        [Fact]
        public void Measure_ListsNoWholeAmenOverTwelveNotes()
        {
            string body = "1---d--f--g--h--g--f--e--d--f--g--h--g--f--e--d--f--g--h";
            string longAmen = body + "---fefgfgfgfgfe--ed---3"; // A of 12 notes, men of 2: 14 notes
            var records = ImmutableArray.Create(Record("l", "H", "1", longAmen, "Amen"));
            var report = AmenMorphologyMeasurementService.Measure(new CantusChantCorpus("test", "CC", records));

            Assert.Single(report.Units);
            Assert.Empty(report.Balanced.WholeAmens);
            Assert.Equal(1.0, report.Balanced.ShareOverListedNotes, 9);
        }

        [Fact]
        public void Measure_IsDeterministic_AndWritesTheReportWhenAsked()
        {
            var corpus = CantusDatabaseCorpusFolder.TryLoad();
            if (corpus == null) return; // the corpus folder is not on this machine

            var a = AmenMorphologyMeasurementService.Measure(corpus);
            var b = AmenMorphologyMeasurementService.Measure(corpus);
            string ma = AmenMorphologyMeasurementService.RenderMarkdown(a);
            Assert.Equal(ma, AmenMorphologyMeasurementService.RenderMarkdown(b));

            Assert.True(a.Units.Length > 30);
            // Balanced, every manuscript carries the same share.
            double each = 1.0 / a.Sources.Length;
            Assert.All(a.Sources, s => Assert.Equal(each, s.BalancedShare, 9));

            var path = Environment.GetEnvironmentVariable("ZYLAFAUN_AMEN_MORPHOLOGY_REPORT");
            if (!string.IsNullOrEmpty(path))
                File.WriteAllText(path, ma);
        }
    }
}
