using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Analysis;
using Zylafaun.DataAnalytics.Generated.Cantus;

namespace Zylafaun.Tests;

public class VolpianoParserTests
{
    // ───────────────────────────────────────────────────────────────
    //  Pitch mapping (skip-i convention)
    // ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData('a', 0)]
    [InlineData('d', 3)]
    [InlineData('h', 7)]
    [InlineData('j', 8)]  // skips 'i'
    [InlineData('k', 9)]
    [InlineData('l', 10)]
    [InlineData('m', 11)]
    [InlineData('s', 17)]
    [InlineData('8', -2)]
    [InlineData('9', -1)]
    [InlineData('D', 3)]  // uppercase = same pitch (liquescent)
    [InlineData('K', 9)]
    public void MapPitch_ReturnsCorrectDiatonicIndex(char ch, int expected)
    {
        Assert.Equal(expected, VolpianoParser.MapPitch(ch));
    }

    [Theory]
    [InlineData('-')]
    [InlineData('.')]
    [InlineData(' ')]
    [InlineData('0')]
    [InlineData('1')]
    [InlineData('i')]  // 'i' is not a Volpiano pitch
    public void MapPitch_ReturnsNull_ForNonPitchChars(char ch)
    {
        Assert.Null(VolpianoParser.MapPitch(ch));
    }

    // ───────────────────────────────────────────────────────────────
    //  Ductus detection (corpus-side; "schematic" is reserved for ChantSchematic)
    // ───────────────────────────────────────────────────────────────

    [Fact]
    public void IsDuctus_TrueForDuctusFormat()
    {
        Assert.True(VolpianoParser.IsDuctus("1-k-j-h-k-j-g-h-j-k"));
    }

    [Fact]
    public void IsDuctus_FalseForFullVolpiano()
    {
        Assert.False(VolpianoParser.IsDuctus("d--d--f---d--dC---f--g---5"));
    }

    // ───────────────────────────────────────────────────────────────
    //  Ductus entry analysis
    // ───────────────────────────────────────────────────────────────

    [Fact]
    public void AnalyzeDuctus_ExtractsPitchesCorrectly()
    {
        // mmel006: "1-k-j-h-k-j-g-h-j-k"
        // Expected absolute pitches: k=9, j=8, h=7, k=9, j=8, g=6, h=7, j=8, k=9
        var entry = new CantusMelodyEntryDto(
            "mmel006", "Ky", 0,
            "1-k-j-h-k-j-g-h-j-k",
            ImmutableArray.Create<int>(6, 5, 4, 6, 5, 3, 4, 5, 6),
            null);

        var result = VolpianoParser.Analyze(entry);

        Assert.True(result.IsDuctus);
        Assert.Equal(9, result.AbsolutePitches.Length);
        Assert.Equal(new[] { 9, 8, 7, 9, 8, 6, 7, 8, 9 }, result.AbsolutePitches.ToArray());
        Assert.Equal(1.0, result.MeanSyllabicWeight);
        Assert.Equal(0, result.MelismaticSyllableCount);
        Assert.Equal(0.0, result.MelismaRatio);
        Assert.Equal(9, result.ModalFinal); // ends on 'k'
    }

    [Fact]
    public void AnalyzeDuctus_RelativeStepsMatchCorpus()
    {
        // The corpus RelativeSteps are absolute pitches offset from the modal final.
        // mmel006: mode 0 → final D (pitch 3). k=9, 9-3=6. Corpus[0]=6.
        var entry = new CantusMelodyEntryDto(
            "mmel006", "Ky", 0,
            "1-k-j-h-k-j-g-h-j-k",
            ImmutableArray.Create<int>(6, 5, 4, 6, 5, 3, 4, 5, 6),
            null);

        var result = VolpianoParser.Analyze(entry);
        int modalFinal = VolpianoParser.GetModalFinalPitch(entry.Mode);

        var computedRelative = result.AbsolutePitches
            .Select(p => p - modalFinal)
            .ToArray();

        Assert.Equal(entry.RelativeSteps.ToArray(), computedRelative);
    }

    // ───────────────────────────────────────────────────────────────
    //  Full Volpiano analysis — structural parsing
    // ───────────────────────────────────────────────────────────────

    [Fact]
    public void AnalyzeFullVolpiano_ExtractsPitchesAndRelativeStepsMatch()
    {
        // Use corpus entry "001508m1" — a relatively short, clean mode-1 antiphon.
        // Corpus RelativeSteps are absolute pitches offset from the modal final (D=3 for mode 1).
        var corpus = GeneratedCantusMelodyCorpus.Get();
        var entry = corpus.Melodies.First(m => m.MelodyId == "001508m1");

        var result = VolpianoParser.Analyze(entry);

        Assert.False(result.IsDuctus);
        Assert.True(result.AbsolutePitches.Length > 0);

        // Verify: absolutePitch - modalFinalPitch = corpus RelativeSteps
        int modalFinal = VolpianoParser.GetModalFinalPitch(entry.Mode);
        var computedRelative = result.AbsolutePitches
            .Select(p => p - modalFinal)
            .ToArray();

        Assert.Equal(entry.RelativeSteps.Length, computedRelative.Length);
        Assert.Equal(entry.RelativeSteps.ToArray(), computedRelative);
    }

    [Fact]
    public void AnalyzeFullVolpiano_DetectsPhrases()
    {
        // "001508m1" raw has multiple --- phrase boundaries.
        var corpus = GeneratedCantusMelodyCorpus.Get();
        var entry = corpus.Melodies.First(m => m.MelodyId == "001508m1");

        var result = VolpianoParser.Analyze(entry);

        Assert.True(result.Phrases.Length > 1, "Should detect multiple phrases");

        // Sum of phrase pitch counts should equal total pitches.
        int sumPhraseNotes = result.Phrases.Sum(p => p.PitchCount);
        Assert.Equal(result.AbsolutePitches.Length, sumPhraseNotes);
    }

    [Fact]
    public void AnalyzeFullVolpiano_DetectsMelismas()
    {
        // "001216m1" has melismatic passages (e.g., "ffh", "kl", "lm", "kj", "hg", "ghg").
        var corpus = GeneratedCantusMelodyCorpus.Get();
        var entry = corpus.Melodies.First(m => m.MelodyId == "001216m1");

        var result = VolpianoParser.Analyze(entry);

        Assert.True(result.MelismaticSyllableCount > 0, "Should detect melismatic syllables");
        Assert.True(result.MaxMelismaLength >= 2, "Should detect melismas of at least 2 notes");
        Assert.True(result.MelismaRatio > 0.0, "Melisma ratio should be positive");
    }

    [Fact]
    public void AnalyzeFullVolpiano_SyllabicWeightReasonable()
    {
        // Most chant is moderately melismatic; syllabic weight > 1.0 expected.
        var corpus = GeneratedCantusMelodyCorpus.Get();
        var entry = corpus.Melodies.First(m => m.MelodyId == "001216m1");

        var result = VolpianoParser.Analyze(entry);

        Assert.True(result.MeanSyllabicWeight >= 1.0, "Syllabic weight must be >= 1.0");
        Assert.True(result.TotalSyllables > 0, "Must have syllables");
    }

    [Fact]
    public void AnalyzeFullVolpiano_CadentialPitchesExtracted()
    {
        var corpus = GeneratedCantusMelodyCorpus.Get();
        var entry = corpus.Melodies.First(m => m.MelodyId == "001508m1");

        var result = VolpianoParser.Analyze(entry);

        Assert.True(result.PhraseFinalPitches.Length > 0, "Should extract phrase-final pitches");
        Assert.Equal(result.Phrases.Length, result.PhraseFinalPitches.Length);
    }

    [Fact]
    public void AnalyzeFullVolpiano_ModalFinalIsLastPitch()
    {
        var corpus = GeneratedCantusMelodyCorpus.Get();
        var entry = corpus.Melodies.First(m => m.MelodyId == "001508m1");

        var result = VolpianoParser.Analyze(entry);

        Assert.NotNull(result.ModalFinal);
        Assert.Equal(result.AbsolutePitches[^1], result.ModalFinal);
    }

    // ───────────────────────────────────────────────────────────────
    //  Full Volpiano — cross-validation against multiple corpus entries
    // ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("001216m1")]   // Mode 1, starts on d
    [InlineData("001232m1")]   // Mode 1, starts on c (offset diverges from first-pitch)
    [InlineData("001379m1")]   // Mode 1, starts on d
    [InlineData("001893m1")]   // Mode 1, starts on d
    [InlineData("002484m1")]   // Mode 1, starts on d
    [InlineData("001975m1")]   // Mode 1, starts on d
    [InlineData("001225m3")]   // Mode 3, final E — different modal final
    [InlineData("001232m3")]   // Mode 3, starts on e
    [InlineData("001511m7")]   // Mode 7, final G
    [InlineData("001379m8")]   // Mode 8, final G
    [InlineData("002049m8")]   // Mode 8
    public void AnalyzeFullVolpiano_RelativeStepsMatch_MultipleEntries(string melodyId)
    {
        var corpus = GeneratedCantusMelodyCorpus.Get();
        var entry = corpus.Melodies.First(m => m.MelodyId == melodyId);

        var result = VolpianoParser.Analyze(entry);
        int modalFinal = VolpianoParser.GetModalFinalPitch(entry.Mode);
        var computed = result.AbsolutePitches.Select(p => p - modalFinal).ToArray();

        Assert.Equal(entry.RelativeSteps.Length, computed.Length);
        Assert.Equal(entry.RelativeSteps.ToArray(), computed);
    }

    // ───────────────────────────────────────────────────────────────
    //  Corpus-wide analyzer
    // ───────────────────────────────────────────────────────────────

    [Fact]
    public void CorpusAnalyzer_ProcessesEntireCorpus()
    {
        var report = CorpusAnalyzer.AnalyzeCorpus();

        Assert.True(report.TotalEntries > 0);
        Assert.Equal(report.TotalEntries, report.FullVolpianoEntries + report.DuctusEntries);
        Assert.Equal(report.TotalEntries, report.Analyses.Length);

        Assert.True(report.FullVolpianoStats.MeanMelodyLength > 0);
        Assert.True(report.DuctusStats.MeanMelodyLength > 0);
    }

    [Fact]
    public void CorpusAnalyzer_ModeDistributionSumsToTotal()
    {
        var report = CorpusAnalyzer.AnalyzeCorpus();

        int fullModeSum = report.FullVolpianoStats.ModeDistribution.Sum();
        Assert.Equal(report.FullVolpianoEntries, fullModeSum);

        int ductusModeSum = report.DuctusStats.ModeDistribution.Sum();
        Assert.Equal(report.DuctusEntries, ductusModeSum);
    }

    // ───────────────────────────────────────────────────────────────
    //  ExtractChant — per-pitch scale degree nodes
    // ───────────────────────────────────────────────────────────────

    [Fact]
    public void ExtractChant_ReturnsNullForDuctus()
    {
        var entry = new CantusMelodyEntryDto(
            "mmel006", "Ky", 0,
            "1-k-j-h-k-j-g-h-j-k",
            ImmutableArray.Create<int>(6, 5, 4, 6, 5, 3, 4, 5, 6),
            null);

        Assert.Null(VolpianoParser.ExtractChant(entry));
    }

    [Fact]
    public void ExtractChant_ScaleDegreesMatchCorpusRelativeSteps()
    {
        // "001508m1": mode 1 (final D=3), starts on 'd'.
        // The corpus RelativeSteps are absolute pitches minus modal final,
        // which is exactly what ScaleDegree should be.
        var corpus = GeneratedCantusMelodyCorpus.Get();
        var entry = corpus.Melodies.First(m => m.MelodyId == "001508m1");

        var extract = VolpianoParser.ExtractChant(entry);

        Assert.NotNull(extract);
        Assert.Equal(entry.MelodyId, extract.MelodyId);
        Assert.Equal(3, extract.ModalFinalPitch); // D

        var scaleDegrees = extract.Nodes.Select(n => n.ScaleDegree).ToArray();
        Assert.Equal(entry.RelativeSteps.ToArray(), scaleDegrees);
    }

    [Theory]
    [InlineData("001232m1")]   // Mode 1, starts on c — first ScaleDegree = -1
    [InlineData("001225m3")]   // Mode 3, final E
    [InlineData("001379m8")]   // Mode 8, final G
    public void ExtractChant_ScaleDegreesMatchCorpus_MultiMode(string melodyId)
    {
        var corpus = GeneratedCantusMelodyCorpus.Get();
        var entry = corpus.Melodies.First(m => m.MelodyId == melodyId);

        var extract = VolpianoParser.ExtractChant(entry);
        Assert.NotNull(extract);

        var scaleDegrees = extract.Nodes.Select(n => n.ScaleDegree).ToArray();
        Assert.Equal(entry.RelativeSteps.ToArray(), scaleDegrees);
    }

    [Fact]
    public void ExtractChant_DetectsAccentLevelsCorrectly()
    {
        // "d-f--g---h----k"
        // d: Word accent (initial)
        // - : Smooth (next note f)
        // f : Smooth
        // -- : Syllabic (next note g)
        // g : Syllabic
        // --- : Word (next note h)
        // h : Word
        // ---- : Phrase (next note k)
        // k : Phrase

        // Mock an entry with Mode 1 (Final D=3).
        // d=3 (0), f=5 (2), g=6 (3), h=7 (4), k=9 (6)
        var entry = new CantusMelodyEntryDto(
            "test_accents", "Test", 1,
            "d-f--g---h----k",
            ImmutableArray<int>.Empty, // Analysis relies on RAW string
            null);

        var extract = VolpianoParser.ExtractChant(entry);
        Assert.NotNull(extract);
        var nodes = extract.Nodes;

        Assert.Equal(5, nodes.Length);

        // d (initial) -> Starts the piece, so Phrase accent
        Assert.Equal(ChantAccent.Phrase, nodes[0].Accent);

        // f (after -) -> spacer -> Smooth
        Assert.Equal(ChantAccent.Smooth, nodes[1].Accent);

        // g (after --) -> Syllabic boundary -> Syllabic
        Assert.Equal(ChantAccent.Syllabic, nodes[2].Accent);

        // h (after ---) -> Word boundary -> Word
        Assert.Equal(ChantAccent.Word, nodes[3].Accent);

        // k (after ----) -> Phrase boundary -> Phrase
        Assert.Equal(ChantAccent.Phrase, nodes[4].Accent);
    }

    [Fact]
    public void ExtractChant_DetectsCadencesAtPhraseBoundaries()
    {
        // Mode 1 (Final D=3).
        // d (3) is the Final.
        // a (7) is the Tenor (Confinal).
        // f (5) is Other.

        // Pattern:
        // d-- (2 dashes, WordBoundary, no cadence)
        // d--- (3 dashes, PhraseBoundary, should be Cadence.Final)
        // a---- (4 dashes, SectionBoundary, should be Cadence.Confinal)
        // f---- (4 dashes, SectionBoundary, should be Cadence.Other)

        var entry = new CantusMelodyEntryDto(
            "test_cadence", "Test", 1,
            "d--d---h----f----",
            ImmutableArray<int>.Empty,
            null);

        var extract = VolpianoParser.ExtractChant(entry);
        Assert.NotNull(extract);
        var nodes = extract.Nodes;

        Assert.Equal(4, nodes.Length);

        // d (followed by --)
        Assert.Equal(3, nodes[0].ScaleDegree + extract.ModalFinalPitch);
        Assert.Equal(CadenceType.None, nodes[0].Cadence); // 2 dashes = no cadence

        // d (followed by ---)
        Assert.Equal(3, nodes[1].ScaleDegree + extract.ModalFinalPitch);
        Assert.Equal(CadenceType.Final, nodes[1].Cadence); // 3 dashes = cadence

        // h (followed by ----) maps to 7 (A)
        Assert.Equal(7, nodes[2].ScaleDegree + extract.ModalFinalPitch);
        Assert.Equal(CadenceType.Confinal, nodes[2].Cadence); // 4 dashes = confinal cadence

        // f (followed by ----)
        Assert.Equal(5, nodes[3].ScaleDegree + extract.ModalFinalPitch);
        Assert.Equal(CadenceType.Other, nodes[3].Cadence); // 4 dashes = other cadence
    }

    [Fact]
    public void ExtractChant_DetectsPatternsAtWordBoundaries()
    {
        // "c--d--" -> Word boundary. Notes c(-1), d(0). Pattern {-1, 0}
        // This should trigger cadence detection if distance > 4.
        // We need padding to satisfy distance check.
        // "a-b-c-d-e-c--d--"
        // Notes: a(4), b(5), c(6), d(7), e(8) -> (relative to D... wait, let's use valid volpiano)
        // Mode 1 (D=final). c(-1), d(0).
        // Preface: "f--f--f--f--f--c--d--"
        // f(2), f(2), f(2), f(2), f(2) (5 notes). Index 4.
        // c(-1) index 5. d(0) index 6.
        // d ends with -- (Word boundary).
        // Pattern {-1, 0} matches c, d. 
        // Distance: lastCadence=-100. Current=6. 6 - (-100) > 4.

        var entry = new CantusMelodyEntryDto(
            "test_pattern", "Test", 1,
            "f--f--f--f--f--c--d--",
            ImmutableArray<int>.Empty,
            null);

        var extract = VolpianoParser.ExtractChant(entry);
        var nodes = extract.Nodes;

        Assert.Equal(7, nodes.Length);

        // Check last note (d)
        var lastNode = nodes.Last();
        Assert.Equal(0, lastNode.ScaleDegree); // D
        Assert.Equal(CadenceType.Final, lastNode.Cadence); // Should be Final due to pattern {-1, 0} at Word boundary
    }

    // ───────────────────────────────────────────────────────────────
    //  GetContentStart
    // ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("1--def", 3)]
    [InlineData("1-def", 2)]
    [InlineData("def", 0)]
    [InlineData("", 0)]
    [InlineData("  1--def", 5)]
    public void GetContentStart_ReturnsCharIndexAfterClef(string raw, int expected)
    {
        Assert.Equal(expected, VolpianoParser.GetContentStart(raw));
    }

    // BuildPitchToCharSpanMap was retired 2026-11-08 (D465 third amendment, ISS-253 Step 3);
    // its tests, one of which pinned the fault (it stopped at an interior barline), are
    // rewritten against CantusMelodyParser.PitchCharSpans in PitchCharSpansTests.
}
