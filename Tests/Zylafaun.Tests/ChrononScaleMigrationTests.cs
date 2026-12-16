using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Settings;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D458 third amendment (2026-11-06): files counted in the former whole note
    /// (1,961,990,553,600 chronons) are rescaled to today's (123,361,433,395,200) when they
    /// are read — the composition file by its schema version, the other stores by their
    /// file names — and are never rescaled twice.
    /// </summary>
    public class ChrononScaleMigrationTests : IDisposable
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Former = ChrononTime.FORMER_CHRONONS_PER_WHOLE_NOTE;

        private readonly string _dir = Path.Combine(Path.GetTempPath(), "ZylafaunScale_" + Guid.NewGuid().ToString("N"));

        public ChrononScaleMigrationTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try { Directory.Delete(_dir, recursive: true); } catch { }
        }

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
                dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        /// <summary>A composition saved 2026-11-01 at the former whole note, kept in the
        /// repository: a 4/4 excerpt of whole, dotted half, half and quarter notes.</summary>
        private static string FormerFixture => Path.Combine(RepoRoot(),
            "Tools", "PalestrinaCorpus", "Results", "CogencyExcerpts", "nom 01 Kyrie_42_b m17 R8.7.zycomp");

        private static IEnumerable<ZyNote> Notes(Composition c) =>
            c.Measures.SelectMany(m => m.ChannelBars).Where(b => b != null)
                .SelectMany(b => b.Events).OfType<ZyNote>();

        [Fact]
        public void AFormerCompositionFile_LoadsInTodaysChronons()
        {
            Assert.Contains("\"schemaVersion\": 1", File.ReadAllText(FormerFixture));
            var (composition, _) = CompositionFileService.Load(FormerFixture);

            var measures = composition.Measures.OrderBy(m => m.MeasureNumber).ToList();
            Assert.NotEmpty(measures);
            for (int i = 0; i < measures.Count; i++)
            {
                Assert.Equal(W, measures[i].Duration);
                if (i > 0) Assert.Equal(measures[i - 1].StartTime + W, measures[i].StartTime);
            }

            var allowed = new HashSet<ulong> { W, W * 3 / 4, W / 2, W / 4 };
            var notes = Notes(composition).ToList();
            Assert.NotEmpty(notes);
            foreach (var note in notes)
            {
                Assert.Contains(note.MetricChronons!.Value, allowed);
                Assert.Equal(0UL, note.StartTime % (W / 4));
            }
        }

        [Fact]
        public void AFormerCompositionFile_SavedAgain_IsTheCurrentVersion_AndIsNotRescaledTwice()
        {
            var (first, _) = CompositionFileService.Load(FormerFixture);
            string path = Path.Combine(_dir, "again.zycomp");
            CompositionFileService.Save(first, path);
            // 3 since D458 stage 1 (notated values); it counts in today's whole note as 2 did.
            Assert.Contains($"\"schemaVersion\": {CompositionMapper.CurrentSchemaVersion}", File.ReadAllText(path));

            var (second, _) = CompositionFileService.Load(path);
            var a = Notes(first).Select(n => (n.StartTime, n.MetricChronons)).ToList();
            var b = Notes(second).Select(n => (n.StartTime, n.MetricChronons)).ToList();
            Assert.Equal(a, b);
        }

        [Fact]
        public void TheStoreFileName_CarriesTodaysWholeNote()
        {
            string former = Path.Combine(_dir, "GlobalMelodyAssets.json");
            Assert.Equal(Path.Combine(_dir, "GlobalMelodyAssets.chronons-2026-11-06.json"),
                ChrononScaleMigration.CurrentScalePath(former));

            Assert.Null(ChrononScaleMigration.PathToRead(former, out _));
            File.WriteAllText(former, "[]");
            Assert.Equal(former, ChrononScaleMigration.PathToRead(former, out bool rescaleFormer));
            Assert.True(rescaleFormer);
            File.WriteAllText(ChrononScaleMigration.CurrentScalePath(former), "[]");
            Assert.Equal(ChrononScaleMigration.CurrentScalePath(former),
                ChrononScaleMigration.PathToRead(former, out bool rescaleCurrent));
            Assert.False(rescaleCurrent);
        }

        [Fact]
        public void TheLastComposition_FromTheFormerFile_IsRescaled_AndDiscardRemovesBoth()
        {
            var formerSnapshot = new LastCompositionSnapshot(
                "2026-11-01", "Agent", 7, null, false, "grammar-parser", "renaissance", new List<string>(), "",
                new List<RetainedVoice>
                {
                    new("Cantus", new List<RetainedVoiceEvent> { new((long)Former, (long)(Former / 4), 62) })
                });
            new LastCompositionStore(Path.Combine(_dir, "former")).Save(formerSnapshot);
            // That save went to today's name; put it under the former name, as an older build would have.
            string formerDir = Path.Combine(_dir, "former");
            File.Move(ChrononScaleMigration.CurrentScalePath(Path.Combine(formerDir, "LastComposition.json")),
                Path.Combine(formerDir, "LastComposition.json"));

            var store = new LastCompositionStore(formerDir);
            var loaded = store.Load()!;
            Assert.Equal((long)W, loaded.Voices[0].Events[0].Start);
            Assert.Equal((long)(W / 4), loaded.Voices[0].Events[0].Length);

            store.Save(loaded);
            Assert.Equal((long)W, store.Load()!.Voices[0].Events[0].Start);

            store.Discard("a test");
            Assert.Null(store.Load());
        }

        [Fact]
        public void TheChantRestLengthSetting_FromTheFormerName_IsRescaled_AndKeptForOlderBuilds()
        {
            string path = Path.Combine(_dir, "settings.json");
            ulong formerEighth = Former / 8;
            File.WriteAllText(path,
                "{ \"ChantRestLengthDefault\": { \"ChantUnit\": " + formerEighth * 4 + ", \"PhraseFinalCadence\": " + formerEighth * 2
                + ", \"PhraseMedialCadence\": " + formerEighth + ", \"PhraseSubordinate\": " + formerEighth + " } }");

            var settings = new SharedSettingsStore(path).Load();
            Assert.NotNull(settings.ChantRestLengthDefault);
            Assert.Equal(W / 2, settings.ChantRestLengthDefault!.ChantUnit);
            Assert.Equal(W / 4, settings.ChantRestLengthDefault.PhraseFinalCadence);
            // D468: the former "PhraseSubordinate" key is not read; the breath mark starts at a
            // sixteenth in today's scale.
            Assert.Equal(W / 16, settings.ChantRestLengthDefault.PhraseSubordinate);
            Assert.Equal(formerEighth * 4, settings.FormerChantRestLengthDefault!.ChantUnit);
        }
    }
}
