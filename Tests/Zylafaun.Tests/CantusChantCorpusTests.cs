using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The one record type of the chant corpus (D294 forty-fourth amendment), the Cantus
    /// Database folder that holds the verse corpus (forty-fifth), and its census. The
    /// folder tests skip when the folder is absent on this machine — the corpus is a
    /// development input, never in the repository.
    /// Setting ZYLAFAUN_VERSE_CORPUS_CENSUS to a file path makes the census test write
    /// the rendered markdown there (the way the census reaches his review).
    /// </summary>
    public class CantusChantCorpusTests
    {
        [Fact]
        public void SimpleCsv_ReadsQuotesCommasNewlinesAndBom()
        {
            string text = "﻿a,b,c\r\n1,\"two, with comma\",\"line\nbreak\"\r\n\"say \"\"hi\"\"\",,\r\n";
            var rows = SimpleCsv.Parse(text);
            Assert.Equal(3, rows.Count);
            Assert.Equal(new[] { "a", "b", "c" }, rows[0]);
            Assert.Equal(new[] { "1", "two, with comma", "line\nbreak" }, rows[1]);
            Assert.Equal(new[] { "say \"hi\"", "", "" }, rows[2]);
        }

        [Theory]
        [InlineData("1", 1, false, false, false)]
        [InlineData("8", 8, false, false, false)]
        [InlineData("2T", 2, true, false, false)]
        [InlineData("1S", 1, false, true, false)]
        [InlineData("r", 0, false, false, true)]
        [InlineData("*", 0, false, false, false)]
        [InlineData("?", 0, false, false, false)]
        [InlineData("4?", 4, false, false, false)]
        [InlineData("Gd", 0, false, false, false)]
        [InlineData("", 0, false, false, false)]
        public void ModeMark_ReadsDigitTransposedSpecialAndFormula(string mark, int mode, bool transposed, bool special, bool formula)
        {
            Assert.Equal(mode, CantusModeMark.ModeOf(mark));
            Assert.Equal(transposed, CantusModeMark.IsTransposed(mark));
            Assert.Equal(special, CantusModeMark.IsSpecialVerseMelody(mark));
            Assert.Equal(formula, CantusModeMark.IsFormula(mark));
        }

        [Fact]
        public void ModeMark_FinalLetterAndUncertainty()
        {
            Assert.True(CantusModeMark.IsFinalLetter("G"));
            Assert.True(CantusModeMark.IsFinalLetter("Da"));
            Assert.False(CantusModeMark.IsFinalLetter("r"));
            Assert.False(CantusModeMark.IsFinalLetter("1"));
            Assert.True(CantusModeMark.IsUncertain("4?"));
            Assert.True(CantusModeMark.NotationNotProvided("*"));
        }

        [Fact]
        public void FromCatalogueEntry_KeepsTheFiveFieldsAndEmptiesTheRest()
        {
            var entry = CantusMelodyParser.Parse("001216m1", 1, "d--d--f---d--dC---f--g---ffh--h---h---4", "A");
            var record = CantusChantRecord.FromCatalogueEntry(entry);

            Assert.Equal("001216m1", record.ChantId);
            Assert.Equal(CantusChantRecord.CantusIndexCatalogueCode, record.Database);
            Assert.Equal("A", record.Genre);
            Assert.Equal(1, record.Mode);
            Assert.Equal("1", record.ModeMark);
            Assert.False(record.Transposed);
            Assert.Equal(entry.Raw, record.Volpiano);
            Assert.Equal(entry.RelativeSteps, record.DegreesFromFinal);
            Assert.Equal("", record.Source);
            Assert.Equal("", record.Text);
            Assert.Null(record.Sequence);

            var back = record.ToCatalogueEntry();
            Assert.Equal(entry, back);
        }

        [Fact]
        public void ConvertedCatalogue_KeepsDuctusAndFullMelodyReadings()
        {
            var catalogue = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (catalogue == null) return;

            var corpus = CantusChantCorpus.FromCatalogue(catalogue);
            Assert.Equal(catalogue.Melodies.Length, corpus.Records.Length);
            foreach (var (entry, record) in catalogue.Melodies.Zip(corpus.Records))
            {
                Assert.Equal(entry.IsDuctus(), record.IsDuctus());
                Assert.Equal(entry.IsFullMelody(), record.IsFullMelody());
                Assert.Equal(entry.MelodyId, record.ChantId);
            }
        }

        [Fact]
        public void ReadSourceCsv_BuildsRecordsWithDegreesAndTransposedRebase()
        {
            string csv =
                "shelfmark,holding_institution,marginalia,folio,sequence,incipit,feast,service,genre,position,cantus_id,mode,finalis,differentia,differentiae_database,fulltext_standardized,fulltext_ms,syllabized_full_text,volpiano,image_link,melody_id,addendum,extra,node_id\r\n" +
                "CCl 1018,\"Klosterneuburg, Augustiner-Chorherrenstift - Bibliothek (A-KN)\",,002r,1,Vespere autem,Dom. Resurrectionis,V,A,M,005371,8,,,,Vespere autem sabbati,VESPERE autem,,1---g--h--k---g---4,,,,,292096\r\n" +
                "CCl 1018,\"Klosterneuburg, Augustiner-Chorherrenstift - Bibliothek (A-KN)\",,002r,2,Transposed one,Feast,M,GrV,,g00001,2T,,,,Text,,,1---h--k--l---h---4,,,,,292097\r\n" +
                "CCl 1018,\"Klosterneuburg, Augustiner-Chorherrenstift - Bibliothek (A-KN)\",,002v,,No melody,Feast,M,R,,006000,r,,,,Text,,,,,,,,292098\r\n";

            var records = CantusDatabaseCorpusFolder.ReadSourceCsv(csv, "A-KN CCl 1018").ToList();
            Assert.Equal(3, records.Count);

            var antiphon = records[0];
            Assert.Equal("292096", antiphon.ChantId);
            Assert.Equal("https://cantusdatabase.org/chant/292096", antiphon.ChantLink);
            Assert.Equal("A-KN CCl 1018", antiphon.Source);
            Assert.Equal("002r", antiphon.Folio);
            Assert.Equal(1, antiphon.Sequence);
            Assert.Equal("A", antiphon.Genre);
            Assert.Equal(8, antiphon.Mode);
            Assert.Equal("8", antiphon.ModeMark);
            Assert.Equal("005371", antiphon.CantusId);
            Assert.Equal("V", antiphon.Service);
            Assert.Equal("Dom. Resurrectionis", antiphon.Feast);
            // g h k g from the final G (mode 8): 0 1 3 0.
            Assert.Equal(new[] { 0, 1, 3, 0 }, antiphon.DegreesFromFinal);
            Assert.True(antiphon.IsFullMelody());

            var transposed = records[1];
            Assert.Equal(2, transposed.Mode);
            Assert.True(transposed.Transposed);
            Assert.Equal("GrV", transposed.Genre);
            // h k l h (A C D A; Volpiano skips i) re-based to the last note: 0 2 3 0.
            Assert.Equal(new[] { 0, 2, 3, 0 }, transposed.DegreesFromFinal);

            var silent = records[2];
            Assert.False(silent.HasMelody);
            Assert.Null(silent.Sequence);
            Assert.Equal("r", silent.ModeMark);
            Assert.Equal(0, silent.Mode);
            Assert.False(silent.IsDuctus());
        }

        [Fact]
        public void Markers_SectionBarAndMissingMusic()
        {
            var alleluia = new CantusChantRecord("1", "CD", "", "", "", null, "", "MI", "Al", "", "4", 4, false, "", "",
                "", "", "", "1---c--df--e---4---f--ef--d---3", ImmutableArray<int>.Empty);
            Assert.True(alleluia.HasInteriorSectionBar());
            Assert.False(alleluia.HasMissingMusicMarker());

            var gapped = new CantusChantRecord("2", "CD", "", "", "", null, "", "M", "R", "", "1", 1, false, "", "",
                "", "", "", "1---d--f--g---3---6------6---f--d---3", ImmutableArray<int>.Empty);
            Assert.True(gapped.HasMissingMusicMarker());
            Assert.False(gapped.HasInteriorSectionBar());

            var plain = new CantusChantRecord("3", "CD", "", "", "", null, "", "M", "V", "", "1", 1, false, "", "",
                "", "", "", "1---d--f--g---3---6------6---3", ImmutableArray<int>.Empty);
            Assert.False(plain.HasMissingMusicMarker());
        }

        [Fact]
        public void Percentile_NearestRank()
        {
            var sorted = new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
            Assert.Equal(2, CantusChantCorpusCensus.Percentile(sorted, 10));
            Assert.Equal(6, CantusChantCorpusCensus.Percentile(sorted, 50));
            Assert.Equal(9, CantusChantCorpusCensus.Percentile(sorted, 90));
            Assert.Equal(0, CantusChantCorpusCensus.Percentile(Array.Empty<int>(), 50));
        }

        [Fact]
        public void CorpusFolder_LoadsAndRendersTheCensusWhenPresent()
        {
            string folder = CantusDatabaseCorpusFolder.Resolve();
            var corpus = CantusDatabaseCorpusFolder.TryLoad(folder);
            if (corpus == null) return; // the folder is not on this machine

            var manifest = CantusDatabaseCorpusFolder.ReadManifest(folder);
            Assert.NotEmpty(manifest.Sources);
            Assert.True(corpus.Records.Length > manifest.Sources.Length);
            Assert.All(corpus.Records, r => Assert.Equal(CantusChantRecord.CantusDatabaseCode, r.Database));
            Assert.Contains(corpus.Records, r => r.Genre == "V" && r.HasMelody);
            Assert.Contains(corpus.Records, r => r.Genre == "R" && r.HasMelody);
            Assert.All(corpus.Records.Where(r => r.Transposed && r.HasMelody), r => Assert.Equal(0, r.DegreesFromFinal[^1]));

            var census = CantusChantCorpusCensus.Render(corpus, manifest, folder);
            Assert.Contains("## Sources", census);
            Assert.Contains("| V Responsory verse |", census);

            var path = Environment.GetEnvironmentVariable("ZYLAFAUN_VERSE_CORPUS_CENSUS");
            if (!string.IsNullOrEmpty(path))
                File.WriteAllText(path, census);
        }
    }
}
