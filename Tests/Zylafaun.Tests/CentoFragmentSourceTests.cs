using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class CentoFragmentSourceTests
    {
        [Fact]
        public void MarkdownCentoFragmentSource_Parses_Mode1_Incipit()
        {
            var md = @"
#### Mode 1 (Authentic)
| Code | Sequence | Functional Description |
| :--- | :--- | :--- |
| **I.1** | D-F-G-a | Primary Intonation |
| **M.1** | a-c-b-a | Mediant |
| **T.1** | a-G-F-E-D | Termination |
";

            var src = new MarkdownCentoFragmentSource(md);

            var inc = src.GetFragments(1, CantusFunctionalKind.Incipit).ToList();
            var med = src.GetFragments(1, CantusFunctionalKind.Mediation).ToList();
            var term = src.GetFragments(1, CantusFunctionalKind.Termination).ToList();

            Assert.NotEmpty(inc);
            Assert.NotEmpty(med);
            Assert.NotEmpty(term);

            Assert.Contains(inc, f => f.Label == "I.1" && f.Degrees.Length == 4);
        }

        [Fact]
        public void CentoFragmentPicker_Picks_ClosestLength()
        {
            var md = @"
#### Mode 1 (Authentic)
| Code | Sequence | Functional Description |
| :--- | :--- | :--- |
| **I.1** | D-F | Primary Intonation |
| **I.2** | D-F-G-a | Primary Intonation |
| **I.3** | D-F-G-a-c | Primary Intonation |
";

            var src = new MarkdownCentoFragmentSource(md);
            var picker = new CentoFragmentPicker(src);

            var f = picker.Pick(1, CantusFunctionalKind.Incipit, targetLength: 4, rng: new System.Random(1234));
            Assert.NotNull(f);
            Assert.True(f!.Degrees.Length >= 3 && f.Degrees.Length <= 5);
        }

        [Fact]
        public void CantusIndexCentoFragmentSource_PopulatesVolpianoMetricAndBackRef()
        {
            // Build a tiny in-memory corpus + functional index, then verify the
            // CantusIndexCentoFragmentSource produces a CentoFragment that:
            //   1) carries the Volpiano slice (eagerly produced at construction),
            //   2) has LeadingDashCounts length-aligned 1:1 with Degrees,
            //   3) carries the SourceMelodyId + SourcePitchRange back-reference,
            //   4) round-trips through VolpianoIndexMapService.Instance to the
            //      same character range used to slice Volpiano.
            const string raw = "1--def-gha--jkl";
            var pitches = CantusPitchExtractor.ExpandToPitchIndices(raw).ToImmutableArray();

            var melody = new CantusMelodyEntry(
                MelodyId: "test-001",
                Genre: "A",
                Mode: 1,
                Raw: raw,
                RelativeSteps: pitches);

            var corpus = new CantusMelodyCorpus(
                Source: "test",
                License: "test",
                Melodies: ImmutableArray.Create(melody));

            var pitchRange = new PitchIndexRange(3, 6); // covers g h a
            var item = new CantusFunctionalIndexItem(melody.MelodyId, pitchRange);
            var functionBucket = new CantusFunctionalIndexFunctionBucket(
                CantusFunctionalKind.Mediation,
                ImmutableArray.Create(item));
            var modeBucket = new CantusFunctionalIndexModeBucket(
                Mode: 1,
                Functions: ImmutableArray.Create(functionBucket));
            var index = new CantusFunctionalIndex(
                Source: "test",
                License: "test",
                Modes: ImmutableArray.Create(modeBucket));

            var source = new CantusIndexCentoFragmentSource(index, corpus);

            var fragment = source.GetFragments(1, CantusFunctionalKind.Mediation).Single();

            // (1) Volpiano slice present and matches the index-map-driven character range.
            var expectedCharRange = VolpianoIndexMapService.Instance.Convert(
                new CantusAnnotatedMelodyEntry(
                    melody.MelodyId, melody.Mode, melody.Raw, melody.RelativeSteps,
                    ImmutableArray<CantusFunctionalSegment>.Empty),
                pitchRange);
            var expectedVolpiano = raw.Substring(expectedCharRange.StartIndex, expectedCharRange.Length);
            Assert.Equal(expectedVolpiano, fragment.Volpiano);
            Assert.Equal("-gha", fragment.Volpiano); // sanity: leading dash run included

            // (2) Per-note metric data length-aligned with Degrees.
            Assert.Equal(fragment.Degrees.Length, fragment.LeadingDashCounts.Length);
            // First pitch of the slice ('g') is preceded by one dash; remaining are 0.
            Assert.Equal((byte)1, fragment.LeadingDashCounts[0]);
            Assert.Equal((byte)0, fragment.LeadingDashCounts[1]);
            Assert.Equal((byte)0, fragment.LeadingDashCounts[2]);

            // (3) Back-reference to source CantusAnnotatedMelodyEntry.
            Assert.Equal(melody.MelodyId, fragment.SourceMelodyId);
            Assert.Equal(pitchRange, fragment.SourcePitchRange);
        }
    }
}
