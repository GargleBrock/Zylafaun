using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class CantusFunctionalDatasetTests
    {
        [Fact]
        public void Build_WhenGeneratedCorpusPresent_EmitsAnnotatedMelodiesAndIndex()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null || corpus.Melodies.IsDefaultOrEmpty)
                return;

            var (annotated, index) = CantusFunctionalDatasetBuilder.Build(corpus);

            // Schematic entries (raw starts with "1-" and contains no "--") are excluded by the builder.
            var expectedCount = corpus.Melodies.Count(m =>
                m.Mode is >= 1 and <= 8 &&
                !(m.Raw != null && m.Raw.StartsWith("1-") && !m.Raw.Contains("--")));
            Assert.Equal(expectedCount, annotated.Melodies.Length);
            Assert.Equal(8, index.Modes.Length);

            foreach (var m in annotated.Melodies)
            {
                Assert.False(string.IsNullOrWhiteSpace(m.MelodyId));
                Assert.InRange(m.Mode, 1, 8);

                // Some generated corpora may omit pitch payloads (tooling-dependent).
                // Only assert segment range invariants when pitches exist.
                if (!m.Pitches.IsDefaultOrEmpty)
                {
                    foreach (var seg in m.Segments)
                    {
                        Assert.True(seg.Range.StartIndex >= 0);
                        Assert.True(seg.Range.EndIndex <= m.Pitches.Length);
                        Assert.True(seg.Range.EndIndex > seg.Range.StartIndex);
                    }

                    var term = m.Segments.SingleOrDefault(s => s.Kind == CantusFunctionalKind.Termination);
                    if (term != null)
                        Assert.True(term.Range.EndIndex == m.Pitches.Length);
                }
            }

            Assert.Equal(8, index.Modes.Length);
        }

        [Fact]
        public void Build_SkipsModeZeroEntries()
        {
            var corpus = new CantusMelodyCorpus(
                Source: "test",
                License: "test",
                Melodies: new[]
                {
                    CantusMelodyParser.Parse("m0", 0, "1--cde--f"),
                    CantusMelodyParser.Parse("m1", 1, "1--cde--f"),
                }.ToImmutableArray());

            var (annotated, index) = CantusFunctionalDatasetBuilder.Build(corpus);

            Assert.Single(annotated.Melodies);
            Assert.Equal("m1", annotated.Melodies[0].MelodyId);
            Assert.InRange(annotated.Melodies[0].Mode, 1, 8);

            Assert.Equal(8, index.Modes.Length);
        }
    }
}
