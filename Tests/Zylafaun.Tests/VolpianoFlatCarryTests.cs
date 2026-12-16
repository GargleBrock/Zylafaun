using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    /// <summary>
    /// ISS-188 Steps B and C (2026-08-25): the flat sign carried through the
    /// corpus parser. Since D575 (2026-12-12) a flat character flats every following
    /// B at its own octave up to the end of its staff line (the digit 7); the
    /// word-scope rule he confirmed in August (up to the next word boundary, a dash
    /// run ≥ 3) is kept as a named reach. Includes the full-corpus reparse guard proving the walk
    /// refactor emits exactly the notes the shipped degree arrays hold.
    /// </summary>
    public class VolpianoFlatCarryTests
    {
        // ── the rule, on hand-checked strings ────────────────────────────────

        [Fact]
        public void Flat_GovernsToTheEndOfTheStaffLine_ThenExpires()
        {
            // D575 (2026-12-12): j (flat), j (same word → flat), j (a later word on the same
            // staff line → flat), then the line ends (7) and the next j is not.
            var flats = CantusMelodyParser.FlattedNoteIndices("1--ij--j---j---7---j");
            Assert.Equal(new[] { 0, 1, 2 }, flats);
            // With no staff-line end after the sign it reaches the melody's end.
            Assert.Equal(new[] { 0, 1, 2 }, CantusMelodyParser.FlattedNoteIndices("1--ij--j---j"));
            // A bar line (3, 4) ends a word, not the sign's reach.
            Assert.Equal(new[] { 0, 1 }, CantusMelodyParser.FlattedNoteIndices("1--ij---3---j"));
        }

        [Fact]
        public void WordReach_TheRuleBefore_GovernsToTheEndOfTheWord()
        {
            // The rule of 2026-08-25, kept as a named reach for comparison:
            // j (flat), j (still the same word → flat), j (new word → not).
            var flats = CantusMelodyParser.FlattedNoteIndices("1--ij--j---j", CantusMelodyParser.FlatSignReach.Word);
            Assert.Equal(new[] { 0, 1 }, flats);
            Assert.Equal(CantusMelodyParser.FlatSignReach.StaffLine, CantusMelodyParser.FlatReach);
        }

        [Fact]
        public void Flat_GovernsOnlyItsOwnOctave()
        {
            // 'y' flats b (index 0 in emission), never j (index 1).
            var flats = CantusMelodyParser.FlattedNoteIndices("1--yb--j");
            Assert.Equal(new[] { 0 }, flats);

            // 'i' flats j, never b.
            var flatsJ = CantusMelodyParser.FlattedNoteIndices("1--ij--b");
            Assert.Equal(new[] { 0 }, flatsJ);
        }

        [Fact]
        public void Flat_GovernsTheLiquescentForm()
        {
            var flats = CantusMelodyParser.FlattedNoteIndices("1--iJ");
            Assert.Equal(new[] { 0 }, flats);
        }

        [Fact]
        public void Flat_DoesNotTouchOtherLetters()
        {
            // i followed by non-B notes: nothing flatted until a j arrives.
            var flats = CantusMelodyParser.FlattedNoteIndices("1--ia--g--j");
            Assert.Equal(new[] { 2 }, flats);
        }

        [Fact]
        public void NaturalSign_CancelsItsFlatEarly()
        {
            // Defensive: no natural occurs in the corpus, but 'I' must disarm 'i'.
            var flats = CantusMelodyParser.FlattedNoteIndices("1--ij--Ij");
            Assert.Equal(new[] { 0 }, flats);
        }

        [Fact]
        public void RemarkedFlat_IsHarmlessRedundancy()
        {
            var flats = CantusMelodyParser.FlattedNoteIndices("1--ij--ij");
            Assert.Equal(new[] { 0, 1 }, flats);
        }

        [Fact]
        public void SignatureFlat_BesideTheClef_GovernsTheWholeMelody()
        {
            // "1i-" is a clef-signature flat: word boundaries do not clear it.
            var flats = CantusMelodyParser.FlattedNoteIndices("1i-j---j---g--j");
            Assert.Equal(new[] { 0, 1, 3 }, flats);

            // A natural (defensive) disarms the signature too.
            var cancelled = CantusMelodyParser.FlattedNoteIndices("1i-j--Ij");
            Assert.Equal(new[] { 0 }, cancelled);
        }

        [Fact]
        public void PunctuatedClefs_NoLongerEmptyTheMelody()
        {
            // The corpus's four odd clefs ("1i-", "1.--", "1..--") previously
            // parsed to ZERO notes (the digit cut saw the unstripped '1').
            var sig = CantusMelodyParser.Parse("test-1i", 1, "1i-cffg--gf");
            Assert.True(sig.RelativeSteps.Length > 0);

            var dotted = CantusMelodyParser.Parse("test-1dot", 1, "1.--g--h");
            Assert.Equal(2, dotted.RelativeSteps.Length);

            var doubleDotted = CantusMelodyParser.Parse("test-1dotdot", 3, "1..--efg");
            Assert.Equal(3, doubleDotted.RelativeSteps.Length);
        }

        // ── alignment and regression over the whole embedded corpus ──────────

        [Fact]
        public void Reparse_ReproducesEveryStoredDegreeArray()
        {
            // The walk refactor must emit exactly what the shipped corpus holds:
            // re-parsing every entry's Raw at its stored mode reproduces its
            // stored RelativeSteps byte-for-byte.
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null) return;

            int recovered = 0;
            foreach (var m in corpus.Melodies)
            {
                if (string.IsNullOrWhiteSpace(m.Raw)) continue;
                var reparsed = CantusMelodyParser.Parse(m.MelodyId, m.Mode, m.Raw, m.Genre);
                if (m.RelativeSteps.IsDefaultOrEmpty)
                {
                    // The widened clef strip RECOVERS melodies the old parser
                    // emptied (the four punctuated clefs); their stored snapshot
                    // stays empty until the corpus is regenerated.
                    if (!reparsed.RelativeSteps.IsDefaultOrEmpty) recovered++;
                    continue;
                }
                Assert.True(reparsed.RelativeSteps.SequenceEqual(m.RelativeSteps),
                    $"{m.MelodyId}: reparse emitted {reparsed.RelativeSteps.Length} degrees vs stored {m.RelativeSteps.Length}, or values differ");
            }
            Assert.InRange(recovered, 0, 10);
        }

        [Fact]
        public void FlatIndices_AlwaysAlignWithTheDegreeArray()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null) return;

            int entriesWithFlats = 0, flattedNotes = 0;
            foreach (var m in corpus.Melodies)
            {
                if (string.IsNullOrWhiteSpace(m.Raw)) continue;
                var flats = VolpianoFlatMapService.Instance.GetFlattedNoteIndices(m);
                if (flats.IsEmpty) continue;

                // Reference degrees from a FRESH parse: the widened clef strip
                // recovers melodies whose stored snapshot is still empty.
                var reference = CantusMelodyParser.Parse(m.MelodyId, m.Mode, m.Raw, m.Genre)
                    .RelativeSteps;

                entriesWithFlats++;
                flattedNotes += flats.Length;
                Assert.All(flats, i => Assert.InRange(i, 0, reference.Length - 1));
                // Every flagged note is a B at some octave: its pitch index maps
                // to volpiano b (1), j (8), or q (15).
                foreach (int i in flats)
                {
                    // RelativeSteps are offsets from the modal final; recover the
                    // absolute pitch index via the mode's final.
                    int finalIndex = m.Mode switch
                    {
                        1 or 2 => 3,
                        3 or 4 => 4,
                        5 or 6 => 5,
                        7 or 8 => 6,
                        _ => 3
                    };
                    int pitch = reference[i] + finalIndex;
                    Assert.True(pitch is 1 or 8 or 15,
                        $"{m.MelodyId}: flagged note {i} has pitch index {pitch}, not a B");
                }
            }

            // The corpus carries flats: roughly a tenth of entries. Loose bounds
            // so corpus growth does not break the test.
            Assert.InRange(entriesWithFlats, 100, corpus.Melodies.Length / 2);
            Assert.True(flattedNotes >= entriesWithFlats,
                "each flat-bearing entry flags at least one note");
        }

        [Fact]
        public void FlatMapService_CachesByMelodyId()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null) return;

            var withFlat = corpus.Melodies.First(m => !string.IsNullOrWhiteSpace(m.Raw)
                && CantusMelodyParser.FlattedNoteIndices(m.Raw).Length > 0);

            var first = VolpianoFlatMapService.Instance.GetFlattedNoteIndices(withFlat);
            var second = VolpianoFlatMapService.Instance.GetFlattedNoteIndices(withFlat);
            Assert.True(first.SequenceEqual(second));
            Assert.False(first.IsEmpty);
        }
    }
}
