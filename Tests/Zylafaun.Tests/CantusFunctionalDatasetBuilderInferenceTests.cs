using System;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class CantusFunctionalDatasetBuilderInferenceTests
    {
        private sealed class ConstantInference : ICantusModeInferenceService
        {
            private readonly CantusInferredMode? _result;

            public ConstantInference(CantusInferredMode? result) => _result = result;

            public CantusInferredMode? TryInferMode(string melodyId, string rawVolpiano) => _result;
        }

        [Fact]
        public void WriteToFiles_ReturnsInferenceStats()
        {
            var dir = Path.Combine(Path.GetTempPath(), "Zylafaun", "tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);

            var source = Path.Combine(dir, "melodies.json");
            var annotated = Path.Combine(dir, "melodies.annotated.json");
            var index = Path.Combine(dir, "melodies.functionalIndex.json");

            var corpus = new CantusMelodyCorpus(
                Source: "test",
                License: "test",
                Melodies: ImmutableArray.Create(
                    new CantusMelodyEntry("known", "", 1, "1--d--d--d--d--d--d--d", ImmutableArray<int>.Empty),
                    new CantusMelodyEntry("unknown", "", 0, "1--d--d--d--d--d--d--d", ImmutableArray<int>.Empty)));

            var json = System.Text.Json.JsonSerializer.Serialize(corpus, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(source, json, Encoding.UTF8);

            var infoBefore = new FileInfo(source);
            infoBefore.Refresh();
            var writeUtcBefore = infoBefore.LastWriteTimeUtc;
            var lengthBefore = infoBefore.Length;

            var stats = CantusFunctionalDatasetBuilder.WriteToFiles(
                source,
                annotated,
                index,
                modeInference: new ConstantInference(new CantusInferredMode(3, 1.0)),
                confidenceThreshold: 0.0);

            Assert.True(File.Exists(annotated));
            Assert.True(File.Exists(index));

            Assert.Equal(1, stats.ModeInference.ProcessedUnknownModes);
            Assert.Equal(1, stats.ModeInference.AssignedModes);

            var infoAfter = new FileInfo(source);
            infoAfter.Refresh();
            Assert.Equal(writeUtcBefore, infoAfter.LastWriteTimeUtc);
            Assert.Equal(lengthBefore, infoAfter.Length);
        }

        [Fact]
        public void WriteToFiles_DoesNotAssign_WhenBelowThreshold()
        {
            var dir = Path.Combine(Path.GetTempPath(), "Zylafaun", "tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);

            var source = Path.Combine(dir, "melodies.json");
            var annotated = Path.Combine(dir, "melodies.annotated.json");
            var index = Path.Combine(dir, "melodies.functionalIndex.json");

            var corpus = new CantusMelodyCorpus(
                Source: "test",
                License: "test",
                Melodies: ImmutableArray.Create(
                    new CantusMelodyEntry("unknown", "", 0, "1--d--d--d--d--d--d--d", ImmutableArray<int>.Empty)));

            File.WriteAllText(source, System.Text.Json.JsonSerializer.Serialize(corpus), Encoding.UTF8);

            var stats = CantusFunctionalDatasetBuilder.WriteToFiles(
                source,
                annotated,
                index,
                modeInference: new ConstantInference(new CantusInferredMode(3, 0.49)),
                confidenceThreshold: 0.50);

            Assert.Equal(1, stats.ModeInference.ProcessedUnknownModes);
            Assert.Equal(0, stats.ModeInference.AssignedModes);
        }
    }
}
